using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using Steamworks;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>Tests of the chessboard: CIChess (alone, the second player only simulated) and CIChessMp (two real players). Every line starts with [chess]; the last one is "[chess] DONE".</summary>
	public static partial class DevTests
	{
		const ulong ChessGhost = 990001UL, ChessGhost2 = 990002UL, ChessGhost3 = 990003UL;
		static readonly List<string> chessWrong = new List<string>();
		static readonly List<Block> chessPut = new List<Block>();
		static void ChessLog(string what) { Log("[chess] " + what); }
		static void ChessCheck(bool good, string what) { if (!good) chessWrong.Add(what); ChessLog((good ? "PASS: " : "FAIL: ") + what); }

		static void ChessEnds(string what)
		{
			foreach (Block b in chessPut) { try { if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); } catch (Exception e) { ChessLog("(taking a block away: " + e.Message + ")"); } }
			chessPut.Clear(); ChessGames.Simulated.Clear();
			ChessLog(what + ": " + (chessWrong.Count == 0 ? "all right" : chessWrong.Count + " wrong: " + string.Join("; ", chessWrong.ToArray())));
			ChessLog("DONE");
		}

		[ConsoleCommand(name: "CIChess", docs: "Dev, world 'CI ...' (host, alone): the chessboard: item, craft menu, model, tables that take it, chairs, a game to mate, reset, two games at one board, swapped seats, a moved chair, save and load; pictures shot_chess_board, shot_chess_window. Takes about a minute")]
		public static void ChessCommand(string[] args) { StartTest(ChessRoutine()); }

		static IEnumerator ChessRoutine()
		{
			chessWrong.Clear(); chessPut.Clear();
			if (!CvInTestWorld("chess") || !Raft_Network.IsHost) { ChessCheck(false, "host, in a test world"); ChessEnds("chess"); yield break; }
			yield return EnsureAlive();
			Network_Player me = RAPI.GetLocalPlayer();
			Item_Base item = ChessBoard.Item;
			ChessCheck(item != null && item.UniqueIndex == ChessBoard.Index && ItemManager.GetItemByName(ChessBoard.Name) == item, "the item is there, index " + (item != null ? item.UniqueIndex : -1));
			if (item == null) { ChessEnds("chess"); yield break; }

			// ---- the item and its recipe
			ItemInstance_Recipe r = item.settings_recipe;
			ChessCheck(r.CanCraft && r.LearnedFromBeginning && r.CraftingCategory == CraftingCategory.Decorations, "known from the start, in the menu under " + r.CraftingCategory);
			ChessCheck(r.NewCost != null && string.Join(", ", r.NewCost.Select(c => c.items[0].UniqueName + " " + c.amount).ToArray()) == ChessBoard.Cost, "costs " + string.Join(", ", (r.NewCost ?? new CostMultiple[0]).Select(c => c.amount + " " + c.items[0].UniqueName).ToArray()));
			ChessCheck(item.settings_Inventory.Sprite != null && item.settings_Inventory.Sprite.texture.width == 256, "its own icon");
			var given = new List<string>();
			foreach (CostMultiple c in r.NewCost) { me.Inventory.AddItem(c.items[0].UniqueName, c.amount); given.Add(c.items[0].UniqueName); }
			int had = me.Inventory.GetItemCount(ChessBoard.Name); string problem;
			bool pressed = GupCraftPress(item, out problem);
			yield return new WaitForSecondsRealtime(0.5f);
			ChessCheck(pressed && me.Inventory.GetItemCount(ChessBoard.Name) == had + 1, "made with the menu's Craft button" + (problem != null ? " (" + problem + ")" : ""));
			if (me.Inventory.GetItemCount(ChessBoard.Name) > had) me.Inventory.RemoveItem(ChessBoard.Name, 1);

			// ---- what takes it, and Raft's own placing
			foreach (string t in new[] { "Placeable_Table_Basic", "Placeable_Table_Round", "Placeable_Table_Round_Small", "Placeable_Table_Square", "Placeable_Table_Square_Small", "Placeable_Table_Square_Tall", "Placeable_Table_Sofa_Round", "Placeable_Table_Sofa_Square" })
			{
				Item_Base table = ItemManager.GetItemByName(t);
				Block p = table != null && table.settings_buildable != null ? table.settings_buildable.GetBlockPrefab(DPS.Default) : null;
				if (p == null) { ChessLog("(Raft has no " + t + ")"); continue; }
				// (a table keeps its colliders and its top in a prefab of their own, put up while a player is near)
				var top = Traverse.Create(p).Field("colliderPrefab").GetValue<GameObject>();
				BlockQuad[] quads = p.GetComponentsInChildren<BlockQuad>(true).Concat(top != null ? top.GetComponentsInChildren<BlockQuad>(true) : new BlockQuad[0]).ToArray();
				ChessCheck(quads.Any(q => q.AcceptsBlock(item, Vector3.up)), t + " takes it (" + quads.Count(q => q.AcceptsBlock(item, Vector3.up)) + " of " + quads.Length + " surfaces)");
				ChessCheck(!quads.Any(q => q.AcceptsBlock(item, Vector3.right)), t + ": never on its side");
			}
			var okPlace = new[] { true };
			yield return PlaceRealCore(new[] { ChessBoard.Name }, "chess: placed by hand", okPlace, null);
			ChessCheck(okPlace[0], "placed on the raft by Raft's own click (the 'place real' lines above)");

			// ---- a table with the board on it, four chairs round it
			Block boardBlock; var chairs = new List<Chair>();
			Vector3 at = new Vector3(0f, 14f, 0f);
			boardBlock = ChessTable(me, at);
			ChessCheck(boardBlock != null && boardBlock.GetComponent<ChessBoardBlock>() != null && boardBlock.GetComponent<ChessBoardBlock>().Ready, "a board on a table");
			if (boardBlock == null) { ChessEnds("chess"); yield break; }
			ChessBoardBlock board = boardBlock.GetComponent<ChessBoardBlock>();
			for (int i = 0; i < 4; i++) chairs.Add(ChessChair(me, boardBlock, "Placeable_Chair_Basic", i * 90f));
			yield return new WaitForSecondsRealtime(0.6f);
			ChessCheck(chairs.All(c => c != null), "four chairs");
			foreach (string kind in new[] { "Placeable_Chair_Wood", "Placeable_Chair_Stool", "Placeable_Chair_Stool_Small" }) ChessChairFacts(me, kind);
			if (chairs.Any(c => c == null)) { ChessEnds("chess"); yield break; }
			MeshFilter[] parts = board.GetComponentsInChildren<MeshFilter>(true);
			ChessCheck(parts.Length == 34 && parts.All(f => f.sharedMesh != null && f.sharedMesh.vertexCount > 0) && board.GetComponentsInChildren<Renderer>(true).All(x => x.sharedMaterials.All(m => m != null && m.shader != null)), "the model: " + parts.Length + " parts (frame, field, 32 pieces)");
			Bounds size; UsBounds(boardBlock.gameObject, out size);
			ChessLog("(the board's size " + size.size.ToString("F2") + ")");

			// ---- one player alone, then a second: the first who sat is white
			ulong my = me.steamID.Id;
			ChessSitAs(my, chairs[0]); yield return ChessLook();
			ChessCheck(ChessHint.Says.Contains("waiting") && !ChessWindow.IsOpen, "alone: only the line of help ('" + ChessHint.Says + "')");
			ChessSitAs(ChessGhost, chairs[1]); yield return ChessLook();
			ChessCheck(ChessGames.All.Count == 1 && ChessWindow.IsOpen, "a second player at the next side: the game opens");
			ChessGames.Simulated.Remove(ChessGhost); yield return ChessLook();
			ChessCheck(!ChessWindow.IsOpen, "the second stands up: the window closes");
			ChessSitAs(ChessGhost, chairs[2]); yield return ChessLook();
			ChessCheck(ChessWindow.IsOpen && ChessWindow.PlaysWhite && ChessGames.All.Count == 2, "a player opposite: another game, the one who sat first is white");
			ChessCheck(ModCursor.Holders > 0, "the window has the mouse");
			ChessGames.Table g = ChessGames.MyGame;
			if (g == null) { ChessCheck(false, "a game of the two"); ChessEnds("chess"); yield break; }

			// ---- clicks, a wrong move, scholar's mate
			ChessWindow.Press("e2");
			ChessCheck(ChessWindow.Marked == 2, "a click on e2 shows two squares (" + ChessWindow.Marked + ")");
			ChessWindow.Press("e5");
			ChessCheck(g.Play.Moves.Count == 0, "e2 to e5 is no move");
			ChessGames.FromPlayer("move", g.Id, "d2d4", 0, ChessGhost);
			ChessGames.FromPlayer("move", g.Id, "e2e4", 0, ChessGhost2);
			ChessCheck(g.Play.Moves.Count == 0, "neither black nor a stranger moves white's pieces");
			yield return ChessMine("e2e4", g); yield return ChessGhostMoves("e7e5", g);
			ChessCheck(g.Play.Moves.Count == 2 && board.Moves == 2, "both moved, and the board in the world shows it");
			yield return new WaitForSecondsRealtime(0.3f);
			Screenshot(new[] { "chess_window" }); yield return new WaitForSecondsRealtime(1f);

			// ---- reset: asked, refused, agreed
			ChessGames.Do("reset"); yield return ChessLook();
			ChessCheck(g.Ask == ChessGames.Asks.White, "Reset asks the other player ('" + ChessWindow.Asked + "')");
			ChessGames.Do("yes");
			ChessCheck(g.Play.Moves.Count == 2, "nobody says yes to their own question");
			ChessGames.FromPlayer("no", g.Id, null, 0, ChessGhost); yield return ChessLook();
			ChessCheck(g.Play.Moves.Count == 2 && g.Ask == ChessGames.Asks.WhiteRefused, "refused: the game goes on ('" + ChessWindow.Asked + "')");
			ChessGames.FromPlayer("reset", g.Id, null, 0, ChessGhost); yield return ChessLook();
			ChessCheck(ChessWindow.Asked.Contains("start the game over"), "asked by the other: '" + ChessWindow.Asked + "'");
			ChessGames.Do("yes"); yield return ChessLook();
			ChessCheck(g.Play.Moves.Count == 0 && board.Moves == 0, "agreed: the pieces are back");

			string[] mate = { "e2e4", "e7e5", "d1h5", "b8c6", "f1c4", "g8f6", "h5f7" };
			for (int i = 0; i < mate.Length; i++) { if (i % 2 == 0) yield return ChessMine(mate[i], g); else yield return ChessGhostMoves(mate[i], g); }
			ChessCheck(g.Play.End == ChessEnd.Mate && ChessWindow.Says.Contains("You win"), "mate in four: '" + ChessWindow.Says + "'");
			ChessCheck(board.GetComponentsInChildren<MeshFilter>(false).Length == 2 + 31, "one piece fewer on the board in the world");
			ChessGames.Do("new"); yield return ChessLook();
			ChessCheck(ChessWindow.IsOpen && g.Play.Moves.Count == 0 && g.Play.End == ChessEnd.None, "New game");

			// ---- continue later, swapped seats
			yield return ChessMine("d2d4", g);
			ChessGames.Do("later"); yield return ChessLook();
			ChessCheck(!ChessWindow.IsOpen && ModCursor.Holders == 0 && !g.Open && ChessHint.Says.Contains("go on"), "Continue later closes it ('" + ChessHint.Says + "')");
			ChessGames.Do("open"); yield return ChessLook();
			ChessCheck(ChessWindow.IsOpen, "and a click opens it again");
			ChessSitAs(my, chairs[2]); ChessSitAs(ChessGhost, chairs[0]); yield return ChessLook();
			ChessCheck(ChessGames.MyGame == g && ChessWindow.IsOpen && !ChessWindow.PlaysWhite && g.Play.Moves.Count == 1, "swapped seats: the same game, with the other's pieces");
			yield return ChessMine("d7d5", g);
			ChessCheck(g.Play.Moves.Count == 2, "and black's move is mine now");

			// ---- two games at one board
			ChessSitAs(ChessGhost2, chairs[1]); ChessSitAs(ChessGhost3, chairs[3]); yield return ChessLook();
			ChessGames.Table other = ChessGames.All.FirstOrDefault(t => t.Has(ChessGhost2));
			ChessCheck(other != null && other != g && other.Open && g.Open && other.Has(ChessGhost3), "two more players at the same board: a second game at the same time");
			if (other != null)
			{
				ChessGames.FromPlayer("move", other.Id, "a2a4", 0, other.WhiteId); yield return ChessLook();
				ChessCheck(other.Play.Moves.Count == 1 && g.Play.Moves.Count == 2 && board.Game == other.Id && board.Moves == 1, "its move is its own, and the board shows the game played last");
			}
			yield return ChessGhostMoves("c2c4", g);
			ChessCheck(board.Game == g.Id && board.Moves == 3, "then mine again");
			ChessGames.Do("later"); yield return ChessLook();
			Vector3 mid = boardBlock.transform.position;
			yield return CameraShot(mid + boardBlock.transform.rotation * new Vector3(0.75f, 0.85f, -1.05f), mid + Vector3.up * 0.05f, "chess_board");

			// ---- saved and loaded
			List<string> saved = WorldOptions.WriteLines().Where(l => l.StartsWith("@chess=", StringComparison.Ordinal)).ToList();
			string before = string.Join("|", g.Play.Moves.Select(m => m.ToString()).ToArray()), id = g.Id;
			ChessCheck(saved.Count == ChessGames.All.Count && WorldOptions.HasState, saved.Count + " games in the world's file: " + saved.FirstOrDefault(l => l.Contains(before.Replace("|", " ")) || l.Contains("d2d4")));
			ChessGames.Reset();
			ChessCheck(ChessGames.All.Count == 0, "another world has none of them");
			foreach (string l in saved) WorldOptions.ReadLine("chess", l.Substring("@chess=".Length));
			yield return ChessLook();
			g = ChessGames.All.FirstOrDefault(t => t.Id == id);
			ChessCheck(g != null && !g.Open && string.Join("|", g.Play.Moves.Select(m => m.ToString()).ToArray()) == before && board.Game == id && board.Moves == 3, "loaded: the same position, and it stands on the board");
			ChessSitAs(ChessGhost, chairs[2]); yield return ChessLook(); ChessSitAs(my, chairs[0]); yield return ChessLook();
			ChessCheck(g != null && ChessGames.MyGame == g && ChessWindow.IsOpen && ChessWindow.PlaysWhite, "the pair sits down again: the game goes on, the chairs' colours kept");

			// ---- a chair moved, the board taken away
			// (destroyed straight away: Raft's own removing would take the rest too, which hangs in the air here)
			int games = ChessGames.All.Count;
			chairs[1].transform.position += Vector3.up * 0.4f; yield return ChessLook();
			ChessCheck(ChessGames.All.Count < games && g != null && ChessGames.All.Contains(g), "a moved chair ends its games (" + games + " -> " + ChessGames.All.Count + "), not the others");
			chessPut.Remove(chairs[2].GetComponentInParent<Block>());
			UnityEngine.Object.DestroyImmediate(chairs[2].GetComponentInParent<Block>().gameObject); yield return new WaitForSecondsRealtime(0.3f); yield return ChessLook();
			ChessCheck(!ChessWindow.IsOpen && !ChessGames.All.Contains(g), "a chair taken away: the game is gone and the window closed");
			ChessSitAs(ChessGhost, chairs[3]); yield return ChessLook();
			ChessCheck(ChessWindow.IsOpen, "a new game with the player on another chair");
			chessPut.Remove(boardBlock);
			UnityEngine.Object.DestroyImmediate(boardBlock.gameObject); yield return new WaitForSecondsRealtime(0.3f); yield return ChessLook();
			ChessCheck(!ChessWindow.IsOpen && ChessGames.All.Count == 0 && ChessHint.Says == "" && ModCursor.Holders == 0, "the board picked up: no games, no window, no line of help");
			ChessEnds("chess");
		}

		static IEnumerator ChessLook() { ChessGames.LookNow(); yield return null; yield return null; }
		static string ChessKeepFile { get { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(IslandSpawner.PathFor("x")), "ci_chess_keep.txt"); } }

		[ConsoleCommand(name: "CIChessKeep", docs: "Dev, world 'CI ...' (host): a game of chess kept over a real save, quit and load: 'CIChessKeep make' starts one, plays five moves and leaves the table; after saving and loading the world 'CIChessKeep check' sits the two down again.")]
		public static void ChessKeepCommand(string[] args) { StartTest(ChessKeepRoutine(args != null && args.Length > 0 ? args[0] : "")); }

		static IEnumerator ChessKeepRoutine(string what)
		{
			chessWrong.Clear();
			if (!CvInTestWorld("chess keep") || !Raft_Network.IsHost || what != "make" && what != "check") { Log("FAIL: chess kept: host, in a test world, make or check"); yield break; }
			yield return EnsureAlive();
			Network_Player me = RAPI.GetLocalPlayer();
			ulong my = me.steamID.Id;
			if (what == "make")
			{
				chessPut.Clear();
				Block board = ChessTable(me, new Vector3(0f, 14f, 0f));
				Chair mine = board != null ? ChessChair(me, board, "Placeable_Chair_Basic", 0f) : null, theirs = board != null ? ChessChair(me, board, "Placeable_Chair_Basic", 180f) : null;
				yield return new WaitForSecondsRealtime(0.6f);
				if (mine == null || theirs == null) { Log("FAIL: chess kept: no table, board or chairs"); yield break; }
				ChessSitAs(my, mine); yield return ChessLook(); ChessSitAs(ChessGhost, theirs); yield return ChessLook();
				ChessGames.Table g = ChessGames.MyGame;
				if (g == null) { ChessGames.Simulated.Clear(); Log("FAIL: chess kept: no game began"); yield break; }
				yield return ChessMine("e2e4", g); yield return ChessGhostMoves("e7e5", g); yield return ChessMine("g1f3", g); yield return ChessGhostMoves("b8c6", g); yield return ChessMine("f1b5", g);
				// (nobody presses 'Continue later': both just leave the table)
				ChessGames.Simulated.Clear(); yield return ChessLook();
				string moves = string.Join(" ", g.Play.Moves.Select(m => m.ToString()).ToArray());
				System.IO.File.WriteAllLines(ChessKeepFile, new[] { g.Id, moves, g.White, g.Black });
				chessPut.Clear(); // (they stay for the save)
				bool ok = chessWrong.Count == 0 && g.Play.Moves.Count == 5 && !ChessWindow.IsOpen && ChessGames.All.Contains(g);
				Log((ok ? "PASS" : "FAIL") + ": chess kept: a game of " + g.Play.Moves.Count + " moves (" + moves + "), both left the table, the game stays " + string.Join("; ", chessWrong.ToArray()));
				yield break;
			}
			string[] kept = System.IO.File.ReadAllLines(ChessKeepFile);
			yield return new WaitForSecondsRealtime(3f);
			ChessGames.Table k = ChessGames.All.FirstOrDefault(x => x.Id == kept[0]);
			string now = k != null ? string.Join(" ", k.Play.Moves.Select(m => m.ToString()).ToArray()) : "none";
			Chair white = k != null && k.WhiteChair != null ? k.WhiteChair.GetComponentInChildren<Chair>(true) : null, black = k != null && k.BlackChair != null ? k.BlackChair.GetComponentInChildren<Chair>(true) : null;
			ChessBoardBlock on = k != null && k.BoardBlock != null ? k.BoardBlock.GetComponent<ChessBoardBlock>() : null;
			if (k == null || white == null || black == null || on == null) { Log("FAIL: chess kept: after loading: game " + (k != null) + ", chairs " + (white != null) + " " + (black != null) + ", board " + (on != null)); yield break; }
			bool stands = now == kept[1] && k.White == kept[2] && k.Black == kept[3] && on.Game == k.Id && on.Moves == 5;
			// (this time the other one sits down first: the colours stay with the chairs)
			ChessSitAs(ChessGhost, black); yield return ChessLook(); ChessSitAs(my, white); yield return ChessLook();
			bool goes = ChessGames.MyGame == k && ChessWindow.IsOpen && ChessWindow.PlaysWhite;
			yield return ChessGhostMoves("a7a6", k); yield return ChessMine("b5a4", k);
			bool on7 = k.Play.Moves.Count == 7;
			ChessGames.Do("later"); yield return ChessLook(); ChessGames.Simulated.Clear();
			Log((stands && goes && on7 && chessWrong.Count == 0 ? "PASS" : "FAIL") + ": chess kept: after a real save, quit and load: moves " + now + ", on the board " + stands + ", goes on with the same colours " + goes + ", two more moves " + on7 + " " + string.Join("; ", chessWrong.ToArray()));
		}

		static void ChessSitAs(ulong player, Chair on) { ChessGames.Simulated[player] = new KeyValuePair<Chair, int>(on, 0); }
		static IEnumerator ChessMine(string move, ChessGames.Table g)
		{
			int n = g.Play.Moves.Count;
			ChessWindow.Press(move.Substring(0, 2)); ChessWindow.Press(move.Substring(2, 2)); yield return ChessLook();
			if (g.Play.Moves.Count != n + 1) ChessCheck(false, "my move " + move + " by two clicks");
		}
		static IEnumerator ChessGhostMoves(string move, ChessGames.Table g)
		{
			int n = g.Play.Moves.Count;
			ChessGames.FromPlayer("move", g.Id, move, n, ChessGhost); yield return ChessLook();
			if (g.Play.Moves.Count != n + 1) ChessCheck(false, "the other's move " + move);
		}

		/// <summary>A table with a chessboard on it, at a place in the raft's own space.</summary>
		static Block ChessTable(Network_Player me, Vector3 at)
		{
			Block table = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName("Placeable_Table_Basic") ?? ItemManager.GetItemByName("Placeable_Table_Square"), at, Vector3.zero, DPS.Floor, -1);
			if (table == null) { ChessCheck(false, "a table"); return null; }
			chessPut.Add(table);
			Bounds b; float top = UsBounds(table.gameObject, out b) ? b.max.y - table.transform.position.y : 0.8f;
			ChessLog("(the table " + table.buildableItem.UniqueName + ": " + b.size.ToString("F2") + ", its top " + top.ToString("F2") + " over its foot, its middle " + (b.center - table.transform.position).ToString("F2") + " off)");
			Transform on = table.transform.parent;
			Vector3 mid = on != null ? on.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)) : new Vector3(b.center.x, b.max.y, b.center.z);
			Block board = me.BlockCreator.CreateBlockCheat(ChessBoard.Item, mid, Vector3.zero, DPS.Default, -1);
			if (board != null) chessPut.Add(board);
			return board;
		}

		/// <summary>A chair 1.1 m from the board, round it by an angle, turned so its seat faces the board.</summary>
		static Chair ChessChair(Network_Player me, Block board, string kind, float round)
		{
			Item_Base item = ItemManager.GetItemByName(kind);
			if (item == null) { ChessLog("(Raft has no " + kind + ")"); return null; }
			Vector3 at = board.transform.localPosition + Quaternion.Euler(0f, round, 0f) * new Vector3(0f, 0f, -1.1f);
			at.y = chessPut[0].transform.localPosition.y;
			Block b = me.BlockCreator.CreateBlockCheat(item, at, Vector3.zero, DPS.Floor, -1);
			if (b == null) return null;
			chessPut.Add(b);
			Chair c = b.GetComponentInChildren<Chair>(true);
			AttachPlayer[] seats = c != null ? ChessGames.SeatsOf(c) : new AttachPlayer[0];
			if (seats.Length == 0) { ChessCheck(false, kind + " has a seat"); return null; }
			Transform s = seats[0].thirdPersonParent ?? seats[0].firstPersonParent ?? seats[0].transform;
			Vector3 to = board.transform.position - b.transform.position; to.y = 0f;
			b.transform.Rotate(0f, Vector3.SignedAngle(Vector3.ProjectOnPlane(s.forward, Vector3.up), to, Vector3.up), 0f, Space.World);
			return c;
		}

		/// <summary>Where a player sits on this kind of chair and where they look, told in the chair's own space.</summary>
		static void ChessChairFacts(Network_Player me, string kind)
		{
			Item_Base item = ItemManager.GetItemByName(kind);
			Block p = item != null ? item.settings_buildable.GetBlockPrefab(DPS.Default) : null;
			Chair c = p != null ? p.GetComponentInChildren<Chair>(true) : null;
			if (c == null) { ChessLog("(" + kind + ": no such chair)"); return; }
			AttachPlayer[] seats = ChessGames.SeatsOf(c);
			ChessCheck(seats.Length > 0, kind + " has " + seats.Length + " seat(s)");
			foreach (AttachPlayer a in seats)
			{
				Transform s = a.thirdPersonParent ?? a.firstPersonParent ?? a.transform;
				ChessLog("(" + kind + ": the seat at " + p.transform.InverseTransformPoint(s.position).ToString("F2") + ", looks " + p.transform.InverseTransformDirection(s.forward).ToString("F2") + ")");
			}
		}

		#region Two players

		[ConsoleCommand(name: "CIChessMp", docs: "Dev, two players in a world 'CI ...': 'CIChessMp host' on the host, then 'CIChessMp guest' on the joined one within a minute: both really sit down and play a short game to mate, with Reset refused, Continue later, New game and standing up. The host builds the table and takes it away")]
		public static void ChessMpCommand(string[] args) { StartTest(ChessMpRoutine(args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "")); }

		static IEnumerator ChessUntil(string what, Func<bool> done, float seconds, bool[] ok)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (!done() && Time.realtimeSinceStartup < until) yield return null;
			ok[0] = done(); ChessCheck(ok[0], what);
		}

		/// <summary>Sits down or stands up as Raft does it when E is pressed at the chair (PlayerSeat).</summary>
		static void ChessReally(Chair chair, bool sit)
		{
			PlayerSeat seat = chair.GetComponentInChildren<PlayerSeat>(true); Network_Player me = RAPI.GetLocalPlayer(); Raft_Network net = ComponentManager<Raft_Network>.Value;
			if (sit)
			{
				var m = new Message_PlayerTakeSeat(Messages.PlayerSeat_Take, net.NetworkIDManager, chair.ObjectIndex, me.steamID);
				if (!Raft_Network.IsHost) { net.SendP2P(net.HostID, m, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game); return; }
				var a = new object[] { me, m.seatIndex };
				bool sat = (bool)AccessTools.Method(typeof(PlayerSeat), "TryTakingSeat").Invoke(seat, a);
				m.seatIndex = (int)a[1];
				if (sat) net.RPC(m, Target.Other, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
				return;
			}
			var l = new Message_NetworkBehaviour_ID_SteamID(Messages.PlayerSeat_Leave, net.NetworkIDManager, chair.ObjectIndex, me.steamID);
			if (!Raft_Network.IsHost) net.SendP2P(net.HostID, l, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
			else if ((bool)AccessTools.Method(typeof(PlayerSeat), "LeaveSeat", new[] { typeof(Network_Player) }).Invoke(seat, new object[] { me })) net.RPC(l, Target.Other, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
		}

		static IEnumerator ChessMpRoutine(string who)
		{
			chessWrong.Clear(); chessPut.Clear();
			bool host = who == "host"; string what = "chess mp " + who;
			if (who != "host" && who != "guest" || host != Raft_Network.IsHost || RAPI.GetLocalPlayer() == null) { ChessCheck(false, "CIChessMp host on the host, CIChessMp guest on the joined player"); ChessEnds(what); yield break; }
			yield return EnsureAlive();
			Network_Player me = RAPI.GetLocalPlayer(); var ok = new bool[1]; Chair mine;
			if (host)
			{
				Block board = ChessTable(me, new Vector3(0f, 14f, 0f));
				if (board == null) { ChessEnds(what); yield break; }
				mine = ChessChair(me, board, "Placeable_Chair_Basic", 0f);
				// (a block turned after it was placed stands unturned on the other machine: the seat that matters there is only its number)
				Chair second = ChessChair(me, board, "Placeable_Chair_Basic", 180f);
				if (mine == null || second == null) { ChessCheck(false, "two chairs"); ChessEnds(what); yield break; }
				yield return new WaitForSecondsRealtime(1f);
				ChessReally(mine, true);
			}
			else
			{
				Func<Chair> free = () => ChessBoardBlock.All.Where(b => b.Ready).SelectMany(b => UnityEngine.Object.FindObjectsOfType<Chair>().Where(c => Vector3.Distance(c.transform.position, b.transform.position) < 2.5f)).FirstOrDefault(c => ChessGames.SeatsOf(c).All(s => !s.HasPlayerAttached));
				yield return ChessUntil("the host's board and the host on a chair at it", () => free() != null && ChessGames.Sitting().Any(s => s.Player != me.steamID.Id), 90f, ok);
				if (!ok[0]) { ChessEnds(what); yield break; }
				yield return new WaitForSecondsRealtime(1f);
				mine = free(); ChessReally(mine, true);
			}
			yield return ChessUntil("both sit: the window is open, " + (host ? "white (sat first)" : "black"), () => ChessWindow.IsOpen && ChessWindow.PlaysWhite == host, host ? 120f : 20f, ok);
			if (!ok[0]) { ChessGames.ChessCommand(null); ChessEnds(what); yield break; }
			yield return new WaitForSecondsRealtime(1f);
			Screenshot(new[] { "chess_mp_" + who });
			Func<int> made = () => { ChessGames.Table t = ChessGames.MyGame; return t != null ? t.Play.Moves.Count : -1; };
			string[] moves = { "f2f3", "e7e5", "g2g4", "d8h4" };
			for (int i = 0; i < moves.Length; i++)
			{
				if (i == 2)
				{
					// (white asks for a new start, black would rather play on)
					if (host) ChessGames.Do("reset");
					else { yield return ChessUntil("asked for a reset", () => ChessWindow.Asked.Contains("start the game over"), 20f, ok); yield return new WaitForSecondsRealtime(1f); ChessGames.Do("no"); }
					yield return ChessUntil(host ? "the reset was refused" : "the answer is known", () => ChessGames.MyGame != null && ChessGames.MyGame.Ask == ChessGames.Asks.WhiteRefused, 20f, ok);
					yield return new WaitForSecondsRealtime(1f);
				}
				if (i % 2 == 0 == host) { ChessWindow.Press(moves[i].Substring(0, 2)); ChessWindow.Press(moves[i].Substring(2, 2)); }
				int n = i + 1;
				yield return ChessUntil(moves[i] + (i % 2 == 0 == host ? " played" : " seen"), () => made() >= n, 30f, ok);
				yield return new WaitForSecondsRealtime(0.7f);
			}
			ChessCheck(ChessGames.MyGame != null && ChessGames.MyGame.Play.End == ChessEnd.Mate && ChessWindow.Says.Contains(host ? "Checkmate." : "You win"), "mate: '" + ChessWindow.Says + "'");
			ChessCheck(ChessBoardBlock.All.Any(b => b.Ready && b.Moves == 4), "the board in the world shows it");
			yield return new WaitForSecondsRealtime(2f);
			if (!host) ChessGames.Do("later");
			yield return ChessUntil("Continue later closed both windows", () => !ChessWindow.IsOpen && ChessHint.Says.Contains("go on"), 20f, ok);
			yield return new WaitForSecondsRealtime(4f);
			if (host) ChessGames.Do("open");
			yield return ChessUntil("and one click opened both", () => ChessWindow.IsOpen, 20f, ok);
			yield return new WaitForSecondsRealtime(2f);
			if (!host) ChessGames.Do("new");
			yield return ChessUntil("New game for both", () => made() == 0 && ChessWindow.IsOpen, 20f, ok);
			yield return new WaitForSecondsRealtime(2f);
			if (!host) ChessReally(mine, false);
			yield return ChessUntil("the guest stood up: closed for both", () => !ChessWindow.IsOpen && ChessGames.MyGame == null, 20f, ok);
			if (host) { yield return new WaitForSecondsRealtime(3f); ChessReally(mine, false); yield return new WaitForSecondsRealtime(1f); }
			ChessEnds(what);
		}

		#endregion
	}
}
