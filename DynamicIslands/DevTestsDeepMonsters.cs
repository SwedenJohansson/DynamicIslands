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
	/// <summary>The ten big sea monsters on the test island 'Monster Deep' (recipe monster_deep): what every monster is tested for (DevTestsMonsters.cs), and what only they do.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIDeepMonsters", docs: "Dev, world (host, 'CI ...'; needs the island 'Monster Deep' from CIRecipe monster_deep): the ten big sea monsters one after another, as CIMonsters does it, and what they leave comes up in a net. CIDeepMonsters [name ...] [nopics] [quick: no dodging] [dodge: every attack five times against a player who gets out of its way in time] [ways: how each swims - stays over deep enough water, over the sea floor and under the surface; well again when nobody fights it; dives away from somebody who shoots from a beach, who does a quarter of the harm; armour and the shut shell] [waters: a swimmer it follows swims off - it stays in its waters, lets go and goes home; somebody on the beach is left alone] [shore: a minute of arrows at each from a beach, from water to the hips and from far off - nobody beats it that way] [saved: two are beaten (or the ones named, not all), the island is saved and read again, then once more some days later: who is there, whole and at home, and the nets] [fight: a whole fight alone with each, sword in hand - 20 a hit, only while it is open, getting out of the way of what is seen coming: how long it takes, how often one is hit, next to what its tier asks for] [beauty: eight pictures of each from near, swimming: shot_deep_beauty_<name>_<n>]")]
		public static void DeepMonstersCommand(string[] args)
		{
			args = args ?? new string[0]; string[] all = MonsterKindsDeep.All.Select(k => k.Name).ToArray();
			string[] those = all.Where(n => !args.Any(a => all.Contains(a)) || args.Contains(n)).ToArray();
			if (args.Contains("beauty")) StartTest(DeepBeauty(those)); else if (args.Contains("fight")) StartTest(OnNormal(DeepFights(those))); else if (args.Contains("ways")) StartTest(OnNormal(DeepWays(those))); else if (args.Contains("waters") || args.Contains("shore")) StartTest(OnNormal(DeepWaters(those, args.Contains("shore")))); else if (args.Contains("saved")) StartTest(DeepSaved(those.Length == all.Length ? new[] { "Sawfish", "GiantNautilus" } : those)); else StartTest(OnNormal(MonstersOn("Monster Deep", all, args)));
		}

		/// <summary>The world's monster setting while a test holds it on Normal; null: none does.</summary>
		static int? monstersWere;
		/// <summary>A test that judges what monsters do to somebody, or somebody to them: on Normal, whatever this world is set to (the host's test worlds were Timid, 2027-01-02: every fight a third too tame).
		/// The world's own setting comes back when it is done, throws or is stopped. A joined player can't change it: there it runs as the host has it.</summary>
		static IEnumerator OnNormal(IEnumerator test)
		{
			bool mine = !monstersWere.HasValue && Raft_Network.IsHost;
			if (mine) { monstersWere = MonsterDifficulty.Current; if (monstersWere.Value != MonsterDifficulty.Normal) { Log("  monsters set to Normal for the test (the world has " + MonsterDifficulty.Name(monstersWere.Value) + ")"); MonsterDifficulty.Set(MonsterDifficulty.Normal); } DynamicIslands.instance.StartCoroutine(MonstersBack()); }
			try { yield return test; }
			finally { MonsterFx.Blow = null; if (mine) MonstersAsTheyWere(); var d = test as IDisposable; if (d != null) d.Dispose(); }
		}
		static void MonstersAsTheyWere() { if (!monstersWere.HasValue) return; int was = monstersWere.Value; monstersWere = null; if (MonsterDifficulty.Current != was) { MonsterDifficulty.Set(was); Log("  monsters back to " + MonsterDifficulty.Name(was)); } }
		/// <summary>CIStopTests ends only the outermost step: inside a play the setting comes back this way.</summary>
		static IEnumerator MonstersBack() { while (monstersWere.HasValue && runningTests > 0) yield return null; MonstersAsTheyWere(); }

		/// <summary>What one of them left: a net on the water with its gear, its meat and (the first time) its decoration.</summary>
		static void DeepLeft(MonsterBody b)
		{
			string n = b.Kind.Name; DeepLoot.Bundle net = DeepLoot.Bundles.LastOrDefault(x => x.From == n); MonsterCheck(net != null, n + ": a net came up" + (net != null ? " " + Vector3.ProjectOnPlane(net.At - b.transform.position, Vector3.up).magnitude.ToString("F0") + " m from it" : "")); if (net == null) return;
			Func<string, int> of = item => net.Items.Where(x => x.Key == item).Sum(x => x.Value); int meat = of(DeepMeat.Raw); string has = string.Join(", ", net.Items.Select(x => x.Value + " " + x.Key).ToArray());
			MonsterCheck(of(DeepLoot.GearOf(n)) == 1 && meat >= 2 && meat <= 4, n + ": in it " + has); Log("  its decoration " + (of(DeepLoot.DecorOf(n)) > 0 ? "is in it" : "isn't in it this time"));
			PickupChanneling take = b.Ai.pickupItemChanneling; var box = take != null ? HarmonyLib.Traverse.Create(take).Field("pickupCollider").GetValue<Collider>() : null; MonsterCheck(box == null || !box.enabled || take.YieldHandler == null || take.YieldHandler.Yield.Count(c => c != null && c.item != null) == 0, n + ": nothing more on its body");
		}

		static float SandUnder(Vector3 p) { RaycastHit h; return Physics.Raycast(new Vector3(p.x, 0.5f, p.z), Vector3.down, out h, 80f, (int)LayerMasks.MASK_GroundMask_NonRaft | 1 << IslandSpawner.TerrainLayer, QueryTriggerInteraction.Ignore) ? h.point.y : -80f; }

		static IEnumerator DeepWays(string[] names)
		{
			if (!CvInTestWorld("deep monsters")) yield break; if (!Raft_Network.IsHost) { Fail("deep monsters: run as the host"); yield break; }
			bool there = false; monsterDeep = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow("Monster Deep", x => there = x); if (!there) yield break;
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; for (float w = 0f; w < 90f && names.Any(n => !DeepThere(n)); w += 0.5f) yield return new WaitForSeconds(0.5f);
			// (a dry place on the island to shoot from)
			Vector3 mid = Vector3.zero; int spots = 0; foreach (CreatureSpawnPoint p in monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true)) { mid += p.transform.position; spots++; } mid /= Mathf.Max(1, spots); mid.y = Mathf.Max(0.5f, SandUnder2(mid));
			foreach (string name in names)
			{
				MonsterBody b = MonsterAt(name); if (!DeepThere(name)) { MonsterCheck(false, name + ": not there"); continue; }
				MonsterKind k = b.Kind; MonsterBrain brain = b.Brain; Stat_Health h = b.Ai.networkEntity.stat_health; float s = b.Scale, up = me.transform.position.y - me.FeetPosition.y; foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = o == b ? -1 : 99;
				// a fight of half a minute with somebody who swims round it, then its rounds: where does its body go?
				float shallow = 99f, over = 99f, top = 99f, still = 0f; Vector3 last = b.transform.position; int landed = b.Landed, begun = brain.Attacked.Sum();
				for (int part = 0; part < 2; part++)
				{
					Vector3 from = b.Brain.Home; for (float t = 0f; t < (part == 0 ? 32f : 16f) && b != null && !b.Dead; t += Time.deltaTime)
					{
						if (part == 0) { Vector3 to = from + Quaternion.AngleAxis(t * 16f, Vector3.up) * Vector3.forward * 11f; to.y = k.Deep.Crawls ? SandUnder(to) + 2.2f + 2f * Mathf.Sin(t * 0.7f) : Mathf.Clamp(from.y + 3f * Mathf.Sin(t * 0.5f), SandUnder(to) + 1f, -1f); PlayerMove.To(me, to + Vector3.up * up, ControllerType.Water); } else if (t < 0.05f) MonsterStand(me, b, from + Vector3.forward * 60f);
						KeepAlive(me); yield return null; if (b == null) break; Vector3 at = b.transform.position; float sand = SandUnder(at); shallow = Mathf.Min(shallow, -sand); if (!k.Deep.Crawls) { over = Mathf.Min(over, at.y - k.Low * s * 0.7f - sand); top = Mathf.Min(top, -at.y); }
						else over = Mathf.Min(over, at.y - sand); if ((at - last).magnitude > 0.5f || brain.Now == MonsterBrain.Doing.Attacks || k.Deep.Crawls) { last = at; still = 0f; } else { still += Time.deltaTime; if (still > 4f) { MonsterCheck(false, name + ": hangs still in the water for 4 s (" + brain.Now + ")"); still = -30f; } }
					}
				}
				if (b == null) { MonsterCheck(false, name + ": gone in the middle"); continue; } MonsterCheck(SandUnder(brain.Home) > -60f, name + ": has a sea floor under its home (" + SandUnder(brain.Home).ToString("F0") + " m)");
				MonsterCheck(shallow > k.Deep.Water * 0.85f, name + ": never over less than " + shallow.ToString("F1") + " m of water (wants " + k.Deep.Water.ToString("F1") + ")"); MonsterCheck(over > -0.35f, name + ": its body at least " + over.ToString("F2") + " m over the sea floor"); if (!k.Deep.Crawls) MonsterCheck(top > -0.2f, name + ": its middle at least " + top.ToString("F1") + " m under the surface");
				MonsterCheck(brain.Attacked.Sum() - begun >= 2, name + ": " + (brain.Attacked.Sum() - begun) + " attacks in half a minute, " + (b.Landed - landed) + " hit somebody who swims round it");
				// nobody near: well again (its mind works on: one held still for a test doesn't heal either)
				brain.OnlyAct = -1; MonsterStand(me, b, brain.Home + Vector3.forward * 60f); host.DamageEntity(b.Ai.networkEntity, b.transform, h.Max * 0.5f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(0.3f); float low = h.Value, took = 0f; for (; took < 30f && h.Value < h.Max - 0.6f; took += Time.deltaTime) { KeepAlive(me); yield return null; }
				MonsterCheck(low < h.Max * 0.95f && h.Value > h.Max - 0.7f, name + ": from " + low.ToString("F0") + " to " + h.Value.ToString("F0") + " of " + h.Max.ToString("F0") + " health, " + took.ToString("F0") + " s after the last hit");
				// from a beach: a quarter of the harm, and it dives to its place and is soon well (no longer hidden from the last hit: that counts as one dive)
				for (float w = 0f; w < 10f; w += Time.deltaTime) { KeepAlive(me); yield return null; }
				PlayerMove.To(me, mid + Vector3.up * (up + 0.2f), ControllerType.Ground); yield return new WaitForSeconds(0.6f); Vector3 back = b.Middle - b.Holder.forward * 1.2f * s, front = b.Middle + b.Holder.forward * 1.2f * s; bool dry = me.PersonController.controllerType != ControllerType.Water;
				float dryHit = MonsterFxDeep.Takes(b, 10f, back); MonsterCheck(dry && Mathf.Abs(dryHit - 2.5f * k.Deep.Back) < 0.1f, name + ": 10 from a beach count as " + dryHit.ToString("F1")); int dived = brain.Dived; host.DamageEntity(b.Ai.networkEntity, b.transform, 40f, back, Vector3.up, EntityType.Player); yield return new WaitForSeconds(0.5f); MonsterCheck(brain.Dived > dived, name + ": dives away from somebody it can't get at (" + brain.Now + ")");
				for (took = 0f; took < 20f && h.Value < h.Max - 0.6f; took += Time.deltaTime) { KeepAlive(me); yield return null; } MonsterCheck(h.Value > h.Max - 0.7f, name + ": well again " + took.ToString("F0") + " s later");
				// in the water: whole, its armour and its soft side; the shut shell
				MonsterStand(me, b, b.transform.position - b.Holder.forward * 5f * s); yield return new WaitForSeconds(0.4f); back = b.Middle - b.Holder.forward * 1.2f * s; front = b.Middle + b.Holder.forward * 1.2f * s; b.OpenUntil = -1f; b.FullAt = Time.time; float g1 = MonsterFxDeep.Takes(b, 10f, back); MonsterCheck(Mathf.Abs(g1 - 10f * k.Deep.Back * MonsterFxDeep.Graze[k.Deep.Tier]) < 0.1f, name + ": while it only swims 10 graze it for " + g1.ToString("F1")); b.OpenUntil = Time.time + 5f; b.Opened = 0; b.FullAt = -99f; float f1 = MonsterFxDeep.Takes(b, 10f, front); b.Opened = 0; b.FullAt = -99f; float b1 = MonsterFxDeep.Takes(b, 10f, back), b2 = MonsterFxDeep.Takes(b, 10f, back), b3 = MonsterFxDeep.Takes(b, 10f, back); MonsterCheck(Mathf.Abs(b2 - 10f * k.Deep.Back * MonsterFxDeep.Second[k.Deep.Tier]) < 0.1f && Mathf.Abs(b3 - g1) < 0.1f, name + ": a second blow in one opening counts as " + b2.ToString("F1") + ", a third as " + b3.ToString("F1")); MonsterCheck(Mathf.Abs(f1 - 10f * k.Deep.Front) < 0.1f && Mathf.Abs(b1 - 10f * k.Deep.Back) < 0.1f, name + ": 10 count as " + f1.ToString("F1") + " in front and " + b1.ToString("F1") + " behind"); b.OpenUntil = -1f; b.FullAt = Time.time - MonsterFxDeep.Guard[k.Deep.Tier] * 2f - 0.1f; float r1 = MonsterFxDeep.Takes(b, 10f, back); MonsterCheck(Mathf.Abs(r1 - 10f * k.Deep.Back) < 0.1f, name + ": left alone for a while 10 count as " + r1.ToString("F1") + " without an opening"); b.FullAt = -99f;
				if (k.Deep.Shut < 1f) { for (float w = 0f; w < 6f && brain.Now == MonsterBrain.Doing.Attacks; w += Time.deltaTime) yield return null; bool went = brain.Force(2); yield return new WaitForSeconds(1.5f / b.Slow); float shut = MonsterFxDeep.Takes(b, 10f, back); MonsterCheck(went && Mathf.Abs(shut - 10f * k.Deep.Shut) < 0.1f, name + ": shut in its shell 10 count as " + shut.ToString("F1")); }
				Log("DEEP " + name + ": done");
			}
			foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = -1;
			if (monsterWrong.Count == 0) Log("PASS: deep monsters' ways (" + names.Length + ")"); else Fail("deep monsters' ways: " + string.Join("; ", monsterWrong.ToArray()));
		}
		/// <summary>Minutes a fight alone should take, by tier (1 medium, 2 hard, 3 very hard); without going up for air.</summary>
		static readonly float[][] DeepMinutes = { null, new[] { 0.8f, 2.5f }, new[] { 1.3f, 4f }, new[] { 2f, 7f } }; // (this player never misses, never has to come up for air: a real one takes half as long again or more)
		/// <summary>Of the health a fight takes from this player at least so much by tier, or it is too harmless; and how many salves it may cost. Offline (sculpt duel all -n=60) the middle fight takes some 85, 105-245 and 225-275.</summary>
		static readonly float[] DeepLeast = { 0f, 20f, 60f, 110f }; static readonly int[] DeepSalves = { 0, 3, 6, 8 };

		/// <summary>It is there and has its model: the body comes first, its model a few seconds later (read in the background).</summary>
		static bool DeepThere(string name) { MonsterBody b = MonsterAt(name); return b != null && b.Holder != null && b.Brain != null; }

		/// <summary>Eight pictures of one of them, its own skin at full size. It never touches the game's texture quality (that reads every texture of the game anew: 28 GB on 2027-01-01) and stops when Raft has grown by 1 GB.</summary>
		static IEnumerator DeepBeauty(string[] names)
		{
			if (!CvInTestWorld("deep beauty")) yield break; if (names.Length != 1) { Fail("deep beauty: one animal at a time, CIDeepMonsters beauty <name>"); yield break; }
			long had = Committed(); if (had <= 0) { Fail("deep beauty: Raft's memory can't be read"); yield break; } string name = names[0]; bool there = false; monsterDeep = false; MonsterClock(1f); yield return EnsureAlive(); yield return MonsterMeadow("Monster Deep", x => there = x); if (!there) yield break; AzureSkyHour(12f);
			Network_Player me = RAPI.GetLocalPlayer(); for (float w = 0f; w < 90f && !DeepThere(name); w += 0.5f) yield return new WaitForSeconds(0.5f); if (!DeepThere(name)) { Fail("deep beauty: " + name + " is not there"); yield break; }
			MonsterBody b = MonsterAt(name); foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = 99; long start = Committed(); int made = 0; string stop = null;
			Material sharp = null, was = b.Skin.sharedMaterial; List<Texture> own = null; yield return MonsterLooks.Sharp(name, (m, t) => { sharp = m; own = t; }); var baked = new Mesh { name = "CI_Sharp" };
			if (sharp == null || b == null) stop = "its skin can't be read";
			else
			{
				b.Skin.sharedMaterial = sharp; Vector3 spot = DeepSpot(b); b.Brain.Home = spot; b.transform.position = spot; MonsterStand(me, b, new Vector3(spot.x, -3.2f, spot.z) + b.Holder.right * 8f); for (float w = 0f; w < 5f; w += Time.deltaTime) { KeepAlive(me); yield return null; }
				for (int i = 0; i < 8 && stop == null; i++)
				{
					// (waits for a moment when it can be seen whole, without the edge where the test island's sea floor ends)
					float turn = new[] { 62f, 45f, 75f, 35f, 68f, 55f, 80f, 50f }[i], high = new[] { 0.25f, 0.3f, 0.12f, 0.2f, -0.12f, 0.45f, 0.3f, 0.05f }[i], best = 0f; Vector3 from = Vector3.zero, look = Vector3.zero;
					for (float w = 0f; w < 26f && best < (w < 18f ? 1f : 0.9f) && b != null && !b.Dead; w += 0.25f)
					{
						for (float q = 0f; q < 0.25f; q += Time.deltaTime) { KeepAlive(me); yield return null; } if (b == null) break;
						foreach (float a in new[] { turn, -turn, turn + 15f, -turn - 15f }) { Vector3 at, to; if (!DeepFrame(b, baked, (Quaternion.AngleAxis(a, Vector3.up) * b.Holder.forward + Vector3.up * high).normalized, out at, out to)) continue; float good = DeepClean(at, to, SandUnder(to)); if (good > best) { best = good; from = at; look = to; } }
						if (best < (w < 18f ? 1f : 0.9f)) best = 0f;
					}
					if (b == null || b.Dead) { stop = "it is gone"; break; }
					if (best > 0f) { var drift = UnityEngine.Object.FindObjectsOfType<ParticleSystemRenderer>().Where(r => r.enabled).ToList(); foreach (ParticleSystemRenderer r in drift) r.enabled = false; gfxAsIs = true; yield return CameraShot(from, look, "deep_beauty_" + name + "_" + i); gfxAsIs = false; foreach (ParticleSystemRenderer r in drift) if (r != null) r.enabled = true; made++; } else Log("  " + name + " picture " + i + ": no clean view in 26 s");
					long now = Committed(); if (now - start > 1L << 30 || now - had > 3L << 30) stop = "Raft grew by " + ((now - start) >> 20) + " MB during the pictures, " + ((now - had) >> 20) + " MB in all";
				}
			}
			if (b != null && b.Skin != null) b.Skin.sharedMaterial = was; if (sharp != null) UnityEngine.Object.Destroy(sharp); if (own != null) foreach (Texture t in own) UnityEngine.Object.Destroy(t); UnityEngine.Object.Destroy(baked);
			foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = -1; string memory = "; memory " + (had >> 20) + " MB before, " + (start >> 20) + " with the island, " + (Committed() >> 20) + " after";
			if (stop == null && made >= 4) Log("PASS: deep beauty " + name + " (" + made + " pictures" + memory + ")"); else Fail("deep beauty " + name + ": " + (stop ?? "only " + made + " pictures") + memory);
		}

		/// <summary>Near its home: deep enough, and as far as can be from where the sea floor ends.</summary>
		static Vector3 DeepSpot(MonsterBody b)
		{
			Vector3 home = b.Brain.Home, pick = home; float most = -1f;
			for (int x = -10; x <= 10; x++) for (int z = -10; z <= 10; z++)
			{
				Vector3 p = home + new Vector3(x * 6f, 0f, z * 6f); float sand = SandUnder(p); if (-sand < b.Kind.Deep.Water + 1f || sand < -60f) continue; float edge = 60f;
				for (int a = 0; a < 12; a++) { Vector3 d = Quaternion.AngleAxis(30f * a, Vector3.up) * Vector3.forward; for (float far = 4f; far < edge; far += 4f) { float s = SandUnder(p + d * far); if (s < -70f || s > -4f && far < 14f) { edge = far; break; } } }
				float good = edge - 0.1f * new Vector2(x, z).magnitude; if (good > most) { most = good; pick = new Vector3(p.x, b.Kind.Deep.Crawls ? sand : Mathf.Max(sand * 0.55f, sand + b.Kind.Low + 1f), p.z); }
			}
			Log("  the pictures are taken " + (pick - home).magnitude.ToString("F0") + " m from its home, " + most.ToString("F0") + " m from where the sea floor ends"); return pick;
		}

		/// <summary>Where the camera stands so that all of it is in the picture, as it swims now, and fills four fifths of it. False: there is no water there.</summary>
		static bool DeepFrame(MonsterBody b, Mesh baked, Vector3 dir, out Vector3 at, out Vector3 to)
		{
			b.Skin.BakeMesh(baked); Vector3[] all = baked.vertices; Transform t = b.Skin.transform; Quaternion q = Quaternion.LookRotation(-dir), back = Quaternion.Inverse(q); float tall = Mathf.Tan(30f * Mathf.Deg2Rad) * 0.8f, wide = tall * 16f / 9f, far = 1.5f; Vector3 min = Vector3.one * 1e9f, max = -min; var seen = new List<Vector3>();
			for (int i = 0; i < all.Length; i += 5) { Vector3 v = back * (t.rotation * all[i]); seen.Add(v); min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
			Vector3 mid = (min + max) * 0.5f; foreach (Vector3 v in seen) { Vector3 o = v - mid; far = Mathf.Max(far, Mathf.Max(Mathf.Abs(o.x) / wide, Mathf.Abs(o.y) / tall) - o.z); }
			to = t.position + q * mid; at = to + dir * far; return at.y < -0.6f && at.y > SandUnder(at) + 0.5f && !Physics.Linecast(at, to, (int)LayerMasks.MASK_GroundMask_NonRaft | (1 << IslandSpawner.TerrainLayer), QueryTriggerInteraction.Ignore);
		}

		/// <summary>1: nowhere in the picture does the sea floor end, as far as one sees in the water; less: the share of the looks down that find a floor, or none at all does.</summary>
		static float DeepClean(Vector3 from, Vector3 at, float sand)
		{
			Quaternion q = Quaternion.LookRotation(at - from); int hit = 0, none = 0; int mask = (int)LayerMasks.MASK_GroundMask_NonRaft | (1 << IslandSpawner.TerrainLayer);
			for (int x = -4; x <= 4; x++) for (int y = -3; y <= 3; y++) { Vector3 d = (q * new Vector3(x / 4f * 0.9f, y / 3f * 0.52f, 1f)).normalized; if (d.y > -0.03f) continue; float far = (from.y - sand) / -d.y; if (far > 52f) continue; if (Physics.Raycast(from, d, far + 8f, mask, QueryTriggerInteraction.Ignore)) hit++; else none++; }
			return none == 0 ? 1f : hit == 0 ? 0.9f : 0.5f * hit / (hit + none);
		}

		static IEnumerator DeepFights(string[] names)
		{
			if (!CvInTestWorld("deep fights")) yield break; if (!Raft_Network.IsHost) { Fail("deep fights: run as the host"); yield break; }
			bool there = false; monsterDeep = false; monsterWrong.Clear(); MonsterClock(1f); yield return EnsureAlive(); yield return MonsterMeadow("Monster Deep", x => there = x); if (!there) yield break;
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; for (float w = 0f; w < 90f && names.Any(n => !DeepThere(n)); w += 0.5f) yield return new WaitForSeconds(0.5f);
			foreach (string name in names)
			{
				MonsterBody b = MonsterAt(name); if (!DeepThere(name)) { MonsterCheck(false, name + ": not there"); continue; }
				yield return OnNormal(DeepFight(me, b));
			}
			foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = -1;
			if (monsterWrong.Count == 0) Log("PASS: deep fights (" + names.Length + ")"); else Fail("deep fights: " + string.Join("; ", monsterWrong.ToArray()));
		}

		/// <summary>One whole fight alone, as a player with a good sword who watches it: gets out of the way of what it sees coming, with a human's faults (DeepFaults: of ten attacks one not seen, one seen late, from one the wrong way; the same faults each run), hits only when it is open.</summary>
		static IEnumerator DeepFight(Network_Player me, MonsterBody b)
		{
			{
				{
				string name = b.Kind.Name; Network_Host host = ComponentManager<Network_Host>.Value; MonsterKind k = b.Kind; float s = b.Scale; Stat_Health mine = me.Stats.stat_health, its = b.Ai.networkEntity.stat_health; its.Value = its.Max; foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = o == b ? -1 : 99;
				MonsterStand(me, b, MonsterOpen(b, 9f * s)); LookAt(me, b.Middle); KeepAlive(me); float t = 0f, next = 0f, worst = 0f, half = -1f; float sharkAt = 0f, others = 0f, dive = float.NaN; float healed = b.Brain != null ? b.Brain.Healed : 0f; int sharks = 0, hits = 0, salves = 0, act = -1, landed = b.Landed, begun = 0; Vector3 aside = Vector3.zero; var used = new int[8]; var landedBy = new Dictionary<string, int>(); MonsterFx.Blow = (who, d) => { int i; if (!who.StartsWith(k.Label + " ") || !int.TryParse(who.Substring(k.Label.Length + 1), out i)) return; string by = (b != null && b.Moves != null && i < b.Moves.Acts.Length ? b.Moves.Acts[i].Name : i.ToString()) + " of " + d.ToString("F0"); int n; landedBy.TryGetValue(by, out n); landedBy[by] = n + 1; }; float sees = 0.35f, hand = 1f, lost = 0f, hold = float.NaN; var human = new DeepFaults(7); var fault = DeepFaults.Fault.None; var faults = new int[4]; int pairs = b.Brain != null ? b.Brain.Pairs : 0;
				for (; t < 540f && b != null && !b.Dead; t += Time.deltaTime)
				{
					float before = mine.Value; int got = b.Landed; if (t > sharkAt) { sharkAt = t + 1f; foreach (AI_StateMachine_Shark fish in UnityEngine.Object.FindObjectsOfType<AI_StateMachine_Shark>()) if ((fish.transform.position - me.transform.position).magnitude < 45f) { fish.transform.position = me.transform.position + Vector3.ProjectOnPlane(fish.transform.position - me.transform.position, Vector3.up).normalized * 130f; sharks++; } }
					yield return null; if (b == null || b.Dead) break; float health = mine.Value; if (b.Landed > got) lost += Mathf.Max(0f, before - health); if (b.Landed > got || before - health < 5f) worst = Mathf.Max(worst, before - health); else others += before - health; KeepAlive(me); mine.Value = health; if (health < mine.Max * 0.45f) { salves++; mine.Value = Mathf.Min(mine.Max, health + 40f); }
					if (half < 0f && b.LowHealth) half = t; if (b.Act != act) { act = b.Act; aside = Vector3.zero; if (act >= 0 && act < used.Length) { used[act]++; begun++; if (act < k.Attacks.Length && k.Attacks[act].Damage > 0f) { fault = human.Next(out sees, out hand); faults[(int)fault]++; } } }
					MonsterAttack a = act >= 0 && act < k.Attacks.Length ? k.Attacks[act] : null; MonsterAct how = act >= 0 ? b.Moves.Acts[act] : null; float at = b.ActTime, over = a != null && a.Damage > 0f ? Mathf.Max(how.Hits[how.Hits.Length - 1] + (a.Deep != null ? a.Deep.For : 0f), a.GoTo) + 0.15f : 0f;
					Vector3 chest = me.FeetPosition + Vector3.up * 0.9f, to = b.Middle - chest, flat = Vector3.ProjectOnPlane(to, Vector3.up); float near = b.HitBoxDistance(chest); Vector3 go = Vector3.zero; LookAt(me, b.Middle); var deep = b.Moves as DeepMoves; bool shut = deep != null && deep.Shut, danger = a != null && a.Damage > 0f && at < over && !b.Holding;
					if (danger && at > sees)
					{
						DeepAway way = DeepFaults.Way(a.Away ?? DeepAway.Side, fault); if (aside == Vector3.zero) aside = way == DeepAway.Back ? -flat.normalized : way == DeepAway.Up ? (me.FeetPosition.y > -4f ? Vector3.down : Vector3.up) : Vector3.Cross(Vector3.up, flat).normalized * hand; go = aside;
					}
					else if (!danger && near > 1.2f && !b.Holding) { go = to.normalized; if (k.Deep.Front < 1f) go = (b.Middle - b.Holder.forward * 2f * s - chest).normalized; }
					if (go.y > 0f && me.FeetPosition.y > -1.7f) go.y = 0f; CharacterController c = me.PersonController.controller; bool steep = danger && Mathf.Abs(aside.y) > 0.5f && go != Vector3.zero; if (!steep) dive = float.NaN; else { if (float.IsNaN(dive)) dive = me.FeetPosition.y; dive += go.y * 3f * Time.deltaTime; go = Vector3.up * Mathf.Clamp((dive - me.FeetPosition.y) / Mathf.Max(0.001f, 3f * Time.deltaTime), -4f, 4f); } if (!danger || go != Vector3.zero) hold = float.NaN; else { if (float.IsNaN(hold)) hold = me.FeetPosition.y; go = Vector3.up * Mathf.Clamp((hold - me.FeetPosition.y) / Mathf.Max(0.001f, 3f * Time.deltaTime), -4f, 4f); } if (go != Vector3.zero && c != null && c.enabled) c.Move(go * 3f * Time.deltaTime); // (one who hasn't seen it stays where they are instead of rising out of its way; the sea lifts one who doesn't look down and swim: a player who dives does)
					if (t > next && near < 2.4f && !danger && !shut) { next = t + 0.9f; hits++; host.DamageEntity(b.Ai.networkEntity, b.transform, 20f, chest + Vector3.ClampMagnitude(to, near), Vector3.up, EntityType.Player); } // (what it takes of a blow is worked out in there)
				}
				if (b == null) { MonsterCheck(false, name + ": gone in the middle"); yield break; } float[] want = DeepMinutes[k.Deep.Tier]; float minutes = t / 60f;
				MonsterFx.Blow = null; Log("FIGHT " + name + " tier " + k.Deep.Tier + ", monsters " + MonsterDifficulty.Name(MonsterDifficulty.Current) + (NightDanger.MonsterFactor != 1f ? ", night x" + NightDanger.MonsterFactor.ToString("F2") : "") + ": " + (b.Dead ? "beaten" : "still at " + its.Value.ToString("F0")) + " after " + minutes.ToString("F1") + " min, half at " + (half / 60f).ToString("F1") + "; " + hits + " hits of 20 on " + its.Max.ToString("F0") + "; hit " + (b.Landed - landed) + " times in " + begun + " attacks (" + string.Join(", ", k.Attacks.Select(x => b.Moves.Acts[x.Act].Name + " " + used[x.Act]).ToArray()) + "; hit by " + (landedBy.Count == 0 ? "none" : string.Join(", ", landedBy.OrderByDescending(x => x.Value).Select(x => x.Value + " x " + x.Key).ToArray())) + "), the hardest " + worst.ToString("F0") + "; lost " + lost.ToString("F0") + " health; faults: " + faults[1] + " not seen, " + faults[2] + " late, " + faults[3] + " the wrong way; " + (b.Brain != null ? b.Brain.Pairs - pairs : 0) + " pairs; " + salves + " salves; broke away " + (b.Brain != null ? b.Brain.Broke : 0) + " times, dived " + (b.Brain != null ? b.Brain.Dived : 0) + ", healed " + (b.Brain != null ? b.Brain.Healed - healed : 0f).ToString("F0") + (sharks > 0 || others > 0f ? "; Raft's shark sent off " + sharks + " times, " + others.ToString("F0") + " health lost to others" : ""));
				MonsterCheck(b.Dead && minutes >= want[0] && minutes <= want[1], name + ": " + minutes.ToString("F1") + " min, wanted " + want[0].ToString("F1") + " to " + want[1].ToString("F1")); MonsterCheck(begun < 6 || used.Count(u => u > 0) > 1, name + ": more than one kind of attack"); MonsterCheck(worst < mine.Max * 0.95f, name + ": its hardest hit takes " + worst.ToString("F0") + " of " + mine.Max.ToString("F0")); if (k.Deep.Tier == 3) MonsterCheck(used[k.Attacks.First(x => x.Boss).Act] > 0, name + ": did its new attack below half its health"); MonsterCheck(salves <= DeepSalves[k.Deep.Tier], name + ": " + salves + " healing salves needed"); MonsterCheck(lost >= DeepLeast[k.Deep.Tier], name + ": too harmless, took " + lost.ToString("F0") + " health, wanted " + DeepLeast[k.Deep.Tier].ToString("F0") + " at least");
				yield return new WaitForSeconds(1f);
				}
			}
		}

		/// <summary>The play step "deep &lt;label&gt;": the one that lives at this island is at home in deep enough water, warns, comes for a swimmer, is beaten in a real fight and leaves its net; nothing of it comes near the places given.</summary>
		static IEnumerator DeepPlay(IslandWorldState.Entry where, string label, Action<bool> done)
		{
			monsterWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); MonsterBody b = null; MonsterKind k = MonsterKindsDeep.All.FirstOrDefault(x => x.Label == label); if (k == null) { Log("  deep: no animal called " + label); done(false); yield break; }
			CreatureSpawnPoint spot = where.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).FirstOrDefault(p => p.Kind != null && p.Kind.Monster == k); if (spot == null) { Log("  deep: no place for a " + label + " here"); done(false); yield break; }
			float up = me.transform.position.y - me.FeetPosition.y; int warned = MonsterFxDeep.Warnings; Vector3 home = spot.transform.position, land = Vector3.ProjectOnPlane(where.Position - home, Vector3.up).normalized; Func<Vector3, Vector3> at = p => new Vector3(p.x, Mathf.Clamp(home.y + 0.5f, SandUnder(p) + 1.2f, -2f), p.z) + Vector3.up * up;
			PlayerMove.To(me, at(home + land * 30f), ControllerType.Water); for (float w = 0f; w < 30f && b == null; w += 0.25f) { KeepAlive(me); yield return new WaitForSeconds(0.25f); b = MonsterBody.All.FirstOrDefault(x => x != null && x.Kind == k && !x.Dead && x.Brain != null && x.Brain.Home != Vector3.zero && (x.Brain.Home - home).magnitude < 12f); }
			MonsterCheck(b != null, label + " is at home"); if (b == null) { done(false); yield break; }
			for (float w = 0f; w < 90f && b != null && (b.Holder == null || b.Moves == null); w += Time.deltaTime) { KeepAlive(me); yield return null; } if (b == null || b.Moves == null) { MonsterCheck(false, label + ": its body came"); done(false); yield break; } // (read from the disk beside the game: some seconds on a busy computer)
			for (float w = 0f; w < 4f; w += Time.deltaTime) { KeepAlive(me); yield return null; } bool told = MonsterFxDeep.Warnings > warned || b != null && MonsterFxDeep.WarnedAgo(b) < 240f; MonsterCheck(k.Deep.Tier < 2 || told, label + ": one is warned before it is near"); if (k.Deep.Tier > 1 && !told && b != null) Log("  deep: not warned: " + (b.Middle - me.transform.position).magnitude.ToString("F0") + " m off, " + me.PersonController.controllerType); MonsterCheck(-SandUnder(home) > k.Deep.Water, label + ": " + (-SandUnder(home)).ToString("F0") + " m of water at its home");
			PlayerMove.To(me, at(home + land * 13f), ControllerType.Water); float came = 0f, closer = 6f; for (; came < 20f && b != null && b.Brain.Target == null; came += Time.deltaTime) { KeepAlive(me); if (came > closer) { closer += 5f; Vector3 off = Vector3.ProjectOnPlane(me.transform.position - b.Middle, Vector3.up).normalized; PlayerMove.To(me, at(b.Middle + off * Mathf.Min(10f, b.Kind.Sight * 0.6f)), ControllerType.Water); } yield return null; } // (one that strolls on the far side of its waters doesn't see them: they swim nearer)
			MonsterCheck(b != null && b.Brain.Target != null, label + ": comes for a swimmer after " + came.ToString("F0") + " s"); if (b == null) { done(false); yield break; }
			string was = DeepTwice(); yield return OnNormal(DeepFight(me, b)); if (b != null && b.Dead) DeepLeft(b); string now = DeepTwice(); MonsterCheck(now == was, label + ": nothing it made is left over (made twice, before: " + was + "; after: " + now + ")"); foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = -1; done(monsterWrong.Count == 0);
		}
		/// <summary>The mod's own meshes, materials and pictures of which there is more than one by the same name, and the marks and rings still about: a fight may leave none. Logs all counts too.</summary>
		static string DeepTwice()
		{
			var names = Resources.FindObjectsOfTypeAll<Mesh>().Select(x => "mesh " + x.name).Concat(Resources.FindObjectsOfTypeAll<Material>().Select(x => "material " + x.name)).Concat(Resources.FindObjectsOfTypeAll<Texture2D>().Select(x => "picture " + x.name)).Where(x => x.Contains(" CI_")).ToList();
			Log("  MESHES " + QuietCounts() + "; the mod's own " + names.Count); string twice = string.Join(", ", names.GroupBy(x => x).Where(g => g.Count() > 1 && MonsterKindsDeep.All.Any(k => g.Key.Contains(k.Name)) || g.Key == "mesh CI_MonsterRing" || g.Key == "mesh CI_MonsterMark").Select(g => g.Key + " x" + g.Count()).OrderBy(x => x).ToArray()); return twice == "" ? "none" : twice;
		}
		static float SandUnder2(Vector3 p) { RaycastHit h; return Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out h, 80f, 1 << IslandSpawner.TerrainLayer, QueryTriggerInteraction.Ignore) ? h.point.y : 0.5f; }
	}
}
