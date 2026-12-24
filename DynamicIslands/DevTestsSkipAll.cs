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
	/// 12-24: "Skip current quest step" pressed on every step of every quest of an island, side quests too (a play's modes
	/// skips and skips2 only skip steps of the first quest): each press moves its quest on, and every quest ends done.
	/// </summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CISkipAll", docs: "Dev, world (host, a test world 'CI ...'): CISkipAll <island> - brings the island and skips every step of every quest of it, as the Skip current quest step button does; each skip must move its quest on without an error, and every quest end done")]
		public static void SkipAllCommand(string[] args) { StartTest(SkipAllRoutine(string.Join(" ", args ?? new string[0]))); }

		static IEnumerator SkipAllRoutine(string island)
		{
			for (float t = 0; t < 90 && !(LoadSceneManager.IsGameSceneLoaded && Raft_Network.IsHost); t += 1) yield return new WaitForSecondsRealtime(1);
			if (!IsTestWorld() || !Raft_Network.IsHost) { Fail("skip all: host, in a test world 'CI ...'"); yield break; }
			for (float wt = 0f; wt < 60f && !WorldDirector.WorldHandled; wt += Time.unscaledDeltaTime) yield return null;
			yield return EnsureAlive();
			var left = IslandWorldState.Islands.Where(x => string.Equals(x.HostName, island, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id).ToList();
			if (left.Count > 0) yield return RemoveIslandsAndWait(left);
			Vector3? spot = ScSpot(island, 400f, IslandSpawner.ElevationOf(island));
			if (!spot.HasValue) { Fail("skip all " + island + ": no open sea for it"); yield break; }
			var made = new List<IslandWorldState.Entry>();
			yield return ScBring(island, spot.Value, made);
			IslandWorldState.Entry e = made.LastOrDefault();
			if (e == null || e.Root == null) { Fail("skip all " + island + ": it didn't come"); yield break; }
			yield return WaitIslandSettled(e, 0.5f, 3f);
			foreach (StoryItemDef d in StoryItems.Of(IslandCache.PropsOf(e)))
			{
				if (StoryBook.Count(d.Id) > 0) StoryBook.Take(d.Id, StoryBook.Count(d.Id));
				if (StoryBook.FoundCount(d.Id) > 0) StoryBook.ForgetForTest(d.Id);
			}
			var errors = new List<string>();
			Application.LogCallback hear = (text, trace, type) => { if (type == LogType.Exception && errors.Count < 5) errors.Add(text.Split('\n')[0]); };
			Application.logMessageReceived += hear;
			bool ok = true;
			int quests = QuestTracker.QuestsOf(e), skipped = 0;
			try
			{
				for (int n = 0; n < quests; n++)
				{
					IslandQuest q = QuestTracker.QuestOf(e, n);
					if (!q.Exists) continue;
					for (int guard = 0; guard < 60 && !QuestTracker.IsDone(e, n); guard++)
					{
						hbWhat = "skip all " + island; hbStep = n * 100 + guard; hbProg++;
						KeepAlive(RAPI.GetLocalPlayer());
						int step = QuestTracker.StepOf(e, n);
						bool did = QuestSkip.Skip(e, n, step);
						yield return new WaitForSeconds(0.8f);
						int now = QuestTracker.StepOf(e, n);
						if (!did || now <= step)
						{
							Check(ref ok, false, "quest " + (n + 1) + " '" + q.Title + "' step " + (step + 1) + " of " + q.Steps.Count + " (" + q.Steps[Math.Min(step, q.Steps.Count - 1)].Type + " " + q.Steps[Math.Min(step, q.Steps.Count - 1)].Target + ") did not move on when skipped");
							break;
						}
						skipped++;
					}
					Check(ref ok, QuestTracker.IsDone(e, n), "quest " + (n + 1) + " '" + q.Title + "' done after skipping its " + q.Steps.Count + " steps");
				}
				yield return new WaitForSeconds(2f);
			}
			finally { Application.logMessageReceived -= hear; }
			Check(ref ok, errors.Count == 0, "no errors while skipping" + (errors.Count > 0 ? ": " + string.Join(" / ", errors.ToArray()) : ""));
			ScRemove(made);
			OnRaftCommand();
			if (ok) Log("PASS: skip all " + island + " (" + quests + " quests, " + skipped + " skips)"); else Fail("skip all " + island);
		}
	}
}
