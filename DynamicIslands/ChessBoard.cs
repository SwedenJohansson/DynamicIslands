using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The chessboard (user 2026-12-27): an item of Raft's normal crafting menu, there from the start in every world with the mod,
	/// whatever its settings. Made and saved as the extra upgrades are (ExtraUpgrades.Make) from Raft's tic-tac-toe, which lies on
	/// tables and floors too: its colliders and its block, without its buttons and model. Own model: ChessArt.
	/// The games played on it: ChessGames (who sits where, the host's side, messages, saving) and ChessWindow.
	/// Item index 29520, fixed for ever (29500-29519 are the trophies', 29540-29589 the monster gear's, 29590-29599 the cave decorations', 29600 on for clashes).
	/// </summary>
	public static class ChessBoard
	{
		public const int Index = 29520;
		public const string Name = "DI_ChessBoard", BaseName = "Placeable_TicTacToe", ModelName = "DI_ChessModel", TurnName = "DI_ChessTurn";
		public const string Cost = "Plank 20, Scrap 5, Plastic 5, Stone 5";
		/// <summary>Raft's small table decorations: a surface that takes one of them takes the board too, if it lies flat.</summary>
		static readonly string[] Likes = { "Placeable_Candlestick", "Placeable_Candelabra", "Placeable_GlassCandle" };

		static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [chess] " + msg); }

		static List<Upgrade> items;
		/// <summary>The one item, as ExtraUpgrades.Everything wants it (Gear: never at the upgrade table).</summary>
		public static List<Upgrade> Items
		{
			get
			{
				return items ?? (items = new List<Upgrade>
				{
					new Upgrade { Index = Index, Name = Name, BaseName = BaseName, Display = "Chessboard", Tint = Color.white, ShineColor = Color.white, Gear = true, Plain = true, Icon = "ItemChessBoard",
						CostFactor = 0, OwnCost = Cost, PrefabSetup = Build, Finish = Finish,
						Description = "Put it on a table with two chairs at it. When two players sit down, the game of chess opens. Whoever sat down first plays white." }
				});
			}
		}
		public static Item_Base Item { get { return items != null ? items[0].Item : null; } }
		public static bool Is(Item_Base item) { return item != null && ((items != null && ReferenceEquals(item, items[0].Item)) || (item.UniqueName == "DI_PearlChessBoard" && ReferenceEquals(item, RareOres.Item("DI_PearlChessBoard")))); }

		/// <summary>In the crafting menu's decorations (where Raft's chairs and tables are), known from the start: never at a research
		/// table. It takes no paint.</summary>
		static void Finish(Item_Base item)
		{
			Traverse r = Traverse.Create(item.settings_recipe);
			r.Field("craftingCategory").SetValue(CraftingCategory.Decorations);
			r.Field("subCategory").SetValue("");
			r.Field("subCatergoryOrder").SetValue(0);
			r.Field("learnedFromBeginning").SetValue(true);
			r.Field("learnedViaBlueprint").SetValue(false);
			r.Field("amountToCraft").SetValue(1);
			item.settings_recipe.Learned = true;
			if (item.settings_buildable != null) Traverse.Create(item.settings_buildable).Field("primaryPaintAxis").SetValue(Axis.None);
		}

		#region The model

		/// <summary>The block prefab: the tic-tac-toe's buttons and model away, the board in their place.</summary>
		static void Build(GameObject go)
		{
			Renderer like = go.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r is MeshRenderer);
			int layer = like != null ? like.gameObject.layer : go.layer;
			var shadows = like != null ? like.shadowCastingMode : UnityEngine.Rendering.ShadowCastingMode.On;
			bool gets = like == null || like.receiveShadows; uint mask = like != null ? like.renderingLayerMask : 1u;
			foreach (InteractableButton_Networked_TicTacToe b in go.GetComponentsInChildren<InteractableButton_Networked_TicTacToe>(true))
			{
				if (b == null) continue;
				GameObject o = b.gameObject;
				bool more = o == go || o.GetComponentInChildren<Block>(true) != null || o.GetComponentInChildren<AdvancedCollision>(true) != null || o.GetComponentInChildren<TicTacToe>(true) != null || o.GetComponentInChildren<BlockQuad>(true) != null;
				if (more) UnityEngine.Object.DestroyImmediate(b); else UnityEngine.Object.DestroyImmediate(o);
			}
			foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true).ToArray())
			{
				MeshFilter f = r.GetComponent<MeshFilter>();
				UnityEngine.Object.DestroyImmediate(r);
				if (f != null) UnityEngine.Object.DestroyImmediate(f);
			}
			Block block = go.GetComponent<Block>();
			if (block != null)
			{
				if (block.onoffColliders != null) block.onoffColliders = block.onoffColliders.Where(c => c != null).ToArray();
				if (block.blockColliders != null) block.blockColliders = block.blockColliders.Where(c => c != null).ToArray();
			}

			var made = new List<Renderer>();
			Func<string, string, Transform, MeshFilter> part = (name, spec, on) =>
			{
				Material[] mats;
				var o = new GameObject(name) { layer = layer };
				o.transform.SetParent(on, false);
				MeshFilter f = o.AddComponent<MeshFilter>();
				f.sharedMesh = UpgradeParts.MeshOf(spec, out mats);
				var r = o.AddComponent<MeshRenderer>();
				r.sharedMaterials = mats; r.shadowCastingMode = shadows; r.receiveShadows = gets; r.renderingLayerMask = mask;
				made.Add(r);
				return f;
			};
			Transform model = new GameObject(ModelName) { layer = layer }.transform;
			model.SetParent(go.transform, false);
			Vector3 s = go.transform.localScale;
			if (s.x != 0f && s.y != 0f && s.z != 0f) model.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
			part("Frame", ChessArt.Frame(), model);
			Transform turn = new GameObject(TurnName) { layer = layer }.transform;
			turn.SetParent(model, false);
			part("Field", ChessArt.Field(), turn);
			// (sixteen pieces of each wood, whatever they are at the moment: a position only sets their shape and place)
			var start = new ChessRules();
			int w = 0, d = 0;
			for (int q = 0; q < 64; q++)
			{
				int p = start.Board[q];
				if (p == 0) continue;
				Transform t = part(p > 0 ? "W" + w++ : "B" + d++, ChessArt.Piece(Math.Abs(p), p > 0), turn).transform;
				t.localPosition = ChessArt.Place(q);
				if (p < 0) t.localRotation = Quaternion.Euler(0f, 180f, 0f);
			}
			LODGroup lod = go.GetComponentInChildren<LODGroup>(true);
			if (lod != null)
			{
				LOD[] l = lod.GetLODs();
				for (int i = 0; i < l.Length; i++) l[i].renderers = made.ToArray();
				lod.SetLODs(l);
			}
			if (go.GetComponent<ChessBoardBlock>() == null) go.AddComponent<ChessBoardBlock>();
		}

		/// <summary>The same board in pearl (RareOres): the pieces of mother-of-pearl and black pearl, the squares paler and darker. A piece's place in the list keeps
		/// its material whatever shape a position gives it, so only the materials differ.</summary>
		internal static void BuildPearl(GameObject go)
		{
			Build(go);
			Material light = Paint(ChessArt.PearlLight), dark = Paint(ChessArt.PearlDark), sand = Paint(ChessArt.PearlSand), slate = Paint(ChessArt.PearlSlate), rim = Paint(ChessArt.PearlRim);
			foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
			{
				Material[] m = r.sharedMaterials; bool w = r.name.Length > 1 && r.name[0] == 'W' && char.IsDigit(r.name[1]), b = r.name.Length > 1 && r.name[0] == 'B' && char.IsDigit(r.name[1]);
				if (m.Length == 0) continue;
				if (w || b) for (int i = 0; i < m.Length; i++) m[i] = (i == 0) == w ? light : dark;
				else if (r.name == "Field") { m[0] = slate; if (m.Length > 1) m[1] = sand; }
				else if (r.name == "Frame") m[0] = rim;
				else continue;
				r.sharedMaterials = m;
			}
		}
		static Material Paint(string look) { Material[] m; UpgradeParts.MeshOf("box 0,0,0 0.01,0.01,0.01 m=" + look, out m); return m[0]; }

		internal static Mesh PieceMesh(int kind, bool white) { Material[] mats; return UpgradeParts.MeshOf(ChessArt.Piece(kind, white), out mats); }

		#endregion

		/// <summary>Whether a surface that doesn't know the tic-tac-toe takes the board because it takes Raft's small table decorations.</summary>
		internal static bool TakesLikes(SO_BlockQuadType surface)
		{
			foreach (string n in Likes)
			{
				Item_Base like = ItemManager.GetItemByName(n);
				if (like != null && surface.AcceptsBlock(like)) return true;
			}
			return false;
		}
	}

	/// <summary>A chessboard in the world: shows a position with its 32 pieces. Nothing runs while no move is made.</summary>
	public sealed class ChessBoardBlock : MonoBehaviour
	{
		/// <summary>The boards there are (the see-through one while placing too: Ready says which count).</summary>
		public static readonly List<ChessBoardBlock> All = new List<ChessBoardBlock>();

		public Block Block { get; private set; }
		public bool Ready { get { return this != null && Block != null && Block.hasBeenPlaced && Block.ObjectIndex != 0; } }
		public uint ObjectIndex { get { return Block != null ? Block.ObjectIndex : 0; } }
		/// <summary>Which state of the games it shows (ChessGames.Version), which game, and how many moves of it.</summary>
		internal int Shown = -1, Moves; internal string Game = ""; internal ChessGame Showing;

		Transform turn;
		readonly List<MeshFilter> white = new List<MeshFilter>(), black = new List<MeshFilter>();

		void Awake() { Find(); }
		void OnEnable() { if (!All.Contains(this)) All.Add(this); }
		void OnDisable() { All.Remove(this); }

		void Find()
		{
			if (turn != null) return;
			Block = GetComponent<Block>();
			turn = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ChessBoard.TurnName);
			if (turn == null) return;
			foreach (MeshFilter f in turn.GetComponentsInChildren<MeshFilter>(true))
				if (f.name.Length > 1 && char.IsDigit(f.name[1])) (f.name[0] == 'W' ? white : black).Add(f);
		}

		/// <summary>The quarter turn (degrees) that brings white's side of the field nearest to a seat, given in the board's own space.</summary>
		public static float QuarterFor(Vector3 seat) { return Mathf.Round(Mathf.Atan2(-seat.x, -seat.z) * Mathf.Rad2Deg / 90f) * 90f; }

		/// <summary>Puts the pieces as they stand in this position.</summary>
		public void Show(ChessRules at, float quarter)
		{
			Find();
			if (turn == null) return;
			turn.localRotation = Quaternion.Euler(0f, quarter, 0f);
			int w = 0, b = 0;
			for (int s = 0; s < 64; s++)
			{
				int p = at.Board[s];
				if (p == 0) continue;
				List<MeshFilter> of = p > 0 ? white : black;
				int n = p > 0 ? w++ : b++;
				if (n >= of.Count) continue;
				of[n].sharedMesh = ChessBoard.PieceMesh(Math.Abs(p), p > 0);
				of[n].transform.localPosition = ChessArt.Place(s);
				if (!of[n].gameObject.activeSelf) of[n].gameObject.SetActive(true);
			}
			for (; w < white.Count; w++) white[w].gameObject.SetActive(false);
			for (; b < black.Count; b++) black[b].gameObject.SetActive(false);
		}

		/// <summary>Raft's own sound of a tic-tac-toe piece put down.</summary>
		internal void Knock()
		{
			try
			{
				var t = Block as Block_TicTacToe;
				if (t != null && !t.er_dropPiece.IsNull) FMODUnity.RuntimeManager.PlayOneShot(t.er_dropPiece, transform.position);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [chess] A piece's sound: " + e.Message); }
		}
	}

	/// <summary>A table or floor that takes Raft's small decorations takes the board (it already takes it wherever it takes the tic-tac-toe: UpgradeQuadAcceptsPatch).</summary>
	[HarmonyPatch(typeof(SO_BlockQuadType), "AcceptsBlock")]
	static class ChessSurfacePatch
	{
		static void Postfix(SO_BlockQuadType __instance, Item_Base __0, ref bool __result)
		{
			if (__result || !ChessBoard.Is(__0)) return;
			try { __result = ChessBoard.TakesLikes(__instance); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [chess] Surface check: " + e.Message); }
		}
	}

	/// <summary>The board only lies flat: never on a wall or under a ceiling.</summary>
	[HarmonyPatch(typeof(BlockQuad), "AcceptsBlock")]
	static class ChessFlatPatch
	{
		static void Postfix(Item_Base __0, Vector3 __1, ref bool __result) { if (__result && __1.y < 0.7f && ChessBoard.Is(__0)) __result = false; }
	}
}
