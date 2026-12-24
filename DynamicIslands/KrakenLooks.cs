using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The kraken's looks (Kraken): its shapes and skins (KrakenMesh) are made once, on another thread, as soon as a world has
	/// the option on - the game doesn't stop for them when it comes up. Colours holds one sighting's materials. The same
	/// shapes on every computer: nothing is sent.
	/// </summary>
	public static class KrakenLooks
	{
		/// <summary>How thick, long and detailed the arms are: the one that grabs the raft, the free ones, those round the head.</summary>
		public const float MainSurface = 3.55f / 12f, FreeSurface = 3.4f / 9f, HeadSurface = 0.25f;
		public const int MainSteps = 56, FreeSteps = 36, HeadSteps = 24, SkinSize = 256, EyeSize = 128;

		static KrakenMesh.Arm main, free, small;
		static KrakenMesh.Head head;
		static readonly Color32[][] armPixels = new Color32[3][], suckerPixels = new Color32[3][], headPixels = new Color32[3][], eyePixels = new Color32[3][];
		static readonly Texture2D[] arms = new Texture2D[3], suckers = new Texture2D[3], heads = new Texture2D[3], eyes = new Texture2D[3];
		static Thread worker;
		static string failed;

		public static KrakenMesh.Arm MainArm { get { Need(); return main; } }
		public static KrakenMesh.Arm FreeArm { get { Need(); return free; } }
		public static KrakenMesh.Arm SmallArm { get { Need(); return small; } }

		/// <summary>Starts making the shapes and skins if that hasn't begun (returns at once).</summary>
		public static void Prepare()
		{
			if (worker != null) return;
			worker = new Thread(Work) { IsBackground = true, Name = "Custom Islands: kraken", Priority = System.Threading.ThreadPriority.BelowNormal };
			worker.Start();
		}

		static void Work()
		{
			try
			{
				main = new KrakenMesh.Arm(MainSteps + 1, 14, t => KrakenMesh.Radius(t, MainSurface), 33f, MainSurface - 0.03f, true, 8, 0.1f);
				free = new KrakenMesh.Arm(FreeSteps + 1, 10, t => KrakenMesh.Radius(t, FreeSurface), 37f, FreeSurface - 0.03f, false, 6, 0.14f);
				small = new KrakenMesh.Arm(HeadSteps + 1, 8, t => KrakenMesh.Radius(t, HeadSurface), 21f, HeadSurface - 0.03f, false, 5, 0.16f);
				head = KrakenMesh.MakeHead();
				for (int c = 0; c < 3; c++)
				{
					suckerPixels[c] = KrakenMesh.SuckerSkin(c);
					eyePixels[c] = KrakenMesh.Eye(c, EyeSize);
					headPixels[c] = KrakenMesh.HeadSkin(c, SkinSize);
					armPixels[c] = KrakenMesh.ArmSkin(c, SkinSize);
				}
			}
			catch (Exception e) { failed = e.ToString(); }
		}

		/// <summary>Waits for the shapes (only when one comes up in the first seconds of a world).</summary>
		static void Need()
		{
			Prepare();
			if (worker.IsAlive) worker.Join();
			if (failed != null) throw new InvalidOperationException("the kraken's shapes: " + failed);
		}

		static Texture2D Made(Texture2D[] kept, Color32[][] pixels, int c, int w, int h, string name)
		{
			if (kept[c] != null) return kept[c];
			Need();
			var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "DI_Kraken_" + name + c, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, hideFlags = HideFlags.DontUnloadUnusedAsset };
			t.SetPixels32(pixels[c]);
			t.Apply(true);
			return kept[c] = t;
		}

		static Material Lit(float gloss)
		{
			var m = new Material(Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse"));
			if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
			if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
			return m;
		}

		/// <summary>One sighting's materials, shared by all its arms and its head.</summary>
		public class Colours
		{
			public readonly Material Skin = Lit(0.55f), Suckers = Lit(0.45f), Claws = Lit(0.35f), HeadSkin = Lit(0.5f), Eye = new Material(Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default"));
			public int Now { get; private set; }

			public Colours(int colouring) { Claws.color = new Color(0.86f, 0.8f, 0.64f); Set(colouring); }

			public void Set(int colouring)
			{
				Now = colouring;
				Skin.mainTexture = Made(arms, armPixels, colouring, SkinSize, SkinSize, "Arm");
				Suckers.mainTexture = Made(suckers, suckerPixels, colouring, 8, 32, "Sucker");
				HeadSkin.mainTexture = Made(heads, headPixels, colouring, SkinSize, SkinSize, "Head");
				Eye.mainTexture = Made(eyes, eyePixels, colouring, EyeSize, EyeSize, "Eye");
			}

			/// <summary>0..1: the skin goes toward an angry red.</summary>
			public void Redden(float k)
			{
				Color c = Color.Lerp(Color.white, new Color(1.25f, 0.42f, 0.36f), Mathf.Clamp01(k) * 0.75f);
				Skin.color = c; HeadSkin.color = c;
				Suckers.color = Color.Lerp(Color.white, c, 0.5f);
			}

			public void Destroy() { foreach (Material m in new[] { Skin, Suckers, Claws, HeadSkin, Eye }) if (m != null) UnityEngine.Object.Destroy(m); }
		}

		static Mesh headMesh, ball;

		static Mesh HeadMesh()
		{
			if (headMesh != null) return headMesh;
			Need();
			headMesh = new Mesh { name = "DI_KrakenHead", hideFlags = HideFlags.DontUnloadUnusedAsset };
			headMesh.SetVertices(head.V); headMesh.SetNormals(head.N); headMesh.SetUVs(0, head.Uv);
			headMesh.subMeshCount = 2;
			for (int i = 0; i < 2; i++) headMesh.SetTriangles(head.Tris[i], i);
			headMesh.RecalculateBounds();
			return headMesh;
		}

		static Mesh Ball()
		{
			if (ball != null) return ball;
			var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
			KrakenMesh.HalfBall(24, 8, v, uv, t);
			ball = new Mesh { name = "DI_KrakenEye", hideFlags = HideFlags.DontUnloadUnusedAsset };
			ball.SetVertices(v); ball.SetNormals(v); ball.SetUVs(0, uv); ball.SetTriangles(t, 0);
			ball.RecalculateBounds();
			return ball;
		}

		static Transform Part(string name, Transform parent, Mesh mesh, params Material[] mats)
		{
			var g = new GameObject(name);
			g.transform.SetParent(parent, false);
			g.AddComponent<MeshFilter>().sharedMesh = mesh;
			g.AddComponent<MeshRenderer>().sharedMaterials = mats;
			return g.transform;
		}

		/// <summary>
		/// The kraken's head, out at sea off the edge its arm grabbed: it comes up after the arms, watches this player with
		/// two glowing eyes, squints when its arm is hit and goes down with the arms. Looks only: no colliders, no hits. It
		/// goes along with the raft but stays level with the sea.
		/// </summary>
		public class Head : MonoBehaviour
		{
			/// <summary>How far down it waits, when it starts to rise after the arms and how long that takes (s).</summary>
			public const float Deep = 8f, After = 1.2f, Takes = 4f;
			/// <summary>Its place and the way to the raft, on the raft (arm space).</summary>
			public Vector3 At, ToRaft;
			/// <summary>0 = down in the sea, 1 = up.</summary>
			public float Out { get; private set; }
			public readonly List<Kraken.Tentacle> Arms = new List<Kraken.Tentacle>();
			readonly Transform[] eyes = new Transform[2], upper = new Transform[2], lower = new Transform[2];
			Light glow;
			float blinkAt, squintAt = -10f, night;

			public static Head Make(Transform arm, Vector3 at, Vector3 toRaft, Colours look)
			{
				var g = new GameObject("CI_KrakenHead");
				g.transform.SetParent(arm, false);
				var h = g.AddComponent<Head>();
				h.At = at; h.ToRaft = toRaft;
				Part("Head", g.transform, HeadMesh(), look.HeadSkin, look.Claws);
				for (int i = 0; i < 2; i++)
				{
					float s = i == 0 ? 1f : -1f, r = KrakenMesh.EyeRadius;
					Vector3 p = new Vector3(KrakenMesh.EyeAt.x * s, KrakenMesh.EyeAt.y, KrakenMesh.EyeAt.z);
					h.eyes[i] = Part("Eye", g.transform, Ball(), look.Eye);
					h.eyes[i].localPosition = p; h.eyes[i].localScale = Vector3.one * r;
					h.eyes[i].GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
					h.upper[i] = Part("Lid", g.transform, Ball(), look.Skin);
					h.lower[i] = Part("Lid", g.transform, Ball(), look.Skin);
					foreach (Transform l in new[] { h.upper[i], h.lower[i] }) { l.localPosition = p; l.localScale = Vector3.one * (r * 1.07f); }
				}
				var lg = new GameObject("Glow");
				lg.transform.SetParent(g.transform, false);
				lg.transform.localPosition = new Vector3(0f, 2.2f, 3.6f);
				h.glow = lg.AddComponent<Light>();
				h.glow.type = LightType.Point; h.glow.range = 9f; h.glow.shadows = LightShadows.None; h.glow.intensity = 0f;
				h.glow.color = look.Now == 1 ? new Color(0.85f, 1f, 0.3f) : look.Now == 2 ? new Color(0.35f, 0.75f, 1f) : new Color(1f, 0.55f, 0.15f);
				// four arms of its own that curl out of the sea beside and behind it
				float[][] places = { new[] { 4.6f, 1.8f, 3.4f, 1f }, new[] { -4.9f, 1.2f, 2.6f, -1f }, new[] { 3.4f, -3.8f, 4.6f, 1f }, new[] { -3.0f, -4.2f, 5.2f, -1f } };
				for (int i = 0; i < places.Length; i++)
				{
					float[] q = places[i];
					Vector3 b = new Vector3(q[0], 0f, q[1]), c = new Vector3(q[3], 0f, 0.25f).normalized, up = Vector3.up;
					float y = q[2];
					var ag = new GameObject("arm" + i);
					ag.transform.SetParent(g.transform, false);
					var t = ag.AddComponent<Kraken.Tentacle>();
					t.Ctrl = new[] { b - c * 3f - up * 3.5f, b - c * 1.2f - up * 2.2f, b - up * 0.6f, b + up * (y * 0.45f) + c * 0.25f, b + up * (y * 0.85f) + c * 0.7f, b + up * y + c * 1.5f, b + up * (y * 0.8f) + c * 2.2f, b + up * (y * 0.5f) + c * 2.1f, b + up * (y * 0.45f) + c * 1.6f };
					t.Surface = HeadSurface; t.Thick = 0.62f; t.Sway = 1.5f; t.Phase0 = 2.3f * i;
					t.Side = Vector3.Cross(up, c); t.Out = c; t.Inside = c;
					t.Build(SmallArm, look);
					h.Arms.Add(t);
				}
				h.blinkAt = Time.time + 6f;
				h.Show(0f, false);
				return h;
			}

			public void Squint() { squintAt = Time.time; }

			/// <summary>Puts it where it belongs now: k = how far up it is.</summary>
			public void Show(float k, bool splash)
			{
				float was = Out;
				Out = k;
				float smooth = k * k * (3f - 2f * k), T = Time.time;
				Transform arm = transform.parent;
				Vector3 w = arm.TransformPoint(At), f = arm.TransformDirection(ToRaft);
				f.y = 0f;
				transform.position = new Vector3(w.x, Mathf.Sin(T * 0.7f) * 0.14f - 0.05f - Deep * (1f - smooth), w.z);
				if (f.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(Mathf.Sin(T * 0.5f) * 2f + 14f * (1f - smooth), Mathf.Sin(T * 0.37f) * 3f, Mathf.Sin(T * 0.43f) * 2f);
				foreach (Kraken.Tentacle t in Arms) t.Up = k;
				// (the top of the head breaks the surface)
				if (splash && (was < 0.42f) != (k < 0.42f)) try { WhaleBreach.Splash(new Vector3(w.x, 0f, w.z), 1.7f); } catch { }
				Look();
			}

			void Look()
			{
				Camera cam = Camera.main;
				float T = Time.time, closed = 0f;
				if (T > blinkAt)
				{
					float q = (T - blinkAt) / 0.35f;
					closed = q < 1f ? Mathf.Sin(q * Mathf.PI) : 0f;
					if (q >= 1f) blinkAt = T + 3.5f + 5f * Mathf.Abs(Mathf.Sin(T * 12.9898f));
				}
				float squint = Mathf.Clamp01(1f - (T - squintAt) / 0.9f);
				for (int i = 0; i < 2; i++)
				{
					float s = i == 0 ? 1f : -1f;
					Quaternion rest = Quaternion.Euler(0f, 10f * s, 0f);
					Quaternion gaze = rest;
					if (cam != null)
					{
						Vector3 to = transform.InverseTransformPoint(cam.transform.position) - eyes[i].localPosition;
						if (to.sqrMagnitude > 0.01f) gaze = Quaternion.RotateTowards(rest, Quaternion.LookRotation(to), 26f);
					}
					eyes[i].localRotation = Quaternion.Slerp(eyes[i].localRotation, gaze, 1f - Mathf.Exp(-5f * Time.deltaTime));
					float top = Mathf.Lerp(Mathf.Lerp(-26f, -8f, squint), 6f, closed), low = Mathf.Lerp(Mathf.Lerp(36f, 16f, squint), 6f, closed);
					upper[i].localRotation = rest * Quaternion.Euler(0f, 0f, 20f * s) * Quaternion.Euler(top - 90f, 0f, 0f);
					lower[i].localRotation = rest * Quaternion.Euler(0f, 0f, 6f * s) * Quaternion.Euler(low + 90f, 0f, 0f);
				}
				night = Mathf.MoveTowards(night, NightDanger.IsNight ? 1f : 0f, Time.deltaTime * 0.3f);
				glow.intensity = 2.2f * night * Out;
				glow.enabled = glow.intensity > 0.02f;
			}
		}
	}
}
