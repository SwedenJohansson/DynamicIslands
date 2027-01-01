using System;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>How Q14 moves (see the spoiler doc of the storyline). No calls into Unity's engine: the sculpting program runs it too.</summary>
	public sealed class Q14Moves : MonsterMoves
	{
		readonly int waist, chest, head, jaw, a1L, a1R, a2L, a2R, a3L, mace, f1, f2; readonly Gaze gaze = new Gaze(); readonly Hanging cape; float pace, lean, warm = -1f, glow = 0.3f; bool left;

		/// <summary>What comes off it, and with which stage.</summary>
		sealed class Plate { public int Joint, Stage; public Vector3 Out; public float Since = -1f; public Vector3 From; public Quaternion Was, Falls; }
		readonly Plate[] plates; int shown;
		/// <summary>A test, or the tool: as if every piece were on it still, or gone (the stage it shows).</summary>
		public int Shows { get { return shown; } }

		static MonsterClip Arms(MonsterClip c) { return c; }

		public Q14Moves(MonsterShape s) : base(s, new[]
		{
			// 0 the staff comes down in front of it, and sticks a moment
			new MonsterAct("slam", new MonsterClip(2.45f)
				.K("waist", 0.75f, -7f, 0f, 0f).K("waist", 0.98f, -9f, 0f, 0f).K("waist", 1.15f, 20f, 0f, 0f).K("waist", 1.65f, 19f, 0f, 0f).K("chest", 0.75f, -13f, -10f, 0f).K("chest", 0.98f, -16f, -12f, 0f).K("chest", 1.15f, 33f, 6f, 0f).K("chest", 1.65f, 32f, 6f, 0f).K("head", 0.9f, 14f, 0f, 0f).K("head", 1.2f, -26f, 0f, 0f).K("head", 1.65f, -24f, 0f, 0f)
				.K("aR1", 0.75f, -92f, 0f, -6f).K("aR1", 0.98f, -102f, 0f, -6f).K("aR1", 1.15f, -70f, 14f, 0f).K("aR1", 1.65f, -70f, 14f, 0f).K("aR2", 0.75f, 12f, 0f, 0f).K("aR2", 1.15f, 46f, 0f, 0f).K("aR2", 1.65f, 46f, 0f, 0f).K("mace", 0.75f, -4f, 0f, 0f, 0f, 0.10f, 0f).K("mace", 0.98f, -10f, 0f, 0f, 0f, 0.10f, 0f).K("mace", 1.15f, 103f, 0f, 0f, 0f, 0.10f, 0f).K("mace", 1.65f, 103f, 0f, 0f, 0f, 0.10f, 0f)
				.K("aL1", 0.8f, 24f, 0f, 20f).K("aL1", 1.15f, 34f, 0f, 24f).K("aL1", 1.6f, 30f, 0f, 20f).K("jaw", 0.8f, 20f, 0f, 0f).K("jaw", 1.4f, 14f, 0f, 0f).K("*", 0.9f, -3f, 0f, 0f, 0f, 0.03f, 0f).K("*", 1.15f, 3f, 0f, 0f, 0f, 0.03f, 0.10f).K("*", 1.6f, 2f, 0f, 0f, 0f, 0.02f, 0.10f), 1.15f),
			// 1 a wide stroke from its staff's side
			new MonsterAct("sweep", new MonsterClip(2.0f)
				.K("*", 0.68f, 0f, -24f, 0f).K("*", 0.80f, 0f, -26f, 0f).K("*", 1.05f, 0f, 26f, 0f).K("*", 1.3f, 0f, 24f, 0f).K("waist", 0.7f, 10f, -22f, 0f).K("waist", 0.82f, 13f, -24f, 0f).K("waist", 1.05f, 16f, 30f, 0f).K("waist", 1.3f, 12f, 30f, 0f).K("chest", 0.7f, 16f, -32f, 0f).K("chest", 0.82f, 26f, -34f, 0f).K("chest", 1.05f, 30f, 36f, 0f).K("chest", 1.3f, 22f, 36f, 0f).K("head", 0.75f, -20f, 50f, 0f).K("head", 1.05f, -24f, -40f, 0f).K("head", 1.3f, -18f, -30f, 0f)
				.K("aR1", 0.7f, -46f, -26f, -8f).K("aR1", 0.95f, -44f, 10f, 0f).K("aR1", 1.3f, -40f, 20f, 0f).K("aR2", 0.7f, 44f, 0f, 0f).K("aR2", 1.3f, 40f, 0f, 0f).K("mace", 0.66f, 66f, 0f, 0f, 0f, 0.06f, 0f).K("mace", 0.95f, 62f, 0f, 0f, 0f, 0.06f, 0f).K("mace", 1.3f, 58f, 0f, 0f, 0f, 0.06f, 0f)
				.K("aL1", 0.7f, -20f, 0f, 22f).K("aL1", 1.05f, 30f, 0f, 34f).K("jaw", 0.9f, 16f, 0f, 0f), 0.95f),
			// 2 the staff on the ground, the claw points: a row of stones
			new MonsterAct("row", new MonsterClip(2.1f)
				.K("aR1", 0.65f, -38f, 0f, -10f).K("aR1", 0.85f, -40f, 0f, -10f).K("aR1", 1.0f, -10f, 0f, 0f).K("aR2", 0.65f, 24f, 0f, 0f).K("aR2", 1.0f, 8f, 0f, 0f).K("mace", 0.65f, 14f, 0f, 10f, 0f, 0.24f, 0f).K("mace", 0.85f, 16f, 0f, 10f, 0f, 0.26f, 0f).K("mace", 1.0f, 2f, 0f, 0f, 0f, -0.03f, 0f).K("mace", 1.5f, 2f, 0f, 0f, 0f, -0.03f, 0f)
				.K("aL1", 0.7f, -50f, -8f, 6f).K("aL1", 1.0f, -72f, -12f, 4f).K("aL1", 1.5f, -66f, -12f, 4f).K("aL2", 0.7f, -24f, 0f, 0f).K("aL2", 1.0f, 52f, 0f, 0f).K("aL2", 1.5f, 48f, 0f, 0f).K("fL1", 0.7f, 30f, 0f, 0f).K("fL1", 1.0f, -22f, 0f, 0f).K("fL1", 1.5f, -18f, 0f, 0f).K("fL2", 0.7f, 50f, 0f, 0f).K("fL2", 1.0f, -14f, 0f, 0f).K("fL2", 1.5f, -12f, 0f, 0f)
				.K("chest", 0.7f, -9f, -12f, 0f).K("chest", 1.0f, 10f, 12f, 0f).K("chest", 1.5f, 8f, 10f, 0f).K("head", 1.0f, 4f, -8f, 0f).K("head", 1.5f, 4f, -8f, 0f).K("jaw", 0.9f, 22f, 0f, 0f).K("jaw", 1.3f, 8f, 0f, 0f), 1.0f),
			// 3 the same, and there are three of them
			new MonsterAct("rows", new MonsterClip(2.3f)
				.K("aR1", 0.65f, -38f, 0f, -10f).K("aR1", 1.0f, -44f, 0f, -12f).K("aR1", 1.15f, -10f, 0f, 0f).K("aR2", 0.65f, 24f, 0f, 0f).K("aR2", 1.15f, 8f, 0f, 0f).K("mace", 0.65f, 14f, 0f, 10f, 0f, 0.24f, 0f).K("mace", 1.0f, 18f, 0f, 10f, 0f, 0.30f, 0f).K("mace", 1.15f, 2f, 0f, 0f, 0f, -0.03f, 0f).K("mace", 1.6f, 2f, 0f, 0f, 0f, -0.03f, 0f)
				.K("aL1", 0.7f, -40f, 60f, 20f).K("aL1", 1.15f, -78f, -34f, 6f).K("aL1", 1.6f, -72f, -30f, 6f).K("aL2", 0.7f, 10f, 0f, 0f).K("aL2", 1.15f, 56f, 0f, 0f).K("aL2", 1.6f, 50f, 0f, 0f).K("fL1", 0.7f, 20f, 0f, 0f).K("fL1", 1.15f, -28f, 0f, 0f).K("fL1", 1.6f, -22f, 0f, 0f).K("fL2", 1.15f, -16f, 0f, 0f).K("fL2", 1.6f, -14f, 0f, 0f)
				.K("chest", 0.7f, -11f, 22f, 0f).K("chest", 1.15f, 12f, -16f, 0f).K("chest", 1.6f, 9f, -12f, 0f).K("head", 0.7f, 0f, -18f, 0f).K("head", 1.15f, 0f, 14f, 0f).K("head", 1.6f, 0f, 10f, 0f).K("jaw", 1.0f, 24f, 0f, 0f).K("jaw", 1.5f, 8f, 0f, 0f), 1.15f),
			// 4 lifted off the board and set down on a marked place
			new MonsterAct("move", new MonsterClip(2.3f)
				.K("*", 0.42f, 5f, 0f, 0f, 0f, 0.06f, -0.08f).K("*", 0.68f, -6f, 0f, 0f, 0f, 0.14f, -0.05f).K("*", 0.95f, 2f, 0f, 0f, 0f, 1.55f, 0f).K("*", 1.08f, 5f, 0f, 0f, 0f, 1.35f, 0f).K("*", 1.24f, 0f, 0f, 0f, 0f, 0f, 0f).K("*", 1.38f, 4f, 0f, 2f, 0f, 0.05f, 0f).K("*", 1.55f, -2f, 0f, -1f, 0f, 0.03f, 0f).K("*", 1.75f, 0f, 0f, 0f)
				.K("waist", 0.45f, 10f, 0f, 0f).K("waist", 0.95f, -6f, 0f, 0f).K("waist", 1.26f, 14f, 0f, 0f).K("waist", 1.5f, 8f, 0f, 0f).K("chest", 0.45f, 16f, 0f, 0f).K("chest", 0.95f, -14f, 0f, 0f).K("chest", 1.28f, 26f, 0f, 0f).K("chest", 1.6f, 12f, 0f, 0f).K("head", 0.95f, 24f, 0f, 0f).K("head", 1.28f, -22f, 0f, 0f).K("head", 1.6f, -10f, 0f, 0f)
				.K("aR1", 0.5f, 16f, 0f, -10f).K("aR1", 0.95f, -70f, 0f, -30f).K("aR1", 1.26f, -6f, 0f, -12f).K("aR2", 0.95f, 10f, 0f, 0f).K("aR2", 1.26f, 18f, 0f, 0f).K("aL1", 0.5f, 20f, 0f, 14f).K("aL1", 0.95f, -60f, 0f, 50f).K("aL1", 1.26f, 24f, 0f, 30f).K("aL2", 0.95f, 30f, 0f, 0f).K("fL1", 0.95f, -24f, 0f, 0f).K("mace", 0.95f, 10f, 0f, 16f, 0f, 0.15f, 0f).K("mace", 1.26f, 4f, 0f, 0f, 0f, 0.05f, 0f).K("jaw", 0.9f, 26f, 0f, 0f).K("jaw", 1.3f, 6f, 0f, 0f), 1.24f),
			// 5 it calls them down
			new MonsterAct("call", new MonsterClip(3.0f)
				.K("waist", 0.8f, -8f, 0f, 0f).K("waist", 2.3f, -8f, 0f, 0f).K("chest", 0.8f, -18f, 0f, 0f).K("chest", 1.5f, -22f, 5f, 0f).K("chest", 2.3f, -18f, -5f, 0f).K("head", 0.8f, -26f, 0f, 0f).K("head", 2.3f, -24f, 0f, 0f).K("jaw", 0.7f, 30f, 0f, 0f).K("jaw", 2.2f, 24f, 0f, 0f)
				.K("aR1", 0.8f, -104f, 0f, -26f).K("aR1", 1.5f, -112f, 0f, -30f).K("aR1", 2.3f, -104f, 0f, -26f).K("aR2", 0.8f, 18f, 0f, 0f).K("aR2", 2.3f, 18f, 0f, 0f).K("mace", 0.8f, 106f, 0f, -8f).K("mace", 1.5f, 114f, 0f, 4f).K("mace", 2.3f, 106f, 0f, -8f)
				.K("aL1", 0.8f, -118f, 0f, 34f).K("aL1", 1.5f, -126f, 0f, 28f).K("aL1", 2.3f, -118f, 0f, 34f).K("aL2", 0.8f, 30f, 0f, 0f).K("aL2", 2.3f, 30f, 0f, 0f).K("fL1", 0.8f, -30f, 0f, 0f).K("fL1", 1.4f, 20f, 0f, 0f).K("fL1", 1.8f, -30f, 0f, 0f).K("fL1", 2.3f, 20f, 0f, 0f), 0.9f),
			// 6 once round itself, and four rows
			new MonsterAct("cross", new MonsterClip(2.35f)
				.K("*", 0.35f, 0f, -18f, 0f).K("*", 0.55f, 0f, 0f, 0f).K("*", 0.95f, 0f, 270f, 0f).K("*", 1.12f, 0f, 360f, 0f).K("*", 1.3f, 2f, 360f, 0f, 0f, 0.02f, 0f).K("*", 2.34f, 0f, 360f, 0f).K("*", 2.35f, 0f, 360f, 0f)
				.K("aR1", 0.45f, -50f, 0f, -44f).K("aR1", 0.95f, -56f, 0f, -52f).K("aR1", 1.15f, -8f, 0f, 0f).K("aR2", 0.45f, 30f, 0f, 0f).K("aR2", 0.95f, 34f, 0f, 0f).K("aR2", 1.15f, 6f, 0f, 0f).K("mace", 0.45f, 30f, 0f, 30f, 0f, 0.24f, 0f).K("mace", 0.95f, 34f, 0f, 34f, 0f, 0.28f, 0f).K("mace", 1.15f, 0f, 0f, 0f, 0f, -0.03f, 0f).K("mace", 1.6f, 0f, 0f, 0f, 0f, -0.03f, 0f)
				.K("aL1", 0.45f, -40f, 0f, 52f).K("aL1", 0.95f, -44f, 0f, 60f).K("aL1", 1.2f, 20f, 0f, 14f).K("aL2", 0.45f, 40f, 0f, 0f).K("aL2", 0.95f, 40f, 0f, 0f).K("chest", 0.5f, -10f, 0f, 0f).K("chest", 0.95f, -8f, 0f, 0f).K("chest", 1.15f, 18f, 0f, 0f).K("chest", 1.6f, 12f, 0f, 0f).K("head", 1.15f, -14f, 0f, 0f).K("jaw", 0.9f, 24f, 0f, 0f), 1.15f),
			// 7 the staff stands still: the board does it
			new MonsterAct("board", new MonsterClip(5.4f)
				.K("aR1", 0.45f, -46f, 0f, -14f).K("aR1", 0.68f, -8f, 0f, -12f).K("aR1", 4.6f, -8f, 0f, -12f).K("aR2", 0.45f, 26f, 0f, 0f).K("aR2", 0.68f, 6f, 0f, 0f).K("aR2", 4.6f, 6f, 0f, 0f).K("mace", 0.45f, 18f, 0f, 12f, 0f, 0.30f, 0f).K("mace", 0.68f, 0f, 0f, 10f, 0f, -0.03f, 0f).K("mace", 4.6f, 0f, 0f, 10f, 0f, -0.03f, 0f)
				.K("aL1", 0.45f, 10f, 0f, 16f).K("aL1", 1.0f, -36f, 0f, 46f).K("aL1", 2.0f, -46f, 0f, 40f).K("aL1", 3.1f, -36f, 0f, 48f).K("aL1", 4.5f, -42f, 0f, 42f).K("aL2", 1.0f, 30f, 0f, 0f).K("aL2", 4.5f, 30f, 0f, 0f).K("fL1", 1.0f, -26f, 0f, 0f).K("fL1", 2.1f, 24f, 0f, 0f).K("fL1", 2.5f, -26f, 0f, 0f).K("fL1", 3.5f, 24f, 0f, 0f).K("fL1", 3.9f, -26f, 0f, 0f).K("fL1", 4.7f, 20f, 0f, 0f)
				.K("chest", 0.45f, -8f, 0f, 0f).K("chest", 0.7f, 8f, 0f, 0f).K("chest", 1.2f, -8f, 0f, 0f).K("chest", 4.6f, -8f, 0f, 0f).K("head", 1.2f, -8f, 0f, 0f).K("head", 4.6f, -8f, 0f, 0f).K("jaw", 0.5f, 26f, 0f, 0f).K("jaw", 1.0f, 8f, 0f, 0f).K("jaw", 4.5f, 10f, 0f, 0f), 0.7f),
			// 8 two blows on the ground
			new MonsterAct("toll", new MonsterClip(2.7f)
				.K("*", 0.75f, -5f, 0f, 0f, 0f, 0.20f, 0f).K("*", 1.0f, 2f, 0f, 0f, 0f, 0f, 0f).K("*", 1.5f, -5f, 0f, 0f, 0f, 0.24f, 0f).K("*", 1.75f, 3f, 0f, 0f, 0f, 0f, 0f).K("*", 2.1f, 0f, 0f, 0f)
				.K("aR1", 0.7f, -56f, 0f, -12f).K("aR1", 1.0f, -6f, 0f, 0f).K("aR1", 1.5f, -62f, 0f, -14f).K("aR1", 1.75f, -4f, 0f, 0f).K("aR2", 0.7f, 28f, 0f, 0f).K("aR2", 1.0f, 6f, 0f, 0f).K("aR2", 1.5f, 30f, 0f, 0f).K("aR2", 1.75f, 6f, 0f, 0f).K("mace", 0.7f, 26f, 0f, 10f, 0f, 0.30f, 0f).K("mace", 1.0f, 2f, 0f, 0f, 0f, -0.02f, 0f).K("mace", 1.5f, 30f, 0f, 10f, 0f, 0.32f, 0f).K("mace", 1.75f, 0f, 0f, 0f, 0f, -0.02f, 0f)
				.K("aL1", 0.7f, -100f, 0f, 24f).K("aL1", 1.0f, 10f, 0f, 20f).K("aL1", 1.5f, -110f, 0f, 24f).K("aL1", 1.75f, 14f, 0f, 20f).K("aL2", 0.7f, 20f, 0f, 0f).K("aL2", 1.5f, 20f, 0f, 0f).K("chest", 0.7f, -14f, 0f, 0f).K("chest", 1.0f, 24f, 0f, 0f).K("chest", 1.5f, -16f, 0f, 0f).K("chest", 1.75f, 28f, 0f, 0f).K("chest", 2.1f, 10f, 0f, 0f).K("head", 0.7f, 10f, 0f, 0f).K("head", 1.0f, -20f, 0f, 0f).K("head", 1.5f, 10f, 0f, 0f).K("head", 1.75f, -22f, 0f, 0f).K("jaw", 1.4f, 26f, 0f, 0f), 1.0f, 1.75f),
			// 9 something has come off it, and it did not like that
			new MonsterAct("roar", new MonsterClip(2.9f)
				.K("*", 0.25f, -5f, 0f, 4f, 0f, 0.07f, -0.14f).K("*", 0.7f, 3f, 0f, -2f, 0f, 0.04f, -0.05f).K("*", 1.15f, -4f, 0f, 0f, 0f, 0.05f, 0f).K("*", 1.35f, 3f, 0f, 0f, 0f, 0.02f, 0f).K("waist", 0.25f, -10f, 12f, 0f).K("waist", 0.75f, 18f, 0f, 0f).K("waist", 1.3f, -8f, 0f, 0f).K("waist", 2.1f, -8f, 0f, 0f).K("chest", 0.25f, -16f, 14f, 6f).K("chest", 0.75f, 30f, 0f, 0f).K("chest", 1.3f, -22f, 0f, 0f).K("chest", 2.1f, -20f, 0f, 0f)
				.K("head", 0.25f, -14f, 10f, 10f).K("head", 0.75f, 16f, 0f, 0f).K("head", 1.3f, -18f, 0f, 0f).K("head", 2.1f, -16f, 8f, 0f).K("jaw", 0.9f, 6f, 0f, 0f).K("jaw", 1.3f, 36f, 0f, 0f).K("jaw", 2.1f, 34f, 0f, 0f).K("aR1", 0.25f, 10f, 0f, -16f).K("aR1", 0.75f, -20f, 20f, 0f).K("aR1", 1.3f, -40f, 0f, -52f).K("aR1", 2.1f, -38f, 0f, -50f).K("aR2", 1.3f, 24f, 0f, 0f).K("aR2", 2.1f, 24f, 0f, 0f).K("mace", 1.3f, 14f, 0f, 30f, 0f, 0.20f, 0f).K("mace", 2.1f, 14f, 0f, 30f, 0f, 0.20f, 0f)
				.K("aL1", 0.25f, 20f, 0f, 30f).K("aL1", 0.75f, -30f, -50f, 0f).K("aL1", 1.3f, -36f, 0f, 62f).K("aL1", 2.1f, -34f, 0f, 60f).K("aL2", 0.75f, -40f, 0f, 0f).K("aL2", 1.3f, 30f, 0f, 0f).K("aL2", 2.1f, 30f, 0f, 0f).K("fL1", 1.3f, -30f, 0f, 0f).K("fL1", 2.1f, -28f, 0f, 0f), 1.35f),
			// 10 the stroke, and the same way back
			new MonsterAct("sweeps", new MonsterClip(2.8f)
				.K("*", 0.68f, 0f, -24f, 0f).K("*", 0.80f, 0f, -26f, 0f).K("*", 1.05f, 0f, 30f, 0f).K("*", 1.45f, 0f, 36f, 0f).K("*", 1.80f, 0f, -22f, 0f).K("*", 2.05f, 0f, -20f, 0f).K("waist", 0.7f, 10f, -22f, 0f).K("waist", 0.82f, 13f, -24f, 0f).K("waist", 1.05f, 16f, 30f, 0f).K("waist", 1.45f, 14f, 32f, 0f).K("waist", 1.80f, 16f, -28f, 0f).K("waist", 2.05f, 12f, -26f, 0f).K("chest", 0.7f, 16f, -32f, 0f).K("chest", 0.82f, 26f, -34f, 0f).K("chest", 1.05f, 30f, 36f, 0f).K("chest", 1.45f, 26f, 40f, 0f).K("chest", 1.80f, 30f, -34f, 0f).K("chest", 2.05f, 22f, -32f, 0f).K("head", 0.75f, -20f, 50f, 0f).K("head", 1.05f, -24f, -40f, 0f).K("head", 1.45f, -22f, -56f, 0f).K("head", 1.80f, -22f, 40f, 0f).K("head", 2.05f, -16f, 30f, 0f)
				.K("aR1", 0.7f, -46f, -26f, -8f).K("aR1", 0.95f, -44f, 10f, 0f).K("aR1", 1.45f, -42f, 30f, 0f).K("aR1", 1.80f, -44f, -16f, -6f).K("aR1", 2.05f, -40f, -20f, -6f).K("aR2", 0.7f, 44f, 0f, 0f).K("aR2", 2.05f, 42f, 0f, 0f).K("mace", 0.66f, 66f, 0f, 0f, 0f, 0.06f, 0f).K("mace", 2.05f, 62f, 0f, 0f, 0f, 0.06f, 0f)
				.K("aL1", 0.7f, -20f, 0f, 22f).K("aL1", 1.05f, 30f, 0f, 34f).K("aL1", 1.80f, -20f, 0f, 26f).K("jaw", 0.9f, 16f, 0f, 0f).K("jaw", 1.7f, 22f, 0f, 0f), 0.95f, 1.70f)
		},
		new MonsterClip(0.45f).K("chest", 0.10f, -6f, 7f, 0f).K("head", 0.12f, -8f, -10f, 0f).K("waist", 0.10f, -3f, 0f, 0f).K("aL1", 0.12f, 6f, 0f, 8f),
		// it is a piece of a game, and falls like one
		new MonsterClip(3.4f, true).K("*", 0.35f, -4f, 0f, 3f, 0f, 0.06f, -0.06f).K("*", 0.8f, 2f, 0f, -5f, 0f, 0.07f, 0f).K("*", 1.25f, 0f, 0f, 12f, 0.10f, 0.14f, 0f).K("*", 1.85f, 0f, 0f, 84f, 0.74f, 0.70f, 0f).K("*", 2.05f, 0f, 0f, 79f, 0.72f, 0.72f, 0f).K("*", 2.3f, 0f, 0f, 85f, 0.74f, 0.70f, 0f).K("*", 3.4f, 0f, 0f, 85f, 0.74f, 0.70f, 0f)
			.K("chest", 0.35f, -18f, 0f, 0f).K("chest", 1.0f, 22f, 0f, 0f).K("chest", 1.9f, 6f, 0f, 6f).K("chest", 3.4f, 8f, 0f, 6f).K("head", 0.35f, -26f, 0f, 0f).K("head", 1.0f, 26f, 0f, 0f).K("head", 2.0f, 18f, 0f, 14f).K("head", 3.4f, 18f, 0f, 14f).K("jaw", 0.35f, 34f, 0f, 0f).K("jaw", 1.5f, 12f, 0f, 0f).K("jaw", 3.4f, 12f, 0f, 0f)
			.K("aL1", 0.35f, -40f, 0f, 46f).K("aL1", 1.0f, 10f, -30f, 0f).K("aL1", 1.9f, -36f, -20f, -14f).K("aL1", 3.4f, -36f, -20f, -14f).K("aL2", 1.0f, -40f, 0f, 0f).K("aL2", 1.9f, 34f, 0f, 0f).K("aL2", 3.4f, 34f, 0f, 0f).K("aR1", 0.35f, -30f, 0f, -40f).K("aR1", 1.0f, 8f, 0f, 0f).K("aR1", 1.9f, -58f, 20f, 0f).K("aR1", 3.4f, -58f, 20f, 0f).K("aR2", 1.9f, 40f, 0f, 0f).K("aR2", 3.4f, 40f, 0f, 0f).K("mace", 1.0f, 6f, 0f, 0f).K("mace", 1.9f, 34f, 0f, 10f).K("mace", 3.4f, 34f, 0f, 10f))
		{
			waist = Rig.Find("waist"); chest = Rig.Find("chest"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); a1L = Rig.Find("aL1"); a1R = Rig.Find("aR1"); a2L = Rig.Find("aL2"); a2R = Rig.Find("aR2"); a3L = Rig.Find("aL3"); mace = Rig.Find("mace"); f1 = Rig.Find("fL1"); f2 = Rig.Find("fL2");
			cape = Tail(46f, 5f, 42f, "cape1", "cape2", "cape3"); cape.Pull = new Vector3(0f, -11f, 0f);
			plates = new[] { Off("ps2", 2), Off("ps3", 2), Off("pbL", 2), Off("ps1", 3), Off("pbR", 3), Off("ptL", 3) };
		}

		Plate Off(string joint, int stage) { int j = Rig.Find(joint); Vector3 o = Rig.Bind[j]; o.y = 0f; return new Plate { Joint = j, Stage = stage, Out = o.normalized }; }

		public override void Moved(Vector3 by) { base.Moved(by); cape.Moved(by); foreach (Plate p in plates) p.From += by; }

		protected override void Pose(float dt)
		{
			float b = Wave(Time * 0.15f), go = Mathf.Clamp01((Speed - 0.05f) / 0.5f), busy = Act >= 0 ? 1f : 0f; warm = warm < 0f ? 0f : warm;
			// it goes as a heavy piece is moved: from one edge of its foot to the other, and each time it comes down
			float was = pace; pace += (Speed + Mathf.Abs(Turning) * Mathf.Deg2Rad * 0.35f) * dt / 1.15f; bool moves = go > 0.1f || Mathf.Abs(Turning) > 25f; if (moves && !Dead && Mathf.Floor(was * 2f) != Mathf.Floor(pace * 2f)) Stepped = true;
			float rock = Wave(pace) * 3.6f * Mathf.Max(go, Mathf.Clamp01((Mathf.Abs(Turning) - 15f) / 60f)) * (1f - busy); lean = Mathf.Lerp(lean, 3.2f * go * (1f - busy), Near(5f, dt));
			const float rim = 0.70f; if (!Dead) { Rig.BodyTurn = Quaternion.Euler(lean, 0f, rock); Rig.BodyShift = new Vector3(0f, rim * (Mathf.Sin(Mathf.Abs(rock) * Mathf.Deg2Rad) + Mathf.Sin(Mathf.Abs(lean) * Mathf.Deg2Rad)), 0f); }
			Rig.Add(waist, 2f * go, -2.5f * Wave(pace) * go, -rock * 0.6f); Rig.Add(chest, 1.4f * b + 3f * go, -2f * Wave(pace) * go, -rock * 0.5f);
			Look(gaze, dt, 58f, 24f, Rig.Bind[head], head); Rig.Add(head, 1.2f * b, 0f, -rock * 0.4f); Rig.Add(jaw, 1.5f + 1.5f * b, 0f, 0f);
			Rig.Add(a1L, -3f + 2f * b, 0f, 3f + 1.5f * b); Rig.Add(a2L, 10f + 3f * b, 0f, 0f); Rig.Add(a3L, 6f * Wave(Time * 0.11f), 0f, 4f * Wave(Time * 0.09f)); float f = 8f + 9f * Wave(Time * 0.23f) * (1f - busy); Rig.Add(f1, f, 0f, 0f); Rig.Add(f2, f * 1.3f, 0f, 0f);
			// (the staff: on the ground while it stands, carried while it goes)
			float held = Mathf.Max(go, busy); Rig.Add(a1R, 1.5f * b - 6f * go, 0f, 0f); Rig.Add(a2R, -1.5f * b, 0f, 0f); Rig.Shift[mace] += new Vector3(0f, -0.075f * (1f - held) + 0.05f * go, 0f); Rig.Add(mace, 5f * go, 0f, 0f);
			float want = Stage >= 3 ? 1.35f + 0.25f * Wave(Time * 0.8f) : Stage == 2 ? 0.75f + 0.12f * Wave(Time * 0.5f) : 0.28f + 0.06f * b; if (Act >= 0) want += 0.35f; if (HurtTime < 0.25f) want += 0.3f; if (Dead) want = Mathf.Max(0f, 1.1f - DeadTime / 2.6f);
			glow = Mathf.Lerp(glow, want, Near(Dead ? 4f : 7f, dt)); Glow = glow;
		}

		protected override void After(float dt)
		{
			Rig.Solve(); cape.Swing(this, dt, i => new Vector3(0.9f * Wave(Time * 0.21f + i * 0.13f), 0f, -0.7f - 0.5f * Wave(Time * 0.17f + i * 0.2f)));
			// what has come off lies where it fell a while, and sinks
			if (!left) { left = true; shown = Stage; foreach (Plate p in plates) if (p.Stage <= Stage) p.Since = 99f; }
			else if (shown != Stage) { shown = Stage; foreach (Plate p in plates) { if (p.Stage > Stage) p.Since = -1f; else if (p.Since < 0f) Breaks(p); } }
			foreach (Plate p in plates) if (p.Since >= 0f) { p.Since += dt; Falls(p); }
		}

		void Breaks(Plate p)
		{
			p.Since = 0f; p.From = ToWorld(Rig.P[p.Joint]); p.Was = Facing * Rig.R[p.Joint]; p.Out = Rig.P[p.Joint]; p.Out.y = 0f; p.Out = Facing * (p.Out.sqrMagnitude > 0.001f ? p.Out.normalized : Vector3.forward);
			p.Falls = Quaternion.AngleAxis(105f, Vector3.Cross(Vector3.up, p.Out)) * Quaternion.AngleAxis(p.Joint * 37f % 50f - 25f, Vector3.up);
		}

		void Falls(Plate p)
		{
			const float fall = 5.8f, up = 1.5f, off = 1.5f; float t = p.Since; Vector3 at; Quaternion turn;
			if (t > 7f) { at = ToWorld(Vector3.zero) + Vector3.down * 60f * Scale; turn = Quaternion.identity; }
			else
			{
				float ground = GroundAt(p.From + p.Out * off * Scale), high = Mathf.Max(0.05f, (p.From.y - ground) / Scale - 0.06f), land = (up + Mathf.Sqrt(up * up + 2f * fall * high)) / fall, q = Mathf.Min(t, land);
				at = p.From + (p.Out * off * q / land + Vector3.up * (up * q - 0.5f * fall * q * q)) * Scale; turn = Quaternion.Slerp(Quaternion.identity, p.Falls, q / land) * p.Was;
				if (t > land) { float h = t - land; at += Vector3.up * (0.10f * Mathf.Abs(Mathf.Sin(Mathf.Min(h, 0.5f) * 6.2832f)) * Mathf.Max(0f, 1f - 2f * h)) * Scale; }
				if (t > 5f) at += Vector3.down * (t - 5f) * 0.35f * Scale;
			}
			int j = p.Joint, up1 = Rig.Parent[j]; Rig.Shift[j] = Quaternion.Inverse(Rig.R[up1]) * (ToOwn(at) - Rig.P[up1]) - Rig.Arm[j]; Rig.Hold(j, Quaternion.Inverse(Facing) * turn);
		}
	}
}
