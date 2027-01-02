using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>Whorl shark (Helicoprion): dives under its prey and comes up turning round its own length; saws with the whorl in its jaw; whirls round and slaps with its tail.</summary>
	public sealed class WhorlSharkMoves : DeepMoves
	{
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Side, Lead = 0.35f, From = 5.3f, To = 9.5f, Locks = 0.4f, GoFrom = 1.75f, GoTo = 2.75f, GoSpeed = 11.5f, Under = 3.6f, Radius = 0.60f, Limbs = new[] { "jaw 0 -.2 1.95", "head 0 .05 2.1", "head 0 0 1.5" } },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, From = 1.9f, To = 3.3f, Radius = 0.50f, For = 0.3f, Limbs = new[] { "jaw 0 -.15 1.85", "head 0 0 2.15", "head 0 0 1.5" } },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, Round = true, From = 1.5f, To = 3.3f, Locks = 0.5f, Radius = 0.54f, For = 0.34f, Limbs = new[] { "fin 0 .3 -3.1", "fin 0 0 -2.6", "s3 0 0 -2.1", "s2 0 0 -1.5" } }
		};
		readonly int head, jaw, whorl, pL, pR, vL, vR; readonly int[] back; float saw;
		public WhorlSharkMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("rise", new MonsterClip(3.9f).K("*", 1.3f, 0f, 0f, 0f).K("*", 1.72f, 4f, 0f, 0f, 0f, 0f, -0.45f).K("*", 1.92f, 0f, 0f, 0f, 0f, 0f, 0.25f).K("*", 2.7f, 0f, 0f, 0f)
				.K("head", 1.55f, -8f, 0f, 0f).K("head", 1.9f, -12f, 0f, 0f).K("head", 2.7f, -8f, 0f, 0f).K("jaw", 1.3f, 8f, 0f, 0f).K("jaw", 1.9f, 36f, 0f, 0f).K("jaw", 2.66f, 32f, 0f, 0f).K("jaw", 2.82f, 0f, 0f, 0f).K("p?", 1.6f, 0f, -8f, -22f).K("p?", 1.95f, 0f, 30f, 10f).K("p?", 2.7f, 0f, 26f, 8f)
				.K("s1", 1.65f, 0f, 18f, 0f).K("s2", 1.68f, 0f, 24f, 0f).K("s3", 1.72f, 0f, 22f, 0f).K("s1", 1.95f, 0f, 0f, 0f).K("s2", 1.98f, 0f, 0f, 0f).K("s3", 2.0f, 0f, 0f, 0f), 1.75f),
			new MonsterAct("saw", new MonsterClip(2.5f).K("*", 0.55f, -8f, 0f, 0f, 0f, 0.05f, -0.35f).K("*", 0.95f, -14f, 0f, 0f, 0f, 0.10f, -0.60f).K("*", 1.14f, 5f, 0f, 0f, 0f, 0f, 1.05f).K("*", 1.34f, 2f, 9f, 18f, 0f, 0f, 1.10f).K("*", 1.54f, 2f, -9f, -18f, 0f, 0f, 1.00f).K("*", 1.74f, 2f, 7f, 14f, 0f, 0f, 0.85f).K("*", 2.0f, 0f, 0f, 0f, 0f, 0f, 0.4f)
				.K("head", 0.9f, -16f, 0f, 0f).K("head", 1.14f, 8f, 0f, 0f).K("head", 1.34f, 4f, 12f, 0f).K("head", 1.54f, 4f, -12f, 0f).K("head", 1.74f, 4f, 8f, 0f).K("jaw", 0.6f, 14f, 0f, 0f).K("jaw", 0.98f, 40f, 0f, 0f).K("jaw", 1.17f, 3f, 0f, 0f).K("jaw", 1.9f, 2f, 0f, 0f).K("p?", 0.9f, 0f, -6f, -22f).K("p?", 1.2f, 0f, 16f, 8f).K("s2", 1.34f, 0f, 14f, 0f).K("s2", 1.54f, 0f, -14f, 0f).K("s3", 1.38f, 0f, 16f, 0f).K("s3", 1.58f, 0f, -16f, 0f), 1.05f),
			new MonsterAct("slap", new MonsterClip(2.4f).K("*", 0.6f, 0f, 24f, -10f).K("*", 0.85f, 0f, 28f, -14f).K("*", 1.2f, 0f, 0f, 26f).K("*", 1.6f, 0f, 0f, 10f).K("s1", 0.8f, 0f, 14f, 0f).K("s2", 0.8f, 0f, 20f, 0f).K("s3", 0.8f, 0f, 24f, 0f).K("s1", 1.15f, 0f, -12f, 0f).K("s2", 1.2f, 0f, -16f, 0f).K("s3", 1.25f, 0f, -16f, 0f).K("s1", 1.45f, 0f, 10f, 0f).K("s2", 1.5f, 0f, 16f, 0f).K("s3", 1.55f, 0f, 18f, 0f).K("head", 0.85f, 0f, 18f, 0f).K("head", 1.2f, 0f, -24f, 0f), 1.16f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, -5f, -12f, -18f, 0f, 0f, -0.2f).K("head", 0.1f, -8f, -16f, 0f).K("jaw", 0.1f, 26f, 0f, 0f).K("s2", 0.12f, 0f, 16f, 0f).K("s3", 0.15f, 0f, 20f, 0f),
		new MonsterClip(3.8f, true).K("*", 0.5f, -20f, -8f, -30f).K("*", 1.5f, 10f, 0f, -96f).K("*", 3.0f, 4f, 0f, -150f).K("*", 3.8f, 0f, 0f, -160f).K("jaw", 0.4f, 34f, 0f, 0f).K("jaw", 3.0f, 16f, 0f, 0f).K("head", 0.6f, -10f, -14f, 0f).K("head", 3f, 2f, 8f, 0f).K("s1", 2.6f, 0f, -8f, 0f).K("s2", 0.5f, 0f, 20f, 0f).K("s2", 2.8f, 0f, -12f, 0f).K("s3", 0.6f, 0f, 22f, 0f).K("s3", 3.0f, 0f, -14f, 0f).K("p?", 2.6f, 0f, 8f, 24f))
		{ head = Rig.Find("head"); jaw = Rig.Find("jaw"); whorl = Rig.Find("whorl"); pL = Rig.Find("pL"); pR = Rig.Find("pR"); vL = Rig.Find("vL"); vR = Rig.Find("vR"); back = Row("s1", "s2", "s3", "fin"); PitchMost = 66f; }
		protected override void Pose(float dt)
		{
			Swims(dt, 0.30f, 0.24f, 4f); float quick = Mathf.Max(In(0, 1.75f, 1.95f, 2.6f, 3.1f), In(0, 0.1f, 0.4f, 1.2f, 1.6f) * 0.6f); Swim += dt * 1.7f * quick; float a = Mathf.Lerp(4f, 7.5f, Mathf.Max(Go, quick)); if (Act > 0) a *= 0.35f;
			Beat(back, a, a * 0.5f, 0.14f); Rig.BodyTurn = Rig.BodyTurn * Quaternion.Euler(0f, -0.5f * a * Wave(Swim + 0.05f) * Live, 0f);
			// up from below it turns once round its own length; before the slap it whirls right round
			if (Act == 0 && !Dead) Rig.BodyTurn = Rig.BodyTurn * Quaternion.Euler(0f, 0f, 540f * Smooth(1.72f, 2.95f, ActTime) - 180f * Smooth(2.9f, 3.6f, ActTime)); if (Act == 2 && !Dead) Rig.BodyTurn = Quaternion.Euler(0f, -360f * Smooth(0.72f, 1.80f, ActTime), 0f) * Rig.BodyTurn;
			Rig.Add(head, 0f, 0.5f * a * Wave(Swim + 0.16f) * Live + 0.3f * Curve, 0f); if (!Dead && Act < 0) Look(Eyes, dt, 18f, 14f, Rig.Bind[head], head);
			Rig.Add(jaw, -6f + (2.5f + 2.5f * Wave(Time * 0.36f)) * Live, 0f, 0f); saw = Mathf.Lerp(saw, In(1, 0.5f, 0.9f, 1.7f, 2.1f) + In(0, 1.5f, 1.8f, 2.7f, 3.1f), Near(8f, dt)); Rig.Add(whorl, 26f * saw * Wave(Time * 5.5f), 0f, 0f);
			Fins(pL, pR, 4f, 12f, 0.25f); Fins(vL, vR, 3f, 0f, 0.25f, 0.2f);
		}
	}

	/// <summary>Sawfish: swings its toothed saw to one side and back, or lifts it and chops down; from afar it comes with the saw before it like a spear.</summary>
	public sealed class SawfishMoves : DeepMoves
	{
		static readonly string[] Blade = { "saw 0 0 1.45", "saw 0 0 1.85", "saw2 0 0 2.25", "saw2 0 0 2.60", "saw2 0 0 2.90", "head 0 0 1.0" };
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, From = 1.8f, To = 3.6f, Radius = 0.30f, For = 0.30f, Limbs = Blade },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Side, From = 1.5f, To = 3.9f, Locks = 0.45f, Radius = 0.32f, For = 0.24f, Limbs = Blade },
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Side, From = 5f, To = 10f, GoFrom = 1.1f, GoTo = 1.95f, GoSpeed = 12.5f, Radius = 0.36f, Limbs = Blade }
		};
		readonly int head, saw, saw2, jaw, pL, pR, vL, vR; readonly int[] back;
		public SawfishMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("sweep", new MonsterClip(3.0f).K("*", 0.55f, 0f, 38f, -14f, 0f, 0f, -0.2f).K("*", 0.96f, 0f, 46f, -18f, 0f, 0f, -0.25f).K("*", 1.18f, 0f, -6f, 6f, 0f, 0f, 0.75f).K("*", 1.34f, 0f, -34f, 14f, 0f, 0f, 0.65f).K("*", 1.62f, 0f, -44f, 18f, 0f, 0f, 0.35f).K("*", 1.86f, 0f, 6f, -6f, 0f, 0f, 1.0f).K("*", 2.04f, 0f, 36f, -14f, 0f, 0f, 0.8f).K("*", 2.4f, 0f, 16f, -4f, 0f, 0f, 0.3f)
				.K("head", 0.9f, 0f, 20f, 0f).K("head", 1.2f, 0f, -10f, 0f).K("head", 1.36f, 0f, -20f, 0f).K("head", 1.62f, 0f, -22f, 0f).K("head", 1.9f, 0f, 10f, 0f).K("head", 2.06f, 0f, 20f, 0f).K("saw", 1.0f, 0f, 5f, 0f).K("saw", 1.16f, 0f, 6f, 0f).K("saw", 1.34f, 0f, -6f, 0f).K("saw", 1.66f, 0f, -5f, 0f).K("saw", 1.84f, 0f, -6f, 0f).K("saw", 2.04f, 0f, 6f, 0f).K("saw2", 1.14f, 0f, 7f, 0f).K("saw2", 1.36f, 0f, -7f, 0f).K("saw2", 1.82f, 0f, -7f, 0f).K("saw2", 2.06f, 0f, 7f, 0f)
				.K("s1", 0.9f, 0f, -14f, 0f).K("s1", 1.3f, 0f, 14f, 0f).K("s1", 2.0f, 0f, -14f, 0f).K("s2", 0.95f, 0f, -20f, 0f).K("s2", 1.36f, 0f, 20f, 0f).K("s2", 2.06f, 0f, -20f, 0f).K("s3", 1.0f, 0f, -20f, 0f).K("s3", 1.42f, 0f, 20f, 0f).K("s3", 2.12f, 0f, -20f, 0f), 1.02f, 1.70f),
			new MonsterAct("chop", new MonsterClip(2.5f).K("*", 0.6f, -30f, 0f, 0f, 0f, 0.1f, -0.25f).K("*", 1.08f, -38f, 0f, 0f, 0f, 0.15f, -0.30f).K("*", 1.28f, 8f, 0f, 0f, 0f, 0.05f, 0.95f).K("*", 1.40f, 22f, 0f, 0f, 0f, 0f, 0.95f).K("*", 1.75f, 10f, 0f, 0f, 0f, 0f, 0.5f)
				.K("head", 1.0f, -22f, 0f, 0f).K("head", 1.28f, 6f, 0f, 0f).K("head", 1.42f, 18f, 0f, 0f).K("saw", 1.05f, -8f, 0f, 0f).K("saw", 1.22f, -9f, 0f, 0f).K("saw", 1.42f, 8f, 0f, 0f).K("saw2", 1.2f, -9f, 0f, 0f).K("saw2", 1.44f, 8f, 0f, 0f).K("s1", 1.0f, 14f, 0f, 0f).K("s1", 1.4f, -10f, 0f, 0f).K("s2", 1.05f, 16f, 0f, 0f).K("s2", 1.45f, -12f, 0f, 0f).K("p?", 1.0f, 0f, 0f, 20f).K("p?", 1.35f, 0f, 0f, -24f), 1.14f),
			new MonsterAct("spear", new MonsterClip(2.9f).K("*", 0.5f, 0f, 0f, 0f, 0f, 0f, -0.4f).K("*", 1.02f, 3f, 0f, 0f, 0f, 0f, -0.7f).K("*", 1.2f, 0f, 0f, 0f, 0f, 0f, 0.3f).K("*", 1.95f, 0f, 0f, 0f).K("head", 0.4f, 0f, 9f, 0f).K("head", 0.55f, 0f, -9f, 0f).K("head", 0.7f, 0f, 9f, 0f).K("head", 0.85f, 0f, -7f, 0f).K("head", 1.02f, 0f, 0f, 0f).K("head", 1.9f, 0f, 0f, 0f).K("head", 2.15f, 0f, 14f, 0f).K("head", 2.4f, 0f, -12f, 0f)
				.K("p?", 0.9f, 0f, -10f, 16f).K("p?", 1.2f, 0f, 24f, -6f).K("p?", 1.95f, 0f, 20f, -4f).K("s2", 0.95f, 0f, 16f, 0f).K("s3", 1.0f, 0f, 18f, 0f).K("s2", 1.2f, 0f, 0f, 0f).K("s3", 1.22f, 0f, 0f, 0f), 1.1f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, -4f, 12f, 16f, 0f, 0f, -0.2f).K("head", 0.1f, -8f, 16f, 0f).K("saw2", 0.16f, 0f, 6f, 0f).K("s2", 0.12f, 0f, -16f, 0f).K("s3", 0.14f, 0f, -18f, 0f).K("p?", 0.12f, 0f, 0f, 18f),
		new MonsterClip(3.6f, true).K("*", 0.6f, -12f, 14f, 20f).K("*", 1.6f, 6f, 0f, 90f).K("*", 2.9f, 0f, 0f, 168f).K("*", 3.6f, 0f, 0f, 178f).K("head", 0.6f, -10f, 18f, 0f).K("head", 2.8f, 0f, 8f, 0f).K("s1", 2.4f, 0f, 9f, 0f).K("s2", 0.6f, 0f, -18f, 0f).K("s2", 2.6f, 0f, 12f, 0f).K("s3", 0.7f, 0f, -18f, 0f).K("s3", 2.8f, 0f, 12f, 0f).K("p?", 2.2f, 0f, 0f, 22f).K("jaw", 1f, 12f, 0f, 0f))
		{ head = Rig.Find("head"); saw = Rig.Find("saw"); saw2 = Rig.Find("saw2"); jaw = Rig.Find("jaw"); pL = Rig.Find("pL"); pR = Rig.Find("pR"); vL = Rig.Find("vL"); vR = Rig.Find("vR"); back = Row("s1", "s2", "s3", "fin"); }
		protected override void Pose(float dt)
		{
			Swims(dt, 0.28f, 0.24f, 3.6f); float quick = In(2, 1.05f, 1.25f, 1.85f, 2.3f); Swim += dt * 1.6f * quick; float a = Mathf.Lerp(4.5f, 8f, Mathf.Max(Go, quick)); if (Act == 0 || Act == 1) a *= 0.3f;
			Beat(back, a, a * 0.5f, 0.14f); float scan = (1f - quick) * (Act >= 0 ? 0.3f : 1f) * 7f * Wave(Time * 0.17f) * Live; Rig.BodyTurn = Rig.BodyTurn * Quaternion.Euler(0f, -0.4f * a * Wave(Swim + 0.05f) * Live, 0f);
			// it feels its way with the saw: slowly from side to side
			Rig.Add(head, 0f, 0.5f * a * Wave(Swim + 0.16f) * Live + 0.35f * Curve + scan, 0f); Rig.Add(saw, 0f, 0.2f * scan, 0f); Rig.Add(saw2, 0f, 1.2f * Wave(Swim + 0.05f) * Live, 0f); if (!Dead && Act < 0) Look(Eyes, dt, 16f, 12f, Rig.Bind[head], head); Rig.Add(jaw, (2f + 2f * Wave(Time * 0.4f)) * Live, 0f, 0f);
			Fins(pL, pR, 6f, 8f, 0.3f); Fins(vL, vR, 5f, 0f, 0.3f, 0.22f);
		}
	}

	/// <summary>Armoured fish (Dunkleosteus): throws its head back and its jaw down and comes; sucks the water in, and who is in it; swings its armoured skull about.</summary>
	public sealed class ArmouredFishMoves : DeepMoves
	{
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Side, Lead = 0.2f, From = 5f, To = 9.5f, GoFrom = 1.2f, GoTo = 2.15f, GoSpeed = 11f, Radius = 0.66f, Limbs = new[] { "head 0 -.25 1.8", "jaw 0 -.3 1.6" } },
			new DeepBlow { Shape = DeepShape.Suck, Away = DeepAway.Back, From = 3f, To = 5.6f, Locks = 0.3f, GoFrom = 0.9f, GoTo = 2.3f, Ahead = 6.5f, Pull = 2.2f, Radius = 0.60f, For = 0.24f, Limbs = new[] { "head 0 -.25 1.85", "jaw 0 -.3 1.6" } },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, From = 1.8f, To = 3.1f, Radius = 0.60f, For = 0.28f, Limbs = new[] { "head .3 0 1.7", "head 0 0 1.95", "head -.3 0 1.7" } },
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Side, Rage = true, From = 4.5f, To = 9f, Locks = 0.4f, GoFrom = 1.75f, GoTo = 2.6f, GoSpeed = 12f, Under = -4.5f, Radius = 0.72f, Limbs = new[] { "head 0 0 1.95", "head 0 -.25 1.8" } }
		};
		readonly int head, jaw, pL, pR, vL, vR; readonly int[] back;
		public ArmouredFishMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("crush", new MonsterClip(3.3f).K("*", 0.6f, -8f, 0f, 0f, 0f, 0f, -0.35f).K("*", 1.12f, -12f, 0f, 0f, 0f, 0f, -0.60f).K("*", 1.32f, 2f, 0f, 0f, 0f, 0f, 0.3f).K("*", 2.15f, 0f, 0f, 0f).K("*", 2.32f, 8f, 0f, 0f, 0f, 0f, 0.3f).K("*", 2.7f, 0f, 0f, 0f)
				.K("head", 0.9f, -16f, 0f, 0f).K("head", 1.3f, -24f, 0f, 0f).K("head", 2.08f, -22f, 0f, 0f).K("head", 2.20f, 6f, 0f, 0f).K("head", 2.6f, 2f, 0f, 0f).K("jaw", 0.9f, 20f, 0f, 0f).K("jaw", 1.3f, 42f, 0f, 0f).K("jaw", 2.08f, 40f, 0f, 0f).K("jaw", 2.20f, -4f, 0f, 0f).K("jaw", 2.6f, -2f, 0f, 0f).K("p?", 1.0f, 0f, -10f, -24f).K("p?", 1.35f, 0f, 26f, 6f).K("p?", 2.1f, 0f, 22f, 4f)
				.K("s1", 1.0f, 0f, 10f, 0f).K("s2", 1.05f, 0f, 20f, 0f).K("s3", 1.1f, 0f, 22f, 0f).K("s1", 1.28f, 0f, 0f, 0f).K("s2", 1.3f, 0f, 0f, 0f).K("s3", 1.34f, 0f, 0f, 0f), 1.2f),
			new MonsterAct("suck", new MonsterClip(3.4f).K("*", 0.8f, 5f, 0f, 0f, 0f, 0f, -0.25f).K("*", 2.15f, -6f, 0f, 0f, 0f, 0f, -0.30f).K("*", 2.34f, 4f, 0f, 0f, 0f, 0f, 0.55f).K("*", 2.7f, 2f, 0f, 0f, 0f, 0f, 0.3f).K("head", 0.5f, 6f, 0f, 0f).K("head", 0.92f, -18f, 0f, 0f).K("head", 2.18f, -24f, 0f, 0f).K("head", 2.36f, 6f, 0f, 0f).K("jaw", 0.5f, -4f, 0f, 0f).K("jaw", 0.92f, 32f, 0f, 0f).K("jaw", 2.18f, 40f, 0f, 0f).K("jaw", 2.36f, -4f, 0f, 0f).K("jaw", 2.8f, -2f, 0f, 0f).K("p?", 1.0f, 0f, 0f, 22f).K("p?", 2.1f, 0f, -6f, 26f).K("p?", 2.4f, 0f, 14f, -6f), 2.26f),
			new MonsterAct("swing", new MonsterClip(2.3f).K("*", 0.55f, 0f, -36f, 14f, 0f, 0f, -0.3f).K("*", 0.95f, 0f, -46f, 18f, 0f, 0f, -0.45f).K("*", 1.18f, 0f, 16f, -6f, 0f, 0f, 1.0f).K("*", 1.36f, 0f, 44f, -14f, 0f, 0f, 0.85f).K("*", 1.65f, 0f, 22f, -6f, 0f, 0f, 0.35f).K("head", 0.9f, -6f, -12f, 0f).K("head", 1.2f, 0f, 9f, 0f).K("head", 1.38f, 0f, 12f, 0f).K("jaw", 0.9f, 12f, 0f, 0f).K("jaw", 1.15f, 2f, 0f, 0f)
				.K("s1", 0.9f, 0f, 14f, 0f).K("s1", 1.3f, 0f, -14f, 0f).K("s2", 0.95f, 0f, 22f, 0f).K("s2", 1.36f, 0f, -22f, 0f).K("s3", 1.0f, 0f, 24f, 0f).K("s3", 1.42f, 0f, -24f, 0f), 1.08f),
			new MonsterAct("hammer", new MonsterClip(3.9f).K("*", 0.9f, -14f, 0f, 0f).K("*", 1.35f, 16f, 0f, 0f, 0f, 0f, -0.4f).K("*", 1.68f, 20f, 0f, 0f, 0f, 0f, -0.7f).K("*", 1.9f, 0f, 0f, 0f, 0f, 0f, 0.3f).K("*", 2.6f, 0f, 0f, 0f).K("*", 2.85f, -16f, 0f, 10f).K("*", 3.3f, -6f, 0f, -6f)
				.K("head", 1.3f, 8f, 0f, 0f).K("head", 2.6f, 8f, 0f, 0f).K("head", 2.9f, -10f, 0f, 0f).K("jaw", 0.5f, 26f, 0f, 0f).K("jaw", 0.8f, -5f, 0f, 0f).K("jaw", 1.05f, 24f, 0f, 0f).K("jaw", 1.3f, -6f, 0f, 0f).K("jaw", 2.7f, -6f, 0f, 0f).K("p?", 1.4f, 0f, -14f, 26f).K("p?", 1.85f, 0f, 28f, 4f).K("p?", 2.6f, 0f, 24f, 4f)
				.K("s1", 1.4f, -6f, 8f, 0f).K("s2", 1.5f, -8f, 16f, 0f).K("s3", 1.6f, -8f, 20f, 0f).K("s1", 1.85f, 0f, 0f, 0f).K("s2", 1.9f, 0f, 0f, 0f).K("s3", 1.95f, 0f, 0f, 0f), 1.75f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, 0f, 9f, 10f, 0f, 0f, -0.12f).K("head", 0.1f, -10f, 0f, 0f).K("jaw", 0.12f, 22f, 0f, 0f).K("s2", 0.12f, 0f, -16f, 0f).K("s3", 0.14f, 0f, -20f, 0f),
		new MonsterClip(3.9f, true).K("*", 0.6f, -14f, 6f, 16f).K("*", 1.8f, 18f, 4f, 54f).K("*", 3.2f, 8f, 0f, 108f).K("*", 3.9f, 0f, 0f, 112f).K("head", 0.6f, -22f, 0f, 0f).K("head", 2.6f, -8f, 0f, 0f).K("jaw", 0.6f, 38f, 0f, 0f).K("jaw", 2.8f, 24f, 0f, 0f).K("s1", 2.4f, 0f, 9f, 0f).K("s2", 0.6f, 0f, -18f, 0f).K("s2", 2.6f, 0f, 13f, 0f).K("s3", 0.7f, 0f, -20f, 0f).K("s3", 2.9f, 0f, 15f, 0f).K("p?", 2.4f, 0f, 10f, -18f))
		{ head = Rig.Find("head"); jaw = Rig.Find("jaw"); pL = Rig.Find("pL"); pR = Rig.Find("pR"); vL = Rig.Find("vL"); vR = Rig.Find("vR"); back = Row("s1", "s2", "s3", "fin"); BankShare = 0.16f; }
		protected override void Pose(float dt)
		{
			Swims(dt, 0.26f, 0.22f, 3.4f); float quick = Mathf.Max(In(0, 1.15f, 1.35f, 2.0f, 2.5f), In(3, 1.7f, 1.9f, 2.5f, 2.9f)); Swim += dt * 1.6f * quick; float a = Mathf.Lerp(4.5f, 8.5f, Mathf.Max(Go, quick)); if (Act == 2) a *= 0.3f; if (Act == 1) a *= 0.6f;
			// (its front is stiff in its armour: all of the swimming is behind it)
			Beat(back, a, a * 0.6f, 0.13f); Rig.BodyTurn = Rig.BodyTurn * Quaternion.Euler(0f, -0.35f * a * Wave(Swim + 0.05f) * Live, 0f); float breath = (2f + 2f * Wave(Time * 0.33f)) * Live; Rig.Add(head, -0.8f * breath, 0f, 0f); Rig.Add(jaw, 7f + 1.6f * breath, 0f, 0f); if (!Dead && Act < 0) Look(Eyes, dt, 6f, 12f, Rig.Bind[head], head);
			Fins(pL, pR, 7f, 12f, 0.34f); Fins(vL, vR, 4f, 0f, 0.34f, 0.2f);
		}
	}
}
