using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The fish book of the world: every fish the rod brings up (Raft's six and the nineteen of NewFish) gets a weight, and who caught how many of
	/// which, and how big, is kept in the world: one line per player ("@fish="), by the host, with a copy at every player. The player who
	/// catches rolls the weight and tells the host (IslandNetMessage.FishRecords); the host checks it, writes it down and tells everyone.
	/// Only the rod counts (QuestStepsFish: the item FishingRod.PullItemsFromSea gives). The weight is not kept on the item.
	/// </summary>
	public static class FishRecords
	{
		public sealed class Kind
		{
			public string Name, Label, Item;
			/// <summary>Kilograms.</summary>
			public float Min, Max;
			public NewFish.Taste Likes;
			/// <summary>Decimals of its weight: grams for the smallest, a tenth of a kilo for the big ones.</summary>
			public int Decimals { get { return Max < 1f ? 3 : Max < 10f ? 2 : 1; } }
			public string Hint { get { return Likes != null ? Likes.Hint : "Bites any time"; } }
		}
		static Kind Own(string name, float min, float max) { return new Kind { Name = name, Label = name, Item = "Raw_" + name, Min = min, Max = max }; }
		static Kind New(string name, float min, float max) { NewFish.Kind k = NewFish.Kinds.First(f => f.Name == name); return new Kind { Name = name, Label = k.Label, Item = k.RawName, Min = min, Max = max, Likes = k.Likes }; }

		/// <summary>All 25, in the order of the page: Raft's own, the common ones, the large ones, the rarer ones.</summary>
		public static readonly Kind[] Kinds =
		{
			Own("Herring", 0.1f, 0.7f), Own("Pomfret", 0.2f, 3f), Own("Mackerel", 0.3f, 3.4f), Own("Tilapia", 0.2f, 4.3f), Own("Catfish", 1f, 40f), Own("Salmon", 2f, 45f),
			New("Sardine", 0.05f, 0.2f), New("Anchovy", 0.01f, 0.07f), New("Cod", 1f, 45f), New("Haddock", 0.5f, 16f), New("SeaBass", 0.5f, 12f), New("RedSnapper", 1f, 22f),
			New("Flounder", 0.3f, 7f), New("Mullet", 0.3f, 6f), New("Garfish", 0.2f, 1.7f), New("Butterfish", 0.1f, 1.2f),
			New("MahiMahi", 2f, 40f), New("Grouper", 3f, 100f), New("Barracuda", 1f, 50f), New("Swordfish", 40f, 500f),
			New("ZebraPerch", 0.1f, 1.4f), New("Parrotfish", 0.5f, 20f), New("Lionfish", 0.2f, 1.5f), New("BluefinTuna", 60f, 450f), New("Moonfish", 30f, 150f),
		};
		public static Kind Of(string name) { return Kinds.FirstOrDefault(k => k.Name == name); }
		public static Kind OfItem(string item) { return Kinds.FirstOrDefault(k => k.Item == item); }

		public sealed class Entry { public int Count, Day; public float Best; }
		public sealed class Player
		{
			public ulong Id; public string Name = "";
			public readonly Dictionary<string, Entry> Fish = new Dictionary<string, Entry>();
			public int Caught { get { return Fish.Values.Sum(e => e.Count); } }
			/// <summary>How many of the world's biggest are this player's.</summary>
			public int Records { get { return Kinds.Count(k => { Entry e; return BestOf(k.Name, out e) == this; }); } }
		}

		const int MostPlayers = 64, MostFish = 1000000;
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
		static readonly List<Player> players = new List<Player>();
		public static IEnumerable<Player> Players { get { return players; } }
		/// <summary>Something was written down (the page draws itself again).</summary>
		public static event Action Changed;
		/// <summary>Tests: the last lines this player got to see (newest last), and a weight to give instead of a rolled one.</summary>
		internal static readonly List<string> Told = new List<string>();
		internal static float? TestWeight;

		static void Log(string text) { Debug.Log("[CUSTOM ISLANDS] [fish records] " + text); }
		internal static void Reset() { players.Clear(); Told.Clear(); TestWeight = null; NewFish.Even = false; foreach (NewFish.Taste t in NewFish.Tastes) t.Test = null; Call(); }
		static void Call() { try { if (Changed != null) Changed(); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [fish records] the page: " + e.Message); } }

		public static Player PlayerOf(ulong id) { return players.FirstOrDefault(p => p.Id == id); }
		/// <summary>Tests: a player taken out of the book.</summary>
		internal static void Forget(ulong id) { players.RemoveAll(p => p.Id == id); Call(); }
		public static Player Me { get { return PlayerOf(OreWorld.Me); } }
		/// <summary>The world's biggest of a kind and who caught it (null: nobody yet). As big: who was first.</summary>
		public static Player BestOf(string kind, out Entry best)
		{
			Player who = null; best = null;
			foreach (Player p in players)
			{
				Entry e; if (!p.Fish.TryGetValue(kind, out e)) continue;
				if (best == null || e.Best > best.Best || e.Best == best.Best && e.Day < best.Day) { best = e; who = p; }
			}
			return who;
		}

		#region Weights

		public static string Kg(Kind k, float weight) { return weight.ToString("F" + k.Decimals, Inv) + " kg"; }
		static float Rounded(Kind k, float weight) { return Mathf.Clamp((float)Math.Round(weight, k.Decimals), k.Min, k.Max); }
		/// <summary>
		/// A weight for a fish just caught: most are small. Of the way from the smallest to the biggest it is on average a fifth; one of 40
		/// is past the middle, one of 2000 past nine tenths: a record stands for a while, but can nearly always be beaten.
		/// </summary>
		internal static float Roll(Kind k)
		{
			float x = 2f;
			for (int i = 0; i < 20 && x > 1f; i++) x = -(Mathf.Log(Mathf.Max(1e-7f, UnityEngine.Random.value)) + Mathf.Log(Mathf.Max(1e-7f, UnityEngine.Random.value))) / 11f;
			return Rounded(k, k.Min + (k.Max - k.Min) * Mathf.Clamp01(x));
		}
		/// <summary>The weight if this kind can have it, else 0.</summary>
		static float Valid(Kind k, float weight)
		{
			if (k == null || float.IsNaN(weight) || float.IsInfinity(weight) || weight < k.Min - 0.001f || weight > k.Max + 0.001f) return 0f;
			return Rounded(k, weight);
		}

		#endregion

		#region A catch

		/// <summary>This player's rod brought up an item (once a catch; anything but the 25 fish: nothing).</summary>
		public static void Caught(string item)
		{
			Kind k = OfItem(item); ulong me = OreWorld.Me; if (k == null || me == 0) return;
			float weight = TestWeight.HasValue ? Rounded(k, TestWeight.Value) : Roll(k);
			Result r = Write(me, NameOf(me), k, weight, OreWorld.Today); if (r == null) return;
			string kg = Kg(k, weight), most = r.World ? " - the biggest in this world" : "";
			Tell(r.First ? "First " + k.Label.ToLowerInvariant() + ": " + kg + most + (r.World ? "!" : "") : r.Own ? "New record! " + k.Label + ", " + kg + most : k.Label + ", " + kg);
			if (Raft_Network.IsHost) Everyone(me, k, weight, r.World);
			else IslandNetwork.SendFishRecords(new IslandNetMessage { Name = "catch", Data = k.Name, Offsets = new[] { weight } }, null);
		}

		sealed class Result { public bool First, Own, World; }

		/// <summary>World: beats a biggest that somebody had caught before (not the world's first of its kind; nor, for a player alone in the book, their own again).</summary>
		static Result Write(ulong id, string name, Kind k, float weight, int day)
		{
			Player p = PlayerOf(id);
			if (p == null)
			{
				if (players.Count >= MostPlayers) return null;
				players.Add(p = new Player { Id = id });
			}
			if (name != "" || p.Name == "") p.Name = name != "" ? name : "A player";
			Entry best, mine; BestOf(k.Name, out best); var r = new Result { World = best != null && weight > best.Best && players.Count > 1 };
			if (!p.Fish.TryGetValue(k.Name, out mine)) { p.Fish[k.Name] = mine = new Entry { Best = weight, Day = day }; r.First = true; }
			else if (weight > mine.Best) { mine.Best = weight; mine.Day = day; r.Own = true; }
			if (mine.Count < MostFish) mine.Count++;
			Call(); return r;
		}

		static void Tell(string text) { Told.Add(text); if (Told.Count > 60) Told.RemoveAt(0); DynamicIslands.Notify(text); }
		static void TellBiggest(string name, Kind k, float weight) { Tell(name + " caught the biggest " + k.Label.ToLowerInvariant() + " of this world: " + Kg(k, weight)); }

		#endregion

		#region Names

		/// <summary>A name as another player's game sent it: without rich text tags, line breaks and the marks of the save line.</summary>
		internal static string Clean(string name)
		{
			string s = Regex.Replace(name ?? "", "<[^>]*>", ""); var b = new StringBuilder();
			foreach (char c in s) if (!char.IsControl(c) && "<>|".IndexOf(c) < 0) b.Append(c);
			s = b.ToString().Trim(); if (s.Length > 24) s = s.Substring(0, char.IsHighSurrogate(s[23]) ? 23 : 24).Trim(); return s;
		}
		/// <summary>The player's name as this machine knows it ("" when they aren't here).</summary>
		static string NameOf(ulong id) { try { string n = PrivateStorage.NameOf(id); return n == "another player" ? "" : Clean(n); } catch { return ""; } }

		#endregion

		#region In the world's file

		const string Key = "fish";
		static string Line(Player p)
		{
			return p.Id.ToString(Inv) + "|" + p.Name + "|" + string.Join(",", Kinds.Where(k => p.Fish.ContainsKey(k.Name)).Select(k => { Entry e = p.Fish[k.Name]; return k.Name + ":" + e.Count.ToString(Inv) + ":" + e.Best.ToString("0.###", Inv) + ":" + e.Day.ToString(Inv); }).ToArray());
		}
		/// <summary>A line read (null: not one); what makes no sense in it is left out.</summary>
		static Player Parse(string line)
		{
			string[] f = (line ?? "").Split('|'); ulong id; if (f.Length < 3 || !ulong.TryParse(f[0].Trim(), NumberStyles.None, Inv, out id) || id == 0) return null;
			var p = new Player { Id = id, Name = Clean(f[1]) }; if (p.Name == "") p.Name = "A player";
			foreach (string one in f[2].Split(','))
			{
				string[] v = one.Trim().Split(':'); int count, day; float best; if (v.Length < 4) continue; Kind k = Of(v[0]);
				if (k == null || !int.TryParse(v[1], NumberStyles.None, Inv, out count) || count < 1 || !float.TryParse(v[2], NumberStyles.Float, Inv, out best) || (best = Valid(k, best)) <= 0f) continue;
				if (!int.TryParse(v[3], NumberStyles.Integer, Inv, out day) || day < 0) day = 0;
				p.Fish[k.Name] = new Entry { Count = Math.Min(count, MostFish), Best = best, Day = day };
			}
			return p.Fish.Count > 0 ? p : null;
		}
		static bool Put(string line)
		{
			Player p = Parse(line); if (p == null) return false; int at = players.FindIndex(x => x.Id == p.Id);
			if (at >= 0) players[at] = p; else if (players.Count < MostPlayers) players.Add(p); else return false; return true;
		}
		internal static bool HasState { get { return players.Count > 0; } }
		internal static IEnumerable<string> WriteLines() { foreach (Player p in players) if (p.Fish.Count > 0) yield return "@" + Key + "=" + Line(p); }
		internal static bool ReadLine(string key, string value)
		{
			if (key != Key) return false;
			if (!Put(value)) Log("a line of the world's file is no fish record: left out"); Call(); return true;
		}

		#endregion

		#region Messages

		static void Everyone(ulong who, Kind k, float weight, bool biggest)
		{
			Player p = PlayerOf(who); if (p == null) return;
			IslandNetwork.SendFishRecords(new IslandNetMessage { Name = "one", Data = Line(p), Hash = k.Name, Index = biggest ? 1 : 0, Offsets = new[] { weight } }, null);
		}
		/// <summary>Host: all of it, for a player who joins (also when empty: what they had was another world's).</summary>
		internal static IslandNetMessage Message() { return new IslandNetMessage { Kind = IslandNetMessage.FishRecords, Name = "all", Hash = FishDishes.State(), Data = string.Join("\n", players.Where(p => p.Fish.Count > 0).Select(Line).ToArray()) }; }

		internal static void OnMessage(IslandNetMessage msg, Network_UserId from)
		{
			if (FishDishes.OnMessage(msg)) return;
			float weight = msg.Offsets != null && msg.Offsets.Length > 0 ? msg.Offsets[0] : 0f;
			if (Raft_Network.IsHost) { if (msg.Name == "catch") FromPlayer(from.Id, msg.Data, weight); return; }
			if (msg.Name == "all")
			{
				FishDishes.FromHost(msg.Hash);
				players.Clear(); foreach (string l in (msg.Data ?? "").Split('\n')) if (l != "") Put(l);
				Log("the host's: " + players.Count + " players, " + players.Sum(p => p.Caught) + " fish"); Call();
			}
			else if (msg.Name == "one" && Put(msg.Data))
			{
				Player p = Parse(msg.Data); Kind k = Of(msg.Hash); weight = Valid(k, weight);
				if (msg.Index == 1 && k != null && weight > 0f && p.Id != OreWorld.Me) TellBiggest(p.Name, k, weight);
				Call();
			}
		}
		/// <summary>Host: a player's catch: written down under the id it came from and the name this machine knows them by.</summary>
		internal static bool FromPlayer(ulong id, string kind, float weight)
		{
			Kind k = Of(kind); weight = Valid(k, weight); if (id == 0 || k == null || weight <= 0f) { Log("a catch that can't be ('" + Clean(kind) + "') from " + id.ToString(Inv) + ": left out"); return false; }
			Result r = Write(id, NameOf(id), k, weight, OreWorld.Today); if (r == null) return false;
			if (r.World && id != OreWorld.Me) TellBiggest(PlayerOf(id).Name, k, weight);
			Everyone(id, k, weight, r.World); return true;
		}

		#endregion
	}

	/// <summary>The page "Fish records" of the journal: the 25 kinds, and beside them the world's players.</summary>
	public sealed class FishPage : MonoBehaviour
	{
		sealed class Line { public FishRecords.Kind Kind; public Image Icon; public Text Count, Mine, Best, Who; }
		static readonly Color Dark = new Color(0.07f, 0.045f, 0.03f, 0.92f);

		readonly List<Line> lines = new List<Line>();
		RectTransform playerList; Text nobody, mine; bool dirty = true;
		internal ScrollRect Scroll;
		/// <summary>Tests: how often it was drawn.</summary>
		internal int Drawn;

		internal static FishPage Make(Transform panel)
		{
			RectTransform body = UIKit.Row(panel, 490f, 14f, "FishBody"); FishPage page = body.gameObject.AddComponent<FishPage>();
			FishRecords.Changed += () => { if (page != null) page.dirty = true; };

			RectTransform left = UIKit.Group(body, "Fish of this world", "Group_Fish"); UIKit.Size(left.gameObject, 640);
			RectTransform head = UIKit.Row(left, 18f, 8f, "Columns"); head.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 14, 0, 0);
			Column(Cell(head, "", 42f)); Cell(head, "Kind", -1f); Column(Cell(head, "Caught", 60f)); Column(Cell(head, "Your biggest", 92f)); Cell(head, "The world's biggest", 178f);
			RectTransform list = UIKit.ScrollList(left, out page.Scroll, 4f); UIKit.Size(page.Scroll.gameObject, -1, -1).flexibleHeight = 1f;
			foreach (FishRecords.Kind k in FishRecords.Kinds) page.lines.Add(Fish(list, k));

			RectTransform right = UIKit.Group(body, "Players of this world", "Group_Players"); UIKit.Size(right.gameObject, -1, -1).flexibleWidth = 1f;
			RectTransform names = UIKit.Row(right, 18f, 6f, "Columns"); names.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 14, 0, 0);
			Cell(names, "Player", -1f); Column(Cell(names, "Kinds", 46f)); Column(Cell(names, "Fish", 42f)); Column(Cell(names, "Records", 54f));
			ScrollRect s; page.playerList = UIKit.ScrollList(right, out s, 4f); UIKit.Size(s.gameObject, -1, -1).flexibleHeight = 1f;
			page.nobody = UIKit.Label(page.playerList, "<i>Nobody has caught a fish with the rod in this world yet.</i>", 13, UIKit.TextMuted);
			UIKit.Separator(right);
			page.mine = UIKit.Label(right, "", 14, UIKit.TextColor, TextAnchor.UpperLeft, FontStyle.Normal, "Mine"); UIKit.Size(page.mine.gameObject, -1, 20);
			UIKit.Size(UIKit.Label(right, "Every fish you pull up with the rod has a weight. The big ones are rare. A record is the world's biggest of its kind.", 12, UIKit.TextMuted, TextAnchor.UpperLeft).gameObject, -1, 50);
			return page;
		}

		static Text Column(Text t) { t.alignment = TextAnchor.MiddleCenter; return t; }
		static Text Cell(Transform row, string text, float width, int size = 12, Color? color = null)
		{
			Text t = UIKit.Label(row, text, size, color ?? UIKit.TextMuted, TextAnchor.MiddleLeft); if (width >= 0f) UIKit.Size(t.gameObject, width); return t;
		}
		/// <summary>Two lines one above the other in a row.</summary>
		static Text[] Pair(Transform row, float width, string name)
		{
			RectTransform r = UIKit.Rect(name, row); UIKit.Size(r.gameObject, width); UIKit.Vertical(r.gameObject, 0f, new RectOffset(0, 0, 2, 2)).childAlignment = TextAnchor.MiddleLeft;
			Text a = UIKit.Label(r, "", 15), b = UIKit.Label(r, "", 12, UIKit.TextMuted); UIKit.Size(a.gameObject, -1, 21); UIKit.Size(b.gameObject, -1, 17); UIKit.Fit(a, 10); UIKit.Fit(b, 9); return new[] { a, b };
		}

		static Line Fish(Transform list, FishRecords.Kind k)
		{
			RectTransform row = UIKit.Row(list, 48f, 8f, "Fish_" + k.Name); UIKit.Background(row.gameObject, UIKit.GroupBg, 6); row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 6, 3, 3);
			var line = new Line { Kind = k };
			RectTransform tile = UIKit.Rect("Tile", row); UIKit.Size(tile.gameObject, 42, 42); UIKit.Background(tile.gameObject, new Color(UIKit.Tan.r, UIKit.Tan.g, UIKit.Tan.b, 0.55f), 6);
			RectTransform pic = UIKit.Rect("Icon", tile); UIKit.Stretch(pic, 2, 2, 2, 2); line.Icon = pic.gameObject.AddComponent<Image>(); line.Icon.sprite = ContentCatalog.ItemSprite(k.Item); line.Icon.preserveAspect = true; line.Icon.raycastTarget = false; if (line.Icon.sprite == null) line.Icon.enabled = false;
			Text[] name = Pair(row, -1f, "Kind"); name[0].text = k.Label; name[1].text = k.Hint;
			line.Count = Column(Cell(row, "", 60f, 15, UIKit.TextColor)); line.Mine = Column(Cell(row, "", 92f, 15, UIKit.TextColor));
			Text[] best = Pair(row, 178f, "Best"); line.Best = best[0]; line.Who = best[1]; line.Who.supportRichText = false; return line;
		}

		void OnEnable() { dirty = true; }
		void Update() { if (dirty) Draw(); }

		internal void Draw()
		{
			dirty = false; Drawn++; FishRecords.Player me = FishRecords.Me;
			foreach (Line l in lines)
			{
				FishRecords.Entry best, own = null; FishRecords.Player who = FishRecords.BestOf(l.Kind.Name, out best); if (me != null) me.Fish.TryGetValue(l.Kind.Name, out own);
				l.Icon.color = who != null ? Color.white : Dark;
				l.Count.text = own != null ? own.Count.ToString(CultureInfo.InvariantCulture) : "-"; l.Mine.text = own != null ? FishRecords.Kg(l.Kind, own.Best) : "-";
				l.Count.color = l.Mine.color = own != null ? UIKit.TextColor : UIKit.TextMuted;
				l.Best.text = who != null ? FishRecords.Kg(l.Kind, best.Best) : "Not caught yet"; l.Best.color = who == null ? UIKit.TextMuted : who == me ? UIKit.Good : UIKit.Accent;
				l.Who.text = who != null ? (who == me ? "You" : who.Name) + ", day " + best.Day.ToString(CultureInfo.InvariantCulture) : "";
			}
			foreach (Transform c in playerList) if (c != nobody.transform) Destroy(c.gameObject);
			List<FishRecords.Player> all = FishRecords.Players.Where(p => p.Fish.Count > 0).OrderByDescending(p => p.Records).ThenByDescending(p => p.Fish.Count).ThenByDescending(p => p.Caught).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
			nobody.gameObject.SetActive(all.Count == 0);
			foreach (FishRecords.Player p in all)
			{
				RectTransform row = UIKit.Row(playerList, 28f, 6f, "Player_" + p.Id.ToString(CultureInfo.InvariantCulture)); UIKit.Background(row.gameObject, UIKit.GroupBg, 6); row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 6, 2, 2);
				Color c = p == me ? UIKit.Good : UIKit.TextColor; Text n = Cell(row, p.Name, -1f, 14, c); n.supportRichText = false; UIKit.Fit(n, 9);
				Column(Cell(row, p.Fish.Count + "/" + FishRecords.Kinds.Length, 46f, 14, c)); Column(Cell(row, p.Caught.ToString(CultureInfo.InvariantCulture), 42f, 14, c)); Column(Cell(row, p.Records.ToString(CultureInfo.InvariantCulture), 54f, 14, c));
			}
			mine.text = "You have caught " + (me != null ? me.Fish.Count : 0) + " of the " + FishRecords.Kinds.Length + " kinds.";
		}

		/// <summary>Tests: what a row says: count | yours | the world's | who and when | shown dark.</summary>
		internal string Says(string kind)
		{
			Line l = lines.First(x => x.Kind.Name == kind); return l.Count.text + " | " + l.Mine.text + " | " + l.Best.text + " | " + l.Who.text + (l.Icon.color == Dark ? " | dark" : "");
		}
	}
}
