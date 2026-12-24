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

		public static string SpecOf(string key)
		{
			string s;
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
	}
}
