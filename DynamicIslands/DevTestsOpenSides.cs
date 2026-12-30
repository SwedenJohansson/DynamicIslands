using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// Dev test (12-29, item 626): CIOpenSides finds the pieces that are open on a side, whatever their shape (Raft's kitchen
	/// counters have no back: free on a floor you looked through them). A closed thing has the same outline from the front and,
	/// mirrored, from behind; what is drawn from one side only is missing in the other's outline.
	/// </summary>
	public static partial class DevTests
	{
		const int OpenPx = 64;

		[ConsoleCommand(name: "CIOpenSides", docs: "Dev, anywhere: the pieces named in a text file (one name per line, in Mods\\DynamicIslands) that are open on a side - seen from one side and not from the opposite one. CIOpenSides <file> [part-of-parts, 1-3] [least percent, 5]. Results in opensides_<part>.txt: name | size | open side (the piece's own axes) and percent.")]
		public static void OpenSidesCommand(string[] args) { StartTest(OpenSidesRoutine(args)); }

		static IEnumerator OpenSidesRoutine(string[] args)
		{
			string folder = Path.GetDirectoryName(IslandSpawner.PathFor("x"));
			string file = args != null && args.Length > 0 ? Path.Combine(folder, args[0]) : null;
			if (file == null || !File.Exists(file)) { Fail("open sides: no list " + file); yield break; }
			int part = 0, parts = 1;
			if (args.Length > 1) { string[] p = args[1].Split('/', '-'); part = int.Parse(p[0]) - 1; parts = int.Parse(p[1]); }
			int least = args.Length > 2 ? int.Parse(args[2]) : 5;
			List<string> names = File.ReadAllLines(file).Select(l => l.Trim()).Where((l, i) => l.Length > 0 && i % parts == part).ToList();
			var camGo = new GameObject("CI open sides camera");
			Camera cam = camGo.AddComponent<Camera>();
			cam.enabled = false; cam.orthographic = true; cam.cullingMask = 1 << SideLayer; cam.clearFlags = CameraClearFlags.SolidColor;
			cam.backgroundColor = new Color(1f, 0f, 1f, 1f); cam.nearClipPlane = 0.01f;
			var rt = new RenderTexture(OpenPx, OpenPx, 16, RenderTextureFormat.ARGB32);
			var tex = new Texture2D(OpenPx, OpenPx, TextureFormat.RGBA32, false);
			cam.targetTexture = rt;
			var dirs = new List<Vector3>();
			foreach (var d in new[] { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1), new Vector3(1, 1, 0), new Vector3(1, -1, 0), new Vector3(0, 1, 1), new Vector3(0, 1, -1) }) dirs.Add(d.normalized);
			var lines = new List<string>();
			int looked = 0, none = 0, open = 0;
			Vector3 at = new Vector3(0f, 3000f, 0f);
			for (int from = 0; from < names.Count; from += 60)
			{
				List<string> some = names.Skip(from).Take(60).ToList();
				yield return PlaceableCatalog.EnsureLoaded(some);
				foreach (string name in some)
				{
					GameObject go = null;
					try { go = PlaceableCatalog.Spawn(name, null); } catch (Exception ex) { Log("  open sides: " + name + ": " + ex.Message); }
					if (go == null) { none++; continue; }
					CaveBacks.Add(go, name); // (as an island gets it: 12-29)
					go.transform.position = at;
					go.transform.rotation = Quaternion.identity;
					foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>()) g.ForceLOD(0);
					yield return null;
					Bounds? b = null;
					foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
					{
						if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer) || r.name == ContentCatalog.MarkerOnly) continue;
						r.gameObject.layer = SideLayer;
						if (!b.HasValue) b = r.bounds; else { Bounds s = b.Value; s.Encapsulate(r.bounds); b = s; }
					}
					if (!b.HasValue) { none++; UnityEngine.Object.Destroy(go); continue; }
					looked++;
					float half = b.Value.extents.magnitude;
					cam.orthographicSize = half * 1.03f;
					cam.farClipPlane = half * 2f + 2f;
					var found = new List<KeyValuePair<int, string>>();
					foreach (Vector3 dir in dirs)
					{
						Vector3 up = Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up;
						bool[] a = OpenOutline(cam, rt, tex, b.Value.center, dir, up, half), c = OpenOutline(cam, rt, tex, b.Value.center, -dir, up, half);
						// (the opposite view has left and right swapped)
						var m = new bool[c.Length];
						for (int y = 0; y < OpenPx; y++) for (int x = 0; x < OpenPx; x++) m[y * OpenPx + x] = c[y * OpenPx + OpenPx - 1 - x];
						int all = 0;
						for (int i = 0; i < a.Length; i++) if (a[i] || m[i]) all++;
						if (all < 40) continue;
						int fromNeg = OpenMissing(a, m) * 100 / all, fromPos = OpenMissing(m, a) * 100 / all;
						if (fromPos >= least) found.Add(new KeyValuePair<int, string>(fromPos, OpenAxis(dir)));
						if (fromNeg >= least) found.Add(new KeyValuePair<int, string>(fromNeg, OpenAxis(-dir)));
					}
					if (found.Count > 0)
					{
						open++;
						Vector3 s = b.Value.size, mid = b.Value.center - at;
						lines.Add(name + " | " + Num(Math.Round(s.x, 2)) + " " + Num(Math.Round(s.y, 2)) + " " + Num(Math.Round(s.z, 2)) + " | " + Num(Math.Round(mid.x, 2)) + " " + Num(Math.Round(mid.y, 2)) + " " + Num(Math.Round(mid.z, 2)) + " | " + string.Join("; ", found.OrderByDescending(f => f.Key).Select(f => f.Value + " " + f.Key).ToArray()));
					}
					UnityEngine.Object.Destroy(go);
				}
			}
			UnityEngine.Object.Destroy(camGo);
			rt.Release();
			File.WriteAllLines(Path.Combine(folder, "opensides_" + (part + 1) + ".txt"), lines.ToArray());
			Log((looked > 0 ? "PASS" : "FAIL") + ": open sides: " + looked + " pieces looked at, " + open + " open on a side, " + none + " with nothing to see");
		}

		[ConsoleCommand(name: "CIOpenInside", docs: "Dev, anywhere: the pieces named in a text file that you can look into: from beside or above, the nearest face there is one drawn from its other side only (a cabinet without side panels or worktop is open on both sides alike, so CIOpenSides misses it). CIOpenInside <file> [part-of-parts, 1-3] [least %, 5]; writes openinside_<part>.txt.")]
		public static void OpenInsideCommand(string[] args) { StartTest(OpenInsideRoutine(args)); }

		static Material OpenFlat(Color c, float cull)
		{
			Shader s = Shader.Find("Particles/Standard Unlit") ?? Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(x => x.name == "Particles/Standard Unlit");
			if (s == null) return null;
			var m = new Material(s) { color = c, renderQueue = 2000 };
			m.SetFloat("_Mode", 0f); m.SetFloat("_Cull", cull); m.SetFloat("_ZWrite", 1f);
			m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 0f);
			return m;
		}

		static IEnumerator OpenInsideRoutine(string[] args)
		{
			string folder = Path.GetDirectoryName(IslandSpawner.PathFor("x"));
			string file = args != null && args.Length > 0 ? Path.Combine(folder, args[0]) : null;
			if (file == null || !File.Exists(file)) { Fail("open inside: no list " + file); yield break; }
			int part = 0, parts = 1;
			if (args.Length > 1) { string[] p = args[1].Split('/', '-'); part = int.Parse(p[0]) - 1; parts = int.Parse(p[1]); }
			int least = args.Length > 2 ? int.Parse(args[2]) : 5;
			Material front = OpenFlat(Color.green, 2f), back = OpenFlat(Color.red, 1f);
			// (a back lies exactly on the face it closes: what is drawn last wins there, so the closed side is drawn last)
			if (front != null) front.renderQueue = 2001;
			if (front == null) { Fail("open inside: no shader with a cull switch"); yield break; }
			List<string> names = File.ReadAllLines(file).Select(l => l.Trim()).Where((l, i) => l.Length > 0 && i % parts == part).ToList();
			var camGo = new GameObject("CI open inside camera");
			Camera cam = camGo.AddComponent<Camera>();
			cam.enabled = false; cam.orthographic = true; cam.cullingMask = 1 << SideLayer; cam.clearFlags = CameraClearFlags.SolidColor;
			cam.backgroundColor = Color.blue; cam.nearClipPlane = 0.01f;
			var rt = new RenderTexture(OpenPx, OpenPx, 24, RenderTextureFormat.ARGB32);
			var tex = new Texture2D(OpenPx, OpenPx, TextureFormat.RGBA32, false);
			cam.targetTexture = rt;
			var dirs = new List<Vector3>();
			foreach (float y in new[] { 0f, 0.6f }) for (int k = 0; k < 8; k++) dirs.Add(new Vector3(Mathf.Sin(k * Mathf.PI / 4f), y, Mathf.Cos(k * Mathf.PI / 4f)).normalized);
			dirs.Add(Vector3.up);
			var lines = new List<string>();
			int looked = 0, none = 0, open = 0;
			Vector3 at = new Vector3(0f, 3000f, 0f);
			for (int from = 0; from < names.Count; from += 60)
			{
				List<string> some = names.Skip(from).Take(60).ToList();
				yield return PlaceableCatalog.EnsureLoaded(some);
				foreach (string name in some)
				{
					GameObject go = null;
					try { go = PlaceableCatalog.Spawn(name, null); } catch (Exception ex) { Log("  open inside: " + name + ": " + ex.Message); }
					if (go == null) { none++; continue; }
					CaveBacks.Add(go, name);
					go.transform.position = at; go.transform.rotation = Quaternion.identity;
					foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>()) g.ForceLOD(0);
					yield return null;
					Bounds? b = null;
					foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
					{
						MeshFilter mf = r.GetComponent<MeshFilter>();
						if (!r.enabled || !(r is MeshRenderer) || mf == null || mf.sharedMesh == null || r.name == ContentCatalog.MarkerOnly) continue;
						// (glass and leaves are drawn from both sides or see-through anyway)
						if (r.sharedMaterials.Any(x => x == null || x.renderQueue >= 2450)) continue;
						// (a back made of the piece's own mesh is drawn from inside only: its faces are the red ones, and closed)
						bool inside = r.sharedMaterials.Any(x => x.HasProperty("_Cull") && x.GetFloat("_Cull") == 1f);
						bool both = r.sharedMaterials.Any(x => x.HasProperty("_Cull") && x.GetFloat("_Cull") == 0f);
						for (int side = 0; side < 2; side++)
						{
							var c = new GameObject("CI side"); c.transform.SetParent(r.transform, false); c.layer = SideLayer;
							c.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
							Material use = side == 0 ? front : back;
							if (inside || both) { use = new Material(use) { renderQueue = 2001 }; use.color = Color.green; use.SetFloat("_Cull", side == 0 ? (inside ? 1f : 2f) : 1f); }
							c.AddComponent<MeshRenderer>().sharedMaterials = Enumerable.Repeat(use, mf.sharedMesh.subMeshCount).ToArray();
						}
						if (!b.HasValue) b = r.bounds; else { Bounds s = b.Value; s.Encapsulate(r.bounds); b = s; }
					}
					if (!b.HasValue) { none++; UnityEngine.Object.Destroy(go); continue; }
					looked++;
					float half = b.Value.extents.magnitude;
					cam.orthographicSize = half * 1.03f; cam.farClipPlane = half * 2f + 2f;
					var found = new List<KeyValuePair<int, string>>();
					foreach (Vector3 dir in dirs)
					{
						OpenOutline(cam, rt, tex, b.Value.center, dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up, half);
						int all = 0, red = 0;
						foreach (Color32 c in tex.GetPixels32()) { if (c.b > 128) continue; all++; if (c.r > c.g) red++; }
						if (all >= 40 && red * 100 / all >= least) found.Add(new KeyValuePair<int, string>(red * 100 / all, OpenAxis(dir)));
					}
					if (found.Count > 0)
					{
						open++;
						Vector3 s = b.Value.size;
						lines.Add(name + " | " + Num(Math.Round(s.x, 2)) + " " + Num(Math.Round(s.y, 2)) + " " + Num(Math.Round(s.z, 2)) + " | " + string.Join("; ", found.OrderByDescending(f => f.Key).Select(f => f.Value + " " + f.Key).ToArray()));
					}
					UnityEngine.Object.Destroy(go);
				}
			}
			UnityEngine.Object.Destroy(camGo);
			rt.Release();
			File.WriteAllLines(Path.Combine(folder, "openinside_" + (part + 1) + ".txt"), lines.ToArray());
			Log((looked > 0 ? "PASS" : "FAIL") + ": open inside: " + looked + " pieces looked at, " + open + " you can look into, " + none + " with nothing to see");
		}

		[ConsoleCommand(name: "CIOpenWhy", docs: "Dev, anywhere: why a piece got no back (CaveBacks): each part's mesh, how it reads back, its shader and cull switch. CIOpenWhy <piece,piece,...> (spaces as _); then the loaded shaders that have a cull switch.")]
		public static void OpenWhyCommand(string[] args) { StartTest(OpenWhyRoutine(args)); }

		static IEnumerator OpenWhyRoutine(string[] args)
		{
			List<string> names = string.Join(" ", args ?? new string[0]).Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
			yield return PlaceableCatalog.EnsureLoaded(names);
			foreach (string name in names)
			{
				GameObject go = PlaceableCatalog.Spawn(name, null);
				if (go == null) { Log("  WHY " + name + ": not there"); continue; }
				go.transform.position = new Vector3(0f, 3000f, 0f);
				CaveBacks.Add(go, name);
				yield return null;
				foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
				{
					if (r.name == CaveBacks.Name) continue;
					MeshFilter mf = r.GetComponent<MeshFilter>();
					Mesh m = mf != null ? mf.sharedMesh : r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : null;
					string read = "no mesh";
					if (m != null)
					{
						try
						{
							int st = m.GetVertexAttributeStream(UnityEngine.Rendering.VertexAttribute.Position);
							using (GraphicsBuffer g = m.GetVertexBuffer(st))
							{
								var raw = new byte[g.count * g.stride]; g.GetData(raw);
								read = m.vertexCount + " pts, " + m.vertexBufferCount + " streams, " + g.count + "x" + g.stride + ", " + (raw.Any(x => x != 0) ? "reads" : "ALL ZERO") + ", target " + m.vertexBufferTarget;
								// the lowest 1.6 m in the piece's own frame (a base's size, for a body or plate of our own)
								int po = m.GetVertexAttributeOffset(UnityEngine.Rendering.VertexAttribute.Position);
								var low = Enumerable.Range(0, g.count).Select(v => go.transform.InverseTransformPoint(r.transform.TransformPoint(new Vector3(BitConverter.ToSingle(raw, v * g.stride + po),
									BitConverter.ToSingle(raw, v * g.stride + po + 4), BitConverter.ToSingle(raw, v * g.stride + po + 8))))).Where(q => q.y < 1.6f).ToList();
								if (low.Count > 0)
								{
									float zb = low.Min(q => q.z), zf = low.Max(q => q.z);
									Log("  LOW " + name + " / " + r.name + ": x " + low.Min(q => q.x).ToString("0.000") + ".." + low.Max(q => q.x).ToString("0.000") + " y " + low.Min(q => q.y).ToString("0.000") + ".." + low.Max(q => q.y).ToString("0.000")
										+ " z " + zb.ToString("0.000") + ".." + zf.ToString("0.000") + "; at the back: " + string.Join(" ", low.Where(q => q.z < zb + 0.06f).Select(q => q.x.ToString("0.00") + "," + q.y.ToString("0.00") + "," + q.z.ToString("0.00")).Distinct().Take(40).ToArray()));
								}
							}
						}
						catch (Exception e) { read = "error " + e.Message; }
					}
					Log("  WHY " + name + " / " + r.name + " " + r.GetType().Name + ": mesh " + (m != null ? m.name + (m.isReadable ? " readable" : "") : "-") + ", " + read + (r.isPartOfStaticBatch ? ", batched" : "") + ", back " + (r.transform.Find(CaveBacks.Name) != null)
						+ ", " + string.Join(" + ", r.sharedMaterials.Select(x => x == null ? "none" : x.shader.name + " q" + x.renderQueue + (x.HasProperty("_Cull") ? " cull " + x.GetFloat("_Cull") : "")).ToArray()));
				}
				UnityEngine.Object.Destroy(go);
			}
			foreach (Shader s in Resources.FindObjectsOfTypeAll<Shader>())
				for (int i = 0; i < s.GetPropertyCount(); i++)
					if (s.GetPropertyName(i).IndexOf("cull", StringComparison.OrdinalIgnoreCase) >= 0 || s.GetPropertyName(i).IndexOf("side", StringComparison.OrdinalIgnoreCase) >= 0) Log("  CULLSHADER " + s.name + " " + s.GetPropertyName(i) + (s.isSupported ? "" : " (not supported)"));
			Log("PASS: open why");
		}

		static string OpenAxis(Vector3 d) { return Math.Sign(Math.Round(d.x, 1)) + "," + Math.Sign(Math.Round(d.y, 1)) + "," + Math.Sign(Math.Round(d.z, 1)); }

		/// <summary>Pixels of the one outline with none of the other's on or next to them.</summary>
		static int OpenMissing(bool[] one, bool[] other)
		{
			int n = 0;
			for (int y = 0; y < OpenPx; y++)
				for (int x = 0; x < OpenPx; x++)
				{
					if (!one[y * OpenPx + x]) continue;
					bool near = false;
					for (int dy = -1; dy <= 1 && !near; dy++)
						for (int dx = -1; dx <= 1 && !near; dx++)
						{
							int u = x + dx, v = y + dy;
							near = u >= 0 && v >= 0 && u < OpenPx && v < OpenPx && other[v * OpenPx + u];
						}
					if (!near) n++;
				}
			return n;
		}

		static bool[] OpenOutline(Camera cam, RenderTexture rt, Texture2D tex, Vector3 centre, Vector3 dir, Vector3 up, float half)
		{
			cam.transform.position = centre + dir * (half + 1f);
			cam.transform.rotation = Quaternion.LookRotation(-dir, up);
			cam.Render();
			RenderTexture old = RenderTexture.active;
			RenderTexture.active = rt;
			tex.ReadPixels(new Rect(0, 0, OpenPx, OpenPx), 0, 0);
			tex.Apply();
			RenderTexture.active = old;
			return tex.GetPixels32().Select(c => !(c.r > 240 && c.g < 15 && c.b > 240)).ToArray();
		}
	}
}
