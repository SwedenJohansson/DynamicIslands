using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>Tests of the nineteen new fish (NewFish): registered, how often the rod brings them, grilled, eaten, in pots, tanks, trays and on trophy boards, still there after a load.</summary>
	public static partial class DevTests
	{
		static readonly List<string> fishWrong = new List<string>();
		static void FishCheck(bool good, string what) { if (!good) fishWrong.Add(what); Log((good ? "  ok: " : "  WRONG: ") + what); }
		static void FishDone(string what) { if (fishWrong.Count == 0) Log("PASS: new fish " + what); else Fail("new fish " + what + ": " + string.Join("; ", fishWrong.Take(12).ToArray())); Debug.Log("[fish] DONE"); }

		[ConsoleCommand(name: "CIFish", docs: "Dev, world 'CI ...' (host): the 19 new fish, all parts or those named: items, catch (200000 draws from Raft's rod, with no time or place that a fish likes), likes (200000 draws in each condition, and the average over a voyage), book (weights, messages, records, the save lines, the journal's page: shot_fish_book_1 to _3), grill (every cooking stand; pictures shot_fish_<stand>_<n>_raw and _done), eat, pot (recipes), fuel, tray (shot_fish_tray), board (shot_fish_boards), hand (shot_fish_hand_...), keep (a grill, two boards and a tray stay: CISave, CILoadWorld, then CIFishLoaded). 'nopics': no pictures")]
		public static void FishCommand(string[] args) { StartTest(FishRoutine(args ?? new string[0])); }

		[ConsoleCommand(name: "CIFishLoaded", docs: "Dev, after 'CIFish keep', CISave and CILoadWorld: the raw cod still lies on its grill, the fish still hang on their boards, all with their models; the cod is done and taken")]
		public static void FishLoadedCommand() { StartTest(FishLoadedRoutine()); }

		static IEnumerator FishRoutine(string[] args)
		{
			fishWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); bool pics = !args.Contains("nopics"); string[] some = args.Where(a => a != "nopics").ToArray();
			if (!CvInTestWorld("new fish") || !Raft_Network.IsHost || me == null) { FishCheck(false, "host, in a test world"); FishDone("checked"); yield break; }
			Func<string, bool> part = p => some.Length == 0 || some.Contains(p); yield return EnsureAlive(); KeepAlive(me); AzureSkyHour(12f);
			if (part("items")) yield return FishItems(); if (NewFish.Items.Any(u => u.Item == null)) { FishDone("checked"); yield break; }
			if (part("catch")) { NewFish.Even = true; yield return FishCatch(me); NewFish.Even = false; }
			if (part("likes")) yield return FishLikes(me);
			if (part("book")) yield return FishBook(me, pics);
			if (part("eat")) FishEat(me);
			if (part("pot")) yield return FishPot();
			if (part("fuel")) yield return FishFuel();
			if (part("tray")) yield return FishTray(me, pics);
			if (part("grill")) yield return FishGrill(me, pics);
			if (part("board")) yield return FishBoard(me, pics);
			if (part("hand")) yield return FishHand(me, pics);
			if (part("keep")) yield return FishKeep(me);
			FishDone(some.Length == 0 ? "checked" : string.Join(" ", some));
		}

		static IEnumerator FishItems()
		{
			FishCheck(NewFish.Items.Count == 38 && NewFish.Kinds.Length == 19 && NewFish.Items.Select(u => u.Index).SequenceEqual(Enumerable.Range(29350, 30).Concat(Enumerable.Range(29390, 8))), "38 items, 29350 to 29379 and 29390 to 29397");
			var pictures = new Dictionary<string, string>(); var meshes = new Dictionary<Mesh, string>(); var skins = new Dictionary<Material, string>(); List<Item_Base> all = ItemManager.GetAllItems();
			foreach (ExtraUpgrades.Upgrade u in NewFish.Items)
			{
				Item_Base it = u.Item; if (it == null) { FishCheck(false, u.Name + " is not made"); continue; }
				Sprite s = it.settings_Inventory.Sprite; byte[] png = RaftIslands.ModFile(MonsterLooks.Folder + "/" + u.Icon + "_i.png"); string sum = png == null ? null : Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(png)), twin = null; if (sum != null) { pictures.TryGetValue(sum, out twin); pictures[sum] = u.Name; }
				MonsterLooks.Look look = MonsterLooks.Want(u.Model, true); for (float t = 0f; t < 20f && !look.Ready && !look.Failed; t += Time.deltaTime) yield return null;
				string mesh = null, skin = null; if (look.Mesh != null) { meshes.TryGetValue(look.Mesh, out mesh); meshes[look.Mesh] = u.Name; } if (look.Material != null) { skins.TryGetValue(look.Material, out skin); skins[look.Material] = u.Name; }
				FishCheck(ItemManager.GetItemByIndex(u.Index) == it && ItemManager.GetItemByName(u.Name) == it && all.Count(x => x != null && x.UniqueIndex == u.Index) == 1 && it.settings_Inventory.DisplayName == u.Display && ContentCatalog.ItemExists(u.Name) && it.settings_Inventory.StackSize == u.Base.settings_Inventory.StackSize
					&& s != null && s.texture.width == 256 && sum != null && twin == null && look.Mesh != null && look.Mesh.vertexCount > 500 && mesh == null && look.Material != null && skin == null,
					u.Index + " " + u.Name + " '" + it.settings_Inventory.DisplayName + "', stack " + it.settings_Inventory.StackSize + ", bites " + it.MaxUses + ", its own picture" + (twin != null ? " (the same as " + twin + ")" : "") + ", " + (look.Mesh != null ? look.Mesh.vertexCount + " points " + look.Mesh.bounds.size.ToString("F2") : "NO MESH") + (mesh != null ? " (the same as " + mesh + ")" : ""));
			}
			foreach (NewFish.Kind k in NewFish.Kinds.Where(k => k.Raw.Item != null && k.Done.Item != null))
			{
				Cost c = k.Raw.Item.settings_cookable.CookingResult, plain = k.Raw.Base.settings_cookable.CookingResult; ItemInstance_Consumeable raw = k.Raw.Item.settings_consumeable, done = k.Done.Item.settings_consumeable;
				FishCheck(c != null && c.item == k.Done.Item && plain != null && plain.item != k.Done.Item && raw.IsRaw && !done.IsRaw && k.Raw.Item.settings_cookable.CookingSlotsRequired == k.Raw.Base.settings_cookable.CookingSlotsRequired,
					k.Label + ": raw " + raw.HungerYield + " (thirst " + raw.ThirstYield + "), grilled in " + k.Raw.Item.settings_cookable.CookingTime + " s: " + k.Done.Item.MaxUses + " x " + done.HungerYield + " + " + done.BonusHungerYield + ", thirst " + done.ThirstYield + " (Raft's " + plain.item.UniqueName + ": " + plain.item.MaxUses + " x " + plain.item.settings_consumeable.HungerYield + ")");
			}
			List<string> names = QuestSteps.FishNames(); FishCheck(NewFish.Kinds.All(k => names.Contains(k.RawName) && QuestSteps.IsFish(k.RawName) && !QuestSteps.IsFish(k.DoneName)), "all 19 in the list of the quest step 'catch fish' (" + names.Count + " there)");
		}

		/// <summary>200000 draws the way Raft's rod makes them: each new fish's share, and nothing else touched.</summary>
		static IEnumerator FishCatch(Network_Player me)
		{
			FishingBaitHandler h = me.GetComponentsInChildren<FishingRod>(true).Select(r => Traverse.Create(r).Field("fishingBaitHandler").GetValue<FishingBaitHandler>()).FirstOrDefault(x => x != null); if (h == null) { FishCheck(false, "no rod"); yield break; }
			if (OreHand.Draws() > 0) { FishCheck(false, "a lure or the emerald rod is carried: put it away"); yield break; }
			const int rolls = 200000; var got = new Dictionary<string, int>(); float from = Time.realtimeSinceStartup;
			for (int i = 0; i < rolls; i++) { Item_Base x = h.GetRandomItemFromCurrentBaitPool(false); string n = x != null ? x.UniqueName : "(nothing)"; int c; got.TryGetValue(n, out c); got[n] = c + 1; if (i % 4000 == 3999) yield return null; }
			Log("  " + rolls + " catches in " + (Time.realtimeSinceStartup - from).ToString("F1") + " s: " + string.Join(", ", got.OrderByDescending(g => g.Value).Select(g => g.Key + " " + (100f * g.Value / rolls).ToString("F2") + "%").ToArray()));
			int fish = got.Where(g => NewFish.IsOwn(g.Key) || NewFish.RawOf(g.Key) != null).Sum(g => g.Value), ours = got.Where(g => NewFish.RawOf(g.Key) != null).Sum(g => g.Value), junk = rolls - fish;
			foreach (NewFish.Kind k in NewFish.Kinds) { int n; got.TryGetValue(k.RawName, out n); float want = fish * k.Chance / 100f; FishCheck(Mathf.Abs(n - want) < 5f * Mathf.Sqrt(want), k.Label + ": " + (100f * n / fish).ToString("F2") + "% of the fish (meant " + k.Chance + "%), " + (100f * n / rolls).ToString("F2") + "% of all catches"); }
			FishCheck(Mathf.Abs(100f * ours / fish - NewFish.Kinds.Sum(k => k.Chance)) < 1f, "all new ones " + (100f * ours / fish).ToString("F1") + "% of the fish, " + (100f * ours / rolls).ToString("F1") + "% of all catches"); FishCheck(junk > rolls * 0.03f && junk < rolls * 0.065f, "what is no fish is as often there as in Raft: " + (100f * junk / rolls).ToString("F2") + "%");
			List<string> known = QuestSteps.FishNames(); FishCheck(got.Keys.All(known.Contains), "everything else is Raft's own" + string.Join("", got.Keys.Where(n => !known.Contains(n)).Select(n => " - not " + n).ToArray()));
			// what is not one of Raft's fish is never swapped; after a lure's good draw only something better takes its place
			Item_Base salmon = ItemManager.GetItemByName("Raw_Salmon"), herring = ItemManager.GetItemByName("Raw_Herring"); int[] keep = new int[2]; int worse = 0, moon = 0;
			foreach (string n in new[] { "Scrap", "Placeable_GlassCandle", "TrophyFish_T3_Lionfish", "Raw_Shark" }) { Item_Base x = ItemManager.GetItemByName(n); bool same = true; for (int i = 0; i < 2000; i++) same &= NewFish.Roll(x, false) == x; if (x != null) FishCheck(same, n + " is never swapped"); }
			for (int i = 0; i < 60000; i++) { Item_Base a = NewFish.Roll(salmon, true), b = NewFish.Roll(herring, true); if (a == salmon) keep[0]++; else { NewFish.Kind k = NewFish.RawOf(a.UniqueName); if (k == null || k.AllFood < 90f) worse++; if (k != null && k.Name == "Moonfish") moon++; } if (b == herring) keep[1]++; }
			FishCheck(worse == 0 && moon > 25 && moon < 105, "a salmon the lure picked only gives way to a better one: kept " + (keep[0] / 600f).ToString("F1") + "%, moonfish " + (moon / 600f).ToString("F2") + "%; a herring kept " + (keep[1] / 600f).ToString("F1") + "%");
		}

		/// <summary>Each eaten as Raft eats it, from an empty stomach.</summary>
		static void FishEat(Network_Player me)
		{
			Func<string, string, Stat> stat = (which, side) => Traverse.Create(Traverse.Create(me.Stats).Field(which).GetValue<object>()).Field(side).GetValue<Stat>();
			Func<string, string, float> target = (which, side) => Traverse.Create(stat(which, side)).Field("statTarget").GetValue<Stat>().Value;
			Action empty = () => { foreach (string w in new[] { "stat_hunger", "stat_thirst" }) foreach (string s in new[] { "normalConsumable", "bonusConsumable" }) { Stat x = stat(w, s); float v = s[0] == 'b' ? 0f : w == "stat_thirst" ? 30f : 5f; x.Value = v; Traverse.Create(x).Field("statTarget").GetValue<Stat>().Value = v; } };
			Func<Item_Base, float[]> bite = i => { empty(); float h = target("stat_hunger", "normalConsumable"), b = target("stat_hunger", "bonusConsumable"), t = target("stat_thirst", "normalConsumable"); me.Stats.Consume(i); return new[] { target("stat_hunger", "normalConsumable") - h, target("stat_hunger", "bonusConsumable") - b, target("stat_thirst", "normalConsumable") - t }; };
			foreach (NewFish.Kind k in NewFish.Kinds)
				foreach (ExtraUpgrades.Upgrade u in new[] { k.Raw, k.Done })
				{
					// (Raft makes a little more or less of food as one is hungry: as much as of its own fish)
					float[] a = bite(u.Item), r = bite(u.Base); float of = r[0] / u.Base.settings_consumeable.HungerYield; ItemInstance_Consumeable c = u.Item.settings_consumeable; float food = c.BonusHungerYield > 0f ? c.HungerYield : c.HungerYield * of;
					FishCheck(Mathf.Abs(a[0] - food) < 0.6f && Mathf.Abs(a[1] - c.BonusHungerYield) < 0.6f && (c.ThirstYield > 0f ? a[2] > 1f : c.ThirstYield < 0f ? a[2] < -1f : Mathf.Abs(a[2]) < 0.1f), u.Name + ": a bite gives " + a[0].ToString("F1") + " hunger, " + a[1].ToString("F1") + " more on top, " + a[2].ToString("F1") + " thirst (" + u.Base.UniqueName + " " + r[0].ToString("F1") + ", " + r[2].ToString("F1") + ")");
				}
			KeepAlive(me);
		}

		static IEnumerator FishPot()
		{
			int n = 0; SO_CookingTable_Recipe[] recipes = Resources.FindObjectsOfTypeAll<SO_CookingTable_Recipe>(); var used = new HashSet<string>();
			foreach (SO_CookingTable_Recipe r in recipes.Where(x => FishDishes.Of(x) == null)) // (Raft's own)
			{
				CostMultiple[] cost = Traverse.Create(r).Field("recipeCost").GetValue<CostMultiple[]>(); if (cost == null) continue;
				foreach (NewFish.Kind k in NewFish.Kinds)
				{
					if (!cost.Any(c => c.items.Contains(k.Raw.Base))) continue; var pot = new List<Item_Base>(); int ours = 0;
					foreach (CostMultiple c in cost) for (int i = 0; i < c.amount; i++) if (c.items.Contains(k.Raw.Base)) { pot.Add(k.Raw.Item); ours++; } else pot.Add(c.items[0]);
					bool ok = r.DoesIngredientsCompleteRecipe(pot.ToArray()); used.Add(k.Name); n++; if (!ok || k.Name == "Cod" || k.Name == "Sardine" || k.Name == "Moonfish") FishCheck(ok, r.name + " with " + ours + " " + k.RawName);
				}
			}
			FishCheck(n > 0 && used.Count == 19, n + " recipes made with new fish, " + used.Count + " of 19 of use in one");
			Item_Base table = ItemManager.GetAllItems().FirstOrDefault(i => i != null && i.settings_buildable != null && i.settings_buildable.GetBlockPrefabs() != null && i.settings_buildable.GetBlockPrefabs().Any(p => p != null && p.GetComponentInChildren<CookingTable>(true) != null) && !i.UniqueName.StartsWith("DI_", StringComparison.Ordinal));
			Block b = table != null ? FishBlock(table.UniqueName, new Vector3(0f, 30f, 0f)) : null; if (b == null) { FishCheck(false, "no cooking pot"); yield break; } yield return new WaitForSeconds(0.5f);
			CookingTable_Slot slot = b.GetComponentInChildren<CookingTable_Slot>(true); ItemObjectEnabler shows = Traverse.Create(slot).Field("objectEnabler").GetValue<ItemObjectEnabler>(); var no = new List<string>(); int seen = 0;
			foreach (NewFish.Kind k in NewFish.Kinds)
			{
				if (!shows.DoesAcceptItem(k.Raw.Item)) { no.Add(k.Name + (shows.DoesAcceptItem(k.Raw.Base) ? "" : " (nor " + k.Raw.Base.UniqueName + ")")); continue; }
				shows.ActivateModel(k.Raw.Item); for (float t = 0f; t < 10f && !FishSeen(slot.transform, k.Model); t += Time.deltaTime) yield return null; if (FishSeen(slot.transform, k.Model)) seen++;
			}
			FishCheck(no.Count == 0 && seen == 19, table.UniqueName + " takes all 19 and shows " + seen + (no.Count > 0 ? "; not " + string.Join(", ", no.ToArray()) : "")); FishAway(b);
		}

		static IEnumerator FishFuel()
		{
			foreach (string name in new[] { "Placeable_BiofuelExtractor", "Placeable_BiofuelExtractor_Advanced", "DI_FastRefiner" })
			{
				if (ItemManager.GetItemByName(name) == null) { Log("  (no " + name + ")"); continue; } yield return new WaitForSeconds(0.3f); Block b = FishBlock(name, new Vector3(0f, 36f, 0f)); if (b == null) { FishCheck(false, name + " not placed"); continue; } yield return null; yield return null; if (b == null) { FishCheck(false, name + ": gone right after it was placed (the test's spot)"); continue; } bool any = false;
				foreach (Tank t in b.GetComponentsInChildren<Tank>(true))
				{
					var takes = Traverse.Create(t).Field("acceptableTypes").GetValue<List<Item_Base>>(); if (takes == null || !takes.Any(i => i != null && i.UniqueName == "Raw_Herring")) continue; any = true;
					var bad = NewFish.Kinds.Where(k => !takes.Contains(k.Raw.Item) || takes.Contains(k.Done.Item)).Select(k => k.Name).ToList(); var worth = NewFish.Kinds.Select(k => new { k, own = LiquidFuelManager.GetFilteredFuelValueSoFromItem(k.Raw.Item, t.tankFiltrationType), like = LiquidFuelManager.GetFilteredFuelValueSoFromItem(k.Raw.Base, t.tankFiltrationType) }).ToList();
					FishCheck(bad.Count == 0 && worth.All(w => w.own != null && w.like != null && w.own != w.like && w.own.itemType == w.k.Raw.Item && w.own.fuelValueOfType == w.like.fuelValueOfType), name + " takes " + (19 - bad.Count) + " of 19 raw ones: " + string.Join(", ", worth.Select(w => w.k.Name + " " + (w.own != null ? w.own.fuelValueOfType.ToString() : "none")).ToArray()));
				}
				FishCheck(any, name + ": its tank for fish"); FishAway(b);
			}
		}

		static IEnumerator FishTray(Network_Player me, bool pics)
		{
			FishCheck(NewFish.Items.All(u => PetWorld.Fits(u.Item, true) && !PetWorld.Fits(u.Item, false)), "the meat tray takes all 38, the greens tray none");
			var row = new GameObject("CI_FishRow"); row.transform.position = me.transform.position + new Vector3(0f, 12f, 0f); int laid = 0; float x = 0f;
			foreach (ExtraUpgrades.Upgrade u in NewFish.Items.OrderBy(u => NewFish.Of(u.Name).RawName).ThenBy(u => u.Index)) { var at = new GameObject(u.Name); at.transform.SetParent(row.transform, false); at.transform.localPosition = new Vector3(laid / 2 % 5 * 0.45f, 0f, laid / 10 * 0.9f + laid % 2 * 0.42f); if (ItemModels.Put(at.transform, u.Item, 0.30f) && ItemModels.Last == "fish") laid++; }
			for (; x < 20f && row.GetComponentsInChildren<GearPart>().Any(p => !p.Shown); x += Time.deltaTime) yield return null;
			List<Renderer> seen = row.GetComponentsInChildren<Renderer>().ToList(); float low = seen.Min(r => r.bounds.min.y) - row.transform.position.y, high = seen.Max(r => r.bounds.max.y) - row.transform.position.y;
			FishCheck(laid == 38 && row.GetComponentsInChildren<GearPart>().Count(p => p.Shown) == 38 && low > -0.07f && high < 0.12f, laid + " laid in a tray, " + row.GetComponentsInChildren<GearPart>().Count(p => p.Shown) + " seen; from " + low.ToString("F3") + " to " + high.ToString("F3") + " m");
			if (pics) { Vector3 mid = row.transform.position + new Vector3(0.9f, 0f, 1.5f); yield return CameraShot(mid + new Vector3(0f, 3.4f, -1.1f), mid, "fish_tray"); } UnityEngine.Object.Destroy(row);
			Block tray = FishBlock(PetItems.TrayMeat, new Vector3(0f, 30f, 0f)); PetThing t = tray != null ? tray.GetComponentInChildren<PetThing>(true) : null; if (t == null) { FishCheck(false, "no tray"); yield break; }
			// (a tray knows its block only when its model has come, and nobody can use it before: the first one of a session takes longer than the half second waited here, 12-30)
			float came = 0f; for (; came < 20f && t != null && (!t.Placed || t.Index == 0); came += Time.deltaTime) yield return null; if (t == null || !t.Placed || t.Index == 0) { FishCheck(false, "a tray to use: " + (t == null ? "gone " + came.ToString("F1") + " s after it was placed (the test's spot)" : "not ready after 20 s (placed " + t.Placed + ", number " + t.Index + ")")); FishAway(tray); yield break; }
			me.Inventory.Clear(); GrHold(me, "DI_Raw_Sardine"); yield return new WaitForSeconds(0.4f); uint number = t.Index; int had = PetWorld.Holds(number), bag = me.Inventory.GetItemCount("DI_Raw_Sardine"); ItemInstance held = me.Inventory.GetSelectedHotbarItem(); string hand = held != null ? held.UniqueName : "nothing"; bool used = t.UseForTest(); yield return new WaitForSeconds(0.3f); int now = PetWorld.Holds(number), left = me.Inventory.GetItemCount("DI_Raw_Sardine");
			FishCheck(used && now == had + 1 && left == bag - 1, "a sardine put in a tray from the hand: in the hand " + hand + ", used " + used + ", the tray held " + had + " and now " + now + ", the bag " + bag + " and now " + left + (t == null ? ", THE TRAY IS GONE" : "") + "; ready after " + came.ToString("F1") + " s"); FishAway(tray);
		}

		/// <summary>On every cooking stand that takes Raft's: as many as have room, looked at raw, cooked, looked at again, taken.</summary>
		static IEnumerator FishGrill(Network_Player me, bool pics)
		{
			List<Item_Base> stands = ItemManager.GetAllItems().Where(i => i != null && i.settings_buildable != null && i.settings_buildable.GetBlockPrefabs() != null && i.settings_buildable.GetBlockPrefabs().Any(b => b is Block_CookingStand && b.GetComponentInChildren<CookingSlot>(true) != null)).ToList(); int x = 0; var cooked = new HashSet<string>();
			foreach (Item_Base s in stands)
			{
				Block_CookingStand b = FishBlock(s.UniqueName, new Vector3(6f * x++, 30f, 0f)) as Block_CookingStand; if (b == null) { Log("  (" + s.UniqueName + " not placed)"); continue; } yield return null; yield return null;
				List<NewFish.Kind> left = NewFish.Kinds.Where(k => b.cookingSlots.Any(c => c != null && c.CanCookItem(k.Raw.Base))).ToList(), none = NewFish.Kinds.Except(left).ToList(); if (left.Count == 0) { Log("  (" + s.UniqueName + " cooks no fish)"); FishAway(b); continue; }
				FishCheck(none.All(k => !b.cookingSlots.Any(c => c != null && c.CanCookItem(k.Raw.Item))), s.UniqueName + " takes " + left.Count + " of 19" + (none.Count > 0 ? "; too big for it, as Raft's: " + string.Join(", ", none.Select(k => k.Name).ToArray()) : "")); int round = 0; float small = float.NaN;
				while (left.Count > 0)
				{
					var on = new List<KeyValuePair<NewFish.Kind, CookingSlot[]>>(); string bad = "";
					foreach (NewFish.Kind k in left.ToList())
					{
						CookingSlot[] slots = b.GetCookingSlotsForItem(k.Raw.Item); if (slots == null || slots.Length == 0 || slots[0] == null) continue;
						me.Inventory.Clear(); GrHold(me, k.RawName); yield return new WaitForSeconds(0.2f); int had = me.Inventory.GetItemCount(k.RawName); b.InsertItem(k.Raw.Item, slots, me); yield return null; if (me.Inventory.GetItemCount(k.RawName) != had - 1) bad += " " + k.Name + " not taken from the hand;"; on.Add(new KeyValuePair<NewFish.Kind, CookingSlot[]>(k, slots)); left.Remove(k);
					}
					if (on.Count == 0) { FishCheck(false, s.UniqueName + " has no room for " + string.Join(", ", left.Select(k => k.Name).ToArray())); break; }
					round++; yield return FishWait(b.transform, on.Select(o => o.Key.Model)); foreach (var o in on) if (!FishSeen(b.transform, o.Key.Model)) bad += " " + o.Key.Name + " not seen raw;"; FishLies(b, on, s.UniqueName + " " + round, ref small); if (pics) yield return CameraShot(b.transform.position + new Vector3(0.4f, 1.9f, 1.05f), b.transform.position + new Vector3(0f, 0.85f, 0f), "fish_" + s.UniqueName.Replace("Placeable_", "") + "_" + round + "_raw");
					foreach (var o in on) { CookingSlot c = o.Value[0]; c.ForceSetTimer(o.Key.Raw.Item.settings_cookable.CookingTime * 3f + 60f); for (int f = 0; f < 5 && !c.IsComplete; f++) { c.UpdateSlot(); yield return null; } if (!c.IsComplete) bad += " " + o.Key.Name + " not done;"; }
					yield return FishWait(b.transform, on.Select(o => o.Key.Model + "Cooked")); foreach (var o in on) if (!FishSeen(b.transform, o.Key.Model + "Cooked") || FishSeen(b.transform, o.Key.Model)) bad += " " + o.Key.Name + " not seen done;"; if (pics) yield return CameraShot(b.transform.position + new Vector3(0.4f, 1.9f, 1.05f), b.transform.position + new Vector3(0f, 0.85f, 0f), "fish_" + s.UniqueName.Replace("Placeable_", "") + "_" + round + "_done");
					foreach (var o in on) { int c0 = me.Inventory.GetItemCount(o.Key.DoneName); b.CollectItem(o.Value[0], me); yield return null; if (me.Inventory.GetItemCount(o.Key.DoneName) != c0 + 1) bad += " " + o.Key.Name + " not got grilled;"; else cooked.Add(o.Key.Name); }
					FishCheck(bad == "" && b.GetComponentsInChildren<GearPart>(false).Length == 0, s.UniqueName + " " + round + ": " + string.Join(", ", on.Select(o => o.Key.Name).ToArray()) + " put on, seen raw, cooked, seen done, taken" + bad);
				}
				FishAway(b);
			}
			FishCheck(cooked.Count == 19, cooked.Count + " of 19 cooked on some grill"); me.Inventory.Clear();
		}
		/// <summary>The large ones lie on their side: level, and how deep (their lowest point over that of the smaller ones on the same stand; an upper shelf is about 0.2 m over the rest).</summary>
		static void FishLies(Block_CookingStand b, List<KeyValuePair<NewFish.Kind, CookingSlot[]>> on, string where, ref float small)
		{
			var seen = b.GetComponentsInChildren<GearPart>(false).Where(p => p.Shown && p.GetComponentInParent<FishPart>() != null).ToList(); Func<GearPart, float> low = p => FishLow(p);
			foreach (var o in on.Where(o => o.Key.Base != "Raw_Salmon")) { GearPart p = seen.FirstOrDefault(x => x.Model == o.Key.Model); if (p != null) small = float.IsNaN(small) ? low(p) : Mathf.Min(small, low(p)); }
			foreach (var o in on.Where(o => o.Key.Base == "Raw_Salmon"))
			{
				GearPart p = seen.FirstOrDefault(x => x.Model == o.Key.Model); if (p == null) continue; Transform t = p.GetComponentInParent<FishPart>().transform; Vector3 up = o.Value[0].transform.up;
				float nose = 90f - Vector3.Angle(t.forward, up), side = Vector3.Angle(t.right, up); side = Mathf.Min(side, 180f - side); float mid = Vector3.Dot(t.position - b.transform.position, up);
				FishCheck(Mathf.Abs(nose) < 8f && side < 8f, where + ": " + o.Key.Name + " lies on its side, nose " + nose.ToString("F1") + " degrees over level, leaning " + side.ToString("F1") + "; its middle " + mid.ToString("F2") + " m up, lowest point " + low(p).ToString("F2") + " m" + (float.IsNaN(small) ? " (no small ones here yet)" : ", " + ((low(p) - small) * 100f).ToString("F0") + " cm over the small ones'"));
			}
		}
		/// <summary>The lowest point of what a part shows, over the raft.</summary>
		static float FishLow(GearPart p)
		{
			MeshFilter f = p.GetComponent<MeshFilter>(); Transform raft = p.GetComponentInParent<Block>().transform; if (f == null || f.sharedMesh == null) return p.GetComponent<Renderer>().bounds.min.y - raft.position.y;
			float low = float.MaxValue; if (f.sharedMesh.isReadable) foreach (Vector3 v in f.sharedMesh.vertices) low = Mathf.Min(low, Vector3.Dot(p.transform.TransformPoint(v) - raft.position, raft.up)); else low = p.GetComponent<Renderer>().bounds.min.y - raft.position.y; return low;
		}
		static bool FishSeen(Transform on, string model) { return on != null && on.GetComponentsInChildren<GearPart>(false).Any(p => p.Shown && p.Model == model && p.GetComponent<Renderer>().enabled); }
		static IEnumerator FishWait(Transform on, IEnumerable<string> models) { string[] all = models.ToArray(); for (float t = 0f; t < 15f && all.Any(m => !FishSeen(on, m)); t += Time.deltaTime) yield return null; }
		static Block FishBlock(string item, Vector3 at) { try { return GfBlock(item, at, 0f); } catch (Exception e) { Log("  (" + item + ": " + e.Message + ")"); return null; } }
		static void FishAway(Block b) { try { if (b != null) BlockCreator.RemoveBlock(b, null, false); } catch (Exception e) { Log("  (away: " + e.Message + ")"); } }

		static IEnumerator FishBoard(Network_Player me, bool pics)
		{
			var up = new List<Block>(); var aside = new List<Block>(); int n = 0, hung = 0;
			foreach (NewFish.Kind k in NewFish.Kinds)
			{
				bool some = false;
				foreach (string size in new[] { "Small", "Medium", "Large" })
				{
					Block b = FishBlock("Placeable_TrophyBoard_" + size, new Vector3(n % 5 * 1.4f, 30f + n / 5 * 1.1f, 0f)); if (b == null) continue; yield return null; TrophyHolder h = b.GetComponentInChildren<TrophyHolder>(true); ItemObjectEnabler e = Traverse.Create(h).Field("itemObjectEnabler").GetValue<ItemObjectEnabler>();
					bool plain = e.DoesAcceptItem(k.Raw.Base); if (plain != e.DoesAcceptItem(k.Raw.Item)) FishCheck(false, size + " board: " + k.Raw.Base.UniqueName + " " + plain + ", " + k.RawName + " " + !plain); if (!plain) { aside.Add(b); b.transform.position += new Vector3(0f, 0f, -40f); continue; } // (not taken down yet: Raft lets what hangs in the air beside a block that goes fall with it)
					me.Inventory.AddItem(k.RawName, 1); h.PlaceTrophy(me, k.Raw.Item); yield return FishWait(b.transform, new[] { k.Model }); some = FishSeen(b.transform, k.Model) && h.GetCurrentItem() == k.Raw.Item; up.Add(b); n++; break;
				}
				if (some) hung++; else FishCheck(false, k.Name + " hangs on no board");
			}
			FishCheck(hung == 19, hung + " of 19 hang on a board"); if (pics && up.Count > 0) { Vector3 mid = Vector3.zero; foreach (Block b in up) mid += b.transform.position / up.Count; yield return CameraShot(mid + up[0].transform.forward * 4.2f, mid, "fish_boards"); } foreach (Block b in up.Concat(aside)) FishAway(b); me.Inventory.Clear(); yield return new WaitForSeconds(0.5f);
		}

		/// <summary>In the hand: all 30, as the player sees them.</summary>
		static IEnumerator FishHand(Network_Player me, bool pics)
		{
			int good = 0;
			foreach (ExtraUpgrades.Upgrade u in NewFish.Items)
			{
				me.Inventory.Clear(); GrHold(me, u.Name); for (float t = 0f; t < 12f && !FishSeen(me.transform, u.Model); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(1f);
				GearPart p = me.GetComponentsInChildren<GearPart>(false).FirstOrDefault(g => g.Shown && g.Model == u.Model); bool alone = p != null && p.GetComponentsInParent<Transform>(true).Any(x => x.name.EndsWith("_" + u.Name, StringComparison.Ordinal) && x.GetComponentsInChildren<Renderer>(false).Count(r => r.enabled && !(r is ParticleSystemRenderer)) == 1); float len = p != null ? (p.transform.lossyScale.z * p.GetComponent<MeshFilter>().sharedMesh.bounds.size.z) : 0f, want = NewFish.Of(u.Name).Length;
				if (p == null || !alone || Mathf.Abs(len - want) > want * 0.15f) FishCheck(false, u.Name + " in the hand: seen " + (p != null) + ", alone " + alone + ", " + len.ToString("F2") + " m of " + want); else good++;
				if (pics) { yield return new WaitForEndOfFrame(); GearEyes("fish_hand_" + u.Name.Substring(3)); }
			}
			FishCheck(good == 38, good + " of 38 held, seen and as long as meant"); me.Inventory.Clear(); me.PlayerItemManager.SelectUsable(null);
		}

		static readonly KeyValuePair<string, string>[] fishBoards = { new KeyValuePair<string, string>("Small", "DI_Raw_ZebraPerch"), new KeyValuePair<string, string>("Medium", "DI_Raw_Moonfish") };
		static IEnumerator FishKeep(Network_Player me)
		{
			Block_CookingStand g = GfBlock("Placeable_CookingStand_Food_One", new Vector3(0f, 0f, 0f), 0f) as Block_CookingStand; if (g == null) { FishCheck(false, "no simple grill placed"); yield break; } yield return new WaitForSeconds(0.5f);
			Item_Base cod = ItemManager.GetItemByName("DI_Raw_Cod"); GrHold(me, cod.UniqueName); yield return new WaitForSeconds(0.3f); CookingSlot[] s = g.GetCookingSlotsForItem(cod); if (s != null && s.Length > 0) g.InsertItem(cod, s, me); yield return FishWait(g.transform, new[] { "FishCod" }); FishCheck(FishSeen(g.transform, "FishCod"), "a raw cod on a grill");
			for (int i = 0; i < fishBoards.Length; i++)
			{
				Block b = GfBlock("Placeable_TrophyBoard_" + fishBoards[i].Key, new Vector3(i * 1.4f, 1.3f, 0.6f), 0f); yield return null; Item_Base f = ItemManager.GetItemByName(fishBoards[i].Value); me.Inventory.AddItem(f.UniqueName, 1); TrophyHolder h = b != null ? b.GetComponentInChildren<TrophyHolder>(true) : null; if (h != null) h.PlaceTrophy(me, f); if (b != null) yield return FishWait(b.transform, new[] { NewFish.Of(f.UniqueName).Model }); FishCheck(h != null && h.GetCurrentItem() == f, f.UniqueName + " on a " + fishBoards[i].Key + " board");
			}
			FishRecords.ReadLine("fish", keeper); List<FishRecords.Entry> mine = new List<FishRecords.Entry>(); FishRecords.TestWeight = 88.8f; FishRecords.Caught("DI_Raw_Moonfish"); FishRecords.TestWeight = null; FishRecords.Player my = FishRecords.Me; if (my != null) mine.AddRange(my.Fish.Values); FishCheck(mine.Count > 0 && WorldOptions.WriteLines().Contains("@fish=" + keeper), "two players in the fish book");
			me.Inventory.AddItem("DI_Cooked_Moonfish", 2); Log("  now CISave, CILoadWorld and CIFishLoaded");
		}

		static IEnumerator FishLoadedRoutine()
		{
			fishWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); if (!CvInTestWorld("new fish") || me == null) { FishCheck(false, "in a test world"); FishDone("loaded"); yield break; } yield return EnsureAlive();
			Block_CookingStand g = UnityEngine.Object.FindObjectsOfType<Block_CookingStand>().FirstOrDefault(x => FishParts(x.transform).Any(m => m.StartsWith("FishCod", StringComparison.Ordinal))); if (g != null) yield return FishWait(g.transform, FishParts(g.transform).Take(1).ToArray());
			FishCheck(g != null && (FishSeen(g.transform, "FishCod") || FishSeen(g.transform, "FishCodCooked")), "the cod still lies on its grill");
			if (g != null)
			{
				CookingSlot c = g.cookingSlots.FirstOrDefault(x => x != null && x.IsBusy); if (c != null) { c.ForceSetTimer(400f); for (int f = 0; f < 5 && !c.IsComplete; f++) { c.UpdateSlot(); yield return null; } yield return FishWait(g.transform, new[] { "FishCodCooked" }); int had = me.Inventory.GetItemCount("DI_Cooked_Cod"); bool seen = FishSeen(g.transform, "FishCodCooked"); g.CollectItem(c, me); yield return null; FishCheck(seen && me.Inventory.GetItemCount("DI_Cooked_Cod") == had + 1, "it is done and taken"); } else FishCheck(false, "its grill says nothing is on it");
			}
			foreach (KeyValuePair<string, string> f in fishBoards) { TrophyHolder h = UnityEngine.Object.FindObjectsOfType<TrophyHolder>().FirstOrDefault(x => x.GetCurrentItem() != null && x.GetCurrentItem().UniqueName == f.Value); string m = NewFish.Of(f.Value).Model; if (h != null) yield return FishWait(h.GetComponentInParent<Block>().transform, new[] { m }); FishCheck(h != null && FishSeen(h.GetComponentInParent<Block>().transform, m), f.Value + " still hangs on its board"); }
			FishCheck(me.Inventory.GetItemCount("DI_Cooked_Moonfish") >= 2, "the grilled moonfish are still in the bag");
			FishRecords.Player my = FishRecords.Me; FishRecords.Entry moon = null; if (my != null) my.Fish.TryGetValue("Moonfish", out moon);
			FishCheck(FishRecords.WriteLines().Contains("@fish=" + keeper), "the other player's fish are in the book as before"); FishCheck(moon != null && moon.Count >= 1 && moon.Best >= 88.8f, "so is this player's moonfish: " + (moon != null ? moon.Count + ", " + moon.Best + " kg" : "none"));
			FishRecords.Forget(ulong.Parse(keeper.Split('|')[0])); FishDone("loaded");
		}
		const string keeper = "76561190000000077|Keeper|Sardine:120:0.185:2,Cod:7:33.3:4";

		/// <summary>What bites when: 200000 rolls in each condition, the average over a voyage, and the conditions as the game gives them.</summary>
		static IEnumerator FishLikes(Network_Player me)
		{
			Item_Base herring = ItemManager.GetItemByName("Raw_Herring"); const int rolls = 200000; var runs = new Dictionary<string, Dictionary<string, float>>(); NewFish.Even = false;
			var on = new Dictionary<string, NewFish.Taste[]> { { "a clear day at sea", new NewFish.Taste[0] }, { "night", new[] { NewFish.AtNight } }, { "storm", new[] { NewFish.InStorms, NewFish.InRoughWeather } }, { "big waves", new[] { NewFish.InRoughWeather } }, { "dusk", new[] { NewFish.AtDuskAndDawn } }, { "near an island", new[] { NewFish.NearIslands } }, { "all at once", new[] { NewFish.AtNight, NewFish.InStorms, NewFish.InRoughWeather, NewFish.AtDuskAndDawn, NewFish.NearIslands } } };
			foreach (KeyValuePair<string, NewFish.Taste[]> r in on)
			{
				foreach (NewFish.Taste t in NewFish.Tastes) t.Test = r.Value.Contains(t); NewFish.OnOpenSea.Test = !r.Value.Contains(NewFish.NearIslands);
				float all = NewFish.Kinds.Sum(k => k.ChanceNow), less = Mathf.Max(1f, all / NewFish.Most); var got = new Dictionary<string, int>();
				for (int i = 0; i < rolls; i++) { string n = NewFish.Roll(herring, false).UniqueName; int c; got.TryGetValue(n, out c); got[n] = c + 1; if (i % 20000 == 19999) yield return null; }
				var share = new Dictionary<string, float>(); runs[r.Key] = share; string bad = "";
				foreach (NewFish.Kind k in NewFish.Kinds) { int n; got.TryGetValue(k.RawName, out n); share[k.Name] = 100f * n / rolls; float want = rolls * k.ChanceNow / less / 100f; if (Mathf.Abs(n - want) > 5f * Mathf.Sqrt(want)) bad += "; " + k.Label + " " + share[k.Name].ToString("F2") + "%, not " + (100f * want / rolls).ToString("F2"); }
				int own; got.TryGetValue("Raw_Herring", out own); FishCheck(bad == "" && own > rolls * 0.19f, r.Key + ": Raft's own " + (100f * own / rolls).ToString("F1") + "%, " + string.Join(", ", NewFish.Kinds.Where(k => k.Likes != null).Select(k => k.Label.ToLowerInvariant() + " " + share[k.Name].ToString("F2")).ToArray()) + bad);
			}
			foreach (NewFish.Taste t in NewFish.Tastes) t.Test = null; Dictionary<string, float> clear = runs["a clear day at sea"], land = runs["near an island"];
			foreach (NewFish.Kind k in NewFish.Kinds.Where(k => k.Likes != null))
			{
				NewFish.Taste t = k.Likes; float then = (t == NewFish.AtNight ? runs["night"] : t == NewFish.InStorms ? runs["storm"] : t == NewFish.InRoughWeather ? runs["big waves"] : t == NewFish.AtDuskAndDawn ? runs["dusk"] : t == NewFish.NearIslands ? land : clear)[k.Name], else_ = (t == NewFish.OnOpenSea ? land : clear)[k.Name], mean = t.Share * then + (1f - t.Share) * else_;
				FishCheck(Mathf.Abs(mean - k.Chance) < 0.04f + 0.05f * k.Chance && t.Less > 0f && t.Less < 1f, k.Label + " (" + t.Hint.ToLowerInvariant() + ", " + (100f * t.Share).ToString("F0") + "% of the time): " + then.ToString("F2") + "% then, " + else_.ToString("F2") + "% else, on average " + mean.ToString("F2") + "% of " + k.Chance + "%");
			}
			bool? wasNight = NightDanger.TestNight, wasStorm = LightningStrikes.TestStorm; float? wasHour = GapBehaviours.TestHour; string wasWeather = GapBehaviours.TestWeather;
			try
			{
				NightDanger.TestNight = true; LightningStrikes.TestStorm = false; GapBehaviours.TestHour = 23f; GapBehaviours.TestWeather = "clear"; yield return null; yield return null;
				FishCheck(NewFish.AtNight.Is && !NewFish.InStorms.Is && !NewFish.InRoughWeather.Is && !NewFish.AtDuskAndDawn.Is, "a clear night");
				NightDanger.TestNight = false; GapBehaviours.TestHour = 19.5f; GapBehaviours.TestWeather = "waves"; yield return null; yield return null;
				FishCheck(!NewFish.AtNight.Is && !NewFish.InStorms.Is && NewFish.InRoughWeather.Is && NewFish.AtDuskAndDawn.Is, "big waves at dusk");
				LightningStrikes.TestStorm = true; GapBehaviours.TestHour = 12f; GapBehaviours.TestWeather = "rain"; yield return null; yield return null;
				FishCheck(NewFish.InStorms.Is && NewFish.InRoughWeather.Is && !NewFish.AtDuskAndDawn.Is, "a storm at noon");
			}
			finally { NightDanger.TestNight = wasNight; LightningStrikes.TestStorm = wasStorm; GapBehaviours.TestHour = wasHour; GapBehaviours.TestWeather = wasWeather; }
			yield return null; yield return null; string island = Kraken.NearIsland(); FishCheck(NewFish.NearIslands.Is == (island != null) && NewFish.OnOpenSea.Is == (island == null), "here: " + (island ?? "open sea") + ", hour " + GapBehaviours.Hour.ToString("F1") + ", " + GapBehaviours.WeatherNow);
		}

		/// <summary>The fish book: weights, the rod's own way, messages, records, a second player made up, the lines of the save, the page.</summary>
		static IEnumerator FishBook(Network_Player me, bool pics)
		{
			string[] was = FishRecords.WriteLines().ToArray(); FishRecords.Reset(); ulong id = me.steamID.Id; const ulong anna = 76561190000000001UL;
			var small = new List<string>(); foreach (FishRecords.Kind k in FishRecords.Kinds)
			{
				var w = new List<float>(); for (int i = 0; i < 20000; i++) w.Add(FishRecords.Roll(k)); w.Sort(); float mid = (k.Min + k.Max) / 2f, near = k.Min + (k.Max - k.Min) * 0.9f; float upper = 100f * w.Count(x => x > mid) / w.Count, top = 100f * w.Count(x => x > near) / w.Count;
				bool good = w[0] >= k.Min && w[w.Count - 1] <= k.Max && upper > 1f && upper < 5f && top < 0.25f && w.All(x => Mathf.Abs(x - (float)Math.Round(x, k.Decimals)) < 0.0005f) && ContentCatalog.ItemSprite(k.Item) != null; if (!good) small.Add(k.Name);
				Log("  " + k.Label + ": " + FishRecords.Kg(k, w[0]) + " to " + FishRecords.Kg(k, w[w.Count - 1]) + ", half under " + FishRecords.Kg(k, w[w.Count / 2]) + ", past the middle " + upper.ToString("F1") + "%, near the most " + top.ToString("F2") + "%"); yield return null;
			}
			FishCheck(FishRecords.Kinds.Length == 25 && small.Count == 0, "25 kinds, most of each small, the biggest rare" + (small.Count > 0 ? "; not " + string.Join(", ", small.ToArray()) : ""));

			// the rod's own way: what Raft puts in the bag is what the book says
			me.Inventory.Clear(); yield return null; Func<int> bag = () => FishRecords.Kinds.Sum(k => me.Inventory.GetItemCount(k.Item)); System.Reflection.MethodInfo pull = AccessTools.Method(typeof(FishingRod), "PullItemsFromSea"); int pulls = 0; string broke = null; FishRecords.Told.Clear();
			for (int i = 0; i < 25 && broke == null; i++)
			{
				FishingRod rod = me.GetComponentsInChildren<FishingRod>(false).FirstOrDefault(); if (rod == null) { GrHold(me, "FishingRod_Metal"); yield return new WaitForSeconds(0.6f); rod = me.GetComponentsInChildren<FishingRod>(false).FirstOrDefault(); }
				if (rod == null) { broke = "no rod in the hand"; break; } try { pull.Invoke(rod, null); pulls++; } catch (Exception e) { broke = (e.InnerException ?? e).Message; } yield return null;
			}
			FishRecords.Player my = FishRecords.Me; int fish = bag(); FishCheck(broke == null && pulls == 25 && fish > 0 && my != null && my.Caught == fish && FishRecords.Kinds.All(k => { FishRecords.Entry e; my.Fish.TryGetValue(k.Name, out e); return (e != null ? e.Count : 0) == me.Inventory.GetItemCount(k.Item); }) && FishRecords.Told.Count == fish, pulls + " times pulled up with the rod: " + fish + " fish in the bag, " + (my != null ? my.Caught : 0) + " in the book, " + FishRecords.Told.Count + " messages" + (broke != null ? "; " + broke : ""));
			int before = my != null ? my.Caught : 0; me.Inventory.AddItem("DI_Raw_Cod", 3); FishRecords.Caught("Plank"); FishRecords.Caught("DI_Cooked_Cod"); FishRecords.Caught("TrophyFish_T3_Lionfish"); yield return null; FishCheck((my != null ? my.Caught : 0) == before, "fish given, junk and trophies count nothing");

			// messages and records, first alone, then with Anna
			FishRecords.Reset(); var sent = new List<IslandNetMessage>(); IslandNetwork.Loopback = sent.Add; List<string> told = FishRecords.Told; Func<string> last = () => told.Count > 0 ? told[told.Count - 1] : "(nothing)"; Action<string, float> hook = (item, w) => { FishRecords.TestWeight = w; FishRecords.Caught(item); FishRecords.TestWeight = null; };
			try
			{
				Action<string, float, string> says = (item, w, want) => { int n = told.Count; hook(item, w); FishCheck(told.Count == n + 1 && last() == want, "'" + last() + "'" + (last() == want ? "" : ", not '" + want + "'")); };
				says("DI_Raw_Cod", 3.2f, "First cod: 3.2 kg"); says("DI_Raw_Cod", 2f, "Cod, 2.0 kg"); says("DI_Raw_Cod", 3.2f, "Cod, 3.2 kg"); says("DI_Raw_Cod", 5.2f, "New record! Cod, 5.2 kg"); says("Raw_Herring", 0.25f, "First herring: 0.250 kg");
				FishCheck(sent.Count == 5 && sent.All(m => m.Kind == IslandNetMessage.FishRecords && m.Name == "one" && m.Index == 0), sent.Count + " messages to the others, none of a world's biggest"); int had = told.Count;
				FishRecords.ReadLine("fish", anna + "|<color=red>Anna</color>|Cod:1:4:2"); FishCheck(FishRecords.FromPlayer(anna, "Cod", 5.1f) && told.Count == had, "Anna's cod is no record"); FishCheck(FishRecords.FromPlayer(anna, "Cod", 30f) && last() == "Anna caught the biggest cod of this world: 30.0 kg" && sent.Last().Index == 1, "'" + last() + "'");
				FishCheck(!FishRecords.FromPlayer(anna, "Cod", 46f) && !FishRecords.FromPlayer(anna, "Cod", 0.2f) && !FishRecords.FromPlayer(anna, "Cod", float.NaN) && !FishRecords.FromPlayer(anna, "Shark", 2f) && !FishRecords.FromPlayer(anna, null, 2f) && !FishRecords.FromPlayer(0, "Cod", 2f) && FishRecords.PlayerOf(anna).Caught == 3, "a cod of 46 kg, of 0.2 kg, a shark, nobody's: left out");
				says("DI_Raw_Cod", 31f, "New record! Cod, 31.0 kg - the biggest in this world"); says("DI_Raw_BluefinTuna", 301.5f, "First bluefin tuna: 301.5 kg"); FishRecords.FromPlayer(anna, "Moonfish", 60f); says("DI_Raw_Moonfish", 71f, "First moonfish: 71.0 kg - the biggest in this world!");
				FishRecords.Entry best; FishCheck(FishRecords.BestOf("Cod", out best) == FishRecords.Me && best.Best == 31f && FishRecords.Me.Records == 4 && FishRecords.PlayerOf(anna).Records == 0, "the records: " + FishRecords.Me.Records + " mine, " + FishRecords.PlayerOf(anna).Records + " Anna's");
				IslandNetMessage join = FishRecords.Message(); FishCheck(join.Name == "all" && join.Data.Split('\n').SequenceEqual(FishRecords.WriteLines().Select(l => l.Substring(6))) && IslandNetwork.FromHostOnPlayers.Contains(IslandNetMessage.FishRecords), "a player who joins gets the whole book");
			}
			finally { IslandNetwork.Loopback = null; FishRecords.TestWeight = null; }

			// the save's lines: the same after reading, an old world, junk
			string[] saved = FishRecords.WriteLines().ToArray(); FishRecords.Reset(); FishCheck(!FishRecords.HasState && !FishRecords.WriteLines().Any(), "a world without the book: empty");
			foreach (string l in saved) { int eq = l.IndexOf('='); FishRecords.ReadLine(l.Substring(1, eq - 1), l.Substring(eq + 1)); } FishCheck(saved.Length == 2 && FishRecords.WriteLines().SequenceEqual(saved) && FishRecords.HasState && saved.All(l => WorldOptions.WriteLines().Contains(l)), "written and read again: the same (" + saved.Length + " lines)");
			FishRecords.Reset(); foreach (string junk in new[] { "", "|", "x|Bob|Cod:1:3:1", "0|Bob|Cod:1:3:1", "5|Bob", "5|Bob|", "5|Bob|Cod", "5|Bob|Cod:0:3:1,Cod:-1:3:1,Cod:1:NaN:1,Cod:1:900:1,Unicorn:1:3:1,Cod:a:b:c", "\0\0\0" }) FishRecords.ReadLine("fish", junk);
			FishCheck(!FishRecords.HasState && !FishRecords.ReadLine("fishy", "1|A|Cod:1:3:1"), "junk lines are left out"); FishRecords.ReadLine("fish", "7|<b>A|Cod:2:3.25:-4,Unicorn:1:3:1,Salmon:99999999:9:3"); FishCheck(FishRecords.WriteLines().SequenceEqual(new[] { "@fish=7|A player|Salmon:1000000:9:3,Cod:2:3.2:0" }) || FishRecords.WriteLines().SequenceEqual(new[] { "@fish=7|A|Salmon:1000000:9:3,Cod:2:3.2:0" }), "the good part of a half good line is kept: " + string.Join(" ", FishRecords.WriteLines().ToArray()));

			// the page
			FishRecords.Reset(); foreach (string l in new[] { anna + "|Anna|Herring:14:0.512:3,Cod:5:18.4:9,Salmon:3:21.7:4,Mackerel:8:1.9:6,Sardine:11:0.131:7,Flounder:2:3.45:8,Parrotfish:1:6.2:9,BluefinTuna:1:212.4:11", "76561190000000002|Captain Longbeard of Sea|Herring:3:0.301:2,Pomfret:4:1.55:5,Cod:1:4.1:5,Anchovy:6:0.041:6,Haddock:2:4.4:6" }) FishRecords.ReadLine("fish", l);
			foreach (string f in new[] { "Raw_Herring:0.44", "Raw_Herring:0.2", "Raw_Tilapia:1.2", "Raw_Salmon:9.8", "DI_Raw_Cod:22.6", "DI_Raw_Cod:3", "DI_Raw_Sardine:0.09", "DI_Raw_Garfish:0.61", "DI_Raw_ZebraPerch:0.35", "DI_Raw_Moonfish:58.3" }) hook(f.Split(':')[0], float.Parse(f.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture)); yield return new WaitForSeconds(5f);
			JournalWindow.Open(); JournalWindow.ShowFish(true); yield return null; yield return null; FishPage page = JournalWindow.Fish; Canvas.ForceUpdateCanvases(); string day = ", day " + OreWorld.Today;
			FishCheck(page != null && page.isActiveAndEnabled && page.Says("Cod") == "2 | 22.6 kg | 22.6 kg | You" + day && page.Says("Herring") == "2 | 0.440 kg | 0.512 kg | Anna, day 3" && page.Says("BluefinTuna") == "- | - | 212.4 kg | Anna, day 11" && page.Says("Lionfish") == "- | - | Not caught yet |  | dark", "the page: cod " + page.Says("Cod") + "; herring " + page.Says("Herring") + "; tuna " + page.Says("BluefinTuna") + "; lionfish " + page.Says("Lionfish"));
			RectTransform panel = (RectTransform)page.transform.parent; List<string> over = new[] { new Vector2(1280, 1440), new Vector2(1920, 1080) }.SelectMany(v => UIKit.RowOverflow(panel, v)).ToList(); FishCheck(over.Count == 0, "all of it inside the window" + string.Join("", over.Select(o => "; " + o).ToArray()));
			if (pics) for (int i = 0; i < 3; i++) { page.Scroll.verticalNormalizedPosition = 1f - i * 0.5f; yield return new WaitForSeconds(0.3f); Screenshot(new[] { "fish_book_" + (i + 1) }); yield return new WaitForSeconds(0.5f); }
			int drawn = page.Drawn; hook("DI_Raw_Lionfish", 0.9f); yield return null; yield return null; FishCheck(page.Drawn > drawn && page.Says("Lionfish") == "1 | 0.90 kg | 0.90 kg | You" + day, "a catch while it is open: lionfish " + page.Says("Lionfish"));
			JournalWindow.ShowFish(false); yield return null; if (pics) { Screenshot(new[] { "fish_book_other_tab" }); yield return new WaitForSeconds(0.5f); } FishCheck(!page.isActiveAndEnabled, "back to the pages and items"); JournalWindow.Close();
			FishRecords.Reset(); foreach (string l in was) FishRecords.ReadLine("fish", l.Substring(6)); FishCheck(FishRecords.WriteLines().SequenceEqual(was), "the world's own book is back (" + was.Length + " players)"); me.Inventory.Clear();
		}

		[ConsoleCommand(name: "CIFishMp", docs: "Dev, two players in a world 'CI ...', the fish book: 'CIFishMp catch <kg>' on one = catches a cod of that weight; 'CIFishMp expect <kg>' on the other = within 60 s another player's biggest cod is that, with their name, and the line about the world's biggest was seen; 'CIFishMp show' on either = the whole book, one line each in a fixed order, to compare the two (also after a rejoin or a reload); 'CIFishMp clear' on the host = an empty book")]
		public static void FishMpCommand(string[] args)
		{
			string what = args != null && args.Length > 0 ? args[0] : "show"; float kg = 0f; if (args != null && args.Length > 1) float.TryParse(args[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out kg); FishRecords.Kind cod = FishRecords.Of("Cod");
			if (what == "catch") { FishRecords.TestWeight = kg; FishRecords.Caught(cod.Item); FishRecords.TestWeight = null; Log("CIFishMp: '" + FishRecords.Told.LastOrDefault() + "'"); }
			else if (what == "expect") StartTest(FishMpExpect(kg));
			else if (what == "clear" && Raft_Network.IsHost) { foreach (FishRecords.Player p in FishRecords.Players.ToList()) FishRecords.Forget(p.Id); IslandNetwork.SendFishRecords(FishRecords.Message(), null); Log("CIFishMp: the book is empty"); }
			else { string[] all = FishRecords.WriteLines().OrderBy(l => l, StringComparer.Ordinal).ToArray(); Log("CIFishMp: " + (Raft_Network.IsHost ? "host" : "guest") + ", " + all.Length + " players" + string.Join("", all.Select(l => "\n  " + l).ToArray())); }
		}
		static IEnumerator FishMpExpect(float kg)
		{
			fishWrong.Clear(); FishRecords.Player who = null; string line = null;
			for (float t = 0f; t < 60f && (who == null || line == null); t += Time.deltaTime)
			{
				who = FishRecords.Players.FirstOrDefault(p => { FishRecords.Entry e; return p != FishRecords.Me && p.Fish.TryGetValue("Cod", out e) && Mathf.Abs(e.Best - kg) < 0.01f; }); line = FishRecords.Told.LastOrDefault(l => l.Contains(" caught the biggest cod of this world: " + FishRecords.Kg(FishRecords.Of("Cod"), kg))); yield return null;
			}
			FishCheck(who != null && who.Name != "" && who.Name != "A player", "another player's cod of " + kg + " kg: " + (who != null ? who.Name + ", " + who.Fish["Cod"].Count + " cod" : "none")); FishCheck(line != null, "seen here: '" + line + "'"); FishDone("book, two players");
		}

		static List<string> FishParts(Transform on) { return on.GetComponentsInChildren<FishPart>(false).Select(p => p.Model).ToList(); }
	}
}
