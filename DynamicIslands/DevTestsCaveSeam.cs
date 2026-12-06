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
		static readonly float[] SeamOut = { 0.2f, 0.4f, 0.6f, 0.8f, 1.0f, 1.2f, 1.4f, 1.6f, 1.8f, 2.0f, 2.3f, 2.6f };
		/// <summary>CICaveSeam: how far to each side a walk goes (m, times the den's size); beside the way in by SeamFree m more
		/// than the arch's half width, a player under the hill is inside it.</summary>
		const float SeamSide = 8f, SeamFree = 0.6f;

		[ConsoleCommand(name: "CICaveSeam", docs: "Dev, world (host, a test world 'CI ...'): every saved island with a lone bear den (ar_cave: the den's mouth walled by CaveTool.PlugOpening) - or those whose name holds one of a|b|c - brought next to the raft in turn; at each den the player walks from in front of the arch sideways along the wall, both ways, starting 0.2-2.6 m out of it, and must never get under the hill's skin (CaveMountain) or the ground more than SeamFree m beside the way in (Crane Yard's slot between the hill and the den's wall, 12-06); and a walk straight in must get through. part=k/n: only every n-th island from the k-th. CICaveSeam <names|*> [part=k/n]")]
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
					foreach (int s in new[] { 1, -1 })
					{
						string found = null;
						foreach (float d0 in SeamOut)
						{
							float d = d0 * Mathf.Max(0.5f, size);
							Vector3 from = at + outward * d, to = from + right * (s * SeamSide * size);
							string why = null; bool got = false; Vector3 end = Vector3.zero;
							walks++;
							yield return SeamWalk(me, e, from, at.y + 2.5f, to, at, outward, right, half + SeamFree * size, (g, w, p) => { got = g; why = w; end = p; });
							if (why != null)
							{
								Vector3 lp = e.Root.transform.InverseTransformPoint(end);
								found = (s > 0 ? "right" : "left") + " side, " + d.ToString("F1") + " m out: " + why + " at island " + lp.x.ToString("F1") + " " + lp.z.ToString("F1") + " (" + Vector3.Dot(end - at, right).ToString("F1") + " m aside, " + Vector3.Dot(end - at, outward).ToString("F1") + " m out of the wall)";
								break;
							}
						}
						if (found != null) sideOut.Add(found);
					}
					// (the way in stays open: straight in from 6 m out to 3 m past the wall)
					bool inOk = false; string inWhy = null; Vector3 inEnd = Vector3.zero;
					walks++;
					yield return SeamWalk(me, e, at + outward * (6f * size), at.y + 2.5f, at - outward * (3f * size), at, outward, right, float.PositiveInfinity, (g, w, p) => { inOk = g; inWhy = w; inEnd = p; });
					if (!inOk)
					{
						Vector3 lp = e.Root.transform.InverseTransformPoint(inEnd);
						blockedIn.Add(name + " " + denName);
						lines.Add(denName + ": WAY IN BLOCKED - stopped at island " + lp.x.ToString("F1") + " " + lp.z.ToString("F1") + " (" + Vector3.Dot(inEnd - at, outward).ToString("F1") + " m out of the wall)");
						islandBad = true;
					}
					if (sideOut.Count > 0) { islandBad = true; lines.Add(denName + ": INSIDE THE HILL - " + string.Join("; ", sideOut.ToArray())); }
					else lines.Add(denName + ": both sides shut" + (inOk ? ", way in open" : ""));
				}
				if (islandBad && !seamed.Contains(name)) seamed.Add(name);
				Log("  " + n + "/" + names.Count + " " + name + ": " + (islandBad ? "SEAM" : "ok"));
				foreach (string l in lines) Log("    " + l);
				yield return SeamLeave(e);
			}
			playEntry = oldPlay;
			string sum = names.Count + " island(s), " + dens + " lone den(s), " + walks + " walks, " + Took(start);
			if (seamed.Count == 0) Log("PASS: cave seam: " + sum + " - no way in between a den's wall and the hill");
			else Fail("cave seam: " + sum + " - " + seamed.Count + " island(s) with a way into the hill by a den's mouth or a shut way in: " + string.Join(", ", seamed.ToArray()));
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
						return "under the hill's skin (" + h.distance.ToString("F1") + " m over the head" + (hill != null ? ", " + hill.CellText(h.point) : "") + ")";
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
		/// inside: SeamInside's answer the first time it isn't null - the walk stops, where it ended).</summary>
		static IEnumerator SeamWalk(Network_Player me, IslandWorldState.Entry e, Vector3 from, float below, Vector3 to, Vector3 at, Vector3 outward, Vector3 right, float free, Action<bool, string, Vector3> done)
		{
			PersonController pc = me.PersonController;
			CharacterController cc = pc.controller;
			pc.SwitchControllerType(ControllerType.Ground);
			Vector3 start = from;
			start.y = PlaySurface(from, below, true) + 1.1f;
			// (points from the island: the world may shift by 1000 m when the player is far from its middle)
			Vector3 isl = e.Position;
			Vector3 relTo = to - isl, relAt = at - isl;
			PlayerMove.To(me, start);
			yield return new WaitForSeconds(0.4f);
			float stuck = 0f, total = 0f, most = ScFlat(from, to) / Mathf.Max(0.5f, pc.normalSpeed) * 2f + 3f;
			Vector3 last = me.transform.position;
			while (true)
			{
				Vector3 target = e.Position + relTo, mouth = e.Position + relAt;
				Vector3 now = me.transform.position;
				string inside = SeamInside(now, mouth, right, free);
				if (inside != null) { done(false, inside, now); yield break; }
				if (ScFlat(now, target) < 0.6f) { done(true, null, now); yield break; }
				if (stuck > 0.8f || total > most) { done(false, null, now); yield break; }
				KeepAlive(me);
				Vector3 dir = target - now; dir.y = 0f; dir.Normalize();
				Look(me, Quaternion.LookRotation(dir).eulerAngles.y, 0f);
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
