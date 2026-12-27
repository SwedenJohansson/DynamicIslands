using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>Tests of the monsters' heads on Raft's trophy boards (MonsterGearBoards): put up and taken down with Raft's own use key by a player who looks at the board, saved, seen by the other player.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CITrophy", docs: "Dev, world 'CI ...': CITrophy up [pics] (host: a wall of boards on the raft, one for each monster head; each head put up by hand: use key, the board looked at), pics (pictures of each: front, slanted, side), down (each taken down again), apart (a board taken apart gives its head back), check (after save and load: the same heads hang there), guest (the joined player: takes two down and puts them up again); add head names for only those")]
		public static void TrophyCommand(string[] args) { StartTest(TrophyRoutine(args ?? new string[0])); }
		[ConsoleCommand(name: "CITrophyState", docs: "Dev, two players: 'TROPHY' lines: every trophy board on the raft and what this machine shows on it")]
		public static void TrophyStateCommand() { foreach (TrophyHolder h in TrophyAll()) Log("TROPHY " + h.ObjectIndex + " " + TrophySize(h) + " " + TrophySeen(h)); Log("TROPHY end"); }
		[ConsoleCommand(name: "CITrophyPlace", docs: "Dev: tries another place for a head on its board: CITrophyPlace <item> \"Board model/joint x,y,z rx,ry,rz scale;...\" (as MonsterGearBoards.Places); the boards here are made anew by 'CITrophy up'")]
		public static void TrophyPlaceCommand(string[] args)
		{
			if (args == null || args.Length < 2) { Fail("CITrophyPlace <item> <place>"); return; }
			MonsterGearBoards.Tried[args[0]] = string.Join(" ", args.Skip(1).ToArray()).Trim('"'); Log("PASS: trophy place " + args[0] + " " + MonsterGearBoards.PlaceOf(args[0]));
		}

		static readonly List<string> trophyWrong = new List<string>(); static string trophyHung;
		static void TrophyCheck(bool ok, string what) { Log((ok ? "  " : "  WRONG: ") + what); if (!ok) trophyWrong.Add(what); }
		static List<TrophyHolder> TrophyAll() { return UnityEngine.Object.FindObjectsOfType<TrophyHolder>().Where(h => h.GetComponentInParent<Block>() != null).OrderBy(h => h.GetComponentInParent<Block>().transform.localPosition.x).ToList(); }
		static string TrophySize(TrophyHolder h) { Item_Base b = h.GetComponentInParent<Block>().buildableItem; return b != null ? b.UniqueName.Replace("Placeable_TrophyBoard_", "") : "?"; }
		static ItemModelConnection[] TrophyRows(TrophyHolder h) { return Traverse.Create(Traverse.Create(h).Field("itemObjectEnabler").GetValue<ItemObjectEnabler>()).Field("itemConnections").GetValue<ItemModelConnection[]>(); }
		/// <summary>What is really to be seen on a board: the item it says it has, and the models switched on and drawn.</summary>
		static string TrophySeen(TrophyHolder h)
		{
			Item_Base i = h.GetCurrentItem(); var on = TrophyRows(h).Where(c => c != null && c.model != null && c.model.activeInHierarchy).ToList();
			return (i != null ? i.UniqueName : "empty") + " shows " + string.Join("+", on.Select(c => c.item.UniqueName + (c.model.GetComponentsInChildren<MeshFilter>().Any(f => f.sharedMesh != null && f.GetComponent<Renderer>().enabled) ? "" : "(nothing drawn)")).ToArray());
		}
		static List<Upgrade> TrophyHeads(string[] args) { List<Upgrade> all = MonsterGear.Items.Where(u => u.Item != null && MonsterGearBoards.BoardOf(u.Name) != null).ToList(), some = all.Where(u => args.Contains(u.Name)).ToList(); return some.Count > 0 ? some : all; }

		// Raft's use key, as TrophyHolder reads it: pressed in the frame trophyPress
		static int trophyPress = -1; static MethodInfo trophyWas;
		static bool TrophyPressed(object cfg, object action, string id) { return id == "Interact" && Time.frameCount == trophyPress || (bool)trophyWas.Invoke(cfg, new[] { action, id }); }
		static IEnumerable<CodeInstruction> TrophyKeys(IEnumerable<CodeInstruction> code)
		{
			foreach (CodeInstruction c in code) { if ((c.opcode == OpCodes.Callvirt || c.opcode == OpCodes.Call) && Equals(c.operand, trophyWas)) { c.opcode = OpCodes.Call; c.operand = AccessTools.Method(typeof(DevTests), "TrophyPressed"); } yield return c; }
		}

		static bool TrophyHold(Network_Player me, Item_Base item)
		{
			Hotbar hotbar = me.Inventory.hotbar; Slot s = me.Inventory.allSlots.Take(me.Inventory.hotslotCount).FirstOrDefault(x => x != null && !x.IsEmpty && x.itemInstance.baseItem.UniqueIndex == item.UniqueIndex);
			if (s == null || hotbar == null) return false;
			hotbar.SetSelectedSlotIndex(me.Inventory.allSlots.IndexOf(s)); hotbar.ReselectCurrentSlot(); return true;
		}
		static void TrophyRoom(Network_Player me) { foreach (Slot s in me.Inventory.allSlots.Take(me.Inventory.hotslotCount).Where(x => x != null && !x.IsEmpty).ToList()) s.Reset(); }

		/// <summary>The player stands before the board, looks at it and presses the use key once.</summary>
		static IEnumerator TrophyUse(Network_Player me, TrophyHolder h)
		{
			Transform b = h.GetComponentInParent<Block>().transform; BoxCollider touch = h.GetComponent<BoxCollider>(); Vector3 look = touch != null ? h.transform.TransformPoint(touch.center) : b.position;
			Vector3 feet = look + b.forward * 1.9f; feet.y = b.position.y - 1.35f; HauntStand(me, feet, look); yield return new WaitForSeconds(0.35f); LookAt(me, look); yield return new WaitForSeconds(0.25f);
			trophyPress = Time.frameCount + 1; yield return new WaitForSeconds(0.4f);
		}

		static IEnumerator TrophyRoutine(string[] args)
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null || Raft_Network.IsHost && !CvInTestWorld("trophy boards")) { Fail("trophy: needs a world 'CI ...'"); yield break; }
			trophyWrong.Clear(); string what = args.Length > 0 ? args[0] : "up"; List<Upgrade> heads = TrophyHeads(args); AzureSkyHour(12f); yield return EnsureAlive(); KeepAlive(me);
			var harmony = new Harmony("ci.trophy"); trophyWas = CuInput("WasPressedThisFrame"); MethodInfo rayed = AccessTools.Method(typeof(TrophyHolder), "OnIsRayed");
			harmony.Patch(rayed, transpiler: new HarmonyMethod(AccessTools.Method(typeof(DevTests), "TrophyKeys")));
			IEnumerator run = what == "up" ? TrophyUp(me, heads, args.Contains("pics")) : what == "pics" ? TrophyPics(heads) : what == "down" ? TrophyDown(me) : what == "apart" ? TrophyApart(me) : what == "check" ? TrophyLoaded() : what == "guest" ? TrophyGuest(me) : null;
			if (run == null) trophyWrong.Add("no part " + what); else yield return run;
			harmony.Unpatch(rayed, HarmonyPatchType.Transpiler, "ci.trophy"); trophyPress = -1;
			if (trophyWrong.Count == 0) Log("PASS: trophy " + what); else Fail("trophy " + what + ": " + string.Join("; ", trophyWrong.ToArray()));
		}

		static IEnumerator TrophyUp(Network_Player me, List<Upgrade> heads, bool pics)
		{
			foreach (TrophyHolder old in TrophyAll()) BlockCreator.RemoveBlock(old.GetComponentInParent<Block>(), null, false);
			yield return new WaitForSeconds(0.5f);
			int cells = Mathf.CeilToInt(heads.Count * 1.8f / 1.5f) + 1;
			if (!BlockCreator.GetPlacedBlocks().Any(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Wall_Wood"))
				for (int c = 0; c < cells; c++) { for (int z = 2; z < 5; z++) GfBlock("Block_Foundation", new Vector3(c * 1.5f, 0f, z * 1.5f), 0f); GfBlock("Block_Wall_Wood", new Vector3(c * 1.5f, 0f, 2f * 1.5f - 0.75f), 0f); if (c % 4 == 0) yield return null; }
			yield return new WaitForSeconds(0.5f);
			for (int i = 0; i < heads.Count; i++) GfBlock("Placeable_TrophyBoard_" + MonsterGearBoards.BoardOf(heads[i].Name), new Vector3(i * 1.8f, 1.35f, 2f * 1.5f - 0.75f + 0.09f), 0f);
			yield return new WaitForSeconds(1f); List<TrophyHolder> boards = TrophyAll(); TrophyCheck(boards.Count == heads.Count, boards.Count + " boards of " + heads.Count);
			for (int i = 0; i < Mathf.Min(boards.Count, heads.Count); i++)
			{
				TrophyHolder h = boards[i]; Item_Base item = heads[i].Item; string name = heads[i].Name; TrophyRoom(me); me.Inventory.AddItem(name, 1); int had = me.Inventory.GetItemCount(name);
				if (!TrophyHold(me, item)) { TrophyCheck(false, name + ": not in the hand"); continue; }
				yield return TrophyUse(me, h); TrophyCheck(h.IsOccupied && h.GetCurrentItem() != null && h.GetCurrentItem().UniqueIndex == item.UniqueIndex, name + ": hung on the " + TrophySize(h) + " board with the use key");
				TrophyCheck(me.Inventory.GetItemCount(name) == had - 1, name + ": out of the bag (" + had + " -> " + me.Inventory.GetItemCount(name) + ")"); if (!h.IsOccupied) { TrophyTell(me, h); continue; }
				float t = 0f; for (; t < 20f && TrophySeen(h) != name + " shows " + name; t += 0.1f) yield return new WaitForSeconds(0.1f);
				ItemModelConnection row = TrophyRows(h).First(c => c.item.UniqueIndex == item.UniqueIndex); Transform b = h.GetComponentInParent<Block>().transform;
				TrophyCheck(row.model.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).All(f => f.sharedMesh.vertices.All(p => b.InverseTransformPoint(f.transform.TransformPoint(p)).z > 0.02f)), name + ": nothing of it reaches behind the board");
				TrophyCheck(TrophySeen(h) == name + " shows " + name, name + ": " + TrophySeen(h) + " after " + t.ToString("F1") + " s, " + GearBoardBox(b, row.model.GetComponentsInChildren<MeshFilter>()));
			}
			// (only on the board of its size: the others say no)
			foreach (TrophyHolder h in boards) { string no = string.Join(",", heads.Where(u => (MonsterGearBoards.BoardOf(u.Name) == TrophySize(h)) != Traverse.Create(h).Field("itemObjectEnabler").GetValue<ItemObjectEnabler>().DoesAcceptItem(u.Item)).Select(u => u.Name).ToArray()); if (no.Length > 0) TrophyCheck(false, "the " + TrophySize(h) + " board is wrong about " + no); }
			trophyHung = TrophyList(); Log("  hung: " + trophyHung); if (pics) yield return TrophyPics(heads);
		}
		static void TrophyTell(Network_Player me, TrophyHolder h) { RaycastHit hit; Transform c = me.CameraTransform; Log("  (looks at " + (Physics.Raycast(c.position, c.forward, out hit, 6f) ? hit.collider.name + " at " + hit.distance.ToString("F2") : "nothing") + ", player " + me.transform.position.ToString("F1") + ", board " + h.transform.position.ToString("F1") + ")"); }
		static string TrophyList() { return string.Join(", ", TrophyAll().Select(h => TrophySize(h) + " " + TrophySeen(h)).ToArray()); }

		static IEnumerator TrophyPics(List<Upgrade> heads)
		{
			AzureSkyHour(12f); yield return new WaitForSeconds(0.5f);
			foreach (TrophyHolder h in TrophyAll())
			{
				Item_Base i = h.GetCurrentItem(); if (i == null || !heads.Any(u => u.Item.UniqueIndex == i.UniqueIndex)) continue;
				Transform b = h.GetComponentInParent<Block>().transform; pictureRides = b; List<Renderer> others = TrophyAll().Where(x => x != h).SelectMany(x => x.GetComponentInParent<Block>().GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToList(); foreach (Renderer r in others) r.enabled = false; // (the next one stands in the way of the side view)
				foreach (var from in new Dictionary<string, Vector3> { { "front", new Vector3(0f, 0.1f, 2.5f) }, { "slant", new Vector3(1.6f, 0.35f, 1.9f) }, { "side", new Vector3(2.3f, 0f, 0.5f) } })
					yield return PlayPicture("trophy_" + i.UniqueName.Replace("DI_Head", "") + "_" + from.Key, b.TransformVector(from.Value), b.TransformVector(new Vector3(0f, 0f, 0.3f)));
				foreach (Renderer r in others) if (r != null) r.enabled = true;
				pictureRides = null;
			}
		}

		static IEnumerator TrophyDown(Network_Player me)
		{
			foreach (TrophyHolder h in TrophyAll())
			{
				Item_Base i = h.GetCurrentItem(); if (i == null) continue; TrophyRoom(me); int had = me.Inventory.GetItemCount(i.UniqueName);
				yield return TrophyUse(me, h); for (float t = 0f; t < 3f && h.IsOccupied; t += 0.1f) yield return new WaitForSeconds(0.1f);
				TrophyCheck(!h.IsOccupied && TrophySeen(h) == "empty shows " && me.Inventory.GetItemCount(i.UniqueName) == had + 1, i.UniqueName + " taken down: " + TrophySeen(h) + ", in the bag " + had + " -> " + me.Inventory.GetItemCount(i.UniqueName));
			}
		}

		static IEnumerator TrophyApart(Network_Player me)
		{
			TrophyHolder h = TrophyAll().FirstOrDefault(x => x.IsOccupied); if (h == null) { trophyWrong.Add("no head hangs"); yield break; }
			string name = h.GetCurrentItem().UniqueName; TrophyRoom(me); int had = me.Inventory.GetItemCount(name); Block b = h.GetComponentInParent<Block>(); RemovePlaceables.ReturnItemsFromBlock(b, me, true);
			TrophyCheck(me.Inventory.GetItemCount(name) == had + 1, "the board taken apart gives " + name + " back: " + had + " -> " + me.Inventory.GetItemCount(name)); BlockCreator.RemoveBlock(b, null, false); yield return new WaitForSeconds(0.5f); trophyHung = TrophyList();
		}

		static IEnumerator TrophyLoaded()
		{
			for (float t = 0f; t < 25f && TrophyList() != trophyHung; t += 0.5f) yield return new WaitForSeconds(0.5f);
			TrophyCheck(trophyHung != null && TrophyList() == trophyHung, "after loading: " + TrophyList());
		}

		static IEnumerator TrophyGuest(Network_Player me)
		{
			if (Raft_Network.IsHost) { trophyWrong.Add("run it on the joined player"); yield break; }
			foreach (TrophyHolder h in TrophyAll().Where(x => x.IsOccupied).Take(2).ToList())
			{
				Item_Base i = h.GetCurrentItem(); TrophyRoom(me); yield return TrophyUse(me, h); for (float t = 0f; t < 5f && h.IsOccupied; t += 0.1f) yield return new WaitForSeconds(0.1f);
				TrophyCheck(!h.IsOccupied && me.Inventory.GetItemCount(i.UniqueName) == 1, i.UniqueName + " taken down by the joined player: " + TrophySeen(h) + ", in the bag " + me.Inventory.GetItemCount(i.UniqueName));
				if (h.IsOccupied || !TrophyHold(me, i)) { TrophyTell(me, h); continue; }
				yield return TrophyUse(me, h); for (float t = 0f; t < 8f && TrophySeen(h) != i.UniqueName + " shows " + i.UniqueName; t += 0.1f) yield return new WaitForSeconds(0.1f);
				TrophyCheck(TrophySeen(h) == i.UniqueName + " shows " + i.UniqueName && me.Inventory.GetItemCount(i.UniqueName) == 0, i.UniqueName + " hung up again by the joined player: " + TrophySeen(h));
			}
		}
	}
}
