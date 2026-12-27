using System;
using System.Collections.Generic;
using System.Text;

namespace DynamicIslands.Editor
{
	/// <summary>A chess move: from and to (a1 = 0, b1 = 1 ... h8 = 63), and what a pawn becomes (0, or ChessRules.Knight...Queen).</summary>
	public struct ChessMove : IEquatable<ChessMove>
	{
		public int From, To, Becomes;
		public ChessMove(int from, int to, int becomes = 0) { From = from; To = to; Becomes = becomes; }
		public bool Equals(ChessMove o) { return From == o.From && To == o.To && Becomes == o.Becomes; }
		public override bool Equals(object o) { return o is ChessMove && Equals((ChessMove)o); }
		public override int GetHashCode() { return From | To << 6 | Becomes << 12; }
		/// <summary>As computers write it: "e2e4", "a7a8q".</summary>
		public override string ToString() { return ChessRules.SquareName(From) + ChessRules.SquareName(To) + (Becomes == 0 ? "" : ChessRules.Letters[Becomes].ToString()); }

		public static bool TryParse(string s, out ChessMove m)
		{
			m = new ChessMove();
			if (s == null || s.Length < 4 || s.Length > 5) return false;
			int from = ChessRules.SquareOf(s.Substring(0, 2)), to = ChessRules.SquareOf(s.Substring(2, 2)), becomes = 0;
			if (s.Length == 5) { becomes = ChessRules.Letters.IndexOf(s[4]); if (becomes < ChessRules.Knight || becomes > ChessRules.Queen) return false; }
			if (from < 0 || to < 0) return false;
			m = new ChessMove(from, to, becomes);
			return true;
		}
	}

	public enum ChessEnd { None, Mate, Stalemate, Threefold, FiftyMoves, Material }

	/// <summary>
	/// The rules of chess, without a call into Unity: the same file is compiled into a small program outside Raft that counts the
	/// moves of known positions (perft). One position: the board, whose turn, castling rights, the en passant square.
	/// A piece is a number: Pawn 1, Knight 2, Bishop 3, Rook 4, Queen 5, King 6; below 0 = black; 0 = nothing.
	/// </summary>
	public sealed class ChessRules
	{
		public const int Pawn = 1, Knight = 2, Bishop = 3, Rook = 4, Queen = 5, King = 6;
		/// <summary>The letter of each kind (its number's place).</summary>
		public const string Letters = " pnbrqk";
		public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

		public readonly int[] Board = new int[64];
		public bool WhiteToMove = true;
		/// <summary>1 = white short (K), 2 = white long (Q), 4 = black short, 8 = black long.</summary>
		public int Castling;
		/// <summary>The square a pawn just jumped over, or -1.</summary>
		public int EnPassant = -1;
		/// <summary>Half moves since the last capture or pawn move (100 = the fifty-move draw).</summary>
		public int Quiet;

		static readonly int[] KnightDx = { 1, 2, 2, 1, -1, -2, -2, -1 }, KnightDy = { 2, 1, -1, -2, -2, -1, 1, 2 };
		static readonly int[] RayDx = { 1, -1, 0, 0, 1, 1, -1, -1 }, RayDy = { 0, 0, 1, -1, 1, -1, 1, -1 };

		public ChessRules() { SetFen(StartFen); }
		public ChessRules(string fen) { SetFen(fen); }

		public ChessRules Copy()
		{
			var c = new ChessRules(null) { WhiteToMove = WhiteToMove, Castling = Castling, EnPassant = EnPassant, Quiet = Quiet };
			Array.Copy(Board, c.Board, 64);
			return c;
		}

		public static string SquareName(int s) { return ((char)('a' + (s & 7))).ToString() + (char)('1' + (s >> 3)); }
		public static int SquareOf(string s) { return s != null && s.Length == 2 && s[0] >= 'a' && s[0] <= 'h' && s[1] >= '1' && s[1] <= '8' ? (s[1] - '1') * 8 + s[0] - 'a' : -1; }

		void SetFen(string fen)
		{
			if (fen == null) return;
			string[] w = fen.Split(' ');
			int x = 0, y = 7;
			foreach (char c in w[0])
			{
				if (c == '/') { x = 0; y--; }
				else if (char.IsDigit(c)) x += c - '0';
				else { int k = Letters.IndexOf(char.ToLowerInvariant(c)); Board[y * 8 + x++] = char.IsUpper(c) ? k : -k; }
			}
			WhiteToMove = w.Length < 2 || w[1] == "w";
			Castling = 0;
			if (w.Length > 2) for (int i = 0; i < 4; i++) if (w[2].IndexOf("KQkq"[i]) >= 0) Castling |= 1 << i;
			EnPassant = w.Length > 3 ? SquareOf(w[3]) : -1;
			int q;
			Quiet = w.Length > 4 && int.TryParse(w[4], out q) ? q : 0;
		}

		/// <summary>What tells two positions apart for the threefold draw: pieces, turn, castling, and an en passant square only
		/// when a pawn may really take there.</summary>
		public string Key()
		{
			var s = new StringBuilder(80);
			foreach (int p in Board) s.Append((char)('g' + p));
			s.Append(WhiteToMove ? 'w' : 'b').Append((char)('A' + Castling));
			if (EnPassant >= 0)
				foreach (ChessMove m in LegalMoves()) if (m.To == EnPassant && Math.Abs(Board[m.From]) == Pawn && (m.From & 7) != (m.To & 7)) { s.Append((char)('0' + (EnPassant & 7))); break; }
			return s.ToString();
		}

		/// <summary>Whether the side has a piece that could take on this square.</summary>
		public bool Attacked(int square, bool byWhite)
		{
			int x = square & 7, y = square >> 3, side = byWhite ? 1 : -1;
			int py = y - side; // (a white pawn takes upwards, so it stands one row below)
			if (py >= 0 && py < 8)
			{
				if (x > 0 && Board[py * 8 + x - 1] == Pawn * side) return true;
				if (x < 7 && Board[py * 8 + x + 1] == Pawn * side) return true;
			}
			for (int i = 0; i < 8; i++)
			{
				int nx = x + KnightDx[i], ny = y + KnightDy[i];
				if (nx >= 0 && nx < 8 && ny >= 0 && ny < 8 && Board[ny * 8 + nx] == Knight * side) return true;
			}
			for (int d = 0; d < 8; d++)
				for (int n = 1, nx = x + RayDx[d], ny = y + RayDy[d]; nx >= 0 && nx < 8 && ny >= 0 && ny < 8; n++, nx += RayDx[d], ny += RayDy[d])
				{
					int p = Board[ny * 8 + nx] * side;
					if (p == 0) continue;
					if (p == Queen || p == (d < 4 ? Rook : Bishop) || n == 1 && p == King) return true;
					break;
				}
			return false;
		}

		public int KingSquare(bool white) { return Array.IndexOf(Board, white ? King : -King); }
		/// <summary>Whether the side to move stands in check.</summary>
		public bool InCheck { get { int k = KingSquare(WhiteToMove); return k >= 0 && Attacked(k, !WhiteToMove); } }

		public List<ChessMove> LegalMoves()
		{
			var all = new List<ChessMove>(48);
			for (int s = 0; s < 64; s++) if (Board[s] != 0 && Board[s] > 0 == WhiteToMove) From(s, all);
			var ok = new List<ChessMove>(all.Count);
			var next = new ChessRules(null);
			foreach (ChessMove m in all)
			{
				Array.Copy(Board, next.Board, 64);
				next.WhiteToMove = WhiteToMove; next.Castling = Castling; next.EnPassant = EnPassant; next.Quiet = Quiet;
				next.Play(m);
				int king = next.KingSquare(WhiteToMove);
				if (king < 0 || !next.Attacked(king, !WhiteToMove)) ok.Add(m);
			}
			return ok;
		}

		/// <summary>The moves of one piece, also those that leave its king in check.</summary>
		void From(int s, List<ChessMove> to)
		{
			int side = WhiteToMove ? 1 : -1, kind = Board[s] * side, x = s & 7, y = s >> 3;
			if (kind == Pawn)
			{
				int up = s + 8 * side;
				if (up < 0 || up > 63) return;
				if (Board[up] == 0)
				{
					PawnTo(s, up, to);
					if (y == (WhiteToMove ? 1 : 6) && Board[up + 8 * side] == 0) to.Add(new ChessMove(s, up + 8 * side));
				}
				for (int dx = -1; dx <= 1; dx += 2)
				{
					if (x + dx < 0 || x + dx > 7) continue;
					int t = up + dx;
					if (Board[t] * side < 0 || t == EnPassant && Board[t] == 0 && Board[s + dx] == -Pawn * side) PawnTo(s, t, to);
				}
				return;
			}
			if (kind == Knight)
			{
				for (int i = 0; i < 8; i++) Step(s, x + KnightDx[i], y + KnightDy[i], side, to);
				return;
			}
			int first = kind == Bishop ? 4 : 0, last = kind == Rook ? 4 : 8;
			for (int d = first; d < last; d++)
				for (int nx = x + RayDx[d], ny = y + RayDy[d]; Step(s, nx, ny, side, to) && kind != King; nx += RayDx[d], ny += RayDy[d]) { }
			if (kind != King || s != (WhiteToMove ? 4 : 60) || Attacked(s, !WhiteToMove)) return;
			// (castling: nothing between king and rook, and the king neither in check nor passing an attacked square; where it lands is
			// looked at with every other move)
			int rights = WhiteToMove ? Castling : Castling >> 2;
			if ((rights & 1) != 0 && Board[s + 3] == Rook * side && Board[s + 1] == 0 && Board[s + 2] == 0 && !Attacked(s + 1, !WhiteToMove)) to.Add(new ChessMove(s, s + 2));
			if ((rights & 2) != 0 && Board[s - 4] == Rook * side && Board[s - 1] == 0 && Board[s - 2] == 0 && Board[s - 3] == 0 && !Attacked(s - 1, !WhiteToMove)) to.Add(new ChessMove(s, s - 2));
		}

		/// <summary>Adds the move if it may stand there; true when a sliding piece can go on past it.</summary>
		bool Step(int s, int nx, int ny, int side, List<ChessMove> to)
		{
			if (nx < 0 || nx > 7 || ny < 0 || ny > 7) return false;
			int t = ny * 8 + nx, p = Board[t] * side;
			if (p > 0) return false;
			to.Add(new ChessMove(s, t));
			return p == 0;
		}

		static void PawnTo(int s, int t, List<ChessMove> to)
		{
			if (t >= 8 && t < 56) { to.Add(new ChessMove(s, t)); return; }
			for (int k = Queen; k >= Knight; k--) to.Add(new ChessMove(s, t, k));
		}

		/// <summary>Makes a move (one of LegalMoves). Returns what was taken (0: nothing).</summary>
		public int Play(ChessMove m)
		{
			int p = Board[m.From], side = p > 0 ? 1 : -1, kind = p * side, taken = Board[m.To];
			Board[m.From] = 0;
			Board[m.To] = m.Becomes != 0 ? m.Becomes * side : p;
			if (kind == Pawn && m.To == EnPassant && taken == 0 && (m.From & 7) != (m.To & 7)) { int behind = m.To - 8 * side; taken = Board[behind]; Board[behind] = 0; }
			if (kind == King && Math.Abs(m.To - m.From) == 2)
			{
				bool shortSide = m.To > m.From; int rook = shortSide ? m.To + 1 : m.To - 2;
				Board[shortSide ? m.To - 1 : m.To + 1] = Board[rook]; Board[rook] = 0;
			}
			EnPassant = kind == Pawn && Math.Abs(m.To - m.From) == 16 ? (m.From + m.To) / 2 : -1;
			Castling &= Keeps(m.From) & Keeps(m.To);
			Quiet = kind == Pawn || taken != 0 ? 0 : Quiet + 1;
			WhiteToMove = !WhiteToMove;
			return taken;
		}

		/// <summary>The castling rights left once something moved from or to this square.</summary>
		static int Keeps(int s)
		{
			switch (s) { case 0: return 13; case 4: return 12; case 7: return 14; case 56: return 7; case 60: return 3; case 63: return 11; }
			return 15;
		}

		/// <summary>Too little left on the board for a mate: bare kings, one knight or bishop, or only bishops on squares of one colour.</summary>
		public bool TooLittle()
		{
			int knights = 0, light = 0, dark = 0;
			for (int s = 0; s < 64; s++)
				switch (Math.Abs(Board[s]))
				{
					case Pawn: case Rook: case Queen: return false;
					case Knight: knights++; break;
					case Bishop: if ((((s & 7) + (s >> 3)) & 1) == 0) dark++; else light++; break;
				}
			return knights + light + dark <= 1 || knights == 0 && (light == 0 || dark == 0);
		}

		/// <summary>How many ways the next moves can go, this many half moves deep (the test of the move rules).</summary>
		public long Perft(int depth)
		{
			if (depth == 0) return 1;
			List<ChessMove> moves = LegalMoves();
			if (depth == 1) return moves.Count;
			long n = 0;
			foreach (ChessMove m in moves) { ChessRules c = Copy(); c.Play(m); n += c.Perft(depth - 1); }
			return n;
		}
	}

	/// <summary>A game from its first move on: kept, sent and saved as its list of moves, so the draw by repetition holds after a save too.</summary>
	public sealed class ChessGame
	{
		public readonly ChessRules Now = new ChessRules();
		public readonly List<ChessMove> Moves = new List<ChessMove>();
		/// <summary>What was taken, in order (below 0: a black piece).</summary>
		public readonly List<int> Taken = new List<int>();
		readonly Dictionary<string, int> seen = new Dictionary<string, int>();
		List<ChessMove> legal;
		public ChessEnd End { get; private set; }

		public ChessGame() { seen[Now.Key()] = 1; }
		/// <summary>Tests: a game that starts from another position.</summary>
		public ChessGame(string fen) { Now = new ChessRules(fen); seen[Now.Key()] = 1; Look(1); }

		public bool WhiteToMove { get { return Now.WhiteToMove; } }
		/// <summary>After a mate: whether white won.</summary>
		public bool WhiteWon { get { return End == ChessEnd.Mate && !Now.WhiteToMove; } }
		/// <summary>The moves the side to move has (none once the game is over).</summary>
		public List<ChessMove> Legal { get { return End != ChessEnd.None ? new List<ChessMove>() : legal ?? (legal = Now.LegalMoves()); } }

		/// <summary>Makes a move if the rules allow it.</summary>
		public bool Try(ChessMove m)
		{
			if (!Legal.Contains(m)) return false;
			int t = Now.Play(m);
			if (t != 0) Taken.Add(t);
			Moves.Add(m);
			legal = null;
			string key = Now.Key(); int n;
			seen.TryGetValue(key, out n);
			seen[key] = ++n;
			Look(n);
			return true;
		}

		void Look(int times)
		{
			legal = Now.LegalMoves();
			End = legal.Count == 0 ? (Now.InCheck ? ChessEnd.Mate : ChessEnd.Stalemate) : Now.TooLittle() ? ChessEnd.Material : times >= 3 ? ChessEnd.Threefold : Now.Quiet >= 100 ? ChessEnd.FiftyMoves : ChessEnd.None;
		}

		/// <summary>The moves so far as text: "e2e4 e7e5 g1f3".</summary>
		public string Text()
		{
			var s = new StringBuilder(Moves.Count * 5);
			foreach (ChessMove m in Moves) { if (s.Length > 0) s.Append(' '); s.Append(m.ToString()); }
			return s.ToString();
		}

		/// <summary>The game whose moves these are; it ends before the first move that isn't allowed (whole = false then).</summary>
		public static ChessGame Parse(string text, out bool whole)
		{
			var g = new ChessGame();
			whole = true;
			foreach (string w in (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
			{
				ChessMove m;
				if (!ChessMove.TryParse(w, out m) || !g.Try(m)) { whole = false; break; }
			}
			return g;
		}
	}
}
