using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>What only the ten big sea monsters need to know of themselves (metres at size 1).</summary>
	public sealed class DeepSea
	{
		/// <summary>The sea is at least this deep wherever it goes; it turns back before shallower water.</summary>
		public float Water = 6f;
		/// <summary>How far its body goes before and behind its own point; how far off it circles a player while it rests between two attacks.</summary>
		public float Nose = 2f, Tail = 3f, Ring = 7f;
		/// <summary>1 medium, 2 hard (quicker with less than half its health), 3 very hard (then it also does something new).</summary>
		public int Tier = 1;
		/// <summary>It walks on the sea floor.</summary>
		public bool Crawls;
		/// <summary>What a hit from its front and from behind counts; and while it has shut itself in.</summary>
		public float Front = 1f, Back = 1f, Shut = 1f;
	}

	/// <summary>
	/// The ten big sea monsters: each guards something of its own (DeepGear.cs: a pair of flippers or an oxygen tank that is only won, never made; a decoration; meat).
	/// Real animals, of today and long ago, four to nine metres long. Their models are made with tools/monsters (Models/*.cs), how they move and where
	/// they hit is in MonsterMovesDeep*.cs, what they do in MonsterBrainDeep.cs, what one sees and feels of it in MonsterFxDeep.cs.
	/// </summary>
	public static class MonsterKindsDeep
	{
		/// <summary>Raft's sounds by what they are for; "a+b": both.</summary>
		static Dictionary<string, string> S(params string[] pairs)
		{
			var d = new Dictionary<string, string>();
			for (int i = 0; i + 1 < pairs.Length; i += 2) d[pairs[i]] = string.Join("+", pairs[i + 1].Split('+').Select(x => "event:/" + x).ToArray());
			return d;
		}

		/// <summary>The attacks in the order of the animal's forms (MonsterMovesDeep), each with how hard it hits: damage, the rest after it, how often, push.</summary>
		static MonsterAttack[] Blows(string name, params float[][] n)
		{
			DeepBlow[] forms = DeepMovesOf.Forms(name); var all = new MonsterAttack[forms.Length];
			for (int i = 0; i < forms.Length; i++)
			{
				DeepBlow f = forms[i]; float[] h = i < n.Length ? n[i] : new float[0]; Func<int, float, float> at = (k, or) => k < h.Length ? h[k] : or;
				all[i] = new MonsterAttack
				{
					Act = i, Boss = f.Rage, Reach = f.Shape == DeepShape.Dash ? MonsterReach.Dash : f.Shape == DeepShape.Ring ? MonsterReach.Ring : f.Shape == DeepShape.Wave ? MonsterReach.Line : f.Shape == DeepShape.Grab ? MonsterReach.Coil : f.Shape == DeepShape.Ink ? MonsterReach.Cloud : f.Shape == DeepShape.Rest ? MonsterReach.None : MonsterReach.Spot,
					From = f.From, To = f.To, Locks = f.Locks, GoFrom = f.GoFrom, GoTo = f.GoTo, GoSpeed = f.GoSpeed, Ahead = f.Ahead, Radius = f.Radius, Holds = f.Holds, Away = f.Away, Deep = f,
					Damage = at(0, 0f), Pause = at(1, 3f), Weight = at(2, 1f), Push = at(3, 0f)
				};
			}
			return all;
		}
		static float[] N(params float[] n) { return n; }

		public static readonly MonsterKind[] All =
		{
			new MonsterKind
			{
				Name = "ColossalSquid", Label = "Colossal squid", Water = true, Deep = new DeepSea { Tier = 3, Water = 9f, Nose = 3f, Tail = 3.3f, Ring = 7f, Front = 0.5f, Back = 1.15f },
				Hint = "folds its two long tentacles back, then shoots them out: whoever they catch is held and bitten until somebody hits it. Squirts ink and is gone backwards; close by, its arms close round you. Once it is badly hurt it spreads both tentacles and whirls round: swim up or down",
				Length = 8f, Height = 1.1f, Radius = 0.6f, High = 0.60f, Low = 0.60f, Health = 650f, Walk = 1.5f, Run = 3.9f, Turn = 105f, Sight = 19f, Leash = 34f,
				Attacks = Blows("ColossalSquid", N(10f, 8f, 1.5f), N(0f, 2f, 0f), N(1f, 18f, 0.6f), N(37f, 4f, 1.6f, 5f), N(40f, 8f, 2.2f, 7f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/whale/whale_spray|0.3|0.5", "notice", "wildlife/anglerfish/af_bite|0.8|0.45+wildlife/pufferfish/pf_bubble|0.8|0.5", "hurt", "wildlife/anglerfish/af_bite|0.9|0.6", "die", "wildlife/anglerfish/af_bite|1|0.35+wildlife/pufferfish/pf_die|1|0.5", "act0", "wildlife/pufferfish/pf_expand|0.9|0.5", "hit0", "char/throw|0.9|0.6+wildlife/anglerfish/af_bite|0.8|0.5", "act1", "wildlife/pufferfish/pf_expand|0.8|0.7", "act2", "wildlife/pufferfish/pf_expand|1|0.4", "hit2", "wildlife/whale/whale_spray|0.7|0.9", "act3", "wildlife/pufferfish/pf_bubble|0.9|0.45", "hit3", "wildlife/anglerfish/af_bite|1|0.55", "act4", "wildlife/pufferfish/pf_expand|1|0.35+wildlife/whale/whale_spray|0.6|0.6", "hit4", "char/throw|1|0.45", "land4", "wildlife/anglerfish/af_stabbed|0.9|0.6")
			},
			new MonsterKind
			{
				Name = "Hammerhead", Label = "Great hammerhead", Water = true, Deep = new DeepSea { Tier = 1, Water = 6.5f, Nose = 1.8f, Tail = 3.2f, Ring = 7.5f },
				Hint = "circles you, arches its back with its fins down - then it charges: swim to the side. Close by it strikes sideways with its hammer",
				Length = 5f, Height = 1.9f, Radius = 0.55f, High = 1.05f, Low = 0.75f, Health = 310f, Walk = 2.2f, Run = 5.2f, Turn = 125f, Sight = 20f, Leash = 36f,
				Attacks = Blows("Hammerhead", N(28f, 4.2f, 2f, 7f), N(24f, 2.6f, 1f, 6f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/anglerfish/af_swim|0.4|0.8", "notice", "wildlife/shark/shark_splash|0.6|0.8", "hurt", "wildlife/shark/shark_stabbed|0.9|0.85", "die", "wildlife/shark/shark_stabbed|1|0.6", "act0", "wildlife/shark/shark_splash|0.8|0.7", "hit0", "wildlife/whale/whale_spray|0.5|1.3", "land0", "wildlife/shark/shark_bite_player|1|0.8", "act1", "wildlife/anglerfish/af_swim|0.9|0.7", "hit1", "weapons/machete|0.6|0.55", "land1", "wildlife/shark/shark_bite_player|0.8|0.7")
			},
			new MonsterKind
			{
				Name = "ThunderRay", Label = "Thunder ray", Water = true, Deep = new DeepSea { Tier = 2, Water = 6.5f, Nose = 1.3f, Tail = 3.2f, Ring = 6.5f },
				Hint = "its wings are as wide as a raft: swim over or under it when it glides at you. When the lights in its wings flicker, swim up - a ring of lightning follows. Its barbed tail comes over its back",
				Length = 5f, Height = 0.9f, Radius = 0.6f, High = 0.95f, Low = 0.95f, Health = 430f, Walk = 2.0f, Run = 4.8f, Turn = 120f, Sight = 19f, Leash = 34f,
				Attacks = Blows("ThunderRay", N(35f, 3.6f, 1.5f, 8f), N(35f, 4.2f, 2f, 4f), N(30f, 2.6f, 2f, 5f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/anglerfish/af_swim|0.35|0.6", "notice", "boss/boss_chargeup|0.4|1.5", "hurt", "wildlife/pufferfish/pf_stabbed|1|0.5", "die", "wildlife/pufferfish/pf_die|1|0.4+boss/boss_chargeup|0.5|0.6", "act0", "wildlife/whale/whale_spray|0.5|0.6", "hit0", "wildlife/shark/shark_splash|0.7|0.6", "act1", "boss/boss_chargeup|1|1.2", "hit1", "boss/boss_smash_static|0.8|1.5", "act2", "wildlife/anglerfish/af_swim|0.9|0.6", "hit2", "char/throw|1|0.7", "land2", "wildlife/anglerfish/af_stabbed|0.8|0.7")
			},
			new MonsterKind
			{
				Name = "WhorlShark", Label = "Whorl shark", Water = true, Deep = new DeepSea { Tier = 2, Water = 7f, Nose = 2.2f, Tail = 3.3f, Ring = 7f },
				Hint = "sinks away under you and comes up turning round and round: keep swimming sideways. Close by it saws with the spiral of teeth in its jaw, or whirls round and slaps with its tail",
				Length = 6f, Height = 2.2f, Radius = 0.55f, High = 1.2f, Low = 0.8f, Health = 430f, Walk = 2.1f, Run = 5.0f, Turn = 125f, Sight = 20f, Leash = 36f,
				Attacks = Blows("WhorlShark", N(35f, 6f, 1.8f, 7f), N(32f, 3f, 1.2f, 4f), N(28f, 3.5f, 1f, 8f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/anglerfish/af_swim|0.4|0.75", "notice", "wildlife/shark/shark_splash|0.6|0.7", "hurt", "wildlife/shark/shark_stabbed|0.9|0.75", "die", "wildlife/shark/shark_stabbed|1|0.5", "act0", "wildlife/shark/shark_splash|0.8|0.55", "hit0", "wildlife/whale/whale_spray|0.6|1.1", "land0", "wildlife/shark/shark_bite_player|1|0.7", "act1", "wildlife/anglerfish/af_bite|0.7|0.8", "hit1", "weapons/machete|0.8|0.7+wildlife/shark/shark_bite_player|0.5|0.7", "act2", "wildlife/anglerfish/af_swim|0.9|0.6", "hit2", "wildlife/whale/whale_spray|0.6|1.4", "land2", "boss/boss_smash_static|0.5|1.6")
			},
			new MonsterKind
			{
				Name = "Sawfish", Label = "Giant sawfish", Water = true, Deep = new DeepSea { Tier = 1, Water = 6f, Nose = 3f, Tail = 3.1f, Ring = 7f },
				Hint = "sweeps its saw to one side, then back: get out of its reach and stay out. Lifts it up high: swim to the side, it comes straight down. From afar it comes like a spear",
				Length = 6.2f, Height = 1.5f, Radius = 0.5f, High = 0.95f, Low = 0.55f, Health = 320f, Walk = 2.0f, Run = 4.8f, Turn = 120f, Sight = 19f, Leash = 34f,
				Attacks = Blows("Sawfish", N(22f, 3.2f, 1.4f, 5f), N(26f, 3.4f, 1.2f, 4f), N(28f, 5.5f, 1.3f, 7f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/anglerfish/af_swim|0.35|0.85", "notice", "weapons/machete|0.5|0.45", "hurt", "wildlife/shark/shark_stabbed|0.8|1.05", "die", "wildlife/shark/shark_stabbed|1|0.7", "act0", "wildlife/anglerfish/af_swim|0.8|0.7", "hit0", "weapons/machete|0.9|0.5", "land0", "wildlife/shark/shark_bite_player|0.6|1.1", "act1", "wildlife/anglerfish/af_swim|0.8|0.5", "hit1", "weapons/machete|1|0.4", "land1", "wildlife/shark/shark_bite_player|0.7|0.9", "act2", "wildlife/shark/shark_splash|0.7|0.9", "hit2", "char/throw|0.9|0.5", "land2", "wildlife/shark/shark_bite_player|0.9|0.9")
			},
			new MonsterKind
			{
				Name = "Mosasaur", Label = "Mosasaur", Water = true, Deep = new DeepSea { Tier = 3, Water = 9f, Nose = 3.3f, Tail = 5.3f, Ring = 9f },
				Hint = "the biggest hunter there ever was in the sea. Its whole tail coils before it lunges: swim aside. It bites and rolls; and when it turns its back on you, swim up: the tail sweeps all the way round. Badly hurt, it roars and goes straight ahead, snapping left and right: out of its way",
				Length = 9f, Height = 1.5f, Radius = 0.6f, High = 0.75f, Low = 0.7f, Health = 700f, Walk = 2.2f, Run = 5.2f, Turn = 105f, Sight = 21f, Leash = 38f,
				Attacks = Blows("Mosasaur", N(38f, 5.5f, 1.7f, 8f), N(36f, 4f, 1.3f, 3f), N(38f, 6f, 1.3f, 9f), N(45f, 9f, 2.4f, 6f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/whale/whale_idle|0.35|1.5", "notice", "wildlife/whale/whale_call|0.8|1.7", "hurt", "wildlife/whale/whale_call|0.7|2.0+wildlife/shark/shark_stabbed|0.7|0.6", "die", "wildlife/whale/whale_call|1|1.2", "act0", "wildlife/whale/whale_spray|0.8|0.7", "hit0", "wildlife/shark/shark_splash|1|0.5", "land0", "wildlife/shark/shark_bite_player|1|0.55", "act1", "wildlife/anglerfish/af_bite|0.9|0.5", "hit1", "wildlife/shark/shark_bite_player|0.7|0.5", "act2", "wildlife/whale/whale_spray|0.7|0.5", "hit2", "wildlife/shark/shark_splash|1|0.4", "land2", "boss/boss_smash_static|0.7|1.2", "act3", "wildlife/whale/whale_call|1|1.1+boss/boss_rumble|0.6|1.2", "hit3", "wildlife/shark/shark_bite_player|0.9|0.5", "land3", "boss/boss_smash_static|0.7|1.0")
			},
			new MonsterKind
			{
				Name = "Plesiosaur", Label = "Plesiosaur", Water = true, Deep = new DeepSea { Tier = 2, Water = 8f, Nose = 3.4f, Tail = 3f, Ring = 8f },
				Hint = "draws its long neck back into a bend and strikes out three times, often where you are heading: turn another way between the blows, and never stop moving. With its four flippers it beats up a wall of water that carries you away. Who comes under its flippers is whirled off: keep a little way off its flanks",
				Length = 8f, Height = 1.1f, Radius = 0.6f, High = 0.7f, Low = 0.65f, Health = 440f, Walk = 1.9f, Run = 4.6f, Turn = 105f, Sight = 21f, Leash = 36f,
				Attacks = Blows("Plesiosaur", N(28f, 4f, 2f, 3f), N(30f, 8f, 0.9f, 11f), N(32f, 4f, 1.2f, 7f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/whale/whale_idle|0.35|1.9", "notice", "wildlife/whale/whale_call|0.7|2.0", "hurt", "wildlife/whale/whale_call|0.7|2.0+wildlife/anglerfish/af_stabbed|0.7|0.7", "die", "wildlife/whale/whale_call|1|1.5", "act0", "wildlife/anglerfish/af_bite|0.8|0.7", "hit0", "char/throw|0.9|0.8+wildlife/anglerfish/af_bite|0.6|0.9", "land0", "wildlife/anglerfish/af_stabbed|0.8|0.8", "act1", "wildlife/whale/whale_spray|0.7|0.6", "hit1", "wildlife/shark/shark_splash|1|0.5", "act2", "wildlife/whale/whale_idle|0.7|2.2", "hit2", "wildlife/shark/shark_splash|0.9|0.7", "land2", "wildlife/shark/shark_bite_player|0.6|0.8")
			},
			new MonsterKind
			{
				Name = "DeepSpiderCrab", Label = "Giant spider crab", Water = true, Deep = new DeepSea { Tier = 2, Water = 5.5f, Nose = 2.4f, Tail = 2f, Ring = 5f, Crawls = true },
				Hint = "walks the sea floor on eight long legs. Snips with one pincer, then the other: back off. Rears up and stamps: leave the sea floor. And it can jump: if it crouches under you, swim aside",
				Length = 5f, Height = 1.9f, Radius = 0.9f, Mid = 1.4f, High = 1.9f, Low = 0.05f, Health = 510f, Walk = 1.1f, Run = 3.3f, Turn = 130f, Sight = 17f, Leash = 30f,
				Attacks = Blows("DeepSpiderCrab", N(28f, 3.4f, 1.8f, 5f), N(28f, 9f, 1f, 7f), N(33f, 7f, 1.3f, 6f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "crafting/hook_impact_reef|0.35|0.8", "notice", "crafting/hook_impact_reef|0.8|0.6", "hurt", "coll/stoneground|0.9|1.3", "die", "boss/boss_smash_static|0.8|1.2+crafting/hook_impact_reef|1|0.4", "step", "crafting/hook_impact_reef|0.22|1.2", "act0", "crafting/hook_impact_reef|0.7|0.7", "hit0", "weapons/machete|0.9|0.8+crafting/hook_impact_reef|0.7|1.3", "act1", "crafting/hook_impact_reef|0.9|0.5", "hit1", "bear/bear_stomp|1|0.8", "act2", "crafting/hook_impact_reef|0.9|0.45", "hit2", "wildlife/shark/shark_splash|0.9|0.6", "land2", "boss/boss_smash_static|0.6|1.5")
			},
			new MonsterKind
			{
				Name = "ArmouredFish", Label = "Armoured fish", Water = true, Deep = new DeepSea { Tier = 3, Water = 7f, Nose = 2f, Tail = 3.2f, Ring = 6.5f, Front = 0.35f, Back = 1.3f },
				Hint = "its head and shoulders are armoured, its tail is soft: hit it from behind. Throws its jaws open and comes: swim aside. Sucks the water in before it bites: swim away with all you have. Badly hurt, it snaps its jaws twice and rises over you - then it drops like a hammer",
				Length = 6f, Height = 2f, Radius = 0.65f, High = 1.05f, Low = 0.85f, Health = 740f, Walk = 1.7f, Run = 4.3f, Turn = 90f, Sight = 18f, Leash = 34f,
				Attacks = Blows("ArmouredFish", N(40f, 7f, 1.8f, 6f), N(37f, 8f, 1.4f, 2f), N(35f, 5f, 1.1f, 8f), N(42f, 9f, 2.2f, 7f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/whale/whale_idle|0.3|1.2", "notice", "boss/boss_rumble|0.5|1.6", "hurt", "coll/stoneground|0.9|0.8", "die", "wildlife/whale/whale_call|0.9|0.9+coll/stoneground|1|0.5", "act0", "boss/boss_rumble|0.6|1.4", "hit0", "wildlife/shark/shark_splash|0.9|0.5", "land0", "boss/boss_smash_static|0.9|1.4", "act1", "wildlife/whale/whale_spray|1|0.45", "hit1", "boss/boss_smash_static|0.7|1.7", "act2", "wildlife/anglerfish/af_swim|0.9|0.5", "hit2", "wildlife/whale/whale_spray|0.5|0.9", "land2", "coll/stoneground|1|0.7", "act3", "boss/boss_smash_static|0.6|1.6+boss/boss_rumble|0.7|1.2", "hit3", "wildlife/shark/shark_splash|1|0.45", "land3", "boss/boss_smash_static|1|1.1")
			},
			new MonsterKind
			{
				Name = "GiantNautilus", Label = "Giant nautilus", Water = true, Deep = new DeepSea { Tier = 1, Water = 6.5f, Nose = 1.9f, Tail = 1.9f, Ring = 6f, Shut = 0.15f },
				Hint = "its arms seize whoever is close. Turns its back on you, then shoots at you shell first: swim aside. When it has shut itself in, your blows hardly count: wait until it looks out again",
				Length = 4f, Height = 2.6f, Radius = 0.9f, High = 1.7f, Low = 1.15f, Health = 370f, Walk = 1.3f, Run = 3.6f, Turn = 120f, Sight = 17f, Leash = 32f,
				Attacks = Blows("GiantNautilus", N(24f, 3f, 1.5f, 3f), N(28f, 5f, 1.5f, 9f), N(0f, 11f, 0.8f)), Loot = new MonsterLoot[0],
				Sounds = S("idle", "wildlife/pufferfish/pf_bubble|0.5|0.6", "notice", "wildlife/pufferfish/pf_expand|0.7|0.6", "hurt", "wildlife/pufferfish/pf_stabbed|1|0.6", "die", "wildlife/pufferfish/pf_die|1|0.5+coll/stoneground|0.7|0.8", "act0", "wildlife/pufferfish/pf_expand|0.8|0.5", "hit0", "wildlife/anglerfish/af_bite|0.9|0.7", "act1", "wildlife/pufferfish/pf_expand|1|0.35", "hit1", "wildlife/whale/whale_spray|0.8|1.2", "land1", "boss/boss_smash_static|0.7|1.5", "act2", "wildlife/pufferfish/pf_cloud|0.6|0.7", "hit2", "coll/stoneground|0.9|1.1")
			}
		};
	}
}
