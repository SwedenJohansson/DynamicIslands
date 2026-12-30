using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>Tests of the three aquariums: built and paid for, every raw fish in and out as itself, full and too small, food and young ones, taken down, two players, the swimming measured on the shown models, pictures, what they cost a frame, saved and loaded.</summary>
	public static partial class DevTests
	{
		static readonly List<string> aquaWrong = new List<string>(); static string AquaFile { get { return Path.Combine(DynamicIslands.assetpath, "aquariums_kept.txt"); } }
		static void AquaCheck(bool good, string what) { if (!good) aquaWrong.Add(what); Log((good ? "  ok: " : "  WRONG: ") + what); }
		static void AquaDone(string what) { if (aquaWrong.Count == 0) Log("PASS: aquariums " + what); else Fail("aquariums " + what + ": " + string.Join("; ", aquaWrong.Take(12).ToArray())); Debug.Log("[aquarium] DONE"); }

		[ConsoleCommand(name: "CIAquarium", docs: "Dev, world 'CI ...' (host): the three aquariums, all parts or those named: items (numbers, cost, own pictures and models), place (Raft's build check on floors, tables, walls, in each other), kinds (every raw fish in and out with the use key), limits (full, too small), feed (food, young ones, growing), down (taken down by a player, by nobody), others (another player's wishes: two take one fish, no answer, left the game), swim (60 s in each full tank: every point of every shown fish in the water, how fish cut each other), pics (shot_aqua_<tank>_<view>), cost (six full large ones), keep (one of each stays, for CISave, CILoadWorld and CIAquariumLoaded). 'nopics': without pictures")]
		public static void AquariumCommand(string[] args) { StartTest(AquaRoutine(args ?? new string[0])); }
		[ConsoleCommand(name: "CIAquariumLoaded", docs: "Dev, after 'CIAquarium keep', CISave and CILoadWorld: the three tanks still hold the same fish, each shown; they can still be taken out")]
		public static void AquariumLoadedCommand() { StartTest(AquaLoadedRoutine()); }
		[ConsoleCommand(name: "CIAquariumMp", docs: "Dev, two players in a world 'CI ...', on either machine: list (every tank and its fish: must read the same on both), put <raw fish> (into the first tank it fits in), take (the first grown fish: on both machines at once, only one may get it), feed, bag (this player's raw fish)")]
		public static void AquariumMpCommand(string[] args) { StartTest(AquaMp(args ?? new string[0])); }

		static IEnumerator AquaRoutine(string[] args)
		{
			aquaWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); bool pics = !args.Contains("nopics"); string[] some = args.Where(a => a != "nopics").ToArray(); Func<string, bool> part = p => some.Length == 0 || some.Contains(p);
			if (!CvInTestWorld("aquariums") || !Raft_Network.IsHost || me == null) { AquaCheck(false, "host, in a test world"); AquaDone("checked"); yield break; }
			yield return EnsureAlive(); KeepAlive(me); AzureSkyHour(12f); if (part("items")) AquaItems(); if (Aquarium.Items.Any(u => u.Item == null)) { AquaCheck(false, "an aquarium has no item"); AquaDone("checked"); yield break; }
			foreach (Block old in AquaBlocks()) BlockCreator.RemoveBlockNetwork(old, null, true); yield return new WaitForSeconds(1f); AquaSweep(); me.Inventory.Clear(); AquaTank.Always = true;
			Vector3 deck = Vector3.zero; bool stands = false; yield return AquaDeck(me, v => { deck = v; stands = true; }); if (!stands) { AquaDone("checked"); yield break; }
			if (part("place")) yield return AquaPlace(me, deck);
			var tanks = new List<AquaTank>(); for (int i = 0; i < 3; i++) tanks.Add(AquaPut(me, AquaSpecs.All[i], deck + new Vector3(2f + 3.2f * i, 0f, 3f), 0f)); yield return AquaReady(tanks);
			if (tanks.Any(t => t == null || t.Model == null || AquaWorld.Of(t.Index) == null)) { AquaCheck(false, "the three tanks stand, are shown and known to the host"); AquaTank.Always = false; AquaDone("checked"); yield break; }
			if (part("kinds")) yield return AquaKinds(me, tanks);
			if (part("limits")) yield return AquaLimits(me, tanks);
			if (part("feed")) yield return AquaFeed(me, tanks);
			if (part("others")) yield return AquaOthers(me, tanks);
			if (part("down")) yield return AquaDown(me, deck);
			if (part("swim") || part("pics") && pics) { for (int i = 0; i < 3; i++) yield return AquaFill(tanks[i], i); if (part("swim")) yield return AquaSwims(tanks); if (part("pics") && pics) yield return AquaPictures(me, tanks, deck); }
			if (part("cost")) yield return AquaCost(me, deck);
			AquaTank.Always = false; me.Inventory.Clear();
			if (part("keep")) { for (int i = 0; i < 3; i++) yield return AquaFill(tanks[i], i + 3); AquaWorld.Tank young = AquaWorld.Of(tanks[1].Index); AquaEmpty(tanks[1]); young.Fish.Add(new AquaWorld.Fish { Id = young.NextId++, Item = "Raw_Mackerel", Age = .4f }); young.Fed = .8f; File.WriteAllText(AquaFile, AquaWorld.SaveText); AquaCheck(File.ReadAllLines(AquaFile).Length == 3, "three tanks kept: " + AquaWorld.SaveText.Replace("\n", " ")); Log("  now CISave, CILoadWorld and CIAquariumLoaded"); }
			else foreach (AquaTank t in tanks) if (t != null) { AquaEmpty(t); BlockCreator.RemoveBlockNetwork(t.Block, null, true); }
			AquaDone(some.Length == 0 ? "checked" : string.Join(" ", some));
		}

		#region Helpers

		static List<Block> AquaBlocks() { return BlockCreator.GetPlacedBlocks().Where(b => b != null && Aquarium.Of(b.buildableItem) != null).ToList(); }
		/// <summary>Beside the raft, the trophies' deck of 8 by 9 foundations: its corner, in the raft's space, at the height of the floor.</summary>
		static IEnumerator AquaDeck(Network_Player me, Action<Vector3> got)
		{
			List<Block> floors = StormSeas.Foundations(); Raft raft = UnityEngine.Object.FindObjectOfType<Raft>(); if (floors.Count == 0 || raft == null) { AquaCheck(false, "the raft has a foundation"); yield break; }
			Vector3 o = floors[0].transform.localPosition; var taken = new HashSet<Vector2Int>(floors.Select(b => StormSeas.CellOf(b.transform.localPosition, o))); Vector2Int from = TrophyDeck(taken); Item_Base floor = ItemManager.GetItemByName("Block_Foundation");
			for (int z = 0; z < TrophyDeckDeep; z++) for (int x = 0; x < 8; x++) if (!taken.Contains(new Vector2Int(from.x + x, from.y + z))) try { me.BlockCreator.CreateBlockCheat(floor, o + new Vector3((from.x + x) * HeadStart.Cell, 0f, (from.y + z) * HeadStart.Cell), Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (a foundation: " + e.Message + ")"); }
			yield return new WaitForSeconds(.5f); got(new Vector3(o.x + from.x * HeadStart.Cell, HeadStart.FoundationTop(floors[0], raft), o.z + from.y * HeadStart.Cell));
		}
		static AquaTank AquaPut(Network_Player me, AquaSpecs.Tank t, Vector3 at, float yaw)
		{
			try { Block b = me.BlockCreator.CreateBlockCheat(Aquarium.Item(t), at, new Vector3(0f, yaw, 0f), DPS.Default, 0); return b != null ? b.GetComponent<AquaTank>() : null; } catch (Exception e) { AquaCheck(false, t.Name + " placed: " + e.Message); return null; }
		}
		static IEnumerator AquaReady(List<AquaTank> tanks) { for (float t = 0f; t < 60f && tanks.Any(a => a != null && (a.Model == null || AquaWorld.Of(a.Index) == null)); t += Time.unscaledDeltaTime) yield return null; yield return new WaitForSeconds(.6f); }
		/// <summary>The fish that are on their way to be shown have come.</summary>
		static IEnumerator AquaSeen(AquaTank a) { AquaWorld.Tank t = AquaWorld.Of(a.Index); for (float w = 0f; w < 30f && a.Fishes.Count != t.Fish.Count(f => AquaSpecs.KindOf(f.Item) != null); w += Time.unscaledDeltaTime) yield return null; yield return null; }
		static void AquaEmpty(AquaTank a) { AquaWorld.Tank t = a != null ? AquaWorld.Of(a.Index) : null; if (t == null) return; t.Fish.Clear(); t.Fed = 0f; t.Young = 0f; AquaWorld.LiveForTest(a.Index, .001f); }
		static IEnumerator AquaFill(AquaTank a, int seed)
		{
			AquaEmpty(a); AquaWorld.Tank t = AquaWorld.Of(a.Index); AquaSpecs.Kind[] can = AquaSpecs.Kinds.Where(k => AquaSpecs.Fits(a.Spec, k)).ToArray(); int n = 0;
			// (the large one: first two of the big ones)
			if (a.Spec == AquaSpecs.Large) { AquaSpecs.Kind[] big = can.Where(k => k.LargeOnly).ToArray(); for (int i = 0; i < 2; i++) t.Fish.Add(new AquaWorld.Fish { Id = t.NextId++, Item = big[(seed * 2 + 3 + i) % big.Length].Item }); }
			for (int i = 0; i < 60 && t.Used < a.Spec.Places; i++) { AquaSpecs.Kind k = can[(seed * 5 + 3 * i) % can.Length]; if (t.Used + k.Places > a.Spec.Places || k.LargeOnly) continue; t.Fish.Add(new AquaWorld.Fish { Id = t.NextId++, Item = k.Item }); n++; }
			AquaWorld.LiveForTest(a.Index, .001f); yield return AquaSeen(a); AquaCheck(a.Fishes.Count == t.Fish.Count && t.Used == a.Spec.Places, a.Label + ": full, " + string.Join(", ", t.Fish.Select(f => AquaWorld.LabelOf(f.Item)).ToArray()));
		}
		static List<PickupItem> AquaLying() { return UnityEngine.Object.FindObjectsOfType<PickupItem>().Where(p => p != null && p.isDropped && p.itemInstance != null && p.itemInstance.baseItem != null && AquaSpecs.KindOf(p.itemInstance.baseItem.UniqueName) != null).ToList(); }
		static void AquaSweep() { foreach (PickupItem p in AquaLying()) try { PickupObjectManager.RemovePickupItemNetwork(p.GetComponent<PickupItem_Networked>()); } catch (Exception e) { Log("  (a dropped fish stays: " + e.Message + ")"); } }
		static string AquaHolds(AquaTank a) { AquaWorld.Tank t = AquaWorld.Of(a.Index); return t == null ? "unknown" : t.Used + "/" + a.Spec.Places + " [" + string.Join(" ", t.Fish.OrderBy(f => f.Id).Select(f => f.Id + ":" + f.Item + (f.Grown ? "" : "@" + f.Age.ToString("F1"))).ToArray()) + "]" + (t.Fed > AquaWorld.FedEnough ? " fed" : ""); }

		#endregion

		static void AquaItems()
		{
			List<Item_Base> all = ItemManager.GetAllItems(); var pictures = new HashSet<string>(); CraftingMenu cm = Resources.FindObjectsOfTypeAll<CraftingMenu>().FirstOrDefault(m => m != null && m.gameObject.scene.IsValid()); var lists = cm != null ? Traverse.Create(cm).Field("allRecipes").GetValue<Dictionary<CraftingCategory, List<RecipeItem>>>() : null; List<RecipeItem> rows = null; if (lists != null) lists.TryGetValue(CraftingCategory.Decorations, out rows);
			foreach (AquaSpecs.Tank t in AquaSpecs.All)
			{
				Item_Base it = Aquarium.Item(t); if (it == null) { AquaCheck(false, t.Name + " is not made"); continue; } byte[] png = RaftIslands.ModFile(MonsterLooks.Folder + "/" + t.Model + "_i.png"); string sum = png != null ? Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(png)) : null;
				AquaCheck(it.UniqueIndex == t.Index && ItemManager.GetItemByIndex(t.Index) == it && all.Count(x => x != null && x.UniqueIndex == t.Index) == 1 && it.settings_Inventory.Sprite != null && it.settings_Inventory.Sprite.texture.width == 256 && sum != null && pictures.Add(sum) && ContentCatalog.ItemExists(t.Name), t.Index + " " + t.Name + " '" + it.settings_Inventory.DisplayName + "', the only one of its number, its own picture");
				string cost = string.Join(", ", (it.settings_recipe.NewCost ?? new CostMultiple[0]).Select(c => c.items[0].UniqueName + " " + c.amount).OrderBy(x => x, StringComparer.Ordinal).ToArray()), want = string.Join(", ", Enumerable.Range(0, t.Cost.Length / 2).Select(i => t.Cost[2 * i] + " " + t.Cost[2 * i + 1]).OrderBy(x => x, StringComparer.Ordinal).ToArray());
				AquaCheck(cost == want && t.Cost.Contains("Glass") && t.Cost.Contains("MetalIngot"), t.Name + " costs " + cost + (cost == want ? "" : ", not " + want)); 
				// (Raft forgets "learned" of every recipe when a world starts; its menu asks CanCraft: learned, or known from the beginning)
				ItemInstance_Recipe r = it.settings_recipe; RecipeItem row = rows != null ? rows.FirstOrDefault(x => x.recipes.Contains(it)) : null; AquaCheck(r.CanCraft && r.LearnedFromBeginning && r.CraftingCategory == CraftingCategory.Decorations && row != null, t.Name + ": known from the start, in Raft's crafting menu among the decorations (can be crafted " + r.CanCraft + ", from the beginning " + r.LearnedFromBeginning + ", " + r.CraftingCategory + ", " + (row != null ? "in a row of " + row.recipes.Count : cm == null ? "no menu found" : "in NO row") + ")");
			}
			// (every fish of the fish records, Raft's six and ours: names that only begin with Raw_ are beets and drumsticks too)
			List<string> none = FishRecords.Kinds.Where(k => AquaSpecs.KindOf(k.Item) == null).Select(k => k.Item).Concat(AquaSpecs.Kinds.Where(k => FishRecords.OfItem(k.Item) == null).Select(k => k.Item)).ToList();
			AquaCheck(AquaSpecs.Kinds.Length == 6 + NewFish.Kinds.Length && AquaSpecs.Kinds.All(k => ItemManager.GetItemByName(k.Item) != null) && none.Count == 0, AquaSpecs.Kinds.Length + " kinds of fish can swim, the same as in the fish records" + (none.Count > 0 ? ", but not " + string.Join(", ", none.ToArray()) : ""));
			List<string> odd = AquaSpecs.Kinds.Where(k => (ItemManager.GetItemByName(k.Item).settings_cookable.CookingSlotsRequired >= 3) != k.LargeOnly).Select(k => k.Label).ToList(); AquaCheck(odd.Count == 0, "what takes three places on a grill fits the large one only: " + string.Join(", ", AquaSpecs.Kinds.Where(k => k.LargeOnly).Select(k => k.Label + " " + k.Places).ToArray()) + (odd.Count > 0 ? "; odd: " + string.Join(", ", odd.ToArray()) : ""));
		}

		/// <summary>The way Raft asks before it lets a player build: the ghost at a spot, on a floor, a table, a wall, in another tank.</summary>
		static IEnumerator AquaPlace(Network_Player me, Vector3 deck)
		{
			BlockCreator bc = me.BlockCreator; var setType = AccessTools.Method(typeof(BlockCreator), "SetBlockTypeToBuild", new[] { typeof(Item_Base) }); var canBuild = AccessTools.Method(typeof(BlockCreator), "CanBuildBlock"); var destroyGhost = AccessTools.Method(typeof(BlockCreator), "DestroyGhostBlock"); Transform pivot = PetBody.Pivot;
			List<BlockQuad> quads = Resources.FindObjectsOfTypeAll<BlockQuad>().Where(q => q != null && q.gameObject.scene.IsValid() && q.quadType != null).ToList(); Block under = StormSeas.Foundations().OrderBy(b => (b.transform.localPosition - (deck + new Vector3(3f, 0f, 9f))).sqrMagnitude).First(); Item_Base globe = ItemManager.GetItemByName("Placeable_WorldGlobe");
			// (a floor's surfaces are switched off until something to build is in the hand, and know their block only while they are on)
			List<BlockQuad> own = quads.Where(q => q.GetComponentInParent<Block>(true) == under).ToList(); BlockQuad floor = own.FirstOrDefault(q => q.AcceptsBlock(globe, q.transform.up)) ?? own.FirstOrDefault(q => q.AcceptsBlock(globe, Vector3.up)); Log("  the floor's surfaces: " + string.Join(", ", own.Select(q => q.name + " " + q.quadType.name + (q.isActiveAndEnabled ? "" : " (off)")).ToArray()));
			Item_Base table = ItemManager.GetAllItems().FirstOrDefault(i => i != null && i.settings_buildable != null && i.UniqueName.StartsWith("Placeable_Table", StringComparison.Ordinal)); SO_BlockQuadType[] tops = Resources.FindObjectsOfTypeAll<SO_BlockQuadType>(); int likes = tops.Count(q => ChessBoard.TakesLikes(q));
			foreach (AquaSpecs.Tank t in AquaSpecs.All)
			{
				Item_Base it = Aquarium.Item(t); bool top = floor != null && (floor.AcceptsBlock(it, Vector3.up) || floor.AcceptsBlock(it, floor.transform.up)), side = own.Any(q => new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.down }.Any(d => q.AcceptsBlock(it, d))); AquaCheck(top && !side, t.Name + ": a floor takes it (" + (floor == null ? "no surface found" : top.ToString()) + "), a side of one doesn't (" + !side + ")"); int on = tops.Count(q => ChessBoard.TakesLikes(q) && q.AcceptsBlock(it));
				Log("  " + t.Name + ": " + on + " of " + likes + " kinds of table tops and shelves take it" + (table != null ? "" : " (no table item found)")); if (!t.FloorOnly) AquaCheck(on == likes && likes > 0, t.Name + " also stands on tables and shelves");
				// (where a player's hand puts it: a millimetre over the floor, not over its very middle, or Raft calls a touch of the floor "the same block here already")
				Vector3 local = new Vector3(under.transform.localPosition.x + .2f, deck.y, under.transform.localPosition.z + .1f); Func<Item_Base, float, string> ask = (i, up) => AquaAsk(bc, setType, canBuild, destroyGhost, i, pivot, local + Vector3.up * up);
				string free = ask(it, 0f), like = ask(globe, 0f); yield return null; AquaTank a = AquaPut(me, t, local, 90f); yield return AquaReady(new List<AquaTank> { a }); Physics.SyncTransforms(); string full = ask(it, 0f), inside = ask(globe, t.Sand + .05f); if (a == null) continue;
				AquaCheck(free == "None" && full.StartsWith("PositionOccupied", StringComparison.Ordinal) && inside.StartsWith("PositionOccupied", StringComparison.Ordinal), t.Name + ": may be built on the free floor (" + free + "; Raft's globe there: " + like + "), not in another one (" + full + "), and nothing inside it (" + inside + ")"); if (free != "None") Log("  its box begins " + (Aquarium.FloorGap * 100f).ToString("F1") + " cm over the floor");
				AquaCheck(Mathf.Abs(Mathf.DeltaAngle(a.transform.localEulerAngles.y, 90f)) < 1f && a.Model.All(r => r.sharedMaterial != null) && a.Model.Length == 2, t.Name + ": stands turned as it was placed, with its glass");
				// (nobody walks through it: a ball as wide as a player, from two metres in front)
				Vector3 mid = a.transform.TransformPoint(t.BoxMiddle), way = -a.transform.forward; RaycastHit[] hits = Physics.SphereCastAll(mid - way * 2f, .15f, way, 2.2f, ~0, QueryTriggerInteraction.Ignore).Where(h => h.collider.transform.IsChildOf(a.transform)).ToArray(); AquaCheck(hits.Length > 0 && hits.Min(h => h.distance) < 2f - .5f * t.BoxSize.z + .1f, t.Name + ": solid from the front (" + (hits.Length > 0 ? hits.Min(h => h.distance).ToString("F2") + " m, " + LayerMask.LayerToName(hits[0].collider.gameObject.layer) : "nothing hit") + ")");
				BlockCreator.RemoveBlockNetwork(a.Block, null, true); yield return new WaitForSeconds(.6f); AquaCheck(AquaWorld.Of(a.Index) == null, t.Name + " away: the host has forgotten it");
			}
		}

		/// <summary>Raft's build check for a thing at a place of the raft, which moves: worked out in this very frame, standing as the raft does; and what is in its way.</summary>
		static string AquaAsk(BlockCreator bc, System.Reflection.MethodInfo setType, System.Reflection.MethodInfo canBuild, System.Reflection.MethodInfo destroyGhost, Item_Base item, Transform pivot, Vector3 local)
		{
			try
			{
				setType.Invoke(bc, new object[] { item }); Block ghost = Traverse.Create(bc).Field("selectedBlock").GetValue<Block>(); if (ghost == null) return "no ghost"; ghost.transform.SetPositionAndRotation(pivot.TransformPoint(local), pivot.rotation); Physics.SyncTransforms(); object says = canBuild.Invoke(bc, new object[] { ghost }); if (Convert.ToInt32(says) != 1 && Convert.ToInt32(says) != 2) return says.ToString();
				var there = new HashSet<string>(); foreach (AdvancedCollision c in ghost.GetComponentsInChildren<AdvancedCollision>(true)) foreach (BoxCollider b in c.GetComponents<BoxCollider>()) foreach (Collider o in Physics.OverlapBox(b.transform.TransformPoint(b.center), Vector3.Scale(b.size, b.transform.lossyScale) * .5f, b.transform.rotation, LayerMasks.MASK_BlockCreatorOverlap)) { Block of = o.GetComponentInParent<Block>(); if (of != ghost) there.Add((of != null ? of.buildableItem.UniqueName + " " : "") + o.name + " (" + LayerMask.LayerToName(o.gameObject.layer) + ")"); }
				return says + ": " + string.Join(", ", there.Take(4).ToArray());
			}
			catch (Exception e) { return "failed: " + (e.InnerException ?? e).Message; }
			finally { try { destroyGhost.Invoke(bc, null); } catch { } }
		}

		/// <summary>Every kind, with the use key, into the smallest tank that takes it, seen as itself, and out again.</summary>
		static IEnumerator AquaKinds(Network_Player me, List<AquaTank> tanks)
		{
			var shapes = new HashSet<Mesh>(); foreach (AquaTank t in tanks) AquaEmpty(t);
			foreach (AquaSpecs.Kind k in AquaSpecs.Kinds)
			{
				AquaTank a = tanks.First(t => AquaSpecs.Fits(t.Spec, k)); me.Inventory.Clear(); yield return null; bool held = GrHold(me, k.Item); for (float w = 0f; w < 3f && (me.Inventory.GetSelectedHotbarItem() == null || me.Inventory.GetSelectedHotbarItem().baseItem.UniqueName != k.Item); w += Time.unscaledDeltaTime) yield return null;
				int had = me.Inventory.GetItemCount(k.Item); string says; AquaWorld.Fish f; a.Offers(me, out says, out f); string did = a.UseForTest(); int after = me.Inventory.GetItemCount(k.Item); AquaWorld.Tank t2 = AquaWorld.Of(a.Index); AquaWorld.Fish mine = t2.Fish.LastOrDefault(); yield return AquaSeen(a); AquaTank.Shown s = mine != null ? a.Fishes.FirstOrDefault(x => x.Id == mine.Id) : null;
				bool well = held && did == "in" && after == had - 1 && t2.Fish.Count == 1 && mine.Item == k.Item && s != null && shapes.Add(s.Body.Mesh) && s.Fish.Kind == k; me.Inventory.Clear(); yield return null; string would; a.Offers(me, out would, out f); string took = a.UseForTest(); yield return null; int back = me.Inventory.GetItemCount(k.Item);
				AquaCheck(well && took == "out" && f != null && f.Id == mine.Id && back == 1 && t2.Fish.Count == 0 && AquaWorld.Waiting == 0, k.Item + " into the " + a.Label.ToLowerInvariant() + " (" + did + ", " + had + " -> " + after + ", '" + says.Replace("\n", " / ") + "'), shown " + (s == null ? "NOT" : (s.Fish.Length * 100f).ToString("F0") + " cm, " + s.Body.Mesh.vertexCount + " points" + (s.Body.Bends ? "" : ", STIFF (its mesh can't be read)")) + "; out ('" + would.Replace("\n", " / ") + "'): " + back);
				if (s != null && !s.Body.Bends) AquaCheck(false, k.Label + " bends as it swims");
			}
			me.Inventory.Clear();
		}

		/// <summary>Too big, too full, not a fish: said so, and nothing lost.</summary>
		static IEnumerator AquaLimits(Network_Player me, List<AquaTank> tanks)
		{
			foreach (AquaTank a in tanks)
			{
				AquaEmpty(a); int refused = 0; string last = "";
				foreach (AquaSpecs.Kind k in AquaSpecs.Kinds.Where(x => !AquaSpecs.Fits(a.Spec, x))) { me.Inventory.Clear(); GrHold(me, k.Item); yield return null; int had = me.Inventory.GetItemCount(k.Item); string did = a.UseForTest(), says; AquaWorld.Fish f; a.Offers(me, out says, out f); AquaWorld.GiveIn("in", a.Index, me); if (did == null && me.Inventory.GetItemCount(k.Item) == had && had > 0 && AquaWorld.Of(a.Index).Fish.Count == 0) refused++; else AquaCheck(false, a.Label + " and a " + k.Label + ": " + did + ", " + had + " -> " + me.Inventory.GetItemCount(k.Item)); last = says; }
				int meant = AquaSpecs.Kinds.Count(x => !AquaSpecs.Fits(a.Spec, x)); AquaCheck(refused == meant, a.Label + ": " + refused + " of " + meant + " kinds too big for it stay in the hand, also if the host is asked" + (last.Length > 0 ? " ('" + last.Replace("\n", " / ") + "')" : ""));
				int gone = 0, tried = 0; string full = ""; AquaWorld.Fish g; for (; tried < 14; tried++) { me.Inventory.Clear(); GrHold(me, "Raw_Herring"); yield return null; int had = me.Inventory.GetItemCount("Raw_Herring"); a.Offers(me, out full, out g); if (a.UseForTest() == null) AquaWorld.GiveIn("in", a.Index, me); gone += had - me.Inventory.GetItemCount("Raw_Herring"); }
				int inside = AquaWorld.Of(a.Index).Fish.Count; AquaCheck(inside == a.Spec.Places && gone == inside, a.Label + ": " + tried + " herrings tried, " + inside + " in, " + gone + " gone from the hand ('" + full.Replace("\n", " / ") + "')");
				AquaEmpty(a);
			}
			me.Inventory.Clear();
		}

		static IEnumerator AquaFeed(Network_Player me, List<AquaTank> tanks)
		{
			AquaTank a = tanks[1]; AquaWorld.Tank t = AquaWorld.Of(a.Index); AquaEmpty(a); me.Inventory.Clear(); string food = ItemManager.GetItemByName("Berries_Red") != null ? "Berries_Red" : "Raw_Potato"; GrHold(me, food); yield return null; int had = me.Inventory.GetItemCount(food); string says; AquaWorld.Fish f; AquaCheck(a.UseForTest() == null && me.Inventory.GetItemCount(food) == had, "an empty tank takes no food");
			Action<string, int> put = (item, n) => { for (int i = 0; i < n; i++) t.Fish.Add(new AquaWorld.Fish { Id = t.NextId++, Item = item }); AquaWorld.LiveForTest(a.Index, .0001f); }; put("Raw_Mackerel", 2); yield return AquaSeen(a); me.Inventory.AddItem(food, 5); had = me.Inventory.GetItemCount(food); a.Offers(me, out says, out f); string did = a.UseForTest(); yield return null; yield return null; bool eating = a.Swim.Eating; float low = a.Fishes.Average(x => x.Fish.At.y);
			for (int i = 0; i < 80; i++) a.Move(.05f); float high = a.Fishes.Average(x => x.Fish.At.y); AquaCheck(did == "feed" && me.Inventory.GetItemCount(food) == had - 1 && t.Fed > .9f && eating, "fed with " + food + " ('" + says.Replace("\n", " / ") + "'), one of it gone, crumbs in the water"); Log("  the fish were at " + low.ToString("F2") + " m, 4 s later at " + high.ToString("F2") + " m of " + a.Spec.Surface.ToString("F2"));
			had = me.Inventory.GetItemCount(food); did = a.UseForTest(); a.Offers(me, out says, out f); AquaCheck(did == null && me.Inventory.GetItemCount(food) == had, "not twice: '" + says.Replace("\n", " / ") + "'");
			// (one feeding is one day: a young one needs two)
			AquaWorld.LiveForTest(a.Index, 1.2f); bool early = t.Fish.Count > 2; AquaCheck(!early && t.Fed <= 0f && Mathf.Abs(t.Young - 1f) < .05f, "after a day the food is gone and there is no young one yet (" + t.Young.ToString("F2") + " days on)"); AquaWorld.LiveForTest(a.Index, 6f); AquaCheck(t.Fish.Count == 2, "six days without food: still two, alive and well"); a.UseForTest(); AquaWorld.LiveForTest(a.Index, 1.02f); yield return AquaSeen(a);
			AquaWorld.Fish kid = t.Fish.FirstOrDefault(x => !x.Grown); AquaTank.Shown small = kid != null ? a.Fishes.FirstOrDefault(x => x.Id == kid.Id) : null, big = a.Fishes.FirstOrDefault(x => kid == null || x.Id != kid.Id); AquaCheck(t.Fish.Count == 3 && kid != null && kid.Item == "Raw_Mackerel" && t.Fed <= 0f && small != null && small.Fish.Length < big.Fish.Length * .6f, "after the second fed day a young mackerel" + (small != null ? ", " + (small.Fish.Length * 100f).ToString("F0") + " cm beside " + (big.Fish.Length * 100f).ToString("F0") : ""));
			if (kid != null) { me.Inventory.Clear(); AquaWorld.TakeOut(a.Index, kid.Id); AquaCheck(t.Fish.Count == 3 && me.Inventory.GetItemCount("Raw_Mackerel") == 0, "too small to be taken out: " + AquaWorld.LastAnswer); AquaWorld.LiveForTest(a.Index, 2.05f); yield return AquaSeen(a); AquaWorld.TakeOut(a.Index, kid.Id); AquaCheck(t.Fish.Count == 2 && me.Inventory.GetItemCount("Raw_Mackerel") == 1, "grown in two days, taken out: " + AquaWorld.LastAnswer); }
			// never faster than one in two days, never past the last place, never the great ones
			Func<AquaTank, int, int> feast = (x, days) => { AquaWorld.Tank w = AquaWorld.Of(x.Index); int n = w.Fish.Count; for (int i = 0; i < days * 4; i++) { w.Fed = 1f; AquaWorld.LiveForTest(x.Index, .25f); } return w.Fish.Count - n; }; int one = feast(a, 2), more = feast(a, 10); AquaCheck(one <= 1 && more <= 5 && t.Used <= 5, "always fed: " + one + " young in 2 days, " + more + " in 10 more, " + t.Used + " of 5 places"); int none = feast(a, 6); AquaCheck(t.Used == 5 && none == 0, "full: no more young ones");
			AquaTank l = tanks[2]; foreach (AquaSpecs.Kind k in AquaSpecs.Kinds.Where(x => !x.Breeds)) { AquaEmpty(l); AquaWorld.Tank w = AquaWorld.Of(l.Index); for (int i = 0; i < 2; i++) w.Fish.Add(new AquaWorld.Fish { Id = w.NextId++, Item = k.Item }); int n = feast(l, 8); AquaCheck(n == 0, "two " + k.Label + ", well fed for 8 days: " + n + " young"); }
			AquaEmpty(l); AquaEmpty(a); me.Inventory.Clear();
		}

		/// <summary>Another player's wishes, as their messages bring them: asked twice, both want one fish, no word that it came, gone.</summary>
		static IEnumerator AquaOthers(Network_Player me, List<AquaTank> tanks)
		{
			const ulong Anna = 76561190000000001UL, Bert = 76561190000000002UL; AquaTank a = tanks[1]; AquaWorld.Tank t = AquaWorld.Of(a.Index); AquaEmpty(a); me.Inventory.Clear(); AquaSweep(); var sent = new List<IslandNetMessage>(); IslandNetwork.Loopback = sent.Add; Func<string, int> gives = id => sent.Count(m => m.Name == "give" && m.Hash == id); Func<string, string> said = id => { IslandNetMessage m = sent.LastOrDefault(x => x.Name == "ok" && x.Hash == id); return m == null ? null : m.Data; };
			try
			{
				AquaWorld.AskForTest(Anna + "-1", "in", a.Index, "DI_Raw_Cod", 0, Anna); AquaWorld.AskForTest(Anna + "-1", "in", a.Index, "DI_Raw_Cod", 0, Anna); AquaCheck(t.Fish.Count == 1 && said(Anna + "-1") == "" && sent.Count(m => m.Name == "ok") == 2, "asked twice with the same number: one cod, two answers"); int cod = t.Fish[0].Id;
				AquaWorld.AskForTest(Anna + "-2", "in", a.Index, "DI_Raw_BluefinTuna", 0, Anna); AquaWorld.AskForTest(Anna + "-3", "in", a.Index, "Plank", 0, Anna); AquaWorld.AskForTest(Anna + "-4", "in", 4000000000u, "DI_Raw_Cod", 0, Anna); AquaCheck(t.Fish.Count == 1 && !string.IsNullOrEmpty(said(Anna + "-2")) && !string.IsNullOrEmpty(said(Anna + "-3")) && !string.IsNullOrEmpty(said(Anna + "-4")), "a tuna, a plank, a tank that isn't there: no (" + said(Anna + "-2") + " " + said(Anna + "-4") + ")");
				AquaWorld.AskForTest(Anna + "-5", "out", a.Index, "", cod, Anna); AquaWorld.AskForTest(Bert + "-1", "out", a.Index, "", cod, Bert); AquaWorld.TakeOut(a.Index, cod); AquaCheck(gives(Anna + "-5") == 1 && gives(Bert + "-1") == 0 && said(Bert + "-1") != "" && me.Inventory.GetItemCount("DI_Raw_Cod") == 0 && t.Fish.Count == 0, "three want one fish: Anna gets it, Bert and this player don't (" + said(Bert + "-1") + ")");
				AquaCheck(AquaWorld.SaveText.Contains(cod + ",DI_Raw_Cod"), "until Anna has it, it is saved in the tank"); AquaWorld.GotForTest(Anna + "-5", Bert); int owes = AquaWorld.Owes; AquaWorld.GotForTest(Anna + "-5", Anna); AquaWorld.AskForTest(Anna + "-5", "out", a.Index, "", cod, Anna); AquaCheck(owes == 1 && AquaWorld.Owes == 0 && gives(Anna + "-5") == 1 && !AquaWorld.SaveText.Contains("DI_Raw_Cod"), "Anna has it: nothing owed, not in the save, asked again brings no second one");
				AquaWorld.AskForTest(Anna + "-6", "in", a.Index, "DI_Raw_Cod", 0, Anna); AquaWorld.AskForTest(Anna + "-7", "out", a.Index, "", t.Fish[0].Id, Anna); AquaWorld.ChaseForTest(7f); AquaCheck(t.Fish.Count == 1 && AquaWorld.Owes == 0 && AquaLying().Count == 0, "Anna left before she had it: back in the tank"); AquaWorld.GotForTest(Anna + "-7", Anna); AquaCheck(t.Fish.Count == 0, "she had it after all: not there twice");
				IslandNetMessage join = AquaWorld.Message(); AquaCheck(join != null && join.Data.Split('|').Length == AquaWorld.Tanks.Count() && IslandNetwork.FromHostOnPlayers.Contains(IslandNetMessage.Aquarium), "a player who joins gets every tank");
			}
			finally { IslandNetwork.Loopback = null; }
			// the save's lines: unknown fish kept, junk left out
			string[] was = AquaWorld.WriteLines().ToArray(); AquaCheck(was.All(l => WorldOptions.WriteLines().Contains(l)), "written with the world"); string odd = "4000000001:DI_AquariumLarge:9:0.5:1.25:3,Raw_Salmon,1;5,DI_Raw_Kraken,1;8,Raw_Tilapia,0.4:2"; AquaWorld.ReadLine("aquarium", odd); AquaCheck(AquaWorld.WriteLines().Contains("@aquarium=" + odd), "a line with a fish this version doesn't know is written as it was read");
			foreach (string junk in new[] { "", ":", "x:DI_AquariumLarge:1:0:0:", "5:DI_AquariumLarge" }) AquaWorld.ReadLine("aquarium", junk); AquaCheck(AquaWorld.Tanks.Count() == was.Length + 1 && !AquaWorld.ReadLine("aquariums", odd), "junk lines are left out");
			// a tank of the world's file that isn't on the raft: after a minute its fish are the host's, the unknown one stays in the file
			Log("  a minute's wait: the tank that isn't there gives its fish back"); for (float w = 0f; w < 75f && me.Inventory.GetItemCount("Raw_Salmon") == 0; w += Time.unscaledDeltaTime) yield return null; yield return null; AquaWorld.Tank ghost = AquaWorld.Of(4000000001u);
			AquaCheck(me.Inventory.GetItemCount("Raw_Salmon") == 1 && me.Inventory.GetItemCount("Raw_Tilapia") == 1 && ghost != null && ghost.Fish.Count == 1 && ghost.Fish[0].Item == "DI_Raw_Kraken" && tanks.All(x => AquaWorld.Of(x.Index) != null), "a tank that isn't on the raft: salmon and tilapia in the bag, the unknown fish still in the file, the others stand"); if (ghost != null) { ghost.Fish.Clear(); ghost.Lost = 1000f; } yield return new WaitForSeconds(1.5f); AquaCheck(AquaWorld.Of(4000000001u) == null, "an empty one that isn't there is forgotten"); me.Inventory.Clear();
		}

		/// <summary>Taken down by the player: all in the bag; by nobody: all on the raft; with its floor too.</summary>
		static IEnumerator AquaDown(Network_Player me, Vector3 deck)
		{
			string[][] load = { new[] { "Raw_Herring", "DI_Raw_Sardine" }, new[] { "Raw_Mackerel", "DI_Raw_Cod", "DI_Raw_Lionfish" }, new[] { "DI_Raw_BluefinTuna", "DI_Raw_Moonfish", "Raw_Salmon" } };
			for (int way = 0; way < 2; way++) for (int i = 0; i < 3; i++)
			{
				AquaTank a = AquaPut(me, AquaSpecs.All[i], deck + new Vector3(3f, 0f, 9f), 0f); yield return AquaReady(new List<AquaTank> { a }); if (a == null) continue; AquaWorld.Tank t = AquaWorld.Of(a.Index); foreach (string s in load[i]) t.Fish.Add(new AquaWorld.Fish { Id = t.NextId++, Item = s, Age = s == "Raw_Mackerel" ? .3f : 1f });
				me.Inventory.Clear(); AquaSweep(); yield return new WaitForSeconds(.3f); string name = a.Label; uint index = a.Index; if (way == 0) AccessTools.Method(typeof(RemovePlaceables), "ReturnItemsFromBlock").Invoke(null, new object[] { a.Block, me, false }); BlockCreator.RemoveBlockNetwork(a.Block, way == 0 ? me : null, true); yield return new WaitForSeconds(1.2f);
				List<string> bag = load[i].Where(s => me.Inventory.GetItemCount(s) == 1).ToList(), lie = AquaLying().Select(p => p.itemInstance.baseItem.UniqueName).ToList(); AquaCheck((way == 0 ? bag.Count == load[i].Length && lie.Count == 0 : bag.Count == 0 && lie.OrderBy(x => x).SequenceEqual(load[i].OrderBy(x => x))) && AquaWorld.Of(index) == null, name + (way == 0 ? " taken down by the player: in the bag " + string.Join(", ", bag.ToArray()) : " lost: on the raft " + string.Join(", ", lie.ToArray())) + ", the host has forgotten the tank");
			}
			AquaSweep(); me.Inventory.Clear();
		}

		/// <summary>A minute in each tank in steps of a twentieth of a second: every point of every fish as it is drawn, and how deep fish are in each other.</summary>
		static IEnumerator AquaSwims(List<AquaTank> tanks)
		{
			var mesh = new Mesh(); var points = new List<Vector3>(); AquaTank.TestBendAll = true; AquaTank.LookAgain(); yield return new WaitForSeconds(.5f);
			foreach (AquaTank a in tanks)
			{
				float worst = -9f, deep = 0f, fast = 0f; string who = ""; int looks = 0, cut = 0, stiff = a.Fishes.Count(f => !f.Body.Bends); Vector3[] was = a.Fishes.Select(f => f.Fish.At).ToArray(); a.Swim.Settle();
				for (int i = 0; i < 1200; i++)
				{
					if (i == 600) a.Swim.Feed(); for (int k = 0; k < was.Length; k++) was[k] = a.Fishes[k].Fish.At; a.Move(.05f); for (int k = 0; k < was.Length; k++) fast = Mathf.Max(fast, (a.Fishes[k].Fish.At - was[k]).magnitude / .05f); if (i % 6 != 0) continue;
					foreach (AquaTank.Shown f in a.Fishes)
					{
						if (f.Skin == null) continue; f.Skin.BakeMesh(mesh, true); mesh.GetVertices(points); Matrix4x4 to = a.Root.worldToLocalMatrix * f.Skin.transform.localToWorldMatrix; foreach (Vector3 p in points) { float o = AquaSpecs.Outside(a.Spec, to.MultiplyPoint3x4(p)); if (o > worst) { worst = o; who = f.Fish.Kind.Label; } }
					}
					for (int x = 0; x < a.Fishes.Count; x++) for (int y = x + 1; y < a.Fishes.Count; y++) { Vector3 way; float o = AquaSwim.Overlap(a.Fishes[x].Fish, a.Fishes[y].Fish, out way); looks++; if (o > 0f) { cut++; deep = Mathf.Max(deep, o); } } if (i % 60 == 0) yield return null;
				}
				AquaCheck(worst <= 0f && stiff == 0, a.Label + ": 60 s, 200 looks at " + a.Fishes.Count + " fish: the nearest any point came to the edge of the water is " + (-worst * 1000f).ToString("F1") + " mm (" + who + ")" + (stiff > 0 ? ", " + stiff + " STIFF" : "")); AquaCheck(looks == 0 || cut < looks * .04f, a.Label + ": two fish touch in " + (100f * cut / Mathf.Max(1, looks)).ToString("F2") + "% of looks, at most " + (deep * 1000f).ToString("F0") + " mm; the quickest " + fast.ToString("F2") + " m/s");
			}
			AquaTank.TestBendAll = false; AquaTank.LookAgain(); UnityEngine.Object.Destroy(mesh);
		}

		static IEnumerator AquaPictures(Network_Player me, List<AquaTank> tanks, Vector3 deck)
		{
			foreach (bool night in new[] { false, true })
			{
				AzureSkyHour(night ? 0f : 12f); yield return new WaitForSeconds(3.5f);
				foreach (AquaTank a in tanks) { string n = a.Spec.Model.Substring(4).ToLowerInvariant() + (night ? "_night" : "_day"); yield return AquaPicture(n + "_front", a, new Vector3(.25f, .25f, 1f), 1f); if (!night) yield return AquaPicture(n + "_side", a, new Vector3(1f, .45f, .35f), 1f); if (!night) yield return AquaPicture(n + "_back", a, new Vector3(-.5f, .7f, -1f), 1f); yield return AquaPicture(n + "_close", a, new Vector3(-.12f, .08f, 1f), .48f); AquaCheck(!night || a.Lamp != null && a.Lamp.enabled && a.Lamp.intensity > .3f, night ? a.Label + " is lit at night (" + (a.Lamp != null ? a.Lamp.intensity.ToString("F2") : "no light") + ")" : a.Label + ": pictures by day"); }
				yield return AquaPicture("all" + (night ? "_night" : "_day"), tanks[1], new Vector3(.1f, .5f, 1f), 5.2f);
			}
			AzureSkyHour(12f); yield return new WaitForSeconds(2f); foreach (AquaTank a in tanks) { AquaEmpty(a); yield return null; yield return null; yield return AquaPicture(a.Spec.Model.Substring(4).ToLowerInvariant() + "_empty", a, new Vector3(.35f, .3f, 1f), 1f); }
		}
		static IEnumerator AquaPicture(string name, AquaTank a, Vector3 dir, float close)
		{
			Camera cam = Camera.main; if (cam == null || a == null) yield break; yield return new WaitForEndOfFrame(); Vector3 up = a.transform.up, look = a.transform.TransformPoint(close < .9f ? new Vector3(0f, (a.Spec.Sand + a.Spec.Surface) / 2f, 0f) : a.Spec.BoxMiddle), eye = look + a.transform.TransformDirection(dir.normalized) * (Mathf.Max(a.Spec.BoxSize.x * .62f, a.Spec.BoxSize.y) * 2.35f + a.Spec.BoxSize.z * .5f) * close;
			Vector3 lp = cam.transform.localPosition; Quaternion lr = cam.transform.localRotation; float fov = cam.fieldOfView, near = cam.nearClipPlane; int mask = cam.cullingMask; List<Behaviour> drops = ScreenDrops(cam); foreach (Behaviour b in drops) b.enabled = false; foreach (Renderer r in cam.GetComponentsInChildren<Renderer>(true)) if (r.gameObject.layer != 0) cam.cullingMask &= ~(1 << r.gameObject.layer);
			string file = Path.GetFullPath(Path.Combine(DynamicIslands.assetpath, "shot_aqua_" + name + ".png"));
			try { cam.transform.position = eye; cam.transform.LookAt(look, up); cam.fieldOfView = 32f; cam.nearClipPlane = .03f; a.Move(.0001f); Texture2D pic = RenderCam(cam, 1600, 1000); File.WriteAllBytes(file, pic.EncodeToPNG()); UnityEngine.Object.Destroy(pic); Log("PICTURE " + file); }
			catch (Exception e) { AquaCheck(false, "picture " + name + ": " + e.Message); }
			finally { cam.transform.localPosition = lp; cam.transform.localRotation = lr; cam.fieldOfView = fov; cam.nearClipPlane = near; cam.cullingMask = mask; foreach (Behaviour b in drops) b.enabled = true; }
		}

		/// <summary>Six full large ones in sight: what their own code takes, what a frame takes with and without them, and no garbage.</summary>
		static IEnumerator AquaCost(Network_Player me, Vector3 deck)
		{
			// one of each, full, two metres before the player, at night with their lights: everything, and each part of it hidden in turn, over and over (the same second of the same sea); the middle frame of each counts
			// (the tanks of the other parts stand still and unseen meanwhile)
			List<AquaTank> others = AquaTank.All.Where(a => a.Placed).ToList(); foreach (AquaTank a in others) { a.enabled = false; if (a.Root != null) a.Root.gameObject.SetActive(false); } AzureSkyHour(0f); var three = new List<AquaTank>(); for (int i = 0; i < 3; i++) three.Add(AquaPut(me, AquaSpecs.All[i], deck + new Vector3(new[] { 1.6f, 3.0f, 5.2f }[i], 0f, 6.5f), 180f)); yield return AquaReady(three); if (three.Any(a => a == null)) { AquaCheck(false, "three placed"); yield break; } for (int i = 0; i < 3; i++) yield return AquaFill(three[i], i);
			Func<Vector3, Vector3> at = v => PetBody.Pivot.TransformPoint(deck + v); PlayerMove.To(me, at(new Vector3(3.6f, .2f, 4f))); yield return new WaitForSeconds(1f); LookAt(me, at(new Vector3(3.6f, .7f, 6.5f))); AquaTank.Always = false; yield return new WaitForSeconds(3f); int fish = three.Sum(a => a.Fishes.Count), bent = three.Sum(a => a.Fishes.Count(f => f.Skin != null && f.Skin.enabled));
			Log("  " + fish + " fish, " + bent + " of them bending, " + three.Count(a => a.Asleep) + " of 3 asleep, " + three.Count(a => a.Lamp != null && a.Lamp.enabled) + " lit, " + three[1].Away.ToString("F1") + " m away; points drawn: " + string.Join(", ", three.Select(a => a.Label.ToLowerInvariant() + " " + a.Model.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount) + " + fish " + a.Fishes.Sum(f => f.Body.Mesh.vertexCount)).ToArray()));
			var watch = new System.Diagnostics.Stopwatch(); GC.Collect(); long before = GC.GetTotalMemory(false); watch.Start(); for (int i = 0; i < 600; i++) foreach (AquaTank a in three) a.LiveForTest(1f / 60f); watch.Stop(); long garbage = GC.GetTotalMemory(false) - before; float own = (float)watch.Elapsed.TotalMilliseconds / 600f;
			AquaCheck(own < .3f, "of our own code " + own.ToString("F3") + " ms a frame"); AquaCheck(garbage < 100000, "garbage in 600 frames: " + garbage / 1024 + " KB");
			int sync = QualitySettings.vSyncCount, rate = Application.targetFrameRate; string[] what = { "all", "fish", "bubbles", "lights", "tanks and glass", "nothing there", "20 m away" }; int[] hide = { 0, 1, 2, 4, 8, 15, 0 }; var took = what.Select(x => new List<float>()).ToArray(); var gaps = what.Select(x => new List<float>()).ToArray(); var frames = new List<float>();
			try
			{
				QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
				for (int round = 0; round < 10; round++)
				{
					for (int k = 0; k < what.Length; k++)
					{
						AquaTank.TestHide = hide[k]; AquaTank.TestAway = k == 6 ? 20f : 0f; AquaTank.LookAgain(); yield return null; yield return null; if (k == 5) foreach (AquaTank a in three) a.enabled = false;
						for (int i = 0; i < 12; i++) yield return null; frames.Clear(); for (int i = 0; i < 40; i++) { yield return null; frames.Add(Time.unscaledDeltaTime * 1000f); } frames.Sort(); took[k].Add(frames[20]); foreach (AquaTank a in three) a.enabled = true;
					}
					for (int k = 0; k < what.Length; k++) gaps[k].Add(k == 0 || k == 6 ? took[k][round] - took[5][round] : took[0][round] - took[k][round]);
				}
			}
			finally { QualitySettings.vSyncCount = sync; Application.targetFrameRate = rate; AquaTank.TestHide = 0; AquaTank.TestAway = 0f; foreach (AquaTank a in three) a.enabled = true; AquaTank.LookAgain(); }
			Func<List<float>, float> mid = l => { l.Sort(); return (l[4] + l[5]) / 2f; }; float[] g = gaps.Select(mid).ToArray(); float bare = mid(took[5]); string parts = "fish " + g[1].ToString("F2") + ", bubbles " + g[2].ToString("F2") + ", lights " + g[3].ToString("F2") + ", tanks and glass " + g[4].ToString("F2") + " (a frame without them " + bare.ToString("F2") + " ms, from round to round +-" + ((gaps[0].Max() - gaps[0].Min()) / 2f).ToString("F2") + ")";
			AquaCheck(g[0] < .5f, "the three cost " + g[0].ToString("F2") + " ms a frame in all: " + parts); AquaCheck(g[6] < .15f, "from 20 m away " + g[6].ToString("F2") + " ms (only the tanks themselves are drawn)");
			LookAt(me, at(new Vector3(3.6f, .7f, -6f))); yield return new WaitForSeconds(1.5f); int asleep = three.Count(a => a.Asleep); AquaCheck(asleep == 3, "with the back to them " + asleep + " of 3 sleep"); foreach (AquaTank a in three) { AquaEmpty(a); BlockCreator.RemoveBlockNetwork(a.Block, null, true); } foreach (AquaTank a in others) if (a != null) { a.enabled = true; if (a.Root != null) a.Root.gameObject.SetActive(true); } AquaTank.Always = true; AzureSkyHour(12f); yield return new WaitForSeconds(.5f);
		}

		/// <summary>How many points of a small picture of a tank change when its fish are taken out of it: whether they are really drawn. The camera of the game as it is used for the pictures.</summary>
		static int AquaDrawn(AquaTank a)
		{
			Camera cam = Camera.main; if (cam == null || a == null || a.Root == null) return -1; Vector3 look = a.transform.TransformPoint(a.Spec.BoxMiddle), eye = look + a.transform.TransformDirection(new Vector3(.2f, .2f, 1f).normalized) * (Mathf.Max(a.Spec.BoxSize.x * .62f, a.Spec.BoxSize.y) * 2.35f + a.Spec.BoxSize.z * .5f); Vector3 lp = cam.transform.localPosition; Quaternion lr = cam.transform.localRotation; float fov = cam.fieldOfView, near = cam.nearClipPlane; Texture2D one = null, two = null; var on = a.Fishes.Where(f => f.Root.gameObject.activeSelf).ToList();
			try
			{
				cam.transform.position = eye; cam.transform.LookAt(look, a.transform.up); cam.fieldOfView = 32f; cam.nearClipPlane = .03f; one = RenderCam(cam, 640, 400); foreach (AquaTank.Shown f in on) f.Root.gameObject.SetActive(false); two = RenderCam(cam, 640, 400); Color32[] x = one.GetPixels32(), y = two.GetPixels32(); int n = 0; for (int i = 0; i < x.Length; i++) if (Mathf.Abs(x[i].r - y[i].r) + Mathf.Abs(x[i].g - y[i].g) + Mathf.Abs(x[i].b - y[i].b) > 24) n++; return n;
			}
			finally { foreach (AquaTank.Shown f in on) f.Root.gameObject.SetActive(true); cam.transform.localPosition = lp; cam.transform.localRotation = lr; cam.fieldOfView = fov; cam.nearClipPlane = near; if (one != null) UnityEngine.Object.Destroy(one); if (two != null) UnityEngine.Object.Destroy(two); }
		}
		/// <summary>The fish of a tank as a player beside it has them: all there, all drawn.</summary>
		static IEnumerator AquaShows(AquaTank a, string when)
		{
			yield return AquaSeen(a); yield return new WaitForEndOfFrame(); int kept = AquaWorld.Of(a.Index).Fish.Count, there = a.Fishes.Count(f => f.Root.gameObject.activeInHierarchy && (f.Skin != null && f.Skin.enabled || f.Stiff.enabled)); yield return new WaitForEndOfFrame(); AquaDrawn(a); yield return new WaitForEndOfFrame(); int points = AquaDrawn(a);
			AquaCheck(a.Fishes.Count == kept && there == kept && points > 25 * kept, a.Label + " " + when + ": " + kept + " fish kept, " + a.Fishes.Count + " shown, " + there + " switched on, " + points + " points of the picture are fish (" + a.Away.ToString("F1") + " m away" + (a.Far ? ", FAR" : "") + ")"); string[] stiff = a.Fishes.Where(f => !f.Body.Bends).Select(f => f.Fish.Kind.Label).ToArray(); AquaCheck(stiff.Length == 0, a.Label + ": none of them is stiff" + (stiff.Length > 0 ? ", but " + string.Join(", ", stiff) : ""));
		}

		static IEnumerator AquaLoadedRoutine()
		{
			aquaWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); if (!CvInTestWorld("aquariums") || me == null) { AquaCheck(false, "in a test world"); AquaDone("loaded"); yield break; } string[] kept = File.Exists(AquaFile) ? File.ReadAllLines(AquaFile) : new string[0]; AquaCheck(kept.Length == 3, kept.Length + " tanks remembered (CIAquarium keep)");
			for (float w = 0f; w < 90f && AquaTank.All.Count(a => a.Placed && a.Model != null && AquaWorld.Of(a.Index) != null) < 3; w += Time.unscaledDeltaTime) yield return null; List<AquaTank> tanks = AquaTank.All.Where(a => a.Placed).ToList(); AquaCheck(tanks.Count == 3, tanks.Count + " tanks on the raft"); Func<string, string> fish = l => { string[] f = l.Split('=')[1].Split(':'); return f[0] + ":" + f[1] + ":" + string.Join(";", f[5].Split(';').Select(x => { string[] p = x.Split(','); return p[0] + "," + p[1]; }).ToArray()); };
			string[] now = AquaWorld.WriteLines().Select(fish).ToArray(); foreach (string k in kept) AquaCheck(now.Contains(fish(k)), "the same fish: " + fish(k)); 
			// (by the rules a player has, nothing kept awake for the test: as it is right after loading, then from beside them, then after a walk)
			Camera main = Camera.main; foreach (AquaTank a in tanks) Log("  right after loading: " + a.Label + " " + a.Fishes.Count + " fish, " + a.Fishes.Count(f => f.Root.gameObject.activeInHierarchy) + " switched on, " + a.Away.ToString("F1") + " m away (camera " + (main != null ? (main.transform.position - a.transform.position).magnitude.ToString("F1") : "none") + ", player " + (me.transform.position - a.transform.position).magnitude.ToString("F1") + ")" + (a.Far ? ", FAR" : "") + (a.Asleep ? ", asleep" : ""));
			if (tanks.Count > 0) { AquaTank mid = tanks.OrderBy(a => a.transform.localPosition.x).ElementAt(tanks.Count / 2); PlayerMove.To(me, mid.transform.TransformPoint(new Vector3(0f, .2f, 2.2f))); yield return new WaitForSeconds(1f); LookAt(me, mid.transform.TransformPoint(mid.Spec.BoxMiddle)); yield return new WaitForSeconds(1.5f); } foreach (AquaTank a in tanks) yield return AquaShows(a, "after loading");
			AquaTank.TestAway = 60f; yield return new WaitForSeconds(1.5f); AquaCheck(tanks.All(a => a.Far && a.Asleep && a.Fishes.All(f => !f.Root.gameObject.activeInHierarchy)), "the player walks away: the tanks sleep, their fish aren't drawn"); AquaTank.TestAway = 0f; yield return new WaitForSeconds(1.5f); foreach (AquaTank a in tanks) yield return AquaShows(a, "after a walk");
			AquaTank.Always = true; yield return new WaitForSeconds(1f); foreach (AquaTank a in tanks) { yield return AquaPicture("loaded_" + a.Spec.Model.Substring(4).ToLowerInvariant(), a, new Vector3(.3f, .3f, 1f), 1f); }
			me.Inventory.Clear(); yield return null; AquaTank big = tanks.FirstOrDefault(a => a.Spec == AquaSpecs.Large); if (big != null) { AquaWorld.Tank t = AquaWorld.Of(big.Index); AquaWorld.Fish f = t.Fish.First(x => x.Grown); int n = t.Fish.Count; AquaWorld.TakeOut(big.Index, f.Id); yield return new WaitForSeconds(1f); AquaCheck(AquaWorld.Of(big.Index).Fish.Count == n - 1 && me.Inventory.GetItemCount(f.Item) == 1, "a " + AquaWorld.LabelOf(f.Item) + " taken out: " + AquaWorld.LastAnswer); } AquaTank.Always = false; AquaDone("loaded");
		}

		static IEnumerator AquaMp(string[] args)
		{
			aquaWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); if (!CvInTestWorld("aquariums") || me == null) { Fail("aquariums mp: in a test world"); yield break; } string what = args.Length > 0 ? args[0] : "list"; List<AquaTank> tanks = AquaTank.All.Where(a => a.Placed && AquaWorld.Of(a.Index) != null).OrderBy(a => a.Index).ToList(); Func<int> raw = () => AquaSpecs.Kinds.Sum(k => me.Inventory.GetItemCount(k.Item)); int had = raw(); AquaWorld.LastAnswer = "";
			if (what == "list" || tanks.Count == 0) { yield return new WaitForSeconds(1f); foreach (AquaTank a in tanks) Log("  #" + a.Index + " " + a.Label + " " + AquaHolds(a) + ", shown " + (a.Asleep && a.Model == null ? "not yet" : a.Fishes.Count.ToString())); Log((tanks.Count > 0 ? "PASS" : "FAIL") + ": aquariums mp list, " + tanks.Count + " tanks"); yield break; }
			if (what == "bag") { Log("PASS: aquariums mp bag, " + had + " raw fish: " + string.Join(", ", AquaSpecs.Kinds.Where(k => me.Inventory.GetItemCount(k.Item) > 0).Select(k => k.Item + " " + me.Inventory.GetItemCount(k.Item)).ToArray())); yield break; }
			if (what == "put") { AquaSpecs.Kind k = AquaSpecs.KindOf(args.Length > 1 ? args[1] : "Raw_Mackerel"); AquaTank a = k == null ? null : tanks.FirstOrDefault(t => AquaSpecs.Fits(t.Spec, k) && AquaWorld.Of(t.Index).Used + k.Places <= t.Spec.Places); if (a == null) { Fail("aquariums mp put: no such fish or no room"); yield break; } GrHold(me, k.Item); yield return new WaitForSeconds(.5f); had = raw(); AquaWorld.GiveIn("in", a.Index, me); }
			else if (what == "feed") { GrHold(me, "Raw_Potato"); yield return new WaitForSeconds(.5f); had = raw(); AquaTank a = tanks.FirstOrDefault(t => AquaWorld.Of(t.Index).Fish.Count > 0); if (a == null) { Fail("aquariums mp feed: no fish"); yield break; } AquaWorld.GiveIn("feed", a.Index, me); }
			else { AquaTank a = tanks.FirstOrDefault(t => AquaWorld.Of(t.Index).Fish.Any(f => f.Grown)); if (a == null) { Fail("aquariums mp take: no fish"); yield break; } AquaWorld.TakeOut(a.Index, AquaWorld.Of(a.Index).Fish.Where(f => f.Grown).Min(f => f.Id)); }
			for (float w = 0f; w < 25f && AquaWorld.LastAnswer == ""; w += Time.unscaledDeltaTime) yield return null; yield return new WaitForSeconds(.5f); int now = raw(); bool yes = AquaWorld.LastAnswer.EndsWith(" yes", StringComparison.Ordinal), right = now - had == (!yes || what == "feed" ? 0 : what == "put" ? -1 : 1);
			Log((right && AquaWorld.LastAnswer.Length > 0 ? "PASS" : "FAIL") + ": aquariums mp " + what + ", the host says '" + AquaWorld.LastAnswer + "', raw fish in the bag " + had + " -> " + now);
		}
	}
}
