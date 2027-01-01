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
			new TrophySpecs.Spec { Name = "DI_DeepSquidLamp", Model = "DeepSquidLamp", Display = "The squid's eye", Text = "It always held on to what it found. Now it holds the lamp.", Scale = 1.3f, GlowDay = 0.35f, Moves = "eye breathe - .02 4.6; tipa sway z 7 3.9; tipb sway x 8 4.7 .3; tipc sway z 6 5.3 .6", Glow = "pulse", LightColor = 0x58e0d0, LightRange = 4.5f, LightPower = 1.15f, LightAt = new Vector3(0f, 0.68f, 0.07f), Middle = new Vector3(0f, 0.397f, 0f), Size = new Vector3(0.506f, 0.800f, 0.460f) },
			new TrophySpecs.Spec { Name = "DI_DeepSeaHammer", Model = "DeepSeaHammer", Display = "The sea hammer", Text = "A hammer from a hammerhead. Somebody had to.", Scale = 1f, GlowDay = 0.2f, Moves = "lampl sway z 4 3.7; lampr sway z 4 4.3 .4", Glow = "candle", LightColor = 0xffb050, LightRange = 3.6f, LightPower = 0.9f, LightAt = new Vector3(0.20f, -0.14f, 0.24f), Middle = new Vector3(0.026f, -0.011f, 0.109f), Size = new Vector3(0.912f, 0.410f, 0.219f) },
			new TrophySpecs.Spec { Name = "DI_DeepRayKite", Model = "DeepRayKite", Display = "Thunder ray kite", Text = "Best flown indoors. It has had enough of storms.", Scale = 1f, GlowDay = 0.12f, GlowNight = 0.8f, Moves = "wingl sway y 9 3.6; wingr sway y -9 3.6; tail sway z 8 4.4; tailtip sway z 12 4.4 .2; ribbon sway z -9 3.9 .5", Glow = "storm", LightColor = 0x70b0ff, LightRange = 3f, LightPower = 0.7f, LightAt = new Vector3(0f, 0.05f, 0.35f), Middle = new Vector3(-0.000f, -0.010f, 0.063f), Size = new Vector3(1.089f, 1.054f, 0.126f) },
			new TrophySpecs.Spec { Name = "DI_DeepWhorl", Model = "DeepWhorl", Display = "The tooth whorl", Text = "All the teeth it ever had, in the order it had them.", Scale = 1f, GlowDay = 0f, Moves = "whorl turn z -9", Middle = new Vector3(0.022f, 0.298f, -0.000f), Size = new Vector3(0.393f, 0.596f, 0.184f) },
			new TrophySpecs.Spec { Name = "DI_DeepSaw", Model = "DeepSaw", Display = "The mounted saw", Text = "It cuts no wood any more. It still cuts a conversation short.", Scale = 1f, GlowDay = 0f, Moves = "tassel sway z 5 4.1", Middle = new Vector3(-0.005f, -0.036f, 0.062f), Size = new Vector3(1.191f, 0.371f, 0.123f) },
			new TrophySpecs.Spec { Name = "DI_DeepJaws", Model = "DeepJaws", Display = "The great jaws", Text = "Wide enough to walk through. Please do not.", Scale = 1.4f, GlowDay = 0f, Moves = "lower sway x 2.2 6.1", Middle = new Vector3(0.000f, 0.486f, 0.086f), Size = new Vector3(0.513f, 0.983f, 0.793f) },
			new TrophySpecs.Spec { Name = "DI_DeepNeck", Model = "DeepNeck", Display = "The long neck", Text = "Every bone found and put in its place. There was one left over.", Scale = 1f, GlowDay = 0f, Moves = "neck1 sway y 3 7.3; neck2 sway y 5 7.3 .1; head sway y 9 7.3 .2", Middle = new Vector3(0.001f, 0.325f, -0.033f), Size = new Vector3(0.556f, 0.653f, 0.784f) },
			new TrophySpecs.Spec { Name = "DI_DeepCrabGarden", Model = "DeepCrabGarden", Display = "Crab shell garden", Text = "It walked the sea bed for a hundred years. Now the sea bed sits on it.", Scale = 1f, GlowDay = 0.25f, GlowNight = 1f, Moves = "weeda sway z 6 3.9; weedb sway x 7 4.6 .3; anem breathe - .05 3.4", Glow = "pulse", LightColor = 0x90f0a0, LightRange = 3f, LightPower = 0.75f, LightAt = new Vector3(0f, 0.55f, 0f), Middle = new Vector3(-0.000f, 0.254f, 0.029f), Size = new Vector3(0.658f, 0.493f, 0.550f) },
			new TrophySpecs.Spec { Name = "DI_DeepPlateShield", Model = "DeepPlateShield", Display = "The plate shield", Text = "Nothing ever bit through it. It did the biting itself.", Scale = 1.2f, GlowDay = 0.15f, GlowNight = 0.8f, Moves = "ember breathe - .04 3.3", Glow = "candle", LightColor = 0xff9040, LightRange = 2.6f, LightPower = 0.6f, LightAt = new Vector3(0f, 0f, 0.34f), Middle = new Vector3(-0.011f, 0.009f, 0.094f), Size = new Vector3(0.878f, 0.918f, 0.200f) },
			new TrophySpecs.Spec { Name = "DI_DeepShellLamp", Model = "DeepShellLamp", Display = "The chambered lamp", Text = "A room for every year, and a light in each of them.", Scale = 1f, GlowDay = 0.3f, Moves = "shell sway y 4 9", Glow = "steady", LightColor = 0xffc890, LightRange = 4.5f, LightPower = 1.1f, LightAt = new Vector3(0f, 0.34f, 0.25f), Middle = new Vector3(0.036f, 0.219f, 0.000f), Size = new Vector3(0.437f, 0.445f, 0.293f) },
		};
		/// <summary>Their heads (DeepHeads; item indexes 29222-29231 in this order, fixed for ever), on a stand: joint "head" is the head alone, its point in the middle of its neck.</summary>
		public static readonly TrophySpecs.Spec[] Heads =
		{
			new TrophySpecs.Spec { Name = "DI_DeepHeadSquid", Model = "DeepHeadSquid", Display = "Colossal squid head", Text = "It sees you from both sides at once.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(-0.006f, 0.305f, 0.295f), Size = new Vector3(0.442f, 0.617f, 0.726f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadHammer", Model = "DeepHeadHammer", Display = "Hammerhead head", Text = "There is no better word for it.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(-0.000f, 0.228f, 0.195f), Size = new Vector3(0.676f, 0.464f, 0.524f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadRay", Model = "DeepHeadRay", Display = "Thunder ray head", Text = "It still tingles a little.", Scale = 1f, GlowDay = 0.15f, GlowNight = 0.6f, Moves = "", Middle = new Vector3(0.000f, 0.217f, 0.243f), Size = new Vector3(0.736f, 0.444f, 0.614f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadWhorl", Model = "DeepHeadWhorl", Display = "Whorl shark head", Text = "Nobody believes the teeth until they see them.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(-0.002f, 0.248f, 0.248f), Size = new Vector3(0.311f, 0.507f, 0.631f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadSaw", Model = "DeepHeadSaw", Display = "Sawfish head", Text = "Mind the edges when you dust it.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(0.000f, 0.425f, 0.015f), Size = new Vector3(0.395f, 0.858f, 0.261f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadMosa", Model = "DeepHeadMosa", Display = "Mosasaur head", Text = "It looked at the raft in just this way.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(-0.000f, 0.191f, 0.291f), Size = new Vector3(0.282f, 0.392f, 0.717f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadPlesio", Model = "DeepHeadPlesio", Display = "Plesiosaur head", Text = "The long part did not fit in the net.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(-0.002f, 0.170f, 0.297f), Size = new Vector3(0.315f, 0.341f, 0.728f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadCrab", Model = "DeepHeadCrab", Display = "Spider crab head", Text = "It keeps its pincers where you can see them.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(0.002f, 0.225f, 0.355f), Size = new Vector3(0.603f, 0.451f, 0.844f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadArmoured", Model = "DeepHeadArmoured", Display = "Armoured fish head", Text = "Four hundred million years old, and as cross as ever.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(0.000f, 0.328f, 0.238f), Size = new Vector3(0.529f, 0.671f, 0.618f) },
			new TrophySpecs.Spec { Name = "DI_DeepHeadNautilus", Model = "DeepHeadNautilus", Display = "Giant nautilus head", Text = "It came out of its shell in the end.", Scale = 1f, GlowDay = 0.05f, Moves = "", Middle = new Vector3(0.001f, 0.275f, 0.281f), Size = new Vector3(0.459f, 0.559f, 0.695f) },
		};
		static readonly HashSet<string> walls = new HashSet<string> { "DI_DeepSeaHammer", "DI_DeepRayKite", "DI_DeepSaw", "DI_DeepPlateShield" };
		/// <summary>Hangs on a wall; the others stand on a floor or a table.</summary>
		public static bool OnWall(string name) { return walls.Contains(name); }
		public static TrophySpecs.Spec Find(string name) { foreach (TrophySpecs.Spec s in All) if (s.Name == name) return s; foreach (TrophySpecs.Spec s in Heads) if (s.Name == name) return s; return null; }
	}
}
