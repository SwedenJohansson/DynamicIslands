using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What a monster does, decided on the host only (it is a state of the Raft animal that carries it, so Raft runs it): sleeps or
	/// strolls near its spot, notices players, follows them, picks its attacks and gives up. The attacks themselves are played and
	/// decided on each player's machine (MonsterFx): a player who has stepped aside on their own screen isn't hit.
	/// </summary>
	public sealed partial class MonsterBrain : AI_State
	{
		public const uint Index = 100;
		public enum Doing { Sleeps, Strolls, Follows, Attacks, GoesHome }

		public Doing Now { get; private set; }
		public Network_Player Target { get; private set; }
		public Vector3 Home;
		/// <summary>Tests: how often it attacked, by act; and why it last gave up.</summary>
		public readonly int[] Attacked = new int[12]; public string GaveUp = "";
		/// <summary>Tests: only this attack (-1: its own choice).</summary>
		public int OnlyAct = -1;

		MonsterBody body; MonsterKind kind; AI_Movement move; Vector3 goal, dash, velocity, from, stuckAt, landing; float[] readyAt; float nextAttack, nextLook, lookedAt, wakeUntil, restUntil, lostSince = -1f, stuckSince, angryUntil, farSince = -1f, ignoreUntil, nextPath, calmSince, side = 1f;
		bool begun, haveGoal, aimed, wasLanding; CreatureSpawnPoint spot; IslandWorldState.Entry entry; bool boss; float nextBoss;

		float Speed { get { return CreatureSpawner.SpeedOf(move) * Mathf.Lerp(1f, body.Scale, 0.35f) * (kind.Deep != null && Raging ? 1.12f : 1f); } }
		Vector3 At { get { return body.transform.position; } }
		float Reach { get { return body.Scale; } }

		public void Setup(MonsterBody b) { body = b; kind = b.Kind; readyAt = new float[kind.Attacks.Length]; }

		public override void EnterState() { base.EnterState(); if (Raft_Network.IsHost) Begin(); }

		void Begin()
		{
			if (begun) return;
			begun = true; move = stateMachine != null ? stateMachine.movement : null; Home = At; from = stuckAt = At; calmSince = Time.time;
			spot = CreatureSpawner.SpotOf(body.Ai); CreatureSpawnPoint mine = spot; if (spot != null && spot.Summoned.Contains(body.Ai)) spot = null;
			entry = spot != null ? IslandWorldState.Islands.FirstOrDefault(x => x.Root != null && spot.transform.IsChildOf(x.Root.transform)) : null;
			if (move != null) move.SetMovementType(kind.Water || kind.Rooted || kind.Ghostly ? MovementType.None : MovementType.NavmeshAgent);
			if (kind.Ghostly) BeginGhost(mine);
			if (!kind.Water && !kind.Rooted && !kind.Ghostly && Agent != null) { Agent.updateRotation = false; Agent.updateUpAxis = false; Agent.acceleration = 14f; Agent.angularSpeed = 0f; Agent.autoBraking = true; }
			Now = kind.Wakes > 0f && !body.Awake ? Doing.Sleeps : Doing.Strolls; restUntil = Time.time + UnityEngine.Random.Range(0.5f, 3f);
		}

		NavMeshAgent Agent { get { return move != null ? move.agent : null; } }
		bool OnGround { get { NavMeshAgent a = Agent; return !kind.Ghostly && a != null && a.enabled && a.isOnNavMesh; } }

		public override void OnWorldShift(Vector3 shift) { Home -= shift; goal -= shift; from -= shift; stuckAt -= shift; landing -= shift; }

		/// <summary>Raft's game mode: how hard its animals hit, and whether they fight at all (Peaceful).</summary>
		public static EntityVariables Mode(MonsterBody b)
		{
			try { return GameModeValueManager.GetDifficultyEntityVariableFromAINetworkBehaviourType(b.Ai.behaviourType); } catch { return null; }
		}
		bool Tame { get { EntityVariables v = Mode(body); return v != null && v.isTame; } }

		public override void UpdateState()
		{
			if (!Raft_Network.IsHost || body == null || body.Dead) return;
			if (!begun) Begin();
			float dt = Mathf.Min(Time.deltaTime, 0.1f); if (dt <= 0f || move == null) return;
			if (Time.time > nextBoss) { nextBoss = Time.time + 0.5f; boss = entry != null && spot != null && BossPhases.Has(spot.Props) && BossPhases.InPhase(entry, spot); }
			// (a test waits to have a swimmer strike from just here)
			if (OnlyAct == 99 && (kind.Water || kind.Ghostly) && Now != Doing.Attacks) { Stop(); stuckSince = Time.time; if (Target == null) Target = Players.All.Where(p => p != null).OrderBy(p => Dist(p)).FirstOrDefault(); if (Target != null) Face(Target.FeetPosition - At, dt); return; }
			if (kind.Stages > 1 && StageTurn()) return;
			if (Now != Doing.Attacks) { Look(); if (Froze()) { Stop(); stuckAt = At; stuckSince = Time.time; farSince = -1f; return; } } // (standing still because it is looked at isn't being stuck)
			if (kind.Deep != null) { if (body.Holder != null && body.Moves != null) DeepState(dt); return; } // (nobody is hunted by one whose body is still being read)
			switch (Now)
			{
				case Doing.Sleeps: Stop(); break;
				case Doing.Strolls: Stroll(dt); break;
				case Doing.Follows: Follow(dt); break;
				case Doing.Attacks: Attack(dt); break;
				case Doing.GoesHome: GoHome(dt); break;
			}
		}

		#region Players

		bool Valid(Network_Player p)
		{
			if (p == null || p.PlayerScript == null || p.PlayerScript.IsDead || p.PersonController == null || p.PersonController.HasRaftAsParent) return false;
			if (kind.Water) { try { return Helper.IsValidWaterTarget(p); } catch { return p.FeetPosition.y < 0f; } }
			// (a ghost stays on its storey: whoever is a floor above or below is out of its world)
			if (kind.Ghostly) { float up = p.FeetPosition.y - Home.y; return up > -1.7f && up < (kind.KeepsRoom ? 4.5f : 2.1f); }
			return Mathf.Abs(p.FeetPosition.y - At.y) < 7f + kind.Height * Reach;
		}

		bool Sees(Network_Player p, float far)
		{
			Vector3 d = p.FeetPosition + Vector3.up * 0.9f - body.Middle; float m = d.magnitude;
			if (m > far) return false;
			d.y = 0f; if (Vector3.Angle(Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward, d) > 110f && m > far * 0.55f) return false;
			return Helper.HasClearVision(body.Middle, p.FeetPosition + Vector3.up * 0.9f, LayerMasks.MASK_Obstruction, m - 0.6f);
		}

		/// <summary>Four times a second: wakes, notices a player, forgets one.</summary>
		void Look()
		{
			if (Time.time < nextLook) return;
			nextLook = Time.time + 0.25f;
			bool tame = Tame;
			if (Now == Doing.Follows)
			{
				string why = !Valid(Target) ? "the player is gone (on the raft, in the sea or knocked out)" : kind.Ghostly ? (!Inside(Target.FeetPosition, 0.8f) ? "out of its zone" : tame ? "peaceful" : null) : (Flat(Target.FeetPosition - Home)).magnitude > kind.Leash + 6f * Reach || Flat(At - Home).magnitude > kind.Leash ? "too far from its place" : tame ? "peaceful" : null;
				if (why != null) { Lose(why); return; }
				// (a nearer player is the better one, but not back and forth)
				foreach (Network_Player p in Players.All) if (p != Target && Valid(p) && Dist(p) < Dist(Target) * 0.6f && Sees(p, kind.Sight)) Target = p;
				if (kind.Ghostly && !kind.KeepsRoom || Sees(Target, kind.Sight * 1.6f * Mathf.Max(1f, Reach))) lostSince = -1f; else if (kind.Stages > 1) { if (lostSince < 0f) lostSince = Time.time; } else if (lostSince < 0f) lostSince = Time.time; else if (Time.time - lostSince > 7f) Lose("lost sight of the player");
				return;
			}
			if (tame) { if (Now == Doing.Sleeps && Players.All.Any(p => p != null && Dist(p) < kind.Wakes * Reach)) Wake(); return; }
			if (Now == Doing.Sleeps)
			{
				foreach (Network_Player p in Players.All) if (Valid(p) && Dist(p) < kind.Wakes * Seen(p) * Mathf.Max(1f, Reach)) { Wake(); Target = p; Now = Doing.Follows; lostSince = -1f; nextAttack = wakeUntil; return; }
				return;
			}
			if (Time.time < ignoreUntil) return;
			Network_Player best = null; float near = float.MaxValue;
			foreach (Network_Player p in Players.All)
			{
				if (!Valid(p)) continue; float d = Dist(p);
				if (kind.Ghostly) { if (d < near && Feels(p)) { near = d; best = p; } continue; }
				if (d < near && Flat(p.FeetPosition - Home).magnitude < kind.Leash && Sees(p, (Now == Doing.GoesHome ? 0.5f : 1f) * kind.Sight * Seen(p) * Mathf.Max(1f, Mathf.Sqrt(Reach)))) { near = d; best = p; }
			}
			if (best != null) Notice(best);
			else if (kind.Wakes > 0f && Now == Doing.Strolls && Flat(At - Home).magnitude < 2.5f && Time.time - calmSince > 14f && !Players.All.Any(p => p != null && Dist(p) < kind.Sight)) { Now = Doing.Sleeps; Stop(); MonsterNet.SendState(body, MonsterNet.Asleep); }
		}

		/// <summary>From how far it notices this player, of the usual: half, for one in a ghost cloak. Not under water.</summary>
		float Seen(Network_Player p) { return kind.Water ? DeepGear.Seen(p) : MonsterGear.Unseen(p); }

		void Wake()
		{
			if (!body.Awake) MonsterNet.SendState(body, MonsterNet.Awake);
			wakeUntil = Time.time + (kind.Name == "StoneGiant" ? 2.2f : 0.9f); calmSince = Time.time; if (Now == Doing.Sleeps) Now = Doing.Strolls;
		}

		void Notice(Network_Player p)
		{
			Target = p; Now = Doing.Follows; lostSince = -1f; farSince = -1f; haveGoal = false; stuckSince = Time.time; stuckAt = At;
			nextAttack = Mathf.Max(nextAttack, Time.time + 0.6f); side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
			if (!body.Awake) Wake(); else MonsterNet.SendState(body, MonsterNet.Noticed);
		}

		void Lose(string why)
		{
			GaveUp = why; Target = null; haveGoal = false; calmSince = Time.time;
			Now = kind.Rooted ? Doing.Strolls : Doing.GoesHome; ignoreUntil = Time.time + (why.StartsWith("can't") ? 6f : 1.5f);
		}

		/// <summary>Hit (host): whoever stands nearest is the one; one asleep wakes; the straw man forgets that it is looked at.</summary>
		public void OnHurt(Vector3 at)
		{
			if (!begun) Begin();
			angryUntil = Time.time + 5f; calmSince = Time.time; if (kind.Deep != null) DeepHurt();
			if (body.Frozen) MonsterNet.SendState(body, MonsterNet.Thawed);
			// (hit while it winds itself round somebody: it lets go)
			if (Now == Doing.Attacks && act != null && act.Reach == MonsterReach.Coil && (Time.time - began) * body.Slow > act.GoFrom) { LetGo(); return; }
			if (Tame) { if (!body.Awake) Wake(); return; }
			if (Now == Doing.Attacks || (Now == Doing.Follows && Target != null)) return;
			Network_Player best = null; float near = 45f;
			foreach (Network_Player p in Players.All) if (Valid(p) && Dist(p) < near) { near = Dist(p); best = p; }
			if (best != null && Flat(best.FeetPosition - Home).magnitude < kind.Leash + 6f) Notice(best); else if (!body.Awake) Wake();
		}

		/// <summary>The straw man doesn't move while someone looks at it.</summary>
		bool Froze()
		{
			if (!kind.Shy || Now == Doing.Sleeps) return false;
			if (Time.time < angryUntil || Tame) { if (body.Frozen) MonsterNet.SendState(body, MonsterNet.Thawed); return false; }
			if (Time.time > lookedAt)
			{
				lookedAt = Time.time + 0.12f; bool looked = false;
				foreach (Network_Player p in Players.All)
				{
					if (p == null || p.PlayerScript == null || p.PlayerScript.IsDead || Dist(p) > 32f) continue;
					Vector3 eye = p.FeetPosition + Vector3.up * 1.6f, ahead = p.transform.forward; float wide = 42f;
					if (p.IsLocalPlayer && Camera.main != null) { eye = Camera.main.transform.position; ahead = Camera.main.transform.forward; } else ahead.y = 0f;
					Vector3 d = body.Middle - eye; if (!p.IsLocalPlayer) d.y = 0f;
					if (Vector3.Angle(ahead, d) < wide && Helper.HasClearVision(eye, body.Middle, LayerMasks.MASK_Obstruction, (body.Middle - eye).magnitude - 0.7f)) { looked = true; break; }
				}
				if (looked != body.Frozen) MonsterNet.SendState(body, looked ? MonsterNet.Froze : MonsterNet.Thawed);
			}
			return body.Frozen;
		}

		#endregion

		#region Getting about

		static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
		float Dist(Network_Player p) { Vector3 d = p.FeetPosition - At; if (!kind.Water) { if (Mathf.Abs(d.y) < 3f) d.y = 0f; } else d = p.FeetPosition + Vector3.up * 0.9f - body.Middle; return d.magnitude; }
		float Yaw { get { return move != null && move.model != null ? move.model.eulerAngles.y : body.transform.eulerAngles.y; } }

		void Face(Vector3 dir, float dt, float share = 1f)
		{
			dir.y = 0f; if (dir.sqrMagnitude < 0.0004f) return;
			float turn = kind.Turn / Mathf.Max(1f, Mathf.Sqrt(Reach)) * share, y = Mathf.MoveTowardsAngle(Yaw, Quaternion.LookRotation(dir).eulerAngles.y, turn * dt);
			if (move.model != null) move.model.rotation = Quaternion.Euler(0f, y, 0f); else body.transform.rotation = Quaternion.Euler(0f, y, 0f);
		}

		void Stop()
		{
			velocity = Vector3.zero; haveGoal = false;
			if (OnGround && (Agent.hasPath || Agent.velocity.sqrMagnitude > 0.01f)) { Agent.ResetPath(); Agent.velocity = Vector3.zero; }
		}

		/// <summary>One step towards a place. Returns false when there is no way there.</summary>
		bool Go(Vector3 to, float speed, float dt, bool face = true)
		{
			if (kind.Rooted) { Face(to - At, dt); return true; }
			if (kind.Water) return Swim(to, speed, dt, face);
			if (kind.Stages > 1) to = Fenced(to);
			if (kind.Ghostly) return Drift(to, speed, dt, face);
			NavMeshAgent a = Agent;
			if (!OnGround)
			{
				// (Raft turns it off for a moment when the world shifts; else it stands beside its ground: put back on it)
				if (a != null && a.enabled && Time.time > nextPath) { nextPath = Time.time + 1f; NavMeshHit back; if (NavMesh.SamplePosition(At, out back, 6f, Filter(a)) || NavMesh.SamplePosition(Home, out back, 6f, Filter(a))) a.Warp(back.position); }
				return true;
			}
			a.speed = speed; a.isStopped = false; bool way = true;
			if (Time.time > nextPath || (to - goal).sqrMagnitude > 1f)
			{
				nextPath = Time.time + 0.3f; goal = to; NavMeshHit hit;
				if (NavMesh.SamplePosition(to, out hit, 3f, Filter(a))) a.SetDestination(hit.position); else way = false;
			}
			if (!a.pathPending && a.hasPath && a.pathStatus != NavMeshPathStatus.PathComplete) way = false;
			Vector3 v = a.desiredVelocity.sqrMagnitude > 0.02f ? a.desiredVelocity : a.velocity;
			if (face) Face(v, dt);
			// (turns on the spot before it walks the other way: nothing runs backwards)
			float off = v.sqrMagnitude > 0.02f ? Vector3.Angle(Flat(v), Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward) : 0f;
			a.speed = speed * (kind.Name == "GiantCrab" ? 1f : Mathf.Clamp01(1.25f - off / 110f));
			return way;
		}

		static NavMeshQueryFilter Filter(NavMeshAgent a) { return new NavMeshQueryFilter { agentTypeID = a.agentTypeID, areaMask = NavMesh.AllAreas }; }
		static int solid; static readonly RaycastHit[] ahead = new RaycastHit[8];

		/// <summary>In the water: straight on, round what stands in the way, never out of the sea nor into its floor.</summary>
		bool Swim(Vector3 to, float speed, float dt, bool face)
		{
			if (solid == 0) solid = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			float r = Mathf.Max(0.35f, kind.Radius * Reach * 0.8f); Vector3 at = At, want = to - at;
			want = want.normalized * speed * Mathf.Clamp01(want.magnitude / 1.2f);
			Vector3 mid = at; int n = want.sqrMagnitude < 0.01f ? 0 : Physics.SphereCastNonAlloc(mid - want.normalized * 0.3f, r * 0.8f, want.normalized, ahead, 2.2f * r + 0.9f, solid, QueryTriggerInteraction.Ignore);
			bool way = true;
			for (int i = 0; i < n; i++)
			{
				RaycastHit h = ahead[i]; if (h.collider == null || h.collider.transform.IsChildOf(body.transform) || h.collider.GetComponentInParent<Network_Player>() != null || h.collider.GetComponentInParent<AI_NetworkBehaviour>() != null) continue;
				Vector3 normal = h.distance <= 0f ? Vector3.up : h.normal; float close = 1f - Mathf.Clamp01(h.distance / (2.2f * r + 0.9f)); way &= close < 0.9f;
				// (along it, and a little to its own side and up)
				Vector3 along = Vector3.ProjectOnPlane(want, normal); if (along.magnitude < speed * 0.35f) along += Vector3.Cross(Vector3.up, normal) * side * speed * 0.6f + Vector3.up * speed * 0.5f;
				want = Vector3.Lerp(want, along + normal * speed * close * 0.7f, 0.35f + 0.65f * close); break;
			}
			velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-dt * 2.6f)); Vector3 next = at + velocity * dt;
			body.transform.position = InSea(next, mid.y, dt * 2f, dt * 3f); if (face) Face(velocity, dt);
			return way;
		}

		/// <summary>Over the sea's floor and under its surface, brought there this far at most.</summary>
		Vector3 InSea(Vector3 next, float from, float up, float down)
		{
			float low = kind.Low * Reach + 0.12f, top = -kind.High * Reach - 0.35f;
			RaycastHit floor; if (Physics.Raycast(new Vector3(next.x, from + 0.5f, next.z), Vector3.down, out floor, low + 1.6f, solid, QueryTriggerInteraction.Ignore) && next.y < floor.point.y + low) next.y = Mathf.MoveTowards(next.y, floor.point.y + low, up);
			if (next.y > top) next.y = Mathf.MoveTowards(next.y, top, down);
			return next;
		}

		/// <summary>A strike in the water: straight at where it aimed (Swim keeps clear of the sand from metres off, and swerved past a player near it); what it meets it slides along.</summary>
		void Glide(Vector3 step, float far)
		{
			if (solid == 0) solid = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			Vector3 at = At; RaycastHit h;
			if (far > 0.001f && Physics.SphereCast(at, 0.3f * Reach, step / far, out h, far + 0.1f, solid, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(body.transform) && h.collider.GetComponentInParent<Network_Player>() == null && h.collider.GetComponentInParent<AI_NetworkBehaviour>() == null) { Vector3 there = step / far * Mathf.Clamp(h.distance - 0.1f, 0f, far); Vector3 rest = step - there; step = there + (h.normal.y > 0.5f ? new Vector3(rest.x, Mathf.Max(rest.y, -(h.normal.x * rest.x + h.normal.z * rest.z) / h.normal.y), rest.z) : Vector3.ProjectOnPlane(rest, h.normal)); } // (up to it, then along it: on a stuttering machine one step is metres long)
			body.transform.position = InSea(at + step, at.y, far + 0.02f, far + 0.02f);
		}

		/// <summary>Not getting on for a while although it wants to: true (and starts counting anew).</summary>
		bool Stuck(float seconds)
		{
			if ((At - stuckAt).sqrMagnitude > 0.35f) { stuckAt = At; stuckSince = Time.time; return false; }
			if (Time.time - stuckSince < seconds) return false;
			stuckSince = Time.time; return true;
		}

		void Stroll(float dt)
		{
			if (Time.time < wakeUntil || kind.Rooted) { if (kind.Rooted) velocity = Vector3.zero; return; }
			if (!haveGoal)
			{
				if (kind.Water) Swim(At, 0f, dt, false);
				if (Time.time < restUntil) return;
				float a = UnityEngine.Random.value * Mathf.PI * 2f, r = UnityEngine.Random.Range(2.5f, Mathf.Min(9f, kind.Leash * 0.4f)); Vector3 to = Home + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
				if (kind.Water) to.y = Home.y + UnityEngine.Random.Range(-1.5f, 1.5f);
				else if (kind.Ghostly) { if (!Inside(to)) { restUntil = Time.time + 0.2f; return; } }
				else { NavMeshHit h; if (!OnGround || !NavMesh.SamplePosition(to, out h, 3f, Filter(Agent)) || Mathf.Abs(h.position.y - Home.y) > 5f) { restUntil = Time.time + 1f; return; } to = h.position; }
				goal = to; from = At; haveGoal = true; nextPath = 0f; stuckSince = Time.time; stuckAt = At;
			}
			Vector3 g = goal; bool way = Go(g, kind.Walk * Speed, dt);
			if ((kind.Water ? (At - g) : Flat(At - g)).magnitude < 0.8f + 0.3f * kind.Radius || !way || Stuck(3f)) { Stop(); restUntil = Time.time + UnityEngine.Random.Range(2f, 7f); }
		}

		void GoHome(float dt)
		{
			bool way = Go(Home, Mathf.Lerp(kind.Walk, kind.Run, 0.35f) * Speed, dt);
			if ((kind.Water ? At - Home : Flat(At - Home)).magnitude < 1.6f) { Stop(); Now = Doing.Strolls; calmSince = Time.time; restUntil = Time.time + 2f; return; }
			// (no way home and nobody near to see it: put back)
			if ((!way || Stuck(4f)) && !Players.All.Any(p => p != null && Dist(p) < 25f))
			{
				if (kind.Water || kind.Ghostly) body.transform.position = Home; else { NavMeshHit h; if (Agent != null && NavMesh.SamplePosition(Home, out h, 6f, Filter(Agent)) && Agent.enabled) Agent.Warp(h.position); }
			}
		}

		void Follow(float dt)
		{
			if (Target == null) { Lose("no player"); return; }
			if (kind.Ghostly) { Haunt(dt); return; }
			Vector3 to = Target.FeetPosition, d = to - At; float dist = Dist(Target);
			if (Time.time < wakeUntil) { Face(d, dt, 0.5f); return; }
			if (Time.time >= nextAttack && Choose(dist, d)) return;
			// its best distance: where one of its close attacks reaches that it can use now (not one kept for the boss phase, or for later:
			// it stood there and waited)
			float ready = 0f, any = 0f;
			foreach (MonsterAttack a in kind.Attacks) if (a.Weight > 0f && a.From <= 1.3f && !a.Blind && (!a.Boss || boss) && InStage(a)) { any = Mathf.Max(any, a.To); if (Time.time >= readyAt[a.Act] - 0.5f) ready = Mathf.Max(ready, a.To); }
			float close = (ready > 0f ? ready : any > 0f ? any : 2f) * Reach * 0.72f;
			// (a bush or a post in between just there: closer, it won't strike at what it doesn't see)
			if (lostSince >= 0f && close > 2f) close = 2f;
			bool rest = Time.time < nextAttack;
			// (a swimmer with nothing ready keeps its distance: from right against a player its blow can't be got away from, and the eel shoots past)
			bool off = kind.Water && dist < close * (rest ? 1.7f : 0.8f);
			if (dist > close || kind.Water)
			{
				Vector3 g = to; if (kind.Water) { g = to + Vector3.up * 0.9f; if (off) g = At - Flat(d).normalized * 2f + Vector3.Cross(Vector3.up, Flat(d).normalized) * side * 2.5f; }
				bool way = Go(g, (off || rest && dist < close * 2f ? Mathf.Lerp(kind.Walk, kind.Run, 0.4f) : kind.Run) * Speed, dt, !off);
				if (off) { Face(d, dt); stuckSince = Time.time; way = true; }
				// it can't come to them (a rock, a ledge): after a while it gives up, unless it can throw
				bool stuck = Stuck(4.5f); if (!way || stuck) { if (farSince < 0f) farSince = Time.time; if (stuck || Time.time - farSince > 6f) { bool throws = kind.Stages > 1 || kind.Attacks.Any(a => a.Reach == MonsterReach.Throw) && dist < 18f; farSince = -1f; if (!throws) Lose("can't get to the player"); } } else farSince = -1f;
			}
			else { Stop(); stuckSince = Time.time; farSince = -1f; Face(d, dt); }
		}

		#endregion

		#region Attacks

		int lastPick = -1;
		bool Choose(float dist, Vector3 d)
		{
			float off = Vector3.Angle(Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward, Flat(d)), sum = 0f; MonsterAttack pick = null; float reach = Mathf.Max(0.6f, Reach);
			if (kind.Ghostly && !Fair()) return false;
			foreach (MonsterAttack a in kind.Attacks)
			{
				if (a.Weight <= 0f || (a.Boss && !boss) || (OnlyAct >= 0 && a.Act != OnlyAct) || Time.time < readyAt[a.Act]) continue;
				if (dist < a.From * reach || dist > a.To * reach || !InStage(a)) continue;
				// (one in stages doesn't do the same again when it could do something else)
				float weight = a.Weight * (kind.Stages > 1 && a.Act == lastPick ? 0.25f : 1f);
				if (a.Blind) { sum += weight; if (UnityEngine.Random.value * sum <= weight) pick = a; continue; }
				if (a.Angle < 300f && off > 50f && a.Reach != MonsterReach.Ring && a.Reach != MonsterReach.Ball) continue;
				if (!kind.Water && dist > 3f && a.Reach != MonsterReach.Throw && Mathf.Abs(d.y) > 1.6f + 0.35f * dist) continue;
				if (a.Reach == MonsterReach.Dash && !kind.Water && !kind.Ghostly && !Clear(Target.FeetPosition)) continue;
				if (dist > 2.5f && !Sees(Target, 60f)) continue;
				sum += weight; if (UnityEngine.Random.value * sum <= weight) pick = a;
			}
			if (pick == null) return false;
			lastPick = pick.Act; Launch(pick); return true;
		}

		/// <summary>The ground runs on straight to there (no wall, no edge).</summary>
		bool Clear(Vector3 to) { NavMeshHit h; return OnGround && !NavMesh.Raycast(At, to, out h, Filter(Agent)); }

		MonsterAttack act; float began;
		/// <summary>An attack begins (not named Start: Unity calls that itself).</summary>
		void Launch(MonsterAttack a)
		{
			act = a; began = Time.time; aimed = wasLanding = false; aims = 0; waited = 0f; swam = swim; Now = Doing.Attacks; Attacked[a.Act]++; from = At; dash = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
			if (OnGround) { Agent.ResetPath(); Agent.velocity = Vector3.zero; }
			MonsterNet.SendAct(body, a.Act, Target != null ? Target.FeetPosition : At + dash * 3f);
		}

		/// <summary>Tests: faces this way at once.</summary>
		public void Point(Vector3 dir) { Face(dir, 1000f); }

		/// <summary>Tests and the boss phase: starts this act now, whatever the distance.</summary>
		public bool Force(int which)
		{
			if (!Raft_Network.IsHost || body.Dead || which < 0 || which >= kind.Attacks.Length) return false;
			if (!begun) Begin(); if (!body.Awake) Wake(); if (Target == null) Target = Players.All.Where(p => p != null).OrderBy(p => Dist(p)).FirstOrDefault();
			Launch(kind.Attacks[which]); return true;
		}

		void Attack(float dt)
		{
			MonsterMoves m = body.Moves; float t = (Time.time - began) * body.Slow; if (m == null) { Now = Doing.Follows; return; }
			MonsterAct how = act.Act < m.Acts.Length ? m.Acts[act.Act] : null; if (how == null) { Now = Doing.Follows; return; }
			float hit = how.Hits.Length > 0 ? how.Hits[0] : how.Length * 0.5f, go = act.Reach == MonsterReach.Dash || act.Reach == MonsterReach.Landing || act.Reach == MonsterReach.Coil ? act.GoFrom : hit;
			Vector3 to = Target != null ? Target.FeetPosition : At + dash;
			if (kind.Ghostly && act.Reach == MonsterReach.Throw) AimNext(how, t);
			if (act.Reach != MonsterReach.None && t < go - (act.Reach == MonsterReach.Landing ? act.Early : act.Locks)) { if (Target != null) Face(to - At, dt, 0.85f); }
			else if (!aimed)
			{
				// from here on it is decided where it goes: everyone sees the spot
				aimed = true; dash = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward; from = At; landing = to;
				if (act.Reach == MonsterReach.Landing)
				{
					Vector3 d = Flat(to - At); float far = Mathf.Min(d.magnitude, act.To * Reach * 1.05f); landing = At + d.normalized * far; if (kind.Stages > 1) landing = Fenced(landing); NavMeshHit h;
					landing = OnGround && NavMesh.Raycast(At, landing, out h, Filter(Agent)) ? h.position : OnGround && NavMesh.SamplePosition(landing, out h, 2.5f, Filter(Agent)) ? h.position : At; dash = d.sqrMagnitude > 0.01f ? d.normalized : dash;
				}
				else if (act.Reach == MonsterReach.Dash && kind.Water && Target != null) dash = (to + Vector3.up * 0.9f - body.Middle).normalized;
				else if (act.Reach == MonsterReach.Coil && Target != null) { Vector3 d = Vector3.ClampMagnitude(to + Vector3.up * 0.9f - body.Middle, act.To * Reach * 1.1f); landing = At + d; if (d.sqrMagnitude > 0.01f) dash = d.normalized; }
				if (act.Reach == MonsterReach.Landing || act.Reach == MonsterReach.Throw && !kind.Ghostly || act.Reach == MonsterReach.Line) MonsterNet.SendAim(body, act.Reach == MonsterReach.Line ? At + dash * act.Ahead * Reach : landing);
			}
			if (aimed && kind.Water && (act.Reach == MonsterReach.Dash || act.Reach == MonsterReach.Coil) && t < act.GoTo) Face(dash, dt, 4f); // (the nose into its line before it shoots off: one that hadn't turned yet swam sideways, and its sword stuck out at somebody who had got away)
			// (by the clock, not by frames: a slow machine's charge goes as far as a quick one's)
			float ago = t - Time.deltaTime * body.Slow;
			if (aimed && act.GoTo > act.GoFrom && t >= act.GoFrom && ago <= act.GoTo)
			{
				if (act.Reach == MonsterReach.Landing)
				{
					float q = Mathf.Clamp01((t - act.GoFrom) / (act.GoTo - act.GoFrom)); Vector3 next = Vector3.Lerp(from, landing, q);
					if (OnGround) { Agent.Move(next - At); } wasLanding = true; Face(dash, dt, 2f);
				}
				else if (act.Reach == MonsterReach.Coil) { Vector3 step = Vector3.Lerp(from, landing, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(act.GoFrom, act.GoTo, t))) - At; velocity = Vector3.zero; Glide(step, step.magnitude); }
				else
				{
					// (starts and ends softly; a wall or the end of its ground stops it)
					float v = act.GoSpeed * Mathf.Lerp(1f, Reach, 0.5f), far = v * (act.GoTo - act.GoFrom) / body.Slow * (Gone(Mathf.InverseLerp(act.GoFrom, act.GoTo, t)) - Gone(Mathf.InverseLerp(act.GoFrom, act.GoTo, ago))); Vector3 step = dash * far;
					if (kind.Water) { velocity = dash * v; Glide(step, far); } else if (kind.Ghostly) { velocity = dash * v * 0.6f; Pass(step, dt); } else if (OnGround) Agent.Move(step);
					if (act.Reach == MonsterReach.Arc && Target != null) { dash = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward; Face(to - At, dt, 0.4f); }
				}
			}
			// (it brakes hard as it begins: one that glides on after a player who backs away can't be got away from)
			else if (kind.Water) { velocity = Vector3.Lerp(velocity, Vector3.zero, Mathf.Min(1f, dt * 9f)); Swim(At, 0f, dt, false); }
			else if (kind.Ghostly)
			{
				// (its hands up it comes slowly nearer, until it knows where it strikes; else it hangs there)
				Vector3 d = Flat(to - At); bool near = act.Reach == MonsterReach.Arc && !aimed && Target != null && d.magnitude > 1.25f * Reach;
				Drift(near ? At + d : At, near ? 1.7f * Speed : 0f, dt, false); if (act.Reach == MonsterReach.Throw && Target != null) Face(d, dt, 0.7f);
			}
			// (nobody in its coils, or long enough: it lets go)
			if (act.Reach == MonsterReach.Coil && (t >= act.Holds || t >= hit + 0.18f && !Caught())) { LetGo(); return; }
			if (t < how.Length) return;
			// done: a rest, shorter for a boss in its second phase
			float pace = (kind.Stages > 1 ? StagePace() : boss ? 0.65f : 1f) * UnityEngine.Random.Range(0.85f, 1.25f); readyAt[act.Act] = Time.time + act.Pause * pace; nextAttack = Time.time + act.Pause * 0.4f * pace; side = -side;
			Now = Target != null ? Doing.Follows : Doing.GoesHome; stuckAt = At; stuckSince = Time.time; nextPath = 0f;
			if (kind.Name == "Lion" && act.Act != 2 && ++wound >= (boss ? 5 : 3)) { wound = 0; Launch(kind.Attacks[2]); }
		}
		int wound;

		/// <summary>Whether anybody is in its coils, as the host sees it (their own machine decides whether it caught them: a little room for that).</summary>
		bool Caught() { foreach (Network_Player p in Players.All) if (p != null && p.PlayerScript != null && !p.PlayerScript.IsDead && (p.FeetPosition + Vector3.up * 0.9f - body.Middle).magnitude < act.Radius * Reach + 1.2f) return true; return false; }

		/// <summary>Out of its coils and away: the attack that follows the coil in its list.</summary>
		void LetGo()
		{
			int i = Array.IndexOf(kind.Attacks, act); if (i < 0 || i + 1 >= kind.Attacks.Length) { Now = Doing.Follows; return; }
			readyAt[act.Act] = Time.time + act.Pause * (boss ? 0.65f : 1f) * UnityEngine.Random.Range(0.85f, 1.25f); Launch(kind.Attacks[i + 1]);
		}
		/// <summary>How much of a charge is behind it: quicker over the first sixth, slower over the last quarter.</summary>
		static float Gone(float q) { return q < 1f / 6f ? 3f * q * q : q < 0.75f ? q - 1f / 12f : 0.7916667f - 2f * (1f - q) * (1f - q); }

		#endregion
	}

	/// <summary>
	/// The ground monsters walk on: two sizes of walker of their own (Raft's animals' ones are for theirs). An island gets the
	/// ground of the sizes it needs, built with its animals' (CreatureSpawner.BuildNavMesh).
	/// </summary>
	public static class MonsterGround
	{
		static NavMeshBuildSettings small, big; static bool made;
		static void Make()
		{
			if (made) return;
			made = true;
			small = NavMesh.CreateSettings(); small.agentRadius = 0.45f; small.agentHeight = 1.1f; small.agentClimb = 0.45f; small.agentSlope = 42f;
			big = NavMesh.CreateSettings(); big.agentRadius = 0.85f; big.agentHeight = 2.3f; big.agentClimb = 0.55f; big.agentSlope = 38f;
		}

		/// <summary>The walker a monster of this size needs (null: it doesn't walk).</summary>
		public static int? For(MonsterKind k, float size)
		{
			if (k == null || k.Water || k.Rooted || k.Ghostly) return null;
			Make(); return k.Radius * size > 0.62f || k.Height * size > 2.6f ? big.agentTypeID : small.agentTypeID;
		}

		/// <summary>The build settings of one of ours (false: not ours).</summary>
		public static bool Settings(int agentType, ref NavMeshBuildSettings s)
		{
			if (!made) return false;
			if (agentType == small.agentTypeID) { s = small; return true; }
			if (agentType == big.agentTypeID) { s = big; return true; }
			return false;
		}

		/// <summary>Host: the animal that carries it walks on that ground, as wide as the monster.</summary>
		public static void Fit(AI_NetworkBehaviour ai, MonsterKind k, float size)
		{
			int? type = For(k, size); if (type == null) return;
			foreach (NavMeshAgent a in ai.GetComponentsInChildren<NavMeshAgent>(true))
			{
				bool on = a.enabled; a.enabled = false;
				// (the agent's own sizes grow with the animal's scale)
				float by = Mathf.Max(0.05f, ai.transform.localScale.x); a.agentTypeID = type.Value; a.radius = k.Radius * size * 0.8f / by; a.height = k.Height * size * 0.9f / by; a.baseOffset = 0f; a.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance; a.stoppingDistance = 0.2f;
				a.enabled = on;
			}
		}
	}
}
