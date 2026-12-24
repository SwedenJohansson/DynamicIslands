using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Small things that lie under the floor of Raft's bear cave are lifted onto it, once their island is up in a world.
	/// The cave rock (BalboaCave_Bear) brings its own earth floor, 0.3 to 1 m over the ground it stands on and uneven: what was
	/// put down at one height, or dropped from just under that floor, ended up beneath it - on the library islands 15 notes nobody
	/// could see or read and 116 lamps sunk to half (measured 12-24). Only notes, lamps, chests and crates; what was buried or
	/// moves on purpose stays.
	/// </summary>
	public class CaveRest : MonoBehaviour
	{
		const string Cave = "BalboaCave_Bear";
		bool cave;

		public static void Mark(GameObject go, IslandObject o)
		{
			if (o == null || o.Name == null) return;
			if (o.Name == Cave) { go.AddComponent<CaveRest>().cave = true; return; }
			if (!Small(o.Name)) return;
			if (o.Props != null && (o.Props.ContainsKey(BehaviourProps.Move) || o.Props.ContainsKey(BehaviourProps.Spin) || o.Props.ContainsKey(BehaviourProps.Bob))) return;
			go.AddComponent<CaveRest>();
		}

		static bool Small(string n)
		{
			return n.StartsWith("Note_Paper", System.StringComparison.Ordinal) || n.StartsWith("Note_Book", System.StringComparison.Ordinal)
				|| n.StartsWith("Placeable_Lantern", System.StringComparison.Ordinal) || n.StartsWith("Loot_C", System.StringComparison.Ordinal)
				|| n.StartsWith("Crate_", System.StringComparison.Ordinal);
		}

		public static void OnIslandReady(GameObject root)
		{
			CaveRest[] all = root.GetComponentsInChildren<CaveRest>(true);
			if (all.Length == 0) return;
			CaveRest[] caves = all.Where(c => c.cave).ToArray();
			if (caves.Length > 0)
			{
				Physics.SyncTransforms();
				int lifted = 0;
				foreach (CaveRest thing in all.Where(c => !c.cave))
				{
					float up = 0f;
					foreach (CaveRest c in caves) up = Mathf.Max(up, UnderFloor(thing.gameObject, c.transform));
					if (up <= 0f) continue;
					thing.transform.position += Vector3.up * up;
					lifted++;
				}
				if (lifted > 0) Debug.Log("[CUSTOM ISLANDS] " + lifted + " things under a bear cave's floor lifted onto it");
			}
			foreach (CaveRest c in all) Destroy(c);
		}

		/// <summary>How far a thing's bottom lies under the cave's floor (0: on it, over it, or not in this cave).</summary>
		static float UnderFloor(GameObject go, Transform cave)
		{
			Vector3 d = go.transform.position - cave.position;
			float size = Mathf.Max(0.1f, cave.lossyScale.x / 3.01f);
			if (new Vector2(d.x, d.z).magnitude > 14f * size || Mathf.Abs(d.y) > 8f * size) return 0f;
			Renderer[] rs = PlacementOptions.ShapeRenderers(go);
			if (rs.Length == 0) return 0f;
			Bounds b = rs[0].bounds;
			foreach (Renderer r in rs) b.Encapsulate(r.bounds);
			// (from 1.2 m over its bottom: over the floor wherever a thing was found under it, under the roof)
			float floor = float.MinValue;
			foreach (RaycastHit h in Physics.RaycastAll(new Vector3(b.center.x, b.min.y + 1.2f, b.center.z), Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore))
				if (h.normal.y > 0.5f && h.point.y > floor && h.collider.transform.IsChildOf(cave)) floor = h.point.y;
			float under = floor - b.min.y;
			return under > 0.05f ? under : 0f;
		}
	}
}
