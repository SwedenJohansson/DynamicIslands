using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Ten meals made of the new fish in Raft's cooking pots (12-30). They are what Raft's own are: a recipe of four things (SO_CookingTable_Recipe) the pot finds,
	/// a meal taken with a clay bowl, and Raft's own bonus (bonusHungerYield, bonusThirstYield: hunger stands still until it is used up). No other effects.
	/// Every pot makes them in every world, known or not, as with Raft's. Notes on islands may tell of them (note.dish): then the journal's page shows a
	/// dish as "?" until somebody has read its note or cooked it. That is kept in the world ("@dishes=", beside the fish records) by the host.
	/// </summary>
	public static class FishDishes
	{
		/// <summary>29398-29407, for ever; also their number among Raft's recipes (1-20), in saves and messages.</summary>
		public const int FirstIndex = 29398;

		/// <summary>Some of the four: how many, any of which items, in words.</summary>
		public sealed class Part { public int Amount; public string[] Items; public string Text; }
		public sealed class Dish
		{
			public string Name, Label, Text; public bool Bowl;
			/// <summary>Each portion: hunger, the bonus that is used up first, thirst.</summary>
			public float Food, Bonus, Water;
			/// <summary>Seconds in the pot (Raft's: 60, 90 or 120).</summary>
			public float Cook; public int Portions = 1; public Part[] Parts;
			public int Index; public Upgrade Up; public SO_CookingTable_Recipe Recipe;
			public string ItemName { get { return "DI_Dish_" + Name; } }
			public string Model { get { return "Dish" + Name; } }
			public string Needs { get { return string.Join(", ", Parts.Select(p => p.Amount + " " + p.Text).ToArray()); } }
			public string Gives { get { return "Hunger " + N(Food) + " + " + N(Bonus) + " bonus" + (Water > 0f ? ", thirst " + N(Water) : "") + (Portions > 1 ? ", " + Portions + " portions" : ""); } }
		}
		static string N(float x) { return x.ToString("0.#", CultureInfo.InvariantCulture); }

		static Part P(int amount, string text, params string[] items) { return new Part { Amount = amount, Text = text, Items = items }; }
		/// <summary>New fish, by their names in NewFish.Kinds.</summary>
		static Part F(int amount, string text, params string[] kinds) { return P(amount, text, kinds.Select(k => "DI_Raw_" + k).ToArray()); }
		static Part Potato(int n = 1) { return P(n, n == 1 ? "potato" : "potatoes", "Raw_Potato"); }
		static Part Root { get { return P(1, "potato or beet", "Raw_Potato", "Raw_Beet"); } }
		static Part Egg { get { return P(1, "egg", "Egg"); } }
		static Part Mushroom { get { return P(1, "cave mushroom", "CaveMushroom"); } }
		static Part Algae { get { return P(1, "silver algae", "SilverAlgae"); } }
		static Part Fruit { get { return P(1, "mango or pineapple", "Mango", "Pineapple"); } }
		static Part Berries { get { return P(1, "red berries", "Berries_Red"); } }
		static Dish D(string name, string label, bool bowl, float food, float bonus, float water, float cook, string text, params Part[] parts) { return new Dish { Name = name, Label = label, Bowl = bowl, Food = food, Bonus = bonus, Water = water, Cook = cook, Text = text, Parts = parts }; }
		static Dish Portions(int n, Dish d) { d.Portions = n; return d; }

		// (Raft's own, hunger + bonus: vegetable soup 40+35, simple fish stew 40+45, salmon salad and catfish deluxe 40+55, coconut chicken 55+55, sushi 50+65, shark dinner
		// 45+70, head broth 20+100, BBQ 65+75. A tuna or a moonfish is worth more than one plate when it is only grilled, so these make two and three.)
		public static readonly Dish[] All = Numbered(
			D("FishCakes", "Fish cakes", false, 40f, 50f, 0f, 60f, "What to do with fish that are too small to share.", F(2, "sardines, anchovies, butterfish or zebra perch", "Sardine", "Anchovy", "Butterfish", "ZebraPerch"), Potato(), Egg),
			D("CodChowder", "Cod chowder", true, 45f, 50f, 0f, 60f, "Thick and warm. Best when it storms outside.", F(2, "cod or haddock", "Cod", "Haddock"), Potato(2)),
			D("SnapperSoup", "Snapper soup", true, 45f, 60f, 0f, 90f, "Red fish, red beets, red spoon.", F(2, "red snappers or parrotfish", "RedSnapper", "Parrotfish"), P(1, "beet", "Raw_Beet"), Mushroom),
			D("GarfishSalad", "Garfish salad", false, 40f, 50f, 10f, 60f, "More bones than fish, but the fruit helps.", F(2, "garfish or mullets", "Garfish", "Mullet"), Algae, Fruit),
			D("FriedFlounder", "Fried flounder", false, 50f, 60f, 0f, 90f, "It was already as flat as the plate.", F(2, "flounders or sea bass", "Flounder", "SeaBass"), Mushroom, Egg),
			D("GrouperPie", "Grouper pie", false, 60f, 70f, 0f, 90f, "Nobody knows where the crust came from.", F(1, "grouper", "Grouper"), Potato(), Egg, Mushroom),
			D("CoconutMahi", "Coconut mahi-mahi", true, 55f, 65f, 10f, 90f, "Tastes like a holiday on an island. Another one.", F(1, "mahi-mahi", "MahiMahi"), P(1, "coconut", "Coconut"), Fruit, Root),
			D("FishermansStew", "Fisherman's stew", true, 50f, 70f, 0f, 90f, "Whatever tried to bite you goes in the pot.", F(1, "barracuda or red lionfish", "Barracuda", "Lionfish"), Root, Mushroom, Algae),
			Portions(2, D("CaptainsSteak", "Captain's steak", false, 55f, 65f, 5f, 120f, "A thick steak for the captain, and one for whoever steers.", F(1, "bluefin tuna or swordfish", "BluefinTuna", "Swordfish"), Potato(), Fruit, Berries)),
			Portions(3, D("MoonfishFeast", "Moonfish feast", false, 70f, 85f, 20f, 120f, "Once in a thousand fish. Call your friends.", F(1, "moonfish", "Moonfish"), Fruit, Egg, Berries)));
		static Dish[] Numbered(params Dish[] all) { for (int i = 0; i < all.Length; i++) all[i].Index = FirstIndex + i; return all; }

		public static Dish Of(string name) { name = (name ?? "").Trim(); return All.FirstOrDefault(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); }
		static Dish OfItem(string item) { return item != null && item.StartsWith("DI_Dish_", StringComparison.Ordinal) ? All.FirstOrDefault(d => d.ItemName == item) : null; }
		internal static Dish Of(SO_CookingTable_Recipe r) { if (!ReferenceEquals(r, null)) for (int i = 0; i < All.Length; i++) if (ReferenceEquals(All[i].Recipe, r)) return All[i]; return null; }
		static void Warn(string text) { Debug.LogWarning("[CUSTOM ISLANDS] [fish dishes] " + text); }
		static void Log(string text) { Debug.Log("[CUSTOM ISLANDS] [fish dishes] " + text); }

		#region The items and the recipes

		static List<Upgrade> items;
		public static List<Upgrade> Items { get { return items ?? (items = All.Select(Make).ToList()); } }
		static Upgrade Make(Dish d)
		{
			d.Up = new Upgrade { Index = d.Index, Name = d.ItemName, BaseName = d.Bowl ? "Claybowl_SimpleFishStew" : "ClayPlate_Sushi", Display = d.Label, Tint = Color.white, ShineColor = Color.white, Icon = d.Model, Model = d.Model, Description = d.Text, Gear = true, Plain = true, CostFactor = 0, OwnCost = "", HideBase = true, Held = o => { } };
			d.Up.Finish = item =>
			{
				item.settings_consumeable = item.settings_consumeable.Clone(); Traverse t = Traverse.Create(item.settings_consumeable);
				t.Field("hungerYield").SetValue(d.Food); t.Field("bonusHungerYield").SetValue(d.Bonus); t.Field("thirstYield").SetValue(d.Water); t.Field("bonusThirstYield").SetValue(0f); t.Field("oxygenYield").SetValue(0f);
			};
			return d.Up;
		}

		/// <summary>After all items are registered: the recipes, for the pots (Recipes).</summary>
		internal static void Link()
		{
			foreach (Dish d in All)
			{
				if (d.Recipe != null || d.Up == null || d.Up.Item == null) continue;
				var cost = d.Parts.Select(p => new CostMultiple(p.Items.Select(n => ItemManager.GetItemByName(n)).ToArray(), p.Amount)).ToArray();
				if (cost.Any(c => c.items.Any(i => i == null))) { Warn(d.Label + ": Raft has no " + string.Join(", ", d.Parts.SelectMany(p => p.Items).Where(n => ItemManager.GetItemByName(n) == null).ToArray())); continue; }
				var r = ScriptableObject.CreateInstance<SO_CookingTable_Recipe>(); r.name = d.ItemName; r.hideFlags = HideFlags.HideAndDontSave; Traverse t = Traverse.Create(r);
				t.Field("recipeType").SetValue(CookingRecipeType.CookingPot); t.Field("recipeIndex").SetValue((uint)d.Index); t.Field("result").SetValue(d.Up.Item); t.Field("isBuff").SetValue(false);
				t.Field("portions").SetValue((uint)d.Portions); t.Field("cookTime").SetValue(d.Cook); t.Field("recipeCost").SetValue(cost); d.Recipe = r;
			}
		}

		static readonly FieldInfo recipes = AccessTools.Field(typeof(CookingTable), "allRecipes");
		/// <summary>Raft's list of recipes (one for all pots and juicers, read when the first is placed) gets ours too, in front.</summary>
		internal static void Recipes()
		{
			var has = recipes != null ? recipes.GetValue(null) as SO_CookingTable_Recipe[] : null; if (has == null || has.Length > 0 && Of(has[0]) != null) return;
			SO_CookingTable_Recipe[] ours = All.Where(d => d.Recipe != null).Select(d => d.Recipe).ToArray(); if (ours.Length == 0) return;
			recipes.SetValue(null, ours.Concat(has.Where(r => r != null && !r.name.StartsWith("DI_Dish_", StringComparison.Ordinal))).ToArray());
		}

		/// <summary>In the hand: in the place of Raft's bowl or plate, whose shape and size ours has.</summary>
		internal static bool InHand(GameObject o, Upgrade u)
		{
			Dish d = OfItem(u.Name); if (d == null) return false;
			MeshFilter f = o.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && x.GetComponent<GearPart>() == null).OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
			foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
			FishPart.Hang(f != null ? f.transform : o.transform, d.Model, .2f); return true; // (sculpted five times as big: tools/monsters/Models/Dishes1.cs)
		}

		#endregion

		#region Notes that tell of a dish (note.dish)

		/// <summary>The dish a note tells of (null: none).</summary>
		public static Dish OfNote(IDictionary<string, string> props) { return Of(ObjectProps.Get(props, ObjectProps.NoteDish, "")); }
		/// <summary>A note's text as it is read: what its author wrote, and under it the recipe. (Also asked on other threads: only our own table is used.)</summary>
		public static string NoteText(IDictionary<string, string> props) { return WithRecipe(ObjectProps.Get(props, ObjectProps.NoteText, ""), OfNote(props)); }
		public static string NoteTitle(IDictionary<string, string> props) { string t = ObjectProps.Get(props, ObjectProps.NoteTitle, ""); Dish d = t.Trim().Length > 0 ? null : OfNote(props); return d != null ? "Recipe: " + d.Label : t; }
		public static string WithRecipe(string text, Dish d)
		{
			if (d == null) return text; text = (text ?? "").TrimEnd();
			return (text.Length > 0 ? text + "\n\n" : "") + d.Label.ToUpperInvariant() + "\n" + string.Join("\n", d.Parts.Select(p => "- " + p.Amount + " " + p.Text).ToArray()) + "\nCook it all together in a cooking pot. Have a clay bowl ready" + (d.Portions > 1 ? ": it is enough for " + d.Portions + ", so bring " + d.Portions + " bowls." : ".");
		}
		public static List<DropList.Option> Options()
		{
			var list = new List<DropList.Option> { new DropList.Option("", "no recipe", "An ordinary note") };
			list.AddRange(All.Select(d => new DropList.Option(d.Name, d.Label, d.Needs))); return list;
		}
		/// <summary>The dishes an island's notes tell of.</summary>
		internal static List<string> In(IslandFile f) { return f.Objects.Where(o => o.Props != null).Select(o => OfNote(o.Props)).Where(d => d != null).Select(d => d.Name).Distinct().ToList(); }

		#endregion

		#region Known in this world

		static readonly HashSet<string> learnt = new HashSet<string>(), told = new HashSet<string>();
		/// <summary>What the world's "told" was made from: the plan's islands and their files' times.</summary>
		static string from = ""; static string scanning; static List<string> left; static HashSet<string> found; static float next, since = -1f;
		public static event Action Changed;
		/// <summary>Tests: the last lines this player got to see.</summary>
		internal static readonly List<string> Said = new List<string>();
		/// <summary>Tests: what is known stays as the test put it.</summary>
		internal static bool Hold;

		/// <summary>Its note was read or it was cooked, by anyone in this world.</summary>
		public static bool Learnt(Dish d) { return learnt.Contains(d.Name); }
		/// <summary>An island of the world's plan has its note.</summary>
		public static bool HasNote(Dish d) { return told.Contains(d.Name); }
		/// <summary>The journal shows it: always, but for one with a note on the plan's islands that nobody has read yet.</summary>
		public static bool Shown(Dish d) { return Learnt(d) || !HasNote(d); }

		internal static void Reset() { learnt.Clear(); told.Clear(); Said.Clear(); from = ""; scanning = null; left = null; found = null; since = -1f; Call(); }
		static void Call() { try { if (Changed != null) Changed(); } catch (Exception e) { Warn("the page: " + e.Message); } }
		static void Say(string text) { Said.Add(text); if (Said.Count > 40) Said.RemoveAt(0); DynamicIslands.Notify(text); }

		/// <summary>This player read a dish's note.</summary>
		internal static void Read(Dish d)
		{
			if (d == null || Learnt(d)) return;
			if (Raft_Network.IsHost) Learn(d, true); else IslandNetwork.SendFishRecords(new IslandNetMessage { Name = "dish", Data = d.Name }, null);
		}
		/// <summary>Host: known in this world from now on. (Cooked in a world without its note: written down, but nobody needs to be told.)</summary>
		internal static void Learn(Dish d, bool note)
		{
			if (d == null || !learnt.Add(d.Name)) return; bool tell = note || HasNote(d); Log(d.Label + (note ? ": its note was read" : ": cooked"));
			IslandNetwork.SendFishRecords(new IslandNetMessage { Name = "dishes", Data = State(), Hash = tell ? d.Name : "" }, null); if (tell) SayLearnt(d); Call();
		}
		static void SayLearnt(Dish d) { Say("New recipe: " + d.Label + ". It is in the journal (" + ModKeys.Name(ModKeys.Journal) + "), under Fish dishes."); }

		static string List(HashSet<string> set) { return string.Join(",", All.Where(d => set.Contains(d.Name)).Select(d => d.Name).ToArray()); }
		static void Fill(HashSet<string> set, string list) { set.Clear(); foreach (string n in (list ?? "").Split(',')) { Dish d = Of(n); if (d != null) set.Add(d.Name); } }
		/// <summary>For a player: learnt | with a note.</summary>
		internal static string State() { return List(learnt) + "|" + List(told); }
		internal static void FromHost(string state) { string[] s = (state ?? "").Split('|'); Fill(learnt, s[0]); Fill(told, s.Length > 1 ? s[1] : ""); Call(); }
		/// <summary>A message of the fish book that is about the dishes (FishRecords.OnMessage).</summary>
		internal static bool OnMessage(IslandNetMessage msg)
		{
			if (msg.Name == "dish") { if (Raft_Network.IsHost) Learn(Of(msg.Data), true); return true; }
			if (msg.Name != "dishes") return false; if (Raft_Network.IsHost) return true;
			FromHost(msg.Data); Dish d = Of(msg.Hash); if (d != null) SayLearnt(d); return true;
		}

		internal static bool HasState { get { return learnt.Count > 0 || from != ""; } }
		internal static IEnumerable<string> WriteLines() { if (learnt.Count > 0) yield return "@dishes=" + List(learnt); if (from != "") yield return "@dishnotes=" + from + "|" + List(told); }
		internal static bool ReadLine(string key, string value)
		{
			if (key == "dishes") { Fill(learnt, value); Call(); return true; }
			if (key != "dishnotes") return false; string[] s = (value ?? "").Split('|'); bool good = s.Length > 1 && s[0].Length == 8 && s[0].All(Uri.IsHexDigit); from = good ? s[0] : ""; Fill(told, good ? s[1] : ""); Call(); return true;
		}

		/// <summary>
		/// Host, every frame: which dishes have a note on the plan's islands. Their files are read one after the other on a worker, and only when the
		/// plan's islands or their files are others than when the world was last looked through. Until then every dish of such a world counts as having one.
		/// </summary>
		internal static void Tick()
		{
			if (Hold || Time.unscaledTime < next) return; next = Time.unscaledTime + (left != null ? .25f : 1f);
			if (!LoadSceneManager.IsGameSceneLoaded || DynamicIslands.InEditor() || !Raft_Network.IsHost) { since = -1f; return; }
			if (since < 0f) since = Time.unscaledTime; if (Time.unscaledTime - since < 6f) return;
			if (left == null)
			{
				List<string> names = WorldDirector.PlanIslands(WorldDirector.Plan).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
				string key = names.Count == 0 ? "" : KeyOf(names); if (key == from) { next = Time.unscaledTime + 15f; return; }
				if (names.Count == 0) { from = ""; Tell(new HashSet<string>()); return; }
				if (from == "") Tell(new HashSet<string>(All.Select(d => d.Name))); left = names; found = new HashSet<string>(); scanning = key;
			}
			while (left.Count > 0)
			{
				if (!IslandCache.InfoReady(left[0])) return;
				foreach (string n in IslandCache.DishesOf(left[0])) found.Add(n); left.RemoveAt(0);
			}
			from = scanning; Tell(found); left = null; Log("notes on the plan's islands: " + (told.Count == 0 ? "none" : List(told)));
		}
		static void Tell(HashSet<string> now) { if (told.SetEquals(now)) return; told.Clear(); told.UnionWith(now); IslandNetwork.SendFishRecords(new IslandNetMessage { Name = "dishes", Data = State(), Hash = "" }, null); Call(); }
		static string KeyOf(List<string> names)
		{
			unchecked
			{
				uint h = 2166136261; foreach (string n in names) { long t = 0; try { string p = IslandSpawner.PathFor(n); if (File.Exists(p)) t = File.GetLastWriteTimeUtc(p).Ticks; } catch { } foreach (char c in n.ToLowerInvariant() + ":" + t.ToString(CultureInfo.InvariantCulture)) h = (h ^ c) * 16777619; }
				return h.ToString("x8", CultureInfo.InvariantCulture);
			}
		}
		/// <summary>Tests: looks again at once (true while it isn't done).</summary>
		internal static bool LookAgain(bool start) { if (start) { from = ""; left = null; } next = 0f; since = -100f; Tick(); return left != null; }

		#endregion
	}

	/// <summary>The page "Fish dishes" of the journal: the ten, each with its picture, what goes in the pot and what a portion gives.</summary>
	public sealed class DishPage : MonoBehaviour
	{
		sealed class Line { public FishDishes.Dish Dish; public Image Icon; public Text Mark, Name, Needs, Gives; }
		readonly List<Line> lines = new List<Line>(); Text foot; bool dirty = true;

		internal static DishPage Make(Transform panel)
		{
			RectTransform body = UIKit.Group(panel, "Fish dishes for the cooking pot", "Group_Dishes"); UIKit.Size(body.gameObject, -1, 490); DishPage page = body.gameObject.AddComponent<DishPage>();
			FishDishes.Changed += () => { if (page != null) page.dirty = true; };
			RectTransform grid = UIKit.Rect("Grid", body); UIKit.Size(grid.gameObject, -1, 410); var g = grid.gameObject.AddComponent<GridLayoutGroup>();
			g.cellSize = new Vector2(454f, 77f); g.spacing = new Vector2(8f, 6f); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
			foreach (FishDishes.Dish d in FishDishes.All) page.lines.Add(One(grid, d));
			page.foot = UIKit.Label(body, "", 12, UIKit.TextMuted, TextAnchor.UpperLeft, FontStyle.Normal, "Foot"); UIKit.Size(page.foot.gameObject, -1, 34); return page;
		}
		static Line One(Transform grid, FishDishes.Dish d)
		{
			RectTransform row = UIKit.Row(grid, 77f, 10f, "Dish_" + d.Name); UIKit.Background(row.gameObject, UIKit.GroupBg, 6); row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 8, 4, 4); var line = new Line { Dish = d };
			RectTransform tile = UIKit.Rect("Tile", row); UIKit.Size(tile.gameObject, 68, 68); UIKit.Background(tile.gameObject, new Color(UIKit.Tan.r, UIKit.Tan.g, UIKit.Tan.b, 0.55f), 6);
			RectTransform pic = UIKit.Rect("Icon", tile); UIKit.Stretch(pic, 2, 2, 2, 2); line.Icon = pic.gameObject.AddComponent<Image>(); line.Icon.sprite = ContentCatalog.ItemSprite(d.ItemName); line.Icon.preserveAspect = true; line.Icon.raycastTarget = false;
			line.Mark = UIKit.Label(tile, "?", 34, UIKit.TextMuted, TextAnchor.MiddleCenter, FontStyle.Bold, "Mark"); UIKit.Stretch(line.Mark.rectTransform, 0, 0, 0, 0);
			RectTransform text = UIKit.Rect("Text", row); UIKit.Size(text.gameObject, -1, 68).flexibleWidth = 1f; UIKit.Vertical(text.gameObject, 0f, new RectOffset(0, 0, 0, 0));
			line.Name = UIKit.Label(text, "", 15, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold, "Name"); UIKit.Size(line.Name.gameObject, -1, 19);
			line.Needs = UIKit.Label(text, "", 12, UIKit.TextColor, TextAnchor.UpperLeft, FontStyle.Normal, "Needs"); UIKit.Size(line.Needs.gameObject, -1, 32);
			line.Gives = UIKit.Label(text, "", 12, UIKit.Accent, TextAnchor.MiddleLeft, FontStyle.Normal, "Gives"); UIKit.Size(line.Gives.gameObject, -1, 17); return line;
		}

		void OnEnable() { dirty = true; }
		void Update() { if (dirty) Draw(); }
		internal void Draw()
		{
			dirty = false; int known = 0;
			foreach (Line l in lines)
			{
				bool on = FishDishes.Shown(l.Dish); if (on) known++; if (l.Icon.sprite == null) l.Icon.sprite = ContentCatalog.ItemSprite(l.Dish.ItemName);
				l.Icon.enabled = on && l.Icon.sprite != null; l.Mark.enabled = !on; l.Name.text = on ? l.Dish.Label : "?"; l.Name.color = on ? UIKit.TextColor : UIKit.TextMuted;
				l.Needs.text = on ? l.Dish.Needs : "Find its recipe on an island."; l.Needs.color = on ? UIKit.TextColor : UIKit.TextMuted; l.Gives.text = on ? l.Dish.Gives : "";
			}
			foot.text = (known < lines.Count ? "Known: " + known + " of " + lines.Count + ". " : "") + "Put the four things in a cooking pot, and take the meal with a clay bowl. The bonus is used up first: until it is gone you don't get hungry, as with Raft's own meals.";
		}
		/// <summary>Tests: what a dish's place says.</summary>
		internal string Says(string dish) { Line l = lines.First(x => x.Dish.Name == dish); return l.Name.text + " | " + l.Needs.text + " | " + l.Gives.text + (l.Icon.enabled ? " | picture" : "") + (l.Mark.enabled ? " | mark" : ""); }
	}

	[HarmonyPatch(typeof(CookingTable), "RetrieveAllRecipes")]
	static class FishDishRecipes { static void Postfix() { NewFish.Safe("the recipes of the fish dishes", FishDishes.Recipes); } }

	/// <summary>Cooked by anyone: known in this world (the host's pots tell).</summary>
	[HarmonyPatch(typeof(CookingTable), "FinishCooking")]
	static class FishDishCooked { static void Postfix(CookingTable __instance) { if (Raft_Network.IsHost) NewFish.Safe("a cooked dish", () => FishDishes.Learn(FishDishes.Of(__instance.CurrentRecipe), false)); } }
}
