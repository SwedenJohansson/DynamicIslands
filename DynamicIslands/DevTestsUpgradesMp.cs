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
		const int UmPlanks = 5;
		static readonly string[] UmStorages = { "DI_BigFridge", "DI_DeepCupboard", "DI_ReinforcedChest", "DI_ReinforcedBox", "DI_ReinforcedStorage" };

		static List<ExtraUpgrades.Upgrade> UmBlocks()
		{
			return UpgradeTable.Teaches.Where(u => u.Item != null && u.Item.settings_buildable != null && u.Item.settings_buildable.Placeable).ToList();
		}

		[ConsoleCommand(name: "CIUMp", docs: "Dev, world 'CI ...' (two players; alone it works too): every extra upgrade by player 2. CIUMp setup (host: option on, nothing researched or learned, an upgrade table) / research (this player puts one of every research item in the table, then learns every upgrade) / state (either: all learned and craftable) / craft (this player crafts each in the crafting menu for exactly its cost) / place (this player places every block as Raft's click does: from the hotbar, player 2 through the host) / use (this player opens a storm sail and puts planks in the big storages) / check (either: each block there once with its look and its better stat, the sail open and pulling, the planks there) / end (host: all put back)")]
		public static void UmCommand(string[] args) { StartTest(UmRoutine(args != null && args.Length > 0 ? args[0] : "")); }

		static IEnumerator UmRoutine(string part)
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
					Block floor = floors[i % floors.Count];
					Collider[] cs = floor.GetComponentsInChildren<Collider>();
					float top = cs.Length > 0 ? cs.Max(c => c.bounds.max.y) - floor.transform.position.y : 0.5f;
					int k = i++ / floors.Count;
					Vector3 local = floor.transform.localPosition + new Vector3((k % 2 == 0 ? -0.35f : 0.35f), top, (k / 2 % 2 == 0 ? -0.35f : 0.35f));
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
			else if (part == "use")
			{
				Block sailBlock = GupBlocks(blocks.First(u => u.Name == "DI_StormSail")).FirstOrDefault();
				Sail sail = sailBlock != null ? sailBlock.GetComponentInChildren<Sail>(true) : null;
				Check(ref ok, sail != null, who + "a storm sail to open");
				if (sail != null && !sail.open)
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
					var open = new Message_Storage((Messages)65, player.StorageManager, st);
					if (host) { player.Network.RPC(open, Target.Other, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game); player.StorageManager.OpenStorage(st); }
					else player.Network.SendP2P(player.Network.HostID, open, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
					for (float t = 0f; t < 4f && !st.IsOpen; t += 0.1f) yield return new WaitForSeconds(0.1f);
					bool opened = st.IsOpen;
					Inventory inv = st.GetInventoryReference();
					if (inv != null && inv.GetItemCount("Plank") == 0) inv.AddItem("Plank", UmPlanks);
					yield return new WaitForSeconds(0.3f);
					player.StorageManager.CloseCurrentStorage();
					for (float t = 0f; t < 4f && st.IsOpen; t += 0.1f) yield return new WaitForSeconds(0.1f);
					Check(ref ok, opened && !st.IsOpen && inv != null && inv.GetItemCount("Plank") == UmPlanks, who + u.Display + ": opened, " + UmPlanks + " planks put in, closed (opened " + opened + ", closed " + !st.IsOpen + ")");
				}
			}
			else if (part == "check")
			{
				yield return new WaitForSeconds(2.5f);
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
							int planks = st != null && st.GetInventoryReference() != null ? st.GetInventoryReference().GetItemCount("Plank") : -1;
							Check(ref one, planks == UmPlanks, who + u.Display + ": " + planks + " planks in it (" + UmPlanks + " put in)");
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
			else { Fail("CIUMp setup|research|state|craft|place|use|check|end"); yield break; }
			if (ok) Log("PASS: upgrades mp " + part + " " + UtRole); else Fail("upgrades mp " + part + " " + UtRole);
		}
	}
}
