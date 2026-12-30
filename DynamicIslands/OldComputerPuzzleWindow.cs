using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Olga's Locks: a chest with twenty locks, each a riddle of its own. How far it is, and what is on the lock at hand, belongs to the world (PzBook, kept by the host under
	/// "locks"): everybody at a computer sees every move and can take over. What a player does is played here at once and sent as a word (PzBook.Hear); when the
	/// host's answer comes, the level is put as the host has it, with the moves it hasn't heard of on top.
	/// </summary>
	public sealed class PcLocks : PcWindow
	{
		/// <summary>Where the level's picture lies in the window.</summary>
		public const int AX = 6, AY = 60, WW = 524, HH = 410; public const string Key = "locks"; internal const int Soft = 0x505050;
		public enum View { Front, Level, List, End }
		public View Now { get; private set; } public PzLevel Level { get; private set; } public PzBook Book { get; private set; }
		/// <summary>An open lock, played again for fun: nothing is sent.</summary>
		public bool Again { get; private set; }
		sealed class Sent { public int No; public string Move; } readonly List<Sent> mine = new List<Sent>(); static int number;
		string read; float looked, t, shut, party; int held = -1, tries, wave; string word = ""; bool toldEnd;

		public PcLocks()
		{
			Icon = Key; Title = "Olga's Locks"; W = WW; H = HH; Book = new PzBook { Seed = 1 };
			Menus.Add(new PcMenu("Game", () => new List<PcItem> { new PcItem("Go on", () => Go(Book.Done + 1), null, false, Book.All), new PcItem("All the locks", List), new PcItem { Line = true }, new PcItem("Reset level", Reset, null, false, Now != View.Level), new PcItem("Hint", Hint, null, false, Now != View.Level), new PcItem { Line = true }, new PcItem("How to play", Help), new PcItem("Close", () => Os.Close(this)) }));
		}
		void Help() { Os.Open(new PcMessage("Olga's Locks", Key, "Twenty locks, one after the other. All of you work on the same lock: what one does, the others see, and it is kept, also in the middle. Reset level puts a lock back to its start. A hint can be had after a while; it costs nothing but Olga's respect."), this); }

		#region The world's book

		string Me { get { return Os.Host.Player; } }
		void Say(string what) { number++; PzLink.Keep(Os, PzText.Esc(Me) + "|" + number + "|" + what); }
		void Look()
		{
			string s = PzLink.Kept(Os) ?? ""; if (s == read) return; bool first = read == null; read = s; PzBook had = Book, b = PzBook.Read(s); if (b == null) { if (first) { Heard(0); Say("0|1|"); } return; } Book = b; if (b.Done >= 4 && b.Done < 7) PzCabins.Warm(b.Seed); int n; b.Heard.TryGetValue(Me, out n); Heard(n); mine.RemoveAll(m => m.No <= n);
			if (Level == null || Again) return;
			if (Level.No <= b.Done) { mine.Clear(); if (!Level.Solved) { bool other = b.By != Me; if (Level.No == b.Done && b.Last.Length > 0) Level.Load(b.Last); if (!Level.Solved) { Go(Level.No, true); return; } Opened(other ? b.By : null); } return; }
			PzLevel l = b.Now(); foreach (Sent m in mine) l.Play(m.Move); if (l.No != Level.No) { Go(b.Done + 1); return; } string now = l.Save(); if (now == Level.Save()) return; Level.Load(now); if (had.By != b.By || b.By != Me) { word = b.By + " did something."; } tries = Level.Tries; Os.Dirty();
		}
		static void Heard(int n) { if (number < n) number = n; }
		public override void Reread() { Look(); }

		#endregion

		#region Going about

		/// <summary>To a lock: the next one, or one that is open already.</summary>
		public void Go(int no, bool anew = false)
		{
			Leave(); if (no > PzBook.Locks) { Now = View.End; Os.Dirty(); return; } Again = no <= Book.Done; Level = Again ? PzLevels.Make(no) : Book.Now(); if (Again) Level.Begin(Book.Seed); else foreach (Sent m in mine) Level.Play(m.Move); if (Level.Solved) Level.Begin(Book.Seed);
			Level.Os = Os; Level.Win = this; Level.Send = Play; tries = Level.Tries; word = Again ? "This one is open. It is only for fun." : ""; Now = View.Level; Os.Dirty();
		}
		void Leave() { if (Level != null) { Spent(); Level.Gone(); Level.Send = null; } Level = null; shut = 0f; }
		public void List() { Leave(); Now = View.List; Os.Dirty(); }
		public void Play(string move)
		{
			if (Level == null || Level.Solved || !Level.Play(move)) return; int no = Level.No;
			if (!Again) { mine.Add(new Sent { No = number + 1, Move = move }); Say("m|" + no + "|" + move); }
			if (Level == null) return; if (Level.Solved) Opened(null); else if (Level.Tries > tries) { word = no_[(Level.No * 3 + Level.Tries) % no_.Length]; Os.Host.Sound(PcSound.Lose); } else { if (move == "!") word = "Back to the start."; else word = ""; Os.Host.Sound(PcSound.Click); }
			if (Level != null) tries = Level.Tries; Os.Dirty();
		}
		static readonly string[] no_ = { "No. But said with confidence.", "Not that. Olga makes a note of it.", "The lock pretends not to have heard.", "Wrong. Eight arms are clapping, slowly.", "No. Have a biscuit and look again.", "Almost! (Olga says that every time.)", "The lock laughs. It is an ugly sound." };
		/// <summary>by: who did it, when it wasn't this player.</summary>
		void Opened(string by) { shut = .001f; word = by != null ? by + " has opened it!" : ""; Os.Host.Sound(PcSound.Win); Os.Dirty(); }
		void Reset() { if (Level == null) return; Os.Open(new PcMessage("Reset level", "ask", "Start this level over?" + (Again ? "" : " It goes back to its beginning for all of you. Everything else stays."), new PcItem("Start over", Restart), new PcItem("Go on", null)), this); }
		/// <summary>The level as it was at its very start, whatever state it is in.</summary>
		public void Restart() { if (Level == null) return; if (Level.Solved) { Go(Level.No); return; } Level.Begin(Book.Seed); word = "Back to the start."; tries = 0; if (!Again) { mine.Clear(); mine.Add(new Sent { No = number + 1, Move = "!" }); Say("m|" + Level.No + "|!"); } Os.Host.Sound(PcSound.Card); Os.Dirty(); }
		/// <summary>The time spent on this lock, told in portions: hints ripen by it.</summary>
		void Spent() { int n = Math.Min(60, (int)looked); looked = 0f; if (n > 0 && Level != null && !Again) Say("s|" + Level.No + "|" + n); }
		void Hint()
		{
			if (Level == null) return; Spent(); int have = Again ? 3 : Book.Shown; if (!Again && Book.HintIn == 0) { Say("h|" + Level.No + "|"); have = Book.Shown; } string s = ""; for (int i = 0; i < have; i++) s += (i > 0 ? "\n" : "") + (i + 1) + ". " + Level.Hints[i];
			if (!Again && have < 3) s += (have > 0 ? "\n" : "") + "\"" + (have == 0 ? "Think first." : "That will do for now.") + " The next hint is ready in " + Clock(Book.HintIn) + ".\"  - Olga"; Os.Open(new PcMessage("Hints for " + Level.Title, Key, s), this);
		}
		static string Clock(int s) { return s / 60 + ":" + (s % 60).ToString("00"); }
		void Chest() { if (Book.All && Book.ChestAt <= 0f) { Say("c|" + PzBook.Locks + "|" + PzLink.Here(Os)); } }

		#endregion

		#region The hand

		const int BY = 375, BH = 26; static readonly int[] bx = { 6, 108, 192 }, bw = { 98, 80, 80 };
		/// <summary>0 reset, 1 hint, 2 all locks; 3 the big one; 100 + n a lock of the list.</summary>
		int Hit(int x, int y)
		{
			if (Now == View.Level) { if (shut >= .7f && In(x, y, 190, 238, 148, 26)) return 3; for (int i = 0; i < 3; i++) if (In(x, y, bx[i], BY, bw[i], BH)) return i; }
			if (Now == View.Front && In(x, y, 330, 330, 160, 30)) return 3; if (Now == View.Front && In(x, y, 330, 366, 160, 26)) return 2; if (Now == View.End && In(x, y, 330, 372, 184, 28)) return 3; if (Now == View.End && In(x, y, 10, 374, 90, 26)) return 2;
			if (Now == View.List) { for (int i = 0; i < PzBook.Locks; i++) if (In(x, y, 10 + i / 10 * 254, 50 + i % 10 * 31, 248, 28)) return 100 + i; if (Book.All && In(x, y, 196, 372, 132, 28)) return 3; } return -1;
		}
		static bool In(int x, int y, int bx, int by, int bw, int bh) { return x >= bx && y >= by && x < bx + bw && y < by + bh; }
		/// <summary>The buttons that were pressed on the level's picture and are still down, a bit for each: only their coming up belongs to the level.</summary>
		int inside;
		public override void Down(int x, int y, int b, bool twice) { still = 0f; held = Hit(x, y); if (held >= 0) { inside = 0; return; } if (Now == View.Level && Level != null && !Level.Solved && In(x, y, AX, AY, PzLevel.W, PzLevel.H)) { inside |= 1 << b; Level.Down(x - AX, y - AY, b, twice); } }
		public override void Move(int x, int y) { if (inside != 0 && Level != null) Level.Move(x - AX, y - AY); }
		public override void Up(int x, int y, int b)
		{
			if ((inside >> b & 1) != 0) { inside &= ~(1 << b); if (Level != null) Level.Up(x - AX, y - AY, b); return; } int h = held; held = -1; if (h < 0 || Hit(x, y) != h) return; Os.Host.Sound(PcSound.Click);
			if (h == 3) { if (Now == View.End) { if (Book.ChestAt <= 0f) Chest(); else Os.Open(new PcSkies()); } else if (Now == View.List) { Leave(); Now = View.End; } else Go(Book.Done + 1); } else if (h == 2) List(); else if (h == 0) Reset(); else if (h == 1) Hint(); else if (h >= 100) { int no = h - 99; if (no <= Book.Done + 1) Go(no); } Os.Dirty();
		}
		public override void Wheel(int by) { still = 0f; if (Now == View.Level && Level != null) Level.Wheel(by); }
		public override void Press(PcKey k) { still = 0f; if (Now == View.Level && Level != null) { if (!Level.Solved) Level.Press(k); else if (k == PcKey.Enter && shut >= .7f && Again == false) Go(Book.Done + 1); } else if (Now == View.Front && k == PcKey.Enter) Go(Book.Done + 1); }
		public override void Type(char c) { still = 0f; if (Now == View.Level && Level != null && !Level.Solved) Level.Type(c); }
		public override void Closing() { Leave(); }
		/// <summary>Somebody who looks at a lock is thinking: no screen saver over it, and the time until a hint goes on, for ten minutes without a touch.</summary>
		public override bool StaysUp { get { return Now == View.Level && Level != null && !Level.Solved && still < 600f; } } float still;
		public override bool Tick(float dt)
		{
			if (read == null) Look(); still += dt; if (Small) return false; t += dt; bool draw = false; if ((int)(t * 2f) != wave) { wave = (int)(t * 2f); draw = Now != View.Level || shut > 0f && shut < 1f; }
			if (Now == View.Level && Level != null) { if (Level.Solved) { if (shut < 1f) { shut += dt; draw = true; } } else { draw |= Level.Tick(dt); if (!Again) { looked += dt; if (looked >= 45f) Spent(); } } }
			if (Now == View.End && Book.ChestAt > 0f) { party += dt; draw = true; if (!toldEnd) { toldEnd = true; Os.Host.Sound(PcSound.Win); } } return draw;
		}

		#endregion

		#region Its pictures

		/// <summary>Its icon, 32 x 32 or 16 x 16: a lock with an arm of Olga's round it.</summary>
		public static void Badge(PcScreen s, bool little)
		{
			if (little) { s.Oval(3, 0, 10, 12, 0x20242A); s.Oval(5, 2, 6, 8, 0x000000); for (int y = 3; y < 9; y++) for (int x = 6; x < 10; x++) s.Px[y * 16 + x] = 0; s.Fill(1, 7, 14, 9, 0x5A3A08); s.Fill(2, 8, 12, 7, PzArt.Gold); s.Fill(7, 10, 2, 4, 0x2A1A04); return; }
			s.Oval(6, 0, 20, 22, 0x20242A); s.Oval(7, 1, 18, 20, 0x9AA2AA); s.Oval(10, 4, 12, 14, 0x20242A); for (int y = 5; y < 14; y++) for (int x = 11; x < 21; x++) { float dx = (x + .5f - 16f) / 5f, dy = (y + .5f - 11f) / 6f; if (dx * dx + dy * dy < 1f) s.Px[y * 32 + x] = 0; }
			s.Fill(2, 13, 28, 18, 0x5A3A08); s.Fill(3, 14, 26, 16, PzArt.Gold); s.Fill(3, 14, 26, 2, 0xFFF0B0); s.Oval(12, 17, 8, 8, 0x2A1A04); s.Fill(14, 22, 4, 6, 0x2A1A04); foreach (int k in new[] { 5, 3 }) { int c = k == 5 ? 0x5A2468 : 0xA85CB4; s.Line(29, 30, 25, 25, c, k); s.Line(25, 25, 27, 19, c, k); s.Line(27, 19, 24, 16, c, k); }
		}

		public override void Draw(PcScreen g) { switch (Now) { case View.Front: Front_(g); break; case View.List: List_(g); break; case View.End: End_(g); break; default: Level_(g); break; } }

		void Front_(PcScreen g)
		{
			for (int y = 0; y < H; y++) { int k = y * 60 / H; g.Fill(0, y, W, 1, (10 + k / 3) << 16 | (30 + k) << 8 | 70 + k); } for (int i = 0; i < 26; i++) { int x = i * 83 % W, y = (int)((i * 61 + 400 - t * (12 + i % 5 * 6)) % 400 + 400) % 400; g.Oval(x, y, 4 + i % 3 * 2, 4 + i % 3 * 2, 0x3C7CA8); }
			g.Middle(2, 24, W, "Olga's Locks", 0x06203C, true, 4); g.Middle(0, 22, W, "Olga's Locks", 0xFFE070, true, 4); g.Middle(0, 60, W, "or: What does an octopus do with eight arms and nothing to do?", 0x9CD8F8); PzArt.Chest(g, 26, 216, 260, 0f, PzBook.Locks - Book.Done); PzArt.Olga(g, 96, 104, 3, Book.All ? 2 : 0, wave);
			PzArt.Bubble(g, 262, 92, 236, 214); int ty = 104; string[] s = Book.Done == 0 ? new[] { "This computer used to do the books of a", "harbour. I did the harbour's computer.", "", "Then the water came, and everybody left in", "a hurry, and nobody asked the octopus.", "", "So I put the best things of the whole harbour", "into this chest, and locks on it: twenty, for", "I had the time. I still know what is inside.", "I no longer know how to get at it.", "", "You look as if you can count. Shall we?" }
				: Book.All ? new[] { "All twenty! I had twelve speeches ready for", "the case that you give up. Now I need", "a thirteenth.", "", "Come, the chest." } : new[] { "There you are again! I have kept your place.", "", Book.Done + (Book.Done == 1 ? " lock is" : " locks are") + " open, " + (PzBook.Locks - Book.Done) + " to go.", "", "The next one is called", "\"" + PzLevels.TitleOf(Book.Done + 1) + "\".", "", Book.State.Length > 0 ? "It is just as you left it. I haven't touched it." : "Nobody has laid a hand on it yet.", Book.State.Length > 0 ? "(I have looked at it, though.)" : "" };
			foreach (string l in s) { g.Text(276, ty, l); ty += 16; } PcOs.Button(g, 330, 330, 160, 30, Book.All ? "To the chest" : Book.Done == 0 ? "Let me see that lock" : "Go on", held == 3, true); PcOs.Button(g, 330, 366, 160, 26, "All the locks", held == 2);
		}

		void Level_(PcScreen g)
		{
			if (Level == null) return; g.Fill(6, 6, 48, 48, 0x24466A); g.Sunken(6, 6, 48, 48); PzArt.Olga(g, 10, 9, 1, Level.Solved ? 2 : Level.Tries > 0 && word.Length > 0 ? 3 : 0, 0); g.Text(64, 6, "Lock " + Level.No + ":  " + Level.Title, 0, true); g.Right(W - 8, 6, Book.Done + " of " + PzBook.Locks + " open", Soft); int y = 20; foreach (string l in PcFont.Lines(Level.Text, W - 74)) { g.Text(64, y, l, 0x202020); y += 12; }
			g.Sunken(AX, AY, PzLevel.W, PzLevel.H); PcScreen.Place p = g.Go(AX, AY, PzLevel.W, PzLevel.H); Level.Draw(g); g.Back(p); if (shut > 0f) Open_(g);
			PcOs.Button(g, bx[0], BY, bw[0], BH, "Reset level", held == 0); PcOs.Button(g, bx[1], BY, bw[1], BH, "Hint" + (Again ? "" : " (" + Book.Shown + " of 3)"), held == 1); PcOs.Button(g, bx[2], BY, bw[2], BH, "All locks", held == 2); string f = word.Length > 0 ? word : Level.Foot; y = BY + 3; foreach (string l in PcFont.Lines(f, 238).Take(2)) { g.Text(282, y, l, word.Length > 0 ? 0x8A1420 : 0x303030); y += 12; }
		}
		void Open_(PcScreen g)
		{
			if (shut < .5f) return; const int x = 92, y = 130, w = 340, h = 146; g.Raised(x, y, w, h); g.Fill(x + 6, y + 6, w - 12, 20, PcLook.Title); g.Text(x + 14, y + 13, "Lock " + Level.No + " is open", 0xFFFFFF, true); PzArt.Lock(g, x + 14, y + 36, 2, true); int ty = y + 36; if (word.Length > 0) { g.Text(x + 78, ty, word, 0x1E6A2C, true); ty += 14; } foreach (string l in PcFont.Lines(Level.After, w - 92)) { g.Text(x + 78, ty, l); ty += 12; }
			if (shut >= .7f) PcOs.Button(g, 190, 238, 148, 26, Again ? "Go on" : Level.No == PzBook.Locks ? "To the chest!" : "The next lock", held == 3, true);
		}

		void List_(PcScreen g)
		{
			g.Text(12, 10, "The locks of the chest", 0, true, 2); g.Right(W - 10, 12, Book.Done + " of " + PzBook.Locks + " open", 0, true); g.Text(12, 32, "An open one can be played again, for fun.", Soft);
			for (int i = 0; i < PzBook.Locks; i++) { int x = 10 + i / 10 * 254, y = 50 + i % 10 * 31; bool open = i < Book.Done, next = i == Book.Done; if (held == 100 + i) g.Pushed(x, y, 248, 28); else g.Raised(x, y, 248, 28, next ? 0xFFF2B0 : open ? 0xE0EEDC : PcLook.Face); PcScreen.Place p = g.Go(x + 5, y + 1, 26, 26); PzArt.Lock(g, 0, 0, 1, open, open ? 0xC8B060 : next ? PzArt.Gold : 0x9A9A96); g.Back(p); g.Text(x + 36, y + 11, (i + 1) + ".", 0, true); g.Text(x + 56, y + 11, open || next ? PzLevels.TitleOf(i + 1) : "?", open || next ? 0 : PcLook.Shade, next); if (open) g.Right(x + 240, y + 11, "open", 0x1E6A2C); else if (next) g.Right(x + 240, y + 11, Book.State.Length > 0 ? "begun" : "next", 0x8A3010, true); }
			if (Book.All) PcOs.Button(g, 196, 372, 132, 28, "To the chest", held == 3, true); else if (Book.Keys.Count > 0) g.Middle(0, 380, W, Opened_(), Soft);
		}
		string Opened_() { return PcFont.Fit("Opened by " + string.Join(", ", Book.Keys.OrderByDescending(k => k.Value).Select(k => k.Key + " (" + k.Value + ")").ToArray()), W - 30); }

		void End_(PcScreen g)
		{
			bool open = Book.ChestAt > 0f; float lid = open ? Math.Min(1f, party / 1.6f) : 0f; g.Fill(0, 0, W, H, 0x10203C); if (lid > .3f) for (int i = 0; i < 18; i++) { double a = i * Math.PI / 9 + t * .15; int r = (int)(420 * lid); g.Poly(i % 2 == 0 ? 0x1C3460 : 0x152A50, -1, 170, 200, 170 + (int)(Math.Cos(a) * r), 200 + (int)(Math.Sin(a) * r), 170 + (int)(Math.Cos(a + .2) * r), 200 + (int)(Math.Sin(a + .2) * r)); }
			PzArt.Chest(g, 40, 152, 260, lid, 0); PzArt.Olga(g, 330, 212 - (open ? wave % 2 * 6 : 0), 3, open ? 2 : 4, wave); if (lid >= 1f) for (int i = 0; i < 60; i++) { float u = (party * .35f + i * .7549f) % 1f; double a = -Math.PI * (.12 + .76 * (i * .5698 % 1)); int x = 170 + (int)(Math.Cos(a) * u * 260), y = 186 + (int)(Math.Sin(a) * u * 230 + u * u * 190); int[] c = { 0xF8D838, 0xF08A24, 0x48D8E4, 0xF07CC0, 0x60E080 }; if (i % 3 == 0) g.Oval(x, y, 5, 5, c[i % 5]); else g.Fill(x, y, 4, 3, c[i % 5]); }
			g.Middle(2, 16, W, open ? "The chest is open!" : "Twenty locks lie on the floor", 0x04101E, true, 3); g.Middle(0, 14, W, open ? "The chest is open!" : "Twenty locks lie on the floor", 0xFFE070, true, 3);
			string[] s = open ? new[] { "Two things have fallen out of the computer and lie in front of it. (Don't ask how. I am an octopus, not an engineer.)", "And at the bottom there was a disk. It says \"Skies\". It is on this computer now, for all of you, and for ever." } : new[] { "I have waited a long time for somebody to stand here with me. Don't look at me like that, it's the salt water.", "Go on. You do it. I have no hand free." }; int ty = 52; foreach (string l in s) { foreach (string q in PcFont.Lines(l, W - 50)) { g.Middle(0, ty, W, q, 0xE8F0FF); ty += 12; } ty += 5; }
			if (open) { if (Book.Keys.Count > 0) g.Text(12, 338, Opened_(), 0x9CD8F8); g.Text(12, 353, "Hints asked for: " + Book.Hints + (Book.Hints == 0 ? ". Not one! Olga bows, with all eight." : Book.Hints < 10 ? ". Respectable." : ". Olga likes to be asked."), 0x9CD8F8); }
			PcOs.Button(g, 10, 374, 90, 26, "All the locks", held == 2); PcOs.Button(g, 330, 372, 184, 28, open ? "Put in the disk: Skies" : "Open the chest", held == 3, true);
		}

		#endregion
	}

	/// <summary>The way to what the world keeps (IPcHost), and what only the game knows. The offline check puts its own in.</summary>
	public static class PzLink
	{
		public static Func<PcOs, string> Kept = os => os.Host.Kept(PcLocks.Key); public static Action<PcOs, string> Keep = (os, word) => os.Host.Keep(PcLocks.Key, word);
		/// <summary>This world's own dice (the host is asked once, when the first of them opens the game).</summary>
		public static Func<uint> Seed = () => 1;
		/// <summary>How old the world is in hours, and the block of the computer: "hours,block".</summary>
		public static Func<PcOs, string> Here = os => "1,0";
		/// <summary>Skies: the weather or the fireworks asked for. Null: it is on its way; else why not.</summary>
		public static Func<PcOs, string, string> Sky = (os, what) => null;
	}

	/// <summary>Skies, what lay at the bottom of the chest: once a day the weather, and rockets from the computer whenever anybody likes.</summary>
	public sealed class PcSkies : PcWindow
	{
		static readonly string[] what = { "clear", "rain", "fog", "storm" }, says = { "Clear sky", "Soft rain", "Fog", "Big waves" }, burst = { "chrys", "ring", "olga", "all" }, bursts = { "Golden rain", "Rings", "The octopus", "All at once" }; int held = -1; string word = "One order of weather a day. Rockets as many as you like."; float t; int wave;
		static string seen; static bool there;
		/// <summary>Whether this world has it: the chest is open.</summary>
		public static bool There(PcOs os) { string s = PzLink.Kept(os) ?? ""; if (!ReferenceEquals(s, seen) && s != seen) { PzBook b = PzBook.Read(s); there = b != null && b.ChestAt > 0f; } seen = s; return there; }
		public PcSkies() { Icon = "sun"; Title = "Skies"; W = 340; H = 236; }
		static int X(int i) { return 12 + i % 4 * 80; } static int Y(int i) { return i < 4 ? 40 : 134; }
		int Hit(int x, int y) { for (int i = 0; i < 8; i++) if (x >= X(i) && x < X(i) + 76 && y >= Y(i) && y < Y(i) + 66) return i; return -1; }
		public override void Down(int x, int y, int b, bool twice) { held = Hit(x, y); }
		public override void Up(int x, int y, int b) { int h = held; held = -1; if (h < 0 || Hit(x, y) != h) return; string no = PzLink.Sky(Os, h < 4 ? "w " + what[h] : "f " + burst[h - 4]); word = no ?? (h < 4 ? "Ordered: " + says[h].ToLowerInvariant() + ". Allow the sky a moment." : "Whoosh! Look up."); Os.Host.Sound(no == null ? PcSound.Card : PcSound.Ding); Os.Dirty(); }
		public override bool Tick(float dt) { t += dt; if ((int)(t * 3) == wave) return false; wave = (int)(t * 3); return true; }
		public override void Draw(PcScreen g)
		{
			g.Text(12, 14, "The weather", 0, true); g.Groove(84, 18, W - 96); g.Text(12, 114, "Rockets", 0, true); g.Groove(62, 118, W - 74);
			for (int i = 0; i < 8; i++)
			{
				int x = X(i), y = Y(i); if (held == i) g.Pushed(x, y, 76, 66); else g.Raised(x, y, 76, 66); int px = x + 20, py = y + 6; g.Fill(px, py, 36, 36, i == 0 ? 0x5CB4F0 : i == 1 ? 0x7A94A8 : i == 2 ? 0xA8B4B8 : i == 3 ? 0x2A3444 : 0x0C1430); g.Hollow(px, py, 36, 36); PcScreen.Place p = g.Go(px, py, 36, 36);
				if (i == 0) g.Draw(PzArt.Pic("sun"), 2, 2); else if (i == 1 || i == 3) { int c = i == 1 ? 0xE0E8EE : 0x8A94A4; g.Oval(4, 8, 16, 12, c); g.Oval(14, 4, 18, 16, c); g.Fill(8, 14, 20, 6, c); for (int k = 0; k < 4; k++) g.Line(8 + k * 7, 22 + (k + wave) % 3 * 3, 6 + k * 7, 27 + (k + wave) % 3 * 3, 0xB8E0FF, 1); if (i == 3 && wave % 4 == 0) g.Poly(0xFFE84A, -1, 20, 18, 14, 27, 18, 27, 15, 35, 25, 24, 20, 24); } else if (i == 2) { for (int k = 0; k < 5; k++) g.Fill((k * 5 + wave) % 8 - 4, 6 + k * 6, 40, 3, 0xD4DCDE); }
				else if (i == 4 || i == 7) for (int k = 0; k < 12; k++) { double a = k * Math.PI / 6; int r = 6 + wave % 4 * 3; g.Line(18 + (int)(Math.Cos(a) * r * .5), 16 + (int)(Math.Sin(a) * r * .5), 18 + (int)(Math.Cos(a) * r), 16 + (int)(Math.Sin(a) * r), i == 4 ? 0xF8D838 : new[] { 0xF07CC0, 0x48D8E4, 0xF8D838 }[k % 3], 2); } else if (i == 5) for (int k = 0; k < 16; k++) { double a = k * Math.PI / 8; g.Fill(18 + (int)(Math.Cos(a) * 12), 18 + (int)(Math.Sin(a) * 6), 2, 2, 0x48D8E4); g.Fill(18 + (int)(Math.Cos(a) * 7), 18 + (int)(Math.Sin(a) * 12), 2, 2, 0xF07CC0); } else PzArt.Olga(g, -2, -2, 1, 2, wave); g.Back(p);
				g.Middle(x, y + 50, 76, i < 4 ? says[i] : bursts[i - 4]);
			}
			g.Text(12, 212, PcFont.Fit(word, W - 24), 0x303030);
		}
	}
}
