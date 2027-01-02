// Sculpting with smooth blended shapes (signed distances): shapes are put together per part, each on a bone, in one paint.
using System; using System.Collections.Generic; using System.Linq; using System.Numerics; using System.Threading.Tasks;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion;
namespace Sculpt {
public static class M {
  public const float Pi = MathF.PI;
  public static V v(float x, float y, float z) => new V(x, y, z);
  public static float Clamp01(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
  public static float Lerp(float a, float b, float t) => a + (b - a) * t;
  public static V Lerp(V a, V b, float t) => a + (b - a) * t;
  public static float Smooth(float a, float b, float x) { float t = Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
  public static float SMin(float a, float b, float k) { if (k <= 0) return MathF.Min(a, b); float h = MathF.Max(k - MathF.Abs(a - b), 0) / k; return MathF.Min(a, b) - h * h * k * .25f; }
  public static float SMax(float a, float b, float k) => -SMin(-a, -b, k);
  /// <summary>Degrees, as Unity's Quaternion.Euler (z, then x, then y).</summary>
  public static Q Eul(float x, float y, float z) { float r = Pi / 180; return Q.CreateFromAxisAngle(V.UnitY, y * r) * Q.CreateFromAxisAngle(V.UnitX, x * r) * Q.CreateFromAxisAngle(V.UnitZ, z * r); }
  public static V Rot(Q q, V p) => V.Transform(p, q);
  /// <summary>The turn that brings +y to a direction.</summary>
  public static Q Up(V dir) { dir = V.Normalize(dir); float d = V.Dot(V.UnitY, dir); if (d > .99999f) return Q.Identity; if (d < -.99999f) return Q.CreateFromAxisAngle(V.UnitX, Pi); V a = V.Normalize(V.Cross(V.UnitY, dir)); return Q.CreateFromAxisAngle(a, MathF.Acos(d)); }
  /// <summary>The turn that brings +z to a direction with up near y.</summary>
  public static Q Look(V f, V up) { f = V.Normalize(f); V r = V.Normalize(V.Cross(up, f)); V u = V.Cross(f, r); var m = new Matrix4x4(r.X, r.Y, r.Z, 0, u.X, u.Y, u.Z, 0, f.X, f.Y, f.Z, 0, 0, 0, 0, 1); return Q.CreateFromRotationMatrix(m); }
  static uint H(int x, int y, int z) { uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483647u; h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; h *= 2246822519u; return h ^ (h >> 13); }
  public static float Hash(int x, int y, int z) => (H(x, y, z) & 0xffffff) / 16777215f;
  /// <summary>Smooth noise, -1..1.</summary>
  public static float Noise(V p) {
    int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z); float fx = p.X - x, fy = p.Y - y, fz = p.Z - z;
    fx = fx * fx * fx * (fx * (fx * 6 - 15) + 10); fy = fy * fy * fy * (fy * (fy * 6 - 15) + 10); fz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
    float a = Lerp(Lerp(Hash(x, y, z), Hash(x + 1, y, z), fx), Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx), fy);
    float b = Lerp(Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx), Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx), fy);
    return (Lerp(a, b, fz) - .5f) * 2; }
  public static float Fbm(V p, int o = 4) { float s = 0, a = .5f; for (int i = 0; i < o; i++) { s += a * Noise(p); p = p * 2.03f + new V(17.1f, 3.7f, 9.2f); a *= .5f; } return s; }
  public static float Ridge(V p, int o = 4) { float s = 0, a = .5f; for (int i = 0; i < o; i++) { s += a * (1 - MathF.Abs(Noise(p)) * 2); p = p * 2.03f + new V(17.1f, 3.7f, 9.2f); a *= .5f; } return s; }
  /// <summary>Cells: distance to the nearest point (x), to the second (y), the cell's own number 0..1 (z).</summary>
  public static V Cell(V p) {
    int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z); float a = 9, b = 9, id = 0;
    for (int k = -1; k <= 1; k++) for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { int X = x + i, Y = y + j, Z = z + k; var q = new V(X + Hash(X, Y, Z), Y + Hash(X + 71, Y, Z), Z + Hash(X, Y + 113, Z)); float d = (q - p).LengthSquared(); if (d < a) { b = a; a = d; id = Hash(X, Y, Z + 57); } else if (d < b) b = d; }
    return new V(MathF.Sqrt(a), MathF.Sqrt(b), id); }
  public static V Hex(int c) => new V(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f);
  public static V Hsv(V c, float dh, float s, float val) { // hue shift (turns), saturation and value times
    float mx = MathF.Max(c.X, MathF.Max(c.Y, c.Z)), mn = MathF.Min(c.X, MathF.Min(c.Y, c.Z)), d = mx - mn, h = 0; if (d > 1e-6f) h = mx == c.X ? ((c.Y - c.Z) / d + 6) % 6 : mx == c.Y ? (c.Z - c.X) / d + 2 : (c.X - c.Y) / d + 4;
    h = (h / 6 + dh + 2) % 1 * 6; float S = Clamp01(mx > 0 ? d / mx * s : 0), W = mx * val, C = W * S, X = C * (1 - MathF.Abs(h % 2 - 1)), m = W - C; V r = h < 1 ? new V(C, X, 0) : h < 2 ? new V(X, C, 0) : h < 3 ? new V(0, C, X) : h < 4 ? new V(0, X, C) : h < 5 ? new V(X, 0, C) : new V(C, 0, X); return r + new V(m); }
}
/// <summary>A paint: two colours mixed by noise, gloss, metal, glow, and an own pattern on top.</summary>
public class Paint { public V A, B; public float Gloss = .25f, Metal, Glow, Scale = 3, Mix = 1; public Func<V, V, V, V> Pattern; // (point, normal, colour) -> colour
  public Func<V, V, float> GlowAt; /// <summary>A ghost's: how see-through it is here, 0 to 1 (kept where the metal is: ghosts have none).</summary>
  public Func<V, V, float> FadeAt;
  public Paint(int a, int b, float gloss = .25f, float metal = 0, float scale = 3) { A = M.Hex(a); B = M.Hex(b); Gloss = gloss; Metal = metal; Scale = scale; } }
public abstract class Prim { /// <summary>Half its real size along x, y and z, where that is less than the ball round it (used by a Model that is Tight).</summary>
  public V? Ext;
  public string Bone; public int BoneI; public Paint P; public float K; public bool Cut; public V C; public float R; public Q Inv = Q.Identity; public string[] Bones; public int[] BonesI;
  public abstract float D(V p);
  /// <summary>Place along the shape, 0..1 (a tube's bones).</summary>
  public virtual float Along(V p) => 0;
}
public class Ell : Prim { V r, r2, c; float mn; public Ell(V c, V r, Q q) { C = c; this.c = c; this.r = r; r2 = r * r; mn = MathF.Min(r.X, MathF.Min(r.Y, r.Z)); R = MathF.Max(r.X, MathF.Max(r.Y, r.Z)); Inv = Q.Inverse(q); }
  public override float D(V p) { p = M.Rot(Inv, p - c); float k0 = (p / r).Length(), k1 = (p / r2).Length(); return k0 < 1e-3f ? -mn : k0 * (k0 - 1) / k1; } }
public class Cone : Prim { V a, ba; float r1, r2, l2, rr, a2, il2; public V A0, B0; public Cone(V a, V b, float r1, float r2) { this.a = a; A0 = a; B0 = b; ba = b - a; this.r1 = r1; this.r2 = r2; l2 = V.Dot(ba, ba); rr = r1 - r2; a2 = l2 - rr * rr; il2 = 1 / l2; C = (a + b) / 2; R = ba.Length() / 2 + MathF.Max(r1, r2); Ext = V.Abs(ba) / 2 + new V(MathF.Max(r1, r2)); }
  public override float D(V p) { V pa = p - a; float y = V.Dot(pa, ba), z = y - l2; V q = pa * l2 - ba * y; float x2 = V.Dot(q, q), y2 = y * y * l2, z2 = z * z * l2, k = MathF.Sign(rr) * rr * rr * x2;
    if (MathF.Sign(z) * a2 * z2 > k) return MathF.Sqrt(x2 + z2) * il2 - r2; if (MathF.Sign(y) * a2 * y2 < k) return MathF.Sqrt(x2 + y2) * il2 - r1; return (MathF.Sqrt(x2 * a2 * il2) + y * rr) * il2 - r1; }
  public override float Along(V p) => M.Clamp01(V.Dot(p - a, ba) * il2); }
public class Box : Prim { V h, c; float r; public float TaperX, TaperZ, Bend; public Box(V c, V h, Q q, float r) { C = c; this.c = c; this.h = h - new V(r); this.r = r; R = h.Length() * 1.3f; Inv = Q.Inverse(q); Ext = V.Abs(M.Rot(q, V.UnitX)) * h.X + V.Abs(M.Rot(q, V.UnitY)) * h.Y + V.Abs(M.Rot(q, V.UnitZ)) * h.Z; }
  public override float D(V p) { p = M.Rot(Inv, p - c); float s = 1; if (Bend != 0) p.Y += Bend * p.X * p.X; if (TaperX != 0 || TaperZ != 0) { float t = Math.Clamp(p.Y / (h.Y + r), -1.15f, 1.15f); float sx = 1 + TaperX * t, sz = 1 + TaperZ * t; p.X /= sx; p.Z /= sz; s = MathF.Min(1, MathF.Min(sx, sz)); } V q = V.Abs(p) - h; return (V.Max(q, V.Zero).Length() + MathF.Min(MathF.Max(q.X, MathF.Max(q.Y, q.Z)), 0) - r) * s; } }
public class Torus : Prim { V c; float a, b; public float Flat = 1; public Torus(V c, Q q, float a, float b) { C = c; this.c = c; this.a = a; this.b = b; R = a + b; Inv = Q.Inverse(q); }
  public override float D(V p) { p = M.Rot(Inv, p - c); float x = MathF.Sqrt(p.X * p.X + p.Z * p.Z) - a; return MathF.Sqrt(x * x + p.Y * p.Y) - b; } }
public class Cyl : Prim { V c; float r, h, e; public Cyl(V a, V b, float r, float e) { c = (a + b) / 2; C = c; h = (b - a).Length() / 2 - e; this.r = r - e; this.e = e; R = MathF.Sqrt((h + e) * (h + e) + r * r); Inv = Q.Inverse(M.Up(b - a)); Ext = V.Abs(b - a) / 2 + new V(r); }
  public override float D(V p) { p = M.Rot(Inv, p - c); float x = MathF.Sqrt(p.X * p.X + p.Z * p.Z) - r, y = MathF.Abs(p.Y) - h; float ox = MathF.Max(x, 0), oy = MathF.Max(y, 0); return MathF.Min(MathF.Max(x, y), 0) + MathF.Sqrt(ox * ox + oy * oy) - e; } }
/// <summary>A bent tube through points with a radius at each; Flat squeezes it along an axis.</summary>
public class Tube : Prim { V[] p; float[] r; float[] ts; V axis; float flat = 1; V ctr; public Tube(V[] pts, float[] rad, int per = 6, V axis = default, float flat = 1) {
    int n = pts.Length; var P = new List<V>(); var Rr = new List<float>(); for (int i = 0; i < n - 1; i++) { V a = pts[Math.Max(0, i - 1)], b = pts[i], c = pts[i + 1], d = pts[Math.Min(n - 1, i + 2)]; if (i == 0) a = b * 2 - c; if (i == n - 2) d = c * 2 - b; for (int k = 0; k < per; k++) { float t = k / (float)per, t2 = t * t, t3 = t2 * t; P.Add(.5f * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3)); float u = t * t * (3 - 2 * t); Rr.Add(M.Lerp(rad[i], rad[i + 1], (t + u) / 2)); } }
    P.Add(pts[n - 1]); Rr.Add(rad[n - 1]); p = P.ToArray(); r = Rr.ToArray(); this.flat = flat; V mn = p[0], mx = p[0]; foreach (var q in p) { mn = V.Min(mn, q); mx = V.Max(mx, q); } ctr = (mn + mx) / 2; C = ctr; if (flat != 1) { this.axis = V.Normalize(axis); for (int i = 0; i < p.Length; i++) p[i] += this.axis * (V.Dot(p[i] - ctr, this.axis) * (1 / flat - 1)); }
    R = (mx - mn).Length() / 2 + r.Max(); Ext = (mx - mn) / 2 + new V(r.Max()); }
  public override float D(V q) => Near(q, out _);
  float Near(V q, out float at) { if (flat != 1) q += axis * (V.Dot(q - ctr, axis) * (1 / flat - 1)); float best = 1e9f; at = 0; int n = p.Length - 1; for (int i = 0; i < n; i++) { V ba = p[i + 1] - p[i], pa = q - p[i]; float h = M.Clamp01(V.Dot(pa, ba) / V.Dot(ba, ba)); float d = (pa - ba * h).Length() - (r[i] + (r[i + 1] - r[i]) * h); if (d < best) { best = d; at = (i + h) / n; } } return best * (flat < 1 ? flat : 1); }
  public override float Along(V q) { Near(q, out float a); return a; }
  /// <summary>The point on the tube's skin at t, toward a direction (k: how far out, 1 = on the skin).</summary>
  public V Skin(float t, V dir, float k = 1) { float s = M.Clamp01(t) * (p.Length - 1); int i = Math.Min((int)s, p.Length - 2); V ax = V.Normalize(p[i + 1] - p[i]); dir -= ax * V.Dot(dir, ax); return V.Lerp(p[i], p[i + 1], s - i) + V.Normalize(dir) * M.Lerp(r[i], r[i + 1], s - i) * k; }
  public V At(float t) { float s = M.Clamp01(t) * (p.Length - 1); int i = Math.Min((int)s, p.Length - 2); return V.Lerp(p[i], p[i + 1], s - i); } }
public static class Poly {
  /// <summary>Signed distance to a closed outline.</summary>
  public static float D(Vector2[] v, float x, float y) { int n = v.Length; float dx = x - v[0].X, dy = y - v[0].Y, d = dx * dx + dy * dy, s = 1; for (int i = 0, j = n - 1; i < n; j = i, i++) { float ex = v[j].X - v[i].X, ey = v[j].Y - v[i].Y, wx = x - v[i].X, wy = y - v[i].Y; float l = ex * ex + ey * ey; float t = l < 1e-12f ? 0 : M.Clamp01((wx * ex + wy * ey) / l); float bx = wx - ex * t, by = wy - ey * t; d = MathF.Min(d, bx * bx + by * by); bool a = y >= v[i].Y, b = y < v[j].Y, c = ex * wy > ey * wx; if ((a && b && c) || (!a && !b && !c)) s = -s; } return s * MathF.Sqrt(d); }
  /// <summary>A smooth closed outline through points.</summary>
  public static Vector2[] Round(Vector2[] p, int per = 5) { int n = p.Length; var r = new List<Vector2>(); for (int i = 0; i < n; i++) { Vector2 a = p[(i + n - 1) % n], b = p[i], c = p[(i + 1) % n], d = p[(i + 2) % n]; for (int k = 0; k < per; k++) { float t = k / (float)per, t2 = t * t, t3 = t2 * t; r.Add(.5f * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3)); } } return r.ToArray(); }
  public static Vector2[] Of(params float[] xy) { var r = new Vector2[xy.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[2 * i], xy[2 * i + 1]); return r; } }
/// <summary>A profile (r, y pairs) turned round the y axis.</summary>
public class Lathe : Prim { Vector2[] v; V c; float e; public Lathe(V c, Q q, Vector2[] prof, float e) { this.c = c; this.e = e; Inv = Q.Inverse(q); v = prof; float m = 0; foreach (var a in prof) m = MathF.Max(m, a.Length()); C = c; R = m + e; }
  public override float D(V p) { p = M.Rot(Inv, p - c); return Poly.D(v, MathF.Sqrt(p.X * p.X + p.Z * p.Z), p.Y) - e; } }
/// <summary>An outline in x, y with a thickness along z; Bow bends it back over x or y.</summary>
public class Slab : Prim { Vector2[] v; V c; float h, e; public float BowX, BowY, Thin; float mx; public Slab(V c, Q q, Vector2[] outline, float half, float e) { this.c = c; this.e = e; h = half - e; v = outline; Inv = Q.Inverse(q); foreach (var a in outline) mx = MathF.Max(mx, a.Length()); C = c; R = mx * 1.25f + half; }
  public override float D(V p) { p = M.Rot(Inv, p - c); if (BowX != 0) p.Z += BowX * p.X * p.X; if (BowY != 0) p.Z += BowY * p.Y * p.Y; float d = Poly.D(v, p.X, p.Y) + e, hh = h; if (Thin > 0) hh = h * M.Clamp01(.15f + -d / Thin); float z = MathF.Abs(p.Z) - hh; float ox = MathF.Max(d, 0), oz = MathF.Max(z, 0); float r = MathF.Min(MathF.Max(d, z), 0) + MathF.Sqrt(ox * ox + oz * oz) - e; return (BowX != 0 || BowY != 0) ? r * .8f : r; } }
/// <summary>A stone: flat faces cut in random directions, their edges worn by e.</summary>
public class Boulder : Prim { V c, r; V[] n; float[] o; float e, mn; public Boulder(V c, V r, Q q, int seed, int faces = 15, float e = .05f) { C = c; this.c = c; this.r = r; this.e = e; Inv = Q.Inverse(q); mn = MathF.Min(r.X, MathF.Min(r.Y, r.Z)); R = MathF.Max(r.X, MathF.Max(r.Y, r.Z)) * 1.12f; var g = new Random(seed); n = new V[faces]; o = new float[faces]; float ph = (float)g.NextDouble() * 6; for (int i = 0; i < faces; i++) { float y = 1 - 2 * (i + .5f) / faces, a = i * 2.39996f + ph, s = MathF.Sqrt(1 - y * y); n[i] = V.Normalize(new V(s * MathF.Cos(a), y, s * MathF.Sin(a)) + new V((float)g.NextDouble() - .5f, (float)g.NextDouble() - .5f, (float)g.NextDouble() - .5f) * .55f); o[i] = .80f + .17f * (float)g.NextDouble(); } }
  public override float D(V p) { p = M.Rot(Inv, p - c) / r; float d = (p.Length() - 1.02f); float k = e / mn; for (int i = 0; i < n.Length; i++) d = M.SMax(d, V.Dot(p, n[i]) - o[i], k); return d * mn; } }
/// <summary>A hewn block: six tilted sides (taper: how much wider the lower end is), its corners and edges knocked off.</summary>
public class Hewn : Prim { V[] n = new V[26]; float[] o = new float[26]; int m; V c; float e; public Hewn(V c, V h, Q q, int seed, float taper = 0, float e = .012f, float chip = .16f) { C = c; this.c = c; this.e = e; Inv = Q.Inverse(q); R = h.Length() * (1.05f + MathF.Abs(taper)); var g = new Random(seed); float J(float a) => ((float)g.NextDouble() * 2 - 1) * a;
    void Cut(V d, V at) { d = V.Normalize(d); n[m] = d; o[m++] = V.Dot(d, at); }
    for (int a = 0; a < 3; a++) foreach (int s in new[] { -1, 1 }) { V d = new V(J(.10f), J(.10f), J(.10f)), at = V.Zero; if (a == 0) { d.X = s; d.Y += taper; at.X = s * h.X; } else if (a == 1) { d.Y = s; at.Y = s * h.Y; } else { d.Z = s; d.Y += taper; at.Z = s * h.Z; } Cut(d, at); }
    foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) { V k = new V(x * h.X * (1 - y * taper * h.Y / h.X), y * h.Y, z * h.Z * (1 - y * taper * h.Y / h.Z)); V d = new V(x * (1 + J(.4f)) / h.X, y * (1 + J(.4f)) / h.Y, z * (1 + J(.4f)) / h.Z); Cut(d, k * (1 - chip * (.55f + .9f * (float)g.NextDouble()))); }
    foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Cut(new V(x * (1 + J(.35f)), taper, z * (1 + J(.35f))), new V(x * h.X, 0, z * h.Z) * (1 - .5f * chip * (.6f + (float)g.NextDouble()))); 
    foreach (int y in new[] { -1, 1 }) for (int i = 0; i < 2; i++) { int x = i * 2 - 1; Cut(new V(x * (1 + J(.3f)) / h.X, y * (1 + J(.3f)) / h.Y, J(.2f)), new V(x * h.X * (1 - y * taper * h.Y / h.X), y * h.Y, 0) * (1 - .55f * chip * (.5f + (float)g.NextDouble()))); Cut(new V(J(.2f), y * (1 + J(.3f)) / h.Y, x * (1 + J(.3f)) / h.Z), new V(0, y * h.Y, x * h.Z * (1 - y * taper * h.Y / h.Z)) * (1 - .55f * chip * (.5f + (float)g.NextDouble()))); } }
  public override float D(V p) { p = M.Rot(Inv, p - c); float d = -9; for (int i = 0; i < m; i++) d = M.SMax(d, V.Dot(p, n[i]) - o[i], e); return d; } }
/// <summary>A six-sided crystal from a to its point at b.</summary>
public class Crystal : Prim { V a; float l, r; public Crystal(V a, V b, float r, float turn = 0) { this.a = a; l = (b - a).Length(); this.r = r; Inv = Q.Inverse(M.Up(b - a) * M.Eul(0, turn, 0)); C = (a + b) / 2; R = l / 2 + r * 1.2f; }
  public override float D(V p) { p = M.Rot(Inv, p - a); float d = -p.Y; for (int i = 0; i < 6; i++) { float t = i * M.Pi / 3, q = p.X * MathF.Cos(t) + p.Z * MathF.Sin(t); float w = r * (.86f + .14f * M.Hash(i, 3, 7)); d = MathF.Max(d, (q - w) * .995f + p.Y * .10f * w / r); float tip = r / (l * (.34f + .22f * M.Hash(i, 5, 1))); d = MathF.Max(d, (q + (p.Y - l) * tip) / MathF.Sqrt(1 + tip * tip)); } return d; } }
/// <summary>A standing column with an oval section whose middle (z) and radius run smoothly through the given heights.</summary>
public class Column : Prim { float[] y, z, r; float fx; public Column(float[] y, float[] z, float[] r, float fx) { this.y = y; this.z = z; this.r = r; this.fx = fx; C = new V(0, (y[0] + y[^1]) / 2, z.Average()); R = (y[^1] - y[0]) / 2 + r.Max() * 1.3f; }
  float At(float[] a, float Y) { int n = y.Length, i = 0; while (i < n - 2 && Y > y[i + 1]) i++; float t = M.Clamp01((Y - y[i]) / (y[i + 1] - y[i])), p0 = a[Math.Max(0, i - 1)], p1 = a[i], p2 = a[i + 1], p3 = a[Math.Min(n - 1, i + 2)]; return .5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t); }
  public override float D(V p) { float Y = Math.Clamp(p.Y, y[0], y[^1]), rr = At(r, Y), dz = p.Z - At(z, Y), dx = p.X / fx, over = MathF.Abs(p.Y - Y); float d = (MathF.Sqrt(dx * dx + dz * dz) - rr) * .82f; return over > 0 ? MathF.Max(d, 0) + over + MathF.Min(d, 0) * .2f : d; }
  public override float Along(V p) => M.Clamp01((p.Y - y[0]) / (y[^1] - y[0])); }
/// <summary>Any distance function of one's own.</summary>
public class Own : Prim { Func<V, float> f; public Own(V c, float r, Func<V, float> f) { C = c; R = r; this.f = f; } public override float D(V p) => f(p); }

/// <summary>A copy of a part: mirrored (x), turned about a point and moved, its bones renamed.</summary>
public class Copy { public bool Mirror; public Q Turn = Q.Identity; public V Move; public float Scale = 1; public Func<string, string> Bone = b => b;
  public V To(V p) { if (Mirror) p.X = -p.X; return M.Rot(Turn, p * Scale) + Move; } public V Dir(V n) { if (Mirror) n.X = -n.X; return M.Rot(Turn, n); } public V Back(V p) { p = M.Rot(Q.Inverse(Turn), p - Move) / Scale; if (Mirror) p.X = -p.X; return p; } }

public class Part {
  /// <summary>Shown only now and then (a net's armour): it throws no shade on the rest.</summary>
  public bool Apart; public string Name; public List<Prim> L = new List<Prim>(); public float Voxel = .02f; public int Tris = 1000; public float SkinSoft = .03f, ColSoft = .006f, Texels = 1; public bool Original = true;
  public Func<V, float> Bump, Fine; public Func<V, (string, float)[]> SkinBy; public Func<V, float> Care; public float Span; public List<Copy> Copies = new List<Copy>(); public Model Of;
  string bone; Paint paint; float k = .02f; string[] bones;
  public Part On(string b) { bone = b; bones = null; return this; } public Part Along(params string[] b) { bones = b; bone = b[0]; return this; } public Part With(Paint p) { paint = p; return this; } public Part Blend(float b) { k = b; return this; }
  public T Add<T>(T p, bool cut = false) where T : Prim { p.Bone = bone; p.Bones = bones; p.P = paint; p.K = k; p.Cut = cut; L.Add(p); return p; }
  public Ell Ball(V c, V r, Q? q = null) => Add(new Ell(c, r, q ?? Q.Identity)); public Ell Ball(V c, float r) => Add(new Ell(c, new V(r), Q.Identity));
  public Cone Limb(V a, V b, float r1, float r2) => Add(new Cone(a, b, r1, r2)); public Box Block(V c, V h, Q? q = null, float e = .01f) => Add(new Box(c, h, q ?? Q.Identity, e));
  public Tube Pipe(V[] p, float[] r, int per = 6, V axis = default, float flat = 1) => Add(new Tube(p, r, per, axis, flat)); public Torus Ring(V c, Q q, float a, float b) => Add(new Torus(c, q, a, b)); public Cyl Rod(V a, V b, float r, float e = .005f) => Add(new Cyl(a, b, r, e));
  public Lathe Turned(V c, Q q, Vector2[] prof, float e = .004f) => Add(new Lathe(c, q, prof, e)); public Slab Plate(V c, Q q, Vector2[] o, float half, float e = .004f) => Add(new Slab(c, q, o, half, e));
  public Part Sym(Func<string, string> bone = null) { Copies.Add(new Copy { Mirror = true, Bone = bone ?? (b => b.EndsWith("L") ? b.Substring(0, b.Length - 1) + "R" : b.Contains("L_") ? b.Replace("L_", "R_") : b) }); return this; }
  public V Mn, Mx; /// <summary>Where a long thin part is, at most (its shapes only know a ball round them: a cube of space for a snake).</summary>
  public V? Lo, Hi; /// <summary>A thin skin (a fin): lit as the flat side it is, not as the sharp edge its rim would be.</summary>
  public bool Thin;
  public void Ready() { Mn = new V(1e9f); Mx = new V(-1e9f); foreach (var p in L) { if (p.Cut) continue; V e = Of.Tight && p.Ext.HasValue ? p.Ext.Value + new V(Of.Slack) : new V(p.R); Mn = V.Min(Mn, p.C - e); Mx = V.Max(Mx, p.C + e); } if (Lo.HasValue) Mn = V.Max(Mn, Lo.Value); if (Hi.HasValue) Mx = V.Min(Mx, Hi.Value); foreach (var p in L) { p.BoneI = Of.JointI(p.Bone); if (p.Bones != null) p.BonesI = p.Bones.Select(Of.JointI).ToArray(); } }
  public float Raw(V p) { float d = 1e9f; var l = L; for (int i = 0; i < l.Count; i++) { var s = l[i]; float lb = (p - s.C).Length() - s.R; if (s.Cut) { if (lb > -d + s.K) continue; d = M.SMax(d, -s.D(p), s.K); } else { if (lb > d + s.K) continue; float x = s.D(p); d = d > 1e8f ? x : M.SMin(d, x, s.K); } } return d; }
  public float Eval(V p) { float d = Raw(p); if (Bump != null && d < .2f) d -= Bump(p); return d; }
  public float EvalFine(V p) { float d = Eval(p); if (Fine != null && d < .1f) d -= Fine(p); return d; }
  public static V Grad(Func<V, float> f, V p, float h) { float a = f(p + new V(h, -h, -h)), b = f(p + new V(-h, -h, h)), c = f(p + new V(-h, h, -h)), d = f(p + new V(h, h, h)); var g = new V(a - b - c + d, -a - b + c + d, -a + b - c + d); float l = g.Length(); return l < 1e-9f ? V.UnitY : g / l; }
  public (int, float)[] Skin(V p) { if (SkinBy != null) { var a = SkinBy(p).Where(x => x.Item2 > .02f).OrderByDescending(x => x.Item2).Take(4).ToArray(); float t = a.Sum(x => x.Item2); return a.Select(x => (Of.JointI(x.Item1), x.Item2 / t)).ToArray(); } var w = new Dictionary<int, float>(); float mn = 1e9f; var ds = new float[L.Count]; for (int i = 0; i < L.Count; i++) { if (L[i].Cut) { ds[i] = 1e9f; continue; } ds[i] = L[i].D(p); mn = MathF.Min(mn, ds[i]); }
    for (int i = 0; i < L.Count; i++) { if (ds[i] > 1e8f) continue; float x = MathF.Exp(-(ds[i] - mn) / SkinSoft); if (x < .01f) continue; var s = L[i]; if (s.BonesI == null) { w.TryGetValue(s.BoneI, out float o); w[s.BoneI] = o + x; } else { int n = s.BonesI.Length; float t = s.Along(p) * n; int j = Math.Clamp((int)t, 0, n - 1); float f = M.Clamp01(t - j); int o2 = f < .5f ? j - 1 : j + 1; float b = MathF.Abs(1 - 2 * f) * .5f; if (o2 < 0 || o2 >= n) { b = 0; o2 = j; } w.TryGetValue(s.BonesI[j], out float q); w[s.BonesI[j]] = q + x * (1 - b); if (b > 0) { w.TryGetValue(s.BonesI[o2], out q); w[s.BonesI[o2]] = q + x * b; } } }
    var r = w.OrderByDescending(a => a.Value).Take(4).ToArray(); float sum = r.Sum(a => a.Value); return r.Where(a => a.Value / sum > .02f).Select(a => (a.Key, a.Value / sum)).ToArray(); }
  /// <summary>Colour, gloss, metal and glow of the paints at a point.</summary>
  public void Colour(V p, V n, out V col, out float gloss, out float metal, out float glow) { int N = L.Count; Span<float> w = stackalloc float[N]; float dd = 1e9f; // (in the order they were put together, so a cut's paint covers all of what it cut; a cut without paint shows what was inside)
    for (int i = 0; i < N; i++) { w[i] = 0; var s = L[i]; float lb = (p - s.C).Length() - s.R; if (lb > (s.Cut ? -dd : dd) + 8 * ColSoft) continue; float x = s.D(p), t; if (s.Cut) { t = 1 / (1 + MathF.Exp(Math.Clamp((dd + x) / ColSoft, -30, 30))); dd = MathF.Max(dd, -x); if (s.P == null) continue; } else { t = dd > 1e8f ? 1 : 1 / (1 + MathF.Exp(Math.Clamp((x - dd) / ColSoft, -30, 30))); dd = MathF.Min(dd, x); } for (int k = 0; k < i; k++) w[k] *= 1 - t; w[i] = t; }
    col = V.Zero; gloss = metal = glow = 0; float sum = 0; Paint last = null; V lc = V.Zero; float lg = 0;
    for (int i = 0; i < N; i++) { if (w[i] < .004f || L[i].P == null) continue; var q = L[i].P; float a = w[i]; if (q != last) { last = q; float t = M.Clamp01(.5f + .9f * M.Fbm(p * q.Scale, 3)); t = M.Lerp(t, M.Smooth(.35f, .65f, t), .5f); lc = M.Lerp(q.A, q.B, t * q.Mix); if (q.Pattern != null) lc = q.Pattern(p, n, lc); lg = q.GlowAt != null ? q.GlowAt(p, n) : q.Glow; } col += lc * a; gloss += q.Gloss * a; metal += (q.FadeAt != null ? q.FadeAt(p, n) : q.Metal) * a; glow += lg * a; sum += a; }
    if (sum > 0) { col /= sum; gloss /= sum; metal /= sum; glow /= sum; } }
}
public class Joint { public string Name, Parent; public V P; }
public class Model {
  public string Name; /// <summary>Its parts' triangles times this.</summary>
  public float Few = 1; /// <summary>Drawn see-through (Paint.FadeAt).</summary>
  public bool Ghost; /// <summary>Its parts' space is as big as their shapes, not the ball round each: for long thin planks (nothing in it may be tapered or bent). Slack: how much a Bump adds at most.</summary>
  public bool Tight; public float Slack = .008f; public int Tex = 1024; public List<Joint> J = new List<Joint>(); public List<Part> Parts = new List<Part>(); public float Height = 1, Top = 1.06f, Low = .74f, /* how much of the light from above and in front is painted in: for what is drawn without its bumps */ Relief = 0, Edge = .16f, Cavity = .42f, Brush = .1f; public V Shade = M.Hex(0x3a2f4a), Light = M.Hex(0xfff1d0); public float AoFar = .35f;
  readonly List<string> tmp = new List<string>();
  /// <summary>A joint's number; a sculpted limb's own joints (with #) are 1000 and up, until its copies name them.</summary>
  public int JointI(string n) { if (n.Contains("#")) lock (tmp) { int k = tmp.IndexOf(n); if (k < 0) { k = tmp.Count; tmp.Add(n); } return 1000 + k; } int i = J.FindIndex(j => j.Name == n); if (i < 0) throw new Exception(Name + ": no joint " + n); return i; }
  public string NameOf(int j) => j >= 1000 ? tmp[j - 1000] : J[j].Name;
  public void Bone(string name, string parent, V p) => J.Add(new Joint { Name = name, Parent = parent, P = p }); public V At(string n) => J[JointI(n)].P;
  public Part Part(string name, float voxel, int tris, float skin = .03f) { var p = new Part { Name = name, Voxel = voxel, Tris = (int)(tris * Few), SkinSoft = skin, Of = this }; Parts.Add(p); return p; }
  public float Near(V p) { float d = 1e9f; foreach (var a in Parts) { if (a.Apart) continue; if (a.Original) d = MathF.Min(d, Bounded(a, p, d)); foreach (var c in a.Copies) d = MathF.Min(d, Bounded(a, c.Back(p), d / c.Scale) * c.Scale); } return d; }
  static float Bounded(Part a, V p, float best) { V q = V.Max(V.Max(a.Mn - p, p - a.Mx), V.Zero); float l = q.Length(); return l > best ? 1e9f : l > .6f ? l + .02f : a.Eval(p); }
}
}
