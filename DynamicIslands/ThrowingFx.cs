using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What is seen of a thrown balloon or pie (Throwing): the thing in the air, the burst, a wet patch or cream on what it hit (hangs on that and is gone after
	/// some seconds), cream on a player's face, water that drips off him, and drops or cream round the edges of the hit player's own screen. All of it is only
	/// looks and is made on each machine; nothing of it is saved.
	/// </summary>
	public static class ThrowingFx
	{
		static float awake;
		internal static bool Busy { get { return splats.Count > 0 || faces.Count > 0 || drips.Count > 0 || bits.Count > 0 || Time.time < awake; } }
		internal static void Wake(float seconds) { awake = Mathf.Max(awake, Time.time + seconds); }
		static bool Far(Vector3 at) { Camera c = Camera.main; return c == null || (c.transform.position - at).sqrMagnitude > 70f * 70f; }
		static float R(float a, float b) { return UnityEngine.Random.Range(a, b); }

		#region In the air

		static MaterialPropertyBlock tint;
		internal static GameObject Body(Throwing.Fly f)
		{
			Throwing.Listen(); var go = new GameObject("CI_Thrown"); GearPart p = FishPart.Hang(go.transform, f.IsPie ? Throwing.PieModel : Throwing.BalloonModel, f.IsPie ? .2f : .25f).GetComponentInChildren<GearPart>(true);
			if (!f.IsPie && p != null) { if (tint == null) tint = new MaterialPropertyBlock(); tint.SetColor("_Color", Throwing.Colours[f.Colour]); p.GetComponent<Renderer>().SetPropertyBlock(tint); } Build(); return go;
		}

		internal static void Pose(Throwing.Fly f)
		{
			if (f.Body == null) return; Vector3 way = f.Way(f.T); if (way.sqrMagnitude < 0.01f) way = Vector3.forward; Transform t = f.Body.transform; Vector3 hand = f.Hand * Mathf.Clamp01(1f - f.T / 0.22f); if (f.Aboard && PetBody.Pivot != null) hand = PetBody.Pivot.rotation * hand;
			t.position = f.Place(f.T) + hand; Quaternion fly = Quaternion.LookRotation(way.normalized, Mathf.Abs(way.normalized.y) > 0.98f ? Vector3.forward : Vector3.up);
			// (a pie flies cream first, turning like a wheel; a balloon tumbles, its water pulled long and flat in turn)
			if (f.IsPie) t.rotation = fly * Quaternion.Euler(78f, 0f, 0f) * Quaternion.Euler(0f, f.T * 260f, 0f);
			else { t.rotation = fly * Quaternion.Euler(f.T * 330f + 40f, 0f, 25f); float w = 0.09f * Mathf.Sin(f.T * 19f) * Mathf.Exp(-f.T * 0.8f); t.localScale = new Vector3(1f - w, 1f + w, 1f - w); }
		}

		#endregion

		#region The burst

		static readonly Color drop = new Color(0.62f, 0.84f, 0.98f, 0.85f), mist = new Color(0.86f, 0.95f, 1f, 0.35f), cream = new Color(1f, 0.97f, 0.89f, 1f), crumb = new Color(0.80f, 0.54f, 0.24f, 1f);

		internal static void Burst(bool pie, int colour, Throwing.What what, Vector3 at, Vector3 n, Vector3 way, Network_Player who)
		{
			Throwing.Listen(); if (Far(at)) return; bool sea = what == Throwing.What.Sea; Vector3 back = (n + Vector3.Reflect(way, n) * 0.5f).normalized, from = at + n * 0.06f;
			if (pie)
			{
				MonsterSounds.Play("event:/char/salve_apply|1|0.75", at, 1f); MonsterSounds.Play(sea ? "event:/exploring/obstacles/watersplash_small|0.7|1.1" : "event:/crafting/add_ingredient|0.9|0.8", at, 1f);
				for (int i = 0; i < 20; i++) MonsterFx.Emit(MonsterFx.Bits, from, back * R(0.6f, 2.6f) + UnityEngine.Random.insideUnitSphere * 2.2f, i % 5 == 0 ? crumb : cream, i % 5 == 0 ? R(0.02f, 0.05f) : R(0.04f, 0.11f), R(0.4f, 0.8f));
			}
			else
			{
				MonsterSounds.Play("event:/exploring/obstacles/watersplash_small|1|" + (sea ? "1" : "1.25"), at, 1f);
				for (int i = 0; i < 34; i++) MonsterFx.Emit(MonsterFx.Bits, from, back * R(0.8f, 3.4f) + UnityEngine.Random.insideUnitSphere * 3f + Vector3.up * R(0f, 1.4f), drop, R(0.02f, 0.075f), R(0.35f, 0.8f));
				for (int i = 0; i < 6; i++) MonsterFx.Emit(MonsterFx.Puffs, from, back * R(0.2f, 1f) + UnityEngine.Random.insideUnitSphere * 0.7f, mist, R(0.18f, 0.4f), R(0.25f, 0.5f));
				Color rubber = Throwing.Colours[colour]; for (int i = 0; i < 5; i++) MonsterFx.Emit(MonsterFx.Bits, from, back * R(0.5f, 2f) + UnityEngine.Random.insideUnitSphere * 1.5f, rubber, R(0.03f, 0.06f), R(0.6f, 1f));
			}
			if (sea) for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; MonsterFx.Emit(MonsterFx.Bits, at, new Vector3(Mathf.Cos(a) * 0.9f, R(1.8f, 3.2f), Mathf.Sin(a) * 0.9f), drop, R(0.04f, 0.09f), 0.8f); }
			if (what == Throwing.What.Ground) Splat(pie, at, n); if (who == null) return; if (pie) Face(who); else { drips.RemoveAll(x => x.Of == who); drips.Add(new Drip { Of = who, Until = Time.time + 3f }); }
		}

		sealed class Drip { public Network_Player Of; public float Until, Next; }
		static readonly List<Drip> drips = new List<Drip>();
		static void Dripping()
		{
			for (int i = drips.Count - 1; i >= 0; i--)
			{
				Drip d = drips[i]; if (d.Of == null || Time.time > d.Until) { drips.RemoveAt(i); continue; } if (Time.time < d.Next || (d.Of.IsLocalPlayer && !ViewLayer.Outside(d.Of))) continue; d.Next = Time.time + 0.06f; float a = R(0f, 6.28f);
				MonsterFx.Emit(MonsterFx.Bits, d.Of.FeetPosition + new Vector3(Mathf.Cos(a) * 0.22f, R(0.7f, 1.6f), Mathf.Sin(a) * 0.22f), Vector3.down * 0.3f, drop, R(0.015f, 0.04f), 0.6f);
			}
		}

		#endregion

		#region On floors and walls

		public const float PieStays = 13f, WaterStays = 7f, Goes = 2.5f; const int MostSplats = 40;
		sealed class Mark { public GameObject Go; public Transform On; public Vector3 At; public Quaternion Turn; public bool IsPie, HadOn; public float T, Size, Slide; public Mesh Own; public Renderer Look; }
		static readonly List<Mark> splats = new List<Mark>();
		internal static int Splats { get { return splats.Count; } } internal static int Faces { get { return faces.Count; } }

		static Material wet; static Texture2D wetPicture;
		static void Splat(bool pie, Vector3 at, Vector3 n)
		{
			RaycastHit h; if (!Physics.Raycast(at + n * 0.25f, -n, out h, 0.7f, Throwing.Solid, QueryTriggerInteraction.Ignore) || h.collider.GetComponentInParent<Network_Player>() != null || h.collider.GetComponentInParent<AI_NetworkBehaviour>() != null) return;
			while (splats.Count >= MostSplats) Drop(0); var go = new GameObject(pie ? "CI_CreamSplat" : "CI_WetSplat"); Transform on = h.collider.transform; float turn = R(0f, 360f); bool wall = Mathf.Abs(h.normal.y) < 0.6f;
			go.transform.position = h.point; go.transform.rotation = Quaternion.FromToRotation(Vector3.up, h.normal) * Quaternion.Euler(0f, turn, 0f); var m = new Mark { Go = go, On = on, HadOn = true, IsPie = pie, Size = pie ? R(0.46f, 0.58f) : 1f, Slide = pie && wall ? R(0.10f, 0.22f) : 0f };
			if (pie) { FishPart.Hang(go.transform, "ThrowSplat", 1f); go.transform.localScale = Vector3.one * m.Size; }
			else m.Own = Drape(go, h, turn, out m.Look);
			m.At = on.InverseTransformPoint(go.transform.position); m.Turn = Quaternion.Inverse(on.rotation) * go.transform.rotation; splats.Add(m);
		}

		/// <summary>Water lies as the ground does: a small net let down on it, its picture dark where it is wet.</summary>
		static Mesh Drape(GameObject go, RaycastHit h, float turn, out Renderer look)
		{
			const int N = 8; const float Half = 0.52f; Vector3 n = h.normal; var v = new Vector3[N * N]; var uv = new Vector2[N * N]; var c = new Color[N * N]; var t = new List<int>(); Transform g = go.transform; Quaternion back = Quaternion.Inverse(g.rotation);
			for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
			{
				int i = y * N + x; float a = x / (N - 1f), b = y / (N - 1f); Vector3 p = h.point + g.right * ((a - 0.5f) * 2f * Half) + g.forward * ((b - 0.5f) * 2f * Half); uv[i] = new Vector2(a, b); RaycastHit q; bool on = Physics.Raycast(p + n * 0.22f, -n, out q, 0.44f, Throwing.Solid, QueryTriggerInteraction.Ignore) && Vector3.Dot(q.normal, n) > 0.3f;
				v[i] = back * ((on ? q.point + q.normal * 0.012f : p + n * 0.012f) - g.position); c[i] = new Color(1f, 1f, 1f, on ? 1f : 0f); if (x > 0 && y > 0) t.AddRange(new[] { i, i - 1, i - N - 1, i, i - N - 1, i - N });
			}
			var m = new Mesh { name = "CI_Wet", vertices = v, uv = uv, colors = c, triangles = t.ToArray() }; m.RecalculateBounds(); go.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = go.AddComponent<MeshRenderer>(); Build(true); r.sharedMaterial = wet; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; look = r; return m;
		}

		static void Drop(int i) { Mark m = splats[i]; splats.RemoveAt(i); if (m.Go != null) UnityEngine.Object.Destroy(m.Go); if (m.Own != null) UnityEngine.Object.Destroy(m.Own); }
		static MaterialPropertyBlock fade;
		static void Lying(float dt)
		{
			for (int i = splats.Count - 1; i >= 0; i--)
			{
				Mark m = splats[i]; m.T += dt; float left = (m.IsPie ? PieStays : WaterStays) + Goes - m.T; if (left <= 0f || m.Go == null || m.On == null || !m.On.gameObject.activeInHierarchy) { Drop(i); continue; }
				float gone = Mathf.Clamp01(1f - left / Goes), young = Mathf.Clamp01(m.T / 0.12f); Transform g = m.Go.transform; g.position = m.On.TransformPoint(m.At) + Vector3.down * (m.Slide * Mathf.SmoothStep(0f, 1f, m.T / PieStays)); g.rotation = m.On.rotation * m.Turn;
				if (m.IsPie) { float s = m.Size * Mathf.Lerp(0.55f, 1f, young) * (1f - 0.75f * gone * gone); g.localScale = new Vector3(s, m.Size * Mathf.Lerp(1.5f, 1f, young) * (1f - 0.97f * gone), s); }
				else { if (fade == null) fade = new MaterialPropertyBlock(); fade.SetColor("_Color", new Color(1f, 1f, 1f, young * (1f - gone))); m.Look.SetPropertyBlock(fade); }
			}
		}

		#endregion

		#region On a face

		public const float FaceStays = 10f; sealed class Cream { public Network_Player Of; public GearPart Part; public Matrix4x4 Rest; public float T, Late; }
		static readonly List<Cream> faces = new List<Cream>();
		/// <summary>Somebody has a pie in the hand: what it leaves is read before it is thrown (read when it hit, the first cream came late).</summary>
		internal static void Ready() { MonsterLooks.Want("ThrowFace", true); MonsterLooks.Want("ThrowSplat", true); }
		static void Face(Network_Player who)
		{
			Cream old = faces.FirstOrDefault(f => f.Of == who); if (old != null && old.Part != null) { old.T = 0f; return; } if (old != null) faces.Remove(old);
			Transform head; Matrix4x4 rest; Renderer like; if (!MonsterGearParts.Head(who, out head, out rest, out like)) { Throwing.Once("cream on a face", new Exception("no head")); return; }
			// (the whole body, also while its own player sees only his arms: those are drawn by the hands' camera)
			SkinnedMeshRenderer body = who.currentModel != null ? who.currentModel.fullBodyMesh : null; if (body != null) { like = body; Transform b = body.bones.FirstOrDefault(x => x != null && x.name == "DEF-head"); if (b != null) head = b; }
			faces.Add(new Cream { Of = who, Part = GearPart.Hang(head, "ThrowFace", null, like), Rest = rest }); ViewLayer.Worn(faces[faces.Count - 1].Part.gameObject, who, "DEF-head", null, false, true); Worn(0f);
		}
		/// <summary>The middle of the cream in the player's rest pose.</summary>
		static readonly Vector3 nose = new Vector3(0f, 1.59f, 0.09f);
		/// <summary>Tests: where a player's nose is now and which way he looks.</summary>
		internal static bool Nose(Network_Player p, out Vector3 at, out Vector3 front)
		{
			at = front = Vector3.zero; Cream f = faces.FirstOrDefault(x => x.Of == p); Transform head; Matrix4x4 rest; Renderer like; if (!MonsterGearParts.Head(p, out head, out rest, out like)) return false; if (f != null && f.Part != null) head = f.Part.transform.parent;
			at = head.TransformPoint(rest.MultiplyPoint3x4(nose)); front = head.TransformDirection(rest.MultiplyVector(Vector3.forward)).normalized; return true;
		}
		/// <summary>Tests: why the cream on this player's face isn't seen by the camera (null: it is).</summary>
		internal static string FaceHidden(Network_Player p, Camera c)
		{
			Cream f = faces.FirstOrDefault(x => x.Of == p); if (f == null || f.Part == null) return "none"; Renderer r = f.Part.GetComponent<Renderer>(); if (!f.Part.Shown || r == null) return "no model"; if (!r.enabled || r.forceRenderingOff || !f.Part.gameObject.activeInHierarchy) return "off"; if ((c.cullingMask & 1 << f.Part.gameObject.layer) == 0) return "on layer " + LayerMask.LayerToName(f.Part.gameObject.layer);
			Vector3 at, front; Nose(p, out at, out front); float d = Vector3.Distance(r.bounds.center, at); return d > 0.2f ? d.ToString("F2") + " m from the nose" : null;
		}
		static void Worn(float dt)
		{
			for (int i = faces.Count - 1; i >= 0; i--)
			{
				Cream f = faces[i]; if (f.Part != null && !f.Part.Shown && f.Late < 5f) f.Late += dt; else f.T += dt; if (f.Part == null || f.Of == null || f.T > FaceStays) { if (f.Part != null) UnityEngine.Object.Destroy(f.Part.gameObject); faces.RemoveAt(i); continue; }
				// (sits, then slides down a little and wears off)
				float gone = Mathf.Clamp01((f.T - (FaceStays - 2f)) / 2f), young = Mathf.Clamp01(f.T / 0.1f), s = Mathf.Lerp(0.6f, 1f, young) * (1f - 0.55f * gone * gone); Matrix4x4 m = f.Rest * Matrix4x4.Translate(nose + new Vector3(0f, -0.035f * gone, -0.075f * gone)) * Matrix4x4.Scale(Vector3.one * s) * Matrix4x4.Translate(-nose);
				Transform t = f.Part.transform; t.localPosition = m.GetColumn(3); t.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)); t.localScale = m.lossyScale;
			}
		}

		#endregion

		#region On one's own screen

		sealed class Bit { public RawImage Im; public Vector2 At; public float Down, Size, T, Life, Alpha; public bool IsCream; }
		static readonly List<Bit> bits = new List<Bit>(); static Canvas canvas;
		public const float CreamStays = 4.6f, DropsStay = 3f;
		/// <summary>Of the screen's height and width: this middle part is never covered by cream.</summary>
		internal const float ClearX = 0.30f, ClearY = 0.26f;
		// (each blob's middle, 0-1 from the lower left; how far down it slides; size, of the height)
		static readonly float[,] places = { { -0.01f, 0.93f, 0.30f, 0.44f }, { 0.00f, 0.52f, 0.34f, 0.40f }, { 0.02f, 0.08f, 0.16f, 0.42f }, { 1.01f, 0.88f, 0.32f, 0.46f }, { 1.00f, 0.44f, 0.30f, 0.38f }, { 0.97f, 0.04f, 0.14f, 0.44f }, { 0.27f, 1.07f, 0.05f, 0.36f }, { 0.70f, 1.08f, 0.05f, 0.40f }, { 0.48f, 1.09f, 0.03f, 0.30f }, { 0.36f, -0.07f, 0.05f, 0.30f }, { 0.68f, -0.06f, 0.05f, 0.28f } };

		internal static void OnScreen(bool pie)
		{
			try
			{
				if (Application.isBatchMode) return; Build(true); if (canvas == null) { canvas = UIKit.CreateCanvas("CustomIslands_Splash", 60); GraphicRaycaster g = canvas.GetComponent<GraphicRaycaster>(); if (g != null) UnityEngine.Object.Destroy(g); UnityEngine.Object.DontDestroyOnLoad(canvas.gameObject); } canvas.gameObject.SetActive(true);
				if (pie) { foreach (Bit b in bits.Where(x => x.IsCream).ToList()) Wipe(b); for (int i = 0; i < places.GetLength(0); i++) Add(creams[i % creams.Length], new Vector2(places[i, 0], places[i, 1]), places[i, 2], places[i, 3] * R(0.9f, 1.05f), CreamStays * R(0.85f, 1f), 1f, true); return; }
				Drops(); foreach (Bit b in bits.Where(x => !x.IsCream).ToList()) Wipe(b);
				for (int i = 0; i < 22; i++) { Vector2 p; do p = new Vector2(R(0.02f, 0.98f), R(0.05f, 1f)); while (((p - Vector2.one * 0.5f) * 2f).sqrMagnitude < 0.25f); Add(bead, p, R(0.02f, 0.22f), R(0.035f, 0.085f), DropsStay * R(0.6f, 1f), 0.8f, false); }
			}
			catch (Exception e) { Throwing.Once("the hit player's screen", e); }
		}
		static void Add(Texture2D picture, Vector2 at, float down, float size, float life, float alpha, bool isCream)
		{
			var go = new GameObject("Bit", typeof(RectTransform)); go.layer = 5; go.transform.SetParent(canvas.transform, false); RawImage im = go.AddComponent<RawImage>(); im.texture = picture; im.raycastTarget = false; if (isCream) im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, R(-25f, 25f)); im.rectTransform.sizeDelta = isCream ? Vector2.one * size * 800f : new Vector2(size * 0.8f, size) * 800f;
			var b = new Bit { Im = im, At = at, Down = down, Size = size, Life = life, Alpha = alpha, IsCream = isCream }; bits.Add(b); Lay(b);
		}
		static void Lay(Bit b) { float q = b.T / b.Life; Vector2 p = b.At - new Vector2(0f, b.Down * q * q); b.Im.rectTransform.anchorMin = b.Im.rectTransform.anchorMax = p; b.Im.rectTransform.anchoredPosition = Vector2.zero; b.Im.color = new Color(1f, 1f, 1f, b.Alpha * Mathf.Clamp01((1f - q) / 0.3f)); }
		static void Wipe(Bit b) { bits.Remove(b); if (b.Im != null) UnityEngine.Object.Destroy(b.Im.gameObject); }
		static void Running(float dt) { if (bits.Count == 0) return; for (int i = bits.Count - 1; i >= 0; i--) { Bit b = bits[i]; b.T += dt; if (b.Im == null || b.T >= b.Life) Wipe(b); else Lay(b); } if (bits.Count == 0 && canvas != null) canvas.gameObject.SetActive(false); }
		internal static int OnScreenNow { get { return bits.Count; } }
		/// <summary>Tests: does any cream reach into the middle of the screen?</summary>
		internal static bool CoversMiddle() { return bits.Any(b => { if (!b.IsCream || b.Im == null) return false; Vector2 p = b.Im.rectTransform.anchorMin; float h = b.Size * 0.5f, w = h * Screen.height / Mathf.Max(1f, Screen.width); return Mathf.Abs(p.x - 0.5f) - w < ClearX * 0.5f && Mathf.Abs(p.y - 0.5f) - h < ClearY * 0.5f; }); }

		/// <summary>Raft's own: the drops that run down when one comes up out of the water (its mask is filled as if one had).</summary>
		static void Drops()
		{
			Camera cam = Camera.main; if (cam == null) return; RainOn = false;
			try
			{
				var d = cam.GetComponent<UltimateWater.WaterDropsIME>(); if (d == null || !d.enabled) return; Traverse m = Traverse.Create(d).Field("_Masking"); foreach (string n in new[] { "_MaskA", "_MaskB" }) { RenderTexture r = m.Field(n).GetValue<RenderTexture>(); if (r != null) { Graphics.Blit(Texture2D.whiteTexture, r); RainOn = true; } }
			}
			catch (Exception e) { Throwing.Once("Raft's drops on the screen", e); }
		}
		internal static bool RainOn;

		#endregion

		#region Pictures

		static readonly Texture2D[] creams = new Texture2D[3]; static Texture2D bead;
		/// <summary>One picture at a time, when the first is thrown: none is made in the moment it is needed (all: now).</summary>
		static void Build(bool all = false)
		{
			if (wet == null) { wetPicture = Paint("CI_WetPatch", 96, (x, y) => { float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y), edge = 0.56f + 0.13f * Mathf.Sin(a * 5f + 1f) + 0.09f * Mathf.Sin(a * 9f + 2.2f) + 0.05f * Mathf.Sin(a * 17f), k = Mathf.Clamp01((edge - r) / 0.09f); for (int i = 0; i < 9; i++) { float b = i * 2.399f, q = 0.74f + 0.16f * Mathf.Sin(i * 3.7f); k = Mathf.Max(k, Mathf.Clamp01((0.045f + 0.02f * Mathf.Sin(i * 5.3f) - new Vector2(x - q * Mathf.Cos(b), y - q * Mathf.Sin(b)).magnitude) / 0.03f)); } return new Color(0.03f, 0.06f, 0.09f, 0.42f * k); }); wet = new Material(Shader.Find("Sprites/Default")) { name = "CI_WetPatch", mainTexture = wetPicture }; if (!all) return; }
			if (bead == null) { bead = Paint("CI_Bead", 48, (x, y) => { y = y > 0f ? y * 0.92f : y * 1.12f; float r = Mathf.Sqrt(x * x * (1.15f + 0.35f * Mathf.Max(0f, y)) + y * y) / 0.88f, k = Mathf.Clamp01((1f - r) / 0.12f), lit = Mathf.Clamp01(1f - new Vector2(x + 0.30f, y - 0.38f).magnitude / 0.24f), rim = Mathf.Clamp01((r - 0.55f) / 0.4f) * Mathf.Clamp01(0.5f - y * 0.7f); return new Color(0.78f + 0.22f * lit, 0.90f + 0.10f * lit, 1f, k * Mathf.Clamp01(0.16f + 0.85f * lit + 0.42f * rim)); }); if (!all) return; }
			for (int i = 0; i < creams.Length; i++) if (creams[i] == null) { creams[i] = Blob(i); if (!all) return; }
		}

		static Texture2D Paint(string name, int size, Func<float, float, Color> at)
		{
			var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp }; var px = new Color[size * size]; for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = at((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f); t.SetPixels(px); t.Apply(true, true); return t;
		}
		/// <summary>A lump of whipped cream, lit from the upper left, with runs under it.</summary>
		static Texture2D Blob(int seed)
		{
			const int S = 128; var g = new System.Random(71 + seed); Func<float, float, float> r = (a, b) => a + (b - a) * (float)g.NextDouble(); var balls = new List<Vector3>(); for (int i = 0; i < 9; i++) { float a = i * 0.698f + r(-0.2f, 0.2f), q = i == 0 ? 0f : r(0.18f, 0.42f); balls.Add(new Vector3(Mathf.Cos(a) * q, Mathf.Sin(a) * q * 0.8f + 0.12f, r(0.24f, 0.36f))); }
			for (int i = 0; i < 3; i++) { float x = -0.38f + 0.36f * i + r(-0.06f, 0.06f), low = r(-0.80f, -0.55f), w = r(0.07f, 0.10f); for (float y = -0.1f; y > low; y -= 0.07f) balls.Add(new Vector3(x, y, w * 1.5f)); balls.Add(new Vector3(x, low, w * 1.9f)); }
			var h = new float[S * S]; for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f, f = 0f; foreach (Vector3 b in balls) { float d = ((u - b.x) * (u - b.x) + (v - b.y) * (v - b.y)) / (b.z * b.z); if (d < 1f) f += (1f - d) * (1f - d) * (0.4f + b.z); } h[y * S + x] = Mathf.Sqrt(f) + 0.025f * Mathf.Sin(u * 21f + 5f * v + seed) * Mathf.Clamp01(f * 3f); }
			Func<int, int, float> at = (x, y) => h[Mathf.Clamp(y, 0, S - 1) * S + Mathf.Clamp(x, 0, S - 1)];
			return Paint("CI_Cream" + seed, S, (u, v) => { int x = Mathf.Clamp((int)((u + 1f) * 0.5f * S), 0, S - 1), y = Mathf.Clamp((int)((v + 1f) * 0.5f * S), 0, S - 1); float k = at(x, y), dx = at(x + 2, y) - at(x - 2, y), dy = at(x, y + 2) - at(x, y - 2), light = Mathf.Clamp01(0.80f + 1.5f * (dx - dy)); Color c = Color.Lerp(new Color(0.76f, 0.68f, 0.56f), new Color(1f, 0.985f, 0.94f), light); c.a = Mathf.Clamp01((k - 0.16f) / 0.10f); return c; });
		}

		#endregion

		internal static void Tick() { float dt = Time.deltaTime; Throwing.Settle(dt); Lying(dt); Worn(dt); Dripping(); Running(dt); }

		/// <summary>All of it away.</summary>
		internal static void Clear()
		{
			while (splats.Count > 0) Drop(0); foreach (Cream f in faces) if (f.Part != null) UnityEngine.Object.Destroy(f.Part.gameObject); faces.Clear(); drips.Clear(); foreach (Bit b in bits.ToList()) Wipe(b); if (canvas != null) canvas.gameObject.SetActive(false); awake = 0f;
		}
	}
}
