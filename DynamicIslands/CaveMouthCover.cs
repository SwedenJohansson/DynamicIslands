using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Rock over the gaps between a lone den's front wall (CaveTool.PlugOpening) and the hill over the den (CaveMountain's
	/// skin). The wall is made of cells and leaves out those in the open air, the hill's skin ends at the den's mouth: between
	/// the two you looked into the hill - a torn hole over Frost Hollow's cave mouth, black slits beside The Drowned
	/// Metropolis' - on every third den. The mouth is looked at straight on, ray by ray; where a ray meets the hill's inside or
	/// the den's bare shell first, and where two neighbours lie at different depths with nothing between them, a sheet of the
	/// hill's own rock is laid from edge to edge. The way in's arch stays open. The wall and the skin are left as they are.
	/// </summary>
	public static class CaveMouthCover
	{
		public const string Name = "CaveMouthCover";
		/// <summary>The looks' spacing (m).</summary>
		const float Step = 0.25f;
		/// <summary>How far beside the arch (m) and over it the mouth is looked at.</summary>
		const float Beside = 13f, Above = 14f;
		/// <summary>How far in front of the wall (m) the looks start, and how far behind it they end.</summary>
		const float From = 6f, Behind = 14f;
		/// <summary>Neighbours nearer each other in depth than this (m) have no gap between them; farther than JumpMost it is no gap but the hill behind.</summary>
		const float JumpLeast = 0.3f, JumpMost = 6f;
		/// <summary>The cover lies this far (m) behind the wall's and the skin's own faces where it goes on under them.</summary>
		const float Under = 0.06f;

		/// <summary>A step in the rock at least this deep (m) between two neighbours runs out as a slope of SlopeOut m of depth per m aside or down (not up: there the hill goes back by itself).</summary>
		const float StepFrom = 0.2f, SlopeOut = 0.9f;
		/// <summary>How much deeper (m per m from the arch's edge) the slope may stand out in front of the wall by the way in.</summary>
		const float ByWayIn = 1.3f;

		/// <summary>How many times the light's directions are evened out with their neighbours'.</summary>
		const int LightRounds = 24;

		enum Seen { Sky, Hole, Ground, WayIn, Rock }

		/// <summary>What the last Build found: looks into the hill, gaps between neighbours, and the cover's area (m2). (log, tests)</summary>
		public static int HolesSeen, GapsSeen;
		public static float AreaLaid;
		/// <summary>Tests: keep what Build saw and laid, square by square, in LastMap.</summary>
		public static bool KeepMap;
		public static string LastMap;

		class Look
		{
			public Transform Plug;
			public float Size;
			public Collider[] Rock;   // the wall's outside, the hill's skin, the cover: what is to be seen
			public Collider[] Inside; // the den's own shell: seen from outside it is a hole
			public Terrain Land;
			public Func<float, float, bool> Arch;
		}

		/// <summary>The nearest hit of a ray: faces turned to it only (as a camera sees them), or those turned away too.</summary>
		static bool First(Collider[] cs, Ray ray, float reach, bool backs, ref float near, out RaycastHit hit)
		{
			hit = default(RaycastHit);
			bool any = false, was = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = backs;
			foreach (Collider c in cs)
			{
				RaycastHit h;
				if (c != null && c.Raycast(ray, out h, reach) && h.distance < near) { near = h.distance; hit = h; any = true; }
			}
			Physics.queriesHitBackfaces = was;
			return any;
		}

		/// <summary>What a camera sees along a ray: the hill's or the wall's rock, the ground, the sky, or - a hole - the den's own
		/// shell or nothing but the inside of the hill's skin.</summary>
		static Seen See(Look l, Vector3 from, Vector3 dir, float reach, out RaycastHit hit, out float at)
		{
			RaycastHit h;
			float near = float.MaxValue;
			Seen s = Seen.Sky;
			hit = default(RaycastHit);
			var ray = new Ray(from, dir);
			if (First(l.Rock, ray, reach, false, ref near, out h)) { hit = h; s = Seen.Rock; }
			if (First(l.Inside, ray, reach, false, ref near, out h)) { hit = h; s = Seen.Hole; }
			if (s == Seen.Sky && First(l.Rock, ray, reach, true, ref near, out h)) { hit = h; s = Seen.Hole; near = float.MaxValue; }
			at = near;
			return s;
		}

		/// <summary>A point under the island's ground (its height read, as everywhere: its collider does not answer a look).</summary>
		static bool InGround(Look l, Vector3 p)
		{
			if (l.Land == null || l.Land.SampleHeight(p) + l.Land.transform.position.y <= p.y) return false;
			// (cut away there for a cave - Shellback's den lies in such a hole, and all of its mouth passed as in the ground)
			TerrainData td = l.Land.terrainData;
			Vector3 at = p - l.Land.transform.position;
			int n = td.holesResolution, x = Mathf.FloorToInt(at.x / td.size.x * n), z = Mathf.FloorToInt(at.z / td.size.z * n);
			return x < 0 || z < 0 || x >= n || z >= n || !td.IsHole(x, z);
		}

		/// <summary>How far out from a point by the wall (m, along out) one can stand back and still be over the ground and out of the hill's
		/// foot, at most From; 0: the point is in the ground.</summary>
		static float Clear(Look l, Vector3 at, Vector3 out_, out bool inRock)
		{
			float clear = 0f;
			inRock = false;
			for (float z = 0f; z <= From; z += 0.75f)
			{
				Vector3 p = at + out_ * z;
				if (InGround(l, p)) break;
				RaycastHit h; float near = float.MaxValue;
				// (rock over it, met from under: in the hill's foot out there - by the wall itself the hill's brow may hang over)
				if (z > 2f && First(l.Rock, new Ray(p, Vector3.up), 30f, true, ref near, out h) && h.normal.y > 0f) { inRock = true; break; }
				clear = z;
			}
			return clear;
		}

		static Look LookOf(GameObject den, Collider skin, List<GameObject> made)
		{
			Transform plug = den.transform.Find(CaveTool.PlugName);
			Transform outT = plug != null ? plug.Find(CaveTool.PlugOutName) : null;
			MeshFilter mf = outT != null ? outT.GetComponent<MeshFilter>() : null;
			if (mf == null || mf.sharedMesh == null || skin == null) return null;
			// (the wall's outside is only drawn: a collider of its own for the looks)
			var go = new GameObject("CaveMouthLook") { layer = 2 }; // (Ignore Raycast: only these looks ask it)
			made.Add(go);
			go.transform.SetParent(outT, false);
			MeshCollider mc = go.AddComponent<MeshCollider>();
			mc.sharedMesh = mf.sharedMesh;
			var rock = new List<Collider> { mc, skin };
			Transform cover = plug.Find(Name);
			if (cover != null) rock.AddRange(cover.GetComponents<Collider>());
			CaveMountain hill = den.GetComponentInParent<CaveMountain>();
			return new Look
			{
				Plug = plug, Size = Mathf.Max(0.1f, plug.lossyScale.x), Rock = rock.ToArray(),
				Inside = den.GetComponentsInChildren<Collider>(false).Where(c => c.enabled && !c.isTrigger && !c.transform.IsChildOf(plug)).ToArray(),
				Land = hill != null ? hill.GetComponentInChildren<Terrain>() : null,
			};
		}

		/// <summary>The faces of the hill's skin that stand on edge in the way in (the last Build took them out). (log, tests)</summary>
		public static int FinsSeen;

		/// <summary>
		/// Faces of the hill's skin that hang in the way in itself, up to 4 m out from the wall: a strip of a step's side left there by itself,
		/// seen as a dark board across the arch (12-30, The Iron Whale - Engine Decks). Counted, and taken out of the skin: the whole
		/// face, for what is left over the arch would hang there as a fin. Not the ground at the mouth's foot.
		/// </summary>
		public static int FinsInWay(GameObject den, MeshRenderer skin, bool takeOut)
		{
			Transform plug = den != null ? den.transform.Find(CaveTool.PlugName) : null;
			MeshFilter mf = skin != null ? skin.GetComponent<MeshFilter>() : null;
			Mesh mesh = mf != null ? mf.sharedMesh : null;
			if (plug == null || mesh == null || !mesh.isReadable) return 0;
			float s = Mathf.Max(0.1f, plug.lossyScale.x);
			Vector2 mid = CaveTool.WayInMiddle, half = CaveTool.WayInHalf;
			float near = CaveTool.WallPlane + 0.1f / s, far = CaveTool.WallPlane + 4f / s, foot = mid.y - half.y + 0.5f / s;
			Matrix4x4 to = plug.worldToLocalMatrix * skin.transform.localToWorldMatrix;
			Vector3[] v = mesh.vertices;
			for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]);
			int fins = 0;
			for (int sub = 0; sub < mesh.subMeshCount; sub++)
			{
				int[] t = mesh.GetTriangles(sub);
				List<int> keep = null;
				for (int f = 0; f + 2 < t.Length; f += 3)
				{
					Vector3 a = v[t[f]], b = v[t[f + 1]], e = v[t[f + 2]];
					bool fin = false;
					if (Mathf.Min(a.z, Mathf.Min(b.z, e.z)) < far && Mathf.Max(a.z, Mathf.Max(b.z, e.z)) > near
						&& Mathf.Min(a.x, Mathf.Min(b.x, e.x)) < mid.x + half.x && Mathf.Max(a.x, Mathf.Max(b.x, e.x)) > mid.x - half.x
						&& Mathf.Min(a.y, Mathf.Min(b.y, e.y)) < mid.y + half.y && Mathf.Max(a.y, Mathf.Max(b.y, e.y)) > foot)
					{
						Vector3 n = Vector3.Cross(b - a, e - a).normalized;
						if (Mathf.Abs(n.y) < 0.5f)
							for (int i = 0; i <= 12 && !fin; i++)
								for (int k = 0; k <= 12 - i && !fin; k++)
								{
									Vector3 p = a + (b - a) * (i / 12f) + (e - a) * (k / 12f);
									fin = p.z > near && p.z < far && p.y > foot && CaveTool.WayInQ(p.x, p.y) < 0.9f;
								}
					}
					if (fin)
					{
						fins++;
						if (takeOut && keep == null) { keep = new List<int>(t.Length); for (int i = 0; i < f; i++) keep.Add(t[i]); }
					}
					else if (keep != null) { keep.Add(t[f]); keep.Add(t[f + 1]); keep.Add(t[f + 2]); }
				}
				if (keep != null) mesh.SetTriangles(keep, sub);
			}
			if (fins > 0 && takeOut)
			{
				MeshCollider col = skin.GetComponent<MeshCollider>();
				if (col != null) { col.sharedMesh = null; col.sharedMesh = mesh; }
				Debug.Log("[CUSTOM ISLANDS] Den's mouth: " + fins + " face(s) of the hill hung in the way in: taken out");
			}
			return fins;
		}

		/// <summary>
		/// Lays the cover over a walled lone den's mouth, its wall already drawn as the hill (WallLikeHill). Laid anew when there is one.
		/// Returns its faces, 0: nothing to cover.
		/// </summary>
		public static int Build(GameObject den, MeshRenderer skin)
		{
			int faces = 0;
			for (IEnumerator e = Steps(den, skin, long.MaxValue, f => faces = f); e.MoveNext(); ) { }
			return faces;
		}

		/// <summary>Build a little each frame (12-30: 0.3 s at once for every den, a jerk as the island came up).</summary>
		public static IEnumerator BuildLater(GameObject den, MeshRenderer skin)
		{
			while (busy) yield return null; // (one den at a time)
			busy = true;
			int faces = -1, frames = 0;
			long spent = 0, longest = 0;
			var watch = new System.Diagnostics.Stopwatch();
			IEnumerator e = Steps(den, skin, SliceMs, f => faces = f);
			while (true)
			{
				watch.Restart();
				bool more = false;
				try { more = e.MoveNext(); }
				catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Covering the gaps by a den's mouth failed: " + x.Message); }
				spent += watch.ElapsedMilliseconds; longest = Math.Max(longest, watch.ElapsedMilliseconds); frames++;
				if (!more) break;
				yield return null;
			}
			(e as IDisposable)?.Dispose();
			busy = false;
			if (faces >= 0) Debug.Log("[CUSTOM ISLANDS] Den's mouth: " + HolesSeen + " look(s) into the hill, " + GapsSeen + " gap(s), " + faces + " faces of rock laid over them, "
				+ AreaLaid.ToString("0.0") + " m2, " + spent + " ms in " + frames + " frames, the longest " + longest);
			if (den != null) CaveLit.Mark(den);
		}

		static bool busy;
		const long SliceMs = 3;

		static IEnumerator Steps(GameObject den, MeshRenderer skin, long sliceMs, Action<int> done)
		{
			HolesSeen = GapsSeen = 0; AreaLaid = 0f;
			var slice = System.Diagnostics.Stopwatch.StartNew();
			Transform plug = den != null ? den.transform.Find(CaveTool.PlugName) : null;
			MeshCollider skinCol = skin != null ? skin.GetComponent<MeshCollider>() : null;
			if (plug == null || skinCol == null) { done(0); yield break; }
			Transform old = plug.Find(Name);
			if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
			var made = new List<GameObject>();
			try
			{
				FinsSeen = FinsInWay(den, skin, true);
				if (slice.ElapsedMilliseconds >= sliceMs) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Look l = LookOf(den, skinCol, made);
				if (l == null) { done(0); yield break; }
				Physics.SyncTransforms();
				float s = l.Size, c = Step / s;
				Vector2 mid = CaveTool.WayInMiddle, half = CaveTool.WayInHalf;
				float zf = CaveTool.WallPlane;
				float x0 = mid.x - half.x - Beside / s, y0 = mid.y - half.y - 0.5f / s;
				int nx = Mathf.CeilToInt((2f * half.x + 2f * Beside / s) / c) + 1, ny = Mathf.CeilToInt((2f * half.y + Above / s) / c) + 1;
				var seen = new Seen[nx, ny];
				var d = new float[nx, ny]; // (depth, the wall's own units: along its way out, 0 at its plane)
				var norm = new Vector3[nx, ny];
				var least = new float[nx, ny]; // (over a hole: in front of the den's shell seen in it)
				Vector3 outward = plug.forward;
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						if (k % 8 == 0) if (slice.ElapsedMilliseconds >= sliceMs) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						float px = x0 + i * c, py = y0 + k * c;
						d[i, k] = float.NaN; least[i, k] = float.NegativeInfinity;
						if (CaveTool.WayInQ(px, py) < 1f) { seen[i, k] = Seen.WayIn; continue; }
						RaycastHit h; float at; bool inRock;
						// (the look from over the ground: 9 m out it began under Frost Hollow's snow, met the skin's foot down there, and boards
						// of rock were laid out over the snow)
						float back = Clear(l, plug.TransformPoint(new Vector3(px, py, zf)), outward, out inRock);
						if (back < 0.5f) { seen[i, k] = Seen.Ground; continue; }
						seen[i, k] = See(l, plug.TransformPoint(new Vector3(px, py, zf + back / s)), -outward, back + Behind, out h, out at);
						if (seen[i, k] == Seen.Rock) { d[i, k] = (back - at - Under) / s; if (h.collider == skinCol) norm[i, k] = h.normal; } // (the wall's own faces lean into the way in: lit by them the cover drew a dark ring round the arch)
						if (seen[i, k] == Seen.Hole) { HolesSeen++; if (at < back + Behind) least[i, k] = (back - at + Under) / s; }
					}
				// (a gap between two neighbours: both rock, at different depths, and from the one behind toward the one in front no rock's face between)
				var first = (float[,])d.Clone();
				Func<int, int, int, int, bool> gap = (i, k, a, b) =>
				{
					if (seen[i, k] != Seen.Rock || seen[a, b] != Seen.Rock) return false;
					float jump = Mathf.Abs(d[i, k] - d[a, b]) * s;
					if (jump < JumpLeast || jump > JumpMost) return false;
					bool behind = d[i, k] < d[a, b];
					int bi = behind ? i : a, bk = behind ? k : b, fi = behind ? a : i, fk = behind ? b : k;
					for (int t = 1; t <= 3; t++)
					{
						float z = zf + Mathf.Lerp(d[bi, bk], d[fi, fk], t * 0.25f);
						Vector3 p = plug.TransformPoint(new Vector3(x0 + bi * c, y0 + bk * c, z)), q = plug.TransformPoint(new Vector3(x0 + fi * c, y0 + fk * c, z));
						RaycastHit h; float near = float.MaxValue;
						var ray = new Ray(p, (q - p).normalized);
						bool rock = First(l.Rock, ray, (q - p).magnitude * 1.5f, true, ref near, out h) && Vector3.Dot(h.normal, q - p) < 0f;
						if (!rock && !InGround(l, (p + q) * 0.5f)) return true;
					}
					return false;
				};
				Func<int, int, int, int, bool> step = (i, k, a, b) =>
				{
					float j = seen[i, k] == Seen.Rock && seen[a, b] == Seen.Rock ? Mathf.Abs(d[i, k] - d[a, b]) * s : 0f;
					return j > JumpLeast && j < JumpMost;
				};
				var lay = new bool[nx, ny]; // (squares, by their lower left corner)
				Action<int, int> mark = (i, k) => { if (i >= 0 && k >= 0 && i < nx - 1 && k < ny - 1) lay[i, k] = true; };
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						if (k % 8 == 0) if (slice.ElapsedMilliseconds >= sliceMs) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						// (one square more round a hole: its edge runs between the looks)
						if (seen[i, k] == Seen.Hole) for (int a = -2; a <= 1; a++) for (int b = -2; b <= 1; b++) mark(i + a, k + b);
						// (a step aside or under an overhang too, though a face closes it: it stands along the look and faces away from the
						// light, a black sliver beside the mouth; up the hill, a step closed by the hill's own slope is left)
						if (i + 1 < nx && (step(i, k, i + 1, k) || gap(i, k, i + 1, k))) { GapsSeen++; mark(i, k); mark(i, k - 1); }
						if (k + 1 < ny && (d[i, k + 1] > d[i, k] && step(i, k, i, k + 1) || gap(i, k, i, k + 1))) { GapsSeen++; mark(i, k); mark(i - 1, k); }
					}
				// (where the rock steps back aside of a point or under it - the points the slopes run out from)
				var edge = new Dictionary<int, float>();
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						if (seen[i, k] != Seen.Rock) continue;
						Func<int, int, bool> back = (a, b) =>
						{
							if (a < 0 || b < 0 || a >= nx || b >= ny) return false;
							if (seen[a, b] == Seen.Hole) return true;
							float j = (d[i, k] - d[a, b]) * s;
							return seen[a, b] == Seen.Rock && j > StepFrom && j < JumpMost;
						};
						// (the slope begins one square on, as far out as the edge itself and a finger more: begun at the edge the outermost bit
						// of the step's own face stood bare beside it, still a black sliver)
						foreach (int f in new[] { back(i - 1, k) ? (i - 1) * ny + k : -1, back(i + 1, k) ? (i + 1) * ny + k : -1, back(i, k - 1) ? i * ny + k - 1 : -1 })
							if (f >= 0) { float e = d[i, k] + (Under + 0.02f) / s, had; if (!edge.TryGetValue(f, out had) || e > had) edge[f] = e; }
					}
				if (HolesSeen + GapsSeen + edge.Count == 0) { done(0); yield break; }
				// (over a hole and by the ground: the depth runs evenly between the rock round it)
				var free = new List<int>();
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
						if (seen[i, k] == Seen.Hole || seen[i, k] == Seen.Ground) free.Add(i * ny + k);
				for (int round = 0; round < 400; round++)
				{
					if (slice.ElapsedMilliseconds >= sliceMs) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
					float most = 0f;
					foreach (int f in free)
					{
						int i = f / ny, k = f % ny, n = 0; float sum = 0f;
						for (int e = 0; e < 4; e++)
						{
							int a = i + (e == 0 ? 1 : e == 1 ? -1 : 0), b = k + (e == 2 ? 1 : e == 3 ? -1 : 0);
							if (a < 0 || b < 0 || a >= nx || b >= ny || float.IsNaN(d[a, b])) continue;
							sum += d[a, b]; n++;
						}
						if (n == 0) continue;
						float to = Mathf.Max(sum / n, least[i, k]);
						most = Mathf.Max(most, float.IsNaN(d[i, k]) ? 1f : Mathf.Abs(to - d[i, k]));
						d[i, k] = to;
					}
					if (most < 0.004f) break;
				}
				// (the slopes: from each step's front edge the depth falls SlopeOut per m aside and down, until it meets the rock behind;
				// by the way in no farther out than its distance from the arch allows, so the way in stays as wide as it was)
				var slope = new float[nx, ny];
				for (int i = 0; i < nx; i++) for (int k = 0; k < ny; k++) slope[i, k] = float.NegativeInfinity;
				var open = new Queue<int>();
				foreach (var f in edge) if (!float.IsNaN(d[f.Key / ny, f.Key % ny])) { slope[f.Key / ny, f.Key % ny] = f.Value; open.Enqueue(f.Key); }
				float fall = SlopeOut * c;
				while (open.Count > 0)
				{
					int f = open.Dequeue(), i = f / ny, k = f % ny;
					for (int e = 0; e < 5; e++)
					{
						int a = i + (e == 0 || e == 3 ? 1 : e == 1 || e == 4 ? -1 : 0), b = k + (e >= 2 ? -1 : 0);
						if (a < 0 || b < 0 || a >= nx || seen[a, b] == Seen.WayIn || seen[a, b] == Seen.Sky || seen[a, b] == Seen.Ground || float.IsNaN(d[a, b])) continue; // (not out over the ground: there it lay as loose boards beside the way in)
						float to = slope[i, k] - fall * (e >= 3 ? 1.414f : 1f);
						if (to <= d[a, b] || to <= slope[a, b] + 0.0005f) continue;
						slope[a, b] = to;
						open.Enqueue(a * ny + b);
					}
				}
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						if (float.IsNaN(d[i, k]) || !(slope[i, k] > d[i, k])) continue;
						float px = x0 + i * c, py = y0 + k * c;
						float away = Mathf.Max(0f, CaveTool.WayInQ(px, py) - 1.05f) * half.x; // (from the arch's edge, about)
						float to = Mathf.Min(slope[i, k], d[i, k] + away * ByWayIn);
						if ((to - d[i, k]) * s < 0.12f) continue;
						d[i, k] = to;
						for (int a = -1; a <= 0; a++) for (int b = -1; b <= 0; b++) mark(i + a, k + b);
					}
				if (KeepMap)
				{
					var map = new System.Text.StringBuilder();
					map.Append(nx + " " + ny + " " + s.ToString("0.###") + "\n");
					for (int k = ny - 1; k >= 0; k--)
					{
						for (int i = 0; i < nx; i++) map.Append((seen[i, k] == Seen.Sky ? "S" : seen[i, k] == Seen.Hole ? "H" : seen[i, k] == Seen.Ground ? "G" : seen[i, k] == Seen.WayIn ? "A" : norm[i, k] != Vector3.zero ? "R" : "W")
							+ (lay[i, k] ? "*" : "") + (float.IsNaN(first[i, k]) ? "" : first[i, k].ToString("0.00")) + (float.IsNaN(d[i, k]) ? "" : "/" + d[i, k].ToString("0.00")) + " ");
						map.Append("\n");
					}
					LastMap = map.ToString();
				}
				// (lit as the hill round it: the rock's own directions, evened out over a metre or two - each face by its own direction drew
				// dark and white bits and a dark ring round the arch)
				for (int round = 0; round < LightRounds; round++)
				{
					if (slice.ElapsedMilliseconds >= sliceMs) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
					var even = new Vector3[nx, ny];
					for (int i = 0; i < nx; i++)
						for (int k = 0; k < ny; k++)
						{
							Vector3 sum = Vector3.zero;
							for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(nx - 1, i + 1); a++)
								for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(ny - 1, k + 1); b++) sum += norm[a, b];
							if (sum.sqrMagnitude < 1e-6f) sum = norm[i, k];
							even[i, k] = sum.sqrMagnitude > 1e-6f ? sum.normalized : Vector3.zero;
						}
					norm = even;
				}
				var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
				Transform skT = skin.transform;
				Vector2[] off = CaveTool.SkinUvOffsets(skinCol.sharedMesh);
				Func<int, int, Vector3> at3 = (i, k) => plug.TransformPoint(new Vector3(x0 + i * c, y0 + k * c, zf + d[i, k]));
				Action<int, int, int, int, int, int> tri = (i0, k0, i1, k1, i2, k2) =>
				{
					if (float.IsNaN(d[i0, k0]) || float.IsNaN(d[i1, k1]) || float.IsNaN(d[i2, k2])) return;
					Vector3 a = at3(i0, k0), b = at3(i1, k1), e = at3(i2, k2), fn = Vector3.Cross(b - a, e - a);
					AreaLaid += fn.magnitude * 0.5f;
					fn = fn.normalized;
					if (Vector3.Dot(fn, outward) < 0f) { Vector3 w = b; b = e; e = w; fn = -fn; int x = i1; i1 = i2; i2 = x; x = k1; k1 = k2; k2 = x; }
					// (mapped as the skin: from the side the face looks at most, in the skin's own metres)
					Vector3 ln = skT.InverseTransformDirection(fn);
					float ax = Mathf.Abs(ln.x), ay = Mathf.Abs(ln.y), az = Mathf.Abs(ln.z);
					int side = ay >= ax && ay >= az ? 1 : ax >= az ? 0 : 2;
					int[] ii = { i0, i1, i2 }, kk = { k0, k1, k2 };
					Vector3[] p = { a, b, e };
					for (int j = 0; j < 3; j++)
					{
						Vector3 near = norm[ii[j], kk[j]];
						tris.Add(verts.Count);
						verts.Add(plug.InverseTransformPoint(p[j]));
						norms.Add(plug.InverseTransformDirection(near.sqrMagnitude > 1e-6f ? (fn * 0.15f + near.normalized).normalized : fn).normalized);
						uvs.Add(CaveTool.SkinSideUv(side, skT.InverseTransformPoint(p[j])) + off[side]);
					}
				};
				for (int i = 0; i < nx - 1; i++)
					for (int k = 0; k < ny - 1; k++)
					{
						if (k % 8 == 0) if (slice.ElapsedMilliseconds >= sliceMs) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						if (!lay[i, k]) continue;
						if (seen[i, k] == Seen.Ground && seen[i + 1, k] == Seen.Ground && seen[i, k + 1] == Seen.Ground && seen[i + 1, k + 1] == Seen.Ground) continue;
						if ((i + k) % 2 == 0) { tri(i, k, i + 1, k, i + 1, k + 1); tri(i, k, i + 1, k + 1, i, k + 1); }
						else { tri(i, k, i + 1, k, i, k + 1); tri(i + 1, k, i + 1, k + 1, i, k + 1); }
					}
				if (tris.Count == 0) { done(0); yield break; }
				var mesh = new Mesh { name = Name };
				if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
				mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
				mesh.RecalculateBounds();
				var go = new GameObject(Name) { layer = plug.gameObject.layer };
				go.transform.SetParent(plug, false);
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer r = go.AddComponent<MeshRenderer>();
				r.sharedMaterial = skin.sharedMaterial;
				r.shadowCastingMode = ShadowCastingMode.Off;
				r.receiveShadows = false; // (a step's own edge threw its shadow on the slope that hides it: black again)
				r.lightProbeUsage = skin.lightProbeUsage;
				r.reflectionProbeUsage = skin.reflectionProbeUsage;
				var block = new MaterialPropertyBlock();
				skin.GetPropertyBlock(block);
				r.SetPropertyBlock(block);
				go.AddComponent<CaveTool.HillWall>(); // (lit as the hill, not as the den's room)
				go.AddComponent<MeshCollider>().sharedMesh = mesh;
				done(tris.Count / 3);
			}
			finally
			{
				foreach (GameObject go in made) if (go != null) UnityEngine.Object.DestroyImmediate(go);
			}
		}

		/// <summary>
		/// Tests: looks into the hill by a den's mouth, not through its arch, from turn degrees beside straight on (0.25 m apart);
		/// where the first is; -1: no wall. withCover false: as it was before the cover.
		/// </summary>
		public static int Holes(GameObject den, MeshRenderer skin, float turn, bool withCover, out int looks, out Vector3 first)
		{
			looks = 0; first = Vector3.zero;
			MeshCollider skinCol = skin != null ? skin.GetComponent<MeshCollider>() : null;
			var made = new List<GameObject>();
			bool backs = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
				Look l = den != null && skinCol != null ? LookOf(den, skinCol, made) : null;
				if (l == null) return -1;
				if (!withCover) l.Rock = l.Rock.Where(r => r.name != Name).ToArray();
				Physics.SyncTransforms();
				float s = l.Size, c = Step / s;
				Vector2 mid = CaveTool.WayInMiddle, half = CaveTool.WayInHalf;
				Vector3 dir = Quaternion.AngleAxis(turn, l.Plug.up) * -l.Plug.forward;
				int holes = 0;
				for (float px = mid.x - half.x - (Beside - 1f) / s; px <= mid.x + half.x + (Beside - 1f) / s; px += c)
					for (float py = mid.y - half.y + 0.3f / s; py <= mid.y + half.y + (Above - 1f) / s; py += c)
					{
						Vector3 aim = l.Plug.TransformPoint(new Vector3(px, py, CaveTool.WallPlane));
						RaycastHit h; float at; bool inRock; float back = Clear(l, aim, -dir, out inRock);
						if (back < 1f || inRock) continue; // (by the foot of the hill, no look from over the ground)
						Seen seen = See(l, aim - dir * back, dir, back + Behind, out h, out at);
						looks++;
						if (seen != Seen.Hole) continue;
						// (through the arch, or by its edge into the way in's sleeve: no hole)
						Vector3 lp = l.Plug.InverseTransformPoint(h.point), lf = l.Plug.InverseTransformPoint(aim - dir * back);
						bool wayIn = false;
						for (int t = 0; t <= 8 && !wayIn; t++)
						{
							float z = CaveTool.WallPlane + Mathf.Lerp(1.5f, -CaveTool.PlugFunnel - 0.5f, t / 8f), f = (z - lf.z) / Mathf.Min(-0.001f, lp.z - lf.z);
							wayIn = CaveTool.WayInQ(Mathf.LerpUnclamped(lf.x, lp.x, f), Mathf.LerpUnclamped(lf.y, lp.y, f)) < 1.12f;
						}
						if (wayIn) continue;
						if (holes++ == 0) first = aim;
					}
				return holes;
			}
			finally
			{
				Physics.queriesHitBackfaces = backs;
				foreach (GameObject go in made) if (go != null) UnityEngine.Object.DestroyImmediate(go);
			}
		}
	}
}
