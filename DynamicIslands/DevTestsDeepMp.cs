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
	/// <summary>The ten big sea monsters with two players: the joined one is hunted, hits, beats each of them and empties its net; the host watches that its own game says the same (S0 mpdeep.sh starts both).</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIMPDeepMonsters", docs: "Dev, two players in a world 'CI ...' (island 'Monster Deep' from CIRecipe monster_deep on both): 'CIMPDeepMonsters host [names]' on the host, within two minutes 'CIMPDeepMonsters guest [names]' on the joined one, the same names. The guest swims to each, sees it with its model and is hit by it, hits it once (MPDEEP lines: the health must read the same on both), beats it and takes its net; the host sees each hunt, hurt, beaten and its net emptied, and its island remembers them. Under a minute for each")]
		public static void MpDeepMonstersCommand(string[] args)
		{
			args = args ?? new string[0]; string[] names = MonsterKindsDeep.All.Select(k => k.Name).Where(n => args.Contains(n) || !MonsterKindsDeep.All.Any(k => args.Contains(k.Name))).ToArray();
			StartTest(args.Contains("host") ? MpDeepWatch(names) : MpDeepHunt(names));
		}

		sealed class MpDeepSeen { public MonsterBody Body; public CreatureSpawnPoint Spot; public int Begun; public float Hurt = -1f, Told = -1f, At; public bool Dead, Net, Taken; }

		static IEnumerator MpDeepWatch(string[] names)
		{
			const string what = "deep monsters, two players, host"; if (!CvInTestWorld(what) || !Raft_Network.IsHost) { Fail(what + ": 'host' on the host, in a test world"); yield break; }
			bool there = false; monsterDeep = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow("Monster Deep", x => there = x); if (!there) { Fail(what + ": no island 'Monster Deep'"); yield break; } IslandWorldState.Entry e = monsterEntry;
			for (float w = 0f; w < 90f && names.Any(n => !DeepThere(n)); w += 0.5f) yield return new WaitForSeconds(0.5f);
			var seen = new Dictionary<string, MpDeepSeen>(); foreach (string n in names) { MonsterBody b = MonsterAt(n); MonsterCheck(b != null, n + ": is there"); if (b != null) { b.Brain.OnlyAct = -1; seen[n] = new MpDeepSeen { Body = b, Spot = CreatureSpawner.SpotOf(b.Ai) }; } }
			Log("MPDEEP READY: " + seen.Count + " animals; now 'CIMPDeepMonsters guest' on the other"); Network_Player me = RAPI.GetLocalPlayer(); float moved = Time.time, end = Time.time + 150f + 110f * names.Length;
			while (Time.time < end && Time.time - moved < 180f && seen.Values.Any(s => !s.Taken))
			{
				KeepAlive(me); yield return null;
				foreach (KeyValuePair<string, MpDeepSeen> x in seen)
				{
					MpDeepSeen s = x.Value; MonsterBody b = s.Body; if (!s.Dead && b != null)
					{
						int begun = b.Brain != null ? b.Brain.Attacked.Sum() : 0; if (begun > s.Begun) { s.Begun = begun; moved = Time.time; } Stat_Health h = b.Ai.networkEntity.stat_health;
						// (its health once the guest's one hit has settled)
						if (h.Value < h.Max - 0.05f && !b.Dead && s.Told < 0f) { if (Mathf.Abs(h.Value - s.Hurt) > 0.01f) { s.Hurt = h.Value; s.At = Time.time; } else if (Time.time - s.At > 1f) { s.Told = s.Hurt; moved = Time.time; Log("MPDEEP " + x.Key + " hurt " + h.Value.ToString("F1") + " of " + h.Max.ToString("F0")); } }
					}
					if (!s.Dead && (b == null || b.Dead)) { s.Dead = true; moved = Time.time; }
					bool net = DeepLoot.Bundles.Any(y => y.From == x.Key); if (net && !s.Net) { s.Net = true; moved = Time.time; } if (s.Net && !net && !s.Taken) { s.Taken = true; moved = Time.time; }
				}
			}
			foreach (KeyValuePair<string, MpDeepSeen> x in seen) { MpDeepSeen s = x.Value; MonsterCheck(s.Begun > 0 && s.Told > 0f && s.Dead && s.Net && s.Taken, x.Key + ": " + s.Begun + " attacks begun, hurt " + (s.Told > 0f) + ", beaten " + s.Dead + ", its net came up " + s.Net + " and was emptied " + s.Taken); }
			for (float w = 0f; w < 15f && seen.Values.Any(s => s.Spot != null && !e.State.ContainsKey(s.Spot.StateKey)); w += 0.5f) yield return new WaitForSeconds(0.5f); int kept = seen.Values.Count(s => s.Spot != null && e.State.ContainsKey(s.Spot.StateKey)); MonsterCheck(kept == names.Length, "the island remembers " + kept + " of " + names.Length + " beaten");
			if (monsterWrong.Count == 0) Log("PASS: " + what + " (" + names.Length + ")"); else Fail(what + ": " + string.Join("; ", monsterWrong.ToArray()));
		}

		static IEnumerator MpDeepHunt(string[] names)
		{
			const string what = "deep monsters, two players, guest"; if (Raft_Network.IsHost) { Fail(what + ": 'guest' on the joined player"); yield break; } if (!LoadSceneManager.IsGameSceneLoaded || RAPI.GetLocalPlayer() == null) { Fail(what + ": run in a world"); yield break; } // (a joined player doesn't know the world's name: the host checks it)
			bool there = false; monsterDeep = false; monsterWrong.Clear(); yield return EnsureAlive(); for (float w = 0f; w < 120f && !IslandWorldState.Islands.Any(x => x.HostName == "Monster Deep" && x.Root != null); w += 0.5f) yield return new WaitForSeconds(0.5f);
			yield return MonsterMeadow("Monster Deep", x => there = x); if (!there) { Fail(what + ": the island isn't here (run 'host' first)"); yield break; }
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; List<Slot> bag = me.Inventory.allSlots.Where(s => s != null && s.active && s.slotType != SlotType.Equipment).ToList();
			foreach (string name in names)
			{
				MonsterKind k = MonsterKindsDeep.All.First(x => x.Name == name); Func<MonsterBody> find = () => MonsterBody.All.FirstOrDefault(x => x != null && x.Kind == k && !x.Dead); MonsterBody b = find(); yield return EnsureAlive();
				// (Raft sends a joined player only the animals near it: go there first)
				if (b == null) { yield return MonsterGoSpot(me, k); for (float w = 0f; w < 20f && b == null; w += 0.25f) { KeepAlive(me); yield return new WaitForSeconds(0.25f); b = find(); } } if (b == null) { MonsterCheck(false, name + ": not on this machine"); continue; }
				for (float w = 0f; w < 40f && b != null && (b.Skin == null || b.Holder == null); w += 0.1f) { KeepAlive(me); yield return new WaitForSeconds(0.1f); } if (b == null || b.Skin == null) { MonsterCheck(false, name + ": no model here"); continue; }
				// hunted: stands still near it until it has struck, and follows it when it is off
				int acts = 0, last = -1, landed = b.Landed; float t = 0f, near = 0f; for (; t < 45f && b != null && b.Landed == landed; t += Time.deltaTime)
				{
					if (t >= near) { near += 6f; Vector3 to = b.transform.position + b.Holder.forward * 5.5f * Mathf.Max(1f, b.Scale); if (k.Deep.Crawls) to.y += 1f; to.y = Mathf.Clamp(to.y, SandUnder(to) + 0.5f, -2.5f); MonsterStand(me, b, to); LookAt(me, b.Middle); }
					KeepAlive(me); yield return null; if (b == null) break; if (b.Act >= 0 && b.Act != last) acts++; last = b.Act;
				}
				if (b == null) { MonsterCheck(false, name + ": gone in the middle"); continue; } MonsterCheck(acts > 0 && b.Landed > landed, name + ": " + acts + " attacks seen here, hit this player after " + t.ToString("F0") + " s for " + MonsterFx.LastDamage.ToString("F0"));
				// one hit: the host must have the same health afterwards
				Stat_Health h = b.Ai.networkEntity.stat_health; float was = h.Value; host.DamageEntity(b.Ai.networkEntity, b.transform, 30f, b.Middle, Vector3.up, EntityType.Player); for (float w = 0f; w < 1.9f; w += Time.deltaTime) { KeepAlive(me); yield return null; } if (b == null) { MonsterCheck(false, name + ": gone after one hit"); continue; }
				MonsterCheck(h.Value < was - 0.05f && !b.Dead, name + ": this player's hit took " + (was - h.Value).ToString("F1")); Log("MPDEEP " + name + " hurt " + h.Value.ToString("F1") + " of " + h.Max.ToString("F0"));
				for (float w = 0f; w < 1.5f; w += Time.deltaTime) { KeepAlive(me); yield return null; }
				// beaten, and its net
				foreach (Slot s in bag) s.Reset(); for (int i = 0; i < 12 && b != null && !b.Dead; i++) { host.DamageEntity(b.Ai.networkEntity, b.transform, 5000f, b.Middle, Vector3.up, EntityType.Player); for (float w = 0f; w < 0.6f; w += Time.deltaTime) { KeepAlive(me); yield return null; } } MonsterCheck(b == null || b.Dead, name + ": beaten by this player");
				DeepLoot.Bundle net = null; for (t = 0f; t < 15f && net == null; t += Time.deltaTime) { KeepAlive(me); net = DeepLoot.Bundles.FirstOrDefault(x => x.From == name); yield return null; } if (net == null) { MonsterCheck(false, name + ": no net here"); continue; }
				for (t = 0f; t < 15f && (net.Shown == null || !net.Shown.Shown); t += Time.deltaTime) { KeepAlive(me); yield return null; } bool shown = net.Shown != null && net.Shown.Shown; string had = string.Join(", ", net.Items.Select(x => x.Value + " " + x.Key).ToArray()); DeepLoot.LastGot = ""; DeepLoot.Take(net); for (t = 0f; t < 10f && (DeepLoot.LastGot == "" || DeepLoot.Bundles.Any(x => x.From == name)); t += Time.deltaTime) { KeepAlive(me); yield return null; }
				Item_Base gear = ItemManager.GetItemByName(DeepLoot.GearOf(name)); MonsterCheck(shown && gear != null && bag.Any(s => !s.IsEmpty && s.itemInstance != null && s.itemInstance.UniqueIndex == gear.UniqueIndex) && !DeepLoot.Bundles.Any(x => x.From == name), name + ": its net seen and emptied here (" + had + "), got " + DeepLoot.LastGot);
			}
			foreach (Slot s in bag) s.Reset(); OnRaftCommand(); KeepAlive(me); if (monsterWrong.Count == 0) Log("PASS: " + what + " (" + names.Length + ")"); else Fail(what + ": " + string.Join("; ", monsterWrong.ToArray()));
		}
	}
}
