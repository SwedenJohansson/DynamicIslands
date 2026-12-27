using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>What haunts a ghost raft (GhostRafts, user 2026-12-27): its ghost comes when a player boards, stays with the raft and
	/// strikes; its small area plays a scream without a picture, once for each player. Each game tests its own player.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIGhostAboard", docs: "Dev, in a 'CI ...' world: the ghost and the scream on a ghost raft. CIGhostAboard solo [small|medium|large] = (host) all of it, on one of each size | make <size> = (host) brings one | board = (either) this player stands on its deck: the ghost comes, stays with the raft, strikes | scream = (either) this player walks into its scream area: heard once, no picture; 'scream again' after the world was loaded again: not heard any more | end = (either) forgotten here; the host takes it away")]
		public static void GhostAboardCommand(string[] args) { StartTest(GhostAboardRoutine(args ?? new string[0])); }

		static IslandWorldState.Entry GaRaft() { return IslandWorldState.Islands.LastOrDefault(x => (x.HostName ?? "").StartsWith(CustomIslandSpawner.GeneratedPrefix + GhostRafts.TypeName + "-7")); }

		static IEnumerator GhostAboardRoutine(string[] a)
		{
			string what = a.Length > 0 ? a[0] : "", role = Raft_Network.IsHost ? "host" : "client";
			if (!SmInTestWorld()) { Fail("ghost aboard: in a test world 'CI ...'"); yield break; }
			yield return EnsureAlive();
			if (!gaListens) { gaListens = true; ScareZone.Shown += z => { if (z.ScreamOnly) gaHeard++; }; }
			bool ok = true;
			Action<bool, string> check = (c, text) => Check(ref ok, c, "ghost raft (" + role + "): " + text);
			if (what == "solo" && Raft_Network.IsHost)
			{
				foreach (string size in GhostRafts.SizeNames.Where(s => a.Length < 2 || a.Skip(1).Contains(s)))
				{
					Log("GHOSTABOARD " + size);
					yield return GaMake(size, check);
					if (GaRaft() == null) continue;
					yield return GaBoard(check, "gr_" + size);
					yield return GaScream(check);
					yield return GaEnd(check);
				}
			}
			else if (what == "make" && a.Length > 1 && Raft_Network.IsHost) yield return GaMake(a[1], check);
			else if (what == "board") yield return GaBoard(check, "gr_" + role);
			else if (what == "scream") yield return GaScream(check, a.Contains("again"));
			else if (what == "end") yield return GaEnd(check);
			else { Fail("ghost aboard: solo [size] | make <size> | board | scream | end"); yield break; }
			if (ok) Log("PASS: ghost aboard " + string.Join(" ", a) + " (" + role + ")"); else Fail("ghost aboard " + string.Join(" ", a) + " (" + role + ")");
		}

		static IEnumerator GaMake(string sizeName, Action<bool, string> check)
		{
			int size = Array.IndexOf(GhostRafts.SizeNames, sizeName), seed = 700000;
			if (size < 0 || !CustomIslandSpawner.RaftPosition.HasValue) { check(false, "no size '" + sizeName + "', or no raft"); yield break; }
			while (GhostRafts.SizeOf(seed) != size) seed++;
			var s = new IslandGenSettings { Seed = seed, Height = 2f, Radius = 26f };
			string name = CustomIslandSpawner.GeneratedPrefix + GhostRafts.TypeName + "-" + seed;
			QuestRewards.ForgetIsland(name);
			IslandFile f = MapTypes.Create(MapTypes.Get(GhostRafts.TypeName), s, 0f, name);
			f.Save(IslandSpawner.PathFor(name));
			Vector3? spot = CustomIslandSpawner.FindClearSpot(CustomIslandSpawner.RaftPosition.Value, 40f, 400f);
			if (!spot.HasValue) { check(false, "no open sea near the raft"); yield break; }
			yield return DynamicIslands.instance.SpawnIslandFile(name, spot.Value, true);
			IslandWorldState.Entry e = GaRaft();
			if (e == null || e.Root == null) { check(false, sizeName + ": not brought"); yield break; }
			yield return new WaitForSeconds(4f);
			CreatureSpawnPoint[] spots = e.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).Where(p => p.Kind != null && p.Kind.Label == "Ghost").ToArray();
			ScareZone[] zones = e.Root.GetComponentsInChildren<ScareZone>(true);
			check(spots.Length == (size == GhostRafts.Large ? 2 : 1), sizeName + ": " + spots.Length + " ghost spot(s)");
			check(zones.Length == 1 && zones[0].ScreamOnly && zones[0].Picture == "ghost" && zones[0].Radius == GhostRafts.ScreamRadius && zones[0].GetComponentsInChildren<Renderer>(true).Length == 0, sizeName + ": one scream area, without a picture, nothing to see of it");
			check(spots.All(p => p.Spawned.Count(x => x != null) == 0), sizeName + ": no ghost before anybody is aboard");
			Log("DECKISLAND " + e.HostName);
		}

		/// <summary>The raft as this machine has it; far from it, on the joined player's side, it loads only when they are near.</summary>
		static IEnumerator GaNear(Action<bool, string> check, Action<IslandWorldState.Entry> result)
		{
			IslandWorldState.Entry e = GaRaft();
			Network_Player me = RAPI.GetLocalPlayer();
			if (e == null || me == null) { check(false, "no ghost raft of this test here"); yield break; }
			if (e.Root == null) PlayerMove.To(me, e.Position + Vector3.up * 30f);
			for (float t = 0f; t < 40f && (e.Root == null || e.Loading); t += 0.25f) { yield return new WaitForSeconds(0.25f); KeepAlive(me); }
			if (e.Root == null) { check(false, "it did not load"); yield break; }
			result(e);
		}

		/// <summary>The clear place of the deck (only the sky over it) that is farthest from the scream's area.</summary>
		static Vector3 GaDeck(IslandWorldState.Entry e, Vector3 from)
		{
			Vector3 best = e.Position + Vector3.up * 3f; float far = -1f;
			foreach (BoxCollider d in e.Root.GetComponentsInChildren<BoxCollider>(true).Where(x => x.name == "CustomIslands_Deck"))
				for (int i = 0; i < 81; i++)
				{
					Bounds b = d.bounds;
					Vector3 top = new Vector3(Mathf.Lerp(b.min.x + 0.4f, b.max.x - 0.4f, i % 9 / 8f), b.max.y, Mathf.Lerp(b.min.z + 0.4f, b.max.z - 0.4f, i / 9 / 8f));
					RaycastHit hit;
					if (!Physics.Raycast(top + Vector3.up * 6f, Vector3.down, out hit, 7f, ~0, QueryTriggerInteraction.Ignore) || hit.collider != d) continue;
					float m = FlatDistance(top, from);
					if (m > far) { far = m; best = top; }
				}
			return best;
		}

		static IEnumerator GaBoard(Action<bool, string> check, string picture)
		{
			IslandWorldState.Entry e = null;
			yield return GaNear(check, x => e = x);
			if (e == null) yield break;
			Network_Player me = RAPI.GetLocalPlayer();
			TriggerZone zone = e.Root.GetComponentsInChildren<TriggerZone>(true).FirstOrDefault(z => z.Id == GhostRafts.GhostZone);
			ScareZone scream = e.Root.GetComponentsInChildren<ScareZone>(true).FirstOrDefault();
			if (zone == null || scream == null) { check(false, "its zone or its scream area is missing here"); yield break; }
			Vector3 deck = GaDeck(e, scream.transform.position);
			int heardBefore = gaHeard;
			PlayerMove.To(me, deck + Vector3.up * 1.1f);
			Func<List<MonsterBody>> ghosts = () => MonsterBody.All.Where(b => b != null && !b.Dead && b.Kind.Name == "Ghost" && FlatDistance(b.transform.position, zone.transform.position) < zone.Radius + 15f).ToList();
			float came = -1f;
			for (float t = 0f; t < 25f && came < 0f; t += 0.25f) { yield return new WaitForSeconds(0.25f); KeepAlive(me); if (ghosts().Count > 0) came = t; }
			int want = e.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).Count(p => p.Kind != null && p.Kind.Label == "Ghost");
			check(came >= 0f, "a ghost comes when a player is aboard (after " + came.ToString("F1") + " s)");
			if (came < 0f) yield break;
			// Stands still for 15 to 35 s, put back when knocked off the deck: the ghosts drift about on it and strike
			var all = new HashSet<MonsterBody>(); var landed = new Dictionary<MonsterBody, int>();
			float outside = 0f, low = 99f, high = -99f; int acts = 0, hits = 0, off = 0; bool shot = false; var last = new Dictionary<MonsterBody, int>();
			for (float start = Time.time; Time.time < start + (acts > 2 && hits > 0 && all.Count == want ? 15f : 35f);)
			{
				yield return null;
				KeepAlive(me);
				if (me.FeetPosition.y < deck.y - 0.6f || FlatDistance(me.FeetPosition, deck) > 2.5f) { off++; PlayerMove.To(me, deck + Vector3.up * 1.1f); }
				foreach (MonsterBody b in ghosts())
				{
					int was; if (all.Add(b)) { landed[b] = b.Landed; last[b] = -1; }
					outside = Mathf.Max(outside, FlatDistance(b.transform.position, zone.transform.position) - zone.Radius);
					low = Mathf.Min(low, b.transform.position.y - deck.y); high = Mathf.Max(high, b.transform.position.y - deck.y);
					was = last[b]; last[b] = b.Act;
					if (b.Act >= 0 && b.Act != was) acts++;
					if (b.Landed > landed[b]) { hits += b.Landed - landed[b]; landed[b] = b.Landed; }
					LookAt(me, b.Middle);
					if (!shot && b.Act >= 0 && b.ActTime > 0.5f) { shot = true; Vector3 mid = b.Middle; yield return CameraShot(mid + (mid - zone.transform.position).normalized * 0.1f + Quaternion.Euler(0f, 200f, 0f) * Vector3.forward * 6f + Vector3.up * 1.5f, mid, picture); }
				}
			}
			check(all.Count == want, all.Count + " ghost(s) aboard of " + want);
			check(outside < 0.3f, "they stay with the raft (" + outside.ToString("F2") + " m past their zone of " + zone.Radius.ToString("F0") + " m)");
			check(low > -0.5f && high < 1.6f, "they drift over its deck (" + low.ToString("F2") + " to " + high.ToString("F2") + " m over the planks)");
			check(acts > 0 && hits > 0, "they strike: " + acts + " attacks, " + hits + " hit a player who stood still (put back on the deck " + off + " times)");
			check(gaHeard == heardBefore, "no scream away from its area");
		}

		/// <summary>Screams heard on this machine in this test.</summary>
		static int gaHeard;
		static bool gaListens;

		static IEnumerator GaScream(Action<bool, string> check, bool again = false)
		{
			IslandWorldState.Entry e = null;
			yield return GaNear(check, x => e = x);
			if (e == null) yield break;
			Network_Player me = RAPI.GetLocalPlayer();
			ScareZone area = e.Root.GetComponentsInChildren<ScareZone>(true).FirstOrDefault();
			if (area == null) { check(false, "no scream area here"); yield break; }
			Vector3 deck = GaDeck(e, area.transform.position), at = new Vector3(area.transform.position.x, deck.y, area.transform.position.z);
			Vector3 beside = at + new Vector3(deck.x - at.x, 0f, deck.z - at.z).normalized * 1f;
			bool wanted = ScareZone.Enabled, picture = false, played = false;
			int before = gaHeard;
			Func<Vector3, float, IEnumerator> stand = (to, seconds) => GaStand(me, to, seconds, () => { picture |= ScareScreen.Showing; played |= ScareScream.Playing; });
			if (again)
			{
				ScareZone.Enabled = true;
				yield return stand(at, 3f);
				check(!played && !picture && gaHeard == before, "heard before the world was loaded again: not a second time");
				ScareZone.Enabled = wanted;
				OnRaftCommand();
				yield break;
			}
			yield return stand(deck, 1f);
			check(!played, "nothing to hear at the other end of the deck (" + FlatDistance(deck, at).ToString("F1") + " m from the area)");
			ScareZone.Enabled = false;
			played = false;
			yield return stand(beside, 1.5f);
			check(!played && gaHeard == before, "a player who switched the scares off hears nothing");
			yield return stand(deck, 0.5f);
			ScareZone.Enabled = true;
			played = false;
			yield return stand(beside, 2.6f);
			check(played && gaHeard == before + 1 && ScareScream.LastScream == "ghost", "a metre from the area's middle the scream plays (player " + (me.transform.position.y - at.y).ToString("F2") + " m over the planks)");
			yield return stand(deck, 0.7f);
			played = false;
			yield return stand(at, 2f);
			check(!played && gaHeard == before + 1, "only once");
			check(!picture, "no picture with it");
			ScareZone.Enabled = wanted;
			OnRaftCommand();
		}

		static IEnumerator GaStand(Network_Player me, Vector3 at, float seconds, Action look)
		{
			PlayerMove.To(me, at + Vector3.up * 0.3f);
			for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
			{
				yield return null;
				KeepAlive(me);
				if (FlatDistance(me.FeetPosition, at) > 0.6f || me.FeetPosition.y < at.y - 0.6f) PlayerMove.To(me, at + Vector3.up * 0.3f); // (the ghost pushes)
				look();
			}
		}

		static IEnumerator GaEnd(Action<bool, string> check)
		{
			IslandWorldState.Entry e = GaRaft();
			OnRaftCommand();
			yield return new WaitForSeconds(1f);
			if (e == null) { check(false, "no ghost raft of this test here"); yield break; }
			string name = e.HostName;
			QuestRewards.ForgetIsland(name);
			if (!Raft_Network.IsHost) yield break;
			IslandWorldState.RemoveIds(new List<int> { e.Id }, true);
			yield return new WaitForSeconds(1.5f);
			check(GaRaft() == null && !MonsterBody.All.Any(b => b != null && b.Kind.Name == "Ghost" && FlatDistance(b.transform.position, e.Position) < 40f), "gone again, and its ghosts with it");
			try { File.Delete(IslandSpawner.PathFor(name)); } catch { }
		}
	}
}
