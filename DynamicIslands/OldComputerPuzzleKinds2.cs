using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>Rows and tables of pictures: which one belongs where the question mark is. All of them must be right at once.</summary>
	public sealed class PzRows : PzLevel
	{
		public sealed class Row { public int Wide; public string[] Cells, Choices; } // (the first choice is the right one; they are shuffled)
		readonly Row[] rows; int[] chosen; int[][] order; public PzRows(params Row[] rows) { this.rows = rows; }
		protected override void Start() { chosen = rows.Select(r => -1).ToArray(); PzDice d = Dice(); order = rows.Select(r => { var l = Enumerable.Range(0, r.Choices.Length).ToList(); d.Shuffle(l); return l.ToArray(); }).ToArray(); }
		protected override string Body() { return string.Join(",", chosen.Select(N).ToArray()); }
		protected override bool Take(string b) { int[] c = b.Split(',').Select(I).ToArray(); if (c.Length != rows.Length) return false; for (int i = 0; i < c.Length; i++) if (c[i] < -1 || c[i] >= rows[i].Choices.Length) return false; chosen = c; return true; }
		protected override bool Do(string m)
		{
			if (m == "t") { if (chosen.Any(c => c < 0)) return false; for (int i = 0; i < rows.Length; i++) if (order[i][chosen[i]] != 0) return Miss(true); Solved = true; return true; }
			if (m[0] != 'p') return false; int r = m[1] - '0', k = m[2] - '0'; if (r < 0 || r >= rows.Length || k < 0 || k >= rows[r].Choices.Length || chosen[r] == k) return false; chosen[r] = k; return true;
		}
		bool Table { get { return rows[0].Cells.Length > rows[0].Wide; } }
		void Box(int r, int i, out int x, out int y, out int n) { Row w = rows[r]; if (Table) { n = 46; x = r * 256 + (256 - w.Wide * 52) / 2 + i % w.Wide * 52 + 3; y = 10 + i / w.Wide * 52; } else { n = 52; x = (W - w.Wide * 62) / 2 + i * 62 + 5; y = 10 + r * 130; } }
		void Pick(int r, int k, out int x, out int y, out int n) { int c = rows[r].Choices.Length; if (Table) { n = 38; x = r * 256 + (256 - 3 * 48) / 2 + k % 3 * 48 + 5; y = 178 + k / 3 * 46; } else { n = 40; x = (W - c * 54) / 2 + k * 54 + 7; y = 76 + r * 130; } }
		public override void Down(int x, int y, int b, bool twice) { for (int r = 0; r < rows.Length; r++) for (int k = 0; k < rows[r].Choices.Length; k++) { int a, c, n; Pick(r, k, out a, out c, out n); if (In(x, y, a, c, n, n)) { Act("p" + N(r) + N(k)); return; } } if (In(x, y, 206, 276, 100, 24)) Act("t"); }
		public override void Draw(PcScreen g)
		{
			PzArt.Sheet(g); if (Table) g.Fill(255, 12, 2, 252, 0xD8C8A0); else g.Fill(20, 132, W - 40, 2, 0xD8C8A0);
			for (int r = 0; r < rows.Length; r++)
			{
				int x, y, n; for (int i = 0; i < rows[r].Cells.Length; i++) { Box(r, i, out x, out y, out n); string c = rows[r].Cells[i]; bool ask = c == "?"; g.Fill(x, y, n, n, ask ? 0xFFF6B8 : 0xFFFFFF); g.Frame(x, y, n, n, ask ? PzArt.Bad : PzArt.Ink2); if (!ask) Figure(g, x, y, n, c); else if (chosen[r] >= 0) Figure(g, x, y, n, rows[r].Choices[order[r][chosen[r]]]); else g.Middle(x, y + n / 2 - 10, n, "?", PzArt.Bad, true, 3); }
				for (int k = 0; k < rows[r].Choices.Length; k++) { Pick(r, k, out x, out y, out n); g.Raised(x - 3, y - 3, n + 6, n + 6, chosen[r] == k ? 0xF8D838 : PcLook.Face); g.Fill(x, y, n, n, 0xFFFFFF); Figure(g, x, y, n, rows[r].Choices[order[r][k]]); if (chosen[r] == k) g.Frame(x, y, n, n, 0); }
			}
			PzArt.Button(g, 206, 276, 100, 24, "Turn the key", chosen.All(c => c >= 0));
		}
		/// <summary>a2: arrow to that side; f5: so many fish; x37: strokes (bits); s120: shape, filling, how many.</summary>
		static void Figure(PcScreen g, int x, int y, int n, string c)
		{
			int v = I(c.Substring(1));
			switch (c[0])
			{
				case 'a': PzArt.Arrow(g, x + n / 6, y + n / 6, n * 2 / 3, v, 0x2060C0, PzArt.Ink); break;
				case 'f': { int w = v <= 1 ? 1 : v <= 4 ? 2 : v <= 9 ? 3 : 4, h = (v + w - 1) / w, u = n >= 46 && v <= 9 ? 16 : v <= 9 ? 12 : 9; for (int i = 0; i < v; i++) { int fx = x + (n - w * u) / 2 + i % w * u, fy = y + (n - h * u) / 2 + i / w * u; if (u == 16) g.Draw(PzArt.Pic("fish", true), fx, fy); else if (u == 9) { g.Oval(fx, fy + 1, 6, 6, 0xF08A24, PzArt.Ink); g.Poly(0xF08A24, PzArt.Ink, fx + 5, fy + 4, fx + 7, fy + 1, fx + 7, fy + 7); } else { g.Oval(fx, fy + 2, 8, 7, 0xF08A24, PzArt.Ink); g.Poly(0xF08A24, PzArt.Ink, fx + 7, fy + 5, fx + 10, fy + 2, fx + 10, fy + 9); } } break; }
				case 'x': { int a = x + n / 6, b = y + n / 6, m = n * 2 / 3, t = n / 14; if ((v & 1) != 0) for (int i = 0; i < t; i++) g.Frame(a + i, b + i, m - 2 * i, m - 2 * i, PzArt.Ink); if ((v & 2) != 0) g.Line(a + 2, b + m - 3, a + m - 3, b + 2, PzArt.Ink, t); if ((v & 4) != 0) g.Line(a + 2, b + 2, a + m - 3, b + m - 3, PzArt.Ink, t); if ((v & 8) != 0) g.Fill(a, b + m / 2 - t / 2, m, t, PzArt.Ink); if ((v & 16) != 0) g.Fill(a + m / 2 - t / 2, b, t, m, PzArt.Ink); if ((v & 32) != 0) { int q = m / 2; g.Oval(a + m / 4, b + m / 4, q, q, PzArt.Ink); g.Oval(a + m / 4 + t, b + m / 4 + t, q - 2 * t, q - 2 * t, 0xFFFFFF); } break; }
				case 's': { int s = v / 100, f = v / 10 % 10, k = v % 10, u = n / 3; for (int i = 0; i < k; i++) { int a = x + (n - k * (u - 2)) / 2 + i * (u - 2) , b = y + (n - u) / 2; Shape(g, a, b, u - 3, s, f); } break; }
			}
		}
		static void Shape(PcScreen g, int x, int y, int n, int s, int fill) { int c = fill == 2 ? PzArt.Ink : 0xFFFFFF; if (s == 0) g.Oval(x, y, n, n, c, PzArt.Ink); else if (s == 1) { g.Fill(x, y, n, n, c); g.Frame(x, y, n, n, PzArt.Ink); } else g.Poly(c, PzArt.Ink, x + n / 2, y, x + n, y + n, x, y + n); if (fill == 1) for (int j = 3; j < n - 1; j += 3) for (int i = 1; i < n - 1; i++) { if (s == 0 && (i - n / 2f) * (i - n / 2f) + (j - n / 2f) * (j - n / 2f) > n * n / 4f - n || s == 2 && Math.Abs(i - n / 2f) > j / 2f - .5f) continue; g.Set(x + i, y + j, PzArt.Ink); } }
		public override IEnumerable<string> Answer() { for (int r = 0; r < rows.Length; r++) yield return "p" + N(r) + N(Array.IndexOf(order[r], 0)); yield return "t"; }
		public override IEnumerable<string> Wrong() { for (int r = 0; r < rows.Length; r++) yield return "p" + N(r) + N(Array.IndexOf(order[r], r == 0 ? 1 : 0)); yield return "t"; }
		public override void Hand(IPzHand h, string m) { if (m == "t") { h.Click(256, 288); return; } int x, y, n; Pick(m[1] - '0', m[2] - '0', out x, out y, out n); h.Click(x + n / 2, y + n / 2); }
	}

	/// <summary>Pipes to turn until every one of them is under water and nothing leaks. Round: what goes out on one side comes in on the other.</summary>
	public sealed class PzPipes : PzLevel
	{
		readonly int w, h; readonly bool round; int[] shape, turn; bool[] sure, wet; int src; const int Cell = 40;
		public PzPipes(int w, int h, bool round) { this.w = w; this.h = h; this.round = round; }
		static int Turned(int s, int by) { for (int i = 0; i < by; i++) s = (s << 1 | s >> 3) & 15; return s; } // (1 up, 2 right, 4 down, 8 left)
		int Next(int i, int side) { int x = i % w + (side == 1 ? 1 : side == 3 ? -1 : 0), y = i / w + (side == 2 ? 1 : side == 0 ? -1 : 0); if (round) { x = (x + w) % w; y = (y + h) % h; } else if (x < 0 || y < 0 || x >= w || y >= h) return -1; return y * w + x; }
		protected override void Start()
		{
			PzDice d = Dice(); src = h / 2 * w + w / 2; shape = new int[w * h]; var edge = new List<int>(); Action<int> add = i => { for (int s = 0; s < 4; s++) edge.Add(i * 4 + s); }; var inside = new HashSet<int> { src }; add(src);
			while (edge.Count > 0) { int k = d.Next(edge.Count), e = edge[k]; edge.RemoveAt(k); int a = e / 4, s = e % 4, b = Next(a, s); if (b < 0 || inside.Contains(b)) continue; int n = shape[a]; if ((n & 1) + (n >> 1 & 1) + (n >> 2 & 1) + (n >> 3) == 3 && d.Next(16) > 0) { edge.Add(e); continue; } inside.Add(b); shape[a] |= 1 << s; shape[b] |= 1 << (s + 2) % 4; add(b); }
			turn = new int[w * h]; for (int i = 0; i < turn.Length; i++) { int s = shape[i]; int r = d.Next(4); if (Turned(s, r) == s && d.Next(5) > 0) r = (r + 1) % 4; shape[i] = Turned(s, r); turn[i] = 0; } sure = new bool[w * h]; Flow();
		}
		void Flow() { wet = new bool[w * h]; var q = new Queue<int>(); q.Enqueue(src); wet[src] = true; while (q.Count > 0) { int a = q.Dequeue(), s = Turned(shape[a], turn[a]); for (int k = 0; k < 4; k++) { if ((s >> k & 1) == 0) continue; int b = Next(a, k); if (b >= 0 && !wet[b] && (Turned(shape[b], turn[b]) >> (k + 2) % 4 & 1) != 0) { wet[b] = true; q.Enqueue(b); } } } }
		bool Tight() { for (int a = 0; a < shape.Length; a++) { if (!wet[a]) return false; int s = Turned(shape[a], turn[a]); for (int k = 0; k < 4; k++) if ((s >> k & 1) != 0) { int b = Next(a, k); if (b < 0 || (Turned(shape[b], turn[b]) >> (k + 2) % 4 & 1) == 0) return false; } } return true; }
		protected override string Body() { return string.Concat(turn.Select((t, i) => N(t + (sure[i] ? 4 : 0))).ToArray()); }
		protected override bool Take(string b) { if (b.Length != turn.Length || b.Any(c => c < '0' || c > '7')) return false; for (int i = 0; i < b.Length; i++) { turn[i] = b[i] - '0' & 3; sure[i] = b[i] >= '4'; } Flow(); return true; }
		protected override bool Do(string m) { int i = I(m.Substring(1)); if (i < 0 || i >= turn.Length) return false; if (m[0] == 'p') { sure[i] = !sure[i]; return true; } if (m[0] != 'r' || sure[i]) return false; turn[i] = (turn[i] + 1) % 4; Flow(); Solved = Tight(); return true; }
		int OX { get { return (W - w * Cell) / 2; } } int OY { get { return (H - h * Cell) / 2; } }
		public override string Foot { get { return "Left button: turn. Right button: this one is right, hold it."; } }
		public override void Down(int x, int y, int b, bool twice) { x -= OX; y -= OY; if (x < 0 || y < 0 || x >= w * Cell || y >= h * Cell) return; Act((b == 1 ? "p" : "r") + N(y / Cell * w + x / Cell)); }
		public override void Draw(PcScreen g)
		{
			PzArt.Sea(g); g.Fill(OX - 4, OY - 4, w * Cell + 8, h * Cell + 8, 0x4A3018); if (round) for (int i = 0; i < 2; i++) { PzArt.Arrow(g, i == 0 ? OX - 24 : OX + w * Cell + 8, H / 2 - 8, 16, i == 0 ? 3 : 1, 0xFFE070); }
			for (int i = 0; i < shape.Length; i++)
			{
				int x = OX + i % w * Cell, y = OY + i / w * Cell, s = Turned(shape[i], turn[i]), c = wet[i] ? PzArt.Wet : PzArt.Dry, m = Cell / 2; g.Tile(x, y, Cell, Cell, sure[i] ? 0xD8B884 : 0xEAD8B0);
				for (int k = 0; k < 4; k++) if ((s >> k & 1) != 0) { int a = k == 1 ? m - 7 : k == 3 ? 1 : m - 7, b = k == 2 ? m - 7 : k == 0 ? 1 : m - 7, u = k % 2 == 1 ? m + 6 : 14, v = k % 2 == 1 ? 14 : m + 6; g.Fill(x + a, y + b, u, v, 0x20303C); } g.Fill(x + m - 7, y + m - 7, 14, 14, 0x20303C);
				for (int k = 0; k < 4; k++) if ((s >> k & 1) != 0) { int a = k == 1 ? m - 5 : k == 3 ? 1 : m - 5, b = k == 2 ? m - 5 : k == 0 ? 1 : m - 5, u = k % 2 == 1 ? m + 4 : 10, v = k % 2 == 1 ? 10 : m + 4; g.Fill(x + a, y + b, u, v, c); if (wet[i]) for (int q = 0; q < 3; q++) if (k % 2 == 1) g.Fill(x + a + 3 + q * 7, y + m - 1 + q % 2, 4, 1, 0xFFFFFF); else g.Fill(x + m - 1 + q % 2, y + b + 3 + q * 7, 1, 4, 0xFFFFFF); }
				if (i == src) { g.Oval(x + 3, y + 3, 34, 34, 0xE84028, 0x20303C); g.Middle(x, y + 17, Cell, "PUMP", 0xFFFFFF); } else if (s == 1 || s == 2 || s == 4 || s == 8) { g.Oval(x + 11, y + 11, 18, 18, c, 0x20303C); if (wet[i]) g.Poly(0xFFFFFF, -1, x + 20, y + 13, x + 24, y + 21, x + 20, y + 25, x + 16, y + 21); }
				if (sure[i]) { g.Oval(x + 2, y + 2, 7, 7, 0x5A6470, 0x181818); g.Line(x + 3, y + 7, x + 7, y + 3, 0xFFFFFF); }
			}
		}
		public override IEnumerable<string> Answer()
		{
			for (int i = 0; i < sure.Length; i++) if (sure[i]) yield return "p" + N(i);
			// (solved by narrowing down: which turns of each pipe still fit its neighbours, then by trying)
			int[] s = Solve(shape.Select((x, i) => Enumerable.Range(0, 4).Select(t => Turned(x, t)).Distinct().ToList()).ToArray()); if (s == null) yield break; for (int i = 0; i < s.Length; i++) { int have = Turned(shape[i], turn[i]); for (int t = 0; t < 4 && have != s[i]; t++) { have = Turned(have, 1); yield return "r" + N(i); } }
		}
		int[] Solve(List<int>[] can)
		{
			for (bool more = true; more;) { more = false; for (int a = 0; a < can.Length; a++) for (int k = 0; k < 4; k++) { int b = Next(a, k), q = (k + 2) % 4; int gone = b < 0 ? can[a].RemoveAll(s => (s >> k & 1) != 0) : can[a].RemoveAll(s => !can[b].Any(t => (t >> q & 1) == (s >> k & 1))); if (gone > 0) more = true; if (can[a].Count == 0) return null; } }
			int at = -1; for (int a = 0; a < can.Length; a++) if (can[a].Count > 1) { at = a; break; }
			if (at < 0) { int[] h0 = shape, t0 = turn; bool[] w0 = wet; shape = can.Select(c => c[0]).ToArray(); turn = new int[shape.Length]; Flow(); bool good = Tight(); int[] r = shape; shape = h0; turn = t0; wet = w0; return good ? r : null; }
			foreach (int s in can[at].ToList()) { var c = can.Select(l => l.ToList()).ToArray(); c[at] = new List<int> { s }; int[] r = Solve(c); if (r != null) return r; } return null;
		}
		public override IEnumerable<string> Wrong() { yield return "r0"; yield return "p1"; }
		public override void Hand(IPzHand hand, string m) { int i = I(m.Substring(1)); hand.Click(OX + i % w * Cell + Cell / 2, OY + i / w * Cell + Cell / 2, m[0] == 'p' ? 1 : 0); }
	}

	/// <summary>What a level with a map and one who walks on it needs: rows of letters, '#' walls and ' ' outside.</summary>
	public abstract class PzMap : PzLevel
	{
		protected readonly string[] map; protected readonly int w, h; protected int cell; protected PzMap(string[] map) { this.map = map; h = map.Length; w = map.Max(r => r.Length); cell = Math.Min(40, Math.Min((W - 16) / w, (H - 12) / h)); }
		protected char At(int i) { int x = i % w, y = i / w; return i < 0 || y >= h || x >= map[y].Length ? '#' : map[y][x]; }
		protected int OX { get { return (W - w * cell) / 2; } } protected int OY { get { return (H - h * cell) / 2; } }
		protected static int Way(PcKey k) { return k == PcKey.Up ? 0 : k == PcKey.Right ? 1 : k == PcKey.Down ? 2 : k == PcKey.Left ? 3 : -1; }
		protected static int WayOf(char c) { return "urdl".IndexOf(char.ToLowerInvariant(c)); } protected const string Ways = "urdl";
		protected int Step(int way) { return way == 0 ? -w : way == 1 ? 1 : way == 2 ? w : -1; }
		public override void Press(PcKey k) { int d = Way(k); if (d >= 0) Act(Ways[d].ToString()); }
		public override void Type(char c) { int d = "wdsa".IndexOf(char.ToLowerInvariant(c)); if (d >= 0) Act(Ways[d].ToString()); }
		public override void Hand(IPzHand hand, string m) { hand.Key(new[] { PcKey.Up, PcKey.Right, PcKey.Down, PcKey.Left }[WayOf(m[0])]); }
		protected void Ground(PcScreen g, int a, int b, int wall, int wall2)
		{
			for (int i = 0; i < w * h; i++) { int x = OX + i % w * cell, y = OY + i / w * cell; char c = i % w < map[i / w].Length ? map[i / w][i % w] : ' '; if (c == ' ') continue; if (c == '#') { g.Fill(x, y, cell, cell, wall2); g.Fill(x, y, cell - 2, cell - 3, wall); g.Fill(x + 2, y + 2, cell - 8, 2, (wall >> 1 & 0x7F7F7F) + 0x808080); } else { g.Fill(x, y, cell, cell, a); g.Fill(x, y, cell, 1, b); g.Fill(x, y, 1, cell, b); } }
		}
		protected static void Tick2(PcScreen g, int x, int y) { g.Line(x, y + 4, x + 3, y + 8, 0x083810, 4); g.Line(x + 3, y + 8, x + 10, y, 0x083810, 4); g.Line(x, y + 4, x + 3, y + 8, 0x60F080, 2); g.Line(x + 3, y + 8, x + 10, y, 0x60F080, 2); }
	}

	/// <summary>Crates to push onto the marked places. '$' a crate, '.' a place, '*' both, '@' the crab, '+' the crab on a place.</summary>
	public sealed class PzCrates : PzMap
	{
		int me; List<int> crates; readonly HashSet<int> places = new HashSet<int>(); string done = "";
		public PzCrates(params string[] map) : base(map) { for (int i = 0; i < w * h; i++) if (".*+".IndexOf(At(i)) >= 0) places.Add(i); }
		protected override void Start() { crates = new List<int>(); done = ""; for (int i = 0; i < w * h; i++) { char c = At(i); if (c == '$' || c == '*') crates.Add(i); if (c == '@' || c == '+') me = i; } }
		protected override string Body() { return N(me) + "," + string.Join(".", crates.Select(N).ToArray()) + "," + done; }
		protected override bool Take(string b) { string[] f = b.Split(','); int m = I(f[0]); List<int> c = f[1].Split('.').Select(I).ToList(); if (c.Count != crates.Count || c.Distinct().Count() != c.Count || c.Concat(new[] { m }).Any(i => At(i) == '#' || At(i) == ' ') || c.Contains(m) || f[2].Length > 300) return false; me = m; crates = c; done = f[2]; return true; }
		protected override bool Do(string m)
		{
			if (m == "z") { if (done.Length == 0) return false; char l = done[done.Length - 1]; done = done.Substring(0, done.Length - 1); int s = Step(WayOf(l)); if (char.IsUpper(l)) { int k = crates.IndexOf(me + s); if (k >= 0) crates[k] = me; } me -= s; return true; }
			int way = WayOf(m[0]); if (way < 0) return false; int to = me + Step(way); if (At(to) == '#') return false; int c = crates.IndexOf(to); if (c >= 0) { int on = to + Step(way); if (At(on) == '#' || crates.Contains(on)) return false; crates[c] = on; }
			me = to; char u = Ways[way]; done += c >= 0 ? char.ToUpperInvariant(u) : u; if (done.Length > 300) done = done.Substring(done.Length - 300); Solved = crates.All(places.Contains); return true;
		}
		public override string Foot { get { return "Arrow keys or W, A, S, D. Backspace or Z takes a step back."; } }
		public override void Press(PcKey k) { if (k == PcKey.Back || k == PcKey.Undo) Act("z"); else base.Press(k); }
		public override void Type(char c) { if (c == 'z' || c == 'Z') Act("z"); else base.Type(c); }
		public override void Hand(IPzHand hand, string m) { if (m == "z") hand.Key(PcKey.Back); else base.Hand(hand, m); }
		public override void Draw(PcScreen g)
		{
			PzArt.Sea(g); Ground(g, 0xD8B884, 0xC4A06C, 0x7A8490, 0x3A444E); foreach (int i in places) { int x = OX + i % w * cell, y = OY + i / w * cell, m = cell / 2; g.Oval(x + 5, y + 5, cell - 10, cell - 10, 0x8A3A20); g.Oval(x + 8, y + 8, cell - 16, cell - 16, 0xE8D0A0); g.Fill(x + m - 1, y + 9, 3, cell - 18, 0x8A3A20); g.Fill(x + 9, y + m - 1, cell - 18, 3, 0x8A3A20); }
			foreach (int i in crates) { int x = OX + i % w * cell, y = OY + i / w * cell; bool on = places.Contains(i); g.Raised(x + 2, y + 2, cell - 4, cell - 4, on ? 0x8AC060 : 0xC08038); g.Line(x + 6, y + 6, x + cell - 7, y + cell - 7, on ? 0x4A7A28 : 0x7A4A18, 3); g.Line(x + cell - 7, y + 6, x + 6, y + cell - 7, on ? 0x4A7A28 : 0x7A4A18, 3); g.Frame(x + 5, y + 5, cell - 10, cell - 10, on ? 0x4A7A28 : 0x7A4A18); if (on) Tick2(g, x + cell - 17, y + 6); }
			{ int x = OX + me % w * cell, y = OY + me / w * cell; g.Draw(PzArt.Pic("crab"), x + (cell - 32) / 2, y + (cell - 32) / 2); }
		}
		/// <summary>The fewest pushes: looked for from the finish backwards isn't needed, the maps are small. Null: it can't be done from here.</summary>
		public string Find(int most = 2000000)
		{
			// (a state: the crates and the part of the deck the crab can reach, named by its lowest field)
			var dead = new HashSet<int>(); for (int i = 0; i < w * h; i++) if (At(i) != '#' && !places.Contains(i)) { bool u = At(i - w) == '#', d = At(i + w) == '#', l = At(i - 1) == '#', r = At(i + 1) == '#'; if ((u || d) && (l || r)) dead.Add(i); }
			var from = new Dictionary<string, KeyValuePair<string, string>>(); var q = new Queue<KeyValuePair<int[], int>>(); int[] c0 = crates.OrderBy(x => x).ToArray(); int[] back; Func<int[], int, string> name = (c, m) => { int[] b; int low = Reach(c, m, out b); return low + ":" + string.Join(".", c); }; string k0 = name(c0, me); from[k0] = new KeyValuePair<string, string>(null, ""); q.Enqueue(new KeyValuePair<int[], int>(c0, me));
			while (q.Count > 0 && from.Count < most)
			{
				KeyValuePair<int[], int> now = q.Dequeue(); int[] c = now.Key; string key = name(c, now.Value); Reach(c, now.Value, out back);
				if (c.All(places.Contains)) { var way = new List<string>(); for (string k = key; k != null && from[k].Key != null; k = from[k].Key) way.Insert(0, from[k].Value); return string.Concat(way.ToArray()); }
				for (int n = 0; n < c.Length; n++) for (int d = 0; d < 4; d++)
				{
					int stand = c[n] - Step(d), to = c[n] + Step(d); if (back[stand] == -2 || At(to) == '#' || dead.Contains(to) || Array.IndexOf(c, to) >= 0) continue; var x = (int[])c.Clone(); x[n] = to; Array.Sort(x); string nk = name(x, c[n]); if (from.ContainsKey(nk)) continue;
					string walk = ""; for (int p = stand; p != now.Value; p -= Step(back[p])) walk = Ways[back[p]] + walk; from[nk] = new KeyValuePair<string, string>(key, walk + Ways[d]); q.Enqueue(new KeyValuePair<int[], int>(x, c[n]));
				}
			}
			return null;
		}
		int Reach(int[] c, int m, out int[] back) { back = new int[w * h]; for (int i = 0; i < back.Length; i++) back[i] = -2; back[m] = -1; var q = new Queue<int>(); q.Enqueue(m); int low = m; while (q.Count > 0) { int a = q.Dequeue(); low = Math.Min(low, a); for (int d = 0; d < 4; d++) { int b = a + Step(d); if (back[b] != -2 || At(b) == '#' || Array.IndexOf(c, b) >= 0) continue; back[b] = d; q.Enqueue(b); } } return low; }
		public override IEnumerable<string> Answer() { string s = Find(); if (s != null) foreach (char c in s) yield return c.ToString(); }
		public override IEnumerable<string> Wrong() { foreach (char c in "udlrz") yield return c.ToString(); }
	}

	/// <summary>Two swimmers and one voice: both hear every command, but the right one is the left one's picture in a mirror. 'a', 'b' their starts, 'A', 'B' where both must be at once.</summary>
	public sealed class PzTwins : PzMap
	{
		int a, b, steps; readonly int sa, sb, ga, gb; public PzTwins(params string[] map) : base(map) { for (int i = 0; i < w * h; i++) { char c = At(i); if (c == 'a') sa = i; if (c == 'b') sb = i; if (c == 'A') ga = i; if (c == 'B') gb = i; } }
		protected override void Start() { a = sa; b = sb; steps = 0; } protected override string Body() { return N(a) + "," + N(b) + "," + N(steps); }
		protected override bool Take(string s) { string[] f = s.Split(','); int x = I(f[0]), y = I(f[1]); if (" #".IndexOf(At(x)) >= 0 || " #".IndexOf(At(y)) >= 0 || x == y) return false; a = x; b = y; steps = I(f[2]); return true; }
		void Go(ref int x, ref int y, int way) { int p = x + Step(way), q = y + Step(way % 2 == 1 ? 4 - way : way); if (At(p) == '#' || At(p) == ' ') p = x; if (At(q) == '#' || At(q) == ' ') q = y; x = p; y = q; }
		protected override bool Do(string m) { int way = WayOf(m[0]); if (way < 0) return false; int x = a, y = b; Go(ref x, ref y, way); if (x == a && y == b) return false; a = x; b = y; steps++; Solved = a == ga && b == gb; return true; }
		public override string Foot { get { return "Arrow keys or W, A, S, D. Strokes so far: " + steps; } }
		public override void Draw(PcScreen g)
		{
			PzArt.Sea(g); Ground(g, 0x2C7CB8, 0x246CA4, 0x7A6448, 0x3A2C1C);
			foreach (int[] t in new[] { new[] { ga, 0 }, new[] { gb, 1 } }) { int x = OX + t[0] % w * cell, y = OY + t[0] / w * cell; for (int k = 0; k < 3; k++) g.Oval(x + 2 + k * 3, y + 2 + k * 3, cell - 4 - k * 6, cell - 4 - k * 6, k % 2 == 0 ? 0xFFFFFF : t[1] == 0 ? 0xE84028 : 0x202020); }
			foreach (int[] t in new[] { new[] { a, 0 }, new[] { b, 1 } }) { int x = OX + t[0] % w * cell, y = OY + t[0] / w * cell, u = cell; g.Oval(x + 2, y + u / 2, u - 4, u / 2 - 1, 0xBFE8FF); g.Oval(x + u / 2 - 7, y + 4, 14, 15, 0xF4C49C, PzArt.Ink); if (t[1] == 0) g.Fill(x + u / 2 - 7, y + 4, 14, 5, 0xE84028); else for (int k = 0; k < 3; k++) g.Fill(x + u / 2 - 6 + k * 5, y + 3, 3, 6, 0x202020); g.Fill(x + u / 2 - 4, y + 11, 2, 2, 0); g.Fill(x + u / 2 + 2, y + 11, 2, 2, 0); g.Middle(x, y + u - 9, u, t[1] == 0 ? "L" : "R", 0x082040, true); }
		}
		public string Find() { var from = new Dictionary<int, int>(); int n = w * h, k = a * n + b; from[k] = -1; var q = new Queue<int>(); q.Enqueue(k); while (q.Count > 0) { int s = q.Dequeue(); if (s == ga * n + gb) { string r = ""; while (from[s] >= 0) { r = Ways[from[s] % 4] + r; s = from[s] / 4; } return r; } for (int d = 0; d < 4; d++) { int x = s / n, y = s % n; Go(ref x, ref y, d); int t = x * n + y; if (from.ContainsKey(t)) continue; from[t] = s * 4 + d; q.Enqueue(t); } } return null; }
		public override IEnumerable<string> Answer() { string s = Find(); if (s != null) foreach (char c in s) yield return c.ToString(); }
		public override IEnumerable<string> Wrong() { foreach (char c in "udlr") yield return c.ToString(); }
	}

}
