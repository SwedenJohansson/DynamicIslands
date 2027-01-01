using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HarmonyLib;
using UnityEngine;
using HMLLibrary;
using RaftModLoader;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>Dev tests of the rare ores (RareOres and Ore*.cs): from the sea floor to the worn-out thing.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIOres", docs: "Dev, world 'CI ...' (host): rare ores, one part or more: items, smelt (each raw ore in a real smelter), learn (at Raft's research table), make (Raft's crafting menu, exact cost), hold (hand things used till they are gone), place (all placed things: model, fuel, fed again, taken down and put up), wear, shark, finds (Raft's islands near the raft), clams; by name only: look (after place: pictures), set (after place: gives everything a state to save; with empty: all used up), then CISave, CILoadWorld and loaded; two players: guest (on the joined one, after set empty), state (either one: what it knows)")]
		public static void OresCommand(string[] args) { StartTest(OresRoutine(args ?? new string[0])); }

		static IEnumerator OresRoutine(string[] args)
		{
			if (args.Contains("guest")) { yield return OreGuest(); yield break; } if (args.Contains("state")) { OreState(); yield break; }
			if (!CvInTestWorld("rare ores") || !Raft_Network.IsHost) { Fail("rare ores: host, in a test world"); yield break; }
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(); Func<string, bool> asked = p => args.Length == 0 || args.Contains(p);
			if (asked("items")) OreItems();
			if (asked("smelt")) yield return OreSmelt(me);
			if (asked("learn")) yield return OreLearn(me);
			if (asked("make")) OreMake(me);
			if (asked("hold")) yield return OreHold(me);
			if (asked("place")) yield return OrePlace(me);
			if (asked("wear")) yield return OreWear(me);
			if (asked("shark")) yield return OreShark(me);
			if (asked("finds")) yield return OreFindsHere(me);
			if (asked("clams")) OreClams(me);
			if (args.Contains("look")) yield return OreLooks(me);
			if (args.Contains("shots")) yield return OreShots(me);
			if (args.Contains("set")) yield return OreSet(me, args.Contains("empty"));
			if (args.Contains("loaded")) yield return OreLoaded();
			if (monsterWrong.Count == 0) Log("PASS: rare ores " + string.Join(" ", args)); else Fail("rare ores: " + string.Join("; ", monsterWrong.ToArray()));
		}

		static IEnumerable<Upgrade> OreMade { get { return RareOres.Items.Where(u => !string.IsNullOrEmpty(u.OwnCost)); } }
		static void OreClear(Network_Player me, string item) { me.Inventory.RemoveItem(item, me.Inventory.GetItemCount(item)); }

		static void OreItems()
		{
			MonsterCheck(new[] { WorldOptions.Labels, WorldOptions.Hints, WorldOptions.Shorts }.All(l => l.Length == WorldOptions.All.Length), "the option has its texts");
			MonsterCheck(RareOres.Items.Count == RareOres.Count && RareOres.Items.Select(u => u.Index).Distinct().Count() == RareOres.Count, RareOres.Items.Count + " items, each its own index"); List<Item_Base> all = ItemManager.GetAllItems();
			foreach (Upgrade u in RareOres.Items)
			{
				Item_Base i = u.Item; if (i == null) { MonsterCheck(false, u.Name + " not made"); continue; } Sprite s = i.settings_Inventory.Sprite; CostMultiple[] cost = i.settings_recipe.NewCost ?? new CostMultiple[0]; bool made = OreMade.Contains(u);
				MonsterCheck(ItemManager.GetItemByIndex(u.Index) == i && ItemManager.GetItemByName(u.Name) == i && all.Count(x => x != null && x.UniqueIndex == u.Index) == 1 && i.settings_Inventory.DisplayName == u.Display && s != null && s.texture.width == 256 && s != u.Base.settings_Inventory.Sprite,
					u.Name + " " + u.Index + " '" + i.settings_Inventory.DisplayName + "', stack " + i.settings_Inventory.StackSize + ", uses " + i.MaxUses + ", picture " + (s != null ? s.texture.width + " px" : "none") + (made ? ", " + i.settings_recipe.CraftingCategory + ", makes " + i.settings_recipe.AmountToCraft + ", costs " + string.Join(" + ", cost.Select(c => c.amount + " " + string.Join("/", c.items.Select(x => x != null ? x.UniqueName : "?").ToArray())).ToArray()) : ""));
				MonsterCheck(made ? cost.Length == u.OwnCost.Split(',').Length && cost.All(c => c.amount > 0 && c.items.Length > 0 && c.items.All(x => x != null)) : cost.Length == 0, u.Name + (made ? " has its recipe" : " can't be crafted"));
				MonsterCheck(ContentCatalog.ItemExists(u.Name), u.Name + " can be put into chests in the editor");
			}
		}

		static IEnumerator OreSmelt(Network_Player me)
		{
			Item_Base metal = ItemManager.GetItemByName("MetalOre"); int tried = 0, x = 0;
			foreach (Item_Base s in ItemManager.GetAllItems().Where(i => i != null && i.settings_buildable != null && i.settings_buildable.GetBlockPrefabs() != null && i.settings_buildable.GetBlockPrefabs().Any(b => b is Block_CookingStand && b.GetComponentInChildren<CookingSlot>(true) != null)).ToList())
			{
				Block_CookingStand b = null; try { b = me.BlockCreator.CreateBlockCheat(s, new Vector3(5f * x++, 30f, 0f), Vector3.zero, DPS.Default, -1) as Block_CookingStand; } catch (Exception e) { Log("  (" + s.UniqueName + ": " + e.Message + ")"); }
				if (b == null) continue; yield return null; yield return null; CookingSlot one = b.cookingSlots.FirstOrDefault(c => c != null); bool smelter = one != null && one.CanCookItem(metal);
				foreach (string[] m in RareOres.Melts)
				{
					Item_Base raw = ItemManager.GetItemByName(m[0]); if (!smelter) { if (one != null) MonsterCheck(!one.CanCookItem(raw), s.UniqueName + " takes no " + m[0]); continue; }
					CookingSlot[] slots = b.GetCookingSlotsForItem(raw); if (slots == null || slots.Length == 0) { MonsterCheck(false, s.UniqueName + " takes metal ore but not " + m[0]); continue; }
					GrHold(me, m[0]); yield return new WaitForSeconds(0.3f); int had = me.Inventory.GetItemCount(m[0]); b.InsertItem(raw, slots, me); yield return null; yield return null; bool taken = me.Inventory.GetItemCount(m[0]) == had - 1; int rawSeen = slots[0].GetComponentsInChildren<Renderer>(false).Count(r => r.enabled);
					slots[0].ForceSetTimer(raw.settings_cookable.CookingTime * 3f + 60f); for (int f = 0; f < 5 && !slots[0].IsComplete; f++) { slots[0].UpdateSlot(); yield return null; }
					yield return null; int doneSeen = slots[0].GetComponentsInChildren<Renderer>(false).Count(r => r.enabled), c0 = me.Inventory.GetItemCount(m[1]); bool ready = slots[0].IsComplete; b.CollectItem(slots[0], me); yield return null; int got = me.Inventory.GetItemCount(m[1]) - c0;
					MonsterCheck(taken && ready && got == int.Parse(m[2]) && rawSeen > 0 && doneSeen > 0, s.UniqueName + " + " + m[0] + ": taken " + taken + ", " + raw.settings_cookable.CookingTime + " s (metal ore " + metal.settings_cookable.CookingTime + "), done " + ready + ", seen " + rawSeen + "/" + doneSeen + ", got " + got + " " + m[1]); tried++; OreClear(me, m[0]); OreClear(me, m[1]);
				}
				try { BlockCreator.RemoveBlock(b, null, false); } catch (Exception e) { Log("  (stand away: " + e.Message + ")"); }
			}
			MonsterCheck(tried >= 4, tried + " ores melted");
		}

		static IEnumerator OreLearn(Network_Player me)
		{
			Block made = null; try { made = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName("Placeable_ResearchTable"), new Vector3(0f, 30f, 0f), Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (table: " + e.Message + ")"); }
			ResearchTable table = UtTableOf(made); if (table == null || GearTable == null) { MonsterCheck(false, "no research table"); yield break; } yield return null; UtOpen(GearTable, table); yield return null;
			foreach (Upgrade u in OreMade)
			{
				ResearchMenuItem e = GearEntry(u.Item); if (e == null) { MonsterCheck(false, u.Name + " isn't on Raft's research table"); continue; } bool shown = e.gameObject.activeSelf, before = u.Item.settings_recipe.Learned, early = OreCanLearn(e) && !u.Item.settings_recipe.NewCost.All(c => GearTable.HasBeenResearched(c.items[0])); int took = 0;
				foreach (Item_Base c in u.Item.settings_recipe.NewCost.Select(c => c.items[0])) { if (GearStudy(table, c)) took++; else Log("  (" + c.UniqueName + " can't be researched)"); }
				yield return null; bool can = OreCanLearn(e); e.LearnButton(); yield return null; MonsterCheck(shown && !before && !early && can && took == u.Item.settings_recipe.NewCost.Length && u.Item.settings_recipe.Learned, u.Name + ": on the table " + shown + ", learned before " + before + ", too early " + early + ", " + took + " of " + u.Item.settings_recipe.NewCost.Length + " materials researched, learned " + u.Item.settings_recipe.Learned);
			}
			foreach (string[] m in RareOres.Melts) MonsterCheck(GearEntry(ItemManager.GetItemByName(m[0])) == null, m[0] + " is nothing to learn"); UtEsc(); yield return null; if (made != null) try { BlockCreator.RemoveBlock(made, null, false); } catch (Exception e) { Log("  (table away: " + e.Message + ")"); }
		}

		/// <summary>Raft shows the Learn button once every material has been researched.</summary>
		static bool OreCanLearn(ResearchMenuItem e) { UnityEngine.UI.Button b = Traverse.Create(e).Field("learnButton").GetValue<UnityEngine.UI.Button>(); return b != null && b.gameObject.activeSelf; }

		static void OreMake(Network_Player me)
		{
			foreach (Upgrade u in OreMade)
			{
				if (!u.Item.settings_recipe.Learned) u.Item.settings_recipe.Learned = true; string why; CostMultiple[] cost = u.Item.settings_recipe.NewCost; int makes = u.Item.settings_recipe.AmountToCraft; me.Inventory.Clear();
				foreach (CostMultiple c in cost) me.Inventory.AddItem(c.items[0].UniqueName, c.amount); bool did = GupCraftPress(u.Item, out why); int got = me.Inventory.GetItemCount(u.Name), left = cost.Sum(c => c.items.Sum(x => me.Inventory.GetItemCount(x)));
				MonsterCheck(did && got == makes && left == 0, u.Name + ": made " + got + " (of " + makes + "), cost left over " + left + (why != null ? ", " + why : ""));
			}
			me.Inventory.Clear();
		}

		/// <summary>Takes it into the hand and waits for its model; the OreHand on it (null: none).</summary>
		static IEnumerator OreTake(Network_Player me, string item, OreHand[] got)
		{
			me.Inventory.Clear(); got[0] = null; GrHold(me, item); for (float t = 0f; t < 8f; t += 0.1f) { got[0] = me.GetComponentsInChildren<OreHand>(false).FirstOrDefault(h => h.Item == item); if (got[0] != null && got[0].Shown) break; yield return new WaitForSeconds(0.1f); }
		}

		static IEnumerator OreHold(Network_Player me)
		{
			OnRaftCommand(); yield return new WaitForSeconds(1f); var hand = new OreHand[1]; Transform pivot = PetBody.Pivot; Transform cam = Camera.main.transform;
			foreach (string item in new[] { "DI_TreasureCompass", "DI_EmeraldLure", "DI_MoonFlare", "DI_MoonBuoy", "DI_PearlHorn", "DI_AmberBell", "DI_AmberCollar", "DI_AmberBalm" }) { yield return OreTake(me, item, hand); MonsterCheck(hand[0] != null && hand[0].Shown, item + ": in the hand, its model " + (hand[0] != null && hand[0].Shown ? "seen" : "missing")); }
			// (each with Raft's own message to the thing in the hand, as after a click)
			yield return OreTake(me, "DI_MoonFlare", hand); if (hand[0] != null) { int n = OreFlare.All.Count; hand[0].SendMessage("OnUse"); yield return new WaitForSeconds(1f); OreFlare f = OreFlare.All.LastOrDefault(); MonsterCheck(OreFlare.All.Count == n + 1 && f.Lamp != null && f.Lamp.enabled && me.Inventory.GetItemCount("DI_MoonFlare") == 0, "flare: " + (OreFlare.All.Count - n) + " thrown, lit " + (f != null && f.Lamp != null && f.Lamp.enabled) + ", " + me.Inventory.GetItemCount("DI_MoonFlare") + " left"); }
			yield return OreTake(me, "DI_AmberBalm", hand); if (hand[0] != null) { KeepAlive(me); me.Stats.stat_health.Value = 40f; hand[0].SendMessage("OnUse"); float h0 = me.Stats.stat_health.Value; yield return new WaitForSeconds(10f); float up = me.Stats.stat_health.Value - h0; MonsterCheck(up > 5f && up < 12f && me.Inventory.GetItemCount("DI_AmberBalm") == 0, "balm: +" + up.ToString("F1") + " health in 10 s (40 in a minute = 6.7, and Raft's own healing)"); OreWorld.Balm = 0f; KeepAlive(me); }
			yield return OreTake(me, "DI_PearlHorn", hand); if (hand[0] != null)
			{
				OreWorld.HornDay = -1; hand[0].SendMessage("OnUse"); yield return new WaitForSeconds(1f); int uses = me.Inventory.GetSelectedHotbarItem() != null ? me.Inventory.GetSelectedHotbarItem().Uses : 0; string first = OreWorld.LastAnswer; hand[0].SendMessage("OnUse"); yield return new WaitForSeconds(0.7f);
				MonsterCheck(first == "horn yes" && uses == 9 && OreWorld.LastAnswer == "horn no", "horn: " + first + ", " + uses + " uses left, again the same day: " + OreWorld.LastAnswer + "; visitors " + (SeaVisitors.Current != null ? SeaVisitors.Names[SeaVisitors.Current.Kind] : "none"));
				for (int i = 0; i < 12 && me.Inventory.GetItemCount("DI_PearlHorn") > 0; i++) OreHand.Spend("DI_PearlHorn"); MonsterCheck(me.Inventory.GetItemCount("DI_PearlHorn") == 0, "horn: used up in the end");
			}
			yield return OreTake(me, "DI_AmberBell", hand); if (hand[0] != null) { hand[0].SendMessage("OnUse"); yield return new WaitForSeconds(0.7f); ItemInstance i = me.Inventory.GetSelectedHotbarItem(); MonsterCheck(OreWorld.LastAnswer == "bell yes" && i != null && i.Uses == 39, "bell: " + OreWorld.LastAnswer + ", uses " + (i != null ? i.Uses : -1)); }
			// (the buoy: from the raft's edge out to sea)
			yield return OreTake(me, "DI_MoonBuoy", hand); if (hand[0] != null)
			{
				Vector3 c = CustomIslandSpawner.RaftPosition.Value; Vector3 eye = c + new Vector3(0f, 3f, 0f); int n = OreWorld.Buoys.Count; Vector3 look = Vector3.zero; string said = "";
				for (int a = 0; a < 8 && OreWorld.Buoys.Count == n; a++) { look = Quaternion.Euler(0f, a * 45f, 0f) * new Vector3(0f, -0.28f, 1f); Vector3 at = c + Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward * 12f + Vector3.up * 2.2f; OreUseFrom(me, "DI_MoonBuoy", at, look.normalized); said += OreWorld.LastAnswer + " "; yield return new WaitForSeconds(0.6f); }
				yield return new WaitForSeconds(4f); OreWorld.Buoy b = OreWorld.Buoys.LastOrDefault(); MonsterCheck(OreWorld.Buoys.Count == n + 1 && b.Shown != null && b.Shown.Shown && me.Inventory.GetItemCount("DI_MoonBuoy") == 0, "buoy: " + (OreWorld.Buoys.Count - n) + " on the sea, seen " + (b != null && b.Shown != null && b.Shown.Shown) + ", " + me.Inventory.GetItemCount("DI_MoonBuoy") + " in the bag");
				if (b != null) { b.Left = 3f; me.Inventory.AddItem("DI_Moonstone", 1); OreWorld.Ask("buoyfeed", (uint)b.Id); yield return null; MonsterCheck(b.Left == 20f && me.Inventory.GetItemCount("DI_Moonstone") == 0, "buoy: fed with a moonstone, " + b.Left + " nights"); OreWorld.Ask("buoyup", (uint)b.Id); yield return null; MonsterCheck(OreWorld.Buoys.Count == n && me.Inventory.GetItemCount("DI_MoonBuoy") == 1, "buoy: taken up again"); }
			}
			// (the lure: what it draws against plain fishing, and its ten uses)
			FishingBaitHandler bait = me.GetComponentsInChildren<FishingBaitHandler>(true).FirstOrDefault(); if (bait == null) MonsterCheck(false, "no fishing rod's bait on the player"); else
			{
				me.Inventory.Clear(); Func<int, float> worth = n => { float s = 0f; for (int i = 0; i < n; i++) s += OreHand.Worth(bait.GetRandomItemFromCurrentBaitPool(false)); return s / n; }; float plain = worth(300), with = 0f; int catches = 0; for (int k = 0; k < 20; k++) { me.Inventory.Clear(); me.Inventory.AddItem("DI_EmeraldLure", 1); int was = catches; while (me.Inventory.GetItemCount("DI_EmeraldLure") > 0 && catches - was < 30) { with += worth(1); catches++; } }
				with /= catches; MonsterCheck(catches == 200 && with > plain + 0.4f, "lure: " + catches / 20f + " catches each; how rare (0-5) " + plain.ToString("F2") + " without, " + with.ToString("F2") + " with");
			}
			yield return OreArms(me); me.Inventory.Clear();
		}
		static void OreUseFrom(Network_Player me, string item, Vector3 eye, Vector3 dir) { Transform c = Camera.main.transform; Vector3 p = c.position; Quaternion r = c.rotation; c.position = eye; c.rotation = Quaternion.LookRotation(dir); try { OreHand.Use(me, item); } finally { c.position = p; c.rotation = r; } }

		static IEnumerator OreArms(Network_Player me)
		{
			Func<string, string, float> field = (item, f) => { MeleeWeapon w = me.GetComponentsInChildren<MeleeWeapon>(false).FirstOrDefault(); object v = w != null ? Traverse.Create(w).Field(f).GetValue() : null; return v == null ? -1f : Convert.ToSingle(v); }; var dmg = new Dictionary<string, float>(); var range = new Dictionary<string, float>();
			foreach (string w in new[] { "Machete", "DI_SkinningKnife", "Spear_Scrap", "DI_Harpoon", "Sword_Titanium", "DI_SeaTrident" })
			{
				me.Inventory.Clear(); if (ItemManager.GetItemByName(w) == null) { MonsterCheck(false, "no " + w); continue; } GrHold(me, w); yield return new WaitForSeconds(1.2f); dmg[w] = field(w, "damage"); range[w] = field(w, "attackRange"); if (w.StartsWith("DI_")) { GearPart p = null; for (float t = 0f; t < 6f && p == null; t += 0.2f) { p = me.GetComponentsInChildren<GearPart>(false).FirstOrDefault(x => x.Shown && x.Model == RareOres.Find(w).Icon); yield return new WaitForSeconds(0.2f); } MonsterCheck(p != null, w + ": its own model in the hand"); }
			}
			Log("  damage / range: " + string.Join(", ", dmg.Select(k => k.Key + " " + k.Value + " / " + range[k.Key].ToString("F2")).ToArray())); MonsterCheck(dmg.Count == 6 && dmg["DI_SkinningKnife"] < dmg["Machete"] && dmg["DI_Harpoon"] > dmg["Spear_Scrap"] && dmg["DI_SeaTrident"] == dmg["Sword_Titanium"] && range["DI_SeaTrident"] > range["Spear_Scrap"], "the weapons are as strong as meant");
			// (the harpoon fetches something that floats by)
			me.Inventory.Clear(); GrHold(me, "DI_Harpoon"); yield return new WaitForSeconds(1f); OreHarpoon h = me.GetComponentsInChildren<OreHarpoon>(false).FirstOrDefault(); if (h == null) { MonsterCheck(false, "no line on the harpoon"); yield break; }
			ObjectSpawnerManager m = ComponentManager<ObjectSpawnerManager>.Value; PickupItem_Networked f0 = m != null ? m.itemSpawner.spawnedObjects.Concat(m.plankSpawner.spawnedObjects).Where(x => x != null && x.gameObject.activeInHierarchy && x.PickupItem.canBePickedUp).OrderBy(x => (x.transform.position - me.transform.position).sqrMagnitude).FirstOrDefault() : null;
			if (f0 == null) MonsterCheck(false, "nothing floats by"); else
			{
				Transform cam = Camera.main.transform; Vector3 eye = f0.transform.position + new Vector3(8f, 6f, 0f), p0 = cam.position; Quaternion r0 = cam.rotation; int n = OreHarpoon.Fetched, uses = me.Inventory.GetSelectedHotbarItem().Uses; cam.position = eye; cam.rotation = Quaternion.LookRotation(f0.transform.position - eye); bool threw = h.Throw(); cam.position = p0; cam.rotation = r0; yield return new WaitForSeconds(2.5f);
				ItemInstance now = me.Inventory.GetSelectedHotbarItem(); MonsterCheck(threw && OreHarpoon.Fetched == n + 1 && now != null && now.Uses == uses - 1, "harpoon: thrown " + threw + ", brought " + (OreHarpoon.Fetched - n) + " (" + f0.name + "), uses " + uses + " -> " + (now != null ? now.Uses : -1));
			}
			// (both bows know the arrow)
			foreach (string bow in new[] { "Bow", "Bow_Titanium" })
			{
				if (ItemManager.GetItemByName(bow) == null) { Log("  (no " + bow + ")"); continue; } me.Inventory.Clear(); GrHold(me, bow); me.Inventory.AddItem("Arrow_Titanium", 5); me.Inventory.AddItem("DI_ObsidianArrow", 5); yield return new WaitForSeconds(1.2f); ThrowableComponent t = me.GetComponentsInChildren<ThrowableComponent>(false).FirstOrDefault(); if (t == null) { MonsterCheck(false, bow + ": not in the hand"); continue; }
				ItemObjectEnabler e = Traverse.Create(t).Field("throwablePrefabs").GetValue<ItemObjectEnabler>(); var list = Traverse.Create(e).Field("itemConnections").GetValue<ItemModelConnection[]>(); Func<string, float> hard = n => { ItemModelConnection k = list.FirstOrDefault(x => x.item != null && x.item.UniqueName == n); Arrow a = k != null && k.model != null ? k.model.GetComponentInChildren<Arrow>(true) : null; return a != null ? Traverse.Create(a).Field("damage").GetValue<float>() : -1f; };
				object ammo = AccessTools.Method(t.GetType(), "GetAmmo") != null ? AccessTools.Method(t.GetType(), "GetAmmo").Invoke(t, null) : null; string first = ammo is Item_Base ? ((Item_Base)ammo).UniqueName : ammo is ItemModelConnection ? ((ItemModelConnection)ammo).item.UniqueName : ammo != null ? ammo.ToString() : "?";
				MonsterCheck(list[0].item != null && list[0].item.UniqueName == "DI_ObsidianArrow" && Mathf.Abs(hard("DI_ObsidianArrow") - hard("Arrow_Titanium") * 1.3f) < 0.2f, bow + ": obsidian arrow " + hard("DI_ObsidianArrow") + ", titanium " + hard("Arrow_Titanium") + ", shoots first: " + first);
			}
		}

		static IEnumerator OrePlace(Network_Player me)
		{
			OnRaftCommand(); yield return new WaitForSeconds(0.5f); List<Block> floors = StormSeas.Foundations(); if (floors.Count == 0) { MonsterCheck(false, "the raft has no foundation"); yield break; } Vector3 o = floors[0].transform.localPosition; Raft raft = UnityEngine.Object.FindObjectOfType<Raft>(); float top = HeadStart.FoundationTop(floors[0], raft);
			foreach (Block old in BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem != null && RareOres.Is(b.buildableItem.UniqueName)).ToList()) BlockCreator.RemoveBlockNetwork(old, null, true); yield return new WaitForSeconds(1.5f); var taken = new HashSet<Vector2Int>(floors.Select(b => StormSeas.CellOf(b.transform.localPosition, o))); Vector2Int from = TrophyDeck(taken); Item_Base floor = ItemManager.GetItemByName("Block_Foundation");
			for (int z = 0; z < 5; z++) for (int x = 0; x < 8; x++) { var cell = new Vector2Int(from.x + x, from.y + z); if (taken.Contains(cell)) continue; try { me.BlockCreator.CreateBlockCheat(floor, o + new Vector3(cell.x * HeadStart.Cell, 0f, cell.y * HeadStart.Cell), Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (a foundation: " + e.Message + ")"); } }
			yield return new WaitForSeconds(0.5f); Vector3 corner = o + new Vector3(from.x * HeadStart.Cell, 0f, from.y * HeadStart.Cell); List<Upgrade> all = OreMade.Where(u => u.PrefabSetup != null).ToList(); var placed = new List<Block>();
			for (int i = 0; i < all.Count; i++) { Block b = null; try { b = me.BlockCreator.CreateBlockCheat(all[i].Item, new Vector3(corner.x + i % 6 * 2f, top, corner.z + i / 6 * 2.4f), Vector3.zero, DPS.Default, 0); } catch (Exception e) { Log("  (" + all[i].Name + ": " + e.Message + ")"); } placed.Add(b); MonsterCheck(b != null, all[i].Name + " placed"); }
			for (float t = 0f; t < 40f && placed.Any(b => b != null && b.GetComponent<OreBlock>() != null && !b.GetComponent<OreBlock>().Shown); t += 0.5f) yield return new WaitForSeconds(0.5f);
			me.Inventory.Clear(); yield return new WaitForSeconds(1.2f);
			for (int i = 0; i < all.Count; i++)
			{
				if (placed[i] == null) continue; OreBlock b = placed[i].GetComponent<OreBlock>(); if (b == null) { MonsterCheck(all[i].Name == "DI_PearlChessBoard", all[i].Name + " is no ore thing"); continue; } Bounds box = new Bounds(); bool any = false; foreach (Renderer r in b.GetComponentsInChildren<Renderer>()) if (r.enabled) { if (any) box.Encapsulate(r.bounds); else { box = r.bounds; any = true; } }
				string size = any ? box.size.x.ToString("F2") + " x " + box.size.y.ToString("F2") + " x " + box.size.z.ToString("F2") : "nothing"; RareOres.Fuel f = b.Fuel; OreWorld.Thing t = OreWorld.Of(b.Index); MonsterCheck(b.Shown && any && b.GetComponentsInChildren<Collider>().Any(c => c.enabled), all[i].Name + ": " + size + " m, reads '" + b.Says() + "'"); if (f == null) { MonsterCheck(t == null, all[i].Name + " runs on nothing"); continue; }
				if (t == null) { MonsterCheck(false, all[i].Name + " has no state"); continue; } string says; float full = t.Left; MonsterCheck(full > f.Full * (all[i].Name == "DI_RaftMagnet" ? 0.6f : 0.97f) && b.Offers(me, out says) != "feed", all[i].Name + ": new, " + full + " " + f.Unit);
				OreWorld.Use(t, full); bool off = !b.Works; MonsterCheck(off && b.Offers(me, out says) != "feed", all[i].Name + ": used up, says '" + b.Says() + "'"); me.Inventory.AddItem(f.Ore, 1); string offers = b.Offers(me, out says); OreWorld.Ask("feed", b.Index); yield return null;
				MonsterCheck(offers == "feed" && b.Works && Mathf.Abs(t.Left - f.Full) < 0.1f && me.Inventory.GetItemCount(f.Ore) == 0, all[i].Name + ": '" + says.Replace("\n", " / ") + "', works again, " + t.Left + " " + f.Unit + ", ore left in the bag " + me.Inventory.GetItemCount(f.Ore)); OreClear(me, f.Ore);
			}
			yield return OreWorks(me, placed.Where(b => b != null).ToList());
		}

		static OreBlock OreOf(List<Block> placed, string item) { return placed.Where(b => b != null).Select(b => b.GetComponent<OreBlock>()).FirstOrDefault(b => b != null && b.Item == item); }

		/// <summary>What each placed thing does.</summary>
		static IEnumerator OreWorks(Network_Player me, List<Block> placed)
		{
			SetHour(23f); yield return new WaitForSeconds(6f); OreBlock lamp = OreOf(placed, "DI_MoonLamp"), beacon = OreOf(placed, "DI_HomingBeacon"); MonsterCheck(NightDanger.IsNight && lamp != null && lamp.Lamp != null && lamp.Lamp.enabled && lamp.Lamp.intensity > 0f, "moon lamp shines at night"); SetHour(12f); yield return new WaitForSeconds(6f); MonsterCheck(lamp != null && (lamp.Lamp == null || !lamp.Lamp.enabled || lamp.Lamp.intensity < 0.02f), "moon lamp is out by day");
			// (days: a hundred times as fast)
			OreWorld.Thing days = beacon != null ? OreWorld.Of(beacon.Index) : null; if (days != null) { float was = days.Left; OreWorld.TestSpeed = 100f; yield return new WaitForSeconds(6f); OreWorld.TestSpeed = 1f; MonsterCheck(days.Left < was - 0.2f, "beacon: days pass, " + was.ToString("F2") + " -> " + days.Left.ToString("F2")); days.Left = 10f; }
			// the anvil
			OreBlock anvil = OreOf(placed, "DI_RepairAnvil"); if (anvil != null)
			{
				me.Inventory.Clear(); GrHold(me, "Hook_Titanium"); yield return new WaitForSeconds(0.4f); ItemInstance h = me.Inventory.GetSelectedHotbarItem(); h.Uses = 5; string says; string none = anvil.Offers(me, out says); me.Inventory.AddItem("Scrap", 3); me.Inventory.AddItem("MetalIngot", 1); string can = anvil.Offers(me, out says); float was = OreWorld.Of(anvil.Index).Left; OreWorld.Ask("repair", anvil.Index); yield return null; h = me.Inventory.GetSelectedHotbarItem();
				MonsterCheck(none == null && can == "repair" && h.Uses == h.baseItem.MaxUses && me.Inventory.GetItemCount("Scrap") == 0 && me.Inventory.GetItemCount("MetalIngot") == 0 && OreWorld.Of(anvil.Index).Left == was - 1f, "anvil: '" + says.Replace("\n", " / ") + "', hook " + h.Uses + " of " + h.baseItem.MaxUses + ", " + OreWorld.Of(anvil.Index).Left + " repairs left"); MonsterCheck(anvil.Offers(me, out says) == null, "anvil: nothing worn, nothing to repair");
				me.Inventory.Clear(); GrHold(me, "Battery"); yield return new WaitForSeconds(0.3f); ItemInstance bt = me.Inventory.GetSelectedHotbarItem(); if (bt != null) { bt.Uses = 1; me.Inventory.AddItem("Scrap", 3); me.Inventory.AddItem("MetalIngot", 1); MonsterCheck(anvil.Offers(me, out says) != "repair", "anvil: mends no battery"); }
			}
			// the mast
			OreBlock mast = OreOf(placed, "DI_LightningMast"); if (mast != null)
			{
				me.Inventory.Clear(); GrHold(me, "Battery"); yield return new WaitForSeconds(0.3f); me.Inventory.GetSelectedHotbarItem().Uses = 1; string says, puts = mast.Offers(me, out says); OreWorld.Ask(puts ?? "flatin", mast.Index); yield return null; OreWorld.Thing t = OreWorld.Of(mast.Index); int inBag = me.Inventory.GetItemCount("Battery"); float left = t.Left; OreForces.Strike(t); yield return null; bool charged = t.Full == 1 && t.Flat == 0 && t.Left == left - 1f; string outs = mast.Offers(me, out says); OreWorld.Ask("out", mast.Index); yield return null; ItemInstance got = me.Inventory.allSlots.Where(s => s != null && s.HasValidItemInstance() && s.itemInstance.UniqueName == "Battery").Select(s => s.itemInstance).FirstOrDefault();
				MonsterCheck(puts == "flatin" && inBag == 0 && charged && outs == "out" && got != null && got.Uses == got.baseItem.MaxUses, "mast: " + puts + ", in the bag " + inBag + ", struck: charged " + charged + ", taken out " + (got != null ? got.Uses + " of " + got.baseItem.MaxUses : "none"));
			}
			// the globe
			OreBlock globe = OreOf(placed, "DI_WeatherGlobe"); MonsterCheck(globe != null && OreForces.NextSky != null && Array.IndexOf(OreForces.Skies, OreForces.NextSky) >= 0, "globe: next is " + (OreForces.NextSky ?? "nothing"));
			// the magnet: what floats within 12 m comes nearer
			OreBlock magnet = OreOf(placed, "DI_RaftMagnet"); if (magnet != null)
			{
				float till = Time.time + 60f; while (Time.time < till && OreMagnet.Moving == 0) yield return new WaitForSeconds(0.5f); MonsterCheck(OreForces.Pulls(magnet), "magnet: works"); Log("  magnet: " + OreMagnet.Moving + " things near it, " + OreWorld.Of(magnet.Index).Left + " left"); ObjectSpawnerManager m = ComponentManager<ObjectSpawnerManager>.Value;
				PickupItem_Networked f = m.itemSpawner.spawnedObjects.Concat(m.plankSpawner.spawnedObjects).Where(x => x != null && x.gameObject.activeInHierarchy).OrderBy(x => (x.transform.position - magnet.transform.position).sqrMagnitude).FirstOrDefault();
				if (f != null) { Vector3 p = magnet.transform.position + new Vector3(8f, 0f, 0f); f.transform.position = new Vector3(p.x, f.transform.position.y, p.z); yield return new WaitForSeconds(0.6f); Func<float> far = () => { Vector3 d = f.transform.position - magnet.transform.position; d.y = 0f; return d.magnitude; }; float d0 = far(), left = OreWorld.Of(magnet.Index).Left; yield return new WaitForSeconds(9f); float d1 = f != null && f.gameObject.activeInHierarchy ? far() : 0f; MonsterCheck(d1 < d0 - 2.5f, "magnet: a thing went from " + d0.ToString("F1") + " m to " + d1.ToString("F1") + " m in 9 s (" + left + " -> " + OreWorld.Of(magnet.Index).Left + ")"); }
			}
			// taken down half used and put up again: what it had stays
			if (lamp != null) { OreWorld.Of(lamp.Index).Left = 7f; Vector3 at = lamp.transform.localPosition; BlockCreator.RemoveBlockNetwork(lamp.GetComponent<Block>(), null, true); yield return new WaitForSeconds(3f); Block again = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName("DI_MoonLamp"), at, Vector3.zero, DPS.Default, 0); yield return new WaitForSeconds(1.5f); OreWorld.Thing t = again != null ? OreWorld.Of(again.ObjectIndex) : null; MonsterCheck(t != null && Mathf.Abs(t.Left - 7f) < 0.3f, "lamp taken down with 7 nights and put up again: " + (t != null ? t.Left.ToString("F2") : "no state")); }
			me.Inventory.Clear();
		}

		static IEnumerator OreWear(Network_Player me)
		{
			var slots = (Traverse.Create(me.Inventory).Field("equipSlots").GetValue() as IEnumerable ?? new object[0]).OfType<Slot_Equip>().ToList(); Log("  " + slots.Count + " equip slots"); StuddedUnequipAll(me); yield return null;
			foreach (string n in new[] { OreWorn.Necklace, OreWorn.Bracelet, OreWorn.Goggles })
			{
				bool on = GrWear(me, n, true); int parts = 0; for (float t = 0f; t < 6f && parts == 0; t += 0.2f) { parts = GearShown(me).Count; yield return new WaitForSeconds(0.2f); } Slot_Equip s = GearSlot(me, n); MonsterCheck(on && MonsterGear.Wears(n) && parts > 0 && s != null && s.itemInstance.Uses == RareOres.Find(n).Uses, n + ": worn, " + parts + " models on the body, uses " + (s != null ? s.itemInstance.Uses : -1) + ", place " + ItemManager.GetItemByName(n).settings_equipment.EquipType);
				if (s != null) { s.itemInstance.Uses = 1; MonsterGear.WearOut(n); yield return null; yield return null; MonsterCheck(s.IsEmpty && !MonsterGear.Wears(n) && GearShown(me).Count == 0, n + ": gone after its last use (" + GearShown(me).Count + " models left)"); } GrWear(me, n, false); yield return null;
			}
			bool all = GrWear(me, OreWorn.Necklace, true) && GrWear(me, OreWorn.Bracelet, true) && GrWear(me, OreWorn.Goggles, true); MonsterCheck(all, "all three at once"); StuddedUnequipAll(me); foreach (string n in new[] { OreWorn.Necklace, OreWorn.Bracelet, OreWorn.Goggles }) GrWear(me, n, false);
			// (breath with and without the bracelet; the goggles' wear and clear water meanwhile)
			Vector3 deep = CustomIslandSpawner.RaftPosition.Value + new Vector3(60f, -8f, 60f); var lost = new float[2]; bool clear = false; int worn = 0;
			for (int k = 0; k < 2; k++)
			{
				if (k == 1) { GrWear(me, OreWorn.Bracelet, true); GrWear(me, OreWorn.Goggles, true); } KeepAlive(me); PlayerMove.To(me, deep, ControllerType.Water); float full = me.Stats.stat_oxygen.Value, till = Time.time + 12f; while (Time.time < till && me.Stats.stat_oxygen.Value > full - 4f) { me.transform.position = new Vector3(me.transform.position.x, deep.y, me.transform.position.z); full = Mathf.Max(full, me.Stats.stat_oxygen.Value); yield return null; }
				float was = me.Stats.stat_oxygen.Value, from = Time.time; Slot_Equip g = GearSlot(me, OreWorn.Goggles); int u0 = g != null ? g.itemInstance.Uses : 0; while (Time.time - from < 8f) { me.transform.position = new Vector3(me.transform.position.x, deep.y, me.transform.position.z); yield return null; } lost[k] = (was - me.Stats.stat_oxygen.Value) / (Time.time - from); if (k == 1) { clear = OreWorn.SeesClear; worn = u0 - (g != null && !g.IsEmpty ? g.itemInstance.Uses : 0); }
			}
			KeepAlive(me); OnRaftCommand(); yield return new WaitForSeconds(1.5f); float longer = lost[1] > 0f ? lost[0] / lost[1] : 0f; MonsterCheck(Mathf.Abs(longer - OreWorn.Breath) < 0.03f, "breath lasts x" + longer.ToString("F3") + " with the bracelet"); MonsterCheck(clear && worn >= 7 && worn <= 9 && !OreWorn.SeesClear, "goggles: clear under water " + clear + ", " + worn + " uses in 8 s, off again on the raft " + !OreWorn.SeesClear); foreach (string n in new[] { OreWorn.Bracelet, OreWorn.Goggles }) GrWear(me, n, false);
		}

		/// <summary>Pictures of all that stands on the raft: each by day, those that shine by night, all together: play_ore_*.jpg.</summary>
		static IEnumerator OreLooks(Network_Player me)
		{
			OnRaftCommand(); yield return null; List<OreBlock> all = OreBlock.All.Where(b => b != null && b.Placed && b.Shown).GroupBy(b => b.Item).Select(g => g.First()).ToList(); Transform pivot = PetBody.Pivot;
			foreach (string when in new[] { "day", "night" })
			{
				AzureSkyHour(when == "day" ? 11f : 23.5f); yield return new WaitForSeconds(1.5f);
				foreach (OreBlock b in all)
				{
					if (when == "night" && !new[] { "DI_HomingBeacon", "DI_EmeraldWindow", "DI_MoonLamp", "DI_MoonPath", "DI_WeatherGlobe" }.Contains(b.Item)) continue;
					Renderer[] rs = b.GetComponentsInChildren<SkinnedMeshRenderer>(false).Where(x => x != null && x.enabled).ToArray(); if (rs.Length == 0) { MonsterCheck(false, "picture of " + b.Item + ": nothing to see"); continue; } Bounds box = rs[0].bounds; foreach (Renderer x in rs) box.Encapsulate(x.bounds);
					float far = Mathf.Clamp(box.size.magnitude * 1.25f, 0.9f, 4.5f); Vector3 on = me.transform.position; pictureRides = me.transform; yield return PlayPicture("ore_" + b.Item.Substring(3) + "_" + when, box.center - on + Quaternion.Euler(0f, 35f, 0f) * b.transform.forward * far + Vector3.up * far * 0.4f, box.center - on, 0f); pictureRides = null;
				}
				Vector3 mid = Vector3.zero; foreach (OreBlock b in all) mid += b.transform.position / all.Count; Vector3 at = me.transform.position; pictureRides = me.transform; yield return PlayPicture("ore_all_" + when, mid - at + pivot.right * 5.5f + Vector3.up * 3.5f, mid - at, 0f); pictureRides = null;
			}
			AzureSkyHour(11f); MonsterCheck(all.Count >= 11, "pictures of " + all.Count + " things");
		}
		static string OreFile { get { return System.IO.Path.Combine(Application.persistentDataPath, "ci_ores.txt"); } }
		static List<string> OreStateLines()
		{
			var l = OreWorld.Things.OrderBy(t => t.Index).Select(t => t.Item + " " + t.Index + " " + Mathf.RoundToInt(t.Left) + " " + t.Flat + "/" + t.Full).ToList(); l.AddRange(OreWorld.Buoys.OrderBy(b => b.Id).Select(b => "buoy " + Mathf.RoundToInt(b.Left))); l.Add("collars " + string.Join(",", PetBody.All.Where(p => p != null && OreWorld.Collared(p.Index)).Select(p => p.Index.ToString()).OrderBy(x => x).ToArray())); l.Add("horn " + OreWorld.HornDay + " storm " + OreFinds.StormDay); return l;
		}
		static IEnumerator OreSet(Network_Player me, bool empty)
		{
			yield return new WaitForSeconds(1f); int i = 0; foreach (OreWorld.Thing t in OreWorld.Things.ToList()) { RareOres.Fuel f = RareOres.FuelOf(t.Item); if (f == null) continue; t.Left = empty ? 0f : f.Full * (0.3f + 0.07f * (i++ % 8)); if (t.Item == "DI_LightningMast") { t.Flat = 1; t.Full = 1; } OreWorld.TellThing(t); }
			if (!empty && OreWorld.Buoys.Count == 0) { me.Inventory.AddItem("DI_MoonBuoy", 1); OreWorld.Ask("buoy", 0, OreWorld.Txt(CustomIslandSpawner.RaftPosition.Value + new Vector3(25f, 0f, 10f))); } OreFinds.StormOver(); OreWorld.HornDay = empty ? -1 : OreWorld.Today; yield return null; List<string> l = OreStateLines(); System.IO.File.WriteAllLines(OreFile, l.ToArray()); MonsterCheck(l.Count > 10, "set: " + string.Join("; ", l.ToArray()));
		}
		static IEnumerator OreLoaded()
		{
			yield return new WaitForSeconds(8f); string[] was = System.IO.File.ReadAllLines(OreFile); List<string> now = OreStateLines(); for (int i = 0; i < Mathf.Max(was.Length, now.Count); i++) { string a = i < was.Length ? was[i] : "-", b = i < now.Count ? now[i] : "-"; bool magnet = a.StartsWith("DI_RaftMagnet") && b.StartsWith("DI_RaftMagnet"); MonsterCheck(a == b || magnet, "loaded: " + b + (a == b ? "" : " (was " + a + ")")); }
			int shown = OreBlock.All.Count(b => b != null && b.Placed && b.Shown); MonsterCheck(shown >= 10, shown + " things stand there with their models");
		}
		/// <summary>What this machine knows: one line, to be compared between two players.</summary>
		static void OreState() { Log("ORES " + string.Join("; ", OreStateLines().Where(x => !x.StartsWith("horn")).ToArray()) + "; nodes " + string.Join(",", OreNode.All.Where(n => { if (n == null) return false; Landmark of = n.GetComponentInParent<Landmark>(); return of == null || of.isSpawned; }).Select(n => { PickupItem_Networked p = n.GetComponentInParent<PickupItem_Networked>(); return (p != null ? p.ObjectIndex.ToString() : "?") + ":" + n.Kind + ":" + n.GetComponent<PickupItem>().yieldHandler.Yield.Count; }).OrderBy(x => x).ToArray()) + "; keys " + string.Join(",", WorldManager.AllLandmarks.Where(x => x != null && x.isSpawned).Select(x => x.name.Split('#')[0] + "=" + WorldRandomizer.SpawnKey(x)).OrderBy(x => x).ToArray())); Log("PASS: rare ores state"); }

		/// <summary>The joined player: everything asked of the host.</summary>
		static IEnumerator OreGuest()
		{
			monsterWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); KeepAlive(me); Transform pivot = PetBody.Pivot; string on = OreWorld.Txt(pivot.InverseTransformPoint(me.transform.position)); Vector3 at = me.transform.position;
			foreach (OreBlock b in OreBlock.All.Where(x => x != null && x.Placed && x.Fuel != null).ToList())
			{
				OreClear(me, b.Fuel.Ore); me.Inventory.AddItem(b.Fuel.Ore, 1); string says, can = b.Offers(me, out says); OreWorld.LastAnswer = ""; OreWorld.Ask("feed", b.Index); for (float t = 0f; t < 4f && (OreWorld.LastAnswer == "" || !b.Works); t += 0.1f) yield return new WaitForSeconds(0.1f);
				MonsterCheck(b.Shown && can == "feed" && OreWorld.LastAnswer == "feed yes" && b.Works && me.Inventory.GetItemCount(b.Fuel.Ore) == 0, "guest: " + b.Item + " fed: " + can + ", " + OreWorld.LastAnswer + ", works " + b.Works + ", ore left " + me.Inventory.GetItemCount(b.Fuel.Ore));
			}
			OreBlock anvil = OreBlock.All.FirstOrDefault(b => b != null && b.Item == "DI_RepairAnvil"); if (anvil != null) { me.Inventory.Clear(); GrHold(me, "Hook_Titanium"); yield return new WaitForSeconds(0.4f); me.Inventory.GetSelectedHotbarItem().Uses = 5; me.Inventory.AddItem("Scrap", 3); me.Inventory.AddItem("MetalIngot", 1); OreWorld.Ask("repair", anvil.Index); yield return new WaitForSeconds(1.5f); ItemInstance h = me.Inventory.GetSelectedHotbarItem(); MonsterCheck(h != null && h.Uses == h.baseItem.MaxUses && me.Inventory.GetItemCount("Scrap") == 0, "guest: repaired, " + (h != null ? h.Uses : -1)); }
			foreach (string[] q in new[] { new[] { "DI_PearlHorn", "horn", on }, new[] { "DI_AmberBell", "bell", on }, new[] { "DI_MoonFlare", "flare", OreWorld.Txt(at + Vector3.up) + ";1,2,1" }, new[] { "DI_MoonBuoy", "buoy", OreWorld.Txt(at + new Vector3(20f, -at.y, 0f)) } })
			{
				me.Inventory.Clear(); GrHold(me, q[0]); yield return new WaitForSeconds(0.5f); int uses = me.Inventory.GetSelectedHotbarItem().Uses, max = RareOres.Find(q[0]).Uses; OreWorld.LastAnswer = ""; OreWorld.Ask(q[1], 0, q[2]); for (float t = 0f; t < 4f && OreWorld.LastAnswer == ""; t += 0.1f) yield return new WaitForSeconds(0.1f); yield return new WaitForSeconds(0.3f); int n = me.Inventory.GetItemCount(q[0]), left = n > 0 ? me.Inventory.GetSelectedHotbarItem().Uses : 0;
				// (beside an island the horn says no and is not worn by it: as it should be)
				if (q[1] == "horn" && OreWorld.LastAnswer == "horn no" && OreWorld.LastSaid.Contains("near land")) { MonsterCheck(SeaVisitors.LandNear(0f) != null && n == 1 && left == uses, "guest: horn near land: no, " + n + " left, uses " + uses + " -> " + left); continue; }
				MonsterCheck(OreWorld.LastAnswer == q[1] + " yes" && (max > 1 ? n == 1 && left == uses - 1 : n == 0), "guest: " + q[1] + ": " + OreWorld.LastAnswer + ", " + n + " left, uses " + uses + " -> " + left + (OreWorld.LastSaid.Length > 0 ? " (" + OreWorld.LastSaid + ")" : ""));
			}
			MonsterCheck(OreWorld.Buoys.Count > 0 && OreFlare.All.Count == 1, "guest: sees " + OreWorld.Buoys.Count + " buoy(s), " + OreFlare.All.Count + " flare(s)"); foreach (string n in new[] { OreWorn.Necklace, OreWorn.Bracelet }) MonsterCheck(GrWear(me, n, true), "guest: wears " + n); yield return new WaitForSeconds(3f);
			if (monsterWrong.Count == 0) Log("PASS: rare ores guest"); else Fail("rare ores guest: " + string.Join("; ", monsterWrong.ToArray()));
		}

		static int OreHealth(Block b) { return b != null ? Traverse.Create(b).Field("health").GetValue<int>() : -1; }
		/// <summary>The real shark bites: into a floor with spikes beside it.</summary>
		static IEnumerator OreShark(Network_Player me)
		{
			AI_StateMachine_Shark s = null; for (float t = 0f; t < 40f && s == null; t += 0.5f) { s = UnityEngine.Object.FindObjectsOfType<AI_StateMachine_Shark>().FirstOrDefault(x => x.networkBehaviour != null && x.networkBehaviour.networkEntity != null && !x.networkBehaviour.networkEntity.IsDead); yield return new WaitForSeconds(0.5f); } if (s == null) { Log("  (no shark: skipped)"); MonsterCheck(false, "no shark came"); yield break; }
			Block spikes = BlockCreator.GetPlacedBlocks().FirstOrDefault(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "DI_SharkSpikes"); if (spikes == null) { MonsterCheck(false, "place the things first (CIOres place shark)"); yield break; } OreWorld.Thing th = OreWorld.Of(spikes.ObjectIndex); th.Left = 4f; float reach = s.SearchBlockInterval; OreWorld.Thing fig = OreWorld.Things.FirstOrDefault(t => t.Item == "DI_RaftFigurehead"); float figLeft = fig != null ? fig.Left : 0f; if (fig != null) { fig.Left = 0f; yield return null; float plain = s.SearchBlockInterval; fig.Left = figLeft; MonsterCheck(Mathf.Abs(reach - 2f * plain) < 0.1f, "figurehead: " + reach.ToString("F0") + " s between bites, " + plain.ToString("F0") + " without"); }
			AI_State_Attack_Block_Shark bite = s.GetComponentsInChildren<AI_State_Attack_Block_Shark>(true).FirstOrDefault(); if (bite == null) bite = Resources.FindObjectsOfTypeAll<AI_State_Attack_Block_Shark>().FirstOrDefault(x => x.gameObject.scene.IsValid()); Block floor = StormSeas.Foundations().OrderBy(b => (b.transform.position - spikes.transform.position).sqrMagnitude).First(); Network_Entity e = s.networkBehaviour.networkEntity; float h0 = e.stat_health.Value; int n = OreSharks.Stopped; float hp = OreHealth(floor);
			AccessTools.Method(typeof(AI_State_Attack_Block_Shark), "InitiateAttackOnBlock").Invoke(bite, new object[] { floor }); s.ChangeState(bite); yield return new WaitForSeconds(2f); MonsterCheck(OreSharks.Stopped == n + 1 && th.Left == 3f && e.stat_health.Value < h0 - 10f && !(s.currentState is AI_State_Attack_Block_Shark), "spikes: " + (OreSharks.Stopped - n) + " bite stopped, " + th.Left + " left, the shark lost " + (h0 - e.stat_health.Value).ToString("F0") + ", it now does " + (s.currentState != null ? s.currentState.GetType().Name : "nothing") + ", the floor " + hp + " -> " + (OreHealth(floor)));
		}

		/// <summary>Every island of Raft that is up: which lumps are ore, and one of each kind taken to the end.</summary>
		static IEnumerator OreFindsHere(Network_Player me)
		{
			yield return new WaitForSeconds(2f); int islands = 0, with = 0, odd = 0; bool looked = false; foreach (Landmark l in WorldManager.AllLandmarks) { if (l == null || !l.isSpawned || !l.gameObject.activeInHierarchy) continue; islands++; OreNode[] here = l.GetComponentsInChildren<OreNode>(true); if (here.Length > 0) with++; if (here.Length > 2) odd++; Log("  " + l.name + ": " + here.Length + " (" + string.Join(", ", here.Select(n => OreFinds.ItemOf(n.Kind) + " at " + n.transform.position.y.ToString("F0") + " m").ToArray()) + ")"); }
			MonsterCheck(odd == 0, islands + " islands of Raft are up, " + with + " with ore, none with more than two"); foreach (IGrouping<int, OreNode> g in OreNode.All.Where(n => n != null && n.gameObject.activeInHierarchy).GroupBy(n => n.Kind).ToList())
			{
				OreNode n = g.First(); PickupItem p = n.GetComponent<PickupItem>(); string item = OreFinds.ItemOf(n.Kind); PlayerMove.To(me, n.transform.position + Vector3.up * 2f, ControllerType.Water); KeepAlive(me); for (float t = 0f; t < 8f && !n.Shown; t += 0.2f) yield return new WaitForSeconds(0.2f); me.Inventory.Clear(); int all = p.yieldHandler.Yield.Count, first = p.yieldHandler.Yield.Count(c => c != null && c.item != null && c.item.UniqueName == item); string name = p.PickupName;
				me.Inventory.Clear(); GrHold(me, "Hook_Titanium"); int own = n.Kind;
				if (!looked)
				{
					looked = true; MeshRenderer[] green = UnityEngine.Object.FindObjectsOfType<MeshRenderer>().Where(r => r.enabled && !r.transform.IsChildOf(n.transform) && (r.bounds.center - n.transform.position).magnitude < 2.6f && r.bounds.size.magnitude < 4f).ToArray(); foreach (MeshRenderer r in green) r.enabled = false;
					for (int k = 0; k < 5; k++) { n.TryLook(k); for (float t = 0f; t < 6f && !n.Shown; t += 0.1f) yield return new WaitForSeconds(0.1f); yield return CameraShot(n.transform.position + new Vector3(1.15f, 0.95f, 1.15f), n.transform.position + Vector3.up * 0.25f, "ore_node_" + k); }
					foreach (MeshRenderer r in green) if (r != null) r.enabled = true; n.TryLook(own); yield return new WaitForSeconds(0.6f);
				} PickupChanneling ch = n.GetComponentInChildren<PickupChanneling>(true); for (int k = 0; k < all && p != null && p.yieldHandler.Yield.Count > 0; k++) { if (ch != null) AccessTools.Method(typeof(PickupChanneling), "RemoveYield").Invoke(ch, new object[] { me }); else { me.PickupScript.PickupItemByType(p, true); break; } yield return null; }
				yield return new WaitForSeconds(0.5f); MonsterCheck(n == null || first > 0 && me.Inventory.GetItemCount(item) == first, name + ": gave " + me.Inventory.GetItemCount(item) + " " + item + " (of " + first + ", " + all + " in all)");
			}
			KeepAlive(me); OnRaftCommand();
		}

		/// <summary>The lumps of the built island that is up (in a play: ores &lt;name&gt;): two, each shown, on the ground, with water over it a player can come through, a picture of each, and each gives its ore to the hook.</summary>
		static void OptionsOn(bool none) { var set = new HashSet<string>(WorldOptions.Current); if (none) set.Add(WorldOptions.NoOres); else set.Remove(WorldOptions.NoOres); WorldOptions.Set(set); }
		/// <summary>Pictures: the emerald window between two of Raft's walls, and the obsidian arrow next to a titanium one, in the bow and as it flies.</summary>
		static IEnumerator OreShots(Network_Player me)
		{
			OnRaftCommand(); AzureSkyHour(11f); yield return new WaitForSeconds(1f); List<Block> floors = StormSeas.Foundations(); if (floors.Count == 0) { MonsterCheck(false, "the raft has no foundation"); yield break; }
			Vector3 o = floors[0].transform.localPosition; float top = HeadStart.FoundationTop(floors[0], UnityEngine.Object.FindObjectOfType<Raft>()); Vector2Int from = TrophyDeck(new HashSet<Vector2Int>(floors.Select(b => StormSeas.CellOf(b.transform.localPosition, o)))); Item_Base floor = ItemManager.GetItemByName("Block_Foundation"); Transform pivot = PetBody.Pivot;
			for (int z = 0; z < 2; z++) for (int x = 0; x < 3; x++) try { me.BlockCreator.CreateBlockCheat(floor, o + new Vector3((from.x + x) * HeadStart.Cell, 0f, (from.y + z) * HeadStart.Cell), Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (a foundation: " + e.Message + ")"); }
			yield return new WaitForSeconds(0.5f); var walls = new List<Block>(); string[] what = { "Block_Wall_Wood", "DI_EmeraldWindow", "Block_Wall_Window_Tier3" };
			for (int x = 0; x < 3; x++) { Block b = null; try { b = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName(what[x]), new Vector3(o.x + (from.x + x) * HeadStart.Cell, top, o.z + (from.y + 0.5f) * HeadStart.Cell), Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (" + what[x] + ": " + e.Message + ")"); } MonsterCheck(b != null, what[x] + " put up in the wall"); if (b != null) walls.Add(b); }
			yield return new WaitForSeconds(2f); if (walls.Count == 3) { Vector3 mid = walls[1].transform.position + Vector3.up * 1.1f; foreach (string side in new[] { "front", "back" }) { Vector3 on = me.transform.position; pictureRides = me.transform; yield return PlayPicture("ore_wall_" + side, mid - on + pivot.forward * (side == "front" ? 4.2f : -4.2f) + pivot.right * 1.4f + Vector3.up * 0.6f, mid - on, 0f); pictureRides = null; } }
			me.Inventory.Clear(); GrHold(me, "Bow"); me.Inventory.AddItem("DI_ObsidianArrow", 5); yield return new WaitForSeconds(1.5f); ThrowableComponent t = me.GetComponentsInChildren<ThrowableComponent>(false).FirstOrDefault(); if (t == null) { MonsterCheck(false, "no bow in the hand"); yield break; }
			var list = Traverse.Create(Traverse.Create(t).Field("throwablePrefabs").GetValue<ItemObjectEnabler>()).Field("itemConnections").GetValue<ItemModelConnection[]>(); var shown = new List<GameObject>(); Vector3 at = me.transform.position + pivot.forward * 1.5f + Vector3.up * 4f;
			foreach (string n in new[] { "DI_ObsidianArrow", "Arrow_Titanium" })
			{
				ItemModelConnection k = list.FirstOrDefault(x => x.item != null && x.item.UniqueName == n); MonsterCheck(k != null && k.model != null, n + " is one of the bow's arrows"); if (k == null || k.model == null) continue;
				GameObject g = UnityEngine.Object.Instantiate(k.model, at + pivot.right * 0.25f * shown.Count, Quaternion.LookRotation(pivot.right)); foreach (MonoBehaviour m in g.GetComponentsInChildren<MonoBehaviour>(true)) if (!(m is GearPart)) m.enabled = false; foreach (Rigidbody r in g.GetComponentsInChildren<Rigidbody>(true)) r.isKinematic = true; g.SetActive(true); g.transform.position = at + Vector3.up * 0.25f * shown.Count; shown.Add(g);
				Renderer[] rs = g.GetComponentsInChildren<Renderer>(false).Where(x => x.enabled).ToArray(); MonsterCheck(rs.Length > 0, n + " flies as " + string.Join(",", rs.Select(x => x.name).ToArray()));
			}
			yield return new WaitForSeconds(3f); if (shown.Count > 0) { GearPart part = shown[0].GetComponentInChildren<GearPart>(false); OreArrow back = shown[0].GetComponentInChildren<OreArrow>(true); MonsterCheck(part != null && part.Shown, "the obsidian arrow that flies has its model (" + (part == null ? "no part" : part.Model ?? "no name") + ")"); MonsterCheck(back != null && back.Kept != null, "the arrow gives itself back when it is picked up"); }
			foreach (GameObject g in shown) foreach (Renderer r in g.GetComponentsInChildren<Renderer>(false)) Log("  " + g.name + " " + r.name + " " + r.GetType().Name + (r.enabled ? "" : " off") + " " + r.bounds.size.ToString("F2") + " at " + (r.bounds.center - at).ToString("F2"));
			if (shown.Count > 0) { Vector3 on = me.transform.position; pictureRides = me.transform; yield return PlayPicture("ore_arrows", at - on + pivot.forward * 1.1f + Vector3.up * 0.3f, at - on + Vector3.up * 0.12f, 0f); pictureRides = null; }
			Log("  arrows of Raft: " + OreHand.ArrowBox); Func<GameObject, Bounds> size = g => { Bounds b = new Bounds(); bool any = false; foreach (Renderer r in g.GetComponentsInChildren<Renderer>(false)) if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)) { if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } } return b; };
			if (shown.Count == 2) { Bounds a = size(shown[0]), b = size(shown[1]); MonsterCheck((a.center - (b.center - Vector3.up * 0.25f)).magnitude < 0.06f && Mathf.Abs(a.size.x - b.size.x) < 0.12f && a.size.y < 0.15f && a.size.z < 0.15f, "the flying arrow lies as Raft's: " + a.size.ToString("F2") + ", Raft's " + b.size.ToString("F2")); }
			// (and the one on the string: both models shown in turn)
			var held = Traverse.Create(Traverse.Create(t).Field("throwableModelEnabler").GetValue<ItemObjectEnabler>()).Field("itemConnections").GetValue<ItemModelConnection[]>(); var sizes = new List<Bounds>(); var on2 = new List<GameObject>(); foreach (ItemModelConnection k in held) if (k != null && k.model != null && k.model.activeSelf) { on2.Add(k.model); k.model.SetActive(false); }
			foreach (string n in new[] { "DI_ObsidianArrow", "Arrow_Titanium" })
			{
				ItemModelConnection k = held.FirstOrDefault(x => x.item != null && x.item.UniqueName == n); if (k == null || k.model == null) { MonsterCheck(false, n + " has no model on the string"); continue; } k.model.SetActive(true); for (float w = 0f; w < 4f && k.model.GetComponentsInChildren<GearPart>(false).Any(x => !x.Shown); w += 0.25f) yield return new WaitForSeconds(0.25f); yield return new WaitForSeconds(0.3f);
				Bounds b = size(k.model); Vector3 body = me.transform.InverseTransformPoint(b.center); sizes.Add(new Bounds(body, b.size)); Vector3 hand = b.center; yield return CameraShot(hand + me.transform.forward * 1.1f + me.transform.right * 0.5f + Vector3.up * 0.25f, hand, "ore_string_" + (n == "Arrow_Titanium" ? "raft" : "ours"), true); k.model.SetActive(false);
			}
			foreach (GameObject g in on2) g.SetActive(true); if (sizes.Count == 2) MonsterCheck((sizes[0].center - sizes[1].center).magnitude < 0.1f && Mathf.Abs(sizes[0].size.magnitude - sizes[1].size.magnitude) < 0.2f, "the arrow on the string lies as Raft's: " + sizes[0].size.ToString("F2") + " at " + sizes[0].center.ToString("F2") + ", Raft's " + sizes[1].size.ToString("F2") + " at " + sizes[1].center.ToString("F2"));
			foreach (GameObject g in shown) UnityEngine.Object.Destroy(g); me.Inventory.Clear();
		}

		static IEnumerator OreIsle(Network_Player me, string name)
		{
			OreNode[] here = OreNode.All.Where(n => n != null && n.gameObject.activeInHierarchy && n.Asked).ToArray(); int asked = here.Length; MonsterCheck(asked >= 2, name + ": " + asked + " lumps asked for by the island"); int at = 0;
			// ("No rare ores": both are what Raft made them again, and ore once more without it)
			OptionsOn(true); for (float t = 0f; t < 6f && OreNode.All.Any(n => n != null && n.gameObject.activeInHierarchy); t += 0.25f) yield return new WaitForSeconds(0.25f); MonsterCheck(!OreNode.All.Any(n => n != null && n.gameObject.activeInHierarchy), name + ": no ore with 'No rare ores'");
			OptionsOn(false); for (float t = 0f; t < 6f && OreNode.All.Count(n => n != null && n.gameObject.activeInHierarchy && n.Asked) < asked; t += 0.25f) yield return new WaitForSeconds(0.25f); here = OreNode.All.Where(n => n != null && n.gameObject.activeInHierarchy && n.Asked).ToArray(); MonsterCheck(here.Length == asked, name + ": " + here.Length + " lumps again without it");
			foreach (OreNode n in here)
			{
				at++; string ore = OreFinds.ItemOf(n.Kind); PickupItem p = n.GetComponent<PickupItem>(); PlayerMove.To(me, n.transform.position + Vector3.up * 2.2f, ControllerType.Water); KeepAlive(me); for (float t = 0f; t < 10f && !n.Shown; t += 0.2f) yield return new WaitForSeconds(0.2f);
				Transform look = n.transform.Find("CI_OreNode"); MonsterCheck(look != null, name + " lump " + at + ": " + ore + " shown"); if (look == null) continue; Vector3 c = look.position; Func<RaycastHit, bool> other = h => !h.collider.transform.IsChildOf(n.transform) && !h.collider.transform.IsChildOf(me.transform) && h.collider.GetComponentInParent<Network_Entity>() == null;
				RaycastHit[] under = Physics.RaycastAll(c + Vector3.up * 0.3f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).Where(other).OrderBy(h => h.distance).ToArray(); float gap = under.Length > 0 ? under[0].distance - 0.3f : 9f; RaycastHit[] over = Physics.SphereCastAll(c + Vector3.up * 0.9f, 0.35f, Vector3.up, 3f, ~0, QueryTriggerInteraction.Ignore).Where(other).ToArray();
				MonsterCheck(gap > -0.15f && gap < 0.12f, name + " lump " + at + ": " + gap.ToString("F2") + " m over " + (under.Length > 0 ? under[0].collider.name : "nothing")); MonsterCheck(over.Length == 0, name + " lump " + at + ": open water over it" + (over.Length > 0 ? ", not: " + over[0].collider.name : "")); MonsterCheck(c.y < -1f, name + " lump " + at + ": " + (-c.y).ToString("F1") + " m down");
				Vector3 eye = c + new Vector3(1.6f, 1.2f, 1.6f); for (int k = 0; k < 8; k++) { Vector3 e = c + Quaternion.Euler(0f, 45f * k + 20f, 0f) * new Vector3(0f, 1.2f, 2.1f); if (Physics.OverlapSphere(e, 0.35f, ~0, QueryTriggerInteraction.Ignore).Length == 0 && !Physics.RaycastAll(e, c + Vector3.up * 0.3f - e, 2f, ~0, QueryTriggerInteraction.Ignore).Any(other)) { eye = e; break; } }
				yield return CameraShot(eye, c + Vector3.up * 0.2f, "lump_" + name + "_" + at); me.Inventory.Clear(); GrHold(me, "Hook_Titanium"); int all = p.yieldHandler.Yield.Count; PickupChanneling ch = n.GetComponentInChildren<PickupChanneling>(true); string kinds = string.Join(",", p.yieldHandler.Yield.Select(y => y != null && y.item != null ? y.item.UniqueName : "-").ToArray()); Log("  " + name + " lump " + at + ": " + all + " to give (" + kinds + "), " + (ch != null ? "hooked up piece by piece" : "taken whole") + ", canBePickedUp " + p.canBePickedUp);
				for (int k = 0; k < all && p != null && p.yieldHandler.Yield.Count > 0; k++) { if (ch != null) AccessTools.Method(typeof(PickupChanneling), "RemoveYield").Invoke(ch, new object[] { me }); else { me.PickupScript.PickupItemByType(p, true); break; } yield return null; }
				yield return new WaitForSeconds(0.4f); MonsterCheck(me.Inventory.GetItemCount(ore) > 0, name + " lump " + at + " gave " + me.Inventory.GetItemCount(ore) + " " + ore);
			}
			KeepAlive(me);
		}

		static void OreClams(Network_Player me)
		{
			// (the hash behind the islands' lumps is even, and the pearls' and barrels' luck is asked with their names)
			var k = new int[5]; for (uint i = 1; i <= 4000; i++) k[OreFinds.KindOf(i)]++; MonsterCheck(k.All(x => x > 100), "kinds of 4000 lumps: " + string.Join(", ", k.Select((x, i) => OreFinds.ItemOf(i) + " " + x).ToArray()));
			OreFinds.TestLuck = true; try { foreach (string[] t in new[] { new[] { "Pickup_Landmark_GiantClam", RareOres.Pearl }, new[] { "Pickup_Floating_Barrel(Clone)", RareOres.Amber } }) { me.Inventory.Clear(); var go = new GameObject(t[0]); go.SetActive(false); PickupItem p = go.AddComponent<PickupItem>(); OreFinds.PickedUp(me, p); int n = me.Inventory.GetItemCount(t[1]); UnityEngine.Object.Destroy(go); MonsterCheck(n == 1, t[0] + " gave " + n + " " + t[1]); } } finally { OreFinds.TestLuck = false; } me.Inventory.Clear();
		}
	}
}
