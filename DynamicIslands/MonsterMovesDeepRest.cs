using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>Thunder ray: flies with its wings; glides at somebody as wide as a door is high, sends a ring of lightning out, throws its barbed tail over its back.</summary>
	public sealed class ThunderRayMoves : DeepMoves
	{
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Up, From = 5f, To = 11f, GoFrom = 1.15f, GoTo = 2.25f, GoSpeed = 11f, Radius = 0.42f, Limbs = new[] { "head 0 0 1.1", "waL .9 0 .6", "waR -.9 0 .6", "wbL 1.5 0 .3", "wbR -1.5 0 .3", "wcL 2.1 0 -.2", "wcR -2.1 0 -.2" } },
			new DeepBlow { Shape = DeepShape.Ring, Away = DeepAway.Up, From = 0f, To = 5.5f, Locks = 0.8f, Ahead = 7f, Speed = 8f, Radius = 0.62f },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Side, From = 2.2f, To = 3.2f, Locks = 0.4f, GoFrom = 1.1f, GoTo = 1.55f, GoSpeed = 4f, Radius = 0.56f, For = 0.40f, Limbs = new[] { "t7 0 .03 -4.35", "t7 0 .03 -3.95", "t6 0 .03 -3.45", "t5 0 .03 -2.95" } }
		};
		readonly int head, jaw, vL, vR; readonly int[] wL, wR, t; readonly Hanging tail; float beat, lash;
		public ThunderRayMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("glide", new MonsterClip(3.1f).K("*", 0.6f, -10f, 0f, 0f, 0f, 0.1f, -0.4f).K("*", 1.08f, -16f, 0f, 0f, 0f, 0.15f, -0.7f).K("*", 1.3f, 2f, 0f, 0f, 0f, 0f, 0.3f).K("*", 2.25f, 0f, 0f, 0f).K("head", 1.0f, 8f, 0f, 0f).K("head", 1.35f, -4f, 0f, 0f).K("head", 2.2f, -4f, 0f, 0f).K("jaw", 1.3f, 14f, 0f, 0f).K("jaw", 2.2f, 12f, 0f, 0f), 1.15f),
			new MonsterAct("shock", new MonsterClip(3.0f).K("*", 0.7f, 0f, 0f, 0f, 0f, 0.06f, 0f).K("*", 1.5f, -4f, 0f, 0f, 0f, 0.10f, 0f).K("*", 1.68f, 6f, 0f, 0f, 0f, -0.10f, 0f).K("*", 2.1f, 0f, 0f, 0f), 1.60f),
			new MonsterAct("lash", new MonsterClip(2.4f).K("*", 0.6f, 14f, 0f, 0f, 0f, 0f, -0.2f).K("*", 1.05f, 22f, 0f, 0f, 0f, -0.05f, -0.15f).K("*", 1.3f, 30f, 0f, 0f, 0f, 0f, 0.2f).K("*", 1.7f, 10f, 0f, 0f).K("head", 1.1f, -14f, 0f, 0f).K("head", 1.6f, -6f, 0f, 0f), 1.16f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, 4f, 0f, 16f, 0f, -0.1f, -0.15f).K("wa?", 0.1f, 0f, 0f, 24f).K("wb?", 0.13f, 0f, 0f, 22f).K("wc?", 0.16f, 0f, 0f, 20f).K("head", 0.1f, 12f, 0f, 0f),
		new MonsterClip(4.0f, true).K("*", 0.6f, -14f, 0f, 26f).K("*", 1.6f, 6f, 0f, 110f).K("*", 2.8f, 2f, 0f, 176f).K("*", 4.0f, 0f, 0f, 180f).K("wa?", 0.5f, 0f, 0f, 22f).K("wb?", 0.6f, 0f, 0f, 26f).K("wc?", 0.7f, 0f, 0f, 26f).K("wa?", 2.6f, 0f, 0f, 4f).K("wb?", 2.9f, 0f, 0f, 2f).K("wc?", 3.2f, 0f, 0f, 3f).K("jaw", 1f, 16f, 0f, 0f))
		{ head = Rig.Find("head"); jaw = Rig.Find("jaw"); vL = Rig.Find("vL"); vR = Rig.Find("vR"); wL = Row("waL", "wbL", "wcL"); wR = Row("waR", "wbR", "wcR"); t = Row("t1", "t2", "t3", "t4", "t5", "t6", "t7"); tail = Tail(70f, 8f, 26f, "t1", "t2", "t3", "t4", "t5", "t6", "t7"); BankShare = 0.45f; CurveShare = 0.1f; }
		public override void Moved(Vector3 by) { base.Moved(by); tail.Moved(by); }
		protected override void Pose(float dt)
		{
			Swims(dt, 0.2f, 0.1f, 4f); beat += dt * Live * (0.20f + 0.085f * Speed + 1.3f * In(0, 1.1f, 1.25f, 1.5f, 1.8f)); float up = In(0, 0.3f, 1.0f, 1.12f, 1.3f), wide = In(0, 1.4f, 1.7f, 2.2f, 2.7f), cup = In(1, 0.3f, 1.3f, 1.55f, 1.66f), burst = In(1, 1.56f, 1.68f, 1.8f, 2.4f), strike = In(2, 0.3f, 0.9f, 1.5f, 2.1f);
			// the stroke runs out along the wings: their roots first, the tips last, and the edge ahead leads
			float a = Live * Mathf.Lerp(15f, 22f, Go) * (1f - 0.8f * Mathf.Max(Mathf.Max(wide, cup), Mathf.Max(burst, strike))); for (int k = 0; k < 3; k++) { float w = a * (1f + 0.15f * k) * Wave(beat - 0.13f * k) + (k == 2 ? 5f : 1f) + 24f * up - 20f * cup + 17f * burst + 6f * strike, lead = -0.30f * a * Wave(beat - 0.13f * k + 0.25f); Rig.Add(wL[k], lead, 0f, w); Rig.Add(wR[k], lead, 0f, -w); }
			Rig.BodyShift += new Vector3(0f, -0.06f * Wave(beat - 0.03f) * Live, 0f); if (!Dead && Act < 0) Look(Eyes, dt, 10f, 12f, Rig.Bind[head], head); Rig.Add(head, 2f * Wave(beat + 0.1f) * Live, 0.2f * Curve, 0f); Rig.Add(jaw, (3f + 3f * Wave(Time * 0.4f)) * Live, 0f, 0f); Rig.Add(vL, 0f, 0f, 9f * Wave(beat - 0.3f) * Live); Rig.Add(vR, 0f, 0f, -9f * Wave(beat - 0.3f) * Live);
			// the tail: streams behind it; or comes up in a bow over its back and down before its head
			float bow = Act == 2 && !Dead ? Smooth(0.25f, 0.95f, ActTime) * (1f - Smooth(1.5f, 2.2f, ActTime)) : 0f, hit = Act == 2 && !Dead ? Smooth(1.04f, 1.22f, ActTime) * (1f - Smooth(1.45f, 2.0f, ActTime)) : 0f; lash = bow;
			for (int i = 0; i < 7; i++) Rig.Add(t[i], bow * Mathf.Lerp(i == 0 ? 62f : i < 4 ? 30f : 2f, i == 0 ? 84f : i < 4 ? 25f : 8f, hit), 2.2f * (i + 1) * 0.5f * Wave(Time * 0.24f - 0.1f * i) * Live * (1f - bow), 0f);
			// (the organs in its wings: a slow glimmer; flickering up to white before the shock)
			float load = Act == 1 && !Dead ? Smooth(0.1f, 1.55f, ActTime) * (1f - Smooth(1.62f, 2.0f, ActTime)) : 0f; Glow = Dead ? Mathf.Max(0f, 1f - DeadTime / 2.5f) : 0.75f + 0.25f * Wave(Time * 0.31f) + load * (2.4f + 1.4f * Wave(Time * (4f + 8f * load))) + 0.8f * up + 3f * burst;
		}
		protected override void Trunk(float dt) { if (lash < 0.01f) { tail.Stiff = Dead ? 20f : 70f; tail.Swing(this, dt); } }
	}

	/// <summary>Giant spider crab: stalks over the sea bed on eight long legs, sideways as easily as forwards; snips with one pincer and the other, stamps, jumps up through the water.</summary>
	public sealed class SpiderCrabMoves : DeepMoves
	{
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, From = 2.4f, To = 4.0f, Lead = 0.3f, Aimed = true, Radius = 0.42f, For = 0.24f, Limbs = new[] { "cL3 .55 1.05 3.0", "cL3 .75 1.15 2.45", "cR3 -.55 1.05 3.0", "cR3 -.75 1.15 2.45" } },
			new DeepBlow { Shape = DeepShape.Ring, Away = DeepAway.Up, From = 0f, To = 6f, Locks = 0.8f, Ahead = 7.5f, Speed = 7f, Radius = 0.75f },
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Side, From = 4.0f, To = 9f, Locks = 0.35f, GoFrom = 1.2f, GoTo = 2.1f, GoSpeed = 10.5f, Radius = 0.68f, Limbs = new[] { "cL3 .6 1.1 2.8", "cR3 -.6 1.1 2.8", "body 0 1.45 .9" } }
		};
		readonly int body, mL, mR, eL, eR; readonly int[] cL, cR; readonly MonsterLeg[] legs = new MonsterLeg[8]; float air; readonly float[] arm = new float[2];
		public SpiderCrabMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("snip", new MonsterClip(2.9f).K("body", 0.7f, -6f, 12f, 0f, 0f, 0.05f, -0.15f).K("body", 1.0f, -6f, 16f, 0f, 0f, 0.05f, -0.25f).K("body", 1.18f, 6f, -12f, 0f, 0f, -0.05f, 0.45f).K("body", 1.5f, 2f, -14f, 0f, 0f, 0f, 0.15f).K("body", 1.72f, -4f, -16f, 0f, 0f, 0.05f, 0f).K("body", 1.9f, 6f, 12f, 0f, 0f, -0.05f, 0.45f).K("body", 2.2f, 0f, 8f, 0f, 0f, 0f, 0.2f), 1.12f, 1.84f),
			new MonsterAct("stamp", new MonsterClip(2.9f).K("body", 0.7f, -14f, 0f, 0f, 0f, 0.25f, -0.25f).K("body", 1.15f, -20f, 0f, 0f, 0f, 0.42f, -0.35f).K("body", 1.34f, 10f, 0f, 0f, 0f, -0.35f, 0.1f).K("body", 1.6f, 4f, 0f, 0f, 0f, -0.15f, 0f).K("body", 2.1f, 0f, 0f, 0f), 1.30f),
			new MonsterAct("leap", new MonsterClip(3.4f).K("body", 0.7f, 4f, 0f, 0f, 0f, -0.50f, -0.1f).K("body", 1.15f, -12f, 0f, 0f, 0f, -0.72f, -0.2f).K("body", 1.35f, -26f, 0f, 0f, 0f, 0.1f, 0.1f).K("body", 2.1f, -10f, 0f, 0f).K("body", 2.8f, 0f, 0f, 0f), 1.2f)
		},
		new MonsterClip(0.5f).K("body", 0.1f, -6f, 8f, 9f, 0f, -0.12f, -0.15f).K("eye?", 0.1f, 20f, 0f, 0f),
		new MonsterClip(3.2f, true).K("body", 0.4f, -14f, 0f, 10f, 0f, 0.15f, -0.2f).K("body", 1.3f, 8f, 0f, 20f, 0f, -0.70f, 0f).K("body", 2.0f, 4f, 0f, 12f, 0f, -1.02f, 0f).K("body", 3.2f, 5f, 0f, 13f, 0f, -1.05f, 0f).K("cL1", 1.6f, 34f, 14f, 0f).K("cR1", 1.8f, 38f, -10f, 0f).K("eye?", 1.6f, 34f, 0f, 0f))
		{
			body = Rig.Find("body"); mL = Rig.Find("mouL"); mR = Rig.Find("mouR"); eL = Rig.Find("eyeL"); eR = Rig.Find("eyeR"); cL = Row("cL1", "cL2", "cL3", "cL4"); cR = Row("cR1", "cR2", "cR3", "cR4"); Settles = false; StrideLength = 1.15f; SwingPart = 0.40f; StepSlack = 0.18f; StrideMost = 2.2f; SinkMost = 0.5f; TiltPart = 0.8f;
			// (a wave of steps runs along each side, the other side half a step behind)
			for (int i = 0; i < 4; i++) for (int k = 0; k < 2; k++) legs[2 * i + k] = Leg("l" + (k == 0 ? "L" : "R") + (i + 1) + "_1", "l" + (k == 0 ? "L" : "R") + (i + 1) + "_2", null, i * 0.25f + k * 0.5f, (i + k) % 2, 0.34f);
		}
		protected override void Pose(float dt)
		{
			Live = Dead ? Mathf.Max(0f, 1f - DeadTime * 0.8f) : 1f; float over = Under == null ? 0f : (At.y - Under(At)) / Scale; bool up = over > 0.35f && !Dead; air = Mathf.MoveTowards(air, up ? 1f : 0f, dt * 5f); LegWeight = Dead ? Mathf.Clamp01(1f - DeadTime * 0.9f) : 1f - air; Rig.BodyShift *= 1f - air; Rig.BodyTurn = Quaternion.Slerp(Rig.BodyTurn, Quaternion.identity, air);
			float gait = Mathf.Clamp01(Speed / 2f); Rig.Shift[body] += new Vector3(0f, (0.03f * Wave(Time * 0.23f) + 0.05f * gait * Wave(Time * 2.1f)) * Live, 0f); Rig.Add(body, 1.5f * Wave(Time * 0.17f) * Live, 0f, 2f * gait * Wave(Time * 1.05f) * Live);
			Rig.Add(mL, 0f, 9f * Mathf.Max(0f, Wave(Time * 1.3f)) * Live, 0f); Rig.Add(mR, 0f, -9f * Mathf.Max(0f, Wave(Time * 1.3f + 0.45f)) * Live, 0f); if (!Dead) Look(Eyes, dt, 34f, 24f, Rig.Bind[eL]); foreach (int e in new[] { eL, eR }) Rig.Add(e, Eyes.Pitch + 4f * Wave(Time * 0.31f + e) * Live, Eyes.Yaw, 0f);
			// off the floor its legs stream under it, kicking; dead they fold in
			float kick = Act == 2 && !Dead ? 1f - Smooth(1.25f, 1.9f, ActTime) : 0.3f, fold = Dead ? Smooth(0.5f, 2.2f, DeadTime) : 0f; for (int i = 0; i < 8; i++) { float q = i % 2 == 0 ? 1f : -1f, w = Wave(Time * 0.9f + i * 0.13f); Rig.Add(legs[i].Hip, 0f, 0f, q * (air * (-30f - 26f * kick + 9f * w) + fold * (28f + 5f * (i % 3)))); Rig.Add(legs[i].Knee, 0f, 0f, q * (air * (18f + 30f * kick - 8f * w) - fold * (70f + 8f * (i % 3)))); }
			// the pincers: held folded before it, feeling about; one shoots out at somebody and shuts, then the other
			for (int k = 0; k < 2; k++)
			{
				float q = k == 0 ? 1f : -1f, idle = Live * Wave(Time * 0.16f + 0.4f * k), draw = 0f, hit = 0f, wide = 4f + 4f * Mathf.Max(0f, Wave(Time * 0.5f + 0.3f * k)) * Live, snap = 0f; int[] c = k == 0 ? cL : cR;
				if (Act == 0 && !Dead) { float h = Acts[0].Hits[k]; draw = Smooth(h - 0.95f, h - 0.25f, ActTime) * (1f - Smooth(h - 0.12f, h + 0.02f, ActTime)); hit = Smooth(h - 0.14f, h + 0.05f, ActTime) * (1f - Smooth(h + 0.25f, h + 0.7f, ActTime)); wide = Mathf.Lerp(wide, 34f, draw); snap = Smooth(h - 0.02f, h + 0.06f, ActTime); wide *= 1f - snap * (1f - Smooth(h + 0.4f, h + 0.8f, ActTime)); }
				if (Act == 1 && !Dead) draw = Mathf.Max(draw, 0.7f * In(1, 0.2f, 1.0f, 1.15f, 1.3f)); if (Act == 2 && !Dead) { draw = In(2, 0.3f, 1.0f, 1.15f, 1.3f); hit = In(2, 1.2f, 1.4f, 2.0f, 2.5f); wide = Mathf.Lerp(wide, 36f, Mathf.Max(draw, In(2, 1.2f, 1.3f, 1.9f, 2.05f))); }
				float rest = 1f - Mathf.Max(draw, hit), pitch = 0f, yaw = 0f; if (Act == 0 && Aims.Count > k && !Dead) { Vector3 d = ToOwn(Aims[k]) - Rig.Bind[c[0]]; pitch = Mathf.Clamp(-Mathf.Atan2(d.y, Mathf.Max(0.5f, d.z)) * Mathf.Rad2Deg, -45f, 30f); yaw = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(0.5f, d.z)) * Mathf.Rad2Deg, -35f, 35f); }
				arm[k] = Mathf.Lerp(arm[k], hit, Near(30f, dt)); float o = arm[k];
				Rig.Add(c[0], rest * (4f + 4f * idle) - 22f * draw + o * (4f + pitch * 0.9f), q * (rest * (16f + 5f * idle) + 30f * draw - 22f * o) + o * yaw, 0f); Rig.Add(c[1], rest * (6f - 4f * idle) + 28f * draw - 24f * o, q * (-(rest * 24f) - 46f * draw + 20f * o), 0f); Rig.Add(c[2], rest * (8f + 3f * idle) - 6f * draw + 4f * o, q * (12f * o), 0f); Rig.Add(c[3], -wide, 0f, 0f);
			}
			if (Act == 1 && !Dead) for (int i = 0; i < 4; i++) { float lift = In(1, 0.25f, 1.0f, 1.14f, 1.29f); legs[i].Free = lift; Rig.Add(legs[i].Hip, 0f, 0f, (i % 2 == 0 ? 1f : -1f) * 40f * lift); Rig.Add(legs[i].Knee, 0f, 0f, (i % 2 == 0 ? 1f : -1f) * 16f * lift); } else for (int i = 0; i < 4; i++) legs[i].Free = 0f;
		}
	}

	/// <summary>Giant nautilus: hangs in the water under its shell, rocking with every breath of its funnel; seizes with a score of arms, shoots off shell first, or pulls everything in and shuts the lid.</summary>
	public sealed class NautilusMoves : DeepMoves
	{
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, From = 1.4f, To = 3.4f, Radius = 0.62f, For = 0.30f, Limbs = new[] { "head 0 -.45 1.5", "head 0 -.45 2.1" } },
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Side, Lead = 0.35f, From = 4.5f, To = 10f, Locks = 0.4f, GoFrom = 1.5f, GoTo = 2.35f, GoSpeed = 12.5f, Radius = 0.95f, Limbs = new[] { "body 0 .25 -1.3", "body 0 .3 -.6" } },
			new DeepBlow { Shape = DeepShape.Rest }
		};
		readonly int head, hood, fun, bU, bD; readonly int[,] arm = new int[18, 3]; readonly Vector3[] outward = new Vector3[18]; readonly float[,] was = new float[18, 3]; float breath, shut, hides;
		public NautilusMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("seize", new MonsterClip(2.6f).K("*", 0.6f, -10f, 0f, 0f, 0f, 0f, -0.3f).K("*", 1.0f, -14f, 0f, 0f, 0f, 0f, -0.5f).K("*", 1.2f, 6f, 0f, 0f, 0f, 0f, 1.0f).K("*", 1.55f, -6f, 0f, 0f, 0f, 0f, 0.75f).K("*", 1.9f, 3f, 0f, 0f, 0f, 0f, 0.35f).K("beakU", 1.0f, -24f, 0f, 0f).K("beakU", 1.22f, 4f, 0f, 0f).K("beakU", 1.42f, -18f, 0f, 0f).K("beakU", 1.56f, 4f, 0f, 0f).K("beakD", 1.0f, 26f, 0f, 0f).K("beakD", 1.22f, -3f, 0f, 0f).K("beakD", 1.42f, 20f, 0f, 0f).K("beakD", 1.56f, -3f, 0f, 0f), 1.12f),
			new MonsterAct("ram", new MonsterClip(3.5f).K("*", 1.4f, 10f, 0f, 0f, 0f, 0f, 0.45f).K("*", 1.6f, -6f, 0f, 0f, 0f, 0f, -0.2f).K("*", 2.35f, 0f, 0f, 0f).K("*", 2.6f, 14f, 0f, 8f).K("*", 2.95f, -8f, 0f, -4f), 1.5f),
			new MonsterAct("shut", new MonsterClip(4.0f).K("*", 0.3f, -6f, 0f, 0f).K("*", 0.6f, 4f, 0f, 0f, 0f, -0.05f, 0f).K("*", 1.8f, -3f, 0f, 3f, 0f, -0.15f, 0f).K("*", 3.0f, 3f, 0f, -3f, 0f, -0.1f, 0f), 0.45f)
		},
		new MonsterClip(0.6f).K("*", 0.12f, -14f, 8f, 10f, 0f, 0f, -0.25f).K("head", 0.12f, 0f, 0f, 0f, 0f, 0f, -0.14f).K("hood", 0.12f, 12f, 0f, 0f),
		new MonsterClip(4.2f, true).K("*", 0.6f, -22f, 0f, 16f).K("*", 1.8f, 12f, 0f, 48f).K("*", 3.2f, 0f, 0f, 84f).K("*", 4.2f, 0f, 0f, 88f).K("hood", 1.0f, -14f, 0f, 0f).K("hood", 3.0f, -6f, 0f, 0f).K("beakU", 1f, -14f, 0f, 0f).K("beakD", 1f, 18f, 0f, 0f))
		{
			head = Rig.Find("head"); hood = Rig.Find("hood"); fun = Rig.Find("funnel"); bU = Rig.Find("beakU"); bD = Rig.Find("beakD"); PitchMost = 22f; BankShare = 0.12f;
			for (int i = 0; i < 18; i++) { for (int k = 0; k < 3; k++) arm[i, k] = Rig.Find("a" + i + "_" + (k + 1)); Vector3 o = Rig.Bind[arm[i, 0]] - new Vector3(0f, -0.48f, 0f); o.z = 0f; outward[i] = o.normalized; }
		}
		public override bool Shut => hides > 0.6f;
		protected override void Pose(float dt)
		{
			Swims(dt, 0.3f, 0.1f, 2.5f); breath += dt * Live * (0.32f + 0.14f * Speed); float u = Mathf.Repeat(breath, 1f), puff = Smooth(0f, 0.55f, u) * (1f - Smooth(0.58f, 0.78f, u)) * Live;
			// it rocks with every jet: the heavy arms below, the shell's air above
			Rig.BodyTurn = Rig.BodyTurn * Quaternion.Euler(6f * (puff - 0.4f) * Live, 0f, 2f * Wave(Time * 0.19f) * Live); Rig.BodyShift += new Vector3(0f, 0.05f * Wave(breath - 0.1f) * Live, 0.07f * (puff - 0.4f) * Live);
			float turned = Act == 1 && !Dead ? Smooth(0.25f, 1.15f, ActTime) + Smooth(2.5f, 3.4f, ActTime) : 0f, want = 0f; if (Act == 1 && !Dead) { Rig.BodyTurn = Quaternion.Euler(0f, 180f * turned, 0f) * Rig.BodyTurn; want = In(1, 0.9f, 1.35f, 2.3f, 2.8f) * 0.75f; } if (Act == 2 && !Dead) want = In(2, 0.15f, 0.5f, 3.2f, 3.8f);
			hides = want; shut = Mathf.Lerp(shut, want, Near(12f, dt)); float open = 0f, hold = 0f; if (Act == 0 && !Dead) { open = Span(ActTime, 0.1f, 0.85f, 1.02f, 1.14f); hold = Span(ActTime, 1.06f, 1.2f, 1.6f, 2.1f); }
			Rig.Shift[head] += new Vector3(0f, 0.16f * shut, -0.56f * shut - 0.05f * puff + 0.10f * open); Rig.Shift[hood] += new Vector3(0f, -0.10f * shut, 0.34f * shut); Rig.Add(hood, 44f * shut - 9f * open + 2f * puff, 0f, 0f); Rig.Add(fun, -8f * puff + 20f * In(1, 1.2f, 1.45f, 2.2f, 2.5f), 0.3f * Curve, 0f); Rig.Shift[fun] += new Vector3(0f, 0.30f * shut, -0.25f * shut); Rig.Add(head, 0f, 0.2f * Curve, 0f); if (!Dead && Act < 0) Look(Eyes, dt, 9f, 9f, Rig.Bind[head], head);
			float go = Mathf.Lerp(0f, 1f, Go); for (int i = 0; i < 18; i++) for (int k = 0; k < 3; k++)
			{
				bool inner = i < 8; float w = Live * (1f - 0.85f * Mathf.Max(hold, shut)) * (5f + 4f * k) * Wave(Time * 0.24f + i * 0.29f - k * 0.17f), to = (k == 0 ? (inner ? 9f : 20f) : 5f) * (1f - 0.5f * go) + w;
				to = Mathf.Lerp(to, k == 0 ? (inner ? 38f : 54f) : 14f, open); to = Mathf.Lerp(to, (k == 0 ? (inner ? 16f : 30f) : k == 1 ? -34f : -56f) + 4f * Wave(Time * 1.3f + i * 0.3f), hold); to = Mathf.Lerp(to, k == 0 ? (inner ? -6f : -14f) : k == 1 ? -88f : -104f, shut); if (Dead) to = Mathf.Lerp(to, k == 0 ? 16f : -8f + 9f * (i % 3), Smooth(0.3f, 2.2f, DeadTime));
				was[i, k] = Mathf.Lerp(was[i, k], to, Near(Act == 0 ? 20f : 9f - 1.5f * k, dt)); float aside = Live * (1f - Mathf.Max(hold, shut)) * (3f + 3f * k) * Wave(Time * 0.18f + i * 0.53f - k * 0.2f) + 12f * hold * (k > 0 ? (i % 2 == 0 ? 1f : -1f) : 0f);
				Rig.Turn[arm[i, k]] = Quaternion.AngleAxis(was[i, k], Vector3.Cross(Vector3.forward, outward[i])) * Quaternion.AngleAxis(aside, outward[i]);
			}
			Rig.Add(bU, -3f - 3f * Wave(Time * 0.3f) * Live, 0f, 0f); Rig.Add(bD, 3f + 3f * Wave(Time * 0.3f) * Live, 0f, 0f);
		}
	}
}
