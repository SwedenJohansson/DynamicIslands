using System;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>Which movements belong to which monster.</summary>
	public static class MonsterMovesOf
	{
		public static MonsterMoves Make(string name, MonsterShape s)
		{
			switch (name)
			{
				case "GiantCrab": return new CrabMoves(s);
				case "TinLion": return new LionMoves(s);
				case "Frosthorn": return new FrosthornMoves(s);
				case "Snapvine": return new SnapvineMoves(s);
				case "StoneGiant": return new GiantMoves(s);
				case "CaveCrawler": return new CrawlerMoves(s);
				case "DuskMoth": return new MothMoves(s);
				case "ChessKnight": return new KnightMoves(s);
				case "StrawMan": return new StrawManMoves(s);
				case "ChestMimic": return new MimicMoves(s);
				case "GulperEel": return new EelMoves(s);
				case "MantisShrimp": return new ShrimpMoves(s);
				case "StormJelly": return new JellyMoves(s);
			}
			throw new ArgumentException("no such monster: " + name);
		}
	}

	/// <summary>Giant crab: scuttles any way without turning, lifts its crusher high and lets it fall.</summary>
	public sealed class CrabMoves : MonsterMoves
	{
		readonly int eyeL, eyeR, jawL, jawR, claw, small; readonly Gaze gaze = new Gaze(); readonly int body;
		public CrabMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("slam", new MonsterClip(2.7f)
				.K("aL1", 0.55f, -52f, 10f, 0f).K("aL1", 0.95f, -74f, 14f, 0f).K("aL1", 1.08f, 26f, -6f, 0f).K("aL1", 1.95f, 26f, -6f, 0f)
				.K("aL2", 0.6f, -16f, -8f, 0f).K("aL2", 0.95f, -26f, -8f, 0f).K("aL2", 1.08f, 2f, 0f, 0f).K("aL2", 1.95f, 2f, 0f, 0f)
				.K("aL3", 0.95f, -20f, 0f, 0f).K("aL3", 1.08f, -26f, 0f, 0f).K("aL3", 1.95f, -26f, 0f, 0f)
				.K("aL4", 0.6f, -30f, 0f, 0f).K("aL4", 1.0f, -30f, 0f, 0f).K("aL4", 1.08f, 4f, 0f, 0f).K("aL4", 1.95f, 2f, 0f, 0f)
				.K("aR1", 0.9f, 8f, -30f, 0f).K("aR1", 1.95f, 6f, -20f, 0f)
				.K("*", 0.95f, -11f, 0f, 5f, 0f, 0.10f, -0.22f).K("*", 1.08f, 9f, 0f, -4f, 0f, -0.14f, 0.20f).K("*", 1.95f, 6f, 0f, -3f, 0f, -0.12f, 0.16f), 1.08f),
			new MonsterAct("sweep", new MonsterClip(1.9f)
				.K("a?1", 0.6f, -8f, 52f, 0f).K("a?1", 0.85f, -10f, 60f, 0f).K("a?1", 1.0f, 0f, -34f, 0f).K("a?1", 1.3f, 0f, -36f, 0f)
				.K("a?2", 0.85f, 0f, 26f, 0f).K("a?2", 1.0f, 0f, -16f, 0f).K("a?2", 1.3f, 0f, -16f, 0f)
				.K("a?4", 0.6f, -30f, 0f, 0f).K("a?4", 0.88f, -32f, 0f, 0f).K("a?4", 1.0f, 4f, 0f, 0f)
				.K("*", 0.85f, -5f, 0f, 0f, 0f, 0.08f, -0.25f).K("*", 1.0f, 5f, 0f, 0f, 0f, -0.05f, 0.35f).K("*", 1.3f, 4f, 0f, 0f, 0f, -0.05f, 0.32f), 1.0f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, -7f, 0f, 5f, 0f, -0.08f, -0.12f).K("a?1", 0.12f, -14f, 12f, 0f),
		new MonsterClip(1.7f, true).K("*", 0.35f, -14f, 0f, 9f, 0f, 0.12f, -0.1f).K("*", 0.95f, 2f, 0f, -7f, 0f, -0.42f, 0f).K("*", 1.2f, 0f, 0f, -5f, 0f, -0.38f, 0f).K("*", 1.7f, 0f, 0f, -5f, 0f, -0.42f, 0f)
			.K("a?1", 0.4f, -40f, 25f, 0f).K("a?1", 1.05f, 2f, 26f, 0f).K("a?3", 1.05f, 4f, 12f, 0f).K("a?4", 0.4f, -30f, 0f, 0f).K("a?4", 1.7f, -12f, 0f, 0f).K("eye?", 1.2f, 40f, 30f, 0f))
		{
			body = Rig.Find("body"); eyeL = Rig.Find("eyeL"); eyeR = Rig.Find("eyeR"); jawL = Rig.Find("jawL"); jawR = Rig.Find("jawR"); claw = Rig.Find("aL4"); small = Rig.Find("aR4");
			for (int i = 0; i < 4; i++) foreach (string side in new[] { "L", "R" }) { int g = (i + (side == "L" ? 0 : 1)) % 2; Leg("l" + i + side + "1", "l" + i + side + "2", null, g * 0.5f + i * 0.07f, g, 0.22f); }
			StrideLength = 1.15f; StepSlack = 0.16f; TurnReach = 1.1f; SwingPart = 0.38f; Guard("aL1", "aL3"); Guard("aR1", "aR3"); Settles = false;
		}
		protected override void Pose(float dt)
		{
			float b = Wave(Time * 0.32f), go = Mathf.Clamp01(Speed / 1.2f);
			Rig.BodyShift += new Vector3(0f, 0.025f * b + 0.03f * go * Wave(Time * 3.1f), 0f); Rig.Add(body, 1.2f * b, 0f, 2.2f * go * Wave(Time * 1.55f));
			Look(gaze, dt, 30f, 18f, Rig.Bind[body], eyeL); Rig.Add(eyeR, gaze.Pitch, gaze.Yaw, 0f);
			Rig.Add(eyeL, 5f * Wave(Time * 0.41f), 0f, -4f * b); Rig.Add(eyeR, 5f * Wave(Time * 0.37f + 0.3f), 0f, 4f * b);
			float m = Wave(Time * 1.7f); Rig.Add(jawL, 0f, 8f * m, 0f); Rig.Add(jawR, 0f, 8f * m, 0f);
			float snap = Mathf.Max(0f, Wave(Time * 0.23f)) * Mathf.Max(0f, Wave(Time * 1.9f)); Rig.Add(claw, -20f * snap - 4f, 0f, 0f); Rig.Add(small, -26f * Mathf.Max(0f, Wave(Time * 0.31f + 0.5f)) * Mathf.Max(0f, Wave(Time * 2.3f)), 0f, 0f);
			Rig.Add(Rig.Find("aL1"), 3f * b, -2f * b, 0f); Rig.Add(Rig.Find("aR1"), 4f * Wave(Time * 0.32f + 0.2f), 2f * b, 0f);
		}
	}

	/// <summary>Tin lion: a fairground toy on its spring. The key turns while it goes, races before a charge, and stands still when it has run down.</summary>
	public sealed class LionMoves : MonsterMoves
	{
		readonly int key, neck, head, jaw, body; readonly Gaze gaze = new Gaze(); float turn; readonly Hanging tail;
		public LionMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("charge", new MonsterClip(3.0f)
				.K("*", 0.35f, 4f, 0f, 0f, 0f, -0.10f, -0.10f).K("*", 0.95f, 9f, 0f, 0f, 0f, -0.26f, -0.30f).K("*", 1.15f, -3f, 0f, 0f, 0f, 0.02f, 0.10f).K("*", 2.3f, 2f, 0f, 0f, 0f, -0.03f, 0.05f).K("*", 2.55f, -10f, 0f, 0f, 0f, -0.08f, -0.15f)
				.K("neck", 0.95f, -18f, 0f, 0f).K("neck", 1.2f, 14f, 0f, 0f).K("neck", 2.3f, 14f, 0f, 0f).K("head", 0.95f, 14f, 0f, 0f).K("head", 1.2f, -10f, 0f, 0f).K("head", 2.3f, -8f, 0f, 0f)
				.K("jaw", 0.8f, 10f, 0f, 0f).K("jaw", 1.15f, 32f, 0f, 0f).K("jaw", 2.2f, 30f, 0f, 0f).K("jaw", 2.35f, 0f, 0f, 0f), 1.05f),
			new MonsterAct("bite", new MonsterClip(1.45f)
				.K("neck", 0.54f, -26f, 0f, 0f).K("neck", 0.72f, -28f, 0f, 0f).K("neck", 0.84f, 22f, 0f, 0f).K("neck", 1.05f, 18f, 0f, 0f).K("head", 0.68f, -14f, 0f, 0f).K("head", 0.84f, 6f, 0f, 0f)
				.K("jaw", 0.61f, 34f, 0f, 0f).K("jaw", 0.78f, 36f, 0f, 0f).K("jaw", 0.86f, -4f, 0f, 0f).K("jaw", 1.1f, 0f, 0f, 0f)
				.K("*", 0.68f, -5f, 0f, 0f, 0f, -0.05f, -0.16f).K("*", 0.84f, 5f, 0f, 0f, 0f, 0f, 0.26f).K("*", 1.05f, 4f, 0f, 0f, 0f, 0f, 0.22f), 0.84f),
			new MonsterAct("unwound", new MonsterClip(5.2f)
				.K("neck", 0.6f, 14f, 0f, 0f).K("neck", 0.85f, 26f, 0f, 9f).K("neck", 4.3f, 27f, 0f, 9f).K("head", 0.9f, 8f, 0f, 12f).K("head", 4.3f, 8f, 0f, 12f).K("jaw", 1.0f, 22f, 0f, 0f).K("jaw", 4.2f, 24f, 0f, 0f)
				.K("*", 0.9f, 4f, 0f, 2f, 0f, -0.14f, 0f).K("*", 4.3f, 5f, 0f, 2f, 0f, -0.16f, 0f).K("*", 4.7f, -4f, 0f, 0f, 0f, 0.03f, 0f), 9f)
		},
		new MonsterClip(0.45f).K("*", 0.09f, -4f, 0f, 6f, 0f, -0.03f, -0.10f).K("neck", 0.1f, -14f, 10f, 0f).K("head", 0.12f, 0f, 14f, 0f),
		new MonsterClip(1.9f, true).K("*", 0.3f, 6f, 0f, 6f, 0f, -0.05f, 0f).K("*", 0.55f, 4f, 0f, -4f, 0f, -0.08f, 0f).K("*", 1.05f, 0f, 0f, 84f, 0.42f, 0.30f, 0f).K("*", 1.2f, 0f, 0f, 80f, 0.42f, 0.33f, 0f).K("*", 1.35f, 0f, 0f, 86f, 0.42f, 0.29f, 0f).K("*", 1.9f, 0f, 0f, 86f, 0.42f, 0.29f, 0f)
			.K("neck", 0.5f, 26f, 0f, 0f).K("neck", 1.2f, 10f, 0f, -14f).K("jaw", 1.1f, 26f, 0f, 0f).K("f?1", 1.2f, -18f, 0f, 0f).K("b?1", 1.2f, 14f, 0f, 0f).K("fL1", 1.3f, -18f, 0f, -14f))
		{
			key = Rig.Find("key"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); body = Rig.Find("body");
			Leg("bL1", "bL2", "bL3", 0f, 0, 0.13f); Leg("fL1", "fL2", "fL3", 0.5f, 1, 0.13f); Leg("bR1", "bR2", "bR3", 0.5f, 1, 0.13f); Leg("fR1", "fR2", "fR3", 0f, 0, 0.13f);
			StrideLength = 0.95f; StepSlack = 0.12f; Guard("neck", "head"); tail = new Hanging(Rig, new Vector3(0f, 1.86f, -1.02f), "tail1", "tail2", "tail3") { Stiff = 260f, Drag = 5f, Bend = 40f };
		}
		public override void Moved(Vector3 by) { base.Moved(by); tail.Moved(by); }
		protected override void Pose(float dt)
		{
			float spin = 40f + 120f * Mathf.Clamp01(Speed / 2f); if (Act == 0) spin = ActTime < 1.05f ? 1100f * Smooth(0.1f, 0.6f, ActTime) : 300f; if (Act == 2) spin = ActTime < 0.8f ? 90f * (1f - ActTime / 0.8f) : ActTime > 4.2f ? 420f : 0f; if (Dead) spin = 220f * Mathf.Max(0f, 1f - DeadTime);
			turn += spin * dt; float tick = Mathf.Floor(turn / 22.5f) * 22.5f, part = Mathf.Repeat(turn, 22.5f) / 22.5f; Rig.Add(key, 0f, tick + 22.5f * Smooth(0.35f, 1f, part), 0f);
			// it moves in little jerks, tooth by tooth
			float t = Mathf.Floor(Time * 7f) / 7f, live = Dead || Act == 2 && ActTime > 0.8f && ActTime < 4.2f ? 0f : 1f;
			Rig.Add(body, 0f, 0f, live * (0.6f * Wave(t * 0.7f) + 2.4f * Mathf.Clamp01(Speed / 1.5f) * Wave(Time * 1.6f))); Rig.BodyShift += new Vector3(0f, live * 0.02f * Mathf.Clamp01(Speed / 2f) * Wave(Time * 3.2f), 0f);
			if (live > 0f) { Look(gaze, dt, 55f, 25f, Rig.Bind[head], neck, head); Rig.Add(head, 0f, 3f * Wave(t * 0.31f), 2f * Wave(t * 0.43f)); Rig.Add(jaw, 3f + 5f * Mathf.Max(0f, Wave(t * 0.9f)), 0f, 0f); }
			LegWeight = Dead ? 1f - Smooth(0.45f, 0.95f, DeadTime) : 1f;
		}
		protected override void After(float dt) { if (!Dead || DeadTime < 0.6f) tail.Swing(this, dt); }
	}

	/// <summary>Frosthorn: heavy and slow; rears up and comes down, or hooks its horns up from the ground.</summary>
	public sealed class FrosthornMoves : MonsterMoves
	{
		readonly int hips, chest, neck, head, jaw; readonly Gaze gaze = new Gaze(); readonly Hanging tail; readonly MonsterLeg fl, fr;
		public FrosthornMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("stomp", new MonsterClip(2.5f)
				.K("*", 0.35f, 5f, 0f, 0f, 0f, -0.10f, -0.05f).K("*", 0.85f, -27f, 0f, 0f, 0f, 0.27f, -0.08f).K("*", 1.12f, -30f, 0f, 0f, 0f, 0.31f, -0.10f).K("*", 1.3f, 5f, 0f, 0f, 0f, -0.14f, 0.05f).K("*", 1.55f, 3f, 0f, 0f, 0f, -0.08f, 0.05f)
				.K("neck", 0.35f, 12f, 0f, 0f).K("neck", 1.05f, -14f, 0f, 0f).K("neck", 1.3f, 26f, 0f, 0f).K("neck", 1.8f, 16f, 0f, 0f).K("head", 1.05f, 18f, 0f, 0f).K("head", 1.35f, 0f, 0f, 0f).K("jaw", 0.9f, 22f, 0f, 0f).K("jaw", 1.3f, 26f, 0f, 0f)
				.K("f?1", 0.45f, 0f, 0f, 0f).K("f?1", 0.95f, -40f, 6f, 0f).K("f?1", 1.12f, -46f, 6f, 0f).K("f?1", 1.28f, 0f, 0f, 0f).K("f?2", 0.45f, 0f, 0f, 0f).K("f?2", 0.95f, 84f, 0f, 0f).K("f?2", 1.12f, 74f, 0f, 0f).K("f?2", 1.28f, 0f, 0f, 0f), 1.28f),
			new MonsterAct("toss", new MonsterClip(1.7f)
				.K("neck", 0.45f, 34f, -34f, 0f).K("neck", 0.68f, 38f, -40f, 0f).K("neck", 0.86f, -26f, 26f, 8f).K("neck", 1.1f, -20f, 24f, 6f).K("head", 0.6f, 20f, 0f, -14f).K("head", 0.86f, -28f, 10f, 14f).K("head", 1.1f, -20f, 8f, 10f)
				.K("chest", 0.65f, 6f, -8f, 0f).K("chest", 0.86f, -6f, 8f, 0f).K("*", 0.65f, 4f, 0f, 0f, 0f, -0.10f, -0.22f).K("*", 0.86f, -4f, 0f, 0f, 0f, 0.02f, 0.34f).K("*", 1.1f, -2f, 0f, 0f, 0f, 0f, 0.28f), 0.84f)
		},
		new MonsterClip(0.6f).K("*", 0.12f, -3f, 0f, 4f, 0f, -0.05f, -0.08f).K("neck", 0.14f, -14f, 12f, 0f).K("jaw", 0.12f, 24f, 0f, 0f),
		new MonsterClip(2.2f, true).K("*", 0.4f, -8f, 0f, -4f, 0f, 0f, 0f).K("*", 0.85f, 10f, 0f, 12f, 0f, -0.35f, 0f).K("*", 1.45f, 2f, 0f, 78f, 0.55f, 0.32f, 0f).K("*", 1.65f, 2f, 0f, 74f, 0.55f, 0.36f, 0f).K("*", 2.2f, 2f, 0f, 78f, 0.55f, 0.32f, 0f)
			.K("neck", 0.4f, -26f, 0f, 0f).K("neck", 1.5f, 20f, 0f, 12f).K("jaw", 0.5f, 28f, 0f, 0f).K("jaw", 2.2f, 14f, 0f, 0f).K("f?1", 1.5f, -24f, 0f, 0f).K("f?2", 1.5f, 40f, 0f, 0f).K("b?1", 1.5f, 12f, 0f, 0f))
		{
			hips = Rig.Find("hips"); chest = Rig.Find("chest"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw");
			Leg("bL1", "bL2", "bL3", 0f, 0, 0.15f); fl = Leg("fL1", "fL2", "fL3", 0.25f, 1, 0.15f); Leg("bR1", "bR2", "bR3", 0.5f, 2, 0.15f); fr = Leg("fR1", "fR2", "fR3", 0.75f, 3, 0.15f);
			StrideLength = 1.15f; StepSlack = 0.14f; SwingPart = 0.34f; Guard("neck", "head"); tail = new Hanging(Rig, new Vector3(0f, 0.70f, -1.16f), "tail1") { Stiff = 60f, Drag = 3f, Bend = 50f };
		}
		public override void Moved(Vector3 by) { base.Moved(by); tail.Moved(by); }
		protected override void Pose(float dt)
		{
			float b = Wave(Time * 0.22f), go = Mathf.Clamp01(Speed / 1.5f); Rig.Add(chest, 0.8f * b, 2.5f * go * Wave(Time * 0.75f), 0f); Rig.BodyShift += new Vector3(0f, 0.012f * b + 0.02f * go * Wave(Time * 1.5f), 0f);
			Rig.Add(hips, 0f, 0f, 1.6f * go * Wave(Time * 0.75f)); Look(gaze, dt, 40f, 22f, Rig.Bind[head], neck, head); Rig.Add(neck, 2.5f * Wave(Time * 0.22f + 0.2f) + 5f * go * Wave(Time * 1.5f), 0f, 0f); Rig.Add(jaw, 3f + 3f * b, 0f, 0f);
			float up = Act == 0 ? Smooth(0.45f, 0.75f, ActTime) * (1f - Smooth(1.16f, 1.28f, ActTime)) : 0f; fl.Free = fr.Free = up; LegWeight = Dead ? 1f - Smooth(0.7f, 1.3f, DeadTime) : 1f;
		}
		protected override void After(float dt) { tail.Swing(this, dt); }
	}

	/// <summary>Snapvine: rooted. Shut and low until someone is near, then up on its stalk; the vines on that side lash, the head snaps.</summary>
	public sealed class SnapvineMoves : MonsterMoves
	{
		readonly int[] stalk; readonly int root, head, up, down; readonly int[][] vines; readonly float[] side; readonly Gaze gaze = new Gaze(); float open, yaw0, turned; bool begun;
		public SnapvineMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("whip", new MonsterClip(2.1f)
				.K("s2", 0.7f, -14f, 0f, 0f).K("s2", 1.0f, 14f, 0f, 0f).K("s2", 1.3f, 10f, 0f, 0f).K("s4", 0.7f, -10f, 0f, 0f).K("s4", 1.0f, 8f, 0f, 0f).K("jawU", 0.7f, -14f, 0f, 0f).K("jawD", 0.7f, 10f, 0f, 0f), 1.02f),
			new MonsterAct("bite", new MonsterClip(1.7f)
				.K("s1", 0.6f, -16f, 0f, 0f).K("s1", 0.78f, -18f, 0f, 0f).K("s1", 0.92f, 40f, 0f, 0f).K("s1", 1.15f, 38f, 0f, 0f).K("s2", 0.75f, -22f, 0f, 0f).K("s2", 0.92f, 34f, 0f, 0f).K("s2", 1.15f, 32f, 0f, 0f)
				.K("s3", 0.75f, -6f, 0f, 0f).K("s3", 0.92f, -4f, 0f, 0f).K("s4", 0.75f, 18f, 0f, 0f).K("s4", 0.92f, -20f, 0f, 0f).K("s4", 1.15f, -18f, 0f, 0f).K("head", 0.75f, 14f, 0f, 0f).K("head", 0.92f, -24f, 0f, 0f).K("head", 1.15f, -20f, 0f, 0f)
				.K("jawU", 0.6f, -26f, 0f, 0f).K("jawU", 0.86f, -34f, 0f, 0f).K("jawU", 0.95f, 17f, 0f, 0f).K("jawU", 1.2f, 16f, 0f, 0f).K("jawD", 0.6f, 20f, 0f, 0f).K("jawD", 0.86f, 28f, 0f, 0f).K("jawD", 0.95f, -15f, 0f, 0f).K("jawD", 1.2f, -14f, 0f, 0f), 0.94f)
		},
		new MonsterClip(0.6f).K("s1", 0.1f, -12f, 0f, 8f).K("s3", 0.14f, -14f, 0f, -10f).K("jawU", 0.1f, -20f, 0f, 0f).K("jawD", 0.1f, 14f, 0f, 0f),
		new MonsterClip(2.2f, true).K("s1", 0.4f, -14f, 0f, 0f).K("s1", 1.5f, 30f, 0f, 14f).K("s2", 0.4f, -12f, 0f, 0f).K("s2", 1.5f, 52f, 0f, 12f).K("s3", 1.5f, 40f, 0f, 0f).K("s4", 1.5f, 26f, 0f, 0f).K("head", 0.4f, -20f, 0f, 0f).K("head", 1.6f, -16f, 0f, 18f).K("jawU", 0.4f, -30f, 0f, 0f).K("jawU", 1.8f, 10f, 0f, 0f).K("jawD", 0.4f, 24f, 0f, 0f).K("jawD", 1.8f, 6f, 0f, 0f))
		{
			root = Rig.Find("root"); head = Rig.Find("head"); up = Rig.Find("jawU"); down = Rig.Find("jawD"); stalk = new[] { Rig.Find("s1"), Rig.Find("s2"), Rig.Find("s3"), Rig.Find("s4") };
			string[] v = { "vA", "vB", "vC", "vD" }; vines = new int[4][]; side = new float[4];
			for (int i = 0; i < 4; i++) { vines[i] = new int[6]; for (int k = 0; k < 6; k++) vines[i][k] = Rig.Find(v[i] + (k + 1)); Vector3 d = Rig.Bind[vines[i][5]] - Rig.Bind[vines[i][0]]; side[i] = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; Guard(v[i] + "1", v[i] + "2", 0.03f); }
			Guard("s1", "s3"); Guard("s3", "head"); Settles = false;
		}
		protected override void Pose(float dt)
		{
			// its roots stay as they grew: only what is above them turns
			if (!begun) { begun = true; yaw0 = Yaw; } turned = Mathf.DeltaAngle(Yaw, yaw0); Rig.BodyTurn = Quaternion.Euler(0f, turned, 0f); Rig.BodyShift = new Vector3(0f, (GroundAt(At) - At.y) / Scale, 0f);
			open = Mathf.MoveTowards(open, Awake || Dead ? 1f : 0f, dt / (Awake ? 0.7f : 1.6f)); float o = open * open * (3f - 2f * open), shut = 1f - o, b = Wave(Time * 0.27f);
			Look(gaze, dt, 34f, 24f, Rig.Bind[head], stalk[3], head); Rig.Add(stalk[0], 0f, -turned, 0f);
			Rig.Add(stalk[0], 2f * b - 26f * shut, 0f, 3f * o * Wave(Time * 0.19f)); Rig.Add(stalk[1], 3f * Wave(Time * 0.27f + 0.15f) + 66f * shut, 0f, 0f); Rig.Add(stalk[2], 3f * Wave(Time * 0.27f + 0.3f) + 42f * shut, 0f, 2f * o * Wave(Time * 0.23f)); Rig.Add(stalk[3], 24f * shut, 0f, 0f); Rig.Add(head, 14f * shut, 0f, 0f);
			float gape = 4f + 5f * Wave(Time * 0.4f); Rig.Add(up, 17f * shut - gape * o * 0.6f, 0f, 0f); Rig.Add(down, -15f * shut + gape * o * 0.5f, 0f, 0f);
			for (int i = 0; i < 4; i++) Vine(i, o);
		}
		void Vine(int i, float o)
		{
			float azimuth = side[i] + turned, off = Mathf.DeltaAngle(azimuth, 0f); Vector3 d = Quaternion.Euler(0f, side[i], 0f) * Vector3.forward, across = Vector3.Cross(Vector3.up, d); // turning about 'across' lowers the tip
			bool lash = Act == 0 && !Dead && Mathf.Abs(off) < 100f; float t = ActTime, lift = 0f, swing = 0f, curl = 0f;
			if (lash)
			{
				float sign = off > 0f ? 1f : -1f, near = Mathf.Abs(off), a = Smooth(0f, 0.75f, t) * (1f - Smooth(0.86f, 1.02f, t)), z = Smooth(0.86f, 1.05f, t) * (1f - Smooth(1.35f, 2.0f, t));
				lift = -62f * a + 8f * z; curl = -26f * a + 4f * z; swing = -sign * 40f * a + sign * (near + 24f) * z;
			}
			float limp = Dead ? Smooth(0.5f, 1.6f, DeadTime) : 0f;
			for (int k = 0; k < 6; k++)
			{
				float w = 7f * o * Wave(Time * (0.31f + 0.04f * i) + i * 0.27f - k * 0.13f) * (1f - limp), y = 6f * o * Wave(Time * 0.23f + i * 0.4f - k * 0.1f) * (1f - limp);
				float lie = k == 0 ? 10f : k == 1 ? 12f : k == 3 ? -10f : 0f; // lying on the ground
				float bend = w + lie * Mathf.Max(1f - o, limp) + (k < 2 ? lift * 0.5f : curl * 0.8f), turn = y + (k == 0 ? swing * 0.7f : k < 4 ? swing * 0.1f : 0f);
				Rig.Turn[vines[i][k]] = Quaternion.AngleAxis(turn, Vector3.up) * Quaternion.AngleAxis(bend, across) * Rig.Turn[vines[i][k]];
			}
		}
	}

	/// <summary>Stone giant: a heap of rocks until it wakes; walks like something that weighs tons.</summary>
	public sealed class GiantMoves : MonsterMoves
	{
		readonly int pelvis, chest, head, jaw, a1L, a1R, a2L, a2R; readonly Gaze gaze = new Gaze(); float up; bool begun;
		public GiantMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("throw", new MonsterClip(2.9f)
				.K("chest", 0.65f, 40f, -14f, 0f).K("chest", 0.85f, 42f, -14f, 0f).K("chest", 1.45f, -20f, 0f, 0f).K("chest", 1.75f, 28f, 0f, 0f).K("chest", 2.1f, 24f, 0f, 0f).K("pelvis", 0.75f, 14f, 0f, 0f, 0f, -0.28f, 0f).K("pelvis", 1.45f, -6f, 0f, 0f, 0f, 0f, -0.1f).K("pelvis", 1.75f, 8f, 0f, 0f, 0f, -0.08f, 0.16f)
				.K("a?1", 0.7f, -74f, -18f, 0f).K("a?1", 0.88f, -78f, -24f, 0f).K("a?1", 1.35f, -158f, -8f, 0f).K("a?1", 1.52f, -172f, -8f, 0f).K("a?1", 1.76f, -70f, -10f, 0f).K("a?1", 2.1f, -36f, 0f, 0f).K("a?2", 0.8f, -14f, 0f, 0f).K("a?2", 1.45f, -44f, 0f, 0f).K("a?2", 1.76f, -8f, 0f, 0f)
				.K("head", 0.75f, 10f, 0f, 0f).K("head", 1.4f, 10f, 0f, 0f).K("jaw", 1.3f, 14f, 0f, 0f).K("jaw", 1.75f, 24f, 0f, 0f), 1.72f),
			new MonsterAct("pound", new MonsterClip(2.5f)
				.K("a?1", 0.8f, -150f, 14f, 0f).K("a?1", 1.05f, -166f, 14f, 0f).K("a?1", 1.24f, -100f, -8f, 0f).K("a?1", 1.8f, -98f, -8f, 0f).K("a?2", 0.9f, -40f, 0f, 0f).K("a?2", 1.24f, -4f, 0f, 0f).K("a?2", 1.8f, -4f, 0f, 0f)
				.K("chest", 0.95f, -16f, 0f, 0f).K("chest", 1.24f, 46f, 0f, 0f).K("chest", 1.8f, 44f, 0f, 0f).K("pelvis", 0.95f, -5f, 0f, 0f, 0f, 0f, -0.08f).K("pelvis", 1.24f, 16f, 0f, 0f, 0f, -0.30f, 0.05f).K("pelvis", 1.8f, 15f, 0f, 0f, 0f, -0.28f, 0.05f).K("head", 1.24f, -30f, 0f, 0f).K("head", 1.8f, -30f, 0f, 0f).K("jaw", 0.9f, 26f, 0f, 0f).K("jaw", 1.8f, 18f, 0f, 0f), 1.24f)
		},
		new MonsterClip(0.6f).K("chest", 0.12f, -8f, 10f, 0f).K("head", 0.14f, -10f, -14f, 0f).K("pelvis", 0.12f, 0f, 0f, 0f, 0f, -0.04f, -0.08f),
		new MonsterClip(2.6f, true).K("chest", 0.5f, -14f, 0f, 8f).K("head", 0.6f, -24f, 0f, 10f).K("pelvis", 0.6f, -4f, 0f, 0f, 0f, -0.10f, -0.1f).K("pelvis", 1.3f, 8f, 0f, 4f, 0f, -0.66f, -0.05f).K("pelvis", 2.0f, 34f, 0f, 6f, 0f, -0.80f, 0.12f).K("pelvis", 2.6f, 34f, 0f, 6f, 0f, -0.80f, 0.12f)
			.K("chest", 1.3f, 14f, 0f, 0f).K("chest", 2.0f, 44f, 0f, 6f).K("head", 1.4f, 12f, 0f, 0f).K("head", 2.1f, 24f, 0f, 14f).K("a?1", 0.6f, -30f, 20f, 14f).K("a?1", 1.35f, -26f, 0f, 16f).K("a?1", 2.0f, -64f, 10f, 16f).K("jaw", 0.5f, 22f, 0f, 0f).K("jaw", 2.6f, 14f, 0f, 0f))
		{
			pelvis = Rig.Find("pelvis"); chest = Rig.Find("chest"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); a1L = Rig.Find("aL1"); a1R = Rig.Find("aR1"); a2L = Rig.Find("aL2"); a2R = Rig.Find("aR2");
			Leg("lL1", "lL2", "lL3", 0f, 0, 0.26f); Leg("lR1", "lR2", "lR3", 0.5f, 1, 0.26f); StrideLength = 1.55f; SwingPart = 0.40f; StepSlack = 0.2f; TiltPart = 0.15f; TurnReach = 0.45f; Guard("aL1", "aL3"); Guard("aR1", "aR3");
		}
		protected override void Pose(float dt)
		{
			if (!begun) { begun = true; up = Awake ? 1f : 0f; } up = Mathf.MoveTowards(up, Awake || Dead ? 1f : 0f, dt / 1.7f); float o = up * up * (3f - 2f * up), low = 1f - o, b = Wave(Time * 0.17f) * o, go = Mathf.Clamp01(Speed / 0.9f) * o;
			float step = 0f; foreach (MonsterLeg l in Legs) if (l.Up) step = (l.Hip == Rig.Find("lL1") ? 1f : -1f) * Mathf.Sin(l.Air * Mathf.PI); sway = Mathf.Lerp(sway, step, Near(7f, dt));
			Rig.Shift[pelvis] += new Vector3(-0.07f * sway * go, 0.012f * b - 0.03f * go * (1f - Mathf.Abs(sway)) - 0.74f * low, -0.10f * low); Rig.Add(pelvis, 10f * low + 2f * go, 0f, 4f * sway * go); Rig.Add(chest, 1.5f * b + 36f * low + 4f * go, -9f * sway * go, -3f * sway * go);
			if (up > 0.6f) Look(gaze, dt, 50f, 24f, Rig.Bind[head], head); Rig.Add(head, 34f * low + 2f * b, 9f * sway * go, 0f); Rig.Add(jaw, 2f + 2f * b, 0f, 0f);
			Rig.Add(a1L, -20f * sway * go - 40f * low + 2f * b, -26f * low, 4f * b); Rig.Add(a1R, 20f * sway * go - 40f * low + 2f * b, 26f * low, -4f * b); Rig.Add(a2L, -10f * go - 34f * low, 0f, 0f); Rig.Add(a2R, -10f * go - 34f * low, 0f, 0f);
			Glow = 0.06f + 0.94f * o; if (Act >= 0) Glow = 1.5f; if (Dead) Glow = Mathf.Max(0f, 1f - DeadTime / 2f);
		}
		float sway;
	}
}
