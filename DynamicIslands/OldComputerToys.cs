using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>The icons of the small things in Tools and Downloads.</summary>
	static class PcToyArt
	{
		public static bool Icon(PcScreen s, string name)
		{
			switch (name)
			{
				case "calc": s.Fill(5, 2, 22, 28, 0x6A6A66); s.Frame(5, 2, 22, 28, 0); s.Fill(8, 5, 16, 6, 0xC8DCA0); s.Frame(8, 5, 16, 6, 0); s.Fill(18, 7, 4, 1, 0x204010); s.Fill(18, 9, 4, 1, 0x204010); for (int i = 0; i < 12; i++) s.Fill(8 + i % 4 * 4 + (i % 4 > 0 ? 0 : 0), 14 + i / 4 * 5, 3, 3, i % 4 == 3 ? 0xF08A24 : 0xFFFFFF); return true;
				case "eyes": for (int i = 0; i < 2; i++) { s.Oval(1 + i * 15, 6, 15, 20, 0xFFFFFF, 0); s.Oval(6 + i * 15, 13, 7, 9, 0x3A6CF0, 0); s.Fill(9 + i * 15, 15, 2, 3, 0xFFFFFF); } return true;
				case "leaks": s.Raised(2, 6, 28, 20, 0xD8D8D4); s.Fill(6, 10, 20, 8, 0x083060); s.Fill(6, 14, 13, 4, 0x48A8E4); s.Oval(13, 19, 6, 9, 0x48D8E4, 0x0C3C70); s.Poly(0x48D8E4, -1, 16, 15, 19, 21, 13, 21); return true;
				case "bottle": s.Poly(0x3CC08A, 0, 10, 12, 13, 8, 13, 3, 19, 3, 19, 8, 22, 12, 22, 29, 10, 29); s.Fill(13, 1, 6, 4, 0xB07A3C); s.Fill(13, 15, 7, 11, 0xFFF4D0); s.Fill(14, 17, 5, 1, 0x804010); s.Fill(14, 20, 4, 1, 0x804010); s.Fill(11, 13, 1, 12, 0xC8FFE4); return true;
				case "gull": PcGull.Shape(s, 2, 4, 1, 0, false); return true;
			}
			return false;
		}
	}

	/// <summary>Stig, the gull: comes flying, takes an icon from the desktop and puts it down somewhere else, walks about, and flies when it is touched.</summary>
	public sealed class PcGull
	{
		readonly PcOs os; readonly Random r; float x = PcOs.W + 20, y = 40, tx, ty, t, wait; int state, dir = -1; string takes, icon; public bool Gone;
		public PcGull(PcOs os) { this.os = os; r = os.Chance; List<PcThing> l = PcShelves.Desktop(os).Where(d => d.Key != "bin").ToList(); PcThing one = l[r.Next(l.Count)]; int[] s; takes = one.Key; icon = one.Icon; int X = one.HomeX, Y = one.HomeY; if (os.Data.Spots.TryGetValue(takes, out s)) { X = s[0]; Y = s[1]; } else if (X < 0) { X = 200; Y = 200; } tx = X + 26; ty = Y - 20; }
		/// <summary>The icon it carries through the air (it isn't in its place then).</summary>
		internal string Has { get { return state == 2 ? takes : null; } }
		bool Air { get { return state != 3; } }
		public void Tick(float dt)
		{
			t += dt; wait -= dt;
			switch (state)
			{
				case 0: if (Go(dt, 190)) { state = 1; wait = .7f; os.Host.Sound(PcSound.Card); } break;
				case 1: if (wait <= 0) { state = 2; int[] to = PcShelf.Room(os, takes, 174 + r.Next(330), 50 + r.Next(300)); tx = to[0] + 26; ty = to[1] - 20; } break;
				case 2: if (Go(dt, 120)) { Drop(); state = 5; tx = x + (x > 320 ? -80 : 80); ty = PcOs.DeskH - 25; } break;
				case 5: if (Go(dt, 160)) { state = 3; wait = 16; dir = r.Next(2) * 2 - 1; } break;
				case 3: bool peck = t % 5 > 3.6f; if (!peck) x += dir * dt * 34; if (x < 6) dir = 1; if (x > PcOs.W - 40) dir = -1; if (r.NextDouble() < dt * .15) dir = -dir; if (wait <= 0) Shoo(false); break;
				case 4: x += dir * dt * 210; y -= dt * 150; if (y < -40) Gone = true; break;
			}
		}
		bool Go(float dt, float v) { float dx = tx - x, dy = ty - y, d = (float)Math.Sqrt(dx * dx + dy * dy); if (Math.Abs(dx) > 2) dir = dx > 0 ? 1 : -1; if (d < v * dt + 1) { x = tx; y = ty; return true; } x += dx / d * v * dt; y += dy / d * v * dt; return false; }
		void Drop() { if (takes == null || state != 2) return; os.Data.Spots[takes] = PcShelf.Room(os, takes, (int)Math.Round(x) - 26, (int)Math.Round(y) + 20); os.Data.Version++; os.Host.Changed("i"); takes = null; os.Host.Sound(PcSound.Card); }
		public void Shoo(bool loud) { if (state == 4) return; Drop(); state = 4; if (loud) os.Host.Sound(PcSound.Ding); }
		public bool On(int mx, int my) { return mx >= x - 2 && mx < x + 32 && my >= y - 2 && my < y + 28; }
		public void Draw(PcScreen g) { bool peck = state == 3 && t % 5 > 3.6f && t % .5f > .25f; if (state == 2) g.Draw(PcArt.Icon(icon), (int)x - 2, (int)y + 22); Shape(g, (int)x, (int)y, dir, Air && state != 1 ? 1 + (int)(t * 8) % 2 : 0, peck, state == 3 && !(t % 5 > 3.6f) ? (int)(t * 8) % 2 : 0); }
		/// <summary>wings: 0 folded, 1 up, 2 down.</summary>
		public static void Shape(PcScreen g, int x, int y, int dir, int wings, bool peck, int step = 0)
		{
			Func<int, int, int> X = (a, w) => dir > 0 ? x + a : x + 29 - a - w; int hy = peck ? 9 : 0;
			g.Oval(X(3, 20), y + 8, 20, 12, 0xFFFFFF, 0); g.Poly(0x606870, 0, X(0, 0), y + 10, X(7, 0), y + 11, X(5, 0), y + 16); g.Oval(X(17, 10), y + 2 + hy, 10, 10, 0xFFFFFF, 0); g.Fill(X(18, 5), y + 10, 5, 4, 0xFFFFFF); g.Poly(0xF0A020, 0x703808, X(26, 0), y + 6 + hy, X(31, 0), y + 8 + hy, X(26, 0), y + 10 + hy); g.Fill(X(22, 2), y + 5 + hy, 2, 2, 0);
			if (wings == 0) { g.Oval(X(4, 14), y + 9, 14, 8, 0xA8B4C0, 0x404850); g.Fill(X(10, 1), y + 19, 1, 5 - step, 0xE08020); g.Fill(X(14, 1), y + 19, 1, 4 + step, 0xE08020); g.Fill(X(10, 3), y + 24 - step, 3, 1, 0xE08020); g.Fill(X(14, 3), y + 23 + step, 3, 1, 0xE08020); }
			else if (wings == 1) g.Poly(0xA8B4C0, 0x404850, X(8, 0), y + 11, X(16, 0), y + 11, X(6, 0), y - 6); else g.Poly(0xA8B4C0, 0x404850, X(8, 0), y + 12, X(17, 0), y + 12, X(5, 0), y + 26);
		}
	}

	/// <summary>A pocket calculator.</summary>
	public sealed class PcCalculator : PcWindow
	{
		static readonly string[] keys = { "C", "<", "%", "/", "7", "8", "9", "x", "4", "5", "6", "-", "1", "2", "3", "+", "+-", "0", ".", "=" }; string shown = "0"; double had; char todo; bool fresh = true; int held = -1; double again; char againDo;
		public PcCalculator() { Icon = "calc"; Title = "Calculator"; W = 168; H = 188; }
		static int KX(int i) { return 9 + i % 4 * 39; } static int KY(int i) { return 38 + i / 4 * 29; }
		public string Shown { get { return shown; } }
		public override void Draw(PcScreen g) { g.Fill(9, 8, W - 18, 20, 0xD8E8C0); g.Sunken(9, 8, W - 18, 20); int w = PcFont.Wide(shown, true); g.Text(W - 14 - w, 15, shown, 0x102008, true); if (todo != 0) g.Text(13, 15, todo.ToString(), 0x607050); for (int i = 0; i < keys.Length; i++) { bool on = held == i; if (on) g.Pushed(KX(i), KY(i), 34, 24); else g.Raised(KX(i), KY(i), 34, 24); g.Middle(KX(i) + (on ? 1 : 0), KY(i) + 9 + (on ? 1 : 0), 34, keys[i], i % 4 == 3 || i < 3 ? 0xA01820 : 0x102088, true); } }
		int Hit(int x, int y) { for (int i = 0; i < keys.Length; i++) if (x >= KX(i) && x < KX(i) + 34 && y >= KY(i) && y < KY(i) + 24) return i; return -1; }
		public override void Down(int x, int y, int b, bool twice) { held = Hit(x, y); } public override void Up(int x, int y, int b) { int h = held; held = -1; if (h >= 0 && Hit(x, y) == h) { Os.Host.Sound(PcSound.Click); Push(keys[h]); } }
		public override void Type(char c) { string s = c == '*' || c == 'X' ? "x" : c == ',' ? "." : c == 'c' ? "C" : c.ToString(); if (keys.Contains(s)) Push(s); } public override void Press(PcKey k) { if (k == PcKey.Enter) Push("="); else if (k == PcKey.Back) Push("<"); else if (k == PcKey.Delete) Push("C"); }
		double Now { get { double d; return double.TryParse(shown, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; } }
		void Put(double d) { if (double.IsNaN(d) || double.IsInfinity(d)) { shown = "Shark!"; had = 0; todo = againDo = '\0'; fresh = true; Os.Host.Sound(PcSound.Ding); return; } d = Math.Round(d, 9); shown = Math.Abs(d) >= 1e13 || d != 0 && Math.Abs(d) < 1e-9 ? d.ToString("0.######e+0", CultureInfo.InvariantCulture) : d.ToString("0.#########", CultureInfo.InvariantCulture); if (shown == "-0") shown = "0"; }
		static double Do(double a, char o, double b) { return o == '+' ? a + b : o == '-' ? a - b : o == 'x' ? a * b : o == '/' ? a / b : b; }
		public void Push(string k)
		{
			char c = k[0]; Os.Dirty(); if (k == "+-") { if (shown.StartsWith("-")) shown = shown.Substring(1); else if (Now != 0) shown = "-" + shown; return; } if (c >= '0' && c <= '9') { if (fresh || shown == "0") shown = ""; fresh = false; if (shown.Count(char.IsDigit) < 13) shown += c; return; } if (c == '.') { if (fresh) shown = "0"; fresh = false; if (!shown.Contains(".")) shown += "."; return; }
			if (c == 'C') { shown = "0"; had = 0; todo = againDo = '\0'; fresh = true; return; } if (c == '<') { if (fresh) return; shown = shown.Length > 1 ? shown.Substring(0, shown.Length - 1) : "0"; if (shown == "-") shown = "0"; return; } if (c == '%') { Put(todo == '+' || todo == '-' ? had * Now / 100 : Now / 100); fresh = true; return; }
			if (c == '=') { if (todo != 0) { again = Now; againDo = todo; double r = Do(had, todo, again); todo = '\0'; Put(r); } else if (againDo != 0) Put(Do(Now, againDo, again)); fresh = true; return; }
			if (todo != 0 && !fresh) Put(Do(had, todo, Now)); if (shown == "Shark!") return; had = Now; todo = c; fresh = true;
		}
	}

	/// <summary>Two eyes that look at the mouse.</summary>
	public sealed class PcEyes : PcWindow
	{
		int mx, my; float wait = 3, blink;
		public PcEyes() { Icon = "eyes"; Title = "Fish eyes"; W = 150; H = 92; }
		public override bool Tick(float dt) { bool was = blink > 0; blink -= dt; wait -= dt; if (wait <= 0) { wait = 2 + (float)Os.Chance.NextDouble() * 5; blink = .16f; } if (mx == Os.MouseX && my == Os.MouseY && was == blink > 0) return false; mx = Os.MouseX; my = Os.MouseY; return true; }
		public override void Draw(PcScreen g)
		{
			for (int i = 0; i < 2; i++)
			{
				int x = 8 + i * 70, cx = x + 32, cy = 46; if (blink > 0) { g.Oval(x, 8, 64, 76, 0xF0A24C, 0); g.Line(x + 6, 48, x + 57, 48, 0x6A3808, 3); continue; } g.Oval(x, 8, 64, 76, 0xFFFFFF, 0); double dx = Os.MouseX - (X + Edge + cx), dy = Os.MouseY - (Y + Edge + Bar + cy), d = Math.Sqrt(dx * dx + dy * dy); if (d > 0) { double m = Math.Min(1, d / 60); dx = dx / d * m * 15; dy = dy / d * m * 21; }
				int px = cx + (int)dx, py = cy + (int)dy; g.Oval(px - 13, py - 13, 26, 26, 0x3A6CF0, 0); g.Oval(px - 7, py - 7, 14, 14, 0); g.Fill(px - 5, py - 6, 4, 4, 0xFFFFFF);
			}
		}
	}

	/// <summary>Looks through the disk for leaks, and finds some.</summary>
	public sealed class PcLeaks : PcWindow
	{
		const int NX = 38, NY = 14; readonly byte[] block = new byte[NX * NY]; float at; bool done; int leaks; string said = "Looking for water where there shouldn't be any...";
		public PcLeaks() { Icon = "leaks"; Title = "Leak finder"; W = NX * 9 + 16; H = NY * 9 + 74; }
		static readonly int[] colours = { 0xFFFFFF, 0x3A6CF0, 0x48D8E4, 0xE8282C, 0xF08A24 }; static readonly string[] words = { "Looking for water where there shouldn't be any...", "Asking the seaweed to move over...", "Counting the holes. Holes are hard to count.", "Found a fish. It says it lives here.", "Hammering softly...", "Nearly there. This is the part that takes long." };
		void Fresh() { var r = new Random(Os.Chance.Next()); for (int i = 0; i < block.Length; i++) block[i] = (byte)(r.Next(3) == 0 ? 1 : 0); at = 0; leaks = 0; done = false; } bool begun;
		public override bool Tick(float dt)
		{
			if (!begun) { begun = true; Fresh(); } if (done) return false; float was = at; at += dt * 34; int a = (int)was, b = Math.Min(block.Length, (int)at); if (a == b) return false; for (int i = a; i < b; i++) { bool leak = (i * 7919 + 13) % 173 == 0; if (leak) { leaks++; Os.Host.Sound(PcSound.Eat); } block[i] = (byte)(leak ? 3 : i % 41 == 7 ? 4 : 2); } said = words[Math.Min(words.Length - 1, b * words.Length / block.Length)];
			if (b >= block.Length) { done = true; int full = Os.Data.Used * 100 / PcData.DiskMost; Os.Say(this, "Leak finder", "leaks", leaks + " leaks found, and stopped with chewing gum. " + (full > 90 ? "The disk is full to the rim! Bail out some documents." : full > 50 ? "The disk is half full. Or half empty." : "Plenty of dry room left on the disk.") + " Documents: " + Os.Data.Files.Count + "."); } return true;
		}
		public override void Draw(PcScreen g) { g.Fill(8, 8, NX * 9, NY * 9, 0xE8E8E4); g.Sunken(8, 8, NX * 9, NY * 9); for (int i = 0; i < block.Length; i++) { int x = 9 + i % NX * 9, y = 9 + i / NX * 9; g.Fill(x, y, 7, 7, colours[block[i]]); g.Frame(x, y, 7, 7, PcLook.Shade); if (block[i] == 4) g.Fill(x + 2, y + 3, 3, 1, 0); } int by = NY * 9 + 20; g.Text(8, by, done ? "Done. Your feet should be dry now." : said); g.Fill(8, by + 16, NX * 9, 14, 0xFFFFFF); g.Sunken(8, by + 16, NX * 9, 14); int n = (int)Math.Min(block.Length, at) * (NX * 9 / 10) / block.Length; for (int i = 0; i < n; i++) g.Fill(10 + i * 10, by + 18, 8, 10, PcLook.Chosen); g.Text(8, by + 38, "Leaks so far: " + leaks, PcLook.Shade); }
	}

	/// <summary>A bottle with a letter in it: a new one every day, the same for everybody in the world.</summary>
	public sealed class PcBottle : PcWindow
	{
		static readonly string[] letters = { "Today is a good day to fix the thing you walked past yesterday.", "A friend will soon ask you where the metal went. You know where the metal went.", "What you lost is not gone. It floats behind you, a little to the left.", "Soon you meet somebody grey with many teeth. Be yourself, but be it on the raft.", "The wind turns when you turn the sail. So don't.", "You will find a fine shell. It will be empty. That is what makes it a shell.", "Give the last potato away. (This letter was written by your friend's potato.)", "An island comes. It always does, just after you went to bed.", "Beware of the third plank from the left.", "If you can read this, your glasses are dry.", "Somebody thinks about you right now. He is under the raft.", "Do one thing slowly today.", "Your anchor is in the water. Is your anchor in the water? Go and look.", "A great treasure waits where nobody has cleaned. Under the bed, that is.", "Today's lucky number is 4. Yesterday's was 4 as well. It has run out of others.", "A gull knows your name, and uses it when you are not there.", "The best map is the one that you drew together.", "Patience! The game or the feeling, both work.", "You will build a staircase. It will go up. Be proud.", "Somebody will push you into the sea today. Laugh first, push later.", "The one who cooks decides what is a spice.", "Nobody has ever regretted one more water bottle.", "It wasn't the shark this time. It was you, with the axe.", "When everything goes wrong, sit down and look at the sea. It has done nothing wrong for days.", "Your raft is exactly as big as it should be. (Two more to the right, and it's perfect.)", "Tonight you'll dream of land. In the morning there will be sand in the bed.", "A secret: chairs work better when you sit on them.", "The far island has better stones. The near island has no way to walk there. Choose.", "He who sleeps in the hammock doesn't row. He who doesn't row chooses the music.", "Look up now and then. That is where they keep the sky.", "Say something kind about your friend's hat.", "Whatever you do next, take a rope with you." };
		public static int Count { get { return letters.Length; } } string day; float wait;
		public PcBottle() { Icon = "bottle"; Title = "Bottle mail"; W = 292; H = 172; }
		public override bool Tick(float dt) { wait -= dt; if (wait > 0) return false; wait = 5; string d = PcShelves.Day(Os) ?? "1"; if (d == day) return false; day = d; return true; }
		public override void Draw(PcScreen g)
		{
			g.Fill(4, 4, W - 8, H - 8, 0x48A8E4); g.Sunken(4, 4, W - 8, H - 8); for (int i = 0; i < 9; i++) g.Fill(10 + i * 61 % 260, 12 + i * 29 % 145, 14, 2, 0x9CD8F8); g.Draw(PcArt.Icon("bottle"), 12, 46, 2); g.Poly(0xFFF4D0, 0x8A5A20, 82, 16, 280, 12, 276, 156, 86, 152); int n; int.TryParse(day ?? "1", NumberStyles.Integer, CultureInfo.InvariantCulture, out n); string s = letters[(int)((uint)(n * 13 + 5) % (uint)letters.Length)];
			g.Text(98, 26, "Day " + (day ?? "1"), 0x8A5A20, true); int y = 46; foreach (string l in PcFont.Lines(s, 164)) { g.Text(98, y, l, 0x402008); y += 14; } g.Text(98, 136, "A new one floats by tomorrow.", 0xA8834C);
		}
	}
}
