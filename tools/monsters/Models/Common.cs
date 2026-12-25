using System; using System.Collections.Generic; using System.Linq; using System.Numerics;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion; using static Sculpt.M;
namespace Sculpt {
public static partial class Models {
  static V[] Pts(params float[] a) { var r = new V[a.Length / 3]; for (int i = 0; i < r.Length; i++) r[i] = v(a[3 * i], a[3 * i + 1], a[3 * i + 2]); return r; }
  static float[] Rad(params float[] a) => a;
  /// <summary>A barnacle on a surface.</summary>
  static void Barnacle(Part p, V at, V n, float s, Paint shell, Paint hole) { n = V.Normalize(n); p.Blend(s * .35f).With(shell).Limb(at - n * s * .3f, at + n * s * .75f, s, s * .52f); p.Blend(s * .12f).With(hole); p.Add(new Cone(at + n * s * 1.35f, at + n * s * .35f, s * .42f, s * .18f), true); }
  /// <summary>Copies of a limb sculpted at the origin: its joints (names with # for the copy's name) are placed too.</summary>
  static void Limbs(Model m, Part p, string parent, (string name, V at)[] joints, params (string id, bool mirror, float turn, float tilt, V at, float scale)[] set) { p.Original = false; foreach (var s in set) { var c = new Copy { Mirror = s.mirror, Turn = Eul(0, s.turn, s.tilt), Move = s.at, Scale = s.scale, Bone = b => b.Replace("#", s.id) }; string par = parent; foreach (var (name, at) in joints) { string n = name.Replace("#", s.id); m.Bone(n, par, c.To(at)); par = n; } p.Copies.Add(c); } }
  static Func<V, V, V, V> Spots(int col, float scale, float size, float amount = 1) { V c = Hex(col); return (p, n, b) => { V q = Cell(p * scale); return M.Lerp(b, c, amount * (1 - Smooth(size * .7f, size, q.X + .08f * Noise(p * scale * 3)))); }; }
}
}
