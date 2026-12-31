using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using UnityEngine.UI;
using DynamicIslands.Editor;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>CITrophyHand: the trophies as a player handles them (the user, 12-27: "make sure they can be rotated and placed and all that original raft offers").</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CITrophyHand", docs: "Dev, world (host, a raft with a foundation): each of the twenty trophies and ten decorations held in the hotbar, turned with Raft's own turning, placed by Raft's own aim and click on the floor and on a table, kept as turned, used up from the hotbar, then picked up with Raft's own picking up and back in the inventory; and every kind of surface that takes Raft's world globe takes them - 'CITrophyHand [part of a name]'")]
		public static void TrophyHandCommand(string[] args) { StartTest(TrophyHandRoutine(args ?? new string[0])); }

		static string TurnsOf(Block b) { return b == null ? "none" : "rotateable " + b.isRotateable + ", freely " + b.canRotateFreely + ", step " + b.rotateAmount + ", snap " + b.snapRotateAmount + ", to quads " + b.snapsToQuads + ", on top " + b.snapsToTopCollider + ", forced " + b.forceRotationToQuadDirection; }

		static IEnumerator TrophyHandRoutine(string[] args)
		{
			trophyWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer();
			if (!CvInTestWorld("trophies by hand") || !Raft_Network.IsHost || me == null) { TrophyCheck(false, "host, in a test world"); TrophiesDone("by hand"); yield break; }
			yield return EnsureAlive();
			PatchPlaceReal(); BlockCreator bc = me.BlockCreator; Hotbar hotbar = Traverse.Create(me.Inventory).Field("hotbar").GetValue<Hotbar>(); RemovePlaceables hand = me.GetComponentInChildren<RemovePlaceables>(true);
			TrophyCheck(hand != null && hotbar != null, "Raft's hotbar and its picking up are there");
			Item_Base globe = ItemManager.GetItemByName(Trophies.BaseName); List<Upgrade> all = Trophies.All.Where(u => args.Length == 0 || u.Name.IndexOf(args[0], StringComparison.OrdinalIgnoreCase) >= 0).ToList();
			foreach (string other in new[] { Trophies.BaseName, "Placeable_Flowerpot_Small", "Placeable_Lantern_Metal", "Placeable_Chair_Wood", "Placeable_Storage_Small" })
			{
				Item_Base o = ItemManager.GetItemByName(other); if (o != null && o.settings_buildable != null) Log("  Raft's " + other + ": " + TurnsOf(o.settings_buildable.GetBlockPrefab(0)));
			}
			// every kind of surface Raft knows: what takes the globe takes a trophy
			var kinds = Resources.FindObjectsOfTypeAll<SO_BlockQuadType>().Where(q => q != null).ToList(); List<SO_BlockQuadType> takes = kinds.Where(q => q.AcceptsBlock(globe)).ToList();
			Log("  surfaces that take the globe: " + string.Join(", ", takes.Select(q => q.name).Distinct().ToArray()) + " (of " + string.Join(", ", kinds.Select(q => q.name).Distinct().ToArray()) + ")");
			foreach (Upgrade u in all) { List<string> not = takes.Where(q => !q.AcceptsBlock(u.Item)).Select(q => q.name).Distinct().ToList(); if (not.Count > 0) TrophyCheck(false, u.Name + " isn't taken by " + string.Join(", ", not.ToArray())); }

			// room on the raft: a ring of foundations round it (a new raft is two by two)
			Raft raft = UnityEngine.Object.FindObjectOfType<Raft>(); List<Block> floors = StormSeas.Foundations(); if (floors.Count == 0) { TrophyCheck(false, "the raft has no foundation"); TrophiesDone("by hand"); yield break; }
			Vector3 o0 = floors[0].transform.localPosition; var cells = new HashSet<Vector2Int>(floors.Select(b => StormSeas.CellOf(b.transform.localPosition, o0))); Item_Base floorItem = ItemManager.GetItemByName("Block_Foundation");
			if (cells.Count < 14) foreach (Vector2Int c in cells.SelectMany(c => new[] { -1, 0, 1 }.SelectMany(x => new[] { -1, 0, 1 }.Select(z => new Vector2Int(c.x + x, c.y + z)))).Distinct().Where(c => !cells.Contains(c)).ToList())
				try { bc.CreateBlockCheat(floorItem, o0 + new Vector3(c.x * HeadStart.Cell, 0f, c.y * HeadStart.Cell), Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (a foundation: " + e.Message + ")"); }
			yield return new WaitForSecondsRealtime(0.5f);

			Item_Base tableItem = ItemManager.GetItemByName("Placeable_Table_Basic"); Block table = null;
			MenuType menuWas = CanvasHelper.ActiveMenu; var turn = AccessTools.Method(typeof(BlockCreator), "RotateBlock"); int n = 0;
			try
			{
				foreach (Upgrade u in all)
				{
					Item_Base item = u.Item; if (item == null) { TrophyCheck(false, u.Name + ": no item"); continue; }
					foreach (bool onTable in n++ % 4 == 0 && table != null ? new[] { false, true } : new[] { false })
					{
						string who = u.Name + (onTable ? " on a table" : ""); int had = me.Inventory.GetItemCount(item.UniqueName);
						int hot = me.Inventory.hotslotCount > 0 ? me.Inventory.hotslotCount : 10; Slot into = me.Inventory.allSlots.Take(hot).FirstOrDefault(s => s != null && s.IsEmpty) ?? me.Inventory.allSlots[0];
						into.SetItem(new ItemInstance(item, 1, item.MaxUses)); hotbar.SetSelectedSlotIndex(me.Inventory.allSlots.IndexOf(into)); hotbar.ReselectCurrentSlot(); yield return new WaitForSecondsRealtime(0.4f);
						Block ghost = Traverse.Create(bc).Field("selectedBlock").GetValue<Block>();
						if (ghost == null || Traverse.Create(bc).Field("selectedBuildableItem").GetValue<Item_Base>() != item) { TrophyCheck(false, who + ": not held as something to place"); into.Reset(); continue; }
						if (n == 1) Log("  a trophy: " + TurnsOf(ghost));
						string[] found = new string[2];
						if (onTable)
						{
							foreach (BlockQuad q in table.GetComponentsInChildren<BlockQuad>(true).Where(q => q.quadType != null && FaceFor(q, item).HasValue))
							{
								realAim = SurfacePoint(q, Vector3.up); CanvasHelper.ActiveMenu = MenuType.None; yield return null; yield return null; yield return null;
								BlockQuad at = Traverse.Create(bc).Field("quadAtCursor").GetValue<BlockQuad>(); object err = AccessTools.Method(typeof(BlockCreator), "CanBuildBlock").Invoke(bc, new object[] { ghost }); found[1] = (at != null ? at.name : "no surface") + ", " + err;
								if (at != null && at.GetComponentInParent<Block>() == table && Convert.ToInt32(err) == 0) { found[0] = "yes"; break; }
							}
						}
						else yield return GreenSpot(bc, item, me, found);
						if (found[0] == null) { TrophyCheck(false, who + ": nowhere green (" + found[1] + ")"); realAim = null; into.Reset(); continue; }
						// (Raft's own turning, as while its turn key is held)
						float a0 = ghost.transform.localEulerAngles.y; for (int i = 0; i < 5; i++) { CanvasHelper.ActiveMenu = MenuType.None; turn.Invoke(bc, new object[] { ghost, 9f, false }); yield return null; }
						yield return null; float a1 = ghost.transform.localEulerAngles.y; TrophyCheck(Mathf.Abs(Mathf.DeltaAngle(a0, a1)) > 5f, who + ": turned from " + a0.ToString("0") + " to " + a1.ToString("0") + " degrees");
						// (turned, it may touch what stands beside it: turned on until Raft says green, as a player does)
						Func<bool> green = () => Convert.ToInt32(AccessTools.Method(typeof(BlockCreator), "CanBuildBlock").Invoke(bc, new object[] { ghost })) == 0;
						for (int i = 0; i < 24 && !green(); i++) { turn.Invoke(bc, new object[] { ghost, 15f, false }); yield return null; yield return null; }
						a1 = ghost.transform.localEulerAngles.y;
						var before = new HashSet<Block>(BlockCreator.GetPlacedBlocks()); Block made = null;
						for (int f = 0; f < 40 && made == null; f++) { CanvasHelper.ActiveMenu = MenuType.None; if (f % 8 == 0) realClickFrame = Time.frameCount + 1; yield return null; made = BlockCreator.GetPlacedBlocks().FirstOrDefault(b => b != null && !before.Contains(b)); }
						if (made == null) { BlockQuad q = Traverse.Create(bc).Field("quadAtCursor").GetValue<BlockQuad>(); found[1] = "Raft says " + AccessTools.Method(typeof(BlockCreator), "CanBuildBlock").Invoke(bc, new object[] { ghost }) + ", " + (q != null ? q.name : "no surface"); }
						realClickFrame = -1; realAim = null; yield return new WaitForSecondsRealtime(0.3f);
						if (made == null) { TrophyCheck(false, who + ": the click placed nothing (" + found[1] + ")"); into.Reset(); continue; }
						TrophyCheck(made.buildableItem == item && Mathf.Abs(Mathf.DeltaAngle(made.transform.localEulerAngles.y, a1)) < 1f, who + ": placed, turned as it was held (" + made.transform.localEulerAngles.y.ToString("0") + ")");
						if (!onTable) Log("  " + who + " stands " + (made.transform.localPosition.y - floors[0].transform.localPosition.y).ToString("F3") + " m over the foundation's pivot (the deck a player walks on: " + (HeadStart.FoundationTop(floors[0], raft) - floors[0].transform.localPosition.y).ToString("F3") + ")");
						if (onTable) TrophyCheck(made.transform.position.y > table.transform.position.y + 0.3f, who + ": it stands on top (" + (made.transform.position.y - table.transform.position.y).ToString("0.00") + " m over the table's foot)");
						TrophyCheck(me.Inventory.GetItemCount(item.UniqueName) == had, who + ": used up from the hotbar");
						if (table == null && tableItem != null)
						{
							// (a table for the later ones, a cell or two away, at the height the first trophy stands at on the floor)
							Block under = StormSeas.Foundations().Where(b => Vector3.Distance(b.transform.position, me.transform.position) > 1.6f && Vector3.Distance(b.transform.position, made.transform.position) > 1f).OrderBy(b => Vector3.Distance(b.transform.position, me.transform.position)).FirstOrDefault();
							if (under != null) table = bc.CreateBlockCheat(tableItem, new Vector3(under.transform.localPosition.x, made.transform.localPosition.y, under.transform.localPosition.z), Vector3.zero, made.dpsType, -1);
						}
						Traverse.Create(hand).Method("PickupBlock", new[] { typeof(Block) }).GetValue(made);
						for (float w = 0f; w < 5f && made != null && BlockCreator.GetPlacedBlocks().Contains(made); w += Time.unscaledDeltaTime) yield return null;
						yield return new WaitForSecondsRealtime(0.2f); int now = me.Inventory.GetItemCount(item.UniqueName);
						TrophyCheck((made == null || !BlockCreator.GetPlacedBlocks().Contains(made)) && now == had + 1, who + ": picked up, one back in the inventory (" + had + " -> " + now + ")"); if (now > had) me.Inventory.RemoveItem(item.UniqueName, now - had);
					}
				}
			}
			finally { TrophyCheck(table != null || all.Count < 5, "a table to put them on"); realAim = null; realClickFrame = -1; if (table != null) BlockCreator.RemoveBlockNetwork(table, null, true); CanvasHelper.ActiveMenu = menuWas; }
			// given by a quest, a chest or a zone: twenty at once, then the rest (a new player's bags hold no more)
			for (int from = 0; from < all.Count; from += 20)
			{
				List<Upgrade> lot = all.Skip(from).Take(20).ToList(); List<string> given = TriggerZone.Give(lot.Select(u => new KeyValuePair<string, int>(u.Name, 1))); yield return null;
				TrophyCheck(given.Count == lot.Count && lot.All(u => me.Inventory.GetItemCount(u.Name) > 0), given.Count + " given as a reward are in the inventory"); foreach (Upgrade u in lot) { int c = me.Inventory.GetItemCount(u.Name); if (c > 0) me.Inventory.RemoveItem(u.Name, c); }
			}
			TrophiesDone("by hand");
		}

		[ConsoleCommand(name: "CIBackpacks", docs: "Dev, world: how many slots Raft's bags open and how many the inventory window has for them")]
		public static void BackpacksCommand()
		{
			PlayerInventory inv = RAPI.GetLocalPlayer() != null ? RAPI.GetLocalPlayer().Inventory : null; if (inv == null) { Fail("backpacks: in a world"); return; }
			var slots = Traverse.Create(inv).Field("backpackSlots").GetValue<List<Slot>>(); var g = Traverse.Create(inv).Field("gridLayoutGroup").GetValue<GridLayoutGroup>();
			foreach (Equipment_Backpack b in RAPI.GetLocalPlayer().GetComponentsInChildren<Equipment_Backpack>(true)) Log("  bag " + b.name + ": " + Traverse.Create(b).Field("extraBackpackSlots").GetValue<int>() + " slots");
			Log("PASS: backpacks: the window has " + (slots != null ? slots.Count : -1) + " slots for bags, of " + inv.allSlots.Count + " in all, hotbar " + inv.hotslotCount + (g != null ? ", " + g.constraint + " " + g.constraintCount + ", window " + ((RectTransform)g.transform).rect.size + ", cell " + g.cellSize : ""));
		}

		[ConsoleCommand(name: "CITrophyEditor", docs: "Dev, island editor: 'trophy' typed in the item picker shows all twenty and 'decor' the ten decorations, each click puts one into a chest (three chests hold them all) with its name and picture, a quest's reward takes them too, and the island saves and loads with them")]
		public static void TrophyEditorCommand() { StartTest(TrophyEditorRoutine()); }

		static IEnumerator TrophyEditorRoutine()
		{
			yield return WaitForEditor(false); EditorUI.SetTab(TAB.ObjectPlace); trophyWrong.Clear(); GameObject po = GameObject.Find("PlacedObjects"); if (po == null || terraineditor.terrain == null) { TrophyCheck(false, "in the island editor"); TrophiesDone("in the editor"); yield break; }
			Transform placed = po.transform; Vector3 c0 = terraineditor.terrain.transform.position + new Vector3(500f, DynamicIslands.EditorWaterLevel + 1f, 500f); List<Upgrade> all = Trophies.All.ToList(); var chests = new List<EditorGameObject>();
			for (int k = 0; k < 3; k++)
			{
				EditorGameObject chest = PlaceForTest("Loot_Chest", c0 + new Vector3(4f * k, 0f, 0f), placed); chests.Add(chest); if (chest == null) { TrophyCheck(false, "a chest"); TrophiesDone("in the editor"); yield break; }
				PropsCommand.Change(chest, ObjectProps.With(chest.Props, ObjectProps.LootItems, "")); ItemPickerWindow.Open(chest); yield return null; yield return null;
				InputField f = UnityEngine.Object.FindObjectOfType<ItemPickerWindow>().GetComponentInChildren<InputField>(); string word = k < 2 ? "trophy" : "decor"; f.text = word; yield return null;
				Dictionary<string, Button> tiles = UnityEngine.Object.FindObjectOfType<ItemPickerWindow>().GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Item_", StringComparison.Ordinal)).GroupBy(b => b.name.Substring(5)).ToDictionary(g => g.Key, g => g.First());
				if (k != 1) { List<Upgrade> these = k == 0 ? all.Take(20).ToList() : all.Skip(20).ToList(); List<string> not = these.Where(u => !tiles.ContainsKey(u.Name) || tiles[u.Name].GetComponentsInChildren<Image>().All(i => i.sprite != u.Item.settings_Inventory.Sprite)).Select(u => u.Name).ToList(); TrophyCheck(not.Count == 0, "'" + word + "' in the picker shows all " + these.Count + " with their pictures" + (not.Count > 0 ? ", not " + string.Join(", ", not.ToArray()) : "")); Screenshot(new[] { k == 0 ? "trophies_picker" : "decorations_picker" }); yield return new WaitForSecondsRealtime(0.5f); }
				foreach (Upgrade u in all.Skip(k * 10).Take(10)) { Button b; if (tiles.TryGetValue(u.Name, out b)) b.onClick.Invoke(); }
				yield return null; f.text = ""; ItemPickerWindow.Close(); List<string> has = ObjectProps.Loot(chest.Props).Select(l => l.Key).ToList(); TrophyCheck(all.Skip(k * 10).Take(10).All(u => has.Contains(u.Name)), "chest " + (k + 1) + " holds ten of them: " + has.Count);
			}
			string reward = ""; ItemPickerWindow.OpenFor(() => reward, v => reward = v); yield return null; foreach (Button b in UnityEngine.Object.FindObjectOfType<ItemPickerWindow>().GetComponentsInChildren<Button>().Where(b => b.name == "Item_" + all[0].Name)) b.onClick.Invoke(); ItemPickerWindow.Close(); TrophyCheck(reward.StartsWith(all[0].Name, StringComparison.Ordinal), "a quest's reward takes one: " + reward);
			bool saved = DynamicIslands.SaveIsland("citrophies"); foreach (Transform child in placed) UnityEngine.Object.Destroy(child.gameObject); yield return null; DynamicIslands.LoadIsland("citrophies"); yield return new WaitForSecondsRealtime(1f);
			var back = new HashSet<string>(placed.GetComponentsInChildren<EditorGameObject>().Where(e => e.GameObjectName == "Loot_Chest").SelectMany(e => ObjectProps.Loot(e.Props)).Select(l => l.Key)); TrophyCheck(saved && all.All(u => back.Contains(u.Name)), "the saved island has them all in its chests: " + back.Count);
			System.IO.File.Delete(IslandSpawner.PathFor("citrophies")); TrophiesDone("in the editor");
		}
	}
}
