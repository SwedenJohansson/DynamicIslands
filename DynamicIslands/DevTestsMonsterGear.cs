using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>Tests of the monster gear (MonsterGear): found, researched, made, worn, used up, cooked, saved. Uses Raft's own table, menu, slots and grills.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIGear", docs: "Dev, world 'CI ...' (host): monster gear, one part or more: items (all 40 registered, pictures, costs, meats), learn (hidden until its blueprint is studied at a real research table, then learned from its materials), make (each made through Raft's crafting menu with exactly its cost; the gel battery comes out as Raft's), wear (each put on: its models hang on the body, strength, uses, wearing out to nothing), breath (oxygen lost in 8 s under water with and without the serpent suit), grill (every cooking stand takes the six meats, cooks them and gives them back cooked), barrel (what barrels bring in a world without the monsters). No part: all")]
		public static void GearCommand(string[] args) { StartTest(GearRoutine(args ?? new string[0])); }

		static IEnumerator GearRoutine(string[] args)
		{
			if (!CvInTestWorld("monster gear") || !Raft_Network.IsHost) { Fail("monster gear: host, in a test world"); yield break; }
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(); Func<string, bool> asked = p => args.Length == 0 || args.Contains(p);
			if (asked("items")) GearItems();
			if (asked("learn")) yield return GearLearn(me);
			if (asked("make")) GearMake(me);
			if (asked("wear")) yield return GearWear(me);
			if (asked("breath")) yield return GearBreath(me);
			if (asked("grill")) yield return GearGrill(me);
			if (asked("barrel")) GearBarrel();
			if (monsterWrong.Count == 0) Log("PASS: monster gear " + string.Join(" ", args)); else Fail("monster gear: " + string.Join("; ", monsterWrong.ToArray()));
		}

		static Inventory_ResearchTable GearTable { get { return ComponentManager<Inventory_ResearchTable>.Value; } }
		static ResearchMenuItem GearEntry(Item_Base item) { return Traverse.Create(GearTable).Field("menuItems").GetValue<List<ResearchMenuItem>>().FirstOrDefault(m => m != null && m.GetItem() == item); }
		static IEnumerable<Upgrade> GearMade { get { return MonsterGear.Materials.SelectMany(m => m.Makes).Select(MonsterGear.Find); } }

		static void GearItems()
		{
			MonsterCheck(MonsterGear.Items.Count == MonsterGear.Count && MonsterGear.Items.Select(u => u.Index).Distinct().Count() == MonsterGear.Count, MonsterGear.Items.Count + " items, each its own index");
			foreach (Upgrade u in MonsterGear.Items)
			{
				Item_Base i = u.Item; if (i == null) { MonsterCheck(false, u.Name + " not made"); continue; }
				Sprite s = i.settings_Inventory.Sprite; CostMultiple[] cost = i.settings_recipe.NewCost ?? new CostMultiple[0]; bool made = GearMade.Contains(u), plan = u.Name.StartsWith("Blueprint_", StringComparison.Ordinal);
				MonsterCheck(ItemManager.GetItemByIndex(u.Index) == i && ItemManager.GetItemByName(u.Name) == i && i.settings_Inventory.DisplayName == u.Display && s != null && (u.Icon == null || s.name.Length == 0 || s.texture.width == 256),
					u.Name + " " + u.Index + " '" + i.settings_Inventory.DisplayName + "', stack " + i.settings_Inventory.StackSize + ", uses " + i.MaxUses + ", picture " + (s != null ? s.texture.width + " px" : "none")
					+ (cost.Length > 0 ? ", costs " + string.Join(" + ", cost.Select(c => c.amount + " " + string.Join("/", c.items.Select(x => x != null ? x.UniqueName : "?").ToArray())).ToArray()) : ""));
				MonsterCheck(made == cost.Length > 0 && cost.All(c => c.amount > 0 && c.items.Length > 0 && c.items.All(x => x != null)), u.Name + (made ? " has a recipe" : " can't be crafted"));
				MonsterCheck(i.settings_recipe.IsBlueprint == plan, u.Name + (plan ? " is a blueprint" : " is no blueprint"));
			}
			foreach (Upgrade raw in MonsterGear.Items.Where(u => u.Name.StartsWith("DI_Raw", StringComparison.Ordinal) && u.Item != null))
			{
				Cost c = raw.Item.settings_cookable.CookingResult; Item_Base done = c != null ? c.item : null, plain = raw.Base.settings_cookable.CookingResult.item;
				MonsterCheck(done != null && done.UniqueName == raw.Name.Replace("DI_Raw", "DI_Cooked") && done != plain, raw.Name + " cooks into " + (done != null ? done.UniqueName + ": food " + done.settings_consumeable.HungerYield + " + " + done.settings_consumeable.BonusHungerYield + " (Raft's " + plain.UniqueName + " " + plain.settings_consumeable.HungerYield + " + " + plain.settings_consumeable.BonusHungerYield + ")" : "nothing") + " in " + raw.Item.settings_cookable.CookingTime + " s");
			}
		}

		static IEnumerator GearLearn(Network_Player me)
		{
			Item_Base box = ItemManager.GetItemByName("Placeable_ResearchTable"); Block made = null;
			try { made = me.BlockCreator.CreateBlockCheat(box, new Vector3(0f, 30f, 0f), Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (table: " + e.Message + ")"); }
			ResearchTable table = UtTableOf(made); if (table == null || GearTable == null) { MonsterCheck(false, "no research table"); yield break; }
			yield return null; UtOpen(GearTable, table); yield return null; var craft = Resources.FindObjectsOfTypeAll<CraftingMenu>().FirstOrDefault(m => m.gameObject.scene.IsValid());
			foreach (MonsterGear.Stuff m in MonsterGear.Materials)
			{
				List<Item_Base> makes = m.Makes.Select(n => MonsterGear.Find(n).Item).ToList(); Item_Base bp = ItemManager.GetItemByName(m.Blueprint);
				MonsterCheck(makes.All(i => GearEntry(i) != null), m.Blueprint + ": the research table knows " + makes.Count); if (makes.Any(i => GearEntry(i) == null)) continue;
				MonsterCheck(makes.All(i => !GearEntry(i).gameObject.activeSelf && !i.settings_recipe.Learned), m.Blueprint + ": hidden and not learned before it is found");
				foreach (Item_Base thing in makes.SelectMany(i => i.settings_recipe.NewCost).Select(c => c.items[0]).Distinct().ToList()) GearStudy(table, thing);
				MonsterCheck(makes.All(i => !GearEntry(i).gameObject.activeSelf), m.Blueprint + ": still hidden when its materials are studied");
				bool took = GearStudy(table, bp); yield return null;
				MonsterCheck(took && makes.All(i => GearEntry(i).gameObject.activeSelf), m.Blueprint + ": studied at the table, " + makes.Count(i => GearEntry(i).gameObject.activeSelf) + " of " + makes.Count + " shown");
				foreach (Item_Base i in makes)
				{
					MonsterCheck(!i.settings_recipe.Learned, i.UniqueName + ": not learned by the blueprint alone"); GearEntry(i).LearnButton(); yield return null;
					MonsterCheck(i.settings_recipe.Learned, i.UniqueName + ": learned");
				}
				MonsterCheck(MonsterGear.BlueprintOn(MonsterKinds.All.First(k => k.Name == m.From[0])) == null, m.Blueprint + ": no monster has it any more");
			}
			UtEsc(); yield return null; if (made != null) try { BlockCreator.RemoveBlock(made, null, false); } catch (Exception e) { Log("  (table away: " + e.Message + ")"); }
		}

		/// <summary>One of an item in the table's slot, and Raft's own Research button.</summary>
		static bool GearStudy(ResearchTable table, Item_Base item)
		{
			if (GearTable.HasBeenResearched(item)) return true;
			table.slot.SetItem(new ItemInstance(item, 1, item.MaxUses)); GearTable.ResearchButton(); bool gone = table.slot.IsEmpty; if (!gone) table.slot.Reset();
			return gone && GearTable.HasBeenResearched(item);
		}

		static void GearMake(Network_Player me)
		{
			foreach (Upgrade u in GearMade)
			{
				if (!u.Item.settings_recipe.Learned) u.Item.settings_recipe.Learned = true;
				string gives = u.Name == "DI_GelBattery" ? "Battery" : u.Name, why; CostMultiple[] cost = u.Item.settings_recipe.NewCost;
				foreach (CostMultiple c in cost) { foreach (Item_Base x in c.items) me.Inventory.RemoveItem(x.UniqueName, me.Inventory.GetItemCount(x)); me.Inventory.AddItem(c.items[0].UniqueName, c.amount); }
				int had = me.Inventory.GetItemCount(gives); bool did = GupCraftPress(u.Item, out why); int left = cost.Sum(c => c.items.Sum(x => me.Inventory.GetItemCount(x)));
				MonsterCheck(did && me.Inventory.GetItemCount(gives) == had + 1 && left == 0 && (gives == u.Name || me.Inventory.GetItemCount(u.Name) == 0), u.Name + ": made a " + gives + " (" + had + " -> " + me.Inventory.GetItemCount(gives) + "), cost left over " + left + (why != null ? ", " + why : ""));
				me.Inventory.RemoveItem(gives, 1);
			}
		}

		static Slot_Equip GearSlot(Network_Player me, string item)
		{
			return (Traverse.Create(me.Inventory).Field("equipSlots").GetValue() as IEnumerable ?? new object[0]).OfType<Slot_Equip>().FirstOrDefault(s => !s.IsEmpty && s.itemInstance.UniqueName == item);
		}
		static List<GearPart> GearShown(Network_Player me) { return GearOnBody(me).Where(p => p.Shown).ToList(); } // (seen ones: the hand models of the sword and the meats are there too, switched off)
		static void GearNaked(Network_Player me) { foreach (Upgrade u in MonsterGear.Items.Where(x => x.Worn != null)) GrWear(me, u.Name, false); }

		static IEnumerator GearWear(Network_Player me)
		{
			GearNaked(me); yield return null; List<GearPart> before = GearOnBody(me); MonsterCheck(before.Count == 0, "nothing worn: " + before.Count + " parts on the body " + string.Join(", ", before.Select(p => p.Model + " on " + p.transform.parent.name).ToArray()));
			foreach (Upgrade u in MonsterGear.Items.Where(x => x.Worn != null))
			{
				bool on = GrWear(me, u.Name, true); int parts = 0; for (float t = 0f; t < 6f; t += 0.1f) { parts = GearShown(me).Count; if (parts > 0 && parts == GearOnBody(me).Count) break; yield return new WaitForSeconds(0.1f); }
				string mounts = MonsterGearParts.MountsOf(u.Name) ?? ""; int want = mounts.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length;
				Equipment e = me.GetComponentsInChildren<Equipment>(true).FirstOrDefault(x => x.equipableItem == u.Item); var armor = e as Equipment_ArmorPiece; Slot_Equip slot = GearSlot(me, u.Name);
				MonsterCheck(on && MonsterGear.Wears(u.Name) && parts >= want && parts <= 2 * want, u.Name + ": worn, " + parts + " models on the body (" + want + " places)" + (armor != null ? ", armour " + armor.armorValue + (u.Base != null ? " (" + u.BaseName + " " + GearArmor(me, u.BaseName) + ")" : "") : "") + ", uses " + (slot != null ? slot.itemInstance.Uses + "/" + u.Item.MaxUses : "-"));
				if (u.Uses > 0 && slot != null)
				{
					slot.itemInstance.Uses = 3; MonsterGear.WearOut(u.Name); int left = slot.IsEmpty ? 0 : slot.itemInstance.Uses; MonsterGear.WearOut(u.Name); MonsterGear.WearOut(u.Name); yield return null;
					MonsterCheck(left == 2 && slot.IsEmpty && !MonsterGear.Wears(u.Name) && GearShown(me).Count == 0, u.Name + ": a use fewer (" + left + "), gone after the last (slot " + (slot.IsEmpty ? "empty" : "holds " + slot.itemInstance.UniqueName) + ", worn " + MonsterGear.Wears(u.Name) + ", " + GearShown(me).Count + " models left)");
				}
				GrWear(me, u.Name, false); yield return null; yield return null; int after = GearOnBody(me).Count; MonsterCheck(after == 0 && !MonsterGear.Wears(u.Name), u.Name + ": taken off, " + after + " models left");
			}
			// (a monster's hit of 20: what it costs with nothing on, in Raft's leather, in shell)
			var hurt = new List<float>(); string[][] sets = { new string[0], new[] { "Equipment_LeatherHelmet", "Equipment_LeatherChest", "Equipment_LeatherLegs" }, new[] { "DI_ShellHelmet", "DI_ShellArmor", "DI_ShellGreaves" } };
			// (GrWear takes a piece off twice, once itself and once through its slot: the armour is counted from nothing here, and on and off only by the slot, as a player does it)
			StuddedUnequipAll(me); ArmorHandler guard = me.Stats.armorHandler; Traverse.Create(guard).Field("totallArmorValue").SetValue(0); var worth = new List<int>(); int rest = 0;
			foreach (string[] set in sets)
			{
				foreach (string n in set) GrWear(me, n, true); worth.Add(guard.ArmorValue); KeepAlive(me); yield return null; float h0 = me.Stats.stat_health.Value + me.Stats.stat_BonusHealth.Value;
				ComponentManager<Network_Host>.Value.DamageEntity(me.Stats, null, 20f, me.FeetPosition + Vector3.up, Vector3.forward, EntityType.Enemy); yield return null; hurt.Add(h0 - me.Stats.stat_health.Value - me.Stats.stat_BonusHealth.Value); StuddedUnequipAll(me); rest += guard.ArmorValue; yield return new WaitForSeconds(0.6f);
			}
			KeepAlive(me); MonsterCheck(hurt[0] > hurt[1] && hurt[1] > hurt[2] && hurt[2] > 4f, "a hit of 20 costs " + hurt[0].ToString("F1") + " with nothing on, " + hurt[1].ToString("F1") + " in leather, " + hurt[2].ToString("F1") + " in shell armour (armour " + string.Join(", ", worth.Select(w => w.ToString()).ToArray()) + "; after taking off " + rest + ")"); MonsterCheck(rest == 0, "no armour left when it is off: " + rest);
			// (the lamp: dimmer than Raft's on, Raft's as before off)
			Func<string, string> light = n => { GrWear(me, n, true); Light l = Traverse.Create(me.GetComponentsInChildren<Equipment_HeadLight>(true).First(x => x.equipableItem.UniqueName == n)).Field("lightSourceLight").GetValue<Light>(); string s = l != null ? l.range.ToString("F1") + "/" + l.intensity.ToString("F2") : "none"; GrWear(me, n, false); return s; };
			string raft = light("HeadLight"), eel = light("DI_EelLamp"), again = light("HeadLight"); MonsterCheck(raft == again && eel != raft, "light range/brightness: Raft's head light " + raft + ", eel lamp " + eel + ", Raft's again " + again);
		}
		static int GearArmor(Network_Player me, string item) { var a = me.GetComponentsInChildren<Equipment_ArmorPiece>(true).FirstOrDefault(x => x.equipableItem != null && x.equipableItem.UniqueName == item); return a != null ? a.armorValue : -1; }

		static IEnumerator GearBreath(Network_Player me)
		{
			Vector3 back = me.transform.position, deep = CustomIslandSpawner.RaftPosition.Value + new Vector3(60f, -8f, 60f); var lost = new float[2];
			for (int k = 0; k < 2; k++)
			{
				GearNaked(me); if (k == 1) GrWear(me, "DI_SerpentSuit", true); KeepAlive(me); PlayerMove.To(me, deep, ControllerType.Water); // (measured once the breath really goes down: it can take a while after the move)
				float full = me.Stats.stat_oxygen.Value, till = Time.time + 12f; while (Time.time < till && me.Stats.stat_oxygen.Value > full - 4f) { me.transform.position = new Vector3(me.transform.position.x, deep.y, me.transform.position.z); full = Mathf.Max(full, me.Stats.stat_oxygen.Value); yield return null; }
				float was = me.Stats.stat_oxygen.Value, from = Time.time; while (Time.time - from < 8f) { me.transform.position = new Vector3(me.transform.position.x, deep.y, me.transform.position.z); yield return null; }
				lost[k] = (was - me.Stats.stat_oxygen.Value) / (Time.time - from);
			}
			GearNaked(me); KeepAlive(me); OnRaftCommand(); yield return new WaitForSeconds(1f);
			float longer = lost[1] > 0f ? lost[0] / lost[1] : 0f; MonsterCheck(Mathf.Abs(longer - MonsterGear.BreathFactor) < 0.02f, "breath lasts x" + longer.ToString("F3") + " in the serpent suit (" + lost[0].ToString("F3") + " a second without, " + lost[1].ToString("F3") + " with)");
		}

		static IEnumerator GearGrill(Network_Player me)
		{
			var stands = ItemManager.GetAllItems().Where(i => i != null && i.settings_buildable != null && i.settings_buildable.GetBlockPrefabs() != null && i.settings_buildable.GetBlockPrefabs().Any(b => b is Block_CookingStand && b.GetComponentInChildren<CookingSlot>(true) != null)).ToList();
			Log("  cooking stands: " + string.Join(", ", stands.Select(s => s.UniqueName).ToArray())); int meats = 0, x = 0;
			foreach (Item_Base s in stands)
			{
				Block_CookingStand b = null; try { b = me.BlockCreator.CreateBlockCheat(s, new Vector3(5f * x++, 30f, 0f), Vector3.zero, DPS.Default, -1) as Block_CookingStand; } catch (Exception e) { Log("  (" + s.UniqueName + ": " + e.Message + ")"); }
				if (b == null) { Log("  (" + s.UniqueName + " not placed)"); continue; } yield return null; yield return null;
				foreach (Upgrade raw in MonsterGear.Items.Where(u => u.Name.StartsWith("DI_Raw", StringComparison.Ordinal)))
				{
					CookingSlot one = b.cookingSlots.FirstOrDefault(c => c != null && !c.IsBusy); bool plain = one != null && one.CanCookItem(raw.Base); if (one == null) continue;
					if (!plain) { MonsterCheck(!one.CanCookItem(raw.Item), s.UniqueName + " takes neither " + raw.BaseName + " nor " + raw.Name); continue; }
					CookingSlot[] slots = b.GetCookingSlotsForItem(raw.Item); if (slots == null || slots.Length == 0) { MonsterCheck(false, s.UniqueName + " takes " + raw.BaseName + " but not " + raw.Name); continue; }
					GrHold(me, raw.Name); yield return new WaitForSeconds(0.3f); int had = me.Inventory.GetItemCount(raw.Name); b.InsertItem(raw.Item, slots, me); yield return null; yield return null;
					int rawSeen = b.GetComponentsInChildren<GearPart>(false).Count(p => p.Shown && p.Model == raw.Model); bool taken = me.Inventory.GetItemCount(raw.Name) == had - 1;
					slots[0].ForceSetTimer(raw.Item.settings_cookable.CookingTime * 3f + 60f); for (int f = 0; f < 5 && !slots[0].IsComplete; f++) { slots[0].UpdateSlot(); yield return null; }
					yield return null; int doneSeen = b.GetComponentsInChildren<GearPart>(false).Count(p => p.Shown && p.Model == raw.Model + "Cooked"); string cooked = raw.Name.Replace("DI_Raw", "DI_Cooked"); int c0 = me.Inventory.GetItemCount(cooked); bool ready = slots[0].IsComplete; b.CollectItem(slots[0], me); yield return null;
					MonsterCheck(taken && rawSeen > 0 && ready && doneSeen > 0 && me.Inventory.GetItemCount(cooked) == c0 + 1 && b.GetComponentsInChildren<GearPart>(false).Length == 0, s.UniqueName + " + " + raw.Name + ": taken from the hand " + taken + ", raw one seen " + rawSeen + ", done " + ready + ", cooked one seen " + doneSeen + ", got " + (me.Inventory.GetItemCount(cooked) - c0) + " " + cooked); meats++;
				}
				try { BlockCreator.RemoveBlock(b, null, false); } catch (Exception e) { Log("  (stand away: " + e.Message + ")"); }
			}
			MonsterCheck(meats >= 6, meats + " meats cooked on " + x + " stands");
		}

		static void GearBarrel()
		{
			List<string> gifts = Enumerable.Range(1, 5000).Select(i => MonsterGear.BarrelGift((uint)i)).Where(g => g != null).ToList(), none = MonsterGear.NotHere;
			Log("  this world is without: " + (none.Count == 0 ? "(nothing known yet, or no islands)" : string.Join(", ", none.ToArray())) + "; " + gifts.Count + " of 5000 barrels carry something: " + string.Join(", ", gifts.GroupBy(g => g).OrderByDescending(g => g.Count()).Take(12).Select(g => g.Count() + "x " + g.Key).ToArray()));
			MonsterCheck(none.Count == 0 ? gifts.Count == 0 : gifts.Count > 60 && gifts.Count < 150, "about one barrel in " + MonsterGear.BarrelOneIn + " (" + gifts.Count + " of 5000)");
			MonsterCheck(gifts.All(g => ItemManager.GetItemByName(g.Split('*')[0]) != null), "all of them things Raft knows");
		}

		[ConsoleCommand(name: "CIGearLoot", docs: "Dev, world 'CI ...' (host), island 'Monster Meadow': kills one of every kind that has a material (or the kinds named), looks at what is on it (material, meat, blueprint) and takes it; the next of the same material has no blueprint any more")]
		public static void GearLootCommand(string[] args) { StartTest(GearLootRoutine(args ?? new string[0])); }

		static IEnumerator GearLootRoutine(string[] args)
		{
			if (!CvInTestWorld("gear loot")) yield break;
			monsterWrong.Clear(); bool there = false; yield return EnsureAlive(); yield return MonsterMeadow(MonsterIsland, x => there = x); if (!there) yield break;
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; var have = new HashSet<string>(MonsterGear.Materials.Where(m => BlueprintSteps.Has(m.Blueprint)).Select(m => m.Blueprint));
			foreach (MonsterKind k in MonsterKinds.All.Where(k => MonsterGear.MaterialFrom(k) != null && (args.Length == 0 || args.Contains(k.Name))))
			{
				MonsterBody b = null; for (float w = 0f; w < 10f && (b = MonsterAt(k.Name)) == null; w += 0.5f) yield return new WaitForSeconds(0.5f); if (b == null) { MonsterCheck(false, k.Name + ": not on the island"); continue; }
				MonsterGear.Stuff m = MonsterGear.MaterialFrom(k); MonsterStand(me, b, MonsterNear(b, 7f, 0f)); yield return new WaitForSeconds(0.5f); KeepAlive(me);
				host.DamageEntity(b.Ai.networkEntity, b.transform, 5000f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(3f); PickupChanneling take = b != null ? b.Ai.pickupItemChanneling : null;
				if (take == null || take.YieldHandler == null) { MonsterCheck(false, k.Name + ": no loot"); continue; }
				List<Cost> on = take.YieldHandler.Yield.Where(c => c != null && c.item != null).ToList(); bool first = have.Add(m.Blueprint), print = on.Any(c => c.item.UniqueName == m.Blueprint);
				MonsterCheck(on.Any(c => c.item.UniqueName == m.Item && c.amount >= (b.IsBoss ? m.BossLeast : m.Least) && c.amount <= (b.IsBoss ? m.BossMost : m.Most)) && print == first && MonsterLootRight(b, take), k.Name + (b.IsBoss ? " (a boss)" : "") + ": " + string.Join(", ", on.Select(c => c.amount + " " + c.item.UniqueName).ToArray()) + (first ? " (first of its material)" : " (blueprint already had)"));
				int m0 = me.Inventory.GetItemCount(m.Item), p0 = me.Inventory.GetItemCount(m.Blueprint), all = on.Count; foreach (Cost c in on) if (me.Inventory.allSlots.Count(s => s != null && s.IsEmpty) < 4) me.Inventory.RemoveItem(c.item.UniqueName, 1);
				// (as Raft does when the channelling is done)
				foreach (Slot s in me.Inventory.allSlots.Where(s => s != null && !s.IsEmpty && !s.itemInstance.UniqueName.StartsWith("DI_", StringComparison.Ordinal) && !s.itemInstance.UniqueName.StartsWith("Blueprint_DI_", StringComparison.Ordinal)).Take(6).ToList()) s.Reset();
				int grabs = 0; while (take != null && take.YieldHandler != null && !take.YieldHandler.IsYieldEmpty() && grabs++ < 12) take.YieldHandler.CollectYield(me); yield return null; // (one kind a grab, as Raft's animals)
				MonsterCheck(me.Inventory.GetItemCount(m.Item) > m0 && (!first || me.Inventory.GetItemCount(m.Blueprint) == p0 + 1), k.Name + ": taken in " + grabs + " grabs, " + m.Item + " " + m0 + " -> " + me.Inventory.GetItemCount(m.Item) + ", " + m.Blueprint + " " + p0 + " -> " + me.Inventory.GetItemCount(m.Blueprint));
			}
			foreach (MonsterKind k in MonsterKinds.All.Where(k => args.Length == 0 && MonsterGear.MaterialFrom(k) != null))
			{
				MonsterGear.Stuff m = MonsterGear.MaterialFrom(k); int heads = 0, bossHeads = 0, least = 99, most = 0; string head = MonsterGear.HeadOf(k);
				for (uint i = 1; i <= 1000; i++) { List<KeyValuePair<string, int>> a = MonsterGear.LootOf(k, i, false), z = MonsterGear.LootOf(k, i, true); if (head != null) { heads += a.Count(x => x.Key == head); bossHeads += z.Count(x => x.Key == head); } int n = z.First(x => x.Key == m.Item).Value; least = Mathf.Min(least, n); most = Mathf.Max(most, n); }
				MonsterCheck(least == m.BossLeast && most == m.BossMost && (head == null || heads > 140 && heads < 260 && bossHeads == 1000), k.Name + " as a boss: " + least + "-" + most + " " + m.Item + (head != null ? "; its head from " + heads / 10f + "% of normal ones, " + bossHeads / 10f + "% of bosses" : ""));
			}
			if (monsterWrong.Count == 0) Log("PASS: gear loot"); else Fail("gear loot: " + string.Join("; ", monsterWrong.ToArray()));
		}

		[ConsoleCommand(name: "CIGearStory", docs: "Dev, world 'CI ...' (host): CIGearStory <island file> [island file...] (names with _ for spaces): brings each island of a storyline, beats every one of the mod's monsters on it once and takes what is on it; says for each what it gave, and at the end which gear the crew could make from all of it (all of it = PASS). 'more': goes on counting from the last run")]
		public static void GearStoryCommand(string[] args) { StartTest(GearStoryRoutine(args ?? new string[0])); }

		static readonly Dictionary<string, int> gearGot = new Dictionary<string, int>();
		static IEnumerator GearStoryRoutine(string[] args)
		{
			if (!CvInTestWorld("gear story")) yield break;
			monsterWrong.Clear(); if (!args.Contains("more")) gearGot.Clear(); Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value;
			foreach (string island in args.Where(a => a != "more" && a != "end").Select(a => a.Replace('_', ' ')))
			{
				bool there = false; yield return EnsureAlive(); yield return MonsterMeadow(island, x => there = x); if (!there) { MonsterCheck(false, island + ": didn't come"); continue; }
				List<CreatureSpawnPoint> spots = monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).Where(p => p.Kind != null && p.Kind.Monster != null).ToList(); Log("  " + island + ": " + spots.Count + " spots of the mod's monsters");
				foreach (CreatureSpawnPoint p in spots)
				{
					MonsterKind k = p.Kind.Monster; PlayerMove.To(me, p.transform.position + Vector3.up * (k.Water ? 1f : 4f) + p.transform.forward * 9f, k.Water ? ControllerType.Water : ControllerType.Ground); MonsterBody b = null;
					for (float w = 0f; w < 14f && b == null; w += 0.5f) { KeepAlive(me); yield return new WaitForSeconds(0.5f); b = MonsterBody.All.FirstOrDefault(x => x != null && !x.Dead && x.Kind == k && CreatureSpawner.SpotOf(x.Ai) == p); }
					if (b == null) { MonsterCheck(false, island + ": " + k.Name + " didn't come"); continue; }
					yield return new WaitForSeconds(1.5f); bool boss = b.IsBoss; string print = MonsterGear.BlueprintOn(k); host.DamageEntity(b.Ai.networkEntity, b.transform, 50000f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(3f);
					PickupChanneling take = b != null ? b.Ai.pickupItemChanneling : null; if (take == null || take.YieldHandler == null || take.YieldHandler.Yield.Count == 0) { MonsterCheck(false, island + ": nothing on the " + k.Name); continue; }
					List<Cost> on = take.YieldHandler.Yield.Where(c => c != null && c.item != null).ToList(); MonsterGear.Stuff m = MonsterGear.MaterialFrom(k); string head = MonsterGear.HeadOf(k);
					MonsterCheck(MonsterLootRight(b, take) && (m == null || on.Any(c => c.item.UniqueName == m.Item && c.amount >= (boss ? m.BossLeast : m.Least))) && (print == null || on.Any(c => c.item.UniqueName == print)) && (!boss || head == null || on.Any(c => c.item.UniqueName == head)), island + ": " + k.Name + (boss ? " (boss)" : "") + " gave " + string.Join(", ", on.Select(c => c.amount + " " + c.item.UniqueName).ToArray()));
					foreach (Cost c in on.Where(c => MonsterGear.Is(c.item))) { int n; gearGot.TryGetValue(c.item.UniqueName, out n); gearGot[c.item.UniqueName] = n + c.amount; }
					foreach (Slot s in me.Inventory.allSlots.Where(s => s != null && !s.IsEmpty && !MonsterGear.Is(s.itemInstance.baseItem)).ToList()) s.Reset(); for (int g = 0; g < 12 && take != null && take.YieldHandler != null && !take.YieldHandler.IsYieldEmpty(); g++) take.YieldHandler.CollectYield(me); yield return null;
				}
			}
			if (args.Contains("end"))
			{
				foreach (MonsterGear.Stuff m in MonsterGear.Materials)
				{
					int have, plan; gearGot.TryGetValue(m.Item, out have); gearGot.TryGetValue(m.Blueprint, out plan); int need = m.Makes.Select(n => MonsterGear.Find(n).Item).Sum(i => i.settings_recipe.NewCost.Where(c => c.items.Any(x => x.UniqueName == m.Item)).Sum(c => c.amount));
					MonsterCheck(plan > 0 && have >= need, string.Join(", ", m.Makes) + ": blueprint " + plan + ", " + have + " " + m.Item + " (needs " + need + ")");
				}
				string[] heads = MonsterKinds.All.Select(MonsterGear.HeadOf).Where(h => h != null).ToArray(); MonsterCheck(heads.All(gearGot.ContainsKey), "heads: " + string.Join(", ", heads.Where(gearGot.ContainsKey).ToArray()) + (heads.All(gearGot.ContainsKey) ? "" : "; none of " + string.Join(", ", heads.Where(h => !gearGot.ContainsKey(h)).ToArray())));
			}
			if (monsterWrong.Count == 0) Log("PASS: gear story"); else Fail("gear story: " + string.Join("; ", monsterWrong.ToArray()));
		}

		[ConsoleCommand(name: "CIGearThorns", docs: "Dev, world 'CI ...' (host), island 'Monster Meadow': a lion's (or the kind named) real hit on the player with the whole shell armour on costs it about 5 health, with a piece missing nothing; the armour takes some of the hit and loses a use")]
		public static void GearThornsCommand(string[] args) { StartTest(GearThornsRoutine(args != null && args.Length > 0 ? args[0] : "Lion")); }

		static IEnumerator GearThornsRoutine(string name)
		{
			if (!CvInTestWorld("gear thorns")) yield break;
			monsterWrong.Clear(); bool there = false; yield return EnsureAlive(); yield return MonsterMeadow(MonsterIsland, x => there = x); if (!there) yield break;
			Network_Player me = RAPI.GetLocalPlayer(); string[] set = { "DI_ShellHelmet", "DI_ShellArmor", "DI_ShellGreaves" }; MonsterBody b = null; for (float w = 0f; w < 10f && (b = MonsterAt(name)) == null; w += 0.5f) yield return new WaitForSeconds(0.5f); if (b == null) { Fail("gear thorns: no " + name); yield break; }
			var took = new float[3];
			for (int k = 0; k < 3; k++)
			{
				GearNaked(me); foreach (string s in set.Skip(k == 0 ? 3 : k == 1 ? 1 : 0)) GrWear(me, s, true);
				yield return new WaitForSeconds(0.3f); Slot_Equip chest = GearSlot(me, set[1]); int uses = chest != null ? chest.itemInstance.Uses : 0; Stat_Health h = b.Ai.networkEntity.stat_health; h.Value = h.Max; bool hit = false; float dealt = 0f, was = h.Value;
				for (int go = 0; go < 4 && !hit; go++) yield return MonsterTrial(me, b, b.Kind.Attacks[0], false, false, (x, d) => { hit = x; dealt = d; });
				yield return new WaitForSeconds(0.5f); took[k] = was - h.Value; int now = chest != null && !chest.IsEmpty ? chest.itemInstance.Uses : 0;
				MonsterCheck(hit && (k == 2 ? took[k] > 1f && took[k] < 12f : took[k] < 0.1f), (k == 0 ? "no armour" : k == 1 ? "chest and greaves" : "the whole set") + ": hit for " + dealt.ToString("F1") + ", the " + b.Kind.Label + " lost " + took[k].ToString("F1") + (k > 0 ? ", chest uses " + uses + " -> " + now : ""));
				if (k > 0) MonsterCheck(now < uses, "the armour wears out by being hit");
			}
			GearNaked(me); yield return EnsureAlive(); MonsterAway(me);
			if (monsterWrong.Count == 0) Log("PASS: gear thorns"); else Fail("gear thorns: " + string.Join("; ", monsterWrong.ToArray()));
		}

		[ConsoleCommand(name: "CIGearCharacter", docs: "Dev, main menu, only in a test copy of Raft: the player is Raft's character <0-5> in the next world that loads (its clothes meshes differ, see MonsterGearParts.Skeleton); not saved by this command")]
		public static void GearCharacterCommand(string[] args)
		{
			int n; Settings s = ComponentManager<Settings>.Value; if (s == null || args == null || args.Length < 1 || !int.TryParse(args[0], out n) || n < 0 || n >= CharacterManager.SO_Characters.Count) { Log("FAIL: gear character: 0 to " + (CharacterManager.SO_Characters.Count - 1)); return; }
			int was = s.Current.character.ModelIndex; s.Current.character.ModelIndex = n; Log("PASS: gear character " + was + " -> " + n + " (" + CharacterManager.SO_Characters[n].name + ")");
		}

		[ConsoleCommand(name: "CIGearPics", docs: "Dev, world 'CI ...' (host): pictures of the player (third person) wearing each piece from the front, the side and behind, and holding the sword and the meats: play_gear_<name>_<side>.jpg. Names: only those")]
		public static void GearPicsCommand(string[] args) { StartTest(GearPicsRoutine(args ?? new string[0])); }

		/// <summary>What is hung on the player's body: not what is held (a meat or the sword still in the hand).</summary>
		static List<GearPart> GearOnBody(Network_Player me) { return me.GetComponentsInChildren<GearPart>(false).Where(p => !p.Model.StartsWith("Food", StringComparison.Ordinal) && p.Model != "GearBillSword").ToList(); }

		static IEnumerator GearPicsRoutine(string[] args)
		{
			if (!CvInTestWorld("gear pictures")) yield break;
			yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(); ThirdPerson third = me.GetComponentInChildren<ThirdPerson>(true) ?? UnityEngine.Object.FindObjectOfType<ThirdPerson>(); if (third == null) { Fail("gear pictures: no third person view"); yield break; }
			AzureSkyHour(11f); GearNaked(me); third.SetThirdPersonModel(true, true); yield return new WaitForSeconds(0.5f); int n = 0, bad = 0; var sets = MonsterGear.Items.Where(u => u.Worn != null || u.Held != null).Select(u => new[] { u.Name }).ToList(); sets.Insert(0, new[] { "DI_ShellHelmet", "DI_ShellArmor", "DI_ShellGreaves" });
			// (Raft's own, to compare the size)
			sets.AddRange(new[] { "Raw_Shark", "Raw_Drumstick", "Raw_Salmon", "Raw_GenericMeat" }.Select(x => new[] { x }));
			// ("ores": the rare ores' things, alone)
			if (args.Contains("ores")) { sets = RareOres.Items.Where(u => u.Worn != null || u.Held != null || u.Sculpted || (u.Model != null && u.Model.StartsWith("Item", StringComparison.Ordinal))).Select(u => new[] { u.Name }).ToList(); args = args.Where(a => a != "ores").ToArray(); }
			if (args.Contains("hats")) { sets = Cosmetics.Hats.Select(u => new[] { u.Name }).ToList(); args = new string[0]; }
			foreach (string[] set in sets.Where(s => args.Length == 0 || (s.Length > 1 ? args.Contains("ShellSet") : args.Any(a => s[0] == "DI_" + a || s[0] == a))))
			{
				Upgrade u = MonsterGear.Find(set[0]) ?? RareOres.Find(set[0]) ?? Cosmetics.Hats.FirstOrDefault(x => x.Name == set[0]); bool worn = u != null && (u.Worn != null || u.Wearing != null); KeepAlive(me); OnRaftCommand(); yield return null;
				if (worn) { me.PlayerItemManager.SelectUsable(null); foreach (string s in set) GrWear(me, s, true); } else GrHold(me, set[0]);
				bool whole = worn && u.Name.StartsWith("DI_Head", StringComparison.Ordinal); float asked = Time.realtimeSinceStartup;
				if (whole && !MonsterGearParts.Here(u) && me.currentModel.CurrentHairStyle == HairStyle.Bald) { bad++; Log("  WRONG " + u.Name + ": no hair, and no head yet"); }
				while (Time.realtimeSinceStartup - asked < 20f && me.GetComponentsInChildren<GearPart>(false).Any(p => !p.Shown) || Time.realtimeSinceStartup - asked < 20f && !UpgradeSculpts.Here(u)) yield return null;
				if (Time.realtimeSinceStartup - asked > 0.1f) Log("  (" + set[0] + ": its models were there after " + (Time.realtimeSinceStartup - asked).ToString("0.0") + " s)");
				yield return new WaitForSeconds(worn ? 0.8f : 1.4f); foreach (Renderer r in me.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 0; yield return null;
				string tag = set.Length > 1 ? "ShellSet" : u != null ? u.Name.Replace("DI_", "") : "Raft_" + set[0]; Vector3 fwd = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized, feet = me.FeetPosition; bool head = Cosmetics.Hats.Any(x => x.Name == set[0]) || tag.StartsWith("Head", StringComparison.Ordinal) || tag.EndsWith("Helmet", StringComparison.Ordinal) || tag == "EelLamp" || tag == "MoonHeadLight" || tag == "PearlAirTank" || tag == "ClearGoggles", low = tag == "PearlFlippers" || tag.EndsWith("Boots", StringComparison.Ordinal) || tag.EndsWith("Greaves", StringComparison.Ordinal);
				Vector3 look = feet + Vector3.up * (head ? 1.65f : low ? 0.45f : tag == "PearlNecklace" ? 1.4f : worn ? 1.0f : 1.25f); float far = head || tag == "PearlNecklace" ? 1.3f : low ? 1.4f : worn ? 2.5f : 1.7f;
				foreach (KeyValuePair<string, float> side in new Dictionary<string, float> { { "front", 25f }, { "side", 85f }, { "back", 165f } })
				{
					if (!worn && side.Key == "back") continue;
					Vector3 on = me.transform.position; pictureRides = me.transform; yield return PlayPicture("gear_" + tag + "_" + side.Key, look - feet + me.FeetPosition - on + Quaternion.AngleAxis(side.Value, Vector3.up) * fwd * far + Vector3.up * 0.25f * far, look - feet + me.FeetPosition - on, 0f); pictureRides = null; n++;
				}
				if (!worn) { third.SetThirdPersonModel(false, true); yield return new WaitForSeconds(0.4f); yield return new WaitForEndOfFrame(); GearEyes("gear_" + tag + "_eyes"); n++; third.SetThirdPersonModel(true, true); }
				HairStyle hair = me.currentModel.CurrentHairStyle; if (worn) foreach (string s in set) GrWear(me, s, false);
				yield return null;
				if (whole) { HairStyle back = me.currentModel.CurrentHairStyle; bool ok = hair == HairStyle.Bald && back != HairStyle.Bald; if (!ok) bad++; Log((ok ? "  ok: " : "  WRONG ") + u.Name + ": hair " + hair + " under it, " + back + " after taking it off"); }
			}
			third.SetThirdPersonModel(false, true); Log((bad == 0 ? "PASS" : "FAIL") + ": gear pictures (" + n + ")" + (bad == 0 ? "" : ", " + bad + " wrong"));
		}

		/// <summary>What the player sees: the world, and the hands with what they hold, which have a camera of their own.</summary>
		static void GearEyes(string file)
		{
			Camera cam = Camera.main; if (cam == null) return; Camera hand = Camera.allCameras.FirstOrDefault(c => c != null && c != cam && c.name == "HandCamera" && c.transform.IsChildOf(cam.transform)); RenderTexture to = RenderTexture.GetTemporary(1280, 720, 24), was = RenderTexture.active; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
			try
			{
				foreach (Camera c in new[] { cam, hand }) { if (c == null) continue; RenderTexture old = c.targetTexture; try { c.targetTexture = to; c.aspect = 1280f / 720f; c.Render(); } finally { c.targetTexture = old; c.ResetAspect(); } }
				RenderTexture.active = to; t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(RecipeFolder, "play_" + file + ".jpg"), t.EncodeToJPG(88)); Log("PICTURE " + file + (hand == null ? " (no hand camera)" : ""));
			}
			finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(to); UnityEngine.Object.Destroy(t); }
		}

		[ConsoleCommand(name: "CIGearBoards", docs: "Dev: Raft's trophy boards: what each shows for which item, where and how large (in the board's own space), and its own box")]
		public static void GearBoardsCommand()
		{
			foreach (string size in new[] { "Small", "Medium", "Large" })
			{
				Item_Base item = ItemManager.GetItemByName("Placeable_TrophyBoard_" + size); Block prefab = item != null && item.settings_buildable != null ? item.settings_buildable.GetBlockPrefab(0) : null;
				TrophyHolder h = prefab != null ? prefab.GetComponentInChildren<TrophyHolder>(true) : null; ItemObjectEnabler e = h != null ? Traverse.Create(h).Field("itemObjectEnabler").GetValue<ItemObjectEnabler>() : null;
				if (e == null) { Log("  " + size + ": no board (" + (item != null) + ", " + (prefab != null) + ", " + (h != null) + ")"); continue; }
				Transform root = prefab.transform; var list = Traverse.Create(e).Field("itemConnections").GetValue<ItemModelConnection[]>(); BoxCollider box = h.GetComponent<BoxCollider>();
				Log("  BOARD " + size + " item " + item.UniqueIndex + " holder '" + h.name + "' at " + root.InverseTransformPoint(h.transform.position).ToString("F3") + " turn " + (Quaternion.Inverse(root.rotation) * h.transform.rotation).eulerAngles.ToString("F0") + " scale " + h.transform.lossyScale.ToString("F2") + " touch " + (box != null ? box.center.ToString("F2") + " " + box.size.ToString("F2") : "-"));
				foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && !list.Any(c => c != null && c.model != null && f.transform.IsChildOf(c.model.transform)))) Log("    own '" + f.name + "' " + GearBoardBox(root, new[] { f }));
				foreach (ItemModelConnection c in list.Where(c => c != null)) Log("    " + (c.item != null ? c.item.UniqueName : "-") + " '" + (c.model != null ? c.model.name + "' turn " + (Quaternion.Inverse(root.rotation) * c.model.transform.rotation).eulerAngles.ToString("F0") + " " + GearBoardBox(root, c.model.GetComponentsInChildren<MeshFilter>(true)) : "-'"));
			}
			Log("PASS: gear boards");
		}
		static string GearBoardBox(Transform root, MeshFilter[] of)
		{
			bool any = false; var b = new Bounds();
			foreach (MeshFilter f in of) { if (f.sharedMesh == null) continue; Bounds m = f.sharedMesh.bounds; Matrix4x4 to = root.worldToLocalMatrix * f.transform.localToWorldMatrix; for (int i = 0; i < 8; i++) { Vector3 p = to.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); } }
			return any ? "from " + b.min.ToString("F2") + " to " + b.max.ToString("F2") : "nothing";
		}

		[ConsoleCommand(name: "CIGearMount", docs: "Dev, world: tries another place for a worn piece's models: CIGearMount <item> \"bone model x,y,z rx,ry,rz scale;...\" (as MonsterGearParts.Mounts); no places: the ones it has")]
		public static void GearMountCommand(string[] args)
		{
			if (args == null || args.Length == 0) { Fail("CIGearMount <item> <places>"); return; }
			if (args.Length > 1) MonsterGearParts.Tried[args[0]] = string.Join(" ", args.Skip(1).ToArray()).Trim('"');
			Network_Player me = RAPI.GetLocalPlayer(); if (me != null && MonsterGear.Wears(args[0])) { GrWear(me, args[0], false); GrWear(me, args[0], true); }
			Log("PASS: gear mount " + args[0] + " " + MonsterGearParts.MountsOf(args[0]));
		}

		[ConsoleCommand(name: "CIGearSave", docs: "Dev, world 'CI ...' (host): 'set' puts on worn-down boots, takes one of everything and learns the runner's boots by their blueprint; save and load the world, then 'check': all of it still there, the boots with the same uses and their models, the learned still learned, the hidden still hidden")]
		public static void GearSaveCommand(string[] args) { StartTest(GearSaveRoutine(args != null && args.Contains("check"))); }

		static bool gearLamp;
		static string GearBag(Network_Player me) { int n = 0; return string.Join(", ", me.Inventory.allSlots.Select(s => new { i = n++, s }).Where(x => x.s != null && !x.s.IsEmpty).Select(x => x.i + ":" + x.s.itemInstance.Amount + " " + x.s.itemInstance.UniqueName).ToArray()); }

		static IEnumerator GearSaveRoutine(bool check)
		{
			if (!CvInTestWorld("gear save")) yield break;
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(); string[] bag = { "DI_ShellPlate", "DI_StormGel", "Blueprint_DI_ShellArmor", "DI_BillSword", "DI_RawCrabLegs", "DI_CookedSerpentSteak", "DI_HeadLion", "DI_SerpentSuit" }; Item_Base boots = MonsterGear.Find("DI_RunnerBoots").Item, lamp = MonsterGear.Find("DI_EelLamp").Item;
			if (!check)
			{
				GearNaked(me); foreach (Slot s in me.Inventory.allSlots.Where(s => s != null && !s.IsEmpty).ToList()) s.Reset(); foreach (string i in bag) me.Inventory.AddItem(i, 1); Log("  put in: " + GearBag(me));
				Slot sword = me.Inventory.allSlots.First(s => !s.IsEmpty && s.itemInstance.UniqueName == "DI_BillSword"); sword.itemInstance.Uses = 7; GrWear(me, boots.UniqueName, true); GearSlot(me, boots.UniqueName).itemInstance.Uses = 432; yield return GearLearnOne(me, "Blueprint_DI_RunnerBoots");
				MonsterCheck(boots.settings_recipe.Learned && !lamp.settings_recipe.Learned, "runner's boots learned, eel lamp not"); gearLamp = GearEntry(lamp).gameObject.activeSelf; Log("  slots: " + GearBag(me)); foreach (string i in bag) MonsterCheck(me.Inventory.GetItemCount(i) == 1, i + ": " + me.Inventory.GetItemCount(i) + " in the inventory before saving"); SaveNow(); yield return new WaitForSeconds(3f);
			}
			else
			{
				Log("  slots: " + GearBag(me)); foreach (string i in bag) MonsterCheck(me.Inventory.GetItemCount(i) == 1, i + ": " + me.Inventory.GetItemCount(i) + " in the inventory");
				Slot sword = me.Inventory.allSlots.FirstOrDefault(s => !s.IsEmpty && s.itemInstance.UniqueName == "DI_BillSword"); MonsterCheck(sword != null && sword.itemInstance.Uses == 7, "the sword has " + (sword != null ? sword.itemInstance.Uses : 0) + " uses");
				Slot_Equip on = GearSlot(me, boots.UniqueName); MonsterCheck(on != null && on.itemInstance.Uses <= 432 && on.itemInstance.Uses > 400 && MonsterGear.Wears(boots.UniqueName) && MonsterGear.Factor(LevelRules.Run) > 1.05f, "the boots are on with " + (on != null ? on.itemInstance.Uses : 0) + " uses and make the player faster (x" + MonsterGear.Factor(LevelRules.Run) + ")");
				MonsterCheck(boots.settings_recipe.Learned && GearEntry(boots) != null && GearEntry(boots).gameObject.activeSelf, "runner's boots still learned"); MonsterCheck(!lamp.settings_recipe.Learned && GearEntry(lamp) != null && GearEntry(lamp).gameObject.activeSelf == gearLamp, "the eel lamp not learned, and " + (gearLamp ? "shown" : "hidden") + " as before");
			}
			if (monsterWrong.Count == 0) Log("PASS: gear save " + (check ? "check" : "set")); else Fail("gear save: " + string.Join("; ", monsterWrong.ToArray()));
		}

		static IEnumerator GearLearnOne(Network_Player me, string blueprint)
		{
			Block made = null; try { made = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName("Placeable_ResearchTable"), new Vector3(0f, 30f, 0f), Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (table: " + e.Message + ")"); }
			ResearchTable table = UtTableOf(made); if (table == null) yield break; yield return null; UtOpen(GearTable, table); yield return null; MonsterGear.Stuff m = MonsterGear.Materials.First(x => x.Blueprint == blueprint);
			GearStudy(table, ItemManager.GetItemByName(blueprint)); foreach (Item_Base i in m.Makes.Select(n => MonsterGear.Find(n).Item)) { foreach (CostMultiple c in i.settings_recipe.NewCost) GearStudy(table, c.items[0]); yield return null; GearEntry(i).LearnButton(); }
			yield return null; UtEsc(); try { BlockCreator.RemoveBlock(made, null, false); } catch (Exception e) { Log("  (table away: " + e.Message + ")"); }
		}

		[ConsoleCommand(name: "CIGearState", docs: "Dev, two players: 'GEAR' lines of what this machine has: recipes learned and shown, and for every player the gear seen on them and their models")]
		public static void GearStateCommand()
		{
			Log("GEAR host " + Raft_Network.IsHost + " learned " + string.Join(",", GearMade.Where(u => u.Item.settings_recipe.Learned).Select(u => u.Name).ToArray()) + " shown " + string.Join(",", GearMade.Where(u => GearEntry(u.Item) != null && GearEntry(u.Item).gameObject.activeSelf).Select(u => u.Name).ToArray()));
			foreach (Network_Player p in UnityEngine.Object.FindObjectsOfType<Network_Player>().OrderBy(p => p.IsLocalPlayer))
				Log("GEAR " + (p.IsLocalPlayer ? "me" : "other") + " wears " + string.Join(",", p.GetComponentsInChildren<Equipment>(true).Where(e => e.Equipped && MonsterGear.Is(e.equipableItem)).Select(e => e.equipableItem.UniqueName).ToArray()) + " models " + string.Join(",", p.GetComponentsInChildren<GearPart>(false).Where(g => g.Shown).GroupBy(g => g.Model).Select(g => g.Count() + " " + g.Key).ToArray()));
			Log("GEAR blueprints still on bodies " + string.Join(",", MonsterKinds.All.Select(MonsterGear.BlueprintOn).Where(x => x != null).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray()));
			Log("GEAR end");
		}

		[ConsoleCommand(name: "CIGearGuest", docs: "Dev, two players, on the joined one (island 'Monster Meadow' brought by the host): CIGearGuest [kind...]: beats each and takes what is on it (its material, the blueprint of the first), then puts the whole shell armour on (seen on itself within 10 s), lets a silverback hit it and sees that hurt")]
		public static void GearGuestCommand(string[] args) { StartTest(GearGuestRoutine(args != null && args.Length > 0 ? args : new[] { "GiantCrab", "Lion", "StormJelly" })); }

		static IEnumerator GearGuestRoutine(string[] kinds)
		{
			if (Raft_Network.IsHost) { Fail("gear guest: run on the joined player"); yield break; }
			bool there = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow(MonsterIsland, x => there = x); if (!there) { Fail("gear guest: the island isn't here"); yield break; }
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; MonsterBody b = null; GearNaked(me);
			foreach (MonsterKind k in MonsterKinds.All.Where(x => kinds.Contains(x.Name)))
			{
				yield return MonsterGoSpot(me, k); b = null; for (float w = 0f; w < 14f && b == null; w += 0.25f) { yield return new WaitForSeconds(0.25f); b = MonsterBody.All.FirstOrDefault(x => x != null && x.Kind == k && !x.Dead); }
				if (b == null) { MonsterCheck(false, k.Name + ": not on this machine"); continue; }
				MonsterGear.Stuff m = MonsterGear.MaterialFrom(k); string print = MonsterGear.BlueprintOn(k); MonsterStand(me, b, MonsterNear(b, 6f, 0f)); KeepAlive(me); yield return new WaitForSeconds(0.5f);
				host.DamageEntity(b.Ai.networkEntity, b.transform, 5000f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(3f); PickupChanneling take = b != null ? b.Ai.pickupItemChanneling : null;
				if (take == null || take.YieldHandler == null || take.YieldHandler.Yield.Count == 0) { MonsterCheck(false, k.Name + ": no loot"); continue; }
				string on = string.Join(", ", take.YieldHandler.Yield.Where(c => c != null && c.item != null).Select(c => c.amount + " " + c.item.UniqueName).ToArray()); foreach (Slot s in me.Inventory.allSlots.Where(s => s != null && !s.IsEmpty && !MonsterGear.Is(s.itemInstance.baseItem)).Take(8).ToList()) s.Reset();
				int m0 = me.Inventory.GetItemCount(m.Item), p0 = me.Inventory.GetItemCount(m.Blueprint); for (int g = 0; g < 12 && take != null && take.YieldHandler != null && !take.YieldHandler.IsYieldEmpty(); g++) take.YieldHandler.CollectYield(me); yield return new WaitForSeconds(1f);
				int m1 = me.Inventory.GetItemCount(m.Item), p1 = me.Inventory.GetItemCount(m.Blueprint); MonsterCheck(m1 > m0 && p1 - p0 == (print != null ? 1 : 0) && (print == null || MonsterGear.BlueprintOn(k) == null), k.Name + ": on it " + on + "; this player took " + (m1 - m0) + " " + m.Item + ", " + (p1 - p0) + " " + m.Blueprint + (print == null ? " (found before)" : ", the next one has none"));
			}
			string[] set = { "DI_ShellHelmet", "DI_ShellArmor", "DI_ShellGreaves" }; foreach (string n in set) GrWear(me, n, true); int want = set.Sum(n => (MonsterGearParts.MountsOf(n) ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Length); float t = 0f;
			for (; t < 10f && GearShown(me).Count < want; t += 0.1f) yield return new WaitForSeconds(0.1f); MonsterCheck(GearShown(me).Count == want, "the whole shell armour on: " + GearShown(me).Count + " of " + want + " pieces seen after " + t.ToString("F1") + " s");
			MonsterKind ape = MonsterKinds.All.First(x => x.Name == "Gorilla"); yield return MonsterGoSpot(me, ape); b = null; for (float w = 0f; w < 14f && b == null; w += 0.25f) { yield return new WaitForSeconds(0.25f); b = MonsterBody.All.FirstOrDefault(x => x != null && x.Kind == ape && !x.Dead); }
			if (b == null) MonsterCheck(false, "no silverback on this machine");
			else
			{
				MonsterStand(me, b, MonsterNear(b, 3f, 0f)); Stat_Health h = b.Ai.networkEntity.stat_health; float was = h.Value; int landed = b.Landed; for (t = 0f; t < 25f && b != null && b.Landed == landed; t += Time.deltaTime) { yield return null; KeepAlive(me); }
				int hits = b != null ? b.Landed - landed : 0; for (float w = 0f; w < 2f && h.Value >= was; w += 0.1f) yield return new WaitForSeconds(0.1f); MonsterCheck(hits > 0 && was - h.Value > 1f && was - h.Value < 14f, "the silverback hit this player " + hits + " time(s) and lost " + (was - h.Value).ToString("F1") + " by it");
			}
			GearNaked(me); yield return EnsureAlive(); MonsterAway(me); if (monsterWrong.Count == 0) Log("PASS: gear guest"); else Fail("gear guest: " + string.Join("; ", monsterWrong.ToArray()));
		}

		[ConsoleCommand(name: "CIGearHit", docs: "Dev, world 'CI ...' with the island 'Monster Meadow', either player: what a hit costs this player with nothing on, in Raft's leather and in the shell armour: one of 20 as a monster's is given, then a silverback's own (nothing on and shell)")]
		public static void GearHitCommand(string[] args) { StartTest(GearHitRoutine()); }

		static IEnumerator GearHitRoutine()
		{
			bool there = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow(MonsterIsland, x => there = x); if (!there) { Fail("gear hit: the island isn't here"); yield break; }
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; string who = Raft_Network.IsHost ? "host" : "joined player"; Stat_Health hp = me.Stats.stat_health, bonus = me.Stats.stat_BonusHealth;
			string[][] sets = { new string[0], new[] { "Equipment_LeatherHelmet", "Equipment_LeatherChest", "Equipment_LeatherLegs" }, new[] { "DI_ShellHelmet", "DI_ShellArmor", "DI_ShellGreaves" } }; string[] called = { "nothing on", "leather", "shell armour" }; var cost = new float[3]; ArmorHandler guard = me.Stats.armorHandler;
			MonsterAway(me); yield return new WaitForSeconds(1f); StuddedUnequipAll(me); GearNaked(me); Traverse.Create(guard).Field("totallArmorValue").SetValue(0);
			for (int i = 0; i < 3; i++)
			{
				foreach (string n in sets[i]) GrWear(me, n, true); yield return new WaitForSeconds(1.5f); KeepAlive(me); yield return null; float h0 = hp.Value + bonus.Value;
				host.DamageEntity(me.Stats, null, 20f, me.FeetPosition + Vector3.up, Vector3.forward, EntityType.Enemy); for (float w = 0f; w < 3f && h0 - hp.Value - bonus.Value < 1f; w += Time.deltaTime) yield return null; cost[i] = h0 - hp.Value - bonus.Value;
				Log("  " + who + ", " + called[i] + ": a hit of 20 costs " + cost[i].ToString("F1") + " (armour " + guard.ArmorValue + ")"); StuddedUnequipAll(me); yield return new WaitForSeconds(0.6f);
			}
			MonsterCheck(Mathf.Abs(cost[0] - 15f) < 1.1f && Mathf.Abs(cost[1] - 10f) < 1.1f && Mathf.Abs(cost[2] - 8f) < 1.1f, who + ": a hit of 20 costs " + string.Join(" / ", cost.Select(c => c.ToString("F1")).ToArray()) + " (wanted on Easy 15 / 10 / 8, as alone)");
			MonsterKind ape = MonsterKinds.All.First(x => x.Name == "Gorilla"); var part = new float[2];
			for (int i = 0; i < 2; i++)
			{
				yield return MonsterGoSpot(me, ape); MonsterBody b = null; for (float w = 0f; w < 14f && b == null; w += 0.25f) { yield return new WaitForSeconds(0.25f); b = MonsterBody.All.FirstOrDefault(x => x != null && x.Kind == ape && !x.Dead); } if (b == null) { MonsterCheck(false, who + ": no silverback here"); break; }
				if (i == 1) foreach (string n in sets[2]) GrWear(me, n, true); yield return new WaitForSeconds(0.5f); MonsterStand(me, b, MonsterNear(b, 3f, 0f)); int landed = b.Landed; float h0 = 0f, was = b.Ai.networkEntity.stat_health.Value;
				for (float t = 0f; t < 25f && b != null && b.Landed == landed; t += Time.deltaTime) { KeepAlive(me); h0 = hp.Value + bonus.Value; yield return null; }
				for (float w = 0f; w < 2f && h0 - hp.Value - bonus.Value < 1f; w += Time.deltaTime) yield return null; float lost = h0 - hp.Value - bonus.Value, given = MonsterFx.LastDamage; part[i] = given > 0f ? lost / given : 0f; bool hit = b != null && b.Landed > landed; KeepAlive(me); yield return new WaitForSeconds(0.6f);
				MonsterCheck(hit, who + ", " + (i == 0 ? "nothing on" : "shell armour") + ": the silverback hit for " + given.ToString("F1") + " (" + MonsterFx.LastFrom + "), it cost " + lost.ToString("F1") + " (" + (part[i] * 100f).ToString("F0") + "%); the silverback lost " + (b != null ? (was - b.Ai.networkEntity.stat_health.Value).ToString("F1") : "?")); KeepAlive(me); StuddedUnequipAll(me); GearNaked(me); MonsterAway(me); yield return new WaitForSeconds(2f);
			}
			MonsterCheck(part[0] > 0.6f && part[1] > 0.2f && part[1] / part[0] < 0.65f, who + ": in shell armour a silverback's hit costs " + (100f * part[1] / Mathf.Max(0.01f, part[0])).ToString("F0") + "% of what it costs with nothing on");
			yield return EnsureAlive(); if (monsterWrong.Count == 0) Log("PASS: gear hit"); else Fail("gear hit: " + string.Join("; ", monsterWrong.ToArray()));
		}

		[ConsoleCommand(name: "CIGearDo", docs: "Dev, two players, either one: 'wear <item>', 'off', 'hold <item>', 'give <item> [n]', 'learn <blueprint>' (host: at a real table)")]
		public static void GearDoCommand(string[] args)
		{
			Network_Player me = RAPI.GetLocalPlayer(); string what = args != null && args.Length > 0 ? args[0] : "", item = args != null && args.Length > 1 ? args[1] : null; bool good = true; int n;
			if (what == "wear") good = GrWear(me, item, true); else if (what == "off") GearNaked(me); else if (what == "hold") good = GrHold(me, item); else if (what == "give") me.Inventory.AddItem(item, args.Length > 2 && int.TryParse(args[2], out n) ? n : 1); else if (what == "learn") { StartTest(GearLearnThen(me, item)); return; } else good = false;
			if (good) Log("PASS: gear do " + string.Join(" ", args)); else Fail("gear do " + string.Join(" ", args ?? new string[0]));
		}
		static IEnumerator GearLearnThen(Network_Player me, string blueprint) { yield return GearLearnOne(me, blueprint); yield return new WaitForSeconds(1.5f); Log("PASS: gear do learn " + blueprint); }
	}
}
