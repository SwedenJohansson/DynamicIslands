using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>One of the mod's own small models (monsters/*.mon) hung on something of Raft's: a player's bone, a hand, a grill. Its mesh comes when it is loaded.</summary>
	public sealed class GearPart : MonoBehaviour
	{
		public const string PartName = "DI_GearPart";
		/// <summary>The model; Cut: only what hangs on this joint and those under it (a monster's head).</summary>
		public string Model, Cut;
		/// <summary>Set: made as large as this box (in its parent's space) and put in its middle.</summary>
		public Bounds? Fit;
		/// <summary>Set (a trophy board): what reaches further back than this, in its parent's space, ends flat there.</summary>
		public float? Back;
		MeshFilter filter; MeshRenderer skin; MonsterLooks.Look look;
		public bool Shown { get { return filter != null && filter.sharedMesh != null; } }

		public static GearPart Hang(Transform on, string model, string cut, Renderer like, Bounds? fit = null)
		{
			var go = new GameObject(PartName) { layer = like != null ? like.gameObject.layer : on.gameObject.layer };
			go.transform.SetParent(on, false);
			var p = go.AddComponent<GearPart>(); p.Model = model; p.Cut = cut; p.Fit = fit; // (before its first Update: a model that is ready is put on at once)
			p.filter = go.AddComponent<MeshFilter>(); p.skin = go.AddComponent<MeshRenderer>();
			if (like != null) { p.skin.shadowCastingMode = like.shadowCastingMode; p.skin.receiveShadows = like.receiveShadows; }
			p.Update(); ViewLayer.Follow(go, like != null ? like.transform : on);
			return p;
		}

		void Update()
		{
			// (a copy Unity made of one, as an arrow that is shot: its own parts, and the model if it had not come yet when the first was made)
			if (filter == null) { filter = GetComponent<MeshFilter>(); skin = GetComponent<MeshRenderer>(); if (filter == null || skin == null) return; }
			if (Shown || string.IsNullOrEmpty(Model)) return;
			if (look == null || (look.Ready && look.Mesh == null)) look = MonsterLooks.Want(Model, true);
			if (look.Failed || !look.Ready || look.Mesh == null) return;
			filter.sharedMesh = string.IsNullOrEmpty(Cut) ? look.Mesh : MonsterGearParts.CutOf(look, Cut); skin.sharedMaterial = look.Material;
			if (Back.HasValue && filter.sharedMesh != null) filter.sharedMesh = MonsterGearBoards.Flat(filter.sharedMesh, transform, Back.Value);
			if (!Fit.HasValue || filter.sharedMesh == null) return;
			Bounds b = Fit.Value, m = filter.sharedMesh.bounds; float s = Mathf.Max(b.size.x, b.size.y, b.size.z) / Mathf.Max(0.01f, Mathf.Max(m.size.x, m.size.y, m.size.z));
			// (longest side along longest side, lying as the thing it stands for)
			Quaternion turn = b.size.y > Mathf.Max(b.size.x, b.size.z) * 1.2f ? Quaternion.Euler(0f, 0f, 90f) : b.size.z > b.size.x ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
			transform.localRotation = turn; transform.localScale = Vector3.one * s; transform.localPosition = b.center - turn * (m.center * s);
		}
	}

	/// <summary>Where the monster gear's own models sit (Mounts), and what puts them there.</summary>
	public static class MonsterGearParts
	{
		/// <summary>Worn: "bone model x,y,z rx,ry,rz scale[,sy,sz]" in the player model's rest pose, metres from the ground between its feet: x its right hand, y up, z where it looks; "model/joint": only that joint's part of a monster ("head-b1": without b1's).
		/// Bone "chest": the one that carries the ribs, found by where it is. Held: bone "-" is the hand model itself.</summary>
		static readonly Dictionary<string, string> Mounts = new Dictionary<string, string>
		{
			{ "DI_ShellHelmet", "DEF-head ItemShellPlate 0,1.660,-.002 -10,0,0 .240,.50,.305" },
			{ "DI_ShellArmor", "DEF-upper_arm_01_R ItemShellPlate .225,1.415,-.04 0,180,48 .20,.24,.20;DEF-upper_arm_01_L ItemShellPlate -.225,1.415,-.04 0,180,-48 .20,.24,.20;" +
				"DEF-forearm_01_R ItemShellPlate .345,1.21,-.085 60,140,20 .11,.12,.15;DEF-forearm_01_L ItemShellPlate -.345,1.21,-.085 60,-140,-20 .11,.12,.15" },
			{ "DI_ShellGreaves", "DEF-shin_01_R ItemShellPlate .175,.315,-.005 -84,180,0 .135,.17,.29;DEF-shin_01_L ItemShellPlate -.175,.315,-.005 -84,180,0 .135,.17,.29" },
			{ "DI_RunnerBoots", "" }, { "DI_SpringBoots", "DEF-shin_01_R ItemSpringSinew .2,.17,-.03 0,180,0 .24;DEF-shin_01_L ItemSpringSinew -.2,.17,-.03 0,180,0 .24" },
			{ "DI_SerpentSuit", "DEF-upper_arm_01_R ItemSerpentScale .235,1.41,-.04 -50,90,0 .22;DEF-upper_arm_01_L ItemSerpentScale -.235,1.41,-.04 -50,-90,0 .22" },
			{ "DI_EelLamp", "DEF-head ItemGlowOrgan 0,1.81,.055 -70,180,0 .19" },
			{ "DI_HeadLion", "DEF-head Lion/head 0,1.615,-.075 0,0,0 .66,.68,.72;DEF-head GearLionMane 0,1.615,-.075 0,0,0 .66,.68,.72" }, { "DI_HeadFrosthorn", "DEF-head Frosthorn/head 0,1.615,-.065 0,0,0 .64,.72,.72" }, { "DI_HeadCrocodile", "DEF-head Crocodile/head 0,1.625,-.03 0,0,0 .76,1,.66" },
			{ "DI_HeadSilverback", "DEF-head Gorilla/head 0,1.575,-.02 0,0,0 .86,.96,.92" }, { "DI_HeadSerpent", "DEF-head SeaSerpent/head-b1 0,1.6,.01 0,0,0 .59,.70,.50" },
			{ "DI_HeadWarhorse", "DEF-head Warhorse/head 0,1.64,-.06 0,0,0 1.2,1.05,1.1" }, { "DI_HeadToad", "DEF-head GiantToad/head 0,1.66,-.13 0,0,0 .6,.7,.68" }, { "DI_HeadEel", "DEF-head GulperEel/head-b1 0,1.77,-.08 0,0,0 .8,.68,.66" },
			{ "DI_HeadSwordfish", "DEF-head Swordfish/body-s1 0,1.66,-.2 0,0,0 1.05,.85,.62" }, { "DI_HeadSnapvine", "DEF-head Snapvine/head 0,1.64,-.15 0,0,0 .54" }, { "DI_HeadStone", "DEF-head StoneGiant/head 0,1.62,-.05 0,0,0 .62,.55,.6" }, { "DI_HeadStraw", "DEF-head StrawMan/head 0,1.57,.0 0,0,0 1.12,1.05,1.12" },
			{ "DI_GhostCloak", "chest GearGhostCloak 0,0,0 0,0,0 1" },
			// (rare ores)
			{ "DI_SkinningKnife", "- OreKnife 0,0,0 0,0,0 1" }, { "DI_Harpoon", "- OreHarpoon 0,0,0 0,0,0 1" }, { "DI_SeaTrident", "- OreTrident 0,0,0 0,0,0 1" },
			{ "DI_PearlNecklace", "chest OreNecklace 0,0,0 0,0,0 1" }, { "DI_ClearGoggles", "DEF-head OreGoggles 0,0,0 0,0,0 1" }, { "DI_DiversBracelet", "DEF-forearm_01_L OreBracelet -.468,1.123,-.028 -58.1,-79.4,180 1.08" },
		};
		/// <summary>Places tried out in the game (dev command CIGearMount).</summary>
		internal static readonly Dictionary<string, string> Tried = new Dictionary<string, string>();
		public static string MountsOf(string name) { string s; return Tried.TryGetValue(name, out s) || Mounts.TryGetValue(name, out s) ? s : null; }

		static IEnumerable<string> ModelsOf(Upgrade u) { return (MountsOf(u.Name) ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(m => m.Trim().Split(' ')).Where(w => w.Length > 1).Select(w => w[1].Split('/')[0]).Distinct(); }
		/// <summary>Whether a piece's models are loaded.</summary>
		internal static bool Here(Upgrade u) { return ModelsOf(u).All(MonsterLooks.Loaded); }
		/// <summary>Asks for the models of what the player carries, so they are there when it is put on (a whole monster takes seconds).</summary>
		internal static void Fetch()
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null || me.Inventory == null) return;
			foreach (Upgrade u in MonsterGear.Items.Concat(RareOres.Items)) if (u.Worn != null && u.Item != null && me.Inventory.GetItemCount(u.Item) > 0) foreach (string m in ModelsOf(u)) MonsterLooks.Want(m);
			UpgradeSculpts.Fetch(me);
		}

		static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [monster gear] " + msg); }
		internal static float[] Nums(string s) { return s.Split(',').Select(n => float.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); }

		/// <summary>Raft's player lies in its meshes with z up and -y to the front.</summary>
		static readonly Matrix4x4 Rest = Matrix4x4.Rotate(Quaternion.LookRotation(Vector3.down, Vector3.forward));

		/// <summary>Those bones in that rest pose (bind poses of Raft's leather chest, rows 0-2). The six characters share one skeleton, but not every clothes mesh lies like this one:
		/// the Scientist's leather helmet has its middle on the ground, flippers and air tanks lie turned or eight times as large. So no other mesh is asked for these.</summary>
		static readonly Dictionary<string, string> Skeleton = new Dictionary<string, string>
		{
			{ "DEF-head", "0,0.02533,-0.99968,1.53691,1,0,0,0,0,-0.99968,-0.02533,0.05403" },
			{ "DEF-upper_arm_01_R", "-0.76171,-0.06803,0.64434,-0.75045,-0.6421,-0.05374,-0.76474,1.13825,0.08665,-0.99623,-0.00275,0.03317" },
			{ "DEF-upper_arm_01_L", "0.76171,-0.06803,0.64434,-0.75045,-0.6421,0.05374,0.76474,-1.13825,-0.08665,-0.99623,-0.00275,0.03317" },
			{ "DEF-forearm_01_R", "-0.83412,0.15561,0.52918,-0.39282,-0.5346,0.00818,-0.84507,1.19899,-0.13583,-0.98778,0.07636,0.00601" },
			{ "DEF-forearm_01_L", "0.83412,0.15561,0.52918,-0.39282,-0.5346,-0.00818,0.84507,-1.19899,0.13583,-0.98778,0.07636,0.00601" },
			{ "DEF-shin_01_R", "-0.14357,-0.07868,0.98651,-0.48659,0.9872,0.05851,0.14834,-0.24176,-0.0694,0.99518,0.06927,-0.04605" },
			{ "DEF-shin_01_L", "0.14357,-0.07868,0.98651,-0.48659,0.9872,-0.05851,-0.14834,0.24176,0.0694,0.99518,0.06927,-0.04605" },
		};
		static readonly Dictionary<string, Matrix4x4> binds = new Dictionary<string, Matrix4x4>();
		static bool BindOf(string bone, out Matrix4x4 m)
		{
			if (binds.TryGetValue(bone, out m)) return true; string s; if (!Skeleton.TryGetValue(bone, out s)) return false;
			float[] f = Nums(s); m = Matrix4x4.identity; for (int i = 0; i < 12; i++) m[i / 4, i % 4] = f[i]; binds[bone] = m; return true;
		}

		static readonly Dictionary<int, List<Renderer>> hidden = new Dictionary<int, List<Renderer>>();
		/// <summary>What hangs for a model: mostly on the player's own bones, not under the model itself.</summary>
		static readonly Dictionary<int, List<GearPart>> hung = new Dictionary<int, List<GearPart>>();

		/// <summary>Hangs a piece's models on a model of Raft's (on), or takes every one off it. eyes, others: whose model of Raft's it is (ViewLayer).</summary>
		public static int Dress(GameObject root, Upgrade u, bool on, bool eyes = true, bool others = true)
		{
			int id = root.GetInstanceID(); List<GearPart> old; if (!hung.TryGetValue(id, out old)) old = new List<GearPart>(); hung.Remove(id);
			foreach (GearPart p in root.GetComponentsInChildren<GearPart>(true).Concat(old).Distinct().ToList()) if (p != null) { p.transform.SetParent(null, false); UnityEngine.Object.Destroy(p.gameObject); }
			List<Renderer> hid;
			if (hidden.TryGetValue(root.GetInstanceID(), out hid)) { foreach (Renderer r in hid) if (r != null) r.enabled = true; hidden.Remove(root.GetInstanceID()); }
			if (!on || u == null) return 0;
			Renderer[] own = root.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer) && !UpgradeParts.IsPart(r) && r.enabled).ToArray();
			SkinnedMeshRenderer[] skins = own.OfType<SkinnedMeshRenderer>().Where(s => s.sharedMesh != null).ToArray(); int n = 0;
			string mounts = MountsOf(u.Name); var now = new List<GearPart>();
			foreach (string m in (mounts ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] w = m.Trim().Split(' '); if (w.Length < 5) { Warn(u.Name + ": '" + m + "'"); continue; }
				float[] at = Nums(w[2]), turn = Nums(w[3]), size = Nums(w[4]); string[] model = w[1].Split('/');
				Matrix4x4 place = Matrix4x4.TRS(new Vector3(at[0], at[1], at[2]), Quaternion.Euler(turn[0], turn[1], turn[2]), new Vector3(size[0], size.Length > 1 ? size[1] : size[0], size.Length > 2 ? size[2] : size[0]));
				Transform bone = root.transform; Renderer like = own.FirstOrDefault();
				if (w[0] == "chest") w[0] = Chest(skins) ?? w[0];
				if (w[0] != "-")
				{
					int i = -1; SkinnedMeshRenderer s = skins.FirstOrDefault(x => (i = Array.FindIndex(x.bones, b => b != null && b.name == w[0])) >= 0);
					if (s == null) { bone = BoneNear(root, w[0]); if (bone == null) { Warn(u.Name + ": no bone " + w[0] + " in " + root.name); continue; } }
					else { bone = s.bones[i]; like = s; }
					Matrix4x4 bind; if (!BindOf(w[0], out bind)) bind = s != null ? s.sharedMesh.bindposes[i] : RestOf(bone); place = bind * Rest * place;
				}
				GearPart p = GearPart.Hang(bone, model[0], model.Length > 1 ? model[1] : null, like);
				p.transform.localPosition = place.GetColumn(3); p.transform.localRotation = Quaternion.LookRotation(place.GetColumn(2), place.GetColumn(1)); p.transform.localScale = place.lossyScale; now.Add(p); n++; if (w[0] != "-") ViewLayer.Worn(p.gameObject, bone.GetComponentInParent<Network_Player>(true), w[0], root, eyes, others);
			}
			if (n > 0) hung[id] = now;
			if (u.HideBase) { hid = own.ToList(); foreach (Renderer r in hid) r.enabled = false; hidden[root.GetInstanceID()] = hid; }
			return n;
		}

		/// <summary>A player's head bone, what turns a place in the rest pose (metres from the ground between its feet) into the bone's own space, and what is drawn on it.</summary>
		internal static bool Head(Network_Player p, out Transform bone, out Matrix4x4 rest, out Renderer like)
		{
			bone = null; like = null; Matrix4x4 bind; BindOf("DEF-head", out bind); rest = bind * Rest;
			foreach (SkinnedMeshRenderer s in p.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (!s.enabled || s.sharedMesh == null) continue; Transform b = s.bones.FirstOrDefault(x => x != null && x.name == "DEF-head"); if (b != null) { bone = b; like = s; return true; } }
			bone = BoneNear(p.gameObject, "DEF-head"); return bone != null;
		}

		/// <summary>The bone of the player's back that begins highest under the arms (in the rest pose, on the middle line, below 1.38 m).</summary>
		static string Chest(SkinnedMeshRenderer[] skins)
		{
			string best = null; float high = 0.9f;
			foreach (SkinnedMeshRenderer s in skins) for (int i = 0; i < s.bones.Length && i < s.sharedMesh.bindposes.Length; i++)
			{
				if (s.bones[i] == null || Sided(s.bones[i].name)) continue; Vector3 at = Rest.inverse.MultiplyPoint3x4(s.sharedMesh.bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero));
				if (Mathf.Abs(at.x) < 0.03f && at.y > high && at.y < 1.38f) { high = at.y; best = s.bones[i].name; }
			}
			if (best != ChestBone) { ChestBone = best; Debug.Log("[CUSTOM ISLANDS] [monster gear] the player's chest bone: " + best + " at " + high.ToString("0.00")); }
			return best;
		}
		/// <summary>A bone of one side only: a collar bone begins on the middle line too, but goes with its arm.</summary>
		static bool Sided(string bone) { return bone.EndsWith("_L") || bone.EndsWith("_R") || bone.EndsWith(".L") || bone.EndsWith(".R") || bone.Contains("_L.") || bone.Contains("_R."); }
		/// <summary>Tests: which bone that was.</summary>
		internal static string ChestBone;

		/// <summary>A hat is a plain model under the head bone, without bones of its own: the player's body knows them.</summary>
		static Transform BoneNear(GameObject root, string name)
		{
			for (Transform t = root.transform; t != null; t = t.parent) if (t.name == name) return t;
			Network_Player p = root.GetComponentInParent<Network_Player>();
			return p != null ? p.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name) : null;
		}
		static Matrix4x4 RestOf(Transform bone)
		{
			Network_Player p = bone.GetComponentInParent<Network_Player>();
			if (p != null)
				foreach (SkinnedMeshRenderer s in p.GetComponentsInChildren<SkinnedMeshRenderer>(true))
				{
					if (s.sharedMesh == null) continue;
					int i = Array.IndexOf(s.bones, bone);
					if (i >= 0 && i < s.sharedMesh.bindposes.Length) return s.sharedMesh.bindposes[i];
				}
			return Matrix4x4.identity;
		}

		static readonly Dictionary<string, Mesh> cuts = new Dictionary<string, Mesh>();
		/// <summary>The part of a monster on a joint and those under it, the joint in the middle.</summary>
		internal static Mesh CutOf(MonsterLooks.Look look, string joint)
		{
			Mesh had; string key = look.Name + "/" + joint;
			if (cuts.TryGetValue(key, out had) && had != null) return had;
			MonsterShape s = look.Shape; string[] cut = joint.Split('-'); int j = Array.IndexOf(s.Joints, cut[0]), not = cut.Length > 1 ? Array.IndexOf(s.Joints, cut[1]) : -1;
			if (j < 0) { Warn(look.Name + " has no joint " + joint); return null; }
			var under = new bool[s.Joints.Length];
			for (int i = 0; i < under.Length; i++) { int p = i; for (int n = 0; p >= 0 && p != not && n < 64 && !under[i]; n++) { if (p == j) under[i] = true; p = s.Parents[p]; } }
			var no = new Dictionary<int, int>(); var use = new List<int>(); var tris = new List<int>();
			Func<int, bool> on = v => { float w = 0f; for (int k = 0; k < 4; k++) if (under[s.Bones[4 * v + k]]) w += s.Weights[4 * v + k]; return w >= 0.5f; };
			HashSet<int> specks = Specks(s, on);
			for (int t = 0; t < s.Triangles.Length; t += 3)
			{
				if (!on(s.Triangles[t]) || !on(s.Triangles[t + 1]) || !on(s.Triangles[t + 2]) || specks.Contains(t)) continue;
				for (int k = 0; k < 3; k++) { int v = s.Triangles[t + k], n; if (!no.TryGetValue(v, out n)) { no[v] = n = use.Count; use.Add(v); } tris.Add(n); }
			}
			var mesh = new Mesh { name = "CI_" + key, hideFlags = HideFlags.DontUnloadUnusedAsset }; Vector3 at = s.Binds[j];
			List<Vector3> points = use.Select(v => s.Points[v] - at).ToList(), normals = use.Select(v => s.Normals[v]).ToList();
			List<Vector4> tangents = use.Select(v => new Vector4(s.Tangents[4 * v], s.Tangents[4 * v + 1], s.Tangents[4 * v + 2], s.Tangents[4 * v + 3])).ToList(); List<Vector2> uv = use.Select(v => new Vector2(s.Uv[2 * v], s.Uv[2 * v + 1])).ToList();
			Close(s, on, no, points, normals, tangents, uv, tris);
			mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetTangents(tangents); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
			mesh.RecalculateBounds(); cuts[key] = mesh; return mesh;
		}

		/// <summary>The triangles of specks: pieces of four or fewer that hang together with nothing else (two of them float over the straw man's hat).</summary>
		static HashSet<int> Specks(MonsterShape s, Func<int, bool> on)
		{
			var place = new Dictionary<Vector3Int, int>(); Func<int, int> spot = v => { Vector3 p = s.Points[v] * 5000f; var k = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z)); int n; if (!place.TryGetValue(k, out n)) place[k] = n = place.Count; return n; };
			var of = new Dictionary<int, int>(); Func<int, int> top = x => { while (of[x] != x) x = of[x] = of[of[x]]; return x; }; var kept = new List<int>();
			for (int t = 0; t < s.Triangles.Length; t += 3)
			{
				if (!on(s.Triangles[t]) || !on(s.Triangles[t + 1]) || !on(s.Triangles[t + 2])) continue;
				int a = spot(s.Triangles[t]), b = spot(s.Triangles[t + 1]), c = spot(s.Triangles[t + 2]); kept.Add(t); foreach (int x in new[] { a, b, c }) if (!of.ContainsKey(x)) of[x] = x;
				of[top(a)] = top(b); of[top(b)] = top(c);
			}
			return new HashSet<int>(kept.GroupBy(t => top(spot(s.Triangles[t]))).Where(g => g.Count() <= 4).SelectMany(g => g));
		}

		/// <summary>The neck of a cut off head closed with a round back in the colour of its edge (12-27: the player's hair was seen through the hole).</summary>
		static void Close(MonsterShape s, Func<int, bool> on, Dictionary<int, int> no, List<Vector3> points, List<Vector3> normals, List<Vector4> tangents, List<Vector2> uv, List<int> tris)
		{
			// the cut: edges between a triangle that is kept and one that isn't (the seams of its colours split points: by place)
			var place = new Dictionary<Vector3Int, int>(); Func<int, int> spot = v => { Vector3 p = s.Points[v] * 5000f; var k = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z)); int n; if (!place.TryGetValue(k, out n)) place[k] = n = place.Count; return n; };
			var gone = new HashSet<long>(); var edges = new List<int[]>();
			for (int pass = 0; pass < 2; pass++)
				for (int t = 0; t < s.Triangles.Length; t += 3)
				{
					bool keep = on(s.Triangles[t]) && on(s.Triangles[t + 1]) && on(s.Triangles[t + 2]); if (keep != (pass == 1)) continue;
					for (int k = 0; k < 3; k++)
					{
						int a = s.Triangles[t + k], b = s.Triangles[t + (k + 1) % 3]; long back = ((long)spot(b) << 32) | (uint)spot(a), way = ((long)spot(a) << 32) | (uint)spot(b);
						if (pass == 0) gone.Add(way); else if (gone.Contains(back)) edges.Add(new[] { a, b });
					}
				}
			if (edges.Count < 3) return;
			// each ring of them by itself
			var of = new Dictionary<int, int>(); Func<int, int> top = null; top = x => of[x] == x ? x : (of[x] = top(of[x]));
			foreach (int[] e in edges) { int a = spot(e[0]), b = spot(e[1]); if (!of.ContainsKey(a)) of[a] = a; if (!of.ContainsKey(b)) of[b] = b; of[top(a)] = top(b); }
			foreach (var ring in edges.GroupBy(e => top(spot(e[0]))).Where(g => g.Count() >= 6))
			{
				Vector3 mid = Vector3.zero, way = Vector3.zero; foreach (int[] e in ring) mid += points[no[e[0]]]; mid /= ring.Count(); float r = 0f;
				foreach (int[] e in ring) { Vector3 a = points[no[e[1]]] - mid, b = points[no[e[0]]] - mid; way += Vector3.Cross(a, b); r += b.magnitude; }
				r /= ring.Count(); if (way.sqrMagnitude < 1e-12f) continue; way = way.normalized;
				// (three steps in to the middle, bulging out)
				float[] left = { 1f, 0.78f, 0.45f, 0f }, up = { 0f, 0.2f, 0.36f, 0.42f }, flat = { 0.35f, 0.7f, 1.4f, 9f }; var made = new Dictionary<int, int>();
				Func<int, int, int> at = (v, step) =>
				{
					int n, k = v * 4 + step; if (made.TryGetValue(k, out n)) return n; // (by point, not by place: at a seam of the colours one place has two)
					Vector3 p = points[no[v]], side = p - mid; made[k] = n = points.Count; points.Add(mid + side * left[step] + way * r * up[step]); normals.Add((side.normalized + way * flat[step]).normalized); tangents.Add(tangents[no[v]]); uv.Add(uv[no[v]]); return n;
				};
				foreach (int[] e in ring) for (int step = 0; step < 3; step++)
				{
					int a = at(e[1], step), b = at(e[0], step), c = at(e[0], step + 1), d = at(e[1], step + 1); tris.AddRange(new[] { a, b, c }); if (step < 2) tris.AddRange(new[] { a, c, d });
				}
			}
		}

		/// <summary>The box round a model of Raft's, in this transform's space.</summary>
		internal static Bounds BoxOf(Transform space, GameObject model)
		{
			bool any = false; var b = new Bounds();
			foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true))
			{
				if (f.sharedMesh == null || f.GetComponent<GearPart>() != null) continue;
				Bounds m = f.sharedMesh.bounds; Matrix4x4 to = space.worldToLocalMatrix * f.transform.localToWorldMatrix;
				for (int i = 0; i < 8; i++) { Vector3 p = to.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
			}
			return any ? b : new Bounds(Vector3.zero, Vector3.one * 0.2f);
		}

		/// <summary>A hand-held piece (a copy of its base's hand model): its own model instead of Raft's.</summary>
		internal static void InHand(GameObject o, Upgrade u)
		{
			if (NewFish.InHand(o, u) || FishDishes.InHand(o, u)) return;
			if (u.Model != null)
			{
				Bounds box = BoxOf(o.transform, o); Renderer like = o.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => !(r is ParticleSystemRenderer));
				foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
				// (a piece of meat is no longer than a hand can hold: Raft's salmon is a whole fish of 0.95 m)
				Vector3 big = Vector3.Scale(box.size, o.transform.lossyScale); float most = Mathf.Max(Mathf.Abs(big.x), Mathf.Abs(big.y), Mathf.Abs(big.z)); if (u.CookedOf != null || u.Name.StartsWith("DI_Raw", StringComparison.Ordinal)) box.size *= Mathf.Min(1f, 0.34f / Mathf.Max(0.01f, most));
				GearPart.Hang(o.transform, u.Model, null, like, box);
			}
			else if (MountsOf(u.Name) != null) { u.HideBase = true; Dress(o, u, true); }
		}

		/// <summary>A grill's slot learns the monsters' meats: what it knows of the Raft meat each is made from, with their own models.</summary>
		internal static void Grill(CookingSlot slot)
		{
			var list = Traverse.Create(slot).Field("itemConnections").GetValue<List<CookItemConnection>>();
			if (list == null || list.Count == 0) return;
			foreach (string[] m in RareOres.Melts)
			{
				Item_Base raw = RareOres.Item(m[0]); if (raw == null || list.Any(c => c != null && c.cookableItem == raw)) continue; CookItemConnection like = list.FirstOrDefault(c => c != null && c.cookableItem != null && c.cookableItem.UniqueName == "MetalOre"); if (like == null) break;
				list.Add(new CookItemConnection { name = m[0], cookableItem = raw, rawItem = Twin(like.rawItem, "Item" + m[0].Substring(3)), cookedItem = Twin(like.cookedItem, "Item" + m[1].Substring(3)) });
			}
			foreach (Upgrade raw in MonsterGear.Items.Concat(DeepGear.Items))
			{
				if (raw.Model == null || raw.Item == null || raw.Base == null || !raw.Name.StartsWith("DI_Raw", StringComparison.Ordinal) || list.Any(c => c != null && c.cookableItem == raw.Item)) continue;
				CookItemConnection like = list.FirstOrDefault(c => c != null && c.cookableItem != null && c.cookableItem.UniqueIndex == raw.Base.UniqueIndex);
				if (like == null) continue;
				list.Add(new CookItemConnection { name = raw.Name, cookableItem = raw.Item, rawItem = Twin(like.rawItem, raw.Model), cookedItem = Twin(like.cookedItem, raw.Model + "Cooked") });
			}
		}
		static GameObject Twin(GameObject like, string model)
		{
			if (like == null) return null;
			var go = new GameObject(GearPart.PartName + "_" + model) { layer = like.layer }; go.transform.SetParent(like.transform.parent, false); go.SetActive(false);
			GearPart.Hang(go.transform, model, null, like.GetComponentInChildren<Renderer>(true), BoxOf(go.transform, like));
			return go;
		}

		/// <summary>A picture made with the model (monsters/Name_i.png) as an inventory icon. sharp: for one drawn big, without the smaller copies that Raft's low texture settings would show instead.</summary>
		internal static Sprite Icon(string name, float perUnit, bool sharp = false)
		{
			byte[] png = RaftIslands.ModFile(MonsterLooks.Folder + "/" + name + "_i.png");
			if (png == null || png.Length == 0) { Warn("no picture " + name); return null; }
			var t = new Texture2D(2, 2, TextureFormat.RGBA32, !sharp) { name = name + "_Icon", wrapMode = TextureWrapMode.Clamp };
			if (!t.LoadImage(png, true)) { Warn("the picture " + name + " can't be read"); return null; }
			return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), perUnit);
		}
	}

	[HarmonyPatch(typeof(CookingSlot), "Awake")]
	static class MonsterGearGrill
	{
		static void Prefix(CookingSlot __instance)
		{
			try { MonsterGearParts.Grill(__instance); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [monster gear] A grill: " + e.Message); }
		}
	}

	/// <summary>The second recipe for a battery: what was made is a real one.</summary>
	[HarmonyPatch(typeof(CraftingMenu), "CraftItem")]
	static class MonsterGearBattery
	{
		static void Postfix()
		{
			try { MonsterGear.SwapBattery(); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [monster gear] The battery: " + e.Message); }
		}
	}

	[HarmonyPatch(typeof(PlayerStats), "Damage")]
	static class MonsterGearThorns
	{
		static void Postfix(PlayerStats __instance, float __0, Vector3 __1, EntityType __3)
		{
			try { MonsterGear.Thorns(__instance, __0, __1, __3); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [monster gear] Shell armour: " + e.Message); }
		}
	}
}
