using System;
using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Sea serpent: eighteen joints that go where its head went, with a wave running down them. Bites with a short lunge, chases
	/// round in a ring until its tail lashes out, and (a boss) winds itself round a player: its body follows its head round them.
	/// </summary>
	public sealed class SerpentMoves : MonsterMoves
	{
		const int Joints = 18; const float Long = 0.40f, Ring = 0.95f;
		readonly int head, jaw, crown, pL, pR, qL, qR; readonly int[] j = new int[Joints]; readonly Vector3 end = new Vector3(0f, 0f, -7.05f);
		readonly Vector3[] at = new Vector3[Joints + 1]; readonly float[] under = new float[Joints]; int turn; readonly Gaze gaze = new Gaze();
		float swim, slow, dive, bank, rise, coil, coiled, whip, leave = 1f; bool begun; float seat, grip, squeeze; Vector3 leftAt; Quaternion leftTurn = Quaternion.identity, rootTurn = Quaternion.identity; Vector3 root;

		public SerpentMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("bite", new MonsterClip(2.0f)
				.K("*", 0.5f, -5f, 0f, 0f, 0f, 0.05f, -0.45f).K("*", 0.92f, -8f, 0f, 0f, 0f, 0.08f, -0.75f).K("*", 1.08f, 3f, 0f, 0f, 0f, 0f, 0.35f).K("*", 1.45f, 0f, 0f, 0f, 0f, 0f, 0.15f)
				.K("jaw", 0.55f, 16f, 0f, 0f).K("jaw", 0.95f, 26f, 0f, 0f).K("jaw", 1.12f, 28f, 0f, 0f).K("jaw", 1.22f, -4f, 0f, 0f).K("jaw", 1.55f, -4f, 0f, 0f).K("head", 0.92f, -15f, 0f, 0f).K("head", 1.14f, 7f, 0f, 0f).K("head", 1.4f, 3f, 9f, 0f), 1.08f),
			new MonsterAct("whip", new MonsterClip(2.5f).K("jaw", 0.5f, 10f, 0f, 0f).K("jaw", 1.3f, 14f, 0f, 0f).K("jaw", 1.8f, 4f, 0f, 0f), 1.42f),
			new MonsterAct("coil", new MonsterClip(HoldEnds + 0.4f)
				.K("*", 0.6f, -8f, 0f, 0f, 0f, 0.12f, -0.45f).K("*", 1.1f, -12f, 0f, 0f, 0f, 0.18f, -0.75f).K("*", 1.35f, 0f, 0f, 0f)
				.K("jaw", 0.6f, 18f, 0f, 0f).K("jaw", 1.15f, 30f, 0f, 0f).K("jaw", 1.7f, 6f, 0f, 0f).K("jaw", 2.45f, 32f, 0f, 0f).K("jaw", 2.64f, -2f, 0f, 0f).K("jaw", 2.95f, 8f, 0f, 0f).K("jaw", 3.45f, 34f, 0f, 0f).K("jaw", 3.64f, -2f, 0f, 0f).K("jaw", 3.95f, 8f, 0f, 0f).K("jaw", 4.45f, 36f, 0f, 0f).K("jaw", 4.64f, -2f, 0f, 0f).K("head", 1.05f, -14f, 0f, 0f).K("head", 1.35f, 0f, 0f, 0f), 1.6f, 2.6f, 3.6f, 4.6f),
			new MonsterAct("letgo", new MonsterClip(1.3f).K("jaw", 0.15f, 30f, 0f, 0f).K("jaw", 0.6f, 12f, 0f, 0f).K("head", 0.12f, -14f, 16f, 0f).K("head", 0.4f, -4f, -10f, 0f), 0.05f)
		},
		new MonsterClip(0.45f).K("head", 0.1f, -14f, 20f, 0f).K("jaw", 0.1f, 22f, 0f, 0f).K("*", 0.12f, 0f, 0f, 10f, 0f, 0f, -0.2f),
		new MonsterClip(3.2f, true).K("*", 0.45f, -20f, 0f, 20f).K("*", 1.5f, 8f, 0f, 90f, 0f, -0.05f, 0f).K("*", 3.2f, 4f, 0f, 158f, 0f, -0.1f, 0f).K("jaw", 0.4f, 30f, 0f, 0f).K("jaw", 3f, 10f, 0f, 0f).K("head", 0.7f, -10f, 22f, 0f).K("head", 2.6f, 10f, 14f, 0f))
		{
			head = Rig.Find("head"); jaw = Rig.Find("jaw"); crown = Rig.Find("crown"); pL = Rig.Find("pL"); pR = Rig.Find("pR"); qL = Rig.Find("qL"); qR = Rig.Find("qR"); for (int i = 0; i < Joints; i++) j[i] = Rig.Find("b" + (i + 1));
			Settles = false;
		}

		public override void Moved(Vector3 by) { base.Moved(by); for (int i = 0; i < at.Length; i++) at[i] += by; }
		protected override void Begin() { begun = false; }
		public override bool LiesAlong => true;

		#region The ways its head goes

		/// <summary>Until when it holds on at most.</summary>
		public const float HoldEnds = 4.85f;

		static readonly Vector3[] winding = Wind(); static float windingLong;
		/// <summary>Round a player at (0, 0, 0): out to their right, once round them, up and over in front to look them in the face. Points a hand apart.</summary>
		static Vector3[] Wind()
		{
			var k = new List<Vector3> { new Vector3(0f, 0f, 0f), new Vector3(0.38f, -0.2f, -0.12f) };
			for (int i = 0; i <= 13; i++) { float a = (95f - i * 28f) * Mathf.Deg2Rad, r = 0.63f + 0.014f * i; k.Add(new Vector3(r * Mathf.Sin(a), -0.42f + 0.042f * i, r * Mathf.Cos(a))); }
			k.AddRange(new[] { new Vector3(1.05f, 0.24f, 0.62f), new Vector3(1.16f, 0.42f, 1.18f), new Vector3(1.05f, 0.64f, 1.78f), new Vector3(0.66f, 0.84f, 2.24f), new Vector3(0.14f, 0.94f, 2.30f), new Vector3(-0.14f, 0.92f, 1.96f), new Vector3(-0.10f, 0.86f, 1.62f) });
			var fine = new List<Vector3>();
			for (int i = 0; i < k.Count - 1; i++) for (int q = 0; q < 16; q++)
			{
				Vector3 a = k[i > 0 ? i - 1 : 0], b = k[i], c = k[i + 1], d = k[i + 2 < k.Count ? i + 2 : k.Count - 1]; float t = q / 16f, t2 = t * t, t3 = t2 * t;
				fine.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3));
			}
			fine.Add(k[k.Count - 1]); var even = new List<Vector3> { fine[0] }; float left = 0.1f;
			for (int i = 1; i < fine.Count; i++) { Vector3 a = fine[i - 1]; float far = (fine[i] - a).magnitude; while (far >= left) { a = a + (fine[i] - a) * (left / far); even.Add(a); far -= left; left = 0.1f; } left -= far; }
			windingLong = (even.Count - 1) * 0.1f; return even.ToArray();
		}
		static Vector3 On(float u) { float q = Mathf.Clamp(u * 10f, 0f, winding.Length - 1.001f); int i = (int)q; return Vector3.Lerp(winding[i], winding[i + 1], q - i); }

		/// <summary>How far round the ring its head is, in degrees: one lap to get up speed, then the lash.</summary>
		static float Round(float t) { return 330f * Mathf.Pow(Mathf.Clamp01((t - 0.12f) / 0.93f), 1.7f) + 390f * Smooth(0.92f, 2.2f, t); }

		/// <summary>A place on the ring, so far behind the head; flung: how far out its tail flies.</summary>
		static Vector3 OnRing(float head, float back, float flung)
		{
			const float still = 2.6f; float a = head * Mathf.Deg2Rad - Mathf.Min(back, still) / Ring, r = Ring;
			if (back > still) { float k = 0.52f * flung, b = back - still; r = Ring + k * b; a -= k < 0.01f ? b / Ring : (float)Math.Log(r / Ring) / k; }
			return new Vector3(r * Mathf.Sin(a - 1.5707963f), 0.10f * Mathf.Sin(back * 1.3f) * flung - 0.03f * back, r * Mathf.Cos(a - 1.5707963f));
		}

		#endregion

		protected override void Pose(float dt)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(3f, dt), live = Dead ? Mathf.Max(0f, 1f - DeadTime * 0.8f) : 1f;
			dive = Mathf.Lerp(dive, Mathf.Clamp(-v.y / Mathf.Max(0.8f, Speed) * 42f, -40f, 40f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-Turning * 0.16f, -24f, 24f), near);
			swim += dt * live * (0.20f + 0.24f * Mathf.Min(5f, Speed)); slow += dt * live * (0.13f + 0.07f * Mathf.Min(5f, Speed));

			// round a player; let go: from where its head is, on to where it swims
			bool holds = Act == 2 && !Dead && ActTime > 1.2f && ActTime < HoldEnds; coil = Mathf.MoveTowards(coil, holds ? 1f : 0f, dt * (holds ? 5f : 1.9f));
			if (holds) { coiled = Mathf.Min(windingLong, coiled + dt * Mathf.Lerp(6f, 12.5f, Smooth(1.2f, 1.6f, ActTime)) * Mathf.Clamp(0.12f + (windingLong - coiled) / 1.6f, 0.1f, 1f)); leave = 0f; } else if (coil <= 0f) coiled = 0f;
			// it isn't still while it holds: loosens, slides back a little and sways, then drives round, pulls tight and snaps
			grip = holds ? Smooth(windingLong - 1.6f, windingLong - 0.1f, coiled) : Mathf.MoveTowards(grip, 0f, dt * 2.5f); squeeze = 0f;
			if (Act == 2) foreach (float h in Acts[2].Hits) if (h > 2f) squeeze = Mathf.Max(squeeze, Smooth(h - 0.24f, h, ActTime) * (1f - Smooth(h + 0.12f, h + 0.62f, ActTime)));
			seat = coiled - 0.75f * grip * (1f - squeeze) * Smooth(1.9f, 2.35f, ActTime);
			whip = Mathf.MoveTowards(whip, Act == 1 && !Dead && ActTime < 2.02f ? 1f : 0f, dt * 4f);
			root = Vector3.zero; rootTurn = Quaternion.identity;
			if (coil > 0f && coiled > 0f)
			{
				root = On(seat); Vector3 way = On(seat + 0.12f) - On(seat - 0.12f); if (seat > windingLong - 0.15f) way = On(windingLong) - On(windingLong - 0.3f); way.y *= 0.8f; Quaternion turn = Quaternion.LookRotation(way.normalized, Vector3.up); float on = Smooth(0.35f, 1.1f, coiled), done = Mathf.Max(grip, Smooth(windingLong - 1.2f, windingLong, coiled));
				turn = Quaternion.Slerp(turn, Quaternion.LookRotation(new Vector3(0f, 0.35f, 0f) - root, Vector3.up), done * 0.85f); rootTurn = Quaternion.Slerp(Quaternion.identity, turn, on);
				Vector3 beside = rootTurn * Vector3.right, ahead = new Vector3(0f, 0.35f, 0f) - root; float sway = Wave(ActTime * 0.8f) * grip * (1f - squeeze); root += beside * (0.34f * sway) + Vector3.up * (0.14f * Wave(ActTime * 1.15f + 0.2f) * grip * (1f - squeeze)) + ahead.normalized * (0.42f * squeeze * grip); rootTurn = rootTurn * Quaternion.Euler(-9f * grip * (1f - squeeze) + 7f * squeeze * grip, -12f * sway, 14f * sway);
				if (holds) { leftAt = root; leftTurn = rootTurn; leave = 0f; }
			}
			if (!holds && leave < 1f)
			{
				leave = Mathf.Min(1f, leave + dt * 1.15f); float q = Smooth(0f, 1f, leave); root = Vector3.Lerp(leftAt, Vector3.zero, q);
				Vector3 f = leftTurn * Vector3.forward; float y = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, x = -(float)Math.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg; if (y > 0f && y > 90f) y -= 360f; rootTurn = Quaternion.Euler(x * (1f - q), y * (1f - q), 25f * Mathf.Sin(q * Mathf.PI));
			}
			if (whip > 0f)
			{
				float a = Round(ActTime), on = Smooth(0.05f, 0.4f, Act == 1 ? ActTime : 9f) * Smooth(0f, 1f, whip); if (Act != 1) a = 720f;
				root = Vector3.Lerp(root, OnRing(a, 0f, 0f), on) + Vector3.up * (Act == 1 && ActTime < 1.7f ? 0f : 0.6f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(Smooth(1.7f, 2.5f, Act == 1 ? ActTime : 2.5f)))); rootTurn = rootTurn * Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(0f, 0f, -26f * on * Smooth(0.2f, 0.8f, ActTime) * (1f - Smooth(1.7f, 2.2f, ActTime)));
			}

			float calm = 1f - Mathf.Max(coil, whip);
			Rig.BodyShift = root + new Vector3(0f, 0.05f * Wave(slow) * live * calm, 0f); Rig.BodyTurn = rootTurn * Quaternion.Euler(dive * calm, 5f * Wave(swim + 0.1f) * live * calm, bank * calm);
			Rig.Add(head, -0.35f * dive * calm, -4f * Wave(swim + 0.1f) * live * calm, 0f); if (!Dead && calm > 0.6f) Look(gaze, dt, 34f, 24f, Rig.Bind[head], head);
			Rig.Add(jaw, -20f + 3f * Wave(Time * 0.31f) * live, 0f, 0f);
			// its crown lies back while it swims and stands up at a player
			rise = Mathf.Lerp(rise, Dead ? 0f : Act >= 0 ? 1f : HasTarget ? 0.55f : 0f, Near(5f, dt)); Rig.Add(crown, 24f - 46f * rise + 3f * Wave(slow * 1.7f) * live, 0f, 0f);
			float go = Mathf.Clamp01(Speed / 3f), f0 = (13f * Wave(slow * 1.3f) - 4f) * live, tuck = 34f * go; Rig.Add(pL, 0f, tuck, f0); Rig.Add(pR, 0f, -tuck, -f0); float f1 = 14f * Wave(slow * 1.3f - 0.3f) * live; Rig.Add(qL, 0f, tuck * 0.7f, f1); Rig.Add(qR, 0f, -tuck * 0.7f, -f1);
		}

		/// <summary>Where joint i + 1 belongs in the ring or round the player, and how much of it.</summary>
		float Shape(int i, out Vector3 to, out Vector3 up)
		{
			float back = 0.25f + Long * i; to = Vector3.zero; up = Vector3.up;
			if (coil > 0f && coiled > 0f)
			{
				float u = seat - back; to = On(u); Vector3 off = to; off.y = 0f;
				if (to.z < 0.72f) to += off * grip * (0.20f * (1f - squeeze) - 0.18f * squeeze); to.y += 0.10f * grip * Wave(ActTime * 0.9f - back * 0.30f);
				up = (Vector3.up + off.normalized * 0.45f * Mathf.Clamp01(1.2f - to.z)).normalized; return Smooth(0f, 1f, coil) * Smooth(0.45f, 1.1f, u);
			}
			if (whip > 0f)
			{
				float t = Act == 1 ? ActTime : 9f, flung = Smooth(0.95f, 1.35f, t) * (1f - 0.7f * Smooth(1.75f, 2.3f, t)); to = OnRing(Act == 1 ? Round(ActTime) : 720f, back, flung);
				// (on the ring once its head has been there)
				float laps = Round(t) * Mathf.Deg2Rad * Ring; return Smooth(0f, 1f, whip) * Smooth(back - 0.5f, back + 0.5f, laps);
			}
			return 0f;
		}

		/// <summary>A piece's direction, turned up as far as its end needs to stay over the ground.</summary>
		Vector3 Over(Vector3 from, Vector3 way, float ground)
		{
			float least = (ground - At.y) / Scale + 0.36f, y = from.y + way.y * Long; return y >= least ? way : (way + Vector3.up * ((least - y) / Long)).normalized;
		}

		protected override void Trunk(float dt)
		{
			Quaternion body = Rig.R[head] * Quaternion.Inverse(Rig.Turn[head]); Vector3 last = body * Vector3.back, up = body * Vector3.up; float lie = Dead ? DeadTime : 0f, roll = Dead ? 150f : 0f;
			float wide = Dead ? 0.62f : Mathf.Lerp(0.42f, 0.60f, Mathf.Clamp01(Speed / 2f)), high = Dead ? 0.05f : 0.15f, drawn = Act == 0 ? Smooth(0.1f, 0.9f, ActTime) * (1f - Smooth(0.95f, 1.15f, ActTime)) : Act == 2 ? Smooth(0.1f, 1.1f, ActTime) * (1f - Smooth(1.15f, 1.35f, ActTime)) : 0f; Vector3 rope = last; turn++;
			for (int i = 0; i < Joints; i++)
			{
				int q = j[i]; Rig.Place(q); Vector3 from = Rig.P[q];
				if (!begun) at[i + 1] = ToWorld(from + rope * Long);
				// (every fourth joint a frame looks what is under it)
				if (Under == null || Dead) under[i] = -9999f; else if (!begun || (turn + i) % 4 == 0) under[i] = Under(at[i + 1]);
				// where its front went, straightening slowly
				if (Dead) { float sink = 0.42f * dt * Scale, floor = GroundAt(at[i + 1]) + 0.20f * Scale; at[i + 1].y = Mathf.Max(Mathf.Min(at[i + 1].y, floor), at[i + 1].y - sink); if (at[i + 1].y < floor) at[i + 1].y = Mathf.MoveTowards(at[i + 1].y, floor, sink * 2f); }
				Vector3 p = ToOwn(at[i + 1]); p = Vector3.Lerp(p, from + rope * Long, Near(Dead ? 0f : Speed > 0.15f ? 0.35f : 0.6f, dt)); Vector3 dir = p - from; dir = dir.sqrMagnitude < 1e-6f ? rope : dir.normalized;
				float a = Vector3.Angle(rope, dir); if (a > 26f) dir = Vector3.Slerp(rope, dir, 26f / a).normalized;
				// the wave that runs down it, wider towards the tail; drawn back in bends before it strikes
				Vector3 side = Vector3.Cross(Vector3.up, dir); side = side.sqrMagnitude < 0.01f ? Vector3.right : side.normalized; Vector3 over = Vector3.Cross(dir, side);
				float w = Shape(i, out Vector3 to, out Vector3 want), k = i / (float)(Joints - 1), grow = 0.45f + 0.75f * k;
				Vector3 shown = dir + (side * (wide * grow * Wave(swim - (i + 1) * 0.112f) + drawn * 0.85f * (1f - k) * Mathf.Cos(i * 1.05f)) + over * (high * Wave(slow - (i + 1) * 0.08f))) * (1f - w); shown = shown.normalized;
				if (w > 0f) { Vector3 d = to - from; if (d.sqrMagnitude > 1e-5f) shown = Vector3.Slerp(shown, d.normalized, w); }
				// never through the sand: a rise between its head and its tail lifts what lies over it
				if (under[i] > -9000f && w < 0.5f) { dir = Over(from, dir, under[i]); shown = Over(from, shown, under[i]); }
				a = Vector3.Angle(last, shown); if (a > 36f) shown = Vector3.Slerp(last, shown, 36f / a).normalized;
				at[i + 1] = ToWorld(from + Vector3.Slerp(dir, shown, w).normalized * Long); rope = Vector3.Slerp(dir, shown, w).normalized;
				// its back stays up (dead: it rolls over, from the head to the tail)
				up = Quaternion.FromToRotation(last, shown) * up; if (Dead) want = Quaternion.AngleAxis(-roll * Smooth(0.3f + 0.06f * i, 2.2f + 0.06f * i, lie), -shown) * Vector3.up; Vector3 flat = want - shown * Vector3.Dot(want, shown); float sure = flat.sqrMagnitude; if (sure > 0.03f) up = Vector3.Slerp(up, flat.normalized, 0.55f * Mathf.Clamp01(sure * 1.6f)); up = (up - shown * Vector3.Dot(up, shown)).normalized;
				Rig.Hold(q, Quaternion.LookRotation(-shown, up)); last = shown;
			}
			begun = true;
		}
	}
}
