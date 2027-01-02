using System; using System.Collections.Generic; using System.Linq; using System.Numerics;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion; using static Sculpt.M;
namespace Sculpt {
/// <summary>A body through cross sections along z: each a place, its middle's height, half its width, how far it goes up and down from there and how square it is (2: an ellipse). Smooth in between.</summary>
public class Loft : Prim {
  const int N = 400; readonly float z0, z1; readonly float[] cy = new float[N + 1], w = new float[N + 1], u = new float[N + 1], dn = new float[N + 1], sq = new float[N + 1], sl = new float[N + 1];
  /// <param name="st">z, middle, half width, up, down, squareness: from the back to the front.</param>
  public Loft(params float[] st) {
    int n = st.Length / 6; z0 = st[0]; z1 = st[6 * (n - 1)]; float A(int i, int c) => st[6 * Math.Clamp(i, 0, n - 1) + c];
    for (int k = 0; k <= N; k++) { float z = Lerp(z0, z1, k / (float)N); int i = 0; while (i < n - 2 && z > A(i + 1, 0)) i++; float h = A(i + 1, 0) - A(i, 0), t = (z - A(i, 0)) / h;
      float C(int c) { float d = (A(i + 1, c) - A(i, c)) / h, a = i == 0 ? d : Sl((A(i, c) - A(i - 1, c)) / (A(i, 0) - A(i - 1, 0)), d, c), b = i >= n - 2 ? d : Sl(d, (A(i + 2, c) - A(i + 1, c)) / (A(i + 2, 0) - A(i + 1, 0)), c), t2 = t * t, t3 = t2 * t; return (2 * t3 - 3 * t2 + 1) * A(i, c) + (t3 - 2 * t2 + t) * h * a + (3 * t2 - 2 * t3) * A(i + 1, c) + (t3 - t2) * h * b; }
      cy[k] = C(1); w[k] = MathF.Max(.004f, C(2)); u[k] = MathF.Max(.004f, C(3)); dn[k] = MathF.Max(.004f, C(4)); sq[k] = C(5); }
    for (int k = 0; k <= N; k++) { int a = Math.Max(0, k - 2), b = Math.Min(N, k + 2); float dz = (b - a) * (z1 - z0) / N; float s = MathF.Max(MathF.Abs(w[b] - w[a]), MathF.Max(MathF.Abs(u[b] - u[a] + cy[b] - cy[a]), MathF.Abs(dn[b] - dn[a] - cy[b] + cy[a]))) / dz; sl[k] = 1 / MathF.Sqrt(1 + MathF.Min(6, s * s)); }
    float mw = MathF.Max(w.Max(), MathF.Max(Enumerable.Range(0, N + 1).Max(k => cy[k] + u[k]), Enumerable.Range(0, N + 1).Max(k => dn[k] - cy[k]))); C = new V(0, 0, (z0 + z1) / 2); R = MathF.Sqrt((z1 - z0) * (z1 - z0) / 4 + mw * mw) + .02f; Ext = new V(mw, mw, (z1 - z0) / 2); }
  static float Sl(float a, float b, int c) => c == 1 ? (a + b) / 2 : a * b <= 0 ? 0 : 2 * a * b / (a + b);
  int At(float z, out float f) { float s = Clamp01((z - z0) / (z1 - z0)) * N; int i = Math.Min((int)s, N - 1); f = s - i; return i; }
  /// <summary>Where a point is on it: along (0 back to 1 front), and its height from -1 (belly) to 1 (back).</summary>
  public float High(V p) { int i = At(p.Z, out float f); float y = p.Y - Lerp(cy[i], cy[i + 1], f); return y > 0 ? y / Lerp(u[i], u[i + 1], f) : y / Lerp(dn[i], dn[i + 1], f); }
  public V Mid(float z) { int i = At(z, out float f); return new V(0, Lerp(cy[i], cy[i + 1], f), z); } public float Wide(float z) { int i = At(z, out float f); return Lerp(w[i], w[i + 1], f); } public float Up(float z) { int i = At(z, out float f); return Lerp(u[i], u[i + 1], f); } public float Down(float z) { int i = At(z, out float f); return Lerp(dn[i], dn[i + 1], f); }
  /// <summary>The point on its skin at z, so many degrees round from the back (0) over its left (+x, 90) to the belly (180); k: how far out.</summary>
  public V Skin(float z, float deg, float k = 1) { int i = At(z, out float f); float a = deg * Pi / 180, x = MathF.Sin(a), y = MathF.Cos(a), W = Lerp(w[i], w[i + 1], f), H = y > 0 ? Lerp(u[i], u[i + 1], f) : Lerp(dn[i], dn[i + 1], f), q = Lerp(sq[i], sq[i + 1], f); float e = MathF.Pow(MathF.Pow(MathF.Abs(x / W), q) + MathF.Pow(MathF.Abs(y / H), q), -1 / q); return new V(x * e * k, Lerp(cy[i], cy[i + 1], f) + y * e * k, z); }
  public override float D(V p) {
    int i = At(p.Z, out float t); float W = Lerp(w[i], w[i + 1], t), dy = p.Y - Lerp(cy[i], cy[i + 1], t), H = dy > 0 ? Lerp(u[i], u[i + 1], t) : Lerp(dn[i], dn[i + 1], t), q = Lerp(sq[i], sq[i + 1], t), x = MathF.Abs(p.X) / W, y = MathF.Abs(dy) / H, d, mn = MathF.Min(W, H); float over = p.Z < z0 ? z0 - p.Z : p.Z > z1 ? p.Z - z1 : 0;
    if (x + y < .04f) d = -mn; else if (MathF.Abs(q - 2) < .01f) { float k0 = MathF.Sqrt(x * x + y * y), gx = x / W, gy = y / H; d = k0 * (k0 - 1) / MathF.Sqrt(gx * gx + gy * gy); } else { float a = MathF.Pow(x, q), b = MathF.Pow(y, q), F = MathF.Pow(a + b, 1 / q), g = MathF.Pow(F, 1 - q), gx = g * (x > 1e-5f ? a / x : 0) / W, gy = g * (y > 1e-5f ? b / y : 0) / H; d = (F - 1) / MathF.Max(1e-4f, MathF.Sqrt(gx * gx + gy * gy)); }
    d = MathF.Max(d, -mn) * sl[i]; if (over > 0) return MathF.Sqrt(MathF.Max(d, 0) * MathF.Max(d, 0) + over * over) + MathF.Min(d, 0) * .1f; return d; }
  public override float Along(V p) => Clamp01((p.Z - z0) / (z1 - z0)); }

/// <summary>A fin's flesh: an outline in x and y, as thick as half at most, thinning in a curve over the last stretch (soft) to its edge; Bow: bent along x.</summary>
public class Fin : Prim { readonly Vector2[] v; readonly V c; readonly float h, soft, bow; readonly Q turn; /// <summary>Where it is narrower than soft its middle is a ridge: looked at over this far round, it is rounded off.</summary>
  public float Even; /// <summary>From so far out to so far (along x) it gets flatter, down to this share.</summary>
  public float OutFrom, OutTo, OutShare = 1; /// <summary>0: full right behind its edge; 1: thins out evenly to a keen edge.</summary>
  public float Keen;
  public Fin(V c, Q q, Vector2[] outline, float half, float soft, float bow) { this.c = c; v = outline; h = half; this.soft = soft; this.bow = bow; turn = q; Inv = Q.Inverse(q); V lo = new V(99), hi = new V(-99); foreach (var a in outline) foreach (float z in new[] { -half, half }) { V w = M.Rot(q, new V(a.X, a.Y, z - bow * a.X * a.X)); lo = V.Min(lo, w); hi = V.Max(hi, w); } C = c + (lo + hi) / 2; Ext = (hi - lo) / 2; R = Ext.Value.Length() + .02f; }
  public override float D(V p) {
    p = M.Rot(Inv, p - c); p.Z += bow * p.X * p.X; float d = Poly.D(v, p.X, p.Y), w = OutTo > 0 ? M.Smooth(OutFrom, OutTo, MathF.Abs(p.X)) : 0, q = -d;
    if (w > 0 && Even > 0 && d < .05f) { float sum = 0; for (int i = 0; i < 12; i++) { float a = i * 2.3999f, r = Even * MathF.Sqrt((i + .5f) / 12); sum += MathF.Max(0, -Poly.D(v, p.X + r * MathF.Cos(a), p.Y + r * MathF.Sin(a))); } q = M.Lerp(q, sum / 12, M.Clamp01(w * 4)); }
    float t = M.Clamp01(q / soft), full = M.Clamp01(1 - (1 - t) * (1 - t)), part = M.Lerp(MathF.Sqrt(full), full, Keen); if (w > 0 && Even > 0) { float u = M.Clamp01(-d / (Even * .9f)); part *= M.Lerp(1, MathF.Sqrt(1 - (1 - u) * (1 - u)), M.Clamp01(w * 4)); } float hh = h * M.Lerp(1, OutShare, w) * (.07f + .93f * part), z = MathF.Abs(p.Z) - hh, ox = MathF.Max(d, 0), oz = MathF.Max(z, 0);
    return (d > 0 ? MathF.Sqrt(ox * ox + oz * oz) : MathF.Max(d * .5f, z)) * .72f;
  } }

public static partial class Models {
  /// <summary>Weights of joints one behind the other along z (from the front): each from its own place back to the next one's, blended over half a width.</summary>
  /// <summary>A chain's weights spread further along z (by far each way), so the joints beyond pull a little too: what bends much there bends in a curve, not in corners. At most four joints.</summary>
  static Func<V, (string, float)[]> Wide(Func<V, (string, float)[]> chain, float far) => p => { var r = new Dictionary<string, float>(); for (int i = -4; i <= 4; i++) { float w = 1 - MathF.Abs(i) / 5f; foreach (var (n, x) in chain(p + new V(0, 0, far * i / 4))) { r.TryGetValue(n, out float o); r[n] = o + x * w; } } var q = r.OrderByDescending(x => x.Value).Take(4).ToArray(); float sum = q.Sum(x => x.Value); return q.Select(x => (x.Key, x.Value / sum)).ToArray(); };
  static Func<V, (string, float)[]> Chain(float soft, params (string n, float z)[] j) => p => { int n = j.Length; var r = new (string, float)[n]; float last = 1; for (int i = 0; i < n; i++) { float h = i + 1 < n ? MathF.Min(soft, MathF.Abs(j[i].z - j[i + 1].z) * .5f) : 0, next = i + 1 < n ? 1 - Smooth(j[i + 1].z - h, j[i + 1].z + h, p.Z) : 0; r[i] = (j[i].n, MathF.Max(0, last - next)); last = next; } return r.Where(x => x.Item2 > .01f).ToArray(); };
  /// <summary>The same, but what is further from a place than near hangs on a joint of its own.</summary>
  static Func<V, (string, float)[]> Limb(Func<V, (string, float)[]> body, Func<V, float> own, string joint) => p => { float k = Clamp01(own(p)); return body(p).Select(x => (x.Item1, x.Item2 * (1 - k))).Append((joint, k)).ToArray(); };
  /// <summary>A fin of some body to it: an outline (x forward, y up before its turn), rounded towards its thin edge; bow bends it back over its span (y) like a sail.</summary>
  static Fin Foil(Part f, V at, Q turn, Vector2[] outline, float half, float soft, int per = 6, float bow = 0) { Ends(f, MathF.Min(.20f, .16f * outline.Max(a => outline.Max(b => (a - b).Length()))), Tips(outline).Select(a => at + Rot(turn, new V(a.X, a.Y, -bow * a.X * a.X))).ToArray()); return f.Add(new Fin(at, turn, Poly.Round(outline, per), half, soft, bow)); }
  /// <summary>The outermost places of an outline: where a fin runs out.</summary>
  static IEnumerable<Vector2> Tips(Vector2[] o) { var mid = new Vector2(o.Average(q => q.X), o.Average(q => q.Y)); float D(Vector2 q) => (q - mid).Length(); float far = o.Max(D); return o.Where(q => D(q) > .45f * far && o.All(e => e == q || (e - q).Length() > .30f * far || D(e) <= D(q))); }
  /// <summary>Thin ends stay round: where a part is made of fewer triangles, these places (on both sides) keep more of theirs.</summary>
  static void Ends(Part p, float r, params V[] at) { var had = p.Care; p.Care = q => { float k = had == null ? 1 : had(q); V a = new V(MathF.Abs(q.X), q.Y, q.Z); foreach (V e in at) k = MathF.Max(k, 1 + 29 * Smooth(r, r * .4f, (a - new V(MathF.Abs(e.X), e.Y, e.Z)).Length())); return k; }; }
  /// <summary>A fin as a part of its own, hanging on what hang says: the skin of its animal on it.</summary>
  static Part Sail(Model m, string name, Paint p, int tris, V at, Q turn, Vector2[] o, float half, float soft, Func<V, (string, float)[]> hang, float bow = 0, float voxel = .0120f, float ray = 0) { var f = m.Part(name, voxel, tris * 5 / 4, .04f); f.Texels = .85f; f.ColSoft = .006f; f.SkinBy = hang; f.On("body").With(p).Blend(.02f); Foil(f, at, turn, o, half, soft, 6, bow); f.Fine = q => .0020f * Fbm(q * 26, 3) + .0010f * Noise(q * v(90, 90, 60)); return f; }
  /// <summary>An eye in its socket: a ball that looks out along dir, its iris with fine rays, a round or a slit pupil.</summary>
  static void Eye(Part p, V at, V dir, float r, int iris, int ring, float pupil, Paint socket, float slit = 1, float glow = .08f) { dir = V.Normalize(dir); Q look = Look(dir, V.UnitY), back = Q.Inverse(look); p.With(socket).Blend(r * .25f); p.Add(new Ell(at + dir * r * .62f, v(r * 1.06f, r * 1.02f, r * .55f), look), true);
    p.With(new Paint(iris, ring, .97f, .15f, 18) { Glow = glow, GlowAt = (q, n) => .5f, Pattern = (q, n, c) => { V o = Rot(back, q - at); float d = MathF.Sqrt(o.X * o.X + o.Y * o.Y) / r, a = MathF.Atan2(o.Y, o.X), u = MathF.Sqrt(o.X * o.X * slit * slit + o.Y * o.Y) / r; c = M.Lerp(c, Hex(iris) * .45f, .6f * Smooth(.2f, 1, MathF.Sin(a * 36 + 5 * Noise(q * 30 / r * .1f))) * Smooth(.4f, .8f, d)); c = M.Lerp(c, Hex(0x0a0a0c), Smooth(.70f, .86f, d)); return M.Lerp(c, Hex(0x030305), Smooth(pupil + .05f, pupil - .05f, u)); } }).Blend(.002f).Ball(at, r * .96f); }
  /// <summary>Towards its tail the skin takes the look of the fin it runs into, so the body does not end as a stub on it.</summary>
  static void IntoFin(Paint skin, Paint fin, float from, float to) { var own = skin.Pattern; skin.Pattern = (p, n, c) => { float k = Smooth(from, to, p.Z + .05f * Noise(p * 7)); c = own(p, n, c); return k <= 0 ? c : M.Lerp(c, fin.Pattern(p, n, c), k); }; }
  /// <summary>A tooth: a bent cone from its root.</summary>
  static void Tooth(Part p, V at, V tip, float r, V bend = default) => p.Pipe(new[] { at, V.Lerp(at, tip, .5f) + bend, tip }, new[] { r, r * .68f, r * .10f }, 3);
  /// <summary>Scratches and old bites: thin pale lines, each in a cell of its own.</summary>
  static float Scars(V p, float scale, float amount = .5f) { V q = p * scale; V c = new V(MathF.Floor(q.X), MathF.Floor(q.Y), MathF.Floor(q.Z)); float h = Hash((int)c.X, (int)c.Y, (int)c.Z); if (h > amount) return 0; V f = q - c - new V(.5f); float a = h / amount * 6.28f; float s = f.Z * MathF.Cos(a) + f.Y * MathF.Sin(a), t = -f.Z * MathF.Sin(a) + f.Y * MathF.Cos(a) + .25f * s * s; return Smooth(.026f, .006f, MathF.Abs(t) + .012f * MathF.Abs(s)) * Smooth(.46f, .10f, MathF.Abs(s)) * Smooth(.50f, .30f, MathF.Abs(f.X)) * (.45f + .55f * Hash((int)c.X + 9, (int)c.Y, (int)c.Z)); }
  /// <summary>A model of some metres: its parts' space as big as their shapes, its pictures twice as fine.</summary>
  static Model Big(string name, float low, float top, int shade, int light, float ao = .5f) => new Model { Name = name, Tex = 2048, Height = 1.2f, Low = low, Top = top, Edge = .10f, Cavity = .34f, Brush = .05f, Shade = Hex(shade), Light = Hex(light), AoFar = ao, Tight = true, Slack = .035f };
  /// <summary>Copies of a limb sculpted at the origin, each turned and put in its place; their joints (# is the copy's name) are made too.</summary>
  static void Limbs(Model m, Part p, string parent, (string name, V at)[] joints, params (string id, bool mirror, Q turn, V at, float scale)[] set) { p.Original = false; foreach (var s in set) { var c = new Copy { Mirror = s.mirror, Turn = s.turn, Move = s.at, Scale = s.scale, Bone = b => b.Replace("#", s.id) }; string par = parent; foreach (var (name, at) in joints) { string n = name.Replace("#", s.id); m.Bone(n, par, c.To(at)); par = n; } p.Copies.Add(c); } }
  static readonly Q SideOn = Eul(0, -90, 0), Flat = Eul(90, 0, 0);
}
}
