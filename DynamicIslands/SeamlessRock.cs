using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A rock's look that can be laid side by side without a line. Raft's big rocks have pictures painted for one rock; on a cave's hill
	/// (CaveMountain) such a picture repeats every 14 m, and where one ended and the next began straight lines ran over the rock, up, down
	/// and across (12-31, Altitude Market's and Biome Seven's bear caves). Each picture is mixed near its edges with itself moved by half,
	/// first across, then up. Done once for each rock look, beside the game; until then the rock wears Raft's own.
	/// </summary>
	public static class SeamlessRock
	{
		sealed class Made { public Material Own; public int Limit; public bool Busy; public readonly List<RenderTexture> Pictures = new List<RenderTexture>(); }

		static readonly Dictionary<Material, Made> made = new Dictionary<Material, Made>();

		/// <summary>How much of a picture's side its edge is mixed over (each edge).</summary>
		internal const float Edge = 0.16f;
		/// <summary>Tests: pictures made, and how unlike their two edges are at most (0-1; before, after).</summary>
		internal static int Count;
		internal static float WorstBefore, WorstAfter;

		/// <summary>Tests: Raft's own rock as it is (to compare).</summary>
		internal static bool AsRafts;

		/// <summary>The look to wear for a rock of this look (shared by all caves that ask).</summary>
		public static Material For(Material rock)
		{
			if (AsRafts || rock == null || DynamicIslands.instance == null || !SystemInfo.supportsAsyncGPUReadback) return rock;
			Made m;
			// (made at a lower texture quality than now: made anew)
			if (made.TryGetValue(rock, out m) && m.Own != null)
			{
				if (QualitySettings.masterTextureLimit < m.Limit) { m.Limit = QualitySettings.masterTextureLimit; DynamicIslands.instance.StartCoroutine(Make(rock, m)); }
				return m.Own;
			}
			made[rock] = m = new Made { Own = new Material(rock) { name = rock.name, hideFlags = HideFlags.DontUnloadUnusedAsset }, Limit = QualitySettings.masterTextureLimit };
			DynamicIslands.instance.StartCoroutine(Make(rock, m));
			return m.Own;
		}

		/// <summary>Whether a look handed out by For has its pictures (true for any other look).</summary>
		public static bool Ready(Material own)
		{
			foreach (Made m in made.Values) if (m.Own == own) return !m.Busy;
			return true;
		}

		/// <summary>Whether a rock's look can be laid over a hill: made of pictures that repeat. Raft's small rocks and round boulders wear one
		/// sheet of cut-out pieces each; over a hill it stood there as boxes, corners and smooth plates (Altitude Market 12-31).</summary>
		public static bool Repeats(Material rock) { return rock != null && (rock.HasProperty("_RockDiffuse") || rock.HasProperty("_SideDiffuse")); }

		static IEnumerator Make(Material rock, Made m)
		{
			m.Busy = true;
			IEnumerator e = MakeSteps(rock, m);
			while (true)
			{
				bool more = false;
				try { more = e.MoveNext(); }
				catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Rock without lines: " + x.Message); }
				if (!more) break;
				yield return e.Current;
			}
			m.Busy = false;
		}

		static IEnumerator MakeSteps(Material rock, Made m)
		{
			var old = new List<RenderTexture>(m.Pictures);
			m.Pictures.Clear();
			foreach (string p in rock.GetTexturePropertyNames())
			{
				if (rock == null || m.Own == null) yield break;
				var from = rock.GetTexture(p) as Texture2D;
				// (its large relief is baked for Raft's own big rocks: a sheet of cut-out pieces. Laid over a hill, the pieces' edges stood in
				// the rock as straight lines and boxes, and flecks of the ground's look ended there - Biome Seven, Camp Blackwater 12-31.
				// The rock's own small relief is made to repeat: laid large, in its place)
				if (p == CaveTool.MainNormal && from != null)
					foreach (string own in new[] { "_RockNormal", "_SideNormal" }) // (Balboa's rocks, Caravan Town's and Tangaroa's)
						if (rock.HasProperty(own) && rock.GetTexture(own) is Texture2D) { from = (Texture2D)rock.GetTexture(own); break; }
				if (from == null || from.width < 128 || from.height < 128) continue;
				bool linear = !from.isDataSRGB;
				int w = from.width, h = from.height;
				RenderTextureReadWrite kind = linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB;
				RenderTexture was = RenderTexture.active, flat = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, kind);
				Graphics.Blit(from, flat);
				RenderTexture.active = was;
				AsyncGPUReadbackRequest q = AsyncGPUReadback.Request(flat, 0, TextureFormat.RGBA32);
				while (!q.done) yield return null;
				RenderTexture.ReleaseTemporary(flat);
				if (q.hasError) { Debug.LogWarning("[CUSTOM ISLANDS] Rock without lines: " + from.name + " could not be read"); continue; }
				var pix = new Color32[w * h];
				q.GetData<Color32>().CopyTo(pix);
				// (the light edges of one certain boulder: over a hill a net of pale lines - Altitude Market 12-31. Even, as the most of it is)
				if (p == "_EdgeMask") { Color32 most = Middle(pix); w = h = 128; pix = new Color32[w * h]; for (int i = 0; i < pix.Length; i++) pix[i] = most; }
				Color32[] done = null; float a = 0f, b = 0f;
				Task t = Task.Run(() => { done = Seamless(pix, w, h); a = Unlike(pix, w, h); b = Unlike(done, w, h); });
				while (!t.IsCompleted) yield return null;
				if (t.IsFaulted || done == null) { Debug.LogWarning("[CUSTOM ISLANDS] Rock without lines: " + from.name + ": " + (t.Exception != null ? t.Exception.InnerException.Message : "")); continue; }
				var up = new Texture2D(w, h, TextureFormat.RGBA32, false, linear) { filterMode = FilterMode.Bilinear };
				up.SetPixels32(done);
				up.Apply(false, true);
				yield return null;
				// (a render texture: Raft's texture quality does not take its sharpest steps away a second time)
				var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, kind)
				{
					name = from.name + " (no lines)", useMipMap = true, autoGenerateMips = true, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear,
					anisoLevel = Mathf.Max(4, from.anisoLevel), hideFlags = HideFlags.DontUnloadUnusedAsset
				};
				if (!rt.Create() || m.Own == null) { UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(up); continue; }
				was = RenderTexture.active;
				Graphics.Blit(up, rt);
				RenderTexture.active = was;
				UnityEngine.Object.Destroy(up);
				m.Own.SetTexture(p, rt);
				m.Pictures.Add(rt);
				Count++; WorstBefore = Mathf.Max(WorstBefore, a); WorstAfter = Mathf.Max(WorstAfter, b);
				Debug.Log("[CUSTOM ISLANDS] Rock without lines: " + rock.name + "'s " + p + " (" + w + " x " + h + "), its edges unlike by " + (a * 100f).ToString("0.0") + " %, now " + (b * 100f).ToString("0.0"));
				yield return null;
			}
			foreach (RenderTexture r in old) if (r != null) { r.Release(); UnityEngine.Object.Destroy(r); }
		}

		/// <summary>The middle value of a picture, colour by colour.</summary>
		static Color32 Middle(Color32[] p)
		{
			var n = new int[4, 256]; int all = 0; var got = new byte[4];
			for (int i = 0; i < p.Length; i += 7) { n[0, p[i].r]++; n[1, p[i].g]++; n[2, p[i].b]++; n[3, p[i].a]++; all++; }
			for (int c = 0; c < 4; c++) { int sum = 0; for (int v = 0; v < 256; v++) { sum += n[c, v]; if (sum * 2 >= all) { got[c] = (byte)v; break; } } }
			return new Color32(got[0], got[1], got[2], got[3]);
		}

		/// <summary>How much of itself a point keeps, this far along a side (0-1): none on the edge.</summary>
		static float Keep(int i, int n)
		{
			float f = (i + 0.5f) / n, x = Mathf.Clamp01(Mathf.Min(f, 1f - f) / Edge);
			return x * x * (3f - 2f * x);
		}

		static Color32[] Seamless(Color32[] p, int w, int h)
		{
			var a = new Color32[p.Length]; var b = new Color32[p.Length];
			var kx = new float[w]; for (int x = 0; x < w; x++) kx[x] = Keep(x, w);
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++) a[y * w + x] = Mix(p[y * w + (x + w / 2) % w], p[y * w + x], kx[x]);
			for (int y = 0; y < h; y++)
			{
				float k = Keep(y, h);
				int o = (y + h / 2) % h;
				for (int x = 0; x < w; x++) b[y * w + x] = Mix(a[o * w + x], a[y * w + x], k);
			}
			return b;
		}

		static Color32 Mix(Color32 a, Color32 b, float k)
		{
			if (k >= 1f) return b;
			return new Color32((byte)(a.r + (b.r - a.r) * k + 0.5f), (byte)(a.g + (b.g - a.g) * k + 0.5f), (byte)(a.b + (b.b - a.b) * k + 0.5f), (byte)(a.a + (b.a - a.a) * k + 0.5f));
		}

		/// <summary>How unlike the first and the last row and column are (mean, 0-1).</summary>
		static float Unlike(Color32[] p, int w, int h)
		{
			float sum = 0f;
			for (int x = 0; x < w; x++) sum += Off(p[x], p[(h - 1) * w + x]);
			for (int y = 0; y < h; y++) sum += Off(p[y * w], p[y * w + w - 1]);
			return sum / (w + h);
		}

		static float Off(Color32 a, Color32 b) { return Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Max(Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a)))) / 255f; }
	}
}
