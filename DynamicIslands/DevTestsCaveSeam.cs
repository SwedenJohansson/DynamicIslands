using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// 12-06 cave seam: a player walking sideways along a lone den's mouth wall (CaveTool.PlugOpening) from just outside its
	/// arch got in between the wall and the hill's skin (CaveMountain) and stood inside the hill - Crane Yard's spoil heap,
	/// 98e3ed73. CICaveSeam brings each saved island with a lone den, walks from the arch along the wall to both sides at
	/// several distances out, and fails when the player gets under the hill's skin or the ground away from the way in; one
	/// walk straight in must get through.
	/// </summary>
	public static partial class DevTests
	{
		/// <summary>CICaveSeam: the walks along the wall start this far out of its plane (m, times the den's size).</summary>
		static readonly float[] SeamOut = { 0.2f, 0.4f, 0.7f, 1.0f, 1.5f, 2.0f };
		/// <summary>CICaveSeam: how far to each side a walk goes (m, times the den's size); beside the way in by SeamFree m more
		/// than the arch's half width, a player under the hill is inside it.</summary>
		const float SeamSide = 8f, SeamFree = 0.6f, SeamDeep = 1f;
		/// <summary>CICaveSeam survey: every walk goes to its end and logs how far aside it got and the point furthest aside with the hill over it.</summary>
		static bool seamSurvey;

		[ConsoleCommand(name: "CICaveSeam", docs: "Dev, world (host, a test world 'CI ...'): every saved island with a lone bear den (ar_cave: the den's mouth walled by CaveTool.PlugOpening) - or those named a|b|c exactly - brought next to the raft in turn; at each den the player walks from in front of the arch sideways along the wall, both ways, starting 0.2-2.0 m out of it, and must never get under the hill's skin (CaveMountain) SeamDeep m or more out of the wall and more than SeamFree m beside the way in with a look into the hill from there (rays toward the wall 1.5 m past its plane beside the arch, or onto the den's shell from outside; the lintel's overhang over the doorway, looking into the den, is no gap - 12-07) (Crane Yard's slot between the hill and the den's wall, 12-06); and a walk straight in must get through (blocked: what stands in front, 0.2-2.6 m up, and the ground under the feet). part=k/n: only every n-th island from the k-th. survey: every walk to its end, logging how far aside it got and any pocket. CICaveSeam [survey] <names|*> [part=k/n]")]
		public static void CaveSeamCommand(string[] args)
		{
			var rest = new List<string>(args ?? new string[0]);
			int part = 0, parts = 1;
			string p = rest.FirstOrDefault(a => a.StartsWith("part=", StringComparison.Ordinal));
			if (p != null)
			{
				rest.Remove(p);
				string[] kn = p.Substring(5).Split('/');
				int k, n;
				if (kn.Length == 2 && int.TryParse(kn[0], out k) && int.TryParse(kn[1], out n) && n > 0 && k >= 1 && k <= n) { part = k - 1; parts = n; }
			}
			seamSurvey = rest.Remove("survey");
			string only = string.Join(" ", rest.ToArray()).Trim();
			if (only == "*") only = "";
			StartTest(CaveSeamRoutine(only, part, parts));
		}

		/// <summary>Has this saved island a lone den (a bear den with no cave.plug)?</summary>
		static bool SeamHasLoneDen(IslandFile f)
		{
			if (f == null || f.Objects == null) return false;
			foreach (var o in f.Objects)
			{
				if (o.Name != CaveTool.Room) continue;
				string plug;
				if (o.Props != null && o.Props.TryGetValue(ObjectProps.CavePlug, out plug) && !string.IsNullOrEmpty(plug)) continue;
				return true;
			}
			return false;
		}

		static IEnumerator CaveSeamRoutine(string only, int part, int parts)
		{
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail("cave seam: host, in a world"); yield break; }
			var kept = new System.Text.RegularExpressions.Regex("_[0-9a-f]{12}$");
			var names = new List<string>();
			foreach (string name in IslandSpawner.ListSavedIslands().OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
			{
				if (name.StartsWith("ci", StringComparison.OrdinalIgnoreCase) && only.Length == 0) continue;
				if (kept.IsMatch(name) || name.StartsWith(WorldRandomizer.ExtrasPrefix, StringComparison.OrdinalIgnoreCase)) continue;
				if (only.Length > 0 && !only.Split('|').Any(x => string.Equals(name, x.Trim(), StringComparison.OrdinalIgnoreCase))) continue;
				IslandFile f = null;
				try { f = IslandFile.Load(Path.Combine(DynamicIslands.assetpath, name + IslandFile.Extension)); } catch (Exception) { }
				if (SeamHasLoneDen(f)) names.Add(name);
			}
			names = names.Where((x, i) => i % parts == part).ToList();
			Log("Cave seam: saved islands with a lone den: " + names.Count + " (" + string.Join(", ", names.ToArray()) + ")");
			if (names.Count == 0) { Fail("cave seam: no saved island with a lone den" + (only.Length > 0 ? " called " + only : "")); yield break; }
			Network_Player me = RAPI.GetLocalPlayer();
			IslandWorldState.Entry oldPlay = playEntry;
			var seamed = new List<string>();
			var blockedIn = new List<string>();
			int n = 0, dens = 0, walks = 0;
			float start = Time.realtimeSinceStartup;
			foreach (string name in names)
			{
				n++;
				hbWhat = "cave seam " + name; hbProg++;
				var left = IslandWorldState.Islands.Where(x => string.Equals(x.HostName, name, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id).ToList();
				if (left.Count > 0) yield return RemoveIslandsAndWait(left);
				Vector3? spot = ScSpot(name, 400f, IslandSpawner.ElevationOf(name));
				if (!spot.HasValue) { Log("  " + n + " " + name + ": no open sea near the raft"); seamed.Add(name + " (not brought)"); continue; }
				var made = new List<IslandWorldState.Entry>();
				yield return ScBring(name, spot.Value, made);
				IslandWorldState.Entry e = made.LastOrDefault();
				if (e == null || e.Root == null) { Log("  " + n + " " + name + ": didn't come"); seamed.Add(name + " (didn't come)"); continue; }
				playEntry = e;
				yield return WaitIslandSettled(e, 0.5f, 6f);
				string noHill = null;
				yield return HillWait.For(() => e.Root, 120f, s => noHill = s);
				if (noHill != null) { Log("  " + n + " " + name + ": " + noHill); seamed.Add(name + " (" + noHill + ")"); if (e.Root != null) yield return SeamLeave(e); continue; }
				// (the walls come after the hill: PlugOpeningLater)
				List<GameObject> denObjs = null;
				for (float w = 0f; w < 15f; w += 0.25f)
				{
					denObjs = e.Root.GetComponentsInChildren<Transform>(true).Where(t => t.name == CaveTool.PlugName && t.parent != null).Select(t => t.parent.gameObject).Distinct().ToList();
					if (denObjs.Count > 0 && w >= 1f) break;
					yield return new WaitForSeconds(0.25f);
				}
				if (denObjs.Count == 0) { Log("  " + n + " " + name + ": no walled lone den in the world"); seamed.Add(name + " (no den wall)"); yield return SeamLeave(e); continue; }
				var lines = new List<string>();
				bool islandBad = false;
				int di = 0;
				foreach (GameObject den in denObjs)
				{
					di++; dens++;
					Vector3 at, outward, right; float half, size;
					if (!CaveTool.LoneMouth(den, out at, out outward, out right, out half, out size)) continue;
					Vector3 local = e.Root.transform.InverseTransformPoint(at);
					string denName = "den " + di + " (mouth at island " + local.x.ToString("F1") + " " + local.z.ToString("F1") + ", yaw " + den.transform.eulerAngles.y.ToString("F0") + ", size " + size.ToString("F2") + ")";
					float floor = PlaySurface(at, at.y + 2.5f, true);
					if (floor < 0.3f && e.Position.y < IslandSpawner.FlyingThreshold) { lines.Add(denName + ": mouth under the sea, not walked"); continue; }
					var sideOut = new List<string>();
					var survey = new List<string>();
					foreach (int s in new[] { 1, -1 })
					{
						string found = null;
						foreach (float d0 in SeamOut)
						{
							float d = d0 * Mathf.Max(0.5f, size);
							Vector3 from = at + outward * d, to = from + right * (s * SeamSide * size);
							string why = null; bool got = false; Vector3 end = Vector3.zero, reach = Vector3.zero;
							walks++;
							yield return SeamWalk(me, e, from, at.y + 2.5f, to, at, outward, right, half + SeamFree * size, (g, w, p, q) => { got = g; why = w; end = p; reach = q; });
							if (seamSurvey)
							{
								survey.Add((s > 0 ? "R" : "L") + d.ToString("F1") + ": reach " + Vector3.Dot(reach - at, right).ToString("F1") + (why != null ? " under to " + Vector3.Dot(end - at, right).ToString("F1") + "/" + Vector3.Dot(end - at, outward).ToString("F1") + "^" + SeamOver(why).ToString("F1") : ""));
								// (the first pocket a side found, and where the walk went under the hill: the cell there names the seam)
								if (why != null && found == null && Vector3.Dot(end - at, outward) >= 0.3f)
								{
									Vector3 lp = e.Root.transform.InverseTransformPoint(end);
									found = "";
									lines.Add(denName + " " + (s > 0 ? "R" : "L") + d.ToString("F1") + " pocket at island " + lp.x.ToString("F1") + " " + lp.z.ToString("F1") + ": " + why);
								}
								continue;
							}
							// (a pocket: under the hill's skin SeamDeep m and more out of the wall - right at the wall the dome's edge over the
							// arch's plane hangs a cell's width over it, 6-11 m up, with the wall under it: no way in)
							if (why != null && why.StartsWith("under the hill's skin", StringComparison.Ordinal) && Vector3.Dot(end - at, outward) >= SeamDeep * size)
							{
								Vector3 lp = e.Root.transform.InverseTransformPoint(end);
								string look = SeamLookIn(end, at, outward, right * s, half, SeamOver(why), den.transform);
								if (look == null) { lines.Add(denName + " " + (s > 0 ? "R" : "L") + d.ToString("F1") + " overhang shut (no look into the hill from under it, " + Vector3.Dot(end - at, outward).ToString("F1") + " m out, " + SeamOver(why).ToString("F1") + " m over the head)" + (why.IndexOf(" [", StringComparison.Ordinal) > 0 ? why.Substring(why.IndexOf(" [", StringComparison.Ordinal)) : "")); continue; }
								found = (s > 0 ? "right" : "left") + " side, " + d.ToString("F1") + " m out: at island " + lp.x.ToString("F1") + " " + lp.z.ToString("F1") + " (" + Vector3.Dot(end - at, right).ToString("F1") + " m aside, " + Vector3.Dot(end - at, outward).ToString("F1") + " m out of the wall) " + why + (look != null ? " - LOOK IN: " + look : "") + SeamColumn(end, e.Position.y) + " 1.5 m behind the wall:" + SeamColumn(end - outward * (Vector3.Dot(end - at, outward) + 1.5f), e.Position.y) + " trail:" + SeamTrail;
								break;
							}
						}
						if (found != null && !seamSurvey) sideOut.Add(found);
					}
					// (the way in stays open: straight in from 6 m out to 3 m past the wall)
					bool inOk = false; string inWhy = null; Vector3 inEnd = Vector3.zero;
					walks++;
					yield return SeamWalk(me, e, at + outward * (6f * size), at.y + 2.5f, at - outward * (3f * size), at, outward, right, float.PositiveInfinity, (g, w, p, q) => { inOk = g; inWhy = w; inEnd = q; });
					if (!inOk)
					{
						Vector3 lp = e.Root.transform.InverseTransformPoint(inEnd);
						blockedIn.Add(name + " " + denName);
						lines.Add(denName + ": WAY IN BLOCKED - stopped at island " + lp.x.ToString("F1") + " " + lp.z.ToString("F1") + " (" + Vector3.Dot(inEnd - at, outward).ToString("F1") + " m out of the wall)" + SeamBlocker(inEnd, -outward, at.y) + (inWhy != null ? " " + inWhy : ""));
						islandBad = true;
					}
					if (survey.Count > 0) lines.Add(denName + " survey: " + string.Join(", ", survey.ToArray()));
					if (sideOut.Count > 0) { islandBad = true; lines.Add(denName + ": INSIDE THE HILL - " + string.Join("; ", sideOut.ToArray())); }
					else lines.Add(denName + ": both sides shut" + (inOk ? ", way in open" : ""));
				}
				if (islandBad && !seamed.Contains(name)) seamed.Add(name);
				// (12-08: its hill's map, as CICaveCell writes it - what set each cell round the pocket)
				if (islandBad) foreach (CaveMountain cm in e.Root.GetComponentsInChildren<CaveMountain>()) System.IO.File.WriteAllText(System.IO.Path.Combine(DynamicIslands.assetpath, "cavemap_" + name + ".txt"), cm.LastMap ?? "");
				Log("  " + n + "/" + names.Count + " " + name + ": " + (islandBad ? "SEAM" : "ok"));
				foreach (string l in lines) Log("    " + l);
				yield return SeamLeave(e);
			}
			playEntry = oldPlay;
			string sum = names.Count + " island(s), " + dens + " lone den(s), " + walks + " walks, " + Took(start);
			if (seamed.Count == 0) Log("PASS: cave seam: " + sum + " - no way in between a den's wall and the hill");
			else Fail("cave seam: " + sum + " - " + seamed.Count + " island(s) with a way into the hill by a den's mouth or a shut way in: " + string.Join(", ", seamed.ToArray()));
		}

		/// <summary>CICaveSeam: what stops a walk at p going dir - the nearest thing in 2 m at knee, waist and head height, and the
		/// ground under it.</summary>
		static string SeamBlocker(Vector3 p, Vector3 dir, float floorY)
		{
			var sb = new System.Text.StringBuilder(" - in front (m up: what, m ahead):");
			RaycastHit? skin = null;
			for (float h = 0.2f; h < 2.7f; h += 0.3f)
			{
				float best = float.PositiveInfinity; string what = "-"; RaycastHit near = default(RaycastHit);
				foreach (RaycastHit r in Physics.RaycastAll(p + Vector3.up * h, dir, 2f, ~0, QueryTriggerInteraction.Ignore))
					if (r.distance < best && r.collider.GetComponentInParent<Network_Player>() == null) { best = r.distance; what = r.collider.name + " " + r.distance.ToString("F1"); near = r; }
				sb.Append(" " + h.ToString("F1") + ": " + what + ";");
				if (skin == null && near.collider != null && near.collider.GetComponentInParent<CaveMountain>() != null) skin = near;
			}
			// (12-07: the hill skin where it stands in the way - its height over the floor and what set its cell, as CICaveCell prints it)
			if (skin != null)
			{
				string t = skin.Value.collider.GetComponentInParent<CaveMountain>().CellText(new Vector3(skin.Value.point.x, 0f, skin.Value.point.z));
				if (t != null && t.IndexOf(" | ") > 0) t = t.Substring(0, t.IndexOf(" | "));
				sb.Append(" skin at " + (skin.Value.point.y - floorY).ToString("F2") + " m over the floor, its cell: " + (t ?? "none") + ";");
			}
			float g = float.NegativeInfinity; string gw = "none";
			foreach (RaycastHit r in Physics.RaycastAll(p + Vector3.up * 1f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
				if (r.point.y > g && r.collider.GetComponentInParent<Network_Player>() == null) { g = r.point.y; gw = r.collider.name; }
			sb.Append(" feet on " + gw + " " + (g - floorY).ToString("F2") + " m over the den's floor");
			return sb.ToString();
		}

		/// <summary>CICaveSeam look: from under an overhang, rays into the hill (toward the wall, and slanted away from the arch; a ray ending within the arch's width looks down the way in, not counted) at every
		/// half metre from the feet to the skin: the first one that gets 1.5 m and more past the wall's plane (or meets nothing in
		/// 15 m) is a look into the hill - a real gap; null when every ray stops at the wall or the rock.</summary>
		static string SeamLookIn(Vector3 p, Vector3 at, Vector3 outward, Vector3 aside, float half, float over, Transform den)
		{
			float top = Mathf.Min(over < 50f ? over + 1.6f : 6f, 12f);
			foreach (float k in new[] { 0f, 0.5f, 1f })
			{
				Vector3 dir = (-outward + aside * k).normalized;
				for (float h = 0.3f; h < top - 0.2f; h += 0.5f)
				{
					Vector3 o = p + Vector3.up * h;
					float best = float.PositiveInfinity; RaycastHit hit = default(RaycastHit);
					foreach (RaycastHit r in Physics.RaycastAll(o, dir, 15f, ~0, QueryTriggerInteraction.Ignore))
						if (r.distance < best && r.collider.GetComponentInParent<Network_Player>() == null) { best = r.distance; hit = r; }
					// (the den's own rock inside: the player stands in its doorway, looking into the den - not into the hill; its shell
					// seen from outside (no clear line from the face to the den's passage, 3 m in) is a look into the hill, 12-07)
					if (!float.IsInfinity(best) && hit.collider.transform.IsChildOf(den) && SeamDenInside(hit, at, outward)) continue;
					// (nothing met: inside a hollow hill the ray leaves through the skin's back; with back faces on it meets that
					// back - nothing even then is open air beside the hill (Saga Drift's beach under the berg), 12-07)
					if (float.IsInfinity(best) && !SeamBackWithin(o, dir, 15f)) continue;
					Vector3 stop = float.IsInfinity(best) ? o + dir * 15f : hit.point;
					float past = -Vector3.Dot(stop - at, outward);
					// (not through the arch: the ray's end beside it, out of the way in's width)
					// (12-25: and seen from the player's own eyes - a lump of the wall's rock 6 m up hung 0.4 m over a walker beside it, a ray from
					// up there started in the rock and met the den: a 'look in' nobody has, the wall solid in every picture, Rootweave's Den)
					if (past >= 1.5f && Vector3.Dot(stop - at, aside) > half + 0.3f && SeamSeen(p + Vector3.up * 0.7f, stop)) return (float.IsInfinity(best) ? "nothing in 15 m" : (past.ToString("F1") + " m past the wall, " + hit.collider.name)) + " at " + h.ToString("F1") + " m up, slant " + k.ToString("F1");
				}
			}
			return null;
		}

		/// <summary>CICaveSeam look: whether nothing (back faces counted, players not) stands between the eye and a point, up to 0.2 m before it.</summary>
		static bool SeamSeen(Vector3 eye, Vector3 stop)
		{
			Vector3 way = stop - eye;
			if (way.magnitude < 0.3f) return true;
			bool backs = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try { return !Physics.RaycastAll(eye, way.normalized, way.magnitude - 0.2f, ~0, QueryTriggerInteraction.Ignore).Any(r => r.collider.GetComponentInParent<Network_Player>() == null); }
			finally { Physics.queriesHitBackfaces = backs; }
		}

		/// <summary>CICaveSeam look: whether a ray meets anything within len with back faces counted (the hill's skin from inside).</summary>
		static bool SeamBackWithin(Vector3 o, Vector3 dir, float len)
		{
			bool backs = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
				foreach (RaycastHit r in Physics.RaycastAll(o, dir, len, ~0, QueryTriggerInteraction.Ignore))
					if (r.collider.GetComponentInParent<Network_Player>() == null) return true;
				return false;
			}
			finally { Physics.queriesHitBackfaces = backs; }
		}

		/// <summary>CICaveSeam look: whether a ray's hit on the den's own rock is a face of its inside - a clear line from just off
		/// the face to the den's passage 3 m in from the wall, 1.5 m up; its shell seen from outside has the den's rock between.</summary>
		static bool SeamDenInside(RaycastHit hit, Vector3 at, Vector3 outward)
		{
			Vector3 from = hit.point + hit.normal * 0.05f, to = at - outward * 3f + Vector3.up * 1.5f;
			Vector3 d = to - from;
			if (d.magnitude < 0.1f) return true;
			foreach (RaycastHit r in Physics.RaycastAll(from, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
				if (r.collider.GetComponentInParent<Network_Player>() == null && r.collider.GetComponentInParent<AI_NetworkBehaviour>() == null) return false;
			return true;
		}

		/// <summary>CICaveSeam: how high over the head the hill's skin was, from SeamInside's answer (99 under the ground or none read).</summary>
		static float SeamOver(string why)
		{
			int i = why == null ? -1 : why.IndexOf(" m over the head", StringComparison.Ordinal);
			if (i < 0) return 99f;
			int j = why.LastIndexOf('(', i);
			float v;
			return j >= 0 && float.TryParse(why.Substring(j + 1, i - j - 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 99f;
		}

		/// <summary>CICaveSeam: what stands over and under a pocket's spot (island heights): the feet, the ground there (cut or
		/// not), and every collider a ray down from 40 m over the feet meets - which of them the pocket's floor and roof are.</summary>
		static string SeamColumn(Vector3 p, float iy)
		{
			string ground = "none";
			foreach (Terrain t in Terrain.activeTerrains)
			{
				Vector3 tp = t.transform.position, sz = t.terrainData.size;
				if (p.x < tp.x || p.z < tp.z || p.x > tp.x + sz.x || p.z > tp.z + sz.z) continue;
				TerrainData td = t.terrainData;
				int hx = Mathf.Clamp((int)((p.x - tp.x) / sz.x * td.holesResolution), 0, td.holesResolution - 1), hz = Mathf.Clamp((int)((p.z - tp.z) / sz.z * td.holesResolution), 0, td.holesResolution - 1);
				ground = (t.SampleHeight(p) + tp.y - iy).ToString("F1") + (td.GetHoles(hx, hz, 1, 1)[0, 0] ? "" : " CUT");
			}
			// (both faces: what a one-sided floor under the feet is - '^' drawn facing up, 'v' facing down)
			bool backs = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			string[] hits;
			try
			{
				hits = Physics.RaycastAll(new Vector3(p.x, p.y + 40f, p.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)
					.Where(h => h.collider.GetComponentInParent<Network_Player>() == null).OrderBy(h => h.distance).Take(12)
					.Select(h => h.collider.name + (h.normal.y >= 0f ? "^" : "v") + " " + (h.point.y - iy).ToString("F1")).ToArray();
			}
			finally { Physics.queriesHitBackfaces = backs; }
			return " {column: feet " + (p.y - iy).ToString("F1") + ", ground " + ground + ", down: " + string.Join(", ", hits) + "}";
		}

		/// <summary>CICaveSeam: the player back on the raft and the island gone.</summary>
		static IEnumerator SeamLeave(IslandWorldState.Entry e)
		{
			OnRaftCommand();
			yield return new WaitForSeconds(0.3f);
			if (e != null) yield return RemoveIslandsAndWait(new List<int> { e.Id });
		}

		/// <summary>CICaveSeam: what the player at p stands in, or null - under the hill's skin or the ground, more than 'free' m
		/// to the side of the den's way in (the way in itself may have the hill's brow over it).</summary>
		static string SeamInside(Vector3 p, Vector3 at, Vector3 right, float free)
		{
			if (Mathf.Abs(Vector3.Dot(p - at, right)) < free) return null;
			Vector3 head = p + Vector3.up * 0.5f;
			bool backs = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
				foreach (RaycastHit h in Physics.RaycastAll(head, Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore))
					if (h.collider.name == CaveMountain.SkinName)
					{
						CaveMountain hill = h.collider.GetComponentInParent<CaveMountain>();
						// (12-07: is anything over the head drawn facing down - an overhang's underside, the den's rock - or is the skin only
						// seen from under, its top's back: one-sided, the rock over the head is not there and the hill's inside shows)
						Physics.queriesHitBackfaces = false;
						string roof = null;
						foreach (RaycastHit u in Physics.RaycastAll(head, Vector3.up, h.distance + 0.05f, ~0, QueryTriggerInteraction.Ignore))
							if (u.collider.GetComponentInParent<Network_Player>() == null && (roof == null || u.distance < float.Parse(roof.Substring(0, roof.IndexOf(' ')), System.Globalization.CultureInfo.InvariantCulture)))
								roof = u.distance.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " " + u.collider.name;
						Physics.queriesHitBackfaces = true;
						return "under the hill's skin (" + h.distance.ToString("F1") + " m over the head" + (hill != null ? ", " + hill.CellText(h.point) : "") + ")" + (roof != null ? " [roof seen from under: " + roof + "]" : " [NO ROOF from under: the skin's back]");
					}
			}
			finally { Physics.queriesHitBackfaces = backs; }
			foreach (Terrain t in Terrain.activeTerrains)
			{
				Vector3 tp = t.transform.position, sz = t.terrainData.size;
				if (p.x < tp.x || p.z < tp.z || p.x > tp.x + sz.x || p.z > tp.z + sz.z) continue;
				float gy = t.SampleHeight(p) + tp.y;
				if (gy > head.y + 1.5f) return "under the ground (" + (gy - p.y).ToString("F1") + " m of it over the feet)";
			}
			return null;
		}

		/// <summary>CICaveSeam: put on 'from' (on what is under 'below'), walk straight to 'to' with Raft's controller. done(got there,
		/// inside: SeamInside's answer the first time it isn't null - the walk stops unless surveying, where that was, where it ended).</summary>
		/// <summary>CICaveSeam: the last walk's track (SeamWalk): aside:feet over the mouth:what is under them.</summary>
		static string SeamTrail = "";

		static IEnumerator SeamWalk(Network_Player me, IslandWorldState.Entry e, Vector3 from, float below, Vector3 to, Vector3 at, Vector3 outward, Vector3 right, float free, Action<bool, string, Vector3, Vector3> done)
		{
			PersonController pc = me.PersonController;
			CharacterController cc = pc.controller;
			pc.SwitchControllerType(ControllerType.Ground);
			Vector3 start = from;
			start.y = PlaySurface(from, below, true) + 1.1f;
			// (12-08: no floor within 3 m under a walk along the den's front - the ground there stands over 'below' (Saga Drift's
			// berg rock 4 m over the den's floor 1.5 m out) and the walker was put under the island and walked the void under it:
			// a 'pocket' 7.4 m aside. No way along the front there to look for one; the way in (free = infinity) still walks)
			RaycastHit under;
			if (!float.IsInfinity(free) && !DownPastPlayers(start, 3f, out under))
			{
				SeamTrail = " no floor under the start";
				done(true, null, start, start);
				yield break;
			}
			// (points from the island: the world may shift by 1000 m when the player is far from its middle)
			Vector3 isl = e.Position;
			Vector3 relTo = to - isl, relAt = at - isl;
			PlayerMove.To(me, start);
			yield return new WaitForSeconds(0.4f);
			float stuck = 0f, total = 0f, most = ScFlat(from, to) / Mathf.Max(0.5f, pc.normalSpeed) * 2f + 3f;
			Vector3 last = me.transform.position;
			string firstWhy = null; Vector3 firstAt = Vector3.zero;
			// (where it went under the hill: the last point clear of it, any way aside - the hill's cell there names the seam)
			Vector3 clear = last; string entry = null;
			SeamTrail = ""; float trailNext = 0f;
			while (true)
			{
				Vector3 target = e.Position + relTo, mouth = e.Position + relAt;
				Vector3 now = me.transform.position;
				string inside = SeamInside(now, mouth, right, free);
				// (12-08: the walk's track - how far aside, the feet over the den's floor, what is under them - every 0.5 m)
				float asideNow = Mathf.Abs(Vector3.Dot(now - mouth, right));
				if (asideNow >= trailNext)
				{
					RaycastHit[] uh = Physics.RaycastAll(now + Vector3.up * 0.3f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
						.Where(h => h.collider.GetComponentInParent<Network_Player>() == null).OrderBy(h => h.distance).ToArray();
					SeamTrail += " " + asideNow.ToString("F1") + ":" + (now.y - mouth.y).ToString("F1") + ":" + (uh.Length > 0 ? uh[0].collider.name : "-");
					trailNext = asideNow + 0.5f;
				}
				if (entry == null)
				{
					if (SeamInside(now, mouth, right, 0f) == null) clear = now;
					else
					{
						CaveMountain hill = UnityEngine.Object.FindObjectsOfType<CaveMountain>().OrderBy(h => (h.transform.position - now).sqrMagnitude).FirstOrDefault();
						entry = " (went under it from " + Vector3.Dot(clear - mouth, right).ToString("F1") + " aside, " + Vector3.Dot(clear - mouth, (target - mouth).sqrMagnitude > 0f ? Vector3.Cross(right, Vector3.up) : Vector3.zero).ToString("F1") + " out" + (hill != null ? ": " + hill.CellText(clear) : "") + ")";
					}
				}
				if (inside != null && entry != null && !inside.EndsWith(")" + entry, StringComparison.Ordinal)) inside += entry;
				// (surveying: the inside point furthest aside)
				if (inside != null && (firstWhy == null || Mathf.Abs(Vector3.Dot(now - mouth, right)) > Mathf.Abs(Vector3.Dot(firstAt - mouth, right))))
				{
					firstWhy = inside; firstAt = now;
				}
				if (ScFlat(now, target) < 0.6f) { done(true, firstWhy, firstAt, now); yield break; }
				if (stuck > 0.8f || total > most) { done(false, firstWhy, firstAt, now); yield break; }
				KeepAlive(me);
				Vector3 dir = target - now; dir.y = 0f; dir.Normalize();
				Look(me, Quaternion.LookRotation(dir).eulerAngles.y, 0f);
				StandFall(pc);
				cc.Move(dir * pc.normalSpeed * Time.deltaTime);
				yield return null;
				Vector3 moved = me.transform.position;
				stuck = ScFlat(moved, last) < pc.normalSpeed * Time.deltaTime * 0.3f ? stuck + Time.deltaTime : 0f;
				last = moved;
				total += Time.deltaTime;
			}
		}
	}
}
