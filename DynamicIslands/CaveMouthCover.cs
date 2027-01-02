using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
		/// <summary>How far (m) in front of the den's own wall it lies, and how far its edge goes back into the way in: the wall itself is
		/// never seen from outside. Lit by the hill's whole slope it stood as a pale jagged ring round the arch, in the hill's shade most
		/// of all (12-30, The Iron Whale - Engine Decks).</summary>
		const float Over = 0.1f, IntoWay = 0.3f;

		/// <summary>A step in the rock at least this deep (m) between two neighbours runs out as a slope of SlopeOut m of depth per m aside or down (not up: there the hill goes back by itself).</summary>
		const float StepFrom = 0.2f, SlopeOut = 0.9f;
		/// <summary>How far (m per m) the rock may go back downward under what stands over it.</summary>
		const float HangDown = 0.04f;
		/// <summary>How far the rock over and next to the way in leans out per metre down (the hills beside it lean about 0.3).</summary>
		const float LeanDown = 0.25f;
		/// <summary>... and at most this far (m) out in front of the rock on both its sides at the same height: under a sheer cliff it stood out as a
		/// 3 m thick block round the arch, Ironreef Caverns 12-31.</summary>
		internal static float LeanMost = 0.4f;
		/// <summary>Tests: the hollows under the ledges left as they were (to compare).</summary>
		internal static bool Hangs;
		/// <summary>How far out (m per m from the arch's edge) the rock may stand in front of the wall by the way in: steep, so the opening keeps the arch's shape.</summary>
		const float ByWayIn = 9f;
		/// <summary>How many times the rock over a step is evened out with its neighbours.</summary>
		const int SoftRounds = 7;

		/// <summary>How many times the light's directions are evened out with their neighbours'.</summary>
		const int LightRounds = 24;
		/// <summary>The cover is lit as the hill's free rock within a few metres is on the whole (test: CISeamless around off|on).</summary>
		internal static bool AsAround = true;
		/// <summary>The hill's own rock is laid over up to the arch's edge too, not only the den's wall: the hill ends there in the stairs of its strips (12-31).</summary>
		internal static bool ToArch = true;
		/// <summary>Tests: false = the cover stands as sheer over the den's own wall as that wall does.</summary>
		internal static bool WallLeans = true;

		/// <summary>For every square: the mean direction of the hill's rock round it that the cover leaves as it is (none near: zero).</summary>
		static Vector3[,] Around(Vector3[,] norm, float[,] share, int nx, int ny)
		{
			var sum = new Vector3[nx + 1, ny + 1]; var count = new int[nx + 1, ny + 1]; var mean = new Vector3[nx, ny];
			for (int i = 0; i < nx; i++)
				for (int k = 0; k < ny; k++)
				{
					bool free = share[i, k] <= 0f && norm[i, k] != Vector3.zero;
					sum[i + 1, k + 1] = sum[i, k + 1] + sum[i + 1, k] - sum[i, k] + (free ? norm[i, k].normalized : Vector3.zero);
					count[i + 1, k + 1] = count[i, k + 1] + count[i + 1, k] - count[i, k] + (free ? 1 : 0);
				}
			for (int i = 0; i < nx; i++)
				for (int k = 0; k < ny; k++)
				{
					for (int r = 12; r <= 48; r *= 2) // (3 to 12 m)
					{
						int a = Mathf.Max(0, i - r), b = Mathf.Min(nx, i + r + 1), e = Mathf.Max(0, k - r), f = Mathf.Min(ny, k + r + 1);
						if (count[b, f] - count[a, f] - count[b, e] + count[a, e] < r * r / 3) continue;
						Vector3 m = sum[b, f] - sum[a, f] - sum[b, e] + sum[a, e];
						if (m.sqrMagnitude > 1f) mean[i, k] = m.normalized;
						break;
					}
				}
			return mean;
		}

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

		/// <summary>What grows or lies about by itself: rock may close over it.</summary>
		static readonly System.Text.RegularExpressions.Regex Wild = new System.Text.RegularExpressions.Regex(
			"Cave|Grass|Bush|Fern|Flower|Rock|Boulder|Vine|Ivy|Coral|Tree|Palm|Pine|Monstera|Mushroom|Weed|Dirt|Terrain|Pickup|Leaf|Plant|Reed|Creature|Kelp|Tunnel|Dig", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

		/// <summary>Where the cover may not lean out, for the island's own things right before it (12-31): 1 at each of them, 0 from 2.5 m beside it.
		/// Leaning, it closed over Ironreef Caverns' timber frame and a note on Balboa Remade; cut back to behind them instead it had a hollow
		/// with hard, dark edges round every bamboo and was torn open under Frost Hollow's antenna. null = nothing stands there.</summary>
		static float[,] HeldBack(Transform plug, GameObject den, float s, float x0, float y0, float c, int nx, int ny, float[,] d)
		{
			CaveMountain hill = den.GetComponentInParent<CaveMountain>();
			if (hill == null) return null;
			float[,] hold = null;
			foreach (Transform o in hill.transform)
			{
				if (!o.gameObject.activeSelf || den.transform.IsChildOf(o) || Wild.IsMatch(o.name)) continue;
				Vector3 p = plug.InverseTransformPoint(o.position);
				if (Mathf.Abs(p.x - x0 - nx * c * 0.5f) > 30f / s || p.z < CaveTool.WallPlane - 15f / s || p.z > CaveTool.WallPlane + 30f / s) continue;
				Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
				foreach (MeshFilter mf in o.GetComponentsInChildren<MeshFilter>(false))
				{
					Renderer r = mf.GetComponent<Renderer>();
					if (mf.sharedMesh == null || r == null || !r.enabled) continue;
					Bounds b = mf.sharedMesh.bounds;
					for (int e = 0; e < 8; e++)
					{
						Vector3 q = plug.InverseTransformPoint(mf.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((e & 1) * 2 - 1, (e & 2) - 1, (e & 4) / 2 - 1))));
						lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q);
					}
				}
				// (in front of the den's wall, as most of it: not what stands in the cave)
				if (lo.x > hi.x || hi.y < y0 || lo.y > y0 + ny * c) continue;
				if ((lo.z + hi.z) * 0.5f < CaveTool.WallPlane - 0.3f / s) continue; // (a hollow round a frame right at the wall was a ragged hole over the arch, Ironreef Caverns)
				// (only what the leaning rock comes near)
				float back = lo.z - CaveTool.WallPlane, most = float.NegativeInfinity;
				int i0 = Mathf.Max(0, Mathf.FloorToInt((lo.x - x0) / c)), i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((hi.x - x0) / c));
				int k0 = Mathf.Max(0, Mathf.FloorToInt((lo.y - y0) / c)), k1 = Mathf.Min(ny - 1, Mathf.CeilToInt((hi.y - y0) / c));
				for (int i = i0; i <= i1; i++) for (int k = k0; k <= k1; k++) if (!float.IsNaN(d[i, k])) most = Mathf.Max(most, d[i, k]);
				if (back > most + 0.5f / s) continue;
				if (hold == null) hold = new float[nx, ny];
				for (int i = 0; i < nx; i++)
				{
					float px = x0 + i * c, dx = Mathf.Max(0f, Mathf.Max(lo.x - px, px - hi.x));
					for (int k = 0; k < ny; k++)
					{
						float py = y0 + k * c, dy = Mathf.Max(0f, Mathf.Max(lo.y - py, py - hi.y));
						hold[i, k] = Mathf.Max(hold[i, k], 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Sqrt(dx * dx + dy * dy) * s - 0.5f) / 2f));
					}
				}
			}
			return hold;
		}

		/// <summary>Tests: false = the cover closes over what stands before the hill.</summary>
		internal static bool KeepsClear = true;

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

		/// <summary>An upright face of the hill's skin (its triangles between two upright lines). (FinsInWay)</summary>
		sealed class Strip { public Vector2 A, B; public float Foot = float.MaxValue, Top = float.MinValue, Wide; public Vector3 Mid; public List<Vector2Int> Faces = new List<Vector2Int>(); }

		static void Upright(Vector3 a, Vector3 b, Vector3 e, int sub, int f, float s, Vector2 mid, Vector2 half, Dictionary<Vector4, Strip> strips, Dictionary<Vector2, List<Strip>> lines)
		{
			if (Mathf.Abs((a.x + b.x + e.x) / 3f - mid.x) > half.x * 2.2f || Mathf.Abs((a.z + b.z + e.z) / 3f - CaveTool.WallPlane) > 4f / s) return;
			Func<Vector3, Vector2> line = p => new Vector2(Mathf.Round(p.x * s * 50f), Mathf.Round(p.z * s * 50f));
			Vector2 la = line(a), lb = line(b), le = line(e);
			// (upright: two of its corners on one line)
			Vector2 one = la == lb || la == le ? la : lb == le ? lb : Vector2.positiveInfinity;
			if (float.IsInfinity(one.x)) return;
			Vector2 two = la != one ? la : lb != one ? lb : le;
			if (two == one) return;
			if (two.x < one.x || two.x == one.x && two.y < one.y) { Vector2 w = one; one = two; two = w; }
			var key = new Vector4(one.x, one.y, two.x, two.y);
			Strip r;
			if (!strips.TryGetValue(key, out r))
			{
				strips[key] = r = new Strip { A = one, B = two, Wide = (two - one).magnitude / (s * 50f), Mid = (a + b + e) / 3f };
				foreach (Vector2 l in new[] { one, two }) { List<Strip> at; if (!lines.TryGetValue(l, out at)) lines[l] = at = new List<Strip>(); at.Add(r); }
			}
			r.Foot = Mathf.Min(r.Foot, Mathf.Min(a.y, Mathf.Min(b.y, e.y))); r.Top = Mathf.Max(r.Top, Mathf.Max(a.y, Mathf.Max(b.y, e.y)));
			r.Faces.Add(new Vector2Int(sub, f));
		}

		/// <summary>The faces of the hill's skin that stand on edge in the way in (the last Build took them out). (log, tests)</summary>
		public static int FinsSeen;

		/// <summary>
		/// Faces of the hill's skin that hang in the way in itself, up to 4 m out from the wall: a strip of a step's side left there by itself,
		/// seen as a dark board across the arch (12-30, The Iron Whale - Engine Decks). Counted, and taken out of the skin: the whole
		/// face, for what is left over the arch would hang there as a fin. Not the ground at the mouth's foot.
		/// </summary>
		internal static bool ListStrips; // (tests: every narrow upright strip by the arch in the log)
		public static int FinsInWay(GameObject den, MeshRenderer skin, bool takeOut)
		{
			int fins = 0;
			for (IEnumerator e = FinSteps(den, skin, takeOut, false, n => fins = n); e.MoveNext(); ) { }
			return fins;
		}

		/// <summary>Waits for work done beside the game: a frame at a time, or (not later) here and now.</summary>
		static bool Wait(Task t, bool later)
		{
			if (!later && !t.IsCompleted) t.Wait();
			if (t.IsCompleted && t.IsFaulted) throw t.Exception.InnerException ?? t.Exception;
			return !t.IsCompleted;
		}

		/// <summary>FinsInWay, the counting and the collider's baking beside the game (12-31: they took 0.1-0.2 s in one frame).</summary>
		static IEnumerator FinSteps(GameObject den, MeshRenderer skin, bool takeOut, bool later, Action<int> done)
		{
			done(0);
			Transform plug = den != null ? den.transform.Find(CaveTool.PlugName) : null;
			MeshFilter mf = skin != null ? skin.GetComponent<MeshFilter>() : null;
			Mesh mesh = mf != null ? mf.sharedMesh : null;
			if (plug == null || mesh == null || !mesh.isReadable) yield break;
			float s = Mathf.Max(0.1f, plug.lossyScale.x);
			Matrix4x4 to = plug.worldToLocalMatrix * skin.transform.localToWorldMatrix;
			Vector3[] corners = mesh.vertices;
			var tris = new int[mesh.subMeshCount][];
			for (int sub = 0; sub < tris.Length; sub++) tris[sub] = mesh.GetTriangles(sub);
			HashSet<Vector2Int> ribbons = null; Trim trim = null;
			// (read and written over some frames: all at once it took 0.1 s of one)
			if (later) { yield return null; if (mesh == null || skin == null) yield break; }
			Vector3[] wayUp = takeOut ? mesh.normals : null; Vector4[] along = takeOut ? mesh.tangents : null;
			if (later) { yield return null; if (mesh == null || skin == null) yield break; }
			Vector2[] uv = takeOut ? mesh.uv : null; Color32[] tint = takeOut ? mesh.colors32 : null;
			Vector3[] own = takeOut ? (Vector3[])corners.Clone() : null;
			Task find = Task.Run(() => { ribbons = FinFaces(corners, tris, to, s); if (takeOut && ToArch) trim = Trim.ToTheArch(corners, tris, ribbons, s, own, wayUp, along, uv, tint); });
			while (Wait(find, later)) yield return null;
			int fins = ribbons.Count;
			if (!takeOut || fins == 0 && trim == null) { done(fins); yield break; }
			if (mesh == null || skin == null) yield break;
			if (trim != null)
			{
				if (trim.At.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
				mesh.SetVertices(trim.At);
				// (the new corners belong to no face until the faces are set, last)
				if (later) { yield return null; if (mesh == null || skin == null) yield break; }
				if (trim.Up != null) mesh.SetNormals(trim.Up);
				if (trim.Along != null) mesh.SetTangents(trim.Along);
				if (later) { yield return null; if (mesh == null || skin == null) yield break; }
				if (trim.Uv != null) mesh.SetUVs(0, trim.Uv);
				if (trim.Tint != null) mesh.SetColors(trim.Tint);
				tris = trim.Tris; ribbons = new HashSet<Vector2Int>();
				if (later) { yield return null; if (mesh == null || skin == null) yield break; }
				for (int sub = 0; sub < tris.Length; sub++) mesh.SetTriangles(tris[sub], sub);
				Debug.Log("[CUSTOM ISLANDS] Den's mouth: " + trim.Faces + " face(s) of the hill cut along its arch");
			}
			for (int sub = 0; sub < tris.Length; sub++)
			{
				var out1 = new HashSet<int>(ribbons.Where(g => g.x == sub).Select(g => g.y));
				if (out1.Count == 0) continue;
				var keep = new List<int>(tris[sub].Length);
				for (int f = 0; f + 2 < tris[sub].Length; f += 3) if (!out1.Contains(f)) { keep.Add(tris[sub][f]); keep.Add(tris[sub][f + 1]); keep.Add(tris[sub][f + 2]); }
				mesh.SetTriangles(keep, sub);
			}
			if (later) yield return null;
			if (mesh == null || skin == null) yield break;
			MeshCollider col = skin.GetComponent<MeshCollider>();
			if (col != null)
			{
				int id = mesh.GetInstanceID();
				Task bake = Task.Run(() => Physics.BakeMesh(id, false));
				while (Wait(bake, later)) yield return null;
				if (col == null || mesh == null) yield break;
				col.sharedMesh = null; col.sharedMesh = mesh;
			}
			Debug.Log("[CUSTOM ISLANDS] Den's mouth: " + fins + " face(s) of the hill hung in the way in: taken out");
			done(fins);
		}

		/// <summary>
		/// The hill's skin cut along the arch. It ends there in the stairs of its strips, 1.25 m apart: where one of them hung below
		/// the arch's top the way in had a flat lintel, a row of specks over it (Breakwater Customs, Altitude Market 12-31). The cover's
		/// own ring throws the shadow in its place.
		/// </summary>
		class Trim
		{
			public List<Vector3> At, Up; public List<Vector4> Along; public List<Vector2> Uv; public List<Color32> Tint; public int[][] Tris; public int Faces;
			struct Pt { public Vector3 P; public float A, B, C; public static Pt Mix(Pt u, Pt w, float t) { return new Pt { P = Vector3.Lerp(u.P, w.P, t), A = Mathf.Lerp(u.A, w.A, t), B = Mathf.Lerp(u.B, w.B, t), C = Mathf.Lerp(u.C, w.C, t) }; } }
			const float Edge = 1.02f;
			static float Q(Pt p) => CaveTool.WayInQ(p.P.x, p.P.y);

			/// <summary>plugAt: the corners in the den's wall's space; own and the rest: the mesh's own. Null: nothing to cut.</summary>
			public static Trim ToTheArch(Vector3[] plugAt, int[][] tris, HashSet<Vector2Int> gone, float s, Vector3[] own, Vector3[] up, Vector4[] along, Vector2[] uv, Color32[] tint)
			{
				Vector2 mid = CaveTool.WayInMiddle, half = CaveTool.WayInHalf;
				float near = CaveTool.WallPlane - 3f / s, far = CaveTool.WallPlane + 4f / s, foot = mid.y - half.y + 0.5f / s, wide = half.x * 1.3f, tall = half.y * 1.3f;
				var t = new Trim { At = new List<Vector3>(own), Tris = new int[tris.Length][] };
				if (up != null && up.Length == own.Length) t.Up = new List<Vector3>(up);
				if (along != null && along.Length == own.Length) t.Along = new List<Vector4>(along);
				if (uv != null && uv.Length == own.Length) t.Uv = new List<Vector2>(uv);
				if (tint != null && tint.Length == own.Length) t.Tint = new List<Color32>(tint);
				var parts = new List<Pt>();
				for (int sub = 0; sub < tris.Length; sub++)
				{
					int[] all = tris[sub]; var keep = new List<int>(all.Length + 3000);
					for (int f = 0; f + 2 < all.Length; f += 3)
					{
						int i = all[f], j = all[f + 1], k = all[f + 2];
						if (gone.Contains(new Vector2Int(sub, f))) continue;
						Vector3 a = plugAt[i], b = plugAt[j], e = plugAt[k];
						bool far1 = Mathf.Min(a.z, Mathf.Min(b.z, e.z)) >= far || Mathf.Max(a.z, Mathf.Max(b.z, e.z)) <= near
							|| Mathf.Min(a.x, Mathf.Min(b.x, e.x)) >= mid.x + wide || Mathf.Max(a.x, Mathf.Max(b.x, e.x)) <= mid.x - wide
							|| Mathf.Min(a.y, Mathf.Min(b.y, e.y)) >= mid.y + tall || Mathf.Max(a.y, Mathf.Max(b.y, e.y)) <= foot
							|| Mathf.Abs(Vector3.Cross(b - a, e - a).normalized.y) >= 0.8f; // (the ground at its foot, a ledge)
						if (!far1)
						{
							parts.Clear();
							bool cut = false;
							Split(new Pt { P = a, A = 1f }, new Pt { P = b, B = 1f }, new Pt { P = e, C = 1f }, 7, 0.3f / s, near, far, foot, parts, ref cut);
							if (cut)
							{
								t.Faces++;
								foreach (Pt p in parts)
								{
									keep.Add(t.At.Count);
									t.At.Add(own[i] * p.A + own[j] * p.B + own[k] * p.C);
									if (t.Up != null) t.Up.Add((up[i] * p.A + up[j] * p.B + up[k] * p.C).normalized);
									if (t.Along != null) { Vector4 l = along[i] * p.A + along[j] * p.B + along[k] * p.C; Vector3 d = new Vector3(l.x, l.y, l.z).normalized; t.Along.Add(new Vector4(d.x, d.y, d.z, along[i].w)); }
									if (t.Uv != null) t.Uv.Add(uv[i] * p.A + uv[j] * p.B + uv[k] * p.C);
									if (t.Tint != null) t.Tint.Add(p.A >= p.B && p.A >= p.C ? tint[i] : p.B >= p.C ? tint[j] : tint[k]);
								}
								continue;
							}
						}
						keep.Add(i); keep.Add(j); keep.Add(k);
					}
					t.Tris[sub] = keep.ToArray();
				}
				return t.Faces > 0 ? t : null;
			}

			/// <summary>What is left of a face outside the arch, in parts small enough to follow it.</summary>
			static void Split(Pt a, Pt b, Pt e, int deep, float small, float near, float far, float foot, List<Pt> parts, ref bool cut)
			{
				Pt ab = Pt.Mix(a, b, 0.5f), be = Pt.Mix(b, e, 0.5f), ea = Pt.Mix(e, a, 0.5f);
				float long1 = Mathf.Max((b.P - a.P).magnitude, Mathf.Max((e.P - b.P).magnitude, (a.P - e.P).magnitude));
				if (long1 > small && deep > 0)
				{
					// (whole, where the arch is farther off than the face is long)
					Vector3 c = (a.P + b.P + e.P) / 3f; float off = (Q(new Pt { P = c }) - Edge) * Mathf.Min(CaveTool.WayInHalf.x, CaveTool.WayInHalf.y);
					if (off > long1 * 1.3f) { parts.Add(a); parts.Add(b); parts.Add(e); return; }
					var mine = new List<Pt>(); bool any = false;
					Split(a, ab, ea, deep - 1, small, near, far, foot, mine, ref any); Split(ab, b, be, deep - 1, small, near, far, foot, mine, ref any);
					Split(ea, be, e, deep - 1, small, near, far, foot, mine, ref any); Split(ab, be, ea, deep - 1, small, near, far, foot, mine, ref any);
					if (any) { cut = true; parts.AddRange(mine); } else { parts.Add(a); parts.Add(b); parts.Add(e); }
					return;
				}
				Vector3 at = (a.P + b.P + e.P) / 3f;
				bool ia = Q(a) < Edge, ib = Q(b) < Edge, ie = Q(e) < Edge;
				if (at.z <= near || at.z >= far || at.y <= foot || !ia && !ib && !ie) { parts.Add(a); parts.Add(b); parts.Add(e); return; }
				cut = true;
				if (ia && ib && ie) return;
				// (turned so that a stands alone on its side)
				if (ia == ie && ia != ib) { Pt w = a; a = b; b = e; e = w; ia = ib; }
				else if (ia == ib) { Pt w = e; e = b; b = a; a = w; ia = ie; }
				Pt x = Meet(a, b), y = Meet(a, e);
				if (!ia) { parts.Add(a); parts.Add(x); parts.Add(y); }
				else { parts.Add(x); parts.Add(b); parts.Add(e); parts.Add(x); parts.Add(e); parts.Add(y); }
			}

			/// <summary>Where the line from one side of the arch's edge to the other meets it.</summary>
			static Pt Meet(Pt u, Pt w)
			{
				bool inside = Q(u) < Edge; float lo = 0f, hi = 1f;
				for (int i = 0; i < 10; i++) { float m = (lo + hi) * 0.5f; if (Q(Pt.Mix(u, w, m)) < Edge == inside) lo = m; else hi = m; }
				return Pt.Mix(u, w, (lo + hi) * 0.5f);
			}
		}

		/// <summary>The faces FinsInWay is about (sub mesh, first corner), from the skin's own net. Touches nothing of Unity's: runs beside the game.</summary>
		static HashSet<Vector2Int> FinFaces(Vector3[] v, int[][] tris, Matrix4x4 to, float s)
		{
			Vector2 mid = CaveTool.WayInMiddle, half = CaveTool.WayInHalf;
			// (from inside the way in on: what was left of the sheet at The Iron Whale stood right at the wall's plane, 12-30)
			float near = CaveTool.WallPlane - 3f / s, far = CaveTool.WallPlane + 4f / s, foot = mid.y - half.y + 0.5f / s;
			for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]);
			// (every face on edge in front of the arch: those in the way in, and the rest of the same sheet, farther out or up to where it hangs from)
			float farAll = CaveTool.WallPlane + 9f / s, top = mid.y + half.y + 4f / s;
			var faces = new List<int[]>(); // sub, first corner
			var normals = new List<Vector3>();
			var at = new Dictionary<Vector3Int, List<int>>();
			var open = new Queue<int>();
			var strips = new Dictionary<Vector4, Strip>(); // (upright faces by the two lines they stand on)
			var lines = new Dictionary<Vector2, List<Strip>>();
			for (int sub = 0; sub < tris.Length; sub++)
			{
				int[] t = tris[sub];
				for (int f = 0; f + 2 < t.Length; f += 3)
				{
					Vector3 a = v[t[f]], b = v[t[f + 1]], e = v[t[f + 2]];
					Upright(a, b, e, sub, f, s, mid, half, strips, lines);
					if (Mathf.Min(a.z, Mathf.Min(b.z, e.z)) >= farAll || Mathf.Max(a.z, Mathf.Max(b.z, e.z)) <= near
						|| Mathf.Min(a.x, Mathf.Min(b.x, e.x)) >= mid.x + half.x || Mathf.Max(a.x, Mathf.Max(b.x, e.x)) <= mid.x - half.x
						|| Mathf.Min(a.y, Mathf.Min(b.y, e.y)) >= top || Mathf.Max(a.y, Mathf.Max(b.y, e.y)) <= foot) continue;
					Vector3 n = Vector3.Cross(b - a, e - a).normalized;
					if (Mathf.Abs(n.y) >= 0.5f) continue;
					bool fin = false;
					for (int i = 0; i <= 12 && !fin; i++)
						for (int k = 0; k <= 12 - i && !fin; k++)
						{
							Vector3 p = a + (b - a) * (i / 12f) + (e - a) * (k / 12f);
							fin = p.z > near && p.z < far && p.y > foot && CaveTool.WayInQ(p.x, p.y) < 0.9f;
						}
					int id = faces.Count;
					faces.Add(new[] { sub, f }); normals.Add(n);
					for (int i = 0; i < 3; i++)
					{
						Vector3Int c = Vector3Int.RoundToInt(v[t[f + i]] * s * 50f);
						List<int> l; if (!at.TryGetValue(c, out l)) at[c] = l = new List<int>();
						l.Add(id);
					}
					if (fin) open.Enqueue(id);
				}
			}
			var gone = new HashSet<int>(open);
			while (open.Count > 0)
			{
				int id = open.Dequeue();
				for (int i = 0; i < 3; i++)
					foreach (int o in at[Vector3Int.RoundToInt(v[tris[faces[id][0]][faces[id][1] + i]] * s * 50f)])
						if (Mathf.Abs(Vector3.Dot(normals[o], normals[id])) > 0.85f && gone.Add(o)) open.Enqueue(o);
			}
			// (and a narrow strip hanging by the way in, lower than what is beside it on both its sides: a pale ribbon down the wall
			// right of the same arch. The cover closes what may show behind it)
			var ribbons = new HashSet<Vector2Int>();
			foreach (Strip r in strips.Values)
			{
				if (ListStrips && r.Wide * s < 0.4f && (r.Top - r.Foot) * s > 0.4f && r.Mid.z > CaveTool.WallPlane - 3f / s && r.Mid.z < CaveTool.WallPlane + 2f / s && CaveTool.WayInQ(r.Mid.x, mid.y) < 2.2f)
					Debug.Log("[CITEST]   strip at " + ((r.Mid.x - mid.x) * s).ToString("0.00") + " across, " + ((r.Mid.z - CaveTool.WallPlane) * s).ToString("0.00") + " out, " + (r.Wide * s).ToString("0.00") + " wide, from "
						+ ((r.Foot - mid.y + half.y) * s).ToString("0.00") + " to " + ((r.Top - mid.y + half.y) * s).ToString("0.00") + " over the arch's foot (the arch " + (half.x * s).ToString("0.0") + " x " + (2f * half.y * s).ToString("0.0")
						+ "); beside it: " + string.Join(", ", lines[r.A].Concat(lines[r.B]).Where(o => o != r).Select(o => ((o.Mid.x - mid.x) * s).ToString("0.00") + "/" + ((o.Mid.z - CaveTool.WallPlane) * s).ToString("0.00") + " " + ((o.Foot - mid.y + half.y) * s).ToString("0.00") + ".." + ((o.Top - mid.y + half.y) * s).ToString("0.00")).ToArray()));
				if (r.Wide * s > 0.3f || (r.Top - r.Foot) * s < 0.6f || r.Foot < mid.y - half.y + 1f / s || r.Foot > mid.y + half.y - 0.5f / s) continue;
				// (all of the ribbon: the strips side by side that end as high as this one, 12-30: two of them held each other up)
				var run = new List<Strip> { r };
				for (int i = 0; i < run.Count && run.Count < 9; i++)
					foreach (Strip o in lines[run[i].A].Concat(lines[run[i].B]))
						if (!run.Contains(o) && Mathf.Abs(o.Foot - run[i].Foot) < 0.4f / s && o.Top > run[i].Foot) run.Add(o);
				if (run.Count >= 9 || run.Sum(o => o.Wide) * s > 0.8f) continue;
				if (r.Mid.z < CaveTool.WallPlane - 3f / s || r.Mid.z > CaveTool.WallPlane + 1f / s || CaveTool.WayInQ(r.Mid.x, r.Foot) > 1.8f) continue;
				if (run.Any(q => lines[q.A].Concat(lines[q.B]).Any(o => !run.Contains(o) && o.Foot < q.Foot && o.Top > q.Foot))) continue;
				foreach (Strip q in run) foreach (Vector2Int f in q.Faces) ribbons.Add(f);
			}
			foreach (int g in gone) ribbons.Add(new Vector2Int(faces[g][0], faces[g][1]));
			return ribbons;
		}

		/// <summary>Takes out of the cover (and its shadow ring, three points a face) every face that lies in a dug cave's passage: it is looked
		/// at from the den's front only, and laid a slab of rock across another cave's mouth beside the den (Rootweave Caves' lower one,
		/// 27-01-01). How many of the cover's faces went.</summary>
		static int OffPassages(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, List<Vector3> shade, Func<Vector3, Vector3> world)
		{
			List<Bounds> near = DigTunnel.PassageBounds();
			if (near.Count == 0) return 0;
			Func<Vector3, bool> open = p => { foreach (Bounds o in near) if (o.Contains(p)) return DigTunnel.InPassage(p); return false; };
			Func<Vector3, Vector3, Vector3, bool> across = (p, q, r) =>
			{
				if (open((p + q + r) / 3f) || open(p) || open(q) || open(r)) return true;
				int n = Mathf.Min(12, Mathf.FloorToInt(Mathf.Max((q - p).magnitude, (r - q).magnitude, (p - r).magnitude) / 0.5f));
				for (int i = 1; i < n; i++) { float t = i / (float)n; if (open(Vector3.Lerp(p, q, t)) || open(Vector3.Lerp(q, r, t)) || open(Vector3.Lerp(r, p, t))) return true; }
				return false;
			};
			var keep = new List<int>(tris.Count); int gone = 0;
			for (int f = 0; f + 2 < tris.Count; f += 3)
			{
				if (across(world(verts[tris[f]]), world(verts[tris[f + 1]]), world(verts[tris[f + 2]]))) { gone++; continue; }
				keep.Add(tris[f]); keep.Add(tris[f + 1]); keep.Add(tris[f + 2]);
			}
			if (gone > 0) { tris.Clear(); tris.AddRange(keep); }
			for (int f = shade.Count - 3; f >= 0; f -= 3)
				if (across(world(shade[f]), world(shade[f + 1]), world(shade[f + 2]))) shade.RemoveRange(f, 3);
			return gone;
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
			Left++;
			float asked = Time.realtimeSinceStartup;
			var turn = new Turn { Den = den };
			waiting.Add(turn);
			while (busy || Next() != turn) yield return null; // (one den at a time, the nearest to the player first)
			waiting.Remove(turn);
			busy = true;
			int faces = -1, frames = 0;
			long spent = 0, longest = 0;
			string at = ""; // (what the longest frame ended in)
			var watch = new System.Diagnostics.Stopwatch();
			IEnumerator e = Steps(den, skin, SliceMs, f => faces = f);
			while (true)
			{
				watch.Restart();
				shareNow = ShareOf(den);
				bool more = false;
				try { more = e.MoveNext(); }
				catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Covering the gaps by a den's mouth failed: " + x.Message); }
				spent += watch.ElapsedMilliseconds; frames++;
				if (watch.ElapsedMilliseconds > longest) { longest = watch.ElapsedMilliseconds; at = Doing; }
				if (!more) break;
				yield return null;
			}
			(e as IDisposable)?.Dispose();
			float laid = Time.realtimeSinceStartup;
			// (and the corners beside the arch, seen from the room)
			IEnumerator corner = CaveCorner.Steps(den);
			while (true)
			{
				bool more = false;
				try { more = corner.MoveNext(); }
				catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Lining a den's corners failed: " + x.Message); }
				if (!more) break;
				yield return null;
			}
			(corner as IDisposable)?.Dispose();
			busy = false; Left--;
			if (faces >= 0) Debug.Log("[CUSTOM ISLANDS] Den's mouth: " + HolesSeen + " look(s) into the hill, " + GapsSeen + " gap(s), " + faces + " faces of rock laid over them, "
				+ AreaLaid.ToString("0.0") + " m2, " + spent + " ms in " + frames + " frames, the longest " + longest + " (" + at + "), done " + (laid - asked).ToString("0.0") + " s after the hill");
			if (den != null) CaveLit.Mark(den);
		}

		class Turn { public GameObject Den; }
		static readonly List<Turn> waiting = new List<Turn>();
		static Turn Next()
		{
			Camera cam = Camera.main;
			Turn best = null; float least = float.MaxValue;
			foreach (Turn t in waiting)
			{
				float far = t.Den == null ? -1f : cam == null ? 0f : (t.Den.transform.position - cam.transform.position).sqrMagnitude;
				if (far < least) { least = far; best = t; }
			}
			return best;
		}

		static long shareNow = SliceMs;
		static long Share(long sliceMs) => sliceMs == long.MaxValue ? sliceMs : shareNow;
		/// <summary>The time this frame for the cover (ms): a part of the frame's own length (3 ms of a slow game's 50 ms frame were 20 s and
		/// more for one den), more of it with the player by the den, who sees the gaps (2027-01-02).</summary>
		static long ShareOf(GameObject den)
		{
			Camera cam = Camera.main;
			bool near = den != null && cam != null && (den.transform.position - cam.transform.position).sqrMagnitude < 70f * 70f;
			float frame = Time.unscaledDeltaTime * 1000f;
			return (long)(near ? Mathf.Clamp(frame * 0.35f, 6f, 16f) : Mathf.Clamp(frame * 0.2f, SliceMs, 10f));
		}

		static bool busy;
		/// <summary>Dens whose mouths are not covered yet: a hill with two of them is changed twice, one after the other.</summary>
		internal static int Left { get; private set; }
		static string Doing = "";
		const long SliceMs = 3;

		static IEnumerator Steps(GameObject den, MeshRenderer skin, long sliceMs, Action<int> done)
		{
			HolesSeen = GapsSeen = 0; AreaLaid = 0f;
			var slice = System.Diagnostics.Stopwatch.StartNew();
			Transform plug = den != null ? den.transform.Find(CaveTool.PlugName) : null;
			MeshCollider skinCol = skin != null ? skin.GetComponent<MeshCollider>() : null;
			if (plug == null || skinCol == null) { done(0); yield break; }
			Transform old = plug.Find(Name);
			if (old != null)
			{
				MeshFilter net = old.GetComponent<MeshFilter>();
				if (net != null && net.sharedMesh != null && net.sharedMesh.name == Name) UnityEngine.Object.Destroy(net.sharedMesh);
				MeshCollider met = old.GetComponent<MeshCollider>(); // (its own, one-sided)
				if (met != null && met.sharedMesh != null && met.sharedMesh.name == Name) UnityEngine.Object.Destroy(met.sharedMesh);
				UnityEngine.Object.DestroyImmediate(old.gameObject);
			}
			var made = new List<GameObject>();
			try
			{
				bool later = sliceMs != long.MaxValue;
				Doing = "the faces in the way in";
				for (IEnumerator fin = FinSteps(den, skin, true, later, n => FinsSeen = n); fin.MoveNext(); ) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "what stands round the mouth";
				Look l = LookOf(den, skinCol, made);
				if (l == null) { done(0); yield break; }
				Physics.SyncTransforms();
				if (later) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "the looks and the shape";
				float s = l.Size, c = Step / s;
				Vector2 mid = CaveTool.WayInMiddle, half = CaveTool.WayInHalf;
				float zf = CaveTool.WallPlane;
				float x0 = mid.x - half.x - Beside / s, y0 = mid.y - half.y - 0.5f / s;
				int nx = Mathf.CeilToInt((2f * half.x + 2f * Beside / s) / c) + 1, ny = Mathf.CeilToInt((2f * half.y + Above / s) / c) + 1;
				var seen = new Seen[nx, ny];
				var d = new float[nx, ny]; // (depth, the wall's own units: along its way out, 0 at its plane)
				var norm = new Vector3[nx, ny];
				// (the hill as it is drawn: its corners' directions, not each face's own - a cliff the hill draws a little upward was darker under
				// the cover, an upright line where that begins, Biome Seven 12-31)
				Mesh drawn = skinCol.sharedMesh; Vector3[] drawnUp = drawn != null && drawn.isReadable ? drawn.normals : null; int[] drawnBy = drawnUp != null ? drawn.triangles : null;
				Transform drawnAt = skinCol.transform;
				Func<RaycastHit, Vector3> asDrawn = hit =>
				{
					int f3 = hit.triangleIndex * 3;
					if (drawnBy == null || f3 < 0 || f3 + 2 >= drawnBy.Length) return hit.normal;
					Vector3 w = hit.barycentricCoordinate, n = drawnUp[drawnBy[f3]] * w.x + drawnUp[drawnBy[f3 + 1]] * w.y + drawnUp[drawnBy[f3 + 2]] * w.z;
					n = drawnAt.TransformDirection(n);
					if (n.sqrMagnitude < 1e-6f) return hit.normal;
					return Vector3.Dot(n, hit.normal) < 0f ? -n.normalized : n.normalized;
				};
				var wall = new bool[nx, ny]; // (the look met the den's own wall)
				var least = new float[nx, ny]; // (over a hole: in front of the den's shell seen in it)
				Vector3 outward = plug.forward;
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						if (k % 8 == 0) if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						float px = x0 + i * c, py = y0 + k * c;
						d[i, k] = float.NaN; least[i, k] = float.NegativeInfinity;
						if (CaveTool.WayInQ(px, py) < 1f) { seen[i, k] = Seen.WayIn; continue; }
						RaycastHit h; float at; bool inRock;
						// (the look from over the ground: 9 m out it began under Frost Hollow's snow, met the skin's foot down there, and boards
						// of rock were laid out over the snow)
						float back = Clear(l, plug.TransformPoint(new Vector3(px, py, zf)), outward, out inRock);
						if (back < 0.5f) { seen[i, k] = Seen.Ground; continue; }
						seen[i, k] = See(l, plug.TransformPoint(new Vector3(px, py, zf + back / s)), -outward, back + Behind, out h, out at);
						if (seen[i, k] == Seen.Rock) { d[i, k] = (back - at - Under) / s; if (h.collider == skinCol) norm[i, k] = asDrawn(h); else wall[i, k] = true; } // (the wall's own faces lean into the way in: lit by them the cover drew a dark ring round the arch)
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
						if (k % 8 == 0) if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						// (one square more round a hole: its edge runs between the looks)
						if (seen[i, k] == Seen.Hole) for (int a = -2; a <= 1; a++) for (int b = -2; b <= 1; b++) mark(i + a, k + b);
						// (a step aside or under an overhang too, though a face closes it: it stands along the look and faces away from the
						// light, a black sliver beside the mouth; up the hill, a step closed by the hill's own slope is left)
						if (i + 1 < nx && (step(i, k, i + 1, k) || gap(i, k, i + 1, k))) { GapsSeen++; mark(i, k); mark(i, k - 1); }
						if (k + 1 < ny && (d[i, k + 1] > d[i, k] && step(i, k, i, k + 1) || gap(i, k, i, k + 1))) { GapsSeen++; mark(i, k); mark(i - 1, k); }
					}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "the steps' fronts";
				// (where the rock steps back aside of a point or under it: how far out the front of each step stands, there and one square on,
				// for the step's own side stands anywhere between the two looks)
				var front = new float[nx, ny]; var from = new List<int>();
				for (int i = 0; i < nx; i++) for (int k = 0; k < ny; k++) front[i, k] = float.NegativeInfinity;
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						if (seen[i, k] != Seen.Rock) continue;
						for (int e = 0; e < 3; e++)
						{
							int a = i + (e == 0 ? -1 : e == 1 ? 1 : 0), b = k - (e == 2 ? 1 : 0);
							if (a < 0 || b < 0 || a >= nx) continue;
							float j = seen[a, b] == Seen.Hole ? 1f : seen[a, b] == Seen.Rock ? (d[i, k] - d[a, b]) * s : 0f;
							if (j <= StepFrom || j >= JumpMost) continue;
							float f = d[i, k] + (Under + 0.03f) / s;
							front[i, k] = Mathf.Max(front[i, k], f); front[a, b] = Mathf.Max(front[a, b], f);
							from.Add(i * ny + k); from.Add(a * ny + b);
						}
					}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "the holes evened out";
				// (over a hole and by the ground: the depth runs evenly between the rock round it)
				var free = new List<int>();
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
						if (seen[i, k] == Seen.Hole || seen[i, k] == Seen.Ground) free.Add(i * ny + k);
				for (int round = 0; round < 400; round++)
				{
					if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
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
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				float[,] hold = null;
				if (ToArch && WallLeans)
				{
					Doing = "the den's wall leans";
					var sheerD = (float[,])d.Clone();
					// (over the den's own wall the cover leans back with the hill on both its sides: that wall stands sheer from 4 m over the arch to
					// the ground, and with the sun high it lay in shade between lit rock - a dark panel with straight sides round the opening,
					// Brinelab Tower, Canopy Stair 12-31. The arch's edge comes out with it, the way in's sides reach back)
					var leans = new List<int>();
					for (int k = 0; k < ny; k++)
					{
						int l0 = -1;
						for (int i = 0; i < nx; i++)
						{
							bool own = wall[i, k] || seen[i, k] == Seen.WayIn;
							if (own || float.IsNaN(d[i, k])) { if (!own) l0 = -1; continue; }
							if (l0 >= 0 && i - l0 > 1)
								for (int a = l0 + 1; a < i; a++)
									if (wall[a, k] && !float.IsNaN(d[a, k])) { d[a, k] = Mathf.Max(d[a, k], Mathf.Lerp(d[l0, k], d[i, k], (a - l0) / (float)(i - l0))); leans.Add(a * ny + k); }
							l0 = i;
						}
					}
					for (int round = 0; round < 60 && leans.Count > 0; round++)
					{
						if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						foreach (int f in leans)
						{
							int i = f / ny, k = f % ny, n = 0; float sum = 0f;
							for (int e = 0; e < 4; e++)
							{
								int a = i + (e == 0 ? 1 : e == 1 ? -1 : 0), b = k + (e == 2 ? 1 : e == 3 ? -1 : 0);
								if (a < 0 || b < 0 || a >= nx || b >= ny || float.IsNaN(d[a, b])) continue;
								sum += d[a, b]; n++;
							}
							if (n > 0) d[i, k] = Mathf.Max(sum / n, first[i, k]);
						}
					}
					hold = KeepsClear ? HeldBack(plug, den, s, x0, y0, c, nx, ny, d) : null;
					if (hold != null) foreach (int f in leans) { int i = f / ny, k = f % ny; d[i, k] = Mathf.Lerp(d[i, k], sheerD[i, k], hold[i, k]); }
				}
				Doing = "one soft face";
				// (one soft face of rock over all of it, 12-30: from each step's front the depth falls SlopeOut per m aside and down until it meets
				// the rock behind; by the way in it goes steeply back to the arch's edge, so the opening is cut to the arch's own shape. Before,
				// the hill's ledge over the arch stood out as a dead straight beam, with sharp bits under it)
				var slope = (float[,])front.Clone();
				var open = new Queue<int>(from);
				float fall = SlopeOut * c;
				while (open.Count > 0)
				{
					int f = open.Dequeue(), i = f / ny, k = f % ny;
					for (int e = 0; e < 5; e++)
					{
						int a = i + (e == 0 || e == 3 ? 1 : e == 1 || e == 4 ? -1 : 0), b = k + (e >= 2 ? -1 : 0);
						if (a < 0 || b < 0 || a >= nx || seen[a, b] != Seen.Rock && seen[a, b] != Seen.Hole || float.IsNaN(d[a, b])) continue; // (not out over the ground: there it lay as loose boards beside the way in)
						float to = slope[i, k] - fall * (e >= 3 ? 1.414f : 1f);
						if (to <= d[a, b] || to <= slope[a, b] + 0.0005f) continue;
						slope[a, b] = to;
						open.Enqueue(a * ny + b);
					}
				}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "nothing hanging over";
				// (and no rock hanging over the rock below it, but for the brow at the arch itself, 12-31: under each ledge the cover fell back 0.9 m
				// per m, and with the sun high those hollows lay in shade - a dark panel with straight edges over and beside the opening.
				// From the top down each square stands out about as far as the one over it; to the sides it falls off as before; beside the
				// way in it goes on into the ground)
				var low = new bool[nx, ny];
				int leftBy = Mathf.Clamp(Mathf.RoundToInt((mid.x - half.x * 2.6f - x0) / c), 0, nx - 1), rightBy = Mathf.Clamp(Mathf.RoundToInt((mid.x + half.x * 2.6f - x0) / c), 0, nx - 1);
				var bySide = new Vector2[ny]; // (the rock's depth there on both sides, height by height; in the ground as over it)
				for (int k = ny - 1; k >= 0; k--)
				{
					Func<int, float, float> depth = (i, over) => float.IsNaN(d[i, k]) || seen[i, k] != Seen.Rock && seen[i, k] != Seen.Hole ? over : Mathf.Max(d[i, k], slope[i, k]);
					Vector2 above = k + 1 < ny ? bySide[k + 1] : new Vector2(float.NegativeInfinity, float.NegativeInfinity);
					bySide[k] = new Vector2(depth(leftBy, above.x), depth(rightBy, above.y));
				}
				Func<int, int, float, float> leant = (i, k, over) => // (the depth below one that stands at <over>)
				{
					float sheer = over - HangDown * c;
					if (!WallLeans || !ToArch) return sheer;
					float most = Mathf.Lerp(bySide[k].x, bySide[k].y, Mathf.InverseLerp(leftBy, rightBy, i)) + LeanMost / s;
					if (float.IsNaN(most)) return sheer;
					float w = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(x0 + i * c - mid.x) / half.x - 1.2f) / 1.4f);
					if (hold != null) w *= 1f - hold[i, k];
					return Mathf.Max(sheer, Mathf.Min(over + LeanDown * w * c, most));
				};
				if (!Hangs)
				{
					for (int i = 0; i < nx; i++)
					{
						bool beside = Mathf.Abs(x0 + i * c - mid.x) > half.x * 1.15f; int deep0 = 0;
						// (over and next to the way in it even leans out on its way down, as the hill beside it does: sheer under a bulge it still
						// lay in shade around noon, between lit rock - Brinelab Tower, Gannet Cliff 12-31)
						for (int k = ny - 2; k >= 0; k--)
						{
							if (float.IsNaN(d[i, k + 1]) || float.IsNaN(d[i, k]) || seen[i, k] == Seen.WayIn || seen[i, k + 1] == Seen.WayIn) { deep0 = 0; continue; }
							bool rock = seen[i, k] == Seen.Rock || seen[i, k] == Seen.Hole;
							if (!rock && (seen[i, k] != Seen.Ground || !beside || ++deep0 > 5)) continue;
							if (rock) deep0 = 0;
							float to = leant(i, k, Mathf.Max(d[i, k + 1], slope[i, k + 1]));
							if (to <= Mathf.Max(d[i, k], slope[i, k]) + 0.02f) continue;
							if (!rock && !(slope[i, k + 1] > d[i, k + 1])) continue;
							slope[i, k] = to;
							if (rock) open.Enqueue(i * ny + k); else low[i, k] = true;
						}
					}
					while (open.Count > 0)
					{
						int f = open.Dequeue(), i = f / ny, k = f % ny;
						for (int e = 0; e < 2; e++)
						{
							int a = i + (e == 0 ? 1 : -1);
							if (a < 0 || a >= nx || seen[a, k] != Seen.Rock && seen[a, k] != Seen.Hole || float.IsNaN(d[a, k])) continue;
							float to = slope[i, k] - fall;
							if (to <= d[a, k] || to <= slope[a, k] + 0.0005f) continue;
							slope[a, k] = to;
							open.Enqueue(a * ny + k);
						}
					}
				}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "how far from the moved ones";
				var before = new float[nx, ny]; // (as far out as it would lie without the arch: the mapping goes on from there, folded in)
				var far = new float[nx, ny]; // (squares from the nearest one moved)
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						before[i, k] = d[i, k]; far[i, k] = 99f;
						if (float.IsNaN(d[i, k]) || !(slope[i, k] > d[i, k])) continue;
						float px = x0 + i * c, py = y0 + k * c;
						float to = !float.IsNegativeInfinity(front[i, k]) ? slope[i, k] : Mathf.Min(slope[i, k], d[i, k] + Mathf.Max(0f, CaveTool.WayInQ(px, py) - 1f) * half.x * ByWayIn);
						before[i, k] = slope[i, k];
						if ((to - d[i, k]) * s > 0.05f) far[i, k] = 0f;
						d[i, k] = to;
					}
				for (int round = 0; round < 2; round++) // (there and back: how far every square is from a moved one)
					for (int n = 0; n < nx * ny; n++)
					{
						int m = round == 0 ? n : nx * ny - 1 - n, i = m / ny, k = m % ny, g = round == 0 ? -1 : 1;
						for (int e = 0; e < 4; e++)
						{
							int a = i + (e < 3 ? g : 0), b = k + (e == 0 ? -1 : e == 1 ? 0 : e == 2 ? 1 : g);
							if (a >= 0 && b >= 0 && a < nx && b < ny) far[i, k] = Mathf.Min(far[i, k], far[a, b] + (a != i && b != k ? 1.414f : 1f));
						}
					}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "the floors";
				var share = new float[nx, ny]; var floor = new float[nx, ny]; var some = new List<int>();
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						floor[i, k] = float.NegativeInfinity;
						if (seen[i, k] != Seen.Rock && seen[i, k] != Seen.Hole && !low[i, k] || float.IsNaN(d[i, k])) continue;
						float w = share[i, k] = Mathf.Clamp01(1f - (far[i, k] - 2f) / 5f);
						if (w <= 0f) continue;
						// (over the hill's own face near the step, and going in under it farther off)
						if (seen[i, k] == Seen.Rock) floor[i, k] = first[i, k] + Mathf.Lerp(-0.08f, Under + 0.03f, w / 0.6f) / s;
						floor[i, k] = Mathf.Max(floor[i, k], front[i, k]);
						if (seen[i, k] == Seen.Hole) floor[i, k] = Mathf.Max(floor[i, k], least[i, k] + 0.06f / s); // (evened out it sank behind the den's own shell: brown bits of it high on the hill, 12-30)
						d[i, k] = Mathf.Max(d[i, k], floor[i, k]);
						some.Add(i * ny + k);
						for (int a = -1; a <= 0; a++) for (int b = -1; b <= 0; b++) mark(i + a, k + b);
					}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "the folds";
				// (a narrow fold of the hill between two looks stood out through it: a light line down the rock with its dark shadow beside
				// it, 12-30. The hill's own net is gone over, and the cover lifted over what still looks out)
				if (some.Count > 0)
				{
					Vector3[] sv = skinCol.sharedMesh.vertices; int[] st = skinCol.sharedMesh.triangles;
					for (int j = 0; j < sv.Length; j++)
					{
						if (j % 4000 == 0 && slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						Vector3 lp = plug.InverseTransformPoint(skin.transform.TransformPoint(sv[j])); sv[j] = new Vector3((lp.x - x0) / c, (lp.y - y0) / c, lp.z - zf);
					}
					Action<Vector3> lift = q =>
					{
						int i = Mathf.FloorToInt(q.x), k = Mathf.FloorToInt(q.y); if (i < 0 || k < 0 || i + 1 >= nx || k + 1 >= ny) return;
						float within = 1f, at0 = 0f, u = q.x - i, w = q.y - k;
						for (int e = 0; e < 4; e++)
						{
							int a = i + e % 2, b = k + e / 2; if (float.IsNaN(d[a, b]) || seen[a, b] == Seen.WayIn) return;
							within = Mathf.Min(within, share[a, b]); at0 += d[a, b] * (e % 2 == 1 ? u : 1f - u) * (e / 2 == 1 ? w : 1f - w);
						}
						float out0 = (q.z - at0) * s; if (within < 0.45f || out0 <= -0.02f || out0 > 0.45f) return;
						for (int e = 0; e < 4; e++) { int a = i + e % 2, b = k + e / 2; d[a, b] += (out0 + 0.04f) / s; floor[a, b] = Mathf.Max(floor[a, b], d[a, b]); }
					};
					for (int j = 0; j + 2 < st.Length; j += 3)
					{
						if (j % 3000 == 0 && slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						for (int e = 0; e < 3; e++)
						{
							Vector3 p0 = sv[st[j + e]], p1 = sv[st[j + (e + 1) % 3]];
							if (p0.x < 0f && p1.x < 0f || p0.y < 0f && p1.y < 0f || p0.x > nx && p1.x > nx || p0.y > ny && p1.y > ny) continue;
							int parts = Mathf.Clamp(Mathf.CeilToInt(new Vector2(p1.x - p0.x, p1.y - p0.y).magnitude * 2f), 1, 24);
							for (int o = 0; o < parts; o++) lift(Vector3.Lerp(p0, p1, o / (float)parts));
						}
					}
				}
				for (int round = 0; round < SoftRounds; round++)
				{
					if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
					var was = (float[,])d.Clone();
					foreach (int f in some)
					{
						int i = f / ny, k = f % ny, n = 0; float sum = 0f;
						for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(nx - 1, i + 1); a++)
							for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(ny - 1, k + 1); b++)
								if (seen[a, b] != Seen.WayIn && !float.IsNaN(was[a, b])) { sum += was[a, b]; n++; }
						if (n > 0) d[i, k] = Mathf.Max(Mathf.Lerp(was[i, k], sum / n, share[i, k] * 0.75f), floor[i, k]);
					}
				}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "the arch's edge";
				// (over all of the den's own wall, up to the arch's edge: the points in the way in next to it move out onto that edge)
				var edgeAt = new Vector2[nx, ny]; var onEdge = new bool[nx, ny]; var archSum = new float[nx, ny]; var archN = new int[nx, ny]; var archBefore = new float[nx, ny]; var archShare = new float[nx, ny];
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						if (k % 8 == 0) if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						if (!wall[i, k])
						{
							// (the hill's rock beside the way in: laid over by one square, down to the arch's edge; the next ones go back under it)
							if (!ToArch || float.IsNaN(d[i, k]) || seen[i, k] != Seen.Rock && seen[i, k] != Seen.Hole) continue;
							bool beside = false;
							for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(nx - 1, i + 1); a++)
								for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(ny - 1, k + 1); b++)
								{
									if (seen[a, b] != Seen.WayIn) continue;
									float px = x0 + a * c - mid.x, py = y0 + b * c - mid.y, q = CaveTool.WayInQ(px + mid.x, py + mid.y);
									if (q < 0.3f) continue;
									beside = true; archSum[a, b] += seen[i, k] == Seen.Rock && !float.IsNaN(first[i, k]) ? Mathf.Max(d[i, k], first[i, k] + (Under + Over) / s) : d[i, k]; archN[a, b]++; archBefore[a, b] = Mathf.Max(archBefore[a, b], before[i, k]); archShare[a, b] = Mathf.Max(archShare[a, b], share[i, k]);
									if (!onEdge[a, b]) edgeAt[a, b] = mid + new Vector2(px, py) * (0.995f / q);
								}
							if (!beside) continue;
							if (seen[i, k] == Seen.Rock && !float.IsNaN(first[i, k])) d[i, k] = Mathf.Max(d[i, k], first[i, k] + (Under + Over) / s);
							for (int a = -1; a <= 0; a++) for (int b = -1; b <= 0; b++) mark(i + a, k + b);
							continue;
						}
						d[i, k] = Mathf.Max(d[i, k], first[i, k] + (Under + Over) / s);
						for (int a = -1; a <= 0; a++) for (int b = -1; b <= 0; b++) mark(i + a, k + b);
						for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(nx - 1, i + 1); a++)
							for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(ny - 1, k + 1); b++)
							{
								if (seen[a, b] != Seen.WayIn || onEdge[a, b]) continue;
								float px = x0 + a * c - mid.x, py = y0 + b * c - mid.y, q = CaveTool.WayInQ(px + mid.x, py + mid.y);
								if (q < 0.3f) continue;
								onEdge[a, b] = true; before[a, b] = Mathf.Max(before[i, k], d[i, k]); share[a, b] = share[i, k]; edgeAt[a, b] = mid + new Vector2(px, py) * (0.995f / q);
								Vector2 by = mid + new Vector2(px, py) * (1.03f / q);
								RaycastHit h; float at; bool inRock;
								float back = Clear(l, plug.TransformPoint(new Vector3(by.x, by.y, zf)), outward, out inRock);
								d[a, b] = back >= 0.5f && See(l, plug.TransformPoint(new Vector3(by.x, by.y, zf + back / s)), -outward, back + Behind, out h, out at) == Seen.Rock && Mathf.Abs((back - at) / s - first[i, k]) * s < 0.8f
									? (back - at + Over) / s : first[i, k] + (Under + Over) / s;
							}
					}
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
						if (archN[i, k] > 0 && onEdge[i, k]) d[i, k] = Mathf.Max(d[i, k], archSum[i, k] / archN[i, k]);
						else if (archN[i, k] > 0) { onEdge[i, k] = true; d[i, k] = archSum[i, k] / archN[i, k]; before[i, k] = Mathf.Max(archBefore[i, k], d[i, k]); share[i, k] = archShare[i, k]; }
				// (every point of the edge lay as far out as the rock it had met: seen a little from the side that was a stair all along the
				// arch - Dunecrown Isle 12-31. The farthest out of those near by, then evened out along the arch)
				if (ToArch)
				{
					var ring = new List<int>();
					for (int i = 0; i < nx; i++) for (int k = 0; k < ny; k++) if (onEdge[i, k] && !float.IsNaN(d[i, k])) ring.Add(i * ny + k);
					ring.Sort((a, b) => { Vector2 u = edgeAt[a / ny, a % ny] - mid, w = edgeAt[b / ny, b % ny] - mid; return Mathf.Atan2(u.x, u.y).CompareTo(Mathf.Atan2(w.x, w.y)); });
					var deepAt = ring.Select(o => d[o / ny, o % ny]).ToArray();
					for (int round = 0; round < 3 && ring.Count > 3; round++) // (the evening out never reaches farther than the farthest was taken from: no rock comes through)
					{
						var was = (float[])deepAt.Clone();
						for (int o = 0; o < ring.Count; o++)
						{
							Vector2 here = edgeAt[ring[o] / ny, ring[o] % ny]; float most = was[o], sum = 0f; int n = 0;
							int wide = round == 0 ? 5 : round == 1 ? 3 : 2;
							for (int e = -wide; e <= wide; e++)
							{
								int g = (o + e + ring.Count) % ring.Count;
								if ((edgeAt[ring[g] / ny, ring[g] % ny] - here).magnitude > 5f * c) continue;
								most = Mathf.Max(most, was[g]); sum += was[g]; n++;
							}
							deepAt[o] = round == 0 ? most : sum / Mathf.Max(1, n);
						}
					}
					for (int o = 0; o < ring.Count; o++) { int i = ring[o] / ny, k = ring[o] % ny; before[i, k] = Mathf.Max(before[i, k], deepAt[o]); d[i, k] = deepAt[o]; }
					// (and the rock beside it goes along, less and less)
					for (int belt = 1; belt <= 3; belt++)
					{
						var sums = new Dictionary<int, Vector2>(); // (depths added up, how many)
						foreach (int o in ring)
							for (int a = -belt; a <= belt; a++)
								for (int y = -belt; y <= belt; y++)
								{
									if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(y)) != belt) continue;
									int i = o / ny + a, k = o % ny + y;
									if (i < 0 || k < 0 || i >= nx || k >= ny || float.IsNaN(d[i, k]) || onEdge[i, k] || seen[i, k] == Seen.WayIn || low[i, k]) continue;
									Vector2 sum; sums.TryGetValue(i * ny + k, out sum); sums[i * ny + k] = sum + new Vector2(d[o / ny, o % ny], 1f);
								}
						foreach (KeyValuePair<int, Vector2> m in sums)
						{
							int i = m.Key / ny, k = m.Key % ny; float there = m.Value.x / m.Value.y;
							if (there <= d[i, k]) continue;
							d[i, k] = Mathf.Lerp(d[i, k], there, 1f - belt * 0.25f); before[i, k] = Mathf.Max(before[i, k], d[i, k]);
							mark(i, k); mark(i - 1, k); mark(i, k - 1); mark(i - 1, k - 1);
						}
						if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
					}
				}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "the rim";
				// (the brow's rim, where the rock drops away behind the next look: cut by the looks' squares it ran in stairs, and where the hill's
				// own ledge ends, dead straight. Evened out along itself, and over the arch hanging a little lower here than there)
				var shift = new Vector2[nx, ny]; var rim = new List<int>(); var isRim = new bool[nx, ny];
				foreach (int f in some)
				{
					int i = f / ny, k = f % ny; bool drop = false, level = false;
					for (int e = 0; e < 4; e++)
					{
						int a = i + (e == 0 ? 1 : e == 1 ? -1 : 0), b = k + (e == 2 ? 1 : e == 3 ? -1 : 0);
						if (a < 0 || b < 0 || a >= nx || b >= ny || float.IsNaN(d[a, b])) continue;
						if ((d[i, k] - d[a, b]) * s > 0.7f) drop = true; else level = true;
					}
					if (drop && level && !onEdge[i, k]) { rim.Add(f); isRim[i, k] = true; }
				}
				for (int round = 0; round < 4; round++)
				{
					var was = (Vector2[,])shift.Clone();
					foreach (int f in rim)
					{
						int i = f / ny, k = f % ny, n = 1; Vector2 sum = was[i, k];
						for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(nx - 1, i + 1); a++)
							for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(ny - 1, k + 1); b++)
								if ((a != i || b != k) && isRim[a, b] && Mathf.Abs(d[a, b] - d[i, k]) * s < 0.7f) { sum += new Vector2(a - i, b - k) + was[a, b]; n++; }
						shift[i, k] = Vector2.ClampMagnitude(sum / n, 0.75f);
					}
				}
				foreach (int f in rim)
				{
					int i = f / ny, k = f % ny;
					float up = Mathf.Clamp01((y0 + k * c - mid.y) / half.y - 0.35f) * 1.6f;
					shift[i, k].y -= up * 0.7f * Mathf.Clamp01(Mathf.PerlinNoise(i * 0.17f + 5.3f, 1.7f) * 1.5f - 0.25f);
				}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "beside the rim";
				// (the rock beside the rim goes along, less and less: the rim moved alone folded over it, dark spikes all round the arch, 12-30)
				var near2 = new HashSet<int>(rim);
				for (int ring = 0; ring < 6; ring++)
				{
					var next = new List<int>();
					foreach (int f in near2)
						for (int a = Mathf.Max(0, f / ny - 1); a <= Mathf.Min(nx - 1, f / ny + 1); a++)
							for (int b = Mathf.Max(0, f % ny - 1); b <= Mathf.Min(ny - 1, f % ny + 1); b++)
								if (!near2.Contains(a * ny + b) && !float.IsNaN(d[a, b]) && !onEdge[a, b]) next.Add(a * ny + b);
					foreach (int f in next)
					{
						int i = f / ny, k = f % ny, n = 0; Vector2 sum = Vector2.zero;
						for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(nx - 1, i + 1); a++)
							for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(ny - 1, k + 1); b++)
								if (near2.Contains(a * ny + b)) { sum += shift[a, b]; n++; }

						shift[i, k] = n > 0 ? sum / n * (ring == 0 ? 1f : 0.8f) : Vector2.zero;
					}
					foreach (int f in next) near2.Add(f);
				}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "no square turned over";
				// (and never so far that a square of the net turns over: there it goes back towards where it was)
				Func<int, int, Vector2> flat = (i, k) => onEdge[i, k] ? new Vector2((edgeAt[i, k].x - x0) / c, (edgeAt[i, k].y - y0) / c) : new Vector2(i, k) + shift[i, k];
				Func<Vector2, Vector2, Vector2, float> area2 = (u, v, w) => (v.x - u.x) * (w.y - u.y) - (v.y - u.y) * (w.x - u.x);
				for (int round = 0; round < 24; round++)
				{
					if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
					var less = new HashSet<int>();
					foreach (int f in near2)
						for (int a = f / ny - 1; a <= f / ny; a++)
							for (int b = f % ny - 1; b <= f % ny; b++)
							{
								if (a < 0 || b < 0 || a + 1 >= nx || b + 1 >= ny) continue;
								if (float.IsNaN(d[a, b]) || float.IsNaN(d[a + 1, b]) || float.IsNaN(d[a, b + 1]) || float.IsNaN(d[a + 1, b + 1])) { if (round == 0) less.Add(f); continue; }
								Vector2 p0 = flat(a, b), p1 = flat(a + 1, b), p2 = flat(a + 1, b + 1), p3 = flat(a, b + 1);
								if (Mathf.Min(Mathf.Min(area2(p0, p1, p2), area2(p1, p2, p3)), Mathf.Min(area2(p2, p3, p0), area2(p3, p0, p1))) < 0.3f) less.Add(f);
							}
					if (less.Count == 0) break;
					foreach (int f in less) shift[f / ny, f % ny] *= round > 16 ? 0f : 0.7f;
				}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				// (the arch's edge lay at the den's own wall, up to 2.5 m behind the rock round it: the rock ended there in the stairs of the net's
				// squares, a cliff at every step - the ragged dark edge round every bear cave, 12-31. The edge comes out to that rock, and from it
				// the hem goes in as far as the edge lay)
				Doing = "the arch's edge";
				var deepEdge = (float[,])d.Clone();
				if (ToArch)
				{
					// (no brow over the arch for the noon sun to throw down beside it)
					for (int i = 0; i < nx; i++)
						for (int k = ny - 2; k >= 0; k--)
							if (wall[i, k] && !onEdge[i, k] && !onEdge[i, k + 1] && !low[i, k] && !float.IsNaN(d[i, k]) && !float.IsNaN(d[i, k + 1]) && seen[i, k + 1] == Seen.Rock)
							{ d[i, k] = Mathf.Max(d[i, k], leant(i, k, d[i, k + 1])); before[i, k] = Mathf.Max(before[i, k], d[i, k]); }
					var edge = new List<int>();
					for (int i = 0; i < nx; i++) for (int k = 0; k < ny; k++) if (onEdge[i, k] && !float.IsNaN(d[i, k])) edge.Add(i * ny + k);
					edge.Sort((a, b) => { Vector2 u = edgeAt[a / ny, a % ny] - mid, w = edgeAt[b / ny, b % ny] - mid; return Mathf.Atan2(u.x, u.y).CompareTo(Mathf.Atan2(w.x, w.y)); });
					var at = new float[edge.Count];
					for (int o = 0; o < edge.Count; o++)
					{
						Vector2 here = edgeAt[edge[o] / ny, edge[o] % ny]; int ci = Mathf.RoundToInt((here.x - x0) / c), ck = Mathf.RoundToInt((here.y - y0) / c); float sum = 0f, n = 0f;
						for (int a = ci - 2; a <= ci + 2; a++)
							for (int b = ck - 2; b <= ck + 2; b++)
							{
								if (a < 0 || b < 0 || a >= nx || b >= ny || onEdge[a, b] || seen[a, b] != Seen.Rock || low[a, b] || float.IsNaN(d[a, b])) continue;
								float w = 1f / (0.3f + (new Vector2(x0 + a * c, y0 + b * c) - here).magnitude / c); sum += d[a, b] * w; n += w;
							}
						at[o] = n > 0f ? sum / n : float.NaN;
					}
					for (int round = 0; round < 3 && edge.Count > 3; round++)
					{
						var was = (float[])at.Clone();
						for (int o = 0; o < edge.Count; o++)
						{
							if (float.IsNaN(was[o])) continue;
							Vector2 here = edgeAt[edge[o] / ny, edge[o] % ny]; float sum = 0f; int n = 0;
							for (int e = -3; e <= 3; e++)
							{
								int g = (o + e + edge.Count) % edge.Count;
								if (float.IsNaN(was[g]) || (edgeAt[edge[g] / ny, edge[g] % ny] - here).magnitude > 4f * c) continue;
								sum += was[g]; n++;
							}
							at[o] = sum / Mathf.Max(1, n);
						}
					}
					// (all round as deep as at its sides: toward the foot and at the top the edge had come out with the rock, and from inside one saw
					// out through the back of it)
					float[] deeps = edge.Select(e => deepEdge[e / ny, e % ny]).OrderBy(e => e).ToArray();
					if (deeps.Length > 0) { float to = deeps[deeps.Length / 5]; foreach (int e in edge) deepEdge[e / ny, e % ny] = Mathf.Min(deepEdge[e / ny, e % ny], to); }
					for (int o = 0; o < edge.Count; o++)
					{
						int i = edge[o] / ny, k = edge[o] % ny;
						if (float.IsNaN(at[o]) || at[o] <= d[i, k]) continue;
						d[i, k] = at[o]; before[i, k] = at[o];
					}
				}
				Doing = "the tests' map";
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
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Doing = "the light";
				// (lit as the hill round it: the rock's own directions, evened out over a metre or two - each face by its own direction drew
				// dark and white bits and a dark ring round the arch)
				// (not by the undersides it now covers: their directions, facing down, spread over the rock in front of them - dark patches
				// with straight edges over the arch at noon, and the pattern laid there as on a ledge's top, 12-31)
				if (!Hangs)
					for (int i = 0; i < nx; i++)
						for (int k = 0; k < ny; k++)
						{
							if (norm[i, k] == Vector3.zero || float.IsNaN(d[i, k])) continue;
							Vector3 n = plug.InverseTransformDirection(norm[i, k]);
							if (n.y < 0f || share[i, k] > 0f && !float.IsNaN(first[i, k]) && (d[i, k] - first[i, k]) * s > 0.4f) norm[i, k] = Vector3.zero; // (not the hill's rounded top: it lies as it did)
						}
				// (what the hill round about shows on the whole, by its own rock the cover leaves free: with the sun high the way in's wall, made
				// steeper than the hill, turned just past the light and lay there as dark patches with stepped edges, 12-31)
				var ours = new float[nx, ny]; // (how much of the rock there is the cover's own shape: 0 = the hill's, just under it)
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
						if (!float.IsNaN(d[i, k])) ours[i, k] = seen[i, k] != Seen.Rock || float.IsNaN(first[i, k]) ? 1f : Mathf.Max(share[i, k], Mathf.Clamp01(((d[i, k] - first[i, k]) * s - 0.08f) / 0.25f));
				Vector3[,] around = Around(norm, ours, nx, ny);
				var hills = new bool[nx, ny]; // (the hill's own shape: lit and mapped as the hill is)
				for (int i = 0; i < nx; i++) for (int k = 0; k < ny; k++) hills[i, k] = ours[i, k] <= 0f;
				for (int round = 0; round < 6; round++) // (no edge where it begins)
				{
					var soft = new float[nx, ny];
					for (int i = 0; i < nx; i++)
						for (int k = 0; k < ny; k++)
						{
							float sum = 0f; int n = 0;
							for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(nx - 1, i + 1); a++)
								for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(ny - 1, k + 1); b++) { sum += ours[a, b]; n++; }
							soft[i, k] = Mathf.Max(ours[i, k], sum / n);
						}
					ours = soft;
				}
				if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				for (int round = 0; round < LightRounds; round++)
				{
					if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
					var even = new Vector3[nx, ny];
					for (int i = 0; i < nx; i++)
						for (int k = 0; k < ny; k++)
						{
							Vector3 sum = Vector3.zero;
							for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(nx - 1, i + 1); a++)
								for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(ny - 1, k + 1); b++)
									if (!hills[i, k] || norm[i, k] == Vector3.zero || Vector3.Dot(norm[i, k], norm[a, b]) > 0.6f) sum += norm[a, b]; // (not round a corner: the hill's wall below its top was lit and patterned as the top - stripes and dark bits along its edge, Biome Seven 12-31)
							if (sum.sqrMagnitude < 1e-6f) sum = norm[i, k];
							even[i, k] = sum.sqrMagnitude > 1e-6f ? sum.normalized : Vector3.zero;
						}
					norm = even;
				}
				// (the mean of metres of rock lit a flat cliff as the slope above it: brown, in streaks and black flecks - Biome Seven 12-31. So from
				// there it is evened out inward from the hill's own rock right beside it: no line where the one goes over into the other)
				if (AsAround)
					for (int sweep = 0; sweep < 60; sweep++)
					{
						if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						for (int m = 0; m < nx * ny; m++)
						{
							int n = sweep % 2 == 0 ? m : nx * ny - 1 - m, i = n / ny, k = n % ny;
							if (hills[i, k] || float.IsNaN(d[i, k])) continue;
							Vector3 sum = Vector3.zero;
							if (i > 0) sum += hills[i - 1, k] ? norm[i - 1, k] : around[i - 1, k];
							if (i < nx - 1) sum += hills[i + 1, k] ? norm[i + 1, k] : around[i + 1, k];
							if (k > 0) sum += hills[i, k - 1] ? norm[i, k - 1] : around[i, k - 1];
							if (k < ny - 1) sum += hills[i, k + 1] ? norm[i, k + 1] : around[i, k + 1];
							if (sum.sqrMagnitude > 1e-6f) around[i, k] = sum.normalized;
						}
					}
				if (AsAround)
					for (int i = 0; i < nx; i++)
						for (int k = 0; k < ny; k++)
						{
							if (ours[i, k] <= 0f || around[i, k] == Vector3.zero) continue;
							if (norm[i, k] == Vector3.zero) { norm[i, k] = around[i, k]; continue; }
							// (only where it stands steeper than that: the sandy foot beside the way in keeps its own look, else the rock's was drawn out down it)
							float steeper = Mathf.Clamp01((around[i, k].y + 0.05f - norm[i, k].normalized.y) / 0.1f);
							norm[i, k] = Vector3.Slerp(norm[i, k].normalized, around[i, k], Mathf.Clamp01(ours[i, k] * 1.5f) * steeper).normalized;
						}
				float ownPart = AsAround ? 0.2f : 0.55f, facePart = AsAround ? 0.06f : 0.15f;
				// (where it was made soft, partly by its own shape: dark under the brow, as rock is)
				Func<int, int, float> dep = (i, k) => i < 0 || k < 0 || i >= nx || k >= ny || seen[i, k] == Seen.WayIn ? float.NaN : d[i, k];
				Func<float, float, float, float> rise = (lo, at0, hi) => Mathf.Clamp(float.IsNaN(lo) ? (float.IsNaN(hi) ? 0f : hi - at0) : float.IsNaN(hi) ? at0 - lo : (hi - lo) * 0.5f, -3f * c, 3f * c) / c;
				var light = new Vector3[nx, ny];
				for (int i = 0; i < nx; i++)
					for (int k = 0; k < ny; k++)
					{
						Vector3 near = norm[i, k]; light[i, k] = near;
						if (share[i, k] <= 0f || float.IsNaN(d[i, k])) continue;
						Vector3 own = onEdge[i, k] ? new Vector3(mid.x - edgeAt[i, k].x, mid.y - edgeAt[i, k].y, 0f).normalized * 0.6f + new Vector3(0f, 0f, 0.8f)
							: new Vector3(-rise(dep(i - 1, k), d[i, k], dep(i + 1, k)), -rise(dep(i, k - 1), d[i, k], dep(i, k + 1)), 1f);
						own = plug.TransformDirection(own.normalized);
						light[i, k] = near.sqrMagnitude > 1e-6f ? Vector3.Slerp(near.normalized, own, ownPart * share[i, k]) : own;
					}
				var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
				Transform skT = skin.transform;
				Doing = "the net";
				Vector2[] off = CaveTool.SkinUvOffsets(skinCol.sharedMesh);
				if (later) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
				Func<int, int, Vector3> at3 = (i, k) => plug.TransformPoint(onEdge[i, k] ? new Vector3(edgeAt[i, k].x, edgeAt[i, k].y, zf + d[i, k]) : new Vector3(x0 + (i + shift[i, k].x) * c, y0 + (k + shift[i, k].y) * c, zf + d[i, k]));
				// (turned and sized as the hill, not as the den: the rock's shader takes the size of the thing it lies on into its relief and
				// its flecks of ground, so a den three times its model's size stood in the hill as a panel of another rock - Biome Seven 12-31)
				Quaternion asHill = Quaternion.Inverse(Quaternion.Inverse(plug.rotation) * skT.rotation); float big = Mathf.Max(0.001f, Mathf.Abs(plug.lossyScale.x));
				Func<Vector3, Vector3> inNet = q => asHill * q;
				var hem = new List<int[]>(); // (its edge round the arch)
				var shade = new List<Vector3>(); // (the cover's ring round the arch, set back as deep as the hill lies: throws the shadow the hill leaves out where it ends short of the arch)
				Func<int, int, bool> byArch = (i, k) => onEdge[i, k] || CaveTool.WayInQ(x0 + i * c, y0 + k * c) < 1.7f;
				Action<int, int, int, int, int, int> tri = (i0, k0, i1, k1, i2, k2) =>
				{
					if (float.IsNaN(d[i0, k0]) || float.IsNaN(d[i1, k1]) || float.IsNaN(d[i2, k2])) return;
					int edges = (onEdge[i0, k0] ? 1 : 0) + (onEdge[i1, k1] ? 1 : 0) + (onEdge[i2, k2] ? 1 : 0);
					if (edges == 3) return;
					if (edges == 2) hem.Add(!onEdge[i0, k0] ? new[] { i1, k1, i2, k2 } : !onEdge[i1, k1] ? new[] { i2, k2, i0, k0 } : new[] { i0, k0, i1, k1 });
					Vector3 a = at3(i0, k0), b = at3(i1, k1), e = at3(i2, k2), fn = Vector3.Cross(b - a, e - a);
					AreaLaid += fn.magnitude * 0.5f;
					fn = fn.normalized;
					bool ringed = ToArch && byArch(i0, k0) && byArch(i1, k1) && byArch(i2, k2);
					if (Vector3.Dot(fn, outward) < 0f) { Vector3 w = b; b = e; e = w; fn = -fn; int x = i1; i1 = i2; i2 = x; x = k1; k1 = k2; k2 = x; }
					// (mapped as the skin: from the side the face looks at most, in the skin's own metres)
					// (by the way the rock here faces, not each little face by itself: the ones under the ledge were mapped from above, and
					// lay as pale triangles round the arch, 12-30)
					Vector3 all = hills[i0, k0] && hills[i1, k1] && hills[i2, k2] ? fn : norm[i0, k0] + norm[i1, k1] + norm[i2, k2], ln = skT.InverseTransformDirection(all.sqrMagnitude > 1e-4f ? all : fn);
					float ax = Mathf.Abs(ln.x), ay = Mathf.Abs(ln.y), az = Mathf.Abs(ln.z);
					int side = ay >= ax && ay >= az ? 1 : ax >= az ? 0 : 2;
					// (never drawn out along a face that stands nearly along that side: a band of streaks like planks on Biome Seven's hill, 12-31)
					Vector3 own3 = skT.InverseTransformDirection(fn); float o0 = Mathf.Abs(own3.x), o1 = Mathf.Abs(own3.y), o2 = Mathf.Abs(own3.z);
					if ((side == 1 ? o1 : side == 0 ? o0 : o2) < 0.33f) side = o1 >= o0 && o1 >= o2 ? 1 : o0 >= o2 ? 0 : 2;
					if (ringed) foreach (Vector3 q in new[] { a, b, e }) shade.Add(inNet(plug.InverseTransformPoint(q - outward * (Under + Over)) * big));
					float deep = 0f; // (folded in by the arch: always as seen from out in front)
					foreach (int[] v in new[] { new[] { i0, k0 }, new[] { i1, k1 }, new[] { i2, k2 } }) deep = Mathf.Max(deep, (before[v[0], v[1]] - d[v[0], v[1]]) * s);
					if (deep > 0.3f) { Vector3 lo = skT.InverseTransformDirection(outward); side = Mathf.Abs(lo.x) >= Mathf.Abs(lo.z) ? 0 : 2; }
					// (the hill's own steep side under its top's edge: lit as the side it is, not as the top beside it - that drew the top's brown ground down it)
					bool steep = hills[i0, k0] && hills[i1, k1] && hills[i2, k2];
					int[] ii = { i0, i1, i2 }, kk = { k0, k1, k2 };
					Vector3[] p = { a, b, e };
					for (int j = 0; j < 3; j++)
					{
						Vector3 near = light[ii[j], kk[j]];
						if (steep && near.sqrMagnitude > 1e-6f && Vector3.Dot(near.normalized, fn) < 0.5f) near = (near.normalized * 0.5f + fn).normalized;
						// (folded in by the arch: the mapping runs on round the brow, not drawn out along it)
						float inward = Mathf.Max(0f, before[ii[j], kk[j]] - d[ii[j], kk[j]]); Vector3 on = Vector3.zero;
						if (inward > 0f) { Vector2 way = onEdge[ii[j], kk[j]] ? edgeAt[ii[j], kk[j]] - mid : new Vector2(x0 + ii[j] * c, y0 + kk[j] * c) - mid; on = plug.TransformVector(new Vector3(-way.x, -way.y, 0f).normalized * inward); }
						tris.Add(verts.Count);
						verts.Add(inNet(plug.InverseTransformPoint(p[j]) * big));
						norms.Add(inNet(plug.InverseTransformDirection(near.sqrMagnitude > 1e-6f ? (fn * facePart + near.normalized).normalized : fn).normalized));
						uvs.Add(CaveTool.SkinSideUv(side, skT.InverseTransformPoint(p[j] + on)) + off[side]);
					}
				};
				for (int i = 0; i < nx - 1; i++)
					for (int k = 0; k < ny - 1; k++)
					{
						if (k % 8 == 0) if (slice.ElapsedMilliseconds >= Share(sliceMs)) { yield return null; slice.Restart(); if (den == null || plug == null || skinCol == null) yield break; }
						if (!lay[i, k]) continue;
						if (seen[i, k] == Seen.Ground && seen[i + 1, k] == Seen.Ground && seen[i, k + 1] == Seen.Ground && seen[i + 1, k + 1] == Seen.Ground
							&& !low[i, k] && !low[i + 1, k] && !low[i, k + 1] && !low[i + 1, k + 1]) continue;
						if ((i + k) % 2 == 0) { tri(i, k, i + 1, k, i + 1, k + 1); tri(i, k, i + 1, k + 1, i, k + 1); }
						else { tri(i, k, i + 1, k, i, k + 1); tri(i + 1, k, i + 1, k + 1, i, k + 1); }
					}
				// (and from that edge back into the way in, so nothing is seen between it and the wall behind)
				foreach (int[] one in hem)
				{
					int[] m = one; Vector3 a = at3(m[0], m[1]), b = at3(m[2], m[3]), backA = -outward * (IntoWay + (d[m[0], m[1]] - deepEdge[m[0], m[1]]) * s), backB = -outward * (IntoWay + (d[m[2], m[3]] - deepEdge[m[2], m[3]]) * s);
					Vector3 fn = Vector3.Cross(b - a, backA + backB).normalized, to = plug.TransformPoint(new Vector3(mid.x, mid.y, zf)) - (a + b) * 0.5f;
					if (Vector3.Dot(fn, to) < 0f) { Vector3 w = a; a = b; b = w; w = backA; backA = backB; backB = w; fn = -fn; m = new[] { m[2], m[3], m[0], m[1] }; }
					if (ToArch)
					{
						// (throws a shadow as well, a good bit farther in than it is seen: the sun came in behind it, a bright line round Canopy Stair's
						// arch and two stripes on the den's floor)
						Vector3 inA = a + backA - outward * 0.8f, inB = b + backB - outward * 0.8f;
						foreach (Vector3 q in new[] { a, b, inB, a, inB, inA }) shade.Add(inNet(plug.InverseTransformPoint(q) * big));
					}
					Vector3 ln = skT.InverseTransformDirection(fn);
					float ax = Mathf.Abs(ln.x), ay = Mathf.Abs(ln.y), az = Mathf.Abs(ln.z);
					int side = ay >= ax && ay >= az ? 1 : ax >= az ? 0 : 2;
					Vector3 na = light[m[0], m[1]], nb = light[m[2], m[3]];
					// (a long one turns smoothly round the way in)
					Func<int, int, Vector3> inTo = (i, k) => plug.TransformDirection(new Vector3(mid.x - edgeAt[i, k].x, mid.y - edgeAt[i, k].y, 0f)).normalized;
					float longA = Mathf.Clamp01((backA.magnitude - IntoWay) / 0.5f), longB = Mathf.Clamp01((backB.magnitude - IntoWay) / 0.5f);
					na = Vector3.Slerp(na.sqrMagnitude > 1e-6f ? na.normalized : fn, inTo(m[0], m[1]), longA * 0.85f); nb = Vector3.Slerp(nb.sqrMagnitude > 1e-6f ? nb.normalized : fn, inTo(m[2], m[3]), longB * 0.85f);
					foreach (KeyValuePair<Vector3, Vector3> v in new[] { new KeyValuePair<Vector3, Vector3>(a, na), new KeyValuePair<Vector3, Vector3>(b, nb), new KeyValuePair<Vector3, Vector3>(b + backB, nb), new KeyValuePair<Vector3, Vector3>(a, na), new KeyValuePair<Vector3, Vector3>(b + backB, nb), new KeyValuePair<Vector3, Vector3>(a + backA, na) })
					{
						tris.Add(verts.Count);
						verts.Add(inNet(plug.InverseTransformPoint(v.Key) * big));
						norms.Add(inNet(plug.InverseTransformDirection(v.Value.sqrMagnitude > 1e-6f ? (fn * 0.5f + v.Value.normalized).normalized : fn).normalized));
						uvs.Add(CaveTool.SkinSideUv(side, skT.InverseTransformPoint(v.Key)) + off[side]);
					}
				}
				int freed = OffPassages(verts, norms, uvs, tris, shade, v => plug.TransformPoint(Quaternion.Inverse(asHill) * v / big));
				if (freed > 0) Debug.Log("[CUSTOM ISLANDS] Den's mouth: " + freed + " face(s) of the cover lay across a dug passage: left out");
				if (tris.Count == 0) { done(0); yield break; }
				var mesh = new Mesh { name = Name };
				if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
				mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
				mesh.RecalculateBounds();
				// (drawn from both sides, as the hill's own skin is: from the den's room you looked through the cover's back at the sky - a window
				// with straight sides over the arch where the hill's sheet was taken out (Ironreef Caverns' iron mine), and slits beside the arch
				// (The Coldhold Vault, Saga Drift), 2027-01-02. Met by rays and the player from outside only, as before)
				int ahead = verts.Count, faces = tris.Count;
				var bothAt = new List<Vector3>(ahead * 2); var bothUp = new List<Vector3>(ahead * 2); var bothUv = new List<Vector2>(ahead * 2); var bothTris = new List<int>(faces * 2);
				Vector4[] lie = null;
				Task tangents = Task.Run(() =>
				{
					bothAt.AddRange(verts); bothAt.AddRange(verts); bothUv.AddRange(uvs); bothUv.AddRange(uvs);
					bothUp.AddRange(norms); foreach (Vector3 v in norms) bothUp.Add(-v);
					bothTris.AddRange(tris); for (int f = 0; f + 2 < faces; f += 3) { bothTris.Add(tris[f] + ahead); bothTris.Add(tris[f + 2] + ahead); bothTris.Add(tris[f + 1] + ahead); }
					lie = NetTangents.Of(bothAt, bothUp, bothUv, bothTris);
				});
				while (Wait(tangents, later)) yield return null;
				var shown = new Mesh { name = Name };
				if (bothAt.Count > 65000) shown.indexFormat = IndexFormat.UInt32;
				shown.SetVertices(bothAt); shown.SetNormals(bothUp); shown.SetTangents(lie); shown.SetUVs(0, bothUv); shown.SetTriangles(bothTris, 0);
				shown.bounds = mesh.bounds;
				Doing = "the collider";
				int baked = mesh.GetInstanceID();
				Task bake = Task.Run(() => Physics.BakeMesh(baked, false));
				while (Wait(bake, later)) yield return null;
				if (den == null || plug == null || skin == null) { UnityEngine.Object.Destroy(mesh); UnityEngine.Object.Destroy(shown); yield break; }
				Doing = "putting it up";
				var go = new GameObject(Name) { layer = plug.gameObject.layer };
				go.transform.SetParent(plug, false);
				go.transform.localRotation = Quaternion.Inverse(asHill); go.transform.localScale = Vector3.one / big;
				go.AddComponent<MeshFilter>().sharedMesh = shown;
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
				if (shade.Count > 0)
				{
					var ring = new Mesh { name = Name + "Shade" };
					if (shade.Count > 65000) ring.indexFormat = IndexFormat.UInt32;
					ring.SetVertices(shade); ring.SetTriangles(Enumerable.Range(0, shade.Count).ToArray(), 0); ring.RecalculateNormals(); ring.RecalculateBounds();
					// (from both sides: the way in's sides face away from the sun over it, and only faces turned toward it throw one)
					ring.SetTriangles(Enumerable.Range(0, shade.Count).Concat(Enumerable.Range(0, shade.Count).Reverse()).ToArray(), 0); ring.UploadMeshData(true);
					var sh = new GameObject(ring.name) { layer = go.layer };
					sh.transform.SetParent(go.transform, false);
					sh.AddComponent<MeshFilter>().sharedMesh = ring;
					MeshRenderer sr = sh.AddComponent<MeshRenderer>();
					sr.sharedMaterial = skin.sharedMaterial; sr.shadowCastingMode = ShadowCastingMode.ShadowsOnly; sr.receiveShadows = false;
				}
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
