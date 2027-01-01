using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The ten decorations the big sea monsters leave (DeepDecor; item indexes 29210-29219 in this order, fixed for ever: worlds save them).
	/// What each is called, its model (monsters/Deep*.mon, made by tools/monsters Models/DeepThings*.cs), its box, how its joints move and its
	/// light: plain numbers as in TrophySpecs, read by the sculpting program too. What hangs on a wall has its point in the wall's face: x along
	/// the wall, y up, z out of it.
	/// </summary>
	public static class DeepSpecs
	{
		public static readonly TrophySpecs.Spec[] All =
		{
			new TrophySpecs.Spec { Name = "DI_DeepSquidLamp", Model = "DeepSquidLamp", Display = "The squid's eye", Text = "It always held on to what it found. Now it holds the lamp.", Scale = 1f, GlowDay = 0.35f, Moves = "eye breathe - .02 4.6; tipa sway z 7 3.9; tipb sway x 8 4.7 .3; tipc sway z 6 5.3 .6", Glow = "pulse", LightColor = 0x58e0d0, LightRange = 4.5f, LightPower = 1.15f, LightAt = new Vector3(0f, 0.52f, 0.05f), Middle = new Vector3(0f, 0.33f, 0f), Size = new Vector3(0.50f, 0.66f, 0.50f) },
			new TrophySpecs.Spec { Name = "DI_DeepHammerRack", Model = "DeepHammerRack", Display = "Hammerhead rack", Text = "It looks both ways at once, so nobody takes your hat.", Scale = 1f, GlowDay = 0.2f, Moves = "lampl sway z 4 3.7; lampr sway z 4 4.3 .4", Glow = "candle", LightColor = 0xffb050, LightRange = 3.6f, LightPower = 0.9f, LightAt = new Vector3(0f, -0.10f, 0.42f), Middle = new Vector3(0f, 0f, 0.22f), Size = new Vector3(0.90f, 0.60f, 0.44f) },
			new TrophySpecs.Spec { Name = "DI_DeepRayKite", Model = "DeepRayKite", Display = "Thunder ray kite", Text = "Best flown indoors. It has had enough of storms.", Scale = 1f, GlowDay = 0.12f, GlowNight = 0.8f, Moves = "wingl sway y 9 3.6; wingr sway y -9 3.6; tail sway z 8 4.4; tailtip sway z 12 4.4 .2; ribbon sway z -9 3.9 .5", Glow = "storm", LightColor = 0x70b0ff, LightRange = 3f, LightPower = 0.7f, LightAt = new Vector3(0f, 0.05f, 0.35f), Middle = new Vector3(0f, 0f, 0.12f), Size = new Vector3(1.10f, 1.00f, 0.24f) },
			new TrophySpecs.Spec { Name = "DI_DeepWhorl", Model = "DeepWhorl", Display = "The tooth whorl", Text = "All the teeth it ever had, in the order it had them.", Scale = 1f, GlowDay = 0f, Moves = "whorl turn x 8", Middle = new Vector3(0f, 0.31f, 0f), Size = new Vector3(0.26f, 0.62f, 0.54f) },
			new TrophySpecs.Spec { Name = "DI_DeepSaw", Model = "DeepSaw", Display = "The mounted saw", Text = "It cuts no wood any more. It still cuts a conversation short.", Scale = 1f, GlowDay = 0f, Moves = "tassel sway z 5 4.1", Middle = new Vector3(0f, 0f, 0.07f), Size = new Vector3(1.30f, 0.36f, 0.14f) },
			new TrophySpecs.Spec { Name = "DI_DeepJaws", Model = "DeepJaws", Display = "The great jaws", Text = "Wide enough to walk through. Please do not.", Scale = 1f, GlowDay = 0f, Moves = "lower sway x 2.2 6.1", Middle = new Vector3(0f, 0.46f, 0f), Size = new Vector3(0.66f, 0.92f, 0.50f) },
			new TrophySpecs.Spec { Name = "DI_DeepNeck", Model = "DeepNeck", Display = "The long neck", Text = "Every bone found and put in its place. There was one left over.", Scale = 1f, GlowDay = 0f, Moves = "neck1 sway y 3 7.3; neck2 sway y 5 7.3 .1; head sway y 9 7.3 .2", Middle = new Vector3(0f, 0.34f, 0f), Size = new Vector3(0.44f, 0.68f, 0.84f) },
			new TrophySpecs.Spec { Name = "DI_DeepCrabGarden", Model = "DeepCrabGarden", Display = "Crab shell garden", Text = "It walked the sea bed for a hundred years. Now the sea bed sits on it.", Scale = 1f, GlowDay = 0.25f, GlowNight = 1f, Moves = "weeda sway z 6 3.9; weedb sway x 7 4.6 .3; anem breathe - .05 3.4", Glow = "pulse", LightColor = 0x90f0a0, LightRange = 3f, LightPower = 0.75f, LightAt = new Vector3(0f, 0.55f, 0f), Middle = new Vector3(0f, 0.30f, 0f), Size = new Vector3(0.72f, 0.60f, 0.62f) },
			new TrophySpecs.Spec { Name = "DI_DeepSkull", Model = "DeepSkull", Display = "The armoured skull", Text = "It never needed a helmet. It was one.", Scale = 1f, GlowDay = 0.1f, GlowNight = 0.75f, Moves = "jaw sway x 2.5 5.7", Glow = "candle", LightColor = 0xff9040, LightRange = 2.6f, LightPower = 0.6f, LightAt = new Vector3(0f, 0.04f, 0.40f), Middle = new Vector3(0f, 0f, 0.19f), Size = new Vector3(0.96f, 0.84f, 0.38f) },
			new TrophySpecs.Spec { Name = "DI_DeepShellLamp", Model = "DeepShellLamp", Display = "The chambered lamp", Text = "A room for every year, and a light in each of them.", Scale = 1f, GlowDay = 0.3f, Moves = "shell sway y 4 9", Glow = "steady", LightColor = 0xffc890, LightRange = 4.5f, LightPower = 1.1f, LightAt = new Vector3(0f, 0.34f, 0.25f), Middle = new Vector3(0f, 0.29f, 0f), Size = new Vector3(0.50f, 0.58f, 0.30f) },
		};
		static readonly HashSet<string> walls = new HashSet<string> { "DI_DeepHammerRack", "DI_DeepRayKite", "DI_DeepSaw", "DI_DeepSkull" };
		/// <summary>Hangs on a wall; the others stand on a floor or a table.</summary>
		public static bool OnWall(string name) { return walls.Contains(name); }
		public static TrophySpecs.Spec Find(string name) { foreach (TrophySpecs.Spec s in All) if (s.Name == name) return s; return null; }
	}
}
