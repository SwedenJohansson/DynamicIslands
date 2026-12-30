using System;
using System.Collections.Generic;

namespace DynamicIslands.Editor
{
	/// <summary>The pictures of the locks (PcLocks), all drawn in code: Olga, forty small things of 32 x 32 dots, and what several levels share.</summary>
	public static class PzArt
	{
		public const int Deep = 0x0E2C48, Deep2 = 0x123656, Paper = 0xF6EED6, Ink = 0x2A2018, Ink2 = 0x7A6A52, Wood = 0xB07838, Wood2 = 0x9A6630, Dark = 0x3A2410, Gold = 0xF4C030, Good = 0x1E7A34, Bad = 0xB02020, Wet = 0x3CB4F0, Dry = 0x8E969C;

		#region Olga

		/// <summary>Olga, an octopus with reading glasses and a captain's cap. In a box of 40 x 40 times s. Mood: 0 calm, 1 thinking, 2 laughing, 3 cross, 4 one eye shut.</summary>
		public static void Olga(PcScreen g, int x, int y, int s, int mood, int wave = 0)
		{
			const int body = 0xA85CB4, dark = 0x5A2468, light = 0xC884D0; Func<int, int> X = a => x + a * s, Y = a => y + a * s;
			for (int k = 0; k < 2; k++)
			{
				int c = k == 0 ? dark : body, w = (k == 0 ? 6 : 4) * s, d = wave % 2 == 0 ? 0 : 1;
				int[][] arms = { new[] { 12, 26, 6, 30, 3, 35 - d, 7, 38 }, new[] { 15, 28, 12, 33, 13, 38 }, new[] { 18, 29, 18, 34, 20, 38 }, new[] { 22, 29, 23, 34, 25, 38 }, new[] { 25, 28, 29, 33, 31, 38 }, new[] { 28, 26, 34, 30, 37, 34 + d, 33, 38 } };
				foreach (int[] a in arms) for (int i = 0; i + 3 < a.Length; i += 2) g.Line(X(a[i]), Y(a[i + 1]), X(a[i + 2]), Y(a[i + 3]), c, w);
			}
			g.Oval(X(6), Y(4), 28 * s, 26 * s, body, dark); if (s > 1) g.Oval(X(6) + 1, Y(4) + 1, 28 * s - 2, 26 * s - 2, body, dark); g.Oval(X(10), Y(9), 5 * s, 4 * s, light); g.Oval(X(29), Y(15), 3 * s, 3 * s, light);
			// the cap
			g.Poly(0x1C2C5C, 0x0A1430, X(9), Y(8), X(11), Y(2), X(20), Y(0), X(29), Y(2), X(31), Y(8)); g.Fill(X(8), Y(7), 24 * s, 2 * s, 0x0A1430); g.Fill(X(18), Y(3), 4 * s, 3 * s, 0xF8D038);
			// eyes behind round glasses
			for (int e = 0; e < 2; e++)
			{
				int ex = X(11 + e * 10), ey = Y(13); g.Oval(ex, ey, 8 * s, 8 * s, 0xFFFFFF, 0x181008); int px = mood == 1 ? 4 : 3, py = mood == 1 ? 1 : mood == 3 ? 4 : 3;
				if (mood == 2 || mood == 4 && e == 1) { g.Fill(ex + s, ey + s, 6 * s, 6 * s, body); g.Line(ex + 2 * s, ey + 4 * s, ex + 4 * s, ey + 3 * s, 0x181008, s); g.Line(ex + 4 * s, ey + 3 * s, ex + 6 * s, ey + 4 * s, 0x181008, s); } else g.Fill(ex + px * s, ey + py * s, 2 * s, 3 * s, 0x181008);
				if (mood == 3) g.Line(ex + (e == 0 ? 1 : 7) * s, ey - s, ex + (e == 0 ? 7 : 1) * s, ey + s, dark, s);
			}
			g.Fill(X(19), Y(16), 2 * s, s, 0x181008);
			if (mood == 2) { g.Oval(X(16), Y(22), 8 * s, 6 * s, 0x5A1030, dark); } else if (mood == 3) { g.Line(X(17), Y(26), X(20), Y(24), dark, s); g.Line(X(20), Y(24), X(23), Y(26), dark, s); } else { g.Line(X(17), Y(24), X(20), Y(26), dark, s); g.Line(X(20), Y(26), X(23), Y(24), dark, s); }
		}

		/// <summary>Words in a speech bubble with its tip at the left.</summary>
		public static void Bubble(PcScreen g, int x, int y, int w, int h) { g.Poly(0xFFFFFF, 0, x + 1, y + h / 2 - 8, x - 14, y + h / 2 + 6, x + 1, y + h / 2 + 6); g.Fill(x, y + 3, w, h - 6, 0xFFFFFF); g.Fill(x + 3, y, w - 6, h, 0xFFFFFF); g.Fill(x + 3, y, w - 6, 1, 0); g.Fill(x + 3, y + h - 1, w - 6, 1, 0); g.Fill(x + w - 1, y + 3, 1, h - 6, 0); g.Fill(x, y + 3, 1, h / 2 - 11, 0); g.Fill(x, y + h / 2 + 7, 1, h - 10 - h / 2, 0); g.Line(x, y + 3, x + 3, y, 0); g.Line(x + w - 4, y, x + w - 1, y + 3, 0); g.Line(x, y + h - 4, x + 3, y + h - 1, 0); g.Line(x + w - 4, y + h - 1, x + w - 1, y + h - 4, 0); }

		/// <summary>Lines of text; returns the height they take.</summary>
		public static int Write(PcScreen g, int x, int y, int w, string s, int rgb = 0, int high = 12) { int n = 0; foreach (string l in PcFont.Lines(s, w)) { g.Text(x, y + n, l, rgb); n += high; } return n; }

		public static void Lock(PcScreen g, int x, int y, int s, bool open, int body = Gold)
		{
			int o = open ? -5 * s : 0; g.Oval(x + 6 * s + o, y + 1 * s - (open ? s : 0), 14 * s, 16 * s, 0x8A9098, 0x20242A); g.Oval(x + 9 * s + o, y + 4 * s - (open ? s : 0), 8 * s, 10 * s, 0x20242A); g.Oval(x + 9 * s + 1 + o, y + 4 * s + 1 - (open ? s : 0), 8 * s - 2, 10 * s - 2, 0x9FB6C8);
			g.Fill(x + 3 * s, y + 11 * s, 20 * s, 15 * s, 0x5A3A08); g.Fill(x + 4 * s, y + 12 * s, 18 * s, 13 * s, body); g.Fill(x + 4 * s, y + 12 * s, 18 * s, 2 * s, 0xFFF0B0); g.Oval(x + 11 * s, y + 15 * s, 5 * s, 5 * s, 0x2A1A04); g.Fill(x + 12 * s, y + 18 * s, 3 * s, 5 * s, 0x2A1A04);
		}

		/// <summary>The chest with its locks; lid 0 (shut) to 1.</summary>
		public static void Chest(PcScreen g, int x, int y, int w, float lid, int locks)
		{
			int h = w * 45 / 100, up = w * 24 / 100, t = (int)(up * (1f - lid * .75f)), iron = 0x4A4E58;
			if (lid > .02f)
			{
				int back = (int)(up * 1.7f * lid); g.Poly(0x5A3818, 0x201008, x + 6, y + up, x + 14, y + up - back, x + w - 14, y + up - back, x + w - 6, y + up); g.Fill(x + 8, y + up - 5, w - 16, 7, 0x2A1808); g.Oval(x + w / 8, y + up - (int)(20 * lid), w * 3 / 4, (int)(34 * lid) + 6, 0xFFE88A); g.Oval(x + w / 5, y + up - (int)(14 * lid), w * 3 / 5, (int)(26 * lid) + 4, 0xFFFFFF);
			}
			else { g.Poly(0xA0652C, 0x201008, x, y + up, x + 4, y + up - t * 2 / 3, x + w / 8, y + up - t, x + w * 7 / 8, y + up - t, x + w - 4, y + up - t * 2 / 3, x + w, y + up); for (int i = 1; i < 4; i++) g.Fill(x + 6, y + up - t + i * t / 4, w - 12, 1, 0x6A4018); }
			g.Fill(x, y + up, w, h, 0x201008); for (int i = 0; i < 4; i++) { int a = y + up + 1 + i * (h - 2) / 4; g.Fill(x + 1, a, w - 2, (h - 2) / 4 - 1, i % 2 == 0 ? 0xA0652C : 0x94591F); }
			foreach (int a in new[] { x + w / 9, x + w - w / 9 - w / 16 }) { g.Fill(a, y + up, w / 16, h, iron); g.Fill(a + 1, y + up, 1, h, 0x7A808C); for (int i = 0; i < 4; i++) g.Fill(a + w / 32 - 1, y + up + 6 + i * (h - 12) / 3, 3, 3, 0xC8CCD4); } g.Frame(x, y + up, w, h, 0x201008);
			for (int i = 0; i < locks; i++) { int c = i % 10, r = i / 10, lx = x + w / 5 + c * (w * 3 / 5) / 10, ly = y + up + 3 + r * (h - 6) / 5; g.Oval(lx + 1, ly, 7, 7, 0x8A9098, 0x20242A); g.Fill(lx, ly + 4, 9, 7, 0x5A3A08); g.Fill(lx + 1, ly + 5, 7, 5, Gold); g.Fill(lx + 4, ly + 6, 1, 3, 0x2A1A04); }
		}

		#endregion

		#region Small things

		static readonly Dictionary<string, PcScreen> made = new Dictionary<string, PcScreen>(), halves = new Dictionary<string, PcScreen>();
		public static PcScreen Pic(string name, bool little = false)
		{
			PcScreen s; if (!made.TryGetValue(name, out s)) { s = new PcScreen(32, 32); Paint(s, name); made[name] = s; } if (!little) return s;
			PcScreen h; if (!halves.TryGetValue(name, out h)) halves[name] = h = s.Half(); return h;
		}

		static void Paint(PcScreen s, string name)
		{
			const int o = 0x181410; // (the outline)
			switch (name)
			{
				case "fish": s.Poly(0xF08A24, o, 21, 16, 30, 8, 30, 24); s.Oval(2, 8, 22, 16, 0xF08A24, o); s.Fill(14, 10, 3, 12, 0xFFFFFF); s.Oval(6, 12, 5, 5, 0xFFFFFF, o); s.Fill(8, 14, 2, 2, o); break;
				case "anchor": foreach (int k in new[] { 5, 3 }) { int c = k == 5 ? o : 0x6E8296; s.Line(16, 8, 16, 27, c, k); s.Line(9, 12, 23, 12, c, k); s.Line(16, 27, 7, 24, c, k); s.Line(7, 24, 4, 18, c, k); s.Line(16, 27, 25, 24, c, k); s.Line(25, 24, 28, 18, c, k); } s.Oval(12, 1, 9, 9, 0x6E8296, o); s.Oval(14, 3, 5, 5, 0xFFFFFF, o); break;
				case "boat": s.Fill(15, 3, 2, 18, 0x5A3A20); s.Poly(0xFFFFFF, o, 18, 4, 28, 19, 18, 19); s.Poly(0xE8542C, o, 14, 6, 14, 19, 5, 19); s.Poly(0xA0652C, o, 2, 21, 30, 21, 25, 29, 7, 29); break;
				case "key": s.Oval(2, 9, 14, 14, 0xF4C030, o); s.Oval(6, 13, 6, 6, 0xFFFFFF, o); s.Fill(15, 14, 15, 5, o); s.Fill(15, 15, 14, 3, 0xF4C030); s.Fill(22, 18, 3, 5, o); s.Fill(26, 18, 3, 6, o); s.Fill(23, 18, 1, 4, 0xF4C030); s.Fill(27, 18, 1, 5, 0xF4C030); break;
				case "star": s.Poly(0xF8D838, o, 16, 1, 20, 11, 31, 12, 23, 19, 26, 30, 16, 24, 6, 30, 9, 19, 1, 12, 12, 11); break;
				case "moon": s.Oval(4, 2, 26, 27, 0xF8E8A0, o); s.Oval(12, -1, 24, 24, o); { for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float dx = x + .5f - 24.5f, dy = y + .5f - 10.5f; if (dx * dx + dy * dy < 121f) s.Px[y * 32 + x] = 0; } } break;
				case "sun": for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; s.Line(16 + (int)(Math.Cos(a) * 10), 16 + (int)(Math.Sin(a) * 10), 16 + (int)(Math.Cos(a) * 14), 16 + (int)(Math.Sin(a) * 14), 0xE88A10, 3); } s.Oval(8, 8, 16, 16, 0xF8D030, 0xA05008); break;
				case "shell": s.Poly(0xF4B0B8, o, 16, 28, 3, 14, 6, 6, 12, 3, 20, 3, 26, 6, 29, 14); foreach (int x in new[] { 7, 12, 20, 25 }) s.Line(16, 27, x, 7, 0xA85060); s.Fill(12, 27, 9, 3, o); s.Fill(13, 27, 7, 2, 0xF4B0B8); break;
				case "crab": foreach (int k in new[] { 1, -1 }) { for (int i = 0; i < 3; i++) s.Line(16 + k * 8, 18 + i * 3, 16 + k * (14 - i), 22 + i * 3, 0x8A1810, 2); s.Line(16 + k * 8, 15, 16 + k * 12, 9, 0x8A1810, 3); s.Oval(k > 0 ? 24 : 1, 2, 8, 9, 0xE84028, o); s.Fill(k > 0 ? 27 : 4, 2, 2, 5, o); } s.Oval(6, 12, 20, 14, 0xE84028, o); s.Fill(11, 9, 2, 5, o); s.Fill(19, 9, 2, 5, o); s.Oval(10, 6, 5, 5, 0xFFFFFF, o); s.Oval(18, 6, 5, 5, 0xFFFFFF, o); s.Fill(12, 8, 2, 2, o); s.Fill(19, 8, 2, 2, o); s.Fill(12, 20, 8, 1, o); break;
				case "gull": s.Line(12, 24, 12, 30, 0xE08818, 2); s.Line(17, 24, 17, 30, 0xE08818, 2); s.Oval(4, 13, 23, 13, 0xFFFFFF, o); s.Oval(18, 4, 11, 12, 0xFFFFFF, o); s.Fill(19, 12, 7, 5, 0xFFFFFF); s.Poly(0xF0A020, o, 28, 8, 32, 11, 28, 12); s.Fill(24, 8, 2, 2, o); s.Poly(0x8A98A4, o, 2, 14, 18, 15, 14, 22, 6, 21); break;
				case "barrel": s.Poly(0xA0652C, o, 8, 3, 24, 3, 28, 12, 28, 20, 24, 29, 8, 29, 4, 20, 4, 12); s.Fill(6, 8, 20, 2, 0x4A4E58); s.Fill(6, 22, 20, 2, 0x4A4E58); foreach (int x in new[] { 11, 16, 21 }) s.Fill(x, 4, 1, 25, 0x6A4018); break;
				case "bottle": s.Fill(13, 2, 6, 5, 0x8A5A30); s.Frame(13, 2, 6, 5, o); s.Poly(0x58B878, o, 13, 7, 19, 7, 19, 12, 23, 16, 23, 30, 9, 30, 9, 16, 13, 12); s.Fill(11, 17, 2, 11, 0xB8E8C8); break;
				case "bell": s.Oval(13, 1, 6, 6, 0xF4C030, o); s.Poly(0xF4C030, o, 12, 5, 20, 5, 24, 12, 25, 21, 29, 26, 3, 26, 7, 21, 8, 12); s.Oval(13, 25, 7, 6, 0x8A5A10, o); s.Fill(11, 9, 2, 11, 0xFFF0B0); break;
				case "lamp": s.Fill(14, 1, 4, 4, 0x4A4E58); s.Poly(0x4A4E58, o, 9, 5, 23, 5, 26, 10, 6, 10); s.Fill(8, 10, 16, 14, 0xFFE070); s.Frame(8, 10, 16, 14, o); s.Fill(15, 10, 2, 14, o); s.Fill(6, 24, 20, 5, 0x4A4E58); s.Frame(6, 24, 20, 5, o); break;
				case "hook": foreach (int k in new[] { 6, 4 }) { int c = k == 6 ? o : 0x9AA4AE; s.Line(18, 8, 18, 22, c, k); s.Line(18, 22, 14, 27, c, k); s.Line(14, 27, 8, 25, c, k); s.Line(8, 25, 6, 19, c, k); } s.Oval(13, 1, 10, 10, 0x9AA4AE, o); s.Oval(16, 4, 4, 4, 0xFFFFFF, o); break;
				case "pearl": s.Oval(3, 3, 26, 26, 0xE8E4F0, 0x4A4458); s.Oval(8, 8, 8, 7, 0xFFFFFF); break;
				case "rope": for (int i = 0; i < 3; i++) { s.Oval(3 + i * 2, 5 + i * 7, 26 - i * 4 + i * 2, 11, 0xD8B070, o); s.Oval(9 + i * 2, 8 + i * 7, 14 - i * 2, 4, o); } s.Line(27, 24, 30, 30, 0xD8B070, 3); break;
				case "drum": s.Fill(5, 9, 22, 17, 0xC03028); s.Frame(5, 9, 22, 17, o); s.Oval(5, 4, 22, 10, 0xFFF4DC, o); for (int i = 0; i < 4; i++) { s.Line(6 + i * 5, 14, 9 + i * 5, 24, 0xFFFFFF); s.Line(9 + i * 5, 24, 11 + i * 5, 14, 0xFFFFFF); } break;
				case "parrot": s.Poly(0x2C6CC0, o, 12, 22, 18, 22, 14, 31, 9, 31); s.Oval(8, 8, 15, 18, 0x2EA84C, o); s.Oval(10, 1, 14, 13, 0xE03028, o); s.Poly(0xF0C040, o, 23, 5, 29, 9, 24, 12); s.Oval(17, 5, 4, 4, 0xFFFFFF, o); s.Poly(0x2C6CC0, o, 9, 12, 16, 13, 13, 23, 8, 20); break;
				case "cat": s.Poly(0x4A4A52, o, 6, 12, 7, 1, 14, 7, 18, 7, 25, 1, 26, 12); s.Oval(5, 5, 22, 20, 0x4A4A52, o); s.Oval(9, 12, 6, 6, 0xC8E850, o); s.Oval(17, 12, 6, 6, 0xC8E850, o); s.Fill(11, 13, 2, 4, o); s.Fill(19, 13, 2, 4, o); s.Fill(15, 18, 2, 2, 0xF08098); foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 2; i++) s.Line(16 + k * 4, 19 + i * 2, 16 + k * 13, 18 + i * 4, 0xE8E8E8); break;
				case "dog": s.Oval(6, 5, 20, 20, 0xD8A868, o); s.Oval(2, 6, 8, 15, 0x7A4A20, o); s.Oval(22, 6, 8, 15, 0x7A4A20, o); s.Oval(10, 14, 12, 12, 0xF4E0C0, o); s.Oval(13, 14, 6, 5, o); s.Fill(11, 10, 3, 3, o); s.Fill(18, 10, 3, 3, o); s.Fill(14, 23, 4, 5, 0xF07080); break;
				case "goat": s.Line(10, 8, 4, 2, 0x8A7A60, 3); s.Line(22, 8, 28, 2, 0x8A7A60, 3); s.Oval(8, 6, 16, 20, 0xF0ECE4, o); s.Oval(2, 9, 8, 5, 0xF0ECE4, o); s.Oval(22, 9, 8, 5, 0xF0ECE4, o); s.Fill(11, 12, 3, 2, o); s.Fill(18, 12, 3, 2, o); s.Fill(14, 20, 4, 2, o); s.Poly(0xB8B0A0, o, 13, 25, 19, 25, 16, 31); break;
				case "tea": s.Oval(20, 11, 10, 10, 0xFFFFFF, o); s.Oval(22, 13, 6, 6, 0x181410); s.Poly(0xFFFFFF, o, 3, 9, 25, 9, 22, 25, 6, 25); s.Oval(3, 6, 23, 7, 0x9A5A20, o); s.Fill(2, 26, 24, 3, 0xB8C8D8); break;
				case "milk": s.Poly(0xFFFFFF, o, 9, 11, 16, 4, 23, 11, 23, 30, 9, 30); s.Fill(9, 11, 15, 1, o); s.Fill(10, 17, 13, 7, 0x3A6CF0); s.Fill(14, 1, 4, 4, 0xE84028); break;
				case "juice": s.Poly(0xF8A020, o, 7, 9, 25, 9, 22, 30, 10, 30); s.Line(17, 12, 23, 1, 0xE84028, 2); s.Oval(3, 4, 11, 11, 0xF8D838, o); s.Line(8, 5, 8, 13, 0xFFF8D0); break;
				case "cocoa": s.Oval(19, 13, 11, 10, 0x2C6CC0, o); s.Oval(21, 15, 6, 6, 0x181410); s.Fill(5, 11, 18, 18, 0x2C6CC0); s.Frame(5, 11, 18, 18, o); s.Oval(5, 7, 18, 8, 0x5A3018, o); s.Oval(9, 8, 6, 4, 0xFFFFFF); break;
				case "ship": s.Poly(0x4A5058, o, 1, 19, 31, 19, 27, 28, 5, 28); s.Fill(8, 13, 15, 6, 0xF4F0E4); s.Frame(8, 13, 15, 7, o); s.Fill(13, 4, 5, 9, 0xE84028); s.Frame(13, 4, 5, 10, o); foreach (int x in new[] { 10, 14, 18 }) s.Fill(x, 15, 2, 2, 0x3A6CF0); break;
				case "house": s.Poly(0xC03028, o, 2, 15, 16, 3, 30, 15); s.Fill(6, 15, 20, 14, 0xF4E8C8); s.Frame(6, 15, 20, 14, o); s.Fill(13, 20, 6, 9, 0x7A4A20); s.Fill(21, 18, 4, 4, 0x3A6CF0); break;
				case "palm": foreach (int k in new[] { 4, 2 }) s.Line(14, 30, 17, 11, k == 4 ? o : 0x9A6630, k); s.Poly(0x2EA84C, o, 17, 11, 6, 5, 1, 13, 9, 9); s.Poly(0x2EA84C, o, 17, 11, 26, 4, 31, 12, 24, 9); s.Poly(0x3CC060, o, 17, 11, 14, 1, 21, 1); s.Poly(0x2EA84C, o, 17, 11, 9, 18, 8, 12); s.Poly(0x2EA84C, o, 17, 11, 25, 19, 26, 12); break;
				case "wreck": s.Poly(0x7A5230, o, 2, 16, 12, 20, 30, 12, 26, 27, 8, 28); s.Line(14, 18, 10, 3, o, 3); s.Line(6, 9, 16, 6, o, 2); s.Fill(17, 21, 4, 4, o); s.Fill(9, 23, 3, 3, o); break;
				case "rock": s.Poly(0x8A9098, o, 3, 27, 6, 14, 13, 7, 21, 9, 28, 18, 30, 27); s.Line(13, 8, 15, 18, 0x4A5058); s.Line(15, 18, 22, 22, 0x4A5058); break;
				case "buoy": s.Poly(0xE84028, o, 12, 6, 20, 6, 24, 21, 8, 21); s.Fill(10, 12, 12, 4, 0xFFFFFF); s.Oval(4, 19, 24, 9, 0xE84028, o); s.Fill(15, 1, 2, 5, o); s.Oval(13, 0, 6, 5, 0xFFE070, o); break;
				case "chest": s.Oval(3, 5, 26, 16, 0xA0652C, o); s.Fill(3, 13, 26, 15, 0xA0652C); s.Frame(3, 13, 26, 15, o); s.Fill(7, 6, 3, 21, 0x4A4E58); s.Fill(22, 6, 3, 21, 0x4A4E58); s.Fill(13, 11, 7, 8, 0xF4C030); s.Frame(13, 11, 7, 8, o); s.Fill(16, 13, 1, 4, o); break;
				case "keg": s.Poly(0x5A6068, o, 7, 8, 25, 8, 28, 14, 28, 22, 24, 29, 8, 29, 4, 22, 4, 14); s.Poly(0xFFFFFF, -1, 16, 12, 18, 16, 23, 14, 20, 19, 22, 24, 16, 21, 10, 24, 12, 19, 9, 14, 14, 16); s.Line(16, 8, 20, 2, 0xD8B070, 2); s.Fill(20, 0, 3, 3, 0xF08020); break;
				case "crystal": s.Poly(0xB8E0F4, o, 16, 1, 26, 11, 16, 31, 6, 11); s.Line(6, 11, 26, 11, 0x4A88A8); s.Line(16, 1, 12, 11, 0x4A88A8); s.Line(12, 11, 16, 30, 0x4A88A8); s.Line(20, 11, 16, 30, 0x4A88A8); break;
				case "crystal1": s.Poly(0xFFF080, 0x806000, 16, 1, 26, 11, 16, 31, 6, 11); s.Poly(0xFFFFFF, -1, 16, 6, 21, 11, 16, 22, 11, 11); for (int i = 0; i < 4; i++) { s.Line(i < 2 ? 3 : 28, i % 2 == 0 ? 3 : 22, i < 2 ? 0 : 31, i % 2 == 0 ? 0 : 25, 0xF08020, 2); } break;
				case "horse": s.Poly(0xF0B040, o, 20, 3, 27, 9, 26, 12, 19, 11, 20, 16, 23, 20, 20, 26, 14, 29, 9, 27, 9, 23, 13, 25, 16, 23, 13, 18, 11, 12, 13, 5); s.Fill(18, 7, 2, 2, o); s.Line(12, 5, 8, 9, o); s.Line(11, 11, 7, 14, o); s.Line(12, 16, 9, 20, o); break;
				default: s.Fill(4, 4, 24, 24, 0xFF00FF); break;
			}
		}

		#endregion

		#region Shared by levels

		public static void Sheet(PcScreen g) { g.Fill(0, 0, PzLevel.W, PzLevel.H, Paper); for (int i = 0; i < 40; i++) g.Fill(i * 131 % 508, i * 83 % 304, 3, 1, 0xEADFC0); g.Frame(4, 4, PzLevel.W - 8, PzLevel.H - 8, 0xD8C8A0); }
		public static void Sea(PcScreen g) { g.Fill(0, 0, PzLevel.W, PzLevel.H, Deep); for (int i = 0; i < 46; i++) { int x = i * 97 % 504, y = i * 61 % 302; g.Line(x, y, x + 4, y - 2, Deep2 + 0x0A1420); g.Line(x + 4, y - 2, x + 8, y, Deep2 + 0x0A1420); } }

		/// <summary>The lighthouse: its lamp room is 18 x 11 dots at x + 23, y + 9, and is painted by whoever knows if it is lit.</summary>
		public static void Tower(PcScreen g, int x, int y)
		{
			Func<int, int> l = v => 21 - 7 * (v - 24) / 124, r = v => 42 + 7 * (v - 24) / 124; g.Poly(0xFFFFFF, Ink, x + l(24), y + 24, x + r(24), y + 24, x + r(148), y + 148, x + l(148), y + 148);
			foreach (int top in new[] { 38, 76, 114 }) for (int v = top; v < top + 18; v++) g.Fill(x + l(v) + 1, y + v, r(v) - l(v) - 1, 1, 0xE03028); g.Fill(x + 29, y + 62, 6, 9, 0x20283A); g.Fill(x + 29, y + 100, 6, 9, 0x20283A);
			g.Fill(x + 16, y + 20, 32, 5, 0x20242A); g.Fill(x + 17, y + 21, 30, 2, 0x9AA2AA); g.Fill(x + 22, y + 8, 20, 13, 0x9AA2AA); g.Poly(0xE03028, Ink, x + 18, y + 8, x + 32, y - 4, x + 46, y + 8);
		}
		/// <summary>An arrow in a box of n: 0 up, 1 right, 2 down, 3 left.</summary>
		public static void Arrow(PcScreen g, int x, int y, int n, int way, int rgb, int edge = -1)
		{
			int[] p = { 50, 5, 90, 48, 65, 48, 65, 95, 35, 95, 35, 48, 10, 48 }; var q = new int[p.Length]; for (int i = 0; i < p.Length; i += 2) { int a = p[i], b = p[i + 1]; for (int k = 0; k < way; k++) { int t = a; a = 100 - b; b = t; } q[i] = x + a * n / 100; q[i + 1] = y + b * n / 100; }
			g.Poly(rgb, edge, q);
		}

		public static void Button(PcScreen g, int x, int y, int w, int h, string text, bool on = false) { PcOs.Button(g, x, y, w, h, text, on); }

		/// <summary>One flag for a letter: twenty-six patterns told apart by their shapes.</summary>
		public static void Flag(PcScreen g, int x, int y, int k)
		{
			const int n = 18; int a = new[] { 0x16288C, 0xB01820, 0x101010 }[k % 3], b = 0xFFFFFF; g.Fill(x, y, n, n, b); Func<int, int> R = v => v * n / 18;
			switch (k)
			{
				case 0: g.Fill(x, y, n / 2, n, a); break; case 1: g.Fill(x, y, n, n / 2, a); break; case 2: g.Fill(x + 6, y, 6, n, a); break; case 3: g.Fill(x, y + 6, n, 6, a); break;
				case 4: g.Fill(x + 7, y, 4, n, a); g.Fill(x, y + 7, n, 4, a); break; case 5: g.Line(x, y, x + 17, y + 17, a, 4); g.Line(x + 17, y, x, y + 17, a, 4); break; case 6: g.Oval(x + 4, y + 4, 10, 10, a); break; case 7: g.Fill(x + 5, y + 5, 8, 8, a); break;
				case 8: g.Poly(a, -1, x, y, x + n, y, x, y + n); break; case 9: g.Poly(a, -1, x + 9, y + 1, x + 17, y + 9, x + 9, y + 17, x + 1, y + 9); break; case 10: g.Fill(x, y, 9, 9, a); g.Fill(x + 9, y + 9, 9, 9, a); break; case 11: for (int i = 0; i < 3; i++) g.Fill(x + i * 6 + 1, y, 3, n, a); break;
				case 12: for (int i = 0; i < 3; i++) g.Fill(x, y + i * 6 + 1, n, 3, a); break; case 13: g.Poly(a, -1, x, y, x + n, y + 9, x, y + n); break; case 14: g.Fill(x, y, n, n, a); g.Oval(x + 4, y + 4, 10, 10, b); break; case 15: g.Fill(x, y, n, n, a); g.Fill(x + 5, y + 5, 8, 8, b); break;
				case 16: g.Fill(x, y, n, n, a); g.Fill(x + 7, y, 4, n, b); g.Fill(x, y + 7, n, 4, b); break; case 17: g.Fill(x, y, n, n, a); g.Line(x, y, x + 17, y + 17, b, 4); g.Line(x + 17, y, x, y + 17, b, 4); break; case 18: g.Line(x, y + 17, x + 17, y, a, 5); break; case 19: g.Poly(a, -1, x, y + n, x + 9, y, x + n, y + n); break;
				case 20: g.Fill(x, y, 9, 9, a); break; case 21: g.Fill(x + 9, y + 9, 9, 9, a); break; case 22: for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) if ((i + j) % 2 == 0) g.Fill(x + i * 6, y + j * 6, 6, 6, a); break; case 23: foreach (int i in new[] { 2, 11 }) foreach (int j in new[] { 2, 11 }) g.Oval(x + i, y + j, 5, 5, a); break;
				case 24: g.Fill(x, y, n, 5, a); g.Fill(x, y + 13, n, 5, a); g.Oval(x + 6, y + 6, 6, 6, a); break; default: g.Fill(x, y, 5, n, a); g.Fill(x + 13, y, 5, n, a); g.Fill(x + 5, y + 7, 8, 4, a); break;
			}
			g.Frame(x, y, n, n, 0x181410);
		}

		#endregion
	}
}
