using System;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>Warhorse: trots after you, rears and strikes with its front hoofs, or leaps to where you stand.</summary>
	public sealed class WarhorseMoves : MonsterMoves
	{
		readonly int hips, chest, neck1, neck2, head, jaw, earL, earR, mane1, mane2; readonly Gaze gaze = new Gaze(); readonly Hanging tail; readonly MonsterLeg fl, fr; float trot;
		public WarhorseMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("leap", new MonsterClip(2.0f)
				.K("*", 0.36f, 3f, 0f, 0f, 0f, -0.13f, -0.12f).K("*", 0.56f, 1f, 0f, 0f, 0f, -0.16f, -0.16f).K("*", 0.72f, -17f, 0f, 0f, 0f, 0.42f, 0f).K("*", 0.92f, -4f, 0f, 0f, 0f, 0.92f, 0f).K("*", 1.1f, 12f, 0f, 0f, 0f, 0.42f, 0f).K("*", 1.20f, 5f, 0f, 0f, 0f, -0.05f, 0f).K("*", 1.32f, 3f, 0f, 0f, 0f, -0.11f, 0f).K("*", 1.55f, 0f, 0f, 0f, 0f, -0.02f, 0f)
				.K("neck1", 0.5f, 14f, 0f, 0f).K("neck1", 0.78f, -8f, 0f, 0f).K("neck1", 1.22f, 16f, 0f, 0f).K("neck2", 0.5f, 8f, 0f, 0f).K("neck2", 0.85f, -6f, 0f, 0f).K("head", 0.5f, 8f, 0f, 0f).K("head", 0.85f, -12f, 0f, 0f).K("head", 1.25f, 6f, 0f, 0f).K("jaw", 0.55f, 4f, 0f, 0f).K("jaw", 0.8f, 20f, 0f, 0f).K("jaw", 1.2f, 4f, 0f, 0f)
				.K("f?1", 0.58f, 0f, 0f, 0f).K("f?1", 0.76f, -46f, 0f, 0f).K("f?1", 0.95f, -52f, 0f, 0f).K("f?1", 1.12f, -22f, 0f, 0f).K("f?1", 1.24f, 0f, 0f, 0f).K("f?2", 0.58f, 0f, 0f, 0f).K("f?2", 0.76f, 96f, 0f, 0f).K("f?2", 0.95f, 72f, 0f, 0f).K("f?2", 1.12f, 6f, 0f, 0f).K("f?2", 1.24f, 0f, 0f, 0f)
				.K("b?1", 0.58f, 0f, 0f, 0f).K("b?1", 0.76f, 34f, 0f, 0f).K("b?1", 0.95f, 20f, 0f, 0f).K("b?1", 1.14f, -22f, 0f, 0f).K("b?1", 1.26f, 0f, 0f, 0f).K("b?2", 0.58f, 0f, 0f, 0f).K("b?2", 0.76f, 14f, 0f, 0f).K("b?2", 0.95f, 34f, 0f, 0f).K("b?2", 1.14f, 8f, 0f, 0f).K("b?2", 1.26f, 0f, 0f, 0f), 1.22f),
			new MonsterAct("hoofs", new MonsterClip(1.75f)
				.K("hips", 0.24f, 4f, 0f, 0f, 0f, -0.05f, -0.03f).K("hips", 0.60f, -40f, 0f, 0f, 0f, -0.05f, 0.05f).K("hips", 0.78f, -43f, 0f, 0f, 0f, -0.03f, 0.08f).K("hips", 0.92f, 5f, 0f, 0f, 0f, -0.10f, 0.34f).K("hips", 1.15f, 3f, 0f, 0f, 0f, -0.05f, 0.28f)
				.K("neck1", 0.6f, 12f, 0f, 0f).K("neck1", 0.78f, 8f, 0f, 0f).K("neck1", 0.92f, 20f, 0f, 0f).K("neck1", 1.15f, 12f, 0f, 0f).K("head", 0.6f, 26f, 0f, 0f).K("head", 0.92f, 6f, 0f, 0f).K("jaw", 0.45f, 22f, 0f, 0f).K("jaw", 0.8f, 24f, 0f, 0f).K("jaw", 0.95f, 2f, 0f, 0f)
				.K("fL1", 0.24f, 0f, 0f, 0f).K("fL1", 0.58f, -58f, 0f, 0f).K("fL1", 0.78f, -84f, 0f, 0f).K("fL1", 0.92f, -4f, 0f, 0f).K("fR1", 0.24f, 0f, 0f, 0f).K("fR1", 0.52f, -76f, 0f, 0f).K("fR1", 0.70f, -48f, 0f, 0f).K("fR1", 0.82f, -76f, 0f, 0f).K("fR1", 0.94f, -4f, 0f, 0f)
				.K("fL2", 0.24f, 0f, 0f, 0f).K("fL2", 0.55f, 100f, 0f, 0f).K("fL2", 0.80f, 28f, 0f, 0f).K("fL2", 0.92f, 0f, 0f, 0f).K("fR2", 0.24f, 0f, 0f, 0f).K("fR2", 0.52f, 46f, 0f, 0f).K("fR2", 0.70f, 104f, 0f, 0f).K("fR2", 0.84f, 34f, 0f, 0f).K("fR2", 0.94f, 0f, 0f, 0f), 0.90f)
		},
		new MonsterClip(0.55f).K("*", 0.1f, -4f, 0f, 4f, 0f, -0.04f, -0.08f).K("neck1", 0.12f, -16f, 12f, 0f).K("head", 0.12f, -8f, 14f, 0f).K("jaw", 0.1f, 24f, 0f, 0f).K("ear?", 0.1f, -40f, 0f, 0f),
		new MonsterClip(2.2f, true).K("*", 0.35f, -10f, 0f, -4f, 0f, 0.04f, 0f).K("*", 0.8f, 8f, 0f, 10f, 0f, -0.35f, 0f).K("*", 1.4f, 0f, 0f, 84f, 0.62f, 0.26f, 0f).K("*", 1.55f, 0f, 0f, 80f, 0.62f, 0.30f, 0f).K("*", 2.2f, 0f, 0f, 85f, 0.62f, 0.26f, 0f)
			.K("neck1", 0.4f, -22f, 0f, 0f).K("neck1", 1.4f, 24f, 0f, 6f).K("neck1", 1.6f, 30f, 0f, 8f).K("neck2", 1.5f, 14f, 0f, 4f).K("head", 0.4f, -14f, 0f, 0f).K("head", 1.5f, 4f, 0f, 0f).K("jaw", 0.4f, 24f, 0f, 0f).K("jaw", 2.2f, 10f, 0f, 0f)
			.K("f?1", 1.4f, -26f, 0f, 0f).K("f?2", 0.8f, 40f, 0f, 0f).K("f?2", 1.5f, 34f, 0f, 0f).K("b?1", 1.5f, 12f, 0f, 0f).K("fL1", 1.5f, -14f, 0f, -10f).K("bL1", 1.5f, 8f, 0f, -8f))
		{
			hips = Rig.Find("hips"); chest = Rig.Find("chest"); neck1 = Rig.Find("neck1"); neck2 = Rig.Find("neck2"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); earL = Rig.Find("earL"); earR = Rig.Find("earR"); mane1 = Rig.Find("mane1"); mane2 = Rig.Find("mane2");
			Leg("bL1", "bL2", "bL3", 0f, 0, 0.17f); fr = Leg("fR1", "fR2", "fR3", 0.04f, 0, 0.20f); Leg("bR1", "bR2", "bR3", 0.5f, 1, 0.17f); fl = Leg("fL1", "fL2", "fL3", 0.54f, 1, 0.20f);
			StrideLength = 1.35f; StepSlack = 0.14f; Guard("neck1", "head"); tail = Tail(40f, 3.5f, 42f, "tail1", "tail2", "tail3");
		}
		public override void Moved(Vector3 by) { base.Moved(by); tail.Moved(by); }
		protected override void Pose(float dt)
		{
			float b = Wave(Time * 0.24f), go = Mathf.Clamp01(Speed / 2f); trot += dt * (0.4f + Speed * 0.55f); float beat = Wave(trot * 2f);
			Rig.BodyShift += new Vector3(0f, 0.008f * b + 0.035f * go * beat, 0f); Rig.Add(hips, 1.2f * go * Wave(trot * 2f + 0.2f), 0f, 1.8f * go * Wave(trot)); Rig.Add(chest, 0.5f * b, 1.5f * go * Wave(trot), 0f);
			Look(gaze, dt, 45f, 20f, Rig.Bind[head], neck1, neck2, head); Rig.Add(neck1, 1.5f * b + 4f * go * beat, 0f, 0f); Rig.Add(head, 3f * Wave(Time * 0.31f) - 3f * go * beat, 2f * Wave(Time * 0.17f), 0f); Rig.Add(jaw, 1f + 2f * Mathf.Max(0f, Wave(Time * 0.7f)) * Mathf.Max(0f, Wave(Time * 0.13f)), 0f, 0f);
			float flick = Mathf.Exp(-Mathf.Repeat(Time, 3.1f) * 7f), other = Mathf.Exp(-Mathf.Repeat(Time + 1.3f, 4.3f) * 7f), back = Act >= 0 ? -34f : 0f; Rig.Add(earL, back, 26f * flick, 8f * flick); Rig.Add(earR, back, -26f * other, -8f * other);
			float m = 3f * Wave(Time * 0.37f) + 6f * go * Wave(trot * 2f - 0.2f); Rig.Add(mane1, 0f, 0f, m); Rig.Add(mane2, 0f, 0f, 1.2f * m);
			fl.Free = fr.Free = Act == 1 ? Smooth(0.20f, 0.32f, ActTime) * (1f - Smooth(0.79f, 0.90f, ActTime)) : 0f; LegWeight = Dead ? 1f - Smooth(0.5f, 1.1f, DeadTime) : Act == 0 ? 1f - Smooth(0.58f, 0.68f, ActTime) * (1f - Smooth(1.05f, 1.17f, ActTime)) : 1f;
		}
		protected override void After(float dt) { if (!Dead || DeadTime < 0.8f) tail.Swing(this, dt, i => new Vector3(0f, 0.10f * Wave(Time * 0.4f - i * 0.15f), 0f)); }
	}

	/// <summary>Lion: crouches and charges, strikes with its paw; after a few attacks it has to stand and get its breath.</summary>
	public sealed class LionMoves : MonsterMoves
	{
		readonly int hips, chest, neck, head, jaw, earL, earR; readonly Gaze gaze = new Gaze(); readonly Hanging tail; readonly MonsterLeg fr; float run;
		public LionMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("charge", new MonsterClip(3.0f)
				.K("*", 0.35f, 2f, 0f, 0f, 0f, -0.12f, -0.08f).K("*", 0.92f, 4f, 0f, 0f, 0f, -0.24f, -0.26f).K("*", 1.12f, -6f, 0f, 0f, 0f, 0.02f, 0.10f).K("*", 1.35f, 0f, 0f, 0f, 0f, 0f, 0.05f).K("*", 2.05f, -9f, 0f, 0f, 0f, 0.10f, 0.05f).K("*", 2.3f, 3f, 0f, 0f, 0f, -0.05f, 0.05f).K("*", 2.55f, -4f, 0f, 0f, 0f, -0.10f, -0.14f)
				.K("neck", 0.35f, -12f, 0f, 0f).K("neck", 0.6f, -14f, 0f, 0f).K("neck", 0.95f, 14f, 0f, 0f).K("neck", 1.3f, 8f, 0f, 0f).K("neck", 2.05f, -10f, 0f, 0f).K("neck", 2.3f, 16f, 0f, 0f).K("head", 0.35f, -10f, 0f, 0f).K("head", 0.6f, -12f, 0f, 0f).K("head", 0.95f, -10f, 0f, 0f).K("head", 2.0f, -10f, 0f, 0f).K("head", 2.3f, 4f, 0f, 0f)
				.K("jaw", 0.30f, 34f, 0f, 0f).K("jaw", 0.66f, 36f, 0f, 0f).K("jaw", 0.92f, 6f, 0f, 0f).K("jaw", 1.8f, 8f, 0f, 0f).K("jaw", 2.05f, 38f, 0f, 0f).K("jaw", 2.28f, 2f, 0f, 0f).K("ear?", 0.3f, -30f, 0f, 0f).K("ear?", 2.4f, -30f, 0f, 0f), 1.05f),
			new MonsterAct("claw", new MonsterClip(1.45f)
				.K("hips", 0.55f, -17f, 0f, 0f, 0f, -0.04f, -0.08f).K("hips", 0.68f, -19f, 0f, 0f, 0f, -0.04f, -0.08f).K("hips", 0.84f, 3f, 0f, 0f, 0f, -0.05f, 0.22f).K("hips", 1.05f, 2f, 0f, 0f, 0f, -0.03f, 0.18f)
				.K("chest", 0.6f, -4f, 14f, 6f).K("chest", 0.70f, -4f, 16f, 7f).K("chest", 0.84f, 4f, -18f, -6f).K("chest", 1.05f, 3f, -16f, -5f)
				.K("fR1", 0.18f, 0f, 0f, 0f).K("fR1", 0.56f, -84f, -34f, -12f).K("fR1", 0.70f, -92f, -44f, -16f).K("fR1", 0.84f, -76f, 34f, 0f).K("fR1", 0.96f, -52f, 38f, 0f).K("fR1", 1.18f, 0f, 0f, 0f).K("fR2", 0.18f, 0f, 0f, 0f).K("fR2", 0.56f, 66f, 0f, 0f).K("fR2", 0.70f, 58f, 0f, 0f).K("fR2", 0.84f, 4f, 0f, 0f).K("fR2", 0.98f, 34f, 0f, 0f).K("fR2", 1.18f, 0f, 0f, 0f).K("fR3", 0.56f, 26f, 0f, 0f).K("fR3", 0.84f, -26f, 0f, 0f).K("fR3", 1.12f, 0f, 0f, 0f)
				.K("neck", 0.6f, -8f, -10f, 0f).K("neck", 0.84f, 8f, 8f, 0f).K("head", 0.6f, -6f, -6f, 0f).K("head", 0.9f, 4f, 0f, 0f).K("jaw", 0.45f, 26f, 0f, 0f).K("jaw", 0.9f, 34f, 0f, 0f).K("jaw", 1.15f, 4f, 0f, 0f).K("ear?", 0.3f, -30f, 0f, 0f).K("ear?", 1.1f, -30f, 0f, 0f), 0.84f),
			new MonsterAct("pant", new MonsterClip(5.2f)
				.K("neck", 0.6f, 14f, 0f, 0f).K("neck", 0.9f, 20f, 0f, 0f).K("neck", 4.2f, 20f, 0f, 0f).K("head", 0.9f, 4f, 0f, 5f).K("head", 2.4f, 6f, 10f, 4f).K("head", 4.2f, 4f, -6f, 4f).K("jaw", 0.7f, 24f, 0f, 0f).K("jaw", 4.2f, 26f, 0f, 0f).K("jaw", 4.5f, 6f, 0f, 0f)
				.K("*", 0.9f, 3f, 0f, 0f, 0f, -0.10f, -0.05f).K("*", 4.2f, 3f, 0f, 0f, 0f, -0.11f, -0.05f).K("*", 4.6f, -3f, 0f, 0f, 0f, 0.02f, 0f), 9f)
		},
		new MonsterClip(0.5f).K("*", 0.09f, -4f, 0f, 5f, 0f, -0.05f, -0.10f).K("neck", 0.1f, -12f, 14f, 0f).K("head", 0.12f, 0f, 16f, 8f).K("jaw", 0.1f, 34f, 0f, 0f).K("ear?", 0.1f, -36f, 0f, 0f),
		new MonsterClip(2.0f, true).K("*", 0.3f, 4f, 0f, 5f, 0f, -0.06f, 0f).K("*", 0.65f, 5f, 0f, -5f, 0f, -0.22f, 0f).K("*", 1.15f, 0f, 0f, 84f, 0.48f, 0.24f, 0f).K("*", 1.3f, 0f, 0f, 80f, 0.48f, 0.27f, 0f).K("*", 2.0f, 0f, 0f, 86f, 0.48f, 0.23f, 0f)
			.K("neck", 0.4f, -14f, 0f, 0f).K("neck", 1.2f, 16f, 0f, 10f).K("head", 0.4f, -16f, 0f, 0f).K("head", 1.3f, 8f, 0f, 6f).K("jaw", 0.35f, 34f, 0f, 0f).K("jaw", 1.4f, 14f, 0f, 0f).K("f?1", 1.2f, -22f, 0f, 0f).K("f?2", 1.2f, 30f, 0f, 0f).K("b?1", 1.2f, 10f, 0f, 0f).K("fL1", 1.3f, -12f, 0f, -12f).K("bL1", 1.3f, 6f, 0f, -10f))
		{
			hips = Rig.Find("hips"); chest = Rig.Find("chest"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); earL = Rig.Find("earL"); earR = Rig.Find("earR");
			Leg("bL1", "bL2", "bL3", 0f, 0, 0.12f); fr = Leg("fR1", "fR2", "fR3", 0.08f, 0, 0.13f); Leg("bR1", "bR2", "bR3", 0.5f, 1, 0.12f); Leg("fL1", "fL2", "fL3", 0.58f, 1, 0.13f);
			StrideLength = 1.1f; StepSlack = 0.12f; Guard("neck", "head"); tail = Tail(26f, 3.2f, 38f, "tail1", "tail2", "tail3", "tail4");
		}
		public override void Moved(Vector3 by) { base.Moved(by); tail.Moved(by); }
		protected override void Pose(float dt)
		{
			float go = Mathf.Clamp01(Speed / 2f), fast = Mathf.Clamp01((Speed - 3f) / 3f), rest = Act == 2 ? Smooth(0.5f, 1f, ActTime) * (1f - Smooth(4.1f, 4.5f, ActTime)) : 0f, b = Wave(Time * 0.28f), puff = rest * Wave(Time * 1.5f); run += dt * (0.3f + Speed * 0.42f);
			// (its shoulders roll as it walks; at a run the whole back bends and stretches)
			Rig.BodyShift += new Vector3(0f, 0.006f * b + 0.014f * puff - 0.05f * go * (1f - fast) + 0.05f * fast * Wave(run + 0.1f), 0f); Rig.Add(hips, -5f * fast * Wave(run), 2f * go * Wave(run), 2f * go * Wave(run)); Rig.Add(chest, 7f * fast * Wave(run) + 2.2f * puff + 0.6f * b, -3f * go * Wave(run), -2.5f * go * Wave(run + 0.1f));
			Look(gaze, dt, 50f, 22f, Rig.Bind[head], neck, head); Rig.Add(neck, 7f * go * (1f - fast) - 3f * fast * Wave(run + 0.15f) - 1.6f * puff, 0f, 0f); Rig.Add(head, -5f * go + 2f * Wave(Time * 0.21f) + 2f * puff, 3f * Wave(Time * 0.14f), 0f); Rig.Add(jaw, 2f + 2f * b + 4f * puff, 0f, 0f);
			float flick = Mathf.Exp(-Mathf.Repeat(Time, 3.7f) * 8f); Rig.Add(earL, 0f, 24f * flick, 0f); Rig.Add(earR, 0f, -24f * Mathf.Exp(-Mathf.Repeat(Time + 1.9f, 4.9f) * 8f), 0f);
			fr.Free = Act == 1 ? Smooth(0.14f, 0.26f, ActTime) * (1f - Smooth(0.98f, 1.12f, ActTime)) : 0f; LegWeight = Dead ? 1f - Smooth(0.5f, 1f, DeadTime) : 1f;
		}
		protected override void After(float dt) { if (!Dead || DeadTime < 0.7f) tail.Swing(this, dt, i => new Vector3(0f, 0.22f * Wave(Time * (Act >= 0 ? 0.9f : 0.35f) - i * 0.18f), 0f)); }
	}

	/// <summary>Giant toad: a mossy stone until someone is near; hops, never walks, and shoots out its tongue.</summary>
	public sealed class ToadMoves : MonsterMoves
	{
		readonly int body, head, jaw, sac, eyeL, eyeR; readonly int[] tongue; readonly int[,] f = new int[2, 3], b = new int[2, 3]; readonly Gaze gaze = new Gaze(); Vector3 stand, from; float air = 1f, land = 9f, yawAt, yawFrom, up; bool begun; const float Hop = 1.35f;
		public ToadMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("leap", new MonsterClip(2.0f)
				.K("body", 0.35f, 3f, 0f, 0f, 0f, -0.06f, -0.04f).K("body", 0.58f, 2f, 0f, 0f, 0f, -0.09f, -0.06f).K("body", 0.72f, -20f, 0f, 0f, 0f, 0.62f, 0f).K("body", 0.88f, -4f, 0f, 0f, 0f, 1.05f, 0f).K("body", 1.0f, 16f, 0f, 0f, 0f, 0.55f, 0f).K("body", 1.08f, 6f, 0f, 0f, 0f, -0.02f, 0f).K("body", 1.18f, 0f, 0f, 0f, 0f, -0.10f, 0f).K("body", 1.4f, 0f, 0f, 0f, 0f, 0f, 0f)
				.K("jaw", 0.7f, 0f, 0f, 0f).K("jaw", 0.92f, 26f, 0f, 0f).K("jaw", 1.1f, 0f, 0f, 0f).K("head", 0.5f, 8f, 0f, 0f).K("head", 0.8f, -10f, 0f, 0f).K("head", 1.12f, 12f, 0f, 0f).K("head", 1.35f, 0f, 0f, 0f), 1.08f),
			new MonsterAct("tongue", new MonsterClip(1.5f)
				.K("body", 0.45f, -4f, 0f, 0f, 0f, -0.02f, -0.07f).K("body", 0.62f, -4f, 0f, 0f, 0f, -0.02f, -0.08f).K("body", 0.76f, 3f, 0f, 0f, 0f, 0f, 0.08f).K("head", 0.45f, -8f, 0f, 0f).K("head", 0.62f, -10f, 0f, 0f).K("head", 0.8f, 2f, 0f, 0f)
				.K("jaw", 0.45f, 6f, 0f, 0f).K("jaw", 0.62f, 26f, 0f, 0f).K("jaw", 0.98f, 26f, 0f, 0f).K("jaw", 1.12f, 0f, 0f, 0f).K("to1", 0.62f, -14f, 0f, 0f).K("to1", 0.95f, -14f, 0f, 0f).K("to1", 1.1f, 0f, 0f, 0f)
				.K("to2", 0.60f, 0f, 0f, 0f).K("to2", 0.75f, -6f, 0f, 0f, 0f, 0f, 0.72f).K("to2", 0.83f, -4f, 0f, 0f, 0f, 0f, 0.72f).K("to2", 1.02f, 0f, 0f, 0f).K("to3", 0.60f, 0f, 0f, 0f).K("to3", 0.75f, 2f, 0f, 0f, 0f, 0f, 0.80f).K("to3", 0.83f, 8f, 0f, 0f, 0f, 0f, 0.80f).K("to3", 1.02f, 0f, 0f, 0f).K("to4", 0.60f, 0f, 0f, 0f).K("to4", 0.75f, 0f, 0f, 0f, 0f, 0f, 0.72f).K("to4", 0.83f, 14f, 0f, 0f, 0f, 0f, 0.72f).K("to4", 1.02f, 0f, 0f, 0f), 0.76f)
		},
		new MonsterClip(0.5f).K("body", 0.1f, -4f, 0f, 5f, 0f, -0.05f, -0.06f).K("head", 0.1f, 8f, 10f, 0f).K("jaw", 0.1f, 18f, 0f, 0f).K("eye?", 0.1f, 0f, 0f, 0f, 0f, -0.07f, 0f),
		new MonsterClip(1.9f, true).K("body", 0.3f, -26f, 0f, 14f, 0f, 0.28f, 0f).K("body", 0.75f, -10f, 0f, 120f, 0.12f, 0.62f, 0f).K("body", 1.05f, 0f, 0f, 176f, 0f, 0.74f, 0f).K("body", 1.9f, 0f, 0f, 178f, 0f, 0.74f, 0f).K("jaw", 0.4f, 24f, 0f, 0f).K("jaw", 1.3f, 12f, 0f, 0f).K("b?1", 0.9f, 0f, 46f, 0f).K("b?1", 1.4f, 0f, 30f, 0f).K("b?2", 0.9f, 20f, -30f, 0f).K("f?1", 1.0f, -14f, 0f, 16f))
		{
			body = Rig.Find("body"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); sac = Rig.Find("sac"); eyeL = Rig.Find("eyeL"); eyeR = Rig.Find("eyeR"); tongue = new[] { Rig.Find("to1"), Rig.Find("to2"), Rig.Find("to3"), Rig.Find("to4") };
			for (int k = 0; k < 2; k++) for (int i = 0; i < 3; i++) { string q = (k == 0 ? "L" : "R") + (i + 1); f[k, i] = Rig.Find("f" + q); b[k, i] = Rig.Find("b" + q); }
		}
		public override void Moved(Vector3 by) { base.Moved(by); stand += by; from += by; }
		protected override void Begin() { begun = false; }
		protected override void Pose(float dt)
		{
			Vector3 g = At; g.y = GroundAt(At); if (!begun) { begun = true; stand = from = g; yawAt = yawFrom = Yaw; air = 1f; up = Awake ? 1f : 0f; }
			up = Mathf.MoveTowards(up, Awake || Dead ? 1f : 0f, dt / 0.5f); float o = up * up * (3f - 2f * up), low = 1f - o;
			bool leap = Act == 0 && ActTime < Acts[0].Length || Dead; Vector3 off = g - stand; off.y = 0f; const float time = 0.44f;
			if (air >= 1f) { land += dt; if (!leap && (off.magnitude > Hop * 0.45f * Scale || Mathf.Abs(Mathf.DeltaAngle(yawAt, Yaw)) > 28f) && land > 0.12f) { air = 0f; from = stand; yawFrom = yawAt; } }
			Vector3 at = stand; float yaw = yawAt, high = 0f, lean = 0f, kick = 0f;
			if (air < 1f)
			{
				air = Mathf.Min(1f, air + dt / time); Vector3 to = g + Vector3.ClampMagnitude(new Vector3(Velocity.x, 0f, Velocity.z) * Scale * (0.24f + time * (1f - air)), Hop * 0.8f * Scale); to.y = GroundAt(to);
				float u = Mathf.Clamp01(air * 1.05f), far = Mathf.Clamp01((to - from).magnitude / (0.9f * Scale)); at = Vector3.Lerp(from, to, u); yaw = Mathf.LerpAngle(yawFrom, Yaw, u); high = (0.14f + 0.30f * far) * Mathf.Sin(air * Mathf.PI); lean = -13f * far * Mathf.Cos(air * Mathf.PI); kick = (0.2f + 0.7f * far) * Smooth(0.08f, 0.42f, air) * (1f - Smooth(0.55f, 0.92f, air));
				if (air >= 1f) { stand = to; yawAt = Yaw; land = 0f; Stepped = true; at = to; yaw = Yaw; lean = 0f; kick = 0f; }
			}
			if (leap) { at = Vector3.Lerp(stand, g, Dead ? 0f : Smooth(0.5f, 0.72f, ActTime)); if (!Dead && ActTime > 0.8f) { stand = g; yawAt = Yaw; } yaw = Dead ? yawAt : Mathf.LerpAngle(yawAt, Yaw, Smooth(0.1f, 0.5f, ActTime)); if (!Dead) kick = Smooth(0.62f, 0.80f, ActTime) * (1f - Smooth(0.86f, 1.02f, ActTime)); }
			Vector3 slope = new Vector3((GroundAt(at + Vector3.right * 0.4f * Scale) - GroundAt(at - Vector3.right * 0.4f * Scale)) / 0.8f, 0f, (GroundAt(at + Vector3.forward * 0.4f * Scale) - GroundAt(at - Vector3.forward * 0.4f * Scale)) / 0.8f) / Scale;
			Quaternion lie = Quaternion.FromToRotation(Vector3.up, Quaternion.AngleAxis(-Yaw, Vector3.up) * new Vector3(-slope.x, 1f, -slope.z).normalized); Rig.BodyShift = ToOwn(at) + Vector3.up * high; Rig.BodyTurn = Quaternion.Slerp(lie, Quaternion.identity, 0.6f * Mathf.Sin(Mathf.Clamp01(air) * Mathf.PI)) * Quaternion.Euler(0f, Mathf.DeltaAngle(Yaw, yaw), 0f) * Quaternion.Euler(lean, 0f, 0f);
			// legs: the hind ones stretch out behind it, the front ones fold back
			for (int k = 0; k < 2; k++) { float q = k == 0 ? 1f : -1f; Rig.Add(b[k, 0], 0f, q * 88f * kick, 0f); Rig.Add(b[k, 1], 34f * kick, -q * 84f * kick, 0f); Rig.Add(b[k, 2], 84f * kick, 0f, 0f); Rig.Add(f[k, 0], 34f * kick, 0f, 0f); Rig.Add(f[k, 1], 22f * kick, 0f, 0f); Rig.Add(f[k, 2], 40f * kick, 0f, 0f); }
			float bump = land < 0.6f ? Mathf.Exp(-land * 8f) * Mathf.Cos(land * 24f) : 0f, breath = Wave(Time * 0.45f), croak = Dead ? 0f : o * Smooth(0.55f, 0.9f, Wave(Time * 0.11f)) * (0.6f + 0.4f * Wave(Time * 2.2f));
			Rig.Shift[body] += new Vector3(0f, -0.15f * low - 0.05f * bump, 0f); Rig.Add(head, 7f * bump + 0.8f * breath + 5f * low, 0f, 0f); if (!Dead && up > 0.5f) Look(gaze, dt, 22f, 12f, Rig.Bind[head], head);
			Rig.Add(jaw, -7f, 0f, 0f); Rig.Shift[tongue[0]] += new Vector3(0f, -0.035f, -0.11f); Rig.Shift[sac] += new Vector3(0f, -0.012f * breath - 0.055f * croak, 0.035f * croak); float blink = Dead ? 0.5f : Mathf.Max(low, Mathf.Exp(-Mathf.Pow((Mathf.Repeat(Time, 3.4f) - 0.15f) * 9f, 2f))); Rig.Shift[eyeL] += new Vector3(0f, -0.095f * blink, -0.01f * blink); Rig.Shift[eyeR] += new Vector3(0f, -0.095f * blink, -0.01f * blink);
			Glow = Dead ? Mathf.Max(0f, 1f - DeadTime) : o;
		}
	}

	/// <summary>Crocodile: lies like a log, bursts forward with open jaws, snaps sideways, and swings its tail round.</summary>
	public sealed class CrocodileMoves : MonsterMoves
	{
		readonly int hips, chest, neck, head, jaw; readonly int[] tail = new int[4]; readonly int[] legs1; readonly Gaze gaze = new Gaze(); float up, crawl; bool begun;
		public CrocodileMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("rush", new MonsterClip(2.2f)
				.K("*", 0.4f, 0f, 0f, 0f, 0f, -0.06f, -0.16f).K("*", 0.82f, -2f, 0f, 0f, 0f, -0.08f, -0.34f).K("*", 1.0f, -4f, 0f, 0f, 0f, 0.05f, 0.16f).K("*", 1.45f, 0f, 0f, 0f, 0f, 0.02f, 0.10f)
				.K("neck", 0.6f, -10f, 0f, 0f).K("neck", 1.3f, -12f, 0f, 0f).K("neck", 1.45f, 6f, 0f, 0f).K("head", 0.6f, -16f, 0f, 0f).K("head", 1.3f, -20f, 0f, 0f).K("head", 1.44f, 4f, 0f, 0f).K("jaw", 0.35f, 8f, 0f, 0f).K("jaw", 0.7f, 26f, 0f, 0f).K("jaw", 1.3f, 32f, 0f, 0f).K("jaw", 1.44f, -1f, 0f, 0f).K("jaw", 1.7f, 0f, 0f, 0f), 0.88f),
			new MonsterAct("snap", new MonsterClip(1.45f)
				.K("chest", 0.55f, 0f, 10f, 0f).K("chest", 0.70f, 0f, 11f, 0f).K("chest", 0.82f, 0f, -9f, 0f).K("chest", 1.0f, 0f, -8f, 0f).K("neck", 0.55f, -8f, 24f, 0f).K("neck", 0.70f, -9f, 26f, 0f).K("neck", 0.82f, 2f, -18f, 0f).K("neck", 1.0f, 2f, -16f, 0f).K("head", 0.55f, -14f, 16f, -14f).K("head", 0.70f, -16f, 18f, -16f).K("head", 0.82f, 3f, -14f, 10f).K("head", 1.0f, 2f, -12f, 8f)
				.K("jaw", 0.45f, 24f, 0f, 0f).K("jaw", 0.74f, 30f, 0f, 0f).K("jaw", 0.83f, -1f, 0f, 0f).K("jaw", 1.05f, 0f, 0f, 0f).K("*", 0.68f, 0f, 0f, 0f, 0f, 0f, -0.20f).K("*", 0.83f, 0f, 0f, 0f, 0f, 0.02f, 0.26f).K("*", 1.05f, 0f, 0f, 0f, 0f, 0f, 0.20f), 0.82f),
			new MonsterAct("tail", new MonsterClip(2.1f)
				.K("*", 0.35f, 0f, -34f, 0f, 0f, 0.02f, 0f).K("*", 0.68f, 0f, -48f, 0f, 0f, 0.02f, 0f).K("*", 0.98f, 0f, -142f, -5f, 0f, 0.05f, 0.10f).K("*", 1.2f, 0f, -156f, 0f, 0f, 0.02f, 0.08f)
				.K("tail1", 0.6f, 0f, 16f, 0f).K("tail1", 0.92f, 4f, -16f, 0f).K("tail1", 1.2f, 0f, -24f, 0f).K("tail2", 0.64f, 0f, 24f, 0f).K("tail2", 0.94f, 0f, -14f, 0f).K("tail2", 1.24f, 0f, -26f, 0f).K("tail3", 0.68f, 0f, 28f, 0f).K("tail3", 0.98f, 0f, -14f, 0f).K("tail3", 1.28f, 0f, -26f, 0f).K("tail4", 0.72f, 0f, 28f, 0f).K("tail4", 1.02f, 0f, -14f, 0f).K("tail4", 1.32f, 0f, -26f, 0f)
				.K("neck", 0.5f, 0f, 24f, 0f).K("neck", 0.95f, 0f, 20f, 0f).K("head", 0.5f, -4f, 18f, 0f).K("head", 0.95f, 0f, 16f, 0f).K("jaw", 0.4f, 14f, 0f, 0f).K("jaw", 1.0f, 16f, 0f, 0f), 0.96f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, 0f, 0f, 6f, 0f, -0.04f, -0.08f).K("neck", 0.1f, -8f, 16f, 0f).K("head", 0.1f, -10f, 14f, 0f).K("jaw", 0.1f, 24f, 0f, 0f).K("tail2", 0.14f, 0f, 20f, 0f),
		new MonsterClip(2.4f, true).K("*", 0.4f, -4f, 0f, 14f, 0f, 0.04f, 0f).K("*", 1.0f, 0f, 0f, 100f, 0.10f, 0.45f, 0f).K("*", 1.5f, 0f, 0f, 172f, 0f, 0.56f, 0f).K("*", 2.4f, 0f, 0f, 176f, 0f, 0.56f, 0f).K("jaw", 0.5f, 28f, 0f, 0f).K("jaw", 1.8f, 12f, 0f, 0f).K("neck", 1.5f, 6f, 10f, 0f).K("tail1", 1.4f, 0f, 14f, 0f).K("tail2", 1.5f, 0f, 16f, 0f).K("tail3", 1.6f, 0f, 14f, 0f).K("f?1", 1.4f, 0f, 0f, 14f).K("b?1", 1.4f, 0f, 0f, 14f))
		{
			hips = Rig.Find("hips"); chest = Rig.Find("chest"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); for (int i = 0; i < 4; i++) tail[i] = Rig.Find("tail" + (i + 1)); legs1 = new[] { Rig.Find("fL1"), Rig.Find("fR1"), Rig.Find("bL1"), Rig.Find("bR1") };
			Leg("bL1", "bL2", "bL3", 0f, 0, 0.09f); Leg("fR1", "fR2", "fR3", 0.06f, 0, 0.09f); Leg("bR1", "bR2", "bR3", 0.5f, 1, 0.09f); Leg("fL1", "fL2", "fL3", 0.56f, 1, 0.09f);
			StrideLength = 0.70f; StepSlack = 0.10f; SinkMost = 0.16f; TurnReach = 0.7f; Guard("neck", "jaw", 0.03f); Guard("tail1", "tail3", 0.04f);
		}
		protected override void Pose(float dt)
		{
			if (!begun) { begun = true; up = Awake ? 1f : 0f; } up = Mathf.MoveTowards(up, Awake || Dead ? 1f : 0f, dt / 0.55f); float o = up * up * (3f - 2f * up), low = 1f - o, go = Mathf.Clamp01(Speed / 1.4f) * o, live = Dead ? 0f : 1f; crawl += dt * (0.12f + Speed * 0.62f);
			Rig.BodyShift += new Vector3(0f, -0.15f * low - 0.05f * o * (1f - go) + 0.004f * Wave(Time * 0.2f), 0f);
			// the whole of it winds from side to side as it goes
			Rig.Add(hips, 0f, 7f * go * Wave(crawl), 2f * go * Wave(crawl + 0.25f)); Rig.Add(chest, 0f, -13f * go * Wave(crawl), 0f); Rig.Add(neck, 0f, 5f * go * Wave(crawl), 0f);
			for (int i = 0; i < 4; i++) Rig.Add(tail[i], i == 0 ? -2f * go : 0f, live * ((3f + 9f * go) * Wave((go > 0.1f ? crawl : Time * 0.12f) - 0.16f * (i + 1)) + Mathf.Clamp(Turning * 0.05f, -9f, 9f)), 0f);
			if (!Dead && up > 0.5f) Look(gaze, dt, 34f, 12f, Rig.Bind[head], neck, head); Rig.Add(head, -4f * o, 0f, 0f); Rig.Add(jaw, Act >= 0 ? -1.5f : 7f * live * o * Smooth(0.7f, 1f, Wave(Time * 0.07f)) - 1.5f, 0f, 0f);
			LegWeight = Dead ? 1f - Smooth(0.4f, 0.9f, DeadTime) : 1f; if (Act == 2) { float spin = Smooth(0.06f, 0.22f, ActTime) * (1f - Smooth(1.95f, 2.1f, ActTime)); LegWeight = 1f - spin; for (int i = 0; i < 4; i++) Rig.Add(legs1[i], 0f, 24f * spin * Wave(ActTime * 2.6f + (i == 0 || i == 3 ? 0f : 0.5f)), (i % 2 == 0 ? 1f : -1f) * 10f * spin * Mathf.Max(0f, Wave(ActTime * 2.6f + 0.25f + (i == 0 || i == 3 ? 0f : 0.5f)))); }
		}
	}

	/// <summary>Giant scorpion: claws in front, and a tail that comes down over its head.</summary>
	public sealed class ScorpionMoves : MonsterMoves
	{
		readonly int body, back, sting, mL, mR; readonly int[] ta = new int[5], c1 = new int[2], c2 = new int[2], c4 = new int[2]; readonly Gaze gaze = new Gaze();
		static MonsterClip Sting(MonsterClip c, float draw, float hit, float hold)
		{
			return c.K("ta1", draw, -10f, 0f, 0f).K("ta1", hit, 52f, 0f, 0f).K("ta1", hold, 50f, 0f, 0f).K("ta2", draw, -6f, 0f, 0f).K("ta2", hit, 14f, 0f, 0f).K("ta2", hold, 14f, 0f, 0f).K("ta3", draw, 6f, 0f, 0f).K("ta3", hit, -4f, 0f, 0f, 0f, 0.02f, 0.05f).K("ta3", hold, -4f, 0f, 0f, 0f, 0.02f, 0.05f).K("ta4", draw, 14f, 0f, 0f).K("ta4", hit, -14f, 0f, 0f, 0f, 0f, 0.05f).K("ta4", hold, -12f, 0f, 0f, 0f, 0f, 0.05f).K("ta5", draw, 16f, 0f, 0f).K("ta5", hit, -20f, 0f, 0f, 0f, 0f, 0.05f).K("ta5", hold, -18f, 0f, 0f, 0f, 0f, 0.05f).K("sting", draw, 22f, 0f, 0f).K("sting", hit, -20f, 0f, 0f).K("sting", hold, -16f, 0f, 0f);
		}
		public ScorpionMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("sting", Sting(new MonsterClip(2.0f), 0.88f, 1.05f, 1.32f)
				.K("*", 0.55f, -7f, 0f, 0f, 0f, 0.05f, -0.20f).K("*", 0.88f, -9f, 0f, 0f, 0f, 0.06f, -0.26f).K("*", 1.05f, 11f, 0f, 0f, 0f, 0.05f, 0.46f).K("*", 1.32f, 9f, 0f, 0f, 0f, 0.03f, 0.42f).K("c?1", 0.6f, -10f, 30f, 6f).K("c?1", 1.05f, 4f, 26f, 0f).K("c?1", 1.35f, 4f, 22f, 0f).K("c?4", 0.6f, 0f, 20f, 0f).K("c?4", 1.2f, 0f, 18f, 0f), 1.05f),
			new MonsterAct("claws", new MonsterClip(1.5f)
				.K("c?1", 0.55f, -6f, 40f, 4f).K("c?1", 0.70f, -6f, 44f, 4f).K("c?1", 0.84f, 2f, -14f, 0f).K("c?1", 1.05f, 2f, -14f, 0f).K("c?2", 0.60f, 0f, 14f, 0f).K("c?2", 0.84f, 0f, -20f, 0f).K("c?2", 1.05f, 0f, -18f, 0f).K("c?4", 0.45f, 0f, 24f, 0f).K("c?4", 0.80f, 0f, 26f, 0f).K("c?4", 0.88f, 0f, -8f, 0f).K("c?4", 1.1f, 0f, -6f, 0f)
				.K("*", 0.68f, -4f, 0f, 0f, 0f, 0.04f, -0.18f).K("*", 0.84f, 3f, 0f, 0f, 0f, 0f, 0.30f).K("*", 1.05f, 2f, 0f, 0f, 0f, 0f, 0.26f).K("ta1", 0.7f, -8f, 0f, 0f).K("ta3", 0.7f, 8f, 0f, 0f), 0.84f),
			new MonsterAct("stings", Sting(Sting(Sting(new MonsterClip(2.9f), 0.88f, 1.05f, 1.12f), 1.30f, 1.46f, 1.53f), 1.71f, 1.87f, 2.15f)
				.K("*", 0.88f, -9f, 0f, 0f, 0f, 0.06f, -0.26f).K("*", 1.05f, 9f, -10f, 0f, 0f, 0.02f, 0.30f).K("*", 1.28f, -4f, 0f, 0f, 0f, 0.04f, 0.10f).K("*", 1.46f, 9f, 10f, 0f, 0f, 0.02f, 0.36f).K("*", 1.69f, -4f, 0f, 0f, 0f, 0.04f, 0.16f).K("*", 1.87f, 10f, 0f, 0f, 0f, 0.02f, 0.44f).K("*", 2.15f, 7f, 0f, 0f, 0f, 0f, 0.36f).K("c?1", 0.6f, -10f, 34f, 6f).K("c?1", 2.1f, 4f, 26f, 0f).K("c?4", 0.6f, 0f, 22f, 0f).K("c?4", 2.1f, 0f, 20f, 0f), 1.05f, 1.46f, 1.87f)
		},
		new MonsterClip(0.45f).K("*", 0.09f, -6f, 0f, 6f, 0f, -0.05f, -0.12f).K("c?1", 0.1f, -12f, 20f, 0f).K("ta1", 0.12f, -14f, 10f, 0f).K("ta3", 0.12f, 14f, 0f, 0f),
		new MonsterClip(1.9f, true).K("*", 0.3f, -12f, 0f, 10f, 0f, 0.10f, -0.05f).K("*", 0.8f, 3f, 0f, -5f, 0f, -0.24f, 0f).K("*", 1.0f, 1f, 0f, -3f, 0f, -0.20f, 0f).K("*", 1.9f, 1f, 0f, -3f, 0f, -0.22f, 0f).K("ta1", 0.4f, -16f, 0f, 0f).K("ta1", 1.2f, -40f, 14f, 0f).K("ta2", 0.4f, 16f, 0f, 0f).K("ta2", 1.2f, -30f, 12f, 0f).K("ta3", 1.25f, -14f, 10f, 0f).K("ta4", 1.3f, -20f, 8f, 0f).K("ta5", 1.35f, -16f, 6f, 0f).K("sting", 1.4f, -12f, 0f, 0f).K("c?1", 0.4f, -24f, 20f, 0f).K("c?1", 1.0f, 8f, 16f, 0f).K("c?3", 1.0f, 8f, 0f, 0f).K("c?4", 1.2f, 0f, 14f, 0f))
		{
			body = Rig.Find("body"); back = Rig.Find("back"); sting = Rig.Find("sting"); mL = Rig.Find("mL"); mR = Rig.Find("mR"); for (int i = 0; i < 5; i++) ta[i] = Rig.Find("ta" + (i + 1)); for (int k = 0; k < 2; k++) { string q = k == 0 ? "L" : "R"; c1[k] = Rig.Find("c" + q + "1"); c2[k] = Rig.Find("c" + q + "2"); c4[k] = Rig.Find("c" + q + "4"); }
			for (int i = 0; i < 4; i++) for (int k = 0; k < 2; k++) { string n = "g" + i + (k == 0 ? "L" : "R"); int g = (i + k) % 2; Leg(n + "1", n + "2", null, g * 0.5f + i * 0.06f, g, 0.16f); }
			StrideLength = 0.75f; StepSlack = 0.12f; SwingPart = 0.40f; TurnReach = 0.9f; SinkMost = 0.05f; Settles = false; Guard("cL1", "cL3"); Guard("cR1", "cR3");
		}
		protected override void Pose(float dt)
		{
			float w = Wave(Time * 0.3f), go = Mathf.Clamp01(Speed / 1.5f), live = Dead ? 0f : 1f; Rig.BodyShift += new Vector3(0f, 0.012f * w * live + 0.012f * go * Wave(Time * 3.3f), 0f); Rig.Add(body, w, 2f * go * Wave(Time * 1.5f), 1.6f * go * Wave(Time * 1.7f)); Rig.Add(back, -1.5f * w, -2f * go * Wave(Time * 1.5f - 0.1f), 0f);
			// (the tail is never quite still, and points where it looks)
			Look(gaze, dt, 24f, 6f, Rig.Bind[body], back); Rig.Add(back, 0f, -gaze.Yaw, 0f); for (int i = 0; i < 5; i++) Rig.Add(ta[i], live * 2.2f * Wave(Time * 0.27f - i * 0.12f), live * (2.5f + 2f * go) * Wave(Time * (0.21f + 0.9f * go) - i * 0.14f) + gaze.Yaw * 0.08f, 0f); Rig.Add(sting, 6f * live * Wave(Time * 0.5f), 0f, 0f);
			for (int k = 0; k < 2; k++) { float q = k == 0 ? 1f : -1f, t = Time * 0.26f + 0.4f * k; Rig.Add(c1[k], 3f * Wave(t), q * 5f * Wave(t + 0.2f) * live, 0f); Rig.Add(c2[k], 0f, q * 4f * Wave(t + 0.35f) * live, 0f); Rig.Add(c4[k], 0f, q * (6f + 12f * Mathf.Max(0f, Wave(t * 1.7f)) * Mathf.Max(0f, Wave(Time * 1.3f))) * live, 0f); }
			float m = 7f * Wave(Time * 1.5f) * live; Rig.Add(mL, m, 0f, 0f); Rig.Add(mR, -m, 0f, 0f);
		}
	}

	/// <summary>Silverback: walks on its knuckles; beats its chest, charges, and brings both fists down.</summary>
	public sealed class GorillaMoves : MonsterMoves
	{
		readonly int hips, chest, neck, head, jaw, aL1, aR1, aL2, aR2; readonly Gaze gaze = new Gaze(); readonly MonsterLeg al, ar; float walk;
		static MonsterClip Fists(MonsterClip c, float top, float hit, float hold, float high)
		{
			return c.K("hips", top - 0.35f, -30f * high, 0f, 0f, 0f, 0.02f, 0.02f).K("hips", top, -44f * high, 0f, 0f, 0f, 0.06f * high, 0.02f).K("hips", hit, 10f, 0f, 0f, 0f, -0.08f, 0.24f).K("hips", hold, 9f, 0f, 0f, 0f, -0.08f, 0.22f)
				.K("a?1", 0.14f, 0f, 0f, 0f).K("a?1", top - 0.35f, -92f, -6f, 6f).K("a?1", top, -136f, -10f, 8f).K("a?1", hit, -42f, -14f, 0f).K("a?1", hold, -40f, -14f, 0f).K("a?2", 0.14f, 0f, 0f, 0f).K("a?2", top - 0.35f, -40f, 0f, 0f).K("a?2", top, -56f, 0f, 0f).K("a?2", hit, 10f, 0f, 0f).K("a?2", hold, 8f, 0f, 0f)
				.K("neck", top, 14f, 0f, 0f).K("neck", hit, -8f, 0f, 0f).K("neck", hold, -8f, 0f, 0f).K("head", top, 12f, 0f, 0f).K("head", hit, -8f, 0f, 0f).K("jaw", top - 0.2f, 20f, 0f, 0f).K("jaw", hit, 26f, 0f, 0f).K("jaw", hold + 0.2f, 2f, 0f, 0f);
		}
		public GorillaMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("charge", new MonsterClip(2.5f)
				.K("hips", 0.40f, -16f, 0f, 0f, 0f, 0f, -0.04f).K("hips", 0.60f, -18f, 0f, 0f, 0f, 0f, -0.06f).K("hips", 0.90f, 9f, 0f, 0f, 0f, -0.08f, -0.14f).K("hips", 1.1f, 2f, 0f, 0f, 0f, -0.02f, 0.10f).K("hips", 1.75f, 4f, 0f, 0f, 0f, -0.04f, 0.14f).K("hips", 2.0f, -6f, 0f, 0f, 0f, -0.04f, -0.06f)
				.K("head", 0.45f, -10f, 0f, 0f).K("head", 0.62f, -10f, 0f, 0f).K("head", 1.1f, 6f, 0f, 0f).K("head", 1.8f, 8f, 0f, 0f).K("jaw", 0.35f, 24f, 0f, 0f).K("jaw", 0.72f, 26f, 0f, 0f).K("jaw", 1.0f, 4f, 0f, 0f).K("jaw", 1.5f, 20f, 0f, 0f).K("jaw", 1.9f, 2f, 0f, 0f).K("aR1", 0.70f, 0f, 0f, 0f), 0.95f),
			new MonsterAct("fists", Fists(new MonsterClip(1.95f), 0.80f, 0.98f, 1.25f, 0.8f), 0.98f),
			new MonsterAct("beat", new MonsterClip(2.7f)
				.K("hips", 0.45f, -42f, 0f, 0f, 0f, 0.05f, 0.03f).K("hips", 2.15f, -44f, 0f, 0f, 0f, 0.05f, 0.03f).K("neck", 0.5f, 8f, 0f, 0f).K("neck", 2.1f, 6f, 0f, 0f).K("head", 0.5f, 10f, 0f, 0f).K("head", 2.1f, 8f, 0f, 0f).K("jaw", 0.5f, 24f, 0f, 0f).K("jaw", 2.0f, 26f, 0f, 0f)
				.K("a?1", 0.10f, 0f, 0f, 0f).K("a?1", 0.45f, 6f, 16f, 30f).K("a?1", 2.15f, 6f, 16f, 30f).K("a?2", 0.10f, 0f, 0f, 0f).K("a?2", 0.45f, -104f, -62f, 0f).K("a?2", 2.15f, -104f, -62f, 0f), 0.60f, 0.75f, 0.90f, 1.04f, 1.19f, 1.34f, 1.48f, 1.63f, 1.78f, 1.92f),
			new MonsterAct("pound", Fists(new MonsterClip(2.3f), 1.02f, 1.2f, 1.55f, 1f), 1.2f)
		},
		new MonsterClip(0.5f).K("hips", 0.1f, -7f, 0f, 5f, 0f, -0.04f, -0.08f).K("neck", 0.1f, -8f, 14f, 0f).K("head", 0.1f, -8f, 12f, 0f).K("jaw", 0.1f, 26f, 0f, 0f),
		new MonsterClip(2.1f, true).K("*", 0.35f, -10f, 0f, 6f, 0f, 0f, 0f).K("*", 0.75f, 4f, 0f, 16f, 0f, -0.14f, 0f).K("*", 1.25f, 4f, 0f, 84f, 0.55f, 0.50f, 0f).K("*", 1.4f, 4f, 0f, 80f, 0.55f, 0.52f, 0f).K("*", 2.1f, 4f, 0f, 86f, 0.55f, 0.50f, 0f)
			.K("neck", 0.4f, -14f, 0f, 0f).K("neck", 1.3f, 16f, 0f, 10f).K("jaw", 0.4f, 26f, 0f, 0f).K("jaw", 1.5f, 10f, 0f, 0f).K("aL1", 1.3f, -30f, 0f, -30f).K("aL1", 1.6f, -34f, 0f, -52f).K("aL2", 1.3f, -20f, 0f, -10f).K("aL2", 1.6f, -26f, 0f, -18f).K("aR1", 1.3f, -58f, 0f, 22f).K("aR2", 1.3f, -40f, 0f, -10f).K("lL1", 1.3f, -12f, 0f, -14f).K("lL1", 1.6f, -14f, 0f, -26f).K("lR1", 1.3f, -16f, 0f, 20f))
		{
			hips = Rig.Find("hips"); chest = Rig.Find("chest"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); aL1 = Rig.Find("aL1"); aR1 = Rig.Find("aR1"); aL2 = Rig.Find("aL2"); aR2 = Rig.Find("aR2");
			Leg("lL1", "lL2", "lL3", 0f, 0, 0.11f); ar = Leg("aR1", "aR2", "aR3", 0.10f, 0, 0.13f); Leg("lR1", "lR2", "lR3", 0.5f, 1, 0.11f); al = Leg("aL1", "aL2", "aL3", 0.60f, 1, 0.13f);
			StrideLength = 0.95f; StepSlack = 0.12f; SinkMost = 0.22f; Guard("neck", "head");
		}
		protected override void Pose(float dt)
		{
			float b = Wave(Time * 0.25f), go = Mathf.Clamp01(Speed / 1.6f); walk += dt * (0.3f + Speed * 0.6f);
			Rig.BodyShift += new Vector3(0f, 0.008f * b - 0.02f * go + 0.025f * go * Wave(walk * 2f), 0f); Rig.Add(hips, 2f * go * Wave(walk * 2f + 0.2f), 4f * go * Wave(walk), 2.5f * go * Wave(walk)); Rig.Add(chest, 0.9f * b, -7f * go * Wave(walk), -3f * go * Wave(walk));
			Look(gaze, dt, 50f, 22f, Rig.Bind[head], neck, head); Rig.Add(head, 2f * Wave(Time * 0.19f) - 2f * go * Wave(walk * 2f), 4f * Wave(Time * 0.11f), 0f); Rig.Add(jaw, -4f + 1.5f * b, 0f, 0f);
			float free = 0f; if (Act == 1 || Act == 3) { float hit = Acts[Act].Hit; free = Smooth(0.10f, 0.24f, ActTime) * (1f - Smooth(hit + 0.30f, hit + 0.55f, ActTime)); }
			if (Act == 2) { free = Smooth(0.08f, 0.24f, ActTime) * (1f - Smooth(2.25f, 2.6f, ActTime)); float beat = Smooth(0.4f, 0.55f, ActTime) * (1f - Smooth(2.0f, 2.2f, ActTime)), w = Wave(ActTime * 3.4f); Rig.Add(aL1, 0f, 0f, 16f * beat * w); Rig.Add(aR1, 0f, 0f, 16f * beat * w); Rig.Add(aL2, 0f, 26f * beat * w, 0f); Rig.Add(aR2, 0f, 26f * beat * w, 0f); Rig.Add(chest, 0f, 4f * beat * w, 0f); }
			al.Free = ar.Free = free; LegWeight = Dead ? 1f - Smooth(0.5f, 1.05f, DeadTime) : 1f;
		}
	}
}
