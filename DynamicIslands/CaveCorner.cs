using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The corners beside a lone den's arch, seen from its room (2027-01-02). The den's wall (CaveTool.PlugOpening) bends up to 4 m out beside
	/// the arch, over the hill's edge; before that part of it stood the hill's own rock, sheets of ground drawn again and the cover's
	/// back, at all angles - a patchwork between the arch's ring and the den's side wall (Temperance Remade, The Coldhold Vault). A lining of
	/// the wall's own rock closes it, from the arch's edge into the den's rock all round, in the plane where the arch's ring stands.
	/// None on a side where only the den's own wall shows, nor where something of the island's stands behind it.
	/// </summary>
	public static class CaveCorner
	{
		public const string Name = CaveTool.PlugName + "Corner";
		/// <summary>Tests (CISeamless corner off|on): none made, and those there hidden.</summary>
		public static bool On = true;
		static readonly List<GameObject> there = new List<GameObject>();
		internal static void Show(bool on)
		{
			On = on;
			there.RemoveAll(g => g == null);
			foreach (GameObject g in there) g.SetActive(on);
		}

		// (in the wall's own space, as CaveTool.PlugOpening: cells of 0.5; the arch's ring stands at 13.6)
		const float Cell = 0.5f, Flat = 13.5f, Relief = 0.12f, Edge = 1.03f, Back = 18f;
		const float X0 = -15.85f, Y0 = -7.05f;
		const int NX = 60, NY = 38;
		/// <summary>The cells of the lining: the den's hollow in its plane and one cell on into the rock. The same for every den.</summary>
		static bool[,] need;

		static float Q(int i, int k) => CaveTool.WayInQ(X0 + (i + 0.5f) * Cell, Y0 + (k + 0.5f) * Cell);
		/// <summary>A cell's part: 0 left of the arch, 1 over it, 2 right of it.</summary>
		static int PartOf(float x) => x < CaveTool.WayInMiddle.x - CaveTool.WayInHalf.x ? 0 : x > CaveTool.WayInMiddle.x + CaveTool.WayInHalf.x ? 2 : 1;

		static float Plane(float x, float y)
		{
			float q = CaveTool.WayInQ(x, y);
			float z = Flat + Relief * Mathf.Clamp01((q - Edge) / 0.5f) * (2f * Mathf.PerlinNoise(x / 1.6f + 17.3f, y / 1.6f + 5.1f) - 1f);
			return Mathf.Min(z, CaveTool.WallPlane + CaveTool.WallDepth(x, y) - 0.04f);
		}

		/// <summary>The lining for one den, over some frames; its wall and the rock round its mouth are there.</summary>
		public static IEnumerator Steps(GameObject den)
		{
			Transform plug = den != null ? den.transform.Find(CaveTool.PlugName) : null;
			if (plug == null) yield break;
			yield return null; // (the cover's own looks at the rock go first)
			if (plug == null) yield break;
			Transform old = plug.Find(Name);
			if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
			MeshRenderer wall = plug.GetComponent<MeshRenderer>();
			CaveMountain hill = den.GetComponentInParent<CaveMountain>();
			if (!On || wall == null || hill == null) yield break;
			var own = new HashSet<Collider>(den.GetComponentsInChildren<Collider>(true).Where(c => c.enabled && !c.isTrigger && !c.transform.IsChildOf(plug)));
			var mine = new HashSet<Collider>(own); foreach (Collider c in plug.GetComponents<Collider>()) mine.Add(c);
			float size = Mathf.Max(0.1f, plug.lossyScale.x);
			var slice = System.Diagnostics.Stopwatch.StartNew();
			bool backs = Physics.queriesHitBackfaces;
			try
			{
				Physics.queriesHitBackfaces = true;
				if (need == null)
				{
					var hollow = new bool[NX, NY];
					Vector3[] ways = { Vector3.up, Vector3.down, Vector3.left, Vector3.right };
					for (int i = 0; i < NX; i++)
					{
						for (int k = 0; k < NY; k++)
						{
							Vector3 p = plug.TransformPoint(new Vector3(X0 + (i + 0.5f) * Cell, Y0 + (k + 0.5f) * Cell, Flat));
							hollow[i, k] = ways.All(w => FacesMe(own, p, plug.TransformDirection(w), 40f * size));
						}
						if (slice.ElapsedMilliseconds >= 4) { Physics.queriesHitBackfaces = backs; yield return null; slice.Restart(); if (plug == null || hill == null) yield break; Physics.queriesHitBackfaces = true; }
					}
					var n = new bool[NX, NY]; int cells = 0;
					for (int i = 0; i < NX; i++)
						for (int k = 0; k < NY; k++)
							for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(NX - 1, i + 1) && !n[i, k]; a++)
								for (int b = Mathf.Max(0, k - 1); b <= Mathf.Min(NY - 1, k + 1) && !n[i, k]; b++) if (hollow[a, b]) { n[i, k] = true; cells++; }
					if (cells < 100) { Debug.Log("[CUSTOM ISLANDS] Den's corners: no hollow found by its mouth (" + cells + " cells): none lined"); yield break; }
					need = n;
				}
				// (what shows there from the room: past the lining's place the den's own rock and wall, or something else)
				var shows = new int[3];
				var eyes = new List<Vector3>();
				foreach (float ex in new[] { -5f, -1.07f, 3f })
					foreach (float ez in new[] { 3f, 9f })
					{
						Vector3 from = plug.TransformPoint(new Vector3(ex, 0f, ez)); float floor = float.PositiveInfinity;
						foreach (Collider c in own) { RaycastHit h; if (c.Raycast(new Ray(from, -plug.up), out h, 20f * size) && h.distance < floor && Vector3.Dot(h.normal, plug.up) > 0f) floor = h.distance; }
						if (!float.IsInfinity(floor)) eyes.Add(from - plug.up * (floor - 1.7f));
					}
				for (int i = 0; i < NX; i++)
					for (int k = i % 2; k < NY; k += 2)
					{
						if (!need[i, k] || Q(i, k) < 1.1f) continue;
						float x = X0 + (i + 0.5f) * Cell, y = Y0 + (k + 0.5f) * Cell;
						Vector3 at = plug.TransformPoint(new Vector3(x, y, Flat));
						foreach (Vector3 eye in eyes) if (ElseShows(eye, at, mine, hill.transform.parent ?? hill.transform)) { shows[PartOf(x)]++; break; }
						if (slice.ElapsedMilliseconds >= 4) { Physics.queriesHitBackfaces = backs; yield return null; slice.Restart(); if (plug == null || hill == null) yield break; Physics.queriesHitBackfaces = true; }
					}
				// (something of the island's there: left open on that side)
				var held = new string[3];
				foreach (Transform o in hill.transform)
				{
					// (a story piece not shown yet counts too; not the hill itself and its ground)
					if (o == null || den.transform.IsChildOf(o) || o.name == CaveMountain.SkinName || o.name == CaveGround.SkirtName || o.name == CaveTool.JoinName) continue;
					if (RaftProps.Get(o.name) != null && RaftProps.Get(o.name).IsCave || o.GetComponent<Terrain>() != null) continue;
					Mark(plug, o, size, held);
					if (slice.ElapsedMilliseconds >= 4) { Physics.queriesHitBackfaces = backs; yield return null; slice.Restart(); if (plug == null || hill == null) yield break; Physics.queriesHitBackfaces = true; }
				}
				var made = new bool[3];
				made[0] = shows[0] >= Few && held[0] == null; made[2] = shows[2] >= Few && held[2] == null;
				made[1] = held[1] == null && (shows[1] >= Few || made[0] || made[2]);
				string say = "[CUSTOM ISLANDS] Den's corners " + den.name + " at (" + den.transform.position.x.ToString("F0") + ", " + den.transform.position.z.ToString("F0") + "): "
					+ string.Join(", ", new[] { 0, 1, 2 }.Select(s => new[] { "left", "over the arch", "right" }[s] + " " + (made[s] ? "lined" : held[s] != null ? "left open, " + held[s] + " stands there" : "needs none") + " (" + shows[s] + " place(s) where something else showed)").ToArray());
				Debug.Log(say);
				if (made.Any(m => m)) DynamicIslands.instance.StartCoroutine(WhenClear(den, plug, wall, made));
			}
			finally { Physics.queriesHitBackfaces = backs; }
		}
		const int Few = 4; // (looked at every other cell)

		/// <summary>Whether the nearest of these met that way faces back: the point is in the den's hollow (a wall of it there).</summary>
		static bool FacesMe(HashSet<Collider> own, Vector3 p, Vector3 dir, float far)
		{
			float near = float.PositiveInfinity; bool faces = false; RaycastHit h;
			foreach (Collider c in own) if (c.Raycast(new Ray(p, dir), out h, far) && h.distance < near) { near = h.distance; faces = Vector3.Dot(h.normal, dir) < 0f; }
			return faces;
		}

		static bool ElseShows(Vector3 eye, Vector3 at, HashSet<Collider> mine, Transform island)
		{
			Vector3 d = at - eye; float len = d.magnitude, near = float.PositiveInfinity; Collider who = null;
			foreach (RaycastHit h in Physics.RaycastAll(eye, d / len, 80f, ~0, QueryTriggerInteraction.Ignore))
				if (h.distance < near && (mine.Contains(h.collider) || h.collider.transform.IsChildOf(island) || h.collider is TerrainCollider)) { near = h.distance; who = h.collider; }
			return near >= len - 0.05f && (who == null || !mine.Contains(who));
		}

		/// <summary>In the corner behind (or in) the lining, in the wall's space: -1 no, else its part.</summary>
		static int Behind(Vector3 p, float pad)
		{
			if (need == null || p.z < Flat - pad || p.z > Back) return -1;
			int i = Mathf.FloorToInt((p.x - X0) / Cell), k = Mathf.FloorToInt((p.y - Y0) / Cell);
			if (i < 0 || k < 0 || i >= NX || k >= NY || !need[i, k] || CaveTool.WayInQ(p.x, p.y) < Edge) return -1;
			return PartOf(p.x);
		}

		static void Mark(Transform plug, Transform o, float size, string[] held)
		{
			int part = Behind(plug.InverseTransformPoint(o.position), 0.3f / size);
			if (part >= 0 && held[part] == null && (o.GetComponent<CreatureSpawnPoint>() != null || o.GetComponent<IslandObjectRef>() != null || o.GetComponentInChildren<Renderer>() != null)) held[part] = o.name;
			if ((plug.InverseTransformPoint(o.position) - new Vector3(CaveTool.WayInMiddle.x, CaveTool.WayInMiddle.y, Flat)).sqrMagnitude > 30f * 30f) return;
			foreach (MeshFilter mf in o.GetComponentsInChildren<MeshFilter>(true))
			{
				if (mf.sharedMesh == null) continue;
				Bounds b = mf.sharedMesh.bounds;
				Vector3 big = Vector3.Scale(b.size, mf.transform.lossyScale);
				// (a big rock the den lies in: by its middle only)
				if (Mathf.Max(Mathf.Abs(big.x), Mathf.Abs(big.y), Mathf.Abs(big.z)) > 8f * size) continue;
				for (int e = 0; e < 125 && held.Any(h => h == null); e++)
				{
					Vector3 at = b.center + Vector3.Scale(b.extents, new Vector3(e % 5 - 2, e / 5 % 5 - 2, e / 25 - 2) * 0.5f);
					part = Behind(plug.InverseTransformPoint(mf.transform.TransformPoint(at)), 0.1f / size);
					if (part >= 0 && held[part] == null) held[part] = o.name;
				}
			}
		}

		/// <summary>Puts it up once no player or animal stands where it goes: nobody may be caught behind it.</summary>
		static IEnumerator WhenClear(GameObject den, Transform plug, MeshRenderer wall, bool[] made)
		{
			bool told = false;
			while (den != null && plug != null && wall != null)
			{
				float size = Mathf.Max(0.1f, plug.lossyScale.x);
				var at = UnityEngine.Object.FindObjectsOfType<Network_Player>().Select(p => p.transform.position).Concat(UnityEngine.Object.FindObjectsOfType<AI_NetworkBehaviour>().Select(a => a.transform.position));
				if (!at.Any(w => Enumerable.Range(0, 3).Any(up => { Vector3 p = plug.InverseTransformPoint(w + Vector3.up * (0.2f + 0.8f * up)); return Behind(p, 1.2f / size) >= 0; }))) break;
				if (!told) { told = true; Debug.Log("[CUSTOM ISLANDS] Den's corners " + den.name + ": somebody stands there, lined when they have gone"); }
				yield return new WaitForSeconds(0.5f);
			}
			if (den == null || plug == null || wall == null || !On) yield break;
			try { Put(den, plug, wall, made); }
			catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Lining a den's corners failed: " + x.Message); }
		}

		/// <summary>Whether a point stands out of the hill: its skin's outside met just behind it (into the den) or under it, and no hill over it.</summary>
		static bool OutOfHill(Collider skin, Transform plug, Vector3 at)
		{
			RaycastHit h;
			float far = 4f * Mathf.Max(0.1f, plug.lossyScale.x);
			if (skin.Raycast(new Ray(at, Vector3.up), out h, 80f) && h.normal.y > 0f) return false; // (under it)
			foreach (Vector3 dir in new[] { -plug.forward, -plug.up })
				if (skin.Raycast(new Ray(at, dir), out h, far) && Vector3.Dot(h.normal, dir) < 0f) return true;
			return false;
		}

		/// <summary>Tests: how many places of a den's lining, or of its wall's strip to the ceiling (CaveTool.PlugLid), stand more than 5 cm out of
		/// the hill's skin (-1: it has neither, or no hill). worst: one of them, in the world.</summary>
		public static int StandsOut(Transform den, out int looks, out Vector3 worst)
		{
			looks = 0; worst = Vector3.zero;
			Transform plug = den != null ? den.Find(CaveTool.PlugName) : null;
			CaveMountain hill = den != null ? den.GetComponentInParent<CaveMountain>() : null;
			Collider skin = hill != null && hill.Skin != null ? hill.Skin.GetComponent<Collider>() : null;
			if (plug == null || skin == null) return -1;
			int outside = 0; bool any = false, backs = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
				foreach (string name in new[] { Name, CaveTool.PlugName + "Lid" })
				{
					Transform t = plug.Find(name);
					MeshFilter mf = t != null && t.gameObject.activeInHierarchy ? t.GetComponent<MeshFilter>() : null;
					if (mf == null || mf.sharedMesh == null) continue;
					any = true;
					Vector3[] v = mf.sharedMesh.vertices; int[] tri = mf.sharedMesh.triangles;
					var seen = new HashSet<Vector3>();
					for (int i = 0; i + 2 < tri.Length; i += 3)
						foreach (Vector3 p in new[] { v[tri[i]], v[tri[i + 1]], v[tri[i + 2]], (v[tri[i]] + v[tri[i + 1]] + v[tri[i + 2]]) / 3f })
						{
							// (round the arch the wall itself stands out of the hill, and the lining's rim is in it)
							if (CaveTool.WayInQ(p.x, p.y) < 1.15f || !seen.Add(p)) continue;
							looks++;
							Vector3 at = t.TransformPoint(p);
							if (!OutOfHill(skin, plug, at) || !OutOfHill(skin, plug, at - (plug.forward + plug.up) * 0.05f)) continue;
							outside++; worst = at;
						}
				}
			}
			finally { Physics.queriesHitBackfaces = backs; }
			return any ? outside : -1;
		}

		static void Put(GameObject den, Transform plug, MeshRenderer wall, bool[] made)
		{
			Func<int, int, bool> cell = (i, k) => i >= 0 && k >= 0 && i < NX && k < NY && need[i, k] && made[PartOf(X0 + (i + 0.5f) * Cell)];
			var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>(); var solid = new List<int>();
			var corner = new Dictionary<int, int>();
			Func<int, int, Vector2> flat = (ci, ck) =>
			{
				Vector2 p = new Vector2(X0 + ci * Cell, Y0 + ck * Cell), mid = CaveTool.WayInMiddle;
				float q = CaveTool.WayInQ(p.x, p.y);
				return q >= Edge ? p : mid + (p - mid) * (Edge / Mathf.Max(0.01f, q)); // (on the arch's edge)
			};
			Func<int, int, int> at = (ci, ck) =>
			{
				int n, key = ci * 100 + ck;
				if (corner.TryGetValue(key, out n)) return n;
				Vector2 p = flat(ci, ck);
				const float e = 0.25f;
				corner[key] = n = verts.Count;
				verts.Add(new Vector3(p.x, p.y, Plane(p.x, p.y)));
				float fx = (Plane(p.x + e, p.y) - Plane(p.x - e, p.y)) / (2f * e), fy = (Plane(p.x, p.y + e) - Plane(p.x, p.y - e)) / (2f * e);
				norms.Add((CaveTool.WayInQ(p.x, p.y) < Edge + 0.15f ? new Vector3(0f, 0f, -1f) : new Vector3(fx, fy, -1f)).normalized);
				return n;
			};
			Func<int, int, bool> inArch = (ci, ck) => CaveTool.WayInQ(X0 + ci * Cell, Y0 + ck * Cell) < Edge;
			for (int i = 0; i < NX; i++)
				for (int k = 0; k < NY; k++)
				{
					if (!cell(i, k) || inArch(i, k) && inArch(i + 1, k) && inArch(i, k + 1) && inArch(i + 1, k + 1)) continue;
					tris.AddRange(new[] { at(i, k), at(i + 1, k + 1), at(i + 1, k), at(i, k), at(i, k + 1), at(i + 1, k + 1) });
				}
			if (tris.Count == 0) return;
			solid.AddRange(tris);
			// (where it ends beside a part left open: back to the den's wall, no gap behind its edge - and no farther than the hill's skin where that
			// comes first: over the arch the wall is cut away there, and this stood out of the hill as a spike, Beacon Saddle 2027-01-02)
			CaveMountain over = den.GetComponentInParent<CaveMountain>();
			Collider skin = over != null && over.Skin != null ? over.Skin.GetComponent<Collider>() : null;
			var shell = den.GetComponentsInChildren<Collider>(true).Where(c => c.enabled && !c.isTrigger).ToList();
			float scale = Mathf.Max(0.1f, plug.lossyScale.x);
			Terrain land = over != null ? (over.transform.parent ?? over.transform).GetComponentInChildren<Terrain>() : null;
			int cut = 0;
			Func<Vector2, float> end = p =>
			{
				float start = Plane(p.x, p.y), to = CaveTool.WallPlane + CaveTool.WallDepth(p.x, p.y) + 0.05f;
				RaycastHit h;
				if (skin == null) return to;
				Vector3 at0 = plug.TransformPoint(new Vector3(p.x, p.y, start)), dir = plug.TransformDirection(Vector3.forward).normalized;
				if (OutOfHill(skin, plug, at0)) { cut++; return start; }
				bool hillAhead = skin.Raycast(new Ray(at0, dir), out h, 40f * scale);
				if (hillAhead && start + h.distance / scale - 0.05f < to) { cut++; return Mathf.Max(start, start + h.distance / scale - 0.05f); }
				// (no wall and no hill out there at all, nor the ground over it: nothing to end at)
				if (!hillAhead && !(land != null && land.transform.position.y + land.SampleHeight(at0) > at0.y) && !shell.Any(c => c.Raycast(new Ray(at0, dir), out h, 40f * scale))) { cut++; return start; }
				return to;
			};
			bool backs = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
			for (int i = 0; i < NX; i++)
				for (int k = 0; k < NY; k++)
					for (int s = -1; s <= 1; s += 2)
					{
						if (!cell(i, k) || i + s < 0 || i + s >= NX || !need[i + s, k] || cell(i + s, k)) continue;
						int ci = s < 0 ? i : i + 1;
						Vector2 a = flat(ci, k), b = flat(ci, k + 1);
						if ((b - a).sqrMagnitude < 1e-4f) continue;
						// (in short steps: the hill's skin slopes)
						for (int step = 0; step < 4; step++)
						{
							int n = verts.Count;
							foreach (Vector2 p in new[] { Vector2.Lerp(a, b, step / 4f), Vector2.Lerp(a, b, (step + 1) / 4f) })
							{
								verts.Add(new Vector3(p.x, p.y, Plane(p.x, p.y))); verts.Add(new Vector3(p.x, p.y, end(p)));
								norms.Add(new Vector3(s, 0f, 0f)); norms.Add(new Vector3(s, 0f, 0f));
							}
							if (verts[n + 1].z - verts[n].z < 0.01f && verts[n + 3].z - verts[n + 2].z < 0.01f) continue;
							int[] one = s > 0 ? new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 } : new[] { n, n + 1, n + 2, n + 1, n + 3, n + 2 };
							tris.AddRange(one); solid.AddRange(one);
						}
					}
			}
			finally { Physics.queriesHitBackfaces = backs; }
			if (cut > 0) Debug.Log("[CUSTOM ISLANDS] Den's corners " + den.name + ": " + cut + " place(s) of its side edge ended at the hill's skin");
			NetTangents.TurnFronts(verts, norms, tris);
			// (drawn from both sides; met from the room's side)
			int ahead = verts.Count, faces = tris.Count;
			for (int v = 0; v < ahead; v++) { verts.Add(verts[v]); norms.Add(-norms[v]); }
			for (int f = 0; f + 2 < faces; f += 3) { tris.Add(tris[f] + ahead); tris.Add(tris[f + 2] + ahead); tris.Add(tris[f + 1] + ahead); }
			var uvs = verts.Select(v => new Vector2(v.x + v.z - Flat, v.y) / 14f).ToList(); // (as the den's wall; by the depth too: its side edges were smeared)
			var mesh = new Mesh { name = Name };
			mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); mesh.SetTangents(NetTangents.Of(verts, norms, uvs, tris)); mesh.RecalculateBounds();
			var hard = new Mesh { name = Name + " collider" };
			hard.SetVertices(verts); hard.SetTriangles(tris.Take(faces).ToList(), 0); hard.RecalculateBounds();
			var go = new GameObject(Name) { layer = plug.gameObject.layer };
			go.transform.SetParent(plug, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer r = go.AddComponent<MeshRenderer>();
			r.sharedMaterial = wall.sharedMaterial;
			r.shadowCastingMode = ShadowCastingMode.Off;
			r.receiveShadows = wall.receiveShadows; r.lightProbeUsage = wall.lightProbeUsage; r.reflectionProbeUsage = wall.reflectionProbeUsage;
			var block = new MaterialPropertyBlock();
			wall.GetPropertyBlock(block);
			r.SetPropertyBlock(block);
			go.AddComponent<MeshCollider>().sharedMesh = hard;
			// (and no animal's way through it: their ground may have been laid before it)
			for (int part = 0; part <= 2; part += 2)
			{
				if (!made[part]) continue;
				var keep = new GameObject(Name + "Keep") { layer = go.layer };
				keep.transform.SetParent(go.transform, false);
				float inner = CaveTool.WayInHalf.x + 0.9f, outer = 9f, side = part == 0 ? -1f : 1f;
				NavMeshObstacle block2 = keep.AddComponent<NavMeshObstacle>();
				block2.shape = NavMeshObstacleShape.Box;
				block2.center = new Vector3(CaveTool.WayInMiddle.x + side * (inner + outer) * 0.5f, CaveTool.WayInMiddle.y, Flat + 0.1f);
				block2.size = new Vector3(outer - inner, 12f, 0.6f); // (across the lining only: outside, the ground by the arch stays theirs)
				block2.carving = true;
			}
			there.RemoveAll(g => g == null);
			there.Add(go);
			CaveLit.Mark(den);
		}
	}
}
