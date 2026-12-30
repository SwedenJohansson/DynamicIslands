using System;
using System.Collections.Generic;

namespace DynamicIslands.Editor
{
	/// <summary>What the screen shows when nobody touches it. Each moves by the time and draws the whole screen.</summary>
	public abstract class PcSaver
	{
		public static readonly string[] Names = { "Stars", "Aquarium", "Floating raft", "Ropes" };
		public static PcSaver Make(int which, Random r) { switch (which) { case 1: return new PcTankSaver(r); case 2: return new PcFloatSaver(r); case 3: return new PcRopeSaver(r); default: return new PcStars(r); } }
		public abstract void Move(float dt); public abstract void Draw(PcScreen g);

		protected static readonly int[] Backs = { 0xF08A24, 0x48D8E4, 0xF07CC0, 0xF8E23A, 0x3CC04A };
		/// <summary>A fish 60 x 24 dots, swimming to the right (1) or the left (-1).</summary>
		protected static void Fish(PcScreen g, int X, int Y, int dir, int c, int wag)
		{
			if (dir > 0) { g.Poly(c, 0x301008, X + 8, Y + 12, X - 4, Y + 2 + wag, X - 2, Y + 12, X - 4, Y + 22 + wag); g.Oval(X + 4, Y, 44, 24, c, 0x301008); g.Fill(X + 20, Y + 2, 5, 20, 0xFFFFFF); g.Oval(X + 35, Y + 6, 7, 7, 0xFFFFFF, 0); g.Fill(X + 38, Y + 9, 2, 2, 0); }
			else { g.Poly(c, 0x301008, X + 44, Y + 12, X + 56, Y + 2 + wag, X + 54, Y + 12, X + 56, Y + 22 + wag); g.Oval(X + 4, Y, 44, 24, c, 0x301008); g.Fill(X + 27, Y + 2, 5, 20, 0xFFFFFF); g.Oval(X + 10, Y + 6, 7, 7, 0xFFFFFF, 0); g.Fill(X + 12, Y + 9, 2, 2, 0); }
		}
	}

	/// <summary>The stars that come by, and now and then a fish that has lost its way.</summary>
	public sealed class PcStars : PcSaver
	{
		readonly Random r; readonly float[] x = new float[170], y = new float[170], z = new float[170]; float fx = -60, fy = 200, wait = 4, t; int dir = 1, kind;
		public PcStars(Random r) { this.r = r; for (int i = 0; i < x.Length; i++) { New(i); z[i] = .05f + (float)r.NextDouble(); } }
		void New(int i) { x[i] = (float)r.NextDouble() * 2 - 1; y[i] = (float)r.NextDouble() * 2 - 1; z[i] = 1.05f; }
		public override void Move(float dt)
		{
			t += dt; for (int i = 0; i < x.Length; i++) { z[i] -= dt * .22f; if (z[i] < .04f) New(i); }
			if (wait > 0) { wait -= dt; if (wait <= 0) { dir = r.Next(2) * 2 - 1; fx = dir > 0 ? -70 : PcOs.W + 10; fy = 80 + r.Next(280); kind = r.Next(3); } } else { fx += dir * dt * 85; if (fx < -90 || fx > PcOs.W + 30) wait = 5 + r.Next(7); }
		}
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, PcOs.W, PcOs.H, 0x04060F);
			for (int i = 0; i < x.Length; i++) { int a = (int)(PcOs.W / 2 + x[i] / z[i] * 210), b = (int)(PcOs.H / 2 + y[i] / z[i] * 160), s = z[i] < .22f ? 3 : z[i] < .5f ? 2 : 1, v = (int)Math.Max(70, Math.Min(255, 290 * (1.05f - z[i]))); g.Fill(a, b, s, s, v << 16 | v << 8 | Math.Min(255, v + 20)); }
			if (wait <= 0) Fish(g, (int)fx, (int)(fy + Math.Sin(t * 2) * 8), dir, Backs[kind], (int)Math.Round(Math.Sin(t * 9) * 3));
		}
	}

	/// <summary>A tank of fish with weed and bubbles; a crab walks along the bottom.</summary>
	public sealed class PcTankSaver : PcSaver
	{
		sealed class One { public float X, Y, V, T; public int C; }
		readonly Random r; readonly List<One> fish = new List<One>(), air = new List<One>(); float t, crab = 100, crabV = 26; uint[] ground;
		public PcTankSaver(Random r) { this.r = r; for (int i = 0; i < 9; i++) fish.Add(new One { X = r.Next(PcOs.W), Y = 40 + i * 40, V = (28 + r.Next(60)) * (r.Next(2) * 2 - 1), C = Backs[i % Backs.Length], T = (float)r.NextDouble() * 6 }); for (int i = 0; i < 26; i++) air.Add(new One { X = 60 + i % 3 * 250 + r.Next(14), Y = r.Next(PcOs.H), V = 40 + r.Next(30), C = 2 + r.Next(5), T = r.Next(6) }); }
		public override void Move(float dt)
		{
			t += dt; foreach (One f in fish) { f.X += f.V * dt; f.T += dt; if (f.X > PcOs.W + 60 && f.V > 0 || f.X < -80 && f.V < 0) { f.V = -f.V / Math.Abs(f.V) * (28 + r.Next(60)); f.Y = 30 + r.Next(350); f.C = Backs[r.Next(Backs.Length)]; } }
			foreach (One b in air) { b.Y -= b.V * dt; if (b.Y < -8) { b.Y = PcOs.H - 40; b.X = 60 + r.Next(3) * 250 + r.Next(14); } } crab += crabV * dt; if (crab < 20 || crab > PcOs.W - 60) crabV = -crabV;
		}
		public override void Draw(PcScreen g)
		{
			if (ground == null) { for (int y = 0; y < PcOs.H; y++) { int v = 150 - y * 110 / PcOs.H; g.Fill(0, y, PcOs.W, 1, 6 << 16 | v * 3 / 4 << 8 | v); } g.Oval(-60, 420, 420, 130, 0xC8AC6C); g.Oval(260, 432, 480, 130, 0xD8BC7C); var s = new Random(3); for (int i = 0; i < 120; i++) g.Fill(s.Next(PcOs.W), 452 + s.Next(28), 2, 1, 0x9C8450); ground = (uint[])g.Px.Clone(); }
			Buffer.BlockCopy(ground, 0, g.Px, 0, ground.Length * 4); for (int k = 0; k < 7; k++) { int x = 50 + k * 92; for (int j = 0; j < 14 + k * 5 % 9; j++) { int a = x + (int)(Math.Sin(t * 1.3 + j * .4 + k) * j * .7), y = 446 - j * 9; g.Oval(a, y, 7, 13, k % 2 == 0 ? 0x1E8A48 : 0x2EB45C); } }
			foreach (One b in air) g.Oval((int)(b.X + Math.Sin(b.Y * .05 + b.T) * 5), (int)b.Y, b.C + 2, b.C + 2, 0x3C9CC8, 0xBCE8F8); foreach (One f in fish) Fish(g, (int)f.X, (int)(f.Y + Math.Sin(f.T * 1.7) * 7), f.V > 0 ? 1 : -1, f.C, (int)Math.Round(Math.Sin(f.T * 8) * 3));
			int c = (int)crab, l = (int)(Math.Sin(t * 12) * 3); for (int i = 0; i < 3; i++) { g.Line(c + 4, 456, c - 6 + i * 3, 464 + (i % 2 == 0 ? l : -l) / 2, 0xA02818, 2); g.Line(c + 26, 456, c + 36 - i * 3, 464 + (i % 2 == 0 ? -l : l) / 2, 0xA02818, 2); } g.Oval(c, 446, 30, 16, 0xE0482C, 0x581008); g.Oval(c - 9, 438 + l / 2, 10, 9, 0xE0482C, 0x581008); g.Oval(c + 29, 438 - l / 2, 10, 9, 0xE0482C, 0x581008); g.Fill(c + 9, 441, 3, 6, 0); g.Fill(c + 18, 441, 3, 6, 0);
		}
	}

	/// <summary>The raft of the start screen drifts from edge to edge and changes its sail when it bumps.</summary>
	public sealed class PcFloatSaver : PcSaver
	{
		readonly Random r; float x = 200, y = 150, vx = 74, vy = 52; int c, corners; const int S = 128;
		public PcFloatSaver(Random r) { this.r = r; x = r.Next(PcOs.W - S); y = r.Next(PcOs.H - S - 14); }
		public override void Move(float dt)
		{
			x += vx * dt; y += vy * dt; bool a = x < 0 && vx < 0 || x > PcOs.W - S && vx > 0, b = y < 0 && vy < 0 || y > PcOs.H - S - 14 && vy > 0; if (a) vx = -vx; if (b) vy = -vy; if (a || b) c = (c + 1 + r.Next(Backs.Length - 1)) % Backs.Length;
			// (within a hand of a corner counts: it is what everyone waits for)
			if (a && (y < 6 || y > PcOs.H - S - 20) || b && (x < 6 || x > PcOs.W - S - 6)) corners++;
		}
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, PcOs.W, PcOs.H, 0x05070C); int X = (int)x, Y = (int)y; PcScreen s = PcArt.Icon("logo"); uint white = PcScreen.Dot(0xFFFFFF); for (int j = 0; j < 32; j++) for (int i = 0; i < 32; i++) { uint p = s.Px[j * 32 + i]; if (p != 0) { int red = (int)(p & 255), gr = (int)(p >> 8 & 255), bl = (int)(p >> 16 & 255); g.Fill(X + i * 4, Y + j * 4, 4, 4, p == white || red > 225 && gr > 215 ? Backs[c] : red << 16 | gr << 8 | bl); } }
			g.Middle(X, Y + S, S, PcOs.Name, Backs[c], true, 1); if (corners > 0) g.Right(PcOs.W - 6, PcOs.H - 12, "corners: " + corners, 0x303848);
		}
	}

	/// <summary>Four ropes that swing about each other.</summary>
	public sealed class PcRopeSaver : PcSaver
	{
		readonly float[] p = new float[16], v = new float[16]; readonly List<float[]> trail = new List<float[]>(); float t, step;
		public PcRopeSaver(Random r) { for (int i = 0; i < 8; i++) { p[i * 2] = r.Next(PcOs.W); p[i * 2 + 1] = r.Next(PcOs.H); v[i * 2] = (60 + r.Next(120)) * (r.Next(2) * 2 - 1); v[i * 2 + 1] = (60 + r.Next(100)) * (r.Next(2) * 2 - 1); } }
		public override void Move(float dt) { t += dt; for (int i = 0; i < 16; i++) { p[i] += v[i] * dt; int most = i % 2 == 0 ? PcOs.W : PcOs.H; if (p[i] < 0 && v[i] < 0 || p[i] > most && v[i] > 0) v[i] = -v[i]; } step += dt; if (step < .07f) return; step = 0; trail.Add((float[])p.Clone()); if (trail.Count > 16) trail.RemoveAt(0); }
		static int Hue(double h) { int a = (int)(127 + 120 * Math.Sin(h)), b = (int)(127 + 120 * Math.Sin(h + 2.1)), c = (int)(127 + 120 * Math.Sin(h + 4.2)); return a << 16 | b << 8 | c; }
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, PcOs.W, PcOs.H, 0x04060F); for (int n = 0; n < trail.Count; n++) for (int k = 0; k < 2; k++) { float[] q = trail[n]; int o = k * 8, c = Hue(t * .5 + n * .12 + k * 2.5), f = (n + 4) * 255 / 20; c = (c >> 16 & 255) * f / 255 << 16 | (c >> 8 & 255) * f / 255 << 8 | (c & 255) * f / 255; int lx = (int)q[o], ly = (int)q[o + 1]; for (int s = 1; s <= 18; s++) { float a = s / 18f, b = 1 - a; int x = (int)(b * b * b * q[o] + 3 * b * b * a * q[o + 2] + 3 * b * a * a * q[o + 4] + a * a * a * q[o + 6]), y = (int)(b * b * b * q[o + 1] + 3 * b * b * a * q[o + 3] + 3 * b * a * a * q[o + 5] + a * a * a * q[o + 7]); g.Line(lx, ly, x, y, c, 1); lx = x; ly = y; } }
		}
	}
}
