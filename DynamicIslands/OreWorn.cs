using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>The pearl necklace, the diver's bracelet and the clear-sight goggles: what they do for whoever wears them, and how they wear out. (On and off,
	/// the models: as the monster gear, MonsterGear.Changed and MonsterGearParts.)</summary>
	public static class OreWorn
	{
		public const string Necklace = "DI_PearlNecklace", Bracelet = "DI_DiversBracelet", Goggles = "DI_ClearGoggles"; public const float Breath = 1.5f, Clear = 0.42f, SharkNear = 25f;
		/// <summary>Of all players: who wears a necklace (the host's shark goes by it).</summary>
		static readonly HashSet<Network_Player> pearls = new HashSet<Network_Player>();
		internal static bool Wears(Network_Player p) { return p != null && pearls.Count > 0 && pearls.Contains(p); }

		internal static void Changed(Upgrade u, Equipment e, bool on)
		{
			if (u.Name != Necklace) return; Network_Player p = Traverse.Create(e).Field("playerNetwork").GetValue<Network_Player>(); pearls.RemoveWhere(x => x == null); if (p == null) return; if (on) pearls.Add(p); else pearls.Remove(p);
		}

		/// <summary>The head of this machine's player is under water.</summary>
		internal static bool Under { get { Camera c = Camera.main; return c != null && c.transform.position.y < OreHand.SeaAt(c.transform.position) - 0.05f; } }

		static float next; static bool clear; static UltimateWater.Water sea; static Vector4 own;
		internal static void Tick()
		{
			if (Time.time < next) return; bool goggles = MonsterGear.Wears(Goggles), any = goggles || MonsterGear.Wears(Bracelet) || MonsterGear.Wears(Necklace); next = Time.time + (any ? 0.25f : 1f); if (!any && !clear) return; bool under = Under; See(goggles && under); if (!any) return;
			second += 0.25f; if (second < 1f) return; second = 0f; if (under) { if (goggles) MonsterGear.WearOut(Goggles); if (MonsterGear.Wears(Bracelet)) MonsterGear.WearOut(Bracelet); }
			if (!MonsterGear.Wears(Necklace)) return; Network_Player me = RAPI.GetLocalPlayer(); if (me == null || me.transform.position.y > 0.4f || me.transform.parent != null && me.transform.IsChildOf(PetBody.Pivot ?? me.transform)) return; foreach (AI_NetworkBehaviour a in Animals.All) if (a != null && a.behaviourType == AI_NetworkBehaviourType.Shark && (a.transform.position - me.transform.position).sqrMagnitude < SharkNear * SharkNear) { MonsterGear.WearOut(Necklace); break; }
		}
		static float second;

		/// <summary>Water swallows less of the light, so things show from further away: this machine's own water, only while the wearer's head is under it.</summary>
		static void See(bool on)
		{
			try
			{
				var param = UltimateWater.WaterMaterials.ColorParameter.AbsorptionColor; if (on && sea == null) { sea = RaftSkySea.Sea != null ? RaftSkySea.Sea : UnityEngine.Object.FindObjectOfType<UltimateWater.Water>(); clear = false; } if (sea == null || sea.Materials == null || on == clear) return;
				if (on) { own = sea.Materials.GetParameterValue(param); sea.Materials.GetParameterOverride(param).Value = new Vector4(own.x * Clear, own.y * Clear, own.z * Clear, own.w); } else { sea.Materials.GetParameterOverride(param).Value = own; sea.Materials.ResetParameter(param); } clear = on;
			}
			catch (Exception e) { if (!warned) { warned = true; RareOres.Warn("goggles: " + e.Message); } }
		}
		static bool warned; internal static bool SeesClear { get { return clear; } }
	}

	/// <summary>What is dark deep down is less so through the goggles.</summary>
	[HarmonyPatch(typeof(UltimateWater.WaterMaterials), "UnderwaterLightFadeScale", MethodType.Getter)]
	static class OreGogglesDark { static void Postfix(ref float __result) { if (OreWorn.SeesClear) __result *= 0.5f; } }

	/// <summary>Host: the raft's spikes, its figurehead and the pearl necklace, and the shark. All three together still leave a shark that bites: spikes only
	/// save the places they stand at, the figurehead only makes the bites rarer.</summary>
	public static class OreSharks
	{
		public const float SpikesReach = 1.7f, SpikesHurt = 15f, Notices = 0.5f, Follows = 7f, Rests = 12f; static float restsTill;
		/// <summary>It has just given up on somebody with a necklace: for a while it doesn't look at such a player at all.</summary>
		internal static float Sees { get { return Time.time < restsTill ? 0f : Notices; } }
		static AI_State_Attack_Block_Shark lets; static AI_StateMachine_Shark after; static float since; static OreWorld.Thing figure;
		/// <summary>Tests: how many bites the spikes stopped.</summary>
		public static int Stopped, GaveUp;
		internal static void Reset() { lets = null; after = null; figure = null; restsTill = 0f; }
		internal static void Tick() { figure = OreWorld.Things.FirstOrDefault(t => t.Item == "DI_RaftFigurehead" && t.Works && t.Body != null); }
		/// <summary>Twice as long between two looks for something to bite.</summary>
		internal static float Wait { get { return figure != null && figure.Works ? 2f : 1f; } }

		/// <summary>It starts to bite this block.</summary>
		internal static void Bites(AI_State_Attack_Block_Shark s, Block b)
		{
			if (!Raft_Network.IsHost || b == null || b.buildableItem != null && b.buildableItem.UniqueName.IndexOf("Bait", StringComparison.OrdinalIgnoreCase) >= 0) return; if (figure != null && figure.Works) OreWorld.Use(figure, 1f); OreWorld.Thing t = OreWorld.Near("DI_SharkSpikes", b.transform.position, SpikesReach); if (t == null) return; OreWorld.Use(t, 1f); Stopped++; lets = s;
		}
		internal static bool Letting(AI_State_Attack_Block_Shark s) { return lets != null && lets == s; }
		/// <summary>The frame after: it is hurt and dives away (its state can't be changed while it enters the bite).</summary>
		internal static void LetGo(AI_State_Attack_Block_Shark s)
		{
			if (lets != s) return; lets = null; AI_StateMachine_Shark m = s.GetComponentInParent<AI_StateMachine_Shark>(); if (m == null) m = Traverse.Create(s).Field("stateMachineShark").GetValue<AI_StateMachine_Shark>(); if (m == null) return;
			Network_Host h = ComponentManager<Network_Host>.Value; Network_Entity e = m.networkBehaviour != null ? m.networkBehaviour.networkEntity : null; if (h != null && e != null && !e.IsDead) h.DamageEntity(e, null, SpikesHurt, m.transform.position, Vector3.up, EntityType.Environment, null); if (e != null && e.IsDead) return;
			m.ChangeState(m.GetDiveOrRetreatState(5f)); m.SetSearchBlockProgressCooldown(m.SearchBlockInterval);
		}

		/// <summary>It chases a player: one with a necklace only so long.</summary>
		internal static void Chases(AI_State_Attack_Entity_Shark s)
		{
			AI_StateMachine_Shark m = s.stateMachineShark; Network_Player p = m != null ? m.targetToAttack : null; if (!OreWorn.Wears(p) && !DeepGear.Quiet(p)) { if (after == m) after = null; return; }
			if (after != m) { after = m; since = Time.time; return; } if (Time.time - since < (DeepGear.Hidden(p) ? 0.5f : Follows)) return; after = null; restsTill = Time.time + Rests; GaveUp++; if (s.circulationState != null) m.ChangeState(s.circulationState);
		}
	}

	[HarmonyPatch(typeof(AI_StateMachine_Shark), "SearchBlockInterval", MethodType.Getter)]
	static class OreSharkWait { static void Postfix(ref float __result) { __result *= OreSharks.Wait; } }
	[HarmonyPatch(typeof(AI_State_Attack_Block_Shark), "InitiateAttackOnBlock")]
	static class OreSharkBites { static void Postfix(AI_State_Attack_Block_Shark __instance, Block __0) { try { OreSharks.Bites(__instance, __0); } catch (Exception e) { RareOres.Warn("shark: " + e.Message); } } }
	[HarmonyPatch(typeof(AI_State_Attack_Block_Shark), "UpdateState")]
	static class OreSharkLetsGo { static bool Prefix(AI_State_Attack_Block_Shark __instance) { try { if (OreSharks.Letting(__instance)) { OreSharks.LetGo(__instance); return false; } } catch (Exception e) { RareOres.Warn("shark lets go: " + e.Message); } return true; } }
	[HarmonyPatch(typeof(AI_State_Attack_Entity_Shark), "UpdateState")]
	static class OreSharkChases { static void Postfix(AI_State_Attack_Entity_Shark __instance) { if (!Raft_Network.IsHost) return; try { OreSharks.Chases(__instance); } catch (Exception e) { RareOres.Warn("shark chases: " + e.Message); } } }
	/// <summary>How far off it notices a player who wears a necklace: half.</summary>
	[HarmonyPatch(typeof(AI_State_Circulate_Shark), "UpdateState")]
	static class OreSharkNotices
	{
		static void Prefix(AI_State_Circulate_Shark __instance, out float __state)
		{
			__state = -1f; if (!Raft_Network.IsHost) return; try { Traverse f = Traverse.Create(__instance).Field("playerDistance"); if (!f.FieldExists()) return; float d = f.GetValue<float>(); Network_Player p = Helper.ClosestPlayerInWaterToPoint(__instance.transform.position, d, false); if (OreWorn.Wears(p) || DeepGear.Quiet(p)) { __state = d; f.SetValue(d * (DeepGear.Hidden(p) ? 0f : OreWorn.Wears(p) ? OreSharks.Sees : DeepGear.Notices)); } } catch (Exception e) { if (!warned) { warned = true; RareOres.Warn("shark notices: " + e.Message); } }
		}
		static bool warned;
		static Exception Finalizer(Exception __exception, AI_State_Circulate_Shark __instance, float __state) { if (__state >= 0f) Traverse.Create(__instance).Field("playerDistance").SetValue(__state); return __exception; }
	}

	/// <summary>The raft magnet: what floats within 12 m comes slowly to it. Each machine moves its own copies (Raft doesn't send where they float); the host
	/// counts what it has brought in. One works at a time: the oldest.</summary>
	public static class OreMagnet
	{
		public const float Reach = 12f, Pull = 0.9f, Counts = 3.2f, Carry = 2.2f; static Vector3 was; internal static uint Working; static float look; static Transform at; static readonly HashSet<uint> brought = new HashSet<uint>(); static readonly List<Transform> near = new List<Transform>(); static OreWorld.Thing thing;
		/// <summary>Tests: what it moves now.</summary>
		public static int Moving { get { return near.Count; } }
		internal static void Reset() { Working = 0; at = null; brought.Clear(); near.Clear(); thing = null; }
		internal static void Tick()
		{
			if (Time.time >= look) { look = Time.time + 0.4f; Look(); } if (at == null) return; Vector3 to = at.position, along = to - was; was = to; if (near.Count == 0) return;
			// (what it has hold of also comes along with the raft, or a drifting raft leaves it behind; not at full sail)
			along.y = 0f; along = along.sqrMagnitude > 9f ? Vector3.zero : Vector3.ClampMagnitude(along, Carry * Mathf.Min(Time.deltaTime, 0.1f)); float step = Pull * Mathf.Min(Time.deltaTime, 0.1f);
			foreach (Transform t in near) { if (t == null) continue; Vector3 d = to - t.position; d.y = 0f; float l = d.magnitude; if (l < Reach) t.position += along; if (l < 1.2f) continue; t.position += d / l * Mathf.Min(step * Mathf.Lerp(1f, 0.45f, l / Reach), l); }
		}
		static void Look()
		{
			near.Clear(); at = null; Working = 0; thing = null; foreach (OreBlock b in OreBlock.All) { if (b == null || b.Item != "DI_RaftMagnet" || !b.Placed || !b.Works) continue; if (thing != null && b.Index > Working) continue; Working = b.Index; at = b.transform; thing = OreWorld.Of(b.Index); } if (at == null || thing == null) { Working = 0; at = null; return; }
			ObjectSpawnerManager m = ComponentManager<ObjectSpawnerManager>.Value; if (m == null) return; Spawned(m.itemSpawner); Spawned(m.plankSpawner); if (brought.Count > 600) brought.Clear();
		}
		static void Spawned(ObjectSpawner s)
		{
			if (s == null || s.spawnedObjects == null) return; Vector3 p = at.position; foreach (PickupItem_Networked n in s.spawnedObjects)
			{
				if (n == null || !n.gameObject.activeInHierarchy) continue; Vector3 d = n.transform.position - p; d.y = 0f; if (d.sqrMagnitude > Reach * Reach) continue; WaterFloatSemih2 f = n.GetComponent<WaterFloatSemih2>(); if (f == null || !f.enabled) continue; near.Add(n.transform);
				if (Raft_Network.IsHost && d.sqrMagnitude < Counts * Counts && brought.Add(n.ObjectIndex)) OreWorld.Use(thing, 1f);
			}
		}
	}
}
