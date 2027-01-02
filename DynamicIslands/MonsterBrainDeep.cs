using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the ten big sea monsters do (host only, like the rest of the brain). They swim as big animals do: always nose first, in curves, never standing still in the
	/// water. Between two attacks they circle the player; then one turns in, gets itself into the right place for the attack it has in mind, and begins it there.
	/// They keep to water deep enough for them (DeepSea.Water, looked for ahead of them) and under the raft's floors. Somebody who shoots at one from a beach or the
	/// raft gets little done: that is a quarter of the damage (MonsterBody.Takes), it dives away to its place and is soon well again.
	/// </summary>
	public sealed partial class MonsterBrain
	{
		DeepSea Sea { get { return kind.Deep; } }
		/// <summary>Tests: how often it dived away from somebody it couldn't get at; how much health it got back.</summary>
		public int Dived; public float Healed;
		MonsterAttack plan; float planUntil, hideUntil = -1f, lastHurt = -99f, lastFight = -99f, lastChance, nextHeal, nextFan, strollUntil, fallSpeed; Vector3 heading; float seed = -1f;
		bool struck = true, chained; float room = 1f, turns, leads = float.NaN; int stabs; float breakUntil = -1f, breakNext = -1f, crowded; Vector3 breakTo;
		/// <summary>Tests: how often it broke away from whoever stabbed or crowded it.</summary>
		public int Broke, Pairs; DeepAway pairAway;
		float[] fan; static readonly float[] Ways = { 0f, 28f, -28f, 56f, -56f, 90f, -90f, 130f, -130f, 175f };

		void DeepState(float dt)
		{
			if (seed < 0f) { seed = UnityEngine.Random.value * 50f; lastChance = Time.time; heading = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward; }
			if (Target != swims || dt <= 0f) { swims = Target; swim = Vector3.zero; } else if (Target != null) { Vector3 v = (Target.FeetPosition - swamAt) / dt; if (v.magnitude < 12f) swim = Vector3.Lerp(swim, v, 1f - Mathf.Exp(-dt * 8f)); } if (Target != null) swamAt = Target.FeetPosition;
			DeepHeal();
			switch (Now)
			{
				case Doing.Sleeps: Now = Doing.Strolls; break;
				case Doing.Strolls: DeepStroll(dt); break;
				case Doing.Follows: DeepFollow(dt); break;
				case Doing.Attacks: DeepAttack(dt); break;
				case Doing.GoesHome: DeepHome(dt); break;
			}
			if (Sea.Crawls) CrabFalls(dt);
		}

		Network_Player swims; Vector3 swim, swam, swamAt;
		/// <summary>They swam this way before it began to strike: only those are led. Who swims aside because they see it coming is never caught by where they would have been (a second bite did that, 2027-01-02).</summary>
		bool Steady { get { return swam.magnitude > 1f && Vector3.Angle(swam, swim) < 70f; } }
		/// <summary>Some attacks go now and then where a swimmer is heading, not where they are: so many seconds on. Who turns another way is missed.</summary>
		Vector3 Lead(int blow) { return blow > 0 ? LeadFor(act.Locks + 0.08f) : Vector3.zero; } // (the first blow goes where they are: who gets away in time is never caught by it - the dodge test had 2 of 5 hit, 2027-01-02)
		Vector3 LeadFor(float s, float share = 1f) { return act.Deep.Lead > 0f && Steady && UnityEngine.Random.value < act.Deep.Lead * share ? Vector3.ClampMagnitude(swim * s, 3.5f) : Vector3.zero; }

		/// <summary>The hard ones with less than half their health: shorter rests, a little quicker in the water; the very hard ones have one more attack then.</summary>
		internal bool Raging { get { return Sea.Tier >= 2 && body.LowHealth; } }

		#region Well again

		/// <summary>Nobody to fight, or hidden from somebody it can't get at: its wounds close, a twelfth of its health a second.</summary>
		void DeepHeal()
		{
			if (Now == Doing.Follows || Now == Doing.Attacks) { lastFight = Time.time; if (Time.time > hideUntil) return; }
			if (Time.time < nextHeal) return;
			// (somebody in deep water near it still fights it: no wound closes, even when it swims off for a moment)
			if (Time.time < lastHurt + 12f) foreach (Network_Player p in Players.All) if (Valid(p) && p.FeetPosition.y < -0.5f && Dist(p) < 22f && DeepEnough(p.FeetPosition, 0.7f)) return;
			nextHeal = Time.time + 1f; Stat_Health h = body.Ai.networkEntity != null ? body.Ai.networkEntity.stat_health : null;
			if (h == null || h.Value >= h.Max - 0.01f || h.Value <= 0f || Time.time > hideUntil && (Time.time < lastHurt + 6f || Time.time < lastFight + 4f)) return;
			float was = h.Value; h.Value = Mathf.Min(h.Max, h.Value + h.Max / 12f); Healed += h.Value - was; MonsterNet.Tell(body);
		}

		/// <summary>Hit: by somebody it can't get at (on the raft, on a beach, in water too shallow for it) it is off to its place.</summary>
		void DeepHurt()
		{
			lastHurt = Time.time; if (!begun || Tame) return; stabs++; if (UnityEngine.Random.value < DeepPace.Turns(Sea.Tier)) { struck = false; turns = Time.time + 1.3f; } // (now and then it turns on them at once instead of darting off)
			bool any = false; foreach (Network_Player p in Players.All) if (Valid(p) && Dist(p) < 45f && Flat(p.FeetPosition - Home).magnitude < kind.Leash + 6f && Reachable(p.FeetPosition)) any = true;
			if (any && (Now != Doing.Follows || Time.time - lastChance < 9f)) return;
			if (Now == Doing.Attacks) return;
			if (Time.time > hideUntil) Dived++;
			hideUntil = Time.time + 9f; Lose("can't get to whoever hits it");
		}

		bool Reachable(Vector3 p) { Vector3 d = Flat(At - p); return DeepEnough(p, 0.45f) || DeepEnough(p + Vector3.ClampMagnitude(d, 4f), 1f); }

		#endregion

		#region Swimming

		static Vector3 sandAt; static float sand; 
		/// <summary>The height of the sea floor (or a rock) at a place, seen from the surface; far down when there is none.</summary>
		float Bed(Vector3 p)
		{
			if (solid == 0) solid = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			if ((p - sandAt).sqrMagnitude < 0.0001f) return sand;
			RaycastHit h; sandAt = p; return sand = Physics.Raycast(new Vector3(p.x, 0.5f, p.z), Vector3.down, out h, 70f, solid, QueryTriggerInteraction.Ignore) ? h.point.y : -70f;
		}
		bool DeepEnough(Vector3 p, float share = 1f) { return Bed(p) < -Sea.Water * Mathf.Lerp(1f, Reach, 0.6f) * share; }

		static float raftLook; static readonly List<Vector3> floors = new List<Vector3>();
		/// <summary>Whether the raft is over this place (looked at once a second for all of them).</summary>
		static bool UnderRaft(Vector3 p, float r)
		{
			if (Time.time > raftLook)
			{
				raftLook = Time.time + 1f; floors.Clear();
				try { foreach (Block b in BlockCreator.GetPlacedBlocks()) if (b != null && Mathf.Abs(b.transform.position.y) < 1.2f) floors.Add(b.transform.position); } catch { }
			}
			r *= r; foreach (Vector3 f in floors) { float x = f.x - p.x, z = f.z - p.z; if (x * x + z * z < r) return true; }
			return false;
		}

		float raftAt; bool raftOver;
		/// <summary>Over the sea floor at its nose, its middle and its tail, and under the surface: a fin may cut through it when it strikes, and under the raft it stays well below.</summary>
		Vector3 DeepIn(Vector3 next, float up, float down)
		{
			if (Sea.Crawls) return next;
			Vector3 f = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward; float low = kind.Low * Reach + 0.15f; bool strikes = Now == Doing.Attacks;
			float floor = Bed(next) + low; floor = Mathf.Max(floor, Mathf.Max(Bed(next + f * Sea.Nose * Reach * 0.8f), Bed(next - f * Sea.Tail * Reach * 0.8f)) + low * 0.8f);
			if (Time.time > raftAt) { raftAt = Time.time + 0.5f; raftOver = UnderRaft(next, 2.5f + Sea.Nose * Reach); }
			float top = raftOver ? -kind.High * Reach - 1.7f : strikes ? -kind.High * Reach * 0.35f - 0.3f : -kind.High * Reach - 0.4f;
			if (next.y > top) next.y = Mathf.MoveTowards(next.y, top, down); if (next.y < floor) next.y = Mathf.MoveTowards(next.y, Mathf.Min(floor, -0.3f), up); return next;
		}

		/// <summary>How free a way is, 0 to 1: what stands in it, and whether the sea stays deep enough.</summary>
		float FreeWay(Vector3 dir, float rise, float far)
		{
			Vector3 at = At, d = (dir + Vector3.up * rise).normalized; float free = 1f; RaycastHit h;
			if (Physics.SphereCast(at - d * 0.3f, Mathf.Max(0.35f, kind.Radius * Reach * 0.75f), d, out h, far + 0.3f, solid, QueryTriggerInteraction.Ignore) && !Mine(h.collider)) free = Mathf.Clamp01((h.distance - 0.3f) / far);
			if (!DeepEnough(at + dir * far * 0.5f)) free = Mathf.Min(free, 0.2f); else if (!DeepEnough(at + dir * far)) free = Mathf.Min(free, 0.5f);
			return free;
		}
		bool Mine(Collider c) { return c == null || c.transform.IsChildOf(body.transform) || c.GetComponentInParent<Network_Player>() != null || c.GetComponentInParent<AI_NetworkBehaviour>() != null; }

		/// <summary>Swims on towards a place, nose first and in a curve, round what stands there and never where it is too shallow. False: no way on.</summary>
		bool Steer(Vector3 to, float speed, float dt)
		{
			Bed(At); Vector3 d = to - At, flat = Flat(d); if (flat.sqrMagnitude < 0.04f) flat = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward; flat = flat.normalized; bool way = true;
			if (Time.time > nextFan)
			{
				nextFan = Time.time + 0.14f; float look = (Sea.Nose + 1.2f) * Reach + speed * 0.9f, rise = Mathf.Clamp(d.y / Mathf.Max(3f, Flat(d).magnitude), -0.5f, 0.5f), best = -1f; 
				for (int i = 0; i < Ways.Length; i++)
				{
					Vector3 w = Quaternion.AngleAxis(Ways[i] * side, Vector3.up) * flat; float free = FreeWay(w, rise * (1f - Mathf.Abs(Ways[i]) / 180f), look) - Mathf.Abs(Ways[i]) / 900f;
					if (free > best) { best = free; heading = w; } if (free > 0.8f) break;
				}
				if (best < 0.25f) { Vector3 home = Flat(Home - At); if (home.sqrMagnitude > 1f && !DeepEnough(At)) heading = home.normalized; }
			}
			bool bursts = Time.time < breakUntil; Face(heading, dt, bursts ? 1.7f : 1f); Vector3 nose = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward; float ahead = Vector3.Dot(nose, heading), go = speed * Mathf.Clamp(0.35f + 0.65f * ahead, bursts ? 0.6f : 0.3f, 1f);
			Vector3 want = nose * go + Vector3.up * Mathf.Clamp(d.y * 1.1f, -speed * 0.55f, speed * 0.55f); velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-dt * (bursts ? 6f : 2.4f))); Push(velocity * dt, dt * 2.5f); return way;
		}

		/// <summary>A piece of way, along whatever is in it; over deep enough water only.</summary>
		void Push(Vector3 step, float settle)
		{
			float far = step.magnitude; Vector3 at = At; RaycastHit h; if (solid == 0) Bed(at);
			if (far > 0.0005f && Physics.SphereCast(at, 0.3f * Reach, step / far, out h, far + 0.15f, solid, QueryTriggerInteraction.Ignore) && !Mine(h.collider)) { Vector3 there = step / far * Mathf.Clamp(h.distance - 0.15f, 0f, far); step = there + Vector3.ProjectOnPlane(step - there, h.normal); }
			Vector3 flat = Flat(step); if (flat.sqrMagnitude > 1e-8f) { Vector3 tip = at + flat + flat.normalized * Sea.Nose * 0.5f * Reach; if (!DeepEnough(tip) && Bed(tip) > Bed(at) - 0.01f) { step.x = step.z = 0f; velocity = Vector3.Lerp(velocity, Vector3.zero, 0.5f); } }
			body.transform.position = DeepIn(at + step, settle, settle);
		}

		#endregion

		#region On its rounds, and home

		void DeepStroll(float dt)
		{
			if (Sea.Crawls) { CrabStroll(dt); return; }
			if (!haveGoal || Time.time > strollUntil || (goal - At).magnitude < 2.6f + 0.25f * kind.Length)
			{
				float most = Mathf.Min(15f, kind.Leash * 0.45f); goal = Home;
				for (int i = 0; i < 6; i++) { float a = UnityEngine.Random.value * Mathf.PI * 2f, r = UnityEngine.Random.Range(0.45f, 1f) * most; Vector3 to = Home + new Vector3(Mathf.Cos(a) * r, UnityEngine.Random.Range(-1.6f, 1.6f), Mathf.Sin(a) * r); if (!DeepEnough(to)) continue; goal = to; break; }
				haveGoal = true; strollUntil = Time.time + 11f; if (UnityEngine.Random.value < 0.3f) side = -side;
			}
			Steer(goal, kind.Walk * Speed, dt);
		}

		void DeepHome(float dt)
		{
			bool hides = Time.time < hideUntil; Vector3 to = Home; if (hides) to.y = Mathf.Min(Home.y, Bed(Home) + kind.Low * Reach + 0.8f);
			if (Sea.Crawls) Crawl(to, (hides ? kind.Run : Mathf.Lerp(kind.Walk, kind.Run, 0.35f)) * Speed, dt); else Steer(to, (hides ? kind.Run : Mathf.Lerp(kind.Walk, kind.Run, 0.35f)) * Speed, dt);
			if (Flat(At - Home).magnitude < 3f + 0.3f * kind.Length && !hides) { haveGoal = false; Now = Doing.Strolls; calmSince = Time.time; return; }
			if (!hides && Stuck(5f) && !Players.All.Any(p => p != null && Dist(p) < 25f)) body.transform.position = Home;
		}

		#endregion

		#region After a player

		/// <summary>Chooses what it will do next, whatever the distance is now: it swims to where that can be done.</summary>
		MonsterAttack Plan(float dist, bool now = false, bool behind = false)
		{
			MonsterAttack pick = null; float sum = 0f;
			foreach (MonsterAttack a in kind.Attacks)
			{
				if (a.Weight <= 0f || a.Boss && !boss && !Raging || OnlyAct >= 0 && a.Act != OnlyAct || Time.time < readyAt[a.Act]) continue;
				if (now && (a.Reach == MonsterReach.None || dist < a.From * Reach || dist > a.To * 0.97f * Reach || behind && a.Reach != MonsterReach.Ring && !a.Deep.Round)) continue;
				float w = a.Weight * (dist > a.From * Reach && dist < a.To * Reach ? 4f : 1f); if (chained && a.Damage > 0f) w *= DeepPace.Other(pairAway, a.Deep.Away); sum += w; if (UnityEngine.Random.value * sum <= w) pick = a;
			}
			return pick;
		}

		/// <summary>They are not too far above or below it for this attack.</summary>
		bool Level(MonsterAttack a, Vector3 d) { return Sea.Crawls ? CrabReaches(a, d) : a.Reach == MonsterReach.Dash || a.Reach == MonsterReach.Coil || a.Reach == MonsterReach.Cloud || Mathf.Abs(d.y) < Mathf.Max(1.2f, d.magnitude * 0.5f); }

		/// <summary>Stabbed while it could strike itself: it does.</summary>
		bool StrikesBack(float dist, Vector3 flat)
		{
			if (Time.time < nextAttack || Time.time < wakeUntil || !DeepEnough(At, 0.8f)) return false;
			MonsterAttack a = Plan(dist, true, Vector3.Angle(Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward, flat) > 60f); if (a == null || !Level(a, Target.FeetPosition + Vector3.up * 0.9f - body.Middle)) return false;
			stabs = 0; crowded = 0f; plan = null; lastChance = Time.time; Launch(a); return true;
		}

		/// <summary>Stabbed enough, or crowded so that it can't strike: off it shoots, faster than anyone swims, and comes back with an attack. Nobody stays beside it stabbing on.</summary>
		void BreakOff(Vector3 flat)
		{
			stabs = 0; crowded = 0f; plan = null; Broke++; nextFan = 0f; Vector3 nose = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward, n = flat.normalized; breakTo = -n; float best = -9f;
			foreach (float a in Ways)
			{
				Vector3 w = Quaternion.AngleAxis(a, Vector3.up) * nose; float toward = Vector3.Dot(w, n); if (toward > 0.45f) continue;
				float good = FreeWay(w, 0f, 8f * Reach) - Mathf.Abs(a) / 260f - Mathf.Max(0f, toward) * 0.5f - (Flat(At + w * 9f - Home).magnitude > kind.Leash * 0.9f ? 0.6f : 0f); if (good > best) { best = good; breakTo = w; }
			}
			breakUntil = Time.time + 1.4f; breakNext = breakUntil + 0.6f; nextAttack = Mathf.Max(nextAttack, breakUntil + UnityEngine.Random.Range(0.5f, 1.5f));
			struck = false; if (UnityEngine.Random.value < (Sea.Tier >= 3 ? 0.7f : Sea.Tier == 2 ? 0.6f : 0.5f)) { MonsterAttack back = FarOne(); if (back != null) { plan = back; planUntil = breakUntil + 5f; nextAttack = breakUntil + 0.1f; } }
			// (somebody in deep water beside it can be got at: it doesn't give up on them)
			if (Target != null && Target.FeetPosition.y < -0.5f && DeepEnough(Target.FeetPosition, 0.7f)) lastChance = Time.time;
		}

		/// <summary>One of its attacks from a distance that it can do when it has got away: what it comes back with.</summary>
		MonsterAttack FarOne()
		{
			MonsterAttack pick = null; float sum = 0f;
			foreach (MonsterAttack a in kind.Attacks)
			{
				if (a.Weight <= 0f || a.Damage <= 0f || a.To < 5.5f || a.Boss && !boss && !Raging || OnlyAct >= 0 && a.Act != OnlyAct || breakUntil + 0.8f < readyAt[a.Act]) continue;
				sum += a.Weight; if (UnityEngine.Random.value * sum <= a.Weight) pick = a;
			}
			return pick;
		}

		void DeepFollow(float dt)
		{
			if (Target == null) { Lose("no player"); return; }
			Vector3 chest = Target.FeetPosition + Vector3.up * 0.9f, d = chest - body.Middle, flat = Flat(d); float dist = d.magnitude, run = kind.Run * Speed;
			if (Time.time - lastChance > 14f) { lastChance = Time.time; if (!Reachable(Target.FeetPosition) || Time.time < lastHurt + 8f) { Lose("can't get to the player"); return; } }
			if (Time.time >= breakUntil && dist < 6f * Reach && (stabs > 0 || crowded > 1f))
			{
				// (it darts off once between two attacks: stabbed again before it has struck, it turns on them, the harder ones at once)
				if (stabs > 0 && !struck) nextAttack = Mathf.Min(nextAttack, Time.time + (Sea.Tier >= 3 ? 0.15f : Sea.Tier == 2 ? 0.35f : 0.6f));
				if (stabs > 0 && StrikesBack(dist, flat)) return;
				if (stabs > 0 && Time.time < turns) { if (Sea.Crawls) Crawl(At, 0f, dt, flat); else { Face(flat, dt, 1.3f); velocity = Vector3.Lerp(velocity, Vector3.zero, Mathf.Min(1f, dt * 4f)); Push(velocity * dt, dt * 2.5f); } return; }
				if (Time.time >= (struck ? breakNext : breakUntil + 2.5f)) BreakOff(flat);
			}
			if (Time.time < breakUntil) { if (Sea.Crawls) Crawl(At + breakTo * 6f, run * 1.7f, dt, flat); else Steer(At + breakTo * 9f, run * 1.7f, dt); return; }
			if (Time.time >= nextAttack && Time.time >= wakeUntil)
			{
				if (plan == null || Time.time > planUntil || OnlyAct >= 0 && plan.Act != OnlyAct) { plan = Plan(dist); planUntil = Time.time + 5f; }
				if (plan != null)
				{
					float off = Vector3.Angle(Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward, flat), best = Mathf.Lerp(plan.From, plan.To, 0.62f) * Reach; bool there = dist >= plan.From * Reach && dist <= plan.To * 0.97f * Reach;
					bool level = Level(plan, d);
					if (plan.Reach == MonsterReach.None && dist < 6f * Reach) { lastChance = Time.time; crowded = 0f; MonsterAttack a = plan; plan = null; Launch(a); return; } // (it shuts its shell wherever they are; until 2027-01-02 it never did: no distance was right for it)
					if (there) crowded = 0f; else if (dist < plan.From * Reach) crowded += dt;
					if (there && level && off < 32f && (dist < 2.5f || Sees(Target, 60f)) && DeepEnough(At, 0.8f)) { lastChance = Time.time; MonsterAttack a = plan; plan = null; Launch(a); return; }
					if (Sea.Crawls) { if (there && level) { Face(flat, dt); Crawl(At, 0f, dt); } else Crawl(dist < plan.From * Reach ? At - flat.normalized * 3f : chest, run, dt, flat); return; }
					// (too far: towards them; too near: round and out again; in between: turns to face them, hardly moving on)
					if (dist > plan.To * 0.94f * Reach) Steer(chest, run, dt);
					else if (dist < plan.From * Reach) Steer(chest + Quaternion.AngleAxis(50f * side, Vector3.up) * -flat.normalized * Mathf.Max(best, Sea.Ring * Reach) * 1.15f, run, dt);
					else { Steer(chest, off > 32f ? run * 0.3f : run * 0.45f, dt); if (off > 32f) Face(flat, dt, 0.5f); }
					Kept(); return;
				}
			}
			if (Sea.Crawls) { float keep = 4.5f * Reach; Vector3 round = Quaternion.AngleAxis(40f * side, Vector3.up) * -flat.normalized * keep; Crawl(chest + round, Mathf.Lerp(kind.Walk, kind.Run, 0.35f) * Speed, dt, flat); return; }
			// round and round them
			float ring = Sea.Ring * Reach; Vector3 to = chest + Quaternion.AngleAxis(48f * side, Vector3.up) * -flat.normalized * ring + Vector3.up * (1.3f * Mathf.Sin(Time.time * 0.45f + seed) - 0.3f);
			Vector3 home = Flat(to - Home); if (home.magnitude > kind.Leash * 0.9f) { Vector3 in1 = Home + home.normalized * kind.Leash * 0.9f; to.x = in1.x; to.z = in1.z; }
			if (!DeepEnough(to)) { side = -side; nextFan = 0f; to = chest + Quaternion.AngleAxis(48f * side, Vector3.up) * -flat.normalized * ring; }
			Steer(dist > ring * 1.7f ? chest : to, dist > ring * 1.7f ? run : Mathf.Max(Mathf.Lerp(kind.Walk, kind.Run, 0.55f), Mathf.Min(kind.Run, 3.6f)) * Speed, dt); Kept();
		}
		/// <summary>Held up by something for some seconds: the other way round.</summary>
		void Kept() { if (Stuck(3.5f)) { side = -side; nextFan = 0f; if (farSince < 0f) farSince = Time.time; else if (Time.time - farSince > 7f) { farSince = -1f; Lose("can't get to the player"); } } else if ((At - stuckAt).sqrMagnitude < 0.01f) farSince = -1f; }

		#endregion

		#region Its attacks

		/// <summary>Somebody is where it holds its prey, as the host sees it.</summary>
		bool Gripped() { Vector3 grip = body.Middle + Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward * act.Ahead * Reach; foreach (Network_Player p in Players.All) if (p != null && p.PlayerScript != null && !p.PlayerScript.IsDead && (p.FeetPosition + Vector3.up * 0.9f - grip).magnitude < act.Radius * Reach + 1.5f) return true; return false; }

		/// <summary>This place, or the nearest one no more than so many metres outside its waters.</summary>
		Vector3 InWaters(Vector3 at, float over) { Vector3 h = Flat(at - Home); float most = kind.Leash + over; if (h.magnitude <= most) return at; h = Home + h.normalized * most; return new Vector3(h.x, at.y, h.z); }

		/// <summary>How much of a charge of this length it has room for: one begun at the edge of its waters ends there, slower and shorter, and doesn't run on far outside.</summary>
		float RoomFor(Vector3 way, float length)
		{
			if (length < 0.1f || Flat(At + way * length - Home).magnitude <= kind.Leash + 4f) return 1f;
			float most = 1f; while (most > 0.3f && Flat(At + way * length * most - Home).magnitude > kind.Leash + 4f) most -= 0.05f; return most;
		}

		void DeepAttack(float dt)
		{
			var m = body.Moves as DeepMoves; if (m == null || act == null || act.Act >= m.Acts.Length) { Now = Doing.Follows; return; }
			float t = (Time.time - began) * body.Slow, ago = t - Time.deltaTime * body.Slow; MonsterAct how = m.Acts[act.Act]; DeepBlow f = act.Deep; bool goes = act.Reach == MonsterReach.Dash || act.Reach == MonsterReach.Coil; float hit = how.Hits[0], go = goes ? act.GoFrom : hit;
			Vector3 to = Target != null ? Target.FeetPosition : At + dash * 4f - Vector3.up * 0.9f, chest = to + Vector3.up * 0.9f;
			if (f.Aimed) AimNext(how, t);
			if (act.Reach != MonsterReach.None && t < go - act.Locks) { if (Target != null) { Vector3 on = Vector3.zero; if (f.Shape == DeepShape.Wave && f.Lead > 0f) { if (float.IsNaN(leads)) leads = UnityEngine.Random.value; if (leads < f.Lead && Steady) on = Vector3.ClampMagnitude(swim * (go - t + (chest - At).magnitude / Mathf.Max(3f, f.Speed)), 4f); } Face(chest + on - At, dt, 0.85f); } } // (a wave too goes now and then where a swimmer will be)
			else if (!aimed)
			{
				// from here on it is decided where it goes
				aimed = true; from = At; dash = goes && Target != null ? (chest + (act.Reach == MonsterReach.Dash ? LeadFor(0.25f + (chest - body.Middle).magnitude / Mathf.Max(5f, act.GoSpeed)) : Vector3.zero) - body.Middle).normalized : Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
				if (act.Reach == MonsterReach.Coil) { Vector3 d = Vector3.ClampMagnitude(chest - body.Middle, act.To * Reach * 1.1f); landing = At + d - d.normalized * Mathf.Min(act.Ahead * Reach, d.magnitude); landing = InWaters(landing, 4f); }
				room = act.GoTo > act.GoFrom ? RoomFor(dash * Mathf.Sign(act.GoSpeed), Mathf.Abs(act.GoSpeed) * body.Quick * Mathf.Lerp(1f, Reach, 0.5f) * (act.GoTo - act.GoFrom) / body.Slow * 0.8f) : 1f;
			}
			if (aimed && goes && t < act.GoTo) Face(dash, dt, 4f); else if (aimed && f.Aimed && Target != null && t < how.Hits[how.Hits.Length - 1] - act.Locks && !how.Hits.Any(x => t >= x - act.Locks && t <= x + f.For)) Face(chest - At, dt, 0.6f); // (between its blows it turns after them)
			if (aimed && act.GoTo > act.GoFrom && t >= act.GoFrom && ago <= act.GoTo)
			{
				if (act.Reach == MonsterReach.Coil) { Vector3 step = Vector3.Lerp(from, landing, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(act.GoFrom, act.GoTo, t))) - At; velocity = Vector3.zero; Push(step, step.magnitude + 0.02f); }
				else
				{
					float v = room * act.GoSpeed * body.Quick * Mathf.Lerp(1f, Reach, 0.5f), far = v * (act.GoTo - act.GoFrom) / body.Slow * (DeepMovesOf.Gone(Mathf.InverseLerp(act.GoFrom, act.GoTo, t)) - DeepMovesOf.Gone(Mathf.InverseLerp(act.GoFrom, act.GoTo, ago)));
					Vector3 way = act.Reach == MonsterReach.Dash ? dash : Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward; velocity = way * v * 0.5f; if (Sea.Crawls) Leap(way * far); else Push(way * far, Mathf.Abs(far) + 0.02f);
				}
			}
			else if (Sea.Crawls) { velocity = Vector3.zero; }
			// (under its target first: the charge comes up from below)
			else if (t < go - act.Locks && f.Under != 0f && Target != null)
			{
				Vector3 under = chest - Vector3.up * f.Under * Reach - Flat(chest - At).normalized * 2.2f * Reach; under = InWaters(under, 1f); under.y = Mathf.Max(under.y, Bed(under) + kind.Low * Reach + 0.3f); Vector3 d = under - At;
				velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(d * 2.2f, kind.Run * Speed * 1.15f), 1f - Mathf.Exp(-dt * 4f)); Push(velocity * dt, dt * 3f);
			}
			else { velocity = Vector3.Lerp(velocity, Vector3.zero, Mathf.Min(1f, dt * 7f)); float y = Target != null && t < go - act.Locks && !goes ? Mathf.Clamp(chest.y - At.y, -1f, 1f) * 1.6f : 0f; Push((velocity + Vector3.up * y) * dt, dt * 3f); }
			if (act.Reach == MonsterReach.Coil && (t >= act.Holds || t >= hit + f.For + 0.25f && !Gripped())) { LetGo(); return; }
			if (t < how.Length) return;
			struck = true; leads = float.NaN;
			float pace = DeepPace.Rest(Sea.Tier, boss || Raging) * UnityEngine.Random.Range(0.85f, 1.25f); readyAt[act.Act] = Time.time + act.Pause * pace; nextAttack = Time.time + (act.Reach == MonsterReach.None && act.Weight > 0f ? 0.3f : Mathf.Max(1.1f, act.Pause * 0.5f) * pace); if (UnityEngine.Random.value < 0.5f) side = -side;
			// (now and then, the harder ones oftener: another attack straight after this one, never a third; rather one that has to be dodged another way)
			chained = !chained && act.Damage > 0f && UnityEngine.Random.value < DeepPace.Pair(Sea.Tier, boss || Raging); if (chained) { nextAttack = Time.time + DeepPace.Gap; pairAway = act.Deep.Away; plan = null; Pairs++; }
			Now = Target != null ? Doing.Follows : Doing.GoesHome; stuckAt = At; stuckSince = Time.time; lastChance = Time.time; haveGoal = false;
		}

		#endregion

		#region On the sea floor

		bool InAir { get { return At.y > Bed(At) + 0.12f; } }
		/// <summary>On its way over the floor: legs go sideways as well as forwards, so it may look at a player all the time. Not up a steep rock, nor where it is too shallow.</summary>
		void Crawl(Vector3 to, float speed, float dt, Vector3 face = default(Vector3))
		{
			if (InAir) { velocity = Vector3.Lerp(velocity, Vector3.zero, dt); return; }
			Vector3 at = At, d = Flat(to - at), want = Vector3.zero;
			if (speed > 0.01f && d.magnitude > 0.5f)
			{
				if (Time.time > nextFan)
				{
					nextFan = Time.time + 0.16f; float best = -1f, here = Bed(at);
					for (int i = 0; i < Ways.Length; i++)
					{
						Vector3 w = Quaternion.AngleAxis(Ways[i] * side, Vector3.up) * d.normalized; float a = Bed(at + w * 1.2f) - here, b = Bed(at + w * 2.4f) - here, free = DeepEnough(at + w * 2.4f) && here + b > -69f ? 1f : 0.2f; if (Mathf.Abs(a) > 1.1f) free = Mathf.Min(free, 0.15f); else if (Mathf.Abs(b) > 1.9f) free = Mathf.Min(free, 0.5f);
						RaycastHit h; if (Physics.SphereCast(at + Vector3.up * 1.3f * Reach, 0.5f * Reach, w, out h, 2.2f * Reach, solid, QueryTriggerInteraction.Ignore) && !Mine(h.collider) && h.normal.y < 0.6f) free = Mathf.Min(free, 0.3f);
						free -= Mathf.Abs(Ways[i]) / 900f; if (free > best) { best = free; heading = w; } if (free > 0.8f) break;
					}
				}
				want = heading * speed * Mathf.Clamp01(d.magnitude / 1.2f);
			}
			velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-dt * 4f)); velocity.y = 0f; Vector3 next = at + velocity * dt; if (!DeepEnough(next) && DeepEnough(at) || Bed(next) < -69f && Bed(at) > -69f) next = at; next.y = Mathf.MoveTowards(at.y, Bed(next), dt * 3.5f); body.transform.position = next;
			Face(face.sqrMagnitude > 0.01f ? face : velocity.magnitude > 0.2f ? velocity : Vector3.zero, dt);
		}

		void CrabStroll(float dt)
		{
			if (!haveGoal)
			{
				Crawl(At, 0f, dt); if (Time.time < restUntil) return;
				float a = UnityEngine.Random.value * Mathf.PI * 2f, r = UnityEngine.Random.Range(3f, 10f); goal = Home + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); if (!DeepEnough(goal)) return; haveGoal = true; strollUntil = Time.time + 14f;
			}
			Crawl(goal, kind.Walk * Speed, dt); if (Flat(goal - At).magnitude < 1.2f || Time.time > strollUntil || Stuck(4f)) { haveGoal = false; restUntil = Time.time + UnityEngine.Random.Range(1.5f, 6f); }
		}

		/// <summary>Up through the water after somebody over it; then it sinks back on its feet.</summary>
		void Leap(Vector3 step) { Vector3 at = At, next = at + step; float floor = Bed(next); if (next.y < floor) next.y = floor; if (next.y > -1.2f - kind.Mid * Reach) next.y = Mathf.Max(at.y, -1.2f - kind.Mid * Reach); if (!DeepEnough(next) || Bed(next) < -69f) { next.x = at.x; next.z = at.z; } // (and never over the edge of the sea floor)
			RaycastHit h; Vector3 d = next - at; float far = d.magnitude; if (far > 0.001f && Physics.SphereCast(at + Vector3.up * 1.2f * Reach, 0.5f * Reach, d / far, out h, far + 0.1f, solid, QueryTriggerInteraction.Ignore) && !Mine(h.collider) && Vector3.Dot(h.normal, d) < 0f && h.distance > 0f) next = at; body.transform.position = next; fallSpeed = 0f; }
		void CrabFalls(float dt)
		{
			if (Now == Doing.Attacks && act != null && act.Reach == MonsterReach.Dash) { float t = (Time.time - began) * body.Slow; if (t >= act.GoFrom && t <= act.GoTo) return; }
			Vector3 at = At; float floor = Bed(at); if (at.y <= floor + 0.02f) { fallSpeed = 0f; if (at.y < floor - 0.02f) { at.y = Mathf.MoveTowards(at.y, floor, dt * 4f); body.transform.position = at; } return; }
			fallSpeed = Mathf.Min(3.2f, fallSpeed + dt * 4f); at += Flat(velocity) * dt * 0.5f; at.y = Mathf.Max(Bed(at), at.y - fallSpeed * dt); body.transform.position = at;
		}
		/// <summary>Its claws and feet reach only so high; its leap gets up to whoever swims over it.</summary>
		bool CrabReaches(MonsterAttack a, Vector3 d) { return !InAir && (a.Reach == MonsterReach.Dash ? d.y < 8f * Reach : a.Reach == MonsterReach.Ring ? d.y < 1.3f * Reach : d.y < 2.1f * Reach); }

		#endregion
	}
}
