using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Tests: waiting for an island's cave hills, one way for all of them (2027-01-02: CIGroundIslands measured and photographed four islands
	/// with no hill at all - its wait ended in a pause of the hill's making).
	/// </summary>
	public static class HillWait
	{
		const float Hold = 3f;

		/// <summary>What is still to come over this island, null when all of it stands: every cave mountain done (its hill there, or it made
		/// none), its looks and the rock over its dens' mouths too.</summary>
		public static string Missing(GameObject root)
		{
			if (root == null) return "the island went";
			CaveMountain[] all = root.GetComponentsInChildren<CaveMountain>(true);
			if (all.Length == 0) return HasCaves(root) ? "no hill begun" : null;
			foreach (CaveMountain m in all)
			{
				if (m.Pending) return "the hill being made";
				if (!m.Finished) return "no hill made yet";
				Transform skin = m.transform.Find(CaveMountain.SkinName);
				MeshFilter mf = skin != null ? skin.GetComponent<MeshFilter>() : null;
				if (!m.MadeNone && (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0)) return "no hill there";
			}
			return CaveMouthCover.Left > 0 ? "the rock over " + CaveMouthCover.Left + " den's mouth(s)" : null;
		}

		static bool HasCaves(GameObject root)
		{
			return root.GetComponentsInChildren<Transform>(true).Any(t =>
			{
				int i = t.name.IndexOf("(Clone)", StringComparison.Ordinal);
				return CaveMountain.Wants((i < 0 ? t.name : t.name.Substring(0, i)).Trim());
			});
		}

		/// <summary>Waits till nothing is missing for 3 s on end (an island with no caves: at once). done gets null, or why it was never
		/// ready within most seconds: the test must fail then, not go on.</summary>
		public static IEnumerator For(Func<GameObject> root, float most, Action<string> done)
		{
			float from = Time.realtimeSinceStartup, since = from;
			GameObject g = root();
			if (g != null && g.GetComponentsInChildren<CaveMountain>(true).Length == 0 && !HasCaves(g)) { done(null); yield break; }
			while (true)
			{
				string missing = Missing(root());
				float now = Time.realtimeSinceStartup;
				if (missing != null) since = now;
				else if (now - since >= Hold) { done(null); yield break; }
				if (now - from > most) { done("NOT measured: " + (missing ?? "the hill kept being made anew") + " after " + most.ToString("0") + " s"); yield break; }
				yield return null;
			}
		}
	}
}
