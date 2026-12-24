using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// 12-24: how heavy an island is to draw, at the spots its picture plays already stand at (CIPictureCost on, then any play
	/// with "picture" steps). The camera is drawn into a texture, so it works in a minimised test Raft, where a frame rate says nothing.
	/// </summary>
	public static partial class DevTests
	{
		static bool pictureCost;

		[ConsoleCommand(name: "CIPictureCost", docs: "Dev: CIPictureCost on | off - every play picture also logs a COST line: ms to draw it (middle of 5), ms with the island's own objects off, its drawn objects and which there are most of, lights and shadow lights")]
		public static void PictureCostCommand(string[] args)
		{
			pictureCost = args != null && args.Length > 0 && args[0] == "on";
			Log("PASS: picture cost " + (pictureCost ? "on" : "off") + " (quality " + QualitySettings.GetQualityLevel() + ", shadows " + QualitySettings.shadows + " to " + QualitySettings.shadowDistance.ToString("0") + " m, lod bias " + QualitySettings.lodBias.ToString("0.0") + ")");
		}

		static double DrawMs(Camera cam)
		{
			var ms = new List<double>();
			for (int i = 0; i < 6; i++)
			{
				Stopwatch w = Stopwatch.StartNew();
				Texture2D t = RenderCam(cam, 1280, 720); // (reads the picture back: waits for the graphics card too)
				w.Stop();
				UnityEngine.Object.Destroy(t);
				if (i > 0) ms.Add(w.Elapsed.TotalMilliseconds);
			}
			ms.Sort();
			return ms[ms.Count / 2];
		}

		static void LogPictureCost(Camera cam, string file)
		{
			if (playEntry == null || playEntry.Root == null) return;
			double full = DrawMs(cam);
			List<Renderer> own = playEntry.Root.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToList();
			List<Renderer> seen = own.Where(r => r.isVisible).ToList();
			List<Light> lights = playEntry.Root.GetComponentsInChildren<Light>(false).Where(l => l.enabled && (l.transform.position - cam.transform.position).magnitude < 60f + l.range).ToList();
			foreach (Renderer r in own) r.enabled = false;
			double without;
			try { without = DrawMs(cam); }
			finally { foreach (Renderer r in own) if (r != null) r.enabled = true; }
			Func<Renderer, string> named = r =>
			{
				IslandObjectRef o = r.GetComponentInParent<IslandObjectRef>();
				return o != null ? o.name : r.name;
			};
			string most = string.Join(", ", seen.GroupBy(named).OrderByDescending(g => g.Count()).Take(4).Select(g => g.Key + " " + g.Count()).ToArray());
			Log("COST " + file + ": " + full.ToString("0.0") + " ms, " + without.ToString("0.0") + " without the island; drawn " + seen.Count + " of " + own.Count
				+ " (" + most + "); lights " + lights.Count + ", with shadows " + lights.Count(l => l.shadows != LightShadows.None));
		}
	}
}
