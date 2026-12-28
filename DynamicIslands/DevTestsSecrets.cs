using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>CISecrets: a set of story items with its counter (of=), a quest that shows only once begun (quest2.secret), a boss
	/// that is whole again when it is left alone (boss.heal).</summary>
	public static partial class DevTests
	{
		const string SecretsIsland = "cisecrets", SecretsPiece = "ci-setpiece";

		[ConsoleCommand(name: "CISecrets", docs: "Dev, world 'CI ...' (host): the settings of 12-27 - a story item that is one of a set of 14 counts up and says so; a secret second quest is hidden from the skip button and the notebook until its first step is done, then goes on; a boss with boss.heal hurt past its phase keeps its wounds while a player is near and is whole, its phase and speed back, once left alone")]
		public static void SecretsCommand() { StartTest(SecretsRoutine()); }

		static IEnumerator SecretsRoutine()
		{
			string where = GwWhere("secrets");
			if (where != null) { Fail(where); yield break; }
			bool ok = true;
			var g = new GwIsland();
			yield return EnsureAlive();
			yield return PlaceableCatalog.EnsureLoaded(new List<string> { MapTypes.ArenaStake });
			IslandFile f = RfBossFile(SecretsIsland, 6363);
			IslandObject spot = f.Objects.FirstOrDefault(o => o.Props != null && BossPhases.Has(o.Props));
			Check(ref ok, spot != null, "the map type's beast has a phase");
			if (spot == null) { Fail("secrets"); yield break; }
			spot.Props[BossPhases.Heal] = "4";
			f.Props[StoryItems.Key] = SecretsPiece + "|CI set piece|quest:key|One of fourteen.|of=14";
			f.Props["quest.title"] = "CI open"; f.Props["quest.steps"] = "signal|ci-never|1|Never";
			f.Props["quest2.title"] = "CI secret"; f.Props["quest2.intro"] = "Now it shows."; f.Props["quest2.secret"] = "1";
			f.Props["quest2.steps"] = "signal|ci-go|1|Begin\nsignal|ci-on|1|Go on";
			yield return GwSpawnFile(g, f, SecretsIsland);
			IslandWorldState.Entry e = g.E;
			if (e == null) yield break;
			try
			{
				// the set
				int had = StoryBook.FoundCount(SecretsPiece);
				Check(ref ok, StoryItems.SetSize(SecretsPiece) == 14, "one of a set of 14 (" + StoryItems.SetSize(SecretsPiece) + ")");
				StoryBook.Give(SecretsPiece, 1); StoryBook.Give(SecretsPiece, 1);
				yield return new WaitForSeconds(0.5f);
				Check(ref ok, StoryBook.FoundCount(SecretsPiece) == had + 2 && StoryBook.Count(SecretsPiece) >= 2, "two found: " + StoryBook.FoundCount(SecretsPiece));
				StoryBook.Take(SecretsPiece, 1);
				Check(ref ok, StoryBook.FoundCount(SecretsPiece) == had + 2, "one used: still " + StoryBook.FoundCount(SecretsPiece) + " found");
				StoryItemDef d = StoryItemDef.Parse(StoryItemDef.Parse(f.Props[StoryItems.Key]).ToLine());
				Check(ref ok, d != null && d.Of == 14 && d.Description == "One of fourteen.", "its line is written and read the same");

				// the secret quest
				Check(ref ok, QuestTracker.QuestsOf(e) == 2 && QuestTracker.Hidden(e, 1) && !QuestTracker.Hidden(e, 0), "the second quest is hidden, the first isn't");
				Behaviours.SendSignal(e, "ci-go");
				float t0 = Time.realtimeSinceStartup;
				while (QuestTracker.StepOf(e, 1) == 0 && Time.realtimeSinceStartup - t0 < 6f) yield return new WaitForSeconds(0.25f);
				Check(ref ok, QuestTracker.StepOf(e, 1) == 1 && !QuestTracker.Hidden(e, 1), "begun: it is at step " + QuestTracker.StepOf(e, 1) + " and shows");
				Behaviours.SendSignal(e, "ci-on");
				t0 = Time.realtimeSinceStartup;
				while (!QuestTracker.IsDone(e, 1) && Time.realtimeSinceStartup - t0 < 6f) yield return new WaitForSeconds(0.25f);
				Check(ref ok, QuestTracker.IsDone(e, 1) && !QuestTracker.Hidden(e, 1) && !QuestTracker.IsDone(e, 0), "done, and the first is not");

				// the boss that heals alone
				yield return RfWaitBoss(e, 40f);
				CreatureSpawnPoint p = RfBossSpot(e);
				AI_NetworkBehaviour boss = RfBoss(p);
				Check(ref ok, boss != null, "the beast is there");
				if (boss == null) { Fail("secrets"); yield break; }
				float speed0 = CreatureSpawner.SpeedOf(boss);
				Network_Player me = RAPI.GetLocalPlayer();
				Vector3 home = me.transform.position;
				MovePlayerTo(boss.transform.position + new Vector3(9f, 0f, 0f));
				yield return new WaitForSeconds(0.5f);
				var r = new RfFight();
				yield return RfHitToPhase(boss, 0.17f, r);
				bool near = true;
				for (int i = 0; i < 12 && RfAlive(boss); i++)
				{
					if ((me.transform.position - boss.transform.position).magnitude > 24f) { MovePlayerTo(boss.transform.position + new Vector3(9f, 0f, 0f)); }
					KeepAlive(me);
					yield return new WaitForSeconds(0.5f);
					near &= RfShare(boss) < 0.99f;
				}
				Check(ref ok, near && BossPhases.InPhase(e, p), "with a player near it keeps its wounds (" + Mathf.RoundToInt(RfShare(boss) * 100f) + "%) and its phase");
				// (120 m up: nobody near, and the island stays)
				t0 = Time.realtimeSinceStartup;
				while (RfAlive(boss) && RfShare(boss) < 0.99f && Time.realtimeSinceStartup - t0 < 14f)
				{
					PlayerMove.To(me, boss.transform.position + Vector3.up * 120f);
					KeepAlive(me);
					yield return new WaitForSeconds(0.25f);
				}
				float took = Time.realtimeSinceStartup - t0;
				Check(ref ok, RfAlive(boss) && RfShare(boss) > 0.99f && took > 3f, "left alone it is whole again after " + took.ToString("0.0") + " s");
				Check(ref ok, !BossPhases.InPhase(e, p) && Mathf.Abs(CreatureSpawner.SpeedOf(boss) - speed0) < 0.02f, "its phase has not begun, its speed is x" + CreatureSpawner.SpeedOf(boss).ToString("0.##") + " again (x" + speed0.ToString("0.##") + ")");
				PlayerMove.To(me, home);
				KeepAlive(me);
				int started = BossPhases.Started;
				r = new RfFight();
				yield return RfHitToPhase(boss, 0.17f, r);
				Check(ref ok, BossPhases.Started == started + 1 && BossPhases.InPhase(e, p), "hurt again its phase comes again");
				RfKill(boss);
				yield return EnsureAlive();
			}
			finally
			{
				if (StoryBook.Count(SecretsPiece) > 0) StoryBook.Take(SecretsPiece, StoryBook.Count(SecretsPiece));
				GwDrop(g, SecretsIsland);
			}
			if (ok) Log("PASS: secrets"); else Fail("secrets");
		}
	}
}
