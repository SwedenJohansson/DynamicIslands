using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// xitem 12-03: a lock that wants a story item only another island gives (Hadal Commons' warden cage and Hightide
	/// Harbor's stores cage want the bolt cutters of Brinelab / Saltmarsh Ferry, Triangulation Rocks' kennel those of
	/// Reefmachine Atoll, Whiteout Reach's strong door Frontier Beacon's keycard; CIQuestNeeds' "MISSING lock lines") - a
	/// crew that never went there, or used the item up, stood at it for good. Raft's way out, for a crew without one:
	/// - the item taken out of the journal (T8) and still in this player's inventory goes back in; one in a storage on the
	///   raft: the player is told where it is;
	/// - otherwise a spare turns up in the next chest the player opens on this island ("Tucked in the crate: a spare Bolt
	///   Cutter"); with no chest left to open it lies by the lock at once.
	/// A crew that has the item never gets a spare, and one item of this island's own (a chest, a give, a quest reward
	/// here) is never spared: the island's file says what it gives (PlanChecker.Saved). The quest skip (QuestSkip.Skip)
	/// hands over the story items the step's target waits on: its own lock, the lock that sends a signal it checks, the
	/// door that shows it, a survivor cage's key (ForSkip, three links deep).
	/// </summary>
	public static class SpareKeys
	{
		/// <summary>Spares waiting in this island's chests: island -> story id -> how many the lock wants. This session only.</summary>
		static readonly Dictionary<string, Dictionary<string, int>> armed = new Dictionary<string, Dictionary<string, int>>();

		/// <summary>Tests: the last thing said, how many spares were given (in a chest, by the lock).</summary>
		internal static string LastSaid = "";
		internal static int GivenInChest, GivenAtLock;

		static string IslandKey(IslandWorldState.Entry e) { return e.Id + "|" + e.HostName; }

		internal static void ForgetWorld() { armed.Clear(); }

		/// <summary>Tests: whether a spare of the story item waits in a chest of the island.</summary>
		internal static bool Armed(IslandWorldState.Entry e, string id)
		{
			Dictionary<string, int> m;
			return e != null && armed.TryGetValue(IslandKey(e), out m) && m.ContainsKey(StoryItems.IdOf(id));
		}

		/// <summary>Whether the story item comes only from another island: the island's file gives none of it (no file: false).</summary>
		public static bool FromElsewhere(IslandWorldState.Entry e, string id)
		{
			if (e == null) return false;
			PlanChecker.Facts f = PlanChecker.Saved(e.Name) ?? (e.HostName != e.Name ? PlanChecker.Saved(e.HostName) : null);
			return f != null && !f.GivesStory.Contains(StoryItems.IdOf(id));
		}

		/// <summary>This machine's player was refused an event (Behaviours.Otherwise): a story item from another island the crew
		/// lacks, while every other check of the event passes (or, with "any", every line wants an item) - help as above.</summary>
		internal static void Missed(IslandWorldState.Entry e, int index, string ev)
		{
			if (e == null || string.IsNullOrEmpty(ev) || ev.EndsWith("!")) return;
			try
			{
				List<ObjCheck> checks = Behaviours.ChecksOf(e, index, ev);
				List<ObjCheck> items = checks.Where(c => c.IsItem && !c.Not && StoryItems.IsStory(c.Target)).ToList();
				if (items.Count == 0) return;
				bool any = Behaviours.AnyOf(e, index, ev);
				if (any && (items.Count < checks.Count || items.Any(c => !FromElsewhere(e, StoryItems.IdOf(c.Target))))) return; // (another way in)
				if (!any && checks.Except(items).Any(c => !Behaviours.CheckNow(e, index, c))) return; // (shut for another reason first)
				foreach (ObjCheck c in items.Where(c => !Behaviours.CheckNow(e, index, c)))
				{
					string id = StoryItems.IdOf(c.Target);
					if (!FromElsewhere(e, id)) continue;
					int have = StoryBook.Count(id) + (c.Kind == "has" ? Survivors.KeysSpent(e, id) : 0);
					Help(e, index, id, c.Count, Math.Max(1, c.Count - have));
					if (any) return; // (one is enough)
				}
			}
			catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Spare keys: " + x.Message); }
		}

		/// <summary>A survivor cage whose key the crew lacks (Survivors.Use).</summary>
		internal static void CageMissed(IslandWorldState.Entry e, int index, string key)
		{
			try
			{
				string id = StoryItems.IdOf(key);
				if (e == null || id.Length == 0 || StoryBook.Count(id) > 0 || !FromElsewhere(e, id)) return;
				Help(e, index, id, 1, 1);
			}
			catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Spare keys: " + x.Message); }
		}

		static void Say(string text) { LastSaid = text; IslandInfo.ShowMessage(text); }

		static void Help(IslandWorldState.Entry e, int lockIndex, string id, int need, int missing)
		{
			string label = StoryItems.Label(StoryItems.Ref(id));
			// The crew took it out of the journal (T8): in this player's inventory it goes back in; in a raft storage, said where
			StoryItemDef d = StoryBook.DefOf(id) ?? StoryItems.Find(id);
			string raft = d != null ? (d.RaftItem ?? "").Trim() : "";
			if (raft.Length > 0)
			{
				Network_Player p = RAPI.GetLocalPlayer();
				PlayerInventory inv = p != null ? p.Inventory : null;
				int carried = inv != null ? inv.GetItemCount(raft) : 0;
				if (carried > 0)
				{
					int n = Math.Min(carried, missing);
					inv.RemoveItem(raft, n);
					StoryBook.Give(id, n, e);
					Say("Your " + ContentCatalog.ItemLabel(raft) + " goes back into the journal as " + label + " - try again");
					return;
				}
				if (InStorage(raft)) { Say("There is " + label + " in a storage on your raft: carry it here (as " + ContentCatalog.ItemLabel(raft) + ")"); return; }
			}
			string k = IslandKey(e);
			Dictionary<string, int> m;
			if (!armed.TryGetValue(k, out m)) armed[k] = m = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			bool told = m.ContainsKey(id);
			m[id] = Math.Max(need, told ? m[id] : 0);
			if (HasChest(e, lockIndex))
			{
				if (!told) Say("Your crew has no " + label + " - it came from another island. A spare may turn up in a chest here");
				return;
			}
			// (no chest left to open: it lies by the lock)
			m.Remove(id);
			StoryBook.Give(id, missing, e);
			GivenAtLock++;
			Say("A spare " + label + " lay by the lock");
		}

		/// <summary>Whether a storage on the raft (or anywhere built) holds the Raft item.</summary>
		static bool InStorage(string raft)
		{
			try
			{
				foreach (Storage_Small s in UnityEngine.Object.FindObjectsOfType<Storage_Small>())
				{
					Inventory inv = Traverse.Create(s).Field("inventoryReference").GetValue<Inventory>();
					if (inv != null && inv.GetItemCount(raft) > 0) return true;
				}
			}
			catch { }
			return false;
		}

		/// <summary>Whether the island still has a chest this player could open (shown, not looted, with loot, its checks pass) - not the lock itself.</summary>
		internal static bool HasChest(IslandWorldState.Entry e, int lockIndex)
		{
			if (e == null || e.Root == null) return false;
			foreach (LootCrate c in e.Root.GetComponentsInChildren<LootCrate>(false))
			{
				if (c.Looted || c.Items.Count == 0) continue;
				IslandObjectRef r = c.GetComponentInParent<IslandObjectRef>();
				if (r != null && (r.Index == lockIndex || !Behaviours.WouldAllow(e, r.Index, "open"))) continue;
				return true;
			}
			return false;
		}

		/// <summary>This machine's player opened a chest of the island (LootCrate.Open): the spares waiting there, for what the crew still lacks.</summary>
		internal static void ChestOpened(IslandWorldState.Entry e, string chest)
		{
			Dictionary<string, int> m;
			if (e == null || !armed.TryGetValue(IslandKey(e), out m) || m.Count == 0) return;
			try
			{
				foreach (KeyValuePair<string, int> kv in m.ToList())
				{
					m.Remove(kv.Key);
					int missing = kv.Value - StoryBook.Count(kv.Key) - Survivors.KeysSpent(e, kv.Key);
					if (missing <= 0) continue;
					StoryBook.Give(kv.Key, missing, e);
					GivenInChest++;
					Say("Tucked in the " + (string.IsNullOrEmpty(chest) ? "chest" : chest) + ": a spare " + StoryItems.Label(StoryItems.Ref(kv.Key)));
				}
			}
			catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Spare keys: " + x.Message); }
		}

		#region Quest skip

		/// <summary>Host, a quest step skipped (QuestSkip.Skip): the story items its target waits on handed to the crew (what
		/// it lacks of them), so the step's replay opens it and the player can open the locks on the way. Returns what was given (for the log).</summary>
		internal static string ForSkip(IslandWorldState.Entry e, IslandQuest.Step s)
		{
			string ev = QuestSkip.EventOf(s), target = (s.Target ?? "").Trim();
			if (e == null || ev == null || target.Length == 0) return "";
			try
			{
				IslandFile f = IslandFile.Load(IslandSpawner.PathFor(e.Name));
				if (f == null) return "";
				Dictionary<string, int> need = ChainNeeds(f, ev, target, sig => Behaviours.HasSignal(e, sig),
					i => ContentState.IsUsed(e, Survivors.KeyBase + (i & 0xFFFF)), i => Shown(e, i));
				var given = new List<string>();
				foreach (KeyValuePair<string, int> kv in need)
				{
					int missing = kv.Value - StoryBook.Count(kv.Key);
					if (missing <= 0) continue;
					StoryBook.Give(kv.Key, missing, e);
					given.Add(kv.Key + " x" + missing);
				}
				return given.Count > 0 ? "handed over " + string.Join(", ", given.ToArray()) : "";
			}
			catch (Exception x) { Debug.LogWarning("[CUSTOM ISLANDS] Quest step skip: the locks on the way: " + x.Message); return ""; }
		}

		/// <summary>Whether object i of a built island is shown now (not built: unknown, false).</summary>
		static bool Shown(IslandWorldState.Entry e, int i)
		{
			if (e.Root == null) return false;
			IslandObjectRef r = Behaviours.RefsOf(e).FirstOrDefault(x => x.Index == i);
			return r != null && r.gameObject.activeInHierarchy;
		}

		/// <summary>
		/// The story items (id -> count) a step's target waits on, from the island's file: the target's own item checks for the
		/// step's event, then - up to three links - the objects whose events send a signal it checks (and not sent yet), the
		/// objects that show it (hidden at first, not shown yet), and a survivor cage's key (not opened yet). With "any", the
		/// first item line (none when a line needs no item). The tests call it without a world.
		/// </summary>
		public static Dictionary<string, int> ChainNeeds(IslandFile f, string ev, string target, Func<string, bool> hasSignal, Func<int, bool> cageOpen, Func<int, bool> shown)
		{
			var need = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			var seen = new HashSet<string>();
			for (int i = 0; i < f.Objects.Count; i++)
				if (QuestSkip.NameFor(f.Objects[i], ev, target) != null) Walk(f, i, ev, 0, need, seen, hasSignal, cageOpen, shown);
			return need;
		}

		const int Depth = 3;

		static void Walk(IslandFile f, int i, string ev, int depth, Dictionary<string, int> need, HashSet<string> seen, Func<string, bool> hasSignal, Func<int, bool> cageOpen, Func<int, bool> shown)
		{
			if (depth > Depth || !seen.Add(i + ":" + ev)) return;
			IslandObject o = f.Objects[i];
			Dictionary<string, string> p = o.Props ?? new Dictionary<string, string>();
			if (Survivors.IsCage(o.Name) && !cageOpen(i))
			{
				string key = StoryItems.IdOf(ObjectProps.Get(p, Survivors.KeyProp));
				if (key.Length > 0) Need(need, key, 1);
			}
			string text = ObjectProps.Get(p, BehaviourProps.CheckKey(ev));
			List<ObjCheck> checks = ObjCheck.ParseLines(text).Where(c => !c.Not).ToList();
			bool any = ObjCheck.IsAny(text);
			List<ObjCheck> items = checks.Where(c => c.IsItem && StoryItems.IsStory(c.Target)).ToList();
			if (!any) foreach (ObjCheck c in items) Need(need, StoryItems.IdOf(c.Target), c.Count);
			else if (items.Count > 0 && items.Count == ObjCheck.ParseLines(text).Count) Need(need, StoryItems.IdOf(items[0].Target), items[0].Count);
			foreach (ObjCheck c in checks.Where(c => c.Kind == "signal" && c.Target.Length > 0 && !hasSignal(c.Target)))
				foreach (KeyValuePair<int, string> src in Senders(f, a => a.Verb == "signal" && string.Equals(a.Arg.Trim(), c.Target, StringComparison.OrdinalIgnoreCase)))
					Walk(f, src.Key, src.Value, depth + 1, need, seen, hasSignal, cageOpen, shown);
			string name = ObjectProps.Get(p, BehaviourProps.Name).Trim();
			if (name.Length > 0 && BehaviourProps.StartsHidden(p) && !shown(i))
				foreach (KeyValuePair<int, string> src in Senders(f, a => a.Verb == "show" && string.Equals(a.Target, name, StringComparison.OrdinalIgnoreCase)))
					Walk(f, src.Key, src.Value, depth + 1, need, seen, hasSignal, cageOpen, shown);
		}

		static void Need(Dictionary<string, int> need, string id, int count)
		{
			int had;
			need[id] = need.TryGetValue(id, out had) ? Math.Max(had, count) : count;
		}

		/// <summary>The objects (index, event) with an event whose actions include one that matches.</summary>
		static IEnumerable<KeyValuePair<int, string>> Senders(IslandFile f, Func<ObjAction, bool> match)
		{
			for (int j = 0; j < f.Objects.Count; j++)
			{
				Dictionary<string, string> q = f.Objects[j].Props;
				if (q == null) continue;
				foreach (KeyValuePair<string, string> kv in q.ToList())
					if (kv.Key.StartsWith(BehaviourProps.EventPrefix) && ObjAction.ParseLines(kv.Value).Any(match))
						yield return new KeyValuePair<int, string>(j, kv.Key.Substring(BehaviourProps.EventPrefix.Length));
			}
		}

		#endregion
	}
}
