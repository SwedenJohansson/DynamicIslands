using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A blueprint left behind comes floating by (the user 2026-12-26: "the blueprints in our custom storylines can not be missed").
	/// Once the raft has been away for some minutes from an island the players came to, the blueprints of that island that nobody
	/// has learned and that lie neither in a player's bags nor in a storage are put, one at a time, into one of Raft's own drifting
	/// barrels: a blue one with a rolled drawing on it. One that isn't fished out is followed by another, until somebody has it.
	///   - Every custom island (its file names its blueprints), and Raft's own story islands in a world with a storyline.
	///     A blueprint never comes before its island was reached, so nothing is learned too early.
	///   - The host picks the barrel as Raft spawns it and tells everyone its network index; whoever takes it (by hand, hook or
	///     net) gets the blueprint besides the barrel's usual things, and tells the host.
	///   - The other players tell the host which blueprints they carry ("carry"). After a barrel was taken its blueprint isn't
	///     sent again for Held seconds, whatever becomes of it.
	///   - An island whose quest isn't done is still being played (a blueprint may be its reward): five times the wait.
	///   - Kept in the world file: only which of Raft's islands the raft was at ("@blueprintislands="); custom islands keep
	///     that themselves (WorldDirector.VisitKey).
	/// </summary>
	public static class BlueprintBarrels
	{
		/// <summary>Metres beyond an island's shore from which it is left; seconds away before its blueprints come; between two
		/// barrels; before a blueprint somebody fished out (but nobody learned) comes again.</summary>
		public const float Beyond = 350f, Wait = 480f, Again = 240f, Held = 1800f;
		/// <summary>Raft's own islands: metres from the middle at which the raft is at one.</summary>
		public const float RaftIslandNear = 420f;
		/// <summary>Tests: every wait this many seconds instead (0: as they are).</summary>
		internal static float Hurry;
		public static readonly Color Blue = new Color(0.55f, 0.9f, 1.75f);

		static readonly Regex Names = new Regex(@"Blueprint_[A-Za-z0-9_]+");
		/// <summary>Raft's islands the raft was at (raft_blueprints.txt's names).</summary>
		static readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		static readonly Dictionary<string, float> near = new Dictionary<string, float>(), taken = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
		/// <summary>Barrels with a blueprint in them: network index -> blueprint.</summary>
		static readonly Dictionary<uint, string> marked = new Dictionary<uint, string>();
		static readonly HashSet<uint> given = new HashSet<uint>();
		static readonly HashSet<int> dressed = new HashSet<int>();
		static readonly Dictionary<string, string[]> onIsland = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
		/// <summary>Host: the blueprints another player carries, by their Steam id.</summary>
		static readonly Dictionary<ulong, HashSet<string>> carried = new Dictionary<ulong, HashSet<string>>();
		/// <summary>Blueprints whose barrel was announced (the banner comes once for each; the next barrels just float by).</summary>
		static readonly HashSet<string> told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		static string carrySent = "";
		static bool readOne;
		static List<string> lost = new List<string>();
		/// <summary>Host: whether the raft left this island of ours long enough ago (ShopGoods).</summary>
		static readonly HashSet<int> behind = new HashSet<int>();
		internal static bool Behind(int island) { return behind.Contains(island); }
		static float nextTick, nextBarrel;

		static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [blueprint barrels] " + msg); }
		static float Or(float seconds) { return Hurry > 0f ? Hurry : seconds; }

		internal static void Reset()
		{
			seen.Clear(); near.Clear(); taken.Clear(); marked.Clear(); given.Clear(); dressed.Clear(); onIsland.Clear(); carried.Clear(); told.Clear(); behind.Clear(); carrySent = ""; lost = new List<string>(); nextTick = nextBarrel = 0f;
		}

		internal static bool ReadLine(string key, string value)
		{
			if (key != "blueprintislands") return false;
			foreach (string s in value.Split(',')) if (s.Trim().Length > 0) seen.Add(s.Trim());
			return true;
		}
		internal static IEnumerable<string> WriteLines() { if (seen.Count > 0) yield return "@blueprintislands=" + string.Join(",", seen.OrderBy(s => s, StringComparer.Ordinal).ToArray()); }
		internal static bool HasState { get { return seen.Count > 0; } }

		/// <summary>The blueprints an island's file names (in its chests, as rewards, asked for by its quest).</summary>
		internal static string[] Of(string island)
		{
			string[] list;
			if (onIsland.TryGetValue(island, out list)) return list;
			// (one file read a tick: a world loaded late in a storyline has thirty of them)
			if (readOne) return new string[0];
			readOne = true;
			PlanChecker.Facts f = PlanChecker.Saved(island);
			// (its file isn't here yet: looked at again next time)
			if (f == null) return new string[0];
			return onIsland[island] = Names.Matches(f.AllText).Cast<Match>().Select(m => m.Value).Distinct(StringComparer.OrdinalIgnoreCase).Where(b => BlueprintSteps.Exists(b) && BlueprintSteps.Teaches(b).Count > 0).ToArray();
		}

		/// <summary>Whether nobody can be said to have it: not learned, not carried by a player who is here, in no storage.</summary>
		internal static bool Nobody(string bp) { return Missing(bp); }
		static bool Missing(string bp)
		{
			if (BlueprintSteps.Has(bp)) return false;
			float at;
			if (taken.TryGetValue(bp, out at) && Time.time - at < Or(Held)) return false;
			foreach (KeyValuePair<ulong, HashSet<string>> c in carried)
				if (c.Value.Contains(bp) && Players.All.Any(p => p != null && p.steamID.Id == c.Key)) return false;
			foreach (Storage_Small s in StorageManager.allStorages)
			{
				Inventory inv = s != null ? s.GetInventoryReference() : null;
				if (inv != null && inv.GetItemCount(bp) > 0) return false;
			}
			return true;
		}

		/// <summary>Whether the raft has been away from this place long enough (and noted as there while it is near).</summary>
		static bool Left(string key, bool isNear, float waits = 1f)
		{
			float at;
			if (isNear || !near.TryGetValue(key, out at)) { near[key] = Time.time; return false; }
			return Time.time - at > Or(Wait) * waits;
		}

		/// <summary>A player who isn't the host: tells it which blueprints they carry, when that changed.</summary>
		static void TellCarried()
		{
			Network_Player me = RAPI.GetLocalPlayer();
			if (me == null || me.Inventory == null) return;
			string now = string.Join(",", me.Inventory.allSlots.Where(s => s != null && s.HasValidItemInstance()).Select(s => s.itemInstance.UniqueName).Where(n => n != null && n.StartsWith("Blueprint_", StringComparison.OrdinalIgnoreCase)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray());
			if (now == carrySent) return;
			carrySent = now;
			IslandNetwork.SendBlueprintBarrel(new IslandNetMessage { Name = "carry", Data = now }, null);
		}

		/// <summary>Host, every few seconds: which blueprints were left behind.</summary>
		public static void Tick()
		{
			if (Time.time < nextTick && nextTick - Time.time < 6f) return;
			nextTick = Time.time + (Hurry > 0f ? 0.5f : 5f);
			if (!LoadSceneManager.IsGameSceneLoaded) return;
			if (!Raft_Network.IsHost) { TellCarried(); return; }
			readOne = false;
			Raft raft = ComponentManager<Raft>.Value;
			if (raft == null) return;
			Vector3 at = raft.transform.position;
			var found = new List<string>();
			foreach (IslandWorldState.Entry e in IslandWorldState.Islands)
			{
				if (e.Excluded || e.Failed || !e.State.ContainsKey(WorldDirector.VisitKey)) continue;
				float r = CustomIslandSpawner.LandRadius(e.Name);
				behind.Remove(e.Id);
				if (r < 0f || !Left("i" + e.Id, new Vector2(at.x - e.Position.x, at.z - e.Position.z).magnitude < r + Beyond, ReturningIslands.Finished(e) ? 1f : 5f)) continue;
				behind.Add(e.Id); found.AddRange(Of(e.Name));
			}
			if (StoryChain.Active)
			{
				ScrambledBlueprints.Read();
				var here = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				foreach (Landmark l in WorldManager.AllLandmarks)
				{
					if (l == null || !l.isSpawned || new Vector2(at.x - l.transform.position.x, at.z - l.transform.position.z).magnitude > RaftIslandNear) continue;
					string name = RaftIslandOf(l);
					if (name != null) { here.Add(name); if (seen.Add(name)) Log("The raft is at " + name); }
				}
				foreach (string name in seen)
					if (Left("r" + name, here.Contains(name))) found.AddRange(ScrambledBlueprints.OnIslands.Where(b => b.Value.Contains(name)).Select(b => ScrambledBlueprints.Active ? ScrambledBlueprints.Map(b.Key) ?? b.Key : b.Key).Where(b => BlueprintSteps.Exists(b) && BlueprintSteps.Teaches(b).Count > 0));
			}
			List<string> now = found.Distinct(StringComparer.OrdinalIgnoreCase).Where(Missing).ToList();
			if (string.Join(",", now.ToArray()) != string.Join(",", lost.ToArray())) Log(now.Count == 0 ? "No blueprint is left behind" : "Left behind: " + string.Join(", ", now.ToArray()));
			lost = now;
		}

		/// <summary>The name raft_blueprints.txt has for one of Raft's story islands, or null.</summary>
		internal static string RaftIslandOf(Landmark l)
		{
			string kind = WorldRandomizer.KindOf(l);
			if (kind.IndexOf("Small", StringComparison.OrdinalIgnoreCase) >= 0) return null;
			if (kind.IndexOf("Radar", StringComparison.OrdinalIgnoreCase) >= 0) return l.name.IndexOf("Big radio tower", StringComparison.OrdinalIgnoreCase) >= 0 ? "RadioTower" : null;
			return ScrambledBlueprints.OnIslands.Values.SelectMany(v => v).Distinct().FirstOrDefault(n => kind.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);
		}

		/// <summary>The blueprint in this barrel, or null.</summary>
		public static string In(PickupItem_Networked p) { string bp; return p != null && marked.TryGetValue(p.ObjectIndex, out bp) ? bp : null; }

		/// <summary>Raft spawned (or reused) a floating object: the host may put a blueprint into it. (Before the silver and golden
		/// ones are looked at; a reused blue barrel loses its blue here, so that they paint a plain one.)</summary>
		internal static void OnSpawned(PickupItem_Networked p)
		{
			if (p == null) return;
			if (lost.Count > 0 && Raft_Network.IsHost && Time.time >= nextBarrel && GoldenBarrels.IsBarrel(p) && !marked.ContainsKey(p.ObjectIndex))
			{
				// (one after another, not always the first of them)
				string bp = lost[0]; lost.RemoveAt(0); lost.Add(bp);
				nextBarrel = Time.time + Or(Again);
				Mark(p.ObjectIndex, bp);
				IslandNetwork.SendBlueprintBarrel(new IslandNetMessage { Name = "barrel", Index = unchecked((int)p.ObjectIndex), Data = bp }, null);
				Log("Barrel #" + p.ObjectIndex + " carries " + bp);
			}
			else if (Raft_Network.IsHost && GoldenBarrels.IsBarrel(p) && !marked.ContainsKey(p.ObjectIndex))
			{
				// (now and then something of a monster this world doesn't have)
				string gift = MonsterGear.BarrelGift(p.ObjectIndex);
				if (gift != null)
				{
					Mark(p.ObjectIndex, gift);
					IslandNetwork.SendBlueprintBarrel(new IslandNetMessage { Name = "barrel", Index = unchecked((int)p.ObjectIndex), Data = gift }, null);
					Log("Barrel #" + p.ObjectIndex + " carries " + gift);
				}
			}
			if (In(p) == null) Dress(p);
		}

		static void Mark(uint index, string bp)
		{
			if (marked.Count >= 24) marked.Remove(marked.Keys.Min());
			marked[index] = bp;
			if (IsPlan(bp) && !bp.StartsWith("Blueprint_DI_", StringComparison.Ordinal) && told.Add(bp)) IslandInfo.ShowMessage("A blue barrel is drifting towards the raft. In it is a blueprint you left behind: " + NameOf(bp) + ".");
		}

		/// <summary>Blue with a drawing on it, or as Raft made it.</summary>
		internal static void Dress(PickupItem_Networked p)
		{
			if (p == null) return;
			int id = p.GetInstanceID();
			bool on = In(p) != null;
			if (on == dressed.Contains(id)) return;
			foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true))
			{
				if (r is ParticleSystemRenderer || UpgradeParts.IsPart(r)) continue;
				if (on) WorldRandomizer.TintTextures(r, Blue); else GoldenBarrels.Untint(r);
			}
			OptionParts.SetFitted(p.gameObject, !on ? null : IsPlan(In(p)) ? "BarrelBlueprint" : "BarrelMonster");
			if (on) dressed.Add(id); else dressed.Remove(id);
		}

		/// <summary>This player took a barrel out of the sea: the blueprint in it (once).</summary>
		internal static void PickedUp(Network_Player player, PickupItem item)
		{
			if (player == null || !player.IsLocalPlayer || item == null) return;
			PickupItem_Networked p = item.GetComponent<PickupItem_Networked>();
			string bp = In(p);
			if (bp == null || !given.Add(p.ObjectIndex)) return;
			int n = 1, star = bp.IndexOf('*');
			if (star > 0) { int.TryParse(bp.Substring(star + 1), out n); bp = bp.Substring(0, star); }
			if (!BlueprintSteps.Exists(bp)) return;
			player.Inventory.AddItem(bp, n);
			Log("Barrel #" + p.ObjectIndex + " taken: +" + n + " " + bp);
			if (IsPlan(bp)) IslandInfo.Show("A blueprint!", "", "In the barrel: " + NameOf(bp) + ". Learn it at a research table.");
			else { IslandInfo.Show("Something from far away!", "", "In the barrel: " + n + " " + NameOf(bp) + "."); return; }
			var msg = new IslandNetMessage { Name = "taken", Index = unchecked((int)p.ObjectIndex), Data = bp };
			if (Raft_Network.IsHost) Taken(bp); else IslandNetwork.SendBlueprintBarrel(msg, null);
		}

		static bool IsPlan(string what) { return what.StartsWith("Blueprint_", StringComparison.OrdinalIgnoreCase); }
		/// <summary>As the players read it: the item's own name, without Raft's "Blueprint: ".</summary>
		static string NameOf(string item)
		{
			Item_Base i = ItemManager.GetItemByName(item); string n = i != null && i.settings_Inventory != null ? i.settings_Inventory.DisplayName : null;
			if (string.IsNullOrEmpty(n)) return PlanChecker.Pretty(item);
			int c = n.IndexOf(':'); return c > 0 ? n.Substring(c + 1).Trim() : n;
		}

		/// <summary>Somebody got it out of a barrel or at a trading post: not missed for a while, whatever becomes of it.</summary>
		internal static void Taken(string bp) { taken[bp] = Time.time; lost.Remove(bp); }

		internal static void OnMessage(IslandNetMessage msg, Network_UserId from)
		{
			if (Raft_Network.IsHost)
			{
				if (msg.Name == "taken" && BlueprintSteps.Exists(msg.Data ?? "")) { Taken(msg.Data); Log("Another player took the barrel with " + msg.Data); }
				else if (msg.Name == "carry") carried[from.Id] = new HashSet<string>((msg.Data ?? "").Split(',').Where(s => s.Length > 0), StringComparer.OrdinalIgnoreCase);
				return;
			}
			if (msg.Name == "barrel") Mark(unchecked((uint)msg.Index), msg.Data ?? "");
			else if (msg.Name == "state")
				foreach (string s in (msg.Data ?? "").Split(','))
				{
					string[] a = s.Split('='); uint i;
					if (a.Length == 2 && uint.TryParse(a[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) marked[i] = a[1];
				}
			foreach (PickupItem_Networked p in UnityEngine.Object.FindObjectsOfType<PickupItem_Networked>()) if (In(p) != null) { GoldenBarrels.OnSpawned(p); Dress(p); }
		}

		/// <summary>For a player who joins: the barrels in the sea with a blueprint in them.</summary>
		internal static IslandNetMessage Message()
		{
			return new IslandNetMessage { Kind = IslandNetMessage.BlueprintBarrel, Name = "state", Data = string.Join(",", marked.Select(m => m.Key.ToString(CultureInfo.InvariantCulture) + "=" + m.Value).ToArray()) };
		}

		internal static List<string> LeftBehind { get { return lost.ToList(); } }

		[ConsoleCommand(name: "BlueprintBarrels", docs: "The blueprints left behind on islands you have been to (host), and the drifting barrels that carry one")]
		public static void BlueprintBarrelsCommand(string[] args)
		{
			Debug.Log("[CUSTOM ISLANDS] Blueprints left behind: " + (lost.Count == 0 ? "none" : string.Join(", ", lost.Select(PlanChecker.Pretty).ToArray())) + ". Blue barrels: " +
				string.Join(", ", UnityEngine.Object.FindObjectsOfType<PickupItem_Networked>().Where(p => In(p) != null).Select(p => "#" + p.ObjectIndex + " " + PlanChecker.Pretty(In(p))).DefaultIfEmpty("none in the sea").ToArray()) + ".");
		}
	}
}
