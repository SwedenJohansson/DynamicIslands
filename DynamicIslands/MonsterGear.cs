using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the mod's monsters leave behind and what is made of it (the user 2026-12-26: drops "that offer something to the game",
	/// as the boar's leather does). Own items, made and saved as the extra upgrades are (ExtraUpgrades.Make), whatever the world
	/// settings say:
	///   - seven materials, each with a blueprint. The blueprint goes into Raft's own research table; its gear is hidden there and in
	///     the crafting menu until then, by Raft's own rules (Link sets the recipe fields Raft's blueprints use).
	///   - the gear: shell armour, runner's and spring boots, eel lamp, bill sword, serpent suit - all of it wears out as Raft's does -
	///     and a second recipe for Raft's battery (GelBattery is swapped for a real Battery the moment it is made).
	///   - six meats, raw and cooked: copies of Raft's meats that every grill takes (Grill).
	///   - five heads to wear, now and then from a monster and always from a boss.
	///   - the ghosts' cloth and its cloak, which came later (12-27): 29580-29582;
	///   - seven more heads (12-27): 29583-29589. Every head also hangs on one of Raft's trophy boards (MonsterGearBoards).
	/// Models and pictures: tools/monsters Models/Gear.cs (monsters/*.mon, *_i.png). Worn pieces hang on the bones of Raft's own
	/// player model (Mounts, in its rest pose: metres, the face to -Z).
	/// Item indexes 29540-29589 (all taken; 29590-29599 are the cave decorations, TrophySpecs; ExtraUpgrades.ClashBase begins at 29600): fixed for ever, worlds save them.
	/// </summary>
	public static class MonsterGear
	{
		public const int FirstIndex = 29540, Count = 50;
		public const float RunFactor = 1.10f, JumpFactor = 1.10f, SwimFactor = 1.10f, BreathFactor = 1.10f;
		/// <summary>What anything that hits a player in the whole shell armour takes itself.</summary>
		public const float ThornDamage = 5f;
		/// <summary>The eel lamp against Raft's head light: how far and how bright it shines.</summary>
		public const float LampRange = 0.75f, LampBright = 0.6f;
		public const int HeadChance = 20;
		/// <summary>In a ghost cloak: from how much of the usual distance a land monster notices its wearer, and how near one must be for the cloak to wear.</summary>
		public const float CloakSight = 0.5f, CloakWears = 35f;

		/// <summary>A material: its blueprint, what that teaches, which monsters have it, how many a kill gives.</summary>
		public sealed class Stuff
		{
			public string Item, Blueprint; public string[] Makes, From; public int Least = 1, Most = 2, BossLeast = 3, BossMost = 5;
			/// <summary>In so many of a hundred bodies (a boss always has it).</summary>
			public int Chance = 100;
		}
		public static readonly Stuff[] Materials =
		{
			new Stuff { Item = "DI_ShellPlate", Blueprint = "Blueprint_DI_ShellArmor", Makes = new[] { "DI_ShellHelmet", "DI_ShellArmor", "DI_ShellGreaves" }, From = new[] { "GiantCrab", "GiantScorpion", "MantisShrimp", "SeaTurtle", "CaveCrawler" } },
			new Stuff { Item = "DI_ThickHide", Blueprint = "Blueprint_DI_RunnerBoots", Makes = new[] { "DI_RunnerBoots" }, From = new[] { "Lion", "Crocodile", "Gorilla", "Frosthorn", "Warhorse" } },
			new Stuff { Item = "DI_SpringSinew", Blueprint = "Blueprint_DI_SpringBoots", Makes = new[] { "DI_SpringBoots" }, From = new[] { "GiantToad" } },
			new Stuff { Item = "DI_GlowOrgan", Blueprint = "Blueprint_DI_EelLamp", Makes = new[] { "DI_EelLamp" }, From = new[] { "GulperEel" }, Most = 1, BossLeast = 2, BossMost = 3 },
			new Stuff { Item = "DI_StormGel", Blueprint = "Blueprint_DI_GelBattery", Makes = new[] { "DI_GelBattery" }, From = new[] { "StormJelly" } },
			new Stuff { Item = "DI_SwordBill", Blueprint = "Blueprint_DI_BillSword", Makes = new[] { "DI_BillSword" }, From = new[] { "Swordfish" }, Most = 1, BossLeast = 1, BossMost = 2 },
			new Stuff { Item = "DI_SerpentScale", Blueprint = "Blueprint_DI_SerpentSuit", Makes = new[] { "DI_SerpentSuit" }, From = new[] { "SeaSerpent" } },
			new Stuff { Item = "DI_GhostCloth", Blueprint = "Blueprint_DI_GhostCloak", Makes = new[] { "DI_GhostCloak" }, From = new[] { "Ghost", "Banshee" }, Most = 1, BossMost = 3, Chance = 50 },
		};

		/// <summary>Monster -> its own meat, which takes the place of Raft's meat in its loot.</summary>
		static readonly Dictionary<string, string> Meats = new Dictionary<string, string>
		{
			{ "GiantCrab", "DI_RawCrabLegs" }, { "Crocodile", "DI_RawCrocodileSteak" }, { "GiantToad", "DI_RawToadLegs" }, { "GulperEel", "DI_RawEelFillet" }, { "Swordfish", "DI_RawSwordfishSteak" }, { "SeaSerpent", "DI_RawSerpentSteak" },
		};
		static readonly Dictionary<string, string> Heads = new Dictionary<string, string>
		{
			{ "Lion", "DI_HeadLion" }, { "Frosthorn", "DI_HeadFrosthorn" }, { "Crocodile", "DI_HeadCrocodile" }, { "Gorilla", "DI_HeadSilverback" }, { "SeaSerpent", "DI_HeadSerpent" },
			{ "Warhorse", "DI_HeadWarhorse" }, { "GiantToad", "DI_HeadToad" }, { "GulperEel", "DI_HeadEel" }, { "Swordfish", "DI_HeadSwordfish" }, { "Snapvine", "DI_HeadSnapvine" }, { "StoneGiant", "DI_HeadStone" }, { "StrawMan", "DI_HeadStraw" },
		};

		static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [monster gear] " + msg); }
		static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [monster gear] " + msg); }

		static List<Upgrade> items;
		/// <summary>The items, made once (ExtraUpgrades.Everything registers them with the rest).</summary>
		public static List<Upgrade> Items { get { return items ?? (items = Defs()); } }
		public static Upgrade Find(string name) { return Items.FirstOrDefault(u => u.Name == name); }

		static readonly Color White = Color.white, Shell = new Color(0.78f, 0.42f, 0.24f), Hide = new Color(0.80f, 0.60f, 0.36f), Toad = new Color(0.55f, 0.72f, 0.35f), Teal = new Color(0.15f, 0.58f, 0.56f);

		static Upgrade It(int i, string name, string from, string display, Color tint, string icon, string text)
		{
			return new Upgrade { Index = FirstIndex + i, Name = name, BaseName = from, Display = display, Tint = tint, ShineColor = tint, Icon = icon, Description = text, Gear = true, CostFactor = 0, OwnCost = "" };
		}
		// (costs: no more of a material than one boss leaves at the least (BossLeast), and no more of a toad's than two toads do:
		// a storyline has many of these monsters once only)
		static Upgrade Made(int i, string name, string from, string display, Color tint, string cost, int uses, string text)
		{
			Upgrade u = It(i, name, from, display, tint, null, text); u.OwnCost = cost; u.Uses = uses; return u;
		}

		static List<Upgrade> Defs()
		{
			var l = new List<Upgrade>
			{
				It(0, "DI_ShellPlate", "Leather", "Shell plate", White, "ItemShellPlate", "A hard piece of shell from a crab, scorpion, shrimp, turtle or crawler. Armour is made of it."),
				It(1, "DI_ThickHide", "Leather", "Thick hide", White, "ItemThickHide", "Tough, supple hide from a lion, crocodile, silverback, frosthorn or warhorse. Good for boots."),
				It(2, "DI_SpringSinew", "Leather", "Spring sinew", White, "ItemSpringSinew", "A giant toad's leg sinew. It springs back however far you pull it."),
				It(3, "DI_GlowOrgan", "Leather", "Glow organ", White, "ItemGlowOrgan", "The lantern eel's lamp. It still shines."),
				It(4, "DI_StormGel", "Leather", "Storm gel", White, "ItemStormGel", "A quivering lump of storm jelly with the lightning still in it. Batteries can be made with it."),
				It(5, "DI_SwordBill", "Leather", "Sword bill", White, "ItemSwordBill", "A swordfish's sword, as long as an arm and as sharp as it looks."),
				It(6, "DI_SerpentScale", "Leather", "Serpent scale", White, "ItemSerpentScale", "Scales of the sea serpent, smooth one way only: water runs off them."),
			};
			string[] what = { "Shell armor", "Runner's boots", "Spring boots", "Eel lamp", "Battery from storm gel", "Bill sword", "Serpent suit", "Ghost cloak" };
			for (int i = 0; i < Materials.Length; i++)
				l.Add(It(i < 7 ? 7 + i : 34 + i, Materials[i].Blueprint, "Blueprint_Firework", "Blueprint: " + what[i], White, null, "The research table now shows how to make: " + what[i].ToLowerInvariant() + "."));

			Upgrade h = Made(14, "DI_ShellHelmet", "Equipment_LeatherHelmet", "Shell helmet", Shell, "DI_ShellPlate 3, Leather 2, Rope 2", 0, "As strong as studded leather. With the whole shell armor on, whatever hits you is hurt too."); h.Worn = ExtraUpgrades.Armor; h.UsesFactor = 2; l.Add(h);
			Upgrade c = Made(15, "DI_ShellArmor", "Equipment_LeatherChest", "Shell armor", Shell, "DI_ShellPlate 4, Leather 3, Rope 3", 0, "As strong as studded leather. With the whole shell armor on, whatever hits you is hurt too."); c.Worn = ExtraUpgrades.Armor; c.UsesFactor = 2; l.Add(c);
			Upgrade g = Made(16, "DI_ShellGreaves", "Equipment_LeatherLegs", "Shell greaves", Shell, "DI_ShellPlate 3, Leather 2, Rope 2", 0, "As strong as studded leather. With the whole shell armor on, whatever hits you is hurt too."); g.Worn = ExtraUpgrades.Armor; g.UsesFactor = 2; l.Add(g);
			Upgrade r = Made(17, "DI_RunnerBoots", "Equipment_LeatherLegs", "Runner's boots", Hide, "DI_ThickHide 3, Leather 1, Rope 2", 900, "Run 10% faster. They wear out as you run."); r.Worn = NoArmor; l.Add(r);
			Upgrade s = Made(18, "DI_SpringBoots", "Equipment_LeatherLegs", "Spring boots", Toad, "DI_SpringSinew 2, Leather 2, Bolt 2", 300, "Jump 10% higher. They wear out as you jump."); s.Worn = NoArmor; l.Add(s);
			Upgrade e = Made(19, "DI_EelLamp", "HeadLight", "Eel lamp", Teal, "DI_GlowOrgan 1, Leather 1, Rope 2, Scrap 2", 0, "A head light that needs no battery. It shines less than Raft's own, and fades with use."); e.Worn = AsItIs; e.Wearing = EelLight; l.Add(e);
			Upgrade b = Made(20, "DI_GelBattery", "Battery", "Battery (storm gel)", new Color(0.72f, 0.6f, 1f), "DI_StormGel 1, CopperIngot 1, Plastic 2", 0, "An ordinary battery, made with storm gel."); b.Icon = "ItemGelBattery"; l.Add(b);
			Upgrade w = Made(21, "DI_BillSword", "Machete", "Bill sword", White, "DI_SwordBill 1, MetalIngot 1, Leather 1, Rope 2", 0, "A short, heavy blade: it hits as hard as a titanium sword, and clears brush as a machete does."); w.Icon = "GearBillSword"; w.Held = BillSword; l.Add(w);
			Upgrade t = Made(22, "DI_SerpentSuit", "Equipment_LeatherChest", "Serpent suit", Teal, "DI_SerpentScale 3, Leather 2, Rope 3", 900, "Swim 10% faster, and your breath lasts 10% longer. It wears out as you swim."); t.Worn = NoArmor; l.Add(t);

			l.Add(It(40, "DI_GhostCloth", "Leather", "Ghost cloth", White, "ItemGhostCloth", "Cold, thin cloth from a ghost's shroud. Hold it up and you see less of what is behind it - and of yourself."));
			Upgrade o = Made(42, "DI_GhostCloak", "Equipment_LeatherChest", "Ghost cloak", new Color(0.72f, 0.86f, 0.84f), "DI_GhostCloth 3, Leather 1, Rope 2", 600, "Monsters on land notice you only from half as far. It wears out while any are near."); o.Worn = NoArmor; o.HideBase = true; o.Icon = "GearGhostCloak"; l.Add(o);

			Food(l, 23, "CrabLegs", "crab legs", "Raw_Drumstick", 1f); Food(l, 25, "CrocodileSteak", "crocodile steak", "Raw_GenericMeat", 1.1f); Food(l, 27, "ToadLegs", "toad legs", "Raw_Drumstick", 0.9f);
			Food(l, 29, "EelFillet", "eel fillet", "Raw_Drumstick", 1.1f); Food(l, 31, "SwordfishSteak", "swordfish steak", "Raw_Shark", 1f); Food(l, 33, "SerpentSteak", "serpent steak", "Raw_Shark", 1.4f);

			Head(l, 35, "DI_HeadLion", "Lion's mane", "The mane and jaws of a lion."); Head(l, 36, "DI_HeadFrosthorn", "Frosthorn head", "The horns of a frosthorn."); Head(l, 37, "DI_HeadCrocodile", "Crocodile head", "The jaws of a crocodile.");
			Head(l, 38, "DI_HeadSilverback", "Silverback head", "The scowl of a silverback."); Head(l, 39, "DI_HeadSerpent", "Sea serpent head", "The crest and teeth of a sea serpent.");
			Head(l, 43, "DI_HeadWarhorse", "Warhorse head", "A warhorse in its armour."); Head(l, 44, "DI_HeadToad", "Giant toad head", "The wide grin of a giant toad."); Head(l, 45, "DI_HeadEel", "Gulper eel head", "All mouth, and most of that is teeth.");
			Head(l, 46, "DI_HeadSwordfish", "Swordfish head", "The front half of a swordfish, sword and all."); Head(l, 47, "DI_HeadSnapvine", "Snapvine head", "A snapvine's jaws. They don't snap any more."); Head(l, 48, "DI_HeadStone", "Stone giant head", "The heavy brow of a stone giant."); Head(l, 49, "DI_HeadStraw", "Straw man's head", "A straw man's grin, and the hat that goes with it.");
			return l;
		}

		static void Head(List<Upgrade> l, int i, string name, string display, string text)
		{
			Upgrade u = It(i, name, "Hat_Fishing", display, White, name.Replace("DI_", "Gear"), text + " Hangs on a trophy board, or is worn on the head; just for looks."); u.Worn = NoHair; u.HideBase = true; l.Add(u);
		}

		static void Food(List<Upgrade> l, int i, string name, string display, string rawBase, float filling)
		{
			Upgrade raw = It(i, "DI_Raw" + name, rawBase, "Raw " + display, White, "Food" + name, "Cook it on a grill first."), done = It(i + 1, "DI_Cooked" + name, rawBase, "Cooked " + display, White, "Food" + name + "Cooked", "Good, filling food.");
			raw.Held = FoodInHand; done.Held = FoodInHand; raw.Model = "Food" + name; done.Model = raw.Model + "Cooked"; raw.HideBase = done.HideBase = true;
			// (the cooked one is a copy of what Raft makes of the raw one: found when it is made)
			done.CookedOf = rawBase; raw.Finish = item => { item.settings_cookable = item.settings_cookable.Clone(); };
			done.Finish = item => { item.settings_consumeable = item.settings_consumeable.Clone(); Traverse t = Traverse.Create(item.settings_consumeable); foreach (string f in new[] { "hungerYield", "bonusHungerYield" }) t.Field(f).SetValue(Mathf.Round(t.Field(f).GetValue<float>() * filling)); };
			l.Add(raw); l.Add(done);
		}

		static void AsItIs(Equipment e) { }
		/// <summary>A whole head goes over the player's own: no hair under it (Raft's own way with hats; which hair depends on the character).
		/// Until the head's model is there (seconds, the first time) the player keeps it: Hair.</summary>
		static void NoHair(Equipment e) { var h = e as Equipment_Hat; if (h != null) Traverse.Create(h).Field("hairStyle").SetValue(HairStyle.Full); }
		static readonly List<KeyValuePair<Equipment_Hat, Upgrade>> waiting = new List<KeyValuePair<Equipment_Hat, Upgrade>>();
		static bool Hair(Equipment_Hat h, Upgrade u)
		{
			if (!MonsterGearParts.Here(u)) return false;
			Traverse t = Traverse.Create(h); t.Field("hairStyle").SetValue(HairStyle.Bald); Network_Player p = t.Field("playerNetwork").GetValue<Network_Player>();
			if (p != null && p.currentModel != null) p.currentModel.ActivateHairStyle(HairStyle.Bald, true);
			return true;
		}
		static void NoArmor(Equipment e) { var a = e as Equipment_ArmorPiece; if (a != null) { a.armorValue = 0; a.hasDurability = false; } }

		/// <summary>All items made: what needs two of them - blueprints and their gear, raw meat and cooked - and Raft's own rules for hidden recipes.</summary>
		internal static void Link()
		{
			foreach (Stuff m in Materials)
			{
				Upgrade bp = Find(m.Blueprint); List<Item_Base> makes = m.Makes.Select(Find).Where(u => u != null && u.Item != null).Select(u => u.Item).ToList();
				if (bp == null || bp.Item == null || makes.Count == 0) { Warn(m.Blueprint + " has nothing to teach"); continue; }
				Traverse t = Traverse.Create(bp.Item.settings_recipe);
				t.Field("blueprintItem").SetValue(makes[0]); t.Field("extraBlueprintItems").SetValue(makes.Skip(1).ToArray());
				foreach (Item_Base g in makes) { Traverse r = Traverse.Create(g.settings_recipe); r.Field("learnedViaBlueprint").SetValue(true); r.Field("_hiddenInResearchTable").SetValue(true); }
			}
			foreach (Upgrade raw in Items.Where(u => u.Item != null && u.Name.StartsWith("DI_Raw", StringComparison.Ordinal)))
			{
				Upgrade done = Find(raw.Name.Replace("DI_Raw", "DI_Cooked"));
				if (done != null && done.Item != null) Traverse.Create(raw.Item.settings_cookable).Field("cookingResult").SetValue(new Cost(done.Item, 1));
			}
		}

		public static bool Is(Item_Base item) { return item != null && item.UniqueIndex >= FirstIndex && Items.Any(u => u.Item == item); }
		public static string HeadOf(MonsterKind k) { string h; return k != null && Heads.TryGetValue(k.Name, out h) ? h : null; }
		public static Stuff MaterialFrom(MonsterKind k) { return k == null ? null : Materials.FirstOrDefault(m => m.From.Contains(k.Name)); }

		#region Loot

		static int Roll(uint seed, string salt, int n)
		{
			uint h = 2166136261; foreach (char c in salt) h = (h ^ c) * 16777619; h ^= seed * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
			return (int)(h % (uint)Mathf.Max(1, n));
		}

		/// <summary>A dead monster's whole loot: its material first, its own meat instead of Raft's, a few of the plain things of
		/// MonsterKinds.RollLoot, sometimes its head. The same on every machine (seed: its number in the world).</summary>
		public static List<KeyValuePair<string, int>> LootOf(MonsterKind kind, uint seed, bool boss)
		{
			var got = new List<KeyValuePair<string, int>>(); Stuff m = MaterialFrom(kind); string meat, head;
			if (kind.Great) boss = true;
			if (m != null && (boss || m.Chance >= 100 || Roll(seed, m.Item + "?", 100) < m.Chance)) { int a = boss ? m.BossLeast : m.Least, b = boss ? m.BossMost : m.Most; got.Add(new KeyValuePair<string, int>(m.Item, a + Roll(seed, m.Item, b - a + 1))); }
			if (Heads.TryGetValue(kind.Name, out head) && (boss || Roll(seed, head, 100) < HeadChance)) got.Add(new KeyValuePair<string, int>(head, 1));
			Meats.TryGetValue(kind.Name, out meat); int most = MonsterKinds.MostLoot - (m != null ? 1 : 0);
			foreach (KeyValuePair<string, int> l in MonsterKinds.RollLoot(kind, seed).Take(most))
			{
				string item = meat != null && (l.Key == "Raw_GenericMeat" || l.Key == "Raw_Drumstick") ? meat : l.Key; int at = got.FindIndex(g => g.Key == item);
				if (at >= 0) got[at] = new KeyValuePair<string, int>(item, got[at].Value + l.Value); else got.Add(new KeyValuePair<string, int>(item, l.Value));
			}
			return got;
		}

		/// <summary>The blueprint the players still need of this monster, or null: the first one beaten always has it on it, and so has every
		/// one after it until somebody picks one up (Raft then shows its recipes at the research table, for everyone).</summary>
		public static string BlueprintOn(MonsterKind kind)
		{
			Stuff m = MaterialFrom(kind);
			return m == null || ItemManager.GetItemByName(m.Blueprint) == null || BlueprintSteps.Has(m.Blueprint) || Shown(m.Blueprint) ? null : m.Blueprint;
		}
		/// <summary>Whether the research table shows all this blueprint teaches already.</summary>
		internal static bool Shown(string blueprint)
		{
			Inventory_ResearchTable t = ComponentManager<Inventory_ResearchTable>.Value; Item_Base i = ItemManager.GetItemByName(blueprint);
			return t != null && i != null && t.GetMenuItems() != null && t.GetMenuItems().Count > 0 && !t.CanResearchBlueprint(i);
		}

		#endregion

		#region Barrels

		/// <summary>One barrel in this many carries a material no monster of this world has, or none that comes back once beaten (or its
		/// blueprint first): gear wears out, so a world with one lion for good must have more hide somewhere.</summary>
		public const int BarrelOneIn = 50;
		static List<Stuff> without = new List<Stuff>(); static float nextLook; static readonly HashSet<string> met = new HashSet<string>(StringComparer.OrdinalIgnoreCase); static readonly Queue<string> toRead = new Queue<string>(); static readonly HashSet<string> readNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		internal static void Reset() { without = new List<Stuff>(); nextLook = 0f; met.Clear(); toRead.Clear(); readNames.Clear(); Worn.Clear(); cloaked.Clear(); lock (found) { worldNo++; found.Clear(); } }

		/// <summary>Host: looks through the islands of this world and of its plan for the monsters on them that come back, each file once and on another
		/// thread (a large island takes a tenth of a second to unpack).</summary>
		static void Look()
		{
			if (reading) return;
			List<string> got; lock (found) { got = found.ToList(); found.Clear(); }
			foreach (string c in got) { ContentCatalog.CreatureKind k = ContentCatalog.CreatureOf(c); if (k != null && k.Monster != null) met.Add(k.Monster.Name); }
			if (toRead.Count > 0) { Read(toRead.Dequeue()); return; }
			without = readNames.Count == 0 ? new List<Stuff>() : Materials.Where(m => !m.From.Any(met.Contains)).ToList();
			if (Time.time < nextLook && nextLook - Time.time < 61f) return;
			nextLook = Time.time + 60f;
			foreach (string n in IslandWorldState.Islands.Select(e => e.Name).Concat(WorldDirector.Plan != null ? WorldDirector.Plan.Rules.SelectMany(IslandsOf) : new string[0]))
				if (!string.IsNullOrEmpty(n) && readNames.Add(n)) toRead.Enqueue(n);
		}

		static volatile bool reading; static readonly List<string> found = new List<string>();
		static void Read(string name)
		{
			string path = IslandSpawner.PathFor(name); int world = worldNo;
			if (!File.Exists(path)) return;
			reading = true;
			ThreadPool.QueueUserWorkItem(_ =>
			{
				try
				{
					IslandFile f = IslandFile.LoadOffThread(path); string days; if (f.Props != null && f.Props.TryGetValue(IslandProps.RegrowDays, out days) && days.Trim() == "0") return; // (nothing on it comes back)
					List<string> names = f.Objects.Where(o => o.Name != null && o.Name.StartsWith("Creature_", StringComparison.Ordinal) && ObjectProps.Respawns(o.Props)).Select(o => o.Name).Distinct().ToList();
					lock (found) if (world == worldNo) found.AddRange(names);
				}
				catch (Exception e) { Warn("'" + name + "' can't be looked through: " + e.Message); }
				finally { reading = false; }
			});
		}
		static int worldNo;

		/// <summary>Host: what this barrel carries for a world without some of the monsters ("item*n"), or null.</summary>
		internal static string BarrelGift(uint index)
		{
			if (without.Count == 0 || toRead.Count > 0 || reading || Roll(index, "gear" + WorldOptions.Seed, BarrelOneIn) != 0) return null;
			Stuff m = without[Roll(index, "which" + WorldOptions.Seed, without.Count)];
			return BlueprintBarrels.Nobody(m.Blueprint) ? m.Blueprint : m.Item + "*" + (m.Most + Roll(index, m.Item, 2));
		}
		internal static List<string> NotHere { get { return without.Select(m => m.Item).ToList(); } }

		static IEnumerable<string> IslandsOf(IntroRule r) { return r == null || r.WhatArg == null ? new string[0] : r.What == "island" ? new[] { r.WhatArg.Trim() } : r.What == "oneof" ? r.WhatArg.Split(',').Select(n => n.Trim()).ToArray() : new string[0]; }

		#endregion

		#region Worn

		/// <summary>What this machine's player wears of it.</summary>
		static readonly Dictionary<string, Equipment> Worn = new Dictionary<string, Equipment>();
		public static bool AnyWorn { get { return Worn.Count > 0; } }
		public static bool Wears(string name) { Equipment e; return Worn.Count > 0 && Worn.TryGetValue(name, out e) && e != null && e.Equipped; }

		/// <summary>What the gear makes of one of the player's stats (LevelRules.Run, Jump, Swim, Oxygen), 1 without it.</summary>
		public static float Factor(int stat)
		{
			if (Worn.Count == 0) return 1f;
			if (stat == LevelRules.Run) return Wears("DI_RunnerBoots") ? RunFactor : 1f;
			if (stat == LevelRules.Jump) return Wears("DI_SpringBoots") ? JumpFactor : 1f;
			if (stat == LevelRules.Swim) return Wears("DI_SerpentSuit") ? SwimFactor : 1f;
			if (stat == LevelRules.Oxygen) return (Wears("DI_SerpentSuit") ? BreathFactor : 1f) * (Wears(OreWorn.Bracelet) ? OreWorn.Breath : 1f);
			return 1f;
		}

		/// <summary>A piece of it was put on or taken off (ExtraUpgrades.WornChanged, on every machine).</summary>
		internal static void Changed(Upgrade u, Equipment e, bool on)
		{
			Network_Player p = Traverse.Create(e).Field("playerNetwork").GetValue<Network_Player>();
			if (p != null && p.IsLocalPlayer) { if (on) Worn[u.Name] = e; else Worn.Remove(u.Name); }
			if (p != null && u.Name == "DI_GhostCloak") { cloaked.RemoveWhere(x => x == null); if (on) cloaked.Add(p); else cloaked.Remove(p); }
			var hat = e as Equipment_Hat; if (hat == null || !u.HideBase) return;
			waiting.RemoveAll(w => w.Key == null || w.Key == hat); if (on && !Hair(hat, u)) waiting.Add(new KeyValuePair<Equipment_Hat, Upgrade>(hat, u));
		}

		/// <summary>Who wears a ghost cloak, of all players: what the host's monsters see goes by it.</summary>
		static readonly HashSet<Network_Player> cloaked = new HashSet<Network_Player>();
		public static float Unseen(Network_Player p) { return cloaked.Count > 0 && p != null && cloaked.Contains(p) ? CloakSight : 1f; }
		static float cloakAt;
		/// <summary>The cloak wears out a little each second that something on land it hides from is near.</summary>
		static void WearCloak(Network_Player me)
		{
			if (!Wears("DI_GhostCloak") || Time.time < cloakAt) return;
			cloakAt = Time.time + 1f; Vector3 at = me.transform.position;
			if (MonsterBody.All.Any(b => b != null && !b.Dead && b.Kind != null && !b.Kind.Water && (b.transform.position - at).sqrMagnitude < CloakWears * CloakWears)) WearOut("DI_GhostCloak");
		}

		static float second; static bool jumped;
		/// <summary>Raft's own mark of a jump: on from the push off until it lets the player jump again.</summary>
		static readonly AccessTools.FieldRef<PersonController, bool> JustJumped = JumpField();
		static AccessTools.FieldRef<PersonController, bool> JumpField()
		{
			try { return AccessTools.FieldRefAccess<PersonController, bool>("recentlyJumped"); }
			catch (Exception e) { Warn("jumps: " + e.Message); return null; }
		}
		/// <summary>Each frame: the boots wear out by running and jumping, the suit by swimming, as Raft's flippers do; and the world is looked through for monsters.</summary>
		public static void Tick()
		{
			if (!LoadSceneManager.IsGameSceneLoaded) return;
			if (Raft_Network.IsHost && Time.frameCount % 60 == 0) Look();
			if (waiting.Count > 0) waiting.RemoveAll(w => w.Key == null || Hair(w.Key, w.Value));
			if (Time.frameCount % 120 == 7) MonsterGearParts.Fetch();
			if (Worn.Count == 0) return;
			Network_Player me = RAPI.GetLocalPlayer(); PersonController pc = me != null ? me.PersonController : null;
			if (pc == null) return;
			WearCloak(me);
			bool water = pc.controllerType == ControllerType.Water, jumps = !water && JustJumped != null && JustJumped(pc);
			if (jumps && !jumped) WearOut("DI_SpringBoots");
			jumped = jumps;
			bool runs = !water && pc.sprinting && pc.moving, swims = water && pc.moving;
			if (!runs && !swims) return;
			second += Time.deltaTime;
			if (second < 1f) return;
			second = 0f; WearOut(runs ? "DI_RunnerBoots" : "DI_SerpentSuit");
		}

		internal static void WearOut(string name)
		{
			if (!Wears(name)) return;
			Slot_Equip slot = Traverse.Create(Worn[name]).Field("equippedSlot").GetValue<Slot_Equip>();
			if (slot != null) slot.IncrementUses(-1, true);
		}

		public static bool WholeShell { get { return Wears("DI_ShellHelmet") && Wears("DI_ShellArmor") && Wears("DI_ShellGreaves"); } }

		/// <summary>This player was hit by an animal in the whole shell armour: the nearest one within reach takes some itself.</summary>
		internal static void Thorns(PlayerStats stats, float damage, Vector3 from, EntityType by)
		{
			if (by != EntityType.Enemy || damage <= 0f || Worn.Count < 3 || !WholeShell) return;
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value;
			if (me == null || me.Stats != stats || host == null) return;
			Vector3 at = me.transform.position + Vector3.up; AI_NetworkBehaviour near = null; float best = 5f;
			foreach (AI_NetworkBehaviour a in UnityEngine.Object.FindObjectsOfType<AI_NetworkBehaviour>())
			{
				if (a == null || a.networkEntity == null || a.networkEntity.IsDead || !LevelRules.IsMonster(a.behaviourType)) continue;
				MonsterBody body = a.GetComponentInChildren<MonsterBody>(); if (body != null && !body.HitBoxesAreOn) continue; float d = body != null ? body.HitBoxDistance(at) : Vector3.Distance(a.transform.position, at) - 1f;
				if (d < best) { best = d; near = a; }
			}
			if (near == null) return;
			host.DamageEntity(near.networkEntity, near.transform, ThornDamage, at + (near.transform.position - at) * 0.6f, Vector3.up, EntityType.Player, null);
			Log("Shell armour: " + near.name + " hurt itself for " + ThornDamage);
		}

		static readonly Dictionary<Light, KeyValuePair<Vector2, Color>> lamps = new Dictionary<Light, KeyValuePair<Vector2, Color>>();
		static void EelLight(Equipment e, bool on)
		{
			foreach (string f in new[] { "localModel", "remoteModel" })
			{
				Transform m = Traverse.Create(e).Field(f).GetValue<Transform>();
				if (m != null) foreach (Light l in m.GetComponentsInChildren<Light>(true)) Dim(l, on);
			}
			Dim(Traverse.Create(e).Field("lightSourceLight").GetValue<Light>(), on);
		}
		static void Dim(Light l, bool on)
		{
			if (l == null) return;
			KeyValuePair<Vector2, Color> b;
			if (!lamps.TryGetValue(l, out b)) lamps[l] = b = new KeyValuePair<Vector2, Color>(new Vector2(l.range, l.intensity), l.color);
			l.range = b.Key.x * (on ? LampRange : 1f); l.intensity = b.Key.y * (on ? LampBright : 1f); l.color = on ? new Color(0.62f, 1f, 0.94f) : b.Value;
		}

		#endregion

		#region Hand-held

		/// <summary>The hands whose models are being made (ExtraUpgrades.AddHeldItems).</summary>
		internal static UseItemController Hands;
		static void BillSword(GameObject o)
		{
			// (as hard and as far as Raft's titanium sword; the swing, and what it cuts, is the machete's)
			UseItemController c = Hands;
			List<ItemConnection> all = c != null ? Traverse.Create(c).Field("allConnections").GetValue<List<ItemConnection>>() : null;
			ItemConnection sword = all != null ? all.FirstOrDefault(k => k != null && k.inventoryItem != null && k.obj != null && k.inventoryItem.UniqueName == "Sword_Titanium") : null;
			MeleeWeapon has = o.GetComponentInChildren<MeleeWeapon>(true), like = sword != null ? sword.obj.GetComponentInChildren<MeleeWeapon>(true) : null;
			if (has == null || like == null) { Warn("the bill sword has no weapon to copy (" + (has == null ? "it is none itself; " : "") + (c == null ? "no hands; " : "") + (sword == null ? "no titanium sword" : "") + ")"); return; }
			Traverse a = Traverse.Create(has), b = Traverse.Create(like); float reach = b.Field("attackRange").GetValue<float>(), own = a.Field("attackRange").GetValue<float>();
			a.Field("damage").SetValue(b.Field("damage").GetValue<int>()); a.Field("attackRange").SetValue(Mathf.Max(own, reach)); has.attackMask = has.attackMask.value | like.attackMask.value;
			Log("Bill sword: damage " + a.Field("damage").GetValue<int>() + ", reach " + Mathf.Max(own, reach).ToString("0.0") + " m (titanium sword " + reach.ToString("0.0") + ", machete " + own.ToString("0.0") + ")");
		}
		static void FoodInHand(GameObject o) { }

		/// <summary>The storm gel recipe gives Raft's own battery.</summary>
		internal static void SwapBattery()
		{
			Network_Player me = RAPI.GetLocalPlayer(); int n = me != null && me.Inventory != null ? me.Inventory.GetItemCount("DI_GelBattery") : 0;
			if (n <= 0) return;
			me.Inventory.RemoveItem("DI_GelBattery", n); me.Inventory.AddItem("Battery", n);
		}

		#endregion
	}
}
