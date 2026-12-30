using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>What an animal of the raft eats, and from where.</summary>
	[Flags]
	public enum PetDiet
	{
		/// <summary>Raft's grass plots, as goats, llamas and cluckers do.</summary>
		Grass = 1,
		/// <summary>The meat tray: meat and fish, raw and cooked.</summary>
		Meat = 2,
		/// <summary>The greens tray: vegetables, fruit and mushrooms.</summary>
		Greens = 4,
	}

	/// <summary>Where an animal of the raft likes to sleep (user 2026-12-29).</summary>
	public enum PetBedKind { Cushion, Straw, Perch }

	/// <summary>One of the mod's own animals for the raft (user 2026-12-27): caught or let out of a basket, fed, bred.</summary>
	public sealed class PetKind
	{
		public string Name, Label, Hint; public byte Index; public PetDiet Eats;
		public string Plural { get { return Label.ToLowerInvariant() + "s"; } }
		/// <summary>Its model is in the mod; one that isn't made yet is nowhere in the game.</summary>
		public bool Made { get { return Index < PetKinds.Ready; } }
		public float Length, Height;
		/// <summary>From between its feet to its mouth when its head is down.</summary>
		public float Nose;
		/// <summary>The room it needs round itself on the floor.</summary>
		public float Radius;
		public float Walk, Run, Turn = 260f;
		/// <summary>Hops or swims rather than walks: how its young differ and where it goes is the same for all.</summary>
		public float YoungDays = 2f;
		/// <summary>What its body gives.</summary>
		public KeyValuePair<string, int>[] Leaves;
		/// <summary>What it lays down while it is fed: one of these (as likely as its number says), every so many days.</summary>
		public KeyValuePair<string, int>[] Gives = new KeyValuePair<string, int>[0]; public float GivesDays;
		/// <summary>Raft's sounds: idle, eat, hurt, die, step, each "event|volume|pitch".</summary>
		public Dictionary<string, string> Sounds = new Dictionary<string, string>();
		public PetBedKind Bed { get { return Name == "Parrot" ? PetBedKind.Perch : Name == "Rabbit" || Name == "Duck" || Name == "Piglet" ? PetBedKind.Straw : PetBedKind.Cushion; } }
		public string BasketName { get { return "DI_Basket" + Name; } }
		public Upgrade Basket { get { return PetItems.Items.FirstOrDefault(u => u.Name == BasketName); } }
	}

	/// <summary>
	/// The ten animals (the plan with the user's words: _ProjectDocs/plans/PLAN_PETS.md). Raft's own clucker carries each unseen: catching with the
	/// net launcher, carrying, its name, saving and the way to other players are all Raft's. Our own: how it looks, where it walks, what it eats, that it
	/// dies without food, its young, what it gives.
	/// </summary>
	public static class PetKinds
	{
		/// <summary>So many of them, from the first, are finished.</summary>
		public const int Ready = 10;
		public const string Prefix = "Creature_";
		public const AI_NetworkBehaviourType Carrier = AI_NetworkBehaviourType.Chicken;

		#region The numbers (days are Raft's days)
		/// <summary>From a full meal to hungry; from hungry to dead.</summary>
		public const float HungryAfter = 1f, DiesAfter = 1f;
		/// <summary>So long before its death everybody is told once more.</summary>
		public const float LastWarning = 0.3f;
		/// <summary>A young one grows up in a day, and starts at half its size.</summary>
		public const float GrowsIn = 1f, YoungSize = 0.5f;
		/// <summary>No young are born past so many of a kind, or so many in all, on a raft (catching more is allowed).</summary>
		public const int MostOfAKind = 8, MostInAll = 30;
		/// <summary>So many of what a kind lays down lie on the raft at one time; then it waits.</summary>
		public const int MostGifts = 3;
		/// <summary>Any weapon kills with so many hits.</summary>
		public const int Hits = 3;
		/// <summary>A tray holds so many portions; a piece of food is one, and so is a meal.</summary>
		public const int TrayHolds = 10;
		/// <summary>One that has slept in a bed of its own: a day long it stays fed longer, brings things and grows so many times as fast, and does its owner so much more good.</summary>
		public const float RestedGain = 1.25f;
		public const float Health = 30f;
		#endregion

		static KeyValuePair<string, int> L(string item, int n) { return new KeyValuePair<string, int>(item, n); }

		public static readonly PetKind[] All =
		{
			new PetKind { Index = 0, Name = "Dog", Label = "Dog", Eats = PetDiet.Meat, Length = 0.88f, Height = 0.69f, Nose = 0.41f, Radius = 0.22f, Walk = 1.0f, Run = 3.2f, Leaves = new[] { L("Leather", 1) },
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats from the meat tray, rests you when you are near and barks at raiders" },
			new PetKind { Index = 1, Name = "Cat", Label = "Cat", Eats = PetDiet.Meat, Length = 0.55f, Height = 0.46f, Nose = 0.24f, Radius = 0.15f, Walk = 0.7f, Run = 3f, Leaves = new[] { L("Leather", 1) }, Gives = new[] { L("Raw_Herring", 1), L("Raw_Pomfret", 1) }, GivesDays = 1.5f,
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats from the meat tray and keeps birds off the crops near it" },
			new PetKind { Index = 2, Name = "Rabbit", Label = "Rabbit", Eats = PetDiet.Grass, Length = 0.34f, Height = 0.31f, Nose = 0.165f, Radius = 0.13f, Walk = 0.7f, Run = 2.6f, YoungDays = 1f, Leaves = new[] { L("Raw_GenericMeat", 2), L("Leather", 1) },
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats grass from grass plots, and two soon become more" },
			new PetKind { Index = 3, Name = "Duck", Label = "Duck", Eats = PetDiet.Grass, Length = 0.48f, Height = 0.36f, Nose = 0.2f, Radius = 0.14f, Walk = 0.45f, Run = 1.6f, Leaves = new[] { L("Raw_GenericMeat", 1), L("Feather", 2) }, Gives = new[] { L("Egg", 1), L("Feather", 1) }, GivesDays = 1f,
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats grass from grass plots, lays eggs and drops feathers" },
			new PetKind { Index = 4, Name = "Parrot", Label = "Parrot", Eats = PetDiet.Greens, Length = 0.48f, Height = 0.32f, Nose = 0.13f, Radius = 0.13f, Walk = 0.4f, Run = 1.4f, Leaves = new[] { L("Feather", 2) }, Gives = new[] { L("Feather", 1) }, GivesDays = 1.5f,
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats from the greens tray and calls before the shark bites" },
			new PetKind { Index = 5, Name = "Raccoon", Label = "Raccoon", Eats = PetDiet.Meat | PetDiet.Greens, Length = 0.73f, Height = 0.34f, Nose = 0.26f, Radius = 0.18f, Walk = 0.7f, Run = 2.4f, Leaves = new[] { L("Leather", 1) }, Gives = new[] { L("Plank", 3), L("Plastic", 3), L("Thatch", 3), L("Scrap", 1) }, GivesDays = 0.25f,
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats from both trays and brings planks, plastic, palm leaves and scrap" },
			new PetKind { Index = 6, Name = "Penguin", Label = "Penguin", Eats = PetDiet.Meat, Length = 0.32f, Height = 0.58f, Nose = 0.24f, Radius = 0.17f, Walk = 0.4f, Run = 1.1f, Leaves = new[] { L("Raw_GenericMeat", 1) }, Gives = new[] { L("Raw_Herring", 2), L("Raw_Pomfret", 2), L("Raw_Tilapia", 1), L("Raw_Mackerel", 1) }, GivesDays = 1f,
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats from the meat tray and brings a fish a day" },
			new PetKind { Index = 7, Name = "Otter", Label = "Otter", Eats = PetDiet.Meat, Length = 0.87f, Height = 0.26f, Nose = 0.3f, Radius = 0.18f, Walk = 0.7f, Run = 2.2f, Leaves = new[] { L("Leather", 1) }, Gives = new[] { L("SeaVine", 3), L("Placeable_GiantClam", 1) }, GivesDays = 0.7f,
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats from the meat tray and brings seaweed and clams" },
			new PetKind { Index = 8, Name = "Tortoise", Label = "Tortoise", Eats = PetDiet.Greens, Length = 0.53f, Height = 0.33f, Nose = 0.31f, Radius = 0.24f, Walk = 0.16f, Run = 0.3f, Turn = 70f, Leaves = new[] { L("Raw_GenericMeat", 1) },
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats from the greens tray, and your health rises near it" },
			new PetKind { Index = 9, Name = "Piglet", Label = "Piglet", Eats = PetDiet.Grass, Length = 0.57f, Height = 0.36f, Nose = 0.29f, Radius = 0.18f, Walk = 0.6f, Run = 2.4f, Leaves = new[] { L("Raw_GenericMeat", 3) }, Gives = new[] { L("Dirt", 4), L("CaveMushroom", 1) }, GivesDays = 0.7f,
				Hint = "catch it with Raft's net launcher and keep it on the raft: eats grass from grass plots and digs up dirt and mushrooms" },
		};

		#region Sounds: what for, then Raft's own as "event|volume|pitch" (it has no dog, cat or duck: other beasts, higher or lower)

		static Dictionary<string, string> S(params string[] p) { var d = new Dictionary<string, string>(); for (int i = 0; i + 1 < p.Length; i += 2) d[p[i]] = "event:/" + p[i + 1]; return d; }
		static Dictionary<string, string> SoundsOf(string name)
		{
			switch (name)
			{
				case "Dog": return S("bark", "wildlife/hyena/attack|0.8|1.35", "idle", "wildlife/rat/rat_pant|0.35|0.7", "hungry", "wildlife/hyena/laugh|0.35|1.7", "hurt", "wildlife/hyena/stabbed|0.8|1.5", "die", "wildlife/hyena/stabbed|0.8|1.25", "eat", "wildlife/bear/bear_eat|0.5|1.4", "step", "wildlife/hyena/hyena_footstep|0.18|1.3");
				case "Cat": return S("idle", "wildlife/goat/goat_idle|0.22|2.0", "hungry", "wildlife/goat/goat_distressed|0.3|1.9", "hurt", "wildlife/goat/goat_stabbed|0.6|2.0", "die", "wildlife/goat/goat_stabbed|0.6|1.7", "eat", "char/chew|0.4|1.4");
				case "Rabbit": return S("hungry", "wildlife/rat/rat_jump|0.25|1.7", "hurt", "wildlife/rat/rat_stabbed|0.5|1.7", "die", "wildlife/rat/rat_stabbed|0.5|1.4", "eat", "wildlife/goat/goat_graze|0.4|1.5", "step", "wildlife/rat_footstep|0.12|1.0");
				case "Duck": return S("idle", "wildlife/geese_call|0.3|1.35", "hungry", "wildlife/geese_call|0.45|1.5", "hurt", "wildlife/clucker/clucker_stabbed|0.7|0.85", "die", "wildlife/clucker/clucker_stabbed|0.7|0.75", "eat", "wildlife/clucker/clucker_peck|0.5|0.9", "step", "wildlife/bird_footstep|0.15|1.0");
				case "Parrot": return S("call", "wildlife/seagull/seagull_screach|1.0|0.8", "idle", "wildlife/clucker/clucker_idle|0.3|1.7", "hungry", "wildlife/seagull/seagull_screach|0.35|1.2", "hurt", "wildlife/seagull/seagull_stabbed|0.7|1.2", "die", "wildlife/seagull/seagull_stabbed|0.7|1.0", "eat", "wildlife/clucker/clucker_peck|0.45|1.2", "step", "wildlife/bird_footstep|0.12|1.2");
				case "Raccoon": return S("idle", "wildlife/rat/rat_pant|0.3|1.1", "hungry", "wildlife/rat/rat_charge|0.3|1.3", "hurt", "wildlife/rat/rat_stabbed|0.7|0.9", "die", "wildlife/rat/rat_stabbed|0.7|0.75", "eat", "char/chew|0.45|1.2", "step", "wildlife/rat_footstep|0.15|0.8");
				case "Penguin": return S("idle", "wildlife/geese_call|0.3|0.8", "hungry", "wildlife/geese_call|0.45|0.95", "hurt", "wildlife/clucker/clucker_distressed|0.7|0.7", "die", "wildlife/clucker/clucker_stabbed|0.7|0.6", "eat", "wildlife/seagull/seagull_peck|0.45|0.8", "step", "wildlife/bird_footstep|0.15|0.8");
				case "Otter": return S("idle", "wildlife/dolphin/dolphin_call|0.2|1.4", "hungry", "wildlife/dolphin/dolphin_call|0.35|1.6", "hurt", "wildlife/rat/rat_stabbed|0.7|1.3", "die", "wildlife/rat/rat_stabbed|0.7|1.1", "eat", "char/chew|0.45|1.1", "step", "wildlife/rat_footstep|0.15|0.9");
				case "Tortoise": return S("hungry", "wildlife/llama/llama_graze|0.35|0.6", "hurt", "wildlife/llama/llama_graze|0.6|0.7", "die", "wildlife/llama/llama_graze|0.6|0.5", "eat", "wildlife/llama/llama_graze|0.4|0.8");
				case "Piglet": return S("idle", "wildlife/boar/boar_gruntshort|0.3|1.6", "hungry", "wildlife/boar/boar_stabbed_squeal|0.3|1.4", "hurt", "wildlife/boar/boar_stabbed_squeal|0.7|1.5", "die", "wildlife/boar/boar_stabbed_squeal|0.7|1.3", "eat", "wildlife/goat/goat_graze|0.5|1.0", "step", "wildlife/hoof_step|0.15|1.5");
			}
			return S();
		}
		static PetKinds() { foreach (PetKind k in All) k.Sounds = SoundsOf(k.Name); }

		#endregion

		public static PetKind Of(string name) { return name == null ? null : All.FirstOrDefault(k => k.Name == name || Prefix + k.Name == name); }
		public static PetKind Of(int index) { return All.FirstOrDefault(k => k.Index == index); }
	}

	/// <summary>
	/// Their items: the two trays (cheap, in Raft's crafting menu from the start of every world) and a basket for each kind, which is only found or given:
	/// put on the raft, the animal climbs out of it. Then the three beds.
	/// Item indexes 29521-29535, fixed for ever (29536-29538 are the trading post's: ShopGoods; 29539 is OldComputerFrame).
	/// </summary>
	public static class PetItems
	{
		public const int First = 29521;
		public const string TrayMeat = "DI_TrayMeat", TrayGreens = "DI_TrayGreens", BaseName = Trophies.BaseName;
		public const string TrayCost = "Plank 4, Plastic 4, Nail 2";
		public const string BedCushion = "DI_BedCushion", BedStraw = "DI_BedStraw", BedPerch = "DI_BedPerch";
		/// <summary>How high over the floor an animal lies or stands in each bed, and each bed's size.</summary>
		public static readonly float[] BedHigh = { 0.10f, 0.07f, 0.62f }; public static readonly Vector3[] BedBox = { new Vector3(0.74f, 0.20f, 1.02f), new Vector3(0.78f, 0.17f, 0.78f), new Vector3(0.42f, 0.62f, 0.42f) };
		static readonly Vector3 TrayBox = new Vector3(0.62f, 0.16f, 0.36f), BasketBox = new Vector3(0.56f, 0.42f, 0.42f);

		static List<Upgrade> items;
		/// <summary>As ExtraUpgrades.Everything wants them (Gear: never at the upgrade table).</summary>
		public static List<Upgrade> Items
		{
			get
			{
				if (items != null) return items;
				items = new List<Upgrade>
				{
					Item(0, TrayMeat, "Meat tray", "Food for dogs, cats, penguins, otters and raccoons on the raft. Hold any meat or fish and use the tray to fill it: it takes ten pieces.", TrayBox, TrayCost),
					Item(1, TrayGreens, "Greens tray", "Food for parrots, tortoises and raccoons on the raft. Hold a vegetable, fruit or mushroom and use the tray to fill it: it takes ten pieces.", TrayBox, TrayCost),
				};
				foreach (PetKind k in PetKinds.All.Where(x => x.Made))
					items.Add(Item(2 + k.Index, k.BasketName, k.Label + " in a basket", "Put the basket down on the raft and the " + k.Label.ToLowerInvariant() + " climbs out. It eats " + Food(k) + ".", BasketBox, null));
				items.Add(Item(12, BedCushion, "Cushion basket", "A bed for one dog, cat, raccoon, otter, penguin or tortoise on the raft. " + BedText, BedBox[0], "Plank 4, Thatch 6, Rope 2"));
				items.Add(Item(13, BedStraw, "Straw nest", "A bed for one rabbit, duck or piglet on the raft. " + BedText, BedBox[1], "Plank 2, Thatch 8, Rope 2"));
				items.Add(Item(14, BedPerch, "Perch", "A place to sleep for one parrot on the raft. " + BedText, BedBox[2], "Plank 4, Rope 2, Nail 2"));
				return items;
			}
		}

		const string BedText = "It sleeps there at night and does a quarter better the next day. Two of a kind have young only when a bed is free on their floor.";
		public static string BedName(PetBedKind b) { return b == PetBedKind.Cushion ? "cushion basket" : b == PetBedKind.Straw ? "straw nest" : "perch"; }
		public static bool IsBed(string item) { return item == BedCushion || item == BedStraw || item == BedPerch; }

		public static string Food(PetKind k)
		{
			return k.Eats == PetDiet.Grass ? "grass from grass plots, as goats and llamas do" : k.Eats == PetDiet.Meat ? "from the meat tray" : k.Eats == PetDiet.Greens ? "from the greens tray" : "from the meat tray and the greens tray";
		}

		static Upgrade Item(int at, string name, string display, string text, Vector3 box, string cost)
		{
			return new Upgrade { Index = First + at, Name = name, BaseName = BaseName, Display = display, Description = text, Tint = Color.white, ShineColor = Color.white, Gear = true, Plain = true, Icon = "Item" + name.Substring(3),
				CostFactor = 0, OwnCost = cost, PrefabSetup = go => Stand(go, name, box), Finish = i => Finish(i, cost != null) };
		}

		public static Item_Base Tray(bool meat) { Upgrade u = Items[meat ? 0 : 1]; return u.Item; }
		public static PetKind InBasket(Item_Base item) { return item == null || !item.UniqueName.StartsWith("DI_Basket", StringComparison.Ordinal) ? null : PetKinds.Of(item.UniqueName.Substring(9)); }

		/// <summary>The trays and beds: a row of their own in the crafting menu beside Raft's food things, known from the start. The baskets: never made. None of them takes paint.</summary>
		static void Finish(Item_Base item, bool made)
		{
			Traverse r = Traverse.Create(item.settings_recipe);
			r.Field("craftingCategory").SetValue(made ? CraftingCategory.FoodWater : CraftingCategory.Nothing);
			r.Field("subCategory").SetValue(made ? CraftRows.Own + "For your animals" : ""); r.Field("subCatergoryOrder").SetValue(0);
			r.Field("learnedFromBeginning").SetValue(made); r.Field("learnedViaBlueprint").SetValue(false); r.Field("amountToCraft").SetValue(1);
			item.settings_recipe.Learned = made;
			if (item.settings_buildable != null) Traverse.Create(item.settings_buildable).Field("primaryPaintAxis").SetValue(Axis.None);
		}

		/// <summary>The globe off its block, the block's box as big as ours (a little over the floor: it must not overlap what it stands on).</summary>
		static void Stand(GameObject go, string name, Vector3 size)
		{
			int layer = go.layer;
			foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) { layer = r.gameObject.layer; MeshFilter f = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (f != null) UnityEngine.Object.DestroyImmediate(f); }
			AdvancedCollision hold = go.GetComponentInChildren<AdvancedCollision>(true); BoxCollider box = hold != null ? hold.GetComponent<BoxCollider>() : null;
			if (box != null)
			{
				const float Lift = 0.03f; Vector3 s = new Vector3(size.x, size.y - Lift, size.z), k = box.transform.localScale;
				box.center = box.transform.InverseTransformPoint(go.transform.TransformPoint(new Vector3(0f, Lift + s.y / 2f, 0f))); box.size = new Vector3(s.x / k.x, s.y / k.y, s.z / k.z);
			}
			else Debug.LogWarning("[CUSTOM ISLANDS] " + name + ": the globe has no box");
			PetThing t = go.AddComponent<PetThing>(); t.Item = name; t.Layer = layer;
		}
	}
}
