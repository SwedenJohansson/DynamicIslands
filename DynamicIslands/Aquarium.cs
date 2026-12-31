using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	public static partial class AquaSpecs { static partial void More(List<Kind> all) { foreach (NewFish.Kind k in NewFish.Kinds) all.Add(Copy(k.Name, k.Label, k.Base, k.Length)); } }

	/// <summary>
	/// The three aquariums as items (12-30), 29380-29382 for ever: a fish bowl, a framed tank and a large one on its own stand, built in every world
	/// from the crafting menu's decorations. What each is like: AquaSpecs. The block: AquaTank. What swims in it: AquaWorld.
	/// Each is a copy of Raft's world globe, as the trophies are, with our model on it (DynamicIslands/monsters/Aqua...).
	/// </summary>
	public static class Aquarium
	{
		static void Warn(string s) { Debug.LogWarning("[CUSTOM ISLANDS] [aquarium] " + s); }

		static List<Upgrade> items;
		/// <summary>As ExtraUpgrades.Everything wants them (Gear: never at the upgrade table).</summary>
		public static List<Upgrade> Items
		{
			get
			{
				return items ?? (items = AquaSpecs.All.Select(t => new Upgrade {
					Index = t.Index, Name = t.Name, BaseName = Trophies.BaseName, Display = t.Label, Description = t.Description, Tint = Color.white, ShineColor = Color.white, Gear = true, Plain = true, Icon = t.Model,
					CostFactor = 0, OwnCost = CostOf(t), PrefabSetup = go => Stand(go, t), Finish = Finish }).ToList());
			}
		}
		static string CostOf(AquaSpecs.Tank t) { var l = new List<string>(); for (int i = 0; i + 1 < t.Cost.Length; i += 2) l.Add(t.Cost[i] + " " + t.Cost[i + 1]); return string.Join(", ", l.ToArray()); }
		public static AquaSpecs.Tank Of(Item_Base item) { return item == null || !item.UniqueName.StartsWith("DI_Aquarium", StringComparison.Ordinal) ? null : AquaSpecs.All.FirstOrDefault(t => t.Name == item.UniqueName); }
		public static Item_Base Item(AquaSpecs.Tank t) { Upgrade u = Items.FirstOrDefault(x => x.Name == t.Name); return u != null ? u.Item : null; }

		/// <summary>A row of their own among the decorations, known from the start; they take no paint.</summary>
		static void Finish(Item_Base item)
		{
			Traverse r = Traverse.Create(item.settings_recipe);
			r.Field("craftingCategory").SetValue(CraftingCategory.Decorations); r.Field("subCategory").SetValue(CraftRows.Own + "Aquariums"); r.Field("subCatergoryOrder").SetValue(0);
			r.Field("learnedFromBeginning").SetValue(true); r.Field("learnedViaBlueprint").SetValue(false); r.Field("amountToCraft").SetValue(1); item.settings_recipe.Learned = true;
			if (item.settings_buildable != null) Traverse.Create(item.settings_buildable).Field("primaryPaintAxis").SetValue(Axis.None);
		}

		/// <summary>The block: the globe off, its building box as big as the tank, and a solid box that nobody walks through.</summary>
		static void Stand(GameObject go, AquaSpecs.Tank t)
		{
			int layer = go.layer; foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) { layer = r.gameObject.layer; MeshFilter f = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (f != null) UnityEngine.Object.DestroyImmediate(f); }
			foreach (LODGroup l in go.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(l);
			AdvancedCollision hold = go.GetComponentInChildren<AdvancedCollision>(true); BoxCollider box = hold != null ? hold.GetComponent<BoxCollider>() : null; float lift = .03f; // (as high over the floor as the globe's own box, or Raft calls the floor under it taken)
			if (box != null) { lift = Mathf.Clamp(go.transform.InverseTransformPoint(box.transform.TransformPoint(box.center - new Vector3(0f, box.size.y / 2f, 0f))).y, lift, .08f); FloorGap = lift; } Vector3 size = t.BoxSize, middle = t.BoxMiddle; size.y -= lift; middle.y += lift / 2f;
			if (box != null) { Vector3 k = box.transform.localScale; box.center = box.transform.InverseTransformPoint(go.transform.TransformPoint(middle)); box.size = new Vector3(size.x / k.x, size.y / k.y, size.z / k.z); } else Warn(t.Name + ": the globe has no box");
			// (the globe's own solid shapes are smaller and inside: they may stay)
			int solid = go.layer; foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger && c != box) { solid = c.gameObject.layer; break; } else if (!c.isTrigger) solid = c.gameObject.layer;
			var s = new GameObject(SolidName) { layer = solid }; s.transform.SetParent(go.transform, false); Vector3 g = go.transform.localScale; if (g.x != 0f && g.y != 0f && g.z != 0f) s.transform.localScale = new Vector3(1f / g.x, 1f / g.y, 1f / g.z);
			BoxCollider b = s.AddComponent<BoxCollider>(); b.center = middle; b.size = size - Vector3.one * .02f; b.enabled = false; Block block = go.GetComponent<Block>();
			if (block != null) block.onoffColliders = (block.onoffColliders ?? new Collider[0]).Where(c => c != null).Concat(new Collider[] { b }).ToArray(); else b.enabled = true;
			AquaTank a = go.AddComponent<AquaTank>(); a.Item = t.Name; a.Layer = layer;
		}
		internal const string SolidName = "CI_AquaSolid";
		/// <summary>Tests: how far over the floor its building box begins.</summary>
		internal static float FloorGap;
	}

	/// <summary>The bowl and the framed tank stand on tables and shelves too, wherever Raft's candles do.</summary>
	[HarmonyPatch(typeof(SO_BlockQuadType), "AcceptsBlock")]
	static class AquaSurfacePatch
	{
		static void Postfix(SO_BlockQuadType __instance, Item_Base __0, ref bool __result)
		{
			if (__result) return; AquaSpecs.Tank t = Aquarium.Of(__0); if (t == null || t.FloorOnly) return;
			try { __result = ChessBoard.TakesLikes(__instance); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [aquarium] Surface check: " + e.Message); }
		}
	}

	/// <summary>Only on what lies flat; the large one only on a floor or a foundation.</summary>
	[HarmonyPatch(typeof(BlockQuad), "AcceptsBlock")]
	static class AquaFlatPatch
	{
		static void Postfix(BlockQuad __instance, Item_Base __0, Vector3 __1, ref bool __result)
		{
			if (!__result) return; AquaSpecs.Tank t = Aquarium.Of(__0); if (t == null) return;
			if (__1.y < 0.7f) __result = false; else if (t.FloorOnly) { Block on = __instance.ParentBlock; if (on != null && !on.IsWalkable()) __result = false; }
		}
	}

	/// <summary>A tank that is taken down, eaten by the shark or falls with its floor: its fish go to the one who took it down, or lie there. Raft calls this for every block it takes away, on the host too.</summary>
	[HarmonyPatch(typeof(BlockCreator), "DestroyBlock")]
	static class AquaDestroyPatch
	{
		static void Prefix(Block __0, Network_Player __2)
		{
			if (__0 == null || !Raft_Network.IsHost) return;
			try { if (Aquarium.Of(__0.buildableItem) != null) AquaWorld.TakenDown(__0, __2); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [aquarium] A tank's fish: " + e); }
		}
	}

	/// <summary>The bodies of all kinds: one mesh each, a length of 1 long, nose to +z, that bends at four joints (AquaSwim.Joints); every tank shares them.</summary>
	public static class AquaBodies
	{
		public sealed class Body { public Mesh Mesh; public Material[] Skin; public float Front, Back, Up, Down, Side; /// <summary>Tests: whether it bends (else its mesh couldn't be read, and it only sways as a whole).</summary>
			public bool Bends; public float NoseWide = .55f, TailWide = .5f, NoseHigh = .8f; }
		static readonly Dictionary<string, Body> made = new Dictionary<string, Body>(); static readonly HashSet<string> told = new HashSet<string>(); static readonly Dictionary<string, Task<RaftMeshFile.Raw>> files = new Dictionary<string, Task<RaftMeshFile.Raw>>();

		/// <summary>The body of a raw fish, or null while its model is still being read.</summary>
		public static Body Of(AquaSpecs.Kind k)
		{
			Body b; if (made.TryGetValue(k.Item, out b) && b.Mesh != null) return b;
			if (k.Model != null)
			{
				MonsterLooks.Look l = MonsterLooks.Want(k.Model, true); if (!l.Ready || l.Shape == null) return null; MonsterShape s = l.Shape; int n = s.Points.Length; var uv = new Vector2[n]; var tan = new Vector4[n]; for (int i = 0; i < n; i++) { uv[i] = new Vector2(s.Uv[2 * i], s.Uv[2 * i + 1]); tan[i] = new Vector4(s.Tangents[4 * i], s.Tangents[4 * i + 1], s.Tangents[4 * i + 2], s.Tangents[4 * i + 3]); }
				b = Make(k, s.Points, s.Normals, tan, uv, new List<int[]> { s.Triangles }, new[] { l.Material }, false);
			}
			else b = Rafts(k);
			if (b != null) made[k.Item] = b; return b;
		}

		/// <summary>One of Raft's six: as it lies in a hand.</summary>
		static Body Rafts(AquaSpecs.Kind k)
		{
			Network_Player me = RAPI.GetLocalPlayer(); UseItemController c = me != null && me.PlayerItemManager != null ? me.PlayerItemManager.useItemController : null; if (c == null) return null;
			var d = Traverse.Create(c).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>(); ItemConnection it; GameObject from = d != null && d.TryGetValue(k.Item, out it) && it != null ? it.obj : null; if (from == null) { Once(k.Item, "isn't held as a model"); return null; }
			Renderer best = null; Mesh m = null; float big = 0f;
			foreach (Renderer r in from.GetComponentsInChildren<Renderer>(true)) { MeshFilter f = r is MeshRenderer ? r.GetComponent<MeshFilter>() : null; Mesh x = f != null ? f.sharedMesh : r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : null; if (x == null || r.GetComponent<GearPart>() != null || x.bounds.size.sqrMagnitude <= big) continue; big = x.bounds.size.sqrMagnitude; best = r; m = x; }
			if (m == null) { Once(k.Item, "has no mesh in the hand"); return null; }
			try
			{
				// (from Raft's own files, beside the game: a few thousandths of a second, but not in a frame)
				RaftMeshFile.Raw raw = null; if (!m.isReadable) { Task<RaftMeshFile.Raw> t0; if (!files.TryGetValue(k.Item, out t0)) { string folder = Application.dataPath, name = m.name; int points = m.vertexCount; files[k.Item] = t0 = Task.Run(() => RaftMeshFile.Find(folder, name, points)); } if (!t0.IsCompleted) return null; if (t0.IsFaulted) throw t0.Exception.GetBaseException(); raw = t0.Result; if (raw == null) throw new Exception("no mesh " + m.name + " with " + m.vertexCount + " points in Raft's files"); }
				Vector3[] p, n; Vector4[] t; Vector2[] uv; List<int[]> tris; AquaMesh.Read(m, raw, out p, out n, out t, out uv, out tris); return Make(k, p, n, t, uv, tris, best.sharedMaterials, true);
			}
			catch (Exception e) { Once(k.Item, "can't be read (" + e.Message + "): it swims without bending"); }
			// (not readable, after a new version of Raft perhaps: the mesh as it is, stiff, it turns to and fro as a whole; its box says how big it is)
			Bounds b = m.bounds; float l = Mathf.Max(.0001f, b.size.z); return new Body { Mesh = m, Skin = best.sharedMaterials, Front = .44f, Back = .56f, Up = b.extents.y / l, Down = b.extents.y / l, Side = b.extents.x / l };
		}
		static void Once(string item, string what) { if (told.Add(item)) Debug.LogWarning("[CUSTOM ISLANDS] [aquarium] " + item + " " + what); }

		/// <summary>Scaled to a length of 1; middled: Raft's own, wherever its middle is.</summary>
		static Body Make(AquaSpecs.Kind k, Vector3[] p, Vector3[] normals, Vector4[] tan, Vector2[] uv, List<int[]> tris, Material[] skin, bool middled)
		{
			Vector3 mn = p[0], mx = p[0]; for (int i = 1; i < p.Length; i++) { mn = Vector3.Min(mn, p[i]); mx = Vector3.Max(mx, p[i]); } float l = Mathf.Max(.0001f, mx.z - mn.z); Vector3 off = middled ? new Vector3((mn.x + mx.x) / 2f, (mn.y + mx.y) / 2f, mx.z - .43f * l) : Vector3.zero;
			var q = new Vector3[p.Length]; var w = new BoneWeight[p.Length]; for (int i = 0; i < p.Length; i++) { q[i] = (p[i] - off) / l; int a, b; float much; AquaSwim.Weight(q[i].z, out a, out b, out much); w[i] = new BoneWeight { boneIndex0 = a, weight0 = 1f - much, boneIndex1 = b, weight1 = much }; }
			var m = new Mesh { name = "CI_Aqua_" + k.Item }; if (p.Length > 65535) m.indexFormat = IndexFormat.UInt32; m.vertices = q; if (normals != null) m.normals = normals; if (uv != null) m.uv = uv; m.boneWeights = w; m.subMeshCount = tris.Count; for (int i = 0; i < tris.Count; i++) m.SetTriangles(tris[i], i); if (normals == null) m.RecalculateNormals(); if (tan != null) m.tangents = tan; else if (uv != null) m.RecalculateTangents();
			m.bindposes = AquaSwim.Joints.Select(z => Matrix4x4.Translate(new Vector3(0f, 0f, -z))).ToArray(); mn = (mn - off) / l; mx = (mx - off) / l; var box = new Bounds(); box.SetMinMax(mn - new Vector3(.2f, .02f, .02f), mx + new Vector3(.2f, .02f, .02f)); m.bounds = box;
			var body = new Body { Mesh = m, Skin = skin, Front = mx.z, Back = -mn.z, Up = mx.y, Down = -mn.y, Side = Mathf.Max(mx.x, -mn.x), Bends = true }; AquaSwim.Taper(q, body.Front, body.Back, body.Up, body.Down, body.Side, out body.NoseWide, out body.TailWide, out body.NoseHigh); return body;
		}
	}

	/// <summary>A mesh's points and triangles: asked of the mesh, or (raw) as they are in Raft's own files (RaftMeshFile). Throws when they aren't this mesh's.</summary>
	static class AquaMesh
	{
		public static void Read(Mesh m, RaftMeshFile.Raw raw, out Vector3[] p, out Vector3[] n, out Vector4[] t, out Vector2[] uv, out List<int[]> tris)
		{
			p = null; n = null; t = null; uv = null; tris = new List<int[]>();
			if (raw == null)
			{
				p = m.vertices; n = m.normals; t = m.tangents; uv = m.uv; for (int i = 0; i < m.subMeshCount; i++) tris.Add(m.GetTriangles(i)); if (n.Length != p.Length) n = null; if (t.Length != p.Length) t = null; if (uv.Length != p.Length) uv = null; if (p.Length == 0) throw new Exception("it is empty"); return;
			}
			int c = raw.Points, streams = 0; foreach (byte[] x in raw.Channels) if (x[3] > 0) streams = Mathf.Max(streams, x[0] + 1); var stride = new int[streams]; var from = new int[streams]; foreach (byte[] x in raw.Channels) if (x[3] > 0) stride[x[0]] = Mathf.Max(stride[x[0]], x[1] + x[3] * Wide(x[2])); int all = 0; for (int s = 0; s < streams; s++) { stride[s] = (stride[s] + 3) & ~3; from[s] = all; all = (all + stride[s] * c + 15) & ~15; }
			if (c == 0 || raw.Vertices.Length < from[streams - 1] + stride[streams - 1] * c) throw new Exception(raw.Vertices.Length + " bytes for " + c + " points");
			float[] a = Get(raw, stride, from, 0, 3); if (a == null) throw new Exception("no points"); p = new Vector3[c]; for (int i = 0; i < c; i++) p[i] = new Vector3(a[3 * i], a[3 * i + 1], a[3 * i + 2]);
			a = Get(raw, stride, from, 1, 3); if (a != null) { n = new Vector3[c]; for (int i = 0; i < c; i++) n[i] = new Vector3(a[3 * i], a[3 * i + 1], a[3 * i + 2]).normalized; }
			a = Get(raw, stride, from, 2, 4); if (a != null) { t = new Vector4[c]; for (int i = 0; i < c; i++) t[i] = new Vector4(a[4 * i], a[4 * i + 1], a[4 * i + 2], a[4 * i + 3] < 0f ? -1f : 1f); }
			a = Get(raw, stride, from, 4, 2); if (a != null) { uv = new Vector2[c]; for (int i = 0; i < c; i++) uv[i] = new Vector2(a[2 * i], a[2 * i + 1]); }
			foreach (RaftMeshFile.Part d in raw.Parts) { if (!d.Triangles) { tris.Add(new int[0]); continue; } var l = new int[d.Count]; for (int i = 0; i < l.Length; i++) { l[i] = d.Base + (raw.Wide ? BitConverter.ToInt32(raw.Index, (d.First + i) * 4) : BitConverter.ToUInt16(raw.Index, (d.First + i) * 2)); if (l[i] < 0 || l[i] >= c) throw new Exception("a triangle of point " + l[i]); } tris.Add(l); }
			// (is it really this mesh: the same box)
			Vector3 mn = p[0], mx = p[0]; foreach (Vector3 v in p) { mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); } float off = Mathf.Max((mn - m.bounds.min).magnitude, (mx - m.bounds.max).magnitude); if (float.IsNaN(off) || off > .02f * m.bounds.size.magnitude) throw new Exception("another mesh of that name: " + mn.ToString("F3") + ".." + mx.ToString("F3"));
		}
		static int Wide(byte format) { return format == 0 || format >= 10 ? 4 : format == 1 || format == 4 || format == 5 || format == 8 || format == 9 ? 2 : 1; }
		/// <summary>One channel (Unity's VertexAttribute: 0 place, 1 normal, 2 tangent, 4 picture) as numbers, or null: not there, or in a form not used for it.</summary>
		static float[] Get(RaftMeshFile.Raw raw, int[] strides, int[] from, int channel, int want)
		{
			byte[] of = channel < raw.Channels.Length ? raw.Channels[channel] : null; if (of == null || of[3] < want) return null; int stride = strides[of[0]], start = from[of[0]] + of[1], wide = Wide(of[2]); byte[] d = raw.Vertices; var r = new float[raw.Points * want];
			for (int v = 0; v < raw.Points; v++) for (int c = 0; c < want; c++)
			{
				int at = start + v * stride + c * wide; float x;
				switch ((VertexAttributeFormat)of[2])
				{
					case VertexAttributeFormat.Float32: x = BitConverter.ToSingle(d, at); break;
					case VertexAttributeFormat.Float16: x = Mathf.HalfToFloat(BitConverter.ToUInt16(d, at)); break;
					case VertexAttributeFormat.SNorm8: x = Mathf.Max(-1f, (sbyte)d[at] / 127f); break;
					case VertexAttributeFormat.UNorm8: x = d[at] / 255f; break;
					case VertexAttributeFormat.SNorm16: x = Mathf.Max(-1f, BitConverter.ToInt16(d, at) / 32767f); break;
					case VertexAttributeFormat.UNorm16: x = BitConverter.ToUInt16(d, at) / 65535f; break;
					default: return null;
				}
				r[v * want + c] = x;
			}
			return r;
		}
	}
}
