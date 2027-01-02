using System;

namespace DynamicIslands.Editor
{
	/// <summary>How hard the ten sea giants press: their rests, their attacks in pairs, how often they turn on whoever stabs them; by tier (1 medium, 2 hard, 3 very hard).
	/// Kept with the movements, so that the modelling tool fights whole fights with the same numbers as the game (sculpt fight Name -duel).</summary>
	public static class DeepPace
	{
		static readonly float[] rest = { 1f, 1f, 0.85f, 0.72f }, pair = { 0f, 0.2f, 0.4f, 0.55f }, turns = { 0f, 0.15f, 0.4f, 0.5f };
		/// <summary>Its rests, as a share of each attack's own; shorter still below half its health (not the medium ones).</summary>
		public static float Rest(int tier, bool raging) { return rest[tier] * (raging ? 0.68f : 1f); }
		/// <summary>How often a second attack comes straight after the first; never a third.</summary>
		public static float Pair(int tier, bool raging) { return Math.Min(0.85f, pair[tier] * (raging ? 1.4f : 1f)); }
		/// <summary>How often, stabbed, it turns on them at once instead of darting off.</summary>
		public static float Turns(int tier) { return turns[tier]; }
		/// <summary>How much rather it takes this attack as the second of a pair: one that has to be dodged another way than the first.</summary>
		public static float Other(DeepAway first, DeepAway second) { return first == second ? 1f : 4f; }
		/// <summary>Seconds between the two of a pair. The second is announced as fully as any other attack.</summary>
		public const float Gap = 0.2f;
	}

	/// <summary>Tests: the faults of somebody who fights one of them for the first times. Of every ten attacks one isn't seen at all, one is seen late, from one they swim the wrong way; the others they see after a human's moment.
	/// The same seed gives the same faults, so that two fights can be compared.</summary>
	public sealed class DeepFaults
	{
		public enum Fault { None, Blind, Late, Wrong }
		static readonly Fault[] ten = { Fault.Blind, Fault.Late, Fault.Wrong, Fault.None, Fault.None, Fault.None, Fault.None, Fault.None, Fault.None, Fault.None };
		readonly Random dice; readonly Fault[] deck = (Fault[])ten.Clone(); int next = ten.Length;
		public DeepFaults(int seed) { dice = new Random(seed); }
		/// <summary>What they do about the attack that begins now, when they see it (seconds after it begins), and to which side they would go (1 or -1).</summary>
		public Fault Next(out float sees, out float side)
		{
			if (next >= deck.Length) { next = 0; for (int i = deck.Length - 1; i > 0; i--) { int k = dice.Next(i + 1); Fault f = deck[i]; deck[i] = deck[k]; deck[k] = f; } }
			Fault now = deck[next++]; float r = (float)dice.NextDouble(); side = dice.Next(2) == 0 ? -1f : 1f;
			sees = now == Fault.Blind ? 99f : now == Fault.Late ? 1f + 0.5f * r : 0.3f + 0.55f * r; return now;
		}
		/// <summary>The way they swim from it: the right one, or the wrong one (back where it should be aside, aside where it should be back or up).</summary>
		public static DeepAway Way(DeepAway right, Fault f) { return f != Fault.Wrong ? right : right == DeepAway.Side ? DeepAway.Back : DeepAway.Side; }
	}
}
