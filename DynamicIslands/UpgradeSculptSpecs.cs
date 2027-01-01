using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Which upgrades have a whole model of their own instead of Raft's, and which piece of it stands for which piece of Raft's
	/// (also compiled into tools/monsters, "sculpt upgrade", which makes the models and their icons: monsters/Up*.mon).
	/// Raft's own objects stay: only what they show is changed (UpgradeSculpts), so doors, lids, wheels, slots, colliders and
	/// Raft's colours while placing work as before.
	/// A line: "Model[+]: node=joint[+joint][@x,y,z[/rx,ry,rz[/size]]][&joint...]; ...; -node; view x,y,z"
	///   node: an object of Raft's block or hand model, "." its root, "name#1" the second of that name; joint: the piece of ours
	///   shown there, sculpted where it belongs in the whole model, or moved by @ (more of them, moved otherwise, after &); "node~": a model Raft bends, ours follows the
	///   same bones (our joints carry their names) and is sculpted where Raft's mesh has it, "node~^" where it stands when still; "-node": not shown at all; view: where the icon is seen from.
	///   "Model+" has a see-through second model (ModelClear) with the same joints: glass.
	/// The key is the item's name, or "name@Raft's model" where Raft has several (floor, wall, ceiling).
	/// </summary>
	public static class UpgradeSculptSpecs
	{
		public sealed class Piece
		{
			/// <summary>Raft's object, and which of those with this name.</summary>
			public string Node; public int Nth; public bool Bent, Posed; public Group[] Groups = new Group[0];
		}

		/// <summary>What of ours is shown there, and how far it is moved, turned (degrees) and scaled from where it was sculpted.</summary>
		public sealed class Group { public string[] Joints; public float[] At = { 0f, 0f, 0f }, Turn = { 0f, 0f, 0f }; public float Size = 1f; }

		public sealed class Spec
		{
			public string Key, Model; public bool Clear; public Piece[] Pieces; public string[] Hide; public float[] View;
		}

		public static readonly Dictionary<string, string> All = new Dictionary<string, string>
		{
			// Home and storage
			{ "DI_ReinforcedStorage", "UpReinforcedStorage: StorageBigger=body; DoorL=doorL; DoorR=doorR" },
			{ "DI_ReinforcedChest@Placeable_Storage_Small_Floor", "UpReinforcedChest: Model_Bottom=body; Model_Top=lid" },
			{ "DI_ReinforcedChest@Placeable_Storage_Small_Wall", "UpReinforcedChest: Model_Bottom=body@0,0,.43&shelf@-3,0,0; Model_Top=lid@0,0,.43" },
			{ "DI_ReinforcedBox@Placeable_Storage_Medium_Floor", "UpReinforcedBox: Model_Bottom=body; Model_Top=lid" },
			{ "DI_ReinforcedBox@Placeable_Storage_Medium_Wall", "UpReinforcedBox: Model_Bottom=body@0,-.23,.28&shelf@-3,0,0; Model_Top=lid@0,-.23,.28" },
			{ "DI_DeepCupboard", "UpDeepCupboard: Model=body; Box1=drawer@.88,0,0; Box2=drawer; Box3=drawer@-.88,0,0" },
			{ "DI_BigFridge", "UpBigFridge: FridgeBase=body; Fridge_doorTop=top; Fridge_doorBot=bottom; view .5,.3,-1" },
			{ "DI_LargeFuelTank", "UpLargeFuelTank: Model=body" },
			{ "DI_LargeWaterTank", "UpLargeWaterTank: WaterTank=body" },
			{ "DI_BrightLamp@Placeable_Lantern_Basic_Floor", "UpBrightLamp: Model=floor" },
			{ "DI_BrightLamp@Placeable_Lantern_Basic_Ceiling", "UpBrightLamp: Model=ceiling" },
			{ "DI_BrightLamp@Placeable_Lantern_Basic_Wall", "UpBrightLamp: Model=wall" },
			{ "DI_BrightLantern@Placeable_Lantern_Metal_Floor", "UpBrightLantern: Deco_MetalLantern_DPS_Floor=lantern" },
			{ "DI_BrightLantern@Placeable_Lantern_Metal_Ceiling", "UpBrightLantern: Deco_MetalLantern_DPS_Ceiling=ceiling@-3,0,0; Deco_Lantern_DPS_Ceiling=lantern+chain@0,-.575,0" },
			{ "DI_BrightLantern@Placeable_Lantern_Metal_Wall", "UpBrightLantern: Deco_MetalLantern_DPS_Wall=wall@-3,0,0; Deco_Lantern_DPS_Wall=lantern+chain@0,-.350,.23" },
			{ "DI_RoaringFireplace", "UpRoaringFireplace: Deco_Fireplace=body" },
			{ "DI_BlazingFireBasket", "UpBlazingFireBasket: Deco_FireBasket=body" },
			{ "DI_ComfyBed", "UpComfyBed: TwinBed=frame; TwinBed_sheet01=sheet; TwinBed_sheet02=sheet2@-4,0,0; view .8,.5,.9" },
			{ "DI_CosyBed@Placeable_Bed_Basic_Floor", "UpCosyBed: .=bed; view .9,.6,.8" },
			{ "DI_CosyBed@Placeable_Bed_Basic_Wall", "UpCosyBed: model=bed@0,-.16,-.66/0,90,0&wall@-5,0,0; view .6,.5,-1" },
			{ "DI_ComfyHammock@Placeable_Bed_Hammock_Floor", "UpComfyHammock: Model=cloth+stand" },
			{ "DI_ComfyHammock@Placeable_Bed_Hammock_Ceiling", "UpComfyHammock: Model=cloth@0,-2.3,0&ropes@0,0,-4" },
			{ "DI_IronScarecrow", "UpIronScarecrow: model=body; model_Scarecrow_Head=head; model_Scarecrow_LeftArm=armL; model_Scarecrow_RightArm=armR; view -1,.25,.45" },
			{ "DI_SturdyScarecrow", "UpSturdyScarecrow: model=body; view -1,.25,.45" },
			{ "DI_BusyBeehive", "UpBusyBeehive: Beehive=hive" },
			{ "DI_GreenhousePlot", "UpGreenhouse+: tree_cropplot=large; view .5,.18,1" },
			{ "DI_GreenhouseBed", "UpGreenhouseBox+: _model=bed@-5,0,0" },
			{ "DI_GreenhouseBox@Placeable_Cropplot_Small_Floor", "UpGreenhouseBox+: _model=box@-8,0,0" },
			{ "DI_GreenhouseBox@Placeable_Cropplot_Small_Wall", "UpGreenhouseBox+: _model=wallbox@-11,0,0; view -.55,.4,-1" },
			{ "DI_GreenhouseBox@Placeable_Cropplot_Small_Ceiling", "UpGreenhouseBox: _model=basket@-14,0,0" },
			{ "DI_AdvancedGreenhouse", "UpAdvancedGreenhouse: tree_cropplot=large; view .5,.18,1" },
			{ "DI_AdvancedGreenhouseBed", "UpAdvancedGreenhouseBox: _model=bed@-5,0,0" },
			{ "DI_AdvancedGreenhouseBox@Placeable_Cropplot_Small_Floor_Tier3", "UpAdvancedGreenhouseBox: _model=box@-8,0,0" },
			{ "DI_AdvancedGreenhouseBox@Placeable_Cropplot_Small_Wall_Tier3", "UpAdvancedGreenhouseBox: _model=wallbox@-11,0,0; view -.55,.4,-1" },
			{ "DI_EvergreenGrass", "UpEvergreenGrass: GrassPlotModel=body" },
			{ "DI_WideSprinkler", "UpWideSprinkler: Sprinkler=body; view .7,.35,1" },
			{ "DI_LongNet", "UpLongNet: _model=body; view .9,.35,.7" },
			{ "DI_WideNet", "UpWideNet: _model=body; view .9,.35,.7" },
			{ "DI_SpringAnchor", "UpSpringAnchor: model (anchor stand)=stand; model (anchor stand handle)=wheel; model (anchor)=anchor; view .8,.35,1" },
			{ "DI_WinchAnchor", "UpWinchAnchor: model (anchor stand)=stand; model (anchor stand handle)=crank; model (anchor)=anchor; view .8,.3,1" },
			{ "DI_StormSail", "UpStormSail: Sail_Base=base; Sail_Sail~=Root+BottomSail+MiddleSail; view .5,.15,1" },
			{ "DI_QuickGrill@Placeable_CookingStand_Food_One_Floor", "UpQuickGrill: model=floor" },
			{ "DI_QuickGrill@Placeable_CookingStand_Food_One_Wall", "UpQuickGrill: model=wall@-3,0,0; view -.55,.3,-1" },
			{ "DI_InductionGrill", "UpInductionGrill: ElectricGrill=body" },
			{ "DI_TitaniumGrill", "UpTitaniumGrill: Bottom=bottom; Shaft=shaft; Top=lid; view -.8,.45,-.8" },
			{ "DI_BlastFurnace", "UpBlastFurnace: model=body" },
			{ "DI_ArcFurnace", "UpArcFurnace: Smelter2=body; Hatch=hatch; Hatch#1=hatch@1.306,0,0; Hatch#2=hatch@.653,0,0" },
			{ "DI_SteelPot", "UpSteelPot: CookingPot_Bench=bench; CookingPot_Lid=lid; view -1,.45,.6" },
			{ "DI_FastJuicer", "UpFastJuicer: Juicer_Bench=bench; Juicer_Container=container; Juicer_Motor=motor; Juicer_Propeller=prop; view -1,.4,.7" },
			{ "DI_FastRecycler", "UpFastRecycler: Recycler=body; Recycler_CogWheels=gears; Recycler_Flap=flap; Recycler_Smasher=press; view -1,.45,.7" },
			{ "DI_RapidCharger", "UpRapidCharger: BatteryCharger~=Root+Cylinder1+Cylinder2+ExhaustPipes+Wheel1+Wheel2+Arm; view -.9,.45,-1" },
			{ "DI_FastRefiner", "UpFastRefiner: BiofuelExtractor=body; view -.6,.5,1" },
			{ "DI_IndustrialRefiner", "UpIndustrialRefiner: BiofuelExtractor2=body; BiofuelExtractor2_Hose=hose; BiofuelExtractor2_Latch=door; BiofuelExtractor2Socket=socket; view .35,.4,1" },
			{ "DI_QuickPurifier", "UpQuickPurifier: Purifier1.001=body; view 1,.45,-.7" },
			{ "DI_RapidPurifier", "UpRapidPurifier: model_wood=body; view .7,.55,1" },
			{ "DI_TwinPumpPurifier", "UpTwinPumpPurifier: ElectricPurifier~=Root+Tube1+Tube2+Tube3+Tube4+Tube5+Vaccum+Hose1+Hose2+Hose3+Hose4+TubeEnd; view -.3,.35,1" },
			{ "DI_TurboEngine", "UpTurboEngine: Engine~=Bone+Barrel+Exhaust1+Exhaust2+Exhaust3; EngineLeverOnOff=onoff; EngineLeverDirection=direction; EngineWheel=wheel; view 1,.35,.75" },
			{ "DI_LargeWindTurbine", "UpLargeWindTurbine: Windmill=tower; WindMill_Top=top; WindMill_Blades=blades; view .6,.12,1" },
			{ "DI_UpgradeResearchTable", "UpUpgradeResearchTable: Table=table; view -1,.45,.6" },
			// what is held in the hand
			{ "DI_WeightedHook", "UpWeightedHook: Model (1)=tool; view 1,.1,-.25" },
			{ "DI_MagnetHook", "UpMagnetHook: Model=tool; view 1,.1,-.25" },
			{ "DI_QuickHook", "UpQuickHook: Model=tool; view 1,.1,-.25" },
			{ "DI_SturdyRod", "UpSturdyRod: Cylinder.019~=Bone+Bone.001+Bone.005+Bone.004+Bone.003+Bone.002; view 1,.1,-.5" },
			{ "DI_TitaniumRod", "UpTitaniumRod: Cylinder.039~=Bone+Bone.001+Bone.005+Bone.004+Bone.003+Bone.002; view 1,.1,-.5" },
			{ "DI_HardenedSpear", "UpHardenedSpear: .=tool; view -.3,.1,1" },
			{ "DI_TitaniumSpear", "UpTitaniumSpear: .=tool; view -.3,.1,1" },
			{ "DI_SharpAxe", "UpSharpAxe: .=tool; view .15,.15,1" },
			{ "DI_FlintAxe", "UpFlintAxe: .=tool; view -1,.15,.15" },
			{ "DI_LumberAxe", "UpLumberAxe: .=tool; view -1,.15,.15" },
			{ "DI_MasterHammer", "UpMasterHammer: .=tool; view -1,.25,.5" },
			{ "DI_TitaniumGreatsword", "UpTitaniumGreatsword: .=tool; view -1,.1,.15" },
			{ "DI_TitaniumMachete", "UpTitaniumMachete: .=tool; view -1,.1,.15" },
			{ "DI_LongPaddle", "UpLongPaddle: .=tool; view .15,.1,1" },
			{ "DI_LongShovel", "UpLongShovel: model=tool; view 1,.8,.2" },
			{ "DI_SharpShears", "UpSharpShears: Model~=TopBlade+Root+BottomBlade; view .15,1,-.2" },
			{ "DI_Longbow", "UpLongbow: bow model~^=Root+BowTop1+BowTop2+Stringtop+BowBottom1+BowBottom2+StringBottom+StringMiddle; view 1,.1,.35" },
			{ "DI_RapidNetLauncher", "UpRapidNetLauncher: Model_NetGun~=Root+Trigger; view .8,.35,.8" },
			{ "DI_LongSweepNet", "UpLongSweepNet: SweepNet_Net=net; SweepNet_Pole=pole; view .8,.15,1" },
			{ "DI_Telescope", "UpTelescope: .=tool; view .8,.45,.8" },
			{ "DI_MarineBinoculars", "UpMarineBinoculars: .=tool; view .6,.6,1" },
			{ "DI_DeepDetector", "UpDeepDetector: .=tool; view .7,.5,-1" },
			// what is worn, and the battery
			{ "DI_SwiftFlippers", "UpSwiftFlippers: .~=DEF-foot_L+DEF-toe_L+DEF-foot_R+DEF-toe_R; view .3,1,.8" },
			{ "DI_LargeAirTank", "UpLargeAirTank: .~=DEF-head; view -.4,.35,1" },
			{ "DI_BrightHeadLight", "UpBrightHeadLight: .=tool; view -.5,-.75,.8" },
			{ "DI_Floodlight", "UpFloodlight: .=tool; view .6,.35,1" },
			{ "DI_LargeBattery", "UpLargeBattery: .=tool; view -.8,.5,-1" },
			// (Raft's leather lies on its back: turned)
			{ "DI_StuddedHelmet", "UpStuddedHelmet: .~=DEF-head@0,0,0/90,0,0; view -.7,.35,1" },
			{ "DI_StuddedArmor", "UpStuddedArmor: .~=DEF-upper_arm_01_L+DEF-upper_arm_02_L+DEF-forearm_01_L+DEF-forearm_02_L+DEF-upper_arm_01_R+DEF-upper_arm_02_R+DEF-forearm_01_R+DEF-forearm_02_R@0,0,0/90,0,0; view -.5,.25,1" },
			{ "DI_StuddedGreaves", "UpStuddedGreaves: .~=DEF-thigh_02_L+DEF-shin_01_L+DEF-shin_02_L+DEF-foot_L+DEF-toe_L+DEF-thigh_02_R+DEF-shin_01_R+DEF-shin_02_R+DEF-foot_R+DEF-toe_R@0,0,0/90,0,0; view -.7,.3,1" },
			// deep-sea tools (rare ores)
			{ "DI_StarIronHook", "OreStarHook: Model=tool; view 1,.1,-.25" },
			{ "DI_StarIronAxe", "OreStarAxe: .=tool; view -1,.15,.15" },
			{ "DI_ObsidianMachete", "OreGlassMachete: .=tool; view -1,.1,.15" },
			{ "DI_PearlFlippers", "OrePearlFlippers: .~=DEF-foot_L+DEF-toe_L+DEF-foot_R+DEF-toe_R; view .3,1,.8" },
			{ "DI_PearlAirTank", "OrePearlTank: .~=DEF-head; view -.4,.35,1" },
			// the big sea monsters' own (DeepGear)
			{ "DI_HammerFlippers", "DeepHammerFins: .~=DEF-foot_L+DEF-toe_L+DEF-foot_R+DEF-toe_R; view .3,1,.8" },
			{ "DI_WhorlFlippers", "DeepWhorlFins: .~=DEF-foot_L+DEF-toe_L+DEF-foot_R+DEF-toe_R; view .3,1,.8" },
			{ "DI_SawFlippers", "DeepSawFins: .~=DEF-foot_L+DEF-toe_L+DEF-foot_R+DEF-toe_R; view .3,1,.8" },
			{ "DI_PaddleFlippers", "DeepPaddleFins: .~=DEF-foot_L+DEF-toe_L+DEF-foot_R+DEF-toe_R; view .3,1,.8" },
			{ "DI_NautilusFlippers", "DeepNautilusFins: .~=DEF-foot_L+DEF-toe_L+DEF-foot_R+DEF-toe_R; view .3,1,.8" },
			{ "DI_SquidTank", "DeepSquidTank: .~=DEF-head; view -.4,.35,1" },
			{ "DI_ThunderTank", "DeepThunderTank: .~=DEF-head; view -.4,.35,1" },
			{ "DI_MosaTank", "DeepMosaTank: .~=DEF-head; view -.4,.35,1" },
			{ "DI_CrabTank", "DeepCrabTank: .~=DEF-head; view -.4,.35,1" },
			{ "DI_PlateTank", "DeepPlateTank: .~=DEF-head; view -.4,.35,1" },
			{ "DI_MoonHeadLight", "OreMoonHeadLight: .=tool; view -.5,-.75,.8" },
			{ "DI_MoonShovel", "OreMoonShovel: model=tool; view 1,.8,.2" },
			{ "DI_EmeraldRod", "OreEmeraldRod: Cylinder.039~=Bone+Bone.001+Bone.005+Bone.004+Bone.003+Bone.002; view 1,.1,-.5" },
			{ "DI_EmeraldDetector", "OreEmeraldDetector: .=tool; view .7,.5,-1" },
			{ "DI_AmberShears", "OreAmberShears: Model~=TopBlade+Root+BottomBlade; view .15,1,-.2" },
			{ "DI_AmberNetLauncher", "OreAmberNetLauncher: Model_NetGun~=Root+Trigger; view .8,.35,.8" },
			// older things (monster gear, quest rewards)
			{ "DI_ShellHelmet", "GearShellHelmet: .~=DEF-head@0,0,0/90,0,0; view -.7,.35,1" },
			{ "DI_ShellArmor", "GearShellArmor: .~=DEF-upper_arm_01_L+DEF-upper_arm_02_L+DEF-forearm_01_L+DEF-forearm_02_L+DEF-upper_arm_01_R+DEF-upper_arm_02_R+DEF-forearm_01_R+DEF-forearm_02_R+DEF-chest+DEF-spine@0,0,0/90,0,0; view -.5,.25,1" },
			{ "DI_ShellGreaves", "GearShellGreaves: .~=DEF-thigh_02_L+DEF-shin_01_L+DEF-shin_02_L+DEF-foot_L+DEF-toe_L+DEF-thigh_02_R+DEF-shin_01_R+DEF-shin_02_R+DEF-foot_R+DEF-toe_R@0,0,0/90,0,0; view -.7,.3,1" },
			{ "DI_RunnerBoots", "GearRunnerBoots: .~=DEF-shin_01_L+DEF-shin_02_L+DEF-foot_L+DEF-toe_L+DEF-shin_01_R+DEF-shin_02_R+DEF-foot_R+DEF-toe_R@0,0,0/90,0,0; view -1,.28,.45" },
			{ "DI_SpringBoots", "GearSpringBoots: .~=DEF-shin_01_L+DEF-shin_02_L+DEF-foot_L+DEF-toe_L+DEF-shin_01_R+DEF-shin_02_R+DEF-foot_R+DEF-toe_R@0,0,0/90,0,0; view -1,.2,.35" },
			{ "DI_SerpentSuit", "GearSerpentSuit: .~=DEF-upper_arm_01_L+DEF-upper_arm_02_L+DEF-forearm_01_L+DEF-forearm_02_L+DEF-upper_arm_01_R+DEF-upper_arm_02_R+DEF-forearm_01_R+DEF-forearm_02_R+DEF-chest+DEF-spine@0,0,0/90,0,0; view -.95,.22,.60" },
			{ "DI_EelLamp", "GearEelLamp: .=tool; view -.5,-.75,.8" },
			{ "DI_BillSword", "GearBillSword: .=tool; view -1,.1,.15" },
			{ "DI_HatAdmiral", "CosAdmiralHat: .=tool@0.0031,-1.7097,-0.0542/1.55,0,0/1.0154; view -.5,.25,1" },
			{ "DI_PirateHat", "ShopPirateHat: .=tool@0.0019,-1.9149,-0.2427/7.70,0,0/1.1592; view .5,.3,1" },
			{ "DI_HatCorsair", "CosCorsairHat: .=tool@0.0019,-1.9149,-0.2427/7.70,0,0/1.1592; view .5,.3,1" },
			{ "DI_HatExplorer", "CosExplorerHat: .=tool@-0.0012,-1.7976,-0.2872/9.60,0,0/1.0900; view -.6,.3,1" },
			{ "DI_HatChieftain", "CosChieftainMask: .=tool@0,-1.5654,-.0813/-1.45,0,0/.9705; view -.45,.12,1" },
			{ "DI_TrophyGoldenShark@Placeable_SharkTrophyCopy", "CosGoldenSharkWall: model=Base; view -.7,.25,1" },
			{ "DI_TrophyGoldenShark", "CosGoldenShark: RhinoSharkTrophy_DPS_Floor~=Base; view -.9,.25,.8" },
			{ "DI_TrophyGoldenShark@Placeable_RhinoSharkTrophy_Wall", "CosGoldenSharkWall: RhinoSharkTrophy_DPS_Wall~=Base; view -.9,.25,.8" },
			{ "DI_TrophySilverRhino@Placeable_RhinoSharkTrophy_Floor", "CosSilverRhino: RhinoSharkTrophy_DPS_Floor~=Base; view -.9,.3,.7" },
			{ "DI_TrophySilverRhino", "CosSilverRhinoWall: RhinoSharkTrophy_DPS_Wall~=Base; view -.7,.3,1" },
			{ "DI_TrophySilverRhino@Placeable_RhinoSharkTrophy_Ceiling", "CosSilverRhinoHung: RhinoSharkTrophy_DPS_Ceiling~=Base; view -.9,.2,.8" },
			{ "DI_TrophyJadeTiki", "CosJadeTiki: TikiPoleCombined=tool; view -.6,.2,1" },
		};

		static readonly Dictionary<string, Spec> read = new Dictionary<string, Spec>();

		/// <summary>The model of an upgrade on one of Raft's models, or null: it has none of its own.</summary>
		public static Spec Of(string upgrade, string model)
		{
			string key = upgrade + "@" + model; if (!All.ContainsKey(key)) key = upgrade; string s; if (!All.TryGetValue(key, out s)) return null;
			Spec r; if (!read.TryGetValue(key, out r)) read[key] = r = Read(key, s); return r;
		}

		static float[] Nums(string s) { return s.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray(); }

		/// <summary>An upgrade's own icon (some upgrades share a model, never the icon): its file is this + "_i.png".</summary>
		public static string Icon(string upgrade) { return "Up" + (upgrade.StartsWith("DI_", StringComparison.Ordinal) ? upgrade.Substring(3) : upgrade); }

		public static Spec Read(string key, string s)
		{
			int c = s.IndexOf(':'); var r = new Spec { Key = key, Model = s.Substring(0, c).Trim() }; if (r.Model.EndsWith("+", StringComparison.Ordinal)) { r.Clear = true; r.Model = r.Model.TrimEnd('+'); }
			var pieces = new List<Piece>(); var hide = new List<string>();
			foreach (string part in s.Substring(c + 1).Split(';').Select(x => x.Trim()).Where(x => x.Length > 0))
			{
				if (part[0] == '-') { hide.Add(part.Substring(1)); continue; }
				if (part.StartsWith("view ", StringComparison.Ordinal)) { r.View = Nums(part.Substring(5)); continue; }
				string[] w = part.Split('='); var p = new Piece { Node = w[0].Trim() };
				if (p.Node.EndsWith("~^", StringComparison.Ordinal)) { p.Posed = true; p.Node = p.Node.TrimEnd('^'); }
				if (p.Node.EndsWith("~", StringComparison.Ordinal)) { p.Bent = true; p.Node = p.Node.TrimEnd('~'); }
				int n = p.Node.LastIndexOf('#'); if (n > 0) { p.Nth = int.Parse(p.Node.Substring(n + 1)); p.Node = p.Node.Substring(0, n); }
				if (w.Length > 1) p.Groups = w[1].Split('&').Select(k =>
				{
					string[] a = k.Split('@'); var g = new Group { Joints = a[0].Split('+').Select(x => x.Trim()).ToArray() };
					if (a.Length > 1) { string[] b = a[1].Split('/'); g.At = Nums(b[0]); if (b.Length > 1) g.Turn = Nums(b[1]); if (b.Length > 2) g.Size = Nums(b[2])[0]; }
					return g;
				}).ToArray();
				pieces.Add(p);
			}
			r.Pieces = pieces.ToArray(); r.Hide = hide.ToArray(); return r;
		}
	}
}
