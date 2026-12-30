using RaftModLoader;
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
		[ConsoleCommand(name: "CIObjectSheets", docs: "Dev, editor: pictures of the objects named in Mods\\DynamicIslands\\recipes\\objsheet_in.txt (one a line), each as it is modelled, or with 'own' in the turn Raft gives it (as a recipe places it without tilt=), 10 x 6 a sheet: objsheet_<n>.jpg, and objsheet_out.txt with the turn each has in Raft's own scene (which one lies on its side or upside down as it comes - Raft's office table, 12-27)")]
		public static void ObjectSheetsCommand(string[] args) { StartTest(ObjectSheets(args != null && args.Length > 0 && args[0] == "own")); }

		static IEnumerator ObjectSheets(bool own)
		{
			const int W = 10, H = 6, S = 128;
			yield return PlaceableCatalog.EnsureBuilt();
			yield return PlaceableCatalog.EnsureIndex();
			List<string> names = System.IO.File.ReadAllLines(System.IO.Path.Combine(RecipeFolder, "objsheet_in.txt")).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
			var lines = new List<string>(); int missing = 0;
			for (int first = 0; first < names.Count; first += W * H)
			{
				List<string> part = names.Skip(first).Take(W * H).ToList();
				yield return PlaceableCatalog.EnsureLoaded(part);
				var sheet = new Texture2D(W * S, H * S, TextureFormat.RGB24, false);
				for (int i = 0; i < part.Count; i++)
				{
					GameObject proto = PlaceableCatalog.Get(part[i]);
					bool ok = proto != null && ObjectThumbnails.DrawTo(part[i], sheet, i % W * S, (H - 1 - i / W) * S, !own);
					if (!ok) missing++;
					Vector3 e = proto != null ? proto.transform.localEulerAngles : Vector3.zero;
					lines.Add((first + i) + "\t" + part[i] + "\t" + (ok ? e.x.ToString("F0") + "," + e.y.ToString("F0") + "," + e.z.ToString("F0") : "missing"));
					if (i % 6 == 5) yield return null;
				}
				sheet.Apply(false);
				System.IO.File.WriteAllBytes(System.IO.Path.Combine(RecipeFolder, "objsheet_" + (first / (W * H)) + ".jpg"), sheet.EncodeToJPG(90));
				UnityEngine.Object.Destroy(sheet);
				System.IO.File.WriteAllLines(System.IO.Path.Combine(RecipeFolder, "objsheet_out.txt"), lines.ToArray());
			}
			Log("PASS: object sheets: " + names.Count + " objects, " + missing + " missing");
		}

		/// <summary>
		/// The play step "roompics &lt;picture name&gt;" (12-27, item 505: Cistern Hall's office had the basin's rim 1.6 m up through
		/// its floor): a picture from inside every room - a big floor (RT_Floor) with another one a storey over it - that the
		/// ground comes up into, from its freest corner to where the ground is highest.
		/// </summary>
		static IEnumerator RoomPics(string prefix, Action<int, int> done)
		{
			Transform root = playEntry.Root.transform;
			List<List<Plate>> houses = RoomPlates(root.GetComponentsInChildren<Transform>(false).Where(t => (t.name.StartsWith("RT_") || t.name.StartsWith("Block_")) && t.parent.name != t.name).Select(t => new KeyValuePair<string, Transform>(t.name, t)));
			TerrainCollider[] land = root.GetComponentsInChildren<TerrainCollider>();
			int rooms = houses.Count, n = 0;
			foreach (List<Plate> house in houses)
			{
				var pts = new List<KeyValuePair<Vector3, float>>();
				foreach (Vector3 p in house.SelectMany(f => f.Spots()))
				{
					float up = 0f;
					foreach (TerrainCollider c in land) { RaycastHit h; if (c.Raycast(new Ray(p + Vector3.up * 2.85f, Vector3.down), out h, 2.85f)) up = Mathf.Max(up, h.point.y - p.y); }
					pts.Add(new KeyValuePair<Vector3, float>(p, up));
				}
				int over = pts.Count(p => p.Value > 0.1f);
				if (over < 4) continue;
				n++;
				KeyValuePair<Vector3, float> top = pts.OrderByDescending(p => p.Value).First();
				KeyValuePair<Vector3, float> eye = pts.OrderByDescending(p => (p.Key - top.Key).magnitude - p.Value * 4f).First();
				Vector3 at = Quaternion.Inverse(root.rotation) * (house[0].T.position - playEntry.Position);
				string file = prefix + "_" + n;
				Log("  roompics " + file + " floor at " + at.x.ToString("F1") + " " + at.z.ToString("F1") + " h=" + at.y.ToString("F1") + ": ground over " + 100 * over / pts.Count + "% of it, up to " + top.Value.ToString("F2") + " m" + (house[0].X1 - house[0].X0 < 2f ? " (wood)" : ""));
				yield return PlayPicture(file, eye.Key + Vector3.up * Mathf.Min(house[0].X1 - house[0].X0 < 2f ? 1.9f : 2.4f, eye.Value + 1.65f), top.Key + Vector3.up * Mathf.Min(1.4f, top.Value * 0.6f), 8f);
			}
			done(rooms, n);
		}

		/// <summary>
		/// The play step "sunk [share=0.35]" (12-30, item 636: The Rootcore's hall has a floor of its own over the ground, and a
		/// sign and three campfires stood on the ground under it): every object of the play's island, shown or hidden, that a
		/// floor, a cave's floor or the ground covers from above. One in a tunnel or under a table has something to see over it
		/// (a ray up from its middle meets that), one in the ground has not: a floor is solid from above only.
		/// </summary>
		static void Sunk(float share)
		{
			Transform root = playEntry.Root.transform;
			int n = 0, sunk = 0;
			Physics.SyncTransforms();
			foreach (Transform box in root.Cast<Transform>().Where(t => t.name == "Objects"))
				foreach (Transform o in box)
				{
					Vector3 lo = Vector3.one * 1e6f, hi = -lo;
					foreach (MeshFilter f in o.GetComponentsInChildren<MeshFilter>(true))
					{
						if (f.sharedMesh == null || f.GetComponent<MeshRenderer>() == null) continue;
						Bounds m = f.sharedMesh.bounds;
						for (int i = 0; i < 8; i++)
						{
							Vector3 c = f.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
							lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c);
						}
					}
					Vector3 size = hi - lo, mid = (lo + hi) * 0.5f;
					if (size.x < 0f || size.y > 3.2f || size.x > 5f || size.z > 5f) continue;
					n++;
					int over = 0; float deep = 0f; string by = "";
					for (int k = 0; k < 5; k++)
					{
						Vector3 at = mid + new Vector3(k == 1 ? size.x * 0.3f : k == 2 ? -size.x * 0.3f : 0f, 0f, k == 3 ? size.z * 0.3f : k == 4 ? -size.z * 0.3f : 0f);
						RaycastHit top = Physics.RaycastAll(new Vector3(at.x, hi.y + 3f, at.z), Vector3.down, 3f + size.y, ~0, QueryTriggerInteraction.Ignore)
							.Where(h => h.collider.transform.IsChildOf(root) && !h.collider.transform.IsChildOf(o) && h.normal.y > 0.3f && h.point.y > lo.y + size.y * share)
							.OrderBy(h => h.point.y).FirstOrDefault();
						if (top.collider == null) continue;
						if (top.point.y > at.y && Physics.RaycastAll(at, Vector3.up, top.point.y - at.y - 0.02f, ~0, QueryTriggerInteraction.Ignore).Any(h => h.collider.transform.IsChildOf(root) && !h.collider.transform.IsChildOf(o))) continue;
						over++; deep = Mathf.Max(deep, top.point.y - lo.y);
						Transform t = top.collider.transform; while (t.parent != null && t.parent != box && t.parent != root) t = t.parent;
						by = t.name;
					}
					if (over < 3) continue;
					sunk++;
					IslandObjectRef set = o.GetComponent<IslandObjectRef>();
					Vector3 p = Quaternion.Inverse(root.rotation) * (mid - playEntry.Position);
					Log("  SUNK " + playEntry.Root.name.Replace("CustomIsland_", "") + ": " + o.name + " " + (set == null || string.IsNullOrEmpty(set.Name) ? "-" : set.Name) + (o.gameObject.activeInHierarchy ? "" : " (hidden)") + " at " + p.x.ToString("F1") + " " + p.z.ToString("F1") + " h=" + p.y.ToString("F1") + ": " + deep.ToString("F2") + " of " + size.y.ToString("F2") + " m under " + by + " (" + over + " of 5)");
				}
			Log("sunk: " + n + " objects of " + playEntry.Root.name.Replace("CustomIsland_", "") + ", " + sunk + " under a floor or the ground");
		}

		static IEnumerator ObjPics(string what, string prefix, float minScale, Action<int, int> done)
		{
			int n = 0, loose = 0;
			Transform root = playEntry.Root.transform;
			// (by the object's own name in the world: only a thing with settings has an IslandObjectRef - a plain table has none)
			string name2 = what.Replace('_', ' ');
			Func<Transform, bool> named = t => string.Equals(t.name, what, StringComparison.OrdinalIgnoreCase) || string.Equals(t.name.Replace('_', ' '), name2, StringComparison.OrdinalIgnoreCase);
			List<Transform> all = root.GetComponentsInChildren<Transform>(true).Where(t => named(t) && !named(t.parent) && t.lossyScale.y >= minScale).ToList();
			foreach (Transform o in all)
			{
				IslandObjectRef set = o.GetComponent<IslandObjectRef>();
				string label = set == null || string.IsNullOrEmpty(set.Name) ? "-" : set.Name;
				List<Renderer> rs = o.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
				if (rs.Count == 0) { Log("  objpics " + label + ": not shown now"); continue; }
				Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds);
				// (what touches it: anything solid of the island within 12 cm of the box round it)
				Collider[] near = Physics.OverlapBox(b.center, b.extents + Vector3.one * 0.12f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Where(c => !c.transform.IsChildOf(o) && c.transform.IsChildOf(root)).ToArray();
				float down = -1f;
				foreach (RaycastHit h in Physics.RaycastAll(b.center, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
					if (!h.collider.transform.IsChildOf(o)) { down = b.min.y - h.point.y; break; }
				// (the camera: its front first, then round it and higher up, from just over it to where nothing stands between; a
				// thing turned on end - an office table - has no front: its own up is taken)
				Vector3 front = Vector3.ProjectOnPlane(-o.forward, Vector3.up);
				if (front.magnitude < 0.5f) front = Vector3.ProjectOnPlane(o.up, Vector3.up);
				front = front.magnitude < 0.1f ? Vector3.forward : front.normalized;
				Vector3 from = b.center + Vector3.up * (b.extents.y + 0.12f), cam = from; float best = -1f;
				for (int i = 0; i < 24 && best < 2.6f; i++)
				{
					int k = i % 12;
					Vector3 dir = (Quaternion.Euler(0f, (k + 1) / 2 * (k % 2 == 0 ? -30 : 30), 0f) * front + Vector3.up * (i < 12 ? 0.35f : 0.9f)).normalized;
					float free = 3f;
					foreach (RaycastHit h in Physics.RaycastAll(from, dir, 3f, ~0, QueryTriggerInteraction.Ignore))
						if (!h.collider.transform.IsChildOf(o)) free = Mathf.Min(free, h.distance - 0.3f);
					if (free > best + 0.3f) { best = free; cam = from + dir * free; }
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
