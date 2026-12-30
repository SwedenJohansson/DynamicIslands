using System;

namespace DynamicIslands.Editor
{
	/// <summary>The icons of what came after the first programs (PcArt.Icon asks here for a name it doesn't know).</summary>
	static class PcIcons
	{
		static void Disc(PcScreen s, int c) { s.Fill(4, 4, 24, 25, c); s.Frame(4, 4, 24, 25, 0); s.Fill(5, 5, 22, 1, PcCargo.Lit(c, 60)); }
		public static bool Paint(PcScreen s, string name)
		{
			switch (name)
			{
				case "post": s.Fill(2, 8, 28, 18, 0xFFF2B0); s.Frame(2, 8, 28, 18, 0); s.Line(3, 9, 16, 19, 0x8A7430); s.Line(16, 19, 28, 9, 0x8A7430); s.Line(3, 24, 12, 16, 0xD8C880); s.Line(28, 24, 19, 16, 0xD8C880); s.Oval(20, 3, 10, 10, 0xE8282C, 0x5A0808); s.Fill(24, 5, 2, 4, 0xFFFFFF); s.Fill(24, 10, 2, 1, 0xFFFFFF); return true;
				case "near": for (int i = 0; i < 2; i++) { int x = i * 14 + 1, y = i * 9 + 3; s.Fill(x, y, 16, 12, 0xD8CFB4); s.Frame(x, y, 16, 12, 0); s.Fill(x + 3, y + 2, 10, 7, 0x008080); s.Fill(x + 4, y + 3, 4, 3, PcLook.Face); s.Fill(x + 2, y + 13, 14, 4, 0xC8BEA0); s.Frame(x + 1, y + 12, 15, 5, 0); } s.Line(6, 20, 6, 27, 0, 2); s.Line(6, 27, 16, 27, 0, 2); return true;
				case "twin": s.Oval(2, 2, 28, 28, 0x106478, 0x062C38); s.Line(6, 11, 13, 11, 0x46C040, 4); s.Line(13, 11, 13, 17, 0x46C040, 4); s.Line(13, 17, 18, 17, 0x46C040, 4); s.Fill(18, 16, 2, 2, 0xFFFFFF); s.Line(25, 22, 18, 22, 0xE86A9C, 4); s.Line(18, 22, 18, 24, 0xE86A9C, 4); s.Line(18, 24, 11, 24, 0xE86A9C, 4); s.Fill(11, 23, 2, 2, 0xFFFFFF); s.Oval(20, 7, 6, 5, 0xF08A24, 0x7A3008); return true;
				case "sea": s.Fill(1, 20, 30, 10, 0x1C6CA8); s.Poly(0x5A5A60, 0, 3, 16, 29, 16, 25, 23, 7, 23); s.Fill(11, 11, 10, 5, 0x82828A); s.Frame(11, 11, 10, 5, 0); s.Line(20, 12, 28, 8, 0, 2); s.Fill(14, 5, 2, 6, 0); s.Poly(0xE8282C, -1, 16, 5, 22, 7, 16, 9); for (int x = 1; x < 31; x += 6) s.Fill(x, 24 + x % 4, 4, 1, 0xBCE0F8); s.Oval(26, 2, 5, 5, 0xF08A24, 0xB03010); return true;
				case "games": s.Poly(0xC88C2C, 0, 2, 7, 5, 4, 13, 4, 16, 7, 29, 7, 29, 26, 2, 26); s.Poly(0xF8D878, 0, 2, 11, 29, 11, 29, 27, 2, 27); s.Oval(8, 15, 16, 9, 0x3A3A44, 0); s.Fill(11, 18, 4, 2, 0xFFFFFF); s.Fill(12, 17, 2, 4, 0xFFFFFF); s.Fill(18, 17, 2, 2, 0xE8282C); s.Fill(20, 19, 2, 2, 0x58D07C); return true;
				case "cargo": PcCargo.Crate(s, 1, 16, 15, 2); PcCargo.Crate(s, 16, 16, 15, 1); PcCargo.Crate(s, 9, 1, 15, 7); s.Frame(1, 16, 15, 15, 0); s.Frame(16, 16, 15, 15, 0); s.Frame(9, 1, 15, 15, 0); return true;
				case "reef": s.Fill(1, 1, 30, 7, 0x6A3418); s.Frame(1, 1, 30, 7, 0); for (int i = 0; i < 3; i++) { int x = 3 + i * 10; s.Fill(x, 9, 8, 5, new[] { 0xF08CA8, 0xF8C860, 0x78C8E8 }[i]); s.Frame(x, 9, 8, 5, 0); } s.Oval(18, 17, 7, 7, 0xE8ECF0, 0); s.Fill(4, 27, 22, 4, 0xB07838); s.Frame(4, 27, 22, 4, 0); return true;
				case "hill": s.Oval(1, 1, 30, 30, 0x9CD0F0, 0x1C3C5C); s.Poly(0xFFFFFF, 0x8898A8, 3, 12, 28, 25, 22, 29, 10, 29, 4, 22); s.Poly(0x267C46, 0x0C3A1C, 20, 17, 24, 6, 28, 17); s.Line(8, 19, 19, 25, 0x9A5A24, 2); s.Oval(10, 11, 7, 8, 0xE0402C, 0); s.Oval(12, 6, 6, 6, 0xF0C8A0, 0); s.Fill(12, 5, 6, 2, 0xF8D038); return true;
				case "radio": s.Line(22, 9, 28, 1, 0x606060, 2); s.Fill(2, 9, 28, 19, 0xB83C2C); s.Frame(2, 9, 28, 19, 0); s.Fill(3, 10, 26, 1, 0xF08A74); s.Oval(5, 13, 12, 12, 0x2A2420, 0); s.Oval(8, 16, 6, 6, 0x6A6058); s.Fill(19, 13, 9, 5, 0xF8E8A0); s.Fill(24, 13, 1, 5, 0xE8282C); s.Oval(20, 20, 4, 4, 0xF4EBD2, 0); s.Oval(25, 20, 4, 4, 0xF4EBD2, 0); return true;
				case "tale": s.Poly(0x7A2A1C, 0, 3, 5, 24, 3, 28, 6, 28, 28, 7, 30, 3, 27); s.Poly(0xF4EBD2, 0, 6, 27, 27, 25, 27, 28, 7, 30); s.Oval(11, 8, 8, 9, 0xD8DCE4, 0x3A3A44); s.Line(15, 16, 17, 23, 0xD8DCE4, 2); return true;
				case "frame": s.Fill(2, 4, 28, 24, 0x9A5A24); s.Frame(2, 4, 28, 24, 0); s.Fill(3, 5, 26, 1, 0xDCA860); s.Fill(6, 8, 20, 16, 0x48A8E4); s.Frame(6, 8, 20, 16, 0); s.Fill(7, 18, 18, 5, 0x1C5CB0); s.Oval(18, 10, 5, 5, 0xF8E23A); return true;
			}
			return false;
		}
	}
}
