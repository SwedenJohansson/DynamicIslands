using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The game window at a board of three in a row (ThreeGames): the board as this player sits at it, whose turn it is, the score of these two, and the
	/// buttons. It opens and closes as the host's game says (ThreeGames.Mine); Esc and "Continue later" close it and the game is kept.
	/// </summary>
	public class ThreeWindow : MonoBehaviour
	{
		const float Cell = 150f, Side = 3f * Cell, Left = 26f, Up = 66f, Column = Left + Side + 26f, Wide = 260f;
		static readonly Color Wood = new Color(0.55f, 0.37f, 0.22f), Wood2 = new Color(0.50f, 0.33f, 0.19f), Rope = new Color(0.80f, 0.69f, 0.47f), Won = new Color(0.98f, 0.80f, 0.28f, 0.55f), Last = new Color(1f, 1f, 1f, 0.12f);

		static ThreeWindow instance;
		public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }
		/// <summary>The frame it closed in: the key that closed it does nothing else (ThreeKeepsSeatPatch).</summary>
		public static int ClosedFrame { get; private set; }

		ThreeGames.Match match; bool asB; float quarter; int drawn = -1; string cellsThen = ThreeRules.Empty, idThen = ""; float openedAt; int newest = -1; float newAt;
		readonly Image[] marks = new Image[9], pieces = new Image[9]; readonly Image[] signs = new Image[2];
		Text title, them, me, state, asked, score; Button later, reset, again, yes, no;

		static Sprite star, shell;
		static Sprite PictureOf(bool b) { Sprite s = b ? shell : star; if (s != null) return s; s = MonsterGearParts.Icon(b ? "ShopThreeShell" : "ShopThreeStar", 100f, true); if (b) shell = s; else star = s; return s; }

		static void Build()
		{
			Canvas canvas = UIKit.CreateCanvas("CustomIslands_Three", 505); DontDestroyOnLoad(canvas.gameObject);
			instance = canvas.gameObject.AddComponent<ThreeWindow>(); instance.Fill(canvas.transform); canvas.gameObject.SetActive(false);
		}

		/// <summary>Puts a rect at a place counted from the panel's upper left corner.</summary>
		static void At(RectTransform r, float x, float y, float w, float h) { UIKit.Anchor(r, new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h)); }
		static Text Line(RectTransform on, float x, float y, float w, float h, int size, Color color, string name) { Text t = UIKit.Label(on, "", size, color, TextAnchor.MiddleLeft, FontStyle.Normal, name); At(t.rectTransform, x, y, w, h); return UIKit.Fit(t); }
		static Button Press(RectTransform on, string label, float y, float x, float w, string what) { Button b = UIKit.Button(on, label, () => ThreeGames.Do(what), null, w, 40f, 15); At((RectTransform)b.transform, Column + x, y, w, 40f); return b; }
		static Image Tile(string name, RectTransform on, float inset) { RectTransform r = UIKit.Rect(name, on); UIKit.Stretch(r, inset, inset, inset, inset); var i = r.gameObject.AddComponent<Image>(); i.raycastTarget = false; return i; }
		static void Bar(RectTransform on, float x, float y, float w, float h, Color c) { RectTransform r = UIKit.Rect("Rope", on); At(r, x, y, w, h); var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; }

		void Fill(Transform canvas)
		{
			RectTransform panel = UIKit.Rect("Panel", canvas); UIKit.Surface(panel); UIKit.Anchor(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Column + Wide + 26f, Up + Side + 40f));
			title = UIKit.Label(panel, "Three in a row", 22, UIKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold, "Title"); At(title.rectTransform, Left, 14f, Side, 40f);
			RectTransform edge = UIKit.Rect("Edge", panel); At(edge, Left - 6f, Up - 6f, Side + 12f, Side + 12f); UIKit.Background(edge.gameObject, new Color(0.23f, 0.13f, 0.06f), 4);
			RectTransform board = UIKit.Rect("Board", panel); At(board, Left, Up, Side, Side); var catcher = board.gameObject.AddComponent<Image>(); catcher.color = Wood; board.gameObject.AddComponent<ChessClicks>().Clicked = p => Click(SquareAt((int)(p.x / Cell), (int)(p.y / Cell)));
			// (four planks, their gaps, and the ropes over them)
			for (int i = 0; i < 4; i++) { if ((i & 1) == 1) Bar(board, i * Side / 4f, 0f, Side / 4f, Side, Wood2); if (i > 0) Bar(board, i * Side / 4f - 1f, 0f, 2f, Side, new Color(0.20f, 0.12f, 0.06f, 0.45f)); }
			for (int i = 1; i < 3; i++) { Bar(board, i * Cell - 3f, 6f, 8f, Side - 8f, new Color(0f, 0f, 0f, 0.35f)); Bar(board, 6f, i * Cell - 3f, Side - 8f, 8f, new Color(0f, 0f, 0f, 0.35f)); Bar(board, i * Cell - 4f, 4f, 8f, Side - 8f, Rope); Bar(board, 4f, i * Cell - 4f, Side - 8f, 8f, Rope); }
			for (int i = 0; i < 9; i++) { RectTransform c = UIKit.Rect("Cell", board); At(c, i % 3 * Cell, i / 3 * Cell, Cell, Cell); marks[i] = Tile("Mark", c, 7f); pieces[i] = Tile("Piece", c, 10f); }
			for (int i = 0; i < 2; i++) { RectTransform r = UIKit.Rect("Sign", panel); At(r, Column, i == 0 ? Up : Up + Side - 40f, 40f, 40f); signs[i] = r.gameObject.AddComponent<Image>(); signs[i].raycastTarget = false; }
			them = Line(panel, Column + 48f, Up, Wide - 48f, 40f, 17, UIKit.TextColor, "Them"); me = Line(panel, Column + 48f, Up + Side - 40f, Wide - 48f, 40f, 17, UIKit.TextColor, "Me");
			state = Line(panel, Column, Up + 50f, Wide, 62f, 21, UIKit.Accent, "State"); score = Line(panel, Column, Up + 114f, Wide, 28f, 15, UIKit.TextColor, "Score"); asked = Line(panel, Column, Up + 146f, Wide, 56f, 15, UIKit.TextColor, "Asked");
			yes = Press(panel, "Yes", Up + 208f, 0f, Wide / 2f - 4f, "yes"); UIKit.Primary(yes); no = Press(panel, "No", Up + 208f, Wide / 2f + 4f, Wide / 2f - 4f, "no"); again = Press(panel, "Another round", Up + 208f, 0f, Wide, "new"); UIKit.Primary(again);
			later = Press(panel, "Continue later", Up + 262f, 0f, Wide, "later"); reset = Press(panel, "Reset", Up + 310f, 0f, Wide, "reset"); UIKit.DangerButton(reset);
		}

		/// <summary>Opens the window on this game, or draws it again when something changed. quarter: how the player sits at the board (ChessBoardBlock.QuarterFor).</summary>
		internal static void Show(ThreeGames.Match m, bool asB, float quarter)
		{
			if (instance == null) Build(); instance.match = m; instance.asB = asB;
			if (!instance.gameObject.activeSelf) { instance.drawn = -1; instance.newest = -1; instance.cellsThen = m.Cells; instance.openedAt = Time.unscaledTime; instance.gameObject.SetActive(true); ModCursor.Take(instance); }
			if (instance.quarter != quarter) { instance.quarter = quarter; instance.drawn = -1; } if (instance.drawn != ThreeGames.Version) instance.Draw();
		}

		public static void Close() { if (!IsOpen) return; instance.gameObject.SetActive(false); ClosedFrame = Time.frameCount; ModCursor.Give(instance); }

		void Update()
		{
			if (newest >= 0) { float k = Mathf.Clamp01((Time.unscaledTime - newAt) / 0.16f), s = 1.35f - 0.35f * k * (2f - k); pieces[newest].rectTransform.localScale = new Vector3(s, s, 1f); if (k >= 1f) newest = -1; }
			if (Time.unscaledTime - openedAt >= 0.2f && EscKey.Down(this)) ThreeGames.Do("later");
		}

		/// <summary>The board's square at a place in the window (column from the left, row from below), as the player sits.</summary>
		int SquareAt(int col, int row) { col = Mathf.Clamp(col, 0, 2) - 1; row = Mathf.Clamp(row, 0, 2) - 1; float a = quarter * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a); int x = Mathf.RoundToInt(col * c + row * s), z = Mathf.RoundToInt(-col * s + row * c); return (1 - z) * 3 + x + 1; }

		bool MyTurn { get { return match != null && !match.Over && match.BMoves == asB; } }
		void Click(int square) { if (MyTurn && match.Cells[square] == '.') ThreeGames.Do("move", square); }

		/// <summary>Tests: a click on a place in the window (0-8, row by row from above), what it says, and where a square is seen.</summary>
		internal static void Press(int place) { if (IsOpen) instance.Click(instance.SquareAt(place % 3, 2 - place / 3)); }
		internal static string Says { get { return IsOpen ? instance.state.text : ""; } } internal static string Score { get { return IsOpen ? instance.score.text : ""; } } internal static string Asked { get { return IsOpen ? instance.asked.text : ""; } }
		internal static int PlaceOf(int square) { return IsOpen ? Enumerable.Range(0, 9).First(p => instance.SquareAt(p % 3, 2 - p / 3) == square) : -1; }

		static string Name(ulong id)
		{
			if (id == 0) return ThreeGames.Gull; string n = PrivateStorage.NameOf(id); return string.IsNullOrEmpty(n) || n == "another player" ? "The other player" : n.Replace("<", "").Replace(">", "").Trim();
		}

		void Draw()
		{
			drawn = ThreeGames.Version; string now = match.Cells; int[] won = ThreeRules.Won(now); if (idThen != match.Id) { idThen = match.Id; cellsThen = now; newest = -1; }
			for (int p = 0; p < 9; p++)
			{
				int s = SquareAt(p % 3, 2 - p / 3); bool lies = now[s] != '.', fresh = lies && cellsThen[s] == '.'; pieces[p].enabled = lies; if (lies) pieces[p].sprite = PictureOf(now[s] == 'B');
				if (fresh) { if (newest >= 0) pieces[newest].rectTransform.localScale = Vector3.one; newest = p; newAt = Time.unscaledTime; } else if (p != newest) pieces[p].rectTransform.localScale = Vector3.one;
				bool mine = won != null && Array.IndexOf(won, s) >= 0; marks[p].enabled = mine || fresh; marks[p].color = mine ? Won : Last;
			}
			cellsThen = now; string other = Name(asB ? match.A : match.B); signs[0].sprite = PictureOf(!asB); signs[1].sprite = PictureOf(asB); them.text = other; me.text = "You";
			bool over = match.Over, asker = match.Ask == (asB ? ThreeGames.Asks.B : ThreeGames.Asks.A), askedMe = match.Ask == (asB ? ThreeGames.Asks.A : ThreeGames.Asks.B);
			state.text = won != null ? (now[won[0]] == 'B') == asB ? "Three in a row! You win." : "Three in a row. " + other + " wins." : over ? "Nobody wins this one." : MyTurn ? "Your turn" : match.Alone ? other + " is thinking..." : other + "'s turn";
			int m = asB ? match.WinsB : match.WinsA, t = asB ? match.WinsA : match.WinsB; score.text = "You " + m + "   " + (match.Alone ? "Gull" : "They") + " " + t + "   Draws " + match.Draws;
			asked.text = askedMe ? other + " wants to start this round over. All right?" : asker ? "Waiting for " + other + " to agree..." : match.Ask == (asB ? ThreeGames.Asks.BRefused : ThreeGames.Asks.ARefused) ? other + " would rather play on." : "";
			yes.gameObject.SetActive(askedMe); no.gameObject.SetActive(askedMe); again.gameObject.SetActive(over); reset.gameObject.SetActive(!over); reset.interactable = ThreeRules.Made(now) > 0 && !asker && !askedMe;
		}
	}

	/// <summary>The line of help for a player who sits at a board without the window open; a click opens it.</summary>
	public sealed class ThreeHint : MonoBehaviour
	{
		static ThreeHint instance; Text text; bool opens;
		/// <summary>What it says now ("" = nothing).</summary>
		public static string Says { get { return instance != null && instance.gameObject.activeSelf ? instance.text.text : ""; } }

		internal static void Say(string what, bool opens)
		{
			if (what == null) { if (instance != null && instance.gameObject.activeSelf) instance.gameObject.SetActive(false); return; }
			if (instance == null)
			{
				Canvas canvas = UIKit.CreateCanvas("CustomIslands_ThreeHint", 90); DontDestroyOnLoad(canvas.gameObject); instance = canvas.gameObject.AddComponent<ThreeHint>();
				RectTransform r = UIKit.Rect("Panel", canvas.transform); UIKit.Surface(r); UIKit.Anchor(r, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(620f, 38f)); foreach (Graphic g in r.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
				instance.text = UIKit.Label(r, "", 15, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Normal, "Text"); UIKit.Stretch(instance.text.rectTransform, 12, 12, 2, 2); UIKit.Fit(instance.text);
			}
			instance.opens = opens; if (instance.text.text != what) instance.text.text = what; if (!instance.gameObject.activeSelf) instance.gameObject.SetActive(true);
		}

		void Update() { if (opens && Input.GetMouseButtonDown(0) && CanvasHelper.ActiveMenu == MenuType.None && ModCursor.Holders == 0 && Time.frameCount > ThreeWindow.ClosedFrame + 1) ThreeGames.Do(ThreeGames.MyGame != null ? "open" : "alone"); }
	}
}
