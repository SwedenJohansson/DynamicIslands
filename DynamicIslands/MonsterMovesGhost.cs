using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The two ghosts' movements: they hang in the air without legs, so everything here is slow drifting, cloth and hair that trail
	/// after the body, and a wind-up of a second before each blow (that is when they are solid: MonsterGhosts.cs).
	/// </summary>
	public abstract class HauntMoves : MonsterMoves
	{
		protected readonly int hips, spine, chest, neck, head, jaw, a1L, a1R, a2L, a2R, a3L, a3R, f1L, f1R, f2L, f2R; protected readonly Gaze gaze = new Gaze(); protected Hanging[] skirt, sleeve; protected float tilt, bank;
		protected HauntMoves(MonsterShape s, MonsterAct[] acts, MonsterClip hurt, MonsterClip death, int chains) : base(s, acts, hurt, death)
		{
			hips = Rig.Find("hips"); spine = Rig.Find("spine"); chest = Rig.Find("chest"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); a1L = Rig.Find("aL1"); a1R = Rig.Find("aR1"); a2L = Rig.Find("aL2"); a2R = Rig.Find("aR2"); a3L = Rig.Find("aL3"); a3R = Rig.Find("aR3"); f1L = Rig.Find("fL1"); f1R = Rig.Find("fR1"); f2L = Rig.Find("fL2"); f2R = Rig.Find("fR2");
			skirt = new Hanging[chains]; for (int i = 0; i < chains; i++) skirt[i] = Tail(15f, 3.0f, 44f, "s" + i + "_1", "s" + i + "_2", "s" + i + "_3", "s" + i + "_4");
			sleeve = new[] { Tail(16f, 3.4f, 80f, "vL1", "vL2", "vL3"), Tail(16f, 3.4f, 80f, "vR1", "vR2", "vR3") }; foreach (Hanging h in sleeve) h.Pull = new Vector3(0f, -7f, 0f);
			Settles = false;
		}
		public override void Moved(Vector3 by) { base.Moved(by); foreach (Hanging h in skirt) h.Moved(by); foreach (Hanging h in sleeve) h.Moved(by); }

		/// <summary>Leans into the way it drifts, rises and sinks, breathes without breath.</summary>
		protected void Float(float dt, float lean, float bob)
		{
			Vector3 v = Quaternion.AngleAxis(-Yaw, Vector3.up) * Velocity; float near = Near(2.2f, dt); tilt = Mathf.Lerp(tilt, Mathf.Clamp(v.z * lean, -14f, 24f), near); bank = Mathf.Lerp(bank, Mathf.Clamp(-v.x * lean, -16f, 16f), near);
			Rig.BodyTurn = Quaternion.Euler(tilt + 2f * Wave(Time * 0.13f), 0f, bank + 1.6f * Wave(Time * 0.17f + 0.3f)); Rig.BodyShift = new Vector3(0.02f * Wave(Time * 0.11f), bob * (1f + 0.75f * Wave(Time * 0.21f)), 0f);
			Rig.Add(spine, 3f, 3f * Wave(Time * 0.15f), 0f); Rig.Add(chest, 3f * Wave(Time * 0.19f), 0f, 2.4f * Wave(Time * 0.12f));
		}
		/// <summary>Hands that never quite rest.</summary>
		protected void Hands(float curl) { float a = 7f * Wave(Time * 0.31f), b = 7f * Wave(Time * 0.27f + 0.4f); Rig.Add(f1L, 0f, 0f, -curl - a); Rig.Add(f2L, 0f, 0f, -curl * 1.2f - a); Rig.Add(f1R, 0f, 0f, curl + b); Rig.Add(f2R, 0f, 0f, curl * 1.2f + b); }
		protected void Cloth(float dt, float wave) { for (int i = 0; i < skirt.Length; i++) { int n = i; skirt[i].Swing(this, dt, k => new Vector3(wave * Wave(Time * 0.27f + n * 0.23f - k * 0.17f), 0f, wave * Wave(Time * 0.22f + n * 0.37f - k * 0.15f))); } for (int i = 0; i < 2; i++) { int n = i; sleeve[i].Swing(this, dt, k => new Vector3(0.8f * Wave(Time * 0.3f + n * 0.5f - k * 0.2f), 0f, 0.8f * Wave(Time * 0.24f + n * 0.3f - k * 0.2f))); } }
		/// <summary>1 while it screams: how far the attack is between its beginning and its last blow.</summary>
		protected float Scream(float from, float to) { return Act < 0 ? 0f : Smooth(from, from + 0.35f, ActTime) * (1f - Smooth(to, to + 0.5f, ActTime)); }
	}

	/// <summary>Ghost: a dead man in his shroud. Rises over you with both hands up and brings them down, or stretches out and flies straight through you.</summary>
	public sealed class GhostMoves : HauntMoves
	{
		public GhostMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("grasp", new MonsterClip(2.0f)
				.K("a?1", 0.55f, -118f, 0f, 34f).K("a?1", 0.95f, -128f, 0f, 30f).K("a?1", 1.10f, -52f, -20f, 4f).K("a?1", 1.35f, -40f, -22f, 2f).K("a?2", 0.55f, -18f, 0f, 0f).K("a?2", 0.95f, -22f, 0f, 0f).K("a?2", 1.10f, 4f, 0f, 0f).K("a?2", 1.35f, 0f, 0f, 0f).K("a?3", 0.6f, 10f, 0f, 0f).K("a?3", 0.95f, 6f, 0f, 0f).K("a?3", 1.10f, 26f, 0f, 0f)
				.K("chest", 0.55f, -12f, 0f, 0f).K("chest", 0.95f, -16f, 0f, 0f).K("chest", 1.10f, 24f, 0f, 0f).K("chest", 1.4f, 20f, 0f, 0f).K("spine", 0.95f, -8f, 0f, 0f).K("spine", 1.10f, 16f, 0f, 0f).K("head", 0.55f, -14f, 0f, 0f).K("head", 0.95f, -20f, 0f, 9f).K("head", 1.10f, -36f, 0f, 0f).K("head", 1.4f, -34f, 0f, 0f).K("jaw", 0.45f, 26f, 0f, 0f).K("jaw", 1.3f, 28f, 0f, 0f)
				.K("*", 0.6f, 0f, 0f, 0f, 0f, 0.16f, -0.16f).K("*", 0.95f, 0f, 0f, 0f, 0f, 0.20f, -0.22f).K("*", 1.10f, 0f, 0f, 0f, 0f, 0.02f, 0.30f).K("*", 1.4f, 0f, 0f, 0f, 0f, 0.0f, 0.22f), 1.05f),
			new MonsterAct("lunge", new MonsterClip(2.3f)
				.K("a?1", 0.5f, -36f, 0f, 62f).K("a?1", 0.88f, -40f, 0f, 74f).K("a?1", 1.05f, -92f, -8f, 6f).K("a?1", 1.5f, -88f, -8f, 6f).K("a?2", 0.6f, -44f, 0f, 0f).K("a?2", 1.05f, 6f, 0f, 0f).K("a?2", 1.5f, 6f, 0f, 0f).K("a?3", 0.7f, -14f, 0f, 0f).K("a?3", 1.05f, -34f, 0f, 0f).K("a?3", 1.5f, -30f, 0f, 0f)
				.K("chest", 0.6f, -14f, 0f, 0f).K("chest", 0.88f, -18f, 0f, 0f).K("chest", 1.05f, 14f, 0f, 0f).K("chest", 1.5f, 12f, 0f, 0f).K("head", 0.7f, 6f, 0f, 14f).K("head", 1.05f, -30f, 0f, 0f).K("head", 1.5f, -30f, 0f, 0f).K("jaw", 0.45f, 26f, 0f, 0f).K("jaw", 1.55f, 28f, 0f, 0f)
				.K("*", 0.6f, -8f, 0f, 0f, 0f, 0.05f, -0.22f).K("*", 0.88f, -12f, 0f, 0f, 0f, 0.05f, -0.34f).K("*", 1.05f, 34f, 0f, 0f, 0f, 0.10f, 0f).K("*", 1.45f, 36f, 0f, 0f, 0f, 0.10f, 0f), 1.15f)
		},
		new MonsterClip(0.6f).K("chest", 0.1f, -20f, 16f, 0f).K("head", 0.12f, -24f, -20f, 14f).K("a?1", 0.12f, -30f, 0f, 34f).K("*", 0.12f, 0f, 0f, 0f, 0f, 0.05f, -0.24f),
		new MonsterClip(2.6f, true).K("a?1", 0.5f, -30f, 0f, 70f).K("a?1", 1.6f, -20f, 0f, 118f).K("a?1", 2.6f, -20f, 0f, 140f).K("chest", 0.5f, -22f, 0f, 0f).K("chest", 2.6f, -30f, 0f, 0f).K("head", 0.4f, -34f, 0f, 0f).K("head", 2.6f, -44f, 0f, 0f).K("jaw", 0.3f, 28f, 0f, 0f).K("jaw", 2.6f, 10f, 0f, 0f).K("*", 0.6f, -8f, 0f, 0f, 0f, 0.10f, -0.1f).K("*", 2.6f, -14f, 60f, 0f, 0f, 0.48f, -0.2f), 6) { }

		protected override void Pose(float dt)
		{
			Float(dt, 9f, 0.06f); float scream = Scream(0.15f, Act == 1 ? 1.5f : 1.3f), calm = 1f - scream; if (Act < 0) Look(gaze, dt, 55f, 25f, Rig.Bind[head], neck, head); else Look(gaze, dt, 40f, 25f, Rig.Bind[head], head);
			float go = Mathf.Clamp01(Speed / 1.6f) * calm, w = Wave(Time * 0.14f), t = Mathf.Repeat(Time, 5.3f), twitch = t < 0.5f ? Mathf.Sin(t / 0.5f * Mathf.PI) * Mathf.Sin(t * 50f) * calm : 0f;
			Rig.Add(a1L, -20f - 16f * go + 5f * w, 0f, 7f); Rig.Add(a1R, -26f - 10f * go - 5f * w, 0f, -7f); Rig.Add(a2L, -30f + 5f * Wave(Time * 0.17f), 0f, 0f); Rig.Add(a2R, -38f + 5f * Wave(Time * 0.13f), 0f, 0f); Rig.Add(a3L, 26f, 0f, 0f); Rig.Add(a3R, 30f, 0f, 0f); Hands(14f - 26f * scream);
			Rig.Add(neck, 8f * calm, 0f, 0f); Rig.Add(head, 5f * calm, 7f * twitch, 6f * Wave(Time * 0.09f) * calm + 9f * twitch); Rig.Add(jaw, -15f * calm + 3f * Wave(Time * 0.23f) * calm + 4f * scream * Mathf.Sin(Time * 47f), 0f, 0f);
			Glow = 1f + 0.15f * Wave(Time * 0.4f) + 1.1f * scream; if (Dead) Glow = 1.6f;
		}
		protected override void After(float dt) { Cloth(dt, 0.55f); }
	}

	/// <summary>Banshee: draws in her breath and screams it out as a ring; lifts what stands about and throws it; crosses the room in one long glide.</summary>
	public sealed class BansheeMoves : HauntMoves
	{
		readonly Hanging[] hair = new Hanging[9]; float rise, drift;
		public BansheeMoves(MonsterShape s) : base(s, new[]
		{
			new MonsterAct("wail", new MonsterClip(3.0f)
				.K("a?1", 0.7f, -52f, -26f, -6f).K("a?1", 1.15f, -58f, -30f, -8f).K("a?1", 1.32f, 18f, 0f, 62f).K("a?1", 2.1f, 14f, 0f, 56f).K("a?2", 0.7f, -92f, 0f, 0f).K("a?2", 1.15f, -100f, 0f, 0f).K("a?2", 1.32f, 4f, 0f, 0f).K("a?2", 2.1f, 0f, 0f, 0f).K("a?3", 1.15f, 10f, 0f, 0f).K("a?3", 1.32f, -30f, 0f, 0f).K("a?3", 2.1f, -26f, 0f, 0f)
				.K("spine", 0.8f, 16f, 0f, 0f).K("spine", 1.15f, 18f, 0f, 0f).K("spine", 1.32f, -8f, 0f, 0f).K("spine", 2.1f, -6f, 0f, 0f).K("chest", 0.8f, 20f, 0f, 0f).K("chest", 1.15f, 24f, 0f, 0f).K("chest", 1.32f, -12f, 0f, 0f).K("chest", 2.1f, -10f, 0f, 0f).K("head", 0.8f, 16f, 0f, 0f).K("head", 1.15f, 18f, 0f, 0f).K("head", 1.32f, 4f, 0f, 0f).K("head", 2.1f, 0f, 0f, 0f)
				.K("jaw", 1.0f, -14f, 0f, 0f).K("jaw", 1.30f, 24f, 0f, 0f).K("jaw", 2.2f, 26f, 0f, 0f).K("*", 1.1f, 0f, 0f, 0f, 0f, -0.10f, -0.12f).K("*", 1.35f, 6f, 0f, 0f, 0f, 0.22f, 0.22f).K("*", 2.1f, 4f, 0f, 0f, 0f, 0.20f, 0.14f), 1.30f),
			new MonsterAct("throw", new MonsterClip(3.1f)
				.K("a?1", 0.6f, -30f, 0f, 66f).K("a?1", 1.05f, -34f, 0f, 84f).K("a?2", 0.6f, -46f, 0f, 0f).K("a?2", 1.05f, -54f, 0f, 0f).K("a?3", 0.6f, -40f, 0f, 0f).K("a?3", 1.05f, -44f, 0f, 0f)
				.K("aR1", 1.28f, -98f, 24f, 0f).K("aR1", 1.6f, -60f, 10f, -50f).K("aR1", 1.95f, -34f, 0f, -76f).K("aR2", 1.28f, 2f, 0f, 0f).K("aR2", 1.6f, -30f, 0f, 0f).K("aR2", 1.95f, -44f, 0f, 0f).K("aL1", 1.35f, -36f, 0f, 84f).K("aL1", 1.72f, -98f, -24f, 0f).K("aL1", 2.0f, -50f, -10f, 50f).K("aL2", 1.35f, -54f, 0f, 0f).K("aL2", 1.72f, 2f, 0f, 0f)
				.K("a?1", 2.16f, -96f, -10f, 4f).K("a?1", 2.45f, -70f, -8f, 8f).K("a?2", 2.16f, 2f, 0f, 0f).K("a?2", 2.45f, -12f, 0f, 0f).K("chest", 1.0f, -14f, 0f, 0f).K("chest", 1.28f, 12f, 26f, 0f).K("chest", 1.72f, 12f, -26f, 0f).K("chest", 2.16f, 22f, 0f, 0f).K("chest", 2.45f, 14f, 0f, 0f).K("head", 1.0f, -16f, 0f, 10f).K("head", 1.28f, 0f, -20f, 0f).K("head", 1.72f, 0f, 20f, 0f).K("head", 2.16f, 0f, 0f, 0f)
				.K("jaw", 1.0f, 10f, 0f, 0f).K("jaw", 2.3f, 20f, 0f, 0f).K("*", 1.0f, 0f, 0f, 0f, 0f, 0.16f, -0.1f).K("*", 2.0f, 0f, 0f, 0f, 0f, 0.15f, 0f).K("*", 2.2f, 0f, 0f, 0f, 0f, 0.12f, 0.16f), 1.25f, 1.68f, 2.12f),
			new MonsterAct("glide", new MonsterClip(2.5f)
				.K("a?1", 0.6f, 26f, 0f, 30f).K("a?1", 0.92f, 34f, 0f, 38f).K("a?2", 0.6f, -26f, 0f, 0f).K("a?2", 0.92f, -30f, 0f, 0f).K("aR1", 1.08f, -96f, 14f, 0f).K("aR1", 1.65f, -92f, 14f, 0f).K("aR2", 1.08f, 4f, 0f, 0f).K("aR2", 1.65f, 4f, 0f, 0f).K("aR3", 1.08f, -28f, 0f, 0f).K("aR3", 1.65f, -28f, 0f, 0f).K("aL1", 1.08f, 40f, 0f, 24f).K("aL1", 1.65f, 40f, 0f, 24f).K("aL2", 1.08f, -8f, 0f, 0f).K("aL2", 1.65f, -8f, 0f, 0f)
				.K("chest", 0.7f, 14f, -20f, 0f).K("chest", 0.92f, 16f, -24f, 0f).K("chest", 1.08f, 6f, 22f, 0f).K("chest", 1.65f, 6f, 20f, 0f).K("head", 0.8f, -6f, 18f, 16f).K("head", 1.08f, -28f, -16f, 0f).K("head", 1.65f, -28f, -16f, 0f).K("jaw", 0.7f, 6f, 0f, 0f).K("jaw", 1.08f, 24f, 0f, 0f).K("jaw", 1.75f, 24f, 0f, 0f)
				.K("*", 0.7f, 0f, 0f, 0f, 0f, -0.05f, -0.24f).K("*", 0.92f, -4f, 0f, 0f, 0f, -0.05f, -0.34f).K("*", 1.08f, 30f, 0f, 0f, 0f, 0.13f, 0f).K("*", 1.62f, 30f, 0f, 0f, 0f, 0.13f, 0f).K("*", 2.05f, 6f, 0f, 0f, 0f, 0.13f, 0f), 1.3f),
			new MonsterAct("storm", new MonsterClip(5.4f)
				.K("a?1", 0.8f, -40f, 0f, 74f).K("a?1", 1.4f, -46f, 0f, 116f).K("a?1", 4.4f, -40f, 0f, 108f).K("a?2", 0.9f, -40f, 0f, 0f).K("a?2", 4.4f, -30f, 0f, 0f).K("a?3", 1.0f, -36f, 0f, 0f).K("a?3", 4.4f, -30f, 0f, 0f).K("spine", 1.2f, -8f, 0f, 0f).K("spine", 4.4f, -8f, 0f, 0f).K("chest", 1.2f, -14f, 0f, 0f).K("chest", 2.8f, -10f, 14f, 0f).K("chest", 4.4f, -14f, -8f, 0f).K("head", 1.2f, -26f, 0f, 0f).K("head", 2.8f, -16f, 0f, 14f).K("head", 4.4f, -22f, 0f, -10f)
				.K("jaw", 1.2f, 24f, 0f, 0f).K("jaw", 4.4f, 26f, 0f, 0f).K("*", 1.4f, 0f, 0f, 0f, 0f, 0.24f, 0f).K("*", 2.9f, 0f, 0f, 0f, 0f, 0.30f, 0f).K("*", 4.4f, 0f, 0f, 0f, 0f, 0.24f, 0f), 1.7f, 2.2f, 2.7f, 3.2f, 3.7f, 4.2f)
		},
		new MonsterClip(0.6f).K("chest", 0.1f, -12f, 14f, 0f).K("head", 0.12f, -18f, -18f, 12f).K("a?1", 0.12f, -22f, 0f, 24f).K("*", 0.12f, 0f, 0f, 0f, 0f, 0.03f, -0.14f),
		new MonsterClip(3.4f, true).K("a?1", 0.6f, -70f, -20f, 0f).K("a?1", 1.6f, -40f, 0f, 80f).K("a?1", 3.4f, -20f, 0f, 130f).K("a?2", 0.6f, -96f, 0f, 0f).K("a?2", 1.6f, -20f, 0f, 0f).K("chest", 0.6f, 18f, 0f, 0f).K("chest", 1.6f, -20f, 0f, 0f).K("chest", 3.4f, -26f, 0f, 0f).K("head", 0.6f, 14f, 0f, 0f).K("head", 1.6f, -34f, 0f, 0f).K("head", 3.4f, -40f, 0f, 0f).K("jaw", 0.5f, 4f, 0f, 0f).K("jaw", 1.5f, 28f, 0f, 0f).K("jaw", 3.4f, -8f, 0f, 0f).K("*", 0.6f, 0f, 0f, 0f, 0f, -0.12f, 0f).K("*", 1.6f, -6f, 30f, 0f, 0f, 0.2f, 0f).K("*", 3.4f, -8f, 150f, 0f, 0f, 0.55f, 0f), 8)
		{
			foreach (Hanging h in skirt) { h.Stiff = 20f; h.Bend = 30f; }
			for (int i = 0; i < 9; i++) hair[i] = Tail(7f, 2.4f, 62f, "h" + i + "_1", "h" + i + "_2", "h" + i + "_3", "h" + i + "_4");
		}
		public override void Moved(Vector3 by) { base.Moved(by); foreach (Hanging h in hair) h.Moved(by); }

		protected override void Pose(float dt)
		{
			// (her hem hangs lower in front as she leans into her way: she drifts a hand higher then)
			Float(dt, 5f, 0.05f); drift = Mathf.Lerp(drift, Mathf.Clamp01(Velocity.magnitude / 1.6f), Near(2.5f, dt)); Rig.BodyShift += new Vector3(0f, 0.12f * drift, 0f); float last = Act == 0 ? 2.2f : Act == 1 ? 2.4f : Act == 2 ? 1.7f : 4.5f, scream = Scream(Act == 0 ? 1.1f : 0.5f, last), calm = 1f - (Act >= 0 ? Smooth(0f, 0.4f, ActTime) * (1f - Smooth(last, last + 0.5f, ActTime)) : 0f); Look(gaze, dt, 50f, 22f, Rig.Bind[head], neck, head);
			float w = Wave(Time * 0.11f), t = Mathf.Repeat(Time, 7.1f), sob = t < 1.6f ? Mathf.Sin(t / 1.6f * Mathf.PI) * (0.6f + 0.4f * Mathf.Sin(t * 15f)) * calm : 0f; rise = Mathf.Lerp(rise, Dead ? 1f : scream, Near(3.5f, dt));
			// (one hand near her heart, the other held out a little from the gown; now and then she sobs)
			Rig.Add(a1L, -24f * calm + 4f * w, -14f * calm, 10f * calm); Rig.Add(a2L, -84f * calm + 5f * w, 0f, 0f); Rig.Add(a3L, 12f * calm, 0f, 0f); Rig.Add(a1R, -8f * calm - 4f * w, 0f, -22f * calm); Rig.Add(a2R, -24f * calm + 5f * Wave(Time * 0.13f), 0f, 0f); Rig.Add(a3R, -18f * calm, 0f, 0f); Hands(16f * calm - 14f * scream);
			Rig.Add(chest, 4f * calm + 7f * sob, 0f, 0f); Rig.Add(neck, 5f * calm, 0f, 0f); Rig.Add(head, 7f * calm + 10f * sob, 0f, 7f * calm + 4f * w); Rig.Add(jaw, -19f * calm + 6f * sob + 3f * scream * Mathf.Sin(Time * 43f), 0f, 0f);
			Glow = 1f + 0.12f * Wave(Time * 0.35f) + 1.0f * scream; if (Dead) Glow = 1.8f;
		}
		protected override void After(float dt)
		{
			Cloth(dt, 0.7f); float up = -2.0f + 10f * rise; for (int i = 0; i < 9; i++) { int n = i; hair[i].Swing(this, dt, k => new Vector3(1.0f * Wave(Time * (0.17f + 0.25f * rise) + n * 0.29f - k * 0.16f), up * (0.55f + 0.3f * k) + 0.7f * Wave(Time * 0.21f + n * 0.41f - k * 0.13f), 1.0f * Wave(Time * (0.14f + 0.22f * rise) + n * 0.19f - k * 0.18f))); }
		}
	}
}
