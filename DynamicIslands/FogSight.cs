using System;
using System.Globalization;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using UnityEngine.PostProcessing;
using UnityEngine.AzureSky;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The world option "Binoculars see through fog" (WorldOptions.FogSight, PF9). Off by default.
	///   - Normally the sea's haze (Raft's sky fog) comes HazeFactor (~30 %) closer than in Raft.
	///   - While this player looks through binoculars the fog lies BinocularsFactor (~20 %) further than Raft's own, through the
	///     telescope (DI_Telescope) TelescopeFactor (~50 %), through Marine binoculars (DI_MarineBinoculars, an extra upgrade)
	///     MarineFactor. Marine binoculars also lighten the view at dusk and at night, option or not (LendView: the picture's exposure, after SkyManager's own).
	///   - It multiplies the fog distance Raft's sky has right now (its weather's own fog, and a fog bank's), lent just while
	///     the sky hands its values to the shaders (FogBanksSkyPatch calls Lend/Return around FogBanks'), so Raft's weather
	///     blending never sees ours and everything is back when the binoculars are lowered. In a fog bank the haze factor
	///     fades out (the bank is thick enough). Under water nothing changes.
	///   - Local only: each player sees through their own binoculars (what this machine's player holds and raises). Nothing is
	///     saved or sent; the option itself comes with the world's options (kind 17).
	///   - The factor eases (Speed per second), so raising and lowering the binoculars doesn't jump.
	/// </summary>
	public static class FogSight
	{
		public const float HazeFactor = 0.7f, BinocularsFactor = 1.2f, TelescopeFactor = 1.5f, MarineFactor = 1.8f, Speed = 3f;
		/// <summary>Marine binoculars raised at dusk and at night: the whole picture that many stops (EV) brighter at full dark, in
		/// every world (the option is only about the fog). The camera's own colour grading does it: Raft's ambient light is at
		/// Unity's most (8) day and night, so lifting that (PF9) never showed.</summary>
		public const float NightStops = 2.2f, DuskSun = 0.12f, NightSun = -0.08f;

		/// <summary>The factor on Raft's fog distance now (eased), and the one it moves to.</summary>
		public static float Factor { get; private set; } = 1f;
		public static float Target { get; private set; } = 1f;
		/// <summary>How much of the Marine binoculars' night lift is on now (0..1, eased).</summary>
		public static float NightLift { get; private set; }
		/// <summary>What this player looks through now: "", "binoculars", "telescope" or "marine".</summary>
		public static string Looking { get; private set; } = "";
		/// <summary>Raft's fog distance and the one shown, the last time the sky set its shaders.</summary>
		public static float RaftDistance { get; private set; }
		public static float ShownDistance { get; private set; }

		/// <summary>Tests: what this machine looks through (null = what the player really does); ease at once.</summary>
		internal static string TestLook;
		internal static bool TestInstant;

		static float lentDistance;
		static bool lent;
		static PostProcessingBehaviour lentView; static PostProcessingProfile lentProfile; static ColorGradingModel.Settings lentGrading; static bool lentGradingOn, lentViewOn;
		/// <summary>How high Raft's sun stands (1 = overhead, below 0 = set), and how dark that makes it: 0 by day, 1 at night.</summary>
		internal static float Sun = 1f;
		public static float Darkness { get { return Mathf.InverseLerp(DuskSun, NightSun, Sun); } }
		/// <summary>The stops lent to the camera now (tests).</summary>
		public static float Stops { get; private set; }

		public static bool On { get { return WorldOptions.On(WorldOptions.FogSight); } }

		public static void Reset() { TestLook = null; TestInstant = false; Factor = 1f; Target = 1f; NightLift = 0f; Looking = ""; lent = false; GiveView(); }

		/// <summary>The factor for what is looked through (the option on).</summary>
		public static float FactorFor(string look)
		{
			switch (look)
			{
				case "binoculars": return BinocularsFactor;
				case "telescope": return TelescopeFactor;
				case "marine": return MarineFactor;
				default: return HazeFactor;
			}
		}

		/// <summary>What an item is to look through: "binoculars", "telescope", "marine", or "" for anything else.</summary>
		public static string LookOf(string item)
		{
			if (string.IsNullOrEmpty(item)) return "";
			if (item == ExtraUpgrades.MarineName) return "marine";
			if (item == ExtraUpgrades.TelescopeName) return "telescope";
			if (item == RaftFeatures.BinocularsItem) return "binoculars";
			return "";
		}

		/// <summary>The factor with a fog bank's weight: the haze (a factor below 1) fades out in a bank.</summary>
		public static float WithBank(float factor, float bankWeight)
		{
			return Mathf.Lerp(factor, Mathf.Max(1f, factor), Mathf.Clamp01(bankWeight));
		}

		/// <summary>What the local player looks through right now: the held item, and its binoculars raised.</summary>
		static string LookNow()
		{
			if (TestLook != null) return TestLook;
			Network_Player p = RAPI.GetLocalPlayer();
			if (p == null || p.Inventory == null) return "";
			ItemInstance inst = p.Inventory.GetSelectedHotbarItem();
			Item_Base held = inst != null ? inst.baseItem : null;
			string look = LookOf(held != null ? held.UniqueName : null);
			if (look == "") return "";
			foreach (Binoculars b in p.GetComponentsInChildren<Binoculars>(false))
				if (Traverse.Create(b).Field("active").GetValue<bool>()) return look;
			return "";
		}

		public static void Tick()
		{
			if (!On)
			{
				Target = 1f; Factor = 1f;
			}
			Looking = LookNow();
			float step = TestInstant ? 100f : Time.unscaledDeltaTime * Speed;
			if (On) { Target = FactorFor(Looking); Factor = Mathf.MoveTowards(Factor, Target, step); }
			NightLift = Mathf.MoveTowards(NightLift, Looking == "marine" ? 1f : 0f, step);
		}

		/// <summary>The picture brighter by that many stops (0 = as Raft has it), right after Raft's SkyManager set its own exposure for the
		/// time of day: it writes it anew every frame, so what is added here is never left behind.</summary>
		internal static void LendView(PostProcessingProfile profile)
		{
			float stops = NightLift * Darkness * NightStops;
			if (stops < 0.01f || profile == null) { GiveView(); return; }
			Camera cam = Camera.main; PostProcessingBehaviour view = cam != null ? cam.GetComponent<PostProcessingBehaviour>() : null;
			ColorGradingModel grading = profile.colorGrading; ColorGradingModel.Settings g = grading.settings;
			if (lentProfile == null && (!grading.enabled || (view != null && !view.enabled)))
			{
				// (a player with Raft's post effects off: only the brightness, for as long as the binoculars are up)
				lentProfile = profile; lentGrading = g; lentGradingOn = grading.enabled; lentView = view; lentViewOn = view != null && view.enabled;
				if (view != null) view.enabled = true;
				grading.enabled = true;
			}
			if (lentProfile != null && !lentGradingOn) { g = ColorGradingModel.Settings.defaultSettings; g.tonemapping.tonemapper = ColorGradingModel.Tonemapper.None; }
			g.basic.postExposure += stops; grading.settings = g; Stops = stops;
		}

		/// <summary>What was lent to a player without post effects back as it was.</summary>
		static void GiveView()
		{
			Stops = 0f;
			if (lentProfile != null) { lentProfile.colorGrading.settings = lentGrading; lentProfile.colorGrading.enabled = lentGradingOn; }
			if (lentView != null) lentView.enabled = lentViewOn;
			lentView = null; lentProfile = null;
		}

		static bool Underwater
		{
			get
			{
				Camera c = Camera.main;
				return c != null && c.transform.position.y < -0.6f;
			}
		}

		/// <summary>FogBanksSkyPatch, after FogBanks lent its fog: ours on top, kept to put back.</summary>
		internal static void Lend(AzureSkyController s)
		{
			lent = false;
			RaftDistance = s.fogDistance;
			ShownDistance = s.fogDistance;
			if (Underwater) return;
			float f = On ? WithBank(Factor, FogBanks.Weight) : 1f;
			if (Mathf.Abs(f - 1f) < 0.001f) return;
			lent = true;
			lentDistance = s.fogDistance;
			s.fogDistance = Mathf.Max(1f, s.fogDistance * f);
			ShownDistance = s.fogDistance;
		}

		/// <summary>After the hand-over, before FogBanks puts Raft's values back.</summary>
		internal static void Return(AzureSkyController s)
		{
			if (!lent) return;
			lent = false;
			s.fogDistance = lentDistance;
		}

		[ConsoleCommand(name: "FogSight", docs: "The world option Binoculars see through fog: FogSight = what this player looks through and the fog now; FogSight test none|binoculars|telescope|marine|auto = look through that on this machine (auto = what the player really does) - tests")]
		public static void FogSightCommand(string[] args)
		{
			if (args != null && args.Length > 1 && args[0] == "test")
			{
				string a = args[1].ToLowerInvariant();
				TestLook = a == "auto" ? null : a == "none" ? "" : a;
				Debug.Log("[CUSTOM ISLANDS] Fog sight test: " + (TestLook == null ? "what the player does" : TestLook == "" ? "not looking" : TestLook));
			}
			Debug.Log("[CUSTOM ISLANDS] Fog sight: " + (On ? "on" : "off") + ", looking " + (Looking == "" ? "with the eyes" : "through " + Looking) +
				", factor " + Factor.ToString("0.00", CultureInfo.InvariantCulture) + " (to " + Target.ToString("0.00", CultureInfo.InvariantCulture) + ")" +
				", night lift " + NightLift.ToString("0.00", CultureInfo.InvariantCulture) + ", sun " + Sun.ToString("0.00", CultureInfo.InvariantCulture) + ", " + Stops.ToString("0.0", CultureInfo.InvariantCulture) + " stops brighter" +
				", sky fog distance " + RaftDistance.ToString("0", CultureInfo.InvariantCulture) + " -> " + ShownDistance.ToString("0", CultureInfo.InvariantCulture) +
				(FogBanks.Weight > 0.001f ? ", in a fog bank (" + FogBanks.Weight.ToString("0.00", CultureInfo.InvariantCulture) + ")" : ""));
		}
	}

	/// <summary>Raft hides only its own model while one looks through the binoculars: an upgrade's glints and parts hung in front
	/// of the eyes as big stars (a player's picture, 12-27).</summary>
	[HarmonyPatch(typeof(Binoculars), "SetRenderState")]
	static class BinocularsHidePatch
	{
		static void Postfix(Binoculars __instance, bool state)
		{
			Transform t = __instance.transform;
			for (int i = 0; i < 4 && t != null; i++, t = t.parent)
			{
				Transform glints = t.Find(ExtraUpgrades.ShineName);
				if (glints != null) foreach (Renderer r in glints.GetComponentsInChildren<Renderer>(true)) r.enabled = state;
			}
			foreach (Renderer r in __instance.GetComponentsInChildren<Renderer>(true)) if (UpgradeParts.IsPart(r)) r.enabled = state;
		}
	}

	/// <summary>Marine binoculars' night view, after Raft set the picture's own exposure for the time of day.</summary>
	[HarmonyPatch(typeof(SkyManager), "HandleEnvironmentLight")]
	static class FogSightExposurePatch
	{
		static void Postfix(PostProcessingProfile ___postProcessingProfile) { FogSight.LendView(___postProcessingProfile); }
	}

	/// <summary>How high Raft's sun stands (Marine binoculars' night view, FogSight).</summary>
	[HarmonyPatch(typeof(AzureSkyController), "Update")]
	static class FogSightNightPatch
	{
		static void Postfix(AzureSkyController __instance) { if (__instance.sunTransform != null) FogSight.Sun = -__instance.sunTransform.forward.y; }
	}
}
