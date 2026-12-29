using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using HMLLibrary;
using RaftModLoader;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>
	/// Dev tests of the deep-sea tools (OreTools) and of Raft's crafting menu with everything the mod adds to it (12-29).
	/// CIOreTools: each tool in the hand or on the body has its own look and is as much better than Raft's as meant.
	/// CICraftMenu [upgrades]: every recipe learned, each category opened: all rows can be reached, nothing lies over the
	/// inventory or off the screen, the longest description fits; pictures shot_craft_&lt;category&gt;_&lt;top|end&gt;.png.
	/// </summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIOreTools", docs: "Dev, world (host, test world): the eleven deep-sea tools - look, strength against Raft's own, extra wood and wool, the shovel's glow, the detector's words")]
		public static void OreToolsCommand(string[] args) { StartTest(OreToolsRoutine()); }

		static T HeldPart<T>(Network_Player me) where T : Component { return me.GetComponentsInChildren<T>(false).FirstOrDefault(); }
		static float Num(object o, string field) { object v = o != null ? Traverse.Create(o).Field(field).GetValue() : null; return v == null ? -1f : Convert.ToSingle(v); }

		static IEnumerator OreToolsRoutine()
		{
			if (!CvInTestWorld("ore tools") || !Raft_Network.IsHost) { Fail("ore tools: host, in a test world"); yield break; }
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer();
			var got = new Dictionary<string, float>(); Action<string, float> put = (k, v) => got[k] = v;
			foreach (string pair in new[] { "Hook_Titanium " + OreTools.Hook, "Axe_Titanium " + OreTools.Axe, "Machete " + OreTools.Machete, "FishingRod_Metal " + OreTools.Rod, "MetalDetector " + OreTools.Detector, "Shovel " + OreTools.Shovel, "Shear " + OreTools.Shears, "NetGun " + OreTools.NetLauncher })
				foreach (string item in pair.Split(' '))
				{
					me.Inventory.Clear(); Item_Base i = ItemManager.GetItemByName(item); if (i == null) { MonsterCheck(false, "no " + item); continue; } GrHold(me, item); yield return new WaitForSeconds(1.2f);
					Hook hook = HeldPart<Hook>(me); if (hook != null) { put(item + " pull", hook.pullSpeed); put(item + " gather", hook.gatherTime); } Axe axe = HeldPart<Axe>(me); if (axe != null) put(item + " chop", axe.chopBlockTime);
					MeleeWeapon w = HeldPart<MeleeWeapon>(me); if (w != null) put(item + " damage", Num(w, "damage")); FishingRod rod = HeldPart<FishingRod>(me); if (rod != null && rod.bobber != null) { Interval_Float f = Traverse.Create(rod.bobber).Field("waitTime").GetValue<Interval_Float>(); if (f != null) put(item + " bite", f.maxValue); }
					MetalDetector det = HeldPart<MetalDetector>(me); if (det != null) put(item + " beep", Num(det, "searchCooldown")); ThrowableComponent_NetGun gun = HeldPart<ThrowableComponent_NetGun>(me); if (gun != null) { put(item + " throw", Traverse.Create(gun).Field("throwForce").GetValue<Vector3>().magnitude); put(item + " reload", Num(gun, "reloadDuration")); }
					put(item + " uses", i.MaxUses);
					if (item.StartsWith("DI_"))
					{
						Upgrade u = RareOres.Find(item); string model = UpgradeSculptSpecs.All.ContainsKey(item) ? UpgradeSculptSpecs.All[item].Split(':')[0].TrimEnd('+') : "none"; Renderer mine = null;
						for (float t = 0f; t < 8f && mine == null; t += 0.25f) { mine = me.GetComponentsInChildren<Renderer>(false).FirstOrDefault(r => r.enabled && (r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null) is Mesh && OreMeshName(r).Contains(model)); if (mine == null) yield return new WaitForSeconds(0.25f); }
						MonsterCheck(mine != null, item + " in the hand looks like " + model + (mine != null ? " (" + mine.name + ")" : "; shown: " + string.Join(", ", me.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).Select(OreMeshName).Distinct().Take(8).ToArray())));
					}
				}
			Log("  " + string.Join("; ", got.Select(k => k.Key + " " + k.Value.ToString("0.##", Inv)).ToArray()));
			Action<string, string, string, float> times = (mine, raft, what, want) => { float a, b; bool ok = got.TryGetValue(mine + " " + what, out a) & got.TryGetValue(raft + " " + what, out b); MonsterCheck(ok && b > 0f && Mathf.Abs(a / b - want) < 0.06f * want + 0.02f, mine + " " + what + (ok ? " x" + (a / b).ToString("0.##", Inv) + " of Raft's (meant " + want.ToString("0.##", Inv) + ")" : " not measured")); };
			times(OreTools.Hook, "Hook_Titanium", "pull", OreTools.PullFactor); times(OreTools.Hook, "Hook_Titanium", "gather", OreTools.GatherFactor); times(OreTools.Hook, "Hook_Titanium", "uses", 3f); times(OreTools.Axe, "Axe_Titanium", "chop", OreTools.ChopFactor); times(OreTools.Axe, "Axe_Titanium", "uses", 3f);
			times(OreTools.Machete, "Machete", "damage", OreTools.DamageFactor); times(OreTools.Machete, "Machete", "uses", 0.6f); times(OreTools.Rod, "FishingRod_Metal", "bite", OreTools.BiteFactor); times(OreTools.Detector, "MetalDetector", "beep", OreTools.BeepFactor);
			times(OreTools.NetLauncher, "NetGun", "throw", OreTools.ThrowFactor); times(OreTools.NetLauncher, "NetGun", "reload", OreTools.ReloadFactor); foreach (string p in new[] { "Shovel " + OreTools.Shovel, "Shear " + OreTools.Shears, "NetGun " + OreTools.NetLauncher, "FishingRod_Metal " + OreTools.Rod, "MetalDetector " + OreTools.Detector }) times(p.Split(' ')[1], p.Split(' ')[0], "uses", 2f);
			// (worn)
			foreach (string pair in new[] { "Flipper " + OreTools.Flippers, "OxygenBottle " + OreTools.Tank, "HeadLight " + OreTools.HeadLight })
				foreach (string item in pair.Split(' '))
				{
					me.Inventory.Clear(); Item_Base i = ItemManager.GetItemByName(item); if (i == null) { MonsterCheck(false, "no " + item); continue; }
					if (!GrWear(me, item, true)) { MonsterCheck(false, "couldn't put on " + item); continue; } Slot_Equip free = OreSlots(me).First(s => !s.IsEmpty && s.itemInstance.UniqueName == item); yield return new WaitForSeconds(1.5f);
					Equipment e = me.GetComponentsInChildren<Equipment>(true).FirstOrDefault(x => x.equipableItem != null && x.equipableItem.UniqueIndex == i.UniqueIndex); if (e == null) { MonsterCheck(false, item + " isn't worn"); continue; }
					if (item.EndsWith("Flipper") || item == OreTools.Flippers) put(item + " swim", Num(e, "swimSpeedMultiplier")); if (item == "OxygenBottle" || item == OreTools.Tank) put(item + " air", Num(e, "oxygenLostMultiplier")); Light l = e is Equipment_HeadLight ? Traverse.Create(e).Field("lightSourceLight").GetValue<Light>() : null; if (l != null) { put(item + " light", l.range); put(item + " blue", l.color.b - l.color.r); }
					if (item == OreTools.HeadLight)
					{
						foreach (bool night in new[] { false, true }) { NightDanger.TestNight = night; int before = free.itemInstance.Uses; yield return new WaitForSeconds(6f); int lost = before - (free.HasValidItemInstance() ? free.itemInstance.Uses : 0); MonsterCheck(night ? lost > 0 : lost == 0, "the moonstone head light by " + (night ? "night" : "day") + " wears out by " + lost); }
						NightDanger.TestNight = null;
					}
					GrWear(me, item, false); yield return new WaitForSeconds(0.4f);
				}
			float f0, f1; MonsterCheck(got.TryGetValue("Flipper swim", out f0) & got.TryGetValue(OreTools.Flippers + " swim", out f1) && Mathf.Abs((f1 - 1f) / Mathf.Max(0.01f, f0 - 1f) - OreTools.SwimFactor) < 0.1f, "flippers: speed x" + f0.ToString("0.##", Inv) + ", pearl flippers x" + (got.TryGetValue(OreTools.Flippers + " swim", out f1) ? f1 : 0f).ToString("0.##", Inv)); times(OreTools.Tank, "OxygenBottle", "air", OreTools.AirFactor); times(OreTools.HeadLight, "HeadLight", "light", OreTools.LightRange); MonsterCheck(got.TryGetValue(OreTools.HeadLight + " blue", out f0) && f0 > 0.15f, "the moonstone's light is pale blue");
			// (every fourth chop, every second shear)
			me.Inventory.Clear(); int wood = OreTools.ExtraWood, wool = OreTools.ExtraWool; Item_Base plank = ItemManager.GetItemByName("Plank"), fleece = ItemManager.GetItemByName("Wool"); for (int k = 0; k < 8; k++) { OreTools.Chopped(plank); OreTools.Sheared(fleece); }
			MonsterCheck(OreTools.ExtraWood - wood == 2 && me.Inventory.GetItemCount("Plank") == 2 && OreTools.ExtraWool - wool == 4 && me.Inventory.GetItemCount("Wool") == 4, "eight chops give 2 more, eight shears 4 more");
			// (a treasure under the ground by the player)
			IslandWorldState.Remove(DirtHoneyIsland); MakeDirtHoneyIsland().Save(IslandSpawner.PathFor(DirtHoneyIsland)); Vector3? near = CustomIslandSpawner.RaftPosition, sea = near.HasValue ? CustomIslandSpawner.FindClearSpot(near.Value, CustomIslandSpawner.LandRadius(DirtHoneyIsland), 450f) : null; if (sea.HasValue) yield return DynamicIslands.instance.SpawnIslandFile(DirtHoneyIsland, sea.Value, true); yield return new WaitForSeconds(1f);
			TreasurePointManager tm = OreTools.Treasures; IslandWorldState.Entry isle = IslandWorldState.Islands.LastOrDefault(x => x.Root != null && x.HostName == DirtHoneyIsland); PickupItem_Networked lies = isle != null ? isle.Root.GetComponentsInChildren<PickupItem_Networked>(true).FirstOrDefault(x => x.name.Contains("Dirt")) : null;
			if (lies != null) { Vector3 stand = lies.transform.position + new Vector3(3f, 0f, 3f); RaycastHit under; if (Physics.Raycast(stand + Vector3.up * 50f, Vector3.down, out under, 100f, LayerMasks.MASK_GroundMask)) stand = under.point; yield return PutPlayer(me, stand + Vector3.up * 0.3f, false); yield return new WaitForSeconds(1f); MonsterCheck(Mathf.Abs(me.FeetPosition.y - stand.y) < 1.5f, "the player stands on the island (" + (me.FeetPosition.y - stand.y).ToString("0.0", Inv) + " m from the ground)"); }
			if (tm == null || lies == null) MonsterCheck(false, "no island to dig on: manager " + (tm != null) + ", island " + (isle != null)); 
			else
			{
				Vector3 spot = me.FeetPosition + me.transform.forward * 4f; RaycastHit hit; if (Physics.Raycast(spot + Vector3.up * 20f, Vector3.down, out hit, 60f, LayerMasks.MASK_GroundMask)) spot = hit.point; tm.AddTreasurePointNetworked(isle.Root.transform, isle.Root.transform.InverseTransformPoint(spot), 0); yield return new WaitForSeconds(1f);
				TreasurePoint p = BuriedTreasure.AllPoints(tm).OrderBy(x => (x.transform.position - spot).sqrMagnitude).FirstOrDefault(); me.Inventory.Clear(); GrHold(me, OreTools.Shovel); yield return new WaitForSeconds(2.5f); OreGlow g = HeldPart<OreGlow>(me); MonsterCheck(p != null && g != null && g.Shown > 0, "the shovel shows " + (g != null ? g.Shown : -1) + " buried treasure(s)" + (p != null ? ", the chest " + (p.transform.position - spot).magnitude.ToString("0.0", Inv) + " m from where it was put, buried " + p.IsBuried : ""));
				foreach (float hour in new[] { 11f, 23f }) { AzureSkyHour(hour); yield return new WaitForSeconds(1f); yield return CameraShot(spot + (me.transform.position - spot).normalized * 3.2f + Vector3.up * 1.6f, spot + Vector3.up * 0.6f, "ore_glow_" + (hour < 12f ? "day" : "night"), true); } AzureSkyHour(11f);
				me.Inventory.Clear(); GrHold(me, OreTools.Detector); yield return new WaitForSeconds(1.5f); MetalDetector d = HeldPart<MetalDetector>(me); OreFinder finder = HeldPart<OreFinder>(me); string says = "";
				for (float t = 0f; t < 5f && says.Length == 0; t += Time.deltaTime) { if (d != null) Traverse.Create(d).Field("isHoldingUseButton").SetValue(true); yield return new WaitForEndOfFrame(); if (finder != null && finder.Says.Length > 0) says = finder.Says; } MonsterCheck(says.Length > 0, "the detector says \"" + says + "\""); foreach (TreasurePoint x in BuriedTreasure.AllPoints(tm)) Log("  buried: kind " + x.uniqueTreasureIndex + " '" + OreTools.NameOf(x) + "' (" + (x.pickupNetworked != null ? x.pickupNetworked.name : "-") + ")");
				if (p != null) p.RemoveSelf();
			}
			OnRaftCommand(); yield return new WaitForSeconds(1f); IslandWorldState.Remove(DirtHoneyIsland); me.Inventory.Clear(); if (monsterWrong.Count == 0) Log("PASS: ore tools"); else Fail("ore tools: " + string.Join("; ", monsterWrong.ToArray()));
		}
		static List<Slot_Equip> OreSlots(Network_Player p) { return (Traverse.Create(p.Inventory).Field("equipSlots").GetValue() as IEnumerable ?? new object[0]).OfType<Slot_Equip>().ToList(); }
		static string OreMeshName(Renderer r) { var s = r as SkinnedMeshRenderer; Mesh m = s != null ? s.sharedMesh : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null; return (m != null ? m.name : "-") + "|" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"); }

		[ConsoleCommand(name: "CICraftMenu", docs: "Dev, world: Raft's crafting menu with every recipe learned - all rows of each category reachable, nothing over the inventory or off the screen; pictures shot_craft_<category>_<top|end>.png")]
		public static void CraftMenuCommand(string[] args) { StartTest(CraftMenuRoutine(args ?? new string[0])); }

		static Rect OnScreen(RectTransform t) { var c = new Vector3[4]; t.GetWorldCorners(c); Canvas canvas = t.GetComponentInParent<Canvas>(); Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null; Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }
		static string Say(Rect r) { return r.xMin.ToString("0") + ".." + r.xMax.ToString("0") + " x " + r.yMin.ToString("0") + ".." + r.yMax.ToString("0"); }

		static IEnumerator CraftMenuRoutine(string[] args)
		{
			if (!CvInTestWorld("crafting menu")) { Fail("crafting menu: in a test world"); yield break; }
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(); CraftingMenu cm = Resources.FindObjectsOfTypeAll<CraftingMenu>().FirstOrDefault(m => m != null && m.gameObject.scene.IsValid()); CanvasHelper ch = ComponentManager<CanvasHelper>.Value ?? UnityEngine.Object.FindObjectOfType<CanvasHelper>();
			if (cm == null || ch == null) { Fail("no crafting menu"); yield break; } var was = new List<KeyValuePair<Item_Base, bool>>(); foreach (Item_Base i in ItemManager.GetAllItems()) if (i != null && i.settings_recipe != null) { was.Add(new KeyValuePair<Item_Base, bool>(i, i.settings_recipe.Learned)); }
			HashSet<string> options = new HashSet<string>(WorldOptions.Current); if (Raft_Network.IsHost && !WorldOptions.On(WorldOptions.Upgrades)) { WorldOptions.Set(new HashSet<string>(options) { WorldOptions.Upgrades }); yield return new WaitForSeconds(0.5f); }
			Log("  screen " + Screen.width + " x " + Screen.height); me.Inventory.Clear(); foreach (string s in new[] { "Plank", "Rope", "DI_Emerald", "DI_StarIronIngot", "DI_Obsidian" }) me.Inventory.AddItem(s, 8);
			foreach (var k in was) if (!k.Value && !(ExtraUpgrades.CosmeticItems.Any(u => u.Item == k.Key)) && !k.Key.UniqueName.StartsWith("DI_Basket", StringComparison.Ordinal)) k.Key.settings_recipe.Learned = true; ExtraUpgrades.TestAllLearned = true; yield return new WaitForSeconds(0.5f);
			try { ch.OpenMenuCloseOther(MenuType.Inventory, true); } catch (Exception e) { Log("  (menu: " + e.Message + ")"); } yield return new WaitForSeconds(1f);
			var select = AccessTools.Method(typeof(CraftingMenu), "SelectCraftingCategory"); var all = Traverse.Create(cm).Field("allRecipes").GetValue() as IDictionary; var pool = Traverse.Create(cm).Field("recipeMenuItems").GetValue<List<RecipeMenuItem>>(); int most = Traverse.Create(cm).Field("maxItemShown").GetValue<int>(); Rect bag = new Rect(); RectTransform bagArea = CraftBag(me);
			if (bagArea != null) { bag = OnScreen(bagArea); Log("  the inventory (" + bagArea.name + ") " + Say(bag)); }
			foreach (CraftingCategory cat in cm.uiOrder.Distinct())
			{
				if (cat == CraftingCategory.CreativeMode || cat == CraftingCategory.Nothing || cat == CraftingCategory.Hidden || !all.Contains(cat)) continue;
				select.Invoke(cm, new object[] { cat, false }); yield return new WaitForSeconds(0.4f); Canvas.ForceUpdateCanvases(); int want = 0, columns = 0; string widest = "";
				foreach (object row in (IEnumerable)all[cat]) { var list = Traverse.Create(row).Field("recipes").GetValue<List<Item_Base>>(); int n = list.Count(i => i != null && i.settings_recipe.CanCraft); if (n > 0) want++; if (n > 5) Log("    " + n + " in a row: " + string.Join(",", list.Select(i => i.UniqueName).ToArray())); if (n > columns) { columns = n; widest = string.Join(",", list.Where(i => i.settings_recipe.CanCraft).Select(i => i.UniqueName).ToArray()); } }
				List<RecipeMenuItem> rows = pool.Where(r => r != null && r.gameObject.activeInHierarchy).OrderBy(r => r.transform.GetSiblingIndex()).ToList(); Rect view = OnScreen(rows.Count > 0 && rows[0].viewport != null ? rows[0].viewport : cm.scrollViewRect); Rect panel = OnScreen(cm.recipeMenuItemParent); Screenshot(new[] { "craft_" + cat + "_top" }); yield return new WaitForSeconds(0.5f);
				MonsterCheck(rows.Count == want, cat + ": " + rows.Count + " rows shown of " + want + " (up to " + most + " without scrolling, widest row " + columns + ": " + widest + ")");
				MonsterCheck(panel.xMin >= -1f && panel.xMax <= Screen.width + 1f && panel.yMin >= -1f && panel.yMax <= Screen.height + 1f, cat + ": the list is on the screen, " + Say(panel)); if (bagArea != null) MonsterCheck(!panel.Overlaps(bag), cat + ": it doesn't lie over the inventory");
				cm.scrollRect.verticalNormalizedPosition = 0f; yield return new WaitForSeconds(0.3f); Canvas.ForceUpdateCanvases(); if (rows.Count > 0) { Rect last = rows.Select(r => OnScreen((RectTransform)r.transform)).OrderBy(r => r.yMin).First(); MonsterCheck(last.yMin >= view.yMin - 6f && last.yMax <= view.yMax + 6f, cat + ": scrolled to the end the last row is seen, " + Say(last) + " in " + Say(view)); }
				foreach (RecipeMenuItem r in rows)
				{
					Text title = r.GetComponentsInChildren<Text>(false).OrderByDescending(x => x.text.Length).FirstOrDefault(); string says = title != null ? title.text.Trim() : ""; Item_Base first = Traverse.Create(r).Field("m_firstItem").GetValue<Item_Base>(); if (says.Length == 0) MonsterCheck(false, cat + ": the row of " + (first != null ? first.UniqueName : "?") + " has no title");
					if (r.SubItemCount == 1 && first != null) { Upgrade u = OreTools.All.Contains(first.UniqueName) ? RareOres.Find(first.UniqueName) : null; if (u != null) MonsterCheck(false, first.UniqueName + " stands alone, not in the row of " + u.BaseName); }
				}
				foreach (RecipeMenuItem r in rows) foreach (RecipeMenuSubItem sub in r.GetComponentsInChildren<RecipeMenuSubItem>(false)) { Rect s = OnScreen((RectTransform)sub.transform); if (s.xMax > panel.xMax + 3f || s.xMin < panel.xMin - 3f) { MonsterCheck(false, cat + ": a picture sticks out of the list, " + Say(s)); break; } }
				if (rows.Count > most) { Screenshot(new[] { "craft_" + cat + "_end" }); yield return new WaitForSeconds(0.5f); }
			}
			// (the text box, with the longest texts of the mod's things)
			foreach (Item_Base i in ItemManager.GetAllItems().Where(x => x != null && x.UniqueName.StartsWith("DI_") && x.settings_recipe.CanCraft).OrderByDescending(x => (x.settings_Inventory.Description ?? "").Length).Take(1).Concat(OreTools.All.Select(ItemManager.GetItemByName).Where(x => x != null)))
			{
				select.Invoke(cm, new object[] { i.settings_recipe.CraftingCategory, false }); AccessTools.Method(typeof(CraftingMenu), "SelectRecipe").Invoke(cm, new object[] { i, false }); yield return new WaitForSeconds(0.4f); Canvas.ForceUpdateCanvases(); SelectedRecipeBox box = cm.selectedRecipeBox; Rect r = OnScreen((RectTransform)box.transform), text = OnScreen(box.recipeDescription.rectTransform);
				MonsterCheck(r.xMin >= -1f && r.xMax <= Screen.width + 1f && r.yMin >= -1f && r.yMax <= Screen.height + 1f && box.recipeDescription.preferredHeight <= box.recipeDescription.rectTransform.rect.height + 4f, i.UniqueName + ": its box " + Say(r) + ", text " + box.recipeDescription.preferredHeight.ToString("0") + " of " + box.recipeDescription.rectTransform.rect.height.ToString("0") + (box.recipeDescription.verticalOverflow == VerticalWrapMode.Overflow ? " (may run over)" : ""));
				Screenshot(new[] { "craftbox_" + i.UniqueName.Substring(3) }); yield return new WaitForSeconds(0.5f);
			}
			IconsUnique();
			ExtraUpgrades.TestAllLearned = false; WorldOptions.Set(options); foreach (var k in was) if (!k.Value) k.Key.settings_recipe.Learned = false; GupCloseMenu(); me.Inventory.Clear();
			if (monsterWrong.Count == 0) Log("PASS: crafting menu"); else Fail("crafting menu: " + string.Join("; ", monsterWrong.ToArray()));
		}
		/// <summary>No icon of ours is another one again, ours or Raft's, also not in other colours (user 12-29; Raft's own may share).
		/// Blueprints of ours look like Raft's blueprints on purpose.</summary>
		static void IconsUnique()
		{
			var all = new List<KeyValuePair<Item_Base, float[]>>(); foreach (Item_Base i in ItemManager.GetAllItems()) { if (i == null || i.settings_Inventory == null || i.UniqueName.Contains("Blueprint")) continue; float[] f = null; try { f = IconShape(i.settings_Inventory.Sprite); } catch (Exception e) { Log("  (picture of " + i.UniqueName + ": " + e.Message + ")"); } if (f != null) all.Add(new KeyValuePair<Item_Base, float[]>(i, f)); }
			int ours = 0; var same = new List<string>(); for (int n = 0; n < all.Count; n++)
			{
				int a = n; if (!all[a].Key.UniqueName.StartsWith("DI_")) continue; ours++; string like = null; float best = 0f;
				for (int b = 0; b < all.Count; b++) { if (a == b || (b < a && all[b].Key.UniqueName.StartsWith("DI_"))) continue; float k = IconLike(all[a].Value, all[b].Value); if (k > best) { best = k; like = all[b].Key.UniqueName; } }
				// (a picture made for it alone: its file is used by nothing else. The shape is only told, to look at: baskets, trays, raw and cooked)
				string file = all[a].Key.settings_Inventory.Sprite.texture.name; if (!file.EndsWith("_Icon")) same.Add(all[a].Key.UniqueName + " has Raft's picture " + file + " (like " + like + " " + best.ToString("0.00", Inv) + ")"); else if (all.Any(x => x.Key != all[a].Key && x.Key.settings_Inventory.Sprite.texture.name == file)) same.Add(all[a].Key.UniqueName + " shares " + file); if (best > 0.97f) Log("    " + all[a].Key.UniqueName + " looks like " + like + " (" + best.ToString("0.00", Inv) + ")");
			}
			MonsterCheck(ours > 100 && same.Count == 0, "each of our " + ours + " icons is its own, against " + all.Count + (same.Count > 0 ? "; not its own: " + string.Join(", ", same.ToArray()) : ""));
		}
		const int IconN = 32;
		/// <summary>An icon as 32 x 32 brightnesses on nothing, colours left out.</summary>
		static float[] IconShape(Sprite s)
		{
			if (s == null || s.texture == null) return null; Rect r = s.textureRect; var rt = RenderTexture.GetTemporary(IconN, IconN, 0, RenderTextureFormat.ARGB32); RenderTexture was = RenderTexture.active; float w = s.texture.width, h = s.texture.height;
			Graphics.Blit(s.texture, rt, new Vector2(r.width / w, r.height / h), new Vector2(r.x / w, r.y / h)); RenderTexture.active = rt; var t = new Texture2D(IconN, IconN, TextureFormat.ARGB32, false); t.ReadPixels(new Rect(0, 0, IconN, IconN), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
			float[] f = t.GetPixels().Select(c => c.a * (0.35f + 0.65f * (0.3f * c.r + 0.59f * c.g + 0.11f * c.b))).ToArray(); UnityEngine.Object.Destroy(t); return f.Sum() < 3f ? null : f;
		}
		/// <summary>1 = the same picture (also darker or in another colour), 0 = nothing in common.</summary>
		static float IconLike(float[] a, float[] b) { float ab = 0f, aa = 0f, bb = 0f; for (int i = 0; i < a.Length; i++) { ab += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; } return ab / Mathf.Sqrt(aa * bb); }
		/// <summary>The bag's slots on the screen.</summary>
		static RectTransform CraftBag(Network_Player me) { Slot s = me.Inventory.allSlots.FirstOrDefault(x => x != null && x.gameObject.activeInHierarchy && x.GetType() == typeof(Slot)); return s != null ? s.transform.parent as RectTransform : null; }
	}
}
