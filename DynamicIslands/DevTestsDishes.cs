using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;
using Dish = DynamicIslands.Editor.FishDishes.Dish;

namespace DynamicIslands
{
	/// <summary>Tests of the ten fish dishes (FishDishes): the items, cooked in every pot, eaten, the bonus beside Raft's own, Raft's recipes untouched, notes that tell of them, kept in a save.</summary>
	public static partial class DevTests
	{
		static readonly List<string> dishWrong = new List<string>();
		static void DishCheck(bool good, string what) { if (!good) dishWrong.Add(what); Log((good ? "  ok: " : "  WRONG: ") + what); }
		static void DishDone(string what) { FishDishes.Hold = false; if (dishWrong.Count == 0) Log("PASS: fish dishes " + what); else Fail("fish dishes " + what + ": " + string.Join("; ", dishWrong.Take(12).ToArray())); Debug.Log("[dishes] DONE"); }
		/// <summary>Runs a part; an exception in it, however deep, is one thing wrong and the test goes on.</summary>
		static IEnumerator DishPart(string name, IEnumerator part)
		{
			var stack = new Stack<IEnumerator>(); stack.Push(part);
			while (stack.Count > 0)
			{
				object now; IEnumerator top = stack.Peek();
				try { if (!top.MoveNext()) { stack.Pop(); continue; } now = top.Current; }
				catch (Exception e) { Debug.LogException(e); DishCheck(false, name + ": " + (e.InnerException ?? e).Message); while (stack.Count > 0) { IDisposable d = stack.Pop() as IDisposable; if (d != null) d.Dispose(); } yield break; }
				IEnumerator inner = now as IEnumerator; if (inner != null && !(now is CustomYieldInstruction)) stack.Push(inner); else yield return now;
			}
		}

		[ConsoleCommand(name: "CIDishes", docs: "Dev, world 'CI ...' (host): the ten fish dishes, all parts or those named: items (made, own pictures and models; each combination gives the dish from any order), cook (in every cooking pot, taken with clay bowls), eat (each portion's numbers; held in the hand: shot_dish_hand_<name>), bonus (runs down as after Raft's own meal), raft (Raft's recipes with old and new fish still give Raft's meals), note (a note that tells of one: read, known, saved, the journal: shot_dish_page_1 and _2, shot_dish_note), keep (leaves a finished and a cooking pot for a save: then CISave, CILoadWorld, CIDishesLoaded); 'nopics' takes no pictures. Ends with '[dishes] DONE'")]
		public static void DishesCommand(string[] args) { StartTest(DishRoutine(args ?? new string[0])); }
		[ConsoleCommand(name: "CIDishesLoaded", docs: "Dev, after 'CIDishes keep', CISave and CILoadWorld: the finished pot still has its three portions, the other cooks on and gives a captain's steak, the learnt recipes are known. Ends with '[dishes] DONE'")]
		public static void DishesLoadedCommand() { StartTest(DishLoadedRoutine()); }

		static IEnumerator DishRoutine(string[] args)
		{
			dishWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); bool pics = !args.Contains("nopics"); string[] some = args.Where(a => a != "nopics").ToArray();
			if (!CvInTestWorld("fish dishes") || !Raft_Network.IsHost || me == null) { DishCheck(false, "host, in a test world"); DishDone("checked"); yield break; }
			Func<string, bool> part = p => some.Length == 0 || some.Contains(p); yield return EnsureAlive(); KeepAlive(me); AzureSkyHour(12f);
			if (part("items")) yield return DishPart("items", DishItems());
			if (part("raft")) yield return DishPart("raft", DishRaft());
			if (part("cook")) yield return DishPart("cook", DishCook(me, pics));
			if (part("eat")) yield return DishPart("eat", DishEat(me, pics));
			if (part("bonus")) yield return DishPart("bonus", DishBonus(me));
			if (part("note")) yield return DishPart("note", DishNote(me, pics));
			if (part("keep")) yield return DishPart("keep", DishKeep(me));
			DishDone(some.Length == 0 ? "checked" : string.Join(" ", some));
		}

		/// <summary>The recipe Raft's pot would take: the first of its list that these four make.</summary>
		static SO_CookingTable_Recipe DishFind(params Item_Base[] four) { return DishBook().FirstOrDefault(r => r.IsValid && r.RecipeType == CookingRecipeType.CookingPot && r.DoesIngredientsCompleteRecipe(four.ToArray())); }
		static SO_CookingTable_Recipe[] DishBook()
		{
			FieldInfo f = AccessTools.Field(typeof(CookingTable), "allRecipes");
			if (f.GetValue(null) == null) { CookingTable t = Resources.FindObjectsOfTypeAll<CookingTable>().First(); AccessTools.Method(typeof(CookingTable), "RetrieveAllRecipes").Invoke(t, null); }
			return (SO_CookingTable_Recipe[])f.GetValue(null);
		}
		/// <summary>Every way to fill a recipe (each of its parts' things: any mix of what it takes).</summary>
		static List<Item_Base[]> DishWays(IEnumerable<KeyValuePair<Item_Base[], int>> parts)
		{
			var all = new List<List<Item_Base>> { new List<Item_Base>() };
			foreach (var p in parts) { var mixes = new List<List<int>> { new List<int>() }; for (int n = 0; n < p.Value; n++) mixes = mixes.SelectMany(m => Enumerable.Range(m.Count > 0 ? m[m.Count - 1] : 0, p.Key.Length - (m.Count > 0 ? m[m.Count - 1] : 0)).Select(i => m.Concat(new[] { i }).ToList())).ToList(); all = all.SelectMany(a => mixes.Select(m => a.Concat(m.Select(i => p.Key[i])).ToList())).ToList(); }
			return all.Select(a => a.ToArray()).ToList();
		}
		static List<Item_Base[]> DishWays(Dish d) { return DishWays(d.Parts.Select(p => new KeyValuePair<Item_Base[], int>(p.Items.Select(ItemManager.GetItemByName).ToArray(), p.Amount))); }
		static IEnumerable<int[]> DishOrders() { for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++) for (int c = 0; c < 4; c++) if (a != b && b != c && a != c) yield return new[] { a, b, c, 6 - a - b - c }; }
		static string DishNames(Item_Base[] four) { return string.Join(" + ", four.Select(i => i != null ? i.UniqueName : "?").ToArray()); }

		static IEnumerator DishItems()
		{
			DishCheck(FishDishes.Items.Select(u => u.Index).SequenceEqual(Enumerable.Range(29398, 10)) && FishDishes.All.All(d => d.Parts.Sum(p => p.Amount) == 4), "ten, 29398 to 29407, four things each");
			var pictures = new HashSet<string>(); var meshes = new HashSet<Mesh>(); var fish = new HashSet<string>(); SO_CookingTable_Recipe[] book = DishBook();
			foreach (Dish d in FishDishes.All)
			{
				Item_Base it = d.Up.Item; if (it == null || d.Recipe == null) { DishCheck(false, d.Label + ": " + (it == null ? "no item" : "no recipe")); continue; } MonsterLooks.Look look = MonsterLooks.Want(d.Model, true); for (float t = 0f; t < 20f && !look.Ready && !look.Failed; t += Time.deltaTime) yield return null;
				byte[] png = RaftIslands.ModFile(MonsterLooks.Folder + "/" + d.Model + "_i.png"); Sprite s = it.settings_Inventory.Sprite; Item_Base stew = d.Up.Base;
				DishCheck(ItemManager.GetItemByIndex(d.Index) == it && ItemManager.GetItemByName(d.ItemName) == it && ContentCatalog.ItemExists(d.ItemName) && it.settings_Inventory.DisplayName == d.Label && it.settings_Inventory.StackSize == stew.settings_Inventory.StackSize && it.MaxUses == stew.MaxUses
					&& s != null && s.texture.width == 256 && png != null && pictures.Add(Convert.ToBase64String(png)) && look.Mesh != null && look.Mesh.vertexCount > 500 && meshes.Add(look.Mesh) && look.Material != null && book.Count(r => ReferenceEquals(r, d.Recipe)) == 1 && book.Count(r => r.RecipeIndex == d.Index) == 1,
					d.Index + " " + it.settings_Inventory.DisplayName + ", stack " + it.settings_Inventory.StackSize + ", bites " + it.MaxUses + ", own picture and model (" + (look.Mesh != null ? look.Mesh.vertexCount + " points" : "NO MESH") + "), one recipe");
				List<Item_Base[]> ways = DishWays(d); var bad = new List<string>(); int taken = 0; foreach (Item_Base i in ways.SelectMany(w => w)) if (NewFish.RawOf(i.UniqueName) != null) fish.Add(i.UniqueName);
				foreach (Item_Base[] w in ways)
				{
					if (DishFind(w) != d.Recipe) bad.Add(DishNames(w)); SO_CookingTable_Recipe before = book.FirstOrDefault(r => FishDishes.Of(r) == null && r.IsValid && r.RecipeType == CookingRecipeType.CookingPot && r.DoesIngredientsCompleteRecipe(w.ToArray())); if (before != null) { taken++; bad.Add(DishNames(w) + " was " + before.Result.UniqueName); }
				}
				Item_Base[] one = ways[ways.Count / 2]; int orders = DishOrders().Count(o => DishFind(o.Select(i => one[i]).ToArray()) == d.Recipe); Item_Base[] less = one.Take(3).ToArray();
				DishCheck(bad.Count == 0 && orders == 24 && DishFind(less) != d.Recipe, "  " + ways.Count + " ways to make it, none one of Raft's before" + (taken > 0 ? " (" + taken + " WERE)" : "") + "; " + orders + " of 24 orders; not with three things" + (bad.Count > 0 ? "; " + string.Join("; ", bad.Take(4).ToArray()) : "")); yield return null;
			}
			DishCheck(fish.Count == NewFish.Kinds.Length, fish.Count + " of the " + NewFish.Kinds.Length + " new fish go into one");
		}

		/// <summary>Raft's own recipes for the pot, with its fish and with each new one in their place: still Raft's meal.</summary>
		static IEnumerator DishRaft()
		{
			SO_CookingTable_Recipe[] own = DishBook().Where(r => FishDishes.Of(r) == null && r.IsValid && r.RecipeType == CookingRecipeType.CookingPot).ToArray(); int all = 0, mixed = 0; Dish[] none = new Dish[0];
			foreach (SO_CookingTable_Recipe r in own)
			{
				CostMultiple[] cost = Traverse.Create(r).Field("recipeCost").GetValue<CostMultiple[]>(); var bad = new List<string>(); int n = 0;
				foreach (Item_Base[] w in DishWays(cost.Select(c => new KeyValuePair<Item_Base[], int>(c.items.Concat(NewFish.Kinds.Where(k => c.items.Contains(k.Raw.Base)).Select(k => k.Raw.Item)).ToArray(), c.amount))))
				{
					// (what a way of Raft's own list gives without our recipes: an earlier one of Raft's may take it)
					SO_CookingTable_Recipe want = own.FirstOrDefault(x => x.DoesIngredientsCompleteRecipe(w.ToArray())), got = DishFind(w); n++; if (w.Any(i => NewFish.RawOf(i.UniqueName) != null)) mixed++; if (got != want || got == null) bad.Add(DishNames(w) + " gives " + (got != null ? got.Result.UniqueName : "nothing")); if (n % 400 == 0) yield return null;
				}
				all += n; DishCheck(n > 0 && bad.Count == 0, r.Result.UniqueName + ": " + n + " ways" + (bad.Count > 0 ? ", " + bad.Count + " changed: " + string.Join("; ", bad.Take(3).ToArray()) : "")); yield return null;
			}
			DishCheck(own.Length >= 12 && mixed > 100, own.Length + " recipes of Raft's pot, " + all + " ways, " + mixed + " with new fish");
			Item_Base plank = ItemManager.GetItemByName("Raw_Potato"), moon = ItemManager.GetItemByName("DI_Raw_Moonfish"); DishCheck(DishFind(moon, moon, plank, plank) == null || FishDishes.Of(DishFind(moon, moon, plank, plank)) == null, "two moonfish and two potatoes make none of ours");
		}

		static List<Item_Base> DishPots() { return ItemManager.GetAllItems().Where(i => i != null && i.settings_buildable != null && i.settings_buildable.GetBlockPrefabs() != null && i.settings_buildable.GetBlockPrefabs().Any(p => p != null && p.GetComponentsInChildren<CookingTable>(true).Any(t => t.cookingType == CookingRecipeType.CookingPot))).ToList(); }
		static CookingTable_Slot[] DishSlots(CookingTable t) { return Traverse.Create(t).Field("slots").GetValue<CookingTable_Slot[]>(); }
		/// <summary>Four things put in from the bag, in this order of slots, the fire lit, the pot started as Raft starts it.</summary>
		static IEnumerator DishFill(Network_Player me, CookingTable t, Item_Base[] four, int[] order)
		{
			foreach (Item_Base i in four) me.Inventory.AddItem(i.UniqueName, 1); yield return null; CookingTable_Slot[] slots = DishSlots(t); string refused = "";
			for (int i = 0; i < 4; i++) { ItemObjectEnabler e = Traverse.Create(slots[order[i]]).Field("objectEnabler").GetValue<ItemObjectEnabler>(); if (!e.DoesAcceptItem(four[i])) refused += " " + four[i].UniqueName; slots[order[i]].InsertItem(me, new ItemInstance(four[i], 1, four[i].MaxUses, "")); }
			if (refused != "") DishCheck(false, t.name + " doesn't take" + refused); CookingTable_Pot pot = t as CookingTable_Pot; if (pot != null) pot.Fuel.AddFuel(2); yield return null; yield return null;
		}
		static bool DishStart(CookingTable t, out SO_CookingTable_Recipe r) { r = AccessTools.Method(typeof(CookingTable), "GetRecipeFromIngredients").Invoke(t, null) as SO_CookingTable_Recipe; t.CurrentRecipe = r; return (bool)AccessTools.Method(t.GetType(), "StartCooking").Invoke(t, new object[] { r }); }

		static IEnumerator DishCook(Network_Player me, bool pics)
		{
			List<Item_Base> pots = DishPots(); DishCheck(pots.Any(p => p.UniqueName == "Placeable_CookingPot") && pots.Any(p => p.UniqueName == "DI_SteelPot"), pots.Count + " kinds of cooking pots: " + string.Join(", ", pots.Select(p => p.UniqueName).ToArray())); int[][] orders = DishOrders().ToArray(); int x = 0; string[] was = FishDishes.WriteLines().ToArray(); FishDishes.Hold = true;
			foreach (Item_Base p in pots)
			{
				Block b = FishBlock(p.UniqueName, new Vector3(5f * x++, 30f, 0f)); yield return new WaitForSeconds(0.6f); CookingTable t = b != null ? b.GetComponentInChildren<CookingTable>(true) : null; if (t == null) { DishCheck(false, p.UniqueName + " not placed"); continue; } string bowl = Traverse.Create(t).Field("pickupFoodItem").GetValue<Item_Base>().UniqueName;
				for (int i = 0; i < FishDishes.All.Length; i++)
				{
					Dish d = FishDishes.All[i]; FishDishes.Reset(); FishDishes.Hold = true; me.Inventory.Clear(); List<Item_Base[]> ways = DishWays(d); yield return DishFill(me, t, ways[(i * 7 + x) % ways.Count], orders[(i * 5 + x) % 24]);
					if (pics && x == 1) yield return DishShot(b, "dish_pot_" + d.Name); SO_CookingTable_Recipe r; bool on = DishStart(t, out r); for (float w = 0f; w < 6f && DishSlots(t).Any(s => s.HasItem); w += Time.deltaTime) yield return null; bool empty = !DishSlots(t).Any(s => s.HasItem);
					t.CookTimer = d.Cook - 1f; yield return null; bool early = t.Portions > 0; for (float w = 0f; w < 8f && t.Portions == 0; w += Time.deltaTime) yield return null; uint portions = t.Portions; if (pics && i == 0) { yield return new WaitForSeconds(0.8f); yield return DishShot(b, "dish_ready_" + p.UniqueName); }
					me.Inventory.AddItem(bowl, d.Portions + 1); yield return null; int took = 0; while (took < 6 && t.Portions > 0) { AccessTools.Method(typeof(CookingTable), "PickupFood").Invoke(t, new object[] { me }); took++; yield return null; }
					int got = me.Inventory.GetItemCount(d.ItemName), bowls = me.Inventory.GetItemCount(bowl); bool free = t.CurrentRecipe == null && (t.CanStartCooking() || !DishSlots(t).Any(s => s.HasItem));
					DishCheck(on && r == d.Recipe && empty && !early && portions == d.Portions && took == d.Portions && got == d.Portions && bowls == 1 && free && FishDishes.Learnt(d) && FishDishes.Said.Count == 0, p.UniqueName + ": " + d.Label + (r == d.Recipe ? "" : " - gives " + (r != null && r.Result != null ? r.Result.UniqueName : "nothing")) + ", " + portions + " portion(s), " + got + " taken with " + (d.Portions + 1 - bowls) + " " + bowl + (free ? "" : ", the pot isn't free after") + (early ? ", TOO EARLY" : "") + (FishDishes.Learnt(d) ? "" : ", not known after")); KeepAlive(me);
				}
				FishAway(b); yield return new WaitForSeconds(0.3f);
			}
			me.Inventory.Clear(); DishBack(was); FishDishes.Hold = false;
		}
		static void DishBack(string[] lines) { FishDishes.Reset(); foreach (string l in lines) { int eq = l.IndexOf('='); FishDishes.ReadLine(l.Substring(1, eq - 1), l.Substring(eq + 1)); } }
		static IEnumerator DishShot(Block b, string name) { Vector3 at = b.transform.position + b.transform.up * 0.55f; yield return CameraShot(at + b.transform.forward * 0.9f + b.transform.up * 0.75f + b.transform.right * 0.35f, at, name); }

		static Stat DishStat(Network_Player me, string which, bool bonus) { return Traverse.Create(Traverse.Create(Traverse.Create(me.Stats).Field(which).GetValue<object>()).Field(bonus ? "bonusConsumable" : "normalConsumable").GetValue<Stat>()).Field("statTarget").GetValue<Stat>(); }
		/// <summary>Sets a bar at once; a meal still being eaten ends (Raft fills a bar over 20 s, the bonus after hunger itself, and nothing falls meanwhile).</summary>
		static void DishSet(Network_Player me, string which, bool bonus, float v) { DishStat(me, which, bonus).Value = v; Stat_Consumable c = DishBar(me, which, bonus); c.Consuming = false; c.Value = v; }
		static Stat_Consumable DishBar(Network_Player me, string which, bool bonus) { Stat_Bonus_Consumable s = which == "stat_hunger" ? me.Stats.stat_hunger : me.Stats.stat_thirst; return bonus ? s.bonusConsumable : s.normalConsumable; }
		static bool DishEating(Network_Player me) { return new[] { "stat_hunger", "stat_thirst" }.Any(w => DishBar(me, w, false).Consuming || DishBar(me, w, true).Consuming); }
		static float[] DishStats(Network_Player me) { return new[] { DishStat(me, "stat_hunger", false).Value, DishStat(me, "stat_hunger", true).Value, DishStat(me, "stat_thirst", false).Value, DishStat(me, "stat_thirst", true).Value }; }
		static void DishEmpty(Network_Player me) { DishSet(me, "stat_hunger", false, 5f); DishSet(me, "stat_hunger", true, 0f); DishSet(me, "stat_thirst", false, 30f); DishSet(me, "stat_thirst", true, 0f); }

		static IEnumerator DishEat(Network_Player me, bool pics)
		{
			foreach (Dish d in FishDishes.All)
			{
				Item_Base it = d.Up.Item, like = d.Up.Base; ItemInstance_Consumeable c = it.settings_consumeable, raft = like.settings_consumeable; DishEmpty(me); me.Stats.Consume(like); float[] r = DishStats(me); DishEmpty(me); float[] a = DishStats(me); me.Stats.Consume(it); float[] b = DishStats(me);
				DishCheck(c.HungerYield == d.Food && c.BonusHungerYield == d.Bonus && c.ThirstYield == d.Water && c.BonusThirstYield == 0f && !c.IsRaw && c.FoodType == raft.FoodType && Mathf.Abs(b[0] - a[0] - d.Food) < 0.6f && Mathf.Abs(b[1] - a[1] - d.Bonus) < 0.6f && Mathf.Abs(b[2] - a[2] - d.Water) < Mathf.Max(0.3f, d.Water * 0.4f) && Mathf.Abs(b[3] - a[3]) < 0.1f,
					d.Label + ": hunger +" + (b[0] - a[0]).ToString("F1") + ", bonus +" + (b[1] - a[1]).ToString("F1") + ", thirst +" + (b[2] - a[2]).ToString("F1") + " (" + like.UniqueName + " +" + (r[0] - 5f).ToString("F1") + ", +" + r[1].ToString("F1") + ")");
				// held: ours alone, as big as Raft's bowl or plate
				KeepAlive(me); me.Inventory.Clear(); GrHold(me, d.ItemName); for (float t = 0f; t < 12f && !FishSeen(me.transform, d.Model); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(1f);
				GearPart p = me.GetComponentsInChildren<GearPart>(false).FirstOrDefault(g => g.Shown && g.Model == d.Model); Transform hand = p != null ? p.GetComponentsInParent<Transform>(true).FirstOrDefault(x => x.name.EndsWith("_" + d.ItemName, StringComparison.Ordinal)) : null; int seen = hand != null ? hand.GetComponentsInChildren<Renderer>(false).Count(x => x.enabled && !(x is ParticleSystemRenderer)) : 0;
				MeshFilter mine = p != null ? p.GetComponent<MeshFilter>() : null, old = hand != null ? hand.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.GetComponent<GearPart>() == null).OrderByDescending(f => f.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault() : null; float wide = mine != null ? mine.sharedMesh.bounds.size.x * mine.transform.lossyScale.x : 0f, was = old != null ? old.sharedMesh.bounds.size.x * old.transform.lossyScale.x : 0f;
				DishCheck(p != null && seen == 1 && wide > was * 0.85f && wide < was * 1.25f, "  held: " + (p != null ? "seen" : "NOT SEEN") + (seen != 1 ? ", " + seen + " things drawn" : "") + ", " + wide.ToString("F2") + " m wide (Raft's " + was.ToString("F2") + ")"); if (pics) { yield return new WaitForEndOfFrame(); GearEyes("dish_hand_" + d.Name); }
			}
			me.Inventory.Clear(); me.PlayerItemManager.SelectUsable(null); DishEmpty(me); KeepAlive(me);
		}

		/// <summary>
		/// Hunger and thirst fall at Raft's own rate without a meal, and 25 % faster with that option. After a dish and after Raft's own
		/// meal of its kind: hunger stands still, only the bonus runs down, as fast for both; when it is gone, hunger falls.
		/// (All above half: a dog nearby lifts them only below that. Four times as fast: each meal takes Raft 40 s to fill the bars.)
		/// </summary>
		static IEnumerator DishBonus(Network_Player me)
		{
			var fell = new Dictionary<string, float>(); const float secs = 10f; int option = HungerRate.Current; float scale = Time.timeScale; KeepAlive(me);
			try
			{
				Time.timeScale = 4f; float times = GameModeValueManager.GetCurrentGameModeValue().nourishmentVariables.thirstDecrementRateMultiplier;
				foreach (int percent in new[] { 0, 25 })
				{
					HungerRate.Current = percent; DishFull(me, 80f); yield return null; float[] a = DishStats(me); float from = Time.time; yield return new WaitForSeconds(secs); float[] b = DishStats(me); float took = Time.time - from;
					for (int k = 0; k < 2; k++)
					{
						float own = Traverse.Create(DishBar(me, k == 0 ? "stat_hunger" : "stat_thirst", false)).Field("lostPerSecondDefault").GetValue<float>() * times, level = PlayerLevels.On ? PlayerLevels.Factor(k == 0 ? LevelRules.Hunger : LevelRules.Thirst) : 1f, want = own * (1f + percent / 100f) / level, got = (a[k * 2] - b[k * 2]) / took;
						DishCheck(own > 0f && Mathf.Abs(got - want) < want * 0.05f, "no meal, the option at " + percent + " %: " + (k == 0 ? "hunger" : "thirst") + " falls " + (got * 60f).ToString("F2") + " a minute, wanted " + (want * 60f).ToString("F2") + " (Raft's own " + (own * 60f).ToString("F2") + (level != 1f ? ", levels /" + level.ToString("F2") : "") + ")");
					}
				}
				HungerRate.Current = option;
				foreach (string n in new[] { "ClayPlate_Sushi", "DI_Dish_FriedFlounder", "Claybowl_SimpleFishStew", "DI_Dish_CodChowder" })
				{
					DishFull(me, 52f); me.Stats.Consume(ItemManager.GetItemByName(n)); float ate = Time.time; while (DishEating(me) && Time.time - ate < 90f) yield return null; ate = Time.time - ate; bool still = DishEating(me);
					DishSet(me, "stat_thirst", false, 80f); DishSet(me, "stat_thirst", true, 0f); float[] a = DishStats(me); float from = Time.time; yield return new WaitForSeconds(secs); float[] b = DishStats(me); fell[n] = (a[1] - b[1]) / (Time.time - from); float thirst = a[2] - b[2];
					DishCheck(!still && fell[n] > 0f && Mathf.Abs(a[0] - b[0]) < 0.01f && thirst > 0f, n + ": " + (still ? "STILL BEING EATEN after " : "eaten in ") + ate.ToString("F0") + " s, then the bonus runs down " + (fell[n] * 60f).ToString("F2") + " a minute (" + a[1].ToString("F1") + " lasts " + (a[1] / Mathf.Max(0.0001f, fell[n]) / 60f).ToString("F1") + " min), hunger " + a[0].ToString("F2") + " to " + b[0].ToString("F2") + ", thirst " + a[2].ToString("F2") + " to " + b[2].ToString("F2"));
					if (n != "ClayPlate_Sushi" && n != "DI_Dish_FriedFlounder") continue;
					DishSet(me, "stat_hunger", true, 0.05f); float h = DishStats(me)[0]; yield return new WaitForSeconds(6f); float[] e = DishStats(me); DishCheck(e[1] <= 0.001f && e[0] < h - 0.05f, n + ": the bonus used up, hunger falls again (" + h.ToString("F2") + " to " + e[0].ToString("F2") + ", bonus " + e[1].ToString("F2") + ")");
				}
				DishCheck(fell["ClayPlate_Sushi"] > 0f && fell["Claybowl_SimpleFishStew"] > 0f && Mathf.Abs(fell["DI_Dish_FriedFlounder"] / fell["ClayPlate_Sushi"] - 1f) < 0.05f && Mathf.Abs(fell["DI_Dish_CodChowder"] / fell["Claybowl_SimpleFishStew"] - 1f) < 0.05f, "as fast as after Raft's own");
			}
			finally { Time.timeScale = scale; HungerRate.Current = option; DishEmpty(me); KeepAlive(me); }
		}
		static void DishFull(Network_Player me, float both) { DishSet(me, "stat_hunger", false, both); DishSet(me, "stat_hunger", true, 0f); DishSet(me, "stat_thirst", false, both); DishSet(me, "stat_thirst", true, 0f); }

		static IEnumerator DishNote(Network_Player me, bool pics)
		{
			string[] was = FishDishes.WriteLines().ToArray(); FishDishes.Reset(); FishDishes.Hold = true; var sent = new List<IslandNetMessage>(); GameObject go = null; Dish cod = FishDishes.Of("CodChowder"), pie = FishDishes.Of("GrouperPie"), steak = FishDishes.Of("CaptainsSteak");
			try
			{
				DishCheck(FishDishes.All.All(d => FishDishes.Shown(d) && !FishDishes.Learnt(d)), "a world without such notes: all ten listed"); FishDishes.ReadLine("dishnotes", "0000abcd|CodChowder,GrouperPie,Unicorn"); JournalWindow.Open(); JournalWindow.ShowTab(2); yield return null; yield return null; DishPage page = JournalWindow.Dishes; Canvas.ForceUpdateCanvases();
				DishCheck(page.Says("CodChowder") == "? | Find its recipe on an island. |  | mark" && page.Says("GrouperPie").StartsWith("? |", StringComparison.Ordinal) && page.Says("FishCakes") == "Fish cakes | 2 sardines, anchovies, butterfish or zebra perch, 1 potato, 1 egg | Hunger 40 + 50 bonus | picture", "the page: chowder " + page.Says("CodChowder") + "; cakes " + page.Says("FishCakes"));
				RectTransform panel = (RectTransform)page.transform.parent; List<string> over = new[] { new Vector2(1280, 1440), new Vector2(1920, 1080) }.SelectMany(v => UIKit.RowOverflow(panel, v)).ToList(); DishCheck(over.Count == 0, "all of it inside the window" + string.Join("", over.Select(o => "; " + o).ToArray())); if (pics) { Screenshot(new[] { "dish_page_1" }); yield return new WaitForSeconds(0.6f); } JournalWindow.Close();

				// a note with only the dish; one with words of its own
				var props = new Dictionary<string, string> { { ObjectProps.NoteDish, "CaptainsSteak" } }; DishCheck(ObjectProps.IsNote("Log", props) && FishDishes.OfNote(props) == steak, "a thing with only note.dish is a note"); go = new GameObject("CI_DishNote"); go.transform.position = me.transform.position + Vector3.up * 30f; CustomNote bare = CustomNote.Attach(go, props); DishCheck(bare.Title == "Recipe: Captain's steak" && bare.Text.StartsWith("CAPTAIN'S STEAK\n- 1 bluefin tuna or swordfish\n", StringComparison.Ordinal) && bare.Text.EndsWith("bring 2 bowls.", StringComparison.Ordinal), "its words: " + bare.Title + " / " + bare.Text.Replace("\n", " / ")); UnityEngine.Object.Destroy(go);
				props = new Dictionary<string, string> { { ObjectProps.NoteTitle, "A cook's scrap" }, { ObjectProps.NoteText, "Mother's way, for cold nights." }, { ObjectProps.NoteDish, "codchowder" } }; go = new GameObject("CI_DishNote2"); go.transform.position = me.transform.position + Vector3.up * 30f; CustomNote note = CustomNote.Attach(go, props);
				DishCheck(note.Title == "A cook's scrap" && note.Text == "Mother's way, for cold nights.\n\nCOD CHOWDER\n- 2 cod or haddock\n- 2 potatoes\nCook it all together in a cooking pot. Have a clay bowl ready.", "its words: " + note.Text.Replace("\n", " / "));
				IslandNetwork.Loopback = sent.Add; NoteReader.Open(note); yield return null; IslandNetwork.Loopback = null; if (pics) { Screenshot(new[] { "dish_note" }); yield return new WaitForSeconds(0.6f); } NoteReader.Close(); yield return null;
				DishCheck(FishDishes.Learnt(cod) && FishDishes.Shown(cod) && !FishDishes.Shown(pie) && FishDishes.Said.Count == 1 && FishDishes.Said[0].StartsWith("New recipe: Cod chowder.", StringComparison.Ordinal) && sent.Count(m => m.Kind == IslandNetMessage.FishRecords && m.Name == "dishes" && m.Data == "CodChowder|CodChowder,GrouperPie" && m.Hash == "CodChowder") == 1, "read: known, said once '" + FishDishes.Said.LastOrDefault() + "', the others told"); NoteReader.Open(note); yield return null; NoteReader.Close(); DishCheck(FishDishes.Said.Count == 1, "read again: nothing more");
				JournalWindow.Open(); JournalWindow.ShowTab(2); yield return null; yield return null; page = JournalWindow.Dishes; DishCheck(page.Says("CodChowder") == "Cod chowder | 2 cod or haddock, 2 potatoes | Hunger 45 + 50 bonus | picture" && page.Says("GrouperPie").EndsWith("mark", StringComparison.Ordinal), "the page after: " + page.Says("CodChowder")); if (pics) { Screenshot(new[] { "dish_page_2" }); yield return new WaitForSeconds(0.6f); } JournalWindow.ShowTab(0); yield return null; DishCheck(!page.isActiveAndEnabled, "back to the pages and items"); JournalWindow.Close();

				// a guest's word, a late joiner, the save's lines, junk
				var msg = new IslandNetMessage { Kind = IslandNetMessage.FishRecords, Name = "dish", Data = "GrouperPie" }; DishCheck(FishDishes.OnMessage(msg) && FishDishes.Learnt(pie) && FishDishes.Said.Count == 2, "a guest read the pie's: known here"); FishDishes.OnMessage(new IslandNetMessage { Name = "dish", Data = "Unicorn" }); DishCheck(FishDishes.State() == "CodChowder,GrouperPie|CodChowder,GrouperPie" && FishRecords.Message().Hash == FishDishes.State(), "a player who joins gets it: " + FishDishes.State());
				string[] saved = FishDishes.WriteLines().ToArray(); DishCheck(saved.Length == 2 && saved.All(l => WorldOptions.WriteLines().Contains(l)) && WorldOptions.HasState, "in the world's file: " + string.Join(" ", saved)); FishDishes.Reset(); DishCheck(!FishDishes.HasState && !FishDishes.WriteLines().Any(), "a new world: empty"); foreach (string l in saved) { int eq = l.IndexOf('='); WorldOptions.ReadLine(l.Substring(1, eq - 1), l.Substring(eq + 1)); } DishCheck(FishDishes.WriteLines().SequenceEqual(saved) && FishDishes.Learnt(cod) && FishDishes.HasNote(pie), "read again: the same");
				FishDishes.Reset(); foreach (string junk in new[] { "", "|", ",,,", "Unicorn", "\0", null }) { FishDishes.ReadLine("dishes", junk); FishDishes.ReadLine("dishnotes", junk); FishDishes.FromHost(junk); } DishCheck(!FishDishes.HasState && !FishDishes.ReadLine("dish", "CodChowder"), "junk lines are left out");

				// an island's file, and this world's own plan
				var f = new IslandFile(); f.Objects.Add(new IslandObject { Name = "Log", Props = props }); f.Objects.Add(new IslandObject { Name = "Log", Props = new Dictionary<string, string> { { ObjectProps.NoteDish, "" }, { ObjectProps.NoteText, "x" } } }); DishCheck(FishDishes.In(f).SequenceEqual(new[] { "CodChowder" }), "an island's notes tell of: " + string.Join(", ", FishDishes.In(f).ToArray()));
			}
			finally { IslandNetwork.Loopback = null; if (go != null) UnityEngine.Object.Destroy(go); DishBack(was); FishDishes.Hold = false; }
			float t0 = Time.unscaledTime; bool busy = FishDishes.LookAgain(true); while (busy && Time.unscaledTime - t0 < 90f) { yield return new WaitForSeconds(0.2f); busy = FishDishes.LookAgain(false); } DishCheck(!busy, "this world's islands looked through in " + (Time.unscaledTime - t0).ToString("F1") + " s: notes of " + FishDishes.State().Split('|')[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Length + " dishes");
		}

		/// <summary>A finished feast, a steak half cooked, two recipes learnt: for CISave, CILoadWorld and CIDishesLoaded.</summary>
		static IEnumerator DishKeep(Network_Player me)
		{
			string[] names = { "MoonfishFeast", "CaptainsSteak" };
			for (int i = 0; i < 2; i++)
			{
				Dish d = FishDishes.Of(names[i]); Block b = GfBlock(i == 0 ? "Placeable_CookingPot" : "DI_SteelPot", new Vector3(i * 1.5f, 0f, 0f), 0f); yield return new WaitForSeconds(0.6f); CookingTable t = b != null ? b.GetComponentInChildren<CookingTable>(true) : null; if (t == null) { DishCheck(false, "no pot"); yield break; }
				yield return DishFill(me, t, DishWays(d)[0], new[] { 2, 0, 3, 1 }); SO_CookingTable_Recipe r; bool on = DishStart(t, out r); for (float w = 0f; w < 6f && DishSlots(t).Any(s => s.HasItem); w += Time.deltaTime) yield return null; t.CookTimer = i == 0 ? d.Cook - 0.1f : 10f; if (i == 0) for (float w = 0f; w < 6f && t.Portions == 0; w += Time.deltaTime) yield return null;
				DishCheck(on && r == d.Recipe && t.Portions == (i == 0 ? 3 : 0), d.Label + (i == 0 ? " ready, " + t.Portions + " portions" : " cooking"));
			}
			FishDishes.Learn(FishDishes.Of("CodChowder"), true); DishCheck(FishDishes.Learnt(FishDishes.Of("CodChowder")) && FishDishes.Learnt(FishDishes.Of("MoonfishFeast")), "two known"); me.Inventory.AddItem("DI_Dish_GrouperPie", 2); Log("  now CISave, CILoadWorld and CIDishesLoaded");
		}

		static IEnumerator DishLoadedRoutine()
		{
			dishWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); if (!CvInTestWorld("fish dishes") || !Raft_Network.IsHost || me == null) { DishCheck(false, "host, in a test world"); DishDone("after a load"); yield break; }
			yield return DishPart("loaded", DishLoaded(me)); DishDone("after a load");
		}
		static IEnumerator DishLoaded(Network_Player me)
		{
			yield return new WaitForSeconds(1f); Dish feast = FishDishes.Of("MoonfishFeast"), steak = FishDishes.Of("CaptainsSteak"); CookingTable[] all = UnityEngine.Object.FindObjectsOfType<CookingTable>(); CookingTable a = all.FirstOrDefault(t => t.CurrentRecipe == feast.Recipe), b = all.FirstOrDefault(t => t.CurrentRecipe == steak.Recipe);
			DishCheck(FishDishes.Learnt(FishDishes.Of("CodChowder")) && FishDishes.Learnt(feast), "the known ones: " + FishDishes.State()); DishCheck(me.Inventory.GetItemCount("DI_Dish_GrouperPie") >= 2, me.Inventory.GetItemCount("DI_Dish_GrouperPie") + " grouper pies in the bag"); DishCheck(a != null && a.Portions == 3, "the feast: " + (a != null ? a.Portions + " portions" : "GONE")); DishCheck(b != null && b.CookTimer > 9f, "the steak still cooks: " + (b != null ? b.CookTimer.ToString("F1") + " s" : "GONE"));
			if (b != null) { b.CookTimer = steak.Cook - 0.2f; for (float w = 0f; w < 8f && b.Portions == 0; w += Time.deltaTime) yield return null; }
			foreach (CookingTable t in new[] { a, b }) { if (t == null) continue; Dish d = t == a ? feast : steak; string bowl = Traverse.Create(t).Field("pickupFoodItem").GetValue<Item_Base>().UniqueName; int had = me.Inventory.GetItemCount(d.ItemName); me.Inventory.AddItem(bowl, d.Portions); yield return null; for (int i = 0; i < 6 && t.Portions > 0; i++) { AccessTools.Method(typeof(CookingTable), "PickupFood").Invoke(t, new object[] { me }); yield return null; } DishCheck(me.Inventory.GetItemCount(d.ItemName) == had + d.Portions && t.CurrentRecipe == null, d.Label + ": " + (me.Inventory.GetItemCount(d.ItemName) - had) + " taken"); FishAway(t.GetComponentInParent<Block>()); }
			me.Inventory.Clear();
		}

		[ConsoleCommand(name: "CIDishesMp", docs: "Dev, two players in a world 'CI ...': 'CIDishesMp clear' on the host = nothing known, chowder and pie have notes; 'CIDishesMp read <dish>' on either = as if that player read its note; 'CIDishesMp expect <dish>' on the other = within 60 s it is known there and the line was seen; 'CIDishesMp cook <dish>' on the host = a finished pot of it on the raft; 'CIDishesMp take <dish>' on either = that pot is seen finished there, and all portions are taken; 'CIDishesMp show' = the known list, the ten as the journal shows them. Each ends with '[dishes] DONE'")]
		public static void DishesMpCommand(string[] args)
		{
			dishWrong.Clear(); string what = args != null && args.Length > 0 ? args[0] : "show"; Dish d = args != null && args.Length > 1 ? FishDishes.Of(args[1]) : FishDishes.Of("CodChowder"); Network_Player me = RAPI.GetLocalPlayer(); if (d == null || me == null) { DishCheck(false, "a dish: " + string.Join(", ", FishDishes.All.Select(x => x.Name).ToArray())); DishDone(what); return; }
			if (what == "expect") StartTest(DishMpExpect(d)); else if (what == "cook") StartTest(DishMpCook(me, d)); else if (what == "take") StartTest(DishMpTake(me, d));
			else
			{
				if (what == "clear" && Raft_Network.IsHost) { FishDishes.Reset(); FishDishes.Hold = true; FishDishes.FromHost("|CodChowder,GrouperPie"); IslandNetwork.SendFishRecords(new IslandNetMessage { Name = "dishes", Data = FishDishes.State(), Hash = "" }, null); }
				else if (what == "read") { bool had = FishDishes.Learnt(d); FishDishes.Read(d); Log("CIDishesMp: read " + d.Label + (had ? " (known before)" : "")); }
				Log("CIDishesMp: " + (Raft_Network.IsHost ? "host" : "guest") + ", " + FishDishes.State() + string.Join("", FishDishes.All.Select(x => "\n  " + (FishDishes.Shown(x) ? x.Label + ": " + x.Needs : "?")).ToArray())); bool hold = FishDishes.Hold; DishDone(what); FishDishes.Hold = hold;
			}
		}
		static IEnumerator DishMpExpect(Dish d) { for (float t = 0f; t < 60f && !(FishDishes.Learnt(d) && FishDishes.Said.Any(s => s.StartsWith("New recipe: " + d.Label, StringComparison.Ordinal))); t += Time.deltaTime) yield return null; bool hold = FishDishes.Hold; DishCheck(FishDishes.Learnt(d) && FishDishes.Shown(d), d.Label + " known here"); DishCheck(FishDishes.Said.Any(s => s.StartsWith("New recipe: " + d.Label, StringComparison.Ordinal)), "seen here: '" + FishDishes.Said.LastOrDefault() + "'"); DishDone("two players, expect"); FishDishes.Hold = hold; }
		static IEnumerator DishMpCook(Network_Player me, Dish d)
		{
			bool hold = FishDishes.Hold; Block b = Raft_Network.IsHost ? GfBlock("Placeable_CookingPot", Vector3.zero, 0f) : null; yield return new WaitForSeconds(1f); CookingTable t = b != null ? b.GetComponentInChildren<CookingTable>(true) : null;
			if (t == null) DishCheck(false, "a pot (host only)");
			else
			{
				Item_Base[] w = DishWays(d)[0]; foreach (Item_Base i in w) me.Inventory.AddItem(i.UniqueName, 1); CookingTable_Slot[] slots = DishSlots(t); MethodInfo put = AccessTools.Method(typeof(CookingTable), "OnSlotInsertItem"); for (int i = 0; i < 4; i++) { put.Invoke(t, new object[] { me, slots[i], new ItemInstance(w[i], 1, w[i].MaxUses, "") }); yield return new WaitForSeconds(0.3f); }
				CookingTable_Pot pot = t as CookingTable_Pot; if (pot != null) pot.Fuel.AddFuel(2); yield return new WaitForSeconds(1f); SO_CookingTable_Recipe r; bool on = DishStart(t, out r); yield return new WaitForSeconds(2f); t.CookTimer = d.Cook - 0.1f; for (float s = 0f; s < 8f && t.Portions == 0; s += Time.deltaTime) yield return null; DishCheck(on && r == d.Recipe && t.Portions == d.Portions, d.Label + " cooked: " + t.Portions + " portions; now 'CIDishesMp take " + d.Name + "' on the guest");
			}
			DishDone("two players, cook"); FishDishes.Hold = hold;
		}
		static IEnumerator DishMpTake(Network_Player me, Dish d)
		{
			bool hold = FishDishes.Hold; CookingTable t = null; for (float s = 0f; s < 30f && t == null; s += 0.5f) { t = UnityEngine.Object.FindObjectsOfType<CookingTable>().FirstOrDefault(x => x.CurrentRecipe == d.Recipe && x.Portions > 0); yield return new WaitForSeconds(0.5f); } DishCheck(t != null && t.Portions == d.Portions, "a finished pot of " + d.Label + " seen here" + (t != null ? ": " + t.Portions + " portions" : ""));
			if (t != null)
			{
				string bowl = Traverse.Create(t).Field("pickupFoodItem").GetValue<Item_Base>().UniqueName; int had = me.Inventory.GetItemCount(d.ItemName); me.Inventory.AddItem(bowl, d.Portions); yield return null;
				// (as Raft's own key press sends it: CookingTable.HandlePickupFood)
				Raft_Network net = ComponentManager<Raft_Network>.Value; for (int i = 0; i < d.Portions; i++) { uint left = t.Portions; var m = new Message_NetworkBehaviour_ID_SteamID((Messages)0x89, net.NetworkIDManager, t.ObjectIndex, me.steamID); if (Raft_Network.IsHost) { net.RPC(m, Target.Other, Steamworks.EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game); AccessTools.Method(typeof(CookingTable), "PickupFood").Invoke(t, new object[] { me }); } else net.SendP2P(net.HostID, m, Steamworks.EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game); for (float s = 0f; s < 5f && t.Portions == left; s += Time.deltaTime) yield return null; }
				DishCheck(me.Inventory.GetItemCount(d.ItemName) == had + d.Portions && t.Portions == 0, (me.Inventory.GetItemCount(d.ItemName) - had) + " taken, " + t.Portions + " left");
			}
			DishDone("two players, take"); FishDishes.Hold = hold;
		}
	}
}
