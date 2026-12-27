using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// Dev tests (12-27, item 487): things of an island that stand inside the rock hill its caves grow in the world
	/// (CaveMountain). Stormwing Isle's crashed plane had its tail, its torn wing and its blade in the den's hill: neither
	/// BuriedThings (zones, animals, chests) nor the ground checks (the hill isn't there in the editor) saw it.
	/// </summary>
	public static partial class DevTests
	{
		static readonly System.Text.RegularExpressions.Regex SwallowRocks = new System.Text.RegularExpressions.Regex("Boulder|Rock|Cliff|Stone|Rubble|Cave|Tree|Palm|Bush|Plant|Grass|Fern|Flower|Vine|Bamboo|Root|Coral|Pickup|Zone_|Creature_|Light|Decal|Pillar|Terrain");

		/// <summary>Each thing (what and where, world) with a fifth or more of its top under the hill's skin, or that skin over
		/// two fifths of its height: measured straight down on a 6 x 6 grid over it.</summary>
		static List<KeyValuePair<string, Vector3>> SwallowedThings(Transform root, CaveMountain m)
		{
			var list = new List<KeyValuePair<string, Vector3>>();
			if (root == null || m == null) return list;
			Physics.SyncTransforms();
			var shells = new List<Bounds>();
			var things = new List<Transform>();
			foreach (Transform t in root.GetComponentsInChildren<Transform>())
			{
				string name = t.name.Replace("(Clone)", "").Trim();
				var p = RaftProps.Get(name);
				if (p == null) continue;
				if (p.IsCave) { foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) shells.Add(r.bounds); continue; }
				if (!SwallowRocks.IsMatch(name)) things.Add(t);
			}
			foreach (Transform t in things)
			{
				var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)).ToList();
				if (rs.Count == 0) continue;
				Bounds b = rs[0].bounds;
				foreach (Renderer r in rs) b.Encapsulate(r.bounds);
				if (Mathf.Max(b.size.x, b.size.y, b.size.z) < 0.7f || b.size.x > 30f || b.size.z > 30f) continue;
				if (shells.Any(s => s.Contains(b.center))) continue; // (in the den itself)
				int own = 0, under = 0, deep = 0;
				for (int i = 0; i < 6; i++)
					for (int j = 0; j < 6; j++)
					{
						var from = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (i + 0.5f) / 6f), b.max.y + 40f, Mathf.Lerp(b.min.z, b.max.z, (j + 0.5f) / 6f));
						float top = float.NegativeInfinity, hill = float.NegativeInfinity, land = float.NegativeInfinity;
						foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 40f + b.size.y + 3f, ~0, QueryTriggerInteraction.Ignore))
						{
							if (h.collider.transform.IsChildOf(t)) top = Mathf.Max(top, h.point.y);
							else if (h.collider.name == CaveMountain.SkinName) hill = Mathf.Max(hill, h.point.y);
							else if (h.collider.gameObject.layer == IslandSpawner.TerrainLayer) land = Mathf.Max(land, h.point.y);
						}
						if (float.IsNegativeInfinity(top)) continue;
						own++;
						if (float.IsNegativeInfinity(hill) || hill < land + 0.25f) continue;
						if (hill > top + 0.1f) under++;
						else if (hill > b.min.y + 0.4f * b.size.y && b.size.y > 0.6f) deep++;
					}
				if (own == 0 || (under + deep) * 5 < own) continue;
				Vector3 at = t.position - root.position;
				list.Add(new KeyValuePair<string, Vector3>(t.name.Replace("(Clone)", "").Trim() + " at " + at.x.ToString("0") + " " + at.z.ToString("0") + " (y " + at.y.ToString("0.0") + "): "
					+ (100 * under / own) + " % of it under the hill" + (deep > 0 ? ", " + (100 * deep / own) + " % sunk in it" : ""), b.center));
			}
			return list;
		}
	}
}
