using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DynamicIslands
{
	/// <summary>The guide video's pretend mouse and keys (12-26, CIGuideFilm): while On, the mod's own code and Unity's UI read these instead of the
	/// real ones, so the editor is filmed as a player uses it, in a minimised Raft and without touching the user's mouse. Off: plain UnityEngine.Input.
	/// Dev builds only (pack.ps1 -Release leaves DevTests*.cs out; the mod then reads UnityEngine.Input and Time again).</summary>
	internal static class FakeInput
	{
		public static bool On;
		/// <summary>In the video's 1920x1080 picture, from its bottom left.</summary>
		public static Vector2 Pos, Delta;
		public static float Wheel; public static int WheelFrame = -1;
		static readonly bool[] held = new bool[3];
		static readonly int[] downAt = { -1, -1, -1 }, upAt = { -1, -1, -1 };
		static readonly Dictionary<KeyCode, int> keyDown = new Dictionary<KeyCode, int>(), keyUp = new Dictionary<KeyCode, int>();
		public static float Unscaled;
		static int unscaledFrame = -1;

		// (set from a coroutine, after this frame's Updates: it counts from the next frame on)
		public static void Down(int b) { held[b] = true; downAt[b] = UnityEngine.Time.frameCount + 1; }
		public static void Up(int b) { held[b] = false; upAt[b] = UnityEngine.Time.frameCount + 1; }
		public static void KeyDown(KeyCode k) { keyDown[k] = UnityEngine.Time.frameCount + 1; keyUp.Remove(k); }
		public static void KeyUp(KeyCode k) { keyUp[k] = UnityEngine.Time.frameCount + 1; }
		public static void Reset()
		{
			for (int i = 0; i < 3; i++) { held[i] = false; downAt[i] = upAt[i] = -1; }
			keyDown.Clear(); keyUp.Clear(); Delta = Vector2.zero; WheelFrame = -1;
		}

		public static bool Button(int b) { int f = UnityEngine.Time.frameCount; return b < 3 && (held[b] ? f >= downAt[b] : downAt[b] >= 0 && f >= downAt[b] && f < upAt[b]); }
		public static bool ButtonDown(int b) { return b < 3 && downAt[b] == UnityEngine.Time.frameCount; }
		public static bool ButtonUp(int b) { return b < 3 && upAt[b] == UnityEngine.Time.frameCount; }
		public static bool Key(KeyCode k)
		{
			int d, u, f = UnityEngine.Time.frameCount;
			return keyDown.TryGetValue(k, out d) && f >= d && (!keyUp.TryGetValue(k, out u) || f < u);
		}
		public static bool KeyIsDown(KeyCode k) { int d; return keyDown.TryGetValue(k, out d) && d == UnityEngine.Time.frameCount; }
		public static bool AnyKeyDown { get { foreach (int d in keyDown.Values) if (d == UnityEngine.Time.frameCount) return true; return ButtonDown(0) || ButtonDown(1); } }

		/// <summary>The clock the windows and the editor's camera read: one video frame a frame while filming (the real one runs on while a frame is written).</summary>
		public static float UnscaledTime
		{
			get
			{
				if (!On) return UnityEngine.Time.unscaledTime;
				if (unscaledFrame < 0) Unscaled = UnityEngine.Time.unscaledTime;
				if (unscaledFrame != UnityEngine.Time.frameCount) { unscaledFrame = UnityEngine.Time.frameCount; Unscaled += UnityEngine.Time.deltaTime; }
				return Unscaled;
			}
		}
		public static void ClockReset() { unscaledFrame = -1; }
	}

	/// <summary>What UnityEngine.Input is to the mod's own code in a dev build: the class of this name in the mod's namespace is found first.</summary>
	internal static class Input
	{
		public static Vector3 mousePosition
		{
			get { return FakeInput.On ? new Vector3(FakeInput.Pos.x * Screen.width / 1920f, FakeInput.Pos.y * Screen.height / 1080f, 0f) : UnityEngine.Input.mousePosition; }
		}
		public static bool anyKeyDown { get { return FakeInput.On ? FakeInput.AnyKeyDown : UnityEngine.Input.anyKeyDown; } }
		public static bool GetKey(KeyCode k) { return FakeInput.On ? FakeInput.Key(k) : UnityEngine.Input.GetKey(k); }
		public static bool GetKeyDown(KeyCode k) { return FakeInput.On ? FakeInput.KeyIsDown(k) : UnityEngine.Input.GetKeyDown(k); }
		public static bool GetMouseButton(int b) { return FakeInput.On ? FakeInput.Button(b) : UnityEngine.Input.GetMouseButton(b); }
		public static bool GetMouseButtonDown(int b) { return FakeInput.On ? FakeInput.ButtonDown(b) : UnityEngine.Input.GetMouseButtonDown(b); }
		public static float GetAxis(string a) { return FakeInput.On ? GetAxisRaw(a) : UnityEngine.Input.GetAxis(a); }
		public static float GetAxisRaw(string a)
		{
			if (!FakeInput.On) return UnityEngine.Input.GetAxisRaw(a);
			if (a == "Mouse X") return FakeInput.Delta.x * 0.1f;
			if (a == "Mouse Y") return FakeInput.Delta.y * 0.1f;
			if (a == "Mouse ScrollWheel") return FakeInput.WheelFrame == UnityEngine.Time.frameCount ? FakeInput.Wheel : 0f;
			return 0f;
		}
	}

	/// <summary>UnityEngine.Time for the mod's own code in a dev build; only the unscaled clock differs, and only while filming.</summary>
	internal static class Time
	{
		public static float captureDeltaTime { get { return UnityEngine.Time.captureDeltaTime; } set { UnityEngine.Time.captureDeltaTime = value; } }
		public static int captureFramerate { get { return UnityEngine.Time.captureFramerate; } set { UnityEngine.Time.captureFramerate = value; } }
		public static float deltaTime { get { return UnityEngine.Time.deltaTime; } }
		public static float fixedDeltaTime { get { return UnityEngine.Time.fixedDeltaTime; } set { UnityEngine.Time.fixedDeltaTime = value; } }
		public static int frameCount { get { return UnityEngine.Time.frameCount; } }
		public static float realtimeSinceStartup { get { return UnityEngine.Time.realtimeSinceStartup; } }
		public static float smoothDeltaTime { get { return UnityEngine.Time.smoothDeltaTime; } }
		public static float time { get { return UnityEngine.Time.time; } }
		public static float timeScale { get { return UnityEngine.Time.timeScale; } set { UnityEngine.Time.timeScale = value; } }
		public static float timeSinceLevelLoad { get { return UnityEngine.Time.timeSinceLevelLoad; } }
		public static float unscaledDeltaTime { get { return FakeInput.On ? UnityEngine.Time.deltaTime : UnityEngine.Time.unscaledDeltaTime; } }
		public static float unscaledTime { get { return FakeInput.UnscaledTime; } }
	}

	/// <summary>The same pretend mouse for Unity's UI (StandaloneInputModule.inputOverride): real hovers, clicks, drags and wheel on every button and list.</summary>
	public class FakeBaseInput : BaseInput
	{
		public override bool mousePresent { get { return true; } }
		public override bool GetMouseButton(int b) { return FakeInput.Button(b); }
		public override bool GetMouseButtonDown(int b) { return FakeInput.ButtonDown(b); }
		public override bool GetMouseButtonUp(int b) { return FakeInput.ButtonUp(b); }
		public override Vector2 mousePosition { get { return FakeInput.Pos; } }
		public override Vector2 mouseScrollDelta { get { return FakeInput.WheelFrame == UnityEngine.Time.frameCount ? new Vector2(0f, FakeInput.Wheel * 10f) : Vector2.zero; } }
		public override bool touchSupported { get { return false; } }
		public override int touchCount { get { return 0; } }
		public override float GetAxisRaw(string a) { return 0f; }
		public override bool GetButtonDown(string b) { return false; }
	}
}

/// <summary>The same for the selection's handles (their code lives in a namespace of its own).</summary>
namespace RuntimeGizmos
{
	internal static class Input
	{
		public static UnityEngine.Vector3 mousePosition { get { return DynamicIslands.Input.mousePosition; } }
		public static bool GetKey(UnityEngine.KeyCode k) { return DynamicIslands.Input.GetKey(k); }
		public static bool GetKeyDown(UnityEngine.KeyCode k) { return DynamicIslands.Input.GetKeyDown(k); }
		public static bool GetMouseButtonDown(int b) { return DynamicIslands.Input.GetMouseButtonDown(b); }
		public static bool GetMouseButtonUp(int b) { return DynamicIslands.FakeInput.On ? DynamicIslands.FakeInput.ButtonUp(b) : UnityEngine.Input.GetMouseButtonUp(b); }
		public static float GetAxis(string a) { return DynamicIslands.Input.GetAxis(a); }
	}
}
