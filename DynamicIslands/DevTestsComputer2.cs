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
	/// <summary>More tests of the old computer (helpers and commands in DevTestsComputer.cs): its other games, post, radio, what goes to another computer, the pixel frame; and CIComputerDuel, two players at two computers.</summary>
	public static partial class DevTests
	{
		static readonly System.Random ocChance = new System.Random(5);
		/// <summary>Milliseconds a frame while this runs, and that it is little.</summary>
		[System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
		[System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
		static double ocCycles;
		/// <summary>Processor time this thread itself has had, ms: time in which the PC did something else isn't in it.</summary>
		static double OcOwn() { ulong c; return QueryThreadCycleTime(GetCurrentThread(), out c) ? c / ocCycles : 0; }
		static void OcClockwork()
		{
			if (ocCycles <= 0) for (int i = 0; i < 5; i++) { ulong a, b; var w = System.Diagnostics.Stopwatch.StartNew(); QueryThreadCycleTime(GetCurrentThread(), out a); while (w.Elapsed.TotalMilliseconds < 6) { } QueryThreadCycleTime(GetCurrentThread(), out b); ocCycles = Math.Max(ocCycles, (b - a) / w.Elapsed.TotalMilliseconds); }
			if (ocCycles <= 0) ocCycles = 1; OldComputerWindow.Cpu = OcOwn;
		}
		/// <summary>
		/// What the computer costs meanwhile, judged by its own processor time (stalls of a PC that is busy with other Rafts aren't in that): the middle value at most this many ms, 95% of the frames at most twice that,
		/// and no frame over 15 but one in which garbage was collected (all of Raft's; the computer itself makes 1 to 5 kB a frame). The mean is said, not judged.
		/// </summary>
		static IEnumerator OcCost(string what, float seconds, Action each = null, float most = 2f)
		{
			OcClockwork(); var l = new List<float>(); var own = new List<float>(); float worst = 0f, longest = 0f; string of = "", longOf = ""; int gcs = 0, slow = 0; yield return null; float until = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < until)
			{
				if (each != null) each(); int g = GC.CollectionCount(0); yield return null; bool gc = GC.CollectionCount(0) != g; if (gc) gcs++; float ms = OldComputerWindow.LastMs, mine = OldComputerWindow.LastOwn; l.Add(ms); own.Add(mine); if (mine > 15f && !gc) slow++;
				string parts = " (asked " + OldComputerWindow.PartAsked.ToString("F1") + ", drawn " + OldComputerWindow.PartDrawn.ToString("F1") + ", shown " + ms.ToString("F1") + (gc ? ", garbage collected" : "") + ")"; if (mine > worst) { worst = mine; of = parts; } if (ms > longest) { longest = ms; longOf = ", own " + mine.ToString("F1") + parts; }
			}
			if (l.Count < 5) { OcCheck(false, what + ": only " + l.Count + " frames"); yield break; } float mean = l.Sum() / l.Count; l.Sort(); own.Sort(); float mid = own[own.Count / 2], most95 = own[own.Count * 95 / 100];
			OcCheck(mid <= most && most95 <= most * 2f && slow == 0, what + ": own processor time, judged: middle " + mid.ToString("F2") + " ms, 95% under " + most95.ToString("F2") + ", worst " + worst.ToString("F1") + of + ", " + slow + " frames over 15; by the clock, not judged: middle " + l[l.Count / 2].ToString("F2") + ", 95% " + l[l.Count * 95 / 100].ToString("F2") + ", mean " + mean.ToString("F2") + ", worst " + longest.ToString("F1") + longOf + "; " + l.Count + " frames, garbage in " + gcs);
		}
		/// <summary>The first look at a program: opening it and its first picture, in own processor time.</summary>
		static IEnumerator OcFirst(PcOs os, string k, List<KeyValuePair<float, string>> all)
		{
			OcClockwork(); int g = GC.CollectionCount(0); double t = OcOwn(); PcWindow w = os.Open(k); float open = (float)(OcOwn() - t); yield return null; if (w == null || w.Closed) OcCheck(false, "opens " + k); bool gc = GC.CollectionCount(0) != g; all.Add(new KeyValuePair<float, string>(gc ? 0f : Mathf.Max(open, OldComputerWindow.LastOwn), k + " " + open.ToString("F1") + "+" + OldComputerWindow.LastOwn.ToString("F1") + (gc ? " (garbage collected)" : "")));
		}
		static string OcMe { get { return PcData.Name(PrivateStorage.NameOf(OldComputers.Me)); } }
		static void OcShoot(PcSea s, int cell) { OcIn(s.Os, s, 242 + cell % 10 * 18 + 9, 48 + cell / 10 * 18 + 9); }

		static IEnumerator OcArcadeTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; os.Open("games"); yield return OcShot("games", pics); os.Close(os.Front); os.OpenStart(); yield return OcShot("startmenu", pics); os.Escape();
			var c = (PcCargo)os.Open("cargo"); c.New(); int k = 0; yield return OcCost("Cargo", 6f, () => { if (++k % 8 != 0) return; int r = ocChance.Next(4); os.Press(r == 0 ? PcKey.Left : r == 1 ? PcKey.Right : r == 2 ? PcKey.Up : PcKey.Down); if (r == 3) os.Type(' '); }); OcCheck(c.Game.Hold.Any(h => h != 0), "crates lie in the hold"); yield return OcShot("cargo", pics); os.Close(c);
			var b = (PcReef)os.Open("reef"); b.New(); int left = b.Game.Left; yield return OcCost("Barnacles", 9f, () => { b.Game.Go(); PcReefGame.Ball ball = b.Game.Balls.OrderByDescending(z => z.Y).FirstOrDefault(); if (ball != null) b.Game.X = ball.X; }); OcCheck(b.Game.Left < left, "the ball scrapes the hull: " + b.Game.Left + " of " + left + " left"); yield return OcShot("reef", pics); os.Close(b);
			var h2 = (PcHill)os.Open("hill"); h2.New(); k = 0; yield return OcCost("Steep Hill", 6f, () => { if (++k % 40 == 0) os.Press(k % 80 == 0 ? PcKey.Left : PcKey.Right); }); OcCheck(h2.Game.Metres > 10, "down the hill: " + h2.Game.Metres + " m"); yield return OcShot("hill", pics); os.Close(h2);
			var t = (PcTwins)os.Open("twin"); t.Alone(); yield return OcCost("Twin snakes against the eel", 8f, () => t.Game.Think(0, 1f)); OcCheck(t.Game.Now != PcTwinGame.Phase.Ready || t.Game.Body[0].Count > 3, "the match goes on"); yield return OcShot("twin", pics); os.Close(t);
		}
		static IEnumerator OcSeaTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; var s = (PcSea)os.Open("sea"); s.Alone(); yield return OcShot("sea_lay", pics); OcIn(os, s, 120, 258); OcIn(os, s, 200, 258); OcCheck(s.Game.Both, "Any way, Ready: the fleet lies"); float until = Time.realtimeSinceStartup + 150f; bool shot = false;
			while (s.Game.Winner < 0 && Time.realtimeSinceStartup < until) { if (s.Game.Turn == 0) OcShoot(s, s.Game.Aim(0, ocChance)); if (!shot && s.Game.Shot[0].Count(x => x) > 25) { shot = true; yield return OcShot("sea", pics); } yield return null; } OcCheck(s.Game.Winner >= 0, "played to its end against Admiral Crab, " + (s.Game.Winner == 0 ? "won" : "lost")); os.Close(s);
		}
		static IEnumerator OcPostTest(OldComputer pc, bool pics)
		{
			if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); var ok = new bool[1]; OcCheck(!pc.Letter, "no letter blinks before there is one"); var ghost = new Network_UserId(990011UL); OldComputers.OnMessage(new IslandNetMessage { Kind = IslandNetMessage.OldComputer, Name = "keep", Index = 0, Hash = PcMail.Key, Data = PcMail.New(OcMe, "Göran", "day 3", "Åt du upp sillen?\nHälsningar") }, ghost); OcCheck(PcMail.Unread(OldComputers.Kept(PcMail.Key), OcMe) == 1, "a letter from somebody else lies there");
			yield return OcUntil("it blinks on the screen", () => pc.Letter, 5f, ok); if (pics) { Transform t = pc.transform; yield return OcView(t, OcTo(.2f, .42f, .8f), .26f, "pc_blink", true, () => pc.Letter); } yield return OcUntil("on", () => pc.Letter, 3f, ok); yield return OcUntil("and off", () => !pc.Letter, 3f, ok);
			PcOs os = OcSit(pc); if (os == null) yield break; yield return OcRun(.7f); OcClick(os, 575, 467); yield return null; OcCheck(os.Windows.OfType<PcPost>().Any() && PcMail.Unread(OldComputers.Kept(PcMail.Key), OcMe) == 0, "the letter by the clock opens it"); yield return OcShot("post", pics);
			var l = new PcLetter("Göran"); os.Open(l); OcType(os, "Nej, det var måsen!\nåäö"); yield return OcShot("letter", pics); l.Go(); OcCheck(PcMail.All(OldComputers.Kept(PcMail.Key)).Any(x => x.To == "Göran" && x.Text == "Nej, det var måsen!\nåäö"), "an answer is posted"); OldComputerWindow.Close(); yield return OcRun(1.6f); OcCheck(!pc.Letter, "read: nothing blinks");
		}
		static IEnumerator OcRadioTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; var r = (PcRadio)os.Open("radio"); var ok = new bool[1]; IPcMore m = os.Near.More; if (!OcCheck(m != null, "the computer reaches the world")) yield break; for (int i = 0; i < PcSongs.All.Length; i++) { r.Go(i); yield return OcUntil(PcSongs.All[i].Name + " is played", () => OldComputerSound.TuneOn == i && m.Playing > .3f, 12f, ok); if (i == 0) { yield return OcRun(2f); yield return OcCost("the radio", 2f); yield return OcShot("radio", pics); } } OldComputerWindow.Close(); OcCheck(OldComputerSound.TuneOn < 0, "silence when the player gets up");
		}
		static IEnumerator OcTaleTest(OldComputer pc, bool pics)
		{
			PcOs os = OcSit(pc); if (os == null) yield break; var t = (PcTale)os.Open("tale"); foreach (string x in new[] { "go west", "take sock", "open chest" }) { OcType(os, x + "\n"); yield return null; } OcCheck(t.Game.Points > 0, "the story goes on: " + t.Game.Points + " points"); yield return OcShot("tale", pics); int had = t.Game.Moves; os.Close(t); t = (PcTale)os.Open("tale"); OcCheck(t.Game.Moves == had, "and is kept with the world"); os.Close(t);
		}

		static PcFile OcPicture(OldComputers.Machine m, string name, string of) { var f = new PcFile { Id = m.Data.NextId, Name = name, Picture = true, Place = PcFile.Documents, By = "Åsa", Dots = PcTexts.Painted(of) }; m.Data.Put(f); return f; }
		static IEnumerator OcFrame(Network_Player me, Vector3 at, OldComputerFrame[] got)
		{
			ExtraUpgrades.Upgrade u = OldComputer.Items[1]; got[0] = null; if (!OcCheck(u.Item != null && u.Item.UniqueIndex == OldComputerFrame.ItemIndex && u.Item.settings_Inventory.Sprite != null, "the frame, item " + OldComputerFrame.ItemIndex)) yield break; Block b = me.BlockCreator.CreateBlockCheat(u.Item, at, Vector3.zero, DPS.Default, 0); if (!OcCheck(b != null, "the frame is placed")) yield break; ocPut.Add(b); OldComputerFrame f = b.GetComponent<OldComputerFrame>(); float until = Time.realtimeSinceStartup + 30f; while (f != null && f.Body == null && Time.realtimeSinceStartup < until) yield return null; if (OcCheck(f != null && f.Body != null, "with its model")) got[0] = f;
		}
		static IEnumerator OcFrameTest(Network_Player me, Vector3 deck, OldComputer pc, bool pics)
		{
			if (OldComputerWindow.IsOpen) OldComputerWindow.Close(); OldComputers.Machine m = pc.State; foreach (int id in m.Data.Files.Keys.ToList()) m.Data.Files.Remove(id); PcFile a = OcPicture(m, "Ett.pic", "Holiday.pic"); var g = new OldComputerFrame[1]; yield return OcFrame(me, deck + new Vector3(4.5f, 0f, 3f), g); OldComputerFrame f = g[0]; if (f == null) yield break; var ok = new bool[1]; OcCheck(f.Shown == null, "empty first");
			Bounds b; if (UsBounds(f.gameObject, out b)) OcCheck(b.size.x < .7f && b.size.y > .3f && b.size.y < .5f && Mathf.Abs(b.min.y - f.transform.position.y) < .03f, "its size " + b.size.ToString("F2") + ", on its foot"); OcCheck(f.GetComponentsInChildren<RaycastInteractable>(true).Length > 0, "it can be used"); OldComputers.HangNext(f.Index); yield return OcUntil("a picture hangs in it", () => f.Shown != null && f.Shown.Name == "Ett.pic" && f.Shown.Dots.SequenceEqual(a.Dots), 3f, ok); yield return new WaitForSeconds(.3f); OcCheck(!OldComputers.AnyPicture(f.Index), "no other one to hang");
			var two = new PcFile { Id = m.Data.NextId, Name = "Två.pic", Picture = true, Place = PcFile.Documents, By = "Åsa", Dots = a.Dots.Select(x => (byte)(15 - x)).ToArray() }; m.Data.Put(two); OldComputers.HangNext(f.Index); yield return OcUntil("the next one", () => f.Shown != null && f.Shown.Name == "Två.pic", 3f, ok); OldComputers.HangNext(f.Index); yield return OcUntil("and round again", () => f.Shown != null && f.Shown.Name == "Ett.pic", 3f, ok); m.Data.Files.Remove(a.Id); m.Data.Files.Remove(two.Id); yield return new WaitForSeconds(1.2f); OcCheck(f.Shown != null, "it stays when it is thrown away on the disk");
			OcCheck(OldComputers.WriteLines().Any(l => l.StartsWith("@pcframe=" + f.Index + ":", StringComparison.Ordinal)), "saved with the world"); if (pics) { Transform t = f.transform; yield return OcView(t, OcTo(.3f, .4f, .8f), .19f, "pc_frame", true); yield return OcView(t, OcTo(.7f, .5f, -.6f), .19f, "pc_frame_back", false); MovePlayerTo(pc.transform.position + pc.transform.forward * 1.4f + Vector3.up * .3f); }
			uint was = f.Index; BlockCreator.RemoveBlockNetwork(ocPut.Last(), null, true); yield return new WaitForSeconds(1f); OcCheck(OldComputers.HungIn(was) == null, "taken down: nothing is kept of it");
			// a document goes to a second computer
			var second = new OldComputer[1]; yield return OcPut(me, deck + new Vector3(6f, 0f, 3f), false, second); if (second[0] == null) yield break; OldComputers.Machine n = second[0].State; a = OcPicture(m, "Tre.pic", "Holiday.pic"); PcOs os = OcSit(pc); if (os == null) yield break; List<PcItem> send = PcNear.Sends(os, null, a); OcCheck(send.Count == 2, "two ways to send a picture: " + string.Join(", ", send.Select(x => x.Text).ToArray())); if (send.Count == 2) send[1].Do();
			PcFile there = n.Data.Named(PcFile.Documents, "Tre.pic"); OcCheck(there != null && there.Dots.SequenceEqual(a.Dots) && n.Data.Set.Own == there.Id, "it is the wallpaper of the other one"); os.Close(os.Front); os.Open("near"); yield return OcShot("near", pics); OldComputerWindow.Close(); BlockCreator.RemoveBlockNetwork(second[0].Block, null, true); yield return new WaitForSeconds(.5f); OldComputers.DropBoxes();
		}

		[ConsoleCommand(name: "CIComputerDuel", docs: "Dev, two players in a world 'CI ...': 'CIComputerDuel host' on the host, 'CIComputerDuel guest' on the joined one within a minute, each at a computer of their own: a letter, twin snakes, a sea battle, a sent picture, a frame. Pictures shot_pc_duel_*")]
		public static void ComputerDuelCommand(string[] args) { StartTest(OcGuard(OcDuel(args != null && args.Length > 0 ? args[0].ToLowerInvariant() : ""), "duel")); }
		static IEnumerator OcDuel(string who)
		{
			// (a joined player's own world name isn't the host's 'CI ...': only the host is asked)
			ocWrong.Clear(); bool host = who == "host"; Network_Player me = RAPI.GetLocalPlayer(); if (who != "host" && who != "guest" || host != Raft_Network.IsHost || me == null || host && !CvInTestWorld("computers")) { OcCheck(false, "CIComputerDuel host on the host, CIComputerDuel guest on the joined player, in a test world"); yield break; } yield return EnsureAlive(); KeepAlive(me); var ok = new bool[1]; OldComputerWindow.TestHands = true; OldComputer pc = null, his = null; string at = host ? "host" : "guest";
			if (host)
			{
				foreach (Block old in BlockCreator.GetPlacedBlocks().Where(b => b != null && (b.buildableItem == OldComputer.Items[0].Item || b.buildableItem == OldComputer.Items[1].Item)).ToList()) BlockCreator.RemoveBlockNetwork(old, null, true); yield return new WaitForSeconds(2.5f); OldComputers.DropBoxes(); Vector3 deck = Vector3.zero; yield return AquaDeck(me, v => deck = v); var got = new OldComputer[1]; yield return OcPut(me, deck + new Vector3(3f, 0f, 3f), false, got); pc = got[0]; yield return OcPut(me, deck + new Vector3(5.5f, 0f, 3f), false, got); his = got[0]; if (pc == null || his == null) yield break;
			}
			else { yield return OcUntil("two computers are here", () => { List<OldComputer> all = OldComputer.All.Where(c => c != null && c.State != null && c.Shown != null).OrderBy(c => c.Index).ToList(); if (all.Count != 2) return false; his = all[0]; pc = all[1]; return true; }, 150f, ok); if (!ok[0]) yield break; }
			MovePlayerTo(pc.transform.position + pc.transform.forward * 1.3f + Vector3.up * .3f); yield return new WaitForSeconds(1.5f);
			// a letter for the guest blinks on a dark screen; read, the host hears of it
			if (host) { yield return OcUntil("the guest is on board", () => Players.All.Count(p => p != null) > 1, 60f, ok); yield return OcRun(8f); string to = PcData.Name(PrivateStorage.NameOf(Players.All.First(p => p != null && p.steamID.Id != OldComputers.Me).steamID.Id)); OldComputers.Keep(PcMail.Key, PcMail.New(to, OcMe, "day 1", "Kom och spela! åäö")); yield return OcUntil(to + " has read the letter", () => PcMail.Unread(OldComputers.Kept(PcMail.Key), to) == 0, 90f, ok); }
			else { yield return OcUntil("a letter blinks", () => pc.Letter, 90f, ok); PcOs o = OcSit(pc); if (o == null) yield break; yield return OcRun(.7f); OcClick(o, 575, 467); yield return OcUntil("read, and the host knows", () => PcMail.Unread(OldComputers.Kept(PcMail.Key), OcMe) == 0, 10f, ok); OcCheck(PcMail.All(OldComputers.Kept(PcMail.Key)).Any(l => l.Text == "Kom och spela! åäö"), "word for word"); yield return OcShot("duel_letter", true); }
			PcOs os = OcSit(pc); if (os == null) yield break; yield return OcUntil("the other computer is seen", () => os.Near.Friends.Count == 1, 40f, ok); if (!ok[0]) yield break;
			// twin snakes, asked for by the host
			PcTwins t; if (host) { yield return OcRun(3f); t = (PcTwins)os.Open("twin"); t.Ask(os.Near.Friends[0]); } else { yield return OcUntil("asked to play", () => os.Front is PcMessage, 40f, ok); if (!ok[0]) yield break; yield return OcShot("duel_asked", true); os.Press(PcKey.Enter); yield return null; t = os.Windows.OfType<PcTwins>().FirstOrDefault(); if (!OcCheck(t != null, "yes: the game opens")) yield break; }
			yield return OcUntil("both play, against " + t.Rival, () => t.Playing, 40f, ok); if (!ok[0]) yield break; float until = Time.realtimeSinceStartup + 150f; bool shot = false; int turn = 0; while (t.Game.Now != PcTwinGame.Phase.Over && t.Playing && Time.realtimeSinceStartup < until) { if (++turn % 45 == 0) os.Press(new[] { PcKey.Up, host ? PcKey.Right : PcKey.Left, PcKey.Down }[ocChance.Next(3)]); if (!shot && t.Game.Now == PcTwinGame.Phase.Go) { shot = true; yield return OcRun(1.2f); yield return OcShot("duel_twin_" + at, true); } yield return null; } OcCheck(t.Game.Now == PcTwinGame.Phase.Over, "a whole match: " + t.Game.Wins[0] + " to " + t.Game.Wins[1]); yield return OcRun(3f); os.Close(t);
			// the sea battle, kept with the world
			var s = (PcSea)os.Open("sea"); yield return OcRun(host ? 1f : 3f); OcIn(os, s, 120, 258); OcIn(os, s, 200, 258); yield return OcUntil("both fleets lie", () => s.Game.Both, 40f, ok); if (!ok[0]) yield break; int side = s.Game.SideOf(OcMe); OcCheck(side >= 0, "mine is side " + side + ": " + s.Game.Name[0] + " and " + s.Game.Name[1]); until = Time.realtimeSinceStartup + 240f; float next = 0f; shot = false;
			while (s.Game.Winner < 0 && Time.realtimeSinceStartup < until) { if (s.Game.Turn == side && Time.realtimeSinceStartup > next) { next = Time.realtimeSinceStartup + .4f; OcShoot(s, s.Game.Aim(side, ocChance)); } if (!shot && s.Game.Shot[0].Count(x => x) > 20) { shot = true; yield return OcShot("duel_sea_" + at, true); } yield return null; } OcCheck(s.Game.Winner >= 0, "fought to the end: " + (s.Game.Winner >= 0 ? s.Game.Name[s.Game.Winner] : "nobody") + " wins"); os.Close(s);
			// a picture from the guest on the host's wall and in a frame
			if (host)
			{
				yield return OcUntil("the guest's picture is my wallpaper", () => { PcFile w = pc.State.Data.File(pc.State.Data.Set.Own); return w != null && w.Name == "Åsas bild.pic" && w.Dots.SequenceEqual(PcTexts.Painted("Holiday.pic")); }, 60f, ok); yield return OcRun(1f); OcCheck(os.Front is PcMessage, "and I am told"); yield return OcShot("duel_wall", true); OldComputerWindow.Close(); var g = new OldComputerFrame[1]; yield return OcFrame(me, me.transform.localPosition + new Vector3(-1.5f, 0f, 0f), g); if (g[0] == null) yield break; yield return OcUntil("the guest hangs a picture", () => g[0].Shown != null, 60f, ok); yield return OcRun(6f); foreach (Block b in ocPut) if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); ocPut.Clear();
			}
			else
			{
				yield return OcRun(4f); var f = new PcFile { Id = pc.State.Data.NextId, Name = "Åsas bild.pic", Picture = true, Place = PcFile.Documents, By = OcMe, Dots = PcTexts.Painted("Holiday.pic") }; OcCheck(os.Store(f, null), "a picture on my disk"); List<PcItem> send = PcNear.Sends(os, null, f); if (OcCheck(send.Count == 2, "it can be sent")) send[1].Do(); yield return OcUntil("it is there", () => his.State.Data.Named(PcFile.Documents, "Åsas bild.pic") != null, 20f, ok); yield return OcUntil("the host got up: nobody next door", () => os.Near.Friends.Count == 0, 60f, ok); OldComputerWindow.Close();
				OldComputerFrame w = null; yield return OcUntil("a frame is put up", () => (w = OldComputerFrame.All.FirstOrDefault(x => x != null && x.Placed && x.Index != 0 && x.Body != null)) != null, 60f, ok); if (!ok[0]) yield break; OldComputers.HangNext(w.Index); yield return OcUntil("my picture hangs in it", () => w.Shown != null, 15f, ok); Transform at2 = w.transform; yield return CameraShot(at2.TransformPoint(OcV(at2, .3f, .45f, .9f)), at2.TransformPoint(OcV(at2, 0f, .19f, 0f)), "pc_duel_frame");
			}
		}
	}
}
