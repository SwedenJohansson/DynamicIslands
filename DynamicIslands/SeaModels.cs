using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The raft's outline seen from above, in the raft's own space: the rectangle around its foundations. The sea monsters and
	/// the sea visitors swim around it at a margin, so a long raft is followed along its sides, not on one wide circle.
	/// </summary>
	internal class RaftShape
	{
		/// <summary>What the raft's blocks hang on: it moves and turns with the raft.</summary>
		public Transform Pivot;
		public Vector2 Middle;
		public float HalfX = 1.5f, HalfZ = 1.5f;
		public int Floors;
		float refreshAt;
		// (one look at the raft's blocks for all of them: every monster and visit has its own outline)
		static List<Block> floors = new List<Block>();
		static float floorsAt = -100f;
		static int placed;

		/// <summary>Reads the raft again (every 3 s at most). False without a raft.</summary>
		public bool Refresh(bool now = false)
		{
			if (!now && Pivot != null && Time.time < refreshAt) return true;
			refreshAt = Time.time + 3f;
			// (looked through again only when something was built or is gone: it goes over every block of the raft)
			int count = -1;
			try { count = BlockCreator.GetPlacedBlocks().Count; } catch { }
			List<Block> all = floors;
			bool lost = all.RemoveAll(b => b == null) > 0;
			if (now || lost || count != placed || all.Count == 0 || Time.time - floorsAt > 60f || Time.time < floorsAt) { all = floors = StormSeas.Foundations(); all.RemoveAll(b => b == null); floorsAt = Time.time; placed = count; }
			Floors = all.Count;
			if (all.Count == 0) return Pivot != null;
			Pivot = all[0].transform.parent;
			float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
			foreach (Block b in all)
			{
				Vector3 p = b.transform.localPosition;
				x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
			}
			Middle = new Vector2((x0 + x1) / 2f, (z0 + z1) / 2f);
			HalfX = (x1 - x0) / 2f + HeadStart.Cell / 2f;
			HalfZ = (z1 - z0) / 2f + HeadStart.Cell / 2f;
			return Pivot != null;
		}

		/// <summary>The length of the way around the raft at a margin.</summary>
		public float Around(float m) { return 4f * (HalfX + HalfZ) + 2f * Mathf.PI * m; }

		/// <summary>The point s metres along the way around at margin m, and the direction straight away from the raft there.</summary>
		public Vector2 Point(float s, float m, out Vector2 away)
		{
			float arc = Mathf.PI * m / 2f;
			s = Mathf.Repeat(s, Around(m));
			for (int i = 0; i < 4; i++)
			{
				Vector2 o = i == 0 ? Vector2.right : i == 1 ? Vector2.up : i == 2 ? Vector2.left : Vector2.down, along = new Vector2(-o.y, o.x);
				Vector2 corner = new Vector2(i == 0 || i == 3 ? HalfX : -HalfX, i < 2 ? HalfZ : -HalfZ);
				float side = 2f * (i % 2 == 0 ? HalfZ : HalfX);
				if (s <= side) { away = o; return Middle + corner + o * m - along * (side - s); }
				s -= side;
				if (s <= arc || i == 3)
				{
					float a = (i + (arc > 0f ? Mathf.Clamp01(s / arc) : 0f)) * Mathf.PI / 2f;
					away = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
					return Middle + corner + away * m;
				}
				s -= arc;
			}
			away = Vector2.right;
			return Middle;
		}

		/// <summary>How far along the way around (at margin m) the point nearest to p lies.</summary>
		public float Along(Vector2 p, float m)
		{
			p -= Middle;
			float arc = Mathf.PI * m / 2f;
			Vector2 c = new Vector2(Mathf.Clamp(p.x, -HalfX, HalfX), Mathf.Clamp(p.y, -HalfZ, HalfZ)), d = p - c;
			if (d.sqrMagnitude < 1e-6f)
			{
				// (over the raft: out by the nearest side)
				float right = HalfX - p.x, left = HalfX + p.x, up = HalfZ - p.y, down = HalfZ + p.y, least = Mathf.Min(Mathf.Min(right, left), Mathf.Min(up, down));
				d = least == right ? Vector2.right : least == left ? Vector2.left : least == up ? Vector2.up : Vector2.down;
			}
			if (Mathf.Abs(d.y) < 1e-4f && d.x > 0f) return c.y + HalfZ;
			if (Mathf.Abs(d.x) < 1e-4f && d.y > 0f) return 2f * HalfZ + arc + (HalfX - c.x);
			if (Mathf.Abs(d.y) < 1e-4f) return 2f * HalfZ + 2f * HalfX + 2f * arc + (HalfZ - c.y);
			if (Mathf.Abs(d.x) < 1e-4f) return 4f * HalfZ + 2f * HalfX + 3f * arc + (c.x + HalfX);
			float a = Mathf.Atan2(d.y, d.x);
			if (a < 0f) a += 2f * Mathf.PI;
			int q = Mathf.Min(3, (int)(a / (Mathf.PI / 2f)));
			float straight = (q < 2 ? 2f : 4f) * HalfZ + (q < 1 ? 0f : q < 3 ? 2f : 4f) * HalfX;
			return straight + q * arc + (a - q * Mathf.PI / 2f) * m;
		}

		/// <summary>From s to t the shorter way around: metres, with its sign.</summary>
		public float Way(float s, float t, float m)
		{
			float L = Around(m), d = Mathf.Repeat(t - s, L);
			return d > L / 2f ? d - L : d;
		}

		/// <summary>How far a point lies outside the rectangle (0 over the raft).</summary>
		public float Distance(Vector2 p)
		{
			p -= Middle;
			return new Vector2(Mathf.Max(0f, Mathf.Abs(p.x) - HalfX), Mathf.Max(0f, Mathf.Abs(p.y) - HalfZ)).magnitude;
		}

		/// <summary>The place on the raft (its outline) nearest to one in the raft's space.</summary>
		public Vector2 Clamp(Vector2 p) { return new Vector2(Mathf.Clamp(p.x, Middle.x - HalfX, Middle.x + HalfX), Mathf.Clamp(p.y, Middle.y - HalfZ, Middle.y + HalfZ)); }

		/// <summary>From a place on the raft's edge, how far the raft goes on to one side (least) and the other (most), along a direction.</summary>
		public void Room(Vector2 from, Vector2 along, out float least, out float most)
		{
			float mid = Vector2.Dot(Middle - from, along), half = Mathf.Abs(along.x) * HalfX + Mathf.Abs(along.y) * HalfZ;
			least = mid - half; most = mid + half;
		}

		/// <summary>A place in the raft's space at a height above the sea (world).</summary>
		public Vector3 World(Vector2 p, float y)
		{
			Vector3 w = Pivot.TransformPoint(new Vector3(p.x, 0f, p.y));
			w.y = y;
			return w;
		}
	}

	/// <summary>What the sea monsters and sea visitors are made of: bodies turned from an outline, arms along a curve, painted
	/// skins, Raft's animals copied as looks only, and Raft's splash. Nothing here has a collider, a script of Raft's or a network id.</summary>
	internal static class SeaModels
	{
		#region The sea

		static UltimateWater.Water water;

		/// <summary>The sea's height at a place (waves), 0 when it can't be read.</summary>
		public static float Wave(Vector3 at)
		{
			try
			{
				if (water == null) water = RaftSkySea.Sea != null ? RaftSkySea.Sea : UnityEngine.Object.FindObjectOfType<UltimateWater.Water>();
				if (water == null) return 0f;
				float h = water.GetHeightAt(at.x, at.z, water.Time);
				return float.IsNaN(h) ? 0f : Mathf.Clamp(h, -3f, 3f);
			}
			catch { return 0f; }
		}

		class PooledSplash { public GameObject Go; public float Size, At; public ParticleSystem[] Parts; }
		static readonly List<PooledSplash> splashes = new List<PooledSplash>();
		const int MaxSplashes = 24;
		const float SplashSeconds = 2.5f;

		/// <summary>Raft's splash, k times its size, at a spot on the sea. The same few are used again (one is copied per size and place in use).</summary>
		public static void Splash(Vector3 at, float k)
		{
			splashes.RemoveAll(s => s.Go == null);
			PooledSplash p = splashes.FirstOrDefault(s => Mathf.Approximately(s.Size, k) && Time.time - s.At > SplashSeconds);
			if (p == null)
			{
				if (splashes.Count >= MaxSplashes)
				{
					PooledSplash oldest = splashes.OrderBy(s => s.At).First();
					splashes.Remove(oldest);
					UnityEngine.Object.Destroy(oldest.Go);
				}
				GameObject go = WhaleBreach.MakeSplash(k);
				if (go == null) return;
				go.name = "CI_SeaSplash";
				go.transform.SetParent(null, false);
				p = new PooledSplash { Go = go, Size = k, Parts = go.GetComponentsInChildren<ParticleSystem>(true) };
				splashes.Add(p);
			}
			p.At = Time.time;
			p.Go.transform.position = at;
			p.Go.transform.rotation = Quaternion.identity;
			p.Go.SetActive(true);
			foreach (ParticleSystem ps in p.Parts) if (ps != null) { ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); ps.Play(false); }
		}

		public static void ClearSplashes()
		{
			foreach (PooledSplash s in splashes) if (s.Go != null) UnityEngine.Object.Destroy(s.Go);
			splashes.Clear();
		}

		#endregion

		#region Skins

		static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

		/// <summary>A material painted by a function of (along, around), 0..1 both; made once per name.</summary>
		public static Material Painted(string name, int w, int h, float smooth, Func<float, float, Color> paint)
		{
			Material m;
			if (materials.TryGetValue(name, out m) && m != null && m.mainTexture != null) return m;
			var tex = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "CI_" + name, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
			var px = new Color[w * h];
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++) px[y * w + x] = paint((x + 0.5f) / w, (y + 0.5f) / h);
			tex.SetPixels(px);
			tex.Apply(true, true);
			m = new Material(Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse")) { name = "CI_" + name, mainTexture = tex, color = Color.white };
			if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
			if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
			UnityEngine.Object.DontDestroyOnLoad(tex);
			UnityEngine.Object.DontDestroyOnLoad(m);
			materials[name] = m;
			return m;
		}

		class Later { public System.Threading.Tasks.Task<Color32[]> Work; public Texture2D Texture; public int W, H; }
		static readonly Dictionary<string, Later> later = new Dictionary<string, Later>();

		/// <summary>A big skin, painted on a worker thread (half a million dots froze the game): null until it is ready. Ask again.</summary>
		public static Texture2D PaintedLater(string name, int w, int h, Func<float, float, Color> paint)
		{
			Later l;
			if (!later.TryGetValue(name, out l) || (l.Work == null && l.Texture == null))
			{
				l = later[name] = new Later { W = w, H = h };
				l.Work = System.Threading.Tasks.Task.Run(() =>
				{
					var px = new Color32[w * h];
					for (int y = 0; y < h; y++)
						for (int x = 0; x < w; x++) px[y * w + x] = paint((x + 0.5f) / w, (y + 0.5f) / h);
					return px;
				});
			}
			if (l.Work == null || !l.Work.IsCompleted) return l.Texture;
			if (l.Work.IsFaulted) { if (l.W > 0) Debug.LogWarning("[CUSTOM ISLANDS] [sea] painting " + name + ": " + l.Work.Exception.GetBaseException().Message); l.W = 0; return null; }
			l.Texture = new Texture2D(l.W, l.H, TextureFormat.RGB24, true) { name = "CI_" + name, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
			l.Texture.SetPixels32(l.Work.Result);
			l.Texture.Apply(true, true);
			UnityEngine.Object.DontDestroyOnLoad(l.Texture);
			l.Work = null;
			return l.Texture;
		}

		public static Material Plain(string name, Color c, float smooth) { return Painted(name, 4, 4, smooth, (u, v) => c); }

		/// <summary>Soft blotches, 0..1; the same left and right of the texture's seam (u repeats).</summary>
		public static float Blotch(float u, float v, float scale, float seed)
		{
			float a = Mathf.PerlinNoise(seed + u * scale, seed * 1.7f + v * scale), b = Mathf.PerlinNoise(seed + (u - 1f) * scale, seed * 1.7f + v * scale);
			return Mathf.Clamp01(Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, u))));
		}

		#endregion

		#region Meshes

		/// <summary>
		/// A body turned from an outline along z: at z[i] the ring has radius r[i] (times xs, ys), its middle yo[i] up. The
		/// texture's x runs along the body (0 at z[0]), its y from the back (0) to the belly (1), the same on both sides.
		/// </summary>
		public static Mesh Turned(float[] z, float[] r, int around, float xs = 1f, float ys = 1f, float[] yo = null)
		{
			int n = z.Length;
			var v = new Vector3[n * around];
			var uv = new Vector2[n * around];
			float z0 = z[0], z1 = z[n - 1];
			for (int i = 0; i < n; i++)
				for (int k = 0; k < around; k++)
				{
					float a = k * 2f * Mathf.PI / around;
					v[i * around + k] = new Vector3(Mathf.Sin(a) * r[i] * xs, Mathf.Cos(a) * r[i] * ys + (yo != null ? yo[i] : 0f), z[i]);
					float t = a / Mathf.PI;
					uv[i * around + k] = new Vector2((z[i] - z0) / (z1 - z0), t <= 1f ? t : 2f - t);
				}
			var tri = new List<int>();
			for (int i = 0; i < n - 1; i++)
				for (int k = 0; k < around; k++)
				{
					int a = i * around + k, b = i * around + (k + 1) % around, c = a + around, d = b + around;
					tri.AddRange(new[] { a, b, c, b, d, c });
				}
			// (outward whichever way the outline runs)
			int mid = (n / 2) * around;
			Vector3 mv = v[mid], side = Vector3.Cross(v[mid + 1] - mv, v[mid + around] - mv);
			if (Vector3.Dot(side, Vector3.up) < 0f) tri.Reverse();
			var m = new Mesh { name = "CI_Turned", vertices = v, uv = uv, triangles = tri.ToArray() };
			m.RecalculateNormals();
			m.RecalculateBounds();
			return m;
		}

		/// <summary>A flat piece (fin, wing, fluke) seen from both sides: a fan of triangles from the first point.</summary>
		public static Mesh Flat(params Vector3[] p)
		{
			int n = p.Length;
			var v = new Vector3[n * 2];
			var uv = new Vector2[n * 2];
			float far = p.Max(x => (x - p[0]).magnitude);
			for (int i = 0; i < n; i++)
			{
				v[i] = v[i + n] = p[i];
				uv[i] = uv[i + n] = new Vector2(far > 0f ? (p[i] - p[0]).magnitude / far : 0f, i / (float)(n - 1));
			}
			var tri = new List<int>();
			for (int i = 1; i < n - 1; i++) { tri.AddRange(new[] { 0, i, i + 1 }); tri.AddRange(new[] { n, n + i + 1, n + i }); }
			var m = new Mesh { name = "CI_Flat", vertices = v, uv = uv, triangles = tri.ToArray() };
			m.RecalculateNormals();
			m.RecalculateBounds();
			return m;
		}

		public static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Quaternion? turn = null)
		{
			var go = new GameObject(name);
			go.transform.SetParent(parent, false);
			go.transform.localPosition = at;
			go.transform.localRotation = turn ?? Quaternion.identity;
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			go.AddComponent<MeshRenderer>().sharedMaterial = mat;
			return go.transform;
		}

		static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

		/// <summary>A mesh made once and shared by all that look the same.</summary>
		public static Mesh Shared(string name, Func<Mesh> make)
		{
			Mesh m;
			if (meshes.TryGetValue(name, out m) && m != null) return m;
			m = make();
			UnityEngine.Object.DontDestroyOnLoad(m);
			meshes[name] = m;
			return m;
		}

		/// <summary>An arm along points: rings with a back and a pale underside whose suckers get smaller with the arm.</summary>
		public class Tube
		{
			readonly int Around;
			readonly float[] sin, cos;
			readonly int n;
			readonly Mesh mesh;
			readonly Vector3[] v, nrm;
			public readonly Vector3[] Pts;
			public readonly float[] R;

			/// <summary>radii at the rings, at[i] metres along the arm; around: how many corners a ring has; skin: metres of body one
			/// picture covers, there and back (0 = a picture for each pair of suckers).</summary>
			public Tube(Transform parent, string name, float[] radii, float[] at, int around, Material mat, float skin = 0f)
			{
				R = radii;
				n = radii.Length;
				Around = around;
				sin = new float[around]; cos = new float[around];
				for (int k = 0; k < around; k++) { sin[k] = Mathf.Sin(k * 2f * Mathf.PI / around); cos[k] = Mathf.Cos(k * 2f * Mathf.PI / around); }
				Pts = new Vector3[n];
				v = new Vector3[n * Around];
				nrm = new Vector3[n * Around];
				var uv = new Vector2[n * Around];
				float u = 0f;
				for (int i = 0; i < n; i++)
				{
					for (int k = 0; k < Around; k++) { float t = k * 2f / Around; uv[i * Around + k] = new Vector2(skin > 0f ? Mathf.PingPong(at[i] / skin, 1f) : u, t <= 1f ? t : 2f - t); }
					if (i < n - 1) u += (at[i + 1] - at[i]) / Mathf.Max(at[n - 1] * 0.012f, radii[i] * 1.5f);
				}
				var tri = new List<int>();
				for (int i = 0; i < n - 1; i++)
					for (int k = 0; k < Around; k++)
					{
						int a = i * Around + k, b = i * Around + (k + 1) % Around, c = a + Around, d = b + Around;
						tri.AddRange(new[] { a, c, b, b, c, d });
					}
				mesh = new Mesh { name = "CI_Arm" };
				mesh.MarkDynamic();
				mesh.vertices = v; mesh.uv = uv; mesh.triangles = tri.ToArray();
				Part(parent, name, mesh, mat, Vector3.zero);
			}

			/// <summary>The mesh along Pts; under = which way the suckers look at the arm's root; settle 0..1 how much they turn down on the way.</summary>
			public void Shape(Vector3 under, float settle = 0f)
			{
				Vector3 lo = Pts[0], hi = Pts[0];
				for (int i = 0; i < n; i++)
				{
					Vector3 t = (Pts[Mathf.Min(i + 1, n - 1)] - Pts[Mathf.Max(i - 1, 0)]).normalized;
					if (t.sqrMagnitude < 0.5f) t = Vector3.forward;
					if (settle > 0f) under += Vector3.down * (settle * 0.5f);
					under -= t * Vector3.Dot(under, t);
					if (under.sqrMagnitude < 1e-5f) under = Vector3.Cross(t, Mathf.Abs(t.x) < 0.9f ? Vector3.right : Vector3.forward);
					under.Normalize();
					Vector3 back = -under, right = Vector3.Cross(back, t);
					for (int k = 0; k < Around; k++)
					{
						Vector3 d = back * cos[k] + right * sin[k];
						v[i * Around + k] = Pts[i] + d * R[i];
						nrm[i * Around + k] = d;
					}
					lo = Vector3.Min(lo, Pts[i]); hi = Vector3.Max(hi, Pts[i]);
				}
				mesh.vertices = v;
				mesh.normals = nrm;
				mesh.bounds = new Bounds((lo + hi) / 2f, hi - lo + Vector3.one * (2f * R[0] + 1f));
			}

			public void Gone() { if (mesh != null) UnityEngine.Object.Destroy(mesh); }
		}

		/// <summary>A point on the smooth curve through c (Catmull-Rom), t 0..1.</summary>
		public static Vector3 Curve(Vector3[] c, float t)
		{
			int n = c.Length - 1;
			float f = Mathf.Clamp01(t) * n;
			int i = Mathf.Min((int)f, n - 1);
			float k = f - i;
			Vector3 p0 = c[Mathf.Max(i - 1, 0)], p1 = c[i], p2 = c[i + 1], p3 = c[Mathf.Min(i + 2, n)];
			return 0.5f * (2f * p1 + (-p0 + p2) * k + (2f * p0 - 5f * p1 + 4f * p2 - p3) * k * k + (-p0 + 3f * p1 - 3f * p2 + p3) * k * k * k);
		}

		#endregion

		/// <summary>The points of a path (Curve) at these shares (0..1) of its length.</summary>
		public static void Spread(Vector3[] path, float[] shares, Vector3[] into)
		{
			const int Steps = 60;
			if (spreadAt == null) { spreadAt = new Vector3[Steps + 1]; spreadFar = new float[Steps + 1]; }
			for (int j = 0; j <= Steps; j++)
			{
				spreadAt[j] = Curve(path, j / (float)Steps);
				spreadFar[j] = j == 0 ? 0f : spreadFar[j - 1] + (spreadAt[j] - spreadAt[j - 1]).magnitude;
			}
			int at = 0;
			for (int i = 0; i < shares.Length; i++)
			{
				float want = shares[i] * spreadFar[Steps];
				while (at < Steps - 1 && spreadFar[at + 1] < want) at++;
				into[i] = Vector3.Lerp(spreadAt[at], spreadAt[at + 1], (want - spreadFar[at]) / Mathf.Max(1e-5f, spreadFar[at + 1] - spreadFar[at]));
			}
		}
		static Vector3[] spreadAt;
		static float[] spreadFar;

		#region What a hit can reach

		/// <summary>Whether a swing from origin along dir reaches one of these balls (world place, radius).</summary>
		public static bool Reaches(List<Vector4> balls, Vector3 origin, Vector3 dir, float range, out Vector3 at)
		{
			at = origin;
			foreach (Vector4 s in balls)
			{
				Vector3 v = new Vector3(s.x, s.y, s.z) - origin;
				float along = Mathf.Clamp(Vector3.Dot(v, dir), 0f, range);
				if ((v - dir * along).magnitude > s.w + 0.3f) continue;
				at = origin + dir * Mathf.Clamp(along - s.w * 0.8f, 0.3f, range);
				return true;
			}
			return false;
		}

		/// <summary>Whether a shot that flew from a to b went into one of them.</summary>
		public static bool Touched(List<Vector4> balls, Vector3 a, Vector3 b, out Vector3 at)
		{
			at = b;
			Vector3 d = b - a;
			float len = d.magnitude;
			if (len > 1e-4f) d /= len;
			foreach (Vector4 s in balls)
			{
				Vector3 c = new Vector3(s.x, s.y, s.z);
				float along = Mathf.Clamp(Vector3.Dot(c - a, d), 0f, len);
				Vector3 p = a + d * along;
				if ((c - p).magnitude > s.w + 0.15f) continue;
				at = p;
				return true;
			}
			return false;
		}

		#endregion

		/// <summary>One of Raft's own animals as looks only: its nose along +z, its middle at the holder's place, made a wanted length.</summary>
		public static Transform Animal(Transform parent, AI_NetworkBehaviourType type, float length, Color tint, out Vector3 size, out ParticleSystem blow)
		{
			size = Vector3.one;
			blow = null;
			GameObject go = WhaleBreach.MakeAnimal(type);
			if (go == null) return null;
			blow = WhaleBreach.lastBlow;
			go.transform.SetParent(null, false);
			go.transform.position = Vector3.zero;
			go.transform.rotation = Quaternion.identity;
			if (blow != null) try { blow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); } catch { }
			Bounds b = new Bounds();
			bool any = false;
			foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
			{
				if (r is ParticleSystemRenderer) continue;
				if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
				try { WorldRandomizer.TintTextures(r, tint); } catch { }
			}
			if (!any) { UnityEngine.Object.Destroy(go); return null; }
			Quaternion fix = b.size.x > b.size.z && b.size.x > b.size.y ? Quaternion.Euler(0f, -90f, 0f) : b.size.y > b.size.z && b.size.y > b.size.x ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
			float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)), k = length / Mathf.Max(0.1f, longest);
			Transform body = new GameObject("Body").transform;
			body.SetParent(parent, false);
			go.transform.SetParent(body, false);
			go.transform.localScale = go.transform.localScale * k;
			go.transform.localRotation = fix;
			go.transform.localPosition = -(fix * b.center) * k;
			Vector3 s = fix * b.size * k;
			size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
			return body;
		}
	}
}
