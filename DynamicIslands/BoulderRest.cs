using System.Text.RegularExpressions;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A small boulder scattered on a steep cliff goes away when its island comes up in a world (the saved island keeps it):
	/// Raft's own cliffs have no loose stones in them. Scattering puts a rock level with its middle on the ground: on a wall steeper than about
	/// 48 degrees half of it hung out in the air, as if glued on (a player's picture of Star Fort, 12-24; some 90 on 40 library
	/// islands). One that something stands on, one with settings of its own and the big ones that make up a cliff stay.
	/// </summary>
	public class BoulderRest : MonoBehaviour
	{
		static readonly Regex Small = new Regex(@"^(CaravanIsland_)?(SmallBoulder\d|SmallRock_\d)", RegexOptions.IgnoreCase);
		/// <summary>The slope (degrees) from which a boulder goes, how far out of the wall it must stand for it (m), and the highest that counts as small (m).</summary>
		const float Steep = 48f, Out = 0.3f, Biggest = 7f;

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
				if (b.gameObject.activeInHierarchy && Glued(b.transform, root.transform)) set++;
				Destroy(b);
			}
			if (set == 0) return;
			Physics.SyncTransforms();
			Debug.Log("[CUSTOM ISLANDS] " + set + " of " + rocks.Length + " small boulders on steep cliffs taken away");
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
			var ring = new Vector3[8];
			float low = float.MaxValue, top = float.MinValue;
			for (int i = 0; i < ring.Length; i++)
			{
				float a = i * Mathf.PI / 4f;
				RaycastHit h;
				if (!Land(new Vector3(box.center.x + Mathf.Cos(a) * reach, box.max.y + 30f, box.center.z + Mathf.Sin(a) * reach), Vector3.down, 120f, root, out h)) return false;
				ring[i] = h.point;
				low = Mathf.Min(low, h.point.y);
				top = Mathf.Max(top, h.point.y);
			}
			if (Mathf.Atan2(top - low, reach * 2f) * Mathf.Rad2Deg < Steep) return false;
			// something standing on it: it is a step or a seat
			foreach (Collider c in Physics.OverlapBox(new Vector3(box.center.x, box.max.y, box.center.z), new Vector3(box.extents.x * 0.7f, 0.25f, box.extents.z * 0.7f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
				if (!(c is TerrainCollider) && !c.transform.IsChildOf(rock) && c.transform.IsChildOf(root) && c.GetComponentInParent<BoulderRest>() == null) return false;
			Vector3 middle = Vector3.zero, normal = Vector3.zero;
			for (int i = 0; i < ring.Length; i++) middle += ring[i] / ring.Length;
			for (int i = 0; i < ring.Length; i++) normal += Vector3.Cross(ring[(i + 1) % ring.Length] - middle, ring[i] - middle);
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
