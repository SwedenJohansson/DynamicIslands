using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DynamicIslands.Editor;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// Dev tools for the world options' own 3D looks: CIModelGeometry writes the exact shape of Raft's animals, barrels,
	/// storages and foundations to files, to design the part lists outside Raft (as CIUpgradeGeometry does for the upgrades).
	/// </summary>
	public static partial class DevTests
	{
		static string MgName(string s) { return new string(s.Replace("(Clone)", "").Trim().Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '-').ToArray()); }

		static int MgWrite(string file, GameObject root, string dir, ref int bad)
		{
			try { File.WriteAllText(Path.Combine(dir, MgName(file) + ".txt"), UpDump(null, root, dir)); return 1; }
			catch (Exception e) { bad++; Log("  " + file + ": " + e); return 0; }
		}

		[ConsoleCommand(name: "CIModelGeometry", docs: "Dev, world: writes the shape of Raft's models with their textures to geo\\model_*.txt, to design the world options' own 3D parts outside Raft. CIModelGeometry [animals] [barrels] [storages] [foundations] [pieces] (none = all)")]
		public static void ModelGeometryCommand(string[] args) { StartTest(ModelGeometry(args)); }

		/// <summary>Pieces the generated trader raft, ghost rafts and ghost ship are built of.</summary>
		static readonly string[] MgPieces = { "Table_Floor", "BoatLandmark_Flag", "Placeable_Sail", "Block_Pillar_Wood", "Block_Foundation", "Block_Wall_Fence_Plank", "Block_Wall_Wood", "Block_Wall_Thatch", "Loot_ChestLarge", "Loot_Chest", "Loot_Barrel", "Placeable_Lantern_Basic" };

		static IEnumerator ModelGeometry(string[] args)
		{
			string dir = Path.Combine(DynamicIslands.assetpath, "geo");
			Directory.CreateDirectory(dir);
			var want = new HashSet<string>(args ?? new string[0], StringComparer.OrdinalIgnoreCase);
			Func<string, bool> on = k => want.Count == 0 || want.Contains(k);
			int files = 0, bad = 0;
			if (on("animals"))
				// (one of each kind: Raft's prefab when it is loaded, else one that lives)
				foreach (var kind in Resources.FindObjectsOfTypeAll<AI_NetworkBehaviour>().Where(a => a != null).GroupBy(a => a.GetType().Name + "_" + a.behaviourType).OrderBy(g => g.Key))
				{
					AI_NetworkBehaviour a = kind.OrderBy(x => x.gameObject.scene.IsValid() ? 1 : 0).First();
					files += MgWrite("model_animal_" + a.behaviourType + "_" + a.name, a.gameObject, dir, ref bad);
					AI_NetworkBehaviour live = kind.FirstOrDefault(x => x.gameObject.scene.IsValid() && x.gameObject.activeInHierarchy);
					// (the shark's body lives apart from it)
					foreach (Renderer r in WorldRandomizer.BodyOf(live ?? a))
					{
						if (r == null) continue;
						Transform top = r.transform;
						while (top.parent != null) top = top.parent;
						Vector3 size = r.bounds.size;
						Log("  " + a.behaviourType + " '" + a.name + "' body '" + r.name + "' under '" + top.name + "', scale " + r.transform.lossyScale.ToString("F3") + ", size " + size.ToString("F2") + ", material " + (r.sharedMaterial != null ? r.sharedMaterial.name + " / " + r.sharedMaterial.shader.name : "-"));
						if (!r.transform.IsChildOf((live ?? a).transform)) files += MgWrite("model_animalbody_" + a.behaviourType + "_" + r.name, r.transform.parent != null ? r.transform.parent.gameObject : r.gameObject, dir, ref bad);
					}
				}
			if (on("barrels"))
				foreach (var g in Resources.FindObjectsOfTypeAll<PickupItem_Networked>().Where(p => p != null && p.name.IndexOf("Barrel", StringComparison.OrdinalIgnoreCase) >= 0).GroupBy(p => MgName(p.name)))
				{
					PickupItem_Networked p = g.OrderBy(x => x.gameObject.scene.IsValid() ? 1 : 0).First();
					Log("  barrel '" + p.name + "' x" + g.Count() + (GoldenBarrels.IsBarrel(p) ? " (drifting)" : ""));
					files += MgWrite("model_" + g.Key, p.gameObject, dir, ref bad);
				}
			if (on("storages") || on("foundations"))
			{
				var done = new HashSet<string>();
				foreach (Item_Base i in ItemManager.GetAllItems().Where(x => x != null && x.settings_buildable != null && !ExtraUpgrades.All.Any(u => u.Item == x)))
				{
					Block[] prefabs = null;
					try { prefabs = i.settings_buildable.GetBlockPrefabs(); } catch { }
					foreach (Block b in (prefabs ?? new Block[0]).Where(x => x != null))
					{
						bool storage = b is Storage_Small, floor = i.UniqueName.IndexOf("Foundation", StringComparison.OrdinalIgnoreCase) >= 0;
						if (!(storage && on("storages")) && !(floor && on("foundations"))) continue;
						if (!done.Add(b.name)) continue;
						Log("  " + (storage ? "storage" : "foundation") + " " + i.UniqueName + " '" + b.name + "'");
						files += MgWrite("model_" + (storage ? "storage_" : "floor_") + b.name, b.gameObject, dir, ref bad);
					}
				}
			}
			if (on("pieces"))
			{
				yield return PlaceableCatalog.EnsureBuilt();
				foreach (string n in MgPieces)
				{
					GameObject g = PlaceableCatalog.Get(n);
					if (g == null) { Log("  piece " + n + " isn't loaded"); continue; }
					files += MgWrite("model_piece_" + n, g, dir, ref bad);
				}
			}
			if (bad == 0 && files > 0) Log("PASS: model geometry (" + files + " files in " + dir + ")"); else Fail("model geometry: " + bad + " failed, " + files + " files");
		}
	}
}
