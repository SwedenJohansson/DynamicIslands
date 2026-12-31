using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>Tests of the lock game on the old computer (PcLocks, PzWorld): every level through the real input, saved states, the chest and what it gives.</summary>
	public static partial class DevTests
	{
		static readonly List<string> pzWrong = new List<string>(); static void PzLog(string s) { Log("[puzzle] " + s); }
		static bool PzCheck(bool good, string what) { if (!good) pzWrong.Add(what); PzLog((good ? "PASS: " : "FAIL: ") + what); return good; }
		static IEnumerator PzGuard(IEnumerator inner, string what)
		{
			pzWrong.Clear(); ocWrong.Clear(); var stack = new Stack<IEnumerator>(); stack.Push(inner);
			while (stack.Count > 0) { object now; try { if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } now = stack.Peek().Current; } catch (Exception e) { PzCheck(false, "no exception: " + e.GetType().Name + " " + e.Message + " " + (e.StackTrace ?? "").Split('\n')[0]); break; } var more = now as IEnumerator; if (more != null && !(now is CustomYieldInstruction)) { stack.Push(more); continue; } yield return now; }
			try { if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); } catch (Exception e) { PzLog("(closing: " + e.Message + ")"); } OldComputerWindow.TestHands = false; pzWrong.AddRange(ocWrong);
			PzLog(what + ": " + (pzWrong.Count == 0 ? "all right" : pzWrong.Count + " wrong: " + string.Join("; ", pzWrong.ToArray()))); PzLog("DONE");
		}

		[ConsoleCommand(name: "CIPuzzle", docs: "Dev, world 'CI ...' (host): the lock game. All parts or those named: levels (pictures of all, wrong moves, reset), solve (all from first to last by the built-in solutions), save (the middle of a level written and read), reward (the chest, once), skies; keep and keepchest leave something for CIPuzzleLoaded; nopics - tests")]
		public static void PuzzleCommand(string[] args) { StartTest(PzGuard(PzRoutine(args ?? new string[0]), "checked")); }
		[ConsoleCommand(name: "CIPuzzleLoaded", docs: "Dev, after 'CIPuzzle keep' or 'CIPuzzle keepchest', CISave and CILoadWorld: the level is as it was left, or the chest gives only what wasn't taken")]
		public static void PuzzleLoadedCommand() { StartTest(PzGuard(PzLoaded(), "loaded")); }
		[ConsoleCommand(name: "CIPuzzleMp", docs: "Dev, two players in a world 'CI ...': 'CIPuzzleMp host' on the host, 'CIPuzzleMp guest' on the joined one within a minute: moves and reset seen by the other, solved together, the chest gives once")]
		public static void PuzzleMpCommand(string[] args) { StartTest(PzGuard(args != null && args.Length > 0 && args[0].ToLowerInvariant() == "guest" ? PzGuest() : PzHost(), "mp")); }

		sealed class PzHand : IPzHand
		{
			public PcOs Os; public PcLocks W; int X(int x) { return W.X + PcWindow.Edge + PcLocks.AX + x; } int Y(int y) { return W.Y + PcWindow.Edge + PcWindow.Bar + W.MenuH + PcLocks.AY + y; }
			public void Click(int x, int y, int b = 0) { OcClick(Os, X(x), Y(y), b); Os.Tick(.01f); }
			public void Drag(int x0, int y0, int x1, int y1) { Os.MouseMove(X(x0), Y(y0)); Os.MouseDown(X(x0), Y(y0), 0); for (int i = 1; i <= 6; i++) Os.MouseMove(X(x0 + (x1 - x0) * i / 6), Y(y0 + (y1 - y0) * i / 6)); Os.MouseUp(X(x1), Y(y1), 0); Os.Tick(.01f); }
			public void Write(string s) { foreach (char c in s) Os.Type(c); } public void Key(PcKey k) { Os.Press(k); Os.Tick(.01f); }
		}
		static PzBook PzKept { get { return PzBook.Read(OldComputers.Kept(PcLocks.Key)); } }
		static string PzMade(int done) { return new PzBook { Seed = PzLink.Seed(), Done = done }.Text(); }
		/// <summary>Sits down and opens the game.</summary>
		static PzHand PzSit(OldComputer pc) { PcOs os = OcSit(pc); if (os == null) return null; foreach (PcWindow o in os.Windows.ToList()) os.Close(o); var w = new PcLocks(); os.Open(w); w.X = 88; w.Y = 2; os.Tick(.05f); return new PzHand { Os = os, W = w }; }
		static IEnumerator PzShot(string name, bool pics) { if (!pics) yield break; if (OldComputerWindow.IsOpen && OldComputerWindow.Os != null) OldComputerWindow.Os.Dirty(); yield return new WaitForSeconds(.3f); Screenshot(new[] { "puzzle_" + name }); yield return new WaitForSeconds(.8f); }
		static IEnumerator PzUntil(string what, Func<bool> done, float seconds) { float until = Time.realtimeSinceStartup + seconds; bool ok = false; while (Time.realtimeSinceStartup < until) { if (done()) { ok = true; break; } yield return null; } PzCheck(ok, what); }

		static IEnumerator PzReady(int many, OldComputer[] got, Vector3[] deck)
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (!CvInTestWorld("computers") || !Raft_Network.IsHost || me == null) { PzCheck(false, "host, in a test world"); yield break; } yield return EnsureAlive(); KeepAlive(me); AzureSkyHour(12f); if (OldComputerWindow.IsOpen) OldComputerWindow.Close();
			foreach (Block old in BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem != null && (b.buildableItem.UniqueName == OldComputer.Item || PzWorld.Which(b.buildableItem.UniqueName) >= 0)).ToList()) BlockCreator.RemoveBlockNetwork(old, null, true); yield return new WaitForSeconds(1f); OldComputers.Reset();
			yield return AquaDeck(me, v => deck[0] = v); if (deck[0] == Vector3.zero) { PzCheck(false, "a deck"); yield break; } for (int i = 0; i < many; i++) { var one = new OldComputer[1]; yield return OcPut(me, deck[0] + new Vector3(3f - 3f * i, 0f, 3f), true, one); got[i] = one[0]; if (one[0] == null) yield break; }
			MovePlayerTo(got[0].transform.position + got[0].transform.forward * 1.4f + Vector3.up * .3f); yield return new WaitForSeconds(1f); OldComputerWindow.TestHands = true;
		}
		static void PzClear() { foreach (Block b in ocPut) if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); ocPut.Clear(); }

		static IEnumerator PzRoutine(string[] args)
		{
			bool pics = !args.Contains("nopics"); string[] some = args.Where(a => a != "nopics").ToArray(); Func<string, bool> part = p => some.Length == 0 && !p.StartsWith("keep", StringComparison.Ordinal) || some.Contains(p); var got = new OldComputer[1]; var deck = new Vector3[1]; yield return PzReady(1, got, deck); OldComputer pc = got[0]; if (pc == null) yield break;
			if (part("levels") || part("solve")) yield return PzLevelsTest(pc, pics, part("levels"), part("solve")); if (part("save")) yield return PzSaveTest(pc); if (part("reward")) { bool sharp = pics && GfxShotBegin(); /* the models are read here for the first time: with the low graphics on they would stay at an eighth of their pictures */ yield return PzRewardTest(pc, deck[0], pics); GfxShotEnd(sharp); } if (part("skies")) yield return PzSkiesTest(pc, pics);
			if (part("keep")) { PzWorld.Put(PzMade(9), "", ""); PzHand h = PzSit(pc); PzLeave(h); PzLog("Left in the middle of lock 10. Now CISave, CILoadWorld, CIPuzzleLoaded"); yield break; }
			if (part("keepchest")) { yield return PzOpenChest(pc); if (PzWorld.Lying(0) != null) PickupObjectManager.RemovePickupItemNetwork(PzWorld.Lying(0), RAPI.GetLocalPlayer().steamID); yield return new WaitForSeconds(1f); PzCheck(PzWorld.KeepState == "10", "one taken, one left lying"); PzLog("Now CISave, CILoadWorld, CIPuzzleLoaded"); yield break; }
			if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); PzWorld.Put("", "", ""); PzClear();
		}

		/// <summary>The first eight moves of the solution of lock 10: what 'keep' leaves and 'loaded' expects.</summary>
		static void PzLeave(PzHand h) { h.W.Go(10); foreach (string m in h.W.Level.Answer().Take(8).ToList()) h.W.Level.Hand(h, m); }

		static IEnumerator PzLevelsTest(OldComputer pc, bool pics, bool tries, bool solve)
		{
			PzWorld.Put(PzMade(0), "", ""); PzHand h = PzSit(pc); if (!PzCheck(h != null, "the game opens")) yield break; yield return PzShot("00", pics); float sum = 0f, most = 0f; int frames = 0; var clock = new System.Diagnostics.Stopwatch(); var cost = new List<float>(); float dear = 0f, opened = 0f; int dearNo = 0, openedNo = 0, dearMove = 0; bool dearGc = false;
			for (int no = 1; no <= PzBook.Locks; no++)
			{
				if (!solve) { PzWorld.Put(PzMade(no - 1), "", ""); h.Os.Tick(.05f); } clock.Reset(); clock.Start(); h.W.Go(no); if (clock.Elapsed.TotalMilliseconds > opened) { opened = (float)clock.Elapsed.TotalMilliseconds; openedNo = no; } PzLevel l = h.W.Level; if (!PzCheck(l != null && l.No == no && !h.W.Again, "lock " + no + " is the next one")) yield break; string start = l.Save(); yield return PzShot(no.ToString("00"), pics && tries);
				if (tries)
				{
					bool still = true, moved = false; foreach (string m in l.Wrong().ToList()) { l.Hand(h, m); still &= !l.Solved; moved |= l.Save() != start; } PzBook b = PzKept; PzCheck(still && moved && b.Done == no - 1 && b.State == l.Save(), "lock " + no + ": wrong answers don't open it, and every move is kept"); yield return null;
					PzLevel copy = PzLevels.Make(no); copy.Begin(PzLink.Seed()); copy.Load(l.Save()); bool same = copy.Save() == l.Save(); copy.Load("1;x;?;broken"); PzCheck(same && copy.Save() == start, "lock " + no + ": its state can be read again, a damaged one begins anew"); int hints = PzKept.Hints;
					OcIn(h.Os, h.W, 50, 388); PcWindow ask = h.Os.Front; bool asked = ask is PcMessage; if (asked) h.Os.Close(ask); h.W.Restart(); PzCheck(asked && l.Save() == start && PzKept.State == start && PzKept.Done == no - 1 && PzKept.Hints == hints, "lock " + no + ": Reset level asks, and it is exactly at its start");
				}
				if (!solve) continue; if (no == 2) { for (int i = 0; i < 2; i++) OldComputers.Keep(PcLocks.Key, "tester|" + (i + 1) + "|s|2|60"); int had = PzKept.Shown; OcIn(h.Os, h.W, 148, 388); PcWindow w = h.Os.Front; PzCheck(had == 0 && PzKept.Shown == 1 && w is PcMessage, "a hint after a while"); if (w is PcMessage) h.Os.Close(w); OcIn(h.Os, h.W, 148, 388); PzCheck(PzKept.Shown == 1, "the next one not at once"); if (h.Os.Front is PcMessage) h.Os.Close(h.Os.Front); }
				int n = 0; foreach (string m in l.Answer()) { int gc = System.GC.CollectionCount(0); clock.Reset(); clock.Start(); l.Hand(h, m); float took = (float)clock.Elapsed.TotalMilliseconds; cost.Add(took); if (took > dear) { dear = took; dearNo = no; dearMove = n + 1; dearGc = System.GC.CollectionCount(0) != gc; } n++; if (n % 6 == 0) yield return null; sum += OldComputerWindow.LastMs; most = Mathf.Max(most, OldComputerWindow.LastMs); frames++; if (l.Solved || n > 1500) break; }
				if (!PzCheck(l.Solved && PzKept.Done == no, "lock " + no + " opens after " + n + " moves")) yield break; yield return OcRun(.9f); if (pics && (no == 1 || no == 20)) yield return PzShot(no.ToString("00") + "_open", true);
			}
			sum = 0f; frames = 0; h.W.Go(3); float until = Time.realtimeSinceStartup + 3f; while (Time.realtimeSinceStartup < until) { yield return null; sum += OldComputerWindow.LastMs; frames++; } PzCheck(sum / Mathf.Max(1, frames) < 1f, "under 1 ms a frame while it is open: " + (sum / Mathf.Max(1, frames)).ToString("0.00") + " ms (the most while playing " + most.ToString("0.0") + ")"); if (cost.Count > 0) { cost.Sort(); PzCheck(cost[cost.Count / 2] < 3f, "one move with all it does, the picture too: " + cost[cost.Count / 2].ToString("0.00") + " ms in the middle, " + cost[cost.Count * 95 / 100].ToString("0.0") + " for one of twenty, the most " + dear.ToString("0.0") + " (lock " + dearNo + ", move " + dearMove + (dearGc ? ", Unity tidied its memory in it" : "") + ")"); } PzLog("the slowest lock to open the first time: " + openedNo + ", " + opened.ToString("0.0") + " ms");
			if (solve) { h.W.Go(7); string before = OldComputers.Kept(PcLocks.Key); foreach (string m in h.W.Level.Answer().Take(4).ToList()) h.W.Level.Hand(h, m); PzCheck(h.W.Again && OldComputers.Kept(PcLocks.Key) == before, "an open lock played again changes nothing"); } h.W.List(); yield return PzShot("list", pics); OldComputerWindow.Close();
		}

		static IEnumerator PzSaveTest(OldComputer pc)
		{
			PzWorld.Put(PzMade(9), "", ""); PzHand h = PzSit(pc); if (!PzCheck(h != null, "the game opens")) yield break; PzLeave(h); string shown = h.W.Level.Save(), kept = OldComputers.Kept(PcLocks.Key); PzCheck(PzBook.Read(kept).State == shown, "the middle of lock 10 is kept"); OldComputerWindow.Close();
			List<string> lines = OldComputers.WriteLines().ToList(); OldComputers.Reset(); PzCheck(OldComputers.Kept(PcLocks.Key) == "", "(forgotten)"); foreach (string l in lines) { int c = l.IndexOf('='); OldComputers.ReadLine(l.Substring(1, c - 1), l.Substring(c + 1)); } PzCheck(OldComputers.Kept(PcLocks.Key) == kept, "written into the world's file and read again");
			yield return new WaitForSeconds(1.5f); h = PzSit(pc); if (!PzCheck(h != null, "it opens again")) yield break; h.W.Go(10); PzCheck(h.W.Level.Save() == shown, "and the lock is as it was left"); OldComputerWindow.Close();
		}

		static IEnumerator PzOpenChest(OldComputer pc)
		{
			PzWorld.Put(PzMade(PzBook.Locks), "", ""); PzHand h = PzSit(pc); if (!PzCheck(h != null, "the game opens")) yield break; h.W.Go(PzBook.Locks + 1); h.Os.Tick(.05f); PzCheck(!PcSkies.There(h.Os), "before: no Skies"); OcIn(h.Os, h.W, 420, 386); OldComputers.Keep(PcLocks.Key, "another|1|c|20|1,0"); PzBook b = PzKept; PzCheck(b.ChestAt > 0f && b.ChestBy == pc.Index, "the chest opens, for the first who asks");
			yield return PzUntil("two things lie there", () => PzWorld.Lying(0) != null && PzWorld.Lying(1) != null, 8f); yield return new WaitForSeconds(2f);
		}
		static int PzOnGround(int i) { return UnityEngine.Object.FindObjectsOfType<PickupItem_Networked>().Count(p => p.gameObject.activeInHierarchy && p.PickupItem != null && p.PickupItem.itemInstance != null && PzWorld.Which(p.PickupItem.itemInstance.UniqueName) == i); }
		static int PzBag(int i) { return RAPI.GetLocalPlayer().Inventory.GetItemCount(TrophySpecs.Keep[i].Name); }

		static IEnumerator PzRewardTest(OldComputer pc, Vector3 deck, bool pics)
		{
			Network_Player me = RAPI.GetLocalPlayer(); for (int i = 0; i < 2; i++) { ExtraUpgrades.Upgrade u = PzWorld.Items[i]; PzCheck(u.Item != null && u.Item.UniqueIndex == u.Index && u.Item.settings_Inventory.Sprite != null && u.Item.settings_buildable != null, "keepsake " + (i + 1) + " is an item with a picture and a block (" + u.Index + ")"); if (PzBag(i) > 0) me.Inventory.RemoveItem(u.Name, PzBag(i)); PzCheck(PzWorld.Hidden(u.Item) && !ShopGoods.Goods.Any(g => g.Item == u.Name) && !ContentCatalog.LootPresets.Any(p => p.Value.Any(v => v.StartsWith(u.Name, StringComparison.Ordinal))) && !Trophies.All.Any(t => t.Name == u.Name), "in no list, shop or chest"); }
			yield return PzOpenChest(pc); PzCheck(PzWorld.Dropped == 2 && PzOnGround(0) == 1 && PzOnGround(1) == 1, "each once: " + PzOnGround(0) + " and " + PzOnGround(1)); yield return PzShot("chest", pics); OldComputerWindow.Close(); if (pics && PzWorld.Lying(0) != null && PzWorld.Lying(1) != null) { Vector3 mid = (PzWorld.Lying(0).transform.position + PzWorld.Lying(1).transform.position) / 2f; LookAt(me, mid); yield return new WaitForSeconds(.5f); yield return PzShot("lying", true); for (int i = 0; i < 2; i++) { PzWorld.KeepsakeShown k = PzWorld.Lying(i) != null ? PzWorld.Lying(i).GetComponent<PzWorld.KeepsakeShown>() : null; PzCheck(k != null && k.Shown, "keepsake " + (i + 1) + " lies there as itself, not as a box"); } yield return PzUntil("nothing is searched any more", () => PzWorld.LooksLeft == 0, 8f); float look = 0f; for (int i = 0; i < 5; i++) look = Mathf.Max(look, PzWorld.LookOnce()); PzCheck(look < 2f, "waiting for a keepsake costs next to nothing: " + look.ToString("0.00") + " ms a look, " + PzWorld.ListLength + " things in Raft's list"); Transform c = pc.transform; mid = (PzWorld.Lying(0).transform.position + PzWorld.Lying(1).transform.position) / 2f; yield return CameraShot(mid + c.right * 1.1f + c.forward * .35f + Vector3.up * .8f, mid, "puzzle_lying_near"); }
			PickupObjectManager.RemovePickupItemNetwork(PzWorld.Lying(0), me.steamID); yield return new WaitForSeconds(1.5f); PzCheck(PzBag(0) == 1 && PzWorld.KeepState == "10", "the first is taken: " + PzWorld.KeepState); UnityEngine.Object.Destroy(PzWorld.Lying(1).gameObject); yield return new WaitForSeconds(2.5f); PzCheck(PzOnGround(1) == 1 && PzOnGround(0) == 0, "the second vanished before anybody took it: it lies there again"); { var k = PzWorld.Lying(1) != null ? PzWorld.Lying(1).GetComponent<PzWorld.KeepsakeShown>() : null; PzCheck(k != null && k.Shown, "and the one that came later shows itself too"); }
			if (PzWorld.Lying(1) != null) { PzWorld.Lying(1).transform.position = deck + Vector3.up * -6f + Vector3.right * 60f; yield return new WaitForSeconds(3f); PzCheck(PzOnGround(1) == 1 && PzWorld.Lying(1) != null && (PzWorld.Lying(1).transform.position - pc.transform.position).magnitude < 3f, "fallen into the sea: back at the computer"); if (PzWorld.Lying(1) != null) PickupObjectManager.RemovePickupItemNetwork(PzWorld.Lying(1), me.steamID); } yield return new WaitForSeconds(3f); int made = PzWorld.Dropped;
			PzCheck(PzBag(1) == 1 && PzWorld.KeepState == "11" && PzOnGround(0) + PzOnGround(1) == 0, "both taken, no more of them"); List<string> lines = OldComputers.WriteLines().ToList(); OldComputers.Reset(); foreach (string l in lines) { int c = l.IndexOf('='); OldComputers.ReadLine(l.Substring(1, c - 1), l.Substring(c + 1)); } yield return new WaitForSeconds(6f); PzCheck(PzWorld.KeepState == "11" && PzWorld.Dropped == made && PzOnGround(0) + PzOnGround(1) == 0, "read from the file again: nothing more is given");
			var put = new List<Block>(); for (int i = 0; i < 2; i++) { Block b = me.BlockCreator.CreateBlockCheat(PzWorld.Items[i].Item, deck + new Vector3(6.2f + 1.3f * i, 0f, 1.5f), Vector3.zero, DPS.Floor, -1); if (PzCheck(b != null, "keepsake " + (i + 1) + " stands on the raft")) put.Add(b); } yield return new WaitForSeconds(2f); foreach (Block b in put) PzCheck(b.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.bounds.size.y > .3f), "with its model"); if (put.Count == 2 && pics) yield return PzStand(put);
			foreach (Block b in put) BlockCreator.RemoveBlockNetwork(b, null, true); for (int i = 0; i < 2; i++) if (PzBag(i) > 0) me.Inventory.RemoveItem(TrophySpecs.Keep[i].Name, PzBag(i));
		}

		/// <summary>The lowest and the highest point of what is really drawn, from the place of its block (the box a renderer names is made larger on purpose: Trophies.Hang).</summary>
		static bool PzFoot(Transform t, out float foot, out float high)
		{
			foot = float.MaxValue; high = float.MinValue; foreach (SkinnedMeshRenderer r in t.GetComponentsInChildren<SkinnedMeshRenderer>()) { var m = new Mesh(); r.BakeMesh(m, true); Matrix4x4 to = t.worldToLocalMatrix * r.transform.localToWorldMatrix; foreach (Vector3 v in m.vertices) { float y = to.MultiplyPoint3x4(v).y; foot = Mathf.Min(foot, y); high = Mathf.Max(high, y); } UnityEngine.Object.Destroy(m); } return high > foot;
		}

		/// <summary>The two keepsakes where they stand: on the floor, near from two sides by day and by night, and both as somebody sees them who walks by.</summary>
		static IEnumerator PzStand(List<Block> put)
		{
			foreach (float hour in new[] { 12f, 23f })
			{
				string when = hour < 20f ? "day" : "night"; AzureSkyHour(hour); yield return new WaitForSeconds(2f);
				for (int i = 0; i < put.Count; i++)
				{
					Transform t = put[i].transform; float foot, high, far = i == 0 ? 1.15f : 1.45f; if (!PzFoot(t, out foot, out high)) { PzCheck(false, "keepsake " + (i + 1) + " has a model"); continue; }
					if (hour < 20f) PzCheck(Mathf.Abs(foot) < .02f, "keepsake " + (i + 1) + " stands on the floor (" + foot.ToString("0.000") + "), " + high.ToString("0.00") + " high");
					// (the raft moves: where it is, asked again for every picture)
					yield return new WaitForSeconds(1.5f); Vector3 mid = t.position + Vector3.up * high * .5f; yield return CameraShot(mid + (t.forward + t.right * .45f + Vector3.up * .45f).normalized * far, mid, "puzzle_keep" + (i + 1) + "_" + when);
					if (hour < 20f) { yield return new WaitForSeconds(1.5f); mid = t.position + Vector3.up * high * .5f; yield return CameraShot(mid + (-t.forward - t.right * .6f + Vector3.up * .4f).normalized * far, mid, "puzzle_keep" + (i + 1) + "_back"); }
				}
				yield return new WaitForSeconds(1.5f); Vector3 both = (put[0].transform.position + put[1].transform.position) / 2f; yield return CameraShot(both + Vector3.up * 1.6f + put[0].transform.forward * 2.2f, both + Vector3.up * .3f, "puzzle_keeps_" + when);
			}
			AzureSkyHour(12f);
		}

		static IEnumerator PzSkiesTest(OldComputer pc, bool pics)
		{
			var b = new PzBook { Seed = PzLink.Seed(), Done = PzBook.Locks, ChestAt = 1f }; PzWorld.Put(b.Text(), "11", ""); yield return new WaitForSeconds(7f); PzHand h = PzSit(pc); if (!PzCheck(h != null && PcSkies.There(h.Os), "Skies is there")) yield break; PcWindow s = h.Os.Open(new PcSkies()); if (s == null) s = h.Os.Front; h.Os.Tick(.05f); yield return PzShot("skies", pics);
			if (!StormDays.IsStorm) { OcIn(h.Os, s, 50, 70); yield return new WaitForSeconds(1f); string was = OldComputers.Kept(PzWorld.Sky); PzCheck(was.Contains("w clear"), "a weather is ordered: " + was); OcIn(h.Os, s, 210, 70); yield return new WaitForSeconds(1f); PzCheck(OldComputers.Kept(PzWorld.Sky) == was, "only one a day"); } else PzLog("(a storm day: no weather to order)");
			OldComputerWindow.Close(); Network_Player me = RAPI.GetLocalPlayer(); int start = PzWorld.Bursts; AzureSkyHour(23f); yield return new WaitForSeconds(2f); string[] names = { "rain", "rings", "octopus", "all" }; float most = 0f, sum = 0f; int frames = 0;
			for (int i = 0; i < names.Length; i++)
			{
				h = PzSit(pc); if (h == null) yield break; s = h.Os.Open(new PcSkies()); if (s == null) s = h.Os.Front; h.Os.Tick(.05f); int had = PzWorld.Bursts, want = i == 3 ? 5 : 1; OcIn(h.Os, s, 50 + 80 * i, 165); OldComputerWindow.Close();
				Vector3 flat = Vector3.ProjectOnPlane(me.CameraTransform.forward, Vector3.up).normalized; LookAt(me, pc.transform.position + flat * 24f + Vector3.up * 26f); float until = Time.realtimeSinceStartup + 9f, seen = 0f, one = 0f;
				while (Time.realtimeSinceStartup < until) { yield return null; if (PzWorld.FlyMs > 0f) { one = Mathf.Max(one, PzWorld.FlyMs); most = Mathf.Max(most, PzWorld.FlyMs); sum += PzWorld.FlyMs; frames++; PzWorld.FlyMs = 0f; } if (PzWorld.Bursts - had < want) continue; seen += Time.unscaledDeltaTime; if (seen < .7f) continue; if (pics) Screenshot(new[] { "puzzle_sky_" + names[i] }); break; }
				PzCheck(PzWorld.Bursts - had == want, "rockets, " + names[i] + ": " + (PzWorld.Bursts - had) + " of " + want + " burst, the dearest frame " + one.ToString("0.0") + " ms"); yield return new WaitForSeconds(3.5f);
			}
			PzCheck(frames > 0 && sum / Mathf.Max(1, frames) < 1f, "rockets under 1 ms a frame: " + (sum / Mathf.Max(1, frames)).ToString("0.00") + " ms, the most " + most.ToString("0.0")); PzLog("bursts in all: " + (PzWorld.Bursts - start)); AzureSkyHour(12f);
		}

		static IEnumerator PzLoaded()
		{
			yield return new WaitForSeconds(3f); PzBook b = PzKept; if (!PzCheck(b != null, "the book is still there")) yield break; OldComputer pc = OldComputer.All.FirstOrDefault(c => c != null && c.Placed); if (!PzCheck(pc != null, "and the computer")) yield break;
			if (b.All) { PzCheck(PzWorld.KeepState == "10", "one was taken: " + PzWorld.KeepState); yield return PzUntil("the other lies there again", () => PzOnGround(1) > 0, 12f); yield return new WaitForSeconds(2f); PzCheck(PzOnGround(1) == 1 && PzOnGround(0) == 0, "once, and not the taken one"); if (Raft_Network.IsHost && PzWorld.Lying(1) != null) PickupObjectManager.RemovePickupItemNetwork(PzWorld.Lying(1), RAPI.GetLocalPlayer().steamID); yield return new WaitForSeconds(2f); PzCheck(PzWorld.KeepState == "11", "now both"); yield break; }
			OldComputerWindow.TestHands = true; PzHand h = PzSit(pc); if (!PzCheck(h != null, "the game opens")) yield break; h.W.Go(10); PzLevel want = PzLevels.Make(10); want.Begin(PzLink.Seed()); foreach (string m in want.Answer().Take(8).ToList()) want.Play(m); PzCheck(b.Done == 9 && h.W.Level.Save() == want.Save(), "nine are open, and the tenth is as it was left"); foreach (string m in h.W.Level.Answer()) { h.W.Level.Hand(h, m); if (h.W.Level.Solved) break; } PzCheck(PzKept.Done == 10, "and can be solved from there");
		}

		static int PzMoves(PzLevel l) { string s = l.Save(); int c = s.LastIndexOf(','), n; return c >= 0 && int.TryParse(s.Substring(c + 1), out n) ? n : 0; }
		/// <summary>Lock 4 in turns: one the even moves, the other the odd ones.</summary>
		static IEnumerator PzTurns(PzHand h, int mine)
		{
			float until = Time.realtimeSinceStartup + 90f; while (PzKept.Done < 4 && Time.realtimeSinceStartup < until) { PzLevel l = h.W.Level; if (l != null && l.No == 4 && !l.Solved && PzMoves(l) % 2 == mine) { string m = l.Answer().FirstOrDefault(); if (m != null) l.Hand(h, m); } yield return new WaitForSeconds(.15f); }
			PzCheck(PzKept.Done == 4, "lock 4 opened together"); yield return new WaitForSeconds(1.5f); PzCheck(h.W.Level != null && h.W.Level.Solved, "and it is shown here");
		}
		static IEnumerator PzHost()
		{
			var got = new OldComputer[2]; var deck = new Vector3[1]; yield return PzReady(2, got, deck); if (got[1] == null) yield break; PzWorld.Put(PzMade(3), "", ""); PzHand h = PzSit(got[0]); if (!PzCheck(h != null, "the game opens")) yield break; h.W.Go(4); string start = h.W.Level.Save();
			yield return PzUntil("the guest sits at the other one", () => got[1].State != null && got[1].State.User != 0, 90f); yield return new WaitForSeconds(3f); h.W.Level.Hand(h, h.W.Level.Answer().First()); string one = h.W.Level.Save(); PzCheck(one != start, "a move"); yield return PzUntil("the guest's move is seen here", () => PzMoves(h.W.Level) == 2, 20f); yield return PzUntil("the guest's reset is seen here", () => h.W.Level.Save() == start, 20f); yield return PzTurns(h, 0);
			yield return new WaitForSeconds(4f); PzWorld.Put(PzMade(PzBook.Locks), "", ""); yield return new WaitForSeconds(3f); h.W.Go(PzBook.Locks + 1); h.Os.Tick(.05f); OcIn(h.Os, h.W, 420, 386); yield return PzUntil("the chest is open", () => PzKept.ChestAt > 0f, 10f); yield return new WaitForSeconds(5f); PzCheck(PzWorld.Dropped == 2, "two were dropped, not more: " + PzWorld.Dropped);
			yield return PzUntil("the guest took the first", () => PzWorld.KeepState == "10", 30f); PzCheck(PzBag(0) == 0, "and not I"); if (PzWorld.Lying(1) != null) PickupObjectManager.RemovePickupItemNetwork(PzWorld.Lying(1), RAPI.GetLocalPlayer().steamID); yield return new WaitForSeconds(2f); PzCheck(PzWorld.KeepState == "11" && PzBag(1) == 1 && PzWorld.Dropped == 2, "I took the second"); int had = PzWorld.Bursts; yield return PzUntil("the guest's rocket is seen here", () => PzWorld.Bursts > had, 30f); yield return new WaitForSeconds(3f); OldComputerWindow.Close(); PzWorld.Put("", "", ""); PzClear();
		}
		static IEnumerator PzGuest()
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null || Raft_Network.IsHost) { PzCheck(false, "a joined player"); yield break; } OldComputerWindow.TestHands = true; yield return PzUntil("two computers, and the host at one", () => { PzBook k = PzKept; return k != null && k.Done == 3 && OldComputer.All.Count(c => c != null && c.Placed) >= 2 && OldComputer.All.Any(c => c.State != null && c.State.User != 0); }, 120f); yield return new WaitForSeconds(2f);
			OldComputer pc = OldComputer.All.FirstOrDefault(c => c != null && c.Placed && c.State != null && c.State.User == 0); if (!PzCheck(pc != null, "one is free")) yield break; MovePlayerTo(pc.transform.position + pc.transform.forward * 1.2f + Vector3.up * .3f); yield return new WaitForSeconds(1f); PzHand h = PzSit(pc); if (!PzCheck(h != null, "the game opens")) yield break; h.W.Go(4); PzLevel fresh = PzLevels.Make(4); fresh.Begin(PzKept.Seed); string start = fresh.Save();
			yield return PzUntil("the host's move is seen here", () => PzMoves(h.W.Level) == 1, 30f); yield return new WaitForSeconds(1f); h.W.Level.Hand(h, h.W.Level.Answer().First()); PzCheck(PzMoves(h.W.Level) == 2, "a move of mine, at once"); yield return new WaitForSeconds(3f); h.W.Restart(); yield return new WaitForSeconds(2f); PzCheck(h.W.Level.Save() == start && PzKept.State == start, "reset, also at the host"); yield return PzTurns(h, 1);
			yield return PzUntil("all are open", () => PzKept.All, 30f); h.W.Go(PzBook.Locks + 1); yield return new WaitForSeconds(2.5f); h.Os.Tick(.05f); if (PzKept.ChestAt <= 0f) OcIn(h.Os, h.W, 420, 386); yield return PzUntil("the chest is open here, too", () => PzKept.ChestAt > 0f, 15f); yield return new WaitForSeconds(6f); PzCheck(PzOnGround(0) == 1 && PzOnGround(1) == 1, "two things lie there: " + PzOnGround(0) + " and " + PzOnGround(1)); PzCheck(UnityEngine.Object.FindObjectsOfType<PzWorld.KeepsakeShown>().Count(k => k.Shown) == 2, "both as themselves, not as boxes"); PzCheck(PzWorld.LooksLeft == 0, "and nothing is searched any more"); float look = PzWorld.LookOnce(); PzCheck(look < 2f, "a look costs " + look.ToString("0.00") + " ms");
			PickupItem_Networked p = UnityEngine.Object.FindObjectsOfType<PickupItem_Networked>().FirstOrDefault(q => q.gameObject.activeInHierarchy && q.PickupItem != null && q.PickupItem.itemInstance != null && PzWorld.Which(q.PickupItem.itemInstance.UniqueName) == 0); if (PzCheck(p != null, "the first is found")) PickupObjectManager.RemovePickupItemNetwork(p, me.steamID); yield return PzUntil("I took it", () => PzBag(0) == 1, 10f); yield return PzUntil("the host took the other", () => PzWorld.KeepState == "11", 30f);
			PcWindow s = h.Os.Open(new PcSkies()); if (s == null) s = h.Os.Front; h.Os.Tick(.05f); int had = PzWorld.Bursts; yield return new WaitForSeconds(2f); OcIn(h.Os, s, 210, 165); yield return PzUntil("my rocket bursts here", () => PzWorld.Bursts > had, 10f); if (PzBag(0) > 0) me.Inventory.RemoveItem(TrophySpecs.Keep[0].Name, PzBag(0));
		}
	}
}
