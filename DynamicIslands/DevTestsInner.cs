using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// The play step "innerpics &lt;picture name&gt; [bare]" (12-27, item 513, the user on an empty room: "always have some kind of
	/// interior in houses, rooms and buildings"): finds every room of the play's island - a floor with a roof over it and
	/// walls round it, of any kind of piece - by rays, and lists what stands in it: Mods\DynamicIslands\recipes\rooms_&lt;name&gt;.txt.
	/// A picture of each (bare: only of those with little in them).
	/// </summary>
	public static partial class DevTests
	{
		class InnerRoom
		{
			public List<Vector3> Spots = new List<Vector3>();
			public float Height = 99f;
			public readonly Dictionary<Transform, float> Things = new Dictionary<Transform, float>();
			public float Area { get { return Spots.Count * InnerStep * InnerStep; } }
			public float Filled { get { return Things.Values.Sum() / Mathf.Max(1f, Area); } }
			public bool Bare { get { return Things.Count < 4 || Filled < 0.1f; } }
		}

		const float InnerStep = 0.75f;
		static readonly Regex InnerNoRoof = new Regex("Cave|Boulder|Rock|Cliff|Tree|Palm|Den|Tunnel|Mouth|Umbrella|Sunshade|Bush|Coral|Net", RegexOptions.IgnoreCase);
		static readonly Regex InnerNoThing = new Regex("^(Zone_|RT_(Floor|Wall|Fence|Pillar|Stair|Railing|Roof)|Block_|Creature_|Note_Paper|Story_Light|Particle|Loot_Mush|Pickup_Coin)|Wall|Door|Window|Ladder");

		static Transform InnerTop(Transform t, Transform root) { while (t != null && t.parent != root && t.parent != null) t = t.parent; return t; }

		/// <summary>Every island of a play (12-27, Riverfork Delta's shed: the foot of a cave's hill stood 1 m high in its corner, only in a
		/// world): the rooms whose floor the hill over a cave (CaveSkin) or the ground comes up through. Told in the log and kept in
		/// recipes\groundinrooms.txt.</summary>
		static void GroundInRooms(string island)
		{
			Transform root = playEntry.Root.transform, holder = root.Find("Objects") ?? root;
			CultureInfo ci = CultureInfo.InvariantCulture;
			var found = new List<KeyValuePair<Vector3, string>>();
			foreach (Transform f in holder.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy && (t.name.StartsWith("Block_Floor") || t.name.StartsWith("RT_Floor")) && t.up.y > 0.99f).ToList())
			{
				Collider[] own = f.GetComponentsInChildren<Collider>(false).Where(c => c.enabled && !c.isTrigger).ToArray();
				if (own.Length == 0) continue;
				Bounds b = own[0].bounds; foreach (Collider c in own) b.Encapsulate(c.bounds);
				int nx = Mathf.Max(2, Mathf.RoundToInt(b.size.x / 0.75f)), nz = Mathf.Max(2, Mathf.RoundToInt(b.size.z / 0.75f));
				float most = 0f; string what = null; Vector3 at = Vector3.zero;
				for (int i = 0; i < nx * nz; i++)
				{
					var p = new Vector3(b.min.x + b.size.x * (i % nx + 0.5f) / nx, b.max.y, b.min.z + b.size.z * (i / nx + 0.5f) / nz);
					// (a room: a building's piece over it within 5 m, and the spot on this floor)
					bool roof = false;
					foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 1.7f, Vector3.up, 3.5f, ~0, QueryTriggerInteraction.Ignore))
						if (h.collider.transform.IsChildOf(holder) && Regex.IsMatch((InnerTop(h.collider.transform, holder) ?? root).name, "^(Block_(Roof|Floor)|RT_Floor)")) roof = true;
					if (!roof) continue;
					foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 1.7f, Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore))
					{
						if (!h.collider.transform.IsChildOf(root)) continue;
						bool land = h.collider is TerrainCollider, skin = h.collider.name == "CaveSkin";
						if ((land || skin) && h.point.y - p.y > most) { most = h.point.y - p.y; what = land ? "ground" : "a cave's hill"; at = h.point; }
					}
				}
				if (what != null) found.Add(new KeyValuePair<Vector3, string>(Quaternion.Inverse(root.rotation) * (at - playEntry.Position), what + " " + most.ToString("F2", ci) + " m over " + f.name));
			}
			if (found.Count == 0) return;
			var lines = found.OrderBy(q => q.Value).Select(q => string.Format(ci, "{0}\t{1:F1} {2:F1} h={3:F2}\t{4}", island, q.Key.x, q.Key.z, q.Key.y, q.Value)).ToArray();
			Log("  WARNING: ground in rooms: " + found.Count + " floor pieces: " + string.Join(" | ", lines.Take(6).Select(l => l.Substring(island.Length + 1).Replace('\t', ' ')).ToArray()));
			System.IO.File.AppendAllText(System.IO.Path.Combine(RecipeFolder, "groundinrooms.txt"), string.Join("\n", lines) + "\n");
		}

		static IEnumerator InnerPics(string prefix, bool onlyBare, Action<int, int> done)
		{
			Transform root = playEntry.Root.transform;
			// (the island's objects lie under one child of it)
			Transform holder = root.Find("Objects") ?? root;
			Renderer[] all = root.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
			var box = new Bounds(root.position, Vector3.one);
			foreach (Collider c in root.GetComponentsInChildren<Collider>(false)) if (c.enabled && !c.isTrigger && !(c is TerrainCollider)) box.Encapsulate(c.bounds);
			int nx = Mathf.CeilToInt(box.size.x / InnerStep) + 1, nz = Mathf.CeilToInt(box.size.z / InnerStep) + 1;
			Func<Vector3, Vector3, float, RaycastHit?> hit = (from, dir, far) =>
			{
				RaycastHit best = default(RaycastHit); bool any = false;
				foreach (RaycastHit h in Physics.RaycastAll(from, dir, far, ~0, QueryTriggerInteraction.Ignore))
					if (h.collider.transform.IsChildOf(root) && (!any || h.distance < best.distance)) { best = h; any = true; }
				return any ? (RaycastHit?)best : null;
			};
			// (every column of the island: its floors with a roof 1.9-9 m over them and walls on nearly all sides)
			var cells = new Dictionary<int, List<KeyValuePair<Vector3, float>>>();
			var roofOf = new Dictionary<Collider, bool>();
			float slice = Time.realtimeSinceStartup;
			for (int i = 0; i < nx * nz; i++)
			{
				var from = new Vector3(box.min.x + i % nx * InnerStep, box.max.y + 1f, box.min.z + i / nx * InnerStep);
				float last = float.MaxValue;
				for (int k = 0; k < 24 && from.y > box.min.y; k++)
				{
					RaycastHit? f = hit(from, Vector3.down, from.y - box.min.y);
					if (!f.HasValue) break;
					Vector3 p = f.Value.point;
					// (nobody dives below 40 m: a sunken tower's foundations)
					if (p.y - playEntry.Position.y < -40f) break;
					from.y = p.y - 0.06f;
					// (a slab's own layers count once: the top one)
					if (k == 0 || f.Value.normal.y < 0.8f || last - p.y < 0.5f) continue;
					RaycastHit? r = hit(p + Vector3.up * 0.3f, Vector3.up, 9f);
					if (!r.HasValue || r.Value.distance < 1.6f || r.Value.collider is TerrainCollider) continue;
					bool roof;
					if (!roofOf.TryGetValue(r.Value.collider, out roof)) roofOf[r.Value.collider] = roof = r.Value.collider.transform.IsChildOf(holder) && !InnerNoRoof.IsMatch(InnerTop(r.Value.collider.transform, holder).name);
					if (!roof) continue;
					int walls = 0;
					for (int a = 0; a < 12; a++) if (hit(p + Vector3.up * 1.3f, Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward, 14f).HasValue) walls++;
					if (walls < 9) continue;
					last = p.y;
					List<KeyValuePair<Vector3, float>> l;
					if (!cells.TryGetValue(i, out l)) cells[i] = l = new List<KeyValuePair<Vector3, float>>();
					l.Add(new KeyValuePair<Vector3, float>(p, r.Value.distance + 0.3f));
				}
				if (Time.realtimeSinceStartup - slice > 0.12f) { yield return null; slice = Time.realtimeSinceStartup; }
			}
			// (cells next to each other with no wall between them: a room)
			var rooms = new List<InnerRoom>();
			var taken = new Dictionary<KeyValuePair<int, int>, InnerRoom>();
			foreach (int start in cells.Keys.ToList())
				for (int s = 0; s < cells[start].Count; s++)
				{
					var first = new KeyValuePair<int, int>(start, s);
					if (taken.ContainsKey(first)) continue;
					var room = new InnerRoom();
					var open = new Queue<KeyValuePair<int, int>>();
					open.Enqueue(first); taken[first] = room;
					while (open.Count > 0)
					{
						KeyValuePair<int, int> c = open.Dequeue();
						KeyValuePair<Vector3, float> at = cells[c.Key][c.Value];
						room.Spots.Add(at.Key); room.Height = Mathf.Min(room.Height, at.Value);
						foreach (int step in new[] { 1, -1, nx, -nx })
						{
							List<KeyValuePair<Vector3, float>> l;
							if (!cells.TryGetValue(c.Key + step, out l)) continue;
							for (int m = 0; m < l.Count; m++)
							{
								var next = new KeyValuePair<int, int>(c.Key + step, m);
								if (taken.ContainsKey(next) || Mathf.Abs(l[m].Key.y - at.Key.y) > 0.45f) continue;
								Vector3 way = l[m].Key - at.Key;
								if (hit(at.Key + Vector3.up * 1.6f, way.normalized, way.magnitude).HasValue) continue;
								taken[next] = room; open.Enqueue(next);
							}
						}
					}
					if (room.Area >= 4f) rooms.Add(room);
				}
			yield return null;
			// (what stands or hangs in each: its middle over one of the room's cells, under its roof, no wall or floor)
			var over = new Dictionary<int, List<KeyValuePair<float, InnerRoom>>>();
			foreach (InnerRoom room in rooms)
				foreach (Vector3 p in room.Spots)
				{
					int key = Mathf.RoundToInt((p.z - box.min.z) / InnerStep) * nx + Mathf.RoundToInt((p.x - box.min.x) / InnerStep);
					List<KeyValuePair<float, InnerRoom>> l;
					if (!over.TryGetValue(key, out l)) over[key] = l = new List<KeyValuePair<float, InnerRoom>>();
					l.Add(new KeyValuePair<float, InnerRoom>(p.y, room));
				}
			foreach (Renderer r in all)
			{
				Bounds b = r.bounds;
				if (!r.transform.IsChildOf(holder)) continue;
				Transform top = InnerTop(r.transform, holder);
				if (top == null || InnerNoThing.IsMatch(top.name) || r is LineRenderer) continue;
				float wide = Mathf.Max(b.size.x, b.size.z), thin = Mathf.Min(b.size.x, b.size.z);
				if (wide < 0.1f || wide > 5f || (b.size.y < 0.05f && wide > 2.9f)) continue;
				int cx = Mathf.RoundToInt((b.center.x - box.min.x) / InnerStep), cz = Mathf.RoundToInt((b.center.z - box.min.z) / InnerStep);
				InnerRoom found = null;
				for (int d = 0; d < 9 && found == null; d++)
				{
					List<KeyValuePair<float, InnerRoom>> l;
					if (!over.TryGetValue((cz + d / 3 - 1) * nx + cx + d % 3 - 1, out l)) continue;
					foreach (KeyValuePair<float, InnerRoom> q in l)
						if (b.center.y > q.Key - 0.05f && b.center.y < q.Key + q.Value.Height + 0.05f && !(b.size.y > q.Value.Height * 0.85f && wide > 1.4f)) { found = q.Value; break; }
				}
				if (found == null) continue;
				float area; found.Things.TryGetValue(top, out area);
				found.Things[top] = Mathf.Max(area, wide * thin);
			}
			var lines = new List<string>();
			CultureInfo ci = CultureInfo.InvariantCulture;
			int nr = 0, bare = 0;
			// (what most of its floor or roof is a part of)
			Func<InnerRoom, Vector3, string> most = (room, way) => room.Spots.Select(p => hit(p + Vector3.up * 0.3f, way, 9f)).Where(h => h.HasValue).Select(h => h.Value.collider is TerrainCollider || !h.Value.collider.transform.IsChildOf(holder) ? "Ground" : InnerTop(h.Value.collider.transform, holder).name)
				.GroupBy(n => n).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "?";
			foreach (InnerRoom room in rooms.OrderBy(q => q.Filled))
			{
				nr++; if (room.Bare) bare++;
				var mid = new Vector3(room.Spots.Average(p => p.x), room.Spots.Average(p => p.y), room.Spots.Average(p => p.z));
				Func<Vector3, Vector3> here = w => Quaternion.Inverse(root.rotation) * (w - playEntry.Position);
				Vector3 at = here(mid);
				float x0 = room.Spots.Min(p => here(p).x), x1 = room.Spots.Max(p => here(p).x), z0 = room.Spots.Min(p => here(p).z), z1 = room.Spots.Max(p => here(p).z);
				lines.Add(string.Format(ci, "{0}\t{1}\t{2:F1} {3:F1} h={4:F2}\tx {5:F1}..{6:F1} z {7:F1}..{8:F1}\t{9:F0} m2, {10:F1} high\t{11} things, {12:F0}%\t{13}", nr, room.Bare ? "BARE" : "ok", at.x, at.z, at.y, x0, x1, z0, z1,
					room.Area, room.Height, room.Things.Count, room.Filled * 100f, string.Join(", ", room.Things.Keys.GroupBy(t => t.name).OrderByDescending(g => g.Count()).Take(9).Select(g => g.Count() + "x " + g.Key).ToArray())) + "\tfloor " + most(room, Vector3.down) + "\troof " + most(room, Vector3.up));
				if (onlyBare && !room.Bare) continue;
				// (from the spot farthest from the middle with room to stand, to the one farthest from that)
				Vector3 eye = room.Spots.OrderByDescending(p => (p - mid).sqrMagnitude - (Physics.CheckSphere(p + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore) ? 999f : 0f)).First();
				Vector3 to = room.Spots.OrderByDescending(p => (p - eye).sqrMagnitude).First();
				yield return PlayPicture(prefix + "_" + nr, eye + Vector3.up * Mathf.Min(1.75f, room.Height - 0.3f), Vector3.Lerp(eye, to, 0.7f) + Vector3.up * 0.7f, 8f);
			}
			System.IO.File.WriteAllLines(System.IO.Path.Combine(RecipeFolder, "rooms_" + prefix + ".txt"), lines.ToArray());
			done(nr, bare);
		}
	}
}
