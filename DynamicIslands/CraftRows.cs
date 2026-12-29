using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Raft's crafting menu with everything the mod adds (12-29): an upgrade or a deep-sea tool of a tool that has no group in
	/// Raft (shovel, flippers, detector...) stands in that tool's row and not in one of its own further down; what the monsters
	/// give stands in a row "Monster gear" and not among the leather armour (blades: "Blades", not among the spears), whose row had grown to ten things and pushed the
	/// recipe box off a narrow screen; and no row is longer than Most: the rest goes in a row below with the same title.
	/// </summary>
	[HarmonyPatch(typeof(CraftingMenu), "InitializeRecipes")]
	static class CraftRows
	{
		/// <summary>The recipe box beside a row of seven still ends inside a screen of 8:9.</summary>
		public const int Most = 7;
		public const string Own = "CI:";
		static readonly Regex blade = new Regex("Sword|Machete");

		static void Postfix(CraftingMenu __instance)
		{
			try { Sort(Traverse.Create(__instance).Field("allRecipes").GetValue<Dictionary<CraftingCategory, List<RecipeItem>>>()); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Crafting menu rows: " + e.Message); }
		}

		internal static void Sort(Dictionary<CraftingCategory, List<RecipeItem>> all)
		{
			if (all == null) return; var base0 = new Dictionary<Item_Base, Item_Base>();
			foreach (ExtraUpgrades.Upgrade u in ExtraUpgrades.Registered.Concat(RareOres.Items.Where(x => x.Sculpted && x.Item != null))) if (u.Base != null && (u.Sculpted || (!u.Plain && !u.Cosmetic && !u.Gear))) base0[u.Item] = u.Base;
			var gear = new HashSet<Item_Base>(MonsterGear.Items.Where(u => u.Item != null).Select(u => u.Item));
			foreach (List<RecipeItem> rows in all.Values)
			{
				foreach (RecipeItem row in rows.ToList())
				{
					// (alone in a row without a title: to the tool it comes from, when that is in the same list)
					if (row.recipes.Count != 1 || !string.IsNullOrEmpty(row.subCategory)) continue; Item_Base from; if (!base0.TryGetValue(row.recipes[0], out from)) continue;
					RecipeItem home = rows.FirstOrDefault(r => r != row && r.recipes.Contains(from)); if (home == null) continue; home.recipes.Add(row.recipes[0]); rows.Remove(row);
				}
				foreach (RecipeItem row in rows.ToList())
				{
					if (row.recipes.Count <= Most) continue; string name = row.recipes.Any(i => blade.IsMatch(i.UniqueName)) ? "Blades" : "Monster gear"; bool blades = name[0] == 'B';
					List<Item_Base> odd = row.recipes.Where(i => blades ? blade.IsMatch(i.UniqueName) : gear.Contains(i)).ToList(); if (odd.Count == 0 || odd.Count == row.recipes.Count) continue;
					row.recipes.RemoveAll(odd.Contains); int order = Order(row.recipes[0]); foreach (Item_Base i in odd) { Traverse t = Traverse.Create(i.settings_recipe); t.Field("subCategory").SetValue(Own + name); t.Field("categoryOrder").SetValue(order); }
					rows.Insert(rows.IndexOf(row) + 1, new RecipeItem(Own + name, odd.ToArray()));
				}
				foreach (RecipeItem row in rows.ToList())
				{
					RecipeItem r = row; int at = rows.IndexOf(row);
					while (r.recipes.Count > Most) { int order = Order(r.recipes[0]); Item_Base[] rest = r.recipes.Skip(Most).ToArray(); r.recipes.RemoveRange(Most, r.recipes.Count - Most); Traverse.Create(rest[0].settings_recipe).Field("categoryOrder").SetValue(order); rows.Insert(++at, r = new RecipeItem(row.subCategory, rest)); }
				}
			}
		}
		static int Order(Item_Base i) { return Traverse.Create(i.settings_recipe).Field("categoryOrder").GetValue<int>(); }
	}

	/// <summary>The rows in their order: Raft puts each at the place of its number, so two with one number (a row and what was split
	/// from it) come out the wrong way round, or far apart.</summary>
	[HarmonyPatch(typeof(CraftingMenu), "SelectCraftingCategory")]
	static class CraftRowOrder
	{
		static void Postfix(CraftingMenu __instance, CraftingCategory category)
		{
			try
			{
				Traverse t = Traverse.Create(__instance); var all = t.Field("allRecipes").GetValue<Dictionary<CraftingCategory, List<RecipeItem>>>(); var items = t.Field("recipeMenuItems").GetValue<List<RecipeMenuItem>>(); List<RecipeItem> rows; if (all == null || items == null || !all.TryGetValue(category, out rows)) return;
				var place = new Dictionary<Item_Base, int>(); int n = 0; foreach (RecipeItem row in rows.OrderBy(r => r.CategoryOrder)) { foreach (Item_Base i in row.recipes) place[i] = n; n++; }
				var shown = new List<KeyValuePair<int, Transform>>(); foreach (RecipeMenuItem i in items) { if (i == null || !i.gameObject.activeSelf) continue; Item_Base first = Traverse.Create(i).Field("m_firstItem").GetValue<Item_Base>(); int at; shown.Add(new KeyValuePair<int, Transform>(first != null && place.TryGetValue(first, out at) ? at : n, i.transform)); }
				foreach (var i in shown.OrderBy(x => x.Key)) i.Value.SetAsLastSibling();
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Crafting menu rows: " + e.Message); }
		}
	}

	/// <summary>Raft hides the title of a group it has no translation of.</summary>
	[HarmonyPatch(typeof(ItemInstance_Recipe), "get_LocalizedSubCategory")]
	static class CraftRowNames { static void Postfix(ItemInstance_Recipe __instance, ref string __result) { string sub = __instance.SubCategory; if (sub != null && sub.StartsWith(CraftRows.Own, StringComparison.Ordinal)) __result = sub.Substring(CraftRows.Own.Length); } }

	/// <summary>The title of a row of the mod's own ("CI:Monster gear" is no term of Raft's).</summary>
	[HarmonyPatch(typeof(RecipeMenuItem), "AttachRecipes")]
	static class CraftRowTitles
	{
		static void Postfix(RecipeMenuItem __instance)
		{
			try
			{
				if (__instance.SubItemCount < 2) return; Traverse t = Traverse.Create(__instance); Item_Base first = t.Field("m_firstItem").GetValue<Item_Base>(); string sub = first != null ? first.settings_recipe.SubCategory : null;
				Text text = sub != null && sub.StartsWith(CraftRows.Own, StringComparison.Ordinal) ? t.Field("text_subCategory").GetValue<Text>() : null; if (text != null) text.text = sub.Substring(CraftRows.Own.Length);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Crafting menu rows: " + e.Message); }
		}
	}
}
