using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The engine room and its manual: four things to put right, and the rules for them on other pages. Which page is looked at is each player's own, so that
	/// one can read while the other works; one alone turns the pages. A mistake makes a new riddle of the one at hand; what is done stays done.
	/// </summary>
	public sealed class PzPanel : PzLevel
	{
		const int Parts = 4; static readonly string[] signs = { "fish", "star", "moon", "anchor", "shell" }; static readonly string[] words = { "SHELL", "SHARK", "SHOAL", "SHIPS", "SHORE", "STORM" }; static readonly int[] dials = { 14, 22, 35, 41, 53, 68 };
		static readonly string[] morse = { ".-", "-...", "-.-.", "-..", ".", "..-.", "--.", "....", "..", ".---", "-.-", ".-..", "--", "-.", "---", ".--.", "--.-", ".-.", "...", "-", "..-", "...-", ".--", "-..-", "-.--", "--.." };
		int stage, page; int[] order; int gauge, serial; bool[] shut; int[] cable; int[][] column; int[] keys; int pressed; int word; float time; int lamp;
		protected override void Start()
		{
			stage = 0; page = 0; PzDice d = Dice(); order = new[] { 0, 1, 2, 3, 4 }; d.Shuffle(order); gauge = d.Next(10); serial = d.Next(100, 1000); shut = new bool[5]; if (Valves().Count(v => v) == 0) gauge = 9;
			cable = Enumerable.Range(0, d.Next(4, 7)).Select(i => d.Next(4)).ToArray(); var all = Enumerable.Range(0, 26).ToList(); d.Shuffle(all); // (four columns of six; the first two signs of each stand in the next column, too, so one sign never tells)
			column = new int[4][]; for (int c = 0; c < 4; c++) column[c] = new[] { all[c * 4], all[c * 4 + 1], all[c * 4 + 2], all[c * 4 + 3], all[(c * 4 + 4) % 16], all[(c * 4 + 6) % 16] }.ToArray(); foreach (int[] c in column) d.Shuffle(c); int of = d.Next(4); var four = new List<int>(); do { four = column[of].ToList(); d.Shuffle(four); four = four.Take(4).ToList(); } while (column.Count(c => four.All(c.Contains)) != 1); keys = four.ToArray(); pressed = 0; word = d.Next(words.Length);
		}
		/// <summary>By the manual: which valves are to be shut, in the order they stand.</summary>
		bool[] Valves()
		{
			var r = new bool[5]; Func<int, int> at = s => Array.IndexOf(order, s); r[at(0)] = gauge > 5; r[at(1)] = serial % 2 == 0; r[at(2)] = Math.Abs(at(2) - at(1)) == 1; r[at(3)] = !r[at(0)]; r[at(4)] = at(4) == 0 || !r[0]; return r;
		}
		int Cut { get { int striped = cable.Count(c => c == 1); if (striped == 0) return 1; if (cable[cable.Length - 1] == 2) return cable.Length - 1; if (striped >= 2) return Array.LastIndexOf(cable, 1); return 0; } }
		int[] Order { get { int[] c = column.First(x => keys.All(x.Contains)); return keys.OrderBy(k => Array.IndexOf(c, k)).ToArray(); } }
		protected override string Body() { return N(stage) + "," + string.Concat(shut.Select(s => s ? "1" : "0").ToArray()) + "," + N(pressed); }
		protected override bool Take(string b) { string[] f = b.Split(','); int s = I(f[0]), p = I(f[2]); if (s < 0 || s > Parts || p < 0 || p > 4 || f[1].Length != 5) return false; int had = page; stage = s; shut = f[1].Select(c => c == '1').ToArray(); pressed = p; page = had; return true; }
		bool Fault() { int s = stage, p = page; Miss(true); stage = s; page = p; return true; }
		bool Next() { stage++; if (stage >= Parts) Solved = true; return true; }
		protected override bool Do(string m)
		{
			int i = m.Length > 1 ? I(m.Substring(1)) : 0;
			switch (m[0])
			{
				case 'v': if (stage != 0 || i < 0 || i > 4) return false; shut[i] = !shut[i]; return true;
				case 't': if (stage != 0) return false; return shut.SequenceEqual(Valves()) ? Next() : Fault();
				case 'k': if (stage != 1 || i < 0 || i >= cable.Length) return false; return i == Cut ? Next() : Fault();
				case 's': if (stage != 2 || i < 0 || i > 3) return false; if (keys[i] != Order[pressed]) { if (Array.IndexOf(Order, keys[i]) < pressed) return false; return Fault(); } pressed++; return pressed == 4 ? Next() : true;
				case 'd': if (stage != 3 || i < 0 || i > 5) return false; return i == word ? Next() : Fault();
			}
			return false;
		}
		static readonly string[] tabs = { "The engine room", "Valves", "Cables", "Signs", "Lamp" };
		public override string Foot { get { return page == 0 ? "The manual is on the other pages. Two of you: one reads, one works." : "Page " + page + " of the manual."; } }
		static int TX(int i) { return i == 0 ? 6 : 126 + (i - 1) * 78; } static int TW(int i) { return i == 0 ? 114 : 74; }
		public override void Down(int x, int y, int b, bool twice)
		{
			for (int i = 0; i < 5; i++) if (In(x, y, TX(i), 2, TW(i), 22)) { page = i; Sound(PcSound.Click); return; } if (page != 0) return;
			for (int i = 0; i < 5; i++) if (In(x, y, 20 + i * 42, 66, 38, 62)) Act("v" + N(i)); if (In(x, y, 20, 134, 100, 22)) Act("t"); for (int i = 0; i < cable.Length; i++) if (In(x, y, 274, 56 + i * 17, 220, 16)) Act("k" + N(i));
			for (int i = 0; i < 4; i++) if (In(x, y, 24 + i * 54, 212, 44, 44)) Act("s" + N(i)); for (int i = 0; i < 6; i++) if (In(x, y, 340 + i % 3 * 50, 222 + i / 3 * 32, 44, 26)) Act("d" + N(i));
		}
		/// <summary>Light or dark: dots of one beat, dashes of three, a pause of three between letters, seven after the word.</summary>
		bool Lit { get { int n = (int)(time / .28f), all = 0; for (int turn = 0; turn < 2; turn++) { int at = 0; foreach (char c in words[word]) { foreach (char k in morse[c - 'A']) { int l = k == '.' ? 1 : 3; if (turn == 1 && n >= at && n < at + l) return true; at += l + 1; } at += 2; } at += 7; if (turn == 0) { all = at; n %= all; } } return false; } }
		public override bool Tick(float dt) { time += dt; if (stage != 3 || page != 0) return false; int l = Lit ? 1 : 0; if (l == lamp) return false; lamp = l; return true; }
		static void Cable(PcScreen g, int x, int y, int w, int kind) { g.Fill(x, y, w, 9, 0x181410); int c = new[] { 0xF4F0E4, 0xF08A24, 0x48C0E0, 0xB0E060 }[kind]; g.Fill(x, y + 1, w, 7, c); for (int i = 0; i < w - 8; i += 12) { if (kind == 1) g.Poly(0x181410, -1, x + i, y + 8, x + i + 5, y + 1, x + i + 9, y + 1, x + i + 4, y + 8); if (kind == 2) g.Oval(x + i + 3, y + 2, 5, 5, 0x181410); if (kind == 3) { g.Line(x + i, y + 6, x + i + 6, y + 2, 0x181410); g.Line(x + i + 6, y + 2, x + i + 12, y + 6, 0x181410); } } }
		void Box(PcScreen g, int x, int y, int w, int h, int no, string name) { g.Raised(x, y, w, h, stage == no ? 0xA8B4BC : 0x7A868E); g.Text(x + 8, y + 7, N(no + 1) + ".  " + name, stage < no ? 0x3A444A : 0x081018, true); g.Oval(x + w - 20, y + 5, 12, 12, stage > no ? 0x40E060 : 0x5A2020, 0x181410); if (stage > no) { g.Line(x + w - 17, y + 11, x + w - 15, y + 13, 0x083010, 2); g.Line(x + w - 15, y + 13, x + w - 11, y + 8, 0x083010, 2); } }
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, W, H, PcLook.Face); for (int i = 0; i < 5; i++) { bool on = page == i; g.Raised(TX(i), on ? 2 : 5, TW(i), 24); g.Middle(TX(i), 11, TW(i), tabs[i], 0, on); } if (page > 0) { Manual(g); return; } g.Fill(4, 26, W - 8, H - 30, 0x4A545C); g.Sunken(4, 26, W - 8, H - 30);
			Box(g, 10, 32, 246, 132, 0, "Valves"); g.Fill(150, 134, 96, 22, 0x181410); g.Text(156, 142, "No. K" + (serial % 7 + 1) + "-" + serial, 0xFFB040); g.Text(20, 54, "Gauge:", 0x081018); g.Fill(66, 50, 24, 14, 0xFFFFFF); g.Frame(66, 50, 24, 14, 0); g.Middle(66, 54, 25, N(gauge), 0, true);
			for (int i = 0; i < 5; i++) { int x = 20 + i * 42; g.Tile(x, 66, 38, 62, 0xD8DCDC); g.Draw(PzArt.Pic(signs[order[i]]), x + 3, 68); bool s = shut[i]; g.Oval(x + 11, 101, 16, 16, s ? 0xB02020 : 0xE8ECEC, 0x181410); if (s) g.Fill(x + 6, 107, 26, 4, 0x181410); else g.Fill(x + 17, 98, 4, 22, 0x181410); if (s) g.Middle(x, 119, 39, "shut", 0); } PzArt.Button(g, 20, 134, 100, 22, "Pull the lever", stage == 0);
			Box(g, 262, 32, 240, 132, 1, "Cables: cut one"); for (int i = 0; i < cable.Length; i++) { int y = 56 + i * 17; g.Text(272, y + 4, N(i + 1), 0x081018, true); g.Fill(282, y, 8, 15, 0x181410); g.Fill(484, y, 8, 15, 0x181410); if (stage > 1 && i == Cut) { Cable(g, 290, y + 3, 80, cable[i]); Cable(g, 404, y + 3, 80, cable[i]); g.Text(374, y + 4, "snip!", 0x081018); } else Cable(g, 290, y + 3, 194, cable[i]); }
			Box(g, 10, 170, 246, 128, 2, "Signs: press all four in order"); if (stage >= 2) for (int i = 0; i < 4; i++) { int x = 24 + i * 54; bool on = stage > 2 || Array.IndexOf(Order, keys[i]) < pressed; if (on) g.Pushed(x, 212, 44, 44); else g.Raised(x, 212, 44, 44, 0xE8E4D8); PcScreen.Place p = g.Go(x + 13, 225, 18, 18); PzArt.Flag(g, 0, 0, keys[i]); g.Back(p); if (on) { g.Fill(x + 34, 214, 8, 8, 0x40E060); g.Frame(x + 34, 214, 8, 8, 0); } } else g.Middle(10, 226, 246, "Covered. First the cables.", 0x2A3438);
			Box(g, 262, 170, 240, 128, 3, "Lamp"); if (stage >= 3) { bool lit = lamp == 1 && stage == 3; g.Fill(280, 222, 40, 50, 0x181410); g.Oval(278, 204, 44, 44, lit ? 0xFFF4A0 : 0x30383C, 0x181410); if (lit) for (int k = 0; k < 8; k++) { double a = k * Math.PI / 4; g.Line(300 + (int)(Math.Cos(a) * 24), 226 + (int)(Math.Sin(a) * 24), 300 + (int)(Math.Cos(a) * 30), 226 + (int)(Math.Sin(a) * 30), 0xFFF4A0, 2); } g.Text(340, 204, "It blinks. Which number?", 0x081018); for (int i = 0; i < 6; i++) PzArt.Button(g, 340 + i % 3 * 50, 222 + i / 3 * 32, 44, 26, N(dials[i])); } else g.Middle(262, 226, 240, "Dark. First the signs.", 0x2A3438);
		}
		void Manual(PcScreen g)
		{
			g.Fill(4, 26, W - 8, H - 30, PzArt.Paper); g.Sunken(4, 26, W - 8, H - 30); int y = 40; Action<string> line = s => { y += PzArt.Write(g, 26, y, 460, s, PzArt.Ink, 13) + 5; }; g.Text(26, y, "Manual, page " + page + ": " + tabs[page], PzArt.Ink, true, 2); y += 28;
			if (page == 1)
			{
				string[] t = { "Shut it when the gauge shows more than 5. Otherwise it stays open.", "Shut it when the last digit of the number plate is even.", "Shut it when it is right beside the star.", "Shut it when the fish is open. When the fish is shut, it stays open.", "At the far left: shut it. Anywhere else: do the opposite of what you did with the valve at the far left." };
				for (int i = 0; i < 5; i++) { g.Draw(PzArt.Pic(signs[i]), 26, y); PzArt.Write(g, 72, y + 8, 410, t[i], PzArt.Ink); y += 36; } g.Text(26, y + 6, "Everything not shut must be open. Then pull the lever.", PzArt.Ink2);
			}
			else if (page == 2)
			{
				string[] n = { "plain", "striped", "dotted", "wavy" }; for (int i = 0; i < 4; i++) { Cable(g, 26 + i * 116, y, 70, i); g.Text(26 + i * 116, y + 14, n[i], PzArt.Ink); } y += 40; g.Text(26, y, "Go down this list and stop at the first line that is true:", PzArt.Ink, true); y += 20;
				line("1.  No cable is striped: cut the second one."); line("2.  The last cable is dotted: cut the last one."); line("3.  Two or more cables are striped: cut the last of the striped ones."); line("4.  Nothing of all that: cut the first one."); y += 8; line("They are counted from the top. Only ever cut one. Do not hum while cutting.");
			}
			else if (page == 3)
			{
				line("Only one of these columns has all four signs. Press them in the order in which they stand in that column, from the top."); for (int c = 0; c < 4; c++) for (int k = 0; k < 6; k++) { int x = 80 + c * 100; g.Fill(x, y + k * 28, 40, 26, 0xFFFFFF); g.Frame(x, y + k * 28, 40, 26, PzArt.Ink2); PzArt.Flag(g, x + 11, y + 4 + k * 28, column[c][k]); }
			}
			else
			{
				line("The lamp spells a word with short and long lights, and begins again after a long pause."); for (int i = 0; i < 26; i++) { int x = 26 + i / 9 * 96, a = y + i % 9 * 18; g.Text(x, a + 2, ((char)('A' + i)).ToString(), PzArt.Ink, true); int q = x + 16; foreach (char c in morse[i]) { if (c == '.') { g.Oval(q, a + 2, 7, 7, PzArt.Ink); q += 11; } else { g.Fill(q, a + 3, 16, 5, PzArt.Ink); q += 20; } } }
				g.Fill(316, y - 4, 1, 164, PzArt.Ink2); g.Text(332, y, "Set the number that", PzArt.Ink); g.Text(332, y + 13, "belongs to the word:", PzArt.Ink); for (int i = 0; i < 6; i++) { g.Text(340, y + 36 + i * 18, words[i], PzArt.Ink, true); g.Right(440, y + 36 + i * 18, N(dials[i]), PzArt.Ink, true); }
			}
		}
		public override IEnumerable<string> Answer()
		{
			if (stage == 0) { bool[] v = Valves(); for (int i = 0; i < 5; i++) if (shut[i] != v[i]) yield return "v" + N(i); yield return "t"; } if (stage == 1) yield return "k" + N(Cut); while (stage == 2) yield return "s" + N(Array.IndexOf(keys, Order[pressed])); if (stage == 3) yield return "d" + N(word);
		}
		public override IEnumerable<string> Wrong() { yield return "v0"; if (shut.SequenceEqual(Valves())) yield return "v1"; yield return "t"; yield return "k0"; }
		public override void Hand(IPzHand h, string m) { h.Click(60, 12); int i = m.Length > 1 ? I(m.Substring(1)) : 0; switch (m[0]) { case 'v': h.Click(39 + i * 42, 90); break; case 't': h.Click(70, 145); break; case 'k': h.Click(380, 64 + i * 17); break; case 's': h.Click(46 + i * 54, 234); break; case 'd': h.Click(362 + i % 3 * 50, 235 + i / 3 * 32); break; } }
		/// <summary>The page looked at (pictures).</summary>
		public int Page { get { return page; } set { page = value; } }
	}

	/// <summary>A file on the machine behind the door.</summary>
	public sealed class PzFile { public string Path, Text; public PzFile(string path, string text) { Path = path; Text = text; } }

	/// <summary>
	/// A dark screen with a prompt: folders, files and a door. Every line entered is a move; the screen is the last lines entered, answered again.
	/// </summary>
	public abstract class PzTerm : PzLevel
	{
		string line = ""; float blink; bool shown = true; int up; protected string Dir = ""; protected List<string> Said = new List<string>(); // (each: the folder it was said in, '>', the words)
		protected abstract string Name { get; } protected abstract PzFile[] Files { get; } protected abstract string Hello { get; }
		/// <summary>What the door says to these words; open: it opens. change: after this it asks something else.</summary>
		protected abstract string Door(string words, out bool open, out bool wrong);
		protected virtual string More { get { return ""; } }
		/// <summary>What a command of its own answers, or null.</summary>
		protected virtual string Own(string word, string rest, string dir) { return null; }
		protected override void Start() { Dir = ""; Said = new List<string>(); up = 0; }
		protected override string Body() { return PzText.Esc(Dir) + "," + string.Join(".", Said.Select(PzText.Esc).ToArray()); }
		protected override bool Take(string b) { string[] f = b.Split(','); Dir = PzText.Un(f[0]); if (Dir.Length > 0 && !Files.Any(x => x.Path.StartsWith(Dir + "/", StringComparison.Ordinal))) return false; Said = f[1].Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries).Select(PzText.Un).ToList(); return Said.Count <= 12 && Said.All(s => s.IndexOf('>') >= 0); }
		static void Split(string s, out string word, out string rest) { s = s.Trim(); int c = s.IndexOf(' '); word = (c < 0 ? s : s.Substring(0, c)).ToLowerInvariant(); rest = c < 0 ? "" : s.Substring(c + 1).Trim(); }
		protected override bool Do(string m)
		{
			if (m[0] != 'a') return false; string s = PzText.Un(m.Substring(1)).Trim(), w, r; if (s.Length == 0 || s.Length > 48) return false; Split(s, out w, out r); if (w == "clear" || w == "cls") { Said.Clear(); return true; }
			Said.Add(Dir + ">" + s); if (Said.Count > 12) Said.RemoveAt(0); if (w == "go" || w == "cd" || w == "enter") { string to = To(Dir, r); if (to != null) Dir = to; } if (w == "door" && r.Length > 0) { bool open, wrong; Door(r, out open, out wrong); if (open) Solved = true; else if (wrong) { Tries++; } } return true;
		}
		static string To(string dir, IEnumerable<PzFile> files, string r) { r = r.Trim('/', '\\', ' ').ToLowerInvariant(); if (r == ".." || r == "up" || r == "back") { int c = dir.LastIndexOf('/'); return c < 0 ? "" : dir.Substring(0, c); } if (r.Length == 0 || r == "home") return ""; string t = dir.Length == 0 ? r : dir + "/" + r; return files.Any(f => f.Path.StartsWith(t + "/", StringComparison.Ordinal)) ? t : null; }
		string To(string dir, string r) { return To(dir, Files, r); }
		protected PzFile File(string dir, string name) { name = name.Trim('/', ' ').ToLowerInvariant(); string p = dir.Length == 0 ? name : dir + "/" + name; return Files.FirstOrDefault(f => f.Path == p) ?? Files.FirstOrDefault(f => f.Path == p + ".txt") ?? Files.FirstOrDefault(f => f.Path == name); }
		string Reply(string dir, string s)
		{
			string w, r; Split(s, out w, out r); string own = Own(w, r, dir); if (own != null) return own;
			switch (w)
			{
				case "help": case "?": return "list            what is in this folder\nread <file>     shows what is in a file\ngo <folder>     into a folder;  go back  out of it again\ndoor <words>    says something to the door" + More + "\nclear           wipes the screen";
				case "list": case "ls": case "dir": { bool all = r.ToLowerInvariant().Contains("all"); var l = new List<string>(); int at = dir.Length == 0 ? 0 : dir.Length + 1; foreach (PzFile f in Files.Where(f => f.Path.StartsWith(dir.Length == 0 ? "" : dir + "/", StringComparison.Ordinal))) { string n = f.Path.Substring(at); int c = n.IndexOf('/'); if (c >= 0) n = "[" + n.Substring(0, c) + "]"; if ((n[0] == '.' || n.StartsWith("[.", StringComparison.Ordinal)) && !all) { l.Add("\u0001"); continue; } l.Add(n); } int hid = l.Count(x => x == "\u0001"); l = l.Where(x => x != "\u0001").Distinct().ToList(); return string.Join("    ", l.ToArray()) + (hid > 0 ? "\n(and something hidden)" : ""); }
				case "read": case "cat": case "type": case "open": case "show": { if (r.Length == 0) return "Read what? For example: read readme.txt"; PzFile f = File(dir, r); return f != null ? f.Text : To(dir, r) != null ? "That is a folder. Go into it: go " + r : "There is no file of that name here."; }
				case "go": case "cd": case "enter": return To(dir, r) != null ? "" : "There is no folder of that name here.";
				case "door": case "login": case "password": { bool open, wrong; return Door(w == "door" ? r : "", out open, out wrong); }
				case "hello": case "hi": return "Hello. The door is that way.";
				case "please": return "Politeness noted. It changes nothing.";
				default: return "\"" + PcFont.Fit(w, 120) + "\" is not a word I know. Try: help";
			}
		}
		public override void Type(char c) { if (!char.IsControl(c) && line.Length < 48) line += c; }
		public override void Press(PcKey k) { if (k == PcKey.Back && line.Length > 0) line = line.Substring(0, line.Length - 1); else if (k == PcKey.Enter) { string s = line; line = ""; up = 0; if (s.Trim().Length > 0) Act("a" + PzText.Esc(s)); } else if (k == PcKey.Up || k == PcKey.Down) { up = Math.Max(0, Math.Min(Said.Count, up + (k == PcKey.Up ? 1 : -1))); string h = up == 0 ? "" : Said[Said.Count - up]; line = up == 0 ? "" : h.Substring(h.IndexOf('>') + 1); } }
		public override bool Tick(float dt) { blink += dt; if (blink < .5f) return false; blink = 0; shown = !shown; return true; }
		public override string Foot { get { return "Type a word and press Enter. \"help\" lists the words it knows."; } }
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, W, H, 0x0C140E); var l = new List<KeyValuePair<string, int>>(); foreach (string h in Hello.Split('\n')) l.Add(new KeyValuePair<string, int>(h, 0xC87820)); foreach (string s in Said) { int c = s.IndexOf('>'); string dir = s.Substring(0, c), w = s.Substring(c + 1); l.Add(new KeyValuePair<string, int>("", 0)); l.Add(new KeyValuePair<string, int>(Name + (dir.Length > 0 ? "/" + dir : "") + "> " + w, 0xFFE0A0)); foreach (string p in Reply(dir, w).Split('\n')) foreach (string q in PcFont.Lines(p, W - 24)) if (p.Length > 0) l.Add(new KeyValuePair<string, int>(q, 0xF0A030)); }
			const int row = 13; int fit = (H - 26) / row; int from = Math.Max(0, l.Count - fit), y = 8; for (int i = from; i < l.Count; i++) { Mono(g, 10, y, l[i].Key, l[i].Value); y += row; } y += 5; string pr = Name + (Dir.Length > 0 ? "/" + Dir : "") + "> "; g.Text(10, y, pr + (Solved ? "" : line), 0xFFF0D0); if (shown && !Solved) g.Fill(10 + PcFont.Wide(pr + line) + 1, y - 1, 5, 9, 0xFFE0A0);
			g.Hollow(1, 1, W - 2, H - 2);
		}
		/// <summary>Two spaces and more stand under each other: the help's second column.</summary>
		static void Mono(PcScreen g, int x, int y, string s, int rgb) { int c = s.IndexOf("     ", StringComparison.Ordinal); if (c < 0 || s[0] == '[' || s.IndexOf(".txt", StringComparison.Ordinal) >= 0) { g.Text(x, y, s, rgb); return; } g.Text(x, y, s.Substring(0, c), rgb); g.Text(x + 110, y, s.Substring(c).Trim(), rgb); }
		public override void Hand(IPzHand h, string m) { h.Write(PzText.Un(m.Substring(1))); h.Key(PcKey.Enter); }
		protected static string A(string s) { return "a" + PzText.Esc(s); }
	}

	/// <summary>The first machine: a password that is written down in pieces, by people who should know better.</summary>
	public sealed class PzTermOffice : PzTerm
	{
		static readonly PzFile[] files = {
			new PzFile("readme.txt", "Harbour office, machine 1. The door in the wall is locked from here. Say the password to it, like this:  door swordfish\n(No, it is not swordfish. Please stop trying swordfish.)"),
			new PzFile("letters/complaint.txt", "To Olga. Please stop writing the password on the biscuit tin. From now on nobody writes it down. We only write down how to find it:\nthe name of the cook's parrot, and right behind it the year in which it came aboard.  - The captain"),
			new PzFile("letters/thanks.txt", "Dear Olga, thank you for the biscuits. There was a word on the tin that somebody has scratched out. Is it a recipe?"),
			new PzFile("crew/list.txt", "Captain: Mrs Grey. Cook: Bruno. Stoker: Tilda. Lookout: Old Hedda. Cabin boy: Ask.\nParrots: Pickles (belongs to Hedda), Admiral (belongs to the cook), Biscuit (belongs to nobody, and says so)."),
			new PzFile("crew/diary.txt", "1968. We were all still young. Tilda came aboard, and three days later she had repaired the engine.\nThree years after Tilda the cook came, with one bag and no parrot.\nBruno's first year was a lonely one. On the day it was over, he bought a parrot from a sailor who was glad to be rid of it.") };
		protected override string Name { get { return "office"; } } protected override PzFile[] Files { get { return files; } }
		protected override string Hello { get { return "HARBOUR OFFICE   machine 1 of 2   (somebody has stuck chewing gum on the 7)\nThe door is locked. Words I know:  help"; } }
		protected override string Door(string s, out bool open, out bool wrong) { open = PzText.Bare(s) == "admiral1972"; wrong = !open && s.Length > 0; if (s.Length == 0) return "Say something to it, for example:  door swordfish"; if (open) return "The door says: click."; string b = PzText.Bare(s); return b == "swordfish" ? "The door sighs." : b == "admiral" ? "The door says: is that all?" : "The door says: no."; }
		public override IEnumerable<string> Answer() { yield return A("list"); yield return A("read readme.txt"); yield return A("go letters"); yield return A("read complaint.txt"); yield return A("go back"); yield return A("go crew"); yield return A("read list.txt"); yield return A("read diary.txt"); yield return A("door admiral1972"); }
		public override IEnumerable<string> Wrong() { yield return A("door pickles1972"); yield return A("door admiral1971"); yield return A("dance"); }
	}

	/// <summary>The second machine: the door asks for a number, the rule is in a file whose letters were moved, and by how much, and with what, is told in others.</summary>
	public sealed class PzTermDeep : PzTerm
	{
		const int Steps = 8, Hour = 16; const string rule = "TAKE THE NUMBER THE DOOR SAYS. TURN IT BACK TO FRONT. TAKE THE SMALLER OF THE TWO AWAY FROM THE LARGER. TO THAT ADD THE HOUR AT WHICH THE CLOCK IN MY CABIN STOPPED."; int asks; PzFile[] files;
		protected override void Start()
		{
			base.Start(); PzDice d = Dice(); do asks = d.Next(102, 988); while (Math.Abs(asks % 10 - asks / 100) < 2 || asks / 10 % 10 == 0 || asks % 10 == 0);
			files = new[] {
				new PzFile("readme.txt", "This machine is newer, and it does not take passwords. The door says a number and wants another one back.\nType  door  to hear it. Type  door 123  to answer.\nThe rule is in the folder keeper. I have moved every letter of it on by some steps, so that visitors can look at it without learning anything.  - O."),
				new PzFile("crew/list.txt", "Aboard when we sailed: Mrs Grey, Tilda, Bruno, Hedda, Ask, and the twins Ib and Ob. (I don't count myself. I am cargo.)"),
				new PzFile("crew/log.txt", "Monday: Bruno and Ib rowed ashore for onions.\nTuesday: The boat came back with onions, and Ib.\nWednesday: A castaway, Nils. He can cook. He stays.\nThursday: Hedda moved to a ship with a better view. Three of her nieces came in her place.\nFriday: Mrs Grey has a cold. Saturday: Everybody has a cold. Sunday: Nils went off with a mermaid. (He says.)"),
				new PzFile("keeper/rule.txt", PzShift.Moved(rule, Steps)),
				new PzFile("keeper/steps.txt", "How many steps? As many as there are people aboard now, on Sunday evening. Whoever moves the letters back can use:  turn rule.txt 3  (or however many it is)."),
				new PzFile("cargo/holds.txt", "Hold 1: onions. Hold 2: onions. Hold 3: a piano (nobody asked). Hold 4: onions."),
				new PzFile(".cabin/clock.txt", "The clock stopped on the day the water came, at half past four. The sun was going down, and we were having our second tea.\n(Ship's clocks count from 0 to 24, like railways.)") };
		}
		int Want { get { int b = asks % 10 * 100 + asks / 10 % 10 * 10 + asks / 100; return Math.Abs(asks - b) + Hour; } }
		protected override string Name { get { return "deep"; } } protected override PzFile[] Files { get { return files; } } protected override string More { get { return "\nturn <file> <steps>     moves its letters back\nlist all        also what is hidden"; } }
		protected override string Hello { get { return "MACHINE 2 OF 2   (this one has read the manual)\nThe door is locked. Words I know:  help"; } }
		protected override string Own(string w, string r, string dir)
		{
			if (w != "turn") return null; string[] f = r.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int n; if (f.Length != 2 || !int.TryParse(f[1], out n)) return "Like this:  turn rule.txt 3"; PzFile x = File(dir, f[0]); if (x == null) return "There is no file of that name here."; if (Math.Abs(n) > 25) return "There are only 26 letters."; return PzShift.Moved(x.Text.ToUpperInvariant(), -n);
		}
		protected override string Door(string s, out bool open, out bool wrong) { open = wrong = false; if (s.Length == 0) return "The door says: " + asks + ". And you?"; List<int> n = PzText.Numbers(s); if (n.Count != 1) return "The door only understands numbers."; open = n[0] == Want; wrong = !open; return open ? "The door says: oh." : "The door says: " + n[0] + "? No."; }
		public override IEnumerable<string> Answer() { yield return A("list all"); yield return A("read readme.txt"); yield return A("door"); yield return A("go keeper"); yield return A("read steps.txt"); yield return A("go back"); yield return A("go crew"); yield return A("read log.txt"); yield return A("go back"); yield return A("go keeper"); yield return A("turn rule.txt " + Steps); yield return A("go back"); yield return A("go .cabin"); yield return A("read clock.txt"); yield return A("door " + Want); }
		public override IEnumerable<string> Wrong() { yield return A("door " + asks); yield return A("door " + (Want - Hour)); yield return A("door " + (Want - 12)); }
		/// <summary>The number the door says (the check).</summary>
		public int Asks { get { return asks; } }
	}

	/// <summary>
	/// The last lock, in three parts: what stood over every second door; the light it lights, which counts from rock to rock; and five levers in their order.
	/// </summary>
	public sealed class PzLast : PzLevel
	{
		const string First = "LIGHTHOUSE", ring = "RNAEDPLTS"; const string Second = "PLANTED"; int[] flashes; const int From = 7; // (letters on the rocks, with the sun; he begins at the gull's)
		static readonly string[] levers = { "anchor", "bell", "fish", "key", "star" }; static readonly int[] right = { 3, 0, 4, 2, 1 };
		static readonly string[] clues = { "The key comes before the fish, but not right before it.", "The bell is neither first nor second.", "The star has the anchor on one side and the fish on the other.", "The bell and the anchor are not next to each other.", "The anchor is neither first nor last." };
		int stage; List<int> pulled; string line = "", said = ""; float time; bool lit; int group = -1;
		protected override void Start() { stage = 0; pulled = new List<int>(); said = ""; var f = new List<int>(); int at = From; foreach (char c in Second) { int to = ring.IndexOf(c); f.Add((to - at + 8) % 9 + 1); at = to; } flashes = f.ToArray(); }
		protected override string Body() { return N(stage) + "," + string.Concat(pulled.Select(N).ToArray()) + "," + PzText.Esc(said); }
		protected override bool Take(string b) { string[] f = b.Split(','); int s = I(f[0]); if (s < 0 || s > 2 || f[1].Length > 5 || f[1].Any(c => c < '0' || c > '4') || f[1].Distinct().Count() != f[1].Length) return false; stage = s; pulled = f[1].Select(c => c - '0').ToList(); said = PzText.Un(f[2]); return true; }
		protected override bool Do(string m)
		{
			if (m[0] == 'a') { if (stage > 1) return false; string s = PzText.Un(m.Substring(1)); if (s.Trim().Length == 0 || s.Length > 30) return false; if (PzText.Same(s, stage == 0 ? First : Second)) { stage++; said = ""; line = ""; return true; } said = s; return Miss(); }
			if (m[0] != 'p' || stage != 2) return false; int i = I(m.Substring(1)); if (i < 0 || i > 4 || pulled.Contains(i)) return false; pulled.Add(i); if (pulled.Count < 5) return true; if (pulled.SequenceEqual(right)) { Solved = true; return true; } pulled.Clear(); return Miss();
		}
		/// <summary>Every order of the levers that keeps the clues (the check: there must be one).</summary>
		public static List<int[]> Orders()
		{
			var l = new List<int[]>(); for (int n = 0; n < 3125; n++) { int[] p = { n % 5, n / 5 % 5, n / 25 % 5, n / 125 % 5, n / 625 }; if (p.Distinct().Count() < 5) continue; Func<int, int> at = k => Array.IndexOf(p, k); int a = at(0), b = at(1), f = at(2), k0 = at(3), s = at(4); if (k0 < f - 1 && b > 1 && Math.Abs(a - s) == 1 && Math.Abs(s - f) == 1 && Math.Abs(b - a) != 1 && a != 0 && a != 4) l.Add(p); }
			return l;
		}
		/// <summary>The word the light spells (the check).</summary>
		public string Spelled { get { string s = ""; int at = From; foreach (int f in flashes) { at = (at + f) % 9; s += ring[at]; } return s; } }
		public override string Foot { get { return stage == 0 ? "One of three." : stage == 1 ? "Two of three. The light begins again after a long pause." : "Three of three. Pulled: " + pulled.Count + " of 5."; } }
		public override void Type(char c) { if (stage < 2 && !char.IsControl(c) && line.Length < 30) line += c; }
		void Give() { string s = line; line = ""; if (s.Trim().Length > 0) Act("a" + PzText.Esc(s)); }
		public override void Press(PcKey k) { if (k == PcKey.Back && line.Length > 0) line = line.Substring(0, line.Length - 1); else if (k == PcKey.Enter) Give(); }
		public override void Down(int x, int y, int b, bool twice) { if (stage < 2) { if (In(x, y, 424, 275, 78, 22)) Give(); return; } for (int i = 0; i < 5; i++) if (In(x, y, LX(i), 176, 56, 112)) Act("p" + N(i)); }
		static int LX(int i) { return 84 + i * 72; }
		/// <summary>Each number is that many short lights; the group being shown is counted, so that nobody loses the thread.</summary>
		public override bool Tick(float dt) { if (stage != 1) return false; time += dt; float t = time; const float beat = .62f, gap = 2f, end = 4f; float all = flashes.Sum(f => f * beat + gap) + end; t %= all; bool l = false; int g0 = -1; for (int i = 0; i < flashes.Length; i++) { float n = flashes[i] * beat; if (t < n) { l = t % beat < beat * .5f; g0 = i; break; } t -= n; if (t < gap) { g0 = i; break; } t -= gap; } if (l == lit && g0 == group) return false; lit = l; group = g0; return true; }
		public override void Draw(PcScreen g)
		{
			g.Fill(0, 0, W, H, 0x0A1428); for (int i = 0; i < 40; i++) g.Set(i * 137 % 510, i * 53 % 120, i % 3 == 0 ? 0xFFFFFF : 0x7A8AAA); g.Fill(0, 150, W, H - 150, 0x0E2C4C); for (int i = 0; i < 30; i++) { int x = i * 97 % 500, y = 156 + i * 61 % 140; g.Line(x, y, x + 5, y - 2, 0x1C4A74); g.Line(x + 5, y - 2, x + 10, y, 0x1C4A74); }
			if (stage < 2) { int tx = 40, ty = 66; if (stage == 1 && lit) { g.Poly(0x34362C, -1, tx + 32, ty + 14, 512, 0, 512, 70, tx + 32, ty + 22); } g.Poly(0x3A4450, 0, 8, 262, 20, 220, 70, 204, 130, 214, 158, 262); PzArt.Tower(g, tx, ty); if (stage == 0) { g.Fill(tx + 23, ty + 9, 18, 11, 0x20283A); } else if (lit) { g.Oval(tx + 18, ty + 2, 28, 26, 0xFFFBD0, 0xFFE070); } else g.Fill(tx + 23, ty + 9, 18, 11, 0x6A6040); }
			if (stage == 0)
			{
				PzArt.Bubble(g, 190, 60, 300, 130); int y = 76; foreach (string s in new[] { "Every second door you came through has", "told you something.", "", "Read again what stood over them, from the", "second door to this one. A name begins with", "a letter, and ten letters make a word.", "", "Say it, and there will be light." }) { g.Text(204, y, s, 0); y += 13; }
			}
			else if (stage == 1)
			{
				g.Text(190, 14, "It shines! And it counts.", 0xFFFFFF, true); g.Text(190, 28, "Begin at the gull and go round with the sun, clockwise.", 0xC8D4E8); g.Text(190, 41, "Every row of lights takes you to a letter.", 0xC8D4E8); int cx = 340, cy = 158; for (int i = 0; i < 9; i++) { double a = i * 2 * Math.PI / 9 - Math.PI / 2; int x = cx + (int)(Math.Cos(a) * 124) - 22, y = cy + (int)(Math.Sin(a) * 84) - 15; g.Oval(x, y + 6, 44, 28, 0x4A525C, 0); g.Oval(x + 1, y + 1, 42, 26, 0x9AA4AE, 0); g.Middle(x, y + 7, 45, ring[i].ToString(), PzArt.Ink, true, 2); if (i == From) { g.Draw(PzArt.Pic("gull"), x - 26, y - 14); } }
				PzArt.Arrow(g, cx - 10, cy - 46, 20, 1, 0x5C7CA4); g.Middle(cx - 60, cy - 20, 120, "row of lights:", 0xC8D4E8); g.Middle(cx - 60, cy - 4, 120, group < 0 ? "(pause)" : (group + 1) + " of " + flashes.Length, 0xFFE070, true, 2);
			}
			else
			{
				g.Text(84, 14, "The word turned the wall round. Five levers, and a note:", 0xFFFFFF, true); for (int i = 0; i < clues.Length; i++) g.Text(96, 36 + i * 17, clues[i], 0xFFF0C0); g.Text(84, 128, "\"First\" is the one you pull first. A wrong order, and all five spring back.", 0xC8D4E8);
				for (int i = 0; i < 5; i++) { int x = LX(i), n = pulled.IndexOf(i); g.Raised(x, 150, 56, 138, 0x5A6470); g.Fill(x + 24, 192, 8, 84, 0x181410); int y = n >= 0 ? 250 : 192; g.Fill(x + 26, Math.Min(y + 8, 234), 4, Math.Abs(y + 8 - 234), 0xB8C0C8); g.Oval(x + 16, y, 24, 24, n >= 0 ? 0xF4C030 : 0xE84028, PzArt.Ink); if (n >= 0) g.Middle(x + 16, y + 8, 25, N(n + 1), PzArt.Ink, true); g.Fill(x + 11, 154, 34, 34, 0xFFFFFF); g.Draw(PzArt.Pic(levers[i]), x + 12, 155); }
			}
			if (stage < 2) { g.Fill(0, 268, W, 40, PcLook.Face); g.Groove(0, 268, W); g.Right(88, 283, stage == 0 ? "The word:" : "The letters:"); g.Fill(96, 279, 320, 15, 0xFFFFFF); g.Sunken(96, 279, 320, 15); g.Text(100, 283, line); PzArt.Button(g, 424, 275, 78, 22, "Say it"); if (said.Length > 0) g.Text(96, 298, "Not \"" + PcFont.Fit(said, 220) + "\".", PzArt.Bad); }
		}
		public override IEnumerable<string> Answer() { if (stage == 0) yield return "a" + First.ToLowerInvariant(); if (stage == 1) yield return "a" + Spelled.ToLowerInvariant(); for (int k = 0; k < 2 && stage == 2 && !Solved; k++) foreach (int i in Orders()[0]) if (!pulled.Contains(i)) yield return "p" + N(i); }
		public override IEnumerable<string> Wrong() { yield return "acaptain"; yield return "aplanted"; }
		public override void Hand(IPzHand h, string m) { if (m[0] == 'p') h.Click(LX(I(m.Substring(1))) + 28, 210); else { h.Write(PzText.Un(m.Substring(1))); h.Key(PcKey.Enter); } }
	}
}
