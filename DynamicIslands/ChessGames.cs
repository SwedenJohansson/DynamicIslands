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
	/// The games on the chessboards. A board keeps one game for each pair of chairs that played at it; the chairs decide who has
	/// which pieces (the one sat on first when the game began is white), so players who swap seats play each other's pieces.
	///   - Who sits where is read from Raft itself: a seated player hangs on the chair's own seat (AttachPlayer), on every machine.
	///     The host looks four times a second and pairs the players at a board; nothing runs in a world without a board.
	///   - The host keeps the games and checks every move; players send "move", "later", "open", "reset", "yes", "no", "new"
	///     (Data = the game's id, Hash = the move, Index = how many moves were made before it). Everyone gets every game's
	///     state ("game", "gone"; "all" to a player who joins), so the pieces on the board stand right on every machine.
	///   - A chair and a board are known by Raft's block object index, which its save keeps. A chair that is gone or stands
	///     elsewhere than when the game began ends the game, and so does a board picked up.
	///   - Saved: one "@chess=" line a game in the world's file, written with Raft's own saves.
	/// </summary>
	public static class ChessGames
	{
		/// <summary>How far from the board's middle a player at it may sit, how much higher or lower, how far turned away from it (degrees),
		/// and how far round the board two players must sit from each other: opposite (180) or at a corner (90), not side by side.</summary>
		public const float Reach = 2f, Height = 1.7f, Turned = 65f, Apart = 60f;
		const float Every = 0.25f, MovedBy = 0.15f, TurnedBy = 12f, FoundWithin = 60f;

		public enum Asks { None, White, Black, WhiteRefused, BlackRefused }

		public sealed class Table
		{
			public uint Board;
			/// <summary>The two seats: "chair's object index.seat".</summary>
			public string White = "", Black = "";
			/// <summary>Where the two chairs stood when the game began, in the board's space: x, y, z, turn each.</summary>
			public float[] Stood = new float[8];
			/// <summary>The higher, the later it was played on: the board shows the highest.</summary>
			public int Last;
			public ChessGame Play = new ChessGame();
			// ---- only while they sit there
			public ulong WhiteId, BlackId;
			public bool Open;
			public Asks Ask;
			internal bool Found;
			internal Block BoardBlock, WhiteChair, BlackChair;

			public string Id { get { return Board + "/" + White + "/" + Black; } }
			public bool Has(ulong player) { return player != 0 && (player == WhiteId || player == BlackId); }
			public bool Between(string a, string b) { return White == a && Black == b || White == b && Black == a; }
			/// <summary>Where white sits, from the board's middle.</summary>
			public Vector3 WhiteAt { get { return new Vector3(Stood[0], Stood[1], Stood[2]); } }

			public string Line(bool now)
			{
				return string.Join(";", new[] { Board.ToString(CultureInfo.InvariantCulture), White, Black, string.Join(",", Stood.Select(f => f.ToString("0.###", CultureInfo.InvariantCulture)).ToArray()), Last.ToString(CultureInfo.InvariantCulture), Play.Text() })
					+ (now ? ";" + WhiteId + ";" + BlackId + ";" + (Open ? "1" : "0") + ";" + (int)Ask : "");
			}

			public static Table Parse(string line)
			{
				string[] w = (line ?? "").Trim().Split(';');
				var t = new Table();
				if (w.Length < 6 || !uint.TryParse(w[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out t.Board) || !IsSeat(w[1]) || !IsSeat(w[2]) || w[1] == w[2]) return null;
				t.White = w[1]; t.Black = w[2];
				string[] at = w[3].Split(',');
				if (at.Length != 8) return null;
				for (int i = 0; i < 8; i++) if (!float.TryParse(at[i], NumberStyles.Float, CultureInfo.InvariantCulture, out t.Stood[i])) return null;
				int.TryParse(w[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out t.Last);
				bool whole;
				t.Play = ChessGame.Parse(w[5], out whole);
				if (!whole) Debug.LogWarning("[CUSTOM ISLANDS] [chess] A saved game has a move the rules don't allow: it goes on from " + t.Play.Moves.Count + " moves");
				if (w.Length >= 10)
				{
					int ask;
					ulong.TryParse(w[6], out t.WhiteId); ulong.TryParse(w[7], out t.BlackId); t.Open = w[8] == "1";
					if (int.TryParse(w[9], out ask) && ask >= 0 && ask <= 4) t.Ask = (Asks)ask;
				}
				return t;
			}
			static bool IsSeat(string s) { uint c; int n; string[] w = s.Split('.'); return w.Length == 2 && uint.TryParse(w[0], out c) && int.TryParse(w[1], out n); }
		}

		/// <summary>A player on a chair now.</summary>
		public struct Sitter
		{
			public ulong Player; public string Seat; public Block Chair; public Vector3 At, Looks;
		}

		static readonly List<Table> games = new List<Table>();
		public static IList<Table> All { get { return games.AsReadOnly(); } }
		/// <summary>Goes up with every change: a board or the window that shows an older number is drawn again.</summary>
		public static int Version { get; private set; }

		/// <summary>Host: when each player sat down where they sit (a running number).</summary>
		static readonly Dictionary<ulong, KeyValuePair<string, int>> arrived = new Dictionary<ulong, KeyValuePair<string, int>>();
		static int arrivals;
		static float next, nextGone, builtSince = -1f;
		/// <summary>The player closed this game's window: it stays closed until the host says so too (or didn't, for two seconds).</summary>
		static string leaving; static float leavingUntil;

		/// <summary>Tests: players that sit on a seat without being there (player -> chair, seat number).</summary>
		internal static readonly Dictionary<ulong, KeyValuePair<Chair, int>> Simulated = new Dictionary<ulong, KeyValuePair<Chair, int>>();
		/// <summary>Tests: the look round at once, not at the next quarter of a second.</summary>
		internal static void LookNow() { next = nextGone = 0f; Tick(); }

		static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [chess] " + msg); }

		internal static void Reset()
		{
			games.Clear(); arrived.Clear(); Simulated.Clear(); Version++; next = nextGone = 0f; builtSince = -1f; leaving = null;
			ChessWindow.Close(); ChessHint.Say(null, false);
		}

		#region Saved with the world

		internal static bool ReadLine(string key, string value)
		{
			if (key != "chess") return false;
			Table t = Table.Parse(value);
			if (t == null) Debug.LogWarning("[CUSTOM ISLANDS] [chess] A saved game can't be read: " + value);
			else { t.WhiteId = t.BlackId = 0; t.Open = false; t.Ask = Asks.None; games.Add(t); Version++; }
			return true;
		}
		internal static IEnumerable<string> WriteLines() { return games.Select(t => "@chess=" + t.Line(false)).ToList(); }
		internal static bool HasState { get { return games.Count > 0; } }

		#endregion

		#region Seats and boards

		/// <summary>Everyone who sits on one of Raft's chairs.</summary>
		public static List<Sitter> Sitting()
		{
			var list = new List<Sitter>();
			foreach (Network_Player p in Players.All)
			{
				if (p == null || p.transform.parent == null || Simulated.ContainsKey(p.steamID.Id)) continue;
				Chair chair = p.transform.parent.GetComponentInParent<Chair>();
				if (chair == null) continue;
				AttachPlayer[] seats = SeatsOf(chair);
				int n = Array.FindIndex(seats, a => a != null && a.carriedPlayer == p);
				if (n >= 0) Add(list, p.steamID.Id, chair, seats, n);
			}
			foreach (KeyValuePair<ulong, KeyValuePair<Chair, int>> s in Simulated)
				if (s.Value.Key != null) Add(list, s.Key, s.Value.Key, SeatsOf(s.Value.Key), s.Value.Value);
			return list;
		}

		public static AttachPlayer[] SeatsOf(Chair chair) { return chair.GetComponentsInChildren<PlayerSeat>(true).SelectMany(s => s.Seats ?? new AttachPlayer[0]).ToArray(); }

		static void Add(List<Sitter> list, ulong player, Chair chair, AttachPlayer[] seats, int n)
		{
			Block block = chair.GetComponentInParent<Block>();
			if (block == null || block.ObjectIndex == 0 || n < 0 || n >= seats.Length) return;
			Transform on = seats[n].thirdPersonParent != null ? seats[n].thirdPersonParent : seats[n].firstPersonParent != null ? seats[n].firstPersonParent : seats[n].transform;
			list.Add(new Sitter { Player = player, Seat = block.ObjectIndex.ToString(CultureInfo.InvariantCulture) + "." + n, Chair = block, At = on.position, Looks = Stool(block) ? Vector3.zero : on.forward });
		}

		/// <summary>A stool has no front: whoever sits on one near a board is at it, however the stool was turned when it was put down.</summary>
		static bool Stool(Block b) { return b.buildableItem != null && b.buildableItem.UniqueName.IndexOf("Stool", StringComparison.OrdinalIgnoreCase) >= 0; }

		static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

		/// <summary>The board a player on a chair is at: the nearest one within reach that they face, or null.</summary>
		public static ChessBoardBlock BoardOf(Sitter s)
		{
			ChessBoardBlock best = null; float near = Reach;
			foreach (ChessBoardBlock b in ChessBoardBlock.All)
			{
				if (!b.Ready) continue;
				Vector3 to = b.transform.position - s.At;
				if (Mathf.Abs(to.y) > Height) continue;
				to = Flat(to);
				if (to.magnitude >= near || s.Looks != Vector3.zero && Vector3.Angle(Flat(s.Looks), to) > Turned) continue;
				near = to.magnitude; best = b;
			}
			// (a board of three in a row that is nearer is the one they play on)
			return best != null && ThreeGames.Nearer(s, near) ? null : best;
		}

		/// <summary>How far round the board two players sit from each other (180 = opposite).</summary>
		public static float Between(ChessBoardBlock b, Sitter a, Sitter c) { return Vector3.Angle(Flat(a.At - b.transform.position), Flat(c.At - b.transform.position)); }

		static void Place(Table t, int at, Transform board, Transform chair)
		{
			Vector3 p = board.InverseTransformPoint(chair.position);
			t.Stood[at] = p.x; t.Stood[at + 1] = p.y; t.Stood[at + 2] = p.z; t.Stood[at + 3] = TurnOf(board, chair);
		}
		static float TurnOf(Transform board, Transform chair) { return Mathf.Repeat((Quaternion.Inverse(board.rotation) * chair.rotation).eulerAngles.y, 360f); }

		static bool Stands(Table t, int at, Transform board, Block chair)
		{
			return chair != null && Vector3.Distance(board.InverseTransformPoint(chair.transform.position), new Vector3(t.Stood[at], t.Stood[at + 1], t.Stood[at + 2])) <= MovedBy
				&& Mathf.Abs(Mathf.DeltaAngle(TurnOf(board, chair.transform), t.Stood[at + 3])) <= TurnedBy;
		}

		static Block Known(ref Block had, uint index)
		{
			if (had == null || had.ObjectIndex != index || !had.hasBeenPlaced) had = BlockCreator.GetPlacedBlocks().Find(b => b != null && b.ObjectIndex == index);
			return had;
		}
		static uint ChairIndex(string seat) { return uint.Parse(seat.Substring(0, seat.IndexOf('.')), CultureInfo.InvariantCulture); }

		/// <summary>Host: the board and both chairs are still where the game began.</summary>
		static bool Whole(Table t)
		{
			Block b = Known(ref t.BoardBlock, t.Board);
			if (b == null || b.GetComponent<ChessBoardBlock>() == null) return false;
			Block w = Known(ref t.WhiteChair, ChairIndex(t.White)), k = Known(ref t.BlackChair, ChairIndex(t.Black));
			return Stands(t, 0, b.transform, w) && Stands(t, 4, b.transform, k);
		}

		#endregion

		/// <summary>Every frame in a world; looks round four times a second, and only where there is a board or a game.</summary>
		public static void Tick()
		{
			if (Time.unscaledTime < next) return;
			next = Time.unscaledTime + Every;
			if (!LoadSceneManager.IsGameSceneLoaded || GameManager.IsLeavingGame || GameManager.IsQuittingGame || games.Count == 0 && !ChessBoardBlock.All.Any(b => b.Ready))
			{
				if (ChessWindow.IsOpen) ChessWindow.Close();
				ChessHint.Say(null, false);
				return;
			}
			List<Sitter> sitting = Sitting();
			if (Raft_Network.IsHost) { Gone(); Pair(sitting); }
			foreach (ChessBoardBlock b in ChessBoardBlock.All) if (b.Ready && b.Shown != Version) ShowOn(b);
			Mine(sitting);
		}

		#region The host's side

		/// <summary>The games whose chair or board is gone or moved. A game just loaded waits until Raft has built the raft.</summary>
		static void Gone()
		{
			if (Time.unscaledTime < nextGone || BlockCreator.GetPlacedBlocks().Count == 0) return;
			nextGone = Time.unscaledTime + 1f;
			if (builtSince < 0f) builtSince = Time.time;
			for (int i = games.Count - 1; i >= 0; i--)
			{
				Table t = games[i];
				if (Whole(t)) { t.Found = true; continue; }
				if (!t.Found && Time.time - builtSince < FoundWithin) continue;
				games.RemoveAt(i); Version++;
				Log("A game of " + t.Play.Moves.Count + " moves is gone: its board or a chair was moved or taken away");
				IslandNetwork.SendChess(new IslandNetMessage { Name = "gone", Data = t.Id }, null);
			}
		}

		static void Pair(List<Sitter> sitting)
		{
			foreach (ulong p in arrived.Keys.Where(k => !sitting.Any(s => s.Player == k)).ToList()) arrived.Remove(p);
			foreach (Sitter s in sitting)
			{
				KeyValuePair<string, int> had;
				if (!arrived.TryGetValue(s.Player, out had) || had.Key != s.Seat) arrived[s.Player] = new KeyValuePair<string, int>(s.Seat, ++arrivals);
			}
			// (somebody stood up, died, left the game or sits elsewhere: the game waits)
			foreach (Table t in games)
				if ((t.WhiteId != 0 || t.BlackId != 0) && !(sitting.Any(s => s.Player == t.WhiteId && s.Seat == t.White) && sitting.Any(s => s.Player == t.BlackId && s.Seat == t.Black)))
				{
					t.WhiteId = t.BlackId = 0; t.Open = false; t.Ask = Asks.None;
					Send(t);
				}
			if (sitting.Count < 2) return;
			var free = sitting.Where(s => !games.Any(t => t.Has(s.Player))).Select(s => new { s, board = BoardOf(s) }).Where(x => x.board != null).OrderBy(x => arrived[x.s.Player].Value).ToList();
			while (free.Count > 1)
			{
				var a = free[0]; free.RemoveAt(0);
				// (a game those two have begun goes first, then whoever sits most opposite)
				var with = free.Where(x => x.board == a.board && x.s.Seat != a.s.Seat && Between(a.board, a.s, x.s) >= Apart)
					.OrderByDescending(x => games.Any(t => t.Board == a.board.ObjectIndex && t.Between(a.s.Seat, x.s.Seat) && t.Play.End == ChessEnd.None)).ThenByDescending(x => Between(a.board, a.s, x.s)).FirstOrDefault();
				if (with == null) continue;
				free.Remove(with);
				Begin(a.board, a.s, with.s);
			}
		}

		static void Begin(ChessBoardBlock board, Sitter first, Sitter second)
		{
			Table t = games.FirstOrDefault(x => x.Board == board.ObjectIndex && x.Between(first.Seat, second.Seat));
			if (t == null)
			{
				t = new Table { Board = board.ObjectIndex, White = first.Seat, Black = second.Seat, Found = true, BoardBlock = board.Block, WhiteChair = first.Chair, BlackChair = second.Chair };
				Place(t, 0, board.transform, first.Chair.transform); Place(t, 4, board.transform, second.Chair.transform);
				games.Add(t);
			}
			bool swapped = t.White != first.Seat;
			t.WhiteId = swapped ? second.Player : first.Player; t.BlackId = swapped ? first.Player : second.Player;
			t.Open = true; t.Ask = Asks.None; Touch(t);
			Log("Two players at a board: " + (t.Play.Moves.Count == 0 ? "a new game" : "their game goes on after " + t.Play.Moves.Count + " moves"));
			Send(t);
		}

		static void Touch(Table t) { int top = games.Max(x => x.Last); if (t.Last < top || t.Last == 0) t.Last = top + 1; }

		static void Send(Table t)
		{
			Version++;
			IslandNetwork.SendChess(new IslandNetMessage { Name = "game", Data = t.Line(true) }, null);
		}

		/// <summary>Host: every game, for a player who joins.</summary>
		internal static IslandNetMessage Message() { return new IslandNetMessage { Kind = IslandNetMessage.Chess, Name = "all", Data = string.Join("\n", games.Select(t => t.Line(true)).ToArray()) }; }

		/// <summary>Host: what a player at a board does. Only the two who sit at the game can do anything to it.</summary>
		internal static void FromPlayer(string what, string id, string move, int made, ulong player)
		{
			Table t = games.FirstOrDefault(x => x.Id == id);
			if (t == null || !t.Has(player)) return;
			bool white = t.WhiteId == player;
			switch (what)
			{
				case "move":
					ChessMove m;
					// (a move that isn't allowed, or came twice: everyone gets the game as it is, and that player's window follows)
					if (white == t.Play.WhiteToMove && made == t.Play.Moves.Count && ChessMove.TryParse(move, out m) && t.Play.Try(m))
					{
						t.Ask = Asks.None; Touch(t);
						if (t.Play.End != ChessEnd.None) Log("A game ended after " + t.Play.Moves.Count + " moves: " + t.Play.End);
					}
					break;
				case "later": t.Open = false; t.Ask = Asks.None; break;
				case "open": t.Open = true; break;
				case "reset": if (t.Play.Moves.Count > 0 && t.Play.End == ChessEnd.None) t.Ask = white ? Asks.White : Asks.Black; break;
				case "yes": if (t.Ask == (white ? Asks.Black : Asks.White)) Fresh(t); break;
				case "no": if (t.Ask == (white ? Asks.Black : Asks.White)) t.Ask = white ? Asks.BlackRefused : Asks.WhiteRefused; break;
				case "new": if (t.Play.End != ChessEnd.None) Fresh(t); break;
				default: return;
			}
			Send(t);
		}

		static void Fresh(Table t) { t.Play = new ChessGame(); t.Ask = Asks.None; t.Open = true; Touch(t); }

		#endregion

		#region Every player's side

		internal static void OnMessage(IslandNetMessage msg, Network_UserId from)
		{
			if (Raft_Network.IsHost) { FromPlayer(msg.Name, msg.Data, msg.Hash, msg.Index, from.Id); return; }
			switch (msg.Name)
			{
				case "all":
					games.Clear();
					foreach (string l in (msg.Data ?? "").Split('\n')) if (l.Trim().Length > 0) Take(Table.Parse(l));
					Version++;
					break;
				case "game": Take(Table.Parse(msg.Data)); break;
				case "gone": games.RemoveAll(t => t.Id == msg.Data); Version++; break;
			}
			next = 0f; // (shown in this frame or the next)
		}

		static void Take(Table t)
		{
			if (t == null) return;
			int i = games.FindIndex(x => x.Id == t.Id);
			if (i < 0) games.Add(t); else games[i] = t;
			if (!t.Open && leaving == t.Id) leaving = null;
			Version++;
		}

		static ulong Me { get { Network_Player p = RAPI.GetLocalPlayer(); return p != null ? p.steamID.Id : 0; } }
		/// <summary>The game this player sits at (its partner sits there too), or null.</summary>
		public static Table MyGame { get { ulong me = Me; return games.FirstOrDefault(t => t.Has(me)); } }

		/// <summary>What this player does in their game: straight to the game on the host, else asked of the host.</summary>
		internal static void Do(string what, ChessMove? move = null)
		{
			Table t = MyGame;
			if (t == null) return;
			int made = t.Play.Moves.Count; string m = move.HasValue ? move.Value.ToString() : null;
			if (what == "later") { leaving = t.Id; leavingUntil = Time.unscaledTime + 2f; ChessWindow.Close(); }
			if (what == "open") leaving = null;
			next = 0f;
			if (Raft_Network.IsHost) { FromPlayer(what, t.Id, m, made, Me); leaving = null; return; }
			// (the piece moves at once; the host's answer follows, and puts it back if it was refused)
			if (what == "move" && t.Has(Me) && (t.WhiteId == Me) == t.Play.WhiteToMove && t.Play.Try(move.Value)) Version++;
			IslandNetwork.SendChess(new IslandNetMessage { Name = what, Data = t.Id, Hash = m, Index = made }, null);
		}

		/// <summary>This player's window and the line of help on the screen.</summary>
		static void Mine(List<Sitter> sitting)
		{
			Table t = MyGame;
			if (leaving != null && Time.unscaledTime > leavingUntil) leaving = null;
			if (t != null && t.Open && leaving != t.Id) { ChessHint.Say(null, false); ChessWindow.Show(t, t.WhiteId == Me); return; }
			if (ChessWindow.IsOpen) ChessWindow.Close();
			if (t != null) { ChessHint.Say("Chess: click to go on with the game", true); return; }
			ulong me = Me; ChessBoardBlock board = null;
			if (me != 0) foreach (Sitter s in sitting) if (s.Player == me) { board = BoardOf(s); break; }
			ChessHint.Say(board == null ? null : "Chess: waiting for somebody to sit down on another side of the board", false);
		}

		/// <summary>The board shows the game played last on it, white's side towards white's chair.</summary>
		static void ShowOn(ChessBoardBlock b)
		{
			Table t = null;
			foreach (Table x in games) if (x.Board == b.ObjectIndex && (t == null || x.Last > t.Last)) t = x;
			string id = t != null ? t.Id : ""; int moves = t != null ? t.Play.Moves.Count : 0;
			if (b.Shown < 0 || b.Game != id || b.Moves != moves || !ReferenceEquals(b.Showing, t != null ? t.Play : null))
			{
				b.Show(t != null ? t.Play.Now : new ChessRules(), t != null ? ChessBoardBlock.QuarterFor(t.WhiteAt) : 0f);
				if (b.Shown >= 0 && b.Game == id && moves == b.Moves + 1) b.Knock();
			}
			b.Shown = Version; b.Game = id; b.Moves = moves; b.Showing = t != null ? t.Play : null;
		}

		#endregion

		[ConsoleCommand(name: "Chess", docs: "The chessboards on the raft and the games kept on them")]
		public static void ChessCommand(string[] args)
		{
			Log(ChessBoardBlock.All.Count(b => b.Ready) + " boards, " + games.Count + " games");
			foreach (Table t in games) Log("  board " + t.Board + ", chairs " + t.White + " (white) and " + t.Black + ": " + t.Play.Moves.Count + " moves" + (t.Play.End != ChessEnd.None ? ", " + t.Play.End : "") + (t.Open ? ", being played" : ""));
		}
	}

	/// <summary>E stands a player up from a chair: not while the chess window is open (Esc closes the window first).</summary>
	[HarmonyPatch(typeof(PlayerSeat), "Update")]
	static class ChessKeepsSeatPatch
	{
		static bool Prefix() { return !ChessWindow.IsOpen && Time.frameCount > ChessWindow.ClosedFrame + 1; }
	}
}
