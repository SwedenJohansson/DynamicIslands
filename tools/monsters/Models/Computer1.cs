using System; using System.Collections.Generic; using System.Linq; using System.Numerics;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion; using static Sculpt.M;
namespace Sculpt {
/// <summary>The old computer (OldComputer.cs): about a unit high on y = 0, the front to +z. What is on its screen is a sheet of its own in the game, just before the dark glass: middle OcScreen, half OcHalf (the same numbers stand in OldComputer.cs).</summary>
public static partial class Models {
  static readonly V OcScreen = v(0, .650f, .172f); static readonly Vector2 OcHalf = new Vector2(.280f, .210f);
  /// <summary>Beige plastic that has yellowed and stood in salt spray: dirt low down and in the corners, a rubbed shine here and there.</summary>
  static Paint OcCase(int a = 0xcfc2a2, int b = 0xe2d8bd, float low = 0) => new Paint(a, b, .34f, 0, 3) { Pattern = (p, n, c) => { float f = Fbm(p * 5 + v(2, 7, 1), 4); c = Mix(c, Hex(0xc9ae78), .26f * Smooth(.05f, .55f, f)); c = Mix(c, Hex(0x8f7c5a), .50f * Smooth(low + .055f, low + .005f, p.Y) + .06f * Smooth(.2f, .6f, Noise(p * 23))); return Mix(c, Hex(0xf1ead6), .22f * Smooth(.20f, .55f, Fbm(p * 9 + v(5, 1, 3), 3))); } };
  public static Model OldComputer() {
    var m = Trophy("OldComputer"); m.AoFar = .12f; m.Low = .80f; var be = OcCase(); var dark = Plain(0x2b2a28, 0x3a3834, .3f); var grey = Plain(0x8f8a7c, 0xa39d8c, .3f);
    // the case, flat on the table: feet, a front with a seam, a slot for disks, a button, a lamp
    var c0 = Bit(m, "case", "root", .0105f, 1500, be, .004f); c0.Block(v(0, .118f, -.105f), v(.460f, .098f, .345f), null, .014f); c0.Block(v(0, .118f, .250f), v(.466f, .100f, .026f), null, .012f);
    c0.With(dark); c0.Block(v(.250f, .148f, .285f), v(.112f, .0085f, .026f), null, .002f); c0.L[^1].Cut = true; c0.Block(v(.250f, .148f, .285f), v(.034f, .021f, .014f), null, .006f); c0.L[^1].Cut = true;
    for (int i = 0; i < 9; i++) { c0.Block(v(-.390f + i * .026f, .100f, .286f), v(.0055f, .052f, .016f), null, .003f); c0.L[^1].Cut = true; }
    var feet = Bit(m, "feet", "root", .0095f, 160, dark, .002f); foreach (float x in new[] { -.38f, .38f }) foreach (float z in new[] { -.38f, .20f }) feet.Rod(v(x, 0, z), v(x, .026f, z), .036f, .006f);
    // (half a disk sticks out of it: blue, with a label)
    var fl = Bit(m, "disk", "root", .0062f, 260, new Paint(0x24509c, 0x356ac0, .5f, 0, 5) { Pattern = (p, n, c) => n.Y > .5f && MathF.Abs(p.X - .250f) < .062f && p.Z > .292f && p.Z < .330f ? Hex(MathF.Abs(p.Z - .311f) < .0035f ? 0x4a5a78 : 0xf2ecd8) : c }, .002f); fl.Block(v(.250f, .148f, .292f), v(.088f, .0055f, .046f), null, .002f);
    var bt = Bit(m, "buttons", "root", .0060f, 420, grey, .002f); bt.Block(v(.055f, .150f, .279f), v(.030f, .022f, .010f), null, .005f); bt.Block(v(.360f, .108f, .279f), v(.014f, .008f, .008f), null, .003f);
    bt.With(new Paint(0x3fd45a, 0x7df08c, .7f) { Glow = .75f }); bt.Ball(v(.010f, .160f, .277f), .0092f); bt.With(new Paint(0xd8902a, 0xf0b048, .7f) { Glow = .4f }); bt.Ball(v(.010f, .134f, .277f), .0080f); bt.With(grey); bt.Rod(v(.250f + .16f, .078f, .272f), v(.250f + .16f, .078f, .283f), .013f, .003f);
    // its foot, and the deep tube on it
    var ft = Bit(m, "neck", "root", .0095f, 420, be, .006f); ft.Turned(v(0, .214f, -.050f), Q.Identity, Poly.Of(0, 0, .235f, 0, .240f, .012f, .215f, .026f, .130f, .034f, .120f, .066f, 0, .066f), .004f);
    var mo = Bit(m, "tube", "root", .0105f, 2100, OcCase(0xcbbd9b, 0xded3b6, .27f), .012f); mo.Block(v(0, .616f, .120f), v(.392f, .346f, .076f), null, .030f); var back = mo.Block(v(0, .622f, -.165f), v(.279f, .260f, .248f), Eul(-90, 0, 0), .034f); back.TaperX = -.34f; back.TaperZ = -.34f;
    mo.Blend(.004f); mo.With(new Paint(0x9b9076, 0xb0a588, .3f)); mo.Block(v(0, .650f, .206f), v(.308f, .238f, .030f), null, .022f); mo.L[^1].Cut = true; mo.With(dark); mo.Block(v(0, .650f, .180f), v(.284f, .214f, .034f), null, .016f); mo.L[^1].Cut = true;
    // (air slits on top of its back)
    for (int i = 0; i < 6; i++) { mo.Block(v(0, .905f, -.040f - i * .034f), v(.150f, .075f, .0070f), null, .003f); mo.L[^1].Cut = true; }
    var gl = Bit(m, "glass", "root", .0105f, 220, Environment.GetEnvironmentVariable("OC_LIT") == "1" ? OcLit() : new Paint(0x10191b, 0x1a2628, .95f, .1f, 3) { Pattern = (p, n, c) => Mix(c, Hex(0x3d5658), .5f * Smooth(.035f, .01f, MathF.Abs(p.X * .8f + p.Y - .74f)) + .3f * Smooth(.016f, .004f, MathF.Abs(p.X * .8f + p.Y - .66f))) }, .002f); gl.Block(v(0, .650f, .150f), v(.292f, .222f, .018f), null, .004f);
    // under the screen: two wheels, a lamp, a badge with a wave on it
    var kn = Bit(m, "wheels", "root", .0062f, 360, grey, .002f); foreach (float x in new[] { .200f, .258f }) { kn.Rod(v(x, .338f, .188f), v(x, .338f, .212f), .0200f, .004f); } kn.Block(v(.318f, .338f, .196f), v(.022f, .015f, .010f), null, .004f); kn.With(new Paint(0x3fd45a, 0x7df08c, .7f) { Glow = .75f }); kn.Ball(v(.318f, .365f, .197f), .0075f);
    kn.With(new Paint(0x1f6f7c, 0x2a8c98, .6f) { Pattern = (p, n, c) => MathF.Abs(p.Y - .338f - .007f * MathF.Sin(p.X * 170)) < .0045f ? Hex(0xf4f0dc) : c }); kn.Block(v(-.268f, .338f, .195f), v(.060f, .019f, .007f), null, .004f);
    // a yellow note stuck to the frame; nobody can read it any more
    var no = Bit(m, "note", "root", .0060f, 130, new Paint(0xf2d84a, 0xf8e67a, .1f) { Pattern = (p, n, c) => { float y = p.Y - .800f, x = p.X + .335f; for (int i = 0; i < 4; i++) if (MathF.Abs(y - .036f + i * .022f + .003f * MathF.Sin(x * 330 + i)) < .0034f && MathF.Abs(x) < .034f - i % 2 * .010f) return Hex(0x4a4a78); return c; } }, .001f); no.Block(v(-.338f, .800f, .201f), v(.050f, .054f, .0050f), Eul(-6, 0, 5), .001f);
    // the keyboard: a wedge, the keys on it, its cable
    Q kt = Eul(5, 0, 0); V K = v(-.075f, .036f, .485f); V On(float x, float y, float z) => K + Rot(kt, v(x, y, z)); var kb = Bit(m, "keyboard", "root", .0090f, 620, be, .006f); kb.Block(K, v(.408f, .022f, .142f), kt, .010f); kb.Block(K + v(0, -.010f, -.040f), v(.396f, .024f, .098f), null, .008f);
    var ke = Bit(m, "keys", "root", .0068f, 2300, new Paint(0xe9e1ca, 0xf4eeda, .3f, 0, 6) { Pattern = (p, n, c) => Mix(c, Hex(0xb3a582), .5f * Smooth(.1f, .5f, Noise(p * 40))) }, .001f); var kd = Plain(0xb4ab93, 0xc3baa2, .3f);
    void Key(float x, float z, float w, bool d) { ke.With(d ? kd : ke0); ke.Block(On(x, .027f, z), v(w, .012f, .0165f), kt, .005f); }
    for (int row = 0; row < 5; row++) { float z = -.082f + row * .042f, x = -.378f; if (row == 4) { foreach (var (w, d) in new[] { (.028f, true), (.028f, true), (.150f, false), (.028f, true), (.028f, true) }) { Key(x + w, z, w - .0035f, d); x += 2 * w; } } else for (int i = 0; i < 13; i++) { float w = i == 0 ? .020f + row * .005f : i == 12 ? .262f - 11 * .0205f - (.020f + row * .005f) + .0005f : .0205f; Key(x + w, z, w - .0035f, i == 0 || i == 12); x += 2 * w; }
      for (int i = 0; i < 4; i++) if (row > 0 || i > 0) Key(.212f + i * .046f, z, .0195f, i == 3 || row == 0); }
    // the mouse: two buttons, a ball under it, a tail to the case
    V M0 = v(.455f, .030f, .500f); var ms = Bit(m, "mouse", "root", .0074f, 420, be, .006f); ms.Ball(M0, v(.056f, .034f, .088f), Eul(4, 0, 0)); ms.Block(v(M0.X, -.030f, M0.Z), v(.09f, .031f, .12f)); ms.L[^1].Cut = true; ms.With(Plain(0x6f6652, 0x7d735e)); ms.Block(M0 + v(0, .028f, -.052f), v(.0022f, .020f, .040f), null, .001f); ms.L[^1].Cut = true; ms.Block(M0 + v(0, .026f, -.012f), v(.06f, .020f, .0022f), null, .001f); ms.L[^1].Cut = true;
    var ca = Bit(m, "cables", "root", .0068f, 700, Plain(0x8f866f, 0xa49a82, .3f), .001f); ca.Pipe(new[] { v(.455f, .030f, .420f), v(.470f, .012f, .350f), v(.520f, .010f, .250f), v(.515f, .010f, .060f), v(.505f, .012f, -.250f), v(.440f, .030f, -.470f), v(.330f, .080f, -.455f) }, Rad(.008f, .008f, .008f, .008f, .008f, .008f, .008f), 6);
    ca.Pipe(new[] { On(-.330f, 0, -.140f), v(-.440f, .010f, .310f), v(-.515f, .010f, .200f), v(-.508f, .010f, -.120f), v(-.470f, .018f, -.440f), v(-.360f, .080f, -.455f) }, Rad(.009f, .009f, .009f, .009f, .009f, .009f), 6);
    ca.With(dark); ca.Pipe(new[] { v(.10f, .56f, -.440f), v(.12f, .42f, -.505f), v(.10f, .24f, -.505f), v(.08f, .13f, -.450f) }, Rad(.012f, .012f, .012f, .012f), 6);
    // the sea has been at it: a starfish on its shoulder
    var st = Bit(m, "star", "root", .0074f, 320, new Paint(0xd8562e, 0xf08a4a, .15f, 0, 8) { Pattern = (p, n, c) => Mix(c, Hex(0xf8c890), .6f * Smooth(.25f, .5f, Noise(p * 90))) }, .012f); V S0 = v(.300f, .966f, .100f); for (int i = 0; i < 5; i++) { float a = i * Pi * .4f + .3f; st.Limb(S0, S0 + v(MathF.Cos(a) * .070f, i == 1 ? -.004f : 0, MathF.Sin(a) * .070f), .019f, .0075f); }
    // (made as one reads it, left to right; the game's x runs the other way)
    static V Mi(V p) => new V(-p.X, p.Y, p.Z); var turned = new Dictionary<Paint, Paint>();
    Paint Other(Paint a) { if (a == null) return null; if (turned.TryGetValue(a, out var b)) return b; b = new Paint(0, 0, a.Gloss, a.Metal, a.Scale) { A = a.A, B = a.B, Glow = a.Glow, Mix = a.Mix }; if (a.Pattern != null) b.Pattern = (p, n, c) => a.Pattern(Mi(p), Mi(n), c); if (a.GlowAt != null) b.GlowAt = (p, n) => a.GlowAt(Mi(p), Mi(n)); return turned[a] = b; }
    foreach (var part in m.Parts) part.L = part.L.Select(q => (Prim)new Own(Mi(q.C), q.R, p => q.D(Mi(p))) { Bone = q.Bone, Bones = q.Bones, P = Other(q.P), K = q.K, Cut = q.Cut, Ext = q.Ext }).ToList();
    return m; }
  /// <summary>For the picture of the item only (OC_LIT=1 bash sculpt.sh icon OldComputer): the screen with its desktop and a window on it.</summary>
  static Paint OcLit() => new Paint(0x14807c, 0x14807c, .2f, 0, 3) { Glow = .55f, Pattern = (p, n, c) => {
    float x = (p.X - OcScreen.X) / OcHalf.X * 320 + 320, y = 240 - (p.Y - OcScreen.Y) / OcHalf.Y * 240; bool In(float a, float b, float w, float h) => x >= a && y >= b && x < a + w && y < b + h;
    if (y > 446) return Hex(In(10, 452, 96, 24) ? 0xe8e8e2 : In(16, 456, 20, 16) ? 0xe8542c : 0xc4c4be); if (In(200, 90, 360, 270)) { if (In(208, 98, 344, 34)) return Hex(In(516, 104, 28, 22) ? 0xc4c4be : 0x1c3cb0); if (!In(212, 142, 336, 208)) return Hex(0xc4c4be); if (y > 290 + 8 * MathF.Sin(x * .06f)) return Hex(0x2a6cd8); if (In(330, 262, 110, 24)) return Hex(0x9a5a24); if (x > 384 && x < 384 + (y - 160) * .7f && y < 252) return Hex(0xf0583a); if (In(374, 158, 9, 104)) return Hex(0x5a3418); return Hex(0xa8dcf8); }
    for (int i = 0; i < 3; i++) if (In(48, 40 + i * 120, 64, 60)) return Hex(new[] { 0xf4d060, 0xb8c8d0, 0x46c040 }[i]); return c; } };
  static readonly Paint ke0 = new Paint(0xe9e1ca, 0xf4eeda, .3f, 0, 6) { Pattern = (p, n, c) => Mix(c, Hex(0xb3a582), .5f * Smooth(.1f, .5f, Noise(p * 40))) };
}
}
