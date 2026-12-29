using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Rare ores from the sea floor and what is made of them (the user 2026-12-28; plan: _ProjectDocs/plans/PLAN_ORES.md, plans/ores/SPEC.md).
	///   - Six ores. Four are melted in Raft's smelter first (Melts); pearls and amber are ready as they are found. Where they are found: OreFinds.
	///   - 27 things, learned at Raft's NORMAL research table by Raft's own rules (all they cost has been researched) and made in its crafting menu.
	///   - Everything that does something is used up: things in the hand and on the body have uses (OreHand, OreWorn), placed ones run on their
	///     ore (OreBlock, OreWorld) and stop until another is put in. Only looks (window, path stones, chessboard) stay for good.
	/// Items are made and saved as the extra upgrades are (ExtraUpgrades.Make). Item indexes 29300-29336: fixed for ever, worlds save them.
	/// The world option WorldOptions.NoOres ("No rare ores") leaves the ores off the sea floor; what a player has keeps working.
	/// </summary>
	public static class RareOres
	{
		public const int FirstIndex = 29300, Count = 48;
		public const string Pearl = "DI_BlackPearl", Amber = "DI_Amber";

		/// <summary>What a placed thing runs on: a full load of it is <see cref="Full"/> (days, nights, repairs, bites...), which one Ore gives.</summary>
		public sealed class Fuel
		{
			public string Item, Ore, OreName, Unit; public float Full; public bool ByDay;
			public Fuel(string item, string ore, string oreName, float full, string unit, bool byDay) { Item = item; Ore = ore; OreName = oreName; Full = full; Unit = unit; ByDay = byDay; }
		}
		public static readonly Fuel[] Fuels =
		{
			new Fuel("DI_HomingBeacon", "DI_Emerald", "an emerald", 10f, "days", true), new Fuel("DI_MoonLamp", "DI_Moonstone", "a moonstone", 20f, "nights", true), new Fuel("DI_MoonBuoy", "DI_Moonstone", "a moonstone", 20f, "nights", true),
			new Fuel("DI_SharkSpikes", "DI_Obsidian", "obsidian glass", 4f, "bites", false), new Fuel("DI_WarmNest", "DI_Amber", "amber", 4f, "young", false), new Fuel("DI_RaftMagnet", "DI_StarIronIngot", "a star iron ingot", 500f, "things", false),
			new Fuel("DI_RepairAnvil", "DI_StarIronIngot", "a star iron ingot", 10f, "repairs", false), new Fuel("DI_LightningMast", "DI_StarIronIngot", "a star iron ingot", 6f, "strikes", false), new Fuel("DI_WeatherGlobe", "DI_StarIronIngot", "a star iron ingot", 20f, "days", true),
			new Fuel("DI_RaftFigurehead", "DI_Emerald", "an emerald", 20f, "bites", false),
		};
		public static Fuel FuelOf(string item) { return Fuels.FirstOrDefault(f => f.Item == item); }

		/// <summary>Raw ore -> what the smelter makes of it, how many.</summary>
		public static readonly string[][] Melts = { new[] { "DI_RoughEmerald", "DI_Emerald", "1" }, new[] { "DI_RoughMoonstone", "DI_Moonstone", "1" }, new[] { "DI_RawObsidian", "DI_Obsidian", "1" }, new[] { "DI_StarIronLump", "DI_StarIronIngot", "2" } };

		internal static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [ores] " + msg); }
		internal static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [ores] " + msg); }

		static List<Upgrade> items;
		public static List<Upgrade> Items { get { return items ?? (items = Defs()); } }
		public static Upgrade Find(string name) { return Items.FirstOrDefault(u => u.Name == name); }
		public static Item_Base Item(string name) { Upgrade u = Find(name); return u != null ? u.Item : null; }
		public static bool Is(string name) { return name != null && name.StartsWith("DI_", StringComparison.Ordinal) && Items.Any(u => u.Name == name); }

		static readonly Color White = Color.white;
		/// <summary>A place of its own on the body: Raft only asks whether two worn things have the same one (7, the zipline tool's, would let its wearer ride).</summary>
		const EquipSlotType Neck = (EquipSlotType)20;

		static Upgrade It(int i, string name, string from, string display, string icon, string text)
		{
			return new Upgrade { Index = FirstIndex + i, Name = name, BaseName = from, Display = display, Tint = White, ShineColor = White, Icon = icon, Description = text, Gear = true, Plain = true, CostFactor = 0, OwnCost = "" };
		}
		static Upgrade Seen(Upgrade u) { u.Model = u.Icon; u.HideBase = true; return u; }
		static Upgrade Raw(int i, string name, string display, string text) { return Seen(It(i, name, "MetalOre", display, "Item" + name.Substring(3), text)); }
		static Upgrade Stuff(int i, string name, string display, string text) { return Seen(It(i, name, "Leather", display, "Item" + name.Substring(3), text)); }

		/// <summary>Something made: its cost, where it stands in the crafting menu, how many at once.</summary>
		static Upgrade Made(int i, string name, string from, string display, string model, string cost, CraftingCategory menu, int makes, string text)
		{
			Upgrade u = It(i, name, from, display, model, text); u.OwnCost = cost; u.Finish = item => Menu(item, menu, makes); return u;
		}
		static void Menu(Item_Base item, CraftingCategory menu, int makes)
		{
			Traverse r = Traverse.Create(item.settings_recipe); r.Field("craftingCategory").SetValue(menu); r.Field("categoryOrder").SetValue(900); r.Field("subCategory").SetValue(""); r.Field("subCatergoryOrder").SetValue(0);
			r.Field("learnedFromBeginning").SetValue(false); r.Field("learnedViaBlueprint").SetValue(false); r.Field("amountToCraft").SetValue(makes);
			if (item.settings_buildable != null) Traverse.Create(item.settings_buildable).Field("primaryPaintAxis").SetValue(Axis.None);
		}

		/// <summary>A thing for the hand: Raft holds it like a drumstick (OreHand does the rest). Used up after so many uses, or one of a stack each time.</summary>
		static Upgrade Hand(int i, string name, string display, string model, string cost, int makes, int uses, string text)
		{
			Upgrade u = Made(i, name, "Raw_Drumstick", display, model, cost, CraftingCategory.Tools, makes, text); u.Uses = uses; u.HideBase = true; u.Held = o => OreHand.Put(o, name);
			var menu = u.Finish; u.Finish = item => { menu(item); NoFood(item); Traverse.Create(item.settings_Inventory).Field("stackSize").SetValue(uses > 1 ? 1 : 20); Traverse s = Traverse.Create(item.settings_usable); s.Field("consumeUseAmount").SetValue(0); s.Field("animationOnUse").SetValue(name == "DI_MoonFlare" ? PlayerAnimation.Trigger_Plant : PlayerAnimation.None); s.Field("allowHoldButton").SetValue(false); s.Field("useButtonCooldown").SetValue(0.6f); }; return u;
		}
		/// <summary>The drumstick's own ways off it: neither eaten nor cooked.</summary>
		static void NoFood(Item_Base item)
		{
			Item_Base plain = ItemManager.GetItemByName("Leather"); if (plain == null) return;
			if (plain.settings_cookable != null) item.settings_cookable = plain.settings_cookable.Clone(); if (plain.settings_consumeable != null) item.settings_consumeable = plain.settings_consumeable.Clone();
		}

		static Upgrade Worn(int i, string name, string display, string model, EquipSlotType slot, string cost, int uses, string text)
		{
			Upgrade u = Made(i, name, "Equipment_LeatherChest", display, model, cost, CraftingCategory.Equipment, 1, text); u.Uses = uses; u.HideBase = true; u.Worn = e => { var a = e as Equipment_ArmorPiece; if (a != null) { a.armorValue = 0; a.hasDurability = false; } };
			var menu = u.Finish; u.Finish = item => { menu(item); item.settings_equipment = item.settings_equipment.Clone(); Traverse t = Traverse.Create(item.settings_equipment); if (t.Field("slotType").FieldExists()) t.Field("slotType").SetValue(slot); else Warn("Raft's equipment has no slotType"); }; return u;
		}

		static Upgrade Placed(int i, string name, string display, string model, Vector3 box, string cost, CraftingCategory menu, int makes, string text)
		{
			Upgrade u = Made(i, name, Trophies.BaseName, display, model, cost, menu, makes, text); u.PrefabSetup = go => OreBlock.Stand(go, name, box); return u;
		}

		/// <summary>One of Raft's own tools made of an ore (OreTools): in its row of the crafting menu, with a whole model of its own (UpgradeSculptSpecs); uses = times Raft's.</summary>
		static Upgrade Tool(int i, string name, string from, string display, string cost, CraftingCategory menu, float uses, string text, Action<GameObject> held)
		{
			Upgrade u = It(i, name, from, display, null, text); u.OwnCost = cost; u.Held = held; u.Sculpted = true; u.UsesTimes = uses;
			u.Finish = item => { Item_Base like = ItemManager.GetItemByName(from); ItemInstance_Recipe b = like != null ? like.settings_recipe : null; /* (u.Base is set only later) */ string row = b != null ? b.SubCategory : ""; int order = b != null ? b.SubCategoryOrder : 0; Menu(item, b != null ? b.CraftingCategory : menu, 1); Traverse r = Traverse.Create(item.settings_recipe); r.Field("subCategory").SetValue(row ?? ""); r.Field("subCatergoryOrder").SetValue(order + 50); };
			return u;
		}

		static List<Upgrade> Defs()
		{
			const CraftingCategory Tools = CraftingCategory.Tools, Other = CraftingCategory.Other, Decor = CraftingCategory.Decorations, Way = CraftingCategory.Navigation, Arms = CraftingCategory.Weapons;
			var l = new List<Upgrade>
			{
				Raw(0, "DI_RoughEmerald", "Rough emerald", "Green crystals in grey rock. The heat of a smelter frees the emerald."),
				Stuff(1, "DI_Emerald", "Emerald", "A clear green stone. Good for finding things, and for finding the way home."),
				Raw(2, "DI_RoughMoonstone", "Rough moonstone", "A pale stone in a grey crust; it glows a little. The heat of a smelter takes the crust off."),
				Stuff(3, "DI_Moonstone", "Moonstone", "It shines by itself when it is dark."),
				Raw(4, "DI_RawObsidian", "Raw obsidian", "Black glass from a volcano. Melted in a smelter it can be shaped."),
				Stuff(5, "DI_Obsidian", "Obsidian glass", "Black glass, sharper than any metal."),
				Stuff(6, Pearl, "Black pearl", "Out of a giant clam. The sea seems to like whoever carries one."),
				Stuff(7, Amber, "Amber", "Golden and light, with a little insect in it. Storms stir it up. Animals love it."),
				Raw(8, "DI_StarIronLump", "Star iron", "A heavy lump that fell from the sky. A smelter makes two ingots of it."),
				Stuff(9, "DI_StarIronIngot", "Star iron ingot", "Iron from the sky: it pulls at other metal, and at lightning."),
			};
			Upgrade u;
			l.Add(Hand(10, "DI_TreasureCompass", "Treasure compass", "OreCompass", "DI_Emerald 2, CopperIngot 3, Glass 2, CircuitBoard 1", 1, 600, "In the hand, its needle points to the nearest chest nobody has opened, up to 60 m away. It wears out while it points."));
			l.Add(Placed(11, "DI_HomingBeacon", "Homing beacon", "OreBeacon", new Vector3(0.7f, 1.3f, 0.7f), "DI_Emerald 2, TitaniumIngot 4, Glass 4", Way, 1, "Sends a green light up into the sky, to be seen from far away. Shines for 10 days, then needs another emerald."));
			l.Add(Hand(12, "DI_EmeraldLure", "Emerald lure", "OreLure", "DI_Emerald 1, Feather 2, Rope 1", 1, 10, "Have it with you while you fish: 10 catches are much more often rare fish."));
			u = Made(13, "DI_EmeraldWindow", "Block_Wall_Window_Tier3", "Emerald window", "OreWindow", "DI_Emerald 1, Glass 3, Plank 4", Other, 1, "A wall with green glass in it."); u.PrefabSetup = OreBlock.Window; l.Add(u);
			l.Add(Placed(14, "DI_MoonLamp", "Moon lamp", "OreMoonLamp", new Vector3(0.35f, 0.55f, 0.35f), "DI_Moonstone 1, Rope 2, Plank 2", Decor, 1, "Lights up by itself when it gets dark. Shines for 20 nights, then needs another moonstone."));
			l.Add(Hand(15, "DI_MoonFlare", "Moon flare", "OreFlare", "DI_Moonstone 1, VineGoo 1, Plastic 2", 3, 1, "Throw it into the water: it sinks and lights up the sea floor for 3 minutes."));
			l.Add(Placed(16, "DI_MoonPath", "Moon path", "OreMoonPath", new Vector3(0.6f, 0.05f, 0.6f), "DI_Moonstone 1, Glass 1, Plank 2", Decor, 4, "Stones that glow in the dark, to put in a floor. Everybody walks over them."));
			l.Add(Hand(17, "DI_MoonBuoy", "Moon buoy", "OreMoonBuoy", "DI_Moonstone 2, Plastic 6, Rope 2", 1, 1, "Put it on the sea and it stays there, so you find the place again. Shines for 20 nights, then needs another moonstone. Can be picked up."));
			l.Add(Made(18, "DI_ObsidianArrow", "Arrow_Titanium", "Obsidian arrow", "OreArrow", "DI_Obsidian 1, Plank 3, Feather 6", Arms, 6, "Hits harder than a titanium arrow, but mostly breaks."));
			u = Made(19, "DI_SkinningKnife", "Machete", "Skinning knife", "OreKnife", "DI_Obsidian 3, Leather 2, Rope 2", Arms, 1, "Take the leather, wool and meat of an animal with this knife in the hand and there is more of it. Weak in a fight."); u.Uses = 40; u.Held = OreHand.Knife; l.Add(u);
			u = Made(20, "DI_Harpoon", "Spear_Scrap", "Harpoon", "OreHarpoon", "DI_Obsidian 2, Rope 4, MetalIngot 2", Arms, 1, "A spear on a line. The right mouse button throws it 20 m: it hurts what it hits and brings back what it touches."); u.Uses = 120; u.Held = OreHand.Harpoon; l.Add(u);
			l.Add(Placed(21, "DI_SharkSpikes", "Shark spikes", "OreSpikes", new Vector3(1.3f, 0.35f, 0.45f), "DI_Obsidian 2, MetalIngot 2, Nail 4", Other, 1, "Put them at the edge of the raft: a shark that bites near them hurts itself and lets go. After 4 bites they need another piece of obsidian glass."));
			l.Add(Worn(22, "DI_PearlNecklace", "Pearl necklace", "OreNecklace", Neck, "DI_BlackPearl 2, Rope 2, Leather 1", 600, "Sharks notice you later and give up sooner. It wears out while a shark is near you in the water."));
			l.Add(Hand(23, "DI_PearlHorn", "Pearl horn", "OreHorn", "DI_BlackPearl 1, CopperIngot 2, Leather 1", 1, 10, "Blow it on the raft and friends from the sea come and swim along for a while. Once a day."));
			l.Add(Worn(24, "DI_DiversBracelet", "Diver's bracelet", "OreBracelet", EquipSlotType.OxygenBottle, "DI_BlackPearl 1, CopperIngot 1, Leather 1", 900, "Your breath lasts half as long again. Worn in place of an air bottle. It wears out under water."));
			u = Made(25, "DI_PearlChessBoard", ChessBoard.BaseName, "Pearl chessboard", "ItemPearlChessBoard", "DI_BlackPearl 2, Plank 20, Clay 5", Decor, 1, "A chessboard with pieces of black pearl and mother-of-pearl. Two players sit down at it to play."); u.PrefabSetup = ChessBoard.BuildPearl; l.Add(u);
			l.Add(Hand(26, "DI_AmberCollar", "Amber collar", "OreCollar", "DI_Amber 1, Leather 1, Rope 1", 1, 1, "Use it on one of your animals: it gets hungry only half as fast, for 20 days."));
			l.Add(Hand(27, "DI_AmberBell", "Amber bell", "OreBell", "DI_Amber 1, CopperIngot 2, Rope 1", 1, 40, "Ring it and your animals on the same floor of the raft come to you."));
			l.Add(Placed(28, "DI_WarmNest", "Warm nest", "OreNest", new Vector3(0.9f, 0.3f, 0.9f), "DI_Amber 2, Thatch 10, Plank 4, Feather 6", Other, 1, "Young animals within 4 m of it grow up twice as fast. After 4 of them it needs another piece of amber."));
			l.Add(Hand(29, "DI_AmberBalm", "Amber balm", "OreBalm", "DI_Amber 1, HoneyComb 1, VineGoo 1", 2, 1, "Heals you slowly, 40 health in a minute; or use it on an animal to make it well and full."));
			l.Add(Placed(30, "DI_RaftMagnet", "Raft magnet", "OreMagnet", new Vector3(0.8f, 1.4f, 0.8f), "DI_StarIronIngot 3, CopperIngot 6, CircuitBoard 2", Other, 1, "Slowly pulls what floats within 12 m to the raft. One works at a time. After 500 things it needs another star iron ingot."));
			l.Add(Placed(31, "DI_RepairAnvil", "Repair anvil", "OreAnvil", new Vector3(0.7f, 0.75f, 0.45f), "DI_StarIronIngot 2, MetalIngot 6, Plank 10", Other, 1, "Makes the worn thing in your hand, or the most worn one you wear, like new for 3 scrap and a metal ingot. After 10 repairs it needs another star iron ingot."));
			l.Add(Placed(32, "DI_LightningMast", "Lightning mast", "OreMast", new Vector3(0.6f, 3.2f, 0.6f), "DI_StarIronIngot 2, CopperIngot 4, CircuitBoard 1, Plank 8", Other, 1, "Put up to two batteries in it: in a storm lightning strikes the mast and charges one each time. After 6 strikes it needs another star iron ingot."));
			l.Add(Placed(33, "DI_WeatherGlobe", "Weather globe", "OreGlobe", new Vector3(0.4f, 0.5f, 0.4f), "DI_StarIronIngot 1, Glass 4, CopperIngot 2", Way, 1, "Shows the weather that comes next. Works for 20 days, then needs another star iron ingot."));
			l.Add(Worn(34, "DI_ClearGoggles", "Clear-sight goggles", "OreGoggles", EquipSlotType.Head, "DI_Moonstone 2, DI_BlackPearl 1, Glass 2, Leather 1", 1200, "You see much further under water, by day and by night. They wear out under water."));
			l.Add(Placed(35, "DI_RaftFigurehead", "Raft figurehead", "OreFigurehead", new Vector3(0.7f, 1.6f, 1.1f), "DI_Emerald 2, DI_Obsidian 2, Plank 12", Decor, 1, "A dragon for the front of the raft. Sharks bite the raft only half as often. After 20 bites it kept away it needs another emerald."));
			u = Made(36, "DI_SeaTrident", "Spear_Scrap", "Sea king's trident", "OreTrident", "DI_StarIronIngot 2, DI_BlackPearl 1, TitaniumIngot 2, Leather 2", Arms, 1, "Hits as hard as a titanium sword, from further away, and half as hard again at anything that lives in the sea."); u.Uses = 300; u.Held = OreHand.Trident; l.Add(u);
			// (the deep-sea tools, 12-29: Raft's own tool with another look and one thing better - OreTools.cs)
			const CraftingCategory Gears = CraftingCategory.Equipment;
			l.Add(Tool(37, OreTools.Hook, "Hook_Titanium", "Star iron hook", "DI_StarIronIngot 2, TitaniumIngot 2, Plank 4, Rope 4, Bolt 1", Tools, 3f, "A hook of iron from the sky: it pulls in and picks up faster than any other, and lasts three times as long as a titanium hook.", OreTools.HookHeld));
			l.Add(Tool(38, OreTools.Axe, "Axe_Titanium", "Star iron axe", "DI_StarIronIngot 2, TitaniumIngot 2, Plank 8, Rope 2, Bolt 2", Tools, 3f, "Every fourth chop at a tree gives one thing more. It takes building pieces apart twice as fast and lasts three times as long as a titanium axe.", OreTools.AxeHeld));
			l.Add(Tool(39, OreTools.Machete, "Machete", "Obsidian machete", "DI_Obsidian 3, MetalIngot 2, Rope 2, Leather 1", Arms, 0.6f, "The sharpest blade there is, but glass: it hits three quarters harder than a machete and breaks sooner.", OreTools.MacheteHeld));
			u = Tool(40, OreTools.Flippers, "Flipper", "Pearl flippers", "DI_BlackPearl 1, Plastic 12, SeaVine 8, VineGoo 6", Gears, 2f, "They add more than twice the speed that flippers add, and last twice as long.", null); u.Worn = OreTools.FlippersWorn; l.Add(u);
			u = Tool(41, OreTools.Tank, "OxygenBottle", "Pearl air tank", "DI_BlackPearl 2, CopperIngot 3, Plastic 8, VineGoo 5", Gears, 2f, "The pearl makes your air last more than twice as long as an oxygen bottle does. It lasts twice as long, too.", null); u.Worn = OreTools.TankWorn; l.Add(u);
			u = Tool(42, OreTools.HeadLight, "HeadLight", "Moonstone head light", "DI_Moonstone 2, CopperIngot 1, Rope 2, Leather 1", Gears, 3f, "Shines far with a pale blue light, without a battery. The stone rests in daylight, so it wears out only at night.", null); u.Wearing = OreTools.MoonLight; l.Add(u);
			l.Add(Tool(43, OreTools.Shovel, "Shovel", "Moonstone shovel", "DI_Moonstone 1, MetalIngot 2, Plank 6, Bolt 1", Tools, 2f, "Hold it, and treasure buried within 10 m of you glows through the ground.", OreTools.ShovelHeld));
			l.Add(Tool(44, OreTools.Rod, "FishingRod_Metal", "Emerald fishing rod", "DI_Emerald 1, Plank 4, Rope 8, Bolt 1", Tools, 2f, "Fish see the green stone: they bite sooner, and rare ones come more often. An emerald lure makes it better still.", OreTools.RodHeld));
			l.Add(Tool(45, OreTools.Detector, "MetalDetector", "Emerald detector", "DI_Emerald 2, CopperIngot 2, CircuitBoard 1, Plank 2", Tools, 2f, "Beeps twice as often, and within 25 m it tells you what is buried and how far away.", OreTools.DetectorHeld));
			l.Add(Tool(46, OreTools.Shears, "Shear", "Amber shears", "DI_Amber 1, MetalIngot 2, Hinge 1", Tools, 2f, "The warm amber keeps the animal calm: every second time you get twice as much.", o => { }));
			l.Add(Tool(47, OreTools.NetLauncher, "NetGun", "Amber net launcher", "DI_Amber 2, MetalIngot 2, Plank 4, Rope 2, Bolt 2", Arms, 2f, "Shoots its net much further than the net launcher and is ready again sooner.", OreTools.NetHeld));
			return l;
		}

		/// <summary>All items made: what melts into what, and Raft's normal research table shows what can be made (ExtraUpgrades.Make hides every recipe).</summary>
		internal static void Link()
		{
			foreach (string[] m in Melts)
			{
				Item_Base raw = Item(m[0]), done = Item(m[1]); if (raw == null || done == null) { Warn(m[0] + " or " + m[1] + " is missing"); continue; }
				raw.settings_cookable = raw.settings_cookable.Clone(); Traverse.Create(raw.settings_cookable).Field("cookingResult").SetValue(new Cost(done, int.Parse(m[2])));
			}
			foreach (Upgrade u in Items) if (u.Item != null && !string.IsNullOrEmpty(u.OwnCost)) Traverse.Create(u.Item.settings_recipe).Field("_hiddenInResearchTable").SetValue(false);
		}
	}
}
