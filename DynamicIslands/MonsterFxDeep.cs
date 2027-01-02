using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The ten big sea monsters' attacks as this machine's player sees and feels them (MonsterFx hands them over). What hits is the part one sees: its jaws, its hammer, its
	/// saw, its tail - followed from frame to frame along their way, so nothing slips through on a slow machine - or a ring of lightning, a wall of water, a pull.
	/// </summary>
	static class MonsterFxDeep
	{
		sealed class State { public int Act = -1; public float Began; public readonly Vector3[] Last = new Vector3[8]; public int Done; public float Puff, Warned = -999f; public bool Shown, Low; }
		static readonly Dictionary<MonsterBody, State> states = new Dictionary<MonsterBody, State>();
		static State Of(MonsterBody b)
		{
			State s; if (!states.TryGetValue(b, out s)) { foreach (MonsterBody gone in states.Keys.Where(x => x == null).ToList()) states.Remove(gone); states[b] = s = new State(); }
			if (s.Act != b.Act || s.Began != b.ActStart) { s.Act = b.Act; s.Began = b.ActStart; s.Done = 0; s.Shown = false; var m = b.Moves as DeepMoves; if (m != null && b.Act >= 0 && m.Limbs(b.Act) <= 8) for (int i = 0; i < m.Limbs(b.Act); i++) s.Last[i] = m.Limb(b.Act, i); }
			return s;
		}

		internal static void Aim(MonsterBody b, Vector3 to) { var m = b.Moves as DeepMoves; if (m != null) m.Aims.Add(to + Vector3.up * 0.9f); }

		static bool Seen(MonsterBody b, Vector3 chest) { Vector3 from = b.Middle; return Helper.HasClearVision(from, chest, LayerMasks.MASK_Obstruction, (chest - from).magnitude - 0.4f); }

		/// <summary>An attack's moment (its n-th) has come: what starts then. Limbs and charges hit by themselves (During).</summary>
		internal static void Hit(MonsterBody b, MonsterAttack a, int n)
		{
			var m = b.Moves as DeepMoves; if (m == null || a.Deep == null) return; float s = b.Scale; Vector3 fwd = b.Holder.forward; DeepBlow f = a.Deep;
			switch (f.Shape)
			{
				case DeepShape.Ink: MonsterCloud.Start(b, a, b.Middle + fwd * a.Ahead * s); MonsterFx.Bubbles(b.Middle + fwd * s, 2f * s, 20); return;
				case DeepShape.Ring: DeepRing.Start(b, a, f.Limbs.Length > 0 ? m.Limb(a.Act, 0) : b.Middle); if (b.Kind.Deep.Crawls) { MonsterFx.Dust(b.transform.position, 1.6f * s, 26, MonsterFx.Sand); MonsterFx.Shake(b.transform.position, 0.6f * s); } else MonsterFx.Spark(b.Middle, 1.6f * s, true); return;
				case DeepShape.Wave: DeepWave.Start(b, a, b.Middle + fwd * s, fwd); return;
				case DeepShape.Grab: if (n > 0 && b.Holding && !b.HurtSince(b.HeldAt)) MonsterFx.Struck(b, a, b.transform.position); MonsterFx.Bubbles(b.Middle + fwd * a.Ahead * s, a.Radius * s, n == 0 ? 26 : 12); return;
				case DeepShape.Limbs: case DeepShape.Suck: if (m.Limbs(a.Act) > 0) MonsterFx.Bubbles(m.Limb(a.Act, 0), 0.9f * s, 14); return;
			}
		}

		/// <summary>Every frame of an attack.</summary>
		internal static void During(MonsterBody b, MonsterAttack a, float t)
		{
			var m = b.Moves as DeepMoves; DeepBlow f = a.Deep; if (m == null || f == null) return; State s = Of(b); MonsterAct how = m.Acts[a.Act];
			switch (f.Shape)
			{
				case DeepShape.Grab: Grip(b, a, m, how, t); return;
				case DeepShape.Ring: case DeepShape.Wave: case DeepShape.Ink: case DeepShape.Rest: return;
			}
			if (f.Shape == DeepShape.Suck) Suck(b, a, m, how, t, s);
			bool dash = f.Shape == DeepShape.Dash; float from = dash ? a.GoFrom : how.Hits[0];
			if (dash && t > from && t < a.GoTo && Time.time > s.Puff) { s.Puff = Time.time + 0.05f; MonsterFx.Bubbles(m.Limb(a.Act, 0), 0.8f * b.Scale, 4); }
			Vector3 feet; bool ground, alive = MonsterFx.Feet(out feet, out ground, true); Vector3 chest = feet + Vector3.up * 0.9f; int window = -1, count = m.Limbs(a.Act); float r = a.Radius * b.Scale + 0.3f;
			if (dash) { if (t >= from && t <= a.GoTo + 0.06f) window = 0; } else for (int i = 0; i < how.Hits.Length; i++) if (t >= how.Hits[i] && (t <= how.Hits[i] + f.For || (s.Done & 1 << (i + 8)) == 0)) window = i;
			if (window >= 0) s.Done |= 1 << (window + 8); // (each moment is looked at once at least, however slow the machine is)
			for (int k = 0; k < count && k < 8; k++)
			{
				Vector3 now = m.Limb(a.Act, k), was = s.Last[k]; s.Last[k] = now; if (!alive || window < 0 || (s.Done & 1 << window) != 0) continue;
				Vector3 way = now - was; if (way.sqrMagnitude > 64f) was = now; way = now - was; float q = way.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(chest - was, way) / way.sqrMagnitude) : 1f;
				if ((chest - was - way * q).magnitude > r || !Seen(b, chest)) continue;
				s.Done |= 0xff; b.Struck = true; MonsterFx.Struck(b, a, dash || f.Shape == DeepShape.Limbs && f.Away != DeepAway.Back ? was : b.transform.position);
			}
		}

		/// <summary>In its arms: kept before its mouth until it is hit, or lets go by itself.</summary>
		static void Grip(MonsterBody b, MonsterAttack a, DeepMoves m, MonsterAct how, float t)
		{
			Vector3 feet; bool ground, alive = MonsterFx.Feet(out feet, out ground, true); Vector3 chest = feet + Vector3.up * 0.9f, grip = b.Middle + b.Holder.forward * a.Ahead * b.Scale; Network_Player me = MonsterFx.MyPlayer;
			if (!b.Holding)
			{
				if (b.Struck || !alive || t < how.Hits[0] || t > how.Hits[0] + a.Deep.For || (chest - grip).magnitude > a.Radius * b.Scale + 0.3f || !Seen(b, chest)) return;
				b.Struck = b.Holding = true; b.HeldAt = Time.time; b.PassThrough(me.PersonController.controller); MonsterFx.Struck(b, a, b.transform.position);
				if (Time.time > nextTold) { nextTold = Time.time + 45f; IslandInfo.ShowMessage("The " + b.Kind.Label.ToLowerInvariant() + " has you: hit it and it lets go!"); }
				return;
			}
			Vector3 d = grip - chest; if (!alive || b.HurtSince(b.HeldAt) || t > a.Holds || d.magnitude > 5f * b.Scale) { b.Holding = false; return; }
			CharacterController cc = me.PersonController.controller; if (cc != null && cc.enabled) cc.Move(Vector3.ClampMagnitude(d, 7f * Time.deltaTime));
		}
		/// <summary>However dark the night and however hard the world: no single attack kills somebody who was well (a grip counts as one, all its bites together).</summary>
		internal static float Fair(MonsterBody b, MonsterAttack a, float damage, Network_Player me)
		{
			int parts = a.Deep != null && a.Deep.Shape == DeepShape.Grab ? b.Moves.Acts[a.Act].Hits.Length : 1; float most = 0.9f * me.Stats.stat_health.Max / parts / Mathf.Max(0.1f, MonsterDifficulty.Factor * NightDanger.MonsterFactor);
			return Mathf.Min(damage, most);
		}
		static float nextTold;

		/// <summary>Every frame while it lives, on every machine: a warning before one of the dangerous ones is near, and a roar when it begins to fight for its life.</summary>
		internal static void Each(MonsterBody b)
		{
			if (b.Kind.Deep.Tier < 2) return; State s = Of(b); bool low = b.LowHealth;
			if (low != s.Low) { s.Low = low; if (low) { MonsterSounds.Play(b.Kind, "notice", b.transform.position, b.Scale); MonsterFx.Bubbles(b.Middle, 2f * b.Scale, 40); } }
			Network_Player me = MonsterFx.MyPlayer; if (me == null || Time.time < s.Warned + 240f) return; Vector3 d = b.Middle - me.transform.position; if (d.sqrMagnitude > 48f * 48f || me.PersonController == null || me.PersonController.controllerType != ControllerType.Water) return;
			s.Warned = Time.time; MonsterSounds.Play(b.Kind, "idle", me.transform.position + Vector3.ClampMagnitude(d, 9f), 1f); Warnings++;
			IslandInfo.ShowMessage(b.Kind.Deep.Tier > 2 ? "Something huge hunts in this water. Are you ready for it? It doesn't follow far." : "Something big hunts in this water. It doesn't follow far.");
		}
		/// <summary>Tests: how long ago one of it was warned of, and what stands in the way of it.</summary>
		internal static float WarnedAgo(MonsterBody b) { return Time.time - Of(b).Warned; }
		/// <summary>Tests: how often somebody was warned.</summary>
		internal static int Warnings;

		/// <summary>It draws the water into its mouth, and who is before it with it: slower than one swims.</summary>
		static void Suck(MonsterBody b, MonsterAttack a, DeepMoves m, MonsterAct how, float t, State s)
		{
			if (t < a.GoFrom || t > how.Hits[0]) return; Vector3 mouth = m.Limb(a.Act, 0), fwd = b.Holder.forward; float far = a.Deep.Ahead * b.Scale;
			if (Time.time > s.Puff) { s.Puff = Time.time + 0.03f; for (int i = 0; i < 3; i++) { Vector3 o = (fwd + UnityEngine.Random.insideUnitSphere * 0.55f).normalized * UnityEngine.Random.Range(0.5f, 1f) * far; MonsterFx.Emit(MonsterFx.Puffs, mouth + o, -o * 1.9f, new Color(0.85f, 0.96f, 1f, 0.55f), UnityEngine.Random.Range(0.06f, 0.2f), 0.5f); } }
			Vector3 feet; bool ground; if (!MonsterFx.Feet(out feet, out ground, true)) return; Vector3 d = mouth - feet - Vector3.up * 0.9f;
			if (d.magnitude > far + 1f || d.magnitude < 0.4f || Vector3.Angle(fwd, -d) > 50f || !Seen(b, feet + Vector3.up * 0.9f)) return;
			CharacterController cc = MonsterFx.MyPlayer.PersonController.controller; if (cc != null && cc.enabled) cc.Move(d.normalized * a.Deep.Pull * Time.deltaTime);
		}

		static void Tip(string t) { if (t == null || Time.time < grazed + 40f) return; grazed = Time.time; IslandInfo.ShowMessage(t); }

		/// <summary>What a hit on one counts (on the hitting player's machine): a quarter from the raft or a shore; its armour; its shut shell.</summary>
		internal static readonly float[] Graze = { 1f, 0.25f, 0.2f, 0.15f }; static float grazed = -99f;
		/// <summary>The second blow in one opening: it is on its guard again, and from the third on a blow only grazes it.</summary>
		internal static readonly float[] Second = { 1f, 0.4f, 0.3f, 0.15f };
		/// <summary>Seconds it is on its guard after a full blow: so long none counts in full, even in an opening; twice as long and one does without an opening too (nobody has to chase it in vain).</summary>
		internal static readonly float[] Guard = { 0f, 1.5f, 2.3f, 2.8f };
		internal static float Takes(MonsterBody b, float damage, Vector3 at)
		{
			DeepSea d = b.Kind.Deep; var m = b.Moves as DeepMoves; Network_Player me = MonsterFx.MyPlayer; bool wet = me != null && me.PersonController != null && !me.PersonController.HasRaftAsParent && me.PersonController.controllerType == ControllerType.Water;
			if (!wet) damage *= 0.25f; if (m != null && m.Shut) return damage * d.Shut;
			string tip = null;
			if (wet) { bool open = Time.time <= b.OpenUntil; if (open) b.Opened++; float since = Time.time - b.FullAt; if (since > Guard[d.Tier] * 2f || open && b.Opened == 1 && since > Guard[d.Tier]) b.FullAt = Time.time; else if (!open || b.Opened > 2) { damage *= Graze[d.Tier]; if (!open) tip = "That only grazed it: it is on its guard. Wait for its next attack and strike then."; } else damage *= Second[d.Tier]; }
			if (d.Front == 1f && d.Back == 1f) { Tip(tip); return damage; }
			Vector3 o = Quaternion.Inverse(b.Holder.rotation) * (at - b.Middle) / Mathf.Max(0.1f, b.Scale); if (o.magnitude > b.Kind.Length && me != null) o = Quaternion.Inverse(b.Holder.rotation) * (me.transform.position - b.Middle);
			bool front = o.z > 0.15f; if (front && d.Front < 1f && tip == null) tip = b.Kind.Name == "ColossalSquid" ? "Its arms took that blow. Strike it behind them." : "Its armour took that blow. Strike it behind the plates."; Tip(tip);
			return damage * (front ? d.Front : d.Back);
		}
	}

	/// <summary>A ring that runs out from it: of lightning in the plane of the ray, or of stirred sand over the sea floor. Over it or under it one is safe.</summary>
	sealed class DeepRing : MonsterThing
	{
		float was; bool done, sand;
		internal static void Start(MonsterBody b, MonsterAttack a, Vector3 at) { DeepRing r = Make<DeepRing>("DeepRing", b, a, at); r.sand = b.Kind.Deep.Crawls; }
		void Update()
		{
			T += Time.deltaTime; float r = T * A.Deep.Speed * Mathf.Sqrt(Size), most = A.Ahead * Size; if (r > most + 0.5f) { Destroy(gameObject); return; }
			int n = (int)Mathf.Clamp(r * 7f, 10f, 46f); float turn = UnityEngine.Random.value * 6.28f;
			for (int i = 0; i < n; i++)
			{
				float a = turn + i * Mathf.PI * 2f / n; Vector3 o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
				if (sand) MonsterFx.Emit(MonsterFx.Puffs, transform.position + o * r + Vector3.up * UnityEngine.Random.Range(0.1f, 0.9f), o * 2f + Vector3.up * 0.7f, new Color(0.80f, 0.72f, 0.55f, 0.5f), UnityEngine.Random.Range(0.3f, 0.7f), UnityEngine.Random.Range(0.35f, 0.7f));
				else MonsterFx.Emit(MonsterFx.Puffs, transform.position + o * (r + UnityEngine.Random.Range(-0.2f, 0.2f)) + Vector3.up * UnityEngine.Random.Range(-0.25f, 0.25f), o * 1.5f, i % 3 == 0 ? new Color(1f, 1f, 1f, 1f) : new Color(0.45f, 0.85f, 1f, 0.95f), UnityEngine.Random.Range(0.10f, 0.32f), UnityEngine.Random.Range(0.12f, 0.3f));
			}
			Vector3 feet; bool ground; float before = was; was = r; if (done || Of == null || !MonsterFx.Feet(out feet, out ground, true)) return;
			Vector3 e = feet + Vector3.up * 0.9f - transform.position; float y = sand ? Mathf.Max(0f, e.y - 0.7f) : e.y; e.y = 0f; float m = Mathf.Clamp(e.magnitude, before, r) - e.magnitude;
			if (e.magnitude < most + 0.3f && Mathf.Sqrt(m * m + y * y) < A.Radius * Size + 0.3f) { done = true; MonsterFx.Struck(Of, A, transform.position); }
		}
	}

	/// <summary>A wall of water that runs ahead and carries away who is in it: as wide as both flippers.</summary>
	sealed class DeepWave : MonsterThing
	{
		Vector3 way; float was; bool done;
		internal static void Start(MonsterBody b, MonsterAttack a, Vector3 at, Vector3 way) { DeepWave w = Make<DeepWave>("DeepWave", b, a, at); w.way = way; }
		void Update()
		{
			T += Time.deltaTime; float r = T * A.Deep.Speed * Mathf.Sqrt(Size), most = A.Ahead * Size; if (r > most) { Destroy(gameObject); return; } Vector3 across = Vector3.Cross(Vector3.up, way).normalized; float wide = A.Radius * Size, fade = 1f - 0.5f * r / most;
			for (int i = 0; i < 12; i++) MonsterFx.Emit(MonsterFx.Puffs, transform.position + way * (r + UnityEngine.Random.Range(-0.5f, 0.1f)) + across * UnityEngine.Random.Range(-wide, wide) + Vector3.up * UnityEngine.Random.Range(-1f, 1f) * Size, way * A.Deep.Speed * 0.6f, new Color(0.82f, 0.95f, 1f, 0.6f * fade), UnityEngine.Random.Range(0.12f, 0.5f), UnityEngine.Random.Range(0.25f, 0.5f));
			Vector3 feet; bool ground; float before = was; was = r; if (done || Of == null || !MonsterFx.Feet(out feet, out ground, true)) return;
			Vector3 e = feet + Vector3.up * 0.9f - transform.position; float along = Vector3.Dot(e, way), off = Mathf.Max(0f, (e - way * along).magnitude - wide), m = Mathf.Clamp(along, before, r) - along;
			if (Mathf.Sqrt(m * m + off * off) < 0.45f) { done = true; MonsterFx.Struck(Of, A, transform.position); }
		}
	}
}
