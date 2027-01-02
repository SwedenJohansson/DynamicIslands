using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>Mosasaur: swims like an eel with a shark's tail, steers with its paddles; lunges from afar, bites and rolls, or sweeps the whole tail round.</summary>
	public sealed class MosasaurMoves : DeepMoves
	{
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Side, From = 6.5f, To = 12f, Locks = 0.35f, GoFrom = 1.2f, GoTo = 2.2f, GoSpeed = 13f, Radius = 0.60f, Limbs = new[] { "head 0 -.05 3.1", "head 0 -.05 2.6" } },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, From = 2.8f, To = 4.9f, Radius = 0.55f, For = 0.26f, Limbs = new[] { "head 0 -.05 3.25", "head 0 -.05 2.7", "head 0 0 2.1" } },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Up, Round = true, From = 2.4f, To = 5.4f, Locks = 0.9f, Radius = 0.62f, For = 0.42f, Limbs = new[] { "fin 0 0 -5.2", "fin 0 0 -4.6", "s5 0 0 -4.0", "s4 0 0 -3.4", "s3 0 0 -2.7", "s2 0 0 -2.0" } },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Side, Rage = true, From = 3.4f, To = 8.5f, Locks = 0.85f, GoFrom = 1.2f, GoTo = 2.9f, GoSpeed = 5f, Radius = 0.58f, For = 0.56f, Limbs = new[] { "head 0 -.05 3.25", "head 0 -.05 2.7", "head 0 0 2.1" } }
		};
		readonly int neck, head, jaw, pL, pR, qL, qR, vL, vR, wL, wR; readonly int[] back;
		public MosasaurMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("lunge", new MonsterClip(3.5f).K("*", 0.7f, 0f, 0f, 0f, 0f, 0f, -0.5f).K("*", 1.14f, 3f, 0f, 0f, 0f, 0f, -0.85f).K("*", 1.34f, 0f, 0f, 0f, 0f, 0f, 0.35f).K("*", 2.2f, 0f, 0f, 0f).K("*", 2.45f, 0f, 9f, 24f, 0f, 0f, 0.2f).K("*", 2.8f, 0f, -6f, -12f)
				.K("neck", 1.0f, -10f, 16f, 0f).K("neck", 1.3f, 2f, 0f, 0f).K("neck", 2.2f, 0f, 0f, 0f).K("neck", 2.45f, 4f, 14f, 0f).K("neck", 2.75f, 2f, -12f, 0f).K("head", 1.0f, 2f, -20f, 0f).K("head", 1.3f, -16f, 0f, 0f).K("head", 2.14f, -14f, 0f, 0f).K("head", 2.28f, 6f, 0f, 0f).K("head", 2.5f, 2f, 14f, 0f).K("head", 2.8f, 2f, -12f, 0f).K("jaw", 1.0f, 12f, 0f, 0f).K("jaw", 1.3f, 38f, 0f, 0f).K("jaw", 2.14f, 36f, 0f, 0f).K("jaw", 2.28f, -3f, 0f, 0f).K("jaw", 2.9f, 0f, 0f, 0f)
				.K("s1", 1.05f, 0f, -12f, 0f).K("s2", 1.08f, 0f, 22f, 0f).K("s3", 1.1f, 0f, 26f, 0f).K("s4", 1.12f, 0f, -20f, 0f).K("s5", 1.14f, 0f, -24f, 0f).K("s1", 1.4f, 0f, 0f, 0f).K("s2", 1.42f, 0f, 0f, 0f).K("s3", 1.45f, 0f, 0f, 0f).K("s4", 1.47f, 0f, 0f, 0f).K("s5", 1.5f, 0f, 0f, 0f).K("p?", 1.1f, 0f, -12f, -26f).K("p?", 1.4f, 0f, 46f, 8f).K("p?", 2.2f, 0f, 42f, 6f).K("v?", 1.4f, 0f, 40f, 6f).K("v?", 2.2f, 0f, 36f, 6f), 1.2f),
			new MonsterAct("roll", new MonsterClip(2.9f).K("*", 0.6f, 0f, 14f, 0f, 0f, 0f, -0.45f).K("*", 1.0f, 0f, 18f, 0f, 0f, 0f, -0.75f).K("*", 1.22f, 0f, 0f, 0f, 0f, 0f, 1.35f).K("*", 1.9f, 0f, 0f, 0f, 0f, 0f, 1.10f).K("*", 2.4f, 0f, 0f, 0f, 0f, 0f, 0.4f)
				.K("neck", 1.0f, -12f, 18f, 0f).K("neck", 1.22f, 4f, -4f, 0f).K("neck", 1.8f, 0f, 0f, 0f).K("head", 1.0f, -12f, -14f, 0f).K("head", 1.22f, 6f, 0f, 0f).K("head", 1.9f, 4f, 0f, 0f).K("jaw", 0.6f, 14f, 0f, 0f).K("jaw", 1.06f, 40f, 0f, 0f).K("jaw", 1.25f, 4f, 0f, 0f).K("jaw", 1.9f, 4f, 0f, 0f).K("jaw", 2.05f, 16f, 0f, 0f).K("s1", 1.0f, 0f, -14f, 0f).K("s2", 1.02f, 0f, -18f, 0f).K("s3", 1.05f, 0f, 16f, 0f).K("s4", 1.08f, 0f, 24f, 0f).K("s1", 1.35f, 0f, 9f, 0f).K("s2", 1.38f, 0f, 12f, 0f).K("s3", 1.42f, 0f, -12f, 0f).K("s4", 1.48f, 0f, -18f, 0f)
				.K("p?", 1.0f, 0f, -8f, -22f).K("p?", 1.3f, 0f, 40f, 4f).K("p?", 2.0f, 0f, 36f, 4f).K("v?", 1.35f, 0f, 36f, 4f).K("v?", 2.0f, 0f, 30f, 4f), 1.12f, 1.52f),
			new MonsterAct("tail", new MonsterClip(3.2f).K("*", 0.9f, 0f, 22f, -8f).K("*", 1.05f, 0f, 24f, -10f).K("*", 1.5f, 0f, 0f, 20f).K("*", 2.1f, 0f, 0f, 8f).K("neck", 0.9f, 0f, 16f, 0f).K("neck", 1.4f, 0f, -22f, 0f).K("neck", 2.0f, 0f, -6f, 0f).K("head", 0.9f, 0f, 18f, 0f).K("head", 1.4f, 0f, -24f, 0f).K("head", 2.0f, 0f, -6f, 0f).K("s1", 0.95f, 0f, 10f, 0f).K("s2", 0.98f, 0f, 14f, 0f).K("s3", 1.0f, 0f, 16f, 0f).K("s4", 1.02f, 0f, 16f, 0f).K("s5", 1.05f, 0f, 14f, 0f)
				.K("s1", 1.45f, 0f, -8f, 0f).K("s2", 1.5f, 0f, -11f, 0f).K("s3", 1.54f, 0f, -12f, 0f).K("s4", 1.58f, 0f, -12f, 0f).K("s5", 1.62f, 0f, -10f, 0f).K("s1", 2.0f, 0f, 8f, 0f).K("s2", 2.05f, 0f, 12f, 0f).K("s3", 2.1f, 0f, 14f, 0f).K("s4", 2.15f, 0f, 14f, 0f).K("s5", 2.2f, 0f, 12f, 0f).K("jaw", 0.9f, 20f, 0f, 0f).K("jaw", 1.8f, 12f, 0f, 0f), 1.40f),
			new MonsterAct("rampage", new MonsterClip(4.0f).K("*", 0.45f, -12f, 0f, 0f, 0f, 0f, -0.4f).K("*", 1.0f, -16f, 0f, 0f, 0f, 0f, -0.6f).K("*", 1.3f, 0f, -12f, -14f, 0f, 0f, 0.1f).K("*", 1.85f, 0f, 12f, 14f).K("*", 2.4f, 0f, -12f, -14f).K("*", 2.95f, 0f, 6f, 8f).K("*", 3.4f, 0f, 0f, 0f)
				.K("neck", 0.9f, -14f, 0f, 0f).K("neck", 1.3f, 2f, -9f, 0f).K("neck", 1.85f, 2f, 9f, 0f).K("neck", 2.4f, 2f, -9f, 0f).K("neck", 2.95f, 0f, 5f, 0f).K("head", 0.9f, -20f, 0f, 0f).K("head", 1.3f, -4f, -8f, 0f).K("head", 1.85f, -4f, 8f, 0f).K("head", 2.4f, -4f, -8f, 0f).K("head", 3.0f, 0f, 0f, 0f)
				.K("jaw", 0.5f, 34f, 0f, 0f).K("jaw", 1.05f, 40f, 0f, 0f).K("jaw", 1.34f, -3f, 0f, 0f).K("jaw", 1.66f, 36f, 0f, 0f).K("jaw", 1.90f, -3f, 0f, 0f).K("jaw", 2.2f, 36f, 0f, 0f).K("jaw", 2.45f, -3f, 0f, 0f).K("jaw", 2.75f, 26f, 0f, 0f).K("jaw", 2.98f, -2f, 0f, 0f).K("p?", 1.0f, 0f, -12f, -24f).K("p?", 1.4f, 0f, 24f, 4f).K("p?", 2.8f, 0f, 20f, 4f), 1.30f, 1.85f, 2.40f)
		},
		new MonsterClip(0.6f).K("*", 0.12f, -4f, 8f, 14f, 0f, 0f, -0.2f).K("neck", 0.12f, -8f, 14f, 0f).K("head", 0.12f, -6f, 18f, 0f).K("jaw", 0.1f, 28f, 0f, 0f).K("s2", 0.16f, 0f, -12f, 0f).K("s3", 0.2f, 0f, -14f, 0f).K("s4", 0.24f, 0f, -16f, 0f),
		new MonsterClip(4.4f, true).K("*", 0.7f, -16f, 8f, 24f).K("*", 2.0f, 8f, 0f, 92f).K("*", 3.5f, 2f, 0f, 156f).K("*", 4.4f, 0f, 0f, 164f).K("neck", 0.6f, -14f, 16f, 0f).K("neck", 3.2f, 0f, -8f, 0f).K("head", 0.6f, -12f, 18f, 0f).K("head", 3.2f, 0f, -10f, 0f).K("jaw", 0.5f, 36f, 0f, 0f).K("jaw", 3.4f, 14f, 0f, 0f).K("s1", 3.0f, 0f, 7f, 0f).K("s2", 0.7f, 0f, -14f, 0f).K("s2", 3.1f, 0f, 10f, 0f).K("s3", 0.8f, 0f, -16f, 0f).K("s3", 3.2f, 0f, 12f, 0f).K("s4", 0.9f, 0f, -18f, 0f).K("s4", 3.4f, 0f, 14f, 0f).K("s5", 3.6f, 0f, 14f, 0f).K("p?", 3f, 0f, 14f, 22f).K("v?", 3f, 0f, 10f, 20f))
		{ neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); pL = Rig.Find("pL"); pR = Rig.Find("pR"); qL = Rig.Find("qL"); qR = Rig.Find("qR"); vL = Rig.Find("vL"); vR = Rig.Find("vR"); wL = Rig.Find("wL"); wR = Rig.Find("wR"); back = Row("s1", "s2", "s3", "s4", "s5", "fin"); CurveShare = 0.5f; CurveMost = 70f; }
		protected override void Pose(float dt)
		{
			Swims(dt, 0.24f, 0.20f, 4.2f); float quick = Mathf.Max(In(0, 1.15f, 1.4f, 2.1f, 2.6f), In(3, 1.15f, 1.4f, 2.7f, 3.2f)); Swim += dt * 1.5f * quick; float a = Mathf.Lerp(3.5f, 6f, Mathf.Max(Go, quick)); if (Act == 1 || Act == 2) a *= 0.4f;
			Beat(back, a, a * 0.42f, 0.13f); Rig.BodyTurn = Rig.BodyTurn * Quaternion.Euler(0f, -0.6f * a * Wave(Swim + 0.06f) * Live, 0f);
			// holding on, it turns twice round its own length; for the tail the whole animal goes round
			if (Act == 1 && !Dead) Rig.BodyTurn = Rig.BodyTurn * Quaternion.Euler(0f, 0f, 720f * Smooth(1.16f, 2.25f, ActTime)); if (Act == 2 && !Dead) Rig.BodyTurn = Quaternion.Euler(0f, -360f * Smooth(0.92f, 2.1f, ActTime), 0f) * Rig.BodyTurn;
			Rig.Add(neck, 0f, 0.5f * a * Wave(Swim + 0.2f) * Live + 0.22f * Curve, 0f); Rig.Add(head, 0f, 0.5f * a * Wave(Swim + 0.3f) * Live + 0.14f * Curve, 0f); if (!Dead && Act < 0) Look(Eyes, dt, 40f, 22f, Rig.Bind[neck], neck, head); Rig.Add(jaw, (2f + 2f * Wave(Time * 0.3f)) * Live, 0f, 0f);
			// the paddles: slow strokes at rest, laid back at speed
			float f = Live * Mathf.Lerp(12f, 4f, Go), w = Time * 0.3f, back1 = 26f * Go, trim = Mathf.Clamp(Dive * 0.4f, -18f, 18f) * Live; for (int i = 0; i < 2; i++) { float q = i == 0 ? 1f : -1f; Rig.Add(i == 0 ? pL : pR, -trim - 0.8f * f * Wave(w + 0.25f), q * back1, q * f * Wave(w) + 0.3f * Bank); Rig.Add(i == 0 ? qL : qR, 0f, 0f, q * 0.9f * f * Wave(w - 0.14f)); Rig.Add(i == 0 ? vL : vR, trim - 0.6f * f * Wave(w + 0.75f), q * back1 * 0.8f, q * 0.8f * f * Wave(w + 0.5f) + 0.2f * Bank); Rig.Add(i == 0 ? wL : wR, 0f, 0f, q * 0.7f * f * Wave(w + 0.36f)); }
		}
	}

	/// <summary>Plesiosaur: flies with four wings; draws its long neck back into a bend and strikes out three times, each time where its prey is then; beats up a wall of water.</summary>
	public sealed class PlesiosaurMoves : DeepMoves
	{
		static readonly float[] Strikes = { 1.10f, 1.85f, 2.60f };
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Side, From = 3.3f, To = 5.3f, Locks = 0.36f, Lead = 0.75f, Aimed = true, Radius = 0.40f, For = 0.20f, Limbs = new[] { "head 0 .25 4.75", "head 0 .27 4.35", "n8 0 .26 3.9", "n7 0 .24 3.5" } },
			new DeepBlow { Shape = DeepShape.Wave, Away = DeepAway.Side, Lead = 0.45f, From = 3f, To = 8.5f, Locks = 0.7f, Ahead = 11f, Speed = 7.5f, Radius = 1.3f },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, Round = true, From = 1.3f, To = 4f, Radius = 0.66f, For = 0.55f, Limbs = new[] { "qL 1.95 -.38 .05", "qL 1.45 -.33 .3", "wL 1.5 -.35 -1.3", "qR -1.95 -.38 .05", "qR -1.45 -.33 .3", "wR -1.5 -.35 -1.3", "t3 0 .06 -2.9", "t2 0 .05 -2.2" } }
		};
		readonly int head, jaw; readonly int[] neck; readonly int[,] wing = new int[4, 2]; readonly int[] tail; float beat, y1, p1; 
		public PlesiosaurMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("strike", new MonsterClip(3.6f).K("*", 0.9f, -4f, 0f, 0f, 0f, 0f, -0.3f).K("*", 1.14f, 2f, 0f, 0f, 0f, 0f, 0.45f).K("*", 1.6f, -3f, 0f, 0f, 0f, 0f, 0.35f).K("*", 1.89f, 2f, 0f, 0f, 0f, 0f, 1.0f).K("*", 2.35f, -3f, 0f, 0f, 0f, 0f, 0.85f).K("*", 2.64f, 2f, 0f, 0f, 0f, 0f, 1.45f).K("*", 3.0f, 0f, 0f, 0f, 0f, 0f, 0.9f)
				.K("jaw", 0.8f, 10f, 0f, 0f).K("jaw", 1.06f, 42f, 0f, 0f).K("jaw", 1.17f, 0f, 0f, 0f).K("jaw", 1.5f, 10f, 0f, 0f).K("jaw", 1.81f, 42f, 0f, 0f).K("jaw", 1.92f, 0f, 0f, 0f).K("jaw", 2.25f, 10f, 0f, 0f).K("jaw", 2.56f, 42f, 0f, 0f).K("jaw", 2.67f, 0f, 0f, 0f), Strikes),
			new MonsterAct("wave", new MonsterClip(3.0f).K("*", 0.8f, -26f, 0f, 0f, 0f, 0.1f, -0.2f).K("*", 1.25f, -34f, 0f, 0f, 0f, 0.2f, -0.3f).K("*", 1.5f, 10f, 0f, 0f, 0f, 0f, -0.5f).K("*", 1.9f, 4f, 0f, 0f, 0f, 0f, -0.6f).K("*", 2.4f, 0f, 0f, 0f, 0f, 0f, -0.25f).K("jaw", 1.2f, 24f, 0f, 0f).K("jaw", 1.9f, 6f, 0f, 0f), 1.42f),
			new MonsterAct("whirl", new MonsterClip(2.9f).K("*", 0.6f, 0f, 20f, 10f, 0f, 0f, -0.1f).K("*", 1.0f, 0f, 30f, 16f, 0f, 0f, -0.15f).K("*", 1.25f, 0f, 0f, -14f, 0f, 0f, 0.2f).K("*", 1.9f, 0f, 0f, -8f).K("t1", 1.0f, 0f, 14f, 0f).K("t2", 1.02f, 0f, 16f, 0f).K("t3", 1.05f, 0f, 16f, 0f).K("t1", 1.4f, 0f, -8f, 0f).K("t2", 1.45f, 0f, -10f, 0f).K("t3", 1.5f, 0f, -10f, 0f).K("jaw", 0.9f, 22f, 0f, 0f).K("jaw", 1.9f, 4f, 0f, 0f), 1.14f)
		},
		new MonsterClip(0.6f).K("*", 0.12f, -3f, 8f, 12f, 0f, 0f, -0.2f).K("n2", 0.12f, -10f, 8f, 0f).K("n4", 0.14f, -12f, 8f, 0f).K("n6", 0.18f, 16f, 6f, 0f).K("head", 0.2f, 12f, 0f, 0f).K("jaw", 0.1f, 30f, 0f, 0f).K("p?", 0.14f, 0f, 0f, 16f).K("v?", 0.18f, 0f, 0f, 14f),
		new MonsterClip(4.2f, true).K("*", 0.7f, -12f, 0f, 14f).K("*", 2.0f, 6f, 0f, 30f).K("*", 4.2f, 0f, 0f, 14f).K("n1", 0.8f, -12f, 4f, 0f).K("n3", 0.9f, -14f, 6f, 0f).K("n5", 1.0f, 10f, 8f, 0f).K("head", 0.9f, -14f, 0f, 0f).K("jaw", 0.6f, 34f, 0f, 0f).K("n1", 3.4f, 5f, 9f, 0f).K("n2", 3.4f, 4f, 12f, 0f).K("n3", 3.5f, 2f, 14f, 0f).K("n4", 3.6f, 0f, 12f, 0f).K("n5", 3.7f, 0f, 9f, 0f).K("n6", 3.8f, 0f, 7f, 0f).K("head", 3.9f, 4f, 8f, 40f).K("jaw", 3.6f, 14f, 0f, 0f).K("p?", 3.2f, 0f, 14f, 4f).K("v?", 3.4f, 0f, 14f, 3f))
		{
			head = Rig.Find("head"); jaw = Rig.Find("jaw"); neck = Row("n1", "n2", "n3", "n4", "n5", "n6", "n7", "n8"); tail = Row("t1", "t2", "t3"); string[] w = { "pL", "pR", "vL", "vR", "qL", "qR", "wL", "wR" }; for (int i = 0; i < 4; i++) { wing[i, 0] = Rig.Find(w[i]); wing[i, 1] = Rig.Find(w[i + 4]); } BankShare = 0.32f; CurveShare = 0.2f;
		}
		/// <summary>How far its neck is thrown out (0: drawn back into its bend, 1: straight at its prey).</summary>
		static float Out(float t) { float o = 0f; foreach (float h in Strikes) o = Mathf.Max(o, Smooth(h - 0.13f, h + 0.05f, t) * (1f - Smooth(h + 0.18f, h + 0.50f, t))); return o; }
		protected override void Pose(float dt)
		{
			Swims(dt, 0.2f, 0.12f, 4f); beat += dt * Live * (0.22f + 0.11f * Speed); Beat(tail, 3f, 2f, 0.15f, 0.5f); float quick = Mathf.Lerp(20f, 30f, Go) * (Act >= 0 ? 0.5f : 1f) * Live, heave = In(1, 0.3f, 1.2f, 1.28f, 1.46f), fling = In(1, 1.28f, 1.5f, 1.9f, 2.6f);
			// four wings: the fore pair strokes down while the hind pair rises, each turning its edge into the stroke
			for (int i = 0; i < 4; i++)
			{
				float q = i % 2 == 0 ? 1f : -1f, u = beat + (i > 1 ? 0.42f : 0f), up = (i > 1 ? 0.8f : 1f) * quick, trim = Mathf.Clamp(Dive * 0.3f, -14f, 14f) * Live, lift = 46f * heave - 52f * fling; if (i > 1) lift *= 0.7f;
				Rig.Add(wing[i, 0], -trim - 0.55f * up * Wave(u + 0.25f) - 24f * fling, q * (6f * Go + 4f * Wave(u + 0.25f) - 18f * heave - 30f * fling), q * (up * Wave(u) + lift) + 0.3f * Bank); Rig.Add(wing[i, 1], -0.25f * up * Wave(u + 0.15f), 0f, q * (0.75f * up * Wave(u - 0.13f) + 0.5f * lift));
			}
			Rig.BodyShift += new Vector3(0f, -0.05f * Wave(beat - 0.05f) * Live * Go, 0f); if (Act == 2 && !Dead) Rig.BodyTurn = Quaternion.Euler(0f, -360f * Smooth(1.0f, 1.9f, ActTime), 0f) * Rig.BodyTurn;
			// its neck goes before it like a mast, a little late in every turn; or in a deep bend, ready to strike
			float coil = Act == 0 && !Dead ? Smooth(0.15f, 0.85f, ActTime) * (1f - Smooth(2.9f, 3.5f, ActTime)) : 0.8f * In(2, 0.15f, 0.9f, 2.0f, 2.7f), o = Act == 0 && !Dead ? Out(ActTime) : 0f; coil *= 1f - o; float ty = 0f, tp = 0f;
			if (Act == 0 && !Dead)
			{
				int n = 0; while (n < 2 && ActTime > Strikes[n] + 0.4f) n++; Vector3 to = Aims.Count > n ? Aims[n] : Target + Vector3.up * 0.9f * (Aims.Count > 0 ? 1f : 0f); Vector3 d = Quaternion.Inverse(Rig.BodyTurn) * (ToOwn(to) - Rig.Bind[neck[0]] - new Vector3(0f, 0f, 0.35f));
				ty = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(0.3f, d.z)) * Mathf.Rad2Deg, -62f, 62f); tp = Mathf.Clamp(-Mathf.Atan2(d.y - 0.10f, Mathf.Sqrt(d.x * d.x + Mathf.Max(0.09f, d.z * d.z))) * Mathf.Rad2Deg, -55f, 55f);
			}
			y1 = Mathf.Lerp(y1, ty, Near(16f, dt)); p1 = Mathf.Lerp(p1, tp, Near(16f, dt)); float[] bendUp = { -30f, -34f, -26f, 4f, 30f, 34f, 20f, 2f };
			for (int i = 0; i < 8; i++)
			{
				float sway = Live * (1f - coil) * (1f - o) * (1.1f + 0.35f * i), turn = (0.26f * Curve + 9f * Wave(Time * 0.11f) * Live * (1f - Go)) / 8f;
				Rig.Add(neck[i], sway * Wave(Time * 0.19f - i * 0.11f) + coil * bendUp[i] + 30f * heave * (i < 4 ? -0.35f : 0.3f) + 16f * fling * (i < 4 ? 0.5f : -0.2f), turn + sway * 0.8f * Wave(Time * 0.14f - i * 0.1f), 0f);
			}
			// (all of the aim lies in its first joints, so the rest of it flies out straight)
			Rig.Turn[neck[0]] = Quaternion.Euler(p1 * 0.6f * Mathf.Max(o, coil * 0.5f), y1 * 0.6f * Mathf.Max(o, coil), 0f) * Rig.Turn[neck[0]]; Rig.Turn[neck[1]] = Quaternion.Euler(p1 * 0.45f * o, y1 * 0.45f * o, 0f) * Rig.Turn[neck[1]];
			if (!Dead && Act < 0) Look(Eyes, dt, 70f, 40f, Rig.Bind[neck[4]], neck[4], neck[5], neck[6], neck[7], head); Rig.Add(head, 6f * coil - 2f * Live, 0f, 0f); Rig.Add(jaw, (2f + 2f * Wave(Time * 0.3f)) * Live, 0f, 0f);
		}
	}
}
