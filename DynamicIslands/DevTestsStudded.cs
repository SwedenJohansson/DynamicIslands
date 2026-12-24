using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>Studded leather armour (12-04), played as a player does: researched and learned at the upgrade table, crafted
	/// (the full cost taken), worn (dark look), hit (damage cut by the armour, uses lost at half the leather rate), and kept
	/// through a save and reload (CIStudded after).</summary>
	public static partial class DevTests
	{
		static readonly string[] StuddedNames = { "DI_StuddedHelmet", "DI_StuddedArmor", "DI_StuddedGreaves" };
		/// <summary>Uses of each worn piece when "run" ended (name -> uses), checked by "after".</summary>
		static readonly Dictionary<string, int> studdedUses = new Dictionary<string, int>();
		static int studdedArmor;

		[ConsoleCommand(name: "CIStudded", docs: "Dev, world (host): studded leather armour as a player gets it. CIStudded run: (1) the 3 pieces researched (their cost items, the real Research path) and learned at a placed upgrade table; (2) crafted with Raft's crafting menu, exactly their cost taken; (3) worn: models tinted dark; (4) hits with the leather set and the studded set: armour 1.5x leather's, damage cut more; (5) uses lost per hit: half the leather's share. Leaves the studded set worn, option on. Then CISave, CILoadWorld, CIStudded after: (6) the 3 still worn, same uses, same armour")]
		public static void StuddedCommand(string[] args)
		{
			bool after = args != null && args.Length > 0 && args[0].Equals("after", StringComparison.OrdinalIgnoreCase);
			StartTest(after ? StuddedAfterRoutine() : StuddedRunRoutine());
		}

		static List<ExtraUpgrades.Upgrade> StuddedUps() { return StuddedNames.Select(n => ExtraUpgrades.Find(n)).ToList(); }

		static Slot_Equip StuddedSlotOf(Item_Base item)
		{
			return Slot_Equip.allEquipSlots.FirstOrDefault(s => s != null && s.itemInstance != null && s.itemInstance.baseItem == item);
		}

		static void StuddedUnequipAll(Network_Player player)
		{
			foreach (Slot_Equip s in Slot_Equip.allEquipSlots.ToList())
				if (s != null && s.itemInstance != null && s.itemInstance.baseItem != null && s.itemInstance.baseItem.settings_equipment != null) s.RemoveItem(s.itemInstance.Amount);
		}

		static int StuddedArmorValue(Network_Player player)
		{
			ArmorHandler h = player.GetComponentInChildren<ArmorHandler>(true);
			if (h == null) h = UnityEngine.Object.FindObjectOfType<ArmorHandler>();
			return h != null ? h.ArmorValue : -1;
		}

		/// <summary>One hit of dmg on a full-health player: the health lost.</summary>
		static IEnumerator StuddedHit(Network_Player player, float dmg, float[] lost)
		{
			player.Stats.stat_health.SetToMaxValue();
			yield return null;
			float h0 = player.Stats.stat_health.Value;
			player.Stats.Damage(dmg, player.transform.position, Vector3.up, EntityType.Enemy, false, null);
			yield return null; yield return null;
			lost[0] = h0 - player.Stats.stat_health.Value;
			player.Stats.stat_health.SetToMaxValue();
		}

		static IEnumerator StuddedRunRoutine()
		{
			Network_Player player; Inventory_ResearchTable inv; Item_Base table, raftTable;
			if (!UtReady("studded", out player, out inv, out table, out raftTable)) yield break;
			bool ok = true;
			List<ExtraUpgrades.Upgrade> ups = StuddedUps();
			if (ups.Any(u => u == null || u.Item == null || u.Base == null)) { Fail("studded: the 3 pieces not registered"); yield break; }
			var set = new HashSet<string>(WorldOptions.Current); set.Add(WorldOptions.Upgrades); WorldOptions.Set(set);
			yield return null;

			// (1) research and learn at a placed upgrade table
			Block made = player.BlockCreator.CreateBlockCheat(table, CustomIslandSpawner.RaftPosition.Value + new Vector3(0f, 30f, 0f), Vector3.zero, DPS.Default, 0);
			yield return new WaitForSeconds(0.5f);
			ResearchTable rt = UtTableOf(made);
			if (rt == null || rt.slot == null || !UtOpen(inv, rt)) { Fail("studded: an upgrade table placed and opened"); yield break; }
			yield return null;
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				foreach (Item_Base i in UpgradeTable.ResearchItems(u).ToList())
				{
					if (UpgradeTable.IsResearched(i)) continue;
					rt.slot.SetItem(new ItemInstance(i, 1, i.MaxUses));
					UpgradeTable.AskResearch(rt.slot);
					if (!rt.slot.IsEmpty) rt.slot.RemoveItem(rt.slot.itemInstance.Amount);
				}
				Check(ref ok, UpgradeTable.CanLearn(u) || UpgradeTable.IsLearned(u), u.Display + ": researched (" + string.Join(", ", UpgradeTable.ResearchItems(u).Select(i => i.UniqueName + (UpgradeTable.IsResearched(i) ? " ok" : " NO")).ToArray()) + ")");
			}
			UpgradeTableMenu.Show(true);
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				ResearchMenuItem entry = inv.GetMenuItems().FirstOrDefault(m => UpgradeTableMenu.UpgradeOf(m) == u);
				if (UpgradeTable.IsLearned(u)) continue;
				if (entry != null) entry.LearnButton(); else UpgradeTable.AskLearn(u);
			}
			yield return null; yield return null; yield return null;
			UpgradeTableMenu.Show(false);
			UtEsc();
			if (made != null) BlockCreator.RemoveBlockNetwork(made, null, true);
			foreach (ExtraUpgrades.Upgrade u in ups)
				Check(ref ok, UpgradeTable.IsLearned(u) && u.Item.settings_recipe.Learned, u.Display + ": learned at the upgrade table, craftable");

			// (2) craft each with Raft's crafting menu: exactly its cost taken
			StuddedUnequipAll(player);
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				CostMultiple[] cost = u.Item.settings_recipe.NewCost, baseCost = u.Base.settings_recipe.NewCost;
				foreach (CostMultiple c in cost) player.Inventory.AddItem(c.items[0].UniqueName, c.amount);
				yield return null;
				var before = cost.ToDictionary(c => c.items[0], c => player.Inventory.GetItemCount(c.items[0]));
				int had = player.Inventory.GetItemCount(u.Item);
				string problem;
				if (!GupCraftPress(u.Item, out problem)) Check(ref ok, false, u.Display + ": craft press: " + problem);
				yield return null; yield return null;
				int got = player.Inventory.GetItemCount(u.Item) - had;
				string taken = string.Join(", ", cost.Select(c => (before[c.items[0]] - player.Inventory.GetItemCount(c.items[0])) + "/" + c.amount + " " + c.items[0].UniqueName).ToArray());
				bool exact = cost.All(c => before[c.items[0]] - player.Inventory.GetItemCount(c.items[0]) == c.amount);
				bool twice = cost.Length == baseCost.Length && cost.Zip(baseCost, (a, b) => a.amount == 2 * b.amount && a.items.SequenceEqual(b.items)).All(x => x);
				Check(ref ok, got == 1 && exact && twice, u.Display + ": crafted " + got + ", taken " + taken + " (leather piece: " + ExtraUpgrades.CostText(baseCost) + ", 2x " + twice + ")");
				if (got > 0) player.Inventory.RemoveItem(u.Item.UniqueName, got);
			}

			// (4)(5) hits: leather set, then studded set
			const float dmg = 40f;
			float[] lost = new float[1];
			yield return StuddedHit(player, dmg, lost);
			float bare = lost[0];
			foreach (ExtraUpgrades.Upgrade u in ups) player.Inventory.AddItemAndEquip(u.Base.UniqueName);
			yield return new WaitForSeconds(0.5f);
			int leatherArmor = StuddedArmorValue(player);
			var lu0 = ups.ToDictionary(u => u, u => { Slot_Equip s = StuddedSlotOf(u.Base); return s != null ? s.itemInstance.NormalizedUses : -1f; });
			yield return StuddedHit(player, dmg, lost);
			float leatherLost = lost[0];
			var lu1 = ups.ToDictionary(u => u, u => { Slot_Equip s = StuddedSlotOf(u.Base); return s != null ? s.itemInstance.NormalizedUses : -1f; });
			StuddedUnequipAll(player);
			yield return new WaitForSeconds(0.3f);
			foreach (ExtraUpgrades.Upgrade u in ups) player.Inventory.AddItemAndEquip(u.Name);
			yield return new WaitForSeconds(0.5f);
			Check(ref ok, ups.All(u => StuddedSlotOf(u.Item) != null), "studded set worn: " + string.Join(", ", ups.Select(u => u.Display + (StuddedSlotOf(u.Item) != null ? " yes" : " NO")).ToArray()));
			int studArmor = StuddedArmorValue(player);
			var su0 = ups.ToDictionary(u => u, u => { Slot_Equip s = StuddedSlotOf(u.Item); return s != null ? s.itemInstance.NormalizedUses : -1f; });
			yield return StuddedHit(player, dmg, lost);
			float studLost = lost[0];
			var su1 = ups.ToDictionary(u => u, u => { Slot_Equip s = StuddedSlotOf(u.Item); return s != null ? s.itemInstance.NormalizedUses : -1f; });

			// (3) dark look while worn
			var pe = player.GetComponentInChildren<PlayerEquipment>(true);
			Equipment[] eq = pe != null ? HarmonyLib.Traverse.Create(pe).Field("equipment").GetValue<Equipment[]>() : null;
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				Equipment e = eq != null ? eq.FirstOrDefault(x => x != null && x.equipableItem == u.Item) : null;
				Renderer r = null;
				if (e != null)
					foreach (string f in new[] { "localModel", "remoteModel" })
					{
						Transform m = HarmonyLib.Traverse.Create(e).Field(f).GetValue<Transform>();
						if (m != null && r == null) r = m.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => StuddedTinted(x));
					}
				if (r == null && e != null)
					foreach (string f in new[] { "localModel", "remoteModel" })
					{
						Transform m = HarmonyLib.Traverse.Create(e).Field(f).GetValue<Transform>();
						Log("  (" + u.Display + " " + f + ": " + (m == null ? "none" : m.name + " active " + m.gameObject.activeInHierarchy + ", renderers " + string.Join("; ", m.GetComponentsInChildren<Renderer>(true).Select(x => x.name + " mat " + (x.sharedMaterial != null ? x.sharedMaterial.name + " shader " + x.sharedMaterial.shader.name + " _Color " + x.sharedMaterial.HasProperty("_Color") + (x.sharedMaterial.HasProperty("_Color") ? " base " + x.sharedMaterial.GetColor("_Color").ToString("F2") : "") + " mats " + x.sharedMaterials.Length + " block " + StuddedBlock(x) : "none")).ToArray())) + ")");
					}
				Color c = r != null ? StuddedColor(r) : Color.white;
				float v = Mathf.Max(c.r, c.g, c.b);
				Check(ref ok, r != null && v < 0.5f, u.Display + ": worn model tinted dark (" + (r != null ? r.name + " colour " + c.ToString("F2") : "no tinted model") + ", brightness " + v.ToString("F2") + ")");
			}

			// armour and damage
			int want = 0;
			int wantLeather = 0;
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				Equipment e = eq != null ? eq.FirstOrDefault(x => x != null && x.equipableItem == u.Base) : null;
				Equipment s = eq != null ? eq.FirstOrDefault(x => x != null && x.equipableItem == u.Item) : null;
				int vb = e is Equipment_ArmorPiece ? ((Equipment_ArmorPiece)e).armorValue : -1, va = s is Equipment_ArmorPiece ? ((Equipment_ArmorPiece)s).armorValue : -1;
				int w = Mathf.Max(vb, Mathf.Min(Mathf.RoundToInt(vb * ExtraUpgrades.ArmorFactor), ExtraUpgrades.ArmorPieceMax));
				want += w; wantLeather += vb;
				Check(ref ok, vb > 0 && va == w, u.Display + ": armour " + va + " vs leather " + vb + " (1.5x = " + w + ")");
			}
			Check(ref ok, leatherArmor == wantLeather && studArmor == want, "armour total: leather set " + leatherArmor + ", studded set " + studArmor + " (want " + wantLeather + " / " + want + ")");
			Check(ref ok, bare > 0f && leatherLost < bare && studLost < leatherLost, "a hit of " + dmg + ": health lost bare " + bare.ToString("F2") + ", leather " + leatherLost.ToString("F2") + " (cut " + (100f * (1f - leatherLost / bare)).ToString("F1") + "%), studded " + studLost.ToString("F2") + " (cut " + (100f * (1f - studLost / bare)).ToString("F1") + "%)");

			// (5) uses: share lost per hit half the leather's
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				float dl = lu0[u] - lu1[u], ds = su0[u] - su1[u];
				Slot_Equip ss = StuddedSlotOf(u.Item);
				Check(ref ok, dl > 0f && ds > 0f && Mathf.Abs(ds - dl / 2f) < 0.0001f && u.Item.MaxUses == 2 * u.Base.MaxUses,
					u.Display + ": uses " + (ss != null ? ss.itemInstance.Uses : -1) + "/" + u.Item.MaxUses + " (leather " + u.Base.MaxUses + "), share lost per hit " + ds.ToString("F4") + " vs leather " + dl.ToString("F4"));
			}
			studdedUses.Clear();
			foreach (ExtraUpgrades.Upgrade u in ups) { Slot_Equip s = StuddedSlotOf(u.Item); studdedUses[u.Name] = s != null ? s.itemInstance.Uses : -1; }
			studdedArmor = studArmor;
			Log("studded uses at the end: " + string.Join(", ", studdedUses.Select(kv => kv.Key + "=" + kv.Value).ToArray()) + ", armour " + studArmor);
			if (ok) Log("PASS: studded run"); else Fail("studded run");
		}

		static string StuddedBlock(Renderer r)
		{
			var block = new MaterialPropertyBlock();
			r.GetPropertyBlock(block);
			return block.isEmpty ? "empty" : block.GetColor("_Color").ToString("F2");
		}

		/// <summary>The tint colour on a renderer: ObjectProps.TintRenderer sets a block per material when there are several.</summary>
		static Color StuddedColor(Renderer r)
		{
			Material[] mats = r.sharedMaterials;
			for (int i = 0; i < mats.Length; i++)
			{
				if (mats[i] == null || !mats[i].HasProperty("_Color")) continue;
				var block = new MaterialPropertyBlock();
				if (mats.Length == 1) r.GetPropertyBlock(block); else r.GetPropertyBlock(block, i);
				if (block.isEmpty) continue;
				Color c = block.GetColor("_Color"), b = mats[i].GetColor("_Color");
				if (Mathf.Abs(c.r - b.r) + Mathf.Abs(c.g - b.g) + Mathf.Abs(c.b - b.b) > 0.01f) return c;
			}
			return Color.white;
		}

		static bool StuddedTinted(Renderer r)
		{
			if (r is ParticleSystemRenderer) return false;
			Color c = StuddedColor(r);
			return c != Color.white;
		}

		static IEnumerator StuddedAfterRoutine()
		{
			Network_Player player = RAPI.GetLocalPlayer();
			if (player == null || !Raft_Network.IsHost) { Fail("studded after: host, in a world"); yield break; }
			yield return new WaitForSeconds(2f);
			bool ok = true;
			List<ExtraUpgrades.Upgrade> ups = StuddedUps();
			Check(ref ok, WorldOptions.On(WorldOptions.Upgrades), "option Extra upgrades still on");
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				Slot_Equip s = StuddedSlotOf(u.Item);
				int was; studdedUses.TryGetValue(u.Name, out was);
				Check(ref ok, s != null && s.itemInstance.Uses == was && UpgradeTable.IsLearned(u), u.Display + ": after reload worn " + (s != null) + ", uses " + (s != null ? s.itemInstance.Uses : -1) + " (was " + was + "), learned " + UpgradeTable.IsLearned(u));
			}
			int armor = StuddedArmorValue(player);
			Check(ref ok, armor == studdedArmor && armor > 0, "after reload armour " + armor + " (was " + studdedArmor + ")");
			if (ok) Log("PASS: studded after"); else Fail("studded after");
		}
	}
}
