using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// The play step "objpics &lt;object&gt; &lt;picture name&gt; [scale=min]" (12-27, items 494/495: 89 levers changed on 53 islands):
	/// a picture of every object of that kind on the play's island, from the side it can be seen from, and what it stands on.
	/// An object with nothing within 12 cm of it hangs in the air: the play fails.
	/// </summary>
	public static partial class DevTests
	{
		static IEnumerator ObjPics(string what, string prefix, float minScale, Action<int, int> done)
		{
			int n = 0, loose = 0;
			Transform root = playEntry.Root.transform;
			// (by the object's own name in the world: only a thing with settings has an IslandObjectRef - a plain table has none)
			string name2 = what.Replace('_', ' ');
			Func<Transform, bool> named = t => string.Equals(t.name, what, StringComparison.OrdinalIgnoreCase) || string.Equals(t.name, name2, StringComparison.OrdinalIgnoreCase);
			List<Transform> all = root.GetComponentsInChildren<Transform>(true).Where(t => named(t) && !named(t.parent) && t.lossyScale.y >= minScale).ToList();
			foreach (Transform o in all)
			{
				IslandObjectRef set = o.GetComponent<IslandObjectRef>();
				string label = set == null || string.IsNullOrEmpty(set.Name) ? "-" : set.Name;
				List<Renderer> rs = o.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
				if (rs.Count == 0) { Log("  objpics " + label + ": not shown now"); continue; }
				Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds);
				// (what touches it: anything solid of the island within 12 cm of the box round it)
				Collider[] near = Physics.OverlapBox(b.center, b.extents + Vector3.one * 0.12f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Where(c => !c.transform.IsChildOf(o.transform) && c.transform.IsChildOf(root)).ToArray();
				float down = -1f;
				foreach (RaycastHit h in Physics.RaycastAll(b.center, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
					if (!h.collider.transform.IsChildOf(o.transform)) { down = b.min.y - h.point.y; break; }
				// (the camera: its front first, then round it, where nothing stands between)
				Vector3 cam = b.center; float best = -1f;
				for (int i = 0; i < 8; i++)
				{
					int turn = i == 0 ? 0 : (i + 1) / 2 * (i % 2 == 0 ? -45 : 45);
					Vector3 dir = Quaternion.Euler(0f, turn, 0f) * Vector3.ProjectOnPlane(-o.transform.forward, Vector3.up).normalized + Vector3.up * 0.25f;
					float free = 3f;
					foreach (RaycastHit h in Physics.RaycastAll(b.center, dir.normalized, 3f, ~0, QueryTriggerInteraction.Ignore))
						if (!h.collider.transform.IsChildOf(o.transform) && h.distance > 0.3f) free = Mathf.Min(free, h.distance - 0.3f);
					if (free > best + 0.4f) { best = free; cam = b.center + dir.normalized * free; }
				}
				n++;
				Vector3 at = Quaternion.Inverse(root.rotation) * (b.center - playEntry.Position);
				bool hangs = near.Length == 0;
				if (hangs) loose++;
				string file = prefix + "_" + n;
				Log("  objpics " + file + " " + label + " at " + at.x.ToString("F1") + " " + at.z.ToString("F1") + " h=" + at.y.ToString("F1") + ": " + b.size.x.ToString("F2") + " x " + b.size.y.ToString("F2") + " x " + b.size.z.ToString("F2") + " m, below it " + (down < -0.5f ? "nothing" : down.ToString("F2") + " m") + ", touched by " + (hangs ? "NOTHING: it hangs in the air" : string.Join(", ", near.Select(c => { Transform t = c.transform; while (t.parent != null && t.parent != root) t = t.parent; return t.name; }).Distinct().Take(8).ToArray())));
				yield return PlayPicture(file, cam, b.center, 8f);
			}
			done(n, loose);
		}
	}
}
