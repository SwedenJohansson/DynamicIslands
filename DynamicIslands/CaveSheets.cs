using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The ground drawn again over what CaveGround.TakeSheets took out of a cave's rooms, in the ground's own look where it is flat
	/// (2027-01-02). It is a part of the hill, and Raft's rock draws sand on all that looks up: beside the arches it lay as
	/// sand-coloured squares in the grass. This is a thin sheet of its own 2 cm over those squares, baked as a dug tunnel's top is; the hill's
	/// squares stay under it (their collider, their underside, and the look until the bake is there or if it fails). Steep ones stay rock.
	/// </summary>
	public class CaveSheets : MonoBehaviour
	{
		public const string Name = CaveMountain.SkinName + "Ground";
		const float Over = 0.02f, Flat = 0.7f, Sea = -0.5f;
		/// <summary>Tests (CISeamless sheets off|on): not made for the hills built from now on.</summary>
		public static bool On = true;
		[NonSerialized] Material look;
		[NonSerialized] Mesh mesh;

		void OnDestroy()
		{
			if (look != null) DigTunnel.DropBaked(look);
			if (mesh != null) Destroy(mesh);
		}

		public delegate IEnumerator Cutter(List<Vector3> v, List<Vector3> n, List<Vector2> u, List<int> tris, Vector3 origin, Func<bool> over, Action<int> done);

		/// <summary>The sheets of an island whose hill is built again: taken away.</summary>
		public static void Clear(Transform island)
		{
			Transform ground = island.parent != null ? island.parent : island;
			foreach (CaveSheets s in ground.GetComponentsInChildren<CaveSheets>(true)) DestroyImmediate(s.gameObject);
		}

		/// <summary>Lays them: squares = four corners each, as TakeSheets gave them; one mesh for each cave piece, the nearest.</summary>
		public static IEnumerator Steps(Transform island, List<Transform> caves, List<Vector3> squares, Cutter cut, Func<bool> over)
		{
			if (!On || squares.Count == 0) yield break;
			Transform ground = island.parent != null ? island.parent : island;
			Terrain[] lands = ground.GetComponentsInChildren<Terrain>();
			Transform[] near = caves.Where(c => c != null).ToArray();
			if (near.Length == 0) yield break;
			var of = new Dictionary<KeyValuePair<Transform, Terrain>, List<Vector3>>();
			for (int s = 0; s + 3 < squares.Count; s += 4)
			{
				if (s % 256 == 0 && over()) yield return null;
				Vector3 mid = (squares[s] + squares[s + 1] + squares[s + 2] + squares[s + 3]) * 0.25f;
				if (mid.y < Sea) continue; // (under the sea the hill's rock: CaveGround.Skirt)
				Terrain land = lands.FirstOrDefault(l => l != null && Holds(l, mid));
				if (land == null || NormalAt(land, mid).y < Flat) continue;
				Transform cave = null; float best = float.MaxValue;
				foreach (Transform c in near)
				{
					if (c == null) continue;
					Vector3 d = c.position - mid; d.y = 0f;
					if (d.sqrMagnitude < best) { best = d.sqrMagnitude; cave = c; }
				}
				if (cave == null || InArch(cave, mid)) continue;
				var key = new KeyValuePair<Transform, Terrain>(cave, land);
				List<Vector3> list;
				if (!of.TryGetValue(key, out list)) of[key] = list = new List<Vector3>();
				for (int k = 0; k < 4; k++) list.Add(squares[s + k]);
			}
			foreach (var kv in of)
			{
				Transform cave = kv.Key.Key; Terrain land = kv.Key.Value;
				if (cave == null || land == null) continue;
				var watch = System.Diagnostics.Stopwatch.StartNew();
				Vector3 origin = cave.position, lo = land.transform.position, size = land.terrainData.size;
				var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
				for (int s = 0; s + 3 < kv.Value.Count; s += 4)
				{
					int b = v.Count;
					for (int k = 0; k < 4; k++)
					{
						Vector3 p = kv.Value[s + k];
						v.Add(p + Vector3.up * Over - origin); n.Add(NormalAt(land, p));
						u.Add(new Vector2((p.x - lo.x) / size.x, (p.z - lo.z) / size.z));
					}
					t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
				}
				double spent = watch.Elapsed.TotalMilliseconds;
				if (over()) yield return null;
				// (not in a dug passage's way, as the hill)
				IEnumerator e = cut(v, n, u, t, origin, over, x => { });
				while (true)
				{
					watch.Restart();
					bool more = e.MoveNext();
					spent += watch.Elapsed.TotalMilliseconds;
					if (!more) break;
					yield return null;
				}
				if (land == null || cave == null || t.Count == 0) continue;
				watch.Restart();
				NetTangents.TurnFronts(v, n, t);
				var go = new GameObject(Name) { layer = land.gameObject.layer };
				go.transform.position = origin;
				go.transform.SetParent(land.transform, true);
				var net = new Mesh { name = Name };
				if (v.Count > 65000) net.indexFormat = IndexFormat.UInt32;
				net.SetVertices(v); net.SetNormals(n); net.SetUVs(0, u); net.SetTriangles(t, 0);
				net.SetTangents(NetTangents.Of(v, n, u, t)); net.RecalculateBounds();
				go.AddComponent<MeshFilter>().sharedMesh = net;
				MeshRenderer mr = go.AddComponent<MeshRenderer>();
				mr.enabled = false; // (until its look is baked)
				mr.shadowCastingMode = ShadowCastingMode.Off;
				CaveSheets own = go.AddComponent<CaveSheets>();
				own.mesh = net;
				float u0 = u.Min(q => q.x), u1 = u.Max(q => q.x), v0 = u.Min(q => q.y), v1 = u.Max(q => q.y), asked = Time.realtimeSinceStartup;
				int faces = t.Count / 3; string name = cave.name + " at (" + origin.x.ToString("F0") + ", " + origin.z.ToString("F0") + ")";
				spent += watch.Elapsed.TotalMilliseconds;
				DigTunnel.BakeLater(own, land, Rect.MinMaxRect(u0, v0, Mathf.Max(u1, u0 + 1e-4f), Mathf.Max(v1, v0 + 1e-4f)), true, b =>
				{
					if (own == null || mr == null) { if (b != null) b.DropTextures(); return; }
					var w = System.Diagnostics.Stopwatch.StartNew();
					if (b != null && DigTunnel.Finish(b, ref own.look) != null)
					{
						mr.sharedMaterial = own.look;
						DigTunnel.LayTop(mr, own.look, 0);
						mr.enabled = true;
					}
					Debug.Log("[CUSTOM ISLANDS] Ground over " + name + "'s rock: " + faces + " flat faces " + (mr.enabled ? "in the ground's own look" : "left as the hill's rock, no look baked") + ", " + spent.ToString("0.0") + " ms to lay, "
						+ w.Elapsed.TotalMilliseconds.ToString("0.0") + " ms to dress, there " + (Time.realtimeSinceStartup - asked).ToString("0.0") + " s later");
				});
				if (over()) yield return null;
			}
		}

		static bool Holds(Terrain l, Vector3 p)
		{
			Vector3 lo = l.transform.position, s = l.terrainData.size;
			return p.x >= lo.x && p.z >= lo.z && p.x <= lo.x + s.x && p.z <= lo.z + s.z && Mathf.Abs(l.SampleHeight(p) + lo.y - p.y) < 0.5f;
		}

		static Vector3 NormalAt(Terrain l, Vector3 p)
		{
			Vector3 lo = l.transform.position, s = l.terrainData.size;
			return l.terrainData.GetInterpolatedNormal((p.x - lo.x) / s.x, (p.z - lo.z) / s.z);
		}

		/// <summary>In a den's way in: the hill is trimmed there along the arch (CaveMouthCover), this would stand out past it.</summary>
		static bool InArch(Transform cave, Vector3 p)
		{
			if (cave.name != CaveTool.Room) return false;
			Vector3 q = cave.InverseTransformPoint(p) * (cave.lossyScale.x / Mathf.Max(0.1f, CaveMountain.OverMeasured(cave, CaveTool.Room).x));
			return Mathf.Abs(q.z - CaveTool.WallPlane) < 4f && CaveTool.WayInQ(q.x, q.y) < 1.1f;
		}
	}
}
