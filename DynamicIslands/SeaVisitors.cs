using RaftModLoader;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The world options for company beside the raft while sailing, as Raft's own dolphins and turtles (the user, 12-24 and
	/// 12-25): Penguins, Narwhals, Flying fish, Orcas, Sailfish, Ocean sunfish, Sea otters and a Sea serpent.
	///   - When: one visit every 1-3 days of the world's time (Gap), of one of the kinds switched on, never the same twice in a row
	///     while there are others. By day and in open sea (Kraken.NearIsland): at night or near land a due visit waits. The hours
	///     left are counted down as the sky's clock runs (sleeping counts) and saved with the world ("@seavisit=hours|visits|last kind").
	///   - What: they swim around the raft for two to three minutes, come close every half minute, and swim off by themselves.
	///   - A hit (melee, arrow, stone): they can't be hurt. The first hit a player lands in a visit gives that player 3 raw shark
	///     meat (the user: "You only get 3 from 1 attack, nothing more"); after that nothing, whichever of them is hit.
	/// The host decides when and sends the kind and a seed (network kind 44); every machine shows the same visit around its own
	/// raft: no collider, no Raft animal. The meat is each player's own matter, so nothing has to be agreed on.
	/// </summary>
	public static class SeaVisitors
	{
		public const int Penguins = 0, Narwhals = 1, FlyingFish = 2, Orcas = 3, Sailfish = 4, Sunfish = 5, Otters = 6, Serpent = 7, Kinds = 8;
		public static readonly string[] Names = { "penguins", "narwhals", "flying fish", "orcas", "sailfish", "ocean sunfish", "sea otters", "sea serpent" };
		static readonly string[] one = { "penguin", "narwhal", "flying fish", "orca", "sailfish", "ocean sunfish", "sea otter", "sea serpent" };
		public static readonly string[] Options = { WorldOptions.Penguins, WorldOptions.Narwhals, WorldOptions.FlyingFish, WorldOptions.Orcas, WorldOptions.Sailfish, WorldOptions.Sunfish, WorldOptions.Otters, WorldOptions.Serpent };
		public const double LeastHours = 24, MostHours = 72;
		public const string Meat = "Raw_Shark";
		public const int MeatCount = 3;
		const int SaltHours = 351, SaltPick = 352;

		public static bool On(int kind) { return WorldOptions.On(Options[kind]); }
		public static bool AnyOn { get { return Enumerable.Range(0, Kinds).Any(On); } }

		/// <summary>Hours of the world's time to the next visit (-1: not rolled), how many there were, and the last one's kind.</summary>
		public static double Left = -1;
		public static int Visits, Last = -1;

		static SeaVisit visit;
		/// <summary>The visit here now, if it is of this kind.</summary>
		public static SeaVisit Of(int kind) { return visit != null && visit.Kind == kind ? visit : null; }
		public static SeaVisit Current { get { return visit; } }

		/// <summary>Visits shown on this machine since the mod loaded, meat given, and hits (tests).</summary>
		public static readonly int[] Shown = new int[Kinds];
		public static int MeatGiven, Hits;

		/// <summary>Tests: the sky's hour in place of Raft's.</summary>
		internal static float? TestHour;

		static float nextCheck, lastHour = -1f;
		static int number;
		static string waits;

		static void Log(string s) { Debug.Log("[CUSTOM ISLANDS] [sea visitors] " + s); }

		public static void Reset()
		{
			TestHour = null; TestLand = null;
			Left = -1; Visits = 0; Last = -1; lastHour = -1f; waits = null;
			if (visit != null) UnityEngine.Object.Destroy(visit.gameObject);
			visit = null;
			SeaModels.ClearSplashes();
		}

		#region When (host)

		/// <summary>The sky's hour, 0-24 (-1: no sky).</summary>
		static float Hour
		{
			get
			{
				if (TestHour.HasValue) return TestHour.Value;
				try { var sky = RaftSkySea.SkyNow; return sky != null && sky.timeOfDay != null ? Mathf.Repeat((float)sky.timeOfDay.hour, 24f) : -1f; } catch { return -1f; }
			}
		}

		/// <summary>Hours from now to the n-th visit after this one: 1-3 days, at an hour of the day they can come (so the night doesn't
		/// make it longer).</summary>
		public static double Gap(int seed, int n, float hour)
		{
			double h = LeastHours;
			for (int i = 0; i < 40; i++)
			{
				h = LeastHours + (MostHours - LeastHours) * WorldOptions.Unit(seed, n * 41 + i, SaltHours);
				double at = (Math.Max(0f, hour) + h) % 24.0;
				if (at >= 7.5 && at <= 17.5) break;
			}
			return h;
		}

		/// <summary>Which kind comes: one of those switched on, not the last one again while there are others.</summary>
		public static int Pick(int seed, int n, int last, List<int> on)
		{
			if (on.Count == 0) return -1;
			List<int> from = on.Count > 1 ? on.Where(k => k != last).ToList() : on;
			return from[Mathf.Min(from.Count - 1, (int)(WorldOptions.Unit(seed, n, SaltPick) * from.Count))];
		}

		public static void Tick()
		{
			if (Time.time < nextCheck) return;
			nextCheck = Time.time + 1f;
			if (!LoadSceneManager.IsGameSceneLoaded || RAPI.GetLocalPlayer() == null) { lastHour = -1f; return; }
			if (visit != null && !visit.Forced && !On(visit.Kind)) visit.GoAway();
			if (!Raft_Network.IsHost) return;
			// (the raft drifts up to an island while they are here: they are off before they would swim through the ground)
			if (visit != null && !visit.SentAway && LandNear(-30f) != null) { Log("land ahead: they swim off"); SendAway(); }
			if (!AnyOn) { Left = -1; Visits = 0; Last = -1; waits = null; return; }
			float hour = Hour;
			if (hour < 0f) return;
			// (the clock's own way round: a night slept through counts, one set back by a load or a command doesn't)
			float gone = lastHour >= 0f ? Mathf.Repeat(hour - lastHour, 24f) : 0f;
			lastHour = hour;
			if (Left < 0 || Left > MostHours)
			{
				Left = Gap(WorldOptions.Seed, Visits, hour);
				Log("the next visit in " + Left.ToString("F0", CultureInfo.InvariantCulture) + " hours");
				return;
			}
			if (gone < 20f) Left = Math.Max(0, Left - gone);
			if (Left > 0) return;
			string why = visit != null ? "others are here" : NightDanger.IsNight ? "it is night" : SeaMonsters.Current != null ? "a sea monster is out" : Kraken.Active ? "a kraken arm holds the raft" : LandNear(60f);
			if (why != null)
			{
				if (waits == null) Log("due, but waits: " + why);
				waits = why;
				nextCheck = Time.time + 4f;
				return;
			}
			waits = null;
			int kind = Pick(WorldOptions.Seed, Visits, Last, Enumerable.Range(0, Kinds).Where(On).ToList());
			Bring(kind);
			if (visit == null) { nextCheck = Time.time + 10f; return; }
			Visits++;
			Last = kind;
			Left = Gap(WorldOptions.Seed, Visits, hour);
		}

		/// <summary>Tests: true = as if land were near, false = as if there were none.</summary>
		internal static bool? TestLand;

		/// <summary>Why the raft is too near land for them (within Kraken.NearLand + more m of it), or null.</summary>
		internal static string LandNear(float more) { return TestLand.HasValue ? (TestLand.Value ? "land is near (test)" : null) : Kraken.NearIsland(more); }

		/// <summary>Host: those here swim off, for every player.</summary>
		static void SendAway()
		{
			if (visit == null) return;
			visit.GoAway();
			if (Raft_Network.IsHost) IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.SeaVisitors, Name = "away", Index = number });
		}

		/// <summary>Host: a visit now, for every player.</summary>
		public static string Bring(int kind, bool forced = false)
		{
			if (!Raft_Network.IsHost) return "Only the host can bring them";
			string land = LandNear(-30f);
			if (land != null) return "None come so near land: " + land;
			int seed = UnityEngine.Random.Range(1, int.MaxValue);
			number++;
			if (!Show(kind, seed, forced)) return "no raft to visit";
			IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.SeaVisitors, Name = Options[kind], Index = number, Data = seed.ToString(CultureInfo.InvariantCulture), Count = forced ? 1 : 0 });
			return visit.Count + " " + Names[kind] + " come by";
		}

		public static void OnMessage(IslandNetMessage msg)
		{
			if (Raft_Network.IsHost || msg == null || !LoadSceneManager.IsGameSceneLoaded) return;
			if (msg.Name == "away") { if (visit != null) visit.GoAway(); return; }
			int kind = Array.IndexOf(Options, msg.Name), seed;
			if (kind < 0 || !int.TryParse(msg.Data ?? "", NumberStyles.Integer, CultureInfo.InvariantCulture, out seed)) return;
			Show(kind, seed, msg.Count == 1);
		}

		/// <summary>This machine: shows a visit, in place of one still here. False without a raft.</summary>
		internal static bool Show(int kind, int seed, bool forced)
		{
			var shape = new RaftShape();
			if (!shape.Refresh(true)) return false;
			if (visit != null) UnityEngine.Object.Destroy(visit.gameObject);
			var go = new GameObject("CI_SeaVisit_" + Options[kind]);
			go.transform.SetParent(shape.Pivot, false);
			SeaVisit v = go.AddComponent<SeaVisit>();
			v.Forced = forced;
			v.Setup(shape, kind, seed);
			visit = v;
			Shown[kind]++;
			Log(v.Count + " " + Names[kind] + " come by");
			return true;
		}

		/// <summary>A sea monster comes: they are off.</summary>
		internal static void Flee() { if (visit != null) visit.GoAway(); }

		internal static void Ended(SeaVisit v) { if (visit == v) visit = null; }

		#endregion

		#region Hits (this machine's player)

		/// <summary>Someone is here a swing or a shot could reach.</summary>
		public static bool CanHit { get { return visit != null; } }

		public static bool Reaches(Vector3 origin, Vector3 dir, float range, out Vector3 at) { at = origin; return visit != null && visit.Reaches(origin, dir, range, out at); }

		public static bool Touches(Vector3 a, Vector3 b, out Vector3 at) { at = b; return visit != null && visit.Touches(a, b, out at); }

		/// <summary>The local player hit one of them (Reaches or Touches said which): it ducks under; the first time in a visit it gives
		/// the meat.</summary>
		public static void Struck(Vector3 at)
		{
			SeaVisit v = visit;
			if (v == null) return;
			Hits++;
			v.Startle();
			SeaModels.Splash(new Vector3(at.x, SeaModels.Wave(at), at.z), 0.8f);
			Kraken.Sounds.Play(Kraken.Sounds.Shark, "er_biteRaft", at);
			if (v.Fed) return;
			v.Fed = true;
			Network_Player me = RAPI.GetLocalPlayer();
			Item_Base meat = ItemManager.GetItemByName(Meat);
			if (me == null || me.Inventory == null || meat == null) return;
			int before = me.Inventory.GetItemCount(Meat);
			me.Inventory.AddItem(Meat, MeatCount);
			// (a full inventory: what doesn't fit lies at the player's feet)
			int left = MeatCount - (me.Inventory.GetItemCount(Meat) - before);
			if (left > 0) me.Inventory.DropItem(meat, left);
			MeatGiven += MeatCount;
			string name = Meat;
			try { name = meat.settings_Inventory.DisplayName; } catch { }
			Log("the " + one[v.Kind] + " was hit: +" + MeatCount + " " + Meat);
			IslandInfo.Show(MeatCount + " x " + name, "", "The " + one[v.Kind] + " is unhurt, and has nothing more to give this time.");
		}

		#endregion

		#region Saved with the world

		internal static bool ReadLine(string key, string value)
		{
			if (key != "seavisit") return false;
			string[] p = (value ?? "").Split('|');
			double h;
			int n;
			Left = p.Length > 0 && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out h) && h >= 0 ? h : -1;
			Visits = p.Length > 1 && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? Mathf.Max(0, n) : 0;
			Last = p.Length > 2 && int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n < Kinds ? n : -1;
			return true;
		}

		internal static IEnumerable<string> WriteLines()
		{
			if (Left >= 0) yield return "@seavisit=" + Left.ToString("0.##", CultureInfo.InvariantCulture) + "|" + Visits.ToString(CultureInfo.InvariantCulture) + "|" + Last.ToString(CultureInfo.InvariantCulture);
		}

		#endregion

		[ConsoleCommand(name: "SeaLife", docs: "The world options Penguins, Narwhals, Flying fish, Orcas, Sailfish, Ocean sunfish, Sea otters and Sea serpent: SeaLife = which are on and when the next visit comes; SeaLife penguins | narwhals | flyingfish | orcas | sailfish | sunfish | otters | seaserpent = (host, cheat) some come by the raft now; SeaLife away = those here swim off")]
		public static void SeaLifeCommand(string[] args)
		{
			string a = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "";
			int kind = KindOf(a);
			if (kind >= 0) { Debug.Log("[CUSTOM ISLANDS] Sea life: " + Bring(kind, true)); return; }
			if (a == "away") SendAway();
			Debug.Log("[CUSTOM ISLANDS] Sea life: " + string.Join(", ", Enumerable.Range(0, Kinds).Select(k => Names[k] + " " + (On(k) ? "on" : "off")).ToArray()) + "; here: " + (visit != null ? visit.Count + " " + Names[visit.Kind] : "none") +
				(Raft_Network.IsHost && Left >= 0 ? "; visits so far " + Visits + ", the next in " + Left.ToString("F1", CultureInfo.InvariantCulture) + " hours" + (waits != null ? " (waits: " + waits + ")" : "") : ""));
		}

		/// <summary>The kind a word names (its option, or the start of it), -1 for none.</summary>
		internal static int KindOf(string word)
		{
			if (string.IsNullOrEmpty(word) || word.Length < 3 || word == "away") return -1;
			int exact = Array.IndexOf(Options, word);
			return exact >= 0 ? exact : word.StartsWith("ser") ? Serpent : Array.FindIndex(Options, o => o.StartsWith(word));
		}
	}

	/// <summary>One visit on this machine: moves its animals around the raft, now and then close to it, then away, and removes them.</summary>
	public class SeaVisit : MonoBehaviour
	{
		/// <summary>How a kind swims: Margin m from the raft's edge, Near when they come close, Pace m/s along it, Stay s in all; Deep where they
		/// come up from, Wet their splashes, Clear how high out of the water one is before it splashes.</summary>
		class Way
		{
			public float Margin, Near, Pace, Stay, Deep, Wet, Clear;
			public Way(float margin, float near, float pace, float stay, float deep, float wet, float clear) { Margin = margin; Near = near; Pace = pace; Stay = stay; Deep = deep; Wet = wet; Clear = clear; }
		}

		static readonly Way[] ways =
		{
			new Way(5.5f, 2.2f, 1.9f, 150f, 2.2f, 0.35f, 0.12f),	// penguins
			new Way(11f, 2.7f, 1.6f, 170f, 3f, 1f, 0.05f),		// narwhals
			new Way(6f, 2f, 0f, 96f, 1f, 0.35f, 0f),			// flying fish
			new Way(13f, 3.1f, 3.2f, 165f, 5f, 3.2f, 0.9f),		// orcas
			new Way(10f, 2.6f, 5.5f, 140f, 3f, 0.9f, 0.25f),		// sailfish
			new Way(7f, 2.6f, 0.7f, 170f, 4f, 0.8f, 0.6f),		// ocean sunfish
			new Way(5.5f, 2f, 0.8f, 170f, 2f, 0.3f, 0.4f),		// sea otters
			new Way(12f, 2.9f, 2.6f, 170f, 6.5f, 1.6f, 0.5f)		// sea serpent
		};
		const float InSeconds = 14f, OutSeconds = 12f, CloseRound = 34f, CloseSeconds = 15f, FishRound = 33f;

		public int Kind { get; private set; }
		/// <summary>Brought by the command or a test: stays with its option off too.</summary>
		public bool Forced;
		/// <summary>The local player got this visit's meat.</summary>
		public bool Fed;
		/// <summary>How many animals (the serpent's humps are one).</summary>
		public int Count { get { return Kind == SeaVisitors.Serpent ? 1 : swimmers.Count; } }
		public float Age { get { return Time.time - start; } }
		public float Stay { get { return ways[Kind].Stay; } }

		class Swimmer
		{
			public SeaCreature Body;
			public float Back, Out, Phase, Rhythm, Yaw, Start, Seconds, Rise, S0, M0, Veer, StruckAt = -100f, Y, Pitch, Roll;
			public int Round;
			public Vector3 Last;
			public Vector2 P, Slip;
			public bool Placed, Above;
		}

		readonly List<Swimmer> swimmers = new List<Swimmer>();
		static readonly List<Vector4> balls = new List<Vector4>();
		RaftShape shape;
		Way way;
		Swimmer struck;
		float start, s0, dir, leaveAt, gone;
		Vector3 lastShift;
		bool moved;
		int seed;

		double U(int n, int salt) { return WorldOptions.Unit(seed, n, salt); }
		float R(int n, int salt, float a, float b) { return Mathf.Lerp(a, b, (float)U(n, salt)); }

		internal void Setup(RaftShape raft, int kind, int theSeed)
		{
			shape = raft; Kind = kind; seed = theSeed;
			way = ways[kind];
			start = Time.time;
			leaveAt = way.Stay;
			lastShift = IslandWorldState.ShiftedBy;
			dir = U(0, 1) < 0.5 ? 1f : -1f;
			s0 = R(0, 2, 0f, 1f) * shape.Around(way.Margin);
			// (least, most of them; m behind each other; lanes and the m between them)
			int[] least = { 5, 2, 24, 3, 3, 2, 4, 5 }, most = { 8, 4, 24, 4, 5, 3, 6, 5 }, lanes = { 3, 2, 1, 2, 3, 2, 3, 1 };
			float[] apart = { 1.15f, 3.6f, 0f, 5.6f, 3.2f, 3.6f, 1.7f, 0f }, wide = { 1.3f, 3.4f, 0f, 4.6f, 2f, 2.6f, 1.5f, 0f };
			float[] serpent = { 0f, 3.3f, 6.7f, 10f, 13f };
			int n = least[kind] + Mathf.Min(most[kind] - least[kind], (int)(U(0, 3) * (most[kind] - least[kind] + 1)));
			for (int i = 0; i < n; i++)
			{
				var w = new Swimmer { Body = SeaCreature.Make(transform, kind, (float)U(i, 4), i), Phase = R(i, 5, 0f, 1f), Rhythm = R(i, 6, 0.9f, 1.12f) };
				if (kind == SeaVisitors.Serpent) { w.Back = serpent[i]; w.Phase = 0f; w.Rhythm = 1f; }
				else
				{
					w.Back = i * apart[kind] + R(i, 7, -0.12f, 0.12f) * apart[kind];
					w.Out = (i % lanes[kind]) * wide[kind] + R(i, 8, 0f, 0.35f);
				}
				if (kind == SeaVisitors.FlyingFish) Launch(w, i);
				w.Body.gameObject.SetActive(false);
				swimmers.Add(w);
			}
		}

		/// <summary>A flying fish's next glide: three schools of eight, some seconds apart, over and over until they leave.</summary>
		void Launch(Swimmer w, int i)
		{
			int school = i / 8, n = i + 100 * w.Round;
			w.Start = 1f + w.Round * FishRound + school * 11f + R(n, 9, 0f, 2.2f);
			w.Seconds = R(n, 10, 2.3f, 3.4f);
			w.Rise = R(n, 11, 0.9f, 1.7f);
			w.S0 = s0 + (school * 0.36f + w.Round * 0.22f) * shape.Around(way.Margin) + R(n, 12, -3.5f, 3.5f);
			w.M0 = R(n, 13, way.Near, 9f);
			w.Veer = R(n, 14, 4f, 15f);
			w.Placed = false;
		}

		/// <summary>Told to go before their time was over.</summary>
		public bool SentAway { get; private set; }
		public void GoAway() { SentAway = true; leaveAt = Mathf.Min(leaveAt, Mathf.Max(Age, InSeconds * 0.5f)); }

		void Update()
		{
			if (shape == null) return;
			float dt = Mathf.Min(Time.deltaTime, 0.1f);
			if (dt <= 0f) return;
			// (a floor more or less moves the way around the raft: they go on from where they are, and ease into the new lane)
			float hx = shape.HalfX, hz = shape.HalfZ, lead = s0 + dir * gone;
			Vector2 middle = shape.Middle, none, was = shape.Point(lead, way.Margin, out none);
			if (!shape.Refresh() || Age > leaveAt + OutSeconds) { End(); return; }
			moved = hx != shape.HalfX || hz != shape.HalfZ || middle != shape.Middle;
			if (moved) s0 = shape.Along(was, way.Margin) - dir * gone;
			// (far out they go around no faster than close by: else the bend there throws them along)
			gone += way.Pace * dt * way.Margin / (way.Margin + Far(Age));
			Vector3 shift = IslandWorldState.ShiftedBy - lastShift;
			lastShift = IslandWorldState.ShiftedBy;
			for (int i = 0; i < swimmers.Count; i++)
			{
				Swimmer w = swimmers[i];
				if (w.Body == null) continue;
				w.Last -= shift;
				if (Kind == SeaVisitors.FlyingFish) Glide(w, i, dt); else Swim(w, i, dt);
			}
			if (Kind == SeaVisitors.Serpent) LongBody();
		}

		static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

		/// <summary>0..1: how far in they are, from their usual lane (0) to close by the raft (1): every half minute for a while.</summary>
		float Close(float t)
		{
			float u = Mathf.Repeat(t - InSeconds, CloseRound);
			return t < InSeconds ? 0f : Smooth(u / 4f) * Smooth((CloseSeconds - u) / 4f);
		}

		/// <summary>How much further out than their lane they are: when they come and when they leave.</summary>
		float Far(float t) { return 55f * (1f - Smooth(t / InSeconds)) + 60f * Mathf.Pow(Mathf.Clamp01((t - leaveAt) / OutSeconds), 1.6f); }

		void Swim(Swimmer w, int i, float dt)
		{
			float t = Age, far = Far(t);
			Vector2 away;
			float s = s0 + dir * (gone - w.Back + (Kind == SeaVisitors.Serpent ? 0f : 0.6f * Mathf.Sin(t * 0.37f + w.Phase * 6.28f)));
			Vector2 p = shape.Point(s, way.Margin, out away);
			// (each part of the serpent comes in where the one before it did)
			float when = Kind == SeaVisitors.Serpent ? t - w.Back / way.Pace : t;
			p += away * (far + w.Out + 0.4f * (1f + Mathf.Sin(t * 0.53f * w.Rhythm + w.Phase * 9f)) - (way.Margin - way.Near) * Close(when));
			w.Slip *= Mathf.Exp(-1.2f * dt);
			if (moved && w.Placed) w.Slip = w.P - p;
			p += w.Slip;
			w.P = p;
			float y, pitch, roll = 0f, flap, head = 0f;
			bool leaving = t > leaveAt;
			float under = Smooth((t - leaveAt - OutSeconds * 0.45f) / (OutSeconds * 0.5f)) * way.Deep * 1.3f + way.Deep * (1f - Smooth(t / 3f));
			switch (Kind)
			{
				case SeaVisitors.Penguins: Penguin(w, t, leaving, out y, out pitch, out flap, out head); break;
				case SeaVisitors.Narwhals: Narwhal(w, i, t, leaving, out y, out pitch, out flap); break;
				case SeaVisitors.Orcas: Orca(w, i, t, leaving, out y, out pitch, out roll, out flap); break;
				case SeaVisitors.Sailfish: Sailfish(w, t, leaving, out y, out pitch, out flap); break;
				case SeaVisitors.Sunfish: Sunfish(w, i, t, leaving, out y, out pitch, out roll, out flap); break;
				case SeaVisitors.Otters: Otter(w, t, leaving, out y, out pitch, out roll, out flap, out head); break;
				default: Serpent(i, t, out y, out pitch, out flap); break;
			}
			// (eased: from one way of swimming to the next without a jerk; softer when they turn away in the middle of a leap)
			if (w.Placed)
			{
				float ease = leaving ? Mathf.Lerp(4f, 9f, (t - leaveAt) / 1.5f) : 9f;
				y = w.Y = Mathf.Lerp(w.Y, y, 1f - Mathf.Exp(-ease * dt));
				pitch = w.Pitch = Mathf.LerpAngle(w.Pitch, pitch, 1f - Mathf.Exp(-ease * dt));
				roll = w.Roll = Mathf.LerpAngle(w.Roll, roll, 1f - Mathf.Exp(-ease * 0.7f * dt));
			}
			else { w.Y = y; w.Pitch = pitch; w.Roll = roll; }
			// (one that was hit ducks under for a moment, and is back)
			float since = Time.time - w.StruckAt;
			if (since < 2.6f) under += Smooth(since / 0.35f) * Smooth((2.6f - since) / 1.2f) * Mathf.Min(1.6f, way.Deep * 0.6f);
			Vector3 at = shape.World(p, 0f);
			at.y = SeaModels.Wave(at) + y - under;
			Vector3 v = (at - w.Last) / dt;
			v.y = 0f;
			bool first = !w.Placed;
			w.Last = at;
			// (which way it swims through the water, the raft's own way with it)
			if (first) { w.Placed = true; Vector2 on = new Vector2(-away.y, away.x) * dir; Vector3 f = shape.Pivot.TransformDirection(new Vector3(on.x, 0f, on.y)); w.Yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; w.Body.gameObject.SetActive(true); }
			else if (v.magnitude > 0.35f && v.magnitude < 40f) w.Yaw = Mathf.LerpAngle(w.Yaw, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-4f * dt));
			Transform b = w.Body.transform;
			b.position = at;
			b.rotation = Quaternion.Euler(-pitch, w.Yaw, roll);
			// (where the raft is, for the one that looks at it)
			Vector3 raft = shape.Pivot.TransformDirection(new Vector3(-away.x, 0f, -away.y));
			w.Body.Move(flap, head, Mathf.DeltaAngle(w.Yaw, Mathf.Atan2(raft.x, raft.z) * Mathf.Rad2Deg), dt);
			// Splashes where it goes in and comes out
			bool above = y - under > way.Clear;
			if (!first && above != w.Above && far < 30f) SeaModels.Splash(new Vector3(at.x, at.y - y + under, at.z), way.Wet);
			w.Above = above;
		}

		/// <summary>A penguin's round of 8 s: paddling with its head up, then three leaps through the waves.</summary>
		static void Penguin(Swimmer w, float t, bool leaving, out float y, out float pitch, out float flap, out float head)
		{
			const float Round = 8f, Leap = 1.25f, Paddle = Round - 3f * Leap;
			float u = Mathf.Repeat(t * w.Rhythm + w.Phase * Round, Round);
			if (u < Paddle && !leaving)
			{
				y = 0.07f + 0.03f * Mathf.Sin(t * 2.1f + w.Phase * 7f);
				pitch = 13f + 3f * Mathf.Sin(t * 1.7f + w.Phase * 5f);
				flap = 0.35f;
				// (the head up, down again just before it dives)
				head = 38f * Smooth((Paddle - u) / 0.5f) * Smooth(u / 0.4f + 0.3f);
				return;
			}
			float a = (leaving ? Mathf.Repeat(t * w.Rhythm + w.Phase, Leap) : u - Paddle) / Leap * 2f * Mathf.PI;
			// (down first, then out in an arc)
			y = -Mathf.Sin(a) * (Mathf.Sin(a) > 0f ? 0.5f : 0.72f);
			pitch = -Mathf.Cos(a) * 42f;
			flap = Mathf.Sin(a) > 0f ? 1f : 0.15f;
			head = 0f;
		}

		/// <summary>A narwhal rolls along the surface in rounds of 7 s; now and then one stands up in the water with its tusk in the air.</summary>
		static void Narwhal(Swimmer w, int i, float t, bool leaving, out float y, out float pitch, out float flap)
		{
			float a = (t * w.Rhythm / 7f + w.Phase) * 2f * Mathf.PI;
			y = -0.42f + 0.5f * Mathf.Sin(a);
			pitch = 9f * Mathf.Cos(a) + 3f;
			flap = 0.6f;
			float show = Mathf.Repeat(t - 20f - i * 9f, 27f);
			if (leaving || t < 20f + i * 9f || show > 6f) return;
			float up = Smooth(show / 1.6f) * Smooth((6f - show) / 1.6f);
			y = Mathf.Lerp(y, -1.15f, up);
			pitch = Mathf.Lerp(pitch, 58f + 4f * Mathf.Sin(t * 1.9f), up);
			flap = Mathf.Lerp(flap, 0.25f, up);
		}

		/// <summary>An orca rolls along with its tall fin out, and every half minute leaps out of the water.</summary>
		static void Orca(Swimmer w, int i, float t, bool leaving, out float y, out float pitch, out float roll, out float flap)
		{
			const float Leap = 3.4f, Dive = 1.6f;
			float a = (t * w.Rhythm / 9f + w.Phase) * 2f * Mathf.PI;
			y = -0.7f + 0.6f * Mathf.Sin(a);
			pitch = 8f * Mathf.Cos(a);
			roll = 0f;
			flap = 0.5f;
			float u = Mathf.Repeat(t - 19f - i * 8f, 32f);
			if (leaving || t < 19f + i * 8f || u > Dive + Leap + 1.5f) return;
			if (u < Dive) { float d = Smooth(u / Dive); y = Mathf.Lerp(y, -3f, d); pitch = Mathf.Lerp(pitch, 35f, d * d); flap = 1f; return; }
			float q = Mathf.Clamp01((u - Dive) / Leap), back = Smooth((u - Dive - Leap) / 1.5f);
			y = Mathf.Lerp(-3f + 5.4f * Mathf.Sin(Mathf.PI * q), y, back);
			pitch = Mathf.Lerp(48f * Mathf.Cos(Mathf.PI * q), pitch, back);
			roll = 38f * Mathf.Sin(Mathf.PI * q) * (i % 2 == 0 ? 1f : -1f);
			flap = 0.7f;
		}

		/// <summary>A sailfish skims along with its sail out, then leaps twice.</summary>
		static void Sailfish(Swimmer w, float t, bool leaving, out float y, out float pitch, out float flap)
		{
			const float Round = 7f, Leap = 1.7f, Skim = Round - 2f * Leap;
			float u = Mathf.Repeat(t * w.Rhythm + w.Phase * Round, Round);
			if (u < Skim && !leaving) { y = -0.2f + 0.05f * Mathf.Sin(t * 3f); pitch = 1f; flap = 0.55f; return; }
			float a = (leaving ? Mathf.Repeat(t * w.Rhythm + w.Phase, Leap) : u - Skim) / Leap * 2f * Mathf.PI;
			y = -Mathf.Sin(a) * (Mathf.Sin(a) > 0f ? 0.7f : 1.25f) - 0.1f;
			pitch = -Mathf.Cos(a) * 38f;
			flap = 1f;
		}

		/// <summary>An ocean sunfish drifts upright with its fin in the air, then lies down flat on the water to sun itself.</summary>
		static void Sunfish(Swimmer w, int i, float t, bool leaving, out float y, out float pitch, out float roll, out float flap)
		{
			const float Round = 34f;
			float u = Mathf.Repeat(t + w.Phase * 10f + i * 13f, Round), lie = leaving ? 0f : Smooth((u - 16f) / 3f) * Smooth((Round - 1f - u) / 3f);
			y = Mathf.Lerp(-1f + 0.12f * Mathf.Sin(t * 0.8f + w.Phase * 6f), 0f, lie);
			pitch = 3f * Mathf.Sin(t * 0.6f + w.Phase * 4f);
			roll = Mathf.Lerp(5f * Mathf.Sin(t * 0.9f + w.Phase * 5f), 80f * (i % 2 == 0 ? 1f : -1f), lie);
			flap = Mathf.Lerp(0.7f, 0.25f, lie);
		}

		/// <summary>A sea otter drifts on its back with a shell on its belly; now and then it rolls over once.</summary>
		static void Otter(Swimmer w, float t, bool leaving, out float y, out float pitch, out float roll, out float flap, out float head)
		{
			const float Round = 17f, Over = 1.7f;
			float u = Mathf.Repeat(t * w.Rhythm + w.Phase * Round, Round);
			y = 0.04f + 0.03f * Mathf.Sin(t * 1.9f + w.Phase * 7f);
			pitch = 2f * Mathf.Sin(t * 1.3f + w.Phase * 5f);
			roll = 6f * Mathf.Sin(t * 1.1f + w.Phase * 9f);
			flap = 0.4f;
			head = 16f * Smooth((Mathf.Sin(t * 0.7f + w.Phase * 8f) - 0.2f) / 0.4f);
			if (leaving) { flap = 1f; return; }
			if (u > Over) return;
			roll += 360f * Smooth(u / Over);
			y -= 0.12f * Mathf.Sin(Mathf.PI * u / Over);
			head = 0f;
		}

		/// <summary>The serpent: part 0 the neck and head, then humps and the tail, a wave running back through them.</summary>
		static void Serpent(int part, float t, out float y, out float pitch, out float flap)
		{
			flap = 0.5f;
			pitch = part == 0 ? 3f * Mathf.Sin(t * 0.9f) : 0f;
			y = part == 0 ? -0.1f + 0.18f * Mathf.Sin(t * 0.9f) : part == 4 ? -0.05f + 0.2f * Mathf.Sin(t * 1.5f - 4.4f) : 0.3f - 0.08f * part + 0.32f * Mathf.Sin(t * 1.5f - part * 1.1f);
		}

		/// <summary>The serpent's body: one skin from its neck down and up through its humps to the tip of its tail, so the clear water shows no loose
		/// ends. How thick it is at each point it goes through, and the metres between them.</summary>
		static readonly float[] thick = { 0.46f, 0.47f, 0.47f, 0.47f, 0.45f, 0.43f, 0.41f, 0.38f, 0.34f, 0.3f, 0.19f, 0.03f }, between = { 0.6f, 1.6f, 1.8f, 1.9f, 1.9f, 1.9f, 1.9f, 1.8f, 1.6f, 1.1f, 1f };
		const int RingsBetween = 6;
		static readonly List<Vector3> through = new List<Vector3>();
		static readonly Vector3[] path = new Vector3[12];
		SeaModels.Tube body;

		void LongBody()
		{
			int n = 0;
			for (int i = 0; i < swimmers.Count; i++)
			{
				if (swimmers[i].Body == null) return;
				through.Clear();
				swimmers[i].Body.Through(through);
				for (int k = 0; k < through.Count; k++)
				{
					Vector3 p = transform.InverseTransformPoint(through[k]);
					// (between two parts it hangs down)
					if (k == 0 && i > 0) { path[n] = (path[n - 1] + p) / 2f + Vector3.down; n++; }
					path[n++] = p;
				}
			}
			if (body == null)
			{
				int rings = (path.Length - 1) * RingsBetween + 1;
				float[] r = new float[rings], at = new float[rings];
				for (int j = 0; j < rings; j++)
				{
					int a = Mathf.Min(j / RingsBetween, path.Length - 2);
					r[j] = Mathf.Lerp(thick[a], thick[a + 1], j / (float)RingsBetween - a);
					if (j > 0) at[j] = at[j - 1] + between[(j - 1) / RingsBetween] / RingsBetween;
				}
				body = new SeaModels.Tube(transform, "Body", r, at, 16, SeaCreature.SerpentSkin(), 3f);
			}
			for (int j = 0; j < body.Pts.Length; j++) body.Pts[j] = SeaModels.Curve(path, j / (float)(body.Pts.Length - 1));
			body.Shape(swimmers[0].Body.transform.forward, 0.3f);
		}

		void Glide(Swimmer w, int i, float dt)
		{
			float t = Age - w.Start, u = t / w.Seconds;
			bool fly = u >= 0f && u <= 1f && w.Start < leaveAt;
			if (!fly)
			{
				if (w.Placed && w.Body.gameObject.activeSelf) { w.Body.gameObject.SetActive(false); SeaModels.Splash(new Vector3(w.Last.x, 0f, w.Last.z), way.Wet); }
				if (u > 1f && w.Start + FishRound < leaveAt) { w.Round++; Launch(w, i); }
				return;
			}
			Vector2 away, p = shape.Point(w.S0, w.M0, out away), along = new Vector2(-away.y, away.x) * dir;
			p += along * (9.5f * (t - 0.8f)) + away * (w.Veer * u * u);
			if (!w.Placed) w.Slip = Vector2.zero; else if (moved) w.Slip = w.P - p;
			p += w.Slip;
			w.P = p;
			Vector3 at = shape.World(p, 0f);
			// (up fast, a long glide with a dip where the tail beats the water, then down)
			float y = w.Rise * (Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.62f)), 0.75f) - 0.38f * Mathf.Exp(-Mathf.Pow((u - 0.6f) / 0.09f, 2f)));
			at.y = SeaModels.Wave(at) + y - 0.08f;
			Vector3 v = (at - w.Last) / dt;
			w.Last = at;
			Transform b = w.Body.transform;
			b.position = at;
			if (!w.Placed)
			{
				w.Placed = true;
				Vector3 f = shape.Pivot.TransformDirection(new Vector3(along.x, 0f, along.y));
				b.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(-35f, 0f, 0f);
				w.Body.gameObject.SetActive(true);
				SeaModels.Splash(new Vector3(at.x, at.y - y, at.z), way.Wet);
			}
			else if (v.sqrMagnitude > 1f && v.magnitude < 60f) b.rotation = Quaternion.Slerp(b.rotation, Quaternion.LookRotation(v), 1f - Mathf.Exp(-9f * dt));
			w.Body.Move(u < 0.2f || Mathf.Abs(u - 0.6f) < 0.1f ? 1f : 0.1f, 0f, 0f, dt);
		}

		#region Hits

		internal bool Reaches(Vector3 origin, Vector3 dir, float range, out Vector3 at)
		{
			at = origin;
			foreach (Swimmer w in swimmers)
				if (Shape(w) && SeaModels.Reaches(balls, origin, dir, range, out at)) { struck = w; return true; }
			return false;
		}

		internal bool Touches(Vector3 a, Vector3 b, out Vector3 at)
		{
			at = b;
			foreach (Swimmer w in swimmers)
				if (Shape(w) && SeaModels.Touched(balls, a, b, out at)) { struck = w; return true; }
			return false;
		}

		static bool Shape(Swimmer w)
		{
			balls.Clear();
			if (w.Body == null || !w.Body.gameObject.activeSelf) return false;
			w.Body.Spheres(balls);
			return true;
		}

		/// <summary>The one hit last ducks under (all of the serpent).</summary>
		internal void Startle()
		{
			foreach (Swimmer w in swimmers) if (w == struck || Kind == SeaVisitors.Serpent) w.StruckAt = Time.time;
		}

		#endregion

		void End() { SeaVisitors.Ended(this); Destroy(gameObject); }
		void OnDestroy() { if (body != null) body.Gone(); SeaVisitors.Ended(this); }

		/// <summary>Tests: where each animal is now (world), those shown only; and what a hit can reach of each.</summary>
		internal List<Vector3> Places() { return swimmers.Where(w => w.Body != null && w.Body.gameObject.activeSelf).Select(w => w.Body.transform.position).ToList(); }
		internal List<Vector4> Balls() { var all = new List<Vector4>(); foreach (Swimmer w in swimmers) if (Shape(w)) all.AddRange(balls); return all; }
	}
}
