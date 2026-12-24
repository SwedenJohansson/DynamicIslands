using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>How hard Raft's animals hit (12-24, a player's report: Star Fort's bear knocks you out with one slap): each
	/// hostile kind's health and damage fields as Raft makes it, then hits on a player with no armour, leather and studded
	/// leather, and what each game mode multiplies.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIBossHits", docs: "Dev, world (host, 'CI ...'): BOSSHIT lines - every hostile animal's health and damage fields as Raft makes it, the health a player loses to its hit x1/1.5/2/2.5/3 with no armour, leather, studded leather, and the game modes' multipliers")]
		public static void BossHitsCommand() { StartTest(BossHitsRoutine()); }

		static IEnumerator BossHitsRoutine()
		{
			Network_Player player = RAPI.GetLocalPlayer();
			Network_Host_Entities entities = null;
			try { entities = ComponentManager<Network_Host_Entities>.Value; } catch { }
			if (!CvInTestWorld("boss hits")) yield break;
			if (!Raft_Network.IsHost || entities == null || player == null) { Fail("boss hits: run as the host"); yield break; }
			yield return EnsureAlive();
			bool ok = true;
			SO_GameModeValue now = GameModeValueManager.GetCurrentGameModeValue();
			var modes = typeof(GameModeValueManager).GetField("gameModeValues", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) as SO_GameModeValue[];
			foreach (SO_GameModeValue m in modes ?? new SO_GameModeValue[0])
				if (m != null && m.playerSpecificVariables != null)
					Log("BOSSHIT mode " + m.gameMode + (m == now ? " (this world)" : "") + ": damage taken x" + m.playerSpecificVariables.damageTakenMultiplier + ", player's damage x" + m.playerSpecificVariables.outgoingDamageMultiplierPVE + "; " + BhFields(m.bearVariables));

			var types = new[] { AI_NetworkBehaviourType.MamaBear, AI_NetworkBehaviourType.Bear, AI_NetworkBehaviourType.PolarBear, AI_NetworkBehaviourType.Boar, AI_NetworkBehaviourType.HyenaBoss, AI_NetworkBehaviourType.Hyena,
				AI_NetworkBehaviourType.Shark, AI_NetworkBehaviourType.AnglerFish, AI_NetworkBehaviourType.Rat, AI_NetworkBehaviourType.StoneBird, AI_NetworkBehaviourType.Roach };
			var hit = new Dictionary<string, float>();
			foreach (AI_NetworkBehaviourType t in types)
			{
				AI_NetworkBehaviour ai = null;
				try { ai = entities.CreateAINetworkBehaviour(t, player.transform.position + new Vector3(90f, -12f, 0f), null); }
				catch (Exception e) { Log("BOSSHIT " + t + ": not made (" + e.Message + ")"); }
				if (ai == null) continue;
				yield return null; yield return null;
				var parts = new List<string>();
				foreach (MonoBehaviour mb in ai.GetComponentsInChildren<MonoBehaviour>(true))
				{
					if (mb == null || !(mb.GetType().Name.StartsWith("AI_State") || mb is DamageBox)) continue;
					string f = BhFields(mb);
					if (f.Length > 0) parts.Add(mb.GetType().Name + " [" + mb.gameObject.name + "] " + f);
				}
				float hp = ai.networkEntity != null && ai.networkEntity.stat_health != null ? ai.networkEntity.stat_health.Max : 0f;
				float dmg = PlayerLevels.DamageOf(ai.gameObject, t);
				hit[t.ToString()] = dmg;
				// the islands' limit: made four times as strong, one hit still leaves a full-health player standing
				CreatureSpawner.ScaleDamage(ai.gameObject, 4f, false);
				float most = 0f;
				foreach (AI_State_MeleeAttack a in ai.GetComponentsInChildren<AI_State_MeleeAttack>(true)) most = Mathf.Max(most, HarmonyLib.Traverse.Create(a).Field("attackDamage").GetValue<float>());
				if (t == AI_NetworkBehaviourType.StoneBird)
				{
					// (a Screecher's damage is in its stone: one made twice as strong drops a stone of its own, Raft's stays)
					AI_State_StoneBird_DropStone s = ai.GetComponentInChildren<AI_State_StoneBird_DropStone>(true);
					Func<float> stone = () => HarmonyLib.Traverse.Create(HarmonyLib.Traverse.Create(s).Field("stoneDropPrefab").GetValue<StoneDrop>()).Field("damage").GetValue<float>();
					object raftStone = HarmonyLib.Traverse.Create(s).Field("stoneDropPrefab").GetValue();
					float before = stone();
					CreatureSpawner.ApplyStats(ai, new Dictionary<string, string> { { ObjectProps.CreatureDamage, "2" } });
					float raftAfter = HarmonyLib.Traverse.Create(raftStone).Field("damage").GetValue<float>();
					Check(ref ok, before > 0f && Mathf.Abs(stone() - Mathf.Min(before * 2f, CreatureSpawner.HardestHit)) < 0.01f && raftAfter == before, "a Screecher twice as strong drops a stone of " + stone() + " (Raft's " + before + ", still " + raftAfter + ")");
				}
				Check(ref ok, most <= Mathf.Max(CreatureSpawner.HardestHit, dmg) + 0.01f, t + " made 4 times as strong: hits for " + most + " (at most " + CreatureSpawner.HardestHit + ")");
				Log("BOSSHIT " + t + ": health " + hp + ", hits for " + dmg + " | " + string.Join("; ", parts.Distinct().ToArray()));
				try { NetworkIDManager.SendIDBehaviourDead(ai.ObjectIndex, typeof(AI_NetworkBehaviour), true); } catch { UnityEngine.Object.Destroy(ai.gameObject); }
				yield return null;
			}

			List<ExtraUpgrades.Upgrade> ups = StuddedUps();
			foreach (string gear in new[] { "no armour", "leather", "studded leather" })
			{
				StuddedUnequipAll(player);
				yield return new WaitForSeconds(0.3f);
				if (gear != "no armour") foreach (ExtraUpgrades.Upgrade u in ups) player.Inventory.AddItemAndEquip(gear == "leather" ? u.Base.UniqueName : u.Name);
				yield return new WaitForSeconds(0.5f);
				foreach (string who in new[] { "MamaBear", "Bear", "HyenaBoss", "Boar" })
				{
					if (!hit.ContainsKey(who)) continue;
					var got = new List<string>();
					foreach (float x in new[] { 1f, 1.5f, 2f, 2.5f, 3f })
					{
						float[] lost = new float[1];
						yield return StuddedHit(player, hit[who] * x, lost);
						got.Add("x" + x + " " + lost[0].ToString("0.#"));
						yield return EnsureAlive();
					}
					Log("BOSSHIT " + who + " on " + gear + " (armour " + StuddedArmorValue(player) + ", health " + player.Stats.stat_health.Max.ToString("0") + "): " + string.Join(", ", got.ToArray()));
				}
			}
			StuddedUnequipAll(player);
			if (ok) Log("PASS: boss hits"); else Fail("boss hits: see the lines above");
		}

		/// <summary>An object's number fields with "damage", "cooldown" or "range" in their name.</summary>
		static string BhFields(object o)
		{
			if (o == null) return "";
			var list = new List<string>();
			bool damage = false;
			for (Type t = o.GetType(); t != null && t != typeof(MonoBehaviour) && t != typeof(object); t = t.BaseType)
				foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
				{
					string n = f.Name.ToLowerInvariant();
					if (f.FieldType != typeof(float) && f.FieldType != typeof(int)) continue;
					if (n.Contains("damage") || n.Contains("multiplier")) damage = true;
					else if (!n.Contains("cooldown") && !n.Contains("attackrange")) continue;
					list.Add(f.Name + "=" + Convert.ToSingle(f.GetValue(o)).ToString("0.##"));
				}
			return damage ? string.Join(",", list.ToArray()) : "";
		}
	}
}
