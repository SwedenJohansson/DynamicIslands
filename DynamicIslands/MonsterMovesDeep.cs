using System;
using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>What one of the ten big sea monsters' attacks is: its own head, claws, tail or saw that touch somebody; a charge (measured at its mouth); a ring of
	/// lightning or a stamp that runs outwards; a wall of water; being sucked in; a grip that holds until it is hit; ink; or nothing (a rest).</summary>
	public enum DeepShape { Limbs, Dash, Ring, Wave, Suck, Grab, Ink, Rest }
	/// <summary>How a swimmer gets away from it: back out of its reach, off to the side, or up (or down).</summary>
	public enum DeepAway { Back, Side, Up }

	/// <summary>The form of one attack: where it reaches and when it moves. Kept with the movements, so that the modelling tool can try it out as the game does
	/// (sculpt fight Name); how hard it hits is in MonsterKindsDeep.</summary>
	public sealed class DeepBlow
	{
		public DeepShape Shape; public DeepAway Away;
		/// <summary>From how far to how far off (its middle to the player's) it may begin; how long before the hit it stops turning to the player.</summary>
		public float From, To, Locks = 0.35f; /// <summary>It hits beside and behind it too: nobody is safe at its back.</summary>
		public bool Round; /// <summary>How often it goes for where a swimmer is heading instead of where they are, 0 to 1.</summary>
		public float Lead;
		/// <summary>It moves from - to (seconds) this fast (less than nothing: backwards).</summary>
		public float GoFrom, GoTo, GoSpeed;
		/// <summary>How wide each limb (or the ring, the wave, the grip) is, how far ahead or how far out it goes, how fast it runs, and how long after its moment it still hits.</summary>
		public float Radius, Ahead, Speed, For = 0.2f;
		/// <summary>What touches: "joint x y z", the place as sculpted (none: the joint itself).</summary>
		public string[] Limbs = new string[0];
		/// <summary>Until when a grip holds on at most; how fast somebody is sucked in; before a charge: how far under (or over) its target it goes first.</summary>
		public float Holds, Pull, Under;
		/// <summary>Each of its strikes is aimed anew; only when it has less than half its health.</summary>
		public bool Aimed, Rage;
	}

	/// <summary>Makes them; and the form of each one's attacks (null: none of the ten).</summary>
	public static class DeepMovesOf
	{
		public static MonsterMoves Make(string name, MonsterShape s)
		{
			switch (name)
			{
				case "ColossalSquid": return new SquidMoves(s);
				case "Hammerhead": return new HammerheadMoves(s);
				case "WhorlShark": return new WhorlSharkMoves(s);
				case "Sawfish": return new SawfishMoves(s);
				case "ArmouredFish": return new ArmouredFishMoves(s);
				case "Mosasaur": return new MosasaurMoves(s);
				case "Plesiosaur": return new PlesiosaurMoves(s);
				case "ThunderRay": return new ThunderRayMoves(s);
				case "DeepSpiderCrab": return new SpiderCrabMoves(s);
				case "GiantNautilus": return new NautilusMoves(s);
			}
			return null;
		}
		public static DeepBlow[] Forms(string name)
		{
			switch (name)
			{
				case "ColossalSquid": return SquidMoves.Forms;
				case "Hammerhead": return HammerheadMoves.Forms;
				case "WhorlShark": return WhorlSharkMoves.Forms;
				case "Sawfish": return SawfishMoves.Forms;
				case "ArmouredFish": return ArmouredFishMoves.Forms;
				case "Mosasaur": return MosasaurMoves.Forms;
				case "Plesiosaur": return PlesiosaurMoves.Forms;
				case "ThunderRay": return ThunderRayMoves.Forms;
				case "DeepSpiderCrab": return SpiderCrabMoves.Forms;
				case "GiantNautilus": return NautilusMoves.Forms;
			}
			return null;
		}
		/// <summary>How much of a charge is behind it: quicker over the first sixth, slower over the last quarter.</summary>
		public static float Gone(float q) { q = Mathf.Clamp01(q); return q < 1f / 6f ? 3f * q * q : q < 0.75f ? q - 1f / 12f : 0.7916667f - 2f * (1f - q) * (1f - q); }
	}

	/// <summary>What the ten big sea monsters' movements have in common: a body that bends into its turns, looks where it swims, sinks belly up and lies down on the
	/// sea bed as that is there; and the places it hits with.</summary>
	public abstract class DeepMoves : MonsterMoves
	{
		public readonly DeepBlow[] Blows; readonly int[][] joint; readonly Vector3[][] place;
		/// <summary>Where the host said each strike of this attack goes.</summary>
		public readonly List<Vector3> Aims = new List<Vector3>();
		protected float Swim, Dive, Bank, Curve, Live = 1f, Go; protected readonly Gaze Eyes = new Gaze(); float lieX, lieZ;
		protected float PitchMost = 50f, BankShare = 0.22f, CurveShare = 0.34f, CurveMost = 52f;

		protected DeepMoves(MonsterShape s, DeepBlow[] blows, MonsterAct[] acts, MonsterClip hurt, MonsterClip death) : base(s, acts, hurt, death)
		{
			Blows = blows; joint = new int[blows.Length][]; place = new Vector3[blows.Length][];
			for (int i = 0; i < blows.Length; i++)
			{
				string[] l = blows[i].Limbs; joint[i] = new int[l.Length]; place[i] = new Vector3[l.Length];
				for (int k = 0; k < l.Length; k++) { string[] f = l[k].Split(' '); joint[i][k] = Rig.Find(f[0]); place[i][k] = f.Length < 4 ? Rig.Bind[joint[i][k]] : new Vector3(Num(f[1]), Num(f[2]), Num(f[3])); }
			}
		}
		static float Num(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
		public override bool LiesAlong => true;
		/// <summary>It has drawn itself in: a hit hardly counts.</summary>
		public virtual bool Shut => false;
		public int Limbs(int act) => joint[act].Length;
		/// <summary>Where one of the places it hits with is now, in the world.</summary>
		public Vector3 Limb(int act, int k) => ToWorld(Rig.Point(joint[act][k], place[act][k]));
		public override void Moved(Vector3 by) { base.Moved(by); for (int i = 0; i < Aims.Count; i++) Aims[i] += by; }

		/// <summary>The body as it swims: nose along its way, leaning into a turn and bent along it; the beat of its tail runs on. Lies down when it is dead.</summary>
		protected void Swims(float dt, float rest, float perSpeed, float fast)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(Act >= 0 ? 9f : 4f, dt); Live = Dead ? Mathf.Max(0f, 1f - DeadTime * 0.8f) : 1f;
			Dive = Mathf.Lerp(Dive, Dead ? 0f : Mathf.Clamp(-Mathf.Atan2(v.y, Mathf.Max(0.8f, Mathf.Abs(v.z))) * Mathf.Rad2Deg * Mathf.Sign(v.z + 0.4f), -PitchMost, PitchMost), near);
			Bank = Mathf.Lerp(Bank, Dead ? 0f : Mathf.Clamp(-Turning * BankShare, -36f, 36f), near); Curve = Mathf.Lerp(Curve, Dead ? 0f : Mathf.Clamp(Turning * CurveShare, -CurveMost, CurveMost), near);
			Go = Mathf.Lerp(Go, Mathf.Clamp01(Speed / fast), near); Swim += dt * Live * (rest + perSpeed * Mathf.Min(Speed, fast * 1.4f));
			Rig.BodyTurn = Quaternion.Euler(Dive, 0f, Bank); Rig.BodyShift = new Vector3(0f, 0.04f * Wave(Time * 0.21f) * Live, 0f);
			if (!Dead) { lieX = lieZ = 0f; return; }
			// (along the slope it came to lie on)
			const float half = 1.5f; float f = GroundAt(ToWorld(new Vector3(0f, 0f, half))), b = GroundAt(ToWorld(new Vector3(0f, 0f, -half))), r = GroundAt(ToWorld(new Vector3(half, 0f, 0f))), l = GroundAt(ToWorld(new Vector3(-half, 0f, 0f))); near = Near(1.5f, dt);
			lieX = Mathf.Lerp(lieX, Mathf.Clamp(-Mathf.Atan2(f - b, 2f * half * Scale) * Mathf.Rad2Deg, -35f, 35f), near); lieZ = Mathf.Lerp(lieZ, Mathf.Clamp(Mathf.Atan2(r - l, 2f * half * Scale) * Mathf.Rad2Deg, -30f, 30f), near);
			Rig.BodyTurn = Quaternion.Euler(lieX, 0f, lieZ);
		}

		/// <summary>A wave from side to side down a row of joints, and the bend of a turn spread over them.</summary>
		protected void Beat(int[] j, float first, float grow, float lag, float bend = 1f)
		{
			for (int i = 0; i < j.Length; i++) Rig.Add(j[i], 0f, Live * (first + grow * i) * Wave(Swim - lag * (i + 1)) - bend * Curve / j.Length, 0f);
		}
		/// <summary>A pair of fins it lies on in the water: held out at speed, tilted for up and down, and against the lean of the body.</summary>
		protected void Fins(int l, int r, float flap, float sweep, float rate, float ahead = 0f) { float f = flap * Wave(Time * rate - ahead) * Live, trim = Mathf.Clamp(Dive * 0.3f, -12f, 12f) * Live; Rig.Add(l, -trim, sweep * Go, f + 0.3f * Bank); Rig.Add(r, -trim, -sweep * Go, -f + 0.3f * Bank); }
		protected int[] Row(params string[] n) => Array.ConvertAll(n, Rig.Find);
		/// <summary>1 between two moments, easing in and out.</summary>
		protected static float Span(float t, float a, float b, float c, float d) => Smooth(a, b, t) * (1f - Smooth(c, d, t));
		protected float In(int act, float a, float b, float c, float d) => Act == act && !Dead ? Span(ActTime, a, b, c, d) : 0f;
	}

	/// <summary>Hammerhead: turns its whole head from side to side as it swims; arches its back before it charges, or strikes sideways with the hammer.</summary>
	public sealed class HammerheadMoves : DeepMoves
	{
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Dash, Away = DeepAway.Side, From = 5.5f, To = 11f, GoFrom = 1.05f, GoTo = 2.05f, GoSpeed = 13f, Radius = 0.62f, Limbs = new[] { "head 0 -.1 1.45", "head .5 0 1.55", "head -.5 0 1.55" } },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, From = 1.7f, To = 3.3f, Radius = 0.42f, For = 0.26f, Limbs = new[] { "head .62 0 1.6", "head 0 0 1.65", "head -.62 0 1.6" } }
		};
		readonly int head, jaw, pL, pR, vL, vR; readonly int[] back;
		public HammerheadMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("charge", new MonsterClip(3.0f)
				.K("*", 0.45f, -14f, 0f, 0f, 0f, 0.05f, -0.35f).K("*", 0.95f, -19f, 0f, 0f, 0f, 0.08f, -0.60f).K("*", 1.15f, 3f, 0f, 0f, 0f, 0f, 0.30f).K("*", 2.0f, 0f, 0f, 0f, 0f, 0f, 0.1f)
				.K("head", 0.25f, 4f, 15f, 0f).K("head", 0.5f, 8f, -17f, 0f).K("head", 0.75f, 12f, 15f, 0f).K("head", 0.98f, 14f, 0f, 0f).K("head", 1.25f, -12f, 0f, 0f).K("head", 2.0f, -10f, 0f, 0f).K("head", 2.3f, 8f, 20f, 0f).K("head", 2.55f, 6f, -14f, 0f)
				.K("jaw", 1.0f, 6f, 0f, 0f).K("jaw", 1.25f, 34f, 0f, 0f).K("jaw", 1.95f, 30f, 0f, 0f).K("jaw", 2.08f, 0f, 0f, 0f).K("p?", 0.5f, 0f, -6f, -24f).K("p?", 0.95f, 0f, -8f, -30f).K("p?", 1.2f, 0f, 22f, 6f).K("p?", 2.0f, 0f, 20f, 4f)
				.K("s2", 0.9f, 10f, 0f, 0f).K("s3", 0.9f, 12f, 0f, 0f).K("s2", 1.2f, 0f, 0f, 0f).K("s3", 1.2f, 0f, 0f, 0f), 1.05f),
			new MonsterAct("swipe", new MonsterClip(2.0f)
				.K("*", 0.55f, 0f, -44f, 18f, 0f, 0f, -0.35f).K("*", 0.92f, 0f, -54f, 22f, 0f, 0f, -0.50f).K("*", 1.14f, 0f, 20f, -8f, 0f, 0f, 1.20f).K("*", 1.30f, 0f, 46f, -16f, 0f, 0f, 1.00f).K("*", 1.55f, 0f, 26f, -6f, 0f, 0f, 0.40f)
				.K("head", 0.9f, 0f, -26f, 14f).K("head", 1.16f, 0f, 20f, -12f).K("head", 1.34f, 0f, 26f, -10f).K("s1", 0.9f, 0f, 14f, 0f).K("s2", 0.9f, 0f, 20f, 0f).K("s3", 0.9f, 0f, 24f, 0f).K("s1", 1.28f, 0f, -14f, 0f).K("s2", 1.32f, 0f, -20f, 0f).K("s3", 1.36f, 0f, -24f, 0f)
				.K("jaw", 0.9f, 10f, 0f, 0f).K("jaw", 1.12f, 26f, 0f, 0f).K("jaw", 1.35f, 2f, 0f, 0f).K("p?", 0.9f, 0f, 0f, -16f).K("p?", 1.3f, 0f, 14f, 8f), 1.04f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, -6f, 14f, 16f, 0f, 0f, -0.2f).K("head", 0.1f, -10f, 20f, 0f).K("s2", 0.12f, 0f, -16f, 0f).K("s3", 0.14f, 0f, -20f, 0f).K("jaw", 0.1f, 20f, 0f, 0f),
		new MonsterClip(3.6f, true).K("*", 0.5f, -14f, 8f, 34f).K("*", 1.3f, 8f, 4f, 100f).K("*", 2.6f, 6f, 0f, 160f).K("*", 3.6f, 0f, 0f, 168f).K("jaw", 0.5f, 26f, 0f, 0f).K("jaw", 2.8f, 12f, 0f, 0f).K("head", 0.6f, -10f, 18f, 0f).K("head", 2.8f, 4f, 9f, 0f).K("s1", 0.5f, 0f, -12f, 0f).K("s1", 2.4f, 0f, 7f, 0f).K("s2", 0.6f, 0f, -16f, 0f).K("s2", 2.6f, 0f, 9f, 0f).K("s3", 0.7f, 0f, -18f, 0f).K("s3", 2.8f, 0f, 12f, 0f).K("p?", 2.4f, 0f, 10f, 26f))
		{ head = Rig.Find("head"); jaw = Rig.Find("jaw"); pL = Rig.Find("pL"); pR = Rig.Find("pR"); vL = Rig.Find("vL"); vR = Rig.Find("vR"); back = Row("s1", "s2", "s3", "fin"); }
		protected override void Pose(float dt)
		{
			Swims(dt, 0.34f, 0.26f, 4f); float quick = In(0, 1.0f, 1.2f, 1.9f, 2.4f); Swim += dt * 1.6f * quick; float a = Mathf.Lerp(4f, 7f, Mathf.Max(Go, quick)); if (Act == 1) a *= 0.4f;
			Beat(back, a, a * 0.55f, 0.13f); Rig.BodyTurn = Rig.BodyTurn * Quaternion.Euler(0f, -0.5f * a * Wave(Swim + 0.05f) * Live, 0f);
			// (it scans as it swims: the hammer goes to and fro)
			Rig.Add(head, 0f, (1f - quick) * (0.55f * a + 5f * (1f - Go)) * Wave(Swim + 0.16f) * Live + 0.3f * Curve, 0f); if (!Dead && Act < 0) Look(Eyes, dt, 22f, 16f, Rig.Bind[head], head); Rig.Add(jaw, (3f + 3f * Wave(Time * 0.42f)) * Live, 0f, 0f);
			float f = 4f * Wave(Time * 0.27f) * Live, trim = Mathf.Clamp(Dive * 0.3f, -12f, 12f) * Live; Rig.Add(pL, -trim, 10f * Go, f + 0.3f * Bank); Rig.Add(pR, -trim, -10f * Go, -f + 0.3f * Bank); Rig.Add(vL, 0f, 0f, 0.7f * f); Rig.Add(vR, 0f, 0f, -0.7f * f);
		}
	}

	/// <summary>Colossal squid: rows itself with its broad fins and breathes with its mantle; shoots out its two long tentacles, holds on and bites, hides in ink and is gone backwards.</summary>
	public sealed class SquidMoves : DeepMoves
	{
		public const float Grip = 2.05f;
		public static readonly DeepBlow[] Forms =
		{
			new DeepBlow { Shape = DeepShape.Grab, Away = DeepAway.Side, From = 3.6f, To = 8f, Locks = 0.4f, GoFrom = 1.25f, GoTo = 1.62f, Ahead = Grip, Radius = 0.95f, Holds = 4.9f },
			new DeepBlow { Shape = DeepShape.Rest, GoFrom = 0.25f, GoTo = 1.1f, GoSpeed = -5f },
			new DeepBlow { Shape = DeepShape.Ink, From = 0f, To = 5f, Ahead = 1.5f, Radius = 2.5f, GoFrom = 0.95f, GoTo = 1.7f, GoSpeed = -9f },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Back, From = 2.25f, To = 3.6f, Radius = 0.72f, For = 0.3f, Limbs = new[] { "head 0 0 1.3", "head 0 0 2.0" } },
			new DeepBlow { Shape = DeepShape.Limbs, Away = DeepAway.Up, Rage = true, From = 1.4f, To = 4.4f, Locks = 0.9f, Radius = 0.40f, For = 1.05f, Limbs = new[] { "tL6 .30 0 4.30", "tL5 .30 0 3.65", "tL4 .30 0 3.0", "tL2 .30 0 1.9", "tR6 -.30 0 4.30", "tR5 -.30 0 3.65", "tR4 -.30 0 3.0", "tR2 -.30 0 1.9" } }
		};
		readonly int head, m1, m2, m3, bU, bD, fun; readonly int[,] arm = new int[8, 4], ten = new int[2, 6], fin = new int[2, 3]; readonly Vector3[] outward = new Vector3[8]; readonly Vector3[] side = new Vector3[2]; readonly float[,] was = new float[8, 4]; readonly float[] wasT = new float[6]; float beat, breath;
		public SquidMoves(MonsterShape s) : base(s, Forms, new[]
		{
			new MonsterAct("grab", new MonsterClip(5.3f)
				.K("*", 0.6f, 6f, 0f, 0f, 0f, 0f, -0.35f).K("*", 1.15f, 8f, 0f, 0f, 0f, 0f, -0.65f).K("*", 1.5f, 0f, 0f, 0f, 0f, 0f, 0.15f).K("*", 2.5f, 3f, 4f, 7f).K("*", 2.75f, -5f, -3f, -5f, 0f, 0f, 0.14f).K("*", 3.3f, 3f, -5f, -8f).K("*", 3.55f, -5f, 3f, 5f, 0f, 0f, 0.14f).K("*", 4.1f, 3f, 5f, 8f).K("*", 4.4f, -6f, 0f, 0f, 0f, 0f, 0.16f).K("*", 4.9f, 0f, 0f, 0f)
				.K("beakU", 2.5f, -24f, 0f, 0f).K("beakU", 2.68f, 4f, 0f, 0f).K("beakU", 3.3f, -26f, 0f, 0f).K("beakU", 3.48f, 4f, 0f, 0f).K("beakU", 4.15f, -28f, 0f, 0f).K("beakU", 4.33f, 4f, 0f, 0f).K("beakD", 2.5f, 26f, 0f, 0f).K("beakD", 2.68f, -3f, 0f, 0f).K("beakD", 3.3f, 28f, 0f, 0f).K("beakD", 3.48f, -3f, 0f, 0f).K("beakD", 4.15f, 30f, 0f, 0f).K("beakD", 4.33f, -3f, 0f, 0f), 1.6f, 2.66f, 3.46f, 4.31f),
			new MonsterAct("letgo", new MonsterClip(1.5f).K("*", 0.2f, -12f, 0f, 14f).K("*", 0.6f, 5f, 0f, -6f).K("beakU", 0.15f, -24f, 0f, 0f).K("beakD", 0.15f, 26f, 0f, 0f), 0.05f),
			new MonsterAct("ink", new MonsterClip(2.4f).K("*", 0.55f, 12f, 0f, 0f, 0f, 0f, 0.15f).K("*", 0.88f, 14f, 0f, 0f, 0f, 0f, 0.2f).K("*", 1.1f, -6f, 0f, 0f, 0f, 0f, -0.1f).K("funnel", 0.8f, 22f, 0f, 0f).K("funnel", 1.5f, 18f, 0f, 0f), 0.95f),
			new MonsterAct("maul", new MonsterClip(2.3f).K("*", 0.6f, 0f, 0f, 0f, 0f, 0f, -0.35f).K("*", 1.0f, 0f, 0f, 0f, 0f, 0f, -0.55f).K("*", 1.24f, 0f, 0f, 0f, 0f, 0f, 1.15f).K("*", 1.5f, 0f, 0f, 24f, 0f, 0f, 0.95f).K("*", 1.8f, 0f, 0f, 10f, 0f, 0f, 0.4f).K("beakU", 1.0f, -28f, 0f, 0f).K("beakU", 1.24f, 4f, 0f, 0f).K("beakU", 1.45f, -16f, 0f, 0f).K("beakU", 1.58f, 2f, 0f, 0f).K("beakD", 1.0f, 30f, 0f, 0f).K("beakD", 1.24f, -3f, 0f, 0f).K("beakD", 1.45f, 18f, 0f, 0f).K("beakD", 1.58f, 0f, 0f, 0f), 1.14f),
			new MonsterAct("whirl", new MonsterClip(3.4f).K("*", 0.6f, -6f, 0f, 0f, 0f, 0f, -0.2f).K("*", 1.1f, -10f, 0f, 0f, 0f, 0f, -0.3f).K("*", 1.4f, 0f, 0f, 0f, 0f, 0f, 0f).K("*", 2.5f, 0f, 0f, 0f).K("beakU", 1.0f, -30f, 0f, 0f).K("beakU", 2.4f, -20f, 0f, 0f).K("beakD", 1.0f, 32f, 0f, 0f).K("beakD", 2.4f, 20f, 0f, 0f), 1.30f)
		},
		new MonsterClip(0.6f).K("*", 0.12f, -10f, 6f, 14f, 0f, 0f, -0.25f).K("mant1", 0.14f, 8f, 6f, 0f).K("mant2", 0.18f, 9f, 8f, 0f).K("head", 0.1f, -8f, -8f, 0f),
		new MonsterClip(3.8f, true).K("*", 0.6f, -16f, 0f, 20f).K("*", 2.0f, 6f, 0f, 62f).K("*", 3.8f, 0f, 0f, 78f).K("mant1", 2f, 6f, 9f, 0f).K("mant2", 2.2f, 8f, 12f, 0f).K("mant3", 2.4f, 8f, 12f, 0f).K("head", 2f, 6f, -12f, 0f).K("beakU", 1f, -12f, 0f, 0f).K("beakD", 1f, 16f, 0f, 0f).K("fa?", 2.6f, 0f, 0f, -14f).K("fb?", 2.6f, 0f, 0f, -18f).K("fc?", 2.6f, 0f, 0f, -14f))
		{
			head = Rig.Find("head"); m1 = Rig.Find("mant1"); m2 = Rig.Find("mant2"); m3 = Rig.Find("mant3"); bU = Rig.Find("beakU"); bD = Rig.Find("beakD"); fun = Rig.Find("funnel"); Vector3 mid = Rig.Bind[head]; CurveShare = 0.24f; CurveMost = 34f; PitchMost = 60f;
			for (int i = 0; i < 8; i++) { for (int k = 0; k < 4; k++) arm[i, k] = Rig.Find("a" + i + "_" + (k + 1)); Vector3 o = Rig.Bind[arm[i, 0]] - mid; o.z = 0f; outward[i] = o.normalized; }
			for (int i = 0; i < 2; i++) { string q = i == 0 ? "L" : "R"; for (int k = 0; k < 6; k++) ten[i, k] = Rig.Find("t" + q + (k + 1)); fin[i, 0] = Rig.Find("fa" + q); fin[i, 1] = Rig.Find("fb" + q); fin[i, 2] = Rig.Find("fc" + q); side[i] = i == 0 ? Vector3.right : Vector3.left; }
		}
		protected override void Pose(float dt)
		{
			Swims(dt, 0.30f, 0.16f, 3.5f); beat += dt * Live * (0.36f + 0.16f * Speed); breath += dt * Live * (0.28f + 0.12f * Speed);
			// its mantle fills and empties; before ink it fills right up
			float u = Mathf.Repeat(breath, 1f), full = Smooth(0f, 0.6f, u) * (1f - Smooth(0.62f, 0.95f, u)) * Live; float blow = In(2, 0.15f, 0.8f, 0.92f, 1.02f), empty = In(2, 0.92f, 1.05f, 1.5f, 2.2f) + In(1, 0.15f, 0.3f, 0.9f, 1.4f);
			Rig.Add(m1, 1.5f * full - 2f * blow, -0.3f * Curve + 2f * Wave(Swim - 0.1f) * Live, 0f); Rig.Add(m2, 1.5f * full, -0.3f * Curve + 3f * Wave(Swim - 0.2f) * Live, 0f); Rig.Add(m3, 0f, -0.3f * Curve + 3f * Wave(Swim - 0.3f) * Live, 0f); Rig.Shift[m1] += new Vector3(0f, 0f, -0.05f * full - 0.10f * blow + 0.12f * empty); Rig.Shift[m2] += new Vector3(0f, 0f, 0.10f * empty);
			for (int i = 0; i < 2; i++) { float q = i == 0 ? 1f : -1f, a = Live * Mathf.Lerp(13f, 20f, Go) * (1f - 0.7f * Mathf.Max(blow, Mathf.Min(1f, empty))), wrap = 46f * Mathf.Min(1f, empty); for (int k = 0; k < 3; k++) Rig.Add(fin[i, k], 0f, 0f, q * (a * Wave(beat - 0.16f * k) - wrap + 3f)); }
			Rig.Add(fun, 4f * full, 0.2f * Curve, 0f); Rig.Add(bU, -3f - 3f * Wave(Time * 0.3f) * Live, 0f, 0f); Rig.Add(bD, 3f + 3f * Wave(Time * 0.3f) * Live, 0f, 0f); if (!Dead && Act != 0) Look(Eyes, dt, 16f, 14f, Rig.Bind[head], head);

			// the arms: a sheaf behind (before) it as it swims, a flower at rest; thrown open, then shut round whoever is there
			float wide = Mathf.Lerp(7f, -2f, Go) + 3f * Wave(Time * 0.19f) * Live, curl = Mathf.Lerp(3f, 0f, Go), open = 0f, shut = 0f, hold = 0f, tight = 0f, rate = 7f;
			if (Act == 0) { open = Span(ActTime, 0.15f, 1.0f, 1.45f, 1.66f); hold = Span(ActTime, 1.5f, 1.72f, 4.9f, 5.25f); foreach (float h in Acts[0].Hits) if (h > 2f) tight = Mathf.Max(tight, Span(ActTime, h - 0.22f, h, h + 0.1f, h + 0.5f)); rate = 14f; }
			if (Act == 1) { open = Span(ActTime, 0f, 0.16f, 0.3f, 0.7f); rate = 14f; }
			if (Act == 2) { shut = Smooth(0.9f, 1.05f, ActTime) * (1f - Smooth(1.7f, 2.2f, ActTime)); rate = 12f; }
			if (Act == 3) { open = Span(ActTime, 0.1f, 0.85f, 1.0f, 1.14f); hold = 0.9f * Span(ActTime, 1.06f, 1.2f, 1.55f, 2.0f); rate = 20f; }
			float whirl = Act == 4 && !Dead ? Span(ActTime, 0.15f, 1.0f, 2.45f, 3.1f) : 0f; if (whirl > 0f) { open = Mathf.Max(open, 0.3f * whirl); rate = 9f; } if (Act == 4 && !Dead) Rig.BodyTurn = Quaternion.Euler(0f, 720f * Smooth(1.05f, 2.75f, ActTime), 0f) * Rig.BodyTurn;
			for (int i = 0; i < 8; i++) for (int k = 0; k < 4; k++)
			{
				float wave = Live * (1f - 0.8f * Mathf.Max(hold, shut)) * (3.5f + 2.6f * k) * Wave(Time * 0.23f + i * 0.37f - k * 0.16f), to = (k == 0 ? wide : curl) + wave;
				to = Mathf.Lerp(to, k == 0 ? 52f : k == 1 ? 14f : 20f, open); to = Mathf.Lerp(to, k == 0 ? -4f : -1f, shut);
				to = Mathf.Lerp(to, (k == 0 ? 33f : k == 1 ? -2f : k == 2 ? -50f : -66f) - (k == 0 ? 7f : 11f) * tight + 2.5f * Wave(Time * 0.9f + i * 0.3f), hold);
				if (Dead) to = Mathf.Lerp(to, k == 0 ? 10f + 5f * (i % 3) : -6f + 7f * (i % 3), Smooth(0.3f, 2f, DeadTime));
				was[i, k] = Mathf.Lerp(was[i, k], to, Near(rate * (1f - 0.1f * k), dt)); float aside = Live * (1f - hold) * (3f + 2f * k) * Wave(Time * 0.17f + i * 0.61f - k * 0.2f) + (k > 0 ? 9f * hold * (i % 2 == 0 ? 1f : -1f) : 0f);
				Rig.Turn[arm[i, k]] = Quaternion.AngleAxis(was[i, k], Vector3.Cross(Vector3.forward, outward[i])) * Quaternion.AngleAxis(aside, outward[i]);
			}
			// the tentacles: folded back in bends, shot out straight, then round the prey
			float fold = Act == 0 ? Span(ActTime, 0.2f, 1.1f, 1.25f, 1.42f) : 0f, shot = Act == 0 ? Span(ActTime, 1.25f, 1.42f, 1.6f, 1.85f) : 0f; float[] back = { 34f, 46f, -62f, -58f, 64f, 30f }, round = { 30f, 6f, -44f, -62f, -58f, -44f };
			for (int k = 0; k < 6; k++)
			{
				float to = (k == 0 ? 5f : 1.5f * Mathf.Sin(k)) + Live * (2f + 1.3f * k) * Wave(Time * 0.2f - k * 0.13f); to = Mathf.Lerp(to, back[k], fold); to = Mathf.Lerp(to, k == 0 ? -6f : 0f, shot); to = Mathf.Lerp(to, round[k] - 6f * tight, hold * (1f - shot)); if (Act == 2) to = Mathf.Lerp(to, k == 0 ? -4f : 0f, shut); to = Mathf.Lerp(to, k == 0 ? 84f : k < 3 ? 0f : -5f, whirl); if (Dead) to = Mathf.Lerp(to, k == 0 ? 8f : 9f * Mathf.Sin(k * 1.3f), Smooth(0.3f, 2f, DeadTime));
				wasT[k] = Mathf.Lerp(wasT[k], to, Near(Act == 0 ? 22f : Act == 4 ? 9f : 6f, dt)); for (int i = 0; i < 2; i++) Rig.Turn[ten[i, k]] = Quaternion.AngleAxis(wasT[k] + (i == 0 ? 0f : 1f) * Live * (1f - fold) * (1f - shot) * 2f * Wave(Time * 0.17f - k * 0.1f), Vector3.Cross(Vector3.forward, side[i]));
			}
			// (lights round its eyes: brighter before it strikes)
			Glow = Dead ? Mathf.Max(0f, 1f - DeadTime / 2f) : 0.8f + 0.2f * Wave(Time * 0.3f) + 2.2f * Mathf.Max(open, blow) + 0.8f * tight + 1.2f * whirl;
		}
	}
}
