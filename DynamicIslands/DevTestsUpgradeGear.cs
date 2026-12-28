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
	/// <summary>The 10-30 gear upgrades and the simpler tools of 12-25 (29448-29459): researched on the upgrade table with items, learned, crafted, their
	/// better stat on the player's own copy, and their darker look (held models and worn ones while worn).</summary>
	public static partial class DevTests
	{
		const int GearFirst = 29448, GearLast = 29459;

		[ConsoleCommand(name: "CIUpgradesGear", docs: "Dev, world (host): the 10-30 gear upgrades and the simpler tools of 12-25 (indexes 29448-29459): each one not learnable with nothing researched; its cost items researched at a placed upgrade research table (slot + Research) -> learnable -> learned with its Learn button -> craftable; crafted through Raft's crafting menu with exactly its cost (one made, the cost taken); the player's own hand model or equipment has the better stat (armour, beep time, reach, reload and shot cooldown and force, bite wait, hook pull, damage); twice the uses; the darker look: a Dark tint (DarkShade of the vivid one) with bright glints, the hand model tinted with glints, a worn one's model tinted with glints only while worn. Pools, option, table and crafted items put back. CIUpgradesGear [name]")]
		public static void UpgradesGearCommand(string[] args) { StartTest(UpgradesGearRoutine(args != null && args.Length > 0 ? args[0] : null)); }

		static IEnumerator UpgradesGearRoutine(string only)
		{
			yield return UpgradeSculpts.ReadAll();
			Network_Player player; Inventory_ResearchTable inv; Item_Base table, raftTable;
			if (!UtReady("upgrades gear", out player, out inv, out table, out raftTable)) yield break;
			bool ok = true;
			List<ExtraUpgrades.Upgrade> ups = ExtraUpgrades.All.Where(u => u.Index >= GearFirst && u.Index <= GearLast
				&& (only == null || u.Name.IndexOf(only, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
			Check(ref ok, ups.Count > 0 && ups.All(u => u.Item != null), ups.Count + " gear upgrades registered (" + string.Join(", ", ups.Where(u => u.Item == null).Select(u => u.Name + " NOT").ToArray()) + ")");
			ups = ups.Where(u => u.Item != null).ToList();
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			string stateBefore = UpgradeTable.State();
			Block made = null;
			var crafted = new List<Item_Base>();
			try
			{
				var set = new HashSet<string>(optionsBefore); set.Add(WorldOptions.Upgrades); WorldOptions.Set(set);
				UpgradeTable.SetState("|");
				yield return null; yield return null;
				made = player.BlockCreator.CreateBlockCheat(table, new Vector3(0f, 30f, 0f), Vector3.zero, DPS.Default, 0);
				yield return new WaitForSeconds(0.5f);
				ResearchTable rt = UtTableOf(made);
				if (rt == null || rt.slot == null || !UtOpen(inv, rt)) { Check(ref ok, false, "an upgrade table placed and opened"); yield break; }
				yield return null;
				HashSet<Item_Base> researchable = UpgradeTable.Researchable();
				foreach (ExtraUpgrades.Upgrade u in ups)
				{
					// research: the cost items on the table (what the ones before had researched cleared, their learning kept)
					UpgradeTable.SetState("|" + UpgradeTable.State().Split('|')[1]);
					List<Item_Base> items = UpgradeTable.ResearchItems(u).ToList();
					Check(ref ok, items.Count > 0 && items.All(i => researchable.Contains(i)) && !UpgradeTable.CanLearn(u) && !ExtraUpgrades.Craftable(u),
						u.Display + ": research cost " + string.Join(", ", items.Select(i => i.UniqueName).ToArray()) + " (cost " + ExtraUpgrades.CostText(u.Item.settings_recipe.NewCost) + "), not learnable or craftable yet");
					foreach (Item_Base i in items)
					{
						if (UpgradeTable.IsResearched(i)) continue;
						rt.slot.SetItem(new ItemInstance(i, 1, i.MaxUses));
						bool did = UpgradeTable.AskResearch(rt.slot);
						if (!rt.slot.IsEmpty) rt.slot.RemoveItem(rt.slot.itemInstance.Amount);
						Check(ref ok, did && UpgradeTable.IsResearched(i), u.Display + ": " + i.UniqueName + " researched on the table");
					}
					Check(ref ok, UpgradeTable.CanLearn(u), u.Display + ": learnable once its items are researched");
					UpgradeTableMenu.Show(true);
					ResearchMenuItem entry = inv.GetMenuItems().FirstOrDefault(m => UpgradeTableMenu.UpgradeOf(m) == u);
					if (entry != null) entry.LearnButton(); else UpgradeTable.AskLearn(u);
					yield return null; yield return null; yield return null;
					Check(ref ok, entry != null && UpgradeTable.IsLearned(u) && ExtraUpgrades.Craftable(u) && u.Item.settings_recipe.Learned,
						u.Display + ": learned with its Learn button" + (entry == null ? " (NO MENU ENTRY)" : "") + ", craftable");
				}
				UpgradeTableMenu.Show(false);
				UtEsc();
				yield return null;
				foreach (ExtraUpgrades.Upgrade u in ups)
				{
					// crafted for real
					var r = new GupResult();
					yield return GupCraft(player, u.Item, r);
					Check(ref ok, r.Ok, u.Display + ": crafted through the crafting menu");
					crafted.Add(u.Item);
					// its better stat and uses
					string what; bool good = GearStat(u, player, out what);
					int wantUses = u.Base.MaxUses * u.UsesFactor;
					Check(ref ok, good && u.Item.MaxUses == wantUses && (u.UsesFactor == 1 || u.Item.MaxUses > u.Base.MaxUses), u.Display + ": " + what + ", uses " + u.Item.MaxUses + " vs " + u.Base.MaxUses);
					// the darker look
					Check(ref ok, GearLook(u, player, out what), u.Display + ": " + what);
				}
			}
			finally
			{
				foreach (Item_Base i in crafted) { try { player.Inventory.RemoveItem(i.UniqueName, 1); } catch { } }
				UpgradeTable.SetState(stateBefore);
				WorldOptions.Set(optionsBefore);
				UpgradeTableMenu.Show(false);
				if (made != null) BlockCreator.RemoveBlockNetwork(made, null, true);
			}
			if (ok) Log("PASS: upgrades gear"); else Fail("upgrades gear");
		}

		static bool GearHand(ExtraUpgrades.Upgrade u, Network_Player player, out GameObject a, out GameObject b)
		{
			a = b = null;
			var c = player.GetComponentInChildren<UseItemController>(true);
			var dict = c != null ? HarmonyLib.Traverse.Create(c).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>() : null;
			ItemConnection ca, cb;
			if (dict == null || !dict.TryGetValue(u.Name, out ca) || !dict.TryGetValue(u.BaseName, out cb) || ca == null || cb == null || ca.obj == null || cb.obj == null || ca.obj == cb.obj) return false;
			a = ca.obj; b = cb.obj;
			return true;
		}

		static bool GearWorn(ExtraUpgrades.Upgrade u, Network_Player player, out Equipment a, out Equipment b)
		{
			var pe = player.GetComponentInChildren<PlayerEquipment>(true);
			Equipment[] eq = pe != null ? HarmonyLib.Traverse.Create(pe).Field("equipment").GetValue<Equipment[]>() : null;
			a = eq != null ? eq.FirstOrDefault(e => e != null && e.equipableItem == u.Item) : null;
			b = eq != null ? eq.FirstOrDefault(e => e != null && e.equipableItem == u.Base) : null;
			return a != null && b != null && a != b;
		}

		static float GearField(Component c, string f) { return c == null ? -1f : Convert.ToSingle(HarmonyLib.Traverse.Create(c).Field(f).GetValue()); }

		/// <summary>The gear upgrade's better stat on the local player's own hand model or equipment.</summary>
		static bool GearStat(ExtraUpgrades.Upgrade u, Network_Player player, out string stat)
		{
			if (u.Worn != null)
			{
				Equipment ea, eb;
				if (!GearWorn(u, player, out ea, out eb)) { stat = "no equipment of its own"; return false; }
				var pa = ea as Equipment_ArmorPiece; var pb = eb as Equipment_ArmorPiece;
				if (pa == null || pb == null) { stat = "not armour pieces"; return false; }
				int want = Mathf.Max(pb.armorValue, Mathf.Min(Mathf.RoundToInt(pb.armorValue * ExtraUpgrades.ArmorFactor), ExtraUpgrades.ArmorPieceMax));
				stat = "armour " + pa.armorValue + " vs " + pb.armorValue + " (durability " + pa.hasDurability + ")";
				return pb.armorValue > 0 && pa.armorValue == want && pa.armorValue > pb.armorValue;
			}
			GameObject a, b;
			if (!GearHand(u, player, out a, out b)) { stat = "no hand model of its own"; return false; }
			Func<string, Func<GameObject, Component>, float, bool> cmp = null;
			string s = null;
			cmp = (f, get, factor) =>
			{
				float va = GearField(get(a), f), vb = GearField(get(b), f);
				s = f + " " + va + " vs " + vb;
				return vb > 0f && Mathf.Abs(va - vb * factor) < 0.001f;
			};
			bool good;
			switch (u.Name)
			{
				case "DI_DeepDetector": good = cmp("searchCooldown", o => o.GetComponentInChildren<MetalDetector>(true), ExtraUpgrades.DetectorBeepFactor); break;
				case "DI_LongShovel": good = cmp("useRange", o => o.GetComponentInChildren<Shovel>(true), ExtraUpgrades.ReachFactor); break;
				case "DI_LongSweepNet": good = cmp("useRange", o => o.GetComponentInChildren<SweepNet>(true), ExtraUpgrades.ReachFactor); break;
				case "DI_SharpShears": good = cmp("toolUseRange", o => o.GetComponentInChildren<ResourceCollector>(true), ExtraUpgrades.ReachFactor); break;
				case "DI_RapidNetLauncher":
						{
							good = cmp("reloadDuration", o => o.GetComponentInChildren<ThrowableComponent_NetGun>(true), ExtraUpgrades.NetReloadFactor);
							string reload = s;
							good = cmp("originShotCooldown", o => o.GetComponentInChildren<ThrowableComponent_NetGun>(true), ExtraUpgrades.NetReloadFactor) && good;
							ThrowableComponent ta = a.GetComponentInChildren<ThrowableComponent_NetGun>(true), tb = b.GetComponentInChildren<ThrowableComponent_NetGun>(true);
							Vector3 fa = ta != null ? HarmonyLib.Traverse.Create(ta).Field("throwForce").GetValue<Vector3>() : Vector3.zero, fb = tb != null ? HarmonyLib.Traverse.Create(tb).Field("throwForce").GetValue<Vector3>() : Vector3.zero;
							s = reload + ", " + s + ", throw force " + fa + " vs " + fb;
							good = good && fb.sqrMagnitude > 0f && (fa - fb * ExtraUpgrades.BowFactor).sqrMagnitude < 0.0001f;
							break;
						}
				case "DI_SharpAxe":
				case "DI_FlintAxe": good = cmp("chopBlockTime", o => o.GetComponentInChildren<Axe>(true), ExtraUpgrades.AxeTimeFactor); break;
				case "DI_WeightedHook":
				case "DI_QuickHook": good = cmp("pullSpeed", o => o.GetComponentInChildren<Hook>(true), ExtraUpgrades.HookPullFactor)
					&& cmp("gatherTime", o => o.GetComponentInChildren<Hook>(true), ExtraUpgrades.HookGatherFactor); break;
				case "DI_HardenedSpear":
					{
						float va = GearField(a.GetComponentInChildren<MeleeWeapon>(true), "damage"), vb = GearField(b.GetComponentInChildren<MeleeWeapon>(true), "damage");
						s = "damage " + va + " vs " + vb;
						good = vb > 0f && Mathf.Abs(va - Mathf.RoundToInt(vb * ExtraUpgrades.WeaponDamageFactor)) < 0.001f;
						break;
					}
				case "DI_SturdyRod":
					{
						FishingRod ra = a.GetComponentInChildren<FishingRod>(true), rb = b.GetComponentInChildren<FishingRod>(true);
						Interval_Float wa = ra != null && ra.bobber != null ? HarmonyLib.Traverse.Create(ra.bobber).Field("waitTime").GetValue<Interval_Float>() : null;
						Interval_Float wb = rb != null && rb.bobber != null ? HarmonyLib.Traverse.Create(rb.bobber).Field("waitTime").GetValue<Interval_Float>() : null;
						if (wa == null || wb == null || wa == wb) { s = "no bobber of its own"; good = false; break; }
						s = "bite wait " + wa.minValue + "-" + wa.maxValue + " vs " + wb.minValue + "-" + wb.maxValue;
						good = wb.maxValue > 0f && Mathf.Abs(wa.maxValue - wb.maxValue * ExtraUpgrades.RodBiteFactor) < 0.001f;
						break;
					}
				default: s = "no stat check for " + u.Name; good = false; break;
			}
			stat = s;
			return good;
		}

		/// <summary>Whether a renderer carries a tint (a colour or a texture in its property block).</summary>
		static bool GearTinted(Renderer r)
		{
			if (r == null) return false;
			var block = new MaterialPropertyBlock();
			r.GetPropertyBlock(block);
			return !block.isEmpty;
		}

		static int GearTintedCount(GameObject root)
		{
			return root == null ? 0 : root.GetComponentsInChildren<Renderer>(true).Count(r => (r is MeshRenderer || r is SkinnedMeshRenderer) && GearTinted(r));
		}

		static bool GearGlints(GameObject root) { return root != null && root.transform.Find(ExtraUpgrades.ShineName) != null; }

		/// <summary>The darker look: a Dark tint, bright glints, on the hand model or (while worn) the shared worn model.</summary>
		static bool GearLook(ExtraUpgrades.Upgrade u, Network_Player player, out string look)
		{
			bool dark = u.Dark && Mathf.Abs(u.Tint.maxColorComponent - ExtraUpgrades.DarkShade) < 0.01f && u.ShineColor.maxColorComponent > 0.99f;
			string tints = "tint " + ColorUtility.ToHtmlStringRGB(u.Tint) + " (glints " + ColorUtility.ToHtmlStringRGB(u.ShineColor) + ")";
			bool icon = u.Item.settings_Inventory.Sprite != null && u.Item.settings_Inventory.Sprite != u.Base.settings_Inventory.Sprite;
			if (u.Worn != null)
			{
				Equipment a, b;
				if (!GearWorn(u, player, out a, out b)) { look = tints + ", no equipment"; return false; }
				// (an equipment never worn yet finds its models in Initialize)
				if (HarmonyLib.Traverse.Create(a).Field("localModel").GetValue<Transform>() == null && HarmonyLib.Traverse.Create(a).Field("remoteModel").GetValue<Transform>() == null)
				{
					System.Reflection.MethodInfo init = HarmonyLib.AccessTools.Method(a.GetType(), "Initialize");
					if (init != null) try { init.Invoke(a, new object[] { player }); } catch { }
				}
				Transform m = HarmonyLib.Traverse.Create(a).Field("localModel").GetValue<Transform>();
				Transform m3 = HarmonyLib.Traverse.Create(a).Field("remoteModel").GetValue<Transform>();
				GameObject model = m3 != null ? m3.gameObject : m != null ? m.gameObject : null;
				if (model == null) { look = tints + ", no worn model"; return false; }
				ExtraUpgrades.WornChanged(a, true);
				int on = GearTintedCount(model), whole = UmoShown(model).Count; bool glOn = GearGlints(model);
				ExtraUpgrades.WornChanged(a, false);
				int off = GearTintedCount(model); bool glOff = GearGlints(model);
				if (UmoOwn(u)) { look = "a whole model of its own while worn on " + whole + " objects, " + UmoShown(model).Count + " after; own icon " + icon; return icon && whole > 0 && UmoShown(model).Count == 0; }
				look = tints + ", worn model: tinted renderers " + on + " / glints " + glOn + " while worn, " + off + " / " + glOff + " after";
				return dark && icon && on > 0 && glOn && off == 0;
			}
			GameObject ha, hb;
			if (!GearHand(u, player, out ha, out hb)) { look = tints + ", no hand model"; return false; }
			if (UmoOwn(u)) { look = "a whole model of its own in the hand on " + UmoShown(ha).Count + " objects, Raft's own " + UmoShown(hb).Count + "; own icon " + icon; return icon && UmoShown(ha).Count > 0 && UmoShown(hb).Count == 0; }
			int ta = GearTintedCount(ha), tb = GearTintedCount(hb);
			bool ga = GearGlints(ha), gb = GearGlints(hb);
			int pa = UpPartCount(ha), pb = UpPartCount(hb);
			look = tints + ", hand model: tinted renderers " + ta + " (base " + tb + "), glints " + ga + " (base " + gb + "), own 3D parts " + pa + " (base " + pb + "), own icon " + icon;
			return dark && icon && ta > 0 && tb == 0 && ga && !gb && pa > 0 && pb == 0;
		}
	}
}
