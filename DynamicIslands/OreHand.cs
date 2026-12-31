using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The ore things that are held: compass, horn, bell, balm, collar, flare, buoy (Raft holds them as a drumstick, whose model is put away), and what is
	/// changed on the knife, the harpoon and the trident. Raft sends OnUse to the thing in the hand of its own player only; what others see goes through the
	/// host (OreWorld.Ask). A thing with uses loses one each time it has done something, a stack loses one of it.
	/// </summary>
	public sealed class OreHand : MonoBehaviour
	{
		/// <summary>How each lies in the hand, from the middle of the fist: place (m), turn (degrees) and size; the others lie along the fist. The models are four
		/// times as large as the things, their X runs along the fist.</summary>
		internal static readonly Dictionary<string, string> Poses = new Dictionary<string, string> { { "DI_TreasureCompass", ".115,-.03,0 -45,90,180 .25" }, { "DI_MoonBuoy", "-.06,0,0 0,0,-90 .25" }, { "DI_AmberCollar", ".075,0,0 0,0,-90 .25" } };
		Bounds stick;
		public string Item; Network_Player player; readonly Dictionary<string, Transform> joints = new Dictionary<string, Transform>(); Renderer look; float used; public Transform Needle { get { Transform t; return joints.TryGetValue("needle", out t) ? t : null; } } public bool Shown { get { return look != null; } }

		#region On the hand model

		/// <summary>The copy of the drumstick's hand model becomes this thing.</summary>
		internal static void Put(GameObject o, string name)
		{
			foreach (ConsumeComponent c in o.GetComponentsInChildren<ConsumeComponent>(true)) DestroyImmediate(c); foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) r.enabled = false; OreHand h = o.GetComponent<OreHand>(); if (h == null) h = o.AddComponent<OreHand>(); h.Item = name; h.stick = MonsterGearParts.BoxOf(o.transform, o);
		}
		void OnEnable() { nextLook = 0f; }
		float nextLook;
		void Update()
		{
			if (player == null) player = GetComponentInParent<Network_Player>(); if (look == null && Time.time >= nextLook) { nextLook = Time.time + 0.2f; Show(); } if (Item == "DI_TreasureCompass" && look != null && player != null && player.IsLocalPlayer) Compass();
		}
		void Show()
		{
			var u = RareOres.Find(Item); MonsterLooks.Look l = MonsterLooks.Want(u.Icon, true); if (!l.Ready || l.Mesh == null) return; Renderer like = GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => !(r is ParticleSystemRenderer)); int layer = like != null ? like.gameObject.layer : gameObject.layer;
			var g = new GameObject("CI_Held") { layer = layer }; g.transform.SetParent(transform, false); string p; if (!MonsterGearParts.Tried.TryGetValue(Item, out p) && !Poses.TryGetValue(Item, out p)) p = "0,0,0 0,0,0 .25"; float[] v = p.Split(' ').SelectMany(MonsterGearParts.Nums).ToArray();
			// (the drumstick's own long side is the fist's; the hand is a little before its middle, away from the meat)
			Vector3 s = stick.size, big = transform.lossyScale; float one = 1f / Mathf.Max(0.001f, Mathf.Abs(big.x)), far = Mathf.Max(s.x, s.y, s.z); Quaternion along = far == s.x ? Quaternion.identity : far == s.z ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(0f, 0f, 90f);
			g.transform.localPosition = stick.center + along * new Vector3(-0.15f * far, 0f, 0f) + along * new Vector3(v[0], v[1], v[2]) * one; g.transform.localRotation = along * Quaternion.Euler(v[3], v[4], v[5]); g.transform.localScale = Vector3.one * v[6] * one; look = OreBlock.Hang(g.transform, l, joints, layer, false); ViewLayer.Follow(g, like != null ? like.transform : transform);
		}

		#endregion

		#region Used

		/// <summary>Raft: its player has clicked with it in the hand.</summary>
		void OnUse() { if (player == null) player = GetComponentInParent<Network_Player>(); if (player == null || !player.IsLocalPlayer || Time.time - used < 0.5f) return; used = Time.time; Use(player, Item); }

		internal static void Use(Network_Player me, string item)
		{
			Transform pivot = PetBody.Pivot; bool aboard = pivot != null && me.transform.IsChildOf(pivot); Vector3 at = me.transform.position; Camera cam = Camera.main; Vector3 eye = cam != null ? cam.transform.position : at + Vector3.up * 1.6f, dir = cam != null ? cam.transform.forward : me.transform.forward;
			switch (item)
			{
				case "DI_PearlHorn": if (!aboard) { Tell("Blow it on your raft."); return; } OreWorld.Ask("horn", 0, OreWorld.Txt(pivot.InverseTransformPoint(at))); break;
				case "DI_AmberBell": if (!aboard) { Tell("Ring it on your raft."); return; } OreWorld.Ask("bell", 0, OreWorld.Txt(pivot.InverseTransformPoint(at) + Vector3.down * PlayerFeet(me))); break;
				case "DI_AmberCollar": { PetBody p = Looked(eye, dir); if (p == null || !p.Tame) { Tell("Look at one of your animals and use it there."); return; } OreWorld.Ask("collar", p.Index); break; }
				case "DI_AmberBalm": { PetBody p = Looked(eye, dir); if (p != null && p.Tame) { OreWorld.Ask("tend", p.Index); return; } Stat h = me.Stats.stat_health; if (h.Value >= h.Max * 0.995f || OreWorld.Balm > 0f) { Tell(OreWorld.Balm > 0f ? "The balm still works." : "You don't need it now."); return; } OreWorld.Balm = BalmHeals; me.Inventory.RemoveItem(item, 1); break; }
				case "DI_MoonFlare": OreWorld.Ask("flare", 0, OreWorld.Txt(eye + dir * 0.8f) + ";" + OreWorld.Txt(dir * 9f + Vector3.up * 2f)); break;
				case "DI_MoonBuoy": { Vector3 spot; if (!OnSea(eye, dir, out spot)) { Tell("Look at the open sea near you."); return; } OreWorld.Ask("buoy", 0, OreWorld.Txt(spot)); break; }
			}
		}
		static void Tell(string t) { DynamicIslands.Notify(t, false, 4); }
		/// <summary>From the middle of Raft's player to the soles.</summary>
		static float PlayerFeet(Network_Player p) { CharacterController c = p.GetComponentInChildren<CharacterController>(); return c != null ? c.height * 0.5f - c.center.y : 0.9f; }

		/// <summary>The animal of ours the player looks at, within reach.</summary>
		static PetBody Looked(Vector3 eye, Vector3 dir) { PetBody best = null; float least = 0.55f; foreach (PetBody p in PetBody.All) { if (p == null || p.Dead) continue; Vector3 d = p.Middle - eye; float a = Vector3.Dot(d, dir); if (a < 0.2f || a > 4.5f) continue; float off = (d - dir * a).magnitude; if (off < least + 0.3f * p.Scale) { best = p; least = off; } } return best; }

		/// <summary>Where the look meets the water, 1.5-9 m off, nothing in the way and no raft or ground there.</summary>
		static bool OnSea(Vector3 eye, Vector3 dir, out Vector3 spot)
		{
			spot = Vector3.zero; if (dir.y > -0.03f || eye.y < 0.2f) return false; float far = Mathf.Min(9f, (eye.y - 0f) / -dir.y); spot = eye + dir * far; if (far >= 8.99f) { Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized; spot = eye + flat * 8f; } spot.y = 0f; Vector3 way = spot - eye; if (way.magnitude < 1.2f) return false; RaycastHit h; if (Physics.Raycast(eye, way.normalized, out h, way.magnitude, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<Network_Player>() == null) return false; return !Physics.CheckSphere(spot, 0.4f, ~0, QueryTriggerInteraction.Ignore);
		}

		/// <summary>The waves here.</summary>
		internal static float SeaAt(Vector3 p) { try { UltimateWater.Water w = RaftSkySea.Sea; if (w == null) return 0f; float h = w.GetHeightAt(p.x, p.z, w.Time); return float.IsNaN(h) ? 0f : Mathf.Clamp(h, -4f, 4f); } catch { return 0f; } }

		/// <summary>One use off the thing in the hand, or off the first of its kind in the bag.</summary>
		internal static void Spend(string item)
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null) return; ItemInstance h = me.Inventory.GetSelectedHotbarItem(); if (h != null && h.UniqueName == item) { me.Inventory.RemoveDurabillityFromHotSlot(1); return; } Slot s = me.Inventory.allSlots.FirstOrDefault(x => x != null && x.HasValidItemInstance() && x.itemInstance.UniqueName == item); if (s != null) s.IncrementUses(-1, true);
		}

		#endregion

		internal const float BalmHeals = 40f, BalmTakes = 60f;
		/// <summary>Every frame, this machine's player: the balm.</summary>
		internal static void Tick()
		{
			if (OreWorld.Balm <= 0f) return; Network_Player me = RAPI.GetLocalPlayer(); if (me == null || me.Stats.IsDead) { OreWorld.Balm = 0f; return; } float n = Mathf.Min(OreWorld.Balm, BalmHeals / BalmTakes * Time.deltaTime); OreWorld.Balm -= n; Stat h = me.Stats.stat_health; h.Value = Mathf.Min(h.Max, h.Value + n);
		}

		#region The compass

		public const float Finds = 60f; static readonly List<Transform> chests = new List<Transform>(); static float chestsAt = -10f; float turn, speed, wears;
		static readonly Regex crate = new Regex(@"^(Pickup_)?(Landmark_)?.*(Crate|Chest|Suitcase|Safe)", RegexOptions.IgnoreCase);
		/// <summary>The nearest thing with something in it that nobody has opened: chests of custom islands (not those that hold a thing of a story: finding it is
		/// the game) and Raft's own crates.</summary>
		internal static Transform Nearest(Vector3 at)
		{
			if (Time.time - chestsAt > 2f)
			{
				chestsAt = Time.time; chests.Clear(); foreach (IslandWorldState.Entry e in IslandWorldState.Islands) if (e.Root != null) foreach (LootCrate c in e.Root.GetComponentsInChildren<LootCrate>()) if (c.Items.Count > 0 && !c.Looted && !c.Items.Any(i => StoryItems.IsStory(i.Key))) chests.Add(c.transform);
				IEnumerable<Landmark> all = WorldManager.AllLandmarks; if (all != null) foreach (Landmark l in all) if (l != null && l.isSpawned && l.landmarkItems != null && (l.transform.position - at).sqrMagnitude < 400f * 400f) foreach (LandmarkItem i in l.landmarkItems) if (i != null && i.gameObject.activeInHierarchy && crate.IsMatch(i.name)) chests.Add(i.transform);
			}
			Transform best = null; float d = Finds * Finds; foreach (Transform t in chests) { if (t == null || !t.gameObject.activeInHierarchy) continue; float x = (t.position - at).sqrMagnitude; if (x < d) { d = x; best = t; } } return best;
		}
		void Compass()
		{
			Transform n = Needle; if (n == null) return; Vector3 at = player.transform.position; Transform to = Nearest(at); float want; if (to != null) { Vector3 v = n.parent.InverseTransformPoint(to.position) - n.localPosition; want = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; if ((wears += Time.deltaTime) >= 1f) { wears = 0f; Spend(Item); } } else want = turn + 70f;
			// (swings round to it and past it a little, as a needle does)
			float dt = Mathf.Min(Time.deltaTime, 0.05f); speed += (Mathf.DeltaAngle(turn, want) * 26f - speed * 5f) * dt; speed = Mathf.Clamp(speed, -500f, 500f); turn = Mathf.Repeat(turn + speed * dt, 360f); n.localRotation = Quaternion.Euler(0f, turn, 0f);
		}

		#endregion

		#region Knife, harpoon, trident

		internal const float KnifeDamage = 6f;
		internal static void Knife(GameObject o) { foreach (MeleeWeapon w in o.GetComponentsInChildren<MeleeWeapon>(true)) Traverse.Create(w).Field("damage").SetValue((int)KnifeDamage); }
		internal static void Harpoon(GameObject o) { foreach (MeleeWeapon w in o.GetComponentsInChildren<MeleeWeapon>(true)) { Traverse t = Traverse.Create(w).Field("damage"); t.SetValue(Mathf.RoundToInt(t.GetValue<int>() * 1.4f)); OreHarpoon h = w.gameObject.AddComponent<OreHarpoon>(); h.Weapon = w; } }
		internal static void Trident(GameObject o)
		{
			int sword = 20; try { ItemConnection k = MonsterGear.Hands != null ? MonsterGear.Hands.allConnections.FirstOrDefault(x => x != null && x.inventoryItem != null && x.inventoryItem.UniqueName == "Sword_Titanium") : null; MeleeWeapon s = k != null && k.obj != null ? k.obj.GetComponentInChildren<MeleeWeapon>(true) : null; if (s != null) sword = Traverse.Create(s).Field("damage").GetValue<int>(); } catch { }
			foreach (MeleeWeapon w in o.GetComponentsInChildren<MeleeWeapon>(true)) { Traverse.Create(w).Field("damage").SetValue(sword); Traverse r = Traverse.Create(w).Field("attackRange"); r.SetValue(r.GetValue<float>() * 1.3f); }
		}
		/// <summary>Anything that lives in the sea.</summary>
		internal static bool OfTheSea(Network_Entity e)
		{
			AI_NetworkBehaviour a = e != null ? e.GetComponentInParent<AI_NetworkBehaviour>() : null; if (a == null) return false; MonsterBody m = MonsterBody.Of(a); if (m != null) return m.Kind != null && m.Kind.Water; switch (a.behaviourType) { case AI_NetworkBehaviourType.Shark: case AI_NetworkBehaviourType.PufferFish: case AI_NetworkBehaviourType.AnglerFish: case AI_NetworkBehaviourType.Dolphin: case AI_NetworkBehaviourType.Whale: case AI_NetworkBehaviourType.Turtle: case AI_NetworkBehaviourType.Stingray: return true; } return false;
		}
		internal static bool Holds(Network_Player p, string item) { if (p == null || p.Inventory == null) return false; ItemInstance h = p.Inventory.GetSelectedHotbarItem(); return h != null && h.UniqueName == item; }

		/// <summary>Something is taken off a dead animal with the knife in the hand: the same once more.</summary>
		internal static void Skinned(PickupChanneling from, Network_Player by)
		{
			if (by == null || !by.IsLocalPlayer || !Holds(by, "DI_SkinningKnife") || from.GetComponentInParent<AI_NetworkBehaviour>() == null) return; YieldHandler y = from.pickupItem != null ? from.pickupItem.yieldHandler : null; if (y == null || y.Yield == null || y.Yield.Count == 0) return; Cost c = y.Yield[0]; Item_Base i = c != null ? c.item : null; if (i == null) return;
			by.Inventory.AddItem(i.UniqueName, 1); QuestSteps.Gathered(i.UniqueName, 1); Spend("DI_SkinningKnife"); Skins++;
		}
		/// <summary>Tests.</summary>
		public static int Skins, Rare, Broken;

		#endregion

		#region The lure

		static readonly string[] fish = { "Raw_Herring", "Raw_Pomfret", "Raw_Mackerel", "Raw_Tilapia", "Raw_Catfish", "Raw_Salmon" }; static bool drawing; internal static bool Drawing { get { return drawing; } }
		/// <summary>How often this machine's player draws besides the first time: a lure in the bag, the better rod.</summary>
		internal static int Draws() { Network_Player me = RAPI.GetLocalPlayer(); return me == null ? 0 : (me.Inventory.GetItemCount("DI_EmeraldLure") > 0 ? 2 : 0) + OreTools.RodDraws(me); }
		/// <summary>This machine's player pulls a fish in: with a lure in the bag the best of three draws, out of the better rod's sea.</summary>
		internal static void Fished(FishingBaitHandler h, ref Item_Base got)
		{
			if (drawing) return; Network_Player me = RAPI.GetLocalPlayer(); if (me == null) return; bool lure = me.Inventory.GetItemCount("DI_EmeraldLure") > 0; int draws = Draws(); if (draws == 0) return; drawing = true; try { Item_Base best = got; for (int i = 0; i < draws; i++) { Item_Base x = h.GetRandomItemFromCurrentBaitPool(true); if (Worth(x) > Worth(best)) best = x; } if (best != got) Rare++; got = best; } finally { drawing = false; } if (lure) Spend("DI_EmeraldLure");
		}
		internal static int Worth(Item_Base i) { if (i == null) return -2; int k = Array.IndexOf(fish, i.UniqueName); return k >= 0 ? k : ItemKinds(i) ? 3 : -1; }
		/// <summary>Not a fish of the list but something to eat: another mod's or a new fish of Raft's.</summary>
		static bool ItemKinds(Item_Base i) { return i.UniqueName.StartsWith("Raw_", StringComparison.Ordinal); }

		#endregion

		#region Arrows

		public const float ArrowHarder = 1.3f; public const int BreaksOf10 = 6; static GameObject store;
		/// <summary>A bow learns the obsidian arrow: what it does with a titanium one, with another look, harder.</summary>
		internal static void Bow(ThrowableComponent bow)
		{
			Item_Base mine = RareOres.Item("DI_ObsidianArrow"), like = ItemManager.GetItemByName("Arrow_Titanium"); if (mine == null || like == null) return; Traverse t = Traverse.Create(bow); foreach (string f in new[] { "throwablePrefabs", "throwableModelEnabler" })
			{
				ItemObjectEnabler e = t.Field(f).GetValue<ItemObjectEnabler>(); if (e == null) { RareOres.Warn("the bow has no " + f); continue; } Traverse c = Traverse.Create(e).Field("itemConnections"); ItemModelConnection[] list = c.GetValue<ItemModelConnection[]>(); if (list == null || list.Any(x => x != null && x.item == mine)) continue; ItemModelConnection from = list.FirstOrDefault(x => x != null && x.item != null && x.item.UniqueIndex == like.UniqueIndex); if (from == null || from.model == null) continue;
				GameObject copy; if (f == "throwablePrefabs") copy = Shot(from.model, mine); else { copy = Instantiate(from.model, from.model.transform.parent, false); copy.name = "DI_ObsidianArrow"; copy.SetActive(false); Look(copy); }
				// (first: whoever has these made them to be shot)
				c.SetValue(new[] { new ItemModelConnection { item = mine, model = copy } }.Concat(list).ToArray());
			}
		}
		static GameObject shot;
		static GameObject Shot(GameObject like, Item_Base mine)
		{
			if (shot != null) return shot; if (store == null) { store = new GameObject("CI_OreArrows"); store.SetActive(false); DontDestroyOnLoad(store); } shot = Instantiate(like, store.transform, false); shot.name = "DI_ObsidianArrow"; Look(shot); Arrow a = shot.GetComponentInChildren<Arrow>(true); if (a != null) { Traverse d = Traverse.Create(a).Field("damage"); d.SetValue(d.GetValue<float>() * ArrowHarder); }
			PickupItem p = shot.GetComponentInChildren<PickupItem>(true); if (p != null) { if (p.itemInstance != null) p.itemInstance = new ItemInstance(mine, 1, mine.MaxUses); if (p.yieldHandler != null) p.gameObject.AddComponent<OreArrow>().Kept = p.yieldHandler; } return shot;
		}
		/// <summary>Our arrow (0.96 m, its point to +Z) in the place of Raft's, along that one's longest side: Raft's mesh lies along Y with its point to +Y, on the string as in flight (12-29; where another one lies otherwise, its point goes where the arrow flies).</summary>
		static float Long(Vector3 v) { return Mathf.Max(v.x, v.y, v.z); }
		static void Look(GameObject o)
		{
			Renderer[] all = o.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray(); if (all.Length == 0) return; Renderer like = null; Bounds b = new Bounds();
			foreach (Renderer r in all) { MeshFilter f = r.GetComponent<MeshFilter>(); SkinnedMeshRenderer k = r as SkinnedMeshRenderer; Mesh m = k != null ? k.sharedMesh : f != null ? f.sharedMesh : null; r.enabled = false; if (m != null && (like == null || Long(m.bounds.size) > Long(b.size))) { like = r; b = m.bounds; } } if (like == null) return;
			GearPart p = GearPart.Hang(like.transform, "OreArrow", null, like); Vector3 s = b.size, to = like.transform.InverseTransformDirection(o.transform.forward); float length = Long(s);
			bool flies = o.GetComponentInChildren<Arrow>(true) != null;
			Vector3 point = s.z >= length ? (flies && to.z > 0f ? Vector3.forward : Vector3.back) : s.y >= length ? new Vector3(0f, to.y < 0f ? -1f : 1f, 0f) : new Vector3(to.x < 0f ? -1f : 1f, 0f, 0f);
			p.transform.localPosition = b.center; p.transform.localRotation = Quaternion.LookRotation(point, Mathf.Abs(point.y) > 0.5f ? Vector3.forward : Vector3.up); p.transform.localScale = Vector3.one * Mathf.Clamp(length / 0.96f, 0.05f, 20f); ArrowBox += o.name + " " + like.name + " " + b.center.ToString("F2") + " " + s.ToString("F2") + " flies to " + to.ToString("F2") + "; ";
		}
		/// <summary>Tests: Raft's arrow.</summary>
		public static string ArrowBox = "";

		/// <summary>It has hit something: mostly it breaks, the same on every machine (by its number).</summary>
		internal static void Hit(Arrow a)
		{
			if (a.name.IndexOf("DI_ObsidianArrow", StringComparison.Ordinal) < 0 || a.pickupItem == null) return; if (OreFinds.Hash(a.pickupItem.ObjectIndex, 11u, 4u) % 10u >= BreaksOf10) return; Broken++; if (a.pickupCollider != null) a.pickupCollider.enabled = false; foreach (Renderer r in a.GetComponentsInChildren<Renderer>()) r.enabled = false;
		}

		#endregion
	}

	/// <summary>An obsidian arrow lying there gives one back, not a titanium one.</summary>
	public sealed class OreArrow : MonoBehaviour { public YieldHandler Kept; void Start() { Item_Base mine = RareOres.Item("DI_ObsidianArrow"); if (Kept == null || mine == null) return; List<Cost> y = Traverse.Create(Kept).Field("yield").GetValue<List<Cost>>(); if (y != null) for (int i = 0; i < y.Count; i++) y[i] = new Cost(mine, 1); } }

	/// <summary>The harpoon's line, on its hand model: the right mouse button throws it.</summary>
	public sealed class OreHarpoon : MonoBehaviour
	{
		public const float Far = 20f, Out = 34f, Back = 22f, Again = 1.6f; public MeleeWeapon Weapon; Network_Player player; float next; PickupItem caught; public static int Thrown, Fetched;
		void Update()
		{
			if (player == null) player = GetComponentInParent<Network_Player>(); if (player == null || !player.IsLocalPlayer || !Input.GetMouseButtonDown(1) || CanvasHelper.ActiveMenu != MenuType.None || Cursor.lockState != CursorLockMode.Locked) return; Throw();
		}
		internal bool Throw()
		{
			if (Time.time < next || player == null || !OreHand.Holds(player, "DI_Harpoon")) return false; next = Time.time + Again; Camera cam = Camera.main; if (cam == null) return false; Vector3 from = cam.transform.position, dir = cam.transform.forward; float far = Far; Network_Entity hit = null; RaycastHit at = new RaycastHit(); caught = null;
			foreach (RaycastHit h in Physics.SphereCastAll(from, 0.12f, dir, Far, Weapon != null ? Weapon.attackMask | Weapon.obstacleMask : ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance)) { if (h.distance <= 0f || h.collider.GetComponentInParent<Network_Player>() == player) continue; far = h.distance; at = h; hit = h.collider.GetComponentInParent<Network_Entity>(); break; }
			if (hit == null) foreach (RaycastHit h in Physics.SphereCastAll(from, 0.45f, dir, far, player.PickupScript.pickupMask, QueryTriggerInteraction.Collide).OrderBy(x => x.distance)) { PickupItem p = h.collider.GetComponentInParent<PickupItem>(); if (p == null || !p.canBePickedUp || p.requiresHands || p.networkID == null || p.GetComponentInParent<PickupChanneling>() != null || p.GetComponentInParent<Network_Player>() != null) continue; caught = p; far = Mathf.Max(1f, h.distance); break; }
			Thrown++; if (hit != null) { Network_Host host = ComponentManager<Network_Host>.Value; if (host != null) host.DamageEntity(hit, at.collider.transform, Traverse.Create(Weapon).Field("damage").GetValue<int>(), at.point, at.normal, EntityType.Player, null); } else SeaMonsters.TryHit(from, dir, far);
			player.Inventory.RemoveDurabillityFromHotSlot(1); OreWorld.Ask("harpoon", 0, OreWorld.Me + ";" + OreWorld.Txt(transform.position) + ";" + OreWorld.Txt(from + dir * far)); if (caught != null) OreWorld.Host.StartCoroutine(Fetch(player, caught, far / Out + far / Back * 0.8f)); return true;
		}
		static System.Collections.IEnumerator Fetch(Network_Player me, PickupItem p, float after)
		{
			Vector3 from = p != null ? p.transform.position : Vector3.zero; float start = Time.time, back = after * 0.55f; while (Time.time - start < after) { if (p == null || !p.gameObject.activeInHierarchy || me == null) yield break; float k = (Time.time - start - (after - back)) / back; if (k > 0f) p.transform.position = Vector3.Lerp(from, me.transform.position, k * 0.85f); yield return null; } if (p != null && p.gameObject.activeInHierarchy && me != null) { me.PickupScript.PickupItemByType(p, true); Fetched++; }
		}

		/// <summary>On every machine: it flies out on its line and back. (The one in the hand is hidden meanwhile.)</summary>
		internal static void Show(ulong who, Vector3 from, Vector3 to) { if (OreWorld.Host != null) OreWorld.Host.StartCoroutine(Fly(Players.All.FirstOrDefault(p => p != null && p.steamID.Id == who), from, to)); }
		static System.Collections.IEnumerator Fly(Network_Player who, Vector3 from, Vector3 to)
		{
			OreHarpoon mine = who != null ? who.GetComponentsInChildren<OreHarpoon>(false).FirstOrDefault() : null; var go = new GameObject("CI_Harpoon"); GearPart look = GearPart.Hang(go.transform, "OreHarpoon", null, null); look.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); var line = go.AddComponent<LineRenderer>(); line.positionCount = 8; line.startWidth = line.endWidth = 0.025f; line.useWorldSpace = true; line.sharedMaterial = UpgradeParts.MaterialOf("rope", Color.white); Renderer[] hand = mine != null ? mine.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray() : new Renderer[0]; foreach (Renderer r in hand) r.enabled = false;
			float far = Vector3.Distance(from, to), start = Time.time, outT = far / Out, all = outT + far / Back; go.transform.rotation = to != from ? Quaternion.LookRotation(to - from) : Quaternion.identity;
			while (Time.time - start < all) { float t = Time.time - start, k = t < outT ? t / outT : 1f - (t - outT) / (all - outT); Vector3 now = mine != null ? mine.transform.position : from; go.transform.position = Vector3.Lerp(now, to, k); for (int i = 0; i < 8; i++) { float s = i / 7f; line.SetPosition(i, Vector3.Lerp(now, go.transform.position, s) + Vector3.down * Mathf.Sin(s * Mathf.PI) * 0.05f * far * (t < outT ? 1f : 0.3f)); } yield return null; }
			Destroy(go); foreach (Renderer r in hand) if (r != null) r.enabled = true;
		}
	}

	[HarmonyPatch(typeof(MeleeWeapon), "OnHitEntity")]
	static class OreTridentHits
	{
		static void Prefix(MeleeWeapon __instance, Network_Entity __1, out int __state) { __state = -1; try { if (__instance.transform.name.IndexOf("DI_SeaTrident", StringComparison.Ordinal) < 0 && __instance.GetComponentsInParent<Transform>(true).All(t => t.name.IndexOf("DI_SeaTrident", StringComparison.Ordinal) < 0) || !OreHand.OfTheSea(__1)) return; Traverse d = Traverse.Create(__instance).Field("damage"); __state = d.GetValue<int>(); d.SetValue(Mathf.RoundToInt(__state * 1.5f)); } catch (Exception e) { RareOres.Warn("trident: " + e.Message); } }
		static Exception Finalizer(Exception __exception, MeleeWeapon __instance, int __state) { if (__state >= 0) Traverse.Create(__instance).Field("damage").SetValue(__state); return __exception; }
	}
	[HarmonyPatch(typeof(PickupChanneling), "RemoveYield")]
	static class OreKnifeSkins { static void Prefix(PickupChanneling __instance, Network_Player __0) { try { OreHand.Skinned(__instance, __0); } catch (Exception e) { RareOres.Warn("knife: " + e.Message); } } }
	[HarmonyPatch(typeof(FishingBaitHandler), "GetRandomItemFromCurrentBaitPool")]
	static class OreLureFishes
	{
		static void Postfix(FishingBaitHandler __instance, ref Item_Base __result)
		{
			if (OreHand.Drawing) return; // (one of the lure's own draws)
			bool more = false;
			try { more = OreHand.Draws() > 0; OreHand.Fished(__instance, ref __result); } catch (Exception e) { RareOres.Warn("lure: " + e.Message); }
			// (and once for the whole catch: one of the new fish instead?)
			try { __result = NewFish.Roll(__result, more); } catch (Exception e) { RareOres.Warn("new fish: " + e.Message); }
		}
	}
	[HarmonyPatch(typeof(ThrowableComponent_Bow), "Start")]
	static class OreBow { static void Prefix(ThrowableComponent_Bow __instance) { try { OreHand.Bow(__instance); } catch (Exception e) { RareOres.Warn("bow: " + e.Message); } } }
	[HarmonyPatch(typeof(Arrow), "HandleCollision")]
	static class OreArrowBreaks { static void Postfix(Arrow __instance) { try { OreHand.Hit(__instance); } catch (Exception e) { RareOres.Warn("arrow: " + e.Message); } } }
}
