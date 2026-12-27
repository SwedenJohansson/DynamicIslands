using System.Text.RegularExpressions;
using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A small boulder scattered on a steep cliff goes away when its island comes up in a world (the saved island keeps it):
	/// Raft's own cliffs have no loose stones in them. Scattering puts a rock level with its middle on the ground: on a wall steeper than about
	/// 48 degrees half of it hung out in the air, as if glued on (a player's picture of Star Fort, 12-24; some 90 on 40 library
	/// islands). One that something stands on, one with settings of its own and the big ones that make up a cliff stay.
	/// A heap of sand, clay or dirt on a slope is laid along it (12-26): put down level, only its edge stuck out of the wall
	/// (The Green Room's cliff, and on many a reef's side). On a wall above the water it slides down to where the ground levels out.
	/// </summary>
	public class BoulderRest : MonoBehaviour
	{
		static readonly Regex Small = new Regex(@"^(CaravanIsland_)?(SmallBoulder\d|SmallRock_\d)", RegexOptions.IgnoreCase);
		/// <summary>The slope (degrees) from which a boulder goes, how far out of the wall it must stand for it (m), and the highest that counts as small (m).</summary>
		const float Steep = 48f, Out = 0.3f, Biggest = 7f;

		/// <summary>The heaps laid along the slope they are on, from this slope to that (degrees).</summary>
		static readonly Regex Heap = new Regex(@"^Pickup_Landmark_(Sand|Clay|Dirt)", RegexOptions.IgnoreCase);
		const float HeapFrom = 15f, HeapTo = 80f;
		bool heap;

		public static void Mark(GameObject go, IslandObject o)
		{
			if (o == null || (o.Props != null && o.Props.Count > 0)) return;
			bool heaped = Heap.IsMatch(o.Name ?? "") && Vector3.Angle(go.transform.up, Vector3.up) < 3f; // (one a builder turned stays)
			if (!heaped && !Small.IsMatch(o.Name ?? "")) return;
			go.AddComponent<BoulderRest>().heap = heaped;
		}

		public static void OnIslandReady(GameObject root)
		{
			BoulderRest[] rocks = root.GetComponentsInChildren<BoulderRest>(true);
			if (rocks.Length == 0) return;
			Physics.SyncTransforms();
			int set = 0, laid = 0, heaps = 0, slid = 0;
			foreach (BoulderRest b in rocks)
			{
				if (b.heap) { heaps++; if (Slide(b.transform, root.transform)) slid++; if (Lay(b.transform, root.transform)) laid++; }
				else if (b.gameObject.activeInHierarchy && Glued(b.transform, root.transform)) set++;
				Destroy(b);
			}
			if (set + laid + slid == 0) return;
			Physics.SyncTransforms();
			if (set > 0) Debug.Log("[CUSTOM ISLANDS] " + set + " of " + (rocks.Length - heaps) + " small boulders on steep cliffs taken away");
			if (laid > 0) Debug.Log("[CUSTOM ISLANDS] " + laid + " of " + heaps + " heaps of sand, clay and dirt laid along their slope" + (slid > 0 ? ", " + slid + " slid down from a wall first" : ""));
		}

		/// <summary>The ground's slope at a point, from eight points round it (normal up); false off the ground.</summary>
		static bool Slope(Vector3 at, float reach, Transform root, out Vector3 on, out Vector3 normal)
		{
			on = at; normal = Vector3.zero;
			RaycastHit h;
			if (!Land(at + Vector3.up * 30f, Vector3.down, 60f, root, out h)) return false;
			on = h.point;
			Vector3 first = Vector3.zero, last = Vector3.zero;
			for (int i = 0; i < 8; i++)
			{
				float a = i * Mathf.PI / 4f;
				if (!Land(new Vector3(on.x + Mathf.Cos(a) * reach, on.y + 30f, on.z + Mathf.Sin(a) * reach), Vector3.down, 60f, root, out h)) return false;
				if (i == 0) first = h.point; else normal += Vector3.Cross(h.point - on, last - on);
				last = h.point;
			}
			normal = (normal + Vector3.Cross(first - on, last - on)).normalized;
			if (normal.y < 0f) normal = -normal;
			return true;
		}

		/// <summary>A heap on a wall above the water (steeper than SlideFrom) set down where the ground under the wall levels out, at most
		/// SlideDrop m lower, on dry ground with nothing in the way; where there is no such place it stays.</summary>
		const float SlideFrom = 55f, SlideTo = 38f, SlideDrop = 9f;
		static bool Slide(Transform heap, Transform root)
		{
			Vector3 at = heap.position, on, normal;
			if (at.y < 0.6f || !Slope(at, 0.45f, root, out on, out normal)) return false;
			float deep = at.y - on.y;
			if (Mathf.Abs(deep) > 0.6f || Vector3.Angle(normal, Vector3.up) < SlideFrom) return false;
			for (int i = 0; i < 60; i++)
			{
				var down = new Vector3(normal.x, 0f, normal.z);
				if (down.sqrMagnitude < 1e-4f) return false;
				if (!Slope(on + down.normalized * 0.25f, 0.45f, root, out on, out normal) || on.y < 0.4f || at.y - on.y > SlideDrop) return false;
				if (Vector3.Angle(normal, Vector3.up) > SlideTo) continue;
				foreach (Collider c in Physics.OverlapSphere(on + Vector3.up * 0.45f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
					if (!(c is TerrainCollider) && !c.transform.IsChildOf(heap)) return false;
				heap.position = on + Vector3.up * deep;
				return true;
			}
			return false;
		}

		/// <summary>A heap turned with the ground under it, as deep in it as it was.</summary>
		static bool Lay(Transform heap, Transform root)
		{
			const float reach = 0.45f;
			Vector3 at = heap.position, normal = Vector3.zero;
			RaycastHit under;
			if (!Land(at + Vector3.up * 30f, Vector3.down, 60f, root, out under)) return false;
			float deep = at.y - under.point.y;
			if (Mathf.Abs(deep) > 0.6f) return false; // (on a floor or in a cave, not on the ground)
			var ring = new Vector3[8];
			for (int i = 0; i < ring.Length; i++)
			{
				float a = i * Mathf.PI / 4f;
				RaycastHit h;
				if (!Land(new Vector3(at.x + Mathf.Cos(a) * reach, at.y + 30f, at.z + Mathf.Sin(a) * reach), Vector3.down, 60f, root, out h)) return false;
				ring[i] = h.point;
			}
			for (int i = 0; i < ring.Length; i++) normal += Vector3.Cross(ring[(i + 1) % ring.Length] - under.point, ring[i] - under.point);
			normal = normal.normalized;
			if (normal.y < 0f) normal = -normal;
			float slope = Vector3.Angle(normal, Vector3.up);
			if (slope < HeapFrom || slope > HeapTo) return false;
			heap.rotation = Quaternion.FromToRotation(Vector3.up, normal) * heap.rotation;
			heap.position = under.point + normal * deep;
			// (in a fold of the wall the ground stands up round it: out of it as far - The Green Room's was in it to the tip)
			Vector3 side = Vector3.Cross(normal, Vector3.up).normalized, up = Vector3.Cross(side, normal);
			float most = 0f, sum = 0f; int hits = 0;
			for (int i = 0; i < 8; i++)
			{
				float t = i * Mathf.PI / 4f;
				RaycastHit h;
				if (!Land(under.point + (side * Mathf.Cos(t) + up * Mathf.Sin(t)) * 0.28f + normal * 1.5f, -normal, 3f, root, out h)) continue;
				float over = 1.5f - h.distance;
				hits++; sum += over; most = Mathf.Max(most, over);
			}
			if (hits > 0) heap.position += normal * Mathf.Clamp((sum / hits + most) * 0.5f, 0f, 0.35f);
			return true;
		}

		static bool Glued(Transform rock, Transform root)
		{
			Renderer[] rs = rock.GetComponentsInChildren<Renderer>();
			if (rs.Length == 0) return false;
			Bounds box = rs[0].bounds;
			foreach (Renderer r in rs) box.Encapsulate(r.bounds);
			float high = box.size.y, reach = Mathf.Min(box.extents.x, box.extents.z) * 0.8f;
			if (high < 0.5f || high > Biggest || reach < 0.2f) return false;
			// the wall under it: the ground all round, a little inside its edge
			// (a point over a dug tunnel's opening has no ground: with one such the rock was never looked at, and stayed stuck on the
			// wall over the mouth - The Whale Road's sea tunnel, 12-27)
			var ring = new List<Vector3>(8);
			float low = float.MaxValue, top = float.MinValue;
			for (int i = 0; i < 8; i++)
			{
				float a = i * Mathf.PI / 4f;
				RaycastHit h;
				if (!Land(new Vector3(box.center.x + Mathf.Cos(a) * reach, box.max.y + 30f, box.center.z + Mathf.Sin(a) * reach), Vector3.down, 120f, root, out h)) continue;
				ring.Add(h.point);
				low = Mathf.Min(low, h.point.y);
				top = Mathf.Max(top, h.point.y);
			}
			if (ring.Count < 5) return false;
			if (Mathf.Atan2(top - low, reach * 2f) * Mathf.Rad2Deg < Steep) return false;
			// something standing on it: it is a step or a seat
			foreach (Collider c in Physics.OverlapBox(new Vector3(box.center.x, box.max.y, box.center.z), new Vector3(box.extents.x * 0.7f, 0.25f, box.extents.z * 0.7f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
				if (!(c is TerrainCollider) && !c.transform.IsChildOf(rock) && c.transform.IsChildOf(root) && c.GetComponentInParent<BoulderRest>() == null) return false;
			Vector3 middle = Vector3.zero, normal = Vector3.zero;
			for (int i = 0; i < ring.Count; i++) middle += ring[i] / ring.Count;
			for (int i = 0; i < ring.Count; i++) normal += Vector3.Cross(ring[(i + 1) % ring.Count] - middle, ring[i] - middle);
			normal = normal.normalized;
			if (normal.y < 0f) normal = -normal;
			// how far it stands out from the wall: one that hardly does is a lump of the cliff's own
			float stands = Vector3.Dot(box.center - middle, normal) + box.extents.x * Mathf.Abs(normal.x) + box.extents.y * Mathf.Abs(normal.y) + box.extents.z * Mathf.Abs(normal.z);
			if (stands < Out) return false;
			// (12-25: taken away, not leaned into the wall: with a third, 62 % and 78 % of it inside it still looked like a stone
			// stuck on the cliff in every picture, its colour not the wall's)
			rock.gameObject.SetActive(false);
			return true;
		}

		/// <summary>The island's own ground on a line.</summary>
		static bool Land(Vector3 from, Vector3 dir, float far, Transform root, out RaycastHit hit)
		{
			hit = default(RaycastHit);
			bool found = false;
			foreach (RaycastHit h in Physics.RaycastAll(from, dir, far, ~0, QueryTriggerInteraction.Ignore))
			{
				if (!(h.collider is TerrainCollider) || !h.collider.transform.IsChildOf(root) || (found && h.distance >= hit.distance)) continue;
				hit = h;
				found = true;
			}
			return found;
		}
	}
}
