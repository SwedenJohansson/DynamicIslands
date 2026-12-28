using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using SeaMon = DynamicIslands.Editor.SeaMonsters;

namespace DynamicIslands
{
	/// <summary>Tests of the world options Giant sea monsters (SeaMonsters), the sea visitors, Penguins to Sea serpent (SeaVisitors) and
	/// A level every 5 days (DayLevels).</summary>
	public static partial class DevTests
	{
		static void SeaSnap(string name, Vector3 from, Vector3 look, List<IEnumerator> into) { into.Add(PlayPicture(name, from, look)); }

		static IEnumerator SeaUntil(Func<bool> what, float most) { for (float t = Time.time + most; Time.time < t && !what();) yield return null; }

		static int SeaFloors { get { return StormSeas.Foundations().Count(b => b != null); } }

		/// <summary>Whether all floors still hang together.</summary>
		static bool SeaOnePiece()
		{
			var grid = StormSeas.Grid(StormSeas.Foundations());
			if (grid.Count == 0) return false;
			var seen = new HashSet<Vector2Int>();
			var todo = new Stack<Vector2Int>();
			todo.Push(grid.Keys.First());
			while (todo.Count > 0)
			{
				Vector2Int c = todo.Pop();
				if (!grid.ContainsKey(c) || !seen.Add(c)) continue;
				foreach (Vector2Int s in StormSeas.Sides) todo.Push(c + s);
			}
			return seen.Count == grid.Count;
		}

		#region Giant sea monsters

		[ConsoleCommand(name: "CISeaRules", docs: "Dev, world (host, single player): Giant sea monsters - its option lists; the days between attacks (7-10, 6-9, then 5-8) and the turns of the three over many worlds; not before its day, not at night, then it comes by itself; what is saved; the option off sends it away")]
		public static void SeaRulesCommand() { StartTest(SeaRulesRoutine()); }

		static IEnumerator SeaRulesRoutine()
		{
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail("sea rules: host, in a world"); yield break; }
			bool ok = true;
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			var sent = new List<IslandNetMessage>();
			SeaMon.Reset();
			try
			{
				string[] five = new[] { WorldOptions.SeaMonsters, WorldOptions.DayLevels }.Concat(SeaVisitors.Options).ToArray();
				Check(ref ok, five.All(o => WorldOptions.Offered.Contains(o)) && WorldOptions.Labels.Length == WorldOptions.All.Length && WorldOptions.Hints.Length == WorldOptions.All.Length && WorldOptions.Shorts.Length == WorldOptions.All.Length,
					"the ten new options are offered, with a label, a hint and a short text each: " + string.Join(", ", five.Select(o => WorldOptions.Labels[Array.IndexOf(WorldOptions.All, o)]).ToArray()));

				var gaps = new[] { new int[20], new int[20], new int[20] };
				bool turns = true, mix = true;
				for (int w = 1; w <= 3000; w++)
				{
					int seed = w * 7919;
					for (int n = 0; n < 9; n++) gaps[Mathf.Min(n, 2)][SeaMon.Gap(seed, n)]++;
					int[] k = Enumerable.Range(0, 9).Select(n => SeaMon.KindFor(seed, n)).ToArray();
					for (int n = 1; n < 9; n++) if (k[n] == k[n - 1]) mix = false;
					for (int r = 0; r < 3; r++) if (k.Skip(r * 3).Take(3).Distinct().Count() != 3) turns = false;
				}
				Func<int[], string> range = g => string.Join(" ", Enumerable.Range(0, 20).Where(d => g[d] > 0).Select(d => d + ":" + g[d]).ToArray());
				Func<int[], int, int, bool> only = (g, lo, hi) => Enumerable.Range(0, 20).All(d => (g[d] > 0) == (d >= lo && d <= hi));
				Check(ref ok, only(gaps[0], 7, 10) && only(gaps[1], 6, 9) && only(gaps[2], 5, 8), "days to the 1st attack " + range(gaps[0]) + " | 2nd " + range(gaps[1]) + " | later " + range(gaps[2]));
				Check(ref ok, turns && mix, "each of the three once in every three attacks: " + turns + ", never the same twice in a row: " + mix);

				// By itself: rolled when the option comes on, not before its day, not at night, then by day
				NightDanger.TestNight = false;
				SeaMon.TestDay = 20; SeaMon.TestWait = 0.5f;
				IslandNetwork.Loopback = sent.Add;
				WorldOptions.Set(new HashSet<string>(optionsBefore) { WorldOptions.SeaMonsters });
				yield return SeaUntil(() => SeaMon.NextDay >= 0, 10f);
				int first = SeaMon.NextDay;
				Check(ref ok, first >= 27 && first <= 30, "switched on on day 20: the first attack on day " + first);
				Log("land near: " + (Kraken.NearIsland() ?? "none"));
				SeaMon.TestDay = first - 1;
				yield return KrakenWait(4f);
				Check(ref ok, !SeaMon.Active, "none the day before");
				NightDanger.TestNight = true; SeaMon.TestDay = first;
				yield return KrakenWait(7f);
				Check(ref ok, !SeaMon.Active, "none at night on its day");
				NightDanger.TestNight = false;
				yield return SeaUntil(() => SeaMon.Active, 15f);
				SeaBeast b = SeaMon.Current;
				Check(ref ok, SeaMon.Active, "it comes by itself on its day");
				if (b == null) yield break;
				var shape = new RaftShape();
				shape.Refresh(true);
				float away = shape.Distance(b.P);
				Check(ref ok, b.Kind == SeaMon.KindFor(WorldOptions.Seed, 0) && Mathf.Abs(away - SeaMon.SpawnAway[b.Kind]) < 15f, "a " + SeaMon.Names[b.Kind] + ", " + away.ToString("F0") + " m from the raft");
				Check(ref ok, SeaMon.NextDay >= first + 6 && SeaMon.NextDay <= first + 9, "the second attack is set for day " + SeaMon.NextDay);
				Check(ref ok, sent.Any(m => m.Kind == IslandNetMessage.SeaMonster && m.Name == "come"), "every player was told");
				// Saved and read again
				string line = SeaMon.WriteLines().FirstOrDefault() ?? "";
				int next = SeaMon.NextDay;
				SeaMon.NextDay = -1; SeaMon.Attacks = 0;
				bool read = line.StartsWith("@seamonster=") && WorldOptions.ReadLine("seamonster", line.Substring(12));
				Check(ref ok, read && SeaMon.NextDay == next && SeaMon.Attacks == 1, "saved with the world and read back: " + line);
				// Off
				WorldOptions.Set(optionsBefore.Where(o => o != WorldOptions.SeaMonsters));
				yield return KrakenWait(2f);
				Check(ref ok, !SeaMon.Active && SeaMon.NextDay < 0, "the option off: it dives away, no day kept");
				yield return SeaUntil(() => SeaMon.Current == null, 18f);
				yield return null;	// (Unity takes the object away at the end of the frame)
				Check(ref ok, SeaMon.Current == null && GameObject.Find("CI_SeaMonster") == null, "and it is gone from the sea");
			}
			finally
			{
				IslandNetwork.Loopback = null;
				NightDanger.TestNight = null;
				SeaMon.Reset();
				WorldOptions.Set(optionsBefore);
			}
			if (ok) Log("PASS: sea rules"); else Fail("sea rules");
		}

		/// <summary>One shot of Raft's own bow at a place: the way a player's release of the button does it (ThrowableComponent.StartThrow).</summary>
		static IEnumerator SeaShoot(Network_Player me, Func<Vector3> at)
		{
			ThrowableComponent_Bow bow = me.GetComponentsInChildren<ThrowableComponent_Bow>(false).FirstOrDefault();
			if (bow == null) { Log("  (no bow in hand)"); yield break; }
			Traverse t = Traverse.Create(bow);
			Item_Base ammo = ItemManager.GetItemByName("Arrow_Stone");
			if (GrCount(me, "Arrow_Stone") < 1) { Log("  (no arrow in the bag: " + string.Join(", ", me.Inventory.allSlots.Where(x => x != null && !x.IsEmpty).Select(x => x.itemInstance.UniqueName + " " + x.itemInstance.Amount).ToArray()) + ")"); me.Inventory.AddItem("Arrow_Stone", 20); yield return null; Log("  (after 20 more: " + GrCount(me, "Arrow_Stone") + ")"); }
			t.Field("currentAmmo").SetValue(ammo);
			var go = (IEnumerator)AccessTools.Method(typeof(ThrowableComponent), "StartThrow").Invoke(bow, new object[] { 0f, 1f });
			// (as a player does: ahead of a target that moves, by its way over the arrow's flight)
			Vector3 was = at();
			float since = Time.time;
			yield return new WaitForSeconds(0.3f);
			Vector3 moves = (at() - was) / Mathf.Max(0.05f, Time.time - since);
			int before = SeaMon.OnTheWay.Count();
			LookAt(me, SeaAim(me.CameraTransform.position, at(), moves));
			// (Raft's own look keeps its angles and turns the camera itself: two frames until it points there)
			for (int i = 0; i < 3; i++) { yield return null; LookAt(me, SeaAim(me.CameraTransform.position, at(), moves)); }
			bow.StartCoroutine(go);
			Throwable_Object arrow = null;
			for (int i = 0; i < 6; i++)
			{
				LookAt(me, SeaAim(me.CameraTransform.position, at(), moves));
				yield return null;
				if (arrow == null) arrow = SeaMon.OnTheWay.LastOrDefault();
			}
			Rigidbody body = arrow != null ? arrow.GetComponentInChildren<Rigidbody>() : null;
			float speed = body != null ? body.velocity.magnitude : 0f;
			if (speed > 5f) seaArrowSpeed = speed;
			float off = body != null && speed > 5f ? Vector3.Angle(body.velocity, SeaAim(me.CameraTransform.position, at(), moves) - me.CameraTransform.position) : -1f;
			Log("  arrow " + (arrow == null ? before + " -> none flying" : speed.ToString("F0") + " m/s") + ", target " + (at() - me.CameraTransform.position).magnitude.ToString("F0") + " m off, moving " + moves.magnitude.ToString("F1") + " m/s, " + off.ToString("F0") + " degrees off the aim");
		}

		static float seaArrowSpeed = 40f; static int seaShots;

		/// <summary>Where to look for an arrow to meet a target that moves.</summary>
		static Vector3 SeaAim(Vector3 from, Vector3 at, Vector3 moves)
		{
			Vector3 aim = at;
			for (int i = 0; i < 4; i++) { float t = (aim - from).magnitude / seaArrowSpeed; aim = at + moves * t + Vector3.up * (0.5f * Physics.gravity.magnitude * t * t); }
			return aim;
		}

		[ConsoleCommand(name: "CISeaFight", docs: "Dev, world (host, single player): one giant sea monster from its coming to its end, with pictures (play_sea_*.jpg) - CISeaFight octopus | whale | megalodon, then arrows (ten shots of Raft's bow kill it), spear (ten strikes of Raft's spear kill it) or none (it attacks three times, takes 5 floors and leaves)")]
		public static void SeaFightCommand(string[] args)
		{
			string k = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "octopus", how = args != null && args.Length > 1 ? args[1].ToLowerInvariant() : "none";
			StartTest(SeaFightRoutine(k.StartsWith("wh") ? 1 : k.StartsWith("me") ? 2 : 0, how));
		}

		static IEnumerator SeaFightRoutine(int kind, string how)
		{
			string name = "sea " + SeaMon.Names[kind] + " " + how, pic = "sea_" + new[] { "octopus", "whale", "megalodon" }[kind];
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail(name + ": host, in a world"); yield break; }
			bool ok = true;
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			var made = new List<Block>();
			Network_Player me = RAPI.GetLocalPlayer();
			if (me == null) { Fail(name + ": no player"); yield break; }
			SeaMon.Reset();
			var sent = new List<IslandNetMessage>();
			try
			{
				NightDanger.TestNight = false;
				WorldOptions.Set(new HashSet<string>(optionsBefore) { WorldOptions.SeaMonsters });
				if (!KrakenGrowRaft(me, made)) { Fail(name + ": no foundation on the raft"); yield break; }
				yield return KrakenWait(0.5f);
				if (how == "arrows") { GrHold(me, "Bow"); me.Inventory.AddItem("Arrow_Stone", 20); } // (the bow first: it goes into the slot in hand, and with an empty hotbar the arrows lay there)
				if (how == "spear") GrHold(me, "Spear_Plank");
				SeaMon.TestOpenSea = true; SeaMon.TestCircle = how == "arrows" ? 12f : 4f;
				if (how == "none") SeaMon.TestHold = 4f;
				IslandNetwork.Loopback = sent.Add;
				int floors = SeaFloors, killed = SeaMon.Killed;
				var shape = new RaftShape();
				shape.Refresh(true);
				Vector3 deck = shape.World(shape.Middle, 0f) + Vector3.up * 2.2f;
				string said = SeaMon.Bring(kind);
				SeaBeast b = SeaMon.Current;
				Check(ref ok, b != null, said);
				if (b == null) yield break;
				Log(b.Describe());
				float d0 = shape.Distance(b.P), began = Time.time;
				Check(ref ok, Mathf.Abs(d0 - SeaMon.SpawnAway[kind]) < 12f, "it comes up " + d0.ToString("F0") + " m from the raft");
				Check(ref ok, b.GetComponentsInChildren<Collider>(true).Length == 0 && b.GetComponentsInChildren<MonoBehaviour>(true).All(m => m is SeaBeast || m is SeaOctopus), "looks only: no colliders, none of Raft's scripts");
				yield return KrakenWait(new[] { 4.6f, 3.2f, 2.8f }[kind]);
				yield return PlayPicture(pic + "_comes", deck, b.transform.position + Vector3.up * (kind == 0 ? 12f : 2f));
				Check(ref ok, SeaMonsterHud.Shown == null || SeaMonsterHud.Shown.Length > 0, "hits shown: " + SeaMonsterHud.Shown);
				yield return SeaUntil(() => b == null || b.State == SeaBeast.St.Circle, 40f);
				Check(ref ok, b != null && b.State == SeaBeast.St.Circle, "it reached the raft after " + (Time.time - began).ToString("F0") + " s");
				yield return KrakenWait(1.5f);
				if (b != null)
				{
					Vector3 to = b.transform.position - deck; to.y = 0f;
					yield return PlayPicture(pic + "_circles", deck, b.transform.position + Vector3.up * (kind == 0 ? 12f : 2f));
					yield return PlayPicture(pic + "_side", b.transform.position - to.normalized * (kind == 0 ? 95f : b.Length * 0.85f) + Vector3.up * (kind == 0 ? 22f : 9f), b.transform.position + Vector3.up * (kind == 0 ? 12f : 0f));
				}
				float closest = 99f;
				if (how == "arrows")
				{
					// (ten arrows, some missing by the way it moves: shot until the ten hits are in)
					int shots = 0;
					for (; shots < 18 && SeaMon.Active; shots++)
					{
						int had = b.Hits;
						yield return SeaShoot(me, () => { if (b == null) return deck; Vector4 s = b.Spheres()[kind == 0 ? 2 : 4]; Vector3 c = new Vector3(s.x, Mathf.Max(s.y, 0.4f), s.z); return c; });
						yield return SeaUntil(() => b == null || b.Hits > had, 2.6f);
						if (shots == 4) yield return PlayPicture(pic + "_shot", deck, b.transform.position);
					}
					seaShots = shots; Log("arrows shot: " + shots);
					Check(ref ok, shots <= 18 && b != null && b.Hits == 10, "ten arrows that hit kill it (" + shots + " shot, " + (b != null ? b.Hits : -1) + " hit)");
				}
				else if (how == "spear")
				{
					yield return SeaUntil(() => b == null || b.State == SeaBeast.St.Hold, 60f);
					Check(ref ok, b != null && b.State == SeaBeast.St.Hold, "it comes for a floor at the edge");
					MeleeWeapon spear = me.GetComponentsInChildren<MeleeWeapon>(false).FirstOrDefault();
					Check(ref ok, spear != null, "a spear in hand");
					int swings = 0;
					for (; swings < 40 && SeaMon.Active && spear != null; swings++)
					{
						if (b.State != SeaBeast.St.Hold) { yield return SeaUntil(() => b == null || b.Over || b.State == SeaBeast.St.Hold, 60f); if (b == null || b.Over) break; }
						// (from the floor it comes for, a step in from the edge)
						Vector3 stand = shape.Pivot.TransformPoint(b.FloorAt) + Vector3.up * 1f;
						PlayerMove.To(me, stand);
						yield return null;
						Vector4 near = b.Spheres().OrderBy(s => (new Vector3(s.x, s.y, s.z) - me.CameraTransform.position).magnitude - s.w).First();
						closest = Mathf.Min(closest, (new Vector3(near.x, near.y, near.z) - me.CameraTransform.position).magnitude - near.w);
						if (swings == 2) yield return PlayPicture(pic + "_holds_eye", me.CameraTransform.position - me.CameraTransform.forward * 0.2f, new Vector3(near.x, near.y, near.z));
						if (swings == 3) { Vector3 o = shape.Pivot.TransformPoint(b.FloorAt); Vector3 side = Vector3.Cross(Vector3.up, (b.transform.position - o).normalized); yield return PlayPicture(pic + "_holds_side", o + side * (kind == 0 ? 50f : 34f) + Vector3.up * 12f, Vector3.Lerp(o, b.transform.position, 0.6f) + Vector3.up * (kind == 0 ? 9f : 2f)); }
						me.CameraTransform.LookAt(new Vector3(near.x, near.y, near.z));
						AccessTools.Method(typeof(MeleeWeapon), "OnMeleeHit").Invoke(spear, AccessTools.Method(typeof(MeleeWeapon), "OnMeleeHit").GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray());
						yield return KrakenWait(0.4f);
					}
					Log("spear strikes: " + swings + ", its skin " + closest.ToString("F1") + " m from the eyes at the nearest");
					Check(ref ok, swings <= 14 && b != null && b.Hits == 10, "ten spear strikes kill it (" + swings + " strikes, " + (b != null ? b.Hits : -1) + " hit)");
				}
				else
				{
					for (int n = 0; n < 3; n++)
					{
						int before = SeaFloors;
						yield return SeaUntil(() => b == null || b.State == SeaBeast.St.Hold, 60f);
						Check(ref ok, b != null && b.State == SeaBeast.St.Hold, "attack " + (n + 1) + ": it holds the edge");
						if (b == null) yield break;
						Vector3 o = shape.Pivot.TransformPoint(b.FloorAt), side = Vector3.Cross(Vector3.up, (b.transform.position - o).normalized);
						yield return KrakenWait(2f);
						if (n == 0)
						{
							yield return PlayPicture(pic + "_holds_side", o + side * (kind == 0 ? 50f : 34f) + Vector3.up * 12f, Vector3.Lerp(o, b.transform.position, 0.6f) + Vector3.up * (kind == 0 ? 9f : 2f));
							Vector3 back = (o - b.transform.position); back.y = 0f;
							yield return PlayPicture(pic + "_holds_front", o + back.normalized * 5f + Vector3.up * 1.8f, b.transform.position + Vector3.up * (kind == 0 ? 14f : 2f));
								yield return PlayPicture(pic + "_holds_tips", o + back.normalized * 3.5f + side * 3f + Vector3.up * 2.4f, o - Vector3.up * 0.2f);
								SeaJoiner(ref ok, b);
						}
						yield return SeaUntil(() => b == null || b.State == SeaBeast.St.Bite, 12f);
						yield return KrakenWait(SeaBeast.BiteAt * 0.9f);
						if (n == 0 && b != null) yield return PlayPicture(pic + "_bites", o + side * (kind == 0 ? 30f : 34f) + Vector3.up * 9f, Vector3.Lerp(o, b.transform.position, 0.4f) + Vector3.up * (kind == 0 ? 7f : 2f));
						yield return KrakenWait(1f);
						int took = before - SeaFloors;
						Check(ref ok, took == SeaMon.FloorsPer[n], "bite " + (n + 1) + " takes " + took + " floor(s)");
					}
					Check(ref ok, floors - SeaFloors == 5 && SeaOnePiece(), "five floors in all (" + floors + " -> " + SeaFloors + "), and the raft is in one piece: " + SeaOnePiece());
					yield return SeaUntil(() => b == null || b.State == SeaBeast.St.Leave, 10f);
					Check(ref ok, b != null && b.State == SeaBeast.St.Leave, "after three attacks it leaves by itself, " + (Time.time - began).ToString("F0") + " s after it came");
				}
				if (how != "none")
				{
					Check(ref ok, SeaMon.Killed == killed + 1 && b != null && b.State == SeaBeast.St.Die, "it is beaten: " + SeaMon.LastEnd);
					Check(ref ok, how != "arrows" || floors - SeaFloors <= (seaShots > 10 ? 2 : 0), "floors " + floors + " -> " + SeaFloors + (how == "arrows" ? " (none when every arrow hits, one bite at most when some miss)" : ""));
					yield return KrakenWait(3f);
					if (b != null) yield return PlayPicture(pic + "_beaten", deck, b.transform.position);
				}
				yield return SeaUntil(() => SeaMon.Current == null, 22f);
				yield return null;
				Check(ref ok, SeaMon.Current == null && GameObject.Find("CI_SeaMonster") == null && SeaMonsterHud.Shown == null, "then it is gone");
				Log("messages: " + string.Join(" ", sent.Where(m => m.Kind == IslandNetMessage.SeaMonster).GroupBy(m => m.Name).Select(g => g.Key + ":" + g.Count()).ToArray()));
			}
			finally
			{
				IslandNetwork.Loopback = null;
				NightDanger.TestNight = null;
				SeaMon.Reset();
				foreach (Block m in made) { try { if (m != null) BlockCreator.RemoveBlockNetwork(m, null, true); } catch { } }
				WorldOptions.Set(optionsBefore);
			}
			if (ok) Log("PASS: " + name); else Fail(name);
		}

		/// <summary>What a player joining now is told says where it holds the raft.</summary>
		static void SeaJoiner(ref bool ok, SeaBeast b)
		{
			IslandNetMessage m = SeaMon.Message();
			string[] f = m != null && m.Data != null ? m.Data.Split(';') : new string[0];
			Check(ref ok, m != null && m.Name == "come" && f.Length == 5 && f[3] == ((int)b.State).ToString() && f[4] == b.Side.ToString() && m.Offsets.Length == 8 && (new Vector3(m.Offsets[5], m.Offsets[6], m.Offsets[7]) - b.FloorAt).magnitude < 0.01f,
				"a player joining now is told where it is: " + (m != null ? m.Data + " " + string.Join(" ", m.Offsets.Select(x => x.ToString("F1")).ToArray()) : "nothing"));
		}

		/// <summary>A raft of 4 floors loses none, one of 6 loses two at most.</summary>
		[ConsoleCommand(name: "CISeaSmallRaft", docs: "Dev, world (host, single player): Giant sea monsters and a small raft - three bites never leave it fewer than 4 floors")]
		public static void SeaSmallRaftCommand() { StartTest(SeaSmallRaftRoutine()); }

		static IEnumerator SeaSmallRaftRoutine()
		{
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail("sea small raft: host, in a world"); yield break; }
			bool ok = true;
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			int floors = SeaFloors;
			SeaMon.Reset();
			try
			{
				NightDanger.TestNight = false;
				WorldOptions.Set(new HashSet<string>(optionsBefore) { WorldOptions.SeaMonsters });
				SeaMon.TestOpenSea = true; SeaMon.TestCircle = 1f; SeaMon.TestHold = 0.5f;
				Log(SeaMon.Bring(SeaMon.Megalodon));
				yield return SeaUntil(() => !SeaMon.Active, 170f);
				Check(ref ok, SeaMon.LastEnd.StartsWith("left after 3"), "it came, attacked and left: " + SeaMon.LastEnd);
				Check(ref ok, SeaFloors == Mathf.Max(Mathf.Min(floors, 4), floors - 5), "floors " + floors + " -> " + SeaFloors);
			}
			finally { NightDanger.TestNight = null; SeaMon.Reset(); WorldOptions.Set(optionsBefore); }
			if (ok) Log("PASS: sea small raft"); else Fail("sea small raft");
		}

		#endregion

		#region Sea visitors (Penguins to Sea serpent)

		static int SeaKind(string[] args) { return Mathf.Max(0, SeaVisitors.KindOf(args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "penguins")); }

		[ConsoleCommand(name: "CISeaTimes", docs: "Dev, world (host, single player): sea visitors - 1-3 days between visits and the turns of the eight kinds over many worlds; with the options on none on the first day, one within three, not at night, not near land, never two of a kind in a row; what is saved; the options off")]
		public static void SeaTimesCommand() { StartTest(SeaTimesRoutine()); }

		static IEnumerator SeaTimesRoutine()
		{
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail("sea times: host, in a world"); yield break; }
			bool ok = true;
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			var sent = new List<IslandNetMessage>();
			SeaVisitors.Reset();
			try
			{
				double least = 999, most = 0, sum = 0;
				int rolls = 0, badHour = 0, twice = 0;
				var turns = new int[SeaVisitors.Kinds];
				List<int> all = Enumerable.Range(0, SeaVisitors.Kinds).ToList(), two = new List<int> { 2, 5 };
				for (int w = 1; w <= 2000; w++)
				{
					int last = -1, lastTwo = -1;
					float hour = w % 24;
					for (int n = 0; n < 8; n++)
					{
						double h = SeaVisitors.Gap(w * 7919, n, hour);
						least = Math.Min(least, h); most = Math.Max(most, h); sum += h; rolls++;
						double at = (hour + h) % 24;
						if (at < 7.4 || at > 17.6) badHour++;
						int k = SeaVisitors.Pick(w * 7919, n, last, all), k2 = SeaVisitors.Pick(w * 7919, n, lastTwo, two);
						if (k == last || k2 == lastTwo || !two.Contains(k2)) twice++;
						turns[k]++;
						last = k; lastTwo = k2;
					}
				}
				Check(ref ok, least >= 24 && least < 26 && most > 70 && most <= 72, "hours between visits: " + least.ToString("F1") + " to " + most.ToString("F1") + ", " + (sum / rolls).ToString("F0") + " on average");
				Check(ref ok, badHour < rolls / 200, "due by night " + badHour + " of " + rolls);
				Check(ref ok, twice == 0 && turns.All(t => t > rolls / 8 * 0.8f), "the same twice in a row " + twice + "; each kind's visits: " + string.Join(" ", turns.Select(t => t.ToString()).ToArray()));
				Check(ref ok, SeaVisitors.Pick(5, 3, 4, new List<int> { 4 }) == 4 && SeaVisitors.Pick(5, 3, 4, new List<int>()) == -1, "one kind on: always that; none on: none");

				// The clock: six hours a second
				SeaMon.Reset();
				IslandNetwork.Loopback = sent.Add;
				NightDanger.TestNight = false;
				SeaVisitors.TestHour = 9f;
				SeaVisitors.TestLand = false;
				WorldOptions.Set(optionsBefore.Where(o => o != WorldOptions.SeaMonsters).Concat(SeaVisitors.Options));
				yield return SeaUntil(() => SeaVisitors.Left >= 0, 6f);
				double left = SeaVisitors.Left;
				Check(ref ok, left >= 24 && left <= 72 && SeaVisitors.Current == null, "all eight on: the first visit in " + left.ToString("F1") + " hours");
				string near = Kraken.NearIsland();
				Log("land near: " + (near ?? "none"));
				float gone = 0f;
				int visits = SeaVisitors.Visits;
				NightDanger.TestNight = true;
				while (gone < 84f && SeaVisitors.Left > 0) { yield return KrakenWait(1.2f); if (SeaVisitors.Left > 0) { gone += 6f; SeaVisitors.TestHour = Mathf.Repeat(9f + gone, 24f); } }
				Check(ref ok, gone >= left - 0.1f && gone < left + 6.1f, "the hours left ran out after " + gone + " of them");
				yield return KrakenWait(5f);
				Check(ref ok, SeaVisitors.Current == null && SeaVisitors.Visits == visits, "due, but none at night");
				NightDanger.TestNight = false;
				yield return SeaUntil(() => SeaVisitors.Current != null, 12f);
				SeaVisit v = SeaVisitors.Current;
				Check(ref ok, v != null, "by day they come: " + (v != null ? v.Count + " " + SeaVisitors.Names[v.Kind] : "none"));
				if (v == null) yield break;
				int kind = v.Kind;
				left = SeaVisitors.Left;
				Check(ref ok, SeaVisitors.Visits == visits + 1 && SeaVisitors.Last == kind && left >= 24 && left <= 72, "the next in " + left.ToString("F1") + " hours");
				Check(ref ok, sent.Count(m => m.Kind == IslandNetMessage.SeaVisitors && m.Name == SeaVisitors.Options[kind]) == 1, "every player was told once");
				string line = WorldOptions.WriteLines().FirstOrDefault(l => l.StartsWith("@seavisit=")) ?? "";
				SeaVisitors.Left = -1; SeaVisitors.Visits = 0; SeaVisitors.Last = -1;
				bool read = line.Length > 10 && WorldOptions.ReadLine("seavisit", line.Substring(10));
				Check(ref ok, read && Math.Abs(SeaVisitors.Left - left) < 0.02 && SeaVisitors.Visits == visits + 1 && SeaVisitors.Last == kind, "saved with the world and read back: " + line);
				// (a line from elsewhere, or broken: no error, rolled again)
				WorldOptions.ReadLine("seavisit", "x|-5|99");
				Check(ref ok, SeaVisitors.Left < 0 && SeaVisitors.Visits == 0 && SeaVisitors.Last == -1, "a broken line does nothing");
				// Off while they are here
				WorldOptions.Set(optionsBefore.Where(o => !SeaVisitors.Options.Contains(o)));
				yield return SeaUntil(() => SeaVisitors.Current == null, 30f);
				Check(ref ok, SeaVisitors.Current == null && SeaVisitors.Left < 0, "the options off: they swim off");
				yield return null;
				Check(ref ok, GameObject.Find("CI_SeaVisit_" + SeaVisitors.Options[kind]) == null, "and are gone from the sea");
				// The raft drifts up to an island while they are here
				sent.Clear();
				SeaVisitors.Bring(SeaVisitors.Penguins, true);
				yield return KrakenWait(9f);
				v = SeaVisitors.Current;
				Check(ref ok, v != null && !v.SentAway, "in open sea they stay");
				SeaVisitors.TestLand = true;
				yield return SeaUntil(() => v == null || v.SentAway, 4f);
				Check(ref ok, v != null && v.SentAway && sent.Count(m => m.Kind == IslandNetMessage.SeaVisitors && m.Name == "away") == 1, "land ahead: they swim off, every player told once");
				Check(ref ok, SeaVisitors.Bring(SeaVisitors.Penguins, true).StartsWith("None come"), "none come so near land, not by the command either");
				yield return SeaUntil(() => SeaVisitors.Current == null, 16f);
				Check(ref ok, SeaVisitors.Current == null, "and are gone");
			}
			finally { IslandNetwork.Loopback = null; NightDanger.TestNight = null; SeaVisitors.Reset(); WorldOptions.Set(optionsBefore); }
			if (ok) Log("PASS: sea times"); else Fail("sea times");
		}

		[ConsoleCommand(name: "CISeaVisitors", docs: "Dev, world (host, single player): one visit of penguins | narwhals | flyingfish | orcas | sailfish | sunfish | otters | seaserpent from start to end - CISeaVisitors <which> [full]: near the raft and never in it, come close now and then, no colliders, gone at the end (sent off after a minute; full: the whole visit, with the raft made bigger meanwhile); pictures play_sea_<which>_*.jpg")]
		public static void SeaVisitorsCommand(string[] args) { StartTest(SeaVisitorsRoutine(SeaKind(args), args != null && args.Length > 1 && args[1].StartsWith("f", StringComparison.OrdinalIgnoreCase))); }

		static IEnumerator SeaVisitorsRoutine(int kind, bool full)
		{
			string name = "sea visitors " + SeaVisitors.Names[kind], pic = "sea_" + SeaVisitors.Options[kind];
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail(name + ": host, in a world"); yield break; }
			bool ok = true, grown = false;
			var made = new List<Block>();
			SeaVisitors.Reset();
			try
			{
				SeaVisitors.TestLand = false;
				string said = SeaVisitors.Bring(kind, true);
				SeaVisit v = SeaVisitors.Of(kind);
				Check(ref ok, v != null && SeaVisitors.Current == v, said);
				if (v == null) yield break;
				int least = new[] { 5, 2, 24, 3, 3, 2, 4, 1 }[kind], most = new[] { 8, 4, 24, 4, 5, 3, 6, 1 }[kind];
				Check(ref ok, v.Count >= least && v.Count <= most, v.Count + " " + SeaVisitors.Names[kind]);
				Check(ref ok, v.GetComponentsInChildren<Collider>(true).Length == 0 && v.GetComponentsInChildren<MonoBehaviour>(true).All(m => m is SeaVisit || m is SeaCreature), "looks only: no colliders, no animal of Raft");
				var shape = new RaftShape();
				shape.Refresh(true);
				float near = 999f, far = 0f, high = -9f, low = 9f, skin = 999f, jump = 0f, began = Time.time, quiet = 0f, closeFor = 0f;
				int pics = 0;
				bool fish = kind == SeaVisitors.FlyingFish, off = false;
				float size = new[] { 2.6f, 5.5f, 2.6f, 8f, 4f, 4f, 2.8f, 9f }[kind];
				float[] when = fish ? new[] { 2f, 3.2f, 12.8f, 14f } : kind == SeaVisitors.Orcas ? new[] { 17f, 22.3f, 30.4f, 38.5f } : kind == SeaVisitors.Sunfish ? new[] { 17f, 22f, 31f, 44f } : new[] { 17f, 20.5f, 24f, 33f, 41f };
				Vector3 raftWas = shape.Pivot.position;
				var before = new List<Vector3>();
				while (v != null && Time.time - began < v.Stay + 20f)
				{
					// (the whole visit: floors built meanwhile, they go around the bigger raft without a jump)
					if (full && !grown && v.Age > v.Stay * 0.6f) { grown = true; KrakenGrowRaft(RAPI.GetLocalPlayer(), made); quiet = Time.time + 7f; Log("raft made bigger: " + SeaFloors + " floors"); yield return null; shape.Refresh(true); }
					List<Vector3> at = v.Places();
					if (!full && !off && v.Age > 62f) { off = true; v.GoAway(); }
					bool here = (v.Age > 15f || fish) && v.Age < v.Stay && !off;
					foreach (Vector3 p in at)
					{
						Vector3 l = shape.Pivot.InverseTransformPoint(p);
						float d = shape.Distance(new Vector2(l.x, l.z));
						if (Time.time > quiet) near = Mathf.Min(near, d);
						if (here) { far = Mathf.Max(far, d); high = Mathf.Max(high, p.y); low = Mathf.Min(low, p.y); }
					}
					// (no jumps: a step longer than 25 m/s would show)
					// (seen from the raft: it takes them with it, and against an island's shore it is pushed about itself)
					Vector3 raftNow = shape.Pivot.position;
					if (!fish && at.Count == before.Count)
						for (int i = 0; i < at.Count; i++)
						{
							Vector3 step = shape.Pivot.InverseTransformPoint(at[i]) - before[i];
							float fast = step.magnitude / Mathf.Max(0.004f, Time.deltaTime);
							if (fast > 25f && fast > jump) Log("  a step of " + step.magnitude.ToString("F2") + " m in " + (Time.deltaTime * 1000f).ToString("F0") + " ms at " + v.Age.ToString("F1") + " s, number " + i + " of " + at.Count + "; the raft itself moved " + (raftNow - raftWas).magnitude.ToString("F2") + " m");
							jump = Mathf.Max(jump, fast);
						}
					raftWas = raftNow;
					before = at.Select(p => shape.Pivot.InverseTransformPoint(p)).ToList();
					// What a spear could reach from the edge
					float reach = 999f;
					foreach (Vector4 s in v.Balls())
					{
						Vector3 l = shape.Pivot.InverseTransformPoint(new Vector3(s.x, s.y, s.z));
						Vector2 e = shape.Clamp(new Vector2(l.x, l.z));
						Vector3 eye = shape.World(e, 0f) + Vector3.up * 1.9f;
						reach = Mathf.Min(reach, (eye - new Vector3(s.x, s.y, s.z)).magnitude - s.w);
					}
					skin = Mathf.Min(skin, reach);
					if (reach < 3.3f) closeFor += Time.deltaTime;
					if (pics < when.Length && v.Age >= when[pics] && at.Count > 0)
					{
						Vector3 deck = shape.World(shape.Middle, 0f) + Vector3.up * 2.2f, mid = at.OrderBy(p => (p - deck).sqrMagnitude).First();
						if (kind == SeaVisitors.Serpent) mid += Vector3.up * 1.6f;
						Vector3 to = mid - deck; to.y = 0f;
						if (pics % 2 == 0) yield return PlayPicture(pic + "_" + pics, deck, mid);
						else yield return PlayPicture(pic + "_" + pics, mid - to.normalized * size + Vector3.up * size * 0.32f, mid);
						pics++;
						before.Clear();
					}
					yield return null;
				}
				Check(ref ok, pics == when.Length, "pictures: " + pics);
				Check(ref ok, near > 0.6f && far < 45f, "they stay " + near.ToString("F1") + " to " + far.ToString("F1") + " m from the raft's edge");
				Check(ref ok, high > new[] { 0.3f, -0.4f, 0.3f, 1.2f, 0.3f, -0.3f, 0f, 0.1f }[kind], "from " + low.ToString("F1") + " to " + high.ToString("F1") + " m above the sea");
				Check(ref ok, jump < 40f, "the quickest step " + jump.ToString("F0") + " m/s");
				Check(ref ok, skin < 3f && closeFor > (fish ? 0.5f : 8f), "a spear from the edge: " + skin.ToString("F1") + " m to the nearest, within 3.3 m for " + closeFor.ToString("F0") + " s in all");
				yield return KrakenWait(1f);
				Check(ref ok, SeaVisitors.Current == null && GameObject.Find("CI_SeaVisit_" + SeaVisitors.Options[kind]) == null, "then they are gone, after " + (Time.time - began).ToString("F0") + " s");
			}
			finally
			{
				SeaVisitors.Reset();
				foreach (Block m in made) { try { if (m != null) BlockCreator.RemoveBlockNetwork(m, null, true); } catch { } }
			}
			if (ok) Log("PASS: " + name); else Fail(name);
		}

		[ConsoleCommand(name: "CISeaMeat", docs: "Dev, world (host, single player): hitting a sea visitor - CISeaMeat <which> spear | arrows: Raft's own weapon from the raft's edge, the first hit gives 3 raw shark meat, two more give nothing, none of them is gone or hurt; the next visit gives 3 again")]
		public static void SeaMeatCommand(string[] args) { StartTest(SeaMeatRoutine(SeaKind(args), args != null && args.Length > 1 && args[1].StartsWith("arr", StringComparison.OrdinalIgnoreCase))); }

		static IEnumerator SeaMeatRoutine(int kind, bool arrows)
		{
			string name = "sea meat " + SeaVisitors.Names[kind] + (arrows ? " arrows" : " spear");
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail(name + ": host, in a world"); yield break; }
			bool ok = true;
			Network_Player me = RAPI.GetLocalPlayer();
			if (me == null) { Fail(name + ": no player"); yield break; }
			SeaVisitors.Reset(); SeaMon.Reset();
			try
			{
				GrHold(me, arrows ? "Bow" : "Spear_Plank");
				if (arrows) me.Inventory.AddItem("Arrow_Stone", 20);
				yield return KrakenWait(0.5f);
				MeleeWeapon spear = me.GetComponentsInChildren<MeleeWeapon>(false).FirstOrDefault();
				Check(ref ok, arrows || spear != null, "the weapon in hand");
				var shape = new RaftShape();
				shape.Refresh(true);
				for (int round = 0; round < 2; round++)
				{
					SeaVisitors.TestLand = false;
					SeaVisitors.Bring(kind, true);
					SeaVisit v = SeaVisitors.Of(kind);
					if (v == null) { Check(ref ok, false, "no visit"); yield break; }
					int start = me.Inventory.GetItemCount(SeaVisitors.Meat), count = v.Count, hits = 0, tries = 0;
					float began = Time.time, nearest = 99f;
					int hitsWanted = round == 0 ? 3 : 1, struck = SeaVisitors.Hits;
					while (v != null && hits < hitsWanted && Time.time - began < 75f)
					{
						yield return null;
						if (v.Age < (kind == SeaVisitors.FlyingFish ? 1f : 10f)) continue;
						List<Vector4> balls = v.Balls();
						if (balls.Count == 0) continue;
						// (at the edge, across from the nearest of them)
						Vector4 near = balls.OrderBy(s => shape.Distance(SeaFlat(shape, s))).First();
						Vector2 stand = shape.Clamp(SeaFlat(shape, near));
						stand = Vector2.MoveTowards(stand, shape.Middle, 0.35f);
						Vector3 aim = new Vector3(near.x, near.y, near.z);
						// (from the eyes of a player standing there, not from where the test left them: the middle of a big raft is out of reach of everything)
						Vector3 eyes = shape.World(stand, 0f) + Vector3.up * (1.1f + me.CameraTransform.position.y - me.transform.position.y);
						float d = (aim - eyes).magnitude;
						if (!arrows)
						{
							if (d - near.w > 4.5f) continue;
							PlayerMove.To(me, shape.World(stand, 0f) + Vector3.up * 1.1f);
							yield return null;
							near = v.Balls().OrderBy(s => (new Vector3(s.x, s.y, s.z) - me.CameraTransform.position).magnitude - s.w).FirstOrDefault();
							if (near.w <= 0f) continue;
							aim = new Vector3(near.x, near.y, near.z);
							nearest = Mathf.Min(nearest, (aim - me.CameraTransform.position).magnitude - near.w);
							me.CameraTransform.LookAt(aim);
							tries++;
							AccessTools.Method(typeof(MeleeWeapon), "OnMeleeHit").Invoke(spear, AccessTools.Method(typeof(MeleeWeapon), "OnMeleeHit").GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray());
							yield return KrakenWait(0.35f);
						}
						else
						{
							if (d > 22f) continue;
							int k = balls.IndexOf(near), was = SeaVisitors.Hits;
							tries++;
							yield return SeaShoot(me, () =>
							{
								List<Vector4> b = v != null ? v.Balls() : null;
								if (b == null || b.Count == 0) return aim;
								Vector4 s = b[Mathf.Min(k, b.Count - 1)];
								Vector3 c = new Vector3(s.x, s.y, s.z);
								return c;
							});
							yield return SeaUntil(() => SeaVisitors.Hits > was, 0.8f);
						}
						if (SeaVisitors.Hits > struck + hits)
						{
							hits = SeaVisitors.Hits - struck;
							int got = me.Inventory.GetItemCount(SeaVisitors.Meat) - start;
							Check(ref ok, got == SeaVisitors.MeatCount, (round == 0 ? "visit 1" : "visit 2") + ", hit " + hits + ": " + got + " shark meat in all");
						}
					}
					Check(ref ok, hits >= hitsWanted, hits + " hits of " + tries + " tries" + (arrows ? "" : ", the nearest " + nearest.ToString("F1") + " m from the eyes"));
					Check(ref ok, v != null && v.Count == count && SeaVisitors.Of(kind) == v, "all " + count + " are still there");
					if (round == 0)
					{
						yield return SeaUntil(() => v == null || v.Balls().Count > 0, 6f);
						SeaVisitors.Reset();
						yield return null;
					}
				}
			}
			finally { SeaVisitors.Reset(); }
			if (ok) Log("PASS: " + name); else Fail(name);
		}

		[ConsoleCommand(name: "CISeaCost", docs: "Dev, world (host, single player): what the giant sea monsters and each sea visitor cost - ms and garbage per frame of their own code, and the longest frame when one comes")]
		public static void SeaCostCommand() { StartTest(SeaCostRoutine()); }

		static IEnumerator SeaCostRoutine()
		{
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail("sea cost: host, in a world"); yield break; }
			bool ok = true;
			SeaMon.Reset(); SeaVisitors.Reset();
			NightDanger.TestNight = false;
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			var made = new List<Block>();
			WorldOptions.Set(new HashSet<string>(WorldOptions.Current) { WorldOptions.SeaMonsters });
			if (!KrakenGrowRaft(RAPI.GetLocalPlayer(), made)) { WorldOptions.Set(optionsBefore); Fail("sea cost: no raft"); yield break; }
			yield return new WaitForSeconds(2f);
			try
			{
				var beastStep = (Action<SeaBeast>)Delegate.CreateDelegate(typeof(Action<SeaBeast>), AccessTools.Method(typeof(SeaBeast), "Update"));
				var visitStep = (Action<SeaVisit>)Delegate.CreateDelegate(typeof(Action<SeaVisit>), AccessTools.Method(typeof(SeaVisit), "Update"));
				var one = System.Diagnostics.Stopwatch.StartNew();
				IslandWorldState.Save();
				Log("  a save of the world's file: " + one.Elapsed.TotalMilliseconds.ToString("F0") + " ms");
				foreach (AI_NetworkBehaviourType type in new[] { AI_NetworkBehaviourType.Whale, AI_NetworkBehaviourType.Shark })
				{
					yield return null;
					one = System.Diagnostics.Stopwatch.StartNew();
					GameObject copy = WhaleBreach.MakeAnimal(type);
					Log("  a copy of Raft's " + type + ": " + one.Elapsed.TotalMilliseconds.ToString("F0") + " ms");
					UnityEngine.Object.Destroy(copy);
				}
				for (int k = 0; k < 3 + SeaVisitors.Kinds; k++)
				{
					string name = k < 3 ? SeaMon.Names[k] : SeaVisitors.Names[k - 3];
					float usual = 0f, longest = 0f;
					for (int i = 0; i < 40; i++) { yield return null; usual += Time.unscaledDeltaTime * 25f; }
					var w = System.Diagnostics.Stopwatch.StartNew();
					SeaVisitors.TestLand = false;
					string said = k < 3 ? SeaMon.Bring(k) : SeaVisitors.Bring(k - 3, true);
					double come = w.Elapsed.TotalMilliseconds;
					for (float t = Time.time + 5f; Time.time < t;) { yield return null; longest = Mathf.Max(longest, Time.unscaledDeltaTime * 1000f); }
					SeaBeast b = SeaMon.Current;
					SeaVisit v = SeaVisitors.Current;
					if (k < 3 ? b == null : v == null) { Check(ref ok, false, name + ": none came (" + said + ")"); continue; }
					long before = GC.GetTotalMemory(true);
					int gcs = GC.CollectionCount(0);
					w = System.Diagnostics.Stopwatch.StartNew();
					for (int i = 0; i < 100; i++) { if (k < 3) beastStep(b); else visitStep(v); }
					double ms = w.Elapsed.TotalMilliseconds / 100.0;
					long garbage = GC.CollectionCount(0) == gcs ? (GC.GetTotalMemory(false) - before) / 100 : -1;
					Check(ref ok, ms < (k == 0 ? 2.5 : 1.0) && garbage < 2048, name + ": " + ms.ToString("F2") + " ms and " + garbage + " bytes a frame; made in " + come.ToString("F0") + " ms, the longest frame of its first 5 s " + longest.ToString("F0") + " ms (usually " + usual.ToString("F0") + ")");
					SeaMon.Reset(); SeaVisitors.Reset();
					NightDanger.TestNight = false;
					yield return null;
				}
			}
			finally
			{
				SeaMon.Reset(); SeaVisitors.Reset(); NightDanger.TestNight = null;
				WorldOptions.Set(optionsBefore);
				foreach (Block b in made) { try { if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true); } catch { } }
			}
			if (ok) Log("PASS: sea cost"); else Fail("sea cost");
		}

		static Vector2 SeaFlat(RaftShape shape, Vector4 ball) { Vector3 l = shape.Pivot.InverseTransformPoint(new Vector3(ball.x, ball.y, ball.z)); return new Vector2(l.x, l.z); }

		#endregion

		#region A level every 5 days

		[ConsoleCommand(name: "CIDayLevels", docs: "Dev, world (host, single player): A level every 5 days - with the level up system on every player's record, those away too, goes up a level on day 5, 10...; nothing on other days or with the system off, and those days aren't made up for; what is saved")]
		public static void DayLevelsCommand() { StartTest(DayLevelsRoutine()); }

		static IEnumerator DayLevelsRoutine()
		{
			if (!LoadSceneManager.IsGameSceneLoaded || !Raft_Network.IsHost) { Fail("day levels: host, in a world"); yield break; }
			bool ok = true, levelsWere = PlayerLevels.On;
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			const ulong Away = 76561190000000123UL;
			DayLevels.Reset();
			LevelRecord mineWas = levelsWere && PlayerLevels.Mine != null ? PlayerLevels.Mine.Copy() : null;
			try
			{
				if (!PlayerLevels.On) PlayerLevels.SetEnabled(true);
				PlayerLevels.ReadLine("level", Away + "|" + (LevelRules.TotalFor(4) + 3) + "|0,0,0,0,0,0,0,0,0|0");
				var start = new LevelRecord { Xp = LevelRules.TotalFor(2) + 2 };
				PlayerLevels.SetMine(start);
				DayLevels.TestDay = 4;
				WorldOptions.Set(new HashSet<string>(optionsBefore) { WorldOptions.DayLevels });
				yield return SeaUntil(() => DayLevels.Mark >= 0, 10f);
				Check(ref ok, DayLevels.Mark == 0 && PlayerLevels.Mine.Level == 2, "day 4: level " + PlayerLevels.Mine.Level);
				int[] days = { 5, 6, 9, 10, 14, 15 }, levels = { 3, 3, 3, 4, 4, 5 };
				for (int i = 0; i < days.Length; i++)
				{
					DayLevels.TestDay = days[i];
					yield return KrakenWait(1.6f);
					LevelRecord other = PlayerLevels.RecordOf(Away);
					Check(ref ok, PlayerLevels.Mine.Level == levels[i] && other != null && other.Level == levels[i] + 2, "day " + days[i] + ": level " + PlayerLevels.Mine.Level + ", a player who is away " + (other != null ? other.Level : -1) + (i == 0 ? " | " + LevelHud.LastAnnounce : ""));
				}
				int into = PlayerLevels.Mine.Xp - LevelRules.TotalFor(5);
				Check(ref ok, into == 2, "the EXP into the level is kept: " + into);
				string line = DayLevels.WriteLines().FirstOrDefault() ?? "";
				DayLevels.Mark = -1;
				Check(ref ok, line.StartsWith("@daylevels=") && WorldOptions.ReadLine("daylevels", line.Substring(11)) && DayLevels.Mark == 3, "saved with the world and read back: " + line);
				// The level up system off: nothing, and not made up for
				PlayerLevels.SetEnabled(false);
				DayLevels.TestDay = 20;
				yield return KrakenWait(1.6f);
				PlayerLevels.SetEnabled(true);
				yield return KrakenWait(1.6f);
				Check(ref ok, PlayerLevels.Mine != null && PlayerLevels.Mine.Level == 5, "day 20 with the level up system off: still level " + (PlayerLevels.Mine != null ? PlayerLevels.Mine.Level : -1));
				DayLevels.TestDay = 25;
				yield return KrakenWait(1.6f);
				Check(ref ok, PlayerLevels.Mine.Level == 6, "on again, day 25: level " + PlayerLevels.Mine.Level);
				yield return PlayPicture("sea_daylevel", RAPI.GetLocalPlayer().CameraTransform.position, RAPI.GetLocalPlayer().CameraTransform.position + RAPI.GetLocalPlayer().CameraTransform.forward);
			}
			finally
			{
				DayLevels.Reset();
				WorldOptions.Set(optionsBefore);
				PlayerLevels.ForgetForTests(Away);
				if (!levelsWere) PlayerLevels.TurnOff(); else if (mineWas != null) PlayerLevels.SetMine(mineWas);
			}
			if (ok) Log("PASS: day levels"); else Fail("day levels");
		}

		#endregion
	}
}
