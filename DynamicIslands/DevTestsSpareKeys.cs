using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// xitem 12-03 (SpareKeys): a lock that wants a story item only another island gives. CISpareKeys: the lock chain a
	/// quest skip walks (from a file), the saved islands' locks of that kind (spare_keys.txt; Hadal Commons' wardencage,
	/// Hightide Harbor's storescage, Triangulation Rocks' surveykennel and Whiteout Reach's strongdoor among them), and in a
	/// world (host): a spare in the next chest, by the lock with no chest left, none for an item of the island's own, and a
	/// skipped "open" step handing over the item of the lock before its chest.
	/// </summary>
	public static partial class DevTests
	{
		const string SkIsland = "cisparekeys";
		const string SkCutter = "ci-sk-cutter", SkCard = "ci-sk-card", SkOwn = "ci-sk-own", SkBolt = "ci-sk-bolt";

		static void SkSet(string id, int count)
		{
			int have = StoryBook.Count(id);
			if (have > count) StoryBook.Take(id, have - count);
			else if (have < count) StoryBook.Give(id, count - have);
		}

		static Dictionary<string, string> SkDoor(string name, string id, string more = "")
		{
			Dictionary<string, string> p = KeycardDoor.WithCard(ObjectProps.Defaults("PlantationDoor"), StoryItems.Ref(id), false);
			p[BehaviourProps.Name] = name;
			if (more.Length > 0) p[BehaviourProps.EventKey("use")] = ObjectProps.Get(p, BehaviourProps.EventKey("use")) + "\n" + more;
			return p;
		}

		static Dictionary<string, string> SkChest(string title, string loot, string check = "", bool hidden = false, string name = "")
		{
			var p = new Dictionary<string, string> { { ObjectProps.LootItems, loot }, { ObjectProps.NoteTitle, title }, { ObjectProps.LootRefill, "0" } };
			if (check.Length > 0) p[BehaviourProps.CheckKey("open")] = check;
			if (hidden) p[BehaviourProps.Hidden] = "1";
			if (name.Length > 0) p[BehaviourProps.Name] = name;
			return p;
		}

		[ConsoleCommand(name: "CISpareKeys", docs: "Dev (the world part: in a world, as the host): xitem 12-03 - a lock wanting a story item only another island gives: the quest skip's lock chain from a file (signal lock, door that shows a hidden chest, done links left out); the saved islands' such locks (spare_keys.txt; the 4 known cages/doors found); in a world a spare in the next chest opened, by the lock with no chest left, none for the island's own item, and Skip on an 'open' step hands over the item of the lock before its chest. CISpareKeys [nolive]")]
		public static void SpareKeysCommand(string[] args) { StartTest(SpareKeysRoutine(!(args != null && args.Length > 0 && args[0] == "nolive"))); }

		static IEnumerator SpareKeysRoutine(bool live)
		{
			bool ok = true;

			// 1. The chain a skip walks, from a file: kennel chest <- signal <- kennel door (cutter); vault chest (hidden) <- shown by the strong door (card)
			var f0 = new IslandFile();
			f0.Objects.Add(new IslandObject { Name = "PlantationDoor", Props = SkDoor("kennel", SkCutter, "signal||kennel") });
			f0.Objects.Add(new IslandObject { Name = "Loot_Chest", Props = SkChest("Kennel chest", "Plank*2", "signal|kennel|") });
			f0.Objects.Add(new IslandObject { Name = "PlantationDoor", Props = SkDoor("strong", SkCard, "show|vault") });
			f0.Objects.Add(new IslandObject { Name = "Loot_Chest", Props = SkChest("Vault chest", "Plank*2", "", true, "vault") });
			f0.Objects.Add(new IslandObject { Name = "Loot_Chest", Props = SkChest("Bolt chest", "Plank*2", "has|" + StoryItems.Ref(SkBolt) + "|2") });
			Func<string, bool> noSignal = s => false, signals = s => true;
			Func<int, bool> shut = i => false, open = i => true;
			Func<Dictionary<string, int>, string> show = d => string.Join(", ", d.Select(kv => kv.Key + " x" + kv.Value).ToArray());
			Dictionary<string, int> n1 = SpareKeys.ChainNeeds(f0, "open", "Kennel chest", noSignal, shut, shut);
			Check(ref ok, n1.Count == 1 && n1.ContainsKey(SkCutter), "skip chain: the kennel chest waits on the kennel door's cutter (" + show(n1) + ")");
			Check(ref ok, SpareKeys.ChainNeeds(f0, "open", "Kennel chest", signals, shut, shut).Count == 0, "... nothing once its signal came");
			Dictionary<string, int> n2 = SpareKeys.ChainNeeds(f0, "open", "Vault chest", noSignal, shut, shut);
			Check(ref ok, n2.Count == 1 && n2.ContainsKey(SkCard), "skip chain: the hidden vault chest waits on the door that shows it (" + show(n2) + ")");
			Check(ref ok, SpareKeys.ChainNeeds(f0, "open", "Vault chest", noSignal, shut, open).Count == 0, "... nothing once it is shown");
			Dictionary<string, int> n3 = SpareKeys.ChainNeeds(f0, "open", "Bolt chest", noSignal, shut, shut);
			Check(ref ok, n3.Count == 1 && n3.ContainsKey(SkBolt) && n3[SkBolt] == 2, "skip chain: a chest's own lock, its count (" + show(n3) + ")");

			// 2. The saved islands' locks that want another island's story item
			var report = new StringBuilder();
			var known = new Dictionary<string, string> { { "Hadal Commons", "wardencage" }, { "Hightide Harbor", "storescage" }, { "Triangulation Rocks", "surveykennel" }, { "Whiteout Reach", "strongdoor" } };
			var foundKnown = new HashSet<string>();
			int locks = 0, atLock = 0, islands = 0;
			foreach (string name in SweepNames("*", 9999, 0))
			{
				PlanChecker.Facts fx = PlanChecker.Saved(name);
				IslandFile f;
				try { f = IslandFile.Load(IslandSpawner.PathFor(name)); } catch { continue; }
				if (fx == null || f == null) continue;
				islands++;
				int chests = f.Objects.Count(o => o.Props != null && ObjectProps.IsLoot(o.Name, o.Props) && !BehaviourProps.StartsHidden(o.Props) &&
					!ObjCheck.ParseLines(ObjectProps.Get(o.Props, BehaviourProps.CheckKey("open"))).Any(c => c.IsItem && StoryItems.IsStory(c.Target)));
				for (int i = 0; i < f.Objects.Count; i++)
				{
					IslandObject o = f.Objects[i];
					if (o.Props == null) continue;
					string obj = ObjectProps.Get(o.Props, BehaviourProps.Name);
					var wants = new List<string>();
					foreach (KeyValuePair<string, string> kv in o.Props.Where(kv => kv.Key.StartsWith(BehaviourProps.CheckPrefix)))
						foreach (ObjCheck c in ObjCheck.ParseLines(kv.Value).Where(c => c.IsItem && !c.Not && StoryItems.IsStory(c.Target)))
							if (!fx.GivesStory.Contains(StoryItems.IdOf(c.Target))) wants.Add(kv.Key.Substring(BehaviourProps.CheckPrefix.Length) + " " + StoryItems.IdOf(c.Target));
					string key = Survivors.IsCage(o.Name) ? StoryItems.IdOf(ObjectProps.Get(o.Props, Survivors.KeyProp)) : "";
					if (key.Length > 0 && !fx.GivesStory.Contains(key)) wants.Add("cage " + key);
					foreach (string w in wants)
					{
						locks++;
						if (chests == 0) atLock++;
						report.AppendLine("LOCK " + name + " #" + i + " " + (obj.Length > 0 ? obj : o.Name) + " " + w + ": " + (chests > 0 ? "spare in a chest (" + chests + " here)" : "spare by the lock"));
					}
					foreach (KeyValuePair<string, string> k in known)
						if (wants.Count > 0 && obj == k.Value && name.IndexOf(k.Key, StringComparison.OrdinalIgnoreCase) >= 0) foundKnown.Add(k.Key);
				}
			}
			SweepWrite("spare_keys.txt", report);
			Log("  " + locks + " locks on " + islands + " saved islands want another island's story item (" + atLock + " with no chest: by the lock) - spare_keys.txt");
			foreach (KeyValuePair<string, string> k in known)
			{
				bool saved = SweepNames(k.Key, 1, 0).Count > 0;
				if (saved) Check(ref ok, foundKnown.Contains(k.Key), k.Key + "'s " + k.Value + " is such a lock");
				else Log("  (" + k.Key + " not saved here: not checked)");
			}

			if (!live) { if (ok) Log("PASS: spare keys (files only)"); else Fail("spare keys (files only)"); yield break; }
			if (RAPI.GetLocalPlayer() == null || !CustomIslandSpawner.RaftPosition.HasValue || !Raft_Network.IsHost) { Fail("spare keys: the world part runs in a world, as the host (CISpareKeys nolive: files only)"); yield break; }
			yield return EnsureAlive();
			foreach (string id in new[] { SkCutter, SkCard, SkOwn, SkBolt }) SkSet(id, 0);
			yield return new WaitForSeconds(1f);

			// 3. In a world: door 0 (cutter) + chest 1; door 2 (card); door 3 (own item) + chest 4 that gives it; door 5 (bolt) -> signal -> chest 6 (quest step)
			IslandFile fl = RfIsland(SkIsland, 5151,
				RfAt(0f, 0f, new IslandObject { Name = "PlantationDoor", Props = SkDoor("skcutter", SkCutter), Scale = Vector3.one }),
				RfAt(4f, 0f, new IslandObject { Name = "Loot_Chest", Props = SkChest("SK crate", "Plank*2"), Scale = Vector3.one }),
				RfAt(8f, 0f, new IslandObject { Name = "PlantationDoor", Props = SkDoor("skcard", SkCard), Scale = Vector3.one }),
				RfAt(0f, 6f, new IslandObject { Name = "PlantationDoor", Props = SkDoor("skown", SkOwn), Scale = Vector3.one }),
				RfAt(4f, 6f, new IslandObject { Name = "Loot_Chest", Props = SkChest("SK own", StoryItems.Ref(SkOwn) + "*1", "signal|never|"), Scale = Vector3.one }),
				RfAt(8f, 6f, new IslandObject { Name = "PlantationDoor", Props = SkDoor("skbell", SkBolt, "signal||skbell"), Scale = Vector3.one }),
				RfAt(12f, 6f, new IslandObject { Name = "Loot_Chest", Props = SkChest("SK vault", "Plank*1", "signal|skbell|"), Scale = Vector3.one }));
			fl.Props[IslandQuest.KeyTitle] = "CI spare";
			fl.Props[IslandQuest.KeySteps] = "open|SK vault|1|Open the vault";
			IslandWorldState.Entry e = null;
			yield return RfSpawn(fl, SkIsland, x => e = x);
			if (e == null) yield break;
			Check(ref ok, SpareKeys.FromElsewhere(e, SkCutter) && !SpareKeys.FromElsewhere(e, SkOwn), "the cutter comes from elsewhere, the own item from this island's chest");
			PutPlayerNear(RfObj(e, 0).transform, 1.5f);

			// a spare in the next chest
			int inChest = SpareKeys.GivenInChest, atLockBefore = SpareKeys.GivenAtLock;
			Behaviours.Fire(e, 0, "use", true);
			yield return new WaitForSeconds(1f);
			Check(ref ok, RfShown(e, 0) && SpareKeys.Armed(e, SkCutter) && StoryBook.Count(SkCutter) == 0, "without the cutter the door stays shut and a spare waits in a chest ('" + SpareKeys.LastSaid + "')");
			LootCrate crate = RfObj(e, 1) != null ? RfObj(e, 1).GetComponentInChildren<LootCrate>(true) : null;
			if (crate != null) { PutPlayerNear(crate.transform, 1.5f); crate.Open(); }
			yield return new WaitForSeconds(1f);
			Check(ref ok, crate != null && StoryBook.Count(SkCutter) == 1 && SpareKeys.GivenInChest == inChest + 1 && !SpareKeys.Armed(e, SkCutter), "the chest held a spare cutter ('" + SpareKeys.LastSaid + "')");
			Behaviours.Fire(e, 0, "use", true);
			yield return new WaitForSeconds(1f);
			Check(ref ok, !RfShown(e, 0), "with it the door opens");

			// no chest left to open: by the lock
			Behaviours.Fire(e, 2, "use", true);
			yield return new WaitForSeconds(1f);
			Check(ref ok, StoryBook.Count(SkCard) == 1 && SpareKeys.GivenAtLock == atLockBefore + 1, "no chest left: a spare card lay by the lock ('" + SpareKeys.LastSaid + "')");
			Behaviours.Fire(e, 2, "use", true);
			yield return new WaitForSeconds(1f);
			Check(ref ok, !RfShown(e, 2), "... and opens the door");

			// the island's own item: no spare
			Behaviours.Fire(e, 3, "use", true);
			yield return new WaitForSeconds(1f);
			Check(ref ok, RfShown(e, 3) && StoryBook.Count(SkOwn) == 0 && !SpareKeys.Armed(e, SkOwn), "an item this island gives itself: no spare");

			// quest skip: the "open SK vault" step hands over the bolt of the lock whose signal the vault waits for
			Check(ref ok, QuestTracker.QuestOf(e, 0).Exists && QuestTracker.StepOf(e, 0) == 0, "the island's quest is at its open step");
			Check(ref ok, QuestSkip.Skip(e, 0), "the open step skipped");
			yield return new WaitForSeconds(1f);
			Check(ref ok, StoryBook.Count(SkBolt) >= 1, "the skip handed over the bolt the lock before the vault wants (" + StoryBook.Count(SkBolt) + ")");
			PutPlayerNear(RfObj(e, 5).transform, 1.5f);
			Behaviours.Fire(e, 5, "use", true);
			yield return new WaitForSeconds(1f);
			Check(ref ok, !RfShown(e, 5) && Behaviours.HasSignal(e, "skbell"), "with it the player opens that lock (its signal sent)");

			foreach (string id in new[] { SkCutter, SkCard, SkOwn, SkBolt }) SkSet(id, 0);
			IslandWorldState.Remove(SkIsland);
			if (ok) Log("PASS: spare keys"); else Fail("spare keys");
		}

		const string SkMpIsland = "cisparemp";

		[ConsoleCommand(name: "CISpareKeysMp", docs: "Dev, in game: SpareKeys two-player steps (driven by _ProjectDocs/tools/mpspare.ps1): island (host: makes cisparemp, as CISpareKeys' world part) | miss (this player: a lock miss arms a spare, the next chest gives it, the door opens; no chest left: a spare by the lock; none for the island's own item) | check (this machine: the crew's spares and the open doors) | noskip (a client: Skip is the host's) | skip (host: skips the open step, the bolt handed over) | skipuse (this player opens the bolt lock with it, its signal sent) | clean (host)")]
		public static void SpareKeysMpCommand(string[] args) { StartTest(SpareKeysMpRoutine(args != null && args.Length > 0 ? args[0] : "")); }

		/// <summary>Waits up to a few seconds for a condition (a client hears the host's answer late).</summary>
		static IEnumerator SkWait(Func<bool> done, float seconds = 8f)
		{
			float t0 = Time.realtimeSinceStartup;
			while (!done() && Time.realtimeSinceStartup - t0 < seconds) yield return new WaitForSeconds(0.5f);
		}

		static IEnumerator SpareKeysMpRoutine(string step)
		{
			Network_Player player = RAPI.GetLocalPlayer();
			if (player == null) { Fail("run in a world"); yield break; }
			bool ok = true;
			string who = Raft_Network.IsHost ? "host" : "player";
			if (step == "island")
			{
				if (!Raft_Network.IsHost) { Fail("island: the host makes it"); yield break; }
				yield return EnsureAlive();
				foreach (string id in new[] { SkCutter, SkCard, SkOwn, SkBolt }) SkSet(id, 0);
				int old = IslandWorldState.Remove(SkMpIsland);
				if (old > 0) { Log("Removed " + old + " earlier '" + SkMpIsland + "'"); yield return new WaitForSeconds(2f); }
				IslandFile fl = RfIsland(SkMpIsland, 5252,
					RfAt(0f, 0f, new IslandObject { Name = "PlantationDoor", Props = SkDoor("skcutter", SkCutter), Scale = Vector3.one }),
					RfAt(4f, 0f, new IslandObject { Name = "Loot_Chest", Props = SkChest("SK crate", "Plank*2"), Scale = Vector3.one }),
					RfAt(8f, 0f, new IslandObject { Name = "PlantationDoor", Props = SkDoor("skcard", SkCard), Scale = Vector3.one }),
					RfAt(0f, 6f, new IslandObject { Name = "PlantationDoor", Props = SkDoor("skown", SkOwn), Scale = Vector3.one }),
					RfAt(4f, 6f, new IslandObject { Name = "Loot_Chest", Props = SkChest("SK own", StoryItems.Ref(SkOwn) + "*1", "signal|never|"), Scale = Vector3.one }),
					RfAt(8f, 6f, new IslandObject { Name = "PlantationDoor", Props = SkDoor("skbell", SkBolt, "signal||skbell"), Scale = Vector3.one }),
					RfAt(12f, 6f, new IslandObject { Name = "Loot_Chest", Props = SkChest("SK vault", "Plank*1", "signal|skbell|"), Scale = Vector3.one }));
				fl.Props[IslandQuest.KeyTitle] = "CI spare mp";
				fl.Props[IslandQuest.KeySteps] = "open|SK vault|1|Open the vault";
				IslandWorldState.Entry made = null;
				yield return RfSpawn(fl, SkMpIsland, x => made = x);
				if (made == null) yield break;
				Log("PASS: mp island");
				yield break;
			}
			IslandWorldState.Entry e = LoadedIsland(new[] { SkMpIsland });
			if (e == null) yield break;
			switch (step)
			{
				case "miss":
					{
						yield return EnsureAlive();
						Check(ref ok, SpareKeys.FromElsewhere(e, SkCutter) && !SpareKeys.FromElsewhere(e, SkOwn), "the cutter comes from elsewhere, the own item from this island's chest");
						PutPlayerNear(RfObj(e, 0).transform, 1.5f);
						yield return new WaitForSeconds(1f);
						int inChest = SpareKeys.GivenInChest, atLock = SpareKeys.GivenAtLock;
						Behaviours.Fire(e, 0, "use", true);
						yield return new WaitForSeconds(1.5f);
						Check(ref ok, RfShown(e, 0) && SpareKeys.Armed(e, SkCutter) && StoryBook.Count(SkCutter) == 0, "without the cutter the door stays shut and a spare waits in a chest ('" + SpareKeys.LastSaid + "')");
						LootCrate crate = RfObj(e, 1) != null ? RfObj(e, 1).GetComponentInChildren<LootCrate>(true) : null;
						if (crate != null) { PutPlayerNear(crate.transform, 1.5f); yield return new WaitForSeconds(0.5f); crate.Open(); }
						yield return SkWait(() => StoryBook.Count(SkCutter) == 1);
						Check(ref ok, crate != null && StoryBook.Count(SkCutter) == 1 && SpareKeys.GivenInChest == inChest + 1 && !SpareKeys.Armed(e, SkCutter), "the chest held a spare cutter ('" + SpareKeys.LastSaid + "', crew has " + StoryBook.Count(SkCutter) + ")");
						PutPlayerNear(RfObj(e, 0).transform, 1.5f);
						Behaviours.Fire(e, 0, "use", true);
						yield return SkWait(() => !RfShown(e, 0));
						Check(ref ok, !RfShown(e, 0), "with it the door opens");
						PutPlayerNear(RfObj(e, 2).transform, 1.5f);
						Behaviours.Fire(e, 2, "use", true);
						yield return SkWait(() => StoryBook.Count(SkCard) == 1, 4f);
						Check(ref ok, StoryBook.Count(SkCard) == 1 && SpareKeys.GivenAtLock == atLock + 1, "no chest left: a spare card lay by the lock ('" + SpareKeys.LastSaid + "')");
						yield return new WaitForSeconds(1f);
						Behaviours.Fire(e, 2, "use", true);
						yield return SkWait(() => !RfShown(e, 2));
						Check(ref ok, !RfShown(e, 2), "... and opens the door");
						PutPlayerNear(RfObj(e, 3).transform, 1.5f);
						Behaviours.Fire(e, 3, "use", true);
						yield return new WaitForSeconds(1.5f);
						Check(ref ok, RfShown(e, 3) && StoryBook.Count(SkOwn) == 0 && !SpareKeys.Armed(e, SkOwn), "an item this island gives itself: no spare");
						break;
					}
				case "check":
					{
						Func<bool> synced = () => StoryBook.Count(SkCutter) == 1 && StoryBook.Count(SkCard) == 1 && StoryBook.Count(SkOwn) == 0 && !RfShown(e, 0) && !RfShown(e, 2) && RfShown(e, 3);
						yield return SkWait(synced);
						Check(ref ok, StoryBook.Count(SkCutter) == 1 && StoryBook.Count(SkCard) == 1 && StoryBook.Count(SkOwn) == 0, "the crew has the spare cutter and card once, no own item (" + StoryBook.Count(SkCutter) + ", " + StoryBook.Count(SkCard) + ", " + StoryBook.Count(SkOwn) + ")");
						Check(ref ok, !RfShown(e, 0) && !RfShown(e, 2) && RfShown(e, 3), "this machine shows the cutter and card doors open, the own-item door shut");
						break;
					}
				case "noskip":
					{
						if (Raft_Network.IsHost) { Fail("noskip: a client"); yield break; }
						int bolts = StoryBook.Count(SkBolt);
						Check(ref ok, !QuestSkip.Skip(e, 0), "a client can't skip (the host's)");
						yield return new WaitForSeconds(1.5f);
						Check(ref ok, StoryBook.Count(SkBolt) == bolts, "and nothing was handed over (" + StoryBook.Count(SkBolt) + ")");
						break;
					}
				case "skip":
					{
						if (!Raft_Network.IsHost) { Fail("skip: the host"); yield break; }
						Check(ref ok, QuestTracker.QuestOf(e, 0).Exists && QuestTracker.StepOf(e, 0) == 0, "the island's quest is at its open step");
						Check(ref ok, QuestSkip.Skip(e, 0), "the open step skipped");
						yield return new WaitForSeconds(1f);
						Check(ref ok, StoryBook.Count(SkBolt) >= 1, "the skip handed over the bolt the lock before the vault wants (" + StoryBook.Count(SkBolt) + ")");
						break;
					}
				case "skipuse":
					{
						yield return EnsureAlive();
						yield return SkWait(() => StoryBook.Count(SkBolt) >= 1);
						Check(ref ok, StoryBook.Count(SkBolt) >= 1, "this machine has the crew's bolt from the host's skip (" + StoryBook.Count(SkBolt) + ")");
						PutPlayerNear(RfObj(e, 5).transform, 1.5f);
						yield return new WaitForSeconds(1f);
						Behaviours.Fire(e, 5, "use", true);
						yield return SkWait(() => !RfShown(e, 5) && Behaviours.HasSignal(e, "skbell"));
						Check(ref ok, !RfShown(e, 5) && Behaviours.HasSignal(e, "skbell"), "with it this player opens that lock (its signal sent)");
						break;
					}
				case "signal":
					{
						yield return SkWait(() => !RfShown(e, 5) && Behaviours.HasSignal(e, "skbell"));
						Check(ref ok, !RfShown(e, 5) && Behaviours.HasSignal(e, "skbell"), "this machine shows the bolt lock open and its signal");
						break;
					}
				case "clean":
					foreach (string id in new[] { SkCutter, SkCard, SkOwn, SkBolt }) SkSet(id, 0);
					IslandWorldState.Remove(SkMpIsland);
					Log("PASS: mp clean");
					yield break;
				default:
					Fail("CISpareKeysMp island|miss|check|noskip|skip|skipuse|signal|clean");
					yield break;
			}
			if (ok) Log("PASS: spare mp " + step + " (" + who + ")"); else Fail("spare mp " + step + " (" + who + ")");
		}
	}
}
