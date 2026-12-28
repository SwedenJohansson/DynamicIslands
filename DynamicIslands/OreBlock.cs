using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// One of the ore things on its block (also on the one that shows where it will stand): the model, its moving joints, its light, and what the player who
	/// looks at it reads and may do - put an ore in, repair, put a battery in or take one out. What it has left: OreWorld. What it does to the sea: OreForces.
	/// </summary>
	public sealed class OreBlock : MonoBehaviour, IRaycastable
	{
		public static readonly List<OreBlock> All = new List<OreBlock>();
		/// <summary>The item's name (Raft copies the block, and these with it), and the layer its model lies on.</summary>
		public string Item; public int Layer;

		static readonly int Emission = Shader.PropertyToID("_EmissionColor");
		Block block; RareOres.Fuel fuel; bool fuelKnown, ready, failed, near = true, night; float look, level = -1f, was = -1f, wait, spin; Renderer[] shown; MaterialPropertyBlock mine; Light lamp; Transform beam; Material beamPaint;
		readonly Dictionary<string, Transform> joints = new Dictionary<string, Transform>();

		public bool Placed { get { return block != null && block.hasBeenPlaced; } }
		public uint Index { get { return block != null ? block.ObjectIndex : 0u; } }
		public RareOres.Fuel Fuel { get { if (!fuelKnown) { fuelKnown = true; fuel = RareOres.FuelOf(Item); } return fuel; } }
		public string Label { get { var u = RareOres.Find(Item); return u != null ? u.Display : Item; } }
		string Model { get { return Item == "DI_EmeraldWindow" ? "OreWindow" : RareOres.Find(Item).Icon; } }
		bool Glass { get { return Item == "DI_WeatherGlobe" || Item == "DI_HomingBeacon" || Item == "DI_EmeraldWindow"; } }
		/// <summary>Tests: whether its model is there; its light.</summary>
		public bool Shown { get { return shown != null; } }
		public Light Lamp { get { return lamp; } }
		public Transform Joint(string n) { Transform t; return joints.TryGetValue(n, out t) ? t : null; }

		void OnEnable() { if (!All.Contains(this)) All.Add(this); }
		void OnDisable() { All.Remove(this); }
		void OnDestroy() { All.Remove(this); if (beamPaint != null) Destroy(beamPaint); }

		#region Its prefab

		/// <summary>The globe off its block, the block's box as big as ours (a little over the floor: it must not overlap what it stands on).</summary>
		internal static void Stand(GameObject go, string name, Vector3 size)
		{
			int layer = Bare(go); AdvancedCollision hold = go.GetComponentInChildren<AdvancedCollision>(true); BoxCollider box = hold != null ? hold.GetComponent<BoxCollider>() : null;
			if (box != null)
			{
				const float Lift = 0.03f; Vector3 s = new Vector3(size.x, Mathf.Max(0.02f, size.y - Lift), size.z), k = box.transform.localScale;
				box.center = box.transform.InverseTransformPoint(go.transform.TransformPoint(new Vector3(0f, Lift + s.y / 2f, 0f))); box.size = new Vector3(s.x / k.x, s.y / k.y, s.z / k.z);
			}
			else RareOres.Warn(name + ": the globe has no box");
			// (path stones are walked over: nothing solid but the floor under them)
			if (name == "DI_MoonPath") foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) if (box == null || c != box) c.isTrigger = true;
			OreBlock t = go.AddComponent<OreBlock>(); t.Item = name; t.Layer = layer;
		}
		/// <summary>Raft's solid wooden window wall with our model in it: its colliders stay.</summary>
		internal static void Window(GameObject go) { OreBlock t = go.AddComponent<OreBlock>(); t.Item = "DI_EmeraldWindow"; t.Layer = Bare(go); }
		static int Bare(GameObject go)
		{
			int layer = go.layer; foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) { layer = r.gameObject.layer; MeshFilter f = r.GetComponent<MeshFilter>(); DestroyImmediate(r); if (f != null) DestroyImmediate(f); } foreach (LODGroup l in go.GetComponentsInChildren<LODGroup>(true)) DestroyImmediate(l); return layer;
		}

		#endregion

		#region How it looks

		void Update()
		{
			if (failed) return; if (block == null) block = GetComponent<Block>(); if (shown == null) { Show(); if (shown == null) return; }
			if (Time.time >= look)
			{
				look = Time.time + 0.5f; Camera c = Camera.main; near = c == null || (c.transform.position - transform.position).sqrMagnitude < 60f * 60f; night = NightDanger.IsNight; Slow();
				if (Placed && !ready && Index != 0) { ready = true; if (Fuel != null) try { GameObject h = CustomNote.InteractHolder(gameObject); h.GetComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { this }); } catch (Exception e) { RareOres.Warn(Label + " can't be used: " + e.Message); } }
			}
			if (beam != null && beam.gameObject.activeSelf) Beam(); if (!near) return; float t = Time.time; Move(t);
			float to = Glow(t); level = level < 0f ? to : Mathf.MoveTowards(level, to, Time.deltaTime * 0.8f); if (Mathf.Abs(level - was) < 0.012f) return; was = level; var e2 = new Color(1.6f * level, 1.6f * level, 1.6f * level);
			for (int i = 0; i < shown.Length; i++) { shown[i].GetPropertyBlock(mine); mine.SetColor(Emission, e2); shown[i].SetPropertyBlock(mine); } if (lamp != null) lamp.intensity = Power * level;
		}

		OreWorld.Thing State { get { return Placed && Index != 0 ? OreWorld.Of(Index) : null; } }
		/// <summary>Works now: has its ore (one that is only shown while it is placed works too, to look at).</summary>
		public bool Works { get { if (!Placed) return true; if (Fuel == null) return true; OreWorld.Thing t = State; return t != null && t.Works; } }

		float Glow(float t)
		{
			switch (Item)
			{
				case "DI_MoonLamp": return Works ? night ? 1f : 0.25f : 0f;
				case "DI_MoonPath": return night ? 0.85f : 0.15f;
				case "DI_HomingBeacon": return Works ? 0.8f + 0.2f * Mathf.Sin(t * 2f) : 0f;
				case "DI_EmeraldWindow": return night ? 0.1f : 0.3f;
				case "DI_WarmNest": return Works ? 0.7f + 0.2f * Mathf.Sin(t * 0.9f) : 0f;
				case "DI_RaftMagnet": return Works ? 0.5f + (OreForces.Pulls(this) ? 0.4f * Mathf.Abs(Mathf.Sin(t * 5f)) : 0f) : 0f;
				case "DI_LightningMast": OreWorld.Thing s = State; return s != null && s.Full > 0 ? 0.7f + 0.3f * Mathf.PerlinNoise(t * 4f, 1f) : 0.05f;
				default: return Works ? 0.5f : 0f;
			}
		}
		float Power { get { return Item == "DI_MoonLamp" ? 1.5f : Item == "DI_HomingBeacon" ? 1.6f : 0.7f; } }

		void Move(float t)
		{
			Transform j; bool on = Works;
			if (Item == "DI_HomingBeacon" && joints.TryGetValue("gem", out j)) { if (on) spin += Time.deltaTime * 40f; j.localRotation = Quaternion.Euler(0f, spin, 0f); }
			else if (Item == "DI_RaftMagnet" && joints.TryGetValue("head", out j)) { if (on) spin += Time.deltaTime * (OreForces.Pulls(this) ? 70f : 12f); j.localRotation = Quaternion.Euler(0f, spin, 0f); }
			else if (Item == "DI_WeatherGlobe") foreach (KeyValuePair<string, Transform> k in joints) if (k.Value.localScale.x > 0.5f && Array.IndexOf(OreForces.Skies, k.Key) >= 0) k.Value.localRotation = Quaternion.Euler(0f, t * 14f, 0f);
		}

		static readonly Vector3 None = Vector3.one * 0.001f;
		/// <summary>Twice a second: what shows a state, and the lights.</summary>
		void Slow()
		{
			Transform j; OreWorld.Thing s = State;
			if (Item == "DI_WeatherGlobe") { string sky = !Placed ? "sun" : Works ? OreForces.NextSky : null; foreach (string n in OreForces.Skies) if (joints.TryGetValue(n, out j)) j.localScale = n == sky ? Vector3.one : None; }
			if (Item == "DI_LightningMast") for (int i = 0; i < 2; i++) if (joints.TryGetValue("cell" + i, out j)) j.localScale = s != null && s.Flat + s.Full > i ? Vector3.one : None;
			bool lit = Placed && near && Works && (Item == "DI_HomingBeacon" || ((Item == "DI_MoonLamp" || Item == "DI_MoonPath" || Item == "DI_WarmNest") && night && LampAllowed()));
			if (lit && lamp == null) lamp = MakeLamp(); if (lamp != null && lamp.enabled != lit) lamp.enabled = lit;
			if (Item == "DI_HomingBeacon") { bool up = Placed && Works; if (up && beam == null) MakeBeam(); if (beam != null && beam.gameObject.activeSelf != up) beam.gameObject.SetActive(up); }
		}

		/// <summary>Path stones shine by their paint; a real light only every so often, so that a whole deck of them costs nothing.</summary>
		bool LampAllowed()
		{
			if (Item != "DI_MoonPath" || (lamp != null && lamp.enabled)) return true;
			foreach (OreBlock b in All) if (b != this && b != null && b.Item == Item && b.lamp != null && b.lamp.enabled && (b.transform.position - transform.position).sqrMagnitude < 9f) return false; return true;
		}

		Light MakeLamp()
		{
			var go = new GameObject("Light"); go.transform.SetParent(transform, false); Light l = go.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.bounceIntensity = 0f;
			switch (Item)
			{
				case "DI_HomingBeacon": go.transform.localPosition = new Vector3(0f, 1.25f, 0f); l.color = new Color(0.35f, 1f, 0.55f); l.range = 9f; break;
				case "DI_MoonPath": go.transform.localPosition = new Vector3(0f, 0.35f, 0f); l.color = new Color(0.65f, 0.82f, 1f); l.range = 4f; break;
				case "DI_WarmNest": go.transform.localPosition = new Vector3(0f, 0.5f, 0f); l.color = new Color(1f, 0.72f, 0.35f); l.range = 4f; break;
				default: go.transform.localPosition = new Vector3(0f, 0.6f, 0f); l.color = new Color(0.72f, 0.86f, 1f); l.range = 9f; break;
			}
			l.intensity = Power * Mathf.Max(0f, level); return l;
		}

		#endregion

		#region The beacon's light in the sky

		/// <summary>Two crossed strips, 120 m up, that turn to the camera: seen from far off, faint from near by.</summary>
		void MakeBeam()
		{
			var go = new GameObject("CI_OreBeam"); go.transform.SetParent(transform, false); go.transform.localPosition = new Vector3(0f, 1.3f, 0f); beam = go.transform; const float H = 120f, W = 0.9f;
			var m = new Mesh { name = "CI_OreBeam" }; m.vertices = new[] { new Vector3(-W, 0f, 0f), new Vector3(0f, 0f, 0f), new Vector3(W, 0f, 0f), new Vector3(-W * 2f, H, 0f), new Vector3(0f, H, 0f), new Vector3(W * 2f, H, 0f) };
			Color a = new Color(0.25f, 1f, 0.5f, 0.55f), n = new Color(0.25f, 1f, 0.5f, 0f); m.colors = new[] { n, a, n, n, n, n }; m.triangles = new[] { 0, 3, 1, 1, 3, 4, 1, 4, 2, 2, 4, 5 }; m.RecalculateBounds();
			go.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = go.AddComponent<MeshRenderer>(); beamPaint = new Material(Shader.Find("Sprites/Default")) { renderQueue = UpgradeParts.OverSea }; r.sharedMaterial = beamPaint; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
		}
		void Beam()
		{
			Camera c = Camera.main; if (c == null) return; Vector3 d = c.transform.position - beam.position; d.y = 0f; if (d.sqrMagnitude < 0.01f) return; beam.rotation = Quaternion.LookRotation(-d.normalized, Vector3.up); float far = d.magnitude;
			// (as wide in the picture from far off as from near by: a thread at 500 m would be lost)
			beam.localScale = new Vector3(Mathf.Clamp(far / 60f, 0.35f, 6f), 1f, 1f); float a = Mathf.Clamp01((far - 2f) / 25f) * (night ? 0.9f : 0.6f) * (0.9f + 0.1f * Mathf.Sin(Time.time * 2f)); beamPaint.color = new Color(1f, 1f, 1f, a);
		}

		#endregion

		#region The model

		void Show()
		{
			var u = RareOres.Find(Item); if (u == null) { failed = true; return; } MonsterLooks.Look body = MonsterLooks.Want(Model, true), clear = Glass ? MonsterLooks.Want(Model + "Clear", true) : null;
			if (body.Failed) { failed = true; Debug.LogError("[CUSTOM ISLANDS] " + Item + " has no model"); return; } if (!body.Ready || (clear != null && !clear.Ready && !clear.Failed)) return;
			mine = new MaterialPropertyBlock(); var root = new GameObject("CI_" + Item) { layer = Layer }; root.transform.SetParent(transform, false); Vector3 s = transform.lossyScale; if (Item == "DI_EmeraldWindow" && s.x != 0f) root.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
			var made = new List<Renderer> { Hang(root.transform, body, joints, Layer, false) }; if (clear != null && clear.Ready && clear.Mesh != null) made.Add(Hang(root.transform, clear, null, Layer, true)); night = NightDanger.IsNight; shown = made.ToArray(); Slow();
			OccupyingComponent o = GetComponentInChildren<OccupyingComponent>(true); if (o != null) try { AccessTools.Method(typeof(OccupyingComponent), "Awake").Invoke(o, null); } catch (Exception e) { RareOres.Warn(Item + ": Raft doesn't know its model: " + e.Message); }
		}

		internal static Renderer Hang(Transform on, MonsterLooks.Look l, Dictionary<string, Transform> named, int layer, bool clear)
		{
			var go = new GameObject(l.Name) { layer = layer }; go.transform.SetParent(on, false); MonsterShape s = l.Shape; var bones = new Transform[s.Joints.Length];
			for (int i = 0; i < bones.Length; i++) { var j = new GameObject(s.Joints[i]) { layer = layer }; bones[i] = j.transform; int up = s.Parents[i]; bones[i].SetParent(up < 0 ? go.transform : bones[up], false); bones[i].localPosition = up < 0 ? s.Binds[i] : s.Binds[i] - s.Binds[up]; if (named != null) named[s.Joints[i]] = bones[i]; }
			SkinnedMeshRenderer r = go.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = l.Mesh; r.bones = bones; r.rootBone = go.transform; r.quality = SkinQuality.Bone2; r.updateWhenOffscreen = false; r.skinnedMotionVectors = false; Bounds b = l.Mesh.bounds; b.Expand(0.2f); r.localBounds = b; r.sharedMaterial = l.Material;
			r.shadowCastingMode = clear ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = !clear; return r;
		}

		#endregion

		#region Used by the player

		static string Count(float left, RareOres.Fuel f) { int n = Mathf.CeilToInt(left); string unit = f.Unit; if (n == 1) unit = unit == "young" ? "young" : unit.EndsWith("s", StringComparison.Ordinal) ? unit.Substring(0, unit.Length - 1) : unit; return n + " " + unit; }
		/// <summary>What the player who looks at it reads.</summary>
		internal string Says()
		{
			OreWorld.Thing s = State; if (s == null || Fuel == null) return Label; string t = Label + ": " + (s.Works ? Count(s.Left, Fuel) + " left" : "needs " + Fuel.OreName);
			if (Item == "DI_WeatherGlobe" && s.Works) t += " - next: " + OreForces.SkyWord(OreForces.NextSky); if (Item == "DI_LightningMast") t += " - " + (s.Flat + s.Full == 0 ? "no battery in it" : s.Full + " charged, " + s.Flat + " waiting"); return t;
		}
		bool CanFeed(OreWorld.Thing s) { return s != null && s.Left <= Fuel.Full * (Fuel.Full <= 4f ? 0.76f : 0.5f); }

		/// <summary>What E would do now, and what is said about it: "feed", "repair", "flatin", "fullin", "out" or null.</summary>
		internal string Offers(Network_Player me, out string says)
		{
			OreWorld.Thing s = State; says = Says(); if (s == null || me == null || me.Inventory == null) return null; ItemInstance h = me.Inventory.GetSelectedHotbarItem(); string held = h != null ? h.UniqueName : null;
			if (CanFeed(s) && me.Inventory.GetItemCount(Fuel.Ore) > 0 && (!s.Works || held == Fuel.Ore || Item != "DI_RepairAnvil" && Item != "DI_LightningMast")) { says = Says() + "\nPut in " + Fuel.OreName; return "feed"; }
			if (Item == "DI_RepairAnvil" && s.Works)
			{
				Slot w = Worst(me); if (w == null) { says += "\nHold something worn to repair it"; return null; } string what = w.itemInstance.settings_Inventory.DisplayName;
				if (me.Inventory.GetItemCount("Scrap") < 3 || me.Inventory.GetItemCount("MetalIngot") < 1) { says += "\nTo repair: " + what + " - takes 3 scrap and 1 metal ingot"; return null; } says += "\nRepair " + what + " (3 scrap, 1 metal ingot)"; return "repair";
			}
			if (Item == "DI_LightningMast")
			{
				if (held == "Battery" && s.Flat + s.Full < 2) { bool full = h.Uses >= h.baseItem.MaxUses; says += "\nPut in the battery"; return full ? "fullin" : "flatin"; }
				if (s.Flat + s.Full > 0) { says += "\nTake out a battery"; return "out"; } says += "\nHold a battery to put it in";
			}
			return null;
		}

		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; Network_Player me = RAPI.GetLocalPlayer(); if (hints == null || !Placed) return; string says, what = Offers(me, out says);
			if (what == null) { hints.ShowText(says, 0, true, 0); return; } hints.ShowText(says, CustomNote.InteractKey, 0, 0, true); if (!CustomNote.InteractPressed() || Time.time < wait) return; wait = Time.time + 0.6f; OreWorld.Ask(what, Index);
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }

		static bool WornOut(Slot s) { return s != null && s.HasValidItemInstance() && s.itemInstance.baseItem.MaxUses > 1 && s.itemInstance.settings_Inventory.StackSize == 1 && s.itemInstance.Uses < s.itemInstance.baseItem.MaxUses && s.itemInstance.UniqueName != "Battery" && Mends(s.itemInstance.baseItem); }
		/// <summary>What an anvil can mend: tools, weapons and what is worn; not a bottle that is half empty or a thing with a charge.</summary>
		static bool Mends(Item_Base i)
		{
			if (i.settings_equipment != null && i.settings_equipment.EquipType != EquipSlotType.None) return true; CraftingCategory c = i.settings_recipe != null ? i.settings_recipe.CraftingCategory : CraftingCategory.Nothing; return (c == CraftingCategory.Tools || c == CraftingCategory.Weapons || c == CraftingCategory.Equipment) && (i.settings_consumeable == null || i.settings_consumeable.FoodType == FoodType.None);
		}
		/// <summary>The worn thing to be mended: the one in the hand, else the most worn one on the body.</summary>
		internal static Slot Worst(Network_Player me)
		{
			Slot hand = me.Inventory.hotbar != null ? me.Inventory.GetSelectedHotbarSlot() : null; if (WornOut(hand)) return hand;
			return me.Inventory.equipSlots.Cast<Slot>().Where(WornOut).OrderBy(s => s.itemInstance.Uses / (float)s.itemInstance.baseItem.MaxUses).FirstOrDefault();
		}
		/// <summary>The host has taken a repair off the anvil: the thing is like new, and its price is paid.</summary>
		internal static void Repair(Network_Player me)
		{
			Slot s = Worst(me); if (s == null || me.Inventory.GetItemCount("Scrap") < 3 || me.Inventory.GetItemCount("MetalIngot") < 1) return; me.Inventory.RemoveItem("Scrap", 3); me.Inventory.RemoveItem("MetalIngot", 1);
			s.itemInstance.Uses = s.itemInstance.baseItem.MaxUses; s.RefreshComponents(); OreFx.Sound(me.transform.position, "anvil"); RareOres.Log("Repaired " + s.itemInstance.UniqueName);
		}
		internal static void TakeBattery(Network_Player me, bool full)
		{
			Slot s = me.Inventory.GetSelectedHotbarSlot(); if (s == null || !s.HasValidItemInstance() || s.itemInstance.UniqueName != "Battery") s = me.Inventory.allSlots.FirstOrDefault(x => x != null && x.HasValidItemInstance() && x.itemInstance.UniqueName == "Battery" && (x.itemInstance.Uses >= x.itemInstance.baseItem.MaxUses) == full);
			if (s == null) return; if (s.itemInstance.Amount > 1) { s.itemInstance.Amount--; s.RefreshComponents(); } else s.SetItem(null);
		}

		#endregion
	}
}
