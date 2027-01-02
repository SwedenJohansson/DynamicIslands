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
	/// <summary>The mod's own monsters: as bosses, on their own (giving up, looked at, peaceful, saved and loaded) and with two players.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIMonsterBosses", docs: "Dev, world (host, 'CI ...'; needs the island 'Monster Crag' from CIRecipe monster_crag): the monsters that fit as bosses, bigger, tougher and on hills - as CIMonsters, then the boss phase at half health and the attack it brings. CIMonsterBosses [name ...] [nopics] [quick] [deep: the giant crab on the sea floor]. Pictures play_mon_*.jpg")]
		public static void MonsterBossesCommand(string[] args) { StartTest(OnNormal(MonstersOn("Monster Crag", new[] { "StoneGiant", "GiantCrab", "Lion", "Frosthorn", "Warhorse", "StrawMan", "MantisShrimp", "GiantScorpion", "Gorilla", "Crocodile", "GiantOctopus", "SeaSerpent" }, args ?? new string[0]))); }

		[ConsoleCommand(name: "CIMonsterDuel", docs: "Dev, world (host, 'CI ...', island 'Monster Meadow', or 'Monster Crag' with 'crag'): a whole fight with one monster left to itself, nobody healed. CIMonsterDuel <name> win (the player swims or runs as a player can, gets out of the way of what it sees coming, hits for 10 every 0.9 s within reach) | lose (stands still and doesn't hit back until down) [crag] [nopics]. Pictures play_mon_<name>_duel_*.jpg from the player's eyes")]
		public static void MonsterDuelCommand(string[] args) { StartTest(OnNormal(MonsterDuelOn(args ?? new string[0]))); }

		static IEnumerator MonsterDuelOn(string[] args)
		{
			if (!CvInTestWorld("monster duel")) yield break;
			if (!Raft_Network.IsHost) { Fail("monster duel: run as the host"); yield break; }
			MonsterKind k = args.Select(MonsterKinds.Of).FirstOrDefault(x => x != null); if (k == null) { Fail("monster duel: which monster?"); yield break; }
			bool win = !args.Contains("lose"), pics = !args.Contains("nopics"), there = false; monsterDeep = false; monsterWrong.Clear(); MonsterClock(1f); yield return EnsureAlive();
			yield return MonsterMeadow(args.Contains("crag") ? MonsterCrag : MonsterIsland, x => there = x); if (!there) yield break;
			for (float w = 0f; w < 40f && MonsterAt(k.Name) == null; w += 0.5f) yield return new WaitForSeconds(0.5f);
			MonsterBody b = MonsterAt(k.Name); if (b == null) { Fail("monster duel: no " + k.Name + " there"); yield break; }
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; Stat_Health its = b.Ai.networkEntity.stat_health, mine = me.Stats.stat_health; float s = b.Scale; monsterTag = s > 1.2f ? "boss_" : "";
			foreach (MonsterBody other in MonsterBody.All) if (other != null && other.Brain != null) other.Brain.OnlyAct = other == b ? -1 : 99;
			MonsterStand(me, b, MonsterOpen(b, 7f * Mathf.Max(1f, s * 0.8f))); LookAt(me, b.Middle); KeepAlive(me);
			float t = 0f, next = 0f, least = mine.Max, longest = 0f; int hits = 0, act = -1, landed = b.Landed, seen = 0; var used = new int[8]; Vector3 aside = Vector3.zero; bool down = false;
			for (; t < 300f && b != null && !b.Dead; t += Time.deltaTime)
			{
				yield return null; if (b == null || b.Dead) break;
				// (only what a long test would take: no air, food or water lost; the health is the fight's)
				float health = mine.Value; KeepAlive(me); mine.Value = health; least = Mathf.Min(least, health);
				if (health <= 0f || me.PlayerScript.IsDead) { down = true; break; }
				longest = b.Holding ? Mathf.Max(longest, Time.time - b.HeldAt) : longest;
				if (b.Act != act) { act = b.Act; aside = Vector3.zero; if (act >= 0 && act < used.Length) used[act]++; }
				float at = act >= 0 ? b.ActTime : 0f; MonsterAttack a = act >= 0 && act < k.Attacks.Length ? k.Attacks[act] : null;
				if (pics && act >= 0 && a != null && a.Damage > 0f && (seen & 1 << act) == 0 && at > b.Moves.Acts[act].Hits[0] - 0.12f) { seen |= 1 << act; MonsterClock(0.01f); yield return PlayPicture("mon_" + monsterTag + k.Name + "_duel_" + (win ? "win" : "lose") + act, me.FeetPosition + Vector3.up * 1.6f, b.Middle, MonsterWet(b) ? 14f : 0f); MonsterClock(1f); }
				if (!win) { LookAt(me, b.Middle); continue; }
				Vector3 to = b.Middle - (me.FeetPosition + Vector3.up * 0.9f), flat = Vector3.ProjectOnPlane(to, Vector3.up); float near = b.HitBoxDistance(me.FeetPosition + Vector3.up * 1.2f), pace = MonsterWet(b) ? 3f : 5f; Vector3 go = Vector3.zero;
				if (a != null && a.Damage > 0f && at > 0.37f && at < b.Moves.Acts[act].Hits.Last() + 0.3f && !b.Holding) { if (aside == Vector3.zero) aside = a.Reach == MonsterReach.Ball || a.Reach == MonsterReach.Arc ? -flat.normalized : Vector3.Cross(Vector3.up, flat).normalized * (UnityEngine.Random.value < 0.5f ? -1f : 1f); go = aside; }
				else if (near > 1.4f && !b.Holding) go = MonsterWet(b) ? to.normalized : flat.normalized;
				CharacterController c = me.PersonController.controller; if (go != Vector3.zero && c != null && c.enabled) c.Move(go * pace * Time.deltaTime);
				if (t > next && near < 2.4f && (go != aside || aside == Vector3.zero)) { next = t + 0.9f; hits++; host.DamageEntity(b.Ai.networkEntity, b.transform, 10f, b.Middle, Vector3.up, EntityType.Player); }
			}
			if (b == null) { Fail("monster duel: " + k.Name + " is gone"); yield break; }
			string how = " after " + t.ToString("F0") + " s: " + hits + " hits on it, " + its.Value.ToString("F0") + "/" + its.Max.ToString("F0") + " left; " + (b.Landed - landed) + " hits on the player, whose health went down to " + least.ToString("F0") + "/" + mine.Max.ToString("F0") + "; attacks begun " + string.Join(" ", k.Attacks.Select(x => used[x.Act].ToString()).ToArray()) + (longest > 0f ? "; held for " + longest.ToString("F1") + " s at most" : "");
			if (win) MonsterCheck(b.Dead && !down, k.Name + ": " + (b.Dead ? "beaten" : down ? "the player went down" : "still alive") + how);
			else
			{
				MonsterCheck(down && !b.Dead, k.Name + ": " + (down ? "the player went down" : "the player is still up") + how);
				for (float w = 0f; w < 8f && (b.Holding || b.Brain.Now == MonsterBrain.Doing.Attacks); w += 0.25f) yield return new WaitForSeconds(0.25f);
				MonsterCheck(!b.Holding && b.Brain.Now != MonsterBrain.Doing.Attacks, k.Name + ": leaves a player who is down alone (" + b.Brain.Now + ")"); yield return EnsureAlive(); MonsterCheck(!me.PlayerScript.IsDead && mine.Value > 0f, "the player is up again");
			}
			foreach (MonsterBody other in MonsterBody.All) if (other != null && other.Brain != null) other.Brain.OnlyAct = -1;
			if (monsterWrong.Count == 0) Log("PASS: monster duel"); else Fail("monster duel: " + string.Join("; ", monsterWrong.ToArray()));
		}

		/// <summary>A coil: whoever is caught can't swim out of it, is squeezed as often as it says, and is free at once when it is hit; one it missed it doesn't hold.</summary>
		static IEnumerator MonsterCoil(Network_Player me, MonsterBody b, MonsterAttack a, bool pics)
		{
			string n = b.Kind.Name; float[] squeezes = b.Moves.Acts[a.Act].Hits; Network_Host host = ComponentManager<Network_Host>.Value;
			for (int round = 0; round < 2; round++)
			{
				b.Brain.OnlyAct = 99; for (float w = 0f; w < 8f && b.Brain.Now == MonsterBrain.Doing.Attacks; w += Time.deltaTime) yield return null;
				Vector3 feet = MonsterOpen(b, a.To * 0.5f * b.Scale); feet.y = b.Middle.y - 0.9f; MonsterStand(me, b, feet + Vector3.up * (me.transform.position.y - me.FeetPosition.y)); LookAt(me, b.Middle); KeepAlive(me); yield return new WaitForSeconds(0.6f);
				int old = b.Landed, gone = b.Brain.Attacked[a.Act + 1]; float t0 = Time.time, far = 0f, held = 0f, free = 0f; bool shot = false, own = false, hurt = false; if (!b.Brain.Force(a.Act)) { MonsterCheck(false, n + ": its coil doesn't start"); yield break; }
				for (; Time.time - t0 < 2.6f / b.Slow && !b.Holding; ) yield return null;
				MonsterCheck(b.Holding, n + ": coils round a player who stands still"); if (!b.Holding) yield break;
				float t1 = Time.time;
				while (b != null && !b.Dead && Time.time - t1 < 8f && (b.Holding || free < 0.5f))
				{
					yield return null; if (b.Holding) held = Time.time - t1; else free += Time.deltaTime;
					// (swims for its life, to the side)
					CharacterController c = me.PersonController.controller; if (c != null && c.enabled && b.Holding) c.Move(b.Holder.right * 3f * Time.deltaTime); if (b.Holding && held > 0.5f) far = Mathf.Max(far, (me.FeetPosition + Vector3.up * 0.9f - b.Middle).magnitude);
					if (pics && round == 0 && !shot && held > 1.35f) { shot = true; yield return MonsterPicture(b, "coil", 40f, 3.4f, 0.9f); }
					if (pics && round == 0 && !own && held > 1.9f) { own = true; Vector3 eye = me.FeetPosition + Vector3.up * 1.6f; MonsterClock(0.01f); yield return PlayPicture("mon_" + monsterTag + n + "_coil_eyes", eye, b.Joint("head"), 14f); MonsterClock(1f); }
					if (round == 1 && !hurt && held > 0.6f) { hurt = true; host.DamageEntity(b.Ai.networkEntity, b.transform, 5f, b.Middle, Vector3.up, EntityType.Player); t0 = Time.time; }
				}
				int got = b.Landed - old; KeepAlive(me);
				if (round == 0) { MonsterCheck(far < (a.Deep != null ? a.Ahead + 0.5f : 0.6f) * b.Scale + 0.3f, n + ": held for " + held.ToString("F1") + " s, never more than " + far.ToString("F2") + " m from the middle of its coils although the player swam"); MonsterCheck(got == squeezes.Length, n + ": squeezed " + got + " of " + squeezes.Length + " times"); }
				else MonsterCheck(hurt && held < 1.2f && got == 1, n + ": hit in the ribs it lets go after " + (held - 0.6f).ToString("F2") + " s, " + got + " squeeze(s)");
				for (float w = 0f; w < 3f && (me.FeetPosition + Vector3.up * 0.9f - b.Middle).magnitude < 2f * b.Scale; w += Time.deltaTime) yield return null;
				MonsterCheck(b.Brain.Attacked[a.Act + 1] == gone + 1 && (me.FeetPosition + Vector3.up * 0.9f - b.Middle).magnitude >= 1.9f * b.Scale, n + ": lets go and swims off, " + (me.FeetPosition + Vector3.up * 0.9f - b.Middle).magnitude.ToString("F1") + " m away");
			}
		}

		/// <summary>A boss (health more than the kind's own): its phase starts at half health, and it uses the attack kept for it.</summary>
		static IEnumerator MonsterPhase(Network_Player me, MonsterBody b, CreatureSpawnPoint spot)
		{
			string n = b.Kind.Name; Stat_Health h = b.Ai.networkEntity.stat_health; int started = BossPhases.Started; Network_Host host = ComponentManager<Network_Host>.Value;
			for (int i = 0; i < 40 && h.Value > h.Max * 0.46f; i++) { host.DamageEntity(b.Ai.networkEntity, b.transform, Mathf.Max(4f, h.Max * 0.06f), b.Middle, Vector3.up, EntityType.Player); yield return null; }
			for (float w = 0f; w < 4f && !BossPhases.InPhase(monsterEntry, spot); w += 0.2f) { KeepAlive(me); yield return new WaitForSeconds(0.2f); }
			MonsterCheck(BossPhases.InPhase(monsterEntry, spot) && BossPhases.Started > started, n + ": its boss phase starts at " + h.Value.ToString("F0") + " of " + h.Max.ToString("F0"));
			MonsterAttack own = b.Kind.Attacks.FirstOrDefault(a => a.Boss); if (own == null) yield break;
			int before = b.Brain.Attacked[own.Act]; b.Brain.OnlyAct = -1;
			for (float w = 0f; w < 25f && b != null && b.Brain.Attacked[own.Act] == before; w += 0.25f) { if ((me.FeetPosition - b.transform.position).magnitude > own.To * b.Scale) MonsterStand(me, b, MonsterNear(b, own.To * 0.6f * b.Scale, 0f)); if (b.Kind.Shy) LookAt(me, me.transform.position * 2f - b.transform.position); KeepAlive(me); yield return new WaitForSeconds(0.25f); }
			MonsterCheck(b != null && b.Brain.Attacked[own.Act] > before, n + ": uses its boss attack " + own.Act);
		}

		[ConsoleCommand(name: "CIMonsterLife", docs: "Dev, world (host, 'CI ...', island 'Monster Meadow'): the monsters on their own - CIMonsterLife way (the lion gives up and goes home, the straw man stands still while looked at, sleepers sleep on when nobody is near, peaceful leaves the player alone) / mark (hurts and kills some; CISave after) / check (after loading the world: the killed stay gone, the others are back whole, with their models) / meadow, bosses (only brings 'Monster Meadow' or 'Monster Crag' and stands far from them all, for a joined player to fight)")]
		public static void MonsterLifeCommand(string[] args) { StartTest(MonsterLifeRoutine(args != null && args.Length > 0 ? args[0] : "way")); }

		static IEnumerator MonsterLifeRoutine(string part)
		{
			if (!CvInTestWorld("monster life")) yield break; bool there = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow(part == "bosses" ? MonsterCrag : MonsterIsland, x => there = x); if (!there) yield break;
			if (part == "bosses" || part == "meadow")
			{
				int want = monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).Count(p => p.Kind != null && p.Kind.Monster != null); for (float w = 0f; w < 40f && MonsterBody.All.Count(b => b != null && !b.Dead) < want; w += 0.5f) yield return new WaitForSeconds(0.5f);
				MonsterCheck(MonsterBody.All.Count(b => b != null && !b.Dead) == want && want > 0, want + " monsters there"); MonsterAway(RAPI.GetLocalPlayer());
				if (monsterWrong.Count == 0) Log("PASS: monster life " + part); else Fail("monster life " + part + ": " + string.Join("; ", monsterWrong.ToArray())); yield break;
			}
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; string[] killed = { "Lion", "GiantToad", "StormJelly" };
			for (float w = 0f; w < 40f && MonsterBody.All.Count(b => b != null && !b.Dead) < MonsterKinds.All.Count(k => k.Deep == null) - (part == "check" ? killed.Length : 0); w += 0.5f) yield return new WaitForSeconds(0.5f);
			if (part == "mark")
			{
				foreach (string n in killed) { MonsterBody b = MonsterAt(n); if (b != null) host.DamageEntity(b.Ai.networkEntity, b.transform, 5000f, b.Middle, Vector3.up, EntityType.Player); }
				MonsterBody crab = MonsterAt("GiantCrab"); if (crab != null) host.DamageEntity(crab.Ai.networkEntity, crab.transform, 40f, crab.Middle + crab.transform.forward * -1f, Vector3.up, EntityType.Player);
				yield return new WaitForSeconds(3f); foreach (string n in killed) MonsterCheck(MonsterAt(n) == null, n + ": beaten before the save");
			}
			else if (part == "check")
			{
				yield return new WaitForSeconds(4f);
				foreach (MonsterKind k in MonsterKinds.All.Where(x => x.Deep == null))
				{
					MonsterBody b = MonsterAt(k.Name); if (killed.Contains(k.Name)) { MonsterCheck(b == null, k.Name + ": still beaten after loading"); continue; }
					if (b == null) { MonsterCheck(false, k.Name + ": gone after loading"); continue; }
					MonsterStand(me, b, MonsterDry(b, Mathf.Max(k.Sight, k.Wakes) * 1.35f + 2f)); for (float w = 0f; w < 10f && b != null && b.Skin == null; w += 0.1f) yield return new WaitForSeconds(0.1f);
					Stat_Health h = b.Ai.networkEntity.stat_health; MonsterCheck(b.Skin != null && Mathf.Abs(h.Max - k.Health) < 0.6f, k.Name + ": back after loading, health " + h.Value.ToString("F0") + "/" + h.Max.ToString("F0"));
				}
			}
			else
			{
				MonsterBody lion = MonsterAt("Lion");
				MonsterCheck(lion != null, "Lion: there");
				if (lion != null)
				{
					Vector3 home = lion.transform.position; MonsterStand(me, lion, MonsterOpen(lion, 9f)); for (float w = 0f; w < 10f && lion.Brain.Attacked.Sum() == 0; w += 0.2f) { KeepAlive(me); yield return new WaitForSeconds(0.2f); }
					Vector3 away = MonsterMiddle(); Vector3 d = home - away; d.y = 0f; Vector3 far = away - d.normalized * 40f; far.y = lion.OnGround(far).y; float up = me.transform.position.y - me.FeetPosition.y; PlayerMove.To(me, far + Vector3.up * (up + 0.1f), ControllerType.Ground);
					float took = 0f; for (; took < 45f && (lion.Brain.GaveUp.Length == 0 || (lion.transform.position - home).magnitude > 7f); took += 0.25f) { KeepAlive(me); yield return new WaitForSeconds(0.25f); }
					MonsterCheck(lion.Brain.GaveUp.Length > 0 && (lion.transform.position - home).magnitude <= 7f, "Lion: gave up (" + lion.Brain.GaveUp + ") and was home after " + took.ToString("F0") + " s, " + (lion.transform.position - home).magnitude.ToString("F1") + " m from its spot");
				}
				MonsterBody straw = MonsterAt("StrawMan");
				if (straw != null)
				{
					MonsterStand(me, straw, MonsterOpen(straw, 9f)); float went = 0f; Vector3 last = straw.transform.position; bool froze = false;
					for (float w = 0f; w < 5f; w += Time.deltaTime) { LookAt(me, straw.Middle); KeepAlive(me); yield return null; if (w > 1f) { went += (straw.transform.position - last).magnitude; froze |= straw.Frozen; } last = straw.transform.position; }
					MonsterCheck(froze && went < 0.15f, "StrawMan: looked at, it moved " + went.ToString("F2") + " m in 4 s");
					float d0 = (straw.transform.position - me.FeetPosition).magnitude, near = d0; for (float w = 0f; w < 5f && near > 3f; w += Time.deltaTime) { LookAt(me, me.transform.position * 2f - straw.transform.position); KeepAlive(me); yield return null; near = Mathf.Min(near, (straw.transform.position - me.FeetPosition).magnitude); }
					MonsterCheck(near < d0 - 2.5f, "StrawMan: not looked at, it came from " + d0.ToString("F1") + " to " + near.ToString("F1") + " m (" + straw.Brain.Now + ", gave up '" + straw.Brain.GaveUp + "', frozen " + straw.Frozen + ", " + MonsterSight(straw, me) + ")");
				}
				MonsterBody chest = MonsterAt("GiantToad"); if (chest != null) { MonsterStand(me, chest, MonsterNear(chest, 6f, 90f)); yield return new WaitForSeconds(4f); MonsterCheck(!chest.Awake, "GiantToad: sits like a stone with a player 6 m away"); }
				GameMode was = GameModeValueManager.GetCurrentGameModeValue().gameMode;
				try
				{
					GameModeValueManager.SelectCurrentGameMode(GameMode.Peaceful); int landed = MonsterFx.Landed;
					foreach (string n in new[] { "CaveCrawler", "GulperEel", "Snapvine" }) { MonsterBody b = MonsterAt(n); if (b == null) { MonsterCheck(false, n + ": not there"); continue; } int a0 = b.Brain.Attacked.Sum(); MonsterStand(me, b, MonsterNear(b, 2.5f, 0f)); for (float w = 0f; w < 6f; w += 0.25f) { KeepAlive(me); yield return new WaitForSeconds(0.25f); } MonsterCheck(b.Brain.Attacked.Sum() == a0, n + ": leaves the player alone in a Peaceful world"); }
					MonsterCheck(MonsterFx.Landed == landed, "Peaceful: no hit on the player");
				}
				finally { GameModeValueManager.SelectCurrentGameMode(was); }
				MonsterAway(me);
			}
			if (monsterWrong.Count == 0) Log("PASS: monster life " + part); else Fail("monster life " + part + ": " + string.Join("; ", monsterWrong.ToArray()));
		}

		static string MonsterLootText(List<KeyValuePair<string, int>> l) { return string.Join(", ", l.Select(x => x.Value + " " + x.Key).ToArray()); }

		/// <summary>What can be taken from a body is what its number in the world throws: the same on every machine.</summary>
		static bool MonsterLootRight(MonsterBody b, PickupChanneling take)
		{
			List<KeyValuePair<string, int>> want = MonsterGear.LootOf(b.Kind, b.Ai.ObjectIndex, b.IsBoss);
			return want.Count > 0 && string.Join(",", want.Select(x => x.Key + x.Value).ToArray()) == string.Join(",", take.YieldHandler.Yield.Where(x => !x.item.UniqueName.StartsWith("Blueprint_DI_", StringComparison.Ordinal)).Select(x => x.item.UniqueName + x.amount).ToArray());
		}

		[ConsoleCommand(name: "CIMonsterLoot", docs: "Dev, anywhere in a world: every item a monster may give is there in Raft, what is always there always is, and two bodies seldom give the same (one line per monster)")]
		public static void MonsterLootCommand(string[] args)
		{
			monsterWrong.Clear();
			foreach (MonsterKind k in MonsterKinds.All.Where(x => x.Deep == null))
			{
				foreach (MonsterLoot l in k.Loot) MonsterCheck(ItemManager.GetItemByName(l.Item) != null, k.Name + ": Raft has " + l.Item);
				var rolls = Enumerable.Range(1000, 400).Select(i => MonsterKinds.RollLoot(k, (uint)i)).ToList(); int different = rolls.Select(MonsterLootText).Distinct().Count(), same = Enumerable.Range(1, 399).Count(i => MonsterLootText(rolls[i]) == MonsterLootText(rolls[i - 1]));
				MonsterCheck(rolls.All(r => k.Loot.Where(l => l.Chance >= 100).All(l => r.Any(x => x.Key == l.Item && x.Value >= l.From && x.Value <= l.To))), k.Name + ": what is always there is there");
				MonsterCheck(rolls.All(r => r.Count <= MonsterKinds.MostLoot && r.Count > 0) && different > 100 && same < 12, k.Name + ": " + different + " different in 400, " + same + " the same as the one before, " + rolls.Average(r => r.Count).ToString("F1") + " things each; such as " + MonsterLootText(rolls[0]) + " | " + MonsterLootText(rolls[1]) + " | " + MonsterLootText(rolls[2]));
				foreach (MonsterLoot l in k.Loot.Where(l => l.Chance < 100)) { float part = 100f * rolls.Count(r => r.Any(x => x.Key == l.Item)) / 400f; if (part < l.Chance * 0.6f || part < 1f) MonsterCheck(false, k.Name + ": " + l.Item + " in " + part.ToString("F0") + " of 100, wanted " + l.Chance); }
			}
			if (monsterWrong.Count == 0) Log("PASS: monster loot"); else Fail("monster loot: " + string.Join("; ", monsterWrong.ToArray()));
		}

		[ConsoleCommand(name: "CIMonsterState", docs: "Dev, two players: one 'MONSTATE' line per monster as this machine has it (place, awake, act, health, dead, model) - the same on both")]
		public static void MonsterStateCommand(string[] args)
		{
			IslandWorldState.Entry e = IslandWorldState.Islands.Where(x => (x.HostName == MonsterIsland || x.HostName == MonsterCrag) && x.Root != null).OrderBy(x => x.HostName).FirstOrDefault(); Vector3 o = e != null ? e.Root.transform.position : Vector3.zero, mid = Vector3.zero; if (e != null) { monsterEntry = e; mid = MonsterMiddle(); }
			// (the bosses' island first, when both are in the world: only what lives there)
			foreach (MonsterBody b in MonsterBody.All.Where(b => b != null && (b.transform.position - mid).magnitude < 190f).OrderBy(b => b.transform.position.x).OrderBy(b => b.Kind.Index)) { Vector3 p = b.transform.position - o; Stat_Health h = b.Ai.networkEntity.stat_health; Log("MONSTATE " + b.Kind.Name + " at " + p.x.ToString("F0") + " " + p.y.ToString("F0") + " " + p.z.ToString("F0") + " awake " + b.Awake + " health " + h.Value.ToString("F0") + "/" + h.Max.ToString("F0") + " dead " + b.Dead + " loot " + MonsterLootText(MonsterKinds.RollLoot(b.Kind, b.Ai.ObjectIndex)).Replace(", ", "+") + " size " + b.Scale.ToString("F2") + " model " + (b.Skin != null)); }
			Log("MONSTATE end, " + MonsterBody.All.Count + " (host " + Raft_Network.IsHost + ")");
		}

		[ConsoleCommand(name: "CIMonsterGuest", docs: "Dev, two players, on the joined one (island 'Monster Meadow' brought by the host): fight (goes to every monster, sees it come and attack, is hit by it or steps back, hits it for 10) / kill (kills every one and finds its body to take from), and 'crag' for the bosses of 'Monster Crag' (CIMonsterLife bosses), and names for only those. Compare CIMonsterState of both after each")]
		public static void MonsterGuestCommand(string[] args) { StartTest(MonsterGuestRoutine(args ?? new string[0])); }

		static IEnumerator MonsterGuestRoutine(string[] args)
		{
			if (Raft_Network.IsHost) { Fail("monster guest: run on the joined player"); yield break; }
			bool kill = args.Contains("kill"), there = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow(args.Contains("crag") ? MonsterCrag : args.Contains("deep") ? "Monster Deep" : MonsterIsland, x => there = x); if (!there) { Fail("monster guest: the island isn't here"); yield break; }
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value;
			var placed = new HashSet<MonsterKind>(monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).Where(p => p.Kind != null && p.Kind.Monster != null).Select(p => p.Kind.Monster)); MonsterCheck(placed.Count > 0, placed.Count + " kinds placed on " + monsterEntry.HostName);
			foreach (MonsterKind k in MonsterKinds.All.Where(x => placed.Contains(x) && (args.Contains(x.Name) || !MonsterKinds.All.Any(y => args.Contains(y.Name)))))
			{
				MonsterBody b = MonsterBody.All.FirstOrDefault(x => x != null && x.Kind == k && !x.Dead);
				// (Raft sends a joined player only the animals near it: go there first)
				if (b == null) { yield return MonsterGoSpot(me, k); for (float w = 0f; w < 12f && b == null; w += 0.25f) { yield return new WaitForSeconds(0.25f); b = MonsterBody.All.FirstOrDefault(x => x != null && x.Kind == k && !x.Dead); } }
				if (b == null) { MonsterCheck(false, k.Name + ": not on this machine"); continue; }
				MonsterStand(me, b, MonsterNear(b, kill ? 6f : k.Rooted ? 2.4f : k.Wakes > 0f ? k.Wakes * 0.6f : 3f * Mathf.Max(1f, b.Scale), 0f)); for (float w = 0f; w < 10f && b != null && b.Skin == null; w += 0.1f) yield return new WaitForSeconds(0.1f);
				if (b == null || b.Skin == null) { MonsterCheck(false, k.Name + ": no model here"); continue; }
				CreatureSpawnPoint spot = monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).FirstOrDefault(p => p.Kind != null && p.Kind.Monster == k); float size = spot != null ? ObjectProps.Size(spot.Props) : 1f; MonsterCheck(Mathf.Abs(b.Scale - size) < 0.02f, k.Name + ": size " + b.Scale.ToString("F2") + " here (wanted " + size.ToString("F2") + ")");
				Stat_Health h = b.Ai.networkEntity.stat_health;
				if (!kill)
				{
					int acts = 0, last = -1, landed = b.Landed; if (k.Shy) LookAt(me, me.transform.position * 2f - b.transform.position); float t = 0f;
					for (; t < 14f && b != null && !(acts > 0 && b.Landed > landed); t += Time.deltaTime) { yield return null; if (b == null) break; if (b.Act >= 0 && b.Act != last) acts++; last = b.Act; if (b.Landed == landed) KeepAlive(me); if (k.Shy) LookAt(me, me.transform.position * 2f - b.transform.position); }
					MonsterCheck(acts > 0, k.Name + ": attacks seen here " + acts + " in " + t.ToString("F1") + " s, hits on this player " + (b.Landed - landed) + (b == null ? ", gone" : (b.Frozen ? ", frozen" : "") + ", " + (me.FeetPosition - b.transform.position).magnitude.ToString("F1") + " m away")); MonsterCheck(b.Landed > landed, k.Name + ": hits this player who stands still"); KeepAlive(me); if (b == null) continue;
					float was = h.Value; host.DamageEntity(b.Ai.networkEntity, b.transform, 10f, b.Middle, Vector3.up, EntityType.Player); for (float w = 0f; w < 2f && h.Value >= was; w += 0.1f) yield return new WaitForSeconds(0.1f);
					MonsterCheck(h.Value < was, k.Name + ": this player's hit took " + (was - h.Value).ToString("F1") + ", now " + h.Value.ToString("F0") + "/" + h.Max.ToString("F0"));
				}
				else
				{
					host.DamageEntity(b.Ai.networkEntity, b.transform, 5000f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(2.8f); PickupChanneling take = b != null ? b.Ai.pickupItemChanneling : null; Collider box = take != null ? HarmonyLib.Traverse.Create(take).Field("pickupCollider").GetValue<Collider>() : null;
					MonsterCheck(b != null && b.Dead && box != null && box.enabled && MonsterLootRight(b, take), k.Name + ": killed by this player, its body can be taken from here: " + (take != null && take.YieldHandler != null ? string.Join(", ", take.YieldHandler.Yield.Where(c => c != null && c.item != null).Select(c => c.amount + " " + c.item.UniqueName).ToArray()) : "nothing"));
				}
				yield return EnsureAlive();
			}
			MonsterAway(me); if (monsterWrong.Count == 0) Log("PASS: monster guest " + (kill ? "kill" : "fight")); else Fail("monster guest: " + string.Join("; ", monsterWrong.ToArray()));
		}

		static IEnumerator MonsterGoSpot(Network_Player me, MonsterKind k)
		{
			CreatureSpawnPoint p = monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).FirstOrDefault(x => x.Kind != null && x.Kind.Monster == k); if (p == null) yield break;
			PlayerMove.To(me, p.transform.position + p.transform.right * 9f + Vector3.up * (k.Water ? 0f : 3f), k.Water ? ControllerType.Water : ControllerType.Ground); KeepAlive(me); yield return new WaitForSeconds(0.5f);
		}
	}
}
