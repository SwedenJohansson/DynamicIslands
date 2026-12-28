using HarmonyLib;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Raft's own objects that throw when they are used outside a world. The editor loads Raft's island scenes to offer
	/// their objects; a music zone in them (AreaZone_MusicActivation) looks up its quest when it is switched on - there is
	/// no quest tracker outside a world, so it threw a NullReferenceException, red in the console of every player who
	/// opened the editor with such objects. Raft's code always runs; only its error outside a world is dropped (it was
	/// skipped outside a world, and an island switched on while a world was still loading lost its music - CA25).
	/// </summary>
	[HarmonyPatch(typeof(AreaZone_MusicActivation), "OnEnable")]
	static class MusicZoneOutsideWorld
	{
		static System.Exception Finalizer(System.Exception __exception) { return LoadSceneManager.IsGameSceneLoaded ? __exception : null; }
	}

	/// <summary>
	/// Raft's boats, barrels and containers cut the sea out of their insides (UltimateWater's WaterVolumeSubtract). The
	/// editor has no sea of Raft's: each such object logged "Water reference is null" in red when placed (145 lines in
	/// one test run). Without water there is nothing to cut out.
	/// </summary>
	[HarmonyPatch(typeof(UltimateWater.WaterVolumeSubtract), "Register")]
	static class WaterCutoutWithoutWater
	{
		static bool Prefix(UltimateWater.Water water) { return water != null; }
	}

	/// <summary>
	/// A pickup that adds several items at once (a crate's loot) to an empty selected hotbar slot selects an item that
	/// charges up (a fishing rod, say) and deselects it again in the same frame. Its charge meter has not run Start yet,
	/// has no settings, and ChargeMeter.Reset threw a NullReferenceException in the middle of the pickup. The meter is
	/// given what its Start would have given it first.
	/// </summary>
	[HarmonyPatch(typeof(ChargeMeter), "Reset")]
	static class ChargeMeterResetBeforeStart
	{
		/// <summary>How often a meter was reset before its Start (for the test CIChargeMeterEarly).</summary>
		internal static int Caught;

		static bool Prefix(ChargeMeter __instance)
		{
			Traverse t = Traverse.Create(__instance);
			if (t.Field("settings").GetValue() == null) { Caught++; t.Field("settings").SetValue(ComponentManager<Settings>.Value); }
			if (t.Field("canvas").GetValue() == null) t.Field("canvas").SetValue(ComponentManager<CanvasHelper>.Value);
			return t.Field("settings").GetValue() != null;
		}
	}

	/// <summary>
	/// Raft computes the waves of rough weather on a thread of its own and blends between its last two results by time
	/// (UltimateWater: WaterTileSpectrum.GetResults, (now - a) / (b - a)). That share has no upper limit, and one error in
	/// the thread ends it for good (it is only written to the log when the game closes): from then on the last two results
	/// are drawn out further with every second, and the sea goes tens of metres up and down, with everyone in it (12-28: a
	/// storm on an island, the raft 140 m up). The share is kept near its two results here, and a thread that ended is
	/// started again, with its error in the log.
	/// </summary>
	[HarmonyPatch(typeof(UltimateWater.Internal.WaterTileSpectrum), "GetResults")]
	static class WaveThread
	{
		/// <summary>How far past the newest result the waves may be drawn out (Raft's own thread stays just ahead of the game).</summary>
		const float MostShare = 1.5f;
		/// <summary>How often a wave thread was started again (tests), and the fix switched off (tests).</summary>
		internal static int Restarts;
		internal static bool TestOff;
		static float nextLook;
		static readonly System.Reflection.FieldInfo failed = AccessTools.Field(typeof(UltimateWater.Internal.WaterAsynchronousTasks), "_ThreadException");
		static readonly System.Reflection.FieldInfo run = AccessTools.Field(typeof(UltimateWater.Internal.WaterAsynchronousTasks), "_Run");

		static void Postfix(ref float p)
		{
			if (TestOff) return;
			if (p > MostShare) p = MostShare; else if (p < 0f) p = 0f;
		}

		/// <summary>Once a second, on every machine: a wave thread that ended with an error goes on.</summary>
		internal static void Tick()
		{
			if (UnityEngine.Time.unscaledTime < nextLook || TestOff || failed == null || run == null) return;
			nextLook = UnityEngine.Time.unscaledTime + 1f;
			if (!UltimateWater.Internal.WaterAsynchronousTasks.HasInstance) return;
			var tasks = UltimateWater.Internal.WaterAsynchronousTasks.Instance;
			var error = failed.GetValue(tasks) as System.Exception;
			if (error == null || !(bool)run.GetValue(tasks)) return;
			// (both threads leave their error in the same place: the one named in it is the one that ended)
			string which = (error.StackTrace ?? "").Contains("RunSamplingTask") ? "RunSamplingTask" : "RunFFTTask";
			failed.SetValue(tasks, null);
			Restarts++;
			if (Restarts <= 5 || Restarts % 100 == 0) UnityEngine.Debug.Log("[CUSTOM ISLANDS] Raft's wave thread (" + which + ") ended with an error and is started again (" + Restarts + "): " + error);
			var body = (System.Threading.ThreadStart)System.Delegate.CreateDelegate(typeof(System.Threading.ThreadStart), tasks, AccessTools.Method(tasks.GetType(), which));
			new System.Threading.Thread(body) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
		}
	}
}
