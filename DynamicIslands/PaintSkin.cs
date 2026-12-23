using System.Collections.Generic;
using DynamicIslands.Editor;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// The "painted" and "glowing" skins (ObjectProps.Skin = "paint" / "glow"): every part of the object takes one plain
	/// matte material in the object's tint colour, or one that shines in it. For builders' own shapes - signs, boards, stage
	/// sets - out of Raft pieces whose shader has no colour to tint (Apartment_Ext_Cube and other Tangaroa parts).
	/// One material per colour and look, shared by every object that uses it, so hundreds of painted boxes still batch.
	/// </summary>
	public static class PaintSkin
	{
		/// <summary>Remembers what the object looked like, so the editor can take the paint off again.</summary>
		class Kept : MonoBehaviour { public readonly List<KeyValuePair<Renderer, Material[]>> Was = new List<KeyValuePair<Renderer, Material[]>>(); }

		static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
		static Texture2D brushed;

		/// <summary>The painted material of a colour (glow: it shines), made once.</summary>
		public static Material Of(Color c, bool glow)
		{
			string key = ColorUtility.ToHtmlStringRGB(c) + (glow ? "*" : "");
			Material m;
			if (made.TryGetValue(key, out m) && m != null) return m;
			Shader shader = Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse");
			if (shader == null) return null;
			m = new Material(shader) { name = "CI paint " + key, color = c, mainTexture = Brushed(), hideFlags = HideFlags.DontUnloadUnusedAsset, enableInstancing = true };
			if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
			if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
			if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
			if (m.HasProperty("_GlossyReflections")) { m.SetFloat("_GlossyReflections", 0f); m.EnableKeyword("_GLOSSYREFLECTIONS_OFF"); }
			if (glow && m.HasProperty("_EmissionColor"))
			{
				m.EnableKeyword("_EMISSION");
				m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
				m.SetColor("_EmissionColor", c * 1.15f);
			}
			made[key] = m;
			if (!glow) { Balancer.Start(); Balancer.Fill(m, c); }
			return m;
		}

		/// <summary>
		/// 12-23: Raft's sky light is strongly blue, and the Standard shader takes it as it comes, so a painted piece in shade
		/// turned blue where Raft's own pieces keep their colour: a white tower's lobby under a hill came out sky blue, its gold
		/// desk green. Every painted (not glowing) material gets back, as a faint light of its own colour, what the sky light
		/// lacks of grey, measured once a second: shade stays the paint's colour, only darker, by day and by night.
		/// </summary>
		class Balancer : MonoBehaviour
		{
			const float Part = 0.85f, Most = 0.6f;
			static Balancer one;
			static Vector3 lack;
			static readonly Vector3[] dirs = { Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
			static readonly Color[] seen = new Color[5];
			float next;

			public static void Start()
			{
				if (one != null) return;
				var go = new GameObject("CI paint balance") { hideFlags = HideFlags.HideInHierarchy };
				DontDestroyOnLoad(go);
				one = go.AddComponent<Balancer>();
				lack = Lack();
			}

			/// <summary>What the sky light lacks of grey, per colour channel: its brightest channel less each one.</summary>
			static Vector3 Lack()
			{
				Color s = Color.black;
				try
				{
					RenderSettings.ambientProbe.Evaluate(dirs, seen);
					for (int i = 0; i < seen.Length; i++) s += seen[i];
					s /= seen.Length;
				}
				catch { return Vector3.zero; }
				float top = Mathf.Max(s.r, Mathf.Max(s.g, s.b));
				return new Vector3(Mathf.Min(Most, Part * (top - s.r)), Mathf.Min(Most, Part * (top - s.g)), Mathf.Min(Most, Part * (top - s.b)));
			}

			/// <summary>The paint's own colour times what the sky lacks, as its glow (the sky's light is linear; the colour is not).</summary>
			public static void Fill(Material m, Color c)
			{
				if (m == null || !m.HasProperty("_EmissionColor")) return;
				bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
				Color l = linear ? c.linear : c;
				Color e = new Color(l.r * lack.x, l.g * lack.y, l.b * lack.z);
				if (linear) e = e.gamma;
				m.EnableKeyword("_EMISSION");
				m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
				m.SetColor("_EmissionColor", e);
			}

			void Update()
			{
				if (Time.unscaledTime < next) return;
				next = Time.unscaledTime + 1f;
				Vector3 now = Lack();
				if ((now - lack).sqrMagnitude < 0.00005f) return;
				lack = now;
				foreach (KeyValuePair<string, Material> kv in made)
					if (kv.Value != null && !kv.Key.EndsWith("*") && !kv.Key.EndsWith("~")) Fill(kv.Value, kv.Value.color);
			}
		}

		/// <summary>See-through glass, ice or water in a colour: strength 0.05 (a hint) to 0.95 (nearly solid). Sprites/Default is
		/// the one see-through shader every build of the game carries; it takes no light, so keep it faint in dark places.</summary>
		static Material GlassOf(Color c, float strength)
		{
			c.a = Mathf.Clamp(strength, 0.05f, 0.95f);
			string key = ColorUtility.ToHtmlStringRGBA(c) + "~";
			Material m;
			if (made.TryGetValue(key, out m) && m != null) return m;
			Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
			if (shader == null) return null;
			m = new Material(shader) { name = "CI glass " + key, color = c, mainTexture = Texture2D.whiteTexture, hideFlags = HideFlags.DontUnloadUnusedAsset, renderQueue = 3000 };
			made[key] = m;
			return m;
		}

		/// <summary>Turns every solid part of root into glass of a colour; the tint's strength is how much it hides.</summary>
		public static int Glaze(GameObject root, Color c, float strength)
		{
			int done = root != null ? Put(root, GlassOf(c, strength)) : 0;
			if (done > 0) foreach (Renderer r in root.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			return done;
		}

		/// <summary>A nearly white texture with soft brush strokes: hand paint, not plastic.</summary>
		static Texture2D Brushed()
		{
			if (brushed != null) return brushed;
			const int n = 128;
			brushed = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "CI paint", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontUnloadUnusedAsset };
			var px = new Color[n * n];
			for (int y = 0; y < n; y++)
				for (int x = 0; x < n; x++)
				{
					float stroke = Mathf.PerlinNoise(x * 0.035f + 3.1f, y * 0.42f + 7.7f), patch = Mathf.PerlinNoise(x * 0.05f + 40f, y * 0.05f + 12f);
					float v = Mathf.Clamp01(0.9f + (stroke - 0.5f) * 0.16f + (patch - 0.5f) * 0.1f);
					px[y * n + x] = new Color(v, v, v);
				}
			brushed.SetPixels(px);
			brushed.Apply(true, true);
			return brushed;
		}

		/// <summary>Paints every solid part of root. Returns how many renderers took it.</summary>
		public static int Apply(GameObject root, Color c, bool glow)
		{
			return root != null ? Put(root, Of(c, glow)) : 0;
		}

		static int Put(GameObject root, Material m)
		{
			if (m == null) return 0;
			Kept kept = root.GetComponent<Kept>() ?? root.AddComponent<Kept>();
			bool first = kept.Was.Count == 0;
			int done = 0;
			foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
			{
				if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponent<TextMesh>() != null || r.name == ContentCatalog.MarkerOnly) continue;
				Material[] mats = r.sharedMaterials;
				if (mats.Length == 0) continue;
				if (first) kept.Was.Add(new KeyValuePair<Renderer, Material[]>(r, mats));
				var painted = new Material[mats.Length];
				for (int i = 0; i < painted.Length; i++) painted[i] = m;
				// (the tint's property blocks would multiply the colour a second time, and keep the parts from batching)
				r.SetPropertyBlock(null);
				for (int i = 0; i < mats.Length; i++) r.SetPropertyBlock(null, i);
				r.sharedMaterials = painted;
				done++;
			}
			return done;
		}

		/// <summary>Takes the paint off: the object's own materials back. Nothing when it is not painted.</summary>
		public static void Clear(GameObject root)
		{
			Kept kept = root != null ? root.GetComponent<Kept>() : null;
			if (kept == null) return;
			foreach (KeyValuePair<Renderer, Material[]> w in kept.Was) if (w.Key != null) w.Key.sharedMaterials = w.Value;
			kept.Was.Clear();
		}
	}
}
