using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;
using SeaMon = DynamicIslands.Editor.SeaMonsters;

namespace DynamicIslands
{
	/// <summary>Two players: the giant sea monsters and the sea visitors are the same for both, and each player's hits count.</summary>
	public static partial class DevTests
	{
		static HashSet<string> mpsBefore;
		static readonly List<Block> mpsMade = new List<Block>();
		static int mpsKilled, mpsFloors;

		[ConsoleCommand(name: "CIRaftWhole", docs: "Dev, host: the raft takes no damage from now on (off: as always), for long two-player rounds nobody guards the raft in")]
		public static void RaftWholeCommand(string[] args)
		{
			IronRaft.TestWhole = args == null || args.Length == 0 || args[0].ToLowerInvariant() != "off";
			Log("PASS: raft whole " + (IronRaft.TestWhole ? "on" : "off") + ", " + StormSeas.Foundations().Count + " floors");
		}

		[ConsoleCommand(name: "CIRaftGone", docs: "Dev, in a world: CIRaftGone [remove] [seconds=20] - remove (host): every block of the raft is taken away, as sharks can do it; then how high the raft, its pivot and the player are, once a second (either player): what a raft without floors does to who counts as standing on it")]
		public static void RaftGoneCommand(string[] args) { StartTest(RaftGoneRoutine(args ?? new string[0])); }

		static IEnumerator RaftGoneRoutine(string[] args)
		{
			Raft raft = ComponentManager<Raft>.Value;
			if (raft == null) { Fail("raft gone: no raft"); yield break; }
			int seconds = 20;
			foreach (string a in args) { int n; if (int.TryParse(a, out n)) seconds = n; }
			if (args.Contains("remove"))
			{
				// (what stands on others first, the floors last)
				List<Block> all = BlockCreator.GetPlacedBlocks().Where(b => b != null && b.transform.IsChildOf(raft.transform)).OrderByDescending(b => b.transform.position.y).ToList();
				foreach (Block b in all) { try { if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); } catch (Exception e) { Log("  (a block: " + e.Message + ")"); } }
				yield return new WaitForSecondsRealtime(1f);
			}
			float low = float.MaxValue, high = float.MinValue;
			for (int i = 0; i < seconds; i++)
			{
				Network_Player me = RAPI.GetLocalPlayer();
				Transform pivot = SingletonGeneric<GameManager>.Singleton.lockedPivot;
				float y = pivot != null ? pivot.position.y : raft.transform.position.y;
				low = Mathf.Min(low, y); high = Mathf.Max(high, y);
				Log("RAFTGONE blocks " + raft.GetComponentsInChildren<Block>(false).Length + ", raft " + raft.transform.position.ToString("F1") + ", pivot " + (pivot != null ? pivot.position.ToString("F1") + " tilt " + Vector3.Angle(pivot.up, Vector3.up).ToString("F1") : "none") +
					", player " + (me != null ? me.transform.position.ToString("F1") + " under " + (me.transform.parent != null ? me.transform.parent.name : "nothing") + ", " + me.PersonController.controllerType : "none"));
				yield return new WaitForSecondsRealtime(1f);
			}
			Log("PASS: raft gone: the pivot between " + low.ToString("F1") + " and " + high.ToString("F1") + " m");
		}

		[ConsoleCommand(name: "CIMpSea", docs: "Dev, two players: the sea monsters and visitors in multiplayer - CIMpSea bring <octopus|whale|megalodon> [hold seconds] (host: options on, raft 5x5, one comes; MPSEA SIG), holds (either: it holds a floor; MPSEA HOLD, the same on both), rejoin (player 2 while it holds: a join reply brings it back holding the same floor), hit (player 2: ten strikes kill it), beaten (host: counted), left (either: it took its floors and left; MPSEA FLOORS), floors (host, after that: five fewer, the same ones; MPSEA FLOORS), visit <which> (host), seen <which> (player 2: the same kind and number), meat (either: the first hit gives 3 shark meat, the second none), done (host)")]
		public static void MpSeaCommand(string[] args)
		{
			string step = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "", what = args != null && args.Length > 1 ? args[1].ToLowerInvariant() : "";
			float n;
			if (args == null || args.Length < 3 || !float.TryParse(args[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n)) n = 40f;
			switch (step)
			{
				case "bring": StartTest(MpsBring(what.StartsWith("wh") ? 1 : what.StartsWith("me") ? 2 : 0, n)); break;
				case "holds": StartTest(MpsHolds()); break;
				case "rejoin": StartTest(MpsRejoin()); break;
				case "hit": StartTest(MpsHit()); break;
				case "beaten": StartTest(MpsBeaten()); break;
				case "left": StartTest(MpsLeft()); break;
				case "floors": StartTest(MpsFloors()); break;
				case "visit": StartTest(MpsVisit(SeaKind(new[] { what }))); break;
				case "seen": StartTest(MpsSeen(SeaKind(new[] { what }))); break;
				case "meat": StartTest(MpsMeat()); break;
				case "done": StartTest(MpsDone()); break;
				default: Fail("CIMpSea bring|holds|rejoin|hit|beaten|left|floors|visit|seen|meat|done"); break;
			}
		}

		static string MpsSig(SeaBeast b) { return b == null ? "MPSEA SIG none" : "MPSEA SIG " + SeaMon.Names[b.Kind] + " " + b.Number + " seed " + b.Seed + " need " + b.Need; }
		static string MpsHold(SeaBeast b) { return b == null ? "MPSEA HOLD none" : "MPSEA HOLD " + SeaMon.Names[b.Kind] + " " + b.Number + " floor " + b.FloorAt.ToString("F1") + " side " + b.Side + " bites " + b.Bites; }

		static IEnumerator MpsBring(int kind, float hold)
		{
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail("mp sea: bring on the host, in a world"); yield break; }
			if (mpsBefore == null) mpsBefore = new HashSet<string>(WorldOptions.Current);
			NightDanger.TestNight = false;
			WorldOptions.Set(new HashSet<string>(WorldOptions.Current) { WorldOptions.SeaMonsters });
			if (mpsMade.Count == 0 && !KrakenGrowRaft(RAPI.GetLocalPlayer(), mpsMade)) { Fail("mp sea: no raft"); yield break; }
			yield return new WaitForSeconds(2f);
			SeaMon.Reset();
			SeaMon.TestOpenSea = true; SeaMon.TestCircle = 3f; SeaMon.TestHold = hold;
			mpsKilled = SeaMon.Killed; mpsFloors = SeaFloors;
			Log("mp sea: " + SeaMon.Bring(kind));
			if (SeaMon.Current == null) { Fail("mp sea brought"); yield break; }
			Log(MpsSig(SeaMon.Current));
			Log("PASS: mp sea brought");
		}

		static IEnumerator MpsHolds()
		{
			yield return SeaUntil(() => SeaMon.Current != null && SeaMon.Current.State == SeaBeast.St.Hold, 60f);
			SeaBeast b = SeaMon.Current;
			bool ok = true;
			Check(ref ok, b != null && b.State == SeaBeast.St.Hold, "it holds a floor");
			Log(MpsSig(b));
			Log(MpsHold(b));
			if (ok) Log("PASS: mp sea holds"); else Fail("mp sea holds");
		}

		static IEnumerator MpsRejoin()
		{
			if (Raft_Network.IsHost) { Fail("mp sea: rejoin on player 2"); yield break; }
			string sig = MpsSig(SeaMon.Current), was = MpsHold(SeaMon.Current);
			int hits = SeaMon.Current != null ? SeaMon.Current.Hits : -1;
			SeaMon.Reset();
			yield return null;
			bool ok = true, gone = SeaMon.Current == null;
			IslandNetwork.Resync();
			yield return SeaUntil(() => SeaMon.Current != null, 30f);
			yield return new WaitForSeconds(1f);
			SeaBeast b = SeaMon.Current;
			Check(ref ok, gone && b != null && b.State == SeaBeast.St.Hold, "after the join reply player 2 has it again, " + (b != null ? b.State.ToString() : "none"));
			Check(ref ok, MpsSig(b) == sig && MpsHold(b) == was && b != null && b.Hits == hits, "the same one at the same floor: " + MpsHold(b));
			if (ok) Log("PASS: mp sea rejoined"); else Fail("mp sea rejoined");
		}

		static IEnumerator MpsHit()
		{
			SeaBeast b = SeaMon.Current;
			if (b == null || Raft_Network.IsHost) { Fail("mp sea: hit on player 2, with one out"); yield break; }
			int sent = 0;
			for (float t = Time.time + 30f; Time.time < t && b != null && !b.Over;)
			{
				Vector3 floor = b.Shape.Pivot.TransformPoint(b.FloorAt) + Vector3.up * 1.8f;
				Vector4 s = b.Spheres().OrderBy(x => (new Vector3(x.x, x.y, x.z) - floor).magnitude - x.w).First();
				if (SeaMon.TryHit(floor, new Vector3(s.x, s.y, s.z) - floor, 4f)) sent++;
				yield return new WaitForSeconds(0.4f);
			}
			bool ok = true;
			Check(ref ok, b != null && b.State == SeaBeast.St.Die && sent >= 10 && sent <= 12, "player 2's strikes killed it (" + sent + " sent, " + (b != null ? b.Hits : -1) + " counted)");
			if (ok) Log("PASS: mp sea hit"); else Fail("mp sea hit");
		}

		static IEnumerator MpsBeaten()
		{
			bool ok = true;
			yield return SeaUntil(() => SeaMon.Killed > mpsKilled, 5f);
			Check(ref ok, SeaMon.Killed == mpsKilled + 1 && SeaFloors == mpsFloors, "the host counted it beaten: " + SeaMon.LastEnd + ", floors " + mpsFloors + " -> " + SeaFloors);
			yield return SeaUntil(() => SeaMon.Current == null, 25f);
			Check(ref ok, SeaMon.Current == null, "and it is gone");
			if (ok) Log("PASS: mp sea beaten"); else Fail("mp sea beaten");
		}

		static IEnumerator MpsLeft()
		{
			yield return SeaUntil(() => SeaMon.Current != null, 20f);
			SeaBeast b = SeaMon.Current;
			yield return SeaUntil(() => b == null || b.State == SeaBeast.St.Leave, 170f);
			bool ok = true;
			Check(ref ok, b != null && b.State == SeaBeast.St.Leave && b.Bites == 3, "three attacks, then it leaves (" + (b != null ? b.State + ", " + b.Bites : "gone") + ")");
			yield return new WaitForSeconds(2f);
			Check(ref ok, SeaOnePiece(), "the raft is in one piece");
			Log(MpsFloorList());
			if (ok) Log("PASS: mp sea left"); else Fail("mp sea left");
		}

		static string MpsFloorList() { return "MPSEA FLOORS " + SeaFloors + " at " + string.Join(" ", StormSeas.Foundations().Where(f => f != null).Select(f => (long)f.ObjectIndex).OrderBy(x => x).Select(x => x.ToString()).ToArray()); }

		static IEnumerator MpsFloors()
		{
			if (!Raft_Network.IsHost) { Fail("mp sea: floors on the host"); yield break; }
			yield return SeaUntil(() => SeaMon.Current == null || SeaMon.Current.State == SeaBeast.St.Leave, 10f);
			bool ok = true;
			Check(ref ok, mpsFloors - SeaFloors == 5 && SeaMon.Killed == mpsKilled, "five floors taken on the host (" + mpsFloors + " -> " + SeaFloors + "), " + SeaMon.LastEnd);
			Log(MpsFloorList());
			if (ok) Log("PASS: mp sea floors"); else Fail("mp sea floors");
		}

		static IEnumerator MpsVisit(int kind)
		{
			if (!Raft_Network.IsHost) { Fail("mp sea: visit on the host"); yield break; }
			SeaMon.Reset();
			SeaVisitors.TestLand = false;
			Log("mp sea: " + SeaVisitors.Bring(kind, true));
			yield return new WaitForSeconds(1f);
			SeaVisit v = SeaVisitors.Current;
			Log("MPSEA VISIT " + (v != null ? v.Count + " " + SeaVisitors.Names[v.Kind] : "none"));
			if (v != null) Log("PASS: mp sea visit"); else Fail("mp sea visit");
		}

		static IEnumerator MpsSeen(int kind)
		{
			yield return SeaUntil(() => SeaVisitors.Current != null, 15f);
			yield return new WaitForSeconds(3f);
			SeaVisit v = SeaVisitors.Current;
			Log("MPSEA VISIT " + (v != null ? v.Count + " " + SeaVisitors.Names[v.Kind] : "none"));
			if (v != null && v.Kind == kind && v.Places().Count > 0) Log("PASS: mp sea seen"); else Fail("mp sea seen");
		}

		static IEnumerator MpsMeat()
		{
			Network_Player me = RAPI.GetLocalPlayer();
			SeaVisit v = SeaVisitors.Current;
			if (me == null || v == null) { Fail("mp sea: meat, with a visit here"); yield break; }
			bool ok = true;
			int start = me.Inventory.GetItemCount(SeaVisitors.Meat);
			for (int hit = 1; hit <= 2; hit++)
			{
				int was = SeaVisitors.Hits;
				for (float t = Time.time + 30f; Time.time < t && v != null && SeaVisitors.Hits == was;)
				{
					List<Vector4> balls = v.Balls();
					if (balls.Count > 0) { Vector3 at = new Vector3(balls[0].x, balls[0].y, balls[0].z); SeaMon.TryHit(at + Vector3.up * 2f, Vector3.down, 3f); }
					yield return new WaitForSeconds(0.2f);
				}
				Check(ref ok, SeaVisitors.Hits == was + 1 && me.Inventory.GetItemCount(SeaVisitors.Meat) - start == SeaVisitors.MeatCount, "hit " + hit + ": " + (me.Inventory.GetItemCount(SeaVisitors.Meat) - start) + " shark meat in all");
			}
			if (ok) Log("PASS: mp sea meat"); else Fail("mp sea meat");
		}

		static IEnumerator MpsDone()
		{
			SeaMon.Reset(); SeaVisitors.Reset();
			NightDanger.TestNight = null;
			if (mpsBefore != null) { WorldOptions.Set(mpsBefore); mpsBefore = null; }
			yield return new WaitForSeconds(1f);
			foreach (Block b in mpsMade) { try { if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); } catch { } }
			mpsMade.Clear();
			Log("PASS: mp sea done (" + WorldOptions.Describe() + ")");
		}
	}

	/// <summary>Tests: which floor of the raft goes, and what took it (12-28: the raft of the two-player world was gone after
	/// each round, with the unbreakable raft on). The first 20 only.</summary>
	[HarmonyLib.HarmonyPatch(typeof(BlockCreator), "RemoveBlock")]
	static class FloorGonePatch
	{
		static int said;

		static void Prefix(Block block)
		{
			try
			{
				if (block == null || said >= 20 || !block.name.Contains("Foundation")) return;
				said++;
				var by = new System.Diagnostics.StackTrace(1, false).GetFrames().Take(9).Select(f => f.GetMethod()).Where(m => m != null).Select(m => (m.DeclaringType != null ? m.DeclaringType.Name + "." : "") + m.Name).ToArray();
				Debug.Log("[CITEST] FLOOR GONE '" + block.name + "' at " + block.transform.position.ToString("F1") + ", health " + block.health.ToString("F0") + " by " + string.Join(" < ", by));
			}
			catch (System.Exception e) { Debug.Log("[CITEST] FLOOR GONE: " + e.Message); }
		}
	}
}
