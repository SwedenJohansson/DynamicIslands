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
	///   same bones (our joints carry their names); "-node": not shown at all; view: where the icon is seen from.
	///   "Model+" has a see-through second model (ModelClear) with the same joints: glass.
	/// The key is the item's name, or "name@Raft's model" where Raft has several (floor, wall, ceiling).
	/// </summary>
	public static class UpgradeSculptSpecs
	{
		public sealed class Piece
		{
			/// <summary>Raft's object, and which of those with this name.</summary>
			public string Node; public int Nth; public bool Bent; public Group[] Groups = new Group[0];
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
