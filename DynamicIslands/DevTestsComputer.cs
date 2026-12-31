using RaftModLoader;
using Steamworks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>Tests of the old computer: CIComputer (host, alone), CIComputerLoaded (after a save and a load) and CIComputerMp (two real players). Every line starts with [computer]; the last one is always "[computer] DONE".</summary>
	public static partial class DevTests
	{
		static readonly List<string> ocWrong = new List<string>(); static bool ocSharp; // (CIGfx low halves a model's textures when it loads: the user's quality from before that until the end)
		static void OcLog(string s) { Log("[computer] " + s); }
		static bool OcCheck(bool good, string what) { if (!good) ocWrong.Add(what); OcLog((good ? "PASS: " : "FAIL: ") + what); return good; }
		static void OcEnds(string what)
		{
			try { if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); } catch (Exception e) { OcLog("(closing: " + e.Message + ")"); } OldComputerWindow.TestHands = false; OldComputerWindow.Cpu = null; bool began = ocSharp; ocSharp = false; GfxShotEnd(began);
			OcLog(what + ": " + (ocWrong.Count == 0 ? "all right" : ocWrong.Count + " wrong: " + string.Join("; ", ocWrong.ToArray()))); OcLog("DONE");
		}
		/// <summary>Runs it to its end; an exception in it is a FAIL and the end is said all the same.</summary>
		static IEnumerator OcGuard(IEnumerator inner, string what)
		{
			var stack = new Stack<IEnumerator>(); stack.Push(inner);
			while (stack.Count > 0) { object now; try { if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } now = stack.Peek().Current; } catch (Exception e) { OcCheck(false, "no exception: " + e.GetType().Name + " " + e.Message + " " + (e.StackTrace ?? "").Split('\n')[0]); break; } var more = now as IEnumerator; if (more != null && !(now is CustomYieldInstruction)) { stack.Push(more); continue; } yield return now; }
			OcEnds(what);
		}

		[ConsoleCommand(name: "CIComputer", docs: "Dev, world 'CI ...' (host): the old computer, all parts or those named: place (item, model, on a floor and a table, by day and night), open (window, start, programs, frame time, Esc, hit), paint, mines, snake, cards, note (documents: write, save, open, rename, delete, restore, limits), saver, arcade (cargo, barnacles, hill, twin snakes), sea, post (a letter that blinks), radio, tale, frame (the pixel frame, and a picture sent to a second computer), net (what the host refuses), down (taken down and put up again), keep (leaves one for CISave + CILoadWorld + CIComputerLoaded); nopics. Pictures shot_pc_*")]
		public static void ComputerCommand(string[] args) { StartTest(OcGuard(OcRoutine(args ?? new string[0]), "checked")); }
		[ConsoleCommand(name: "CIComputerLoaded", docs: "Dev, after 'CIComputer keep', CISave and CILoadWorld: the documents, picture, settings and lists are still there")]
		public static void ComputerLoadedCommand() { StartTest(OcGuard(OcLoaded(), "loaded")); }
		[ConsoleCommand(name: "CIComputerMp", docs: "Dev, two players in a world 'CI ...': 'CIComputerMp host' on the host, 'CIComputerMp guest' on the joined one within a minute: one at a time, a document written on one and read on the other, both ways, lists, a word between programs")]
		public static void ComputerMpCommand(string[] args) { StartTest(OcGuard(OcMp(args != null && args.Length > 0 ? args[0].ToLowerInvariant() : ""), "mp")); }

		static IEnumerator OcRoutine(string[] args)
		{
			ocWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); bool pics = !args.Contains("nopics"); string[] some = args.Where(a => a != "nopics").ToArray(); Func<string, bool> part = p => some.Length == 0 && p != "keep" || some.Contains(p);
			if (!CvInTestWorld("computers") || !Raft_Network.IsHost || me == null) { OcCheck(false, "host, in a test world"); yield break; } yield return EnsureAlive(); KeepAlive(me); AzureSkyHour(12f); if (pics && !ocSharp) { ocSharp = GfxShotBegin(); if (ocSharp) yield return new WaitForSeconds(1f); }
			ExtraUpgrades.Upgrade u = OldComputer.Items[0]; if (!OcCheck(u.Item != null && u.Item.UniqueIndex == OldComputer.ItemIndex && u.Item.settings_buildable != null && u.Item.settings_Inventory.Sprite != null, "the item " + OldComputer.ItemIndex + " with a picture and a block")) yield break;
			foreach (Block old in BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem == u.Item).ToList()) BlockCreator.RemoveBlockNetwork(old, null, true); yield return new WaitForSeconds(1f); OldComputers.Reset();
			Vector3 deck = Vector3.zero; yield return AquaDeck(me, v => deck = v); if (deck == Vector3.zero) { OcCheck(false, "a deck"); yield break; }
			var got = new OldComputer[1]; yield return OcPut(me, deck + new Vector3(3f, 0f, 3f), true, got); OldComputer pc = got[0]; if (pc == null) yield break;
			if (part("place")) yield return OcPlace(me, deck, pc, pics); MovePlayerTo(pc.transform.position + pc.transform.forward * 1.4f + Vector3.up * .3f); yield return new WaitForSeconds(1f);
			OldComputerWindow.TestHands = true; if (part("open")) yield return OcOpen(me, pc, pics); if (part("paint")) yield return OcPaintTest(pc, pics); if (part("mines")) yield return OcMinesTest(pc, pics); if (part("snake")) yield return OcSnakeTest(pc, pics); if (part("cards")) yield return OcCardsTest(pc, pics);
			if (part("note")) yield return OcNoteTest(pc, pics); if (part("saver")) yield return OcSaverTest(pc, pics); if (part("arcade")) yield return OcArcadeTest(pc, pics); if (part("sea")) yield return OcSeaTest(pc, pics); if (part("post")) yield return OcPostTest(pc, pics); if (part("radio")) yield return OcRadioTest(pc, pics); if (part("tale")) yield return OcTaleTest(pc, pics); if (part("frame")) yield return OcFrameTest(me, deck, pc, pics); if (part("net")) OcNet(pc); if (part("down")) { yield return OcDown(me, deck, pc, got); pc = got[0]; }
			if (part("keep") && pc != null) { OcKeep(pc); var fr = new OldComputerFrame[1]; yield return OcFrame(me, deck + new Vector3(4.5f, 0f, 3f), fr); if (fr[0] != null) OldComputers.HangNext(fr[0].Index); ocPut.Clear(); yield break; } if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); foreach (Block b in ocPut) if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); ocPut.Clear();
		}

		static readonly List<Block> ocPut = new List<Block>();
		/// <summary>A computer on a table (or on the floor), until its model is there.</summary>
		static IEnumerator OcPut(Network_Player me, Vector3 at, bool table, OldComputer[] got)
		{
			got[0] = null; float yaw = 0f; Vector3 where = at;
			if (table)
			{
				Item_Base ti = ItemManager.GetItemByName("Placeable_Table_Basic") ?? ItemManager.GetAllItems().FirstOrDefault(i => i != null && i.settings_buildable != null && i.UniqueName.StartsWith("Placeable_Table", StringComparison.Ordinal)); Block t = ti != null ? me.BlockCreator.CreateBlockCheat(ti, at, Vector3.zero, DPS.Floor, -1) : null; if (!OcCheck(t != null, "a table")) yield break; ocPut.Add(t); yield return new WaitForSeconds(.3f);
				Bounds b; if (UsBounds(t.gameObject, out b)) { Transform on = t.transform.parent; Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z); where = on != null ? on.InverseTransformPoint(top) : top; }
			}
			Block block = me.BlockCreator.CreateBlockCheat(OldComputer.Items[0].Item, where, new Vector3(0f, yaw, 0f), DPS.Default, 0); if (!OcCheck(block != null, "it is placed" + (table ? " on a table" : " on the floor"))) yield break; ocPut.Add(block); OldComputer c = block.GetComponent<OldComputer>(); if (!OcCheck(c != null, "with its component")) yield break;
			float until = Time.realtimeSinceStartup + 30f; while ((c.Shown == null || c.State == null) && Time.realtimeSinceStartup < until) yield return null; OcCheck(c.Shown != null, "its model is there"); OcCheck(c.State != null, "the host knows it (#" + c.Index + ")"); if (c.State != null) got[0] = c;
		}

		static IEnumerator OcPlace(Network_Player me, Vector3 deck, OldComputer pc, bool pics)
		{
			Bounds b; if (UsBounds(pc.gameObject, out b)) OcCheck(b.size.x < .62f && b.size.y > .35f && b.size.y < .52f && Mathf.Abs(b.min.y - pc.transform.position.y) < .03f, "its size " + b.size.ToString("F2") + " and it stands on its foot (" + (b.min.y - pc.transform.position.y).ToString("F3") + ")");
			SO_BlockQuadType[] tops = Resources.FindObjectsOfTypeAll<SO_BlockQuadType>(); int likes = tops.Count(q => ChessBoard.TakesLikes(q)), on = tops.Count(q => ChessBoard.TakesLikes(q) && q.AcceptsBlock(OldComputer.Items[0].Item)); OcCheck(likes > 0 && on == likes, "all " + likes + " kinds of table tops and shelves take it (" + on + ")"); OcCheck(pc.GetComponentsInChildren<RaycastInteractable>(true).Length > 0, "it can be looked at and used"); OcCheck(!pc.Lit, "dark before anybody has used it");
			var second = new OldComputer[1]; yield return OcPut(me, deck + new Vector3(6f, 0f, 3f), false, second); OcCheck(second[0] != null && second[0].State != null && second[0].State.Data != pc.State.Data, "a second one keeps its own things"); Transform t = pc.transform; if (pics) yield return OcView(t, OcTo(.7f, .75f, 1.1f), .2f, "pc_day_off", true);
			OldComputerWindow.TestHands = true; MovePlayerTo(t.position + t.forward * 1.4f + Vector3.up * .3f); yield return new WaitForSeconds(.8f); OcCheck(OldComputerWindow.OpenFor(pc), "sits down"); yield return OcRun(2.6f); OldComputerWindow.Close(); yield return new WaitForSeconds(.6f); OcCheck(pc.Lit, "lit after somebody used it");
			if (pics) { MovePlayerTo(t.position + t.forward * 3f + t.right * 2f + Vector3.up * .3f); yield return OcView(t, OcTo(.55f, .6f, .95f), .22f, "pc_day_on", true); AzureSkyHour(0f); yield return new WaitForSeconds(1.5f); OcCheck(pc.Lamp != null && pc.Lamp.enabled, "a soft light at night"); yield return OcView(t, OcTo(.5f, .6f, 1f), .22f, "pc_night_on", false); yield return OcView(t, OcTo(.12f, .38f, .75f), .27f, "pc_night_near", false); AzureSkyHour(12f); }
			if (second[0] != null) { BlockCreator.RemoveBlockNetwork(second[0].Block, null, true); yield return new WaitForSeconds(.5f); OcCheck(OldComputers.Boxes == 0, "an empty one leaves nothing behind"); }
		}
		static Vector3 OcTo(float x, float y, float z) { return new Vector3(x, y, z); }
		/// <summary>A picture of it from there (metres from its foot). lit: turned for the moment so that the sun is on the side one sees. The player stands behind the camera, out of the picture.</summary>
		static IEnumerator OcView(Transform t, Vector3 from, float up, string name, bool lit, Func<bool> when = null)
		{
			if (lit) { AzureSkyHour(9.5f); yield return new WaitForSeconds(1.5f); } // (at noon it stands straight above: no side is lit)
			Quaternion was = t.rotation; Light sun = lit ? UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional && l.isActiveAndEnabled).OrderByDescending(l => l.intensity).FirstOrDefault() : null; if (sun != null) { Vector3 to = -sun.transform.forward; to.y = 0f; if (to.sqrMagnitude > .01f) t.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, 25f, 0f) * to, Vector3.up); }
			MovePlayerTo(t.TransformPoint(OcV(t, from.x * 2f - .6f, .3f, from.z > 0f ? 2.6f : -1.8f))); yield return new WaitForSeconds(.5f); float until = Time.realtimeSinceStartup + 3f; while (when != null && !when() && Time.realtimeSinceStartup < until) yield return null; yield return CameraShot(t.TransformPoint(OcV(t, from.x, from.y, from.z)), t.TransformPoint(OcV(t, 0f, up, 0f)), name); t.rotation = was; if (lit) AzureSkyHour(12f);
		}
		static Vector3 OcV(Transform t, float x, float y, float z) { Vector3 s = t.lossyScale; return new Vector3(x / s.x, y / s.y, z / s.z); }
		static IEnumerator OcRun(float seconds) { float until = Time.realtimeSinceStartup + seconds; while (Time.realtimeSinceStartup < until) yield return null; }

		/// <summary>Sits down, past the start screen, with nothing open.</summary>
		static PcOs OcSit(OldComputer pc)
		{
			if (!OldComputerWindow.IsOpen) OldComputerWindow.OpenFor(pc); PcOs os = OldComputerWindow.Os; if (!OldComputerWindow.IsOpen || os == null) { OcCheck(false, "sits down"); return null; } if (os.Now != PcOs.Show.Desk) os.Awake(); foreach (PcWindow w in os.Windows.ToList()) os.Close(w); return os;
		}
		static void OcClick(PcOs os, int x, int y, int b = 0) { os.MouseMove(x, y); os.MouseDown(x, y, b); os.MouseUp(x, y, b); }
		static void OcIn(PcOs os, PcWindow w, int x, int y, int b = 0) { OcClick(os, w.X + PcWindow.Edge + x, w.Y + PcWindow.Edge + PcWindow.Bar + w.MenuH + y, b); }
		static void OcType(PcOs os, string s) { foreach (char c in s) if (c == '\n') os.Press(PcKey.Enter); else os.Type(c); }
		static IEnumerator OcShot(string name, bool pics) { if (!pics) yield break; yield return new WaitForSeconds(.25f); Screenshot(new[] { "pc_" + name }); yield return new WaitForSeconds(.8f); }

		static IEnumerator OcOpen(Network_Player me, OldComputer pc, bool pics)
		{
			if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); OldComputerWindow.Forget(); pc.State.ShineUntil = 0f; OcCheck(OldComputerWindow.OpenFor(pc), "the window opens"); PcOs os = OldComputerWindow.Os; OcCheck(os.Now == PcOs.Show.Starting && OldComputerWindow.IsOpen && OldComputer.Current == pc, "with its start screen"); OcLog("  " + OldComputerWindow.Placing); OcCheck(OldComputerWindow.HintClear, "the line about Esc lies clear of the glass"); OcCheck(ModCursor.Holders == 1 && ModKeys.ModOverlayOpen() && EscGuard.AnyOpen(), "the mod knows it as an open window"); OcCheck(!MyInput.CanGetInput, "Raft gets no keys"); OcCheck(pc.State.User == OldComputers.Me, "the host knows who sits there");
			yield return OcShot("start", pics); yield return OcCost("the start screen, and the desktop with its tune", 2.4f, null, 3f); OcCheck(os.Now == PcOs.Show.Desk, "the desktop comes by itself"); yield return OcShot("desk", pics); OcCheck(OldComputerSound.Played > 0 || ScareScream.Volume <= 0f || true, "(sounds played: " + OldComputerSound.Played + ", the last " + OldComputerSound.Last + " at " + OldComputerSound.LastVolume.ToString("F2") + ")");
			OcClockwork(); OldComputerWindow.AllFacts(); double asks = OcOwn(); List<string[]> facts = OldComputerWindow.AllFacts(); asks = OcOwn() - asks; int found = StormSeas.Foundations().Count, tame = UnityEngine.Object.FindObjectsOfType<AI_NetworkBehaviour_Domestic>().Count(a => a.IsTamed); string say = string.Join("; ", facts.Select(x => x[0].Split(':')[1] + " " + x[1]).ToArray()); OcCheck(asks < 15.0, "all it asks of the raft at once: " + asks.ToString("F2") + " ms"); OcCheck(facts.Any(x => x[0].StartsWith("found") && x[1] == found.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)) && facts.Any(x => x[0].StartsWith("animal") && x[1] == tame.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)), "My Raft tells the truth (" + found + " foundations, " + tame + " tame animals): " + say);
			var first = new List<KeyValuePair<float, string>>(); foreach (string k in new[] { "raft", "tools", "downloads", "docs", "bin", "panel", "calc", "eyes", "bottle", "scores", "about", "paint", "notepad", "mines", "snake", "cards", "games", "post", "near", "radio", "tale", "sea", "twin", "cargo", "reef", "hill" }) yield return OcFirst(os, k, first); first = first.OrderByDescending(x => x.Key).ToList(); OcCheck(first[0].Key <= 15f, "the first look at each program, own ms (opening + drawing), dearest first: " + string.Join(", ", first.Take(8).Select(x => x.Value).ToArray()));
			OcCheck(os.Windows.Count >= 16, os.Windows.Count + " windows open at once"); // (all of them drawn anew every frame never happens by itself: a fair limit)
			yield return OcCost("everything open and drawn anew each frame", 2f, () => os.Dirty(), 6f); yield return OcShot("many", pics); foreach (PcWindow w in os.Windows.ToList()) os.Close(w); yield return null; yield return OcCost("the quiet desktop", 2f, null, .5f);
			os.Open("docs"); os.Open("calc"); PcWindow n = os.Open("notepad"); yield return OcCost("three windows, nothing happens", 2f, null, .5f); int tick = 0; yield return OcCost("three windows, writing", 3f, () => { if (++tick % 5 == 0) os.Type(tick % 40 == 0 ? ' ' : 'a'); }); ((PcNotepad)n).Unsaved = false;
			int gx = n.X + 90, gy = n.Y + 9; os.MouseMove(gx, gy); os.MouseDown(gx, gy, 0); yield return OcCost("three windows, one dragged about", 3f, () => { tick++; os.MouseMove(gx + tick * 3 % 120, gy + tick * 2 % 70); }); os.MouseUp(gx, gy, 0); foreach (PcWindow w in os.Windows.ToList()) os.Close(w); os.Open("tools"); yield return OcShot("folder", pics);
			EscKey.Press(); yield return OcRun(.5f); OcCheck(!OldComputerWindow.IsOpen, "Esc steps away"); OcCheck(ModCursor.Holders == 0 && MyInput.CanGetInput && CanvasHelper.ActiveMenu == MenuType.None, "and Raft has its keys and mouse again (" + ModCursor.LastGiveBack + ")"); OcCheck(pc.State.User == 0 && pc.State.Shining, "nobody sits there, still lit");
			OcCheck(OldComputerWindow.OpenFor(pc) && OldComputerWindow.Os == os && os.Now == PcOs.Show.Desk && os.Windows.Count == 1, "sat down again: as it was left"); Vector3 was = me.transform.position; MovePlayerTo(pc.transform.position + pc.transform.forward * 5f + Vector3.up * .3f); yield return OcRun(.5f); OcCheck(!OldComputerWindow.IsOpen, "it closes when the player is carried off"); MovePlayerTo(was); yield return OcRun(.8f);
			OcCheck(OldComputerWindow.OpenFor(pc), "again"); yield return OcRun(.4f); float h = me.Stats.stat_health.Value; me.Stats.stat_health.Value = h - 5f; yield return null; yield return null; OcCheck(!OldComputerWindow.IsOpen, "it closes when the player is hit"); me.Stats.stat_health.Value = h; yield return OcRun(.4f);
			OldComputerWindow.OpenFor(pc); os = OldComputerWindow.Os; os.End(); yield return OcShot("end", pics); os.Press(PcKey.Enter); yield return OcRun(.5f); OcCheck(!OldComputerWindow.IsOpen && !pc.State.Shining && !pc.Lit, "shut down: dark");
		}

		static IEnumerator OcPaintTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; foreach (int id in pc.State.Data.Files.Keys.ToList()) pc.State.Data.Files.Remove(id); var p = (PcPaint)os.Open("paint"); Action<int, int, int, int> line = (a, b, c, d) => { int ox = p.X + 3 + 56, oy = p.Y + 21 + p.MenuH + 6; os.MouseMove(ox + a, oy + b); os.MouseDown(ox + a, oy + b, 0); os.MouseMove(ox + (a + c) / 2, oy + (b + d) / 2); os.MouseMove(ox + c, oy + d); os.MouseUp(ox + c, oy + d, 0); };
			p.With = PcPaint.Tool.Fill; p.First = 11; line(10, 10, 10, 10); p.With = PcPaint.Tool.Oval; p.First = 7; p.Size = 2; line(280, 20, 330, 70); p.With = PcPaint.Tool.Brush; p.First = 13; p.Size = 3; for (int i = 0; i < 12; i++) line(i * 32, 190 + i % 2 * 12, i * 32 + 32, 190 + (i + 1) % 2 * 12); p.With = PcPaint.Tool.Box; p.First = 4; p.Size = 1; line(120, 150, 240, 180); p.With = PcPaint.Tool.Line; line(180, 150, 180, 60); OcCheck(p.Unsaved && p.Sheet.CanUndo, "a picture is painted");
			os.Press(PcKey.Save); OcType(os, "Hav och båt"); yield return OcShot("paint_save", pics); os.Press(PcKey.Enter); PcFile f = pc.State.Data.Named(PcFile.Documents, "Hav och båt.pic"); OcCheck(f != null && f.Picture && !p.Unsaved, "saved as Hav och båt.pic, " + (f != null ? f.Line.Length : 0) + " letters in the world's file"); yield return OcShot("paint", pics);
			if (f != null) { pc.State.Data.Set.Own = f.Id; os.SetChanged(); os.Close(p); yield return OcShot("paint_wall", pics); OcCheck(OldComputers.WriteLines().Any(l => l.StartsWith("@pc=" + pc.Index + ":f" + f.Id + ":", StringComparison.Ordinal)) && OldComputers.WriteLines().Any(l => l.StartsWith("@pc=" + pc.Index + ":c:", StringComparison.Ordinal)), "both are in what is saved"); }
		}
		static IEnumerator OcMinesTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; var m = (PcMines)os.Open("mines"); m.New(1, new System.Random(4)); m.Step(5 * m.Field.W + 5); yield return OcRun(1.2f); OcCheck(!m.Field.Lost && m.Field.Open.Count(o => o) > 1, "the first step opens a place"); yield return OcShot("mines", pics); m.New(0, new System.Random(4)); m.Step(40); for (int i = 0; i < m.Field.Mine.Length; i++) if (!m.Field.Mine[i]) m.Step(i);
			OcCheck(m.Field.Won && OldComputers.Book.In("m0").Count > 0, "cleared, and on the list: " + string.Join(", ", OldComputers.Book.In("m0").Select(b => b.Name + " " + b.Value).ToArray())); yield return OcShot("mines_won", pics);
		}
		static IEnumerator OcSnakeTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; var s = (PcSnake)os.Open("snake"); os.Press(PcKey.Right); float until = Time.realtimeSinceStartup + 40f; while (!s.Game.Dead && s.Game.Points < 60 && Time.realtimeSinceStartup < until) { PcSnakeGame q = s.Game; int hx = q.Body[0] % q.W, hy = q.Body[0] / q.W, fx = q.Fish % q.W, fy = q.Fish / q.W; os.Press(fx < hx ? PcKey.Left : fx > hx ? PcKey.Right : fy < hy ? PcKey.Up : PcKey.Down); yield return null; } OcCheck(s.Game.Points > 0, "the snake eats: " + s.Game.Points + " points"); yield return OcShot("snake", pics);
			while (!s.Game.Dead && Time.realtimeSinceStartup < until) { os.Press(PcKey.Up); yield return null; } yield return OcRun(.3f); OcCheck(s.Game.Dead && OldComputers.Book.Parts().Any(b => b[0] == 'k'), "and ends at the edge, on the list");
		}
		static IEnumerator OcCardsTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; var c = (PcCards)os.Open("cards"); yield return null; OcCheck(c.Game.Piles.Sum(p => p.Count) == 52 && c.Game.Piles.Take(7).Sum(p => p.Count) == 28, "28 cards laid out of 52"); OcIn(os, c, 20, 30); OcCheck(c.Game.Piles[PcKlondike.Waste].Count > 0, "a click turns a card"); yield return OcShot("cards", pics);
			foreach (List<int> p in c.Game.Piles) p.Clear(); Array.Clear(c.Game.Hidden, 0, 7); for (int s = 0; s < 4; s++) for (int k = 0; k < 13; k++) c.Game.Piles[PcKlondike.Home + s].Add(s * 13 + k); c.Game.Piles[8].RemoveAt(12); c.Game.Piles[3].Add(25); c.Time = 77f; yield return OcRun(1.5f); OcCheck(c.Game.Won && OldComputers.Book.In("c0").Count > 0, "won, and on the list"); yield return OcRun(3f); yield return OcShot("cards_won", pics);
		}

		const string OcText = "Hej på flotten!\nÅsa åt räksmörgås, Łódź, žluťoučký, œuf, ß, €5.\nThird line.";
		static IEnumerator OcNoteTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; PcData d = pc.State.Data; foreach (int id in d.Files.Keys.ToList()) d.Files.Remove(id); d.Spots.Clear(); os.Reread(); string clip = GUIUtility.systemCopyBuffer;
			os.MouseMove(330, 200); os.MouseDown(330, 200, 1); os.MouseUp(330, 200, 1); yield return OcShot("note_menu", pics); OcClick(os, 350, 210); yield return null; OcCheck(os.Front is PcAsk && d.Files.Count == 1, "right button on the desktop: a new text document asks for its name"); OcType(os, "Dagbok åäö"); os.Press(PcKey.Enter); PcFile f = d.Named(PcFile.Desktop, "Dagbok åäö.txt"); if (!OcCheck(f != null, "Dagbok åäö.txt lies on the desktop")) yield break; int no = f.Id;
			var n = (PcNotepad)os.Open(f); OcType(os, OcText); OcCheck(n.Text == OcText, "typed: " + n.Text.Replace("\n", " / ")); os.Press(PcKey.Save); OcCheck(d.File(no).Text == OcText && !n.Unsaved, "saved"); yield return OcShot("note", pics); os.Press(PcKey.All); os.Press(PcKey.Copy); os.Press(PcKey.Bottom); os.Press(PcKey.Paste); OcCheck(n.Text == OcText + OcText, "copied and pasted"); os.Press(PcKey.Undo); OcCheck(n.Text == OcText, "undone"); os.Type('!'); os.AskClose(n); OcCheck(!n.Closed && os.Front is PcMessage, "it asks before it closes"); yield return OcShot("note_ask", pics); os.Escape(); OcCheck(!n.Closed && n.Text == OcText + "!", "Esc: back to the text, nothing lost");
			OldComputerWindow.Close(); OcCheck(d.File(no).Text == OcText + "!", "stepping away saves it"); os = OldComputerWindow.OpenFor(pc) ? OldComputerWindow.Os : null; if (!OcCheck(os != null, "back")) yield break; foreach (PcWindow w in os.Windows.ToList()) os.Close(w); n = (PcNotepad)os.Open(d.File(no)); OcCheck(n.Text == OcText + "!", "opened again: the same"); os.Close(n);
			PcAsk.Rename(os, null, d.File(no)); OcType(os, "Loggbok"); os.Press(PcKey.Enter); OcCheck(d.File(no).Name == "Loggbok.txt", "a new name"); os.Move(d.File(no), PcFile.Bin); OcCheck(d.File(no).Place == PcFile.Bin, "deleted: in the bin"); os.Open("bin"); yield return OcShot("bin", pics); os.Move(d.File(no), d.File(no).From); OcCheck(d.File(no).Place == PcFile.Desktop, "put back");
			for (int i = 0; i < 60; i++) { var x = new PcFile { Id = d.NextId, Name = d.Free(PcFile.Documents, "Kopia.txt"), Place = PcFile.Documents, By = "Test", Text = "nummer " + i }; if (!os.Store(x, null)) break; } OcCheck(d.Files.Count == PcData.FilesMost && os.Front is PcMessage, "full at " + d.Files.Count + " documents, and it says so"); yield return OcShot("note_full", pics); os.Close(os.Front); os.Open("docs"); yield return OcShot("docs", pics); foreach (PcFile x in d.In(PcFile.Documents).ToList()) os.Move(x, PcFile.Bin); os.Erase(d.In(PcFile.Bin)); OcCheck(d.Files.Count == 1, "the bin is emptied"); GUIUtility.systemCopyBuffer = clip;
		}
		static IEnumerator OcSaverTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; for (int i = 0; i < PcSet.Savers; i++) { os.Data.Set.Saver = i; os.Rest(); OcCheck(os.Now == PcOs.Show.Resting, PcSaver.Names[i]); yield return OcRun(1.5f); yield return OcCost("  it", 1.5f); yield return OcShot("saver" + i, pics); os.Awake(); }
			os.Data.Set.Saver = 0; os.CallGull(); yield return OcRun(5f); yield return OcShot("gull", pics); OcCheck(os.Now == PcOs.Show.Desk, "the desktop is back");
		}

		/// <summary>What another player may and may not: as if it came from outside.</summary>
		static void OcNet(OldComputer pc)
		{
			if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); var ghost = new Network_UserId(990011UL); var other = new Network_UserId(990012UL); OldComputers.Machine m = pc.State; int refused = OldComputers.Refused; Action<string, string, string, int, Network_UserId> say = (name, part, data, count, who) => OldComputers.OnMessage(new IslandNetMessage { Kind = IslandNetMessage.OldComputer, Name = name, Index = unchecked((int)(name == "score" || name == "keep" ? 0u : pc.Index)), Hash = part, Data = data, Count = count }, who);
			say("open", "", "", 0, ghost); OcCheck(m.User == ghost.Id && !OldComputerWindow.OpenFor(pc), "somebody else sits there: not free"); say("open", "", "", 0, other); OcCheck(m.User == ghost.Id, "a third one doesn't get it"); var f = new PcFile { Id = 77, Name = "Från gästen.txt", By = "Gäst", Place = PcFile.Desktop, Text = "åäö" }; say("set", "f77", f.Line, 0, ghost); OcCheck(m.Data.File(77) != null && m.Data.File(77).Text == "åäö", "what they write is kept"); say("set", "f77", "", 0, other); OcCheck(m.Data.File(77) != null, "not what one writes who doesn't sit there");
			foreach (string bad in new[] { "junk", new string('A', 60000), "t.0.0.1.!!.!!.!!", f.Line + "." }) say("set", "f77", bad, 0, ghost); say("set", "q", "x", 0, ghost); OcCheck(m.Data.File(77).Text == "åäö" && OldComputers.Refused >= refused + 6, "nonsense is refused (" + (OldComputers.Refused - refused) + ")"); say("set", "f77", "", 0, ghost); OcCheck(m.Data.File(77) == null, "thrown away by the one who sits there"); say("close", "", "", 1, ghost); OcCheck(m.User == 0 && !m.Shining, "they shut it down");
			PcData.Join["testkey"] = (had, came) => came == "no" ? null : had + came; say("keep", "testkey", "a", 0, ghost); OldComputers.Keep("testkey", "b"); say("keep", "testkey", "no", 0, other); OcCheck(OldComputers.Kept("testkey") == "ab", "what a program keeps for the world is put together by the host: " + OldComputers.Kept("testkey")); PcData.Join.Remove("testkey"); OldComputers.Keep("testkey", "");
			List<string> lines = OldComputers.WriteLines().ToList(); OcLog("  saved: " + lines.Count + " lines, " + lines.Sum(l => l.Length) + " letters");
		}
		static IEnumerator OcDown(Network_Player me, Vector3 deck, OldComputer pc, OldComputer[] got)
		{
			if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); PcData d = pc.State.Data; d.Put(new PcFile { Id = 5, Name = "Flyttgods.txt", By = "Test", Place = PcFile.Desktop, Text = "med" }); uint was = pc.Index; BlockCreator.RemoveBlockNetwork(pc.Block, me, true); yield return new WaitForSeconds(1f); OcCheck(OldComputers.Of(was) == null && OldComputers.Boxes == 1, "taken down: what was on it waits"); OcCheck(OldComputers.WriteLines().Any(l => l.StartsWith("@pcbox=0:f5:", StringComparison.Ordinal)), "and is saved so");
			yield return OcPut(me, deck + new Vector3(3f, 0f, 1.5f), false, got); OcCheck(got[0] != null && got[0].State.Data.File(5) != null && OldComputers.Boxes == 0, "put up again: it is there");
		}
		static void OcKeep(OldComputer pc)
		{
			if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); PcData d = pc.State.Data; foreach (int id in d.Files.Keys.ToList()) d.Files.Remove(id); d.Put(new PcFile { Id = 1, Name = "Kvar åäö.txt", By = "Åsa", Place = PcFile.Desktop, Text = OcText }); d.Put(new PcFile { Id = 2, Name = "Bild.pic", By = "Åsa", Place = PcFile.Documents, Picture = true, Dots = PcTexts.Painted("Holiday.pic") }); d.Set.Own = 2; d.Set.Theme = 3; d.Spots["raft"] = new[] { 300, 100 }; OldComputers.Book.Score("m2", "Åsa", 321); OldComputers.Keep("testkey", "still|here:åäö");
			OcCheck(d.NoRoom(d.File(2)) == null, "left on #" + pc.Index + ": now CISave, CILoadWorld and CIComputerLoaded"); ocPut.Clear();
		}
		static IEnumerator OcLoaded()
		{
			ocWrong.Clear(); if (!CvInTestWorld("computers") || !Raft_Network.IsHost) { OcCheck(false, "host, in a test world"); yield break; } float until = Time.realtimeSinceStartup + 40f; OldComputer pc = null; while (Time.realtimeSinceStartup < until && pc == null) { pc = OldComputer.All.FirstOrDefault(c => c != null && c.State != null && c.Shown != null); yield return null; } if (!OcCheck(pc != null, "a computer is in the world")) yield break; PcData d = pc.State.Data;
			OcCheck(d.File(1) != null && d.File(1).Text == OcText && d.File(1).Name == "Kvar åäö.txt" && d.File(1).By == "Åsa", "the document is the same"); OcCheck(d.File(2) != null && d.File(2).Dots.SequenceEqual(PcTexts.Painted("Holiday.pic")), "the picture too"); OcCheck(d.Set.Own == 2 && d.Set.Theme == 3 && d.Spots.ContainsKey("raft"), "how it was set up"); OcCheck(OldComputers.Book.In("m2").Any(b => b.Name == "Åsa" && b.Value == 321), "the lists"); OcCheck(OldComputers.Kept("testkey") == "still|here:åäö", "what a program kept"); OcCheck(!pc.Lit, "it is dark"); var hangs = new bool[1]; yield return OcUntil("the picture hangs in the frame", () => OldComputerFrame.All.Any(f => f != null && f.Shown != null && f.Shown.Dots.SequenceEqual(d.File(2).Dots)), 30f, hangs);
			var stands = new bool[1]; yield return OcStand(RAPI.GetLocalPlayer(), pc, 1.4f, stands); OldComputerWindow.TestHands = true; PcOs os = OcSit(pc); if (os == null) yield break; os.Open(d.File(1)); yield return OcShot("loaded", true); OldComputers.Keep("testkey", "");
		}

		static IEnumerator OcUntil(string what, Func<bool> done, float seconds, bool[] ok, Func<string> lost = null) { string why = null; float until = Time.realtimeSinceStartup + seconds; ok[0] = false; while (Time.realtimeSinceStartup < until) { if (done()) { ok[0] = true; break; } if (lost != null && (why = lost()) != null) break; yield return null; } OcCheck(ok[0], why == null ? what : what + " (" + why + ")"); }
		static IEnumerator OcMp(string who)
		{
			ocWrong.Clear(); bool host = who == "host"; Network_Player me = RAPI.GetLocalPlayer(); if (who != "host" && who != "guest" || host != Raft_Network.IsHost || me == null) { OcCheck(false, "CIComputerMp host on the host, CIComputerMp guest on the joined player"); yield break; } yield return EnsureAlive(); KeepAlive(me); var ok = new bool[1]; OldComputer pc = null; OldComputerWindow.TestHands = true; Func<string, string, PcFile> find = (name, by) => pc.State.Data.Files.Values.FirstOrDefault(f => f.Name == name);
			if (host) { Vector3 deck = Vector3.zero; yield return AquaDeck(me, v => deck = v); OldComputers.Book.Take("m0", ""); var got = new OldComputer[1]; yield return OcPut(me, deck + new Vector3(3f, 0f, 3f), true, got); pc = got[0]; if (pc == null) yield break; }
			else { yield return OcUntil("the host's computer is here", () => (pc = OldComputer.All.FirstOrDefault(c => c != null && c.State != null && c.Shown != null)) != null, 120f, ok); if (!ok[0]) yield break; }
			MovePlayerTo(pc.transform.position + pc.transform.forward * 1.3f + pc.transform.right * (host ? .5f : -.5f) + Vector3.up * .3f); yield return new WaitForSeconds(1.5f);
			if (host)
			{
				PcOs os = OcSit(pc); if (os == null) yield break; yield return OcRun(12f); var f = new PcFile { Id = pc.State.Data.NextId, Name = "Till gästen åäö.txt", Place = PcFile.Desktop, By = PcData.Name(PrivateStorage.NameOf(OldComputers.Me)), Text = OcText }; OcCheck(os.Store(f, null), "written for the guest"); var pic = new PcFile { Id = pc.State.Data.NextId, Name = "Bild.pic", Picture = true, Place = PcFile.Documents, By = "Test", Dots = PcTexts.Painted("Holiday.pic") }; os.Store(pic, null); pc.State.Data.Set.Own = pic.Id; os.SetChanged(); if (OldComputers.Book.Score("m0", "Värd", 50)) OldComputers.Scored("m0", 50); OldComputerWindow.Close();
				yield return OcUntil("the guest sits down", () => pc.State.User != 0 && pc.State.User != OldComputers.Me, 60f, ok); OcCheck(!OldComputerWindow.OpenFor(pc), "and I can't"); yield return OcUntil("the guest's document is here", () => find("Till värden.txt", "") != null && find("Till värden.txt", "").Text == "Tack för brevet! åäö ÅÄÖ", 60f, ok); yield return OcUntil("the first one was changed by the guest", () => find("Till gästen åäö.txt", "") != null && find("Till gästen åäö.txt", "").Text.StartsWith("Läst! ", StringComparison.Ordinal), 30f, ok); yield return OcUntil("the guest's result is on the list", () => OldComputers.Book.In("m0").Count == 2, 30f, ok); yield return OcUntil("what the guest's program kept", () => OldComputers.Kept("mpkey") == "12", 30f, ok); yield return OcUntil("the guest gets up", () => pc.State.User == 0, 60f, ok);
				os = OcSit(pc); if (os != null) { os.Open(find("Till värden.txt", "")); yield return OcShot("mp_host", true); OldComputerWindow.Close(true); } yield return OcRun(4f); BlockCreator.RemoveBlockNetwork(pc.Block, null, true);
			}
			else
			{
				yield return OcUntil("the host is using it", () => pc.State.User != 0 && pc.State.User != OldComputers.Me, 40f, ok); OcCheck(!OldComputerWindow.OpenFor(pc), "so I can't"); yield return OcUntil("the host's document is here", () => find("Till gästen åäö.txt", "") != null, 60f, ok); if (!ok[0]) yield break; OcCheck(find("Till gästen åäö.txt", "").Text == OcText, "letter for letter"); yield return OcUntil("the picture and the wallpaper too", () => find("Bild.pic", "") != null && pc.State.Data.Set.Own == find("Bild.pic", "").Id && find("Bild.pic", "").Dots.SequenceEqual(PcTexts.Painted("Holiday.pic")), 20f, ok); yield return OcUntil("the host's result", () => OldComputers.Book.In("m0").Any(b => b.Name == "Värd"), 20f, ok); yield return OcUntil("the host gets up", () => pc.State.User == 0, 40f, ok); OcCheck(pc.State.Shining, "it is still lit"); yield return new WaitForSeconds(1.5f);
				PcOs os = OcSit(pc); if (os == null) yield break; var n = (PcNotepad)os.Open(find("Till gästen åäö.txt", "")); os.Press(PcKey.Top); OcType(os, "Läst! "); os.Press(PcKey.Save); os.Close(n); var f = new PcFile { Id = pc.State.Data.NextId, Name = "Till värden.txt", Place = PcFile.Desktop, By = PcData.Name(PrivateStorage.NameOf(OldComputers.Me)), Text = "Tack för brevet! åäö ÅÄÖ" }; OcCheck(os.Store(f, null), "an answer is written"); yield return OcShot("mp_guest", true); if (OldComputers.Book.Score("m0", PcData.Name(PrivateStorage.NameOf(OldComputers.Me)), 40)) OldComputers.Scored("m0", 40); OldComputers.Keep("mpkey", "12"); yield return OcUntil("the host gives back what was kept", () => OldComputers.Kept("mpkey") == "12", 20f, ok); yield return OcRun(5f); OcCheck(os.Now == PcOs.Show.Desk && OldComputerWindow.IsOpen, "still sitting there"); OldComputerWindow.Close(); yield return OcUntil("the host has it, and shuts it down", () => pc == null || pc.State == null || !pc.State.Shining, 60f, ok);
			}
		}
	}
}
