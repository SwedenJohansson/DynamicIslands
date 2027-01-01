using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>What an attack hits: a spot in front, an arc in front, a line that runs ahead over the ground, a ring that runs out
	/// over the ground (jump over it), everything in the way of a dash, a spot marked beforehand that the monster or its rock lands
	/// on, a cloud that stays, a ball around it (water), a coil that holds whoever is in it until the monster is hit (water), or nothing (a rest).</summary>
	public enum MonsterReach { Spot, Arc, Line, Ring, Dash, Landing, Throw, Cloud, Ball, Coil, None, Rain, Cells }

	/// <summary>One attack's numbers. Distances are in metres at size 1 and grow with the monster; damage is of a player's 100 health
	/// on Normal. When it hits is in the movement (MonsterMoves: MonsterAct.Hits).</summary>
	public sealed class MonsterAttack
	{
		public int Act; public MonsterReach Reach;
		/// <summary>How far the player may be (its middle to theirs, over the ground) for it to start.</summary>
		public float From, To;
		/// <summary>Where the hit is (ahead) or how far it goes, how wide it is, and an arc's whole angle.</summary>
		public float Ahead, Radius, Angle = 360f;
		public float Damage, Pause = 3f, Weight = 1f;
		/// <summary>The turning towards the player stops this long before the hit: from then on it can be sidestepped.</summary>
		public float Locks = 0.35f;
		/// <summary>Moves during the attack: from, to (seconds) and how fast (m/s at size 1; a landing goes to its spot instead).</summary>
		public float GoFrom, GoTo, GoSpeed;
		/// <summary>Pushes the player away (m/s), and up.</summary>
		public float Push, Lift;
		/// <summary>Only in a boss's second phase.</summary>
		public bool Boss;
		/// <summary>A long fight (MonsterKind.Stages): only from this stage on, and up to that one.</summary>
		public int Stage = 1, StageTo = 9;
		/// <summary>It need not see the player, nor turn to them, for this one.</summary>
		public bool Blind;
		/// <summary>A line: so many of them, so many degrees apart.</summary>
		public int Rays = 1; public float Spread;
		/// <summary>A landing: its place is chosen and marked this long before it goes.</summary>
		public float Early;
		/// <summary>A coil: until when it holds on at most. The attack after it in the list is how it lets go.</summary>
		public float Holds;
		/// <summary>One of the ten big sea monsters' (MonsterKindsDeep): its form, and how one gets away from it.</summary>
		public DeepBlow Deep; public DeepAway? Away;
	}

	/// <summary>Something a body may give: from - to of an item, in so many of a hundred bodies.</summary>
	public sealed class MonsterLoot { public string Item; public int From, To, Chance; }

	/// <summary>One of the mod's own monsters: its numbers. The model is monsters\Name.mon, the movements MonsterMovesOf.Make(Name).</summary>
	public sealed class MonsterKind
	{
		public string Name, Label, Hint; public byte Index;
		public bool Water;
		/// <summary>One of the ten big sea monsters (MonsterKindsDeep): what it needs to know of itself.</summary>
		public DeepSea Deep;
		/// <summary>Stays where it is (a plant).</summary>
		public bool Rooted;
		/// <summary>Sleeps or hides until a player is this near (0: always awake).</summary>
		public float Wakes;
		/// <summary>Doesn't move while a player looks at it.</summary>
		public bool Shy;
		/// <summary>A ghost: floats, needs no ground it can walk on, goes through walls and furniture, is half see-through (MonsterGhosts.cs).</summary>
		public bool Ghostly;
		/// <summary>A ghost that stays on its own side of the walls round its spot.</summary>
		public bool KeepsRoom;
		/// <summary>Always counts as a boss for what it leaves, whatever its builder set.</summary>
		public bool Great;
		/// <summary>How many stages its fight has (by its health, in equal parts): each has attacks of its own.</summary>
		public int Stages = 1;
		/// <summary>In no list a player or a builder can look through (see the spoiler docs).</summary>
		public bool Secret;
		public float Length, Height, Radius;
		/// <summary>The model over and under its own point: those in the water are built round it, the others stand on it (Mid: where to aim, 0: half its height).</summary>
		public float Mid, High, Low;
		public float Middle { get { return Water ? (Deep != null ? Mid : 0f) : Mid > 0f ? Mid : Height * 0.5f; } }
		public float Health, Walk, Run, Turn = 200f;
		/// <summary>How far it sees a player, and how far from its home it follows one.</summary>
		public float Sight = 14f, Leash = 30f;
		public MonsterAttack[] Attacks;
		/// <summary>What the body may give, one per take.</summary>
		public MonsterLoot[] Loot;
		/// <summary>Raft's sounds: idle, notice, hurt, die, step and the acts (act0, hit0...), each "event|volume|pitch".</summary>
		public Dictionary<string, string> Sounds = new Dictionary<string, string>();
		public ContentCatalog.Movement Moves { get { return Water ? ContentCatalog.Movement.Water : ContentCatalog.Movement.Land; } }
		public float HardestHit { get { return Attacks.Max(a => a.Damage); } }
	}

	/// <summary>
	/// The mod's own monsters (fifteen for land, two of them ghosts, and seven for water), each with its place among Raft's animals (the table is in
	/// _ProjectDocs/plans/monsters/MONSTERS.md: Raft's own numbers were read out of the running game with CIMonsterTable).
	/// </summary>
	public static class MonsterKinds
	{
		public const string Prefix = "Creature_";
		public static readonly MonsterKind[] All = new MonsterKind[]
		{
			new MonsterKind
			{
				Name = "GiantCrab", Label = "Giant crab", Hint = "slams its big claw down and sweeps it round; hard from the front, soft from behind. The claw sticks in the ground after a slam",
				Length = 2.6f, Height = 1.5f, Radius = 0.95f, Health = 110f, Walk = 1.3f, Run = 3.1f, Turn = 120f, Sight = 13f, Leash = 26f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Spot, From = 0.8f, To = 3.4f, Ahead = 2.2f, Radius = 1.3f, Damage = 25f, Pause = 3.2f, Weight = 2f, Locks = 0.6f, Push = 5f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.6f, Radius = 2.8f, Angle = 190f, Damage = 15f, Pause = 4f, Push = 7f, Lift = 2f },
				},
				Loot = L("Raw_GenericMeat 2-3", "Sand 1-3 60", "Clay 1-3 45", "SeaVine 1-3 45", "Scrap 1-2 40", "Stone 1-2 35", "Plank 1-3 30", "Raw_Herring 1-2 25", "MetalOre 1-2 20", "SilverAlgae 1-1 12"),
				Sounds = S("idle", "wildlife/scarab/idle|0.8|0.6", "notice", "wildlife/scarab/charge|1|0.55", "hurt", "crafting/hook_impact_reef|0.7|0.9+wildlife/scarab/stabbed|0.8|0.6", "die", "wildlife/scarab/stabbed|1|0.42+coll/armor|0.7|0.7", "step", "wildlife/scarab/footstep|0.5|0.7", "act0", "wildlife/scarab/jump|0.9|0.5", "hit0", "wildlife/boss/boss_smash_static|0.5|1.2+wildlife/bear/bear_stomp|0.9|0.9", "act1", "wildlife/scarab/melee|1|0.55", "hit1", "crafting/axe_impact|0.5|0.7"),
			},
			new MonsterKind
			{
				Name = "Lion", Label = "Lion", Hint = "crouches and roars, then charges straight ahead. After a few attacks it has to get its breath - then every hit counts double",
				Length = 2.4f, Height = 1.5f, Radius = 0.6f, Health = 90f, Walk = 1.6f, Run = 6.0f, Turn = 230f, Sight = 16f, Leash = 34f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 4f, To = 10.5f, Ahead = 0.9f, Radius = 0.95f, Damage = 20f, Pause = 5f, Weight = 2f, Locks = 0.25f, GoFrom = 1.05f, GoTo = 2.25f, GoSpeed = 9f, Push = 9f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.2f, Radius = 2.3f, Angle = 80f, Damage = 15f, Pause = 1.8f, Locks = 0.2f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.None, To = 99f, Weight = 0f },
				},
				Loot = L("Raw_GenericMeat 2-3", "Leather 1-3", "Wool 1-2 45", "Raw_GenericMeat 1-2 40", "Leather 1-1 30", "Raw_Drumstick 1-2 25", "Feather 1-2 20", "Thatch 1-3 20"),
				Sounds = S("idle", "wildlife/bear/bear_pant|0.5|1.2", "notice", "wildlife/bear/bear_roar|0.9|1.2", "hurt", "wildlife/bear/bear_stabbed|0.9|1.25", "die", "wildlife/bear/bear_stabbed|1|0.95+wildlife/bear/bear_land|0.7|1.1", "step", "wildlife/hyena/hyena_footstep|0.5|0.8", "act0", "wildlife/bear/bear_roar|1|1.12", "hit0", "wildlife/bear/bear_charge|0.9|1.2", "act1", "wildlife/hyena/attack|0.9|0.65", "hit1", "weapons/machete|0.6|0.9+wildlife/bear/bear_attack|0.6|1.3", "act2", "wildlife/bear/bear_pant|1|1.3"),
			},
			new MonsterKind
			{
				Name = "Frosthorn", Label = "Frosthorn", Hint = "a shaggy beast with ice on its back: stamps up a line of ice spikes, and tosses anyone who stands close",
				Length = 3.0f, Height = 2.3f, Radius = 0.9f, Health = 130f, Walk = 1.2f, Run = 3.6f, Turn = 110f, Sight = 15f, Leash = 30f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Line, From = 3f, To = 9f, Ahead = 9f, Radius = 0.9f, Damage = 20f, Pause = 4.5f, Weight = 1.5f, Locks = 0.55f, Push = 2f, Lift = 4f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.7f, Radius = 2.9f, Angle = 90f, Damage = 22f, Pause = 2.6f, Locks = 0.25f, Push = 9f, Lift = 5f },
				},
				Loot = L("Raw_GenericMeat 2-4", "Leather 1-3", "Wool 1-3 75", "Raw_GenericMeat 1-3 50", "Leather 1-1 30", "Seed_Pine 1-2 25", "Stone 1-2 20", "Flower_Blue 1-1 12"),
				Sounds = S("idle", "wildlife/bear/bear_pant|0.7|0.75", "notice", "wildlife/bear/bear_roar|0.8|0.8", "hurt", "wildlife/bear/bear_stabbed|0.9|0.8", "die", "wildlife/bear/bear_stabbed|1|0.55+wildlife/bear/bear_land|1|0.8", "step", "wildlife/hoof_step|0.6|0.6", "act0", "wildlife/boar/boar_load|1|0.6", "hit0", "wildlife/bear/bear_stomp|1|0.8+coll/stoneground|0.9|1.5", "act1", "wildlife/boar/boar_gruntlong|1|0.65", "hit1", "wildlife/boar/boar_attack|1|0.7"),
			},
			new MonsterKind
			{
				Name = "Snapvine", Label = "Snapvine", Rooted = true, Wakes = 6f, Hint = "a plant that looks shut until someone comes near: whips with its vines and bites. It can't leave its spot",
				Length = 2.0f, Height = 1.9f, Radius = 0.7f, Health = 60f, Turn = 140f, Sight = 7f, Leash = 9f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Arc, From = 1.2f, To = 3.3f, Radius = 3.5f, Angle = 70f, Damage = 10f, Pause = 1.8f, Weight = 1.5f, Locks = 0.3f, Push = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 2.3f, Ahead = 1.5f, Radius = 1.0f, Damage = 18f, Pause = 2.6f, Locks = 0.45f },
				},
				Loot = L("VineGoo 1-2", "Thatch 1-4 80", "VineGoo 1-1 40", "Raw_GenericMeat 1-1 25", "Feather 1-2 25", "Flower_Red 1-2 30", "Seed_Mango 1-1 18", "Seed_Pineapple 1-1 18", "Seed_Strawberry 1-2 22", "Seed_Watermelon 1-1 22", "Seed_Banana 1-1 18"),
				Sounds = S("notice", "wildlife/pufferfish/pf_expand|0.8|0.7+crafting/plant_harvest|0.7|0.6", "idle", "crafting/plant_plant|0.3|0.7", "hurt", "crafting/plant_harvest|0.9|0.9", "die", "crafting/plant_harvest|1|0.5+wildlife/pufferfish/pf_die|0.6|0.7", "act0", "weapons/bow/bow_draw|0.6|0.7", "hit0", "weapons/machete|0.8|0.8", "act1", "wildlife/pufferfish/pf_bubble|0.7|0.6", "hit1", "wildlife/anglerfish/af_bite|0.8|1.1"),
			},
			new MonsterKind
			{
				Name = "StoneGiant", Label = "Stone giant", Wakes = 8f, Hint = "lies there as a heap of rocks until someone comes near: throws boulders at a spot you can see marked, and pounds the ground - jump over the wave",
				Length = 1.8f, Height = 3.0f, Radius = 0.9f, Health = 200f, Walk = 1.1f, Run = 2.2f, Turn = 90f, Sight = 18f, Leash = 28f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Throw, From = 5f, To = 18f, Radius = 1.7f, Damage = 25f, Pause = 4.5f, Weight = 1.5f, Locks = 0.1f, Push = 6f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Ring, From = 0f, To = 4.2f, Ahead = 6f, Radius = 0.55f, Damage = 20f, Pause = 3.2f, Weight = 2f, Push = 5f, Lift = 4f },
				},
				Loot = L("Stone 4-7", "Stone 2-4 60", "MetalOre 1-3 65", "CopperOre 1-2 50", "Clay 1-3 40", "Dirt 1-2 30", "Sand 1-3 30", "CaveMushroom 1-2 20", "TitaniumOre 1-1 18"),
				Sounds = S("idle", "coll/stoneground|0.3|0.6", "notice", "wildlife/boss/boss_rumble|0.8|1+coll/stoneground|1|0.6", "hurt", "crafting/hook_impact_reef|1|0.6", "die", "wildlife/boss/boss_smash_pillar|0.9|1+coll/stoneground|1|0.5", "step", "wildlife/bear/bear_stomp|0.5|0.6", "act0", "wildlife/alfa/pull_stone|1|0.8", "hit0", "char/throw|1|0.6", "boulder", "coll/stoneground|1|0.8+wildlife/boss/boss_smash_static|0.5|1", "act1", "wildlife/bear/bear_roar|0.5|0.5", "hit1", "wildlife/boss/boss_smash_static|0.9|0.8"),
			},
			new MonsterKind
			{
				Name = "CaveCrawler", Label = "Cave crawler", Hint = "a long crawler of the dark: rears up, then lunges. Quick and thin-shelled",
				Length = 2.8f, Height = 0.7f, Radius = 0.45f, Health = 35f, Walk = 1.7f, Run = 4.4f, Turn = 260f, Sight = 11f, Leash = 24f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 2f, To = 4.2f, Ahead = 0.6f, Radius = 0.7f, Damage = 14f, Pause = 3f, Weight = 1.5f, Locks = 0.3f, GoFrom = 0.92f, GoTo = 1.28f, GoSpeed = 9f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 1.9f, Ahead = 1.1f, Radius = 0.8f, Damage = 8f, Pause = 1.4f, Locks = 0.25f },
				},
				Loot = L("Raw_GenericMeat 1-2", "VineGoo 1-1 55", "Leather 1-1 30", "CaveMushroom 1-2 35", "Stone 1-2 30", "CopperOre 1-1 18", "Clay 1-1 20"),
				Sounds = S("idle", "wildlife/scarab/idle|0.6|1.2", "notice", "wildlife/scarab/charge|0.8|1.1", "hurt", "wildlife/scarab/stabbed|0.9|1.1", "die", "wildlife/scarab/stabbed|1|0.7", "step", "wildlife/rat_footstep|0.3|1.3", "act0", "wildlife/scarab/jump|0.9|1", "hit0", "wildlife/scarab/melee|1|1", "act1", "wildlife/rat/rat_jump|0.6|0.8", "hit1", "wildlife/rat/rat_melee|0.9|0.8"),
			},
			new MonsterKind
			{
				Name = "DuskMoth", Label = "Dusk moth", Hint = "flutters over the ground: shakes off a cloud of dust that stings as long as you stand in it, and swoops",
				Length = 1.4f, Height = 2.4f, Mid = 1.7f, Radius = 0.5f, Health = 40f, Walk = 1.8f, Run = 4.6f, Turn = 200f, Sight = 14f, Leash = 28f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Cloud, From = 0f, To = 5.5f, Ahead = 1.6f, Radius = 2.1f, Damage = 4f, Pause = 7f, Weight = 1.2f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Dash, From = 1f, To = 5f, Ahead = 0.4f, Radius = 0.9f, Damage = 10f, Pause = 3.2f, Weight = 1.5f, Locks = 0.35f, GoFrom = 0.95f, GoTo = 1.6f, GoSpeed = 7f },
				},
				Loot = L("Feather 1-3", "Wool 1-2 55", "ExplosivePowder 1-1 45", "HoneyComb 1-1 22", "Flower_Red 1-1 20", "Flower_Blue 1-1 20", "Seed_Strawberry 1-1 15", "Seed_Mango 1-1 12"),
				Sounds = S("idle", "wildlife/seagull/seagull_wingflap|0.4|0.7", "flap", "wildlife/seagull/seagull_wingflap|0.16|0.75", "notice", "wildlife/stonebird/sb_wingflap|0.7|1.2", "hurt", "wildlife/scarab/stabbed|0.7|1.5", "die", "wildlife/scarab/stabbed|0.9|0.9+wildlife/seagull/seagull_wingflap|0.6|0.6", "act0", "wildlife/pufferfish/pf_expand|0.6|1.3", "hit0", "wildlife/whale/whale_spray|0.4|1.6", "act1", "wildlife/stonebird/sb_wingflap|1|1.3", "hit1", "wildlife/seagull/seagull_wingflap|1|0.8"),
			},
			new MonsterKind
			{
				Name = "Warhorse", Label = "Warhorse", Hint = "a black horse in old armour: leaps onto the spot you stood on (it is marked - step off it), and rears and strikes with its front hoofs",
				Length = 2.5f, Height = 2.2f, Radius = 0.6f, Health = 120f, Walk = 1.6f, Run = 4.0f, Turn = 170f, Sight = 15f, Leash = 30f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Landing, From = 3.2f, To = 7.5f, Radius = 1.3f, Damage = 25f, Pause = 4.2f, Weight = 2f, Locks = 0.55f, GoFrom = 0.67f, GoTo = 1.2f, Push = 6f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.6f, Radius = 2.6f, Angle = 75f, Damage = 16f, Pause = 2.2f, Locks = 0.3f, Push = 5f },
				},
				Loot = L("Raw_GenericMeat 2-3", "Leather 1-3", "Scrap 1-3 55", "Nail 1-4 40", "Rope 1-2 35", "MetalIngot 1-1 25", "Hinge 1-1 20", "Bolt 1-1 20", "Wool 1-2 25", "Raw_Beet 1-2 20"),
				Sounds = S("idle", "wildlife/llama/llama_idle|0.6|0.6", "notice", "wildlife/llama/llama_distressed|1|0.7", "hurt", "wildlife/llama/llama_stabbed|0.9|0.7+coll/armor|0.3|1", "die", "wildlife/llama/llama_stabbed|1|0.55+wildlife/bear/bear_land|1|0.9+coll/armor|0.6|0.9", "step", "wildlife/hoof_step|0.7|0.8", "act0", "wildlife/boar/boar_load|0.9|0.75", "land0", "wildlife/bear/bear_stomp|1|0.95+wildlife/hoof_step|1|0.6+coll/armor|0.5|0.8", "act1", "wildlife/llama/llama_distressed|1|0.8", "hit1", "wildlife/bear/bear_stomp|0.7|1.2+wildlife/hoof_step|1|0.7"),
			},
			new MonsterKind
			{
				Name = "StrawMan", Label = "Straw man", Shy = true, Hint = "stands still while someone looks at it - and comes nearer when nobody does",
				Length = 0.8f, Height = 2.1f, Radius = 0.4f, Health = 55f, Walk = 1.5f, Run = 5.2f, Turn = 300f, Sight = 18f, Leash = 36f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Arc, From = 0f, To = 2.0f, Radius = 2.2f, Angle = 100f, Damage = 16f, Pause = 2.2f, Weight = 2f, Locks = 0.25f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.6f, Radius = 2.4f, Angle = 360f, Damage = 12f, Pause = 6f, Boss = true, GoFrom = 0.95f, GoTo = 1.7f, GoSpeed = 2.6f, Push = 3f },
				},
				Loot = L("Thatch 2-5", "Rope 1-2 60", "Feather 1-3 40", "Plank 1-3 45", "Leather 1-1 25", "Scrap 1-2 30", "Nail 1-3 30", "Raw_Potato 1-2 30", "Raw_Beet 1-2 25", "Seed_Watermelon 1-1 15"),
				Sounds = S("idle", "crafting/plant_harvest|0.25|0.8", "notice", "raft/door/door_squeal|0.5|0.6", "hurt", "crafting/plant_harvest|0.9|0.7", "die", "crafting/scarecrow_break|1|0.9", "step", "crafting/plant_plant|0.3|1.1", "act0", "crafting/plant_harvest|0.6|0.6", "hit0", "weapons/machete|0.9|0.8", "act1", "wildlife/hyena/laugh|0.6|0.55", "hit1", "weapons/machete|1|0.7"),
			},
			new MonsterKind
			{
				Name = "GiantToad", Label = "Giant toad", Wakes = 3.5f, Hint = "sits like a mossy rock until someone is close: leaps, and shoots out a long tongue. It swallows whatever it finds",
				Length = 1.35f, Height = 0.9f, Radius = 0.6f, Health = 70f, Walk = 1.5f, Run = 3.7f, Turn = 240f, Sight = 11f, Leash = 22f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Landing, From = 2f, To = 4.8f, Radius = 1.0f, Damage = 20f, Pause = 3.4f, Weight = 1.5f, Locks = 0.4f, GoFrom = 0.66f, GoTo = 1.06f, Push = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Line, From = 0f, To = 3f, Ahead = 3.1f, Radius = 0.5f, Damage = 10f, Pause = 2.2f, Locks = 0.4f },
				},
				Loot = L("Raw_Drumstick 1-2", "VineGoo 1-2 65", "Leather 1-2 45", "Scrap 1-3 40", "ExplosiveGoo 1-1 25", "Feather 1-3 30", "Raw_Herring 1-1 25", "Nail 1-3 25", "Bolt 1-1 18", "MetalOre 1-2 22", "TitaniumOre 1-1 10", "CircuitBoard 1-1 8"),
				Sounds = S("idle", "wildlife/boar/boar_gruntshort|0.35|0.5", "notice", "wildlife/boar/boar_gruntlong|0.9|0.5", "hurt", "wildlife/pufferfish/pf_stabbed|0.9|0.6+wildlife/boar/boar_gruntshort|0.6|0.65", "die", "wildlife/pufferfish/pf_die|1|0.6+wildlife/bear/bear_land|0.7|1.1", "step", "wildlife/bear/bear_land|0.35|1.5", "act0", "wildlife/boar/boar_load|0.8|0.55", "land0", "wildlife/bear/bear_stomp|0.9|1.05+wildlife/pufferfish/pf_bubble|0.6|0.6", "act1", "wildlife/pufferfish/pf_expand|0.7|0.8", "hit1", "wildlife/anglerfish/af_bite|0.6|1.4+weapons/machete|0.4|1.4"),
			},
			new MonsterKind
			{
				Name = "Crocodile", Label = "Crocodile", Wakes = 7f, Hint = "lies still like a log: rushes forward with open jaws, snaps sideways and swings its heavy tail round. Slow to turn - keep to its side, out of reach of the tail",
				Length = 3.6f, Height = 0.8f, Radius = 0.6f, Health = 130f, Walk = 1.0f, Run = 2.8f, Turn = 85f, Sight = 13f, Leash = 24f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 3.2f, To = 7f, Ahead = 1.6f, Radius = 0.8f, Damage = 25f, Pause = 4.5f, Weight = 2f, Locks = 0.3f, GoFrom = 0.88f, GoTo = 1.44f, GoSpeed = 8.5f, Push = 4f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 3.2f, Ahead = 2.0f, Radius = 0.95f, Damage = 18f, Pause = 2.4f, Weight = 1.5f, Locks = 0.35f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.Arc, From = 0f, To = 2.7f, Radius = 2.6f, Angle = 360f, Damage = 14f, Pause = 5f, Push = 9f, Lift = 2f },
				},
				Loot = L("Raw_GenericMeat 2-4", "Leather 2-3", "Leather 1-2 50", "Raw_GenericMeat 1-2 40", "Raw_Pomfret 1-2 30", "Feather 1-2 20", "Scrap 1-2 25", "Clay 1-3 30", "SeaVine 1-2 25", "Raw_Drumstick 1-1 15"),
				Sounds = S("idle", "wildlife/boar/boar_gruntlong|0.35|0.42", "notice", "wildlife/pufferfish/pf_expand|0.9|0.55+wildlife/bear/bear_roar|0.5|0.65", "hurt", "wildlife/bear/bear_stabbed|0.8|0.68", "die", "wildlife/bear/bear_stabbed|1|0.5+wildlife/bear/bear_land|1|0.8", "step", "wildlife/bear/bear_land|0.22|1.25", "act0", "wildlife/pufferfish/pf_expand|1|0.5+wildlife/boar/boar_load|0.6|0.5", "hit0", "wildlife/boar/boar_attack|1|0.6", "act1", "wildlife/pufferfish/pf_expand|0.7|0.7", "hit1", "wildlife/shark/shark_bite_player|0.9|0.85", "act2", "wildlife/boar/boar_gruntshort|0.9|0.5", "hit2", "weapons/machete|0.9|0.5+wildlife/bear/bear_land|0.8|0.95"),
			},
			new MonsterKind
			{
				Name = "GiantScorpion", Label = "Giant scorpion", Hint = "grips with both claws and strikes over its head with its tail: when the tail draws back, step aside",
				Length = 2.0f, Height = 1.1f, Mid = 0.4f, Radius = 0.6f, Health = 85f, Walk = 1.4f, Run = 3.8f, Turn = 170f, Sight = 13f, Leash = 26f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Spot, From = 0.8f, To = 2.9f, Ahead = 1.3f, Radius = 0.85f, Damage = 22f, Pause = 3.4f, Weight = 1.5f, Locks = 0.4f, GoFrom = 0.92f, GoTo = 1.08f, GoSpeed = 5f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.1f, Radius = 2.0f, Angle = 90f, Damage = 12f, Pause = 1.9f, Locks = 0.25f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.Spot, From = 0f, To = 2.8f, Ahead = 1.4f, Radius = 0.85f, Damage = 12f, Pause = 6f, Weight = 1.2f, Locks = 0.35f, GoFrom = 0.92f, GoTo = 1.08f, GoSpeed = 4f, Boss = true },
				},
				Loot = L("Raw_GenericMeat 1-2", "VineGoo 1-2 60", "ExplosiveGoo 1-1 40", "Leather 1-1 30", "Sand 1-3 40", "Stone 1-2 30", "CopperOre 1-2 25", "MetalOre 1-1 20", "Arrow_Metal 1-2 15"),
				Sounds = S("idle", "wildlife/scarab/idle|0.7|0.85", "notice", "wildlife/scarab/charge|1|0.75", "hurt", "wildlife/scarab/stabbed|0.9|0.85", "die", "wildlife/scarab/stabbed|1|0.55", "step", "wildlife/scarab/footstep|0.4|0.95", "act0", "wildlife/scarab/jump|0.9|0.7+weapons/bow/bow_draw|0.5|0.6", "hit0", "exploring/utopia/harpoon_impact|0.7|1.1+wildlife/scarab/melee|0.8|0.8", "act1", "wildlife/scarab/idle|1|1.1", "hit1", "wildlife/scarab/melee|1|0.75+crafting/axe_impact|0.3|1.3", "act2", "wildlife/scarab/charge|1|0.95", "hit2", "exploring/utopia/harpoon_impact|0.6|1.3+wildlife/scarab/melee|0.7|1"),
			},
			new MonsterKind
			{
				Name = "Gorilla", Label = "Silverback", Hint = "beats its chest before it means it: charges, and brings both fists down. As a boss it pounds the ground too - jump over the wave",
				Length = 1.4f, Height = 1.75f, Radius = 0.6f, Health = 140f, Walk = 1.3f, Run = 4.4f, Turn = 170f, Sight = 15f, Leash = 28f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 3.5f, To = 8f, Ahead = 0.6f, Radius = 0.95f, Damage = 18f, Pause = 5f, Weight = 1.5f, Locks = 0.3f, GoFrom = 0.95f, GoTo = 1.8f, GoSpeed = 8f, Push = 10f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 2.3f, Ahead = 1.2f, Radius = 1.2f, Damage = 23f, Pause = 2.8f, Weight = 2f, Locks = 0.4f, Push = 5f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.None, From = 4f, To = 14f, Pause = 16f, Weight = 1.2f },
					new MonsterAttack { Act = 3, Reach = MonsterReach.Ring, From = 0f, To = 5f, Ahead = 6f, Radius = 0.55f, Damage = 18f, Pause = 6f, Weight = 1.5f, Push = 5f, Lift = 4f, Boss = true },
				},
				Loot = L("Raw_GenericMeat 2-3", "Leather 1-2", "Leather 1-2 45", "Wool 1-2 30", "Banana 1-3 55", "Mango 1-2 30", "Coconut 1-2 25", "Seed_Banana 1-2 30", "Plank 1-2 20", "Pineapple 1-1 15"),
				Sounds = S("idle", "wildlife/boar/boar_gruntshort|0.4|0.7", "notice", "wildlife/bear/bear_roar|0.9|1", "hurt", "wildlife/bear/bear_stabbed|0.9|0.95", "die", "wildlife/bear/bear_stabbed|1|0.7+wildlife/bear/bear_land|1|0.9", "step", "wildlife/bear/bear_land|0.25|1.2", "act0", "wildlife/bear/bear_roar|1|0.95", "hit0", "wildlife/bear/bear_charge|1|0.95", "act1", "wildlife/bear/bear_attack|0.9|0.9", "hit1", "wildlife/bear/bear_stomp|1|1", "act2", "wildlife/bear/bear_roar|1|0.85", "hit2", "crafting/scarecrow_break|0.25|0.5+wildlife/bear/bear_land|0.7|1.7", "act3", "wildlife/bear/bear_roar|1|0.78", "hit3", "wildlife/boss/boss_smash_static|0.7|1"),
			},
			new MonsterKind
			{
				Name = "GulperEel", Label = "Lantern eel", Water = true, Hint = "a deep-sea eel with lights along its sides: when they go out, it strikes",
				Length = 4.0f, Height = 0.8f, High = 0.32f, Low = 0.57f, Radius = 0.6f, Health = 80f, Walk = 1.6f, Run = 4.0f, Turn = 130f, Sight = 16f, Leash = 26f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 2.5f, To = 7.5f, Ahead = 0.4f, Radius = 0.95f, Damage = 25f, Pause = 4.5f, Weight = 2f, Locks = 0.35f, GoFrom = 1.12f, GoTo = 1.75f, GoSpeed = 12f, Push = 4f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 1.9f, Ahead = 0.8f, Radius = 0.75f, Damage = 12f, Pause = 1.7f, Locks = 0.3f },
				},
				Loot = L("Raw_GenericMeat 2-3", "ExplosiveGoo 1-1 50", "Leather 1-2 45", "Raw_Herring 1-2 35", "Raw_Pomfret 1-2 25", "Raw_Mackerel 1-1 20", "SilverAlgae 1-1 30", "Scrap 1-2 25", "Plastic 1-3 25"),
				Sounds = S("idle", "wildlife/pufferfish/pf_bubble|0.5|0.5", "notice", "exploring/obstacles/varuna/underwaterlight_on|1|0.7", "hurt", "wildlife/anglerfish/af_stabbed|1|0.9", "die", "wildlife/anglerfish/af_die|1|0.9", "act0", "exploring/obstacles/varuna/underwaterlight_off|1|0.8", "hit0", "wildlife/anglerfish/af_bite|1|0.8", "act1", "wildlife/pufferfish/pf_bubble|0.8|0.8", "hit1", "wildlife/anglerfish/af_bite|0.8|1.2"),
			},
			new MonsterKind
			{
				Name = "MantisShrimp", Label = "Hammer shrimp", Water = true, Hint = "cocks its two hammers and punches: keep to its sides",
				Length = 2.2f, Height = 0.8f, High = 0.43f, Low = 0.42f, Radius = 0.6f, Health = 70f, Walk = 1.4f, Run = 3.4f, Turn = 150f, Sight = 12f, Leash = 22f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Spot, From = 0f, To = 2.5f, Ahead = 1.6f, Radius = 0.95f, Damage = 25f, Pause = 2.8f, Weight = 2f, Locks = 0.5f, Push = 9f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 2.5f, Ahead = 1.6f, Radius = 0.95f, Damage = 10f, Pause = 5f, Locks = 0.45f, Boss = true, Push = 2f },
				},
				Loot = L("Raw_GenericMeat 1-2", "SeaVine 1-3 50", "Sand 1-3 40", "Stone 1-3 40", "Scrap 1-2 35", "MetalOre 1-2 25", "CopperOre 1-1 22", "Clay 1-2 25", "Raw_Herring 1-1 20"),
				Sounds = S("idle", "wildlife/scarab/idle|0.4|1.6", "notice", "wildlife/scarab/charge|0.7|1.4", "hurt", "wildlife/scarab/stabbed|0.8|1.3", "die", "wildlife/scarab/stabbed|1|0.8+wildlife/pufferfish/pf_die|0.4|1", "step", "wildlife/rat_footstep|0.2|1.6", "act0", "weapons/bow/bow_draw|1|0.7", "hit0", "exploring/utopia/harpoon_impact|1|0.9+wildlife/pufferfish/pf_explode|0.4|1.4", "act1", "weapons/bow/bow_draw|0.8|1", "hit1", "exploring/utopia/harpoon_impact|0.7|1.3"),
			},
			new MonsterKind
			{
				Name = "StormJelly", Label = "Storm jelly", Water = true, Hint = "drifts and glows brighter and brighter, then sends out a shock all around - swim away in time",
				Length = 1.6f, Height = 2.4f, High = 0.56f, Low = 1.84f, Radius = 0.8f, Health = 45f, Walk = 0.7f, Run = 1.5f, Turn = 60f, Sight = 10f, Leash = 18f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Ball, From = 0f, To = 3.2f, Radius = 3.6f, Damage = 20f, Pause = 5f, Weight = 2f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Ball, From = 0f, To = 1.7f, Radius = 1.7f, Damage = 8f, Pause = 2.4f },
				},
				Loot = L("VineGoo 1-2", "ExplosiveGoo 1-1 60", "SeaVine 1-2 40", "SilverAlgae 1-2 40", "Raw_Herring 1-2 30", "Plastic 1-3 30", "Raw_Pomfret 1-1 18", "Battery 1-1 6"),
				Sounds = S("idle", "wildlife/pufferfish/pf_bubble|0.4|0.7", "notice", "exploring/temperence/selene/laser_sparks|0.4|0.8", "hurt", "wildlife/pufferfish/pf_stabbed|0.8|0.8", "die", "wildlife/pufferfish/pf_die|1|0.7", "act0", "wildlife/boss/boss_chargeup|0.5|1.6", "hit0", "exploring/obstacles/electricwater|1|1", "act1", "exploring/temperence/selene/laser_sparks|0.5|1", "hit1", "exploring/temperence/selene/laser_sparks|0.9|0.9"),
			},
			new MonsterKind
			{
				Name = "GiantOctopus", Label = "Giant octopus", Water = true, Hint = "spreads its arms and throws them round you, pulling you in; lets out a cloud of ink that stings as long as you swim in it",
				Length = 2.0f, Height = 1.8f, High = 0.9f, Low = 1.0f, Radius = 0.6f, Health = 90f, Walk = 1.1f, Run = 2.7f, Turn = 110f, Sight = 13f, Leash = 22f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Spot, From = 0f, To = 2.6f, Ahead = 1.5f, Radius = 1.05f, Damage = 18f, Pause = 3.2f, Weight = 2f, Locks = 0.35f, Push = -4f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Cloud, From = 0f, To = 5f, Ahead = 1.4f, Radius = 1.9f, Damage = 4f, Pause = 8f, Weight = 1.2f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.Ball, From = 0f, To = 2.2f, Radius = 2.1f, Damage = 9f, Pause = 6f, Weight = 1.5f, Push = 4f, Boss = true },
				},
				Loot = L("Raw_GenericMeat 2-4", "SeaVine 1-3 45", "ExplosiveGoo 1-1 40", "VineGoo 1-2 40", "Leather 1-1 25", "Raw_Pomfret 1-2 25", "Raw_Mackerel 1-1 20", "Glass 1-2 20", "Scrap 1-3 30", "SilverAlgae 1-1 18", "MetalOre 1-2 18"),
				Sounds = S("idle", "wildlife/pufferfish/pf_bubble|0.4|0.5", "notice", "wildlife/pufferfish/pf_expand|0.8|0.5", "hurt", "wildlife/pufferfish/pf_stabbed|0.9|0.6", "die", "wildlife/pufferfish/pf_die|1|0.5", "act0", "wildlife/pufferfish/pf_bubble|1|0.6+wildlife/anglerfish/af_swim|0.7|0.7", "hit0", "wildlife/anglerfish/af_bite|0.7|0.6+wildlife/shark/shark_splash|0.4|0.8", "act1", "wildlife/pufferfish/pf_expand|0.9|0.7", "hit1", "wildlife/pufferfish/pf_cloud|1|0.7", "act2", "wildlife/anglerfish/af_swim|1|0.6", "hit2", "weapons/machete|0.6|0.5+wildlife/pufferfish/pf_bubble|0.9|0.9"),
			},
			new MonsterKind
			{
				Name = "Swordfish", Label = "Swordfish", Water = true, Hint = "the fastest thing in the sea: hangs still with a beating tail, then darts straight ahead - and slashes with its sword up close",
				Length = 3.2f, Height = 0.8f, High = 0.62f, Low = 0.5f, Radius = 0.45f, Health = 55f, Walk = 2.0f, Run = 4.8f, Turn = 125f, Sight = 17f, Leash = 28f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 3.5f, To = 10f, Ahead = 1.5f, Radius = 0.6f, Damage = 23f, Pause = 4.5f, Weight = 2f, Locks = 0.35f, GoFrom = 1.0f, GoTo = 1.75f, GoSpeed = 14f, Push = 4f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 2.6f, Ahead = 1.5f, Radius = 0.7f, Damage = 12f, Pause = 2.2f, Locks = 0.5f, Push = 2f },
				},
				Loot = L("Raw_GenericMeat 1-3", "Raw_Mackerel 1-2 50", "Raw_Herring 1-3 45", "Leather 1-1 30", "SeaVine 1-2 30", "Raw_Pomfret 1-2 25", "Arrow_Metal 1-3 18", "SilverAlgae 1-1 15"),
				Sounds = S("idle", "wildlife/pufferfish/pf_bubble|0.3|1.1", "notice", "wildlife/anglerfish/af_swim|0.8|1.3", "hurt", "wildlife/shark/shark_stabbed|0.8|1.35", "die", "wildlife/shark/shark_stabbed|1|1.1", "act0", "wildlife/anglerfish/af_swim|1|1.5", "hit0", "wildlife/shark/shark_splash|0.7|1.3", "act1", "wildlife/anglerfish/af_swim|0.7|1.1", "hit1", "weapons/machete|0.9|1.1"),
			},
			new MonsterKind
			{
				Name = "SeaTurtle", Label = "Great sea turtle", Water = true, Hint = "slow and armoured: bites, and draws in its head to ram. Its shell takes half of every hit - go for the head",
				Length = 2.1f, Height = 0.8f, High = 0.4f, Low = 0.32f, Radius = 0.8f, Health = 110f, Walk = 1.0f, Run = 2.4f, Turn = 80f, Sight = 11f, Leash = 22f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Spot, From = 0f, To = 2.3f, Ahead = 1.35f, Radius = 0.65f, Damage = 18f, Pause = 2.6f, Weight = 1.5f, Locks = 0.45f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Dash, From = 2.5f, To = 6.5f, Ahead = 0.7f, Radius = 0.95f, Damage = 14f, Pause = 5f, Weight = 1.5f, Locks = 0.3f, GoFrom = 1.0f, GoTo = 2.0f, GoSpeed = 6.5f, Push = 8f },
				},
				Loot = L("Raw_GenericMeat 2-3", "SeaVine 1-4 65", "Leather 1-2 45", "Raw_Pomfret 1-1 20", "SilverAlgae 1-2 30", "Sand 1-3 30", "Stone 1-2 20", "Raw_Herring 1-1 20", "Scrap 1-2 20", "CopperOre 1-1 12"),
				Sounds = S("idle", "wildlife/pufferfish/pf_bubble|0.35|0.4", "notice", "wildlife/pufferfish/pf_bubble|0.9|0.45", "hurt", "crafting/hook_impact_reef|0.5|0.8+wildlife/pufferfish/pf_stabbed|0.5|0.5", "die", "wildlife/anglerfish/af_die|0.9|0.6", "act0", "wildlife/pufferfish/pf_bubble|0.9|0.6", "hit0", "wildlife/anglerfish/af_bite|1|0.75", "act1", "wildlife/pufferfish/pf_expand|0.6|0.5", "hit1", "wildlife/shark/shark_splash|0.7|0.7"),
			},
			new MonsterKind
			{
				Name = "SeaSerpent", Label = "Sea serpent", Water = true, Hint = "eight metres long with a red crest: draws back in bends and bites, races round in a ring and lashes out with its tail; as a boss it coils round you - hit it and it lets go",
				Length = 8.2f, Height = 1.0f, High = 0.72f, Low = 0.5f, Radius = 0.55f, Health = 95f, Walk = 1.6f, Run = 3.6f, Turn = 105f, Sight = 16f, Leash = 30f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 1.8f, To = 5f, Ahead = 0.95f, Radius = 0.6f, Damage = 20f, Pause = 3.2f, Weight = 2f, Locks = 0.35f, GoFrom = 0.95f, GoTo = 1.4f, GoSpeed = 9.5f, Push = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Ball, From = 0f, To = 3f, Radius = 2.75f, Damage = 14f, Pause = 5f, Weight = 1.3f, Push = 7f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.Coil, From = 1.5f, To = 6f, Radius = 1.05f, Damage = 8f, Pause = 11f, Weight = 1.8f, Locks = 0.35f, GoFrom = 1.15f, GoTo = 1.6f, Holds = SerpentMoves.HoldEnds, Boss = true },
					new MonsterAttack { Act = 3, Reach = MonsterReach.None, Pause = 3f, Weight = 0f, GoFrom = 0.1f, GoTo = 1.1f, GoSpeed = 4f },
				},
				Loot = L("Raw_GenericMeat 2-4", "Leather 1-3 60", "SeaVine 1-3 40", "Raw_Mackerel 1-2 30", "Raw_Pomfret 1-2 25", "SilverAlgae 1-2 30", "Scrap 1-3 30", "MetalOre 1-2 22", "CopperOre 1-2 20", "Glass 1-2 15", "TitaniumOre 1-1 6"),
				Sounds = S("idle", "wildlife/anglerfish/af_swim|0.4|0.5", "notice", "wildlife/bear/bear_roar|0.5|1.45+wildlife/anglerfish/af_swim|0.8|0.6", "hurt", "wildlife/shark/shark_stabbed|0.9|0.75", "die", "wildlife/shark/shark_stabbed|1|0.55+wildlife/anglerfish/af_die|0.7|0.6", "act0", "wildlife/anglerfish/af_swim|1|0.9+wildlife/pufferfish/pf_cloud|0.5|1.3", "hit0", "wildlife/anglerfish/af_bite|1|0.75+wildlife/shark/shark_splash|0.5|0.8", "act1", "wildlife/anglerfish/af_swim|1|0.55", "hit1", "weapons/machete|0.9|0.45+wildlife/shark/shark_splash|0.9|0.6", "act2", "wildlife/bear/bear_roar|0.55|1.3+wildlife/pufferfish/pf_expand|0.8|0.6", "hit2", "wildlife/pufferfish/pf_expand|1|0.5+wildlife/anglerfish/af_swim|0.7|0.5", "act3", "wildlife/anglerfish/af_stabbed|0.9|0.8+wildlife/pufferfish/pf_bubble|1|0.6"),
			},
			new MonsterKind
			{
				Name = "Ghost", Label = "Ghost", Ghostly = true, Hint = "drifts through walls and doors, and can hardly be seen until it strikes: it turns solid and wails a second before. Made for rooms: it needs only its spot on the floor, and with a trigger zone set it never leaves that zone",
				Length = 0.9f, Height = 1.9f, Mid = 1.25f, Radius = 0.4f, Health = 50f, Walk = 0.9f, Run = 2.7f, Turn = 260f, Sight = 12f, Leash = 12f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Arc, From = 0f, To = 2.7f, Radius = 1.9f, Angle = 80f, Damage = 10f, Pause = 3.4f, Weight = 1.4f, Locks = 0.38f, Push = 2f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Dash, From = 1.8f, To = 5.5f, Ahead = 0.3f, Radius = 0.6f, Damage = 12f, Pause = 4.6f, Weight = 1f, Locks = 0.32f, GoFrom = 0.95f, GoTo = 1.6f, GoSpeed = 9f },
				},
				Loot = L("Wool 1-1", "Rope 1-1 30", "Nail 1-2 25", "Scrap 1-1 15"),
				Sounds = S("idle", "char/lowbreath|0.5|0.6", "notice", "wildlife/whale/whale_idle|0.35|1.8", "hurt", "wildlife/llama/llama_distressed|0.45|0.6", "die", "wildlife/whale/whale_call|0.5|1.5+char/lowbreath|0.9|0.5", "act0", "wildlife/whale/whale_call|0.55|2.1", "hit0", "char/throw|0.8|0.55", "act1", "wildlife/whale/whale_call|0.55|2.4", "hit1", "char/throw|1|0.45", "shroud", "crafting/plant_plant|0.4|0.6"),
			},
			new MonsterKind
			{
				Name = "Banshee", Label = "Banshee", Ghostly = true, KeepsRoom = true, Great = true, Hint = "a boss for a hall: her wail runs out as a ring that throws you back (jump it, or stand behind something), plates, books and chairs fly at marked spots, and she glides straight across the room. She stays between the walls round her spot",
				Length = 1.3f, Height = 2.4f, Mid = 1.45f, Radius = 0.6f, Health = 480f, Walk = 0.8f, Run = 2.5f, Turn = 200f, Sight = 16f, Leash = 12f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Ring, From = 0f, To = 5f, Ahead = 6.5f, Radius = 0.55f, Damage = 14f, Pause = 7f, Weight = 1.5f, Push = 9f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Throw, From = 2.5f, To = 16f, Radius = 1.05f, Damage = 12f, Pause = 5f, Weight = 1.6f, Locks = 0.4f, Push = 3f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.Dash, From = 2f, To = 9f, Ahead = 0.4f, Radius = 0.8f, Damage = 18f, Pause = 5.5f, Weight = 1.3f, Locks = 0.35f, GoFrom = 0.95f, GoTo = 1.7f, GoSpeed = 12f, Push = 5f },
					new MonsterAttack { Act = 3, Reach = MonsterReach.Throw, From = 0f, To = 16f, Radius = 1.05f, Damage = 12f, Pause = 12f, Weight = 2f, Locks = 0.4f, Push = 3f, Boss = true },
				},
				Loot = L("Wool 2-3", "Rope 1-2 60", "Nail 2-4 50", "Scrap 1-3 40", "Flower_Blue 1-2 30"),
				Sounds = S("idle", "wildlife/whale/whale_idle|0.3|1.5", "notice", "wildlife/whale/whale_call|0.6|1.5", "hurt", "wildlife/llama/llama_distressed|0.6|0.75", "die", "wildlife/whale/whale_call|0.9|1.2+amb/wreck_creaks|0.7|1.2", "act0", "char/lowbreath|1|0.7", "hit0", "wildlife/whale/whale_call|1|1.9+wildlife/whale/whale_call|0.6|2.6", "act1", "raft/door/door_squeal|0.6|0.7", "hit1", "char/throw|0.9|0.8", "act2", "wildlife/whale/whale_call|0.6|2.2", "hit2", "char/throw|1|0.45", "act3", "wildlife/whale/whale_call|0.9|1.4+raft/door/door_squeal|0.7|0.6", "hit3", "char/throw|0.9|0.8",
					"plate", "coll/armor|0.8|1.6", "book", "coll/container|0.8|0.8", "chair", "wildlife/boss/boss_smash_barrel|0.7|1.1", "shroud", "crafting/plant_plant|0.4|0.6"),
			},
		}.Concat(MonsterKindsDeep.All).ToArray();

		/// <summary>Kinds that stand in no list: what they are is only in the spoiler docs of their storyline.</summary>
		public static readonly MonsterKind[] Quiet =
		{
			new MonsterKind
			{
				Name = "Q14", Label = "Black King", Hint = "", Secret = true, Great = true, Stages = 3,
				Length = 1.5f, Height = 3.3f, Mid = 1.55f, Radius = 0.72f, Health = 1400f, Walk = 1.2f, Run = 2.7f, Turn = 130f, Sight = 40f, Leash = 34f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Spot, From = 0f, To = 2.9f, Ahead = 2.15f, Radius = 1.05f, Damage = 38f, Pause = 3.4f, Weight = 2f, Locks = 0.42f, Push = 6f, Lift = 2f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.7f, Radius = 3.0f, Angle = 200f, Damage = 26f, Pause = 3.6f, Weight = 1.6f, Locks = 0.3f, Push = 8f, StageTo = 1 },
					new MonsterAttack { Act = 2, Reach = MonsterReach.Line, From = 2.4f, To = 13f, Ahead = 13f, Radius = 0.62f, Damage = 28f, Pause = 4f, Weight = 1.4f, Locks = 0.55f, Lift = 4f, StageTo = 1 },
					new MonsterAttack { Act = 3, Reach = MonsterReach.Line, From = 2.4f, To = 13f, Ahead = 13f, Radius = 0.62f, Damage = 28f, Pause = 4.4f, Weight = 1.3f, Locks = 0.6f, Lift = 4f, Stage = 2, Rays = 3, Spread = 24f },
					new MonsterAttack { Act = 4, Reach = MonsterReach.Landing, From = 3.2f, To = 9.5f, Radius = 1.35f, Damage = 34f, Pause = 5.5f, Weight = 1.3f, GoFrom = 0.72f, GoTo = 1.22f, Early = 0.35f, Push = 6f, Lift = 3f },
					new MonsterAttack { Act = 5, Reach = MonsterReach.Rain, From = 0f, To = 40f, Radius = 0.62f, Damage = 22f, Pause = 9f, Weight = 1f, Stage = 2, Blind = true, Push = 2f },
					new MonsterAttack { Act = 6, Reach = MonsterReach.Line, From = 0f, To = 9f, Ahead = 13f, Radius = 0.62f, Damage = 28f, Pause = 6f, Weight = 1.2f, Locks = 0.6f, Lift = 4f, Stage = 2, Rays = 4, Spread = 90f },
					new MonsterAttack { Act = 7, Reach = MonsterReach.Cells, From = 0f, To = 40f, Damage = 32f, Pause = 13f, Weight = 1.6f, Stage = 3, Blind = true, Lift = 4f },
					new MonsterAttack { Act = 8, Reach = MonsterReach.Ring, From = 0f, To = 5f, Ahead = 9f, Radius = 0.55f, Damage = 20f, Pause = 5.5f, Weight = 1.3f, Stage = 3, Push = 5f, Lift = 4f },
					new MonsterAttack { Act = 9, Reach = MonsterReach.Ring, To = 99f, Ahead = 9f, Radius = 0.55f, Damage = 16f, Weight = 0f, Push = 5f, Lift = 4f },
					new MonsterAttack { Act = 10, Reach = MonsterReach.Arc, From = 0f, To = 2.7f, Radius = 3.0f, Angle = 200f, Damage = 24f, Pause = 4.2f, Weight = 1.7f, Locks = 0.3f, Push = 6f, Stage = 2 },
				},
				Loot = L("TitaniumIngot 2-3", "Stone 4-7", "ExplosiveGoo 2-3", "TitaniumOre 2-4 80", "MetalOre 2-4 60", "CopperOre 2-3 50"),
				Sounds = S("idle", "wildlife/boss/boss_rumble|0.35|0.8", "notice", "wildlife/boss/boss_rumble|1|0.8", "hurt", "crafting/hook_impact_reef|1|0.5", "die", "wildlife/boss/boss_smash_pillar|1|0.8+coll/stoneground|1|0.45", "step", "coll/stoneground|0.55|0.5", "crack", "wildlife/boss/boss_smash_pillar|0.9|1.1+crafting/hook_impact_reef|1|0.4",
					"act0", "char/throw|0.8|0.45", "hit0", "wildlife/boss/boss_smash_static|0.9|0.9+coll/stoneground|1|0.6", "act1", "char/throw|0.9|0.5", "hit1", "char/throw|1|0.6", "land1", "coll/armor|0.9|0.7", "act2", "wildlife/alfa/pull_stone|1|0.7", "hit2", "wildlife/boss/boss_smash_static|0.6|1.1", "act3", "wildlife/alfa/pull_stone|1|0.6", "hit3", "wildlife/boss/boss_smash_static|0.7|1",
					"act4", "wildlife/alfa/pull_stone|1|0.9", "hit4", "wildlife/boss/boss_smash_static|1|0.7+coll/stoneground|1|0.5", "act5", "wildlife/bear/bear_roar|0.8|0.42", "piece", "coll/stoneground|0.9|0.8", "act6", "wildlife/alfa/pull_stone|1|0.8", "hit6", "wildlife/boss/boss_smash_static|0.9|0.9", "act7", "wildlife/boss/boss_rumble|1|0.6", "hit7", "coll/stoneground|1|0.5", "cells", "wildlife/boss/boss_smash_static|0.8|1.2",
					"act8", "wildlife/bear/bear_roar|0.6|0.45", "hit8", "wildlife/boss/boss_smash_static|0.9|0.75", "act9", "wildlife/boss/boss_rumble|1|1.1", "hit9", "wildlife/bear/bear_roar|1|0.4+wildlife/boss/boss_smash_static|0.7|0.7", "act10", "char/throw|0.9|0.5", "hit10", "char/throw|1|0.6", "land10", "coll/armor|0.9|0.7", "land0", "coll/armor|0.9|0.6"),
			},
		};

		/// <summary>Sounds: what for, then Raft's sounds as "event|volume|pitch" (several joined with +).</summary>
		static Dictionary<string, string> S(params string[] pairs)
		{
			var d = new Dictionary<string, string>();
			for (int i = 0; i + 1 < pairs.Length; i += 2) d[pairs[i]] = string.Join("+", pairs[i + 1].Split('+').Select(x => "event:/" + x).ToArray());
			return d;
		}

		/// <summary>Loot as "Item from-to chance", or "Item count" for what is always there.</summary>
		static MonsterLoot[] L(params string[] what)
		{
			return what.Select(w =>
			{
				string[] p = w.Split(' '), n = p[1].Split('-');
				return new MonsterLoot { Item = p[0], From = int.Parse(n[0]), To = int.Parse(n[n.Length - 1]), Chance = p.Length > 2 ? int.Parse(p[2]) : 100 };
			}).ToArray();
		}

		/// <summary>The most different things one body gives.</summary>
		public const int MostLoot = 6;

		/// <summary>
		/// What one body gives: what is always there, then a throw for each of the rest, in any order. The same seed gives the same
		/// loot, so every player finds the same on it.
		/// </summary>
		public static List<KeyValuePair<string, int>> RollLoot(MonsterKind kind, uint seed)
		{
			// (the numbers come one after the other: mixed well, or neighbours would give the same)
			uint h = 2166136261; foreach (char c in kind.Name) h = (h ^ c) * 16777619; h ^= seed * 2654435761u;
			Func<int, int> next = n => { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (int)((h >> 3) % (uint)n); };
			if (h == 0) h = 1; next(2); next(2);
			var got = new List<KeyValuePair<string, int>>(); var maybe = new List<MonsterLoot>();
			foreach (MonsterLoot l in kind.Loot) if (l.Chance >= 100) got.Add(new KeyValuePair<string, int>(l.Item, l.From + next(l.To - l.From + 1))); else maybe.Insert(next(maybe.Count + 1), l);
			foreach (MonsterLoot l in maybe) if (got.Count < MostLoot && next(100) < l.Chance) got.Add(new KeyValuePair<string, int>(l.Item, l.From + next(l.To - l.From + 1)));
			// (what is only there now and then isn't always the last of it)
			for (int i = got.Count - 1; i > 1; i--) { int j = 1 + next(i); KeyValuePair<string, int> s = got[i]; got[i] = got[j]; got[j] = s; }
			return got;
		}

		static readonly Dictionary<string, MonsterKind> byName = new Dictionary<string, MonsterKind>(StringComparer.OrdinalIgnoreCase);

		static MonsterKinds()
		{
			for (int i = 0; i < All.Length; i++) { All[i].Index = (byte)i; byName[All[i].Name] = All[i]; }
			for (int i = 0; i < Quiet.Length; i++) { Quiet[i].Index = (byte)(200 + i); byName[Quiet[i].Name] = Quiet[i]; }
		}

		/// <summary>A monster by its name, its object name (Creature_GiantCrab) or its label; null: none.</summary>
		public static MonsterKind Of(string name)
		{
			if (string.IsNullOrEmpty(name)) return null;
			if (name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) name = name.Substring(Prefix.Length);
			MonsterKind k;
			return byName.TryGetValue(name, out k) ? k : All.Concat(Quiet).FirstOrDefault(m => string.Equals(m.Label, name, StringComparison.OrdinalIgnoreCase));
		}

		public static MonsterKind At(int index) { return index >= 200 && index < 200 + Quiet.Length ? Quiet[index - 200] : index >= 0 && index < All.Length ? All[index] : null; }
	}
}
