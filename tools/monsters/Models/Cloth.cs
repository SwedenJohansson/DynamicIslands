using System; using System.Collections.Generic; using System.Numerics; using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion; using static Sculpt.M;
namespace Sculpt {
/// <summary>What a ghost leaves behind: its empty shroud on the floor, a piece of it to carry, and the cloak made of it.</summary>
public static partial class Models {
  /// <summary>Old linen, colder than cloth ought to be: thread, stains, a faint light in the folds' backs.</summary>
  static Paint Linen(float glow, Func<V, float> dirty) => new Paint(0x93aeaa, 0xcfe0d8, .12f, 0, 2.3f) { Pattern = (p, n, c) => { c = M.Lerp(c, Hex(0x5b7471), .5f * Smooth(.05f, .5f, Mist(p * 4.1f, 4))); return M.Lerp(c, Hex(0x34494c), .55f * dirty(p)); }, GlowAt = (p, n) => glow };
  static float Thread(V p) => Noise(v(p.X * 210, p.Y * 26, p.Z * 210)) + .7f * Noise(v(p.X * 40, p.Y * 260, p.Z * 40));

  /// <summary>Fallen in a heap: a wide thin edge, soft folds that run over each other, the hood still round where the head was.</summary>
  public static Model PropShroud() {
    var m = new Model { Name = "PropShroud", Tex = 512, Height = .3f, Low = .80f, Top = 1.08f, Edge = .25f, Cavity = .7f, Shade = Hex(0x2a3f44), Light = Hex(0xe6fff6), AoFar = .08f, Relief = .5f }; m.Bone("root", null, V.Zero);
    // (folds as cloth lays them: round backs with narrow valleys in between, bent round the middle)
    float Wave(float t) { float s = .5f + .5f * MathF.Sin(t); return MathF.Sqrt(s) * .75f + .25f * s; }
    float H(float x, float z) {
      float a = MathF.Atan2(x, z), r = MathF.Sqrt(x * x + z * z), rim = .50f + .08f * MathF.Sin(a * 2 + .6f) + .05f * MathF.Sin(a * 5 + 2) + .05f * Noise(v(MathF.Sin(a) * 2.4f, 3, MathF.Cos(a) * 2.4f)); float q = 1 - r / rim;
      float wx = x + .10f * Noise(v(x * 2.6f, 1, z * 2.6f)), wz = z + .10f * Noise(v(x * 2.6f, 7, z * 2.6f + 4)); float f1 = Wave(wx * 21 + wz * 6 + 1.6f * MathF.Sin(wz * 7)), f2 = Wave(wz * 17 - wx * 9 + 2 + 1.4f * MathF.Sin(wx * 8)), w = Smooth(-.3f, .3f, Noise(v(x * 3 + 9, 2, z * 3)));
      float mid = Smooth(0, .85f, q); return q < 0 ? q * .3f : .010f + .018f * Smooth(0, .08f, q) + .085f * mid + (.020f + .045f * mid) * Lerp(f1, f2, w) * Smooth(0, .18f, q); }
    var b = m.Part("cloth", .0085f, 6200, .03f); b.ColSoft = .004f; b.Lo = v(-.78f, -.02f, -.78f); b.Hi = v(.78f, .42f, .78f); b.On("root").With(Linen(.12f, p => .8f * Smooth(.06f, 0, p.Y))).Blend(.03f);
    b.Add(new Own(V.Zero, .85f, p => { const float e = .006f; float h = H(p.X, p.Z), gx = (H(p.X + e, p.Z) - h) / e, gz = (H(p.X, p.Z + e) - h) / e; return MathF.Max((p.Y - h) / MathF.Sqrt(1 + MathF.Min(4, gx * gx + gz * gz)), -p.Y); }));
    V hc = v(.07f, .095f, .25f); b.Blend(.045f).Ball(hc, v(.120f, .080f, .120f), Eul(10, 18, 0));
    b.Bump = p => .004f * Mist(p * 9); b.Fine = p => .0014f * Thread(p); return m; }

  /// <summary>A torn piece of it, held up by its middle: it falls in deep folds to a ragged hem.</summary>
  public static Model ItemGhostCloth() {
    var m = Thing("ItemGhostCloth", 0x2a3f44); V c = v(0, 0, 0);
    float Rs(float a, float y) { float t = Clamp01((.47f - y) / .92f); float w = .040f + .30f * MathF.Pow(t, .85f), f = .5f + .5f * MathF.Sin(a * 6 + 1.1f * MathF.Sin(a + 1) + 1.6f * t); return w * (1 - .46f * Smooth(.03f, .5f, t) * MathF.Pow(f, 1.3f)) + .02f * MathF.Sin(a * 2 + 4 * t) * t; }
    float Hem(float a) { float t = (a / (2 * Pi) + 1) * 11, f = t - MathF.Floor(t), u = Hash(((int)MathF.Floor(t)) % 11, 4, 2); return -.36f - .13f * u + .20f * MathF.Abs(f - .5f) * (.35f + u); }
    var b = Piece(m, "cloth", .0100f, 4200, Linen(.24f, p => Smooth(-.10f, -.48f, p.Y)), .02f); b.ColSoft = .004f; b.Lo = v(-.45f, -.54f, -.45f); b.Hi = v(.45f, .54f, .45f);
    b.Add(new Own(c, .75f, p => { float a = MathF.Atan2(p.X, p.Z), r = MathF.Sqrt(p.X * p.X + p.Z * p.Z), R = Rs(a, p.Y); float d = p.Y > .10f ? r - R : MathF.Abs(r - R) - .012f; if (p.Y > .06f && p.Y <= .10f) d = Lerp(MathF.Abs(r - R) - .012f, r - R, (p.Y - .06f) / .04f); return MathF.Max(MathF.Max(d * .72f, (p.Y - .47f) * .8f), (Hem(a) - p.Y) * .6f); }));
    // (the pinched tip, falling over)
    b.Blend(.03f).Pipe(new[] { v(0, .42f, 0), v(.010f, .485f, .008f), v(.050f, .515f, .030f), v(.088f, .480f, .048f), v(.098f, .420f, .052f) }, new[] { .050f, .046f, .042f, .034f, .018f }, 6);
    b.Bump = p => .005f * Mist(p * 8); b.Fine = p => .0018f * Thread(p); return m; }

  /// <summary>The cloak as it hangs on the player (metres in the player's rest pose, the ground between the feet at 0, looks to +Z): over the shoulders, down the back to the knees, its hood thrown back.</summary>
  public static Model GearGhostCloak() {
    var m = new Model { Name = "GearGhostCloak", Tex = 1024, Height = 1.6f, Low = .74f, Top = 1.08f, Edge = .25f, Cavity = .65f, Shade = Hex(0x2a3f44), Light = Hex(0xe6fff6), AoFar = .12f }; m.Bone("root", null, V.Zero);
    float Oval(float a, float rx, float rz) { float x = MathF.Sin(a) / rx, z = MathF.Cos(a) / rz; return 1 / MathF.Sqrt(x * x + z * z); } V c = v(0, 0, -.045f);
    // (from the neck out over the shoulders in one round slope, then straight down and slowly wider)
    float Rs(float a, float y) { float t = Clamp01((1.545f - y) / .20f), over = MathF.Sqrt(1 - (1 - t) * (1 - t)), dn = Smooth(1.38f, .50f, y); return Oval(a, .085f + .170f * MathF.Pow(over, 1.7f) + .055f * dn, .085f + .070f * over + .115f * dn); }
    float Fold(float a, float y) { float w = a * 7 + 1.0f * MathF.Sin(a * 2 + 1) + .9f * Noise(v(MathF.Sin(a) * 1.4f + 5, y * 1.1f, MathF.Cos(a) * 1.4f)); return .5f + .5f * MathF.Sin(w); }
    // (a hand wide open at the collar, and more and more downwards: the arms come out in front of it)
    float Open(float y) => Lerp(1.95f, .40f, Smooth(1.05f, 1.50f, y)); float Hem(float a) { float t = (a / (2 * Pi) + 1) * 13, f = t - MathF.Floor(t), u = Hash((int)MathF.Floor(t) % 13, 7, 1); return .52f + .10f * u - .12f * MathF.Abs(f - .5f) * (.5f + u); }
    var b = m.Part("cape", .0088f, 8200, .03f); b.ColSoft = .004f; b.Lo = v(-.42f, .42f, -.42f); b.Hi = v(.42f, 1.60f, .22f); b.On("root").With(Linen(.08f, p => Smooth(.95f, .50f, p.Y))).Blend(.02f);
    b.Add(new Own(v(0, 1.0f, -.06f), .85f, p => { V q = p - c; float a = MathF.Atan2(q.X, q.Z), r = MathF.Sqrt(q.X * q.X + q.Z * q.Z), y = p.Y, dn = Smooth(1.40f, .60f, y), R = Rs(a, y) + (.004f + .052f * dn) * (Fold(a, y) - .4f), Ry = Rs(a, y + .01f); float slope = (Ry - Rs(a, y)) / .01f, d = (MathF.Abs(r - R) / MathF.Sqrt(1 + MathF.Min(30, slope * slope)) - .0125f) * .8f;
      float gap = (Open(y) + .03f * Noise(v(1, y * 5, 3)) - MathF.Abs(a)) * MathF.Max(.06f, r); return MathF.Max(MathF.Max(d, gap * .8f), MathF.Max((y - 1.55f) * .8f, (Hem(a) - y) * .7f)); }));
    b.Bump = p => .003f * Mist(p * 10); b.Fine = p => .0012f * Thread(p);
    // the hood, thrown back: soft folds that hang behind the neck
    var h = m.Part("hood", .0095f, 2200, .03f); h.ColSoft = .004f; h.On("root").With(Linen(.08f, p => 0)).Blend(.030f); foreach (var (y, z, dn, r, w) in new[] { (1.545f, -.015f, .05f, .024f, .092f), (1.530f, -.035f, .09f, .028f, .115f), (1.505f, -.050f, .145f, .032f, .130f), (1.485f, -.055f, .205f, .030f, .115f) })
      h.Pipe(new[] { v(-w * .75f, y - .012f, z + .10f), v(-w, y, z - .01f), v(-w * .62f, y - dn * .55f, z - .105f), v(0, y - dn, z - .145f), v(w * .62f, y - dn * .55f, z - .105f), v(w, y, z - .01f), v(w * .75f, y - .012f, z + .10f) }, new[] { r * .6f, r, r * 1.1f, r * 1.15f, r * 1.1f, r, r * .6f }, 5);
    h.Bump = p => .006f * Mist(p * 8); h.Fine = p => .0012f * Thread(p);
    // a cord with a bone toggle holds it in front
    var k = m.Part("clasp", .0070f, 420, .015f); k.On("root").With(new Paint(0x3f4f4d, 0x6f827c, .2f)).Blend(.006f); k.Pipe(new[] { v(-.080f, 1.500f, .062f), v(-.030f, 1.478f, .098f), v(.030f, 1.478f, .098f), v(.080f, 1.500f, .062f) }, new[] { .009f, .008f, .008f, .009f }, 5); k.With(new Paint(0xcfc6a8, 0xefe9d2, .4f)).Ball(v(0, 1.474f, .104f), v(.030f, .010f, .010f));
    return m; }
}
}
