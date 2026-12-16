using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DynamicIslands
{
	/// <summary>Dev measurement: what Raft's own islands give - the base for spreading resources over a storyline's
	/// islands in Raft's order (islands, not the raft, introduce most of them).</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIMeasureResources", docs: "Dev, main menu or editor: loads each of Raft's island scenes (switched off) and writes what it gives - pickups with their items, loot tables, animal spawners, trading posts, vending machines - into Mods\\DynamicIslands\\raft_resources.txt")]
		public static void MeasureResourcesCommand() { StartTest(MeasureResourcesRoutine()); }

		static IEnumerator MeasureResourcesRoutine()
		{
			var carriers = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
			var lines = new List<string> { "# What Raft's islands give (CIMeasureResources, raft=" + Application.version + "): island|kind|object|count|items" };
			int scenes = 0;
			foreach (string scene in PlaceableCatalog.LandmarkSceneNames().ToList())
			{
				yield return PlaceableCatalog.VisitScene(scene, s => ReadResources(s, scene, lines, carriers));
				scenes++;
			}
			foreach (KeyValuePair<string, SortedSet<string>> c in carriers) lines.Add("all|carrier|" + c.Key + "|" + c.Value.Count + "|" + string.Join(", ", c.Value.ToArray()));
			string path = Path.Combine(DynamicIslands.assetpath, "raft_resources.txt");
			File.WriteAllLines(path, lines.ToArray());
			Log("Wrote " + path + ": " + lines.Count + " lines");
			if (scenes > 0 && lines.Count > scenes) Log("PASS: resources of " + scenes + " islands measured"); else Fail("resources measured: too little found");
		}

		static IEnumerator ReadResources(Scene scene, string island, List<string> lines, SortedDictionary<string, SortedSet<string>> carriers)
		{
			var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
			Action<string> add = k => { int n; counts.TryGetValue(k, out n); counts[k] = n + 1; };
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (PickupItem p in root.GetComponentsInChildren<PickupItem>(true))
				{
					if (p == null) continue;
					var items = new SortedSet<string>(StringComparer.Ordinal);
					CollectItems(p.itemInstance, 4, items);
					foreach (MonoBehaviour m in p.GetComponents<MonoBehaviour>()) if (m != null) CollectItems(m, 5, items);
					add("pickup " + p.pickupItemType + "|" + p.name + "|" + string.Join(" ", items.ToArray()));
				}
				foreach (LandmarkEntitySpawner s in root.GetComponentsInChildren<LandmarkEntitySpawner>(true)) if (s != null) add("animal|" + s.entityType + "|");
				// every one of Raft's own scripts on the island, with the objects that carry it: its machines and story mechanics
				foreach (MonoBehaviour m in root.GetComponentsInChildren<MonoBehaviour>(true))
				{
					if (m == null || m is PickupItem || m.GetType().Assembly != typeof(PickupItem).Assembly) continue;
					string type = m.GetType().Name;
					add("script|" + type + "|");
					SortedSet<string> who;
					if (!carriers.TryGetValue(type, out who)) carriers[type] = who = new SortedSet<string>(StringComparer.Ordinal);
					if (who.Count < 6) who.Add(m.name.Replace("(Clone)", "").TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ', '(', ')'));
				}
				foreach (TradingPost s in root.GetComponentsInChildren<TradingPost>(true)) if (s != null) add("shop|TradingPost|");
				foreach (VendingMachine s in root.GetComponentsInChildren<VendingMachine>(true)) if (s != null) add("shop|VendingMachine|");
			}
			foreach (KeyValuePair<string, int> c in counts) lines.Add(island + "|" + c.Key + "|" + c.Value);
			yield break;
		}

		/// <summary>The items an object's fields lead to (yields, drop tables), a few levels deep, without following scene objects.</summary>
		static void CollectItems(object o, int depth, SortedSet<string> items)
		{
			if (o == null || depth < 0) return;
			var item = o as Item_Base;
			if (!ReferenceEquals(item, null)) { if (item != null) items.Add(item.UniqueName); return; }
			if (o is string || o.GetType().IsPrimitive || o.GetType().IsEnum) return;
			var list = o as IEnumerable;
			if (list != null && !(o is Transform)) { int n = 0; foreach (object e in list) { if (n++ > 60) break; CollectItems(e, depth - 1, items); } return; }
			foreach (FieldInfo f in o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				Type t = f.FieldType;
				if (t.IsPrimitive || t.IsEnum || t == typeof(string) || typeof(GameObject).IsAssignableFrom(t) || typeof(Delegate).IsAssignableFrom(t)) continue;
				if (t != typeof(UnityEngine.Object) && t.Namespace != null && (t.Namespace.StartsWith("UnityEngine") || t.Namespace.StartsWith("System") && !t.IsGenericType && !t.IsArray)) continue;
				if (typeof(Component).IsAssignableFrom(t) && !(t.Name.Contains("Yield") || t.Name.Contains("Drop") || t.Name.Contains("Loot"))) continue;
				object v;
				try { v = f.GetValue(o); } catch { continue; }
				CollectItems(v, depth - 1, items);
			}
		}
	}
}
