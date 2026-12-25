using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>What an attack hits: a spot in front, an arc in front, a line that runs ahead over the ground, a ring that runs out
	/// over the ground (jump over it), everything in the way of a dash, a spot marked beforehand that the monster or its rock lands
	/// on, a cloud that stays, a ball around it (water), or nothing (a rest).</summary>
	public enum MonsterReach { Spot, Arc, Line, Ring, Dash, Landing, Throw, Cloud, Ball, None }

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
	}

	/// <summary>One of the mod's own monsters: its numbers. The model is monsters\Name.mon, the movements MonsterMovesOf.Make(Name).</summary>
	public sealed class MonsterKind
	{
		public string Name, Label, Hint; public byte Index;
		public bool Water;
		/// <summary>Stays where it is (a plant).</summary>
		public bool Rooted;
		/// <summary>Sleeps or hides until a player is this near (0: always awake).</summary>
		public float Wakes;
		/// <summary>Doesn't move while a player looks at it.</summary>
		public bool Shy;
		public float Length, Height, Radius;
		/// <summary>The model over and under its own point: those in the water are built round it, the others stand on it (Mid: where to aim, 0: half its height).</summary>
		public float Mid, High, Low;
		public float Middle { get { return Water ? 0f : Mid > 0f ? Mid : Height * 0.5f; } }
		public float Health, Walk, Run, Turn = 200f;
		/// <summary>How far it sees a player, and how far from its home it follows one.</summary>
		public float Sight = 14f, Leash = 30f;
		public MonsterAttack[] Attacks;
		/// <summary>What the body gives, one per take: item and how many.</summary>
		public KeyValuePair<string, int>[] Loot;
		/// <summary>Raft's sounds: idle, notice, hurt, die, step and the acts (act0, hit0...), each "event|volume|pitch".</summary>
		public Dictionary<string, string> Sounds = new Dictionary<string, string>();
		public ContentCatalog.Movement Moves { get { return Water ? ContentCatalog.Movement.Water : ContentCatalog.Movement.Land; } }
		public float HardestHit { get { return Attacks.Max(a => a.Damage); } }
	}

	/// <summary>
	/// The mod's own monsters (ten for land, three for water), each with its place among Raft's animals (the table is in
	/// _ProjectDocs/plans/monsters/MONSTERS.md: Raft's own numbers were read out of the running game with CIMonsterTable).
	/// </summary>
	public static class MonsterKinds
	{
		public const string Prefix = "Creature_";
		public static readonly MonsterKind[] All =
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
				Loot = L("Raw_GenericMeat", 2, "Raw_GenericMeat", 1, "Scrap", 2, "Sand", 2),
				Sounds = S("idle", "wildlife/scarab/idle|0.8|0.6", "notice", "wildlife/scarab/charge|1|0.55", "hurt", "crafting/hook_impact_reef|0.7|0.9+wildlife/scarab/stabbed|0.8|0.6", "die", "wildlife/scarab/stabbed|1|0.42+coll/armor|0.7|0.7", "step", "wildlife/scarab/footstep|0.5|0.7", "act0", "wildlife/scarab/jump|0.9|0.5", "hit0", "wildlife/boss/boss_smash_static|0.5|1.2+wildlife/bear/bear_stomp|0.9|0.9", "act1", "wildlife/scarab/melee|1|0.55", "hit1", "crafting/axe_impact|0.5|0.7"),
			},
			new MonsterKind
			{
				Name = "TinLion", Label = "Tin lion", Hint = "a clockwork lion: winds up and charges straight ahead. After a few attacks its spring runs down - then every hit counts double",
				Length = 2.3f, Height = 1.7f, Radius = 0.6f, Health = 90f, Walk = 1.6f, Run = 6.0f, Turn = 230f, Sight = 16f, Leash = 34f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 4f, To = 10.5f, Ahead = 0.9f, Radius = 0.95f, Damage = 20f, Pause = 5f, Weight = 2f, Locks = 0.25f, GoFrom = 1.05f, GoTo = 2.25f, GoSpeed = 9f, Push = 9f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.2f, Radius = 2.3f, Angle = 80f, Damage = 15f, Pause = 1.8f, Locks = 0.2f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.None, To = 99f, Weight = 0f },
				},
				Loot = L("Scrap", 3, "Bolt", 1, "Scrap", 2, "Hinge", 1),
				Sounds = S("idle", "wildlife/robotbutler/robotbutler_idle02|0.5|0.8", "notice", "exploring/obstacles/varuna/trap_metal_reset|0.8|1.1", "hurt", "wildlife/robotbutler/robotbutler_takedamage|0.9|0.85", "die", "wildlife/robotbutler/robotbutler_ko|1|0.8+exploring/utopia/metal_putdown|0.8|0.7", "step", "exploring/utopia/metal_pickup|0.25|1.3", "act0", "exploring/obstacles/varuna/trap_metal_reset|1|0.9", "hit0", "exploring/obstacles/varuna/trap_metal_swing|0.9|0.9", "act1", "raft/door/door_squeal|0.4|1.6", "hit1", "crafting/hammer_impact|0.7|1.2", "act2", "wildlife/robotbutler/robotbutler_reboot|1|0.7"),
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
				Loot = L("Raw_GenericMeat", 3, "Wool", 2, "Leather", 2, "Raw_GenericMeat", 2),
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
				Loot = L("VineGoo", 2, "Thatch", 3, "VineGoo", 1),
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
				Loot = L("Stone", 5, "MetalOre", 2, "Stone", 4, "CopperOre", 2),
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
				Loot = L("Raw_GenericMeat", 1, "VineGoo", 1),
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
				Loot = L("Feather", 2, "ExplosivePowder", 1),
				Sounds = S("idle", "wildlife/seagull/seagull_wingflap|0.4|0.7", "flap", "wildlife/seagull/seagull_wingflap|0.16|0.75", "notice", "wildlife/stonebird/sb_wingflap|0.7|1.2", "hurt", "wildlife/scarab/stabbed|0.7|1.5", "die", "wildlife/scarab/stabbed|0.9|0.9+wildlife/seagull/seagull_wingflap|0.6|0.6", "act0", "wildlife/pufferfish/pf_expand|0.6|1.3", "hit0", "wildlife/whale/whale_spray|0.4|1.6", "act1", "wildlife/stonebird/sb_wingflap|1|1.3", "hit1", "wildlife/seagull/seagull_wingflap|1|0.8"),
			},
			new MonsterKind
			{
				Name = "ChessKnight", Label = "Chess knight", Hint = "a carved knight as tall as a man: hops after you and leaps onto the square you stood on - step off it",
				Length = 1.2f, Height = 2.2f, Radius = 0.6f, Health = 120f, Walk = 1.4f, Run = 3.3f, Turn = 200f, Sight = 15f, Leash = 30f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Landing, From = 2.5f, To = 7f, Radius = 1.25f, Damage = 25f, Pause = 4.2f, Weight = 2f, Locks = 0.55f, GoFrom = 0.67f, GoTo = 1.2f, Push = 6f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.1f, Radius = 2.2f, Angle = 80f, Damage = 15f, Pause = 2.2f, Locks = 0.25f, Push = 5f },
				},
				Loot = L("Plank", 4, "Scrap", 2, "Plank", 3),
				Sounds = S("idle", "exploring/utopia/wood_pickup|0.3|0.7", "notice", "exploring/utopia/wood_putdown|0.9|0.6", "hurt", "crafting/axe_impact|0.9|0.8", "die", "crafting/scarecrow_break|1|0.8+exploring/obstacles/door_breakopen|0.7|0.8", "step", "exploring/utopia/wood_putdown|0.5|0.7", "act0", "raft/chest/chest_squeal|0.7|0.8", "land0", "wildlife/bear/bear_stomp|1|0.9+exploring/utopia/drawbridge/drawbridge_land|0.5|1.2", "act1", "raft/chest/chest_squeal|0.5|1.2", "hit1", "crafting/hammer_impact|0.9|0.7"),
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
				Loot = L("Thatch", 4, "Rope", 1, "Thatch", 3),
				Sounds = S("idle", "crafting/plant_harvest|0.25|0.8", "notice", "raft/door/door_squeal|0.5|0.6", "hurt", "crafting/plant_harvest|0.9|0.7", "die", "crafting/scarecrow_break|1|0.9", "step", "crafting/plant_plant|0.3|1.1", "act0", "crafting/plant_harvest|0.6|0.6", "hit0", "weapons/machete|0.9|0.8", "act1", "wildlife/hyena/laugh|0.6|0.55", "hit1", "weapons/machete|1|0.7"),
			},
			new MonsterKind
			{
				Name = "ChestMimic", Label = "Snapping chest", Wakes = 3f, Hint = "looks like a chest until someone reaches for it: leaps, and lashes out with its tongue. Good things inside",
				Length = 1.1f, Height = 1.0f, Radius = 0.55f, Health = 70f, Walk = 1.5f, Run = 3.9f, Turn = 260f, Sight = 11f, Leash = 22f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Landing, From = 2f, To = 4.8f, Radius = 0.95f, Damage = 20f, Pause = 3.4f, Weight = 1.5f, Locks = 0.4f, GoFrom = 0.66f, GoTo = 1.06f, Push = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Line, From = 0f, To = 3f, Ahead = 3.1f, Radius = 0.5f, Damage = 10f, Pause = 2.2f, Locks = 0.4f },
				},
				Loot = L("Scrap", 3, "MetalOre", 2, "TitaniumOre", 1, "Bolt", 1),
				Sounds = S("notice", "raft/chest/chest_open|1|0.8+wildlife/hyena/attack|0.5|0.7", "hurt", "crafting/axe_impact|0.8|1.1", "die", "crafting/scarecrow_break|0.9|1.1+raft/chest/chest_close|1|0.7", "step", "exploring/utopia/wood_putdown|0.4|1.2", "act0", "raft/chest/chest_squeal|1|1", "land0", "raft/chest/chest_close|1|0.8+wildlife/bear/bear_land|0.5|1.2", "act1", "raft/chest/chest_open|0.9|1.2", "hit1", "wildlife/pufferfish/pf_bubble|0.7|1.4+weapons/machete|0.4|1.4"),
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
				Loot = L("Raw_GenericMeat", 2, "ExplosiveGoo", 1, "Raw_GenericMeat", 1),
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
				Loot = L("Raw_GenericMeat", 2, "Scrap", 1),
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
				Loot = L("ExplosiveGoo", 1, "VineGoo", 1),
				Sounds = S("idle", "wildlife/pufferfish/pf_bubble|0.4|0.7", "notice", "exploring/temperence/selene/laser_sparks|0.4|0.8", "hurt", "wildlife/pufferfish/pf_stabbed|0.8|0.8", "die", "wildlife/pufferfish/pf_die|1|0.7", "act0", "wildlife/boss/boss_chargeup|0.5|1.6", "hit0", "exploring/obstacles/electricwater|1|1", "act1", "exploring/temperence/selene/laser_sparks|0.5|1", "hit1", "exploring/temperence/selene/laser_sparks|0.9|0.9"),
			},
		};

		/// <summary>Sounds: what for, then Raft's sounds as "event|volume|pitch" (several joined with +).</summary>
		static Dictionary<string, string> S(params string[] pairs)
		{
			var d = new Dictionary<string, string>();
			for (int i = 0; i + 1 < pairs.Length; i += 2) d[pairs[i]] = string.Join("+", pairs[i + 1].Split('+').Select(x => "event:/" + x).ToArray());
			return d;
		}

		static KeyValuePair<string, int>[] L(params object[] pairs)
		{
			var l = new KeyValuePair<string, int>[pairs.Length / 2];
			for (int i = 0; i < l.Length; i++) l[i] = new KeyValuePair<string, int>((string)pairs[2 * i], (int)pairs[2 * i + 1]);
			return l;
		}

		static readonly Dictionary<string, MonsterKind> byName = new Dictionary<string, MonsterKind>(StringComparer.OrdinalIgnoreCase);

		static MonsterKinds()
		{
			for (int i = 0; i < All.Length; i++) { All[i].Index = (byte)i; byName[All[i].Name] = All[i]; }
		}

		/// <summary>A monster by its name, its object name (Creature_GiantCrab) or its label; null: none.</summary>
		public static MonsterKind Of(string name)
		{
			if (string.IsNullOrEmpty(name)) return null;
			if (name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) name = name.Substring(Prefix.Length);
			MonsterKind k;
			return byName.TryGetValue(name, out k) ? k : All.FirstOrDefault(m => string.Equals(m.Label, name, StringComparison.OrdinalIgnoreCase));
		}

		public static MonsterKind At(int index) { return index >= 0 && index < All.Length ? All[index] : null; }
	}
}
