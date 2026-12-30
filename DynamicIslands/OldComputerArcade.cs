using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	#region Cargo

	/// <summary>The rules of Cargo: crates come down into a hold eleven wide; a full row goes overboard; when they reach the deck it is over. No call into Unity.</summary>
	public sealed class PcCargoGame
	{
		public const int W = 11, H = 18; public readonly int[] Hold = new int[W * H]; public int Kind, Next, X, Y, Rows, Points; public bool Over; public int[] Cells; readonly Random r; readonly List<int> bag = new List<int>();
		/// <summary>Each as a square of letters: crates of three and four, and a lone barrel that fills a hole.</summary>
		static readonly string[] shapes = { "....####........", "####", ".#.###...", "..####...", "#..###...", ".####....", "##..##...", "#.##", "...###...", "#" };
		public static int Kinds { get { return shapes.Length; } }
		public PcCargoGame(Random r) { this.r = r; Next = Pick(); New(); }
		int Pick() { if (bag.Count == 0) { for (int i = 0; i < shapes.Length - 1; i++) bag.Add(i); if (r.Next(2) == 0) bag.Add(shapes.Length - 1); } int k = r.Next(bag.Count), v = bag[k]; bag.RemoveAt(k); return v; }
		static int Side(int[] c) { return (int)Math.Round(Math.Sqrt(c.Length)); }
		public static int[] Shape(int kind) { return shapes[kind].Select(c => c == '#' ? 1 : 0).ToArray(); }
		public int Size { get { return Side(Cells); } }
		public int Level { get { return Math.Min(14, Rows / 8); } }
		/// <summary>Seconds a crate takes for a row.</summary>
		public float Pace { get { return .75f * (float)Math.Pow(.84, Level); } }
		void New() { Kind = Next; Next = Pick(); Cells = Shape(Kind); int n = Size; X = (W - n) / 2; Y = -1; while (!Fits(Cells, X, Y) && Y > -3) Y--; if (Enumerable.Range(0, n * n).Any(i => Cells[i] != 0 && !Fits(Cells, X, Y))) Over = true; }
		bool Fits(int[] c, int x, int y) { int n = Side(c); for (int i = 0; i < c.Length; i++) if (c[i] != 0) { int a = x + i % n, b = y + i / n; if (a < 0 || a >= W || b >= H || b >= 0 && Hold[b * W + a] != 0) return false; } return true; }
		public bool Shift(int by) { if (Over || !Fits(Cells, X + by, Y)) return false; X += by; return true; }
		public bool Turn() { if (Over) return false; int n = Size; var t = new int[n * n]; for (int i = 0; i < t.Length; i++) t[i % n * n + (n - 1 - i / n)] = Cells[i]; foreach (int k in new[] { 0, 1, -1, 2, -2 }) if (Fits(t, X + k, Y)) { Cells = t; X += k; return true; } if (Fits(t, X, Y - 1)) { Cells = t; Y--; return true; } return false; }
		/// <summary>One row down. False: it lies now.</summary>
		public bool Down() { if (Over) return false; if (Fits(Cells, X, Y + 1)) { Y++; return true; } Lie(); return false; }
		public int Floor { get { int y = Y; while (Fits(Cells, X, y + 1)) y++; return y; } }
		public void Drop() { if (Over) return; int f = Floor; Points += f - Y; Y = f; Lie(); }
		/// <summary>The rows that are full and go overboard next (Clear).</summary>
		public readonly List<int> Full = new List<int>();
		void Lie() { int n = Size; bool above = false; for (int i = 0; i < Cells.Length; i++) if (Cells[i] != 0) { int b = Y + i / n; if (b < 0) { above = true; continue; } Hold[b * W + X + i % n] = Kind + 1; } Full.Clear(); for (int y = 0; y < H; y++) { bool f = true; for (int x = 0; x < W; x++) if (Hold[y * W + x] == 0) { f = false; break; } if (f) Full.Add(y); } if (above && Full.Count == 0) { Over = true; return; } if (Full.Count == 0) New(); }
		public void Clear() { if (Full.Count == 0) return; Points += new[] { 0, 10, 30, 60, 100 }[Math.Min(4, Full.Count)] * (Level + 1); foreach (int y in Full) { for (int k = y; k > 0; k--) Array.Copy(Hold, (k - 1) * W, Hold, k * W, W); Array.Clear(Hold, 0, W); } Rows += Full.Count; Full.Clear(); New(); }
		public int Height { get { for (int i = 0; i < Hold.Length; i++) if (Hold[i] != 0) return H - i / W; return 0; } }
	}

	/// <summary>Cargo: stow the crates; the ship lies the deeper the higher they are piled.</summary>
	public sealed class PcCargo : PcWindow
	{
		const int Cell = 17, GX = 10, GY = 10; public PcCargoGame Game; public bool Going; float fall, slide, burn, t; int way; bool told;
		public PcCargo() { Icon = "cargo"; Title = "Cargo"; W = PcCargoGame.W * Cell + 146; H = PcCargoGame.H * Cell + 20; Game = new PcCargoGame(new Random()); Menus.Add(new PcMenu("Game", () => new List<PcItem> { new PcItem("New", New, "F2"), new PcItem(Going ? "Pause" : "Go on", () => Going = !Going && !Game.Over, "P"), new PcItem { Line = true }, new PcItem("Best results...", () => Os.Open(new PcScores("g0"), this)), new PcItem("Close", () => Os.Close(this)) })); }
		public void New() { Game = new PcCargoGame(Os.Chance); Going = true; told = false; fall = burn = 0; Os.Dirty(); }
		public override void Left() { Going = false; }
		public override void Press(PcKey k)
		{
			if (k == PcKey.F2) { New(); return; } if (!Going) { if (k == PcKey.Enter || k == PcKey.Down || k == PcKey.Up || k == PcKey.Left || k == PcKey.Right) { if (Game.Over) { if (k == PcKey.Enter) New(); } else Going = true; } return; } if (burn > 0f) return;
			switch (k) { case PcKey.Left: case PcKey.Right: if (slide <= 0f) Game.Shift(k == PcKey.Left ? -1 : 1); break; case PcKey.Up: if (Game.Turn()) Os.Host.Sound(PcSound.Card); break; case PcKey.Down: if (!Os.Held[3] || fall < .05f) Fall(); break; case PcKey.Enter: Drop(); break; }
		}
		public override void Type(char c) { switch (char.ToLowerInvariant(c)) { case 'a': Press(PcKey.Left); break; case 'd': Press(PcKey.Right); break; case 'w': Press(PcKey.Up); break; case 's': Press(PcKey.Down); break; case ' ': if (Going) Drop(); else if (Game.Over) New(); else Going = true; break; case 'p': Going = !Going && !Game.Over; break; } }
		public override void Down(int x, int y, int b, bool twice) { if (Game.Over) New(); else Going = true; }
		void Drop() { if (burn > 0f || Game.Over) return; Game.Drop(); Lay(); }
		void Fall() { fall = 0f; if (!Game.Down()) Lay(); }
		void Lay() { fall = 0f; if (Game.Full.Count > 0) { burn = .3f; Os.Host.Sound(PcSound.Row); } else Os.Host.Sound(Game.Over ? PcSound.Lose : PcSound.Knock); if (Game.Over) End(); }
		void End() { Going = false; if (told) return; told = true; if (Game.Points > 0 && Os.Data.Book.Score("g0", Os.Host.Player, Game.Points)) { Os.Host.Scored("g0", Game.Points); Os.Open(new PcScores("g0"), this); } }
		public override bool Tick(float dt)
		{
			int bob = (int)(t * 4); t += dt; bool d = (int)(t * 4) != bob; if (!Going) return d; if (!Front || Small) { Going = false; return true; } if (burn > 0f) { burn -= dt; if (burn <= 0f) { Game.Clear(); if (Game.Over) End(); } return true; }
			int w = Os.Held[0] == Os.Held[1] ? 0 : Os.Held[0] ? -1 : 1; if (w != way || w == 0) { way = w; slide = 0f; hold = 0f; } else { hold += dt; if (hold > .18f) { slide += dt; while (slide > .045f) { slide -= .045f; d |= Game.Shift(w); } slide += .0001f; } }
			fall += dt; float pace = Os.Held[3] ? Math.Min(.045f, Game.Pace) : Game.Pace; while (fall >= pace && burn <= 0f && Going) { fall -= pace; if (!Game.Down()) { Lay(); break; } d = true; } return d || burn > 0f;
		}
		float hold;

		static readonly int[] paint = { 0, 0x3C9CC8, 0xD8A03C, 0x8E5CB4, 0xE07A2C, 0x3C62B8, 0x58A848, 0xC83C3C, 0xC8B890, 0x48B0A0, 0x9A5A24 };
		internal static void Crate(PcScreen g, int x, int y, int s, int kind, bool ghost = false)
		{
			int c = paint[kind]; if (ghost) { g.Frame(x + 1, y + 1, s - 2, s - 2, c); return; } if (kind == PcCargoGame.Kinds) { g.Oval(x + 1, y, s - 2, s, c, 0x3A2008); g.Fill(x + 2, y + 4, s - 4, 1, 0x3A2008); g.Fill(x + 2, y + s - 5, s - 4, 1, 0x3A2008); g.Fill(x + 5, y + 2, 2, s - 5, 0xC88444); return; }
			g.Fill(x, y, s, s, c); g.Fill(x, y, s, 2, Lit(c, 50)); g.Fill(x, y, 2, s, Lit(c, 50)); g.Fill(x, y + s - 2, s, 2, Lit(c, -60)); g.Fill(x + s - 2, y, 2, s, Lit(c, -60)); g.Frame(x + 4, y + 4, s - 8, s - 8, Lit(c, -35)); g.Line(x + 5, y + s - 6, x + s - 6, y + 5, Lit(c, -35));
		}
		internal static int Lit(int c, int by) { int r = 0; for (int s = 0; s < 24; s += 8) r |= Math.Max(0, Math.Min(255, (c >> s & 255) + by)) << s; return r; }
		public override void Draw(PcScreen g)
		{
			int gw = PcCargoGame.W * Cell, gh = PcCargoGame.H * Cell; g.Sunken(GX, GY, gw, gh); PcScreen.Place p = g.Go(GX, GY, gw, gh); g.Fill(0, 0, gw, gh, 0x2A2420); for (int x = 0; x < PcCargoGame.W; x++) g.Fill(x * Cell, 0, 1, gh, 0x36302A);
			for (int i = 0; i < Game.Hold.Length; i++) if (Game.Hold[i] != 0) { int row = i / PcCargoGame.W; int x = i % PcCargoGame.W * Cell; if (burn > 0f && Game.Full.Contains(row)) { int off = (int)((.3f - burn) * (.3f - burn) * 2600); g.Fill(0 + x, row * Cell, Cell, Cell, 0x4A4038); x += off; } Crate(g, x, row * Cell, Cell, Game.Hold[i]); }
			if (!Game.Over && burn <= 0f) { int n = Game.Size, f = Game.Floor; for (int i = 0; i < n * n; i++) if (Game.Cells[i] != 0) { if (f > Game.Y) Crate(g, (Game.X + i % n) * Cell, (f + i / n) * Cell, Cell, Game.Kind + 1, true); } for (int i = 0; i < n * n; i++) if (Game.Cells[i] != 0) Crate(g, (Game.X + i % n) * Cell, (Game.Y + i / n) * Cell, Cell, Game.Kind + 1); }
			if (!Going) { string a = Game.Over ? "The hold is full" : Game.Points == 0 && Game.Rows == 0 ? "Stow the cargo" : "Pause", b = Game.Over ? "Space: another ship" : "Space goes on"; g.Raised(18, 120, gw - 36, 46); g.Middle(18, 130, gw - 36, a, 0, true); g.Middle(18, 146, gw - 36, b); } g.Back(p);
			int sx = GX + gw + 12, sw = W - sx - 8; g.Text(sx, 14, "Next:"); g.Fill(sx, 26, sw, 62, 0x2A2420); g.Sunken(sx, 26, sw, 62); int[] c = PcCargoGame.Shape(Game.Next); int m = (int)Math.Round(Math.Sqrt(c.Length)); int minY = Enumerable.Range(0, c.Length).Where(i => c[i] != 0).Min(i => i / m), maxY = Enumerable.Range(0, c.Length).Where(i => c[i] != 0).Max(i => i / m), minX = Enumerable.Range(0, c.Length).Where(i => c[i] != 0).Min(i => i % m), maxX = Enumerable.Range(0, c.Length).Where(i => c[i] != 0).Max(i => i % m); for (int i = 0; i < c.Length; i++) if (c[i] != 0) Crate(g, sx + (sw - (maxX - minX + 1) * Cell) / 2 + (i % m - minX) * Cell, 26 + (62 - (maxY - minY + 1) * Cell) / 2 + (i / m - minY) * Cell, Cell, Game.Next + 1);
			g.Text(sx, 100, "Points"); g.Right(W - 8, 100, Game.Points.ToString(), 0, true); g.Text(sx, 114, "Rows"); g.Right(W - 8, 114, Game.Rows.ToString(), 0, true); g.Text(sx, 128, "Knots"); g.Right(W - 8, 128, (Game.Level + 1).ToString(), 0, true); IList<PcBook.Best> l = Os.Data.Book.In("g0"); if (l.Count > 0) { g.Text(sx, 146, "Best: " + l[0].Value, PcLook.Shade); g.Text(sx, 158, PcFont.Fit("by " + l[0].Name, sw), PcLook.Shade); }
			// (the ship: it lies deeper with every row)
			int hy = 176, hh = 82; p = g.Go(sx, hy, sw, hh); g.Fill(0, 0, sw, hh, 0xA8DCF0); int deep = Game.Over ? 40 : Game.Height * 13 / PcCargoGame.H, sy = 26 + deep + (Math.Sin(t * 1.7) > 0 ? 1 : 0); g.Fill(66, sy - 18, 14, 18, 0xE8542C); g.Fill(66, sy - 14, 14, 4, 0xFFFFFF); g.Fill(84, sy - 12, 22, 14, 0xF4EBD2); g.Fill(88, sy - 9, 5, 5, 0x3A6CA8); g.Fill(97, sy - 9, 5, 5, 0x3A6CA8); for (int i = 0; i < Math.Min(6, (Game.Height + 1) / 2); i++) Crate(g, 16 + i % 3 * 15, sy - 14 - i / 3 * 14 + 1, 14, 1 + i * 3 % 9); g.Poly(0x7A2A1C, 0x2A0C08, 4, sy, 112, sy, 102, sy + 26, 16, sy + 26); g.Fill(8, sy + 4, 100, 3, 0xF4EBD2); for (int x = 0; x < sw; x++) { int a = (int)Math.Round(Math.Sin(x * .16 + t * 2.4) * 2); g.Fill(x, 50 + a, 1, 40, 0x1C5CB0); g.Fill(x, 50 + a, 1, 2, 0xE8F6FF); } g.Back(p); g.Hollow(sx, hy, sw, hh);
			g.Text(sx, H - 48, "Arrows: move, turn", PcLook.Shade); g.Text(sx, H - 36, "Down: faster", PcLook.Shade); g.Text(sx, H - 24, "Space: let go", PcLook.Shade);
		}
	}

	#endregion

	#region Barnacles

	/// <summary>The rules of Barnacles: a cannon ball, a raft that throws it back, and what grows on the hull. No call into Unity.</summary>
	public sealed class PcReefGame
	{
		public const int W = 396, H = 300, BW = 33, BH = 15, Cols = 12, Rows = 10, Top = 26; public const float R = 4.5f, RaftY = H - 20f;
		public sealed class Ball { public float X, Y, VX, VY; public bool Stuck; } public sealed class Gift { public float X, Y; public int Kind; /* 0 wide, 1 three balls, 2 slow, 3 a life, 4 hook: catches the ball */ }
		public readonly int[] Wall = new int[Cols * Rows]; public readonly List<Ball> Balls = new List<Ball>(); public readonly List<Gift> Gifts = new List<Gift>(); public float X = W / 2f, Wide = 62f, WideLeft, SlowLeft; public int Lives = 3, Points, Level = 1, Streak; public bool Over, Done; public readonly List<int[]> Hits = new List<int[]>(); readonly Random r;
		/// <summary>1-4 shells (a hit), 5 a barnacle (two), 6 the same, cracked, 7 an anchor (never breaks).</summary>
		static readonly string[] levels = {
			"............,.1111111111.,.2222222222.,.3333333333.,.4444444444.",
			"1..........1,12........21,123......321,1234....4321,12341..14321,1234....4321,123......321",
			"....1111....,..11222211..,.1123333211.,.1235555321.,.1123333211.,..11222211..,....1111....",
			"555555555555,1.2.3.44.3.2.1,.1.2.3..3.2.1.,1.2.3.44.3.2.1,.1.2.3..3.2.1.,444444444444",
			"..3......3..,...3....3...,..33333333..,.3355335533.,333333333333,3.33333333.3,3.3......3.3,...33..33...",
			"7..........7,.2222222222.,.2........2.,.2.555555.2.,.2.511115.2.,.2.555555.2.,.2........2.,.2222222222.",
			"44.44.44.44.,.55.55.55.55,33.33.33.33.,.22.22.22.22,11.11.11.11.,7...7...7..7",
			"5....55....5,.5..5445..5.,..554334455..,..54322345..,.5432112345.,..54322345..,..554334455..,.5..5445..5.,5....55....5" };
		public PcReefGame(Random r) { this.r = r; Build(); }
		public static int Levels { get { return levels.Length; } }
		void Build() { Array.Clear(Wall, 0, Wall.Length); string[] l = levels[(Level - 1) % levels.Length].Split(','); for (int y = 0; y < l.Length && y < Rows; y++) { int off = (l[y].Length - Cols) / 2; for (int x = 0; x < Cols; x++) { char c = x + off < l[y].Length ? l[y][x + off] : '.'; Wall[y * Cols + x] = c == '.' ? 0 : c - '0'; } } Balls.Clear(); Gifts.Clear(); WideLeft = SlowLeft = 0f; Serve(); }
		void Serve() { Balls.Add(new Ball { Stuck = true, X = X + 8, Y = RaftY - R }); Streak = 0; }
		public float Speed { get { return Math.Min(330f, 200f + 14f * (Level - 1) + Math.Min(60f, Points / 60f)) * (SlowLeft > 0f ? .62f : 1f); } }
		public float Reach { get { return (WideLeft > 0f ? 96f : Wide) / 2f; } }
		public void Go() { foreach (Ball b in Balls) if (b.Stuck) { b.Stuck = false; Aim(b); } }
		void Aim(Ball b) { float a = Math.Max(-1f, Math.Min(1f, (b.X - X) / Reach)) * 1.05f, v = Speed; b.VX = (float)Math.Sin(a) * v; b.VY = -(float)Math.Cos(a) * v; }
		public int Left { get { int n = 0; foreach (int w in Wall) if (w != 0 && w != 7) n++; return n; } }

		/// <summary>What was heard: 1 a wall, the raft or an anchor, 2 a shell, 4 a gift, 8 a ball lost.</summary>
		public int Step(float dt)
		{
			if (Over || Done) return 0; int heard = 0; WideLeft -= dt; SlowLeft -= dt; X = Math.Max(Reach, Math.Min(W - Reach, X)); float v = Speed;
			for (int i = Balls.Count - 1; i >= 0; i--)
			{
				Ball b = Balls[i]; if (b.Stuck) { b.X = Math.Max(R, Math.Min(W - R, X + 8)); b.Y = RaftY - R; continue; } float len = (float)Math.Sqrt(b.VX * b.VX + b.VY * b.VY); b.VX *= v / len; b.VY *= v / len; if (Math.Abs(b.VY) < v * .18f) b.VY = (b.VY < 0 ? -1 : 1) * v * .18f;
				int n = Math.Max(1, (int)Math.Ceiling(v * dt / 3f)); for (int k = 0; k < n; k++) { float s = dt / n; b.X += b.VX * s; heard |= Bump(b, true); b.Y += b.VY * s; heard |= Bump(b, false); if (b.X < R) { b.X = R; b.VX = Math.Abs(b.VX); heard |= 1; } if (b.X > W - R) { b.X = W - R; b.VX = -Math.Abs(b.VX); heard |= 1; } if (b.Y < R) { b.Y = R; b.VY = Math.Abs(b.VY); heard |= 1; } if (b.VY > 0 && b.Y >= RaftY - R && b.Y < RaftY + 5 && Math.Abs(b.X - X) < Reach + R) { b.Y = RaftY - R; Aim(b); Streak = 0; heard |= 1; } }
				if (b.Y > H + 10) { Balls.RemoveAt(i); heard |= 8; }
			}
			for (int i = Gifts.Count - 1; i >= 0; i--) { Gift g = Gifts[i]; g.Y += 78f * dt; if (g.Y > RaftY - 8 && g.Y < RaftY + 12 && Math.Abs(g.X - X) < Reach + 8) { Gifts.RemoveAt(i); heard |= 4; Points += 25; Take(g.Kind); } else if (g.Y > H + 10) Gifts.RemoveAt(i); }
			if (Left == 0) { Done = true; Points += 200; return heard; } if (Balls.Count == 0) { Lives--; Gifts.Clear(); WideLeft = SlowLeft = 0f; if (Lives <= 0) Over = true; else Serve(); } return heard;
		}
		void Take(int kind) { if (kind == 0) WideLeft = 18f; else if (kind == 2) SlowLeft = 12f; else if (kind == 3) Lives = Math.Min(5, Lives + 1); else if (Balls.Count > 0) { Ball b = Balls[0]; if (b.Stuck) Go(); for (int s = -1; s <= 1; s += 2) if (Balls.Count < 9) { double a = Math.Atan2(b.VY, b.VX) + s * .45; float v = Speed; Balls.Add(new Ball { X = b.X, Y = b.Y, VX = (float)Math.Cos(a) * v, VY = (float)Math.Sin(a) * v }); } } }
		int Bump(Ball b, bool side)
		{
			int x0 = Math.Max(0, (int)((b.X - R) / BW)), x1 = Math.Min(Cols - 1, (int)((b.X + R) / BW)), y0 = (int)Math.Floor((b.Y - R - Top) / BH), y1 = (int)Math.Floor((b.Y + R - Top) / BH);
			for (int y = Math.Max(0, y0); y <= y1 && y < Rows; y++) for (int x = x0; x <= x1; x++)
			{
				int at = y * Cols + x, w = Wall[at]; if (w == 0) continue; if (side) { bool right = b.VX > 0; b.X = right ? x * BW - R - .01f : (x + 1) * BW + R + .01f; b.VX = -b.VX; } else { bool down = b.VY > 0; b.Y = down ? Top + y * BH - R - .01f : Top + (y + 1) * BH + R + .01f; b.VY = -b.VY; }
				if (w == 7) return 1; if (w == 5) { Wall[at] = 6; Points += 5; Hits.Add(new[] { at, 5 }); return 1; } Wall[at] = 0; Streak++; Points += 10 + Math.Min(40, Streak * 2 - 2); Hits.Add(new[] { at, w }); if (r.Next(100) < 13 && Gifts.Count < 3) { int k = r.Next(10); Gifts.Add(new Gift { X = x * BW + BW / 2f, Y = Top + y * BH + 8, Kind = k < 3 ? 0 : k < 6 ? 1 : k < 9 ? 2 : 3 }); } return 2;
			}
			return 0;
		}
		public void NextLevel() { Level++; Done = false; Build(); }
	}

	/// <summary>Barnacles: scrape the hull with a cannon ball.</summary>
	public sealed class PcReef : PcWindow
	{
		const int GX = 8, GY = 28; public PcReefGame Game; public bool Going, Started; float t, rest; bool told; readonly List<float[]> bits = new List<float[]>();
		public PcReef() { Icon = "reef"; Title = "Barnacles"; W = PcReefGame.W + 16; H = PcReefGame.H + GY + 20; Game = new PcReefGame(new Random()); Menus.Add(new PcMenu("Game", () => new List<PcItem> { new PcItem("New", New, "F2"), new PcItem(Going ? "Pause" : "Go on", () => Going = !Going && !Game.Over, "P"), new PcItem { Line = true }, new PcItem("Best results...", () => Os.Open(new PcScores("b0"), this)), new PcItem("Close", () => Os.Close(this)) })); }
		public void New() { Game = new PcReefGame(Os.Chance); Going = Started = true; told = false; bits.Clear(); Os.Dirty(); }
		public override void Left() { Going = false; }
		void Fire() { if (Game.Over) New(); else if (!Going) { Going = Started = true; } else Game.Go(); }
		public override void Move(int x, int y) { if (Going) { Game.X = x - GX; } }
		public override void Down(int x, int y, int b, bool twice) { Move(x, y); Fire(); }
		public override void Press(PcKey k) { if (k == PcKey.F2) New(); else if (k == PcKey.Enter || k == PcKey.Up) Fire(); else if ((k == PcKey.Left || k == PcKey.Right) && !Os.Held[0] && !Os.Held[1]) Game.X += k == PcKey.Left ? -22 : 22; }
		public override void Type(char c) { if (c == ' ') Fire(); else if (c == 'p' || c == 'P') Going = !Going && !Game.Over; }
		public override string Hand(int x, int y) { return Going && x >= GX && x < GX + PcReefGame.W && y >= GY ? "none" : null; }
		public override bool Tick(float dt)
		{
			t += dt; if (!Going) return false; if (!Front || Small) { Going = false; return true; } float by = (Os.Held[0] ? -1 : 0) + (Os.Held[1] ? 1 : 0); Game.X += by * 340f * dt;
			int h = Game.Step(dt); if ((h & 2) != 0) Os.Host.Sound(PcSound.Pop); else if ((h & 1) != 0) Os.Host.Sound(PcSound.Knock); if ((h & 4) != 0) Os.Host.Sound(PcSound.Eat); if ((h & 8) != 0) Os.Host.Sound(Game.Over ? PcSound.Lose : PcSound.Splash);
			foreach (int[] x in Game.Hits) for (int i = 0; i < 5; i++) bits.Add(new[] { x[0] % 12 * 33 + 6 + i * 5, PcReefGame.Top + x[0] / 12 * 15 + 7, (i - 2) * 26f, -40f - i % 3 * 20, .5f, x[1] }); Game.Hits.Clear(); for (int i = bits.Count - 1; i >= 0; i--) { float[] b = bits[i]; b[0] += b[2] * dt; b[1] += b[3] * dt; b[3] += 320f * dt; b[4] -= dt; if (b[4] <= 0f) bits.RemoveAt(i); }
			if (Game.Done) { if (rest <= 0f) { rest = 1.6f; Os.Host.Sound(PcSound.Win); } else { rest -= dt; if (rest <= 0f) Game.NextLevel(); } } if (Game.Over) End(); return true;
		}
		void End() { Going = false; if (told) return; told = true; if (Game.Points > 0 && Os.Data.Book.Score("b0", Os.Host.Player, Game.Points)) { Os.Host.Scored("b0", Game.Points); Os.Open(new PcScores("b0"), this); } }

		static readonly int[] paint = { 0, 0xF08CA8, 0xF8C860, 0x78C8E8, 0x98D878, 0xA8A49A, 0x8C887E, 0x4A4E56 };
		static void Shell(PcScreen g, int x, int y, int k)
		{
			const int w = 33, h = 15; int c = paint[k]; if (k == 7) { g.Fill(x + 1, y + 1, w - 2, h - 2, c); g.Fill(x + 1, y + 1, w - 2, 2, 0x7A808C); g.Fill(x + 15, y + 3, 3, 9, 0xB8BEC8); g.Fill(x + 12, y + 4, 9, 2, 0xB8BEC8); g.Line(x + 10, y + 8, x + 16, y + 12, 0xB8BEC8); g.Line(x + 16, y + 12, x + 22, y + 8, 0xB8BEC8); return; }
			if (k >= 5) { g.Fill(x + 1, y + 1, w - 2, h - 2, c); g.Fill(x + 1, y + h - 3, w - 2, 2, 0x5E5A50); for (int i = 0; i < 3; i++) { int cx = x + 4 + i * 10; g.Poly(0xD4D0C4, 0x5E5A50, cx, y + 11, cx + 2, y + 3, cx + 5, y + 3, cx + 7, y + 11); g.Fill(cx + 3, y + 4, 2, 2, 0x3A3630); } if (k == 6) { g.Line(x + 8, y + 1, x + 13, y + 7, 0x2A2620); g.Line(x + 13, y + 7, x + 11, y + 13, 0x2A2620); g.Line(x + 13, y + 7, x + 22, y + 10, 0x2A2620); } return; }
			g.Fill(x + 2, y + 1, w - 4, h - 2, c); g.Fill(x + 1, y + 2, w - 2, h - 4, c); g.Fill(x + 3, y + 1, w - 6, 2, PcCargo.Lit(c, 45)); g.Fill(x + 2, y + h - 3, w - 4, 2, PcCargo.Lit(c, -55)); for (int i = 1; i < 5; i++) g.Fill(x + i * 6 + 1, y + 4, 1, h - 7, PcCargo.Lit(c, -30));
		}
		public override void Draw(PcScreen g)
		{
			g.Text(9, 10, "Points: " + Game.Points, 0, true); g.Middle(0, 10, W, "Hull " + Game.Level); for (int i = 0; i < Game.Lives; i++) { int x = W - 22 - i * 18; g.Fill(x, 13, 14, 4, 0xB07838); g.Frame(x, 13, 14, 4, 0x4A2A0C); g.Fill(x + 6, 7, 1, 6, 0); g.Poly(0xF4EBD2, 0, x + 7, 6, x + 12, 12, x + 7, 12); }
			g.Sunken(GX, GY, PcReefGame.W, PcReefGame.H); PcScreen.Place p = g.Go(GX, GY, PcReefGame.W, PcReefGame.H); for (int y = 0; y < PcReefGame.H; y += 20) g.Fill(0, y, PcReefGame.W, 20, PcCargo.Lit(0x0C3A5C, y / 12)); g.Fill(0, 0, PcReefGame.W, 12, 0x6A3418); for (int x = 0; x < PcReefGame.W; x += 36) g.Fill(x, 0, 1, 12, 0x3A1A08); g.Fill(0, 12, PcReefGame.W, 2, 0x3A1A08); for (int i = 0; i < 12; i++) { int bx = i * 71 % PcReefGame.W, by = PcReefGame.H - (int)(t * (12 + i % 4 * 5) + i * 47) % PcReefGame.H; g.Frame(bx, by, 3 + i % 2, 3 + i % 2, 0x3C7CA0); }
			for (int i = 0; i < Game.Wall.Length; i++) if (Game.Wall[i] != 0) Shell(g, i % 12 * 33, PcReefGame.Top + i / 12 * 15, Game.Wall[i]); foreach (float[] b in bits) g.Fill((int)b[0], (int)b[1], 3, 3, paint[(int)b[5]]);
			foreach (PcReefGame.Gift f in Game.Gifts) { int x = (int)f.X - 10, y = (int)f.Y - 7; g.Oval(x, y, 21, 14, new[] { 0x58A848, 0xE07A2C, 0x3C62B8, 0xD83C5C }[f.Kind], 0xFFFFFF); g.Middle(x, y + 4, 21, new[] { "W", "3", "S", "+1" }[f.Kind], 0xFFFFFF, true); }
			int rx = (int)(Game.X - Game.Reach), rw = (int)(Game.Reach * 2), ry = (int)PcReefGame.RaftY; g.Fill(rx, ry, rw, 9, 0xB07838); for (int x = 0; x < rw; x += 9) g.Fill(rx + x, ry, 1, 9, 0x6A4418); g.Fill(rx, ry, rw, 2, 0xDCA860); g.Frame(rx - 1, ry - 1, rw + 2, 11, 0x3A2008); g.Oval(rx + 1, ry + 7, 12, 7, 0x3C62B8, 0x16284C); g.Oval(rx + rw - 13, ry + 7, 12, 7, 0x3C62B8, 0x16284C);
			foreach (PcReefGame.Ball b in Game.Balls) { g.Oval((int)(b.X - 4.5f), (int)(b.Y - 4.5f), 9, 9, 0xE8ECF0, 0x20242C); g.Fill((int)b.X - 2, (int)b.Y - 2, 2, 2, 0xFFFFFF); }
			string a = null, c = null; if (Game.Done) { a = "Clean as a whistle!"; c = "On to the next hull"; } else if (Game.Over) { a = "All the balls are in the sea"; c = "Space: once more"; } else if (!Going) { a = Started ? "Pause" : "Scrape the hull clean"; c = "Space or a click"; } if (a != null) { g.Raised(108, 160, 180, 46); g.Middle(108, 170, 180, a, 0, true); g.Middle(108, 186, 180, c); } g.Back(p);
			g.Text(9, H - 13, "The mouse or the arrow keys move the raft. A click or Space: fire.", PcLook.Shade);
		}
	}

	#endregion

	#region Steep Hill

	/// <summary>The rules of Steep Hill: down an endless snowy slope on two planks, round the trees, over the jumps; and after a while something white comes after you. No call into Unity.</summary>
	public sealed class PcHillGame
	{
		public enum What { None, Pine, Little, Rock, Stump, Jump, Fish, Man, Gate, Goat } public const int Cell = 58; public const float BearAt = 9000f;
		public float X, Y, Speed, Air, Lie, V; /// <summary>-3 to 3: left, straight down, right; 9: stands still.</summary>
		public int Way = 9; public int Fish = 1, Falls, Gates, Bonus; public bool Over, Scared; public float BearX, BearY, Eating, Hug; public bool Bear; readonly int seed; readonly HashSet<long> gone = new HashSet<long>(); public readonly Dictionary<long, int> Passed = new Dictionary<long, int>(); public float FishX, FishY = -1f; float next = BearAt;
		public PcHillGame(Random r) { seed = r.Next(); }
		static long Id(int cx, int cy) { return ((long)cy << 32) ^ (uint)cx; }
		uint Hash(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263) ^ (uint)seed; h = (h ^ h >> 13) * 1274126177; return h ^ h >> 16; } }
		/// <summary>What stands in this square of the slope, and where in it.</summary>
		public What At(int cx, int cy, out float x, out float y)
		{
			x = y = 0f; if (cy < 4) return What.None; if (cy % 7 == 0) { int gx = ((cx - (int)(Hash(cy, 77) % 9)) % 9 + 9) % 9; if (gx == 0) { x = cx * Cell + 29; y = cy * Cell + 29; return What.Gate; } if (gx == 1 || gx == 8) return What.None; }
			uint h = Hash(cx, cy); x = cx * Cell + 12 + h % 34; y = cy * Cell + 12 + (h >> 6) % 34; int k = (int)((h >> 12) % 100), thick = Math.Min(16, cy / 14); if (gone.Contains(Id(cx, cy))) return What.None; if (k < 14 + thick) return What.Pine; if (k < 21 + thick) return What.Little; if (k < 25 + thick) return What.Rock; if (k < 29 + thick) return What.Stump; if (k < 33 + thick) return What.Jump; if (k < 35 + thick) return What.Fish; if (k < 36 + thick) return What.Man; if (k < 37 + thick) return What.Goat; return What.None;
		}
		static readonly float[] dx = { 0f, .42f, .76f, .97f }, dy = { 1f, .86f, .56f, .1f };
		public int Metres { get { return (int)(Y / 12f); } } public int Points { get { return Metres + Bonus; } }
		public void Steer(int way) { if (Over || Lie > 0f || Air > 0f) return; Way = Math.Max(-3, Math.Min(3, way)); }
		public void Throw() { if (Fish <= 0 || Over || !Bear) return; Fish--; FishX = X; FishY = Y - 14; }

		/// <summary>What was heard: 1 a fall, 2 a jump, 4 a fish or a gate, 8 the bear.</summary>
		public int Step(float dt)
		{
			int heard = 0; if (Over) { Hug += dt; return 0; } if (Lie > 0f) { Lie -= dt; Speed = 0f; if (Lie <= 0f) Way = 0; } else if (Way != 9)
			{
				int a = Math.Abs(Way); float want = a == 3 ? 40f : (a == 0 ? 250f : a == 1 ? 225f : 165f) + Math.Min(90f, Y / 160f); Speed += (want - Speed) * Math.Min(1f, dt * (Air > 0f ? .2f : 1.7f)); float mx = Math.Sign(Way) * dx[a] * Speed * dt, my = dy[a] * Speed * dt; int n = Math.Max(1, (int)(Speed * dt / 6f) + 1); if (Air > 0f) { Air -= dt; if (Air <= 0f) heard |= 16; }
				for (int k = 0; k < n && Lie <= 0f; k++) { X += mx / n; Y += my / n; heard |= Touch(); }
			}
			if (!Bear && Y > next) { Bear = true; BearX = X + (Hash(Falls, Gates) % 2 == 0 ? -170 : 170); BearY = Y - 230; heard |= 8; }
			if (Bear)
			{
				if (Eating > 0f) { Eating -= dt; } else { float tx = X, ty = Y; if (FishY > 0f && FishY > BearY - 200) { tx = FishX; ty = FishY; } float ax = tx - BearX, ay = ty - BearY, d = (float)Math.Sqrt(ax * ax + ay * ay), v = 262f + Math.Min(110f, (Y - BearAt) / 200f); if (d < 14f) { if (FishY > 0f && tx == FishX) { FishY = -1f; Eating = 3.2f; heard |= 4; } else if (Air <= 0f) { Over = true; heard |= 8; } } else { BearX += ax / d * v * dt; BearY += ay / d * v * dt; } }
				// (far enough behind: it gives up for now)
				if (Y - BearY > 520f) { Bear = false; FishY = -1f; next = Y + 3600f; Bonus += 100; }
			}
			return heard;
		}
		int Touch()
		{
			int cx = (int)Math.Floor(X / Cell), cy = (int)Math.Floor(Y / Cell); for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
			{
				float x, y; What w = At(cx + i, cy + j, out x, out y); if (w == What.None) continue; float a = Math.Abs(X - x), b = Y - y;
				if (w == What.Gate) { long id = Id(0, cy + j); if (Math.Abs(b) < 5f && !Passed.ContainsKey(id)) { bool through = a < 27f; Passed[id] = through ? 1 : 0; if (through) { Gates++; Bonus += 20; return 4; } } continue; }
				if (Air > 0f && (w != What.Pine || Air < .1f)) continue; if (a > (w == What.Pine ? 8f : w == What.Jump ? 15f : 9f) || b < -3f || b > 7f) continue;
				if (w == What.Jump) { if (Math.Abs(Way) == 3) continue; Air = .55f + Speed / 420f; Way = Math.Max(-1, Math.Min(1, Way)); Bonus += 15; return 2; } if (w == What.Fish) { gone.Add(Id(cx + i, cy + j)); Fish = Math.Min(5, Fish + 1); return 4; } if (w == What.Man) { gone.Add(Id(cx + i, cy + j)); Bonus += 10; } if (w == What.Goat) { gone.Add(Id(cx + i, cy + j)); Bonus += 5; }
				Lie = 1.25f; Air = 0f; Falls++; Y = y + 9f; return 1;
			}
			return 0;
		}
	}

	/// <summary>Steep Hill: on two planks from the biggest raft that ever ran aground.</summary>
	public sealed class PcHill : PcWindow
	{
		const int VW = 380, VH = 340, PX = VW / 2, PY = 116; public PcHillGame Game; public bool Going; bool told; float t, growl; int mouseWay = -9;
		public PcHill() { Icon = "hill"; Title = "Steep Hill"; W = VW + 12; H = VH + 40; Game = new PcHillGame(new Random()); Menus.Add(new PcMenu("Game", () => new List<PcItem> { new PcItem("New", New, "F2"), new PcItem(Going ? "Pause" : "Go on", () => Going = !Going && !Game.Over, "P"), new PcItem { Line = true }, new PcItem("Best results...", () => Os.Open(new PcScores("h0"), this)), new PcItem("Close", () => Os.Close(this)) })); }
		public void New() { Game = new PcHillGame(Os.Chance); Going = true; told = false; Game.Steer(0); Os.Dirty(); }
		public override void Left() { Going = false; }
		void Start() { if (Game.Over) { New(); return; } Going = true; if (Game.Way == 9) Game.Steer(0); }
		public override void Press(PcKey k)
		{
			if (k == PcKey.F2) { New(); return; } if (!Going) { if (k == PcKey.Enter || k == PcKey.Down || k == PcKey.Up || k == PcKey.Left || k == PcKey.Right) { if (!Game.Over || k == PcKey.Enter) Start(); } return; } mouseWay = -9; int w = Game.Way == 9 ? 0 : Game.Way;
			if (k == PcKey.Left) Game.Steer(w - 1); else if (k == PcKey.Right) Game.Steer(w + 1); else if (k == PcKey.Down) Game.Steer(0); else if (k == PcKey.Up) Game.Steer(w < 0 ? -3 : 3);
		}
		public override void Type(char c) { switch (char.ToLowerInvariant(c)) { case 'a': Press(PcKey.Left); break; case 'd': Press(PcKey.Right); break; case 's': Press(PcKey.Down); break; case 'w': Press(PcKey.Up); break; case 'p': Going = !Going && !Game.Over; break; case ' ': if (!Going) Start(); else if (Game.Bear && Game.Fish > 0) { Game.Throw(); Os.Host.Sound(PcSound.Card); } break; } }
		/// <summary>The mouse: down to where it points.</summary>
		public override void Move(int x, int y) { if (!Going) return; float a = x - 6 - PX, b = Math.Max(6, y - 6 - PY); double g = Math.Atan2(Math.Abs(a), b); int w = g < .22 ? 0 : g < .65 ? 1 : g < 1.2 ? 2 : 3; w = a < 0 ? -w : w; if (w == mouseWay) return; mouseWay = w; Game.Steer(w); }
		public override void Down(int x, int y, int b, bool twice) { if (!Going) Start(); else if (Game.Bear && Game.Fish > 0) { Game.Throw(); Os.Host.Sound(PcSound.Card); } }
		public override bool Tick(float dt)
		{
			t += dt; if (Game.Over && Game.Hug < 3f) { Game.Step(dt); return true; } if (!Going) return false; if (!Front || Small) { Going = false; return true; } bool lay = Game.Lie > 0f || Game.Air > 0f; int h = Game.Step(dt); if (lay && Game.Lie <= 0f && Game.Air <= 0f && mouseWay != -9) Game.Steer(mouseWay);
			if ((h & 1) != 0) Os.Host.Sound(PcSound.Knock); if ((h & 2) != 0) Os.Host.Sound(PcSound.Jump); if ((h & 4) != 0) Os.Host.Sound(PcSound.Eat); if ((h & 8) != 0) Os.Host.Sound(PcSound.Growl); if (Game.Over) { Going = false; if (!told) { told = true; if (Game.Points > 0 && Os.Data.Book.Score("h0", Os.Host.Player, Game.Points)) { Os.Host.Scored("h0", Game.Points); Os.Open(new PcScores("h0"), this); } } } return true;
		}

		static void Pine(PcScreen g, int x, int y, bool big) { int s = big ? 1 : 0; g.Fill(x - 2, y - 3, 4, 7, 0x6A4418); if (big) { g.Poly(0x1E6A3A, 0x0C3A1C, x - 13, y - 3, x, y - 22, x + 13, y - 3); g.Poly(0x267C46, 0x0C3A1C, x - 10, y - 14, x, y - 32, x + 10, y - 14); g.Poly(0x2E8E50, 0x0C3A1C, x - 7, y - 26, x, y - 41, x + 7, y - 26); g.Fill(x - 2, y - 38, 3, 2, 0xFFFFFF); g.Line(x - 8, y - 16, x - 3, y - 18, 0xFFFFFF, 2); g.Line(x + 2, y - 5, x + 9, y - 5, 0xFFFFFF, 2); } else { g.Poly(0x2E8E50, 0x0C3A1C, x - 8, y - 2, x, y - 20, x + 8, y - 2); g.Fill(x - 1, y - 17, 2, 2, 0xFFFFFF); } }
		static void BearAt(PcScreen g, int x, int y, float t, bool eats, bool hug)
		{
			int s = (int)(t * 9) % 2 == 0 ? 2 : -2; if (eats) s = 0; const int c = 0xF4F0E4, e = 0x4A4840; g.Oval(x - 14, y - 34, 28, 32, c, e); g.Oval(x - 13, y - 5 + s / 2, 11, 9, c, e); g.Oval(x + 2, y - 5 - s / 2, 11, 9, c, e); if (hug) { g.Oval(x - 20, y - 20, 14, 9, c, e); g.Oval(x + 6, y - 20, 14, 9, c, e); } else { g.Oval(x - 21, y - 40 + s * 2, 10, 17, c, e); g.Oval(x + 11, y - 40 - s * 2, 10, 17, c, e); }
			g.Oval(x - 10, y - 52, 7, 8, c, e); g.Oval(x + 3, y - 52, 7, 8, c, e); g.Oval(x - 11, y - 50, 22, 20, c, e); g.Oval(x - 6, y - 41, 12, 9, 0xDAD4C2, e); g.Fill(x - 2, y - 41, 4, 3, 0); g.Fill(x - 6, y - 45, 2, 3, 0); g.Fill(x + 4, y - 45, 2, 3, 0); if (!eats && !hug) g.Fill(x - 3, y - 36, 6, 3, 0xA83030); else { g.Fill(x - 2, y - 35, 4, 1, 0); if (eats) { g.Oval(x - 6, y - 33, 12, 6, 0xF08A24, 0x7A3008); } }
		}
		void Skier(PcScreen g, int x, int y)
		{
			PcHillGame q = Game; int w = q.Way == 9 ? 0 : q.Way; int lift = q.Air > 0f ? 10 + (int)(Math.Sin(Math.Min(1f, q.Air) * 3.1) * 14) : 0; if (lift > 0) g.Oval(x - 9, y - 1, 18, 6, 0xC8D4E0); y -= lift; const int coat = 0xE0402C, trousers = 0x2C4C8C, plank = 0x9A5A24;
			if (q.Lie > 0f) { g.Line(x - 13, y - 9, x + 3, y + 3, plank, 2); g.Line(x + 10, y - 11, x + 2, y + 5, plank, 2); g.Oval(x - 9, y - 9, 16, 9, coat, 0); g.Oval(x + 4, y - 11, 9, 9, 0xF0C8A0, 0); g.Fill(x + 11, y - 13, 6, 3, 0xF8D038); if (q.Lie > .5f) for (int i = 0; i < 3; i++) { double a = t * 5 + i * 2.1; g.Text(x + 6 + (int)(Math.Cos(a) * 13), y - 19 + (int)(Math.Sin(a) * 4), "*", 0xE0A010, true); } return; }
			int s = w * 4; if (Math.Abs(w) == 3) { int d = Math.Sign(w); g.Line(x - 13, y - 1, x + 13, y - 1, plank, 2); g.Line(x - 13, y + 3, x + 13, y + 3, plank, 2); g.Fill(x + d * 13 - 1, y - 3, 2, 3, plank); } else { g.Line(x - 5 - s, y - 9, x - 5 + s, y + 8, plank, 2); g.Line(x + 4 - s, y - 9, x + 4 + s, y + 8, plank, 2); }
			g.Fill(x - 5, y - 9, 4, 9, trousers); g.Fill(x + 1, y - 9, 4, 9, trousers); g.Oval(x - 7, y - 21, 14, 14, coat, 0x4A0C08); bool arms = q.Air > 0f; g.Line(x - 6, y - 16, x - 12, arms ? y - 24 : y - 9, coat, 3); g.Line(x + 5, y - 16, x + 11, arms ? y - 24 : y - 9, coat, 3); if (!arms) { g.Line(x - 12, y - 9, x - 14, y + 4, 0x404040); g.Line(x + 12, y - 9, x + 14, y + 4, 0x404040); }
			g.Oval(x - 5, y - 30, 10, 10, 0xF0C8A0, 0x4A2C10); g.Poly(0xF8D038, 0x6A4A08, x - 5, y - 27, x, y - 35, x + 5, y - 27); g.Fill(x - 1, y - 37, 3, 3, 0xFFFFFF); if (Math.Abs(w) < 2) { g.Fill(x - 3, y - 26, 2, 2, 0); g.Fill(x + 1, y - 26, 2, 2, 0); } else g.Fill(x + (w < 0 ? -4 : 2), y - 26, 2, 2, 0);
		}
		struct Seen { public float At; public PcHillGame.What What; public int X, Y, Row, Who; } readonly List<Seen> seen = new List<Seen>(); // (Who: 1 the skier, 2 the bear, 3 a thrown fish)
		readonly List<float[]> trail = new List<float[]>();
		public override void Draw(PcScreen g)
		{
			PcHillGame q = Game; g.Sunken(6, 6, VW, VH); PcScreen.Place p = g.Go(6, 6, VW, VH); g.Fill(0, 0, VW, VH, 0xF4F8FC); float ox = q.X - PX, oy = q.Y - PY; for (int i = 0; i < 26; i++) { int x = (int)(((i * 97 - ox) % VW + VW) % VW), y = (int)(((i * 61 - oy) % VH + VH) % VH); g.Fill(x, y, 5 + i % 4 * 3, 1, 0xD8E4EE); }
			if (trail.Count == 0 || Math.Abs(trail[trail.Count - 1][1] - q.Y) + Math.Abs(trail[trail.Count - 1][0] - q.X) > 5f) { trail.Add(new[] { q.X, q.Y, q.Air > 0f ? 0f : 1f }); if (trail.Count > 50) trail.RemoveAt(0); if (q.Y < 5f) trail.Clear(); } for (int i = 1; i < trail.Count; i++) if (trail[i][2] > 0f && trail[i - 1][2] > 0f) for (int s = -5; s <= 4; s += 9) g.Line((int)(trail[i - 1][0] - ox) + s, (int)(trail[i - 1][1] - oy), (int)(trail[i][0] - ox) + s, (int)(trail[i][1] - oy), 0xBCCCDC);
			if (oy < 60) { int y = (int)-oy + 40; g.Fill(PX - (int)q.X - 62, y - 94, 6, 82, 0x6A4418); g.Fill(PX - (int)q.X + 56, y - 94, 6, 82, 0x6A4418); g.Fill(PX - (int)q.X - 66, y - 106, 132, 20, 0xE0402C); g.Middle(PX - (int)q.X - 66, y - 100, 132, "STEEP HILL", 0xFFFFFF, true); }
			// (from the back to the front, the skier and the bear in their rows)
			int c0 = (int)Math.Floor(ox / PcHillGame.Cell) - 1, c1 = c0 + VW / PcHillGame.Cell + 3, r0 = (int)Math.Floor(oy / PcHillGame.Cell), r1 = r0 + VH / PcHillGame.Cell + 3; seen.Clear();
			for (int cy = r0; cy <= r1; cy++) for (int cx = c0; cx <= c1; cx++) { float wx, wy; PcHillGame.What w = q.At(cx, cy, out wx, out wy); if (w != PcHillGame.What.None) seen.Add(new Seen { At = w == PcHillGame.What.Jump ? wy - 14 : wy, What = w, X = (int)(wx - ox), Y = (int)(wy - oy), Row = cy }); }
			if (!q.Over) seen.Add(new Seen { At = q.Y + (q.Air > 0f ? 30 : 0), Who = 1 }); if (q.Bear) seen.Add(new Seen { At = q.BearY + .5f, Who = 2 }); if (q.FishY > 0f) seen.Add(new Seen { At = q.FishY, Who = 3 });
			for (int i = 1; i < seen.Count; i++) { Seen e = seen[i]; int k = i - 1; for (; k >= 0 && seen[k].At > e.At; k--) seen[k + 1] = seen[k]; seen[k + 1] = e; }
			for (int j = 0; j < seen.Count; j++)
			{
				Seen e = seen[j]; if (e.Who == 0) { Thing(g, e.What, e.X, e.Y, e.Row); continue; } if (e.Who == 1) { Skier(g, PX, PY); continue; } if (e.Who == 3) { Fish(g, (int)(q.FishX - ox), (int)(q.FishY - oy)); continue; }
				if (q.Over) { Skier(g, PX + 2, PY + 6); BearAt(g, PX, PY + 8, t, false, true); if (q.Hug < 2.6f) for (int i = 0; i < 3; i++) Heart(g, PX - 22 + i * 20, PY - 60 - (int)(q.Hug * 14) - i % 2 * 8); } else BearAt(g, (int)(q.BearX - ox), (int)(q.BearY - oy), t, q.Eating > 0f, false);
			}
			if (q.Bear && !q.Over && q.BearY < oy - 6) { int x = Math.Max(14, Math.Min(VW - 14, (int)(q.BearX - ox))); g.Poly(0xE8282C, 0x5A0808, x - 8, 12, x + 8, 12, x, 3); g.Middle(x - 40, 15, 80, "bear!", 0xC01818, true); }
			if (!Going) { string a = q.Over ? "It only wanted a hug." : q.Way == 9 ? "Down we go" : "Pause", b = q.Over ? q.Points + " points. Space: once more" : "Arrow keys or the mouse. Space starts."; int w = Math.Max(PcFont.Wide(a, true), PcFont.Wide(b)) + 30, x = (VW - w) / 2; g.Raised(x, 210, w, 46); g.Middle(x, 220, w, a, 0, true); g.Middle(x, 236, w, b); } g.Back(p);
			int hy = VH + 13; g.Text(9, hy, q.Metres + " m", 0, true); g.Text(76, hy, q.Points + " points"); g.Text(158, hy, "Gates: " + q.Gates); g.Text(226, hy, "Fish:"); for (int i = 0; i < q.Fish; i++) Fish(g, 264 + i * 17, hy + 9); g.Text(9, hy + 14, q.Bear && q.Fish > 0 ? "Space: throw it a fish!" : "Round the trees, through the flags, over the jumps. Fish may come in handy.", q.Bear && q.Fish > 0 ? 0xC01818 : PcLook.Shade);
		}
		static void Heart(PcScreen g, int x, int y) { g.Oval(x, y, 7, 7, 0xE8407C); g.Oval(x + 6, y, 7, 7, 0xE8407C); g.Poly(0xE8407C, -1, x, y + 4, x + 12, y + 4, x + 6, y + 12); }
		static void Fish(PcScreen g, int x, int y) { g.Poly(0x4C8CC8, 0x1C3C5C, x + 3, y - 5, x + 8, y - 9, x + 8, y - 1); g.Oval(x - 7, y - 9, 12, 8, 0x6CB0E4, 0x1C3C5C); g.Fill(x - 5, y - 7, 2, 2, 0); }
		void Thing(PcScreen g, PcHillGame.What w, int x, int y, int row)
		{
			switch (w)
			{
				case PcHillGame.What.Pine: Pine(g, x, y, true); break; case PcHillGame.What.Little: Pine(g, x, y, false); break; case PcHillGame.What.Fish: Fish(g, x, y); break;
				case PcHillGame.What.Rock: g.Poly(0x8A9098, 0x4A5058, x - 11, y + 3, x - 7, y - 7, x + 2, y - 10, x + 9, y - 4, x + 11, y + 3); g.Poly(0xFFFFFF, -1, x - 7, y - 7, x + 2, y - 10, x + 6, y - 7, x, y - 5); break;
				case PcHillGame.What.Stump: g.Fill(x - 6, y - 7, 12, 9, 0x7A4C1C); g.Oval(x - 7, y - 11, 14, 7, 0xD8A860, 0x5A3410); g.Oval(x - 3, y - 9, 6, 3, 0xB07838); break;
				case PcHillGame.What.Jump: g.Poly(0xE8542C, 0x5A1808, x - 16, y + 4, x + 16, y + 4, x + 16, y - 3, x - 16, y - 3); for (int i = 0; i < 4; i++) g.Fill(x - 14 + i * 8, y - 2, 4, 5, 0xFFFFFF); g.Poly(0xD0DCE8, -1, x - 16, y - 4, x + 16, y - 4, x + 12, y - 13, x - 12, y - 13); break;
				case PcHillGame.What.Man: g.Oval(x - 8, y - 11, 16, 14, 0xFFFFFF, 0x8898A8); g.Oval(x - 6, y - 22, 12, 12, 0xFFFFFF, 0x8898A8); g.Fill(x - 5, y - 26, 10, 5, 0x202024); g.Fill(x - 7, y - 22, 14, 2, 0x202024); g.Fill(x - 3, y - 18, 1, 1, 0); g.Fill(x + 2, y - 18, 1, 1, 0); g.Fill(x, y - 16, 5, 2, 0xF08A24); break;
				case PcHillGame.What.Goat: g.Fill(x - 7, y - 4, 2, 7, 0x605040); g.Fill(x + 3, y - 4, 2, 7, 0x605040); g.Oval(x - 9, y - 13, 16, 11, 0xE8E0D0, 0x605040); g.Oval(x + 3, y - 18, 9, 9, 0xE8E0D0, 0x605040); g.Line(x + 6, y - 18, x + 3, y - 23, 0x605040); g.Fill(x + 8, y - 15, 1, 1, 0); g.Fill(x + 8, y - 9, 2, 3, 0xE8E0D0); break;
				case PcHillGame.What.Gate: int done; bool had = Game.Passed.TryGetValue(((long)row << 32), out done); int c = had ? done == 1 ? 0x3CA048 : 0xB0B4B8 : 0x2C5CD8; for (int s = -1; s <= 1; s += 2) { int px = x + s * 27; g.Fill(px - 1, y - 24, 2, 26, 0x5A3410); g.Poly(c, 0x202838, px, y - 24, px + (s < 0 ? 13 : -13), y - 19, px, y - 13); } break;
			}
		}
	}

	#endregion
}
