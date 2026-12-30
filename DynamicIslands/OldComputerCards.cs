using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>The rules of Patience (Klondike, one card at a time, round the stock as often as one likes). A card: its suit times 13 plus its rank (0 the ace); suits 1 and 3 are red.</summary>
	public sealed class PcKlondike
	{
		/// <summary>0-6 the columns, 7-10 the four homes (by suit), 11 the turned cards, 12 the stock.</summary>
		public readonly List<int>[] Piles = new List<int>[13]; /// <summary>How many of a column lie face down.</summary>
		public readonly int[] Hidden = new int[7]; public const int Home = 7, Waste = 11, Stock = 12; readonly Stack<int[]> before = new Stack<int[]>(); public int Moves;
		public PcKlondike(Random r) { for (int i = 0; i < 13; i++) Piles[i] = new List<int>(); var d = Enumerable.Range(0, 52).ToList(); for (int i = 51; i > 0; i--) { int k = r.Next(i + 1), t = d[i]; d[i] = d[k]; d[k] = t; } for (int c = 0; c < 7; c++) { for (int k = 0; k <= c; k++) { Piles[c].Add(d[d.Count - 1]); d.RemoveAt(d.Count - 1); } Hidden[c] = c; } Piles[Stock].AddRange(d); }
		public bool Won { get { for (int i = 0; i < 4; i++) if (Piles[Home + i].Count < 13) return false; return true; } }
		public bool CanUndo { get { return before.Count > 0; } }
		int[] State() { var l = new List<int>(80); foreach (List<int> p in Piles) { l.Add(p.Count); l.AddRange(p); } l.AddRange(Hidden); return l.ToArray(); }
		void Keep() { before.Push(State()); Moves++; }
		public bool Undo() { if (before.Count == 0) return false; int[] s = before.Pop(); int at = 0; foreach (List<int> p in Piles) { p.Clear(); int n = s[at++]; for (int i = 0; i < n; i++) p.Add(s[at++]); } for (int i = 0; i < 7; i++) Hidden[i] = s[at++]; Moves++; return true; }

		/// <summary>The next card of the stock, or all of them back.</summary>
		public bool Turn() { List<int> s = Piles[Stock], w = Piles[Waste]; if (s.Count == 0 && w.Count == 0) return false; Keep(); if (s.Count > 0) { w.Add(s[s.Count - 1]); s.RemoveAt(s.Count - 1); } else { w.Reverse(); s.AddRange(w); w.Clear(); } return true; }
		/// <summary>Whether the cards of this pile from this one on hang together and may be taken.</summary>
		public bool CanTake(int pile, int from) { List<int> p = Piles[pile]; if (pile == Stock || from < 0 || from >= p.Count) return false; if (pile >= Home) return from == p.Count - 1; if (from < Hidden[pile]) return false; for (int i = from; i + 1 < p.Count; i++) if (!Fits(p[i + 1], p[i])) return false; return true; }
		static bool Fits(int card, int on) { return PcArt.Red(card / 13) != PcArt.Red(on / 13) && card % 13 == on % 13 - 1; }
		public bool CanPut(int pile, int from, int to)
		{
			if (pile == to || to >= Waste || !CanTake(pile, from)) return false; List<int> p = Piles[pile], t = Piles[to]; int c = p[from]; if (to >= Home) return from == p.Count - 1 && c / 13 == to - Home && c % 13 == t.Count;
			return t.Count == 0 ? c % 13 == 12 : Fits(c, t[t.Count - 1]);
		}
		public bool Put(int pile, int from, int to)
		{
			if (!CanPut(pile, from, to)) return false; Keep(); List<int> p = Piles[pile]; Piles[to].AddRange(p.GetRange(from, p.Count - from)); p.RemoveRange(from, p.Count - from); if (pile < 7 && Hidden[pile] > 0 && Hidden[pile] == p.Count) Hidden[pile]--; return true;
		}
		/// <summary>The top card of a pile home, if it can go.</summary>
		public bool GoHome(int pile) { List<int> p = Piles[pile]; return pile != Stock && (pile < Home || pile == Waste) && p.Count > 0 && Put(pile, p.Count - 1, Home + p[p.Count - 1] / 13); }
		/// <summary>Nothing is hidden any more: the rest is only work.</summary>
		public bool Easy { get { return !Won && Piles[Stock].Count == 0 && Piles[Waste].Count <= 1 && Hidden.All(h => h == 0); } }
	}

	public sealed class PcCards : PcWindow
	{
		const int CW = PcArt.CardW, CH = PcArt.CardH, Gap = 8, Row = CH + 20, DownStep = 5; public PcKlondike Game = new PcKlondike(new Random()); public float Time; public bool Begun, Told;
		int pile = -1, from, takeX, takeY, atX, atY; bool lifted; float party, auto;

		public PcCards() { Icon = "cards"; Title = "Patience"; W = 7 * CW + 8 * Gap; H = 352; Menus.Add(new PcMenu("Game", () => new List<PcItem> { new PcItem("New deal", New, "F2"), new PcItem("Undo", Back, "Ctrl+Z", false, !Game.CanUndo || Game.Won), new PcItem("Send home what can go", () => { while (Send()) { } After(true); }), new PcItem { Line = true }, new PcItem("Best times...", () => Os.Open(new PcScores("c0"), this)), new PcItem("How to play", Help), new PcItem("Close", () => Os.Close(this)) })); }
		void Help() { Os.Open(new PcMessage("Patience", "cards", "Bring each suit home, from the ace to the king. In the columns a card lies on one that is one higher and of the other colour; only a king goes to an empty column. Drag cards, or click twice to send one home."), this); }
		public void New() { Game = new PcKlondike(Os.Chance); Time = 0; Begun = Told = false; Loose(); party = auto = 0; Os.Host.Sound(PcSound.Card); Os.Dirty(); }
		void Loose() { pile = -1; lifted = false; }
		public override void Left() { Loose(); }
		void Back() { Loose(); if (Game.Won) return; if (Game.Undo()) { Os.Host.Sound(PcSound.Card); Os.Dirty(); } }
		bool Send() { for (int i = 0; i < 7; i++) if (Game.GoHome(i)) return true; return Game.GoHome(PcKlondike.Waste); }

		#region Where they lie

		static int PX(int p) { return Gap + (CW + Gap) * (p < 7 ? p : p == PcKlondike.Stock ? 0 : p == PcKlondike.Waste ? 1 : 3 + p - PcKlondike.Home); }
		int UpStep(int p) { int up = Game.Piles[p].Count - Game.Hidden[p] - 1, room = H - Row - CH - 6 - Game.Hidden[p] * DownStep; return up <= 0 ? 16 : Math.Min(16, room / up); }
		int PY(int p, int i) { if (p >= 7) return 10; int h = Game.Hidden[p]; return Row + Math.Min(i, h) * DownStep + Math.Max(0, i - h) * UpStep(p); }
		/// <summary>The pile and the card under the hand; the card is -1 on an empty place.</summary>
		bool Hit(int x, int y, out int p, out int i)
		{
			for (p = 12; p >= 0; p--) { int n = Game.Piles[p].Count; if (x < PX(p) || x >= PX(p) + CW) continue; if (p >= 7) { if (y >= 10 && y < 10 + CH) { i = n - 1; return true; } continue; } if (n == 0 && y >= Row && y < Row + CH) { i = -1; return true; } for (i = n - 1; i >= 0; i--) if (y >= PY(p, i) && y < PY(p, i) + CH) return true; } i = -1; p = -1; return false;
		}

		#endregion

		public override void Down(int x, int y, int b, bool twice)
		{
			if (Game.Won) { New(); return; } int p, i; if (b != 0 || pile >= 0 || !Hit(x, y, out p, out i)) return;
			if (p == PcKlondike.Stock) { if (Game.Turn()) { Os.Host.Sound(PcSound.Card); After(true); } return; } if (i < 0) return;
			if (twice && i == Game.Piles[p].Count - 1 && Game.GoHome(p)) { After(true); return; }
			if (Game.CanTake(p, i)) { pile = p; from = i; takeX = x - PX(p); takeY = y - PY(p, i); atX = x; atY = y; lifted = false; }
		}
		public override void Move(int x, int y) { if (pile < 0) return; if (!lifted && Math.Abs(x - atX) + Math.Abs(y - atY) < 4) return; lifted = true; atX = x; atY = y; Os.Dirty(); }
		public override void Up(int x, int y, int b)
		{
			if (b != 0 || pile < 0) return; int p = pile, f = from; bool was = lifted; pile = -1; lifted = false; Os.Dirty(); if (!was) return;
			// (where most of the card lies)
			int cx = x - takeX, cy = y - takeY, best = -1, most = 0; for (int t = 0; t < 11; t++) { int n = Game.Piles[t].Count, ty = t >= 7 ? 10 : PY(t, Math.Max(0, n - 1)), w = CW - Math.Abs(cx - PX(t)), h = CH - Math.Abs(cy - ty); if (t < 7 && cy > ty) h = Math.Max(h, CH - Math.Max(0, cy - ty - 20)); if (w <= 0 || h <= 0 || w * h <= most || !Game.CanPut(p, f, t)) continue; most = w * h; best = t; }
			if (best >= 0 && Game.Put(p, f, best)) After(true);
		}
		void After(bool sound) { if (!Begun) Begun = true; if (sound) Os.Host.Sound(PcSound.Card); Os.Dirty(); if (!Game.Won || Told) return; Told = true; party = 0; Os.Host.Sound(PcSound.Win); int s = Math.Max(1, (int)Math.Ceiling(Time)); if (Os.Data.Book.Score("c0", Os.Host.Player, s)) Os.Host.Scored("c0", s); }
		public override void Press(PcKey k) { if (k == PcKey.F2) New(); else if (k == PcKey.Undo) Back(); }
		public override bool Tick(float dt)
		{
			if (Game.Won) { party += dt; return !Small; } if (Small) return false; if (Game.Easy && pile < 0) { auto += dt; if (auto > .12f) { auto = 0; if (Send()) After(true); } } if (!Begun) return false; int was = (int)Time; Time += dt; return (int)Time != was;
		}

		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, W, H, 0x1C6E44); for (int y = 0; y < H; y += 4) for (int x = y / 4 % 2 * 4; x < W; x += 8) g.Set(x, y, 0x247A4E);
			if (Game.Won && party > .8f) { Party(g); return; }
			for (int p = 0; p < 13; p++)
			{
				int n = Game.Piles[p].Count, stop = lifted && p == pile ? from : n; if (stop == 0) { Place(g, p); continue; }
				if (p == PcKlondike.Stock) { int deep = Math.Min(3, (n + 7) / 8); for (int k = 0; k < deep; k++) g.Draw(PcArt.Card(-1), PX(p) + k * 2, 10 + k); continue; }
				if (p >= 7) { g.Draw(PcArt.Card(Game.Piles[p][stop - 1]), PX(p), 10); continue; } for (int i = 0; i < stop; i++) g.Draw(PcArt.Card(i < Game.Hidden[p] ? -1 : Game.Piles[p][i]), PX(p), PY(p, i));
			}
			if (lifted) for (int i = from; i < Game.Piles[pile].Count; i++) g.Draw(PcArt.Card(Game.Piles[pile][i]), atX - takeX, atY - takeY + (i - from) * 16);
			int s = (int)Time; g.Text(PX(2) + 4, 14, s / 60 + ":" + (s % 60).ToString("00"), 0xCFEBC8, true); g.Text(PX(2) + 4, 28, Game.Moves + " moves", 0xCFEBC8);
		}
		void Place(PcScreen g, int p) { g.Frame(PX(p), p >= 7 ? 10 : Row, CW, CH, 0x0E4A2C); g.Frame(PX(p) + 1, p >= 7 ? 11 : Row + 1, CW - 2, CH - 2, 0x2E8A5A); if (p >= 7 && p < 11) PcArt.Suit(g, p - 7, PX(p) + 16, 35, 9, 2, 0x14583A); if (p == PcKlondike.Stock) { g.Oval(PX(p) + 13, 32, 24, 24, 0x2E8A5A); g.Oval(PX(p) + 18, 37, 14, 14, 0x1C6E44); } }
		/// <summary>Won: all the cards swim by on a long wave.</summary>
		void Party(PcScreen g)
		{
			for (int i = 0; i < 52; i++) { float t = party - .8f - i * .11f; if (t < 0) continue; int x = (int)(-60 + t * 90 % (W + 120)), y = (int)(150 + Math.Sin(t * 2.1f) * 100 + Math.Sin(t * .7f) * 30); g.Draw(PcArt.Card(i % 4 * 13 + i / 4), x, y); }
			int w = 230, X = (W - w) / 2; g.Raised(X, 10, w, 48); g.Middle(X, 20, w, "All home! " + Game.Moves + " moves, " + (int)Time / 60 + ":" + ((int)Time % 60).ToString("00"), 0, true); g.Middle(X, 38, w, "A click deals new cards");
		}
	}
}
