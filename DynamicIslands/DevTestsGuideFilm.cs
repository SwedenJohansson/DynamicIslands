using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DynamicIslands.Editor;
using RaftModLoader;

namespace DynamicIslands
{
	/// <summary>
	/// The guide video (12-26): the editor filmed from a text script with a pretend mouse (FakeInput) and CIShowcase's recorder. A script is a text file, so a
	/// scene is changed without a new build. One command a line; places: "ui:Label" (a button, field, row or tile by its text; #2 = the second one from the top),
	/// "ui~:part of a label", "field:Label" (the input field on that label's row), "name:ObjectName", "land:x,z" (the ground there, metres from the build area's middle),
	/// "px:x,y" (the 1920x1080 picture, from its top left), and "+dx,dy" after any of them (pixels, y down).
	/// </summary>
	public static partial class DevTests
	{
		static RectTransform gfCursor, gfRing;
		static Image gfRingImage;
		static float gfRingAt = -10f;
		static Dictionary<string, float> gfTimes = new Dictionary<string, float>();
		static int gfBad;

		[ConsoleCommand(name: "CIGuideFilm", docs: "Dev, anywhere: films a guide-video script (see DevTestsGuideFilm.cs): CIGuideFilm <script file> <frames dir> [only this seg|-] [dry = no frames, for trying the clicks]. Voice lengths from times.txt beside the script (\"id seconds\").")]
		public static void GuideFilmCommand(string[] args)
		{
			if (args == null || args.Length < 2) { Fail("CIGuideFilm <script> <dir> [seg|-] [dry]"); return; }
			StartTest(GuideFilm(args[0], args[1], args.Length > 2 ? args[2] : "-", args.Length > 3 && args[3] == "dry"));
		}

		[ConsoleCommand(name: "CIGuideUi", docs: "Dev, anywhere: every visible text of the screen with its place in a 1920x1080 picture and what it belongs to (button, field...): the labels CIGuideFilm's scripts click. CIGuideUi [file]")]
		public static void GuideUiCommand(string[] args)
		{
			var sb = new System.Text.StringBuilder();
			foreach (Text t in UnityEngine.Object.FindObjectsOfType<Text>().Where(t => t.isActiveAndEnabled && t.text.Trim() != "").OrderBy(t => t.canvas != null ? t.canvas.rootCanvas.name : "").ThenByDescending(t => t.transform.position.y))
			{
				Selectable s = t.GetComponentInParent<Selectable>();
				Vector2 p = GfScreen((RectTransform)t.transform);
				sb.AppendLine((t.canvas != null ? t.canvas.rootCanvas.name : "?") + " | " + p.x.ToString("F0") + "," + (1080f - p.y).ToString("F0") + " | " + (s != null ? s.GetType().Name + " " + s.name : "-") + " | " + t.name + " | " + GfPlain(t.text));
			}
			string file = args != null && args.Length > 0 ? args[0] : Path.Combine(Path.GetFullPath("Mods/DynamicIslands"), "guide_ui.txt");
			File.WriteAllText(file, sb.ToString());
			Log("PASS: guide ui " + file);
		}

		static string GfPlain(string s) { return System.Text.RegularExpressions.Regex.Replace(s ?? "", "<[^>]*>", "").Replace("\n", " ").Trim(); }

		/// <summary>The middle of a UI element in the 1920x1080 picture (from its bottom left).</summary>
		static Vector2 GfScreen(RectTransform r)
		{
			var c = new Vector3[4]; r.GetWorldCorners(c);
			Vector3 mid = (c[0] + c[2]) * 0.5f;
			Canvas root = r.GetComponentInParent<Canvas>(); if (root != null) root = root.rootCanvas;
			if (root != null && root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera != null)
			{
				Vector3 v = root.worldCamera.WorldToViewportPoint(mid);
				return new Vector2(v.x * RecW, v.y * RecH);
			}
			return new Vector2(mid.x * RecW / Mathf.Max(1f, Screen.width), mid.y * RecH / Mathf.Max(1f, Screen.height));
		}

		static void GfCursorMake()
		{
			if (gfCursor != null) return;
			var go = new GameObject("CIGuideCursor", typeof(Canvas));
			UnityEngine.Object.DontDestroyOnLoad(go);
			go.layer = 5;
			Canvas c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 3900;
			// the ring of a click
			const int R = 64; var ring = new Texture2D(R, R, TextureFormat.RGBA32, false);
			for (int y = 0; y < R; y++) for (int x = 0; x < R; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f));
				ring.SetPixel(x, y, new Color(1f, 0.85f, 0.25f, Mathf.Clamp01(3.5f - Mathf.Abs(d - 26f))));
			}
			ring.Apply();
			var rg = new GameObject("Ring", typeof(Image)); rg.layer = 5; rg.transform.SetParent(go.transform, false);
			gfRingImage = rg.GetComponent<Image>(); gfRingImage.sprite = Sprite.Create(ring, new Rect(0, 0, R, R), new Vector2(0.5f, 0.5f)); gfRingImage.raycastTarget = false;
			gfRing = (RectTransform)rg.transform; gfRing.anchorMin = gfRing.anchorMax = Vector2.zero; gfRing.sizeDelta = new Vector2(80f, 80f); gfRingImage.color = Color.clear;
			// an arrow pointer: white with a dark edge, its tip at the top left (drawn 4x and averaged down)
			const int W = 40, H = 56, S = 4;
			Vector2[] poly = { new Vector2(2, 2), new Vector2(2, 44), new Vector2(12, 34), new Vector2(19, 50), new Vector2(26, 47), new Vector2(19, 31), new Vector2(33, 31) };
			var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
			for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
			{
				float a = 0f, w = 0f;
				for (int j = 0; j < S; j++) for (int i = 0; i < S; i++)
				{
					Vector2 p = new Vector2(x + (i + 0.5f) / S, y + (j + 0.5f) / S);
					bool inside = false; float edge = float.MaxValue;
					for (int k = 0, m = poly.Length - 1; k < poly.Length; m = k++)
					{
						Vector2 u = poly[k], v = poly[m];
						if ((u.y > p.y) != (v.y > p.y) && p.x < (v.x - u.x) * (p.y - u.y) / (v.y - u.y) + u.x) inside = !inside;
						Vector2 e = v - u; edge = Mathf.Min(edge, Vector2.Distance(p, u + e * Mathf.Clamp01(Vector2.Dot(p - u, e) / e.sqrMagnitude)));
					}
					if (inside || edge < 1.6f) a++;
					if (inside && edge > 1.4f) w++;
				}
				float g = a > 0f ? w / a : 0f;
				tex.SetPixel(x, H - 1 - y, new Color(g, g, g, a / (S * S)));
			}
			tex.Apply();
			var ig = new GameObject("Arrow", typeof(Image)); ig.layer = 5; ig.transform.SetParent(go.transform, false);
			Image im = ig.GetComponent<Image>(); im.sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0f, 1f)); im.raycastTarget = false;
			gfCursor = (RectTransform)ig.transform; gfCursor.anchorMin = gfCursor.anchorMax = Vector2.zero; gfCursor.pivot = new Vector2(2f / W, 1f - 2f / H); gfCursor.sizeDelta = new Vector2(W, H);
		}

		/// <summary>Every frame while a script runs: the cursor's picture where the pretend mouse is, and Unity's UI told that it has the focus and this mouse.</summary>
		static IEnumerator GfPump(Func<bool> on)
		{
			FieldInfo focus = typeof(EventSystem).GetField("m_HasFocus", BindingFlags.Instance | BindingFlags.NonPublic);
			while (on())
			{
				EventSystem es = EventSystem.current;
				if (es != null)
				{
					if (focus != null) focus.SetValue(es, true);
					// (Raft's menus use the new Input System's module, which reads the real mouse only: Unity's old one takes its place meanwhile)
					if (gfModule == null || gfModule.gameObject != es.gameObject)
					{
						if (gfModule != null) UnityEngine.Object.Destroy(gfModule);
						gfModule = es.gameObject.AddComponent<StandaloneInputModule>();
						gfModule.inputOverride = es.gameObject.GetComponent<FakeBaseInput>() ?? es.gameObject.AddComponent<FakeBaseInput>();
					}
					foreach (BaseInputModule m in es.GetComponents<BaseInputModule>()) if (m != gfModule && m.enabled) { m.enabled = false; gfModulesOff.Add(m); }
				}
				if (gfCursor != null)
				{
					gfCursor.anchoredPosition = FakeInput.Pos;
					float u = (FakeInput.UnscaledTime - gfRingAt) / 0.4f;
					gfRingImage.color = u >= 0f && u < 1f ? new Color(1f, 1f, 1f, 1f - u) : Color.clear;
					gfRing.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.1f, Mathf.Clamp01(u));
				}
				yield return null;
			}
			if (gfModule != null) UnityEngine.Object.Destroy(gfModule);
			gfModule = null;
			foreach (BaseInputModule m in gfModulesOff) if (m != null) m.enabled = true;
			gfModulesOff.Clear();
		}

		static StandaloneInputModule gfModule;
		static readonly List<BaseInputModule> gfModulesOff = new List<BaseInputModule>();

		static Vector3 GfOrigin()
		{
			Terrain t = terraineditor.terrain != null ? terraineditor.terrain : Terrain.activeTerrain;
			if (t == null) return Vector3.zero;
			return t.transform.position + new Vector3(t.terrainData.size.x / 2f, DynamicIslands.EditorWaterLevel, t.terrainData.size.z / 2f);
		}

		static bool GfNumber(string s, ref float n) { float f; if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return false; n = f; return true; }
		static float GfF(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

		/// <summary>A label's element: what takes a click at it. Rows are counted from the top, then from the left.</summary>
		static RectTransform GfUi(string what, bool part, int nth)
		{
			var found = new List<RectTransform>();
			foreach (Text t in UnityEngine.Object.FindObjectsOfType<Text>())
			{
				if (!t.gameObject.activeInHierarchy) continue;
				// (the console prints this script's own lines: they hold every label)
				Canvas cv = t.GetComponentInParent<Canvas>(); if (cv != null && cv.rootCanvas.name.StartsWith("RConsole")) continue;
				InputField f = t.GetComponentInParent<InputField>();
				if (f != null && t == f.placeholder && f.text != "") continue;
				string s = GfPlain(t.text);
				if (part ? s.IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0 : !s.Equals(what, StringComparison.OrdinalIgnoreCase)) continue;
				Transform hit = t.transform;
				for (Transform p = t.transform; p != null && p.GetComponent<Canvas>() == null; p = p.parent)
					if (p.GetComponent<IPointerClickHandler>() != null || p.GetComponent<IPointerDownHandler>() != null) { hit = p; break; }
				var r = (RectTransform)hit;
				if (!found.Contains(r)) found.Add(r);
			}
			return found.OrderByDescending(r => Mathf.Round(GfScreen(r).y / 6f)).ThenBy(r => GfScreen(r).x).Skip(nth - 1).FirstOrDefault();
		}

		/// <summary>Where a place of the script is in the picture now (null: not there).</summary>
		static Vector2? GfPlace(string s, out RectTransform rect)
		{
			rect = null;
			Vector2 add = Vector2.zero;
			int plus = s.LastIndexOf('+');
			if (plus > 0)
			{
				string[] a = s.Substring(plus + 1).Split(',');
				float ax, ay;
				if (a.Length == 2 && float.TryParse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture, out ax) && float.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out ay)) { add = new Vector2(ax, -ay); s = s.Substring(0, plus); }
			}
			int nth = 1, hash = s.LastIndexOf('#');
			if (hash > 0 && int.TryParse(s.Substring(hash + 1), out nth)) s = s.Substring(0, hash); else nth = 1;
			int colon = s.IndexOf(':');
			string kind = colon > 0 ? s.Substring(0, colon) : "ui", v = colon > 0 ? s.Substring(colon + 1).Trim() : s;
			// slide:<label>[@share]: that slider's knob, or the spot on its track (0 = left end, 1 = right end)
			if (kind == "slide")
			{
				int atSign = v.LastIndexOf('@'); float share = -1f;
				if (atSign > 0) { share = GfF(v.Substring(atSign + 1)); v = v.Substring(0, atSign); }
				RectTransform label = GfUi(v, false, nth);
				if (label == null) return null;
				Slider sl = null;
				for (Transform p = label.parent; p != null && sl == null && p.GetComponent<Canvas>() == null; p = p.parent) sl = p.GetComponentsInChildren<Slider>().OrderBy(x => Mathf.Abs(GfScreen((RectTransform)x.transform).y - GfScreen(label).y)).FirstOrDefault();
				if (sl == null) return null;
				rect = (RectTransform)sl.transform;
				RectTransform track = sl.handleRect != null ? (RectTransform)sl.handleRect.parent : rect;
				Vector2 mid = GfScreen(track); float left, right; GfWide(track, out left, out right);
				return new Vector2(Mathf.Lerp(left, right, share >= 0f ? share : sl.normalizedValue), mid.y) + add;
			}
			if (kind == "px") { string[] a = v.Split(','); return new Vector2(GfF(a[0]), RecH - GfF(a[1])) + add; }
			if (kind == "land")
			{
				string[] a = v.Split(','); Vector3 o = GfOrigin(), p = new Vector3(o.x + GfF(a[0]), 0f, o.z + GfF(a[1]));
				Terrain t = terraineditor.terrain != null ? terraineditor.terrain : Terrain.activeTerrain;
				p.y = a.Length > 2 ? o.y + GfF(a[2]) : t != null ? t.SampleHeight(p) + t.transform.position.y : o.y;
				Vector3 q = Camera.main.WorldToViewportPoint(p);
				if (q.z <= 0f) return null;
				return new Vector2(q.x * RecW, q.y * RecH) + add;
			}
			if (kind == "name")
			{
				rect = UnityEngine.Object.FindObjectsOfType<RectTransform>().Where(r => r.name == v && r.gameObject.activeInHierarchy).OrderByDescending(r => GfScreen(r).y).ThenBy(r => GfScreen(r).x).Skip(nth - 1).FirstOrDefault();
			}
			else if (kind == "field")
			{
				RectTransform label = GfUi(v, false, nth);
				if (label == null) return null;
				Vector2 at = GfScreen(label);
				InputField best = UnityEngine.Object.FindObjectsOfType<InputField>().Where(f => f.isActiveAndEnabled)
					.OrderBy(f => { Vector2 p = GfScreen((RectTransform)f.transform); return Mathf.Abs(p.y - at.y) * 4f + Mathf.Abs(p.x - at.x) + (p.x < at.x - 5f ? 500f : 0f); }).FirstOrDefault();
				rect = best != null ? (RectTransform)best.transform : null;
			}
			else rect = GfUi(v, kind == "ui~", nth);
			if (rect == null) return null;
			return GfScreen(rect) + add;
		}

		static IEnumerator GfMove(string place, float secs)
		{
			RectTransform r;
			Vector2? to = GfPlace(place, out r);
			// (a row out of sight in its list: the pointer goes over the list and turns the wheel until the row is in view, as a person does)
			ScrollRect sr = r != null ? r.GetComponentInParent<ScrollRect>() : null;
			if (sr != null && sr.content != null && r.IsChildOf(sr.content))
			{
				var view = sr.viewport != null ? sr.viewport : (RectTransform)sr.transform; bool over = false; float was = float.NaN;
				for (int i = 0; i < 160 && r != null; i++)
				{
					float lo, hi, mid = GfScreen(r).y, half = Mathf.Min(24f, GfTall(r, out lo, out hi) * 0.5f); GfTall(view, out lo, out hi); lo = Mathf.Max(lo, 40f); hi = Mathf.Min(hi, RecH - 70f);
					float miss = mid - half < lo ? mid - half - lo - 14f : mid + half > hi ? mid + half - hi + 14f : 0f;
					if (i == 0 && miss != 0f) Log("GUIDE scroll to '" + place + "': row at " + mid.ToString("F0") + ", list " + lo.ToString("F0") + " to " + hi.ToString("F0"));
					if (Mathf.Abs(miss) < 1f || (i > 4 && Mathf.Abs(sr.content.anchoredPosition.y - was) < 0.5f)) break;
					was = sr.content.anchoredPosition.y;
					if (!over) { over = true; Vector2 at = new Vector2(GfScreen(view).x, Mathf.Clamp(FakeInput.Pos.y, lo + 60f, hi - 60f)); if (Vector2.Distance(at, FakeInput.Pos) > 200f) yield return GfGlide(at, 0.5f); }
					FakeInput.Wheel = Mathf.Sign(miss) * Mathf.Clamp(Mathf.Abs(miss) / 300f, 0.03f, 0.2f); FakeInput.WheelFrame = UnityEngine.Time.frameCount + 1; yield return GfFrames(2);
				}
				yield return GfFrames(2); to = GfPlace(place, out r);
			}
			if (!to.HasValue) { gfBad++; Log("  GUIDE: '" + place + "' is not on the screen"); yield break; }
			yield return GfGlide(to.Value, secs);
		}

		/// <summary>How tall it is in the picture, and from where to where (from below).</summary>
		static float GfTall(RectTransform r, out float lo, out float hi)
		{
			var c = new Vector3[4]; r.GetWorldCorners(c); Canvas root = r.GetComponentInParent<Canvas>(); if (root != null) root = root.rootCanvas;
			if (root != null && root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera != null) { lo = root.worldCamera.WorldToViewportPoint(c[0]).y * RecH; hi = root.worldCamera.WorldToViewportPoint(c[2]).y * RecH; }
			else { lo = c[0].y * RecH / Mathf.Max(1f, Screen.height); hi = c[2].y * RecH / Mathf.Max(1f, Screen.height); }
			return hi - lo;
		}

		/// <summary>From where to where it goes across the picture.</summary>
		static void GfWide(RectTransform r, out float left, out float right)
		{
			var c = new Vector3[4]; r.GetWorldCorners(c); Canvas root = r.GetComponentInParent<Canvas>(); if (root != null) root = root.rootCanvas;
			if (root != null && root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera != null) { left = root.worldCamera.WorldToViewportPoint(c[0]).x * RecW; right = root.worldCamera.WorldToViewportPoint(c[2]).x * RecW; }
			else { left = c[0].x * RecW / Mathf.Max(1f, Screen.width); right = c[2].x * RecW / Mathf.Max(1f, Screen.width); }
		}

		static IEnumerator GfGlide(Vector2 b, float secs)
		{
			Vector2 a = FakeInput.Pos;
			if (secs < 0f) secs = Mathf.Clamp(Vector2.Distance(a, b) / 1300f + 0.25f, 0.3f, 1.1f);
			int n = Mathf.Max(1, Mathf.RoundToInt(secs * 30f));
			// (a slight bow, as a hand moves)
			Vector2 side = new Vector2(-(b - a).y, (b - a).x) * 0.06f;
			for (int i = 1; i <= n; i++)
			{
				float e = Ease(i / (float)n);
				Vector2 p = Vector2.Lerp(a, b, e) + side * Mathf.Sin(e * Mathf.PI);
				FakeInput.Delta = p - FakeInput.Pos; FakeInput.Pos = p; hbProg++;
				yield return null;
			}
			FakeInput.Delta = Vector2.zero;
		}

		static IEnumerator GfFrames(int n) { for (int i = 0; i < n; i++) { hbProg++; yield return null; } }

		static IEnumerator GfClick(int button = 0)
		{
			gfRingAt = FakeInput.UnscaledTime;
			FakeInput.Down(button); yield return GfFrames(3);
			FakeInput.Up(button); yield return GfFrames(3);
		}

		static IEnumerator GfType(string text, bool clear)
		{
			GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			InputField f = sel != null ? sel.GetComponent<InputField>() : null;
			if (f == null) { gfBad++; Log("  GUIDE: no field to type '" + text + "' in"); yield break; }
			if (clear) { f.text = ""; yield return GfFrames(4); }
			text = text.Replace("\\n", "\n");
			int step = text.Length > 90 ? 3 : text.Length > 40 ? 2 : 1;
			for (int i = 0; i < text.Length; i += step)
			{
				f.text += text.Substring(i, Mathf.Min(step, text.Length - i));
				f.caretPosition = f.text.Length;
				yield return GfFrames(step == 1 ? 2 : 1);
			}
		}

		static readonly Dictionary<string, KeyCode> gfKeys = new Dictionary<string, KeyCode> { { "ctrl", KeyCode.LeftControl }, { "shift", KeyCode.LeftShift }, { "alt", KeyCode.LeftAlt }, { "enter", KeyCode.Return }, { "esc", KeyCode.Escape }, { "del", KeyCode.Delete },
			{ "1", KeyCode.Alpha1 }, { "2", KeyCode.Alpha2 }, { "3", KeyCode.Alpha3 }, { "4", KeyCode.Alpha4 } };
		static KeyCode GfKey(string s) { KeyCode k; return gfKeys.TryGetValue(s.ToLowerInvariant(), out k) ? k : (KeyCode)Enum.Parse(typeof(KeyCode), s, true); }

		static bool gfNoUi;

		static IEnumerator GfWorld(float max, bool raftOnly)
		{
			float end = Time.realtimeSinceStartup + max; playEntry = null;
			while (RAPI.GetLocalPlayer() == null || (raftOnly ? !IslandTest.Testing : !IslandWorldState.Islands.Any(e => e != null && e.Root != null)))
			{
				if (Time.realtimeSinceStartup > end) { gfBad++; Log("  GUIDE: no world after " + max + " s"); yield break; }
				hbProg++; yield return null;
			}
			Log("GUIDE: in the world");
		}


		/// <summary>In a world: the picture from a camera that flies, the player where it is (places on the island as the play part's).</summary>
		static IEnumerator GfFly(string[] t)
		{
			if (playEntry == null || playEntry.Root == null) { gfBad++; Log("  GUIDE: '" + t[0] + "' needs the island of a 'me' line"); yield break; }
			bool on = t[t.Length - 1] == "on"; // (... secs on = the script goes on while the camera flies)
			float[] v = t.Skip(1).Take(t.Length - (on ? 2 : 1)).Select(GfF).ToArray(); float secs = v[v.Length - 1];
			Func<int, Vector3> at = i => { Vector3 p = PlayPoint(v[i], v[i + 2]); p.y = playEntry.Position.y + v[i + 1]; return p; };
			if (t[0] == "flyround")
			{
				Vector3 c = at(0); float r = v[3], h = v[4], a0 = v[5] * Mathf.Deg2Rad, a1 = v[6] * Mathf.Deg2Rad;
				RecPath(s => { float a = Mathf.Lerp(a0, a1, s / secs); return new Pose(c + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), c); });
			}
			else
			{
				Vector3 p0 = at(0), l0 = at(3), p1 = at(6), l1 = at(9);
				RecPath(s => { float e = Mathf.Clamp01(s / secs); e = e * e * (3f - 2f * e); return new Pose(Vector3.Lerp(p0, p1, e), Vector3.Lerp(l0, l1, e)); });
			}
			if (!on) yield return RecHold(secs);
		}

		static IEnumerator GfCam(Vector3 pos, Vector3 look, float secs)
		{
			Transform c = Camera.main.transform;
			Vector3 p0 = c.position, l0 = p0 + c.forward * Vector3.Distance(pos, look);
			int n = Mathf.Max(1, Mathf.RoundToInt(secs * 30f));
			for (int i = 1; i <= n; i++)
			{
				float e = Ease(i / (float)n);
				c.position = Vector3.Lerp(p0, pos, e); c.rotation = Quaternion.LookRotation(Vector3.Lerp(l0, look, e) - c.position); hbProg++;
				yield return null;
			}
		}

		static IEnumerator GuideFilm(string script, string dir, string only, bool dry)
		{
			string[] lines = File.ReadAllLines(script);
			gfTimes.Clear(); gfBad = 0;
			string tf = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(script)), "times.txt");
			if (File.Exists(tf)) foreach (string l in File.ReadAllLines(tf)) { string[] a = l.Trim().Split(' '); if (a.Length == 2) gfTimes[a[0]] = GfF(a[1]); }
			hbWhat = "guide film";
			GfCursorMake(); gfCursor.gameObject.SetActive(true);
			FakeInput.Reset(); FakeInput.ClockReset(); FakeInput.On = true;
			if (FakeInput.Pos == Vector2.zero) FakeInput.Pos = new Vector2(960f, 420f);
			bool on = true;
			DynamicIslands.instance.StartCoroutine(GfPump(() => on));
			string seg = null; float segLen = 0f; bool skip = only != "-"; var marks = new List<string>();
			// (a dry run too turns the canvases to the picture's size: clicks land where they will when filming)
			Func<float> now = () => RecSeconds;
			for (int ln = 0; ln < lines.Length; ln++)
			{
				string line = lines[ln].Trim();
				if (line == "" || line[0] == '#') continue;
				string[] t = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
				string rest = line.Length > t[0].Length ? line.Substring(t[0].Length).Trim() : "";
				if (t[0] == "seg" || t[0] == "stop")
				{
					if (seg != null)
					{
						if (segLen > 0f && now() < segLen) yield return RecHold(segLen - now());
						Log("GUIDE SEG " + seg + ": " + now().ToString("F2") + " s (voice " + segLen.ToString("F2") + " s)" + (segLen > 0f && now() > segLen + 0.7f ? " LONGER than its voice" : ""));
						yield return RecStopRoutine();
						seg = null;
					}
					if (t[0] == "stop") continue;
					skip = only != "-" && only != t[1];
					if (skip) continue;
					seg = t[1]; if (!gfTimes.TryGetValue(seg, out segLen)) segLen = 0f;
					if (t.Length > 2) segLen = GfF(t[2]);
					RecStart(Path.Combine(dir, seg), 30, "camui");
					recPaused = false; recGuideDry = dry;
					continue;
				}
				if (skip) continue;
				// (the last word a number: the seconds of a move)
				float secs = -1f; string place = rest;
				if (t.Length > 2 && (t[0] == "to" || t[0] == "click" || t[0] == "rclick" || t[0] == "drag" || t[0] == "double") && GfNumber(t[t.Length - 1], ref secs)) place = rest.Substring(0, rest.LastIndexOf(' ')).Trim(); else secs = -1f;
				IEnumerator go = null;
				bool bad = false;
				try
				{
					Vector3 o = GfOrigin();
					switch (t[0])
					{
						case "at": if (recOn && now() < GfF(t[1])) go = RecHold(GfF(t[1]) - now()); break;
						case "hold": go = recOn ? RecHold(GfF(t[1])) : GfSleep(GfF(t[1])); break;
						case "pause": recPaused = true; break;
						case "resume": recPaused = false; break;
						case "sleep": go = GfSleep(GfF(t[1])); break;
						case "under": go = GfUnder(); break;
						case "to": go = GfMove(place, secs); break;
						case "click": go = GfSeq(place != "" ? GfMove(place, secs) : null, GfFrames(4), GfClick(0), GfFrames(4)); break;
						case "rclick": go = GfSeq(place != "" ? GfMove(place, secs) : null, GfFrames(3), GfClick(1), GfFrames(4)); break;
						case "double": go = GfSeq(GfMove(place, secs), GfFrames(3), GfClick(0), GfClick(0), GfFrames(4)); break;
						case "press": FakeInput.Down(t.Length > 1 ? int.Parse(t[1]) : 0); go = GfFrames(2); break;
						case "release": FakeInput.Up(t.Length > 1 ? int.Parse(t[1]) : 0); go = GfFrames(3); break;
						case "drag": go = GfSeq(GfPress(0), GfMove(place, secs), GfRelease(0)); break;
						case "type": go = GfType(rest, false); break;
						case "retype": go = GfType(rest, true); break;
						case "unfocus": if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); go = GfFrames(2); break;
						case "key": go = GfTap(rest.Split('+').Select(GfKey).ToArray()); break;
						case "keydown": FakeInput.KeyDown(GfKey(t[1])); break;
						case "keyup": FakeInput.KeyUp(GfKey(t[1])); go = GfFrames(1); break;
						case "wheel": go = GfWheel(GfF(t[1]), t.Length > 2 ? int.Parse(t[2]) : 1); break;
						case "cursor": gfCursor.gameObject.SetActive(t[1] != "off"); break;
						case "cam": go = GfCam(o + new Vector3(GfF(t[1]), GfF(t[2]), GfF(t[3])), o + new Vector3(GfF(t[4]), GfF(t[5]), GfF(t[6])), t.Length > 7 ? GfF(t[7]) : 0f); break;
						case "orbit": // orbit x y z(what it looks at) radius height angle0 angle1 seconds
						{
							Vector3 c = o + new Vector3(GfF(t[1]), GfF(t[2]), GfF(t[3]));
							float r = GfF(t[4]), h = GfF(t[5]), a0 = GfF(t[6]) * Mathf.Deg2Rad, a1 = GfF(t[7]) * Mathf.Deg2Rad, s = GfF(t[8]);
							go = GfEach(Mathf.RoundToInt(s * 30f), u => { float a = Mathf.Lerp(a0, a1, u); Transform cam = Camera.main.transform; cam.position = c + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r); cam.LookAt(c); });
							break;
						}
						case "run": RunCommand(rest); go = GfFrames(3); break;
						case "wait": go = GfWait(place = t.Length > 2 && float.TryParse(t[t.Length - 1], out secs) ? rest.Substring(0, rest.LastIndexOf(' ')).Trim() : rest, secs > 0f ? secs : 120f, false); break;
						case "waitgone": go = GfWait(rest, 180f, true); break;
						case "mark": marks.Add(seg + " " + t[1] + " " + now().ToString("F2")); Log("GUIDE MARK " + seg + " " + t[1] + " " + now().ToString("F2")); break;
						case "still": // the picture as it is now, also in a dry run
							Directory.CreateDirectory(Path.Combine(dir, "stills")); recStill = Path.Combine(dir, "stills", rest + ".jpg"); go = GfFrames(2); break;
						case "waitworld": go = GfWorld(t.Length > 1 ? GfF(t[1]) : 180f, t.Length > 2 && t[2] == "raft"); break; // after Test: until the player stands in the world (raft: a plan's world, no island there yet)
						case "screen": gfNoUi = t.Length > 1 && t[1] == "off"; break; // (every text and panel out of the picture)
						case "fly": go = GfFly(t); break; // in a world, a camera of its own: fly x y z lx ly lz  x y z lx ly lz  secs
						case "flyround": go = GfFly(t); break; // flyround x y z(looked at) radius height angle0 angle1 secs
						case "flyend": recPose = null; break;
						case "me": go = GfMe(t.Skip(1).ToArray(), rest); break;
						case "raft": go = GfRaft(t.Skip(1).ToArray(), rest); break;
						case "toasts": // (the mod loader's notices at the bottom right: "toasts off" keeps them out of the picture)
							foreach (HNotify hn in UnityEngine.Object.FindObjectsOfType<HNotify>()) foreach (Canvas cv in hn.GetComponentsInChildren<Canvas>(true).Concat(hn.GetComponentsInParent<Canvas>(true)).Distinct()) cv.enabled = t.Length < 2 || t[1] != "off";
							break;
						case "ui": GuideUiCommand(t.Length > 1 ? new[] { t[1] } : null); break;
						default: bad = true; break;
					}
				}
				catch (Exception e) { gfBad++; Log("  GUIDE line " + (ln + 1) + " '" + line + "': " + e.Message); }
				if (bad) { gfBad++; Log("  GUIDE line " + (ln + 1) + ": '" + t[0] + "' is no command"); }
				int before = gfBad;
				if (go != null) yield return go;
				if (gfBad > before) Log("  GUIDE (line " + (ln + 1) + ": " + line + ")");
			}
			if (seg != null) { if (segLen > 0f && now() < segLen) yield return RecHold(segLen - now()); Log("GUIDE SEG " + seg + ": " + now().ToString("F2") + " s (voice " + segLen.ToString("F2") + " s)"); yield return RecStopRoutine(); }
			gfLook = null; gfPlaying = false; gfNoUi = false; recPose = null;
			on = false; FakeInput.On = false; FakeInput.Reset(); recGuideDry = false;
			if (gfCursor != null) gfCursor.gameObject.SetActive(false);
			hbWhat = "idle";
			if (gfBad == 0) Log("PASS: guide film " + Path.GetFileName(script)); else Fail("guide film " + Path.GetFileName(script) + ": " + gfBad + " line(s) went wrong");
		}

		/// <summary>A dry run: the clicks are tried at the picture's size, no frames are kept.</summary>
		static bool recGuideDry;

		static IEnumerator GfSeq(params IEnumerator[] parts) { foreach (IEnumerator p in parts) if (p != null) yield return p; }
		/// <summary>What the game sees under the pretend mouse, topmost first (a button that does not answer).</summary>
		static IEnumerator GfUnder()
		{
			UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
			if (es == null) { Log("GUIDE UNDER: no event system"); yield break; }
			List<UnityEngine.EventSystems.RaycastResult> hits = new List<UnityEngine.EventSystems.RaycastResult>();
			es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = FakeInput.Pos }, hits);
			Log("GUIDE UNDER " + FakeInput.Pos + ": module " + (es.currentInputModule != null ? es.currentInputModule.GetType().Name : "none") + ", menu " + CanvasHelper.ActiveMenu + ", " + hits.Count + " hit(s)");
			foreach (UnityEngine.EventSystems.RaycastResult h in hits.Take(6)) Log("GUIDE UNDER   " + h.gameObject.name + " in " + h.gameObject.transform.root.name + " by " + h.module.GetType().Name + " order " + h.sortingOrder + " depth " + h.depth);
			// (and as players have it: the canvases over the screen again for a moment)
			bool ui = recUi; recUi = false; RecUiRestore(); yield return GfFrames(3); hits.Clear();
			es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = new Vector2(FakeInput.Pos.x * Screen.width / 1920f, FakeInput.Pos.y * Screen.height / 1080f) }, hits);
			foreach (UnityEngine.EventSystems.RaycastResult h in hits.Take(3)) Log("GUIDE UNDER   in play: " + h.gameObject.name + " in " + h.gameObject.transform.root.name);
			recUi = ui; yield return GfFrames(3);
		}
		static IEnumerator GfPress(int b) { FakeInput.Down(b); yield return GfFrames(3); }
		static IEnumerator GfRelease(int b) { FakeInput.Up(b); yield return GfFrames(3); }
		static IEnumerator GfSleep(float s) { for (float end = Time.realtimeSinceStartup + s; Time.realtimeSinceStartup < end; ) { hbProg++; yield return null; } }
		static IEnumerator GfEach(int n, Action<float> each) { for (int i = 1; i <= n; i++) { each(i / (float)n); hbProg++; yield return null; } }
		static IEnumerator GfTap(KeyCode[] keys)
		{
			foreach (KeyCode k in keys) { FakeInput.KeyDown(k); if (k == KeyCode.LeftControl || k == KeyCode.LeftShift) yield return GfFrames(2); }
			yield return GfFrames(3);
			foreach (KeyCode k in keys) FakeInput.KeyUp(k);
			yield return GfFrames(2);
		}
		static IEnumerator GfWheel(float amount, int times)
		{
			for (int i = 0; i < times; i++) { FakeInput.Wheel = amount; FakeInput.WheelFrame = UnityEngine.Time.frameCount + 1; yield return GfFrames(3); }
		}
		static IEnumerator GfWait(string place, float secs, bool gone)
		{
			RectTransform r;
			for (float end = Time.realtimeSinceStartup + secs; Time.realtimeSinceStartup < end; )
			{
				if (GfPlace(place, out r).HasValue != gone) yield break;
				hbProg++; yield return new WaitForSecondsRealtime(0.1f);
			}
			gfBad++; Log("  GUIDE: waited " + secs + " s for '" + place + "'" + (gone ? " to go" : ""));
		}
	}
}
