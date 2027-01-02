using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The island's ground where it runs through a cave piece's rooms - the hill a cave was set into, the ground beside a
	/// passage - over the shell's floor and under its roof, is taken out (X7): every point of it in a room is let down under
	/// the room's floor, and the cells wholly in a room are cut away (terrain holes), so the room is the rock's own floor,
	/// walls and roof. Raft draws the ground from above only: from inside a room it lay across, it was a window out. In a world
	/// once the island's objects are there; in the editor whenever the caves or the ground over them have changed - there the
	/// ground's own heights are kept (put back before each new cut, and saved as they were).
	/// </summary>
	public class CaveGround : MonoBehaviour
	{
		/// <summary>How far under a room's floor the ground in it is let down (m).</summary>
		const float Under = 0.6f;
		/// <summary>A cell steep enough that its ground can run through a room with none of its corners in it (m from its lowest corner to its highest), and how finely one is looked over.</summary>
		const float Steep = 2f;
		const int Looks = 8;

		readonly List<Transform> caves = new List<Transform>();

		/// <summary>Tests: how many ground cells the last cut took out, and how many points of the ground it let down.</summary>
		public int LastCut, LastDug;
		/// <summary>Tests: how many points the last cut's mouth aprons moved (the editor's too).</summary>
		internal static int LastApron;

		/// <summary>A cave piece spawned in a world under this island's objects.</summary>
		public static void Add(Transform objects, GameObject piece, string name, IDictionary<string, string> props = null)
		{
			PropInfo p = RaftProps.Get(name ?? "");
			if (objects == null || piece == null || p == null || !p.IsCave) return;
			CaveGround g = objects.GetComponent<CaveGround>() ?? objects.gameObject.AddComponent<CaveGround>();
			g.caves.Add(piece.transform);
			names[piece.transform.GetInstanceID()] = name;
			if (CaveMountain.DryFootFor(props, name)) dryFoot.Add(piece.transform.GetInstanceID()); else dryFoot.Remove(piece.transform.GetInstanceID());
		}

		// (a world's cave pieces with cave.foot=dry; the editor's say so in their EditorGameObject's props)
		static readonly HashSet<int> dryFoot = new HashSet<int>();

		static bool DryFoot(Transform t)
		{
			EditorGameObject e = t.GetComponent<EditorGameObject>();
			string name;
			return e != null ? CaveMountain.DryFootFor(e.Props, e.GameObjectName ?? (names.TryGetValue(t.GetInstanceID(), out name) ? name : null)) : dryFoot.Contains(t.GetInstanceID());
		}

		// (a world's cave pieces' names, for their measures: the editor's are on their EditorGameObject)
		static readonly Dictionary<int, string> names = new Dictionary<int, string>();

		/// <summary>The island's objects all there and switched on (their colliders can be hit): the ground in its caves' rooms taken out.</summary>
		public static void Cut(Transform objects)
		{
			CaveGround g = objects != null ? objects.GetComponent<CaveGround>() : null;
			if (g == null) return;
			try { g.CutNow(); }
			catch (System.Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Cave ground: " + e.Message); }
		}

		/// <summary>Cuts it again now (tests).</summary>
		public void CutNow()
		{
			caves.RemoveAll(t => t == null);
			cutCells.Clear();
			LastCut = LastDug = LastEdge = 0;
			if (caves.Count == 0) return;
			Transform island = transform.parent != null ? transform.parent : transform;
			float started = Time.realtimeSinceStartup;
			foreach (Terrain land in island.GetComponentsInChildren<Terrain>())
			{
				int dug;
				var cells = new List<Vector2Int>();
				noted = cells;
				try { LastCut += CutIn(land, caves, null, null, out dug); }
				finally { noted = null; }
				foreach (Vector2Int c in cells) cutCells.Add(new KeyValuePair<int, int>(land.GetInstanceID(), c.y * (land.terrainData.heightmapResolution - 1) + c.x));
				LastDug += dug;
			}
			if (LastCut + LastDug > 0)
				Debug.Log("[CUSTOM ISLANDS] '" + island.name + "': the ground taken out of " + caves.Count + " cave piece(s)' rooms (" + LastDug + " points let down, " + LastCut +
					" cells cut, " + LastEdge + " of them at a room's edge) in " + ((Time.realtimeSinceStartup - started) * 1000f).ToString("F0") + " ms");
		}

		/// <summary>The cells CutIn took out (the terrain's id, z * cells + x).</summary>
		readonly HashSet<KeyValuePair<int, int>> cutCells = new HashSet<KeyValuePair<int, int>>();
		static List<Vector2Int> noted;

		static float nextLook;
		static double lastLook = double.NaN;
		static bool changed;
		static Terrain lastLand;
		static readonly List<Vector2Int> editorCut = new List<Vector2Int>();
		// (the editor's ground let down: point (z * resolution + x) -> its own height, and the height it was let down to)
		static readonly Dictionary<int, Vector2> editorDug = new Dictionary<int, Vector2>();

		/// <summary>
		/// The editor: the same cut in the island being made, so its caves look there as they will in a world. The ground is
		/// sculpted and the caves moved at any time: once a second the caves' places and the ground over them are compared with
		/// the last look, and once they have stopped changing the cut is made again (the last one put back first). busy: a brush
		/// stroke under way.
		/// </summary>
		public static void EditorTick(Terrain land, bool busy)
		{
			if (land == null || busy || Time.realtimeSinceStartup < nextLook || Time.realtimeSinceStartup < HoldUntil) return;
			nextLook = Time.realtimeSinceStartup + 1f;
			try
			{
				List<Transform> caves = EditorCaves();
				double look = Look(land, caves);
				if (land != lastLand || look != lastLook) { lastLook = look; changed = true; if (land != lastLand) { lastLand = land; editorCut.Clear(); editorDug.Clear(); } return; }
				if (!changed) return;
				changed = false;
				EditorCut(land, caves);
			}
			catch (System.Exception e) { changed = false; Debug.LogWarning("[CUSTOM ISLANDS] Cave ground (editor): " + e.Message); }
		}

		/// <summary>No cut by the clock till then (a recipe being built cuts at its own steps, EditorCatchUp and EditorOwn: a cut that
		/// came between two strokes on one computer and after them on another gave the same recipe two grounds, Old Mine Islet
		/// 2027-01-02). A time, not a switch, so a build that is broken off doesn't leave the editor without its cut.</summary>
		internal static float HoldUntil;

		/// <summary>The editor's ground at its own heights, the cut taken back till the next look (a recipe's terrain steps: on the
		/// ground eased up to a den's floor they made that mound part of the island's own ground). lo, hi: only when the cut moved
		/// a point between them (world x, z).</summary>
		internal static void EditorOwn(Terrain land, Vector2? lo = null, Vector2? hi = null)
		{
			if (land == null || land != lastLand || (editorDug.Count == 0 && editorCut.Count == 0)) return;
			if (lo.HasValue && hi.HasValue)
			{
				int res = land.terrainData.heightmapResolution;
				float sx = land.terrainData.size.x / (res - 1), sz = land.terrainData.size.z / (res - 1);
				Vector3 o = land.transform.position;
				if (!editorDug.Keys.Any(k => { float x = o.x + k % res * sx, z = o.z + k / res * sz; return x >= lo.Value.x && x <= hi.Value.x && z >= lo.Value.y && z <= hi.Value.y; })) return;
			}
			EditorBack(land);
			lastLook = double.NaN;
			changed = true;
		}

		/// <summary>Tests: points an undo or a redo put at just the height the cut had let them down to (EditorUndo).</summary>
		internal static int UndoMet;

		/// <summary>An undo step about to set its heights (at): the cut there taken back first, and made again soon. Without that a point
		/// whose old height happened to be the one the cut had let it down to was taken for one still let down, and the next cut "put it
		/// back" to the height of the cave just undone: a spike or a pit left in the ground for good (CICaveToolCases 22, 23, 2027-01-02).</summary>
		internal static void EditorUndo(TerrainData data, RectInt at, float[,] heights)
		{
			if (data == null || lastLand == null || lastLand.terrainData != data || heights == null || editorDug.Count == 0) return;
			int res = data.heightmapResolution, within = 0;
			foreach (KeyValuePair<int, Vector2> d in editorDug)
			{
				int z = d.Key / res - at.y, x = d.Key % res - at.x;
				if (z < 0 || x < 0 || z >= heights.GetLength(0) || x >= heights.GetLength(1)) continue;
				within++;
				if (Mathf.Abs(heights[z, x] - d.Value.y) < 1e-6f && Mathf.Abs(heights[z, x] - d.Value.x) > 0.0005f) UndoMet++;
			}
			if (within == 0) return;
			EditorBack(lastLand);
			lastLook = double.NaN;
			changed = true;
		}

		/// <summary>The editor's cut made now (tests). How many cells are cut; dug: how many points are let down.</summary>
		public static int EditorNow(Terrain land, out int dug)
		{
			dug = 0;
			if (land == null) return 0;
			if (land != lastLand) { lastLand = land; editorCut.Clear(); editorDug.Clear(); }
			changed = false;
			dug = EditorCut(land, EditorCaves());
			return editorCut.Count;
		}

		/// <summary>The editor's cut made now if the caves or the ground in their reach changed since the last one (a recipe's
		/// place on the ground: a cave piece placed a moment before is not cut for a second or two, and what was put on the
		/// ground beside it then floated in the world once its cut let the ground down - Geiger Isle's pillars, IG5 11-18).</summary>
		public static void EditorCatchUp(Terrain land)
		{
			if (land == null) return;
			List<Transform> caves = EditorCaves();
			if (caves.Count == 0 && editorCut.Count == 0 && editorDug.Count == 0) return;
			if (land == lastLand && !changed && Look(land, caves) == lastLook) return; // (changed: the tick saw a change and waits to cut)
			int dug;
			EditorNow(land, out dug);
		}

		/// <summary>The editor's island was just replaced (a new one, one loaded): its heights are its own, the ones let down are forgotten; cut again soon.</summary>
		public static void EditorForget()
		{
			editorDug.Clear();
			lastLook = double.NaN;
		}

		/// <summary>An undo step's heights (those of at) without the cut: put back later, over another cut, they would keep this one's mound.</summary>
		internal static void EditorOwnHeights(TerrainData data, RectInt at, float[,] heights)
		{
			if (data == null || lastLand == null || lastLand.terrainData != data || heights == null) return;
			int res = data.heightmapResolution;
			foreach (KeyValuePair<int, Vector2> d in editorDug)
			{
				int z = d.Key / res - at.y, x = d.Key % res - at.x;
				if (z >= 0 && x >= 0 && z < heights.GetLength(0) && x < heights.GetLength(1) && Mathf.Abs(heights[z, x] - d.Value.y) < 1e-6f) heights[z, x] = d.Value.x;
			}
		}

		/// <summary>The editor's island being saved: its heights (all of them, [z, x]) as they are without the cut - the ground's own.</summary>
		public static void EditorOwnHeights(Terrain land, float[,] heights)
		{
			if (land == null || land != lastLand || heights == null || editorDug.Count == 0) return;
			int res = heights.GetLength(0);
			foreach (KeyValuePair<int, Vector2> d in editorDug)
			{
				int z = d.Key / res, x = d.Key % res;
				if (z < res && x < res && Mathf.Abs(heights[z, x] - d.Value.y) < 1e-6f) heights[z, x] = d.Value.x;
			}
		}

		/// <summary>
		/// The editor's cave pieces' rooms, measured once: whether a point is in one of them (Inside: the piece's own floor
		/// under it and its own roof over it, both seen from the room's side). The save's settle step asks it - the land under a
		/// den's floor is not the ground there (the world cuts it out of the room): Old Mine Islet's rails, carts and crates on
		/// its dead-end den's 4.25 m floor were set up onto the uncut land at 6-6.8 m and floated in the world (c3z40 11-21).
		/// </summary>
		internal static Func<Vector3, bool> EditorRoomTest()
		{
			var rooms = new List<KeyValuePair<HashSet<Collider>, Bounds>>();
			foreach (Transform cave in EditorCaves())
			{
				var own = new HashSet<Collider>(cave.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.name != CaveTool.MouthName && c.name != CaveTool.JoinName));
				if (own.Count == 0) continue;
				Bounds b = own.First().bounds;
				foreach (Collider c in own) b.Encapsulate(c.bounds);
				rooms.Add(new KeyValuePair<HashSet<Collider>, Bounds>(own, b));
			}
			return p =>
			{
				if (rooms.Count == 0) return false;
				bool backs = Physics.queriesHitBackfaces;
				try
				{
					float under, over;
					foreach (KeyValuePair<HashSet<Collider>, Bounds> r in rooms)
						if (r.Value.Contains(p) && Inside(p, r.Key, r.Value, out under, out over)) return true;
					return false;
				}
				finally { Physics.queriesHitBackfaces = backs; }
			};
		}

		static List<Transform> EditorCaves()
		{
			var caves = new List<Transform>();
			GameObject placed = GameObject.Find("PlacedObjects");
			if (placed != null)
				foreach (EditorGameObject e in placed.GetComponentsInChildren<EditorGameObject>(false))
				{
					PropInfo p = RaftProps.Get(e.GameObjectName ?? "");
					if (p != null && p.IsCave) caves.Add(e.transform);
				}
			return caves;
		}

		/// <summary>The last cut put back, and made again. How many points are let down.</summary>
		static int EditorCut(Terrain land, List<Transform> caves)
		{
			EditorBack(land);
			int dug = 0;
			if (caves.Count > 0) CutIn(land, caves, editorCut, editorDug, out dug);
			lastLook = Look(land, caves); // (as it is now, cut: the cut itself is no change)
			return dug;
		}

		/// <summary>The last cut put back: holes filled, the ground let down or eased up - and not sculpted since - at its own height.</summary>
		static void EditorBack(Terrain land)
		{
			TerrainData data = land.terrainData;
			int res = data.heightmapResolution, cells = res - 1;
			if (editorCut.Count > 0)
			{
				bool[,] solid = data.GetHoles(0, 0, cells, cells);
				foreach (Vector2Int c in editorCut)
					if (c.x < cells && c.y < cells) solid[c.y, c.x] = true;
				data.SetHoles(0, 0, solid);
				editorCut.Clear();
			}
			if (editorDug.Count > 0)
			{
				float[,] h = data.GetHeights(0, 0, res, res);
				int back = 0;
				foreach (KeyValuePair<int, Vector2> d in editorDug)
				{
					int z = d.Key / res, x = d.Key % res;
					if (z < res && x < res && Mathf.Abs(h[z, x] - d.Value.y) < 1e-6f) { h[z, x] = d.Value.x; back++; }
				}
				if (back > 0) data.SetHeights(0, 0, h);
				// (and all forgotten, the next cut notes its own: a point noted by an earlier cut kept that cut's height, so once the
				// apron came out otherwise there it was never put back - the mound before a den was saved as the island's own ground, and
				// the next apron went on top of it: Old Mine Islet's yard up to 6 m under it, 2027-01-02. One sculpted since: as it is now)
				editorDug.Clear();
			}
		}

		/// <summary>The caves' places and the ground in their reach, as one number: changed when either has.</summary>
		static double Look(Terrain land, List<Transform> caves)
		{
			TerrainData data = land.terrainData;
			double look = caves.Count;
			for (int i = 0; i < caves.Count; i++)
			{
				Transform t = caves[i];
				Vector3 p = t.position, r = t.eulerAngles, s = t.lossyScale;
				if (DryFoot(t)) look += (i + 1) * 11.3; // (cave.foot set after the piece was placed: another apron)
				look += (i + 1) * (p.x * 1.31 + p.y * 1.73 + p.z * 1.97 + r.x * 0.37 + r.y * 0.41 + r.z * 0.43 + s.x * 3.1 + s.y * 3.7 + s.z * 4.3);
				HashSet<Collider> own;
				Bounds b;
				int x0, x1, z0, z1;
				if (!Reach(land, t, out own, out b, out x0, out x1, out z0, out z1)) continue;
				float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
				double sum = 0;
				foreach (float v in h) sum += v;
				look += (i + 1) * sum * 7.0;
			}
			return look;
		}

		/// <summary>A cave piece's colliders, their bounds, and the ground points under them (false: none).</summary>
		static bool Reach(Terrain land, Transform cave, out HashSet<Collider> own, out Bounds b, out int x0, out int x1, out int z0, out int z1)
		{
			// (a cave tool mouth's frame is not the piece's room: CutTunnels takes the ground under it)
			own = new HashSet<Collider>(cave.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.name != CaveTool.MouthName && c.name != CaveTool.JoinName));
			b = new Bounds();
			x0 = x1 = z0 = z1 = 0;
			if (own.Count == 0) return false;
			b = own.First().bounds;
			foreach (Collider c in own) b.Encapsulate(c.bounds);
			TerrainData data = land.terrainData;
			int cells = data.heightmapResolution - 1;
			float sx = data.size.x / cells, sz = data.size.z / cells;
			Vector3 o = land.transform.position;
			x0 = Mathf.Max(0, Mathf.FloorToInt((b.min.x - o.x) / sx)); x1 = Mathf.Min(cells, Mathf.CeilToInt((b.max.x - o.x) / sx));
			z0 = Mathf.Max(0, Mathf.FloorToInt((b.min.z - o.z) / sz)); z1 = Mathf.Min(cells, Mathf.CeilToInt((b.max.z - o.z) / sz));
			return x0 < x1 && z0 < z1;
		}

		/// <summary>
		/// Takes the ground of land out of the caves' rooms: every point of it in a room let down under the room's floor, and the
		/// cells wholly in rooms cut. cut: gets each cell cut (x, z); dugTo: gets each point let down (its own height, and the new
		/// one). How many cells are cut; dug: how many points let down.
		/// </summary>
		static int CutIn(Terrain land, List<Transform> caves, List<Vector2Int> cut, Dictionary<int, Vector2> dugTo, out int dug)
		{
			dug = 0;
			TerrainData data = land.terrainData;
			int res = data.heightmapResolution, cells = res - 1;
			float sx = data.size.x / cells, sz = data.size.z / cells, sy = data.size.y;
			Vector3 o = land.transform.position;
			bool backs0 = Physics.queriesHitBackfaces;
			Physics.SyncTransforms();
			// (each point of the ground: in one of the rooms - a piece's own roof over it and its floor under it, both seen
			// from inside - and the height of the floor under it)
			var inside = new bool[res, res];
			var floor = new Dictionary<int, float>();
			var aprons = new List<KeyValuePair<Transform, List<int>>>(); // (each piece's own room points: its mouth's apron)
			var apronBoth = new HashSet<Transform>();
			int lo = res, hi = -1, left = res, right = -1;
			try
			{
				foreach (Transform cave in caves)
				{
					HashSet<Collider> own;
					Bounds b;
					int x0, x1, z0, z1;
					if (cave == null || !Reach(land, cave, out own, out b, out x0, out x1, out z0, out z1)) continue;
					bool walled = DryFoot(cave);
					// (every cave's own room points: its mouths' aprons - a walled den's both ways, an open cave's only down, 11-08)
					List<int> mine = new List<int>();
					aprons.Add(new KeyValuePair<Transform, List<int>>(cave, mine));
					if (walled) apronBoth.Add(cave);
					float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
					for (int z = z0; z <= z1; z++)
						for (int x = x0; x <= x1; x++)
						{
							if (inside[z, x]) continue;
							Vector3 p = new Vector3(o.x + x * sx, o.y + h[z - z0, x - x0] * sy, o.z + z * sz);
							float under, over;
							if (p.y <= b.min.y || p.y >= b.max.y || !Inside(p, own, b, out under, out over) || (walled && !Walled(p, own))) continue;
							inside[z, x] = true;
							floor[z * res + x] = p.y - under;
							if (mine != null) mine.Add(z * res + x);
							lo = Mathf.Min(lo, z); hi = Mathf.Max(hi, z); left = Mathf.Min(left, x); right = Mathf.Max(right, x);
						}
				}
			}
			finally { Physics.queriesHitBackfaces = backs0; }
			if (hi >= 0)
			{
				// (each point in a room let down under its floor: the ground between it and one outside the room then runs down
				// into the rock, under the floor, seen from above - not across the room, seen from below - however few of a cell's
				// corners are in it)
				int w = right - left + 1, d = hi - lo + 1;
				float[,] heights = data.GetHeights(left, lo, w, d), own0 = dugTo != null ? (float[,])heights.Clone() : null;
				foreach (KeyValuePair<int, float> f in floor)
				{
					int z = f.Key / res, x = f.Key % res;
					float to = Mathf.Clamp01((f.Value - Under - o.y) / sy);
					if (to >= heights[z - lo, x - left]) continue;
					heights[z - lo, x - left] = to;
					dug++;
				}
				if (dug > 0)
				{
					data.SetHeights(left, lo, heights);
					if (dugTo != null)
					{
						float[,] now = data.GetHeights(left, lo, w, d); // (as kept: the heights are stored rounded)
						foreach (KeyValuePair<int, float> f in floor)
						{
							int z = f.Key / res, x = f.Key % res;
							if (now[z - lo, x - left] < own0[z - lo, x - left]) dugTo[f.Key] = new Vector2(own0[z - lo, x - left], now[z - lo, x - left]);
						}
					}
				}
			}
			int aproned = 0;
			foreach (KeyValuePair<Transform, List<int>> a in aprons) aproned += Apron(land, a.Key, a.Value, inside, floor, dugTo, apronBoth.Contains(a.Key), caves);
			dug += aproned;
			LastApron = aproned;
			try { foreach (Transform cave in caves) dug += SinkAtWayIn(land, cave, caves, inside, dugTo); }
			finally { Physics.queriesHitBackfaces = backs0; }
			// (and the cells whose ground still runs steeply through a room between their corners)
			var across = new List<Vector2Int>();
			var roomAt = new Dictionary<int, Vector2>();
			try { Across(land, caves, inside, across, roomAt); CutTunnels(land, caves, across); }
			finally { Physics.queriesHitBackfaces = backs0; }
			var lowered = new HashSet<int>();
			dug += LipDown(land, across, roomAt, inside, dugTo, lowered);
			// (a corner let down brings ground that ran over a tunnel's roof down through its passage: the cells round it looked at again -
			// CICaveToolCases 13 and 21 had it 0.5 and 1 m over the floor, 2027-01-02)
			if (lowered.Count > 0)
				try { CutTunnels(land, caves, across, lowered); }
				finally { Physics.queriesHitBackfaces = backs0; }
			if (hi < 0 && across.Count == 0) return 0;
			// (a cell goes when all four of its corners are in a room: none is cut out past a wall, where it would open a gap
			// beside the rock)
			bool[,] solid = data.GetHoles(0, 0, cells, cells);
			int n = 0;
			for (int z = lo; z < hi; z++)
				for (int x = left; x < right; x++)
					if (solid[z, x] && inside[z, x] && inside[z, x + 1] && inside[z + 1, x] && inside[z + 1, x + 1])
					{
						solid[z, x] = false;
						n++;
						if (noted != null) noted.Add(new Vector2Int(x, z));
						if (cut != null) cut.Add(new Vector2Int(x, z));
					}
			foreach (Vector2Int c in across)
				if (solid[c.y, c.x])
				{
					solid[c.y, c.x] = false;
					n++;
					if (noted != null) noted.Add(c);
					if (cut != null) cut.Add(c);
				}
			if (n > 0) data.SetHoles(0, 0, solid);
			return n;
		}

		const float ApronReach = 6f; // (4 m left a steep tongue, Caisson Yard r31)
		/// <summary>How far round to the side of a den's open end its apron reaches (the cosine to the way out where it fades out).</summary>
		const float ApronSide = -0.35f;
		/// <summary>The share of a den box's half width out in front of which its apron is full height (the rest rounds off).</summary>
		const float ApronCore = 0.35f;
		/// <summary>How far back from an open end of a piece's box the ground beside it is eased in too (m).</summary>
		const float ApronBeside = 3f;
		/// <summary>The band behind a den's open end whose room points give the floor its apron eases to (m), and how many times the moved points are rounded off.</summary>
		const float EndBand = 2f; const int ApronRound = 3;
		const float SlabDeep = 2.7f; // (how far in a den's slab is looked for)
		const float SlabFlat = 1.6f, SlabFlatBy = 0.15f; // (how far on in its flat top is read, and how far under it counts as its rounded edge)
		const float SlabIn = 0.3f, SlabLook = 1.5f, SlabSink = 0.05f, SlabUnder = 0.5f; // (SlabSink/Under: the sand under its top just past it and under it - at its top, the sand came up through the slab's dips in tongues, 11-08 r39)
		// // (Apron: how far inside a den's box its slab's top is read, and from how high over its floor)

		/// <summary>The highest top of these colliders straight under from (NegativeInfinity: none within 2 SlabLook).</summary>
		static float SlabTop(Collider[] cols, Vector3 from)
		{
			float top = float.NegativeInfinity;
			var ray = new Ray(from, Vector3.down);
			foreach (Collider c in cols)
			{
				if (c == null || !c.enabled || c.isTrigger) continue;
				RaycastHit hit;
				if (c.Raycast(ray, out hit, 2f * SlabLook)) top = Mathf.Max(top, hit.point.y);
			}
			return top;
		}
		/// <summary>How far under an open cave's floor its apron digs the ground (m: crossing the floor at a slant, not grazing it in a
		/// notched line, gen-large r36), and within how far of the end the eased ground is kept out of the rounding.</summary>
		const float OpenSink = 0.3f, ApronPin = 1.5f, OpenNose = 1.5f, OpenEdgeSlope = 0.4f, OpenEdgeReach = 3.5f; // (OpenEdgeSlope/Reach: the sand round an open floor's edge, m per m and how far - 1.5 m left the bank past it rising steeply to the floor, a sawtooth lip along the grid, gen-large r58)
		 // (OpenNose: how far in from an open floor's edge the sand eases from SlabSink to SlabUnder under it)
		/// <summary>How far under the ground out in front an open cave's floor's rounded front still counts as its edge (m).</summary>
		const float NoseUnder = 0.5f, NoseLevel = 0.8f;
		/// <summary>How steeply a den's raised sand falls away to the sand round about (rise per metre), and how much further than
		/// ApronReach it may spread.</summary>
		const float ApronSlope = 0.3f, ApronSpread = 8f;

		/// <summary>
		/// The ground out in front of a dry-foot den's open end eased to its floor (11-08 user: before every den's mouth the sand
		/// stood as a flat slab with a square edge over the den's floor, or the floor's lip stood square on the sand): each point
		/// out past the room, within ApronReach of its nearest room point and ahead of it (towards the open end), goes towards
		/// that point's floor less 5 cm, all the way at the room and none at ApronReach, on a smooth curve - a rounded slope in.
		/// How many points it moved.
		/// </summary>
		static int Apron(Terrain land, Transform cave, List<int> pts, bool[,] inside, Dictionary<int, float> floor, Dictionary<int, Vector2> dugTo, bool raise = true, List<Transform> caves = null)
		{
			// (InfoOf: the editor's pieces are named on their EditorGameObject, not in names - the editor made no apron, so a recipe's
			// "ground" there was the den-less ground and its pieces floated or were buried in the world: Geiger Isle, IG5 11-18)
			PropInfo info = cave != null ? InfoOf(cave) : null;
			if (info == null || !info.IsCave || pts.Count == 0 || !(info.OpenPlus || info.OpenMinus)) return 0;
			Vector3 along = cave.rotation * (info.Axis == 0 ? Vector3.right : Vector3.forward);
			along.y = 0f;
			if (along.sqrMagnitude < 1e-4f) return 0;
			along.Normalize();
			TerrainData data = land.terrainData;
			int res = data.heightmapResolution;
			float sx = data.size.x / (res - 1), sz = data.size.z / (res - 1), sy = data.size.y;
			Vector3 o = land.transform.position;
			int rx = Mathf.CeilToInt((ApronReach + ApronSpread) / sx), rz = Mathf.CeilToInt((ApronReach + ApronSpread) / sz);
			int x0 = res, x1 = -1, z0 = res, z1 = -1;
			foreach (int k in pts) { int z = k / res, x = k % res; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z); }
			x0 = Mathf.Max(0, x0 - rx); x1 = Mathf.Min(res - 1, x1 + rx); z0 = Mathf.Max(0, z0 - rz); z1 = Mathf.Min(res - 1, z1 + rz);
			Vector3 sideDir = Vector3.Cross(Vector3.up, along).normalized;
			Vector3 mid = new Vector3(cave.position.x, 0f, cave.position.z);
			// (the piece's box at its scale over the measured one - by its whole scale a bear den's came out 89 m wide - for the
			// ground right across its floor's front: the den's floor slab is as wide as its rock, and beside a way in only as wide
			// as its room it stood on the sand on dark sides, Caisson Yard r35)
			int ax = info.Axis == 0 ? 0 : 2, sideAx = 2 - ax;
			Vector3 sc = CaveMountain.OverMeasured(cave, info.Name);
			Vector3 boxMid = cave.position + cave.rotation * Vector3.Scale(info.Centre, sc);
			float boxS = Vector3.Dot(new Vector3(boxMid.x, 0f, boxMid.z) - mid, along), boxL = Vector3.Dot(new Vector3(boxMid.x, 0f, boxMid.z) - mid, sideDir);
			float halfLen = Mathf.Abs(info.Size[ax] * sc[ax]) * 0.5f, halfW = Mathf.Abs(info.Size[sideAx] * sc[sideAx]) * 0.5f;
			// (an open end joined to another cave piece is no way in, and gets no apron: The Drowned Labyrinth's first fork, joined
			// at both ends to tunnels 18 m under the reef, dug the smallest islet over its end down to the tunnel's floor - the box
			// under its bush stood 14 m down, c3z53)
			bool[] open = { info.OpenPlus && !JoinedEnd(cave, caves, boxMid, along, sideDir, halfLen, halfW, 1f),
				info.OpenMinus && !JoinedEnd(cave, caves, boxMid, along, sideDir, halfLen, halfW, -1f) };
			if (!open[0] && !open[1])
			{
				Debug.Log("[CUSTOM ISLANDS] Apron " + cave.name + ": its open ends joined to other cave pieces, none");
				return 0;
			}
			// (and over the box's open ends with their reach round them)
			for (int e = 0; e < 2; e++)
			{
				if (!open[e]) continue;
				for (int c = -1; c <= 1; c += 2)
				{
					Vector3 w = boxMid + along * ((e == 0 ? 1f : -1f) * halfLen) + sideDir * (c * halfW);
					int gx = Mathf.RoundToInt((w.x - o.x) / sx), gz = Mathf.RoundToInt((w.z - o.z) / sz);
					x0 = Mathf.Max(0, Mathf.Min(x0, gx - rx)); x1 = Mathf.Min(res - 1, Mathf.Max(x1, gx + rx));
					z0 = Mathf.Max(0, Mathf.Min(z0, gz - rz)); z1 = Mathf.Min(res - 1, Mathf.Max(z1, gz + rz));
				}
			}
			float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1), h0 = (float[,])h.Clone();
			// (ahead of an open end, the distance from the room's end - a straight end with rounded corners - not from the nearest
			// room point: those stand on the ground's grid, and the sand met the floor along their staircase, a notched lip,
			// gen-large and Caisson Yard's raised tongue with hard sides, 11-08 r26/r31 user; the floor it eases to from the room
			// points at the room's end)
			float[] endAt = { float.NegativeInfinity, float.NegativeInfinity }, latLo = { float.PositiveInfinity, float.PositiveInfinity },
				latHi = { float.NegativeInfinity, float.NegativeInfinity }, endFloor = { float.PositiveInfinity, float.PositiveInfinity };
			float[] endSum = { 0f, 0f }; int[] endN = { 0, 0 };
			foreach (int k in pts)
			{
				Vector3 pw = new Vector3(o.x + (k % res) * sx, 0f, o.z + (k / res) * sz) - mid;
				float s = Vector3.Dot(pw, along);
				endAt[0] = Mathf.Max(endAt[0], s); endAt[1] = Mathf.Max(endAt[1], -s);
			}
			// (the floor at each open end - its lowest room point within EndBand m of the end: ahead of the end all the ground eases to
			// that one height, not each point to its nearest room point's - the floor's bumps left the sand's edge over it notched, gen-large 11-08 r33)
			foreach (int k in pts)
			{
				Vector3 pw = new Vector3(o.x + (k % res) * sx, 0f, o.z + (k / res) * sz) - mid;
				float s = Vector3.Dot(pw, along), l = Vector3.Dot(pw, sideDir);
				for (int e = 0; e < 2; e++)
				{
					if ((e == 0 ? s : -s) < endAt[e] - EndBand) continue;
					latLo[e] = Mathf.Min(latLo[e], l); latHi[e] = Mathf.Max(latHi[e], l); endFloor[e] = Mathf.Min(endFloor[e], floor[k]); endSum[e] += floor[k]; endN[e]++;
				}
			}
			// (a den: to its end's mean floor - its lowest left the floor slab's front edge standing on the sand, Caisson Yard r36)
			for (int e = 0; e < 2; e++) if (raise && endN[e] > 0) endFloor[e] = endSum[e] / endN[e];
			// (an open cave whose floor lies about level with the ground out in front: the floor's rounded front counts as its edge only to
			// NoseUnder under that ground. Its lowest room point is on that front, not on the floor: before the bunker of Geiger Isle the
			// yard was dug 1.5 m down to the front's lowest tip, and nobody got up the steep front again, 12-26. A floor that stands
			// NoseLevel or more over the sand in front: as before)
			Collider[] cols = cave.GetComponentsInChildren<Collider>();
			Physics.SyncTransforms();
			float[] noseLow = { endFloor[0] - SlabLook, endFloor[1] - SlabLook };
			for (int e = 0; e < 2 && !raise; e++)
			{
				if (!open[e] || float.IsInfinity(endFloor[e])) continue;
				var front = new List<float>();
				for (int z = z0; z <= z1; z++)
					for (int x = x0; x <= x1; x++)
					{
						if (inside[z, x]) continue;
						Vector3 pw = new Vector3(o.x + x * sx, 0f, o.z + z * sz) - mid;
						float past = (e == 0 ? 1f : -1f) * (Vector3.Dot(pw, along) - boxS) - halfLen;
						if (past >= 1.5f && past <= ApronReach && Mathf.Abs(Vector3.Dot(pw, sideDir) - boxL) <= halfW * 0.6f) front.Add(h0[z - z0, x - x0] * sy + o.y);
					}
				if (front.Count == 0) continue;
				front.Sort();
				float before = front[front.Count / 2];
				var flat = new List<float>();
				for (float inBy = 3f; inBy <= 6f; inBy += 0.5f)
					for (int c = -1; c <= 1; c++)
					{
						Vector3 at = mid + along * (boxS + (e == 0 ? 1f : -1f) * (halfLen - inBy)) + sideDir * (boxL + c * 0.2f * halfW);
						float got = SlabTop(cols, new Vector3(at.x, Mathf.Max(endFloor[e], before) + SlabLook, at.z));
						if (!float.IsNegativeInfinity(got)) flat.Add(got);
					}
				if (flat.Count < 5) continue;
				flat.Sort();
				float level = flat[flat.Count / 2];
				if (before < level - NoseLevel) continue;
				noseLow[e] = Mathf.Max(noseLow[e], Mathf.Min(level - 0.35f, before - NoseUnder));
				endFloor[e] = Mathf.Max(endFloor[e], Mathf.Min(level, noseLow[e] + 0.35f));
			}
			// (a den raises the ground to its floor at its open end, not to a ledge of its rock: a hill's side in Old Mine Islet's den met
			// one 11 m over the floor, was raised 0.1 m to it, and the sand sloping down from there buried the yard 27 m out, 2027-01-02)
			float raiseMost = float.NegativeInfinity;
			for (int e = 0; e < 2; e++) if (open[e] && !float.IsInfinity(endFloor[e])) raiseMost = Mathf.Max(raiseMost, endFloor[e] + SlabLook + 0.01f);
			if (float.IsInfinity(raiseMost)) raiseMost = float.PositiveInfinity;
			var movedAt = new List<int>();
			var upAt = new HashSet<int>();
			var raisedAt = new List<int>();
			int slabHits = 0;
			int moved = 0, nearN = 0, offSide = 0, lower = 0, wet = 0;
			for (int z = z0; z <= z1; z++)
				for (int x = x0; x <= x1; x++)
				{
					if (inside[z, x]) continue;
					float best = ApronReach + 2f, to = 0f;
					bool byBox = false, slab = false, under = false, dipOnly = false;
					float sinkBy = SlabUnder;
					Vector3 away = Vector3.zero;
					foreach (int k in pts)
					{
						float dx = (x - k % res) * sx, dz = (z - k / res) * sz, d = Mathf.Sqrt(dx * dx + dz * dz);
						if (d < best) { best = d; to = floor[k]; away = new Vector3(dx, 0f, dz); }
					}
					{
						Vector3 pw = new Vector3(o.x + x * sx, 0f, o.z + z * sz) - mid;
						float s = Vector3.Dot(pw, along), l = Vector3.Dot(pw, sideDir);
						int e = !open[1] || (open[0] && s - endAt[0] >= -s - endAt[1]) ? 0 : 1;
						// (its sides measured from ApronCore of its half width: from the box's own sides, the sand out in front stood as a
						// flat tongue the box's width with straight sides, 11-09 r47 - now a rounded fan; a den's only)
						float past = (e == 0 ? s - boxS : boxS - s) - halfLen, lat = Mathf.Max(0f, Mathf.Abs(l - boxL) - halfW * (raise ? ApronCore : 1f));
						// (and beside its last ApronBeside m too: the floor stood out of the sand there on bare, dark sides, a raised
						// tongue between them - Caisson Yard r31)
						float box = Mathf.Sqrt(Mathf.Max(past, 0f) * Mathf.Max(past, 0f) + lat * lat);
						if (past > -ApronBeside && box < ApronReach && !float.IsInfinity(endFloor[e]) && (box < best || best >= ApronReach))
						{
							// (to the piece's own floor slab's top at the nearest point of its box's edge, both ways and round its sides
							// too: the room's floor stood lower than a den's slab, whose front stood out of the sand on a dark face -
							// Shelter Atoll's den (down only) and Caisson Yard, r37)
							// (read further in until it is met: a den's slab ends a little inside its box, so at SlabIn alone it was missed and
							// the sand went to the room's lower floor - the slab's front stood 0.7-1.1 m over it on a straight face, 11-09 r44)
							// (and on in, SlabFlat m past where it is met, to its flat top: its front edge is rounded down, and the sand went to
							// that lower edge - the flat top's front stood over it on a straight face, 11-09 r47)
							float top = float.NegativeInfinity, metAt = float.PositiveInfinity;
							for (float sinIn = SlabIn; sinIn <= Mathf.Min(SlabDeep, metAt + SlabFlat); sinIn += 0.4f)
							{
								float sIn = Mathf.Clamp(s, boxS - halfLen + sinIn, boxS + halfLen - sinIn), lIn = Mathf.Clamp(l, boxL - halfW + sinIn, boxL + halfW - sinIn);
								Vector3 at = mid + along * sIn + sideDir * lIn;
								float got = SlabTop(cols, new Vector3(at.x, endFloor[e] + SlabLook, at.z));
								if (float.IsNegativeInfinity(got) || Mathf.Abs(got - endFloor[e]) >= SlabLook) continue;
								if (float.IsInfinity(metAt)) metAt = sinIn;
								top = Mathf.Max(top, got);
							}
							if (!float.IsNegativeInfinity(top) && Mathf.Abs(top - endFloor[e]) < SlabLook && top > 0.5f) // (not out of the sea: see the wet ones below)
							{
								best = Mathf.Max(box, 0.01f); byBox = true; to = top; slab = true; slabHits++;
								// (under only where the slab is over the point itself: it ends inside the box, and the sand between its
								// front and the box's edge went SlabUnder under its top - a straight face with a dark seam under it, r46)
								// (and only where it is near its flat top: over its rounded front edge the sand covers it)
								under = past <= 0f && Mathf.Abs(l - boxL) <= halfW && SlabTop(cols, new Vector3(o.x + x * sx, endFloor[e] + SlabLook, o.z + z * sz)) > top - SlabFlatBy;
							}
							else if (raise || lat <= 0f) // (an open cave's sides not dug down: only across its way in)
							{ best = Mathf.Max(box, 0.01f); byBox = true; to = endFloor[e]; }
						}
						// (an open cave: a point under its own floor goes SlabUnder under it, whatever its box says - the floor's edge is
						// its own, not the box's, and the sand crossing the sloping floor along the terrain's grid stood over it as a
						// notched lip, gen-large 11-08 r26-r44 user; the floor's own edge is now where the sand meets it)
						// (all along it, not only its last ApronBeside m: along its open side the sand stood over the floor in a
						// notched line further in, gen-large r52)
						if (!raise && !float.IsInfinity(endFloor[e]))
						{
							Vector3 at = new Vector3(o.x + x * sx, 0f, o.z + z * sz);
							float here = SlabTop(cols, new Vector3(at.x, endFloor[e] + SlabLook, at.z));
							if (!float.IsNegativeInfinity(here) && here - endFloor[e] < SlabLook && here > noseLow[e] && here > 0.5f)
							{
								// (only down, and to just under the floor where it runs down into the sand: sunk SlabUnder under every
								// point of it, the sand crossed its rounded nose along the terrain's grid, a sawtooth line over a bare
								// dirt band, gen-large r26-r49 - now the sand meets it along its own smooth contour; SlabUnder kept
								// under its flat inner part, where the sand came up through its dips)
								// (by its distance in from the floor's edge, a smooth ramp from SlabSink at the edge to SlabUnder OpenNose m in (0.7 m by a yes or no before):
								// a nose-or-not choice per point left the line where the sand meets it a sawtooth, gen-large r53)
								float edgeIn = OpenNose;
								for (float r = 0.25f; r < edgeIn; r += 0.25f)
									for (int dir = 0; dir < 8 && r < edgeIn; dir++)
									{
										float ang = dir * Mathf.PI * 0.25f;
										Vector3 by = at + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
										float there = SlabTop(cols, new Vector3(by.x, endFloor[e] + SlabLook, by.z));
										if (float.IsNegativeInfinity(there) || there < here - 0.25f - r * 0.35f) edgeIn = r;
									}
								best = 0.01f; byBox = true; to = here; slab = true; under = true; dipOnly = true;
								sinkBy = Mathf.Min(SlabUnder, SlabSink + OpenEdgeSlope * edgeIn);
							}
						}
					}
					if (best >= ApronReach || best < 1e-3f) continue;
					nearN++;
					// (an open cave: only its dry ways in, and only cut down - the sand's step lip over a Balboa cave's floor, 11-08)
					if (!raise && !slab && to < 0.5f) { wet++; continue; }
					float ahead = Vector3.Dot(away / best, along);
					// (eased in round the sides too, less the further to the side: a cone cut off at 60 degrees left the eased sand a raised
					// tongue with hard sides, Caisson Yard, and the sand beside it a notched lip over the den's floor, gen-large, 11-08 r26 user)
					float side = Mathf.Max(open[0] ? ahead : -1f, open[1] ? -ahead : -1f);
					float turn = byBox ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ApronSide, 0.6f, side));
					if (turn <= 0f) { offSide++; continue; }
					float own = h[z - z0, x - x0], target = Mathf.Clamp01((to - (slab ? (under ? sinkBy : SlabSink) : raise ? 0.05f : OpenSink) - o.y) / sy);
					// (sloping down from the start and flat only where it meets the sand: a smoothstep left a flat tongue before the
					// floor, 11-09 r47)
					float t = best / ApronReach, wgt = (1f - Mathf.Sin(t * Mathf.PI * 0.5f)) * turn;
					float now = Mathf.Lerp(own, target, wgt);
					if (Mathf.Abs(now - own) * sy < 0.02f || (!raise && (!slab || dipOnly) && now > own) || (raise && now > own && to > raiseMost)) { lower++; continue; }
					h[z - z0, x - x0] = now;
					if (raise && now > own) raisedAt.Add((z - z0) * (x1 - x0 + 1) + (x - x0));
					if (best > ApronPin) { movedAt.Add((z - z0) * (x1 - x0 + 1) + (x - x0)); if (slab) upAt.Add((z - z0) * (x1 - x0 + 1) + (x - x0)); } // (the edge at the floor not rounded down off it: Caisson Yard r36)
					moved++;
					if (dugTo != null && !dugTo.ContainsKey(z * res + x)) dugTo[z * res + x] = new Vector2(own, -1f);
				}
			// (then rounded off a few times among the points it moved: the eased sand still met the floor along a jagged, notched
			// edge, gen-large; and a raised tongue's sides stood hard, Caisson Yard - 11-08 r33 user; down-only stays down only)
			int rw = x1 - x0 + 1;
			// (a den's raised sand then spread out sideways at no more than ApronSlope: eased to the floor only within its reach, it
			// stood as a raised tongue with steep, straight sides over the lower sand beside it, Caisson Yard, Shelter Atoll and
			// Canopy Stair 11-09 r47-r51 user - now a mound whose sides slope down to the sand round about)
			if (raise && raisedAt.Count > 0)
			{
				int rh = z1 - z0 + 1;
				var m = new float[rh, rw];
				for (int a = 0; a < rh; a++) for (int c = 0; c < rw; c++) m[a, c] = float.NegativeInfinity;
				foreach (int q in raisedAt) m[q / rw, q % rw] = h[q / rw, q % rw];
				float fx = ApronSlope * sx / sy, fz = ApronSlope * sz / sy, fd = ApronSlope * Mathf.Sqrt(sx * sx + sz * sz) / sy;
				for (int pass = 0; pass < 2; pass++)
					for (int dir = 0; dir < 2; dir++)
						for (int i = 0; i < rh; i++)
							for (int j = 0; j < rw; j++)
							{
								int a = dir == 0 ? i : rh - 1 - i, c = dir == 0 ? j : rw - 1 - j, st = dir == 0 ? -1 : 1;
								if (inside[a + z0, c + x0]) continue;
								float v = m[a, c];
								if (a + st >= 0 && a + st < rh)
								{
									v = Mathf.Max(v, m[a + st, c] - fz);
									if (c + st >= 0 && c + st < rw) v = Mathf.Max(v, m[a + st, c + st] - fd);
									if (c - st >= 0 && c - st < rw) v = Mathf.Max(v, m[a + st, c - st] - fd);
								}
								if (c + st >= 0 && c + st < rw) v = Mathf.Max(v, m[a, c + st] - fx);
								m[a, c] = v;
							}
				int spread = 0;
				for (int a = 0; a < rh; a++)
					for (int c = 0; c < rw; c++)
					{
						if (inside[a + z0, c + x0] || !(m[a, c] > h[a, c] + 0.02f / sy)) continue;
						if (dugTo != null && !dugTo.ContainsKey((a + z0) * res + c + x0)) dugTo[(a + z0) * res + c + x0] = new Vector2(h[a, c], -1f);
						h[a, c] = m[a, c]; movedAt.Add(a * rw + c); spread++; moved++;
					}
				Debug.Log("[CUSTOM ISLANDS] Apron " + cave.name + ": " + spread + " points raised round its sand");
			}
			var orig = (float[,])h.Clone();
			for (int pass = 0; pass < ApronRound; pass++)
				foreach (int q in movedAt)
				{
					int zz = q / rw, xx = q % rw;
					float sum = 0f; int n = 0;
					for (int a = zz - 1; a <= zz + 1; a++)
						for (int c = xx - 1; c <= xx + 1; c++)
							if (a >= 0 && c >= 0 && a <= z1 - z0 && c < rw && !inside[a + z0, c + x0]) { sum += h[a, c]; n++; }
					if (n < 5) continue;
					float avg = sum / n;
					h[zz, xx] = raise || upAt.Contains(q) ? avg : Mathf.Min(avg, orig[zz, xx]);
				}
			// (an open cave: then the sand round its floor's edge held under one sloping surface through that edge - under the floor
			// by OpenEdgeSlope per m in, and out past the edge no higher than the edge plus that per m out: the sand's grid points
			// each side of the edge at any heights met the floor along the grid's own lines, a sawtooth edge over the dirt floor,
			// gen-large r26-r56 user; now the sand crosses the floor near its own edge's line)
			if (!raise)
			{
				int edged = 0;
				for (int z = z0; z <= z1; z++)
					for (int x = x0; x <= x1; x++)
					{
						if (inside[z, x]) continue;
						Vector3 at = new Vector3(o.x + x * sx, 0f, o.z + z * sz);
						Vector3 pw = at - mid;
						float s = Vector3.Dot(pw, along);
						int e = !open[1] || (open[0] && s - endAt[0] >= -s - endAt[1]) ? 0 : 1;
						if (float.IsInfinity(endFloor[e]) || (e == 0 ? s - boxS : boxS - s) - halfLen < -ApronBeside) continue; // (at its open end only: beside its walls a hole under the rock)
						float cur = h[z - z0, x - x0] * sy + o.y;
						if (Mathf.Abs(cur - endFloor[e]) > SlabLook + OpenEdgeReach) continue;
						float yFrom = endFloor[e] + SlabLook;
						float here = SlabTop(cols, new Vector3(at.x, yFrom, at.z));
						bool onFloor = !float.IsNegativeInfinity(here) && here - endFloor[e] < SlabLook && here > noseLow[e] && here > 0.5f;
						float cap = float.PositiveInfinity;
						for (float r = 0.25f; r <= OpenEdgeReach + 0.01f && float.IsInfinity(cap); r += 0.25f)
							for (int dir = 0; dir < 8; dir++)
							{
								float ang = dir * Mathf.PI * 0.25f;
								Vector3 by = at + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
								float there = SlabTop(cols, new Vector3(by.x, yFrom, by.z));
								bool thereOn = !float.IsNegativeInfinity(there) && there - endFloor[e] < SlabLook && there > noseLow[e] && there > 0.5f;
								if (onFloor && !thereOn) { cap = here - Mathf.Min(SlabUnder, SlabSink + OpenEdgeSlope * r); break; }
								if (!onFloor && thereOn) cap = Mathf.Min(cap, there - SlabSink + OpenEdgeSlope * r);
							}
						if (onFloor && float.IsInfinity(cap)) cap = here - SlabUnder;
						if (float.IsInfinity(cap) || cur <= cap + 0.01f) continue;
						if (dugTo != null && !dugTo.ContainsKey(z * res + x)) dugTo[z * res + x] = new Vector2(h[z - z0, x - x0], -1f);
						h[z - z0, x - x0] = Mathf.Clamp01((cap - o.y) / sy); edged++; moved++;
					}
				Debug.Log("[CUSTOM ISLANDS] Apron " + cave.name + ": " + edged + " points held under its floor's edge (floor " + endFloor[0].ToString("F1") + "/" + endFloor[1].ToString("F1") + ", its front to " + noseLow[0].ToString("F1") + "/" + noseLow[1].ToString("F1") + ")");
			}
			// (a cave tool mouth's doorstep: its rock lies 3 cm over the ground levelled for it. The sand raised to a floor that rises going
			// in, or rounded off with higher ground beside it, came up through that rock - CICaveToolCases 27 and 29, 2027-01-02)
			if (!raise)
			{
				int steps = 0; float over = 0f, edge = 1.5f * Mathf.Max(sx, sz);
				foreach (KeyValuePair<Transform, Bounds> f in Frames(cave))
				{
					float cap = Mathf.Clamp01((f.Key.TransformPoint(new Vector3(0f, -0.05f, 0f)).y - o.y) / sy);
					for (int z = 0; z <= z1 - z0; z++)
						for (int x = 0; x <= x1 - x0; x++)
						{
							float most = Mathf.Max(cap, h0[z, x]);
							if (h[z, x] <= most) continue;
							Vector3 l = f.Key.InverseTransformPoint(new Vector3(o.x + (x + x0) * sx, f.Key.position.y, o.z + (z + z0) * sz));
							if (l.x < f.Value.min.x - edge || l.x > f.Value.max.x + edge || l.z < f.Value.min.z - edge || l.z > f.Value.max.z + edge) continue;
							over = Mathf.Max(over, (h[z, x] - most) * sy);
							h[z, x] = most; steps++;
						}
				}
				if (steps > 0) Debug.Log("[CUSTOM ISLANDS] Apron " + cave.name + ": " + steps + " points kept under its doorstep, up to " + over.ToString("F2") + " m lower");
			}
			Debug.Log("[CUSTOM ISLANDS] Apron " + cave.name + (raise ? " (both ways)" : " (down only)") + ": " + pts.Count + " room points, " + nearN + " near, "
				+ moved + " moved, " + offSide + " to the side or behind, " + lower + " already there or lower, " + wet + " at the sea, " + slabHits + " to the slab's top");
			if (moved == 0)
			{
				if (!raise && dugTo == null) Skirt(land, cave, cols, mid, along, sideDir, open, endAt, endFloor, latLo, latHi);
				return 0;
			}
			data.SetHeights(x0, z0, h);
			int eased = EaseRock(land, x0, z0, h0, dugTo != null);
			if (eased > 0) Debug.Log("[CUSTOM ISLANDS] Apron " + cave.name + ": rock paint eased off " + eased + " ground pixels it reshaped");
			if (!raise && dugTo == null) Skirt(land, cave, cols, mid, along, sideDir, open, endAt, endFloor, latLo, latHi);
			if (dugTo != null)
			{
				// (as kept: the heights are stored rounded, and the editor puts back only a point still at its kept height)
				float[,] kept = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
				for (int z = z0; z <= z1; z++)
					for (int x = x0; x <= x1; x++)
					{
						Vector2 v;
						if (dugTo.TryGetValue(z * res + x, out v)) dugTo[z * res + x] = new Vector2(v.x, kept[z - z0, x - x0]); // (one another piece's apron moved first too)
					}
			}
			return moved;
		}

		/// <summary>
		/// The ground an apron reshaped keeps the paint it had: the rock its steep sides wore before they were eased (a recipe's
		/// flattened tongue before a den) stood as a pale blue-white mound right in front of Gravewell Shaft's diver den, cave round 4
		/// 11-20. On each paint pixel over a moved point the rock is cut back to what the slope there now wears by the automatic paint,
		/// the rest going to its sea floor, sand and grass as that paint shares them out. Only less rock: hand-painted sand or grass
		/// stays as it is. before: the heights from (x0, z0) as they were. How many pixels it changed.
		/// </summary>
		static int EaseRock(Terrain land, int x0, int z0, float[,] before, bool editor)
		{
			TerrainData data = land.terrainData;
			if (data.alphamapLayers < TerrainPainter.LayerCount) return 0;
			int cells = data.heightmapResolution - 1, ar = data.alphamapWidth, d = before.GetLength(0), w = before.GetLength(1);
			float[,] now = data.GetHeights(x0, z0, w, d);
			var moved = new bool[d, w];
			int any = 0;
			for (int z = 0; z < d; z++)
				for (int x = 0; x < w; x++)
					if (Mathf.Abs(now[z, x] - before[z, x]) > 1e-5f) { moved[z, x] = true; any++; }
			if (any == 0) return 0;
			// (the sea: the world's at 0, the editor's at its own level over the island's terrain)
			float water = editor ? land.transform.position.y + DynamicIslands.EditorWaterLevel : 0f;
			float per = (float)ar / cells; // (paint pixels per height cell)
			int ax0 = Mathf.Clamp(Mathf.FloorToInt((x0 - 1) * per), 0, ar - 1), ax1 = Mathf.Clamp(Mathf.CeilToInt((x0 + w) * per), 0, ar - 1);
			int az0 = Mathf.Clamp(Mathf.FloorToInt((z0 - 1) * per), 0, ar - 1), az1 = Mathf.Clamp(Mathf.CeilToInt((z0 + d) * per), 0, ar - 1);
			int aw = ax1 - ax0 + 1, ad = az1 - az0 + 1;
			float[,,] maps = data.GetAlphamaps(ax0, az0, aw, ad);
			var auto = new float[TerrainPainter.LayerCount];
			int eased = 0;
			for (int z = 0; z < ad; z++)
				for (int x = 0; x < aw; x++)
				{
					int cx = Mathf.FloorToInt((ax0 + x + 0.5f) / per) - x0, cz = Mathf.FloorToInt((az0 + z + 0.5f) / per) - z0;
					bool hit = false;
					for (int a = cz; a <= cz + 1 && !hit; a++)
						for (int c = cx; c <= cx + 1 && !hit; c++)
							hit = a >= 0 && c >= 0 && a < d && c < w && moved[a, c];
					if (!hit) continue;
					float rock = maps[z, x, TerrainPainter.Rock];
					TerrainPainter.AutoWeights(land, water, ax0 + x, az0 + z, auto);
					if (rock <= auto[TerrainPainter.Rock] + 0.02f) continue;
					float free = rock - auto[TerrainPainter.Rock], rest = auto[TerrainPainter.Seabed] + auto[TerrainPainter.Sand] + auto[TerrainPainter.Grass];
					maps[z, x, TerrainPainter.Rock] = auto[TerrainPainter.Rock];
					if (rest < 1e-4f) maps[z, x, TerrainPainter.Sand] += free;
					else
						for (int l = TerrainPainter.Seabed; l <= TerrainPainter.Grass; l++) maps[z, x, l] += free * auto[l] / rest;
					eased++;
				}
			if (eased > 0) data.SetAlphamaps(ax0, az0, maps);
			return eased;
		}

		/// <summary>An open cave's sand skirt (a child of the cave piece).</summary>
		public const string SkirtName = "CaveSkirt";
		/// <summary>How far a skirt reaches in over an open floor from where the sand comes up through it, how far out it lies on top,
		/// how far further out it has dived under the sand and how deep (m); its points this far apart along the edge.</summary>
		const float SkirtIn = 0.45f, SkirtTop = 0.3f, SkirtOut = 0.6f, SkirtDive = 0.3f, SkirtStep = 0.25f;
		// (r82: the strip on out to SkirtWide past the edge, the sand under it held SkirtUnder below it - the sand's own grid
		// points just past the edge, raised or let down every way, poked up through the narrow strip in teeth, gen-large r81)
		const float SkirtWide = 2.6f, SkirtUnder = 0.08f;
		// (a strip whose middle is this far under the sea wears Raft's rock, which the water fogs)
		const float SkirtSea = -0.5f;
		static readonly float[] SkirtRows = { 0.9f, 1.5f, 2.1f };
		/// <summary>How far a skirt's row across the edge may climb over the floor's edge (m): where the sand beside a floor's end
		/// rises as a wall, the row hugging it stood up as a tall strip of baked sand on the rock - Sinkmarket Floor's yellow column,
		/// sm_cave_out 11-19. Such rows are left out (the sand there is a wall, no seam to hide).</summary>
		public const float SkirtClimb = 2f;
		const float SkirtFall = 3f; // (the same down, over its 3.2 m)
		/// <summary>Rows left out by SkirtClimb at the last skirts built (tests and the log).</summary>
		public static int SkirtClimbed;

		/// <summary>
		/// A strip of sand laid over an open cave's floor's front edge (11-11 user, gen-large r68): the sand's grid triangles cut the
		/// floor's sloped dirt lip along a sawtooth line however the ground was eased (r26-r68). Along the open end, where the sand
		/// comes up through the floor is found each SkirtStep m and that line evened out; the strip lies just over the floor and
		/// sand from SkirtIn m inside it to SkirtTop m out, then dives under the sand, steeply: the dirt meets sand along the strip's
		/// own smooth edge. Drawn in the ground's own look, baked (Raft's big rock if that fails). Not in the editor.
		/// </summary>
		static void Skirt(Terrain land, Transform cave, Collider[] cols, Vector3 mid, Vector3 along, Vector3 sideDir, bool[] open, float[] endAt, float[] endFloor, float[] latLo, float[] latHi)
		{
			Transform old = cave.Find(SkirtName);
			if (old != null)
			{
				// (its baked look its own: let go with it)
				MeshRenderer om = old.GetComponent<MeshRenderer>();
				Material oldLook = om != null ? om.sharedMaterial : null;
				if (oldLook != null && oldLook.name == "DigTunnelGroundBaked") { if (oldLook.mainTexture != null) UnityEngine.Object.DestroyImmediate(oldLook.mainTexture); UnityEngine.Object.DestroyImmediate(oldLook); }
				UnityEngine.Object.DestroyImmediate(old.gameObject);
			}
			// (11-21 cv54: none under a mouth frame drawn as the hill - it lies over the floor's edge, FramesLikeHill)
			foreach (Transform ch in cave) if (ch.name == CaveTool.MouthName && ch.GetComponent<CaveTool.HillWall>() != null) return;
			int climbed0 = SkirtClimbed;
			GameObject rock = PlaceableCatalog.Get(CaveTool.WallRock);
			MeshRenderer rockLook = rock != null ? rock.GetComponentInChildren<MeshRenderer>(true) : null;
			if (rockLook == null || rockLook.sharedMaterial == null) return;
			float oy = land.transform.position.y;
			Func<Vector3, float> terr = p => land.SampleHeight(p) + oy;
			var verts = new List<Vector3>();
			var tris = new List<int>();
			int strips = 0;
			for (int e = 0; e < 2; e++)
			{
				if (!open[e] || float.IsInfinity(endFloor[e]) || float.IsInfinity(latLo[e])) continue;
				Vector3 outDir = e == 0 ? along : -along;
				float lSign = e == 0 ? 1f : -1f; // (the strip's corners wound the same way round at either end)
				float yFrom = endFloor[e] + SlabLook;
				Func<float, float, Vector3> pt = (sv, l) => mid + outDir * sv + sideDir * l;
				Func<Vector3, float> slab = p =>
				{
					float t = SlabTop(cols, new Vector3(p.x, yFrom, p.z));
					return !float.IsNegativeInfinity(t) && Mathf.Abs(t - endFloor[e]) < SlabLook ? t : float.NegativeInfinity;
				};
				var ls = new List<float>();
				var cs = new List<float>(); // (where the sand comes up through the floor, NaN: not found)
				for (float l = latLo[e] - 1f; l <= latHi[e] + 1.01f; l += SkirtStep)
				{
					// (outward from well inside: the last point where the floor still lies over the sand, then where it doesn't)
					float found = float.NaN;
					bool over = false;
					for (float sv = endAt[e] - 4f; sv <= endAt[e] + OpenEdgeReach + 1f; sv += 0.1f)
					{
						Vector3 p = pt(sv, l);
						float t = slab(p);
						bool o = !float.IsNegativeInfinity(t) && t > terr(p);
						if (over && !o) { found = sv; break; }
						over |= o;
					}
					ls.Add(l); cs.Add(found);
				}
				// (r75: the strip broke off where no point was found - gaps of up to 2.5 m bridged between their ends)
				for (int j = 0; j < cs.Count; j++)
				{
					if (!float.IsNaN(cs[j])) continue;
					int a0 = j - 1, a1 = j;
					while (a1 < cs.Count && float.IsNaN(cs[a1])) a1++;
					if (a0 >= 0 && a1 < cs.Count && (a1 - a0) * SkirtStep <= 2.5f)
						for (int g = a0 + 1; g < a1; g++) cs[g] = Mathf.Lerp(cs[a0], cs[a1], (g - a0) / (float)(a1 - a0));
					j = a1;
				}
				// (the line evened out along the edge, among its found points only: twice over 1.75 m)
				for (int pass = 0; pass < 2; pass++)
				{
					var nc = new List<float>(cs);
					for (int j = 0; j < cs.Count; j++)
					{
						if (float.IsNaN(cs[j])) continue;
						float sum = 0f; int n = 0;
						for (int d = -3; d <= 3; d++) { int a = j + d; if (a >= 0 && a < cs.Count && !float.IsNaN(cs[a])) { sum += cs[a]; n++; } }
						nc[j] = sum / n;
					}
					cs = nc;
				}
				// (each row across the edge: its points out from the floor - inside on the floor, the edge, then on out over the sand
				// to SkirtWide, its height there the sand's own evened out - and their heights; then the dive under the sand)
				int nr = 3 + SkirtRows.Length;
				var rowS = new float[cs.Count][];
				var rowY = new float[cs.Count][];
				Func<Vector3, float> even = p =>
				{
					float sum = 0f;
					for (int q = 0; q < 9; q++) sum += terr(p + outDir * ((q % 3 - 1) * 0.6f) + sideDir * ((q / 3 - 1) * 0.6f));
					return sum / 9f;
				};
				for (int j = 0; j < cs.Count; j++)
				{
					if (float.IsNaN(cs[j])) continue;
					float c = cs[j], l = ls[j];
					var sv = new float[nr];
					var yv = new float[nr];
					sv[0] = c - SkirtIn; sv[1] = c + SkirtTop; sv[nr - 1] = c + SkirtWide;
					for (int r = 0; r < SkirtRows.Length; r++) sv[2 + r] = c + SkirtRows[r];
					for (int r = 0; r < 2; r++)
					{
						Vector3 a = pt(sv[r], l);
						float ta = slab(a);
						yv[r] = Mathf.Max(float.IsNegativeInfinity(ta) ? float.NegativeInfinity : ta, terr(a)) + 0.04f;
					}
					float yOut = even(pt(sv[nr - 1], l)) + 0.04f;
					yv[nr - 1] = yOut;
					for (int r = 2; r < nr - 1; r++)
					{
						float f = (sv[r] - sv[1]) / (sv[nr - 1] - sv[1]);
						// (between the edge and the sand out there: the straight line, or the sand evened out where that is higher)
						yv[r] = Mathf.Max(Mathf.Lerp(yv[1], yOut, f), even(pt(sv[r], l)) + 0.04f);
					}
					// (a row that climbs a wall of sand beside the floor's end: left out, 11-19 cave1119)
					if (yv.Max() - Mathf.Min(yv[0], yv[1]) > SkirtClimb) { SkirtClimbed++; continue; }
					// (and one over a cliff: its dive hung down it as a tall thin sheet, seen from the foot - by Ironreef Caverns' vine den, 2027-01-02)
					if (Mathf.Min(yv[0], yv[1]) - terr(pt(sv[nr - 1] + SkirtOut, l)) > SkirtFall) { SkirtClimbed++; continue; }
					rowS[j] = sv; rowY[j] = yv;
				}
				int prev = -1;
				for (int j = 0; j < cs.Count; j++)
				{
					if (rowS[j] == null) { prev = -1; continue; }
					int n0 = verts.Count;
					for (int r = 0; r < nr; r++) { Vector3 a = pt(rowS[j][r], ls[j]); verts.Add(new Vector3(a.x, rowY[j][r], a.z)); }
					Vector3 d = pt(rowS[j][nr - 1] + SkirtOut, ls[j]);
					verts.Add(new Vector3(d.x, terr(d) - SkirtDive, d.z));
					if (prev >= 0)
					{
						// (from above: prev row then this one, wound so its face is up whichever end)
						for (int r = 0; r < nr; r++)
						{
							int p0 = prev + r, p1 = prev + r + 1, q0 = n0 + r, q1 = n0 + r + 1;
							if (lSign > 0f) tris.AddRange(new[] { p0, q0, q1, p0, q1, p1 });
							else tris.AddRange(new[] { p0, q1, q0, p0, p1, q1 });
						}
						strips++;
					}
					prev = n0;
				}
				// (the sand's grid points under the strip held just under it: from its edge on out, to the strip's height there;
				// over the floor's edge, let down only)
				Func<int, float, float> rowAt = (j, v) =>
				{
					float[] sv = rowS[j], yv = rowY[j];
					if (v <= sv[0]) return yv[0];
					for (int r = 1; r < sv.Length; r++)
						if (v <= sv[r]) return Mathf.Lerp(yv[r - 1], yv[r], (v - sv[r - 1]) / (sv[r] - sv[r - 1]));
					return yv[sv.Length - 1];
				};
				TerrainData data = land.terrainData;
				int res = data.heightmapResolution;
				float gx = data.size.x / (res - 1), gz = data.size.z / (res - 1), gy = data.size.y;
				Vector3 lo0 = land.transform.position;
				float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
				for (int j = 0; j < cs.Count; j++)
				{
					if (rowS[j] == null) continue;
					foreach (float v in new[] { rowS[j][0], rowS[j][nr - 1] })
					{
						Vector3 a = pt(v, ls[j]);
						minX = Mathf.Min(minX, a.x); maxX = Mathf.Max(maxX, a.x); minZ = Mathf.Min(minZ, a.z); maxZ = Mathf.Max(maxZ, a.z);
					}
				}
				if (minX > maxX) continue;
				int hx0 = Mathf.Clamp(Mathf.FloorToInt((minX - lo0.x) / gx), 0, res - 1), hx1 = Mathf.Clamp(Mathf.CeilToInt((maxX - lo0.x) / gx), 0, res - 1);
				int hz0 = Mathf.Clamp(Mathf.FloorToInt((minZ - lo0.z) / gz), 0, res - 1), hz1 = Mathf.Clamp(Mathf.CeilToInt((maxZ - lo0.z) / gz), 0, res - 1);
				float[,] hh = data.GetHeights(hx0, hz0, hx1 - hx0 + 1, hz1 - hz0 + 1);
				int held = 0;
				for (int z = hz0; z <= hz1; z++)
					for (int x = hx0; x <= hx1; x++)
					{
						Vector3 pw = new Vector3(lo0.x + x * gx, 0f, lo0.z + z * gz) - mid;
						float v = Vector3.Dot(pw, outDir), l = Vector3.Dot(pw, sideDir);
						float fj = (l - ls[0]) / SkirtStep;
						int j0 = Mathf.FloorToInt(fj);
						if (j0 < 0 || j0 + 1 >= cs.Count || rowS[j0] == null || rowS[j0 + 1] == null) continue;
						float t = fj - j0;
						float c = Mathf.Lerp(cs[j0], cs[j0 + 1], t);
						if (v < c - SkirtIn || v > c + SkirtWide - 0.15f) continue;
						float want = Mathf.Lerp(rowAt(j0, v), rowAt(j0 + 1, v), t) - SkirtUnder;
						float cur = hh[z - hz0, x - hx0] * gy + lo0.y;
						if (v < c + 0.15f ? cur <= want : Mathf.Abs(cur - want) < 0.005f) continue;
						hh[z - hz0, x - hx0] = Mathf.Clamp01((want - lo0.y) / gy); held++;
					}
				if (held > 0) data.SetHeights(hx0, hz0, hh);
				Debug.Log("[CUSTOM ISLANDS] Skirt " + cave.name + ": " + held + " sand points held under its strip");
			}
			if (tris.Count == 0) return;
			var go = new GameObject(SkirtName);
			go.layer = cave.gameObject.layer;
			go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			go.transform.SetParent(cave, true);
			var local = verts.Select(v => go.transform.InverseTransformPoint(v)).ToList();
			var mesh = new Mesh { name = SkirtName };
			mesh.SetVertices(local);
			mesh.SetTriangles(tris, 0);
			// (its winding checked by its normals: any facing down are turned over)
			mesh.RecalculateNormals();
			if (mesh.normals.Length > 0 && go.transform.TransformDirection(mesh.normals[0]).y < 0f)
			{
				for (int t = 0; t < tris.Count; t += 3) { int x = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = x; }
				mesh.SetTriangles(tris, 0);
			}
			// (lit as flat sand: the rock's shader draws sand on faces that look up)
			Vector3 upLocal = go.transform.InverseTransformDirection(Vector3.up).normalized;
			mesh.SetNormals(Enumerable.Repeat(upLocal, local.Count).ToList());
			// (r75: Raft's rock drew its sand ochre beside the ground's - the strip wears the ground's own look, its layers
			// baked as the dug tunnel's rim bakes them, laid by where each corner is over the terrain; the rock if that fails)
			Vector3 lo = land.transform.position, size = land.terrainData.size;
			var uv = verts.Select(v => new Vector2((v.x - lo.x) / size.x, (v.z - lo.z) / size.z)).ToList();
			float u0 = uv.Min(q => q.x), u1 = uv.Max(q => q.x), v0 = uv.Min(q => q.y), v1 = uv.Max(q => q.y);
			// (under the sea, Raft's rock: the baked look is a plain Unity shader the water's fog never reaches - a bright yellow
			// strip and sheet down an underwater tunnel's floor, Sinkmarket Floor sm_cave_out 11-19)
			bool underSea = verts.Average(v => v.y) < SkirtSea;
			mesh.SetUVs(0, verts.Select(v => new Vector2(v.x, v.z) / 14f).ToList());
			mesh.RecalculateBounds();
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			var mr = go.AddComponent<MeshRenderer>();
			mr.sharedMaterial = rockLook.sharedMaterial;
			mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			// (baked beside the game: in Raft's rock until then - 12-25, half a second a strip, the game standing still)
			if (!underSea)
				DigTunnel.BakeLater(mr, land, Rect.MinMaxRect(u0, v0, Mathf.Max(u1, u0 + 1e-4f), Mathf.Max(v1, v0 + 1e-4f)), false, b =>
				{
					Material look = null;
					if (b == null || DigTunnel.Finish(b, ref look) == null) return;
					mesh.SetUVs(0, uv);
					mr.sharedMaterial = look;
				});
			Debug.Log("[CUSTOM ISLANDS] Skirt " + cave.name + ": " + strips + " pieces over its open floor's edge" + (SkirtClimbed > climbed0 ? ", " + (SkirtClimbed - climbed0) + " row(s) up or down a wall of sand left out" : ""));
		}

		/// <summary>A built skirt's tallest row across the edge: how far its points climb over the floor's edge, world metres (rows of SkirtRows + 4 points,
		/// the last the dive under the sand, not counted). 0 for no mesh.</summary>
		public static float SkirtTallestRow(MeshFilter mf)
		{
			if (mf == null || mf.sharedMesh == null) return 0f;
			Vector3[] v = mf.sharedMesh.vertices;
			int per = SkirtRows.Length + 4, nr = per - 1;
			float tallest = 0f;
			for (int s = 0; s + per <= v.Length; s += per)
			{
				float lo = Mathf.Min(mf.transform.TransformPoint(v[s]).y, mf.transform.TransformPoint(v[s + 1]).y), hi = float.MinValue;
				for (int r = 0; r < nr; r++) hi = Mathf.Max(hi, mf.transform.TransformPoint(v[s + r]).y);
				tallest = Mathf.Max(tallest, hi - lo);
			}
			return tallest;
		}

		/// <summary>
		/// The cells whose ground runs steeply through a room between their corners, none of them in it - a slope from over a
		/// passage's roof down under its floor, where it ends in a hole in the ground (X7): from inside, seen from behind, a
		/// window out. Only where the room is under the cell's middle, so none opens a gap beside the rock.
		/// </summary>
		/// <summary>
		/// The corners of the cells cut across a room (Across) that stand in the room's height but outside it - out past its
		/// roof, at a way in - let down to just under its floor: they stood as the cut's edge over the floor, a notched sand lip
		/// across the way in (gen-large-265783, 11-08 r26-r32 user). How many points it moved; cellsRound: the cells they are corners of.
		/// </summary>
		static int LipDown(Terrain land, List<Vector2Int> across, Dictionary<int, Vector2> roomAt, bool[,] inside, Dictionary<int, Vector2> dugTo, HashSet<int> cellsRound)
		{
			TerrainData data = land.terrainData;
			int res = data.heightmapResolution, cells = res - 1;
			float sy = data.size.y, oy = land.transform.position.y;
			var to = new Dictionary<int, float>(); // (point: its new height, 0-1)
			foreach (Vector2Int c in across)
			{
				Vector2 fr;
				if (!roomAt.TryGetValue(c.y * cells + c.x, out fr)) continue;
				for (int dz = 0; dz <= 1; dz++)
					for (int dx = 0; dx <= 1; dx++)
					{
						int x = c.x + dx, z = c.y + dz;
						if (inside[z, x]) continue;
						float y = oy + data.GetHeight(x, z);
						if (!(y > fr.x - 0.05f && y < fr.y)) continue;
						float t = Mathf.Clamp01((fr.x - 0.05f - oy) / sy), was;
						if (!to.TryGetValue(z * res + x, out was) || t < was) to[z * res + x] = t;
					}
			}
			foreach (KeyValuePair<int, float> p in to)
			{
				int z = p.Key / res, x = p.Key % res;
				float own = data.GetHeight(x, z) / sy;
				data.SetHeights(x, z, new float[,] { { p.Value } });
				for (int dz = -1; dz <= 0; dz++)
					for (int dx = -1; dx <= 0; dx++)
						if (x + dx >= 0 && z + dz >= 0 && x + dx < cells && z + dz < cells) cellsRound.Add((z + dz) * cells + x + dx);
				if (dugTo == null) continue;
				Vector2 v;
				dugTo[p.Key] = new Vector2(dugTo.TryGetValue(p.Key, out v) ? v.x : own, data.GetHeights(x, z, 1, 1)[0, 0]); // (one an apron moved first: its own height kept)
			}
			return to.Count;
		}

		/// <summary>Tests: how many cells at the edge of a room the last cuts took out (AcrossUnderRock).</summary>
		internal static int LastEdge;

		/// <summary>
		/// A steep cell with the room under a part of it only, its middle in the cave's wall: its ground stood as a sheet across the
		/// room beside the wall (Rootweave Caves' den, set 20 m deep in a hill: three sheets of rock and grass 2 m wide inside the
		/// mouth, 12-24). It goes when some of its ground is in the room and the cave's own rock is over all of it, so nothing opens
		/// in the hill outside.
		/// </summary>
		static bool AcrossUnderRock(Terrain land, Vector3 o, float sx, float sz, int x, int z, HashSet<Collider> own, Bounds b, bool walled)
		{
			bool through = false;
			for (int i = 0; i <= Looks; i++)
				for (int j = 0; j <= Looks; j++)
				{
					Vector3 p = new Vector3(o.x + (x + (float)i / Looks) * sx, 0f, o.z + (z + (float)j / Looks) * sz);
					p.y = o.y + land.SampleHeight(p);
					if (p.y >= b.max.y || float.IsInfinity(Nearest(p + Vector3.up * 0.02f, Vector3.up, b.max.y - p.y + 1f, own, true))) return false;
					float under, over;
					if (!through) through = Inside(p, own, b, out under, out over) && under > 0.05f && over > 0.05f && (!walled || Walled(p, own));
				}
			return through;
		}

		/// <summary>The dens whose room's edge is cleared of low ground too (TakeSheets, SinkAtWayIn): Balboa's bear den and dead end, the
		/// ones measured (163 islands, blades2.py 2027-01-02).</summary>
		static bool IsDen(PropInfo p) { return p != null && (p.Name == CaveTool.Room || p.Name == "BalboaCave_DeadEnd"); }

		/// <summary>The way in of a den: whether a point (world x, z) is by one of its open ends, not joined to another piece, within
		/// WayInDeep m of it and as wide as its opening - a lone bear den's is the arch in its front wall, any other's its whole
		/// width. Null: the piece has none.</summary>
		static System.Func<float, float, bool> WayIn(Transform cave, List<Transform> caves)
		{
			PropInfo info = cave != null ? InfoOf(cave) : null;
			if (info == null || !(info.OpenPlus || info.OpenMinus)) return null;
			Vector3 along = cave.rotation * (info.Axis == 0 ? Vector3.right : Vector3.forward);
			along.y = 0f;
			if (along.sqrMagnitude < 1e-4f) return null;
			along.Normalize();
			Vector3 sideDir = Vector3.Cross(Vector3.up, along).normalized, sc = CaveMountain.OverMeasured(cave, info.Name);
			Vector3 boxMid = cave.position + cave.rotation * Vector3.Scale(info.Centre, sc), at = boxMid;
			int ax = info.Axis == 0 ? 0 : 2, sideAx = 2 - ax;
			float halfLen = Mathf.Abs(info.Size[ax] * sc[ax]) * 0.5f, halfW = Mathf.Abs(info.Size[sideAx] * sc[sideAx]) * 0.5f, lane = float.PositiveInfinity;
			bool plus = info.OpenPlus && !JoinedEnd(cave, caves, boxMid, along, sideDir, halfLen, halfW, 1f), minus = info.OpenMinus && !JoinedEnd(cave, caves, boxMid, along, sideDir, halfLen, halfW, -1f);
			if (!plus && !minus) return null;
			if (info.Name == CaveTool.Room)
			{
				at = cave.position + cave.rotation * new Vector3(CaveTool.WayInMiddle.x * sc.x, 0f, 0f);
				lane = CaveTool.WayInHalf.x * 1.13f * Mathf.Abs(sc.x) + 1.5f;
			}
			return (x, z) =>
			{
				float s = (x - boxMid.x) * along.x + (z - boxMid.z) * along.z;
				return (plus && s > halfLen - WayInDeep || minus && -s > halfLen - WayInDeep) && Mathf.Abs((x - at.x) * sideDir.x + (z - at.z) * sideDir.z) < lane;
			};
		}
		const float WayInDeep = 4f;

		/// <summary>How far the ground in the open before a den may sink for the ground just inside to go under the floor (m).</summary>
		const float WayInSink = 0.3f;
		/// <summary>How high over the floor ground in a den's room shows (m), and how far under it it is let down.</summary>
		const float GroundShows = 0.05f, GroundHides = 0.08f;

		/// <summary>
		/// The ground just inside a den's way in, showing over the dips of its floor between points outside the room, let down under the floor: a
		/// strip of green across the brown floor before the mouth (Rootweave Caves, 2027-01-02). Let down, not cut out (TakeSheets does that
		/// further in): at the way in the ground goes on outside, and stays level with the floor - none of it in the open sinks
		/// more than WayInSink. How many points it moved.
		/// </summary>
		static int SinkAtWayIn(Terrain land, Transform cave, List<Transform> caves, bool[,] inside, Dictionary<int, Vector2> dugTo)
		{
			HashSet<Collider> own;
			Bounds b;
			int x0, x1, z0, z1;
			System.Func<float, float, bool> way = cave != null && IsDen(InfoOf(cave)) ? WayIn(cave, caves) : null;
			if (way == null || !Reach(land, cave, out own, out b, out x0, out x1, out z0, out z1)) return 0;
			TerrainData data = land.terrainData;
			int res = data.heightmapResolution, w = x1 - x0 + 1, d = z1 - z0 + 1;
			float sx = data.size.x / (res - 1), sz = data.size.z / (res - 1), sy = data.size.y;
			Vector3 o = land.transform.position;
			float[,] kept = data.GetHeights(x0, z0, w, d), h = new float[d, w];
			for (int z = 0; z < d; z++) for (int x = 0; x < w; x++) h[z, x] = o.y + kept[z, x] * sy;
			var cells = new List<Vector2Int>();
			for (int z = 0; z + 1 < d; z++)
				for (int x = 0; x + 1 < w; x++)
					if (!(inside[z + z0, x + x0] && inside[z + z0, x + x0 + 1] && inside[z + z0 + 1, x + x0] && inside[z + z0 + 1, x + x0 + 1]) && way(o.x + (x + x0 + 0.5f) * sx, o.z + (z + z0 + 0.5f) * sz))
						cells.Add(new Vector2Int(x, z));
			if (cells.Count == 0) return 0;
			// (a place in a cell, 0-1 each way, by its corners 00 10 01 11: the ground's two triangles meet along 00-11)
			System.Func<float, float, int, float> share = (u, v, k) => u >= v ? (k == 0 ? 1f - u : k == 1 ? u - v : k == 2 ? 0f : v) : (k == 0 ? 1f - v : k == 1 ? 0f : k == 2 ? v - u : u);
			System.Func<Vector2Int, float, float, Vector3> ground = (c, u, v) =>
			{
				float y = 0f;
				for (int k = 0; k < 4; k++) y += share(u, v, k) * h[c.y + (k >> 1), c.x + (k & 1)];
				return new Vector3(o.x + (x0 + c.x + u) * sx, y, o.z + (z0 + c.y + v) * sz);
			};
			var most = new float[d, w];
			for (int z = 0; z < d; z++) for (int x = 0; x < w; x++) most[z, x] = 1f;
			foreach (Vector2Int c in cells)
				for (int i = 0; i <= Looks; i += 2)
					for (int j = 0; j <= Looks; j += 2)
					{
						// (in the open: no rock over it, or the roof over it and no floor under it)
						float u = (float)i / Looks, v = (float)j / Looks, front, under;
						Vector3 p = ground(c, u, v) + Vector3.up * 0.02f;
						float any = Nearest(p, Vector3.up, Mathf.Max(0.1f, b.max.y - p.y + 1f), own, true);
						if (!float.IsInfinity(any) && (!FrontFirst(p, Vector3.up, b.max.y - p.y + 1f, own, out front) || FrontFirst(p, Vector3.down, p.y - b.min.y + 1f, own, out under))) continue;
						for (int k = 0; k < 4; k++)
						{
							float part = share(u, v, k);
							if (part > 0.05f) most[c.y + (k >> 1), c.x + (k & 1)] = Mathf.Min(most[c.y + (k >> 1), c.x + (k & 1)], WayInSink / part);
						}
					}
			var sunk = new float[d, w];
			for (int pass = 0; pass < 4; pass++)
			{
				var down = new float[d, w];
				bool some = false;
				int by = pass == 0 ? 2 : 1; // (roughly first, then every place: a strip a hand wide shows too)
				foreach (Vector2Int c in cells)
				{
					float lo = Mathf.Min(Mathf.Min(h[c.y, c.x], h[c.y, c.x + 1]), Mathf.Min(h[c.y + 1, c.x], h[c.y + 1, c.x + 1])), hi = Mathf.Max(Mathf.Max(h[c.y, c.x], h[c.y, c.x + 1]), Mathf.Max(h[c.y + 1, c.x], h[c.y + 1, c.x + 1]));
					if (hi <= b.min.y || lo >= b.max.y || hi - lo >= Steep) continue;
					for (int i = 0; i <= Looks; i += by)
						for (int j = 0; j <= Looks; j += by)
						{
							float u = (float)i / Looks, v = (float)j / Looks, under, over, part = 0f;
							Vector3 p = ground(c, u, v);
							if (!Inside(p, own, b, out under, out over) || under <= GroundShows || over <= GroundShows) continue;
							for (int k = 0; k < 4; k++) if (most[c.y + (k >> 1), c.x + (k & 1)] - sunk[c.y + (k >> 1), c.x + (k & 1)] > 0.02f) part += share(u, v, k);
							if (part < 0.15f) continue;
							for (int k = 0; k < 4; k++)
							{
								int a = c.y + (k >> 1), e = c.x + (k & 1);
								float left = most[a, e] - sunk[a, e];
								if (left <= 0.02f || share(u, v, k) < 0.05f) continue;
								down[a, e] = Mathf.Max(down[a, e], Mathf.Min(left, (under + GroundHides) / part));
								some = true;
							}
						}
				}
				if (!some && pass > 0) break;
				for (int z = 0; z < d; z++) for (int x = 0; x < w; x++) { h[z, x] -= down[z, x]; sunk[z, x] += down[z, x]; }
			}
			int n = 0;
			float deepest = 0f;
			for (int z = 0; z < d; z++)
				for (int x = 0; x < w; x++)
				{
					if (sunk[z, x] <= 0f) continue;
					int key = (z + z0) * res + x + x0;
					if (dugTo != null && !dugTo.ContainsKey(key)) dugTo[key] = new Vector2(kept[z, x], -1f);
					kept[z, x] = Mathf.Clamp01((h[z, x] - o.y) / sy);
					deepest = Mathf.Max(deepest, sunk[z, x]);
					n++;
				}
			if (n == 0) return 0;
			data.SetHeights(x0, z0, kept);
			if (dugTo != null)
			{
				// (as kept: the heights are stored rounded)
				float[,] now = data.GetHeights(x0, z0, w, d);
				for (int z = 0; z < d; z++)
					for (int x = 0; x < w; x++)
					{
						Vector2 v;
						if (sunk[z, x] > 0f && dugTo.TryGetValue((z + z0) * res + x + x0, out v)) dugTo[(z + z0) * res + x + x0] = new Vector2(v.x, now[z, x]);
					}
			}
			Debug.Log("[CUSTOM ISLANDS] " + cave.name + ": " + n + " ground points just inside its way in let down under its floor, up to " + deepest.ToString("F2") + " m");
			return n;
		}

		/// <summary>The cells TakeSheets took out (land's id, cell), so a hill built again gets their outside back too.</summary>
		readonly HashSet<KeyValuePair<int, int>> sheets = new HashSet<KeyValuePair<int, int>>();
		/// <summary>Of those, the low ones in a den (a part of one with no floor under it is given back too: nobody falls through beside the floor).</summary>
		readonly HashSet<KeyValuePair<int, int>> lowSheets = new HashSet<KeyValuePair<int, int>>();
		/// <summary>How fine a sheet is cut along the cave's rock (m, its longest side in the air), and at most how many halvings of a cell.</summary>
		const float SheetPiece = 0.3f;
		const int SheetFine = 128;

		/// <summary>
		/// The steep cells left standing across a room, from the hill's top outside down to the den's floor in one 2 m step (a den set
		/// in a hill dug out by hand: three sheets of rock and grass in Rootweave Caves' den, 12-24): AcrossUnderRock leaves them, for a
		/// hole in the hill would open outside. Called by CaveMountain while it builds its hill: the cell goes, and what of its
		/// ground lies outside the caves' rock is given to face (four corners, anticlockwise from above) to be drawn as the hill. Cut finer along
		/// the rock (SheetPiece). How many cells; 0 in the editor (no CaveGround).
		/// </summary>
		/// (12-25: in steps, 0.4-0.65 s at once: over says when the frame's share is used up, done gets how many cells were taken)
		public static System.Collections.IEnumerator TakeSheets(Transform island, System.Action<Vector3, Vector3, Vector3, Vector3> face, System.Func<bool> over, System.Action<int> done, System.Func<Vector3, float> skin = null)
		{
			CaveGround g = island != null ? island.GetComponentInChildren<CaveGround>(true) : null;
			if (g == null) yield break;
			bool backs = Physics.queriesHitBackfaces;
			int taken = 0, low = 0;
			try
			{
				Physics.SyncTransforms();
				var rock = new HashSet<Collider>();
				float roof = float.NegativeInfinity;
				// (the land lies beside the objects the caves are under)
				Transform ground = g.transform.parent != null ? g.transform.parent : g.transform;
				foreach (Terrain land in ground.GetComponentsInChildren<Terrain>())
				{
					TerrainData data = land.terrainData;
					int cells = data.heightmapResolution - 1, was = taken;
					float sx = data.size.x / cells, sz = data.size.z / cells;
					Vector3 o = land.transform.position;
					bool[,] solid = data.GetHoles(0, 0, cells, cells);
					var found = new List<Vector2Int>();
					foreach (Transform cave in g.caves)
					{
						HashSet<Collider> own;
						Bounds b;
						int x0, x1, z0, z1;
						if (cave == null || !Reach(land, cave, out own, out b, out x0, out x1, out z0, out z1)) continue;
						rock.UnionWith(own);
						roof = Mathf.Max(roof, b.max.y);
						bool den = IsDen(InfoOf(cave));
						System.Func<float, float, bool> way = den ? WayIn(cave, g.caves) : null;
						float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
						for (int z = z0; z < z1; z++)
							for (int x = x0; x < x1; x++)
							{
								if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null) yield break; Physics.queriesHitBackfaces = q; }
								var key = new KeyValuePair<int, int>(land.GetInstanceID(), z * cells + x);
								if (!solid[z, x])
								{
									if (g.sheets.Contains(key) && !found.Contains(new Vector2Int(x, z))) found.Add(new Vector2Int(x, z));
									continue;
								}
								float c00 = h[z - z0, x - x0], c10 = h[z - z0, x + 1 - x0], c01 = h[z + 1 - z0, x - x0], c11 = h[z + 1 - z0, x + 1 - x0];
								float top = o.y + Mathf.Max(Mathf.Max(c00, c10), Mathf.Max(c01, c11)) * data.size.y, bottom = o.y + Mathf.Min(Mathf.Min(c00, c10), Mathf.Min(c01, c11)) * data.size.y;
								// (a den's low ground too, 2027-01-02: where its floor lies lower than the ground beside it, flat patches of green came up
								// through the floor along the walls. Not at its way in, where the ground goes on outside: SinkAtWayIn)
								bool steep = top - bottom >= Steep, atWay = den && way != null && way(o.x + (x + 0.5f) * sx, o.z + (z + 0.5f) * sz);
								if (!steep && (!den || atWay) || top <= b.min.y || bottom >= b.max.y || !SheetInRoom(land, o, sx, sz, x, z, own, b, DryFoot(cave), den && !atWay, steep)) continue;
								if (!steep) { low++; g.lowSheets.Add(key); }
								solid[z, x] = false;
								g.sheets.Add(key);
								found.Add(new Vector2Int(x, z));
								taken++;
							}
					}
					if (taken > was)
					{
						// (read again: a hole dug while this went on stays)
						solid = data.GetHoles(0, 0, cells, cells);
						foreach (Vector2Int c in found) solid[c.y, c.x] = false;
						data.SetHoles(0, 0, solid);
					}
					var laid = new Dictionary<int, bool[,]>(); // (each taken cell: where its ground is drawn again)
					foreach (Vector2Int c in found)
					{
						if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null) yield break; Physics.queriesHitBackfaces = q; }
						var again = new bool[EdgeFine, EdgeFine];
						SheetOutside(land, o, sx, sz, c.x, c.y, rock, roof, face, g.lowSheets.Contains(new KeyValuePair<int, int>(land.GetInstanceID(), c.y * cells + c.x)), again);
						laid[c.y * cells + c.x] = again;
					}
					// (and the cells CutIn took out where the hill does not lie over them: OpenAt)
					if (skin != null && CloseCells)
					{
						var open = new List<Vector2Int>();
						var mine = new HashSet<Vector2Int>();
						foreach (var c in g.cutCells) if (c.Key == land.GetInstanceID() && !laid.ContainsKey(c.Value) && !solid[c.Value / cells, c.Value % cells]) mine.Add(new Vector2Int(c.Value % cells, c.Value / cells));
						foreach (Vector2Int c in mine)
						{
							if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null) yield break; Physics.queriesHitBackfaces = q; }
							if (OpenAt(land, o, sx, sz, c.x, c.y, rock, roof, skin, HoleDeep)) open.Add(c);
						}
						int first = open.Count;
						for (int i = 0; i < open.Count; i++)
						{
							// (a cell beside an open one: with less of a step to the hill too)
							for (int dz = -1; dz <= 1; dz++)
								for (int dx = -1; dx <= 1; dx++)
								{
									var by = new Vector2Int(open[i].x + dx, open[i].y + dz);
									if (!mine.Contains(by) || open.Contains(by)) continue;
									if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null) yield break; Physics.queriesHitBackfaces = q; }
									if (OpenAt(land, o, sx, sz, by.x, by.y, rock, roof, skin, HoleStep)) open.Add(by);
								}
							var again = new bool[EdgeFine, EdgeFine];
							SheetOutside(land, o, sx, sz, open[i].x, open[i].y, rock, roof, (q0, q1, q2, q3) => { if (!float.IsPositiveInfinity(skin((q0 + q2) * 0.5f))) face(q0, q1, q2, q3); }, false, again);
							laid[open[i].y * cells + open[i].x] = again;
						}
						if (open.Count > 0) Debug.Log("[CUSTOM ISLANDS] Cave mountain: " + open.Count + " ground cell(s) cut out with no hill over them closed with rock (" + first + " open more than " + HoleDeep + " m down), the first at ("
							+ ((open[0].x + 0.5f) * sx - data.size.x * 0.5f).ToString("F1") + ", " + ((open[0].y + 0.5f) * sz - data.size.z * 0.5f).ToString("F1") + ") from the map's middle");
					}
					// (the ground left at the edge of what was taken out: where it stands over a den's floor one saw - and could walk - under it, out to
					// the sea: Ironreef Caverns' dead end, its floor 1 to 2 m lower than the grass before it, and beside the arches of Rootweave Caves'
					// bear dens, 2027-01-02)
					foreach (Transform cave in g.caves)
					{
						HashSet<Collider> own;
						Bounds b;
						int x0, x1, z0, z1;
						if (cave == null || !IsDen(InfoOf(cave)) || !Reach(land, cave, out own, out b, out x0, out x1, out z0, out z1)) continue;
						solid = data.GetHoles(0, 0, cells, cells);
						Transform walled = DryFoot(cave) && InfoOf(cave).Name == CaveTool.Room ? cave : null;
						int hung = 0, floored = 0;
						float hungMost = 0f;
						var bits = new List<EdgeBit>();
						for (int z = z0; z < z1; z++)
							for (int x = x0; x < x1; x++)
							{
								if (solid[z, x]) continue;
								if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null || cave == null) yield break; Physics.queriesHitBackfaces = q; }
								EdgeDown(land, o, sx, sz, x, z, solid, laid, own, b, rock, walled, bits);
								if (!laid.ContainsKey(z * cells + x)) floored += FloorUnder(land, o, sx, sz, x, z, own, b, rock, face);
							}
						var under = new UnderGround { Own = own, Rock = rock, Walled = walled, High = b.size.y + 1f, Ground = p => GroundAt(land, o, sx, sz, p, solid, laid) };
						foreach (EdgeBit e in bits)
						{
							if (e.Shut || e.Deep < UnderGround.Body) continue;
							if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null || cave == null) yield break; Physics.queriesHitBackfaces = q; }
							if (under.Out(e, UnderGround.Body)) e.Shut = e.Walk = e.Round = true;
						}
						foreach (bool more in Beside(bits, under))
							if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null || cave == null) yield break; Physics.queriesHitBackfaces = q; }
						int swims = 0;
						System.Func<Vector3, bool> middle = null;
						foreach (EdgeBit e in bits)
						{
							if (((e.P0 + e.P1) * 0.5f).y - e.Deep > -FloodedBy) continue;
							if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null || cave == null) yield break; Physics.queriesHitBackfaces = q; }
							if (middle == null) middle = WayInMiddle(cave, g.caves);
							if (middle((e.P0 + e.P1) * 0.5f)) continue;
							e.Top = SwimTop(e, b.size.y + 1f, own, rock, walled);
							if (e.Top > 0f) { swims++; if (!e.Shut) e.Shut = e.Walk = true; }
						}
						int walks = 0, between = EdgesBetween(bits, own, b.size.y + 1f);
						foreach (EdgeBit e in bits)
						{
							if (!e.Shut) continue;
							if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null || cave == null) yield break; Physics.queriesHitBackfaces = q; }
							float up = e.Walk && !(e.Round && e.Deep <= RoundTop) ? WalkTop(e, own, b.size.y + 1f) : e.Deep;
							up = Mathf.Min(e.Deep, Mathf.Max(up, e.Top));
							Vector3 f0 = e.P0 + Vector3.down * (e.Deep + EdgeIn), f1 = e.P1 + Vector3.down * (e.Deep + EdgeIn);
							Vector3 t0 = up < e.Deep ? f0 + Vector3.up * (up + EdgeIn) : e.P0, t1 = up < e.Deep ? f1 + Vector3.up * (up + EdgeIn) : e.P1;
							// (its front toward where the ground is gone)
							if (Vector3.Dot(Vector3.Cross(f1 - t0, f0 - t1), -e.To) >= 0f) face(t0, t1, f1, f0); else face(t1, t0, f0, f1);
							hung++; hungMost = Mathf.Max(hungMost, up); if (e.Walk) walks++;
						}
						var ends = new int[1];
						if (walled == null)
							foreach (bool more in EndsUnderGround(land, o, sx, sz, cave, g.caves, own, b, solid, laid, face, ends))
								if (over()) { bool q = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = backs; yield return null; if (land == null || cave == null) yield break; Physics.queriesHitBackfaces = q; }
						if (ends[0] > 0) Debug.Log("[CUSTOM ISLANDS] Cave mountain: " + cave.name + " at (" + cave.position.x.ToString("F0") + ", " + cave.position.z.ToString("F0") + "): " + (ends[0] * EndStep).ToString("F1") + " m of its open end lay under the ground: closed with rock");
						if (hung + floored > 0) Debug.Log("[CUSTOM ISLANDS] Cave mountain: " + cave.name + " at (" + cave.position.x.ToString("F0") + ", " + cave.position.z.ToString("F0") + "): " + hung + " edge(s) of the ground closed down to its floor (" + walks + " to keep a player in, " + between + " between others, " + swims + " as high as a swimmer sees out), the highest " + hungMost.ToString("F1") + " m"
							+ (floored > 0 ? "; " + floored + " place(s) of its room with no floor laid with rock" : ""));
					}
				}
			}
			finally { Physics.queriesHitBackfaces = backs; }
			if (low > 0) Debug.Log("[CUSTOM ISLANDS] Cave mountain: " + low + " of the ground cells taken out of the caves' rooms were low ones, showing over a den's floor");
			done(taken);
		}

		/// <summary>Whether some of a cell's ground stands in the piece's room, clear of its floor and its roof. walled: a room only where
		/// its rock is round it on most sides (Walled); beside: and by its front corners, where it is not (a steep sheet, or low ground
		/// no more than LowBeside over the floor - higher it lies outside, over the rock's foot).</summary>
		static bool SheetInRoom(Terrain land, Vector3 o, float sx, float sz, int x, int z, HashSet<Collider> own, Bounds b, bool walled, bool beside, bool steep)
		{
			bool some = false, high = false;
			for (int i = 0; i <= Looks; i++)
				for (int j = 0; j <= Looks; j++)
				{
					Vector3 p = new Vector3(o.x + (x + (float)i / Looks) * sx, 0f, o.z + (z + (float)j / Looks) * sz);
					p.y = o.y + land.SampleHeight(p);
					float under, over;
					if (p.y <= b.min.y || p.y >= b.max.y || !Inside(p, own, b, out under, out over) || under <= GroundShows || over <= GroundShows) continue;
					if (!walled || Walled(p, own)) return true;
					if (beside) some = true;
					if (!steep && under > LowBeside) high = true;
				}
			return some && !high;
		}
		const float LowBeside = 1f;

		/// <summary>
		/// A cell cut out of a den's room, its corners let down under the floor, where the den's floor has a gap: under the roof, and no rock
		/// under it at all - a hole into the sea 1.2 m wide in Ranger Landing's den (2027-01-02). The ground there again as rock, as deep as it
		/// was let down. How many places.
		/// </summary>
		static int FloorUnder(Terrain land, Vector3 o, float sx, float sz, int x, int z, HashSet<Collider> own, Bounds b, HashSet<Collider> rock, System.Action<Vector3, Vector3, Vector3, Vector3> face)
		{
			const int n = 8;
			var at = new Vector3[n + 1, n + 1];
			for (int i = 0; i <= n; i++)
				for (int j = 0; j <= n; j++)
				{
					Vector3 p = new Vector3(o.x + (x + (float)i / n) * sx, 0f, o.z + (z + (float)j / n) * sz);
					p.y = o.y + land.SampleHeight(p);
					at[i, j] = p;
				}
			// (only ground let down under the floor: at each corner the floor's underside just over it - not ground that stood in a way through)
			for (int k = 0; k < 4; k++)
			{
				Vector3 c = at[(k & 1) * n, (k >> 1) * n];
				float front, up = Nearest(c, Vector3.up, b.max.y - c.y + 1f, own, true);
				if (up > Under + 0.4f || FrontFirst(c, Vector3.up, b.max.y - c.y + 1f, own, out front)) return 0;
			}
			int laid = 0;
			for (int i = 0; i < n; i++)
				for (int j = 0; j < n; j++)
				{
					Vector3 m = (at[i, j] + at[i + 1, j + 1]) * 0.5f;
					float front;
					if (!FrontFirst(m, Vector3.up, b.max.y - m.y + 1f, own, out front) || front < 1f || !float.IsInfinity(Nearest(m + Vector3.up * 1f, Vector3.down, 60f, rock, true))) continue;
					// (a little out past it, in under the floor round it)
					Vector3 w = new Vector3(sx / n, 0f, sz / n) * 0.5f;
					face(at[i, j] + new Vector3(-w.x, 0f, -w.z), at[i, j + 1] + new Vector3(-w.x, 0f, w.z), at[i + 1, j + 1] + new Vector3(w.x, 0f, w.z), at[i + 1, j] + new Vector3(w.x, 0f, -w.z));
					laid++;
				}
			return laid;
		}

		/// <summary>How many parts a taken cell's side is looked at in (EdgeDown), and the most of them in one face.</summary>
		const int EdgeFine = 64, EdgePiece = 8;

		/// <summary>
		/// Rock from the ground's edges down to the den's floor: along the sides of a taken-out cell, and of the parts of it drawn again
		/// (laid: a taken cell's parts, [along x, along z]), wherever ground ends with the den's floor open under it: each edge, and whether it is to be closed (bits).
		/// </summary>
		static void EdgeDown(Terrain land, Vector3 o, float sx, float sz, int x, int z, bool[,] solid, Dictionary<int, bool[,]> laid, HashSet<Collider> own, Bounds b, HashSet<Collider> rock, Transform walled, List<EdgeBit> bits)
		{
			int cells = solid.GetLength(0);
			bool[,] mine;
			laid.TryGetValue(z * cells + x, out mine);
			// (a part of this cell or of one beside it, in this cell's parts: whether there is ground)
			System.Func<int, int, bool> there = (i, j) =>
			{
				int cx = x + (i < 0 ? -1 : i >= EdgeFine ? 1 : 0), cz = z + (j < 0 ? -1 : j >= EdgeFine ? 1 : 0);
				if (cx == x && cz == z) return mine != null && mine[i, j];
				if (cx < 0 || cz < 0 || cx >= cells || cz >= cells || solid[cz, cx]) return true;
				bool[,] theirs;
				return laid.TryGetValue(cz * cells + cx, out theirs) && theirs[(i + EdgeFine) % EdgeFine, (j + EdgeFine) % EdgeFine];
			};
			System.Func<float, float, Vector3> top = (i, j) =>
			{
				Vector3 p = new Vector3(o.x + (x + i / EdgeFine) * sx, 0f, o.z + (z + j / EdgeFine) * sz);
				p.y = o.y + land.SampleHeight(p);
				return p;
			};
			System.Func<Vector3, float> drop = p =>
			{
				float under;
				return p.y > b.min.y && FrontFirst(p + Vector3.up * 0.02f, Vector3.down, p.y - b.min.y + 1f, own, out under) ? under - 0.02f : -1f;
			};
			for (int way = 0; way < 4; way++)
			{
				// (the ground on this side of a part with none: -x, +x, -z, +z)
				int dx = way == 0 ? -1 : way == 1 ? 1 : 0, dz = way == 2 ? -1 : way == 3 ? 1 : 0;
				for (int line = 0; line < EdgeFine; line++)
				{
					// (inside the cell only where some of it is drawn again)
					if (mine == null && line != (way % 2 == 0 ? 0 : EdgeFine - 1)) continue;
					int from = -1;
					for (int k = 0; k <= EdgeFine; k++)
					{
						bool edge = false;
						if (k < EdgeFine) { int i = dx != 0 ? line : k, j = dx != 0 ? k : line; edge = !there(i, j) && there(i + dx, j + dz); }
						if (from >= 0 && (!edge || k - from >= EdgePiece))
						{
							float side = line + (way % 2 == 0 ? 0f : 1f);
							Vector3 p0 = dx != 0 ? top(side, from) : top(from, side), p1 = dx != 0 ? top(side, k) : top(k, side);
							// (to the deepest of the floor under it: beside a ledge of the den's wall one end had the ledge under it, the other the floor)
							float deep = -1f;
							for (int a = 0; a <= 8; a++) deep = Mathf.Max(deep, drop(Vector3.Lerp(p0, p1, a / 8f)));
							if (deep > EdgeShows)
							{
								Vector3 mid = (p0 + p1) * 0.5f, to = new Vector3(dx, 0f, dz);
								var bit = new EdgeBit { P0 = p0, P1 = p1, To = to, Deep = deep };
								bit.Shut = deep <= EdgeMost && SeenOutUnder(mid, to, deep, b.size.y + 1f, own, rock, walled);
								if (!bit.Shut && WalksOutUnder(mid, to, deep, b.size.y + 1f, own, rock, walled)) bit.Shut = bit.Walk = true;
								bits.Add(bit);
							}
							from = -1;
						}
						if (edge && from < 0) from = k;
					}
				}
			}
		}
		// (the floor nearer under it than EdgeShows: nothing to see - low strips stood along the floor as a black saw, Ironreef Caverns' way in;
		// farther than EdgeMost: ground over the roof or up in the wall, no edge by a floor; EdgeIn: how far on into the floor)
		const float EdgeShows = 0.3f, EdgeMost = 2.5f, EdgeIn = 0.15f;

		/// <summary>A piece of the ground's edge over a den's floor: its two ends, the way toward the ground, how far down the floor is.</summary>
		sealed class EdgeBit
		{
			public Vector3 P0, P1, To;
			public float Deep;
			/// <summary>Closed with rock; and because one could walk out under it (WalksOutUnder).</summary>
			public bool Shut, Walk;
			/// <summary>Closed for a way out that goes on through the room behind it first (UnderGround).</summary>
			public bool Round;
			/// <summary>In a flooded room: how high over the floor it is closed (SwimTop).</summary>
			public float Top;
		}
		const float FloodedBy = 1.15f; // (a floor this far under the sea: one swims there)

		/// <summary>
		/// In a flooded room, how high over the floor one looks out under an edge of the ground (0: nowhere): one swims out at any height, and sees
		/// out looking up. Rootweave Caves' flooded passage, beside its mouth: the hillside 5 to 17 m over the floor, closed 2 m high as
		/// for somebody on foot, sky and palms from below over it (2027-01-02).
		/// </summary>
		static float SwimTop(EdgeBit e, float high, HashSet<Collider> own, HashSet<Collider> rock, Transform walled)
		{
			Vector3 foot = (e.P0 + e.P1) * 0.5f + Vector3.down * e.Deep;
			float top = 0f, front;
			for (float h = Mathf.Min(0.25f, e.Deep * 0.5f); h < e.Deep; h += 0.5f)
			{
				Vector3 p = foot + Vector3.up * h;
				// (under the room's roof on this side, and no rock that faces here on the other)
				if (!FrontFirst(p - e.To * 0.4f, Vector3.up, high, own, out front) || FrontFirst(p + e.To * 0.02f, e.To, 60f, rock, out front) || ArchWall(walled, p, e.To) < 60f) continue;
				top = h + 0.25f;
			}
			return top > e.Deep - 0.6f ? e.Deep : top;
		}

		const float EndStep = 0.25f, EndClimbs = 1.2f, EndDeep = 6f;

		/// <summary>
		/// A den's open end where the ground lies over it: the shell just ends there, and one looked and swam out into the space under the hill -
		/// Rootweave Caves' flooded passage, its end 27 m wide, its way in 16 (2027-01-02). Rock along it from the floor to the roof, or to the
		/// ground if that is lower: never higher than the ground, so nothing anyone walks or swims through over it is closed. One step for
		/// each place looked at; count: how many steps of EndStep were closed.
		/// </summary>
		static IEnumerable<bool> EndsUnderGround(Terrain land, Vector3 o, float sx, float sz, Transform cave, List<Transform> caves, HashSet<Collider> own, Bounds b, bool[,] solid, Dictionary<int, bool[,]> laid,
			System.Action<Vector3, Vector3, Vector3, Vector3> face, int[] count)
		{
			PropInfo info = InfoOf(cave);
			if (info == null || info.Name == CaveTool.Room || !(info.OpenPlus || info.OpenMinus)) yield break;
			Vector3 along = cave.rotation * (info.Axis == 0 ? Vector3.right : Vector3.forward);
			along.y = 0f;
			if (along.sqrMagnitude < 1e-4f) yield break;
			along.Normalize();
			Vector3 side = Vector3.Cross(Vector3.up, along).normalized, sc = CaveMountain.OverMeasured(cave, info.Name), mid = cave.position + cave.rotation * Vector3.Scale(info.Centre, sc);
			int ax = info.Axis == 0 ? 0 : 2;
			float halfLen = Mathf.Abs(info.Size[ax] * sc[ax]) * 0.5f, halfW = Mathf.Abs(info.Size[2 - ax] * sc[2 - ax]) * 0.5f, high = b.size.y + 1f;
			System.Func<float, float, bool> way = WayIn(cave, caves);
			foreach (float end in new[] { 1f, -1f })
			{
				if (!(end > 0f ? info.OpenPlus : info.OpenMinus) || JoinedEnd(cave, caves, mid, along, side, halfLen, halfW, end)) continue;
				var lows = new List<Vector3>(); var tops = new List<Vector3>(); var shuts = new List<bool>(); var joins = new List<bool>(); var floors = new List<float>();
				bool had = false;
				float y = mid.y;
				for (float s = -halfW - EndStep; s <= halfW + EndStep; s += EndStep)
				{
					yield return true;
					// (the outermost place along the den there with its floor under and its roof over)
					bool found = false;
					Vector3 p = Vector3.zero;
					float under = 0f, above = 0f;
					for (float l = halfLen + 1f; l >= halfLen - EndDeep && !found; l -= EndStep)
						for (int k = 0; k < 6 && !found; k++)
						{
							p = mid + side * s + along * (end * l);
							p.y = k == 0 ? y : b.min.y + b.size.y * k / 6f;
							found = FrontFirst(p, Vector3.down, high, own, out under) && FrontFirst(p, Vector3.up, high, own, out above) && under + above > 0.5f;
						}
					if (!found) { had = false; continue; }
					y = p.y - under + Mathf.Min(1.2f, (under + above) * 0.5f);
					float floor = p.y - under, roof = p.y + above, ground = GroundAt(land, o, sx, sz, p + along * (end * 0.35f), solid, laid);
					// (in the way in only where nobody walks up it: a path that climbs out gets no lip)
					bool shut = ground > floor + (way != null && way(p.x, p.z) ? EndClimbs : EdgeShows);
					Vector3 low = new Vector3(p.x, floor - EdgeIn, p.z), top = new Vector3(p.x, Mathf.Clamp(ground, floor - EdgeIn, roof + 0.05f), p.z);
					lows.Add(low); tops.Add(top); shuts.Add(shut); joins.Add(had); floors.Add(floor);
					had = true;
				}
				// (a flooded den only, half of its end's floor or more under the sea: a dry one's end is left as it is)
				floors.Sort();
				if (floors.Count == 0 || floors[floors.Count / 2] > -FloodedBy) continue;
				for (int n = 1; n < lows.Count; n++)
				{
					if (!joins[n] || !(shuts[n] || shuts[n - 1])) continue;
					Vector3 low = lows[n], top = tops[n], low0 = lows[n - 1], top0 = tops[n - 1];
					// (its front into the den)
					if (Vector3.Dot(Vector3.Cross(low - top0, low0 - top), -along * end) >= 0f) face(top0, top, low, low0); else face(top, top0, low0, low);
					count[0]++;
				}
			}
		}

		/// <summary>The middle of a den's way in, a third of its width: nothing is closed there for a swimmer.</summary>
		static System.Func<Vector3, bool> WayInMiddle(Transform cave, List<Transform> caves)
		{
			PropInfo info = InfoOf(cave);
			System.Func<float, float, bool> way = WayIn(cave, caves);
			if (info == null || way == null) return p => false;
			Vector3 along = cave.rotation * (info.Axis == 0 ? Vector3.right : Vector3.forward), sc = CaveMountain.OverMeasured(cave, info.Name), mid = cave.position + cave.rotation * Vector3.Scale(info.Centre, sc);
			along.y = 0f;
			Vector3 side = Vector3.Cross(Vector3.up, along.normalized);
			int sideAx = info.Axis == 0 ? 2 : 0;
			float half = Mathf.Abs(info.Size[sideAx] * sc[sideAx]) * 0.5f;
			return p => way(p.x, p.z) && Mathf.Abs(Vector3.Dot(p - mid, side)) < half * 0.35f;
		}
		const float RoundTop = 3.5f; // (such a piece goes up to the ground, if that is no higher over the floor)

		/// <summary>The ground over or under a point, minus infinity where a cell is taken out and not laid again there.</summary>
		static float GroundAt(Terrain land, Vector3 o, float sx, float sz, Vector3 p, bool[,] solid, Dictionary<int, bool[,]> laid)
		{
			int cells = solid.GetLength(0);
			float u = (p.x - o.x) / sx, v = (p.z - o.z) / sz;
			int x = Mathf.FloorToInt(u), z = Mathf.FloorToInt(v);
			if (x < 0 || z < 0 || x >= cells || z >= cells) return float.NegativeInfinity;
			if (!solid[z, x])
			{
				bool[,] mine;
				if (!laid.TryGetValue(z * cells + x, out mine) || !mine[Mathf.Min(EdgeFine - 1, (int)((u - x) * EdgeFine)), Mathf.Min(EdgeFine - 1, (int)((v - z) * EdgeFine))]) return float.NegativeInfinity;
			}
			return o.y + land.SampleHeight(p);
		}

		/// <summary>The low ends of an edge closed by UnderGround.Out, beside it and open under the same ground: closed too. One step for each looked at.</summary>
		static IEnumerable<bool> Beside(List<EdgeBit> bits, UnderGround under)
		{
			var todo = new Queue<EdgeBit>(bits.Where(e => e.Round));
			while (todo.Count > 0)
			{
				EdgeBit by = todo.Dequeue();
				foreach (EdgeBit e in bits)
				{
					if (e.Shut || !(Meets(e.P0, by.P0) || Meets(e.P0, by.P1) || Meets(e.P1, by.P0) || Meets(e.P1, by.P1))) continue;
					yield return true;
					if (!under.Out(e, EdgeShows)) continue;
					e.Shut = e.Walk = e.Round = true;
					todo.Enqueue(e);
				}
			}
		}
		static bool Meets(Vector3 a, Vector3 b) { return Mathf.Abs(a.x - b.x) < 0.03f && Mathf.Abs(a.z - b.z) < 0.03f; }

		/// <summary>
		/// The space under the ground beside a den's room, gone through in steps from under an edge: whether one comes out of the room there, below
		/// the island. Ironreef Caverns' dead end: the ground reached into the room as a square corner, the room went on behind both its edges,
		/// and round the corner it was a passage 1 m wide past the rock that closed the edge next to it (2027-01-02).
		/// </summary>
		sealed class UnderGround
		{
			public const float Body = 1.15f; // (a player bent down)
			const float Step = 0.3f, Far = 4f;
			public HashSet<Collider> Own, Rock;
			public Transform Walled;
			public float High;
			public System.Func<Vector3, float> Ground;
			readonly Dictionary<Vector3Int, bool> shut = new Dictionary<Vector3Int, bool>();
			static readonly Vector3[] Ways = { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };

			struct Place { public Vector3 Floor; public int Outside; }

			/// <summary>clear: how much room between floor and ground it takes.</summary>
			public bool Out(EdgeBit e, float clear)
			{
				if (e.Deep < clear) return false;
				Vector3 foot = (e.P0 + e.P1) * 0.5f + Vector3.down * e.Deep, from = foot - e.To * 0.3f;
				float look = Mathf.Min(0.5f, e.Deep * 0.5f);
				bool body = clear >= Body;
				// (he stands in the room before it, and nothing of rock between)
				if (body && !InRoom(foot - e.To * 0.45f + Vector3.up * 0.6f, Own, High) && !InRoom(foot - e.To * 0.45f + Vector3.up * 1.2f, Own, High)) return false;
				if (Stopped(from + Vector3.up * look, e.To, 0.6f)) return false;
				int kind = body ? 1 : 0;
				var seen = new HashSet<Vector3Int>();
				var todo = new Queue<Place>();
				Place first;
				if (float.IsNegativeInfinity(Ground(foot + e.To * 0.3f))) return false;
				if (!Stand(foot + e.To * 0.3f + Vector3.up * 0.3f, clear, out first.Floor)) return float.IsNegativeInfinity(first.Floor.y);
				first.Outside = 0;
				Vector3 start = first.Floor;
				Vector3Int key = Key(first.Floor, start, kind);
				seen.Add(key); todo.Enqueue(first);
				bool was;
				if (shut.TryGetValue(Key(start, Vector3.zero, kind), out was)) return !was;
				bool got = false;
				while (todo.Count > 0 && !got && seen.Count < 800)
				{
					Place at = todo.Dequeue();
					foreach (Vector3 way in Ways)
					{
						Place next;
						Vector3 p = at.Floor + way * Step;
						Vector3 flat = p - start; flat.y = 0f;
						if (flat.sqrMagnitude > Far * Far) continue;
						if (Stopped(at.Floor + Vector3.up * look, way, Step + (body ? 0.2f : 0f)) || body && Stopped(at.Floor + Vector3.up * 1.05f, way, Step + 0.2f)) continue;
						float ground = Ground(p);
						if (float.IsNegativeInfinity(ground) || ground < at.Floor.y + clear) continue;
						if (!Stand(p + Vector3.up * 0.3f, clear, out next.Floor)) { if (float.IsNegativeInfinity(next.Floor.y)) { got = true; break; } continue; }
						key = Key(next.Floor, start, kind);
						if (!seen.Add(key)) continue;
						next.Outside = InRoom(next.Floor + Vector3.up * Mathf.Min(1f, (ground - next.Floor.y) * 0.5f), Own, High) ? 0 : at.Outside + 1;
						if (next.Outside >= 4) { got = true; break; }
						todo.Enqueue(next);
					}
				}
				shut[Key(start, Vector3.zero, kind)] = !got;
				return got;
			}

			static Vector3Int Key(Vector3 p, Vector3 from, int kind) { return new Vector3Int(Mathf.RoundToInt((p.x - from.x) / Step), Mathf.RoundToInt((p.y - from.y) * 2f) * 2 + kind, Mathf.RoundToInt((p.z - from.z) / Step)); }

			bool Stopped(Vector3 p, Vector3 way, float len) { return !float.IsInfinity(Nearest(p, way, len, Rock, false)) || ArchWall(Walled, p, way) < len; }

			/// <summary>The floor under a point and the ground over it far enough apart; y minus infinity: no floor for 3 m.</summary>
			bool Stand(Vector3 p, float clear, out Vector3 floor)
			{
				floor = p;
				float down = Nearest(p + Vector3.up * 0.3f, Vector3.down, 3.6f, Rock, false), ground = Ground(p);
				if (float.IsInfinity(down)) { floor.y = float.NegativeInfinity; return false; }
				floor.y = p.y + 0.3f - down;
				return ground >= floor.y + clear;
			}
		}

		/// <summary>
		/// A piece between two closed ones closed too: along a stepped edge every other piece faces another way and was judged alone - 6 cm
		/// slits of sky low over Ironreef Caverns' dead end's floor, 2027-01-02. Not in the free room. How many.
		/// </summary>
		static int EdgesBetween(List<EdgeBit> bits, HashSet<Collider> own, float high)
		{
			int all = 0;
			System.Func<Vector3, Vector2Int> at = p => new Vector2Int(Mathf.RoundToInt(p.x * 50f), Mathf.RoundToInt(p.z * 50f));
			for (int pass = 0; pass < 3; pass++)
			{
				var ends = new HashSet<Vector2Int>();
				foreach (EdgeBit e in bits) if (e.Shut) { ends.Add(at(e.P0)); ends.Add(at(e.P1)); }
				System.Func<Vector3, bool> by = p =>
				{
					Vector2Int c = at(p);
					for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (ends.Contains(new Vector2Int(c.x + i, c.y + k))) return true;
					return false;
				};
				int n = 0;
				foreach (EdgeBit e in bits)
				{
					Vector3 flat = e.P1 - e.P0; flat.y = 0f;
					if (e.Shut || flat.magnitude > 0.2f || !by(e.P0) || !by(e.P1)) continue;
					bool room = false;
					for (float h = Mathf.Min(0.5f, e.Deep * 0.5f); h < e.Deep && !room; h += 0.5f) room = RoomBothSides(e, h, own, high);
					if (!room) { e.Shut = true; n++; }
				}
				all += n;
				if (n == 0) break;
			}
			return all;
		}

		/// <summary>In the den's free room: its floor under, its roof over and its walls round the point.</summary>
		static bool InRoom(Vector3 p, HashSet<Collider> own, float high)
		{
			float front;
			return FrontFirst(p, Vector3.up, high, own, out front) && FrontFirst(p, Vector3.down, high, own, out front) && Walled(p + Vector3.down * 0.5f, own);
		}

		static bool RoomBothSides(EdgeBit e, float up, HashSet<Collider> own, float high)
		{
			Vector3 p = (e.P0 + e.P1) * 0.5f + Vector3.down * (e.Deep - up);
			return InRoom(p + e.To * 0.4f, own, high) && InRoom(p - e.To * 0.4f, own, high);
		}

		/// <summary>How high the rock goes where one could walk out: to the ground, or to where the room goes on over it.</summary>
		static float WalkTop(EdgeBit e, HashSet<Collider> own, float high)
		{
			for (float h = WalkHigh; h < e.Deep; h += 0.5f) if (RoomBothSides(e, h, own, high)) return Mathf.Max(WalkHigh - 0.05f, h - 0.25f);
			return e.Deep;
		}
		const float WalkHigh = 2.25f;

		/// <summary>
		/// Whether a player gets from the den's floor out under an edge of its ground, however high the ground hangs there: he stands in the room
		/// before it, nothing in his way at knee, chest and head, and it is no room behind it. Temperance Remade's bear den, its front corner:
		/// the ground 3 to 9 m over the floor, over EdgeMost, and he walked out below the island (2027-01-02).
		/// </summary>
		static bool WalksOutUnder(Vector3 mid, Vector3 to, float deep, float high, HashSet<Collider> own, HashSet<Collider> rock, Transform walled)
		{
			if (deep < 1.2f) return false;
			Vector3 foot = mid + Vector3.down * deep, from = foot - to * 0.45f;
			if (!InRoom(from + Vector3.up * 0.6f, own, high) && !InRoom(from + Vector3.up * 1.2f, own, high)) return false;
			foreach (float h in WalkLooks)
			{
				if (h > deep) break;
				if (!float.IsInfinity(Nearest(from + Vector3.up * h, to, 1.05f, rock, false)) || ArchWall(walled, from + Vector3.up * h, to) < 1.05f) return false;
			}
			return !InRoom(foot + to * 0.6f + Vector3.up, own, high);
		}
		static readonly float[] WalkLooks = { 0.5f, 1.1f, 1.6f };

		/// <summary>
		/// Whether one looks out of the den under an edge of its ground (mid: the edge's middle, to: toward the ground): past it no rock that
		/// faces there - the den's own wall close behind had a slab of rock hung before it (Rootweave Caves' bear den, 2027-01-02) - nor the
		/// wall to come round a lone den's arch (walled), and not the same room going on behind it.
		/// </summary>
		static bool SeenOutUnder(Vector3 mid, Vector3 to, float deep, float high, HashSet<Collider> own, HashSet<Collider> rock, Transform walled)
		{
			float front;
			for (int i = 1; i <= 2; i++)
			{
				Vector3 p = mid + to * (0.5f * i) + Vector3.down * (deep * 0.5f);
				if (FrontFirst(p, Vector3.up, high, own, out front) && FrontFirst(p, Vector3.down, high, own, out front) && Walled(p + Vector3.down * 0.5f, own)) return false;
			}
			for (int i = 1; i <= 3; i++)
			{
				Vector3 p = mid + to * 0.02f + Vector3.down * (deep * 0.25f * i);
				if (FrontFirst(p, to, 60f, rock, out front)) continue;
				if (ArchWall(walled, p, to) < Nearest(p, to, 60f, rock, true)) continue;
				return true;
			}
			return false;
		}

		/// <summary>How far from a point, that way, the wall to come round a lone den's arch is (walled null: none); infinity = not met.</summary>
		static float ArchWall(Transform walled, Vector3 p, Vector3 to)
		{
			if (walled == null) return float.PositiveInfinity;
			float size = Mathf.Max(0.1f, CaveMountain.OverMeasured(walled, CaveTool.Room).x);
			Quaternion back = Quaternion.Inverse(walled.rotation);
			Vector3 at = back * (p - walled.position) / size, way = back * to / size;
			float far = Mathf.Abs(way.z) > 1e-5f ? (CaveTool.WallPlane - at.z) / way.z : -1f;
			Vector3 q = at + way * far, off = q - (Vector3)CaveTool.WayInMiddle;
			return far > 0f && CaveTool.WayInQ(q.x, q.y) >= 1f && Mathf.Abs(off.x) < WallHalfWide && off.y > -5f && off.y < 8f ? far : float.PositiveInfinity;
		}
		const float WallHalfWide = 6.2f; // (a lone den's wall beside its arch, CaveTool.PlugOpening: as wide as the den's hollow there)

		/// <summary>The parts of a cell's ground with none of the caves' rock over them, in squares cut in four along that rock. bare: and
		/// those under a roof with no floor under them.</summary>
		static void SheetOutside(Terrain land, Vector3 o, float sx, float sz, int x, int z, HashSet<Collider> rock, float roof, System.Action<Vector3, Vector3, Vector3, Vector3> face, bool bare, bool[,] laid = null)
		{
			var at = new Dictionary<int, Vector3>();
			var open = new Dictionary<int, bool>();
			System.Func<int, int, Vector3> point = (i, j) =>
			{
				Vector3 p;
				if (at.TryGetValue(i * 1000 + j, out p)) return p;
				p = new Vector3(o.x + (x + (float)i / SheetFine) * sx, 0f, o.z + (z + (float)j / SheetFine) * sz);
				p.y = o.y + land.SampleHeight(p);
				return at[i * 1000 + j] = p;
			};
			System.Func<int, int, bool> outside = (i, j) =>
			{
				bool is0;
				if (open.TryGetValue(i * 1000 + j, out is0)) return is0;
				Vector3 p = point(i, j);
				bool none = p.y >= roof || float.IsInfinity(Nearest(p + Vector3.up * 0.02f, Vector3.up, roof - p.y + 1f, rock, true));
				float front;
				if (!none && bare) none = FrontFirst(p + Vector3.up * 0.02f, Vector3.up, roof - p.y + 1f, rock, out front) && !FrontFirst(p + Vector3.up * 0.02f, Vector3.down, 60f, rock, out front);
				return open[i * 1000 + j] = none;
			};
			const int Look = SheetFine / 8; // (rock looked for over points at most this far apart)
			var todo = new Stack<Vector3Int>(); // (corner i, j and the square's side)
			for (int i = 0; i < SheetFine; i += SheetFine / 2)
				for (int j = 0; j < SheetFine; j += SheetFine / 2) todo.Push(new Vector3Int(i, j, SheetFine / 2));
			while (todo.Count > 0)
			{
				Vector3Int s = todo.Pop();
				int i = s.x, j = s.y, w = s.z, step = Mathf.Min(w, Look), of = 0, n = 0;
				for (int k = 0; k <= w; k += step)
					for (int l = 0; l <= w; l += step) { of++; if (outside(i + k, j + l)) n++; }
				if (n == 0) continue;
				Vector3 a = point(i, j), b = point(i, j + w), c = point(i + w, j + w), d = point(i + w, j);
				bool split;
				if (n < of) split = w > 1 && (w > Look || Mathf.Max((c - a).magnitude, (d - b).magnitude) > SheetPiece);
				else
				{
					// (wholly outside: in one piece where it is flat)
					float mid = w > 1 ? point(i + w / 2, j + w / 2).y : a.y;
					split = w > Look && (Mathf.Abs(mid - (a.y + c.y) * 0.5f) > 0.01f || Mathf.Abs(mid - (b.y + d.y) * 0.5f) > 0.01f);
				}
				if (split)
				{
					int h = w / 2;
					todo.Push(new Vector3Int(i, j, h)); todo.Push(new Vector3Int(i + h, j, h)); todo.Push(new Vector3Int(i, j + h, h)); todo.Push(new Vector3Int(i + h, j + h, h));
				}
				else
				{
					// (the smallest squares half under the rock's edge too: left out, they were a saw of slits with the sky in it between that
					// ground and the den's wall, The Coldhold Vault and Saga Drift beside their arches, 2027-01-02)
					// (a corner that came through the rock into the room is drawn back to just past that rock: teeth up to 1.2 m hung from the
					// ceiling in Thunderhead Array's den, 2027-01-02)
					if (n < of)
					{
						var at4 = new[] { a, b, c, d };
						var out4 = new[] { outside(i, j), outside(i, j + w), outside(i + w, j + w), outside(i + w, j) };
						for (int k = 0; k < 4; k++)
						{
							float roofUp;
							if (out4[k] || !(out4[(k + 1) % 4] || out4[(k + 3) % 4] || out4[(k + 2) % 4]) || !FrontFirst(at4[k] + Vector3.up * 0.02f, Vector3.up, roof - at4[k].y + 1f, rock, out roofUp)) continue;
							// (from the outside corner beside it, or across)
							Vector3 by = at4[out4[(k + 1) % 4] ? (k + 1) % 4 : out4[(k + 3) % 4] ? (k + 3) % 4 : (k + 2) % 4], go = at4[k] - by;
							float len = go.magnitude, through = Nearest(by + Vector3.up * 0.02f, go / Mathf.Max(0.001f, len), len, rock, true);
							if (through < len - SheetThrough) { Vector3 cut = by + go / len * (through + SheetThrough); if (k == 0) a = cut; else if (k == 1) b = cut; else if (k == 2) c = cut; else d = cut; }
						}
					}
					face(a, b, c, d);
					const int One = SheetFine / EdgeFine;
					if (laid != null)
						for (int k = i / One; k < (i + w) / One; k++)
							for (int l = j / One; l < (j + w) / One; l++) laid[k, l] = true;
				}
			}
		}

		const float SheetThrough = 0.04f;

		/// <summary>Cut cells with no hill over them closed with rock (Frostgold Creek, two holes of 0.5 and 1.8 m2 beside its den, 9 and 5 m deep,
		/// 2027-01-02). Tests (CISeamless holes off): left open.</summary>
		public static bool CloseCells = true;
		const float HoleDeep = 1f, HoleStep = 0.3f;

		/// <summary>
		/// Whether a cell cut out of the ground (CutIn) lies open: some of its ground outside the caves' rock, with the hill's skin and that rock
		/// more than deep m under it. A cell with one corner let down into a room is cut whole and the hill over the den was taken to cover it:
		/// where the ground is higher than that hill one would fall through beside the den, under the island (looked for at Ashfall 2027-01-02, covered there). skin: the
		/// hill's height over a point, infinity in a way in. Not where a den's floor lies bare under it: one walks there.
		/// </summary>
		static bool OpenAt(Terrain land, Vector3 o, float sx, float sz, int x, int z, HashSet<Collider> rock, float roof, System.Func<Vector3, float> skin, float deep)
		{
			const int n = 16;
			int some = 0, need = deep < HoleDeep ? 1 : 2; // (beside an open one: a corner of it alone - Gannet Cliff, two slits 0.15 m wide with the sky in them beside what was closed, 2027-01-02)
			for (int i = 0; i < n; i++)
				for (int j = 0; j < n; j++)
				{
					Vector3 p = new Vector3(o.x + (x + (i + 0.5f) / n) * sx, 0f, o.z + (z + (j + 0.5f) / n) * sz);
					p.y = o.y + land.SampleHeight(p);
					if (p.y - skin(p) <= deep) continue;
					if (p.y < roof && !float.IsInfinity(Nearest(p + Vector3.up * 0.02f, Vector3.up, roof - p.y + 1f, rock, true))) continue;
					if (!OpenUnder(p, rock, deep)) continue;
					if (++some >= need) return true;
				}
			return false;
		}

		/// <summary>No rock within deep m under a point, nor a floor with no room under it.</summary>
		static bool OpenUnder(Vector3 p, HashSet<Collider> rock, float deep)
		{
			float under = Nearest(p, Vector3.down, 80f, rock, false);
			return under > deep && (float.IsInfinity(under) || !float.IsInfinity(Nearest(p + Vector3.down * (under + 0.1f), Vector3.down, 80f, rock, false)));
		}

		/// <summary>Whether a player could stand over a point of the ground: not inside a boulder or other solid thing of the island's, 1.5 m free over it.</summary>
		static bool RoomOver(Vector3 p, Transform island)
		{
			Physics.queriesHitBackfaces = true;
			float near = float.PositiveInfinity; bool inSolid = false;
			foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 0.05f, Vector3.up, 100f, ~0, QueryTriggerInteraction.Ignore))
				if (h.distance < near && h.collider.transform.IsChildOf(island)) { near = h.distance; inSolid = h.normal.y > 0f; }
			return !inSolid && near >= 1.5f;
		}

		/// <summary>
		/// Tests: the cells this cut out of the ground looked at straight down from above, every 12 cm: where no collider lies within a metre under
		/// the ground that was there, or over it, one falls into the hollow under the hill. Each place: its middle, how many m2, how deep
		/// (m; 80 no end). Not in a way in, nor where a den's floor lies bare.
		/// </summary>
		public static List<KeyValuePair<Vector3, Vector2>> Holes(Transform island, out int looks)
		{
			var got = new List<KeyValuePair<Vector3, Vector2>>();
			looks = 0;
			bool backs = Physics.queriesHitBackfaces;
			try
			{
				foreach (CaveGround g in island.GetComponentsInChildren<CaveGround>(true))
				{
					var rock = new HashSet<Collider>();
					foreach (Transform cave in g.caves) if (cave != null) rock.UnionWith(cave.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger));
					CaveMountain hill = g.GetComponentInParent<CaveMountain>();
					Collider skin = hill != null && hill.Skin != null ? hill.Skin.GetComponent<Collider>() : null;
					Transform at = g.transform.parent != null ? g.transform.parent : g.transform;
					foreach (Terrain land in at.GetComponentsInChildren<Terrain>())
					{
						TerrainData data = land.terrainData;
						int cells = data.heightmapResolution - 1, id = land.GetInstanceID();
						float sx = data.size.x / cells, sz = data.size.z / cells;
						Vector3 o = land.transform.position;
						bool[,] solid = data.GetHoles(0, 0, cells, cells);
						var found = new Dictionary<Vector2Int, Vector3>(); // (a look with nothing under it: how deep in y)
						int nx = Mathf.Max(1, Mathf.RoundToInt(sx / 0.12f)), nz = Mathf.Max(1, Mathf.RoundToInt(sz / 0.12f));
						foreach (var c in g.cutCells.Concat(g.sheets).Distinct())
						{
							int x = c.Value % cells, z = c.Value / cells;
							if (c.Key != id || solid[z, x]) continue;
							for (int i = 0; i < nx; i++)
								for (int j = 0; j < nz; j++)
								{
									Vector3 p = new Vector3(o.x + (x + (i + 0.5f) / nx) * sx, 0f, o.z + (z + (j + 0.5f) / nz) * sz);
									p.y = o.y + land.SampleHeight(p);
									looks++;
									if (hill != null && hill.InWay(p)) continue;
									float deep = 80f;
									Physics.queriesHitBackfaces = false;
									foreach (RaycastHit hit in Physics.RaycastAll(p + Vector3.up * 100f, Vector3.down, 180f, ~0, QueryTriggerInteraction.Ignore))
										if (hit.collider.transform.IsChildOf(island) && (hit.point.y <= p.y + 0.5f || hit.collider == skin || rock.Contains(hit.collider))) deep = Mathf.Min(deep, Mathf.Max(0f, p.y - hit.point.y));
									if (deep <= 1f || !OpenUnder(p, rock, 1f)) continue;
									// (as OpenAt: under the caves' own rock it is no open ground; nor where nobody can stand or look in)
									if (!float.IsInfinity(Nearest(p + Vector3.up * 0.02f, Vector3.up, 100f, rock, true)) || !RoomOver(p, island)) continue;
									found[new Vector2Int(x * nx + i, z * nz + j)] = new Vector3(p.x, deep, p.z);
								}
						}
						while (found.Count > 0)
						{
							// (the looks beside each other are one place)
							var todo = new Stack<KeyValuePair<Vector2Int, Vector3>>();
							KeyValuePair<Vector2Int, Vector3> q = found.First();
							found.Remove(q.Key); todo.Push(q);
							int n = 0; float most = 0f; Vector3 sum = Vector3.zero;
							while (todo.Count > 0)
							{
								q = todo.Pop();
								n++; most = Mathf.Max(most, q.Value.y); sum += q.Value;
								for (int dx = -1; dx <= 1; dx++)
									for (int dz = -1; dz <= 1; dz++)
									{
										var by = new Vector2Int(q.Key.x + dx, q.Key.y + dz);
										Vector3 v;
										if (found.TryGetValue(by, out v)) { found.Remove(by); todo.Push(new KeyValuePair<Vector2Int, Vector3>(by, v)); }
									}
							}
							if (n < 14) continue; // (under 0.2 m2: nobody falls through)
							Vector3 mid = sum / n; mid.y = o.y + land.SampleHeight(mid);
							got.Add(new KeyValuePair<Vector3, Vector2>(mid, new Vector2(n * sx / nx * sz / nz, most)));
						}
					}
				}
			}
			finally { Physics.queriesHitBackfaces = backs; }
			return got;
		}

		static void Across(Terrain land, List<Transform> caves, bool[,] inside, List<Vector2Int> found, Dictionary<int, Vector2> roomAt = null)
		{
			TerrainData data = land.terrainData;
			int cells = data.heightmapResolution - 1;
			float sx = data.size.x / cells, sz = data.size.z / cells, sy = data.size.y;
			Vector3 o = land.transform.position;
			var seen = new HashSet<int>();
			foreach (Transform cave in caves)
			{
				HashSet<Collider> own;
				Bounds b;
				int x0, x1, z0, z1;
				if (cave == null || !Reach(land, cave, out own, out b, out x0, out x1, out z0, out z1)) continue;
				float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
				for (int z = z0; z < z1; z++)
					for (int x = x0; x < x1; x++)
					{
						if (seen.Contains(z * cells + x) || (inside[z, x] && inside[z, x + 1] && inside[z + 1, x] && inside[z + 1, x + 1])) continue;
						float c00 = h[z - z0, x - x0], c10 = h[z - z0, x + 1 - x0], c01 = h[z + 1 - z0, x - x0], c11 = h[z + 1 - z0, x + 1 - x0];
						float top = o.y + Mathf.Max(Mathf.Max(c00, c10), Mathf.Max(c01, c11)) * sy, bottom = o.y + Mathf.Min(Mathf.Min(c00, c10), Mathf.Min(c01, c11)) * sy;
						if (top - bottom < Steep || top <= b.min.y || bottom >= b.max.y) continue;
						// (the room under the cell's middle, if any, between the heights its ground runs through - a room is
						// more than a metre high)
						Vector3 mid = new Vector3(o.x + (x + 0.5f) * sx, 0f, o.z + (z + 0.5f) * sz);
						float floorY = 0f, roofY = 0f, under, over;
						bool room = false;
						for (float y = Mathf.Max(bottom, b.min.y) + 0.05f; y < Mathf.Min(top, b.max.y) && !room; y += 1f)
						{
							mid.y = y;
							if (Inside(mid, own, b, out under, out over)) { room = true; floorY = y - under; roofY = y + over; }
						}
						if (!room)
						{
							if (AcrossUnderRock(land, o, sx, sz, x, z, own, b, DryFoot(cave))) { seen.Add(z * cells + x); found.Add(new Vector2Int(x, z)); LastEdge++; }
							continue;
						}
						// (and its ground in between its corners somewhere in that room)
						bool through = false;
						for (int i = 1; i < Looks && !through; i++)
							for (int j = 1; j < Looks && !through; j++)
							{
								Vector3 p = new Vector3(o.x + (x + (float)i / Looks) * sx, 0f, o.z + (z + (float)j / Looks) * sz);
								p.y = o.y + land.SampleHeight(p);
								through = p.y > floorY + 0.05f && p.y < roofY - 0.05f && Inside(p, own, b, out under, out over);
							}
						if (!through)
						{
							if (AcrossUnderRock(land, o, sx, sz, x, z, own, b, DryFoot(cave))) { seen.Add(z * cells + x); found.Add(new Vector2Int(x, z)); LastEdge++; }
							continue;
						}
						seen.Add(z * cells + x);
						found.Add(new Vector2Int(x, z));
						if (roomAt != null) roomAt[z * cells + x] = new Vector2(floorY, roofY);
					}
			}
		}

		/// <summary>A way through narrower than this (m, at the piece's size) is a tunnel's (CutTunnels): the cave tool's is 3.2 m.</summary>
		const float NarrowWidth = 6f;

		/// <summary>Dev (CICaveToolProbe): told why each cell near TraceAt is cut or not by CutTunnels' tunnel rule.</summary>
		internal static Action<string> Trace;
		internal static Vector3 TraceAt;

		/// <summary>A cave piece's measures (raft_props), or null.</summary>
		static PropInfo InfoOf(Transform t)
		{
			EditorGameObject e = t.GetComponent<EditorGameObject>();
			string name = e != null ? e.GameObjectName : null;
			if (name == null) names.TryGetValue(t.GetInstanceID(), out name);
			PropInfo p = RaftProps.Get(name ?? "");
			return p != null && p.IsCave ? p : null;
		}

		/// <summary>Whether a cave piece's open end (sign: +1 its +axis end, -1 its -axis) runs into another cave piece of caves:
		/// a point just past it, across its middle or a quarter of its width either side, in the other's measured box.</summary>
		static bool JoinedEnd(Transform cave, List<Transform> caves, Vector3 boxMid, Vector3 along, Vector3 sideDir, float halfLen, float halfW, float sign)
		{
			if (caves == null) return false;
			foreach (Transform other in caves)
			{
				if (other == null || other == cave) continue;
				PropInfo p = InfoOf(other);
				if (p == null) continue;
				for (int k = -1; k <= 1; k++)
				{
					Vector3 w = boxMid + along * (sign * (halfLen + 0.6f)) + sideDir * (k * halfW * 0.5f);
					Vector3 m = InMeasures(other, p, w) - p.Centre;
					if (Mathf.Abs(m.x) <= p.Size.x * 0.5f + 0.3f && Mathf.Abs(m.y) <= p.Size.y * 0.5f + 0.3f && Mathf.Abs(m.z) <= p.Size.z * 0.5f + 0.3f) return true;
				}
			}
			return false;
		}

		/// <summary>A point (world) in a cave piece's own measures (raft_props', at the size it was measured at).</summary>
		static Vector3 InMeasures(Transform t, PropInfo p, Vector3 world)
		{
			Vector3 sc = CaveMountain.OverMeasured(t, p.Name), l = Quaternion.Inverse(t.rotation) * (world - t.position);
			return new Vector3(l.x / Mathf.Max(1e-4f, Mathf.Abs(sc.x)), l.y / Mathf.Max(1e-4f, Mathf.Abs(sc.y)), l.z / Mathf.Max(1e-4f, Mathf.Abs(sc.z)));
		}

		/// <summary>A cave tool mouth's frames on a piece (CaveTool.Mouth) and their footprints (each frame's level space,
		/// CaveTool.FrameSpaceName: metres, z along the way in, y up from its floor).</summary>
		static List<KeyValuePair<Transform, Bounds>> Frames(Transform cave)
		{
			var found = new List<KeyValuePair<Transform, Bounds>>();
			foreach (Transform c in cave)
			{
				MeshFilter mf = c.name == CaveTool.MouthName ? c.GetComponent<MeshFilter>() : null;
				if (mf == null || mf.sharedMesh == null || !c.gameObject.activeInHierarchy) continue;
				Transform space = c.Find(CaveTool.FrameSpaceName) ?? c;
				// (the frame's footprint as it was before its rock was made rough and wider than it, 11-02)
				Transform foot = space.Find(CaveTool.FootName);
				if (foot != null) { found.Add(new KeyValuePair<Transform, Bounds>(space, new Bounds(foot.localPosition, foot.localScale))); continue; }
				Vector3[] v = mf.sharedMesh.vertices;
				if (v.Length == 0) continue;
				var b = new Bounds(space.InverseTransformPoint(c.TransformPoint(v[0])), Vector3.zero);
				foreach (Vector3 x in v) b.Encapsulate(space.InverseTransformPoint(c.TransformPoint(x)));
				found.Add(new KeyValuePair<Transform, Bounds>(space, b));
			}
			return found;
		}

		/// <summary>
		/// The cells whose ground runs anywhere through a tunnel's way (a piece narrower than NarrowWidth - the cave tool's,
		/// 3.2 m wide where the ground's cells are 1.95 m): each looked over finely, and cut where any of its ground is in the
		/// way, when all four of its corners are within the caves' rock (none opens a gap beside it) or under a cave tool
		/// mouth's frame (which covers it); and every cell under a frame. The rooms' rule (a cell wholly in one, or steep
		/// through it with the room under its middle) left wedges of ground across a tunnel: rock spikes up through its floor,
		/// a slope that pushed you up, its mouth closed (the cave tool, 11-01). only: no other cells than these, by the tunnels' way alone.
		/// </summary>
		static void CutTunnels(Terrain land, List<Transform> caves, List<Vector2Int> found, HashSet<int> only = null)
		{
			var infos = new List<KeyValuePair<Transform, PropInfo>>();
			var frames = new List<KeyValuePair<Transform, Bounds>>();
			var joins = new List<KeyValuePair<Transform, Bounds>>();
			foreach (Transform t in caves)
			{
				if (t == null) continue;
				PropInfo p = InfoOf(t);
				if (p != null) infos.Add(new KeyValuePair<Transform, PropInfo>(t, p));
				else if (Trace != null) Trace(t.name + ": no measures");
				frames.AddRange(Frames(t));
				foreach (Transform c in t)
					if (c.name == CaveTool.JoinName && c.gameObject.activeInHierarchy && c.GetComponent<MeshFilter>() != null && c.GetComponent<MeshFilter>().sharedMesh != null)
						joins.Add(new KeyValuePair<Transform, Bounds>(c, c.GetComponent<MeshFilter>().sharedMesh.bounds));
			}
			TerrainData data = land.terrainData;
			int res = data.heightmapResolution, cells = res - 1;
			float sx = data.size.x / cells, sz = data.size.z / cells, sy = data.size.y;
			Vector3 o = land.transform.position;
			var seen = new HashSet<int>(found.Select(c => c.y * cells + c.x));
			var rocks = new List<HashSet<Collider>>();
			foreach (KeyValuePair<Transform, PropInfo> i in infos)
				rocks.Add(new HashSet<Collider>(i.Key.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.name != CaveTool.MouthName && c.name != CaveTool.JoinName)));
			Func<int, int, float, Vector3> at = (x, z, h) => new Vector3(o.x + x * sx, o.y + h * sy, o.z + z * sz);
			// (under a frame: the ground there is hidden by it - its sill, its front, its top - and the way in runs through it)
			Func<Vector3, bool> underFrame = c =>
			{
				foreach (KeyValuePair<Transform, Bounds> f in frames)
				{
					Vector3 l = f.Key.InverseTransformPoint(c);
					Bounds fb = f.Value;
					if (l.x > fb.min.x + 0.02f && l.x < fb.max.x - 0.02f && l.z > fb.min.z + 0.02f && l.z < fb.max.z - 0.02f && l.y > fb.min.y - 3f && l.y < fb.max.y + 0.5f) return true;
				}
				return false;
			};
			// (under its doorstep, before the passage: kept - a hole there showed the sea under the doorstep's edge)
			Func<Transform, Vector3, bool> underStep = (fs, c) => { Vector3 l = fs.InverseTransformPoint(c); return l.z < 0.1f && l.y < 0f; };
			Func<Vector3, bool> covered = c =>
			{
				foreach (KeyValuePair<Transform, PropInfo> i in infos)
				{
					Vector3 l = InMeasures(i.Key, i.Value, c), half = i.Value.Size * 0.5f + Vector3.one * 0.3f;
					if (Mathf.Abs(l.x - i.Value.Centre.x) < half.x && Mathf.Abs(l.z - i.Value.Centre.z) < half.z) return true;
				}
				return underFrame(c);
			};
			if (only == null) foreach (KeyValuePair<Transform, Bounds> f in frames)
			{
				Bounds w = new Bounds(f.Key.position, Vector3.zero);
				Bounds fb = f.Value;
				for (int i = 0; i < 4; i++) w.Encapsulate(f.Key.TransformPoint(new Vector3((i & 1) == 0 ? fb.min.x : fb.max.x, 0f, (i & 2) == 0 ? fb.min.z : fb.max.z)));
				int x0 = Mathf.Max(0, Mathf.FloorToInt((w.min.x - o.x) / sx)), x1 = Mathf.Min(cells, Mathf.CeilToInt((w.max.x - o.x) / sx));
				int z0 = Mathf.Max(0, Mathf.FloorToInt((w.min.z - o.z) / sz)), z1 = Mathf.Min(cells, Mathf.CeilToInt((w.max.z - o.z) / sz));
				if (x0 >= x1 || z0 >= z1) continue;
				float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
				for (int z = z0; z < z1; z++)
					for (int x = x0; x < x1; x++)
						if (!seen.Contains(z * cells + x) && underFrame(at(x, z, h[z - z0, x - x0])) && underFrame(at(x + 1, z, h[z - z0, x + 1 - x0]))
							&& underFrame(at(x, z + 1, h[z + 1 - z0, x - x0])) && underFrame(at(x + 1, z + 1, h[z + 1 - z0, x + 1 - x0]))
							&& !(underStep(f.Key, at(x, z, h[z - z0, x - x0])) && underStep(f.Key, at(x + 1, z, h[z - z0, x + 1 - x0]))
								&& underStep(f.Key, at(x, z + 1, h[z + 1 - z0, x - x0])) && underStep(f.Key, at(x + 1, z + 1, h[z + 1 - z0, x + 1 - x0]))))
						{
							seen.Add(z * cells + x);
							found.Add(new Vector2Int(x, z));
						}
			}
			// (over a join's plate: the floor dips where two tunnels meet, and the rule below finds no way through there - the
			// ground stood up through the plate, 11-02; a cell whose middle is on the plate's middle part and whose corners are all
			// low in the passage is cut: the plate is the floor over it, the tunnels' rock its sides)
			if (only == null) foreach (KeyValuePair<Transform, Bounds> j in joins)
			{
				Bounds jb = j.Value;
				float k = jb.extents.x / 2.4f, roof = 1.6f * k;
				Bounds w = new Bounds(j.Key.position, Vector3.zero);
				for (int i = 0; i < 4; i++) w.Encapsulate(j.Key.TransformPoint(new Vector3((i & 1) == 0 ? jb.min.x : jb.max.x, 0f, (i & 2) == 0 ? jb.min.z : jb.max.z)));
				int x0 = Mathf.Max(0, Mathf.FloorToInt((w.min.x - o.x) / sx) - 1), x1 = Mathf.Min(cells, Mathf.CeilToInt((w.max.x - o.x) / sx) + 1);
				int z0 = Mathf.Max(0, Mathf.FloorToInt((w.min.z - o.z) / sz) - 1), z1 = Mathf.Min(cells, Mathf.CeilToInt((w.max.z - o.z) / sz) + 1);
				if (x0 >= x1 || z0 >= z1) continue;
				float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
				Func<Vector3, bool> low = c => { Vector3 l = j.Key.InverseTransformPoint(c); return l.y > -3f && l.y < roof; };
				for (int z = z0; z < z1; z++)
					for (int x = x0; x < x1; x++)
					{
						if (seen.Contains(z * cells + x)) continue;
						Vector3 m = j.Key.InverseTransformPoint(new Vector3(o.x + (x + 0.5f) * sx, j.Key.position.y, o.z + (z + 0.5f) * sz));
						if (Mathf.Abs(m.x) > 1.2f * k || m.z < jb.min.z - 0.3f || m.z > jb.max.z + 0.3f) continue;
						if (!low(at(x, z, h[z - z0, x - x0])) || !low(at(x + 1, z, h[z - z0, x + 1 - x0])) || !low(at(x, z + 1, h[z + 1 - z0, x - x0])) || !low(at(x + 1, z + 1, h[z + 1 - z0, x + 1 - x0]))) continue;
						seen.Add(z * cells + x);
						found.Add(new Vector2Int(x, z));
					}
			}
			foreach (KeyValuePair<Transform, PropInfo> i in infos)
			{
				Transform t = i.Key;
				PropInfo p = i.Value;
				Vector3 sc = CaveMountain.OverMeasured(t, p.Name);
				if (Trace != null) Trace(t.name + ": width " + p.Width + " axis " + p.Axis + " scale " + sc.ToString("F2"));
				if (p.Width <= 0f || p.Width * Mathf.Abs(p.Axis == 0 ? sc.z : sc.x) >= NarrowWidth) continue;
				HashSet<Collider> own;
				Bounds b;
				int x0, x1, z0, z1;
				if (!Reach(land, t, out own, out b, out x0, out x1, out z0, out z1)) continue;
				if (Trace != null) Trace(t.name + ": cells " + x0 + ".." + x1 + ", " + z0 + ".." + z1 + " trace at " + TraceAt.ToString("F1"));
				Vector3 mid = p.Inside != Vector3.zero ? p.Inside : p.Centre;
				float across = p.Width * 0.5f + 1.2f, along = (p.Axis == 0 ? p.Size.x : p.Size.z) * 0.5f + 0.5f;
				System.Func<float, float, bool> wayIn = WayIn(t, caves);
				float[,] h = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
				for (int z = z0; z < z1; z++)
					for (int x = x0; x < x1; x++)
					{
						if (only != null && !only.Contains(z * cells + x)) continue;
						bool tr = Trace != null && Mathf.Abs(o.x + (x + 0.5f) * sx - TraceAt.x) < 1.2f && Mathf.Abs(o.z + (z + 0.5f) * sz - TraceAt.z) < 1.2f;
						if (seen.Contains(z * cells + x)) { if (tr) Trace("cell " + x + "," + z + " " + t.name + ": seen"); continue; }
						float c00 = h[z - z0, x - x0], c10 = h[z - z0, x + 1 - x0], c01 = h[z + 1 - z0, x - x0], c11 = h[z + 1 - z0, x + 1 - x0];
						float top = o.y + Mathf.Max(Mathf.Max(c00, c10), Mathf.Max(c01, c11)) * sy, bottom = o.y + Mathf.Min(Mathf.Min(c00, c10), Mathf.Min(c01, c11)) * sy;
						if (top <= b.min.y || bottom >= b.max.y) { if (tr) Trace("cell " + x + "," + z + " " + t.name + ": out of bounds y"); continue; }
						if (!covered(at(x, z, c00)) || !covered(at(x + 1, z, c10)) || !covered(at(x, z + 1, c01)) || !covered(at(x + 1, z + 1, c11)))
						{
							if (tr) Trace("cell " + x + "," + z + " " + t.name + ": covered " + covered(at(x, z, c00)) + covered(at(x + 1, z, c10)) + covered(at(x, z + 1, c01)) + covered(at(x + 1, z + 1, c11)) + " local " + InMeasures(t, p, at(x, z, c00)).ToString("F2") + " " + InMeasures(t, p, at(x, z + 1, c01)).ToString("F2") + " centre " + p.Centre.ToString("F2") + " size " + p.Size.ToString("F2"));
							continue;
						}
						// (finer the steeper: a way 3.5 m high is crossed in under half a metre by a cell 9 m high)
						int n = Mathf.Clamp(Mathf.CeilToInt((top - bottom) / 1.5f) + 4, 6, 20);
						bool through = false;
						float under, over;
						int inRange = 0;
						for (int a = 0; a <= n && !through; a++)
							for (int c = 0; c <= n && !through; c++)
							{
								Vector3 q = new Vector3(o.x + (x + (float)a / n) * sx, 0f, o.z + (z + (float)c / n) * sz);
								q.y = o.y + land.SampleHeight(q);
								Vector3 l = InMeasures(t, p, q);
								float side = p.Axis == 0 ? l.z - mid.z : l.x - mid.x, run = p.Axis == 0 ? l.x - p.Centre.x : l.z - p.Centre.z;
								if (Mathf.Abs(side) > across || Mathf.Abs(run) > along || l.y < p.Floor - 2.5f || l.y > p.Floor + p.Headroom + 2.5f) continue;
								inRange++;
								through = Inside(q, own, b, out under, out over) || UnderNext(q, own, b, rocks, t, wayIn);
							}
						// (looked at twice as finely where its ground is at the passage's height: a wedge beside the wall, thinner than the looks lie
						// apart - CICaveToolCases 13 and 21, 2027-01-02)
						for (int a = 0; a <= 2 * n && !through; a++)
							for (int c = 0; c <= 2 * n && !through; c++)
							{
								if (a % 2 == 0 && c % 2 == 0) continue;
								Vector3 q = new Vector3(o.x + (x + a / (2f * n)) * sx, 0f, o.z + (z + c / (2f * n)) * sz);
								q.y = o.y + land.SampleHeight(q);
								Vector3 l = InMeasures(t, p, q);
								float side = p.Axis == 0 ? l.z - mid.z : l.x - mid.x, run = p.Axis == 0 ? l.x - p.Centre.x : l.z - p.Centre.z;
								if (Mathf.Abs(side) > p.Width * 0.5f || Mathf.Abs(run) > along || l.y < p.Floor || l.y > p.Floor + p.Headroom) continue;
								through = Inside(q, own, b, out under, out over) || UnderNext(q, own, b, rocks, t, wayIn);
							}
						if (tr && !through)
						{
							Vector3 q = TraceAt + Vector3.up * 0.02f;
							float down = b.size.y + 5f;
							Trace("at the point itself: floor " + Nearest(q, Vector3.down, down, own, false).ToString("F2") + " (backs too " + Nearest(q, Vector3.down, down, own, true).ToString("F2") + "), roof "
								+ Nearest(q, Vector3.up, down, own, false).ToString("F2") + " (backs too " + Nearest(q, Vector3.up, down, own, true).ToString("F2") + ") m off, in its measures " + InMeasures(t, p, TraceAt).ToString("F2"));
						}
						if (tr) Trace("cell " + x + "," + z + " " + t.name + ": " + inRange + " of " + ((n + 1) * (n + 1)) + " samples in range, through " + through);
						if (!through) continue;
						seen.Add(z * cells + x);
						found.Add(new Vector2Int(x, z));
					}
			}
		}

		/// <summary>A point of the ground over a piece's floor where its own roof has ended and the next piece's is over it: at a join in a
		/// tunnel going up, neither had it in its room and the ground stayed (CICaveToolCases 29, 2027-01-02).</summary>
		static bool UnderNext(Vector3 p, HashSet<Collider> own, Bounds b, List<HashSet<Collider>> rocks, Transform t, System.Func<float, float, bool> wayIn)
		{
			Vector3 from = p + Vector3.up * 0.02f;
			float front;
			if (!float.IsInfinity(Nearest(from, Vector3.up, 30f, own, true)) || !FrontFirst(from, Vector3.down, from.y - b.min.y + 1f, own, out front) || front <= GroundShows) return false;
			foreach (HashSet<Collider> r in rocks) if (!r.SetEquals(own) && FrontFirst(from, Vector3.up, 30f, r, out front)) return true;
			// (a tunnel's end leans with its slope, a den's mouth stands upright: between their tops straight up is no rock of either, at 12
			// degrees over half a metre of the floor. Its own roof then, square to its floor; not at an end that is the way in)
			return (wayIn == null || !wayIn(p.x, p.z)) && FrontFirst(from, t.up, 30f, own, out front);
		}

		/// <summary>A point of the ground in the piece's room: its nearest faces straight up and straight down both seen from their fronts (the shells face inwards). under, over: how far down the floor is and how far up the roof.</summary>
		internal static bool Inside(Vector3 p, HashSet<Collider> own, Bounds b, out float under, out float over)
		{
			Vector3 from = p + Vector3.up * 0.02f;
			under = over = 0f;
			if (!FrontFirst(from, Vector3.down, from.y - b.min.y + 1f, own, out under) || !FrontFirst(from, Vector3.up, b.max.y - from.y + 1f, own, out over)) return false;
			under -= 0.02f;
			over += 0.02f;
			return true;
		}

		/// <summary>
		/// Whether the piece's rock is round p on most sides (WalledSides of 8, out to WalledReach m): in a room it is, but
		/// under a wall leaning out over the ground outside, with the piece's foot buried under it, only on the rock's side.
		/// There the ground was let down too and left a pit by the rock, open to the sky (11-07 review: Shelter Atoll's den).
		/// Only for a piece with cave.foot=dry.
		/// </summary>
		static bool Walled(Vector3 p, HashSet<Collider> own)
		{
			Vector3 from = p + Vector3.up * 0.5f;
			int hits = 0;
			for (int i = 0; i < 8; i++)
			{
				float a = i * Mathf.PI / 4f;
				if (Nearest(from, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), WalledReach, own, true) < float.PositiveInfinity) hits++;
			}
			return hits >= WalledSides;
		}

		const int WalledSides = 5;
		const float WalledReach = 25f;

		static bool FrontFirst(Vector3 from, Vector3 dir, float len, HashSet<Collider> own, out float front)
		{
			front = Nearest(from, dir, len, own, false);
			return front < float.PositiveInfinity && front <= Nearest(from, dir, len, own, true) + 0.01f;
		}

		internal static float Nearest(Vector3 from, Vector3 dir, float len, HashSet<Collider> own, bool backs)
		{
			Physics.queriesHitBackfaces = backs;
			float best = float.PositiveInfinity;
			foreach (RaycastHit hit in Physics.RaycastAll(from, dir, len, ~0, QueryTriggerInteraction.Ignore))
				if (hit.distance < best && own.Contains(hit.collider)) best = hit.distance;
			return best;
		}
	}
}
