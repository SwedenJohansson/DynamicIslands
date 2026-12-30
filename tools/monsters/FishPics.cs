using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Numerics;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion;
namespace Sculpt {
/// <summary>sculpt fish [-draft] [-build] name...|all : the new fish (Models/Fish1.cs to Fish3.cs), each raw and grilled: fish_sheet.jpg (from the side, the front quarter and above) and
/// fish_icons.jpg; build also writes the mod's files and the inventory pictures.</summary>
public static class FishPics {
  static readonly string[] Names = { "ZebraPerch", "Parrotfish", "Lionfish", "BluefinTuna", "Moonfish", "Sardine", "Anchovy", "Cod", "Haddock", "SeaBass", "RedSnapper", "Flounder", "Mullet", "Garfish", "Butterfish", "MahiMahi", "Grouper", "Barracuda", "Swordfish" };
  static Bitmap Shot(Done d, V dir, int w, int h) { var r = new Render(w, h) { Floor = false, Back = new V(.30f, .36f, .40f), Sun = V.Normalize(new V(1, .75f, .5f)), SunCol = new V(4.1f, 3.9f, 3.5f), Sky = new V(.95f, 1.02f, 1.12f) }; r.Put(d, null, null, V.Zero, Q.Identity); dir = V.Normalize(dir); V c = (d.Mn + d.Mx) / 2; return r.Shot(c + dir * 3.0f, c, 17.5f); }
  /// <summary>As light as Raft's own pictures.</summary>
  internal static Bitmap Bright(Bitmap b) { for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) { var c = b.GetPixel(x, y); if (c.A == 0) continue; int L(int v) => Math.Min(255, (int)(255 * Math.Pow(v / 255.0, .80) * 1.06)); b.SetPixel(x, y, Color.FromArgb(c.A, L(c.R), L(c.G), L(c.B))); } return b; }
  public static int Run(string[] a) { bool draft = a.Contains("-draft"), build = a.Contains("-build"); var pick = Names.Where(n => a.Contains("all") || a.Contains(n)).ToArray(); if (pick.Length == 0) { Console.WriteLine("fish: " + string.Join(" ", Names)); return 1; } const int W = 380, H = 300, Per = 2;
    int rows = (pick.Length + Per - 1) / Per; using var sheet = new Bitmap(Per * W * 6, rows * H); using var g = Graphics.FromImage(sheet); using var icons = new Bitmap(6 * 140, (pick.Length + 2) / 3 * 160); using var ig = Graphics.FromImage(icons); ig.Clear(Color.FromArgb(120, 92, 62)); ig.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; using var font = new Font("Segoe UI", 11);
    for (int i = 0; i < pick.Length; i++) for (int k = 0; k < 2; k++) { string n = "Fish" + pick[i] + (k == 1 ? "Cooked" : ""); Done d = Baker.Make(Program.All.First(m => m.Item1 == n).Item2(), draft); int x = (i % Per * 6 + k * 3) * W, y = i / Per * H;
      using (var p = Shot(d, new V(1, .04f, 0), W, H)) g.DrawImage(p, x, y, W, H); using (var p = Shot(d, new V(.75f, .42f, .85f), W, H)) g.DrawImage(p, x + W, y, W, H); using (var p = Shot(d, new V(.02f, 1, 0), W, H)) g.DrawImage(p, x + 2 * W, y, W, H); g.DrawString(pick[i] + (k == 1 ? ", grilled" : ""), font, Brushes.White, x + 6, y + 4);
      using (var b = Bright(Program.Icon(d, new V(1, .16f, .22f), d.Mx.Y - d.Mn.Y < .37f ? 36 : 14, 256))) { if (build) { d.Save(Program.Mod); b.Save(Path.Combine(Program.Mod, n + "_i.png")); } ig.DrawImage(b, (i % 3 * 2 + k) * 140 + 5, i / 3 * 160 + 4, 130, 130); if (k == 0) ig.DrawString(pick[i], font, Brushes.White, i % 3 * 280 + 8, i / 3 * 160 + 134); } }
    Done.Jpeg(sheet, Path.Combine(Program.Out, "fish_sheet.jpg"), 92); Done.Jpeg(icons, Path.Combine(Program.Out, "fish_icons.jpg"), 92); return 0; }
}
}
