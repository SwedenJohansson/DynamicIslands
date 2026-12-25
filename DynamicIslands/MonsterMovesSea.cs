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
}
