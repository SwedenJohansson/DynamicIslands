using System; using System.Collections.Generic; using System.Linq; using System.Numerics;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion; using static Sculpt.M;
namespace Sculpt {
/// <summary>The pixel frame (OldComputerFrame.cs): a standing frame of driftwood for a picture painted on the old computer; a unit wide on y = 0, the front to +z. The picture is a sheet of its own in the game: middle PfMid, half PfHalf, leaning back by PfLean degrees (the same numbers stand in OldComputerFrame.cs).</summary>
public static partial class Models {
  const float PfLean = 9; static readonly V PfMid = v(0, .372f, .0245f); static readonly Vector2 PfHalf = new Vector2(.402f, .268f);
  public static Model PixelFrame() {
    var m = Trophy("PixelFrame"); m.AoFar = .10f; m.Low = .8f; Q q = Eul(-PfLean, 0, 0); V O = v(0, .010f, .060f); V P(float x, float y, float z) => O + V.Transform(v(x, y, z), q); var wx = Wood(0x8a5a30, 0xb98850, 0x46290f, v(1, 0, 0), .13f, 4); var wy = Wood(0x8a5a30, 0xb98850, 0x46290f, V.Transform(v(0, 1, 0), q), .13f, 9); var dark = Plain(0x3a2a1c, 0x4c3826, .2f);
    // four boards, the lying ones over the standing ones, a bevel to the picture
    var a = Bit(m, "boards", "root", .0085f, 1300, wx, .003f); a.Block(P(0, .050f, 0), v(.500f, .049f, .026f), q, .010f); a.Block(P(0, .680f, 0), v(.500f, .049f, .026f), q, .010f); a.With(wy); a.Block(P(-.445f, .365f, -.003f), v(.047f, .290f, .022f), q, .008f); a.Block(P(.445f, .365f, -.003f), v(.047f, .290f, .022f), q, .008f);
    // brass squares on the corners, like large dots of a picture
    var br = Bit(m, "corners", "root", .0060f, 420, new Paint(0xb98a34, 0xe8c26a, .72f, .8f, 9), .001f); for (int i = 0; i < 4; i++) { float sx = i % 2 == 0 ? -1 : 1, y = i < 2 ? .050f : .680f, o = i < 2 ? -1 : 1; br.Block(P(sx * .462f, y, .026f), v(.022f, .022f, .007f), q, .002f); br.Block(P(sx * .418f, y, .026f), v(.010f, .010f, .006f), q, .002f); br.Block(P(sx * .462f, y - o * .044f, .024f), v(.010f, .010f, .008f), q, .002f); }
    var pb = Bit(m, "canvas", "root", .0090f, 200, Environment.GetEnvironmentVariable("OC_LIT") == "1" ? PfSea(q, O) : new Paint(0xd8d0bc, 0xe6dfcc, .1f, 0, 30), .001f); pb.Block(P(0, .365f, -.004f), v(.415f, .280f, .010f), q, .002f);
    var bk = Bit(m, "leg", "root", .0085f, 420, dark, .003f); bk.Block(P(0, .365f, -.022f), v(.420f, .285f, .006f), q, .003f); Q l = Eul(20, 0, 0); bk.Block(v(0, .262f, -.150f), v(.050f, .262f, .012f), l, .005f); bk.Rod(P(-.070f, .520f, -.036f), P(.070f, .520f, -.036f), .012f, .003f);
    // a loop of cord on a nail, for the look
    var co = Bit(m, "cord", "root", .0062f, 220, new Paint(0xb8a272, 0xdccb9c, .1f, 0, 40), .002f); co.Pipe(new[] { P(-.200f, .722f, 0), P(-.110f, .748f, -.004f), P(0, .756f, -.006f), P(.110f, .748f, -.004f), P(.200f, .722f, 0) }, Rad(.008f, .008f, .008f, .008f, .008f), 6); return m; }
  static Paint PfSea(Q q, V o) => new Paint(0x48a8e4, 0x48a8e4, .1f, 0, 3) { Pattern = (p, n, c) => { V k = V.Transform(p - o, Q.Inverse(q)); int x = (int)MathF.Floor((k.X + .402f) / .804f * 24), y = (int)MathF.Floor((k.Y - .097f) / .536f * 16); int d = (x - 17) * (x - 17) + (y - 11) * (y - 11); if (y < 5) return Hex((x + y * 3) % 7 == 0 ? 0x5c98e0 : 0x1c5cb0); if (x >= 6 && x <= 13 && y == 5) return Hex(0x8a4a1c); if (x == 9 && y < 13) return Hex(0x5a3418); if (x > 9 && x < 9 + (14 - y) * .6f && y > 6 && y < 13) return Hex(0xe8542c); if (x < 9 && x > 9 - (13 - y) * .5f && y > 6 && y < 12) return Hex(0xf4f0e0); return Hex(d < 9 ? 0xf8d838 : 0x68c0f0); } };
}
}
