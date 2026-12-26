using System;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>Cave crawler: a wave of legs under a body that follows its head; lifts its front and strikes.</summary>
	public sealed class CrawlerMoves : MonsterMoves
	{
		readonly int[] front; readonly int head, jawL, jawR, fl, fr; readonly Gaze gaze = new Gaze(); readonly Following back; readonly MonsterLeg[,] legs = new MonsterLeg[8, 2];
		public CrawlerMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("lunge", new MonsterClip(1.9f)
				.K("s2", 0.6f, -24f, 0f, 0f).K("s2", 0.9f, -26f, 0f, 0f).K("s2", 1.05f, 3f, 0f, 0f).K("s2", 1.3f, 2f, 0f, 0f).K("s1", 0.6f, -26f, 0f, 0f).K("s1", 0.9f, -30f, 0f, 0f).K("s1", 1.05f, 2f, 0f, 0f).K("s1", 1.3f, 2f, 0f, 0f).K("s0", 0.6f, -10f, 0f, 0f).K("s0", 0.9f, -12f, 0f, 0f).K("s0", 1.05f, 0f, 0f, 0f)
				.K("head", 0.6f, 44f, 0f, 0f).K("head", 0.9f, 52f, 0f, 0f).K("head", 1.05f, -4f, 0f, 0f).K("jaw?", 0.6f, 0f, 22f, 0f).K("jaw?", 0.95f, 0f, 34f, 0f).K("jaw?", 1.08f, 0f, -14f, 0f).K("jaw?", 1.35f, 0f, -12f, 0f)
				.K("*", 0.85f, 0f, 0f, 0f, 0f, 0f, -0.24f).K("*", 1.05f, 0f, 0f, 0f, 0f, 0.02f, 0.40f).K("*", 1.3f, 0f, 0f, 0f, 0f, 0f, 0.34f), 1.05f),
			new MonsterAct("snap", new MonsterClip(1.25f)
				.K("s1", 0.49f, -8f, 0f, 0f).K("s1", 0.72f, 3f, 0f, 0f).K("head", 0.49f, -8f, 0f, 0f).K("head", 0.74f, 8f, 0f, 0f).K("jaw?", 0.42f, 0f, 32f, 0f).K("jaw?", 0.64f, 0f, 34f, 0f).K("jaw?", 0.75f, 0f, -14f, 0f).K("jaw?", 0.92f, 0f, -12f, 0f)
				.K("*", 0.53f, 0f, 0f, 0f, 0f, 0f, -0.10f).K("*", 0.74f, 0f, 0f, 0f, 0f, 0f, 0.22f), 0.74f)
		},
		new MonsterClip(0.45f).K("s1", 0.1f, -12f, 16f, 0f).K("s2", 0.1f, 0f, -14f, 0f).K("head", 0.1f, -10f, 20f, 0f),
		new MonsterClip(1.8f, true).K("s2", 0.4f, -26f, 10f, 0f).K("s1", 0.4f, -30f, 20f, 0f).K("s2", 0.95f, 2f, 18f, 0f).K("s1", 0.95f, 4f, 30f, 0f).K("s0", 1.0f, 0f, 30f, 0f).K("head", 0.5f, 30f, 0f, 0f).K("head", 1.05f, 6f, 26f, 0f).K("jaw?", 0.4f, 0f, 30f, 0f).K("jaw?", 1.4f, 0f, 14f, 0f).K("*", 0.95f, 0f, 0f, 0f, 0f, -0.16f, 0f).K("*", 1.8f, 0f, 0f, 0f, 0f, -0.17f, 0f))
		{
			front = new[] { Rig.Find("s2"), Rig.Find("s1"), Rig.Find("s0") }; head = Rig.Find("head"); jawL = Rig.Find("jawL"); jawR = Rig.Find("jawR"); fl = Rig.Find("flL"); fr = Rig.Find("flR");
			for (int i = 1; i < 9; i++) for (int k = 0; k < 2; k++) { string n = "g" + i + (k == 0 ? "L" : "R"); MonsterLeg l = Leg(n + "1", n + "2", null, i * 0.14f + k * 0.5f, (i + k) % 2, 0.10f); l.Carry = Rig.Parent[l.Hip]; legs[i - 1, k] = l; }
			back = new Following(Rig, new Vector3(0f, 0.36f, Rig.Bind[Rig.Find("s9")].z - 0.24f), "s4", "s5", "s6", "s7", "s8", "s9"); StrideLength = 0.42f; StrideMost = 1.3f; SinkMost = 0.04f; StepSlack = 0.08f; SwingPart = 0.40f; TiltPart = 0f; TurnReach = 0.5f; Guard("s1", "head"); Settles = false;
		}
		public override void Moved(Vector3 by) { base.Moved(by); back.Moved(by); }
		protected override void Pose(float dt)
		{
			// every joint of the front lies along the ground under it, like the back does (Following)
			Vector3 at = Rig.Bind[front[0]]; at.y = 0f; float tilt = 0f; Vector3 root = Rig.Bind[Rig.Parent[front[0]]]; root.y = 0f; float g0 = High(root), g1 = High(at); near = Near(14f, dt); lie[0] = Mathf.Lerp(lie[0], Mathf.Atan2(g1 - g0, at.z - root.z) * Mathf.Rad2Deg, near); high = Mathf.Lerp(high, g0, near);
			Rig.BodyShift = new Vector3(0f, high, 0f); Rig.Add(Rig.Parent[front[0]], -lie[0], 0f, 0f); tilt = lie[0]; float yaw = 0f; Vector3 p = at;
			for (int i = 0; i < 3; i++) { Vector3 next = i < 2 ? Rig.Bind[front[i + 1]] : Rig.Bind[head]; float len = next.z - Rig.Bind[front[i]].z; yaw += gaze.Yaw / 4f; Vector3 q = p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, len); lie[i + 1] = Mathf.Lerp(lie[i + 1], Mathf.Atan2(High(q) - High(p), len) * Mathf.Rad2Deg, near); Rig.Add(front[i], tilt - lie[i + 1], 0f, 0f); tilt = lie[i + 1]; p = q; }
			float go = Mathf.Clamp01(Speed / 1.5f), t = Time * (0.5f + 1.2f * go); Look(gaze, dt, 60f, 20f, Rig.Bind[head], front[0], front[1], front[2], head);
			for (int i = 0; i < 3; i++) Rig.Add(front[i], 0f, 5f * (0.4f + go) * Wave(t - i * 0.13f), 0f); Rig.Add(head, 3f * Wave(Time * 0.4f), 4f * Wave(Time * 0.31f), 0f);
			float m = 5f + 6f * Wave(Time * 1.1f); Rig.Add(jawL, 0f, m, 0f); Rig.Add(jawR, 0f, -m, 0f); Rig.Add(fl, 12f * Wave(Time * 0.9f), 9f * Wave(Time * 0.7f), 0f); Rig.Add(fr, 12f * Wave(Time * 0.83f + 0.4f), 9f * Wave(Time * 0.77f + 0.2f), 0f);
						for (int i = 0; i < 2; i++) for (int k = 0; k < 2; k++) legs[i, k].Free = Act == 0 ? Smooth(0.15f, 0.5f, ActTime) * (1f - Smooth(0.92f, 1.04f, ActTime)) : 0f;
		}
		float near, high; readonly float[] lie = new float[4]; float High(Vector3 own) => Mathf.Clamp((GroundAt(ToWorld(own)) - At.y) / Scale, -1f, 1f);
		protected override void Trunk(float dt) { float go = Mathf.Clamp01(Speed / 1.5f); back.Follow(this, dt, 0.36f + (Dead ? -0.17f * Smooth(0.4f, 1f, DeadTime) : 0f), Dead ? (Func<int, Vector3>)null : i => new Vector3(0.018f * (0.3f + go) * Wave(Time * (0.5f + 1.2f * go) - (i + 3) * 0.13f), 0f, 0f)); }
	}

	/// <summary>Dusk moth: hangs in the air on slow wings; beats its dust loose, or folds its wings and drops at someone.</summary>
	public sealed class MothMoves : MonsterMoves
	{
		readonly int body, head, a1, a2, w1L, w1R, w2L, w2R, hL, hR, fL, fR; readonly Gaze gaze = new Gaze(); float beat, pitch, bank, rise;
		public MothMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("dust", new MonsterClip(2.4f)
				.K("body", 0.8f, -34f, 0f, 0f, 0f, 0.35f, -0.25f).K("body", 1.1f, -38f, 0f, 0f, 0f, 0.38f, -0.28f).K("body", 1.28f, 4f, 0f, 0f, 0f, 0.05f, 0.05f).K("ab1", 0.9f, 22f, 0f, 0f).K("ab1", 1.28f, -12f, 0f, 0f), 1.24f),
			new MonsterAct("swoop", new MonsterClip(2.3f)
				.K("body", 0.7f, -30f, 0f, 0f, 0f, 0.55f, -0.40f).K("body", 0.9f, -20f, 0f, 0f, 0f, 0.60f, -0.40f).K("body", 1.15f, 34f, 0f, 0f, 0f, -0.55f, 0.1f).K("body", 1.45f, -6f, 0f, 0f, 0f, -0.75f, 0.2f).K("body", 1.8f, -24f, 0f, 0f, 0f, -0.1f, 0f)
				.K("ab1", 0.9f, 14f, 0f, 0f).K("ab1", 1.2f, -14f, 0f, 0f), 1.3f)
		},
		new MonsterClip(0.5f).K("body", 0.1f, -16f, 12f, 10f, 0f, -0.10f, -0.22f),
		new MonsterClip(2.0f, true).K("body", 0.35f, -30f, 30f, 20f, 0f, 0.05f, 0f).K("body", 0.8f, 10f, 150f, -26f, 0f, -0.75f, 0f).K("body", 1.15f, 4f, 215f, -6f, 0f, -1.42f, 0f).K("body", 1.35f, 0f, 220f, 4f, 0f, -1.36f, 0f).K("body", 1.6f, 0f, 222f, 5f, 0f, -1.44f, 0f).K("body", 2.0f, 0f, 222f, 5f, 0f, -1.44f, 0f).K("ab1", 1.6f, -14f, 0f, 0f).K("head", 1.6f, 14f, 10f, 0f)
			.K("g0?", 1.4f, 0f, 0f, 46f).K("g1?", 1.4f, 0f, 0f, 52f).K("g2?", 1.4f, 0f, 0f, 48f))
		{
			body = Rig.Find("body"); head = Rig.Find("head"); a1 = Rig.Find("ab1"); a2 = Rig.Find("ab2"); w1L = Rig.Find("wL1"); w1R = Rig.Find("wR1"); w2L = Rig.Find("wL2"); w2R = Rig.Find("wR2"); hL = Rig.Find("hL1"); hR = Rig.Find("hR1"); fL = Rig.Find("fL"); fR = Rig.Find("fR");
		}
		protected override void Pose(float dt)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(4f, dt), rate = 1.9f + 0.5f * Mathf.Clamp01(Speed / 3f), wide = 42f, mid = 8f, back = 0f, stop = 0f;
			pitch = Mathf.Lerp(pitch, Mathf.Clamp(v.z * 6f, -14f, 22f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-v.x * 6f - Turning * 0.10f, -26f, 26f), near); rise = Mathf.Lerp(rise, Mathf.Clamp((GroundAt(At) - At.y) / Scale, -1.5f, 1.5f), Near(3f, dt));
			if (Act == 0) { float a = Smooth(0.2f, 0.7f, ActTime) * (1f - Smooth(1.12f, 1.24f, ActTime)); rate = Mathf.Lerp(rate, 9f, a); wide = Mathf.Lerp(wide, 9f, a); mid = Mathf.Lerp(mid, 58f, a); float z = Smooth(1.12f, 1.26f, ActTime) * (1f - Smooth(1.4f, 2.0f, ActTime)); mid = Mathf.Lerp(mid, -34f, z); wide = Mathf.Lerp(wide, 4f, z); }
			if (Act == 1) { float a = Smooth(0.85f, 1.05f, ActTime) * (1f - Smooth(1.45f, 1.75f, ActTime)); back = 48f * a; mid = Mathf.Lerp(mid, 20f, a); wide = Mathf.Lerp(wide, 5f, a); }
			if (Dead) { stop = Smooth(0.2f, 1.1f, DeadTime); wide *= 1f - stop; mid = Mathf.Lerp(mid, 46f * (1f - Smooth(1.0f, 1.5f, DeadTime)) - 6f * Smooth(1.0f, 1.5f, DeadTime), stop); }
			beat += rate * dt; float w = Wave(beat), lag = Wave(beat - 0.13f), hind = Wave(beat - 0.09f), z1 = mid + wide * w, z2 = wide * 0.55f * lag, z3 = mid * 0.7f + wide * 0.85f * hind;
			Rig.BodyShift = new Vector3(0f, rise + (Dead ? 0f : -0.07f * w * wide / 42f + 0.10f * Wave(Time * 0.21f)), 0f); Rig.Add(body, pitch, 0f, bank);
			Rig.Turn[w1L] = Quaternion.Euler(-10f * lag, back, z1); Rig.Turn[w1R] = Quaternion.Euler(-10f * lag, -back, -z1); Rig.Turn[w2L] = Quaternion.Euler(0f, back * 0.3f, z2); Rig.Turn[w2R] = Quaternion.Euler(0f, -back * 0.3f, -z2);
			Rig.Turn[hL] = Quaternion.Euler(-6f * lag, back * 0.5f, z3); Rig.Turn[hR] = Quaternion.Euler(-6f * lag, -back * 0.5f, -z3);
			if (!Dead) { Look(gaze, dt, 40f, 35f, Rig.Bind[head], head); Rig.Add(a1, 8f - pitch * 0.5f + 4f * lag, 0f, 0f); Rig.Add(a2, 8f + 5f * Wave(beat - 0.25f), 0f, 0f); }
			Rig.Add(fL, 6f * lag, 0f, 5f * Wave(Time * 0.6f)); Rig.Add(fR, 6f * lag, 0f, -5f * Wave(Time * 0.55f + 0.2f));
			for (int i = 0; i < 3; i++) { Rig.Add(Rig.Find("g" + i + "L"), pitch * 0.8f + 3f * lag, 0f, 4f * Wave(Time * 0.5f + i * 0.2f)); Rig.Add(Rig.Find("g" + i + "R"), pitch * 0.8f + 3f * lag, 0f, -4f * Wave(Time * 0.47f + i * 0.25f)); }
			Glow = Act == 0 ? 1f + 1.2f * Smooth(0.2f, 0.9f, ActTime) * (1f - Smooth(1.3f, 2f, ActTime)) : 1f;
		}
	}

	/// <summary>Straw man: stands with spread arms until it wakes; walks in jerks, and not at all while someone looks at it (Frozen).</summary>
	public sealed class StrawManMoves : MonsterMoves
	{
		readonly int hips, spine, chest, head, a1L, a1R, a2L, a2R, tL, tR; readonly Gaze gaze = new Gaze(); float up, sway; bool begun; readonly MonsterLeg left;
		public StrawManMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("swipe", new MonsterClip(1.6f)
				.K("aR1", 0.5f, -96f, -34f, 0f).K("aR1", 0.72f, -108f, -44f, 0f).K("aR1", 0.90f, -58f, 62f, 0f).K("aR1", 1.12f, -40f, 66f, 0f).K("aR2", 0.6f, -52f, 0f, 0f).K("aR2", 0.90f, -4f, 0f, 0f).K("aR2", 1.12f, -10f, 0f, 0f).K("aR3", 0.6f, -20f, 0f, 0f).K("aR3", 0.9f, 24f, 0f, 0f)
				.K("chest", 0.65f, -6f, -26f, 0f).K("chest", 0.90f, 14f, 28f, 0f).K("chest", 1.12f, 12f, 26f, 0f).K("spine", 0.65f, 0f, -12f, 0f).K("spine", 0.90f, 4f, 14f, 0f).K("aL1", 0.7f, -30f, 30f, 10f).K("aL1", 0.95f, 24f, 20f, 0f).K("head", 0.7f, 0f, 24f, 14f).K("head", 0.95f, 0f, -20f, -10f)
				.K("*", 0.65f, 0f, 0f, 0f, 0f, -0.03f, -0.10f).K("*", 0.90f, 0f, 0f, 0f, 0f, -0.07f, 0.16f), 0.86f),
			new MonsterAct("reap", new MonsterClip(2.4f)
				.K("aR1", 0.6f, -20f, -10f, -62f).K("aR1", 1.7f, -14f, 0f, -66f).K("aL1", 0.6f, -20f, 10f, 62f).K("aL1", 1.7f, -14f, 0f, 66f).K("aR2", 0.7f, 26f, 0f, 0f).K("aR2", 1.7f, 26f, 0f, 0f).K("a?3", 0.7f, 10f, 0f, 0f).K("spine", 0.7f, 0f, -34f, 0f).K("spine", 0.95f, 6f, -30f, 0f).K("spine", 1.6f, 6f, 24f, 0f)
				.K("hips", 0.85f, 0f, -30f, 0f).K("hips", 1.0f, 0f, 0f, 0f).K("hips", 1.6f, 0f, 700f, 0f).K("hips", 1.85f, 0f, 720f, 0f).K("hips", 2.4f, 0f, 720f, 0f).K("head", 0.8f, 10f, 0f, 12f).K("t?", 1.0f, -10f, 0f, 10f).K("t?", 1.6f, -34f, 0f, 24f), 1.1f, 1.35f, 1.55f)
		},
		new MonsterClip(0.5f).K("chest", 0.1f, -16f, 14f, 0f).K("head", 0.12f, -22f, -16f, 12f).K("a?1", 0.12f, -18f, 14f, 10f),
		new MonsterClip(1.9f, true).K("chest", 0.35f, -18f, 0f, 0f).K("head", 0.4f, -30f, 0f, 16f).K("a?1", 0.4f, -50f, 20f, 40f).K("hips", 0.5f, 0f, 0f, 0f, 0f, -0.10f, 0f).K("hips", 1.0f, 26f, 0f, 0f, 0f, -0.66f, 0.05f).K("hips", 1.45f, 78f, 0f, 6f, 0f, -0.84f, 0.12f).K("hips", 1.9f, 80f, 0f, 6f, 0f, -0.86f, 0.12f)
			.K("chest", 1.0f, 26f, 0f, 0f).K("chest", 1.5f, 8f, 0f, 4f).K("a?1", 1.45f, -82f, 34f, 26f).K("head", 1.1f, 24f, 0f, 0f).K("head", 1.5f, -8f, 34f, 0f).K("l?1", 1.0f, -20f, 0f, 0f).K("l?1", 1.5f, 6f, 0f, 6f).K("l?2", 1.0f, 60f, 0f, 0f).K("l?2", 1.5f, 6f, 0f, 0f).K("l?3", 1.5f, 40f, 0f, 0f))
		{
			hips = Rig.Find("hips"); spine = Rig.Find("spine"); chest = Rig.Find("chest"); head = Rig.Find("head"); a1L = Rig.Find("aL1"); a1R = Rig.Find("aR1"); a2L = Rig.Find("aL2"); a2R = Rig.Find("aR2"); tL = Rig.Find("tL"); tR = Rig.Find("tR");
			Guard("aR1", "aR2"); Guard("aL1", "aL2"); left = Leg("lL1", "lL2", "lL3", 0f, 0, 0.16f); Leg("lR1", "lR2", "lR3", 0.5f, 1, 0.16f); StrideLength = 1.15f; StepSlack = 0.12f; TiltPart = 0.1f; TurnReach = 0.3f;
		}
		protected override void Pose(float dt)
		{
			if (!begun) { begun = true; up = Awake ? 1f : 0f; } up = Mathf.MoveTowards(up, Awake || Dead ? 1f : 0f, dt / 0.6f); float o = up * up * (3f - 2f * up), low = 1f - o, go = Mathf.Clamp01(Speed / 1.3f) * o;
			float step = 0f; foreach (MonsterLeg l in Legs) if (l.Up) step = (l == left ? 1f : -1f) * Mathf.Sin(l.Air * Mathf.PI); sway = Mathf.Lerp(sway, step, Near(12f, dt)); float t = Mathf.Floor(Time * 5f) / 5f, twitch = Mathf.Exp(-Mathf.Repeat(Time, 2.3f) * 9f) * o;
			Rig.Shift[hips] += new Vector3(-0.03f * sway * go, -0.05f * o - 0.03f * go * (1f - Mathf.Abs(sway)), 0f); Rig.Add(hips, 5f * go, 5f * sway * go, 3f * sway * go); Rig.Add(spine, 5f * o + 5f * go, -4f * sway * go, 0f); Rig.Add(chest, 5f * o, -8f * sway * go, -4f * sway * go + 1.5f * Wave(Time * 0.19f));
			if (up > 0.5f) Look(gaze, dt, 60f, 25f, Rig.Bind[head], head); Rig.Add(head, 30f * low - 6f * o, 10f * twitch, 14f * low + 7f * o * Wave(t * 0.17f) + 16f * twitch);
			Rig.Add(a1L, -14f * o - 26f * sway * go, 0f, 40f * low); Rig.Add(a1R, -14f * o + 22f * sway * go, 0f, -40f * low); Rig.Add(a2L, -26f * o, 0f, 22f * low); Rig.Add(a2R, -30f * o, 0f, -22f * low); // (its arms hang along a pole that isn't there)
			Glow = 0.1f + 0.9f * o + twitch; if (Dead) { LegWeight = 1f - Smooth(0.45f, 0.9f, DeadTime); Glow = Mathf.Max(0f, 1f - DeadTime); }
		}
	}
}
