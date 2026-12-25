using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;
using UnityEngine.AI;

namespace DynamicIslands
{
	/// <summary>
	/// CIMonsterTable (any world, host): everything the new monsters are balanced and built against, read out of the running
	/// game into Mods\DynamicIslands\recipes\monster_table.txt - every animal prefab's parts (health, states, sight, attacks,
	/// movement, NavMesh agent, colliders with layer and tag, renderers with shader and textures, loot), each game mode's
	/// multipliers, the players' weapons and arrows, the NavMesh agent kinds and every sound event.
	/// </summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIMonsterTable", docs: "Dev, world (host): Raft's own animals, weapons, game modes, NavMesh agents and sounds, written to recipes\\monster_table.txt")]
		public static void MonsterTableCommand() { StartTest(MonsterTableRoutine()); }

		static IEnumerator MonsterTableRoutine()
		{
			Network_Host_Entities entities = null;
			try { entities = ComponentManager<Network_Host_Entities>.Value; } catch { }
			Network_Player me = RAPI.GetLocalPlayer();
			if (entities == null || me == null) { Fail("monster table: needs a world"); yield break; }
			var sb = new StringBuilder();
			int animals = 0;
			foreach (AI_NetworkBehaviour prefab in entities.AINetworkBehaviourPrefabs)
			{
				if (prefab == null) continue;
				animals++;
				sb.AppendLine("##ANIMAL " + prefab.behaviourType + " (" + prefab.name + ") scale " + prefab.localScaleInterval.minValue + "-" + prefab.localScaleInterval.maxValue);
				foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true)) MtNode(sb, t, prefab.transform);
				yield return null;
			}
			sb.AppendLine("##MODES");
			var modes = typeof(GameModeValueManager).GetField("gameModeValues", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) as SO_GameModeValue[];
			foreach (SO_GameModeValue m in modes ?? new SO_GameModeValue[0])
			{
				if (m == null) continue;
				sb.AppendLine("mode " + m.gameMode + ": " + MtFields(m));
				foreach (FieldInfo f in m.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
				{
					object v = f.GetValue(m);
					if (v != null && f.FieldType.IsClass && !(v is UnityEngine.Object) && !(v is string)) sb.AppendLine("  " + f.Name + ": " + MtFields(v));
				}
			}
			sb.AppendLine("##WEAPONS");
			foreach (MonoBehaviour mb in me.GetComponentsInChildren<MonoBehaviour>(true))
				if (mb != null && (mb is MeleeWeapon || mb.GetType().Name.StartsWith("Throwable") || mb.GetType().Name.Contains("Machete") || mb.GetType().Name.Contains("Spear")))
					sb.AppendLine(MtPath(mb.transform, me.transform) + " <" + mb.GetType().Name + "> " + MtFields(mb));
			foreach (Arrow a in Resources.FindObjectsOfTypeAll<Arrow>()) sb.AppendLine("arrow " + a.name + " " + MtFields(a));
			sb.AppendLine("##PLAYER " + MtFields(me.PersonController));
			sb.AppendLine("player layer " + LayerMask.LayerToName(me.gameObject.layer) + " tag " + me.tag + " health " + me.Stats.stat_health.Max);
			sb.AppendLine("##NAVMESH");
			for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
			{
				NavMeshBuildSettings s = NavMesh.GetSettingsByIndex(i);
				sb.AppendLine("agent type " + s.agentTypeID + " '" + NavMesh.GetSettingsNameFromID(s.agentTypeID) + "' radius " + s.agentRadius + " height " + s.agentHeight + " climb " + s.agentClimb + " slope " + s.agentSlope);
			}
			sb.AppendLine("##LAYERS");
			for (int i = 0; i < 32; i++) if (LayerMask.LayerToName(i).Length > 0) sb.AppendLine(i + " " + LayerMask.LayerToName(i));
			foreach (FieldInfo f in typeof(LayerMasks).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
				if (f.FieldType == typeof(LayerMask)) sb.AppendLine(f.Name + " = " + ((LayerMask)f.GetValue(null)).value);
			sb.AppendLine("##PARTICLES");
			ParticleManager pm = UnityEngine.Object.FindObjectOfType<ParticleManager>();
			if (pm != null) sb.AppendLine(MtFields(pm));
			sb.AppendLine("##SHADERS");
			var shaders = new HashSet<Shader>();
			foreach (AI_NetworkBehaviour prefab in entities.AINetworkBehaviourPrefabs)
				if (prefab != null) foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) if (m != null) shaders.Add(m.shader);
			foreach (Shader s in shaders)
			{
				sb.AppendLine("shader " + s.name + " queue " + s.renderQueue);
				for (int i = 0; i < s.GetPropertyCount(); i++) sb.AppendLine("  " + s.GetPropertyName(i) + " " + s.GetPropertyType(i) + " '" + s.GetPropertyDescription(i) + "'");
			}
			sb.AppendLine("##SOUNDS");
			foreach (string ev in SoundLibrary.Events) sb.AppendLine((SoundLibrary.IsLooping(ev) ? "loop " : "once ") + ev);
			string path = Path.Combine(RecipeFolder, "monster_table.txt");
			File.WriteAllText(path, sb.ToString());
			Log((animals > 10 ? "PASS" : "FAIL") + ": monster table, " + animals + " animals, " + sb.Length + " characters in " + path);
		}

		static string MtPath(Transform t, Transform top)
		{
			var parts = new List<string>();
			for (; t != null && t != top; t = t.parent) parts.Insert(0, t.name);
			return string.Join("/", parts.ToArray());
		}

		static void MtNode(StringBuilder sb, Transform t, Transform top)
		{
			foreach (Component c in t.GetComponents<Component>())
			{
				if (c == null || c is Transform) continue;
				string head = "  " + MtPath(t, top) + (t.gameObject.activeSelf ? "" : " (off)") + " <" + c.GetType().Name + "> ";
				if (c is Collider)
				{
					var col = (Collider)c;
					sb.Append(head + "layer " + LayerMask.LayerToName(t.gameObject.layer) + " tag " + t.tag + (col.isTrigger ? " trigger" : "") + (col.enabled ? "" : " disabled"));
					if (c is BoxCollider) sb.Append(" box " + ((BoxCollider)c).center.ToString("F2") + " " + ((BoxCollider)c).size.ToString("F2"));
					if (c is SphereCollider) sb.Append(" sphere " + ((SphereCollider)c).center.ToString("F2") + " r " + ((SphereCollider)c).radius);
					if (c is CapsuleCollider) sb.Append(" capsule " + ((CapsuleCollider)c).center.ToString("F2") + " r " + ((CapsuleCollider)c).radius + " h " + ((CapsuleCollider)c).height + " dir " + ((CapsuleCollider)c).direction);
					sb.AppendLine();
				}
				else if (c is NavMeshAgent)
				{
					var a = (NavMeshAgent)c;
					sb.AppendLine(head + "type " + a.agentTypeID + " r " + a.radius + " h " + a.height + " speed " + a.speed + " acc " + a.acceleration + " turn " + a.angularSpeed + " offset " + a.baseOffset + " stop " + a.stoppingDistance);
				}
				else if (c is Rigidbody)
				{
					var r = (Rigidbody)c;
					sb.AppendLine(head + "mass " + r.mass + " kinematic " + r.isKinematic + " gravity " + r.useGravity + " drag " + r.drag + " constraints " + r.constraints);
				}
				else if (c is Renderer)
				{
					var r = (Renderer)c;
					sb.Append(head + "layer " + LayerMask.LayerToName(t.gameObject.layer) + " bounds " + r.bounds.size.ToString("F2") + " shadows " + r.shadowCastingMode);
					var smr = c as SkinnedMeshRenderer;
					if (smr != null && smr.sharedMesh != null) sb.Append(" mesh " + smr.sharedMesh.name + " verts " + smr.sharedMesh.vertexCount + " bones " + smr.bones.Length);
					foreach (Material m in r.sharedMaterials)
					{
						if (m == null) continue;
						sb.Append(" | mat " + m.name + " shader " + m.shader.name + " kw [" + string.Join(" ", m.shaderKeywords) + "]");
						for (int i = 0; i < m.shader.GetPropertyCount(); i++)
						{
							string n = m.shader.GetPropertyName(i);
							switch (m.shader.GetPropertyType(i))
							{
								case UnityEngine.Rendering.ShaderPropertyType.Texture:
									Texture x = m.GetTexture(n);
									if (x != null) sb.Append(" " + n + "=" + x.name + " " + x.width + "x" + x.height + (x is Texture2D ? " " + ((Texture2D)x).format : ""));
									break;
								case UnityEngine.Rendering.ShaderPropertyType.Color: sb.Append(" " + n + "=" + m.GetColor(n).ToString("F2")); break;
								case UnityEngine.Rendering.ShaderPropertyType.Vector: sb.Append(" " + n + "=" + m.GetVector(n).ToString("F2")); break;
								default: sb.Append(" " + n + "=" + m.GetFloat(n).ToString("0.###")); break;
							}
						}
					}
					sb.AppendLine();
				}
				else if (c is MonoBehaviour) sb.AppendLine(head + MtFields(c));
				else sb.AppendLine(head);
			}
		}

		static string MtFields(object o)
		{
			if (o == null) return "null";
			var list = new List<string>();
			for (Type t = o.GetType(); t != null && t != typeof(MonoBehaviour) && t != typeof(ScriptableObject) && t != typeof(object); t = t.BaseType)
				foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
				{
					object v;
					try { v = f.GetValue(o); } catch { continue; }
					if (v == null) continue;
					string s = MtValue(v, 0);
					if (s != null) list.Add(f.Name + "=" + s);
				}
			return string.Join(", ", list.ToArray());
		}

		static string MtValue(object v, int depth)
		{
			if (v == null) return "null";
			Type t = v.GetType();
			if (v is float) return ((float)v).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
			if (t.IsPrimitive || t.IsEnum) return v.ToString();
			if (v is string) return "'" + v + "'";
			if (v is Vector3) return ((Vector3)v).ToString("F2");
			if (v is LayerMask) return "mask " + ((LayerMask)v).value;
			if (v is FMODUnity.EventReference)
			{
				var er = (FMODUnity.EventReference)v;
				if (er.IsNull) return null;
				try
				{
					FMOD.Studio.EventDescription d; string path;
					if (FMODUnity.RuntimeManager.StudioSystem.getEventByID(er.Guid, out d) == FMOD.RESULT.OK && d.getPath(out path) == FMOD.RESULT.OK) return path;
				}
				catch { }
				return er.Guid.ToString();
			}
			var so = v as SO_ItemYield;
			if (so != null) return so.name + " {" + string.Join(" ", so.yieldAssets.Where(c => c != null && c.item != null).Select(c => c.item.UniqueName + "*" + c.amount).ToArray()) + "}";
			var uo = v as UnityEngine.Object;
			if (uo is ScriptableObject && depth == 0) return uo.name + " (" + MtFields(uo) + ")";
			if (v is UnityEngine.Object) return uo != null ? uo.name + ":" + t.Name : null;
			if (v is Interval_Float) return ((Interval_Float)v).minValue + ".." + ((Interval_Float)v).maxValue;
			var e = v as IEnumerable;
			if (e != null)
			{
				var items = new List<string>();
				foreach (object i in e) { if (items.Count >= 12) { items.Add("..."); break; } if (i != null) items.Add(depth < 2 ? MtValue(i, depth + 1) ?? "" : i.ToString()); }
				return items.Count > 0 ? "[" + string.Join("; ", items.ToArray()) + "]" : null;
			}
			if (depth < 2 && t.IsClass && t.Assembly == typeof(AI_State).Assembly) return "{" + MtFields(v) + "}";
			return null;
		}
	}
}
