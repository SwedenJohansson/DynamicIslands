using System;
using System.Collections;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>3.6.4 player reports: an upgraded item counts for a "has" check; a notebook tab shows its own island's number.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIPlayersList", docs: "Dev, in game: 3.6.4 - Players.All (from Raft's list of players) holds the same players as the old scene-wide search; both timed")]
		public static void PlayersListCommand(string[] args)
		{
			if (RAPI.GetLocalPlayer() == null) { Fail("players list: in a world"); return; }
			var sw = System.Diagnostics.Stopwatch.StartNew();
			Network_Player[] scene = Players.FindInScene();
			double sceneMs = sw.Elapsed.TotalMilliseconds;
			sw.Reset(); sw.Start();
			Network_Player[] all = (Network_Player[])typeof(Players).GetMethod("Find", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
			double listMs = sw.Elapsed.TotalMilliseconds;
			Log("  scene search: " + scene.Length + " players in " + sceneMs.ToString("F2") + " ms; Raft's list: " + all.Length + " in " + listMs.ToString("F3") + " ms");
			bool ok = true;
			Check(ref ok, all.Length == scene.Length && scene.All(p => all.Contains(p)), "the same players (" + string.Join(", ", all.Select(p => p.steamID.Id.ToString()).ToArray()) + ")");
			Check(ref ok, all.Contains(RAPI.GetLocalPlayer()), "the local player is in it");
			Log(ok ? "PASS: players list" : "FAIL: players list");
		}

		[ConsoleCommand(name: "CIHasUpgraded", docs: "Dev, in game: 3.6.4 - a 'has|Machete|1' check holds with the plain machete or the upgrade table's Titanium machete, not with neither; 'take' wants the item itself")]
		public static void HasUpgradedCommand(string[] args)
		{
			Network_Player p = RAPI.GetLocalPlayer();
			if (p == null) { Fail("has upgraded: in a world"); return; }
			PlayerInventory inv = p.Inventory;
			ExtraUpgrades.Upgrade ti = ExtraUpgrades.All.FirstOrDefault(u => u.BaseName == "Machete" && u.Item != null);
			if (ti == null) { Fail("has upgraded: no registered machete upgrade"); return; }
			int plain0 = inv.GetItemCount("Machete"), ti0 = inv.GetItemCount(ti.Name);
			if (plain0 > 0) inv.RemoveItem("Machete", plain0);
			if (ti0 > 0) inv.RemoveItem(ti.Name, ti0);
			bool ok = true;
			ObjCheck has = ObjCheck.Parse("has|Machete|1"), take = ObjCheck.Parse("take|Machete|1");
			Check(ref ok, !Behaviours.CheckNow(null, 0, has), "neither machete: the check fails");
			inv.AddItem(ti.Name, 1);
			Check(ref ok, Behaviours.CheckNow(null, 0, has), "the " + ti.Name + " counts for has|Machete");
			Check(ref ok, !Behaviours.CheckNow(null, 0, take), "... but not for take|Machete (the item itself is taken)");
			inv.RemoveItem(ti.Name, 1);
			inv.AddItem("Machete", 1);
			Check(ref ok, Behaviours.CheckNow(null, 0, has), "the plain machete still counts");
			inv.RemoveItem("Machete", 1);
			if (plain0 > 0) inv.AddItem("Machete", plain0);
			if (ti0 > 0) inv.AddItem(ti.Name, ti0);
			Log(ok ? "PASS: has upgraded" : "FAIL: has upgraded");
		}

		const string CITabPlan = "rule = cove | type:sandbar | start | receiver:700 | A test signal. | Cove | after:RadioTower | visit\n";

		[ConsoleCommand(name: "CITabOwnFrequency", docs: "Dev, world (host, test world 'CI ...'): 3.6.4 - a chain Radio Tower > plan island > Vasagatan: once the plan island is done the notebook's Vasagatan tab shows Vasagatan's own number (it showed the plan island's)")]
		public static void TabOwnFrequencyCommand(string[] args) { StartTest(TabOwnFrequencyRoutine()); }

		static IEnumerator TabOwnFrequencyRoutine()
		{
			if (!Raft_Network.IsHost || !(SaveAndLoad.CurrentGameFileName ?? "").StartsWith("CI ")) { Fail("tab own frequency: host, in a test world 'CI ...'"); yield break; }
			bool ok = true;
			StoryChain.FromPlan(WorldPlan.Parse("CI tab", CITabPlan));
			IslandWorldState.Save();
			yield return new WaitForSeconds(1f);
			Log("Story chain: " + StoryChain.Describe().Replace("\n", " | "));
			StoryChain.MarkDone("raft:RadioTower");
			StoryChain.Tick();
			yield return new WaitForSeconds(2f);
			string coveFreq = StoryChain.FrequencyOf("cove");
			Check(ref ok, coveFreq != null, "the plan island has a number: " + coveFreq);
			StoryChain.MarkDone("rule:cove");
			StoryChain.Tick();
			yield return new WaitForSeconds(2f);
			RecieverFrequency vf = RecieverFrequency.AllFrequencies.FirstOrDefault(x => x != null && x.chunkPointType == ChunkPointType.Landmark_Vasagatan);
			string vas = vf != null ? vf.ToString() : null;
			Check(ref ok, StoryChain.Unlocked.Contains("raft:Vasagatan"), "the cove done: Vasagatan unlocked");
			string own = StoryChain.OwnFrequencyText(ChunkPointType.Landmark_Vasagatan);
			Check(ref ok, own != null && own == vas && own != coveFreq, "Vasagatan's tab number is its own (" + own + ", Vasagatan " + vas + ", cove " + coveFreq + ")");
			Check(ref ok, StoryChain.FrequencyTextForNote(ChunkPointType.Landmark_Vasagatan) == coveFreq, "the Radio Tower's paper note still leads to the cove (" + StoryChain.FrequencyTextForNote(ChunkPointType.Landmark_Vasagatan) + ")");
			Check(ref ok, StoryChain.OwnFrequencyText(ChunkPointType.Landmark_Balboa) == "#----" || StoryChain.OwnFrequencyText(ChunkPointType.Landmark_Balboa) == null, "Balboa, not unlocked: no number yet (" + StoryChain.OwnFrequencyText(ChunkPointType.Landmark_Balboa) + ")");
			// the notebook's own labels (Raft's tab and pages for Vasagatan)
			NoteBookUI ui = LocalNoteBookUI();
			if (ui != null && !ui.isDisplayed) ui.SetBookActive(true);
			yield return new WaitForSeconds(1f);
			var labels = (ui != null ? ui.GetComponentsInChildren<FrequencyTextMeshProUI>(true) : new FrequencyTextMeshProUI[0]).Where(l => l.frequencyType == ChunkPointType.Landmark_Vasagatan).ToList();
			// (a label not shown yet hasn't had Raft's Start, so it isn't registered: registered here as its Start's postfix does,
			// then a few frames for Raft to write over it if it would)
			foreach (FrequencyTextMeshProUI l in labels) StoryOrder.Register(l, l.frequencyType);
			yield return new WaitForSeconds(1f);
			var texts = labels.Select(l => { object t = HarmonyLib.Traverse.Create(l).Field("frequencyText").GetValue(); return t != null ? (string)HarmonyLib.Traverse.Create(t).Property("text").GetValue() : null; }).ToList();
			Log("Vasagatan labels in the notebook (in book " + QuestBook.InNotebook + "): " + string.Join(" ; ", texts.Select(t => t ?? "null").ToArray()));
			if (QuestBook.InNotebook) Check(ref ok, texts.Count > 0 && texts.All(t => t == vas), "every Vasagatan label in the notebook reads " + vas);
			if (ui != null && ui.isDisplayed) ui.SetBookActive(false);
			Log(ok ? "PASS: tab own frequency" : "FAIL: tab own frequency");
		}
	}
}
