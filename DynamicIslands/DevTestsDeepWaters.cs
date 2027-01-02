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
	/// <summary>The ten big sea monsters and their waters: they let go of who swims off, can't be worn down by somebody they can't get at, and a beaten one stays beaten when the island comes back (CIDeepMonsters waters / shore / saved; island 'Monster Deep').</summary>
	public static partial class DevTests
	{
		/// <summary>The height of the island at a place, or null where the island has no ground at all.</summary>
		static float? DeepGround(Vector3 p) { RaycastHit h; return Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out h, 140f, 1 << IslandSpawner.TerrainLayer, QueryTriggerInteraction.Ignore) ? h.point.y : (float?)null; }

		/// <summary>The nearest place to there whose ground lies between these heights; null: none within 110 m.</summary>
		static Vector3? DeepSpot(Vector3 from, float low, float high, float first = 4f)
		{
			for (float r = first; r < 110f; r += 2f) for (int i = 0; i < 24; i++) { Vector3 p = from + Quaternion.AngleAxis(i * 15f, Vector3.up) * Vector3.forward * r; float? y = DeepGround(p); if (y.HasValue && y.Value >= low && y.Value <= high) { p.y = y.Value; return p; } }
			return null;
		}

		/// <summary>The way off over the deepest water, so many metres of it.</summary>
		static Vector3 DeepWayOff(Vector3 home, float far)
		{
			Vector3 best = Vector3.forward; float most = -1f; for (int i = 0; i < 24; i++) { Vector3 d = Quaternion.AngleAxis(i * 15f, Vector3.up) * Vector3.forward; float least = 99f; for (float r = 4f; r <= far; r += 4f) least = Mathf.Min(least, -SandUnder(home + d * r)); if (least > most) { most = least; best = d; } }
			return best;
		}

		static IEnumerator DeepWaters(string[] names, bool shore)
		{
			string what = shore ? "deep monsters' shore" : "deep monsters' waters";
			if (!CvInTestWorld(what)) yield break; if (!Raft_Network.IsHost) { Fail(what + ": run as the host"); yield break; }
			bool there = false; monsterDeep = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow("Monster Deep", x => there = x); if (!there) yield break;
			Network_Player me = RAPI.GetLocalPlayer(); for (float w = 0f; w < 90f && names.Any(n => !DeepThere(n)); w += 0.5f) yield return new WaitForSeconds(0.5f);
			foreach (string name in names)
			{
				MonsterBody b = MonsterAt(name); if (!DeepThere(name)) { MonsterCheck(false, name + ": not there"); continue; }
				foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = o == b ? -1 : 99;
				if (shore) yield return DeepShot(me, b); else yield return DeepLeave(me, b);
			}
			foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = -1;
			if (monsterWrong.Count == 0) Log("PASS: " + what + " (" + names.Length + ")"); else Fail(what + ": " + string.Join("; ", monsterWrong.ToArray()));
		}

		/// <summary>It is after somebody. (Not by its Target: one held still by OnlyAct 99 is given the player as one and keeps it on its rounds.)</summary>
		static bool DeepHunts(MonsterBrain brain) { return brain.Now == MonsterBrain.Doing.Follows || brain.Now == MonsterBrain.Doing.Attacks; }

		/// <summary>It comes for a swimmer, who then swims off over deep water: it follows no farther than its waters go, lets go, and is at home again soon.</summary>
		static IEnumerator DeepLeave(Network_Player me, MonsterBody b)
		{
			string name = b.Kind.Name; MonsterKind k = b.Kind; MonsterBrain brain = b.Brain; Vector3 home = brain.Home, off = DeepWayOff(home, k.Leash + 30f); float up = me.transform.position.y - me.FeetPosition.y; Func<Vector3, Vector3> at = p => new Vector3(p.x, Mathf.Clamp(home.y + 0.5f, SandUnder(p) + 1.2f, -2f), p.z) + Vector3.up * up;
			float w = 0f, closer = 0f; for (; w < 30f && b != null && !DeepHunts(brain); w += Time.deltaTime) { KeepAlive(me); if (w >= closer) { closer += 5f; PlayerMove.To(me, at(b.Middle + off * Mathf.Min(9f, k.Sight * 0.6f)), ControllerType.Water); } yield return null; }
			if (b == null) { MonsterCheck(false, name + ": gone"); yield break; } MonsterCheck(DeepHunts(brain), name + ": comes for a swimmer after " + w.ToString("F0") + " s"); if (!DeepHunts(brain)) yield break;
			float far = 0f, mine = 0f, let = -1f; Vector3 me0 = me.FeetPosition; for (float t = 0f; t < 30f && b != null; t += Time.deltaTime)
			{
				mine = Mathf.Min(mine + 4.5f * Time.deltaTime, k.Leash + 45f); PlayerMove.To(me, at(me0 + off * mine), ControllerType.Water); KeepAlive(me); yield return null; if (b == null) break; far = Mathf.Max(far, Vector3.ProjectOnPlane(b.transform.position - home, Vector3.up).magnitude); if (DeepHunts(brain)) let = -1f; else if (let < 0f) let = t;
			}
			if (b == null) { MonsterCheck(false, name + ": gone while it followed"); yield break; }
			MonsterCheck(far < k.Leash + 5f, name + ": never more than " + far.ToString("F0") + " m from its home (its waters: " + k.Leash.ToString("F0") + ")"); MonsterCheck(let >= 0f, name + ": lets go of somebody who swims off after " + let.ToString("F0") + " s");
			for (w = 0f; w < 45f && b != null && (brain.Now != MonsterBrain.Doing.Strolls || Vector3.ProjectOnPlane(b.transform.position - home, Vector3.up).magnitude > 17f); w += Time.deltaTime) { KeepAlive(me); yield return null; }
			MonsterCheck(b != null && w < 45f, name + ": on its rounds at home again " + w.ToString("F0") + " s later"); if (b == null) yield break;
			// somebody walks along the beach beside it: nothing of it reaches them
			Vector3? dry = DeepSpot(home, 0.6f, 6f); if (!dry.HasValue) { Log("  (" + name + ": no beach within 110 m)"); yield break; } PlayerMove.To(me, dry.Value + Vector3.up * (up + 0.15f), ControllerType.Ground); int landed = b.Landed; for (w = 0f; w < 12f && b != null; w += Time.deltaTime) { KeepAlive(me); yield return null; } MonsterCheck(b != null && b.Landed == landed, name + ": nobody on the beach is hit, " + (dry.Value - home).magnitude.ToString("F0") + " m from its home");
		}

		/// <summary>A minute of arrows (25 each, one every 1.2 s) from a beach, from water to the hips and from far off in deep water: it can't be beaten that way, and it is soon well again.</summary>
		static IEnumerator DeepShot(Network_Player me, MonsterBody b)
		{
			string name = b.Kind.Name; MonsterKind k = b.Kind; MonsterBrain brain = b.Brain; Network_Host host = ComponentManager<Network_Host>.Value; Stat_Health h = b.Ai.networkEntity.stat_health; Vector3 home = brain.Home; float up = me.transform.position.y - me.FeetPosition.y; h.Value = h.Max;
			Vector3 off = home + DeepWayOff(home, k.Leash + 20f) * (k.Leash + 14f); off.y = Mathf.Clamp(home.y, SandUnder(off) + 1.2f, -2f); var from = new[] { new KeyValuePair<string, Vector3?>("a beach", DeepSpot(home, 0.6f, 6f)), new KeyValuePair<string, Vector3?>("water to the hips", DeepSpot(home, -0.95f, -0.75f)), new KeyValuePair<string, Vector3?>("deep water far off", off) };
			for (int i = 0; i < from.Length; i++)
			{
				if (!from[i].Value.HasValue) { Log("  (" + name + ": no place for '" + from[i].Key + "' within 110 m)"); continue; } Vector3 stand = from[i].Value.Value; PlayerMove.To(me, stand + Vector3.up * (up + (i == 0 ? 0.15f : 0f)), i == 2 ? ControllerType.Water : ControllerType.Ground); yield return new WaitForSeconds(1f);
				float least = h.Max, next = 0f; int shots = 0, landed = b.Landed, dived = brain.Dived; for (float t = 0f; t < 60f && b != null && !b.Dead; t += Time.deltaTime) { if (i == 2) PlayerMove.To(me, stand + Vector3.up * up, ControllerType.Water); KeepAlive(me); if (t >= next) { next = t + 1.2f; shots++; host.DamageEntity(b.Ai.networkEntity, b.transform, 25f, b.Middle, Vector3.up, EntityType.Player); } yield return null; if (b != null) least = Mathf.Min(least, h.Value); }
				if (b == null || b.Dead) { MonsterCheck(false, name + ": shot dead from " + from[i].Key + " with " + shots + " arrows"); yield break; }
				MonsterCheck(least > h.Max * 0.7f, name + ": " + shots + " arrows from " + from[i].Key + ", " + (stand - home).magnitude.ToString("F0") + " m from its home, leave it at least " + (100f * least / h.Max).ToString("F0") + " % of its health (dived " + (brain.Dived - dived) + " times)"); MonsterCheck(b.Landed == landed, name + ": didn't hit anybody there (" + (b.Landed - landed) + ")");
				float w = 0f; for (; w < 30f && b != null && h.Value < h.Max - 0.7f; w += Time.deltaTime) { KeepAlive(me); yield return null; } MonsterCheck(b != null && w < 30f, name + ": well again " + w.ToString("F0") + " s after the last"); if (b == null) yield break;
			}
		}

		/// <summary>Saved and read again: a beaten one stays away and its net stays on the water, what lives comes back whole at its home; after the island's days the beaten one is back.</summary>
		static IEnumerator DeepSaved(string[] names)
		{
			if (!CvInTestWorld("deep monsters saved")) yield break; if (!Raft_Network.IsHost) { Fail("deep monsters saved: run as the host"); yield break; }
			bool there = false; monsterDeep = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow("Monster Deep", x => there = x); if (!there) yield break; IslandWorldState.Entry e = monsterEntry;
			string[] all = MonsterKindsDeep.All.Select(k => k.Name).ToArray(), live = all.Where(n => !names.Contains(n)).ToArray(); Network_Host host = ComponentManager<Network_Host>.Value; Network_Player me = RAPI.GetLocalPlayer(); for (float w = 0f; w < 90f && all.Any(n => !DeepThere(n)); w += 0.5f) yield return new WaitForSeconds(0.5f);
			yield return new WaitForSeconds(3f); // (one that dies within its first second and a half counts as dead before anybody came: no net)
			var keys = new List<int>(); foreach (MonsterBody o in MonsterBody.All) if (o != null && o.Brain != null) o.Brain.OnlyAct = 99;
			foreach (string name in names)
			{
				MonsterBody b = MonsterAt(name); if (!DeepThere(name)) { MonsterCheck(false, name + ": not there"); continue; } CreatureSpawnPoint spot = CreatureSpawner.SpotOf(b.Ai); if (spot != null) keys.Add(spot.StateKey); MonsterStand(me, b, b.transform.position - b.Holder.forward * 8f);
				for (int i = 0; i < 40 && b != null && !b.Dead; i++) { b.OpenUntil = Time.time + 5f; b.Opened = 0; b.FullAt = -99f; host.DamageEntity(b.Ai.networkEntity, b.transform, 400f, b.Middle, Vector3.up, EntityType.Player); KeepAlive(me); yield return new WaitForSeconds(0.2f); }
				MonsterCheck(b == null || b.Dead, name + ": beaten"); float n = 0f; for (; n < 40f && !DeepLoot.Bundles.Any(x => x.From == name); n += Time.deltaTime) { KeepAlive(me); yield return null; } MonsterCheck(n < 40f, name + ": its net came up after " + n.ToString("F0") + " s");
			}
			for (float w = 0f; w < 30f && keys.Any(x => !e.State.ContainsKey(x)); w += 0.5f) { KeepAlive(me); yield return new WaitForSeconds(0.5f); } MonsterCheck(keys.Count == names.Length && keys.All(x => e.State.ContainsKey(x)), "the island remembers " + keys.Count(x => e.State.ContainsKey(x)) + " of " + names.Length + " beaten");
			MonsterBody hurt = MonsterAt(live[0]); if (hurt != null) { MonsterStand(me, hurt, hurt.transform.position - hurt.Holder.forward * 8f); for (int i = 0; i < 6; i++) { hurt.OpenUntil = Time.time + 5f; hurt.Opened = 0; hurt.FullAt = -99f; host.DamageEntity(hurt.Ai.networkEntity, hurt.transform, 30f, hurt.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(0.2f); } Log("  " + live[0] + " left hurt: " + hurt.Ai.networkEntity.stat_health.Value.ToString("F0") + " of " + hurt.Ai.networkEntity.stat_health.Max.ToString("F0")); }
			// the nets: written and read as the world's file does it
			string[] lines = DeepLoot.WriteLines().OrderBy(x => x).ToArray(); DeepLoot.Reset(); foreach (string l in lines) { int eq = l.IndexOf('='); DeepLoot.ReadLine(l.Substring(1, eq - 1), l.Substring(eq + 1)); } string[] again = DeepLoot.WriteLines().OrderBy(x => x).ToArray(); MonsterCheck(lines.SequenceEqual(again) && names.All(n => DeepLoot.Bundles.Any(x => x.From == n)), "the nets read again are the same (" + lines.Length + " lines, " + DeepLoot.Bundles.Count() + " nets)"); if (!lines.SequenceEqual(again)) Log("  before " + string.Join(" / ", lines) + "  after " + string.Join(" / ", again));
			for (int round = 0; round < 2; round++)
			{
				int days = IslandRules.RegrowDays(e); if (round == 1) { if (days <= 0) { Log("  (on this island nothing comes back)"); break; } foreach (int x in keys) { ObjectState s; if (e.State.TryGetValue(x, out s)) { s.Day -= days; e.State[x] = s; } } }
				string[] want = round == 0 ? live : all; yield return GwReload(e); if (e.Root == null) { MonsterCheck(false, "the island came back"); break; } float w = 0f; for (; w < 90f && want.Any(n => !DeepThere(n)); w += 0.5f) { KeepAlive(me); yield return new WaitForSeconds(0.5f); } yield return new WaitForSeconds(3f); string when = round == 0 ? "read again" : days + " days later";
				MonsterCheck(want.All(DeepThere), when + ": there after " + w.ToString("F0") + " s: " + want.Count(DeepThere) + " of " + want.Length + (want.All(DeepThere) ? "" : ", missing " + string.Join(", ", want.Where(n => !DeepThere(n)).ToArray()))); if (round == 0) MonsterCheck(!names.Any(n => MonsterAt(n) != null), when + ": the beaten ones stay away");
				foreach (string n in want) { MonsterBody b = MonsterAt(n); if (b == null || b.Brain == null) continue; Stat_Health h = b.Ai.networkEntity.stat_health; float from = Vector3.ProjectOnPlane(b.transform.position - b.Brain.Home, Vector3.up).magnitude; if (h.Value < h.Max - 1f || from > 20f || MonsterBody.All.Count(x => x != null && !x.Dead && x.Kind == b.Kind) != 1) MonsterCheck(false, when + ": " + n + " with " + h.Value.ToString("F0") + " of " + h.Max.ToString("F0") + " health, " + from.ToString("F0") + " m from its home, " + MonsterBody.All.Count(x => x != null && !x.Dead && x.Kind == b.Kind) + " of them"); }
				if (round == 0) MonsterCheck(names.All(n => DeepLoot.Bundles.Count(x => x.From == n) == 1), when + ": each net is there once");
			}
			if (monsterWrong.Count == 0) Log("PASS: deep monsters saved (" + names.Length + ")"); else Fail("deep monsters saved: " + string.Join("; ", monsterWrong.ToArray()));
		}
	}
}
