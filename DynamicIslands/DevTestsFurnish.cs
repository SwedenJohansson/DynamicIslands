using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using DynamicIslands.Editor;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// The play step "furnish &lt;picture name&gt; &lt;theme&gt; &lt;x&gt; &lt;z&gt; &lt;height&gt; [seed=n] [fill=0.24]" (12-27, item 524, the user: "make sure
	/// the other 15 storylines also has interior stuff inside rooms, houses, buildings"): furnishes the room at that spot of the
	/// play's island. Backs stand against whole walls, ways and doors and everything the quest uses stay free (walked through on
	/// a grid before each piece is put down), and the lines for the island's recipe go to recipes\furn_&lt;picture name&gt;.txt, with a
	/// picture from each end of the room. The themes: recipes\zz_furnish_themes.play.
	/// </summary>
	public static partial class DevTests
	{
		class FurnItem
		{
			public string Kind; public List<string> Names; public float Scale = 1f, Up; public int Chairs; public List<string> Seats = new List<string>(), Tops = new List<string>();
		}
		class FurnSize { public Vector3 Centre, Size, Scale; public Quaternion Own; public float Loose; }
		class FurnBox
		{
			public Vector3 C; public float HX, HZ, Yaw, Y0, Y1; public bool Flat;
			Vector2 Local(Vector3 p) { Vector3 q = Quaternion.Euler(0f, -Yaw, 0f) * (p - C); return new Vector2(q.x, q.z); }
			public float Far(Vector3 p) { Vector2 q = Local(p); float x = Mathf.Max(0f, Mathf.Abs(q.x) - HX), z = Mathf.Max(0f, Mathf.Abs(q.y) - HZ); return Mathf.Sqrt(x * x + z * z); }
			public IEnumerable<Vector3> Rim(float grow)
			{
				Quaternion r = Quaternion.Euler(0f, Yaw, 0f);
				for (int i = -2; i <= 2; i++) for (int k = -2; k <= 2; k++) yield return C + r * new Vector3((HX + grow) * i / 2f, 0f, (HZ + grow) * k / 2f);
			}
			public bool Meets(FurnBox o, float gap) { return o.Y1 > Y0 + 0.02f && Y1 > o.Y0 + 0.02f && (o.Rim(gap).Any(p => Far(p) < 0.01f) || Rim(gap).Any(p => o.Far(p) < 0.01f)); }
		}

		const float FurnCell = 0.25f;
		static string furnishedBefore;
		static readonly Dictionary<string, FurnSize> furnSizes = new Dictionary<string, FurnSize>();
		static readonly Dictionary<string, float> furnFront = new Dictionary<string, float>();
		static readonly Dictionary<string, List<FurnItem>> furnThemes = new Dictionary<string, List<FurnItem>>();

		static void FurnRead()
		{
			furnThemes.Clear(); furnFront.Clear();
			List<FurnItem> now = null;
			foreach (string raw in System.IO.File.ReadAllLines(System.IO.Path.Combine(RecipeFolder, "zz_furnish_themes.play")))
			{
				string l = raw.Trim();
				if (l.Length == 0 || l[0] == '#') continue;
				int s = l.IndexOf(' ');
				string verb = l.Substring(0, s), rest = l.Substring(s + 1).Trim();
				if (verb == "front")
				{
					int s2 = rest.IndexOf(' ');
					foreach (string n in rest.Substring(s2 + 1).Split(',')) furnFront[n.Trim()] = float.Parse(rest.Substring(0, s2), CultureInfo.InvariantCulture);
					continue;
				}
				if (verb == "theme") { furnThemes[rest] = now = new List<FurnItem>(); continue; }
				// (<kind> name/name [@scale] [^up] [; seat/seat *count] [| top, top])
				var it = new FurnItem { Kind = verb };
				string[] tops = rest.Split('|');
				if (tops.Length > 1) it.Tops = tops[1].Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
				string[] seats = tops[0].Split(';');
				if (seats.Length > 1) { string[] q = seats[1].Split('*'); it.Seats = q[0].Split('/').Select(x => x.Trim()).ToList(); it.Chairs = q.Length > 1 ? int.Parse(q[1].Trim()) : 2; }
				string head = seats[0];
				Match m = Regex.Match(head, @"\^([\d.]+)"); if (m.Success) { it.Up = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); head = head.Replace(m.Value, ""); }
				m = Regex.Match(head, @"@([\d.]+)"); if (m.Success) { it.Scale = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); head = head.Replace(m.Value, ""); }
				it.Names = head.Split('/').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
				if (now != null) now.Add(it);
			}
		}

		/// <summary>How big a piece is as it stands (facing north), measured once.</summary>
		static FurnSize FurnMeasure(string name, Transform under)
		{
			FurnSize s;
			if (furnSizes.TryGetValue(name, out s)) return s;
			furnSizes[name] = null;
			GameObject go = PlaceableCatalog.Spawn(name, under);
			if (go == null) return null;
			go.transform.position = new Vector3(0f, -300f, 0f);
			s = new FurnSize { Own = PlacementOptions.PlacedTurn(name, go.transform.rotation, true), Scale = go.transform.localScale };
			go.transform.rotation = s.Own;
			Renderer[] rs = PlacementOptions.ShapeRenderers(go);
			if (rs.Length == 0) { UnityEngine.Object.Destroy(go); return null; }
			Bounds b = rs[0].bounds;
			foreach (Renderer r in rs) b.Encapsulate(r.bounds);
			s.Centre = b.center - go.transform.position; s.Size = b.size; s.Loose = PlacementOptions.LooseBottom(go);
			UnityEngine.Object.Destroy(go);
			return furnSizes[name] = s;
		}

		/// <summary>The ice shore's body is far bigger than its ice (what stands above a floor is found by the rays down).</summary>
		static readonly Regex InnerIce = new Regex("^TP_IceShore");

		static IEnumerator Furnish(string pic, string theme, Vector3 spot, int seed, float fill, bool append, Action<string> done)
		{
			FurnRead();
			List<FurnItem> items;
			if (!furnThemes.TryGetValue(theme, out items)) { done("FAIL no theme '" + theme + "'"); yield break; }
			var wanted = new HashSet<string>(items.SelectMany(q => q.Names.Concat(q.Seats).Concat(q.Tops)).Select(FurnName));
			yield return PlaceableCatalog.EnsureLoaded(wanted.ToList());
			Transform root = playEntry.Root.transform, holder = root.Find("Objects") ?? root;
			foreach (string n in wanted) if (FurnMeasure(n, holder) == null) Log("  furnish: no piece '" + n + "'");
			yield return null;
			Physics.SyncTransforms();
			Vector3 origin = playEntry.Position;
			var rnd = new System.Random(seed * 7919 + Mathf.RoundToInt(spot.x * 10f) * 31 + Mathf.RoundToInt(spot.z * 10f));
			CultureInfo ci = CultureInfo.InvariantCulture;
			Func<Vector3, Vector3, float, RaycastHit?> hit = (from, dir, far) =>
			{
				RaycastHit best = default(RaycastHit); bool any = false;
				foreach (RaycastHit h in Physics.RaycastAll(from, dir, far, ~0, QueryTriggerInteraction.Ignore))
					if (h.collider.transform.IsChildOf(root) && (!any || h.distance < best.distance)) { best = h; any = true; }
				return any ? (RaycastHit?)best : null;
			};
			Func<Collider, bool> thing = c =>
			{
				if (c is TerrainCollider || !c.transform.IsChildOf(holder)) return false;
				Transform top = InnerTop(c.transform, holder);
				return top != null && !InnerNoThing.IsMatch(top.name) && Mathf.Max(c.bounds.size.x, c.bounds.size.z) < 2.6f;
			};

			// --- the room: its turn, its floor cell by cell, where it goes on
			Vector3 mid = origin + spot;
			RaycastHit? fl = null; float flBest = float.MinValue;
			for (float r = 0f; r < 2f; r += 0.25f)
				for (int a = 0; a < (r == 0f ? 1 : 8); a++)
				{
					Vector3 p = mid + Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward * r;
					RaycastHit? f = hit(p + Vector3.up * 1.2f, Vector3.down, 1.6f);
					if (f.HasValue && f.Value.normal.y > 0.9f && Mathf.Abs(f.Value.point.y - mid.y) < 0.3f && !thing(f.Value.collider) && !Physics.CheckSphere(f.Value.point + Vector3.up * 1.1f, 0.25f, ~0, QueryTriggerInteraction.Ignore))
					{
						// (the one with the most room around it, in sight of the given spot: not one in a doorway)
						float clear = 2f; Vector3 o = f.Value.point + Vector3.up * 1.2f;
						for (int e = 0; e < 8; e++) { RaycastHit? w = hit(o, Quaternion.Euler(0f, e * 45f, 0f) * Vector3.forward, 2f); if (w.HasValue) clear = Mathf.Min(clear, w.Value.distance); }
						Vector3 back = mid + Vector3.up * 1.2f - o;
						if (r > 0f && hit(o, back.normalized, back.magnitude).HasValue) clear -= 5f;
						if (!hit(o, Vector3.up, 12f).HasValue) clear -= 5f;
						clear -= r * 0.5f; // (not out through the door)
						if (clear > flBest) { flBest = clear; fl = f; }
					}
				}
			if (!fl.HasValue) { done("FAIL no floor to start on"); yield break; }
			Vector3 start = fl.Value.point;
			float sx = 0f, sy = 0f;
			for (int a = 0; a < 48; a++)
			{
				RaycastHit? w = hit(start + Vector3.up * 1.3f, Quaternion.Euler(0f, a * 7.5f, 0f) * Vector3.forward, 14f);
				if (!w.HasValue || Mathf.Abs(w.Value.normal.y) > 0.3f || thing(w.Value.collider)) continue;
				float yw = Mathf.Atan2(w.Value.normal.x, w.Value.normal.z) * 4f;
				sx += Mathf.Cos(yw); sy += Mathf.Sin(yw);
			}
			float turn = Mathf.Atan2(sy, sx) / 4f * Mathf.Rad2Deg;
			if (Mathf.Abs(turn) < 0.6f) turn = 0f;
			Quaternion q0 = Quaternion.Euler(0f, turn, 0f);
			Func<int, int, Vector3> cellAt = (i, k) => start + q0 * new Vector3(i * FurnCell, 0f, k * FurnCell);
			var floor = new Dictionary<long, Vector3>();
			var ways = new List<Vector3>();
			var wayWhy = new Dictionary<string, int>();
			Action<Vector3, string> way = (p, w) => { ways.Add(p); int c0; wayWhy.TryGetValue(w, out c0); wayWhy[w] = c0 + 1; };
			// (a thatched roof has slits a ray slips through)
			Func<Vector3, bool> roofed = p =>
			{
				for (int e = 0; e < 5; e++) if (hit(p + Vector3.up * 0.4f + (e == 0 ? Vector3.zero : q0 * Quaternion.Euler(0f, e * 90f, 0f) * new Vector3(0.12f, 0f, 0.2f)), Vector3.up, 12f).HasValue) return true;
				return false;
			};
			Func<int, int, long> key = (i, k) => (long)(i + 5000) * 10000 + (k + 5000);
			// (a doorway has a wall on both sides: a post by a wall, or a shelf, makes none)
			var noJamb = new Regex("Pillar|Beam|Shelf|Fence|Rail|Stair|Roof|IceShore");
			Func<Collider, bool> jamb = c => c is TerrainCollider || !thing(c) && !noJamb.IsMatch((InnerTop(c.transform, holder) ?? c.transform).name);
			Func<Vector3, Vector3, float> gapAlong = (p, d) =>
			{
				RaycastHit? a = hit(p + Vector3.up * 1.2f, d, 2f), b = hit(p + Vector3.up * 1.2f, -d, 2f);
				if (!a.HasValue || !b.HasValue || !jamb(a.Value.collider) || !jamb(b.Value.collider)) return 9f;
				return a.Value.distance + b.Value.distance;
			};
			bool narrowRoom = Mathf.Min(gapAlong(start, q0 * Vector3.right), gapAlong(start, q0 * Vector3.forward)) < 1.6f;
			var open = new Queue<long>();
			floor[key(0, 0)] = start; open.Enqueue(key(0, 0));
			float slice = Time.realtimeSinceStartup;
			while (open.Count > 0 && floor.Count < 9000)
			{
				long at = open.Dequeue(); Vector3 p = floor[at]; int i = (int)(at / 10000) - 5000, k = (int)(at % 10000) - 5000;
				for (int d = 0; d < 4; d++)
				{
					int ni = i + (d == 0 ? 1 : d == 1 ? -1 : 0), nk = k + (d == 2 ? 1 : d == 3 ? -1 : 0);
					if (floor.ContainsKey(key(ni, nk))) continue;
					Vector3 n = cellAt(ni, nk); n.y = p.y;
					Vector3 dir = (n - p).normalized;
					bool wall = false, low = false;
					foreach (float h in new[] { 1.2f, 0.45f, 1.75f })
					{
						RaycastHit? w = hit(p + Vector3.up * h, dir, FurnCell);
						if (w.HasValue) { wall = true; if (thing(w.Value.collider)) low = true; }
					}
					if (wall && !low) continue;
					if (low) continue;
					RaycastHit? f = hit(n + Vector3.up * 1.0f, Vector3.down, 1.35f);
					if (!f.HasValue || f.Value.point.y < p.y - 0.25f) { way(n, "down"); continue; }  // (stairs down, a hatch, an edge)
					if (f.Value.point.y > p.y + 0.25f) { if (!thing(f.Value.collider)) way(n, "up onto " + (f.Value.collider is TerrainCollider ? "ground" : (InnerTop(f.Value.collider.transform, holder) ?? root).name)); continue; }  // (stairs up)
					if (thing(f.Value.collider) && f.Value.point.y > p.y + 0.1f) continue;
					if (!roofed(f.Value.point)) { way(n, "no roof"); continue; }  // (out of doors)
					if (!narrowRoom && Mathf.Min(gapAlong(f.Value.point, q0 * Vector3.right), gapAlong(f.Value.point, q0 * Vector3.forward)) < 1.5f) { way(n, "doorway"); continue; }  // (a doorway)
					if ((f.Value.point - start).sqrMagnitude > 16f * 16f) { way(n, "far"); continue; }
					floor[key(ni, nk)] = f.Value.point; open.Enqueue(key(ni, nk));
				}
				if (Time.realtimeSinceStartup - slice > 0.03f) { yield return null; slice = Time.realtimeSinceStartup; }
			}
			float area = floor.Count * FurnCell * FurnCell;
			if (wayWhy.Count > 0) Log("  furnish: " + ways.Count + " cells of ways in: " + string.Join(", ", wayWhy.OrderByDescending(w => w.Value).Select(w => w.Value + "x " + w.Key).ToArray()));
			if (area < 2.5f) { done("FAIL the room is only " + area.ToString("F1", ci) + " m2 of floor"); yield break; }
			Func<Vector3, bool> stand = p => !Physics.CheckCapsule(p + Vector3.up * 0.65f, p + Vector3.up * 1.5f, 0.27f, ~0, QueryTriggerInteraction.Ignore);
			var free = new HashSet<long>(floor.Where(f => stand(f.Value)).Select(f => f.Key));

			// --- what must stay in reach: ways out, and everything the quest or a player uses
			var keep = new List<Vector3>();
			IslandFile file = IslandFile.Load(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(RecipeFolder.TrimEnd('\\', '/')), playEntry.HostName + ".island"));
			Vector3 filed = file == null ? origin : holder.position + new Vector3(file.TerrainSize.x / 2f, file.WaterLevel, file.TerrainSize.z / 2f);
			float x0 = floor.Values.Min(p => p.x) - 1f, x1 = floor.Values.Max(p => p.x) + 1f, z0 = floor.Values.Min(p => p.z) - 1f, z1 = floor.Values.Max(p => p.z) + 1f, y0 = floor.Values.Min(p => p.y) - 0.5f, y1 = floor.Values.Max(p => p.y) + 2.6f;
			var useful = new Regex("^(beh|note|loot|on|if|talk|obj|code|door|move|vis|show|hide|creature|boss)\\.");
			var usefulName = new Regex("Door|Ladder|Stair|Lever|Button|Note_|Loot|Chest|Creature_|Story_|Hatch|Gate|Elevator|Lift|Pickup_|Zone_Teleport", RegexOptions.IgnoreCase);
			if (file != null)
				foreach (IslandObject o in file.Objects)
				{
					Vector3 p = holder.position + o.Position;
					if (p.x < x0 || p.x > x1 || p.z < z0 || p.z > z1 || p.y < y0 || p.y > y1) continue;
					bool use = usefulName.IsMatch(o.Name) || (o.Props != null && o.Props.Keys.Any(q => useful.IsMatch(q)));
					if (use && !o.Name.StartsWith("Zone_Trigger", StringComparison.Ordinal) && !o.Name.StartsWith("Story_Light", StringComparison.Ordinal)) keep.Add(p);
				}
			Func<Vector3, long> cellOf = p => { Vector3 l = Quaternion.Inverse(q0) * (p - start); return key(Mathf.RoundToInt(l.x / FurnCell), Mathf.RoundToInt(l.z / FurnCell)); };
			Func<HashSet<long>, long, HashSet<long>> reach = (ok, from) =>
			{
				var seen = new HashSet<long> { from }; var next = new Queue<long>(); next.Enqueue(from);
				while (next.Count > 0) { long c = next.Dequeue(); foreach (long n in new[] { c + 10000, c - 10000, c + 1, c - 1 }) if (ok.Contains(n) && seen.Add(n)) next.Enqueue(n); }
				return seen;
			};
			Func<HashSet<long>, Vector3, float, long> near = (ok, p, far) =>
			{
				long best = -1; float bd = far * far;
				foreach (long c in ok) { Vector3 v = floor[c] - p; float d = v.x * v.x + v.z * v.z; if (d < bd) { bd = d; best = c; } }
				return best;
			};
			if (free.Count == 0) { done("FAIL nowhere to stand"); yield break; }
			long home = near(free, start, 9f);
			HashSet<long> main = reach(free, home);
			foreach (long c in free) if (main.Count < free.Count / 2 && !main.Contains(c)) { var o = reach(free, c); if (o.Count > main.Count) { main = o; home = c; } }
			int first = main.Count;
			var must = ways.Concat(keep).Select(p => near(main, p, 1.7f)).Where(c => c >= 0).Distinct().ToList();

			// --- putting a piece down
			var boxes = new List<FurnBox>(); var lines = new List<string>(); var placed = new List<string>();
			var others = holder.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !(r is ParticleSystemRenderer) && r.bounds.max.x > x0 && r.bounds.min.x < x1 && r.bounds.max.z > z0 && r.bounds.min.z < z1 && r.bounds.max.y > y0 && r.bounds.min.y < y1
				&& Mathf.Max(r.bounds.size.x, r.bounds.size.z) < 4f && r.bounds.size.y > 0.06f)
				// (what has a body is asked for by it: this is for the things without one)
				.Select(r => new KeyValuePair<Transform, Bounds>(InnerTop(r.transform, holder), r.bounds)).Where(q => q.Key != null && !q.Key.GetComponentsInChildren<Collider>(false).Any(c => c.enabled && !c.isTrigger)).ToList();
			float used = 0f;
			Func<string, FurnSize> size = n => { FurnSize s; return furnSizes.TryGetValue(n, out s) ? s : null; };
			Func<string, float> front = n => { float f; return furnFront.TryGetValue(n, out f) ? f : 0f; };
			Func<string, Vector3, float, float, FurnBox> boxOf = (n, middle, yaw, sc) =>
			{
				FurnSize s = size(n);
				return new FurnBox { C = middle, HX = s.Size.x * sc / 2f, HZ = s.Size.z * sc / 2f, Yaw = yaw, Y0 = middle.y, Y1 = middle.y + s.Size.y * sc };
			};
			var why = new Dictionary<string, int>();
			float wayFree = area < 10f ? 0.45f : 0.8f;
			Func<FurnBox, bool, bool, string> bad0 = (b, hangs, onTop) =>
			{
				float up = hangs || onTop ? 0.01f : 0.09f;
				var half = new Vector3(Mathf.Max(0.02f, b.HX - 0.02f), Mathf.Max(0.01f, (b.Y1 - b.Y0 - up) / 2f - 0.01f), Mathf.Max(0.02f, b.HZ - 0.02f));
				foreach (Collider c in Physics.OverlapBox(new Vector3(b.C.x, (b.Y0 + up + b.Y1) / 2f, b.C.z), half, Quaternion.Euler(0f, b.Yaw, 0f), ~0, QueryTriggerInteraction.Ignore))
					if (c.transform.IsChildOf(root) && (hangs || onTop || !(c is TerrainCollider)) && !InnerIce.IsMatch((InnerTop(c.transform, holder) ?? c.transform).name)) return "in " + (InnerTop(c.transform, holder) ?? c.transform).name;
				foreach (FurnBox o in boxes) if (!o.Flat && b.Meets(o, 0.03f)) return "in another piece";
				if (onTop) return null;
				foreach (KeyValuePair<Transform, Bounds> oo in others)
				{
					Bounds o = oo.Value;
					if (o.max.y > b.Y0 + up && o.min.y < b.Y1 - 0.02f && b.Rim(0f).Any(p => p.x > o.min.x + 0.03f && p.x < o.max.x - 0.03f && p.z > o.min.z + 0.03f && p.z < o.max.z - 0.03f)) return "in the thing " + oo.Key.name;
				}
				if (hangs) return null;
				foreach (Vector3 p in ways) if (b.Far(p) < wayFree) return "in a way";
				foreach (Vector3 p in keep) if (b.Far(p) < 0.7f) return "before something used";
				// (on the island's own ground: down to its lowest under the piece, 14 cm of slope at most)
				float low = 99999f, top = -99999f; bool ground = false;
				foreach (Vector3 p in b.Rim(-0.04f))
				{
					RaycastHit? f = hit(p + Vector3.up * 0.5f, Vector3.down, 0.9f);
					if (!f.HasValue) return "no floor";
					if (f.Value.collider is TerrainCollider) ground = true;
					low = Mathf.Min(low, f.Value.point.y); top = Mathf.Max(top, f.Value.point.y);
					if (top - low > (ground ? 0.14f : 0.05f)) return "no level floor";
					RaycastHit? r = hit(p + Vector3.up * 0.3f, Vector3.up, 9f);
					if (r.HasValue && r.Value.distance + 0.3f < b.Y1 - b.Y0 + 0.03f) return "too low a roof";
				}
				var left = new HashSet<long>(main.Where(c => b.Far(floor[c]) > 0.29f));
				if (left.Count < first * 0.5f) return "too full";
				long from = left.Contains(home) ? home : near(left, floor[home], 2f);
				if (from < 0) return "no way";
				HashSet<long> to = reach(left, from);
				if (to.Count < left.Count - 3) return "shuts a corner off";
				foreach (long m in must) if (!to.Contains(m) && near(to, floor[m], 0.8f) < 0) return "shuts something off";
				b.Y1 += low - b.Y0; b.Y0 = low; b.C.y = low;
				return null;
			};
			Func<FurnBox, bool, bool, string> bad = (b, hangs, onTop) =>
			{
				string t = bad0(b, hangs, onTop); int c;
				if (t != null) { if (onTop) t = "on top: " + t; why.TryGetValue(t, out c); why[t] = c + 1; }
				return t;
			};
			Action<string, FurnBox, float, bool> put = (n, b, sc, flat) =>
			{
				FurnSize s = size(n);
				Quaternion yaw = Quaternion.Euler(0f, b.Yaw, 0f);
				Vector3 pivot = b.C - yaw * new Vector3(s.Centre.x * sc, 0f, s.Centre.z * sc);
				pivot.y = b.Y0 - (s.Centre.y - s.Size.y / 2f) * sc - s.Loose;
				var one = new IslandFile { Name = "furnish" };
				one.Objects.Add(new IslandObject { Name = n, Position = pivot - holder.position, EulerRotation = (yaw * s.Own).eulerAngles, Scale = s.Scale * sc });
				IslandSpawner.SpawnObjects(one, holder, false);
				// (as in the island's file, from its middle and its water line: the recipe's coordinates but for the save's shift)
				Vector3 at = pivot - filed;
				lines.Add(string.Format(ci, "place {0} - at {1:F2} {2:F2} h={3:F3} sit{4}{5}", n.IndexOf(' ') >= 0 ? "\"" + n + "\"" : n, at.x, at.z, b.Y0 - filed.y, Mathf.Abs(Mathf.DeltaAngle(0f, b.Yaw)) > 0.05f ? string.Format(ci, " yaw={0:0.#}", Mathf.Repeat(b.Yaw, 360f)) : "", sc != 1f ? string.Format(ci, " scale={0:0.##}", sc) : ""));
				placed.Add(n); b.Flat = flat; boxes.Add(b);
				if (!flat && b.Y0 < start.y + 0.3f) { main.RemoveWhere(c => b.Far(floor[c]) <= 0.29f); used += b.HX * b.HZ * 4f; if (!main.Contains(home) && main.Count > 0) home = near(main, floor[home], 3f); }
				Physics.SyncTransforms();
			};
			var cells = floor.ToList();
			int pics = 0;
			Func<FurnItem, string, bool> againstWall = (it, n) =>
			{
				FurnSize s = size(n); if (s == null) return false;
				float fr = front(n), sc = it.Scale; bool hangs = it.Kind == "picture";
				bool side = Mathf.Abs(Mathf.DeltaAngle(fr, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(fr, 270f)) < 1f;
				float wide = (side ? s.Size.z : s.Size.x) * sc, deep = (side ? s.Size.x : s.Size.z) * sc, high = s.Size.y * sc;
				float[] hs = hangs ? new[] { it.Up + 0.05f, it.Up + high - 0.05f } : high > 0.5f ? new[] { 0.2f, high * 0.5f, high - 0.08f } : new[] { 0.2f, high - 0.04f };
				FurnBox best = null; float bestScore = 99f;
				for (int tries = 0; tries < 260; tries++)
				{
					Vector3 p = cells[rnd.Next(cells.Count)].Value;
					Vector3 dir = q0 * (Quaternion.Euler(0f, 90f * rnd.Next(4), 0f) * Vector3.forward), along = Vector3.Cross(Vector3.up, dir);
					RaycastHit? w = hit(p + Vector3.up * hs[0], dir, 1.3f);
					if (!w.HasValue || Vector3.Dot(w.Value.normal, -dir) < 0.97f || thing(w.Value.collider)) continue;
					// (snug: slid along the wall to what stands beside it, when that is near)
					RaycastHit? r1 = hit(p + Vector3.up * hs[0], along, wide / 2f + 0.8f), r2 = hit(p + Vector3.up * hs[0], -along, wide / 2f + 0.8f);
					float a1 = r1.HasValue ? r1.Value.distance - wide / 2f : 9f, a2 = r2.HasValue ? r2.Value.distance - wide / 2f : 9f;
					if (!hangs) { if (a1 < a2 && a1 < 0.8f) { p += along * (a1 - 0.05f); a1 = 0.05f; } else if (a2 < 0.8f) { p -= along * (a2 - 0.05f); a2 = 0.05f; } }
					float nearest = 99f, farthest = 0f; bool whole = true;
					foreach (float h in hs)
						for (int e = -1; e <= 1 && whole; e++)
						{
							RaycastHit? x = hit(p + Vector3.up * h + along * (e * (wide / 2f - 0.04f)), dir, 1.8f);
							if (!x.HasValue || Vector3.Dot(x.Value.normal, -dir) < 0.94f || thing(x.Value.collider) || (hangs && (InnerTop(x.Value.collider.transform, holder) ?? x.Value.collider.transform).name.Contains("Window"))) { whole = false; break; } // (12-28: a wall with a window is one solid box to a ray)
							nearest = Mathf.Min(nearest, x.Value.distance); farthest = Mathf.Max(farthest, x.Value.distance);
						}
					if (!whole || farthest - nearest > (hangs ? 0.04f : 0.12f)) continue;
					Vector3 c = p + dir * (nearest - deep / 2f - (hangs ? 0.005f : 0.03f)); c.y = p.y + (hangs ? it.Up : 0f);
					float face = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
					FurnBox b = boxOf(n, c, face - fr, sc);
					float score = (hangs ? 0f : Mathf.Min(a1, a2, 1.2f)) + (float)rnd.NextDouble() * (it.Kind == "corner" ? 0.1f : 0.7f);
					if (hangs && boxes.Any(o => o.Y0 > start.y + 0.6f && (o.C - c).magnitude < 1.4f)) continue;
					if (it.Kind == "corner" && Mathf.Min(a1, a2) > 0.3f) continue;
					if (score >= bestScore || bad(b, hangs, false) != null) continue;
					best = b; bestScore = score;
				}
				if (best == null) return false;
				put(n, best, sc, false);
				FurnTops(it, best, rnd, hit, size, boxOf, bad, put);
				return true;
			};
			Func<FurnItem, string, bool> inMiddle = (it, n) =>
			{
				FurnSize s = size(n); if (s == null) return false;
				float sc = it.Scale, need = Mathf.Max(s.Size.x, s.Size.z) * sc / 2f + (it.Chairs > 0 ? 1.15f : 0.7f);
				FurnBox best = null; float bestRoom = 0f;
				for (int tries = 0; tries < 160; tries++)
				{
					Vector3 p = cells[rnd.Next(cells.Count)].Value;
					// (a table goes on the rug, if there's one)
					FurnBox under = it.Kind == "rug" ? null : boxes.LastOrDefault(o => o.Flat);
					if (under != null && tries < 12) { if (best != null) break; p = under.C; }
					float room = 9f;
					for (int a = 0; a < 8 && room > bestRoom; a++) { RaycastHit? w = hit(p + Vector3.up * 0.4f, q0 * (Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward), 4f); if (w.HasValue) room = Mathf.Min(room, w.Value.distance); }
					foreach (Vector3 w in ways) room = Mathf.Min(room, (w - p).magnitude);
					if (room < need * 0.92f || room <= bestRoom) continue;
					FurnBox b = boxOf(n, p, turn + (rnd.Next(2) == 0 ? 0f : 90f) - front(n), sc);
					// (a rug lies clear of what stands there: not half under a diving bell)
					float top0 = b.Y1 - b.Y0; if (it.Kind == "rug") b.Y1 = b.Y0 + 0.6f;
					if (bad(b, false, false) != null) continue;
					b.Y1 = b.Y0 + top0;
					best = b; bestRoom = room;
				}
				if (best == null) return false;
				put(n, best, sc, it.Kind == "rug");
				if (it.Kind == "rug") return true;
				for (int c = 0; c < it.Chairs; c++)
				{
					string ch = FurnName(it.Seats[rnd.Next(it.Seats.Count)]); FurnSize cs = size(ch); if (cs == null) continue;
					// (two a long side first, then the ends)
					bool longX = best.HX >= best.HZ;
					float sideWays = Mathf.Max(best.HX, best.HZ) > 0.95f ? 0.42f * Mathf.Max(best.HX, best.HZ) : 0f;
					int g = c % 2 == 0 ? 1 : -1;
					Vector3 o = c < 2 || sideWays > 0f && c < 4 ? new Vector3(sideWays * (c < 2 ? -1 : 1), 0f, g) : new Vector3(g, 0f, 0f);
					bool end = !(c < 2 || sideWays > 0f && c < 4);
					float fr = front(ch); bool sd = Mathf.Abs(Mathf.DeltaAngle(fr, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(fr, 270f)) < 1f;
					float dp = (sd ? cs.Size.x : cs.Size.z) / 2f;
					Vector3 l = end ? new Vector3((Mathf.Max(best.HX, best.HZ) + dp + 0.05f) * g, 0f, 0f) : new Vector3(o.x, 0f, (Mathf.Min(best.HX, best.HZ) + dp + 0.05f) * g);
					if (!longX) l = new Vector3(l.z, 0f, l.x);
					Vector3 w = Quaternion.Euler(0f, best.Yaw, 0f) * l, m = best.C + w, inward = -(Quaternion.Euler(0f, best.Yaw, 0f) * (end == longX ? new Vector3(Mathf.Sign(l.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(l.z))));
					FurnBox b = boxOf(ch, m, Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg - fr + rnd.Next(-9, 10), 1f);
					if (bad(b, false, false) == null) put(ch, b, 1f, false);
				}
				FurnTops(it, best, rnd, hit, size, boxOf, bad, put);
				return true;
			};
			// (a hut without whole walls: small things by its edge, a little askew)
			Func<FurnItem, string, bool> loose = (it, n) =>
			{
				FurnSize s = size(n); if (s == null) return false;
				Vector3 mid0 = cells.Aggregate(Vector3.zero, (a, b) => a + b.Value) / cells.Count;
				FurnBox best = null; float bestFar = -1f;
				// (its open sides are no ways in: the ladder is, and that stays free as a used thing)
				wayFree = 0.2f;
				for (int tries = 0; tries < 140; tries++)
				{
					Vector3 p = cells[rnd.Next(cells.Count)].Value;
					float far = (p - mid0).magnitude + (float)rnd.NextDouble() * 0.8f;
					if (far <= bestFar) continue;
					FurnBox b = boxOf(n, p, Mathf.Atan2(mid0.x - p.x, mid0.z - p.z) * Mathf.Rad2Deg - front(n) + rnd.Next(-14, 15), it.Scale);
					if (bad(b, false, false) != null) continue;
					best = b; bestFar = far;
				}
				if (best == null) return false;
				put(n, best, it.Scale, false);
				FurnTops(it, best, rnd, hit, size, boxOf, bad, put);
				return true;
			};
			int misses = 0;
			// (a hall gets a smaller share of its floor, and the theme more than once)
			if (fill <= 0f) fill = Mathf.Min(0.26f, 7f / area + 0.07f);
			for (int pass = 0; pass < 3 && placed.Count < 40; pass++)
			{
				if (pass > 0 && (used > area * fill * 0.6f || area < 14f)) break;
				foreach (FurnItem it in items)
				{
					bool small = it.Kind == "picture" || it.Kind == "rug";
					if (small ? pass > 0 && area < 40f : used > area * fill) continue;
					bool ok = false;
					foreach (string n in it.Names.Select(FurnName).OrderBy(q => rnd.Next()).ToList())
					{
						ok = it.Kind == "loose" ? loose(it, n) : it.Kind == "centre" || it.Kind == "rug" ? inMiddle(it, n) : againstWall(it, n);
						if (ok) break;
						yield return null;
					}
					if (!ok && pass == 0) misses++;
					yield return null;
				}
			}
			if (misses > 0) Log("  furnish: refused " + string.Join(", ", why.OrderByDescending(q => q.Value).Take(8).Select(q => q.Value + "x " + q.Key).ToArray()));

			// --- the recipe's lines, and a picture from each end
			string to0 = System.IO.Path.Combine(RecipeFolder, "furn_" + pic + ".txt");
			string head0 = string.Format(ci, "# {0} at {1:F1} {2:F1} h={3:F1}: {4:F0} m2, {5} ways, {6} used things", theme, spot.x, spot.z, spot.y, area, ways.Count, keep.Count);
			if (append && System.IO.File.Exists(to0)) System.IO.File.AppendAllLines(to0, new[] { head0 }.Concat(lines).ToArray());
			else System.IO.File.WriteAllLines(to0, new[] { head0 }.Concat(lines).ToArray());
			Vector3 m0 = floor.Values.Aggregate(Vector3.zero, (a, b) => a + b) / floor.Count;
			var eyes = (main.Count > 0 ? main.Select(c => floor[c]) : floor.Values).ToList();
			Vector3 e1 = eyes.OrderByDescending(p => (p - m0).sqrMagnitude).First(), e2 = eyes.OrderByDescending(p => (p - e1).sqrMagnitude).First();
			bool look = theme == "look"; // (12-28: puts nothing down, only looks at the room)
				string nr = lines.Count == 0 && !look ? "" : "_" + Mathf.RoundToInt(spot.x) + "_" + Mathf.RoundToInt(spot.z) + "_" + Mathf.RoundToInt(spot.y);
			if (lines.Count > 0 || look)
			{
				yield return null;
				yield return PlayPicture(pic + nr + "a", e1 + Vector3.up * 1.65f, Vector3.Lerp(e1, e2, 0.6f) + Vector3.up * 0.75f, 8f);
				yield return PlayPicture(pic + nr + "b", e2 + Vector3.up * 1.65f, Vector3.Lerp(e2, e1, 0.6f) + Vector3.up * 0.75f, 8f);
			}
			done(string.Format(ci, "{0} pieces in {1:F0} m2 ({2} found no place, {3:F0}% of the floor): {4}", lines.Count, area, misses, used / area * 100f, string.Join(", ", placed.ToArray())));
		}

		/// <summary>The small things on top of a piece: only where its top is flat and wide enough.</summary>
		static void FurnTops(FurnItem it, FurnBox host, System.Random rnd, Func<Vector3, Vector3, float, RaycastHit?> hit, Func<string, FurnSize> size, Func<string, Vector3, float, float, FurnBox> boxOf, Func<FurnBox, bool, bool, string> bad, Action<string, FurnBox, float, bool> put)
		{
			foreach (string raw in it.Tops)
			{
				string n = FurnName(raw); FurnSize s = size(n); if (s == null) continue;
				for (int t = 0; t < 14; t++)
				{
					float yaw = host.Yaw + (rnd.Next(4) * 90f) + rnd.Next(-12, 13);
					float half = Mathf.Max(s.Size.x, s.Size.z) / 2f, mx = host.HX - half - 0.03f, mz = host.HZ - half - 0.03f;
					if (mx < 0f || mz < 0f) { if (Mathf.Min(host.HX, host.HZ) + 0.03f < Mathf.Min(s.Size.x, s.Size.z) / 2f) break; mx = Mathf.Max(0f, mx); mz = Mathf.Max(0f, mz); yaw = host.Yaw; }
					Vector3 c = host.C + Quaternion.Euler(0f, host.Yaw, 0f) * new Vector3(((float)rnd.NextDouble() * 2f - 1f) * mx, 0f, ((float)rnd.NextDouble() * 2f - 1f) * mz);
					var probe = new FurnBox { C = c, HX = s.Size.x / 2f, HZ = s.Size.z / 2f, Yaw = yaw };
					float lo = 99f, hi = -99f; bool all = true;
					foreach (Vector3 p in probe.Rim(-0.02f))
					{
						RaycastHit? h = hit(new Vector3(p.x, host.Y1 + 0.3f, p.z), Vector3.down, 1.6f);
						if (!h.HasValue || h.Value.point.y < host.Y0 + 0.35f) { all = false; break; }
						lo = Mathf.Min(lo, h.Value.point.y); hi = Mathf.Max(hi, h.Value.point.y);
					}
					if (!all || hi - lo > 0.02f) continue;
					c.y = hi;
					FurnBox b = boxOf(n, c, yaw, 1f);
					if (bad(b, true, true) != null) continue;
					put(n, b, 1f, false);
					break;
				}
			}
		}

		/// <summary>"VG Sofa" = VG_DecorationPrefabBase_Sofa Variant, "BA x" = Balboa_DecorationPrefabBase_x, "VP x" = VP_DecorationPrefabBase_x.</summary>
		static string FurnName(string n)
		{
			n = n.Trim();
			if (n.StartsWith("VG ", StringComparison.Ordinal)) return "VG_DecorationPrefabBase_" + n.Substring(3) + " Variant";
			if (n.StartsWith("BA ", StringComparison.Ordinal)) return "Balboa_DecorationPrefabBase_" + n.Substring(3);
			if (n.StartsWith("VP ", StringComparison.Ordinal)) return "VP_DecorationPrefabBase_" + n.Substring(3);
			return n;
		}
	}
}
