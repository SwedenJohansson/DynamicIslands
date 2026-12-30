using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>Locks that are opened with a word or a number (PzLevel): a line to write on under the picture. What is being written is this player's own; an answer is a move.</summary>
	public abstract class PzTyped : PzLevel
	{
		public string Line = ""; protected string Said = ""; float blink; bool shown = true; const int IX = 96, IY = 279, IW = 320;
		protected virtual string Ask { get { return "Your answer:"; } }
		protected virtual int Most { get { return 36; } }
		protected abstract bool Right(string said);
		protected abstract string Solution { get; }
		protected override void Start() { Said = ""; }
		protected override string Body() { return PzText.Esc(Said); }
		protected override bool Take(string b) { Said = PzText.Un(b); return Said.Length <= Most; }
		protected override bool Do(string m) { if (m[0] != 'a') return false; string s = PzText.Un(m.Substring(1)); if (s.Trim().Length == 0 || s.Length > Most) return false; Said = s; if (Right(s)) { Solved = true; return true; } return Miss(ChangesWhenWrong); }
		protected virtual bool ChangesWhenWrong { get { return false; } }
		protected void Give() { string s = Line; Line = ""; if (s.Trim().Length > 0) Act("a" + PzText.Esc(s)); }
		public override void Type(char c) { if (char.IsControl(c) || Line.Length >= Most) return; Line += c; }
		public override void Press(PcKey k) { if (k == PcKey.Back && Line.Length > 0) Line = Line.Substring(0, Line.Length - 1); else if (k == PcKey.Enter) Give(); }
		public override void Down(int x, int y, int b, bool twice) { if (b == 0 && In(x, y, IX + IW + 8, IY - 4, 78, 22)) Give(); }
		public override bool Tick(float dt) { blink += dt; if (blink < .5f) return false; blink = 0; shown = !shown; return true; }
		protected void DrawLine(PcScreen g)
		{
			g.Fill(0, IY - 11, W, H - IY + 11, PcLook.Face); g.Groove(0, IY - 11, W); g.Right(IX - 8, IY + 4, Ask); g.Fill(IX, IY, IW, 15, 0xFFFFFF); g.Sunken(IX, IY, IW, 15); string s = Solved ? Said : Line; g.Text(IX + 4, IY + 4, s); if (!Solved && shown) g.Fill(IX + 4 + PcFont.Wide(s), IY + 2, 1, 11, 0); PzArt.Button(g, IX + IW + 8, IY - 4, 78, 22, "Answer");
			if (Said.Length > 0 && !Solved) g.Text(IX, IY + 19, "Not \"" + PcFont.Fit(Said, 220) + "\".", PzArt.Bad);
		}
		public override IEnumerable<string> Answer() { yield return "a" + PzText.Esc(Solution); }
		public override IEnumerable<string> Wrong() { yield return "a" + PzText.Esc("seaweed"); yield return "a" + PzText.Esc("123456"); }
		public override void Hand(IPzHand h, string m) { h.Write(PzText.Un(m.Substring(1))); h.Key(PcKey.Enter); }
	}

	/// <summary>A message whose letters all moved the same number of steps, and a wheel to turn them back with.</summary>
	public sealed class PzShift : PzTyped
	{
		static readonly string[] words = { "MARMALADE", "PANCAKE", "PORRIDGE", "LEMONADE", "BLUEBERRY", "CINNAMON", "MUSHROOM", "GINGERBREAD" };
		int by; string word = ""; int wheel; public static string Moved(string s, int n) { return string.Concat(s.Select(c => c >= 'A' && c <= 'Z' ? ((char)('A' + (c - 'A' + n + 2600) % 26)).ToString() : c.ToString()).ToArray()); }
		protected override void Start() { base.Start(); PzDice d = Dice(); by = d.Next(4, 23); word = d.Of(words); }
		static string Back(string s) { return new string(s.Reverse().ToArray()); }
		protected override bool Right(string s) { return PzText.Same(s, word, word + " cake"); }
		public override IEnumerable<string> Wrong() { yield return "a" + Moved(Back(word), by); yield return "a" + Back(word); }
		protected override string Solution { get { return word.ToLowerInvariant(); } }
		public override void Down(int x, int y, int b, bool twice) { if (In(x, y, 22, 214, 26, 30)) wheel = (wheel + 25) % 26; else if (In(x, y, 464, 214, 26, 30)) wheel = (wheel + 1) % 26; else base.Down(x, y, b, twice); }
		public override void Wheel(int by) { wheel = (wheel + 26 + (by > 0 ? 1 : -1)) % 26; }
		public override void Draw(PcScreen g)
		{
			PzArt.Sheet(g); g.Draw(PzArt.Pic("bottle"), 20, 14, 2); string[] l = { "DEAR FINDER", "THIS LOCK WANTS A WORD", "I WROTE IT BACKWARDS", Back(word), "YOURS OLGA" }; for (int i = 0; i < l.Length; i++) g.Middle(96, 18 + i * 25, 380, Moved(l[i], by), PzArt.Ink, true, 2);
			g.Fill(16, 156, 480, 1, PzArt.Ink2); g.Text(24, 166, "The letter wheel. Turn it until the lower row says what the upper row means.", PzArt.Ink2);
			for (int i = 0; i < 26; i++) { int x = 57 + i * 15; g.Fill(x, 186, 15, 22, 0xFFFFFF); g.Frame(x, 186, 16, 22, PzArt.Ink2); g.Middle(x, 194, 17, ((char)('A' + i)).ToString(), PzArt.Ink, true); g.Fill(x, 218, 15, 22, 0xFFF0B8); g.Frame(x, 218, 16, 22, PzArt.Ink2); g.Middle(x, 226, 17, ((char)('A' + (i + 26 - wheel) % 26)).ToString(), 0x8A3010, true); g.Fill(x + 7, 209, 2, 8, PzArt.Ink2); }
			g.Raised(22, 214, 26, 30); PzArt.Arrow(g, 27, 221, 16, 3, 0); g.Raised(464, 214, 26, 30); PzArt.Arrow(g, 469, 221, 16, 1, 0); g.Middle(0, 250, W, "turned " + wheel + (wheel == 1 ? " step" : " steps"), PzArt.Ink2); DrawLine(g);
		}
	}

	/// <summary>A letter for a letter: the message has a key word added to it. A machine takes it away again when the key is right.</summary>
	public sealed class PzKeyword : PzTyped
	{
		const string plain = "MY ARMS TIMES THE DAYS OF A WEEK LESS MY HEARTS", key = "KRAHS"; string mine = ""; bool atKey = true;
		public static string Add(string s, string k, int way) { int n = 0; k = string.Concat(k.ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z').Select(c => c.ToString()).ToArray()); if (k.Length == 0) return s; return string.Concat(s.Select(c => { if (c < 'A' || c > 'Z') return c.ToString(); int d = k[n++ % k.Length] - 'A' + 1; return ((char)('A' + (c - 'A' + way * d + 2600) % 26)).ToString(); }).ToArray()); }
		protected override string Ask { get { return "The number:"; } }
		protected override bool Right(string s) { return PzText.Numbers(s).SequenceEqual(new[] { 53 }); }
		protected override string Solution { get { return "53"; } }
		public override void Type(char c) { if (!atKey) { base.Type(c); return; } if (char.IsLetter(c) && c < 128 && mine.Length < 14) mine += char.ToUpperInvariant(c); }
		public override void Press(PcKey k) { if (k == PcKey.Tab) { atKey = !atKey; return; } if (!atKey) { base.Press(k); return; } if (k == PcKey.Back && mine.Length > 0) mine = mine.Substring(0, mine.Length - 1); if (k == PcKey.Enter) atKey = false; }
		public override void Down(int x, int y, int b, bool twice) { if (In(x, y, 160, 158, 200, 24)) atKey = true; else { if (y > 262) atKey = false; base.Down(x, y, b, twice); } }
		public override void Hand(IPzHand h, string m) { h.Click(200, 286); base.Hand(h, m); }
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, W, H, 0x5A6470); for (int i = 0; i < 4; i++) g.Oval(8 + i % 2 * (W - 24), 8 + i / 2 * 244, 8, 8, 0xB8C0C8, 0x20242A); g.Middle(0, 14, W, "THE UNDOING MACHINE", 0xFFFFFF, true); g.Fill(24, 32, W - 48, 58, PzArt.Paper); g.Sunken(24, 32, W - 48, 58); string c = Add(plain, key, 1); Two(g, 41, c, PzArt.Ink);
			g.Text(30, 100, "in goes the message", 0xDDE4EA); g.Right(W - 30, 100, "A is 1, B is 2 ... the key's letters are taken away, over and over", 0xDDE4EA); g.Text(76, 166, "Key:", 0xFFFFFF, true, 2); g.Fill(160, 160, 200, 20, atKey ? 0xFFFFFF : 0xD8DCE0); g.Sunken(160, 160, 200, 20); g.Text(168, 163, mine + (atKey ? "_" : ""), 0, true, 2);
			for (int i = 0; i < 3; i++) { int x = 392 + i * 34; g.Oval(x, 158, 26, 26, 0xC8A030, 0x201808); double a = mine.Length * .7 + i; g.Line(x + 13, 171, x + 13 + (int)(Math.Cos(a) * 9), 171 + (int)(Math.Sin(a) * 9), 0x201808, 3); }
			string rule = "Remember: B + C = E, and Y + C = B."; g.Text(30, 122, rule, 0xF8E8A0); g.Text(30, 136, "(2 and 3 make 5, and after Z it begins again with A.)", 0xDDE4EA);
			g.Fill(24, 196, W - 48, 58, 0x10180F); g.Sunken(24, 196, W - 48, 58); Two(g, 205, mine.Length == 0 ? "..." : Add(c, mine, -1), 0xFFB040); DrawLine(g);
		}
		static void Two(PcScreen g, int y, string s, int rgb) { int cut = s.Length < 20 ? s.Length : s.IndexOf(' ', 20); g.Middle(24, y, W - 48, s.Substring(0, cut), rgb, true, 2); if (cut < s.Length) g.Middle(24, y + 24, W - 48, s.Substring(cut + 1), rgb, true, 2); }
	}

	/// <summary>A password with rules: each new rule is shown when all before it are kept.</summary>
	public sealed class PzRules : PzTyped
	{
		sealed class Rule { public string Text; public Func<string, bool> Good; }
		static int Vowels(string s) { return s.Count(c => "aeiouAEIOU".IndexOf(c) >= 0); } static int[] Digits(string s) { return s.Where(c => c >= '0' && c <= '9').Select(c => c - '0').ToArray(); }
		static readonly Rule[] rules = {
			new Rule { Text = "It is exactly 11 letters and digits long, with no spaces.", Good = s => s.Length == 11 && s.All(c => c < 128 && char.IsLetterOrDigit(c)) },
			new Rule { Text = "The animal that bites this raft is in it.", Good = s => s.ToLowerInvariant().Contains("shark") },
			new Rule { Text = "Its digits add up to 17.", Good = s => Digits(s).Sum() == 17 },
			new Rule { Text = "It begins with a letter.", Good = s => s.Length > 0 && char.IsLetter(s[0]) },
			new Rule { Text = "Two digits never stand side by side.", Good = s => { for (int i = 1; i < s.Length; i++) if (char.IsDigit(s[i]) && char.IsDigit(s[i - 1])) return false; return true; } },
			new Rule { Text = "What you are standing on right now is in it, too.", Good = s => s.ToLowerInvariant().Contains("raft") },
			new Rule { Text = "There are as many digits as vowels (a, e, i, o, u).", Good = s => Digits(s).Length == Vowels(s) },
			new Rule { Text = "Of two digits, the bigger one comes first.", Good = s => { int[] d = Digits(s); for (int i = 1; i < d.Length; i++) if (d[i] >= d[i - 1]) return false; return true; } },
			new Rule { Text = "One letter is a capital: not the first and not the last letter.", Good = s => { var l = s.Where(char.IsLetter).ToList(); return l.Count(char.IsUpper) == 1 && l.Count > 1 && !char.IsUpper(l[0]) && !char.IsUpper(l[l.Count - 1]); } } };
		protected override string Ask { get { return "Password:"; } }
		protected override int Most { get { return 24; } }
		protected override bool Right(string s) { return rules.All(r => r.Good(s)); }
		protected override string Solution { get { return "shaRk9raft8"; } }
		public override IEnumerable<string> Wrong() { yield return "ashark9raft8"; yield return "ashArk8raft9"; yield return "aShark9raft8"; yield return "ashaRk9 raft8"; }
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, W, H, PcLook.Face); g.Text(20, 12, "New password for: the treasure chest", 0, true); string s = Solved ? Said : Line; g.Text(20, 28, "Strength: " + (s.Length == 0 ? "none" : rules.All(r => r.Good(s)) ? "Olga is impressed" : s.Length < 6 ? "wet paper" : "a biscuit"), PcLocks.Soft); int y = 46;
			for (int i = 0; i < rules.Length; i++)
			{
				bool good = rules[i].Good(s) && s.Length > 0; g.Fill(20, y, W - 40, 22, good ? 0xE4F4E4 : 0xFFFFFF); g.Hollow(20, y, W - 40, 22); if (good) { g.Line(27, y + 11, 31, y + 15, PzArt.Good, 3); g.Line(31, y + 15, 38, y + 6, PzArt.Good, 3); } else { g.Line(28, y + 6, 37, y + 15, PzArt.Bad, 3); g.Line(37, y + 6, 28, y + 15, PzArt.Bad, 3); }
				g.Text(48, y + 8, N(i + 1) + ".  " + rules[i].Text); y += 24; if (!good) break;
			}
			DrawLine(g);
		}
	}

	/// <summary>A sheet full of letters, and a card with holes in it: a window of its own, laid over the sheet by hand and turned three times.</summary>
	public sealed class PzStencil : PzTyped
	{
		const string message = "THEPASSWORDISTHEONLYBIRDTHATSTEALSCHIPSOUTOFYOURHANDWHILEYOUEATX"; const int S = 8; public const int Cell = 28, GX = 20, GY = 18; char[] sheet; bool[] hole; PcWindow card;
		protected override void Start()
		{
			base.Start(); PzDice d = Dice(); hole = new bool[S * S]; for (int y = 0; y < S / 2; y++) for (int x = 0; x < S / 2; x++) { int a = x, b = y; for (int k = d.Next(4); k > 0; k--) { int t = a; a = S - 1 - b; b = t; } hole[b * S + a] = true; }
			sheet = new char[S * S]; int n = 0; for (int k = 0; k < 4; k++) for (int i = 0; i < S * S; i++) if (Open(i % S, i / S, k)) sheet[i] = message[n++];
		}
		/// <summary>Whether there is a hole at this field when the card has been turned k quarters to the right.</summary>
		public bool Open(int x, int y, int k) { for (; k > 0; k--) { int t = x; x = y; y = S - 1 - t; } return hole[y * S + x]; }
		/// <summary>What is read through the holes, turn after turn (the check).</summary>
		public string Read { get { string s = ""; for (int k = 0; k < 4; k++) for (int i = 0; i < S * S; i++) if (Open(i % S, i / S, k)) s += sheet[i]; return s; } }
		public static string Message { get { return message.Substring(0, 64); } }
		protected override bool Right(string s) { return PzText.Same(s, "gull", "seagull", "sea gull", "herring gull", "seagul", "m\u00e5s", "fiskm\u00e5s"); }
		protected override string Solution { get { return "seagull"; } }
		public void DrawSheet(PcScreen g) { g.Fill(GX - 8, GY - 8, S * Cell + 16, S * Cell + 16, 0xFFFBEA); g.Frame(GX - 8, GY - 8, S * Cell + 16, S * Cell + 16, PzArt.Ink2); for (int i = 0; i < S * S; i++) { int x = GX + i % S * Cell, y = GY + i / S * Cell; g.Frame(x, y, Cell + 1, Cell + 1, 0xD8CCAA); g.Middle(x, y + 7, Cell + 1, sheet[i].ToString(), PzArt.Ink, true, 2); } }
		void Lay() { if (Os == null) return; if (card != null && !card.Closed) { card.Small = false; return; } card = Os.Open(new Card(this)); card.X = Win.X + Win.OuterW - card.OuterW - 14; card.Y = Win.Y + 74; }
		public override void Gone() { if (card != null && !card.Closed && Os != null) Os.Close(card); card = null; }
		public override void Down(int x, int y, int b, bool twice) { if (In(x, y, 300, 150, 150, 24)) Lay(); else base.Down(x, y, b, twice); }
		public override void Draw(PcScreen g) { PzArt.Sheet(g); DrawSheet(g); g.Text(290, 24, "A page out of Olga's diary.", PzArt.Ink, true); PzArt.Write(g, 290, 44, 200, "She had a card with holes in it. Laid on the page, just as large, it shows sixteen letters. A quarter turn to the right: the next sixteen. And so on, four times.", PzArt.Ink); PzArt.Button(g, 300, 150, 150, 24, "Take out the card"); PzArt.Write(g, 290, 186, 200, "It is a window like any other: take it by its title and lay it over the page.", PzArt.Ink2); DrawLine(g); }

		/// <summary>The card: through its holes one sees what lies under it on the page.</summary>
		public sealed class Card : PcWindow
		{
			readonly PzStencil of; public int Turned; public Card(PzStencil of) { this.of = of; Icon = "locks"; Title = "Card with holes"; W = S * Cell + 9; H = S * Cell + 9 + 26; CanShrink = false; }
			public override void Draw(PcScreen g)
			{
				g.Fill(0, 0, W, H, 0xB88A58); g.Frame(0, 0, W, S * Cell + 9, 0x6A4820); int ox = of.Win.X - X + PcLocks.AX, oy = of.Win.Y - Y + PcLocks.AY + of.Win.MenuH;
				for (int i = 0; i < S * S; i++) if (of.Open(i % S, i / S, Turned)) { int x = 4 + i % S * Cell + 2, y = 4 + i / S * Cell + 2; PcScreen.Place p = g.Go(x, y, Cell - 3, Cell - 3); g.Fill(0, 0, Cell, Cell, 0x4A6A80); if (!of.Win.Small && !of.Win.Closed) { PcScreen.Place q = g.Go(ox - x, oy - y, PzLevel.W, 266); PzArt.Sheet(g); of.DrawSheet(g); g.Back(q); } g.Back(p); g.Frame(x - 1, y - 1, Cell - 1, Cell - 1, 0x6A4820); }
				g.Fill(0, S * Cell + 9, W, 26, PcLook.Face); PcOs.Button(g, 4, S * Cell + 12, W - 8, 20, "Turn it to the right (" + Turned + " of 3)", false);
			}
			public override void Down(int x, int y, int b, bool twice) { if (y >= S * Cell + 9 || b == 1) { Turned = (Turned + 1) % 4; Os.Host.Sound(PcSound.Card); } }
		}
	}
}
