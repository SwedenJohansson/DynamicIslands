using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// Quest zones a player can really stand in (2026-12-21, The Drowned Gambit): a play's "zone X" puts the player in the zone, so a
	/// zone at the wrong height was never seen - Opening Move's "snake's belly" sat on the hill top over the tunnel and a player up
	/// there got the step, while one walking the tunnel never would have. Each zone with an id: a floor a player stands on (feet
	/// inside the sphere, 1.6 m free above) somewhere in it, or water it reaches (a swimmer gets there).
	/// </summary>
	public static partial class DevTests
	{
		static readonly IslandCheck ZoneFloorCheck = new IslandCheck { Label = "zone floors", File = "zonefloor", Pass = "every quest zone has a floor a player stands on inside it", Measure = ZoneFloorProblems };

		[ConsoleCommand(name: "CIZoneFloorIslands", docs: "Dev, world (host, a test world 'CI ...'): saved islands brought next to the raft one by one: every trigger zone with an id has a floor a player can stand on inside its sphere (feet in it, 1.6 m free above) or reaches the sea - a zone a player can't get into, or gets from the wrong place (on a hill over a tunnel). <which> as CIGroundIslands. Results in Mods\\DynamicIslands\\zonefloor_islands.txt. CIZoneFloorIslands <which> [most] [skip]")]
		public static void ZoneFloorIslandsCommand(string[] args) { IslandsCheck(args, ZoneFloorCheck); }

		[ConsoleCommand(name: "CIZoneFloorWorld", docs: "Dev, in a world: CIZoneFloorIslands on the loaded custom islands. Results in Mods\\DynamicIslands\\zonefloor_world.txt. CIZoneFloorWorld [part of the island name]")]
		public static void ZoneFloorWorldCommand(string[] args) { WorldCheck(args, ZoneFloorCheck); }

		static List<string> ZoneFloorProblems(IslandWorldState.Entry e, out int count)
		{
			var lines = new List<string>();
			Physics.SyncTransforms();
			int mask = reachMask == 0 ? ~0 : reachMask;
			List<TriggerZone> zones = e.Root.GetComponentsInChildren<TriggerZone>(true).Where(z => !string.IsNullOrEmpty(z.Id)).ToList();
			count = zones.Count;
			foreach (TriggerZone z in zones)
			{
				Vector3 c = z.transform.position;
				float r = Mathf.Max(0.3f, z.Radius);
				// (the sea: a swimmer is anywhere in it - an air pocket or a dive zone is reached so)
				if (c.y - r < 0.3f) continue;
				float step = Mathf.Clamp(r / 4f, 0.4f, 2f);
				bool ok = false;
				for (float dx = -r; dx <= r + 0.01f && !ok; dx += step)
					for (float dz = -r; dz <= r + 0.01f && !ok; dz += step)
					{
						if (dx * dx + dz * dz > r * r) continue;
						Vector3 top = c + new Vector3(dx, r + 0.2f, dz);
						foreach (RaycastHit h in Physics.RaycastAll(top, Vector3.down, 2f * r + 0.4f, mask, QueryTriggerInteraction.Ignore))
						{
							if (h.normal.y < 0.5f || (h.point - c).sqrMagnitude > r * r) continue;
							Vector3 feet = h.point + Vector3.up * 0.05f;
							if (Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.55f, 0.3f, mask, QueryTriggerInteraction.Ignore)) continue;
							ok = true; break;
						}
					}
				if (!ok) lines.Add("  " + At(e, c) + " zone '" + z.Id + "' (" + z.name + ") r=" + F1(r) + (z.gameObject.activeInHierarchy ? "" : " hidden") + ": no floor a player stands on inside it");
			}
			return lines;
		}
	}
}
