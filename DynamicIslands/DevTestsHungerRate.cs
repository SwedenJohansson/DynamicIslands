using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands
{
	/// <summary>Test for the world setting Hunger and thirst (HungerRate).</summary>
	public static partial class DevTests
	{
		static readonly int[] HungerStops = { -10, -5, 0, 5, 10, 15, 20, 25 };

		[ConsoleCommand(name: "CIHungerRate", docs: "Dev, main menu: the Hunger and thirst slider (0 by default, its eight stops and texts, 'Raft's own' resets it, the last choice). In a world (host, not Creative): every stop's hunger and thirst loss against Raft's own within 1%, back to 0, saved and read again. Ends with [hunger] DONE")]
		public static void HungerRateTest()
		{
			if (LoadSceneManager.IsGameSceneLoaded) HungerRateWorld();
			else StartTest(HungerRateBoxRoutine());
		}

		static IEnumerator HungerRateBoxRoutine()
		{
			bool ok = true;
			NewGameBox box = Resources.FindObjectsOfTypeAll<NewGameBox>().FirstOrDefault(x => x.gameObject.scene.IsValid());
			if (box == null) { Fail("no New Game box (go to the main menu first)"); Log("[hunger] DONE"); yield break; }
			string path = Path.Combine(DynamicIslands.assetpath, WorldRules.DefaultFileName);
			string saved = File.Exists(path) ? File.ReadAllText(path) : null;
			try
			{
				if (saved != null) File.Delete(path);
				NewWorldRulesBox.Forget();
				box.gameObject.SetActive(true);
				try { box.Close(); } catch { }
				box.Open();
				yield return new WaitForSecondsRealtime(0.5f);
				if (WorldSettingsWindow.OpenButton != null) WorldSettingsWindow.OpenButton.onClick.Invoke();
				yield return null; yield return null;

				Slider s = NewWorldRulesBox.HungerSlider;
				Check(ref ok, s != null && s.gameObject.activeInHierarchy && s.wholeNumbers && s.minValue == -2f && s.maxValue == 5f, "a Hunger and thirst slider with eight stops, -10 to 25%");
				if (s != null)
				{
					Text value = s.transform.parent.Find("Top/Value").GetComponent<Text>();
					Check(ref ok, s.value == 0f && NewWorldRulesBox.HungerPercent == 0 && value.text == "Raft's own", "by default it is at 0: " + value.text);
					foreach (int p in HungerStops)
					{
						s.value = p / HungerRate.Step;
						yield return null;
						string want = p == 0 ? "Raft's own" : Math.Abs(p) + "% " + (p < 0 ? "slower" : "faster");
						Check(ref ok, NewWorldRulesBox.HungerPercent == p && value.text == want, p + "%: " + value.text);
					}
					Screenshot(new[] { "hunger_slider" });
					yield return new WaitForSecondsRealtime(1f);
					Button own = WorldSettingsWindow.Window.GetComponentsInChildren<Button>(true).FirstOrDefault(b => UIKit.LabelOf(b) != null && UIKit.LabelOf(b).text == "Raft's own");
					if (own != null) own.onClick.Invoke();
					yield return null;
					Check(ref ok, own != null && s.value == 0f && NewWorldRulesBox.HungerPercent == 0 && value.text == "Raft's own", "'Raft's own' puts it back to 0: " + value.text);
				}
				HungerRate.SaveDefault(-5);
				Check(ref ok, HungerRate.Default == -5, "the last choice is remembered: " + HungerRate.Default + "%");
			}
			finally
			{
				if (saved != null) File.WriteAllText(path, saved); else if (File.Exists(path)) File.Delete(path);
				NewWorldRulesBox.Forget();
				WorldSettingsWindow.Close();
			}
			box.Button_Close();
			if (ok) Log("PASS: hunger and thirst slider"); else Fail("hunger and thirst slider");
			Log("[hunger] DONE");
		}

		static void HungerRateWorld()
		{
			bool ok = true;
			Network_Player player = RAPI.GetLocalPlayer();
			if (!Raft_Network.IsHost || player == null || player.Stats == null) { Fail("hunger and thirst: run as the host in a world"); Log("[hunger] DONE"); return; }
			int before = HungerRate.Current;
			try
			{
				Stat_Consumable[] bars = { player.Stats.stat_hunger.normalConsumable, player.Stats.stat_thirst.normalConsumable, player.Stats.stat_hunger.bonusConsumable, player.Stats.stat_thirst.bonusConsumable };
				string[] names = { "hunger", "thirst", "hunger (bonus)", "thirst (bonus)" };
				foreach (int p in HungerStops)
				{
					// (read in the same frame, with and without)
					HungerRate.Current = 0;
					float[] raft = bars.Select(c => c != null ? c.LostPerSecond : 0f).ToArray();
					HungerRate.Set(p);
					var parts = new List<string>();
					bool right = raft[0] > 0f && raft[1] > 0f;
					for (int i = 0; i < bars.Length; i++)
					{
						if (bars[i] == null) continue;
						float got = bars[i].LostPerSecond, want = raft[i] * (1f + p / 100f);
						right &= Mathf.Abs(got - want) <= Mathf.Abs(want) * 0.01f;
						parts.Add(names[i] + " " + raft[i].ToString("F5", CultureInfo.InvariantCulture) + " -> " + got.ToString("F5", CultureInfo.InvariantCulture) + "/s");
					}
					Check(ref ok, right, HungerRate.Describe(p) + ": " + string.Join(", ", parts.ToArray()));

					// Saved with the world, sent to players, and read again
					string line = p == 0 ? null : "@hungerrate=" + p;
					bool written = File.Exists(WorldFilePath) && File.ReadAllLines(WorldFilePath).Any(l => l.StartsWith("@hungerrate=", StringComparison.Ordinal));
					bool fileRight = p == 0 ? !written : written && File.ReadAllLines(WorldFilePath).Contains(line);
					HungerRate.Current = 0;
					bool read = p == 0 || WorldRules.ReadLine("hungerrate", p.ToString(CultureInfo.InvariantCulture));
					Check(ref ok, fileRight && read && HungerRate.Current == p && WorldRules.Message().Data.Contains(";hunger=" + p),
						p + "%: in the world file (" + (line ?? "no line") + "), read again as " + HungerRate.Current + "%, in the players' message");
				}

				// With the level up system both apply
				bool wasOn = PlayerLevels.On;
				if (!wasOn) PlayerLevels.TurnOn(false);
				LevelRecord kept = PlayerLevels.Mine != null ? PlayerLevels.Mine.Copy() : new LevelRecord();
				try
				{
					var ten = new LevelRecord { Xp = LevelRules.TotalFor(40) };
					ten.Points[LevelRules.Hunger] = 10;
					PlayerLevels.SetMine(ten);
					HungerRate.Current = 0;
					float plain = bars[0].LostPerSecond;
					HungerRate.Current = 20;
					float both = bars[0].LostPerSecond;
					Check(ref ok, plain > 0f && Mathf.Abs(both - plain * 1.2f) <= plain * 0.012f, "with 10 level points in Hunger, 20% faster comes on top: " + plain.ToString("F5", CultureInfo.InvariantCulture) + " -> " + both.ToString("F5", CultureInfo.InvariantCulture) + "/s");
				}
				finally
				{
					PlayerLevels.SetMine(kept);
					if (!wasOn) PlayerLevels.TurnOff();
				}
			}
			catch (Exception e) { Check(ref ok, false, "no exception: " + e); }
			finally { HungerRate.Set(before); }
			if (ok) Log("PASS: hunger and thirst in the world"); else Fail("hunger and thirst in the world");
			Log("[hunger] DONE");
		}
	}
}
