using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The extra upgrades' own 3D parts: metal corners on a reinforced storage, a second blade on a hammer, a crystal on the
	/// upgrade table. Each upgrade's parts are a short list (UpgradePartsSpecs) that UpgradePartsMesh turns into one mesh
	/// per thing they hang on, made once and shared by every copy of the upgrade; it is one child (PartsName) of the model,
	/// without colliders, so building, aiming and picking up work as on Raft's item.
	///   - Placed blocks (and the see-through one while placing) get them in UpgradeBlock.Awake, hand-held ones on their own
	///     copy of the hand model, worn ones on the model they share with the base item while worn (Remove takes them off).
	///   - The same list, model and mesh on every computer: all players see the same parts, nothing is sent.
	/// </summary>
	public static class UpgradeParts
	{
		public const string PartsName = "DI_UpgradeParts";

		class Baked { public string Spec; public UpgradePartsMesh Parts; public Mesh[] Meshes; }
		static readonly Dictionary<string, Baked> baked = new Dictionary<string, Baked>();
		static readonly Dictionary<string, Mesh> skinned = new Dictionary<string, Mesh>();
		/// <summary>Part lists tried out in game instead of UpgradePartsSpecs' (dev command CIUpgradeParts).</summary>
		internal static readonly Dictionary<string, string> Tried = new Dictionary<string, string>();

		static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrades] " + msg); }

		/// <summary>An upgrade's own 3D part, or a world option's (OptionParts).</summary>
		public static bool IsPart(Component c) { return c != null && (c.name == PartsName || c.name == OptionParts.PartsName || c.name == GearPart.PartName); }

		/// <summary>The part list of an upgrade on a model: "Name@model" for one of several models (a lantern on a wall and one
		/// on the floor), else "Name"; null when it has none.</summary>
		public static string SpecOf(ExtraUpgrades.Upgrade u, GameObject root)
		{
			string model = CleanName(root), s;
			foreach (string key in new[] { u.Name + "@" + model, u.Name })
				if (Tried.TryGetValue(key, out s) || UpgradePartsSpecs.All.TryGetValue(key, out s)) return s;
			return null;
		}

		/// <summary>A model's name without what copying it added ("(Clone)", the upgrade's own name).</summary>
		public static string CleanName(GameObject root)
		{
			string n = root.name.Replace("(Clone)", "").Trim();
			int i = n.IndexOf("_DI_", StringComparison.Ordinal);
			return i > 0 ? n.Substring(0, i) : n;
		}

		static Baked Bake(string spec)
		{
			Baked b;
			if (baked.TryGetValue(spec, out b) && b.Meshes.All(m => m != null)) return b;
			b = new Baked { Spec = spec, Parts = UpgradePartsMesh.Make(spec) };
			b.Meshes = b.Parts.Groups.Select(g =>
			{
				var m = new Mesh { name = PartsName, hideFlags = HideFlags.DontUnloadUnusedAsset };
				if (g.V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
				m.SetVertices(g.V); m.SetNormals(g.N); m.SetUVs(0, g.U);
				m.subMeshCount = g.Tris.Count;
				for (int i = 0; i < g.Tris.Count; i++) m.SetTriangles(g.Tris[i], i);
				m.RecalculateBounds();
				return m;
			}).ToArray();
			baked[spec] = b;
			return b;
		}

		/// <summary>The one mesh of a part list that hangs on nothing, and its materials (the chessboard's pieces). Shared: made once a list.</summary>
		internal static Mesh MeshOf(string spec, out Material[] mats)
		{
			Baked b = Bake(spec);
			mats = b.Parts.Groups[0].Mats.Select(m => MaterialOf(m, Color.white)).ToArray();
			return b.Meshes[0];
		}

		/// <summary>Puts an upgrade's parts on a model (its root object). Returns how many objects hold them (0: no parts).</summary>
		public static int Add(GameObject root, ExtraUpgrades.Upgrade u)
		{
			if (root == null || u == null) return 0;
			Remove(root);
			return Put(root, SpecOf(u, root), u.Display, u.Whiten ? u.Tint : u.ShineColor, PartsName);
		}

		/// <summary>Hangs a part list on a model: label for messages, own = the colour of its "tint", "deep", "glow" and "glass"
		/// parts, name = what the objects are called. Returns how many objects hold them.</summary>
		internal static int Put(GameObject root, string spec, string label, Color own, string name)
		{
			if (root == null || string.IsNullOrEmpty(spec)) return 0;
			int n = 0;
			try
			{
				Baked b = Bake(spec);
				Renderer like = Like(root);
				var made = new List<Renderer>();
				for (int i = 0; i < b.Meshes.Length; i++)
				{
					Renderer r = Hang(root, label, own, name, b.Parts.Groups[i], b.Meshes[i], like);
					if (r != null) { made.Add(r); n++; }
				}
				// (seen as far as the model itself: Raft swaps a far block's model for a simpler one, then for none)
				LODGroup lod = root.GetComponentInChildren<LODGroup>(true);
				if (lod != null && made.Count > 0)
				{
					LOD[] l = lod.GetLODs();
					for (int i = 0; i < l.Length; i++) l[i].renderers = (l[i].renderers ?? new Renderer[0]).Concat(made).ToArray();
					lod.SetLODs(l);
				}
			}
			catch (Exception e) { Warn("the parts of " + label + ": " + e.Message); }
			return n;
		}

		static Renderer Hang(GameObject root, string label, Color tint, string name, UpgradePartsMesh.Group g, Mesh mesh, Renderer like)
		{
			var go = new GameObject(name) { layer = like != null ? like.gameObject.layer : root.layer };
			Renderer r;
			if (g.Skinned)
			{
				// (in the bent model's own space, each part following one of its bones)
				SkinnedMeshRenderer src = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => !IsPart(s) && s.sharedMesh != null && (g.On == null || s.name == g.On));
				if (src == null) { UnityEngine.Object.Destroy(go); Warn(label + ": no bending model " + g.On + " for its parts"); return null; }
				Transform[] bones = src.bones;
				var no = g.Bones.Select(b => Array.FindIndex(bones, t => t != null && t.name == b)).ToArray();
				if (no.Any(x => x < 0)) { UnityEngine.Object.Destroy(go); Warn(label + ": no bone " + string.Join(", ", g.Bones.Where((b, i) => no[i] < 0).ToArray()) + " for its parts"); return null; }
				// (the first-person model and the one others see may number their bones differently: a mesh for each)
				string key = mesh.GetInstanceID() + "|" + src.sharedMesh.GetInstanceID();
				Mesh own;
				if (!skinned.TryGetValue(key, out own) || own == null)
				{
					own = UnityEngine.Object.Instantiate(mesh);
					own.name = PartsName; own.hideFlags = HideFlags.DontUnloadUnusedAsset;
					own.boneWeights = g.Bone.Select(b => new BoneWeight { boneIndex0 = no[Mathf.Max(0, b)], weight0 = 1f }).ToArray();
					own.bindposes = src.sharedMesh.bindposes;
					skinned[key] = own;
				}
				mesh = own;
				go.transform.SetParent(src.transform.parent != null && src.transform != root.transform ? src.transform.parent : root.transform, false);
				var sk = go.AddComponent<SkinnedMeshRenderer>();
				sk.sharedMesh = mesh; sk.bones = bones; sk.rootBone = src.rootBone; sk.localBounds = src.localBounds;
				r = sk;
			}
			else
			{
				go.transform.SetParent(root.transform, false);
				if (g.On != null)
				{
					Transform on = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == g.On);
					if (on != null) go.transform.SetParent(on, true);
					else Warn(label + ": no " + g.On + " in " + root.name + " for its parts");
				}
				if (g.Rotor != null)
				{
					var pivot = go.transform;
					pivot.position = root.transform.TransformPoint(g.Pivot);
					pivot.rotation = root.transform.rotation * Quaternion.LookRotation(g.AxisZ, g.AxisY);
					go.AddComponent<UpgradeRotor>().Speed = g.RotorSpeed;
				}
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				r = go.AddComponent<MeshRenderer>();
			}
			ViewLayer.Follow(go, like != null ? like.transform : null);
			r.sharedMaterials = g.Mats.Select(m => MaterialOf(m, tint)).ToArray();
			if (like != null) { r.shadowCastingMode = like.shadowCastingMode; r.receiveShadows = like.receiveShadows; r.renderingLayerMask = like.renderingLayerMask; }
			return r;
		}

		/// <summary>The drawn mesh the parts take their layer and shadows from.</summary>
		static Renderer Like(GameObject root)
		{
			Renderer[] all = root.GetComponentsInChildren<Renderer>(true).Where(r => (r is MeshRenderer || r is SkinnedMeshRenderer) && !IsPart(r) && r.GetComponent<TextMesh>() == null).ToArray();
			return all.FirstOrDefault(r => r.enabled && r.gameObject.activeInHierarchy) ?? all.FirstOrDefault(r => r.enabled) ?? all.FirstOrDefault();
		}

		/// <summary>Takes the parts off a model again.</summary>
		public static void Remove(GameObject root) { Remove(root, PartsName); }

		internal static void Remove(GameObject root, string name)
		{
			if (root == null) return;
			foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToList())
			{
				if (t == null) continue;
				t.SetParent(null, false);
				t.gameObject.SetActive(false);
				UnityEngine.Object.Destroy(t.gameObject);
			}
		}

		#region Materials

		static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
		static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
		/// <summary>See-through things are drawn after the sea: in its own turn (3000) the sea was painted over them wherever it
		/// lay behind.</summary>
		internal const int OverSea = 3001;

		/// <summary>A material by its name in the part lists; "tint", "deep", "glow" and "glass" take the model's own colour;
		/// "#rrggbb/steel" is another material (steel) in that colour.</summary>
		internal static Material MaterialOf(string name, Color own)
		{
			string look = name;
			Color? given = null;
			int cut = name.Length > 0 && name[0] == '#' ? name.IndexOf('/') : -1;
			if (cut > 0)
			{
				Color c0;
				if (ColorUtility.TryParseHtmlString(name.Substring(0, cut), out c0)) given = c0; else Warn("no part colour " + name);
				look = name.Substring(cut + 1);
			}
			bool colored = !given.HasValue && (name == "tint" || name == "deep" || name == "glow" || name == "glass");
			string key = colored ? name + "#" + ColorUtility.ToHtmlStringRGB(own) : name;
			Material m;
			if (materials.TryGetValue(key, out m) && m != null) return m;
			UpgradePartsSpecs.Look l;
			if (!UpgradePartsSpecs.Materials.TryGetValue(look, out l)) { Warn("no part material " + name); l = UpgradePartsSpecs.Materials["steel"]; }
			Color c = l.Own > 0f ? new Color(own.r * l.Own, own.g * l.Own, own.b * l.Own, l.Color.a) + new Color(l.Color.r, l.Color.g, l.Color.b, 0f) : l.Color;
			if (given.HasValue) c = new Color(given.Value.r, given.Value.g, given.Value.b, l.Color.a);
			c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), c.a);
			if (l.Kind == "glow")
			{
				// (lit by itself: bright at night too)
				m = new Material(Shader.Find("Unlit/Color") ?? Shader.Find("Legacy Shaders/Self-Illumin/Diffuse") ?? Shader.Find("Sprites/Default")) { color = c };
			}
			else if (l.Kind == "glass") m = new Material(Shader.Find("Sprites/Default")) { color = c, renderQueue = OverSea };
			else
			{
				m = new Material(Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse")) { color = c, mainTexture = TextureOf(l.Kind) };
				if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", l.Metal);
				if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", l.Gloss);
			}
			m.name = "DI_Part_" + key;
			m.hideFlags = HideFlags.DontUnloadUnusedAsset;
			m.enableInstancing = true;
			materials[key] = m;
			return m;
		}

		/// <summary>A small grey texture that gives the plain colours some life, as Raft's painted ones: brushed metal, wood
		/// grain, woven cloth.</summary>
		static Texture2D TextureOf(string kind)
		{
			Texture2D t;
			if (textures.TryGetValue(kind, out t) && t != null) return t;
			Color32[] px = UpgradePartsSpecs.Pixels(kind);
			int size = (int)Mathf.Sqrt(px.Length);
			t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "DI_Part_" + kind, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontUnloadUnusedAsset };
			t.SetPixels32(px);
			t.Apply(true);
			textures[kind] = t;
			return t;
		}

		#endregion
	}

	/// <summary>Turns a moving part (the crystal over the upgrade table) round its own Y axis: just for looks, on each computer.</summary>
	public class UpgradeRotor : MonoBehaviour
	{
		public float Speed;
		void Update() { transform.Rotate(0f, Speed * Time.deltaTime, 0f, Space.Self); }
	}
}
