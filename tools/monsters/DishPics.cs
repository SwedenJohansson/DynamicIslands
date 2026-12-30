using System; using System.Drawing; using System.IO; using System.Linq; using System.Numerics;
using V = System.Numerics.Vector3; using Q = System.Numerics.Quaternion;
namespace Sculpt {
/// <summary>sculpt dishes [-draft] [-build] name...|all : the ten fish dishes (Models/Dishes1.cs): dish_sheet.jpg (as held, and from above) and dish_icons.jpg; build also writes the mod's files and the inventory pictures.</summary>
public static class DishPics {
  static readonly string[] Names = { "FishCakes", "CodChowder", "SnapperSoup", "GarfishSalad", "FriedFlounder", "GrouperPie", "CoconutMahi", "FishermansStew", "CaptainsSteak", "MoonfishFeast" };
  static Bitmap Shot(Done d, V dir, int w, int h) { var r = new Render(w, h) { Floor = false, Back = new V(.30f, .36f, .40f), Sun = V.Normalize(new V(-.5f, .9f, .6f)), SunCol = new V(4.1f, 3.9f, 3.5f), Sky = new V(.95f, 1.02f, 1.12f) }; r.Put(d, null, null, V.Zero, Q.Identity); dir = V.Normalize(dir); V c = (d.Mn + d.Mx) / 2; return r.Shot(c + dir * 4.0f, c, 20.5f); }
  public static int Run(string[] a) { bool draft = a.Contains("-draft"), build = a.Contains("-build"); var pick = Names.Where(n => a.Contains("all") || a.Contains(n)).ToArray(); if (pick.Length == 0) { Console.WriteLine("dishes: " + string.Join(" ", Names)); return 1; }
    const int W = 560, H = 480; int per = pick.Length > 4 ? 5 : pick.Length, rows = (pick.Length + per - 1) / per; using var sheet = new Bitmap(per * W, rows * H * 2); using var g = Graphics.FromImage(sheet); using var icons = new Bitmap(5 * 160, (pick.Length + 4) / 5 * 180); using var ig = Graphics.FromImage(icons); ig.Clear(Color.FromArgb(120, 92, 62)); ig.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; using var font = new Font("Segoe UI", 12);
    for (int i = 0; i < pick.Length; i++) { string n = "Dish" + pick[i]; Done d = Baker.Make(Program.All.First(m => m.Item1 == n).Item2(), draft); int x = i % per * W, y = i / per * H * 2;
      using (var p = Shot(d, new V(.25f, .62f, 1), W, H)) g.DrawImage(p, x, y, W, H); using (var p = Shot(d, new V(0, 1, .02f), W, H)) g.DrawImage(p, x, y + H, W, H); g.DrawString(pick[i], font, Brushes.White, x + 6, y + 4);
      using (var b = FishPics.Bright(Program.Icon(d, new V(.18f, .85f, 1), 4, 256))) { if (build) { d.Save(Program.Mod); b.Save(Path.Combine(Program.Mod, n + "_i.png")); } ig.DrawImage(b, i % 5 * 160 + 6, i / 5 * 180 + 4, 148, 148); ig.DrawString(pick[i], font, Brushes.White, i % 5 * 160 + 8, i / 5 * 180 + 154); } }
    Done.Jpeg(sheet, Path.Combine(Program.Out, "dish_sheet.jpg"), 92); Done.Jpeg(icons, Path.Combine(Program.Out, "dish_icons.jpg"), 92); return 0; }
}
}
