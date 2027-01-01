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
		[ConsoleCommand(name: "CIHeadBoard", docs: "Dev, world 'CI ...': CIHeadBoard up [pics] (host: a wall of boards on the raft, one for each monster head; each head put up by hand: use key, the board looked at), pics (pictures of each: front, slanted, side), down (each taken down again), apart (a board taken apart gives its head back), check (after save and load: the same heads hang there), guest (the joined player: takes two down and puts them up again); add head names for only those, or deep [large|medium|small] for the big sea monsters' heads (without a size: in turn)")]
		public static void HeadBoardCommand(string[] args) { StartTest(HeadBoardRoutine(args ?? new string[0])); }
		[ConsoleCommand(name: "CIHeadBoardState", docs: "Dev, two players: 'TROPHY' lines: every trophy board on the raft and what this machine shows on it")]
		public static void HeadBoardStateCommand() { foreach (TrophyHolder h in HeadBoardAll()) Log("TROPHY " + h.ObjectIndex + " " + HeadBoardSize(h) + " " + HeadBoardSeen(h)); Log("TROPHY end"); }
		[ConsoleCommand(name: "CIHeadBoardPlace", docs: "Dev: tries another place for a head on its board: CIHeadBoardPlace <item> \"Board model/joint x,y,z rx,ry,rz scale;...\" (as MonsterGearBoards.Places); the boards here are made anew by 'CIHeadBoard up'")]
		public static void HeadBoardPlaceCommand(string[] args)
		{
			if (args == null || args.Length < 2) { Fail("CIHeadBoardPlace <item> <place>"); return; }
			MonsterGearBoards.Tried[args[0]] = string.Join(" ", args.Skip(1).ToArray()).Trim('"'); Log("PASS: trophy place " + args[0] + " " + MonsterGearBoards.PlaceOf(args[0]));
		}

		static readonly List<string> headBoardWrong = new List<string>(); static string headBoardHung;
		static void HeadBoardCheck(bool ok, string what) { Log((ok ? "  " : "  WRONG: ") + what); if (!ok) headBoardWrong.Add(what); }
		static List<TrophyHolder> HeadBoardAll() { return UnityEngine.Object.FindObjectsOfType<TrophyHolder>().Where(h => h.GetComponentInParent<Block>() != null).OrderBy(h => h.GetComponentInParent<Block>().transform.localPosition.x).ToList(); }
		static string HeadBoardSize(TrophyHolder h) { Item_Base b = h.GetComponentInParent<Block>().buildableItem; return b != null ? b.UniqueName.Replace("Placeable_TrophyBoard_", "") : "?"; }
		static ItemModelConnection[] HeadBoardRows(TrophyHolder h) { return Traverse.Create(Traverse.Create(h).Field("itemObjectEnabler").GetValue<ItemObjectEnabler>()).Field("itemConnections").GetValue<ItemModelConnection[]>(); }
		/// <summary>What is really to be seen on a board: the item it says it has, and the models switched on and drawn.</summary>
		static string HeadBoardSeen(TrophyHolder h)
		{
			Item_Base i = h.GetCurrentItem(); var on = HeadBoardRows(h).Where(c => c != null && c.model != null && c.model.activeInHierarchy).ToList();
			return (i != null ? i.UniqueName : "empty") + " shows " + string.Join("+", on.Select(c => c.item.UniqueName + (c.model.GetComponentsInChildren<MeshFilter>().Any(f => f.sharedMesh != null && f.GetComponent<Renderer>().enabled) ? "" : "(nothing drawn)")).ToArray());
		}
		/// <summary>The big sea monsters' heads hang on every board: large, medium, small in turn, or all on the size asked for.</summary>
		static string headBoardAs; static string HeadBoardFor(string head, int i) { return MonsterGearBoards.BoardOf(head) ?? headBoardAs ?? new[] { "Large", "Medium", "Small" }[i % 3]; }
		static List<Upgrade> HeadBoardHeads(string[] args) { headBoardAs = new[] { "Large", "Medium", "Small" }.FirstOrDefault(s => args.Contains(s.ToLowerInvariant())); if (args.Contains("deep")) return DeepGear.Items.Where(u => u.Item != null && DeepHeads.Is(u.Name)).ToList(); List<Upgrade> all = MonsterGear.Items.Where(u => u.Item != null && MonsterGearBoards.BoardOf(u.Name) != null).ToList(), some = all.Where(u => args.Contains(u.Name)).ToList(); return some.Count > 0 ? some : all; }

		// Raft's use key, as TrophyHolder reads it: pressed in the frame headBoardPress
		static int headBoardPress = -1; static MethodInfo headBoardWas;
		static bool HeadBoardPressed(object cfg, object action, string id) { return id == "Interact" && Time.frameCount == headBoardPress || (bool)headBoardWas.Invoke(cfg, new[] { action, id }); }
		static IEnumerable<CodeInstruction> HeadBoardKeys(IEnumerable<CodeInstruction> code)
		{
			foreach (CodeInstruction c in code) { if ((c.opcode == OpCodes.Callvirt || c.opcode == OpCodes.Call) && Equals(c.operand, headBoardWas)) { c.opcode = OpCodes.Call; c.operand = AccessTools.Method(typeof(DevTests), "HeadBoardPressed"); } yield return c; }
		}

		static bool HeadBoardHold(Network_Player me, Item_Base item)
		{
			Hotbar hotbar = me.Inventory.hotbar; Slot s = me.Inventory.allSlots.Take(me.Inventory.hotslotCount).FirstOrDefault(x => x != null && !x.IsEmpty && x.itemInstance.baseItem.UniqueIndex == item.UniqueIndex);
			if (s == null || hotbar == null) return false;
			hotbar.SetSelectedSlotIndex(me.Inventory.allSlots.IndexOf(s)); hotbar.ReselectCurrentSlot(); return true;
		}
		static void HeadBoardRoom(Network_Player me) { foreach (Slot s in me.Inventory.allSlots.Take(me.Inventory.hotslotCount).Where(x => x != null && !x.IsEmpty).ToList()) s.Reset(); }

		/// <summary>The player stands before the board, looks at it and presses the use key once.</summary>
		static IEnumerator HeadBoardUse(Network_Player me, TrophyHolder h)
		{
			Transform b = h.GetComponentInParent<Block>().transform; BoxCollider touch = h.GetComponent<BoxCollider>(); Func<Vector3> look = () => touch != null ? h.transform.TransformPoint(touch.center) : b.position, feet = () => { Vector3 f = look() + b.forward * 1.9f; f.y = b.position.y - 1.35f; return f; };
			// (the raft sails on meanwhile: aimed at where the board was, the joined player took the head beside it down, 12-27)
			HauntStand(me, feet(), look()); bool pressed = false;
			for (float t = 0f; t < 1.1f; t += Time.deltaTime)
			{
				if (Vector3.ProjectOnPlane(me.FeetPosition - feet(), Vector3.up).magnitude > 0.7f) HauntStand(me, feet(), look()); else LookAt(me, look());
				if (!pressed && t > 0.6f) { pressed = true; headBoardPress = Time.frameCount + 1; }
				yield return null;
			}
		}

		static IEnumerator HeadBoardRoutine(string[] args)
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null || Raft_Network.IsHost && !CvInTestWorld("trophy boards")) { Fail("trophy: needs a world 'CI ...'"); yield break; }
			headBoardWrong.Clear(); string what = args.Length > 0 ? args[0] : "up"; List<Upgrade> heads = HeadBoardHeads(args); AzureSkyHour(12f); yield return EnsureAlive(); KeepAlive(me);
			var harmony = new Harmony("ci.trophy"); headBoardWas = CuInput("WasPressedThisFrame"); MethodInfo rayed = AccessTools.Method(typeof(TrophyHolder), "OnIsRayed");
			harmony.Patch(rayed, transpiler: new HarmonyMethod(AccessTools.Method(typeof(DevTests), "HeadBoardKeys")));
			// (the raft held level: a long one with a wall on it rolled until the player slid off, 12-27)
			Raft raft = GfRaftOf(); Rigidbody hull = raft != null && Raft_Network.IsHost ? raft.GetComponentInParent<Rigidbody>() ?? raft.GetComponentInChildren<Rigidbody>() : null; bool was = hull != null && hull.isKinematic;
			if (hull != null) { hull.isKinematic = true; Vector3 at = hull.position; hull.transform.position = new Vector3(at.x, 0f, at.z); hull.transform.rotation = Quaternion.Euler(0f, hull.transform.eulerAngles.y, 0f); yield return new WaitForSeconds(0.5f); }
			IEnumerator run = what == "up" ? HeadBoardUp(me, heads, args.Contains("pics")) : what == "pics" ? HeadBoardPics(heads) : what == "down" ? HeadBoardDown(me) : what == "apart" ? HeadBoardApart(me) : what == "check" ? HeadBoardLoaded() : what == "guest" ? HeadBoardGuest(me) : null;
			if (run == null) headBoardWrong.Add("no part " + what); else yield return run;
			if (hull != null) hull.isKinematic = was;
			harmony.Unpatch(rayed, HarmonyPatchType.Transpiler, "ci.trophy"); headBoardPress = -1;
			if (headBoardWrong.Count == 0) Log("PASS: trophy " + what); else Fail("trophy " + what + ": " + string.Join("; ", headBoardWrong.ToArray()));
		}

		static IEnumerator HeadBoardUp(Network_Player me, List<Upgrade> heads, bool pics)
		{
			foreach (TrophyHolder old in HeadBoardAll()) BlockCreator.RemoveBlock(old.GetComponentInParent<Block>(), null, false);
			yield return new WaitForSeconds(0.5f);
			int cells = Mathf.CeilToInt(heads.Count * 1.8f / 1.5f) + 1;
			if (!BlockCreator.GetPlacedBlocks().Any(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Wall_Wood"))
				for (int c = 0; c < cells; c++) { for (int z = 2; z < 5; z++) GfBlock("Block_Foundation", new Vector3(c * 1.5f, 0f, z * 1.5f), 0f); GfBlock("Block_Wall_Wood", new Vector3(c * 1.5f, 0f, 2f * 1.5f - 0.75f), 0f); if (c % 4 == 0) yield return null; }
			yield return new WaitForSeconds(0.5f);
			for (int i = 0; i < heads.Count; i++) GfBlock("Placeable_TrophyBoard_" + HeadBoardFor(heads[i].Name, i), new Vector3(i * 1.8f, 1.35f, 2f * 1.5f - 0.75f + 0.09f), 0f);
			yield return new WaitForSeconds(1f); List<TrophyHolder> boards = HeadBoardAll(); HeadBoardCheck(boards.Count == heads.Count, boards.Count + " boards of " + heads.Count);
			for (int i = 0; i < Mathf.Min(boards.Count, heads.Count); i++)
			{
				TrophyHolder h = boards[i]; Item_Base item = heads[i].Item; string name = heads[i].Name; HeadBoardRoom(me); me.Inventory.AddItem(name, 1); int had = me.Inventory.GetItemCount(name);
				if (!HeadBoardHold(me, item)) { HeadBoardCheck(false, name + ": not in the hand"); continue; }
				yield return HeadBoardUse(me, h); HeadBoardCheck(h.IsOccupied && h.GetCurrentItem() != null && h.GetCurrentItem().UniqueIndex == item.UniqueIndex, name + ": hung on the " + HeadBoardSize(h) + " board with the use key");
				HeadBoardCheck(me.Inventory.GetItemCount(name) == had - 1, name + ": out of the bag (" + had + " -> " + me.Inventory.GetItemCount(name) + ")"); if (!h.IsOccupied) { HeadBoardTell(me, h); continue; }
				float t = 0f; for (; t < 20f && HeadBoardSeen(h) != name + " shows " + name; t += 0.1f) yield return new WaitForSeconds(0.1f);
				ItemModelConnection row = HeadBoardRows(h).First(c => c.item.UniqueIndex == item.UniqueIndex); Transform b = h.GetComponentInParent<Block>().transform;
				HeadBoardCheck(row.model.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).All(f => f.sharedMesh.vertices.All(p => b.InverseTransformPoint(f.transform.TransformPoint(p)).z > 0.02f)), name + ": nothing of it reaches behind the board");
				HeadBoardCheck(HeadBoardSeen(h) == name + " shows " + name, name + ": " + HeadBoardSeen(h) + " after " + t.ToString("F1") + " s, " + GearBoardBox(b, row.model.GetComponentsInChildren<MeshFilter>()));
			}
			// (only on the board of its size: the others say no)
			foreach (TrophyHolder h in boards) { string no = string.Join(",", heads.Where(u => ((MonsterGearBoards.BoardOf(u.Name) ?? HeadBoardSize(h)) == HeadBoardSize(h)) != Traverse.Create(h).Field("itemObjectEnabler").GetValue<ItemObjectEnabler>().DoesAcceptItem(u.Item)).Select(u => u.Name).ToArray()); if (no.Length > 0) HeadBoardCheck(false, "the " + HeadBoardSize(h) + " board is wrong about " + no); }
			headBoardHung = HeadBoardList(); Log("  hung: " + headBoardHung); if (pics) yield return HeadBoardPics(heads);
		}
		static void HeadBoardTell(Network_Player me, TrophyHolder h) { RaycastHit hit; Transform c = me.CameraTransform; Log("  (looks at " + (Physics.Raycast(c.position, c.forward, out hit, 6f) ? hit.collider.name + " at " + hit.distance.ToString("F2") : "nothing") + ", player " + me.transform.position.ToString("F1") + ", board " + h.transform.position.ToString("F1") + ")"); }
		static string HeadBoardList() { return string.Join(", ", HeadBoardAll().Select(h => HeadBoardSize(h) + " " + HeadBoardSeen(h)).ToArray()); }

		static IEnumerator HeadBoardPics(List<Upgrade> heads)
		{
			AzureSkyHour(12f); yield return new WaitForSeconds(0.5f);
			foreach (TrophyHolder h in HeadBoardAll())
			{
				Item_Base i = h.GetCurrentItem(); if (i == null || !heads.Any(u => u.Item.UniqueIndex == i.UniqueIndex)) continue;
				Transform b = h.GetComponentInParent<Block>().transform; pictureRides = b; List<Renderer> others = HeadBoardAll().Where(x => x != h).SelectMany(x => x.GetComponentInParent<Block>().GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToList(); foreach (Renderer r in others) r.enabled = false; // (the next one stands in the way of the side view)
				foreach (var from in new Dictionary<string, Vector3> { { "front", new Vector3(0f, 0.1f, 2.5f) }, { "slant", new Vector3(1.6f, 0.35f, 1.9f) }, { "side", new Vector3(2.3f, 0f, 0.5f) } })
					yield return PlayPicture("trophy_" + (DeepHeads.Is(i.UniqueName) ? HeadBoardSize(h).ToLowerInvariant() + "_" + i.UniqueName.Replace("DI_Deep", "") : i.UniqueName.Replace("DI_Head", "")) + "_" + from.Key, b.TransformVector(from.Value), b.TransformVector(new Vector3(0f, 0f, 0.3f)));
				foreach (Renderer r in others) if (r != null) r.enabled = true;
				pictureRides = null;
			}
		}

		static IEnumerator HeadBoardDown(Network_Player me)
		{
			foreach (TrophyHolder h in HeadBoardAll())
			{
				Item_Base i = h.GetCurrentItem(); if (i == null) continue; HeadBoardRoom(me); int had = me.Inventory.GetItemCount(i.UniqueName);
				yield return HeadBoardUse(me, h); for (float t = 0f; t < 3f && h.IsOccupied; t += 0.1f) yield return new WaitForSeconds(0.1f);
				HeadBoardCheck(!h.IsOccupied && HeadBoardSeen(h) == "empty shows " && me.Inventory.GetItemCount(i.UniqueName) == had + 1, i.UniqueName + " taken down: " + HeadBoardSeen(h) + ", in the bag " + had + " -> " + me.Inventory.GetItemCount(i.UniqueName));
			}
		}

		static IEnumerator HeadBoardApart(Network_Player me)
		{
			TrophyHolder h = HeadBoardAll().FirstOrDefault(x => x.IsOccupied); if (h == null) { headBoardWrong.Add("no head hangs"); yield break; }
			string name = h.GetCurrentItem().UniqueName; HeadBoardRoom(me); int had = me.Inventory.GetItemCount(name); Block b = h.GetComponentInParent<Block>(); RemovePlaceables.ReturnItemsFromBlock(b, me, true);
			HeadBoardCheck(me.Inventory.GetItemCount(name) == had + 1, "the board taken apart gives " + name + " back: " + had + " -> " + me.Inventory.GetItemCount(name)); BlockCreator.RemoveBlock(b, null, false); yield return new WaitForSeconds(0.5f); headBoardHung = HeadBoardList();
		}

		static IEnumerator HeadBoardLoaded()
		{
			for (float t = 0f; t < 25f && HeadBoardList() != headBoardHung; t += 0.5f) yield return new WaitForSeconds(0.5f);
			HeadBoardCheck(headBoardHung != null && HeadBoardList() == headBoardHung, "after loading: " + HeadBoardList());
		}

		static IEnumerator HeadBoardGuest(Network_Player me)
		{
			if (Raft_Network.IsHost) { headBoardWrong.Add("run it on the joined player"); yield break; }
			foreach (TrophyHolder h in HeadBoardAll().Where(x => x.IsOccupied).Take(2).ToList())
			{
				Item_Base i = h.GetCurrentItem(); if (i == null) { HeadBoardCheck(false, "another board was emptied: " + HeadBoardList()); yield break; } HeadBoardRoom(me); yield return HeadBoardUse(me, h); for (float t = 0f; t < 5f && h.IsOccupied; t += 0.1f) yield return new WaitForSeconds(0.1f);
				HeadBoardCheck(!h.IsOccupied && me.Inventory.GetItemCount(i.UniqueName) == 1, i.UniqueName + " taken down by the joined player: " + HeadBoardSeen(h) + ", in the bag " + me.Inventory.GetItemCount(i.UniqueName));
				if (h.IsOccupied || !HeadBoardHold(me, i)) { HeadBoardTell(me, h); continue; }
				yield return HeadBoardUse(me, h); for (float t = 0f; t < 8f && HeadBoardSeen(h) != i.UniqueName + " shows " + i.UniqueName; t += 0.1f) yield return new WaitForSeconds(0.1f);
				HeadBoardCheck(HeadBoardSeen(h) == i.UniqueName + " shows " + i.UniqueName && me.Inventory.GetItemCount(i.UniqueName) == 0, i.UniqueName + " hung up again by the joined player: " + HeadBoardSeen(h));
			}
		}
	}
}
