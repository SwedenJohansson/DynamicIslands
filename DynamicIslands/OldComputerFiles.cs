using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>An icon that can be opened: a program, a folder, something to read, or a document of this computer.</summary>
	public sealed class PcThing
	{
		public string Key, Label, Icon; public Action Open; public PcFile File; /// <summary>The place of the disk a document goes to that is dropped on it; -1: none.</summary>
		public int Drop = -1; /// <summary>The folder it lies in (null: the desktop).</summary>
		public PcWindow From; public int X, Y; /// <summary>Its first place on the desktop.</summary>
		public int HomeX = -1, HomeY;
	}

	/// <summary>Icons on a ground: the desktop, or what is in a folder. A click chooses one, two open it, it can be carried away, and the right button has a menu.</summary>
	public sealed class PcShelf
	{
		public const int CellW = 80, CellH = 60; readonly PcOs os; readonly PcWindow of; public Func<List<PcThing>> Things; string chosen; PcThing held; int downX, downY; List<PcThing> laid = new List<PcThing>(); public int W, H, Top;
		public PcShelf(PcOs os, PcWindow of) { this.os = os; this.of = of; }
		public int Count { get { return laid.Count; } }
		public PcThing Chosen { get { return laid.FirstOrDefault(t => t.Key == chosen); } }

		/// <summary>Every icon in its place.</summary>
		public List<PcThing> Lay()
		{
			laid = Things(); if (of != null) { int across = Math.Max(1, W / CellW); for (int i = 0; i < laid.Count; i++) { laid[i].From = of; laid[i].X = i % across * CellW; laid[i].Y = i / across * (CellH + 4) + 4 - Top; } return laid; }
			var free = new List<PcThing>(); var put = new List<PcThing>();
			foreach (PcThing t in laid) { int[] s; if (os.Data.Spots.TryGetValue(t.Key, out s)) { t.X = Math.Min(s[0], PcOs.W - CellW); t.Y = Math.Min(s[1], PcOs.DeskH - CellH); put.Add(t); } else if (t.HomeX >= 0) { t.X = t.HomeX; t.Y = t.HomeY; put.Add(t); } else free.Add(t); }
			// (a new document: the first place where none is, from the third column on)
			foreach (PcThing t in free) { for (int k = 0; ; k++) { int c = 2 + k / 6, r = k % 6; t.X = 8 + c * 86; t.Y = 8 + r * 66; if (t.X > PcOs.W - CellW) { t.X = 8 + k * 7 % 500; t.Y = 200 + k * 5 % 180; break; } if (!put.Any(p => Math.Abs(p.X - t.X) < 60 && Math.Abs(p.Y - t.Y) < 52)) break; } put.Add(t); } return laid;
		}
		/// <summary>The place for this icon nearest to there where it lies on no other one.</summary>
		internal static int[] Room(PcOs os, string key, int x, int y)
		{
			x = Math.Max(0, Math.Min(PcOs.W - CellW, x)); y = Math.Max(0, Math.Min(PcOs.DeskH - CellH, y)); List<PcThing> all = new PcShelf(os, null) { Things = () => PcShelves.Desktop(os) }.Lay();
			for (int far = 0; far < 500; far += 10) for (int i = 0; i < (far == 0 ? 1 : 16); i++) { int a = x + (int)(Math.Cos(i * Math.PI / 8) * far), b = y + (int)(Math.Sin(i * Math.PI / 8) * far); if (a < 0 || b < 0 || a > PcOs.W - CellW || b > PcOs.DeskH - CellH) continue; if (!all.Any(t => t.Key != key && Math.Abs(t.X - a) < 72 && Math.Abs(t.Y - b) < 56)) return new[] { a, b }; }
			return new[] { x, y };
		}
		public PcThing At(int x, int y) { Lay(); for (int i = laid.Count - 1; i >= 0; i--) { PcThing t = laid[i]; if (x >= t.X + 14 && x < t.X + CellW - 14 && y >= t.Y && y < t.Y + 36 || x >= t.X + 4 && x < t.X + CellW - 4 && y >= t.Y + 36 && y < t.Y + CellH) return t; } return null; }

		public void Down(int x, int y, int b, bool twice)
		{
			PcThing t = At(x, y); held = null; string was = chosen; chosen = t != null ? t.Key : null; if (b == 1) { os.Popup(t != null ? MenuOf(t) : Ground()); return; } if (b != 0 || t == null) return;
			if (twice && was == chosen) { Open(t); return; } held = t; downX = x; downY = y;
		}
		public void Move(int x, int y) { if (held == null || Math.Abs(x - downX) + Math.Abs(y - downY) < 5) return; PcThing t = held; held = null; if (of != null && t.File == null) return; os.Carry(t, downX - t.X, downY - t.Y); }
		public void Up() { held = null; }
		public void Press(PcKey k)
		{
			Lay(); PcThing t = Chosen; if (k == PcKey.Enter && t != null) Open(t); else if (k == PcKey.Delete && t != null) { if (t.File != null) Bin(t.File); else os.Host.Sound(PcSound.Ding); } else if (k == PcKey.F2 && t != null && t.File != null) PcAsk.Rename(os, of, t.File);
			else if (k == PcKey.Left || k == PcKey.Right || k == PcKey.Up || k == PcKey.Down) { int dx = k == PcKey.Left ? -1 : k == PcKey.Right ? 1 : 0, dy = k == PcKey.Up ? -1 : k == PcKey.Down ? 1 : 0; PcThing best = null; int least = int.MaxValue; if (t == null) best = laid.FirstOrDefault(); else foreach (PcThing o in laid) { int a = (o.X - t.X) * dx + (o.Y - t.Y) * dy, c = Math.Abs((o.X - t.X) * dy) + Math.Abs((o.Y - t.Y) * dx); if (o == t || a <= 8) continue; if (a + 3 * c < least) { least = a + 3 * c; best = o; } } if (best != null) chosen = best.Key; os.Dirty(); }
		}
		void Open(PcThing t) { os.Host.Sound(PcSound.Click); if (t.File != null && t.File.Place == PcFile.Bin) { PcFile f = t.File; os.Say(of, "Recycle Bin", "bin", "\"" + f.Name + "\" lies in the bin. Put it back to open it?", new PcItem("Put back", () => { os.Move(f, f.From); }), new PcItem("Cancel", null)); return; } if (t.Open != null) os.Soon(t.Open); }
		void Bin(PcFile f) { if (f.Place == PcFile.Bin) PcBin.AskErase(os, of, new[] { f }); else { os.Move(f, PcFile.Bin); os.Host.Sound(PcSound.Card); } }

		List<PcItem> MenuOf(PcThing t)
		{
			PcFile f = t.File; if (f == null) { var o = new List<PcItem> { new PcItem("Open", () => Open(t)) }; if (t.Drop == PcFile.Bin) o.Add(new PcItem("Empty the bin", () => PcBin.AskErase(os, null, os.Data.In(PcFile.Bin).ToArray()))); return o; }
			if (f.Place == PcFile.Bin) return new List<PcItem> { new PcItem("Put it back", () => os.Move(f, f.From)), new PcItem { Line = true }, new PcItem("Throw it overboard", () => Bin(f), "Del") };
			var l = new List<PcItem> { new PcItem("Open", () => Open(t)), new PcItem("Rename...", () => PcAsk.Rename(os, of, f), "F2"), new PcItem("Copy", () => Double(f)) }; if (f.Picture) l.Add(new PcItem("Put on the desktop's wall", () => { os.Data.Set.Own = f.Id; os.SetChanged(); }, null, os.Data.Set.Own == f.Id)); List<PcItem> sends = PcNear.Sends(os, of, f);
			l.Add(new PcItem(f.Place == PcFile.Desktop ? "Move to My Documents" : "Move to the desktop", () => os.Move(f, f.Place == PcFile.Desktop ? PcFile.Documents : PcFile.Desktop))); if (sends.Count > 0) { l.Add(new PcItem { Line = true }); l.AddRange(sends); } l.Add(new PcItem { Line = true }); l.Add(new PcItem("Delete", () => Bin(f), "Del")); return l;
		}
		void Double(PcFile f) { PcFile n = f.Copy(); n.Id = os.Data.NextId; n.Stamp = 1; n.Name = os.Data.Free(n.Place, f.Name); n.By = PcData.Name(os.Host.Player); os.Store(n, of); }
		List<PcItem> Ground()
		{
			int p = of != null ? of.Takes : PcFile.Desktop; var l = new List<PcItem>(); if (p == PcFile.Bin) { l.Add(new PcItem("Empty the bin", () => PcBin.AskErase(os, of, os.Data.In(PcFile.Bin).ToArray()))); return l; }
			if (p >= 0) { l.Add(new PcItem("New text document", () => New(p, false))); l.Add(new PcItem("New picture", () => New(p, true))); } if (of != null) { if (p < 0) l.Add(new PcItem("Nothing can be put here", null, null, false, true)); return l; }
			l.Add(new PcItem { Line = true }); l.Add(new PcItem("Tidy up the icons", os.Tidy)); l.Add(new PcItem("Control panel", () => os.Open("panel"))); l.Add(new PcItem { Line = true }); l.Add(new PcItem("Starry night", os.Rest)); return l;
		}
		/// <summary>A new, empty document; it asks for its name at once.</summary>
		void New(int place, bool picture)
		{
			var f = new PcFile { Id = os.Data.NextId, Picture = picture, Place = place, From = place == PcFile.Documents ? 1 : 0, By = PcData.Name(os.Host.Player), Name = os.Data.Free(place, picture ? "New picture.pic" : "New text.txt") }; if (picture) f.Dots = new byte[PcData.PictureW * PcData.PictureH]; if (!os.Store(f, of)) return; chosen = "f" + f.Id; PcAsk.Rename(os, of, f);
		}

		public void Draw(PcScreen g, bool front)
		{
			Lay(); foreach (PcThing t in laid)
			{
				if (t.Y > PcOs.H || t.Y < -CellH || of == null && t.Key == os.Taken) continue; bool on = t.Key == chosen; g.Draw(PcArt.Icon(t.Icon), t.X + 24, t.Y + 2); if (on) g.Dither(t.X + 24, t.Y + 2, 32, 32, PcLook.Chosen); List<string> lines = Broken(t.Label); int wide = lines.Max(l => PcFont.Wide(l)), n = lines.Count;
				if (on) { g.Fill(t.X + 40 - wide / 2 - 3, t.Y + 37, wide + 5, n * 10 + 3, front ? PcLook.Chosen : PcLook.Shade); if (front) g.Dotted(t.X + 40 - wide / 2 - 3, t.Y + 37, wide + 5, n * 10 + 3, 0xE8E27A); } for (int i = 0; i < n; i++) { if (of == null && !on && (os.Data.Set.Paper != 0 || os.Data.Set.Own != 0)) g.Middle(t.X + 1, t.Y + 41 + i * 10, CellW, lines[i], 0x101418); g.Middle(t.X, t.Y + 40 + i * 10, CellW, lines[i], on || of == null ? 0xFFFFFF : 0); }
			}
		}
		/// <summary>A label in two lines at most.</summary>
		static List<string> Broken(string s) { const int Most = 78; if (PcFont.Wide(s) <= Most) return new List<string> { s }; List<string> l = PcFont.Lines(s, Most); if (l.Count == 1) return new List<string> { PcFont.Fit(s, Most) }; return new List<string> { PcFont.Fit(l[0], Most), PcFont.Fit(l.Count > 2 ? l[1] + " " + l[2] : l[1], Most) }; }
	}

	/// <summary>A folder in its window: a place of the disk (My Documents, the bin), or a fixed one with things in it.</summary>
	public class PcFolder : PcWindow
	{
		protected readonly PcShelf Shelf; readonly int place; readonly Func<PcOs, List<PcThing>> fixedOnes; int held = -1;
		public PcFolder(PcOs os, string title, string icon, int place, Func<PcOs, List<PcThing>> things = null)
		{
			Title = title; Icon = icon; this.place = place; fixedOnes = things; W = 4 * PcShelf.CellW + 22; H = 3 * (PcShelf.CellH + 4) + 30; Shelf = new PcShelf(os, this) { W = W - 22, H = H - 26 }; Shelf.Things = () => All(os);
		}
		public override int Takes { get { return place; } }
		public List<PcThing> Icons { get { return Shelf.Lay(); } }
		protected virtual List<PcThing> All(PcOs os) { var l = fixedOnes != null ? fixedOnes(os) : new List<PcThing>(); if (place >= 0) l.AddRange(PcShelves.FilesIn(os, place)); return l; }
		int Tall { get { int across = Shelf.W / PcShelf.CellW; return (Shelf.Count + across - 1) / across * (PcShelf.CellH + 4) + 8; } }
		void Hold() { Shelf.Top = Math.Max(0, Math.Min(Shelf.Top, Tall - Shelf.H)); }
		public override void Down(int x, int y, int b, bool twice) { if (x >= W - 20) { held = y < H / 2 ? 0 : 1; Shelf.Top += (held == 0 ? -1 : 1) * (PcShelf.CellH + 4); Hold(); return; } if (y < H - 22) Shelf.Down(x - 4, y - 4, b, twice); }
		public override void Move(int x, int y) { Shelf.Move(x - 4, y - 4); }
		public override void Up(int x, int y, int b) { held = -1; Shelf.Up(); }
		public override void Wheel(int by) { Shelf.Top -= by * 32; Hold(); }
		public override void Press(PcKey k) { Shelf.Press(k); }
		protected virtual string Foot(int n) { return n == 0 ? "Empty as the horizon" : n == 1 ? "1 thing" : n + " things"; }
		public override void Draw(PcScreen g)
		{
			int h = H - 26; Shelf.Lay(); Hold(); g.Fill(4, 4, W - 8, h, 0xFFFFFF); g.Sunken(4, 4, W - 8, h); PcScreen.Place p = g.Go(4, 4, W - 24, h); Shelf.Draw(g, Front); g.Back(p); PcLists.Bar(g, W - 20, 4, h, Shelf.Top, Tall, Shelf.H);
			g.Text(6, H - 14, Foot(Shelf.Count), PcLook.Shade); if (place >= 0) g.Right(W - 6, H - 14, "Disk: " + Math.Min(100, (Os.Data.Used * 100 + PcData.DiskMost - 1) / PcData.DiskMost) + "% full, " + Os.Data.Files.Count + " of " + PcData.FilesMost, PcLook.Shade);
		}
	}

	/// <summary>The recycle bin: what was deleted, and a shark that stays.</summary>
	public sealed class PcBin : PcFolder
	{
		int asked;
		public PcBin(PcOs os) : base(os, "Recycle Bin", "bin", PcFile.Bin) { Menus.Add(new PcMenu("File", () => new List<PcItem> { new PcItem("Put it back", Back, null, false, Shelf.Chosen == null), new PcItem("Put everything back", () => { foreach (PcFile f in Os.Data.In(PcFile.Bin).ToArray()) Os.Move(f, f.From); }, null, false, !Os.Data.In(PcFile.Bin).Any()), new PcItem("Empty the bin", () => { if (Os.Data.In(PcFile.Bin).Any()) AskErase(Os, this, Os.Data.In(PcFile.Bin).ToArray()); else No(); }), new PcItem { Line = true }, new PcItem("Close", () => Os.AskClose(this)) })); }
		protected override List<PcThing> All(PcOs os) { List<PcThing> l = base.All(os); l.Insert(0, new PcThing { Key = "shark", Label = "1 shark", Icon = "shark", Open = Sorry }); return l; }
		void Sorry() { Os.Say(this, "Recycle Bin", "shark", "It can't be put back: it is already there. Have a look under the raft."); }
		void Back() { PcThing t = Shelf.Chosen; if (t == null) return; if (t.File == null) Sorry(); else Os.Move(t.File, t.File.From); }
		void No() { string[] no = { "The shark is still in use by the sea. Try again later.", "Later has come. The shark says no.", "Please keep your hands out of the bin." }; Os.Say(this, "Recycle Bin", "shark", no[Math.Min(asked++, 2)]); }
		protected override string Foot(int n) { return n == 1 ? "1 thing, 312 kg" : n + " things, one of them alive"; }
		public static void AskErase(PcOs os, PcWindow over, PcFile[] f) { if (f.Length == 0) { os.Say(over, "Recycle Bin", "shark", "Only the shark is in there, and it won't go."); return; } os.Say(over, "Recycle Bin", "bin", (f.Length == 1 ? "\"" + f[0].Name + "\" goes" : f.Length + " documents go") + " overboard and can't be fished up again. Sure?", new PcItem("Overboard", () => { os.Erase(f); os.Host.Sound(PcSound.Eat); }), new PcItem("Cancel", null)); }
	}

	/// <summary>Scroll bars, the same everywhere: two buttons and a knob.</summary>
	public static class PcLists
	{
		public static void Knob(int y, int h, int top, int all, int shown, out int at, out int size) { int way = h - 32; size = Math.Max(12, all <= shown ? way : way * shown / all); at = y + 16 + (all > shown ? (way - size) * top / (all - shown) : 0); }
		public static void Bar(PcScreen g, int x, int y, int h, int top, int all, int shown)
		{
			g.Fill(x, y, 16, h, 0xE4E4E0); g.Raised(x, y, 16, 16); g.Raised(x, y + h - 16, 16, 16); int c = all > shown ? 0 : PcLook.Shade; for (int i = 0; i < 4; i++) { g.Fill(x + 7 - i, y + 5 + i, 1 + 2 * i, 1, c); g.Fill(x + 4 + i, y + h - 10 + i, 7 - 2 * i, 1, c); } if (all <= shown) return; int a, n; Knob(y, h, top, all, shown, out a, out n); g.Raised(x, a, 16, n);
		}
	}

	/// <summary>One line to write in.</summary>
	public sealed class PcField
	{
		public string Text = ""; public int At, Most = PcData.FileNameMost; public bool All; float blink; public bool Lit = true;
		public PcField(string text, bool all = false) { Text = text; At = text.Length; All = all; }
		public void Type(char c) { if (char.IsControl(c)) return; if (All) { Text = ""; At = 0; All = false; } if (Text.Length >= Most) return; Text = Text.Insert(At++, c.ToString()); Lit = true; blink = 0; }
		public bool Press(PcKey k, PcOs os)
		{
			switch (k)
			{
				case PcKey.Left: if (All) At = 0; else if (At > 0) At--; break; case PcKey.Right: if (All) At = Text.Length; else if (At < Text.Length) At++; break; case PcKey.Home: At = 0; break; case PcKey.End: At = Text.Length; break;
				case PcKey.Back: if (All) { Text = ""; At = 0; } else if (At > 0) Text = Text.Remove(--At, 1); break; case PcKey.Delete: if (All) { Text = ""; At = 0; } else if (At < Text.Length) Text = Text.Remove(At, 1); break;
				case PcKey.All: All = true; return true; case PcKey.Copy: os.Host.Copied(Text); return true; case PcKey.Paste: foreach (char c in PcData.Clean(os.Host.Pasted(), 200).Replace('\n', ' ')) Type(c); return true; default: return false;
			}
			All = false; Lit = true; blink = 0; return true;
		}
		public bool Tick(float dt) { blink += dt; if (blink < .5f) return false; blink = 0; Lit = !Lit; return true; }
		public void Down(int x) { All = false; int w = 0; for (At = 0; At < Text.Length; At++) { int n = PcFont.Of(Text[At]).W + 1; if (x < w + n / 2) break; w += n; } Lit = true; blink = 0; }
		public void Draw(PcScreen g, int x, int y, int w, bool front)
		{
			g.Fill(x, y, w, 15, 0xFFFFFF); g.Sunken(x, y, w, 15); PcScreen.Place p = g.Go(x, y, w, 15); int cx = PcFont.Wide(Text.Substring(0, At)), off = Math.Max(0, cx - w + 8); if (All && Text.Length > 0) g.Fill(3, 2, PcFont.Wide(Text) + 1, 12, PcLook.Chosen); g.Text(4 - off, 5, Text, All ? 0xFFFFFF : 0); if (front && Lit && !All) g.Fill(3 - off + cx, 3, 1, 10, 0); g.Back(p);
		}
	}

	/// <summary>A question with one line to answer: a name.</summary>
	public sealed class PcAsk : PcWindow
	{
		readonly string what; readonly PcField line; readonly Func<PcAsk, string, bool> then; int held = -1;
		public PcAsk(string title, string what, string text, Func<PcAsk, string, bool> then) { Title = title; Icon = "notes"; CanShrink = false; this.what = what; this.then = then; line = new PcField(text, true); W = 260; H = 82; }
		public static void Rename(PcOs os, PcWindow over, PcFile f)
		{
			string end = f.Picture ? ".pic" : ".txt", stem = f.Name.EndsWith(end, StringComparison.OrdinalIgnoreCase) ? f.Name.Substring(0, f.Name.Length - end.Length) : f.Name;
			var a = new PcAsk("Rename", "What shall it be called?", stem, (w, s) =>
			{
				PcFile now = os.Data.File(f.Id); if (now == null) return true; s = PcData.FileName(s); if (s.Length == 0) { os.Host.Sound(PcSound.Ding); return false; } if (!s.EndsWith(end, StringComparison.OrdinalIgnoreCase)) s = PcData.FileName(s.Length + end.Length > PcData.FileNameMost ? s.Substring(0, PcData.FileNameMost - end.Length) + end : s + end); if (s == now.Name) return true;
				PcFile o = os.Data.Named(now.Place, s); if (o != null && o.Id != now.Id) { os.Say(w, "Rename", "ask", "There is a \"" + o.Name + "\" here already. Two of a name only quarrel."); return false; } now = now.Copy(); now.Name = s; return os.Store(now, w);
			}); a.line.Most = PcData.FileNameMost - end.Length; os.Open(a, over); if (over == null) { a.X = (PcOs.W - a.OuterW) / 2; a.Y = 150; }
		}
		public override void Draw(PcScreen g) { g.Text(12, 10, what); line.Draw(g, 12, 26, W - 24, Front); PcOs.Button(g, W - 172, H - 30, 76, 21, "OK", held == 0, true); PcOs.Button(g, W - 88, H - 30, 76, 21, "Cancel", held == 1); }
		int Hit(int x, int y) { return y < H - 30 || y >= H - 9 ? -1 : x >= W - 172 && x < W - 96 ? 0 : x >= W - 88 && x < W - 12 ? 1 : -1; }
		public override void Down(int x, int y, int b, bool twice) { held = Hit(x, y); if (y >= 22 && y < 44) { line.Down(x - 16); if (twice) line.All = true; } }
		public override void Up(int x, int y, int b) { int h = held; held = -1; if (h < 0 || Hit(x, y) != h) return; if (h == 1) Os.Close(this); else Go(); }
		public override void Type(char c) { line.Type(c); }
		public override void Press(PcKey k) { if (k == PcKey.Enter) Go(); else line.Press(k, Os); }
		public override bool Tick(float dt) { return Front && line.Tick(dt); }
		public override string Hand(int x, int y) { return y >= 24 && y < 43 && x >= 10 && x < W - 10 ? "text" : null; }
		void Go() { if (then(this, line.Text)) Os.Close(this); }
	}

	/// <summary>Open and Save as: the documents of the desktop or of My Documents, a line for the name, and a look at the one that is chosen.</summary>
	public sealed class PcFileBox : PcWindow
	{
		static int last = PcFile.Documents; readonly bool save, picture; readonly PcField line; readonly Action<PcFile> open; readonly Action<int, string> store; int place, top, chosen, held = -1; const int Rows = 9, RowH = 15, LW = 214;
		string End { get { return picture ? ".pic" : ".txt"; } }
		public PcFileBox(bool picture, Action<PcFile> open) : this(picture) { this.open = open; Title = "Open"; line = new PcField(""); place = last; }
		public PcFileBox(bool picture, string name, int place, Action<int, string> store) : this(picture) { this.store = store; save = true; Title = "Save as"; line = new PcField(name, true); this.place = place; }
		PcFileBox(bool picture) { this.picture = picture; Icon = "disk"; CanShrink = false; W = LW + 146; H = 26 + Rows * RowH + 66; }
		List<PcFile> All { get { return Os.Data.In(place).Where(f => f.Picture == picture).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList(); } }
		public override void Draw(PcScreen g)
		{
			for (int i = 0; i < 2; i++) { int x = 10 + i * 108; if (place == i) { g.Pushed(x, 6, 104, 19); g.Dither(x + 2, 8, 100, 15, 0xFFFFFF); } else g.Raised(x, 6, 104, 19); g.Draw(PcArt.Icon(i == 0 ? "saver" : "docs", true), x + 4, 8); g.Text(x + 24, 12, i == 0 ? "Desktop" : "My Documents"); }
			int ly = 32, lh = Rows * RowH + 2; g.Fill(10, ly, LW, lh, 0xFFFFFF); g.Sunken(10, ly, LW, lh); List<PcFile> l = All; top = Math.Max(0, Math.Min(top, l.Count - Rows)); if (l.Count == 0) g.Middle(10, ly + 40, LW - 16, picture ? "No pictures here yet." : "No texts here yet.", PcLook.Shade);
			for (int i = 0; i < Rows && top + i < l.Count; i++) { PcFile f = l[top + i]; bool on = f.Id == chosen; int y = ly + 1 + i * RowH; if (on) g.Fill(10, y, LW - 16, RowH, PcLook.Chosen); g.Draw(PcArt.Icon(picture ? "picture" : "text", true), 12, y); g.Text(31, y + 4, PcFont.Fit(f.Name, 110), on ? 0xFFFFFF : 0); g.Right(LW - 8, y + 4, PcFont.Fit(f.By, 52), on ? 0xD0D8F0 : PcLook.Shade); } PcLists.Bar(g, 10 + LW - 16, ly, lh, top, l.Count, Rows);
			int px = LW + 26; g.Fill(px, ly, 110, 90, 0xFFFFFF); g.Hollow(px, ly, 110, 90); PcFile c = l.FirstOrDefault(f => f.Id == chosen); if (c != null && picture) { g.Draw(c.Dots, PcData.PictureW, PcData.PictureH, px + 7, ly + 13, PcLook.Sixteen, 4); g.Frame(px + 6, ly + 12, 98, 66, PcLook.Shade); } else if (c != null) { PcScreen.Place p = g.Go(px, ly, 110, 90); int k = 0; foreach (string s in PcFont.Lines(c.Text.Length > 300 ? c.Text.Substring(0, 300) : c.Text, 100).Take(7)) g.Text(5, 5 + 12 * k++, s, 0x505050); g.Back(p); } else g.Middle(px, ly + 40, 110, "(a look at it)", PcLook.Shade);
			int by = ly + lh + 10; g.Text(10, by + 5, "Name:"); line.Draw(g, 48, by, LW - 38, Front); PcOs.Button(g, px, ly + 106, 110, 22, save ? "Save" : "Open", held == 0, true); PcOs.Button(g, px, ly + 134, 110, 22, "Cancel", held == 1);
			g.Text(10, H - 12, save ? "Saved in the computer, for everyone who sits down at it." : l.Count == 1 ? "1 document" : l.Count + " documents", PcLook.Shade);
		}
		int Hit(int x, int y) { return x < LW + 26 || x >= LW + 136 ? -1 : y >= 138 && y < 160 ? 0 : y >= 166 && y < 188 ? 1 : -1; }
		public override void Down(int x, int y, int b, bool twice)
		{
			held = Hit(x, y); if (held >= 0) return; if (y >= 6 && y < 25 && x >= 10 && x < 222) { place = x < 116 ? 0 : 1; last = place; top = 0; chosen = 0; Os.Host.Sound(PcSound.Click); return; } int by = 32 + Rows * RowH + 12; if (y >= by - 2 && y < by + 17) { line.Down(x - 52); return; }
			if (x >= 10 + LW - 16 && x < 12 + LW && y >= 32 && y < 32 + Rows * RowH) { top += y < 32 + Rows * RowH / 2 ? -1 : 1; return; } int r = (y - 33) / RowH; if (y < 33 || r >= Rows || x < 10 || x >= LW) return; List<PcFile> l = All; if (top + r >= l.Count) return; chosen = l[top + r].Id; line.Text = l[top + r].Name; line.At = line.Text.Length; line.All = false; if (twice) Go();
		}
		public override void Up(int x, int y, int b) { int h = held; held = -1; if (h < 0 || Hit(x, y) != h) return; if (h == 1) Os.Close(this); else Go(); }
		public override void Wheel(int by) { top -= by; }
		public override void Type(char c) { line.Type(c); }
		public override void Press(PcKey k)
		{
			if (k == PcKey.Enter) { Go(); return; } if (k == PcKey.Up || k == PcKey.Down) { List<PcFile> l = All; if (l.Count == 0) return; int i = l.FindIndex(f => f.Id == chosen); i = i < 0 ? 0 : Math.Max(0, Math.Min(l.Count - 1, i + (k == PcKey.Up ? -1 : 1))); chosen = l[i].Id; line.Text = l[i].Name; line.At = line.Text.Length; line.All = false; if (i < top) top = i; if (i >= top + Rows) top = i - Rows + 1; return; } line.Press(k, Os);
		}
		public override bool Tick(float dt) { return Front && line.Tick(dt); }
		public override string Hand(int x, int y) { int by = 42 + Rows * RowH; return x >= 46 && x < LW + 12 && y >= by && y < by + 19 ? "text" : null; }
		void Go()
		{
			string n = PcData.FileName(line.Text); if (n.Length == 0) { Os.Host.Sound(PcSound.Ding); return; } if (!n.EndsWith(End, StringComparison.OrdinalIgnoreCase)) n = (n.Length + 4 > PcData.FileNameMost ? n.Substring(0, PcData.FileNameMost - 4) : n) + End;
			PcFile f = Os.Data.Named(place, n); if (!save) { if (f == null || f.Picture != picture) { Os.Say(this, "Open", "ask", "There is no \"" + n + "\" here."); return; } Os.Close(this); open(f); return; }
			last = place; int p = place; if (f == null) { Os.Close(this); store(p, n); return; } if (f.Picture != picture) { Os.Say(this, "Save as", "ask", "That name is taken."); return; }
			Os.Say(this, "Save as", "ask", "There is a \"" + f.Name + "\" by " + f.By + " already. Write over it?", new PcItem("Write over", () => { Os.Close(this); store(p, n); }), new PcItem("Cancel", null));
		}
	}

	/// <summary>A window with a document in it: opened, saved under a name, asked about when it is closed, and never lost when the player is called away.</summary>
	public abstract class PcDocument : PcWindow
	{
		/// <summary>Its number on the disk (0: it has never been saved), its number of saves when it was opened, its name.</summary>
		public int Id, Stamp; public string FileName; public bool Unsaved; bool closing;
		protected abstract bool Picture { get; }
		protected abstract string Program { get; }
		protected abstract void Show(PcFile f);
		/// <summary>What is in it now, into this document.</summary>
		protected abstract void Fill(PcFile f);
		protected abstract void Blank();
		protected abstract bool Nothing { get; }
		string End { get { return Picture ? ".pic" : ".txt"; } }
		protected void Name() { Title = (FileName ?? "untitled") + (Unsaved ? " \u2022" : "") + " - " + Program; }
		protected void Touched() { if (!Unsaved) { Unsaved = true; Name(); } Os.Dirty(); }
		public void Load(PcFile f) { Id = f.Id; Stamp = f.Stamp; FileName = f.Name; Unsaved = false; Show(f); Name(); Os.Dirty(); }
		/// <summary>Something to read that isn't on the disk: saving it asks for a name.</summary>
		public void LoadFixed(string name, PcFile f) { Id = 0; Stamp = 0; FileName = name; Unsaved = false; Show(f); Name(); }

		protected List<PcItem> FileMenu(params PcItem[] more)
		{
			var l = new List<PcItem> { new PcItem("New", () => IfDone(() => { Id = Stamp = 0; FileName = null; Unsaved = false; Blank(); Name(); }), "Ctrl+N"), new PcItem("Open...", AskOpen, "Ctrl+O"), new PcItem("Save", () => Save(), "Ctrl+S"), new PcItem("Save as...", SaveAs) }; if (more.Length > 0) { l.Add(new PcItem { Line = true }); l.AddRange(more); } List<PcItem> sends = Unsaved ? new List<PcItem>() : PcNear.Sends(Os, this, Id > 0 ? Os.Data.File(Id) : null); if (sends.Count > 0) { l.Add(new PcItem { Line = true }); l.AddRange(sends); } l.Add(new PcItem { Line = true }); l.Add(new PcItem("Close", () => Os.AskClose(this))); return l;
		}
		void AskOpen() { IfDone(() => Os.Open(new PcFileBox(Picture, f => { PcDocument o = Os.Windows.OfType<PcDocument>().FirstOrDefault(d => d != this && d.Id == f.Id); if (o != null) Os.Open(f); else Load(f); }), this)); }
		/// <summary>The keys all documents share. True: it was one.</summary>
		protected bool Shared(PcKey k) { if (k == PcKey.Save) Save(); else if (k == PcKey.New) FileMenu()[0].Do(); else if (k == PcKey.Open) AskOpen(); else return false; return true; }

		/// <summary>Goes on at once when nothing would be lost; else it asks.</summary>
		void IfDone(Action then)
		{
			if (!Unsaved || Nothing && Id == 0) { then(); return; }
			Os.Say(this, Program, "ask", "Save the changes to \"" + (FileName ?? "untitled") + "\"?", new PcItem("Save", () => { after = then; Save(); }), new PcItem("Don't save", () => { Unsaved = false; then(); }), new PcItem("Cancel", null));
		}
		Action after;
		void Done() { Unsaved = false; Name(); Os.Dirty(); Action a = after; after = null; if (a != null) a(); }
		public override bool Asks() { if (closing || !Unsaved || Nothing && Id == 0) return false; IfDone(() => { closing = true; Os.Close(this); }); return true; }

		public void Save(bool over = false)
		{
			PcFile f = Id > 0 ? Os.Data.File(Id) : null; if (f == null) { SaveAs(); return; }
			if (f.Stamp != Stamp && !over) { PcFile theirs = f; Action go = after; after = null; Os.Say(this, Program, "ask", "\"" + f.Name + "\" was changed by " + f.By + " meanwhile. Whose shall it be?", new PcItem("Mine", () => { after = go; Save(true); }), new PcItem("Theirs", () => { Load(theirs); if (go != null) go(); }), new PcItem("Keep both", () => { after = go; SaveAs(); })); return; }
			Write(f.Place == PcFile.Bin ? f.From : f.Place, f.Name, f);
		}
		public void SaveAs() { Action a = after; Os.Open(new PcFileBox(Picture, FileName ?? (Picture ? "Picture" : "Text") + End, PcFile.Documents, (p, n) => { after = a; Write(p, n, Os.Data.Named(p, n)); }), this); after = null; }
		bool Write(int place, string name, PcFile over)
		{
			var f = new PcFile { Id = over != null ? over.Id : Os.Data.NextId, Stamp = over != null ? over.Stamp % 99999999 + 1 : 1, Name = name, Place = place, From = place == PcFile.Documents ? 1 : 0, By = PcData.Name(Os.Host.Player), Picture = Picture }; Fill(f); int was = Id, had = Stamp; string named = FileName; Id = f.Id; Stamp = f.Stamp; FileName = f.Name; bool un = Unsaved; Unsaved = false;
			if (!Os.Store(f, this)) { Id = was; Stamp = had; FileName = named; Unsaved = un; after = null; Name(); return false; } Done(); return true;
		}
		/// <summary>Called away: saved in its place, or beside it when somebody else has changed it; what never had a name gets one.</summary>
		public override void Left()
		{
			after = null; if (!Unsaved || Nothing && Id == 0) return; PcFile f = Id > 0 ? Os.Data.File(Id) : null; bool same = f != null && f.Stamp == Stamp; int place = same && f.Place != PcFile.Bin ? f.Place : PcFile.Documents; string name = same ? f.Name : Os.Data.Free(place, FileName ?? (Picture ? "Unsaved picture" : "Unsaved text") + End);
			var n = new PcFile { Id = same ? f.Id : Os.Data.NextId, Name = name, Place = place, From = 1, Picture = Picture, By = PcData.Name(Os.Host.Player) }; Fill(n); if (Os.Data.NoRoom(n) == null) Write(place, name, same ? f : null);
		}
		public override void Reread()
		{
			if (Id == 0) return; PcFile f = Os.Data.File(Id); if (f == null) { Id = Stamp = 0; if (!Nothing) Unsaved = true; Name(); return; } if (f.Name != FileName) { FileName = f.Name; Name(); } if (f.Stamp != Stamp && !Unsaved) { Load(f); }
		}
	}

	/// <summary>The papers for the desktop's wall, drawn in code; 0 is plain with the raft in a corner.</summary>
	public static class PcPapers
	{
		public static readonly string[] Names = { "Plain", "Waves", "Planks", "Palms", "Night sea", "Fish", "Bubbles" };
		static readonly Dictionary<int, uint[]> made = new Dictionary<int, uint[]>();
		public static void Draw(PcScreen g, int which)
		{
			int key = which * 1000003 + PcLook.Desk; uint[] px; if (!made.TryGetValue(key, out px)) { var s = new PcScreen(PcOs.W, PcOs.DeskH); Make(s, which); if (made.Count > 8) made.Clear(); made[key] = px = s.Px; } Buffer.BlockCopy(px, 0, g.Px, 0, px.Length * 4);
		}
		static int Mix(int a, int b, float t) { int r = 0; for (int s = 0; s < 24; s += 8) { int x = a >> s & 255, y = b >> s & 255; r |= (int)(x + (y - x) * t) << s; } return r; }
		static void Make(PcScreen g, int which)
		{
			int W = PcOs.W, H = PcOs.DeskH, d = PcLook.Desk, dark = Mix(d, 0, .18f), pale = Mix(d, 0xFFFFFF, .14f); g.Fill(0, 0, W, H, d); var r = new Random(5);
			switch (which)
			{
				case 0: PcScreen logo = PcArt.Icon("logo"); for (int j = 0; j < 32; j++) for (int i = 0; i < 32; i++) if (logo.Px[j * 32 + i] != 0) g.Fill(400 + i * 4, 300 + j * 4, 3, 3, dark); break;
				case 1: for (int y = 10; y < H + 10; y += 22) for (int x = 0; x < W; x++) { int a = (int)Math.Round(Math.Sin(x * .098 + y / 22 % 2 * 3.14) * 5); g.Fill(x, y + a, 1, 3, pale); g.Fill(x, y + a + 3, 1, 2, dark); } break;
				case 2: for (int j = 0; j * 38 < H; j++) { int y = j * 38; g.Fill(0, y, W, 38, Mix(0x9A6A3C, 0x6E4422, (j * 7 % 5) / 6f)); g.Fill(0, y, W, 1, 0xC0905C); g.Fill(0, y + 36, W, 2, 0x3A2210); int cut = 90 + j * 173 % 460; g.Fill(cut, y, 2, 37, 0x3A2210); g.Fill(cut - 7, y + 17, 3, 3, 0x2A2A2A); g.Fill(cut + 6, y + 17, 3, 3, 0x2A2A2A); for (int k = 0; k < 16; k++) { int x = r.Next(W); g.Fill(x, y + 4 + r.Next(28), 20 + r.Next(60), 1, 0x5C3A1C); } } break;
				case 3: g.Fill(0, 0, W, H, 0xF4B45C); for (int y = 0; y < 300; y++) g.Fill(0, y, W, 1, Mix(0xE8603C, 0xFCD880, y / 300f)); g.Oval(270, 180, 130, 130, 0xFFF2B0); g.Fill(0, 300, W, H - 300, 0x24689C); for (int i = 0; i < 60; i++) { int y = 304 + r.Next(100), w = 8 + r.Next(30); g.Fill(335 - w / 2 + r.Next(-50 + (300 - y) / 4, 50 - (300 - y) / 4), y, w, 1, 0xFCE09C); } g.Poly(0x2C1C30, -1, 0, 454, 0, 400, 120, 384, 260, 410, 330, 454); Palm(g, 150, 396, 170, 34); Palm(g, 90, 404, 120, -24); break;
				case 4: for (int y = 0; y < 330; y++) g.Fill(0, y, W, 1, Mix(0x080C28, 0x28407C, y / 330f)); for (int i = 0; i < 130; i++) { int v = 120 + r.Next(130); g.Fill(r.Next(W), r.Next(300), r.Next(9) == 0 ? 2 : 1, 1, v << 16 | v << 8 | 255); } g.Oval(480, 40, 70, 70, 0xF4F0D8); g.Oval(498, 32, 66, 66, Mix(0x080C28, 0x28407C, .2f)); for (int y = 330; y < H; y++) g.Fill(0, y, W, 1, Mix(0x1C3468, 0x060A20, (y - 330) / 124f)); for (int i = 0; i < 70; i++) g.Fill(r.Next(W), 332 + r.Next(118), 6 + r.Next(26), 1, 0x3C5C9C); g.Draw(PcArt.Icon("logo"), 250, 262, 3); break;
				case 5: for (int j = 0; j < 8; j++) for (int i = 0; i < 9; i++) { int x = i * 76 + j % 2 * 38 - 20, y = j * 60 + 16, c = (i + j) % 3 == 0 ? pale : dark; if ((i + j) % 2 == 0) { g.Oval(x, y, 30, 16, c); g.Poly(c, -1, x + 27, y + 8, x + 40, y, x + 40, y + 16); g.Fill(x + 6, y + 5, 2, 2, d); } else { g.Oval(x + 10, y, 30, 16, c); g.Poly(c, -1, x + 13, y + 8, x, y, x, y + 16); g.Fill(x + 32, y + 5, 2, 2, d); } } break;
				default: for (int i = 0; i < 90; i++) { int s = 6 + r.Next(46), x = r.Next(W) - s / 2, y = r.Next(H) - s / 2; g.Oval(x, y, s, s, i % 2 == 0 ? pale : dark); g.Oval(x + 2, y + 2, s - 4, s - 4, d); if (s > 14) { g.Fill(x + s / 4, y + s / 4, Math.Max(2, s / 9), Math.Max(2, s / 9), pale); } } break;
			}
		}
		static void Palm(PcScreen g, int x, int y, int h, int lean) { int px = x, py = y; for (int k = 1; k <= 12; k++) { int nx = x + lean * k * k / 144, ny = y - h * k / 12; g.Line(px, py, nx, ny, 0x2C1C30, 9 - k / 3); px = nx; py = ny; } for (int k = 0; k < 7; k++) { double a = -3.5 + k * .62; int lx = px, ly = py; for (int s = 1; s <= 8; s++) { int nx = px + (int)(Math.Cos(a) * s * 9), ny = py + (int)(Math.Sin(a) * s * 7) + s * s; g.Line(lx, ly, nx, ny, 0x2C1C30, 8 - s * 3 / 4); lx = nx; ly = ny; } } }
	}
}
