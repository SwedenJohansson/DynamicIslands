using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// 12-24: a library island's whole play done by the second player ("CIPlay <play> guest" on player 2, _ProjectDocs
	/// tools\\mpguest.ps1). The host brings the island and only watches; its quests must end the same on both.
	/// </summary>
	public static partial class DevTests
	{
		static IslandWorldState.Entry guestHostEntry;

		[ConsoleCommand(name: "CIPlayGuest", docs: "Dev, world, two players (mpguest.ps1): CIPlayGuest bring <island> (host: the island brought and kept, the crew's items of it taken) | state <island> (either: GUEST line - every quest's step and progress, done or not, the crew's items) | end (host: the island away)")]
		public static void PlayGuestCommand(string[] args) { StartTest(PlayGuestRoutine(args ?? new string[0])); }

		static IEnumerator PlayGuestRoutine(string[] a)
		{
			string what = a.Length > 0 ? a[0] : "", island = string.Join(" ", a.Skip(1).ToArray());
			if (!SmInTestWorld()) { Fail("play guest: in a test world 'CI ...'"); yield break; }
			if (what == "wounded")
			{
				// (12-28: Raft tells no one that a player healed, so a friend's health as counted here goes to 0 while they live)
				bool well = true; int others = 0;
				foreach (Network_Player p in Players.All)
				{
					if (p == null || p.IsLocalPlayer || p.Stats == null || p.Stats.stat_health == null) continue;
					others++;
					float was = p.Stats.stat_health.Value;
					Log("  the friend's health as counted here: " + was.ToString("F0") + " of " + p.Stats.stat_health.Max.ToString("F0") + ", down by Raft's own word: " + (p.PlayerScript != null && p.PlayerScript.IsDead));
					p.Stats.stat_health.Value = 0f;
					bool counted = GapWorld.LivingPlayers().Contains(p), down = Players.Down(p);
					p.Stats.stat_health.Value = p.Stats.stat_health.Max;
					Check(ref well, counted && !down, "a living friend whose health was counted down to 0 here still counts as a living player");
				}
				Check(ref well, others > 0, others + " other player(s) in the world");
				if (well) Log("PASS: play guest wounded"); else Fail("play guest wounded");
				yield break;
			}
			if (what == "bring" && Raft_Network.IsHost)
			{
				for (float wt = 0f; wt < 60f && !WorldDirector.WorldHandled; wt += Time.unscaledDeltaTime) yield return null;
				yield return EnsureAlive();
				guestHostEntry = null;
				var left = IslandWorldState.Islands.Where(x => string.Equals(x.HostName, island, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id).ToList();
				if (left.Count > 0) yield return RemoveIslandsAndWait(left);
				Vector3 raftWas = CustomIslandSpawner.RaftPosition ?? Vector3.zero, shiftWas = IslandWorldState.ShiftedBy;
				Vector3? spot = ScSpot(island, 400f, IslandSpawner.ElevationOf(island));
				// (the raft was moved 600 m on for it: until player 2's has followed - an island sent before that stood 600 m off
				// there, with its animals beside the host's - lg_09_side and lg_10_side, 12-28. Then the spot again: the world may have shifted)
				if (Flat((CustomIslandSpawner.RaftPosition ?? raftWas) - raftWas).magnitude > 100f || IslandWorldState.ShiftedBy != shiftWas)
				{
					yield return new WaitForSecondsRealtime(15f);
					spot = ScSpot(island, 400f, IslandSpawner.ElevationOf(island));
				}
				if (!spot.HasValue) { Fail("play guest: no open sea for '" + island + "'"); yield break; }
				var made = new List<IslandWorldState.Entry>();
				yield return ScBring(island, spot.Value, made);
				IslandWorldState.Entry e = made.LastOrDefault();
				if (e == null || e.Root == null) { Fail("play guest: '" + island + "' didn't come"); yield break; }
				foreach (StoryItemDef d in StoryItems.Of(IslandCache.PropsOf(e)))
				{
					if (StoryBook.Count(d.Id) > 0) StoryBook.Take(d.Id, StoryBook.Count(d.Id));
					if (StoryBook.FoundCount(d.Id) > 0) StoryBook.ForgetForTest(d.Id);
				}
				QuestRewards.ForgetIsland(e.HostName);
				guestHostEntry = e;
				DynamicIslands.instance.StartCoroutine(GuestHostStaysAlive(e));
				Log("PASS: play guest bring ('" + island + "' at " + e.Position.ToString("F0") + ")");
				yield break;
			}
			if (what == "state")
			{
				IslandWorldState.Entry e = IslandWorldState.Islands.FirstOrDefault(x => string.Equals(x.HostName, island, StringComparison.OrdinalIgnoreCase));
				if (e == null) { Fail("play guest state: no '" + island + "' here (" + SmRole + ")"); yield break; }
				yield return new WaitForSeconds(1f);
				var qs = new List<string>();
				for (int n = 0; n < QuestTracker.QuestsOf(e); n++)
				{
					IslandQuest q = QuestTracker.QuestOf(e, n);
					qs.Add((n + 1) + "=" + QuestTracker.StepOf(e, n) + "/" + (q.Exists ? q.Steps.Count : 0) + (QuestTracker.IsDone(e, n) ? " done" : ""));
				}
				string items = string.Join(",", StoryItems.Of(IslandCache.PropsOf(e)).Select(d => d.Id + "=" + StoryBook.Count(d.Id)).ToArray());
				Log("GUEST " + (Raft_Network.IsHost ? "host" : "client") + " quests " + string.Join(", ", qs.ToArray()) + " | items " + items);
				Log("PASS: play guest state");
				yield break;
			}
			if (what == "end" && Raft_Network.IsHost)
			{
				var ids = guestHostEntry != null ? new List<int> { guestHostEntry.Id } : new List<int>();
				guestHostEntry = null;
				if (ids.Count > 0) yield return RemoveIslandsAndWait(ids);
				Log("PASS: play guest end");
				yield break;
			}
			Fail("play guest: bring <island> or end (host), state <island>");
		}

		/// <summary>The host waits on its raft while player 2 plays: fed and whole, or it dies in a long play.</summary>
		static IEnumerator GuestHostStaysAlive(IslandWorldState.Entry e)
		{
			while (guestHostEntry == e && LoadSceneManager.IsGameSceneLoaded)
			{
				Network_Player me = RAPI.GetLocalPlayer();
				if (me != null) KeepAlive(me);
				yield return new WaitForSeconds(5f);
			}
		}

		/// <summary>Mode guest's island step: player 2's own copy, from the host's list; the player goes near and it loads.</summary>
		static IEnumerator GuestIsland(string island)
		{
			playEntry = null;
			IslandWorldState.Entry e = null;
			for (float w = 0f; w < 120f && (e == null || e.Root == null); w += 0.5f)
			{
				e = IslandWorldState.Islands.FirstOrDefault(x => string.Equals(x.HostName, island, StringComparison.OrdinalIgnoreCase));
				Network_Player me = RAPI.GetLocalPlayer();
				if (e != null && e.Root == null && me != null)
				{
					Vector3 off = me.transform.position - e.Position;
					off.y = 0f;
					if (off.magnitude > 300f) { Vector3 near = e.Position + off.normalized * 200f; near.y = 0.5f; PlayerMove.To(me, near); }
					KeepAlive(me);
				}
				yield return new WaitForSeconds(0.5f);
			}
			if (e != null && e.Root != null) playEntry = e;
		}
	}
}
