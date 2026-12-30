using System; using System.Collections.Generic; using System.Linq; using System.Numerics;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion; using static Sculpt.M;
namespace Sculpt {
/// <summary>The fifteen new fish (NewFish.cs), raw and grilled: what they share. A fish lies as Raft's own do: its nose to +z, its back to +y, thin along x, one long
/// (nose .42, end of the tail -.58, so the middle of the fist is at 0); the game makes it as many metres long as NewFish says. Fish2.cs has the fish themselves.</summary>
public static partial class Models {
  /// <summary>A fish being made.</summary>
  sealed class Swim {
    public Model M; public bool Done; float[] z, t, b, w; public float Stem, Nose; public Part Body, Fins;
    public Swim(string name, bool done, int tris, params float[] at) { Done = done; M = Thing(name + (done ? "Cooked" : ""), 0x2c3242); M.Low = .80f; M.Edge = .10f; M.Cavity = .34f; int n = at.Length / 4; z = new float[n]; t = new float[n]; b = new float[n]; w = new float[n];
      for (int i = 0; i < n; i++) { z[i] = at[4 * i]; t[i] = at[4 * i + 1]; b[i] = at[4 * i + 2]; w[i] = at[4 * i + 3]; } Stem = z[0]; Nose = z[n - 1]; Body = Piece(M, "body", .0078f, tris, null, .008f); Body.ColSoft = .0035f; Fins = Piece(M, "fins", .0056f, 800, null, .002f); Fins.Thin = true; Fins.ColSoft = .002f; }
    static float Curve(float[] z, float[] a, float Z) { int n = z.Length, i = 0; while (i < n - 2 && Z > z[i + 1]) i++; float h = z[i + 1] - z[i], s = Clamp01((Z - z[i]) / h); float Tan(int k) { if (k == 0) return (a[1] - a[0]) / (z[1] - z[0]); if (k == n - 1) return (a[k] - a[k - 1]) / (z[k] - z[k - 1]); return .5f * ((a[k + 1] - a[k]) / (z[k + 1] - z[k]) + (a[k] - a[k - 1]) / (z[k] - z[k - 1])); }
      float s2 = s * s, s3 = s2 * s; return (2 * s3 - 3 * s2 + 1) * a[i] + (s3 - 2 * s2 + s) * h * Tan(i) + (3 * s2 - 2 * s3) * a[i + 1] + (s3 - s2) * h * Tan(i + 1); }
    public float Top(float Z) => Curve(z, t, Math.Clamp(Z, Stem, Nose)); public float Low(float Z) => Curve(z, b, Math.Clamp(Z, Stem, Nose)); public float Wide(float Z) => MathF.Max(.004f, Curve(z, w, Math.Clamp(Z, Stem, Nose)));
    /// <summary>How high on its side: -1 the belly's edge, 1 the back's.</summary>
    public float H(V p) { float a = Top(p.Z), c = Low(p.Z); return (p.Y - (a + c) / 2) / MathF.Max(.005f, (a - c) / 2); }
    /// <summary>The skin at a place along it and a height -1..1 (x: how far out).</summary>
    public V Skin(float Z, float h) { float a = Top(Z), c = Low(Z); return v(Wide(Z) * MathF.Sqrt(MathF.Max(0, 1 - h * h)), (a + c) / 2 + h * (a - c) / 2, Z); }
    public float D(V p) { float Z = Math.Clamp(p.Z, Stem, Nose), a = Top(Z), c = Low(Z), e = Clamp01((Z - Nose + Blunt) / Blunt), ro = MathF.Sqrt(1.0004f - e * e), ry = MathF.Max(.0015f, (a - c) / 2 * ro), rx = MathF.Max(.0015f, Wide(Z) * ro), x = p.X, y = p.Y - (a + c) / 2, over = MathF.Abs(p.Z - Z); float k0 = MathF.Sqrt(x * x / (rx * rx) + y * y / (ry * ry)), k1 = MathF.Sqrt(x * x / (rx * rx * rx * rx) + y * y / (ry * ry * ry * ry)), d = k0 < 1e-3f ? -MathF.Min(rx, ry) : k0 * (k0 - 1) / k1;
      float up = y > 0 ? Top(Z + .004f) - Top(Z - .004f) : Low(Z + .004f) - Low(Z - .004f); up = up / .008f * Clamp01(MathF.Abs(y) / ry); d /= MathF.Sqrt(1 + up * up); return over > 0 ? (d > 0 ? MathF.Sqrt(d * d + over * over) : over) : d * .9f; }
    /// <summary>What the grill makes of a colour: browned, dark patches, the bars' marks across its sides; and where it was cut open first.</summary>
    public V Fried(V p, V c, bool fin = false) { if (!Done) return c; float l = Clamp01(c.X * .35f + c.Y * .45f + c.Z * .2f); V br = Mix(Hex(0x7a3f16), Hex(0xe0a048), Clamp01(l * 1.05f)); c = Mix(c, br, fin ? .82f : .74f); c = Mix(c, Hex(0x4a2410), .55f * Smooth(.08f, .5f, Fbm(p * 9 + v(4, 2, 7), 3))); if (fin) return Mix(c, Hex(0x2a140a), .45f * Smooth(-.1f, .4f, Noise(p * 14)));
      float h = H(p), on = Smooth(.95f, .75f, MathF.Abs(h)) * Smooth(Stem + .02f, Stem + .08f, p.Z) * Smooth(Nose - .03f, Nose - .08f, p.Z), s = (p.Z * .82f + p.Y * .58f) / .088f, m = MathF.Abs(s - MathF.Round(s)) * .088f; c = Mix(c, Hex(0x241008), .88f * on * Smooth(.0135f, .0085f, m + .003f * Noise(p * 40)));
      float g = Slash(p); c = Mix(c, Hex(0xffedc8), Smooth(.0105f, .0065f, g)); return Mix(c, Hex(0x8a4a1c), .6f * Smooth(.0045f, .0f, MathF.Abs(g - .0115f))); }
    /// <summary>How far back from its nose the head is rounded.</summary>
    public float Blunt = .022f; public float SlashFrom = -.20f, SlashTo = .10f; public int Slashes = 3;
    /// <summary>How far from the nearest cut in its side.</summary>
    float Slash(V p) { float best = 9, mid; for (int i = 0; i < Slashes; i++) { float Z = Slashes == 1 ? (SlashFrom + SlashTo) / 2 : Lerp(SlashFrom, SlashTo, i / (Slashes - 1f)); mid = (Top(Z) + Low(Z)) / 2; float hh = (Top(Z) - Low(Z)) * .27f, y = p.Y - mid - .1f * hh, x = p.Z - Z + y * .42f; float o = MathF.Max(0, MathF.Abs(y) - hh); best = MathF.Min(best, MathF.Sqrt(x * x * .85f + o * o)); } return best; }
    /// <summary>The body with its paint: back, side and belly, then its own marks (place, height -1..1, colour).</summary>
    public Swim Coat(int back, int side, int belly, float gloss, Func<V, float, V, V> marks = null, float gill = .235f, float from = .10f, float to = .55f, float low = -.35f) {
      V bk = Hex(back), sd = Hex(side), be = Hex(belly); Body.With(new Paint(side, side, Done ? .55f : gloss, 0, 4) { Pattern = (p, n, c) => { float h = H(p), q = h + .07f * Noise(p * v(9, 9, 14)); c = Mix(be, sd, Smooth(low - .35f, low + .1f, q)); c = Mix(c, bk, Smooth(from, to, q)); if (marks != null) c = marks(p, h, c);
        float u = p.Z - gill + .075f * h * h - .01f, ga = Smooth(.95f, .7f, MathF.Abs(h)); c = Mix(c, c * .52f, .85f * ga * Smooth(.0075f, .0025f, MathF.Abs(u))); c = Mix(c, Mix(c, V.One, .25f), .5f * ga * Smooth(.004f, .012f, u) * Smooth(.035f, .015f, u)); u = p.Z - gill - .052f + .10f * h * h; c = Mix(c, c * .7f, .6f * Smooth(.6f, .4f, MathF.Abs(h)) * Smooth(.0055f, .0015f, MathF.Abs(u))); return Fried(p, c); } });
      Body.Add(new Own(v(0, 0, (Stem + Nose) / 2), (Nose - Stem) / 2 + .03f, D)); Body.Fine = p => { float h = H(p), u = p.Z - gill + .075f * h * h - .01f, g = -.0045f * Smooth(.006f, .001f, MathF.Abs(u)) * Smooth(.95f, .7f, MathF.Abs(h)); if (Done) g -= .0045f * Smooth(.0105f, .003f, Slash(p)); return g; }; return this; }
    /// <summary>The mouth: a dark cut from the nose back; tilt in degrees (down at its corner).</summary>
    public Swim Mouth(float y, float deep, float tilt = 0, float gap = .0045f) { V at = v(0, y, Nose + .012f); Q q = Eul(-tilt, 0, 0); Body.With(new Paint(0x2a1416, 0x3a1c1c, .3f)).Blend(.002f); Body.Add(new Box(at + Rot(q, v(0, 0, -deep / 2 - .006f)), v(.09f, gap, deep / 2 + .006f), q, .003f), true); return this; }
    /// <summary>Its eyes: a ring of colour round a dark middle; grilled they are white.</summary>
    public Swim Eyes(float Z, float h, float r, int iris, bool oneSide = false) { V e = Skin(Z, h); foreach (int s in new[] { 1, -1 }) { if (oneSide && s < 0) break; V o = v(e.X * s, e.Y, e.Z); Body.Blend(.0035f).With(new Paint(0x1c1a20, 0x26222a, .4f) { Pattern = (p, n, c) => Done ? Hex(0x5a3018) : c }).Ball(o - v(s * r * .30f, 0, 0), v(r * .62f, r * 1.20f, r * 1.20f));
        Body.Blend(.0015f).With(new Paint(iris, iris, .92f) { Pattern = (p, n, c) => { float d = MathF.Sqrt((p.Y - o.Y) * (p.Y - o.Y) + (p.Z - o.Z) * (p.Z - o.Z)) / r; if (Done) return Mix(Hex(0xf6efdc), Hex(0xb8a890), Smooth(.52f, .40f, d)); c = Mix(c, Mix(c, V.One, .5f), .5f * Smooth(.0f, .6f, (p.Y - o.Y) / r)); return Mix(c, Hex(0x07070c), Smooth(.60f, .50f, d)); } }).Ball(o - v(s * r * .12f, 0, 0), v(r * .62f, r, r)); } return this; }
    /// <summary>A fin's paint: rays that run along a direction (z, y), darker at its root.</summary>
    public Paint Web(int a, int ray, float rz, float ry, float many = 250, int edge = -1, Func<V, float> rim = null, float much = .55f) { V A = Hex(a), R = Hex(ray); float l = MathF.Sqrt(rz * rz + ry * ry); rz /= l; ry /= l; return new Paint(a, a, .45f) { Pattern = (p, n, c) => { float s = MathF.Sin((p.Z * -ry + p.Y * rz) * many + .6f * Noise(p * 12)); c = Mix(A, R, much * Smooth(-.1f, .75f, s)); if (edge >= 0 && rim != null) c = Mix(c, Hex(edge), Clamp01(rim(p))); return Fried(p, c, true); } }; }
    /// <summary>A flat fin upright in the middle: its outline as (z, y) pairs.</summary>
    public Slab Fin(Paint p, float half, int round, params float[] zy) { Fins.With(p).Blend(.0015f); var o = Poly.Of(zy); var s = Fins.Plate(V.Zero, Eul(0, -90, 0), round > 0 ? Poly.Round(o, round) : o, half, .0022f); return s; }
    /// <summary>A pair of fins on its sides: from where, how far it stands off (degrees) and how much it hangs, its outline from the root back (-z) and up.</summary>
    public Part Pair(string name, Paint p, float Z, float h, float off, float hang, int tris, float half, params float[] zy) { V at = Skin(Z, h); at.X -= .006f; var f = Piece(M, name, .0056f, tris, p, .0015f); f.Sym(); f.Thin = true; f.ColSoft = .002f; var s = f.Plate(at, Eul(0, 0, hang) * Eul(0, -90 - off, 0), Poly.Round(Poly.Of(zy), 4), half, .0022f); return f; }
  }
  /// <summary>Scales: how near its edge a place on one is, 0 to 1 (size: one scale's length).</summary>
  static float Scale(V p, float size) { float a = p.Z / size, y = p.Y / (size * .62f); float row = MathF.Floor(y), fy = y - row - .5f; a += (((int)row & 1) == 0 ? .5f : 0) - 1.1f * fy * fy; float f = a - MathF.Floor(a); return Smooth(.20f, .02f, f) * Smooth(.5f, .36f, MathF.Abs(fy)); }
  static float Dots(V p, float scale, float r, float seed = 0) { V q = Cell(v(seed, p.Y * scale, p.Z * scale)); return Smooth(r, r * .7f, q.X); }
}
}
