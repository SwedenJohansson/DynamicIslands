using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RaftModLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The world option Giant sea monsters (the user, 12-24): a giant octopus, a giant whale or a megalodon attacks the raft.
	///   - When: the first 7-10 days after the option came on, the second 6-9 days later, then every 5-8 days for ever (Gap;
	///     from the world's seed). By day, in open sea (Kraken.NearIsland), half a minute to two and a half into it; else it
	///     waits. The three take turns in a shuffled order, never the same twice in a row (KindFor). The next day is saved
	///     with the world (@seamonster=day|attacks so far); an attack under way counts as done when the world is left.
	///   - What: it surfaces SpawnAway m from the raft, swims in and around it, and comes for a floor on the edge three times.
	///     Each time it stays there HoldSeconds, within a spear's reach, before it bites: 2, 2 and 1 floors (FloorsPer), five
	///     in all. It never leaves fewer than KeepFloors floors, and the raft stays in one piece. After the third it dives.
	///   - HitsNeeded hits kill it: melee weapons, spears, arrows and thrown stones of any player count one each.
	/// The host decides (when, which, which floor, which floors go, the hits); every machine moves its own monster in the
	/// raft's space from the host's messages (network kind 43). It is looks only: no collider, no Raft animal, nothing saved.
	/// </summary>
	public static class SeaMonsters
	{
		public const int HitsNeeded = 10, KeepFloors = 4;
		public static readonly int[] FloorsPer = { 2, 2, 1 };
		public const float HoldSeconds = 8f, CircleMin = 11f, CircleMax = 17f;
		/// <summary>How far from the raft each comes up.</summary>
		public static readonly float[] SpawnAway = { 150f, 110f, 95f };
		public const int Octopus = 0, Whale = 1, Megalodon = 2;
		public static readonly string[] Names = { "giant octopus", "giant whale", "megalodon" };
		const int SaltGap = 301, SaltOrder = 302, SaltWait = 303, SaltEvent = 304, SaltCircle = 305, SaltBearing = 306;

		public static bool On { get { return WorldOptions.On(WorldOptions.SeaMonsters); } }

		/// <summary>Tests: the day in place of Raft's; the seconds it circles and holds; a wait before a due attack.</summary>
		internal static int? TestDay;
		internal static float? TestCircle, TestHold, TestWait;
		/// <summary>Tests: a raft drifting by an island counts as in the open sea.</summary>
		internal static bool TestOpenSea;

		public static int Today { get { if (TestDay.HasValue) return TestDay.Value; try { return WorldManager.DayCounter; } catch { return 0; } } }

		/// <summary>The day of the next attack (-1: not rolled) and how many there were in this world.</summary>
		public static int NextDay = -1;
		public static int Attacks;

		static SeaBeast beast;
		public static SeaBeast Current { get { return beast; } }
		public static bool Active { get { return beast != null && !beast.Over; } }

		// Tests: since the mod loaded
		public static int Came, Killed, WentAway, FloorsTaken;
		public static string LastEnd = "";

		static float nextCheck, worldSince = -1f, readyAt = -1f;
		static string waits;
		static int nextNumber;

		static void Log(string s) { Debug.Log("[CUSTOM ISLANDS] [sea monster] " + s); }
		static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

		public static void Reset()
		{
			NextDay = -1; Attacks = 0; readyAt = -1f; worldSince = -1f; waits = null;
			TestDay = null; TestCircle = null; TestHold = null; TestWait = null; TestOpenSea = false;
			thrown.Clear();
			removals.Clear();
			pending = null;
			SeaModels.ClearSplashes();
			if (beast != null) UnityEngine.Object.Destroy(beast.gameObject);
			beast = null;
			SeaMonsterHud.Hide();
		}

		#region When (host)

		/// <summary>The days from one attack to the next: 7-10 before the first, 6-9 before the second, 5-8 from then on.</summary>
		public static int Gap(int seed, int attacks)
		{
			int least = attacks <= 0 ? 7 : attacks == 1 ? 6 : 5;
			return least + Mathf.Min(3, (int)(WorldOptions.Unit(seed, attacks, SaltGap) * 4.0));
		}

		/// <summary>Which one the n-th attack (from 0) brings: each of the three once per round, never twice in a row.</summary>
		public static int KindFor(int seed, int n)
		{
			int last = -1;
			for (int round = 0; ; round++)
			{
				var order = new List<int> { 0, 1, 2 }.OrderBy(k => WorldOptions.Unit(seed, round * 3 + k, SaltOrder)).ToList();
				if (order[0] == last) { order[0] = order[1]; order[1] = last; }
				if (n < 3) return order[n];
				n -= 3;
				last = order[2];
				if (round > 100000) return 0;
			}
		}

		public static void Tick()
		{
			WatchThrown();
			SeaMonsterHud.Tick();
			if (removals.Count > 0 && Time.time >= removals[0].At) RemoveDue();
			if (Raft_Network.IsHost && beast != null) HostStep();
			if (Time.time < nextCheck) return;
			nextCheck = Time.time + 1f;
			if (!LoadSceneManager.IsGameSceneLoaded || RAPI.GetLocalPlayer() == null) { if (worldSince >= 0f) SeaModels.ClearSplashes(); worldSince = -1f; return; }
			if (worldSince < 0f) worldSince = Time.time;
			if (!Raft_Network.IsHost)
			{
				if (pending != null && (Time.time - pendingAt > 60f || Come(pending))) pending = null;
				// A player: the option off, or a host gone for good, doesn't leave a monster for ever
				if (Active && (!On || Time.time - beast.HeardAt > 90f)) beast.Leave();
				return;
			}
			if (!On)
			{
				if (Active) Away("the option was switched off", false);
				if (NextDay >= 0) { NextDay = -1; Attacks = 0; readyAt = -1f; }
				return;
			}
			// (the world's day is there once the player is)
			if (Time.time - worldSince < 5f) return;
			int today = Today;
			if (NextDay < 0 || NextDay - today > 10)
			{
				NextDay = today + Gap(WorldOptions.Seed, Attacks);
				Log("day " + today + ": the next attack on day " + NextDay);
			}
			if (Active || beast != null || today < NextDay) { readyAt = -1f; return; }
			string why = Hindered(90f);
			if (why != null)
			{
				if (waits == null) Log("due since day " + NextDay + ", but waits: " + why);
				waits = why;
				nextCheck = Time.time + 5f;
				return;
			}
			if (readyAt < 0f) readyAt = Time.time + (TestWait ?? 30f + 120f * (float)WorldOptions.Unit(WorldOptions.Seed, Attacks, SaltWait));
			if (Time.time < readyAt) return;
			waits = null;
			Log("due: " + Bring(-1));
		}

		/// <summary>Why no monster comes now, or null.</summary>
		static string Hindered(float more)
		{
			if (NightDanger.IsNight) return "it is night";
			if (Kraken.Active) return "a kraken arm holds the raft";
			return Kraken.NearIsland(more);
		}

		/// <summary>Host: a monster now (a due day, the command); kind -1 = the one whose turn it is. Says what happened.</summary>
		public static string Bring(int kind)
		{
			if (!Raft_Network.IsHost) return "Only the host can bring a sea monster";
			if (!On) return "the world option Giant sea monsters is off";
			if (beast != null) return "one is out already";
			var shape = new RaftShape();
			if (!shape.Refresh(true) || shape.Floors == 0) return "no raft to come for";
			int seed = WorldOptions.Seed;
			if (kind < 0) kind = KindFor(seed, Attacks);
			int number = ++nextNumber, es = WorldOptions.Mix(seed, Attacks * 1000 + number, SaltEvent);
			Attacks++;
			NextDay = Today + Gap(seed, Attacks);
			readyAt = -1f;
			var msg = new IslandNetMessage { Kind = IslandNetMessage.SeaMonster, Name = "come", Index = number, Count = 0, Data = kind + ";" + es + ";" + HitsNeeded,
				Offsets = new[] { (float)WorldOptions.Unit(es, 0, SaltBearing), SpawnAway[kind], -1f } };
			if (!Come(msg)) return "the monster could not be made";
			Came++;
			IslandNetwork.SendToEveryone(msg);
			return "a " + Names[kind] + " comes (attack " + Attacks + "), the next on day " + NextDay;
		}

		/// <summary>The join reply's part: the monster out now, or null.</summary>
		public static IslandNetMessage Message()
		{
			if (!Raft_Network.IsHost || !Active) return null;
			return new IslandNetMessage { Kind = IslandNetMessage.SeaMonster, Name = "come", Index = beast.Number, Count = beast.Hits, Data = beast.Kind + ";" + beast.Seed + ";" + beast.Need + ";" + (int)beast.State + ";" + beast.Side,
				Offsets = new[] { 0f, SpawnAway[beast.Kind], beast.Bites, beast.P.x, beast.P.y, beast.FloorAt.x, beast.FloorAt.y, beast.FloorAt.z } };
		}

		#endregion

		#region The fight (host)

		class Removal { public float At; public List<Block> Floors; public int Number; }
		static readonly List<Removal> removals = new List<Removal>();

		static void HostStep()
		{
			SeaBeast b = beast;
			if (b.Over) return;
			switch (b.State)
			{
				case SeaBeast.St.Circle:
					if (b.Bites >= FloorsPer.Length) { if (b.StateAge > 1.5f) Away(null, true); return; }
					float circle = TestCircle ?? Mathf.Lerp(CircleMin, CircleMax, (float)WorldOptions.Unit(b.Seed, b.Bites, SaltCircle));
					if (b.StateAge < circle) return;
					if (!TestOpenSea && Kraken.NearIsland(30f) != null) { Away("the raft came near land", false); return; }
					if (!StartAttack(b)) Away("no floor on the edge it can reach", false);
					return;
				case SeaBeast.St.Approach:
					// (never stuck on the way: a raft rebuilt meanwhile)
					if (b.StateAge > 30f) b.HoldNow();
					return;
				case SeaBeast.St.Hold:
					if (b.StateAge >= (TestHold ?? HoldSeconds)) Bite(b);
					return;
			}
		}

		/// <summary>The floor on the edge it comes for: with open water straight out of it, the nearest one along its way around.</summary>
		internal static bool PickFloor(SeaBeast b, out Block floor, out int side)
		{
			floor = null; side = 0;
			var grid = StormSeas.Grid(StormSeas.Foundations());
			float best = float.MaxValue;
			bool mayTake = grid.Count > KeepFloors;
			float at = b.Shape.Along(b.P, b.Margin);
			foreach (var kv in grid)
			{
				if (kv.Value == null) continue;
				for (int i = 0; i < 4; i++)
				{
					Vector2Int s = StormSeas.Sides[i];
					bool open = true;
					for (int k = 1; k <= 30 && open; k++) if (grid.ContainsKey(kv.Key + s * k)) open = false;
					if (!open) continue;
					Vector3 l = kv.Value.transform.localPosition;
					Vector2 edge = new Vector2(l.x, l.z) + new Vector2(s.x, s.y) * (HeadStart.Cell / 2f);
					float cost = Mathf.Abs(b.Shape.Way(at, b.Shape.Along(edge + new Vector2(s.x, s.y) * b.Margin, b.Margin), b.Margin));
					// (a few metres ahead of it rather than right where it is; floors that hold the raft together last)
					cost = Mathf.Abs(cost - 8f);
					if (mayTake && !StormSeas.KeepsTogether(grid, kv.Key)) cost += 500f;
					// (a notch in the edge: its body wouldn't fit)
					Vector2Int across = new Vector2Int(s.y, s.x);
					for (int k = 1; k <= 3; k++) for (int j = -1; j <= 1; j += 2) if (grid.ContainsKey(kv.Key + s * k + across * j)) cost += 100f;
					if (cost < best) { best = cost; floor = kv.Value; side = i; }
				}
			}
			return floor != null;
		}

		static bool StartAttack(SeaBeast b)
		{
			Block floor; int side;
			if (!PickFloor(b, out floor, out side)) return false;
			var msg = new IslandNetMessage { Kind = IslandNetMessage.SeaMonster, Name = "attack", Index = b.Number, Count = b.Bites, Data = floor.ObjectIndex + ";" + side,
				Offsets = new[] { floor.transform.localPosition.x, floor.transform.localPosition.y, floor.transform.localPosition.z } };
			b.Attack(floor.transform.localPosition, side);
			b.Target = floor;
			IslandNetwork.SendToEveryone(msg);
			Log("attack " + (b.Bites + 1) + " on floor " + floor.ObjectIndex + ", side " + side);
			return true;
		}

		/// <summary>The floors one bite takes: the nearest to where it bites, each leaving the raft in one piece, never below KeepFloors.</summary>
		internal static List<Block> Victims(Vector3 at, int n)
		{
			var list = new List<Block>();
			var grid = StormSeas.Grid(StormSeas.Foundations());
			// (a raft already in pieces - a kraken's work: any floor on an edge)
			bool whole = StormSeas.KeepsTogether(grid, new Vector2Int(99999, 99999));
			while (list.Count < n && grid.Count > KeepFloors)
			{
				var next = grid.Where(kv => kv.Value != null && StormSeas.Sides.Any(s => !grid.ContainsKey(kv.Key + s)))
					.OrderBy(kv => (kv.Value.transform.localPosition - at).sqrMagnitude).ThenBy(kv => kv.Key.x).ThenBy(kv => kv.Key.y)
					.Where(kv => !whole || StormSeas.KeepsTogether(grid, kv.Key)).Take(1).ToList();
				if (next.Count == 0) break;
				list.Add(next[0].Value);
				grid.Remove(next[0].Key);
			}
			return list;
		}

		static void Bite(SeaBeast b)
		{
			List<Block> floors = Victims(b.FloorAt, FloorsPer[Mathf.Clamp(b.Bites, 0, FloorsPer.Length - 1)]);
			b.Bite(floors.Count);
			IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.SeaMonster, Name = "bite", Index = b.Number, Count = floors.Count });
			removals.Add(new Removal { At = Time.time + SeaBeast.BiteAt, Floors = floors, Number = b.Number });
			Log("bite " + b.Bites + ": " + floors.Count + " floor(s)");
		}

		static void RemoveDue()
		{
			Removal r = removals[0];
			removals.RemoveAt(0);
			if (!Raft_Network.IsHost || !LoadSceneManager.IsGameSceneLoaded) return;
			foreach (Block b in r.Floors)
			{
				if (b == null) continue;
				try { BlockCreator.RemoveBlockNetwork(b, null, true); FloorsTaken++; if (beast != null && beast.Number == r.Number) beast.Taken++; }
				catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [sea monster] removing a floor: " + e.Message); }
			}
		}

		/// <summary>Host: it dives away, done with the raft or sent off.</summary>
		public static void Away(string why, bool done)
		{
			if (!Active) return;
			WentAway++;
			LastEnd = done ? "left after " + beast.Bites + " attacks" : "sent away (" + why + ")";
			Log(Names[beast.Kind] + " " + LastEnd + ", " + beast.Taken + " floor(s) taken");
			int n = beast.Number, taken = beast.Taken;
			beast.Leave();
			IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.SeaMonster, Name = "leave", Index = n, Count = done ? taken : -1 });
			if (done) LeaveBanner(beast.Kind, taken);
		}

		#endregion

		#region Hits (every player)

		static float lastMelee = -10f;

		/// <summary>The local player swung a melee weapon from origin along dir. True if it hit the monster (or a sea visitor).</summary>
		public static bool TryHit(Vector3 origin, Vector3 dir, float range)
		{
			if (Time.time - lastMelee < 0.3f) return false;
			Vector3 at;
			if (!Active)
			{
				if (!SeaVisitors.CanHit || !SeaVisitors.Reaches(origin, dir.normalized, range, out at)) return false;
				lastMelee = Time.time;
				SeaVisitors.Struck(at);
				return true;
			}
			if (!beast.Reaches(origin, dir.normalized, range, out at)) return false;
			lastMelee = Time.time;
			LocalHit(at);
			return true;
		}

		static void LocalHit(Vector3 at)
		{
			beast.Struck(at);
			if (Raft_Network.IsHost) HostHit(beast.Number);
			else IslandNetwork.SendToTheHost(new IslandNetMessage { Kind = IslandNetMessage.SeaMonster, Name = "hit", Index = beast.Number });
		}

		static void HostHit(int number)
		{
			if (!Active || beast.Number != number) return;
			beast.Hits++;
			IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.SeaMonster, Name = "hits", Index = number, Count = beast.Hits });
			if (beast.Hits < beast.Need) return;
			Killed++;
			LastEnd = "killed with " + beast.Hits + " hits";
			Log(Names[beast.Kind] + " " + LastEnd + ", " + beast.Taken + " floor(s) taken");
			// (killed between its bite and the floors' fall: they stay)
			removals.RemoveAll(r => r.Number == number);
			IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.SeaMonster, Name = "dead", Index = number, Count = beast.Taken });
			beast.Die();
			DeadBanner(beast.Kind, beast.Taken);
		}

		class Shot { public Throwable_Object Object; public Vector3 Last, Shift, Mark; public float Since, MarkAt; }
		static readonly List<Shot> thrown = new List<Shot>();
		/// <summary>Tests: the shots on their way.</summary>
		internal static IEnumerable<Throwable_Object> OnTheWay { get { return thrown.Where(s => s.Object != null).Select(s => s.Object); } }

		/// <summary>An arrow, a stone or a thrown spear of the local player is on its way.</summary>
		internal static void Thrown(Throwable_Object o)
		{
			if ((!Active && !SeaVisitors.CanHit) || o == null || o is NetCanister) return;
			Vector3 from = o.transform.position;
			// (a shot at a monster right at the edge: the arrow starts inside or past its skin)
			try { Network_Player me = RAPI.GetLocalPlayer(); if (me != null && me.CameraTransform != null && (me.CameraTransform.position - from).magnitude < 4f) from = me.CameraTransform.position; } catch { }
			thrown.Add(new Shot { Object = o, Last = from, Shift = IslandWorldState.ShiftedBy, Since = Time.time, Mark = from, MarkAt = Time.time + 0.3f });
		}

		/// <summary>Every frame: the way each shot flew since the last one, against the monster's body.</summary>
		static void WatchThrown()
		{
			if (thrown.Count == 0) return;
			for (int i = thrown.Count - 1; i >= 0; i--)
			{
				Shot s = thrown[i];
				if ((!Active && !SeaVisitors.CanHit) || s.Object == null || Time.time - s.Since > 12f) { thrown.RemoveAt(i); continue; }
				Vector3 now = s.Object.transform.position, last = s.Last - (IslandWorldState.ShiftedBy - s.Shift), at;
				s.Mark -= IslandWorldState.ShiftedBy - s.Shift;
				s.Shift = IslandWorldState.ShiftedBy;
				s.Last = now;
				if (Active ? !beast.Touched(last, now, out at) : !SeaVisitors.Touches(last, now, out at))
				{
					// (one that stuck in the raft or floats: a monster coming over it later is no hit. Looked at every 0.25 s: Raft
					// moves an arrow 50 times a second, so at more frames than that it stands still in some)
					if (Time.time < s.MarkAt) continue;
					if ((now - s.Mark).magnitude < 1f) { thrown.RemoveAt(i); continue; }
					s.Mark = now; s.MarkAt = Time.time + 0.25f;
					continue;
				}
				thrown.RemoveAt(i);
				try { UnityEngine.Object.Destroy(s.Object.gameObject); } catch { }
				if (Active) LocalHit(at); else SeaVisitors.Struck(at);
			}
		}

		#endregion

		#region Messages

		// A player: one that came before this machine had the raft (tried again for a minute)
		static IslandNetMessage pending;
		static float pendingAt;

		public static void OnMessage(IslandNetMessage msg)
		{
			if (msg == null) return;
			if (Raft_Network.IsHost) { if (msg.Name == "hit") HostHit(msg.Index); return; }
			if (msg.Name == "come") { pending = Come(msg) ? null : msg; pendingAt = Time.time; return; }
			if (pending != null && pending.Index == msg.Index && (msg.Name == "dead" || msg.Name == "leave")) pending = null;
			if (beast == null || beast.Number != msg.Index) return;
			beast.HeardAt = Time.time;
			switch (msg.Name)
			{
				case "attack":
					string[] f = (msg.Data ?? "").Split(';');
					int side;
					if (f.Length < 2 || !int.TryParse(f[1], out side) || msg.Offsets == null || msg.Offsets.Length < 3) return;
					beast.Attack(new Vector3(msg.Offsets[0], msg.Offsets[1], msg.Offsets[2]), side & 3);
					break;
				case "bite": beast.Bite(msg.Count); beast.Taken += msg.Count; break;
				case "hits": if (msg.Count > beast.Hits) { beast.Hits = msg.Count; beast.Flinch(); } break;
				case "dead": beast.Die(); DeadBanner(beast.Kind, msg.Count); break;
				case "leave": beast.Leave(); if (msg.Count >= 0) LeaveBanner(beast.Kind, msg.Count); break;
			}
		}

		/// <summary>Makes the monster a "come" message says. Offsets: share of the way around, how far out, bites so far (-1: it has just
		/// come; else a player joined into the fight, and where it swims follows).</summary>
		static bool Come(IslandNetMessage msg)
		{
			string[] f = (msg.Data ?? "").Split(';');
			int kind, seed, need;
			if (f.Length < 3 || !int.TryParse(f[0], out kind) || kind < 0 || kind > 2 || !int.TryParse(f[1], out seed) || !int.TryParse(f[2], out need)) return false;
			float[] o = msg.Offsets;
			if (o == null || o.Length < 3 || !LoadSceneManager.IsGameSceneLoaded) return false;
			// (a joiner's list is asked for again until it comes: the same monster once)
			if (beast != null && beast.Number == msg.Index && !Raft_Network.IsHost) { beast.Hits = Mathf.Max(beast.Hits, msg.Count); return true; }
			if (beast != null) UnityEngine.Object.Destroy(beast.gameObject);
			beast = null;
			var shape = new RaftShape();
			if (!shape.Refresh(true)) return false;
			bool joined = o[2] >= 0f && o.Length >= 5;
			var go = new GameObject("CI_SeaMonster");
			go.transform.SetParent(shape.Pivot, false);
			SeaBeast b = go.AddComponent<SeaBeast>();
			if (!b.Setup(shape, kind, msg.Index, seed, need, o[0], o[1], joined ? new Vector2(o[3], o[4]) : (Vector2?)null))
			{
				UnityEngine.Object.Destroy(go);
				return false;
			}
			b.Hits = msg.Count;
			b.Bites = Mathf.Max(0, (int)o[2]);
			beast = b;
			SeaVisitors.Flee();
			// (joined while it comes for a floor or holds it: there it is, as everyone sees it)
			int state, side;
			if (joined && o.Length >= 8 && f.Length >= 5 && int.TryParse(f[3], out state) && int.TryParse(f[4], out side) && state >= (int)SeaBeast.St.Approach && state <= (int)SeaBeast.St.Bite)
			{
				b.Attack(new Vector3(o[5], o[6], o[7]), side & 3);
				if (state == (int)SeaBeast.St.Bite) { int bites = b.Bites; b.Bite(0); b.Bites = bites; }
				else if (state == (int)SeaBeast.St.Hold) b.HoldNow();
			}
			IslandInfo.Show("A " + Names[kind] + "!", "", "It is after your raft. Hit it " + need + " times - spears, arrows, any weapon - or it tears up to " + FloorsPer.Sum() + " floors loose.");
			Log(Names[kind] + " " + msg.Index + ", " + b.Length.ToString("F1") + " m long, " + shape.Distance(b.P).ToString("F0") + " m from the raft");
			return true;
		}

		static void DeadBanner(int kind, int floors)
		{
			IslandInfo.Show("The " + Names[kind] + " is beaten!", "", floors == 0 ? "It sinks into the deep, and the raft is whole." : "It sinks into the deep. It took " + floors + (floors == 1 ? " floor" : " floors") + " with it.");
		}

		static void LeaveBanner(int kind, int floors)
		{
			IslandInfo.Show("The " + Names[kind] + " is gone", "", (floors == 0 ? "It left the raft whole." : "It tore " + floors + (floors == 1 ? " floor" : " floors") + " loose.") + " There are more of its kind out there...");
		}

		internal static void Ended(SeaBeast b) { if (beast == b) beast = null; }

		#endregion

		#region Saved with the world

		internal static bool ReadLine(string key, string value)
		{
			if (key != "seamonster") return false;
			string[] p = (value ?? "").Split('|');
			int day, n;
			NextDay = p.Length > 0 && int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out day) ? day : -1;
			Attacks = p.Length > 1 && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? Mathf.Max(0, n) : 0;
			return true;
		}

		internal static IEnumerable<string> WriteLines()
		{
			if (NextDay >= 0) yield return "@seamonster=" + NextDay.ToString(CultureInfo.InvariantCulture) + "|" + Attacks.ToString(CultureInfo.InvariantCulture);
		}

		#endregion

		[ConsoleCommand(name: "SeaMonster", docs: "The world option Giant sea monsters: SeaMonster = whether one is out and the day of the next; SeaMonster bring [octopus | whale | megalodon] = (host, cheat) one comes now; SeaMonster away = (host) the one out dives away")]
		public static void SeaMonsterCommand(string[] args)
		{
			string a0 = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "", a1 = args != null && args.Length > 1 ? args[1].ToLowerInvariant() : "";
			if (a0 == "bring")
			{
				int kind = a1.StartsWith("oct") ? Octopus : a1.StartsWith("wh") ? Whale : a1.StartsWith("me") || a1.StartsWith("sh") ? Megalodon : -1;
				Debug.Log("[CUSTOM ISLANDS] Sea monsters: " + Bring(kind));
				return;
			}
			if (a0 == "away")
			{
				if (!Raft_Network.IsHost) Debug.Log("[CUSTOM ISLANDS] Sea monsters: Only the host can do that");
				else if (!Active) Debug.Log("[CUSTOM ISLANDS] Sea monsters: none out");
				else Away("the command", false);
				return;
			}
			Debug.Log("[CUSTOM ISLANDS] Sea monsters: " + (On ? "on" : "off") + ", day " + Today + ", " +
				(Active ? "a " + Names[beast.Kind] + " is out (" + beast.State + ", " + beast.Hits + "/" + beast.Need + " hits, " + beast.Bites + " attacks, " + beast.Taken + " floors)" : "none out") +
				(Raft_Network.IsHost && NextDay >= 0 ? ", the next on day " + NextDay + ": a " + Names[KindFor(WorldOptions.Seed, Attacks)] + WaitsText() : "") +
				", came " + Came + ", killed " + Killed + ", left " + WentAway + ", floors taken " + FloorsTaken + (LastEnd != "" ? ", last: " + LastEnd : ""));
		}

		static string WaitsText() { return waits != null && Today >= NextDay ? " (waits: " + waits + ")" : ""; }
	}

	/// <summary>One sea monster on this machine: it swims in the raft's space, so it stays with a sailing raft.</summary>
	public class SeaBeast : MonoBehaviour
	{
		public enum St { Arrive, Circle, Approach, Hold, Bite, Leave, Die }

		public const float BiteAt = 0.6f, BiteTime = 1.9f, DieTime = 14f, LeaveTime = 11f;
		// (the octopus ten times as big as it was made first - the user, 12-25 - and the other two four times, to match.
		// Step: how much longer its ways in the water are; Deep: where it comes from and goes to)
		static readonly float[] Lengths = { 90f, 84f, 60f }, Margins = { 65f, 45f, 33f }, SwimSpeed = { 13f, 11f, 13f }, Rest = { 0f, -3.6f, -3f },
			Step = { 6f, 3f, 3f }, Deep = { 65f, 28f, 22f }, Turn = { 30f, 35f, 45f }, RiseTime = { 4.5f, 3f, 2.6f }, Wet = { 4f, 3f, 2.5f };

		public int Kind, Number, Seed, Need, Hits, Bites, Taken, Side;
		public St State { get; private set; }
		public bool Over { get { return State == St.Leave || State == St.Die; } }
		public float StateAge { get { return Time.time - stateAt; } }
		public float HeardAt;
		public float Length { get { return Lengths[Kind]; } }
		public float Margin { get { return Margins[Kind]; } }
		/// <summary>Where it is in the raft's space (x, z).</summary>
		public Vector2 P;
		public Block Target;
		/// <summary>The floor it comes for, in the raft's space.</summary>
		public Vector3 FloorAt;
		internal RaftShape Shape;

		Vector2 edge, outward;
		float stateAt, heading, speed, height, pitch, roll, flinch, turn = 1f, wakeAt, spoutAt, bitten;
		bool lined, bit, splashedOut;
		Vector3 size;
		Transform body;
		Animator[] animators;
		ParticleSystem blow;
		SeaOctopus octopus;

		internal bool Setup(RaftShape shape, int kind, int number, int seed, int need, float around, float away, Vector2? at)
		{
			Shape = shape; Kind = kind; Number = number; Seed = seed; Need = need;
			HeardAt = Time.time;
			if (kind == SeaMonsters.Octopus)
			{
				octopus = gameObject.AddComponent<SeaOctopus>();
				octopus.Build();
				size = new Vector3(4f, 5f, 9f);
			}
			else
			{
				body = SeaModels.Animal(transform, kind == SeaMonsters.Whale ? AI_NetworkBehaviourType.Whale : AI_NetworkBehaviourType.Shark, Lengths[kind],
					kind == SeaMonsters.Whale ? new Color(0.62f, 0.66f, 0.74f) : new Color(0.55f, 0.57f, 0.62f), out size, out blow);
				if (body == null) { Debug.LogWarning("[CUSTOM ISLANDS] [sea monster] Raft has no " + SeaMonsters.Names[kind] + " to show"); return false; }
				animators = body.GetComponentsInChildren<Animator>(true);
			}
			turn = WorldOptions.Unit(seed, 1, 307) < 0.5 ? 1f : -1f;
			Vector2 outw;
			if (at.HasValue) { P = at.Value; Go(St.Circle); }
			else { P = Shape.Point(around * Shape.Around(away), away, out outw); heading = Yaw(-outw); Go(St.Arrive); }
			height = at.HasValue ? Rest[kind] : -Deep[kind];
			Place();
			return true;
		}

		void Go(St s) { State = s; stateAt = Time.time; }

		static float Yaw(Vector2 d) { return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }
		Vector2 Forward { get { float a = heading * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(a), Mathf.Cos(a)); } }
		static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

		/// <summary>How far its middle stays from the edge it holds.</summary>
		float Stand { get { return Kind == SeaMonsters.Octopus ? 36f : Lengths[Kind] * 0.5f + 0.1f; } }

		public void Attack(Vector3 floor, int side)
		{
			if (Over) return;
			FloorAt = floor;
			Side = side;
			Vector2Int s = StormSeas.Sides[side];
			outward = new Vector2(s.x, s.y);
			edge = new Vector2(floor.x, floor.z) + outward * (HeadStart.Cell / 2f);
			lined = false;
			Go(St.Approach);
		}

		/// <summary>It holds the raft now, wherever it had got to (host: it took too long; the message of the bite came first).</summary>
		public void HoldNow() { P = edge + outward * Stand; heading = Yaw(-outward); Go(St.Hold); }

		public void Bite(int floors)
		{
			if (Over) return;
			if (State == St.Approach) HoldNow();
			Bites++;
			bit = false;
			bitten = floors;
			Go(St.Bite);
		}

		public void Leave()
		{
			if (Over) return;
			Go(St.Leave);
			splashedOut = false;
			SeaMonsterHud.Hide();
		}

		public void Die()
		{
			if (Over) return;
			Go(St.Die);
			splashedOut = false;
			SeaMonsterHud.Hide();
			if (animators != null) foreach (Animator a in animators) if (a != null) a.speed = 0.25f;
			Kraken.Sounds.Play(Kraken.Sounds.Whale, "er_shootWater", transform.position);
		}

		public void Flinch() { flinch = 1f; }

		/// <summary>The local player's hit landed here.</summary>
		public void Struck(Vector3 at)
		{
			Flinch();
			SeaModels.Splash(new Vector3(at.x, Mathf.Max(at.y, 0f), at.z), 0.8f);
			Kraken.Sounds.Play(Kraken.Sounds.Shark, "er_biteRaft", at);
		}

		void Update()
		{
			if (Shape == null) return;
			float dt = Mathf.Min(Time.deltaTime, 0.1f);
			if (dt <= 0f) return;
			if (!Shape.Refresh()) { End(); return; }
			flinch = Mathf.MoveTowards(flinch, 0f, dt * 2.5f);
			float step = Step[Kind], rise = RiseTime[Kind], want = Rest[Kind], wantPitch = 0f, wantRoll = 0f, lunge = 0f, grip = 0f, wantSpeed = SwimSpeed[Kind], ring = Margin;
			switch (State)
			{
				case St.Arrive:
				{
					float s = Shape.Along(P, ring), d = Shape.Distance(P);
					Vector2 o, goal = Shape.Point(s + turn * Mathf.Lerp(3f, 12f, Mathf.InverseLerp(ring, ring + 12f * step, d)) * step * 0.6f, ring, out o);
					Swim(goal, wantSpeed, dt);
					want = StateAge < rise * 1.25f ? Mathf.Lerp(-Deep[Kind], Rest[Kind] + 0.5f * step, Smooth(StateAge / rise)) : Rest[Kind];
					if (StateAge < rise * 1.3f) wantPitch = Mathf.Lerp(30f, 0f, StateAge / (rise * 1.3f));
					if (!splashedOut && StateAge > rise * 0.5f) { splashedOut = true; BigSplash(1f); Kraken.Sounds.Play(Kraken.Sounds.Whale, "er_shootWater", transform.position); }
					if (d < ring + 1.5f * step && StateAge > rise) Go(St.Circle);
					break;
				}
				case St.Circle:
				{
					float s = Shape.Along(P, ring);
					Vector2 o, goal = Shape.Point(s + turn * 4f * step, ring, out o);
					Swim(goal, wantSpeed, dt);
					break;
				}
				case St.Approach:
				{
					Vector2 before = edge + outward * (Stand + 6f * step), hold = edge + outward * Stand;
					if (!lined)
					{
						float s = Shape.Along(P, ring), way = Shape.Way(s, Shape.Along(before, ring), ring);
						Vector2 o;
						bool near = Mathf.Abs(way) < 4f * step;
						Swim(near ? before : Shape.Point(s + Mathf.Sign(way) * 4f * step, ring, out o), wantSpeed * 1.2f, dt);
						if (near && (P - before).magnitude < 1.5f * step) lined = true;
					}
					else
					{
						heading = Mathf.MoveTowardsAngle(heading, Yaw(-outward), 55f * dt);
						float off = Mathf.Abs(Mathf.DeltaAngle(heading, Yaw(-outward)));
						// (it turns to the raft first, then comes in)
						Vector2 goal = off > 25f ? before : hold;
						P = Vector2.MoveTowards(P, goal, Mathf.Max(0.4f * step, Mathf.Min(2.8f * step, (P - goal).magnitude * 1.3f)) * dt);
						if (off < 4f && (P - hold).magnitude < 0.15f) { Go(St.Hold); BigSplash(0.5f); }
					}
					grip = lined ? Smooth(1f - ((P - hold).magnitude - step) / (4f * step)) * 0.6f : 0f;
					break;
				}
				case St.Hold:
				{
					P = Vector2.MoveTowards(P, edge + outward * Stand, step * dt);
					heading = Mathf.MoveTowardsAngle(heading, Yaw(-outward), 80f * dt);
					grip = Mathf.Lerp(0.6f, 1f, Smooth(StateAge / 1.2f));
					// (the head up over the edge, rocking, more and more restless)
					float up = Smooth(StateAge / 1.5f), rock = Mathf.Sin(Time.time * (Kind == SeaMonsters.Megalodon ? 3.2f : 1.6f)) * (0.4f + 0.06f * StateAge);
					if (Kind != SeaMonsters.Octopus) { wantPitch = up * (Kind == SeaMonsters.Whale ? 9f : 14f) + rock * 2.5f; wantRoll = rock * 6f; want = Rest[Kind] + up * 0.5f * step; }
					if (Time.time > wakeAt) { wakeAt = Time.time + 1.4f; SeaModels.Splash(At(Lengths[Kind] * 0.32f, Lengths[Kind] * 0.09f * Mathf.Sign(rock)), 1.2f * Wet[Kind]); }
					break;
				}
				case St.Bite:
				{
					float t = StateAge;
					P = Vector2.MoveTowards(P, edge + outward * Stand, step * dt);
					lunge = t < BiteAt ? Smooth(t / BiteAt) : 1f - Smooth((t - BiteAt - 0.15f) / 0.9f);
					grip = 1f;
					if (Kind != SeaMonsters.Octopus) { wantPitch = t < BiteAt * 0.7f ? 17f : Mathf.Lerp(-7f, 0f, (t - BiteAt) / 1.2f); want = Rest[Kind] + (t < BiteAt * 0.7f ? step : 0f); }
					if (!bit && t >= BiteAt)
					{
						bit = true;
						BigSplash(1f);
						Vector3 at = Shape.World(edge, 0f);
						Kraken.Sounds.Play(Kraken.Sounds.Shark, "er_biteRaft", at);
						if (bitten > 0) Kraken.Sounds.Play(Kraken.Sounds.Manager, "er_BlockBreak", at);
						SeaModels.Splash(at, 4f);
					}
					if (t >= BiteTime) Go(St.Circle);
					break;
				}
				case St.Leave:
				{
					Vector2 o;
					Shape.Point(Shape.Along(P, ring), ring, out o);
					Swim(P + o * 20f * step, wantSpeed * 1.5f, dt);
					want = StateAge < 1.5f ? Rest[Kind] : -Mathf.Lerp(0f, Deep[Kind] * 1.2f, Smooth((StateAge - 1.5f) / (LeaveTime - 2f)));
					wantPitch = StateAge > 1.5f ? -22f : 0f;
					if (!splashedOut && StateAge > 2.4f) { splashedOut = true; BigSplash(1f); }
					if (StateAge > LeaveTime) { End(); return; }
					break;
				}
				case St.Die:
				{
					float t = StateAge;
					// (off the raft, over on its back, a last float, then down)
					Vector2 o;
					Shape.Point(Shape.Along(P, ring), ring, out o);
					if (Shape.Distance(P) < Stand + 3f * step) P += o * 1.4f * step * dt;
					wantRoll = Kind == SeaMonsters.Octopus ? 35f : 165f;
					wantPitch = t > 5f ? -25f : 0f;
					want = t < 4.5f ? Rest[Kind] - 0.2f : Rest[Kind] - Smooth((t - 4.5f) / (DieTime - 4.5f)) * Deep[Kind] * 1.25f;
					if (!splashedOut && t > 0.8f) { splashedOut = true; BigSplash(1f); }
					if (t > DieTime) { End(); return; }
					break;
				}
			}
			float quick = State == St.Bite ? 14f : State == St.Arrive ? 6f : 2f;
			height = Mathf.Lerp(height, want, 1f - Mathf.Exp(-quick * dt));
			pitch = Mathf.Lerp(pitch, wantPitch, 1f - Mathf.Exp(-(State == St.Bite ? 7f : 3f) * dt));
			roll = Mathf.Lerp(roll, wantRoll, 1f - Mathf.Exp(-(State == St.Die ? 1.3f : 4f) * dt));
			// (eased: killed or sent off in the middle of a lunge it doesn't jump back)
			reach = Mathf.MoveTowards(reach, lunge * (Kind == SeaMonsters.Whale ? 4.5f : Kind == SeaMonsters.Megalodon ? 4f : 3f), (State == St.Bite ? 60f : 6f) * dt);
			if (octopus != null)
			{
				Vector3 e = Shape.Pivot.TransformPoint(new Vector3(edge.x, FloorAt.y, edge.y));
				float least, most;
				Shape.Room(edge, new Vector2(-outward.y, outward.x), out least, out most);
				octopus.Move(speed / SwimSpeed[Kind], State == St.Die ? 0f : grip, State == St.Bite ? Smooth((StateAge - 0.25f) / 0.6f) : 0f, State == St.Die ? Smooth(StateAge / 3f) : 0f, e, flinch, Need > 0 ? Hits / (float)Need : 0f, least, most);
			}
			else if (State != St.Hold && !Over && speed > 1f && Time.time > wakeAt)
			{
				wakeAt = Time.time + 0.45f;
				SeaModels.Splash(At(Lengths[Kind] * 0.3f, 0f), 0.9f * Wet[Kind]);
			}
			if (blow != null && !Over && State != St.Arrive && Time.time > spoutAt)
			{
				spoutAt = Time.time + 9f;
				try { blow.Play(true); } catch { }
			}
			Place();
			if (!Over && State != St.Arrive) SeaMonsterHud.Show(SeaMonsters.Names[Kind], Hits, Need);
		}

		float reach;

		/// <summary>Swims toward a point: turns its nose that way, never faster than its kind.</summary>
		void Swim(Vector2 goal, float most, float dt)
		{
			Vector2 d = goal - P;
			float far = d.magnitude;
			speed = Mathf.MoveTowards(speed, Mathf.Min(most, far), SwimSpeed[Kind] * 0.6f * dt);
			if (far < 0.01f) return;
			float to = Yaw(d);
			// (turning about close to the raft: by the open sea, its length would sweep over the floors the other way)
			if (Mathf.Abs(Mathf.DeltaAngle(heading, to)) > 100f && Shape.Distance(P) < Length * 0.8f)
			{
				Vector2 o;
				Shape.Point(Shape.Along(P, Margin), Margin, out o);
				to = Yaw(o);
			}
			heading = Mathf.MoveTowardsAngle(heading, to, Turn[Kind] * dt);
			Vector2 way = Vector2.Lerp(Forward, d / far, 0.55f);
			P += (way.sqrMagnitude > 0.01f ? way.normalized : d / far) * Mathf.Min(speed * dt, far);
		}

		void Place()
		{
			Vector2 at = P + Forward * reach;
			Vector3 w = Shape.World(at, 0f);
			float wave = SeaModels.Wave(w);
			w.y = wave * 0.3f + height + Mathf.Sin(Time.time * 0.8f + Number) * 0.07f * Step[Kind];
			transform.position = w;
			float shake = flinch > 0f ? Mathf.Sin(Time.time * 34f) * flinch * 1.6f : 0f;
			transform.rotation = Quaternion.Euler(0f, Shape.Pivot.eulerAngles.y + heading + shake * 0.5f, 0f) * Quaternion.Euler(-pitch, 0f, roll + shake);
		}

		/// <summary>A place on the sea by its body: ahead along it, to the right.</summary>
		Vector3 At(float ahead, float right)
		{
			Vector3 p = transform.position + Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * new Vector3(right, 0f, ahead);
			p.y = SeaModels.Wave(p);
			return p;
		}

		void BigSplash(float k)
		{
			if (Kind == SeaMonsters.Octopus) { for (int i = 0; i < 5; i++) SeaModels.Splash(At(14f * Mathf.Cos(i * 1.257f), 14f * Mathf.Sin(i * 1.257f)), 4f * Wet[Kind] * k); return; }
			SeaModels.Splash(At(Lengths[Kind] * 0.35f, 0f), 4f * Wet[Kind] * k);
			SeaModels.Splash(At(0f, 0f), 5f * Wet[Kind] * k);
			SeaModels.Splash(At(-Lengths[Kind] * 0.3f, 0f), 3f * Wet[Kind] * k);
		}

		#region What a hit can reach

		static readonly List<Vector4> spheres = new List<Vector4>();

		/// <summary>Its body as balls (world place, radius).</summary>
		internal List<Vector4> Spheres()
		{
			spheres.Clear();
			if (octopus != null) { octopus.Spheres(spheres); return spheres; }
			float[] z = { -0.38f, -0.25f, -0.12f, 0.02f, 0.15f, 0.28f, 0.4f, 0.47f }, r = { 0.35f, 0.55f, 0.85f, 1f, 1f, 0.95f, 0.75f, 0.55f };
			float thick = Lengths[Kind] * (Kind == SeaMonsters.Whale ? 0.11f : 0.1f);
			for (int i = 0; i < z.Length; i++)
			{
				Vector3 p = transform.TransformPoint(new Vector3(0f, 0f, z[i] * Lengths[Kind]));
				spheres.Add(new Vector4(p.x, p.y, p.z, r[i] * thick));
			}
			return spheres;
		}

		/// <summary>Whether a swing from origin along dir reaches it.</summary>
		public bool Reaches(Vector3 origin, Vector3 dir, float range, out Vector3 at)
		{
			return SeaModels.Reaches(Spheres(), origin, dir, range, out at);
		}

		/// <summary>Whether a shot that flew from a to b went into it.</summary>
		public bool Touched(Vector3 a, Vector3 b, out Vector3 at)
		{
			return SeaModels.Touched(Spheres(), a, b, out at);
		}

		#endregion

		/// <summary>Tests: the Raft model's animator words and bones, for the look of the bite.</summary>
		internal string Describe()
		{
			if (animators == null) return "octopus";
			return string.Join("; ", animators.Where(a => a != null).Select(a => a.name + ": " + string.Join(",", a.parameters.Select(p => p.name + "(" + p.type + ")").ToArray())).ToArray()) +
				" | size " + size.ToString("F1") + " | bones " + string.Join(",", body.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.bones).Where(b => b != null).Select(b => b.name).Distinct().Take(60).ToArray());
		}

		void End() { SeaMonsters.Ended(this); Destroy(gameObject); }

		void OnDestroy() { SeaMonsters.Ended(this); SeaMonsterHud.Hide(); }
	}

	/// <summary>The giant octopus: a head some 45 m high with a bag behind it, two golden eyes, and eight arms of 95 m with
	/// suckers. The front ones come down on the raft's edge with their tips while it holds on - so they are what a spear reaches.</summary>
	public class SeaOctopus : MonoBehaviour
	{
		// (its shape is drawn in units of ten metres: Size makes metres of them)
		const float Size = 10f, ArmLength = 9.5f;
		const int Rings = 48, Corners = 14;
		readonly List<SeaModels.Tube> arms = new List<SeaModels.Tube>();
		readonly float[] angles = new float[8], phases = new float[8], shares = new float[Rings], lifts = new float[8];
		readonly Vector3[] held = new Vector3[Rings], path = new Vector3[7];
		Transform bag;
		Material skin, armSkin;
		bool skinDone, armDone;
		float trail, gripNow, red, torn;

		static readonly Color dark = new Color(0.36f, 0.09f, 0.07f), mid = new Color(0.72f, 0.24f, 0.13f), light = new Color(0.86f, 0.47f, 0.28f), pale = new Color(0.95f, 0.78f, 0.66f);

		static Color Spots(float u, float v)
		{
			float a = SeaModels.Blotch(u, v, 5f, 3.1f), b = SeaModels.Blotch(u, v, 14f, 8.4f), c = SeaModels.Blotch(u, v, 70f, 5.7f);
			Color k = Color.Lerp(mid, dark, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.7f, a)));
			k = Color.Lerp(k, light, Mathf.SmoothStep(0f, 0.85f, Mathf.InverseLerp(0.62f, 0.78f, b)));
			// (fine warts: seen from the raft its skin fills the view)
			return Color.Lerp(k, dark, 0.45f * Mathf.InverseLerp(0.55f, 0.75f, c));
		}

		static Color BagSkin(float u, float v) { return Color.Lerp(Spots(u, v), pale, Mathf.InverseLerp(0.75f, 1f, v) * 0.6f); }

		static Color ArmSkin(float u, float v)
		{
			if (v < 0.62f) return Spots(u, v);
			// (the underside: pale, one row of suckers on each side of its middle)
			float du = (u - 0.5f) / 0.42f, dv = (v - 0.83f) / 0.13f, q = Mathf.Sqrt(du * du + dv * dv);
			if (q < 0.35f) return new Color(0.55f, 0.25f, 0.24f);
			return q < 0.95f ? new Color(1f, 0.9f, 0.82f) : q < 1.1f ? new Color(0.72f, 0.42f, 0.36f) : Color.Lerp(Spots(u, 0.62f), pale, Mathf.InverseLerp(0.62f, 0.7f, v));
		}

		public void Build()
		{
			// (a small skin at once, the fine one when a worker thread has painted it: a second or two, still deep under water)
			skin = new Material(SeaModels.Painted("OctopusSkin", 128, 64, 0.55f, BagSkin));
			armSkin = new Material(SeaModels.Painted("OctopusArm", 64, 64, 0.5f, ArmSkin));

			// Head and bag, the bag up and back
			float[] z = { -5.1f, -5.05f, -4.9f, -4.5f, -4.1f, -3.6f, -3f, -2.4f, -1.8f, -1.3f, -0.9f, -0.35f, 0.25f, 0.8f, 1.25f, 1.45f, 1.5f };
			float[] r = { 0.05f, 0.32f, 0.65f, 1.12f, 1.46f, 1.7f, 1.86f, 1.82f, 1.6f, 1.34f, 1.16f, 1.12f, 1.22f, 1.12f, 0.75f, 0.4f, 0.1f };
			bag = new GameObject("Bag").transform;
			bag.SetParent(transform, false);
			bag.localPosition = new Vector3(0f, 0.75f, 0.2f) * Size;
			bag.localRotation = Quaternion.Euler(42f, 0f, 0f);
			SeaModels.Part(bag, "Head", SeaModels.Shared("OctopusHead", () => SeaModels.Turned(z, r, 40, 1f, 0.95f)), skin, Vector3.zero);
			Mesh ball = SeaModels.Shared("Ball", () => Ball(18, 26));
			Material gold = SeaModels.Plain("OctopusEye", new Color(0.93f, 0.72f, 0.22f), 0.85f), black = SeaModels.Plain("Black", new Color(0.02f, 0.02f, 0.02f), 0.9f);
			for (int k = -1; k <= 1; k += 2)
			{
				Transform lid = SeaModels.Part(bag, "Lid", ball, skin, new Vector3(0.88f * k, 0.72f, 0.1f));
				lid.localScale = Vector3.one * 0.56f;
				Transform eye = SeaModels.Part(bag, "Eye", ball, gold, new Vector3(0.98f * k, 0.8f, 0.44f));
				eye.localScale = Vector3.one * 0.44f;
				// (looking ahead and to its side, level whatever the bag's tilt)
				Quaternion look = Quaternion.Inverse(bag.localRotation) * Quaternion.Euler(0f, 22f * k, 0f);
				Transform pupil = SeaModels.Part(bag, "Pupil", ball, black, eye.localPosition + look * Vector3.forward * 0.36f, look);
				pupil.localScale = new Vector3(0.3f, 0.09f, 0.12f);
			}

			// (more rings toward the tip: that is what lies on the raft, close to the eyes)
			var radii = new float[Rings];
			var at = new float[Rings];
			for (int i = 0; i < Rings; i++)
			{
				shares[i] = 1f - Mathf.Pow(1f - i / (float)(Rings - 1), 1.7f);
				at[i] = shares[i] * ArmLength * Size;
				radii[i] = Size * Mathf.Lerp(0.56f, 0.011f, Mathf.Pow(shares[i], 0.74f));
			}
			radii[Rings - 3] *= 0.9f;
			radii[Rings - 2] *= 0.6f;
			radii[Rings - 1] = 0.01f;
			for (int i = 0; i < 8; i++)
			{
				angles[i] = 22.5f + 45f * i;
				phases[i] = i * 1.9f;
				arms.Add(new SeaModels.Tube(transform, "Arm" + i, radii, at, Corners, armSkin));
			}
			Move(0f, 0f, 0f, 0f, transform.position, 0f, 0f, -1f, 1f);
		}

		static Mesh Ball(int rings, int around)
		{
			var z = new float[rings + 1];
			var r = new float[rings + 1];
			for (int i = 0; i <= rings; i++) { float a = Mathf.PI * i / rings; z[i] = -Mathf.Cos(a); r[i] = Mathf.Max(0.002f, Mathf.Sin(a)); }
			return SeaModels.Turned(z, r, around);
		}

		static void Fine(Material m, string name, int w, int h, Func<float, float, Color> paint, ref bool done)
		{
			if (done) return;
			Texture2D t = SeaModels.PaintedLater(name, w, h, paint);
			if (t == null) return;
			m.mainTexture = t;
			done = true;
		}

		/// <summary>One frame: speed 0..1, grip 0..1 the front arms' tips on the raft's edge (a world place; the raft goes on from it to
		/// least and most metres, to its left and right), pull 0..1 they are torn back, limp 0..1 dying.</summary>
		public void Move(float speed, float grip, float pull, float limp, Vector3 edge, float flinch, float hurt, float least, float most)
		{
			float T = Time.time, dt = Mathf.Min(Time.deltaTime, 0.1f);
			if (!skinDone) Fine(skin, "OctopusSkinFine", 1024, 512, BagSkin, ref skinDone);
			if (!armDone) Fine(armSkin, "OctopusArmFine", 512, 512, ArmSkin, ref armDone);
			trail = Mathf.MoveTowards(trail, Mathf.Clamp01(speed), dt * 0.6f);
			gripNow = Mathf.MoveTowards(gripNow, grip, dt * 0.8f);
			// (torn back they stay so while they let go: not once more onto the deck)
			torn = gripNow <= 0f ? 0f : Mathf.Max(torn, pull);
			pull = torn;
			float breath = 1f + Mathf.Sin(T * 1.1f) * 0.03f * (1f - limp);
			bag.localScale = new Vector3(breath, breath, 2f - breath) * Size * (1f - 0.12f * limp);
			red = Mathf.MoveTowards(red, Mathf.Max(flinch, hurt * 0.45f), dt * 4f);
			Color c = Color.Lerp(Color.Lerp(Color.white, new Color(1f, 0.42f, 0.36f), red), new Color(0.8f, 0.8f, 0.85f), limp);
			skin.color = c; armSkin.color = c;
			Vector3 e = transform.InverseTransformPoint(edge);
			for (int i = 0; i < 8; i++)
			{
				SeaModels.Tube arm = arms[i];
				float a0 = angles[i] * Mathf.Deg2Rad, ph = phases[i];
				Vector3 dir0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
				int front = i == 0 || i == 7 ? 1 : i == 1 || i == 6 ? 2 : 0;
				float side = Mathf.Sign(dir0.x), x = side * (front == 1 ? 1.1f : 3.1f);
				// (a small raft has room for the inner two only: the outer two rise over it instead)
				bool room = front == 1 || (front == 2 && x > least + 0.4f && x < most - 0.4f);
				if (front == 1) x = most - least < 0.9f ? (least + most) / 2f : Mathf.Clamp(x, least + 0.45f, most - 0.45f);
				float g = front > 0 && room ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(gripNow * 1.25f - (front - 1) * 0.2f)) : 0f;
				lifts[i] = Mathf.MoveTowards(lifts[i], front == 2 && !room ? gripNow * 1.6f : 0f, dt * 0.8f);
				if (g > 0f)
				{
					// (metres here. The inner two low and apart: its eyes look over them)
					Vector3 lip = new Vector3(e.x + x, e.y + 0.42f, e.z), down = new Vector3(0f, -9f, -8f) * pull;
					float over = front == 1 ? 2.4f : 1.7f;
					path[0] = dir0 * 8.5f + Vector3.up * -2.5f;
					float sway = 1.5f * Mathf.Sin(T * 0.6f + ph);
					path[1] = front == 1 ? Vector3.Lerp(dir0 * 16f, lip, 0.45f) + Vector3.up * (5.5f + sway) : Vector3.Lerp(dir0 * 15f, lip, 0.18f) + Vector3.up * (19f + sway);
					path[2] = lip + (front == 1 ? new Vector3(side, 6f, -9f) : new Vector3(side * 6f, 19f + sway, -13f)) + down * 0.6f;
					path[3] = lip + new Vector3(0f, 0.25f, -0.35f) + down;
					path[4] = lip + new Vector3(0.1f * Mathf.Sin(T * 1.1f + ph), -0.1f, 1f) + down;
					path[5] = lip + new Vector3(0.25f * Mathf.Sin(T * 0.9f + ph), -0.2f, over) + down;
					path[6] = lip + new Vector3(x * 0.12f + 0.25f * Mathf.Sin(T * 1.6f + ph), 0.15f + 0.2f * Mathf.Sin(T * 2.1f + ph), over + 0.8f) + down;
					SeaModels.Spread(path, shares, held);
				}
				for (int k = 0; k < Rings; k++)
				{
					float s = shares[k];
					float a = a0 + 0.38f * Mathf.Sin(T * 0.45f + ph + s * 3.2f) * s * (1f - limp);
					float outw = 0.85f + ArmLength * 0.62f * s * (1f - 0.22f * s) - 1.3f * Mathf.SmoothStep(0f, 1f, (s - 0.78f) / 0.22f) * (1f - limp);
					float lift = (1.7f + lifts[i] + 0.9f * Mathf.Sin(T * 0.5f + ph * 1.3f)) * (1f - limp) * (1f - 0.55f * trail);
					float y = -0.25f - 0.95f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, s * 1.7f)) + lift * Mathf.SmoothStep(0f, 1f, (s - 0.5f) / 0.45f) - 2.6f * limp * s;
					Vector3 p = new Vector3(Mathf.Sin(a) * outw * (1f - 0.35f * trail * s), y, Mathf.Cos(a) * outw - trail * 3.2f * Mathf.Pow(s, 1.3f)) * Size;
					arm.Pts[k] = g > 0f ? Vector3.Lerp(p, held[k], g) : p;
				}
				arm.Shape((Vector3.down * 1.4f - dir0 * 0.5f).normalized, g);
			}
		}

		internal void Spheres(List<Vector4> list)
		{
			float[] z = { 0.7f, -0.6f, -2f, -3.3f, -4.4f }, r = { 1.1f, 1.15f, 1.65f, 1.75f, 1.05f };
			for (int i = 0; i < z.Length; i++) { Vector3 p = bag.TransformPoint(new Vector3(0f, 0f, z[i])); list.Add(new Vector4(p.x, p.y, p.z, r[i] * Size)); }
			foreach (SeaModels.Tube arm in arms)
				for (int k = 1; k < Rings; k++)
				{
					Vector3 p = transform.TransformPoint(arm.Pts[k]);
					if (p.y > -0.4f) list.Add(new Vector4(p.x, p.y, p.z, arm.R[k] + 0.12f));
				}
		}

		void OnDestroy()
		{
			foreach (SeaModels.Tube a in arms) a.Gone();
			if (skin != null) Destroy(skin);
			if (armSkin != null) Destroy(armSkin);
		}
	}

	/// <summary>The monster's name and the hits it has had, at the top of the screen while it is out.</summary>
	static class SeaMonsterHud
	{
		static Canvas canvas;
		static Text text;
		static RectTransform fill;
		static float shownAt;
		static string last, lastName;
		static int lastHits, lastNeed;

		public static void Show(string name, int hits, int need)
		{
			if (canvas == null) Build();
			shownAt = Time.unscaledTime;
			if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
			if (name == lastName && hits == lastHits && need == lastNeed) return;
			lastName = name; lastHits = hits; lastNeed = need;
			string s = name.Substring(0, 1).ToUpperInvariant() + name.Substring(1) + "   " + Mathf.Min(hits, need) + " / " + need + " hits";
			if (s != last) { last = s; text.text = s; fill.anchorMax = new Vector2(Mathf.Clamp01(1f - hits / (float)Mathf.Max(1, need)), 1f); }
		}

		public static string Shown { get { return canvas != null && canvas.gameObject.activeSelf ? last : null; } }

		public static void Hide() { if (canvas != null) canvas.gameObject.SetActive(false); }

		public static void Tick() { if (canvas != null && canvas.gameObject.activeSelf && Time.unscaledTime - shownAt > 0.5f) Hide(); }

		static void Build()
		{
			canvas = UIKit.CreateCanvas("CI_SeaMonsterHud", 380);
			UnityEngine.Object.DontDestroyOnLoad(canvas.gameObject);
			GraphicRaycaster ray = canvas.GetComponent<GraphicRaycaster>();
			if (ray != null) ray.enabled = false;
			var bar = new GameObject("Bar", typeof(RectTransform)).GetComponent<RectTransform>();
			bar.SetParent(canvas.transform, false);
			UIKit.Anchor(bar, new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(340f, 12f));
			Image back = bar.gameObject.AddComponent<Image>();
			back.color = new Color(0.1f, 0.05f, 0.03f, 0.75f);
			back.raycastTarget = false;
			fill = new GameObject("Fill", typeof(RectTransform)).GetComponent<RectTransform>();
			fill.SetParent(bar, false);
			fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = new Vector2(2f, 2f); fill.offsetMax = new Vector2(-2f, -2f);
			Image f = fill.gameObject.AddComponent<Image>();
			f.color = new Color(0.8f, 0.22f, 0.15f, 0.95f);
			f.raycastTarget = false;
			text = UIKit.Label((RectTransform)canvas.transform, "", 22, new Color(1f, 0.93f, 0.8f), TextAnchor.MiddleCenter, FontStyle.Bold, "Name");
			UIKit.Anchor(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(600f, 30f));
			text.raycastTarget = false;
			Outline o = text.gameObject.AddComponent<Outline>();
			o.effectColor = new Color(0.1f, 0.05f, 0.02f, 0.9f);
			o.effectDistance = new Vector2(1.5f, -1.5f);
			last = null;
		}
	}

	/// <summary>A local player's melee swing (weapons and spears) that reaches the sea monster counts as a hit.</summary>
	[HarmonyPatch(typeof(MeleeWeapon), "OnMeleeHit")]
	static class SeaMonsterMeleePatch
	{
		static void Prefix(MeleeWeapon __instance)
		{
			try
			{
				if (!SeaMonsters.Active && !SeaVisitors.CanHit) return;
				Network_Player p = Traverse.Create(__instance).Field("playerNetwork").GetValue<Network_Player>();
				if (p == null || !p.IsLocalPlayer || p.CameraTransform == null) return;
				float range = 2f;
				try { range = Traverse.Create(__instance).Field("attackRange").GetValue<float>(); } catch { }
				SeaMonsters.TryHit(p.CameraTransform.position, p.CameraTransform.forward, range + 1.5f);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [sea monster] hit: " + e.Message); }
		}
	}

	/// <summary>An arrow or stone the local player shoots or throws (colliderEnabled: only on the shooter's machine) is watched on its way.</summary>
	[HarmonyPatch(typeof(Throwable_Object), "Initialize")]
	static class SeaMonsterThrowPatch
	{
		// (before it runs: Raft turns colliderEnabled on inside for some arrows on the other machines too, and each would count the hit)
		static void Prefix(Throwable_Object __instance, bool colliderEnabled)
		{
			try { if (colliderEnabled && (SeaMonsters.Active || SeaVisitors.CanHit)) SeaMonsters.Thrown(__instance); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [sea monster] shot: " + e.Message); }
		}
	}
}
