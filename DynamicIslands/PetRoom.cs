using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The room a raft animal's whole body takes as it stands, sits, lies or eats, turned as it is (PetFloor only knows a circle round its feet): nothing of
	/// the raft may be in it, and floor of one height must be under it. A body is a map of small squares with the lowest and highest point over each, made once per kind and pose
	/// from the model itself. The wooden rails round Raft's grass plots have no colliders of that height (only a flat box of 5 cm): they are known here from the piece that is drawn.
	/// </summary>
	public static class PetRoom
	{
		public sealed class Map { public Vector2[] Cell; public float[] Low, High; public Vector3 Mid, Size; public Vector2[] Feet; }
		const float Grid = 0.05f;
		static readonly Dictionary<int, Map> maps = new Dictionary<int, Map>(); static readonly Collider[] over = new Collider[24], one = new Collider[12]; static int solids;

		#region The body

		/// <summary>pose: Stand, Sit, Eat or Sleep. Null: not there yet (each is worked out beside the game, some 50 ms).</summary>
		internal static Map Of(PetBody b, PetMood pose)
		{
			Map m; int kind = b.Kind.Index * 8, key = kind + (int)pose; lock (maps) if (maps.TryGetValue(key, out m)) return m; MonsterShape s = b.Shape; if (s == null) return null;
			foreach (PetMood x in new[] { PetMood.Stand, PetMood.Sit, PetMood.Eat, PetMood.Sleep })
			{
				PetMood p = x; string name = b.Kind.Name; lock (maps) { if (maps.ContainsKey(kind + (int)p)) continue; maps[kind + (int)p] = null; }
				ThreadPool.QueueUserWorkItem(_ => { try { Map made = Make(name, s, p); lock (maps) maps[kind + (int)p] = made; } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] The room of the " + name + ", " + p + ": " + e); } });
			}
			return null;
		}

		/// <summary>Some moments of the pose, all in one map (own size, at 0,0,0, looking to +z).</summary>
		public static Map Make(string kind, MonsterShape s, PetMood pose)
		{
			PetMoves moves = PetMoves.Make(kind, s); moves.Ground = p => 0f; moves.Awake = true; moves.Glad = 0.5f; moves.Mood = pose; var at = new Dictionary<long, int>(); var cell = new List<Vector2>(); var low = new List<float>(); var high = new List<float>();
			Vector3 min = Vector3.one * 99f, max = Vector3.one * -99f; int step = s.Points.Length > 2400 ? 2 : 1;
			for (int f = 1; f <= 200; f++)
			{
				moves.Step(1f / 30f); if (f < 80 || f % 24 != 0) continue;
				for (int i = 0; i < s.Points.Length; i += step)
				{
					Vector3 p = PetTagFit.Skinned(s, moves.Rig, i); min = Vector3.Min(min, p); max = Vector3.Max(max, p); int x = Mathf.FloorToInt(p.x / Grid), z = Mathf.FloorToInt(p.z / Grid), k; long key = ((long)x << 32) ^ (uint)z;
					if (!at.TryGetValue(key, out k)) { at[key] = cell.Count; cell.Add(new Vector2((x + 0.5f) * Grid, (z + 0.5f) * Grid)); low.Add(p.y); high.Add(p.y); } else { if (p.y < low[k]) low[k] = p.y; if (p.y > high[k]) high[k] = p.y; }
				}
			}
			// (what touches the floor, farthest out to each side)
			var feet = new List<Vector2>(); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f, far = 0f; int best = -1; for (int k = 0; k < cell.Count; k++) { if (low[k] > 0.025f) continue; float d = cell[k].x * Mathf.Sin(a) + cell[k].y * Mathf.Cos(a); if (d > far) { far = d; best = k; } } if (best >= 0 && !feet.Contains(cell[best])) feet.Add(cell[best]); }
			return new Map { Cell = cell.ToArray(), Low = low.ToArray(), High = high.ToArray(), Mid = (min + max) * 0.5f, Size = max - min, Feet = feet.ToArray() };
		}

		#endregion

		#region The rails of the grass plots

		/// <summary>One rail, in the raft's space: x along it, z across.</summary>
		public struct Rail { public Vector3 Mid; public Quaternion Back; }
		/// <summary>Half its length (it goes on past the corner), half its width, its height (Raft's meshes GrassPlot_*: 0.67-0.75 from the middle, 0.12-0.16 high).</summary>
		public const float Along = 0.834f, Across = 0.042f, Top = 0.145f;
		static readonly List<Rail> rails = new List<Rail>(); static float railsUntil = -1f; static Transform railsOn; static readonly List<MeshFilter> filters = new List<MeshFilter>();

		/// <summary>Looked up once a second: plots beside each other become one, Raft changes their pieces.</summary>
		public static List<Rail> Rails()
		{
			Transform pivot = PetBody.Pivot; if (Time.time < railsUntil && Time.time > railsUntil - 2f && railsOn == pivot) return rails; railsUntil = Time.time + 1f; railsOn = pivot; rails.Clear(); List<Cropplot> all = null; try { all = PlantManager.allCropplots; } catch { } if (pivot == null || all == null) return rails;
			foreach (Cropplot c in all)
			{
				if (c == null || !c.transform.IsChildOf(pivot)) continue; c.GetComponentsInChildren(false, filters);
				foreach (MeshFilter f in filters)
				{
					Mesh m = f.sharedMesh; if (m == null || !m.name.StartsWith("GrassPlot_", StringComparison.Ordinal)) continue; Renderer r = f.GetComponent<Renderer>(); if (r == null || !r.enabled) continue; string n = m.name.Substring(10); bool px, mx, pz, mz;
					if (n.StartsWith("MiddleWSides", StringComparison.Ordinal)) { px = mx = false; pz = mz = true; } else if (n.StartsWith("Middle", StringComparison.Ordinal)) px = mx = pz = mz = false;
					else if (n.StartsWith("Corner", StringComparison.Ordinal)) { px = mz = true; mx = pz = false; } else if (n.StartsWith("Side", StringComparison.Ordinal)) { mz = true; px = mx = pz = false; } else if (n.StartsWith("Ending", StringComparison.Ordinal)) { px = mx = mz = true; pz = false; } else px = mx = pz = mz = true;
					if (px) Add(f.transform, pivot, Vector3.right); if (mx) Add(f.transform, pivot, Vector3.left); if (pz) Add(f.transform, pivot, Vector3.forward); if (mz) Add(f.transform, pivot, Vector3.back);
				}
			}
			filters.Clear(); return rails;
		}
		static void Add(Transform t, Transform pivot, Vector3 side) { rails.Add(new Rail { Mid = pivot.InverseTransformPoint(t.TransformPoint(side * 0.71f)), Back = Quaternion.Inverse(Quaternion.Inverse(pivot.rotation) * t.rotation * Quaternion.LookRotation(side)) }); }

		/// <summary>How deep a point (in the raft's space) is in a rail; 0: in none.</summary>
		public static float InRail(Vector3 p)
		{
			float deep = 0f; foreach (Rail r in Rails()) { Vector3 q = p - r.Mid; if (q.y < -0.02f || q.y > Top || q.x * q.x + q.z * q.z > 0.75f) continue; float up = q.y; q = r.Back * q; deep = Mathf.Max(deep, Mathf.Min(Mathf.Min(Along - Mathf.Abs(q.x), Across - Mathf.Abs(q.z)), Top - up)); } return deep;
		}

		#endregion

		/// <summary>Not a thing it could lie in: what moves, what is only held there to be built, the thing it eats from.</summary>
		static bool Skip(Collider c, object except)
		{
			if (c == null || c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic || c.GetComponentInParent<AI_NetworkBehaviour>() != null || c.GetComponentInParent<Network_Player>() != null || c.GetComponentInParent<PickupItem>() != null) return true;
			Block b = c.GetComponentInParent<Block>(); if (b != null && !b.hasBeenPlaced) return true; var t = except as PetThing; return t != null && c.GetComponentInParent<PetThing>() == t;
		}

		/// <summary>In how many of its squares something of the raft is, or no level floor under it, if it stood there (at: on the floor, in the raft's space). 0: it has room. It stops counting at "stop".</summary>
		public static int Misfit(Map m, Vector3 at, float yaw, float scale, object except, int stop)
		{
			Transform pivot = PetBody.Pivot; if (m == null || pivot == null) return 0; if (solids == 0) solids = PetFloor.Solids; int bad = 0; float a = yaw * Mathf.Deg2Rad, sin = Mathf.Sin(a), cos = Mathf.Cos(a), e = Grid * 0.5f * scale, reach = (new Vector2(m.Mid.x, m.Mid.z).magnitude + new Vector2(m.Size.x, m.Size.z).magnitude * 0.5f) * scale;
			foreach (Rail r in Rails())
			{
				Vector3 v = at - r.Mid; float top = r.Mid.y + Top - 0.01f; if (at.y > top || at.y < r.Mid.y - 0.3f) continue; v.y = 0f; Vector3 near = r.Back * v; if (Mathf.Abs(near.x) > Along + reach || Mathf.Abs(near.z) > Across + reach) continue;
				for (int i = 0; i < m.Cell.Length; i++) { if (at.y + m.Low[i] * scale > top) continue; Vector2 c = m.Cell[i] * scale; Vector3 q = r.Back * new Vector3(v.x + c.x * cos + c.y * sin, 0f, v.z - c.x * sin + c.y * cos); if (Mathf.Abs(q.x) < Along + e - 0.01f && Mathf.Abs(q.z) < Across + e - 0.01f && ++bad >= stop) return bad; }
			}
			foreach (Vector2 f in m.Feet) { Vector2 c = f * scale; float y; if ((!PetFloor.Under(new Vector3(at.x + c.x * cos + c.y * sin, at.y, at.z - c.x * sin + c.y * cos), 0.1f, 0.2f, out y) || Mathf.Abs(y - at.y) > 0.03f) && ++bad >= stop) return bad; }
			// (first the whole box; only if something is in it, square by square)
			Quaternion turn = pivot.rotation * Quaternion.Euler(0f, yaw, 0f); float low = 0.03f, high = Mathf.Max(low + 0.02f, (m.Mid.y + m.Size.y * 0.5f) * scale); int n = Physics.OverlapBoxNonAlloc(pivot.TransformPoint(new Vector3(at.x + (m.Mid.x * cos + m.Mid.z * sin) * scale, at.y + (low + high) * 0.5f, at.z + (m.Mid.z * cos - m.Mid.x * sin) * scale)), new Vector3(m.Size.x * scale, high - low, m.Size.z * scale) * 0.5f, over, turn, solids, QueryTriggerInteraction.Ignore);
			bool any = false; for (int i = 0; i < n && !any; i++) any = !Skip(over[i], except); if (!any) return bad;
			for (int i = 0; i < m.Cell.Length; i++)
			{
				Vector2 c = m.Cell[i] * scale; float lo = Mathf.Max(low, m.Low[i] * scale), hi = Mathf.Max(lo + 0.01f, m.High[i] * scale); int k = Physics.OverlapBoxNonAlloc(pivot.TransformPoint(new Vector3(at.x + c.x * cos + c.y * sin, at.y + (lo + hi) * 0.5f, at.z - c.x * sin + c.y * cos)), new Vector3(e, (hi - lo) * 0.5f, e), one, turn, solids, QueryTriggerInteraction.Ignore);
				for (int j = 0; j < k; j++) if (!Skip(one[j], except)) { if (++bad >= stop) return bad; break; }
			}
			return bad;
		}

		/// <summary>Tests: how deep the drawn body lies in another thing of the raft now, and in what (its own bed and the tray it eats from don't count).</summary>
		internal static float Deep(PetBody b, out string what)
		{
			what = ""; Transform pivot = PetBody.Pivot; MonsterShape s = b.Shape; if (pivot == null || s == null || b.Moves == null) return 0f; if (solids == 0) solids = PetFloor.Solids; float deep = 0f, floor = pivot.InverseTransformPoint(b.Holder.position).y; var points = new Vector3[s.Points.Length]; Bounds box = new Bounds(pivot.InverseTransformPoint(b.Holder.position), Vector3.zero);
			for (int i = 0; i < points.Length; i++) { points[i] = pivot.InverseTransformPoint(b.Holder.TransformPoint(PetTagFit.Skinned(s, b.Moves.Rig, i))); box.Encapsulate(points[i]); float d = InRail(points[i]); if (d > deep) { deep = d; what = "a plot's rail"; } }
			PetThing bed = b.Brain.InBed ?? PetWorld.BedOf(b), tray = b.Mood == PetMood.Eat ? b.Brain.EatsFrom as PetThing : null; if (bed != null && !Raft_Network.IsHost && bed.Gap(box.center) > 0.1f) bed = null;
			var hits = Physics.OverlapBox(pivot.TransformPoint(box.center), box.extents, pivot.rotation, solids, QueryTriggerInteraction.Ignore);
			foreach (Collider c in hits)
			{
				if (Skip(c, bed) || Skip(c, tray)) continue; var mesh = c as MeshCollider; if (mesh != null && !mesh.convex || c is TerrainCollider) continue; Bounds cb = c.bounds; cb.Expand(0.001f);
				foreach (Vector3 p in points)
				{
					if (p.y < floor + 0.015f) continue; Vector3 w = pivot.TransformPoint(p); if (!cb.Contains(w) || !In(c, w)) continue;
					float d = 0f; while (d < 0.30f) { d += 0.01f; if (!In(c, w + pivot.right * d) || !In(c, w - pivot.right * d) || !In(c, w + pivot.forward * d) || !In(c, w - pivot.forward * d) || !In(c, w + pivot.up * d) || !In(c, w - pivot.up * d)) break; } if (d <= deep) continue; deep = d; Block k = c.GetComponentInParent<Block>(); what = (k != null ? k.name : c.transform.root.name) + "/" + c.name;
				}
			}
			return deep;
		}
		static bool In(Collider c, Vector3 w) { return (c.ClosestPoint(w) - w).sqrMagnitude < 1e-9f; }
	}
}
