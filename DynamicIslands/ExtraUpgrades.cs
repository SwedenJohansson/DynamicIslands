using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The extra option "upgrades" (WorldOptions.Upgrades, the user 2026-10-09): better versions of Raft's own things to
	/// craft - a large battery, a titanium grill, a blast furnace, a reinforced storage, a wide net, large fuel and water
	/// tanks, a greenhouse plot, a turbo engine, a large wind turbine, a comfy bed, a magnet hook, a titanium rod, swift
	/// flippers, a large air tank, a rapid charger, a fast recycler, a bright lantern, a telescope, a titanium greatsword,
	/// a titanium spear, a long paddle and a floodlight (the list: Defs). Every one is tinted: blocks and hand models
	/// themselves, worn ones the model they share with their base while they are worn (UpgradeWornPatch).
	///
	/// How: each is a copy of one of Raft's items (Item_Base) with its own fixed index (Upgrade.Index - saves and messages
	/// name items by index, so it must never change), registered with RAPI.RegisterItem when the mod starts, before a world
	/// builds its crafting menu (CraftingMenu.InitializeRecipes reads ItemManager.GetAllItems once). Its recipe costs the
	/// base item's recipe times CostFactor (plus an optional extra), has no entry in Raft's research tables and is
	/// craftable while the world has the option on and it is learned at the upgrade research table (UpgradeTable, an
	/// upgrade itself, learned from the start - Tick), so it appears next to the base item.
	/// A buildable one gets copies of the base item's block prefabs (kept inactive under one holder, so they don't wake),
	/// each pointing back at the new item (Block.buildableItem / itemToReturnOnDestroy, so saves store the new index) and
	/// carrying an UpgradeBlock: when a block of it is placed or loaded, UpgradeBlock tints it and sets its better stats
	/// (Upgrade.Setup) before Raft's own Start code reads them. Raft hands back a block's contents (storage, grill) by its
	/// item index (RemovePlaceables.ReturnItemsFromBlock): UpgradeReturnItemsPatch lets it see the base item there.
	/// A hand-held one (hook, rod) gets a copy of the base item's
	/// hand model in every player's UseItemController (Upgrade.Held sets its stats); a worn one (flippers, air tank) gets a
	/// copy of the base item's Equipment in every player's PlayerEquipment (Upgrade.Worn sets its stats).
	/// Every player needs the mod (the mod is needed to join anyway); without it the upgrades are missing from a world.
	/// </summary>
	public static class ExtraUpgrades
	{
		/// <summary>One better version of a Raft item.</summary>
		public class Upgrade
		{
			/// <summary>The item index: fixed for ever (worlds save it). Below RAPI's limit of 32767, far from Raft's own.</summary>
			public int Index;
			/// <summary>The index in Defs (0 until made). Index moves off it only when another mod already has it (AUDIT
			/// 11-09 #8): the upgrade then takes the next free index from ClashBase on, the same one each start with the
			/// same mods, and the world file's learned list still names it by this one (UpgradeTable).</summary>
			public int Declared;
			/// <summary>The index it got when made (Declared, or the free one on a clash): a world saved without the
			/// numbers' line was played with these (sweep 11-15).</summary>
			public int Fresh;
			public string Name, BaseName, Display, Description;
			public Color Tint;
			/// <summary>A pale metal look: the model's textures lightened (dark parts lifted) in its pale tint, not made Vivid.</summary>
			public bool Whiten;
			/// <summary>A darker look: the vivid tint shaded by ShadeBy for the model and icon, its glints kept bright (ShineColor).</summary>
			public bool Dark;
			/// <summary>How bright a Dark upgrade is against its vivid tint (DarkShade unless set).</summary>
			public float ShadeBy = DarkShade;
			/// <summary>The glints' colour: the vivid tint (Tint itself, unless Dark). Set by Prepare.</summary>
			public Color ShineColor;
			/// <summary>How many times the base item's recipe it costs.</summary>
			public int CostFactor = 2;
			/// <summary>An extra cost item (Raft's unique name) and amount, or null.</summary>
			public string ExtraCostItem;
			/// <summary>For a base Raft has no recipe for (the fridge): the whole cost, "Item amount, Item amount", and the item whose
			/// place in the crafting menu it takes.</summary>
			public string OwnCost, MenuLike;
			public int ExtraCostAmount;
			/// <summary>More of the cost, "Item amount, Item amount": added to what the recipe already asks for (12-28, balance).</summary>
			public string AlsoCosts;
			/// <summary>How many times the base item's uses (a battery's charge) it has.</summary>
			public int UsesFactor = 1;
			/// <summary>Sets a placed block's better stats (its root object), before Raft's Start code reads them.</summary>
			public Action<GameObject> Setup;
			/// <summary>Sets stats on the upgrade's block prefab itself (its root object) when it is registered, or null: for
			/// fields Raft reads before UpgradeBlock.Awake can run (AUDIT 11-09 #11, the reinforced storage's slots).</summary>
			public Action<GameObject> PrefabSetup;
			/// <summary>Runs every 2 s on a placed block (its root object), or null.</summary>
			public Action<GameObject> Every;
			/// <summary>Sets a hand-held upgrade's stats on its copy of the base item's hand model, or null.</summary>
			public Action<GameObject> Held;
			/// <summary>Sets a worn upgrade's stats on its copy of the base item's Equipment, or null.</summary>
			public Action<Equipment> Worn;
			/// <summary>Runs when a worn upgrade is put on (true) or taken off (false), or null: for stats on the shared model.</summary>
			public Action<Equipment, bool> Wearing;
			public Item_Base Base, Item;
			/// <summary>The upgrade research table itself (UpgradeTable): learned from the start while the option is on.</summary>
			public bool Table;
			/// <summary>A cosmetic reward (Cosmetics, PF7): never crafted or learned, not in Registered; only quest chests and
			/// rewards hand it out.</summary>
			public bool Cosmetic;
			/// <summary>One of the raft trophies or cave decorations (Trophies), a Cosmetic with a model of its own: no tint, no parts, no glints.</summary>
			public TrophySpecs.Spec Trophy;
			/// <summary>What the monsters drop and what is made of it (MonsterGear): not at the upgrade table, no badge and no glints.</summary>
			public bool Gear;
			/// <summary>Gear with a whole model in the place of Raft's, as the upgrades have (the deep-sea tools, UpgradeSculptSpecs).</summary>
			public bool Sculpted;
			/// <summary>Its own inventory picture (monsters/Icon_i.png) and its own model in the hand and on a grill (monsters/Model.mon).</summary>
			public string Icon, Model;
			/// <summary>Its prefab is whole as PrefabSetup made it (the chessboard): no tint, no upgrade parts, no glints.</summary>
			public bool Plain;
			/// <summary>Its uses, when not its base's times UsesFactor.</summary>
			public int Uses;
			/// <summary>Its uses as so many times its base's, when UsesFactor's whole numbers don't do (0 = UsesFactor).</summary>
			public float UsesTimes;
			/// <summary>Raft's own model isn't seen, only the mod's.</summary>
			public bool HideBase;
			/// <summary>A cooked meat: made from what Raft makes of this raw one.</summary>
			public string CookedOf;
			/// <summary>The last touches on the item before it is registered, or null.</summary>
			public Action<Item_Base> Finish;
			public override string ToString() { return Display + " (" + Name + ", " + Index + ")"; }
		}

		public const int LargeBatteryIndex = 29411;
		/// <summary>The upgrade research table (UpgradeTable): a tinted copy of Raft's research table at four times its cost.</summary>
		public const int TableIndex = 29443;
		/// <summary>Marine binoculars (PF9): the top binoculars; FogSight sees furthest through fog with them.</summary>
		public const int MarineIndex = 29444;
		public const string MarineName = "DI_MarineBinoculars", TelescopeName = "DI_Telescope";
		public const string TableName = "DI_UpgradeResearchTable";
		public static readonly Color TableTint = new Color(0.75f, 0.55f, 1f);
		public const string LargeBatteryName = "DI_LargeBattery";
		/// <summary>How many times Raft's battery the large one holds and costs.</summary>
		public const int LargeBatteryFactor = 2;
		public static readonly Color LargeBatteryTint = new Color(0.45f, 0.65f, 1f);

		/// <summary>Cooking time of the titanium grill and blast furnace, times Raft's.</summary>
		public const float FastCookFactor = 0.5f;
		/// <summary>Reinforced storage: slots times the large storage's (rounded up to full rows).</summary>
		public const float StorageSlotsFactor = 1.5f;
		/// <summary>Turbo engine: pushing strength and speed times the engine's, fuel time times the engine's.</summary>
		public const int TurboStrengthFactor = 2;
		public const float TurboSpeedFactor = 1.5f, TurboFuelTimeFactor = 0.6f;
		/// <summary>Comfy bed: respawn health/food/water in % (Raft's bed: 50), sleep healing times, hunger/thirst times.</summary>
		public const float BedRespawnPercent = 75f, BedRegenFactor = 2f, BedDecayFactor = 0.5f;
		/// <summary>Magnet hook: pulling speed and gathering time times the titanium hook's.</summary>
		public const float HookPullFactor = 1.5f, HookGatherFactor = 0.5f;
		/// <summary>Titanium rod: waiting time for a bite times the metal rod's.</summary>
		public const float RodBiteFactor = 0.5f;
		/// <summary>Swift flippers: the flippers' extra swimming speed times this (Raft's 1.4 becomes 1.8).</summary>
		public const float FlipperBoostFactor = 2f;
		/// <summary>Large air tank: the oxygen bottle's oxygen loss multiplier times this.</summary>
		public const float AirLossFactor = 0.5f;
		/// <summary>Rapid charger: charge per fuel tick times the charger's. Fast recycler: time per cycle times the recycler's.</summary>
		public const int ChargerFactor = 2;
		public const float RecyclerTimeFactor = 0.5f;
		/// <summary>Bright lantern and floodlight: light range and brightness times their base's.</summary>
		public const float LightRangeFactor = 2f, LightIntensityFactor = 1.5f;
		/// <summary>Telescope: the binoculars' narrowest view (most zoom) times this.</summary>
		public const float TelescopeFovFactor = 0.5f;
		/// <summary>Titanium greatsword and spear: damage times their base's. Long paddle: push times the paddle's.</summary>
		public const float WeaponDamageFactor = 1.5f, PaddleFactor = 2f;
		/// <summary>Steel pot and fast juicer: cooking time is this many times shorter.</summary>
		public const float TableSpeedFactor = 2f;
		/// <summary>Master hammer: repairs this many times as much per swing.</summary>
		public const int HammerRepairFactor = 2;
		/// <summary>Longbow: draws and shoots this many times as hard and fast.</summary>
		public const float BowFactor = 1.5f;
		/// <summary>Lumber axe: takes building pieces apart in this part of the time.</summary>
		public const float AxeTimeFactor = 0.5f;
		/// <summary>Studded leather armour: each piece's armour times this, at most ArmorPieceMax (three pieces stay under
		/// Raft's 100 = no damage at all).</summary>
		public const float ArmorFactor = 1.5f;
		public const int ArmorPieceMax = 30;
		/// <summary>Winch anchor: drops and weighs this many times as fast as the advanced stationary anchor.</summary>
		public const float AnchorSpeedFactor = 2f;
		/// <summary>Deep metal detector: time between beeps times this (it finds the spot sooner).</summary>
		public const float DetectorBeepFactor = 0.5f;
		/// <summary>Long shovel, long sweep net, sharp shears: reach times this.</summary>
		public const float ReachFactor = 1.5f;
		/// <summary>Rapid net launcher: reload time and the cooldown between shots times this; its shot flies BowFactor times as hard.</summary>
		public const float NetReloadFactor = 0.5f;
		/// <summary>Twin-pump purifier: fresh water per pump times the electric purifier's (the battery use stays).</summary>
		public const int PumpFactor = 2;
		/// <summary>Busy beehive: time to the next honey times the beehive's.</summary>
		public const float BeeTimeFactor = 0.5f;
		/// <summary>Raft's sprinkler waters plots within this many metres (Sprinkler.WaterNearbyPlots), at most SprinklerHeight
		/// above or below it; the wide sprinkler SprinklerRangeFactor times as far.</summary>
		public const float SprinklerRange = 2.1f, SprinklerHeight = 1.21f, SprinklerRangeFactor = 2f;
		/// <summary>Storm sail: each open one makes the raft drift this much faster, counted up to StormSailsMax of them.</summary>
		public const float StormSailBoost = 0.25f;
		public const int StormSailsMax = 2;

		static List<Upgrade> all;
		/// <summary>The upgrades (made once; Item set for the registered ones).</summary>
		public static List<Upgrade> All { get { if (all == null) { all = Defs(); foreach (Upgrade u in all) Prepare(u); } return all; } }
		/// <summary>An upgrade's final colours: Vivid (not Whiten), the glints in that colour, a Dark one's model shaded.</summary>
		static void Prepare(Upgrade u)
		{
			if (!u.Whiten) u.Tint = Vivid(u.Tint);
			u.ShineColor = u.Tint;
			if (u.Dark) u.Tint = Shade(u.Tint, u.ShadeBy);
		}
		public static IEnumerable<Upgrade> Registered { get { return All.Where(u => u.Item != null); } }
		static List<Upgrade> cosmetics;
		/// <summary>The cosmetic rewards (Cosmetics.Defs, PF7) and the raft trophies (Trophies.Defs): made like the upgrades, but kept out of All and Registered.</summary>
		public static List<Upgrade> CosmeticItems { get { if (cosmetics == null) { cosmetics = Cosmetics.Defs().Concat(Trophies.Defs()).ToList(); foreach (Upgrade u in cosmetics) { u.Cosmetic = true; Prepare(u); } } return cosmetics; } }
		/// <summary>The upgrades and the cosmetic rewards.</summary>
		static IEnumerable<Upgrade> Everything { get { return All.Concat(CosmeticItems).Concat(MonsterGear.Items).Concat(ChessBoard.Items).Concat(PetItems.Items).Concat(RareOres.Items).Concat(NewFish.Items).Concat(FishDishes.Items).Concat(Aquarium.Items).Concat(Throwing.Items).Concat(ShopGoods.Items).Concat(OldComputer.Items).Concat(PzWorld.Items).Concat(QuietThings.Items).Concat(DeepGear.Items); } }
		static IEnumerable<Upgrade> Made { get { return Everything.Where(u => u.Item != null); } }
		public static Upgrade Find(int index) { return all == null ? null : Made.FirstOrDefault(u => u.Index == index); }
		/// <summary>The made upgrade whose item this is, or null - a quick lookup for the placement checks, which Raft runs
		/// for every surface the ghost block looks at, every frame.</summary>
		public static Upgrade FindMade(Item_Base item)
		{
			Upgrade u;
			return item != null && byIndex.TryGetValue(item.UniqueIndex, out u) && u.Item != null ? u : null;
		}
		static readonly Dictionary<int, Upgrade> byIndex = new Dictionary<int, Upgrade>();
		public static Upgrade Find(string name) { return Everything.FirstOrDefault(u => u.Name == name); }

		public static Upgrade TableUpgrade { get { return Find(TableName); } }
		public static Item_Base TableItem { get { Upgrade u = Find(TableName); return u != null ? u.Item : null; } }
		public static Item_Base LargeBattery { get { Upgrade u = Find(LargeBatteryName); return u != null ? u.Item : null; } }

		static GameObject holder;

		static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [upgrades] " + msg); }
		static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] " + msg); }

		static List<Upgrade> Defs()
		{
			return new List<Upgrade>
			{
				new Upgrade { Index = LargeBatteryIndex, Name = LargeBatteryName, BaseName = "Battery", Display = "Large battery", Tint = LargeBatteryTint, UsesFactor = LargeBatteryFactor,
					// (held like Raft's battery: a tinted copy of its hand model - without a hand connection of its own RML's
					// UseItemController patch warned "DI_LargeBattery is not correctly configured" each time it was picked)
					Held = HeldAsIs,
					Description = "Holds twice the charge of a battery: machines run twice as long on it. Charged in the battery charger like a battery (twice as long, twice the fuel)." },
				new Upgrade { Index = 29412, Name = "DI_TitaniumGrill", BaseName = "Placeable_CookingStand_Food_Two", Display = "Titanium grill", Tint = new Color(0.75f, 0.82f, 0.95f),
					ExtraCostItem = "TitaniumIngot", ExtraCostAmount = 2, Setup = FastCooking,
					Description = "An advanced grill that cooks twice as fast." },
				new Upgrade { Index = 29413, Name = "DI_BlastFurnace", BaseName = "Placeable_CookingStand_Smelter", Display = "Blast furnace", Tint = new Color(1f, 0.6f, 0.45f),
					Setup = FastCooking,
					Description = "A smelter that smelts twice as fast." },
				new Upgrade { Index = 29414, Name = "DI_ReinforcedStorage", BaseName = "Placeable_Storage_Large", Display = "Reinforced storage", Tint = new Color(0.75f, 0.6f, 0.45f),
					Setup = BigStorage, PrefabSetup = BigStorage,
					Description = "A large storage with half as many slots again." },
				new Upgrade { Index = 29415, Name = "DI_WideNet", BaseName = "Placeable_CollectionNet_Advanced", Display = "Wide net", Tint = new Color(0.55f, 0.95f, 0.65f),
					Setup = WideNet,
					Description = "An advanced collection net that catches from twice as wide an area and holds twice as many items." },
				new Upgrade { Index = 29416, Name = "DI_LargeFuelTank", BaseName = "Placeable_FuelTank", Display = "Large fuel tank", Tint = new Color(1f, 0.75f, 0.4f),
					Setup = BigTanks,
					Description = "A fuel tank that holds twice as much fuel." },
				new Upgrade { Index = 29417, Name = "DI_GreenhousePlot", BaseName = "Placeable_Cropplot_Large", Display = "Greenhouse plot", Tint = new Color(0.6f, 1f, 0.6f),
					Every = WaterPlot, AlsoCosts = "CircuitBoard 1, Plastic 15",
					Description = "A large crop plot that waters itself: its plants never go dry." },
				new Upgrade { Index = 29418, Name = "DI_TurboEngine", BaseName = "Placeable_MotorWheel", Display = "Turbo engine", Tint = new Color(1f, 0.5f, 0.45f),
					Setup = Turbo,
					Description = "An engine that pushes twice the weight and drives the raft half again as fast, but burns fuel faster." },
				new Upgrade { Index = 29419, Name = "DI_LargeWindTurbine", BaseName = "Placeable_WindTurbine", Display = "Large wind turbine", Tint = new Color(0.6f, 0.8f, 1f),
					Setup = StrongTurbine,
					Description = "A wind turbine that charges batteries twice as fast." },
				new Upgrade { Index = 29420, Name = "DI_ComfyBed", BaseName = "Placeable_Bed_Wood", Display = "Comfy bed", Tint = new Color(1f, 0.78f, 0.85f),
					Setup = ComfyBed,
					Description = "Sleeping in it heals twice as fast and makes you half as hungry and thirsty; you wake up from death with 75% health, food and water instead of 50%." },
				new Upgrade { Index = 29421, Name = "DI_LargeWaterTank", BaseName = "Placeable_WaterTank", Display = "Large water tank", Tint = new Color(0.5f, 0.75f, 1f),
					Setup = BigTanks,
					Description = "A water tank that holds twice as much water." },
				new Upgrade { Index = 29422, Name = "DI_MagnetHook", BaseName = "Hook_Titanium", Display = "Magnet hook", Tint = new Color(1f, 0.55f, 0.55f), UsesFactor = 2,
					Held = MagnetHook,
					Description = "A titanium hook with a magnet: pulls in half again as fast, picks things up twice as fast and lasts twice as long." },
				new Upgrade { Index = 29423, Name = "DI_TitaniumRod", BaseName = "FishingRod_Metal", Display = "Titanium rod", Tint = new Color(0.75f, 0.82f, 0.95f), UsesFactor = 2,
					ExtraCostItem = "TitaniumIngot", ExtraCostAmount = 2, Held = TitaniumRod,
					Description = "A metal fishing rod made of titanium: fish bite twice as fast, and it lasts twice as long." },
				new Upgrade { Index = 29424, Name = "DI_SwiftFlippers", BaseName = "Flipper", Display = "Swift flippers", Tint = new Color(0.45f, 0.9f, 1f), UsesFactor = 2,
					Worn = SwiftFlippers,
					Description = "Flippers that add twice the swimming speed the flippers add, and last twice as long." },
				new Upgrade { Index = 29425, Name = "DI_LargeAirTank", BaseName = "OxygenBottle", Display = "Large air tank", Tint = new Color(0.6f, 0.75f, 1f), UsesFactor = 2,
					Worn = LargeAirTank,
					Description = "An oxygen bottle that makes you lose air under water half as fast as the bottle does, and lasts twice as long." },
				new Upgrade { Index = 29426, Name = "DI_RapidCharger", BaseName = "Placeable_BatteryCharger", Display = "Rapid charger", Tint = new Color(1f, 0.9f, 0.4f),
					Setup = RapidCharger,
					Description = "A battery charger that charges twice as much per fuel." },
				new Upgrade { Index = 29427, Name = "DI_FastRecycler", BaseName = "Placeable_Recycler", Display = "Fast recycler", Tint = new Color(0.55f, 1f, 0.75f),
					Setup = FastRecycler,
					Description = "A recycler that works twice as fast." },
				new Upgrade { Index = 29428, Name = "DI_BrightLantern", BaseName = "Placeable_Lantern_Metal", Display = "Bright lantern", Tint = new Color(1f, 0.85f, 0.5f),
					Setup = BrightLight,
					Description = "A metal lantern that lights twice as far and half again as bright." },
				new Upgrade { Index = 29429, Name = "DI_Telescope", BaseName = "Binoculars", Display = "Telescope", Tint = new Color(0.85f, 0.7f, 0.45f),
					Held = Telescope,
					Description = "Binoculars that zoom in twice as far." },
				new Upgrade { Index = 29430, Name = "DI_TitaniumGreatsword", BaseName = "Sword_Titanium", Display = "Titanium greatsword", Tint = new Color(0.7f, 0.8f, 1f), UsesFactor = 2,
					Held = StrongWeapon,
					Description = "A titanium sword that hits half again as hard and lasts twice as long." },
				new Upgrade { Index = 29431, Name = "DI_TitaniumSpear", BaseName = "Spear_Scrap", Display = "Titanium spear", Tint = new Color(0.75f, 0.82f, 0.95f), Whiten = true, UsesFactor = 2,
					ExtraCostItem = "TitaniumIngot", ExtraCostAmount = 2, Held = StrongWeapon,
					Description = "A metal spear with a titanium tip: hits half again as hard and lasts twice as long." },
				new Upgrade { Index = 29432, Name = "DI_LongPaddle", BaseName = "Paddle", Display = "Long paddle", Tint = new Color(0.8f, 0.6f, 0.4f), UsesFactor = 2,
					Held = LongPaddle,
					Description = "A paddle that pushes the raft twice as hard and lasts twice as long." },
				new Upgrade { Index = 29433, Name = "DI_Floodlight", BaseName = "HeadLight_Advanced", Display = "Floodlight", Tint = new Color(1f, 0.95f, 0.55f), UsesFactor = 2,
					Wearing = Floodlight,
					Description = "An advanced head light that lights twice as far and half again as bright, and lasts twice as long." },
				new Upgrade { Index = 29434, Name = "DI_SteelPot", BaseName = "Placeable_CookingPot", Display = "Steel pot", Tint = new Color(0.7f, 0.75f, 0.8f),
					Setup = QuickTable,
					Description = "A cooking pot that cooks twice as fast." },
				new Upgrade { Index = 29435, Name = "DI_FastJuicer", BaseName = "Placeable_Juicer", Display = "Fast juicer", Tint = new Color(1f, 0.7f, 0.35f),
					Setup = QuickTable,
					Description = "A juicer that makes juice twice as fast." },
				new Upgrade { Index = 29436, Name = "DI_TitaniumMachete", BaseName = "Machete", Display = "Titanium machete", Tint = new Color(0.75f, 0.82f, 0.95f), UsesFactor = 2,
					ExtraCostItem = "TitaniumIngot", ExtraCostAmount = 2, Held = StrongWeapon,
					Description = "A machete with a titanium blade: hits half again as hard and lasts twice as long." },
				new Upgrade { Index = 29437, Name = "DI_SturdyScarecrow", BaseName = "Placeable_Scarecrow_Advanced", Display = "Sturdy scarecrow", Tint = new Color(0.95f, 0.8f, 0.4f),
					Setup = SturdyScarecrow, AlsoCosts = "MetalIngot 3",
					Description = "An advanced scarecrow that never wears out." },
				new Upgrade { Index = 29438, Name = "DI_MasterHammer", BaseName = "Hammer", Display = "Master hammer", Tint = new Color(0.85f, 0.55f, 0.35f), UsesFactor = 2,
					Held = MasterHammer,
					Description = "A building hammer that repairs twice as much per swing and lasts twice as long." },
				new Upgrade { Index = 29439, Name = "DI_Longbow", BaseName = "Bow", Display = "Longbow", Tint = new Color(0.55f, 0.8f, 0.45f), UsesFactor = 2,
					Held = Longbow,
					Description = "A bow that draws half again as fast, shoots half again as far and lasts twice as long." },
				new Upgrade { Index = 29440, Name = "DI_BrightHeadLight", BaseName = "HeadLight", Display = "Bright head light", Tint = new Color(1f, 0.85f, 0.6f), UsesFactor = 2,
					Wearing = Floodlight,
					Description = "A head light that lights twice as far and half again as bright, and lasts twice as long." },
				new Upgrade { Index = 29441, Name = "DI_BrightLamp", BaseName = "Placeable_Lantern_Basic", Display = "Bright lamp", Tint = new Color(1f, 0.7f, 0.7f),
					Setup = BrightLight,
					Description = "A lantern that lights twice as far and half again as bright." },
				new Upgrade { Index = 29442, Name = "DI_LumberAxe", BaseName = "Axe_Titanium", Display = "Lumber axe", Tint = new Color(0.9f, 0.45f, 0.4f), UsesFactor = 2,
					Held = LumberAxe,
					Description = "A titanium axe that takes building pieces apart twice as fast and lasts twice as long." },
				new Upgrade { Index = MarineIndex, Name = MarineName, BaseName = "Binoculars", Display = "Marine binoculars", Tint = new Color(0.35f, 0.55f, 0.85f),
					ExtraCostItem = "TitaniumIngot", ExtraCostAmount = 3, Held = Telescope,
					Description = "Titanium binoculars: zoom in twice as far like the telescope, see furthest through haze and fog, and lighten the view at dusk and at night." },
				// Studded leather armour (12-04): drawn near-black brown (Dark, ShadeBy 0.35), its glints kept bright
				new Upgrade { Index = 29445, Name = "DI_StuddedHelmet", BaseName = "Equipment_LeatherHelmet", Display = "Studded leather helmet", Tint = new Color(0.45f, 0.28f, 0.15f), Dark = true, ShadeBy = 0.35f, UsesFactor = 2,
					Worn = Armor,
					Description = "Studded leather helmet: half again the armour of leather, and it lasts twice as long." },
				new Upgrade { Index = 29446, Name = "DI_StuddedArmor", BaseName = "Equipment_LeatherChest", Display = "Studded leather armor", Tint = new Color(0.45f, 0.28f, 0.15f), Dark = true, ShadeBy = 0.35f, UsesFactor = 2,
					Worn = Armor,
					Description = "Studded leather armor: half again the armour of leather, and it lasts twice as long." },
				new Upgrade { Index = 29447, Name = "DI_StuddedGreaves", BaseName = "Equipment_LeatherLegs", Display = "Studded leather greaves", Tint = new Color(0.45f, 0.28f, 0.15f), Dark = true, ShadeBy = 0.35f, UsesFactor = 2,
					Worn = Armor,
					Description = "Studded leather greaves: half again the armour of leather, and they last twice as long." },
				// The gear set of 10-30 (branch upgrades2, never shipped until 12-24): drawn darker (Dark), glints kept bright
				new Upgrade { Index = 29448, Name = "DI_DeepDetector", BaseName = "MetalDetector", Display = "Deep metal detector", Tint = new Color(0.4f, 1f, 0.55f), Dark = true, UsesFactor = 2,
					Held = DeepDetector,
					Description = "A metal detector that beeps twice as often (the spot is found sooner) and lasts twice as long." },
				new Upgrade { Index = 29449, Name = "DI_LongShovel", BaseName = "Shovel", Display = "Long shovel", Tint = new Color(1f, 0.75f, 0.3f), Dark = true, UsesFactor = 2,
					Held = LongReach,
					Description = "A shovel that reaches half again as far and lasts twice as long." },
				new Upgrade { Index = 29450, Name = "DI_LongSweepNet", BaseName = "SweepNet", Display = "Long sweep net", Tint = new Color(0.4f, 0.7f, 1f), Dark = true, UsesFactor = 2,
					Held = LongReach,
					Description = "A sweep net that reaches half again as far and lasts twice as long." },
				new Upgrade { Index = 29451, Name = "DI_SharpShears", BaseName = "Shear", Display = "Sharp shears", Tint = new Color(0.8f, 0.5f, 1f), Dark = true, UsesFactor = 2,
					Held = LongReach,
					Description = "Shears that reach half again as far and last twice as long." },
				new Upgrade { Index = 29452, Name = "DI_RapidNetLauncher", BaseName = "NetGun", Display = "Rapid net launcher", Tint = new Color(1f, 0.5f, 0.3f), Dark = true, UsesFactor = 2,
					Held = RapidNetLauncher,
					Description = "A net launcher that reloads and fires again twice as fast, shoots its net half again as hard and lasts twice as long." },
				new Upgrade { Index = 29453, Name = "DI_SturdyRod", BaseName = "FishingRod", Display = "Sturdy fishing rod", Tint = new Color(0.4f, 0.9f, 1f), Dark = true, UsesFactor = 2,
					Held = TitaniumRod,
					Description = "A fishing rod: fish bite twice as fast, and it lasts twice as long." },
				new Upgrade { Index = 29454, Name = "DI_QuickHook", BaseName = "Hook_Scrap", Display = "Quick hook", Tint = new Color(1f, 0.4f, 0.65f), Dark = true, UsesFactor = 2,
					Held = MagnetHook,
					Description = "A scrap hook that pulls in half again as fast, picks things up twice as fast and lasts twice as long." },
				new Upgrade { Index = 29455, Name = "DI_HardenedSpear", BaseName = "Spear_Plank", Display = "Hardened spear", Tint = new Color(0.95f, 0.6f, 0.3f), Dark = true, UsesFactor = 2,
					Held = StrongWeapon,
					Description = "A wooden spear with a fire-hardened tip: hits half again as hard and lasts twice as long." },
				// The third set (12-25): the simpler tools (29456-29459 are theirs; 29460-29466 are the cosmetics')
				new Upgrade { Index = 29456, Name = "DI_SharpAxe", BaseName = "Axe", Display = "Sharp axe", Tint = new Color(0.35f, 0.8f, 1f), Dark = true, UsesFactor = 2,
					Held = LumberAxe,
					Description = "A metal axe that chops the raft's blocks twice as fast and lasts twice as long." },
				new Upgrade { Index = 29457, Name = "DI_FlintAxe", BaseName = "Axe_Stone", Display = "Flint axe", Tint = new Color(1f, 0.65f, 0.35f), Dark = true, UsesFactor = 2,
					Held = LumberAxe,
					Description = "A stone axe with a flint edge: chops the raft's blocks twice as fast and lasts twice as long." },
				new Upgrade { Index = 29458, Name = "DI_WeightedHook", BaseName = "Hook_Plastic", Display = "Weighted hook", Tint = new Color(0.45f, 1f, 0.6f), Dark = true, UsesFactor = 2,
					Held = MagnetHook,
					Description = "A plastic hook that pulls in half again as fast, picks things up twice as fast and lasts twice as long." },
				new Upgrade { Index = TableIndex, Name = TableName, BaseName = "Placeable_ResearchTable", Display = "Upgrade research table", Tint = TableTint, Table = true, CostFactor = 4,
					Description = "A research table of its own for the upgrades: research items here to learn better versions of Raft's things. What is researched at Raft's table doesn't count here." },
				// The raft set of 10-30 (29470-29499 are theirs; branch upgrades2, never shipped until 12-24): drawn darker (Dark)
				new Upgrade { Index = 29470, Name = "DI_ReinforcedChest", BaseName = "Placeable_Storage_Small", Display = "Reinforced small storage", Tint = new Color(0.8f, 0.55f, 0.3f), Dark = true,
					Setup = BigStorage, PrefabSetup = BigStorage,
					Description = "A small storage with half as many slots again." },
				new Upgrade { Index = 29471, Name = "DI_ReinforcedBox", BaseName = "Placeable_Storage_Medium", Display = "Reinforced storage box", Tint = new Color(0.55f, 0.45f, 0.85f), Dark = true,
					Setup = BigStorage, PrefabSetup = BigStorage,
					Description = "A storage with half as many slots again." },
				new Upgrade { Index = 29472, Name = "DI_QuickGrill", BaseName = "Placeable_CookingStand_Food_One", Display = "Quick grill", Tint = new Color(1f, 0.45f, 0.3f), Dark = true,
					Setup = FastCooking,
					Description = "A simple grill that cooks twice as fast." },
				new Upgrade { Index = 29473, Name = "DI_InductionGrill", BaseName = "Placeable_CookingStand_Food_Electric", Display = "Induction grill", Tint = new Color(0.35f, 0.75f, 1f), Dark = true,
					Setup = FastCooking,
					Description = "An electric grill that cooks twice as fast." },
				new Upgrade { Index = 29474, Name = "DI_ArcFurnace", BaseName = "Placeable_CookingStand_Smelter_Electric", Display = "Arc furnace", Tint = new Color(0.7f, 0.4f, 1f), Dark = true,
					Setup = FastCooking,
					Description = "An electric smelter that smelts twice as fast." },
				new Upgrade { Index = 29475, Name = "DI_LongNet", BaseName = "Placeable_CollectionNet_Basic", Display = "Long net", Tint = new Color(0.4f, 0.9f, 0.8f), Dark = true,
					Setup = WideNet,
					Description = "A simple collection net that catches from twice as wide an area and holds twice as many items." },
				new Upgrade { Index = 29476, Name = "DI_GreenhouseBed", BaseName = "Placeable_Cropplot_Medium", Display = "Greenhouse bed", Tint = new Color(0.45f, 0.95f, 0.4f), Dark = true,
					Every = WaterPlot, AlsoCosts = "CircuitBoard 1, Plastic 10",
					Description = "A medium crop plot that waters itself: its plants never go dry." },
				new Upgrade { Index = 29477, Name = "DI_AdvancedGreenhouse", BaseName = "Placeable_Cropplot_Large_Tier3", Display = "Advanced greenhouse", Tint = new Color(0.7f, 1f, 0.35f), Dark = true,
					Every = WaterPlot, AlsoCosts = "CircuitBoard 1, Plastic 15",
					Description = "An advanced large crop plot that waters itself: its plants never go dry." },
				new Upgrade { Index = 29478, Name = "DI_ComfyHammock", BaseName = "Placeable_Bed_Hammock", Display = "Comfy hammock", Tint = new Color(1f, 0.5f, 0.75f), Dark = true,
					Setup = ComfyBed,
					Description = "Sleeping in it heals twice as fast and makes you half as hungry and thirsty; you wake up from death with 75% health, food and water." },
				new Upgrade { Index = 29479, Name = "DI_WinchAnchor", BaseName = "Placeable_Anchor_Stationary_Advanced", Display = "Winch anchor", Tint = new Color(0.4f, 0.55f, 1f), Dark = true,
					Setup = QuickAnchor,
					Description = "An advanced stationary anchor with a winch: drops and weighs twice as fast." },
				new Upgrade { Index = 29480, Name = "DI_RoaringFireplace", BaseName = "Placeable_Lantern_Fireplace", Display = "Roaring fireplace", Tint = new Color(1f, 0.6f, 0.2f), Dark = true,
					Setup = BrightLight,
					Description = "A fireplace that lights twice as far and half again as bright." },
				// The third set (12-25, 29481-29498): things of the raft that had no better version yet
				new Upgrade { Index = 29481, Name = "DI_QuickPurifier", BaseName = "Placeable_CookingStand_Purifier_One", Display = "Quick purifier", Tint = new Color(0.35f, 0.75f, 1f), Dark = true,
					Setup = FastCooking,
					Description = "A simple purifier that purifies water twice as fast." },
				new Upgrade { Index = 29482, Name = "DI_RapidPurifier", BaseName = "Placeable_CookingStand_Purifier_Two", Display = "Rapid purifier", Tint = new Color(0.3f, 1f, 0.9f), Dark = true,
					Setup = FastCooking,
					Description = "An advanced purifier that purifies water twice as fast." },
				new Upgrade { Index = 29483, Name = "DI_TwinPumpPurifier", BaseName = "Placeable_Electric_Purifier", Display = "Twin-pump purifier", Tint = new Color(0.45f, 0.5f, 1f), Dark = true,
					Setup = TwinPump,
					Description = "An electric purifier with two pumps: twice as much fresh water for the same charge." },
				new Upgrade { Index = 29484, Name = "DI_FastRefiner", BaseName = "Placeable_BiofuelExtractor", Display = "Fast biofuel refiner", Tint = new Color(0.65f, 1f, 0.3f), Dark = true,
					Setup = FastRecycler,
					Description = "A biofuel refiner that works twice as fast." },
				new Upgrade { Index = 29485, Name = "DI_IndustrialRefiner", BaseName = "Placeable_BiofuelExtractor_Advanced", Display = "Industrial biofuel refiner", Tint = new Color(1f, 0.8f, 0.25f), Dark = true,
					Setup = FastRecycler,
					Description = "An advanced biofuel refiner that works twice as fast." },
				new Upgrade { Index = 29486, Name = "DI_WideSprinkler", BaseName = "Placeable_Sprinkler", Display = "Wide sprinkler", Tint = new Color(0.4f, 0.85f, 1f), Dark = true,
					Setup = SprinklerAsIs,
					Description = "A sprinkler that also waters the crop plots up to twice as far away." },
				new Upgrade { Index = 29487, Name = "DI_BusyBeehive", BaseName = "Placeable_BeeHive", Display = "Busy beehive", Tint = new Color(1f, 0.75f, 0.2f), Dark = true,
					Setup = BusyBees,
					Description = "A beehive whose bees make honey twice as fast." },
				new Upgrade { Index = 29488, Name = "DI_StormSail", BaseName = "Placeable_Sail", Display = "Storm sail", Tint = new Color(1f, 0.35f, 0.35f), Dark = true,
					Setup = SailAsIs,
					Description = "A sail for strong winds: while it is open the raft drifts 25% faster (two of them: 50%)." },
				new Upgrade { Index = 29489, Name = "DI_GreenhouseBox", BaseName = "Placeable_Cropplot_Small", Display = "Greenhouse box", Tint = new Color(0.5f, 1f, 0.55f), Dark = true,
					Every = WaterPlot, AlsoCosts = "CircuitBoard 1, Plastic 5",
					Description = "A small crop plot that waters itself: its plant never goes dry." },
				new Upgrade { Index = 29490, Name = "DI_AdvancedGreenhouseBox", BaseName = "Placeable_Cropplot_Small_Tier3", Display = "Advanced greenhouse box", Tint = new Color(0.3f, 0.9f, 0.65f), Dark = true,
					Every = WaterPlot, AlsoCosts = "CircuitBoard 1, Plastic 5",
					Description = "An advanced small crop plot that waters itself: its plant never goes dry." },
				new Upgrade { Index = 29491, Name = "DI_AdvancedGreenhouseBed", BaseName = "Placeable_Cropplot_Medium_Tier3", Display = "Advanced greenhouse bed", Tint = new Color(0.8f, 1f, 0.3f), Dark = true,
					Every = WaterPlot, AlsoCosts = "CircuitBoard 1, Plastic 10",
					Description = "An advanced medium crop plot that waters itself: its plants never go dry." },
				new Upgrade { Index = 29492, Name = "DI_EvergreenGrass", BaseName = "Placeable_Cropplot_Grass", Display = "Evergreen grass plot", Tint = new Color(0.35f, 1f, 0.45f), Dark = true,
					Every = WaterPlot, AlsoCosts = "CircuitBoard 1, Plastic 10",
					Description = "A grass plot that waters itself: its grass never goes dry." },
				new Upgrade { Index = 29493, Name = "DI_BigFridge", BaseName = "Placeable_Fridge", Display = "Big fridge", Tint = new Color(0.6f, 0.85f, 1f), Dark = true,
					OwnCost = "Plastic 20, MetalIngot 8, Hinge 4, CircuitBoard 2", MenuLike = "Placeable_Storage_Large",
					Setup = BigStorage, PrefabSetup = BigStorage,
					Description = "A fridge to build, which Raft has no recipe for, with half as many slots again." },
				new Upgrade { Index = 29494, Name = "DI_DeepCupboard", BaseName = "Placeable_Cupboard_Large", Display = "Deep cupboard", Tint = new Color(1f, 0.6f, 0.35f), Dark = true,
					Setup = BigStorage, PrefabSetup = BigStorage,
					Description = "A large cupboard with half as many slots again." },
				new Upgrade { Index = 29495, Name = "DI_SpringAnchor", BaseName = "Placeable_Anchor_Stationary", Display = "Spring anchor", Tint = new Color(0.35f, 1f, 0.8f), Dark = true,
					Setup = QuickAnchor,
					Description = "A stationary anchor with a spring: drops and weighs twice as fast." },
				new Upgrade { Index = 29496, Name = "DI_BlazingFireBasket", BaseName = "Placeable_Lantern_FireBasket", Display = "Blazing fire basket", Tint = new Color(1f, 0.5f, 0.15f), Dark = true,
					Setup = BrightLight,
					Description = "A fire basket that lights twice as far and half again as bright." },
				new Upgrade { Index = 29497, Name = "DI_CosyBed", BaseName = "Placeable_Bed_Basic", Display = "Cosy simple bed", Tint = new Color(0.75f, 0.55f, 1f), Dark = true,
					Setup = ComfyBed,
					Description = "A simple bed with a soft mattress: sleeping in it heals twice as fast and makes you half as hungry and thirsty; you wake up from death with 75% health, food and water." },
				new Upgrade { Index = 29498, Name = "DI_IronScarecrow", BaseName = "Placeable_Scarecrow", Display = "Iron scarecrow", Tint = new Color(0.7f, 0.8f, 0.95f), Dark = true,
					Setup = SturdyScarecrow, AlsoCosts = "MetalIngot 3",
					Description = "A simple scarecrow on an iron frame that seagulls can't peck to pieces." },
			};
		}

		/// <summary>Makes and registers the upgrades (the mod's Start). Safe to call again.</summary>
		public static void Register()
		{
			if (holder == null)
			{
				holder = new GameObject("DI_UpgradePrefabs");
				holder.SetActive(false);
				UnityEngine.Object.DontDestroyOnLoad(holder);
			}
			int made = 0;
			foreach (Upgrade u in Everything)
			{
				if (u.Item != null) continue;
				try { if (Make(u)) made++; }
				catch (Exception e) { Warn(u + ": " + e.Message); }
			}
			try { MonsterGear.Link(); } catch (Exception e) { Warn("monster gear: " + e.Message); }
			try { RareOres.Link(); } catch (Exception e) { Warn("rare ores: " + e.Message); }
			try { DeepGear.Link(); } catch (Exception e) { Warn("the big sea monsters' things: " + e.Message); }
			try { NewFish.Link(); FishDishes.Link(); } catch (Exception e) { Warn("new fish: " + e.Message); }
			// BlockCreator fills its static list of buildable items once; a world opened before this needs them added.
			var buildables = Traverse.Create(typeof(BlockCreator)).Field("buildableItems").GetValue<List<Item_Base>>();
			if (buildables != null && buildables.Count > 0)
				foreach (Upgrade u in Made.Where(u => u.Item.settings_buildable != null && u.Item.settings_buildable.GetBlockPrefabs() != null && !buildables.Contains(u.Item)))
					buildables.Add(u.Item);
			Log(made + " upgrades registered");
		}

		/// <summary>The first index an upgrade moves to when another mod has its own (AUDIT 11-09 #8).</summary>
		public const int ClashBase = 29600;
		/// <summary>The upgrades that had to move (or were left out) because another mod has their index, this start.</summary>
		static readonly List<string> clashed = new List<string>();
		public static IList<string> Clashed { get { return clashed.AsReadOnly(); } }
		static bool clashShown;
		static void Clash(string display) { if (!clashed.Contains(display)) clashed.Add(display); }

		/// <summary>The next index from ClashBase on that no item has and no upgrade or cosmetic declares, or -1.</summary>
		static int FreeIndex()
		{
			HashSet<int> ours = new HashSet<int>(Everything.SelectMany(x => new[] { x.Declared != 0 ? x.Declared : x.Index, x.Index }));
			for (int i = ClashBase; i < 32767; i++)
				if (!ours.Contains(i) && ItemManager.GetItemByIndex(i) == null) return i;
			return -1;
		}

		/// <summary>Tests: an upgrade made by a test (not in All) is taken out of Raft's items and the clash list again.</summary>
		internal static void ForgetForTest(Upgrade u)
		{
			if (u == null) return;
			Upgrade had;
			if (byIndex.TryGetValue(u.Index, out had) && had == u) byIndex.Remove(u.Index);
			clashed.Remove(u.Display);
			List<Item_Base> items = Traverse.Create(typeof(ItemManager)).Field("allAvailableItems").GetValue<List<Item_Base>>();
			if (items != null && u.Item != null) items.Remove(u.Item);
			u.Item = null;
		}

		/// <summary>The index the upgrade declared as <paramref name="declared"/> has now (the same unless it moved).</summary>
		public static int LiveIndex(int declared)
		{
			Upgrade u = Everything.FirstOrDefault(x => x.Declared == declared && x.Item != null);
			return u != null ? u.Index : declared;
		}

		/// <summary>The declared index of the upgrade whose index is now <paramref name="live"/> (the same unless it moved).</summary>
		public static int DeclaredIndex(int live)
		{
			Upgrade u;
			return byIndex.TryGetValue(live, out u) && u.Declared != 0 ? u.Declared : live;
		}

		#region The world's upgrade numbers (sweep 11-14)

		/// <summary>The world file's line of the moved upgrades' numbers ("declared:live,..."). A moved upgrade's number comes
		/// from the items other mods registered first: with mods loaded in another order, or a player with other mods, the
		/// same upgrade had another number, and the world's saved upgrades (by number) turned into other items. The world
		/// keeps the numbers it was played with; a load moves the upgrades back to them, and the host sends them to each
		/// player who joins.</summary>
		internal const string IndexLineKey = "upgradeindex";

		/// <summary>The moved upgrades as "declared:live,..." in declared order ("" when none moved).</summary>
		internal static string IndexMapText()
		{
			return string.Join(",", Made.Where(u => u.Index != u.Declared && u.Declared != 0).OrderBy(u => u.Declared)
				.Select(u => u.Declared.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + u.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray());
		}

		internal static bool HasIndexState { get { return IndexMapText().Length > 0; } }

		internal static IEnumerable<string> IndexLines()
		{
			string map = IndexMapText();
			if (map.Length > 0) yield return "@" + IndexLineKey + "=" + map;
		}

		internal static Dictionary<int, int> ParseIndexMap(string text)
		{
			var map = new Dictionary<int, int>();
			foreach (string pair in (text ?? "").Split(','))
			{
				string[] f = pair.Split(':');
				int d, l;
				if (f.Length == 2 && int.TryParse(f[0].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out d)
					&& int.TryParse(f[1].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out l)) map[d] = l;
			}
			return map;
		}

		/// <summary>The world file's line (WorldOptions.ReadLine): the upgrades go to the world's numbers.</summary>
		internal static bool ReadIndexLine(string key, string value)
		{
			if (key != IndexLineKey) return false;
			ApplyIndexMap(ParseIndexMap(value), "the world's numbers");
			return true;
		}

		/// <summary>Raft read the world's id (RGD_World.RestoreWorld, before the raft and the bags are restored): the
		/// upgrades go to the numbers in the world file, so the saved items are read as the same upgrades.</summary>
		internal static void AfterWorldRead()
		{
			if (!Made.Any()) return;
			string file = IslandWorldState.WorldFilePath;
			if (!System.IO.File.Exists(file)) return;
			string prefix = "@" + IndexLineKey + "=";
			string line = System.IO.File.ReadAllLines(file).FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal));
			// (no line: a world from before it, played with the numbers the upgrades get at the start - before, an earlier
			// world's numbers stayed on)
			if (line != null) ApplyFullMap(ParseIndexMap(line.Substring(prefix.Length)), "the world's numbers", false);
			else ApplyFullMap(null, "the start's numbers: the world has no list", true);
		}

		/// <summary>Every made upgrade to the number in <paramref name="map"/>; one not named goes to its declared number (a
		/// world's or the host's list names only the moved ones) or, with <paramref name="toFresh"/>, to the one it got at the
		/// start (Fresh). Before (sweep 11-15), an upgrade not named stayed where an earlier world or host had put it, and a
		/// player who joined a host with none moved kept another host's numbers.</summary>
		internal static int ApplyFullMap(Dictionary<int, int> map, string why, bool toFresh)
		{
			var full = new Dictionary<int, int>();
			foreach (Upgrade u in Made)
			{
				if (u.Declared == 0) continue;
				int to;
				if (map == null || !map.TryGetValue(u.Declared, out to)) to = toFresh && u.Fresh != 0 ? u.Fresh : u.Declared;
				if (to != u.Index) full[u.Declared] = to;
			}
			return ApplyIndexMap(full, why);
		}

		/// <summary>Moves made upgrades to the numbers in <paramref name="map"/> (declared -> live) where that number is free
		/// (or held by another upgrade that moves too); returns how many moved. Upgrades not in the map stay.</summary>
		internal static int ApplyIndexMap(Dictionary<int, int> map, string why)
		{
			if (map == null || map.Count == 0) return 0;
			var moves = new Dictionary<Upgrade, int>();
			foreach (KeyValuePair<int, int> kv in map)
			{
				Upgrade u = Made.FirstOrDefault(x => x.Declared == kv.Key);
				if (u == null || u.Index == kv.Value) continue;
				if (kv.Value != u.Declared && (kv.Value < ClashBase || kv.Value >= 32767)) { Warn(u.Display + ": number " + kv.Value + " (" + why + ") isn't one an upgrade moves to - kept at " + u.Index); continue; }
				moves[u] = kv.Value;
			}
			// (a number held by an item that doesn't move - another mod's, or an upgrade staying - can't be taken)
			bool dropped = true;
			while (dropped && moves.Count > 0)
			{
				dropped = false;
				foreach (KeyValuePair<Upgrade, int> m in moves.ToList())
				{
					Item_Base at = ItemManager.GetItemByIndex(m.Value);
					if (at == null || moves.Keys.Any(x => x.Item == at)) continue;
					Warn(m.Key.Display + ": number " + m.Value + " (" + why + ") is taken by '" + at.UniqueName + "' - kept at " + m.Key.Index + ". Load this world with the mods it was played with.");
					moves.Remove(m.Key);
					dropped = true;
				}
			}
			foreach (Upgrade u in moves.Keys) { Upgrade had; if (byIndex.TryGetValue(u.Index, out had) && had == u) byIndex.Remove(u.Index); }
			foreach (KeyValuePair<Upgrade, int> m in moves)
			{
				Upgrade u = m.Key;
				int from = u.Index;
				SetItemIndex(u.Item, m.Value);
				u.Index = m.Value;
				byIndex[u.Index] = u;
				if (u.Index == u.Declared) clashed.Remove(u.Display); else Clash(u.Display);
				Log(u.Display + " moved " + from + " -> " + u.Index + " (" + why + ")");
			}
			if (moves.Count > 0) UpgradeTableMenu.Refresh();
			return moves.Count;
		}

		static void SetItemIndex(Item_Base item, int index)
		{
			Traverse f = Traverse.Create(item).Field("uniqueIndex");
			if (f.FieldExists()) f.SetValue(index);
			if (item.UniqueIndex != index) item.Initialize(index, item.UniqueName, item.MaxUses);
		}

		#endregion

		/// <summary>An upgrade's AlsoCosts as Raft's items and amounts.</summary>
		internal static List<KeyValuePair<Item_Base, int>> AlsoCostsOf(Upgrade u)
		{
			var all = new List<KeyValuePair<Item_Base, int>>();
			foreach (string part in (u.AlsoCosts ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] w = part.Trim().Split(' ');
				Item_Base thing = ItemManager.GetItemByName(w[0]);
				if (thing != null) all.Add(new KeyValuePair<Item_Base, int>(thing, int.Parse(w[1])));
				else Log(u.Name + ": no item '" + w[0] + "' for its cost");
			}
			return all;
		}

		/// <summary>Once a session, in a world: tells the player which upgrades had to move or are missing (AUDIT 11-09 #8).</summary>
		static void TellClashes()
		{
			if (clashShown || clashed.Count == 0 || UnityEngine.Object.FindObjectOfType<HNotify>() == null) return;
			clashShown = true;
			DynamicIslands.Notify("Another mod uses the item numbers of " + (clashed.Count == 1 ? clashed[0] : clashed.Count + " Custom Islands upgrades") +
				": they were moved to free numbers. Keep the same mods for this world.", true, 10);
		}

		internal static bool Make(Upgrade u)
		{
			Item_Base baseItem = ItemManager.GetItemByName(u.CookedOf ?? u.BaseName);
			if (u.CookedOf != null && baseItem != null) { Cost made = baseItem.settings_cookable != null ? baseItem.settings_cookable.CookingResult : null; baseItem = made != null ? made.item : null; if (baseItem != null) u.BaseName = baseItem.UniqueName; }
			if (baseItem == null) { Warn("Raft has no item '" + u.BaseName + "': no " + u.Display); return false; }
			if (u.Declared == 0) u.Declared = u.Index;
			u.Index = u.Declared;
			Item_Base existing = ItemManager.GetItemByIndex(u.Index);
			if (existing != null)
			{
				int free = FreeIndex();
				if (free < 0) { Warn("Item index " + u.Index + " is taken by '" + existing.UniqueName + "' (another mod) and no index is free: no " + u.Display); Clash(u.Display); return false; }
				Warn("Item index " + u.Index + " is taken by '" + existing.UniqueName + "' (another mod): " + u.Display + " uses " + free + " instead");
				Clash(u.Display);
				u.Index = free;
			}
			u.Fresh = u.Index;

			Item_Base item = ScriptableObject.Instantiate(baseItem);
			item.name = u.Name;
			item.Initialize(u.Index, u.Name, u.Uses > 0 ? u.Uses : u.UsesTimes > 0f ? Mathf.Max(1, Mathf.RoundToInt(baseItem.MaxUses * u.UsesTimes)) : baseItem.MaxUses * u.UsesFactor);

			ItemInstance_Inventory inv = baseItem.settings_Inventory.Clone();
			inv.LocalizationTerm = "";
			inv.DisplayName = u.Display;
			inv.Description = u.Description;
			string icon = u.Icon ?? UpgradeSculpts.IconOf(u);
			inv.Sprite = (icon != null ? MonsterGearParts.Icon(icon, baseItem.settings_Inventory.Sprite != null ? baseItem.settings_Inventory.Sprite.pixelsPerUnit : 100f) : null) ?? TintedSprite(baseItem.settings_Inventory.Sprite, u.Tint, u.Name, u.Cosmetic || u.Gear ? (Color?)null : u.ShineColor) ?? baseItem.settings_Inventory.Sprite;
			item.settings_Inventory = inv;

			ItemInstance_Recipe recipe = baseItem.settings_recipe.Clone();
			var cost = (baseItem.settings_recipe.NewCost ?? new CostMultiple[0]).Select(c => new CostMultiple(c.items, c.amount * u.CostFactor)).ToList();
			if (u.OwnCost != null)
			{
				cost.Clear();
				foreach (string part in u.OwnCost.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
				{
					string[] w = part.Trim().Split(' ');
					Item_Base thing = ItemManager.GetItemByName(w[0]);
					if (thing != null) cost.Add(new CostMultiple(new[] { thing }, int.Parse(w[1])));
					else Log(u.Name + ": no item '" + w[0] + "' for its cost");
				}
			}
			if (u.ExtraCostItem != null)
			{
				Item_Base extra = ItemManager.GetItemByName(u.ExtraCostItem);
				if (extra != null) cost.Add(new CostMultiple(new[] { extra }, u.ExtraCostAmount));
			}
			foreach (KeyValuePair<Item_Base, int> also in AlsoCostsOf(u))
			{
				int at = cost.FindIndex(c => c.items != null && c.items.Length == 1 && c.items[0] == also.Key);
				if (at >= 0) cost[at] = new CostMultiple(cost[at].items, cost[at].amount + also.Value);
				else cost.Add(new CostMultiple(new[] { also.Key }, also.Value));
			}
			recipe.NewCost = cost.ToArray();
			Traverse t = Traverse.Create(recipe);
			// (the table is learned from the start - Tick, while the option is on; the rest at the table: Raft's never shows them)
			t.Field("_hiddenInResearchTable").SetValue(true);
			t.Field("learnedFromBeginning").SetValue(false);
			t.Field("blueprintItem").SetValue(null);
			t.Field("extraBlueprintItems").SetValue(null);
			// a skin (Raft's wooden bed) has no crafting tab of its own: take its base item's tab, so the menu lists it
			if (recipe.CraftingCategory == CraftingCategory.Skin)
			{
				Item_Base skinOf = t.Field("baseSkinItem").GetValue<Item_Base>();
				ItemInstance_Recipe from = skinOf != null && skinOf.settings_recipe != null && skinOf.settings_recipe.CraftingCategory != CraftingCategory.Skin ? skinOf.settings_recipe : null;
				t.Field("craftingCategory").SetValue(from != null ? from.CraftingCategory : CraftingCategory.Other);
				if (from != null)
				{
					t.Field("categoryOrder").SetValue(Traverse.Create(from).Field("categoryOrder").GetValue<int>());
					t.Field("subCategory").SetValue(from.SubCategory);
					t.Field("subCatergoryOrder").SetValue(from.SubCategoryOrder);
				}
			}
			Item_Base like = u.MenuLike != null ? ItemManager.GetItemByName(u.MenuLike) : null;
			if (like != null)
			{
				t.Field("craftingCategory").SetValue(like.settings_recipe.CraftingCategory);
				t.Field("categoryOrder").SetValue(Traverse.Create(like.settings_recipe).Field("categoryOrder").GetValue<int>());
				t.Field("subCategory").SetValue(like.settings_recipe.SubCategory);
				t.Field("subCatergoryOrder").SetValue(like.settings_recipe.SubCategoryOrder);
				if (recipe.AmountToCraft < 1) t.Field("amountToCraft").SetValue(1);
			}
			t.Field("baseSkinItem").SetValue(null);
			t.Field("skins").SetValue(new Item_Base[0]);
			t.Field("selectedSkin").SetValue(null);
			recipe.Learned = false;
			item.settings_recipe = recipe;

			Block[] prefabs = baseItem.settings_buildable != null ? baseItem.settings_buildable.GetBlockPrefabs() : null;
			if (prefabs != null && prefabs.Length > 0 && prefabs.All(p => p != null))
			{
				ItemInstance_Buildable b = baseItem.settings_buildable.Clone();
				Traverse.Create(b).Field("blockPrefabs").SetValue(prefabs.Select(p => ClonePrefab(p, baseItem, item, u)).ToArray());
				Traverse.Create(b).Field("mirroredVersion").SetValue(null);
				item.settings_buildable = b;
			}

			if (u.Finish != null) u.Finish(item);
			RAPI.RegisterItem(item);
			u.Item = ItemManager.GetItemByIndex(u.Index);
			if (u.Item == null) { Warn(u.Display + " couldn't be registered"); return false; }
			u.Base = baseItem;
			byIndex[u.Index] = u;
			Log(u + " registered from " + u.BaseName + ", cost " + CostText(recipe.NewCost) + (u.UsesFactor != 1 ? ", uses " + u.Item.MaxUses : ""));
			return true;
		}

		static Block ClonePrefab(Block prefab, Item_Base baseItem, Item_Base item, Upgrade u)
		{
			Block c = UnityEngine.Object.Instantiate(prefab, holder.transform);
			c.name = prefab.name + "_" + item.UniqueName;
			c.buildableItem = item;
			if (c.itemToReturnOnDestroy == null || c.itemToReturnOnDestroy == baseItem) c.itemToReturnOnDestroy = item;
			if (c.GetComponent<UpgradeBlock>() == null) c.gameObject.AddComponent<UpgradeBlock>();
			if (u.PrefabSetup != null)
				try { u.PrefabSetup(c.gameObject); }
				catch (Exception e) { Warn(u.Display + " prefab: " + e.Message); }
			UpgradeSculpts.Prefab(c.gameObject, u);
			return c;
		}

		/// <summary>The mod's unload: the items off again.</summary>
		public static void Unregister()
		{
			foreach (Upgrade u in Made.ToList())
			{
				try { RAPI.UnregisterItem(u.Item); } catch (Exception e) { Warn(u + ": " + e.Message); }
				var buildables = Traverse.Create(typeof(BlockCreator)).Field("buildableItems").GetValue<List<Item_Base>>();
				if (buildables != null) buildables.Remove(u.Item);
				u.Item = null;
			}
			byIndex.Clear();
			if (holder != null) UnityEngine.Object.Destroy(holder);
			holder = null;
		}

		/// <summary>For tests: the last "placement check" result line.</summary>
		public static string LastPlacementCheck;

		/// <summary>
		/// Each world load (and new world): every made upgrade must still be Raft's item at its index and name, the quick
		/// lookup must know it, a buildable one must have all its block prefabs and be in BlockCreator's list. A 3.4 player
		/// could not place the upgrade research table in an old world (no ghost at all) until a fresh world had been made;
		/// the cause is not proven, so whatever is found broken here is mended and logged (11-12).
		/// </summary>
		public static void PlacementCheck()
		{
			if (all == null) return;
			int ok = 0;
			List<string> mended = new List<string>(), bad = new List<string>();
			var buildables = Traverse.Create(typeof(BlockCreator)).Field("buildableItems").GetValue<List<Item_Base>>();
			foreach (Upgrade u in Made.ToList())
			{
				try
				{
					List<string> fix = new List<string>();
					Item_Base atIndex = ItemManager.GetItemByIndex(u.Index);
					if (atIndex != u.Item)
					{
						if (atIndex == null) { RAPI.RegisterItem(u.Item); fix.Add("re-registered"); }
						else { bad.Add(u.Name + " index " + u.Index + " is '" + atIndex.UniqueName + "'"); continue; }
					}
					if (ItemManager.GetItemByName(u.Name) != u.Item) bad.Add(u.Name + " by name is '" + (ItemManager.GetItemByName(u.Name) == null ? "none" : ItemManager.GetItemByName(u.Name).UniqueIndex.ToString()) + "'");
					Upgrade had;
					if (!byIndex.TryGetValue(u.Index, out had) || had != u) { byIndex[u.Index] = u; fix.Add("lookup"); }
					Block[] basePrefabs = u.Base != null && u.Base.settings_buildable != null ? u.Base.settings_buildable.GetBlockPrefabs() : null;
					if (basePrefabs != null && basePrefabs.Length > 0 && basePrefabs.All(p => p != null))
					{
						Block[] mine = u.Item.settings_buildable != null ? u.Item.settings_buildable.GetBlockPrefabs() : null;
						if (mine == null || mine.Length != basePrefabs.Length || mine.Any(p => p == null || p.buildableItem != u.Item))
						{
							if (holder == null) { holder = new GameObject("DI_UpgradePrefabs"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder); }
							// the old clones of this item go first, so a mend doesn't leave them piling up in the holder
							if (mine != null) foreach (Block old in mine) if (old != null && old.transform.parent == holder.transform) UnityEngine.Object.Destroy(old.gameObject);
							ItemInstance_Buildable b = u.Base.settings_buildable.Clone();
							Traverse.Create(b).Field("blockPrefabs").SetValue(basePrefabs.Select(p => ClonePrefab(p, u.Base, u.Item, u)).ToArray());
							Traverse.Create(b).Field("mirroredVersion").SetValue(null);
							u.Item.settings_buildable = b;
							fix.Add("prefabs re-cloned");
						}
						if (buildables != null && buildables.Count > 0 && !buildables.Contains(u.Item)) { buildables.Add(u.Item); fix.Add("buildable list"); }
					}
					if (fix.Count > 0) mended.Add(u.Name + " (" + string.Join(", ", fix.ToArray()) + ")"); else ok++;
				}
				catch (Exception e) { bad.Add(u.Name + ": " + e.Message); }
			}
			LastPlacementCheck = "placement check: " + ok + " ok, " + mended.Count + " mended" + (mended.Count > 0 ? " [" + string.Join("; ", mended.ToArray()) + "]" : "") +
				", " + bad.Count + " wrong" + (bad.Count > 0 ? " [" + string.Join("; ", bad.ToArray()) + "]" : "");
			if (mended.Count > 0 || bad.Count > 0) Warn(LastPlacementCheck); else Log(LastPlacementCheck);
		}

		static readonly HashSet<int> unknownLogged = new HashSet<int>();
		/// <summary>The surface check met a DI_ item that the quick lookup doesn't know: logged once per item a session.</summary>
		internal static void NoteUnknown(Item_Base item)
		{
			if (item == null || item.UniqueName == null || !item.UniqueName.StartsWith("DI_", StringComparison.Ordinal) || !unknownLogged.Add(item.UniqueIndex)) return;
			Upgrade u = Everything.FirstOrDefault(x => x.Name == item.UniqueName);
			Warn("placement: " + item.UniqueName + " (" + item.UniqueIndex + ") is not in the lookup" + (u == null ? " (no such upgrade)" :
				", upgrade index " + u.Index + ", made " + (u.Item != null) + ", same item " + (u.Item == item)));
		}

		public static string CostText(CostMultiple[] cost)
		{
			return cost == null ? "-" : string.Join(", ", cost.Select(c => c.amount + " " + string.Join("/", (c.items ?? new Item_Base[0]).Where(i => i != null).Select(i => i.UniqueName).ToArray())).ToArray());
		}

		/// <summary>Tests: every upgrade counts as learned (the crafting menu at its fullest).</summary>
		internal static bool TestAllLearned;

		/// <summary>Whether an upgrade can be crafted in this world now: the option on and the upgrade learned at the upgrade
		/// research table (the table itself: from the start).</summary>
		public static bool Craftable(Upgrade u)
		{
			return u != null && u.Item != null && u.Base != null && WorldOptions.On(WorldOptions.Upgrades) && (u.Table || TestAllLearned || UpgradeTable.IsLearned(u));
		}

		static float baseMaxSpeed = -1f;
		static Raft speedRaft;

		/// <summary>Every frame in a world: each upgrade's recipe learned exactly while Craftable (a world whose option is
		/// switched off hides them again; Raft's research table never shows them), and the raft's top speed raised by the
		/// running turbo engines' extra speed.</summary>
		public static void Tick()
		{
			if (all == null || !LoadSceneManager.IsGameSceneLoaded) return;
			foreach (Upgrade u in Registered)
			{
				bool on = Craftable(u);
				if (u.Item.settings_recipe.Learned != on) { u.Item.settings_recipe.Learned = on; Log(u.Display + (on ? " craftable" : " hidden")); }
			}
			UpgradeTable.Tick();
			TurboTopSpeed();
			StormSails();
			TellClashes();
		}

		#region Battery slots

		/// <summary>Lets a machine's battery slot take the large battery: a connection for it, with a blue copy of the
		/// battery's model beside Raft's one. Returns false when the slot has no battery model to copy.</summary>
		public static bool AddToSlot(Battery slot)
		{
			Item_Base large = LargeBattery;
			if (large == null || slot == null || slot.itemEnabler == null) return false;
			ItemObjectEnabler en = slot.itemEnabler;
			ItemModelConnection[] cons = en.GetObjectConnections() ?? new ItemModelConnection[0];
			if (cons.Any(c => c != null && c.item != null && c.item.UniqueIndex == LiveIndex(LargeBatteryIndex))) return true;
			ItemModelConnection basic = cons.FirstOrDefault(c => c != null && c.item != null && c.model != null && c.item.UniqueName == "Battery");
			if (basic == null) return false;
			GameObject model = UnityEngine.Object.Instantiate(basic.model, basic.model.transform.parent);
			model.name = basic.model.name + "_Large";
			model.SetActive(false);
			TintAll(model, Vivid(LargeBatteryTint));
			UpgradeParts.Add(model, Find(large.UniqueIndex));
			var con = new ItemModelConnection { item = large, model = model };
			Traverse.Create(en).Field("itemConnections").SetValue(cons.Concat(new[] { con }).ToArray());
			return true;
		}

		#endregion

		#region Better stats (Upgrade.Setup / Every)

		static void FastCooking(GameObject go)
		{
			foreach (CookingSlot s in go.GetComponentsInChildren<CookingSlot>(true))
			{
				Traverse f = Traverse.Create(s).Field("cookTimeMultiplier");
				f.SetValue(f.GetValue<float>() * FastCookFactor);
			}
		}

		static readonly Dictionary<Inventory, Inventory> bigInventories = new Dictionary<Inventory, Inventory>();

		static void BigStorage(GameObject go)
		{
			foreach (Storage_Small s in go.GetComponentsInChildren<Storage_Small>(true))
				if (s.inventoryPrefab != null) s.inventoryPrefab = BigInventory(s.inventoryPrefab);
		}

		/// <summary>A copy of a storage's inventory prefab with StorageSlotsFactor times its slots (full rows), made once.</summary>
		public static Inventory BigInventory(Inventory prefab)
		{
			Inventory big;
			if (bigInventories.TryGetValue(prefab, out big) && big != null) return big;
			if (bigInventories.ContainsValue(prefab)) return prefab;
			big = UnityEngine.Object.Instantiate(prefab, holder.transform);
			big.name = prefab.name + "_Reinforced";
			Slot[] slots = big.GetComponentsInChildren<Slot>(true);
			if (slots.Length > 0)
			{
				Slot last = slots[slots.Length - 1];
				GridLayoutGroupInfo grid = GridLayoutGroupInfo.Of(big.gridLayoutGroup, slots.Length);
				int want = Mathf.CeilToInt(slots.Length * StorageSlotsFactor / grid.columns) * grid.columns;
				for (int i = slots.Length; i < want; i++)
				{
					GameObject extra = UnityEngine.Object.Instantiate(last.gameObject, last.transform.parent);
					extra.name = last.gameObject.name + "_" + i;
				}
				int addedRows = (want - slots.Length) / grid.columns;
				float grow = addedRows * grid.rowHeight;
				// Taller panels: the grid's own rect and the inventory's root rect, so the new rows show inside the frame.
				foreach (RectTransform rt in new[] { big.gridLayoutGroup != null ? big.gridLayoutGroup.transform as RectTransform : null, big.transform as RectTransform }.Distinct())
					if (rt != null) rt.sizeDelta = new Vector2(rt.sizeDelta.x, rt.sizeDelta.y + grow);
				Log("Reinforced storage: " + slots.Length + " -> " + want + " slots (" + grid.columns + " columns, " + addedRows + " more rows)");
			}
			bigInventories[prefab] = big;
			return big;
		}

		/// <summary>Column count and row height of an inventory grid.</summary>
		struct GridLayoutGroupInfo
		{
			public int columns; public float rowHeight;
			public static GridLayoutGroupInfo Of(UnityEngine.UI.GridLayoutGroup g, int slots)
			{
				var info = new GridLayoutGroupInfo { columns = 5, rowHeight = 60f };
				if (g == null) return info;
				info.rowHeight = g.cellSize.y + g.spacing.y;
				if (g.constraint == UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount) info.columns = Mathf.Max(1, g.constraintCount);
				else if (g.constraint == UnityEngine.UI.GridLayoutGroup.Constraint.FixedRowCount) info.columns = Mathf.Max(1, Mathf.CeilToInt(slots / (float)Mathf.Max(1, g.constraintCount)));
				else
				{
					var rt = g.transform as RectTransform;
					float w = rt != null ? rt.rect.width - g.padding.horizontal : 0f;
					if (w > 0f) info.columns = Mathf.Max(1, Mathf.FloorToInt((w + g.spacing.x) / (g.cellSize.x + g.spacing.x)));
				}
				return info;
			}
		}

		static void WideNet(GameObject go)
		{
			foreach (ItemCollector c in go.GetComponentsInChildren<ItemCollector>(true))
			{
				Traverse t = Traverse.Create(c);
				var box = t.Field("collectorCollider").GetValue<Collider>() as BoxCollider;
				if (box != null)
				{
					// Twice as wide along the net's long side (the largest of the box's sides).
					Vector3 s = box.size;
					if (s.x >= s.y && s.x >= s.z) s.x *= 2f; else if (s.z >= s.y) s.z *= 2f; else s.y *= 2f;
					box.size = s;
				}
				Traverse max = t.Field("maxNumberOfItems");
				max.SetValue(max.GetValue<int>() * 2);
			}
		}

		static void BigTanks(GameObject go)
		{
			foreach (Tank tank in go.GetComponentsInChildren<Tank>(true)) tank.maxCapacity *= 2f;
		}

		static void WaterPlot(GameObject go)
		{
			if (!Raft_Network.IsHost) return;
			foreach (Cropplot plot in go.GetComponentsInChildren<Cropplot>(true))
				if (plot.SlotsNeedWater()) plot.AddWater(false);
		}

		static void Turbo(GameObject go)
		{
			foreach (MotorWheel m in go.GetComponentsInChildren<MotorWheel>(true))
			{
				Traverse t = Traverse.Create(m);
				t.Field("_motorStrenght").SetValue(t.Field("_motorStrenght").GetValue<int>() * TurboStrengthFactor);
				t.Field("_extraMotorStrength").SetValue(t.Field("_extraMotorStrength").GetValue<int>() * TurboStrengthFactor);
				t.Field("_raftSpeed").SetValue(t.Field("_raftSpeed").GetValue<float>() * TurboSpeedFactor);
				t.Field("timePerFuel").SetValue(t.Field("timePerFuel").GetValue<float>() * TurboFuelTimeFactor);
			}
		}

		/// <summary>Raft caps the raft's speed at Raft.maxSpeed (Raft.FixedUpdate), which a turbo engine would reach at
		/// once: the cap is raised by what the running turbo engines add over plain engines.</summary>
		static void TurboTopSpeed()
		{
			Raft raft = ComponentManager<Raft>.Value;
			if (raft == null) return;
			if (raft != speedRaft) { speedRaft = raft; baseMaxSpeed = raft.maxSpeed; baseDrift = raft.waterDriftSpeed; }
			Upgrade turbo = Find("DI_TurboEngine");
			float extra = 0f;
			if (turbo != null && turbo.Item != null && RaftVelocityManager.Motors != null)
				foreach (MotorWheel m in RaftVelocityManager.Motors)
				{
					if (m == null || !m.MotorState) continue;
					Block b = m.GetComponentInParent<Block>();
					if (b != null && b.buildableItem == turbo.Item) extra += m.RaftSpeed - m.RaftSpeed / TurboSpeedFactor;
				}
			float want = Mathf.Max(baseMaxSpeed + extra, baseDrift * (1f + StormSailBoost * StormSailsOpen));
			if (Mathf.Abs(raft.maxSpeed - want) > 0.0001f) raft.maxSpeed = want;
		}

		static float baseDrift = -1f;
		/// <summary>How many storm sails are open on the raft now (at most StormSailsMax count).</summary>
		public static int StormSailsOpen { get; private set; }

		/// <summary>Raft's sails only steer (Raft.FixedUpdate adds their directions); without engines the raft moves at its
		/// drift speed (Raft.ControlSpeed towards waterDriftSpeed). Open storm sails raise that speed. The host moves the raft,
		/// but every machine keeps the same number, so a new host after a reload has it too.</summary>
		static void StormSails()
		{
			Raft raft = ComponentManager<Raft>.Value;
			if (raft == null || raft != speedRaft) { StormSailsOpen = 0; return; }
			int open = 0;
			Upgrade storm = Find("DI_StormSail");
			if (storm != null && storm.Item != null && Sail.AllSails != null)
				foreach (Sail s in Sail.AllSails)
				{
					if (s == null || !s.open || open >= StormSailsMax) continue;
					Block b = s.GetComponentInParent<Block>();
					if (b != null && b.buildableItem == storm.Item) open++;
				}
			StormSailsOpen = open;
			float want = baseDrift * (1f + StormSailBoost * open);
			if (Mathf.Abs(raft.waterDriftSpeed - want) > 0.0001f) raft.waterDriftSpeed = want;
		}

		/// <summary>The storm sail's boost is counted in StormSails.</summary>
		static void SailAsIs(GameObject go) { }

		/// <summary>The wide sprinkler's reach is added in WaterWide.</summary>
		static void SprinklerAsIs(GameObject go) { }

		static readonly MethodInfo waterPlot = AccessTools.Method(typeof(Sprinkler), "WaterCropplot"), waterEffects = AccessTools.Method(typeof(Sprinkler), "PlayWaterEffects");

		/// <summary>After a sprinkler has watered its plots (host): a wide one goes on with the thirsty plots up to
		/// SprinklerRangeFactor times as far away, each costing water and charge like Raft's own. Returns how many.</summary>
		internal static int WaterWide(Sprinkler s)
		{
			if (!Raft_Network.IsHost || s == null) return 0;
			UpgradeBlock block = s.GetComponentInParent<UpgradeBlock>();
			if (block == null || block.Upgrade == null || block.Upgrade.Name != "DI_WideSprinkler") return 0;
			Traverse t = Traverse.Create(s);
			Transform centre = t.Field("findGrassPlotCenterPoint").GetValue<Transform>();
			if (centre == null) centre = s.transform;
			var seen = new HashSet<Cropplot>();
			int watered = 0;
			foreach (Collider c in Physics.OverlapSphere(centre.position, SprinklerRange * SprinklerRangeFactor, t.Field("waterableLayer").GetValue<LayerMask>()))
			{
				if (!s.CanWater) break;
				Cropplot plot = c.GetComponentInParent<Cropplot>();
				if (plot == null) plot = c.GetComponentInChildren<Cropplot>();
				if (plot == null || !seen.Add(plot) || Mathf.Abs(plot.transform.position.y - s.transform.position.y) > SprinklerHeight || !plot.SlotsNeedWater()) continue;
				waterPlot.Invoke(s, new object[] { plot });
				watered++;
			}
			if (watered > 0)
			{
				// (its own spray, for every player, as Raft shows it)
				s.StartCoroutine((System.Collections.IEnumerator)waterEffects.Invoke(s, null));
				Raft_Network net = ComponentManager<Raft_Network>.Value;
				if (net != null) net.RPC(new Message_NetworkBehaviour_ID(Messages.Sprinkler_Water, net.NetworkIDManager, s.ObjectIndex), Target.Other, Steamworks.EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
			}
			return watered;
		}

		/// <summary>Twin-pump purifier: more water per pump, the same charge.</summary>
		static void TwinPump(GameObject go)
		{
			foreach (Electric_Purifier p in go.GetComponentsInChildren<Electric_Purifier>(true))
			{
				Traverse f = Traverse.Create(p).Field("tankFillPerPump");
				f.SetValue(f.GetValue<int>() * PumpFactor);
			}
		}

		/// <summary>Busy beehive: set before BeeHive.OnBlockPlaced makes its timer from the cooldown.</summary>
		static void BusyBees(GameObject go)
		{
			foreach (BeeHive b in go.GetComponentsInChildren<BeeHive>(true)) Grow(Traverse.Create(b).Field("productionCooldown"), BeeTimeFactor);
		}

		static void StrongTurbine(GameObject go)
		{
			foreach (WindTurbine w in go.GetComponentsInChildren<WindTurbine>(true))
			{
				Traverse f = Traverse.Create(w).Field("batteryChargesPerTick");
				f.SetValue(f.GetValue<int>() * 2);
			}
		}

		static void ComfyBed(GameObject go)
		{
			foreach (Bed bed in go.GetComponentsInChildren<Bed>(true))
			{
				Traverse t = Traverse.Create(bed);
				foreach (string f in new[] { "healthPercentage", "hungerPercentage", "thirstPercentage" })
					t.Field(f).SetValue(Mathf.Max(t.Field(f).GetValue<float>(), BedRespawnPercent));
				t.Field("healthRegen").SetValue(t.Field("healthRegen").GetValue<float>() * BedRegenFactor);
				t.Field("hungerDecay").SetValue(t.Field("hungerDecay").GetValue<float>() * BedDecayFactor);
				t.Field("thirstDecay").SetValue(t.Field("thirstDecay").GetValue<float>() * BedDecayFactor);
			}
		}

		static void MagnetHook(GameObject go)
		{
			foreach (Hook h in go.GetComponentsInChildren<Hook>(true))
			{
				h.pullSpeed *= HookPullFactor;
				h.gatherTime *= HookGatherFactor;
			}
		}

		static void TitaniumRod(GameObject go)
		{
			foreach (FishingRod r in go.GetComponentsInChildren<FishingRod>(true))
			{
				if (r.bobber == null || !r.bobber.transform.IsChildOf(go.transform)) { Warn("Titanium rod: its bobber isn't part of its model; fish bite as on the metal rod"); continue; }
				Interval_Float w = Traverse.Create(r.bobber).Field("waitTime").GetValue<Interval_Float>();
				if (w == null) continue;
				w.minValue *= RodBiteFactor;
				w.maxValue *= RodBiteFactor;
			}
		}

		static void SwiftFlippers(Equipment e)
		{
			Traverse f = Traverse.Create(e).Field("swimSpeedMultiplier");
			f.SetValue(1f + (f.GetValue<float>() - 1f) * FlipperBoostFactor);
		}

		static void LargeAirTank(Equipment e)
		{
			Traverse f = Traverse.Create(e).Field("oxygenLostMultiplier");
			f.SetValue(f.GetValue<float>() * AirLossFactor);
		}

		static void RapidCharger(GameObject go)
		{
			foreach (BatteryCharger c in go.GetComponentsInChildren<BatteryCharger>(true))
				c.chargePerFuelTick *= ChargerFactor;
		}

		static void FastRecycler(GameObject go)
		{
			foreach (Placeable_Extractor x in go.GetComponentsInChildren<Placeable_Extractor>(true))
			{
				Traverse f = Traverse.Create(x).Field("processCooldown");
				f.SetValue(f.GetValue<float>() * RecyclerTimeFactor);
			}
		}

		static void BrightLight(GameObject go)
		{
			foreach (LightSingularity s in go.GetComponentsInChildren<LightSingularity>(true))
			{
				s.maxRange *= LightRangeFactor;
				s.maxIntensity *= LightIntensityFactor;
			}
			foreach (Light l in go.GetComponentsInChildren<Light>(true))
			{
				l.range *= LightRangeFactor;
				l.intensity *= LightIntensityFactor;
			}
			// (the wooden lantern has no light of its own: Raft's light manager lights it from these numbers when placed)
			foreach (LightSingularityExternal x in go.GetComponentsInChildren<LightSingularityExternal>(true))
			{
				x.lightRange *= LightRangeFactor;
				x.intensity *= LightIntensityFactor;
			}
		}

		/// <summary>A hand-held upgrade whose hand model needs no stats of its own (the large battery).</summary>
		static void HeldAsIs(GameObject go) { }

		static void Telescope(GameObject go)
		{
			foreach (Binoculars b in go.GetComponentsInChildren<Binoculars>(true))
			{
				Traverse f = Traverse.Create(b).Field("minFOV");
				f.SetValue(f.GetValue<float>() * TelescopeFovFactor);
			}
		}

		static void StrongWeapon(GameObject go)
		{
			foreach (MeleeWeapon w in go.GetComponentsInChildren<MeleeWeapon>(true))
			{
				Traverse f = Traverse.Create(w).Field("damage");
				f.SetValue(Mathf.RoundToInt(f.GetValue<int>() * WeaponDamageFactor));
			}
		}

		static void LongPaddle(GameObject go)
		{
			foreach (Paddle p in go.GetComponentsInChildren<Paddle>(true))
			{
				Traverse f = Traverse.Create(p).Field("paddleForce");
				f.SetValue(f.GetValue<float>() * PaddleFactor);
			}
		}

		static void QuickTable(GameObject go)
		{
			foreach (CookingTable t in go.GetComponentsInChildren<CookingTable>(true))
				if (t.GetComponent<QuickCooking>() == null) t.gameObject.AddComponent<QuickCooking>();
		}

		static void SturdyScarecrow(GameObject go)
		{
			foreach (Scarecrow s in go.GetComponentsInChildren<Scarecrow>(true))
				s.invurnerable = true;
		}

		static void MasterHammer(GameObject go)
		{
			foreach (Hammer h in go.GetComponentsInChildren<Hammer>(true))
			{
				Traverse f = Traverse.Create(h).Field("blockRepairAmount");
				f.SetValue(f.GetValue<int>() * HammerRepairFactor);
			}
		}

		static void Longbow(GameObject go)
		{
			// (the bow shoots with ThrowableComponent_Bow; its force is ThrowableComponent.throwForce)
			foreach (ThrowableComponent t in go.GetComponentsInChildren<ThrowableComponent>(true))
			{
				Traverse f = Traverse.Create(t).Field("throwForce");
				f.SetValue(f.GetValue<Vector3>() * BowFactor);
			}
			foreach (Throwable t in go.GetComponentsInChildren<Throwable>(true))
				t.throwForceMultiplier *= BowFactor;
			foreach (ChargeMeter c in go.GetComponentsInChildren<ChargeMeter>(true))
			{
				Traverse f = Traverse.Create(c).Field("chargeSpeed");
				f.SetValue(f.GetValue<float>() * BowFactor);
			}
		}

		/// <summary>Studded leather armour: the piece's armour times ArmorFactor (at most ArmorPieceMax).</summary>
		internal static void Armor(Equipment e)
		{
			var a = e as Equipment_ArmorPiece;
			if (a == null) { Warn(e.name + ": not an armour piece, armour unchanged"); return; }
			a.armorValue = Mathf.Max(a.armorValue, Mathf.Min(Mathf.RoundToInt(a.armorValue * ArmorFactor), ArmorPieceMax));
		}

		static void LumberAxe(GameObject go)
		{
			foreach (Axe a in go.GetComponentsInChildren<Axe>(true))
				a.chopBlockTime *= AxeTimeFactor;
		}

		static void QuickAnchor(GameObject go)
		{
			foreach (Anchor_Stationary a in go.GetComponentsInChildren<Anchor_Stationary>(true))
			{
				Traverse t = Traverse.Create(a);
				foreach (string f in new[] { "dropSpeed", "weighSpeed" })
					t.Field(f).SetValue(t.Field(f).GetValue<float>() * AnchorSpeedFactor);
			}
		}

		static void DeepDetector(GameObject go)
		{
			foreach (MetalDetector d in go.GetComponentsInChildren<MetalDetector>(true))
				foreach (string f in new[] { "searchCooldown", "minimumSearchCooldown" })
					Grow(Traverse.Create(d).Field(f), DetectorBeepFactor);
		}

		/// <summary>Long shovel, long sweep net, sharp shears: the tool's reach times ReachFactor.</summary>
		static void LongReach(GameObject go)
		{
			foreach (Shovel s in go.GetComponentsInChildren<Shovel>(true)) Grow(Traverse.Create(s).Field("useRange"), ReachFactor);
			foreach (SweepNet n in go.GetComponentsInChildren<SweepNet>(true)) n.useRange *= ReachFactor;
			foreach (ResourceCollector r in go.GetComponentsInChildren<ResourceCollector>(true)) Grow(Traverse.Create(r).Field("toolUseRange"), ReachFactor);
		}

		static void Grow(Traverse f, float factor) { f.SetValue(f.GetValue<float>() * factor); }

		static void RapidNetLauncher(GameObject go)
		{
			foreach (ThrowableComponent_NetGun g in go.GetComponentsInChildren<ThrowableComponent_NetGun>(true))
			{
				Grow(Traverse.Create(g).Field("reloadDuration"), NetReloadFactor);
				// (a shot also waits for this cooldown: reloading faster alone would barely fire faster)
				Grow(Traverse.Create(g).Field("originShotCooldown"), NetReloadFactor);
				Traverse f = Traverse.Create(g).Field("throwForce");
				f.SetValue(f.GetValue<Vector3>() * BowFactor);
			}
		}

		/// <summary>The head light's lamp sits on the model it shares with the advanced head light: brighter only while worn.</summary>
		static readonly Dictionary<Light, Vector2> lightBase = new Dictionary<Light, Vector2>();

		static void Floodlight(Equipment e, bool on)
		{
			Light l = Traverse.Create(e).Field("lightSourceLight").GetValue<Light>();
			if (l == null)
			{
				// (the upgrade's own copy may not have found its lamp yet: it is under the model it shares with its base)
				Transform m = Traverse.Create(e).Field("localModel").GetValue<Transform>() ?? Traverse.Create(e).Field("remoteModel").GetValue<Transform>();
				l = m != null ? m.GetComponentInChildren<Light>(true) : null;
			}
			if (l == null) return;
			Vector2 b;
			if (!lightBase.TryGetValue(l, out b)) lightBase[l] = b = new Vector2(l.range, l.intensity);
			l.range = on ? b.x * LightRangeFactor : b.x;
			l.intensity = on ? b.y * LightIntensityFactor : b.y;
		}

		#endregion

		#region Hand-held and worn upgrades

		/// <summary>Equipment_Model.Equip / UnEquip: worn upgrades share their base's model, so it gets the upgrade's tint
		/// while one is worn and its own colours back when it comes off or the base is put on; then Wearing runs.</summary>
		public static void WornChanged(Equipment e, bool on)
		{
			if (all == null || e == null || e.equipableItem == null) return;
			Upgrade u = Find(e.equipableItem.UniqueIndex);
			if (u == null && !on) return;
			Traverse t = Traverse.Create(e);
			Color c = u != null && on ? u.Tint : Color.white; Transform own = t.Field("localModel").GetValue<Transform>(), seen = t.Field("remoteModel").GetValue<Transform>();
			foreach (string f in new[] { "localModel", "remoteModel" })
			{
				Transform m = t.Field(f).GetValue<Transform>();
				if (m == null) continue;
				if (u != null && on && u.Gear && !UpgradeSculpts.Has(u)) { Untint(m.gameObject); if (!u.HideBase && c != Color.white) TintAll(m.gameObject, c, u.Whiten); }
				else if (u != null && on && UpgradeSculpts.SpecOf(u, m.gameObject) != null) { Untint(m.gameObject); UpgradeSculpts.Restore(m.gameObject); UpgradeSculpts.Put(m.gameObject, u, true); }
				else if (u != null && on) { UpgradeSculpts.Restore(m.gameObject); Untint(m.gameObject); TintAll(m.gameObject, c, u.Whiten); UpgradeParts.Add(m.gameObject, u); Shine(m.gameObject, u.ShineColor); }
				else { UpgradeSculpts.Restore(m.gameObject); Untint(m.gameObject); }
				MonsterGearParts.Dress(m.gameObject, u != null && u.Gear && !UpgradeSculpts.Has(u) ? u : null, on, m == own || own == null, m == seen || seen == null);
			}
			if (u != null && u.Gear) { MonsterGear.Changed(u, e, on); OreWorn.Changed(u, e, on); DeepGear.Changed(u, e, on); }
			if (u != null && u.Wearing != null) u.Wearing(e, on);
		}

		/// <summary>In UseItemController.Awake, before it builds its dictionary: each hand-held upgrade gets a copy of its base
		/// item's hand model (tinted, its stats set by Held) and a connection of its own.</summary>
		public static void AddHeldItems(UseItemController c)
		{
			if (all == null || c == null) return;
			var list = Traverse.Create(c).Field("allConnections").GetValue<List<ItemConnection>>();
			if (list == null) return;
			MonsterGear.Hands = c;
			foreach (Upgrade u in Made.Where(x => x.Held != null).ToList())
			{
				if (list.Any(k => k != null && k.inventoryItem == u.Item)) continue;
				ItemConnection b = list.FirstOrDefault(k => k != null && k.inventoryItem != null && k.obj != null && k.inventoryItem.UniqueIndex == u.Base.UniqueIndex);
				if (b == null) { Warn(u + ": the player has no hand model of " + u.BaseName); continue; }
				GameObject o = UnityEngine.Object.Instantiate(b.obj, b.obj.transform.parent, false);
				o.name = b.obj.name + "_" + u.Name;
				try { if (u.Gear && !UpgradeSculpts.Has(u)) MonsterGearParts.InHand(o, u); else if (UpgradeSculpts.Put(o, u)) o.transform.localScale *= HeldGrow; else { TintAll(o, u.Tint, u.Whiten); UpgradeParts.Add(o, u); o.transform.localScale *= HeldGrow; Shine(o, u.ShineColor); } u.Held(o); }
				catch (Exception e) { Warn(u + ": " + e.Message); }
				list.Add(new ItemConnection { name = u.Name, inventoryItem = u.Item, obj = o, objs = b.objs });
				int n = CopyAnimationEvents(c, b.obj, o);
				Log(u.Name + ": hand model with " + n + " animation event(s) of " + u.BaseName);
			}
			try { MacheteAsWeapon(list); } catch (Exception e) { Warn("titanium machete as a weapon: " + e.Message); }
		}

		/// <summary>The titanium machete's weapon stats after MacheteAsWeapon: Raft's machete's damage and attack layers, and what
		/// the titanium one got (for CI checks and the report).</summary>
		public static string MacheteNote = "";

		/// <summary>User 11-12: the titanium machete must also hurt creatures. Raft's machete is a MeleeWeapon of its own; when
		/// it cannot hurt one (no damage, or its attack layers miss the layers the titanium sword hits creatures on), the
		/// titanium machete gets the sword's attack layers on top of its own (so it still cuts vines and quest plants) and a
		/// damage between the titanium spear's and the greatsword's.</summary>
		static void MacheteAsWeapon(List<ItemConnection> list)
		{
			MeleeWeapon Of(string name)
			{
				ItemConnection k = list.FirstOrDefault(x => x != null && x.inventoryItem != null && x.obj != null && x.inventoryItem.UniqueName == name);
				return k != null ? k.obj.GetComponentInChildren<MeleeWeapon>(true) : null;
			}
			MeleeWeapon machete = Of("Machete"), mine = Of("DI_TitaniumMachete"), spear = Of("DI_TitaniumSpear"), sword = Of("DI_TitaniumGreatsword");
			if (mine == null || sword == null) return;
			int baseDamage = machete != null ? Traverse.Create(machete).Field("damage").GetValue<int>() : -1;
			int baseMask = machete != null ? machete.attackMask.value : 0, swordMask = sword.attackMask.value;
			bool hurts = baseDamage > 0 && (baseMask & swordMask) == swordMask;
			MacheteNote = "Raft's machete: damage " + baseDamage + ", attack layers " + baseMask + " (sword " + swordMask + ")";
			if (hurts) { MacheteNote += ": it hurts creatures, the titanium one keeps x" + WeaponDamageFactor; Log(MacheteNote); return; }
			int lo = spear != null ? Traverse.Create(spear).Field("damage").GetValue<int>() : 0;
			int hi = Traverse.Create(sword).Field("damage").GetValue<int>();
			int dmg = Mathf.Max(Traverse.Create(mine).Field("damage").GetValue<int>(), Mathf.RoundToInt((lo + hi) / 2f));
			Traverse.Create(mine).Field("damage").SetValue(dmg);
			mine.attackMask = mine.attackMask.value | swordMask;
			MacheteNote += ": the titanium machete gets damage " + dmg + " (spear " + lo + ", greatsword " + hi + ") and layers " + mine.attackMask.value;
			Log(MacheteNote);
		}

		/// <summary>Raft's AnimationEventCaller sends each animation event (OnMeleeHit, Animation_HookThrow, the paddle stroke...)
		/// to a fixed GameObject: the base item's hand model. A cloned hand model gets none of them, so a cloned weapon swung
		/// but never hit and a cloned hook never threw (11-12 player report). Every connection whose receiver is the base
		/// model or one of its children gets a copy aimed at the same spot in the clone; the caller only sends to active
		/// objects, so the hidden base model and the clone never both get it.</summary>
		static int CopyAnimationEvents(UseItemController c, GameObject from, GameObject to)
		{
			int n = 0;
			Network_Player np = c.GetComponentInParent<Network_Player>();
			Transform root = np != null ? np.transform : c.transform.root;
			foreach (AnimationEventCaller caller in root.GetComponentsInChildren<AnimationEventCaller>(true))
			{
				var cons = Traverse.Create(caller).Field("connections").GetValue<List<AnimationConnection>>();
				if (cons == null) continue;
				foreach (AnimationConnection a in cons.ToList())
				{
					if (a == null || a.objectReciever == null) continue;
					Transform t = Twin(from.transform, to.transform, a.objectReciever.transform);
					if (t == null) continue;
					cons.Add(new AnimationConnection
					{
						name = a.name, layerName = a.layerName, stateName = a.stateName, functionName = a.functionName,
						functionParameter = a.functionParameter, objectReciever = t.gameObject, timeOfEvent = a.timeOfEvent,
						active = a.active, calledEvent = false, lastNormalizedTime = a.lastNormalizedTime
					});
					n++;
				}
			}
			return n;
		}

		/// <summary>The transform in clone <paramref name="to"/> at the same child path as <paramref name="t"/> has under
		/// <paramref name="from"/>; null when t is not from or one of its children.</summary>
		static Transform Twin(Transform from, Transform to, Transform t)
		{
			var path = new List<int>();
			for (Transform x = t; x != from; x = x.parent)
			{
				if (x == null) return null;
				path.Add(x.GetSiblingIndex());
			}
			Transform r = to;
			for (int i = path.Count - 1; i >= 0; i--)
			{
				if (path[i] >= r.childCount) return null;
				r = r.GetChild(path[i]);
			}
			return r;
		}

		/// <summary>In PlayerEquipment.Awake, before it gathers its Equipment: each worn upgrade gets a copy of its base item's
		/// Equipment component (all its fields, so it shows the same model) on an object of its own, its stats set by Worn.</summary>
		public static void AddEquipment(PlayerEquipment pe)
		{
			if (all == null || pe == null) return;
			Equipment[] have = pe.GetComponentsInChildren<Equipment>(true);
			foreach (Upgrade u in Made.Where(x => x.Worn != null || x.Wearing != null).ToList())
			{
				if (have.Any(e => e.equipableItem == u.Item)) continue;
				Equipment b = have.FirstOrDefault(e => e.equipableItem != null && e.equipableItem.UniqueIndex == u.Base.UniqueIndex);
				if (b == null) { Warn(u + ": the player has no equipment for " + u.BaseName); continue; }
				var go = new GameObject(b.name + "_" + u.Name);
				go.SetActive(false);
				go.transform.SetParent(b.transform.parent != null ? b.transform.parent : pe.transform, false);
				var c = (Equipment)go.AddComponent(b.GetType());
				for (Type t = b.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
					foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
						f.SetValue(c, f.GetValue(b));
				c.equipableItem = u.Item;
				try { if (u.Worn != null) u.Worn(c); }
				catch (Exception e) { Warn(u + ": " + e.Message); }
				go.SetActive(b.gameObject.activeSelf);
			}
		}

		#endregion

		#region Look

		/// <summary>How much bigger a hand-held upgrade's model is than its base item's. (Placed ones keep their size: a bigger
		/// collider would stop pieces fitting on the grid next to them.)</summary>
		public const float HeldGrow = 1.1f;
		/// <summary>The glints round a placed or hand-held upgrade (a child of its model).</summary>
		public const string ShineName = "DI_UpgradeShine";

		/// <summary>How bright a Dark upgrade's tint is against its vivid one (unless the upgrade sets ShadeBy).</summary>
		public const float DarkShade = 0.55f;

		/// <summary>A tint shaded darker (hue and saturation kept): a Dark upgrade's model and icon.</summary>
		public static Color Shade(Color c, float by) { return new Color(c.r * by, c.g * by, c.b * by, 1f); }

		/// <summary>A tint made strong enough to see on Raft's textures (its hue kept): a pale one hardly showed (2026-10-14 pictures).</summary>
		public static Color Vivid(Color c)
		{
			float h, sat, v;
			Color.RGBToHSV(c, out h, out sat, out v);
			return Color.HSVToRGB(h, Mathf.Clamp(Mathf.Max(sat * 1.7f, 0.5f), 0f, 0.85f), 1f);
		}

		/// <summary>Tints every material under root; a material with no colour of its own (Raft's texture-only shaders) through its
		/// textures, as the randomizer's animals. Returns how many materials.</summary>
		public static int TintAll(GameObject root, Color tint, bool whiten = false)
		{
			int n = 0;
			if (root == null) return 0;
			foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
			{
				if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer || UpgradeParts.IsPart(r) || r.GetComponent<TextMesh>() != null) continue;
				// Whiten: a colour over 1 makes TintTextures lift the dark parts (the titanium spear looked like the scrap one)
				int w = whiten ? WorldRandomizer.TintTextures(r, tint * WhitenLift) : 0;
				if (w > 0) { n += w; continue; }
				int k = ObjectProps.TintRenderer(r, whiten ? tint * WhitenLift : tint);
				n += k > 0 ? k : WorldRandomizer.TintTextures(r, tint);
			}
			return n;
		}

		/// <summary>How much lighter than its tint a Whiten upgrade is drawn (over 1: TintTextures lifts by 0.6 of the excess).</summary>
		public const float WhitenLift = 1.9f;

		/// <summary>Takes TintAll, the parts and Shine off again (a worn upgrade taken off: the model is shared with its base item).</summary>
		public static void Untint(GameObject root)
		{
			if (root == null) return;
			UpgradeParts.Remove(root);
			Transform glints = root.transform.Find(ShineName);
			if (glints != null) { glints.SetParent(null, false); UnityEngine.Object.Destroy(glints.gameObject); }
			foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
			{
				if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer || UpgradeParts.IsPart(r) || r.GetComponent<TextMesh>() != null) continue;
				if (ObjectProps.TintRenderer(r, Color.white) == 0) r.SetPropertyBlock(new MaterialPropertyBlock());
			}
		}

		/// <summary>No model of an upgrade is this large (m): a bigger box is one Raft made so the thing is always drawn.</summary>
		public const float BigBox = 30f;

		/// <summary>A few slow glints in the upgrade's colour round its model: something no Raft item has, so an upgrade is
		/// told apart at a glance even where its tint is close to the base item's colours. Once per model.</summary>
		public static void Shine(GameObject root, Color tint)
		{
			if (root == null || root.transform.Find(ShineName) != null) return;
			Bounds b = new Bounds();
			bool any = false;
			foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
			{
				if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
				Bounds rb;
				if (!MeshBounds(r, out rb)) continue;
				// (the stationary anchor's rope: Raft gives it a box of 200 m so it is always drawn; the glints were lost in it)
				if (rb.size.magnitude > BigBox) continue;
				if (!any) { b = rb; any = true; } else b.Encapsulate(rb);
			}
			if (!any || b.size.sqrMagnitude < 1e-6f) return;
			try
			{
				var go = new GameObject(ShineName) { layer = root.layer };
				go.transform.SetParent(root.transform, false);
				go.transform.position = b.center;
				go.transform.rotation = Quaternion.identity;
				Vector3 ls = go.transform.lossyScale;
				ViewLayer.Follow(go, root.transform);
				var ps = go.AddComponent<ParticleSystem>();
				ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
				var main = ps.main;
				main.loop = true;
				main.playOnAwake = true;
				main.simulationSpace = ParticleSystemSimulationSpace.Local;
				main.scalingMode = ParticleSystemScalingMode.Shape;
				main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
				main.startSpeed = 0f;
				// (sized and counted by the model: 2-4 small stars on a lantern hardly showed, 2026-10-14 diagnosis)
				float big = Mathf.Max(b.size.x, b.size.y, b.size.z), star = Mathf.Clamp(big * 0.08f, 0.14f, 0.4f);
				main.startSize = new ParticleSystem.MinMaxCurve(star * 0.6f, star);
				main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI / 4f);
				main.maxParticles = 20;
				main.startColor = Color.Lerp(tint, Color.white, 0.5f);
				var shape = ps.shape;
				shape.shapeType = ParticleSystemShapeType.Box;
				shape.scale = new Vector3(b.size.x / Mathf.Max(1e-4f, Mathf.Abs(ls.x)), b.size.y / Mathf.Max(1e-4f, Mathf.Abs(ls.y)), b.size.z / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));
				var emission = ps.emission;
				emission.rateOverTime = Mathf.Clamp(big * 3f, 3f, 8f);
				var col = ps.colorOverLifetime;
				col.enabled = true;
				var fade = new Gradient();
				fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
					new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
				col.color = fade;
				var grow = ps.sizeOverLifetime;
				grow.enabled = true;
				grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.4f)));
				var pr = go.GetComponent<ParticleSystemRenderer>();
				pr.sharedMaterial = GlintMaterial();
				pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				pr.receiveShadows = false;
				ps.Play();
			}
			catch (Exception e) { Warn("Glints of " + root.name + ": " + e.Message); }
		}

		static Material glintMaterial;

		/// <summary>A four-pointed star that adds light (a soft dot hardly showed by day, 2026-10-14 close pictures).</summary>
		/// <summary>A renderer's world bounds; from its mesh when Raft has it hidden (a worn model of the local player has empty
		/// bounds then: the head lights got no glints).</summary>
		static bool MeshBounds(Renderer r, out Bounds b)
		{
			b = r.bounds;
			if (b.size.sqrMagnitude > 1e-8f) return true;
			SkinnedMeshRenderer sk = r as SkinnedMeshRenderer;
			MeshFilter mf = sk == null ? r.GetComponent<MeshFilter>() : null;
			Bounds local;
			if (sk != null && sk.sharedMesh != null) local = sk.localBounds.size.sqrMagnitude > 1e-8f ? sk.localBounds : sk.sharedMesh.bounds;
			else if (mf != null && mf.sharedMesh != null) local = mf.sharedMesh.bounds;
			else return false;
			Transform t = sk != null && sk.rootBone != null && sk.localBounds.size.sqrMagnitude > 1e-8f ? sk.rootBone : r.transform;
			b = new Bounds(t.TransformPoint(local.center), Vector3.zero);
			for (int i = 0; i < 8; i++)
				b.Encapsulate(t.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
			return b.size.sqrMagnitude > 1e-8f;
		}

		static Material GlintMaterial()
		{
			if (glintMaterial != null) return glintMaterial;
			Shader shader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Mobile/Particles/Additive");
			// (Raft's build may not have them: then the alpha-blended one the atmosphere zones use, with this star)
			if (shader == null) shader = AtmosphereZone.ParticleMaterial().shader;
			Log("Upgrade glints use shader " + shader.name);
			const int S = 64;
			var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "DI_Glint", wrapMode = TextureWrapMode.Clamp };
			var px = new Color32[S * S];
			for (int y = 0; y < S; y++)
				for (int x = 0; x < S; x++)
				{
					float dx = Mathf.Abs(x + 0.5f - S / 2f) / (S / 2f), dy = Mathf.Abs(y + 0.5f - S / 2f) / (S / 2f);
					float d = Mathf.Sqrt(dx * dx + dy * dy);
					float core = Mathf.Pow(Mathf.Clamp01(1f - d * 1.6f), 2f);
					float arms = Mathf.Clamp01(1f - dy * 14f) * Mathf.Clamp01(1f - dx) + Mathf.Clamp01(1f - dx * 14f) * Mathf.Clamp01(1f - dy);
					px[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(core + arms * 0.9f) * 255));
				}
			tex.SetPixels32(px);
			tex.Apply();
			glintMaterial = new Material(shader) { name = "DI_Glint", mainTexture = tex };
			// (Raft's particle shaders tint by a mid grey by default: half as bright)
			if (glintMaterial.HasProperty("_TintColor")) glintMaterial.SetColor("_TintColor", Color.white);
			return glintMaterial;
		}

		#endregion

		/// <summary>Two arrowheads pointing up in the corner of an upgrade's icon, in its bright colour with a dark edge: told
		/// from the base item at a glance in the crafting menu, a chest or the hotbar.</summary>
		static void Badge(Texture2D tex, Color c)
		{
			int w = tex.width, h = tex.height;
			float size = Mathf.Min(w, h) * 0.3f, thick = size * 0.15f, edge = Mathf.Max(1f, size * 0.09f);
			// (the top left corner: Raft writes amounts and draws the wear bar at the bottom)
			Vector2 mid = new Vector2(size * 0.6f, h - size * 0.62f);
			c = Color.Lerp(c, Color.white, 0.25f); c.a = 1f;
			var dark = new Color(0.08f, 0.06f, 0.05f, 1f);
			int x1 = Mathf.Min(w, Mathf.CeilToInt(size * 1.25f)), y0 = Mathf.Max(0, h - Mathf.CeilToInt(size * 1.3f));
			for (int y = y0; y < h; y++)
				for (int x = 0; x < x1; x++)
				{
					float d = float.MaxValue;
					for (int k = 0; k < 2; k++)
					{
						var top = mid + new Vector2(0f, size * (0.42f - 0.42f * k));
						for (int side = -1; side <= 1; side += 2)
						{
							Vector2 a = top, e = new Vector2(size * 0.4f * side, -size * 0.4f), v = new Vector2(x + 0.5f, y + 0.5f) - a;
							d = Mathf.Min(d, (v - e * Mathf.Clamp01(Vector2.Dot(v, e) / e.sqrMagnitude)).magnitude);
						}
					}
					float outer = Mathf.Clamp01(thick + edge - d + 0.5f), inner = Mathf.Clamp01(thick - d + 0.5f);
					if (outer <= 0f) continue;
					Color was = tex.GetPixel(x, y), over = Color.Lerp(dark, c, inner);
					Color px = Color.Lerp(new Color(was.r, was.g, was.b, 1f), over, was.a <= 0.01f ? 1f : outer);
					px.a = Mathf.Max(was.a, outer);
					tex.SetPixel(x, y, px);
				}
		}

		/// <summary>A copy of a (possibly atlased, unreadable) sprite multiplied by tint, with an upgrade's badge.</summary>
		static Sprite TintedSprite(Sprite s, Color tint, string name, Color? badge)
		{
			if (s == null) return null;
			try
			{
				Texture2D src = s.texture;
				Rect r = s.textureRect;
				var mat = new Material(Shader.Find("Sprites/Default")) { color = tint };
				var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
				Graphics.Blit(src, rt, mat);
				RenderTexture previous = RenderTexture.active;
				RenderTexture.active = rt;
				var tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false) { name = name + "_Tinted" };
				tex.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0);
				if (badge.HasValue) Badge(tex, badge.Value);
				tex.Apply(false, true);
				RenderTexture.active = previous;
				RenderTexture.ReleaseTemporary(rt);
				UnityEngine.Object.Destroy(mat);
				return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), s.pixelsPerUnit);
			}
			catch (Exception e) { Warn("Tinting the icon of " + name + " failed: " + e.Message); return null; }
		}
	}

	/// <summary>On every placed or loaded block of an upgrade (its prefab copies carry it): tints it and sets its better
	/// stats in Awake, before Raft's own Start code reads them, then runs the upgrade's Every every 2 s. The upgrade is found
	/// by the block's item, so the component needs no saved fields.</summary>
	/// <summary>On a steel pot or fast juicer: while it cooks, the host adds the extra time to its cook timer
	/// (the recipe asset is shared, so its cook time stays as it is).</summary>
	public class QuickCooking : MonoBehaviour
	{
		static readonly MethodInfo isCooking = AccessTools.Method(typeof(CookingTable), "IsCooking");
		CookingTable table;
		Traverse timer;

		void Awake()
		{
			table = GetComponent<CookingTable>();
			timer = Traverse.Create(table).Field("cookTimer");
		}

		void Update()
		{
			if (table == null || !Raft_Network.IsHost || isCooking == null || !(bool)isCooking.Invoke(table, null)) return;
			timer.SetValue(timer.GetValue<float>() + Time.deltaTime * (ExtraUpgrades.TableSpeedFactor - 1f));
		}
	}

	public class UpgradeBlock : MonoBehaviour
	{
		ExtraUpgrades.Upgrade upgrade;
		bool done;
		float next;

		public ExtraUpgrades.Upgrade Upgrade { get { return upgrade; } }

		void Awake() { Apply(); }

		public void Apply()
		{
			if (done) return;
			Block block = GetComponent<Block>();
			upgrade = block != null && block.buildableItem != null ? ExtraUpgrades.Find(block.buildableItem.UniqueIndex) : null;
			if (upgrade == null) return;
			done = true;
			try
			{
				if (!upgrade.Plain && upgrade.Trophy == null && !UpgradeSculpts.Put(gameObject, upgrade))
				{
					ExtraUpgrades.TintAll(gameObject, upgrade.Tint);
					UpgradeParts.Add(gameObject, upgrade);
					ExtraUpgrades.Shine(gameObject, upgrade.ShineColor);
				}
				if (upgrade.Setup != null) upgrade.Setup(gameObject);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] " + upgrade.Display + ": " + e.Message); }
		}

		void Update()
		{
			if (upgrade == null || upgrade.Every == null || Time.time < next) return;
			next = Time.time + 2f;
			try { upgrade.Every(gameObject); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] " + upgrade.Display + ": " + e.Message); next = Time.time + 30f; }
		}
	}

	/// <summary>Every machine's battery slot (grill, smelter, purifier, juicer, recycler, Receiver, sprinkler, charger) takes
	/// the large battery too. Awake runs before a loaded world puts its batteries back (RGD_Battery), so a saved large
	/// battery finds its slot ready.</summary>
	[HarmonyPatch(typeof(Battery), "Awake")]
	static class UpgradeBatterySlotPatch
	{
		static void Postfix(Battery __instance)
		{
			try { ExtraUpgrades.AddToSlot(__instance); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] A battery slot: " + e.Message); }
		}
	}

	/// <summary>The wide sprinkler waters further than Raft's (ExtraUpgrades.WaterWide).</summary>
	[HarmonyPatch(typeof(Sprinkler), "WaterNearbyPlots")]
	static class UpgradeSprinklerPatch
	{
		static void Postfix(Sprinkler __instance)
		{
			try { ExtraUpgrades.WaterWide(__instance); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] Wide sprinkler: " + e.Message); }
		}
	}

	[HarmonyPatch(typeof(UseItemController), "Awake")]
	static class UpgradeHeldItemsPatch
	{
		static void Prefix(UseItemController __instance)
		{
			try { ExtraUpgrades.AddHeldItems(__instance); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] Hand-held upgrades: " + e.Message); }
		}
	}

	[HarmonyPatch(typeof(PlayerEquipment), "Awake")]
	static class UpgradeEquipmentPatch
	{
		static void Prefix(PlayerEquipment __instance)
		{
			try { ExtraUpgrades.AddEquipment(__instance); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] Worn upgrades: " + e.Message); }
		}
	}

	[HarmonyPatch(typeof(Equipment_Model), "Equip")]
	static class UpgradeWornPatch
	{
		static void Postfix(Equipment_Model __instance)
		{
			try { ExtraUpgrades.WornChanged(__instance, true); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] Putting on: " + e.Message); }
		}
	}

	[HarmonyPatch(typeof(Equipment_Model), "UnEquip")]
	static class UpgradeUnwornPatch
	{
		static void Postfix(Equipment_Model __instance)
		{
			try { ExtraUpgrades.WornChanged(__instance, false); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] Taking off: " + e.Message); }
		}
	}

	/// <summary>A safety net: an upgrade block whose UpgradeBlock didn't come along with the prefab copy gets one when placed.</summary>
	[HarmonyPatch(typeof(Block), "OnFinishedPlacement")]
	static class UpgradeBlockPlacedPatch
	{
		static void Postfix(Block __instance)
		{
			try
			{
				if (__instance == null || __instance.buildableItem == null || ExtraUpgrades.Find(__instance.buildableItem.UniqueIndex) == null) return;
				UpgradeBlock ub = __instance.GetComponent<UpgradeBlock>() ?? __instance.gameObject.AddComponent<UpgradeBlock>();
				ub.Apply();
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] A placed block: " + e.Message); }
		}
	}

	/// <summary>
	/// Where a block may stand: each surface (BlockQuad) has a quad type that lists the items it takes
	/// (SO_BlockQuadType.acceptableBlockTypes - floor, foundation, wall, table top...). Raft's own lists know only Raft's
	/// items, so a crafted upgrade (the upgrade research table, fast juicer, blast furnace and every other buildable one)
	/// fitted no surface at all and could not be placed (player report 2026-11-09; the tests placed them with
	/// CreateBlockCheat, which skips this check). A surface takes an upgrade wherever it takes the upgrade's base item.
	/// </summary>
	[HarmonyPatch(typeof(SO_BlockQuadType), "AcceptsBlock")]
	static class UpgradeQuadAcceptsPatch
	{
		static void Postfix(SO_BlockQuadType __instance, Item_Base __0, ref bool __result)
		{
			if (__result) return;
			try
			{
				ExtraUpgrades.Upgrade u = ExtraUpgrades.FindMade(__0);
				if (u == null) ExtraUpgrades.NoteUnknown(__0);
				if (u != null && u.Base != null && u.Base != __0) __result = __instance.AcceptsBlock(u.Base);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] Surface check: " + e.Message); }
		}
	}

	/// <summary>Which blocks a placed block may overlap (SO_BlockCollisionMask.blockTypesToIgnore, by item): like the
	/// surfaces above, Raft's lists know only Raft's items. An upgrade counts as its base item there.</summary>
	[HarmonyPatch(typeof(SO_BlockCollisionMask), "IgnoresBlock")]
	static class UpgradeCollisionIgnorePatch
	{
		static void Postfix(SO_BlockCollisionMask __instance, Item_Base __0, ref bool __result)
		{
			if (__result) return;
			try
			{
				ExtraUpgrades.Upgrade u = ExtraUpgrades.FindMade(__0);
				if (u != null && u.Base != null && u.Base != __0) __result = __instance.IgnoresBlock(u.Base);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] Overlap check: " + e.Message); }
		}
	}

	/// <summary>Raft hands back what a removed block holds (a storage's items, a grill's food) by the block's item index
	/// (RemovePlaceables.ReturnItemsFromBlock switches on it): for an upgrade's block it sees the base item's index there.</summary>
	[HarmonyPatch(typeof(RemovePlaceables), "ReturnItemsFromBlock")]
	static class UpgradeReturnItemsPatch
	{
		static void Prefix(Block block, out Item_Base __state)
		{
			__state = null;
			try
			{
				if (block == null || block.buildableItem == null) return;
				ExtraUpgrades.Upgrade u = ExtraUpgrades.Find(block.buildableItem.UniqueIndex);
				if (u == null || u.Base == null) return;
				// Only on Raft's "hand back what it holds" path (itemToReturnOnDestroy set): with it null Raft refunds half the
				// block's recipe instead, and that must be the upgrade's own cost, not the base item's (audit 11-09: picking up
				// an upgraded block refunded only the base recipe)
				if (block.itemToReturnOnDestroy == null) return;
				__state = block.buildableItem;
				block.buildableItem = u.Base;
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] A removed block: " + e.Message); }
		}

		// (a Finalizer, not a Postfix: the upgrade's item goes back also when Raft's method throws - the block was
		// otherwise left, and saved, as its base item)
		static Exception Finalizer(Exception __exception, Block block, Item_Base __state)
		{
			if (__state != null && block != null) block.buildableItem = __state;
			return __exception;
		}
	}

	/// <summary>The crafting menu's recipe list: Raft makes it as wide as a row's whole recipe list, hidden recipes too - an
	/// upgrade not learned yet shares its base item's row, and the Weapons list grew over the inventory with two recipes
	/// shown (2026-10-10). Sized by the recipes shown instead. And a new category closes the recipe box of the last one
	/// (Raft left the stone axe open over Food/Water); opening the menu again on the same category keeps it.</summary>
	[HarmonyPatch(typeof(CraftingMenu), "SelectCraftingCategory")]
	static class CraftingListWidthPatch
	{
		static void Prefix(CraftingMenu __instance, out object __state)
		{
			__state = null;
			try { __state = Traverse.Create(__instance).Field("selectedCategory").GetValue(); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Crafting menu sizes: " + e.Message); }
		}

		static void Postfix(CraftingMenu __instance, CraftingCategory category, object __state)
		{
			try
			{
				var all = Traverse.Create(__instance).Field("allRecipes").GetValue() as System.Collections.IDictionary;
				var rows = all != null ? all[category] as System.Collections.IEnumerable : null;
				if (rows != null && __instance.recipeMenuItemParent != null)
				{
					int cols = 1;
					foreach (object row in rows)
					{
						var recipes = Traverse.Create(row).Field("recipes").GetValue<List<Item_Base>>();
						if (recipes != null) cols = Mathf.Max(cols, recipes.Count(i => i != null && i.settings_recipe != null && i.settings_recipe.CanCraft));
					}
					float x = 315f + (cols > 3 ? 55f * (cols - 3) : 0f); // (Raft's own sizes)
					Vector2 size = __instance.recipeMenuItemParent.sizeDelta;
					if (x < size.x)
					{
						__instance.recipeMenuItemParent.sizeDelta = new Vector2(x, size.y);
						if (__instance.scrollViewRect != null) __instance.scrollViewRect.sizeDelta = new Vector2(x, __instance.scrollViewRect.sizeDelta.y);
					}
				}
				if (__state != null && !Equals(__state, category) && __instance.selectedRecipeBox != null && __instance.selectedRecipeBox.selectedRecipeItem != null)
					__instance.selectedRecipeBox.DisplayRecipe(null);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Crafting menu sizes: " + e.Message); }
		}
	}
}
