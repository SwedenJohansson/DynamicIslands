using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The raft's floors as an animal may walk on them. A spot is good when a floor lies under it at the height of the floor it walks on, all round as far as
	/// its body needs, and nothing stands in the way: so no edge, hole, stair, ladder, wall or closed door. All in the raft's own space, however it sails.
	/// </summary>
	public static class PetFloor
	{
		/// <summary>Four spots to a floor piece's side: one lies in the middle of every doorway.</summary>
		public const float Cell = 0.375f;
		const float Same = 0.10f, Keep = 9f; const int PerFrame = 26;
		struct Known { public bool Good; public float Until; }
		static readonly Dictionary<long, Known> known = new Dictionary<long, Known>(); static readonly RaycastHit[] hits = new RaycastHit[24]; static readonly Collider[] over = new Collider[24];
		static int frame = -1, left, floors, solids;
		/// <summary>Tests: how many spots were looked at.</summary>
		public static int Looks;

		static void Masks() { if (floors != 0) return; floors = (int)LayerMasks.MASK_GroundMask & ~(1 << LayerMask.NameToLayer("RemotePlayer")) & ~(1 << LayerMask.NameToLayer("Tree")); solids = floors | (int)LayerMasks.MASK_Obstruction; }
		internal static int Solids { get { Masks(); return solids; } }
		public static bool Budget { get { if (frame != Time.frameCount) { frame = Time.frameCount; left = PerFrame; } return left > 0; } }
		public static void Clear() { known.Clear(); }

		static bool Raft(Collider c, Transform pivot) { return c != null && c.transform.IsChildOf(pivot); }

		/// <summary>The raft's floor under a point (in the raft's space), from so far above it to so far below; the highest there is. Between two floor pieces,
		/// where a ray slips through, there is floor when it is on both sides, a hand's width apart.</summary>
		public static bool Under(Vector3 at, float up, float down, out float y) { return Under(at, up, down, out y, false); }
		/// <summary>bare: the top of a bed, a tray (the collider of each is a plain box, higher than what is drawn there) or a plot (a grass plot is a flat box of 5 cm) is no floor.</summary>
		public static bool Under(Vector3 at, float up, float down, out float y, bool bare)
		{
			if (Ray(at, up, down, out y, bare)) return true;
			for (int i = 0; i < 4; i++) { Vector3 off = (i == 0 ? new Vector3(1f, 0f, 0f) : i == 1 ? new Vector3(0f, 0f, 1f) : i == 2 ? new Vector3(0.7f, 0f, 0.7f) : new Vector3(0.7f, 0f, -0.7f)) * 0.06f; float a, b; if (Ray(at + off, up, down, out a, bare) && Ray(at - off, up, down, out b, bare) && Mathf.Abs(a - b) < Same) { y = Mathf.Max(a, b); return true; } }
			return false;
		}
		static bool NoFloor(Collider c) { return c.GetComponentInParent<PetThing>() != null || c.GetComponentInParent<Cropplot>() != null; }
		/// <summary>An animal, a player or a dropped thing on the raft is no floor, however flat its box is.</summary>
		static bool Moving(Collider c) { return c.GetComponentInParent<Block>() == null && (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic || c.GetComponentInParent<AI_NetworkBehaviour>() != null || c.GetComponentInParent<Network_Player>() != null || c.GetComponentInParent<PickupItem>() != null); }
		/// <summary>It stands on a floor and is no part of the raft itself: an aquarium, a table, a chest (Raft calls its own building parts Block_...).</summary>
		internal static bool Thing(Collider c) { Block b = c != null ? c.GetComponentInParent<Block>() : null; return b != null && b.buildableItem != null && !b.buildableItem.UniqueName.StartsWith("Block_", StringComparison.Ordinal) && !Block.IsBlockIndexFoundation(b.buildableItem.UniqueIndex) && !Block.IsBlockIndexFloor(b.buildableItem.UniqueIndex); }
		/// <summary>The floor under a point as Under finds it, but through all that only stands on it.</summary>
		public static bool Built(Vector3 at, float up, float down, out float y)
		{
			if (BuiltRay(at, up, down, out y)) return true; // (and as Under: between two floor pieces a ray slips through)
			for (int i = 0; i < 4; i++) { Vector3 off = (i == 0 ? new Vector3(1f, 0f, 0f) : i == 1 ? new Vector3(0f, 0f, 1f) : i == 2 ? new Vector3(0.7f, 0f, 0.7f) : new Vector3(0.7f, 0f, -0.7f)) * 0.06f; float a, b; if (BuiltRay(at + off, up, down, out a) && BuiltRay(at - off, up, down, out b) && Mathf.Abs(a - b) < Same) { y = Mathf.Max(a, b); return true; } }
			return false;
		}
		static bool BuiltRay(Vector3 at, float up, float down, out float y)
		{
			Masks(); y = 0f; Transform pivot = PetBody.Pivot; if (pivot == null) return false; float best = float.MaxValue; int n = Physics.RaycastNonAlloc(pivot.TransformPoint(at + Vector3.up * up), -pivot.up, hits, up + down, floors, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) if (hits[i].distance < best && hits[i].distance > 0f && Vector3.Dot(hits[i].normal, pivot.up) > 0.98f && Raft(hits[i].collider, pivot) && !Moving(hits[i].collider) && !NoFloor(hits[i].collider) && !Thing(hits[i].collider)) { best = hits[i].distance; y = pivot.InverseTransformPoint(hits[i].point).y; }
			return best < float.MaxValue;
		}
		/// <summary>What lies straight under a place in the world: 1 = the raft or a thing on it, 2 = an island, 0 = only the sea (and its ground).</summary>
		public static int Below(Vector3 world)
		{
			Masks(); Transform pivot = PetBody.Pivot; if (pivot == null) return 2; float best = float.MaxValue; int what = 0;
			foreach (RaycastHit h in Physics.RaycastAll(world + Vector3.up * 0.5f, Vector3.down, 40f, solids | (int)LayerMasks.MASK_GroundMask_NonRaft | (1 << IslandSpawner.TerrainLayer), QueryTriggerInteraction.Ignore)) { if (h.distance >= best || Moving(h.collider)) continue; best = h.distance; what = Raft(h.collider, pivot) ? 1 : h.point.y < -0.6f ? 0 : 2; }
			return what;
		}
		/// <summary>Tests: what the last floor found belongs to.</summary>
		internal static Collider Found;
		static bool Ray(Vector3 at, float up, float down, out float y, bool bare)
		{
			Masks(); y = 0f; Transform pivot = PetBody.Pivot; if (pivot == null) return false; float best = float.MaxValue; bool found = false;
			int n = Physics.RaycastNonAlloc(pivot.TransformPoint(at + Vector3.up * up), -pivot.up, hits, up + down, floors, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) if (hits[i].distance < best && hits[i].distance > 0f && Vector3.Dot(hits[i].normal, pivot.up) > 0.98f && Raft(hits[i].collider, pivot) && !Moving(hits[i].collider) && !(bare && NoFloor(hits[i].collider))) { best = hits[i].distance; found = true; Found = hits[i].collider; y = pivot.InverseTransformPoint(hits[i].point).y; }
			return found;
		}

		/// <summary>May an animal so wide and so high stand here (at = on the floor's own height)?</summary>
		public static bool Stands(Vector3 at, float radius, float height)
		{
			Looks++; float y; if (!Under(at, 0.32f, 0.32f + Same, out y) || Mathf.Abs(y - at.y) > Same) return false;
			for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; if (!Under(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, 0.32f, 0.32f + Same, out y) || Mathf.Abs(y - at.y) > Same) return false; }
			return Free(at, radius, height);
		}

		/// <summary>Nothing of the raft in the way of its body there.</summary>
		public static bool Free(Vector3 at, float radius, float height)
		{
			Masks(); Transform pivot = PetBody.Pivot; float low = 0.13f + radius, high = Mathf.Max(low, height - radius); int n = Physics.OverlapCapsuleNonAlloc(pivot.TransformPoint(at + Vector3.up * low), pivot.TransformPoint(at + Vector3.up * high), radius, over, solids, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) { Collider c = over[i]; if (c == null || c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic || c.GetComponentInParent<AI_NetworkBehaviour>() != null || c.GetComponentInParent<Network_Player>() != null || c.GetComponentInParent<PickupItem>() != null) continue; return false; }
			return true;
		}

		/// <summary>Can a thing of this size lie here? Level floor under all of it (y: its height), and nothing of the raft in it from "from" over the floor up.</summary>
		public static bool Lies(Vector3 at, float yaw, Vector3 size, float from, out float y)
		{
			y = at.y; Quaternion turn = Quaternion.Euler(0f, yaw, 0f); float top = float.MinValue, low = float.MaxValue, h;
			for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) { if (!Under(at + turn * new Vector3(x * size.x * 0.45f, 0f, z * size.z * 0.45f), Same, 2f * Same, out h, true)) return false; top = Mathf.Max(top, h); low = Mathf.Min(low, h); if (top - low > 0.025f) return false; }
			y = top; Transform pivot = PetBody.Pivot; float high = Mathf.Max(0.05f, size.y - from); int n = Physics.OverlapBoxNonAlloc(pivot.TransformPoint(new Vector3(at.x, y + from + high / 2f, at.z)), new Vector3(size.x, high, size.z) / 2f, over, pivot.rotation * turn, solids, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) { Collider c = over[i]; if (c == null || c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic || c.GetComponentInParent<AI_NetworkBehaviour>() != null || c.GetComponentInParent<Network_Player>() != null || c.GetComponentInParent<PickupItem>() != null) continue; Block b = c.GetComponentInParent<Block>(); if (b != null && !b.hasBeenPlaced) continue; return false; }
			// (the box begins over "from", so what is lower is looked for from above, all over its outline and a little beyond: 3 cm apart, the corners and edges too. A plot's edge or a rim under a part of it, or a bed: no.)
			float wx = size.x + 0.01f, wz = size.z + 0.01f; int nx = Mathf.Max(1, Mathf.CeilToInt(wx / 0.03f)), nz = Mathf.Max(1, Mathf.CeilToInt(wz / 0.03f));
			for (int x = 0; x <= nx; x++) for (int z = 0; z <= nz; z++) { if (!Ray(at + turn * new Vector3(((float)x / nx - 0.5f) * wx, 0f, ((float)z / nz - 0.5f) * wz), 0.16f, 0.16f + Same, out h, false)) continue; if (NoFloor(Found) || h > low + 0.025f) return false; }
			for (int x = 0; x <= nx; x++) for (int z = 0; z <= nz; z++) if (PetRoom.InRail(at + turn * new Vector3(((float)x / nx - 0.5f) * wx, 0.01f, ((float)z / nz - 0.5f) * wz)) > 0f) return false;
			return true;
		}

		/// <summary>How far it is free to that side at the height of its head (at most so far).</summary>
		public static float Room(Vector3 at, float yaw, float height, float far)
		{
			Masks(); Transform pivot = PetBody.Pivot; RaycastHit h; Vector3 dir = pivot.rotation * (Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
			return Physics.Raycast(pivot.TransformPoint(at + Vector3.up * height), dir, out h, far, solids, QueryTriggerInteraction.Ignore) ? h.distance : far;
		}

		/// <summary>Can it walk straight from one spot to the other, both on this height? (The other counts, the one it stands on doesn't.)</summary>
		public static bool Straight(Vector3 from, Vector3 to, float radius, float height)
		{
			Vector3 v = to - from; v.y = 0f; int n = Mathf.Max(1, Mathf.CeilToInt(v.magnitude / 0.10f)); for (int i = 1; i <= n; i++) if (!Stands(from + v * ((float)i / n), radius, height)) return false; return true;
		}

		static int RadiusStep(float r) { return Mathf.Clamp(Mathf.CeilToInt(r / 0.05f - 0.01f), 1, 7); }
		static int HeightStep(float h) { return Mathf.Clamp(Mathf.CeilToInt(h / 0.2f - 0.01f), 1, 7); }

		/// <summary>The same for a spot of the grid, kept for some seconds. False with later = true: not looked at yet, this frame has looked at enough.</summary>
		public static bool Good(int x, int z, float y, float radius, float height, out bool later)
		{
			later = false; int r = RadiusStep(radius), h = HeightStep(height); long key = (long)(x + 4096) | (long)(z + 4096) << 13 | (long)(Mathf.RoundToInt(y / 0.2f) + 512) << 26 | (long)r << 37 | (long)h << 40; Known k; float now = Time.time;
			if (known.TryGetValue(key, out k) && now < k.Until) return k.Good; if (!Budget) { later = true; return false; } left--;
			if (known.Count > 60000) known.Clear(); k.Good = Stands(new Vector3(x * Cell, y, z * Cell), r * 0.05f, h * 0.2f); k.Until = now + Keep + (key & 7) * 0.3f; known[key] = k; return k.Good;
		}

		/// <summary>The nearest good spot to a place on this height: out in rings (all at once, only for one that fell or was put in a wrong place).</summary>
		public static bool Nearest(Vector3 at, float radius, float height, int rings, out Vector3 spot)
		{
			int cx = Mathf.RoundToInt(at.x / Cell), cz = Mathf.RoundToInt(at.z / Cell); spot = at; float r = RadiusStep(radius) * 0.05f, h = HeightStep(height) * 0.2f;
			for (int ring = 0; ring <= rings; ring++)
			{
				float best = float.MaxValue; for (int x = -ring; x <= ring; x++) for (int z = -ring; z <= ring; z++)
				{
					if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue; var p = new Vector3((cx + x) * Cell, at.y, (cz + z) * Cell); float d = (p - at).sqrMagnitude; if (d >= best || !Stands(p, r, h)) continue; best = d; spot = p;
				}
				if (best < float.MaxValue) return true;
			}
			return false;
		}
	}

	/// <summary>Looks for a way over one floor, some spots every frame.</summary>
	public sealed class PetSearch
	{
		struct Node { public int X, Z, From; public float Cost; public bool Closed; }
		readonly List<Node> nodes = new List<Node>(); readonly Dictionary<long, int> at = new Dictionary<long, int>(); readonly List<KeyValuePair<float, int>> heap = new List<KeyValuePair<float, int>>();
		readonly float y, radius, height; readonly Func<Vector3, bool> goal; readonly Vector3? to; readonly int most; int closed; readonly Func<int, int, int, int, bool> shut;
		/// <summary>It stands on good floor, but between things: no spot of the grid can be reached from there.</summary>
		public bool Hemmed { get; private set; }
		public bool Done { get; private set; }
		/// <summary>Null: no way there.</summary>
		public List<Vector3> Path { get; private set; }

		/// <summary>goal null: it only looks round (Pick then chooses a spot it has found).</summary>
		public PetSearch(Vector3 from, float radius, float height, Vector3? to, Func<Vector3, bool> goal, int most, Func<int, int, int, int, bool> shut = null)
		{
			this.shut = shut;
			y = from.y; this.radius = radius; this.height = height; this.goal = goal; this.to = to; this.most = most; int mx = Mathf.RoundToInt(from.x / PetFloor.Cell), mz = Mathf.RoundToInt(from.z / PetFloor.Cell);
			// (it begins on the spots round it that it can really walk to: one set down beside a post had its nearest spot behind the post, and tried to get there for ever, 12-30)
			if (Mathf.Abs(from.x - mx * PetFloor.Cell) < 0.03f && Mathf.Abs(from.z - mz * PetFloor.Cell) < 0.03f || !PetFloor.Stands(from, radius, height)) { Add(mx, mz, -1, 0f); return; }
			int fx = Mathf.FloorToInt(from.x / PetFloor.Cell), fz = Mathf.FloorToInt(from.z / PetFloor.Cell); for (int i = 0; i < 4; i++) { int x = fx + (i & 1), z = fz + (i >> 1); if (shut != null && shut(x, z, x, z)) continue; var p = new Vector3(x * PetFloor.Cell, y, z * PetFloor.Cell); if (PetFloor.Straight(from, p, radius, height)) Add(x, z, -1, new Vector2(p.x - from.x, p.z - from.z).magnitude / PetFloor.Cell); }
			Hemmed = nodes.Count == 0;
		}
		static long Key(int x, int z) { return ((long)x << 32) ^ (uint)z; }
		Vector3 P(Node n) { return new Vector3(n.X * PetFloor.Cell, y, n.Z * PetFloor.Cell); }
		void Add(int x, int z, int from, float cost)
		{
			int i; if (at.TryGetValue(Key(x, z), out i)) { Node o = nodes[i]; if (o.Closed || o.Cost <= cost) return; o.Cost = cost; o.From = from; nodes[i] = o; } else { i = nodes.Count; at[Key(x, z)] = i; nodes.Add(new Node { X = x, Z = z, From = from, Cost = cost }); }
			Push(cost + (to.HasValue ? Mathf.Max(0f, new Vector2(to.Value.x - x * PetFloor.Cell, to.Value.z - z * PetFloor.Cell).magnitude / PetFloor.Cell - 1f) : 0f), i);
		}
		void Push(float k, int v) { heap.Add(new KeyValuePair<float, int>(k, v)); int i = heap.Count - 1; while (i > 0) { int p = (i - 1) / 2; if (heap[p].Key <= heap[i].Key) break; var t = heap[p]; heap[p] = heap[i]; heap[i] = t; i = p; } }
		int Pop()
		{
			int v = heap[0].Value, l = heap.Count - 1; heap[0] = heap[l]; heap.RemoveAt(l); int i = 0;
			while (true) { int a = 2 * i + 1, b = a + 1, m = i; if (a < l && heap[a].Key < heap[m].Key) m = a; if (b < l && heap[b].Key < heap[m].Key) m = b; if (m == i) break; var t = heap[m]; heap[m] = heap[i]; heap[i] = t; i = m; }
			return v;
		}

		/// <summary>Over the rails of a grass plot it steps where it must (its grass is inside), not along them.</summary>
		float Rail(int x, int z) { return PetRoom.Rubs(new Vector3(x * PetFloor.Cell, y, z * PetFloor.Cell), radius) ? 1.5f : 0f; }
		static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 }, DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

		public void Step()
		{
			for (int turns = 0; turns < 60 && !Done; turns++)
			{
				if (heap.Count == 0 || closed >= most) { Done = true; return; }
				int i = heap[0].Value; Node n = nodes[i]; if (n.Closed) { Pop(); continue; }
				// (the spot it stands on counts as good: it may have been hemmed in)
				var good = new bool[4]; for (int d = 0; d < 4; d++) { bool later; good[d] = PetFloor.Good(n.X + DX[d], n.Z + DZ[d], y, radius, height, out later); if (later) return; }
				var slant = new bool[4]; for (int d = 0; d < 4; d++) { if (!good[DX[d + 4] > 0 ? 0 : 1] || !good[DZ[d + 4] > 0 ? 2 : 3]) continue; bool later; slant[d] = PetFloor.Good(n.X + DX[d + 4], n.Z + DZ[d + 4], y, radius, height, out later); if (later) return; }
				Pop(); n.Closed = true; nodes[i] = n; closed++;
				if (goal != null && goal(P(n))) { Path = Way(i); Done = true; return; }
				for (int d = 0; d < 4; d++) { if (good[d] && !(shut != null && shut(n.X, n.Z, n.X + DX[d], n.Z + DZ[d]))) Add(n.X + DX[d], n.Z + DZ[d], i, n.Cost + 1f + Rail(n.X + DX[d], n.Z + DZ[d])); if (slant[d] && !(shut != null && shut(n.X, n.Z, n.X + DX[d + 4], n.Z + DZ[d + 4]))) Add(n.X + DX[d + 4], n.Z + DZ[d + 4], i, n.Cost + 1.414f + Rail(n.X + DX[d + 4], n.Z + DZ[d + 4])); }
			}
		}

		/// <summary>The spots found, the nearest first (with their number, for Way).</summary>
		public List<KeyValuePair<Vector3, int>> Near(Vector3 from, int most)
		{
			var l = new List<KeyValuePair<Vector3, int>>(); for (int i = 0; i < nodes.Count; i++) if (nodes[i].Closed) l.Add(new KeyValuePair<Vector3, int>(P(nodes[i]), i)); l.Sort((a, b) => (a.Key - from).sqrMagnitude.CompareTo((b.Key - from).sqrMagnitude)); if (l.Count > most) l.RemoveRange(most, l.Count - most); return l;
		}
		public List<Vector3> Way(int i) { var l = new List<Vector3>(); for (; i >= 0; i = nodes[i].From) l.Add(P(nodes[i])); l.Reverse(); return l; }

		/// <summary>One of the spots found, by how much each is wanted (0: not at all).</summary>
		public List<Vector3> Pick(Func<Vector3, float> want)
		{
			float all = 0f; int pick = -1; for (int i = 0; i < nodes.Count; i++) { if (!nodes[i].Closed) continue; float w = want(P(nodes[i])); if (w <= 0f) continue; all += w; if (UnityEngine.Random.value * all < w) pick = i; }
			return pick < 0 ? null : Way(pick);
		}
		public int Found { get { return closed; } }
	}

	/// <summary>Something to eat on the raft for one animal: a tray with food in it, or grown grass.</summary>
	public sealed class PetFood
	{
		/// <summary>Where it is (in the raft's space), and how far from its middle an animal's mouth can be.</summary>
		public Vector3 At; public float Reach; public Func<bool> There; public Func<bool> Take; public object Thing;
	}

	/// <summary>What an animal does on the raft (the host's machine; the others see where it is and its mood).</summary>
	public sealed class PetBrain
	{
		enum Do { None, Idle, Sit, Sleep, Look, Go, Turn, Eat, Fall, Hop, Room }
		readonly PetBody b; Do now; bool running; float yaw, speed, until, nextFloor, fall, wantYaw, sinceCheck, nextFood, fleeUntil; Vector3 at; PetSearch search; List<Vector3> path; int leg; Vector3 aim; PetFood food; Do then;
		readonly Dictionary<object, float> notNow = new Dictionary<object, float>();
		// (its bed: the one it goes to, the one it lies in, and the hop in or out)
		PetThing bed, inBed; Do bedThen; bool tryBed; Vector3 hopFrom, hopTo, before; Vector3? comeTo; float hopAt, hopFor, hopArc;
		public PetBrain(PetBody body) { b = body; }
		/// <summary>Where it stands, in the raft's space.</summary>
		public Vector3 At { get { return at; } }
		/// <summary>The height of the floor it lives on, also while it lies in its bed.</summary>
		public float FloorY { get { return inBed != null ? inBed.Floor.y : now == Do.Hop ? Mathf.Min(hopFrom.y, hopTo.y) : at.y; } }
		public PetThing InBed { get { return inBed != null || Raft_Network.IsHost ? inBed : LiesIn(); } } public float Turned { get { return yaw; } }
		public bool Running { get { return running; } }
		public string Doing { get { return now + (now == Do.Go ? " " + leg + "/" + (path != null ? path.Count : 0) : ""); } }
		/// <summary>Tests: how often it fell, was put on another floor, found no way, and found something in its way.</summary>
		public int Falls, Moved, NoWay, Walks, Blocked; public float Far;

		/// <summary>For a player who isn't the host (only the host's brain runs): the bed it is seen to lie in, on the very place where the host lays it.</summary>
		PetThing LiesIn()
		{
			Transform pivot = PetBody.Pivot; if (pivot == null || b.transform.parent != pivot) return null; foreach (PetThing t in PetThing.Beds) { if (t == null || !t.Placed || t.Bed != b.Kind.Bed) continue; Vector3 v = b.transform.localPosition - t.Rest; if (Mathf.Abs(v.y) < 0.05f && Flat(v) < 0.15f) return t; } return null;
		}

		float Radius { get { return b.Kind.Radius * b.Scale; } }
		float Height { get { return b.Kind.Height * b.Scale; } }

		public void Leave() { if (!running) return; running = false; called = false; search = null; path = null; food = null; bed = inBed = null; comeTo = null; now = Do.None; b.Mood = PetMood.Stand; }

		void Begin()
		{
			Transform pivot = PetBody.Pivot; running = true; b.transform.SetParent(pivot, true); at = pivot.InverseTransformPoint(b.transform.position); yaw = b.Move != null && b.Move.model != null ? (Quaternion.Inverse(pivot.rotation) * b.Move.model.rotation).eulerAngles.y : 0f;
			try { b.Move.SetMovementType(MovementType.None); b.Move.useGravity = false; } catch { }
			speed = fall = 0f; nextFloor = 0f; notNow.Clear(); shut.Clear(); inBed = bed = null; if (Lies()) return; float y; if (PetFloor.Under(at, 0.9f, 0.6f, out y)) { at.y = y; Settle(); } else Fall();
		}

		/// <summary>On its floor: from here on, if this spot is no good, from the nearest one that is.</summary>
		void Settle()
		{
			b.SetDown(); long t = System.Diagnostics.Stopwatch.GetTimestamp(); bool stands = OffThings() || PetFloor.Stands(at, Radius, Height); Took[0] = Since(ref t); Took[1] = Took[2] = 0f;
			Place(PetMood.Stand, stands ? 3 : 5, false, stands); t = System.Diagnostics.Stopwatch.GetTimestamp(); Rest(UnityEngine.Random.Range(0.6f, 1.6f)); Took[3] = Since(ref t);
		}

		/// <summary>Tests: what the last landing took (ms): is there floor, has it room there, a place beside, the rest.</summary>
		internal static readonly float[] Took = new float[4];
		static float Since(ref long t) { long now = System.Diagnostics.Stopwatch.GetTimestamp(); float ms = (now - t) * 1000f / System.Diagnostics.Stopwatch.Frequency; t = now; return ms; }

		/// <summary>On top of a bed or a tray (12-29: a young one born over its parents' nest, one set down there): no way leads down from it, so it stands on the floor beside it.</summary>
		bool OffThings()
		{
			for (int i = 0; i < PetThing.Beds.Count + PetThing.Trays.Count; i++)
			{
				PetThing t = i < PetThing.Beds.Count ? PetThing.Beds[i] : PetThing.Trays[i - PetThing.Beds.Count]; if (t == null || !t.Placed) continue; Vector3 floor = t.Floor, spot; float up = at.y - floor.y;
				if (up < 0.03f || up > 0.8f || t.Gap(at) > 0.12f) continue; PetFloor.Clear(); if (!PetFloor.Nearest(new Vector3(at.x, floor.y, at.z), Radius, Height, 6, out spot)) continue; at = spot; return true;
			}
			// (12-31: the same for the top of an aquarium, a table or a chest: it would never come down to its bed and its food)
			float y, deck; Vector3 free; if (!PetFloor.Under(at, 0.1f, 0.1f, out y) || !PetFloor.Thing(PetFloor.Found) || PetFloor.Found.GetComponentInParent<Cropplot>() != null || !PetFloor.Built(at, 0f, 2.5f, out deck) || y - deck < 0.25f) return false;
			PetFloor.Clear(); if (!PetFloor.Nearest(new Vector3(at.x, deck, at.z), Radius, Height, 8, out free)) return false; at = free; return true;
		}

		void Rest(float time) { now = Do.Idle; until = Time.time + time; Mood(PetMood.Stand); search = null; path = null; food = null; bed = null; roomFor = Do.None; nextFit = Mathf.Min(nextFit, Time.time + 0.4f); }
		void Mood(PetMood m) { if (b.Mood == m) return; b.Mood = m; PetWorld.TellMood(b); }

		public void Hurt(Vector3 from) { called = false; fleeUntil = Time.time + 3.5f; if (running && now != Do.Fall && now != Do.Hop) { food = null; bed = null; if (inBed != null) { GetOut(); return; } Search(null, null, 140, Do.Look); } }

		/// <summary>It turns to what it hears.</summary>
		public void Alarm(Vector3 world)
		{
			Transform pivot = PetBody.Pivot; if (!running || pivot == null || food != null || bed != null || inBed != null || now == Do.Fall || now == Do.Hop || now == Do.Eat || Time.time < fleeUntil) return; Vector3 v = pivot.InverseTransformPoint(world) - at; v.y = 0f; if (v.sqrMagnitude < 0.01f) return;
			Mood(PetMood.Stand); search = null; path = null; wantYaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; then = Do.Idle; now = Do.Turn;
		}

		/// <summary>Called (the amber bell): it walks up to this place on its floor, whatever it was doing. False: another floor, or it can't now.</summary>
		public bool Come(Vector3 local)
		{
			if (!running || now == Do.Fall || now == Do.Hop || Time.time < fleeUntil || Mathf.Abs(local.y - FloorY) > 0.9f || Flat(local - at) < 1.2f) return false; food = null; bed = null; if (inBed != null) { comeTo = local; GetOut(); return true; } called = true; Vector3 to = new Vector3(local.x, at.y, local.z);
			Search(to, p => Flat(p - to) < 1.7f && Flat(p - to) > 0.7f && !Taken(p), 9000, Do.Look); return true;
		}
		bool called;

		public void Tick(float dt)
		{
			Transform pivot = PetBody.Pivot; if (pivot == null || dt <= 0f) return; if (!running) Begin(); dt = Mathf.Min(dt, 0.1f);
			if (b.transform.parent != pivot) b.transform.SetParent(pivot, true);
			if (inBed != null && !inBed.Placed) { inBed = null; Fall(); }
			if (now != Do.Fall && now != Do.Hop && inBed == null && Time.time > nextFloor && !Lies()) { nextFloor = Time.time + 0.35f; float y; if (!PetFloor.Under(at, 0.3f, 0.45f, out y)) Fall(); else if (Mathf.Abs(y - at.y) > 0.004f && Mathf.Abs(y - at.y) < 0.12f) at.y = y; }
			if (beside != null) { if (now == Do.Idle) Beside(); else beside = null; } if (beside != null) { if (until < Time.time + 0.1f) until = Time.time + 0.1f; }
			else if (inBed == null && Time.time > nextFit && (now == Do.Idle || now == Do.Sit || now == Do.Sleep)) Recheck();
			switch (now)
			{
				case Do.Fall: Falling(dt); break;
				case Do.Room: Rooming(); break;
				case Do.Idle: if (Time.time > until) Next(); break;
				case Do.Sit: if (Time.time > until || Wants()) Next(); break;
				case Do.Sleep: if (Night && tryBed && inBed == null && BedNow()) { Next(); break; } if (!Night || Wants() || Time.time < fleeUntil) { if (Time.time > until) Next(); } else until = Time.time + UnityEngine.Random.Range(0f, 25f); break;
				case Do.Look: Looking(); break;
				case Do.Go: Going(dt); break;
				case Do.Turn: if (Face(wantYaw, dt)) HasTurned(); break;
				case Do.Eat: Eating(); break;
				case Do.Hop: Hopping(dt); break;
			}
			if (now != Do.Go) speed = 0f; Put(pivot);
		}
		void Put(Transform pivot) { Transform t = b.transform; t.localPosition = at; t.localRotation = Quaternion.identity; if (b.Move != null && b.Move.model != null) b.Move.model.rotation = pivot.rotation * Quaternion.Euler(0f, yaw, 0f); }

		public static bool Night { get { float h = GapBehaviours.Hour; return h >= 21.5f || h >= 0f && h < 5.5f; } }
		bool Wants() { return Time.time > nextFood && PetWorld.WantsFood(b); }

		#region What next

		void Next()
		{
			if (inBed != null)
			{
				if (Time.time < fleeUntil || Wants() && Meals()) { GetOut(); return; } if (Wants()) nextFood = Time.time + 6f;
				if (Night) { until = Time.time + 20f; Settled(Do.Sleep); return; } if (now == Do.Sleep || UnityEngine.Random.value < 0.6f) GetOut(); else Settled(Do.Sit); return;
			}
			if (Time.time < fleeUntil) { Search(null, null, 140, Do.Look); return; }
			if (Wants() && Food()) return; nextFood = PetWorld.WantsFood(b) && Time.time > nextFood ? Time.time + 6f : nextFood;
			if ((Night || tryBed) && GoToBed(Night ? Do.Sleep : Do.Sit)) return;
			if (Night) { until = Time.time + UnityEngine.Random.Range(0f, 20f); if (now == Do.Idle && UnityEngine.Random.value < 0.7f || now == Do.Sit) { Settled(Do.Sleep); return; } }
			float r = UnityEngine.Random.value; if (r < 0.22f) { Rest(UnityEngine.Random.Range(2f, 6f)); return; } if (r < 0.40f && now != Do.Sit) { if (UnityEngine.Random.value < 0.6f && GoToBed(UnityEngine.Random.value < 0.5f ? Do.Sleep : Do.Sit)) return; Settled(Do.Sit); return; } Search(null, null, 170, Do.Look);
		}

		/// <summary>How much room it takes standing or lying: another keeps out of it.</summary>
		float Wide { get { return Mathf.Max(b.Kind.Radius, b.Kind.Length * 0.40f) * b.Scale; } }
		/// <summary>Another animal stands or lies there, or is on its way to that very spot.</summary>
		bool Taken(Vector3 p, float share = 1f)
		{
			foreach (PetBody o in PetBody.All)
			{
				if (o == b || o == null || o.Dead || !o.Brain.running) continue; float far = (Wide + o.Brain.Wide) * share; far *= far; if (Mathf.Abs(o.Brain.at.y - p.y) < 0.5f && (o.Brain.at - p).sqrMagnitude < far) return true;
				List<Vector3> way = o.Brain.now == Do.Go ? o.Brain.path : null; if (way != null && way.Count > 0 && (way[way.Count - 1] - p).sqrMagnitude < far) return true;
			}
			return false;
		}
		int moved;

		#region Room for its whole body (PetRoom)

		// (what it wants room for, the spots it looks at for it, and until when it makes do with a place that is too small)
		Do roomFor; List<KeyValuePair<Vector3, int>> rooms; PetSearch roomIn; int roomAt, looks; float nextFit, cramped; const int Yaws = 12;
		static PetMood Pose(Do d) { return d == Do.Sit ? PetMood.Sit : d == Do.Sleep ? PetMood.Sleep : d == Do.Eat ? PetMood.Eat : PetMood.Stand; }
		int Misfit(PetMood pose, Vector3 p, float y, int stop, object except = null) { return PetRoom.Misfit(PetRoom.Of(b, pose), p, y, b.Scale, except, stop); }
		/// <summary>How it can turn there so that all of it has room: as little as possible from how it stands. False: no way round (to: the one with the least in it).</summary>
		bool Turning(Vector3 p, PetMood pose, out float to, out int least)
		{
			to = yaw; least = 9999; for (int i = 0; i < Yaws; i++) { float y = yaw + (i + 1) / 2 * (360f / Yaws) * ((i & 1) == 0 ? 1f : -1f); int bad = Misfit(pose, p, y, least); if (bad >= least) continue; least = bad; to = y; if (bad == 0) return true; } return false;
		}
		static bool Level(ref Vector3 p) { float y; if (!PetFloor.Under(p, 0.3f, 0.45f, out y)) return false; p.y = y; return true; }

		/// <summary>At once, for one that is set down, born, fell or was loaded: turned so that it has room, or a little beside.</summary>
		void Place(PetMood pose, int rings, bool atOnce = false, bool stands = true)
		{
			beside = null; besideAny = null; besideYaw = yaw; long t = System.Diagnostics.Stopwatch.GetTimestamp(); int least; bool room = stands && Turning(at, pose, out besideYaw, out least); Took[1] = Since(ref t); if (room) { if (yaw != besideYaw) b.SetDown(); yaw = besideYaw; return; }
			float cell = PetFloor.Cell; int cx = Mathf.RoundToInt(at.x / cell), cz = Mathf.RoundToInt(at.z / cell); var l = new List<Vector3>(); for (int x = -rings; x <= rings; x++) for (int z = -rings; z <= rings; z++) l.Add(new Vector3((cx + x) * cell, at.y, (cz + z) * cell));
			Vector3 from = at; l.Sort((p, q) => (p - from).sqrMagnitude.CompareTo((q - from).sqrMagnitude)); beside = l; besideAt = 0; besidePose = pose; besideStands = stands; Beside(atOnce); Took[2] = Since(ref t);
		}
		List<Vector3> beside; int besideAt; float besideYaw; bool besideStands; Vector3? besideAny; PetMood besidePose; static readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
		/// <summary>Looks for the place beside, some 2 ms a frame (mostly the first spots are free, so it is there at once).</summary>
		void Beside(bool atOnce = false)
		{
			clock.Reset(); clock.Start(); while (beside != null && besideAt < beside.Count)
			{
				if (!atOnce && clock.Elapsed.TotalMilliseconds > 2.0) return; Vector3 p = beside[besideAt++]; float t; int bad; if (!Level(ref p) || !PetFloor.Stands(p, Radius, Height)) continue; if (!besideAny.HasValue) besideAny = p;
				if (Taken(p) || !Turning(p, besidePose, out t, out bad)) continue; beside = null; at = p; yaw = t; b.SetDown(); return;
			}
			// (none: where it can stand at all, turned so that the least of it is in something; Recheck sends it on)
			beside = null; if (!besideStands && besideAny.HasValue) at = besideAny.Value; yaw = besideYaw; b.SetDown();
		}
		/// <summary>Tests: a pose is asked of it where it stands (its own thinking is off then).</summary>
		internal void PlaceForTest(PetMood pose) { if (!running || inBed != null || PetBody.Pivot == null) return; PetFloor.Clear(); Place(pose, 6, true); Put(PetBody.Pivot); }
		/// <summary>Tests: as if it had thought of it. what: 0 stands, 1 sits, 2 lies down.</summary>
		internal void SettleForTest(int what) { if (!running || inBed != null || now == Do.Fall || now == Do.Hop) return; looks = 0; cramped = 0f; Settled(what == 1 ? Do.Sit : what == 2 ? Do.Sleep : Do.Idle); }
		/// <summary>Tests: set down there, as by a player or born there.</summary>
		internal bool PutForTest(Vector3 local, float turned) { float y; Transform pivot = PetBody.Pivot; if (!running || pivot == null || !PetFloor.Under(local, 0.9f, 0.6f, out y)) return false; local.y = y; at = local; yaw = turned; inBed = bed = null; tryBed = false; looks = 0; cramped = 0f; speed = fall = 0f; Settle(); Put(pivot); return true; }
		internal bool AtRest { get { return now == Do.Idle || now == Do.Sit || now == Do.Sleep || now == Do.Eat; } }
		/// <summary>It was set down where it has no room, and looks for the place beside.</summary>
		internal bool Placing { get { return beside != null; } }
		internal bool Cramped { get { return Time.time < cramped; } }
		internal object EatsFrom { get { return food != null ? food.Thing : null; } }

		/// <summary>Every few seconds while it rests on the floor: something may have been put there since, or it stopped where it had no room.</summary>
		void Recheck()
		{
			if (PetRoom.Of(b, Pose(now)) == null) { nextFit = Time.time + 0.4f; return; } nextFit = Time.time + UnityEngine.Random.Range(3f, 4f); if (Time.time < cramped || Misfit(Pose(now), at, yaw, 1) == 0) return; Settled(now);
		}

		/// <summary>Sits, lies down or stands still where it is, turned so that no part of it is in anything; if it can't, it walks to the nearest place where it can.</summary>
		void Settled(Do what)
		{
			if (inBed != null) { then = what; wantYaw = yaw; now = Do.Turn; return; }
			if (Taken(at) && moved < 4) { moved++; Search(null, null, 170, Do.Look); return; } moved = 0;
			float to; int least; bool room = Turning(at, Pose(what), out to, out least); if (!room && looks < 2 && Time.time > cramped) { looks++; Search(null, null, 170, Do.Look); roomFor = what; return; }
			if (!room) cramped = Time.time + 40f; looks = 0; roomFor = Do.None; then = what; wantYaw = to; if (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) > 5f) Mood(PetMood.Stand); now = Do.Turn;
		}

		/// <summary>The spots it can walk to, the nearest first, two a frame.</summary>
		void Rooming()
		{
			for (int i = 0; i < 2; i++)
			{
				if (rooms == null || roomAt >= rooms.Count) { Do what = roomFor; rooms = null; roomIn = null; cramped = Time.time + 40f; Settled(what); return; }
				KeyValuePair<Vector3, int> r = rooms[roomAt++]; Vector3 p = r.Key; float to; int least; if (!Level(ref p) || Flat(p - at) < 0.1f || Taken(p) || !Turning(p, Pose(roomFor), out to, out least)) continue;
				List<Vector3> way = roomIn.Way(r.Value); rooms = null; roomIn = null; Go(way); return;
			}
		}

		#endregion

		void HasTurned()
		{
			switch (then)
			{
				case Do.Sit: now = Do.Sit; until = Time.time + UnityEngine.Random.Range(6f, 18f); Mood(PetMood.Sit); break;
				case Do.Sleep: now = Do.Sleep; until = Time.time + 20f; Mood(PetMood.Sleep); break;
				case Do.Eat: now = Do.Eat; until = Time.time + 3.6f; Mood(PetMood.Eat); break;
				default: Rest(UnityEngine.Random.Range(1.5f, 5f)); break;
			}
		}

		#region Its bed

		/// <summary>Not one it found no way to a while ago.</summary>
		internal bool WouldTry(PetThing t) { float u; return !notNow.TryGetValue(t, out u) || Time.time > u; }
		/// <summary>It has just been given one: it goes and tries it.</summary>
		internal void TryBed() { tryBed = true; }

		/// <summary>Asleep on the floor, and there is a bed for it (again) that it can try: it gets up for it. After each try in vain it waits longer.</summary>
		bool BedNow() { PetThing t = PetWorld.BedOf(b); return t != null && WouldTry(t) && Mathf.Abs(t.Floor.y - at.y) <= 0.6f; }
		int bedFails;

		bool GoToBed(Do what)
		{
			PetThing t = PetWorld.BedOf(b); if (t == null || !WouldTry(t) || Mathf.Abs(t.Floor.y - at.y) > 0.6f) return false; tryBed = false; bedThen = what; float room = Radius + 0.42f; Search(t.Floor, p => t.Placed && t.Gap(p) < room && !Taken(p, 0.6f), 9000, Do.Look); bed = t; return true;
		}

		/// <summary>It lies in its bed already (a world was loaded): it stays there.</summary>
		bool Lies()
		{
			PetThing t = PetWorld.BedOf(b); if (t == null || bed != null) return false; Vector3 r = t.Rest; if (Flat(r - at) > 0.12f || Mathf.Abs(r.y - at.y) > 0.25f) return false; Rest(UnityEngine.Random.Range(0.6f, 1.6f)); at = r; inBed = t; before = r; PetWorld.WayToBed(b, true); return true;
		}

		void Hop(Vector3 to, bool jumps)
		{
			hopFrom = at; hopTo = to; hopAt = Time.time; float far = Flat(to - at); hopFor = jumps ? Mathf.Max(0.42f, far / 1.7f) : Mathf.Max(0.8f, far / (b.Kind.Walk * 1.2f)); hopArc = jumps ? 0.10f + Mathf.Abs(to.y - at.y) * 0.25f : 0f;
			search = null; path = null; food = null; Mood(PetMood.Stand); now = Do.Hop;
		}
		/// <summary>A tortoise climbs in, all others hop (the parrot flutters up to its perch).</summary>
		bool Jumps { get { return b.Kind.Walk > 0.3f; } }

		void GetOut()
		{
			Vector3 spot, floor = inBed.Floor; bed = null; PetFloor.Clear(); if (Flat(before - floor) > 0.1f && PetFloor.Stands(before, Radius, Height) && !Taken(before, 0.6f)) spot = before; else if (!PetFloor.Nearest(new Vector3(at.x, floor.y, at.z), Radius, Height, 5, out spot)) { comeTo = null; Rest(4f); return; }
			inBed = null; Hop(spot, Jumps);
		}

		void Hopping(float dt)
		{
			Vector3 v = hopTo - hopFrom; v.y = 0f; if (v.sqrMagnitude > 0.001f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, b.Kind.Turn * 1.6f * dt);
			if (bed != null && !bed.Placed) { bed = null; Fall(); return; } float k = Mathf.Clamp01((Time.time - hopAt) / hopFor); at = Vector3.Lerp(hopFrom, hopTo, k) + Vector3.up * hopArc * 4f * k * (1f - k); if (k < 1f) return; at = hopTo;
			if (bed != null) { inBed = bed; bed = null; bedFails = 0; before = hopFrom; float along = inBed.Turned; wantYaw = inBed.Bed == PetBedKind.Straw ? yaw : Mathf.Abs(Mathf.DeltaAngle(yaw, along)) < 90f ? along : along + 180f; then = bedThen; now = Do.Turn; return; }
			b.Sound("step"); nextFloor = 0f; if (comeTo.HasValue) { Vector3 to = comeTo.Value; comeTo = null; Rest(0.2f); if (Come(to)) return; } Rest(Time.time < fleeUntil ? 0f : 0.3f);
		}

		#endregion

		/// <summary>Something to eat lies on its floor that it hasn't tried in vain just now.</summary>
		bool Meals() { float y = FloorY, t; foreach (PetFood f in PetWorld.FoodFor(b)) if (Mathf.Abs(f.At.y - y) < 0.75f && !(notNow.TryGetValue(f.Thing, out t) && Time.time < t)) return true; return false; }

		bool Food()
		{
			PetFood best = null; float near = float.MaxValue; foreach (PetFood f in PetWorld.FoodFor(b))
			{
				float t; if (notNow.TryGetValue(f.Thing, out t) && Time.time < t) continue; if (Mathf.Abs(f.At.y - at.y) > 0.75f) continue; float d = (f.At - at).sqrMagnitude; if (d < near) { near = d; best = f; }
			}
			if (best == null) return false; Places(best); food = best; Vector3 to = best.At; if (places != null) { Search(to, p => { foreach (Vector4 q in places) if (Flat((Vector3)q - p) < 0.29f) return !Taken(p, 0.6f); return false; }, 9000, Do.Look); return true; } Search(to, Reaches(best), 9000, Do.Look); return true;
		}
		Func<Vector3, bool> Reaches(PetFood f) { float reach = f.Reach + Mouth; Vector3 to = f.At; return p => Flat(p - to) < reach + 0.16f && Flat(p - to) > Mathf.Max(0.12f, reach - 0.45f) && !Taken(p, 0.6f); }
		/// <summary>Where it can stand to eat it with room for all of it (w: its turn): beside a plot or right in it, not across its rail. Null: nowhere; then it eats as well as it can, it doesn't starve for that.</summary>
		void Places(PetFood f)
		{
			places = null; atPlace = false; var l = new List<Vector4>(); float from = Mathf.Atan2(f.At.x - at.x, f.At.z - at.z) * Mathf.Rad2Deg;
			foreach (float r in new[] { 0.55f, 0.25f, 0.9f })
			{
				for (int i = 0; i < 16; i++) { float a = from + i * 22.5f; Vector3 p = f.At - Quaternion.Euler(0f, a, 0f) * Vector3.forward * (f.Reach * r + Mouth); p.y = at.y; if (!Level(ref p) || Misfit(PetMood.Eat, p, a, 1, f.Thing) > 0 || !PetFloor.Stands(p, Radius, Height) || Taken(p, 0.6f)) continue; l.Add(new Vector4(p.x, p.y, p.z, a)); }
				if (l.Count >= 4) break;
			}
			if (l.Count > 0) places = l;
		}
		List<Vector4> places; bool atPlace; float placeYaw;

		/// <summary>From its feet to its mouth when its head is down.</summary>
		float Mouth { get { return b.Kind.Nose * b.Scale; } }
		static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

		void Search(Vector3? to, Func<Vector3, bool> goal, int most, Do next) { path = null; search = new PetSearch(at, Radius, Height, to, goal, most, Shut); roomFor = Do.None; now = next; Mood(PetMood.Stand); }

		void Looking()
		{
			if (search == null) { Rest(1f); return; } search.Step(); if (!search.Done) return; PetSearch s = search; search = null;
			if (s.Hemmed) { Vector3 out_; PetFloor.Clear(); if (PetFloor.Nearest(at, Radius, Height, 5, out out_)) { called = false; bool sleepy = bed != null; food = null; bed = null; if (sleepy) tryBed = true; Hop(out_, Jumps); return; } }
			if (called) { called = false; if (s.Path != null) Go(s.Path); else Rest(1f); return; }
			if (bed != null)
			{
				if (s.Path == null) { NoWay++; notNow[bed] = Time.time + 60f * (1 << Mathf.Min(2, bedFails++)); PetWorld.WayToBed(b, false); bed = null; Rest(0.5f); return; } PetWorld.WayToBed(b, true); Go(s.Path); return;
			}
			if (food != null)
			{
				if (s.Path == null && places != null) { places = null; Search(food.At, Reaches(food), 9000, Do.Look); return; } // (no way to where it has room: then as near as it comes)
				if (s.Path == null) { NoWay++; notNow[food.Thing] = Time.time + 25f; food = null; Rest(0.5f); return; } Go(s.Path); return;
			}
			if (roomFor != Do.None) { roomIn = s; rooms = s.Near(at, 90); roomAt = 0; now = Do.Room; return; }
			bool flee = Time.time < fleeUntil; Vector3? friend = null; if (!flee && !Night && UnityEngine.Random.value < 0.3f) friend = Friend();
			List<Vector3> way = s.Pick(p =>
			{
				float d = Flat(p - at); if (d < (flee ? 2f : 0.6f)) return 0f; if (Taken(p)) return 0f;
				if (friend.HasValue) { float f = Flat(p - friend.Value); return f < 0.6f ? 0f : 1f / (0.3f + f * f * f); }
				return flee ? d * d : Mathf.Min(d, 3f) * (d > 6f ? 0.3f : 1f);
			});
			if (way == null) { Rest(UnityEngine.Random.Range(2f, 5f)); return; } Go(way);
		}

		/// <summary>A player on this floor near it: it likes to go there.</summary>
		Vector3? Friend()
		{
			Transform pivot = PetBody.Pivot; foreach (Network_Player p in Players.All) { if (p == null || p.transform.parent != pivot) continue; Vector3 l = pivot.InverseTransformPoint(p.transform.position); if (Mathf.Abs(l.y - 0.9f - at.y) < 0.8f && Flat(l - at) < 9f && Flat(l - at) > 1.6f) return l; } return null;
		}

		#endregion

		#region Walking

		void Go(List<Vector3> way) { path = way; leg = 0; now = Do.Go; Walks++; sinceCheck = 0f; NextLeg(); }

		/// <summary>The next spot of the way to walk straight to: as far along it as there is good floor all the way.</summary>
		bool NextLeg()
		{
			if (path == null || leg >= path.Count) return false; from = leg - 1; int to = leg; foreach (int far in new[] { 8, 5, 3 }) { int j = Mathf.Min(path.Count - 1, leg + far); if (j <= leg) continue; if (Straight(path[j]) && !Rubbing(path, j)) { to = j; break; } }
			aim = path[to]; leg = to + 1; return true;
		}
		/// <summary>The short cut goes along a rail that the way itself keeps clear of.</summary>
		bool Rubbing(List<Vector3> way, int j) { float cut = PetRoom.Rubs(at, way[j], Radius); if (cut <= 0f) return false; float round = PetRoom.Rubs(at, way[leg], Radius); for (int i = leg; i < j; i++) round += PetRoom.Rubs(way[i], way[i + 1], Radius); return cut > round + 0.1f; }
		bool Straight(Vector3 to) { return Flat(to - at) <= 3.36f && PetFloor.Straight(at, to, Radius, Height); }

		// (between two good spots there can be a thin thing neither of them touches. What was in the way is remembered for a while, so that the next way goes round it)
		int from; readonly Dictionary<long, float> shut = new Dictionary<long, float>();
		static long Link(int x, int z, int x2, int z2) { long a = (x + 4096L) * 8192L + z + 4096L, c = (x2 + 4096L) * 8192L + z2 + 4096L; return a < c ? a * 67108864L + c : c * 67108864L + a; }
		bool Shut(int x, int z, int x2, int z2) { float u; return shut.Count > 0 && shut.TryGetValue(Link(x, z, x2, z2), out u) && Time.time < u; }
		void Remember(Vector3 where)
		{
			if (path == null || leg < 1 || leg > path.Count) return; if (shut.Count > 200) shut.Clear(); float near = float.MaxValue; long link = 0; Func<float, int> cell = v => Mathf.RoundToInt(v / PetFloor.Cell);
			for (int i = Mathf.Max(0, from); i < leg; i++)
			{
				Vector3 q = path[i]; bool first = i == 0 && from < 0; if (i == 0 && !first) continue; Vector3 p = first ? q : path[i - 1]; if (!first && i <= from) continue; float d = Flat((p + q) * 0.5f - where); if (d < near) { near = d; link = Link(cell(p.x), cell(p.z), cell(q.x), cell(q.z)); }
			}
			if (link != 0) shut[link] = Time.time + 40f;
		}

		bool Face(float want, float dt) { float d = Mathf.DeltaAngle(yaw, want); yaw = Mathf.MoveTowardsAngle(yaw, want, b.Kind.Turn * dt * Mathf.Clamp(Mathf.Abs(d) / 40f, 0.25f, 1f)); return Mathf.Abs(Mathf.DeltaAngle(yaw, want)) < 2f; }

		void Going(float dt)
		{
			Vector3 v = aim - at; v.y = 0f; float left = v.magnitude; bool flee = Time.time < fleeUntil, end = path == null || leg >= path.Count;
			if (left < 0.03f || !end && left < 0.10f) { if (NextLeg()) return; Arrived(); return; }
			float want = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, off = Mathf.Abs(Mathf.DeltaAngle(yaw, want)); Face(want, dt);
			float most = (flee ? b.Kind.Run : b.Kind.Walk * (food != null ? 1.25f : 1f)) * Mathf.Sqrt(b.Scale), go = off > 65f ? 0f : off > 25f ? most * 0.45f : most; if (end) go = Mathf.Min(go, 0.12f + left * 2.4f);
			speed = Mathf.MoveTowards(speed, go, dt * (go < speed ? 6f : 2.6f)); float step = Mathf.Min(speed * dt, left); sinceCheck -= step;
			// the next step only where there is floor now: somebody may have taken it away or put something there since
			if (sinceCheck <= 0f) { sinceCheck = 0.16f; Vector3 ahead = at + v / left * Mathf.Min(left, 0.26f); if (!PetFloor.Stands(ahead, Radius, Height) && PetFloor.Stands(at, Radius, Height)) { PetFloor.Clear(); Blocked++; Remember(ahead); PetFood f = food; bool sleepy = bed != null; Rest(0.3f); if (f != null) notNow[f.Thing] = Time.time + 2f; if (sleepy) tryBed = true; return; } }
			at += v / left * step; Far += step;
		}

		void Arrived()
		{
			if (bed != null) { Hop(bed.Rest, Jumps); return; }
			if (food == null) { if (Time.time < fleeUntil) { Search(null, null, 140, Do.Look); return; } Settled(roomFor != Do.None ? roomFor : UnityEngine.Random.value < 0.3f && !Night ? Do.Sit : Do.Idle); return; }
			if (atPlace) { then = Do.Eat; wantYaw = placeYaw; now = Do.Turn; return; }
			if (places != null) { float near = float.MaxValue; Vector4 best = Vector4.zero; foreach (Vector4 q in places) { Vector3 p = q; float d = Flat(p - at); if (d < near && (d < 0.04f || Straight(p))) { near = d; best = q; } } if (near < 1.2f) { atPlace = true; placeYaw = best.w; path = null; aim = new Vector3(best.x, at.y, best.z); leg = 0; return; } }
			// the last bit: its mouth over the food
			Vector3 v = food.At - at; v.y = 0f; float left = v.magnitude; if (left > 0.05f) { Vector3 stand = food.At - v / left * (food.Reach * 0.55f + Mouth); stand.y = at.y; if (Flat(stand - at) > 0.04f && Flat(stand - at) < 0.6f && path != null && path.Count > 0 && Straight(stand)) { path = null; aim = stand; leg = 0; return; } }
			then = Do.Eat; wantYaw = left > 0.02f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : yaw; now = Do.Turn;
		}

		void Eating()
		{
			if (food == null || !food.There()) { Rest(0.5f); return; } if (Time.time < until) return; PetFood f = food; if (f.Take()) PetWorld.Ate(b); else notNow[f.Thing] = Time.time + 5f; nextFood = Time.time + 2f; Rest(UnityEngine.Random.Range(1f, 3f));
		}

		#endregion

		#region No floor under it any more

		void Fall() { now = Do.Fall; Falls++; fall = 0f; comeTo = null; search = null; path = null; food = null; bed = inBed = null; Mood(PetMood.Stand); }

		void Falling(float dt)
		{
			float y; Vector3 spot;
			// a floor below it: it falls there. None: it is put on the nearest floor there is, never in the sea
			if (!PetFloor.Under(at, 0.3f, 14f, out y)) { if (Save(out spot)) { at = spot; Moved++; PetWorld.Log(b.Kind.Label + " #" + b.Index + ": no floor under it, put at " + at.ToString("F1")); Rest(1f); } return; }
			fall = Mathf.Min(9f, fall + 9.8f * dt); at.y -= fall * dt; if (at.y > y) return; at.y = y; if (fall > 2f) b.Sound("step"); if (!OffThings() && !PetFloor.Stands(at, Radius, Height)) { if (PetFloor.Nearest(at, Radius, Height, 6, out spot)) at = spot; else if (Save(out spot)) { at = spot; Moved++; } } Place(PetMood.Stand, 3); Rest(1f);
		}

		/// <summary>From anywhere: the raft's floor nearest to it.</summary>
		internal bool Home(out Vector3 spot) { at = PetBody.Pivot.InverseTransformPoint(b.transform.position); return Save(out spot); }

		/// <summary>The free floor nearest to it under what it was put down on; none there: as Home.</summary>
		internal bool Down(out Vector3 spot) { at = PetBody.Pivot.InverseTransformPoint(b.transform.position); PetFloor.Clear(); float y; if (PetFloor.Built(at, 0.5f, 4f, out y) && PetFloor.Nearest(new Vector3(at.x, y, at.z), Radius, Height, 8, out spot)) return true; return Save(out spot); }

		/// <summary>The nearest floor of the raft it can stand on.</summary>
		bool Save(out Vector3 spot)
		{
			spot = at; Transform pivot = PetBody.Pivot; bool half = false; Block f = null; try { f = BlockCreator.ClosestWalkableFloorToPosition(pivot.TransformPoint(at), false, ref half); } catch { } if (f == null) return false;
			Vector3 p = pivot.InverseTransformPoint(f.transform.position); float y; if (PetFloor.Under(p, 1.6f, 0.6f, out y)) { p.y = y; if (PetFloor.Nearest(p, Radius, Height, 8, out spot)) return true; }
			// (that floor is full of things: any other)
			foreach (Block o in BlockCreator.GetPlacedBlocks()) { if (o == null || o.buildableItem == null || !(Block.IsBlockIndexFoundation(o.buildableItem.UniqueIndex) || Block.IsBlockIndexFloor(o.buildableItem.UniqueIndex))) continue; p = pivot.InverseTransformPoint(o.transform.position); if (!PetFloor.Under(p, 0.4f, 0.4f, out y)) continue; p.y = y; if (PetFloor.Nearest(p, Radius, Height, 2, out spot)) return true; }
			return false;
		}

		#endregion
	}

	/// <summary>Raft's own walking on the raft: not for ours (PetBrain walks). Its movement is off, so nothing pushes it about.</summary>
	[HarmonyPatch(typeof(AI_State_Domestic_Walk), "UpdateState")]
	static class PetWalkPatch
	{
		static bool Prefix(AI_State_Domestic_Walk __instance) { return PetBody.All.Count == 0 || __instance.GetComponentInParent<PetBody>() == null; }
	}
	[HarmonyPatch(typeof(AI_State_Domestic_Walk), "EnterState")]
	static class PetWalkStartPatch
	{
		static void Postfix(AI_State_Domestic_Walk __instance) { if (PetBody.All.Count == 0) return; PetBody b = __instance.GetComponentInParent<PetBody>(); if (b != null && b.Move != null) try { b.Move.SetMovementType(MovementType.None); } catch { } }
	}

	/// <summary>Raft's hunger (only grass, and nothing ever dies of it): not for ours (PetWorld).</summary>
	[HarmonyPatch(typeof(AI_NetworkBehaviour_Domestic), "HandleHunger")]
	static class PetHungerPatch
	{
		static bool Prefix(AI_NetworkBehaviour_Domestic __instance)
		{
			if (PetBody.All.Count == 0) return true; PetBody b = PetBody.Of(__instance); if (b == null) return true; __instance.HungerTimer = b.Hungry ? 0f : 600f; var c = __instance as AI_NetworkBehaviour_Chicken; if (c != null) c.EggTimer = 9999f; return false;
		}
	}

	/// <summary>A hit on one of ours: any weapon counts the same, so many hits kill it.</summary>
	[HarmonyPatch(typeof(Network_Host), "DamageEntity")]
	static class PetTakesPatch
	{
		static void Prefix(Network_Entity entity, ref float damage, EntityType damageInflictorEntityType)
		{
			try { if (PetBody.All.Count == 0 || entity == null || damage <= 0f || damageInflictorEntityType != EntityType.Player) return; PetBody b = PetBody.Of(entity); if (b != null && damage < 900f) damage = PetKinds.Health / PetKinds.Hits + 0.1f; }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] A hit on an animal: " + e.Message); }
		}
	}

	/// <summary>Its death isn't a clucker's: no cry of one, no count for one.</summary>
	[HarmonyPatch(typeof(AI_StateMachine_Animal), "OnDeath")]
	static class PetDeathPatch
	{
		static bool Prefix(AI_StateMachine_Animal __instance) { return PetBody.All.Count == 0 || PetBody.Of(__instance.networkBehaviour) == null; }
	}
}
