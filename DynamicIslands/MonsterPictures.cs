using System;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Reads the monsters' pictures without Unity, so it can happen on another thread: a JPEG (baseline, as tools/monsters writes
	/// them) into colours, smaller copies of it, and both packed as graphics cards want them. The main thread only hands the result over.
	/// </summary>
	public static class MonsterPictures
	{
		/// <summary>A picture's colours, three bytes each, lowest row first (as Unity has them).</summary>
		public sealed class Pixels { public int W, H; public byte[] Rgb; }

		#region JPEG
		sealed class Codes { public readonly int[] Fast = new int[512]; public readonly int[] Max = new int[18], Shift = new int[17]; public byte[] Values; }
		sealed class Part { public int Id, H, V, Q, Dc, Ac, Last, Stride, Rows; public byte[] Data; }

		static readonly byte[] ZigZag = { 0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28, 35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63 };

		sealed class Bits
		{
			public byte[] D; public int At; uint hold; int count;
			void Fill() { while (count <= 24) { int b = 0; if (At < D.Length) { b = D[At]; if (b == 0xFF) { int n = At + 1 < D.Length ? D[At + 1] : 0xD9; if (n == 0) At += 2; else b = 0; } else At++; } hold |= (uint)b << (24 - count); count += 8; } }
			public int Code(Codes c)
			{
				if (count < 16) Fill();
				int f = c.Fast[hold >> 23]; if (f != 0) { int n = f >> 8; hold <<= n; count -= n; return f & 255; }
				int top = (int)(hold >> 16), l = 10; while (l < 17 && top >= c.Max[l]) l++; if (l > 16) throw new FormatException("a code that isn't there");
				int i = (int)(hold >> (32 - l)) + c.Shift[l]; hold <<= l; count -= l; return c.Values[i];
			}
			public int Number(int n) { if (n == 0) return 0; if (count < n) Fill(); int v = (int)(hold >> (32 - n)); hold <<= n; count -= n; return v < 1 << (n - 1) ? v - (1 << n) + 1 : v; }
			public void Again() { hold = 0; count = 0; while (At + 1 < D.Length && !(D[At] == 0xFF && D[At + 1] >= 0xD0 && D[At + 1] <= 0xD7)) At++; At += 2; }
		}

		public static Pixels Read(byte[] d)
		{
			var q = new float[4][]; var dc = new Codes[4]; var ac = new Codes[4]; Part[] parts = null; int w = 0, h = 0, every = 0, p = 2; if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8) throw new FormatException("not a JPEG");
			while (p + 4 <= d.Length)
			{
				if (d[p] != 0xFF) { p++; continue; } int mark = d[p + 1]; if (mark == 0xFF) { p++; continue; } int len = d[p + 2] << 8 | d[p + 3], a = p + 4, end = p + 2 + len;
				if (mark == 0xDB) while (a < end) { int n = d[a++], wide = n >> 4; var t = q[n & 3] = new float[64]; for (int i = 0; i < 64; i++) { int v = d[a++]; if (wide > 0) v = v << 8 | d[a++]; t[ZigZag[i]] = v; } }
				else if (mark == 0xC4) while (a < end) { int n = d[a++]; Codes c = Table(d, ref a); if (n >> 4 == 0) dc[n & 3] = c; else ac[n & 3] = c; }
				else if (mark == 0xC0 || mark == 0xC1)
				{
					h = d[a + 1] << 8 | d[a + 2]; w = d[a + 3] << 8 | d[a + 4]; parts = new Part[d[a + 5]]; a += 6;
					for (int i = 0; i < parts.Length; i++, a += 3) parts[i] = new Part { Id = d[a], H = d[a + 1] >> 4, V = d[a + 1] & 15, Q = d[a + 2] & 3 };
				}
				else if (mark == 0xC2) throw new FormatException("a progressive JPEG");
				else if (mark == 0xDD) every = d[a] << 8 | d[a + 1];
				else if (mark == 0xDA)
				{
					int n = d[a++]; for (int i = 0; i < n; i++, a += 2) foreach (Part x in parts) if (x.Id == d[a]) { x.Dc = d[a + 1] >> 4 & 3; x.Ac = d[a + 1] & 3; }
					Scan(d, end, w, h, every, parts, q, dc, ac); return Colours(w, h, parts);
				}
				p = end;
			}
			throw new FormatException("a JPEG without a picture");
		}

		static Codes Table(byte[] d, ref int a)
		{
			var c = new Codes(); var many = new int[17]; int all = 0; for (int i = 1; i <= 16; i++) { many[i] = d[a++]; all += many[i]; } c.Values = new byte[all]; Array.Copy(d, a, c.Values, 0, all); a += all;
			int code = 0, k = 0; for (int l = 1; l <= 16; l++) { c.Shift[l] = k - code; for (int i = 0; i < many[l]; i++, k++, code++) if (l <= 9) for (int j = code << (9 - l), e = (code + 1) << (9 - l); j < e; j++) c.Fast[j] = l << 8 | c.Values[k]; c.Max[l] = code << (16 - l); code <<= 1; }
			c.Max[17] = int.MaxValue; return c;
		}

		static void Scan(byte[] d, int at, int w, int h, int every, Part[] parts, float[][] q, Codes[] dc, Codes[] ac)
		{
			int hm = 1, vm = 1; foreach (Part x in parts) { hm = Math.Max(hm, x.H); vm = Math.Max(vm, x.V); } int mw = (w + 8 * hm - 1) / (8 * hm), mh = (h + 8 * vm - 1) / (8 * vm);
			foreach (Part x in parts) { x.Stride = mw * x.H * 8; x.Rows = mh * x.V * 8; x.Data = new byte[x.Stride * x.Rows]; x.Last = 0; }
			var b = new Bits { D = d, At = at }; var f = new float[64]; int left = every;
			for (int my = 0; my < mh; my++) for (int mx = 0; mx < mw; mx++)
			{
				if (every > 0 && left-- == 0) { b.Again(); foreach (Part x in parts) x.Last = 0; left = every - 1; }
				foreach (Part x in parts) for (int v = 0; v < x.V; v++) for (int u = 0; u < x.H; u++)
				{
					Array.Clear(f, 0, 64); float[] t = q[x.Q]; x.Last += b.Number(b.Code(dc[x.Dc])); f[0] = x.Last * t[0]; bool flat = true;
					for (int k = 1; k < 64; k++) { int s = b.Code(ac[x.Ac]), r = s >> 4; s &= 15; if (s == 0) { if (r < 15) break; k += 15; continue; } k += r; if (k > 63) break; int z = ZigZag[k]; f[z] = b.Number(s) * t[z]; flat = false; }
					int to = (my * x.V + v) * 8 * x.Stride + (mx * x.H + u) * 8;
					if (flat) { byte g = Clamp(f[0] * 0.125f + 128f); for (int y = 0; y < 8; y++, to += x.Stride) for (int i = 0; i < 8; i++) x.Data[to + i] = g; }
					else { for (int i = 0; i < 8; i++) Turn(f, i, 8); for (int i = 0; i < 64; i += 8) Turn(f, i, 1); for (int y = 0; y < 8; y++, to += x.Stride) for (int i = 0; i < 8; i++) x.Data[to + i] = Clamp(f[y * 8 + i] * 0.125f + 128f); }
				}
			}
		}

		static byte Clamp(float v) { int i = (int)(v + 0.5f); return v <= 0f ? (byte)0 : i > 255 ? (byte)255 : (byte)i; }

		/// <summary>One row or column of a block, from waves to values (times the root of 8).</summary>
		static void Turn(float[] f, int o, int s)
		{
			float s0 = f[o], s1 = f[o + s], s2 = f[o + 2 * s], s3 = f[o + 3 * s], s4 = f[o + 4 * s], s5 = f[o + 5 * s], s6 = f[o + 6 * s], s7 = f[o + 7 * s];
			if (s1 == 0f && s2 == 0f && s3 == 0f && s4 == 0f && s5 == 0f && s6 == 0f && s7 == 0f) { f[o + s] = f[o + 2 * s] = f[o + 3 * s] = f[o + 4 * s] = f[o + 5 * s] = f[o + 6 * s] = f[o + 7 * s] = s0; return; }
			float a = (s2 + s6) * 0.5411961f, e2 = a - s6 * 1.847759065f, e3 = a + s2 * 0.765366865f, e0 = s0 + s4, e1 = s0 - s4, x0 = e0 + e3, x3 = e0 - e3, x1 = e1 + e2, x2 = e1 - e2;
			float p3 = s7 + s3, p4 = s5 + s1, p1 = s7 + s1, p2 = s5 + s3, p5 = (p3 + p4) * 1.175875602f; p1 = p5 - p1 * 0.899976223f; p2 = p5 - p2 * 2.562915447f; p3 *= -1.961570560f; p4 *= -0.390180644f;
			float t3 = s1 * 1.501321110f + p1 + p4, t2 = s3 * 3.072711026f + p2 + p3, t1 = s5 * 2.053119869f + p2 + p4, t0 = s7 * 0.298631336f + p1 + p3;
			f[o] = x0 + t3; f[o + 7 * s] = x0 - t3; f[o + s] = x1 + t2; f[o + 6 * s] = x1 - t2; f[o + 2 * s] = x2 + t1; f[o + 5 * s] = x2 - t1; f[o + 3 * s] = x3 + t0; f[o + 4 * s] = x3 - t0;
		}

		static Pixels Colours(int w, int h, Part[] parts)
		{
			var rgb = new byte[w * h * 3]; int hm = 1, vm = 1; foreach (Part x in parts) { hm = Math.Max(hm, x.H); vm = Math.Max(vm, x.V); }
			Part l = parts[0]; bool grey = parts.Length < 3; var cb = new float[w]; var cr = new float[w];
			for (int y = 0; y < h; y++)
			{
				if (!grey) { Row(parts[1], y, w, h, hm, vm, cb); Row(parts[2], y, w, h, hm, vm, cr); }
				int from = y * l.Stride, to = (h - 1 - y) * w * 3;
				for (int x = 0; x < w; x++, to += 3)
				{
					float Y = l.Data[from + x]; if (grey) { rgb[to] = rgb[to + 1] = rgb[to + 2] = (byte)Y; continue; }
					float b = cb[x] - 128f, r = cr[x] - 128f; rgb[to] = Clamp(Y + 1.402f * r); rgb[to + 1] = Clamp(Y - 0.344136f * b - 0.714136f * r); rgb[to + 2] = Clamp(Y + 1.772f * b);
				}
			}
			return new Pixels { W = w, H = h, Rgb = rgb };
		}

		/// <summary>A row of a colour part, which is often kept at half the size: smoothly in between.</summary>
		static void Row(Part p, int y, int w, int h, int hm, int vm, float[] to)
		{
			float sx = (float)p.H / hm, sy = (float)p.V / vm; int cw = (int)Math.Ceiling(w * sx), ch = (int)Math.Ceiling(h * sy);
			float fy = (y + 0.5f) * sy - 0.5f; int y0 = (int)Math.Floor(fy); float qy = fy - y0; int y1 = Math.Min(ch - 1, y0 + 1); y0 = Math.Max(0, y0); int a = y0 * p.Stride, b = y1 * p.Stride; byte[] d = p.Data;
			for (int x = 0; x < w; x++)
			{
				float fx = (x + 0.5f) * sx - 0.5f; int x0 = (int)(fx + 1f) - 1; float qx = fx - x0; int x1 = x0 + 1 < cw ? x0 + 1 : cw - 1; if (x0 < 0) x0 = 0;
				float u = d[a + x0] + (d[a + x1] - d[a + x0]) * qx, v = d[b + x0] + (d[b + x1] - d[b + x0]) * qx; to[x] = u + (v - u) * qy;
			}
		}
		#endregion

		/// <summary>The picture at half the size.</summary>
		public static Pixels Half(Pixels p)
		{
			int w = Math.Max(1, p.W / 2), h = Math.Max(1, p.H / 2), dx = p.W > 1 ? 3 : 0, dy = p.H > 1 ? p.W * 3 : 0; var o = new byte[w * h * 3]; byte[] s = p.Rgb;
			for (int y = 0, t = 0; y < h; y++) for (int x = 0, f = y * 2 * p.W * 3; x < w; x++, f += 6) for (int c = 0; c < 3; c++, t++) o[t] = (byte)((s[f + c] + s[f + c + dx] + s[f + c + dy] + s[f + c + dx + dy] + 2) >> 2);
			return new Pixels { W = w, H = h, Rgb = o };
		}

		/// <summary>The picture and all its smaller copies packed one after another, as Unity's LoadRawTextureData takes them:
		/// colours (DXT1, half a byte a pixel) or, for bumps, the red and the green each on its own (BC5, a byte a pixel).</summary>
		public static byte[] Pack(Pixels p, bool bumps)
		{
			int size = bumps ? 16 : 8, all = 0; for (int w = p.W, h = p.H; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2)) { all += ((w + 3) / 4) * ((h + 3) / 4) * size; if (w == 1 && h == 1) break; }
			var o = new byte[all]; var b = new byte[48]; int at = 0;
			for (; ; p = Half(p))
			{
				for (int y = 0; y < p.H; y += 4) for (int x = 0; x < p.W; x += 4, at += size)
				{
					for (int j = 0, t = 0; j < 4; j++) { int row = Math.Min(p.H - 1, y + j) * p.W; for (int i = 0; i < 4; i++, t += 3) { int f = (row + Math.Min(p.W - 1, x + i)) * 3; b[t] = p.Rgb[f]; b[t + 1] = p.Rgb[f + 1]; b[t + 2] = p.Rgb[f + 2]; } }
					if (bumps) { One(b, 0, o, at); One(b, 1, o, at + 8); } else Colour(b, o, at);
				}
				if (p.W == 1 && p.H == 1) return o;
			}
		}

		/// <summary>A ghost's colours with how much is there in the alpha (DXT5): the small picture's first channel says how much is not.</summary>
		public static byte[] PackClear(Pixels colours, byte[] packed, Pixels small)
		{
			var a = new Pixels { W = colours.W, H = colours.H, Rgb = new byte[colours.W * colours.H * 3] };
			for (int y = 0; y < a.H; y++) for (int x = 0; x < a.W; x++)
			{
				float u = Math.Max(0f, (x + 0.5f) * small.W / a.W - 0.5f), v = Math.Max(0f, (y + 0.5f) * small.H / a.H - 0.5f); int i = (int)u, j = (int)v, i2 = Math.Min(small.W - 1, i + 1), j2 = Math.Min(small.H - 1, j + 1); u -= i; v -= j;
				float t = (small.Rgb[(j * small.W + i) * 3] * (1f - u) + small.Rgb[(j * small.W + i2) * 3] * u) * (1f - v) + (small.Rgb[(j2 * small.W + i) * 3] * (1f - u) + small.Rgb[(j2 * small.W + i2) * 3] * u) * v;
				a.Rgb[(y * a.W + x) * 3] = (byte)(255.5f - t);
			}
			// (its first half of 16 bytes is a DXT5 block's alpha, and a DXT1 block its colours)
			byte[] two = Pack(a, true), o = new byte[two.Length]; for (int b = 0; b * 16 < o.Length; b++) { Buffer.BlockCopy(two, b * 16, o, b * 16, 8); Buffer.BlockCopy(packed, b * 8, o, b * 16 + 8, 8); }
			return o;
		}

		/// <summary>One channel of 4 x 4 pixels: its highest and lowest, and for each pixel which of the eight steps between them.</summary>
		static void One(byte[] b, int c, byte[] o, int at)
		{
			int hi = 0, lo = 255; for (int i = c; i < 48; i += 3) { if (b[i] > hi) hi = b[i]; if (b[i] < lo) lo = b[i]; }
			o[at] = (byte)hi; o[at + 1] = (byte)lo; if (hi == lo) return; ulong bits = 0; int d = hi - lo;
			for (int i = 0; i < 16; i++) { int s = ((hi - b[i * 3 + c]) * 14 + d) / (2 * d); ulong k = s == 0 ? 0UL : s == 7 ? 1UL : (ulong)(s + 1); bits |= k << (3 * i); }
			for (int i = 0; i < 6; i++) o[at + 2 + i] = (byte)(bits >> (8 * i));
		}

		static int To565(float r, float g, float b) { int R = (int)(r * 31f / 255f + 0.5f), G = (int)(g * 63f / 255f + 0.5f), B = (int)(b * 31f / 255f + 0.5f); return (R < 0 ? 0 : R > 31 ? 31 : R) << 11 | (G < 0 ? 0 : G > 63 ? 63 : G) << 5 | (B < 0 ? 0 : B > 31 ? 31 : B); }

		/// <summary>4 x 4 colours: two of them along the line the block's colours lie on, and for each pixel which of the four steps between.</summary>
		static void Colour(byte[] b, byte[] o, int at)
		{
			float mr = 0f, mg = 0f, mb = 0f; for (int i = 0; i < 48; i += 3) { mr += b[i]; mg += b[i + 1]; mb += b[i + 2]; } mr /= 16f; mg /= 16f; mb /= 16f;
			float rr = 0f, rg = 0f, rb = 0f, gg = 0f, gb = 0f, bb = 0f; for (int i = 0; i < 48; i += 3) { float r = b[i] - mr, g = b[i + 1] - mg, l = b[i + 2] - mb; rr += r * r; rg += r * g; rb += r * l; gg += g * g; gb += g * l; bb += l * l; }
			int c0, c1; uint bits = 0;
			if (rr + gg + bb < 4f) { c0 = c1 = To565(mr, mg, mb); }
			else
			{
				float x = rr + rg + rb, y = rg + gg + gb, z = rb + gb + bb; if (Math.Abs(x) + Math.Abs(y) + Math.Abs(z) < 1f) { x = rr >= gg && rr >= bb ? 1f : 0f; y = gg > rr && gg >= bb ? 1f : 0f; z = bb > rr && bb > gg ? 1f : 0f; }
				for (int k = 0; k < 4; k++) { float X = rr * x + rg * y + rb * z, Y = rg * x + gg * y + gb * z, Z = rb * x + gb * y + bb * z, m = Math.Max(Math.Abs(X), Math.Max(Math.Abs(Y), Math.Abs(Z))); if (m < 1e-6f) break; x = X / m; y = Y / m; z = Z / m; }
				float n = 1f / (x * x + y * y + z * z), lo = float.MaxValue, hi = float.MinValue; for (int i = 0; i < 48; i += 3) { float t = ((b[i] - mr) * x + (b[i + 1] - mg) * y + (b[i + 2] - mb) * z) * n; if (t < lo) lo = t; if (t > hi) hi = t; }
				float r0 = mr + x * hi, g0 = mg + y * hi, b0 = mb + z * hi, r1 = mr + x * lo, g1 = mg + y * lo, b1 = mb + z * lo; float inv = hi > lo ? 3f / (hi - lo) : 0f;
				// (the two ends moved once to where the sixteen steps they give fit best)
				float aa = 0f, ab = 0f, cc = 0f, ar = 0f, ag = 0f, al = 0f, br = 0f, bg = 0f, bl = 0f;
				for (int i = 0; i < 48; i += 3) { float t = ((b[i] - mr) * x + (b[i + 1] - mg) * y + (b[i + 2] - mb) * z) * n, u = (int)((t - lo) * inv + 0.5f) / 3f, v = 1f - u; aa += u * u; ab += u * v; cc += v * v; ar += u * b[i]; ag += u * b[i + 1]; al += u * b[i + 2]; br += v * b[i]; bg += v * b[i + 1]; bl += v * b[i + 2]; }
				float det = aa * cc - ab * ab; if (det > 1e-4f) { det = 1f / det; r0 = (ar * cc - br * ab) * det; g0 = (ag * cc - bg * ab) * det; b0 = (al * cc - bl * ab) * det; r1 = (br * aa - ar * ab) * det; g1 = (bg * aa - ag * ab) * det; b1 = (bl * aa - al * ab) * det; }
				c0 = To565(r0, g0, b0); c1 = To565(r1, g1, b1); if (c0 < c1) { int t = c0; c0 = c1; c1 = t; }
				if (c0 != c1)
				{
					int R0 = (c0 >> 11) * 255 / 31, G0 = (c0 >> 5 & 63) * 255 / 63, B0 = (c0 & 31) * 255 / 31, R1 = (c1 >> 11) * 255 / 31, G1 = (c1 >> 5 & 63) * 255 / 63, B1 = (c1 & 31) * 255 / 31;
					float dx = R0 - R1, dy = G0 - G1, dz = B0 - B1, k = 3f / (dx * dx + dy * dy + dz * dz);
					for (int i = 0; i < 16; i++) { int s = (int)(((b[i * 3] - R1) * dx + (b[i * 3 + 1] - G1) * dy + (b[i * 3 + 2] - B1) * dz) * k + 0.5f); uint step = s <= 0 ? 1u : s == 1 ? 3u : s == 2 ? 2u : 0u; bits |= step << (2 * i); }
				}
			}
			o[at] = (byte)c0; o[at + 1] = (byte)(c0 >> 8); o[at + 2] = (byte)c1; o[at + 3] = (byte)(c1 >> 8); o[at + 4] = (byte)bits; o[at + 5] = (byte)(bits >> 8); o[at + 6] = (byte)(bits >> 16); o[at + 7] = (byte)(bits >> 24);
		}
	}
}
