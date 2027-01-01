using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>The ten decorations of the big sea monsters (DeepSpecs; 29210-29219). Six stand on a floor or a table (built as the trophies are, Trophies.Like),
	/// four hang on a wall: a copy of Raft's own wall trophy with our model. Placed, turned, picked up, saved and sent to the others by Raft as any of its blocks.</summary>
	public static class DeepDecor
	{
		public const int Index = 29210; public const string WallBase = "Placeable_RhinoSharkTrophy";

		internal static List<Upgrade> Defs()
		{
			var l = new List<Upgrade>();
			for (int i = 0; i < DeepSpecs.All.Length; i++)
			{
				TrophySpecs.Spec s = DeepSpecs.All[i]; bool wall = DeepSpecs.OnWall(s.Name); Upgrade u = Trophies.Like(Index + i, s, s.Text + (wall ? " Hang it on a wall." : " Place it on the raft."), null);
				u.CostFactor = 0; u.OwnCost = ""; if (wall) { u.BaseName = WallBase; u.PrefabSetup = go => Hang(go, s); Action<Item_Base> paint = u.Finish; u.Finish = item => { if (paint != null) paint(item); OnlyWalls(item); }; } l.Add(u);
			}
			return l;
		}

		/// <summary>Raft's wall trophy has a shape for the floor, one for the wall and one for the ceiling: only the wall's stays.</summary>
		static void OnlyWalls(Item_Base item)
		{
			if (item.settings_buildable == null) return; Block[] all = item.settings_buildable.GetBlockPrefabs(), walls = all.Where(b => b != null && b.dpsType == DPS.Wall).ToArray(); if (walls.Length == 0) { Debug.LogWarning("[CUSTOM ISLANDS] " + item.UniqueName + ": Raft's trophy has no shape for a wall"); return; }
			Traverse.Create(item.settings_buildable).Field("blockPrefabs").SetValue(walls); foreach (Block b in all) if (b != null && !walls.Contains(b)) UnityEngine.Object.Destroy(b.gameObject);
		}

		/// <summary>Raft's shark off the block, its boxes round what hangs there now (x along the wall, y up, z out of it).</summary>
		static void Hang(GameObject go, TrophySpecs.Spec s)
		{
			int layer = go.layer; Renderer was = go.GetComponentsInChildren<Renderer>(true).FirstOrDefault(); if (was != null) layer = was.gameObject.layer;
			foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(g); foreach (Animator a in go.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);
			foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) { MeshFilter f = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (f != null) UnityEngine.Object.DestroyImmediate(f); }
			AdvancedCollision hold = go.GetComponentInChildren<AdvancedCollision>(true); BoxCollider first = hold != null ? hold.GetComponent<BoxCollider>() : null; Block block = go.GetComponent<Block>();
			// (a little clear of the wall, or it could never be put up: red everywhere)
			const float Clear = 0.03f; Vector3 middle = s.Middle, size = s.Size; float front = middle.z + size.z / 2f; middle.z = (front + Clear) / 2f; size.z = Mathf.Max(0.03f, front - Clear);
			foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger && !(c is BoxCollider)) UnityEngine.Object.DestroyImmediate(c);
			BoxCollider[] boxes = go.GetComponentsInChildren<BoxCollider>(true).Where(c => c == first || !c.isTrigger).ToArray(); BoxCollider main = boxes.FirstOrDefault(c => c != first);
			foreach (BoxCollider c in boxes)
			{
				bool whole = c == first || c == main; c.transform.rotation = go.transform.rotation; c.transform.position = go.transform.TransformPoint(middle); Vector3 k = c.transform.lossyScale, of = whole ? size : Vector3.one * 0.05f; c.center = Vector3.zero; c.size = new Vector3(of.x / Mathf.Max(0.001f, Mathf.Abs(k.x)), of.y / Mathf.Max(0.001f, Mathf.Abs(k.y)), of.z / Mathf.Max(0.001f, Mathf.Abs(k.z)));
			}
			if (block != null && block.onoffColliders != null) block.onoffColliders = block.onoffColliders.Where(c => c != null).ToArray(); if (first == null) Debug.LogWarning("[CUSTOM ISLANDS] " + s.Display + ": Raft's wall trophy has no box to hold it by");
			TrophyModel m = go.AddComponent<TrophyModel>(); m.Trophy = s.Name; m.Layer = layer;
		}
	}
}
