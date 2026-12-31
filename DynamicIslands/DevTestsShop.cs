using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>Tests of what the mod adds to the trading posts: its goods, the missed things, three in a row (ShopGoods, ShopUse, ThreeGames).</summary>
	public static partial class DevTests
	{
		const ulong ShopGhost = 76561190000000077UL; const string ShopIsland = "cishopstore", ShopLeft = "cishopleft";
		static readonly List<string> shopWrong = new List<string>();
		static void ShopLog(string what) { Log("[shop] " + what); }
		static void ShopCheck(bool good, string what) { if (!good) shopWrong.Add(what); ShopLog((good ? "PASS: " : "FAIL: ") + what); }
		static string ShopFile { get { return Path.Combine(DynamicIslands.assetpath, "shop_kept.txt"); } }

		/// <summary>Runs a part to its end whatever it throws: the last line always comes.</summary>
		static IEnumerator ShopGuarded(string what, IEnumerator part)
		{
			var stack = new Stack<IEnumerator>(); stack.Push(part);
			while (stack.Count > 0)
			{
				object now = null; bool more;
				try { more = stack.Peek().MoveNext(); if (more) now = stack.Peek().Current; }
				catch (Exception e) { ShopCheck(false, what + " threw " + e.GetType().Name + ": " + e.Message); Debug.LogException(e); break; }
				if (!more) { stack.Pop(); continue; } var inner = now as IEnumerator; if (inner != null && !(now is CustomYieldInstruction)) { stack.Push(inner); continue; } yield return now;
			}
			// (what was left open by a part that threw)
			while (stack.Count > 0) { var d = stack.Pop() as IDisposable; if (d != null) try { d.Dispose(); } catch (Exception e) { ShopLog("(tidying: " + e.Message + ")"); } }
		}
		static void ShopEnds(string what)
		{
			foreach (string w in trophyWrong.Concat(chessWrong)) shopWrong.Add(w); trophyWrong.Clear(); chessWrong.Clear();
			ShopLog(what + ": " + (shopWrong.Count == 0 ? "PASS, all right" : "FAIL, " + shopWrong.Count + " wrong: " + string.Join("; ", shopWrong.ToArray()))); ShopLog("DONE");
		}

		[ConsoleCommand(name: "CIShop", docs: "Dev, world 'CI ...' (host, alone): what the mod sells at the trading posts: CIShop [sell missed board hat decor keep] [nopics], without a part all of them; pictures shot_shop_*.png and recipes/play_shop_hat_*.jpg. After 'keep': CISave, CILoadWorld, CIShopLoaded")]
		public static void ShopCommand(string[] args) { StartTest(ShopRoutine(args ?? new string[0])); }

		static IEnumerator ShopRoutine(string[] args)
		{
			shopWrong.Clear(); trophyWrong.Clear(); chessWrong.Clear(); chessPut.Clear(); string[] all = { "sell", "missed", "board", "hat", "decor", "keep" }; string[] parts = all.Where(args.Contains).ToArray(); if (parts.Length == 0) parts = all; bool pics = !args.Contains("nopics");
			if (!CvInTestWorld("shop") || !Raft_Network.IsHost) { ShopCheck(false, "host, in a test world"); ShopEnds("shop"); yield break; }
			yield return EnsureAlive();
			// (CIGfx low: the user's quality for the whole test. A model whose pictures load under the low texture limit stays blurred, also when the limit is lifted: they aren't kept to be read again)
			bool sharp = pics && GfxShotBegin(); if (sharp) yield return new WaitForSeconds(1f);
			foreach (string p in parts)
			{
				ShopLog("---- " + p);
				yield return ShopGuarded(p, p == "sell" ? ShopSell(pics) : p == "missed" ? ShopMissed(pics) : p == "board" ? ShopBoard(pics) : p == "hat" ? ShopHat(pics) : p == "decor" ? ShopDecor(pics) : ShopKeep());
				foreach (Block b in chessPut) { try { if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); } catch { } } chessPut.Clear(); ChessGames.Simulated.Clear(); ThreeGames.Roll = null; BlueprintBarrels.Hurry = 0f; FishDishes.Hold = false;
			}
			GfxShotEnd(sharp); ShopEnds("shop " + string.Join(" ", parts));
		}

		/// <summary>A flat island with Raft's trading post on it (and more), near the raft.</summary>
		static IEnumerator ShopBring(string name, Action<IslandFile> more, List<IslandWorldState.Entry> into)
		{
			var s = new IslandGenSettings { Seed = 8997, Radius = 30f, Height = 6f, Trees = 0f, Bushes = 0f, Rocks = 0f, Harvest = 0f, BeachThings = 0f, Water = 0f, SeaRocks = 0f, SeaFinds = 0f, Sunken = 0f };
			IslandFile f = IslandGenerator.CreateFile(s, name); if (more != null) more(f); IslandWorldState.Remove(name); f.Save(IslandSpawner.PathFor(name)); yield return new WaitForSeconds(0.5f);
			Vector3? spot = ScSpot(name, 450f); if (!spot.HasValue) { ShopCheck(false, "open sea near the raft for " + name); yield break; } yield return ScBring(name, spot.Value, into); yield return new WaitForSeconds(1f);
		}
		static RaftStore ShopStore(IslandWorldState.Entry e) { RaftStore s = e != null && e.Root != null ? e.Root.GetComponentInChildren<RaftStore>(true) : null; return s != null && s.Post != null ? s : null; }
		static void ShopPay(Network_Player me, SO_TradingPost_Buyable.Instance r) { foreach (Cost c in r.cost) me.Inventory.AddItem(c.item.UniqueName, c.amount); }
		static ShopGoods.Row ShopRow(TradingPost p, string item) { return p.buyableItems.OfType<ShopGoods.Row>().FirstOrDefault(r => r.reward.item.UniqueName == item); }

		/// <summary>The open tier's list, scrolled to its end: the last thing in it can be seen whole, and no name is longer than its place.</summary>
		static void ShopFits(TradingPostUI ui, int tier)
		{
			List<UI_Cost_Interactable> open = Traverse.Create(ui).Field("buyableMenuItems").GetValue<List<UI_Cost_Interactable>>().Where(b => b != null && b.gameObject.activeInHierarchy).ToList(); if (open.Count == 0) { ShopCheck(false, "tier " + tier + ": nothing listed"); return; }
			Func<RectTransform, Rect> on = r => { var c = new Vector3[4]; r.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); };
			Rect last = on((RectTransform)open.OrderBy(b => on((RectTransform)b.transform).yMin).First().transform); UnityEngine.UI.ScrollRect s = open[0].GetComponentInParent<UnityEngine.UI.ScrollRect>(); Rect view = s != null ? on(s.viewport != null ? s.viewport : (RectTransform)s.transform) : new Rect(0f, 0f, Screen.width, Screen.height);
			// (Raft lets each name find its size when it is drawn, and one scrolled out of sight hasn't been: worked out here)
			foreach (UnityEngine.UI.Text t in ui.GetComponentsInChildren<UnityEngine.UI.Text>(false).Where(t => t.resizeTextForBestFit)) t.cachedTextGenerator.Populate(t.text, t.GetGenerationSettings(t.rectTransform.rect.size));
			Func<UnityEngine.UI.Text, float> letters = t => (t.resizeTextForBestFit ? t.cachedTextGenerator.fontSizeUsedForBestFit / t.pixelsPerUnit : t.fontSize) * t.rectTransform.lossyScale.y;
			foreach (UnityEngine.UI.Text h in ui.GetComponentsInChildren<UnityEngine.UI.Text>(false).Where(t => t.name == ShopGoods.HeadingName + "Text"))
			{
				float wide = h.preferredWidth * h.rectTransform.lossyScale.x, high = letters(h); UnityEngine.UI.Text n = ((UI_Cost)open[0]).name; float names = n != null ? letters(n) : high; Rect own = on((RectTransform)h.transform.parent);
				ShopCheck(wide <= view.width && high <= own.height && Mathf.Abs(high - names) < 0.2f * names, "tier " + tier + ": the heading fits (" + wide.ToString("0") + " of " + view.width.ToString("0") + " wide, letters " + high.ToString("0.0") + ", the names' " + names.ToString("0.0") + ", its row " + own.height.ToString("0") + " high)");
			}
			float slack = last.height * 0.1f; ShopCheck(last.yMin >= view.yMin - slack && last.yMax <= view.yMax + slack, "tier " + tier + ": the last of its " + open.Count + " rows can be " + (s != null ? "scrolled to" : "seen (the list doesn't scroll)") + ", row " + last.yMin.ToString("0") + "-" + last.yMax.ToString("0") + " in " + view.yMin.ToString("0") + "-" + view.yMax.ToString("0"));
			List<string> cut = open.Select(b => ((UI_Cost)b).name).Where(t => t != null && !t.resizeTextForBestFit && t.preferredWidth > t.rectTransform.rect.width * 1.02f && t.preferredHeight > t.rectTransform.rect.height * 1.05f).Select(t => t.text).ToList(); ShopCheck(cut.Count == 0, "tier " + tier + ": every name fits its row" + (cut.Count > 0 ? " - too long: " + string.Join(", ", cut.ToArray()) : ""));
		}

		static IEnumerator ShopSell(bool pics)
		{
			Network_Player me = RAPI.GetLocalPlayer(); List<Item_Base> items = ItemManager.GetAllItems();
			foreach (Upgrade u in ShopGoods.Items)
			{
				Item_Base it = u.Item; ShopCheck(it != null && u.Index == u.Declared && ItemManager.GetItemByName(u.Name) == it && items.Count(x => x != null && x.UniqueIndex == u.Index) == 1, u.Name + " registered at " + u.Index); if (it == null) continue; Sprite s = it.settings_Inventory.Sprite;
				ShopCheck(s != null && s.texture.width >= 160 && s.texture.name.EndsWith("_Icon", StringComparison.Ordinal) && ContentCatalog.ItemExists(u.Name) && ContentCatalog.ItemSprite(u.Name) != null, u.Name + ": its own picture, '" + it.settings_Inventory.DisplayName + "', in the item picker");
				ShopCheck(!it.settings_recipe.Learned && !ExtraUpgrades.Craftable(u) && !UpgradeTable.Teaches.Contains(u), u.Name + ": bought only");
			}
			// one of Raft's own posts (never awake, only filled as Raft fills it)
			var go = new GameObject("CITEST_Post"); go.SetActive(false);
			try
			{
				TradingPost own = go.AddComponent<TradingPost>(); if (own.buyableItems == null) own.buyableItems = new List<SO_TradingPost_Buyable.Instance>(); own.ResetItemsForSale(); own.ResetItemsForSale(); List<ShopGoods.Row> rows = own.buyableItems.OfType<ShopGoods.Row>().ToList();
				int there = ShopGoods.Goods.Count(g => ItemManager.GetItemByName(g.Item) != null); ShopCheck(rows.Count(r => r.Of == null) == there, "Raft's own post sells " + there + " of our " + ShopGoods.Goods.Length + " goods, once each after two fillings: " + string.Join(", ", rows.Where(r => r.Of == null).Select(r => r.reward.item.UniqueName + " (" + r.tier + ", " + r.stock + " for " + string.Join("+", r.cost.Select(CostText).ToArray()) + ")").ToArray()));
				ShopCheck(rows.Where(r => r.Of == null).Select(r => r.tier).Distinct().Count() == 3 && rows.All(r => r.cost.Length > 0 && r.stock > 0), "over all three tiers, each with a price and a stock"); ShopCheck(own.buyableItems.Count > rows.Count, "Raft's own goods are still there: " + (own.buyableItems.Count - rows.Count));
				ShopCheck(own.buyableItems.GroupBy(r => r.reward.item.UniqueIndex).All(g => g.Count() == 1), "no item is listed twice: " + string.Join(", ", own.buyableItems.GroupBy(r => r.reward.item.UniqueName).Where(g => g.Count() > 1).Select(g => g.Key).ToArray()));
			}
			finally { UnityEngine.Object.Destroy(go); }

			var brought = new List<IslandWorldState.Entry>(); yield return ShopBring(ShopIsland, f => f.Objects.Add(new IslandObject { Name = RaftStore.ObjectName, Position = StoreSpot(f), Props = new Dictionary<string, string>() }), brought);
			try
			{
				RaftStore store = ShopStore(brought.FirstOrDefault()); TradingPostUI ui = ComponentManager<TradingPostUI>.Value; ShopCheck(store != null && ui != null, "an island of ours with a store"); if (store == null || ui == null) yield break; TradingPost post = store.Post;
				PutPlayerNear(post.transform, 0.3f); ShopGoods.Offer("DI_DecorSkull"); string dish = FishDishes.All[0].ItemName; ShopCheck(ShopGoods.Offered("DI_DecorSkull"), "a missed thing on offer (put there by the test)"); yield return new WaitForSeconds(1f);
				ui.CheckAndRunTierUp(99999); ui.CheckAndRunTierUp(99999); ui.CurrentReputation = 99999; ShopCheck(ui.CurrentTier == TradingPost.Tier.Tier3, "every tier open");
				try { Traverse.Create(post).Method("OpenUI").GetValue(); } catch (Exception x) { ShopLog("(opening: " + (x.InnerException ?? x).Message + ", through the window)"); ui.Open(post); } yield return new WaitForSeconds(1f);
				var boxes = Traverse.Create(ui).Field("buyableMenuItems").GetValue<List<UI_Cost_Interactable>>(); int shown = ShopGoods.Shown(store.Shown()).Count; ShopCheck(boxes.Count == shown && shown < post.buyableItems.Count, "the window lists " + boxes.Count + " of " + post.buyableItems.Count + " rows (what isn't on offer is left out)");
				var heads = ui.GetComponentsInChildren<RectTransform>(true).Where(t => t.name == ShopGoods.HeadingName).ToList(); UI_Cost_Interactable skull = boxes.FirstOrDefault(b => b.cost != null && b.cost.item != null && b.cost.item.UniqueName == "DI_DecorSkull");
				ShopCheck(heads.Count > 0 && skull != null && heads.Any(h => h.transform.parent == skull.transform.parent && h.transform.GetSiblingIndex() < skull.transform.GetSiblingIndex()), heads.Count + " heading(s) '" + ShopGoods.Heading + "' over the missed things");
				{
					TabGroup tabs = ui.GetComponentsInChildren<TabGroup>(true).FirstOrDefault(g => g.tabButtons != null && g.tabButtons.Any(b => b != null && b.name.IndexOf("Tier", StringComparison.OrdinalIgnoreCase) >= 0));
					for (int t = 0; t < 3; t++) { if (tabs != null) tabs.SelectTab(t); yield return new WaitForSeconds(0.5f); SO_TradingPost_Buyable.Instance pick = post.buyableItems.OfType<ShopGoods.Row>().FirstOrDefault(r => r.Of == null && (int)r.tier == t); Traverse.Create(ui).Field("selectedBuyableItem").SetValue(pick); ui.RefreshUI(); yield return new WaitForSeconds(0.4f); if (pics) Screenshot(new[] { "shop_window_tier" + (t + 1) }); yield return new WaitForSeconds(0.6f);
						foreach (UnityEngine.UI.ScrollRect s in ui.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(false)) s.verticalNormalizedPosition = 0f; yield return new WaitForSeconds(0.4f); ShopFits(ui, t + 1); if (pics) Screenshot(new[] { "shop_window_tier" + (t + 1) + "_end" }); yield return new WaitForSeconds(0.6f); }
				}
				me.Inventory.Clear();
				foreach (ShopGoods.Row r in post.buyableItems.OfType<ShopGoods.Row>().Where(r => r.Of == null || r.reward.item.UniqueName == "DI_DecorSkull").ToList())
				{
					string n = r.reward.item.UniqueName; int stock = r.stock; ShopPay(me, r); Traverse.Create(ui).Field("selectedBuyableItem").SetValue(r); try { ui.Button_Buy(); } catch (Exception x) { ShopLog("(Button_Buy: " + x.Message + ")"); } yield return new WaitForSeconds(0.3f);
					ShopCheck(r.stock == stock - 1 && me.Inventory.GetItemCount(n) == 1 && r.cost.All(c => me.Inventory.GetItemCount(c.item.UniqueName) == 0), "bought " + n + ": stock " + stock + " -> " + r.stock + ", carried " + me.Inventory.GetItemCount(n) + ", paid"); me.Inventory.RemoveItem(n, 1);
				}
				ShopCheck(!ShopGoods.Offered("DI_DecorSkull") && ShopGoods.Found("DI_DecorSkull") && !ShopGoods.Shown(post.buyableItems).Any(r => r.reward.item.UniqueName == "DI_DecorSkull"), "the missed thing is gone from the list once bought");
				RaftStore.OnIslandReady(brought[0].Root, brought[0]); ShopGoods.Row lamp = ShopRow(post, "DI_ShopLavaLamp"); ShopCheck(lamp != null && lamp.stock == ShopGoods.Goods.First(g => g.Item == "DI_ShopLavaLamp").Stock - 1, "set up again, as after a load: one lamp fewer (" + (lamp != null ? lamp.stock : -1) + ")");
				try { post.CloseUI(); } catch (Exception x) { ShopLog("(closing: " + x.Message + ")"); }
			}
			finally { IslandWorldState.Remove(ShopIsland); }
		}

		static IEnumerator ShopMissed(bool pics)
		{
			Network_Player me = RAPI.GetLocalPlayer(); Raft raft = ComponentManager<Raft>.Value; const string thing = "DI_DecorDrip", other = "DI_TrophyGeode"; FishDishes.Dish dish = FishDishes.All.FirstOrDefault(d => !FishDishes.Learnt(d));
			List<string> keys = ShopGoods.Catalogue.Select(m => m.Item).ToList(); ShopLog(keys.Count + " things can be missed: " + string.Join(", ", keys.ToArray()));
			ShopCheck(ShopGoods.Catalogue.Count(m => m.Kind == ShopGoods.Kinds.Monster) == MonsterGear.Materials.Length && ShopGoods.Catalogue.Count(m => m.Kind == ShopGoods.Kinds.Recipe) == FishDishes.All.Length && ShopGoods.Catalogue.Count(m => m.Kind == ShopGoods.Kinds.Thing) == 15, "every monster blueprint, every fish recipe, the ten decorations and five hidden trophies");
			ShopCheck(!keys.Any(k => k.IndexOf("key", StringComparison.OrdinalIgnoreCase) >= 0 || k.IndexOf("Note", StringComparison.Ordinal) >= 0 || k.StartsWith(StoryItems.Prefix, StringComparison.OrdinalIgnoreCase) || k == "DI_TrophyDancer" || k == "DI_TrophyTea" || k == "DI_TrophyHouse") && keys.All(k => ItemManager.GetItemByName(k) != null), "no key, no story item, no note, nothing of the last islands; every one is an item");
			foreach (Block b in TrophyBlocks()) BlockCreator.RemoveBlockNetwork(b, null, true); foreach (string n in new[] { thing, other }) me.Inventory.RemoveItem(n, me.Inventory.GetItemCount(n)); yield return null;
			ShopGoods.Forget(thing); ShopGoods.Forget(other); BlueprintBarrels.Hurry = 2f; FishDishes.Hold = true; if (dish != null) FishDishes.FromHost(FishDishes.State().Split('|')[0] + "|" + dish.Name);
			bool wasLearned = false; const string plan = "Blueprint_BackpackAdvanced"; Item_Base teaches = BlueprintSteps.Teaches(plan).FirstOrDefault(); if (teaches != null) { wasLearned = teaches.settings_recipe.Learned; foreach (Item_Base i in BlueprintSteps.Teaches(plan)) i.settings_recipe.Learned = false; }
			var brought = new List<IslandWorldState.Entry>();
			yield return ShopBring(ShopLeft, f => { f.Objects.Add(new IslandObject { Name = RaftStore.ObjectName, Position = StoreSpot(f), Props = new Dictionary<string, string>() }); f.Objects.Add(new IslandObject { Name = "Loot_Chest", Position = StoreSpot(f) + new Vector3(4f, 0f, 0f), Props = new Dictionary<string, string> { { ObjectProps.LootItems, thing + "*1;" + plan + "*1" }, { ObjectProps.NoteDish, dish != null ? dish.Name : "" } } }); }, brought);
			try
			{
				IslandWorldState.Entry e = brought.FirstOrDefault(); if (e == null) yield break; yield return new WaitForSeconds(4f);
				ShopCheck(ShopGoods.Offered(other) || ShopGoods.Found(other), other + " lies on no island of this world: on offer"); ShopCheck(!ShopGoods.Offered(thing) && !ShopGoods.Offered(plan) && (dish == null || !ShopGoods.Offered(dish.ItemName)), "what lies on an island not reached yet isn't");
				e.State[WorldDirector.VisitKey] = new ObjectState { Active = true }; yield return new WaitForSeconds(4f); ShopCheck(!ShopGoods.Offered(thing) && !ShopGoods.Offered(plan), "reached, the raft still near: not on offer");
				Vector3 away = Flat(raft.transform.position - e.Position).normalized; raft.body.position = e.Position + (away.sqrMagnitude > 0.1f ? away : Vector3.forward) * (CustomIslandSpawner.LandRadius(ShopLeft) + BlueprintBarrels.Beyond + 250f) + Vector3.up * (raft.body.position.y - e.Position.y); OnRaftCommand();
				for (float t = 0f; t < 45f && !(ShopGoods.Offered(thing) && ShopGoods.Offered(plan)); t += 0.5f) yield return new WaitForSeconds(0.5f);
				ShopCheck(ShopGoods.Offered(thing), "sailed on without it: " + thing + " is on offer"); ShopCheck(ShopGoods.Offered(plan), "the large backpack's blueprint too"); if (dish != null) ShopCheck(ShopGoods.Offered(dish.ItemName), "and the recipe of its note: " + dish.Label);

				// buying: a post filled as Raft fills its own
				var go = new GameObject("CITEST_Post"); go.SetActive(false);
				try
				{
					TradingPost own = go.AddComponent<TradingPost>(); if (own.buyableItems == null) own.buyableItems = new List<SO_TradingPost_Buyable.Instance>(); own.ResetItemsForSale(); ShopGoods.Row a = ShopRow(own, thing), b = ShopRow(own, plan), c = dish != null ? ShopRow(own, dish.ItemName) : null; ShopCheck(a != null && b != null && a.stock == 1, "Raft's own posts have them, one each");
					// (another player buys it: the host sells, nothing goes into this player's bag)
					int had = me.Inventory.GetItemCount(thing); bool sold = ShopTry(own, a, null); ShopCheck(sold && !ShopGoods.Offered(thing) && ShopGoods.Found(thing) && me.Inventory.GetItemCount(thing) == had, "somebody else bought " + thing + ": off the list for all"); own.ResetItemsForSale(); a = ShopRow(own, thing); ShopCheck(!ShopTry(own, a, null) && a.stock == 1, "a second one is refused, even by a post filled anew");
					ShopPay(me, b); sold = ShopTry(own, b, me); ShopCheck(sold && me.Inventory.GetItemCount(plan) == 1, "the blueprint bought, in the bag"); yield return new WaitForSeconds(2f); ShopCheck(!ShopGoods.Offered(plan), "and not on offer while somebody carries it"); me.Inventory.RemoveItem(plan, 1);
					if (c != null) { ShopPay(me, c); int portions = me.Inventory.GetItemCount(dish.ItemName); sold = ShopTry(own, c, me); ShopCheck(sold && FishDishes.Learnt(dish) && me.Inventory.GetItemCount(dish.ItemName) == portions && me.Inventory.GetItemCount(ShopGoods.Cube) == 0, "the recipe bought: known to all, no cooked dish handed over, paid"); ShopCheck(!ShopGoods.Offered(dish.ItemName), "and gone from the list"); }
				}
				finally { UnityEngine.Object.Destroy(go); }
				// found: it comes off the list by itself
				ShopGoods.Forget(other); yield return new WaitForSeconds(2.5f); bool on = ShopGoods.Offered(other); me.Inventory.AddItem(other, 1); yield return new WaitForSeconds(2.5f); ShopCheck(on && !ShopGoods.Offered(other) && ShopGoods.Found(other), "one that a player carries is off the list"); me.Inventory.RemoveItem(other, 1); yield return new WaitForSeconds(2f); ShopCheck(!ShopGoods.Offered(other), "and stays off, thrown away or not");
				// a joined player's machine
				string state = ShopGoods.Message().Data; ShopCheck(state.Split('\n')[0].Split(',').OrderBy(x => x).SequenceEqual(ShopGoods.Now.OrderBy(x => x)) || !ShopGoods.Now.Any(), "a player who joins gets the list: " + state.Split('\n')[0]);
				List<string> lines = ShopGoods.WriteLines().ToList(); ShopCheck(lines.Any(l => l.StartsWith("@shop=", StringComparison.Ordinal) && l.Contains(thing)), "saved: " + lines.FirstOrDefault());
			}
			finally { IslandWorldState.Remove(ShopLeft); if (teaches != null) foreach (Item_Base i in BlueprintSteps.Teaches(plan)) i.settings_recipe.Learned = wasLearned; BlueprintBarrels.Hurry = 0f; FishDishes.Hold = false; }
		}
		static bool ShopTry(TradingPost p, ShopGoods.Row r, Network_Player who) { int stock = r.stock; try { return p.PurchaseItem(r.reward.item.UniqueIndex, who); } catch (Exception e) { ShopLog("(PurchaseItem: " + e.GetType().Name + " " + e.Message + ")"); return r.stock < stock; } }

		static IEnumerator ShopLook() { ThreeGames.LookNow(); yield return null; yield return null; }

		/// <summary>A table with the board on it, at a place in the raft's own space.</summary>
		static Block ShopTable(Network_Player me, Vector3 at)
		{
			Block table = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName("Placeable_Table_Basic") ?? ItemManager.GetItemByName("Placeable_Table_Square"), at, Vector3.zero, DPS.Floor, -1); if (table == null) { ShopCheck(false, "a table"); return null; } chessPut.Add(table);
			Bounds b; UsBounds(table.gameObject, out b); Transform on = table.transform.parent; var mid = new Vector3(b.center.x, b.max.y, b.center.z); Block board = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName(TrophySpecs.Board.Name), on != null ? on.InverseTransformPoint(mid) : mid, Vector3.zero, DPS.Default, -1); if (board != null) chessPut.Add(board); return board;
		}

		static IEnumerator ShopBoard(bool pics)
		{
			// the rules and the gull
			ShopCheck(ThreeRules.Won("AAA.BB...") != null && ThreeRules.Won("AB.BA..BA") != null && ThreeRules.Won("ABABABBAB") == null && ThreeRules.Over("ABABABBAB"), "three in a row, a row aslant, a full board without one");
			ShopCheck(ThreeRules.GullMove("BB.AA....", 'B', () => 0f) == 2 && ThreeRules.GullMove("A.B.A....", 'B', () => 0.5f) == 8 && ThreeRules.GullMove("AA..B....", 'B', () => 0.99f) != 2, "the gull wins when it can, stops a row, and now and then looks the other way");
			int won = 0, lost = 0; var rnd = new System.Random(5); Func<float> roll = () => (float)rnd.NextDouble();
			for (int g = 0; g < 400; g++) { string c = ThreeRules.Empty; bool gull = g % 2 == 1; while (!ThreeRules.Over(c)) { int s = gull ? ThreeRules.GullMove(c, 'B', roll) : ThreeRules.GullMove(c, 'A', () => { float r = roll(); return r * 0.7f; }); c = ThreeRules.With(c, s, gull ? 'B' : 'A'); gull = !gull; } int[] w = ThreeRules.Won(c); if (w != null) { if (c[w[0]] == 'A') won++; else lost++; } }
			ShopCheck(won > 60 && lost > 20, "a player who looks beats it " + won + " times in 400 and loses " + lost);

			Network_Player me = RAPI.GetLocalPlayer(); ulong my = me.steamID.Id; Item_Base item = ItemManager.GetItemByName(TrophySpecs.Board.Name);
			foreach (string t in new[] { "Placeable_Table_Basic", "Placeable_Table_Round", "Placeable_Table_Square", "Placeable_Table_Square_Small" }) { Item_Base table = ItemManager.GetItemByName(t); Block p = table != null && table.settings_buildable != null ? table.settings_buildable.GetBlockPrefab(DPS.Default) : null; if (p == null) continue; var top = Traverse.Create(p).Field("colliderPrefab").GetValue<GameObject>(); BlockQuad[] quads = p.GetComponentsInChildren<BlockQuad>(true).Concat(top != null ? top.GetComponentsInChildren<BlockQuad>(true) : new BlockQuad[0]).ToArray(); ShopCheck(quads.Any(q => q.AcceptsBlock(item, Vector3.up)) && !quads.Any(q => q.AcceptsBlock(item, Vector3.right)), t + " takes it, flat only"); }
			Block block = ShopTable(me, new Vector3(0f, 14f, 0f)); if (block == null) { ShopCheck(false, "the board on a table"); yield break; } ThreeBlock board = block.GetComponent<ThreeBlock>();
			for (float w = 0f; w < 60f && !board.HasPieces; w += Time.unscaledDeltaTime) yield return null; ShopCheck(board.HasPieces, "its model and pieces are there"); Chair near = ChessChair(me, block, "Placeable_Chair_Basic", 0f), far = ChessChair(me, block, "Placeable_Chair_Basic", 180f), side = ChessChair(me, block, "Placeable_Chair_Basic", 90f); if (near == null || far == null || side == null) { ShopCheck(false, "chairs"); yield break; } yield return new WaitForSeconds(1f);

			// alone, against the gull
			ChessSitAs(my, near); yield return ShopLook(); ShopCheck(!ThreeWindow.IsOpen && ThreeHint.Says.Contains("gull"), "alone at the board: '" + ThreeHint.Says + "'"); ShopCheck(ChessHint.Says == "", "nothing about chess");
			ThreeGames.Roll = () => 0.99f; ThreeGames.Do("alone"); yield return ShopLook(); ThreeGames.Match m = ThreeGames.MyGame; ShopCheck(ThreeWindow.IsOpen && m != null && m.Alone && ThreeWindow.Says == "Your turn", "a click opens the game: '" + ThreeWindow.Says + "'"); if (m == null) yield break; int wins = m.WinsA;
			foreach (int s in new[] { 0, 1, 2 })
			{
				if (m.Over) break; int made = ThreeRules.Made(m.Cells); ThreeWindow.Press(ThreeWindow.PlaceOf(s)); yield return ShopLook(); ShopCheck(m.Cells[s] == 'A', "my starfish on " + s); ThreeWindow.Press(ThreeWindow.PlaceOf(5)); ShopCheck(ThreeRules.Made(m.Cells) == made + 1, "not twice in a turn");
				for (float t = 0f; t < 4f && !m.Over && m.BMoves; t += Time.unscaledDeltaTime) yield return null; ShopCheck(m.Over || ThreeRules.Made(m.Cells) == made + 2, "the gull answers: " + m.Cells); if (s == 1 && pics) { yield return new WaitForSeconds(0.6f); Screenshot(new[] { "shop_three_window" }); yield return new WaitForSeconds(0.6f); }
			}
			yield return ShopLook(); ShopCheck(m.Over && m.WinsA == wins + 1 && ThreeWindow.Says.Contains("You win") && ThreeWindow.Score.StartsWith("You " + m.WinsA, StringComparison.Ordinal), "won: '" + ThreeWindow.Says + "', '" + ThreeWindow.Score + "'"); ShopCheck(board.Cells == m.Cells, "the board on the table shows it: " + board.Cells);
			if (pics) { yield return new WaitForSeconds(0.4f); Screenshot(new[] { "shop_three_won" }); /* (the three that won hop for 3 seconds) */ yield return new WaitForSeconds(3.5f); yield return ShopThreePicture(block, "shop_three_played"); }
			ThreeGames.Do("new"); yield return ShopLook(); ShopCheck(m.Cells == ThreeRules.Empty && m.BMoves, "another round: now the gull begins"); for (float t = 0f; t < 4f && m.BMoves; t += Time.unscaledDeltaTime) yield return null; ShopCheck(ThreeRules.Made(m.Cells) == 1, "and does: " + m.Cells);
			ThreeWindow.Press(ThreeWindow.PlaceOf(4)); yield return ShopLook(); string kept = m.Cells; ThreeGames.Do("later"); yield return ShopLook(); ShopCheck(!ThreeWindow.IsOpen && ThreeHint.Says.Contains("go on"), "continue later: '" + ThreeHint.Says + "'"); ThreeGames.Do("open"); yield return ShopLook(); ShopCheck(ThreeWindow.IsOpen && ThreeGames.MyGame.Cells.StartsWith("", StringComparison.Ordinal) && ThreeRules.Made(ThreeGames.MyGame.Cells) >= ThreeRules.Made(kept), "and on it goes");
			ThreeGames.Do("reset"); yield return ShopLook(); ShopCheck(ThreeRules.Made(m.Cells) <= 1, "reset, at once: nobody to ask"); if (pics) { yield return ShopThreePicture(block, "shop_three_board"); }

			// somebody sits down on the other side
			ChessSitAs(ShopGhost, far); yield return ShopLook(); ThreeGames.Match two = ThreeGames.MyGame; ShopCheck(two != null && !two.Alone && two.Has(ShopGhost) && ThreeWindow.IsOpen && !m.Here, "a second player sits down: their game instead of the gull's"); if (two == null) yield break;
			bool meA = two.A == my; Func<bool> mine = () => two.BMoves != meA; int draws = two.Draws; int[] order = mine() ? new[] { 0, 1, 2, 4, 3, 5, 7, 6, 8 } : new[] { 1, 0, 4, 2, 5, 3, 6, 7, 8 };
			if (!mine()) { ThreeWindow.Press(0); ShopCheck(ThreeRules.Made(two.Cells) == 0, "not while the other is to move"); }
			for (int i = 0; i < 4; i++) { if (mine()) ThreeWindow.Press(ThreeWindow.PlaceOf(order[i])); else ThreeGames.FromPlayer("move", two.Id, order[i], i, ShopGhost); yield return ShopLook(); ShopCheck(ThreeRules.Made(two.Cells) == i + 1, "move " + (i + 1) + ": " + two.Cells); }
			ThreeGames.FromPlayer("reset", two.Id, 0, 0, ShopGhost); yield return ShopLook(); ShopCheck(ThreeWindow.Asked.Contains("start this round over"), "the other wants to start over: '" + ThreeWindow.Asked + "'"); ThreeGames.Do("no"); yield return ShopLook(); ShopCheck(ThreeRules.Made(two.Cells) == 4, "refused: they play on");
			ThreeGames.FromPlayer("move", two.Id, 8, 1, ShopGhost); ThreeGames.FromPlayer("move", two.Id, order[0], 4, two.BMoves ? two.B : two.A); ShopCheck(ThreeRules.Made(two.Cells) == 4, "a late move and one on a taken square: refused");
			for (int i = 4; i < 9 && !two.Over; i++) { if (mine()) ThreeWindow.Press(ThreeWindow.PlaceOf(order[i])); else ThreeGames.FromPlayer("move", two.Id, order[i], i, ShopGhost); yield return ShopLook(); }
			ShopCheck(two.Over && two.Draws + two.WinsA + two.WinsB > 0, "their round is over: " + two.Cells + ", '" + ThreeWindow.Says + "', " + two.Line(false));
			// (the one on the side seat sees the board turned: what is on their left is on their left)
			ChessGames.Simulated.Remove(ShopGhost); yield return ShopLook(); ShopCheck(!ThreeWindow.IsOpen && ThreeGames.MyGame == null, "the other stood up: closed"); ChessSitAs(my, side); ThreeGames.Do("alone"); yield return ShopLook(); int nearLeft = ThreeWindow.PlaceOf(ShopNearLeft(block, side)); ShopCheck(nearLeft == 6, "from a chair at the side: the square at the player's near left is the window's lower left (" + nearLeft + ")");
			ChessGames.Simulated.Clear(); yield return ShopLook(); ShopCheck(!ThreeWindow.IsOpen && ThreeHint.Says == "", "stood up: nothing on the screen"); string line = ThreeGames.WriteLines().FirstOrDefault(l => l.Contains(my.ToString(CultureInfo.InvariantCulture) + ";0;")); ThreeGames.Match again = line != null ? ThreeGames.Match.Parse(line.Substring(7)) : null; ShopCheck(again != null && again.WinsA == m.WinsA && again.Cells == m.Cells, "the world's file keeps it: " + line);
		}

		/// <summary>The square nearest to a player's left hand as they sit there.</summary>
		static int ShopNearLeft(Block board, Chair chair)
		{
			AttachPlayer s = ChessGames.SeatsOf(chair)[0]; Transform t = s.thirdPersonParent ?? s.firstPersonParent ?? s.transform; Vector3 to = Vector3.ProjectOnPlane(board.transform.position - t.position, Vector3.up).normalized, left = Vector3.Cross(to, Vector3.up); int best = 0; float most = float.MinValue;
			for (int i = 0; i < 9; i++) { Vector3 at = board.transform.TransformPoint(new Vector3(i % 3 - 1, 0f, 1 - i / 3)) - board.transform.position; float v = Vector3.Dot(at, left) - Vector3.Dot(at, to); if (v > most) { most = v; best = i; } } return best;
		}
		static IEnumerator ShopThreePicture(Block b, string name) { Vector3 at = b.transform.position; yield return CameraShot(at + b.transform.forward * -0.55f + b.transform.right * 0.35f + Vector3.up * 0.6f, at, name); }

		static IEnumerator ShopHat(bool pics)
		{
			Network_Player me = RAPI.GetLocalPlayer(); Upgrade u = ShopGoods.Items.First(x => x.Name == ShopGoods.HatName); OnRaftCommand(); yield return null; GearNaked(me); ShopCheck(u.Item != null && GrWear(me, u.Name, true), "the hat put on"); float asked = Time.realtimeSinceStartup;
			while (Time.realtimeSinceStartup - asked < 25f && !UpgradeSculpts.Here(u)) yield return null; ShopCheck(UpgradeSculpts.Here(u), "its model is there after " + (Time.realtimeSinceStartup - asked).ToString("0.0") + " s"); ThirdPerson third = me.GetComponentInChildren<ThirdPerson>(true) ?? UnityEngine.Object.FindObjectOfType<ThirdPerson>();
			if (pics && third != null)
			{
				AzureSkyHour(11f); third.SetThirdPersonModel(true, true); yield return new WaitForSeconds(1f); foreach (Renderer r in me.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 0; yield return null; Vector3 fwd = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized, look = me.FeetPosition + Vector3.up * 1.7f - me.transform.position;
				foreach (KeyValuePair<string, float> side in new Dictionary<string, float> { { "front", 20f }, { "side", 85f }, { "back", 165f } }) { pictureRides = me.transform; yield return PlayPicture("shop_hat_" + side.Key, look + Quaternion.AngleAxis(side.Value, Vector3.up) * fwd * 1.3f + Vector3.up * 0.3f, look, 0f); pictureRides = null; }
				third.SetThirdPersonModel(false, true);
			}
			ShopCheck(GrWear(me, u.Name, false), "and taken off");
		}

		static List<Block> ShopBlocks() { return BlockCreator.GetPlacedBlocks().Where(b => b != null && ShopGoods.OnTables(b.buildableItem)).ToList(); }

		static IEnumerator ShopDecor(bool pics)
		{
			Network_Player me = RAPI.GetLocalPlayer(); Raft raft = UnityEngine.Object.FindObjectOfType<Raft>(); foreach (Block old in ShopBlocks()) BlockCreator.RemoveBlockNetwork(old, null, true); yield return null;
			List<Upgrade> all = ShopGoods.Items.Where(u => u.Trophy != null).ToList(); List<Block> floors = StormSeas.Foundations(); if (floors.Count == 0) { ShopCheck(false, "the raft has no foundation"); yield break; }
			Vector3 o = floors[0].transform.localPosition; var taken = new HashSet<Vector2Int>(floors.Select(b => StormSeas.CellOf(b.transform.localPosition, o))); Vector2Int from = TrophyDeck(taken); Item_Base floor = ItemManager.GetItemByName("Block_Foundation"); float floats = HeadStart.Floats;
			for (int z = 0; z < TrophyDeckDeep; z++) for (int x = 0; x < 8; x++) { var cell = new Vector2Int(from.x + x, from.y + z); if (!taken.Contains(cell)) try { me.BlockCreator.CreateBlockCheat(floor, o + new Vector3(cell.x * HeadStart.Cell, 0f, cell.y * HeadStart.Cell), Vector3.zero, DPS.Default, -1); } catch (Exception e) { ShopLog("(a foundation: " + e.Message + ")"); } }
			HeadStart.FloatAs(floats); yield return new WaitForSeconds(0.5f); float top = HeadStart.FoundationTop(floors[0], raft); Vector3 corner = o + new Vector3(from.x * HeadStart.Cell, 0f, from.y * HeadStart.Cell); var placed = new List<Block>();
			for (int i = 0; i < all.Count; i++) { Block b = null; try { b = me.BlockCreator.CreateBlockCheat(all[i].Item, new Vector3(corner.x + 0.8f + i * 1.1f, top, corner.z + 5f * HeadStart.Cell), Vector3.zero, DPS.Default, 0); } catch (Exception e) { ShopLog("(" + all[i].Name + ": " + e.Message + ")"); } placed.Add(b); ShopCheck(b != null, all[i].Name + " placed"); }
			float last = Time.realtimeSinceStartup; for (int there = -1, now; (now = placed.Count(b => b != null && TrophyThere(b))) < placed.Count(b => b != null) && Time.realtimeSinceStartup - last < 60f;) { if (now != there) { there = now; last = Time.realtimeSinceStartup; } yield return null; }
			for (int i = 0; i < all.Count; i++) if (placed[i] != null) TrophyLook(all[i], placed[i]);
			var before = placed.Select(TrophyJoints).ToList(); yield return new WaitForSeconds(0.7f); for (int i = 0; i < all.Count; i++) if (placed[i] != null && all[i].Trophy != TrophySpecs.Board) ShopCheck(before[i].SequenceEqual(TrophyJoints(placed[i])) != all[i].Trophy.Moving.Length > 0, all[i].Name + (all[i].Trophy.Moving.Length > 0 ? " moves" : " stands still"));
			foreach (string kind in new[] { "sing", "wind", "ask" })
			{
				Block b = placed.FirstOrDefault(x => x != null && x.GetComponent<ShopUse>() != null && x.GetComponent<TrophyModel>().Spec.Use == kind); ShopUse u = b != null ? b.GetComponent<ShopUse>() : null; ShopCheck(u != null && u.transform.Find(CustomNote.HolderName) != null, "the one to '" + kind + "' can be used"); if (u == null) continue;
				PutPlayerNear(b.transform, 1.2f); yield return new WaitForSeconds(0.3f); List<Matrix4x4> still = TrophyJoints(b); u.Use(); yield return new WaitForSeconds(2f); ShopCheck(u.Busy && u.Weight > 0.9f && u.Uses == 1 && !still.SequenceEqual(TrophyJoints(b)), kind + ": it moves" + (kind == "sing" ? ", " + u.Notes + " notes" : kind == "ask" ? ", says \"" + u.Answer + "\"" : "")); if (kind == "sing") ShopCheck(u.Notes > 5, "it sings");
				if (pics) { Vector3 at = b.transform.position + b.transform.up * 0.35f; yield return CameraShot(at + b.transform.forward * 1.3f + b.transform.up * 0.3f + b.transform.right * 0.3f, at, "shop_use_" + kind); } u.Use(); ShopCheck(u.Uses == 1, kind + ": once at a time");
			}
			try
			{
				foreach (bool night in new[] { false, true })
				{
					SetHour(night ? 23f : 12f); yield return new WaitForSeconds(night ? 6f : 4f); List<string> odd = placed.Where((b, i) => b != null && TrophyLit(b) != (night && all[i].Trophy.LightColor != 0)).Select(b => b.buildableItem.UniqueName).ToList(); ShopCheck(odd.Count == 0, (night ? "at night the lights are on" : "by day no light is on") + (odd.Count > 0 ? " - not so: " + string.Join(", ", odd.ToArray()) : "")); if (!pics) continue;
					foreach (int first in new[] { 0, 3, 5 }) yield return TrophyPicture("shop_" + (night ? "night" : "day") + (first / 2 + 1), placed, Mathf.Min(first, placed.Count - 2), 1f);
				}
				// (the mirror ball's spots, from further off)
				Block ball = placed.FirstOrDefault(b => b != null && b.buildableItem.UniqueName == "DI_ShopMirrorBall"); if (pics && ball != null) yield return CameraShot(ball.transform.position + ball.transform.forward * 4.5f + Vector3.up * 2.2f, ball.transform.position + Vector3.up * 0.2f, "shop_night_ball");
			}
			finally { SetHour(12f); }
		}

		/// <summary>What must be the same after a load: the goods on the raft, a game against the gull, what was found.</summary>
		static IEnumerator ShopKeep()
		{
			if (ShopBlocks().Count == 0) yield return ShopDecor(false); ShopGoods.Offer("DI_TrophyGull"); if (!ThreeGames.WriteLines().Any()) ThreeGames.ReadLine("three", RAPI.GetLocalPlayer().steamID.Id + ";0;0;A...B....;3;1;2;0;1");
			var lines = ShopBlocks().Select(b => "block|" + b.buildableItem.UniqueName + "|" + string.Join("|", new[] { b.transform.localPosition.x, b.transform.localPosition.y, b.transform.localPosition.z }.Select(v => v.ToString("0.000", CultureInfo.InvariantCulture)).ToArray())).Concat(ShopGoods.WriteLines().Select(l => "line|" + l)).ToArray();
			File.WriteAllLines(ShopFile, lines); ShopCheck(lines.Any(l => l.StartsWith("block|", StringComparison.Ordinal)) && lines.Any(l => l.Contains("@three=")) && lines.Any(l => l.Contains("@shop=")), lines.Length + " things to keep: now CISave, CILoadWorld, CIShopLoaded");
		}

		[ConsoleCommand(name: "CIShopLoaded", docs: "Dev, after CIShop keep, CISave and CILoadWorld: the goods stand where they stood, the game and its score, the found and offered things are the same")]
		public static void ShopLoadedCommand(string[] args) { StartTest(ShopLoadedRoutine()); }
		static IEnumerator ShopLoadedRoutine()
		{
			shopWrong.Clear(); trophyWrong.Clear(); chessWrong.Clear(); if (!CvInTestWorld("shop")) { ShopCheck(false, "in a test world"); ShopEnds("shop loaded"); yield break; } yield return new WaitForSeconds(1f); yield return ShopGuarded("loaded", ShopLoadedPart()); ShopEnds("shop loaded");
		}
		static IEnumerator ShopLoadedPart()
		{
			string[] kept = File.Exists(ShopFile) ? File.ReadAllLines(ShopFile) : new string[0]; ShopCheck(kept.Length > 0, kept.Length + " things remembered"); List<Block> blocks = ShopBlocks(); for (float w = 0f; w < 90f && blocks.Any(b => b != null && !TrophyThere(b)); w += Time.unscaledDeltaTime) yield return null; List<string> lines = ShopGoods.WriteLines().ToList();
			foreach (string k in kept)
			{
				string[] w = k.Split(new[] { '|' }, 2); if (w[0] == "line") { string key = w[1].Split('=')[0]; bool shop = key == "@shop"; ShopCheck(shop ? lines.Any(l => l.StartsWith("@shop=", StringComparison.Ordinal) && w[1].Substring(6).Split('|', ',').All(x => l.Contains(x))) : lines.Contains(w[1]), "kept: " + w[1]); continue; }
				string[] v = w[1].Split('|'); var at = new Vector3(float.Parse(v[1], CultureInfo.InvariantCulture), float.Parse(v[2], CultureInfo.InvariantCulture), float.Parse(v[3], CultureInfo.InvariantCulture)); Block b = blocks.Where(x => x != null && x.buildableItem.UniqueName == v[0]).OrderBy(x => (x.transform.localPosition - at).sqrMagnitude).FirstOrDefault();
				ShopCheck(b != null && (b.transform.localPosition - at).magnitude < 0.05f, v[0] + " stands where it stood"); if (b != null) TrophyLook(ShopGoods.Items.First(u => u.Item == b.buildableItem), b);
			}
		}

		#region Two players

		[ConsoleCommand(name: "CIShopMp", docs: "Dev, two players in a world 'CI ...': 'CIShopMp host' on the host, then 'CIShopMp guest' on the joined one within two minutes: the guest buys one of the goods and a missed thing from the host's island, then both sit down and play three in a row, and the guest asks for a song")]
		public static void ShopMpCommand(string[] args) { StartTest(ShopMpRoutine(args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "")); }
		static IEnumerator ShopMpRoutine(string who)
		{
			shopWrong.Clear(); trophyWrong.Clear(); chessWrong.Clear(); chessPut.Clear(); if (who != "host" && who != "guest" || (who == "host") != Raft_Network.IsHost || RAPI.GetLocalPlayer() == null) ShopCheck(false, "CIShopMp host on the host, CIShopMp guest on the joined player");
			else { yield return EnsureAlive(); yield return ShopGuarded(who, ShopMpPart(who == "host")); }
			if (who == "host") { foreach (Block b in chessPut) try { if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); } catch { } IslandWorldState.Remove("cishopmp"); } chessPut.Clear(); ShopEnds("shop mp " + who);
		}
		static IEnumerator ShopMpPart(bool host)
		{
			Network_Player me = RAPI.GetLocalPlayer(); var ok = new bool[1]; const string thing = "DI_DecorFossil", good = "DI_ShopLavaLamp"; Block board = null, fish = null; Chair mine = null;
			if (host)
			{
				var brought = new List<IslandWorldState.Entry>(); yield return ShopBring("cishopmp", f => f.Objects.Add(new IslandObject { Name = RaftStore.ObjectName, Position = StoreSpot(f), Props = new Dictionary<string, string>() }), brought); ShopCheck(ShopStore(brought.FirstOrDefault()) != null, "the island with the store"); ShopGoods.Offer(thing); ShopCheck(ShopGoods.Offered(thing), thing + " on offer");
				board = ShopTable(me, new Vector3(0f, 14f, 0f)); if (board == null) yield break; mine = ChessChair(me, board, "Placeable_Chair_Basic", 0f); ChessChair(me, board, "Placeable_Chair_Basic", 180f); List<Block> floors = StormSeas.Foundations();
				fish = floors.Count > 0 ? me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName("DI_ShopSingingFish"), new Vector3(floors[0].transform.localPosition.x, HeadStart.FoundationTop(floors[0], ComponentManager<Raft>.Value), floors[0].transform.localPosition.z), Vector3.zero, DPS.Default, 0) : null; if (fish != null) chessPut.Add(fish);
				RaftStore s = ShopStore(brought.FirstOrDefault()); if (s == null) yield break; int stock = ShopRow(s.Post, good).stock; yield return ChessUntil("the guest bought " + thing + ": found, off the list", () => !ShopGoods.Offered(thing) && ShopGoods.Found(thing), 100f, ok); if (!ok[0]) yield break; yield return ChessUntil("and " + good + ": one fewer here too", () => ShopRow(s.Post, good).stock == stock - 1, 60f, ok);
			}
			else
			{
				Func<RaftStore> store = () => IslandWorldState.Islands.Where(x => x.Root != null).Select(ShopStore).FirstOrDefault(s => s != null && s.Post.buyableItems != null && s.Post.buyableItems.Count > 0); yield return ChessUntil("the host's store and what it offers", () => store() != null && ShopGoods.Offered(thing), 150f, ok); if (!ok[0]) yield break; TradingPost post = store().Post; TradingPostUI ui = ComponentManager<TradingPostUI>.Value; PutPlayerNear(post.transform, 0.3f); yield return new WaitForSeconds(1f);
				// (as a player pressing E at the register: only the opened menu starts the window, which knows its player and the network from then on)
				string threw = null; try { Traverse.Create(post).Method("OpenUI").GetValue(); } catch (Exception x) { threw = (x.InnerException ?? x).ToString(); }
				ShopCheck(threw == null, "the window opens at the first press" + (threw == null ? "" : ": " + threw.Replace("\r", "").Replace("\n", " "))); yield return new WaitForSeconds(1f);
				if (threw != null) { ui.Open(post); yield return new WaitForSeconds(1f); }
				Screenshot(new[] { "shop_mp_guest" });
				foreach (string n in new[] { thing, good }) { ShopGoods.Row r = ShopRow(post, n); if (r == null) { ShopCheck(false, n + " in the guest's list"); continue; } ShopPay(me, r); int had = me.Inventory.GetItemCount(n); Traverse.Create(ui).Field("selectedBuyableItem").SetValue(r); ui.Button_Buy(); yield return ChessUntil(n + " bought through the host", () => me.Inventory.GetItemCount(n) == had + 1, 20f, ok); }
				ShopCheck(!ShopGoods.Offered(thing), thing + " is off the guest's list"); try { ui.Button_Close(); } catch (Exception e) { ShopLog("(closing: " + e.Message + ")"); } OnRaftCommand(); yield return new WaitForSeconds(1f);
			}
			if (host) ChessReally(mine, true);
			else
			{
				Func<Chair> free = () => ThreeBlock.All.Where(b => b.Ready).SelectMany(b => UnityEngine.Object.FindObjectsOfType<Chair>().Where(c => Vector3.Distance(c.transform.position, b.transform.position) < 2.5f)).FirstOrDefault(c => ChessGames.SeatsOf(c).All(s => !s.HasPlayerAttached)); yield return ChessUntil("the host on a chair at the board", () => free() != null && ChessGames.Sitting().Any(s => s.Player != me.steamID.Id), 60f, ok); if (!ok[0]) yield break; yield return new WaitForSeconds(1f); mine = free(); ChessReally(mine, true);
			}
			yield return ChessUntil("both sit: the window is open", () => ThreeWindow.IsOpen && ThreeGames.MyGame != null && !ThreeGames.MyGame.Alone, 60f, ok); if (!ok[0]) { ThreeGames.Command(null); yield break; }
			ulong my = me.steamID.Id; if (host && ThreeRules.Made(ThreeGames.MyGame.Cells) > 0) { ThreeGames.MyGame.Cells = ThreeRules.Empty; ThreeGames.Do("open"); } yield return new WaitForSeconds(2f); int[] row = { 0, 3, 1, 4, 2 }; int score = ThreeGames.MyGame.WinsA + ThreeGames.MyGame.WinsB;
			for (int i = 0; i < row.Length; i++) { ThreeGames.Match g = ThreeGames.MyGame; if (g == null) { ShopCheck(false, "the game is gone"); yield break; } bool turn = g.BMoves == (g.B == my); yield return new WaitForSeconds(0.8f); if (turn) ThreeWindow.Press(ThreeWindow.PlaceOf(row[i])); int n = i + 1; yield return ChessUntil("move " + n + (turn ? " made" : " seen"), () => ThreeGames.MyGame != null && ThreeRules.Made(ThreeGames.MyGame.Cells) >= n, 30f, ok); if (!ok[0]) yield break; if (i == 3) Screenshot(new[] { "shop_mp_three_" + (host ? "host" : "guest") }); }
			yield return ChessUntil("won, and counted", () => ThreeGames.MyGame != null && ThreeGames.MyGame.Over && ThreeGames.MyGame.WinsA + ThreeGames.MyGame.WinsB == score + 1, 20f, ok); if (!ok[0]) yield break;
			// (window and board are redrawn four times a second: on the side that made the last move the game is over before that)
			yield return ChessUntil("the window says who won, the board shows it", () => ThreeWindow.Says.Contains("win") && ThreeGames.MyGame != null && ThreeBlock.All.Any(b => b.Ready && b.ObjectIndex == ThreeGames.MyGame.Board && b.Cells == ThreeGames.MyGame.Cells && ThreeRules.Won(b.Cells) != null), 5f, ok); ShopLog("'" + ThreeWindow.Says + "', '" + ThreeWindow.Score + "'"); yield return new WaitForSeconds(3f);
			if (!host) { ThreeGames.Do("later"); yield return new WaitForSeconds(1f); ChessReally(mine, false); } yield return ChessUntil("the guest left: closed for both", () => !ThreeWindow.IsOpen, 30f, ok); if (host) { yield return new WaitForSeconds(1f); ChessReally(mine, false); }
			Func<ShopUse> singer = () => ShopUse.All.FirstOrDefault(u => u.Index != 0 && u.GetComponent<TrophyModel>() != null && u.GetComponent<TrophyModel>().Spec != null && u.GetComponent<TrophyModel>().Spec.Use == "sing"); if (!host) { yield return ChessUntil("the haddock on the raft", () => singer() != null, 60f, ok); if (!ok[0]) yield break; yield return new WaitForSeconds(3f); singer().Use(); }
			yield return ChessUntil("the haddock sings" + (host ? " here too" : ""), () => singer() != null && singer().Busy, 90f, ok); if (host) yield return new WaitForSeconds(6f);
		}

		#endregion
	}
}
