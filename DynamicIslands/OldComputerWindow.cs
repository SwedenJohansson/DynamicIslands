using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The screen of an old computer, over the whole of ours: PcOs draws it as 640 x 480 dots, shown in whole times (2 on a 1080 or 1440 screen) so that every dot is sharp.
	/// Mouse and keys go to PcOs; Esc steps away (what isn't saved is, PcDocument.Left). It closes too when the player is hit, falls or is carried off. Nothing runs while it is closed.
	/// </summary>
	public sealed class OldComputerWindow : MonoBehaviour, IPcHost, IPcMore
	{
		static OldComputerWindow instance;
		public static bool IsOpen { get { return instance != null && instance.gameObject.activeSelf; } }
		public static int ClosedFrame { get; private set; } = -9;
		/// <summary>The one the player sits at (or sat at last), what it keeps, and what runs on it.</summary>
		public static OldComputer At { get { return instance != null ? instance.at : null; } } internal static OldComputers.Machine Seat { get { return instance != null ? instance.seat : null; } } public static PcOs Os { get { return instance != null ? instance.os : null; } }
		/// <summary>Tests: the mouse and the keyboard are left alone; milliseconds of our own in the last frame, and the most dots drawn at once.</summary>
		internal static bool TestHands; internal static float LastMs; internal static int Times { get { return instance != null ? instance.times : 0; } }

		OldComputer at; OldComputers.Machine seat; PcOs os; int offs; Texture2D picture; RenderTexture twice; RawImage screen, edge, hand; Texture2D edgePicture; Text hint; readonly Dictionary<string, Texture2D> hands = new Dictionary<string, Texture2D>();
		int wideThen, highThen, times; float scale, openedAt, health; Rect place; string shownHand = "?"; bool over;

		#region Built once

		const int EdgeX = 26, EdgeTop = 18, EdgeBottom = 32;
		static void Build()
		{
			Canvas c = UIKit.CreateCanvas("CustomIslands_OldComputer", 505); DontDestroyOnLoad(c.gameObject); CanvasScaler s = c.GetComponent<CanvasScaler>(); if (s != null) { s.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; s.scaleFactor = 1f; } c.pixelPerfect = false;
			instance = c.gameObject.AddComponent<OldComputerWindow>(); instance.Fill(c.transform); c.gameObject.SetActive(false);
		}
		static RawImage Piece(string name, Transform on, Texture t) { RectTransform r = UIKit.Rect(name, on); var i = r.gameObject.AddComponent<RawImage>(); i.texture = t; i.raycastTarget = false; return i; }
		void Fill(Transform on)
		{
			RectTransform dim = UIKit.Rect("Dim", on); UIKit.Stretch(dim, 0f, 0f, 0f, 0f); dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, .78f);
			picture = new Texture2D(PcOs.W, PcOs.H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "CI_ComputerWindow", hideFlags = HideFlags.DontUnloadUnusedAsset };
			var e = new PcScreen(PcOs.W + 2 * EdgeX, PcOs.H + EdgeTop + EdgeBottom); PcArt.Case(e, EdgeX, EdgeTop); edgePicture = new Texture2D(e.W, e.H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "CI_ComputerCase", hideFlags = HideFlags.DontUnloadUnusedAsset }; edgePicture.SetPixelData(e.Px, 0); edgePicture.Apply(false);
			edge = Piece("Case", on, edgePicture); edge.uvRect = new Rect(0f, 1f, 1f, -1f); screen = Piece("Screen", on, picture); screen.uvRect = new Rect(0f, 1f, 1f, -1f); hand = Piece("Hand", on, null); hand.uvRect = new Rect(0f, 1f, 1f, -1f);
			hint = UIKit.Label(on, "Esc: step away from the computer", 15, Color.white, TextAnchor.LowerRight, FontStyle.Normal, "Hint"); hint.raycastTarget = false; hint.horizontalOverflow = HorizontalWrapMode.Wrap; hint.verticalOverflow = VerticalWrapMode.Overflow;
		}
		Texture2D HandOf(string name) { Texture2D t; if (hands.TryGetValue(name, out t)) return t; PcScreen s = PcArt.Hand(name); t = new Texture2D(s.W, s.H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset }; t.SetPixelData(s.Px, 0); t.Apply(false); return hands[name] = t; }

		/// <summary>As large as fits in whole times; on a small screen smaller than twice, then softly from a doubled picture.</summary>
		void Lay()
		{
			wideThen = Screen.width; highThen = Screen.height; float k = Mathf.Min(wideThen / (float)PcOs.W, highThen / (PcOs.H + 28f)); times = Mathf.FloorToInt(k + .001f); scale = times >= 2 ? times : Mathf.Max(.5f, k);
			if (times < 2) { if (twice == null) twice = new RenderTexture(PcOs.W * 2, PcOs.H * 2, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, name = "CI_ComputerTwice" }; screen.texture = twice; Graphics.Blit(picture, twice); } else screen.texture = picture;
			float w = Mathf.Round(PcOs.W * scale), h = Mathf.Round(PcOs.H * scale), x = Mathf.Round((wideThen - w) / 2f), low = Mathf.Max(0f, highThen - h), y = Mathf.Round(Mathf.Min(low / 2f + 7f * scale, Mathf.Max(low - EdgeTop * scale, low / 2f))); place = new Rect(x, y, w, h);
			Put(screen, x, y, w, h); Put(edge, x - EdgeX * scale, y - EdgeBottom * scale, edgePicture.width * scale, edgePicture.height * scale); shownHand = "?";
			// (in the dark beside the case; where there is no room for that, on the case's own lower edge: never over the glass)
			float right = wideThen - (x + w + EdgeX * scale), edgeH = Mathf.Min(y, EdgeBottom * scale); bool beside = right >= 80f; hint.color = beside ? new Color(1f, 1f, 1f, .7f) : new Color(.23f, .2f, .16f, 1f); hint.alignment = beside ? TextAnchor.LowerRight : TextAnchor.MiddleRight; hint.fontSize = beside ? 15 : Mathf.Clamp((int)(edgeH * .6f), 9, 15);
			RectTransform hr = hint.rectTransform; hr.anchorMin = hr.anchorMax = hr.pivot = new Vector2(1f, 0f); hr.anchoredPosition = beside ? new Vector2(-10f, 10f) : new Vector2(-Mathf.Max(8f, right + 8f), y - edgeH); hr.sizeDelta = beside ? new Vector2(Mathf.Min(right - 20f, 260f), 90f) : new Vector2(300f, edgeH); HintClear = beside ? wideThen - 10f - hr.sizeDelta.x >= x + w + EdgeX * scale : edgeH >= 9f;
		}
		/// <summary>Tests: the line about Esc lies over neither the glass nor half the case.</summary>
		internal static bool HintClear;
		static void Put(RawImage i, float x, float y, float w, float h) { RectTransform r = i.rectTransform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = Vector2.zero; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); }

		#endregion

		#region Sitting down and getting up

		/// <summary>The player here sits down at this one. False: it can't be now.</summary>
		public static bool OpenFor(OldComputer c)
		{
			OldComputers.Machine m = c != null ? c.State : null; Network_Player me = RAPI.GetLocalPlayer(); if (m == null || me == null || IsOpen || m.User != 0 && m.User != OldComputers.Me) return false; if (instance == null) Build(); OldComputerWindow w = instance;
			// (what I had open on it is still there, unless it was shut down since)
			bool lit = m.Shining; if (w.os == null || w.seat != m || w.os.Data != m.Data || w.offs != m.Offs) { w.os = new PcOs(w, m.Data, UnityEngine.Random.Range(1, int.MaxValue)); if (lit) w.os.Awake(); } else { w.os.Awake(); w.os.Reread(); w.os.Dirty(); }
			w.at = c; w.seat = m; w.offs = m.Offs; w.health = Health(me); w.openedAt = Time.unscaledTime; w.held = null; w.down[0] = w.down[1] = w.down[2] = false; w.gameObject.SetActive(true); w.Lay(); if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null); ModCursor.Take(w); OldComputers.Open(m); w.Show(true); return true;
		}
		public static void Close(bool off = false, bool taken = false)
		{
			if (!IsOpen) return; OldComputerWindow w = instance; try { w.os.Leave(); if (!off) { w.os.Dirty(); w.os.Tick(0f); if (w.at != null) w.at.Leave(w.os.Screen.Px); } } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [computer] Leaving it: " + e); }
			OldComputerSound.Tune(-1); w.gameObject.SetActive(false); ClosedFrame = Time.frameCount; Cursor.visible = true; ModCursor.Give(w); if (!taken && w.seat != null) OldComputers.Close(w.seat, off); if (off) w.os = null; else w.offs = w.seat != null ? w.seat.Offs : 0;
		}
		/// <summary>The world is left: nothing is kept in here.</summary>
		internal static void Forget() { OldComputerSound.Tune(-1); if (IsOpen) { instance.gameObject.SetActive(false); ClosedFrame = Time.frameCount; Cursor.visible = true; ModCursor.Give(instance); } if (instance != null) { instance.os = null; instance.at = null; instance.seat = null; } facts = null; }
		/// <summary>What this one keeps (null: what the world keeps) was changed by somebody else.</summary>
		internal static void Reread(OldComputers.Machine m) { if (instance != null && instance.os != null && (m == null || m == instance.seat)) { instance.os.Reread(); instance.os.Dirty(); } }
		internal static void Heard(string program, string from, string text) { if (instance != null && instance.os != null && IsOpen) instance.os.Heard(program, from, text); }
		static float Health(Network_Player me) { try { return me.Stats.stat_health.Value; } catch { return 100f; } }

		/// <summary>Why the player can't sit there any longer; null: he can.</summary>
		string Torn()
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (!LoadSceneManager.IsGameSceneLoaded || me == null) return "gone"; if (at == null || !at.Placed) return "taken down"; if (Players.Down(me)) return "down"; if ((me.transform.position - at.transform.position).sqrMagnitude > 3.8f * 3.8f) return "too far"; float h = Health(me); bool hit = h < health - 1.5f; health = h; return hit ? "hit" : null;
		}

		#endregion

		#region Every frame while it is open

		static readonly KeyCode[] keys = { KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown, KeyCode.Delete, KeyCode.Backspace, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Tab, KeyCode.F2 }; static readonly PcKey[] means = { PcKey.Left, PcKey.Right, PcKey.Up, PcKey.Down, PcKey.Home, PcKey.End, PcKey.PageUp, PcKey.PageDown, PcKey.Delete, PcKey.Back, PcKey.Enter, PcKey.Enter, PcKey.Tab, PcKey.F2 };
		static readonly KeyCode[] controls = { KeyCode.Z, KeyCode.Y, KeyCode.S, KeyCode.O, KeyCode.N, KeyCode.C, KeyCode.X, KeyCode.V, KeyCode.A }; static readonly PcKey[] controlMeans = { PcKey.Undo, PcKey.Redo, PcKey.Save, PcKey.Open, PcKey.New, PcKey.Copy, PcKey.Cut, PcKey.Paste, PcKey.All };
		KeyCode? held; float again; readonly bool[] down = new bool[3]; readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();

		/// <summary>Tests: this thread's own processor time in ms (Cpu, set by them) in the last frame, and when in it the questions to the world and the drawing were done.</summary>
		internal static Func<double> Cpu; internal static float LastOwn, PartAsked, PartDrawn;

		void Update()
		{
			string why = Torn(); if (why != null) { Close(); return; } bool early = Time.unscaledTime - openedAt < .2f; if (EscKey.Down(this) && !early) { if (!os.Escape()) { Close(); return; } }
			if (Screen.width != wideThen || Screen.height != highThen) Lay(); watch.Reset(); watch.Start(); double cpu = Cpu != null ? Cpu() : 0; PartAsked = PartDrawn = 0f; try { if (!TestHands && !early) Hands(); if (!IsOpen) return; LearnMore(); PartAsked = (float)watch.Elapsed.TotalMilliseconds; bool changed = os.Tick(Time.unscaledDeltaTime); PartDrawn = (float)watch.Elapsed.TotalMilliseconds; Show(changed); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [computer] " + e); os = null; seat.Offs++; Close(false); }
			LastMs = (float)watch.Elapsed.TotalMilliseconds; if (Cpu != null) LastOwn = (float)(Cpu() - cpu);
		}
		/// <summary>The dot under the mouse, and whether it is over the glass.</summary>
		Vector2Int Dot(Vector3 m) { over = place.Contains(new Vector2(m.x, m.y)); return new Vector2Int(Mathf.Clamp((int)((m.x - place.x) / scale), 0, PcOs.W - 1), Mathf.Clamp((int)((place.yMax - m.y) / scale), 0, PcOs.H - 1)); }
		internal static string Placing { get { OldComputerWindow w = instance; Vector2 c = w.place.center; return w.times + " times, at " + w.place + " of " + Screen.width + "x" + Screen.height + ", the middle is dot " + w.Dot(c); } }
		void Hands()
		{
			Vector3 m = Input.mousePosition; Vector2Int d = Dot(m); int x = d.x, y = d.y; if (x != os.MouseX || y != os.MouseY) os.MouseMove(x, y);
			os.Shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); for (int b = 0; b < 3; b++) { if (over && Input.GetMouseButtonDown(b)) { down[b] = true; os.MouseDown(x, y, b); } else if (down[b] && !Input.GetMouseButton(b)) { down[b] = false; os.MouseUp(x, y, b); } if (os == null || !IsOpen) return; } for (int i = 0; i < 4; i++) os.Held[i] = Input.GetKey(keys[i]); float wheel = UnityEngine.Input.mouseScrollDelta.y; if (wheel != 0f) os.MouseWheel(wheel > 0f ? 1 : -1);
			bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr), ctrl = (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && !alt;
			foreach (char c in UnityEngine.Input.inputString) if (!char.IsControl(c) && !ctrl) { os.Type(c); if (!IsOpen) return; }
			if (ctrl) for (int i = 0; i < controls.Length; i++) if (Input.GetKeyDown(controls[i])) os.Press(controlMeans[i]); if (!IsOpen) return;
			for (int i = 0; i < keys.Length; i++) if (Input.GetKeyDown(keys[i])) { held = keys[i]; again = Time.unscaledTime + .4f; os.Press(Meant(i, ctrl)); if (!IsOpen) return; }
			if (held.HasValue) { if (!Input.GetKey(held.Value)) held = null; else if (Time.unscaledTime >= again) { again = Time.unscaledTime + .035f; os.Press(Meant(Array.IndexOf(keys, held.Value), ctrl)); } }
		}
		static PcKey Meant(int i, bool ctrl) { PcKey k = means[i]; return !ctrl ? k : k == PcKey.Left ? PcKey.WordLeft : k == PcKey.Right ? PcKey.WordRight : k == PcKey.Home ? PcKey.Top : k == PcKey.End ? PcKey.Bottom : k; }
		void Show(bool changed)
		{
			if (os == null) return; if (changed) { picture.SetPixelData(os.Screen.Px, 0); picture.Apply(false); if (times < 2) Graphics.Blit(picture, twice); }
			string h = over || TestHands ? os.Hand : null; if (h != shownHand) { shownHand = h; hand.enabled = h != null; if (h != null) { hand.texture = HandOf(h); } } if (h == null) return; int[] hot = PcArt.HotOf(h); Texture t = hand.texture; Put(hand, place.x + (os.MouseX - hot[0]) * scale, place.yMax - (os.MouseY - hot[1] + t.height) * scale, t.width * scale, t.height * scale);
		}
		/// <summary>Its own hand is the mouse over the glass (Raft shows the arrow again now and then).</summary>
		void LateUpdate() { bool want = !over && !TestHands; if (Cursor.visible != want) Cursor.visible = want; }

		#endregion

		#region What the computer asks of the world

		static int minute = -1; static string minuteSays;
		string IPcHost.Clock { get { float h = GapBehaviours.Hour; if (h < 0f) h = 12f; int m = (int)(h * 60f) % 1440; if (m != minute) { minute = m; minuteSays = (m / 60).ToString("00") + ":" + (m % 60).ToString("00"); } return minuteSays; } }
		string IPcHost.Player { get { return PcData.Name(PrivateStorage.NameOf(OldComputers.Me)); } }
		void IPcHost.Sound(PcSound s) { if (os != null) OldComputerSound.Play(s, os.Data.Set); else if (seat != null) OldComputerSound.Play(s, seat.Data.Set); }
		void IPcHost.Changed(string part) { if (seat != null) OldComputers.Changed(seat, part); }
		void IPcHost.Scored(string board, int value) { OldComputers.Scored(board, value); }
		string IPcHost.Pasted() { try { return GUIUtility.systemCopyBuffer ?? ""; } catch { return ""; } }
		void IPcHost.Copied(string text) { try { GUIUtility.systemCopyBuffer = text; } catch { } }
		string IPcHost.Kept(string key) { return OldComputers.Kept(key); }
		void IPcHost.Keep(string key, string text) { OldComputers.Keep(key, text); }
		void IPcHost.Tell(string program, string text) { OldComputers.Tell(program, text); }
		void IPcHost.SwitchedOff() { Close(true); }

		List<string> IPcMore.Names() { return Players.All.Where(p => p != null && p.steamID.Id != OldComputers.Me).Select(p => PcData.Name(PrivateStorage.NameOf(p.steamID.Id))).Distinct().ToList(); }
		List<PcPlace> IPcMore.Places() { int n = 0; return OldComputers.Machines.OrderBy(m => m.Index).Select(m => new PcPlace { Index = m.Index, Number = ++n, User = m.User != 0 ? PcData.Name(PrivateStorage.NameOf(m.User)) : "", Here = m == seat }).ToList(); }
		string IPcMore.Send(uint to, PcFile f, bool wall) { OldComputers.Machine m = OldComputers.Of(to); if (m == null) return "It isn't there any longer."; PcFile c = f.Copy(); c.Id = m.Data.NextId; string no = m.Data.NoRoom(c); if (no != null) return "Its disk is full."; OldComputers.Give(to, f, wall); return null; }
		void IPcMore.Play(int tune) { OldComputerSound.Tune(tune); }
		float IPcMore.Playing { get { return OldComputerSound.TuneAt(os != null ? os.Data.Set : null); } }

		// (one of them a frame, and only while somebody looks; out of Raft's own lists: FindObjectsOfType took 40 ms)
		static string[][] facts; static float factsAt = -9f, wanted; static int asked;
		List<string[]> IPcHost.Facts() { wanted = Time.unscaledTime; if (facts == null) { facts = new string[Asks.Length][]; asked = 0; } while (asked < Asks.Length) Learn(); return facts.Where(f => f != null).ToList(); }
		/// <summary>Tests: what they say now, one after the other.</summary>
		internal static List<string[]> AllFacts() { return Asks.Select(a => { string s; try { s = a.Value(); } catch (Exception e) { s = "(" + e.Message + ")"; } return new[] { a.Key, s ?? "" }; }).ToList(); }
		static void Learn() { int i = asked++; if (asked == Asks.Length) factsAt = Time.unscaledTime; try { string s = Asks[i].Value(); facts[i] = s != null ? new[] { Asks[i].Key.Split(':')[0], Asks[i].Key.Split(':')[1], s } : null; } catch (Exception) { facts[i] = null; } }
		static void LearnMore() { if (facts == null) { facts = new string[Asks.Length][]; asked = 0; } if (asked < Asks.Length) { Learn(); return; } float now = Time.unscaledTime; if ((now - factsAt > 2.5f || now < factsAt) && now - wanted < 4f && now >= wanted) asked = 0; }
		static string N(int i) { return i.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture); }
		static KeyValuePair<string, Func<string>> A(string what, Func<string> f) { return new KeyValuePair<string, Func<string>>(what, f); }
		static readonly KeyValuePair<string, Func<string>>[] Asks = {
			A("found:Foundations", () => N(BlockCreator.GetPlacedBlocks().Count(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName.IndexOf("Foundation", StringComparison.Ordinal) >= 0))), A("block:Everything built on them", () => N(BlockCreator.GetPlacedBlocks().Count(b => b != null)) + " pieces"), A("sun:Days at sea", () => N(WorldManager.DayCounter)),
			A("people:Crew", () => { List<string> p = Players.All.Where(x => x != null).Select(x => PcData.Name(PrivateStorage.NameOf(x.steamID.Id))).ToList(); return p.Count + ": " + string.Join(", ", p.ToArray()); }),
			A("animal:Animals on board", () => N(NetworkIDManager.GetNetworkdIDs<AI_NetworkBehaviour>().Count(a => { var d = a as AI_NetworkBehaviour_Domestic; return d != null && d.IsTamed; }))), A("snake:Fish in tanks", () => { int f = AquaWorld.Tanks.Sum(t => t.Fish.Count); return f > 0 ? N(f) : null; }), A("shark:Sharks under the raft", () => "1, as always") };

		#endregion
	}
}
