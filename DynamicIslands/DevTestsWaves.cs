using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// Dev test: how high Raft's waves go in a kind of weather, over time (12-28: a storm on an island grew the sea to over
	/// 100 m). CIWaves [calm|storm|rain|fog...] [seconds=120] [water quality 0-n] : sets the weather for an hour, then
	/// every 10 s the highest and lowest water near the raft and what Raft makes the waves from. PASS: never above 8 m.
	/// </summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIWaves", docs: "Dev, in a world: CIWaves [weather=storm] [seconds=120] [water quality] - the height of the waves over time in that weather")]
		public static void WavesCommand(string[] args)
		{
			StartTest(WavesRoutine(args ?? new string[0]));
		}

		static IEnumerator WavesRoutine(string[] args)
		{
			string want = args.Length > 0 ? args[0] : "storm";
			float secs; if (args.Length < 2 || !float.TryParse(args[1], out secs)) secs = 120f;
			int level; if (args.Length < 3 || !int.TryParse(args[2], out level)) level = -1;
			UltimateWater.Water w = UnityEngine.Object.FindObjectOfType<UltimateWater.Water>();
			var blend = UnityEngine.Object.FindObjectOfType<UltimateWater.WaterProfileBlend>();
			if (w == null || blend == null) { Fail("waves " + want + ": no sea here"); yield break; }
			if (level >= 0) GfxWater(false, level);
			var names = (Traverse.Create(blend).Field("_Profiles").GetValue() as IEnumerable ?? new object[0]).Cast<UnityEngine.Object>().Select(p => p != null ? p.name : "-").ToArray();
			Log("WAVES quality " + UltimateWater.WaterQualitySettings.Instance.GetQualityLevel() + ", profiles " + string.Join(", ", names));
			var tasks = UltimateWater.Internal.WaterAsynchronousTasks.Instance;
			Traverse tt = Traverse.Create(tasks);
			bool kill = args.Contains("kill");
			WaveThread.TestOff = args.Contains("nofix");
			int restarts = WaveThread.Restarts;
			WavesWeather(want);
			if (kill)
			{
				// (a tile without its sea: the thread throws on it and ends, as on an error of its own)
				yield return new WaitForSeconds(20f);
				var list = (List<UltimateWater.Internal.WaterTileSpectrum>)tt.Field("_FFTSpectra").GetValue();
				var bad = (UltimateWater.Internal.WaterTileSpectrum)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(UltimateWater.Internal.WaterTileSpectrum));
				lock (list) list.Add(bad);
				yield return new WaitForSeconds(0.5f);
				lock (list) list.Remove(bad);
				Log("WAVES the thread was ended on purpose: " + (tt.Field("_ThreadException").GetValue() ?? "no error kept (started again " + (WaveThread.Restarts - restarts) + " times)").ToString().Split('\n')[0]);
			}
			float t0 = Time.time, worst = 0f;
			for (float next = 0f; Time.time - t0 <= secs; next += 10f)
			{
				while (Time.time - t0 < next) yield return null;
				Vector3 r = CustomIslandSpawner.RaftPosition ?? Vector3.zero;
				float hi = -9999f, lo = 9999f;
				for (int x = -10; x <= 10; x++)
					for (int z = -10; z <= 10; z++)
					{
						float h; try { h = w.GetHeightAt(r.x + x * 15f, r.z + z * 15f, w.Time); } catch { continue; }
						hi = Mathf.Max(hi, h); lo = Mathf.Min(lo, h);
					}
				worst = Mathf.Max(worst, Mathf.Max(hi, -lo));
				Traverse ww = Traverse.Create(w).Property("WindWaves"), sr = ww.Property("SpectrumResolver");
				var weights = Traverse.Create(blend).Field("_Weights").GetValue() as List<float>;
				Log("WAVES " + want + " " + (Time.time - t0).ToString("F0") + " s: water " + lo.ToString("F1") + " to " + hi.ToString("F1") + " m, raft y " + r.y.ToString("F1") +
					", weights " + (weights != null ? string.Join(" ", weights.Select(v => v.ToString("F2")).ToArray()) : "?") + ", rough " + WaterRoughnessManager.Roughness.ToString("F2") +
					", wind " + ww.Property("WindSpeed").GetValue() + ", spread " + sr.Property("StdDev").GetValue() + ", most " + ww.Property("MaxVerticalDisplacement").GetValue() +
					", offset " + Traverse.Create(w).Property("SurfaceOffset").GetValue() + ", scale " + Traverse.Create(w).Property("UniformWaterScale").GetValue() + ", time " + w.Time.ToString("F0") + WavesTiles(tt, w.Time));
			}
			WaveThread.TestOff = false;
			Log((worst <= 8f ? "PASS" : "FAIL") + ": waves " + want + ": at most " + worst.ToString("F1") + " m in " + secs.ToString("F0") + " s (8 allowed), wave thread started again " + (WaveThread.Restarts - restarts) + " times");
		}

		/// <summary>The tiles whose waves the thread makes: how old the newest result is, and the thread's error.</summary>
		static string WavesTiles(Traverse tasks, float now)
		{
			var list = tasks.Field("_FFTSpectra").GetValue() as List<UltimateWater.Internal.WaterTileSpectrum>;
			if (list == null) return "";
			string s; lock (list) s = string.Join(" ", list.Where(t => t != null && t.ResultsTiming != null).Select(t => (now - t.ResultsTiming.Max()).ToString("F1")).ToArray());
			object e = tasks.Field("_ThreadException").GetValue();
			return ", tiles by the thread: " + (s.Length > 0 ? "newest result " + s + " s old" : "none") + (e != null ? ", THREAD ENDED: " + e.ToString().Replace("\r", "").Replace('\n', '|') : "");
		}

		static void WavesWeather(string want)
		{
			WeatherManager wm = UnityEngine.Object.FindObjectOfType<WeatherManager>();
			UniqueWeatherType t = want == "storm" || want == "rain" ? UniqueWeatherType.Rain : want == "snow" ? UniqueWeatherType.SnowRough : want == "fog" ? UniqueWeatherType.Fog : UniqueWeatherType.Calm;
			if (wm == null) return;
			wm.SetWeather(t, false); wm.WeatherTimer = 3600f;
		}
	}
}
