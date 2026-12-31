using System;
using System.Collections.Generic;

namespace DynamicIslands.Editor
{
	/// <summary>Where the glass and the line about Esc stand in a window of any shape (dots of the window, from its lower left corner).</summary>
	public sealed class PcLayout
	{
		public const int EdgeX = 26, EdgeTop = 18, EdgeBottom = 32; public enum Where { Beside, Below, OnCase }
		public int Times, Font = 15; public float Scale, X, Y, W, H, HintX, HintY, HintW, HintH; public Where Hint; public bool Short;
		public static PcLayout For(int wide, int high)
		{
			var l = new PcLayout(); float k = Math.Min(wide / (float)PcOs.W, high / (PcOs.H + 28f)); l.Times = (int)Math.Floor(k + .001f); float s = l.Scale = l.Times >= 2 ? l.Times : Math.Max(.5f, k);
			l.W = (float)Math.Round(PcOs.W * s); l.H = (float)Math.Round(PcOs.H * s); l.X = (float)Math.Round((wide - l.W) / 2f); float low = Math.Max(0f, high - l.H); l.Y = (float)Math.Round(Math.Min(low / 2f + 7f * s, Math.Max(low - EdgeTop * s, low / 2f)));
			float right = wide - (l.X + l.W + EdgeX * s), under = l.Y - EdgeBottom * s, big = Math.Max(1f, Math.Min(1.9f, Math.Min(wide / 1920f, high / 1080f))); l.Font = (int)(15f * big); // (larger on a 4K screen)
			if (right >= 92f) { l.Hint = Where.Beside; l.HintW = Math.Min(right - 20f, 260f * big); l.HintH = 90f * big; l.HintX = wide - 10f - l.HintW; l.HintY = 10f; return l; }
			if (under >= 22f * big + 8f) { l.Hint = Where.Below; l.HintW = Math.Min(300f * big, wide - 28f); l.HintH = 22f * big; l.HintX = wide - 14f - l.HintW; l.HintY = under - 6f - l.HintH; return l; }
			// (on the case's lower edge between the slits and the green light; the glass goes up a little so that there is more of it)
			l.Hint = Where.OnCase; l.Y = (float)Math.Round(Math.Max(l.Y, Math.Min(low - 6f * s, 30f * s))); l.HintX = l.X + 360f * s; l.HintW = 222f * s; l.HintY = Math.Max(0f, l.Y - 29f * s); l.HintH = l.Y - 6f * s - l.HintY; l.Font = Math.Max(8, Math.Min(15, (int)(l.HintH * .66f))); l.Short = l.HintW < l.Font * 16f; return l;
		}
	}

	/// <summary>The old computer's own small pictures (OldComputer), drawn in code: the logo of "Drift 95" (a raft on two waves), its icons and its playing cards. No picture of anybody else's.</summary>
	public static class PcArt
	{
		static readonly Dictionary<string, PcScreen> big = new Dictionary<string, PcScreen>(), small = new Dictionary<string, PcScreen>();

		/// <summary>An icon of 32 x 32, or half as big.</summary>
		public static PcScreen Icon(string name, bool little = false)
		{
			PcScreen s; if (!big.TryGetValue(name, out s)) { s = new PcScreen(32, 32); Paint(s, name); big[name] = s; }
			if (!little) return s;
			PcScreen t; if (!small.TryGetValue(name, out t)) { small[name] = t = Little(name) ?? s.Half(); }
			return t;
		}

		static readonly Dictionary<string, PcScreen> hands = new Dictionary<string, PcScreen>();
		/// <summary>The mouse on the glass: "arrow", "busy" (an hourglass), "text" (a bar), "cross".</summary>
		public static PcScreen Hand(string name)
		{
			PcScreen s; if (hands.TryGetValue(name, out s)) return s; s = new PcScreen(13, 20);
			switch (name)
			{
				case "busy": s.Fill(1, 1, 11, 18, 0); s.Fill(0, 0, 13, 3, 0); s.Fill(0, 17, 13, 3, 0); s.Fill(1, 1, 11, 1, 0xFFFFFF); s.Fill(1, 18, 11, 1, 0xFFFFFF); for (int y = 3; y < 17; y++) { int w = Math.Min(4, Math.Abs(y * 2 - 19) / 4 + 0); for (int x = 0; x < 13; x++) { int d = Math.Abs(x - 6); if (d > w + 1) s.Px[y * 13 + x] = 0; else if (d <= w) s.Set(x, y, y < 10 ? (y > 5 ? 0xE8B848 : 0xFFFFFF) : (y > 13 || d == 0 ? 0xE8B848 : 0xFFFFFF)); } } break;
				case "text": s.Fill(3, 1, 7, 3, 0xFFFFFF); s.Fill(3, 16, 7, 3, 0xFFFFFF); s.Fill(5, 2, 3, 16, 0xFFFFFF); s.Fill(4, 2, 2, 1, 0); s.Fill(7, 2, 2, 1, 0); s.Fill(6, 3, 1, 14, 0); s.Fill(4, 17, 2, 1, 0); s.Fill(7, 17, 2, 1, 0); break;
				case "cross": s.Fill(5, 1, 3, 13, 0xFFFFFF); s.Fill(0, 6, 13, 3, 0xFFFFFF); s.Fill(6, 2, 1, 11, 0); s.Fill(1, 7, 11, 1, 0); s.Px[7 * 13 + 6] = 0; break;
				default: s.Poly(0xFFFFFF, 0, 0, 0, 0, 16, 4, 13, 7, 19, 9, 18, 6, 12, 11, 12); break;
			}
			return hands[name] = s;
		}
		/// <summary>The beige case round the glass.</summary>
		public static void Case(PcScreen g, int EdgeX, int EdgeTop)
		{
			const int face = 0xD8CFB4, light = 0xF2EBD6, dark = 0x9C9276, line = 0x3A3428; int w = g.W, h = g.H; g.Fill(0, 0, w, h, face); g.Fill(0, 0, w, 2, light); g.Fill(0, 0, 2, h, light); g.Fill(0, h - 2, w, 2, dark); g.Fill(w - 2, 0, 2, h, dark);
			int x = EdgeX, y = EdgeTop; for (int i = 10; i > 0; i--) { int t = i * 16 / 10; int c = (0xD8 - t * 4) << 16 | (0xCF - t * 4) << 8 | (0xB4 - t * 4); g.Fill(x - i, y - i, PcOs.W + 2 * i, PcOs.H + 2 * i, c); } g.Fill(x - 3, y - 3, PcOs.W + 6, PcOs.H + 6, line);
			int by = y + PcOs.H + 14; g.Text(x + 6, by + 3, "DRIFT", 0x6A6048, true); g.Draw(Icon("logo", true), x + 44, by - 2); g.Oval(w - x - 34, by - 1, 14, 14, 0xC8BEA0, dark); g.Oval(w - x - 31, by + 2, 8, 8, 0xE6DEC6, dark); g.Fill(w - x - 52, by + 4, 9, 4, 0x3CE060); g.Frame(w - x - 53, by + 3, 11, 6, 0x2A4A28); for (int i = 0; i < 9; i++) g.Fill(w / 2 - 40 + i * 9, by + 2, 4, 9, dark);
		}
		static readonly int[] tip = { 0, 0 }, middle = { 6, 9 }, centre = { 6, 7 };
		public static int[] HotOf(string name) { return name == "busy" || name == "text" ? middle : name == "cross" ? centre : tip; }

		/// <summary>What has a drawing of its own when it is small.</summary>
		static PcScreen Little(string name)
		{
			var s = new PcScreen(16, 16);
			switch (name)
			{
				case "text": s.Fill(3, 2, 10, 13, 0xFFFFFF); s.Frame(3, 2, 10, 13, 0); for (int i = 0; i < 4; i++) { s.Fill(4 + i * 2, 1, 1, 2, 0); s.Fill(5, 5 + i * 2, i % 2 == 0 ? 6 : 5, 1, 0x404040); } return s;
				case "picture": s.Fill(1, 2, 14, 12, 0xFFFFFF); s.Frame(1, 2, 14, 12, 0); s.Fill(3, 4, 10, 8, 0x48A8E4); s.Fill(3, 9, 10, 3, 0x1C5CB0); s.Poly(0xFFFFFF, -1, 7, 4, 7, 8, 4, 8); s.Fill(5, 9, 5, 1, 0x9A5A24); return s;
				case "logo": s.Fill(7, 1, 1, 9, 0x5B3522); s.Poly(0xF4EBD2, -1, 8, 1, 14, 8, 8, 8); s.Poly(0xE8542C, -1, 6, 2, 6, 8, 2, 8); s.Fill(1, 10, 14, 2, 0xB07838); s.Fill(0, 13, 16, 1, 0x2C8CD8); for (int i = 0; i < 16; i += 4) { s.Fill(i, 12, 2, 1, 0x2C8CD8); s.Fill(i + 1, 15, 2, 1, 0x1C5CB0); } return s;
				case "flag": s.Fill(3, 1, 2, 14, 0x000000); s.Poly(0xE02020, -1, 5, 1, 14, 5, 5, 9); s.Fill(1, 13, 6, 2, 0x000000); return s;
				case "mine": Mine(s, 16, 0x202024); return s;
				case "locks": PcLocks.Badge(s, true); return s;
				default: return null;
			}
		}

		public static void Mine(PcScreen s, int n, int rgb)
		{
			int c = n / 2, r = n * 5 / 16; for (int k = -1; k <= 1; k++) { if (k == 0 || n > 20) { s.Fill(c - 1 + 0, 1, 2, n - 2, rgb); s.Fill(1, c - 1, n - 2, 2, rgb); } }
			s.Line(n / 6, n / 6, n - 1 - n / 6, n - 1 - n / 6, rgb, n > 20 ? 2 : 1); s.Line(n - 1 - n / 6, n / 6, n / 6, n - 1 - n / 6, rgb, n > 20 ? 2 : 1);
			s.Oval(c - r, c - r, 2 * r, 2 * r, rgb); s.Fill(c - r / 2, c - r / 2, Math.Max(2, r / 3), Math.Max(2, r / 3), 0xFFFFFF);
		}

		static void Page(PcScreen s, int x, int y, int w, int h, int rgb = 0xFFFFFF) { s.Fill(x + 2, y + 2, w, h, 0x6E6E6A); s.Fill(x, y, w, h, rgb); s.Frame(x, y, w, h, 0); }
		static void Folder(PcScreen s, int front, int back) { s.Poly(back, 0, 2, 7, 5, 4, 13, 4, 16, 7, 29, 7, 29, 26, 2, 26); s.Poly(front, 0, 2, 11, 29, 11, 29, 27, 2, 27); s.Fill(3, 12, 26, 1, 0xFFF6C8); s.Fill(3, 12, 1, 15, 0xFFF6C8); }

		static void Paint(PcScreen s, string name)
		{
			if (PcToyArt.Icon(s, name)) return;
			switch (name)
			{
				case "logo":
					s.Fill(14, 2, 2, 19, 0x4A2A18); s.Poly(0xFFF4DC, 0x5A4A3A, 17, 3, 29, 17, 17, 17); s.Poly(0xE8542C, 0x7A2010, 12, 5, 12, 17, 4, 17);
					s.Fill(3, 20, 27, 5, 0x000000); for (int i = 0; i < 5; i++) { s.Fill(4 + i * 5, 21, 4, 3, i % 2 == 0 ? 0xC68A48 : 0xAA6E34); }
					for (int x = 0; x < 32; x++) { int a = (int)Math.Round(Math.Sin(x * .55) * 1.4); s.Fill(x, 26 + a, 1, 2, 0x34A0E8); s.Fill(x, 29 + (int)Math.Round(Math.Sin(x * .55 + 2) * 1.2), 1, 2, 0x1C5CB0); } break;
				case "paint":
					s.Oval(1, 8, 26, 21, 0xE8C48C, 0x4A2A10); s.Oval(15, 20, 7, 6, 0x000000, 0x4A2A10); s.Oval(4, 14, 6, 5, 0xE8282C); s.Oval(10, 10, 6, 5, 0x3A6CF0); s.Oval(17, 11, 6, 5, 0xF8E23A); s.Oval(6, 21, 6, 5, 0x3CC04A);
					s.Line(29, 1, 18, 15, 0x000000, 5); s.Line(29, 1, 20, 12, 0xF0A030, 3); s.Line(20, 12, 18, 15, 0xC8C8C8, 3); s.Fill(15, 15, 3, 3, 0x7A2C94); break;
				case "mines": s.Fill(0, 22, 32, 10, 0x2C6CC0); for (int x = 0; x < 32; x++) s.Fill(x, 21 + (int)Math.Round(Math.Sin(x * .6) * 1.3), 1, 2, 0x7CC4F4); { var m = new PcScreen(26, 26); Mine(m, 26, 0x24262C); s.Draw(m, 3, 1); } s.Fill(0, 25, 32, 7, 0x2C6CC0); for (int x = 0; x < 32; x++) s.Fill(x, 24 + (int)Math.Round(Math.Sin(x * .6 + 2) * 1.3), 1, 2, 0x7CC4F4); break;
				case "snake":
					{ int[] p = { 4, 26, 9, 27, 14, 26, 17, 22, 14, 18, 9, 16, 7, 12, 10, 8, 15, 7, 20, 8, 24, 7 }; for (int k = 0; k < 2; k++) for (int i = 0; i + 3 < p.Length; i += 2) s.Line(p[i], p[i + 1], p[i + 2], p[i + 3], k == 0 ? 0x0E4A1C : 0x46C040, k == 0 ? 7 : 5); s.Oval(20, 2, 11, 10, 0x46C040, 0x0E4A1C); s.Fill(26, 5, 2, 2, 0); s.Fill(30, 8, 2, 1, 0xE02020); for (int i = 0; i + 3 < p.Length; i += 4) s.Fill(p[i] - 1, p[i + 1] - 1, 2, 2, 0xF8E23A); s.Oval(21, 20, 8, 7, 0xE8282C, 0x5A0A10); s.Fill(25, 18, 1, 3, 0x4A2A18); } break;
				case "cards":
					s.Poly(0xFFFFFF, 0, 3, 8, 15, 3, 24, 22, 11, 27); { var c = new PcScreen(17, 22); c.Fill(0, 0, 17, 22, 0xFFFFFF); c.Frame(0, 0, 17, 22, 0); c.Text(2, 2, "A", 0xD02028); Suit(c, 1, 5, 9, 7); s.Draw(c, 13, 8); } Suit(s, 0, 7, 11, 5); break;
				case "notes":
					Page(s, 5, 4, 20, 25); for (int i = 0; i < 6; i++) s.Fill(8, 11 + i * 3, i == 5 ? 8 : 14, 1, 0x3A6CF0); s.Fill(5, 4, 20, 4, 0x3A6CF0); s.Frame(5, 4, 20, 4, 0); for (int i = 0; i < 5; i++) { s.Fill(7 + i * 4, 2, 1, 4, 0); } s.Line(28, 13, 19, 25, 0, 4); s.Line(28, 13, 20, 24, 0xF8E23A, 2); s.Set(18, 26, 0); break;
				case "folder": Folder(s, 0xF4E07C, 0xC8A83C); for (int y = 13; y < 26; y++) for (int x = 4 + y % 2; x < 28; x += 2) s.Set(x, y, 0xD8D0A0); break;
				case "docs": Folder(s, 0xF4E07C, 0xC8A83C); s.Fill(9, 9, 14, 13, 0xFFFFFF); s.Frame(9, 9, 14, 13, 0); for (int i = 0; i < 3; i++) s.Fill(11, 12 + i * 3, 9, 1, 0x3A3A3A); s.Fill(3, 20, 26, 7, 0xF4E07C); s.Fill(3, 20, 26, 1, 0xFFF6C8); break;
				case "text": Page(s, 5, 4, 20, 25); for (int i = 0; i < 5; i++) { s.Fill(8 + i * 3, 2, 1, 5, 0); s.Fill(9 + i * 3, 3, 1, 3, 0xFFFFFF); } s.Fill(8, 9, 6, 6, 0); s.Fill(9, 10, 4, 3, 0xFFFFFF); for (int i = 0; i < 6; i++) s.Fill(i < 2 ? 16 : 8, 10 + i * 3, i < 2 ? 6 : 14 - i % 2 * 3, 1, 0x202020); break;
				case "picture": Page(s, 4, 4, 23, 24); s.Fill(6, 6, 19, 14, 0x48A8E4); s.Oval(18, 7, 5, 5, 0xF8E23A); s.Fill(6, 15, 19, 5, 0x1C5CB0); s.Poly(0xFFFFFF, 0, 12, 7, 12, 14, 7, 14); s.Fill(8, 15, 10, 2, 0x9A5A24); s.Frame(5, 5, 21, 16, 0); s.Fill(8, 23, 13, 1, 0x606060); break;
				case "panel": Folder(s, 0xF4E07C, 0xC8A83C); s.Fill(6, 14, 18, 1, 0); s.Fill(6, 18, 18, 1, 0); s.Fill(6, 22, 18, 1, 0); s.Raised(10, 12, 4, 5); s.Raised(18, 16, 4, 5); s.Raised(7, 20, 4, 5); break;
				case "box": s.Raised(3, 5, 26, 22); s.Fill(5, 7, 22, 4, 0x0A1A84); s.Fill(23, 8, 2, 2, 0xFFFFFF); s.Fill(6, 13, 20, 11, 0xFFFFFF); break;
				case "raft": Folder(s, 0xF4D468, 0xD8A838); s.Draw(Little("logo"), 8, 11); break;
				case "bin":
					s.Poly(0xA8C4CC, 0, 5, 12, 26, 12, 23, 30, 8, 30); for (int i = 0; i < 4; i++) s.Line(9 + i * 4, 15, 10 + i * 4 - i / 2, 27, 0x5C7C88); s.Oval(3, 9, 26, 6, 0xD4E4E8, 0); s.Oval(6, 10, 20, 4, 0x3A5058); s.Poly(0x68788C, 0x1C2430, 11, 12, 15, 5, 20, 2, 19, 7, 22, 12); break;
				case "saver": s.Raised(2, 3, 28, 22, 0xE4DCC4); s.Fill(5, 6, 22, 15, 0x0A1030); for (int i = 0; i < 9; i++) s.Set(6 + i * 7 % 20, 7 + i * 5 % 12, 0xFFFFFF); s.Fill(9, 12, 6, 3, 0xF08A24); s.Fill(7, 11, 2, 5, 0xF08A24); s.Set(13, 13, 0); s.Fill(11, 25, 10, 2, 0xC4BCA4); s.Fill(7, 27, 18, 3, 0xE4DCC4); s.Frame(7, 27, 18, 3, 0); break;
				case "disk": s.Fill(3, 3, 26, 26, 0x000000); s.Fill(4, 4, 24, 24, 0x2C5CB8); s.Fill(9, 4, 14, 9, 0xC8C8C4); s.Fill(17, 5, 4, 7, 0x2C5CB8); s.Fill(7, 16, 18, 12, 0xFFFFFF); for (int i = 0; i < 3; i++) s.Fill(9, 19 + 3 * i, 14, 1, 0x9C9C98); break;
				case "scores": s.Fill(9, 4, 14, 3, 0xF8D038); s.Poly(0xF8D038, 0x6A4A08, 8, 4, 24, 4, 22, 15, 18, 19, 14, 19, 10, 15); s.Fill(15, 19, 3, 5, 0xC89818); s.Fill(10, 24, 13, 4, 0x6A3A18); s.Frame(10, 24, 13, 4, 0); s.Frame(4, 6, 5, 7, 0x6A4A08); s.Frame(23, 6, 5, 7, 0x6A4A08); s.Fill(12, 6, 2, 7, 0xFFF4B8); break;
				case "off": s.Oval(3, 3, 26, 26, 0xC02020, 0x4A0808); s.Oval(9, 9, 14, 14, 0xFFFFFF); s.Oval(11, 11, 10, 10, 0xC02020); s.Fill(13, 6, 6, 9, 0xC02020); s.Fill(15, 6, 2, 9, 0xFFFFFF); break;
				case "about": case "info": s.Oval(2, 2, 28, 28, 0x3A6CF0, 0x0C2060); s.Fill(14, 8, 4, 4, 0xFFFFFF); s.Fill(14, 14, 4, 10, 0xFFFFFF); break;
				case "ask": s.Oval(2, 2, 28, 28, 0xFFFFFF, 0x0C2060); s.Text(11, 7, "?", 0x1C3CC0, false, 3); break;
				case "shark": s.Poly(0x7A8CA0, 0x1C2430, 1, 18, 8, 12, 13, 11, 17, 4, 20, 12, 26, 14, 31, 7, 30, 16, 31, 23, 25, 19, 16, 22, 6, 21); s.Fill(7, 15, 2, 2, 0); s.Line(4, 19, 10, 19, 0xFFFFFF); break;
				case "found": s.Poly(0xC68A48, 0x4A2A10, 2, 14, 16, 8, 30, 14, 16, 20); s.Poly(0x9A6630, 0x4A2A10, 2, 14, 16, 20, 16, 25, 2, 19); s.Poly(0x7C4E22, 0x4A2A10, 30, 14, 16, 20, 16, 25, 30, 19); s.Line(9, 11, 23, 17, 0x6A4218); break;
				case "sun": s.Oval(9, 9, 14, 14, 0xF8D038, 0xA86C08); for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; s.Line(16 + (int)Math.Round(Math.Cos(a) * 10), 16 + (int)Math.Round(Math.Sin(a) * 10), 16 + (int)Math.Round(Math.Cos(a) * 14), 16 + (int)Math.Round(Math.Sin(a) * 14), 0xF0A020, 2); } break;
				case "animal": s.Oval(5, 11, 21, 14, 0xF4EEE0, 0x3A302A); s.Oval(20, 6, 10, 10, 0x4A3A34, 0x241A16); s.Fill(26, 9, 2, 2, 0xFFFFFF); foreach (int x in new[] { 9, 13, 18, 22 }) s.Fill(x, 24, 2, 5, 0x3A302A); s.Oval(3, 13, 5, 5, 0xF4EEE0, 0x3A302A); break;
				case "people": s.Oval(10, 3, 12, 12, 0xF0C49C, 0x4A2A18); s.Fill(10, 3, 12, 4, 0x7A4A20); s.Poly(0x2C8C60, 0x0C3A24, 5, 29, 8, 18, 24, 18, 27, 29); s.Fill(13, 9, 2, 2, 0); s.Fill(18, 9, 2, 2, 0); break;
				case "block": for (int j = 0; j < 3; j++) for (int i = 0; i < 2; i++) { int x = 3 + i * 13 + (j & 1) * 3 - 1, y = 6 + j * 8; s.Fill(x, y, 12, 7, 0xB8783C); s.Frame(x, y, 12, 7, 0x4A2A10); s.Fill(x + 1, y + 1, 10, 1, 0xE0A868); } break;
				case "map": Page(s, 3, 6, 25, 20, 0xF0DCA8); s.Oval(6, 10, 9, 7, 0x6CB04C, 0x2C6020); s.Oval(18, 16, 7, 6, 0x6CB04C, 0x2C6020); for (int i = 0; i < 4; i++) s.Fill(12 + i * 3, 19 - i * 2, 2, 1, 0xC02020); break;
				case "locks": PcLocks.Badge(s, false); break;
				default: if (!PcIcons.Paint(s, name)) s.Fill(4, 4, 24, 24, 0xFF00FF); break;
			}
		}

		#region Playing cards

		public const int CardW = 50, CardH = 68;
		/// <summary>0 spades, 1 hearts, 2 clubs, 3 diamonds.</summary>
		public static bool Red(int suit) { return (suit & 1) == 1; }
		static readonly string[][] suits = {
			new[] { "....#....", "...###...", "..#####..", ".#######.", "#########", "#########", ".###.###.", "....#....", "...###..." },
			new[] { ".##...##.", "####.####", "#########", "#########", ".#######.", "..#####..", "...###...", "....#....", "........." },
			new[] { "...###...", "..#####..", "..#####..", ".#..#..#.", "#########", "#########", ".##.#.##.", "....#....", "...###..." },
			new[] { "....#....", "...###...", "..#####..", ".#######.", "#########", ".#######.", "..#####..", "...###...", "....#...." } };
		static readonly string[][] tiny = {
			new[] { "..#..", ".###.", "#####", "#.#.#", "..#.." }, new[] { ".#.#.", "#####", "#####", ".###.", "..#.." }, new[] { ".###.", "..#..", "#####", "#.#.#", "..#.." }, new[] { "..#..", ".###.", "#####", ".###.", "..#.." } };
		static void Art(PcScreen s, string[] a, int x, int y, int rgb, int times = 1, bool down = false) { for (int j = 0; j < a.Length; j++) for (int i = 0; i < a[j].Length; i++) if (a[j][i] == '#') s.Fill(x + i * times, y + (down ? a.Length - 1 - j : j) * times, times, times, rgb); }
		public static int SuitColour(int suit) { return Red(suit) ? 0xCC1C28 : 0x101018; }
		/// <summary>A suit's sign, nine dots (n &lt; 9: five).</summary>
		public static void Suit(PcScreen s, int suit, int x, int y, int n = 9, int times = 1, int rgb = -1, bool down = false) { Art(s, n < 9 ? tiny[suit] : suits[suit], x, y, rgb >= 0 ? rgb : SuitColour(suit), times, down); }

		static readonly PcScreen[] cards = new PcScreen[53];
		/// <summary>Card 0-51 (its suit times 13 plus its rank from 0, the ace); -1: a back.</summary>
		public static PcScreen Card(int card)
		{
			int k = card < 0 ? 52 : card; if (cards[k] != null) return cards[k];
			var s = new PcScreen(CardW, CardH); int w = CardW, h = CardH; s.Fill(1, 0, w - 2, h, 0x101018); s.Fill(0, 1, w, h - 2, 0x101018); s.Fill(2, 1, w - 4, h - 2, 0xFFFFFF); s.Fill(1, 2, w - 2, h - 4, 0xFFFFFF);
			if (card < 0) Reverse(s); else Face(s, card / 13, card % 13);
			return cards[k] = s;
		}

		static void Reverse(PcScreen s)
		{
			PcScreen.Place p = s.Go(4, 4, CardW - 8, CardH - 8); s.Fill(0, 0, 99, 99, 0x14508C);
			for (int y = -2; y < 70; y += 7) for (int x = 0; x < CardW; x++) { int a = (int)Math.Round(Math.Sin(x * .62 + y) * 1.5); s.Set(x, y + a, 0x7CC4F4); s.Set(x, y + a + 1, 0x3A84C8); }
			s.Oval(5, 13, 32, 34, 0x0E3A68); s.Oval(6, 14, 30, 32, 0x9CD8F8); s.Draw(Icon("logo"), 5, 13); s.Back(p); s.Frame(3, 3, CardW - 6, CardH - 6, 0x0E3A68);
		}

		static readonly string[] ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };
		public static string Rank(int r) { return ranks[r]; }
		/// <summary>Where the signs stand: x (0 left, 1 middle, 2 right) and y in sixths, for 2 to 10.</summary>
		static readonly int[][] spots = {
			new[] { 1, 0, 1, 6 }, new[] { 1, 0, 1, 3, 1, 6 }, new[] { 0, 0, 2, 0, 0, 6, 2, 6 }, new[] { 0, 0, 2, 0, 1, 3, 0, 6, 2, 6 }, new[] { 0, 0, 2, 0, 0, 3, 2, 3, 0, 6, 2, 6 }, new[] { 0, 0, 2, 0, 1, 1, 0, 3, 2, 3, 0, 6, 2, 6 },
			new[] { 0, 0, 2, 0, 1, 1, 0, 3, 2, 3, 1, 5, 0, 6, 2, 6 }, new[] { 0, 0, 2, 0, 0, 2, 2, 2, 1, 3, 0, 4, 2, 4, 0, 6, 2, 6 }, new[] { 0, 0, 2, 0, 1, 1, 0, 2, 2, 2, 0, 4, 2, 4, 1, 5, 0, 6, 2, 6 } };

		static void Face(PcScreen s, int suit, int rank)
		{
			int c = SuitColour(suit); string r = ranks[rank]; int rw = PcFont.Wide(r) - 1, mid = 5 - rw / 2;
			s.Text(Math.Max(2, mid), 3, r, c); Suit(s, suit, 3, 12, 5);
			// (the lower corner: the same upside down)
			var t = new PcScreen(9, 14); t.Text(Math.Max(0, mid - 2), 0, r, c); Suit(t, suit, 1, 9, 5); for (int y = 0; y < 14; y++) for (int x = 0; x < 9; x++) if (t.Px[y * 9 + x] != 0) s.Set(CardW - 3 - x, CardH - 4 - y, c);
			if (rank == 0) { Suit(s, suit, 16, 25, 9, 2); return; }
			if (rank < 10) { int[] p = spots[rank - 1]; for (int i = 0; i < p.Length; i += 2) Suit(s, suit, (rank == 9 ? 13 : 11) + p[i] * (rank == 9 ? 8 : 10), 6 + p[i + 1] * 47 / 6, 9, 1, -1, p[i + 1] > 3); return; }
			// (the court: a parrot, a mermaid and a crowned shark)
			s.Frame(11, 9, 28, 50, 0x5A6A88); s.Fill(12, 10, 26, 48, rank == 10 ? 0xCFEBC8 : rank == 11 ? 0xCDE6F6 : 0xF6E2B4); PcScreen.Place at = s.Go(12, 10, 26, 48);
			if (rank == 10)
			{
				s.Poly(0xD83020, 0x5A0C08, 9, 14, 17, 14, 20, 26, 16, 38, 12, 38, 7, 28); s.Poly(0x2C6CD0, 0x102C60, 15, 20, 20, 24, 20, 36, 15, 32); s.Oval(7, 6, 13, 13, 0xD83020, 0x5A0C08); s.Oval(12, 9, 6, 6, 0xFFFFFF); s.Fill(14, 11, 2, 2, 0); s.Poly(0x303038, 0, 8, 9, 3, 13, 7, 17, 9, 14); s.Fill(2, 39, 22, 3, 0x7A4A20); s.Fill(11, 37, 2, 3, 0xE0A020); s.Fill(15, 37, 2, 3, 0xE0A020); s.Poly(0xF8D038, 0x6A4A08, 9, 8, 8, 1, 12, 4, 14, 0, 16, 4, 20, 1, 19, 8);
			}
			else if (rank == 11)
			{
				s.Oval(6, 8, 15, 24, 0xC05818, 0x5A2408); s.Oval(9, 10, 9, 11, 0xF4C8A0, 0x7A4A28); s.Fill(11, 14, 1, 2, 0); s.Fill(15, 14, 1, 2, 0); s.Fill(12, 18, 3, 1, 0xC02030); s.Poly(0xF4C8A0, 0x7A4A28, 10, 21, 17, 21, 18, 28, 9, 28); s.Fill(10, 23, 3, 3, 0x7A2C94); s.Fill(14, 23, 3, 3, 0x7A2C94);
				s.Poly(0x28A088, 0x0C4038, 9, 28, 18, 28, 17, 36, 12, 41, 13, 36, 10, 34); s.Poly(0x28A088, 0x0C4038, 13, 39, 20, 42, 14, 44, 6, 46, 9, 40); s.Poly(0xF8D038, 0x6A4A08, 8, 10, 7, 3, 11, 6, 13, 2, 16, 6, 20, 3, 19, 10);
			}
			else
			{
				s.Poly(0x7088A4, 0x1C2C40, 13, 8, 19, 16, 20, 30, 17, 40, 9, 40, 6, 30, 7, 16); s.Poly(0xF0F4F8, -1, 13, 14, 17, 22, 17, 36, 10, 36, 9, 22); s.Poly(0x7088A4, 0x1C2C40, 6, 24, 1, 33, 7, 33); s.Poly(0x7088A4, 0x1C2C40, 20, 24, 25, 33, 19, 33); s.Fill(9, 15, 2, 2, 0); s.Fill(15, 15, 2, 2, 0);
				s.Fill(9, 21, 8, 4, 0x8A1420); for (int i = 0; i < 4; i++) { s.Set(9 + 2 * i, 21, 0xFFFFFF); s.Set(10 + 2 * i, 24, 0xFFFFFF); } s.Poly(0x7088A4, 0x1C2C40, 13, 38, 21, 46, 13, 43, 5, 46); s.Poly(0xF8D038, 0x6A4A08, 7, 10, 6, 2, 10, 6, 13, 0, 16, 6, 20, 2, 19, 10); s.Set(13, 7, 0xD02028);
			}
			s.Back(at); Suit(s, suit, 13, 12, 5); Suit(s, suit, CardW - 18, CardH - 17, 5, 1, -1, true);
		}

		#endregion
	}
}
