using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The world options' own 3D parts: a rogue shark's harpoons, a golden barrel's bands, a private storage's padlock. The
	/// lists are OptionPartsSpecs', made and hung the way the upgrades' are (UpgradeParts): no colliders, the same on every
	/// computer, nothing sent. A model can have both an upgrade's parts and an option's.
	/// </summary>
	public static class OptionParts
	{
		public const string PartsName = "DI_OptionParts";

		/// <summary>Lists tried out in game instead of OptionPartsSpecs' (dev command CIOptionParts).</summary>
		internal static readonly Dictionary<string, string> Tried = new Dictionary<string, string>();

		/// <summary>A list by its name, or several as one ("A+B"); null when one isn't there.</summary>
		public static string SpecOf(string key)
		{
			string s;
			if (key != null && key.IndexOf('+') > 0)
			{
				var sb = new System.Text.StringBuilder();
				foreach (string k in key.Split('+')) { s = SpecOf(k); if (s == null) return null; sb.Append(s).Append("\nat 0,0,0\nturn 0,0,0\nbone -\non -\nmat steel\n"); }
				return sb.ToString();
			}
			return key != null && (Tried.TryGetValue(key, out s) || OptionPartsSpecs.All.TryGetValue(key, out s)) ? s : null;
		}

		/// <summary>Puts a list's parts on a model in place of those it has (key null: none). own = the colour of its "tint",
		/// "deep" and "glow" parts. Returns how many objects hold them.</summary>
		public static int Set(GameObject root, string key, Color own)
		{
			if (root == null) return 0;
			UpgradeParts.Remove(root, PartsName);
			return UpgradeParts.Put(root, SpecOf(key), key, own, PartsName);
		}

		public static int Set(GameObject root, string key) { return Set(root, key, Color.white); }

		/// <summary>As Set, for lists in the model's own measure: 1 = its height, 0 = its middle.</summary>
		public static int SetFitted(GameObject root, string key)
		{
			if (root == null) return 0;
			bool any = false;
			Bounds b = new Bounds();
			foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
			{
				if (f.sharedMesh == null || UpgradeParts.IsPart(f.GetComponent<Renderer>())) continue;
				Bounds m = f.sharedMesh.bounds;
				Matrix4x4 to = root.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
				for (int i = 0; i < 8; i++)
				{
					Vector3 p = to.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
					if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
				}
			}
			int n = Set(root, key);
			if (any && n > 0)
				foreach (Transform t in root.transform)
					if (t.name == PartsName) { t.localPosition = b.center; t.localScale = Vector3.one * b.size.y; }
			return n;
		}
	}
}
