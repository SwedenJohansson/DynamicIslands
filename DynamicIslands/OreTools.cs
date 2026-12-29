using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The deep-sea tools (RareOres 37-47): Raft's own tools made of a rare ore, the step after titanium. Each a little better
	/// than the advanced upgrade of the same tool in one thing, and used up like every tool. The look: UpgradeSculptSpecs.
	/// All of it runs on the machine of the player who holds or wears the thing; nothing is sent.
	/// </summary>
	public static class OreTools
	{
		public const string Hook = "DI_StarIronHook", Axe = "DI_StarIronAxe", Machete = "DI_ObsidianMachete", Flippers = "DI_PearlFlippers", Tank = "DI_PearlAirTank", HeadLight = "DI_MoonHeadLight",
			Shovel = "DI_MoonShovel", Rod = "DI_EmeraldRod", Detector = "DI_EmeraldDetector", Shears = "DI_AmberShears", NetLauncher = "DI_AmberNetLauncher";
		public static readonly string[] All = { Hook, Axe, Machete, Flippers, Tank, HeadLight, Shovel, Rod, Detector, Shears, NetLauncher };

		/// <summary>Against Raft's own tool (the advanced upgrade of it in brackets).</summary>
		public const float PullFactor = 1.65f, GatherFactor = 0.45f, // (1.5, 0.5)
			ChopFactor = 0.45f, // (0.5)
			DamageFactor = 1.75f, // (1.5)
			SwimFactor = 2.25f, // (2)
			AirFactor = 0.42f, // (0.5)
			LightRange = 1.8f, LightStrength = 1.35f, // (2, 1.5)
			BiteFactor = 0.6f, // (0.5)
			BeepFactor = 0.5f, // (0.5)
			ReloadFactor = 0.7f, ThrowFactor = 1.8f; // (0.5, 1.5)
		/// <summary>Every so many chops at a tree give one thing more; every so many shears a second wool.</summary>
		public const int ChopsPerExtra = 4, ShearsPerExtra = 2;
		/// <summary>How near a buried treasure glows for who holds the shovel, and how near the detector says what it is (metres).</summary>
		public const float GlowNear = 10f, NamesNear = 25f;
		/// <summary>Tests.</summary>
		public static int ExtraWood, ExtraWool;

		static void Times(object o, string field, float factor) { Traverse f = Traverse.Create(o).Field(field); f.SetValue(f.GetValue<float>() * factor); }

		internal static void HookHeld(GameObject o) { foreach (Hook h in o.GetComponentsInChildren<Hook>(true)) { h.pullSpeed *= PullFactor; h.gatherTime *= GatherFactor; } }
		internal static void AxeHeld(GameObject o) { foreach (Axe a in o.GetComponentsInChildren<Axe>(true)) a.chopBlockTime *= ChopFactor; }
		internal static void MacheteHeld(GameObject o) { foreach (MeleeWeapon w in o.GetComponentsInChildren<MeleeWeapon>(true)) { Traverse t = Traverse.Create(w).Field("damage"); t.SetValue(Mathf.RoundToInt(t.GetValue<int>() * DamageFactor)); } }
		internal static void FlippersWorn(Equipment e) { Traverse f = Traverse.Create(e).Field("swimSpeedMultiplier"); f.SetValue(1f + (f.GetValue<float>() - 1f) * SwimFactor); }
		internal static void TankWorn(Equipment e) { Times(e, "oxygenLostMultiplier", AirFactor); }
		internal static void ShovelHeld(GameObject o) { if (o.GetComponent<OreGlow>() == null) o.AddComponent<OreGlow>(); }
		internal static void RodHeld(GameObject o)
		{
			foreach (FishingRod r in o.GetComponentsInChildren<FishingRod>(true))
			{
				if (r.bobber == null || !r.bobber.transform.IsChildOf(o.transform)) { RareOres.Warn("emerald rod: its bobber isn't part of its model"); continue; }
				Interval_Float w = Traverse.Create(r.bobber).Field("waitTime").GetValue<Interval_Float>(); if (w == null) continue; w.minValue *= BiteFactor; w.maxValue *= BiteFactor;
			}
		}
		internal static void DetectorHeld(GameObject o)
		{
			foreach (MetalDetector d in o.GetComponentsInChildren<MetalDetector>(true)) { Times(d, "searchCooldown", BeepFactor); Times(d, "minimumSearchCooldown", BeepFactor); if (d.GetComponent<OreFinder>() == null) d.gameObject.AddComponent<OreFinder>().Detector = d; }
		}
		internal static void NetHeld(GameObject o)
		{
			foreach (ThrowableComponent_NetGun g in o.GetComponentsInChildren<ThrowableComponent_NetGun>(true)) { Times(g, "reloadDuration", ReloadFactor); Times(g, "originShotCooldown", ReloadFactor); Traverse f = Traverse.Create(g).Field("throwForce"); f.SetValue(f.GetValue<Vector3>() * ThrowFactor); }
		}

		/// <summary>The lamp's own light, before a moonstone shone in it (the model is shared with Raft's head light).</summary>
		static readonly Dictionary<Light, KeyValuePair<Vector2, Color>> lamps = new Dictionary<Light, KeyValuePair<Vector2, Color>>();
		internal static void MoonLight(Equipment e, bool on)
		{
			Traverse t = Traverse.Create(e); Light l = t.Field("lightSourceLight").GetValue<Light>();
			if (l == null) { Transform m = t.Field("localModel").GetValue<Transform>() ?? t.Field("remoteModel").GetValue<Transform>(); l = m != null ? m.GetComponentInChildren<Light>(true) : null; }
			if (l == null) return; KeyValuePair<Vector2, Color> was; if (!lamps.TryGetValue(l, out was)) lamps[l] = was = new KeyValuePair<Vector2, Color>(new Vector2(l.range, l.intensity), l.color);
			l.range = was.Key.x * (on ? LightRange : 1f); l.intensity = was.Key.y * (on ? LightStrength : 1f); l.color = on ? new Color(0.72f, 0.86f, 1f) : was.Value;
		}

		static int chops, sheared; internal static bool Shearing;
		/// <summary>What the tree in front of the axe gives next, or null.</summary>
		internal static Item_Base TreeAhead(Axe a)
		{
			Network_Player p = a.GetComponentInParent<Network_Player>(); if (p == null || !p.IsLocalPlayer || !OreHand.Holds(p, Axe)) return null;
			RaycastHit hit; if (!Helper.HitAtCursor(out hit, 5f, Traverse.Create(a).Field("hitmask").GetValue<LayerMask>(), QueryTriggerInteraction.UseGlobal) || hit.transform.tag != "Tree") return null;
			HarvestableTree tree = hit.transform.GetComponentInParent<HarvestableTree>(); if (tree == null || tree.Depleted) return null; return NextOf(tree);
		}
		internal static Item_Base NextOf(HarvestableTree tree)
		{
			YieldHandler y = tree != null && tree.PickupItem != null ? tree.PickupItem.yieldHandler : null; Cost c = y != null && y.Yield != null && y.Yield.Count > 0 ? y.Yield[0] : null; return c != null ? c.item : null;
		}
		internal static void Chopped(Item_Base got)
		{
			if (got == null || ++chops % ChopsPerExtra != 0) return; Network_Player me = RAPI.GetLocalPlayer(); if (me == null) return; me.Inventory.AddItem(got.UniqueName, 1); QuestSteps.Gathered(got.UniqueName, 1); ExtraWood++;
		}
		internal static void Sheared(Item_Base got)
		{
			if (got == null || ++sheared % ShearsPerExtra != 0) return; Network_Player me = RAPI.GetLocalPlayer(); if (me == null) return; me.Inventory.AddItem(got.UniqueName, 1); QuestSteps.Gathered(got.UniqueName, 1); ExtraWool++;
		}

		/// <summary>The lure's better fish: how many more draws the rod in the hand gives.</summary>
		internal static int RodDraws(Network_Player me) { return OreHand.Holds(me, Rod) ? 1 : 0; }

		static TreasurePointManager manager; internal static TreasurePointManager Treasures { get { if (manager == null) manager = UnityEngine.Object.FindObjectOfType<TreasurePointManager>(); return manager; } }
		/// <summary>What Raft calls a buried thing ("Suitcase"), or just a treasure.</summary>
		internal static string NameOf(TreasurePoint p)
		{
			try { PickupItem i = p != null && p.pickupNetworked != null ? p.pickupNetworked.PickupItem : null; string s = i != null ? i.PickupName : null; if (!string.IsNullOrEmpty(s) && !s.Contains("/")) return s; } catch { }
			return "Buried treasure";
		}
	}

	/// <summary>On the emerald detector's hand model: what is buried nearest, and how far, while it searches.</summary>
	public sealed class OreFinder : MonoBehaviour
	{
		public MetalDetector Detector; Network_Player player; bool shown; float next; string says = "";
		/// <summary>What stands on the screen now.</summary>
		public string Says { get { return shown ? says : ""; } }
		void Update()
		{
			if (Detector == null) return; if (player == null) { player = GetComponentInParent<Network_Player>(); if (player == null) return; } if (!player.IsLocalPlayer) return;
			Traverse t = Traverse.Create(Detector); bool on = CanvasHelper.ActiveMenu == MenuType.None && t.Field("isHoldingUseButton").GetValue<bool>(); TreasurePoint p = on ? t.Field("currentClosestPoint").GetValue<TreasurePoint>() : null; float far = p != null ? t.Field("distanceToClosest").GetValue<float>() : 0f;
			DisplayTextManager hints = CustomNote.Hints; if (hints == null) return;
			if (p == null || !p.IsBuried || far > OreTools.NamesNear) { Hide(hints); return; }
			if (Time.time >= next || !shown) { next = Time.time + 0.4f; says = OreTools.NameOf(p) + ", " + Mathf.Max(1, Mathf.RoundToInt(far)).ToString(CultureInfo.InvariantCulture) + " m"; }
			shown = true; hints.ShowText(says, 0, true, 0);
		}
		void Hide(DisplayTextManager hints) { if (!shown) return; shown = false; if (hints != null) hints.HideDisplayTexts(); }
		void OnDisable() { Hide(CustomNote.Hints); }
	}

	/// <summary>On the moonstone shovel's hand model: treasure buried near the player glows through the ground, for them alone.</summary>
	public sealed class OreGlow : MonoBehaviour
	{
		const int Most = 3; const float High = 1.5f, Wide = 0.55f;
		Network_Player player; float next; readonly List<TreasurePoint> near = new List<TreasurePoint>(); readonly List<GameObject> glows = new List<GameObject>(); static Mesh strip, star; static Material paint; const int Stars = 7;
		public int Shown { get { return glows.Count(g => g != null && g.activeSelf); } }
		void Update()
		{
			if (player == null) { player = GetComponentInParent<Network_Player>(); if (player == null) return; } if (!player.IsLocalPlayer) return;
			if (Time.time >= next)
			{
				next = Time.time + 0.5f; near.Clear(); TreasurePointManager m = OreTools.Treasures;
				if (m != null) near.AddRange(BuriedTreasure.AllPoints(m).Where(p => p.IsBuried && (p.transform.position - player.FeetPosition).sqrMagnitude < OreTools.GlowNear * OreTools.GlowNear).OrderBy(p => (p.transform.position - player.FeetPosition).sqrMagnitude).Take(Most));
				while (glows.Count < near.Count) glows.Add(Make()); for (int i = 0; i < glows.Count; i++) if (glows[i] != null) glows[i].SetActive(i < near.Count);
			}
			Camera c = Camera.main;
			for (int i = 0; i < near.Count && i < glows.Count; i++)
			{
				if (near[i] == null || glows[i] == null) { if (glows[i] != null) glows[i].SetActive(false); continue; } Transform g = glows[i].transform; g.position = near[i].transform.position; if (c == null) continue; Vector3 d = c.transform.position - g.position; d.y = 0f; if (d.sqrMagnitude > 0.01f) g.rotation = Quaternion.LookRotation(-d.normalized, Vector3.up);
				// (stronger the nearer, breathing slowly)
				float a = Mathf.Clamp01(1.15f - d.magnitude / OreTools.GlowNear) * (0.75f + 0.25f * Mathf.Sin(Time.time * 2.2f + i)); glows[i].GetComponent<MeshRenderer>().material.color = new Color(1f, 1f, 1f, a); Light l = glows[i].GetComponent<Light>(); if (l != null) l.intensity = 1.6f * a;
				// (sparks that rise out of the ground, turn and go out: white, so they are seen on grass at noon too)
				for (int k = 0; k < Stars && k < g.childCount; k++) { float t = Mathf.Repeat(Time.time * 0.32f + k * 0.37f, 1f), size = 0.13f * Mathf.Sin(Mathf.PI * t) * (0.7f + 0.3f * Mathf.Sin(Time.time * 9f + k * 2f)) * (1f + 0.25f * (k % 3)); Transform w = g.GetChild(k); w.localPosition = new Vector3(Mathf.Sin(k * 2.4f + t) * 0.42f, 0.05f + t * 1.35f, Mathf.Cos(k * 1.7f) * 0.15f - 0.05f); w.localRotation = Quaternion.Euler(0f, 0f, k * 25f + Time.time * 35f); w.localScale = Vector3.one * size; }
			}
		}
		void OnDisable() { foreach (GameObject g in glows) if (g != null) g.SetActive(false); next = 0f; }
		void OnDestroy() { foreach (GameObject g in glows) if (g != null) Destroy(g); }

		/// <summary>A soft blue shimmer that rises from the ground with sparks in it, and a light.</summary>
		static GameObject Make()
		{
			if (strip == null)
			{
				strip = new Mesh { name = "CI_OreGlow", hideFlags = HideFlags.HideAndDontSave }; Color a = new Color(0.22f, 0.58f, 1f, 0.6f), n = new Color(0.22f, 0.58f, 1f, 0f); const int K = 12; var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
				for (int r = 0; r <= K; r++) { float y = r / (float)K; foreach (int x in new[] { -1, 0, 1 }) { v.Add(new Vector3(x * Wide * (1f - 0.55f * y), -0.05f + y * High, 0f)); col.Add(x == 0 ? Color.Lerp(n, a, Mathf.Clamp01(y * 5f) * (1f - y) * (1f - y)) : n); } }
				for (int r = 0; r < K; r++) for (int x = 0; x < 2; x++) { int i = r * 3 + x; t.AddRange(new[] { i, i + 3, i + 1, i + 1, i + 3, i + 4 }); } strip.SetVertices(v); strip.SetColors(col); strip.SetTriangles(t, 0); strip.RecalculateBounds();
				star = new Mesh { name = "CI_OreSpark", hideFlags = HideFlags.HideAndDontSave }; v.Clear(); col.Clear(); t.Clear(); v.Add(Vector3.zero); col.Add(Color.white);
				for (int k = 0; k < 8; k++) { float w = k * Mathf.PI / 4f; v.Add(new Vector3(Mathf.Cos(w), Mathf.Sin(w), 0f) * (k % 2 == 0 ? 1f : 0.24f)); col.Add(k % 2 == 0 ? new Color(0.45f, 0.8f, 1f, 0.7f) : new Color(0.75f, 0.92f, 1f, 1f)); t.AddRange(new[] { 0, 1 + (k + 1) % 8, 1 + k }); } star.SetVertices(v); star.SetColors(col); star.SetTriangles(t, 0); star.RecalculateBounds();
				paint = new Material(Shader.Find("Sprites/Default")) { renderQueue = UpgradeParts.OverSea, hideFlags = HideFlags.HideAndDontSave };
			}
			var g = new GameObject("CI_OreGlow"); g.AddComponent<MeshFilter>().sharedMesh = strip; MeshRenderer mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = paint; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; Material own = mr.material;
			for (int k = 0; k < Stars; k++) { var w = new GameObject("spark"); w.transform.SetParent(g.transform, false); w.transform.localScale = Vector3.zero; w.AddComponent<MeshFilter>().sharedMesh = star; MeshRenderer wr = w.AddComponent<MeshRenderer>(); wr.sharedMaterial = own; wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; wr.receiveShadows = false; }
			Light l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.62f, 0.85f, 1f); l.range = 3f; l.shadows = LightShadows.None; return g;
		}
	}

	[HarmonyPatch(typeof(Axe), "OnAxeHit")]
	static class OreAxeChops
	{
		static void Prefix(Axe __instance, out Item_Base __state) { __state = null; try { __state = OreTools.TreeAhead(__instance); } catch (Exception e) { RareOres.Warn("axe: " + e.Message); } }
		static void Postfix(Item_Base __state) { try { OreTools.Chopped(__state); } catch (Exception e) { RareOres.Warn("axe: " + e.Message); } }
	}
	[HarmonyPatch(typeof(ResourceCollector), "OnHarvest")]
	static class OreShearsUse
	{
		static void Prefix(ResourceCollector __instance) { try { Network_Player p = __instance.GetComponentInParent<Network_Player>(); OreTools.Shearing = p != null && p.IsLocalPlayer && OreHand.Holds(p, OreTools.Shears); } catch { OreTools.Shearing = false; } }
		static Exception Finalizer(Exception __exception) { OreTools.Shearing = false; return __exception; }
	}
	[HarmonyPatch(typeof(ResourceRegenerative), "HarvestResource")]
	static class OreShearsYield { static void Postfix(Item_Base __result) { if (!OreTools.Shearing) return; OreTools.Shearing = false; try { OreTools.Sheared(__result); } catch (Exception e) { RareOres.Warn("shears: " + e.Message); } } }
	/// <summary>A moonstone rests in the daylight: the head light wears out only at night.</summary>
	[HarmonyPatch(typeof(Equipment_HeadLight), "UpdateEquipment")]
	static class OreHeadLightRests { static void Prefix(Equipment_HeadLight __instance) { if (__instance.equipableItem == null || __instance.equipableItem.UniqueName != OreTools.HeadLight || NightDanger.IsNight) return; Traverse.Create(__instance).Field("timer").SetValue(0f); } }
}
