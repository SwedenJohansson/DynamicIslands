using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The games of three in a row (the board: ThreeBlock; the rules: ThreeRules; the window: ThreeWindow). Done the way of the chessboards (ChessGames):
	///   - Two players who sit at the same board play each other: their game opens by itself. One who sits there alone may click to play the gull.
	///   - The host keeps the games and checks every move; players send "move", "later", "open", "reset", "yes", "no", "new" (IslandNetMessage.Shop with
	///     Name "3" + that, Data = the game, Index = the square, Count = how many pieces lay there before). Everyone gets every game ("3game"; "3all" for one who joins).
	///   - A game belongs to its two players, not to their chairs or their board: it goes on wherever they sit down next, and so does the score.
	///     A board shows the game played last on it.
	///   - Saved: one "@three=" line a game in the world's file.
	/// </summary>
	public static class ThreeGames
	{
		public const string Gull = "The gull";
		const float Every = 0.25f, Thinks = 0.9f;

		public enum Asks { None, A, B, ARefused, BRefused }

		public sealed class Match
		{
			/// <summary>The two players by Steam id: A has the starfish, B the shells; B = 0 is the gull.</summary>
			public ulong A, B;
			public uint Board; public string Cells = ThreeRules.Empty; public int WinsA, WinsB, Draws, Last; public bool BBegins;
			// ---- only while they sit there
			public bool Here, Open; public Asks Ask; internal float At;

			public string Id { get { return A + "/" + B; } }
			public bool Alone { get { return B == 0; } }
			public bool Has(ulong player) { return player != 0 && (player == A || player == B); }
			public bool Between(ulong a, ulong b) { return A == a && B == b || A == b && B == a; }
			public bool Over { get { return ThreeRules.Over(Cells); } }
			public bool BMoves { get { return (ThreeRules.Made(Cells) % 2 == 1) != BBegins; } }

			public string Line(bool now)
			{
				var i = CultureInfo.InvariantCulture; string s = string.Join(";", new[] { A.ToString(i), B.ToString(i), Board.ToString(i), Cells, WinsA.ToString(i), WinsB.ToString(i), Draws.ToString(i), BBegins ? "1" : "0", Last.ToString(i) });
				return now ? s + ";" + (Here ? "1" : "0") + ";" + (Open ? "1" : "0") + ";" + (int)Ask : s;
			}

			public static Match Parse(string line)
			{
				string[] w = (line ?? "").Trim().Split(';'); var m = new Match(); int ask;
				if (w.Length < 9 || !ulong.TryParse(w[0], out m.A) || !ulong.TryParse(w[1], out m.B) || m.A == 0 || m.A == m.B || !uint.TryParse(w[2], out m.Board) || !ThreeRules.Good(w[3])) return null;
				m.Cells = w[3]; int.TryParse(w[4], out m.WinsA); int.TryParse(w[5], out m.WinsB); int.TryParse(w[6], out m.Draws); m.BBegins = w[7] == "1"; int.TryParse(w[8], out m.Last);
				// (whoever begins has as many pieces as the other, or one more)
				int more = m.Cells.Count(c => c == 'A') - m.Cells.Count(c => c == 'B'); if (more == (m.BBegins ? 1 : -1)) m.Cells = ThreeRules.Empty;
				if (w.Length >= 12) { m.Here = w[9] == "1"; m.Open = w[10] == "1"; if (int.TryParse(w[11], out ask) && ask >= 0 && ask <= 4) m.Ask = (Asks)ask; }
				return m;
			}
		}

		static readonly List<Match> games = new List<Match>();
		public static IList<Match> All { get { return games.AsReadOnly(); } }
		/// <summary>Goes up with every change: a board or the window that shows an older number is drawn again.</summary>
		public static int Version { get; private set; }
		static float next;
		/// <summary>The player closed this game's window: it stays closed until the host says so too (or didn't, for two seconds).</summary>
		static string leaving; static float leavingUntil;
		/// <summary>Tests: what the gull rolls instead of chance, and players that sit on a seat without being there are ChessGames.Simulated.</summary>
		internal static Func<float> Roll;

		static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [three in a row] " + msg); }
		internal static void LookNow() { next = 0f; Tick(); }

		internal static void Reset() { games.Clear(); Version++; next = 0f; leaving = null; Roll = null; ThreeWindow.Close(); ThreeHint.Say(null, false); }

		internal static bool ReadLine(string key, string value)
		{
			if (key != "three") return false; Match m = Match.Parse(value);
			if (m == null) Debug.LogWarning("[CUSTOM ISLANDS] [three in a row] A saved game can't be read: " + value); else { m.Here = m.Open = false; m.Ask = Asks.None; games.Add(m); Version++; }
			return true;
		}
		internal static IEnumerable<string> WriteLines() { return games.Select(m => "@three=" + m.Line(false)).ToList(); }
		internal static bool HasState { get { return games.Count > 0; } }

		#region Who sits at a board

		static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
		/// <summary>The nearest board within reach that a seated player faces, and how far it is.</summary>
		static ThreeBlock Nearest(ChessGames.Sitter s, out float far)
		{
			ThreeBlock best = null; far = ChessGames.Reach;
			foreach (ThreeBlock b in ThreeBlock.All)
			{
				if (!b.Ready) continue; Vector3 to = b.transform.position - s.At; if (Mathf.Abs(to.y) > ChessGames.Height) continue; to = Flat(to);
				if (to.magnitude >= far || s.Looks != Vector3.zero && Vector3.Angle(Flat(s.Looks), to) > ChessGames.Turned) continue; far = to.magnitude; best = b;
			}
			return best;
		}
		/// <summary>Whether a player on a chair has one of these boards nearer than this (they play on the nearest: ChessGames.BoardOf asks too).</summary>
		internal static bool Nearer(ChessGames.Sitter s, float than) { if (ThreeBlock.All.Count == 0) return false; float far; return Nearest(s, out far) != null && far < than; }
		/// <summary>The board a player on a chair is at, or null.</summary>
		public static ThreeBlock BoardOf(ChessGames.Sitter s) { float far; ThreeBlock b = Nearest(s, out far); return b != null && ChessGames.BoardOf(s) == null ? b : null; }

		#endregion

		/// <summary>Every frame in a world; looks round four times a second, and only where there is a board.</summary>
		public static void Tick()
		{
			if (Time.unscaledTime < next) return; next = Time.unscaledTime + Every;
			if (!LoadSceneManager.IsGameSceneLoaded || GameManager.IsLeavingGame || GameManager.IsQuittingGame || !ThreeBlock.All.Any(b => b.Ready)) { ThreeWindow.Close(); ThreeHint.Say(null, false); return; }
			var at = ChessGames.Sitting().Select(s => new KeyValuePair<ChessGames.Sitter, ThreeBlock>(s, BoardOf(s))).Where(x => x.Value != null).ToList();
			if (Raft_Network.IsHost) { Seat(at); foreach (Match m in games) if (m.Alone && m.Here && m.Open && !m.Over && m.BMoves && Time.time - m.At > Thinks) GullPlays(m); }
			foreach (ThreeBlock b in ThreeBlock.All) if (b.Ready && b.Shown != Version) { Match m = games.Where(x => x.Board == b.ObjectIndex).OrderByDescending(x => x.Last).FirstOrDefault(); b.Show(m != null ? m.Cells : ThreeRules.Empty, b.Shown >= 0); b.Shown = Version; }
			Mine(at);
		}

		#region The host's side

		static void Seat(List<KeyValuePair<ChessGames.Sitter, ThreeBlock>> at)
		{
			// (who plays whom: two by two at each board, a game they have begun first; the one left over may play the gull)
			var pairs = new List<KeyValuePair<Match, bool>>(); var paired = new HashSet<ulong>();
			foreach (var board in at.GroupBy(x => x.Value))
			{
				List<ulong> here = board.Select(x => x.Key.Player).ToList();
				while (here.Count > 1)
				{
					Match m = games.Where(x => !x.Alone && here.Contains(x.A) && here.Contains(x.B)).OrderByDescending(x => x.Here).ThenByDescending(x => x.Last).FirstOrDefault(); bool fresh = m == null || !m.Here;
					if (m == null) { m = new Match { A = here[0], B = here[1] }; games.Add(m); Log("Two players sit down at a board for the first time"); }
					here.Remove(m.A); here.Remove(m.B); paired.Add(m.A); paired.Add(m.B); uint i = board.Key.ObjectIndex;
					if (fresh || m.Board != i) { m.Here = m.Open = true; m.Ask = Asks.None; m.Board = i; Touch(m); Send(m); }
				}
			}
			foreach (Match m in games)
			{
				if (!m.Here) continue; ulong a = m.A, b = m.B;
				bool sits = m.Alone ? !paired.Contains(a) && at.Any(x => x.Key.Player == a && x.Value.ObjectIndex == m.Board) : paired.Contains(a) && paired.Contains(b) && at.Any(x => x.Key.Player == a && x.Value.ObjectIndex == m.Board) && at.Any(x => x.Key.Player == b && x.Value.ObjectIndex == m.Board);
				if (sits) continue; m.Here = m.Open = false; m.Ask = Asks.None; Send(m);
			}
		}

		static void Touch(Match m) { int top = games.Max(x => x.Last); if (m.Last < top || m.Last == 0) m.Last = top + 1; m.At = Time.time; }
		static void Send(Match m) { Version++; IslandNetwork.SendShop(new IslandNetMessage { Name = "3game", Data = m.Line(true) }, null); }
		/// <summary>Host: every game, for a player who joins.</summary>
		internal static string State() { return string.Join("\n", games.Select(m => m.Line(true)).ToArray()); }

		static void GullPlays(Match m) { int s = ThreeRules.GullMove(m.Cells, 'B', Roll ?? (() => UnityEngine.Random.value)); if (s >= 0) { Put(m, s); Send(m); } }

		static void Put(Match m, int square)
		{
			m.Cells = ThreeRules.With(m.Cells, square, m.BMoves ? 'B' : 'A'); m.Ask = Asks.None; Touch(m); if (!m.Over) return;
			int[] won = ThreeRules.Won(m.Cells); if (won == null) m.Draws++; else if (m.Cells[won[0]] == 'A') m.WinsA++; else m.WinsB++; Log("A game is over: " + m.Cells + ", " + m.WinsA + " to " + m.WinsB + ", " + m.Draws + " draws");
		}

		/// <summary>Host: what a player at a board does. Only those who sit at the game can do anything to it.</summary>
		internal static void FromPlayer(string what, string id, int square, int made, ulong player)
		{
			if (what == "alone")
			{
				// (a player who sits at a board with nobody to play)
				if (games.Any(x => x.Here && !x.Alone && x.Has(player))) return; ThreeBlock b = ChessGames.Sitting().Where(s => s.Player == player).Select(BoardOf).FirstOrDefault(); if (b == null) return;
				Match g = games.FirstOrDefault(x => x.Alone && x.A == player); if (g == null) { g = new Match { A = player }; games.Add(g); }
				g.Here = g.Open = true; g.Board = b.ObjectIndex; Touch(g); Send(g); return;
			}
			Match m = games.FirstOrDefault(x => x.Id == id); if (m == null || !m.Here || !m.Has(player)) return; bool b2 = m.B == player;
			switch (what)
			{
				// (a move that isn't allowed, or came twice: everyone gets the game as it is, and that player's window follows)
				case "move": if (!m.Over && b2 == m.BMoves && made == ThreeRules.Made(m.Cells) && square >= 0 && square < 9 && m.Cells[square] == '.') Put(m, square); break;
				case "later": m.Open = false; m.Ask = Asks.None; break;
				case "open": m.Open = true; m.At = Time.time; break;
				case "reset": if (ThreeRules.Made(m.Cells) == 0 || m.Over) return; if (m.Alone) Fresh(m, m.BBegins); else m.Ask = b2 ? Asks.B : Asks.A; break;
				case "yes": if (m.Ask != (b2 ? Asks.A : Asks.B)) return; Fresh(m, m.BBegins); break;
				case "no": if (m.Ask != (b2 ? Asks.A : Asks.B)) return; m.Ask = b2 ? Asks.ARefused : Asks.BRefused; break;
				case "new": if (!m.Over) return; Fresh(m, !m.BBegins); break;
				default: return;
			}
			Send(m);
		}
		/// <summary>A new round: after a finished one the other player begins.</summary>
		static void Fresh(Match m, bool bBegins) { m.Cells = ThreeRules.Empty; m.BBegins = bBegins; m.Ask = Asks.None; m.Open = true; Touch(m); }

		#endregion

		#region Every player's side

		internal static void OnMessage(string what, IslandNetMessage msg, Network_UserId from)
		{
			if (Raft_Network.IsHost) { FromPlayer(what, msg.Data, msg.Index, msg.Count, from.Id); return; }
			if (what == "game") Take(Match.Parse(msg.Data)); next = 0f;
		}
		internal static void FromHost(string all) { games.Clear(); foreach (string l in (all ?? "").Split('\n')) if (l.Trim().Length > 0) Take(Match.Parse(l)); Version++; next = 0f; }
		static void Take(Match m) { if (m == null) return; int i = games.FindIndex(x => x.Id == m.Id); if (i < 0) games.Add(m); else games[i] = m; if (!m.Open && leaving == m.Id) leaving = null; Version++; }

		internal static ulong Me { get { Network_Player p = RAPI.GetLocalPlayer(); return p != null ? p.steamID.Id : 0; } }
		/// <summary>The game this player sits at, or null.</summary>
		public static Match MyGame { get { ulong me = Me; return games.FirstOrDefault(m => m.Here && m.Has(me)); } }

		/// <summary>What this player does: straight to the game on the host, else asked of the host.</summary>
		internal static void Do(string what, int square = -1)
		{
			Match m = MyGame; if (m == null && what != "alone") return; string id = m != null ? m.Id : ""; int made = m != null ? ThreeRules.Made(m.Cells) : 0;
			if (what == "later") { leaving = id; leavingUntil = Time.unscaledTime + 2f; ThreeWindow.Close(); } else if (what == "open" || what == "alone") leaving = null; next = 0f;
			if (Raft_Network.IsHost) { FromPlayer(what, id, square, made, Me); leaving = null; return; }
			// (the piece lies there at once; the host's answer follows, and takes it back if it was refused)
			if (what == "move" && !m.Over && (m.B == Me) == m.BMoves && square >= 0 && square < 9 && m.Cells[square] == '.') { m.Cells = ThreeRules.With(m.Cells, square, m.BMoves ? 'B' : 'A'); Version++; }
			IslandNetwork.SendShop(new IslandNetMessage { Name = "3" + what, Data = id, Index = square, Count = made }, null);
		}

		static void Mine(List<KeyValuePair<ChessGames.Sitter, ThreeBlock>> at)
		{
			Match m = MyGame; ulong me = Me; if (leaving != null && Time.unscaledTime > leavingUntil) leaving = null; KeyValuePair<ChessGames.Sitter, ThreeBlock> my = at.FirstOrDefault(x => x.Key.Player == me);
			if (m != null && m.Open && leaving != m.Id) { ThreeHint.Say(null, false); ThreeWindow.Show(m, m.B == me, my.Value != null ? ChessBoardBlock.QuarterFor(my.Value.transform.InverseTransformPoint(my.Key.At)) : 0f); return; }
			ThreeWindow.Close();
			if (m != null) ThreeHint.Say("Three in a row: click to go on with the game", true); else if (my.Value != null && me != 0) ThreeHint.Say("Three in a row: click to play against the gull, or wait for somebody to sit down", true); else ThreeHint.Say(null, false);
		}

		#endregion

		/// <summary>Tests: the boards and the games kept.</summary>
		public static void Command(string[] args)
		{
			Log(ThreeBlock.All.Count(b => b.Ready) + " boards, " + games.Count + " games"); foreach (Match m in games) Log("  " + m.Line(true));
		}
	}

	/// <summary>E stands a player up from a chair: not while the window is open (Esc closes the window first).</summary>
	[HarmonyPatch(typeof(PlayerSeat), "Update")]
	static class ThreeKeepsSeatPatch { static bool Prefix() { return !ThreeWindow.IsOpen && Time.frameCount > ThreeWindow.ClosedFrame + 1; } }
}
