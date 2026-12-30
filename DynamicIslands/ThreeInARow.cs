using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>The rules of three in a row: nine squares, 'A' (starfish) and 'B' (shells) take turns. A position is nine letters, '.' = empty,
	/// row by row from the board's far side.</summary>
	public static class ThreeRules
	{
		public const string Empty = ".........";
		static readonly int[][] Lines = { new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 }, new[] { 0, 3, 6 }, new[] { 1, 4, 7 }, new[] { 2, 5, 8 }, new[] { 0, 4, 8 }, new[] { 2, 4, 6 } };

		public static bool Good(string cells) { return cells != null && cells.Length == 9 && cells.All(c => c == '.' || c == 'A' || c == 'B') && Math.Abs(cells.Count(c => c == 'A') - cells.Count(c => c == 'B')) <= 1; }
		public static int Made(string cells) { return cells.Count(c => c != '.'); }
		/// <summary>The three squares that won, or null.</summary>
		public static int[] Won(string cells) { return Lines.FirstOrDefault(l => cells[l[0]] != '.' && cells[l[0]] == cells[l[1]] && cells[l[1]] == cells[l[2]]); }
		public static bool Over(string cells) { return Won(cells) != null || Made(cells) == 9; }
		public static string With(string cells, int square, char piece) { char[] c = cells.ToCharArray(); c[square] = piece; return new string(c); }

		static int Finishes(string cells, char piece) { for (int i = 0; i < 9; i++) if (cells[i] == '.' && Won(With(cells, i, piece)) != null) return i; return -1; }

		/// <summary>
		/// The gull's move. It takes three in a row when it sees it (nearly always), stops the other's when it sees that (three times in four), likes the
		/// middle a little, and otherwise puts its shell anywhere: it can be beaten, but not by not looking. roll: a number from 0 to 1, new each time.
		/// </summary>
		public static int GullMove(string cells, char mine, Func<float> roll)
		{
			char theirs = mine == 'A' ? 'B' : 'A'; int s = Finishes(cells, mine); if (s >= 0 && roll() < 0.92f) return s;
			s = Finishes(cells, theirs); if (s >= 0 && roll() < 0.75f) return s;
			if (cells[4] == '.' && roll() < 0.4f) return 4;
			List<int> free = Enumerable.Range(0, 9).Where(i => cells[i] == '.').ToList(); return free.Count == 0 ? -1 : free[Mathf.Clamp((int)(roll() * free.Count), 0, free.Count - 1)];
		}
	}

	/// <summary>The board of three in a row on the raft: the model is TrophyModel's, this puts its pieces (a joint for each square and kind) as the game
	/// stands: a new one drops onto its square, three in a row hop. Nothing runs while nothing changes.</summary>
	public sealed class ThreeBlock : MonoBehaviour
	{
		public static readonly List<ThreeBlock> All = new List<ThreeBlock>();
		const float Falls = 0.22f, High = 0.16f, Hops = 3.2f;

		Block block; TrophyModel model; Transform[] joint; Vector3[] rest; string cells = ThreeRules.Empty; float changed = -100f; int dropped = -1; int[] won; bool still;
		/// <summary>Which state of the games it shows (ThreeGames.Version).</summary>
		internal int Shown = -1;

		public Block Block { get { return block; } }
		public bool Ready { get { return this != null && block != null && block.hasBeenPlaced && block.ObjectIndex != 0; } }
		public uint ObjectIndex { get { return block != null ? block.ObjectIndex : 0; } }
		/// <summary>What stands on it, and (tests) whether its pieces are there to be put.</summary>
		public string Cells { get { return cells; } } public bool HasPieces { get { return joint != null; } }

		void Awake() { block = GetComponent<Block>(); model = GetComponent<TrophyModel>(); }
		void OnEnable() { if (!All.Contains(this)) All.Add(this); }
		void OnDisable() { All.Remove(this); }

		internal void Show(string now, bool drop)
		{
			if (now == cells) return; dropped = -1; int made = ThreeRules.Made(now);
			if (drop && made == ThreeRules.Made(cells) + 1) for (int i = 0; i < 9; i++) if (cells[i] == '.' && now[i] != '.') dropped = i;
			cells = now; changed = Time.time; won = ThreeRules.Won(now); still = false; if (dropped >= 0) Knock(transform.position);
		}

		// (after TrophyModel's Update: the pieces are never seen all at once)
		void LateUpdate()
		{
			if (joint == null)
			{
				if (model == null || model.Shown == null) return; var skin = model.Shown[0] as SkinnedMeshRenderer; if (skin == null) return; Transform[] bones = skin.bones;
				joint = Enumerable.Range(0, 18).Select(i => bones.FirstOrDefault(b => b.name == (i < 9 ? "star" + i : "shell" + (i - 9)))).ToArray(); if (joint.Any(j => j == null)) { Debug.LogError("[CUSTOM ISLANDS] [three in a row] The board's model lacks a piece"); enabled = false; return; }
				rest = joint.Select(j => j.localPosition).ToArray(); still = false;
			}
			if (still) return; float t = Time.time - changed;
			for (int i = 0; i < 18; i++)
			{
				int s = i % 9; bool on = cells[s] == (i < 9 ? 'A' : 'B'); float up = 0f;
				if (on && s == dropped && t < Falls) { float k = 1f - t / Falls; up = High * k * k; }
				else if (on && won != null && t > 0.4f && t < Hops && Array.IndexOf(won, s) >= 0) up = 0.055f * Mathf.Abs(Mathf.Sin((t - 0.4f) * 7f - Array.IndexOf(won, s) * 0.7f));
				joint[i].localScale = on ? Vector3.one : Vector3.zero; joint[i].localPosition = rest[i] + new Vector3(0f, up, 0f);
			}
			still = t > (won != null ? Hops : Falls);
		}

		static FMODUnity.EventReference knock; static bool looked;
		/// <summary>Raft's own sound of a tic-tac-toe piece put down.</summary>
		internal static void Knock(Vector3 at)
		{
			try
			{
				if (!looked) { looked = true; Item_Base i = ItemManager.GetItemByName("Placeable_TicTacToe"); Block_TicTacToe b = i != null && i.settings_buildable != null ? i.settings_buildable.GetBlockPrefabs().OfType<Block_TicTacToe>().FirstOrDefault() : null; if (b != null) knock = b.er_dropPiece; }
				if (!knock.IsNull) FMODUnity.RuntimeManager.PlayOneShot(knock, at);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [three in a row] A piece's sound: " + e.Message); }
		}

		/// <summary>The board's block (ShopGoods): the pieces are put by this.</summary>
		internal static void Build(GameObject go) { if (go.GetComponent<ThreeBlock>() == null) go.AddComponent<ThreeBlock>(); }
	}

	/// <summary>A table or floor that takes Raft's small decorations takes the board, as the chessboard.</summary>
	[HarmonyPatch(typeof(SO_BlockQuadType), "AcceptsBlock")]
	static class ThreeSurfacePatch
	{
		static void Postfix(SO_BlockQuadType __instance, Item_Base __0, ref bool __result)
		{
			if (__result || !ShopGoods.OnTables(__0)) return;
			try { __result = ChessBoard.TakesLikes(__instance); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [three in a row] Surface check: " + e.Message); }
		}
	}
	/// <summary>It only lies flat.</summary>
	[HarmonyPatch(typeof(BlockQuad), "AcceptsBlock")]
	static class ThreeFlatPatch { static void Postfix(Item_Base __0, Vector3 __1, ref bool __result) { if (__result && __1.y < 0.7f && ShopGoods.OnTables(__0)) __result = false; } }
}
