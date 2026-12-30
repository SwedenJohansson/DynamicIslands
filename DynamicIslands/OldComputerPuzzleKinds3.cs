using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>A crowded harbour of six by six: logs slide along their length, the raft must get out on the right. Rows of letters, 'R' the raft in the third row, '.' free water.</summary>
	public sealed class PzBlocks : PzLevel
	{
		const int S = 6, Cell = 46, OX = 88, OY = 16; readonly string map; readonly bool night; char[] names; bool[] flat; int[] len, line, home, at; int moves; int held = -1, from, off;
		public PzBlocks(bool night, string map)
		{
			this.night = night; this.map = map.Replace("/", ""); names = this.map.Where(c => c != '.').Distinct().OrderBy(c => c == 'R' ? 0 : c).ToArray(); int n = names.Length; flat = new bool[n]; len = new int[n]; line = new int[n]; home = new int[n];
			for (int k = 0; k < n; k++) { int[] f = Enumerable.Range(0, S * S).Where(i => this.map[i] == names[k]).ToArray(); len[k] = f.Length; flat[k] = f.Length > 1 && f[1] == f[0] + 1; line[k] = flat[k] ? f[0] / S : f[0] % S; home[k] = flat[k] ? f[0] % S : f[0] / S; }
		}
		protected override void Start() { at = (int[])home.Clone(); moves = 0; held = -1; } protected override string Body() { return string.Concat(at.Select(N).ToArray()) + "," + N(moves); }
		protected override bool Take(string b) { string[] f = b.Split(','); if (f[0].Length != at.Length) return false; int[] a = f[0].Select(c => c - '0').ToArray(); var on = new HashSet<int>(); for (int k = 0; k < a.Length; k++) for (int i = 0; i < len[k]; i++) { int p = a[k] + i; if (p < 0 || p >= S || !on.Add(flat[k] ? line[k] * S + p : p * S + line[k])) return false; } at = a; moves = I(f[1]); held = -1; return true; }
		int[] Board(int[] a) { var b = Enumerable.Repeat(-1, S * S).ToArray(); for (int k = 0; k < a.Length; k++) for (int i = 0; i < len[k]; i++) b[flat[k] ? line[k] * S + a[k] + i : (a[k] + i) * S + line[k]] = k; return b; }
		void Range(int[] a, int[] b, int k, out int lo, out int hi) { lo = hi = a[k]; while (lo > 0 && b[flat[k] ? line[k] * S + lo - 1 : (lo - 1) * S + line[k]] < 0) lo--; while (hi + len[k] < S && b[flat[k] ? line[k] * S + hi + len[k] : (hi + len[k]) * S + line[k]] < 0) hi++; }
		protected override bool Do(string m) { string[] f = m.Split(','); int k = I(f[0]), to = I(f[1]), lo, hi; if (k < 0 || k >= at.Length || to == at[k]) return false; Range(at, Board(at), k, out lo, out hi); if (to < lo || to > hi) return false; at[k] = to; moves++; Solved = at[0] == S - len[0]; return true; }
		public override string Foot { get { return "Pull with the mouse. Moves so far: " + moves; } }
		public override void Down(int x, int y, int b, bool twice) { x -= OX; y -= OY; if (b != 0 || Solved || x < 0 || y < 0 || x >= S * Cell || y >= S * Cell) return; held = Board(at)[y / Cell * S + x / Cell]; if (held >= 0) { from = flat[held] ? x : y; off = 0; } }
		public override void Move(int x, int y) { if (held < 0) return; int lo, hi, v = (flat[held] ? x - OX : y - OY) - from; Range(at, Board(at), held, out lo, out hi); v = Math.Max((lo - at[held]) * Cell, Math.Min((hi - at[held]) * Cell, v)); if (v != off) { off = v; if (Os != null) Os.Dirty(); } }
		public override void Up(int x, int y, int b) { if (held < 0 || b != 0) return; Move(x, y); int k = held, to = at[k] + (int)Math.Round(off / (float)Cell); held = -1; off = 0; if (to != at[k]) Act(N(k) + "," + N(to)); }
		public override void Draw(PcScreen g)
		{
			PzArt.Sea(g); int water = night ? 0x12304E : 0x1E6498; g.Fill(OX - 10, OY - 10, S * Cell + 20, S * Cell + 20, night ? 0x3A2C1C : 0x6A4820); g.Frame(OX - 10, OY - 10, S * Cell + 20, S * Cell + 20, PzArt.Ink); g.Fill(OX, OY, S * Cell, S * Cell, water); g.Fill(OX + S * Cell, OY + 2 * Cell, 10, Cell, water); for (int i = 1; i < S; i++) for (int j = 1; j < S; j++) g.Fill(OX + i * Cell - 1, OY + j * Cell - 1, 3, 3, 0x4C94C4);
			PzArt.Arrow(g, OX + S * Cell + 22, OY + 2 * Cell + 7, 32, 1, 0xF8D838, PzArt.Ink); g.Text(OX + S * Cell + 60, OY + 2 * Cell + 19, "open sea", 0xFFFFFF); if (night) g.Draw(PzArt.Pic("moon"), 440, 24);
			for (int k = 0; k < at.Length; k++)
			{
				int o = held == k ? off : 0, x = OX + (flat[k] ? at[k] : line[k]) * Cell + (flat[k] ? o : 0) + 3, y = OY + (flat[k] ? line[k] : at[k]) * Cell + (flat[k] ? 0 : o) + 3, u = (flat[k] ? len[k] : 1) * Cell - 6, v = (flat[k] ? 1 : len[k]) * Cell - 6;
				if (k == 0) { g.Raised(x, y, u, v, 0xF0C070); for (int i = 1; i < 5; i++) g.Fill(x + 3, y + i * v / 5, u - 6, 1, 0x9A6A28); g.Fill(x + 14, y + 5, 3, v - 10, PzArt.Ink); g.Poly(0xFFFFFF, PzArt.Ink, x + 18, y + 4, x + u - 36, y + v / 2, x + 18, y + v - 5); g.Middle(x + u - 34, y + v / 2 - 3, 30, "YOU", PzArt.Ink, true); continue; }
				int c = len[k] == 3 ? 0x8A5A2C : 0xA8743C; g.Raised(x, y, u, v, c); for (int i = 1; i < 4; i++) if (flat[k]) g.Fill(x + 10, y + i * v / 4, u - 20, 1, 0x5A3814); else g.Fill(x + i * u / 4, y + 10, 1, v - 20, 0x5A3814); foreach (int e in new[] { 0, 1 }) { int ex = flat[k] ? x + 4 + e * (u - 19) : x + u / 2 - 6, ey = flat[k] ? y + v / 2 - 6 : y + 4 + e * (v - 19); g.Oval(ex, ey, 12, 12, 0xD8B078, 0x5A3814); g.Oval(ex + 4, ey + 4, 4, 4, 0x5A3814); }
			}
		}
		/// <summary>The fewest moves, or null.</summary>
		public List<int[]> Find()
		{
			var from = new Dictionary<string, KeyValuePair<string, int[]>>(); var q = new Queue<int[]>(); Func<int[], string> name = a => { var c = new char[a.Length]; for (int i = 0; i < c.Length; i++) c[i] = (char)('0' + a[i]); return new string(c); }; from[name(at)] = new KeyValuePair<string, int[]>(null, null); q.Enqueue(at);
			while (q.Count > 0) { int[] a = q.Dequeue(); string key = name(a); if (a[0] == S - len[0]) { var r = new List<int[]>(); for (string k = key; from[k].Key != null; k = from[k].Key) r.Insert(0, from[k].Value); return r; } int[] b = Board(a); for (int k = 0; k < a.Length; k++) { int lo, hi; Range(a, b, k, out lo, out hi); for (int t = lo; t <= hi; t++) { if (t == a[k]) continue; var x = (int[])a.Clone(); x[k] = t; string n = name(x); if (from.ContainsKey(n)) continue; from[n] = new KeyValuePair<string, int[]>(key, new[] { k, t }); q.Enqueue(x); } } }
			return null;
		}
		public override IEnumerable<string> Answer() { List<int[]> l = Find(); if (l != null) foreach (int[] m in l) yield return N(m[0]) + "," + N(m[1]); }
		public override IEnumerable<string> Wrong() { for (int k = 1; k < at.Length; k++) { int lo, hi; Range(at, Board(at), k, out lo, out hi); if (lo == hi) continue; yield return N(k) + "," + N(at[k] == lo ? hi : lo); yield break; } }
		public override void Hand(IPzHand h, string m) { string[] f = m.Split(','); int k = I(f[0]), to = I(f[1]), x = OX + (flat[k] ? at[k] : line[k]) * Cell + 23, y = OY + (flat[k] ? line[k] : at[k]) * Cell + 23, d = (to - at[k]) * Cell; h.Drag(x, y, x + (flat[k] ? d : 0), y + (flat[k] ? 0 : d)); }
	}

	/// <summary>
	/// A beam of light and mirrors. '&gt;' '&lt;' '^' 'v' lamps, '#' walls, 'C' crystals that all must shine, 'X' kegs that must stay dark, 'a' ('/') and 'b' ('\') mirrors to turn,
	/// 's' ('/') and 't' ('\') half mirrors to turn: they let the light through and turn it, too.
	/// </summary>
	public sealed class PzBeam : PzLevel
	{
		readonly string[] map; readonly int w, h, cell; char[] on; HashSet<int> lit; List<int[]> path;
		public PzBeam(params string[] map) { this.map = map; h = map.Length; w = map[0].Length; cell = Math.Min(46, Math.Min(500 / w, 296 / h)); }
		protected override void Start() { on = string.Concat(map).ToCharArray(); Shine(); }
		void Shine()
		{
			lit = new HashSet<int>(); path = new List<int[]>(); var seen = new HashSet<int>(); var q = new Stack<int>(); int[] dx = { 0, 1, 0, -1 }, dy = { -1, 0, 1, 0 }; for (int i = 0; i < on.Length; i++) { int d = "^>v<".IndexOf(on[i]); if (d >= 0) q.Push(i * 4 + d); }
			while (q.Count > 0) { int s = q.Pop(); if (!seen.Add(s)) continue; int d = s % 4, x = s / 4 % w, y = s / 4 / w, nx = x + dx[d], ny = y + dy[d]; if (nx < 0 || ny < 0 || nx >= w || ny >= h) { path.Add(new[] { x, y, d, 0 }); continue; } int n = ny * w + nx; char c = on[n]; bool stop = "#^>v<".IndexOf(c) >= 0; path.Add(new[] { x, y, d, stop ? 0 : 1 }); if (stop) continue; if (c == 'C') lit.Add(n); if (c == 'X') { lit.Add(n); continue; }
				if (c == 'a' || c == 's') q.Push(n * 4 + (d ^ 1)); if (c == 'b' || c == 't') q.Push(n * 4 + (3 - d)); if (c == '.' || c == 'C' || c == 's' || c == 't') q.Push(n * 4 + d); }
		}
		bool Right { get { for (int i = 0; i < on.Length; i++) if (on[i] == 'C' && !lit.Contains(i) || on[i] == 'X' && lit.Contains(i)) return false; return true; } }
		static bool Turns(char c) { return c == 'a' || c == 'b' || c == 's' || c == 't'; } static char Other(char c) { return c == 'a' ? 'b' : c == 'b' ? 'a' : c == 's' ? 't' : 's'; }
		protected override string Body() { return string.Concat(on.Where(Turns).Select(c => c.ToString()).ToArray()); }
		protected override bool Take(string b) { int[] can = Can; if (b.Length != can.Length) return false; for (int i = 0; i < b.Length; i++) { char m = on[can[i]]; if (b[i] != m && b[i] != Other(m)) return false; } for (int i = 0; i < b.Length; i++) on[can[i]] = b[i]; Shine(); return true; }
		int[] Can { get { return Enumerable.Range(0, on.Length).Where(i => Turns(on[i])).ToArray(); } }
		protected override bool Do(string m) { int i = I(m); if (i < 0 || i >= on.Length || !Turns(on[i])) return false; on[i] = Other(on[i]); Shine(); Solved = Right; return true; }
		int OX { get { return (W - w * cell) / 2; } } int OY { get { return (H - h * cell) / 2; } }
		public override string Foot { get { return "A click turns a mirror. A broken line lets half the light through."; } }
		public override void Down(int x, int y, int b, bool twice) { x -= OX; y -= OY; if (x >= 0 && y >= 0 && x < w * cell && y < h * cell) Act(N(y / cell * w + x / cell)); }
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, W, H, 0x181C28); int m = cell / 2; for (int i = 0; i < on.Length; i++) { int x = OX + i % w * cell, y = OY + i / w * cell; if (on[i] == '#') { g.Raised(x, y, cell, cell, 0x6A5A48); g.Fill(x + 4, y + cell / 2, cell - 8, 1, 0x3A3024); g.Fill(x + cell / 2, y + 4, 1, cell / 2 - 4, 0x3A3024); } else { g.Fill(x, y, cell, cell, 0x262E42); g.Frame(x, y, cell, cell, 0x1C2232); } }
			int[] dx = { 0, 1, 0, -1 }, dy = { -1, 0, 1, 0 }; for (int t = 0; t < 2; t++) foreach (int[] p in path) { int x = OX + p[0] * cell + m, y = OY + p[1] * cell + m, l = p[3] == 1 ? cell : m; g.Line(x, y, x + dx[p[2]] * l, y + dy[p[2]] * l, t == 0 ? 0xC88A10 : 0xFFF4A0, t == 0 ? 5 : 2); }
			for (int i = 0; i < on.Length; i++)
			{
				int x = OX + i % w * cell, y = OY + i / w * cell, d = "^>v<".IndexOf(on[i]), o = (cell - 32) / 2; char c = on[i];
				if (d >= 0) { g.Raised(x + 4, y + 4, cell - 8, cell - 8, 0xE84028); PzArt.Arrow(g, x + 8, y + 8, cell - 16, d, 0xFFF0A0, PzArt.Ink); } else if (c == 'C') g.Draw(PzArt.Pic(lit.Contains(i) ? "crystal1" : "crystal"), x + o, y + o); else if (c == 'X') { g.Draw(PzArt.Pic("keg"), x + o, y + o); if (lit.Contains(i)) { g.Frame(x + 1, y + 1, cell - 2, cell - 2, 0xFF6040); g.Frame(x + 2, y + 2, cell - 4, cell - 4, 0xFF6040); g.Text(x + cell - 8, y + 4, "!", 0xFFFFFF, true, 2); } }
				if (!Turns(c)) continue; bool up = c == 'a' || c == 's', half = c == 's' || c == 't'; const int e = 7; g.Oval(x + m - 3, y + m - 3, 7, 7, 0xD0D8E0, 0); g.Dotted(x + 2, y + 2, cell - 4, cell - 4, 0x8A94B0); int x0 = x + e, x1 = x + cell - e, y0 = up ? y + cell - e : y + e, y1 = up ? y + e : y + cell - e;
				if (half) { for (int k = 0; k < 5; k += 2) { g.Line(x0 + (x1 - x0) * k / 5, y0 + (y1 - y0) * k / 5, x0 + (x1 - x0) * (k + 1) / 5, y0 + (y1 - y0) * (k + 1) / 5, 0x081018, 7); g.Line(x0 + (x1 - x0) * k / 5, y0 + (y1 - y0) * k / 5, x0 + (x1 - x0) * (k + 1) / 5, y0 + (y1 - y0) * (k + 1) / 5, 0xFFFFFF, 4); } } else { g.Line(x0, y0, x1, y1, 0x081018, 7); g.Line(x0, y0, x1, y1, 0xE8F4FF, 4); }
			}
		}
		/// <summary>What the light reaches (the maker of the maps).</summary>
		public int Bright(char c) { return lit.Count(i => on[i] == c); } public string[] Moves(int bits) { int[] can = Can; return Enumerable.Range(0, can.Length).Where(k => (bits >> k & 1) != 0).Select(k => N(can[k])).ToArray(); }
		public List<int> Lit() { return path.Select(p => p[1] * w + p[0]).Concat(lit).Distinct().ToList(); }
		/// <summary>The ways of turning that are right, as bits over the mirrors.</summary>
		public List<int> Ways() { int[] can = Can; char[] now = (char[])on.Clone(); var l = new List<int>(); for (int t = 0; t < 1 << can.Length; t++) { for (int k = 0; k < can.Length; k++) on[can[k]] = (t >> k & 1) != 0 ? Other(now[can[k]]) : now[can[k]]; Shine(); if (Right) l.Add(t); } on = now; Shine(); return l; }
		static int Bits(int x) { int n = 0; while (x != 0) { x &= x - 1; n++; } return n; }
		public override IEnumerable<string> Answer() { List<int> l = Ways(); if (l.Count == 0) yield break; int t = l.OrderBy(Bits).First(); int[] can = Can; for (int k = 0; k < can.Length; k++) if ((t >> k & 1) != 0) yield return N(can[k]); }
		public override IEnumerable<string> Wrong() { yield return N(Can[0]); }
		public override void Hand(IPzHand hand, string m) { int i = I(m); hand.Click(OX + i % w * cell + cell / 2, OY + i / w * cell + cell / 2); }
	}

	/// <summary>A picture hidden in numbers: how many dark fields stand together in each row and column. Rows of '#' and '.'.</summary>
	public sealed class PzGrid : PzLevel
	{
		readonly string[] pic; readonly int w, h, cell; int[] at; readonly int[][] rows, cols; int paint = -1, last; readonly string what;
		public PzGrid(string what, params string[] pic) { this.what = what; this.pic = pic; h = pic.Length; w = pic[0].Length; rows = pic.Select(r => Runs(r.Select(c => c == '#'))).ToArray(); cols = Enumerable.Range(0, w).Select(x => Runs(pic.Select(r => r[x] == '#'))).ToArray(); cell = Math.Min(24, (H - 14 - cols.Max(c => c.Length) * 12) / h); }
		static int[] Runs(IEnumerable<bool> l) { var r = new List<int>(); int n = 0; foreach (bool b in l) { if (b) n++; else { if (n > 0) r.Add(n); n = 0; } } if (n > 0) r.Add(n); return r.Count == 0 ? new[] { 0 } : r.ToArray(); }
		protected override void Start() { at = new int[w * h]; paint = -1; } protected override string Body() { return string.Concat(at.Select(N).ToArray()); }
		protected override bool Take(string b) { if (b.Length != at.Length || b.Any(c => c < '0' || c > '2')) return false; at = b.Select(c => c - '0').ToArray(); return true; }
		bool RowGood(int y) { return Runs(Enumerable.Range(0, w).Select(x => at[y * w + x] == 1)).SequenceEqual(rows[y]); } bool ColGood(int x) { return Runs(Enumerable.Range(0, h).Select(y => at[y * w + x] == 1)).SequenceEqual(cols[x]); }
		protected override bool Do(string m) { int v = m[0] - '0', i = I(m.Substring(2)); if (v < 0 || v > 2 || i < 0 || i >= at.Length || at[i] == v) return false; at[i] = v; Solved = Enumerable.Range(0, h).All(RowGood) && Enumerable.Range(0, w).All(ColGood); return true; }
		int Left { get { return rows.Max(r => r.Sum(v => v > 9 ? 17 : 10)) + 8; } } int OX { get { return (W - w * cell - Left) / 2 + Left; } } int OY { get { return H - 6 - h * cell; } }
		public override string Foot { get { return Solved ? what : "Left button: dark. Right button: a cross, surely empty. Hold and pull for many."; } }
		int Field(int x, int y) { x -= OX; y -= OY; return x < 0 || y < 0 || x >= w * cell || y >= h * cell ? -1 : y / cell * w + x / cell; }
		public override void Down(int x, int y, int b, bool twice) { int i = Field(x, y); if (i < 0 || b > 1) return; int v = b == 0 ? 1 : 2; paint = at[i] == v ? 0 : v; last = i; Act(N(paint) + "," + N(i)); }
		public override void Move(int x, int y) { if (paint < 0) return; int i = Field(x, y); if (i < 0 || i == last) return; last = i; Act(N(paint) + "," + N(i)); if (Os != null) Os.Dirty(); }
		public override void Up(int x, int y, int b) { paint = -1; }
		public override void Draw(PcScreen g)
		{
			PzArt.Sheet(g); int ox = OX, oy = OY; for (int y = 0; y < h; y++) { bool good = RowGood(y); int x = ox - 6; for (int k = rows[y].Length - 1; k >= 0; k--) { string s = N(rows[y][k]); int n = PcFont.Wide(s, true); g.Text(x - n, oy + y * cell + (cell - 7) / 2, s, good ? 0xB0A488 : PzArt.Ink, true); x -= n + 4; } if (good) g.Fill(x + 2, oy + y * cell + cell / 2, ox - 8 - x, 1, 0xB0A488); }
			for (int x = 0; x < w; x++) { bool good = ColGood(x); int y = oy - 11; for (int k = cols[x].Length - 1; k >= 0; k--) { g.Middle(ox + x * cell, y, cell + 1, N(cols[x][k]), good ? 0xB0A488 : PzArt.Ink, true); y -= 12; } if (good) g.Fill(ox + x * cell + cell / 2, y + 11, 1, oy - y - 14, 0xB0A488); }
			for (int i = 0; i < at.Length; i++) { int x = ox + i % w * cell, y = oy + i / w * cell; g.Fill(x, y, cell, cell, at[i] == 1 ? 0x1C3C64 : 0xFFFFFF); g.Frame(x, y, cell + 1, cell + 1, 0xC8BCA0); if (at[i] == 2 && !Solved) { g.Line(x + 5, y + 5, x + cell - 5, y + cell - 5, 0xA09480); g.Line(x + cell - 5, y + 5, x + 5, y + cell - 5, 0xA09480); } }
			for (int k = 0; k <= w; k += 5) g.Fill(ox + k * cell, oy, 1, h * cell + 1, PzArt.Ink2); for (int k = 0; k <= h; k += 5) g.Fill(ox, oy + k * cell, w * cell + 1, 1, PzArt.Ink2);
		}
		/// <summary>Solved line by line, as people do; null when that isn't enough (or there are two pictures).</summary>
		public int[] Find()
		{
			var a = new int[w * h]; for (bool more = true; more;) { more = false; for (int l = 0; l < w + h; l++) { int n = l < h ? w : h, l0 = l; Func<int, int> f = k => l0 < h ? l0 * w + k : k * w + l0 - h; int[] run = l < h ? rows[l] : cols[l - h]; var can = new int[n]; Fill(run, 0, 0, n, new int[n], k => a[f(k)], can); for (int k = 0; k < n; k++) if (a[f(k)] == 0 && (can[k] == 1 || can[k] == 2)) { a[f(k)] = can[k]; more = true; } } }
			return a.Any(v => v == 0) ? null : a;
		}
		static void Fill(int[] run, int r, int from, int n, int[] now, Func<int, int> had, int[] can)
		{
			if (r == run.Length || run[0] == 0) { for (int k = from; k < n; k++) { if (had(k) == 1) return; now[k] = 2; } for (int k = 0; k < n; k++) can[k] |= now[k]; return; }
			int rest = run.Skip(r + 1).Sum(v => v + 1); for (int s = from; s + run[r] + rest <= n; s++) { bool good = true; for (int k = from; k < s && good; k++) { good = had(k) != 1; now[k] = 2; } if (!good) return; for (int k = s; k < s + run[r] && good; k++) { good = had(k) != 2; now[k] = 1; } int e = s + run[r]; if (good && e < n) { good = had(e) != 1; now[e] = 2; } if (good) Fill(run, r + 1, Math.Min(n, e + 1), n, now, had, can); }
		}
		public override IEnumerable<string> Answer() { int[] a = Find(); if (a == null) yield break; for (int i = 0; i < a.Length; i++) { if (a[i] == 1 && at[i] != 1) yield return "1," + N(i); else if (a[i] != 1 && at[i] == 1) yield return "0," + N(i); } }
		public override IEnumerable<string> Wrong() { yield return "1,0"; yield return "2,1"; }
		public override void Hand(IPzHand hand, string m) { int v = m[0] - '0', i = I(m.Substring(2)); hand.Click(OX + i % w * cell + cell / 2, OY + i / w * cell + cell / 2, v == 2 || v == 0 && at[i] == 2 ? 1 : 0); }
	}

	/// <summary>Twelve pearls, one of them false and heavier or lighter; three weighings. Nobody has decided beforehand which it is: the scales answer so that as many as possible are left, so a guess never hits.</summary>
	public sealed class PzWeigh : PzLevel
	{
		const int Pearls = 12, Times = 3; int[] at; List<string> seen; string told = ""; int naming; // (naming: this player's own: 1 heavier, 2 lighter)
		protected override void Start() { at = new int[Pearls]; seen = new List<string>(); told = ""; naming = 0; }
		static string Row(int[] a) { return string.Concat(a.Select(N).ToArray()); }
		protected override string Body() { return Row(at) + "," + string.Join(".", seen.ToArray()) + "," + told; }
		protected override bool Take(string b) { string[] f = b.Split(','); if (f[0].Length != Pearls || f[0].Any(c => c < '0' || c > '2')) return false; List<string> s = f[1].Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries).ToList(); if (s.Count > Times || s.Any(x => x.Length != Pearls + 1 || x[Pearls] < '0' || x[Pearls] > '2')) return false; at = f[0].Select(c => c - '0').ToArray(); seen = s; told = f[2].Length <= 4 ? f[2] : ""; naming = 0; return true; }
		/// <summary>What it can still be: 2 x pearl, one more when it is the lighter.</summary>
		List<int> Left { get { return Enumerable.Range(0, 2 * Pearls).Where(c => seen.All(s => Fall(s, c) == s[Pearls] - '0')).ToList(); } }
		/// <summary>0 level, 1 the left pan sinks, 2 the right one.</summary>
		static int Fall(string pans, int c) { int p = pans[c / 2] - '0'; return p == 0 ? 0 : c % 2 == 0 ? p : 3 - p; }
		protected override bool Do(string m)
		{
			switch (m[0])
			{
				case 'm': { int i = I(m.Substring(1)); at[i] = (at[i] + 1) % 3; return true; }
				case 'c': at = new int[Pearls]; return true;
				case 'w': { if (seen.Count >= Times || at.Count(a => a == 1) == 0 || at.Count(a => a == 1) != at.Count(a => a == 2)) return false; string s = Row(at); List<int> left = Left; int[] n = new int[3]; foreach (int c in left) n[Fall(s, c)]++; int best = n[1] >= n[2] ? 1 : 2; if (n[0] > n[best]) best = 0; seen.Add(s + N(best)); return true; }
				case 'h': case 'l': { int c = 2 * I(m.Substring(1)) + (m[0] == 'l' ? 1 : 0); if (c < 0 || c >= 2 * Pearls) return false; List<int> left = Left; if (left.Count == 1 && left[0] == c) { Solved = true; return true; } int truth = left.Where(x => x != c).DefaultIfEmpty(c).First(); Tries++; Start(); told = (truth % 2 == 0 ? "h" : "l") + N(truth / 2); return true; }
			}
			return false;
		}
		public override string Foot { get { return naming > 0 ? "Which pearl is the " + (naming == 1 ? "heavier" : "lighter") + " one? Click it." : "A click: into the left pan, into the right pan, back on the cloth."; } }
		static int PX(int i) { return 22 + i * 40; } const int PY = 258;
		public override void Down(int x, int y, int b, bool twice)
		{
			for (int i = 0; i < Pearls; i++) { bool on = In(x, y, PX(i) - 2, PY - 4, 36, 44); if (!on && at[i] > 0 && naming == 0) { int a, c; Pan(i, out a, out c); on = In(x, y, a, c, 20, 20); } if (!on) continue; if (naming > 0) { string m = (naming == 1 ? "h" : "l") + N(i); naming = 0; Act(m); } else Act("m" + N(i)); return; }
			if (In(x, y, 16, 214, 84, 24)) Act("w"); else if (In(x, y, 106, 214, 84, 24)) Act("c"); else if (In(x, y, 306, 214, 92, 24)) naming = naming == 1 ? 0 : 1; else if (In(x, y, 404, 214, 92, 24)) naming = naming == 2 ? 0 : 2; else naming = 0;
		}
		bool Same { get { return seen.Count > 0 && seen[seen.Count - 1].Substring(0, Pearls) == Row(at); } }
		void Pan(int i, out int x, out int y) { int side = at[i], n = 0; for (int k = 0; k < i; k++) if (at[k] == side) n++; int tilt = Same ? seen[seen.Count - 1][Pearls] - '0' : 0; x = (side == 1 ? 26 : 176) + n % 4 * 21; y = 120 + (tilt == 0 ? 0 : tilt == side ? 14 : -14) - n / 4 * 21; }
		static void Pearl(PcScreen g, int x, int y, int n, int no) { g.Oval(x, y, n, n, 0xECE8F4, 0x4A4458); g.Oval(x + n / 4, y + n / 6, n / 4, n / 5, 0xFFFFFF); g.Middle(x, y + n / 2 - 3, n + 1, N(no + 1), PzArt.Ink, true); }
		public override void Draw(PcScreen g)
		{
			PzArt.Sheet(g); int t = Same ? seen[seen.Count - 1][Pearls] - '0' : 0, a = t == 0 ? 0 : t == 1 ? 14 : -14; g.Fill(146, 40, 8, 156, 0x8A6A20); g.Fill(110, 194, 80, 10, 0x8A6A20); g.Line(68, 52 + a, 232, 52 - a, 0x5A4410, 7); g.Line(68, 52 + a, 232, 52 - a, 0xD8A830, 3); g.Oval(143, 44, 14, 14, 0xF4C030, 0x5A4410);
			foreach (int s in new[] { 0, 1 }) { int x = s == 0 ? 68 : 218 + 14, y = 52 + (s == 0 ? a : -a); g.Line(x, y, x - 48, y + 90, 0x5A4410); g.Line(x, y, x + 48, y + 90, 0x5A4410); g.Poly(0xD8A830, 0x5A4410, x - 54, y + 90, x + 54, y + 90, x + 38, y + 102, x - 38, y + 102); }
			for (int i = 0; i < Pearls; i++) { int x = PX(i); g.Oval(x, PY, 32, 32, at[i] > 0 ? 0xE0D4B8 : 0xCEBE98); if (at[i] == 0) Pearl(g, x + 1, PY, 30, i); else { g.Middle(x, PY + 12, 33, at[i] == 1 ? "left" : "right", PzArt.Ink2); int px, py; Pan(i, out px, out py); Pearl(g, px, py, 20, i); } }
			PzArt.Button(g, 16, 214, 84, 24, seen.Count < Times ? "Weigh (" + (Times - seen.Count) + " left)" : "None left"); PzArt.Button(g, 106, 214, 84, 24, "All back"); g.Right(300, 222, "The false one is", PzArt.Ink); PzArt.Button(g, 306, 214, 92, 24, "heavier: ...", naming == 1); PzArt.Button(g, 404, 214, 92, 24, "lighter: ...", naming == 2);
			int hx = 292; g.Text(hx, 14, "What the scales have said", PzArt.Ink, true); g.Fill(hx, 26, 204, 1, PzArt.Ink2);
			for (int i = 0; i < seen.Count; i++) { int y = 34 + i * 46; string l = Names(seen[i], '1'), r = Names(seen[i], '2'); int v = seen[i][Pearls] - '0'; g.Text(hx, y, "left:  " + l, PzArt.Ink); g.Text(hx, y + 12, "right: " + r, PzArt.Ink); g.Text(hx, y + 24, v == 0 ? "The same weight." : v == 1 ? "The LEFT pan sank." : "The RIGHT pan sank.", 0x8A3010, true); } if (seen.Count == 0) PzArt.Write(g, hx, 34, 200, told.Length > 0 ? "Wrong! It was number " + (I(told.Substring(1)) + 1) + ", the " + (told[0] == 'h' ? "heavier" : "lighter") + " one. New pearls, new luck." : "Nothing yet. As many pearls in one pan as in the other, please.", told.Length > 0 ? PzArt.Bad : PzArt.Ink2);
		}
		static string Names(string s, char side) { return string.Join(", ", Enumerable.Range(0, Pearls).Where(i => s[i] == side).Select(i => N(i + 1)).ToArray()); }
		// (three weighings that tell all twenty-four cases apart, whatever comes out)
		static readonly string[] plan = { "111222000120", "111000222210", "120120120102" };
		public override IEnumerable<string> Answer()
		{
			if (seen.Count > 0) yield return "!"; for (int p = 0; p < Times; p++) { for (int i = 0; i < Pearls; i++) while (at[i] != plan[p][i] - '0') yield return "m" + N(i); yield return "w"; } List<int> l = Left; if (l.Count == 1) yield return (l[0] % 2 == 0 ? "h" : "l") + N(l[0] / 2);
		}
		public override IEnumerable<string> Wrong() { yield return "h0"; yield return "m0"; yield return "m1"; yield return "m1"; yield return "w"; yield return "h0"; yield return "l1"; }
		public override void Hand(IPzHand h, string m) { if (m == "w") h.Click(50, 226); else if (m == "c") h.Click(140, 226); else { int i = I(m.Substring(1)); if (m[0] != 'm') h.Click(m[0] == 'h' ? 350 : 450, 226); h.Click(PX(i) + 15, PY + 15); } }
	}

	/// <summary>Four cabins in a row; who lives where, with which animal, drinking what. The clues are made for this world, just enough for one answer.</summary>
	public sealed class PzCabins : PzLevel
	{
		const int C = 4; static readonly string[][] names = { new[] { "Bruno", "Tilda", "Ask", "Hedda" }, new[] { "parrot", "cat", "dog", "goat" }, new[] { "tea", "milk", "juice", "cocoa" } }; static readonly string[][] says = { new[] { "Bruno", "Tilda", "Ask", "Hedda" }, new[] { "The parrot's owner", "The cat's owner", "The dog's owner", "The goat's owner" }, new[] { "Whoever drinks tea", "Whoever drinks milk", "Whoever drinks juice", "Whoever drinks cocoa" } }, low = { new[] { "Bruno", "Tilda", "Ask", "Hedda" }, new[] { "the parrot's owner", "the cat's owner", "the dog's owner", "the goat's owner" }, new[] { "whoever drinks tea", "whoever drinks milk", "whoever drinks juice", "whoever drinks cocoa" } };
		sealed class Clue { public string Text; public Func<int[][], bool> Good; public bool[] Table; } // (a[row][thing] = its cabin)
		static readonly int[][] orders = Orders(); static int[][] Orders() { var l = new List<int[]>(); for (int n = 0; n < 256; n++) { int[] p = { n & 3, n >> 2 & 3, n >> 4 & 3, n >> 6 & 3 }; if (p.Distinct().Count() == 4) l.Add(p); } return l.ToArray(); }
		int[] at, right; List<Clue> clues; static readonly Dictionary<uint, KeyValuePair<int[], List<Clue>>> made = new Dictionary<uint, KeyValuePair<int[], List<Clue>>>();
		protected override void Start()
		{
			at = Enumerable.Repeat(-1, 3 * C).ToArray(); lock (made) Find();
		}
		static uint warm;
		/// <summary>The clues take a moment to find: done beside the game some locks earlier, once for a world.</summary>
		internal static void Warm(uint seed) { if (warm == seed) return; warm = seed; System.Threading.ThreadPool.QueueUserWorkItem(o => { try { PzLevels.Make(7).Begin(seed); } catch { } }); }
		void Find()
		{
			KeyValuePair<int[], List<Clue>> had; if (made.TryGetValue(Seed, out had)) { right = had.Key; clues = had.Value; return; } PzDice d = Dice(); int[][] a = { d.Of(orders), d.Of(orders), d.Of(orders) }; right = new int[3 * C]; for (int r = 0; r < 3; r++) for (int k = 0; k < C; k++) right[r * C + a[r][k]] = k;
			var all = new List<int[][]>(); foreach (int[] x in orders) foreach (int[] y in orders) foreach (int[] z in orders) all.Add(new[] { x, y, z }); var pool = new List<Clue>();
			for (int i = 0; i < 3 * C; i++) for (int j = 0; j < 3 * C; j++)
			{
				int r = i / C, k = i % C, q = j / C, m = j % C; if (i == j) continue; int u = a[r][k], v = a[q][m];
				if (r < q && u == v && d.Next(3) == 0) pool.Add(new Clue { Text = says[r][k] + (q == 1 ? " has the " + names[1][m] + "." : " drinks " + names[2][m] + "."), Good = s => s[r][k] == s[q][m] });
				if (r < q && u != v && d.Next(3) == 0) pool.Add(new Clue { Text = says[r][k] + (q == 1 ? " doesn't have the " + names[1][m] + "." : " doesn't drink " + names[2][m] + "."), Good = s => s[r][k] != s[q][m] });
				if (i < j && Math.Abs(u - v) == 1) pool.Add(new Clue { Text = says[r][k] + " lives next door to " + low[q][m] + ".", Good = s => Math.Abs(s[r][k] - s[q][m]) == 1 });
				if (u < v) pool.Add(new Clue { Text = says[r][k] + " lives somewhere left of " + low[q][m] + ".", Good = s => s[r][k] < s[q][m] });
			}
			for (int i = 0; i < 3 * C; i++) { int r = i / C, k = i % C, u = a[r][k]; if (u == 0 || u == 3) pool.Add(new Clue { Text = says[r][k] + " lives at one of the ends.", Good = s => s[r][k] == 0 || s[r][k] == 3 }); else pool.Add(new Clue { Text = says[r][k] + " has a neighbour on both sides.", Good = s => s[r][k] == 1 || s[r][k] == 2 }); }
			d.Shuffle(pool); clues = new List<Clue>(); List<int> left = Enumerable.Range(0, all.Count).ToList(); foreach (Clue c in pool) { if (clues.Count(x => x.Text.Contains("left of")) >= 3 && c.Text.Contains("left of")) continue; List<int> n = left.Where(k => c.Good(all[k])).ToList(); if (n.Count == left.Count) continue; clues.Add(c); left = n; if (left.Count == 1) break; }
			foreach (Clue c in clues) c.Table = all.Select(c.Good).ToArray(); for (int i = clues.Count - 1; i >= 0; i--) { List<Clue> c = clues.Where((x, k) => k != i).ToList(); int n = 0; for (int k = 0; k < all.Count && n < 2; k++) if (c.All(x => x.Table[k])) n++; if (n == 1) clues = c; } foreach (Clue c in clues) c.Table = null; if (made.Count > 8) made.Clear(); made[Seed] = new KeyValuePair<int[], List<Clue>>(right, clues);
		}
		public int Clues { get { return clues.Count; } }
		protected override string Body() { return string.Concat(at.Select(v => N(v + 1)).ToArray()); }
		protected override bool Take(string b) { if (b.Length != at.Length || b.Any(c => c < '0' || c > '4')) return false; at = b.Select(c => c - '1').ToArray(); return true; }
		protected override bool Do(string m) { int i = I(m.Substring(1)); if (i < 0 || i >= at.Length) return false; at[i] = (at[i] + 1 + (m[0] == '-' ? C : 1)) % (C + 1) - 1; Solved = at.SequenceEqual(right); return true; }
		const int GX = 14, GY = 46, GW = 62, GH = 74;
		public override string Foot { get { return at.All(v => v >= 0) ? "Somebody is in the wrong place." : "Click a field: the next one. Right button: the one before."; } }
		public override void Down(int x, int y, int b, bool twice) { x -= GX; y -= GY; if (x >= 0 && y >= 0 && x < C * GW && y < 3 * GH) Act((b == 1 ? "-" : "+") + N(y / GH * C + x / GW)); }
		static void Who(PcScreen g, int x, int y, int k) { int[] hat = { 0xFFFFFF, 0xE84028, 0x2C6CC0, 0x5A3A20 }; g.Oval(x + 5, y + 8, 22, 22, 0xF4C49C, PzArt.Ink); g.Fill(x + 11, y + 17, 2, 3, 0); g.Fill(x + 19, y + 17, 2, 3, 0); g.Fill(x + 12, y + 24, 8, 1, 0); if (k == 0) { g.Oval(x + 6, y, 20, 10, hat[0], PzArt.Ink); g.Fill(x + 8, y + 7, 16, 4, hat[0]); g.Fill(x + 11, y + 21, 10, 2, 0x5A3A20); } else if (k == 1) { g.Poly(hat[1], PzArt.Ink, x + 4, y + 13, x + 16, y + 2, x + 28, y + 13); g.Oval(x + 24, y + 11, 6, 6, hat[1], PzArt.Ink); } else if (k == 2) { g.Oval(x + 6, y + 4, 20, 10, hat[2], PzArt.Ink); g.Fill(x + 17, y + 9, 14, 3, PzArt.Ink); } else { g.Oval(x + 9, y, 14, 12, 0xB8B8B8, PzArt.Ink); g.Oval(x + 10, y + 15, 6, 6, 0xF4C49C, PzArt.Ink); g.Oval(x + 17, y + 15, 6, 6, 0xF4C49C, PzArt.Ink); } }
		public override void Draw(PcScreen g)
		{
			PzArt.Sheet(g); for (int c = 0; c < C; c++) { g.Fill(GX + c * GW + 1, 14, GW - 3, 28, 0x8A5A2C); g.Middle(GX + c * GW, 18, GW, "Cabin", 0xFFF0D0); g.Middle(GX + c * GW, 29, GW, N(c + 1), 0xFFFFFF, true); }
			for (int i = 0; i < at.Length; i++) { int x = GX + i % C * GW, y = GY + i / C * GH; g.Raised(x, y, GW - 1, GH - 2, 0xF4ECD8); if (at[i] < 0) { g.Middle(x, y + 26, GW, "?", 0xB0A488, true, 3); continue; } if (i / C == 0) Who(g, x + 14, y + 10, at[i]); else g.Draw(PzArt.Pic(names[i / C][at[i]]), x + 14, y + 12); g.Middle(x, y + 54, GW, names[i / C][at[i]], PzArt.Ink, true); }
			int ty = 14; g.Text(276, ty, "What Olga remembers:", PzArt.Ink, true); ty += 17; foreach (Clue c in clues) { g.Fill(277, ty + 3, 3, 3, 0x8A3010); ty += PzArt.Write(g, 286, ty, 216, c.Text, PzArt.Ink, 11) + 5; } g.Text(16, 278, "Cabin 1 is at the left end. Everybody has one animal and one drink.", PzArt.Ink2);
		}
		public override IEnumerable<string> Answer() { for (int i = 0; i < at.Length; i++) while (at[i] != right[i]) yield return "+" + N(i); }
		public override IEnumerable<string> Wrong() { for (int i = 0; i < at.Length; i++) yield return "+" + N(i); }
		public override void Hand(IPzHand h, string m) { int i = I(m.Substring(1)); h.Click(GX + i % C * GW + 30, GY + i / C * GH + 30, m[0] == '-' ? 1 : 0); }
	}

	/// <summary>Four errands to places on this computer, and four counters to set to what was found there.</summary>
	public sealed class PzErrands : PzLevel
	{
		readonly string[] text; readonly int[] right; int[] at; public PzErrands(string[] text, int[] right) { this.text = text; this.right = right; }
		protected override void Start() { at = new int[2 * right.Length]; } protected override string Body() { return string.Concat(at.Select(N).ToArray()); }
		protected override bool Take(string b) { if (b.Length != at.Length || b.Any(c => c < '0' || c > '9')) return false; at = b.Select(c => c - '0').ToArray(); return true; }
		protected override bool Do(string m) { if (m == "t") { for (int i = 0; i < right.Length; i++) if (at[2 * i] * 10 + at[2 * i + 1] != right[i]) return Miss(); Solved = true; return true; } int k = I(m.Substring(1)); if (k < 0 || k >= at.Length) return false; at[k] = (at[k] + (m[0] == '+' ? 1 : 9)) % 10; return true; }
		static int X(int k) { return 392 + k % 2 * 32; } static int Y(int k) { return 28 + k / 2 * 60; }
		public override void Down(int x, int y, int b, bool twice) { for (int k = 0; k < at.Length; k++) { if (In(x, y, X(k), Y(k) - 14, 28, 13)) { Act("+" + N(k)); return; } if (In(x, y, X(k), Y(k) + 27, 28, 13)) { Act("-" + N(k)); return; } } if (In(x, y, 206, 272, 100, 24)) Act("t"); }
		public override string Foot { get { return "Everything there is to find is on this computer."; } }
		public override void Draw(PcScreen g)
		{
			PzArt.Sheet(g); for (int i = 0; i < right.Length; i++) { int y = 14 + i * 60; g.Fill(18, y, 474, 52, i % 2 == 0 ? 0xFBF6E4 : 0xF0E6C8); g.Oval(26, y + 14, 24, 24, 0x8A3010, PzArt.Ink); g.Middle(26, y + 22, 25, N(i + 1), 0xFFFFFF, true); PzArt.Write(g, 62, y + 10, 310, text[i], PzArt.Ink); }
			for (int k = 0; k < at.Length; k++) { int x = X(k), y = Y(k); g.Raised(x, y - 14, 28, 13); g.Raised(x, y + 27, 28, 13); for (int i = 0; i < 4; i++) { g.Fill(x + 13 - i, y - 10 + i, 2 + 2 * i, 1, 0); g.Fill(x + 10 + i, y + 31 + i, 8 - 2 * i, 1, 0); } g.Fill(x, y, 28, 26, 0x181410); g.Fill(x + 1, y + 2, 26, 22, 0xF8F4E8); g.Middle(x, y + 6, 29, N(at[k]), PzArt.Ink, true, 2); } PzArt.Button(g, 206, 272, 100, 24, "Turn the key", true);
		}
		public override IEnumerable<string> Answer() { for (int k = 0; k < at.Length; k++) { int want = k % 2 == 0 ? right[k / 2] / 10 : right[k / 2] % 10; while (at[k] != want) yield return ((want - at[k] + 10) % 10 <= 5 ? "+" : "-") + N(k); } yield return "t"; }
		public override IEnumerable<string> Wrong() { yield return "t"; yield return "+1"; yield return "t"; }
		public override void Hand(IPzHand h, string m) { if (m == "t") h.Click(256, 284); else { int k = I(m.Substring(1)); h.Click(X(k) + 14, Y(k) + (m[0] == '+' ? -8 : 33)); } }
	}
}
