using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Where the rare ores are found.
	///   - On the sea floor: at each island (Raft's own and custom ones) one or two of the ore, stone or scrap lumps that lie there anyway are rare ones instead:
	///     its look, and up to two of the things it gives, the rest stays what it was. Which ones: a hash of the world's seed and the island's and the
	///     lump's own numbers, so every machine finds the same without a word said, and islands made long ago have them too. Nothing is added to an
	///     island and nothing is saved: what is left of a lump is Raft's own count.
	///   - An island builder can say so himself: "ore=emerald" on such a lump (ObjectProps; "ore=none": never one).
	///   - Black pearls: one giant clam in four has one. Amber: in barrels on the day of a storm and the day after.
	/// </summary>
	public static class OreFinds
	{
		/// <summary>The object property, its words, the item each gives, the model on the sea floor, its name, how often (of all).</summary>
		public const string Prop = "ore"; /// <summary>On any lump: no ore comes by chance on this island (early islands of a storyline); lumps chosen by the builder still do.</summary>
		public const string Nowhere = "nowhere";
		public static readonly string[] Words = { "emerald", "moonstone", "obsidian", "stariron", "amber" };
		static readonly string[] items = { "DI_RoughEmerald", "DI_RoughMoonstone", "DI_RawObsidian", "DI_StarIronLump", "DI_Amber" }, models = { "NodeEmerald", "NodeMoonstone", "NodeObsidian", "NodeStarIron", "NodeAmber" }, names = { "Emerald crystals", "Moonstone", "Obsidian", "Star iron", "Amber" };
		static readonly int[] shares = { 30, 28, 22, 14, 6 };
		public const int PearlOneIn = 4, AmberOneIn = 6, MostGiven = 2; public const float Deep = 1.2f;
		static readonly Regex lump = new Regex(@"^Pickup_Landmark_(Iron|Copper|Rock|Clay|Sand|Titanium|Scrap .*OceanBottom)", RegexOptions.IgnoreCase);
		public static bool IsLump(string name) { return name != null && lump.IsMatch(name); }
		internal static string ItemOf(int kind) { return items[kind]; }
		internal static string ModelOf(int kind) { return models[kind]; }
		internal static string NameOf(int kind) { return names[kind]; }

		public static bool On { get { return !WorldOptions.On(WorldOptions.NoOres); } }
		/// <summary>The last day a storm ended (kept with the world), -1: none yet.</summary>
		internal static int StormDay = -1;
		/// <summary>Tests: how many lumps were made ore; the next clam and barrel surely have something.</summary>
		public static int Made; internal static bool TestLuck;

		static readonly Dictionary<Landmark, uint> done = new Dictionary<Landmark, uint>(); static float next; static int wasSeed; static bool wasOn = true;
		internal static void Reset() { foreach (OreNode n in OreNode.All.ToList()) if (n != null) n.Off(); done.Clear(); StormDay = -1; }

		internal static uint Hash(uint a, uint b, uint salt) { uint h = 2166136261u ^ (uint)WorldOptions.Seed * 2654435761u; foreach (uint x in new[] { a, b, salt }) { h ^= x * 2246822519u; h = (h << 13) | (h >> 19); h = h * 5 + 3864292196u; } h ^= h >> 16; h *= 2246822507u; h ^= h >> 13; h *= 3266489909u; return h ^ (h >> 16); }
		/// <summary>Tests: what lump number n would be.</summary>
		internal static int KindOf(uint n) { return KindBy(Hash(n, 3u, 3u)); }
		static int KindBy(uint h) { int r = (int)(h % 100u); for (int i = 0; i < shares.Length; i++) { if (r < shares[i]) return i; r -= shares[i]; } return 0; }

		/// <summary>Raft's own islands, twice a second those that have come.</summary>
		internal static void Tick()
		{
			if (Time.time < next) return; next = Time.time + 0.5f; bool on = On, again = WorldOptions.Seed != wasSeed;
			// (a world gets its seed with its first option: the host's lumps were chosen without it, a player who joined later chose others, 2027-01-01)
			if (on != wasOn || again) { wasOn = on; wasSeed = WorldOptions.Seed; foreach (OreNode n in OreNode.All.ToList()) if (n != null && !n.Needed && (!on || again && !n.Asked)) n.Off(); done.Clear(); if (on) foreach (IslandWorldState.Entry e in IslandWorldState.Islands) if (e.Root != null) Ready(e); } if (!on) return;
			IEnumerable<Landmark> all = WorldManager.AllLandmarks; if (all == null) return; int budget = 2;
			foreach (Landmark l in all)
			{
				if (l == null || l.landmarkItems == null) continue; if (!l.isSpawned || !l.gameObject.activeInHierarchy) { if (done.Count > 0) done.Remove(l); continue; }
				uint key = WorldRandomizer.SpawnKey(l), was; if (done.TryGetValue(l, out was) && was == key) continue; done[l] = key; foreach (OreNode n in l.GetComponentsInChildren<OreNode>(true)) n.Off();
				var lumps = new List<KeyValuePair<uint, GameObject>>(); for (int i = 0; i < l.landmarkItems.Length; i++) { LandmarkItem x = l.landmarkItems[i]; if (x != null && IsLump(PlaceableCatalog.CleanName(x.name)) && x.transform.position.y < -Deep) lumps.Add(new KeyValuePair<uint, GameObject>((uint)i, x.gameObject)); }
				Share(lumps, key, 3); if (--budget <= 0) return;
			}
		}

		/// <summary>One or two of these lumps are ore (only where there are enough of them).</summary>
		static void Share(List<KeyValuePair<uint, GameObject>> lumps, uint key, int least)
		{
			if (lumps.Count < least) return; int want = lumps.Count >= 8 && Hash(key, 7u, 1u) % 100u < 55u ? 2 : 1, first = -1;
			foreach (KeyValuePair<uint, GameObject> k in lumps.OrderBy(x => Hash(key, x.Key, 2u)).ThenBy(x => x.Key).Take(want)) { int kind = KindBy(Hash(key, k.Key, 3u)); if (kind == first) kind = (kind + 1) % 4; first = kind; OreNode.Put(k.Value, kind, false); }
		}

		/// <summary>A custom island is up, its pickups have their numbers and what was taken is taken (DynamicIslands, after IslandObjectState.Apply).</summary>
		internal static void Ready(IslandWorldState.Entry e)
		{
			if (e == null || e.Root == null) return; var lumps = new List<KeyValuePair<uint, GameObject>>(); var kinds = new List<string>(); bool any = false; float sea = e.Root.transform.position.y > IslandSpawner.FlyingThreshold ? float.MinValue : -Deep; HashSet<string> wanted = null;
			foreach (PickupItem_Networked pn in e.Root.GetComponentsInChildren<PickupItem_Networked>(true))
			{
				IslandObjectRef r = pn.GetComponentInParent<IslandObjectRef>(); string name = r != null ? r.ObjectName : PlaceableCatalog.CleanName(pn.name); if (!IsLump(name)) continue; string say = r != null ? ObjectProps.Get(r.Props, Prop) : "";
				if (say.Length > 0) { int k = Array.IndexOf(Words, say.Trim().ToLowerInvariant()); any = any || k >= 0 || string.Equals(say.Trim(), Nowhere, StringComparison.OrdinalIgnoreCase); if (k < 0 || pn.GetComponent<OreNode>() != null) continue;
					// ("No rare ores" goes for the ones a builder chose too, but not where the island's own quest asks for that ore)
					if (wanted == null) wanted = Wanted(e); bool need = wanted.Contains(ItemOf(k)); if (!On && !need) continue; OreNode made = OreNode.Put(pn.gameObject, k, true); if (made != null) made.Needed = need; continue;
				}
				if (!On || pn.GetComponent<OreNode>() != null || pn.transform.position.y > sea) continue;
				// (one that means something on its island - it has a name, or does something - stays what it is, and so do things a quest there asks for)
				if (r != null && r.Props.Keys.Any(k => k.StartsWith("obj.", StringComparison.Ordinal) || k.StartsWith("on.", StringComparison.Ordinal) || k.StartsWith("beh.", StringComparison.Ordinal))) continue;
				if (wanted == null) wanted = Wanted(e); PickupItem p = pn.GetComponent<PickupItem>(); if (p == null || p.yieldHandler == null || p.yieldHandler.yieldAsset == null) continue; if (wanted.Count > 0 && p.yieldHandler.yieldAsset.yieldAssets.Any(c => c != null && c.item != null && wanted.Contains(c.item.UniqueName))) continue;
				lumps.Add(new KeyValuePair<uint, GameObject>(pn.ObjectIndex & 0xFFFFu, pn.gameObject)); kinds.Add(name);
			}
			if (any || lumps.Count == 0) return; Share(lumps, (uint)e.Id * 7919u + 13u, 4);
		}
		/// <summary>What this island's quests ask to be gathered or brought: Raft's names of the items.</summary>
		static HashSet<string> Wanted(IslandWorldState.Entry e)
		{
			var w = new HashSet<string>(StringComparer.OrdinalIgnoreCase); try { for (int n = 0, q = QuestTracker.QuestsOf(e); n < q; n++) { IslandQuest quest = QuestTracker.QuestOf(e, n); if (quest.Exists) foreach (var s in quest.Steps) if (s.Type == QuestSteps.Gather || s.Type == QuestSteps.Bring || s.Type == "has") foreach (string x in s.Target.Split(',', ';')) { string t = x.Split('*')[0].Trim(); if (t.Length > 0) w.Add(t); } } } catch (Exception x) { RareOres.Warn("quests of '" + e.Name + "': " + x.Message); }
			return w;
		}

		/// <summary>Host: a storm is over.</summary>
		internal static void StormOver() { StormDay = OreWorld.Today; OreWorld.Send("storm", "", 0, StormDay); }
		internal static bool AmberDay { get { return StormDay >= 0 && OreWorld.Today - StormDay >= 0 && OreWorld.Today - StormDay <= 1; } }

		/// <summary>This machine's player has picked this up (Pickup.AddItemToInventory).</summary>
		internal static void PickedUp(Network_Player by, PickupItem item)
		{
			if (by == null || !by.IsLocalPlayer || item == null || !On) return; string name = item.name; if (name.IndexOf("GiantClam", StringComparison.OrdinalIgnoreCase) >= 0) { if (TestLuck || UnityEngine.Random.Range(0, PearlOneIn) == 0) Give(by, RareOres.Pearl, "A black pearl was in the clam!"); }
			else if (name.IndexOf("Barrel", StringComparison.OrdinalIgnoreCase) >= 0 && (TestLuck || AmberDay && UnityEngine.Random.Range(0, AmberOneIn) == 0)) Give(by, RareOres.Amber, "Amber! The storm has stirred it up.");
		}
		static void Give(Network_Player to, string item, string say) { if (ItemManager.GetItemByName(item) == null) return; to.Inventory.AddItem(item, 1); DynamicIslands.Notify(say, false, 5); QuestSteps.Gathered(item, 1); }
	}

	/// <summary>A lump on the sea floor that is a rare ore: another look, another name, and up to two of the things it gives.</summary>
	public sealed class OreNode : MonoBehaviour
	{
		public static readonly List<OreNode> All = new List<OreNode>();
		public int Kind; public bool Asked, Needed; YieldHandler from; readonly List<Renderer> hidden = new List<Renderer>(); GameObject look;
		public bool Shown { get { return look != null; } }
		static readonly AccessTools.FieldRef<YieldHandler, List<Cost>> yieldOf = AccessTools.FieldRefAccess<YieldHandler, List<Cost>>("yield");

		internal static OreNode Put(GameObject on, int kind, bool asked)
		{
			PickupItem p = on.GetComponentInChildren<PickupItem>(true); if (p == null || p.yieldHandler == null || p.yieldHandler.yieldAsset == null) { RareOres.Warn(on.name + " gives nothing that can be ore"); return null; }
			OreNode n = p.gameObject.GetComponent<OreNode>(); if (n == null) n = p.gameObject.AddComponent<OreNode>(); n.Kind = kind; n.Asked = asked; n.from = p.yieldHandler; if (!All.Contains(n)) All.Add(n); n.Fill(); OreFinds.Made++; return n;
		}
		internal bool Has(YieldHandler y) { return from == y; }
		void OnDestroy() { All.Remove(this); }

		/// <summary>The first two things it gives are ore. What has been taken already is Raft's count: the same ones go first on every machine, so after a load
		/// nobody finds the same ore twice.</summary>
		internal void Fill() { Set(OreFinds.ItemOf(Kind)); }
		void Set(string ore)
		{
			if (from == null || from.yieldAsset == null) return; List<Cost> now = yieldOf(from), all = from.yieldAsset.yieldAssets; if (now == null || all == null) return; Item_Base i = ore != null ? ItemManager.GetItemByName(ore) : null; int full = all.Count, taken = Mathf.Max(0, full - now.Count), give = i == null ? 0 : Mathf.Min(Kind == 3 ? 1 : OreFinds.MostGiven, full);
			for (int k = 0; k < now.Count; k++) { int at = taken + k; now[k] = at < give ? new Cost(i, 1) : at < full ? all[at] : now[k]; }
		}
		/// <summary>No ore any more: as Raft made it.</summary>
		internal void Off() { Set(null); foreach (Renderer r in hidden) if (r != null) r.enabled = true; hidden.Clear(); if (look != null) Destroy(look); All.Remove(this); DestroyImmediate(this); }

		/// <summary>Tests: another kind's model in its place.</summary>
		internal void TryLook(int kind) { Kind = kind; if (look != null) DestroyImmediate(look); look = null; next = 0f; Fill(); }

		/// <summary>How the ground lies under a whole lump (0.28 m round its middle), not only under its middle: no edge hangs over a dip.</summary>
		Vector3 Lie(Vector3 at, Vector3 one)
		{
			var p = new Vector3[4]; for (int k = 0; k < 4; k++)
			{
				Vector3 from = at + Quaternion.Euler(0f, 90f * k, 0f) * Vector3.forward * 0.28f + Vector3.up * 0.6f; bool found = false;
				foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance)) { if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<PickupItem>() != null) continue; p[k] = h.point; found = true; break; }
				if (!found) return one;
			}
			Vector3 n = Vector3.Cross(p[0] - p[2], p[1] - p[3]).normalized; return n.y < 0f ? -n : n;
		}

		float next;
		void Update()
		{
			if (look != null || Time.time < next) return; next = Time.time + 0.4f; Camera c = Camera.main; if (c != null && (c.transform.position - transform.position).sqrMagnitude > 130f * 130f) return; MonsterLooks.Look l = MonsterLooks.Want(OreFinds.ModelOf(Kind), true); if (!l.Ready || l.Mesh == null) return;
			foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) if (r.enabled && !(r is ParticleSystemRenderer)) { r.enabled = false; hidden.Add(r); }
			look = new GameObject("CI_OreNode") { layer = gameObject.layer }; look.transform.SetParent(transform, false); Vector3 s = transform.lossyScale; look.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, s.x), 1f / Mathf.Max(0.01f, s.y), 1f / Mathf.Max(0.01f, s.z));
			// (stands up straight on the ground under it, whatever way the lump lay)
			RaycastHit hit; Vector3 at = transform.position; float turn = (OreFinds.Hash((uint)Kind, (uint)Mathf.RoundToInt(transform.localPosition.x * 10f), 5u) % 360u); foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance)) { if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<PickupItem>() != null) continue; hit = h; if (Mathf.Abs(hit.point.y - at.y) < 1.2f) { at = hit.point; Vector3 n = Lie(at, hit.normal); float lean = Vector3.Angle(Vector3.up, n); look.transform.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, n), lean > 40f ? 40f / lean : 1f) * Quaternion.Euler(0f, turn, 0f); at -= n * 0.03f; } break; }
			look.transform.position = at; Renderer made = OreBlock.Hang(look.transform, l, null, gameObject.layer, false); if (Kind <= 1 || Kind == 4) { var b = new MaterialPropertyBlock(); b.SetColor("_EmissionColor", Color.white * (Kind == 1 ? 1.2f : 0.5f)); made.SetPropertyBlock(b); }
		}
	}

	[HarmonyPatch(typeof(YieldHandler), "ResetYield")]
	static class OreYieldPatch { static void Postfix(YieldHandler __instance) { if (OreNode.All.Count == 0) return; try { foreach (OreNode n in OreNode.All) if (n != null && n.Has(__instance)) { n.Fill(); break; } } catch (Exception e) { RareOres.Warn("yield: " + e.Message); } } }

	/// <summary>What the player reads who looks at such a lump.</summary>
	[HarmonyPatch(typeof(PickupItem), "PickupName", MethodType.Getter)]
	static class OreNamePatch { static void Postfix(PickupItem __instance, ref string __result) { if (OreNode.All.Count == 0) return; OreNode n = __instance.GetComponent<OreNode>(); if (n != null) __result = OreFinds.NameOf(n.Kind); } }
}
