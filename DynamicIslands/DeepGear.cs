using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the ten big sea monsters leave: a pair of flippers or an oxygen tank made of the animal (29200-29209), a decoration (DeepDecor, 29210-29219) and
	/// meat (DeepMeat, 29220-29221) and its head (DeepHeads, 29222-29231). Flippers and tanks are copies of Raft's own, worn out by use as those are, better the harder the animal, each with one thing of its own.
	/// Never made, found or sold: only won. What is in this file: the gear and what it does; DeepLoot has who leaves what and the bundle it floats in.
	/// </summary>
	public static class DeepGear
	{
		public const int FirstIndex = 29200;
		public const string Squid = "DI_SquidTank", Hammer = "DI_HammerFlippers", Thunder = "DI_ThunderTank", Whorl = "DI_WhorlFlippers", Saw = "DI_SawFlippers", Mosa = "DI_MosaTank", Paddle = "DI_PaddleFlippers", Crab = "DI_CrabTank", Plate = "DI_PlateTank", Jet = "DI_NautilusFlippers";
		/// <summary>By how hard the animal is: medium a little better than Raft's own, hard clearly better, very hard the best there is (the pearl ones: speed 2.25,
		/// air 0.42, uses 2). Speed: what Raft's flippers add, times this. Air: what is used with one of Raft's tanks on, times this. Uses: how long it lasts, times Raft's.</summary>
		public const float SwimMedium = 1.25f, SwimHard = 1.75f, AirHard = 0.6f, AirBest = 0.36f, AirMosa = 0.33f, UsesMedium = 1.5f, UsesHard = 2f, UsesCrab = 3f, UsesBest = 4f;
		public const float Notices = 0.7f, Harder = 1.25f, Cut = 8f, UpDown = 1.5f, JetPush = 1.9f, JetLasts = 0.9f, JetRests = 5f, InkLasts = 10f, InkRests = 15f, Shield = 0.65f;

		static List<Upgrade> items;
		/// <summary>All of it, made once (ExtraUpgrades.Everything registers them with the rest).</summary>
		public static List<Upgrade> Items { get { return items ?? (items = Defs().Concat(DeepDecor.Defs()).Concat(DeepMeat.Defs()).Concat(DeepHeads.Defs()).ToList()); } }
		public static Upgrade Find(string name) { return Items.FirstOrDefault(u => u.Name == name); }
		static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [deep gear] " + msg); }

		static Upgrade It(int i, string name, bool tank, string display, float better, float uses, string text)
		{
			return new Upgrade { Index = FirstIndex + i, Name = name, BaseName = tank ? "OxygenBottle" : "Flipper", Display = display, Tint = Color.white, ShineColor = Color.white, Description = text, Gear = true, Sculpted = true, CostFactor = 0, OwnCost = "", UsesTimes = uses, Worn = e => Better(e, tank, better) };
		}
		static void Better(Equipment e, bool tank, float by) { Traverse f = Traverse.Create(e).Field(tank ? "oxygenLostMultiplier" : "swimSpeedMultiplier"); if (f.FieldExists()) f.SetValue(tank ? f.GetValue<float>() * by : 1f + (f.GetValue<float>() - 1f) * by); }

		static List<Upgrade> Defs()
		{
			return new List<Upgrade>
			{
				It(0, Squid, true, "Squid hide tank", AirBest, UsesBest, "Your breath lasts almost three times as long as with a plain tank. When something bites you it lets out a cloud of ink, and whatever hunts you loses you for a while."),
				It(1, Hammer, false, "Hammerhead fins", SwimMedium, UsesMedium, "A little faster than plain flippers, and they move like one of the family: sharks notice you later and soon give up."),
				It(2, Thunder, true, "Thunder ray tank", AirHard, UsesHard, "Your breath lasts much longer than with a plain tank, and its stripes light up the water round you."),
				It(3, Whorl, false, "Tooth whorl fins", SwimHard, UsesHard, "Much faster than plain flippers. In the water your weapons hit a quarter harder."),
				It(4, Saw, false, "Sawfish fins", SwimMedium, UsesMedium, "A little faster than plain flippers. Whatever bites you in the water cuts itself on them."),
				It(5, Mosa, true, "Mosasaur bone tank", AirMosa, UsesBest, "Your breath lasts three times as long as with a plain tank, and one gulp of air at the surface fills it up."),
				It(6, Paddle, false, "Long-neck paddles", SwimHard, UsesHard, "Much faster than plain flippers, and half as fast again straight up and down."),
				It(7, Crab, true, "Crab shell tank", AirHard, UsesCrab, "Your breath lasts much longer than with a plain tank, and the shell holds out three times as long."),
				It(8, Plate, true, "Armoured tank", AirBest, UsesBest, "Your breath lasts almost three times as long as with a plain tank. Bites in the water hurt a third less."),
				It(9, Jet, false, "Nautilus jet fins", SwimMedium, UsesMedium, "A little faster than plain flippers, with a strong push each time you set off."),
			};
		}

		/// <summary>After all are registered.</summary>
		internal static void Link() { DeepMeat.Link(); }

		#region Who wears what

		static readonly Dictionary<string, HashSet<Network_Player>> worn = new Dictionary<string, HashSet<Network_Player>>(); static bool any;
		/// <summary>A piece was put on or taken off (ExtraUpgrades.WornChanged, on every machine, for every player).</summary>
		internal static void Changed(Upgrade u, Equipment e, bool on)
		{
			if (u.Index < FirstIndex || u.Index > FirstIndex + 9 || !Items.Contains(u)) return; Network_Player p = Traverse.Create(e).Field("playerNetwork").GetValue<Network_Player>(); HashSet<Network_Player> who;
			if (!worn.TryGetValue(u.Name, out who)) worn[u.Name] = who = new HashSet<Network_Player>(); who.RemoveWhere(x => x == null); if (p == null) return; if (on) who.Add(p); else who.Remove(p);
			any = worn.Values.Any(w => w.Count > 0); if (u.Name == Thunder) DeepLight.Put(p, on);
		}
		public static bool Wears(Network_Player p, string what) { HashSet<Network_Player> who; return any && p != null && worn.TryGetValue(what, out who) && who.Contains(p); }
		static bool Mine(string what, out Network_Player me) { me = any ? RAPI.GetLocalPlayer() : null; return me != null && Wears(me, what); }
		static bool Wet(Network_Player p) { PersonController c = p != null ? p.PersonController : null; return c != null && c.controllerType == ControllerType.Water; }

		/// <summary>Host: the shark takes its time with this one (OreWorn's necklace does the same).</summary>
		internal static bool Quiet(Network_Player p) { return Wears(p, Hammer) || Hidden(p); }

		#endregion

		#region Ink

		static readonly Dictionary<ulong, float> inked = new Dictionary<ulong, float>(); static float inkNext;
		/// <summary>Tests: how often each thing worked on this machine.</summary>
		public static int Inks, Cuts, Jets, Gulps, Shielded, Hits;
		/// <summary>Host: in a cloud of ink. Nothing in the sea sees this player.</summary>
		public static bool Hidden(Network_Player p) { float till; return p != null && inked.Count > 0 && inked.TryGetValue(p.steamID.Id, out till) && Time.time < till; }
		/// <summary>How far a sea monster sees a player, of what it usually does (MonsterBrain).</summary>
		internal static float Seen(Network_Player p) { return Hidden(p) ? 0f : 1f; }
		/// <summary>Host: a tank has let its ink go.</summary>
		internal static void Ink(ulong who) { inked[who] = Time.time + InkLasts; }
		/// <summary>Everybody sees it: a dark cloud that spreads and hangs there for a while.</summary>
		internal static void Cloud(Vector3 at) { Inks++; new GameObject("CI_DeepInk").AddComponent<DeepInk>().transform.position = at; }

		#endregion

		#region What it does when its player is hit, hits or swims

		/// <summary>This player is about to be hurt by an animal (PlayerStats.Damage, on the player's own machine).</summary>
		internal static void Before(PlayerStats stats, ref float damage, EntityType by)
		{
			if (!any || by != EntityType.Enemy || damage <= 0f) return; Network_Player me; if (!Mine(Plate, out me) || me.Stats != stats || !Wet(me)) return; damage *= Shield; Shielded++;
		}
		internal static void After(PlayerStats stats, float damage, EntityType by)
		{
			if (!any || by != EntityType.Enemy || damage <= 0f) return; Network_Player me = RAPI.GetLocalPlayer(); if (me == null || me.Stats != stats || !Wet(me)) return;
			if (Wears(me, Squid) && Time.time >= inkNext) { inkNext = Time.time + InkRests; DeepLoot.Ask("ink", 0, OreWorld.Txt(me.transform.position + Vector3.up * 0.6f)); }
			if (Wears(me, Saw)) CutBack(me);
		}
		/// <summary>The nearest hunter in reach cuts itself.</summary>
		static void CutBack(Network_Player me)
		{
			Network_Host host = ComponentManager<Network_Host>.Value; if (host == null) return; Vector3 at = me.transform.position + Vector3.up * 0.8f; AI_NetworkBehaviour near = null; float best = 6f;
			foreach (AI_NetworkBehaviour a in UnityEngine.Object.FindObjectsOfType<AI_NetworkBehaviour>())
			{
				if (a == null || a.networkEntity == null || a.networkEntity.IsDead || !LevelRules.IsMonster(a.behaviourType) || !OreHand.OfTheSea(a.networkEntity)) continue; MonsterBody body = a.GetComponentInChildren<MonsterBody>(); if (body != null && !body.HitBoxesAreOn) continue;
				float d = body != null ? body.HitBoxDistance(at) : Vector3.Distance(a.transform.position, at) - 1f; if (d < best) { best = d; near = a; }
			}
			if (near == null) return; Cuts++; host.DamageEntity(near.networkEntity, near.transform, Cut, at + (near.transform.position - at).normalized * 0.8f, Vector3.up, EntityType.Player, null);
		}

		/// <summary>This machine's player swims: after Raft has worked out where to (units a second). Up and down faster with the paddles, a push off with the jet fins.</summary>
		internal static void Swims(PersonController pc, ref Vector3 move, float falling)
		{
			if (!any) return; Network_Player me = RAPI.GetLocalPlayer(); if (me == null || me.PersonController != pc) return;
			if (Mathf.Abs(falling) < 0.01f && Wears(me, Paddle)) move.y *= UpDown;
			if (!Wears(me, Jet)) return; float now = Time.time; bool going = pc.moving && move.sqrMagnitude > 0.5f;
			if (going && !went && now >= jetNext) { jetFrom = now; jetNext = now + JetRests; Jets++; MonsterFx.Bubbles(me.transform.position, 0.6f, 24); } went = going; if (!going) jetFrom = -10f;
			float t = (now - jetFrom) / JetLasts; if (t < 1f) { float y = move.y; move *= 1f + JetPush * (1f - t * t); if (Mathf.Abs(falling) >= 0.01f) move.y = y; }
		}
		static bool went; static float jetFrom = -10f, jetNext;

		/// <summary>A hand weapon hits something (MeleeWeapon.OnHitEntity).</summary>
		internal static bool HitsHarder { get { Network_Player me; return Mine(Whorl, out me) && Wet(me); } }

		static bool under;
		internal static void Tick()
		{
			if (!any) { under = false; return; } Network_Player me; if (!Mine(Mosa, out me)) { under = false; return; }
			bool now = OreWorn.Under; if (under && !now && me.Stats != null && me.Stats.stat_oxygen != null) { Stat_Oxygen o = me.Stats.stat_oxygen; if (o.Value < o.Max * 0.98f) { o.Value = o.Max; Gulps++; } } under = now;
		}
		internal static void Reset() { inked.Clear(); inkNext = jetNext = 0f; went = under = false; jetFrom = -10f; }

		#endregion
	}

	/// <summary>
	/// Who of the ten leaves what, and how it comes to the players. A body sinks, so what it leaves comes up in a net with floats that lies on the water
	/// (DeepBundle) until somebody has taken all of it: nothing on the sea bed, nothing inside a rock, and a full bag leaves the rest in the net. The host rolls
	/// it, keeps it in the world's own mod file ("deepbundle", "deepbeaten") and tells the others; who takes asks the host.
	/// </summary>
	public static class DeepLoot
	{
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
		/// <summary>Creature (MonsterKind.Name), its gear, its decoration, meat from and to, its head. In the order of the item numbers.</summary>
		static readonly string[][] table =
		{
			new[] { "ColossalSquid", DeepGear.Squid, "DI_DeepSquidLamp", "3", "4", "DI_DeepHeadSquid" }, new[] { "Hammerhead", DeepGear.Hammer, "DI_DeepSeaHammer", "2", "3", "DI_DeepHeadHammer" }, new[] { "ThunderRay", DeepGear.Thunder, "DI_DeepRayKite", "2", "3", "DI_DeepHeadRay" },
			new[] { "WhorlShark", DeepGear.Whorl, "DI_DeepWhorl", "2", "4", "DI_DeepHeadWhorl" }, new[] { "Sawfish", DeepGear.Saw, "DI_DeepSaw", "2", "3", "DI_DeepHeadSaw" }, new[] { "Mosasaur", DeepGear.Mosa, "DI_DeepJaws", "3", "4", "DI_DeepHeadMosa" }, new[] { "Plesiosaur", DeepGear.Paddle, "DI_DeepNeck", "3", "4", "DI_DeepHeadPlesio" },
			new[] { "DeepSpiderCrab", DeepGear.Crab, "DI_DeepCrabGarden", "2", "3", "DI_DeepHeadCrab" }, new[] { "ArmouredFish", DeepGear.Plate, "DI_DeepPlateShield", "3", "4", "DI_DeepHeadArmoured" }, new[] { "GiantNautilus", DeepGear.Jet, "DI_DeepShellLamp", "2", "3", "DI_DeepHeadNautilus" },
		};
		static string[] Row(string creature) { return table.FirstOrDefault(r => r[0] == creature); }
		public static IEnumerable<string> Creatures { get { return table.Select(r => r[0]); } }
		/// <summary>One of the ten: its body gives nothing, all comes up in the net.</summary>
		public static bool Is(string creature) { return Row(creature) != null; }
		public static string GearOf(string creature) { string[] r = Row(creature); return r != null ? r[1] : null; }
		public static string DecorOf(string creature) { string[] r = Row(creature); return r != null ? r[2] : null; }
		public static string HeadOf(string creature) { string[] r = Row(creature); return r != null ? r[5] : null; }
		public const int DecorOneIn = 3;

		static readonly HashSet<string> beaten = new HashSet<string>();
		public static bool Beaten(string creature) { return beaten.Contains(creature); }

		/// <summary>Host: what one of them leaves this time, item and number: its flippers or tank and its head always, two to four steaks, and its decoration - the first time it is
		/// beaten in this world always, later one time in three. Remembers that it was beaten. Empty for any other creature and on a client.</summary>
		public static List<KeyValuePair<string, int>> For(string creature)
		{
			var l = new List<KeyValuePair<string, int>>(); string[] r = Row(creature); if (r == null || !Raft_Network.IsHost) return l;
			l.Add(new KeyValuePair<string, int>(r[1], 1)); l.Add(new KeyValuePair<string, int>(r[5], 1)); if (beaten.Add(creature) || UnityEngine.Random.Range(0, DecorOneIn) == 0) l.Add(new KeyValuePair<string, int>(r[2], 1));
			l.Add(new KeyValuePair<string, int>(DeepMeat.Raw, UnityEngine.Random.Range(int.Parse(r[3], Inv), int.Parse(r[4], Inv) + 1))); return l;
		}

		#region The nets

		/// <summary>One on the water. At: where (y: no lower than this, for one that had to lie on land).</summary>
		public sealed class Bundle { public int Id; public string From; public Vector3 At; public List<KeyValuePair<string, int>> Items = new List<KeyValuePair<string, int>>(); public DeepBundle Shown; internal float Far; }
		static readonly List<Bundle> bundles = new List<Bundle>(); static int nextId = 1; static readonly HashSet<uint> done = new HashSet<uint>(); const float Floats = -50f; const float TooFar = 260f;
		public static IList<Bundle> Bundles { get { return bundles.AsReadOnly(); } }

		/// <summary>One of the ten has died (MonsterBody.Die, on every machine). old: it lay there dead before this machine saw it.</summary>
		internal static void Died(MonsterBody b, bool old)
		{
			if (old || !Raft_Network.IsHost || b == null || b.Kind == null || b.Ai == null || !Is(b.Kind.Name) || !done.Add(b.Ai.ObjectIndex)) return; List<KeyValuePair<string, int>> l = For(b.Kind.Name);
			foreach (KeyValuePair<string, int> x in MonsterKinds.RollLoot(b.Kind, b.Ai.ObjectIndex)) if (l.All(y => y.Key != x.Key)) l.Add(x); Drop(b.Kind.Name, l, b.transform.position);
		}

		/// <summary>Host: a net with these things comes up near a place.</summary>
		public static Bundle Drop(string from, List<KeyValuePair<string, int>> things, Vector3 near)
		{
			var b = new Bundle { Id = nextId++, From = from ?? "", Items = things.Where(x => x.Value > 0 && ItemManager.GetItemByName(x.Key) != null).ToList() }; if (b.Items.Count == 0) return null;
			b.At = Spot(near, 0f); bundles.Add(b); Tell(); Say(b); Send("new", b.Id.ToString(Inv), ""); MonsterFx.Bubbles(new Vector3(b.At.x, OreHand.SeaAt(b.At), b.At.z), 1.5f, 40); return b;
		}
		static void Say(Bundle b) { Network_Player me = RAPI.GetLocalPlayer(); if (me == null || (Flat(me.transform.position) - Flat(b.At)).magnitude > 160f) return; MonsterKind k = MonsterKinds.Of(b.From); DynamicIslands.Notify("What the " + (k != null ? k.Label.ToLowerInvariant() : "monster") + " leaves behind comes up in a net. Look for it on the water.", false, 8); }
		static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

		/// <summary>The nearest open water: no ground, no roof and no raft over or just under it. None near: at the nearest player's feet.</summary>
		static Vector3 Spot(Vector3 near, float from)
		{
			for (float r = from; r <= 90f; r += r < 16f ? 2f : 5f) { int n = r < 0.1f ? 1 : Mathf.Clamp(Mathf.RoundToInt(r), 8, 24); float turn = UnityEngine.Random.value * 6.28f; for (int i = 0; i < n; i++) { float a = turn + i * Mathf.PI * 2f / n; Vector3 p = new Vector3(near.x + Mathf.Cos(a) * r, 0f, near.z + Mathf.Sin(a) * r); if (Open(p)) return new Vector3(p.x, Floats, p.z); } }
			Network_Player who = Players.All.Where(p => p != null).OrderBy(p => (p.transform.position - near).sqrMagnitude).FirstOrDefault(); return who != null ? who.FeetPosition + who.transform.forward * 0.8f : new Vector3(near.x, Floats, near.z);
		}
		static readonly RaycastHit[] hits = new RaycastHit[24];
		static bool Open(Vector3 p)
		{
			float sea = OreHand.SeaAt(p); int n = Physics.SphereCastNonAlloc(new Vector3(p.x, sea + 120f, p.z), 0.8f, Vector3.down, hits, 121.6f, ~0, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) { Collider c = hits[i].collider; if (c == null || c.GetComponentInParent<Network_Player>() != null || c.GetComponentInParent<AI_NetworkBehaviour>() != null || c.GetComponentInParent<UltimateWater.Water>() != null || c.GetComponentInParent<DeepBundle>() != null || c.GetComponentInParent<PickupItem_Networked>() != null) continue; return false; } return true;
		}

		static float look;
		internal static void Tick()
		{
			if (!LoadSceneManager.IsGameSceneLoaded || RAPI.GetLocalPlayer() == null) return; DeepGear.Tick(); for (int i = 0; i < bundles.Count; i++) if (bundles[i].Shown == null) bundles[i].Shown = DeepBundle.Make(bundles[i]);
			if (!Raft_Network.IsHost || bundles.Count == 0 || Time.time < look) return; look = Time.time + 2f; Transform raft = PetBody.Pivot; if (raft == null) return;
			// (the raft has gone on without it: it drifts after the raft)
			foreach (Bundle b in bundles) { bool left = Players.All.All(p => p == null || (Flat(p.transform.position) - Flat(b.At)).magnitude > TooFar); if (!left) { b.Far = 0f; continue; } if (b.Far <= 0f) { b.Far = Time.time; continue; } if (Time.time - b.Far < 45f) continue; b.Far = 0f; Network_Player me = Players.All.First(p => p != null); b.At = Spot(me.transform.position, 14f); if (b.Shown != null) b.Shown.Moved(); Tell(); Send("after", "", ""); After(); }
		}
		static void After() { DynamicIslands.Notify("A net you left behind has drifted after you.", false, 6); }

		/// <summary>How many of it this player's bag still takes, with the free places already spoken for taken off.</summary>
		static int Fits(PlayerInventory bag, Item_Base item, int want, ref int free)
		{
			int stack = Mathf.Max(1, item.settings_Inventory.StackSize), room = 0; foreach (Slot s in bag.allSlots) if (s != null && s.active && s.slotType != SlotType.Equipment && !s.IsEmpty && stack > 1 && s.itemInstance != null && s.itemInstance.UniqueIndex == item.UniqueIndex) room += Mathf.Max(0, stack - s.itemInstance.Amount);
			if (room >= want) return want; int more = Mathf.Min(free, Mathf.CeilToInt((want - room) / (float)stack)); free -= more; return Mathf.Min(want, room + more * stack);
		}
		/// <summary>This machine's player takes what fits.</summary>
		internal static void Take(Bundle b)
		{
			Network_Player me = RAPI.GetLocalPlayer(); PlayerInventory bag = me != null ? me.Inventory : null; if (bag == null || b == null) return; int free = bag.allSlots.Count(s => s != null && s.active && s.slotType != SlotType.Equipment && s.IsEmpty); var ask = new List<KeyValuePair<string, int>>();
			foreach (KeyValuePair<string, int> x in b.Items) { Item_Base i = ItemManager.GetItemByName(x.Key); if (i == null) continue; int n = Fits(bag, i, x.Value, ref free); if (n > 0) ask.Add(new KeyValuePair<string, int>(x.Key, n)); }
			if (ask.Count == 0) { DynamicIslands.Notify("Your bag is full. The net keeps the rest.", false, 5); return; } Ask("take", b.Id, Text(ask));
		}

		#endregion

		#region Asked and told

		internal static void Ask(string what, int id, string data) { if (Raft_Network.IsHost) Answer(what, id, data, OreWorld.Me); else IslandNetwork.SendToTheHost(new IslandNetMessage { Kind = IslandNetMessage.Deep, Name = "ask", Index = id, Data = what + "|" + data }); }
		static void Answer(string what, int id, string data, ulong who)
		{
			if (what == "ink") { DeepGear.Ink(who); Vector3 at = OreWorld.Vec(data); Send("ink", data, ""); DeepGear.Cloud(at); return; } if (what != "take") return;
			Bundle b = bundles.FirstOrDefault(x => x.Id == id); if (b == null) return; var got = new List<KeyValuePair<string, int>>();
			foreach (KeyValuePair<string, int> x in Things(data)) { int i = b.Items.FindIndex(y => y.Key == x.Key); if (i < 0) continue; int n = Mathf.Min(x.Value, b.Items[i].Value); if (n <= 0) continue; got.Add(new KeyValuePair<string, int>(x.Key, n)); if (n == b.Items[i].Value) b.Items.RemoveAt(i); else b.Items[i] = new KeyValuePair<string, int>(x.Key, b.Items[i].Value - n); }
			if (got.Count == 0) return; if (b.Items.Count == 0) Gone(b); Tell(); SaveSoon.Request("a net from the sea"); if (who == OreWorld.Me) Into(got, b.Items.Count); else Send("got", who.ToString(Inv) + "|" + b.Items.Count.ToString(Inv) + "|" + Text(got), "");
		}
		static void Into(List<KeyValuePair<string, int>> got, int left)
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null || me.Inventory == null) return; foreach (KeyValuePair<string, int> x in got) { me.Inventory.AddItem(x.Key, x.Value); QuestSteps.Gathered(x.Key, x.Value); } LastGot = Text(got); if (left > 0) DynamicIslands.Notify("Your bag is full. The net keeps the rest.", false, 5);
		}
		/// <summary>Tests: what this player was given last.</summary>
		internal static string LastGot = "";

		static string Text(IEnumerable<KeyValuePair<string, int>> l) { return string.Join(",", l.Select(x => x.Key + "*" + x.Value.ToString(Inv)).ToArray()); }
		static List<KeyValuePair<string, int>> Things(string s) { var l = new List<KeyValuePair<string, int>>(); foreach (string x in (s ?? "").Split(',')) { int cut = x.LastIndexOf('*'), n; if (cut > 0 && int.TryParse(x.Substring(cut + 1), NumberStyles.Integer, Inv, out n) && n > 0) l.Add(new KeyValuePair<string, int>(x.Substring(0, cut), n)); } return l; }
		static string Line(Bundle b) { return b.Id.ToString(Inv) + ":" + b.From + ":" + OreWorld.N(b.At.x) + ":" + OreWorld.N(b.At.y) + ":" + OreWorld.N(b.At.z) + ":" + Text(b.Items); }
		static Bundle Parse(string s) { string[] f = (s ?? "").Split(':'); int id; if (f.Length < 6 || !int.TryParse(f[0], out id)) return null; var b = new Bundle { Id = id, From = f[1], At = new Vector3(OreWorld.F(f[2]), OreWorld.F(f[3]), OreWorld.F(f[4])), Items = Things(f[5]) }; return b.Items.Count > 0 ? b : null; }
		static void Send(string name, string data, string more) { if (Raft_Network.IsHost) IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.Deep, Name = name, Data = data + more }); }
		static string Lines() { return string.Join(";", bundles.Select(Line).ToArray()); }
		static void Tell() { Send("all", Lines(), ""); }
		static void Gone(Bundle b) { bundles.Remove(b); if (b.Shown != null) UnityEngine.Object.Destroy(b.Shown.gameObject); }

		/// <summary>Host: for a player who joins.</summary>
		internal static IslandNetMessage Message() { return bundles.Count == 0 ? null : new IslandNetMessage { Kind = IslandNetMessage.Deep, Name = "all", Data = Lines() }; }
		internal static void OnMessage(IslandNetMessage m, Network_UserId from)
		{
			if (Raft_Network.IsHost) { if (m.Name == "ask") { int cut = (m.Data ?? "").IndexOf('|'); if (cut > 0) Answer(m.Data.Substring(0, cut), m.Index, m.Data.Substring(cut + 1), from.Id); } return; }
			switch (m.Name)
			{
				case "all":
					List<Bundle> now = (m.Data ?? "").Split(';').Select(Parse).Where(b => b != null).ToList();
					foreach (Bundle b in bundles.ToList()) { Bundle n = now.FirstOrDefault(x => x.Id == b.Id); if (n == null) { Gone(b); continue; } b.Items = n.Items; if ((Flat(b.At) - Flat(n.At)).sqrMagnitude > 0.01f || b.At.y != n.At.y) { b.At = n.At; if (b.Shown != null) b.Shown.Moved(); } now.Remove(n); } bundles.AddRange(now); break;
				case "new": { int id; Bundle b = int.TryParse(m.Data, out id) ? bundles.FirstOrDefault(x => x.Id == id) : null; if (b != null) Say(b); break; }
				case "after": After(); break;
				case "ink": DeepGear.Cloud(OreWorld.Vec(m.Data)); break;
				case "got": { string[] f = (m.Data ?? "").Split('|'); int left; if (f.Length > 2 && f[0] == OreWorld.Me.ToString(Inv) && int.TryParse(f[1], out left)) Into(Things(f[2]), left); break; }
			}
		}

		#endregion

		#region Kept with the world

		internal static void Reset() { foreach (Bundle b in bundles) if (b.Shown != null) UnityEngine.Object.Destroy(b.Shown.gameObject); bundles.Clear(); beaten.Clear(); done.Clear(); nextId = 1; look = 0f; DeepGear.Reset(); }
		internal static bool ReadLine(string key, string value)
		{
			switch (key)
			{
				case "deepbundle": Bundle b = Parse(value); if (b != null) { bundles.Add(b); nextId = Mathf.Max(nextId, b.Id + 1); } return true;
				case "deepbeaten": foreach (string s in value.Split(',')) if (Is(s)) beaten.Add(s); return true;
			}
			return false;
		}
		internal static IEnumerable<string> WriteLines() { var l = new List<string>(); if (!Raft_Network.IsHost) return l; if (beaten.Count > 0) l.Add("@deepbeaten=" + string.Join(",", beaten.ToArray())); foreach (Bundle b in bundles) l.Add("@deepbundle=" + Line(b)); return l; }
		internal static bool HasState { get { return beaten.Count > 0 || bundles.Count > 0; } }
		internal static void OnWorldShift(Vector3 shift) { foreach (Bundle b in bundles) { b.At -= shift; if (b.Shown != null) b.Shown.Moved(); } }

		#endregion
	}

	/// <summary>The net on the water: rides the waves, shines a little in the dark, and the use key takes what is in it.</summary>
	public sealed class DeepBundle : MonoBehaviour, IRaycastable
	{
		DeepLoot.Bundle of; Renderer look; Light lamp; float wait, check; public bool Shown { get { return look != null; } }
		internal static DeepBundle Make(DeepLoot.Bundle b)
		{
			var go = new GameObject("CI_DeepBundle"); go.transform.position = b.At; DeepBundle d = go.AddComponent<DeepBundle>(); d.of = b; SphereCollider c = go.AddComponent<SphereCollider>(); c.radius = 0.75f; c.center = Vector3.up * 0.15f; c.isTrigger = false;
			try { GameObject h = CustomNote.InteractHolder(go); h.GetComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { d }); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [deep gear] net: " + e.Message); } d.Update(); return d;
		}
		internal void Moved() { Place(); }
		void Place() { float t = Time.time + of.Id * 1.3f; transform.position = new Vector3(of.At.x, Mathf.Max(OreHand.SeaAt(of.At), of.At.y), of.At.z); transform.rotation = Quaternion.Euler(5f * Mathf.Sin(t * 0.8f), of.Id * 57f, 6f * Mathf.Sin(t * 1.05f + 1f)); }
		void Update()
		{
			if (of == null) return; Camera cam = Camera.main; if (cam != null && (cam.transform.position - of.At).sqrMagnitude > 500f * 500f) { if (lamp != null) lamp.enabled = false; return; } Place();
			if (look == null) { MonsterLooks.Look l = MonsterLooks.Want("DeepBundle", true); if (l.Ready && l.Mesh != null) look = OreBlock.Hang(transform, l, null, 0, false); }
			if (Time.time < check) return; check = Time.time + 0.5f; bool lit = NightDanger.IsNight; if (lit && lamp == null) { var o = new GameObject("Light"); o.transform.SetParent(transform, false); o.transform.localPosition = Vector3.up * 1.0f; lamp = o.AddComponent<Light>(); lamp.type = LightType.Point; lamp.color = new Color(0.6f, 1f, 0.85f); lamp.range = 9f; lamp.intensity = 1.5f; lamp.shadows = LightShadows.None; lamp.bounceIntensity = 0f; } if (lamp != null) lamp.enabled = lit;
		}
		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; if (hints == null || of == null) return; hints.ShowText("Take it out of the net:\n" + string.Join("\n", of.Items.Select(x => ContentCatalog.ItemLabel(x.Key) + (x.Value > 1 ? " \u00D7" + x.Value : "")).ToArray()), CustomNote.InteractKey, 0, 0, true);
			if (!CustomNote.InteractPressed() || Time.time < wait) return; wait = Time.time + 0.6f; DeepLoot.Take(of);
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }
	}

	/// <summary>The thunder ray tank's light: blue, on the player who wears it, for all to see; a little livelier now and then.</summary>
	sealed class DeepLight : MonoBehaviour
	{
		Light l; float seed;
		internal static void Put(Network_Player p, bool on)
		{
			DeepLight d = p.GetComponentInChildren<DeepLight>(true); if (!on) { if (d != null) Destroy(d.gameObject); return; } if (d != null) return;
			var go = new GameObject("CI_ThunderLight"); go.transform.SetParent(p.transform, false); go.transform.localPosition = new Vector3(0f, 1.55f, -0.45f); d = go.AddComponent<DeepLight>(); d.seed = UnityEngine.Random.value * 20f;
			d.l = go.AddComponent<Light>(); d.l.type = LightType.Point; d.l.color = new Color(0.42f, 0.78f, 1f); d.l.range = 13f; d.l.intensity = 1.5f; d.l.shadows = LightShadows.None; d.l.bounceIntensity = 0f;
		}
		void Update() { if (l == null) return; float t = Time.time + seed, k = Mathf.Repeat(t, 7.3f); l.intensity = 1.5f + 0.15f * Mathf.Sin(t * 2.1f) + (k < 0.35f ? 1.1f * Mathf.Abs(Mathf.Sin(k * 26f)) * (1f - k / 0.35f) : 0f); }
	}

	/// <summary>A cloud of ink: dark puffs that come out quickly, spread and fade.</summary>
	sealed class DeepInk : MonoBehaviour
	{
		float t, next; void OnEnable() { WorldShiftManager.OnWorldShift += Shift; } void OnDisable() { WorldShiftManager.OnWorldShift -= Shift; } void Shift(Vector3 by) { transform.position -= by; }
		void Update()
		{
			t += Time.deltaTime; if (t > DeepGear.InkLasts) { Destroy(gameObject); return; } if (t < next || t > 5.5f) return; next = t + (t < 0.6f ? 0.05f : 0.25f); Camera c = Camera.main; if (c == null || (c.transform.position - transform.position).sqrMagnitude > 80f * 80f) return;
			float r = Mathf.Lerp(0.4f, 2.6f, t / 3f); for (int i = 0; i < 6; i++) { Vector3 d = UnityEngine.Random.insideUnitSphere; float g = UnityEngine.Random.Range(0.02f, 0.07f); MonsterFx.Emit(MonsterFx.Puffs, transform.position + d * r * 0.7f, d * (t < 0.6f ? 2.4f : 0.5f), new Color(g, g, g * 1.7f, 0.85f), UnityEngine.Random.Range(0.9f, 1.9f), UnityEngine.Random.Range(1.8f, 3.2f)); }
		}
	}

	[HarmonyPatch(typeof(PlayerStats), "Damage")]
	static class DeepGearHurt
	{
		static bool warned; static void Say(Exception e) { if (warned) return; warned = true; Debug.LogWarning("[CUSTOM ISLANDS] [deep gear] hurt: " + e.Message); }
		static void Prefix(PlayerStats __instance, ref float __0, EntityType __3) { try { DeepGear.Before(__instance, ref __0, __3); } catch (Exception e) { Say(e); } }
		static void Postfix(PlayerStats __instance, float __0, EntityType __3) { try { DeepGear.After(__instance, __0, __3); } catch (Exception e) { Say(e); } }
	}
	[HarmonyPatch(typeof(PersonController), "WaterControll")]
	static class DeepGearSwims
	{
		static readonly AccessTools.FieldRef<PersonController, Vector3> Move = Of("moveDirection"), Outer = Of("externalVelocity"); static bool warned;
		static AccessTools.FieldRef<PersonController, Vector3> Of(string f) { try { return AccessTools.FieldRefAccess<PersonController, Vector3>(f); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [deep gear] swimming: " + e.Message); return null; } }
		static void Postfix(PersonController __instance) { if (Move == null || Outer == null) return; try { DeepGear.Swims(__instance, ref Move(__instance), Outer(__instance).y); } catch (Exception e) { if (!warned) { warned = true; Debug.LogWarning("[CUSTOM ISLANDS] [deep gear] swims: " + e.Message); } } }
	}
	[HarmonyPatch(typeof(MeleeWeapon), "OnHitEntity")]
	static class DeepGearHits
	{
		// (the trident changes the same number: this one is first in and last out, or one of them would put back what the other had made of it)
		[HarmonyPriority(Priority.First)]
		static void Prefix(MeleeWeapon __instance, out int __state) { __state = -1; try { if (!DeepGear.HitsHarder) return; Traverse d = Traverse.Create(__instance).Field("damage"); __state = d.GetValue<int>(); d.SetValue(Mathf.CeilToInt(__state * DeepGear.Harder)); DeepGear.Hits++; } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [deep gear] hits: " + e.Message); } }
		[HarmonyPriority(Priority.Last)]
		static Exception Finalizer(Exception __exception, MeleeWeapon __instance, int __state) { if (__state >= 0) Traverse.Create(__instance).Field("damage").SetValue(__state); return __exception; }
	}
}
