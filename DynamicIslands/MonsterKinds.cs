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
					new MonsterAttack { Act = 0, Reach = MonsterReach.Spot, From = 0.8f, To = 3.4f, Ahead = 2.2f, Radius = 1.35f, Damage = 30f, Pause = 3.2f, Weight = 2f, Locks = 0.42f, Push = 5f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.6f, Radius = 2.8f, Angle = 190f, Damage = 20f, Pause = 4f, Push = 7f, Lift = 2f },
				},
				Loot = L("Raw_GenericMeat", 2, "Raw_GenericMeat", 1, "Scrap", 2, "Sand", 2),
			},
			new MonsterKind
			{
				Name = "TinLion", Label = "Tin lion", Hint = "a clockwork lion: winds up and charges straight ahead. After a few attacks its spring runs down - then every hit counts double",
				Length = 2.3f, Height = 1.7f, Radius = 0.6f, Health = 90f, Walk = 1.6f, Run = 5.0f, Turn = 230f, Sight = 16f, Leash = 34f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 4f, To = 11f, Ahead = 0.9f, Radius = 0.95f, Damage = 25f, Pause = 5f, Weight = 2f, Locks = 0.25f, GoFrom = 1.05f, GoTo = 2.25f, GoSpeed = 9f, Push = 9f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.2f, Radius = 2.3f, Angle = 80f, Damage = 16f, Pause = 1.8f, Locks = 0.2f },
					new MonsterAttack { Act = 2, Reach = MonsterReach.None, To = 99f, Weight = 0f },
				},
				Loot = L("Scrap", 3, "Bolt", 1, "Scrap", 2, "Hinge", 1),
			},
			new MonsterKind
			{
				Name = "Frosthorn", Label = "Frosthorn", Hint = "a shaggy beast with ice on its back: stamps up a line of ice spikes, and tosses anyone who stands close",
				Length = 3.0f, Height = 2.3f, Radius = 0.9f, Health = 150f, Walk = 1.2f, Run = 3.6f, Turn = 110f, Sight = 15f, Leash = 30f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Line, From = 3f, To = 9f, Ahead = 9f, Radius = 0.9f, Damage = 25f, Pause = 4.5f, Weight = 1.5f, Locks = 0.45f, Push = 2f, Lift = 4f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.7f, Radius = 2.9f, Angle = 90f, Damage = 25f, Pause = 2.6f, Locks = 0.25f, Push = 9f, Lift = 5f },
				},
				Loot = L("Raw_GenericMeat", 3, "Wool", 2, "Leather", 2, "Raw_GenericMeat", 2),
			},
			new MonsterKind
			{
				Name = "Snapvine", Label = "Snapvine", Rooted = true, Wakes = 6f, Hint = "a plant that looks shut until someone comes near: whips with its vines and bites. It can't leave its spot",
				Length = 2.0f, Height = 1.9f, Radius = 0.7f, Health = 60f, Turn = 140f, Sight = 7f, Leash = 9f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Arc, From = 1.2f, To = 3.3f, Radius = 3.5f, Angle = 70f, Damage = 14f, Pause = 1.8f, Weight = 1.5f, Locks = 0.3f, Push = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 2.3f, Ahead = 1.5f, Radius = 1.05f, Damage = 22f, Pause = 2.6f, Locks = 0.3f },
				},
				Loot = L("VineGoo", 2, "Thatch", 3, "VineGoo", 1),
			},
			new MonsterKind
			{
				Name = "StoneGiant", Label = "Stone giant", Wakes = 8f, Hint = "lies there as a heap of rocks until someone comes near: throws boulders at a spot you can see marked, and pounds the ground - jump over the wave",
				Length = 1.8f, Height = 3.0f, Radius = 0.9f, Health = 200f, Walk = 1.1f, Run = 2.2f, Turn = 90f, Sight = 18f, Leash = 28f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Throw, From = 5f, To = 18f, Radius = 1.7f, Damage = 30f, Pause = 4.5f, Weight = 1.5f, Locks = 0.1f, Push = 6f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Ring, From = 0f, To = 4.2f, Ahead = 6f, Radius = 0.55f, Damage = 25f, Pause = 3.2f, Weight = 2f, Push = 5f, Lift = 4f },
				},
				Loot = L("Stone", 5, "MetalOre", 2, "Stone", 4, "CopperOre", 2),
			},
			new MonsterKind
			{
				Name = "CaveCrawler", Label = "Cave crawler", Hint = "a long crawler of the dark: rears up, then lunges. Quick and thin-shelled",
				Length = 2.8f, Height = 0.7f, Radius = 0.45f, Health = 35f, Walk = 1.7f, Run = 4.4f, Turn = 260f, Sight = 11f, Leash = 24f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 2f, To = 4.2f, Ahead = 0.6f, Radius = 0.7f, Damage = 16f, Pause = 3f, Weight = 1.5f, Locks = 0.3f, GoFrom = 0.92f, GoTo = 1.28f, GoSpeed = 9f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 1.9f, Ahead = 1.1f, Radius = 0.8f, Damage = 10f, Pause = 1.4f, Locks = 0.15f },
				},
				Loot = L("Raw_GenericMeat", 1, "VineGoo", 1),
			},
			new MonsterKind
			{
				Name = "DuskMoth", Label = "Dusk moth", Hint = "flutters over the ground: shakes off a cloud of dust that stings as long as you stand in it, and swoops",
				Length = 1.4f, Height = 2.4f, Radius = 0.5f, Health = 40f, Walk = 1.8f, Run = 3.8f, Turn = 200f, Sight = 14f, Leash = 28f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Cloud, From = 0f, To = 5.5f, Ahead = 1.6f, Radius = 2.1f, Damage = 5f, Pause = 7f, Weight = 1.2f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Dash, From = 1f, To = 5f, Ahead = 0.4f, Radius = 0.9f, Damage = 14f, Pause = 3.2f, Weight = 1.5f, Locks = 0.35f, GoFrom = 0.95f, GoTo = 1.6f, GoSpeed = 7f },
				},
				Loot = L("Feather", 2, "ExplosivePowder", 1),
			},
			new MonsterKind
			{
				Name = "ChessKnight", Label = "Chess knight", Hint = "a carved knight as tall as a man: hops after you and leaps onto the square you stood on - step off it",
				Length = 1.2f, Height = 2.2f, Radius = 0.6f, Health = 120f, Walk = 1.4f, Run = 3.3f, Turn = 200f, Sight = 15f, Leash = 30f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Landing, From = 2.5f, To = 7f, Radius = 1.45f, Damage = 30f, Pause = 4.2f, Weight = 2f, Locks = 0.55f, GoFrom = 0.67f, GoTo = 1.2f, Push = 6f, Lift = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.1f, Radius = 2.2f, Angle = 80f, Damage = 18f, Pause = 2.2f, Locks = 0.25f, Push = 5f },
				},
				Loot = L("Plank", 4, "Scrap", 2, "Plank", 3),
			},
			new MonsterKind
			{
				Name = "StrawMan", Label = "Straw man", Shy = true, Hint = "stands still while someone looks at it - and comes nearer when nobody does",
				Length = 0.8f, Height = 2.1f, Radius = 0.4f, Health = 55f, Walk = 1.5f, Run = 4.6f, Turn = 300f, Sight = 18f, Leash = 36f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Arc, From = 0f, To = 2.0f, Radius = 2.2f, Angle = 100f, Damage = 20f, Pause = 2.2f, Weight = 2f, Locks = 0.25f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Arc, From = 0f, To = 2.6f, Radius = 2.4f, Angle = 360f, Damage = 12f, Pause = 6f, Boss = true, GoFrom = 0.95f, GoTo = 1.7f, GoSpeed = 2.6f, Push = 3f },
				},
				Loot = L("Thatch", 4, "Rope", 1, "Thatch", 3),
			},
			new MonsterKind
			{
				Name = "ChestMimic", Label = "Snapping chest", Wakes = 3f, Hint = "looks like a chest until someone reaches for it: leaps, and lashes out with its tongue. Good things inside",
				Length = 1.1f, Height = 1.0f, Radius = 0.55f, Health = 70f, Walk = 1.5f, Run = 3.9f, Turn = 260f, Sight = 11f, Leash = 22f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Landing, From = 2f, To = 4.8f, Radius = 1.15f, Damage = 24f, Pause = 3.4f, Weight = 1.5f, Locks = 0.4f, GoFrom = 0.66f, GoTo = 1.06f, Push = 3f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Line, From = 0f, To = 3f, Ahead = 3.1f, Radius = 0.5f, Damage = 14f, Pause = 2.2f, Locks = 0.25f },
				},
				Loot = L("Scrap", 3, "MetalOre", 2, "TitaniumOre", 1, "Bolt", 1),
			},
			new MonsterKind
			{
				Name = "GulperEel", Label = "Lantern eel", Water = true, Hint = "a deep-sea eel with lights along its sides: when they go out, it strikes",
				Length = 4.0f, Height = 0.8f, Radius = 0.6f, Health = 80f, Walk = 1.6f, Run = 4.0f, Turn = 130f, Sight = 16f, Leash = 26f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Dash, From = 2.5f, To = 8f, Ahead = 0.4f, Radius = 0.95f, Damage = 25f, Pause = 4.5f, Weight = 2f, Locks = 0.35f, GoFrom = 1.12f, GoTo = 1.75f, GoSpeed = 10f, Push = 4f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 1.9f, Ahead = 0.9f, Radius = 0.9f, Damage = 14f, Pause = 1.7f, Locks = 0.2f },
				},
				Loot = L("Raw_GenericMeat", 2, "ExplosiveGoo", 1, "Raw_GenericMeat", 1),
			},
			new MonsterKind
			{
				Name = "MantisShrimp", Label = "Hammer shrimp", Water = true, Hint = "cocks its two hammers and punches: keep to its sides",
				Length = 2.2f, Height = 0.8f, Radius = 0.6f, Health = 70f, Walk = 1.4f, Run = 3.4f, Turn = 150f, Sight = 12f, Leash = 22f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Spot, From = 0f, To = 2.5f, Ahead = 1.6f, Radius = 0.95f, Damage = 28f, Pause = 2.8f, Weight = 2f, Locks = 0.35f, Push = 9f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Spot, From = 0f, To = 2.5f, Ahead = 1.6f, Radius = 0.95f, Damage = 12f, Pause = 5f, Locks = 0.3f, Boss = true, Push = 2f },
				},
				Loot = L("Raw_GenericMeat", 2, "Scrap", 1),
			},
			new MonsterKind
			{
				Name = "StormJelly", Label = "Storm jelly", Water = true, Hint = "drifts and glows brighter and brighter, then sends out a shock all around - swim away in time",
				Length = 1.6f, Height = 2.4f, Radius = 0.8f, Health = 45f, Walk = 0.7f, Run = 1.5f, Turn = 60f, Sight = 10f, Leash = 18f,
				Attacks = new[]
				{
					new MonsterAttack { Act = 0, Reach = MonsterReach.Ball, From = 0f, To = 3.2f, Radius = 3.6f, Damage = 25f, Pause = 5f, Weight = 2f },
					new MonsterAttack { Act = 1, Reach = MonsterReach.Ball, From = 0f, To = 1.7f, Radius = 1.7f, Damage = 10f, Pause = 2.4f },
				},
				Loot = L("ExplosiveGoo", 1, "VineGoo", 1),
			},
		};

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
