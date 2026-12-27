using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The game window of two players at a chessboard (ChessGames): the board with this player's pieces at the bottom, whose turn it
	/// is, what was taken, and the buttons. A click on a piece shows its moves, a click on one of them makes it. It opens and closes
	/// as the host's game says (ChessGames.Mine); Esc and "Continue later" close it for both and the position is kept.
	/// </summary>
	public class ChessWindow : MonoBehaviour
	{
		const float Cell = 68f, Side = 8f * Cell, Left = 26f, Up = 66f, Column = Left + Side + 26f, Wide = 250f;
		static readonly Color LightCell = new Color(0.89f, 0.77f, 0.57f), DarkCell = new Color(0.59f, 0.39f, 0.24f);
		static readonly Color Moved = new Color(0.95f, 0.78f, 0.25f, 0.5f), Chosen = new Color(0.45f, 0.72f, 0.28f, 0.65f), Checked = new Color(0.9f, 0.2f, 0.15f, 0.6f);

		static ChessWindow instance;
		public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }
		/// <summary>The frame it closed in: the key that closed it does nothing else (ChessKeepsSeatPatch).</summary>
		public static int ClosedFrame { get; private set; }

		ChessGames.Table table; bool white; int drawn = -1, from = -1, madeThen = -1, choosing = -1; string idThen; float openedAt;
		readonly Image[] cells = new Image[64], marks = new Image[64], pieces = new Image[64];
		readonly Text[] files = new Text[8], ranks = new Text[8];
		Text title, them, me, state, asked; RectTransform tookThem, tookMe, choice; Button later, reset, again, yes, no;
		readonly Image[] choices = new Image[4];

		#region Pictures

		static readonly Dictionary<int, Sprite> pictures = new Dictionary<int, Sprite>();
		static Sprite dot, ring;

		/// <summary>The flat picture of a piece (ChessArt.Picture), made once.</summary>
		static Sprite PictureOf(int piece)
		{
			Sprite s;
			if (pictures.TryGetValue(piece, out s) && s != null) return s;
			return pictures[piece] = Make(ChessArt.Picture(Math.Abs(piece), piece > 0), ChessArt.PictureSize, "DI_Chess" + piece);
		}

		static Sprite Make(Color32[] px, int size, string name)
		{
			var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontUnloadUnusedAsset };
			t.SetPixels32(px); t.Apply(false);
			Sprite s = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
			s.hideFlags = HideFlags.DontUnloadUnusedAsset;
			return s;
		}

		/// <summary>Where a piece may go: a dot on an empty square, a ring round a piece it can take.</summary>
		static Sprite Disc(float inner, float outer)
		{
			const int N = 64;
			var px = new Color32[N * N];
			for (int y = 0; y < N; y++)
				for (int x = 0; x < N; x++)
				{
					float r = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
					px[y * N + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(outer - r) * Mathf.Clamp01(r - inner + 1f)));
				}
			return Make(px, N, "DI_ChessMark");
		}

		#endregion

		static void Build()
		{
			Canvas canvas = UIKit.CreateCanvas("CustomIslands_Chess", 505);
			DontDestroyOnLoad(canvas.gameObject);
			instance = canvas.gameObject.AddComponent<ChessWindow>();
			instance.Fill(canvas.transform);
			canvas.gameObject.SetActive(false);
		}

		static Text Line(RectTransform on, float y, float h, int size, Color color, string name)
		{
			Text t = UIKit.Label(on, "", size, color, TextAnchor.MiddleLeft, FontStyle.Normal, name);
			At(t.rectTransform, Column, y, Wide, h);
			return UIKit.Fit(t);
		}

		/// <summary>Puts a rect at a place counted from the panel's upper left corner.</summary>
		static void At(RectTransform r, float x, float y, float w, float h) { UIKit.Anchor(r, new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h)); }

		Button Press(RectTransform on, string label, float y, float x, float w, string what)
		{
			Button b = UIKit.Button(on, label, () => ChessGames.Do(what), null, w, 40f, 15);
			At((RectTransform)b.transform, Column + x, y, w, 40f);
			return b;
		}

		void Fill(Transform canvas)
		{
			if (dot == null) { dot = Disc(0f, 11f); ring = Disc(25f, 31f); }
			RectTransform panel = UIKit.Rect("Panel", canvas);
			UIKit.Surface(panel);
			UIKit.Anchor(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Column + Wide + 26f, Up + Side + 40f));
			title = UIKit.Label(panel, "Chess", 22, UIKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold, "Title");
			At(title.rectTransform, Left, 14f, Side, 40f);

			RectTransform edge = UIKit.Rect("Edge", panel);
			At(edge, Left - 6f, Up - 6f, Side + 12f, Side + 12f);
			UIKit.Background(edge.gameObject, new Color(0.23f, 0.13f, 0.06f), 4);
			RectTransform board = UIKit.Rect("Board", panel);
			At(board, Left, Up, Side, Side);
			var catcher = board.gameObject.AddComponent<Image>(); catcher.color = LightCell;
			board.gameObject.AddComponent<ChessClicks>().Clicked = p => Click(SquareAt(p));
			for (int s = 0; s < 64; s++)
			{
				cells[s] = Tile("Cell", board, s, 0f); cells[s].color = (((s & 7) + (s >> 3)) & 1) == 0 ? DarkCell : LightCell;
				marks[s] = Tile("Mark", cells[s].rectTransform, -1, 0f);
				pieces[s] = Tile("Piece", cells[s].rectTransform, -1, 3f);
			}
			for (int i = 0; i < 8; i++) { files[i] = Letter(board, i, true); ranks[i] = Letter(board, i, false); }

			them = Line(panel, Up, 30f, 17, UIKit.TextColor, "Them"); tookThem = Row(panel, Up + 32f);
			state = Line(panel, Up + 122f, 84f, 21, UIKit.Accent, "State");
			asked = Line(panel, Up + 212f, 60f, 15, UIKit.TextColor, "Asked");
			yes = Press(panel, "Yes", Up + 276f, 0f, Wide / 2f - 4f, "yes"); UIKit.Primary(yes);
			no = Press(panel, "No", Up + 276f, Wide / 2f + 4f, Wide / 2f - 4f, "no");
			again = Press(panel, "New game", Up + 276f, 0f, Wide, "new"); UIKit.Primary(again);
			later = Press(panel, "Continue later", Up + 326f, 0f, Wide, "later");
			reset = Press(panel, "Reset", Up + 372f, 0f, Wide, "reset"); UIKit.DangerButton(reset);
			tookMe = Row(panel, Up + Side - 84f); me = Line(panel, Up + Side - 30f, 30f, 17, UIKit.TextColor, "Me");

			// (what a pawn on the last row becomes: four pictures over the board)
			choice = UIKit.Rect("Choice", panel);
			At(choice, Left + Side / 2f - 2f * Cell - 14f, Up + Side / 2f - Cell / 2f - 34f, 4f * Cell + 28f, Cell + 62f);
			UIKit.Surface(choice);
			Text what = UIKit.Label(choice, "Your pawn becomes", 15, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Normal, "What");
			At(what.rectTransform, 0f, 8f, 4f * Cell + 28f, 26f);
			for (int i = 0; i < 4; i++)
			{
				int kind = ChessRules.Queen - i;
				RectTransform r = UIKit.Rect("Becomes" + kind, choice);
				At(r, 14f + i * Cell, 42f, Cell, Cell);
				r.gameObject.AddComponent<Image>().color = (i & 1) == 0 ? LightCell : DarkCell;
				r.gameObject.AddComponent<ChessClicks>().Clicked = p => Become(kind);
				choices[i] = Tile("Piece", r, -1, 3f);
			}
			choice.gameObject.SetActive(false);
		}

		static Image Tile(string name, RectTransform on, int square, float inset)
		{
			RectTransform r = UIKit.Rect(name, on);
			if (square < 0) UIKit.Stretch(r, inset, inset, inset, inset);
			var i = r.gameObject.AddComponent<Image>();
			i.raycastTarget = false;
			return i;
		}

		static Text Letter(RectTransform board, int i, bool file)
		{
			Text t = UIKit.Label(board, "", 11, UIKit.TextColor, file ? TextAnchor.LowerRight : TextAnchor.UpperLeft, FontStyle.Normal, file ? "File" : "Rank");
			if (file) At(t.rectTransform, i * Cell, 7f * Cell, Cell - 3f, Cell - 1f); else At(t.rectTransform, 3f, i * Cell + 1f, Cell, Cell);
			return t;
		}

		static RectTransform Row(RectTransform panel, float y)
		{
			RectTransform r = UIKit.Rect("Took", panel);
			At(r, Column, y, Wide, 52f);
			for (int i = 0; i < 16; i++) { Image p = Tile("Took" + i, r, 0, 0f); At(p.rectTransform, (i % 8) * 30f, (i / 8) * 26f, 28f, 28f); }
			return r;
		}

		/// <summary>Opens the window on this game, or draws it again when something changed.</summary>
		internal static void Show(ChessGames.Table t, bool asWhite)
		{
			if (instance == null) Build();
			instance.table = t; instance.white = asWhite;
			if (!instance.gameObject.activeSelf)
			{
				instance.from = instance.choosing = -1; instance.drawn = -1; instance.openedAt = Time.unscaledTime;
				instance.gameObject.SetActive(true);
				ModCursor.Take(instance);
			}
			if (instance.drawn != ChessGames.Version) instance.Draw();
		}

		public static void Close()
		{
			if (!IsOpen) return;
			instance.gameObject.SetActive(false);
			ClosedFrame = Time.frameCount;
			ModCursor.Give(instance);
		}

		void Update()
		{
			if (Time.unscaledTime - openedAt < 0.2f) return;
			if (EscKey.Down(this)) ChessGames.Do("later");
		}

		#region Clicks

		int SquareAt(Vector2 p)
		{
			int x = Mathf.Clamp((int)(p.x / Cell), 0, 7), y = Mathf.Clamp((int)(p.y / Cell), 0, 7);
			return white ? y * 8 + x : (7 - y) * 8 + 7 - x;
		}

		bool MyTurn { get { return table != null && table.Play.End == ChessEnd.None && table.Play.WhiteToMove == white; } }

		void Click(int square)
		{
			if (choosing >= 0) { choosing = -1; from = -1; Draw(); return; }
			if (!MyTurn) return;
			int p = table.Play.Now.Board[square];
			List<ChessMove> to = table.Play.Legal.Where(m => m.From == from && m.To == square).ToList();
			if (from >= 0 && to.Count == 1) { from = -1; ChessGames.Do("move", to[0]); return; }
			if (from >= 0 && to.Count > 1) { choosing = square; Draw(); return; }
			from = p != 0 && p > 0 == white && square != from ? square : -1;
			Draw();
		}

		void Become(int kind)
		{
			if (choosing < 0 || !MyTurn) return;
			var m = new ChessMove(from, choosing, kind);
			from = choosing = -1;
			ChessGames.Do("move", m);
		}

		/// <summary>Tests: a click on a square, or on what a pawn becomes.</summary>
		internal static void Press(string square) { if (IsOpen) instance.Click(ChessRules.SquareOf(square)); }
		internal static void Choose(int kind) { if (IsOpen) instance.Become(kind); }
		internal static string Says { get { return IsOpen ? instance.state.text : ""; } }
		internal static string Asked { get { return IsOpen ? instance.asked.text : ""; } }
		internal static bool PlaysWhite { get { return IsOpen && instance.white; } }
		internal static bool Choosing { get { return IsOpen && instance.choosing >= 0; } }
		/// <summary>Tests: how many squares are marked as a way to go.</summary>
		internal static int Marked { get { return IsOpen ? instance.marks.Count(m => m.enabled && (m.sprite == dot || m.sprite == ring)) : 0; } }

		#endregion

		static string Name(ulong id)
		{
			string n = id != 0 ? PrivateStorage.NameOf(id) : "";
			return string.IsNullOrEmpty(n) || n == "another player" ? "The other player" : n.Replace("<", "").Replace(">", "").Trim();
		}

		void Draw()
		{
			drawn = ChessGames.Version;
			ChessGame g = table.Play; ChessRules now = g.Now;
			if (idThen != table.Id || madeThen != g.Moves.Count) { from = choosing = -1; idThen = table.Id; madeThen = g.Moves.Count; }
			ChessMove last = g.Moves.Count > 0 ? g.Moves[g.Moves.Count - 1] : new ChessMove(-1, -1);
			int check = now.InCheck ? now.KingSquare(now.WhiteToMove) : -1;
			var ways = new HashSet<int>(from >= 0 && MyTurn ? g.Legal.Where(m => m.From == from).Select(m => m.To) : new int[0]);
			for (int s = 0; s < 64; s++)
			{
				int x = white ? s & 7 : 7 - (s & 7), y = white ? 7 - (s >> 3) : s >> 3;
				At(cells[s].rectTransform, x * Cell, y * Cell, Cell, Cell);
				int p = now.Board[s];
				pieces[s].enabled = p != 0;
				if (p != 0) pieces[s].sprite = PictureOf(p);
				Image k = marks[s];
				k.sprite = ways.Contains(s) ? (p != 0 ? ring : dot) : null;
				k.color = k.sprite != null ? new Color(0.2f, 0.45f, 0.12f, 0.75f) : s == from ? Chosen : s == check ? Checked : Moved;
				k.enabled = k.sprite != null || s == from || s == check || s == last.From || s == last.To;
			}
			for (int i = 0; i < 8; i++)
			{
				// (the letters under the board's lowest row and the numbers down its left side)
				files[i].text = ((char)('a' + (white ? i : 7 - i))).ToString(); files[i].color = (i & 1) == 0 ? LightCell : DarkCell;
				ranks[i].text = (white ? 8 - i : i + 1).ToString(); ranks[i].color = (i & 1) == 0 ? DarkCell : LightCell;
			}

			string other = Name(white ? table.BlackId : table.WhiteId);
			them.text = other + (white ? "  (black)" : "  (white)"); me.text = "You" + (white ? "  (white)" : "  (black)");
			Took(tookThem, g, white); Took(tookMe, g, !white);
			bool over = g.End != ChessEnd.None, asker = table.Ask == (white ? ChessGames.Asks.White : ChessGames.Asks.Black), askedMe = table.Ask == (white ? ChessGames.Asks.Black : ChessGames.Asks.White);
			state.text = StateOf(g, other);
			asked.text = askedMe ? other + " wants to start the game over. All right?" : asker ? "Waiting for " + other + " to agree..." :
				table.Ask == (white ? ChessGames.Asks.WhiteRefused : ChessGames.Asks.BlackRefused) ? other + " would rather play on." : "";
			yes.gameObject.SetActive(askedMe); no.gameObject.SetActive(askedMe);
			again.gameObject.SetActive(over);
			reset.gameObject.SetActive(!over); reset.interactable = g.Moves.Count > 0 && !asker && !askedMe;
			choice.gameObject.SetActive(choosing >= 0);
			if (choosing >= 0) for (int i = 0; i < 4; i++) choices[i].sprite = PictureOf((ChessRules.Queen - i) * (white ? 1 : -1));
		}

		string StateOf(ChessGame g, string other)
		{
			switch (g.End)
			{
				case ChessEnd.Mate: return g.WhiteWon == white ? "Checkmate! You win." : "Checkmate. " + other + " wins.";
				case ChessEnd.Stalemate: return "A draw: " + (MyColourToMove(g) ? "you have" : other + " has") + " no move left.";
				case ChessEnd.Threefold: return "A draw: the same position for the third time.";
				case ChessEnd.FiftyMoves: return "A draw: fifty moves without a capture or a pawn move.";
				case ChessEnd.Material: return "A draw: too few pieces left for a checkmate.";
			}
			string turn = MyColourToMove(g) ? "Your turn" : other + "'s turn";
			return g.Now.InCheck ? "Check! " + turn : turn;
		}
		bool MyColourToMove(ChessGame g) { return g.WhiteToMove == white; }

		/// <summary>The pieces one side has lost, the strongest first.</summary>
		static void Took(RectTransform row, ChessGame g, bool lostByWhite)
		{
			List<int> lost = g.Taken.Where(p => p > 0 == lostByWhite).OrderByDescending(p => Math.Abs(p)).ToList();
			for (int i = 0; i < row.childCount; i++)
			{
				Image m = row.GetChild(i).GetComponent<Image>();
				m.enabled = i < lost.Count;
				if (m.enabled) m.sprite = PictureOf(lost[i]);
			}
		}
	}

	/// <summary>Tells where in its rect it was clicked: from the lower left corner, in the canvas's own units.</summary>
	public sealed class ChessClicks : MonoBehaviour, IPointerDownHandler
	{
		public Action<Vector2> Clicked;
		public void OnPointerDown(PointerEventData e)
		{
			Vector2 p; var r = (RectTransform)transform;
			if (e.button != PointerEventData.InputButton.Left || Clicked == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out p)) return;
			Clicked(p - r.rect.min);
		}
	}

	/// <summary>The line of help for a player who sits at a chessboard without the window open: no mouse, no keys, but a click goes on with a waiting game.</summary>
	public sealed class ChessHint : MonoBehaviour
	{
		static ChessHint instance;
		Text text; bool resumes;
		/// <summary>What it says now ("" = nothing).</summary>
		public static string Says { get { return instance != null && instance.gameObject.activeSelf ? instance.text.text : ""; } }

		/// <summary>Shows a line (null: none). resumes: a click opens the game again.</summary>
		internal static void Say(string what, bool resumes)
		{
			if (what == null) { if (instance != null && instance.gameObject.activeSelf) instance.gameObject.SetActive(false); return; }
			if (instance == null)
			{
				Canvas canvas = UIKit.CreateCanvas("CustomIslands_ChessHint", 90);
				DontDestroyOnLoad(canvas.gameObject);
				instance = canvas.gameObject.AddComponent<ChessHint>();
				RectTransform r = UIKit.Rect("Panel", canvas.transform);
				UIKit.Surface(r);
				UIKit.Anchor(r, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(520f, 38f));
				foreach (Graphic g in r.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
				instance.text = UIKit.Label(r, "", 15, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Normal, "Text");
				UIKit.Stretch(instance.text.rectTransform, 12, 12, 2, 2);
				UIKit.Fit(instance.text);
			}
			instance.resumes = resumes;
			if (instance.text.text != what) instance.text.text = what;
			if (!instance.gameObject.activeSelf) instance.gameObject.SetActive(true);
		}

		void Update()
		{
			if (resumes && Input.GetMouseButtonDown(0) && CanvasHelper.ActiveMenu == MenuType.None && ModCursor.Holders == 0 && Time.frameCount > ChessWindow.ClosedFrame + 1) ChessGames.Do("open");
		}
	}
}
