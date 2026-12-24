using System.Text.RegularExpressions;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A small boulder scattered on a steep cliff is set into the rock when its island comes up in a world. Scattering puts a
	/// rock's middle on the ground: on a wall steeper than about 50 degrees half of it hung out in the air, as if glued on
	/// (a player's picture of Star Fort, 12-24; some 90 on 40 library islands). It goes in along the wall's own slope until a
	/// little more than half of it is in the rock, as Raft's own cliffs hold their boulders. One that something stands on or
	/// touches, one with settings of its own and the big ones that make up a cliff stay where they are.
	/// </summary>
	public class BoulderRest : MonoBehaviour
	{
		static readonly Regex Small = new Regex(@"^(CaravanIsland_)?(SmallBoulder\d|SmallRock_\d)", RegexOptions.IgnoreCase);
		/// <summary>Ground flatter than this (its normal's height) holds a boulder; the air under its outer side that is let be (m).</summary>
		const float Steep = 0.64f, Air = 0.7f, Biggest = 7f;

		public static void Mark(GameObject go, IslandObject o)
		{
			if (o == null || !Small.IsMatch(o.Name ?? "") || (o.Props != null && o.Props.Count > 0)) return;
			go.AddComponent<BoulderRest>();
		}

		public static void OnIslandReady(GameObject root)
		{
			BoulderRest[] rocks = root.GetComponentsInChildren<BoulderRest>(true);
			if (rocks.Length == 0) return;
			Physics.SyncTransforms();
			int set = 0;
			foreach (BoulderRest b in rocks)
			{
				if (b.gameObject.activeInHierarchy && SetIn(b.transform, root.transform)) set++;
				Destroy(b);
			}
			if (set == 0) return;
			Physics.SyncTransforms();
			Debug.Log("[CUSTOM ISLANDS] " + set + " of " + rocks.Length + " small boulders on steep cliffs set into the rock");
		}

		static bool SetIn(Transform rock, Transform root)
		{
			Renderer[] rs = rock.GetComponentsInChildren<Renderer>();
			if (rs.Length == 0) return false;
			Bounds box = rs[0].bounds;
			foreach (Renderer r in rs) box.Encapsulate(r.bounds);
			float size = (box.extents.x + box.extents.y + box.extents.z) / 3f;
			if (size < 0.4f || box.size.y > Biggest) return false;
			RaycastHit at;
			if (!Land(new Vector3(box.center.x, box.max.y + 30f, box.center.z), Vector3.down, 90f, root, out at) || at.normal.y > Steep) return false;
			// the wall as the rock meets it: straight in from outside
			Vector3 outward = at.normal;
			RaycastHit wall;
			if (!Land(box.center + outward * (size * 2.5f), -outward, size * 6f, root, out wall)) return false;
			if (wall.normal.y > Steep) return false;
			// air under its outer side
			Vector3 flat = new Vector3(wall.normal.x, 0f, wall.normal.z).normalized;
			RaycastHit below;
			Vector3 lip = new Vector3(box.center.x, box.center.y, box.center.z) + flat * (size * 0.6f);
			if (Land(lip, Vector3.down, 60f, root, out below) && box.min.y - below.point.y < Air) return false;
			// something on it or against it: it may be a step or a seat
			foreach (Collider c in Physics.OverlapBox(box.center, box.extents + Vector3.one * 0.25f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
			{
				if (c is TerrainCollider || c.transform.IsChildOf(rock) || !c.transform.IsChildOf(root)) continue;
				if (c.GetComponentInParent<BoulderRest>() != null) continue;
				return false;
			}
			Vector3 middle = wall.point - wall.normal * (size * 0.15f);
			// (only ever into the wall: one that is in it deeper already stays)
			Vector3 move = middle - box.center;
			if (Vector3.Dot(move, wall.normal) > 0f) return false;
			rock.position += move;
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
