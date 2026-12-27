using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// How fast hunger and thirst go down in a world: -10 to +25 % in steps of 5 (0 = Raft's own, nothing changed). A world
	/// rule like the build cost: chosen in the World settings window, saved with the world ("@hungerrate="), sent by the host
	/// with the world rules (Data "hunger="). Every machine changes only its own player's loss (HungerRatePatch).
	/// </summary>
	public static class HungerRate
	{
		public const int Min = -10, Max = 25, Step = 5;

		/// <summary>The current world's percent (clients get the host's): above 0 faster, below slower.</summary>
		public static int Current;
		/// <summary>Chosen in the New Game box for the world being created (null = the last choice, Default).</summary>
		public static int? Pending;

		static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [hunger] " + msg); }

		/// <summary>Within -10..25, on the nearest step.</summary>
		public static int Clamp(int percent) { return Mathf.RoundToInt(Mathf.Clamp(percent, Min, Max) / (float)Step) * Step; }

		/// <summary>What Raft's loss per second is multiplied by.</summary>
		public static float Factor(int percent) { return 1f + percent / 100f; }

		public static string Describe(int percent) { return percent == 0 ? "Raft's own" : Math.Abs(percent) + "% " + (percent > 0 ? "faster" : "slower"); }

		/// <summary>The "?" next to the slider.</summary>
		public static string HelpText
		{
			get
			{
				return "How fast food and water run down in this world. Raft's own (0%) is the normal game. " +
					"10% slower: the hunger and thirst bars go down 10% slower, so you eat and drink less often. " +
					"15% faster: they go down 15% faster.\n" +
					"Food and drink fill the bars as much as in Raft. With the level up system on, the points spent on Hunger and Thirst work as well.\n" +
					"Every player in the world has the same: players who join get the host's setting. " +
					"The host can change it later (Esc > Custom Islands, or the console command HungerRate, F10).";
			}
		}

		/// <summary>The percent last chosen in the New Game box (0 until one was).</summary>
		public static int Default
		{
			get { int p; return int.TryParse(WorldRules.ReadDefault("hungerrate") ?? "", NumberStyles.Integer, CultureInfo.InvariantCulture, out p) ? Clamp(p) : 0; }
		}

		public static void SaveDefault(int percent) { WorldRules.SaveDefault("hungerrate", Clamp(percent).ToString(CultureInfo.InvariantCulture)); }

		internal static void Reset(bool newWorld)
		{
			if (newWorld)
			{
				Current = Clamp(Pending ?? Default);
				Pending = null;
				Log("New world '" + SaveAndLoad.CurrentGameFileName + "': hunger and thirst " + Describe(Current));
				if (Current != 0) DynamicIslands.Notify("Hunger and thirst in this world: " + Describe(Current));
			}
			else Current = 0;
		}

		internal static bool ReadLine(string key, string value)
		{
			if (!key.Equals("hungerrate", StringComparison.OrdinalIgnoreCase)) return false;
			int p;
			if (!int.TryParse(value.Trim().TrimEnd('%'), NumberStyles.Integer, CultureInfo.InvariantCulture, out p)) { Debug.LogWarning("[CUSTOM ISLANDS] Unknown hunger rate '" + value + "' in the world file: Raft's own"); p = 0; }
			Current = Clamp(p);
			Log("This world's hunger and thirst: " + Describe(Current));
			return true;
		}

		internal static IEnumerable<string> WriteLines()
		{
			if (Current != 0) yield return "@hungerrate=" + Current.ToString(CultureInfo.InvariantCulture);
		}

		internal static bool HasState { get { return Current != 0; } }

		/// <summary>Host: changes the current world's percent (Esc window, the HungerRate command, tests) and tells everyone.</summary>
		public static void Set(int percent)
		{
			Current = Clamp(percent);
			Log("Hunger and thirst in this world: " + Describe(Current));
			WorldRules.Broadcast();
			IslandWorldState.Save();
		}

		/// <summary>The part of the world rules message's Data.</summary>
		internal static string Data() { return ";hunger=" + Current.ToString(CultureInfo.InvariantCulture); }

		internal static void FromHost(int percent)
		{
			int before = Current;
			Current = Clamp(percent);
			Log("The host's hunger and thirst: " + Describe(Current));
			if (Current != before) DynamicIslands.Notify("Hunger and thirst in this world: " + Describe(Current));
		}

		/// <summary>Client: a host's world arrived; Raft's own until that host's rules come.</summary>
		internal static void OnWorldReceived() { Current = 0; }

		/// <summary>Whether this bar is this machine's player's hunger or thirst.</summary>
		internal static bool IsLocal(Stat_Consumable c)
		{
			Network_Player p = RAPI.GetLocalPlayer();
			if (c == null || p == null || p.Stats == null) return false;
			Stat_Bonus_Consumable hunger = p.Stats.stat_hunger, thirst = p.Stats.stat_thirst;
			return hunger != null && (hunger.normalConsumable == c || hunger.bonusConsumable == c) ||
				thirst != null && (thirst.normalConsumable == c || thirst.bonusConsumable == c);
		}

		[ConsoleCommand(name: "HungerRate", docs: "Hunger and thirst: HungerRate = this world's; HungerRate <-10..25, steps of 5> = they go down that many % faster (below 0: slower), 0 = Raft's own (host), or at the main menu for the next new world")]
		public static void HungerRateCommand(string[] args)
		{
			string arg = args != null ? string.Join(" ", args).Trim().TrimEnd('%') : "";
			bool inGame = LoadSceneManager.IsGameSceneLoaded;
			if (arg.Length > 0)
			{
				int p;
				if (!int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out p) || p != Clamp(p)) { DynamicIslands.Notify("HungerRate: use -10, -5, 0, 5, 10, 15, 20 or 25", true); return; }
				if (!inGame)
				{
					NewWorldRulesBox.HungerPercent = p;
					SaveDefault(p);
					DynamicIslands.Notify("Hunger and thirst in the next new world: " + Describe(p));
					return;
				}
				if (!Raft_Network.IsHost) { DynamicIslands.Notify("Only the host can change hunger and thirst", true); return; }
				Set(p);
				DynamicIslands.Notify("Hunger and thirst in this world: " + Describe(Current));
				return;
			}
			if (inGame) Log("Hunger and thirst in this world: " + Describe(Current));
			else Log("Hunger and thirst in the next new world: " + Describe(NewWorldRulesBox.HungerPercent));
		}
	}

	/// <summary>
	/// This player's hunger and thirst go down at the world's rate. On top of the level up system's own change
	/// (LevelHungerPatch): both multiply, so the order doesn't matter.
	/// </summary>
	[HarmonyPatch(typeof(Stat_Consumable), "LostPerSecond", MethodType.Getter)]
	static class HungerRatePatch
	{
		static bool warned;

		static void Postfix(Stat_Consumable __instance, ref float __result)
		{
			try
			{
				if (HungerRate.Current != 0 && HungerRate.IsLocal(__instance)) __result *= HungerRate.Factor(HungerRate.Current);
			}
			catch (Exception e) { if (!warned) { warned = true; Debug.LogWarning("[CUSTOM ISLANDS] [hunger] " + e.Message); } }
		}
	}
}
