using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DynamicIslands.Editor
{
	#region Twin snakes

	/// <summary>The rules of Twin snakes: two sea snakes in one pool, three fish; who bites a wall, the other or itself loses the round; three rounds win. No call into Unity.</summary>
	public sealed class PcTwinGame
	{
		public const int W = 36, H = 24, ToWin = 3, Longest = 300; public enum Phase { Ready, Go, Round, Over }
		public Phase Now; public float Left; public readonly List<int>[] Body = { new List<int>(), new List<int>() }; public readonly int[] Wins = new int[2]; public readonly bool[] Dead = new bool[2]; public readonly List<int> Fish = new List<int>();
		readonly int[] way = new int[2], grow = new int[2]; readonly Queue<int>[] turns = { new Queue<int>(), new Queue<int>() }; readonly Random r; const string Ways = "lrud"; static readonly int[] DX = { -1, 1, 0, 0 }, DY = { 0, 0, -1, 1 };
		public PcTwinGame(Random r) { this.r = r; Round(); }
		public void Round() { for (int s = 0; s < 2; s++) { Body[s].Clear(); Dead[s] = false; grow[s] = 0; turns[s].Clear(); way[s] = s == 0 ? 1 : 0; int y = s == 0 ? H / 3 : H - 1 - H / 3, x = s == 0 ? 6 : W - 7; for (int i = 0; i < 5; i++) Body[s].Add(y * W + x - DX[way[s]] * i); } Fish.Clear(); while (Fish.Count < 3) Drop(); Now = Phase.Ready; Left = 2.4f; }
		public void Match() { Wins[0] = Wins[1] = 0; Round(); }
		void Drop() { for (int k = 0; k < 400; k++) { int c = r.Next(W * H); if (!Fish.Contains(c) && !Body[0].Contains(c) && !Body[1].Contains(c)) { Fish.Add(c); return; } } Fish.Add(-1); }
		public int WayOf(int s) { return way[s]; }
		public void Turn(int s, int w) { if (w >= 0 && w < 4 && turns[s].Count < 3) turns[s].Enqueue(w); }
		static int Next(int cell, int w) { int x = cell % W + DX[w], y = cell / W + DY[w]; return x < 0 || y < 0 || x >= W || y >= H ? -1 : y * W + x; }

		/// <summary>One step of both. True: a fish was eaten.</summary>
		public bool Step()
		{
			if (Now != Phase.Go) return false; var to = new int[2]; bool ate = false;
			for (int s = 0; s < 2; s++) { while (turns[s].Count > 0) { int w = turns[s].Dequeue(); if (w == way[s] || w == (way[s] ^ 1)) continue; way[s] = w; break; } to[s] = Next(Body[s][0], way[s]); }
			// (the ends that move on are free again)
			for (int s = 0; s < 2; s++) { int at = to[s]; bool dead = at < 0; for (int o = 0; o < 2 && !dead; o++) { int n = Body[o].Count - (grow[o] > 0 ? 0 : 1); for (int i = 0; i < n; i++) if (Body[o][i] == at) { dead = true; break; } } Dead[s] = dead; }
			if (to[0] >= 0 && to[0] == to[1]) Dead[0] = Dead[1] = true;
			if (Dead[0] || Dead[1]) { if (!Dead[0]) Wins[0]++; if (!Dead[1]) Wins[1]++; Now = Wins[0] >= ToWin || Wins[1] >= ToWin ? Phase.Over : Phase.Round; Left = 2.6f; return false; }
			for (int s = 0; s < 2; s++) { Body[s].Insert(0, to[s]); if (grow[s] > 0) grow[s]--; else Body[s].RemoveAt(Body[s].Count - 1); int f = Fish.IndexOf(to[s]); if (f < 0) continue; Fish.RemoveAt(f); if (Body[s].Count + grow[s] < Longest - 3) grow[s] += 3; Drop(); ate = true; } return ate;
		}

		/// <summary>How it stands, in a line the other computer can read.</summary>
		public string Text() { var b = new StringBuilder(); b.Append((int)Now).Append('|').Append((int)(Left * 10)).Append('|').Append(Wins[0]).Append('|').Append(Wins[1]).Append('|').Append((Dead[0] ? 1 : 0) + (Dead[1] ? 2 : 0)).Append('|').Append(string.Join(",", Fish.Select(f => f.ToString(CultureInfo.InvariantCulture)).ToArray())); for (int s = 0; s < 2; s++) { b.Append('|').Append(Body[s][0]).Append(':'); for (int i = 1; i < Body[s].Count; i++) { int d = Body[s][i] - Body[s][i - 1]; b.Append(d == -1 ? 'l' : d == 1 ? 'r' : d == -W ? 'u' : 'd'); } } return b.ToString(); }
		public bool Read(string t)
		{
			string[] f = (t ?? "").Split('|'); int now, left, a, b, dead; if (f.Length != 8 || !PcFile.Int(f[0], 3, out now) || !PcFile.Int(f[1], 99, out left) || !PcFile.Int(f[2], ToWin, out a) || !PcFile.Int(f[3], ToWin, out b) || !PcFile.Int(f[4], 3, out dead)) return false; var fish = new List<int>(); foreach (string x in f[5].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { int c; if (x == "-1") continue; if (!PcFile.Int(x, W * H - 1, out c) || fish.Count > 5) return false; fish.Add(c); }
			var bodies = new List<int>[2]; for (int s = 0; s < 2; s++) { string[] p = f[6 + s].Split(':'); int c; if (p.Length != 2 || p[1].Length > Longest || !PcFile.Int(p[0], W * H - 1, out c)) return false; bodies[s] = new List<int> { c }; foreach (char k in p[1]) { int w = Ways.IndexOf(k); if (w < 0) return false; c = Next(c, w); if (c < 0) return false; bodies[s].Add(c); } if (bodies[s].Count < 2) return false; }
			Now = (Phase)now; Left = left / 10f; Wins[0] = a; Wins[1] = b; Dead[0] = (dead & 1) != 0; Dead[1] = (dead & 2) != 0; Fish.Clear(); Fish.AddRange(fish); for (int s = 0; s < 2; s++) { Body[s].Clear(); Body[s].AddRange(bodies[s]); int d = Body[s][0] - Body[s][1]; way[s] = d == -1 ? 0 : d == 1 ? 1 : d == -W ? 2 : 3; } return true;
		}

		/// <summary>The computer's snake: to the nearest fish it can get at, if there is room enough behind it; else to where there is the most. It dozes now and then.</summary>
		public void Think(int s, float awake)
		{
			if (Now != Phase.Go || r.NextDouble() > awake && Free(Next(Body[s][0], way[s]))) return; int head = Body[s][0], best = -1, most = -1, dist = int.MaxValue;
			for (int w = 0; w < 4; w++) { if (w == (way[s] ^ 1)) continue; int at = Next(head, w); if (!Free(at)) continue; int near; int room = Flood(at, out near); bool risky = Math.Abs(at % W - Body[1 - s][0] % W) + Math.Abs(at / W - Body[1 - s][0] / W) == 1; if (risky) room = Math.Min(room, 20) - 4; if (room >= Body[s].Count + 4) room = 100000; if (near < 0) near = 9999; if (room > most || room == most && (near < dist || near == dist && w == way[s])) { most = room; dist = near; best = w; } }
			if (best >= 0 && best != way[s]) { turns[s].Clear(); turns[s].Enqueue(best); }
		}
		bool Free(int c) { return c >= 0 && !Body[0].Contains(c) && !Body[1].Contains(c); }
		int Flood(int from, out int near) { near = -1; var been = new bool[W * H]; foreach (int c in Body[0]) been[c] = true; foreach (int c in Body[1]) been[c] = true; var q = new Queue<int>(); var far = new int[W * H]; q.Enqueue(from); been[from] = true; int n = 0; while (q.Count > 0) { int c = q.Dequeue(); n++; if (near < 0 && Fish.Contains(c)) near = far[c]; for (int w = 0; w < 4; w++) { int t = Next(c, w); if (t >= 0 && !been[t]) { been[t] = true; far[t] = far[c] + 1; q.Enqueue(t); } } } return n; }
	}

	/// <summary>Twin snakes: against the computer's eel, or against somebody at another computer.</summary>
	public sealed class PcTwins : PcDuel
	{
		const int Cell = 13, Top = 34, GX = 8; const float Every = .115f; public readonly PcTwinGame Game = new PcTwinGame(new Random()); public bool Playing; string word = ""; float wait; PcTwinGame.Phase was;
		protected override string Key { get { return "twin"; } }
		public PcTwins() { Icon = "twin"; Title = "Twin snakes"; W = PcTwinGame.W * Cell + 16; H = PcTwinGame.H * Cell + Top + 22; Menus.Add(new PcMenu("Game", () => { var l = new List<PcItem> { new PcItem("Against the eel", Alone, "F2"), new PcItem { Line = true } }; if (Os.Near.Friends.Count == 0) l.Add(new PcItem("Nobody sits next door", null, null, false, true)); foreach (PcNear.Friend f in Os.Near.Friends.Take(6)) { PcNear.Friend who = f; l.Add(new PcItem("Ask " + f.Name, () => { Playing = false; Ask(who); }, null, false, Busy)); } l.Add(new PcItem { Line = true }); l.Add(new PcItem("Give up", () => { Stop(); Playing = false; word = ""; }, null, false, !Playing && !Busy)); l.Add(new PcItem("Close", () => Os.Close(this))); return l; })); }
		int Mine { get { return Guest && Busy ? 1 : 0; } }
		public void Alone() { Stop(); Guest = false; Rival = "The eel"; Start(); }
		protected override void Start() { Playing = true; word = ""; if (!Guest) { Game.Match(); if (Busy) Tell(Game.Text()); } was = Game.Now; Os.Dirty(); }
		protected override void Ended(string why) { word = why; Playing = false; }
		protected override void Got(string t)
		{
			if (!Guest) { int w; if (t.Length == 1 && PcFile.Int(t, 3, out w)) Game.Turn(1, w); else if (t == "more" && Game.Now == PcTwinGame.Phase.Over) Game.Match(); return; }
			int before = Game.Body[0].Count + Game.Body[1].Count; if (Game.Read(t)) Heard2(Game.Body[0].Count + Game.Body[1].Count > before && was == PcTwinGame.Phase.Go);
		}
		void Heard2(bool ate) { if (ate) Os.Host.Sound(PcSound.Eat); if (Game.Now != was) { was = Game.Now; if (was == PcTwinGame.Phase.Round || was == PcTwinGame.Phase.Over) Os.Host.Sound(was == PcTwinGame.Phase.Over ? Game.Wins[Mine] >= PcTwinGame.ToWin ? PcSound.Win : PcSound.Lose : PcSound.Boom); } }
		public override bool Tick(float dt)
		{
			if (base.Tick(dt)) return true; if (!Playing || Asking) return false; if (Guest && Busy) return false; if (Small && !Busy) return false; bool ate = false, moved = false;
			if (Game.Now == PcTwinGame.Phase.Over) { Heard2(false); return false; }
			if (Game.Now != PcTwinGame.Phase.Go) { int had = (int)(Game.Left * 1.25f); Game.Left -= dt; if (Game.Left <= 0f) { if (Game.Now == PcTwinGame.Phase.Round) Game.Round(); else Game.Now = PcTwinGame.Phase.Go; wait = 0; } else if ((int)(Game.Left * 1.25f) == had) return false; Heard2(false); Tell(Game.Text()); return true; }
			wait += dt; while (wait >= Every && Game.Now == PcTwinGame.Phase.Go) { wait -= Every; if (!Busy) Game.Think(1, .93f); ate |= Game.Step(); moved = true; } if (moved) { Heard2(ate); Tell(Game.Text()); } return moved;
		}
		void Way(int w) { if (!Playing || Asking) return; if (Guest && Busy) Tell(w.ToString(CultureInfo.InvariantCulture)); else Game.Turn(0, w); }
		void Again() { if (Asking) return; if (!Playing) { if (!Busy) Alone(); return; } if (Game.Now != PcTwinGame.Phase.Over) return; if (Guest && Busy) Tell("more"); else { Game.Match(); Tell(Game.Text()); } }
		public override void Press(PcKey k) { if (k >= PcKey.Left && k <= PcKey.Down) Way((int)k); else if (k == PcKey.F2) Alone(); else if (k == PcKey.Enter) Again(); }
		public override void Type(char c) { int w = "adws".IndexOf(char.ToLowerInvariant(c)); if (w >= 0) Way(w); else if (c == ' ') Again(); }
		public override void Down(int x, int y, int b, bool twice) { Again(); }

		static readonly int[] skin = { 0x46C040, 0x2E9C34, 0xF8E23A, 0xE86A9C, 0xB83C78, 0xFFE4B0 };
		public override void Draw(PcScreen g)
		{
			string me = PcFont.Fit(PcData.Name(Os.Host.Player), 130), other = Rival.Length > 0 ? PcFont.Fit(Rival, 130) : "The eel"; for (int s = 0; s < 2; s++) { bool mine = s == Mine; int x = s == 0 ? 8 : W - 158; g.Fill(x, 6, 150, 20, 0xFFFFFF); g.Sunken(x, 6, 150, 20); g.Fill(s == 0 ? x + 4 : x + 134, 10, 12, 12, skin[s * 3]); g.Frame(s == 0 ? x + 4 : x + 134, 10, 12, 12, 0); string n = mine ? me : other; if (s == 0) g.Text(x + 22, 13, n, 0, mine); else g.Right(x + 128, 13, n, 0, mine); }
			for (int s = 0; s < 2; s++) for (int i = 0; i < PcTwinGame.ToWin; i++) { int x = s == 0 ? 166 + i * 16 : W - 178 - i * 16; g.Oval(x, 10, 12, 12, i < Game.Wins[s] ? 0xF8D038 : 0xB0B0AC, 0x6A6A66); }
			int fw = PcTwinGame.W * Cell, fh = PcTwinGame.H * Cell; g.Sunken(GX, Top, fw, fh); PcScreen.Place p = g.Go(GX, Top, fw, fh); g.Fill(0, 0, fw, fh, 0x0E5C6E); for (int y = 0; y < PcTwinGame.H; y++) for (int x = y & 1; x < PcTwinGame.W; x += 2) g.Fill(x * Cell, y * Cell, Cell, Cell, 0x106478);
			foreach (int f in Game.Fish) if (f >= 0) { int x = f % PcTwinGame.W * Cell, y = f / PcTwinGame.W * Cell; g.Poly(0xF08A24, 0x7A3008, x + 8, y + 6, x + 12, y + 2, x + 12, y + 10); g.Oval(x, y + 2, 10, 9, 0xF08A24, 0x7A3008); g.Fill(x + 2, y + 5, 2, 2, 0xFFFFFF); }
			for (int s = 0; s < 2; s++) { List<int> b = Game.Body[s]; bool dead = Game.Dead[s]; for (int i = b.Count - 1; i >= 0; i--) { int x = b[i] % PcTwinGame.W * Cell, y = b[i] / PcTwinGame.W * Cell, m = i == b.Count - 1 ? 3 : 1, c = dead ? i % 2 == 0 ? 0x8C9C8C : 0x74847A : i % 4 == 0 ? skin[s * 3 + 2] : skin[s * 3 + i % 2]; g.Fill(x + m, y + m, Cell - 2 * m, Cell - 2 * m, c); if (i > 0) { int nx = b[i - 1] % PcTwinGame.W * Cell, ny = b[i - 1] / PcTwinGame.W * Cell; g.Fill((x + nx) / 2 + 2, (y + ny) / 2 + 2, Cell - 4, Cell - 4, c); } }
				int hx = b[0] % PcTwinGame.W * Cell, hy = b[0] / PcTwinGame.W * Cell, w = Game.WayOf(s), dx = w == 0 ? -1 : w == 1 ? 1 : 0, dy = w == 2 ? -1 : w == 3 ? 1 : 0; g.Fill(hx, hy, Cell, Cell, dead ? 0x8C9C8C : skin[s * 3]); g.Frame(hx, hy, Cell, Cell, 0x10282C); int ex = hx + 5 + dx * 3, ey = hy + 5 + dy * 3; for (int k = -1; k <= 1; k += 2) { g.Fill(ex + dy * 3 * k, ey + dx * 3 * k, 3, 3, 0xFFFFFF); g.Fill(ex + dy * 3 * k + 1, ey + dx * 3 * k + 1, 1, 1, 0); } }
			string a = null, c2 = null; int won = Game.Wins[Mine] >= PcTwinGame.ToWin ? 1 : 0;
			if (Asking) { a = "Asking " + Rival + "..."; c2 = "The question is on the other screen."; } else if (!Playing) { a = word.Length > 0 ? word : "Two snakes, one pool"; c2 = "Space: against the eel. Friends: in the Game menu."; } else if (Game.Now == PcTwinGame.Phase.Over) { a = won == 1 ? "You win the pool!" : other + " wins the pool."; c2 = "Space: once more"; } else if (Game.Now == PcTwinGame.Phase.Round) { a = Game.Dead[0] && Game.Dead[1] ? "Bump! Nobody gets that one." : Game.Dead[Mine] ? "Ouch! That one goes to " + other + "." : "That one is yours!"; } else if (Game.Now == PcTwinGame.Phase.Ready) { a = Game.Left > 1.6f ? "Ready..." : Game.Left > .8f ? "Steady..." : "Go!"; c2 = "You are the " + (Mine == 0 ? "green" : "pink") + " one. Don't bite anything but fish."; }
			if (a != null) { int w = Math.Max(PcFont.Wide(a, true), c2 != null ? PcFont.Wide(c2) : 0) + 30, x = (fw - w) / 2; g.Raised(x, 126, w, c2 != null ? 46 : 32); g.Middle(x, 138, w, a, 0, true); if (c2 != null) g.Middle(x, 154, w, c2); } g.Back(p);
			g.Text(9, H - 13, "Arrow keys or W, A, S, D. Three rounds win.", PcLook.Shade);
		}
	}

	#endregion

	#region Sea battle

	/// <summary>The rules of Sea battle: ten by ten squares each, five ships, a hit gives another shot. Kept for the whole world as a line of text (IPcHost.Keep "sea"), so that two players can play over days, from any computer.</summary>
	public sealed class PcSeaGame
	{
		public const string Key = "sea"; public const int N = 10; public static readonly int[] Long = { 5, 4, 3, 3, 2 }; public static readonly string[] ShipNames = { "Oil tanker", "Paddle steamer", "Fishing boat", "Ferry", "Bathtub" };
		public readonly string[] Name = { "", "" }; /// <summary>A ship is its first square, and 100 more when it stands upright; null: not laid yet.</summary>
		public readonly int[][] Ships = new int[2][]; public readonly bool[][] Shot = { new bool[100], new bool[100] }; /// <summary>Whose shot it is; the last square that was shot at (on the other's sea).</summary>
		public int Turn, Last = -1;
		public bool Both { get { return Ships[0] != null && Ships[1] != null; } }
		public int Winner { get { return !Both ? -1 : Sunk(1) == 5 ? 0 : Sunk(0) == 5 ? 1 : -1; } }
		public static IEnumerable<int> Squares(int ship, int kind) { int at = ship % 100, up = ship / 100; for (int i = 0; i < Long[kind]; i++) yield return at + i * (up == 1 ? N : 1); }
		public static bool Fits(int ship, int kind) { int x = ship % 10, y = ship % 100 / 10; return ship >= 0 && ship < 200 && (ship >= 100 ? y + Long[kind] <= N : x + Long[kind] <= N); }
		/// <summary>Five ships that lie in the sea and not over each other (but: one that isn't laid yet is -1 and passes when part).</summary>
		public static bool Good(int[] s, bool part = false) { if (s == null || s.Length != 5) return false; var on = new HashSet<int>(); for (int k = 0; k < 5; k++) { if (s[k] < 0 && part) continue; if (!Fits(s[k], k)) return false; foreach (int q in Squares(s[k], k)) if (!on.Add(q)) return false; } return true; }
		public static int[] Any(Random r) { while (true) { var s = new int[5]; for (int k = 0; k < 5; k++) do s[k] = r.Next(200); while (!Fits(s[k], k)); if (Good(s)) return s; } }
		/// <summary>The kind of ship on this square of a player's sea; -1: water.</summary>
		public int ShipAt(int side, int cell) { if (Ships[side] != null) for (int k = 0; k < 5; k++) foreach (int q in Squares(Ships[side][k], k)) if (q == cell) return k; return -1; }
		public bool IsSunk(int side, int kind) { return Ships[side] != null && Squares(Ships[side][kind], kind).All(q => Shot[side][q]); }
		public int Sunk(int side) { int n = 0; for (int k = 0; k < 5; k++) if (IsSunk(side, k)) n++; return n; }
		public int SideOf(string name) { return Name[0] == name ? 0 : Name[1] == name ? 1 : -1; }
		/// <summary>False: not now, or not there.</summary>
		public bool Fire(int side, int cell) { if (!Both || Winner >= 0 || Turn != side || cell < 0 || cell > 99 || Shot[1 - side][cell]) return false; Shot[1 - side][cell] = true; Last = cell; if (ShipAt(1 - side, cell) < 0) Turn = 1 - side; return true; }
		public bool Lay(string name, int[] ships) { int s = SideOf(name); if (s < 0) s = Name[0].Length == 0 ? 0 : Name[1].Length == 0 ? 1 : -1; if (s < 0 || Both || !Good(ships)) return false; Name[s] = name; Ships[s] = ships; Turn = 1 - s; return true; }

		static string Bits(bool[] b) { return new string(b.Select(x => x ? '1' : '0').ToArray()); }
		static string Line(int[] s) { return s == null ? "" : string.Join(",", s.Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray()); }
		static int[] ShipsOf(string s) { if (string.IsNullOrEmpty(s)) return null; string[] f = s.Split(','); if (f.Length != 5) return null; var r = new int[5]; for (int i = 0; i < 5; i++) if (!PcFile.Int(f[i], 199, out r[i])) return null; return Good(r) ? r : null; }
		public string Text() { return string.Join("\n", new[] { Name[0], Name[1], Line(Ships[0]), Line(Ships[1]), Bits(Shot[0]), Bits(Shot[1]), Turn.ToString(CultureInfo.InvariantCulture), (Last + 1).ToString(CultureInfo.InvariantCulture) }); }
		/// <summary>Never null: an empty sea when there is nothing.</summary>
		public static PcSeaGame Read(string s)
		{
			var g = new PcSeaGame(); string[] f = (s ?? "").Split('\n'); int t, l; if (f.Length != 8 || f[4].Length != 100 || f[5].Length != 100 || !PcFile.Int(f[6], 1, out t) || !PcFile.Int(f[7], 100, out l)) return g; g.Name[0] = f[0]; g.Name[1] = f[1]; g.Ships[0] = ShipsOf(f[2]); g.Ships[1] = ShipsOf(f[3]); for (int i = 0; i < 100; i++) { g.Shot[0][i] = f[4][i] == '1'; g.Shot[1][i] = f[5][i] == '1'; } g.Turn = t; g.Last = l - 1; return g;
		}
		public static string LayOrder(string name, int[] ships) { return "lay\n" + name + "\n" + Line(ships); }
		public static string FireOrder(string name, int cell) { return "fire\n" + name + "\n" + cell.ToString(CultureInfo.InvariantCulture); }
		public static string NewOrder(string name) { return "new\n" + name + "\n"; }
		/// <summary>The host carries an order out; null: it can't be done.</summary>
		public static string Joined(string had, string came)
		{
			string[] f = (came ?? "").Split('\n'); if (f.Length != 3) return null; string name = PcData.Name(f[1]); PcSeaGame g = Read(had); int cell;
			// (a new sea: when the old game is over, or one of the two who play it wants it)
			if (f[0] == "new") return g.Name[0].Length == 0 || g.Winner < 0 && g.Both && g.SideOf(name) < 0 ? null : new PcSeaGame().Text();
			if (f[0] == "lay") { int[] s = ShipsOf(f[2]); return s != null && g.Lay(name, s) ? g.Text() : null; }
			if (f[0] == "fire") { int side = g.SideOf(name); return side >= 0 && PcFile.Int(f[2], 99, out cell) && g.Fire(side, cell) ? g.Text() : null; } return null;
		}

		/// <summary>Where the computer's admiral shoots: next to a hit that hasn't sunk yet, else on every other square where the longest ship left still fits.</summary>
		public int Aim(int side, Random r)
		{
			int o = 1 - side; Func<int, bool> free = c => !Shot[o][c]; var hits = Enumerable.Range(0, 100).Where(c => Shot[o][c] && ShipAt(o, c) >= 0 && !IsSunk(o, ShipAt(o, c))).ToList(); var good = new List<int>();
			foreach (int h in hits) for (int d = 0; d < 4; d++) { int dx = d == 0 ? -1 : d == 1 ? 1 : 0, dy = d == 2 ? -1 : d == 3 ? 1 : 0, x = h % 10 + dx, y = h / 10 + dy; if (x < 0 || y < 0 || x > 9 || y > 9 || !free(y * 10 + x)) continue; int c = y * 10 + x, bx = h % 10 - dx, by = h / 10 - dy; good.Add(c); if (bx >= 0 && by >= 0 && bx < 10 && by < 10 && hits.Contains(by * 10 + bx)) for (int k = 0; k < 8; k++) good.Add(c); }
			if (good.Count == 0) good = Enumerable.Range(0, 100).Where(c => free(c) && (c % 10 + c / 10) % 2 == 0).ToList(); if (good.Count == 0) good = Enumerable.Range(0, 100).Where(free).ToList(); return good.Count == 0 ? -1 : good[r.Next(good.Count)];
		}
	}

	/// <summary>Sea battle: with the others of the world, a shot now and one tomorrow, or against the computer's admiral.</summary>
	public sealed class PcSea : PcWindow
	{
		const int Cell = 18, LX = 26, RX = 242, TY = 48, Side = Cell * PcSeaGame.N; PcSeaGame game; string seen; bool alone; readonly int[] mine = { -1, -1, -1, -1, -1 }; int hold, up, overCell = -1, overSide, held = -1; float think, flash; int flashCell = -1, flashSide; bool wet; bool started;
		public PcSea() { Icon = "sea"; Title = "Sea battle"; W = RX + Side + 12; H = TY + Side + 62; Menus.Add(new PcMenu("Game", () => new List<PcItem> { new PcItem("With the others on board", () => { alone = false; seen = null; Load(); }, null, !alone), new PcItem("Against Admiral Crab", Alone, "F2", alone), new PcItem { Line = true }, new PcItem(alone ? "New game" : "New game for all...", New), new PcItem("Close", () => Os.Close(this)) })); }
		string Me { get { return PcData.Name(Os.Host.Player); } }
		public PcSeaGame Game { get { if (!started) { started = true; Load(); } return game; } }
		int My { get { return alone ? 0 : Game.SideOf(Me); } }
		bool Laying { get { PcSeaGame g = Game; return !g.Both && (My < 0 ? g.Name[0].Length == 0 || g.Name[1].Length == 0 : g.Ships[My] == null); } }
		void Load() { if (alone) return; string s = Os.Host.Kept(PcSeaGame.Key) ?? ""; if (s == seen && game != null) return; PcSeaGame old = game; int was = old != null ? old.SideOf(Me) : -1; game = PcSeaGame.Read(s); bool first = seen == null; seen = s; if (first || old == null) { hold = 0; Clear(); return; } if (game.Ships[0] == null && game.Ships[1] == null && old.Ships.Any(x => x != null)) Clear(); int side = old.Turn; if (game.Last != old.Last || game.Shot[1 - side].Count(b => b) != old.Shot[1 - side].Count(b => b)) Splash(1 - side, game.Last, was); }
		void Clear() { for (int i = 0; i < 5; i++) mine[i] = -1; hold = 0; up = 0; }
		void Splash(int side, int cell, int me) { if (cell < 0) return; flash = .7f; flashCell = cell; flashSide = side; int k = game.ShipAt(side, cell); wet = k < 0; Os.Host.Sound(k < 0 ? PcSound.Splash : PcSound.Boom); if (game.Winner >= 0) Os.Host.Sound(game.Winner == me ? PcSound.Win : PcSound.Lose); }
		public override void Reread() { if (!alone) { Load(); Os.Dirty(); } }
		public void Alone() { started = true; alone = true; game = new PcSeaGame(); game.Name[1] = "Admiral Crab"; Clear(); Os.Dirty(); }
		void New() { if (alone) { Alone(); return; } if (Game.Name[0].Length == 0) { Clear(); return; } if (Game.Winner < 0 && Game.Both && My < 0) { Os.Say(this, "Sea battle", "sea", Game.Name[0] + " and " + Game.Name[1] + " are still at it. Wait until one of them swims."); return; } if (Game.Winner >= 0) { Os.Host.Keep(PcSeaGame.Key, PcSeaGame.NewOrder(Me)); return; } Os.Say(this, "Sea battle", "ask", "Give this battle up and start a new one, for everybody?", new PcItem("New game", () => Os.Host.Keep(PcSeaGame.Key, PcSeaGame.NewOrder(Me))), new PcItem("Cancel", null)); }

		public override bool Tick(float dt)
		{
			bool d = flash > 0f; flash -= dt; if (!alone || game == null) return d; if (game.Winner >= 0 || !game.Both || game.Turn != 1) { think = .9f; return d; } think -= dt; if (think > 0f) return d; think = .9f; int c = game.Aim(1, Os.Chance); if (game.Fire(1, c)) Splash(0, c, 0); return true;
		}
		void Ready() { if (!PcSeaGame.Good(mine)) { Os.Host.Sound(PcSound.Ding); return; } if (alone) { game.Name[0] = Me; game.Ships[0] = (int[])mine.Clone(); game.Ships[1] = PcSeaGame.Any(Os.Chance); game.Turn = 0; } else Os.Host.Keep(PcSeaGame.Key, PcSeaGame.LayOrder(Me, mine)); Os.Host.Sound(PcSound.Click); }
		int At(int x, int y, int left) { x -= left; y -= TY; return x < 0 || y < 0 || x >= Side || y >= Side ? -1 : y / Cell * 10 + x / Cell; }
		int[] With(int cell) { int len = PcSeaGame.Long[hold], x = cell % 10, y = cell / 10; if (up == 1) y = Math.Min(y, 10 - len); else x = Math.Min(x, 10 - len); var s = (int[])mine.Clone(); s[hold] = y * 10 + x + up * 100; return s; }
		static readonly int[] bx = { 26, 98, 170 }; int Button(int x, int y) { if (y < TY + Side + 22 || y >= TY + Side + 44) return -1; for (int i = 0; i < 3; i++) if (x >= bx[i] && x < bx[i] + 66) return i; return -1; }
		public override void Move(int x, int y) { int c = At(x, y, Laying ? LX : RX), s = Laying ? 0 : 1; if (c == overCell && s == overSide) return; overCell = c; overSide = s; Os.Dirty(); }
		public override void Down(int x, int y, int b, bool twice)
		{
			PcSeaGame g = Game; if (g.Winner >= 0) { held = Button(x, y) == 0 ? 0 : -1; return; } if (!Laying) { int c = At(x, y, RX); if (c < 0 || b != 0 || My < 0) return; if (!g.Both || g.Turn != My || g.Shot[1 - My][c]) { Os.Host.Sound(PcSound.Ding); return; } if (alone) { if (g.Fire(0, c)) Splash(1, c, 0); } else Os.Host.Keep(PcSeaGame.Key, PcSeaGame.FireOrder(Me, c)); return; }
			if (b == 1) { up = 1 - up; return; } held = Button(x, y); if (held >= 0) return; int k = (y - TY - 24) / 26; if (x >= RX && y >= TY + 24 && k < 5) { hold = k; mine[k] = -1; return; }
			int at = At(x, y, LX); if (at < 0) return; for (int i = 0; i < 5; i++) if (mine[i] >= 0 && PcSeaGame.Squares(mine[i], i).Contains(at)) { hold = i; up = mine[i] / 100; mine[i] = -1; return; }
			if (mine[hold] >= 0) return; int[] s = With(at); if (!PcSeaGame.Good(s, true)) { Os.Host.Sound(PcSound.Ding); return; } mine[hold] = s[hold]; Os.Host.Sound(PcSound.Card); int next = Array.FindIndex(mine, m => m < 0); if (next >= 0) hold = next;
		}
		public override void Up(int x, int y, int b) { int h = held; held = -1; if (h < 0 || Button(x, y) != h) return; if (Game.Winner >= 0) { New(); return; } if (h == 0) up = 1 - up; else if (h == 1) { int[] s = PcSeaGame.Any(Os.Chance); for (int i = 0; i < 5; i++) mine[i] = s[i]; Os.Host.Sound(PcSound.Card); } else Ready(); }
		public override void Type(char c) { if (Laying && (c == ' ' || c == 'r')) up = 1 - up; } public override void Press(PcKey k) { if (k == PcKey.F2) Alone(); else if (k == PcKey.Enter && Laying) Ready(); }
		public override string Hand(int x, int y) { return !Laying && Game.Both && Game.Winner < 0 && My >= 0 && Game.Turn == My && At(x, y, RX) >= 0 ? "cross" : null; }

		static readonly int[] paint = { 0x5A5A60, 0xB0402C, 0x2C6CB0, 0xE0A030, 0xF0F0EC };
		static void Ship(PcScreen g, int x0, int y0, int ship, int kind, bool sunk, bool ghost = false)
		{
			int len = PcSeaGame.Long[kind] * Cell, x = x0 + ship % 10 * Cell, y = y0 + ship % 100 / 10 * Cell; bool v = ship >= 100; int c = sunk ? 0x46464A : paint[kind], w = Cell - 5; if (ghost) { if (v) g.Dither(x + 3, y + 2, w, len - 4, c); else g.Dither(x + 2, y + 3, len - 4, w, c); return; }
			if (v) { g.Poly(c, 0, x + 9, y + 1, x + 15, y + 8, x + 15, y + len - 5, x + 12, y + len - 2, x + 5, y + len - 2, x + 2, y + len - 5, x + 2, y + 8); g.Fill(x + 6, y + len / 2 - 3, 6, 9, kind == 4 ? 0x9CD8F8 : 0xF4EBD2); g.Fill(x + 8, y + len / 2, 3, 3, 0x303034); } else { g.Poly(c, 0, x + 1, y + 9, x + 8, y + 2, x + len - 5, y + 2, x + len - 2, y + 5, x + len - 2, y + 12, x + len - 5, y + 15, x + 8, y + 15); g.Fill(x + len / 2 - 3, y + 6, 9, 6, kind == 4 ? 0x9CD8F8 : 0xF4EBD2); g.Fill(x + len / 2, y + 8, 3, 3, 0x303034); }
		}
		void Sea(PcScreen g, int left, int side, bool open)
		{
			g.Sunken(left, TY, Side, Side); g.Fill(left, TY, Side, Side, 0x1C6CA8); for (int i = 0; i < 100; i++) if ((i % 10 + i / 10) % 2 == 0) g.Fill(left + i % 10 * Cell, TY + i / 10 * Cell, Cell, Cell, 0x2074B0); for (int i = 0; i < 10; i++) { g.Middle(left + i * Cell, TY - 11, Cell, ((char)('A' + i)).ToString(), PcLook.Shade); g.Right(left - 4, TY + i * Cell + 5, (i + 1).ToString(), PcLook.Shade); }
			PcScreen.Place p = g.Go(left, TY, Side, Side); if (side >= 0 && game.Ships[side] != null) for (int k = 0; k < 5; k++) if (open || game.IsSunk(side, k)) Ship(g, 0, 0, game.Ships[side][k], k, game.IsSunk(side, k));
			if (side >= 0) for (int c = 0; c < 100; c++) if (game.Shot[side][c]) { int x = c % 10 * Cell, y = c / 10 * Cell; if (game.ShipAt(side, c) >= 0) { g.Poly(0xF08A24, 0xB03010, x + 9, y + 2, x + 13, y + 8, x + 12, y + 14, x + 5, y + 14, x + 4, y + 8); g.Fill(x + 8, y + 9, 3, 4, 0xF8E23A); } else { g.Oval(x + 5, y + 5, 8, 8, 0x8CC8F0, 0x5098D0); g.Fill(x + 8, y + 8, 2, 2, 0xFFFFFF); } }
			if (flash > 0f && flashSide == side && flashCell >= 0) { int x = flashCell % 10 * Cell + 9, y = flashCell / 10 * Cell + 9, r = (int)((.7f - flash) * 40) + 5; if (wet) for (int i = 0; i < 2; i++) { int q = r - i * 5; if (q > 0) for (int a = 0; a < 40; a++) g.Set(x + (int)(Math.Cos(a * .157) * q), y + (int)(Math.Sin(a * .157) * q * .7), 0xD0ECFF); } else for (int a = 0; a < 8; a++) g.Line(x + (int)(Math.Cos(a * .785) * r * .4), y + (int)(Math.Sin(a * .785) * r * .4), x + (int)(Math.Cos(a * .785) * r), y + (int)(Math.Sin(a * .785) * r), a % 2 == 0 ? 0xF8E23A : 0xF08A24, 2); } g.Back(p);
		}
		public override void Draw(PcScreen g)
		{
			PcSeaGame s = Game; int my = My; bool lay = Laying; int left = my >= 0 ? my : 0, right = my >= 0 ? 1 - my : 1; string a = my >= 0 || lay ? "Your sea" : s.Name[0], b = lay ? "Your fleet" : s.Name[right].Length > 0 ? s.Name[right] + (my >= 0 ? "'s sea" : "") : "Nobody yet"; g.Middle(LX, 8, Side, PcFont.Fit(a, Side, true), 0, true); g.Middle(RX, 8, Side, PcFont.Fit(b, Side, true), 0, true);
			if (!lay) for (int i = 0; i < 2; i++) { int who = i == 0 ? left : right, x = (i == 0 ? LX : RX) + 10; for (int k = 0; k < 5; k++) { int w = PcSeaGame.Long[k] * 6; bool gone = s.IsSunk(who, k); g.Fill(x, 22, w, 6, gone ? 0xA8A8A4 : paint[k]); g.Frame(x, 22, w, 6, gone ? 0x82827E : 0); if (gone) g.Line(x, 27, x + w - 1, 22, 0xE8282C); x += w + 9; } }
			Sea(g, LX, lay ? -1 : left, my >= 0 || s.Winner >= 0); int ty = TY + Side + 27; string line, small = "";
			if (lay)
			{
				PcScreen.Place p = g.Go(LX, TY, Side, Side); for (int k = 0; k < 5; k++) if (mine[k] >= 0) Ship(g, 0, 0, mine[k], k, false); if (overCell >= 0 && overSide == 0 && mine[hold] < 0) { int[] w = With(overCell); Ship(g, 0, 0, w[hold], hold, !PcSeaGame.Good(w, true), true); } g.Back(p);
				g.Text(RX, TY + 6, "Lay your ships in the sea:"); for (int k = 0; k < 5; k++) { int y = TY + 24 + k * 26; bool on = hold == k && mine[k] < 0; if (on) { g.Fill(RX, y, Side, 25, 0xFFFFFF); g.Frame(RX, y, Side, 25, PcLook.Chosen); } if (mine[k] < 0) Ship(g, RX + 4 - 0, y + 3, 0, k, false); g.Text(RX + 100, y + 9, PcSeaGame.ShipNames[k], mine[k] < 0 ? 0 : PcLook.Shade); }
				bool all = PcSeaGame.Good(mine); PcOs.Button(g, bx[0], TY + Side + 22, 66, 22, "Turn it", held == 0); PcOs.Button(g, bx[1], TY + Side + 22, 66, 22, "Any way", held == 1); PcOs.Button(g, bx[2], TY + Side + 22, 66, 22, "Ready", held == 2, all); int other = s.Name[0].Length > 0 ? 0 : 1; g.Text(RX + 4, ty + 1, PcFont.Fit(alone ? "Admiral Crab is polishing his claws." : s.Name[other].Length > 0 ? s.Name[other] + " is ready and waits for you." : "The first one here lays out first.", Side), PcLook.Shade); g.Text(LX, H - 13, "Right button or R turns a ship. Click on a laid one to pick it up again.", PcLook.Shade); return;
			}
			Sea(g, RX, right, s.Winner >= 0); if (overCell >= 0 && overSide == 1 && s.Both && s.Winner < 0 && my >= 0 && s.Turn == my && !s.Shot[right][overCell]) { int x = RX + overCell % 10 * Cell, y = TY + overCell / 10 * Cell; g.Frame(x, y, Cell, Cell, 0xFFFFFF); g.Frame(x + 1, y + 1, Cell - 2, Cell - 2, 0xE8282C); }
			if (s.Winner >= 0) { line = s.Winner == my ? "The sea is yours!" : (s.Name[s.Winner] + " has won."); PcOs.Button(g, bx[0], TY + Side + 22, 66, 22, "Again", held == 0, true); g.Text(LX + 78, ty, line, 0, true); return; }
			if (!s.Both) line = "Your fleet is out. Now somebody else has to lay theirs."; else if (my < 0) line = s.Name[s.Turn] + " aims."; else if (s.Turn == my) { line = "Your shot!"; small = "Click on the right sea. A hit gives another shot."; } else line = s.Name[1 - my] + " aims...";
			if (!alone && small.Length == 0) small = "It is kept: you can go away and look in tomorrow."; g.Text(LX, ty - 1, line, 0, true); g.Text(LX, ty + 14, small, PcLook.Shade);
		}
	}

	#endregion
}
