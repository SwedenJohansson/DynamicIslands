using System;
using System.Collections.Generic;

namespace DynamicIslands.Editor
{
	/// <summary>The rules of Mines, without a window. The mines are laid at the first step, never there or right beside it (where there is room).</summary>
	public sealed class PcMinefield
	{
		public readonly int W, H, Mines; public readonly bool[] Mine, Open, Flag; public readonly int[] Near; public bool Laid, Lost, Won; public int Hit = -1, Steps; readonly Random r;
		public PcMinefield(int w, int h, int mines, Random r) { W = w; H = h; Mines = mines; Mine = new bool[w * h]; Open = new bool[w * h]; Flag = new bool[w * h]; Near = new int[w * h]; this.r = r; }
		public bool Over { get { return Lost || Won; } }
		public int Flags { get { int n = 0; foreach (bool f in Flag) if (f) n++; return n; } }
		IEnumerable<int> Round(int i) { int x = i % W, y = i / W; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) if ((a != 0 || b != 0) && x + a >= 0 && y + b >= 0 && x + a < W && y + b < H) yield return i + b * W + a; }
		void Lay(int first)
		{
			var free = new List<int>(); var not = new HashSet<int>(Round(first)) { first }; for (int i = 0; i < Mine.Length; i++) if (!not.Contains(i)) free.Add(i); if (free.Count < Mines) { free.Clear(); for (int i = 0; i < Mine.Length; i++) if (i != first) free.Add(i); }
			for (int n = 0; n < Mines; n++) { int k = r.Next(free.Count); Mine[free[k]] = true; free[k] = free[free.Count - 1]; free.RemoveAt(free.Count - 1); }
			for (int i = 0; i < Near.Length; i++) { Near[i] = 0; foreach (int j in Round(i)) if (Mine[j]) Near[i]++; } Laid = true;
		}
		/// <summary>A step on this field; on an open number whose flags are all set: on everything else round it.</summary>
		public void Step(int i)
		{
			if (Over || i < 0 || i >= Mine.Length || Flag[i]) return; if (!Laid) Lay(i);
			if (Open[i]) { if (Near[i] == 0) return; int f = 0; foreach (int j in Round(i)) if (Flag[j]) f++; if (f != Near[i]) return; foreach (int j in Round(i)) if (!Flag[j] && !Open[j]) { Uncover(j); if (Lost) return; } } else Uncover(i);
			for (int k = 0; k < Mine.Length; k++) if (!Mine[k] && !Open[k]) return; Won = true; for (int k = 0; k < Mine.Length; k++) if (Mine[k]) Flag[k] = true;
		}
		void Uncover(int i)
		{
			Steps++; if (Mine[i]) { Lost = true; Hit = i; return; } var todo = new Stack<int>(); todo.Push(i);
			while (todo.Count > 0) { int k = todo.Pop(); if (Open[k]) continue; Open[k] = true; if (Near[k] == 0) foreach (int j in Round(k)) if (!Open[j] && !Flag[j]) todo.Push(j); }
		}
		public void Mark(int i) { if (!Over && i >= 0 && i < Mine.Length && !Open[i]) Flag[i] = !Flag[i]; }
	}

	public sealed class PcMines : PcWindow
	{
		static readonly int[][] sizes = { new[] { 9, 9, 10 }, new[] { 16, 16, 40 }, new[] { 30, 16, 99 } }; static readonly string[] names = { "Small", "Medium", "Large" };
		static readonly int[] ink = { 0, 0x2048D8, 0x147828, 0xD02020, 0x141C78, 0x7A1420, 0x107880, 0x101010, 0x707070 };
		const int Cell = 16, Top = 44; public int Level; public PcMinefield Field; public float Time; bool leftDown, rightDown, face, told; int over = -1; float ticking;

		public PcMines() { Icon = "mines"; Title = "Mines"; New(0, new Random()); Menus.Add(new PcMenu("Game", () => new List<PcItem> { new PcItem("New", () => New(Level, Os.Chance), "F2"), new PcItem { Line = true }, Size(0), Size(1), Size(2), new PcItem { Line = true }, new PcItem("Best times...", () => Os.Open(new PcScores("m0", "m1", "m2"), this)), new PcItem("How to play", Help), new PcItem("Close", () => Os.Close(this)) })); }
		PcItem Size(int n) { return new PcItem(names[n] + " (" + sizes[n][0] + " x " + sizes[n][1] + ", " + sizes[n][2] + " mines)", () => New(n, Os.Chance), null, Level == n); }
		void Help() { Os.Open(new PcMessage("Mines", "mines", "Open every field that has no mine. A number says how many mines lie round it. The right button sets a flag. When all flags round a number are set, a click on the number opens the rest."), this); }
		public void New(int level, Random r)
		{
			Level = level; Field = new PcMinefield(sizes[level][0], sizes[level][1], sizes[level][2], r); Time = 0; told = false; W = Field.W * Cell + 16; H = Field.H * Cell + Top + 8; over = -1;
			if (Os != null) { X = Math.Max(0, Math.Min(X, PcOs.W - OuterW)); Y = Math.Max(0, Math.Min(Y, PcOs.DeskH - OuterH)); Os.Dirty(); }
		}
		int FX { get { return (W - Field.W * Cell) / 2; } }
		int At(int x, int y) { x -= FX; y -= Top; return x < 0 || y < 0 || x >= Field.W * Cell || y >= Field.H * Cell ? -1 : y / Cell * Field.W + x / Cell; }
		bool OnFace(int x, int y) { return x >= W / 2 - 13 && x < W / 2 + 13 && y >= 9 && y < 35; }

		public override void Down(int x, int y, int b, bool twice)
		{
			if (b == 0 && OnFace(x, y)) { face = true; return; } over = At(x, y); if (b == 0) leftDown = true; if (b == 1) { rightDown = true; if (!leftDown && over >= 0 && !Field.Open[over]) { Field.Mark(over); Os.Host.Sound(PcSound.Click); over = -1; } } if (b == 2 && over >= 0 && Field.Open[over]) Step(over);
		}
		public override void Move(int x, int y) { if (!leftDown) return; int o = At(x, y); if (o != over) { over = o; Os.Dirty(); } }
		public override void Up(int x, int y, int b)
		{
			if (b == 1) { rightDown = false; return; } if (b != 0) return; if (face) { face = false; if (OnFace(x, y)) New(Level, Os.Chance); return; } if (!leftDown) return; leftDown = false; int o = At(x, y); over = -1; if (o >= 0) Step(o);
		}
		public void Step(int i)
		{
			int had = Field.Steps; Field.Step(i); if (Field.Lost) { if (!told) { told = true; Os.Host.Sound(PcSound.Boom); } return; } if (!Field.Won) { if (Field.Steps != had) Os.Host.Sound(PcSound.Click); return; } if (told) return; told = true;
			int s = Math.Max(1, (int)Math.Ceiling(Time)); Os.Host.Sound(PcSound.Win); if (Os.Data.Book.Score("m" + Level, Os.Host.Player, s)) { Os.Host.Scored("m" + Level, s); Os.Open(new PcScores("m0", "m1", "m2"), this); }
		}
		public override void Press(PcKey k) { if (k == PcKey.F2) New(Level, Os.Chance); }
		public override bool Tick(float dt) { if (!Field.Laid || Field.Over || Small) return false; int was = (int)Time; Time = Math.Min(999, Time + dt); ticking += dt; return (int)Time != was; }

		static void Counter(PcScreen g, int x, int y, int v) { g.Fill(x, y, 44, 24, 0x101408); g.Hollow(x, y, 44, 24); string s = v < 0 ? "-" + Math.Min(99, -v).ToString("00") : Math.Min(999, v).ToString("000"); for (int i = 0; i < 3; i++) Digit(g, x + 4 + i * 13, y + 3, s[i]); }
		/// <summary>Seven bars, lit or dark.</summary>
		static readonly Dictionary<char, int> bars = new Dictionary<char, int> { ['0'] = 119, ['1'] = 36, ['2'] = 93, ['3'] = 109, ['4'] = 46, ['5'] = 107, ['6'] = 123, ['7'] = 37, ['8'] = 127, ['9'] = 111, ['-'] = 8 };
		static void Digit(PcScreen g, int x, int y, char c)
		{
			int b = bars[c]; Func<int, int> col = n => (b >> n & 1) != 0 ? 0xFFA028 : 0x3A2A10;
			g.Fill(x + 2, y, 6, 2, col(0)); g.Fill(x, y + 2, 2, 6, col(1)); g.Fill(x + 8, y + 2, 2, 6, col(2)); g.Fill(x + 2, y + 8, 6, 2, col(3)); g.Fill(x, y + 10, 2, 6, col(4)); g.Fill(x + 8, y + 10, 2, 6, col(5)); g.Fill(x + 2, y + 16, 6, 2, col(6));
		}

		public override void Draw(PcScreen g)
		{
			g.Sunken(8, 6, W - 16, 31); Counter(g, 12, 10, Field.Mines - Field.Flags); Counter(g, W - 56, 10, (int)Math.Ceiling(Time)); int fx = W / 2 - 13; if (face) g.Pushed(fx, 9, 26, 26); else g.Raised(fx, 9, 26, 26); Captain(g, fx + 3, 12);
			g.Sunken(FX, Top, Field.W * Cell, Field.H * Cell); bool chord = leftDown && over >= 0 && Field.Open[over];
			for (int i = 0; i < Field.Mine.Length; i++)
			{
				int x = FX + i % Field.W * Cell, y = Top + i / Field.W * Cell; bool mine = Field.Lost && Field.Mine[i] && !Field.Flag[i], pressed = leftDown && !Field.Over && !Field.Flag[i] && !Field.Open[i] && over >= 0 && (over == i || chord && Math.Abs(over % Field.W - i % Field.W) <= 1 && Math.Abs(over / Field.W - i / Field.W) <= 1);
				if (Field.Open[i] || mine || pressed) { g.Fill(x, y, Cell, Cell, i == Field.Hit ? 0xE8282C : 0xD0D0CC); g.Fill(x, y, Cell, 1, 0x9A9A96); g.Fill(x, y, 1, Cell, 0x9A9A96); if (mine) g.Draw(PcArt.Icon("mine", true), x, y); else if (Field.Open[i] && Field.Near[i] > 0) { string s = Field.Near[i].ToString(); g.Text(x + (Cell - PcFont.Wide(s, true)) / 2 + 1, y + 5, s, ink[Field.Near[i]], true); } continue; }
				g.Raised(x, y, Cell, Cell); if (!Field.Flag[i]) continue; g.Draw(PcArt.Icon("flag", true), x + 1, y); if (Field.Lost && !Field.Mine[i]) { g.Line(x + 2, y + 2, x + 13, y + 13, 0x8A1420, 2); g.Line(x + 13, y + 2, x + 2, y + 13, 0x8A1420, 2); }
			}
		}
		/// <summary>The captain: calm, anxious, blown up, proud.</summary>
		void Captain(PcScreen g, int x, int y)
		{
			g.Oval(x + 1, y + 4, 18, 16, Field.Lost ? 0x9C8C80 : 0xF4C49C, 0x3A2010); g.Fill(x + 1, y + 1, 18, 5, 0x1C2C5C); g.Fill(x + 4, y, 12, 2, 0x1C2C5C); g.Fill(x, y + 6, 20, 1, 0); g.Fill(x + 8, y + 2, 4, 3, 0xF8D038);
			if (Field.Lost) { for (int k = 0; k < 2; k++) { int a = x + 5 + k * 7; g.Line(a, y + 9, a + 2, y + 11, 0); g.Line(a + 2, y + 9, a, y + 11, 0); } g.Fill(x + 7, y + 16, 6, 1, 0); return; }
			if (Field.Won) { g.Fill(x + 3, y + 9, 6, 3, 0); g.Fill(x + 11, y + 9, 6, 3, 0); g.Fill(x + 3, y + 9, 14, 1, 0); g.Fill(x + 6, y + 15, 8, 1, 0); g.Set(x + 5, y + 14, 0); g.Set(x + 14, y + 14, 0); return; }
			g.Fill(x + 6, y + 9, 2, 2, 0); g.Fill(x + 12, y + 9, 2, 2, 0); if (leftDown && over >= 0) g.Oval(x + 8, y + 13, 4, 4, 0x5A1008, 0); else { g.Fill(x + 7, y + 15, 6, 1, 0); g.Set(x + 6, y + 14, 0); g.Set(x + 13, y + 14, 0); }
		}
	}

	/// <summary>The rules of Snake: a sea snake that grows with every fish; a wall or itself ends it.</summary>
	public sealed class PcSnakeGame
	{
		public readonly int W, H; readonly Random r; public readonly List<int> Body = new List<int>(); public int Fish, Gold = -1, GoldLeft, Points, Eaten; public bool Dead, Full; int dx = 1, dy; readonly Queue<int> turns = new Queue<int>(); int grow;
		public PcSnakeGame(int w, int h, Random r) { W = w; H = h; this.r = r; for (int i = 0; i < 4; i++) Body.Add(h / 2 * w + w / 4 - i); Fish = Free(); }
		public int DX { get { return dx; } } public int DY { get { return dy; } }
		int Free() { var f = new List<int>(); var on = new HashSet<int>(Body); for (int i = 0; i < W * H; i++) if (!on.Contains(i) && i != Fish && i != Gold) f.Add(i); return f.Count == 0 ? -1 : f[r.Next(f.Count)]; }
		/// <summary>0 left, 1 right, 2 up, 3 down: up to three turns wait, each for a step of its own.</summary>
		public void Turn(int way) { if (turns.Count < 3) turns.Enqueue(way); }
		public void Step()
		{
			if (Dead || Full) return;
			while (turns.Count > 0) { int t = turns.Dequeue(), x = t == 0 ? -1 : t == 1 ? 1 : 0, y = t == 2 ? -1 : t == 3 ? 1 : 0; if (x == -dx && y == -dy || x == dx && y == dy) continue; dx = x; dy = y; break; }
			int hx = Body[0] % W + dx, hy = Body[0] / W + dy; if (hx < 0 || hy < 0 || hx >= W || hy >= H) { Dead = true; return; } int to = hy * W + hx; int tail = grow > 0 ? 0 : 1; for (int i = 0; i < Body.Count - tail; i++) if (Body[i] == to) { Dead = true; return; }
			Body.Insert(0, to); if (grow > 0) grow--; else Body.RemoveAt(Body.Count - 1);
			if (Gold >= 0 && --GoldLeft <= 0) Gold = -1; if (to == Gold) { Gold = -1; Points += 50; grow += 1; }
			if (to != Fish) return; Points += 10; Eaten++; grow += 2; Fish = Free(); if (Fish < 0) { Full = true; return; } if (Eaten % 5 == 0) { Gold = Free(); GoldLeft = 45; }
		}
	}

	public sealed class PcSnake : PcWindow
	{
		const int GW = 30, GH = 20, Cell = 13, Top = 26; static readonly float[] every = { .15f, .1f, .065f }; static readonly string[] names = { "Slow", "Normal", "Fast" };
		public int Level = 1; public PcSnakeGame Game; public bool Going, Told; float wait, t;
		public PcSnake() { Icon = "snake"; Title = "Snake"; W = GW * Cell + 16; H = GH * Cell + Top + 24; Game = new PcSnakeGame(GW, GH, new Random()); Menus.Add(new PcMenu("Game", () => new List<PcItem> { new PcItem("New", New, "F2"), new PcItem(Going ? "Pause" : "Go on", () => Going = !Going && !Game.Dead, "Space"), new PcItem { Line = true }, Speed(0), Speed(1), Speed(2), new PcItem { Line = true }, new PcItem("Best results...", () => Os.Open(new PcScores("k0", "k1", "k2"), this)), new PcItem("Close", () => Os.Close(this)) })); }
		PcItem Speed(int n) { return new PcItem(names[n], () => { Level = n; New(); }, null, Level == n); }
		public void New() { Game = new PcSnakeGame(GW, GH, Os.Chance); Going = Told = false; wait = 0; Os.Dirty(); }
		void Way(int w) { if (Game.Dead || Game.Full) return; if (!Going) { Going = true; if (Game.Body.Count == 4 && Game.Points == 0 && w == 0) return; } Game.Turn(w); }
		public override void Press(PcKey k) { switch (k) { case PcKey.Left: Way(0); break; case PcKey.Right: Way(1); break; case PcKey.Up: Way(2); break; case PcKey.Down: Way(3); break; case PcKey.F2: New(); break; case PcKey.Enter: if (Game.Dead) New(); break; } }
		public override void Type(char c) { switch (char.ToLowerInvariant(c)) { case 'a': Way(0); break; case 'd': Way(1); break; case 'w': Way(2); break; case 's': Way(3); break; case ' ': case 'p': if (Game.Dead) New(); else Going = !Going; break; } }
		public override void Down(int x, int y, int b, bool twice) { if (Game.Dead) New(); else Going = !Going; }
		public override void Left() { Going = false; }
		public override bool Tick(float dt)
		{
			t += dt; if (!Going) return false; if (!Front || Small) { Going = false; return true; } wait += dt; bool moved = false;
			while (wait >= every[Level] && Going) { wait -= every[Level]; int had = Game.Points; Game.Step(); moved = true; if (Game.Points > had) Os.Host.Sound(PcSound.Eat); if (Game.Dead || Game.Full) End(); } return moved;
		}
		void End() { Going = false; if (Told) return; Told = true; Os.Host.Sound(PcSound.Lose); if (Game.Points > 0 && Os.Data.Book.Score("k" + Level, Os.Host.Player, Game.Points)) { Os.Host.Scored("k" + Level, Game.Points); Os.Open(new PcScores("k0", "k1", "k2"), this); } }

		public override void Draw(PcScreen g)
		{
			IList<PcBook.Best> best = Os.Data.Book.In("k" + Level); g.Text(9, 9, "Points: " + Game.Points, 0, true); g.Right(W - 8, 9, best.Count > 0 ? "Best: " + best[0].Value + " (" + best[0].Name + ")" : names[Level], PcLook.Shade); int gx = 8, gy = Top; g.Sunken(gx, gy, GW * Cell, GH * Cell);
			PcScreen.Place p = g.Go(gx, gy, GW * Cell, GH * Cell); for (int y = 0; y < GH; y++) for (int x = 0; x < GW; x++) g.Fill(x * Cell, y * Cell, Cell, Cell, (x + y & 1) == 0 ? 0x0F4E7E : 0x115688);
			for (int i = 0; i < 14; i++) { int x = i * 83 % (GW * Cell), y = i * 57 % (GH * Cell); g.Line(x, y, x + 3, y - 2, 0x2C78AC); g.Line(x + 3, y - 2, x + 7, y, 0x2C78AC); }
			Fish(g, Game.Fish, 0xF08A24, 0x7A3008); if (Game.Gold >= 0 && (Game.GoldLeft > 12 || Game.GoldLeft % 2 == 0)) Fish(g, Game.Gold, 0xFFE840, 0x8A6A08);
			int c1 = Game.Dead ? 0x8C9C8C : 0x46C040, c2 = Game.Dead ? 0x74847A : 0x2E9C34;
			for (int i = Game.Body.Count - 1; i >= 0; i--) { int x = Game.Body[i] % GW * Cell, y = Game.Body[i] / GW * Cell, s = i == Game.Body.Count - 1 && i > 2 ? 3 : i == Game.Body.Count - 2 && i > 2 ? 2 : 1; int c = i % 3 == 0 ? 0xF8E23A : i % 2 == 0 ? c1 : c2; if (Game.Dead && c == 0xF8E23A) c = 0xB8B08C; g.Fill(x + s, y + s, Cell - 2 * s, Cell - 2 * s, c); if (i > 0) { int nx = Game.Body[i - 1] % GW * Cell, ny = Game.Body[i - 1] / GW * Cell; g.Fill((x + nx) / 2 + 3, (y + ny) / 2 + 3, Cell - 6, Cell - 6, c); } }
			int hx = Game.Body[0] % GW * Cell, hy = Game.Body[0] / GW * Cell, dx = Game.DX, dy = Game.DY; g.Fill(hx, hy, Cell, Cell, c1); g.Frame(hx, hy, Cell, Cell, 0x0E4A1C); int ex = hx + 5 + dx * 3, ey = hy + 5 + dy * 3; g.Fill(ex + dy * 3, ey + dx * 3, 3, 3, 0xFFFFFF); g.Fill(ex - dy * 3, ey - dx * 3, 3, 3, 0xFFFFFF); g.Fill(ex + dy * 3 + 1, ey + dx * 3 + 1, 1, 1, 0); g.Fill(ex - dy * 3 + 1, ey - dx * 3 + 1, 1, 1, 0);
			if (!Going) { string a = Game.Full ? "The sea is empty. You win!" : Game.Dead ? "Ouch! " + Game.Points + " points" : Game.Points == 0 ? "Press an arrow key" : "Pause", b = Game.Dead ? "Space or a click: once more" : Game.Points == 0 ? "Eat the fish, not yourself" : "Space or a click goes on"; int w = Math.Max(PcFont.Wide(a, true), PcFont.Wide(b)) + 30, x = (GW * Cell - w) / 2; g.Raised(x, 104, w, 46); g.Middle(x, 114, w, a, 0, true); g.Middle(x, 130, w, b); }
			g.Back(p); g.Text(9, H - 14, "Arrow keys or W, A, S, D. A golden fish is worth five, but gone soon.", PcLook.Shade);
		}
		static void Fish(PcScreen g, int at, int c, int rim) { if (at < 0) return; int x = at % GW * Cell, y = at / GW * Cell; g.Poly(c, rim, x + 8, y + 6, x + 12, y + 2, x + 12, y + 10); g.Oval(x, y + 2, 10, 9, c, rim); g.Fill(x + 2, y + 5, 2, 2, 0xFFFFFF); g.Set(x + 2, y + 5, 0); }
	}
}
