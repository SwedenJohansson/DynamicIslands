using System;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>Lantern eel: swims in long waves; its lights go out before it strikes.</summary>
	public sealed class EelMoves : MonsterMoves
	{
		readonly int head, jaw, pL, pR; readonly Following tail; readonly Gaze gaze = new Gaze(); float swim, dive, bank;
		public EelMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("strike", new MonsterClip(2.2f)
				.K("*", 0.9f, -6f, 0f, 0f, 0f, 0.05f, -0.75f).K("*", 1.05f, -4f, 0f, 0f, 0f, 0f, -0.8f).K("*", 1.22f, 4f, 0f, 0f, 0f, 0f, 0.55f).K("*", 1.5f, 0f, 0f, 0f, 0f, 0f, 0.35f)
				.K("jaw", 0.8f, 4f, 0f, 0f).K("jaw", 1.05f, 34f, 0f, 0f).K("jaw", 1.17f, 38f, 0f, 0f).K("jaw", 1.27f, -30f, 0f, 0f).K("jaw", 1.6f, -26f, 0f, 0f).K("head", 1.05f, -14f, 0f, 0f).K("head", 1.25f, 6f, 0f, 0f), 1.22f),
			new MonsterAct("snap", new MonsterClip(1.35f)
				.K("*", 0.62f, 0f, 0f, 0f, 0f, 0f, -0.2f).K("*", 0.83f, 0f, 0f, 0f, 0f, 0f, 0.32f).K("jaw", 0.62f, 30f, 0f, 0f).K("jaw", 0.77f, 32f, 0f, 0f).K("jaw", 0.87f, -30f, 0f, 0f).K("jaw", 1.05f, -24f, 0f, 0f).K("head", 0.75f, -12f, 0f, 0f).K("head", 0.87f, 6f, 0f, 0f), 0.83f)
		},
		new MonsterClip(0.45f).K("head", 0.1f, -12f, 22f, 0f).K("jaw", 0.1f, 20f, 0f, 0f).K("*", 0.12f, 0f, 0f, 12f, 0f, 0f, -0.2f),
		new MonsterClip(3f, true).K("*", 0.5f, -16f, 0f, 30f).K("*", 1.6f, 6f, 0f, 140f, 0f, -0.1f, 0f).K("*", 3f, 10f, 0f, 176f, 0f, -0.2f, 0f).K("jaw", 0.4f, 30f, 0f, 0f).K("jaw", 3f, 6f, 0f, 0f).K("head", 0.6f, 0f, 24f, 0f))
		{ head = Rig.Find("head"); jaw = Rig.Find("jaw"); pL = Rig.Find("pL"); pR = Rig.Find("pR"); tail = new Following(Rig, new Vector3(0f, 0f, -4.3f), "b1", "b2", "b3", "b4", "b5", "b6", "b7", "b8", "b9", "b10") { Bend = 24f }; }
		public override void Moved(Vector3 by) { base.Moved(by); tail.Moved(by); }
		protected override void Pose(float dt)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(3f, dt); dive = Mathf.Lerp(dive, Mathf.Clamp(-v.y / Mathf.Max(0.6f, Speed) * 45f, -40f, 40f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-Turning * 0.2f, -30f, 30f), near); swim += dt * (0.32f + 0.26f * Speed);
			Rig.BodyTurn = Quaternion.Euler(dive, 0f, bank); Rig.Add(head, 0f, (Dead ? 0f : 7f) * Wave(swim), 0f); if (!Dead) Look(gaze, dt, 35f, 25f, Rig.Bind[head], head); Rig.Add(jaw, Dead ? -16f : -25f + 4f * Wave(Time * 0.35f), 0f, 0f);
			float f = 14f * Wave(Time * 0.6f); Rig.Add(pL, 0f, 0f, f); Rig.Add(pR, 0f, 0f, -f);
			Glow = 0.8f + 0.2f * Wave(Time * 0.3f); if (Act == 0) Glow = ActTime < 1.2f ? 1f - 0.97f * Smooth(0.05f, 0.45f, ActTime) : 1f + 2.5f * Mathf.Exp(-(ActTime - 1.2f) * 4f); if (Dead) Glow = Mathf.Max(0f, 0.8f - DeadTime / 2.5f) * (0.6f + 0.4f * Wave(Time * 5f));
		}
		protected override void Trunk(float dt) { float a = Dead ? 0f : 0.055f + 0.02f * Mathf.Min(2f, Speed); tail.Follow(this, dt, null, i => new Vector3(a * (0.35f + 0.11f * i) * 1.5f * Wave(swim - (i + 1) * 0.115f), 0f, 0f)); }
	}

	/// <summary>Hammer shrimp: rows of paddles, eyes that look two ways, and two clubs it cocks before it hits.</summary>
	public sealed class ShrimpMoves : MonsterMoves
	{
		readonly int body, head, eL, eR, pdL, pdR; readonly int[] ab = new int[6]; readonly int[,] sw = new int[5, 2], leg = new int[3, 2]; readonly Hanging fl, fr; float dive, bank, row; readonly Gaze gaze = new Gaze();
		public ShrimpMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("punch", new MonsterClip(1.92f)
				.K("*", 0.9f, -12f, 0f, 0f, 0f, 0.06f, -0.45f).K("*", 1.1f, -12f, 0f, 0f, 0f, 0.06f, -0.48f).K("*", 1.22f, 3f, 0f, 0f, 0f, 0f, 0.45f).K("*", 1.42f, 0f, 0f, 0f, 0f, 0f, 0.35f)
				.K("c?1", 0.84f, 12f, 6f, 0f).K("c?1", 1.1f, 14f, 6f, 0f).K("c?1", 1.21f, -22f, -4f, 0f).K("c?1", 1.37f, -18f, -4f, 0f).K("c?2", 0.84f, -14f, 0f, 0f).K("c?2", 1.1f, -16f, 0f, 0f).K("c?2", 1.21f, 26f, 0f, 0f).K("c?2", 1.37f, 22f, 0f, 0f)
				.K("c?3", 0.96f, 16f, 0f, 0f).K("c?3", 1.1f, 18f, 0f, 0f).K("c?3", 1.2f, -128f, 0f, 0f).K("c?3", 1.36f, -120f, 0f, 0f).K("ab0", 1.02f, 10f, 0f, 0f).K("ab2", 1.02f, 14f, 0f, 0f).K("ab4", 1.02f, 14f, 0f, 0f).K("ab2", 1.22f, -6f, 0f, 0f), 1.2f),
			new MonsterAct("flurry", new MonsterClip(2.62f)
				.K("*", 0.96f, -14f, 0f, 0f, 0f, 0.08f, -0.35f).K("*", 1.22f, 2f, 0f, 0f, 0f, 0f, 0.30f).K("*", 1.82f, 2f, 0f, 0f, 0f, 0f, 0.40f)
				.K("c?2", 0.96f, -16f, 0f, 0f).K("c?2", 1.22f, 24f, 0f, 0f).K("c?2", 1.82f, 24f, 0f, 0f).K("cL3", 1.02f, 18f, 0f, 0f).K("cL3", 1.2f, -124f, 0f, 0f).K("cL3", 1.4f, 6f, 0f, 0f).K("cL3", 1.58f, 6f, 0f, 0f).K("cL3", 1.72f, -124f, 0f, 0f).K("cL3", 1.92f, -30f, 0f, 0f)
				.K("cR3", 1.02f, 18f, 0f, 0f).K("cR3", 1.32f, 14f, 0f, 0f).K("cR3", 1.46f, -124f, 0f, 0f).K("cR3", 1.66f, 6f, 0f, 0f).K("cR3", 1.84f, 6f, 0f, 0f).K("cR3", 1.98f, -124f, 0f, 0f).K("cR3", 2.22f, -20f, 0f, 0f), 1.2f, 1.46f, 1.72f, 1.98f)
		},
		new MonsterClip(0.4f).K("*", 0.08f, -10f, 14f, 10f, 0f, 0.05f, -0.3f).K("ab1", 0.1f, 18f, 0f, 0f).K("ab3", 0.1f, 22f, 0f, 0f),
		new MonsterClip(3f, true).K("*", 0.5f, -20f, 0f, 30f, 0f, 0.1f, -0.2f).K("*", 1.8f, 4f, 0f, 150f, 0f, 0f, -0.2f).K("*", 3f, 8f, 0f, 178f, 0f, -0.05f, -0.2f).K("ab0", 1.2f, 16f, 0f, 0f).K("ab1", 1.2f, 22f, 0f, 0f).K("ab2", 1.2f, 26f, 0f, 0f).K("ab3", 1.2f, 26f, 0f, 0f).K("ab4", 1.2f, 24f, 0f, 0f).K("c?3", 1.0f, -50f, 0f, 0f).K("eye?", 1.4f, 50f, 0f, 0f))
		{
			body = Rig.Find("body"); head = Rig.Find("head"); eL = Rig.Find("eyeL"); eR = Rig.Find("eyeR"); pdL = Rig.Find("padL"); pdR = Rig.Find("padR"); for (int i = 0; i < 6; i++) ab[i] = Rig.Find("ab" + i);
			for (int k = 0; k < 2; k++) { string q = k == 0 ? "L" : "R"; for (int i = 0; i < 5; i++) sw[i, k] = Rig.Find("sw" + i + q); for (int i = 0; i < 3; i++) leg[i, k] = Rig.Find("g" + i + q + "1"); }
			fl = new Hanging(Rig, new Vector3(0.42f, 0.36f, 1.26f), "anL", "anL2") { Stiff = 30f, Drag = 4f, Bend = 45f }; fr = new Hanging(Rig, new Vector3(-0.42f, 0.36f, 1.26f), "anR", "anR2") { Stiff = 30f, Drag = 4f, Bend = 45f };
		}
		public override void Moved(Vector3 by) { base.Moved(by); fl.Moved(by); fr.Moved(by); }
		protected override void Pose(float dt)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(4f, dt); dive = Mathf.Lerp(dive, Mathf.Clamp(-v.y / Mathf.Max(0.8f, Speed) * 40f, -35f, 35f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-Turning * 0.15f - v.x * 6f, -25f, 25f), near); row += dt * (1.1f + 0.7f * Speed);
			float live = Dead ? Mathf.Max(0f, 1f - DeadTime) : 1f; Rig.BodyTurn = Quaternion.Euler(dive - 4f, 0f, bank); Rig.BodyShift = new Vector3(0f, 0.04f * Wave(Time * 0.4f) * live, 0f);
			for (int i = 0; i < 6; i++) Rig.Add(ab[i], (2.5f * Wave(Time * 0.4f - i * 0.1f) + 1.5f) * live, -Turning * 0.05f, 0f);
			for (int i = 0; i < 5; i++) for (int k = 0; k < 2; k++) Rig.Add(sw[i, k], 34f * live * Wave(row + i * 0.16f) + 8f, 0f, 0f);
			for (int i = 0; i < 3; i++) for (int k = 0; k < 2; k++) Rig.Add(leg[i, k], 12f * Wave(Time * 0.7f + i * 0.3f + k * 0.5f) * live, 0f, 0f);
			Look(gaze, dt, 25f, 20f, Rig.Bind[head], head); Rig.Add(eL, 16f * Wave(Time * 0.21f) * live, 26f * Wave(Time * 0.17f) * live, 0f); Rig.Add(eR, 16f * Wave(Time * 0.26f + 0.4f) * live, 26f * Wave(Time * 0.13f + 0.6f) * live, 0f);
			float p = 14f * Wave(Time * 0.5f) * live; Rig.Add(pdL, 0f, p, 6f * Wave(Time * 0.7f)); Rig.Add(pdR, 0f, -p, -6f * Wave(Time * 0.7f + 0.2f));
		}
		protected override void After(float dt) { Func<int, Vector3> d = i => new Vector3(0f, 1.5f * Wave(Time * 0.5f + i * 0.2f), 0f); fl.Swing(this, dt, d); fr.Swing(this, dt, d); }
	}

	/// <summary>Storm jelly: pushes itself along with its bell; the lightning in it grows bright before it lets go.</summary>
	public sealed class JellyMoves : MonsterMoves
	{
		readonly int[] rim = new int[8]; readonly Vector3[] outward = new Vector3[8]; readonly Hanging[] hang = new Hanging[12]; float beat, tilt, bank;
		public JellyMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("pulse", new MonsterClip(2.7f).K("bell", 0.8f, 0f, 0f, 0f, 0f, 0.10f, 0f).K("bell", 1.55f, 0f, 0f, 0f, 0f, 0.16f, 0f).K("bell", 1.72f, 0f, 0f, 0f, 0f, -0.10f, 0f), 1.65f),
			new MonsterAct("lash", new MonsterClip(1.8f).K("*", 0.75f, 26f, 0f, 0f, 0f, 0.10f, -0.2f).K("*", 1.0f, -48f, 0f, 0f, 0f, 0.05f, 0.25f).K("*", 1.25f, -40f, 0f, 0f, 0f, 0f, 0.2f), 1.0f)
		},
		new MonsterClip(0.6f).K("*", 0.12f, -16f, 0f, 12f, 0f, 0.06f, -0.15f),
		new MonsterClip(3f, true).K("*", 0.6f, 20f, 0f, 30f).K("*", 2.0f, 30f, 0f, 100f, 0f, -0.2f, 0f).K("*", 3f, 34f, 0f, 125f, 0f, -0.35f, 0f))
		{
			for (int i = 0; i < 8; i++) { rim[i] = Rig.Find("r" + i); float a = i * Mathf.PI / 4f; outward[i] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); }
			for (int i = 0; i < 12; i++)
			{
				bool arm = i >= 8; string n = arm ? "a" + (i - 8) : "t" + i; int c = arm ? 4 : 5; var j = new string[c]; for (int k = 0; k < c; k++) j[k] = n + (k + 1);
				Vector3 last = Rig.Bind[Rig.Find(j[c - 1])], before = Rig.Bind[Rig.Find(j[c - 2])]; hang[i] = new Hanging(Rig, last + (last - before), j) { Stiff = arm ? 16f : 9f, Drag = 3.2f, Bend = arm ? 28f : 40f };
			}
		}
		public override void Moved(Vector3 by) { base.Moved(by); foreach (Hanging h in hang) h.Moved(by); }
		protected override void Pose(float dt)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(2.5f, dt); tilt = Mathf.Lerp(tilt, Mathf.Clamp(v.z * 20f, -30f, 38f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-v.x * 20f, -30f, 30f), near); beat += dt * (0.42f + 0.16f * Speed);
			float u = Mathf.Repeat(beat, 1f), squeeze = Dead ? 0.35f : Smooth(0f, 0.28f, u) * (1f - Smooth(0.34f, 0.95f, u)); if (Act == 0) { float a = Smooth(0.1f, 1.2f, ActTime) * (1f - Smooth(1.55f, 1.66f, ActTime)), z = Smooth(1.55f, 1.68f, ActTime) * (1f - Smooth(1.8f, 2.6f, ActTime)); squeeze = Mathf.Lerp(squeeze, 1.15f, a); squeeze = Mathf.Lerp(squeeze, -0.5f, z); }
			Rig.BodyTurn = Quaternion.Euler(tilt, 0f, bank); Rig.BodyShift = new Vector3(0f, Dead ? 0f : 0.10f * squeeze + 0.05f * Wave(Time * 0.17f), 0f);
			for (int i = 0; i < 8; i++) { Vector3 o = outward[i]; float w = squeeze + 0.10f * Wave(Time * 0.3f + i * 0.125f); Rig.Turn[rim[i]] = Quaternion.AngleAxis(24f * w, Vector3.Cross(Vector3.up, o)); Rig.Shift[rim[i]] = -o * 0.075f * w + Vector3.down * 0.02f * w; }
			float hum = 0.75f + 0.25f * Wave(Time * 0.4f); Glow = hum; if (Act == 0) { float q = Smooth(0.1f, 1.5f, ActTime); Glow = ActTime < 1.65f ? hum + 2.6f * q * (0.7f + 0.3f * Wave(Time * (4f + 10f * q))) : 0.25f + 5f * Mathf.Exp(-(ActTime - 1.65f) * 6f); } if (Dead) Glow = Mathf.Max(0f, 0.7f - DeadTime / 2.5f);
		}
		protected override void After(float dt) { for (int i = 0; i < 12; i++) { int n = i; hang[i].Swing(this, dt, k => new Vector3(0.10f * Wave(Time * 0.23f + n * 0.31f - k * 0.14f), 0f, 0.10f * Wave(Time * 0.19f + n * 0.17f - k * 0.12f))); } }
	}

	/// <summary>Giant octopus: jets along with its arms behind it; turns its underside to you and throws all eight round you, or lets out its ink.</summary>
	public sealed class OctopusMoves : MonsterMoves
	{
		readonly int body, head, mantle, mant2; readonly int[,] arm = new int[8, 4]; readonly Vector3[] outward = new Vector3[8]; readonly Gaze gaze = new Gaze(); float beat, tilt, bank; readonly float[,] was = new float[8, 4];
		public OctopusMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("grab", new MonsterClip(2.3f)
				.K("*", 0.55f, -58f, 0f, 0f, 0f, 0f, -0.25f).K("*", 0.86f, -76f, 0f, 0f, 0f, 0f, -0.45f).K("*", 1.05f, -84f, 0f, 0f, 0f, 0f, 0.50f).K("*", 1.45f, -78f, 0f, 0f, 0f, 0f, 0.25f).K("mantle", 0.8f, 14f, 0f, 0f).K("mantle", 1.05f, -10f, 0f, 0f), 1.02f),
			new MonsterAct("ink", new MonsterClip(2.0f)
				.K("*", 0.6f, 18f, 0f, 0f, 0f, 0.05f, 0.10f).K("*", 0.85f, 22f, 0f, 0f, 0f, 0.05f, 0.14f).K("*", 1.05f, -14f, 0f, 0f, 0f, 0.10f, -0.45f).K("*", 1.4f, -8f, 0f, 0f, 0f, 0.05f, -0.40f).K("mantle", 0.8f, -14f, 0f, 0f, 0f, 0.03f, 0f).K("mantle", 0.95f, 12f, 0f, 0f, 0f, -0.05f, 0.03f).K("mant2", 0.8f, -10f, 0f, 0f, 0f, 0.04f, -0.03f).K("mant2", 0.95f, 8f, 0f, 0f, 0f, -0.05f, 0.05f), 0.92f),
			new MonsterAct("whirl", new MonsterClip(2.9f)
				.K("*", 0.75f, 0f, -70f, 0f, 0f, 0.10f, 0f).K("*", 0.95f, 0f, -60f, 0f, 0f, 0.10f, 0f).K("*", 1.95f, 0f, 700f, 0f, 0f, 0f, 0f).K("*", 2.3f, 0f, 720f, 0f).K("*", 2.9f, 0f, 720f, 0f), 1.15f, 1.5f, 1.85f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, -16f, 0f, 10f, 0f, 0.04f, -0.25f).K("mantle", 0.12f, 12f, 8f, 0f),
		new MonsterClip(3f, true).K("*", 0.6f, -20f, 0f, 24f).K("*", 1.9f, 10f, 0f, 96f, 0f, -0.05f, 0f).K("*", 3f, 16f, 0f, 118f, 0f, -0.15f, 0f).K("mantle", 1.5f, 14f, 10f, 0f).K("mant2", 1.5f, 12f, 8f, 0f))
		{
			body = Rig.Find("body"); head = Rig.Find("head"); mantle = Rig.Find("mantle"); mant2 = Rig.Find("mant2");
			for (int i = 0; i < 8; i++) { for (int k = 0; k < 4; k++) arm[i, k] = Rig.Find("t" + i + "_" + (k + 1)); Vector3 o = Rig.Bind[arm[i, 1]] - Rig.Bind[arm[i, 0]]; o.y = 0f; outward[i] = o.normalized; }
		}
		static readonly float[] share = { 1f, 0.75f, 0.6f, 0.55f };
		protected override void Pose(float dt)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(2.2f, dt), live = Dead ? Mathf.Max(0f, 1f - DeadTime * 0.6f) : 1f, go = Mathf.Clamp01(Speed / 2f); if (Act >= 0) go *= 1f - Smooth(0f, 0.4f, ActTime);
			tilt = Mathf.Lerp(tilt, Act >= 0 || Dead ? 0f : Mathf.Clamp(v.z * 24f, -20f, 58f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-v.x * 14f - Turning * 0.08f, -25f, 25f), near); beat += dt * (0.30f + 0.20f * Speed) * live;
			float u = Mathf.Repeat(beat, 1f), push = Smooth(0f, 0.22f, u) * (1f - Smooth(0.45f, 1f, u)); Rig.BodyTurn = Quaternion.Euler(tilt, 0f, bank); Rig.BodyShift = new Vector3(0f, live * (0.05f * Wave(Time * 0.18f) + 0.05f * push), 0f);
			// how far the arms close under it: a little at rest, all the way behind it at speed
			float curl = Mathf.Lerp(4f + 16f * push, 22f + 34f * push, go), wave = Mathf.Lerp(9f, 6f, go) * live, turn = 0f, tip = 0f;
			if (Act == 0) { float open = Smooth(0.1f, 0.7f, ActTime) * (1f - Smooth(0.88f, 1.0f, ActTime)), shut = Smooth(0.88f, 1.04f, ActTime) * (1f - Smooth(1.4f, 2.1f, ActTime)); curl = curl * (1f - open) * (1f - shut) - 26f * open + 25f * shut; tip = 34f * shut; wave *= 1f - shut; }
			if (Act == 1) { float s = Smooth(0.85f, 1.0f, ActTime) * (1f - Smooth(1.3f, 1.9f, ActTime)); curl += 24f * s; }
			if (Act == 2) { float s = Smooth(0.3f, 0.9f, ActTime) * (1f - Smooth(2.0f, 2.5f, ActTime)); curl = curl * (1f - s) - 4f * s; turn = -13f * Smooth(0.95f, 1.2f, ActTime) * (1f - Smooth(1.9f, 2.4f, ActTime)); }
			if (Dead) curl = Mathf.Lerp(curl, 14f, Smooth(0f, 1.5f, DeadTime));
			for (int i = 0; i < 8; i++) for (int k = 0; k < 4; k++)
			{
				float to = curl * share[k] + tip * k * 0.4f + wave * (0.6f + 0.35f * k) * Wave(Time * 0.21f + i * 0.37f - k * 0.17f); was[i, k] = Mathf.Lerp(was[i, k], to, Near(Act == 0 ? 26f : 11f - 1.6f * k, dt)); float side = live * (5f + 2f * k) * Wave(Time * 0.17f + i * 0.61f - k * 0.21f) * (Act == 0 ? 0.3f : 1f) + turn;
				Rig.Turn[arm[i, k]] = Quaternion.AngleAxis(was[i, k], Vector3.Cross(Vector3.up, outward[i])) * Quaternion.AngleAxis(side, Vector3.up);
			}
			float b = Wave(Time * 0.33f); Rig.Add(mantle, 3f * b * live + 6f * push * go, 3f * Wave(Time * 0.13f) * live, 0f); Rig.Add(mant2, 4f * Wave(Time * 0.33f - 0.15f) * live, 0f, 0f); if (!Dead && Act < 0) Look(gaze, dt, 24f, 14f, Rig.Bind[head], head); Glow = Dead ? Mathf.Max(0f, 1f - DeadTime / 2f) : 1f;
		}
	}

	/// <summary>Swordfish: all speed. Hangs still a moment with a beating tail before it darts, or slashes from side to side.</summary>
	public sealed class SwordfishMoves : MonsterMoves
	{
		readonly int body, jaw, pL, pR; readonly int[] back = new int[4]; float swim, dive, bank;
		public SwordfishMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("dart", new MonsterClip(2.5f)
				.K("*", 0.5f, 0f, 0f, 0f, 0f, 0f, -0.35f).K("*", 0.95f, -3f, 0f, 0f, 0f, 0f, -0.62f).K("*", 1.12f, 0f, 0f, 0f, 0f, 0f, 0.25f).K("*", 1.8f, 0f, 0f, 0f, 0f, 0f, 0.1f).K("jaw", 0.6f, 12f, 0f, 0f).K("jaw", 1.7f, 12f, 0f, 0f), 1.0f),
			new MonsterAct("slash", new MonsterClip(1.5f)
				.K("*", 0.50f, 0f, -40f, 16f, 0f, 0f, -0.15f).K("*", 0.66f, 0f, -46f, 18f, 0f, 0f, -0.18f).K("*", 0.88f, 0f, 44f, -16f, 0f, 0f, 0.22f).K("*", 1.05f, 0f, 38f, -12f, 0f, 0f, 0.18f).K("s1", 0.6f, 0f, -14f, 0f).K("s1", 0.88f, 0f, 14f, 0f).K("s2", 0.6f, 0f, -18f, 0f).K("s2", 0.92f, 0f, 18f, 0f), 0.78f)
		},
		new MonsterClip(0.4f).K("*", 0.08f, -8f, 16f, 14f, 0f, 0f, -0.25f).K("s2", 0.1f, 0f, -20f, 0f),
		new MonsterClip(3f, true).K("*", 0.5f, -18f, 0f, 30f).K("*", 1.7f, 6f, 0f, 140f, 0f, -0.05f, 0f).K("*", 3f, 12f, 0f, 174f, 0f, -0.15f, 0f).K("jaw", 0.5f, 16f, 0f, 0f).K("s1", 1.4f, 0f, 10f, 0f).K("s2", 1.4f, 0f, 12f, 0f))
		{ body = Rig.Find("body"); jaw = Rig.Find("jaw"); pL = Rig.Find("pL"); pR = Rig.Find("pR"); back[0] = Rig.Find("s1"); back[1] = Rig.Find("s2"); back[2] = Rig.Find("s3"); back[3] = Rig.Find("fin"); }
		protected override void Pose(float dt)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(5f, dt), live = Dead ? Mathf.Max(0f, 1f - DeadTime) : 1f, go = Mathf.Clamp01(Speed / 4f); dive = Mathf.Lerp(dive, Mathf.Clamp(-v.y / Mathf.Max(0.8f, Speed) * 48f, -48f, 48f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-Turning * 0.22f, -38f, 38f), near);
			float hum = Act == 0 ? Smooth(0.15f, 0.9f, ActTime) * (1f - Smooth(1.8f, 2.2f, ActTime)) : 0f; swim += dt * Mathf.Min(4.2f, 0.7f + 0.55f * Speed + 3f * hum); float a = live * Mathf.Lerp(3f, 8f, Mathf.Max(go, 0.8f * hum));
			Rig.BodyTurn = Quaternion.Euler(dive, -0.4f * a * Wave(swim + 0.2f), bank); Rig.BodyShift = new Vector3(0f, 0.03f * Wave(Time * 0.3f) * live, 0f);
			for (int i = 0; i < 4; i++) Rig.Add(back[i], 0f, a * (0.6f + 0.45f * i) * Wave(swim - 0.13f * (i + 1)) + Mathf.Clamp(Turning * 0.05f, -8f, 8f), 0f); Rig.Add(jaw, 2f + 2f * Wave(Time * 0.5f), 0f, 0f);
			float f = 7f * Wave(Time * 0.45f) * live, tuck = 26f * Mathf.Max(go, hum); Rig.Add(pL, 0f, tuck, f); Rig.Add(pR, 0f, -tuck, -f);
		}
	}

	/// <summary>Great sea turtle: rows itself along with its long flippers; bites, or draws in its head and rams.</summary>
	public sealed class TurtleMoves : MonsterMoves
	{
		readonly int body, neck, head, jaw, tail; readonly int[,] f = new int[2, 3], b = new int[2, 2]; readonly Gaze gaze = new Gaze(); float row, dive, bank;
		public TurtleMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("bite", new MonsterClip(1.6f)
				.K("neck", 0.5f, -16f, 0f, 0f, 0f, 0f, -0.10f).K("neck", 0.72f, -18f, 0f, 0f, 0f, 0f, -0.13f).K("neck", 0.90f, 6f, 0f, 0f, 0f, 0f, 0.20f).K("neck", 1.1f, 4f, 0f, 0f, 0f, 0f, 0.14f).K("head", 0.6f, -10f, 0f, 0f).K("head", 0.9f, 8f, 0f, 0f).K("jaw", 0.5f, 26f, 0f, 0f).K("jaw", 0.82f, 34f, 0f, 0f).K("jaw", 0.92f, 0f, 0f, 0f).K("jaw", 1.1f, 0f, 0f, 0f)
				.K("*", 0.7f, -6f, 0f, 0f, 0f, 0f, -0.28f).K("*", 0.90f, 4f, 0f, 0f, 0f, 0f, 0.36f).K("*", 1.1f, 2f, 0f, 0f, 0f, 0f, 0.28f), 0.88f),
			new MonsterAct("ram", new MonsterClip(2.9f)
				.K("neck", 0.6f, 8f, 0f, 0f, 0f, -0.04f, -0.26f).K("neck", 2.1f, 8f, 0f, 0f, 0f, -0.04f, -0.26f).K("*", 0.5f, -8f, 0f, 0f, 0f, 0f, -0.30f).K("*", 0.95f, 14f, 0f, 0f, 0f, 0f, -0.50f).K("*", 1.2f, 16f, 0f, 0f, 0f, 0f, 0.20f).K("*", 2.0f, 12f, 0f, 0f, 0f, 0f, 0.10f), 1.0f)
		},
		new MonsterClip(0.5f).K("*", 0.1f, -8f, 0f, 10f, 0f, 0f, -0.18f).K("neck", 0.1f, 0f, 0f, 0f, 0f, -0.02f, -0.22f).K("neck", 0.3f, 0f, 0f, 0f, 0f, -0.02f, -0.20f),
		new MonsterClip(3.2f, true).K("*", 0.6f, -16f, 0f, 24f).K("*", 2.0f, 4f, 0f, 150f, 0f, -0.05f, 0f).K("*", 3.2f, 8f, 0f, 176f, 0f, -0.15f, 0f).K("neck", 0.6f, -20f, 0f, 0f).K("neck", 2.2f, 18f, 10f, 0f).K("jaw", 0.6f, 24f, 0f, 0f).K("jaw", 2.4f, 10f, 0f, 0f).K("f?1", 1.6f, 0f, 14f, 22f).K("f?2", 1.6f, 0f, 0f, 16f))
		{
			body = Rig.Find("body"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); tail = Rig.Find("tail");
			for (int k = 0; k < 2; k++) { string q = k == 0 ? "L" : "R"; for (int i = 0; i < 3; i++) f[k, i] = Rig.Find("f" + q + (i + 1)); for (int i = 0; i < 2; i++) b[k, i] = Rig.Find("b" + q + (i + 1)); }
		}
		protected override void Pose(float dt)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(2.5f, dt), live = Dead ? Mathf.Max(0f, 1f - DeadTime * 0.7f) : 1f, go = Mathf.Clamp01(Speed / 1.6f); dive = Mathf.Lerp(dive, Mathf.Clamp(-v.y / Mathf.Max(0.7f, Speed) * 38f, -35f, 35f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-Turning * 0.22f, -28f, 28f), near);
			float ram = Act == 1 ? Smooth(0.9f, 1.1f, ActTime) * (1f - Smooth(1.9f, 2.4f, ActTime)) : 0f; row += dt * (0.26f + 0.16f * Speed + 0.8f * ram); float a = live * (17f + 17f * Mathf.Max(go, ram)), s = Wave(row), late = Wave(row - 0.13f), last = Wave(row - 0.24f), twist = Wave(row + 0.25f);
			Rig.BodyTurn = Quaternion.Euler(dive - 3f * go * twist * live, 0f, bank); Rig.BodyShift = new Vector3(0f, live * (-0.05f * s + 0.03f * Wave(Time * 0.17f)), 0f);
			for (int k = 0; k < 2; k++)
			{
				float q = k == 0 ? 1f : -1f; Rig.Add(f[k, 0], -a * 0.55f * twist, q * a * 0.35f * twist, q * (a * s + 3f)); Rig.Add(f[k, 1], 0f, 0f, q * a * 0.62f * late); Rig.Add(f[k, 2], 0f, 0f, q * a * 0.55f * last);
				Rig.Add(b[k, 0], 0f, q * 9f * twist * live + Mathf.Clamp(Turning * 0.12f, -16f, 16f), q * 9f * live * Wave(row * 0.5f + 0.5f * k)); Rig.Add(b[k, 1], 0f, 0f, q * 9f * live * Wave(row * 0.5f + 0.5f * k - 0.15f));
			}
			if (!Dead) Look(gaze, dt, 38f, 22f, Rig.Bind[head], neck, head); Rig.Add(head, -0.5f * dive + 2f * Wave(Time * 0.2f), 0f, 0f); Rig.Add(jaw, 2f + 3f * Mathf.Max(0f, Wave(Time * 0.16f)), 0f, 0f); Rig.Add(tail, 5f * Wave(row), 6f * Wave(Time * 0.3f), 0f);
		}
	}
}
