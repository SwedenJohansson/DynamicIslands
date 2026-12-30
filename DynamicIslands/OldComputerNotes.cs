using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>The notepad: a small text editor. Lines break at the page's edge; a part of the text can be chosen, copied, cut and pasted; every change can be taken back.</summary>
	public sealed class PcNotepad : PcDocument
	{
		sealed class Was { public string Text; public int At; }
		const int RowH = 12, PadX = 5; readonly int Rows; /// <summary>Part of another window (a letter): that window; and how many letters it takes.</summary>
		public PcWindow Holder; public int Most = PcData.TextMost; bool Mine { get { return Holder != null ? Holder.Front : Front; } }
		 int Wide { get { return W - 34; } }
		public string Text = ""; /// <summary>The caret, and the other end of what is chosen.</summary>
		public int At, From; int top, goal = -1, slideFrom, slideTop; float blink, scroll; bool shown = true, sliding, choosing; int handX, handY; List<int> starts = new List<int> { 0 };
		readonly List<Was> back = new List<Was>(), forth = new List<Was>(); bool typing;

		protected override bool Picture { get { return false; } }
		protected override string Program { get { return "Notepad"; } }
		protected override bool Nothing { get { return Text.Length == 0; } }
		protected override void Fill(PcFile f) { f.Text = Text; }
		protected override void Show(PcFile f) { Text = f.Text ?? ""; At = From = top = 0; back.Clear(); forth.Clear(); Broken(); Follow(); }
		protected override void Blank() { Show(new PcFile()); }

		public PcNotepad() : this(18, 400) { }
		public PcNotepad(int rows, int wide)
		{
			Icon = "notes"; Rows = rows; W = wide; H = Rows * RowH + 28; Name(); Func<bool> some = () => At != From;
			Menus.Add(new PcMenu("File", () => FileMenu()));
			Menus.Add(new PcMenu("Edit", () => new List<PcItem> { new PcItem("Undo", () => Press(PcKey.Undo), "Ctrl+Z", false, back.Count == 0), new PcItem("Redo", () => Press(PcKey.Redo), "Ctrl+Y", false, forth.Count == 0), new PcItem { Line = true }, new PcItem("Cut", () => Press(PcKey.Cut), "Ctrl+X", false, !some()), new PcItem("Copy", () => Press(PcKey.Copy), "Ctrl+C", false, !some()), new PcItem("Paste", () => Press(PcKey.Paste), "Ctrl+V"), new PcItem { Line = true }, new PcItem("Choose all", () => Press(PcKey.All), "Ctrl+A"), new PcItem("Day and time", () => { string d = PcShelves.Day(Os); Insert((d != null ? "Day " + d + ", " : "") + Os.Host.Clock); }) }));
		}

		#region Lines

		/// <summary>Where each line on the page begins: at a new line, or after the last space that fits.</summary>
		void Broken()
		{
			starts = new List<int> { 0 }; int from = 0, w = 0, space = -1;
			for (int i = 0; i < Text.Length; i++)
			{
				if (Text[i] == '\n') { starts.Add(i + 1); from = i + 1; w = 0; space = -1; continue; }
				w += PcFont.Of(Text[i]).W + 1; if (Text[i] == ' ') { space = i; continue; }
				if (w > Wide && i > from) { int cut = space >= from ? space + 1 : i; starts.Add(cut); from = cut; space = -1; w = 0; for (int k = cut; k <= i; k++) w += PcFont.Of(Text[k]).W + 1; }
			}
		}
		int LineOf(int at) { int a = 0, b = starts.Count - 1; while (a < b) { int m = (a + b + 1) / 2; if (starts[m] <= at) a = m; else b = m - 1; } return a; }
		int EndOf(int l) { if (l + 1 >= starts.Count) return Text.Length; int e = starts[l + 1]; return e > 0 && (Text[e - 1] == '\n' || Text[e - 1] == ' ') ? e - 1 : e; }
		string Of(int l) { return Text.Substring(starts[l], EndOf(l) - starts[l]); }
		int Near(int l, int x) { string s = Of(l); int w = 0; for (int i = 0; i < s.Length; i++) { int n = PcFont.Of(s[i]).W + 1; if (x < w + n / 2) return starts[l] + i; w += n; } return EndOf(l); }
		int XOf(int at) { int l = LineOf(at); return PcFont.Wide(Text.Substring(starts[l], at - starts[l])); }
		void Follow() { int l = LineOf(At); if (l < top) top = l; if (l >= top + Rows) top = l - Rows + 1; Hold(); shown = true; blink = 0; }
		void Hold() { top = Math.Max(0, Math.Min(top, starts.Count - Rows)); }
		static bool Part(char c) { return char.IsLetterOrDigit(c) || c == '_' || c == '\''; }
		int Word(int at, int by) { if (by < 0) { while (at > 0 && !Part(Text[at - 1])) at--; while (at > 0 && Part(Text[at - 1])) at--; } else { while (at < Text.Length && Part(Text[at])) at++; while (at < Text.Length && !Part(Text[at])) at++; } return at; }

		#endregion

		#region Changes

		int A { get { return Math.Min(At, From); } }
		int B { get { return Math.Max(At, From); } }
		public string Chosen { get { return Text.Substring(A, B - A); } }
		void Keep(bool letter) { if (letter && typing) return; typing = letter; back.Add(new Was { Text = Text, At = At }); if (back.Count > 100) back.RemoveAt(0); forth.Clear(); }
		void Go(List<Was> from, List<Was> to) { if (from.Count == 0) { Os.Host.Sound(PcSound.Ding); return; } to.Add(new Was { Text = Text, At = At }); Was w = from[from.Count - 1]; from.RemoveAt(from.Count - 1); Text = w.Text; At = From = Math.Min(w.At, Text.Length); typing = false; Edited(); }
		void Edited() { Broken(); Follow(); goal = -1; Touched(); }
		public void Insert(string s, bool letter = false)
		{
			s = PcData.Clean(s, Most + 1); if (s.Length == 0) return; int room = Most - Text.Length + (B - A);
			if (s.Length > room) { if (room <= 0 || !letter) Os.Say(Holder ?? this, "Notepad", "ask", room <= 0 ? "The page is full: " + Most + " letters. That is a long letter! The next chapter goes in a new document." : "Not all of it fits on the page (" + Most + " letters). The end was left out."); if (room <= 0) return; s = s.Substring(0, room); }
			Keep(letter && At == From); if (s == " " || s == "\n") typing = false; Text = Text.Substring(0, A) + s + Text.Substring(B); At = From = A + s.Length; Edited();
		}
		void Take(int a, int b, bool letter = false) { if (a >= b) return; Keep(letter && b - a == 1); Text = Text.Remove(a, b - a); At = From = a; Edited(); }

		public override void Type(char c) { if (c == '\r') c = '\n'; Insert(c.ToString(), true); }
		public override void Press(PcKey k)
		{
			if (Holder == null && Shared(k)) return; int l = LineOf(At); bool up = false, some = At != From; int was = At;
			switch (k)
			{
				case PcKey.Left: At = some && !Os.Shift ? A : Math.Max(0, At - 1); break; case PcKey.Right: At = some && !Os.Shift ? B : Math.Min(Text.Length, At + 1); break;
				case PcKey.WordLeft: At = Word(At, -1); break; case PcKey.WordRight: At = Word(At, 1); break; case PcKey.Home: At = starts[l]; break; case PcKey.End: At = EndOf(l); break; case PcKey.Top: At = 0; break; case PcKey.Bottom: At = Text.Length; break;
				case PcKey.Up: case PcKey.Down: case PcKey.PageUp: case PcKey.PageDown: if (goal < 0) goal = XOf(At); up = true; int to = l + (k == PcKey.Up ? -1 : k == PcKey.Down ? 1 : k == PcKey.PageUp ? -Rows : Rows); At = to < 0 ? 0 : to >= starts.Count ? Text.Length : Near(to, goal); break;
				case PcKey.Enter: Insert("\n", true); return; case PcKey.Tab: Insert("  "); return;
				case PcKey.Back: if (some) Take(A, B); else Take(Math.Max(0, At - 1), At, true); return; case PcKey.Delete: if (some) Take(A, B); else Take(At, Math.Min(Text.Length, At + 1), true); return;
				case PcKey.Paste: Insert(Os.Host.Pasted()); return; case PcKey.Copy: if (some) Os.Host.Copied(Chosen); return; case PcKey.Cut: if (some) { Os.Host.Copied(Chosen); Take(A, B); } return;
				case PcKey.All: From = 0; At = Text.Length; Os.Dirty(); return; case PcKey.Undo: Go(back, forth); return; case PcKey.Redo: Go(forth, back); return; default: return;
			}
			typing = false; if (!Os.Shift) From = At; if (!up) goal = -1; Follow(); Os.Dirty();
		}

		#endregion

		#region The hand

		int SlideH { get { return Rows * RowH + 6; } }
		public override void Wheel(int by) { top -= by * 3; Hold(); }
		int Place(int x, int y) { int l = top + (int)Math.Floor((y - 7) / (float)RowH); return l < 0 ? 0 : l >= starts.Count ? Text.Length : Near(l, x - 4 - PadX); }
		public override void Down(int x, int y, int b, bool twice)
		{
			if (b == 1) { Os.Popup(Menus[1].Items()); return; } if (b != 0) return;
			if (x >= W - 21) { int a, n; PcLists.Knob(4, SlideH, top, starts.Count, Rows, out a, out n); if (y < 20) top--; else if (y >= SlideH - 12) top++; else if (starts.Count > Rows) { if (y < a) top -= Rows - 1; else if (y >= a + n) top += Rows - 1; else { sliding = true; slideFrom = y; slideTop = top; } } Hold(); return; }
			At = Place(x, y); if (!Os.Shift) From = At; typing = false; goal = -1; shown = true; blink = 0; if (twice && Text.Length > 0) { int s = At, e = At; while (s > 0 && Part(Text[s - 1])) s--; while (e < Text.Length && Part(Text[e])) e++; From = s; At = e; return; } choosing = true; handX = x; handY = y;
		}
		public override void Move(int x, int y) { if (choosing) { handX = x; handY = y; int p = Place(x, y); if (p != At) { At = p; Os.Dirty(); } return; } if (!sliding) return; int a, n; PcLists.Knob(4, SlideH, top, starts.Count, Rows, out a, out n); int way = SlideH - 32 - n; if (way > 0) top = slideTop + (int)Math.Round((y - slideFrom) * (starts.Count - Rows) / (float)way); Hold(); }
		public override void Up(int x, int y, int b) { sliding = choosing = false; }
		public override string Hand(int x, int y) { return x < W - 21 && x > 3 && y > 3 && y < SlideH + 4 ? "text" : null; }
		public override bool Tick(float dt)
		{
			// (held above or below the page: it runs on)
			if (choosing && (handY < 4 || handY > SlideH)) { scroll += dt; if (scroll > .06f) { scroll = 0; top += handY < 4 ? -1 : 1; Hold(); At = Place(handX, Math.Max(8, Math.Min(SlideH - 6, handY))); return true; } }
			blink += dt; if (blink < .5f || !Mine) return false; blink = 0; shown = !shown; return true;
		}

		#endregion

		public override void Draw(PcScreen g)
		{
			int pw = W - 24, ph = SlideH; g.Fill(4, 4, pw + 16, ph, 0xFFFFFF); g.Sunken(4, 4, pw + 16, ph); int l = LineOf(At);
			PcScreen.Place p = g.Go(4, 4, pw, ph);
			for (int i = 0; i < Rows && top + i < starts.Count; i++)
			{
				int n = top + i, y = 5 + i * RowH, s = starts[n], e = EndOf(n); string line = Of(n); g.Text(PadX, y, line); if (A >= B) continue; int a = Math.Max(A, s), b = Math.Min(B, e); if (a > e || B <= s || a > b) continue;
				int x = PadX + PcFont.Wide(Text.Substring(s, a - s)), w = PcFont.Wide(Text.Substring(a, b - a)); bool on = B > e && n + 1 < starts.Count; g.Fill(x - 1, y - 2, w + (on ? 4 : 1), RowH, PcLook.Chosen); g.Text(x, y, Text.Substring(a, b - a), 0xFFFFFF);
			}
			if (shown && Mine && l >= top && l < top + Rows) g.Fill(PadX - 1 + XOf(At), 3 + (l - top) * RowH, 1, 11, 0); g.Back(p); PcLists.Bar(g, W - 20, 4, ph, top, starts.Count, Rows); if (Holder != null) return;
			PcFile f = Id > 0 ? Os.Data.File(Id) : null; g.Text(6, H - 12, "Line " + (l + 1) + " of " + starts.Count + (f != null ? ", saved by " + f.By : ""), PcLook.Shade); g.Right(W - 6, H - 12, Text.Length + " of " + PcData.TextMost + " letters", PcLook.Shade);
		}
	}

	/// <summary>My Raft: what there is to know about the raft, asked anew every few seconds.</summary>
	public sealed class PcRaft : PcWindow
	{
		List<string[]> facts = new List<string[]>(); float wait;
		public PcRaft() { Icon = "raft"; Title = "My Raft"; W = 300; H = 250; }
		public override bool Tick(float dt) { wait -= dt; if (wait > 0) return false; wait = 3f; facts = Os.Host.Facts(); return true; }
		public override void Draw(PcScreen g)
		{
			if (facts.Count == 0) facts = Os.Host.Facts(); g.Fill(4, 4, W - 8, H - 26, 0xFFFFFF); g.Sunken(4, 4, W - 8, H - 26); g.Fill(4, 4, W - 8, 15, PcLook.Face); g.Tile(4, 4, 200, 15); g.Tile(204, 4, W - 208, 15); g.Text(10, 8, "Name"); g.Text(210, 8, "How much");
			for (int i = 0; i < facts.Count && i < 9; i++) { int y = 24 + i * 22; g.Draw(PcArt.Icon(facts[i][0], true), 10, y); g.Text(32, y + 5, PcFont.Fit(facts[i][1], 168)); g.Text(210, y + 5, PcFont.Fit(facts[i][2], W - 216)); } g.Text(6, H - 14, facts.Count + " things, all of them afloat", PcLook.Shade);
		}
	}

	public sealed class PcAbout : PcWindow
	{
		bool held; public PcAbout() { Icon = "about"; Title = "About " + PcOs.Name; CanShrink = false; W = 300; H = 158; }
		public override void Draw(PcScreen g) { g.Fill(12, 12, 72, 72, 0x9CD8F8); g.Hollow(12, 12, 72, 72); g.Draw(PcArt.Icon("logo"), 16, 14, 2); g.Text(100, 14, PcOs.Name, 0, true, 2); g.Text(100, 36, "The salt water edition"); g.Text(100, 52, "Memory: 8 MB, 3 of them seaweed"); g.Text(100, 66, "Belongs to: " + PcFont.Fit(Os.Host.Player, 120)); g.Groove(12, 96, W - 24); g.Text(12, 106, "Keep away from water. (Too late.)", PcLook.Shade); PcOs.Button(g, W - 88, H - 30, 76, 22, "OK", held, true); }
		bool Hit(int x, int y) { return x >= W - 88 && x < W - 12 && y >= H - 30 && y < H - 8; }
		public override void Down(int x, int y, int b, bool twice) { held = Hit(x, y); }
		public override void Up(int x, int y, int b) { bool h = held; held = false; if (h && Hit(x, y)) Os.Close(this); }
		public override void Press(PcKey k) { if (k == PcKey.Enter) Os.Close(this); }
	}

	/// <summary>The best results of every game in this world, or of one.</summary>
	public sealed class PcScores : PcWindow
	{
		readonly PcBook.Board[] of; public PcScores(params string[] only) { of = PcBook.Boards.Where(b => only.Length == 0 || only.Contains(b.Id)).ToArray(); Icon = "scores"; Title = "Best results"; int c = Math.Min(4, of.Length), r = (of.Length + c - 1) / c; W = c * 142 + 12; H = r * 96 + 12; }
		public static string Shown(PcBook.Board b, int v) { return b.Unit == "s" ? v / 60 + ":" + (v % 60).ToString("00") : v.ToString(); }
		public override void Draw(PcScreen g)
		{
			for (int i = 0; i < of.Length; i++) { int x = 10 + i % 4 * 142, y = 10 + i / 4 * 96; g.Fill(x, y, 134, 86, 0xFFFFFF); g.Hollow(x, y, 134, 86); g.Fill(x, y, 134, 14, PcLook.TitleOff); g.Text(x + 5, y + 4, of[i].Title, 0xFFFFFF, true); IList<PcBook.Best> l = Os.Data.Book.In(of[i].Id); for (int k = 0; k < PcBook.BestOf; k++) { int ry = y + 19 + k * 13; g.Text(x + 5, ry, (k + 1) + ".", PcLook.Shade); if (k >= l.Count) { g.Text(x + 18, ry, "-", PcLook.Shade); continue; } g.Text(x + 18, ry, PcFont.Fit(l[k].Name, 74)); g.Right(x + 130, ry, Shown(of[i], l[k].Value), 0, k == 0); } }
		}
	}

	/// <summary>The control panel: colours, the desktop's paper, what comes when nobody is there, and how loud it is.</summary>
	public sealed class PcPanel : PcWindow
	{
		static readonly string[] delays = { "30 s", "1 min", "3 min", "10 min", "never" }; bool loud, test; static readonly PcScreen[] small = new PcScreen[PcSet.Papers]; static int smallFor = -1;
		public PcPanel() { Icon = "panel"; Title = "Control panel"; CanShrink = false; W = 424; H = 296; }
		PcSet S { get { return Os.Data.Set; } }
		static int PX(int i) { return 14 + i % 5 * 80; }
		static int PY(int i) { return 78 + i / 5 * 64; }
		void Box(PcScreen g, int x, int y, int w, int h, string name) { g.Frame(x + 1, y + 1, w, h, 0xFFFFFF); g.Frame(x, y, w, h, PcLook.Shade); int n = PcFont.Wide(name, true); g.Fill(x + 8, y - 4, n + 8, 9, PcLook.Face); g.Text(x + 12, y - 4, name, 0, true); }
		static void Radio(PcScreen g, int x, int y, bool on, string text) { g.Oval(x, y, 11, 11, 0xFFFFFF, PcLook.Shade); if (on) g.Oval(x + 3, y + 3, 5, 5, 0); g.Text(x + 16, y + 2, text); }
		public override void Draw(PcScreen g)
		{
			Box(g, 6, 10, W - 14, 46, "Colours"); for (int i = 0; i < PcSet.Themes; i++) { int x = 14 + i * 66; g.Fill(x, 22, 28, 24, PcLook.Of(i, 0)); g.Fill(x + 5, 27, 18, 14, PcLook.Face); g.Fill(x + 5, 27, 18, 5, PcLook.Of(i, 1)); g.Frame(x, 22, 28, 24, 0); if (S.Theme == i) g.Frame(x - 2, 20, 32, 28, PcLook.Chosen); PcScreen.Place p = g.Go(x + 31, 20, 34, 30); List<string> n = PcFont.Lines(PcLook.ThemeNames[i], 34); for (int k = 0; k < n.Count; k++) g.Text(0, 4 + k * 10 + (n.Count == 1 ? 5 : 0), n[k]); g.Back(p); }
			Box(g, 6, 66, W - 14, 136, "Wallpaper"); if (smallFor != PcLook.Desk) { smallFor = PcLook.Desk; Array.Clear(small, 0, small.Length); }
			for (int i = 0; i < PcSet.Papers; i++) { if (small[i] != null) g.Draw(small[i], PX(i), PY(i)); else g.Fill(PX(i), PY(i), 64, 45, PcLook.Desk); bool on = S.Own == 0 && S.Paper == i; g.Frame(PX(i) - 1, PY(i) - 1, 66, 47, 0); if (on) g.Frame(PX(i) - 3, PY(i) - 3, 70, 51, PcLook.Chosen); g.Middle(PX(i), PY(i) + 50, 64, PcPapers.Names[i], 0, on); }
			PcFile o = S.Own > 0 ? Os.Data.File(S.Own) : null; if (o != null && o.Picture) { g.Draw(o.Dots, PcData.PictureW, PcData.PictureH, PX(7), PY(7), PcLook.Sixteen, 6); g.Frame(PX(7) - 3, PY(7) - 3, 70, 51, PcLook.Chosen); g.Middle(PX(7), PY(7) + 50, 64, PcFont.Fit(o.Name, 74), 0, false); } else { g.Text(PX(7), PY(7) + 4, "Your own: paint one, and", PcLook.Shade); g.Text(PX(7), PY(7) + 16, "choose \"Put on the desktop\"", PcLook.Shade); g.Text(PX(7), PY(7) + 28, "in its File menu.", PcLook.Shade); }
			Box(g, 6, 212, 262, 76, "When nobody is here"); for (int i = 0; i < PcSet.Savers; i++) Radio(g, 14 + i % 2 * 82, 224 + i / 2 * 15, S.Saver == i, PcSaver.Names[i]); PcOs.Button(g, 194, 224, 64, 21, "Look", test); g.Text(14, 264, "After"); for (int i = 0; i < delays.Length; i++) { int x = 46 + i * 44; if (S.Delay == i) { g.Pushed(x, 258, 42, 18); g.Dither(x + 2, 260, 38, 14, 0xFFFFFF); } else g.Raised(x, 258, 42, 18); g.Middle(x, 263, 42, delays[i]); }
			Box(g, 278, 212, W - 286, 76, "Sound"); g.Groove(290, 236, 110); for (int i = 0; i <= 10; i += 5) g.Fill(292 + i * 10, 246, 1, 4, PcLook.Shade); g.Raised(288 + S.Volume * 10, 226, 9, 20); int cy = 262; g.Fill(290, cy, 11, 11, 0xFFFFFF); g.Hollow(290, cy, 11, 11); if (S.Mute) { g.Line(292, cy + 5, 294, cy + 8, 0, 2); g.Line(294, cy + 8, 299, cy + 2, 0, 2); } g.Text(307, cy + 2, "Not a sound");
		}
		void Set() { Os.SetChanged(); }
		/// <summary>The little wallpapers come one a frame: all at once is a long one.</summary>
		public override bool Tick(float dt)
		{
			if (smallFor != PcLook.Desk) return true; int i = Array.IndexOf(small, null); if (i < 0) return false; if (full == null) full = new PcScreen(PcOs.W, PcOs.H); PcPapers.Draw(full, i); var s = new PcScreen(64, 45); for (int y = 0; y < 45; y++) for (int x = 0; x < 64; x++) s.Px[y * 64 + x] = full.Px[y * 10 * 640 + x * 10]; small[i] = s; return true;
		} static PcScreen full;
		public override void Down(int x, int y, int b, bool twice)
		{
			loud = test = false; for (int i = 0; i < PcSet.Themes; i++) if (x >= 14 + i * 66 && x < 78 + i * 66 && y >= 20 && y < 50) { S.Theme = i; Set(); return; }
			for (int i = 0; i < PcSet.Papers; i++) if (x >= PX(i) && x < PX(i) + 64 && y >= PY(i) && y < PY(i) + 60) { S.Paper = i; S.Own = 0; Set(); return; }
			for (int i = 0; i < PcSet.Savers; i++) if (x >= 14 + i % 2 * 82 && x < 92 + i % 2 * 82 && y >= 222 + i / 2 * 15 && y < 237 + i / 2 * 15) { S.Saver = i; Set(); return; }
			for (int i = 0; i < delays.Length; i++) if (x >= 46 + i * 44 && x < 88 + i * 44 && y >= 258 && y < 276) { S.Delay = i; Set(); return; }
			if (x >= 194 && x < 258 && y >= 224 && y < 245) test = true; else if (x >= 284 && x < 404 && y >= 222 && y < 250) { loud = true; Move(x, y); } else if (x >= 288 && x < 400 && y >= 260 && y < 275) { S.Mute = !S.Mute; Set(); Os.Host.Sound(PcSound.Click); }
		}
		public override void Move(int x, int y) { if (!loud) return; int v = Math.Max(0, Math.Min(10, (x - 287) / 10)); if (v != S.Volume) { S.Volume = v; Os.Dirty(); } }
		public override void Up(int x, int y, int b) { if (loud) { Set(); Os.Host.Sound(PcSound.Ding); } loud = false; if (test) { test = false; Os.Rest(); } }
	}
}
