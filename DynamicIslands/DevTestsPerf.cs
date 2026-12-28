using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DynamicIslands
{
	/// <summary>
	/// CIPerf: where the mod's time goes in a world. For a while every method of the mod that runs by itself is timed -
	/// the Tick methods, the components' Update/LateUpdate/FixedUpdate/OnGUI, the coroutines' steps and (with "patches")
	/// the bodies of its Harmony patches - then taken off again. Each line: the method's own time (what it calls that is
	/// timed too is left out), calls, longest call, garbage made.
	/// </summary>
	public static class PerfTimer
	{
		sealed class Row { public string Name; public double Self, Peak; public long Calls, Bytes, PeakAt; }
		struct Open { public Row Row; public long Start, Bytes; public double Child; public long ChildBytes; }

		static readonly Dictionary<MethodBase, Row> rows = new Dictionary<MethodBase, Row>();
		static readonly Open[] stack = new Open[128];
		static int depth;
		static double frameMs;
		static readonly double toMs = 1000.0 / Stopwatch.Frequency;
		static int mainThread;
		public static bool Running;

		static void Prefix(MethodBase __originalMethod, out bool __state)
		{
			__state = false;
			if (!Running || depth >= stack.Length || System.Threading.Thread.CurrentThread.ManagedThreadId != mainThread) return;
			Row r;
			if (!rows.TryGetValue(__originalMethod, out r)) return;
			__state = true;
			stack[depth].Row = r;
			stack[depth].Child = 0;
			stack[depth].ChildBytes = 0;
			stack[depth].Bytes = GC.GetTotalMemory(false);
			stack[depth].Start = Stopwatch.GetTimestamp();
			depth++;
		}

		static void Finalizer(bool __state)
		{
			if (!__state || depth == 0) return;
			long end = Stopwatch.GetTimestamp();
			depth--;
			Open o = stack[depth];
			double all = (end - o.Start) * toMs, self = all - o.Child;
			// (a collection in between makes the difference negative: left out)
			long bytes = GC.GetTotalMemory(false) - o.Bytes, own = bytes - o.ChildBytes;
			o.Row.Self += self;
			o.Row.Calls++;
			if (self > o.Row.Peak) { o.Row.Peak = self; o.Row.PeakAt = Time.frameCount; }
			if (own > 0) o.Row.Bytes += own;
			if (depth > 0) { stack[depth - 1].Child += all; if (bytes > 0) stack[depth - 1].ChildBytes += bytes; }
			else frameMs += all;
		}

		/// <summary>The mod's time since the last call (the frame before's, asked once a frame).</summary>
		public static double TakeFrame() { double f = frameMs; frameMs = 0; return f; }

		static readonly string[] Messages = { "Update", "LateUpdate", "FixedUpdate", "OnGUI" };
		const BindingFlags Own = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

		static IEnumerable<MethodBase> Targets(bool patches, string only)
		{
			foreach (Type t in typeof(PerfTimer).Assembly.GetTypes())
			{
				if (t.ContainsGenericParameters || t == typeof(PerfTimer) || (t.FullName ?? "").Contains("DevTests")) continue;
				bool behaviour = typeof(MonoBehaviour).IsAssignableFrom(t);
				bool step = typeof(IEnumerator).IsAssignableFrom(t) && t.GetCustomAttribute<CompilerGeneratedAttribute>() != null;
				bool patch = patches && t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0;
				foreach (MethodInfo m in t.GetMethods(Own))
				{
					if (m.IsAbstract || m.ContainsGenericParameters || m.GetMethodBody() == null) continue;
					bool take = (behaviour && Messages.Contains(m.Name) && m.GetParameters().Length == 0)
						|| (m.IsStatic && m.Name.StartsWith("Tick"))
						|| (step && m.Name == "MoveNext" && t.DeclaringType != null && !(t.DeclaringType.FullName ?? "").Contains("DevTests"))
						|| (patch && (m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer"))
						|| (only != null && only.Split(',').Contains(t.Name + "." + m.Name));
					if (take) yield return m;
				}
			}
		}

		public static int Install(Harmony h, bool patches, string only)
		{
			rows.Clear(); depth = 0; frameMs = 0;
			mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
			var pre = new HarmonyMethod(typeof(PerfTimer).GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic)) { priority = Priority.First };
			var fin = new HarmonyMethod(typeof(PerfTimer).GetMethod("Finalizer", BindingFlags.Static | BindingFlags.NonPublic)) { priority = Priority.Last };
			int failed = 0;
			foreach (MethodBase m in Targets(patches, only).Distinct().ToList())
			{
				try
				{
					h.Patch(m, pre, null, null, fin);
					string type = m.DeclaringType.FullName.Replace("DynamicIslands.Editor.", "").Replace("DynamicIslands.", "");
					rows[m] = new Row { Name = type + "." + m.Name };
				}
				catch (Exception e) { failed++; if (failed < 4) Debug.Log("[CITEST] perf: " + m.DeclaringType + "." + m.Name + " not timed: " + e.Message); }
			}
			return rows.Count;
		}

		public static IEnumerable<string> Lines(int frames, int top)
		{
			var inv = CultureInfo.InvariantCulture;
			foreach (Row r in rows.Values.Where(r => r.Calls > 0).OrderByDescending(r => r.Self).Take(top))
				yield return string.Format(inv, "PERF {0,-58} {1,9:F1} ms {2,8:F4}/frame  calls {3,7}  peak {4,8:F2}  {5,8:F1} KB", r.Name, r.Self, r.Self / frames, r.Calls, r.Peak, r.Bytes / 1024.0);
			foreach (Row r in rows.Values.Where(r => r.Peak >= 2.0).OrderByDescending(r => r.Peak).Take(12))
				yield return string.Format(inv, "PERFPEAK {0,-54} {1,8:F2} ms", r.Name, r.Peak);
		}

		public static double Total { get { return rows.Values.Sum(r => r.Self); } }
		public static double TotalKb { get { return rows.Values.Sum(r => r.Bytes) / 1024.0; } }
	}

	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIPerf", docs: "Dev, in a world: CIPerf [seconds, 60] [patches] [load] [save] [top=30] [also=Type.Method,...] - times everything of the mod that runs by itself (ticks, Updates, coroutine steps; 'patches': its Harmony patches too), then logs PERF lines: ms a frame, longest calls, garbage, the frame times")]
		public static void PerfCommand(string[] args) { StartTest(PerfRoutine(args ?? new string[0])); }

		static IEnumerator PerfRoutine(string[] args)
		{
			bool load = args.Contains("load"), save = args.Contains("save");
			if (!load && (!LoadSceneManager.IsGameSceneLoaded || RAPI.GetLocalPlayer() == null)) { Fail("perf: in a world"); yield break; }
			var inv = CultureInfo.InvariantCulture;
			float seconds = 60f; int top = 30; bool patches = false; string only = null;
			foreach (string a in args)
			{
				float f; int n;
				if (float.TryParse(a, NumberStyles.Float, inv, out f)) seconds = Mathf.Clamp(f, 1f, 600f);
				else if (a == "patches") patches = true;
				else if (a.StartsWith("top=") && int.TryParse(a.Substring(4), out n)) top = n;
				else if (a.StartsWith("also=")) only = a.Substring(5);
			}
			var h = new Harmony("ci.perf");
			var frames = new List<float>(20000); var mod = new List<double>(20000);
			int timed = PerfTimer.Install(h, patches, only);
			int gc0 = 0; float end = 0f;
			try
			{
				for (int i = 0; i < 5; i++) yield return null;
				// (load: given at the main menu, before CILoadWorld - timed from the first moment in the world)
				for (float until = Time.realtimeSinceStartup + 240f; load && !(LoadSceneManager.IsGameSceneLoaded && RAPI.GetLocalPlayer() != null) && Time.realtimeSinceStartup < until; ) yield return null;
				if (!LoadSceneManager.IsGameSceneLoaded || RAPI.GetLocalPlayer() == null) { Fail("perf: no world was loaded"); yield break; }
				PerfTimer.TakeFrame();
				PerfTimer.Running = true;
				gc0 = GC.CollectionCount(0);
				end = Time.realtimeSinceStartup + seconds;
				yield return null;
				PerfTimer.TakeFrame();
				while (Time.realtimeSinceStartup < end)
				{
					// (save: the world saved half way, its frame told on its own)
					if (save && Time.realtimeSinceStartup > end - seconds / 2f)
					{
						save = false;
						SaveNow();
						yield return null;
						float raw = Time.unscaledDeltaTime * 1000f, worst = raw;
						double ours = PerfTimer.TakeFrame(), most = ours;
						for (int i = 0; i < 10; i++) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime * 1000f); most = Math.Max(most, PerfTimer.TakeFrame()); }
						Log(string.Format(inv, "PERF SAVE frame {0:F0} ms, the mod's timed part {1:F1} ms; worst of the next ten {2:F0} ms, {3:F1} ms", raw, ours, worst, most));
						continue;
					}
					yield return null;
					frames.Add(Time.unscaledDeltaTime * 1000f);
					mod.Add(PerfTimer.TakeFrame());
				}
			}
			finally { PerfTimer.Running = false; h.UnpatchAll("ci.perf"); }
			int count = Mathf.Max(1, mod.Count);
			var f1 = frames.OrderBy(x => x).ToList(); var m1 = mod.OrderBy(x => x).ToList();
			Func<List<double>, double, double> at = (l, q) => l.Count == 0 ? 0 : l[Mathf.Min(l.Count - 1, (int)(l.Count * q))];
			var sb = new StringBuilder();
			sb.AppendFormat(inv, "PERF SUM mod {0:F3} ms/frame (median {1:F3}, 99% {2:F2}, max {3:F2}); frames {4}, over 2 ms {5}, 5 ms {6}, 16 ms {7}; {8} methods timed{9}\n",
				mod.Sum() / count, at(m1, 0.5), at(m1, 0.99), at(m1, 1), count, mod.Count(x => x > 2), mod.Count(x => x > 5), mod.Count(x => x > 16), timed, patches ? " with patches" : "");
			sb.AppendFormat(inv, "PERF FRAMES avg {0:F1} ms, 99% {1:F1}, max {2:F1}, over 100 ms {6}; garbage by the mod {3:F1} KB/s, collections {4}; islands standing {5}\n",
				frames.Count > 0 ? frames.Average() : 0, f1.Count > 0 ? f1[(int)(f1.Count * 0.99)] : 0, f1.Count > 0 ? f1[f1.Count - 1] : 0,
				PerfTimer.TotalKb / seconds, GC.CollectionCount(0) - gc0, Editor.IslandWorldState.Islands.Count(e => e.Root != null), frames.Count(x => x > 100f));
			foreach (string l in PerfTimer.Lines(count, top)) sb.AppendLine(l);
			foreach (string l in sb.ToString().Split('\n')) if (l.Trim().Length > 0) Log(l.TrimEnd());
			Log("PASS: perf");
		}

		[ConsoleCommand(name: "CIPerfSame", docs: "Dev, in a world: CIPerfSame [islands, 60] - what the mod keeps to save time (animals, quest lines, sizes, parsed quests, waited-for islands) is the same as looked up the long way")]
		public static void PerfSameCommand(string[] args) { StartTest(PerfSameRoutine(args ?? new string[0])); }

		static IEnumerator PerfSameRoutine(string[] args)
		{
			if (!LoadSceneManager.IsGameSceneLoaded || RAPI.GetLocalPlayer() == null) { Fail("perfsame: in a world"); yield break; }
			bool ok = true;
			int n;
			int most = args.Length > 0 && int.TryParse(args[0], out n) ? n : 60;
			// the animals
			var kept = new HashSet<int>(Editor.Animals.FindNow().Select(a => a.GetInstanceID()));
			var found = new HashSet<int>(Editor.Animals.FindInScene().Select(a => a.GetInstanceID()));
			Check(ref ok, kept.SetEquals(found), "the animals kept are the scene's (" + kept.Count + " and " + found.Count + ")");
			// the world's islands: waited for
			int differ = 0, waited = 0;
			foreach (var e in Editor.IslandWorldState.Islands.ToList())
			{
				bool a = Editor.ReturningIslands.AwaitedNow(e), b = Editor.ReturningIslands.AwaitedSlow(e);
				if (b) waited++;
				if (a != b) { differ++; Log("perfsame: '" + e.HostName + "' waited for: " + a + ", the long way " + b); }
			}
			Check(ref ok, differ == 0, "waited-for islands (" + waited + " of " + Editor.IslandWorldState.Islands.Count + ")");
			// the downloaded copies by content
			var copies = System.IO.Directory.GetFiles(DynamicIslands.assetpath, "*_*" + Editor.IslandFile.Extension).Select(x => System.IO.Path.GetFileNameWithoutExtension(x))
				.Where(x => x.Length - x.LastIndexOf('_') - 1 == 12).ToList();
			int lost = copies.Count(x => !Editor.IslandNetwork.DownloadsWith(x.Substring(x.Length - 12)).Contains(x, StringComparer.OrdinalIgnoreCase));
			Check(ref ok, lost == 0, "downloaded copies found by their content (" + copies.Count + ", not found " + lost + ")");
			// the island files: quest lines, sizes, parsed quests
			var names = Editor.IslandSpawner.ListSavedIslands().Concat(Editor.IslandWorldState.Islands.Select(e => e.Name)).Distinct(StringComparer.OrdinalIgnoreCase)
				.Where(x => System.IO.File.Exists(Editor.IslandSpawner.PathFor(x))).ToList();
			int step = Mathf.Max(1, names.Count / Mathf.Max(1, most)), looked = 0, wrong = 0;
			for (int i = 0; i < names.Count; i += step)
			{
				string name = names[i];
				Editor.IslandFile f = null;
				try { f = Editor.IslandFile.Load(Editor.IslandSpawner.PathFor(name)); } catch { }
				if (f == null) continue;
				looked++;
				Editor.IslandQuest q = Editor.IslandQuest.From(f.Props);
				var line = Editor.IslandCache.QuestLineOf(name);
				string bad = "";
				if (line.Steps != q.Steps.Count || line.Quests != Editor.IslandQuest.CountIn(f.Props) || line.Quest != q.Title.Replace('\t', ' ') ||
					line.Title != Editor.ObjectProps.Get(f.Props, Editor.IslandProps.Title).Replace('\t', ' ')) bad += " quest line";
				float r, up;
				if (!Editor.IslandCache.SizeOf(name, out r, out up) || r != Editor.IslandSpawner.LandRadius(f) || up != f.Elevation) bad += " size " + r + "/" + Editor.IslandSpawner.LandRadius(f);
				for (int k = 0; k < line.Quests; k++)
				{
					Editor.IslandQuest one = Editor.IslandQuest.From(f.Props, k), shared = Editor.IslandQuest.Shared(f.Props, k);
					if (one.Title != shared.Title || one.Intro != shared.Intro || one.Reward != shared.Reward || one.Done != shared.Done || shared != Editor.IslandQuest.Shared(f.Props, k) ||
						!one.Steps.Select(s => s.Type + "|" + s.Target + "|" + s.Count + "|" + s.Text + "|" + s.Seconds).SequenceEqual(shared.Steps.Select(s => s.Type + "|" + s.Target + "|" + s.Count + "|" + s.Text + "|" + s.Seconds))) bad += " quest " + k;
				}
				// (a quest changed: read again)
				string was = Editor.ObjectProps.Get(f.Props, Editor.IslandQuest.KeyTitle);
				f.Props[Editor.IslandQuest.KeyTitle] = "perfsame";
				if (Editor.IslandQuest.Shared(f.Props).Title != "perfsame") bad += " changed title kept";
				f.Props[Editor.IslandQuest.KeyTitle] = was;
				if (bad.Length > 0) { wrong++; Log("perfsame: '" + name + "':" + bad); }
				if (looked % 4 == 0) yield return null;
			}
			Check(ref ok, wrong == 0 && looked > 0, looked + " island files: quest lines, sizes and quests as read in full");
			Log("perfsame: alone in the game: " + Editor.IslandNetwork.Alone + ", freed so far " + Editor.IslandSpawner.Freed);
			if (ok) Log("PASS: perfsame"); else Fail("perfsame");
		}

		[ConsoleCommand(name: "CITunnelSums", docs: "Dev, in a world: every dug tunnel's rock in numbers (corners, triangles by part, a sum over them), to compare two builds")]
		public static void TunnelSumsCommand(string[] args)
		{
			bool ok = true;
			foreach (Editor.DigTunnel t in UnityEngine.Object.FindObjectsOfType<Editor.DigTunnel>())
			{
				MeshFilter mf = t.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == Editor.DigTunnel.RockName);
				Mesh mesh = mf != null ? mf.sharedMesh : null;
				if (mesh == null || !mesh.isReadable) { Log("TUNNEL " + t.transform.root.name + ": " + (mesh == null ? "no rock" : "not readable")); continue; }
				// (and worked out anew on one core and on all: the same rock)
				Mesh one = t.BuildForTest(true), all = t.BuildForTest(false);
				string a = MeshSum(one), b = MeshSum(all);
				UnityEngine.Object.Destroy(one); UnityEngine.Object.Destroy(all);
				if (a != b) ok = false;
				Log("TUNNEL " + t.transform.root.name + " points " + t.PointCount + ": " + MeshSum(mesh) + (a == b ? "; one core and all the same" : "; BAD: one core " + a + ", all " + b));
			}
			Log(ok ? "PASS: tunnel sums" : "FAIL: tunnel sums");
		}

		static string MeshSum(Mesh mesh)
		{
			uint sum = 2166136261;
			Action<float> add = v => { sum = (sum ^ (uint)Mathf.RoundToInt(v * 1000f)) * 16777619; };
			foreach (Vector3 v in mesh.vertices) { add(v.x); add(v.y); add(v.z); }
			foreach (Vector3 v in mesh.normals) { add(v.x); add(v.y); add(v.z); }
			foreach (Vector2 v in mesh.uv) { add(v.x); add(v.y); }
			string parts = "";
			for (int i = 0; i < mesh.subMeshCount; i++) { int[] tris = mesh.GetTriangles(i); parts += (i > 0 ? "+" : "") + tris.Length / 3; foreach (int k in tris) sum = (sum ^ (uint)k) * 16777619; }
			return mesh.vertexCount + " corners, triangles " + parts + ", sum " + sum.ToString("x8");
		}

		[ConsoleCommand(name: "CITunnelLooks", docs: "Dev, in a world: once the ground's looks are baked, every third pixel of each dug mouth's and cave strip's own look written to a folder, to compare two builds. CITunnelLooks <folder>")]
		public static void TunnelLooksCommand(string[] args) { StartTest(TunnelLooks(string.Join(" ", args))); }

		static IEnumerator TunnelLooks(string folder)
		{
			float from = Time.realtimeSinceStartup;
			while (Editor.DigTunnel.BakesLeft > 0 && Time.realtimeSinceStartup - from < 60f) yield return null;
			Log("looks baked after " + (Time.realtimeSinceStartup - from).ToString("0.0") + " s more, " + Editor.DigTunnel.BakesLeft + " left");
			int n = 0;
			foreach (MeshRenderer r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
			{
				bool strip = r.name == Editor.CaveGround.SkirtName, rock = r.name == Editor.DigTunnel.RockName && r.sharedMaterials.Length > 2;
				if (!strip && !rock) continue;
				Material m = r.sharedMaterials[strip ? 0 : 2];
				var t = r.GetComponentInParent<Editor.DigTunnel>();
				string name = r.transform.root.name.Replace("CustomIsland_", "") + (strip ? " strip " + r.transform.parent.name : " tunnel " + t.PointCount);
				Texture tex = m != null ? m.mainTexture : null, bumps = m != null && !strip ? m.GetTexture("_Normal0") : null;
				Log("LOOK " + name + ": " + (m != null ? m.name + " on " + m.shader.name : "none") + ", " + (tex != null ? tex.name + " " + tex.width + "x" + tex.height : "no texture") + (t != null ? "; " + t.RimTop : ""));
				if (tex is RenderTexture) { Dump((RenderTexture)tex, System.IO.Path.Combine(folder, name + " colour")); n++; }
				if (bumps is RenderTexture) { Dump((RenderTexture)bumps, System.IO.Path.Combine(folder, name + " bumps")); n++; }
				yield return null;
			}
			Log((Editor.DigTunnel.BakesLeft == 0 ? "PASS" : "FAIL") + ": tunnel looks, " + n + " pictures");
		}

		static void Dump(RenderTexture rt, string file)
		{
			RenderTexture was = RenderTexture.active;
			var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, !rt.sRGB);
			RenderTexture.active = rt;
			t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
			RenderTexture.active = was;
			Color32[] px = t.GetPixels32();
			UnityEngine.Object.Destroy(t);
			using (var f = new System.IO.BinaryWriter(System.IO.File.Create(file + " " + rt.width + "x" + rt.height + ".raw")))
				for (int y = 0; y < rt.height; y += 3) for (int x = 0; x < rt.width; x += 3) { Color32 c = px[y * rt.width + x]; f.Write(c.r); f.Write(c.g); f.Write(c.b); f.Write(c.a); }
		}
	}
}
