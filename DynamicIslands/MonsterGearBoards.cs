using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The monsters' heads on Raft's trophy boards. A board has a list of what it takes and which model it shows for it
	/// (its ItemObjectEnabler); each head gets a row of its own on the board of its size. All the rest is Raft's: put up and
	/// taken down with its use key, told to the other players, saved with the board (by the item's index) and given back
	/// when the board is taken apart.
	/// </summary>
	public static class MonsterGearBoards
	{
		/// <summary>"board model/joint[-without] x,y,z rx,ry,rz scale;...": where the joint sits in the board's own space (metres; x along the
		/// wall, y up, z out of it), as MonsterGearParts.Mounts cuts a head.</summary>
		static readonly Dictionary<string, string> Places = new Dictionary<string, string>
		{
			{ "DI_HeadLion", "Large Lion/head 0,.03,.2 0,0,0 1.15;GearLionMane 0,.03,.2 0,0,0 1.15" }, { "DI_HeadFrosthorn", "Large Frosthorn/head 0,.05,.2 0,0,0 .95" },
			{ "DI_HeadCrocodile", "Large Crocodile/head 0,-.02,.26 0,0,0 1.1" }, { "DI_HeadSilverback", "Large Gorilla/head 0,-.06,.37 0,0,0 1.7" }, { "DI_HeadSerpent", "Large SeaSerpent/head-b1 0,.02,.3 0,0,0 .85" },
			{ "DI_HeadWarhorse", "Large Warhorse/neck2 0,-.1,.16 18,0,0 1.15" }, { "DI_HeadToad", "Medium GiantToad/head -.09,-.02,.235 0,0,0 .9" }, { "DI_HeadEel", "Large GulperEel/head-b1 0,.15,.29 0,0,0 1" },
			{ "DI_HeadSwordfish", "Medium Swordfish/body-s1 -.14,-.08,.2 -10,52,0 .62" }, { "DI_HeadSnapvine", "Large Snapvine/head 0,-.08,.275 0,0,0 .95" }, { "DI_HeadStone", "Large StoneGiant/head 0,-.2,.29 0,0,0 1.15" },
			{ "DI_HeadStraw", "Medium StrawMan/head -.09,-.3,.22 10,0,0 .8" },
		};
		/// <summary>Places tried out in the game (dev command CIGearBoard).</summary>
		internal static readonly Dictionary<string, string> Tried = new Dictionary<string, string>();
		internal static string PlaceOf(string head) { string s; return Tried.TryGetValue(head, out s) || Places.TryGetValue(head, out s) ? s : null; }
		/// <summary>The board that takes a head ("Small", "Medium", "Large"), or null.</summary>
		public static string BoardOf(string head) { string p = PlaceOf(head); return p != null ? p.Split(' ')[0] : null; }

		static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [monster gear] " + msg); }

		/// <summary>A board learns the heads of its size (once; again: only those it doesn't know).</summary>
		internal static void Learn(TrophyHolder holder)
		{
			Block block = holder.GetComponentInParent<Block>(); Item_Base board = block != null ? block.buildableItem : null;
			const string first = "Placeable_TrophyBoard_"; if (board == null || !board.UniqueName.StartsWith(first, StringComparison.Ordinal)) return;
			ItemObjectEnabler shows = Traverse.Create(holder).Field("itemObjectEnabler").GetValue<ItemObjectEnabler>(); if (shows == null) return;
			Traverse field = Traverse.Create(shows).Field("itemConnections"); ItemModelConnection[] has = field.GetValue<ItemModelConnection[]>() ?? new ItemModelConnection[0];
			string size = board.UniqueName.Substring(first.Length); List<ItemModelConnection> more = null;
			foreach (Upgrade head in MonsterGear.Items)
			{
				if (head.Item == null || BoardOf(head.Name) != size || has.Any(c => c != null && c.item != null && c.item.UniqueIndex == head.Item.UniqueIndex)) continue;
				ItemModelConnection like = has.FirstOrDefault(c => c != null && c.model != null); GameObject model = Make(head.Name, block.transform, like != null ? like.model : null);
				if (model == null) continue;
				if (more == null) more = has.ToList(); more.Add(new ItemModelConnection { item = head.Item, model = model });
			}
			// (the big sea monsters' heads hang on every board)
			foreach (Upgrade head in DeepGear.Items.Where(u => DeepHeads.Is(u.Name)))
			{
				if (head.Item == null || has.Any(c => c != null && c.item != null && c.item.UniqueIndex == head.Item.UniqueIndex)) continue;
				ItemModelConnection like = has.FirstOrDefault(c => c != null && c.model != null); GameObject model = Make(head.Name, block.transform, like != null ? like.model : null, DeepHeads.Place(head.Name, size, has, block.transform)); if (model == null) continue;
				if (more == null) more = has.ToList(); more.Add(new ItemModelConnection { item = head.Item, model = model });
			}
			if (more != null) field.SetValue(more.ToArray());
			// (and the new fish, where it takes those of Raft's they are like)
			NewFish.Shows(shows, holder.transform.forward);
		}

		/// <summary>How far out of the wall a board's plate still covers what is in it: a neck, a crest or the brim of a hat ends there, not behind the wall.</summary>
		const float Plate = 0.03f;
		static readonly Dictionary<string, Mesh> flats = new Dictionary<string, Mesh>();
		internal static Mesh Flat(Mesh mesh, Transform at, float back)
		{
			Matrix4x4 to = Matrix4x4.TRS(at.localPosition, at.localRotation, at.localScale), from = to.inverse; string key = mesh.name + " " + at.localPosition.ToString("F3") + at.localEulerAngles.ToString("F1") + at.localScale.ToString("F3"); Mesh had;
			if (flats.TryGetValue(key, out had) && had != null) return had;
			Vector3[] points = mesh.vertices; int n = 0; for (int i = 0; i < points.Length; i++) { Vector3 p = to.MultiplyPoint3x4(points[i]); if (p.z >= back) continue; p.z = back; points[i] = from.MultiplyPoint3x4(p); n++; }
			if (n == 0) return flats[key] = mesh;
			Mesh m = UnityEngine.Object.Instantiate(mesh); m.name = mesh.name + "_board"; m.hideFlags = HideFlags.DontUnloadUnusedAsset; m.vertices = points; m.RecalculateBounds(); return flats[key] = m;
		}

		static GameObject Make(string head, Transform board, GameObject like, string at0 = null)
		{
			var go = new GameObject(GearPart.PartName + "_" + head); go.transform.SetParent(like != null ? like.transform.parent : board, false);
			go.transform.position = board.position; go.transform.rotation = board.rotation; if (like != null) go.layer = like.layer; go.SetActive(false);
			Renderer skin = like != null ? like.GetComponentInChildren<Renderer>(true) : null; string place = at0 ?? PlaceOf(head); int n = 0;
			foreach (string part in place.Substring(place.IndexOf(' ') + 1).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] w = part.Trim().Split(' '); if (w.Length < 4) { Warn("the place of " + head + ": '" + part + "'"); continue; }
				float[] at = MonsterGearParts.Nums(w[1]), turn = MonsterGearParts.Nums(w[2]), size = MonsterGearParts.Nums(w[3]); string[] model = w[0].Split('/');
				GearPart p = GearPart.Hang(go.transform, null, model.Length > 1 ? model[1] : null, skin); n++;
				p.transform.localPosition = new Vector3(at[0], at[1], at[2]); p.transform.localRotation = Quaternion.Euler(turn[0], turn[1], turn[2]); p.transform.localScale = new Vector3(size[0], size.Length > 1 ? size[1] : size[0], size.Length > 2 ? size[2] : size[0]);
				p.Back = Plate; p.Model = model[0]; // (its place first: the mesh is made for it)
			}
			if (n > 0) return go;
			UnityEngine.Object.Destroy(go); return null;
		}

		internal static void Try(TrophyHolder holder)
		{
			try { Learn(holder); }
			catch (Exception e) { Warn("A trophy board: " + e.Message); }
		}
	}

	[HarmonyPatch(typeof(TrophyHolder), "OnEnable")]
	static class MonsterGearBoardPatch { static void Postfix(TrophyHolder __instance) { MonsterGearBoards.Try(__instance); } }

	/// <summary>(a board just built may not know yet which one it is: asked again when a player looks at it)</summary>
	[HarmonyPatch(typeof(TrophyHolder), "OnRayEnter")]
	static class MonsterGearBoardLookPatch { static void Prefix(TrophyHolder __instance) { MonsterGearBoards.Try(__instance); } }

	/// <summary>(a board of a loaded world gets its trophy at once: it knows ours by then in any case)</summary>
	[HarmonyPatch(typeof(TrophyHolder), "PlaceTrophy")]
	static class MonsterGearBoardPlacePatch { static void Prefix(TrophyHolder __instance) { MonsterGearBoards.Try(__instance); } }
}
