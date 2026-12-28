using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The world option A level every 5 days (the user, 12-24): on day 5, 10, 15... every player of the world goes up one level,
	/// those away too (their level waits in the world). Only while the level up system is on: with it off nothing happens, and
	/// the days that went by are not made up for when it comes on. The host counts the days (Mark, saved as @daylevels=) and
	/// gives the levels (PlayerLevels.GiveDayLevels).
	/// </summary>
	public static class DayLevels
	{
		public const int Every = 5;

		public static bool On { get { return WorldOptions.On(WorldOptions.DayLevels); } }

		/// <summary>Tests: the day in place of Raft's.</summary>
		internal static int? TestDay;
		public static int Today { get { if (TestDay.HasValue) return TestDay.Value; try { return WorldManager.DayCounter; } catch { return 0; } } }

		/// <summary>How many times 5 days are counted already (-1: the option isn't on).</summary>
		public static int Mark = -1;
		static float nextCheck, worldSince = -1f;

		public static void Reset() { Mark = -1; worldSince = -1f; TestDay = null; }

		public static void Tick()
		{
			if (Time.time < nextCheck) return;
			nextCheck = Time.time + 1f;
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost || RAPI.GetLocalPlayer() == null) { worldSince = -1f; return; }
			if (worldSince < 0f) worldSince = Time.time;
			if (!On) { Mark = -1; return; }
			// (the world's day is there once the player is)
			if (Time.time - worldSince < 5f) return;
			int day = Today, now = day / Every;
			if (Mark < 0) { Mark = now; IslandWorldState.Save(); return; }
			if (now <= Mark) return;
			int levels = now - Mark;
			Mark = now;
			if (PlayerLevels.On) PlayerLevels.GiveDayLevels(now * Every, levels);
			IslandWorldState.Save();
		}

		internal static bool ReadLine(string key, string value)
		{
			if (key != "daylevels") return false;
			if (!int.TryParse((value ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out Mark)) Mark = -1;
			return true;
		}

		internal static IEnumerable<string> WriteLines()
		{
			if (Mark >= 0) yield return "@daylevels=" + Mark.ToString(CultureInfo.InvariantCulture);
		}
	}
}
