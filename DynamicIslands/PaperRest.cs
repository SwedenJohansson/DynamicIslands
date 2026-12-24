using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A note's sheet of paper that stands on its edge is laid down on what it stands on, once its island is up in a world.
	/// Raft's own copy of the paper hangs on a wall, and until 3.6.6 the editor put every paper down at that turn: on tables
	/// and boxes it stood upright, half sunk into them (757 on the library islands, 12-24). A paper with nothing under its
	/// edge - hung on a wall or a board - stays as it is, and so does one that moves (beh.move) or was turned by its builder.
	/// A sheet lying flat on the island's ground is laid on the ground's own slope, a finger's breadth clear of it: ground heights
	/// are kept in 9 mm steps, so on sand a sheet lay level with it or under it (78 on the library islands, some 5-30 cm deep in
	/// a slope, 12-24).
	/// </summary>
	public class PaperRest : MonoBehaviour
	{
		/// <summary>A flat sheet this far under the ground (m) is lifted onto it - deeper it is taken for buried - and one less than this far over it laid on its slope.</summary>
		const float Sunk = 0.35f, Level = 0.02f, Clear = 0.01f;
		bool flat;

		/// <summary>Marks a paper to look at when the island is up (its table may be spawned after it).</summary>
		public static void Mark(GameObject go, IslandObject o)
		{
			if (o == null || !PlacementOptions.IsPaper(o.Name)) return;
			if (o.Props != null && (o.Props.ContainsKey(BehaviourProps.Move) || o.Props.ContainsKey(BehaviourProps.Spin) || o.Props.ContainsKey(BehaviourProps.Bob))) return;
			if (OnEdge(go.transform)) go.AddComponent<PaperRest>();
			else if (go.transform.up.y > 0.87f) go.AddComponent<PaperRest>().flat = true;
		}

		/// <summary>The sheet stands straight up on its short side, as Raft's copy hangs.</summary>
		public static bool OnEdge(Transform t) { return Mathf.Abs(Vector3.Dot(t.forward, Vector3.up)) > 0.98f; }

		public static void OnIslandReady(GameObject root)
		{
			PaperRest[] papers = root.GetComponentsInChildren<PaperRest>(true);
			if (papers.Length == 0) return;
			Physics.SyncTransforms();
			int laid = 0, onGround = 0, edge = 0;
			foreach (PaperRest p in papers)
			{
				Vector3 at, normal;
				if (p.flat)
				{
					if (LayOnGround(p.transform, root.transform)) onGround++;
					Destroy(p);
					continue;
				}
				edge++;
				if (Under(p.transform, root.transform, out at, out normal))
				{
					p.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, p.transform.eulerAngles.y, 0f);
					p.transform.position = at + normal * 0.004f;
					laid++;
				}
				Destroy(p);
			}
			if (laid > 0) Debug.Log("[CUSTOM ISLANDS] " + laid + " of " + edge + " papers standing on their edge laid down");
			if (onGround > 0) Debug.Log("[CUSTOM ISLANDS] " + onGround + " papers on the ground laid clear of it");
		}

		/// <summary>A flat sheet level with the island's ground or a little under it: laid on its slope, no corner in it. Not one with
		/// something else over that ground there (a floor, a table).</summary>
		static bool LayOnGround(Transform paper, Transform root)
		{
			TerrainCollider land = null; float first = float.MaxValue; Vector3 at = paper.position, normal = Vector3.up;
			foreach (RaycastHit h in Physics.RaycastAll(paper.position + Vector3.up * (Sunk + 0.01f), Vector3.down, Sunk + 0.01f + Level, ~0, QueryTriggerInteraction.Ignore))
			{
				if (h.distance >= first || h.collider.transform.IsChildOf(paper) || !h.collider.transform.IsChildOf(root)) continue;
				first = h.distance; land = h.collider as TerrainCollider; at = h.point; normal = h.normal;
			}
			if (land == null || normal.y < 0.7f) return false;
			Quaternion turn = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, paper.eulerAngles.y, 0f);
			Renderer r = paper.GetComponentInChildren<Renderer>(true);
			float half = r != null ? Mathf.Clamp(Mathf.Max(r.bounds.extents.x, r.bounds.extents.z) * 0.8f, 0.08f, 0.5f) : 0.18f, up = 0f;
			for (int i = 0; i < 4; i++)
			{
				Vector3 corner = at + turn * new Vector3(i < 2 ? half : -half, 0f, i % 2 == 0 ? half : -half);
				RaycastHit g;
				if (land.Raycast(new Ray(corner + Vector3.up * 0.3f, Vector3.down), out g, 0.3f)) up = Mathf.Max(up, g.point.y - corner.y);
			}
			paper.rotation = turn;
			paper.position = at + normal * Clear + Vector3.up * Mathf.Min(up, 0.06f);
			return true;
		}

		/// <summary>The top of what the sheet's lower edge touches or is sunk into: from its upper edge down to a hand under its lower one.</summary>
		static bool Under(Transform paper, Transform root, out Vector3 at, out Vector3 normal)
		{
			at = paper.position; normal = Vector3.up;
			Renderer r = paper.GetComponentInChildren<Renderer>(true);
			float half = r != null ? Mathf.Clamp(r.bounds.extents.y, 0.1f, 0.6f) : 0.18f;
			float best = float.MaxValue;
			foreach (RaycastHit h in Physics.RaycastAll(paper.position + Vector3.up * half, Vector3.down, half * 2f + 0.08f, ~0, QueryTriggerInteraction.Ignore))
			{
				if (h.distance >= best || h.normal.y < 0.7f || h.collider.transform.IsChildOf(paper) || !h.collider.transform.IsChildOf(root)
					|| h.collider.name == IslandSpawner.DeckName) continue; // (a foundation's walking deck is unseen, 0.22 m over its planks)
				best = h.distance; at = h.point; normal = h.normal;
			}
			return best < float.MaxValue;
		}
	}
}
