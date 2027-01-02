using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>Tests of what the ten big sea monsters leave (DeepGear, DeepLoot, DeepDecor, DeepMeat): given, worn, used up, dropped, placed, turned, picked up, grilled, eaten, out of the net, saved.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIDeepGear", docs: "Dev, world 'CI ...' (host, a raft with foundations): what the ten big sea monsters leave, one part or more: items (all 32, pictures, no recipe, not in research), loot (always the gear and the head, first time the decoration, later one in three; 2-4 meat), net (a floating net: full bag keeps the rest, the rest later, gone when empty), wear (flippers and tanks: models, speed, air), perks (ink, cut, shield, jet, up and down, gulp, harder hits, light), out (used up by swimming, gone), drop (thrown out of the bag and taken back), place (each decoration and each head on its stand by Raft's own click, looked at, turned, picked up), table (each head by hand on a table), grill, eat; nothing: all. With pics: net, wear, drop, place, table and grill also take pictures (recipes/play_deep_*.jpg). The heads on trophy boards: CIHeadBoard up deep [large|medium|small] [pics], down, save and load, check; on the joined player: guest")]
		public static void DeepGearCommand(string[] args) { StartTest(DeepGearRoutine((args ?? new string[0]).Select(a => a.ToLowerInvariant()).ToArray())); }

		static IEnumerable<Upgrade> DeepWorn { get { return DeepGear.Items.Where(u => u.Index >= DeepGear.FirstIndex && u.Index < DeepGear.FirstIndex + 10); } }
		static IEnumerable<Upgrade> DeepPlaced { get { return DeepGear.Items.Where(u => u.Trophy != null); } }

		static IEnumerator DeepGearRoutine(string[] args)
		{
			if (!CvInTestWorld("deep gear") || !Raft_Network.IsHost) { Fail("deep gear: host, in a test world"); yield break; }
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(); deepPics = args.Contains("pics"); string[] parts = args.Where(a => a != "pics").ToArray(); Func<string, bool> asked = p => parts.Length == 0 || parts.Contains(p); DeepOff(me); if (deepPics) AzureSkyHour(11f);
			if (asked("items")) DeepItems();
			if (asked("loot")) DeepRolls();
			if (asked("net")) yield return DeepNet(me);
			if (asked("wear")) yield return DeepWear(me);
			if (deepPics && asked("wear")) yield return DeepWornPics(me);
			if (asked("perks")) yield return DeepPerks(me);
			if (asked("out")) yield return DeepOut(me);
			if (asked("drop")) yield return DeepDropped(me);
			if (asked("place")) yield return DeepPlace(me);
			if (asked("table")) yield return DeepTable(me);
			if (asked("grill")) yield return DeepGrill(me);
			if (asked("eat")) DeepEat(me);
			DeepOff(me); KeepAlive(me); deepPics = false; placeRealLook = null;
			if (monsterWrong.Count == 0) Log("PASS: deep gear " + string.Join(" ", args)); else Fail("deep gear: " + string.Join("; ", monsterWrong.ToArray()));
		}

		static bool deepPics;
		/// <summary>A picture of something that rides on the raft: what is looked at and from where, in its own space (metres).</summary>
		static IEnumerator DeepShot(string name, Transform t, Vector3 middle, Vector3 from) { if (!deepPics || t == null) yield break; pictureRides = t; yield return PlayPicture("deep_" + name, t.TransformDirection(middle + from), t.TransformDirection(middle)); pictureRides = null; }
		static string DeepTag(string item) { return item.Replace("DI_", "").Replace("Deep", ""); }

		/// <summary>A decoration or head as the click put it: slanting from the front, from the side along the floor or the wall, and its light at night.</summary>
		static IEnumerator DeepPlacedPics(Block b)
		{
			Upgrade u = b.buildableItem != null ? DeepGear.Find(b.buildableItem.UniqueName) : null; TrophyModel t = b.GetComponent<TrophyModel>(); if (u == null || u.Trophy == null) yield break; for (float w = 0f; w < 25f && t != null && t.Shown == null && !t.Failed; w += Time.unscaledDeltaTime) yield return null;
			Vector3 m = u.Trophy.Middle; float far = 0.9f + 1.15f * Mathf.Max(u.Trophy.Size.x, u.Trophy.Size.y, u.Trophy.Size.z); string n = "placed_" + DeepTag(u.Name); yield return DeepShot(n + "_slant", b.transform, m, new Vector3(0.55f, 0.35f, 0.76f) * far); yield return DeepShot(n + "_side", b.transform, m, new Vector3(1f, 0.05f, 0.12f) * far);
			if (!string.IsNullOrEmpty(u.Trophy.Glow)) { AzureSkyHour(0f); yield return new WaitForSeconds(1f); yield return DeepShot(n + "_night", b.transform, m, new Vector3(0.45f, 0.3f, 0.85f) * far * 1.4f); AzureSkyHour(11f); yield return new WaitForSeconds(0.5f); }
		}

		/// <summary>Each pair of fins and each tank on the player: from behind, the side and the front, and swimming.</summary>
		static IEnumerator DeepWornPics(Network_Player me)
		{
			ThirdPerson third = me.GetComponentInChildren<ThirdPerson>(true) ?? UnityEngine.Object.FindObjectOfType<ThirdPerson>(); if (third == null) { MonsterCheck(false, "no third person view for the pictures"); yield break; } OnRaftCommand(); yield return new WaitForSeconds(0.5f); me.PlayerItemManager.SelectUsable(null);
			foreach (Upgrade u in DeepWorn)
			{
				GrWear(me, u.Name, true); third.SetThirdPersonModel(true, true); for (float w = 0f; w < 20f && !UpgradeSculpts.Here(u); w += Time.unscaledDeltaTime) yield return null; yield return new WaitForSeconds(0.8f); foreach (Renderer r in me.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 0; yield return null;
				bool tank = u.BaseName == "OxygenBottle"; Vector3 fwd = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized; float far = tank ? 1.7f : 1.5f;
				foreach (KeyValuePair<string, float> side in new Dictionary<string, float> { { "back", 155f }, { "side", 90f }, { "front", 25f } })
				{ Vector3 look = me.FeetPosition - me.transform.position + Vector3.up * (tank ? 1.25f : 0.15f); pictureRides = me.transform; yield return PlayPicture("deep_worn_" + DeepTag(u.Name) + "_" + side.Key, look + Quaternion.AngleAxis(side.Value, Vector3.up) * fwd * far + Vector3.up * (tank ? 0.3f : 0.75f), look); pictureRides = null; }
				// (and swimming, as one mostly sees it)
				Vector3 deep = CustomIslandSpawner.RaftPosition.Value + new Vector3(40f, -2.5f, 40f); PlayerMove.To(me, deep, ControllerType.Water); yield return DeepUnder(me, deep, 1.2f); foreach (Renderer r in me.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 0; fwd = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized; me.transform.position = deep;
				{ Vector3 look = Vector3.up * (tank ? 0.5f : -0.3f); pictureRides = me.transform; yield return PlayPicture("deep_worn_" + DeepTag(u.Name) + "_swim", look + Quaternion.AngleAxis(tank ? 50f : 125f, Vector3.up) * fwd * 2.4f + Vector3.up * 0.7f, look); pictureRides = null; }
				KeepAlive(me); OnRaftCommand(); yield return new WaitForSeconds(0.8f); third.SetThirdPersonModel(false, true); GrWear(me, u.Name, false); yield return null;
			}
			third.SetThirdPersonModel(false, true);
		}

		static void DeepOff(Network_Player me) { foreach (Upgrade u in DeepWorn) GrWear(me, u.Name, false); GrWear(me, "Flipper", false); GrWear(me, "OxygenBottle", false); }

		static void DeepItems()
		{
			MonsterCheck(DeepGear.Items.Count == 32 && DeepGear.Items.Select(u => u.Index).Distinct().Count() == 32, DeepGear.Items.Count + " items, each its own number"); var craft = Traverse.Create(GearTable).Field("menuItems").GetValue<List<ResearchMenuItem>>();
			foreach (Upgrade u in DeepGear.Items)
			{
				Item_Base i = u.Item; if (i == null) { MonsterCheck(false, u.Name + " not made"); continue; } Sprite s = i.settings_Inventory.Sprite; CostMultiple[] cost = i.settings_recipe.NewCost ?? new CostMultiple[0];
				MonsterCheck(ItemManager.GetItemByIndex(u.Index) == i && ItemManager.GetItemByName(u.Name) == i && i.settings_Inventory.DisplayName == u.Display && s != null && s.texture.width == 256 && s != (u.Base != null ? u.Base.settings_Inventory.Sprite : null),
					u.Name + " " + u.Index + " '" + i.settings_Inventory.DisplayName + "', uses " + i.MaxUses + (u.Base != null ? " (" + u.BaseName + " " + u.Base.MaxUses + ")" : "") + ", picture " + (s != null ? s.texture.width + " px" : "none"));
				MonsterCheck(cost.Length == 0 && !i.settings_recipe.IsBlueprint && !craft.Any(m => m != null && m.GetItem() == i), u.Name + ": not made and not researched"); MonsterCheck(ContentCatalog.ItemLabel(u.Name) == u.Display, u.Name + ": the editor's lists call it '" + ContentCatalog.ItemLabel(u.Name) + "'");
			}
			foreach (string c in DeepLoot.Creatures) MonsterCheck(MonsterKinds.Of(c) != null && DeepGear.Find(DeepLoot.GearOf(c)) != null && DeepGear.Find(DeepLoot.DecorOf(c)) != null && DeepGear.Find(DeepLoot.HeadOf(c)) != null, c + ": a monster of ours, leaves " + DeepLoot.GearOf(c) + ", " + DeepLoot.DecorOf(c) + " and " + DeepLoot.HeadOf(c));
		}

		/// <summary>The rolls with nothing beaten yet; what the world knew is put back.</summary>
		static void DeepRolls()
		{
			List<string> was = DeepLoot.WriteLines().ToList(); DeepLoot.Reset();
			try
			{
				foreach (string c in DeepLoot.Creatures)
				{
					List<KeyValuePair<string, int>> first = DeepLoot.For(c); string gear = DeepLoot.GearOf(c), decor = DeepLoot.DecorOf(c); Func<List<KeyValuePair<string, int>>, string, int> of = (l, n) => l.Where(x => x.Key == n).Sum(x => x.Value);
					MonsterCheck(of(first, gear) == 1 && of(first, DeepLoot.HeadOf(c)) == 1 && of(first, decor) == 1 && DeepLoot.Beaten(c), c + " the first time: " + string.Join(", ", first.Select(x => x.Value + " " + x.Key).ToArray())); int again = 0, lo = 99, hi = 0, gears = 0;
					for (int i = 0; i < 600; i++) { List<KeyValuePair<string, int>> l = DeepLoot.For(c); again += of(l, decor); gears += of(l, gear) == 1 && of(l, DeepLoot.HeadOf(c)) == 1 ? 1 : 0; int m = of(l, DeepMeat.Raw); lo = Math.Min(lo, m); hi = Math.Max(hi, m); }
					MonsterCheck(gears == 600 && again > 140 && again < 260 && lo >= 2 && hi <= 4 && lo < hi, c + ", 600 more: the gear and the head " + gears + " times, the decoration " + again + ", meat " + lo + " to " + hi);
				}
				MonsterCheck(DeepLoot.For("Lion").Count == 0 && DeepLoot.Creatures.Count() == 10, "nothing for another animal"); List<string> lines = DeepLoot.WriteLines().ToList(); DeepLoot.Reset(); bool none = !DeepLoot.Beaten("Hammerhead"); DeepRead(lines); MonsterCheck(none && DeepLoot.Creatures.All(DeepLoot.Beaten), "who was beaten is in the world's file: " + string.Join(" ", lines.ToArray()));
			}
			finally { DeepLoot.Reset(); DeepRead(was); }
		}
		static void DeepRead(IEnumerable<string> lines) { foreach (string l in lines) { int cut = l.IndexOf('='); DeepLoot.ReadLine(l.Substring(1, cut - 1), l.Substring(cut + 1)); } }

		static IEnumerator DeepNet(Network_Player me)
		{
			var bag = me.Inventory.allSlots.Where(s => s != null && s.active && s.slotType != SlotType.Equipment).ToList(); var kept = bag.Where(s => !s.IsEmpty).Select(s => new { s, i = s.itemInstance.Clone() }).ToList(); foreach (Slot s in bag) s.Reset();
			var things = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(DeepGear.Crab, 1), new KeyValuePair<string, int>("DI_DeepCrabGarden", 1), new KeyValuePair<string, int>(DeepMeat.Raw, 3) }; int before = DeepLoot.Bundles.Count;
			DeepLoot.Bundle b = DeepLoot.Drop("DeepSpiderCrab", things, me.transform.position + me.transform.forward * 12f + Vector3.down * 30f); MonsterCheck(b != null && DeepLoot.Bundles.Count == before + 1, "a net comes up"); if (b == null) yield break;
			float from = Time.time; while (Time.time - from < 20f && (b.Shown == null || !b.Shown.Shown)) yield return null; yield return null; Vector3 at = b.Shown != null ? b.Shown.transform.position : Vector3.zero; float sea = OreHand.SeaAt(at);
			MonsterCheck(b.Shown != null && b.Shown.Shown && Mathf.Abs(at.y - sea) < 0.3f, "the net is seen and lies on the water (" + (at.y - sea).ToString("F2") + " m from it), " + Vector3.Distance(at, me.transform.position).ToString("F0") + " m away"); Ray down = new Ray(at + Vector3.up * 30f, Vector3.down);
			MonsterCheck(Physics.RaycastAll(down, 30.5f, ~0, QueryTriggerInteraction.Ignore).All(h => h.collider.GetComponentInParent<DeepBundle>() != null || h.collider.GetComponentInParent<UltimateWater.Water>() != null || h.collider.GetComponentInParent<AI_NetworkBehaviour>() != null), "nothing over it");
			if (deepPics) { Vector3 o = b.Shown.transform.position, side = Vector3.ProjectOnPlane(me.transform.position - o, Vector3.up).normalized; yield return PlayPicture("deep_net_near", o + side * 2.4f + Vector3.up * 1.1f, o + Vector3.up * 0.25f); o = b.Shown.transform.position; yield return PlayPicture("deep_net_low", o + Vector3.Cross(side, Vector3.up) * 2.2f + Vector3.up * 0.35f, o + Vector3.up * 0.2f); o = b.Shown.transform.position; yield return PlayPicture("deep_net_far", o + side * 12f + Vector3.up * 2f, o); }
			List<string> lines = DeepLoot.WriteLines().ToList(); MonsterCheck(lines.Any(l => l.StartsWith("@deepbundle=", StringComparison.Ordinal) && l.Contains(DeepGear.Crab + "*1") && l.Contains(DeepMeat.Raw + "*3")), "it is in the world's file");
			// one free place: one of the three fits, the rest stays; then the place is free again
			Item_Base plank = ItemManager.GetItemByName("Plank"); foreach (Slot s in bag.Skip(1)) s.SetItem(new ItemInstance(plank, plank.settings_Inventory.StackSize, plank.MaxUses)); DeepLoot.Take(b); yield return new WaitForSeconds(0.3f); int left = b.Items.Sum(x => x.Value), got = DeepHas(me); MonsterCheck(left + got == 5 && got >= 1 && left >= 1 && DeepLoot.Bundles.Contains(b), "a bag with one free place: " + got + " taken (" + DeepLoot.LastGot + "), " + left + " still in the net");
			DeepLoot.Take(b); yield return new WaitForSeconds(0.3f); MonsterCheck(DeepHas(me) == got && b.Items.Sum(x => x.Value) == left, "a full bag takes nothing and loses nothing");
			foreach (Slot s in bag.Skip(1)) s.Reset(); DeepLoot.Take(b); yield return new WaitForSeconds(0.3f); MonsterCheck(DeepHas(me) == 5 && !DeepLoot.Bundles.Contains(b) && me.Inventory.GetItemCount(DeepMeat.Raw) == 3, "with room: all five taken, the net is gone"); yield return null; MonsterCheck(b.Shown == null, "and not seen any more");
			foreach (Slot s in bag) s.Reset(); foreach (var k in kept) k.s.SetItem(k.i);
		}
		static int DeepHas(Network_Player me) { return DeepGear.Items.Sum(u => me.Inventory.GetItemCount(u.Name)); }

		static float DeepNumber(Network_Player me, string item, string field) { Equipment e = me.GetComponentsInChildren<Equipment>(true).FirstOrDefault(x => x.equipableItem != null && x.equipableItem.UniqueName == item); Traverse f = e != null ? Traverse.Create(e).Field(field) : null; return f != null && f.FieldExists() ? f.GetValue<float>() : -1f; }

		static IEnumerator DeepWear(Network_Player me)
		{
			float plain = me.PersonController.swimSpeed; GrWear(me, "Flipper", true); float rafts = me.PersonController.swimSpeed; GrWear(me, "Flipper", false); float air = DeepNumber(me, "OxygenBottle", "oxygenLostMultiplier");
			foreach (Upgrade u in DeepWorn)
			{
				bool tank = u.BaseName == "OxygenBottle", on = GrWear(me, u.Name, true); float asked = Time.time; while (Time.time - asked < 20f && !UpgradeSculpts.Here(u)) yield return null; yield return new WaitForSeconds(0.3f);
				MonsterCheck(on && DeepGear.Wears(me, u.Name) && UpgradeSculpts.Here(u), u.Name + ": on, its own model there"); Slot_Equip s = GearSlot(me, u.Name); MonsterCheck(s != null && s.itemInstance.Uses > 0 && u.Item.MaxUses == Mathf.RoundToInt(u.Base.MaxUses * u.UsesTimes) && u.UsesTimes >= DeepGear.UsesMedium, u.Name + ": " + (s != null ? s.itemInstance.Uses : 0) + " uses of " + u.Item.MaxUses + " (Raft's " + u.Base.MaxUses + ")");
				if (tank) { float a = DeepNumber(me, u.Name, "oxygenLostMultiplier"); MonsterCheck(a > 0f && a < air * 0.61f, u.Name + ": air used x" + a.ToString("F3") + " (Raft's tank x" + air.ToString("F3") + ")"); }
				else { float v = me.PersonController.swimSpeed; MonsterCheck(v > rafts && rafts > plain && v < rafts * 1.25f, u.Name + ": swims " + v.ToString("F2") + " (nothing " + plain.ToString("F2") + ", Raft's flippers " + rafts.ToString("F2") + ")"); }
				GrWear(me, u.Name, false); yield return null; MonsterCheck(!DeepGear.Wears(me, u.Name) && Mathf.Abs(me.PersonController.swimSpeed - plain) < 0.01f, u.Name + ": off again, the speed as before");
			}
		}

		static IEnumerator DeepUnder(Network_Player me, Vector3 at, float seconds) { for (float t = Time.time + seconds; Time.time < t;) { me.transform.position = at; KeepAlive(me); yield return null; } }

		static IEnumerator DeepPerks(Network_Player me)
		{
			Vector3 deep = CustomIslandSpawner.RaftPosition.Value + new Vector3(60f, -8f, 60f); Network_Host host = ComponentManager<Network_Host>.Value; PlayerMove.To(me, deep, ControllerType.Water); yield return DeepUnder(me, deep, 1f);
			Func<float> bite = () => { KeepAlive(me); float h = me.Stats.stat_health.Value + me.Stats.stat_BonusHealth.Value; host.DamageEntity(me.Stats, null, 20f, me.transform.position + Vector3.up, Vector3.forward, EntityType.Enemy); return h - me.Stats.stat_health.Value - me.Stats.stat_BonusHealth.Value; };
			float bare = bite(); yield return DeepUnder(me, deep, 0.7f);
			GrWear(me, DeepGear.Plate, true); int shielded = DeepGear.Shielded; float guarded = bite(); yield return DeepUnder(me, deep, 0.7f); GrWear(me, DeepGear.Plate, false); MonsterCheck(DeepGear.Shielded == shielded + 1 && guarded < bare * 0.8f && guarded > bare * 0.5f, "armoured tank: a bite costs " + guarded.ToString("F1") + " instead of " + bare.ToString("F1"));
			GrWear(me, DeepGear.Squid, true); int inks = DeepGear.Inks; bite(); yield return DeepUnder(me, deep, 0.7f); bool hid = DeepGear.Hidden(me); int clouds = UnityEngine.Object.FindObjectsOfType<DeepInk>().Length; bite(); yield return DeepUnder(me, deep, 0.5f); MonsterCheck(DeepGear.Inks == inks + 1 && hid && clouds == 1, "squid hide tank: one cloud of ink, hidden in it (" + (DeepGear.Inks - inks) + " clouds for two bites)"); yield return DeepUnder(me, deep, DeepGear.InkLasts); MonsterCheck(!DeepGear.Hidden(me), "seen again after " + DeepGear.InkLasts + " s"); GrWear(me, DeepGear.Squid, false);
			GrWear(me, DeepGear.Hammer, true); MonsterCheck(DeepGear.Quiet(me), "hammerhead fins: sharks take their time"); GrWear(me, DeepGear.Hammer, false); MonsterCheck(!DeepGear.Quiet(me), "and without them they don't");
			GrWear(me, DeepGear.Whorl, true); MonsterCheck(DeepGear.HitsHarder, "tooth whorl fins: harder hits in the water"); GrWear(me, DeepGear.Whorl, false); MonsterCheck(!DeepGear.HitsHarder, "not without them");
			GrWear(me, DeepGear.Thunder, true); yield return null; Light lamp = me.GetComponentsInChildren<Light>(false).FirstOrDefault(l => l.enabled && l.name.StartsWith("CI_Deep", StringComparison.Ordinal)) ?? me.GetComponentsInChildren<DeepLight>(true).SelectMany(d => d.GetComponentsInChildren<Light>(true)).FirstOrDefault(); MonsterCheck(lamp != null, "thunder ray tank: a light on the player"); GrWear(me, DeepGear.Thunder, false); yield return null; yield return null; MonsterCheck(me.GetComponentsInChildren<DeepLight>(false).Length == 0, "gone with it");
			GrWear(me, DeepGear.Mosa, true); me.Stats.stat_oxygen.Value = me.Stats.stat_oxygen.Max * 0.3f; for (float t = Time.time + 1f; Time.time < t;) { me.transform.position = deep; yield return null; } int gulps = DeepGear.Gulps; float low = me.Stats.stat_oxygen.Value; PlayerMove.To(me, new Vector3(deep.x, OreHand.SeaAt(deep) + 1.5f, deep.z), ControllerType.Water); for (float t = Time.time + 2f; Time.time < t && DeepGear.Gulps == gulps;) yield return null;
			MonsterCheck(DeepGear.Gulps == gulps + 1 && me.Stats.stat_oxygen.Value > me.Stats.stat_oxygen.Max * 0.95f, "mosasaur bone tank: air " + low.ToString("F0") + " below, " + me.Stats.stat_oxygen.Value.ToString("F0") + " a moment after coming up"); GrWear(me, DeepGear.Mosa, false);
			// (the two that change how one swims: what Raft worked out goes in, what comes out is measured)
			PersonController pc = me.PersonController; bool went = pc.moving; GrWear(me, DeepGear.Paddle, true); Vector3 m = new Vector3(1f, 2f, 1f); DeepGear.Swims(pc, ref m, 0f); MonsterCheck(Mathf.Abs(m.y - 2f * DeepGear.UpDown) < 0.01f && m.x == 1f, "long-neck paddles: up and down x" + (m.y / 2f).ToString("F2") + ", along x" + m.x.ToString("F2")); GrWear(me, DeepGear.Paddle, false);
			GrWear(me, DeepGear.Jet, true); int jets = DeepGear.Jets; pc.moving = false; m = Vector3.zero; DeepGear.Swims(pc, ref m, 0f); pc.moving = true; m = Vector3.forward * 2f; DeepGear.Swims(pc, ref m, 0f); float push = m.z / 2f; pc.moving = false; m = Vector3.zero; DeepGear.Swims(pc, ref m, 0f); pc.moving = true; m = Vector3.forward * 2f; DeepGear.Swims(pc, ref m, 0f); pc.moving = went; MonsterCheck(DeepGear.Jets == jets + 1 && push > 2f && Mathf.Abs(m.z - 2f) < 0.01f, "nautilus jet fins: off with x" + push.ToString("F2") + ", no second push at once (x" + (m.z / 2f).ToString("F2") + ")"); GrWear(me, DeepGear.Jet, false);
			// the saw: one of Raft's sharks or a sea monster near, else only counted
			GrWear(me, DeepGear.Saw, true); AI_NetworkBehaviour shark = UnityEngine.Object.FindObjectsOfType<AI_NetworkBehaviour>().Where(a => a != null && a.networkEntity != null && !a.networkEntity.IsDead && LevelRules.IsMonster(a.behaviourType) && OreHand.OfTheSea(a.networkEntity)).OrderBy(a => (a.transform.position - me.transform.position).sqrMagnitude).FirstOrDefault();
			if (shark == null) Log("  (no shark near: the sawfish fins' cut not tried)"); else { PlayerMove.To(me, shark.transform.position + Vector3.up * 1.5f, ControllerType.Water); yield return null; int cuts = DeepGear.Cuts; float had = shark.networkEntity.stat_health.Value; bite(); yield return new WaitForSeconds(0.3f); MonsterCheck(DeepGear.Cuts == cuts + 1 && shark.networkEntity.stat_health.Value < had, "sawfish fins: the one that bit lost " + (had - shark.networkEntity.stat_health.Value).ToString("F1")); }
			GrWear(me, DeepGear.Saw, false); KeepAlive(me); OnRaftCommand(); yield return new WaitForSeconds(1f);
		}

		/// <summary>Two uses left: swum away as Raft does it, and the thing is gone.</summary>
		static IEnumerator DeepOut(Network_Player me)
		{
			Vector3 deep = CustomIslandSpawner.RaftPosition.Value + new Vector3(60f, -8f, 60f); PlayerMove.To(me, deep, ControllerType.Water); yield return DeepUnder(me, deep, 1f); List<Upgrade> fins = DeepWorn.Where(u => u.BaseName == "Flipper").ToList(), tanks = DeepWorn.Where(u => u.BaseName == "OxygenBottle").ToList();
			for (int i = 0; i < fins.Count; i++)
			{
				var pair = new[] { fins[i], tanks[i] }; foreach (Upgrade u in pair) { GrWear(me, u.Name, true); Slot_Equip s = GearSlot(me, u.Name); if (s != null) s.itemInstance.Uses = 2; } float from = Time.time; var gone = new float[2]; Vector3 at = deep; PersonController pc = me.PersonController;
				while (Time.time - from < 45f && gone.Any(g => g == 0f)) { at += Vector3.right * 2f * Time.deltaTime; me.transform.position = at; pc.moving = true; KeepAlive(me); for (int k = 0; k < 2; k++) if (gone[k] == 0f && GearSlot(me, pair[k].Name) == null) gone[k] = Time.time - from; yield return null; } pc.moving = false; yield return null;
				for (int k = 0; k < 2; k++) { Slot_Equip s = GearSlot(me, pair[k].Name); MonsterCheck(gone[k] > 0f && !DeepGear.Wears(me, pair[k].Name) && me.Inventory.GetItemCount(pair[k].Name) == 0, pair[k].Name + ": used up by swimming " + (gone[k] > 0f ? "after " + gone[k].ToString("F0") + " s, gone" : "- not within 45 s (" + (s != null ? s.itemInstance.Uses : 0) + " uses left)")); GrWear(me, pair[k].Name, false); } PlayerMove.To(me, deep, ControllerType.Water);
			}
			KeepAlive(me); OnRaftCommand(); yield return new WaitForSeconds(1f);
		}

		static IEnumerator DeepDropped(Network_Player me)
		{
			foreach (Upgrade u in DeepGear.Items)
			{
				int had = me.Inventory.GetItemCount(u.Name); var inst = new ItemInstance(u.Item, 1, Mathf.Max(1, u.Item.MaxUses - (u.Worn != null ? 7 : 0))); int uses = inst.Uses; var before = new HashSet<PickupItem_Networked>(UnityEngine.Object.FindObjectsOfType<PickupItem_Networked>()); Helper.DropItem(inst, me.CameraTransform.position, me.CameraTransform.forward, me.transform.ParentedToRaft()); yield return new WaitForSeconds(0.5f);
				PickupItem_Networked p = UnityEngine.Object.FindObjectsOfType<PickupItem_Networked>().Where(x => !before.Contains(x) && x.PickupItem != null && x.PickupItem.itemInstance != null && x.PickupItem.itemInstance.baseItem != null && x.PickupItem.itemInstance.UniqueName == u.Name).OrderBy(x => (x.transform.position - me.transform.position).sqrMagnitude).FirstOrDefault(); MeshFilter f = p != null ? p.GetComponentsInChildren<MeshFilter>(false).FirstOrDefault(x => x.sharedMesh != null && x.GetComponent<Renderer>() != null && x.GetComponent<Renderer>().enabled) : null;
				MonsterCheck(p != null, u.Name + ": lies in the world" + (f != null ? " as " + f.sharedMesh.name : "")); if (p == null) continue; if (deepPics && u.Trophy == null) { yield return new WaitForSeconds(0.6f); if (p == null) continue; pictureRides = p.transform; yield return PlayPicture("deep_dropped_" + DeepTag(u.Name), new Vector3(0.9f, 1.1f, 0.9f), Vector3.zero); pictureRides = null; if (p == null) continue; } var pick = me.GetComponentInChildren<Pickup>(true); if (pick != null) pick.PickupItem(p.PickupItem, true, false); yield return new WaitForSeconds(0.3f);
				int now = me.Inventory.GetItemCount(u.Name); Slot s = me.Inventory.allSlots.FirstOrDefault(x => x != null && !x.IsEmpty && x.itemInstance.UniqueName == u.Name); MonsterCheck(now == had + 1 && (u.Worn == null || s != null && s.itemInstance.Uses == uses), u.Name + ": taken up again (" + had + " -> " + now + ")" + (u.Worn != null && s != null ? ", still " + s.itemInstance.Uses + " uses" : "")); if (now > had) me.Inventory.RemoveItem(u.Name, now - had);
			}
		}

		static IEnumerator DeepPlace(Network_Player me)
		{
			trophyWrong.Clear(); var ok = new[] { true }; var placed = new List<string>(); if (deepPics) placeRealLook = DeepPlacedPics; yield return PlaceRealCore(DeepPlaced.Select(u => u.Name).ToArray(), "deep gear: place", ok, placed); MonsterCheck(ok[0] && placed.Count == 20, placed.Count + " of 20 placed by Raft's own click: " + string.Join(", ", placed.ToArray())); placeRealLook = null;
			BlockCreator bc = me.BlockCreator; RemovePlaceables hand = me.GetComponentInChildren<RemovePlaceables>(true); int x = 0;
			foreach (Upgrade u in DeepPlaced)
			{
				bool wall = DeepSpecs.OnWall(u.Name); Block b = null; try { b = bc.CreateBlockCheat(u.Item, new Vector3(3f * x++, 30f, 0f), new Vector3(0f, 90f, 0f), wall ? DPS.Wall : DPS.Floor, -1); } catch (Exception e) { Log("  (" + u.Name + ": " + e.Message + ")"); } if (b == null) { MonsterCheck(false, u.Name + ": not placed"); continue; }
				TrophyModel t = b.GetComponent<TrophyModel>(); for (float w = 0f; w < 25f && t != null && t.Shown == null && !t.Failed; w += Time.unscaledDeltaTime) yield return null; yield return null; TrophyLook(u, b); MonsterCheck(Mathf.Abs(Mathf.DeltaAngle(b.transform.localEulerAngles.y, 90f)) < 1f && (wall || b.isRotateable), u.Name + ": stands turned (" + b.transform.localEulerAngles.y.ToString("0") + ")" + (wall ? ", on a wall" : ", can be turned"));
				int had = me.Inventory.GetItemCount(u.Name); Traverse.Create(hand).Method("PickupBlock", new[] { typeof(Block) }).GetValue(b); for (float w = 0f; w < 5f && b != null && BlockCreator.GetPlacedBlocks().Contains(b); w += Time.unscaledDeltaTime) yield return null; yield return new WaitForSecondsRealtime(0.2f); int now = me.Inventory.GetItemCount(u.Name);
				MonsterCheck((b == null || !BlockCreator.GetPlacedBlocks().Contains(b)) && now == had + 1, u.Name + ": picked up, one back (" + had + " -> " + now + ")"); if (now > had) me.Inventory.RemoveItem(u.Name, now - had);
			}
			foreach (string w in trophyWrong) MonsterCheck(false, w);
		}

		/// <summary>Each head by the player's own hand on a table: pointed at, green, clicked, stands on it, used up from the hotbar; and every table top and shelf that takes Raft's globe takes it.</summary>
		static IEnumerator DeepTable(Network_Player me)
		{
			Transform pivot = PetBody.Pivot; Block under = StormSeas.Foundations()[0]; Vector3 at = under.transform.localPosition, floor = new Vector3(at.x, HeadStart.FoundationTop(under, UnityEngine.Object.FindObjectOfType<Raft>()), at.z); Item_Base table = ItemManager.GetItemByName("Placeable_Table_Basic"); SO_BlockQuadType[] tops = Resources.FindObjectsOfTypeAll<SO_BlockQuadType>(); int likes = tops.Count(q => ChessBoard.TakesLikes(q));
			bool stands = false; yield return AquaStand(me, floor + new Vector3(0f, 0f, -2.1f), floor, v => stands = v); if (!stands) { MonsterCheck(false, "no place to stand before the table"); yield break; }
			Block desk = null; try { desk = me.BlockCreator.CreateBlockCheat(table, floor, Vector3.zero, DPS.Default, -1); } catch (Exception e) { Log("  (a table: " + e.Message + ")"); } yield return new WaitForSeconds(0.6f); if (desk == null) { MonsterCheck(false, "a table to put them on"); yield break; }
			foreach (Upgrade u in DeepGear.Items.Where(x => DeepHeads.Is(x.Name)))
			{
				int takes = tops.Count(q => ChessBoard.TakesLikes(q) && q.AcceptsBlock(u.Item)); MonsterCheck(likes > 0 && takes == likes, u.Name + ": " + takes + " of " + likes + " kinds of table tops and shelves take it"); var h = new AquaHeld(); List<BlockQuad> on = new List<BlockQuad>();
				for (int i = 0; i < 8; i++) { ColliderPrefabEnabler near = ComponentManager<ColliderPrefabEnabler>.Value; if (near != null && desk.activeColliderPrefab == null) near.AttachColliderPrefab(desk); on = desk.GetComponentsInChildren<BlockQuad>(true).Where(x => x != null && x.quadType != null && AquaTop(x, u.Item).HasValue).ToList(); if (on.Count > 0) break; yield return new WaitForSeconds(0.25f); }
				foreach (BlockQuad q in on) { if (q == null) continue; BlockQuad top = q; Vector3 last = SurfacePoint(q, AquaTop(q, u.Item) ?? pivot.up); h = new AquaHeld(); yield return AquaByHand(me, u.Item, () => { if (top != null) last = SurfacePoint(top, pivot.up); return last; }, true, 20, h); if (h.Made != null) break; }
				MonsterCheck(h.Made != null && h.Where == desk && h.Used && h.Made.transform.localPosition.y > floor.y + 0.3f, u.Name + " by hand on a table: " + (h.Made != null ? "stands " + (h.Made.transform.localPosition.y - floor.y).ToString("F2") + " m over the floor" : h.Says + ", on " + h.On)); if (h.Made == null) continue;
				TrophyModel t = h.Made.GetComponent<TrophyModel>(); for (float w = 0f; w < 25f && t != null && t.Shown == null && !t.Failed; w += Time.unscaledDeltaTime) yield return null; MonsterCheck(t != null && t.Shown != null, u.Name + ": its model stands there"); yield return DeepShot("table_" + DeepTag(u.Name) + "_slant", h.Made.transform, u.Trophy.Middle, new Vector3(1.0f, 0.55f, 1.3f)); yield return DeepShot("table_" + DeepTag(u.Name) + "_low", h.Made.transform, new Vector3(0f, 0.05f, 0f), new Vector3(1.1f, 0.12f, 0.9f)); BlockCreator.RemoveBlockNetwork(h.Made, null, true); yield return new WaitForSeconds(0.6f);
			}
			BlockCreator.RemoveBlockNetwork(desk, null, true); yield return new WaitForSeconds(0.5f);
		}

		static IEnumerator DeepGrillShot(Block b, CookingSlot slot, string name) { if (!deepPics) yield break; Vector3 o = slot.transform.position - b.transform.position, d = b.transform.forward * 0.75f + b.transform.right * 0.45f + Vector3.up * 0.65f; pictureRides = b.transform; yield return PlayPicture("deep_grill_" + name.Replace("Placeable_", "").Replace("DI_", ""), o + d, o); pictureRides = null; }

		static IEnumerator DeepGrill(Network_Player me)
		{
			Upgrade raw = DeepGear.Find(DeepMeat.Raw); string cooked = "DI_CookedDeepMeat"; int x = 0, done = 0; var stands = ItemManager.GetAllItems().Where(i => i != null && i.settings_buildable != null && i.settings_buildable.GetBlockPrefabs() != null && i.settings_buildable.GetBlockPrefabs().Any(b => b is Block_CookingStand && b.GetComponentInChildren<CookingSlot>(true) != null)).ToList();
			foreach (Item_Base s in stands)
			{
				Block_CookingStand b = null; try { b = me.BlockCreator.CreateBlockCheat(s, new Vector3(5f * x++, 30f, 0f), Vector3.zero, DPS.Default, -1) as Block_CookingStand; } catch (Exception e) { Log("  (" + s.UniqueName + ": " + e.Message + ")"); } if (b == null) continue; yield return null; yield return null;
				CookingSlot one = b.cookingSlots.FirstOrDefault(c => c != null && !c.IsBusy); bool plain = one != null && one.CanCookItem(raw.Base); CookingSlot[] slots = plain ? b.GetCookingSlotsForItem(raw.Item) : null;
				if (one != null && !plain) MonsterCheck(!one.CanCookItem(raw.Item), s.UniqueName + " takes neither " + raw.BaseName + " nor " + raw.Name);
				else if (slots == null || slots.Length == 0) MonsterCheck(one == null, s.UniqueName + " takes " + raw.BaseName + " but not " + raw.Name);
				else
				{
					GrHold(me, raw.Name); yield return new WaitForSeconds(0.3f); int had = me.Inventory.GetItemCount(raw.Name); b.InsertItem(raw.Item, slots, me); for (float w = 0f; w < 15f && !b.GetComponentsInChildren<GearPart>(false).Any(p => p.Shown && p.Model == raw.Model); w += Time.deltaTime) yield return null;
					int rawSeen = b.GetComponentsInChildren<GearPart>(false).Count(p => p.Shown && p.Model == raw.Model); bool taken = me.Inventory.GetItemCount(raw.Name) == had - 1; yield return DeepGrillShot(b, slots[0], s.UniqueName + "_raw"); slots[0].ForceSetTimer(raw.Item.settings_cookable.CookingTime * 3f + 60f); for (int f = 0; f < 5 && !slots[0].IsComplete; f++) { slots[0].UpdateSlot(); yield return null; }
					for (float w = 0f; w < 15f && !b.GetComponentsInChildren<GearPart>(false).Any(p => p.Shown && p.Model == raw.Model + "Cooked"); w += Time.deltaTime) yield return null; int doneSeen = b.GetComponentsInChildren<GearPart>(false).Count(p => p.Shown && p.Model == raw.Model + "Cooked"), c0 = me.Inventory.GetItemCount(cooked); bool ready = slots[0].IsComplete; yield return DeepGrillShot(b, slots[0], s.UniqueName + "_done"); b.CollectItem(slots[0], me); yield return null; int got = me.Inventory.GetItemCount(cooked) - c0;
					MonsterCheck(taken && rawSeen > 0 && ready && doneSeen > 0 && got == 1, s.UniqueName + ": taken from the hand " + taken + ", the raw one seen " + rawSeen + ", done " + ready + ", the grilled one seen " + doneSeen + ", got " + got); done++; me.Inventory.RemoveItem(cooked, 1); int rest = me.Inventory.GetItemCount(raw.Name); if (rest > 0) me.Inventory.RemoveItem(raw.Name, rest);
				}
				try { BlockCreator.RemoveBlock(b, null, false); } catch (Exception e) { Log("  (stand away: " + e.Message + ")"); }
			}
			MonsterCheck(done >= 2, "grilled on " + done + " of " + x + " stands");
		}

		static void DeepEat(Network_Player me)
		{
			Func<string, string, Stat> target = (which, side) => Traverse.Create(Traverse.Create(Traverse.Create(me.Stats).Field(which).GetValue<object>()).Field(side).GetValue<Stat>()).Field("statTarget").GetValue<Stat>(); Func<string, string, Stat> stat = (which, side) => Traverse.Create(Traverse.Create(me.Stats).Field(which).GetValue<object>()).Field(side).GetValue<Stat>();
			Func<Item_Base, float> bite = i => { foreach (string s in new[] { "normalConsumable", "bonusConsumable" }) { float v = s[0] == 'b' ? 0f : 5f; stat("stat_hunger", s).Value = v; target("stat_hunger", s).Value = v; } me.Stats.Consume(i); return target("stat_hunger", "normalConsumable").Value - 5f + target("stat_hunger", "bonusConsumable").Value; };
			foreach (string n in new[] { DeepMeat.Raw, "DI_CookedDeepMeat" }) { Upgrade u = DeepGear.Find(n); Item_Base rafts = n == DeepMeat.Raw ? u.Base : u.Base.settings_cookable != null && u.Base.settings_cookable.CookingResult != null && u.Base.settings_cookable.CookingResult.item != null ? u.Base.settings_cookable.CookingResult.item : u.Base; float a = bite(u.Item), b = bite(rafts); MonsterCheck(a >= b && a > 0f && a < b * 1.5f + 1f, u.Name + ": fills " + a.ToString("F1") + " (" + rafts.UniqueName + " " + b.ToString("F1") + ")"); } KeepAlive(me);
		}

		[ConsoleCommand(name: "CIDeepGearSave", docs: "Dev, world 'CI ...' (host): 'set' puts one of each in the bag as far as it goes, wears used flippers and a tank, puts a floor decoration, a head on a table and a net down and notes one animal as beaten, then saves; after CILoadWorld 'check': all of it still so")]
		public static void DeepGearSaveCommand(string[] args) { StartTest(DeepGearSaveRoutine(args != null && args.Contains("check"))); }

		static IEnumerator DeepGearSaveRoutine(bool check)
		{
			if (!CvInTestWorld("deep gear save") || !Raft_Network.IsHost) { Fail("deep gear save: host, in a test world"); yield break; }
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(); string[] bag = DeepGear.Items.Where(u => u.Name != DeepGear.Saw && u.Name != DeepGear.Crab).Select(u => u.Name).Take(18).Concat(new[] { DeepMeat.Raw }).Distinct().ToArray(); Upgrade lamp = DeepGear.Find("DI_DeepShellLamp");
			if (!check)
			{
				DeepOff(me); foreach (Slot s in me.Inventory.allSlots.Where(s => s != null && !s.IsEmpty).ToList()) s.Reset(); List<string> fits = new List<string>(); foreach (string i in bag) if (me.Inventory.allSlots.Any(s => s != null && s.active && s.IsEmpty)) { me.Inventory.AddItem(i, 1); fits.Add(i); } deepSaved = fits.Where(i => me.Inventory.GetItemCount(i) == 1).ToArray(); Slot used = me.Inventory.allSlots.FirstOrDefault(s => s != null && !s.IsEmpty && s.itemInstance.UniqueName == DeepGear.Squid); if (used != null) used.itemInstance.Uses = 11;
				GrWear(me, DeepGear.Saw, true); GearSlot(me, DeepGear.Saw).itemInstance.Uses = 432; GrWear(me, DeepGear.Crab, true); GearSlot(me, DeepGear.Crab).itemInstance.Uses = 345; foreach (DeepLoot.Bundle b in DeepLoot.Bundles.ToList()) Log("  (a net is here already: " + b.From + ")");
				List<Block> floors = StormSeas.Foundations(); Block stands = null; try { stands = me.BlockCreator.CreateBlockCheat(lamp.Item, floors[0].transform.localPosition + new Vector3(0f, HeadStart.FoundationTop(floors[0], UnityEngine.Object.FindObjectOfType<Raft>()) - floors[0].transform.localPosition.y, 0f), new Vector3(0f, 45f, 0f), DPS.Floor, -1); } catch (Exception e) { Log("  (" + e.Message + ")"); } MonsterCheck(stands != null, "the lamp put down"); DeepHeadOnTable(me, "DI_DeepHeadWhorl");
				DeepLoot.For("Plesiosaur"); DeepLoot.Bundle net = DeepLoot.Drop("Plesiosaur", new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(DeepGear.Paddle, 1), new KeyValuePair<string, int>(DeepMeat.Raw, 4) }, me.transform.position + Vector3.right * 14f); MonsterCheck(net != null, "a net on the water"); Log("  bag: " + string.Join(",", deepSaved)); SaveNow(); yield return new WaitForSeconds(3f);
			}
			else
			{
				string[] want = deepSaved ?? bag.Take(8).ToArray(); foreach (string i in want) MonsterCheck(me.Inventory.GetItemCount(i) == 1, i + ": " + me.Inventory.GetItemCount(i) + " in the bag"); Slot used = me.Inventory.allSlots.FirstOrDefault(s => s != null && !s.IsEmpty && s.itemInstance.UniqueName == DeepGear.Squid); MonsterCheck(used != null && used.itemInstance.Uses == 11, "the used tank has " + (used != null ? used.itemInstance.Uses : 0) + " uses");
				foreach (var w in new[] { new KeyValuePair<string, int>(DeepGear.Saw, 432), new KeyValuePair<string, int>(DeepGear.Crab, 345) }) { Slot_Equip s = GearSlot(me, w.Key); int left = s != null ? s.itemInstance.Uses : 0; MonsterCheck(left <= w.Value && left > w.Value - 30 && DeepGear.Wears(me, w.Key), w.Key + ": worn, " + left + " uses (" + w.Value + " saved)"); }
				Block lampBlock = BlockCreator.GetPlacedBlocks().FirstOrDefault(b => b != null && b.buildableItem == lamp.Item); TrophyModel t = lampBlock != null ? lampBlock.GetComponent<TrophyModel>() : null; for (float w = 0f; w < 25f && t != null && t.Shown == null && !t.Failed; w += Time.unscaledDeltaTime) yield return null; MonsterCheck(t != null && t.Shown != null && Mathf.Abs(Mathf.DeltaAngle(lampBlock.transform.localEulerAngles.y, 45f)) < 1f, "the lamp stands there, turned as it was"); yield return DeepHeadSeen("DI_DeepHeadWhorl"); foreach (Block old in BlockCreator.GetPlacedBlocks().Where(x => x != null && x.buildableItem != null && (x.buildableItem.UniqueName == "DI_DeepHeadWhorl" || x.buildableItem.UniqueName == "Placeable_Table_Basic")).OrderBy(x => x.buildableItem.UniqueName == "DI_DeepHeadWhorl" ? 0 : 1).ToList()) BlockCreator.RemoveBlockNetwork(old, null, true);
				DeepLoot.Bundle net = DeepLoot.Bundles.FirstOrDefault(b => b.From == "Plesiosaur"); MonsterCheck(net != null && net.Items.Sum(x => x.Value) == 5, "the net with its five things"); MonsterCheck(DeepLoot.Beaten("Plesiosaur"), "beaten once: known"); if (lampBlock != null) BlockCreator.RemoveBlockNetwork(lampBlock, null, true); if (net != null) DeepLoot.Take(net); yield return new WaitForSeconds(0.5f); DeepOff(me);
			}
			if (monsterWrong.Count == 0) Log("PASS: deep gear save " + (check ? "check" : "set")); else Fail("deep gear save: " + string.Join("; ", monsterWrong.ToArray()));
		}
		static string[] deepSaved;

		/// <summary>A table on the raft's last foundation with one of the heads on it: the table and the head.</summary>
		static Block[] DeepHeadOnTable(Network_Player me, string head)
		{
			Block under = StormSeas.Foundations().Last(), table = null, made = null; Transform pivot = PetBody.Pivot; Vector3 at = under.transform.localPosition; at.y = HeadStart.FoundationTop(under, UnityEngine.Object.FindObjectOfType<Raft>());
			try
			{
				table = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName("Placeable_Table_Basic"), at, Vector3.zero, DPS.Default, -1); float top = at.y; if (table != null) foreach (Renderer r in table.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, pivot.InverseTransformPoint(new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z)).y);
				made = me.BlockCreator.CreateBlockCheat(DeepGear.Find(head).Item, new Vector3(at.x, top, at.z), new Vector3(0f, 20f, 0f), DPS.Default, -1);
			}
			catch (Exception e) { Log("  (" + e.Message + ")"); }
			MonsterCheck(table != null && made != null && made.transform.localPosition.y > at.y + 0.3f, head + " put on a table"); return new[] { made, table };
		}
		/// <summary>It stands here with its model, over the raft's floor.</summary>
		static IEnumerator DeepHeadSeen(string head)
		{
			Block made = null; TrophyModel t = null; for (float w = 0f; w < 25f && (t == null || t.Shown == null); w += 0.25f) { made = BlockCreator.GetPlacedBlocks().FirstOrDefault(x => x != null && x.buildableItem != null && x.buildableItem.UniqueName == head); t = made != null ? made.GetComponent<TrophyModel>() : null; yield return new WaitForSeconds(0.25f); }
			MonsterCheck(t != null && t.Shown != null && made.transform.localPosition.y > HeadStart.FoundationTop(StormSeas.Foundations().Last(), UnityEngine.Object.FindObjectOfType<Raft>()) + 0.3f, head + " stands on the table with its model");
		}

		[ConsoleCommand(name: "CIMPDeepGear", docs: "Dev, two players in a world 'CI ...': 'CIMPDeepGear host' on the host, within two minutes 'CIMPDeepGear guest' on the joined one. The host lets two nets come up, puts a decoration down and a head on a table and wears the thunder ray tank; the guest sees them, takes one net whole and the other with one free place, wears flippers and a tank that the host sees, lets its ink go, and grills nothing twice")]
		public static void MpDeepGearCommand(string[] args) { bool host = args != null && args.Contains("host"); StartTest(host ? MpDeepHost() : MpDeepGuest()); }

		static IEnumerator MpDeepHost()
		{
			if (!CvInTestWorld("deep gear, two players") || !Raft_Network.IsHost) { Fail("deep gear, two players: 'host' on the host, in a test world"); yield break; }
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(), other = null; for (float w = 0f; w < 120f && other == null; w += 0.5f) { other = Players.All.FirstOrDefault(p => p != null && p != me); if (other == null) yield return new WaitForSeconds(0.5f); } if (other == null) { Fail("deep gear, two players: nobody joined"); yield break; }
			DeepOff(me); GrWear(me, DeepGear.Thunder, true); Vector3 near = other.transform.position + Vector3.right * 12f; DeepLoot.Bundle a = DeepLoot.Drop("Hammerhead", new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(DeepGear.Hammer, 1), new KeyValuePair<string, int>(DeepGear.Squid, 1), new KeyValuePair<string, int>(DeepMeat.Raw, 2) }, near), b = DeepLoot.Drop("Mosasaur", new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(DeepGear.Mosa, 1), new KeyValuePair<string, int>("DI_DeepHeadMosa", 1) }, near + Vector3.forward * 4f);
			List<Block> floors = StormSeas.Foundations(); Block stands = null; try { stands = me.BlockCreator.CreateBlockCheat(DeepGear.Find("DI_DeepNeck").Item, floors[0].transform.localPosition + new Vector3(0f, HeadStart.FoundationTop(floors[0], UnityEngine.Object.FindObjectOfType<Raft>()) - floors[0].transform.localPosition.y, 0f), new Vector3(0f, 30f, 0f), DPS.Floor, -1); } catch (Exception e) { Log("  (" + e.Message + ")"); }
			Block[] desk = DeepHeadOnTable(me, "DI_DeepHeadCrab");
			MonsterCheck(stands != null && a != null && b != null, "two nets on the water, a skeleton on the raft; now 'CIMPDeepGear guest' on the other"); int inks = DeepGear.Inks; bool fins = false, tank = false, ink = false, hid = false, first = false, second = false;
			for (float w = 0f; w < 180f && !(fins && tank && ink && hid && first && second); w += 0.1f) { fins |= DeepGear.Wears(other, DeepGear.Hammer); tank |= DeepGear.Wears(other, DeepGear.Squid); ink |= DeepGear.Inks > inks; hid |= DeepGear.Hidden(other); first |= a != null && !DeepLoot.Bundles.Contains(a); second |= b != null && !DeepLoot.Bundles.Contains(b); yield return new WaitForSeconds(0.1f); }
			MonsterCheck(first && second, "the guest emptied both nets (" + first + ", " + second + ")"); MonsterCheck(fins && tank, "the guest's flippers and tank seen here (" + fins + ", " + tank + ")"); MonsterCheck(ink && hid, "its ink seen here, and it is hidden (" + ink + ", " + hid + ")"); yield return new WaitForSeconds(3f); if (stands != null) BlockCreator.RemoveBlockNetwork(stands, null, true); foreach (Block d in desk) if (d != null) BlockCreator.RemoveBlockNetwork(d, null, true); DeepOff(me);
			if (monsterWrong.Count == 0) Log("PASS: deep gear, two players, host"); else Fail("deep gear, two players, host: " + string.Join("; ", monsterWrong.ToArray()));
		}

		static IEnumerator MpDeepGuest()
		{
			if (Raft_Network.IsHost) { Fail("deep gear, two players: 'guest' on the joined player"); yield break; }
			monsterWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(), host = Players.All.FirstOrDefault(p => p != null && p != me); DeepLoot.Bundle a = null, b = null; for (float w = 0f; w < 120f && (a == null || b == null); w += 0.5f) { a = DeepLoot.Bundles.FirstOrDefault(x => x.From == "Hammerhead"); b = DeepLoot.Bundles.FirstOrDefault(x => x.From == "Mosasaur"); yield return new WaitForSeconds(0.5f); }
			if (a == null || b == null) { Fail("deep gear, two players: no nets here (run 'host' first)"); yield break; }
			for (float w = 0f; w < 25f && (a.Shown == null || !a.Shown.Shown); w += Time.deltaTime) yield return null; MonsterCheck(a.Shown != null && a.Shown.Shown && a.Items.Sum(x => x.Value) == 4 && b.Items.Count == 2, "two nets seen with what is in them"); MonsterCheck(host != null && DeepGear.Wears(host, DeepGear.Thunder) && host.GetComponentInChildren<DeepLight>(true) != null, "the host's tank and its light seen here");
			Block neck = null; for (float w = 0f; w < 25f; w += 0.25f) { neck = BlockCreator.GetPlacedBlocks().FirstOrDefault(x => x != null && x.buildableItem != null && x.buildableItem.UniqueName == "DI_DeepNeck"); TrophyModel t = neck != null ? neck.GetComponent<TrophyModel>() : null; if (t != null && t.Shown != null) break; yield return new WaitForSeconds(0.25f); } MonsterCheck(neck != null && neck.GetComponent<TrophyModel>().Shown != null, "the host's decoration stands here with its model"); yield return DeepHeadSeen("DI_DeepHeadCrab");
			List<Slot> bag = me.Inventory.allSlots.Where(s => s != null && s.active && s.slotType != SlotType.Equipment).ToList(); foreach (Slot s in bag) s.Reset(); DeepLoot.Take(a); for (float w = 0f; w < 8f && DeepHas(me) < 4; w += 0.1f) yield return new WaitForSeconds(0.1f); yield return new WaitForSeconds(0.5f); MonsterCheck(DeepHas(me) == 4 && !DeepLoot.Bundles.Contains(a), "the first net: " + DeepLoot.LastGot + ", gone");
			Item_Base plank = ItemManager.GetItemByName("Plank"); foreach (Slot s in bag) s.Reset(); foreach (Slot s in bag.Skip(1)) s.SetItem(new ItemInstance(plank, plank.settings_Inventory.StackSize, plank.MaxUses)); DeepLoot.Take(b); for (float w = 0f; w < 8f && DeepHas(me) < 1; w += 0.1f) yield return new WaitForSeconds(0.1f); yield return new WaitForSeconds(0.5f); MonsterCheck(DeepHas(me) == 1 && DeepLoot.Bundles.Contains(b) && b.Items.Sum(x => x.Value) == 1, "the second net with one free place: one thing taken, one left in it");
			foreach (Slot s in bag.Skip(1)) s.Reset(); DeepLoot.Take(b); for (float w = 0f; w < 8f && DeepHas(me) < 2; w += 0.1f) yield return new WaitForSeconds(0.1f); MonsterCheck(DeepHas(me) == 2, "then the rest");
			GrWear(me, DeepGear.Hammer, true); GrWear(me, DeepGear.Squid, true); Vector3 back = me.transform.position, deep = back + new Vector3(25f, -12f, 0f); PlayerMove.To(me, deep, ControllerType.Water); yield return DeepUnder(me, deep, 1f); int inks = DeepGear.Inks; ComponentManager<Network_Host>.Value.DamageEntity(me.Stats, null, 10f, me.transform.position + Vector3.up, Vector3.forward, EntityType.Enemy); yield return DeepUnder(me, deep, 3f); MonsterCheck(DeepGear.Inks == inks + 1, "a bite: one cloud of ink seen here (" + (DeepGear.Inks - inks) + ")");
			OnRaftCommand(); yield return new WaitForSeconds(2f); DeepOff(me); foreach (Slot s in bag) s.Reset(); KeepAlive(me); if (monsterWrong.Count == 0) Log("PASS: deep gear, two players, guest"); else Fail("deep gear, two players, guest: " + string.Join("; ", monsterWrong.ToArray()));
		}
	}
}
