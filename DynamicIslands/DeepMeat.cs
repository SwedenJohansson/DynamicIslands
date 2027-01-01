using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>The meat of the big sea monsters, raw (29220) and grilled (29221): shark meat for the grills and the stomach, a fifth more filling. It lies on
	/// Raft's grills as Raft's shark meat does, in its own shape (MonsterGearParts.Grill), and our grills are copies of Raft's.</summary>
	public static class DeepMeat
	{
		public const string Raw = "DI_RawDeepMeat", Done = "DI_CookedDeepMeat", Like = "Raw_Shark", Model = "FoodDeepMeat"; public const int Index = 29220; public const float Filling = 1.2f;

		internal static List<Upgrade> Defs()
		{
			Upgrade raw = One(Index, Raw, "Raw deep sea steak", Model, "Dark, heavy meat from something very big. Cook it on a grill first."), done = One(Index + 1, Done, "Grilled deep sea steak", Model + "Cooked", "A steak as thick as a plank. It fills more than shark does.");
			// (the grilled one is a copy of what Raft makes of shark meat: found when it is made)
			done.CookedOf = Like; raw.Finish = item => { item.settings_cookable = item.settings_cookable.Clone(); };
			done.Finish = item => { item.settings_consumeable = item.settings_consumeable.Clone(); Traverse t = Traverse.Create(item.settings_consumeable); foreach (string f in new[] { "hungerYield", "bonusHungerYield" }) t.Field(f).SetValue(Mathf.Round(t.Field(f).GetValue<float>() * Filling)); };
			return new List<Upgrade> { raw, done };
		}
		static Upgrade One(int index, string name, string display, string model, string text)
		{
			return new Upgrade { Index = index, Name = name, BaseName = Like, Display = display, Tint = Color.white, ShineColor = Color.white, Icon = model, Model = model, HideBase = true, Held = o => { }, Description = text, Gear = true, CostFactor = 0, OwnCost = "" };
		}

		/// <summary>After all are made: what a grill makes of the raw one.</summary>
		internal static void Link()
		{
			Upgrade raw = DeepGear.Find(Raw), done = DeepGear.Find(Done); if (raw == null || done == null || raw.Item == null || done.Item == null || raw.Item.settings_cookable == null) return;
			Traverse.Create(raw.Item.settings_cookable).Field("cookingResult").SetValue(new Cost(done.Item, 1));
		}
	}
}
