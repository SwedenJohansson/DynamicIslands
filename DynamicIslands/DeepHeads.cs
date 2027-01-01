using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The heads of the ten big sea monsters (DeepSpecs.Heads; items 29222-29231, in the order of DeepLoot's table): every one leaves its own, always. Each stands on a
	/// table, a shelf or the floor as the trophies do (Trophies.Like: the head on its stand), and hangs on all three of Raft's trophy boards (MonsterGearBoards: there
	/// only the head with its neck plate, the model's joint "head", smaller on a smaller board).
	/// </summary>
	public static class DeepHeads
	{
		public const int Index = 29222;
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

		internal static List<Upgrade> Defs()
		{
			var l = new List<Upgrade>();
			for (int i = 0; i < DeepSpecs.Heads.Length; i++) { TrophySpecs.Spec s = DeepSpecs.Heads[i]; Upgrade u = Trophies.Like(Index + i, s, s.Text + " Place it on a table, or hang it on a trophy board.", null); u.CostFactor = 0; u.OwnCost = ""; l.Add(u); }
			return l;
		}
		public static bool Is(string item) { return DeepSpecs.Heads.Any(s => s.Name == item); }

		/// <summary>Where the middle of its neck is on a board, as MonsterGearBoards.Places has it: the neck plate flat on the board. The sawfish hangs upright, its belly to the wall.</summary>
		internal static string Place(string head, string size, IEnumerable<ItemModelConnection> has, Transform board)
		{
			string tried = MonsterGearBoards.PlaceOf(head); if (tried != null && tried.StartsWith(size + " ", StringComparison.Ordinal)) return tried; // (dev: CIHeadBoardPlace)
			TrophySpecs.Spec s = DeepSpecs.Heads.First(x => x.Name == head); bool upright = head == "DI_DeepHeadSaw"; float x0 = 0f, y0 = 0f, k = 1f;
			if (size == "Medium") { x0 = -0.09f; y0 = -0.02f; k = 0.72f; } // (the middle of the medium board: MonsterGearBoards.Places)
			else if (size == "Small") { k = 0.5f; Vector3 mid; float big; if (Middle(has, board, out mid, out big)) { x0 = mid.x; y0 = mid.y; k = Mathf.Clamp(big / Mathf.Max(0.3f, s.Size.x, upright ? s.Size.y : 0f), 0.34f, 0.6f); } }
			float up = upright ? -0.38f * k : 0f, back = 0.03f + (upright ? 0.085f : 0.03f) * k;
			return string.Format(Inv, "{0} {1}/head {2:0.###},{3:0.###},{4:0.###} 0,0,0 {5:0.###}", size, s.Model, x0, y0 + up, back, k);
		}

		/// <summary>Where Raft's own trophies hang on this board, and how large they are along it.</summary>
		static bool Middle(IEnumerable<ItemModelConnection> has, Transform board, out Vector3 mid, out float big)
		{
			mid = Vector3.zero; big = 0f; int n = 0;
			foreach (ItemModelConnection c in has)
			{
				if (c == null || c.model == null || c.item == null || ExtraUpgrades.FindMade(c.item) != null) continue; bool any = false; var b = new Bounds();
				foreach (MeshFilter f in c.model.GetComponentsInChildren<MeshFilter>(true))
				{
					if (f.sharedMesh == null) continue; Bounds m = f.sharedMesh.bounds; Matrix4x4 to = board.worldToLocalMatrix * f.transform.localToWorldMatrix;
					for (int i = 0; i < 8; i++) { Vector3 p = to.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (!any) { any = true; b = new Bounds(p, Vector3.zero); } else b.Encapsulate(p); }
				}
				if (!any) continue; n++; mid += b.center; big += Mathf.Max(b.size.x, b.size.y);
			}
			if (n == 0) return false; mid /= n; big /= n; return true;
		}
	}
}
