using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The monsters' models: read from the mod's files (monsters\Name.mon and its three pictures) the first time one is needed.
	/// Unpacking and packing them happens on another thread (MonsterPictures); the mesh and the pictures are made on the main one, one a frame.
	/// </summary>
	public static class MonsterLooks
	{
		public const string Folder = "monsters";

		public sealed class Look
		{
			public string Name; public MonsterShape Shape; public Mesh Mesh; public Material Material; public bool Ready, Failed; internal bool Begun;
			/// <summary>The body's boxes: joint, middle and size in the sculpted pose (from the joint), for hits.</summary>
			public List<KeyValuePair<int, Bounds>> Boxes = new List<KeyValuePair<int, Bounds>>();
			internal readonly List<Texture> Pictures = new List<Texture>();
			/// <summary>A ghost: drawn before it, only to say where its front is.</summary>
			public Material Front;
			/// <summary>A ghost: its glow, laid over it (null: in the first material).</summary>
			public Material Glow;
			public void PutOn(Renderer r) { if (Front != null) { r.sharedMaterials = Glow != null ? new[] { Front, Material, Glow } : new[] { Front, Material }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } else r.sharedMaterial = Material; }
		}

		static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>();
		/// <summary>The longest a step of loading held the game up (ms), and what it was: for the tests.</summary>
		public static float LongestStep; public static string LongestWhat = "";

		/// <summary>A monster's look, asked for: loads it if it isn't there yet (Ready says when it is).</summary>
		public static Look Want(MonsterKind k) { return Want(k.Name); }
		/// <summary>The same by file name: also what they throw (PropBoulder, PropIce).</summary>
		/// <param name="first">What somebody wears or holds: before the monsters that wait for theirs (12-27: on an island with many kinds a joining player saw no armour for half a minute).</param>
		public static Look Want(string name, bool first = false)
		{
			Look l;
			if (looks.TryGetValue(name, out l) && !(l.Ready && l.Mesh == null)) { if (first && !l.Ready && !l.Begun && !soon.Contains(l)) soon.Enqueue(l); return l; }
			l = looks[name] = new Look { Name = name };
			(first ? soon : queue).Enqueue(l);
			if (running < Several && DynamicIslands.instance != null) { running++; DynamicIslands.instance.StartCoroutine(Load()); }
			return l;
		}

		/// <summary>Whether a model is here already (doesn't ask for it).</summary>
		public static bool Loaded(string name) { Look l; return looks.TryGetValue(name, out l) && l.Ready && l.Mesh != null; }

		static readonly Queue<Look> queue = new Queue<Look>(), soon = new Queue<Look>();
		/// <summary>So many are read side by side (each does its heavy part on another thread): a raft full of upgrades showed them one by one for half a minute.</summary>
		const int Several = 4; static int running;

		static IEnumerator Load()
		{
			while (queue.Count + soon.Count > 0)
			{
				Look l = (soon.Count > 0 ? soon : queue).Dequeue(); if (l.Begun) continue; l.Begun = true; string name = l.Name; var files = new byte[4][]; string[] ends = { ".mon", "_c.jpg", "_n.jpg", "_m.jpg" };
				for (int i = 0; i < files.Length; i++) { int n = i; Timed(name + ends[n] + " read", () => files[n] = RaftIslands.ModFile(Folder + "/" + name + ends[n])); yield return null; }
				if (files.Any(f => f == null || f.Length == 0)) { l.Failed = true; Debug.LogError("[CUSTOM ISLANDS] " + name + " has no model in the mod"); continue; }
				MonsterKind of = MonsterKinds.All.FirstOrDefault(k => k.Name == name); bool glass = (name.StartsWith("Trophy", StringComparison.Ordinal) || name.StartsWith("Decor", StringComparison.Ordinal) || name.StartsWith("Up", StringComparison.Ordinal) || name.StartsWith("Aqua", StringComparison.Ordinal) || name.StartsWith("Shop", StringComparison.Ordinal)) && name.EndsWith("Clear", StringComparison.Ordinal), ghostly = (glass || (of != null && of.Ghostly)) && SystemInfo.SupportsTextureFormat(TextureFormat.DXT5);
				Worked w = null; Exception wrong = null; bool done = false;
				float from = Time.realtimeSinceStartup; ThreadPool.QueueUserWorkItem(_ => { try { w = Work(files, ghostly); } catch (Exception e) { wrong = e; } done = true; });
				while (!done) yield return null;
				if (Time.realtimeSinceStartup - from > 3f) Debug.Log("[CUSTOM ISLANDS] " + name + "'s pictures took " + (Time.realtimeSinceStartup - from).ToString("0.0") + " s to unpack (a busy computer)");
				if (w == null) { l.Failed = true; Debug.LogError("[CUSTOM ISLANDS] The monster " + name + "'s model can't be read: " + wrong); continue; }
				l.Shape = w.Shape; l.Boxes = w.Boxes;
				Timed(name + " mesh", () => l.Mesh = MeshOf(name, w.Shape)); yield return null;
				Texture2D c = null, n2 = null, shine = null, glow = null;
				Timed(name + " colours", () => c = w.Clear != null ? Clear(name + "_c", w) : Picture(name + "_c", w.Colours, TextureFormat.DXT1, w.ColoursPacked, false)); yield return null;
				Timed(name + " bumps", () => n2 = Picture(name + "_n", w.Bumps, TextureFormat.BC5, w.BumpsPacked, true)); yield return null;
				Timed(name + " shine", () => { shine = new Texture2D(w.ShineW, w.ShineH, TextureFormat.RGBA32, true, true) { name = "CI_" + name + "_shine", filterMode = FilterMode.Trilinear }; shine.SetPixels32(w.Shine); shine.Apply(true, true); }); yield return null;
				if (w.Glow != null) { Timed(name + " glow", () => glow = w.GlowPacked == null ? Whole(name + "_glow", w.Glow) : Picture(name + "_glow", w.Glow, TextureFormat.DXT1, w.GlowPacked, false)); yield return null; }
				Timed(name + " material", () => l.Material = w.Clear != null && glass ? GhostSkin.Make(name, c, n2, shine, glow, out l.Front) : w.Clear != null ? GhostSkin.Make(name, c, n2, shine, glow, out l.Front, out l.Glow) : MaterialOf(name, c, n2, shine, glow));
				if (glass && w.Clear != null) Glass(l);
				foreach (Texture t in new Texture[] { c, n2, shine, glow }) if (t != null) l.Pictures.Add(t);
				l.Ready = true;
				yield return null;
			}
			running--;
		}

		/// <summary>A trophy's or decoration's glass or steam (Trophies): seen through as its picture says, its far side too, and drawn after the sea.</summary>
		static void Glass(Look l)
		{
			if (l.Front != null) { UnityEngine.Object.Destroy(l.Front); l.Front = null; }
			if (l.Material == null) return; l.Material.color = Color.white; l.Material.renderQueue = UpgradeParts.OverSea; if (l.Material.HasProperty("_GlossMapScale")) l.Material.SetFloat("_GlossMapScale", 0.92f);
		}

		static void Timed(string what, Action step)
		{
			var w = System.Diagnostics.Stopwatch.StartNew();
			try { step(); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] Monster model, " + what + ": " + e); }
			float ms = (float)w.Elapsed.TotalMilliseconds;
			if (ms > LongestStep) { LongestStep = ms; LongestWhat = what; }
		}

		/// <summary>What the other thread made of a monster's files: ready for the graphics card.</summary>
		sealed class Worked
		{
			public MonsterShape Shape; public List<KeyValuePair<int, Bounds>> Boxes; public MonsterPictures.Pixels Colours, Bumps, Glow; public byte[] ColoursPacked, BumpsPacked, GlowPacked; public Color32[] Shine; public int ShineW, ShineH;
			/// <summary>A ghost: how much of it is there, pixel by pixel, packed with its colours.</summary>
			public byte[] Clear;
		}

		/// <summary>Not on the main thread. The small picture holds metal, glow and gloss in its three colours: Unity's shader wants
		/// metal with gloss in the alpha, and the glow as a picture of its own, in the monster's own colour there.</summary>
		static Worked Work(byte[][] files, bool ghostly)
		{
			var w = new Worked(); using (var s = new DeflateStream(new MemoryStream(files[0]), CompressionMode.Decompress)) w.Shape = MonsterShape.Read(s); w.Boxes = BoxesOf(w.Shape);
			w.Colours = MonsterPictures.Read(files[1]); w.ColoursPacked = MonsterPictures.Pack(w.Colours, false); w.Bumps = MonsterPictures.Read(files[2]); w.BumpsPacked = MonsterPictures.Pack(w.Bumps, true);
			MonsterPictures.Pixels m = MonsterPictures.Read(files[3]), small = w.Colours; while (small.W > m.W) small = MonsterPictures.Half(small);
			w.ShineW = m.W; w.ShineH = m.H; w.Shine = new Color32[m.W * m.H]; var g = new byte[m.Rgb.Length]; bool any = false;
			for (int i = 0, k = 0; k < g.Length; i++, k += 3)
			{
				byte metal = ghostly ? (byte)0 : m.Rgb[k], e = m.Rgb[k + 1]; w.Shine[i] = new Color32(metal, metal, metal, m.Rgb[k + 2]); if (e < 12) continue;
				any |= e > 40; for (int c = 0; c < 3; c++) g[k + c] = (byte)(small.Rgb[k + c] * e / 255);
			}
			if (ghostly) { w.Glow = Shimmer(w.Colours, m); w.Clear = MonsterPictures.PackClear(w.Colours, w.ColoursPacked, m); return w; }
			if (any) { w.Glow = new MonsterPictures.Pixels { W = m.W, H = m.H, Rgb = g }; w.GlowPacked = MonsterPictures.Pack(w.Glow, false); }
			return w;
		}

		/// <summary>A ghost's own pale light, as fine as its cloth: most of it is so dark that packed small it broke up into green and pink patches, so it is kept whole.</summary>
		static MonsterPictures.Pixels Shimmer(MonsterPictures.Pixels colours, MonsterPictures.Pixels m)
		{
			MonsterPictures.Pixels s = MonsterPictures.Half(colours); while (s.W > 512) s = MonsterPictures.Half(s);
			var g = new byte[s.Rgb.Length]; var much = new float[256]; for (int i = 0; i < 256; i++) much[i] = Mathf.Pow(i / 255f, 0.8f);
			for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++)
			{
				float u = Mathf.Clamp((x + 0.5f) * m.W / s.W - 0.5f, 0f, m.W - 1.001f), v = Mathf.Clamp((y + 0.5f) * m.H / s.H - 0.5f, 0f, m.H - 1.001f), e = 0f; int i = (int)u, j = (int)v; u -= i; v -= j;
				for (int c = 0; c < 4; c++) { int k = ((j + (c >> 1)) * m.W + i + (c & 1)) * 3; e += much[m.Rgb[k + 1]] * (255 - m.Rgb[k]) / 255f * ((c & 1) == 0 ? 1f - u : u) * (c < 2 ? 1f - v : v); }
				int o = (y * s.W + x) * 3; for (int c = 0; c < 3; c++) g[o + c] = (byte)(s.Rgb[o + c] * e + 0.5f);
			}
			return new MonsterPictures.Pixels { W = s.W, H = s.H, Rgb = g };
		}

		static Texture2D Clear(string name, Worked w)
		{
			var t = new Texture2D(w.Colours.W, w.Colours.H, TextureFormat.DXT5, true, false) { name = "CI_" + name, anisoLevel = 4, filterMode = FilterMode.Trilinear }; t.LoadRawTextureData(w.Clear); t.Apply(false, true); return t;
		}

		static Texture2D Whole(string name, MonsterPictures.Pixels p)
		{
			var t = new Texture2D(p.W, p.H, TextureFormat.RGBA32, true, false) { name = "CI_" + name, anisoLevel = 4, filterMode = FilterMode.Trilinear }; var px = new Color32[p.W * p.H]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(p.Rgb[i * 3], p.Rgb[i * 3 + 1], p.Rgb[i * 3 + 2], 255); t.SetPixels32(px); t.Apply(true, true); return t;
		}

		static Texture2D Picture(string name, MonsterPictures.Pixels p, TextureFormat format, byte[] packed, bool linear)
		{
			bool can = SystemInfo.SupportsTextureFormat(format); var t = new Texture2D(p.W, p.H, can ? format : TextureFormat.RGB24, true, linear) { name = "CI_" + name, anisoLevel = 4, filterMode = FilterMode.Trilinear };
			if (can) { t.LoadRawTextureData(packed); t.Apply(false, true); }
			else { var px = new Color32[p.W * p.H]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(p.Rgb[i * 3], p.Rgb[i * 3 + 1], p.Rgb[i * 3 + 2], 255); t.SetPixels32(px); t.Apply(true, true); }
			return t;
		}

		/// <summary>Dev tests (pictures of one animal): its skin once more at full size, whatever the game's texture quality is - that leaves pictures without smaller copies alone. Whoever asks destroys all of it.</summary>
		internal static IEnumerator Sharp(string name, Action<Material, List<Texture>> done)
		{
			string[] ends = { ".mon", "_c.jpg", "_n.jpg", "_m.jpg" }; byte[][] files = ends.Select(e => RaftIslands.ModFile(Folder + "/" + name + e)).ToArray(); Worked w = null; bool read = false;
			ThreadPool.QueueUserWorkItem(_ => { try { w = Work(files, false); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] " + name + " sharp: " + e); } read = true; }); while (!read) yield return null;
			if (w == null) { done(null, new List<Texture>()); yield break; }
			Func<MonsterPictures.Pixels, byte[], TextureFormat, bool, Texture2D> one = (p, packed, format, linear) => { var top = new byte[p.W / 4 * (p.H / 4) * (format == TextureFormat.DXT1 ? 8 : 16)]; Array.Copy(packed, top, top.Length); var t = new Texture2D(p.W, p.H, format, false, linear) { name = "CI_Sharp", anisoLevel = 4, filterMode = FilterMode.Bilinear }; t.LoadRawTextureData(top); t.Apply(false, true); return t; };
			var all = new List<Texture>(); Texture2D c = one(w.Colours, w.ColoursPacked, TextureFormat.DXT1, false), n = one(w.Bumps, w.BumpsPacked, TextureFormat.BC5, true), glow = w.Glow != null && w.GlowPacked != null ? one(w.Glow, w.GlowPacked, TextureFormat.DXT1, false) : null;
			var shine = new Texture2D(w.ShineW, w.ShineH, TextureFormat.RGBA32, false, true) { name = "CI_Sharp" }; shine.SetPixels32(w.Shine); shine.Apply(false, true); foreach (Texture t in new Texture[] { c, n, shine, glow }) if (t != null) all.Add(t);
			done(MaterialOf("Sharp", c, n, shine, glow), all);
		}

		static Material MaterialOf(string name, Texture c, Texture n, Texture shine, Texture glow)
		{
			var m = new Material(Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse")) { name = "CI_" + name, mainTexture = c, color = Color.white };
			if (n != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
			if (shine != null && m.HasProperty("_MetallicGlossMap")) { m.SetTexture("_MetallicGlossMap", shine); m.EnableKeyword("_METALLICGLOSSMAP"); m.SetFloat("_GlossMapScale", 0.85f); }
			else if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);
			if (glow != null && m.HasProperty("_EmissionMap")) { m.SetTexture("_EmissionMap", glow); m.SetColor("_EmissionColor", Color.white * 1.6f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
			return m;
		}

		static Mesh MeshOf(string name, MonsterShape s)
		{
			int c = s.Points.Length; var mesh = new Mesh { name = "CI_" + name }; var uv = new Vector2[c]; var tan = new Vector4[c]; var w = new BoneWeight[c];
			for (int i = 0; i < c; i++)
			{
				int k = 4 * i; uv[i] = new Vector2(s.Uv[2 * i], s.Uv[2 * i + 1]); tan[i] = new Vector4(s.Tangents[k], s.Tangents[k + 1], s.Tangents[k + 2], s.Tangents[k + 3]);
				w[i] = new BoneWeight { boneIndex0 = s.Bones[k], boneIndex1 = s.Bones[k + 1], boneIndex2 = s.Bones[k + 2], boneIndex3 = s.Bones[k + 3], weight0 = s.Weights[k], weight1 = s.Weights[k + 1], weight2 = s.Weights[k + 2], weight3 = s.Weights[k + 3] };
			}
			mesh.vertices = s.Points; mesh.normals = s.Normals; mesh.tangents = tan; mesh.uv = uv; mesh.boneWeights = w; mesh.triangles = s.Triangles;
			mesh.bindposes = s.Binds.Select(b => Matrix4x4.Translate(-b)).ToArray();
			var box = new Bounds(); box.SetMinMax(s.Min, s.Min + s.Size); mesh.bounds = box;
			return mesh;
		}

		/// <summary>A box round what hangs on each joint: its middle nine tenths, small things left out (feelers, spikes).</summary>
		static List<KeyValuePair<int, Bounds>> BoxesOf(MonsterShape s)
		{
			int n = s.Joints.Length; var of = new List<Vector3>[n];
			for (int i = 0; i < s.Points.Length; i++) { int b = s.Bones[4 * i]; if (of[b] == null) of[b] = new List<Vector3>(); of[b].Add(s.Points[i] - s.Binds[b]); }
			var boxes = new List<KeyValuePair<int, Bounds>>(); float all = s.Size.x * s.Size.y * s.Size.z;
			for (int j = 0; j < n; j++)
			{
				if (of[j] == null || of[j].Count < 24) continue;
				Vector3 lo = Vector3.zero, hi = Vector3.zero;
				for (int a = 0; a < 3; a++) { List<float> v = of[j].Select(p => p[a]).OrderBy(x => x).ToList(); lo[a] = v[(int)(v.Count * 0.04f)]; hi[a] = v[Mathf.Min(v.Count - 1, (int)(v.Count * 0.96f))]; }
				Vector3 size = hi - lo; if (size.x * size.y * size.z < 0.0004f && size.magnitude < 0.22f) continue;
				boxes.Add(new KeyValuePair<int, Bounds>(j, new Bounds((lo + hi) / 2f, new Vector3(Mathf.Max(size.x, 0.06f), Mathf.Max(size.y, 0.06f), Mathf.Max(size.z, 0.06f)))));
			}
			// (the biggest 24: a long crawler's 40 legs don't each need one)
			return boxes.OrderByDescending(b => b.Value.size.x * b.Value.size.y * b.Value.size.z).Take(24).ToList();
		}

		/// <summary>Editor: loads all the models, then puts them into the object list in the markers' places.</summary>
		public static IEnumerator LoadAll(Action<string> each)
		{
			foreach (string k in MonsterKinds.All.Select(x => x.Name).Concat(PetKinds.All.Where(x => x.Made).Select(x => x.Name)))
			{
				Look l = Want(k);
				while (!l.Ready && !l.Failed) yield return null;
				if (l.Ready && each != null) try { each(k); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The picture of the " + k + ": " + e.Message); }
			}
		}
	}

	/// <summary>A monster, or an animal for the raft, standing still, for the editor: takes its marker's place once the model is loaded.</summary>
	public sealed class MonsterStatue : MonoBehaviour
	{
		public string Monster;
		public bool Shown { get { return transform.Find("Model") != null; } }
		void Update() { if (Show(true)) enabled = false; }

		/// <summary>Puts the model in the marker's place, if it is loaded (load: asks for it). True: nothing more to do.</summary>
		public bool Show(bool load)
		{
			if (Shown || MonsterKinds.Of(Monster) == null && PetKinds.Of(Monster) == null) return true;
			if (!load && !MonsterLooks.Loaded(Monster)) return false;
			MonsterLooks.Look l = MonsterLooks.Want(Monster); if (!l.Ready) return l.Failed;
			Transform marker = transform.Find("Marker"); if (marker != null) { marker.gameObject.SetActive(false); marker.name = "Gone"; if (Application.isPlaying) Destroy(marker.gameObject); }
			var go = new GameObject("Model"); go.layer = gameObject.layer; go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = l.Mesh; l.PutOn(go.AddComponent<MeshRenderer>());
			BoxCollider box = go.AddComponent<BoxCollider>(); box.center = l.Mesh.bounds.center; box.size = l.Mesh.bounds.size;
			return true;
		}
	}
}
