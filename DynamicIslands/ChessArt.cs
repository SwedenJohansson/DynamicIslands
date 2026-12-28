using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the chessboard looks like: the part lists (UpgradePartsMesh's words, metres) of the board and its pieces, and the
	/// flat pictures of the pieces in the game window, made from the same outlines. No call into Unity's engine here, so the
	/// looks can be drawn outside Raft too (the item's picture monsters/ItemChessBoard_i.png was made that way).
	/// The field lies in the XZ plane, white's side towards -Z: file a at -X, rank 1 at -Z.
	/// </summary>
	public static class ChessArt
	{
		/// <summary>A square's side, how high the field's top lies, and the whole board's size (that of Raft's tic-tac-toe, whose colliders it has).</summary>
		public const float Square = 0.066f, Top = 0.042f, SizeX = 0.75f, SizeZ = 0.64f;
		public const string LightWood = "#f0d9a8/wood", DarkWood = "#38221a/wood";
		/// <summary>The pearl board's materials (RareOres): mother-of-pearl, black pearl, and the pale and dark squares.</summary>
		internal const string PearlLight = "#efe6dc/steel", PearlDark = "#3a3350/steel", PearlSand = "#d8cdbf/steel", PearlSlate = "#6b6f86/steel", PearlRim = "#4a3324/darkwood";
		const string Rim = "#7a4d2b/wood", RimEnd = "#5d3820/wood", LightSquare = "#dcbb82/wood", DarkSquare = "#8b5630/wood", Nail = "brass", Rope = "rope";

		static string F(float v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }

		/// <summary>The board without its field: a tray of planks with two end pieces, nails and rope handles. It stays as it was placed.</summary>
		public static string Frame()
		{
			return "box 0,0.018,0 0.6,0.028,0.62 b=0.004 m=" + Rim
				+ ";box 0,0.028,0.297 0.6,0.034,0.044 b=0.006 m=" + Rim + ";box 0,0.028,-0.297 0.6,0.034,0.044 b=0.006 m=" + Rim
				+ ";box 0.33,0.026,0 0.09,0.044,0.64 b=0.008 *x m=" + RimEnd
				+ ";cyl 0.33,0.048,0.27 0.009,0.006 n=8 *x *z m=" + Nail + ";cyl 0.33,0.048,0.17 0.009,0.006 n=8 *x *z m=" + Nail
				+ ";pipe 0.008 0.352,0.03,-0.08 0.378,0.03,-0.06 0.384,0.028,0 0.378,0.03,0.06 0.352,0.03,0.08 n=6 *x m=" + Rope;
		}

		/// <summary>The 64 squares: they turn with the pieces, so that white's own corner is always right (a1 dark).</summary>
		public static string Field()
		{
			var s = new StringBuilder();
			for (int y = 0; y < 8; y++)
				for (int c = 0; c < 2; c++)
				{
					// (each row has its dark and its light squares, every second one)
					int first = (y + c) & 1;
					s.Append(s.Length > 0 ? ";" : "").Append("box ").Append(F((first - 3.5f) * Square)).Append(',').Append(F(Top - 0.006f)).Append(',').Append(F((y - 3.5f) * Square))
						.Append(' ').Append(F(Square - 0.0015f)).Append(",0.012,").Append(F(Square - 0.0015f)).Append(" b=0.0012 rep=4:").Append(F(2f * Square)).Append(",0,0 m=").Append(c == 0 ? DarkSquare : LightSquare);
				}
			return s.ToString();
		}

		/// <summary>Where a square's middle lies on the field (from the board's own middle).</summary>
		public static Vector3 Place(int square) { return new Vector3(((square & 7) - 3.5f) * Square, Top, ((square >> 3) - 3.5f) * Square); }

		/// <summary>The turned part of each piece, bottom to top: radius, height, in thousandths of a metre (Pawn, Knight, ... King).</summary>
		static readonly float[][] Turned =
		{
			null,
			new float[] { 23,0, 24,5, 22,10, 15,15, 10,26, 10,31, 15,34, 9,37 },
			new float[] { 25,0, 26,6, 24,12, 18,17, 17,22, 0.1f,23 },
			new float[] { 25,0, 26,6, 24,12, 14,19, 10.5f,40, 11,47, 18,50, 18,53, 9,56, 14,62, 16,69, 12,79, 5,87, 0.1f,88 },
			new float[] { 25,0, 26,6, 24,12, 17,19, 15,42, 21,48, 22,60, 15,60, 15,55, 0.1f,55 },
			new float[] { 26,0, 27,6, 25,13, 15,21, 11,50, 11,56, 19,60, 19,63, 11,66, 15,78, 21,92, 15,93, 0.1f,95 },
			new float[] { 26,0, 27,6, 25,13, 16,21, 12,55, 12,61, 20,65, 20,69, 12,72, 16,86, 20,96, 17,101, 0.1f,103 },
		};

		/// <summary>The knight's head from the side (x to the front, height), in thousandths: used for its picture; the model is built of blocks after it.</summary>
		static readonly float[] Head = { -16,20, -18,36, -16,54, -9,70, -4,75, -3,87, 4,77, 12,71, 25,57, 27,49, 22,43, 13,46, 7,45, 10,37, 16,29, 17,20 };

		/// <summary>The part list of a piece standing on the origin; a black knight looks to -Z as well once its child is turned.</summary>
		public static string Piece(int kind, bool white)
		{
			string wood = white ? LightWood : DarkWood;
			var s = new StringBuilder("mat " + wood + ";lathe 0,0,0");
			float[] t = Turned[kind];
			for (int i = 0; i < t.Length; i += 2) s.Append(' ').Append(F(t[i] / 1000f)).Append(',').Append(F(t[i + 1] / 1000f));
			s.Append(" n=14");
			switch (kind)
			{
				case ChessRules.Pawn: s.Append(";ball 0,0.047,0 0.0155 n=10"); break;
				case ChessRules.Rook: s.Append(";box 0,0.064,0.0175 0.012,0.012,0.009 b=0.0015 spin=6"); break;
				case ChessRules.Bishop: s.Append(";ball 0,0.09,0 0.0055 n=8;box 0.009,0.076,0 0.017,0.004,0.02 r=0,0,38 b=0.0005 m=").Append(white ? DarkWood : LightWood); break;
				case ChessRules.Queen: s.Append(";gem 0,0.096,0.0175 0.0058,0.017 n=5 spin=8;ball 0,0.1,0 0.009 n=8"); break;
				case ChessRules.King: s.Append(";box 0,0.117,0 0.0085,0.032,0.0085 b=0.002;box 0,0.12,0 0.026,0.0085,0.0085 b=0.002"); break;
				case ChessRules.Knight:
					// (it looks along +Z)
					s.Append(";box 0,0.036,-0.001 0.021,0.034,0.03 r=8,0,0 b=0.006;box 0,0.055,-0.002 0.02,0.034,0.026 r=22,0,0 b=0.006")
						.Append(";box 0,0.061,0.011 0.018,0.02,0.036 r=33,0,0 b=0.005;box 0,0.0505,0.0215 0.0145,0.0125,0.015 r=33,0,0 b=0.004")
						.Append(";cone 0.006,0.08,-0.001 0.0048,0.018 r=-8,0,0 n=6 *x;box 0,0.055,-0.0155 0.007,0.044,0.01 r=14,0,0 b=0.002")
						.Append(";ball 0.0092,0.066,0.009 0.0026 n=6 *x m=").Append(white ? DarkWood : LightWood);
					break;
			}
			return s.ToString();
		}

		#region The flat pictures

		public const int PictureSize = 96;

		/// <summary>Whether a point of the picture lies on the piece (x from the middle, y from its foot; thousandths of a metre).</summary>
		static bool On(int kind, float x, float y)
		{
			if (y < 0f) return false;
			float[] t = Turned[kind]; float ax = Math.Abs(x);
			for (int i = 0; i + 3 < t.Length; i += 2)
			{
				float y0 = t[i + 1], y1 = t[i + 3];
				if (y1 > y0 && y >= y0 && y <= y1 && ax <= t[i] + (t[i + 2] - t[i]) * (y - y0) / (y1 - y0)) return true;
			}
			switch (kind)
			{
				case ChessRules.Pawn: return Round(x, y - 47f, 15.5f);
				case ChessRules.Rook: return y >= 44f && y <= 60f && ax <= 21.5f || y > 58f && y <= 71f && (ax <= 5f || ax >= 11f && ax <= 21.5f);
				case ChessRules.Bishop: return Round(x, y - 90f, 5.5f);
				case ChessRules.Queen:
					if (Round(x, y - 99f, 8f)) return true;
					for (int k = -2; k <= 2; k++) { float cx = k * 10f, top = 113f - 2.5f * Math.Abs(k); if (k != 0 && (Round(x - cx * 1.12f, y - top, 4.2f) || y >= 88f && y <= top && Math.Abs(x - cx * (1f + 0.12f * (y - 88f) / (top - 88f))) <= 5.5f * (top + 4f - y) / (top - 84f))) return true; }
					return false;
				case ChessRules.King: return ax <= 4.4f && y >= 98f && y <= 133f || ax <= 13f && Math.Abs(y - 120f) <= 4.4f;
				case ChessRules.Knight:
					bool on = false;
					for (int i = 0, j = Head.Length - 2; i < Head.Length; j = i, i += 2)
						if (Head[i + 1] > y != Head[j + 1] > y && x < (Head[j] - Head[i]) * (y - Head[i + 1]) / (Head[j + 1] - Head[i + 1]) + Head[i]) on = !on;
					return on;
			}
			return false;
		}
		static bool Round(float x, float y, float r) { return x * x + y * y <= r * r; }

		/// <summary>Lines drawn inside a piece in the colour of its edge.</summary>
		static bool Line(int kind, float x, float y)
		{
			switch (kind)
			{
				case ChessRules.Bishop: return x > 0f && x < 17f && Math.Abs(y - 68f - 0.8f * x) < 1.7f || Math.Abs(y - 51.5f) < 1f;
				case ChessRules.Knight: return Round(x - 8f, y - 65f, 2.2f) || Math.Abs(y - 21f) < 1f || Round(x - 23f, y - 51f, 1.3f);
				case ChessRules.Queen: return Math.Abs(y - 61.5f) < 1.1f || Math.Abs(y - 14f) < 1f;
				case ChessRules.King: return Math.Abs(y - 67f) < 1.1f || Math.Abs(y - 14f) < 1f;
				case ChessRules.Rook: return Math.Abs(y - 46f) < 1f || Math.Abs(y - 14f) < 1f;
				default: return Math.Abs(y - 33f) < 1f;
			}
		}

		/// <summary>The picture of a piece (PictureSize squared, bottom row first): filled in its colour, a dark edge round it, a lighter left side.</summary>
		public static Color32[] Picture(int kind, bool white)
		{
			const int N = PictureSize * 2, Edge = 5;
			// (all six to one scale; the king is the tallest)
			float scale = 142f / N, foot = 9f;
			var on = new bool[N * N]; var wide = new bool[N * N]; var all = new bool[N * N];
			for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) on[y * N + x] = On(kind, (x + 0.5f - N / 2) * scale * Fat(kind), (y + 0.5f - foot) * scale * Tall(kind));
			// (the edge: everything within a few points of the piece, across and then up and down)
			for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (on[y * N + x]) for (int d = -Edge; d <= Edge; d++) if (x + d >= 0 && x + d < N) wide[y * N + x + d] = true;
			for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (wide[y * N + x]) for (int d = -Edge; d <= Edge; d++) if (y + d >= 0 && y + d < N) all[(y + d) * N + x] = true;
			Color fill = white ? new Color(0.98f, 0.92f, 0.77f) : new Color(0.27f, 0.17f, 0.13f), shade = white ? new Color(0.86f, 0.74f, 0.52f) : new Color(0.17f, 0.1f, 0.08f),
				edge = white ? new Color(0.28f, 0.17f, 0.08f) : new Color(0.93f, 0.8f, 0.58f);
			var px = new Color32[PictureSize * PictureSize];
			for (int y = 0; y < PictureSize; y++)
				for (int x = 0; x < PictureSize; x++)
				{
					float r = 0f, g = 0f, b = 0f; int n = 0;
					for (int k = 0; k < 4; k++)
					{
						int xx = 2 * x + (k & 1), yy = 2 * y + (k >> 1), at = yy * N + xx;
						if (!all[at]) continue;
						Color c = !on[at] || Line(kind, (xx + 0.5f - N / 2) * scale * Fat(kind), (yy + 0.5f - foot) * scale * Tall(kind)) ? edge : xx > N / 2 + 8 ? shade : fill;
						r += c.r; g += c.g; b += c.b; n++;
					}
					px[y * PictureSize + x] = n == 0 ? new Color32((byte)(edge.r * 255f), (byte)(edge.g * 255f), (byte)(edge.b * 255f), 0) : new Color32((byte)(r / n * 255f), (byte)(g / n * 255f), (byte)(b / n * 255f), (byte)(n * 255 / 4));
				}
			return px;
		}
		// (wider and a little taller on the picture than in wood: read from the window at a glance)
		static float Fat(int kind) { return kind == ChessRules.Pawn ? 0.62f : kind == ChessRules.Knight || kind == ChessRules.Rook ? 0.62f : 0.66f; }
		static float Tall(int kind) { return kind == ChessRules.Pawn ? 0.72f : kind == ChessRules.Knight || kind == ChessRules.Rook ? 0.74f : kind == ChessRules.Bishop ? 0.82f : kind == ChessRules.Queen ? 0.92f : 1.02f; }

		#endregion
	}
}
