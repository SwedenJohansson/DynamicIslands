using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>A computer of this world, as the others see it.</summary>
	public sealed class PcPlace { public uint Index; public int Number; /// <summary>Who sits there; "": nobody.</summary>
		public string User = ""; public bool Here; }

	/// <summary>What some programs ask of the world besides IPcHost. A host without it is alone on the sea.</summary>
	public interface IPcMore
	{
		/// <summary>The other players this world knows, here or not.</summary>
		List<string> Names();
		List<PcPlace> Places();
		/// <summary>A copy of a document goes to another computer, as its wallpaper too if wanted. Null, or why it can't.</summary>
		string Send(uint place, PcFile f, bool wall);
		/// <summary>One of the radio's tunes from its beginning; -1: silence.</summary>
		void Play(int tune);
		/// <summary>Seconds into the tune; below 0: none is heard yet.</summary>
		float Playing { get; }
	}

	/// <summary>
	/// The wire between the computers that are on: who sits at another one, and what two of them play against each other. Every word is "from|to|verb|rest"
	/// (IPcHost.Tell "near"; from and to are numbers a computer picks when it starts, to 0: everybody).
	/// </summary>
	public sealed class PcNear
	{
		public sealed class Friend { public int Token; public string Name; internal float Quiet; }
		public const string Key = "near"; const float Every = 4f, Lost = 13f; readonly PcOs os; float wait; public readonly List<Friend> Friends = new List<Friend>(); bool on;
		public PcNear(PcOs os) { this.os = os; }
		public IPcMore More { get { return os.Host as IPcMore; } }
		static string N(int i) { return i.ToString(CultureInfo.InvariantCulture); }
		internal void Say(int to, string verb, string rest = "") { os.Host.Tell(Key, N(os.Token) + "|" + N(to) + "|" + verb + "|" + rest); }
		public Friend Of(int token) { return Friends.FirstOrDefault(f => f.Token == token); }
		IEnumerable<PcDuel> Duels { get { return os.Windows.OfType<PcDuel>().ToList(); } }

		internal bool Tick(float dt)
		{
			on = true; bool less = false; for (int i = Friends.Count - 1; i >= 0; i--) { Friends[i].Quiet += dt; if (Friends[i].Quiet > Lost) { Drop(Friends[i]); less = true; } }
			wait -= dt; if (wait <= 0f) { wait = Every; Say(0, "hi"); } return less;
		}
		void Drop(Friend f) { Friends.Remove(f); foreach (PcDuel d in Duels) d.Gone(f.Token); }
		/// <summary>The player gets up.</summary>
		internal void Bye() { if (on) Say(0, "bye"); on = false; wait = 0f; foreach (Friend f in Friends.ToList()) Drop(f); }

		internal void Heard(string name, string text)
		{
			string[] p = (text ?? "").Split(new[] { '|' }, 4); int from, to; if (p.Length < 4 || !PcFile.Int(p[0], 999999, out from) || !PcFile.Int(p[1], 999999, out to) || from == os.Token || from == 0 || to != 0 && to != os.Token) return;
			Friend f = Of(from); if (p[2] == "bye") { if (f != null) Drop(f); return; } if (f == null) { if (Friends.Count >= 16) return; Friends.Add(f = new Friend { Token = from, Name = PcData.Name(name) }); Say(from, "hi"); } f.Quiet = 0f;
			int bar = p[3].IndexOf('|'), id; string head = bar < 0 ? p[3] : p[3].Substring(0, bar), rest = bar < 0 ? "" : p[3].Substring(bar + 1);
			if (p[2] == "got") { Got(f.Name, p[3]); return; }
			if (p[2] == "hi" || !PcFile.Int(head, 999999, out id)) return;
			if (p[2] == "ask") { Asked(f, id, rest); return; } foreach (PcDuel d in Duels) if (d.Id == id && d.With == from) { d.Word(p[2], rest); return; } if (p[2] == "g") Say(from, "end", N(id));
		}
		void Asked(Friend f, int id, string game)
		{
			PcDuel d = PcDuel.Of(game); if (d == null) return; if (Duels.Any(x => x.Busy) || os.Windows.Any(w => w is PcMessage && w.Title == "Next door")) { Say(f.Token, "no", N(id)); return; }
			os.Awake(); os.Say(null, "Next door", d.Icon, f.Name + " sits at another computer and asks: a round of " + d.Title + "?", new PcItem("Yes!", () => { if (Of(f.Token) == null) { os.Say(null, "Next door", d.Icon, f.Name + " has got up in the meantime."); return; } foreach (PcDuel x in Duels.Where(x => x.GetType() == d.GetType())) os.Close(x); os.Open(d); d.Begin(f, id, true); }), new PcItem("Not now", () => Say(f.Token, "no", N(id))));
		}

		static void Go(PcOs os, PcWindow over, IPcMore m, PcPlace q, PcFile f, bool wall)
		{
			string no = m.Send(q.Index, f, wall); if (no != null) { os.Say(over, "Next door", "near", "Computer " + q.Number + " doesn't take it. " + no); return; } os.Near.Say(0, "got", q.Index.ToString(CultureInfo.InvariantCulture) + "|" + (wall ? "w" : "d") + "|" + f.Name);
			os.Say(over, "Next door", "near", wall ? "\"" + f.Name + "\" is the wallpaper of computer " + q.Number + " now." : "A copy of \"" + f.Name + "\" lies in My Documents on computer " + q.Number + " now.");
		}
		void Got(string who, string rest)
		{
			string[] p = rest.Split(new[] { '|' }, 3); PcPlace me = More != null ? More.Places().FirstOrDefault(x => x.Here) : null; if (p.Length < 3 || me == null || p[0] != me.Index.ToString(CultureInfo.InvariantCulture) || os.Windows.Any(w => w is PcMessage && w.Title == "Next door")) return; string n = PcData.FileName(p[2]);
			os.Say(null, "Next door", "near", p[1] == "w" ? who + " has hung \"" + n + "\" on the wall of this computer." : who + " has sent you \"" + n + "\". It lies in My Documents.");
		}

		/// <summary>Menu lines that send a copy of this document to another computer (none: there is no other).</summary>
		public static List<PcItem> Sends(PcOs os, PcWindow over, PcFile f)
		{
			var l = new List<PcItem>(); IPcMore m = os.Host as IPcMore; if (m == null || f == null || f.Id == 0) return l; List<PcPlace> all = m.Places().Where(p => !p.Here).Take(4).ToList();
			foreach (PcPlace p in all) { PcPlace q = p; l.Add(new PcItem("Send to computer " + p.Number, () => Go(os, over, m, q, f, false))); if (f.Picture) l.Add(new PcItem("Hang it on computer " + p.Number + "'s wall", () => Go(os, over, m, q, f, true))); } return l;
		}
	}

	/// <summary>A game two computers can play. The one that asked is the captain: it moves the game on and tells the other how it stands.</summary>
	public abstract class PcDuel : PcWindow
	{
		public static PcDuel Of(string game) { return game == "twin" ? new PcTwins() : null; }
		public int Id, With; public string Rival = ""; public bool Guest; protected float Waiting = -1f;
		/// <summary>A round with somebody else is on, or was asked for.</summary>
		public bool Busy { get { return With != 0; } }
		public override bool StaysUp { get { return Busy; } }
		protected bool Asking { get { return With != 0 && Waiting >= 0f; } }
		protected abstract string Key { get; }
		protected abstract void Start(); protected abstract void Got(string text); /// <summary>It is over: why, in a line.</summary>
		protected abstract void Ended(string why);
		static string N(int i) { return i.ToString(CultureInfo.InvariantCulture); }

		public void Ask(PcNear.Friend f) { Stop(); With = f.Token; Rival = f.Name; Id = Os.Chance.Next(1, 999999); Guest = false; Waiting = 0f; Os.Near.Say(With, "ask", N(Id) + "|" + Key); Os.Dirty(); }
		internal void Begin(PcNear.Friend f, int id, bool guest) { With = f.Token; Rival = f.Name; Id = id; Guest = guest; Waiting = -1f; if (guest) Os.Near.Say(With, "yes", N(Id)); Start(); Os.Dirty(); }
		protected void Tell(string text) { if (With != 0 && Waiting < 0f) Os.Near.Say(With, "g", N(Id) + "|" + text); }
		/// <summary>Out of it; the other is told.</summary>
		protected void Stop() { if (With != 0) Os.Near.Say(With, "end", N(Id)); With = 0; Waiting = -1f; }
		internal void Word(string verb, string rest)
		{
			if (verb == "yes") { if (Waiting >= 0f && !Guest) { Waiting = -1f; Start(); } } else if (verb == "no") { if (Waiting >= 0f) Over(Rival + " can't just now."); } else if (verb == "end") Over(Rival + " has stopped playing."); else if (verb == "g" && Waiting < 0f) Got(rest); Os.Dirty();
		}
		internal void Gone(int token) { if (With == token) { Over(Rival + " has got up."); Os.Dirty(); } }
		void Over(string why) { With = 0; Waiting = -1f; Ended(why); }
		public override bool Tick(float dt) { if (Waiting < 0f || With == 0) return false; Waiting += dt; if (Waiting > 40f) { string r = Rival; Stop(); Ended(r + " doesn't answer."); } return true; }
		public override void Closing() { Stop(); }
	}

	/// <summary>Next door: the other computers of this world, who sits at them, and what one can do together.</summary>
	public sealed class PcNextDoor : PcWindow
	{
		int held = -1; float wait; List<PcPlace> places = new List<PcPlace>(); static readonly string[] does = { "Write a letter", "Twin snakes", "Sea battle" }; static readonly string[] icons = { "post", "twin", "sea" };
		public PcNextDoor() { Icon = "near"; Title = "Next door"; W = 356; H = 252; }
		public override bool Tick(float dt) { wait -= dt; if (wait > 0f) return false; wait = 1.5f; IPcMore m = Os.Near.More; places = m != null ? m.Places() : new List<PcPlace>(); return true; }
		static void Set(PcScreen g, int x, int y, bool on) { g.Fill(x + 3, y, 34, 25, 0xD8CFB4); g.Frame(x + 3, y, 34, 25, 0); g.Fill(x + 7, y + 4, 26, 17, on ? 0x008080 : 0x23282A); if (on) { g.Fill(x + 9, y + 6, 10, 6, PcLook.Face); g.Fill(x + 9, y + 6, 10, 2, 0x0A1A84); } g.Fill(x, y + 27, 40, 8, 0xC8BEA0); g.Frame(x, y + 27, 40, 8, 0); g.Fill(x + 30, y + 30, 6, 2, on ? 0x3CE060 : 0x5A5644); }
		public override void Draw(PcScreen g)
		{
			g.Fill(8, 8, W - 16, 168, 0xFFFFFF); g.Sunken(8, 8, W - 16, 168); PcScreen.Place p = g.Go(8, 8, W - 16, 168); int n = Math.Min(places.Count, 8);
			if (n > 1) { g.Fill(38, 74, Math.Min(n, 4) * 82 - 82 + 4, 2, 0x606060); if (n > 4) { g.Fill(38, 154, (n - 4) * 82 - 82 + 4, 2, 0x606060); g.Fill(20, 74, 2, 82, 0x606060); g.Fill(20, 74, 20, 2, 0x606060); g.Fill(20, 154, 20, 2, 0x606060); } }
			for (int i = 0; i < n; i++) { PcPlace c = places[i]; int x = 18 + i % 4 * 82, y = 10 + i / 4 * 80; g.Fill(x + 19, y + 36, 2, 30, 0x606060); Set(g, x, y, c.Here || c.User.Length > 0); g.Fill(x - 16, y + 40, 76, 24, 0xFFFFFF); g.Middle(x - 18, y + 41, 78, "Computer " + c.Number, 0, c.Here); g.Middle(x - 18, y + 53, 78, c.Here ? "you" : c.User.Length > 0 ? PcFont.Fit(c.User, 76) : "nobody", c.User.Length > 0 && !c.Here ? 0x1E6E2C : PcLook.Shade); }
			if (n < 2) { g.Middle(0, 104, W - 16, "There is no other computer on board."); g.Middle(0, 120, W - 16, "With a second one you could play each other from here.", PcLook.Shade); } g.Back(p);
			for (int i = 0; i < 3; i++) { int x = 8 + i * 115; PcOs.Button(g, x, 186, 110, 30, "", held == i); int o = held == i ? 1 : 0; g.Draw(PcArt.Icon(icons[i], true), x + 6 + o, 193 + o); g.Text(x + 27 + o, 198 + o, does[i]); }
			string s = Os.Near.Friends.Count == 0 ? "Nobody else sits at a computer now." : string.Join(", ", Os.Near.Friends.Select(f => f.Name).Distinct().ToArray()) + (Os.Near.Friends.Count == 1 ? " is there: ask for a game!" : " are there: ask for a game!"); g.Text(9, 228, PcFont.Fit(s, W - 18), Os.Near.Friends.Count > 0 ? 0x1E6E2C : PcLook.Shade);
		}
		int Hit(int x, int y) { if (y < 186 || y >= 216 || x < 8) return -1; int i = (x - 8) / 115; return i < 3 && (x - 8) % 115 < 110 ? i : -1; }
		public override void Down(int x, int y, int b, bool twice) { held = Hit(x, y); }
		public override void Up(int x, int y, int b) { int h = held; held = -1; if (h < 0 || Hit(x, y) != h) return; Os.Host.Sound(PcSound.Click); if (h == 0) Os.Open(new PcLetter("")); else Os.Open(h == 1 ? "twin" : "sea"); }
	}

	#region The post

	/// <summary>The letters of a world: written on any computer, read on any. Kept for the whole world (IPcHost.Keep "post"), a line a letter; what comes is an order (new, read, gone) the host carries out.</summary>
	public static class PcMail
	{
		public const string Key = "post"; public const int Most = 24, TextMost = 300;
		public sealed class Letter { public int Id; /// <summary>"": to everybody.</summary>
			public string To = "", From = "", Day = "", Text = ""; public readonly List<string> Read = new List<string>(), Gone = new List<string>();
			public bool For(string name) { return !Gone.Contains(name) && (To.Length == 0 ? true : To == name || From == name); }
			public bool Unread(string name) { return From != name && For(name) && !Read.Contains(name); } }
		const char Names = '\u0001', Line = '\u0002';
		static string Flat(string s) { return (s ?? "").Replace('\t', ' ').Replace('\n', Line); }
		static string Write(IEnumerable<Letter> l) { return string.Join("\n", l.Select(x => string.Join("\t", new[] { x.Id.ToString(CultureInfo.InvariantCulture), x.To, x.From, x.Day, string.Join(Names.ToString(), x.Read.ToArray()), string.Join(Names.ToString(), x.Gone.ToArray()), Flat(x.Text) })).ToArray()); }
		static string seen; static List<Letter> was = new List<Letter>();
		/// <summary>The letters, the oldest first. Not to be changed.</summary>
		public static List<Letter> All(string kept) { kept = kept ?? ""; if (ReferenceEquals(kept, seen) || kept == seen) return was; was = Parse(kept); seen = kept; return was; }
		static List<Letter> Parse(string kept)
		{
			var l = new List<Letter>(); foreach (string s in kept.Split('\n')) { string[] f = s.Split('\t'); int id; if (f.Length != 7 || !PcFile.Int(f[0], 99999999, out id)) continue; var x = new Letter { Id = id, To = f[1], From = f[2], Day = f[3], Text = f[6].Replace(Line, '\n') }; x.Read.AddRange(f[4].Split(new[] { Names }, StringSplitOptions.RemoveEmptyEntries)); x.Gone.AddRange(f[5].Split(new[] { Names }, StringSplitOptions.RemoveEmptyEntries)); l.Add(x); } return l;
		}
		public static int Unread(string kept, string name) { int n = 0; List<Letter> l = All(kept); for (int i = 0; i < l.Count; i++) if (l[i].Unread(name)) n++; return n; }
		static string Clean(string s, int most) { return PcData.Clean(s, most).Replace(Names.ToString(), "").Replace(Line.ToString(), ""); }
		public static string New(string to, string from, string day, string text) { return string.Join("\t", new[] { "new", to, from, day, Flat(Clean(text, TextMost)) }); }
		/// <summary>The host carries an order out. Null: it isn't one, or changes nothing.</summary>
		public static string Joined(string had, string came)
		{
			string[] f = (came ?? "").Split('\t'); List<Letter> l = Parse(had ?? ""); int id;
			if (f.Length == 5 && f[0] == "new")
			{
				string text = Clean(f[4].Replace(Line, '\n'), TextMost); if (text.Trim().Length == 0) return null; string day = Clean(f[3], 12).Replace('\n', ' ').Trim(); l.Add(new Letter { Id = l.Count == 0 ? 1 : l.Max(x => x.Id) + 1, To = f[1].Length == 0 ? "" : PcData.Name(f[1]), From = PcData.Name(f[2]), Day = day, Text = text }); string s;
				// (no room: the oldest goes, one that has been read first)
				while (l.Count > Most || (s = Write(l)).Length > PcData.KeptMost - 400) { Letter old = l.Take(l.Count - 1).FirstOrDefault(x => x.Read.Count > 0) ?? l[0]; if (l.Count == 1) return null; l.Remove(old); } return s;
			}
			if (f.Length != 3 || f[0] != "read" && f[0] != "gone" || !PcFile.Int(f[1], 99999999, out id)) return null; string name = PcData.Name(f[2]); Letter at = l.FirstOrDefault(x => x.Id == id); if (at == null || !at.For(name)) return null;
			if (f[0] == "read") { if (at.Read.Contains(name) || at.Read.Count > 12) return null; at.Read.Add(name); } else if (at.Gone.Count > 12) return null; else { at.Gone.Add(name); if (at.To.Length > 0 && (at.To == at.From || at.Gone.Contains(at.To) && at.Gone.Contains(at.From))) l.Remove(at); } string r = Write(l); return r.Length > PcData.KeptMost ? null : r;
		}
	}

	/// <summary>The post: what came, what was sent, and what is in the letter.</summary>
	public sealed class PcPost : PcWindow
	{
		const int Rows = 6, RowH = 16, LW = 344; int top, held = -1; public int Chosen; static readonly string[] does = { "New letter", "Answer", "Throw away" };
		public PcPost() { Icon = "post"; Title = "Post"; W = 360; H = 310; }
		string Me { get { return PcData.Name(Os.Host.Player); } }
		List<PcMail.Letter> Mine { get { string me = Me; List<PcMail.Letter> l = PcMail.All(Os.Host.Kept(PcMail.Key)).Where(x => x.For(me)).ToList(); l.Reverse(); return l; } }
		PcMail.Letter At { get { return Mine.FirstOrDefault(x => x.Id == Chosen); } }
		public void Show(int id) { Chosen = id; PcMail.Letter l = At; if (l != null && l.Unread(Me)) Os.Host.Keep(PcMail.Key, "read\t" + id.ToString(CultureInfo.InvariantCulture) + "\t" + Me); Os.Dirty(); }
		public override void Reread() { if (Chosen != 0 && At == null) Chosen = 0; Os.Dirty(); }
		public override void Draw(PcScreen g)
		{
			string me = Me; List<PcMail.Letter> l = Mine; top = Math.Max(0, Math.Min(top, l.Count - Rows)); for (int i = 0; i < 3; i++) PcOs.Button(g, 8 + i * 98, 7, 92, 22, does[i], held == i, false); if (l.Count > 0) g.Right(W - 9, 14, l.Count + (l.Count == 1 ? " letter" : " letters"), PcLook.Shade);
			int ly = 38, lh = Rows * RowH + 2; g.Fill(8, ly, LW, lh, 0xFFFFFF); g.Sunken(8, ly, LW, lh); if (l.Count == 0) { g.Draw(PcArt.Icon("post"), W / 2 - 24, ly + 18); g.Middle(8, ly + 60, LW - 16, "No post. Write one, and it will come back.", PcLook.Shade); }
			for (int i = 0; i < Rows && top + i < l.Count; i++) { PcMail.Letter x = l[top + i]; bool on = x.Id == Chosen, n = x.Unread(me); int y = ly + 1 + i * RowH, c = on ? 0xFFFFFF : 0; if (on) g.Fill(8, y, LW - 16, RowH, PcLook.Chosen); Envelope(g, 13, y + 3, !n && x.From != me, x.From == me); g.Text(34, y + 5, PcFont.Fit(x.From == me ? "to " + (x.To.Length == 0 ? "everybody" : x.To) : x.From, 88, n), c, n); g.Text(130, y + 5, PcFont.Fit(x.Text.Replace('\n', ' '), 140, n), c, n); g.Right(LW - 12, y + 5, x.Day, on ? 0xD0D8F0 : PcLook.Shade); } PcLists.Bar(g, 8 + LW - 16, ly, lh, top, l.Count, Rows);
			int py = ly + lh + 10, ph = H - py - 9; g.Fill(8, py, LW, ph, 0xFFFDF0); g.Sunken(8, py, LW, ph); PcMail.Letter r = At; if (r == null) { g.Middle(8, py + ph / 2 - 4, LW, l.Count == 0 ? "" : "Click on a letter to read it.", PcLook.Shade); return; }
			PcScreen.Place p = g.Go(8, py, LW, ph); g.Text(8, 7, "From " + r.From + " to " + (r.To.Length == 0 ? "everybody" : r.To), 0, true); g.Right(LW - 8, 7, r.Day, PcLook.Shade); g.Groove(6, 20, LW - 12); int k = 0; foreach (string s in PcFont.Lines(r.Text, LW - 18)) g.Text(8, 28 + 12 * k++, s); g.Back(p);
		}
		internal static void Envelope(PcScreen g, int x, int y, bool open, bool sent) { g.Fill(x, y, 15, 10, sent ? 0xE4E4DE : open ? 0xF4F0E0 : 0xFFF2B0); g.Frame(x, y, 15, 10, open || sent ? 0x82827E : 0); int c = open || sent ? 0x82827E : 0; if (open) { g.Line(x, y + 4, x + 7, y + 7, c); g.Line(x + 7, y + 7, x + 14, y + 4, c); } else { g.Line(x, y, x + 7, y + 5, c); g.Line(x + 7, y + 5, x + 14, y, c); } if (sent) g.Fill(x + 11, y + 2, 2, 2, 0xE8282C); }
		int Hit(int x, int y) { return y < 7 || y >= 29 || x < 8 || (x - 8) % 98 >= 92 || (x - 8) / 98 > 2 ? -1 : (x - 8) / 98; }
		public override void Wheel(int by) { top -= by; }
		public override void Down(int x, int y, int b, bool twice)
		{
			held = Hit(x, y); int r = (y - 39) / RowH; if (y < 39 || r >= Rows || x < 8 || x >= 8 + LW) return; if (x >= LW - 8) { top += r < Rows / 2 ? -1 : 1; return; } List<PcMail.Letter> l = Mine; if (top + r < l.Count) { Show(l[top + r].Id); if (twice) Do(1); }
		}
		public override void Up(int x, int y, int b) { int h = held; held = -1; if (h >= 0 && Hit(x, y) == h) { Os.Host.Sound(PcSound.Click); Do(h); } }
		void Do(int what)
		{
			PcMail.Letter l = At; if (what == 0) { Os.Open(new PcLetter("")); return; } if (l == null) { Os.Host.Sound(PcSound.Ding); return; }
			if (what == 1) Os.Open(new PcLetter(l.From == Me ? l.To : l.From)); else { Os.Host.Keep(PcMail.Key, "gone\t" + l.Id.ToString(CultureInfo.InvariantCulture) + "\t" + Me); Os.Host.Sound(PcSound.Card); }
		}
		public override void Press(PcKey k) { if (k == PcKey.Delete) Do(2); else if (k == PcKey.New) Do(0); else if (k == PcKey.Enter) Do(1); else if (k == PcKey.Up || k == PcKey.Down) { List<PcMail.Letter> l = Mine; if (l.Count == 0) return; int i = l.FindIndex(x => x.Id == Chosen); i = i < 0 ? 0 : Math.Max(0, Math.Min(l.Count - 1, i + (k == PcKey.Up ? -1 : 1))); if (i < top) top = i; if (i >= top + Rows) top = i - Rows + 1; Show(l[i].Id); } }
	}

	/// <summary>A letter that is being written.</summary>
	public sealed class PcLetter : PcWindow
	{
		string to; readonly PcNotepad pad; int held = -1; bool done;
		public PcLetter(string to) { Icon = "post"; Title = "A new letter"; this.to = to; W = 330; H = 192; pad = new PcNotepad(9, W - 8) { Holder = this, Most = PcMail.TextMost }; }
		public PcNotepad Page { get { pad.Os = Os; return pad; } }
		public string To { get { return to; } set { to = value; } }
		List<PcItem> Whom() { var l = new List<PcItem> { new PcItem("Everybody", () => to = "", null, to.Length == 0) }; IPcMore m = Os.Near.More; string me = PcData.Name(Os.Host.Player); foreach (string n in (m != null ? m.Names() : new List<string>()).Select(PcData.Name).Concat(PcMail.All(Os.Host.Kept(PcMail.Key)).Select(x => x.From)).Concat(to.Length > 0 ? new[] { to } : new string[0]).Where(n => n != me).Distinct().Take(12)) { string who = n; l.Add(new PcItem(n, () => to = who, null, to == n)); } return l; }
		const int PY = 28;
		public override void Draw(PcScreen g)
		{
			g.Text(8, 12, "To:"); g.Fill(30, 7, 180, 17, 0xFFFFFF); g.Sunken(30, 7, 180, 17); g.Text(35, 12, to.Length == 0 ? "Everybody" : to); g.Raised(195, 7, 15, 17); g.Poly(0, -1, 199, 13, 206, 13, 202, 17);
			PcScreen.Place p = g.Go(4, PY, W - 8, H - PY - 32); Page.Draw(g); g.Back(p); g.Text(8, H - 20, Page.Text.Length + " of " + PcMail.TextMost + " letters", PcLook.Shade); PcOs.Button(g, W - 172, H - 28, 80, 22, "Post it", held == 0, true); PcOs.Button(g, W - 86, H - 28, 78, 22, "Tear up", held == 1);
		}
		int Hit(int x, int y) { return y < H - 28 || y >= H - 6 ? -1 : x >= W - 172 && x < W - 92 ? 0 : x >= W - 86 && x < W - 8 ? 1 : -1; }
		public override void Down(int x, int y, int b, bool twice) { held = Hit(x, y); if (held >= 0) return; if (y >= 7 && y < 24 && x >= 30 && x < 210) { Os.Popup(Whom()); return; } if (y >= PY && y < H - 32 && b == 0) Page.Down(x - 4, y - PY, b, twice); }
		public override void Move(int x, int y) { Page.Move(x - 4, y - PY); }
		public override void Up(int x, int y, int b) { Page.Up(x - 4, y - PY, b); int h = held; held = -1; if (h < 0 || Hit(x, y) != h) return; if (h == 1) { done = true; Os.Close(this); } else Go(); }
		public override void Wheel(int by) { Page.Wheel(by); }
		public override void Type(char c) { Page.Type(c); }
		public override void Press(PcKey k) { if (k == PcKey.Save || k == PcKey.New || k == PcKey.Open) return; Page.Press(k); }
		public override bool Tick(float dt) { return Page.Tick(dt); }
		public override string Hand(int x, int y) { return y >= PY && y < H - 32 ? Page.Hand(x - 4, y - PY) : null; }
		public void Go()
		{
			if (Page.Text.Trim().Length == 0) { Os.Say(this, "Post", "post", "The letter is empty. The gull won't fly for that."); return; } Os.Host.Keep(PcMail.Key, PcMail.New(to, PcData.Name(Os.Host.Player), PcShelves.Day(Os) != null ? "day " + PcShelves.Day(Os) : Os.Host.Clock, Page.Text)); done = true; Os.Host.Sound(PcSound.Card); Os.Close(this);
		}
		public override bool Asks() { if (done || Page.Text.Trim().Length == 0) return false; Os.Say(this, "Post", "ask", "Post the letter before it is closed?", new PcItem("Post it", Go), new PcItem("Tear up", () => { done = true; Os.Close(this); }), new PcItem("Cancel", null)); return true; }
	}

	#endregion
}
