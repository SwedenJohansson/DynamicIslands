using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using DynamicIslands.Editor;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// The recipe step "clearrooms [max=&lt;m&gt;]" (12-27, item 505: on 40 islands the ground came up through the floor of about 60
	/// rooms - grass over a radio house's floor, the basin's rim 1.6 m up in an office): under every room (an RT_Floor with
	/// another a storey over it) the ground that stands above its floor is let down to just under it. The ground grid is coarse
	/// (about 2 m), so the first metre or two outside the wall comes down with it, as little as it can; what stood on that ground goes down too, and
	/// what stood on the ground inside goes down to the floor. A room with more than max m (1.6) of ground in it is left as it
	/// is and named: it is built into a hill; a sunken room keeps its silt. Plants and rocks of the generator's or the scatter
	/// tool's inside a room, or with their leaves through its wall, are left out. Put the step after the last thing placed, before "save".
	/// </summary>
	public static partial class DevTests
	{
		const float RoomUnder = 0.12f;
		static readonly Regex RoomStray = new Regex(@"^(?!Placeable_|Pickup_Landmark_Loot|PlantationDoor|Flowerpot).*(Tree|Bush|Fern|Palm|Banana|Bamboo|Monstera|Grass|Flower|Boulder|Rock|Cactus|Reed)");
		static readonly Regex RoomLeaves = new Regex("Bush|Fern|Banana|Monstera|Grass|Flower|Reed");
		static readonly Regex RoomPart = new Regex(@"^(RT_(Floor|Wall|Fence|Pillar|Stair|Railing|Roof|Crossbeam)|Relay_(Floor|Wall|Roof|Trim|beam|support|stairs|wall)|Block_|Zone_|LandmarkLadder|ZiplinePath)");

		/// <summary>A floor piece with something over it, and its own rectangle (its top is its pivot).</summary>
		class Plate
		{
			public Transform T; public float X0, X1, Z0, Z1;
			/// <summary>How far a point is outside it, in metres along its sides (0 = over it).</summary>
			public float Outside(float x, float z)
			{
				Vector3 p = T.InverseTransformPoint(new Vector3(x, T.position.y, z)), s = T.lossyScale;
				return Mathf.Max(Mathf.Max(X0 - p.x, p.x - X1, 0f) * Mathf.Abs(s.x), Mathf.Max(Z0 - p.z, p.z - Z1, 0f) * Mathf.Abs(s.z));
			}
			/// <summary>Points over it, step m apart, edge m in from its sides.</summary>
			public IEnumerable<Vector3> Spots(float step = 0.7f, float edge = 0.25f)
			{
				// (its own measures before its scale: an RT_Floor is 3 x 3 m stretched to 6 x 9)
				float kx = Mathf.Abs(T.lossyScale.x), kz = Mathf.Abs(T.lossyScale.z), ix = edge / kx, iz = edge / kz;
				int nx = Mathf.Max(2, Mathf.CeilToInt((X1 - X0) * kx / step)), nz = Mathf.Max(2, Mathf.CeilToInt((Z1 - Z0) * kz / step));
				for (int i = 0; i <= nx; i++)
					for (int j = 0; j <= nz; j++) yield return T.TransformPoint(new Vector3(Mathf.Lerp(X0 + ix, X1 - ix, i / (float)nx), 0f, Mathf.Lerp(Z0 + iz, Z1 - iz, j / (float)nz)));
			}
			/// <summary>Its top's height there: a rope bridge's floors lean.</summary>
			public float HeightAt(float x, float z)
			{
				Vector3 n = T.up;
				return n.y > 0.99f ? T.position.y : T.position.y - (n.x * (x - T.position.x) + n.z * (z - T.position.z)) / n.y;
			}
			public Vector3 Centre { get { return T.TransformPoint(new Vector3((X0 + X1) / 2f, 0f, (Z0 + Z1) / 2f)); } }
		}

		/// <summary>The rooms' floors, by building: an RT_Floor with another a storey over it, a wooden floor with a roof or floor over
		/// it and a wall by it, a station house's deck with its roof and walls; floors at one height beside each other are one room.</summary>
		static List<List<Plate>> RoomPlates(IEnumerable<KeyValuePair<string, Transform>> objects)
		{
			List<KeyValuePair<string, Transform>> all = objects.Where(o => o.Key.StartsWith("RT_") || o.Key.StartsWith("Block_") || o.Key.StartsWith("Relay_")).ToList();
			Func<Transform, Vector2> flat = t => new Vector2(t.position.x, t.position.z);
			List<Transform> metal = all.Where(o => o.Key == "RT_Floor" && o.Value.up.y > 0.99f).Select(o => o.Value).ToList();
			List<Transform> walls = all.Where(o => o.Key.Contains("Wall")).Select(o => o.Value).ToList();
			List<Vector3> over = all.Where(o => o.Key.StartsWith("Block_Roof") || o.Key.StartsWith("Block_Floor")).Select(o => o.Value.position).ToList();
			var plates = new List<Plate>();
			foreach (Transform f in metal)
				if (metal.Any(o => o != f && (flat(o) - flat(f)).magnitude < 1f && o.position.y - f.position.y > 2f && o.position.y - f.position.y < 3.6f)) plates.Add(new Plate { T = f, X0 = -3.005f, X1 = 0f, Z0 = -3f, Z1 = 0f });
			foreach (KeyValuePair<string, Transform> kv in all)
			{
				if ((kv.Key != "Block_Floor_Wood" && kv.Key != "Block_Floor_Tier3") || kv.Value.up.y < 0.99f) continue;
				Vector3 p = kv.Value.position;
				var plate = new Plate { T = kv.Value, X0 = -0.75f, X1 = 0.75f, Z0 = -0.75f, Z1 = 0.75f };
				bool roof = over.Any(o => o.y - p.y > 1.7f && o.y - p.y < 4.6f && plate.Outside(o.x, o.z) < 1f) || metal.Any(o => o.position.y - p.y > 1.7f && o.position.y - p.y < 4.6f && new Plate { T = o, X0 = -3.005f, X1 = 0f, Z0 = -3f, Z1 = 0f }.Outside(p.x, p.z) <= 0f);
				if (roof && walls.Any(w => Mathf.Abs(w.position.y - p.y) < 1f && (flat(w) - new Vector2(p.x, p.z)).magnitude < 5f)) plates.Add(plate);
			}
			// (the red station houses, 12-28: Sundown Canyons had a hillside in its hotel; their deck is 3.489 m square before its scale)
			List<Vector3> relayRoofs = all.Where(o => o.Key == "Relay_Roof_Mid" || o.Key == "Relay_Roof_End").Select(o => o.Value.position).ToList();
			foreach (KeyValuePair<string, Transform> kv in all)
			{
				if (kv.Key != "Relay_Floor_deck" || kv.Value.up.y < 0.99f) continue;
				var plate = new Plate { T = kv.Value, X0 = -3.489f, X1 = 0f, Z0 = -3.489f, Z1 = 0f }; Vector3 c = plate.Centre;
				if (relayRoofs.Any(o => o.y - c.y > 2f && o.y - c.y < 7f && (new Vector2(o.x, o.z) - new Vector2(c.x, c.z)).magnitude < 6f)
					&& all.Any(w => w.Key.StartsWith("Relay_Wall") && Mathf.Abs(w.Value.position.y - c.y) < 1f && (flat(w.Value) - new Vector2(c.x, c.z)).magnitude < 5f)) plates.Add(plate);
			}
			var houses = new List<List<Plate>>();
			var free = new List<Plate>(plates);
			while (free.Count > 0)
			{
				var h = new List<Plate> { free[0] }; free.RemoveAt(0);
				for (int i = 0; i < h.Count; i++)
					if (h[i].X1 - h[i].X0 < 2f)
						for (int j = free.Count - 1; j >= 0; j--)
							if (free[j].X1 - free[j].X0 < 2f && Mathf.Abs(free[j].T.position.y - h[i].T.position.y) < 0.2f && (flat(free[j].T) - flat(h[i].T)).magnitude < 1.8f * Mathf.Max(1f, Mathf.Abs(h[i].T.lossyScale.x))) { h.Add(free[j]); free.RemoveAt(j); }
				houses.Add(h);
			}
			return houses;
		}

		/// <summary>The points of the ground grid under these floors go RoomUnder below them; the ones round them only as far as the
		/// ground between has to come down (all of them down at once left a ditch and a step by Whalebone Bay's house).</summary>
		static void LetDown(List<Plate> floors, float[,] after, HashSet<int> down, Vector3 tp, Vector3 size, int res)
		{
			float sx = size.x / (res - 1), sz = size.z / (res - 1);
			// (the lowest a point may go: RoomUnder below the nearest of the floors)
			var lowest = new Dictionary<int, float>();
			Func<int, int, float> want = (x, z) =>
			{
				float w; int id = z * res + x;
				if (lowest.TryGetValue(id, out w)) return w;
				float wx = tp.x + x * sx, wz = tp.z + z * sz, best = float.MaxValue; w = 0f;
				foreach (Plate f in floors) { float o = f.Outside(wx, wz); if (o < best - 0.001f) { best = o; w = Mathf.Min(f.HeightAt(wx, wz), f.T.position.y + 0.6f); } }
				return lowest[id] = (w - RoomUnder - tp.y) / size.y;
			};
			foreach (Plate f in floors)
			{
				int cx = Mathf.RoundToInt((f.T.position.x - tp.x) / sx), cz = Mathf.RoundToInt((f.T.position.z - tp.z) / sz), n = Mathf.CeilToInt(12f / Mathf.Min(sx, sz));
				for (int z = Mathf.Max(0, cz - n); z <= Mathf.Min(res - 1, cz + n); z++)
					for (int x = Mathf.Max(0, cx - n); x <= Mathf.Min(res - 1, cx + n); x++)
						if (f.Outside(tp.x + x * sx, tp.z + z * sz) <= 0f && after[z, x] > want(x, z)) { after[z, x] = want(x, z); down.Add(z * res + x); }
			}
			List<Vector3> spots = floors.SelectMany(f => f.Spots(0.3f, -0.05f)).ToList();
			for (int pass = 0; pass < 60; pass++)
			{
				bool more = false;
				foreach (Vector3 p in spots)
				{
					float gx = (p.x - tp.x) / sx, gz = (p.z - tp.z) / sz, edge = (p.y - 0.05f - tp.y) / size.y; int x = Mathf.Clamp((int)gx, 0, res - 2), z = Mathf.Clamp((int)gz, 0, res - 2);
					float u = gx - x, v = gz - z;
					// (a square of the ground is two triangles; whichever way it is cut, the ground must be under the floor)
					for (int cut = 0; cut < 2; cut++)
					{
						float[] w = cut == 0
							? (u >= v ? new[] { 1f - u, u - v, 0f, v } : new[] { 1f - v, 0f, v - u, u })
							: (u + v <= 1f ? new[] { 1f - u - v, u, v, 0f } : new[] { 0f, 1f - v, 1f - u, u + v - 1f });
						float h = 0f, free = 0f;
						for (int c = 0; c < 4; c++) { int px = x + (c & 1), pz = z + (c >> 1); h += w[c] * after[pz, px]; if (after[pz, px] > want(px, pz)) free += w[c] * w[c]; }
						if (h <= edge + 0.00001f || free < 0.00001f) continue;
						for (int c = 0; c < 4; c++)
						{
							int px = x + (c & 1), pz = z + (c >> 1); float low = want(px, pz);
							if (after[pz, px] <= low || w[c] <= 0f) continue;
							after[pz, px] = Mathf.Max(low, after[pz, px] - (h - edge) * w[c] / free); down.Add(pz * res + px); more = true;
						}
					}
				}
				if (!more) break;
			}
		}

		static readonly Regex CornerWall = new Regex(@"^RT_Wall(1|Door1|Door2|Window1|Window2|WindowBroken|WindowBroken1)$");

		/// <summary>The open corners of Raft's metal houses closed: an RT wall is hollow and has no end, so where two meet at a
		/// corner one looked in between them from outside - Raft's own towers have a slim RT_Pillar there. One is set at every
		/// corner without a pillar, as high as the wall, in its tint; walls with a behaviour or a name (a gate that slides, a
		/// wall a quest hides) are left alone. Runs in every recipe's "save" (Raft Row Bazaar, 2026-12-29).</summary>
		static void WallCorners()
		{
			GameObject rootGo = GameObject.Find("PlacedObjects");
			if (rootGo == null) return;
			var ends = new List<KeyValuePair<Vector3, EditorGameObject>>(); var pillars = new List<Vector3>();
			foreach (EditorGameObject o in PlacedEditorObjects())
			{
				if (o == null || !o.gameObject.activeInHierarchy) continue;
				string on = o.GameObjectName ?? "";
				if (on.Contains("Pillar")) { pillars.Add(o.transform.position); continue; }
				if (!CornerWall.IsMatch(on) || o.transform.localScale.y < 0.5f) continue;
				if (o.Props != null && o.Props.Any(kv => (kv.Key.StartsWith("beh.") || kv.Key.StartsWith("on.") || kv.Key == "obj.name") && !string.IsNullOrEmpty(kv.Value) && kv.Value != "0")) continue;
				ends.Add(new KeyValuePair<Vector3, EditorGameObject>(o.transform.position, o));
				ends.Add(new KeyValuePair<Vector3, EditorGameObject>(o.transform.TransformPoint(-3f, 0f, 0f), o));
			}
			int made = 0;
			for (int i = 0; i < ends.Count; i++)
				for (int j = i + 1; j < ends.Count; j++)
				{
					Transform a = ends[i].Value.transform, b = ends[j].Value.transform;
					Vector3 pa = ends[i].Key, pb = ends[j].Key;
					if (a == b || Mathf.Abs(pa.x - pb.x) > 0.25f || Mathf.Abs(pa.z - pb.z) > 0.25f || Mathf.Abs(pa.y - pb.y) > 0.3f) continue;
					if (Vector3.Angle(a.up, b.up) > 3f) continue;
					float turn = Vector3.Angle(a.right, b.right);
					if (turn < 30f || turn > 150f) continue;
					Vector3 at = (pa + pb) * 0.5f;
					if (pillars.Any(p => Mathf.Abs(p.x - at.x) < 0.35f && Mathf.Abs(p.z - at.z) < 0.35f && Mathf.Abs(p.y - at.y) < 1f)) continue;
					if (!ObjectLimit.Allow(1)) return;
					GameObject go = PlaceableCatalog.Spawn("RT_Pillar", rootGo.transform);
					if (go == null) return;
					EditorGameObject wall = ends[i].Value;
					go.transform.rotation = a.rotation * Quaternion.Inverse(PlacementOptions.PlacedTurn(wall.GameObjectName, Quaternion.identity, true)) * PlacementOptions.PlacedTurn("RT_Pillar", go.transform.rotation, true);
					go.transform.position = at;
					go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(1f, Mathf.Max(a.localScale.y, b.localScale.y), 1f));
					Collider own = go.GetComponent<Collider>();
					if (own != null) own.enabled = true;
					Dictionary<string, string> props = ObjectProps.Defaults("RT_Pillar", false);
					foreach (string k in new[] { ObjectProps.TintColor, ObjectProps.TintAmount, ObjectProps.Skin }) { string v; if (wall.Props != null && wall.Props.TryGetValue(k, out v)) props[k] = v; }
					EditorGameObject e = EditorGameObject.Attach(go, "RT_Pillar", props);
					ObjectProps.ApplyInEditor(go, e.Props);
					terraineditor.Standing.Add(e);
					recipePlaced.Add(go);
					CommandUndoRedo.UndoRedoManager.Insert(new ObjectVisibilityCommand(new[] { go }, true));
					pillars.Add(at); made++;
				}
			if (made > 0) Log("  " + made + " corner(s) of metal walls closed with a pillar");
		}

		static string ClearRooms(float most)
		{
			Terrain land = terraineditor.terrain;
			if (land == null || land.terrainData == null) return "clearrooms: no ground here";
			TerrainData td = land.terrainData;
			int res = td.heightmapResolution, ares = td.alphamapResolution;
			Vector3 tp = land.transform.position, size = td.size;
			float sx = size.x / (res - 1), sz = size.z / (res - 1);
			float[,] before = td.GetHeights(0, 0, res, res), after = (float[,])before.Clone();
			Func<float, float, float> landY = (x, z) => land.SampleHeight(new Vector3(x, 0f, z)) + tp.y;
			List<EditorGameObject> placed = PlacedEditorObjects();
			List<List<Plate>> houses = RoomPlates(placed.Where(o => o.gameObject.activeInHierarchy).Select(o => new KeyValuePair<string, Transform>(o.GameObjectName ?? "", o.transform)));
			var rooms = new List<Plate>();
			Vector3 corner = new Vector3(TopFrame.Origin.x, 0f, TopFrame.Origin.y);
			int points = 0, left = 0;
			// (what the generator and the scatter tool put there and grows or lies inside a room, or by its wall with its leaves
			// through it: a pine in The Last Kingdom's chapel, a banana leaf in Clockwork City's workshop - left out)
			var strays = new List<GameObject>(); var own = new List<GameObject>();
			foreach (EditorGameObject o in placed)
			{
				string on = o.GameObjectName ?? "";
				if (!RoomStray.IsMatch(on) || !o.gameObject.activeInHierarchy) continue;
				Vector3 p = o.transform.position;
				Renderer[] rs = o.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
				float high = rs.Length == 0 ? p.y + 1f : rs.Max(r => r.bounds.max.y), wide = rs.Length == 0 ? 0f : rs.Max(r => Mathf.Max(r.bounds.extents.x, r.bounds.extents.z));
				bool leaves = RoomLeaves.IsMatch(on);
				// (a trunk or a rock inside; a bush's leaves at any height of it; a tree's crown, its upper half)
				if (!houses.Any(h =>
				{
					float floor = h[0].T.position.y, far = h.Min(f => f.Outside(p.x, p.z));
					if (floor < tp.y + DynamicIslands.EditorWaterLevel - 1f) return false;
					if (far < 0.4f && high > floor + 0.05f && p.y < floor + 2.4f && p.y > floor - 1.5f) return true;
					float low = leaves ? p.y : (p.y + high) / 2f;
					return wide > 0.5f && high > floor + 0.3f && low < floor + 2.4f && far < wide * (leaves ? 0.9f : 0.7f);
				})) continue;
				(recipePlaced.Contains(o.gameObject) && !recipeScattered.Contains(o.gameObject) ? own : strays).Add(o.gameObject);
			}
			if (own.Count > 0) Log("  WARNING: clearrooms: " + own.Count + " of the recipe's own plants or rocks stand in a room or reach into one: " + string.Join("; ", own.Take(12).Select(g => g.GetComponent<EditorGameObject>().GameObjectName + " at " + Num(g.transform.position.x - corner.x) + " " + Num(g.transform.position.z - corner.z)).ToArray()));
			if (strays.Count > 0)
			{
				Log("  clearrooms: " + strays.Count + " plant(s) or rock(s) growing into rooms left out: " + string.Join("; ", strays.Take(12).Select(g => g.GetComponent<EditorGameObject>().GameObjectName + " at " + Num(g.transform.position.x - corner.x) + " " + Num(g.transform.position.z - corner.z)).ToArray()));
				CommandUndoRedo.UndoRedoManager.Execute(new ObjectVisibilityCommand(strays, false));
			}
			int cleared = 0;
			foreach (List<Plate> house in houses)
			{
				float up = house.Max(f => f.Spots().Max(p => { float d = landY(p.x, p.z) - f.T.position.y; return d < 2.95f ? d : 0f; }));
				if (up < 0.01f) continue;
				Transform first = house[0].T;
				// (silt in a sunken room belongs there)
				if (first.position.y < tp.y + DynamicIslands.EditorWaterLevel - 1f) continue;
				string where = Num(first.position.x - corner.x) + " " + Num(first.position.z - corner.z) + " h=" + Num(first.position.y - tp.y - DynamicIslands.EditorWaterLevel);
				if (up > most) { left++; Log("  clearrooms: the room at " + where + " left as it is - ground up to " + Num(up) + " m over its floor"); continue; }
				int here = 0;
				var down = new HashSet<int>();
				LetDown(house, after, down, tp, size, res);
				here = down.Count;
				if (here == 0) continue;
				rooms.AddRange(house); points += here; cleared++;
				Log("  clearrooms: the room at " + where + " (" + house.Count + " floor(s)): ground up to " + Num(up) + " m over its floor let down (" + here + " points)");
			}
			// (and where a rope bridge, a walkway or a deck runs through a hump of the ground - Clockwork City's bridge end under a ridge
			// of rock, the user 12-27: covered planks with free ones on both sides of the hump; a way that ends on the land is left)
			var ways = new List<Plate>();
			foreach (EditorGameObject o in placed)
				if ((o.GameObjectName == "Block_Floor_Wood" || o.GameObjectName == "Block_Floor_Tier3") && o.gameObject.activeInHierarchy && o.transform.up.y > 0.7f && o.transform.position.y > tp.y + DynamicIslands.EditorWaterLevel - 0.5f
					// (a piece widened both ways is a painted plate, not a deck: Stillwater Terraces' paddies had the ramp beside them dug away, 12-29)
					&& !(Mathf.Abs(o.transform.lossyScale.x) > 1.6f && Mathf.Abs(o.transform.lossyScale.z) > 1.6f))
					ways.Add(new Plate { T = o.transform, X0 = -0.75f, X1 = 0.75f, Z0 = -0.75f, Z1 = 0.75f });
			var cells = new Dictionary<long, List<Vector4>>();
			Func<float, float, long> cell = (x, z) => ((long)Mathf.FloorToInt(x / 2f) << 32) ^ (uint)Mathf.FloorToInt(z / 2f);
			var covered = new List<KeyValuePair<Plate, Vector4>>();
			foreach (Plate w in ways)
				foreach (Vector3 p in w.Spots(0.33f, 0.09f))
				{
					float over = landY(p.x, p.z) - p.y; List<Vector4> l; long k = cell(p.x, p.z);
					if (!cells.TryGetValue(k, out l)) cells[k] = l = new List<Vector4>();
					var v = new Vector4(p.x, p.y, p.z, over); l.Add(v);
					if (over > 0.1f && over < most) covered.Add(new KeyValuePair<Plate, Vector4>(w, v));
				}
			// (each covered patch by itself: free planks must lie on opposite sides of its middle. Seen from one point alone the two corners
			// of a pier's end on a beach did as well: Tide Farm's beach was dug away under its pier, 12-30)
			var patch = new int[covered.Count]; var across = new List<bool>();
			for (int i = 0; i < covered.Count; i++)
			{
				if (patch[i] != 0) continue;
				var of = new List<int> { i }; patch[i] = across.Count + 1; Vector2 mid = Vector2.zero;
				for (int n = 0; n < of.Count; n++)
				{
					Vector4 a = covered[of[n]].Value; mid += new Vector2(a.x, a.z);
					for (int j = 0; j < covered.Count; j++)
					{
						Vector4 c = covered[j].Value;
						if (patch[j] == 0 && Mathf.Abs(c.x - a.x) < 0.6f && Mathf.Abs(c.z - a.z) < 0.6f && Mathf.Abs(c.y - a.y) < 0.8f) { patch[j] = across.Count + 1; of.Add(j); }
					}
				}
				mid /= of.Count;
				var round = new HashSet<int>();
				foreach (int m in of)
				{
					Vector4 a = covered[m].Value;
					for (int u = -1; u <= 1; u++)
						for (int v = -1; v <= 1; v++)
						{
							List<Vector4> l;
							if (!cells.TryGetValue(cell(a.x + 2f * u, a.z + 2f * v), out l)) continue;
							foreach (Vector4 q in l)
								if (q.w < -0.02f && Mathf.Abs(q.x - a.x) < 1f && Mathf.Abs(q.z - a.z) < 1f && Mathf.Abs(q.y - a.y) < 0.8f) round.Add(Mathf.RoundToInt(Mathf.Atan2(q.z - mid.y, q.x - mid.x) * Mathf.Rad2Deg));
						}
				}
				across.Add(round.Any(f => round.Any(g => Mathf.Abs(Mathf.DeltaAngle(f, g)) > 168f)));
			}
			var humps = new HashSet<Plate>(); float hump = 0f; string humpAt = "";
			for (int at = 0; at < covered.Count; at++)
			{
				KeyValuePair<Plate, Vector4> kv = covered[at];
				if (!across[patch[at] - 1]) continue;
				if (humps.Contains(kv.Key) && kv.Value.w <= hump) continue;
				var dirs = new List<float>();
				for (int i = -1; i <= 1; i++)
					for (int j = -1; j <= 1; j++)
					{
						List<Vector4> l;
						if (!cells.TryGetValue(cell(kv.Value.x + 2f * i, kv.Value.z + 2f * j), out l)) continue;
						foreach (Vector4 q in l)
						{
							float dx = q.x - kv.Value.x, dz = q.z - kv.Value.z, d = Mathf.Sqrt(dx * dx + dz * dz);
							if (q.w < -0.02f && d > 0.3f && d < 2.2f && Mathf.Abs(q.y - kv.Value.y) < 0.8f) dirs.Add(Mathf.Atan2(dz, dx) * Mathf.Rad2Deg);
						}
					}
				if (!dirs.Any(a => dirs.Any(b => Mathf.Abs(Mathf.DeltaAngle(a, b)) > 137f))) continue;
				humps.Add(kv.Key);
				if (kv.Value.w > hump) { hump = kv.Value.w; humpAt = Num(kv.Value.x - corner.x) + " " + Num(kv.Value.z - corner.z); }
			}
			if (humps.Count > 0)
			{
				var down = new HashSet<int>();
				LetDown(humps.ToList(), after, down, tp, size, res);
				if (down.Count > 0) { rooms.AddRange(humps); points += down.Count; cleared++; Log("  clearrooms: " + humps.Count + " planks of a bridge or deck with a hump of the ground over them, up to " + Num(hump) + " m at " + humpAt + ": let down (" + down.Count + " points)"); }
			}
			if (rooms.Count == 0) { Log("  clearrooms: no room or bridge with ground in it" + (left > 0 ? " but " + left + " left as they are" : "")); return null; }
			// (what stands on that ground, before it goes down: by its lowest part)
			var riders = new List<KeyValuePair<EditorGameObject, float>>();
			foreach (EditorGameObject o in placed)
			{
				if (o == null || !o.gameObject.activeInHierarchy) continue;
				Vector3 p = o.transform.position;
				if (Mathf.Abs(p.y - landY(p.x, p.z)) > 6f || !rooms.Any(f => f.Outside(p.x, p.z) < 3f)) continue;
				riders.Add(new KeyValuePair<EditorGameObject, float>(o, landY(p.x, p.z)));
			}
			td.SetHeights(0, 0, after);
			int rode = 0, grown = 0;
			foreach (KeyValuePair<EditorGameObject, float> kr in riders)
			{
				Transform t = kr.Key.transform; Vector3 p = t.position;
				Plate inside = rooms.FirstOrDefault(f => f.Outside(p.x, p.z) <= 0f && p.y > f.T.position.y - 0.3f && p.y < f.T.position.y + 2.95f);
				float now = landY(p.x, p.z), to = inside != null ? Mathf.Max(now, inside.T.position.y) : now, drop = kr.Value - to;
				if (drop < 0.02f) continue;
				Renderer[] rs = t.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !(r is ParticleSystemRenderer) && r.name != ContentCatalog.MarkerOnly).ToArray();
				float foot = rs.Length > 0 ? rs.Min(r => r.bounds.min.y) : p.y;
				// (it stood on the ground: its foot or its pivot within 0.3 m of it; a tree's or a rock's foot is in it)
				if (Mathf.Min(Mathf.Abs(foot - kr.Value), Mathf.Abs(p.y - kr.Value)) > 0.3f) continue;
				// (a pillar keeps its top and grows down to the ground: Clockwork City's bridge posts hung 1.4 m over it)
				if ((kr.Key.GameObjectName ?? "").Contains("Pillar") && rs.Length > 0 && Vector3.Angle(t.up, Vector3.up) < 5f)
				{
					float top = rs.Max(r => r.bounds.max.y), high = top - foot, longer = (high + foot - now + 0.1f) / Mathf.Max(0.1f, high);
					if (foot > now + 0.02f && longer < 6f) { t.localScale = Vector3.Scale(t.localScale, new Vector3(1f, longer, 1f)); t.position = new Vector3(p.x, top - (top - p.y) * longer, p.z); grown++; }
					continue;
				}
				if (RoomPart.IsMatch(kr.Key.GameObjectName ?? "")) { if (foot > now + 0.35f) Log("  WARNING: clearrooms: " + kr.Key.GameObjectName + " at " + Num(p.x - corner.x) + " " + Num(p.z - corner.z) + " now ends " + Num(foot - now) + " m over the ground"); continue; }
				t.position = p - Vector3.up * drop; rode++;
			}
			Physics.SyncTransforms();
			Log("  clearrooms: " + cleared + " room(s) or bridges cleared, " + points + " points of the ground let down, " + rode + " thing(s) set down with it" + (grown > 0 ? ", " + grown + " pillar(s) made longer" : "") + (left > 0 ? ", " + left + " room(s) left as they are" : ""));
			return null;
		}
	}
}
