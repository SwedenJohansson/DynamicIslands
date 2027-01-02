using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Raft's open tubes get their ends closed. Some pieces end inside something in Raft's own scenes and have no faces there:
	/// the radio tower's concrete footing (RT_GroundPillar) is twelve sides with no top, under the tower's steel foot; the ice
	/// pillars end in a cave's roof. Bare on an island you looked in from above and straight through the far side, and a castle
	/// wall looked like a bent sheet. A lid is cut to the tube's own rim (read from the mesh), in the piece's own material.
	/// Only the mod's copies, put down by CaveBacks.Add (editor and world): Raft's own islands are untouched.
	/// </summary>
	public static class TubeLids
	{
		/// <summary>Name of the lids' object (under the tube's mesh: both ends in one).</summary>
		public const string Name = "CI lid";

		/// <summary>Mesh: the part of the piece that is the tube. Axis (0 x, 1 y, 2 z) and ends. Spot: a plain place on the piece's
		/// texture (middle and radius) for the lid; none: as large as on the sides, in the middle of the sides' own part of it.</summary>
		sealed class Kind { public string Mesh; public int Axis = 1; public bool Low = true, High = true; public Vector3 Spot; }

		/// <summary>Measured over every piece our islands use (01-02): rings of edges with one face, on an end, that show back faces.</summary>
		static readonly Dictionary<string, Kind> kinds = new Dictionary<string, Kind>
		{
			{ "RT_GroundPillar", new Kind { Mesh = "RT_GroundPillar" } },
			{ "RT_Beam", new Kind { Mesh = "RT_Beam", Axis = 0 } },
			{ "RT_BeamThick", new Kind { Mesh = "RT_BeamThick", Axis = 0 } },
			{ "TP_IcePillar01", new Kind { Mesh = "TP_IcePillar01" } },
			{ "TP_IcePillar02", new Kind { Mesh = "TP_IcePillar02" } },
			{ "TP_IcePillar04_Snow", new Kind { Mesh = "TP_IcePillar04", Spot = new Vector3(0.425f, 0.475f, 0.045f) } },
			{ "TP_MirrorHousing_Rotating", new Kind { Mesh = "TP_MirrorHousing_Rotating", Spot = new Vector3(0.3f, 0.229f, 0.03f) } },
			{ "TP_SeleneReactorControls", new Kind { Mesh = "TP_SeleneReactorControlsBot", Low = false, Spot = new Vector3(0.44f, 0.42f, 0.18f) } },
			{ "TP_LaserEmitter", new Kind { Mesh = "TP_LaserEmitter", Low = false, Spot = new Vector3(0.871f, 0.6125f, 0.066f) } },
			{ "RT_Spotlight", new Kind { Mesh = "RT_Spotlight", Low = false, Spot = new Vector3(0.4675f, 0.725f, 0.034f) } },
			{ "Claw_ControlBoard", new Kind { Mesh = "ClawControlBoard", Low = false, Spot = new Vector3(0.796f, 0.834f, 0.065f) } },
		};

		/// <summary>A piece with an open end that gets closed.</summary>
		public static bool Is(string name) { return !string.IsNullOrEmpty(name) && kinds.ContainsKey(name); }
		/// <summary>All of them (tests).</summary>
		internal static IEnumerable<string> Pieces { get { return kinds.Keys; } }

		/// <summary>One closed end: points (the rim, then its middle), places on the texture, triangles, and the part of the mesh whose material it takes.</summary>
		internal sealed class Lid { public int Part; public Vector3[] At; public Vector2[] Uv; public Vector3 Normal; public int[] Tris; public float Area; }

		sealed class Shape { public List<Lid> Lids; public int Parts; }
		static readonly Dictionary<string, Shape> shapes = new Dictionary<string, Shape>();
		static readonly Dictionary<string, Task<RaftMeshFile.Raw>> files = new Dictionary<string, Task<RaftMeshFile.Raw>>();
		static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();

		/// <summary>The catalogue took this piece in: its mesh is looked up in Raft's files beside the game, so that the first one put down needn't wait.</summary>
		public static void Ahead(GameObject piece, string name)
		{
			Kind k;
			if (piece == null || name == null || !kinds.TryGetValue(name, out k)) return;
			foreach (MeshFilter mf in piece.GetComponentsInChildren<MeshFilter>(true))
				if (IsTube(mf, k)) { File(mf.sharedMesh); return; }
		}

		static bool IsTube(MeshFilter mf, Kind k) { return mf != null && mf.sharedMesh != null && mf.name != Name && mf.name != CaveBacks.Name && mf.sharedMesh.name == k.Mesh; }

		static Task<RaftMeshFile.Raw> File(Mesh m)
		{
			if (m.isReadable) return null;
			Task<RaftMeshFile.Raw> t;
			if (files.TryGetValue(m.name, out t)) return t;
			string folder = Application.dataPath, name = m.name;
			int points = m.vertexCount;
			return files[name] = Task.Run(() => RaftMeshFile.Find(folder, name, points));
		}

		/// <summary>A piece just put down or spawned (its place and size set): its open ends get their lids, once.</summary>
		public static void Add(GameObject piece, string name)
		{
			Kind k;
			if (piece == null || name == null || !kinds.TryGetValue(name, out k)) return;
			bool any = false;
			foreach (MeshFilter mf in piece.GetComponentsInChildren<MeshFilter>(true))
			{
				if (!IsTube(mf, k) || mf.transform.Find(Name) != null) continue;
				MeshRenderer r = mf.GetComponent<MeshRenderer>();
				if (r == null) continue;
				Mesh lid = MeshFor(mf, k);
				if (lid == null) continue;
				var go = new GameObject(Name);
				go.layer = mf.gameObject.layer;
				go.transform.SetParent(mf.transform, false);
				go.AddComponent<MeshFilter>().sharedMesh = lid;
				MeshRenderer lr = go.AddComponent<MeshRenderer>();
				lr.sharedMaterials = r.sharedMaterials;
				lr.shadowCastingMode = r.shadowCastingMode;
				lr.receiveShadows = r.receiveShadows;
				lr.lightProbeUsage = r.lightProbeUsage;
				lr.reflectionProbeUsage = r.reflectionProbeUsage;
				lr.renderingLayerMask = r.renderingLayerMask;
				lr.enabled = r.enabled;
				// (the footing and the beams have a box, closed already; the ice pillars' collider is open as they are: one fell in from above)
				MeshCollider own = mf.GetComponent<MeshCollider>();
				if (own != null && !own.convex && !own.isTrigger) { MeshCollider c = go.AddComponent<MeshCollider>(); c.sharedMesh = lid; c.sharedMaterial = own.sharedMaterial; }
				any = true;
			}
			if (any) WithLods(piece);
		}

		/// <summary>The lids come and go with the tubes they close at a distance.</summary>
		static void WithLods(GameObject piece)
		{
			foreach (LODGroup g in piece.GetComponentsInChildren<LODGroup>(true))
			{
				LOD[] lods = g.GetLODs();
				for (int i = 0; i < lods.Length; i++)
				{
					var all = new List<Renderer>(lods[i].renderers);
					foreach (Renderer r in lods[i].renderers)
					{
						Transform t = r != null ? r.transform.Find(Name) : null;
						Renderer l = t != null ? t.GetComponent<Renderer>() : null;
						if (l != null && !all.Contains(l)) all.Add(l);
					}
					lods[i].renderers = all.ToArray();
				}
				g.SetLODs(lods);
			}
		}

		/// <summary>The lids of this tube, a few millimetres inside its rim whatever its size: what lies flush with the rim (a floor
		/// laid round a pillar) stays on top, and two pillars that stand into each other don't flicker (three depths, by place).</summary>
		static Mesh MeshFor(MeshFilter mf, Kind k)
		{
			Shape s = ShapeOf(mf.sharedMesh, k);
			if (s == null || s.Lids.Count == 0) return null;
			float size = Mathf.Max(0.01f, Mathf.Abs(mf.transform.lossyScale[k.Axis]));
			int step = Mathf.RoundToInt(Mathf.Log(size) / Mathf.Log(1.25f));
			Vector3 at = mf.transform.root == mf.transform ? mf.transform.position : mf.transform.root.InverseTransformPoint(mf.transform.position);
			int depth = Mathf.Abs(Mathf.RoundToInt(at.x * 7f) + Mathf.RoundToInt(at.z * 5f)) % 3;
			string key = k.Mesh + " " + step + " " + depth;
			Mesh m;
			if (made.TryGetValue(key, out m) && m != null) return m;
			float inside = (0.004f + 0.002f * depth) / Mathf.Pow(1.25f, step);
			var points = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>();
			var tris = Enumerable.Range(0, s.Parts).Select(i => new List<int>()).ToArray();
			foreach (Lid l in s.Lids)
			{
				foreach (int i in l.Tris) tris[l.Part].Add(points.Count + i);
				foreach (Vector3 p in l.At) { points.Add(p - l.Normal * inside); normals.Add(l.Normal); }
				uv.AddRange(l.Uv);
			}
			m = new Mesh { name = k.Mesh + " (lid)" };
			m.SetVertices(points); m.SetNormals(normals); m.SetUVs(0, uv);
			m.subMeshCount = s.Parts;
			for (int i = 0; i < tris.Length; i++) m.SetTriangles(tris[i], i);
			m.RecalculateTangents();
			m.RecalculateBounds();
			return made[key] = m;
		}

		static Shape ShapeOf(Mesh m, Kind k)
		{
			Shape s;
			if (shapes.TryGetValue(k.Mesh, out s)) return s;
			try
			{
				Task<RaftMeshFile.Raw> t = File(m);
				RaftMeshFile.Raw raw = t != null ? t.Result : null;
				if (t != null && raw == null) throw new Exception("not in Raft's files with " + m.vertexCount + " points");
				Vector3[] p, n; Vector4[] tan; Vector2[] uv; List<int[]> tris;
				AquaMesh.Read(m, raw, out p, out n, out tan, out uv, out tris);
				s = new Shape { Parts = tris.Count, Lids = Cut(p, uv, tris, k.Axis, k.Low, k.High, k.Spot) };
				if (s.Lids.Count != (k.Low ? 1 : 0) + (k.High ? 1 : 0)) Debug.LogWarning("[CUSTOM ISLANDS] " + k.Mesh + ": " + s.Lids.Count + " open ends found");
			}
			catch (Exception e)
			{
				s = null;
				Debug.LogWarning("[CUSTOM ISLANDS] " + k.Mesh + " stays open at its ends: " + e.GetBaseException().Message);
			}
			return shapes[k.Mesh] = s;
		}

		const long Wide = 1000003;
		static long Edge(int a, int b) { return a * Wide + b; }

		/// <summary>The lids that close a tube's ends: every ring of edges with a face on one side only that lies on the mesh's end
		/// along the axis, filled from its middle. Uses nothing of the running game.</summary>
		internal static List<Lid> Cut(Vector3[] p, Vector2[] uv, List<int[]> tris, int axis, bool low, bool high, Vector3 spot)
		{
			// (the same point with another normal or texture place counts as one)
			var at = new List<Vector3>(); var of = new int[p.Length]; var known = new Dictionary<Vector3Int, int>();
			for (int i = 0; i < p.Length; i++)
			{
				var cell = new Vector3Int((int)Math.Round(p[i].x / 0.002), (int)Math.Round(p[i].y / 0.002), (int)Math.Round(p[i].z / 0.002));
				int w;
				if (!known.TryGetValue(cell, out w)) { known[cell] = w = at.Count; at.Add(p[i]); }
				of[i] = w;
			}
			// (each edge, in the direction its face runs: the part and the face's corners)
			var edges = new Dictionary<long, int[]>();
			for (int part = 0; part < tris.Count; part++)
				for (int i = 0; i + 2 < tris[part].Length; i += 3)
				{
					int[] t = { tris[part][i], tris[part][i + 1], tris[part][i + 2] };
					if (of[t[0]] == of[t[1]] || of[t[1]] == of[t[2]] || of[t[2]] == of[t[0]]) continue;
					for (int e = 0; e < 3; e++) edges[Edge(of[t[e]], of[t[(e + 1) % 3]])] = new[] { part, t[0], t[1], t[2] };
				}
			float min = at.Min(v => v[axis]), max = at.Max(v => v[axis]), near = Mathf.Max(0.01f, 0.01f * (max - min));
			var lids = new List<Lid>();
			foreach (bool top in new[] { false, true })
			{
				if (!(top ? high : low)) continue;
				float end = top ? max : min;
				var next = new Dictionary<int, int>();
				foreach (long e in edges.Keys)
				{
					int a = (int)(e / Wide), b = (int)(e % Wide);
					if (Mathf.Abs(at[a][axis] - end) < near && Mathf.Abs(at[b][axis] - end) < near && !edges.ContainsKey(Edge(b, a))) next[a] = b;
				}
				while (next.Count > 0)
				{
					int first = next.Keys.First(), now = first, to;
					var ring = new List<int>();
					while (next.TryGetValue(now, out to)) { next.Remove(now); ring.Add(now); now = to; }
					if (now != first || ring.Count < 3) continue;
					Lid l = Fill(at, of, p, uv, edges, ring, axis, top, spot);
					if (l != null) lids.Add(l);
				}
			}
			return lids;
		}

		static Lid Fill(List<Vector3> at, int[] of, Vector3[] p, Vector2[] uv, Dictionary<long, int[]> edges, List<int> ring, int axis, bool top, Vector3 spot)
		{
			int n = ring.Count;
			Vector3 middle = Vector3.zero, area = Vector3.zero;
			foreach (int i in ring) middle += at[i] / n;
			// (the lid's faces run against the sides' edges, so they look out where the sides do)
			for (int i = 0; i < n; i++) area += Vector3.Cross(at[ring[(i + 1) % n]] - middle, at[ring[i]] - middle) / 2f;
			var l = new Lid { Area = area.magnitude, Normal = area.normalized, At = new Vector3[n + 1], Uv = new Vector2[n + 1], Tris = new int[3 * n] };
			if (l.Area < 0.02f || (top ? 1f : -1f) * l.Normal[axis] < 0.9f) return null;
			var parts = new Dictionary<int, int>();
			var wide = new List<float>();
			Vector2 from = new Vector2(float.MaxValue, float.MaxValue), till = new Vector2(float.MinValue, float.MinValue);
			for (int i = 0; i < n; i++)
			{
				int[] f = edges[Edge(ring[i], ring[(i + 1) % n])];
				int had; parts.TryGetValue(f[0], out had); parts[f[0]] = had + 1;
				if (uv != null)
					for (int e = 1; e < 4; e++)
					{
						int a = f[e], b = f[e % 3 + 1];
						from = Vector2.Min(from, uv[a]); till = Vector2.Max(till, uv[a]);
						float far = (p[a] - p[b]).magnitude;
						if (far > 0.01f) wide.Add((uv[a] - uv[b]).magnitude / far);
					}
				l.At[i] = at[ring[i]];
				l.Tris[3 * i] = n; l.Tris[3 * i + 1] = (i + 1) % n; l.Tris[3 * i + 2] = i;
				// (a rim that isn't seen whole from its middle would fold over itself: left open)
				if (Vector3.Dot(Vector3.Cross(at[ring[(i + 1) % n]] - middle, at[ring[i]] - middle), l.Normal) < 0f) return null;
			}
			l.At[n] = middle;
			l.Part = parts.OrderByDescending(x => x.Value).First().Key;
			if (uv == null) return l;
			int u = axis == 0 ? 2 : 0, v = axis == 1 ? 2 : 1;
			float round = ring.Max(i => (at[i] - middle).magnitude);
			Vector2 centre = spot; float per = spot.z / round;
			if (spot.z <= 0f)
			{
				wide.Sort();
				centre = (from + till) / 2f;
				Vector2 half = (till - from) / 2f;
				per = Mathf.Min(wide.Count > 0 ? wide[wide.Count / 2] : 1f, Mathf.Min(half.x, half.y) / round);
			}
			for (int i = 0; i <= n; i++) { Vector3 d = l.At[i] - middle; l.Uv[i] = centre + new Vector2(d[u], d[v]) * per; }
			return l;
		}
	}
}
