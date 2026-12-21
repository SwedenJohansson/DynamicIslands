using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A computer with small tests (12-20, the grand chapter's arcade and station consoles): an object whose setting
	/// term.tests lists tests (repeat, sums, stop, code, pairs; up to 8, a kind may come twice) opens a screen when a
	/// player uses it. Each test passed stays passed for everyone (the island's state, KeyBase + test * 0x10000 +
	/// object) and runs the object's "solved" event once, so on.solved=count|name|+1 with a quest step counter|name|3
	/// asks for any 3 of them: one player can pass them all, or each player a few. term.title heads the screen.
	/// </summary>
	public class Terminal : MonoBehaviour
	{
		public const string Tests = "term.tests", Title = "term.title";
		public const int KeyBase = 0x4200000; // (after OrderPuzzle.KeyBase 0x4100000 + 0xFFFF; 8 tests a computer)
		public const int MaxTests = 8;
		public static readonly string[] Kinds = { "repeat", "sums", "stop", "code", "pairs" };
		static readonly string[] Names = { "Repeat the lights", "Quick sums", "Stop in the middle", "Break the code", "Find the pairs" };
		static readonly string[] Colours = { "RED", "BLUE", "GREEN", "GOLD" };
		static readonly Color[] Tints = { new Color(1f, 0.38f, 0.32f), new Color(0.45f, 0.65f, 1f), new Color(0.45f, 0.9f, 0.45f), new Color(1f, 0.82f, 0.3f) };

		public static IEnumerable<int> KeyBases { get { return Enumerable.Range(0, MaxTests).Select(i => KeyBase + i * 0x10000); } }

		static Terminal instance;
		public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }

		IslandWorldState.Entry entry;
		int index;
		string[] tests = new string[0];
		Transform at;
		float openedAt;
		Text head, display, said;
		RectTransform body;
		readonly System.Random rng = new System.Random();

		// The test running (its place in tests), -1 at the list
		int game = -1;
		string kind = "";
		float busyUntil;     // (a passed test's PASSED, a wrong pair turning back: no presses)
		// repeat
		int[] seq = new int[0]; int seqAt, showFrom = -1; float showStart;
		// sums
		int round, answer;
		// stop
		int hits; float pos, speed = 0.6f, stopStart;
		// code
		string secret = "", typed = ""; int tries; readonly List<string> history = new List<string>();
		// pairs
		string[] cards = new string[0]; bool[] matched = new bool[0]; int first = -1, second = -1; readonly List<Button> cardButtons = new List<Button>();

		public static bool Has(IDictionary<string, string> props) { return TestsOf(props).Length > 0; }

		/// <summary>The tests a computer has, in order (unknown kinds left out).</summary>
		public static string[] TestsOf(IDictionary<string, string> props)
		{
			return ObjectProps.Get(props, Tests).Split(',').Select(s => s.Trim().ToLowerInvariant()).Where(s => Array.IndexOf(Kinds, s) >= 0).Take(MaxTests).ToArray();
		}

		public static bool Passed(IslandWorldState.Entry e, int index, int test) { return e != null && e.State.ContainsKey(KeyBase + test * 0x10000 + index); }

		public static int PassedCount(IslandWorldState.Entry e, int index, int count)
		{
			int n = 0;
			for (int i = 0; i < count; i++) if (Passed(e, index, i)) n++;
			return n;
		}

		/// <summary>The player uses the computer: its list of tests.</summary>
		public static void Use(IslandWorldState.Entry e, int index, IDictionary<string, string> props, Transform where)
		{
			if (instance == null) Build();
			instance.entry = e; instance.index = index; instance.at = where;
			instance.tests = TestsOf(props);
			string title = ObjectProps.Get(props, Title).Trim();
			instance.head.text = title.Length > 0 ? title : "Computer";
			instance.ShowList();
			instance.gameObject.SetActive(true);
			instance.openedAt = Time.unscaledTime;
			ModCursor.Take(instance);
		}

		/// <summary>Closes the screen if it is open (the play tests).</summary>
		public static void Close() { if (IsOpen) instance.Hide(); }

		static void Build()
		{
			Canvas canvas = UIKit.CreateCanvas("CustomIslands_Terminal", 510);
			DontDestroyOnLoad(canvas.gameObject);
			instance = canvas.gameObject.AddComponent<Terminal>();
			RectTransform panel = UIKit.Panel(canvas.transform, "Panel", new RectOffset(18, 18, 14, 16), 8f, false);
			UIKit.Anchor(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 520));
			instance.head = UIKit.Label(panel, "Computer", 22, UIKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold, "Title");
			instance.display = UIKit.Label(panel, "", 26, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold, "Display");
			instance.display.horizontalOverflow = HorizontalWrapMode.Overflow;
			instance.said = UIKit.Label(panel, "", 14, UIKit.TextMuted, TextAnchor.MiddleCenter, FontStyle.Italic, "Said");
			instance.said.horizontalOverflow = HorizontalWrapMode.Wrap;
			RectTransform b = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
			b.SetParent(panel, false);
			VerticalLayoutGroup v = b.gameObject.AddComponent<VerticalLayoutGroup>();
			v.spacing = 6f; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
			LayoutElement le = b.gameObject.AddComponent<LayoutElement>(); le.flexibleHeight = 1f; le.minHeight = 300f;
			instance.body = b;
			UIKit.Button(panel, "Close", () => instance.Hide(), null, -1, 30, 13);
			canvas.gameObject.SetActive(false);
		}

		void Clear()
		{
			foreach (Transform c in body.Cast<Transform>().ToList()) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
			cardButtons.Clear();
		}

		void ShowList()
		{
			game = -1; kind = ""; showFrom = -1; busyUntil = 0f;
			Clear();
			int passed = PassedCount(entry, index, tests.Length);
			display.color = UIKit.TextColor;
			display.text = passed + " of " + tests.Length + " passed";
			said.text = "Pick a test";
			for (int i = 0; i < tests.Length; i++)
			{
				int k = i;
				string name = (i + 1) + ". " + Names[Array.IndexOf(Kinds, tests[i])] + (Passed(entry, index, i) ? "   - passed" : "");
				UIKit.Button(body, name, () => Start(k), null, -1, 36, 15);
			}
		}

		void Start(int k)
		{
			if (k < 0 || k >= tests.Length) return;
			if (Passed(entry, index, k)) { said.text = "That one is passed already."; return; }
			game = k; kind = tests[k]; busyUntil = 0f;
			Clear();
			display.color = UIKit.TextColor;
			if (kind == "repeat") StartRepeat();
			else if (kind == "sums") { round = 0; NextSum(); }
			else if (kind == "stop") StartStop();
			else if (kind == "code") StartCode();
			else if (kind == "pairs") StartPairs();
			UIKit.Button(body, "Back to the list", () => ShowList(), null, -1, 28, 13);
		}

		bool Busy { get { return Time.unscaledTime < busyUntil; } }

		/// <summary>The test running is passed: kept for everyone, and the object's "solved" event runs.</summary>
		void Pass()
		{
			int k = game, key = KeyBase + k * 0x10000 + index;
			if (entry != null && !entry.State.ContainsKey(key))
			{
				entry.State[key] = new ObjectState { Active = false, Day = 0 };
				IslandNetwork.SendUsed(entry.Id, key, 0);
				Behaviours.Fire(entry, index, "solved", true);
			}
			display.color = UIKit.Accent;
			display.text = "PASSED";
			said.text = PassedCount(entry, index, tests.Length) + " of " + tests.Length + " passed";
			busyUntil = Time.unscaledTime + 1.4f;
			StartCoroutine(BackToList(1.4f));
		}

		IEnumerator BackToList(float after)
		{
			yield return new WaitForSecondsRealtime(after);
			if (IsOpen) ShowList();
		}

		// ---- Repeat the lights: five colours shown one by one, pressed back in order --------------------------------

		void StartRepeat()
		{
			seq = Enumerable.Range(0, 5).Select(_ => rng.Next(4)).ToArray();
			seqAt = 0; showFrom = 0; showStart = Time.unscaledTime + 0.6f;
			said.text = "Watch the lights, then press them back in the same order.";
			RectTransform r = UIKit.Row(body, 56f, 6f, "Row");
			for (int c = 0; c < 4; c++) { int cc = c; Button b = UIKit.Button(r, Colours[c], () => RepeatPress(cc), null, 90, 52, 16); b.GetComponentInChildren<Text>().color = Tints[c] * 0.6f; }
		}

		void RepeatPress(int c)
		{
			if (Busy || showFrom >= 0 || kind != "repeat") return;
			display.text = Colours[c]; display.color = Tints[c];
			if (c != seq[seqAt]) { said.text = "Wrong. Watch again."; busyUntil = Time.unscaledTime + 1f; StartCoroutine(Again(1f, () => { seq = Enumerable.Range(0, 5).Select(_ => rng.Next(4)).ToArray(); seqAt = 0; showFrom = 0; showStart = Time.unscaledTime + 0.4f; said.text = "Watch the lights."; })); return; }
			if (++seqAt >= seq.Length) Pass();
		}

		IEnumerator Again(float after, Action then)
		{
			yield return new WaitForSecondsRealtime(after);
			if (IsOpen && game >= 0) then();
		}

		void TickRepeat()
		{
			if (showFrom < 0) return;
			float t = Time.unscaledTime - showStart;
			if (t < 0f) { display.text = "..."; display.color = UIKit.TextMuted; return; }
			int i = (int)(t / 0.85f);
			if (i >= seq.Length) { showFrom = -1; display.text = "Your turn"; display.color = UIKit.TextColor; said.text = "Press them back in order (" + seq.Length + ")."; return; }
			bool lit = t - i * 0.85f < 0.6f;
			display.text = lit ? Colours[seq[i]] : "";
			display.color = Tints[seq[i]];
		}

		// ---- Quick sums: three in a row ------------------------------------------------------------------------------

		void NextSum()
		{
			foreach (Transform o in body.Cast<Transform>().Where(x => x.name == "Answers").ToList()) { o.gameObject.SetActive(false); Destroy(o.gameObject); }
			int a = rng.Next(4, 20), b = rng.Next(3, 16), c = rng.Next(1, 10);
			answer = a + b - c;
			display.text = a + " + " + b + " - " + c;
			said.text = "Three right in a row. (" + (round + 1) + " of 3)";
			var choices = new List<int> { answer };
			while (choices.Count < 4) { int w = answer + (rng.Next(2) == 0 ? -1 : 1) * rng.Next(1, 4); if (!choices.Contains(w)) choices.Add(w); }
			choices = choices.OrderBy(_ => rng.Next()).ToList();
			RectTransform r = UIKit.Row(body, 56f, 6f, "Answers");
			r.SetSiblingIndex(0);
			foreach (int v in choices) { int vv = v; UIKit.Button(r, v.ToString(), () => SumPress(vv), null, 90, 52, 20); }
		}

		void SumPress(int v)
		{
			if (Busy || kind != "sums") return;
			if (v != answer) { round = 0; said.text = "No, it was " + answer + ". From the start."; busyUntil = Time.unscaledTime + 1.2f; StartCoroutine(Again(1.2f, NextSum)); return; }
			if (++round >= 3) Pass(); else NextSum();
		}

		// ---- Stop in the middle: a marker runs along a bar; stop it in the middle three times -----------------------

		void StartStop()
		{
			hits = 0; speed = 0.55f; pos = 0f; stopStart = Time.unscaledTime;
			said.text = "Stop the marker between the brackets. Three times. (Space works too.)";
			UIKit.Button(body, "STOP", () => StopPress(), null, -1, 60, 22);
		}

		const int BarLength = 25, TargetFrom = 11, TargetTo = 13;

		int StopAt() { return Mathf.Clamp(Mathf.RoundToInt(pos * (BarLength - 1)), 0, BarLength - 1); }

		void TickStop()
		{
			if (Busy) return;
			float t = (Time.unscaledTime - stopStart) * speed;
			pos = Mathf.PingPong(t, 1f);
			int m = StopAt();
			var s = new System.Text.StringBuilder();
			for (int i = 0; i < BarLength; i++)
			{
				if (i == TargetFrom) s.Append('[');
				s.Append(i == m ? 'O' : '-');
				if (i == TargetTo) s.Append(']');
			}
			display.text = s.ToString();
			display.color = m >= TargetFrom && m <= TargetTo ? UIKit.Accent : UIKit.TextColor;
		}

		void StopPress()
		{
			if (Busy || kind != "stop") return;
			int m = StopAt();
			if (m >= TargetFrom && m <= TargetTo)
			{
				hits++;
				if (hits >= 3) { Pass(); return; }
				said.text = "Good. " + hits + " of 3. Faster now.";
				speed += 0.2f;
			}
			else { hits = 0; speed = 0.55f; said.text = "Missed. From the start."; }
			busyUntil = Time.unscaledTime + 0.6f;
			stopStart = Time.unscaledTime + 0.6f;
		}

		// ---- Break the code: three different digits from 1 to 6, eight tries ----------------------------------------

		void StartCode()
		{
			var d = Enumerable.Range(1, 6).OrderBy(_ => rng.Next()).Take(3).ToArray();
			secret = string.Concat(d.Select(x => x.ToString()).ToArray());
			typed = ""; tries = 0; history.Clear();
			said.text = "Three different digits, 1 to 6. Eight tries. Each try says how many are in the right place, and how many are right but elsewhere.";
			RefreshCode();
			RectTransform r = UIKit.Row(body, 48f, 5f, "Row");
			for (int i = 1; i <= 6; i++) { string k = i.ToString(); UIKit.Button(r, k, () => CodeKey(k), null, 52, 44, 18); }
			RectTransform r2 = UIKit.Row(body, 40f, 6f, "Row2");
			UIKit.Button(r2, "Clear", () => CodeKey("C"), null, 120, 36, 14);
			UIKit.Button(r2, "Try", () => CodeKey("OK"), null, 120, 36, 14);
			Text log = UIKit.Label(body, "", 14, UIKit.TextColor, TextAnchor.UpperCenter, FontStyle.Normal, "History");
			log.verticalOverflow = VerticalWrapMode.Overflow;
			LayoutElement le = log.gameObject.GetComponent<LayoutElement>() ?? log.gameObject.AddComponent<LayoutElement>();
			le.minHeight = 140f;
		}

		void RefreshCode()
		{
			display.color = UIKit.TextColor;
			display.text = typed.PadRight(3, '_').Replace("_", " _ ").Trim();
			Transform h = body.Find("History");
			if (h != null) h.GetComponent<Text>().text = string.Join("\n", history.ToArray());
		}

		void CodeKey(string k)
		{
			if (Busy || kind != "code") return;
			if (k == "C") typed = "";
			else if (k == "OK")
			{
				if (typed.Length < 3) { said.text = "Three digits first."; return; }
				int place = 0, near = 0;
				for (int i = 0; i < 3; i++) { if (typed[i] == secret[i]) place++; else if (secret.IndexOf(typed[i]) >= 0) near++; }
				tries++;
				history.Add(tries + ".  " + typed + "    in place " + place + ", elsewhere " + near);
				if (place == 3) { typed = ""; RefreshCode(); Pass(); return; }
				if (tries >= 8)
				{
					said.text = "Out of tries. It was " + secret + ". A new code.";
					busyUntil = Time.unscaledTime + 1.5f;
					StartCoroutine(Again(1.5f, () => { var d = Enumerable.Range(1, 6).OrderBy(_ => rng.Next()).Take(3).ToArray(); secret = string.Concat(d.Select(x => x.ToString()).ToArray()); tries = 0; history.Clear(); typed = ""; RefreshCode(); said.text = "Three different digits, 1 to 6. Eight tries."; }));
				}
				typed = "";
			}
			else if (typed.Length < 3 && typed.IndexOf(k[0]) < 0) typed += k;
			RefreshCode();
		}

		// ---- Find the pairs: twelve cards, six pairs ----------------------------------------------------------------

		static readonly string[] Faces = { "ANCHOR", "SHELL", "GULL", "KEY", "STAR", "BELL" };

		void StartPairs()
		{
			cards = Faces.Concat(Faces).OrderBy(_ => rng.Next()).ToArray();
			matched = new bool[cards.Length]; first = second = -1;
			display.text = "0 of 6";
			said.text = "Turn two cards at a time. Find all six pairs.";
			for (int row = 0; row < 3; row++)
			{
				RectTransform r = UIKit.Row(body, 50f, 6f, "Cards");
				for (int col = 0; col < 4; col++) { int i = row * 4 + col; cardButtons.Add(UIKit.Button(r, "?", () => CardPress(i), null, 92, 46, 14)); }
			}
		}

		void CardPress(int i)
		{
			if (Busy || kind != "pairs" || i < 0 || i >= cards.Length || matched[i] || i == first) return;
			cardButtons[i].GetComponentInChildren<Text>().text = cards[i];
			if (first < 0) { first = i; return; }
			second = i;
			if (cards[first] == cards[second])
			{
				matched[first] = matched[second] = true; first = second = -1;
				int n = matched.Count(m => m) / 2;
				display.text = n + " of 6";
				if (n >= 6) Pass();
				return;
			}
			busyUntil = Time.unscaledTime + 0.9f;
			int a = first, b = second; first = second = -1;
			StartCoroutine(Again(0.9f, () => { if (kind != "pairs") return; cardButtons[a].GetComponentInChildren<Text>().text = "?"; cardButtons[b].GetComponentInChildren<Text>().text = "?"; }));
		}

		// ---- The play tests: a test played to the end as a player who gets it right -----------------------------------

		/// <summary>Opens test k and plays it right (repeat: waits for the lights; stop: presses with the marker in the
		/// middle). Ends with the test passed, or false after 30 s.</summary>
		public static IEnumerator PlayRight(int k, Action<bool> done)
		{
			bool ok = false;
			if (IsOpen && k >= 0 && k < instance.tests.Length)
			{
				Terminal t = instance;
				t.Start(k);
				yield return new WaitForSecondsRealtime(0.3f);
				string kd = t.kind;
				float until = Time.unscaledTime + 30f;
				if (kd == "repeat")
				{
					while (t.showFrom >= 0 && Time.unscaledTime < until) yield return null;
					foreach (int c in t.seq.ToArray()) { t.RepeatPress(c); yield return new WaitForSecondsRealtime(0.15f); }
				}
				else if (kd == "sums") for (int i = 0; i < 3; i++) { t.SumPress(t.answer); yield return new WaitForSecondsRealtime(0.15f); }
				else if (kd == "stop")
					for (int i = 0; i < 3 && t.kind == "stop"; i++)
					{
						while (t.Busy && Time.unscaledTime < until) yield return null;
						// (the marker held in the middle for the press: a player's timing, not the frame's)
						t.stopStart = Time.unscaledTime - 0.5f / t.speed; t.pos = 0.5f;
						t.StopPress();
						yield return new WaitForSecondsRealtime(0.1f);
					}
				else if (kd == "code") { foreach (char c in t.secret) t.CodeKey(c.ToString()); t.CodeKey("OK"); }
				else if (kd == "pairs")
					foreach (string f in Faces)
					{
						while (t.Busy && Time.unscaledTime < until) yield return null;
						int[] two = Enumerable.Range(0, t.cards.Length).Where(i => t.cards[i] == f).ToArray();
						t.CardPress(two[0]); t.CardPress(two[1]);
						yield return new WaitForSecondsRealtime(0.1f);
					}
				yield return new WaitForSecondsRealtime(0.3f);
				ok = Passed(t.entry, t.index, k);
			}
			done(ok);
		}

		void Hide()
		{
			if (!gameObject.activeSelf) return;
			StopAllCoroutines();
			game = -1; kind = "";
			gameObject.SetActive(false);
			ModCursor.Give(this);
		}

		void Update()
		{
			if (kind == "repeat") TickRepeat();
			else if (kind == "stop") TickStop();
			if (Time.unscaledTime - openedAt < 0.2f) return;
			if (kind == "stop" && Input.GetKeyDown(KeyCode.Space)) StopPress();
			if (kind == "code")
			{
				for (int d = 1; d <= 6; d++) if (Input.GetKeyDown(KeyCode.Alpha0 + d) || Input.GetKeyDown(KeyCode.Keypad0 + d)) CodeKey(d.ToString());
				if (Input.GetKeyDown(KeyCode.Backspace)) CodeKey("C");
				if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) CodeKey("OK");
			}
			if (EscKey.Down(this) || Input.GetKeyDown(KeyCode.Tab)) { Hide(); return; }
			Network_Player player = null;
			try { player = ComponentManager<Network_Player>.Value; } catch { }
			if (at == null || !LoadSceneManager.IsGameSceneLoaded || (player != null && Vector3.Distance(player.transform.position, at.position) > 8f)) Hide();
		}
	}
}
