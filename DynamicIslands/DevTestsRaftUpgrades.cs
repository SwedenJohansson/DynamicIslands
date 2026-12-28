using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// Tests of the 10-30 raft upgrades (ExtraUpgrades 29470-29499: drawn darker, Upgrade.Dark). CIRaftUpgrades runs on the
	/// host alone; place / check / end prove they keep their stats over a save and reload and on player 2 (as CIUpgradesCraft).
	/// </summary>
	public static partial class DevTests
	{
		static HashSet<string> rupOptions;
		static string rupTableState;
		/// <summary>Planks put in the reinforced small storage by "place" and looked for by "check".</summary>
		const int RupPlanks = 7;

		static List<ExtraUpgrades.Upgrade> RupList(string only)
		{
			return ExtraUpgrades.All.Where(u => u.Index >= 29470 && u.Index <= 29499 && u.Item != null
				&& (only == null || u.Name.IndexOf(only, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
		}

		static string RupRole { get { return Raft_Network.IsHost ? "host" : "client"; } }

		/// <summary>Whether a renderer wears a tinted copy of its texture (Raft's painted blocks have no colour to tint: WorldRandomizer.TintTextures).</summary>
		static bool RupTexture(Renderer r)
		{
			var block = new MaterialPropertyBlock();
			r.GetPropertyBlock(block);
			if (block.isEmpty) return false;
			return new[] { "_Diffuse", "_MainTex" }.Select(p => block.GetTexture(p)).Any(t => t != null && t.name.StartsWith("CI_Tinted_", StringComparison.Ordinal));
		}

		/// <summary>Whether a placed upgrade's block looks it: some renderer tinted and the glints there.</summary>
		static bool RupLooks(Block b, out string what)
		{
			int tinted = b.GetComponentsInChildren<Renderer>(true).Count(r => HasTint(r) || RupTexture(r));
			Transform glints = b.transform.Find(ExtraUpgrades.ShineName);
			int parts = UpPartCount(b.gameObject);
			ParticleSystem ps = glints != null ? glints.GetComponent<ParticleSystem>() : null;
			float box = ps != null ? ps.shape.scale.magnitude : 0f;
			UpgradeBlock own = b.GetComponent<UpgradeBlock>(); if (own != null && own.Upgrade != null && UmoOwn(own.Upgrade)) { what = "a whole model of its own on " + UmoShown(b.gameObject).Count + " objects"; return UmoShown(b.gameObject).Count > 0; }
			what = tinted + " tinted renderers, glints " + (glints != null) + " in a box of " + box.ToString("F1") + " m, own 3D parts " + parts;
			return tinted > 0 && glints != null && box < ExtraUpgrades.BigBox && parts > 0;
		}

		[ConsoleCommand(name: "CIRaftUpgrades", docs: "Dev, world: the 10-30 raft upgrades (reinforced small storage and storage box, quick grill, induction grill, arc furnace, long net, greenhouse bed, advanced greenhouse, comfy hammock, winch anchor, roaring fireplace). CIRaftUpgrades [name] (host): each one darker than the first upgrades (its tint at most DarkShade bright, its glints full colour, its own icon), not learnable at an empty upgrade table, researched there with one of each research item (put in a placed upgrade table's slot, Research pressed: UpgradeTable.AskResearch), then learnable and learned (AskLearn) and craftable; placed (floating, as a cheat): tinted with glints and with its better stat than its base item's (cook time, slots, net width and items, respawn and healing, anchor drop and weigh speed, light range); all put back after. CIRaftUpgrades place (host: option on, all learned and told to the players, each placed on the raft, 7 planks in the reinforced small storage) / CIRaftUpgrades check (either player, after CISave and a reload: each on the raft once, its block the upgrade's, tinted, with its stat, still learned and craftable, the planks still in the storage) / CIRaftUpgrades end (host: taken down, the table and the option as they were)")]
		public static void RaftUpgradesCommand(string[] args)
		{
			string a = args != null && args.Length > 0 ? args[0] : null;
			if (a == "place" || a == "check" || a == "end") StartTest(RaftUpgradesPartRoutine(a));
			else StartTest(RaftUpgradesRoutine(a));
		}

		static IEnumerator RaftUpgradesRoutine(string only)
		{
			yield return UpgradeSculpts.ReadAll();
			Network_Player player = RAPI.GetLocalPlayer();
			Item_Base tableItem = ExtraUpgrades.TableItem;
			if (player == null || !CustomIslandSpawner.RaftPosition.HasValue || !Raft_Network.IsHost || tableItem == null) { Fail("raft upgrades: host, in a world"); yield break; }
			bool ok = true;
			List<ExtraUpgrades.Upgrade> ups = RupList(only);
			Check(ref ok, ups.Count > 0 && (only != null || ups.Count == 29), ups.Count + " raft upgrades registered");
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			string stateBefore = UpgradeTable.State();
			var learnedBefore = ups.ToDictionary(u => u, u => u.Base.settings_recipe.Learned);
			var made = new List<Block>();
			Block table = null;
			try
			{
				WorldOptions.Set(new HashSet<string>(optionsBefore) { WorldOptions.Upgrades });
				UpgradeTable.SetState("|");
				table = player.BlockCreator.CreateBlockCheat(tableItem, new Vector3(-8f, 30f, 0f), Vector3.zero, DPS.Default, 0);
				yield return new WaitForSeconds(0.8f);
				ResearchTable rt = table != null ? table.GetComponentInChildren<ResearchTable>(true) : null;
				Check(ref ok, rt != null && rt.slot != null && UpgradeTableMenu.IsUpgradeTable(rt), "an upgrade table placed, with its slot");
				if (rt == null || rt.slot == null) { Fail("raft upgrades"); yield break; }
				int n = 0;
				foreach (ExtraUpgrades.Upgrade u in ups)
				{
					// the look: darker than the first upgrades, the glints in the full colour, an icon of its own
					float top = Mathf.Max(u.Tint.r, u.Tint.g, u.Tint.b), glint = Mathf.Max(u.ShineColor.r, u.ShineColor.g, u.ShineColor.b);
					Check(ref ok, u.Dark && top <= ExtraUpgrades.DarkShade + 0.01f && glint > 0.99f
						&& u.Item.settings_Inventory.Sprite != null && u.Item.settings_Inventory.Sprite != u.Base.settings_Inventory.Sprite,
						u.Display + ": darker (tint " + top.ToString("0.00") + " bright, glints " + glint.ToString("0.00") + "), its own icon");
					// research at the upgrade table with real items
					List<Item_Base> items = UpgradeTable.ResearchItems(u).Distinct().ToList();
					bool before = UpgradeTable.CanLearn(u) || UpgradeTable.IsLearned(u) || ExtraUpgrades.Craftable(u);
					bool fresh = items.Any(it => !UpgradeTable.IsResearched(it));
					Check(ref ok, !fresh || !before, u.Display + ": not learnable or craftable before its items are researched");
					foreach (Item_Base it in items)
					{
						if (UpgradeTable.IsResearched(it)) continue;
						rt.slot.SetItem(new ItemInstance(it, 1, it.MaxUses));
						bool did = UpgradeTable.AskResearch(rt.slot);
						yield return null;
						Check(ref ok, did && UpgradeTable.IsResearched(it) && rt.slot.IsEmpty, u.Display + ": " + it.UniqueName + " researched at the table, used up");
						if (!rt.slot.IsEmpty) rt.slot.RemoveItem(rt.slot.itemInstance.Amount);
					}
					Check(ref ok, UpgradeTable.CanLearn(u), u.Display + ": learnable once its " + items.Count + " items are researched (" + string.Join(", ", items.Select(i => i.UniqueName).ToArray()) + ")");
					UpgradeTable.AskLearn(u);
					yield return null; yield return null;
					Check(ref ok, UpgradeTable.IsLearned(u) && ExtraUpgrades.Craftable(u) && u.Item.settings_recipe.Learned, u.Display + ": learned and craftable");
					// placed: tinted, glints, its better stat
					Block b = null;
					try { b = player.BlockCreator.CreateBlockCheat(u.Item, new Vector3(6f * n++, 30f, 8f), Vector3.zero, DPS.Default, 0); }
					catch (Exception ex) { Check(ref ok, false, u.Display + ": placing: " + ex.Message); }
					yield return new WaitForSeconds(0.5f);
					if (b != null) made.Add(b);
					UpgradeBlock ub = b != null ? b.GetComponent<UpgradeBlock>() : null;
					Check(ref ok, ub != null && ub.Upgrade == u, u.Display + ": placed, its block knows it (" + (b != null ? b.name : "nothing") + ")");
					if (b == null) continue;
					string look; Check(ref ok, RupLooks(b, out look), u.Display + ": " + look);
					string stat; bool better = UpgradeStat(u, u.Base.settings_buildable.GetBlockPrefabs()[0], b, out stat);
					Check(ref ok, better && stat != "no stat check", u.Display + ": " + stat);
				}
			}
			finally
			{
				foreach (Block b in made) if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true);
				if (table != null) BlockCreator.RemoveBlockNetwork(table, null, true);
				UpgradeTable.SetState(stateBefore);
				WorldOptions.Set(optionsBefore);
				foreach (var kv in learnedBefore) kv.Key.Base.settings_recipe.Learned = kv.Value;
			}
			yield return new WaitForSeconds(0.5f);
			if (ok) Log("PASS: raft upgrades (" + ups.Count + ")"); else Fail("raft upgrades");
		}

		static IEnumerator RaftUpgradesPartRoutine(string part)
		{
			yield return UpgradeSculpts.ReadAll();
			Network_Player player = RAPI.GetLocalPlayer();
			if (player == null || !CustomIslandSpawner.RaftPosition.HasValue) { Fail("raft upgrades " + part + ": in a world"); yield break; }
			List<ExtraUpgrades.Upgrade> ups = RupList(null);
			bool ok = true;
			if (part == "place")
			{
				if (!Raft_Network.IsHost) { Fail("raft upgrades place: run as the host"); yield break; }
				if (rupOptions == null) { rupOptions = new HashSet<string>(WorldOptions.Current); rupTableState = UpgradeTable.State(); }
				WorldOptions.Set(new HashSet<string>(WorldOptions.Current) { WorldOptions.Upgrades });
				yield return new WaitForSeconds(0.5f);
				foreach (ExtraUpgrades.Upgrade u in ups) UpgradeTable.SetLearned(u, true);
				GupBroadcast();
				List<Block> floors = BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Foundation").ToList();
				if (floors.Count == 0) { Fail("raft upgrades place: no foundation on the raft"); yield break; }
				int i = 0;
				foreach (ExtraUpgrades.Upgrade u in ups)
				{
					foreach (Block old in GupBlocks(u)) BlockCreator.RemoveBlockNetwork(old, null, true);
					Block floor = floors[i % floors.Count];
					Collider[] cs = floor.GetComponentsInChildren<Collider>();
					float top = cs.Length > 0 ? cs.Max(c => c.bounds.max.y) - floor.transform.position.y : 0.5f;
					// (several on one foundation when the raft is small: spread over its corners; the cheat does not mind overlaps)
					int k = i / floors.Count;
					Vector3 local = floor.transform.localPosition + new Vector3((k % 2 == 0 ? -0.35f : 0.35f), top, (k / 2 % 2 == 0 ? -0.35f : 0.35f));
					i++;
					Block placed = null;
					try { placed = player.BlockCreator.CreateBlockCheat(u.Item, local, Vector3.zero, DPS.Default, 0); }
					catch (Exception ex) { Check(ref ok, false, u.Display + ": placing: " + ex.Message); }
					yield return new WaitForSeconds(0.4f);
					Check(ref ok, placed != null && placed.GetComponent<UpgradeBlock>() != null && placed.GetComponent<UpgradeBlock>().Upgrade == u, u.Display + ": placed on the raft");
					if (placed != null && u.Name == "DI_ReinforcedChest")
					{
						var storage = placed.GetComponentInChildren<Storage_Small>(true);
						Inventory inv = storage != null ? HarmonyLib.Traverse.Create(storage).Field("inventoryReference").GetValue<Inventory>() : null;
						if (inv != null) inv.AddItem("Plank", RupPlanks);
						yield return null;
						Check(ref ok, inv != null && inv.GetItemCount("Plank") == RupPlanks, u.Display + ": " + RupPlanks + " planks put in it");
					}
				}
				if (ok) Log("PASS: raft upgrades place (now CISave and reload, then CIRaftUpgrades check on both players; CIRaftUpgrades end cleans up)"); else Fail("raft upgrades place");
				yield break;
			}
			if (part == "end")
			{
				if (!Raft_Network.IsHost) { Fail("raft upgrades end: run as the host"); yield break; }
				foreach (ExtraUpgrades.Upgrade u in ups) foreach (Block b in GupBlocks(u)) BlockCreator.RemoveBlockNetwork(b, null, true);
				yield return new WaitForSeconds(0.5f);
				if (rupTableState != null) UpgradeTable.SetState(rupTableState); else foreach (ExtraUpgrades.Upgrade u in ups) UpgradeTable.SetLearned(u, false);
				GupBroadcast();
				if (rupOptions != null) WorldOptions.Set(rupOptions);
				rupOptions = null; rupTableState = null;
				yield return new WaitForSeconds(0.5f);
				Check(ref ok, ups.All(u => GupBlocks(u).Count == 0), "host: none of them left on the raft");
				if (ok) Log("PASS: raft upgrades end"); else Fail("raft upgrades end");
				yield break;
			}
			// check (after a save and reload, and on player 2)
			yield return new WaitForSeconds(1f);
			Check(ref ok, ups.Count == 29, RupRole + ": " + ups.Count + " raft upgrades registered");
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				List<Block> blocks = GupBlocks(u);
				Check(ref ok, blocks.Count == 1, RupRole + ": " + u.Display + " on the raft once (" + blocks.Count + ")");
				Block b = blocks.FirstOrDefault();
				if (b == null) continue;
				UpgradeBlock ub = b.GetComponent<UpgradeBlock>();
				Check(ref ok, ub != null && ub.Upgrade == u, RupRole + ": " + u.Display + ": its block is the upgrade's");
				string look; Check(ref ok, RupLooks(b, out look), RupRole + ": " + u.Display + ": " + look);
				string stat; bool better = UpgradeStat(u, u.Base.settings_buildable.GetBlockPrefabs()[0], b, out stat);
				Check(ref ok, better && stat != "no stat check", RupRole + ": " + u.Display + ": " + stat);
				Check(ref ok, UpgradeTable.IsLearned(u) && ExtraUpgrades.Craftable(u), RupRole + ": " + u.Display + ": still learned and craftable");
				if (u.Name == "DI_ReinforcedChest")
				{
					var storage = b.GetComponentInChildren<Storage_Small>(true);
					Inventory inv = storage != null ? HarmonyLib.Traverse.Create(storage).Field("inventoryReference").GetValue<Inventory>() : null;
					int planks = inv != null ? inv.GetItemCount("Plank") : -1;
					Check(ref ok, planks == RupPlanks, RupRole + ": " + u.Display + ": holds its " + RupPlanks + " planks (" + planks + ")");
				}
			}
			if (ok) Log("PASS: raft upgrades check " + RupRole); else Fail("raft upgrades check " + RupRole);
		}

		[ConsoleCommand(name: "CIUpgradeList", docs: "Dev, world: writes every extra upgrade to Mods\\DynamicIslands\\upgrades_list.md, from the game's own items: what it does, the items to research at the upgrade table before it can be learned, and its crafting cost")]
		public static void UpgradeListCommand(string[] args)
		{
			Func<Item_Base, string> name = i => i != null && i.settings_Inventory != null ? i.settings_Inventory.DisplayName : "?";
			var text = new System.Text.StringBuilder("| Item | Better than | What it does | Research first | Crafting cost |\n|---|---|---|---|---|\n");
			int n = 0, bad = 0;
			foreach (ExtraUpgrades.Upgrade u in ExtraUpgrades.Registered.OrderBy(u => u.Table ? 0 : 1).ThenBy(u => u.Index))
			{
				CostMultiple[] cost = u.Item.settings_recipe.NewCost ?? new CostMultiple[0];
				string costs = string.Join(", ", cost.Select(c => c.amount + " " + string.Join(" or ", c.items.Where(i => i != null).Select(name).Distinct().ToArray())).ToArray());
				string need = u.Table ? "nothing (known from the start)" : string.Join(", ", UpgradeTable.ResearchItems(u).Select(name).Distinct().ToArray());
				if (costs.Length == 0 || need.Length == 0 || (costs + need).Contains("?")) bad++;
				text.Append("| ").Append(u.Display).Append(" | ").Append(name(u.Base)).Append(" | ").Append(u.Description.Replace("|", "/")).Append(" | ").Append(need).Append(" | ").Append(costs).Append(" |\n");
				n++;
			}
			System.IO.File.WriteAllText(System.IO.Path.Combine(DynamicIslands.assetpath, "upgrades_list.md"), text.ToString());
			if (n > 0 && bad == 0) Log("PASS: upgrade list (" + n + " items)"); else Fail("upgrade list: " + bad + " of " + n + " without a cost or research");
		}

		[ConsoleCommand(name: "CIUpgradesThird", docs: "Dev, world (host): what the storm sail and the wide sprinkler of 12-25 do. Storm sails: none, one, two and three open -> the raft's drift speed 1, 1.25, 1.5 and 1.5 times Raft's, back to Raft's when they are closed or gone; Raft's own sail changes nothing. Wide sprinkler: a thirsty plot 3.4 m away is watered by it and not by Raft's sprinkler, one 6 m away by neither, each watering costs water and charge. Everything put back")]
		public static void UpgradesThirdCommand(string[] args) { StartTest(UpgradesThirdRoutine()); }

		static IEnumerator UpgradesThirdRoutine()
		{
			Network_Player player = RAPI.GetLocalPlayer();
			Raft raft = ComponentManager<Raft>.Value;
			if (player == null || raft == null || !Raft_Network.IsHost) { Fail("upgrades third: host, in a world"); yield break; }
			bool ok = true;
			var made = new List<Block>();
			Func<Item_Base, Vector3, Block> place = (i, p) => { Block b = player.BlockCreator.CreateBlockCheat(i, p, Vector3.zero, DPS.Default, 0); if (b != null) made.Add(b); return b; };
			try
			{
				yield return null; yield return null;
				float drift = raft.waterDriftSpeed, top = raft.maxSpeed;
				Check(ref ok, drift > 0f && ExtraUpgrades.StormSailsOpen == 0, "no storm sail open: drift " + drift + ", top speed " + top);
				// Raft's own sail first: no change
				Item_Base plain = ItemManager.GetItemByName("Placeable_Sail"), storm = ExtraUpgrades.Find("DI_StormSail").Item;
				Block own = place(plain, new Vector3(0f, 30f, 14f));
				yield return new WaitForSeconds(0.5f);
				Sail ownSail = own != null ? own.GetComponentInChildren<Sail>(true) : null;
				if (ownSail != null) ownSail.Open();
				yield return null; yield return null;
				Check(ref ok, ownSail != null && ownSail.open && Mathf.Abs(raft.waterDriftSpeed - drift) < 0.001f, "Raft's own sail open: drift " + raft.waterDriftSpeed);
				if (ownSail != null) ownSail.Close();
				var sails = new List<Sail>();
				for (int i = 0; i < 3; i++)
				{
					Block b = place(storm, new Vector3(8f * (i + 1), 30f, 14f));
					yield return new WaitForSeconds(0.5f);
					Sail s = b != null ? b.GetComponentInChildren<Sail>(true) : null;
					yield return null;
					Check(ref ok, s != null && Mathf.Abs(raft.waterDriftSpeed - drift * (1f + ExtraUpgrades.StormSailBoost * Mathf.Min(i, ExtraUpgrades.StormSailsMax))) < 0.001f, "storm sail " + (i + 1) + " placed and closed: drift " + raft.waterDriftSpeed);
					if (s == null) continue;
					sails.Add(s);
					s.Open();
					yield return null; yield return null;
					float want = drift * (1f + ExtraUpgrades.StormSailBoost * Mathf.Min(i + 1, ExtraUpgrades.StormSailsMax));
					Check(ref ok, Mathf.Abs(raft.waterDriftSpeed - want) < 0.001f && raft.maxSpeed >= want - 0.001f, (i + 1) + " storm sail(s) open: drift " + raft.waterDriftSpeed + " (wanted " + want + "), top speed " + raft.maxSpeed);
				}
				// (the raft itself: its speed goes up to the drift speed by itself, unless it is anchored)
				if (!raft.IsAnchored)
				{
					for (float t = 0f; t < 8f; t += 0.25f) yield return new WaitForSeconds(0.25f);
					float speed = HarmonyLib.Traverse.Create(raft).Field("speed").GetValue<float>();
					Check(ref ok, speed > drift * 1.2f, "the raft's own speed went up to " + speed.ToString("0.00"));
				}
				else Log("  (the raft is anchored: its own speed not looked at)");
				foreach (Sail s in sails) s.Close();
				yield return null; yield return null;
				Check(ref ok, Mathf.Abs(raft.waterDriftSpeed - drift) < 0.001f && Mathf.Abs(raft.maxSpeed - top) < 0.001f, "all closed: drift " + raft.waterDriftSpeed + ", top speed " + raft.maxSpeed);
				if (sails.Count > 0)
				{
					sails[0].Open();
					yield return null; yield return null;
					bool up = raft.waterDriftSpeed > drift * 1.2f;
					Block gone = sails[0].GetComponentInParent<Block>();
					made.Remove(gone);
					BlockCreator.RemoveBlockNetwork(gone, null, true);
					yield return new WaitForSeconds(0.5f);
					Check(ref ok, up && Mathf.Abs(raft.waterDriftSpeed - drift) < 0.001f, "an open one taken down: drift " + raft.waterDriftSpeed);
				}

				// the sprinklers: the same three plots, 1.6, 3.4 and 6 m away
				Item_Base plotItem = ItemManager.GetItemByName("Placeable_Cropplot_Small"), battery = ItemManager.GetItemByName("Battery");
				foreach (string name in new[] { "Placeable_Sprinkler", "DI_WideSprinkler" })
				{
					bool wide = name[0] == 'D';
					Vector3 at = new Vector3(0f, 34f, wide ? 40f : 26f);
					Block sb = place(ItemManager.GetItemByName(name), at);
					var plots = new List<Cropplot>();
					foreach (float d in new[] { 1.6f, 3.4f, 6f })
					{
						Block pb = place(plotItem, at + new Vector3(d, 0f, 0f));
						Cropplot c = pb != null ? pb.GetComponentInChildren<Cropplot>(true) : null;
						if (c != null) plots.Add(c);
					}
					yield return new WaitForSeconds(0.8f);
					Sprinkler sp = sb != null ? sb.GetComponentInChildren<Sprinkler>(true) : null;
					if (sp == null || plots.Count < 3) { Check(ref ok, false, name + ": placed with three plots (" + (sp != null) + ", " + plots.Count + ")"); continue; }
					Battery slot = sb.GetComponentInChildren<Battery>(true);
					Tank tank = HarmonyLib.Traverse.Create(sp).Field("waterTank").GetValue<Tank>();
					bool put = slot != null && slot.Insert(null, 50, battery.UniqueIndex);
					tank.SetTankAmount(tank.maxCapacity);
					// (a planted, thirsty slot: what Cropplot.SlotsNeedWater asks for)
					foreach (Cropplot c in plots) foreach (PlantationSlot ps in c.plantationSlots) { ps.busy = true; ps.hasWater = false; }
					float water = tank.CurrentTankAmount; int charge = slot != null ? slot.BatteryUses : 0;
					HarmonyLib.AccessTools.Method(typeof(Sprinkler), "WaterNearbyPlots").Invoke(sp, null);
					yield return null;
					string got = string.Join(", ", plots.Select(c => !c.SlotsNeedWater() ? "wet" : "dry").ToArray());
					int wet = plots.Count(c => !c.SlotsNeedWater());
					Check(ref ok, put && got == (wide ? "wet, wet, dry" : "wet, dry, dry"), name + ": plots 1.6, 3.4 and 6 m away: " + got);
					Check(ref ok, tank.CurrentTankAmount < water && slot != null && slot.BatteryUses < charge, name + ": " + wet + " watered for " + (water - tank.CurrentTankAmount) + " water and " + (charge - (slot != null ? slot.BatteryUses : 0)) + " charge");
					foreach (Cropplot c in plots) foreach (PlantationSlot ps in c.plantationSlots) { ps.busy = false; ps.hasWater = false; }
				}
			}
			finally
			{
				foreach (Block b in made) if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true);
			}
			if (ok) Log("PASS: upgrades third"); else Fail("upgrades third");
		}
	}
}
