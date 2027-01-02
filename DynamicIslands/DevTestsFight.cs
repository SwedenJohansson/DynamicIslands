using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>12-28: a fight fought out by one stand-in player, blow by blow, to see whether a boss can be beaten alone.
	/// The play step 'fight' (PLAY_FORMAT.md): the weapon's and armour's own numbers, the monsters' real hits, real salves.</summary>
	public partial class DevTests
	{
		// what an ordinary good player does: sees an attack this long after it began, misses every fourth, strikes once in this time
		const float FightSees = 0.4f, FightSwing = 1.05f, FightSalveTime = 2.5f;
		const int FightMisses = 4; static float quietHop;
		/// <summary>What a log calls it: one of the quiet kinds isn't named.</summary>
		static string FightName(MonsterBody b) { return b.Kind.Secret ? "the quiet one" : b.Kind.Label; }

		/// <summary>What Raft's salve puts on whoever uses it: its own buff, off the hand model (Item_ApplyBuff). Null: none found.</summary>
		static SO_Buff FightSalve(Network_Player me, string item)
		{
			// (Raft keeps the salves' hand models apart from the player until they are first held)
			foreach (Item_HealingSalve s in me.GetComponentsInChildren<Item_HealingSalve>(true).Concat(Resources.FindObjectsOfTypeAll<Item_HealingSalve>())) { Item_Base i = Traverse.Create(s).Field("healingItemToConsume").GetValue<Item_Base>(); if (i != null && i.UniqueName == item && s.healEffect != null) return s.healEffect; }
			Item_ApplyBuff[] all = me.GetComponentsInChildren<Item_ApplyBuff>(true).Concat(Resources.FindObjectsOfTypeAll<Item_ApplyBuff>()).ToArray(); foreach (Item_ApplyBuff a in all) { Item_Base i = Traverse.Create(a).Field("itemToConsume").GetValue<Item_Base>(); if (i != null && i.UniqueName == item && a.buffEffect != null) return a.buffEffect; }
			Log("  fight: no " + item + " to heal with, only " + string.Join(", ", all.Select(x => { Item_Base i = Traverse.Create(x).Field("itemToConsume").GetValue<Item_Base>(); return x.name + "/" + (i != null ? i.UniqueName : "-") + "/" + (x.buffEffect != null ? "buff" : "-"); }).Distinct().ToArray())); return null;
		}
		static float FightHeals(SO_Buff b) { try { return b == null ? 0f : Mathf.Abs(Traverse.Create(b).Property("TotalDotDamage").GetValue<int>()); } catch { return 0f; } }

		/// <summary>fight &lt;weapon&gt; &lt;none|leather|studded&gt; &lt;seconds&gt; [clocks=&lt;object&gt;,&lt;object&gt;] [until=&lt;object shown&gt;]</summary>
		static IEnumerator PlayFight(Network_Player me, string[] t, Action<bool, string> result) { return OnNormal(PlayFightOn(me, t, result)); }
		static IEnumerator PlayFightOn(Network_Player me, string[] t, Action<bool, string> result)
		{
			string weapon = t.Length > 1 ? t[1] : "Sword_Titanium", gear = t.Length > 2 ? t[2] : "leather"; float max = t.Length > 3 ? F(t[3]) : 300f;
			string rest = string.Join(" ", t.Skip(4).ToArray());
			Func<string, string> opt = k => { var m = System.Text.RegularExpressions.Regex.Match(rest, k + @"=(.+?)(?=\s+\w+=|$)"); return m.Success ? m.Groups[1].Value.Trim() : ""; };
			string[] clocks = opt("clocks").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim()).ToArray(); string until = opt("until");
			PersonController pc = me.PersonController; CharacterController cc = pc.controller; pc.SwitchControllerType(ControllerType.Ground);
			StuddedUnequipAll(me); yield return new WaitForSeconds(0.2f);
			if (gear != "none") foreach (ExtraUpgrades.Upgrade u in StuddedUps()) me.Inventory.AddItemAndEquip(gear == "leather" ? u.Base.UniqueName : u.Name);
			GrHold(me, weapon); yield return new WaitForSeconds(0.8f);
			MeleeWeapon held = me.GetComponentsInChildren<MeleeWeapon>(false).FirstOrDefault(w => w != null && w.isActiveAndEnabled && Traverse.Create(w).Field("damage").GetValue<int>() > 0);
			if (held == null) { result(false, "no weapon '" + weapon + "' in the hand"); yield break; }
			float dmg = Traverse.Create(held).Field("damage").GetValue<int>(), range = Traverse.Create(held).Field("attackRange").GetValue<float>(), salve; SO_Buff balm = FightSalve(me, "HealingSalve_Good"); salve = FightHeals(balm); float salveAt = -99f;
			Log("  fight: " + weapon + " " + dmg + " a blow, " + range.ToString("F1") + " m, armour " + gear + ", salve +" + salve.ToString("0") + ", runs " + pc.sprintSpeed.ToString("0.0") + " m/s");
			Network_Host host = ComponentManager<Network_Host>.Value;
			var by = new Dictionary<string, int>(); MonsterFx.Blow = (who, d) => { int c; string k = who + " (" + d.ToString("0") + ")"; by.TryGetValue(k, out c); by[k] = c + 1; };
			KeepAlive(me); Stat hp = me.Stats.stat_health; float was = hp.Value, lost = 0f, worst = 0f, start = Time.time, swing = 0f, salved = 0f, heard = 0f, note = Time.time, clockAt = -99f; int hits = 0, blows = 0, salves = 0, dodge = 0, rings = 0, downs = 0, clock = 0; bool miss = false; float seenAct = -1f;
			var seen = new HashSet<MonsterBody>(); var fallen = new List<string>(); float least = 100f; Vector3 side = Vector3.right; string left = ""; float calm = 0f, stuckAt = Time.time, roundUntil = 0f; int stuck = 0; Vector3 stuckFrom = Vector3.zero, round = Vector3.zero;
			while (Time.time - start < max)
			{
				yield return null; hbProg++; float dt = Time.deltaTime, now = Time.time;
				if (playEntry == null || playEntry.Root == null) { result(false, "the island went"); yield break; }
				// what it cost (Raft's own hits through the armour)
				float v = hp.Value; if (v < was - 0.5f) { lost += was - v; worst = Mathf.Max(worst, was - v); hits++; } was = v; least = Mathf.Min(least, v);
				if (me.PlayerScript.IsDead || v <= 0f) { downs++; Log("  fight: the player fell after " + (now - start).ToString("0") + " s"); yield return EnsureAlive(); KeepAlive(me); GrHold(me, weapon); was = hp.Value; if (downs >= 3) break; continue; }
				if (me.Stats.stat_hunger != null && me.Stats.stat_thirst != null) { me.Stats.stat_hunger.Normal.Value = me.Stats.stat_hunger.Normal.Max; me.Stats.stat_thirst.Normal.Value = me.Stats.stat_thirst.Normal.Max; }
				foreach (MonsterBody b in MonsterBody.All) if (b != null && b.Dead && seen.Remove(b)) fallen.Add(FightName(b) + " " + (now - start).ToString("0") + " s");
				MonsterBody[] near = MonsterBody.All.Where(b => b != null && !b.Dead && b.isActiveAndEnabled && b.Ai != null && b.Ai.networkEntity != null && (b.transform.position - me.transform.position).magnitude < (b.Ai.networkEntity.stat_health.Max >= 300f ? 160f : 60f)).OrderBy(b => b.HitBoxDistance(me.transform.position)).ToArray();
				foreach (MonsterBody b in near) seen.Add(b);
				if (until.Length > 0) { IslandObjectRef u = ScObjOf(playEntry, until); if (u != null && u.gameObject.activeInHierarchy) { left = ""; break; } }
				left = string.Join(", ", near.Select(b => FightName(b) + " " + b.Ai.networkEntity.stat_health.Value.ToString("0")).ToArray());
				if (now - note > 15f) { note = now; Log("  fight " + (now - start).ToString("0") + " s: health " + v.ToString("0") + ", lost " + lost.ToString("0") + " in " + hits + " hits, salves " + salves + ", against " + (left.Length > 0 ? left : "nobody")); }
				if (near.Length == 0) { calm += dt; if (until.Length == 0 && calm > 6f) break; continue; }
				calm = 0f;
				// a salve when it gets low: stands for it, away from them
				Vector3 at = me.transform.position; MonsterBody first = near[0];
				if (salved > 0f) { salved -= dt; if (salved <= 0f) { me.Stats.buffManager.AddBuff(balm); salveAt = Time.time; salves++; } }
				else if (v < 60f && balm != null && Time.time - salveAt > balm.BuffDuration * 0.7f) salved = FightSalveTime;
				// the clock that runs: only then the king can be hurt
				CreatureSpawnPoint spot = first.Ai.GetComponentInParent<CreatureSpawnPoint>(); MonsterBody king = near.FirstOrDefault(b => FightShielded(b));
				Vector3 go = Vector3.zero;
				MonsterBody threat = near.FirstOrDefault(b => b.Brain.Now == MonsterBrain.Doing.Attacks && b.HitBoxDistance(at) < 7f);
				if (threat != null && threat.ActStart != seenAct) { seenAct = threat.ActStart; dodge++; miss = dodge % FightMisses == 0; side = Vector3.Cross(Vector3.up, Flat(at - threat.transform.position).normalized) * (dodge % 2 == 0 ? 1f : -1f); }
				MonsterBody aim = near.FirstOrDefault(b => b != king);
				if (threat != null && !miss && threat.Kind.Stages <= 1 && now - threat.ActStart > FightSees) go = (side + Flat(at - threat.transform.position).normalized * 0.7f).normalized;
				else if (salved > 0f) go = Flat(at - first.transform.position).normalized;
				else if (king != null && clocks.Length > 0 && (aim == null || aim.HitBoxDistance(at) > 6f))
				{
					IslandObjectRef c = ScObjOf(playEntry, clocks[clock]);
					if (c == null) { clock = (clock + 1) % clocks.Length; continue; }
					if (Flat(c.transform.position - at).magnitude > 2f) go = Flat(c.transform.position - at).normalized;
					else if (now - clockAt > 1.5f) { clockAt = now; Behaviours.Fire(playEntry, c.Index, "use", true); rings++; clock = (clock + 1) % clocks.Length; }
				}
				else
				{
					MonsterBody b = aim ?? king; float far = b.HitBoxDistance(me.CameraTransform.position); Vector3 look = b.Middle; LookAt(me, look);
					if (far > range * 0.85f) go = Flat(b.transform.position - at).normalized;
					else if (now - swing > 12f && now - stuckAt < 0.1f && !b.HitBoxesAreOn) { swing = now; Log("  fight: " + FightName(b) + " out of sight for 12 s, a place that sees it"); MonsterStand(me, b, MonsterOpen(b, 4f)); }
					else if (now - swing > FightSwing && b != king && b.HitBoxesAreOn) { swing = now; host.DamageEntity(b.Ai.networkEntity, b.transform, dmg, b.Middle, Vector3.up, EntityType.Player); blows++; }
				}
				// (one with a long fight: what it does is not all where it stands - QuietGo)
				MonsterBody quiet = QuietOne(); if (quiet != null && !miss) { bool hop; Vector3 q = QuietGo(quiet, me, out hop); if (q != Vector3.zero) { go = q; roundUntil = 0f; } if (hop && now - quietHop > 0.7f) { quietHop = now; pc.SetExternalVelocity(Vector3.up * pc.jumpSpeed, 0.1f); } }
				// (against a wall or in a corner: round it, a longer way each time, and after five tries over it - a player jumps, or walks round)
				if (go != Vector3.zero)
				{
					if (now < roundUntil) go = round; else if (now - stuckAt > 0.8f)
					{
						if (Flat(at - stuckFrom).magnitude < 0.5f) { stuck++; round = Quaternion.Euler(0f, (stuck % 2 == 0 ? 1f : -1f) * (70f + 20f * (stuck % 4)), 0f) * go; roundUntil = now + 0.5f + 0.3f * stuck; if (stuck > 5) { stuck = 0; roundUntil = 0f; Log("  fight: stuck at " + at.ToString("F1") + ", set beside " + first.Kind.Label); MonsterStand(me, first, MonsterOpen(first, 5f)); } }
						else if (stuck > 0 && now > roundUntil + 3f) stuck = 0;
						stuckAt = now; stuckFrom = at;
					}
					cc.Move(go * pc.sprintSpeed * dt);
				}
				else { stuckAt = now; stuckFrom = at; }
				// (over the edge into the water: back to the last floor, as a player climbs out)
				if (ReachFeet(me).y < 0.2f) { heard += dt; if (heard > 3f) { heard = 0f; MonsterStand(me, first, MonsterOpen(first, 5f)); } } else heard = 0f;
			}
			MonsterFx.Blow = null; Log("  fight: struck by " + string.Join(", ", by.OrderByDescending(x => x.Value).Select(x => x.Key + " x" + x.Value).ToArray()));
			bool won = left.Length == 0 && downs == 0;
			Log("  fight over after " + (Time.time - start).ToString("0") + " s: " + blows + " blows, " + hits + " hits taken, " + lost.ToString("0") + " health lost (the worst " + worst.ToString("0") + ", lowest " + least.ToString("0") + "), " + salves + " salves, " + rings + " clocks, fell " + downs + " time(s); beaten: " + string.Join(", ", fallen.ToArray()) + (left.Length > 0 ? "; still there: " + left : ""));
			StuddedUnequipAll(me); KeepAlive(me);
			result(won, won ? "won alone" : downs > 0 ? "the player fell " + downs + " time(s)" : "not won in " + max + " s: " + left);
		}

		/// <summary>Its spot's boss.shieldIf holds now: blows glance off.</summary>
		static bool FightShielded(MonsterBody b)
		{
			foreach (CreatureSpawnPoint p in playEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>())
				if (ObjectProps.Get(p.Props, MechFeatures.ShieldIf).Length > 0 && p.Kind != null && p.Kind.Label == b.Kind.Label) return MechFeatures.ShieldHolds(playEntry, p);
			return false;
		}
	}
}
