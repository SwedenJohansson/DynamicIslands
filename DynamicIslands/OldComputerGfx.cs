using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The old computer's picture (OldComputer): everything on its screen is drawn into one small picture of 640 x 480 dots by plain arithmetic, no call into
	/// Unity, so the same code draws the pictures of the offline check. Colours are 0xRRGGBB; a dot of 0 is nothing (sprites). The window shows it in whole multiples.
	/// </summary>
	public sealed class PcScreen
	{
		public readonly int W, H;
		/// <summary>Red in the lowest byte, as Unity's RGBA32 wants them; the first row is the top one.</summary>
		public readonly uint[] Px;
		int ox, oy, cx0, cy0, cx1, cy1;

		public PcScreen(int w, int h) { W = w; H = h; Px = new uint[w * h]; cx1 = w; cy1 = h; }

		public static uint Dot(int rgb) { return 0xFF000000u | (uint)((rgb & 0xFF) << 16) | (uint)(rgb & 0xFF00) | (uint)((rgb >> 16) & 0xFF); }

		#region Where it draws

		public struct Place { internal int X, Y, A, B, C, D; }
		/// <summary>From here on (0, 0) is this spot, and nothing is drawn outside this box. Give what it returns to Back.</summary>
		public Place Go(int x, int y, int w, int h)
		{
			var p = new Place { X = ox, Y = oy, A = cx0, B = cy0, C = cx1, D = cy1 };
			ox += x; oy += y; cx0 = Math.Max(cx0, ox); cy0 = Math.Max(cy0, oy); cx1 = Math.Min(cx1, ox + w); cy1 = Math.Min(cy1, oy + h);
			return p;
		}
		/// <summary>From here on everything is drawn this much farther right and down; the box stays.</summary>
		internal void Shift(int x, int y) { ox += x; oy += y; }
		/// <summary>All dots of another picture, see-through ones too, as far as they are on this one.</summary>
		internal void Copy(PcScreen s, int x, int y) { int a = Math.Max(0, -x), n = Math.Min(s.W, W - x) - a; if (n <= 0) return; for (int j = Math.Max(0, -y); j < s.H && y + j < H; j++) Buffer.BlockCopy(s.Px, (j * s.W + a) * 4, Px, ((y + j) * W + x + a) * 4, n * 4); }
		public void Back(Place p) { ox = p.X; oy = p.Y; cx0 = p.A; cy0 = p.B; cx1 = p.C; cy1 = p.D; }

		#endregion

		#region Shapes

		public void Clear(uint dot) { for (int i = 0; i < Px.Length; i++) Px[i] = dot; }

		public void Set(int x, int y, int rgb) { x += ox; y += oy; if (x >= cx0 && x < cx1 && y >= cy0 && y < cy1) Px[y * W + x] = Dot(rgb); }

		public void Fill(int x, int y, int w, int h, int rgb)
		{
			int a = Math.Max(x + ox, cx0), b = Math.Max(y + oy, cy0), c = Math.Min(x + ox + w, cx1), d = Math.Min(y + oy + h, cy1);
			uint v = Dot(rgb);
			if (a >= c || b >= d) return; int n = c - a, first = b * W + a; for (int i = first; i < first + n; i++) Px[i] = v;
			if (n < 12) { for (int j = b + 1; j < d; j++) for (int i = j * W + a, e = i + n; i < e; i++) Px[i] = v; } else for (int j = b + 1; j < d; j++) Buffer.BlockCopy(Px, first * 4, Px, (j * W + a) * 4, n * 4);
		}

		/// <summary>Every other dot (what is chosen, a dimmed screen).</summary>
		public void Dither(int x, int y, int w, int h, int rgb)
		{
			int a = Math.Max(x + ox, cx0), b = Math.Max(y + oy, cy0), c = Math.Min(x + ox + w, cx1), d = Math.Min(y + oy + h, cy1);
			uint v = Dot(rgb);
			for (int j = b; j < d; j++) for (int i = a + ((a + j) & 1); i < c; i += 2) Px[j * W + i] = v;
		}

		public void Frame(int x, int y, int w, int h, int rgb) { Fill(x, y, w, 1, rgb); Fill(x, y + h - 1, w, 1, rgb); Fill(x, y, 1, h, rgb); Fill(x + w - 1, y, 1, h, rgb); }

		/// <summary>A frame of dots, one by one.</summary>
		public void Dotted(int x, int y, int w, int h, int rgb)
		{
			for (int i = 0; i < w; i += 2) { Set(x + i, y, rgb); Set(x + i, y + h - 1, rgb); }
			for (int i = 0; i < h; i += 2) { Set(x, y + i, rgb); Set(x + w - 1, y + i, rgb); }
		}

		void Edge(int x, int y, int w, int h, int light, int dark) { Fill(x, y, w - 1, 1, light); Fill(x, y, 1, h - 1, light); Fill(x, y + h - 1, w, 1, dark); Fill(x + w - 1, y, 1, h, dark); }

		/// <summary>A grey thing that stands out: a button, a window.</summary>
		public void Raised(int x, int y, int w, int h, int face = PcLook.Face) { Fill(x, y, w, h, face); Edge(x, y, w, h, PcLook.Light, PcLook.Black); Edge(x + 1, y + 1, w - 2, h - 2, PcLook.Pale, PcLook.Shade); }
		/// <summary>The same with one thin edge (small tiles).</summary>
		public void Tile(int x, int y, int w, int h, int face = PcLook.Face) { Fill(x, y, w, h, face); Edge(x, y, w, h, PcLook.Light, PcLook.Shade); }
		public void Pushed(int x, int y, int w, int h) { Fill(x, y, w, h, PcLook.Face); Edge(x, y, w, h, PcLook.Black, PcLook.Light); Edge(x + 1, y + 1, w - 2, h - 2, PcLook.Shade, PcLook.Pale); }
		/// <summary>Only its edge, two dots wide, round this box: something to write or look into.</summary>
		public void Sunken(int x, int y, int w, int h) { Edge(x - 2, y - 2, w + 4, h + 4, PcLook.Shade, PcLook.Light); Edge(x - 1, y - 1, w + 2, h + 2, PcLook.Black, PcLook.Pale); }
		/// <summary>A sunken edge one dot wide.</summary>
		public void Hollow(int x, int y, int w, int h) { Edge(x - 1, y - 1, w + 2, h + 2, PcLook.Shade, PcLook.Light); }
		public void Groove(int x, int y, int w) { Fill(x, y, w, 1, PcLook.Shade); Fill(x, y + 1, w, 1, PcLook.Light); }

		public void Line(int x0, int y0, int x1, int y1, int rgb, int wide = 1)
		{
			int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, e = dx + dy, o = (wide - 1) / 2;
			for (;;) { if (wide == 1) Set(x0, y0, rgb); else Fill(x0 - o, y0 - o, wide, wide, rgb); if (x0 == x1 && y0 == y1) return; int t = 2 * e; if (t >= dy) { e += dy; x0 += sx; } if (t <= dx) { e += dx; y0 += sy; } }
		}

		/// <summary>An oval in the box, filled; edge: the colour of its rim (-1: none).</summary>
		public void Oval(int x, int y, int w, int h, int rgb, int edge = -1)
		{
			if (edge >= 0) { Oval(x, y, w, h, edge); Oval(x + 1, y + 1, w - 2, h - 2, rgb); return; }
			float rx = w / 2f, ry = h / 2f;
			for (int j = 0; j < h; j++) { float v = (j + .5f - ry) / ry, s = 1f - v * v; if (s < 0f) continue; float half = rx * (float)Math.Sqrt(s); int a = (int)Math.Round(rx - half), b = (int)Math.Round(rx + half); if (b > a) Fill(x + a, y + j, b - a, 1, rgb); }
		}

		/// <summary>A filled outline (x, y pairs); edge: the colour of its rim (-1: none).</summary>
		readonly List<float> cross = new List<float>();
		public void Poly(int rgb, int edge, params int[] p)
		{
			int n = p.Length / 2, lo = int.MaxValue, hi = int.MinValue; for (int i = 0; i < n; i++) { lo = Math.Min(lo, p[2 * i + 1]); hi = Math.Max(hi, p[2 * i + 1]); }
			List<float> at = cross;
			for (int y = lo; y < hi; y++)
			{
				at.Clear(); float m = y + .5f;
				for (int i = 0, j = n - 1; i < n; j = i++) { float a = p[2 * i + 1], b = p[2 * j + 1]; if (a <= m && b > m || b <= m && a > m) at.Add(p[2 * i] + (m - a) / (b - a) * (p[2 * j] - p[2 * i])); }
				for (int i = 1; i < at.Count; i++) { float v = at[i]; int k = i - 1; for (; k >= 0 && at[k] > v; k--) at[k + 1] = at[k]; at[k + 1] = v; } for (int i = 0; i + 1 < at.Count; i += 2) { int a = (int)Math.Round(at[i]), b = (int)Math.Round(at[i + 1]); if (b > a) Fill(a, y, b - a, 1, rgb); }
			}
			if (edge >= 0) for (int i = 0, j = n - 1; i < n; j = i++) Line(p[2 * j], p[2 * j + 1], p[2 * i], p[2 * i + 1], edge);
		}

		#endregion

		#region Pictures and letters

		public void Draw(PcScreen s, int x, int y, int times = 1, bool grey = false)
		{
			for (int j = 0; j < s.H * times; j++)
			{
				int Y = y + oy + j; if (Y < cy0 || Y >= cy1) continue; int from = j / times * s.W;
				for (int i = 0; i < s.W * times; i++) { int X = x + ox + i; if (X < cx0 || X >= cx1) continue; uint v = s.Px[from + i / times]; if (v != 0) Px[Y * W + X] = grey ? (((v >> 8) & 255) > 150 ? Dot(PcLook.Face) : Dot(PcLook.Shade)) : v; }
			}
		}

		/// <summary>A picture of numbers (Paint's), each a colour of this list.</summary>
		public void Draw(byte[] dots, int w, int h, int x, int y, int[] colours, int every = 1)
		{
			var c = new uint[colours.Length]; for (int i = 0; i < c.Length; i++) c[i] = Dot(colours[i]);
			for (int j = 0; j < h / every; j++) { int Y = y + oy + j; if (Y < cy0 || Y >= cy1) continue; int a = Math.Max(0, cx0 - x - ox), b = Math.Min(w / every, cx1 - x - ox), o = Y * W + x + ox, f = j * every * w; for (int i = a; i < b; i++) Px[o + i] = c[dots[f + i * every]]; }
		}

		/// <summary>Writes a line; returns how wide it is.</summary>
		public int Text(int x, int y, string s, int rgb = PcLook.Black, bool bold = false, int times = 1)
		{
			int from = x; if (string.IsNullOrEmpty(s)) return 0;
			foreach (char ch in s)
			{
				PcFont.Glyph g = PcFont.Of(ch, bold);
				for (int j = 0; j < g.Rows.Length; j++) { int row = g.Rows[j]; if (row == 0) continue; for (int i = 0; i < g.W; i++) if ((row >> i & 1) != 0) { if (times == 1) { Set(x + i, y + g.Top + j, rgb); if (bold) Set(x + i + 1, y + g.Top + j, rgb); } else Fill(x + i * times, y + (g.Top + j) * times, times + (bold ? 1 : 0), times, rgb); } }
				x += (g.W + 1 + (bold ? 1 : 0)) * times;
			}
			return x - from;
		}
		public void Middle(int x, int y, int w, string s, int rgb = PcLook.Black, bool bold = false, int times = 1) { Text(x + (w - PcFont.Wide(s, bold) * times) / 2, y, s, rgb, bold, times); }
		public void Right(int x, int y, string s, int rgb = PcLook.Black, bool bold = false) { Text(x - PcFont.Wide(s, bold), y, s, rgb, bold); }

		/// <summary>Half as big: each dot the mean of four (small icons from the big ones).</summary>
		public PcScreen Half()
		{
			var r = new PcScreen(W / 2, H / 2);
			for (int y = 0; y < r.H; y++) for (int x = 0; x < r.W; x++)
			{
				int n = 0, a = 0, b = 0, c = 0; for (int k = 0; k < 4; k++) { uint v = Px[(y * 2 + (k >> 1)) * W + x * 2 + (k & 1)]; if (v == 0) continue; n++; a += (int)(v & 255); b += (int)(v >> 8 & 255); c += (int)(v >> 16 & 255); }
				if (n >= 2) r.Px[y * r.W + x] = 0xFF000000u | (uint)(c / n) << 16 | (uint)(b / n) << 8 | (uint)(a / n);
			}
			return r;
		}
		/// <summary>Turned a quarter to the left (the start menu's edge reads upwards).</summary>
		public PcScreen Turned() { var r = new PcScreen(H, W); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) r.Px[(W - 1 - x) * H + y] = Px[y * W + x]; return r; }

		#endregion
	}

	/// <summary>The colours of its desktop.</summary>
	public static class PcLook
	{
		public const int Face = 0xC3C3C0, Light = 0xFFFFFF, Pale = 0xDEDEDA, Shade = 0x82827E, Black = 0x000000, White = 0xFFFFFF, TitleOff = 0x82827E, Paper = 0xFFFFFF;
		/// <summary>Desktop, title from and to: what the control panel changes. Set before a computer draws itself.</summary>
		public static int Desk = 0x008080, Title = 0x0A1A84, TitleTo = 0x2C5FC0, Chosen = 0x0A1A84;
		public static readonly string[] ThemeNames = { "Lagoon", "Night watch", "Mango", "Kelp", "Coral", "Plank" };
		static readonly int[] looks = { 0x008080, 0x0A1A84, 0x2C5FC0, 0x1C2A48, 0x5A1E78, 0x9A4CB8, 0xC87828, 0xA02818, 0xE87038, 0x2E6E46, 0x14502C, 0x4CA060, 0xC46A90, 0x98205C, 0xE070A0, 0x7A6248, 0x4E3018, 0xA87840 };
		public static int Of(int theme, int which) { return looks[theme * 3 + which]; }
		public static void Use(int theme) { theme = 3 * Math.Max(0, Math.Min(theme, looks.Length / 3 - 1)); Desk = looks[theme]; Title = looks[theme + 1]; TitleTo = looks[theme + 2]; Chosen = Title; }
		/// <summary>Paint's sixteen.</summary>
		public static readonly int[] Sixteen = { 0xFFFFFF, 0x000000, 0x808080, 0xC0C0C0, 0x8A1420, 0xE8282C, 0xF08A24, 0xF8E23A, 0x1E6E2C, 0x3CC04A, 0x127C80, 0x48D8E4, 0x16288C, 0x3A6CF0, 0x7A2C94, 0xF07CC0 };
	}

	/// <summary>Its own small letters: capitals seven dots high, small ones five.</summary>
	public static class PcFont
	{
		public const int High = 12;
		/// <summary>Rows from Top down (0 = a capital's top row, 7 and 8 lie under the line); the lowest bit is the left dot.</summary>
		public sealed class Glyph { public int W, Top; public int[] Rows; }

		static readonly string[] art = {
			"A.###./#...#/#...#/#####/#...#/#...#/#...#", "B####./#...#/#...#/####./#...#/#...#/####.", "C.###./#...#/#..../#..../#..../#...#/.###.", "D####./#...#/#...#/#...#/#...#/#...#/####.",
			"E####/#.../#.../###./#.../#.../####", "F####/#.../#.../###./#.../#.../#...", "G.###./#...#/#..../#.###/#...#/#...#/.###.", "H#...#/#...#/#...#/#####/#...#/#...#/#...#",
			"I###/.#./.#./.#./.#./.#./###", "J..##/...#/...#/...#/#..#/#..#/.##.", "K#...#/#..#./#.#../##.../#.#../#..#./#...#", "L#.../#.../#.../#.../#.../#.../####",
			"M#.....#/##...##/#.#.#.#/#..#..#/#.....#/#.....#/#.....#", "N#...#/##..#/##..#/#.#.#/#..##/#..##/#...#", "O.###./#...#/#...#/#...#/#...#/#...#/.###.", "P####./#...#/#...#/####./#..../#..../#....",
			"Q.###./#...#/#...#/#...#/#.#.#/#..#./.##.#", "R####./#...#/#...#/####./#.#../#..#./#...#", "S.###./#...#/#..../.###./....#/#...#/.###.", "T#####/..#../..#../..#../..#../..#../..#..",
			"U#...#/#...#/#...#/#...#/#...#/#...#/.###.", "V#...#/#...#/#...#/#...#/.#.#./.#.#./..#..", "W#.....#/#.....#/#..#..#/#..#..#/#.#.#.#/##...##/#.....#", "X#...#/#...#/.#.#./..#../.#.#./#...#/#...#",
			"Y#...#/#...#/.#.#./..#../..#../..#../..#..", "Z#####/....#/...#./..#../.#.../#..../#####",
			"a..../..../.##./...#/.###/#..#/.###", "b#.../#.../###./#..#/#..#/#..#/###.", "c..../..../.##./#..#/#.../#..#/.##.", "d...#/...#/.###/#..#/#..#/#..#/.###", "e..../..../.##./#..#/####/#.../.###",
			"f..#/.#./###/.#./.#./.#./.#.", "g..../..../.###/#..#/#..#/#..#/.###/...#/.##.", "h#.../#.../###./#..#/#..#/#..#/#..#", "i#/./#/#/#/#/#", "j.#/../.#/.#/.#/.#/.#/.#/#.", "k#.../#.../#..#/#.#./##../#.#./#..#",
			"l#/#/#/#/#/#/#", "m...../...../##.#./#.#.#/#.#.#/#.#.#/#.#.#", "n..../..../###./#..#/#..#/#..#/#..#", "o..../..../.##./#..#/#..#/#..#/.##.", "p..../..../###./#..#/#..#/#..#/###./#.../#...",
			"q..../..../.###/#..#/#..#/#..#/.###/...#/...#", "r.../.../#.#/##./#../#../#..", "s..../..../.###/#.../.##./...#/###.", "t.#./.#./###/.#./.#./.#./..#", "u..../..../#..#/#..#/#..#/#..#/.###",
			"v...../...../#...#/#...#/.#.#./.#.#./..#..", "w...../...../#...#/#.#.#/#.#.#/#.#.#/.#.#.", "x...../...../#...#/.#.#./..#../.#.#./#...#", "y..../..../#..#/#..#/#..#/#..#/.###/...#/.##.", "z..../..../####/...#/.##./#.../####",
			"0.##./#..#/#..#/#..#/#..#/#..#/.##.", "1..#./.##./..#./..#./..#./..#./.###", "2.##./#..#/...#/..#./.#../#.../####", "3.##./#..#/...#/.##./...#/#..#/.##.", "4..#./.##./#.#./#.#./####/..#./..#.",
			"5####/#.../###./...#/...#/#..#/.##.", "6.##./#.../#.../###./#..#/#..#/.##.", "7####/...#/..#./..#./.#../.#../.#..", "8.##./#..#/#..#/.##./#..#/#..#/.##.", "9.##./#..#/#..#/.###/...#/...#/.##.",
			"  ./.", ".././././././#", ",../../../../../../.#/#.", ":././#/././#/.", ";../../.#/../../.#/.#/#.", "!#/#/#/#/#/./#", "?.##./#..#/...#/..#./.#../..../.#..", "'#/#", "\"#.#/#.#", "(.#/#./#./#./#./#./.#", ")#./.#/.#/.#/.#/.#/#.",
			"[##/#./#./#./#./#./##", "]##/.#/.#/.#/.#/.#/##", "{..#/.#./.#./#../.#./.#./..#", "}#../.#./.#./..#/.#./.#./#..", "/...#/...#/..#./..#./.#../#.../#...", "\\#.../#.../.#../.#../..#./...#/...#", "-.../.../.../###", "_..../..../..../..../..../..../..../####",
			"+...../...../..#../..#../#####/..#../..#..", "=..../..../..../####/..../####", "*...../#.#.#/.###./#####/.###./#.#.#", "#.#.#./.#.#./#####/.#.#./#####/.#.#./.#.#.", "%##..#/##..#/...#./..#../.#.../#..##/#..##", "&.##../#..#./#.#../.#.../#.#.#/#..#./.##.#",
			"@.####./#....#/#.##.#/#.##.#/#.###./#...../.####.", "<...#/..#./.#../#.../.#../..#./...#", ">#.../.#../..#./...#/..#./.#../#...", "|#/#/#/#/#/#/#/#/#", "~...../...../...../.#..#/#.##.", "^..#../.#.#./#...#", "`#./.#", "$..#../.####/#.#../.###./..#.#/####./..#..",
			"\u0131././#/#/#/#/#", "\u00DF.##./#..#/#..#/#.#./#..#/#..#/#.#.", "\u00E6....../....../.####./#..#.#/#####./#..#../.####.", "\u00C6.######/#..#.../#..#.../######./#..#.../#..#.../#..####", "\u0153....../....../.####./#..#.#/#..##./#..#../.####.", "\u0152.######/#..#.../#..#.../#..###./#..#.../#..#.../.######",
			"\u00F0.#.#/..#./.#.#/.###/#..#/#..#/.##.", "\u00FE#.../#.../###./#..#/#..#/#..#/###./#.../#...", "\u00DE#.../###./#..#/#..#/#..#/###./#...", "\u20AC..##/.#../####/.#../####/.#../..##", "\u00A3..##./.#..#/.#.../###../.#.../.#.../#####", "\u00D7...../#...#/.#.#./..#../.#.#./#...#", "\u00F7...../..#../...../#####/...../..#..",
			"\u00BF..#./..../..#./.#../#.../#..#/.##.", "\u00A1#/./#/#/#/#/#", "\u00B0.#./#.#/.#.", "\u00A7.##/#../.#./#.#/.#./..#/##.", "\u2018.#/#.", "\u2019.#/#.", "\u201C.#.#/#.#.", "\u201D.#.#/#.#.", "\u201E..../..../..../..../..../..../.#.#/#.#.", "\u201A../../../../../../.#/#.", "\u00AB...../...../.#.#./#.#../.#.#.", "\u00BB...../...../.#.#./..#.#/.#.#.",
			"\u2013..../..../..../####", "\u2014....../....../....../######", "\u2026...../...../...../...../...../...../#.#.#", "\u2022.../.../###/###/###", "\u00B7././.#/", "\u00BD#....../#...#../#..#.../#.#.##./..#...#/.#...#./#...###", "\u00B2##./..#/.#./###", "\u00B4.#/#.", "\u00B5..../..../#..#/#..#/#..#/###./#.../#..." };
		/// <summary>From U+00C0: the letter and the mark over it.</summary>
		const string Latin = "A`A'A^A~A:AoA C,E`E'E^E:I`I'I^I:D N~O`O'O^O~O:x O/U`U'U^U:Y'P s a`a'a^a~a:aoa c,e`e'e^e:i`i'i^i:d n~o`o'o^o~o:- o/u`u'u^u:y'p y:";

		/// <summary>From U+0100, in the same way: the rest of Europe.</summary>
		const string More = "A=a=AuauA;a;C'c'C^c^C.c.CvcvDvdvD/d/E=e=EueuE.e.E;e;EvevG^g^GuguG.g.G,g,H^h^H=h=I~i~I=i=IuiuI;i;I.i I i J^j^K,k,k L'l'L,l,LvlvL.l L/l/N'n'N,n,Nvnvn N,n,O=o=OuouO\"o\"O o R'r'R,r,RvrvS's'S^s^S,s,SvsvT,t,TvtvT=t=U~u~U=u=UuuuUouoU\"u\"U;u;W^w^Y^y^Y:Z'z'Z.z.Zvzvf ";

		static readonly Dictionary<char, Glyph> all = Make();
		static Glyph odd;

		static Dictionary<char, Glyph> Make()
		{
			var d = new Dictionary<char, Glyph>();
			foreach (string a in art) d[a[0]] = Read(a.Substring(1));
			d[' '] = new Glyph { W = 2, Rows = new int[0] };
			odd = Read("####/#..#/#..#/#..#/#..#/#..#/####");
			for (int i = 0; i < 128; i++) { char c = (char)(0x100 + i); if (!d.ContainsKey(c)) d[c] = Marked(d[More[2 * i]], More[2 * i + 1]); }
			for (int i = 0; i < 64; i++) if (!d.ContainsKey((char)(0xC0 + i))) d[(char)(0xC0 + i)] = Marked(d[Latin[2 * i]], Latin[2 * i + 1]);
			return d;
		}

		static Glyph Read(string s)
		{
			string[] r = s.Split('/'); var g = new Glyph { W = r[0].Length, Rows = new int[r.Length] };
			for (int j = 0; j < r.Length; j++) for (int i = 0; i < r[j].Length; i++) if (r[j][i] == '#') { g.Rows[j] |= 1 << i; g.W = Math.Max(g.W, i + 1); }
			return g;
		}

		static Glyph Marked(Glyph b, char mark)
		{
			if (mark == ' ') return b;
			var g = new Glyph { W = Math.Max(3, b.W), Top = -3, Rows = new int[Math.Max(b.Rows.Length, 9) + 3] };
			int push = (g.W - b.W) / 2; for (int j = 0; j < b.Rows.Length; j++) g.Rows[j + 3] = b.Rows[j] << push;
			bool small = b.Rows.Length > 1 && b.Rows[0] == 0 || b.W == 1; if (b.W == 1) g.Rows[3] = 0; // (an i loses its dot)
			int y = small ? 3 : 1, m = g.W / 2;
			switch (mark)
			{
				case '`': g.Rows[y] |= 1 << m - 1; g.Rows[y + (small ? 1 : 0)] |= 1 << m; break;
				case '\'': g.Rows[y] |= 1 << m; if (small) g.Rows[y + 1] |= 1 << m - 1; else g.Rows[y] |= 1 << m + 1; break;
				case '^': g.Rows[y - 1] |= 1 << m; g.Rows[y] |= 1 << m - 1 | 1 << m + 1; break;
				case '~': g.Rows[y] |= 1 << m - 1 | 1 << m + 1; g.Rows[y - 1] |= 1 << m; break;
				case ':': int l = g.W == 4 ? 0 : m - 1, r = g.W == 4 ? 3 : m + 1; if (g.W == 5) { l = 1; r = 3; } g.Rows[y] |= 1 << l | 1 << r; break;
				case 'o': if (small) { g.Rows[y - 2] |= 6; g.Rows[y - 1] |= 9; g.Rows[y] |= 6; } else { g.Rows[0] |= 4; g.Rows[1] |= 10; g.Rows[2] |= 4; } break;
				case '=': g.Rows[y] |= 7 << m - 1; break;
				case 'u': g.Rows[y - 1] |= 1 << m - 1 | 1 << m + 1; g.Rows[y] |= 1 << m; break;
				case 'v': g.Rows[y - 1] |= 1 << m - 1 | 1 << m + 1; g.Rows[y] |= 1 << m; break;
				case '.': g.Rows[y] |= 1 << m; break;
				case '"': g.Rows[y] |= 1 << m - 1 | 1 << m + 1; if (small) g.Rows[y + 1] |= (1 << m - 1 | 1 << m + 1) >> 1; break;
				case ';': g.Rows[10] |= 1 << g.W - 2; g.Rows[11] |= 1 << g.W - 1; break;
				case ',': g.Rows[10] |= 1 << m; g.Rows[11] |= 1 << m - 1; break;
				case '/': for (int j = 0; j < (small ? 5 : 7); j++) g.Rows[(small ? 5 : 3) + j] |= 1 << Math.Max(0, g.W - 1 - (small ? j : j * 5 / 7)); break;
			}
			return g;
		}

		/// <summary>Bold is each letter twice, one dot apart; these would run full of ink, so they have a wider shape of their own.</summary>
		static readonly Dictionary<char, Glyph> fat = new Dictionary<char, Glyph> { ['m'] = Read("......./......./######./#..#..#/#..#..#/#..#..#/#..#..#"), ['w'] = Read("......./......./#..#..#/#..#..#/#..#..#/#..#..#/.##.##."), ['*'] = Read("...../#...#/.#.#./..#../.#.#./#...#") };
		static readonly Glyph[] quick = Enumerable.Range(0, 0x180).Select(i => all.TryGetValue((char)i, out Glyph q) ? q : odd).ToArray();
		public static Glyph Of(char c, bool bold = false) { if (!bold && c < quick.Length) return quick[c]; Glyph g; return bold && fat.TryGetValue(c, out g) || all.TryGetValue(c, out g) ? g : odd; }
		public static bool Knows(char c) { return all.ContainsKey(c); }
		/// <summary>The dots a line takes.</summary>
		public static int Wide(string s, bool bold = false) { int w = 0; if (s != null) for (int i = 0; i < s.Length; i++) w += Of(s[i], bold).W + 1 + (bold ? 1 : 0); return w; }
		/// <summary>The line cut so that it fits, with two dots at its end.</summary>
		public static string Fit(string s, int w, bool bold = false) { if (s == null || Wide(s, bold) <= w) return s ?? ""; while (s.Length > 0 && Wide(s + "..", bold) > w) s = s.Substring(0, s.Length - 1); return s + ".."; }
		/// <summary>Broken into lines at its spaces.</summary>
		public static List<string> Lines(string s, int w)
		{
			var l = new List<string>();
			foreach (string p in (s ?? "").Split('\n')) { string now = ""; foreach (string x in p.Split(' ')) { string t = now.Length == 0 ? x : now + " " + x; if (now.Length > 0 && Wide(t) > w) { l.Add(now); now = x; } else now = t; } l.Add(now); }
			return l;
		}
	}
}
