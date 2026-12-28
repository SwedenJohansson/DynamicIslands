using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>What the raft's animals do for the crew besides laying things down: the cat keeps gulls off the crops near it, the parrot calls before the shark
	/// bites, the dog barks at monsters and wild beasts that come near. A hungry one does nothing. (Rest beside a dog and a tortoise: PetWorld.Near.)</summary>
	public static class PetSkills
	{
		public const float CatKeeps = 8f, DogHears = 22f;
		/// <summary>Tests: how often each has done it.</summary>
		public static int GullsKept, Calls, Barks;

		static bool Works(PetBody b, string kind) { return b != null && b.Kind.Name == kind && !b.Hungry && !b.Dead && b.Grown && b.OnRaft; }

		/// <summary>Host: a fed cat near these crops? (a place is asked for by gulls that choose where to land, crops and nests alike)</summary>
		internal static bool CatNear(Vector3 place)
		{
			bool cat = false; foreach (PetBody b in PetBody.All) if (Works(b, "Cat") && (b.transform.position - place).sqrMagnitude < CatKeeps * CatKeeps) { cat = true; break; } if (!cat) return false;
			List<Cropplot> plots = null; try { plots = PlantManager.allCropplots; } catch { } if (plots == null) return false;
			foreach (Cropplot c in plots) if (c != null && c.ContainsCrops && (c.transform.position - place).sqrMagnitude < 2.6f * 2.6f) { GullsKept++; return true; } return false;
		}

		static float nextCall;
		/// <summary>Host: the shark has chosen a piece of the raft and swims at it.</summary>
		internal static void SharkComes(Vector3 shark)
		{
			if (Time.time < nextCall) return; PetBody p = PetBody.All.FirstOrDefault(b => Works(b, "Parrot")); if (p == null) return; nextCall = Time.time + 12f; Calls++; PetWorld.TellSound(p, "call"); PetWorld.TellAll(p.Called + " calls: the shark is coming for the raft!");
		}

		static float nextEar; static readonly Dictionary<PetBody, float> quiet = new Dictionary<PetBody, float>(); static readonly Dictionary<PetBody, int> rows = new Dictionary<PetBody, int>();
		/// <summary>Host, now and then: dogs and what comes near the raft.</summary>
		internal static void Tick()
		{
			if (Time.time < nextEar) return; nextEar = Time.time + 1f; if (!PetBody.All.Any(b => Works(b, "Dog"))) return;
			foreach (PetBody b in PetBody.All.Where(b => Works(b, "Dog")).ToList())
			{
				float t; if (quiet.TryGetValue(b, out t) && Time.time < t) continue; Vector3 at; if (!Danger(b.Middle, out at)) { rows.Remove(b); continue; }
				// (barks a few times, and then again only after a while when it is still there)
				int n; rows.TryGetValue(b, out n); rows[b] = ++n; quiet[b] = Time.time + (n % 4 == 0 ? 45f : UnityEngine.Random.Range(3f, 6f)); Barks++; b.Brain.Alarm(at); PetWorld.TellSound(b, "bark");
			}
		}

		/// <summary>The nearest monster that is awake, or wild beast that attacks, so near it.</summary>
		static bool Danger(Vector3 from, out Vector3 at)
		{
			float near = DogHears * DogHears; at = from; bool any = false; foreach (MonsterBody m in MonsterBody.All) { if (m == null || !m.Awake || m.Ai == null || m.Ai.networkEntity == null || m.Ai.networkEntity.IsDead) continue; float d = (m.transform.position - from).sqrMagnitude; if (d < near) { near = d; at = m.transform.position; any = true; } }
			foreach (AI_NetworkBehaviour a in Animals.All) { if (a == null || !Fierce(a.behaviourType) || a.networkEntity == null || a.networkEntity.IsDead || MonsterBody.Of(a) != null) continue; float d = (a.transform.position - from).sqrMagnitude; if (d < near) { near = d; at = a.transform.position; any = true; } }
			return any;
		}
		static bool Fierce(AI_NetworkBehaviourType t) { return t == AI_NetworkBehaviourType.Boar || t == AI_NetworkBehaviourType.Bear || t == AI_NetworkBehaviourType.PolarBear || t == AI_NetworkBehaviourType.Hyena || t == AI_NetworkBehaviourType.HyenaBoss || t == AI_NetworkBehaviourType.StoneBird || t == AI_NetworkBehaviourType.StoneBird_Caravan || t == AI_NetworkBehaviourType.Rat || t == AI_NetworkBehaviourType.Rat_Tangaroa; }
		internal static void Reset() { quiet.Clear(); rows.Clear(); nextCall = 0f; }
	}

	/// <summary>A gull keeps away from crops with a cat near them as it does from a player.</summary>
	[HarmonyPatch(typeof(Seagull), "PlayerIsWithinVicinity")]
	static class PetCatPatch { static void Postfix(Vector3 point, ref bool __result) { if (__result || PetBody.All.Count == 0) return; try { __result = PetSkills.CatNear(point); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] cat: " + e.Message); } } }

	[HarmonyPatch(typeof(AI_State_Attack_Block_Shark), "EnterState")]
	static class PetParrotPatch { static void Postfix(AI_State_Attack_Block_Shark __instance) { if (PetBody.All.Count == 0 || !Raft_Network.IsHost) return; try { AI_StateMachine_Shark s = __instance.GetComponentInParent<AI_StateMachine_Shark>(); if (s != null && s.biteRaftState != __instance) return; /* (the bait: not the raft) */ PetSkills.SharkComes(__instance.transform.position); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] parrot: " + e.Message); } } }
}
