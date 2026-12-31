using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using DynamicIslands.Editor;
using RaftModLoader;

namespace DynamicIslands
{
	// The playing part of a guide video (12-26): "me ..." lines of a CIGuideFilm script. The player walks, looks, reads,
	// opens and fights on the island of the last play (its `island` and `offset` lines), as a player's own eyes see it.
	public static partial class DevTests
	{
		static Func<Vector3?> gfLook;
		static float gfLookTime = 0.35f, gfYaw, gfPitch, gfYawV, gfPitchV;
		static bool gfPlaying;

		/// <summary>The head: turned softly to what is looked at, every frame.</summary>
		static IEnumerator GfHead()
		{
			Network_Player me = RAPI.GetLocalPlayer(); Vector3 e = me.CameraTransform.eulerAngles; gfYaw = e.y; gfPitch = Mathf.DeltaAngle(0f, e.x); gfYawV = gfPitchV = 0f;
			while (gfPlaying)
			{
				me = RAPI.GetLocalPlayer(); if (me == null) break;
				if (me.Stats != null)
				{
					me.Stats.stat_hunger.Normal.Value = me.Stats.stat_hunger.Normal.Max * 0.85f; me.Stats.stat_thirst.Normal.Value = me.Stats.stat_thirst.Normal.Max * 0.8f;
					if (me.Stats.stat_health.Value < me.Stats.stat_health.Max * 0.4f) me.Stats.stat_health.Value = me.Stats.stat_health.Max * 0.4f;
				}
				Vector3? to = gfLook != null ? gfLook() : null;
				if (to.HasValue && Time.deltaTime > 0f)
				{
					Vector3 d = to.Value - me.CameraTransform.position;
					if (d.sqrMagnitude > 0.05f)
					{
						float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, -70f, 70f);
						gfYaw = Mathf.SmoothDampAngle(gfYaw, yaw, ref gfYawV, gfLookTime, 400f, Time.deltaTime);
						gfPitch = Mathf.SmoothDampAngle(gfPitch, pitch, ref gfPitchV, gfLookTime, 400f, Time.deltaTime);
					}
				}
				Transform parent = me.transform.parent;
				Look(me, gfYaw - (parent != null ? parent.eulerAngles.y : 0f), gfPitch);
				yield return null;
			}
		}

		static void GfStep(Network_Player me, Vector3 dir, float speed)
		{
			CharacterController c = me.PersonController.controller; Vector3 v = dir * speed * Time.deltaTime;
			if (c != null && c.enabled && me.PersonController.controllerType == ControllerType.Ground) StandFall(me.PersonController);
			if (c != null && c.enabled) c.Move(v); else me.transform.position += v;
		}

		static MonsterBody GfMonster(string kind)
		{
			Network_Player me = RAPI.GetLocalPlayer();
			return MonsterBody.All.Where(b => b != null && !b.Dead && b.Kind.Name.Equals(kind, StringComparison.OrdinalIgnoreCase)).OrderBy(b => (b.transform.position - me.FeetPosition).sqrMagnitude).FirstOrDefault();
		}

		static Vector3 GfAt(string x, string z, string h) { Vector3 p = PlayPoint(GfF(x), GfF(z)); p.y = playEntry.Position.y + GfF(h); return p; }

		static IEnumerator GfMe(string[] t, string rest)
		{
			Network_Player me = RAPI.GetLocalPlayer();
			// (after the editor's Test button no play has named an island: the one nearest the player)
			if (me != null && (playEntry == null || playEntry.Root == null)) { playEntry = IslandWorldState.Islands.Where(e => e != null && e.Root != null).OrderBy(e => ScFlat(e.Position, me.transform.position)).FirstOrDefault(); playOffset = Vector2.zero; }
			if (t[0] == "island") // me island <rule>: the plan's island the places count from (more than one in the world)
			{
				for (int k = 0; k < 900 && (GfRuleIsland(t[1]) == null || GfRuleIsland(t[1]).Root == null); k++) { hbProg++; yield return null; }
				IslandWorldState.Entry of = GfRuleIsland(t[1]); if (of == null || of.Root == null) { gfBad++; Log("  GUIDE: no island of " + t[1]); yield break; }
				playEntry = of; playOffset = Vector2.zero; yield break;
			}
			if (t[0] == "offset") { playOffset = new Vector2(GfF(t[1]), GfF(t[2])); yield break; }
			if (me == null || playEntry == null || playEntry.Root == null) { gfBad++; Log("  GUIDE: 'me' needs a play's island and a player"); yield break; }
			if (!gfPlaying) { gfPlaying = true; DynamicIslands.instance.StartCoroutine(GfHead()); }
			string what = rest.Contains(" ") ? rest.Substring(rest.IndexOf(' ') + 1) : "";
			switch (t[0])
			{
				case "at": // me at x z [h] - on what is under that point
				{
					Vector3 p = GfAt(t[1], t[2], t.Length > 3 ? t[3] : "60");
					var hits = Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 150f, ~0, QueryTriggerInteraction.Ignore).Where(h => h.collider.GetComponentInParent<Network_Player>() == null && h.collider.GetComponentInParent<AI_NetworkBehaviour>() == null).OrderBy(h => h.distance).ToArray();
					if (hits.Length == 0) { gfBad++; Log("  GUIDE: nothing to stand on at " + t[1] + " " + t[2]); break; }
					PlayerMove.To(me, hits[0].point + Vector3.up * (me.transform.position.y - me.FeetPosition.y + 0.08f), ControllerType.Ground); yield return GfFrames(3); break;
				}
				case "water": PlayerMove.To(me, GfAt(t[1], t[2], t[3]), ControllerType.Water); yield return GfFrames(3); break;
				case "aim": // me aim x z h - looks there at once
				{
					Vector3 d = GfAt(t[1], t[2], t[3]) - me.CameraTransform.position; gfYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; gfPitch = -Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg; gfYawV = gfPitchV = 0f; gfLook = null; yield return GfFrames(2); break;
				}
				case "look": // me look x z h [seconds]
				{
					Vector3 rel = GfAt(t[1], t[2], t[3]) - playEntry.Position; float s = t.Length > 4 ? GfF(t[4]) : 1f;
					gfLookTime = s / 3.2f; gfLook = () => playEntry.Position + rel; yield return GfFrames(Mathf.RoundToInt(s * 30f)); break;
				}
				case "face": // me face <monster> [seconds]
				{
					MonsterBody b = GfMonster(t[1]); if (b == null) { gfBad++; Log("  GUIDE: no " + t[1]); break; }
					gfLookTime = 0.25f; gfLook = () => b != null ? b.Middle : (Vector3?)null; yield return GfFrames(Mathf.RoundToInt((t.Length > 2 ? GfF(t[2]) : 1f) * 30f)); break;
				}
				case "go": case "swim": // me go x z [x z ...] [look x z h] [face monster] [speed s]; me swim x z h [x z h ...] ...
					yield return GfGo(me, t); break;
				case "hold": if (!GrHold(me, what)) { gfBad++; Log("  GUIDE: can't hold " + what); } yield return GfFrames(6); break;
				case "give": RAPI.GiveItem(ItemManager.GetItemByName(t[1]), t.Length > 2 ? int.Parse(t[2]) : 1); break;
				case "read":
				{
					CustomNote note = playEntry.Root.GetComponentsInChildren<CustomNote>(true).FirstOrDefault(c => c.GetComponent<LootCrate>() == null && (c.Title ?? "").IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0);
					if (note == null) { gfBad++; Log("  GUIDE: no note " + what); } else NoteReader.Open(note); yield return GfFrames(2); break;
				}
				case "fire": { string who = string.Join(" ", t.Skip(2).ToArray()); IslandObjectRef f = ScObjOf(playEntry, who); if (f == null) { gfBad++; Log("  GUIDE: no " + who + " to fire"); } else Behaviours.Fire(playEntry, f.Index, t[1], true, true); break; } // me fire enter gozone: its event without its checks (12-27)
				case "use": { IslandObjectRef u = ScObjOf(playEntry, what); if (u == null) { gfBad++; Log("  GUIDE: no " + what + " to use"); } else Behaviours.Fire(playEntry, u.Index, "use", true); yield return GfFrames(2); break; } // (E pressed on it from where they stand)
				case "talk": // me talk <islander>: its dialogue opens, as with E; the answers are clicked with the pointer
				{
					IslandObjectRef who = ScObjOf(playEntry, what); Islander isl = who != null ? who.GetComponentInChildren<Islander>(true) : null;
					if (isl == null) { gfBad++; Log("  GUIDE: no islander " + what); } else isl.Talk(); yield return GfFrames(2); break;
				}
				case "code": // me code <name>: its keypad, as E opens it; me digits 1987OK types on it
				{
					IslandObjectRef pad = ScObjOf(playEntry, what); if (pad == null || !CodeLock.HasCode(pad.Props)) { gfBad++; Log("  GUIDE: no keypad on " + what); break; }
					CodeLock.Use(playEntry, pad.Index, ObjectProps.Get(pad.Props, CodeLock.Code), pad.transform); yield return GfFrames(2); break;
				}
				case "digits": foreach (char c in what.Replace("OK", "")) { CodeLock.Press(c.ToString()); yield return GfFrames(9); } if (what.EndsWith("OK")) { yield return GfFrames(8); CodeLock.Press("OK"); yield return GfFrames(2); } break;
				case "wear": if (!GrWear(me, t[1], true)) { gfBad++; Log("  GUIDE: can't wear " + what); } yield return GfFrames(3); break; // (a headlight, from the bag)
				case "close": NoteReader.Close(); yield return GfFrames(2); break;
				case "open":
				{
					LootCrate chest = playEntry.Root.GetComponentsInChildren<LootCrate>(true).FirstOrDefault(c => { IslandObjectRef r = c.GetComponentInParent<IslandObjectRef>(); return r != null && ObjectProps.Get(r.Props, ObjectProps.NoteTitle).Equals(what, StringComparison.OrdinalIgnoreCase); });
					if (chest == null) { gfBad++; Log("  GUIDE: no chest " + what); } else Log("GUIDE chest: " + string.Join(", ", (chest.Open() ?? new List<string>()).ToArray())); yield return GfFrames(2); break;
				}
				case "esc": // Raft's own Esc menu (Raft reads the real keyboard, not the pretend one)
				{
					PauseMenu pm = UnityEngine.Object.FindObjectOfType<PauseMenu>();
					if (pm != null) CallPrivate(pm, "Pause"); else gfBad++; yield return GfFrames(2); break;
				}
				case "stay": // they go back to their own place and don't see the player (till "me calm" or "me wild")
					GfAway(null);
					break;
				case "calm": foreach (MonsterBody b in MonsterBody.All) if (b != null && b.Brain != null) { b.Brain.OnlyAct = 99; HarmonyLib.Traverse.Create(b.Brain).Field("ignoreUntil").SetValue(0f); } break;
				case "wild": foreach (MonsterBody b in MonsterBody.All) if (b != null && b.Brain != null) b.Brain.OnlyAct = -1; break;
				case "hour": AzureSkyHour(GfF(t[1])); break;
				case "hands": // which cameras draw, and what is in the player's hand
				{
					foreach (Camera c in Camera.allCameras) Log("GUIDE camera " + c.name + " depth " + c.depth + " mask " + c.cullingMask.ToString("X") + " clear " + c.clearFlags + (c == Camera.main ? " MAIN" : "") + " parent " + (c.transform.parent != null ? c.transform.parent.name : "-") + (c.targetTexture != null ? " to " + c.targetTexture.name : ""));
					ItemInstance held = me.Inventory.GetSelectedHotbarItem(); Log("GUIDE held " + (held != null ? held.UniqueName : "nothing"));
					foreach (Renderer h in me.GetComponentsInChildren<Renderer>()) if ((h.bounds.center - me.CameraTransform.position).magnitude < 2.5f) Log("GUIDE   " + h.name + " layer " + h.gameObject.layer + (h.enabled ? "" : " off") + (h.isVisible ? " seen" : "") + " " + h.shadowCastingMode + " under " + (h.transform.parent != null ? h.transform.parent.name : "-"));
					break;
				}
				case "where":
				{
					Vector3 p = me.FeetPosition - playEntry.Position; Log("GUIDE me at " + (p.x + playOffset.x).ToString("F1") + " " + (p.z + playOffset.y).ToString("F1") + " h=" + p.y.ToString("F1") + "; health " + me.Stats.stat_health.Value.ToString("F0"));
					foreach (MonsterBody b in MonsterBody.All) if (b != null) { Vector3 q = b.transform.position - playEntry.Position; Log("GUIDE   " + b.Kind.Name + (b.Dead ? " (dead)" : "") + " at " + (q.x + playOffset.x).ToString("F1") + " " + (q.z + playOffset.y).ToString("F1") + " h=" + q.y.ToString("F1") + " " + b.Brain.Now); }
					break;
				}
				case "fight": yield return GfFight(me, t[1], t.Length > 2 ? GfF(t[2]) : 25f, t.Skip(3).ToArray()); break;
				default: gfBad++; Log("  GUIDE: 'me " + t[0] + "' is no command"); break;
			}
		}

		static IEnumerator GfGo(Network_Player me, string[] t)
		{
			bool water = t[0] == "swim", onRaft = t[0] == "walk"; Transform ship = onRaft ? UnityEngine.Object.FindObjectOfType<Raft>().transform : null;
			Func<Vector3> from = () => onRaft ? ship.position + gfRaftO : playEntry.Position; // (walk = on the raft: its places, see raft origin)
			Func<string, string, string, Vector3> rel = (x, z, h) => onRaft ? new Vector3(GfF(x), GfF(h), GfF(z)) : GfAt(x, z, h) - playEntry.Position;
			int step = water ? 3 : 2, i = 1; float n, speed = water ? 2.6f : 3.4f; var pts = new List<Vector3>(); Vector3? look = null; MonsterBody face = null;
			for (; i + step - 1 < t.Length && float.TryParse(t[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n); i += step) pts.Add(rel(t[i], t[i + 1], water ? t[i + 2] : "0"));
			for (; i < t.Length; i++)
				if (t[i] == "look") { look = rel(t[i + 1], t[i + 2], t[i + 3]); i += 3; }
				else if (t[i] == "face") face = GfMonster(t[++i]);
				else if (t[i] == "speed") speed = GfF(t[++i]);
			Vector3 dir = Vector3.zero; gfLookTime = 0.4f; float pace = 0f;
			if (look.HasValue) gfLook = () => from() + look.Value;
			else if (face != null) gfLook = () => face != null ? face.Middle : (Vector3?)null;
			else gfLook = () => dir.sqrMagnitude > 0.1f ? me.CameraTransform.position + Vector3.ProjectOnPlane(dir, water ? Vector3.zero : Vector3.up).normalized * 6f + Vector3.down * (water ? 0f : 0.55f) : (Vector3?)null;
			for (int k = 0; k < pts.Count; k++)
			{
				float near = k == pts.Count - 1 ? 0.25f : 0.9f, total = 0f, stuck = 0f; Vector3 last = me.transform.position;
				while (true)
				{
					Vector3 d = from() + pts[k] - (water ? me.transform.position : me.FeetPosition); if (!water) d.y = 0f;
					if (d.magnitude < near) break;
					dir = Vector3.Slerp(dir == Vector3.zero ? d.normalized : dir, d.normalized, Mathf.Clamp01(Time.deltaTime * 7f));
					pace = Mathf.MoveTowards(pace, k == pts.Count - 1 && d.magnitude < 1.2f ? speed * 0.55f : speed, Time.deltaTime * 9f);
					if (water && me.PersonController.controllerType != ControllerType.Water) me.PersonController.SwitchControllerType(ControllerType.Water);
					GfStep(me, dir, Mathf.Min(pace, d.magnitude / Mathf.Max(0.01f, Time.deltaTime))); hbProg++; yield return null;
					stuck = (me.transform.position - last).magnitude < speed * Time.deltaTime * 0.2f ? stuck + Time.deltaTime : 0f; last = me.transform.position; total += Time.deltaTime;
					if (stuck > 1.5f || total > 40f) { gfBad++; Vector3 at = me.FeetPosition - from(); Collider c = WhatBlocks(me, d.normalized); Log("  GUIDE: stuck at " + (at.x + playOffset.x).ToString("F1") + " " + (at.z + playOffset.y).ToString("F1") + " on the way to point " + (k + 1) + (c != null ? " behind " + BlockerName(c) : "")); yield break; }
				}
			}
			if (!look.HasValue && face == null) gfLook = null;
		}

		/// <summary>A fight move by move: a number = that attack of the monster, stepped out of as its warning asks; h = a hit with what is in hand; k = the last hit; s1.5 = stand and watch; x = that attack, not stepped out of (x0, x1).</summary>
		/// <summary>Every monster but this one goes home and doesn't see the player.</summary>
		static void GfAway(MonsterBody but)
		{
			foreach (MonsterBody b in MonsterBody.All)
			{
				if (b == null || b.Brain == null || b.Dead) continue;
				HarmonyLib.Traverse tr = HarmonyLib.Traverse.Create(b.Brain); if (b == but) { tr.Field("ignoreUntil").SetValue(0f); continue; }
				b.Brain.OnlyAct = 99; if (b.Brain.Target != null) tr.Method("Lose", new object[] { "filmed" }).GetValue(); tr.Field("ignoreUntil").SetValue(Time.time + 900f);
			}
		}

		static IEnumerator GfFight(Network_Player me, string kind, float damage, string[] moves)
		{
			MonsterBody b = GfMonster(kind); if (b == null) { gfBad++; Log("  GUIDE: no " + kind + " to fight"); yield break; }
			bool wet = MonsterWet(b); float run = wet ? 3f : 4.6f; Network_Host host = ComponentManager<Network_Host>.Value;
			int only = b.Brain.OnlyAct; b.Brain.OnlyAct = 99; GfAway(b); gfLookTime = 0.16f; gfLook = () => b != null ? Vector3.Lerp(b.Middle, b.transform.position, 0.15f) : (Vector3?)null;
			Func<Vector3> off = () => { Vector3 v = me.FeetPosition - b.transform.position; if (!wet) v.y = 0f; return v; };
			Func<float> clear = () => { Vector3 v = off(); v.y = 0f; return v.magnitude; };
			float body = b.Kind.Length * 0.5f * b.Scale;
			foreach (string m in moves)
			{
				for (float w = 0f; w < 6f && b != null && !b.Dead && b.Brain.Now == MonsterBrain.Doing.Attacks; w += Time.deltaTime) { hbProg++; yield return null; }
				if (b == null || b.Dead) break;
				if (m[0] == 's') { yield return GfFrames(Mathf.RoundToInt(GfF(m.Substring(1)) * 30f)); continue; }
				bool hit = m == "h" || m == "k", take = m[0] == 'x'; int act = hit ? -1 : int.Parse(take ? m.Substring(1) : m);
				MonsterAttack a = hit ? null : b.Kind.Attacks[act];
				float want = hit ? body + 2.3f : a.Reach == MonsterReach.None ? Mathf.Max(6f, a.From) : Mathf.Lerp(a.From, a.To, a.Reach == MonsterReach.Dash || a.Reach == MonsterReach.Landing || a.Reach == MonsterReach.Throw || a.Reach == MonsterReach.Line ? 0.65f : 0.8f) * b.Scale;
				// to the right distance: straight in, or back with the eyes on it
				for (float w = 0f; w < 4f && b != null && !b.Dead; w += Time.deltaTime)
				{
					float gap = clear() - want; if (hit ? gap < 0.15f : Mathf.Abs(gap) < 0.4f) break;
					Vector3 d = off(); if (!wet) d.y = 0f; GfStep(me, -d.normalized * Mathf.Sign(gap), Mathf.Min(run, Mathf.Abs(gap) * 6f)); hbProg++; yield return null;
				}
				if (hit)
				{
					try { me.Animator.SetAnimation(PlayerAnimation.Trigger_ItemHitTrigger, true); } catch (Exception e) { Log("  GUIDE: stab: " + e.Message); }
					yield return GfFrames(11);
					if (b == null || b.Dead) break;
					host.DamageEntity(b.Ai.networkEntity, b.transform, m == "k" ? 5000f : damage, b.Middle, -off().normalized, EntityType.Player);
					yield return GfFrames(m == "k" ? 6 : 13); continue;
				}
				if (!b.Brain.Force(act)) { gfBad++; Log("  GUIDE: " + kind + " doesn't do " + act); continue; }
				MonsterAct how = b.Moves.Acts[a.Act]; float blow = how.Hits.Length > 0 ? how.Hits[0] : how.Length * 0.5f, t0 = Time.time;
				float aim = a.Reach == MonsterReach.Dash || a.Reach == MonsterReach.Landing ? a.GoFrom : blow; if (a.Reach != MonsterReach.Landing) aim -= a.Locks;
				bool back = a.Reach == MonsterReach.Arc || a.Reach == MonsterReach.Ball || a.Reach == MonsterReach.Spot, jumped = false; if (back) aim = Mathf.Max(0.25f, blow - 0.8f);
				Vector3 aside = Vector3.zero; int landed = b.Landed;
				while (b != null && !b.Dead && (Time.time - t0) * b.Slow < how.Length)
				{
					hbProg++; yield return null; if (b == null) break; float t = (Time.time - t0) * b.Slow;
					if (take) continue;
					if (a.Reach == MonsterReach.Ring) { if (!jumped && t > blow + 0.02f) { jumped = true; me.PersonController.SetExternalVelocity(Vector3.up * me.PersonController.jumpSpeed, 0.1f); } }
					else if (t > aim + 0.1f && t < blow + 0.7f)
					{
						Vector3 o = Vector3.ProjectOnPlane(off(), Vector3.up).normalized; if (aside == Vector3.zero) { aside = Vector3.Cross(Vector3.up, o); Vector3 chest = me.FeetPosition + Vector3.up * 0.9f; if (Physics.SphereCast(chest, 0.4f, aside, out _, 4f, ~0, QueryTriggerInteraction.Ignore) && !Physics.SphereCast(chest, 0.4f, -aside, out _, 4f, ~0, QueryTriggerInteraction.Ignore)) aside = -aside; }
						GfStep(me, back ? o : aside, run);
					}
				}
				Log("GUIDE fight: " + kind + " attack " + act + (b != null && b.Landed > landed ? " landed" : " missed"));
			}
			if (b != null && b.Brain != null && !b.Dead) b.Brain.OnlyAct = only; // (calm before it: calm after it)
			if (b != null && b.Dead) { Vector3 at = b.Middle; gfLookTime = 0.4f; gfLook = () => b != null ? b.Middle : at; }
		}
	}
}
