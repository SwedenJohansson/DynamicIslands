using System;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>What an animal of the raft is doing, besides walking.</summary>
	public enum PetMood { Stand, Sit, Eat, Sleep, Held, Down }

	/// <summary>How the raft's animals move (PetKinds): the monsters' way of standing on their feet, with sitting, eating, sleeping and being carried.
	/// At and Yaw are in the raft's own space while they are on it, so its sailing and turning is no walking.</summary>
	public abstract class PetMoves : MonsterMoves
	{
		static readonly MonsterAct[] None = new MonsterAct[0];
		public PetMood Mood;
		/// <summary>How far it is in each of them, 0 to 1.</summary>
		public float Sat { get; private set; }
		public float Eats { get; private set; }
		public float Sleeps { get; private set; }
		public float Carried { get; private set; }
		/// <summary>How glad it is (somebody near, just fed), 0 to 1: a dog's tail.</summary>
		public float Glad;

		protected PetMoves(MonsterShape s, MonsterClip hurt, MonsterClip death) : base(s, None, hurt, death) { }

		/// <summary>Put somewhere at once, it isn't still getting up from where it lay: the paws would step from before its chin to under it, out of the room it was given (12-31).</summary>
		public override void Replant() { base.Replant(); cut = true; } bool cut;

		protected void Moods(float dt)
		{
			if (cut) { cut = false; Sat = Mood == PetMood.Sit ? 1f : 0f; Eats = Mood == PetMood.Eat ? 1f : 0f; Sleeps = Mood == PetMood.Sleep || Mood == PetMood.Down ? 1f : 0f; }
			bool still = Speed < 0.12f; Func<float, bool, float, float> go = (now, on, rate) => Mathf.MoveTowards(now, on ? 1f : 0f, dt * rate);
			Sat = go(Sat, Mood == PetMood.Sit && still, 1.7f); Eats = go(Eats, Mood == PetMood.Eat && still, 2.6f); Sleeps = go(Sleeps, (Mood == PetMood.Sleep || Mood == PetMood.Down) && still, Mood == PetMood.Sleep ? 0.8f : 1.6f); Carried = go(Carried, Mood == PetMood.Held, 6f);
		}
		int eyeL = -2, eyeR; Vector3 axisL, axisR; float shut;
		/// <summary>Its eyes, each a ball whose back is a shut lid: 0 open, 1 shut. It blinks by itself.</summary>
		protected void Eyes(float closed, float dt)
		{
			if (eyeL == -2) { eyeL = Rig.Has("eyeLx") ? Rig.Find("eyeL") : -1; if (eyeL >= 0) { eyeR = Rig.Find("eyeR"); axisL = (Rig.Bind[Rig.Find("eyeLx")] - Rig.Bind[eyeL]).normalized; axisR = (Rig.Bind[Rig.Find("eyeRx")] - Rig.Bind[eyeR]).normalized; } }
			if (eyeL < 0) return; float t = Mathf.Repeat(Time, 4.3f), blink = Dead ? 0f : 1f - Mathf.Clamp01(Mathf.Abs(t - 0.1f) / 0.09f); shut = Mathf.MoveTowards(shut, closed, dt * 3f); float turn = 180f * Mathf.Max(shut, blink);
			Rig.Turn[eyeL] = Rig.Turn[eyeL] * Quaternion.AngleAxis(turn, axisL); Rig.Turn[eyeR] = Rig.Turn[eyeR] * Quaternion.AngleAxis(turn, axisR);
		}
		protected static float S(float x) { return x * x * (3f - 2f * x); }
		/// <summary>A short twitch now and then (ears, wings), 0 to 1.</summary>
		protected float Twitch(float every, float shift, float fast = 9f) { return Mathf.Exp(-Mathf.Repeat(Time + shift, every) * fast); }

		public static PetMoves Make(string name, MonsterShape s)
		{
			switch (name)
			{
				case "Dog": return new PawsMoves(s) { Stride = 0.62f, Wag = 1f, EatNeck = 52f, EatHead = 6f };
				case "Cat": return new PawsMoves(s) { Stride = 0.40f, Curl = 1f, EatNeck = 46f, EatHead = 14f };
				case "Rabbit": return new PawsMoves(s) { Stride = 0.34f, Hop = 1f, EatNeck = 30f, EatHead = 14f };
				case "Raccoon": return new PawsMoves(s) { Stride = 0.40f, Curl = 1f, EatNeck = 40f, EatHead = 10f, TailDown = 14f };
				case "Otter": return new PawsMoves(s) { Stride = 0.36f, Curl = 1f, EatNeck = 44f, EatHead = 6f, TailDown = -6f };
				case "Piglet": return new PawsMoves(s) { Stride = 0.40f, EatNeck = 38f, EatHead = 10f };
				case "Tortoise": return new ShellMoves(s);
				case "Duck": return new BirdMoves(s) { Stride = 0.24f, Waddle = 8f, Bob = 7f, Lean = 16f, EatNeck = 62f, EatNeck2 = 34f, EatHead = 2f };
				case "Parrot": return new BirdMoves(s) { Stride = 0.17f, Waddle = 10f, Bob = 4f, Lean = 46f, EatNeck = 34f, EatNeck2 = 20f, EatHead = 10f };
				case "Penguin": return new BirdMoves(s) { Stride = 0.20f, Waddle = 11f, Upright = true, Lean = 66f, EatNeck = 44f, EatNeck2 = 28f, EatHead = 6f };
			}
			throw new ArgumentException("no such animal: " + name);
		}
	}

	/// <summary>On four paws: dog, cat, rabbit and the like. All of them have the same joints.</summary>
	public sealed class PawsMoves : PetMoves
	{
		/// <summary>How long its step is, how much it hops (0 walks, 1 a rabbit), wags, curls up; how far its head goes down to eat.</summary>
		public float Stride = 0.5f, Hop, Wag, Curl, EatNeck = 45f, EatHead = 12f, TailDown = 38f;
		readonly int hips, chest, neck, head, jaw, earL, earR; readonly int[] front, back; readonly Gaze gaze = new Gaze(); readonly Hanging tail; readonly MonsterLeg[] legs; readonly int tail1; readonly float hip, trunk, belly, rump; float run, look, lookAt, nod; bool begun;

		public PawsMoves(MonsterShape s) : base(s,
			new MonsterClip(0.45f).K("*", 0.08f, -5f, 0f, 6f, 0f, -0.02f, -0.03f).K("neck", 0.1f, -10f, 12f, 0f).K("head", 0.1f, -6f, 12f, 8f).K("jaw", 0.1f, 20f, 0f, 0f).K("ear?", 0.1f, -26f, 0f, 0f),
			new MonsterClip(1.1f, true).K("*", 0.2f, 0f, 0f, 10f, 0f, -0.02f, 0f).K("*", 0.6f, 0f, 0f, 78f, 0f, 0f, 0f).K("*", 0.72f, 0f, 0f, 74f, 0f, 0f, 0f).K("*", 1.1f, 0f, 0f, 82f, 0f, 0f, 0f).K("neck", 0.6f, 10f, 0f, 6f).K("jaw", 0.6f, 12f, 0f, 0f).K("f?1", 0.7f, -16f, 0f, 0f).K("f?2", 0.7f, 22f, 0f, 0f).K("b?1", 0.7f, 8f, 0f, 0f))
		{
			hips = Rig.Find("hips"); chest = Rig.Find("chest"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); earL = Rig.Find("earL"); earR = Rig.Find("earR");
			front = new[] { Rig.Find("fL1"), Rig.Find("fR1") }; back = new[] { Rig.Find("bL1"), Rig.Find("bR1") };
			legs = new[] { Leg("bL1", "bL2", "bL3", 0f, 0, 0.04f), Leg("fR1", "fR2", "fR3", 0.10f, 0, 0.045f), Leg("bR1", "bR2", "bR3", 0.5f, 1, 0.04f), Leg("fL1", "fL2", "fL3", 0.60f, 1, 0.045f) };
			hip = Rig.Bind[back[0]].y; trunk = Mathf.Max(0.05f, Rig.Bind[front[0]].z - Rig.Bind[back[0]].z); belly = rump = hip;
			for (int i = 0; i < s.Points.Length; i++) { int b = s.Bones[4 * i]; if (b == chest) belly = Mathf.Min(belly, s.Points[i].y); if (b == hips) rump = Mathf.Min(rump, s.Points[i].y); }
			belly = Mathf.Min(belly, rump); StepSlack = 0.05f; SinkMost = 0.05f; TiltPart = 0.6f; Guard("neck", "head", 0.01f);
			tail1 = Rig.Has("tail1") ? Rig.Find("tail1") : -1; if (Rig.Has("tail4")) tail = Tail(34f, 4f, 40f, "tail1", "tail2", "tail3", "tail4");
		}
		public override void Moved(Vector3 by) { base.Moved(by); if (tail != null) tail.Moved(by); }

		protected override void Pose(float dt)
		{
			if (!begun) { begun = true; StrideLength = Stride; if (Hop > 0f) { legs[0].Phase = legs[2].Phase = 0f; legs[1].Phase = 0.42f; legs[3].Phase = 0.48f; legs[1].Group = legs[3].Group = 1; legs[2].Group = 0; SwingPart = 0.5f; foreach (MonsterLeg l in legs) l.Lift = 0.05f; } }
			Moods(dt); float sit = S(Sat), eat = S(Eats), lie = S(Sleeps), held = S(Carried), up = 1f - held, go = Mathf.Clamp01(Speed / (Stride * 1.3f)) * up, fast = Mathf.Clamp01(Speed / Stride - 2.6f) * up;
			run += dt * (0.2f + Speed / Mathf.Max(0.1f, Stride)); float breath = Wave(Time * (lie > 0.5f ? 0.22f : 0.38f)), size = hip;
			// down on its belly, or on its rump with the chest up
			float low = lie * (belly - 0.012f), drop = sit * Mathf.Max(0f, rump - 0.015f), rise = Mathf.Asin(Mathf.Clamp(drop / trunk, 0f, 0.7f)) * Mathf.Rad2Deg;
			float hop = Hop * go * Mathf.Abs(Mathf.Sin(run * Mathf.PI)); Rig.BodyShift += new Vector3(0f, -low - drop * 0.96f + size * (0.012f * breath + 0.28f * hop + 0.05f * fast * Wave(run)), -hip * (0.27f * sit + 0.12f * lie));
			Rig.Add(hips, -rise + Hop * go * 9f * Wave(run + 0.2f) - 6f * fast * (1f - Hop) * Wave(run), 2f * go * (1f - Hop) * Wave(run), 2.5f * go * (1f - Hop) * Wave(run)); Rig.Add(chest, 0.25f * rise + 0.8f * breath + 6f * fast * Wave(run) + 13f * eat, -3f * go * (1f - Hop) * Wave(run), -2f * go * (1f - Hop) * Wave(run + 0.1f));
			// (sitting, its front paws stand under its shoulders and the hind ones under its belly)
			legs[1].Home = legs[3].Home = new Vector3(0f, 0f, -(trunk * (1f - Mathf.Cos(rise * Mathf.Deg2Rad)) + 0.2f * hip * sit)); legs[0].Home = legs[2].Home = new Vector3(0f, 0f, 0.10f * hip * sit);
			// (asleep it lies curled on one haunch: the back bent to a side, the front paws laid out under its chin, the hind ones drawn up beside it)
			if (lie > 0f)
			{
				float bend = Curl > 0f ? 1f : Hop > 0f ? 0.35f : 0.8f; Rig.Add(hips, 0f, -20f * bend * lie, 16f * bend * lie); Rig.Add(chest, 2f * lie, 38f * bend * lie, -10f * bend * lie);
				legs[1].Home += new Vector3(0.45f * bend, 0f, 0.62f) * (hip * lie); legs[3].Home += new Vector3(0.75f * bend, 0f, 0.50f) * (hip * lie); legs[0].Home += new Vector3(0.05f, 0f, 0.62f) * (hip * lie); legs[2].Home += new Vector3(0.50f * bend, 0f, 0.75f) * (hip * lie);
			}
			if (tail1 >= 0) Rig.Add(tail1, 0.9f * rise - TailDown * lie, 30f * lie, 0f);
			// the head: at somebody near, about it now and then, into the food, on its paws
			bool had = HasTarget; if (eat > 0.05f || lie > 0.05f) HasTarget = false; Look(gaze, dt, 62f, 34f, Rig.Bind[head], neck, head); HasTarget = had;
			if (Time > lookAt) { lookAt = Time + 2.2f + 3f * Mathf.Abs(Mathf.Sin(Time * 7.7f)); look = HasTarget ? 0f : 34f * Mathf.Sin(Time * 3.1f); } nod = Mathf.Lerp(nod, look * (1f - eat) * (1f - lie) * (1f - fast), Near(3f, dt));
			float chew = eat * Wave(Time * 2.4f), side = Curl > 0f ? 1f : 0.55f; Rig.Add(neck, 0.55f * rise + 3f * go * Wave(run * 2f) + EatNeck * eat + 4f * eat * Wave(Time * 0.7f) + (Hop > 0f ? 24f : 36f) * lie, nod * 0.5f + 34f * side * lie, 0f); Rig.Add(head, 0.2f * rise - 2f * go + EatHead * eat + 3f * chew + (Hop > 0f ? 16f : 8f) * lie, nod * 0.5f + 26f * side * lie, 10f * lie);
			Rig.Add(jaw, 1f + 9f * eat * Mathf.Max(0f, Wave(Time * 2.4f + 0.25f)) + (Wag > 0f ? 9f * (1f - lie) * (1f - eat) * Mathf.Clamp01(Glad + fast) * (0.7f + 0.3f * Wave(Time * 2.2f)) : 0f), 0f, 0f);
			float ears = -14f * fast - (Hop > 0f ? Mathf.Max(118f * lie, 72f * eat) : 10f * lie); Rig.Add(earL, ears, 20f * Twitch(4.1f, 0f), 0f); Rig.Add(earR, ears, -20f * Twitch(5.3f, 1.7f), 0f);
			Eyes(Dead ? Smooth(0.5f, 0.8f, DeadTime) : Mood == PetMood.Sleep ? Smooth(0.7f, 1f, Sleeps) : 0f, dt);
			// carried: the legs hang
			foreach (MonsterLeg l in legs) l.Free = held; LegWeight = Dead ? 1f - Smooth(0.15f, 0.45f, DeadTime) : 1f;
			if (held > 0f) for (int k = 0; k < 2; k++) { float w = 5f * Wave(Time * 0.5f + 0.3f * k); Rig.Add(front[k], (24f + w) * held, 0f, 0f); Rig.Add(back[k], (-22f + w) * held, 0f, 0f); }
		}

		protected override void After(float dt)
		{
			if (tail == null || (Dead && DeadTime > 0.6f)) return; float wag = Wag * Glad * (1f - Sleeps), sleep = S(Sleeps);
			tail.Pull = new Vector3(0f, -(TailDown > 20f ? 9f : 3f) * sleep, 0f); Vector3 right = Facing * Vector3.right;
			tail.Swing(this, dt, i => right * ((i + 1) * (wag * 5.5f * Wave(Time * 2.8f - i * 0.05f) + (1f - wag) * 0.7f * (1f - sleep) * Wave(Time * 0.30f - i * 0.12f)) + (Curl > 0f ? 30f : 9f) * sleep));
		}
	}

	/// <summary>On two feet: duck, parrot, penguin. It waddles, nods as it goes, pecks, and sleeps with its head on its back (a penguin stands).</summary>
	public sealed class BirdMoves : PetMoves
	{
		public float Stride = 0.24f, Waddle = 8f, Bob = 5f, Lean = 18f, EatNeck = 60f, EatNeck2 = 30f, EatHead = 5f; public bool Upright;
		readonly int hips, neck, neck2, head, jaw, tail, wingL, wingR, tipL, tipR; readonly int[] thigh; readonly MonsterLeg[] legs; readonly Gaze gaze = new Gaze(); readonly float belly; float run, look, lookAt, nod, open; bool begun;

		public BirdMoves(MonsterShape s) : base(s,
			new MonsterClip(0.5f).K("*", 0.08f, -9f, 0f, 5f, 0f, 0.015f, -0.02f).K("neck", 0.1f, -14f, 10f, 0f).K("jaw", 0.08f, 26f, 0f, 0f).K("wing?1", 0.10f, 0f, -42f, 34f).K("wing?1", 0.22f, 0f, -36f, -6f).K("wing?1", 0.34f, 0f, -30f, 28f),
			new MonsterClip(1.0f, true).K("*", 0.2f, 0f, 0f, 14f).K("*", 0.55f, 0f, 0f, 80f).K("*", 1.0f, 0f, 0f, 84f).K("wing?1", 0.2f, 0f, -40f, 34f).K("wing?1", 0.7f, 0f, -16f, 12f).K("neck", 0.6f, 22f, 0f, 8f).K("neck2", 0.6f, 16f, 0f, 0f).K("jaw", 0.6f, 12f, 0f, 0f))
		{
			hips = Rig.Find("hips"); neck = Rig.Find("neck"); neck2 = Rig.Find("neck2"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); tail = Rig.Find("tail1"); wingL = Rig.Find("wingL1"); wingR = Rig.Find("wingR1"); tipL = Rig.Find("wingL2"); tipR = Rig.Find("wingR2");
			thigh = new[] { Rig.Find("bL1"), Rig.Find("bR1") }; legs = new[] { Leg("bL1", "bL2", "bL3", 0f, 0, 0.022f), Leg("bR1", "bR2", "bR3", 0.5f, 1, 0.022f) };
			belly = Rig.Bind[hips].y; for (int i = 0; i < s.Points.Length; i++) if (s.Bones[4 * i] == hips) belly = Mathf.Min(belly, s.Points[i].y); StepSlack = 0.025f; SinkMost = 0.03f; TiltPart = 0.4f; SwingPart = 0.46f; Guard("neck", "head", 0.006f);
		}

		protected override void Pose(float dt)
		{
			if (!begun) { begun = true; StrideLength = Stride; }
			Moods(dt); float sit = S(Sat), eat = S(Eats), lie = S(Sleeps), held = S(Carried), up = 1f - held, go = Mathf.Clamp01(Speed / (Stride * 1.1f)) * up, fast = Mathf.Clamp01(Speed / Stride - 3.2f) * up; run += dt * Speed / Mathf.Max(0.05f, Stride);
			float breath = Wave(Time * (lie > 0.5f ? 0.25f : 0.45f)), down = (Upright ? 0f : Mathf.Max(sit, lie)) * Mathf.Max(0f, belly - 0.006f);
			Rig.BodyShift += new Vector3(-0.012f * Waddle / 8f * go * Wave(run), -down + belly * (0.05f * go * Mathf.Abs(Wave(run)) + 0.008f * breath), 0f);
			Rig.Add(hips, Lean * eat + 7f * fast - (Upright ? 4f : -4f) * go * 0.5f, 5f * go * Wave(run + 0.25f), Waddle * go * Wave(run) + (Upright ? 0f : 3f * lie));
			bool had = HasTarget; if (eat > 0.05f || lie > 0.05f) HasTarget = false; Look(gaze, dt, 80f, 30f, Rig.Bind[head], neck2, head); HasTarget = had;
			if (Time > lookAt) { lookAt = Time + 1.6f + 2.6f * Mathf.Abs(Mathf.Sin(Time * 7.7f)); look = HasTarget ? 0f : 52f * Mathf.Sin(Time * 3.1f); } nod = Mathf.Lerp(nod, look * (1f - eat) * (1f - lie) * (1f - fast), Near(7f, dt));
			// (it pecks: down with the head, a bite, a little up)
			float peck = eat * Mathf.Max(0f, Wave(Time * 1.7f)), bob = Bob * go * Wave(run * 2f), back = Upright ? 0f : lie;
			Rig.Add(neck, EatNeck * eat - 12f * peck + bob - Lean * 0.0f * eat + (Upright ? 20f * lie : -16f * back), nod * 0.25f + 62f * back, 0f);
			Rig.Add(neck2, EatNeck2 * eat - bob * 0.6f + (Upright ? 18f * lie : 26f * back), nod * 0.35f + 66f * back, 0f);
			Rig.Add(head, EatHead * eat - bob * 0.4f + (Upright ? 24f * lie : 16f * back) - 0.35f * Waddle * go * 0f, nod * 0.4f + 34f * back + (Upright ? 24f * lie : 0f), -0.6f * Waddle * go * Wave(run));
			Rig.Add(jaw, 1f + 14f * peck + 16f * Twitch(9.7f, 2.2f, 3f) * (1f - lie) * (1f - eat), 0f, 0f);
			// the wings: a beat when it runs or is carried off its feet, a ruffle now and then
			open = Mathf.MoveTowards(open, Mathf.Max(fast, held * 0.25f), dt * 4f); float beat = Wave(Time * 5.5f), ruffle = Twitch(11.3f, 4f, 2.2f) * (1f - lie) * (1f - eat) * Wave(Time * 7f), wide = Upright ? 26f * go * 0.5f + 40f * open : 50f * open;
			float y = Upright ? 0f : -wide, z = Upright ? wide + 10f * open * beat + 7f * Mathf.Abs(ruffle) : 24f * open * beat + 9f * Mathf.Abs(ruffle); Rig.Add(wingL, 0f, y, z); Rig.Add(wingR, 0f, -y, -z); float tip = Upright ? 6f * open * beat : -20f * open; Rig.Add(tipL, 0f, tip, 0f); Rig.Add(tipR, 0f, -tip, 0f);
			Rig.Add(tail, -4f * eat, 9f * Twitch(6.1f, 1f, 2f) * Wave(Time * 6f), 0f);
			Eyes(Dead ? Smooth(0.5f, 0.8f, DeadTime) : Mood == PetMood.Sleep ? Smooth(0.7f, 1f, Sleeps) : 0f, dt);
			foreach (MonsterLeg l in legs) l.Free = held; LegWeight = Dead ? 1f - Smooth(0.15f, 0.45f, DeadTime) : 1f; if (held > 0f) for (int k = 0; k < 2; k++) Rig.Add(thigh[k], (14f + 8f * Wave(Time * 0.7f + 0.5f * k)) * held, 0f, 0f);
		}
	}

	/// <summary>The tortoise: slow, and into its shell when it sleeps, is hurt or is picked up.</summary>
	public sealed class ShellMoves : PetMoves
	{
		readonly int hips, chest, neck, head, jaw, tail; readonly int[] front, back; readonly MonsterLeg[] legs; readonly Gaze gaze = new Gaze(); readonly float belly; float run, look, lookAt, nod, hide; bool begun;

		public ShellMoves(MonsterShape s) : base(s, new MonsterClip(0.4f).K("*", 0.08f, -3f, 0f, 3f, 0f, -0.01f, -0.01f), new MonsterClip(1.2f, true).K("*", 0.3f, 0f, 0f, 6f).K("*", 1.2f, 0f, 0f, 0f, 0f, 0f, 0f).K("neck", 0.9f, 14f, 0f, 8f))
		{
			hips = Rig.Find("hips"); chest = Rig.Find("chest"); neck = Rig.Find("neck"); head = Rig.Find("head"); jaw = Rig.Find("jaw"); tail = Rig.Find("tail1"); front = new[] { Rig.Find("fL1"), Rig.Find("fR1") }; back = new[] { Rig.Find("bL1"), Rig.Find("bR1") };
			legs = new[] { Leg("bL1", "bL2", "bL3", 0f, 0, 0.02f), Leg("fR1", "fR2", "fR3", 0.06f, 0, 0.025f), Leg("bR1", "bR2", "bR3", 0.5f, 1, 0.02f), Leg("fL1", "fL2", "fL3", 0.56f, 1, 0.025f) };
			belly = Rig.Bind[hips].y; for (int i = 0; i < s.Points.Length; i++) if (s.Bones[4 * i] == hips) belly = Mathf.Min(belly, s.Points[i].y); StepSlack = 0.03f; SinkMost = 0.03f; TiltPart = 0.8f; SwingPart = 0.34f;
		}

		protected override void Pose(float dt)
		{
			if (!begun) { begun = true; StrideLength = 0.24f; }
			Moods(dt); bool scared = HurtTime < 3.5f && Speed < 0.1f; hide = Mathf.MoveTowards(hide, Dead ? 0.55f : scared ? 1f : Mathf.Max(S(Sleeps), 0.55f * S(Carried)), dt * (scared ? 5f : 0.9f)); float sit = S(Sat), eat = S(Eats), held = S(Carried), inside = S(hide), down = Mathf.Max(Mathf.Max(sit, scared ? inside : S(Sleeps)), Dead ? Smooth(0.1f, 0.6f, DeadTime) : 0f) * (1f - held), go = Mathf.Clamp01(Speed / 0.12f) * (1f - held); run += dt * Speed / 0.24f;
			Rig.BodyShift += new Vector3(0f, -down * (belly - 0.004f) + 0.004f * go * Mathf.Abs(Wave(run)), 0f); Rig.Add(hips, 1.5f * go * Wave(run * 2f), 2f * go * Wave(run), 2.5f * go * Wave(run));
			bool had = HasTarget; if (eat > 0.05f || inside > 0.05f) HasTarget = false; Look(gaze, dt, 30f, 20f, Rig.Bind[head], neck, head); HasTarget = had; if (Time > lookAt) { lookAt = Time + 3.5f + 3f * Mathf.Abs(Mathf.Sin(Time * 7.7f)); look = HasTarget ? 0f : 30f * Mathf.Sin(Time * 3.1f); } nod = Mathf.Lerp(nod, look * (1f - eat) * (1f - inside), Near(1.6f, dt));
			float chew = eat * Wave(Time * 1.3f); Rig.Shift[neck] += new Vector3(0f, 0.012f * inside, -0.062f * inside + 0.022f * eat); Rig.Shift[head] += new Vector3(0f, -0.030f * inside, -0.066f * inside + 0.012f * eat); Rig.Add(neck, 34f * eat + 4f * chew + 4f * go * Wave(run * 2f), nod * 0.6f, 0f); Rig.Add(head, 4f * eat - 3f * go * Wave(run * 2f), nod * 0.4f, 0f); Rig.Add(jaw, 1f + 12f * Mathf.Max(0f, chew), 0f, 0f); Rig.Add(tail, 0f, 30f * inside, 0f);
			// the legs go in under the shell
			for (int k = 0; k < 2; k++) { float side = k == 0 ? 1f : -1f; Rig.Shift[front[k]] += new Vector3(-0.052f * side, 0.014f, -0.046f) * inside; Rig.Shift[back[k]] += new Vector3(-0.044f * side, 0.014f, 0.046f) * inside; Rig.Add(front[k], -30f * inside + 6f * held * Wave(Time * 0.8f + 0.5f * k), -28f * side * inside, 48f * side * inside); Rig.Add(back[k], 30f * inside + 6f * held * Wave(Time * 0.8f + 0.5f * k + 0.25f), 28f * side * inside, 44f * side * inside); }
			foreach (MonsterLeg l in legs) l.Free = Mathf.Max(held, inside); LegWeight = 1f; Eyes(Dead ? Smooth(0.5f, 0.8f, DeadTime) : Mood == PetMood.Sleep ? Smooth(0.7f, 1f, Sleeps) : 0f, dt);
		}
	}
}
