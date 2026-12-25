using System; using System.Collections.Generic; using System.Linq; using System.Numerics;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion; using static Sculpt.M;
namespace Sculpt {
/// <summary>What the monsters throw and raise: not monsters themselves, the same files (one joint).</summary>
public static partial class Models {
  /// <summary>The stone giant's boulder: about a metre across, its middle at the joint.</summary>
  public static Model PropBoulder() {
    var m = new Model { Name = "PropBoulder", Tex = 512, Height = 1f, Low = .72f, Top = 1.08f, Edge = .22f, Shade = Hex(0x2a2a3c), Light = Hex(0xfff0d2), AoFar = .4f, Cavity = .5f };
    Func<V, V, V, V> pat = (p, n, c) => { float bed = .5f + .5f * MathF.Sin(p.Y * 17 + 3 * Noise(p * 1.7f)); c = M.Lerp(c, Hex(0xb39c7c), .35f * Smooth(.6f, .95f, bed)); c = M.Lerp(c, Hex(0xc77a4a), .35f * Smooth(.18f, .5f, Fbm(p * 2.3f + v(8, 8, 8), 3))); float mo = .8f * Fbm(p * 3.2f, 4) + .45f * n.Y; return M.Lerp(c, M.Lerp(Hex(0x4d6b2c), Hex(0x8fa43e), M.Clamp01(.5f + Noise(p * 11))), Smooth(.42f, .60f, mo)); };
    var rock = new Paint(0x7c7266, 0x9d9080, .14f, 0, 1.6f) { Pattern = pat };
    m.Bone("root", null, v(0, 0, 0)); var b = m.Part("rock", .018f, 700, .02f); b.On("root").With(rock).Blend(.03f); b.Add(new Boulder(v(0, 0, 0), v(.50f, .44f, .47f), Eul(10, 20, 5), 11, 16, .05f)); b.Add(new Boulder(v(.20f, .14f, .12f), v(.30f, .28f, .30f), Eul(0, 60, 20), 5, 13, .04f)); b.Add(new Boulder(v(-.22f, -.10f, -.10f), v(.30f, .30f, .28f), Eul(30, 0, 0), 23, 13, .04f));
    b.Bump = p => .030f * Fbm(p * 5, 3); b.Fine = p => .009f * Fbm(p * 21, 3) - .007f * Smooth(.06f, .0f, MathF.Abs(Noise(p * 6.5f + v(3, 3, 3)))); return m; }
  /// <summary>One cluster of the frosthorn's ice spikes: 1.3 m high, standing on the joint, leaning forward.</summary>
  public static Model PropIce() {
    var m = new Model { Name = "PropIce", Tex = 512, Height = 1.3f, Low = .70f, Top = 1.12f, Edge = .05f, Shade = Hex(0x22304a), Light = Hex(0xeaf6ff), Cavity = .30f, AoFar = .4f };
    var ice = new Paint(0x58a9d0, 0xbfeaf7, .10f, .1f, 3) { Gloss = .85f, Pattern = (p, n, c) => M.Lerp(M.Lerp(c, Hex(0xf2fbff), .8f * Smooth(.45f, 1.25f, p.Y + .15f * Noise(p * 9))), Hex(0x2f7fb4), .5f * Smooth(.35f, .0f, p.Y)) };
    m.Bone("root", null, v(0, 0, 0)); var b = m.Part("ice", .014f, 900, .02f); b.On("root").With(ice).Blend(.012f); int i = 0;
    foreach (var c in new (float x, float z, float l, float r, float lx, float lz)[] { (0, 0, 1.45f, .19f, .05f, .22f), (.24f, .06f, .95f, .14f, .42f, .20f), (-.22f, .10f, 1.05f, .15f, -.38f, .30f), (.10f, -.24f, .70f, .12f, .22f, -.30f), (-.16f, -.20f, .60f, .11f, -.40f, -.25f), (.05f, .28f, .66f, .11f, .06f, .62f), (.34f, -.12f, .42f, .085f, .70f, -.12f), (-.36f, -.04f, .46f, .09f, -.72f, .02f) }) { V a = v(c.x * .8f, -.16f, c.z * .8f); b.Add(new Crystal(a, a + V.Normalize(v(c.lx, 1, c.lz)) * (c.l + .16f), c.r, i++ * 23)); }
    b.Fine = p => .0035f * Ridge(p * 20, 2); return m; }
}
}
