using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIFogSight", docs: "Dev, in game (host): Binoculars see through fog (PF9). Checks the factors, the Marine binoculars upgrade and that plan steps count it as binoculars, then in the world: the haze closer, binoculars/telescope/marine further, a fog bank kept, the night lift with Marine binoculars, and Raft's fog back with the option off.")]
		public static void FogSightCommand(string[] args) { StartTest(FogSightRoutine()); }

		static IEnumerator SeenRoutine(Action<float> result)
		{
			yield return new WaitForEndOfFrame();
			var t = new Texture2D(Screen.width / 2, Screen.height / 2, TextureFormat.RGB24, false); t.ReadPixels(new Rect(Screen.width / 4, Screen.height / 3, t.width, t.height), 0, 0); t.Apply();
			Color32[] px = t.GetPixels32(); double sum = 0; for (int i = 0; i < px.Length; i += 7) sum += px[i].r + px[i].g + px[i].b; UnityEngine.Object.Destroy(t); result((float)(sum / (px.Length / 7 + 1) / 3.0));
		}

		static IEnumerator FogSightRoutine()
		{
			bool ok = true;
			// Pure parts
			Check(ref ok, FogSight.FactorFor("") < 1f && FogSight.FactorFor("binoculars") > 1f && FogSight.FactorFor("telescope") > FogSight.FactorFor("binoculars") && FogSight.FactorFor("marine") > FogSight.FactorFor("telescope"), "haze < 1 < binoculars < telescope < marine");
			Check(ref ok, FogSight.LookOf("Binoculars") == "binoculars" && FogSight.LookOf(ExtraUpgrades.TelescopeName) == "telescope" && FogSight.LookOf(ExtraUpgrades.MarineName) == "marine" && FogSight.LookOf("Hammer") == "" && FogSight.LookOf(null) == "", "what each item looks through");
			Check(ref ok, Mathf.Abs(FogSight.WithBank(0.7f, 1f) - 1f) < 0.001f && Mathf.Abs(FogSight.WithBank(0.7f, 0f) - 0.7f) < 0.001f && Mathf.Abs(FogSight.WithBank(1.5f, 1f) - 1.5f) < 0.001f, "the haze fades out in a fog bank, the binoculars still see further");
			ExtraUpgrades.Upgrade m = ExtraUpgrades.Find(ExtraUpgrades.MarineName);
			Check(ref ok, m != null && m.Index == ExtraUpgrades.MarineIndex && m.BaseName == "Binoculars" && m.ExtraCostItem == "TitaniumIngot", "Marine binoculars: an upgrade of the binoculars, made with titanium");
			Check(ref ok, GapChecks.NameMatches(ExtraUpgrades.MarineName, "Binoculars") && GapChecks.NameMatches(ExtraUpgrades.TelescopeName, "Binoculars"), "a holds|Binoculars check takes the telescope and Marine binoculars");
			global::DynamicIslands.Editor.RaftFeatures.Tool tool = global::DynamicIslands.Editor.RaftFeatures.ToolOf(ExtraUpgrades.MarineName);
			Check(ref ok, tool != null && tool.Item == global::DynamicIslands.Editor.RaftFeatures.BinocularsItem && global::DynamicIslands.Editor.RaftFeatures.ToolOf(ExtraUpgrades.TelescopeName) == tool, "plan checker: the telescope and Marine binoculars are the binoculars tool");

			if (CustomIslandSpawner.RaftPosition == null || !Raft_Network.IsHost || Camera.main == null) { Fail("fog sight: run in a world, as the host"); yield break; }
			yield return EnsureAlive();
			OnRaftCommand();
			yield return new WaitForSeconds(1.5f);
			if (Camera.main == null || Camera.main.transform.position.y < -0.6f) { Fail("fog sight: the camera is under water"); yield break; }
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			// (how bright the picture really is: the middle of the screen, without the hotbar)
			float seen = 0f; Func<IEnumerator> look1 = null; look1 = () => SeenRoutine(v => seen = v);
			try
			{
				FogBanks.Reset();
				FogBanks.TestTarget = 0f;
				FogSight.Reset();
				SetHour(12f);
				yield return new WaitForSeconds(1.5f);
				float raft = FogSight.RaftDistance;
				Check(ref ok, Mathf.Abs(FogSight.ShownDistance - raft) < 1f, "option off: Raft's own fog (" + raft.ToString("F0") + ")");

				var set = new HashSet<string>(optionsBefore); set.Add(WorldOptions.FogSight); WorldOptions.Set(set);
				FogSight.TestInstant = true;
				foreach (string look in new[] { "", "binoculars", "telescope", "marine" })
				{
					FogSight.TestLook = look;
					yield return new WaitForSeconds(1f);
					float f = FogSight.FactorFor(look), want = FogSight.RaftDistance * f;
					Check(ref ok, Mathf.Abs(FogSight.Factor - f) < 0.001f && Mathf.Abs(FogSight.ShownDistance - want) < Mathf.Max(1f, want * 0.02f),
						(look == "" ? "the eyes" : look) + ": fog at " + FogSight.ShownDistance.ToString("F0") + " (Raft's " + FogSight.RaftDistance.ToString("F0") + " x " + f.ToString("F2") + ")");
				}
				// Eased, not jumping: from marine back to the eyes takes a few frames
				FogSight.TestInstant = false;
				FogSight.TestLook = "";
				yield return null; yield return null;
				Check(ref ok, FogSight.Factor > FogSight.HazeFactor + 0.01f, "lowering the binoculars eases back (" + FogSight.Factor.ToString("F2") + ")");
				yield return new WaitForSeconds(1f);
				Check(ref ok, Mathf.Abs(FogSight.Factor - FogSight.HazeFactor) < 0.001f, "and settles on the haze");

				// A fog bank: the haze doesn't thin it further, binoculars still see a little further
				FogSight.TestInstant = true;
				FogBanks.TestVisibility = 60f; FogBanks.TestInstant = true; FogBanks.TestTarget = 1f;
				yield return new WaitForSeconds(1.5f);
				Check(ref ok, FogBanks.Weight > 0.99f && Mathf.Abs(FogSight.ShownDistance - FogSight.RaftDistance) < 1f, "in a fog bank the eyes see the bank's fog (" + FogSight.ShownDistance.ToString("F0") + ")");
				FogSight.TestLook = "telescope";
				yield return new WaitForSeconds(1f);
				Check(ref ok, FogSight.ShownDistance > FogSight.RaftDistance * 1.4f, "the telescope sees further into the bank (" + FogSight.ShownDistance.ToString("F0") + " of " + FogSight.RaftDistance.ToString("F0") + ")");
				FogBanks.TestTarget = 0f;
				yield return new WaitForSeconds(1.5f);

				// Night: Marine binoculars lift the light
				SetHour(0.5f);
				FogSight.TestLook = "binoculars";
				yield return new WaitForSeconds(2f);
				yield return look1(); float dark = seen;
				FogSight.TestLook = "marine";
				yield return new WaitForSeconds(1f);
				yield return look1(); float lit = seen;
				Check(ref ok, FogSight.NightLift > 0.99f && lit > dark * 1.7f, "Marine binoculars lighten the night (picture " + dark.ToString("F2") + " -> " + lit.ToString("F2") + ")");
				FogSight.TestLook = "";
				yield return new WaitForSeconds(1f);
				yield return look1(); Check(ref ok, FogSight.NightLift == 0f && FogSight.Stops == 0f && Mathf.Abs(seen - dark) < dark * 0.3f, "lowered: Raft's own night (" + seen.ToString("F2") + ")");

				// Option off: everything back
				WorldOptions.Set(optionsBefore);
				SetHour(12f);
				yield return new WaitForSeconds(1.5f);
				Check(ref ok, FogSight.Factor == 1f && Mathf.Abs(FogSight.ShownDistance - FogSight.RaftDistance) < 1f, "option off: Raft's fog back (" + FogSight.ShownDistance.ToString("F0") + ")");

				// ... but Marine binoculars lighten the night in every world, and by day nothing changes
				set.Remove(WorldOptions.FogSight); WorldOptions.Set(set); FogSight.TestInstant = true; FogSight.TestLook = "";
				yield return new WaitForSeconds(1f); yield return look1(); float day = seen; FogSight.TestLook = "marine"; yield return new WaitForSeconds(1f); yield return look1();
				Check(ref ok, FogSight.Stops == 0f && Mathf.Abs(seen - day) < day * 0.15f, "option off, by day: Raft's own light (" + day.ToString("F2") + " -> " + seen.ToString("F2") + ")");
				SetHour(0.5f); FogSight.TestLook = ""; yield return new WaitForSeconds(2f); yield return look1(); dark = seen; Shot("binoculars_night_eyes"); yield return new WaitForSeconds(0.6f);
				FogSight.TestLook = "marine"; yield return new WaitForSeconds(1f); yield return look1(); lit = seen; Shot("binoculars_night_marine"); yield return new WaitForSeconds(0.6f);
				Check(ref ok, lit > dark * 1.7f && Mathf.Abs(FogSight.ShownDistance - FogSight.RaftDistance) < 1f, "option off, at night: lighter all the same, Raft's own fog (picture " + dark.ToString("F2") + " -> " + lit.ToString("F2") + ")");
				foreach (float h in new[] { 18.5f, 19.5f, 20.5f, 5.5f, 6.5f }) { SetHour(h); yield return new WaitForSeconds(0.7f); Log("  hour " + h + ": sun " + FogSight.Sun.ToString("F2") + ", " + FogSight.Stops.ToString("F1") + " stops brighter"); }
				FogSight.TestLook = null; SetHour(12f);

				// Raised for real: neither glints nor parts of the upgrade before the eyes, lowered both are back
				Network_Player me = RAPI.GetLocalPlayer(); Hotbar bar = Traverse.Create(me.Inventory).Field("hotbar").GetValue<Hotbar>(); Slot into = me.Inventory.allSlots[0]; ItemInstance was = into.itemInstance;
				foreach (string name in new[] { ExtraUpgrades.TelescopeName, ExtraUpgrades.MarineName })
				{
					Item_Base item = ItemManager.GetItemByName(name); into.SetItem(new ItemInstance(item, 1, item.MaxUses)); bar.SetSelectedSlotIndex(0); bar.ReselectCurrentSlot(); yield return new WaitForSeconds(1.5f);
					Binoculars held = me.GetComponentsInChildren<Binoculars>(false).FirstOrDefault(); if (held == null) { Check(ref ok, false, name + ": held"); continue; }
					Transform t = held.transform; Transform glints = null; for (int i = 0; i < 4 && t != null && glints == null; i++, t = t.parent) glints = t.Find(ExtraUpgrades.ShineName);
					List<Renderer> extra = held.GetComponentsInChildren<Renderer>(true).Where(x => UpgradeParts.IsPart(x)).ToList(); if (glints != null) extra.AddRange(glints.GetComponentsInChildren<Renderer>(true));
					var state = HarmonyLib.AccessTools.Method(typeof(Binoculars), "SetRenderState");
					Check(ref ok, extra.Count > 1 && glints != null && extra.All(x => x.enabled), name + " in the hand: " + extra.Count + " parts and glints, all shown");
					state.Invoke(held, new object[] { false }); yield return new WaitForSeconds(0.5f);
					Check(ref ok, extra.All(x => !x.enabled), name + " raised: none of them before the eyes"); Shot("binoculars_raised_" + name); yield return new WaitForSeconds(0.6f);
					state.Invoke(held, new object[] { true }); yield return new WaitForSeconds(0.5f);
					Check(ref ok, extra.All(x => x.enabled), name + " lowered: all back");
				}
				into.SetItem(was); bar.ReselectCurrentSlot();
			}
			finally { FogSight.Reset(); FogBanks.Reset(); WorldOptions.Set(optionsBefore); }
			if (ok) Log("PASS: fog sight"); else Fail("fog sight");
		}
	}
}
