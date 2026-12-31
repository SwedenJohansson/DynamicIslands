using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using Steamworks;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>
	/// Two-player test of every extra upgrade (CIUMp, 2026-12-25): player 2 does it all - researches each item at the upgrade
	/// table, learns every upgrade, crafts each in the crafting menu, places every block with the message Raft's own click sends,
	/// opens a storm sail and fills the big storages - and both games are compared after each part. Alone: the host runs every part.
	/// Order: setup (host), research, state (both), craft, place, use (player 2), check (both), end (host).
	/// </summary>
	public static partial class DevTests
	{
		static HashSet<string> umOptions;
		static string umState;
		const int UmPlanks = 5, UmScraps = 4;
		static readonly string[] UmStorages = { "DI_BigFridge", "DI_DeepCupboard", "DI_ReinforcedChest", "DI_ReinforcedBox", "DI_ReinforcedStorage" };

		static List<ExtraUpgrades.Upgrade> UmBlocks()
		{
			return UpgradeTable.Teaches.Where(u => u.Item != null && u.Item.settings_buildable != null && u.Item.settings_buildable.Placeable).ToList();
		}

		// (12 m over the two upgrade tables of the setup)
		static bool umPress, umPressNow, umPatched;

		/// <summary> The use button for one frame, for Raft's StorageManager alone: its own code closes the chest and sends what lies in it </summary>
		static void UmPressClose()
		{
			if (!umPatched)
			{
				umPatched = true;
				var h = new HarmonyLib.Harmony("DynamicIslands.DevTests.UmClose");
				h.Patch(AccessTools.Method(typeof(StorageManager), "Update"), prefix: new HarmonyLib.HarmonyMethod(typeof(DevTests), "UmStoragePrefix"), postfix: new HarmonyLib.HarmonyMethod(typeof(DevTests), "UmStoragePostfix"));
				h.Patch(AccessTools.Method(typeof(MyInput), "GetButtonDown", new[] { typeof(string) }), postfix: new HarmonyLib.HarmonyMethod(typeof(DevTests), "UmButtonPostfix"));
			}
			umPress = true;
		}
		static void UmStoragePrefix() { umPressNow = umPress; }
		static void UmStoragePostfix() { umPressNow = false; }
		static void UmButtonPostfix(string identifier, ref bool __result) { if (umPressNow && identifier == "Interact") { __result = true; umPress = false; } }

		static Vector3 UmCell(Block floor, int i) { return floor.transform.localPosition + new Vector3(i % 7 * 8f - 24f, 42f, i / 7 * 8f - 24f); }

		/// <summary> What a placed block overlaps with: Raft's host deletes what player 2 places when this is not empty </summary>
		static string UmOverlap(Block b)
		{
			if (b == null || b.IsOverlapping() == OverlappType.None) return null;
			var with = new HashSet<string>();
			foreach (Collider part in b.GetComponentsInChildren<AdvancedCollision>(true).SelectMany(c => c.GetComponentsInChildren<Collider>(true)))
				foreach (Collider c in Physics.OverlapBox(part.bounds.center, part.bounds.extents, Quaternion.identity, LayerMasks.MASK_BlockCreatorOverlap))
				{
					Block o = c.GetComponentInParent<Block>();
					if (o != b) with.Add((o != null ? o.name : c.transform.root.name) + "/" + c.name + " (layer " + c.gameObject.layer + ")");
				}
			return with.Count == 0 ? "nothing found" : string.Join(", ", with.Take(4).ToArray());
		}

		static bool umFrames;
		static readonly System.Reflection.FieldInfo UmChopTimer = AccessTools.Field(typeof(Axe), "chopTimer");

		/// <summary> This game's frame times while umFrames is on: a tool missed by a slow game can be told from one that is not shown </summary>
		static IEnumerator UmFrameTimes(string what)
		{
			umFrames = true;
			int n = 0; float all = 0f, worst = 0f;
			var slow = new List<string>();
			yield return null;
			while (umFrames)
			{
				float d = Time.unscaledDeltaTime;
				n++; all += d; worst = Mathf.Max(worst, d);
				if (d > 0.25f) slow.Add(all.ToString("F1") + " s: " + (d * 1000f).ToString("F0") + " ms");
				yield return null;
			}
			Log("UM frames " + what + ": " + n + " in " + all.ToString("F1") + " s, average " + (n > 0 ? all / n * 1000f : 0f).ToString("F1") + " ms, longest " + (worst * 1000f).ToString("F0") + " ms, over 250 ms: " + slow.Count
				+ (slow.Count > 0 ? " (" + string.Join(", ", slow.Take(12).ToArray()) + ")" : ""));
		}

		/// <summary> A tool in the other player's hand, from their front right, as this game draws it: recipes/hand_(host|client)_(name).jpg </summary>
		static IEnumerator UmHandPicture(Network_Player other, GameObject model, string name)
		{
			yield return new WaitForSeconds(0.9f);
			yield return new WaitForEndOfFrame();
			Camera cam = Camera.main;
			if (cam == null || other == null || model == null || !model.activeInHierarchy) { Log("  no picture of " + name); yield break; }
			float t0 = Time.realtimeSinceStartup;
			List<Renderer> rs = model.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToList();
			Bounds b = rs.Count > 0 ? rs[0].bounds : new Bounds(other.transform.position, Vector3.one);
			foreach (Renderer r in rs) b.Encapsulate(r.bounds);
			Transform o = other.transform;
			// (a little towards the body, far enough for the whole tool)
			Vector3 at = Vector3.Lerp(b.center, o.position + Vector3.up * 0.4f, 0.15f);
			float far = Mathf.Clamp(b.extents.magnitude * 2.2f + 1f, 1.7f, 3.5f);
			int mask = cam.cullingMask;
			Vector3 lp = cam.transform.localPosition; Quaternion lr = cam.transform.localRotation;
			byte[] pic;
			try
			{
				// (without this player's own arms)
				foreach (Renderer r in cam.GetComponentsInChildren<Renderer>(true)) if (r.gameObject.layer != 0) cam.cullingMask &= ~(1 << r.gameObject.layer);
				cam.transform.position = at + (o.forward + o.right * 0.7f + Vector3.up * 0.25f).normalized * far;
				cam.transform.LookAt(at);
				Texture2D tex = RenderCam(cam, 800, 800);
				pic = tex.EncodeToJPG(88);
				UnityEngine.Object.Destroy(tex);
			}
			finally { cam.cullingMask = mask; cam.transform.localPosition = lp; cam.transform.localRotation = lr; }
			System.IO.File.WriteAllBytes(System.IO.Path.Combine(RecipeFolder, "hand_" + UtRole + "_" + name + ".jpg"), pic);
			Log("  picture of " + name + " in " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("F0") + " ms");
		}

		/// <summary> The other player takes every hand tool in hand (CIUMp tools): each is seen here, with its own 3D parts </summary>
		static IEnumerator UmWatch(Network_Player player, List<ExtraUpgrades.Upgrade> gear, string who, bool[] res, bool pics)
		{
			Network_Player other = player.Network.remoteUsers.Values.FirstOrDefault(p => p != null && p != player);
			if (other == null) { Fail(who + "nobody else to watch"); res[0] = false; yield break; }
			var seen = new HashSet<string>(); var bare = new HashSet<string>(); var umFirst = new Dictionary<string, float>(); var umLooks = new Dictionary<string, int>();
			float start = Time.realtimeSinceStartup, last = start;
			int furthest = -1;
			player.StartCoroutine(UmFrameTimes("watch " + UtRole));
			while (seen.Count < gear.Count && Time.realtimeSinceStartup - start < 120f && Time.realtimeSinceStartup - last < (seen.Count == 0 ? 60f : 12f))
			{
				foreach (ExtraUpgrades.Upgrade u in gear)
				{
					if (seen.Contains(u.Display)) continue;
					GameObject model = CuHandModel(other, u.Name);
					if (model == null || !model.activeInHierarchy) continue;
					// (its model is read when it is first seen: a short while with Raft's look is fine)
					float since; if (!umFirst.TryGetValue(u.Display, out since)) umFirst[u.Display] = since = Time.realtimeSinceStartup;
					int looks; umLooks.TryGetValue(u.Display, out looks); umLooks[u.Display] = ++looks;
					// (and 30 frames: one picture can take 4 s, and the look after it is then the first)
					if (UpPartCount(model) == 0 && (Time.realtimeSinceStartup - since < 2f || looks < 30)) continue;
					seen.Add(u.Display); last = Time.realtimeSinceStartup;
					if (UpPartCount(model) == 0) bare.Add(u.Display);
					// (next to this loop: a picture must not make it miss the next tool)
					// (none of a tool seen only later, while the other player chops with it)
					int nr = gear.IndexOf(u);
					Log("  saw " + u.Display + " after " + (last - start).ToString("F1") + " s");
					if (pics && nr > furthest) { furthest = nr; player.StartCoroutine(UmHandPicture(other, model, u.Name)); }
				}
				yield return null;
			}
			// (the last picture)
			yield return new WaitForSeconds(1.5f);
			umFrames = false;
			yield return null; yield return null;
			string[] not = gear.Select(u => u.Display).Where(n => !seen.Contains(n)).ToArray();
			Check(ref res[0], not.Length == 0, who + seen.Count + " of " + gear.Count + " tools seen in the other player's hand" + (not.Length > 0 ? "; not: " + string.Join(", ", not) : ""));
			Check(ref res[0], bare.Count == 0, who + (seen.Count - bare.Count) + " of " + seen.Count + " of them with their own 3D parts" + (bare.Count > 0 ? "; without: " + string.Join(", ", bare.ToArray()) : ""));
		}

		/// <summary> This player, the mouse button faked: every hand tool in hand; the two new axes chop floors twice as fast as Raft's; the weighted hook is thrown and pulled in </summary>
		static IEnumerator UmTools(Network_Player player, List<ExtraUpgrades.Upgrade> gear, string who, bool[] res)
		{
			var harmony = new Harmony(CuHarmonyId);
			List<System.Reflection.MethodBase> patched = null;
			try
			{
				patched = CuPatch(harmony);
				cuFake = true; cuDown = false;
				player.StartCoroutine(UmFrameTimes("tools " + UtRole));
				Vector3 mid = Vector3.zero;
				Func<List<Block>> floors = () => StormSeas.Foundations().Where(b => b != null).ToList();
				foreach (Block b in floors()) mid += b.transform.localPosition / floors().Count;
				// (one with nothing on it or over it first: under a food tray or a net an axe can't count)
				Func<Block, bool> covered = f => BlockCreator.GetPlacedBlocks().Any(x => x != null && x != f && !(x is Block_Foundation) && Mathf.Abs(x.transform.localPosition.x - f.transform.localPosition.x) < 1.6f && Mathf.Abs(x.transform.localPosition.z - f.transform.localPosition.z) < 1.6f);
				Func<List<Block>> outer = () => floors().OrderBy(b => covered(b) ? 1 : 0).ThenByDescending(b => (b.transform.localPosition - mid).sqrMagnitude).ToList();
				PlayerMove.To(player, outer().Last().transform.position + Vector3.up * 1.2f);

				var not = new List<string>();
				foreach (ExtraUpgrades.Upgrade u in gear)
				{
					KeepAlive(player);
					bool held = GrHold(player, u.Name);
					yield return new WaitForSeconds(2.2f);
					GameObject model = CuHandModel(player, u.Name);
					if (!held || model == null || !model.activeInHierarchy || player.PlayerItemManager.useItemController.GetCurrentItemInHand() != u.Item) not.Add(u.Display);
				}
				Check(ref res[0], not.Count == 0, who + (gear.Count - not.Count) + " of " + gear.Count + " tools taken in hand" + (not.Count > 0 ? "; not: " + string.Join(", ", not.ToArray()) : ""));

				var times = new Dictionary<string, List<float>>();
				foreach (string item in new[] { "Axe_Stone", "DI_FlintAxe", "Axe", "DI_SharpAxe", "DI_SharpAxe", "DI_SharpAxe" })
				{
					Block floor = outer().First();
					// (from the floor next to it, towards the middle)
					Block from = floors().Where(b => b != floor).OrderBy(b => (b.transform.localPosition - floor.transform.localPosition).sqrMagnitude + 0.01f * (b.transform.localPosition - mid).sqrMagnitude).First();
					PlayerMove.To(player, from.transform.position + Vector3.up * 1.2f);
					GrHold(player, item); CuUse(item);
					Action look = () =>
					{
						KeepAlive(player);
						if (floor == null) return;
						Vector3 to = floor.transform.position - player.CameraTransform.position;
						if (player.transform.parent != null) to = player.transform.parent.InverseTransformDirection(to);
						Look(player, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, Mathf.Atan2(-to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
					};
					yield return CuWait(1.2f, look);
					uint id = floor.ObjectIndex;
					CuSet(true);
					float t0 = Time.realtimeSinceStartup;
					// (how it went: Raft's chop timer starts over when the aim slips to another block; this player's hit, then the host's answer)
					Axe axe = player.GetComponentsInChildren<Axe>().FirstOrDefault(a => a.gameObject.activeInHierarchy);
					float counted = -1f, last = 0f, hit = -1f, longest = 0f; int again = 0;
					while (Time.realtimeSinceStartup - t0 < 15f && floors().Any(b => b.ObjectIndex == id))
					{
						look();
						yield return null;
						longest = Mathf.Max(longest, Time.unscaledDeltaTime);
						float now = axe != null ? (float)UmChopTimer.GetValue(axe) : 0f, at = Time.realtimeSinceStartup - t0;
						if (now > 0f && counted < 0f) counted = at;
						if (now < last) { if (hit >= 0f) again++; hit = at; }
						last = now;
					}
					bool gone = !floors().Any(b => b.ObjectIndex == id);
					float took = Time.realtimeSinceStartup - t0;
					if (!times.ContainsKey(item)) times[item] = new List<float>();
					times[item].Add(took);
					if (counted < 0f) Log("  " + item + " never counted; before it: " + string.Join(", ", Physics.RaycastAll(player.CameraTransform.position, player.CameraTransform.forward, 6f).OrderBy(h => h.distance).Take(5).Select(h => { Block hb = h.collider.GetComponentInParent<Block>(); return h.collider.name + " (" + LayerMask.LayerToName(h.collider.gameObject.layer) + ", " + h.distance.ToString("F1") + " m" + (hb != null ? ", " + (hb == floor ? "THE floor" : hb.name) : "") + ")"; }).ToArray()));
					Log("  " + item + ": timer from " + counted.ToString("F2") + " s, back to 0 at " + hit.ToString("F2") + " s (" + again + " times before that), floor gone at " + took.ToString("F2") + " s, longest frame " + (longest * 1000f).ToString("F0") + " ms");
					CuSet(false);
					yield return CuWait(0.5f);
					Check(ref res[0], gone, who + item + " chopped a floor off in " + took.ToString("F1") + " s");
				}
				foreach (ExtraUpgrades.Upgrade u in gear.Where(x => x.Name == "DI_FlintAxe" || x.Name == "DI_SharpAxe"))
				{
					// (the middle one of the sharp axe's three: one chop can start over on a rocking raft)
					List<float> t = times[u.Name].OrderBy(x => x).ToList();
					float middle = t[t.Count / 2], old = times[u.BaseName][0];
					Check(ref res[0], middle / old < 0.75f, who + u.Display + ": " + middle.ToString("F1") + " s against " + old.ToString("F1") + " s" + (t.Count > 1 ? " (the middle one of " + t.Count + ", the slowest " + t[t.Count - 1].ToString("F1") + " s)" : ""));
				}

				PlayerMove.To(player, outer().First().transform.position + Vector3.up * 1.2f);
				foreach (string item in new[] { "Hook_Plastic", "DI_WeightedHook" })
				{
					var hook = new bool[2];
					yield return CuHookRun(player, item, hook);
					Check(ref res[0], hook[0] && hook[1], who + item + " thrown into the water (" + hook[0] + ") and " + (Raft_Network.IsHost ? "debris pulled in" : "pulled back in") + " (" + hook[1] + ")");
					yield return CuWait(0.5f);
				}
			}
			finally
			{
				cuFake = false; cuDown = false; umFrames = false;
				if (patched != null) foreach (System.Reflection.MethodBase m in patched) try { harmony.Unpatch(m, HarmonyPatchType.All, CuHarmonyId); } catch (Exception e) { Log("  (unpatching " + m.Name + ": " + e.Message + ")"); }
			}
		}

		[ConsoleCommand(name: "CIUMp", docs: "Dev, world 'CI ...' (two players; alone it works too): every extra upgrade by player 2. CIUMp setup (host: option on, nothing researched or learned, an upgrade table) / research (this player puts one of every research item in the table, then learns every upgrade) / state (either: all learned and craftable) / craft (this player crafts each in the crafting menu for exactly its cost) / place (this player places every block as Raft's click does: from the hotbar, player 2 through the host) / use (this player opens a storm sail and puts planks in the big storages) / check (either: each block there once with its look and its better stat, the sail open and pulling, the planks there) / end (host: all put back)")]
		public static void UmCommand(string[] args) { StartTest(UmRoutine(args != null && args.Length > 0 ? args[0] : "", args != null ? args.Skip(1).ToArray() : new string[0])); }

		static IEnumerator UmRoutine(string part, string[] more)
		{
			Network_Player player = RAPI.GetLocalPlayer();
			if (player == null || !CustomIslandSpawner.RaftPosition.HasValue || !(SaveAndLoad.CurrentGameFileName ?? "CI ").StartsWith("CI ")) { Fail("upgrades mp: in a test world 'CI ...'"); yield break; }
			bool ok = true;
			List<ExtraUpgrades.Upgrade> all = UpgradeTable.Teaches.ToList(), blocks = UmBlocks();
			bool host = Raft_Network.IsHost;
			string who = UtRole + ": ";
			if ((part == "setup" || part == "end") && !host) { Fail("upgrades mp " + part + ": run as the host"); yield break; }
			if (part == "setup")
			{
				if (umOptions == null) { umOptions = new HashSet<string>(WorldOptions.Current); umState = UpgradeTable.State(); }
				WorldOptions.Set(new HashSet<string>(WorldOptions.Current) { WorldOptions.Upgrades });
				yield return new WaitForSeconds(0.5f);
				UpgradeTable.SetState("|");
				GupBroadcast();
				// (the host's and player 2's: UtMyTable)
				for (int i = UtTables().Count; i < 2; i++) { player.BlockCreator.CreateBlockCheat(ExtraUpgrades.TableItem, new Vector3(4f * i, 30f, 0f), Vector3.zero, DPS.Default, 0); yield return new WaitForSeconds(0.5f); }
				yield return new WaitForSeconds(1f);
				Check(ref ok, UtTables().Count > 1 && all.All(u => !ExtraUpgrades.Craftable(u)), who + "the option on, two upgrade tables, none of " + all.Count + " upgrades craftable");
			}
			else if (part == "research")
			{
				float wait = 0f;
				while (wait < 10f && UtMyTable() == null) { yield return new WaitForSeconds(0.5f); wait += 0.5f; }
				ResearchTable rt = UtMyTable();
				if (rt == null || rt.slot == null) { Fail("upgrades mp research: no upgrade table"); yield break; }
				List<Item_Base> items = all.SelectMany(u => UpgradeTable.ResearchItems(u)).Distinct().ToList();
				var bad = new List<string>();
				foreach (Item_Base it in items)
				{
					if (UpgradeTable.IsResearched(it)) continue;
					rt.slot.SetItem(new ItemInstance(it, 1, it.MaxUses));
					bool did = UpgradeTable.AskResearch(rt.slot);
					for (float t = 0f; t < 4f && !UpgradeTable.IsResearched(it); t += 0.1f) yield return new WaitForSeconds(0.1f);
					if (!did || !UpgradeTable.IsResearched(it) || !rt.slot.IsEmpty) bad.Add(it.UniqueName);
					if (!rt.slot.IsEmpty) rt.slot.RemoveItem(rt.slot.itemInstance.Amount);
				}
				Check(ref ok, bad.Count == 0, who + (items.Count - bad.Count) + " of " + items.Count + " items researched, each used up" + (bad.Count > 0 ? "; not: " + string.Join(", ", bad.ToArray()) : ""));
				bad.Clear();
				foreach (ExtraUpgrades.Upgrade u in all)
				{
					bool can = UpgradeTable.CanLearn(u);
					UpgradeTable.AskLearn(u);
					for (float t = 0f; t < 4f && !(UpgradeTable.IsLearned(u) && u.Item.settings_recipe.Learned); t += 0.1f) yield return new WaitForSeconds(0.1f);
					if (!can || !UpgradeTable.IsLearned(u) || !u.Item.settings_recipe.Learned) bad.Add(u.Display + (can ? "" : " (not learnable)"));
				}
				Check(ref ok, bad.Count == 0, who + (all.Count - bad.Count) + " of " + all.Count + " upgrades learned" + (bad.Count > 0 ? "; not: " + string.Join(", ", bad.ToArray()) : ""));
			}
			else if (part == "state")
			{
				yield return new WaitForSeconds(0.5f);
				List<ExtraUpgrades.Upgrade> not = all.Where(u => !UpgradeTable.IsLearned(u) || !ExtraUpgrades.Craftable(u) || !u.Item.settings_recipe.Learned).ToList();
				Check(ref ok, not.Count == 0, who + "all " + all.Count + " upgrades learned and craftable here" + (not.Count > 0 ? "; not: " + string.Join(", ", not.Select(u => u.Display).ToArray()) : ""));
				Log("UM state " + UtRole + ": " + UpgradeTable.State());
			}
			else if (part == "craft")
			{
				var bad = new List<string>();
				foreach (ExtraUpgrades.Upgrade u in all)
				{
					var r = new GupResult();
					yield return GupCraft(player, u.Item, r);
					int have = player.Inventory.GetItemCount(u.Item.UniqueName);
					if (have > 0) player.Inventory.RemoveItem(u.Item.UniqueName, have);
					if (!r.Ok) bad.Add(u.Display);
				}
				Check(ref ok, bad.Count == 0, who + (all.Count - bad.Count) + " of " + all.Count + " crafted for exactly their cost" + (bad.Count > 0 ? "; not: " + string.Join(", ", bad.ToArray()) : ""));
			}
			else if (part == "place")
			{
				List<Block> floors = BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Foundation").OrderBy(b => b.ObjectIndex).ToList();
				if (floors.Count == 0) { Fail("upgrades mp place: no foundation on the raft"); yield break; }
				Hotbar hotbar = player.Inventory.hotbar;
				Slot slot = player.Inventory.GetSlot(0);
				ItemInstance kept = slot.IsEmpty ? null : slot.itemInstance.Clone();
				var bad = new List<string>();
				int i = 0;
				foreach (ExtraUpgrades.Upgrade u in blocks)
				{
					int before = GupBlocks(u).Count;
					// (in rows high over the raft, 8 m apart: what player 2 places overlapping something else, Raft's host deletes without a word)
					Vector3 local = UmCell(floors[0], i);
					i++;
					slot.SetItem(new ItemInstance(u.Item, 1, u.Item.MaxUses));
					hotbar.SetSelectedSlotIndex(0);
					string error = null;
					// (BlockCreator.Update, the left click: the host makes the block and tells the others, player 2 asks the host)
					try
					{
						Block prefab = u.Item.settings_buildable.GetBlockPrefab(DPS.Default) ?? u.Item.settings_buildable.GetBlockPrefabs()[0];
						if (host)
						{
							bool net = prefab.networkedBehaviour != null;
							var msg = new Message_BlockCreator_PlaceBlock((Messages)29, player.BlockCreator, u.Item.UniqueIndex, SaveAndLoad.GetUniqueObjectIndex(), net ? SaveAndLoad.GetUniqueObjectIndex() : 0u, net ? NetworkUpdateManager.GetUniqueBehaviourIndex() : 0u, local, Vector3.zero, -1, prefab.dpsType);
							player.Network.RPC(msg, Target.Other, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
							player.BlockCreator.CreateBlock(u.Item, msg.LocalPosition, msg.LocalEuler, msg.dpsType, 0, false, msg.blockObjectIndex, msg.networkedObjectIndex, msg.networkedBehaviourIndex);
						}
						else player.SendP2P(new Message_BlockCreator_PlaceBlock((Messages)29, player.BlockCreator, u.Item.UniqueIndex, 0u, 0u, 0u, local, Vector3.zero, 0, prefab.dpsType), EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
					}
					catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
					for (float t = 0f; t < 4f && GupBlocks(u).Count <= before; t += 0.1f) yield return new WaitForSeconds(0.1f);
					yield return new WaitForSeconds(0.1f);
					bool used = slot.IsEmpty;
					if (error != null || GupBlocks(u).Count != before + 1 || !used) bad.Add(u.Display + " (" + (error ?? (GupBlocks(u).Count - before) + " placed, item used up " + used) + ")");
				}
				if (kept != null) slot.SetItem(kept); else if (!slot.IsEmpty) slot.RemoveItem(slot.itemInstance.Amount);
				Check(ref ok, bad.Count == 0, who + (blocks.Count - bad.Count) + " of " + blocks.Count + " placed from the hotbar" + (bad.Count > 0 ? "; not: " + string.Join(", ", bad.ToArray()) : ""));
			}
			else if (part == "use" || part == "use2")
			{
				// (use: the sail, and planks in the chests; use2: the other player puts scrap in them too)
				bool second = part == "use2";
				string put = second ? "Scrap" : "Plank"; int many = second ? UmScraps : UmPlanks;
				Block sailBlock = GupBlocks(blocks.First(u => u.Name == "DI_StormSail")).FirstOrDefault();
				Sail sail = sailBlock != null ? sailBlock.GetComponentInChildren<Sail>(true) : null;
				Check(ref ok, sail != null, who + "a storm sail to open");
				if (!second && sail != null && !sail.open)
				{
					var msg = new Message_NetworkBehaviour((Messages)104, sail);
					if (host) { sail.Open(); player.Network.RPC(msg, Target.Other, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game); }
					else player.Network.SendP2P(player.Network.HostID, msg, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
					for (float t = 0f; t < 4f && !sail.open; t += 0.1f) yield return new WaitForSeconds(0.1f);
				}
				Check(ref ok, sail != null && sail.open, who + "the storm sail opened");
				foreach (string name in UmStorages)
				{
					ExtraUpgrades.Upgrade u = blocks.First(x => x.Name == name);
					Storage_Small st = GupBlocks(u).Select(b => b as Storage_Small ?? b.GetComponentInChildren<Storage_Small>(true)).FirstOrDefault(x => x != null);
					if (st == null) { Check(ref ok, false, who + u.Display + ": no storage"); continue; }
					// (Storage_Small.OnIsRayed, the use button; closing sends what lies in it)
					// (Raft closes a chest that its player is too far from)
					PlayerMove.To(player, st.transform.position + Vector3.up * 1.5f);
					var open = new Message_Storage((Messages)65, player.StorageManager, st);
					if (host) { player.Network.RPC(open, Target.Other, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game); player.StorageManager.OpenStorage(st); }
					else player.Network.SendP2P(player.Network.HostID, open, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
					for (float t = 0f; t < 4f && !st.IsOpen; t += 0.05f) { PlayerMove.To(player, st.transform.position + Vector3.up * 1.5f); yield return new WaitForSeconds(0.05f); }
					bool opened = st.IsOpen;
					Inventory inv = st.GetInventoryReference();
					if (inv != null && inv.GetItemCount(put) == 0) inv.AddItem(put, many);
					for (int k = 0; k < 6; k++) { PlayerMove.To(player, st.transform.position + Vector3.up * 1.5f); yield return new WaitForSeconds(0.05f); }
					// (StorageManager.CloseCurrentStorage would close it here alone)
					UmPressClose();
					for (float t = 0f; t < 4f && st.IsOpen; t += 0.1f) yield return new WaitForSeconds(0.1f);
					Check(ref ok, opened && !st.IsOpen && inv != null && inv.GetItemCount(put) == many, who + u.Display + ": opened, " + many + " " + put + " put in, closed with the use button (opened " + opened + ", closed " + !st.IsOpen + ")");
				}
				Block home = BlockCreator.GetPlacedBlocks().FirstOrDefault(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Foundation");
				if (home != null) PlayerMove.To(player, home.transform.position + Vector3.up * 1.2f);
			}
			else if (part == "check" || part == "check2")
			{
				// (each shows Raft's look until its model is read: all of them within a while)
				float asked = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - asked < 15f && blocks.Any(u => { Block b = GupBlocks(u).FirstOrDefault(); return b != null && UpPartCount(b.gameObject) == 0; })) yield return new WaitForSeconds(0.25f);
				Log("  (" + who + "all models there after " + (Time.realtimeSinceStartup - asked).ToString("F1") + " s)"); yield return new WaitForSeconds(2.5f);
				int good = 0;
				foreach (ExtraUpgrades.Upgrade u in blocks)
				{
					bool one = true;
					List<Block> mine = GupBlocks(u);
					Check(ref one, mine.Count == 1, who + u.Display + " on the raft once (" + mine.Count + ")");
					Block b = mine.FirstOrDefault();
					if (b != null)
					{
						UpgradeBlock ub = b.GetComponent<UpgradeBlock>();
						Check(ref one, ub != null && ub.Upgrade == u, who + u.Display + ": its block is the upgrade's");
						int parts = UpPartCount(b.gameObject);
						string stat; bool better = UpgradeStat(u, u.Base.settings_buildable.GetBlockPrefabs()[0], b, out stat);
						Check(ref one, parts > 0 && better, who + u.Display + ": own 3D parts " + parts + "; " + stat);
						if (UmStorages.Contains(u.Name))
						{
							Storage_Small st = b as Storage_Small ?? b.GetComponentInChildren<Storage_Small>(true);
							Inventory inv = st != null ? st.GetInventoryReference() : null;
							int planks = inv != null ? inv.GetItemCount("Plank") : -1, scraps = inv != null ? inv.GetItemCount("Scrap") : -1, want = part == "check2" ? UmScraps : 0;
							Check(ref one, planks == UmPlanks && scraps == want, who + u.Display + ": " + planks + " planks and " + scraps + " scrap in it (" + UmPlanks + " and " + want + " put in)");
						}
						Sail sail = u.Name == "DI_StormSail" ? b.GetComponentInChildren<Sail>(true) : null;
						if (sail != null)
						{
							Raft raft = ComponentManager<Raft>.Value;
							Check(ref one, sail.open && ExtraUpgrades.StormSailsOpen == 1, who + "the storm sail is open here (" + sail.open + ", counted " + ExtraUpgrades.StormSailsOpen + "), drift speed " + (raft != null ? raft.waterDriftSpeed.ToString("0.00") : "?"));
						}
					}
					if (one) good++; else ok = false;
				}
				Check(ref ok, good == blocks.Count, who + good + " of " + blocks.Count + " placed upgrades right here");
			}
			else if (part == "overlap")
			{
				// (host, alone: would Raft's host keep each of them when player 2 places it in free space? Raft's own block at the same spot tells if it is the spot)
				List<Block> floors = BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Foundation").OrderBy(b => b.ObjectIndex).ToList();
				if (!host || floors.Count == 0) { Fail("upgrades mp overlap: as the host, on a raft"); yield break; }
				for (int round = 0; round < 2; round++)
				{
					var made = new List<Block>();
					int bad = 0;
					for (int i = 0; i < blocks.Count; i++)
					{
						ExtraUpgrades.Upgrade u = blocks[i];
						foreach (Item_Base item in new[] { u.Item, u.Base })
						{
							Block prefab = item.settings_buildable.GetBlockPrefab(DPS.Default) ?? item.settings_buildable.GetBlockPrefabs()[0];
							Block b = player.BlockCreator.CreateBlock(item, UmCell(floors[0], i), Vector3.zero, prefab.dpsType, -1, false, 0u, 0u, 0u);
							string with = UmOverlap(b);
							if (with != null) { bad++; Log("UM overlap round " + round + ": " + item.UniqueName + " in cell " + i + ": " + with); }
							// (round 0: the upgrades stay, as in the two-player test; round 1: each alone)
							if (b != null && (round == 1 || item != u.Item)) { BlockCreator.RemoveBlockNetwork(b, null, true); yield return null; }
							else if (b != null) { made.Add(b); if (item == u.Item) break; }
						}
						if (i % 8 == 7) yield return null;
					}
					foreach (Block b in made) if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true);
					yield return new WaitForSeconds(0.5f);
					Check(ref ok, bad == 0, who + "overlap round " + round + ": " + bad + " overlapping");
				}
			}
			else if (part == "toolraft")
			{
				// (host: 5x5 floors, for the axes to chop at)
				if (!host || !KrakenGrowRaft(player, new List<Block>())) { Fail("upgrades mp toolraft: as the host, on a raft"); yield break; }
				yield return new WaitForSeconds(1f);
				Check(ref ok, StormSeas.Foundations().Count > 20, who + StormSeas.Foundations().Count + " floors");
			}
			else if (part == "floors")
			{
				yield return new WaitForSeconds(0.5f);
				Log("UM floors: " + string.Join(",", StormSeas.Foundations().Select(b => b.ObjectIndex.ToString()).OrderBy(x => x).ToArray()));
			}
			else if (part == "watch" || part == "hold")
			{
				// (CIUMp hold <name,name> <seconds each> by one player, CIUMp watch <name,name> [nopics] by the other; no names: every hand tool)
				List<ExtraUpgrades.Upgrade> gear = all.Where(u => u.Held != null).ToList();
				if (more.Length > 0 && more[0].StartsWith("DI_")) gear = more[0].Split(',').Select(n => gear.FirstOrDefault(u => u.Name == n) ?? UmoAll().FirstOrDefault(u => u.Name == n && u.Item != null)).ToList(); // (the deep-sea tools by name too)
				if (gear.Contains(null)) { Fail("upgrades mp " + part + ": no such hand tool in " + more[0]); yield break; }
				var r = new bool[] { true };
				if (part == "watch") yield return UmWatch(player, gear, who, r, !more.Contains("nopics"));
				else
				{
					float each; if (!float.TryParse(more.LastOrDefault() ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out each)) each = 5f;
					foreach (ExtraUpgrades.Upgrade u in gear)
					{
						KeepAlive(player);
						bool held = GrHold(player, u.Name);
						yield return new WaitForSecondsRealtime(each);
						GameObject model = CuHandModel(player, u.Name);
						Check(ref r[0], held && model != null && model.activeInHierarchy && player.PlayerItemManager.useItemController.GetCurrentItemInHand() == u.Item, who + u.Display + " in hand for " + each.ToString("F0") + " s");
					}
				}
				ok = r[0];
			}
			else if (part == "tools") { var r = new bool[] { true }; yield return UmTools(player, all.Where(u => u.Held != null).ToList(), who, r); ok = r[0]; }
			else if (part == "end")
			{
				foreach (ExtraUpgrades.Upgrade u in blocks) foreach (Block b in GupBlocks(u)) BlockCreator.RemoveBlockNetwork(b, null, true);
				foreach (ResearchTable t in UtTables()) { Block b = t.GetComponentInParent<Block>(); if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); }
				yield return new WaitForSeconds(1f);
				if (umState != null) UpgradeTable.SetState(umState);
				GupBroadcast();
				if (umOptions != null) WorldOptions.Set(umOptions);
				umOptions = null; umState = null;
				yield return new WaitForSeconds(0.5f);
				Check(ref ok, blocks.All(u => GupBlocks(u).Count == 0), who + "none of them left on the raft");
			}
			else { Fail("CIUMp setup|research|state|craft|place|overlap|use|use2|check|check2|toolraft|tools|hold|watch|floors|end"); yield break; }
			if (ok) Log("PASS: upgrades mp " + part + " " + UtRole); else Fail("upgrades mp " + part + " " + UtRole);
		}
	}
}
