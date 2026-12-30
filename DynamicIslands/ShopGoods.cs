using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the mod adds to the trading posts, Raft's own on its big islands and those of our islands (RaftStore), in Raft's own window:
	///   - Goods: the mod's own goods (the table below), paid in trash cubes and trade coins, spread over Raft's three tiers.
	///   - Missed things (Catalogue): what the players of this world could have found and haven't: Raft's story blueprints left behind on our islands,
	///     the monsters' blueprints, the fish recipes, the cave decorations and hidden trophies. One each, under a heading of their own below the goods.
	///     Something that lies on an island of this world is offered once the raft was there and left without it (BlueprintBarrels.Behind, the same
	///     waiting as the blue barrels); something that lies on none is offered from its tier on.
	///   - Every machine puts the same rows into every post (a purchase names the item), right after Raft fills it (ResetItemsForSale): so Raft saves
	///     and sends the stock of its own posts, RaftStore that of ours. The window leaves out the missed things that aren't offered now; the host
	///     says which are ("now"), and refuses to sell another.
	///   - Which things were found: each player tells the host which they carry ("have"); the host looks at storages and the raft too. Saved with
	///     what was once offered: "@shop=offered|found".
	/// Never here: story items, golden keys, notes, and what only the last islands or a finished island give (Kept).
	/// </summary>
	public static class ShopGoods
	{
		public const string Cube = "Trashcube", Coin = "TradeToken", HatName = "DI_PirateHat";
		public const int BoardIndex = 29536, HatIndex = 29538;

		#region The goods

		public sealed class Good { public string Item; public int Cubes, Coins, Tier, Stock; }
		static Good G(string item, int tier, int cubes, int coins, int stock) { return new Good { Item = item, Tier = tier, Cubes = cubes, Coins = coins, Stock = stock }; }
		/// <summary>Item, tier, trash cubes, trade coins, how many each post has. (Raft's own: a honk horn 3+4, a wardrobe 6+6, a hat 6+6, the dearest blueprint 8+12.
		/// One whose item isn't registered is left out.)</summary>
		public static readonly Good[] Goods =
		{
			G("DI_ThreeInARow", 1, 3, 4, 2), G("DI_ShopThirstyBird", 1, 3, 4, 2), G("DI_ShopLavaLamp", 1, 4, 5, 3),
			G("DI_ShopSingingFish", 2, 5, 6, 1), G("DI_ShopTinRobot", 2, 5, 6, 2), G(HatName, 2, 6, 7, 1),
			G("DI_ShopMirrorBall", 3, 6, 8, 2), G("DI_ShopClam", 3, 7, 9, 1), G("DI_OldComputer", 3, 10, 12, 1), G("DI_PixelFrame", 3, 3, 4, 3),
		};

		static List<ExtraUpgrades.Upgrade> items;
		/// <summary>The items made here (ExtraUpgrades.Everything registers them with the rest): bought only, never crafted or researched.</summary>
		public static List<ExtraUpgrades.Upgrade> Items { get { return items ?? (items = Defs()); } }

		static List<ExtraUpgrades.Upgrade> Defs()
		{
			var l = new List<ExtraUpgrades.Upgrade>();
			for (int i = 0; i < TrophySpecs.Shop.Length; i++) { TrophySpecs.Spec s = TrophySpecs.Shop[i]; l.Add(Trophies.Like(TrophySpecs.ShopFirst + i, s, s.Text + (s.Use == "sing" ? " Place it on the raft and ask for its song." : s.Use == "ask" ? " Place her on the raft, think of a question and ask." : " Place it on the raft."), null)); }
			l.Add(Trophies.Like(BoardIndex, TrophySpecs.Board, "Starfish against shells. Put it on a table with a chair or two at it: play somebody, or the gull.", ThreeBlock.Build));
			l.Add(new ExtraUpgrades.Upgrade { Index = HatIndex, Name = HatName, BaseName = "Hat_Pirate", Display = "The captain's hat", Description = "It has sunk nine ships. The parrot came with it, and has opinions.", Tint = Color.white, ShineColor = Color.white, CostFactor = 1, Cosmetic = true, Worn = e => { } });
			return l;
		}
		/// <summary>One of the goods that stand on tables and floors (the surfaces that take Raft's candles take them).</summary>
		internal static bool OnTables(Item_Base i) { return i != null && items != null && i.UniqueIndex >= TrophySpecs.ShopFirst && items.Any(u => u.Trophy != null && ReferenceEquals(u.Item, i)); }

		#endregion

		#region What can be missed

		public enum Kinds { Blueprint, Monster, Recipe, Thing }
		public sealed class Missed
		{
			/// <summary>Its item's name (a recipe: the dish's).</summary>
			public string Item; public Kinds Kind; public int Cubes, Coins, Tier;
			public FishDishes.Dish Dish; public string[] From;
			/// <summary>As the players read it.</summary>
			public string Label { get { Item_Base i = ItemManager.GetItemByName(Item); string n = i != null && i.settings_Inventory != null ? i.settings_Inventory.DisplayName : Item; return Kind == Kinds.Recipe ? "Recipe: " + n : n; } }
		}
		/// <summary>Never offered: what the last islands keep.</summary>
		static readonly string[] Kept = { "DI_TrophyDancer" };
		static List<Missed> catalogue;
		public static List<Missed> Catalogue
		{
			get
			{
				if (catalogue != null) return catalogue; var l = new List<Missed>();
				foreach (string b in BlueprintSteps.StoryBlueprints()) l.Add(new Missed { Item = b, Kind = Kinds.Blueprint, Tier = 2, Cubes = 6 });
				var dear = new HashSet<string> { "DI_ShellPlate", "DI_SwordBill", "DI_SerpentScale", "DI_GhostCloth" };
				foreach (MonsterGear.Stuff m in MonsterGear.Materials) l.Add(new Missed { Item = m.Blueprint, Kind = Kinds.Monster, Tier = dear.Contains(m.Item) ? 3 : 2, Cubes = 6, From = m.From });
				foreach (FishDishes.Dish d in FishDishes.All) l.Add(new Missed { Item = d.ItemName, Kind = Kinds.Recipe, Tier = 2, Cubes = 3, Dish = d });
				foreach (string n in Trophies.PresetLoot.Concat(Trophies.PresetDecor).Select(x => x.Split('*')[0]).Where(n => !Kept.Contains(n))) l.Add(new Missed { Item = n, Kind = Kinds.Thing, Tier = 3, Cubes = n.StartsWith("DI_Trophy", StringComparison.Ordinal) ? 5 : 4, Coins = n.StartsWith("DI_Trophy", StringComparison.Ordinal) ? 5 : 4 });
				// (before Raft's items are there the story blueprints aren't either)
				return l.Any(m => m.Kind == Kinds.Blueprint) ? catalogue = l : l;
			}
		}
		static Missed Find(string item) { return Catalogue.FirstOrDefault(m => m.Item == item); }

		static readonly HashSet<string> offered = new HashSet<string>(StringComparer.Ordinal), found = new HashSet<string>(StringComparer.Ordinal), now = new HashSet<string>(StringComparer.Ordinal);
		/// <summary>What each island of this world has of it: items, "Recipe:" + dish, "Monster:" + kind.</summary>
		static readonly Dictionary<string, HashSet<string>> on = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
		static float next; static string haveSent = "";
		/// <summary>What the posts offer of the missed things now.</summary>
		public static IEnumerable<string> Now { get { return now; } }
		public static bool Offered(string item) { return now.Contains(item); }

		static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [trading post] " + msg); }

		internal static void Reset() { offered.Clear(); found.Clear(); now.Clear(); on.Clear(); next = 0f; haveSent = ""; ThreeGames.Reset(); }
		static string List(IEnumerable<string> s) { return string.Join(",", s.OrderBy(x => x, StringComparer.Ordinal).ToArray()); }
		static void Fill(HashSet<string> set, string list) { set.Clear(); foreach (string s in (list ?? "").Split(',')) if (s.Trim().Length > 0) set.Add(s.Trim()); }
		internal static bool ReadLine(string key, string value)
		{
			if (key == "shop") { string[] w = (value ?? "").Split('|'); Fill(offered, w[0]); Fill(found, w.Length > 1 ? w[1] : ""); return true; }
			return ThreeGames.ReadLine(key, value);
		}
		internal static IEnumerable<string> WriteLines() { if (offered.Count + found.Count > 0) yield return "@shop=" + List(offered) + "|" + List(found); foreach (string l in ThreeGames.WriteLines()) yield return l; }
		internal static bool HasState { get { return offered.Count + found.Count > 0 || ThreeGames.HasState; } }

		static readonly Regex Names = new Regex(@"DI_(?:Trophy|Decor)[A-Za-z]+");
		/// <summary>The things of the catalogue an island's file names, and its creatures (on a worker, with the rest that is kept of a file: IslandCache).</summary>
		internal static List<string> In(IslandFile f)
		{
			var l = new HashSet<string>(StringComparer.Ordinal);
			foreach (Dictionary<string, string> props in f.Objects.Select(o => o.Props).Concat(new[] { f.Props })) if (props != null) foreach (string v in props.Values) if (v != null && v.IndexOf("DI_", StringComparison.Ordinal) >= 0) foreach (Match m in Names.Matches(v)) l.Add(m.Value);
			foreach (IslandObject o in f.Objects) if (o.Name != null && o.Name.StartsWith("Creature_", StringComparison.Ordinal)) l.Add(o.Name);
			return l.ToList();
		}

		/// <summary>Host: reads (on a worker) what the islands of this world have; true once all are read.</summary>
		static bool Read(List<string> names)
		{
			bool all = true;
			foreach (string n in names)
			{
				if (on.ContainsKey(n)) continue; if (!IslandCache.InfoReady(n)) { all = false; continue; }
				var s = new HashSet<string>(StringComparer.Ordinal);
				foreach (string x in IslandCache.FindsOf(n)) { if (!x.StartsWith("Creature_", StringComparison.Ordinal)) { s.Add(x); continue; } ContentCatalog.CreatureKind k = ContentCatalog.CreatureOf(x); if (k != null && k.Monster != null) s.Add("Monster:" + k.Monster.Name); }
				foreach (string d in IslandCache.DishesOf(n)) s.Add("Recipe:" + d); on[n] = s;
			}
			return all;
		}

		static HashSet<string> Marks(Missed m) { return new HashSet<string>(m.Kind == Kinds.Recipe ? new[] { "Recipe:" + m.Dish.Name } : m.Kind == Kinds.Monster ? m.From.Select(f => "Monster:" + f).ToArray() : new[] { m.Item }, StringComparer.Ordinal); }

		static Dictionary<string, Item_Base> things;
		static Dictionary<string, Item_Base> Things { get { return things ?? (things = Catalogue.Where(m => m.Kind == Kinds.Thing).Select(m => ItemManager.GetItemByName(m.Item)).Where(i => i != null).ToDictionary(i => i.UniqueName, i => i)); } }
		static void Look(Inventory inv, HashSet<string> into) { if (inv != null && inv.allSlots != null) foreach (Slot s in inv.allSlots) if (s != null && s.HasValidItemInstance() && s.itemInstance.UniqueName != null && s.itemInstance.UniqueName.StartsWith("DI_", StringComparison.Ordinal) && Things.ContainsKey(s.itemInstance.UniqueName)) into.Add(s.itemInstance.UniqueName); }

		/// <summary>Whether somebody of this world has it, or had it.</summary>
		static bool Had(Missed m)
		{
			switch (m.Kind)
			{
				case Kinds.Recipe: return FishDishes.Learnt(m.Dish) || !FishDishes.HasNote(m.Dish);
				case Kinds.Thing: return found.Contains(m.Item);
				case Kinds.Monster: return !BlueprintBarrels.Nobody(m.Item) || MonsterGear.Shown(m.Item);
				default: return !BlueprintBarrels.Nobody(m.Item);
			}
		}

		/// <summary>Every frame in a world; looks every few seconds.</summary>
		public static void Tick()
		{
			ThreeGames.Tick();
			if (Time.time < next && next - Time.time < 6f) return; next = Time.time + (BlueprintBarrels.Hurry > 0f ? 0.5f : 5f);
			if (!LoadSceneManager.IsGameSceneLoaded || DynamicIslands.InEditor()) return; Network_Player me = RAPI.GetLocalPlayer(); if (me == null || Things.Count == 0) return;
			var have = new HashSet<string>(StringComparer.Ordinal); Look(me.Inventory, have);
			if (!Raft_Network.IsHost)
			{
				string mine = List(have); if (mine != haveSent) { haveSent = mine; IslandNetwork.SendShop(new IslandNetMessage { Name = "have", Data = mine }, null); }
				return;
			}
			foreach (Storage_Small s in StorageManager.allStorages) if (s != null) Look(s.GetInventoryReference(), have);
			foreach (Block b in BlockCreator.GetPlacedBlocks()) if (b != null && b.buildableItem != null && b.buildableItem.UniqueIndex >= TrophySpecs.ShopFirst && Things.ContainsKey(b.buildableItem.UniqueName)) have.Add(b.buildableItem.UniqueName);
			found.UnionWith(have);

			var names = IslandWorldState.Islands.Where(e => !e.Excluded && !e.Failed).Select(e => e.Name).Concat(WorldDirector.PlanIslands(WorldDirector.Plan)).Where(n => !string.IsNullOrEmpty(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			bool all = Read(names); if (!all) next = Mathf.Min(next, Time.time + 1f);
			var left = new HashSet<string>(StringComparer.Ordinal); foreach (IslandWorldState.Entry e in IslandWorldState.Islands) { HashSet<string> s; if (BlueprintBarrels.Behind(e.Id) && on.TryGetValue(e.Name ?? "", out s)) left.UnionWith(s); }
			var some = new HashSet<string>(on.Where(x => names.Contains(x.Key, StringComparer.OrdinalIgnoreCase)).SelectMany(x => x.Value), StringComparer.Ordinal); HashSet<string> next1 = new HashSet<string>(StringComparer.Ordinal), lost = new HashSet<string>(BlueprintBarrels.LeftBehind, StringComparer.OrdinalIgnoreCase);
			foreach (Missed m in Catalogue)
			{
				bool nowhere = false; if (m.Kind == Kinds.Blueprint) { if (lost.Contains(m.Item)) offered.Add(m.Item); }
				else { HashSet<string> marks = Marks(m); if (marks.Overlaps(left)) offered.Add(m.Item); nowhere = all && !marks.Overlaps(some); }
				if ((offered.Contains(m.Item) || nowhere) && !Had(m)) next1.Add(m.Item);
			}
			if (next1.SetEquals(now)) return; now.Clear(); now.UnionWith(next1); Log("Missed things on offer: " + (now.Count == 0 ? "none" : List(now))); IslandNetwork.SendShop(new IslandNetMessage { Name = "now", Data = List(now) }, null);
		}

		/// <summary>Tests: what lies on the islands and what was found is looked at from the beginning; a thing is offered whatever the islands say.</summary>
		internal static void Forget(string item) { found.Remove(item); offered.Remove(item); now.Remove(item); on.Clear(); next = 0f; }
		internal static void Offer(string item) { found.Remove(item); offered.Add(item); next = 0f; Tick(); }
		internal static bool Found(string item) { return found.Contains(item); }

		#endregion

		#region The posts

		/// <summary>A row this file added. Of: which missed thing it is (null: one of the goods).</summary>
		public sealed class Row : SO_TradingPost_Buyable.Instance { public Missed Of; }

		static Row Make(Item_Base item, int cubes, int coins, int tier, int stock, Missed of)
		{
			var cost = new List<Cost>(); Item_Base cube = ItemManager.GetItemByName(Cube), coin = ItemManager.GetItemByName(Coin); if (cubes > 0 && cube != null) cost.Add(new Cost(cube, cubes)); if (coins > 0 && coin != null) cost.Add(new Cost(coin, coins));
			return cost.Count == 0 ? null : new Row { tier = (TradingPost.Tier)(Mathf.Clamp(tier, 1, 3) - 1), stock = stock, reward = new Cost(item, 1), cost = cost.ToArray(), Of = of };
		}

		/// <summary>Raft filled this post: our rows after its own, the same on every machine.</summary>
		internal static void Stock(TradingPost post)
		{
			List<SO_TradingPost_Buyable.Instance> list = post.buyableItems; if (list == null) return; list.RemoveAll(r => r is Row);
			foreach (Good g in Goods) { Item_Base i = ItemManager.GetItemByName(g.Item); Row r = i != null ? Make(i, g.Cubes, g.Coins, g.Tier, g.Stock, null) : null; if (r != null) list.Add(r); }
			// (our own stores sell Raft's story blueprints anyway, found or not: RaftStore.AddBlueprints)
			bool ours = post.GetComponentInParent<RaftStore>() != null;
			foreach (Missed m in Catalogue)
			{
				Item_Base i = ItemManager.GetItemByName(m.Item); if (i == null || (ours && m.Kind == Kinds.Blueprint) || list.Any(x => x != null && x.reward != null && x.reward.item == i)) continue;
				Row r = Make(i, m.Cubes, m.Coins, m.Tier, 1, m); if (r != null) list.Add(r);
			}
		}

		/// <summary>What the window lists: everything but the missed things that aren't offered, those last.</summary>
		internal static List<SO_TradingPost_Buyable.Instance> Shown(List<SO_TradingPost_Buyable.Instance> all)
		{
			if (all == null) return all; Func<SO_TradingPost_Buyable.Instance, Missed> of = i => i is Row ? ((Row)i).Of : null;
			return all.Where(i => of(i) == null).Concat(all.Where(i => of(i) != null && Offered(of(i).Item))).ToList();
		}

		public const string Heading = "Things you missed";
		internal const string HeadingName = "CI_Missed";
		/// <summary>The window is filled: a heading before the first missed thing of each tier, and the recipes named as such.</summary>
		internal static void Dress(TradingPostUI ui, List<SO_TradingPost_Buyable.Instance> shown)
		{
			var boxes = Traverse.Create(ui).Field("buyableMenuItems").GetValue<List<UI_Cost_Interactable>>(); if (boxes == null || boxes.Count != shown.Count) { if (boxes != null) Log("The window has " + boxes.Count + " rows for " + shown.Count + " goods"); return; }
			var headed = new HashSet<Transform>();
			for (int i = 0; i < boxes.Count; i++)
			{
				Row r = shown[i] as Row; UI_Cost_Interactable box = boxes[i]; if (r == null || r.Of == null || box == null) continue; Text name = ((UI_Cost)box).name; if (r.Of.Kind == Kinds.Recipe && name != null) name.text = r.Of.Label;
				if (!headed.Add(box.transform.parent)) continue; var like = (RectTransform)box.transform; float w = like.sizeDelta.x, h = Mathf.Max(8f, like.rect.height > 0f ? like.rect.height : like.sizeDelta.y) * 0.75f;
				var go = new GameObject(HeadingName, typeof(RectTransform)) { layer = box.gameObject.layer }; var t = (RectTransform)go.transform; t.SetParent(box.transform.parent, false); t.localScale = like.localScale; t.anchorMin = like.anchorMin; t.anchorMax = like.anchorMax; t.pivot = like.pivot; t.sizeDelta = new Vector2(w, h); t.SetSiblingIndex(box.transform.GetSiblingIndex());
				LayoutElement e = go.AddComponent<LayoutElement>(); e.minHeight = e.preferredHeight = h;
				// (Raft writes its names big and shrinks them: the heading as big as they are, so with their scale)
				float s = name != null && Mathf.Abs(t.lossyScale.x) > 1e-6f ? name.rectTransform.lossyScale.x / t.lossyScale.x : 1f; if (!(s > 0.01f)) s = 1f;
				var line = new GameObject(HeadingName + "Text", typeof(RectTransform)) { layer = go.layer }; var lt = (RectTransform)line.transform; lt.SetParent(t, false); lt.anchorMin = lt.anchorMax = lt.pivot = new Vector2(0.5f, 0.5f); lt.anchoredPosition = Vector2.zero; lt.localScale = new Vector3(s, s, 1f); lt.sizeDelta = new Vector2(w / s, h / s);
				Text x = line.AddComponent<Text>(); x.text = Heading; x.alignment = TextAnchor.MiddleCenter; x.raycastTarget = false; x.horizontalOverflow = HorizontalWrapMode.Overflow; x.verticalOverflow = VerticalWrapMode.Overflow; x.color = UIKit.Accent;
				if (name != null) { x.font = name.font; x.fontSize = name.fontSize; x.fontStyle = name.fontStyle; x.material = name.material; if (name.resizeTextForBestFit) { x.resizeTextForBestFit = true; x.resizeTextMinSize = name.resizeTextMinSize; x.resizeTextMaxSize = name.resizeTextMaxSize; x.horizontalOverflow = HorizontalWrapMode.Wrap; x.verticalOverflow = VerticalWrapMode.Truncate; } } else x.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
			}
		}

		/// <summary>The right side shows what was chosen: a recipe as a recipe, not as a cooked dish.</summary>
		internal static void Describe(TradingPostUI ui)
		{
			Traverse t = Traverse.Create(ui); Row r = t.Field("selectedBuyableItem").GetValue<SO_TradingPost_Buyable.Instance>() as Row; if (r == null || r.Of == null || r.Of.Kind != Kinds.Recipe) return;
			UI_Cost box = t.Field("rightPanelInfoCostUI").GetValue<UI_Cost>(); if (box == null) return; if (box.name != null) box.name.text = r.Of.Label; if (box.description != null) box.description.text = "How to cook it. It goes into the journal, under Fish dishes.";
		}

		static Row RowOf(TradingPost post, int index) { return post.buyableItems == null ? null : post.buyableItems.FirstOrDefault(x => x != null && x.reward != null && x.reward.item != null && x.reward.item.UniqueIndex == index) as Row; }

		/// <summary>Before Raft sells: false = done here. The host sells a missed thing only while it is on offer; a recipe is learned, not handed over.</summary>
		internal static bool Selling(TradingPost post, int index, Network_Player player, ref bool sold)
		{
			Row r = RowOf(post, index); if (r == null || r.Of == null) return true;
			if (Raft_Network.IsHost && (r.stock <= 0 || !Offered(r.Of.Item)))
			{
				sold = false; Log(r.Of.Item + " isn't on offer any more"); if (player == null || player.IsLocalPlayer) Gone(r.Of.Item); else IslandNetwork.SendShop(new IslandNetMessage { Name = "gone", Data = r.Of.Item }, player.steamID); return false;
			}
			if (r.Of.Kind != Kinds.Recipe) return true;
			sold = r.stock > 0; if (!sold) return false; r.stock--;
			if (player != null && player.IsLocalPlayer) foreach (Cost c in r.cost) player.Inventory.RemoveItem(c.item.UniqueName, c.amount);
			post.PlayBuySound(); var ui = Traverse.Create(typeof(TradingPost)).Field("tradingPostUI").GetValue<TradingPostUI>(); if (ui != null) ui.RefreshUI(); return false;
		}
		static void Gone(string item) { Missed m = Find(item); DynamicIslands.Notify((m != null ? m.Label : "That") + " is not for sale any more: somebody has it."); }

		/// <summary>Every machine, when something was sold.</summary>
		internal static void Sold(TradingPost post, int index)
		{
			Row r = RowOf(post, index); if (r == null) return; Log("Sold " + r.reward.item.UniqueName + ", " + r.stock + " left"); if (r.Of == null) return; Missed m = r.Of; now.Remove(m.Item); if (!Raft_Network.IsHost) return;
			if (m.Kind == Kinds.Recipe) FishDishes.Learn(m.Dish, true); else if (m.Kind == Kinds.Thing) found.Add(m.Item); else BlueprintBarrels.Taken(m.Item);
			IslandNetwork.SendShop(new IslandNetMessage { Name = "now", Data = List(now) }, null);
		}

		#endregion

		/// <summary>Host: for a player who joins: what is offered (the first line), and the games of three in a row.</summary>
		internal static IslandNetMessage Message() { return new IslandNetMessage { Kind = IslandNetMessage.Shop, Name = "all", Data = List(now) + "\n" + ThreeGames.State() }; }

		internal static void OnMessage(IslandNetMessage msg, Network_UserId from)
		{
			string n = msg.Name ?? ""; if (n == "use") { ShopUse.OnMessage(msg); return; } if (n.StartsWith("3", StringComparison.Ordinal)) { ThreeGames.OnMessage(n.Substring(1), msg, from); return; }
			if (Raft_Network.IsHost) { if (n == "have") foreach (string s in (msg.Data ?? "").Split(',')) if (Things.ContainsKey(s)) found.Add(s); return; }
			if (n == "now") Fill(now, msg.Data); else if (n == "gone") Gone(msg.Data);
			else if (n == "all") { string d = msg.Data ?? ""; int i = d.IndexOf('\n'); Fill(now, i < 0 ? d : d.Substring(0, i)); ThreeGames.FromHost(i < 0 ? "" : d.Substring(i + 1)); haveSent = ""; }
		}

		[ConsoleCommand(name: "TradingPostGoods", docs: "What was missed in this world and is offered at the trading posts now")]
		public static void Command(string[] args)
		{
			// (the goods themselves are for finding out: only for who asks for them)
			if (args != null && args.Contains("goods")) foreach (Good g in Goods) Log(g.Item + ": tier " + g.Tier + ", " + g.Cubes + " cubes + " + g.Coins + " coins, " + g.Stock + " each" + (ItemManager.GetItemByName(g.Item) == null ? " (not there)" : ""));
			foreach (Missed m in Catalogue) Log("missed: " + m.Item + " (" + m.Kind + "), tier " + m.Tier + ", " + m.Cubes + " cubes + " + m.Coins + " coins" + (Offered(m.Item) ? " - ON OFFER" : "") + (found.Contains(m.Item) ? " - found" : ""));
		}
	}

	/// <summary>Raft fills a trading post: a new one, one loaded, one reset with its island, one of ours.</summary>
	[HarmonyPatch(typeof(TradingPost), "ResetItemsForSale")]
	static class ShopStockPatch
	{
		static void Postfix(TradingPost __instance) { try { ShopGoods.Stock(__instance); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [trading post] Our goods: " + e); } }
	}

	[HarmonyPatch(typeof(TradingPost), "PurchaseItem")]
	static class ShopPurchasePatch
	{
		static bool Prefix(TradingPost __instance, int __0, Network_Player __1, ref bool __result) { try { return ShopGoods.Selling(__instance, __0, __1, ref __result); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [trading post] A purchase: " + e); return true; } }
		static void Postfix(TradingPost __instance, int __0, bool __result) { if (__result) try { ShopGoods.Sold(__instance, __0); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [trading post] After a purchase: " + e); } }
	}

	/// <summary>(What the window lists: RaftStoreOpenPatch, which puts Shown in the place of all.)</summary>
	[HarmonyPatch(typeof(TradingPostUI), "RefreshUI")]
	static class ShopDescribePatch { static void Postfix(TradingPostUI __instance) { try { ShopGoods.Describe(__instance); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [trading post] The description: " + e.Message); } } }
}
