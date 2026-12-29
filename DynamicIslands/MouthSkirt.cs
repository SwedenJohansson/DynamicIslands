using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// 12-26: the ground is cut over a dug tunnel's mouth in whole cells, and the mouth's own mesh (DigTunnel's rim) lies in the
	/// cut. On a steep wall the rim runs up to a few hand's widths under the ground at the cut's edge, and the slit between the
	/// two showed the inside of the hill: thin black cracks up the wall beside the mouth (The Final Square's red arch). A skirt
	/// in the ground's own look hangs from the ground's edge down to the rim, only where there is such a slit; not at the
	/// opening itself. Made with the world's cut (DigTunnel.Cut), one per tunnel, without a collider.
	/// </summary>
	internal class MouthSkirt : MonoBehaviour
	{
		public const string SkirtName = "DigSkirt";
		/// <summary>Points along one cell's edge; the smallest slit closed; how far down the rim / the passage's floor is looked for (m).</summary>
		const int Steps = 6;
		const float Least = 0.015f, MostRim = 2.5f, MostFloor = 0.6f, Tuck = 0.06f;

		MeshRenderer own, rock;
		Mesh mesh;
		float next;
		MaterialPropertyBlock block;

		/// <summary>Tests: the edge points looked at, those with a slit under them, the widest one and where.</summary>
		[NonSerialized] public int Points, Slits, Slopes;
		[NonSerialized] public float Widest;
		[NonSerialized] public Vector3 WidestAt;
		/// <summary>Tests: the skirts not drawn (the picture before).</summary>
		public static bool Hidden;

		struct Edge { public Vector3 A, B; public Vector2 In; }
		class Spot { public Vector3 P; public float Depth = -1f; public DigTunnel Of; public Vector3? Foot; }

		/// <summary>The slope from the ground's edge down to the rim beside it: this many times as wide as the edge stands over the rim, up to
		/// SlopeMost m. (12-26: the edge, a step of a few cm to 0.3 m, threw a shadow on the rim - a thin black line of 2-3 m beside the
		/// mouths, read as a crack.)</summary>
		const float SlopeWide = 3.5f, SlopeLeast = 0.15f, SlopeMost = 1.5f;

		/// <summary>The skirts of the tunnels on one ground, after its cells were cut.</summary>
		public static void Hang(Terrain land, HashSet<Vector2Int> cut, Transform objects)
		{
			Hang(land, cut, objects.GetComponentsInChildren<DigTunnel>(true).Where(t => t.PointCount > 0 && t.Land() == land).ToList());
		}

		/// <summary>The same for the editor's cut (DigTunnel.EditorNow).</summary>
		public static void Hang(Terrain land, HashSet<Vector2Int> cut, List<DigTunnel> tunnels)
		{
			try { MouthSkirtWatch.Keep(land, cut, tunnels); HangNow(land, cut, tunnels); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Dug tunnels' mouth skirts: " + e.Message); }
		}

		internal static void HangNow(Terrain land, HashSet<Vector2Int> cut, List<DigTunnel> tunnels)
		{
			foreach (DigTunnel t in tunnels)
			{
				Transform old = t.transform.Find(SkirtName);
				if (old != null) { old.name = "gone"; Destroy(old.gameObject); }
			}
			if (land == null || cut.Count == 0 || CaveTry.F("skirt", 1f) <= 0f) return;
			TerrainData td = land.terrainData;
			int cells = td.holesResolution;
			Vector3 lo = land.transform.position, size = td.size;
			float cw = size.x / cells, ch = size.z / cells;
			var edges = new List<Edge>();
			// (only where the ground goes on beside the cut: a cell cut for a cave next to it has no edge to hang a skirt from)
			RectInt near = Round(cut, cells);
			bool[,] solid = td.GetHoles(near.x, near.y, near.width, near.height);
			Func<int, int, bool> gone = (x, z) => cut.Contains(new Vector2Int(x, z)) || !near.Contains(new Vector2Int(x, z)) || !solid[z - near.y, x - near.x];
			foreach (Vector2Int q in cut)
			{
				float x0 = lo.x + q.x * cw, z0 = lo.z + q.y * ch;
				if (!gone(q.x - 1, q.y)) edges.Add(new Edge { A = new Vector3(x0, 0f, z0), B = new Vector3(x0, 0f, z0 + ch), In = new Vector2(1f, 0f) });
				if (!gone(q.x + 1, q.y)) edges.Add(new Edge { A = new Vector3(x0 + cw, 0f, z0), B = new Vector3(x0 + cw, 0f, z0 + ch), In = new Vector2(-1f, 0f) });
				if (!gone(q.x, q.y - 1)) edges.Add(new Edge { A = new Vector3(x0, 0f, z0), B = new Vector3(x0 + cw, 0f, z0), In = new Vector2(0f, 1f) });
				if (!gone(q.x, q.y + 1)) edges.Add(new Edge { A = new Vector3(x0, 0f, z0 + ch), B = new Vector3(x0 + cw, 0f, z0 + ch), In = new Vector2(0f, -1f) });
			}
			// (the points along them, on the ground; a bin of 1 m each, for the tunnels' faces to find those they lie under)
			var spots = new Spot[edges.Count * (Steps + 1)];
			var bins = new Dictionary<Vector2Int, List<Spot>>();
			for (int e = 0; e < edges.Count; e++)
				for (int s = 0; s <= Steps; s++)
				{
					Vector3 p = Vector3.Lerp(edges[e].A, edges[e].B, s / (float)Steps);
					p.y = land.SampleHeight(p) + lo.y;
					var spot = new Spot { P = p };
					spots[e * (Steps + 1) + s] = spot;
					var key = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
					List<Spot> l;
					if (!bins.TryGetValue(key, out l)) bins[key] = l = new List<Spot>();
					l.Add(spot);
				}
			foreach (DigTunnel t in tunnels) Under(t, bins);
			foreach (Spot s in spots) if (s.Depth > Deep && OverOpening(s)) { s.Depth = -1f; s.Of = null; }
			Feet(land, edges, spots, tunnels);
			foreach (DigTunnel t in tunnels) Make(t, land, edges, spots);
			int slits = spots.Count(q => q.Depth > Least);
			if (slits > 0) Debug.Log("[CUSTOM ISLANDS] Dug tunnels' mouths: " + slits + " of " + spots.Length + " points along the cut's edge with a slit under them, closed; the widest " + spots.Max(q => q.Depth).ToString("F2") + " m");
		}

		/// <summary>A slit deeper than this is looked at for open air (m).</summary>
		const float Deep = 0.3f;

		/// <summary>Open passage between the ground's edge and the face found under it: that face is the mouth's own floor, not the rim
		/// beside the edge.</summary>
		static bool OverOpening(Spot s) { return Crosses(s.P, s.P + Vector3.down * s.Depth); }

		/// <summary>The straight line from one place to another goes through open passage. (12-27: at a tunnel begun 1.4 m outside a steep
		/// hill the slope from the edge over the mouth found its foot on the rim at the mouth's floor, 3 m lower: a spike of ground
		/// right across the opening.)</summary>
		static bool Crosses(Vector3 a, Vector3 b)
		{
			float far = (b - a).magnitude;
			for (float on = 0.15f; on < far - 0.1f; on += 0.15f)
				if (DigTunnel.PassageDistance(Vector3.Lerp(a, b, on / far)) < -0.12f) return true;
			return false;
		}

		/// <summary>The cut's cells and one more round them, within the ground's own.</summary>
		static RectInt Round(HashSet<Vector2Int> cut, int cells)
		{
			int x0 = Mathf.Max(0, cut.Min(q => q.x) - 1), z0 = Mathf.Max(0, cut.Min(q => q.y) - 1);
			return new RectInt(x0, z0, Mathf.Min(cells - 1, cut.Max(q => q.x) + 1) - x0 + 1, Mathf.Min(cells - 1, cut.Max(q => q.y) + 1) - z0 + 1);
		}

		/// <summary>What the skirts hang from, as one number: the ground's height and holes at the cut and the tunnels' rock.</summary>
		internal static int Look(Terrain land, HashSet<Vector2Int> cut, List<DigTunnel> tunnels)
		{
			TerrainData td = land.terrainData;
			RectInt near = Round(cut, td.holesResolution);
			bool[,] solid = td.GetHoles(near.x, near.y, near.width, near.height);
			float[,] h = td.GetHeights(near.x, near.y, Mathf.Min(near.width + 1, td.heightmapResolution - near.x), Mathf.Min(near.height + 1, td.heightmapResolution - near.y));
			int sum = 17;
			unchecked
			{
				foreach (bool q in solid) sum = sum * 31 + (q ? 1 : 0);
				foreach (float q in h) sum = sum * 31 + Mathf.RoundToInt(q * 65535f);
				foreach (DigTunnel t in tunnels)
				{
					Transform rock = t != null ? t.transform.Find(DigTunnel.RockName) : null;
					MeshFilter mf = rock != null ? rock.GetComponent<MeshFilter>() : null;
					if (mf != null && mf.sharedMesh != null) sum = (sum * 31 + mf.sharedMesh.GetInstanceID()) * 31 + mf.sharedMesh.vertexCount;
				}
			}
			return sum;
		}

		/// <summary>Where the slope from each edge point over a slit meets the rim: into the cut (the way the edges round it face, so the
		/// slopes of a stepped edge close up), at the widest of three widths with the rim under its foot and its middle; none where the
		/// opening itself is there.</summary>
		static void Feet(Terrain land, List<Edge> edges, Spot[] spots, List<DigTunnel> tunnels)
		{
			const float Round = 1.6f;
			float[] widths = { 1f, 0.6f, 0.3f };
			var bins = new Dictionary<Vector2Int, List<Spot>>();
			var tried = new List<KeyValuePair<Spot, Spot[]>>();
			float ground = land.transform.position.y;
			Func<Vector3, Spot> look = at =>
			{
				at.y = land.SampleHeight(at) + ground;
				var o = new Spot { P = at };
				var key = new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
				List<Spot> l;
				if (!bins.TryGetValue(key, out l)) bins[key] = l = new List<Spot>();
				l.Add(o);
				return o;
			};
			for (int i = 0; i < spots.Length; i++)
			{
				Spot s = spots[i];
				if (s.Of == null) continue;
				if (s.Depth <= Least) { s.Foot = s.P; continue; }
				Vector2 own = edges[i / (Steps + 1)].In, into = Vector2.zero;
				foreach (Edge e in edges)
				{
					float far = new Vector2((e.A.x + e.B.x) * 0.5f - s.P.x, (e.A.z + e.B.z) * 0.5f - s.P.z).magnitude;
					if (far < Round) into += e.In * (1f - far / Round);
				}
				into = into.sqrMagnitude > 1e-4f ? into.normalized : own;
				if (Vector2.Dot(into, own) < 0.2f) into = own;
				float wide = Mathf.Clamp(s.Depth * SlopeWide, SlopeLeast, SlopeMost);
				var o = new Spot[widths.Length * 2];
				for (int w = 0; w < widths.Length; w++)
				{
					Vector3 step = new Vector3(into.x, 0f, into.y) * (wide * widths[w]);
					o[w * 2] = look(s.P + step); o[w * 2 + 1] = look(s.P + step * 0.5f);
				}
				tried.Add(new KeyValuePair<Spot, Spot[]>(s, o));
			}
			if (tried.Count == 0) return;
			foreach (DigTunnel t in tunnels) Under(t, bins, 1);
			foreach (KeyValuePair<Spot, Spot[]> q in tried)
				for (int w = 0; w < widths.Length && q.Key.Foot == null; w++)
				{
					if (q.Value[w * 2].Depth < 0f || q.Value[w * 2 + 1].Depth < 0f) continue;
					Vector3 foot = q.Value[w * 2].P + Vector3.down * (q.Value[w * 2].Depth + Tuck);
					if (!Crosses(q.Key.P, foot)) q.Key.Foot = foot;
				}
		}

		/// <summary>The highest face of the tunnel (from this part of it on) turned up under each point: how far down it lies (0: at the
		/// ground or over it).</summary>
		static void Under(DigTunnel t, Dictionary<Vector2Int, List<Spot>> bins, int from = 0)
		{
			Transform rock = t.transform.Find(DigTunnel.RockName);
			MeshFilter mf = rock != null ? rock.GetComponent<MeshFilter>() : null;
			Mesh m = mf != null ? mf.sharedMesh : null;
			if (m == null) return;
			Vector3[] v = m.vertices;
			for (int i = 0; i < v.Length; i++) v[i] = rock.TransformPoint(v[i]);
			for (int part = from; part < m.subMeshCount; part++)
			{
				float most = part == 0 ? MostFloor : MostRim;
				int[] tri = m.GetTriangles(part);
				for (int i = 0; i < tri.Length; i += 3)
				{
					Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
					// (turned up: its plan runs clockwise seen from above)
					float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
					if (area > -1e-6f) continue;
					int bx0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), bx1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
					int bz0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z))), bz1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)));
					for (int bx = bx0; bx <= bx1; bx++)
						for (int bz = bz0; bz <= bz1; bz++)
						{
							List<Spot> l;
							if (!bins.TryGetValue(new Vector2Int(bx, bz), out l)) continue;
							foreach (Spot s in l)
							{
								float wb = ((s.P.x - a.x) * (c.z - a.z) - (c.x - a.x) * (s.P.z - a.z)) / area;
								float wc = ((b.x - a.x) * (s.P.z - a.z) - (s.P.x - a.x) * (b.z - a.z)) / area;
								if (wb < -1e-4f || wc < -1e-4f || wb + wc > 1.0001f) continue;
								float y = a.y + wb * (b.y - a.y) + wc * (c.y - a.y), down = Mathf.Max(0f, s.P.y - y);
								// (a face well over the ground here is another storey's, not this edge's rim)
								if (y > s.P.y + 1.5f || down > most) continue;
								if (s.Depth < 0f || down < s.Depth) { s.Depth = down; s.Of = t; }
							}
						}
				}
			}
		}

		static void Make(DigTunnel t, Terrain land, List<Edge> edges, Spot[] spots)
		{
			var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tans = new List<Vector4>(); var tris = new List<int>();
			Vector3 lo = land.transform.position, size = land.terrainData.size;
			int points = 0, slits = 0, slopes = 0; float widest = 0f; Vector3 at = Vector3.zero;
			Transform root = t.transform;
			for (int e = 0; e < edges.Count; e++)
			{
				int first = e * (Steps + 1);
				for (int s = 0; s <= Steps; s++)
				{
					Spot p = spots[first + s];
					if (p.Of != t) continue;
					points++;
					if (p.Depth > Least) slits++;
					if (p.Depth > widest) { widest = p.Depth; at = p.P; }
				}
				for (int s = 0; s < Steps; s++)
				{
					Spot p = spots[first + s], q = spots[first + s + 1];
					// (one end over the opening: the slit runs out there, closed by the other end's depth)
					DigTunnel of = p.Of ?? q.Of;
					if (of != t || p.Depth <= Least && q.Depth <= Least) continue;
					float dp = Hanging(p), dq = Hanging(q);
					int k = verts.Count;
					foreach (Spot o in new[] { p, q })
					{
						float d = o == p ? dp : dq;
						Vector3 n = land.terrainData.GetInterpolatedNormal((o.P.x - lo.x) / size.x, (o.P.z - lo.z) / size.z);
						// (the ground's picture runs on over the skirt: its foot takes what lies as far into the cut as it hangs down)
						float into = Mathf.Min(d, 0.8f);
						for (int f = 0; f < 2; f++)
						{
							verts.Add(root.InverseTransformPoint(o.P + Vector3.down * (f * d)));
							norms.Add(root.InverseTransformDirection(n));
							uvs.Add(new Vector2((o.P.x + f * into * edges[e].In.x - lo.x) / size.x, (o.P.z + f * into * edges[e].In.y - lo.z) / size.z));
							tans.Add(new Vector4(1f, 0f, 0f, -1f));
						}
					}
					// (seen from both sides)
					tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3, k, k + 1, k + 2, k + 1, k + 3, k + 2 });
					if (p.Foot == null || q.Foot == null || CaveTry.F("skirtslope", 1f) <= 0f) continue;
					if (Crosses((p.P + q.P) * 0.5f, (p.Foot.Value + q.Foot.Value) * 0.5f)) continue;
					// (and the slope over the step, lit as the ground it goes on from)
					k = verts.Count; slopes++;
					foreach (Spot o in new[] { p, q })
					{
						Vector3 n = land.terrainData.GetInterpolatedNormal((o.P.x - lo.x) / size.x, (o.P.z - lo.z) / size.z);
						foreach (Vector3 at0 in new[] { o.P, o.Foot.Value })
						{
							verts.Add(root.InverseTransformPoint(at0)); norms.Add(root.InverseTransformDirection(n));
							uvs.Add(new Vector2((at0.x - lo.x) / size.x, (at0.z - lo.z) / size.z)); tans.Add(new Vector4(1f, 0f, 0f, -1f));
						}
					}
					tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3, k, k + 1, k + 2, k + 1, k + 3, k + 2 });
				}
			}
			if (points == 0) return;
			var go = new GameObject(SkirtName);
			go.transform.SetParent(root, false);
			go.layer = IslandSpawner.TerrainLayer;
			MouthSkirt me = go.AddComponent<MouthSkirt>();
			t.Skirt = me;
			me.Points = points; me.Slits = slits; me.Slopes = slopes; me.Widest = widest; me.WidestAt = at;
			if (tris.Count == 0) return;
			me.mesh = new Mesh { name = SkirtName };
			me.mesh.SetVertices(verts); me.mesh.SetNormals(norms); me.mesh.SetUVs(0, uvs); me.mesh.SetTangents(tans); me.mesh.SetTriangles(tris, 0);
			me.mesh.RecalculateBounds();
			go.AddComponent<MeshFilter>().sharedMesh = me.mesh;
			me.own = go.AddComponent<MeshRenderer>();
			me.own.shadowCastingMode = ShadowCastingMode.Off;
			me.Dress();
		}

		static float Hanging(Spot s) { return s.Depth <= Least ? 0f : s.Depth + Tuck; }

		/// <summary>The rim top's material and what its renderer was given for it (its textures, its light): kept the same, as those are
		/// set again when the ground's paint or the texture limit changes.</summary>
		internal void Dress()
		{
			if (own == null) return;
			if (rock == null)
			{
				Transform r = transform.parent != null ? transform.parent.Find(DigTunnel.RockName) : null;
				rock = r != null ? r.GetComponent<MeshRenderer>() : null;
				if (rock == null) return;
			}
			Material[] mats = rock.sharedMaterials;
			bool top = mats.Length > 2 && mats[2] != null && !Hidden;
			if (own.enabled != top) own.enabled = top;
			if (!top) return;
			if (own.sharedMaterial != mats[2]) own.sharedMaterial = mats[2];
			if (block == null) block = new MaterialPropertyBlock();
			Light();
		}

		/// <summary>The rim top's light and textures, as they are this moment: its sky light is given to it by hand (DigTunnel.LightLinings),
		/// not taken from the world's, anew for each camera about to draw (it calls this then) - a slope with the last camera's stood out
		/// a shade paler.</summary>
		internal void Light()
		{
			if (own == null || !own.enabled || rock == null || block == null) return;
			if (own.lightProbeUsage != rock.lightProbeUsage) own.lightProbeUsage = rock.lightProbeUsage;
			if (own.reflectionProbeUsage != rock.reflectionProbeUsage) own.reflectionProbeUsage = rock.reflectionProbeUsage;
			if (own.receiveShadows != rock.receiveShadows) own.receiveShadows = rock.receiveShadows;
			rock.GetPropertyBlock(block, 2);
			own.SetPropertyBlock(block);
		}

		void Update()
		{
			if (own == null) return;
			if (Time.unscaledTime < next) return;
			next = Time.unscaledTime + 1f;
			Dress();
		}

		void OnDestroy() { if (mesh != null) Destroy(mesh); }
	}

	/// <summary>On a ground with skirts: hangs them again when the ground, its holes or the tunnels' rock changed after the cut. The caves on an
	/// island are fitted into the hill after the tunnels are cut (CaveTool lets the ground down round a den's frame, CaveGround takes sheets of
	/// it out of the caves' rooms), some of it seconds later.</summary>
	public class MouthSkirtWatch : MonoBehaviour
	{
		const float Often = 1f, Seldom = 10f, Busy = 60f;
		Terrain land; HashSet<Vector2Int> cut; List<DigTunnel> tunnels; int look; float next, quiet;
		/// <summary>Tests: how often skirts were hung again.</summary>
		public static int Again;

		public static void Keep(Terrain land, HashSet<Vector2Int> cut, List<DigTunnel> tunnels)
		{
			if (land == null) return;
			MouthSkirtWatch w = land.GetComponent<MouthSkirtWatch>();
			if (w == null) w = land.gameObject.AddComponent<MouthSkirtWatch>();
			w.land = land; w.cut = new HashSet<Vector2Int>(cut); w.tunnels = tunnels.ToList();
			w.look = cut.Count > 0 ? MouthSkirt.Look(land, w.cut, w.tunnels) : 0;
			w.next = Time.unscaledTime + Often; w.quiet = Time.unscaledTime + Busy;
		}

		void Update()
		{
			if (land == null || cut == null || cut.Count == 0 || Time.unscaledTime < next) return;
			next = Time.unscaledTime + (Time.unscaledTime < quiet ? Often : Seldom);
			try
			{
				tunnels.RemoveAll(t => t == null);
				int now = MouthSkirt.Look(land, cut, tunnels);
				if (now == look) return;
				look = now; quiet = Time.unscaledTime + Busy; Again++;
				MouthSkirt.HangNow(land, cut, tunnels);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Dug tunnels' mouth skirts (again): " + e.Message); cut = null; }
		}
	}
}
