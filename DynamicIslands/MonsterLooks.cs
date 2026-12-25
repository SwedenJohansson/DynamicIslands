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
	/// The file is read on another thread; the mesh and the pictures are made on the main one, one a frame.
	/// </summary>
	public static class MonsterLooks
	{
		public const string Folder = "monsters";

		public sealed class Look
		{
			public string Name; public MonsterShape Shape; public Mesh Mesh; public Material Material; public bool Ready, Failed;
			/// <summary>The body's boxes: joint, middle and size in the sculpted pose (from the joint), for hits.</summary>
			public List<KeyValuePair<int, Bounds>> Boxes = new List<KeyValuePair<int, Bounds>>();
			internal readonly List<Texture> Pictures = new List<Texture>();
		}

		static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>();
		/// <summary>The longest a step of loading held the game up (ms), and what it was: for the tests.</summary>
		public static float LongestStep; public static string LongestWhat = "";

		/// <summary>A monster's look, asked for: loads it if it isn't there yet (Ready says when it is).</summary>
		public static Look Want(MonsterKind k) { return Want(k.Name); }
		/// <summary>The same by file name: also what they throw (PropBoulder, PropIce).</summary>
		public static Look Want(string name)
		{
			Look l;
			if (looks.TryGetValue(name, out l) && !(l.Ready && l.Mesh == null)) return l;
			l = looks[name] = new Look { Name = name };
			queue.Enqueue(l);
			if (!running && DynamicIslands.instance != null) { running = true; DynamicIslands.instance.StartCoroutine(Load()); }
			return l;
		}

		/// <summary>Whether a model is here already (doesn't ask for it).</summary>
		public static bool Loaded(string name) { Look l; return looks.TryGetValue(name, out l) && l.Ready && l.Mesh != null; }

		static readonly Queue<Look> queue = new Queue<Look>();
		static bool running;

		static IEnumerator Load()
		{
			while (queue.Count > 0)
			{
				Look l = queue.Dequeue(); string name = l.Name; byte[] file = null; MonsterShape shape = null; Exception wrong = null; bool done = false;
				try { file = RaftIslands.ModFile(Folder + "/" + name + ".mon"); } catch (Exception e) { wrong = e; }
				if (file == null || file.Length == 0) { l.Failed = true; Debug.LogError("[CUSTOM ISLANDS] " + name + " has no model in the mod" + (wrong != null ? ": " + wrong.Message : "")); continue; }
				ThreadPool.QueueUserWorkItem(_ =>
				{
					try { using (var s = new DeflateStream(new MemoryStream(file), CompressionMode.Decompress)) shape = MonsterShape.Read(s); l.Boxes = BoxesOf(shape); }
					catch (Exception e) { wrong = e; }
					done = true;
				});
				while (!done) yield return null;
				if (shape == null) { l.Failed = true; Debug.LogError("[CUSTOM ISLANDS] The monster " + name + "'s model can't be read: " + wrong); continue; }
				l.Shape = shape;
				Timed(name + " mesh", () => l.Mesh = MeshOf(name, shape));
				yield return null;
				Texture2D c = null, n = null, m = null;
				Timed(name + " colours", () => c = Picture(name + "_c.jpg", false, TextureFormat.DXT1)); yield return null;
				Timed(name + " bumps", () => n = Picture(name + "_n.jpg", true, TextureFormat.RGB24)); yield return null;
				Timed(name + " shine", () => m = Picture(name + "_m.jpg", true, TextureFormat.RGB24)); yield return null;
				Texture2D shine = null, glow = null;
				Timed(name + " shine map", () => Split(name, m, c, out shine, out glow)); yield return null;
				Timed(name + " material", () => l.Material = MaterialOf(name, c, n, shine, glow));
				foreach (Texture t in new Texture[] { c, n, shine, glow }) if (t != null) l.Pictures.Add(t);
				if (m != null) UnityEngine.Object.Destroy(m);
				l.Ready = true;
				yield return null;
			}
			running = false;
		}

		static void Timed(string what, Action step)
		{
			var w = System.Diagnostics.Stopwatch.StartNew();
			try { step(); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] Monster model, " + what + ": " + e); }
			float ms = (float)w.Elapsed.TotalMilliseconds;
			if (ms > LongestStep) { LongestStep = ms; LongestWhat = what; }
		}

		static Texture2D Picture(string file, bool linear, TextureFormat format)
		{
			byte[] b = RaftIslands.ModFile(Folder + "/" + file);
			if (b == null || b.Length == 0) { Debug.LogError("[CUSTOM ISLANDS] Missing in the mod: " + Folder + "/" + file); return null; }
			// (4 x 4 to start with: Unity makes no packed picture smaller than one block, and a packed one stays packed when the file is read in)
			Texture2D t;
			try { t = new Texture2D(4, 4, format, true, linear); } catch (UnityException) { t = new Texture2D(4, 4, TextureFormat.RGB24, true, linear); }
			t.name = "CI_" + Path.GetFileNameWithoutExtension(file);
			// (the shine picture stays readable: it is taken apart)
			t.LoadImage(b, !file.EndsWith("_m.jpg"));
			t.anisoLevel = 4; t.filterMode = FilterMode.Trilinear;
			return t;
		}

		/// <summary>The small picture holds metal, glow and gloss in its three colours: Unity's shader wants metal with gloss in the
		/// alpha, and the glow as a picture of its own (white: it is coloured by the main picture's colour there, see MaterialOf).</summary>
		static void Split(string name, Texture2D m, Texture2D c, out Texture2D shine, out Texture2D glow)
		{
			shine = glow = null; if (m == null) return;
			Color32[] px = m.GetPixels32(); var a = new Color32[px.Length]; var g = new Color32[px.Length]; bool any = false;
			for (int i = 0; i < px.Length; i++) { a[i] = new Color32(px[i].r, px[i].r, px[i].r, px[i].b); byte e = px[i].g < 12 ? (byte)0 : px[i].g; any |= e > 40; g[i] = new Color32(e, e, e, 255); }
			shine = new Texture2D(m.width, m.height, TextureFormat.RGBA32, true, true) { name = "CI_" + name + "_shine" }; shine.SetPixels32(a); shine.Apply(true, true);
			if (!any) return;
			// the glow in the monster's own colour there: the colour picture, drawn small, times the glow
			if (c != null)
			{
				RenderTexture rt = RenderTexture.GetTemporary(m.width, m.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), was = RenderTexture.active;
				Graphics.Blit(c, rt); RenderTexture.active = rt;
				var small = new Texture2D(m.width, m.height, TextureFormat.RGB24, false); small.ReadPixels(new Rect(0, 0, m.width, m.height), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
				Color32[] cp = small.GetPixels32(); UnityEngine.Object.Destroy(small);
				for (int i = 0; i < g.Length; i++) { float e = g[i].r / 255f; g[i] = new Color32((byte)(cp[i].r * e), (byte)(cp[i].g * e), (byte)(cp[i].b * e), 255); }
			}
			glow = new Texture2D(m.width, m.height, TextureFormat.RGB24, true) { name = "CI_" + name + "_glow" }; glow.SetPixels32(g); glow.Apply(true, true);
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
		public static IEnumerator LoadAll(Action<MonsterKind> each)
		{
			foreach (MonsterKind k in MonsterKinds.All)
			{
				Look l = Want(k);
				while (!l.Ready && !l.Failed) yield return null;
				if (l.Ready && each != null) try { each(k); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The picture of the " + k.Label + ": " + e.Message); }
			}
		}
	}

	/// <summary>A monster standing still, for the editor: takes its marker's place once the model is loaded.</summary>
	public sealed class MonsterStatue : MonoBehaviour
	{
		public string Monster;
		public bool Shown { get { return transform.Find("Model") != null; } }
		void Update() { if (Show(true)) enabled = false; }

		/// <summary>Puts the model in the marker's place, if it is loaded (load: asks for it). True: nothing more to do.</summary>
		public bool Show(bool load)
		{
			MonsterKind k = MonsterKinds.Of(Monster); if (k == null || Shown) return true;
			if (!load && !MonsterLooks.Loaded(k.Name)) return false;
			MonsterLooks.Look l = MonsterLooks.Want(k); if (!l.Ready) return l.Failed;
			Transform marker = transform.Find("Marker"); if (marker != null) { marker.gameObject.SetActive(false); marker.name = "Gone"; if (Application.isPlaying) Destroy(marker.gameObject); }
			var go = new GameObject("Model"); go.layer = gameObject.layer; go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = l.Mesh; go.AddComponent<MeshRenderer>().sharedMaterial = l.Material;
			BoxCollider box = go.AddComponent<BoxCollider>(); box.center = l.Mesh.bounds.center; box.size = l.Mesh.bounds.size;
			return true;
		}
	}
}
