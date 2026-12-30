using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>The drawing itself, without its window: dots of sixteen colours, tools, undo.</summary>
	public sealed class PcCanvas
	{
		public readonly int W, H; public byte[] Dots; const int Steps = 16; readonly List<byte[]> before = new List<byte[]>();
		public PcCanvas(int w, int h) { W = w; H = h; Dots = new byte[w * h]; }
		public bool CanUndo { get { return before.Count > 0; } }
		/// <summary>What is there now can be had back (before each stroke).</summary>
		public void Keep() { before.Add((byte[])Dots.Clone()); if (before.Count > Steps) before.RemoveAt(0); }
		public bool Undo() { if (before.Count == 0) return false; Dots = before[before.Count - 1]; before.RemoveAt(before.Count - 1); return true; }
		public void Forget() { before.Clear(); }

		public void Dot(int x, int y, byte c) { if (x >= 0 && y >= 0 && x < W && y < H) Dots[y * W + x] = c; }
		/// <summary>One touch of a tip so many dots wide: round from three on (square: the eraser).</summary>
		public void Tip(int x, int y, int wide, byte c, bool square = false)
		{
			if (wide <= 1) { Dot(x, y, c); return; } int o = wide / 2; float r = wide / 2f, m = (wide - 1) / 2f;
			for (int j = 0; j < wide; j++) for (int i = 0; i < wide; i++) if (square || wide < 3 || (i - m) * (i - m) + (j - m) * (j - m) <= r * r) Dot(x - o + i, y - o + j, c);
		}
		public void Line(int x0, int y0, int x1, int y1, int wide, byte c, bool square = false)
		{
			int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, e = dx + dy;
			for (;;) { Tip(x0, y0, wide, c, square); if (x0 == x1 && y0 == y1) return; int t = 2 * e; if (t >= dy) { e += dy; x0 += sx; } if (t <= dx) { e += dx; y0 += sy; } }
		}
		public void Box(int x0, int y0, int x1, int y1, int wide, byte c)
		{
			int a = Math.Min(x0, x1), b = Math.Min(y0, y1), d = Math.Max(x0, x1), e = Math.Max(y0, y1);
			for (int y = b; y <= e; y++) for (int x = a; x <= d; x++) if (x - a < wide || d - x < wide || y - b < wide || e - y < wide) Dot(x, y, c);
		}
		public void Oval(int x0, int y0, int x1, int y1, int wide, byte c)
		{
			float a = Math.Min(x0, x1), b = Math.Min(y0, y1), rx = (Math.Abs(x1 - x0) + 1) / 2f, ry = (Math.Abs(y1 - y0) + 1) / 2f, mx = a + rx - .5f, my = b + ry - .5f, sx = Math.Max(0, rx - wide), sy = Math.Max(0, ry - wide);
			for (int y = (int)b; y <= b + 2 * ry; y++) for (int x = (int)a; x <= a + 2 * rx; x++) { float u = (x - mx) / rx, v = (y - my) / ry; if (u * u + v * v > 1f) continue; if (sx > 0 && sy > 0) { u = (x - mx) / sx; v = (y - my) / sy; if (u * u + v * v < 1f) continue; } Dot(x, y, c); }
		}
		/// <summary>Everything of one colour that hangs together with this dot.</summary>
		public int Fill(int x, int y, byte c)
		{
			if (x < 0 || y < 0 || x >= W || y >= H) return 0; byte was = Dots[y * W + x]; if (was == c) return 0; int n = 0; var todo = new Stack<int>(); todo.Push(y * W + x);
			while (todo.Count > 0)
			{
				int i = todo.Pop(); if (Dots[i] != was) continue; int row = i / W * W, a = i, b = i; while (a > row && Dots[a - 1] == was) a--; while (b < row + W - 1 && Dots[b + 1] == was) b++;
				for (int k = a; k <= b; k++) { Dots[k] = c; n++; }
				for (int s = -1; s <= 1; s += 2) { int at = row + s * W; if (at < 0 || at >= Dots.Length) continue; bool on = false; for (int k = at + a - row; k <= at + b - row; k++) { bool same = Dots[k] == was; if (same && !on) todo.Push(k); on = same; } }
			}
			return n;
		}
	}

	/// <summary>Paint: a sheet of 384 x 256 dots; the left button draws in the first colour, the right one in the second.</summary>
	public sealed class PcPaint : PcDocument
	{
		public enum Tool { Pencil, Brush, Eraser, Fill, Line, Box, Oval, Pick }
		const int CX = 56, CY = 6, CW = PcData.PictureW, CH = PcData.PictureH;
		static readonly int[] wide = { 1, 3, 5, 9 };
		public readonly PcCanvas Sheet = new PcCanvas(CW, CH); public Tool With = Tool.Pencil; public int Size = 1; public byte First = 1, Second = 0; 
		bool down, right; int fromX, fromY, lastX, lastY; byte[] under;

		public PcPaint()
		{
			Icon = "paint"; W = CX + CW + 8; H = CY + CH + 46; Name();
			Menus.Add(new PcMenu("File", () => { bool on = Id > 0 && Os.Data.Set.Own == Id; return FileMenu(new PcItem("Put on the desktop", () => { if (Id == 0 || Unsaved) { Os.Say(this, "Paint", "ask", "Save the picture first, then it can hang on the wall."); return; } Os.Data.Set.Own = on ? 0 : Id; Os.SetChanged(); }, null, on)); }));
			Menus.Add(new PcMenu("Edit", () => new List<PcItem> { new PcItem("Undo", Undo, "Ctrl+Z", false, !Sheet.CanUndo), new PcItem("Clear the sheet", () => { Sheet.Keep(); Sheet.Fill(0, 0, 0); for (int i = 0; i < Sheet.Dots.Length; i++) Sheet.Dots[i] = 0; Touched(); }) }));
		}
		protected override bool Picture { get { return true; } }
		protected override string Program { get { return "Paint"; } }
		protected override bool Nothing { get { return Sheet.Dots.All(d => d == 0); } }
		protected override void Fill(PcFile f) { f.Dots = (byte[])Sheet.Dots.Clone(); }
		protected override void Show(PcFile f) { down = false; Sheet.Forget(); Sheet.Dots = f.Dots != null ? (byte[])f.Dots.Clone() : new byte[CW * CH]; }
		protected override void Blank() { Show(new PcFile()); }
		public override void Left() { down = false; under = null; base.Left(); }
		void Undo() { if (Sheet.Undo()) Touched(); }

		#region The hand

		byte Colour { get { return right ? First == Second ? First : Second : First; } }
		int Tip { get { return With == Tool.Pencil ? 1 : With == Tool.Eraser ? wide[Size] * 2 + 2 : With == Tool.Brush ? Math.Max(2, wide[Size]) : wide[Size]; } }
		static int PalX(int i) { return CX + 40 + i % 8 * 18; }
		static int PalY(int i) { return CY + CH + 7 + i / 8 * 18; }

		public override void Down(int x, int y, int b, bool twice)
		{
			if (b > 1 || down) return;
			for (int i = 0; i < 8; i++) if (x >= 4 + i % 2 * 24 && x < 28 + i % 2 * 24 && y >= 6 + i / 2 * 24 && y < 30 + i / 2 * 24) { With = (Tool)i; Os.Host.Sound(PcSound.Click); return; }
			for (int i = 0; i < 4; i++) if (x >= 6 && x < 50 && y >= 112 + i * 17 && y < 129 + i * 17) { Size = i; return; }
			for (int i = 0; i < 16; i++) if (x >= PalX(i) && x < PalX(i) + 17 && y >= PalY(i) && y < PalY(i) + 17) { if (b == 0) First = (byte)i; else Second = (byte)i; return; }
			x -= CX; y -= CY; if (x < 0 || y < 0 || x >= CW || y >= CH) return; right = b == 1;
			if (With == Tool.Pick) { if (right) Second = Sheet.Dots[y * CW + x]; else First = Sheet.Dots[y * CW + x]; With = Tool.Pencil; return; }
			Sheet.Keep(); if (With == Tool.Fill) { if (Sheet.Fill(x, y, Colour) == 0) Sheet.Undo(); else Touched(); return; }
			down = true; fromX = lastX = x; fromY = lastY = y; under = (byte[])Sheet.Dots.Clone(); Stroke(x, y);
		}
		public override void Move(int x, int y) { if (down) Stroke(x - CX, y - CY); }
		public override void Up(int x, int y, int b) { if (!down || (b == 1) != right) return; Stroke(x - CX, y - CY); down = false; under = null; }

		void Stroke(int x, int y)
		{
			x = Math.Max(-20, Math.Min(CW + 20, x)); y = Math.Max(-20, Math.Min(CH + 20, y));
			if (With == Tool.Pencil || With == Tool.Brush || With == Tool.Eraser) Sheet.Line(lastX, lastY, x, y, Tip, With == Tool.Eraser ? (byte)0 : Colour, With == Tool.Eraser);
			else { Buffer.BlockCopy(under, 0, Sheet.Dots, 0, under.Length); if (With == Tool.Line) Sheet.Line(fromX, fromY, x, y, Tip, Colour); else if (With == Tool.Box) Sheet.Box(fromX, fromY, x, y, Tip, Colour); else Sheet.Oval(fromX, fromY, x, y, Tip, Colour); }
			lastX = x; lastY = y; Touched();
		}
		public override void Press(PcKey k) { if (down || Shared(k)) return; if (k == PcKey.Undo) Undo(); }
		public override string Hand(int x, int y) { return x >= CX && y >= CY && x < CX + CW && y < CY + CH ? "cross" : null; }

		#endregion

		public override void Draw(PcScreen g)
		{
			for (int i = 0; i < 8; i++) { int x = 4 + i % 2 * 24, y = 6 + i / 2 * 24; bool on = (int)With == i; if (on) { g.Pushed(x, y, 23, 23); g.Dither(x + 2, y + 2, 19, 19, 0xFFFFFF); } else g.Raised(x, y, 23, 23); Sign(g, (Tool)i, x + 3 + (on ? 1 : 0), y + 3 + (on ? 1 : 0)); }
			g.Fill(6, 110, 44, 72, PcLook.Face); g.Hollow(6, 110, 44, 72); for (int i = 0; i < 4; i++) { bool on = Size == i; if (on) g.Fill(7, 112 + i * 17, 42, 17, PcLook.Chosen); int t = wide[i]; g.Fill(12, 112 + i * 17 + 8 - t / 2, 32, t, on ? 0xFFFFFF : 0); }
			g.Middle(4, 192, 48, "both", PcLook.Shade); g.Middle(4, 202, 48, "buttons", PcLook.Shade); g.Middle(4, 212, 48, "draw", PcLook.Shade);
			g.Sunken(CX, CY, CW, CH); g.Draw(Sheet.Dots, CW, CH, CX, CY, PcLook.Sixteen);
			g.Fill(CX, CY + CH + 7, 35, 35, PcLook.Face); g.Hollow(CX, CY + CH + 7, 35, 35); g.Fill(CX + 14, CY + CH + 20, 16, 16, PcLook.Sixteen[Second]); g.Frame(CX + 13, CY + CH + 19, 18, 18, 0); g.Fill(CX + 5, CY + CH + 11, 16, 16, PcLook.Sixteen[First]); g.Frame(CX + 4, CY + CH + 10, 18, 18, 0);
			for (int i = 0; i < 16; i++) { g.Fill(PalX(i), PalY(i), 16, 16, PcLook.Sixteen[i]); g.Hollow(PalX(i), PalY(i), 16, 16); }
			PcFile p = Id > 0 ? Os.Data.File(Id) : null; g.Text(PalX(7) + 30, CY + CH + 12, "Left: the first colour", PcLook.Shade); g.Text(PalX(7) + 30, CY + CH + 24, "Right: the second", PcLook.Shade); if (p != null) g.Text(PalX(7) + 30, CY + CH + 36, PcFont.Fit("Drawn by " + p.By, 180), 0);
		}

		static void Sign(PcScreen g, Tool t, int x, int y)
		{
			PcScreen.Place p = g.Go(x, y, 17, 17);
			switch (t)
			{
				case Tool.Pencil: g.Line(13, 2, 4, 11, 0, 4); g.Line(13, 2, 5, 10, 0xF8E23A, 2); g.Fill(2, 13, 2, 2, 0); break;
				case Tool.Brush: g.Line(14, 1, 8, 8, 0x8A4A1C, 3); g.Oval(2, 7, 8, 8, 0x3A6CF0, 0); g.Fill(1, 14, 3, 1, 0x3A6CF0); break;
				case Tool.Eraser: g.Poly(0xF07CC0, 0, 7, 3, 15, 3, 9, 13, 1, 13); g.Poly(0xFFFFFF, 0, 4, 8, 12, 8, 9, 13, 1, 13); break;
				case Tool.Fill: g.Poly(0xB8C4CC, 0, 7, 2, 14, 8, 8, 14, 2, 8); g.Line(5, 1, 8, 5, 0); g.Poly(0x3A6CF0, -1, 1, 8, 4, 8, 3, 15, 0, 15); break;
				case Tool.Line: g.Line(2, 14, 14, 2, 0, 2); break;
				case Tool.Box: g.Frame(2, 4, 13, 10, 0); g.Frame(3, 5, 11, 8, 0); break;
				case Tool.Oval: g.Oval(1, 3, 15, 12, 0); g.Oval(3, 5, 11, 8, PcLook.Face); break;
				case Tool.Pick: g.Line(3, 13, 9, 7, 0, 3); g.Line(3, 13, 9, 7, 0xFFFFFF); g.Line(7, 5, 12, 10, 0, 2); g.Oval(9, 1, 7, 7, 0xE8282C, 0); break;
			}
			g.Back(p);
		}
	}
}
