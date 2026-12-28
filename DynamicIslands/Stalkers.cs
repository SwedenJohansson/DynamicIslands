using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Things that come closer while nobody looks (The Drowned Gambit's horror islands, 2026-12-16):
	///   beh.stalk=spots|seconds|catch|hop|turn   each time the count ends (every "seconds", 15) the object stands at another of the
	///                                     spots with that name (hand-placed markers, at most "hop" metres on, 12), nearer to the
	///                                     nearest player and facing them - but never while a player can see it or the spot. It is
	///                                     never seen moving, and it can't go where the builder put no marker (a lit porch is safe).
	///                                     A player within "catch" metres (2.5) of it, not looking, is caught: its use event
	///                                     (on.use=...) runs for that player, then it lets go for two counts.
	///                                     "turn" = degrees to turn a model whose front isn't +z.
	///   beh.stalkIf=check lines           only while all the checks hold (one per line, as in the behaviour window).
	///   beh.stalkSound=sound|volume       played once a second in a count's last five seconds, at the nearest one.
	/// Every object with the same number of seconds counts together. The host decides (it sees where every player looks); where a
	/// piece stands is saved and sent as a moved piece's place is (MechFeatures.HostPlace).
	/// </summary>
	public static class Stalkers
	{
		public const string Prop = "beh.stalk", If = "beh.stalkIf", Sound = "beh.stalkSound";
		const float Range = 60f, ViewAngle = 60f, Eye = 0.8f, WarnSeconds = 5f, RoomForPlayer = 1.3f, RoomForOther = 0.6f, Nearer = 0.5f;

		public class Spec
		{
			public string Spots = "", SoundPath = "";
			public float Seconds = 15f, Catch = 2.5f, Hop = 12f, Turn, Volume = 0.6f;
			public List<ObjCheck> Checks = new List<ObjCheck>();

			/// <summary>Null = no stalker (no spots named).</summary>
			public static Spec Parse(IDictionary<string, string> p)
			{
				string[] v = ObjectProps.Get(p, Prop).Split('|');
				if (v[0].Trim().Length == 0) return null;
				var s = new Spec { Spots = v[0].Trim() };
				s.Seconds = Number(v, 1, s.Seconds, 2f, 120f);
				s.Catch = Number(v, 2, s.Catch, 0f, 10f);
				s.Hop = Number(v, 3, s.Hop, 1f, 100f);
				s.Turn = Number(v, 4, 0f, -360f, 360f);
				string[] snd = ObjectProps.Get(p, Sound).Split('|');
				s.SoundPath = snd[0].Trim();
				s.Volume = Number(snd, 1, s.Volume, 0f, 1f);
				s.Checks = ObjCheck.ParseLines(ObjectProps.Get(p, If));
				return s;
			}

			static float Number(string[] v, int i, float def, float min, float max)
			{
				float f;
				return i < v.Length && float.TryParse(v[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? Mathf.Clamp(f, min, max) : def;
			}
		}

		class One { public IslandObjectRef Ref; public Spec Spec; public int Rest; }

		class OfIsland { public IslandObjectRef[] All; public List<One> List; }

		static readonly Dictionary<GameObject, OfIsland> cache = new Dictionary<GameObject, OfIsland>();
		/// <summary>The count each number of seconds is at.</summary>
		static readonly Dictionary<float, int> counts = new Dictionary<float, int>();
		static float nextSound;

		/// <summary>Tests: moves and catches so far.</summary>
		internal static int Hops, Catches;

		static List<One> Of(IslandWorldState.Entry e)
		{
			IslandObjectRef[] all = Behaviours.RefArray(e);
			OfIsland c;
			if (cache.TryGetValue(e.Root, out c) && c.All == all) return c.List;
			foreach (GameObject gone in cache.Keys.Where(k => k == null).ToList()) cache.Remove(gone);
			var list = new List<One>();
			foreach (IslandObjectRef r in all)
			{
				Spec s = r != null ? Spec.Parse(r.Props) : null;
				if (s != null) list.Add(new One { Ref = r, Spec = s });
			}
			cache[e.Root] = new OfIsland { All = all, List = list };
			return list;
		}

		/// <summary>Host, twice a second.</summary>
		internal static void Tick()
		{
			HashSet<float> ended = null;
			foreach (IslandWorldState.Entry e in IslandWorldState.Islands)
			{
				if (e.Root == null) continue;
				List<One> all = Of(e);
				if (all.Count == 0) continue;
				if (ended == null)
				{
					ended = new HashSet<float>();
				}
				foreach (float s in all.Select(o => o.Spec.Seconds).Distinct())
				{
					int now = Mathf.FloorToInt(Time.time / s), was;
					if (counts.TryGetValue(s, out was) && was != now) ended.Add(s);
					if (!ended.Contains(s)) counts[s] = now;
				}
				List<One> due = all.Where(o => ended.Contains(o.Spec.Seconds)).ToList();
				if (due.Count > 0) CountEnds(e, all, due);
				else if (Time.time >= nextSound) Warn(e, all);
			}
			if (ended != null) foreach (float s in ended) counts[s] = Mathf.FloorToInt(Time.time / s);
		}

		/// <summary>Tests: this island's counts end now.</summary>
		internal static void CountEndsNow(IslandWorldState.Entry e) { List<One> all = Of(e); CountEnds(e, all, all); }

		static List<Network_Player> PlayersNear(Vector3 at, float within)
		{
			return Players.All.Where(p => p != null && (p.transform.position - at).sqrMagnitude <= within * within).ToList();
		}

		static bool Awake(IslandWorldState.Entry e, One o)
		{
			if (o.Ref == null || !o.Ref.gameObject.activeInHierarchy) return false;
			bool visible, open;
			Behaviours.StateNow(e, o.Ref, out visible, out open);
			return visible && o.Spec.Checks.All(c => Behaviours.CheckNow(e, o.Ref.Index, c));
		}

		static void CountEnds(IslandWorldState.Entry e, List<One> all, List<One> due)
		{
			var caught = new HashSet<Network_Player>();
			foreach (One o in due)
			{
				if (o.Rest > 0) o.Rest--;
				if (!Awake(e, o)) continue;
				Vector3 here = o.Ref.transform.position;
				List<Network_Player> near = PlayersNear(here, Range);
				if (near.Count == 0) continue;
				float height = Height(o.Ref);
				if (near.Any(p => Sees(p, here, height, o.Ref))) continue;
				Network_Player prey = near.OrderBy(p => (p.transform.position - here).sqrMagnitude).First();
				if ((prey.transform.position - here).magnitude <= o.Spec.Catch)
				{
					if (o.Rest > 0 || !caught.Add(prey)) continue; // (one at a time holds a player)
					o.Rest = 3;
					Caught(e, o.Ref.Index, prey);
					continue;
				}
				if (o.Rest > 0) continue;
				Vector3 to = prey.transform.position;
				float now = (to - here).magnitude, best = now - Nearer;
				IslandObjectRef next = null;
				foreach (IslandObjectRef s in Behaviours.TargetsOf(e, o.Ref.Index, o.Spec.Spots))
				{
					if (s == null || s == o.Ref) continue;
					Vector3 at = s.transform.position;
					float d = (to - at).magnitude;
					if (d >= best || (at - here).magnitude > o.Spec.Hop) continue;
					if (near.Any(p => (p.transform.position - at).magnitude < RoomForPlayer)) continue;
					if (all.Any(x => x != o && x.Ref != null && x.Ref.gameObject.activeInHierarchy && (x.Ref.transform.position - at).magnitude < RoomForOther)) continue;
					if (near.Any(p => Sees(p, at, height, o.Ref))) continue;
					best = d;
					next = s;
				}
				if (next == null) continue;
				Vector3 look = to - next.transform.position;
				Transform parent = o.Ref.transform.parent;
				float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg + o.Spec.Turn - (parent != null ? parent.eulerAngles.y : 0f);
				Hops++;
				MechFeatures.HostPlace(e, o.Ref.Index, parent != null ? parent.InverseTransformPoint(next.transform.position) : next.transform.position, Mathf.Repeat(yaw, 360f));
			}
		}

		static float Height(IslandObjectRef r)
		{
			float top = 0.6f;
			foreach (Renderer x in r.GetComponentsInChildren<Renderer>()) if (x.enabled) top = Mathf.Max(top, x.bounds.max.y - r.transform.position.y);
			return Mathf.Min(top, 4f);
		}

		/// <summary>A player faces this place (within 60 degrees to either side) with a clear line to its foot, middle or top.</summary>
		internal static bool Sees(Network_Player p, Vector3 at, float height, IslandObjectRef self)
		{
			Vector3 eye = p.transform.position + Vector3.up * Eye, flat = at - eye, f = p.transform.forward;
			flat.y = f.y = 0f;
			if (flat.magnitude > 1f && Vector3.Angle(f, flat) > ViewAngle) return false;
			foreach (float h in new[] { 0.3f, height * 0.5f, height * 0.95f })
				if (Clear(eye, at + Vector3.up * h, self)) return true;
			return false;
		}

		static bool Clear(Vector3 from, Vector3 to, IslandObjectRef self)
		{
			Vector3 d = to - from;
			foreach (RaycastHit hit in Physics.RaycastAll(from, d.normalized, Mathf.Max(0f, d.magnitude - 0.1f), ~0, QueryTriggerInteraction.Ignore))
			{
				if (hit.collider.GetComponentInParent<Network_Player>() != null) continue;
				if (self != null && hit.collider.GetComponentInParent<IslandObjectRef>() == self) continue;
				return false;
			}
			return true;
		}

		static void Caught(IslandWorldState.Entry e, int index, Network_Player p)
		{
			Catches++;
			Debug.Log("[CUSTOM ISLANDS] Object " + index + " on '" + e.HostName + "' caught a player who wasn't looking");
			if (p.steamID.Id == MechFeatures.LocalId) { OnCaught(e, index); return; }
			IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.Mech, Name = "caught", Ids = new[] { e.Id, index }, Data = p.steamID.Id.ToString(CultureInfo.InvariantCulture) });
		}

		/// <summary>The caught player's machine: the piece's own use event.</summary>
		internal static void OnCaught(IslandWorldState.Entry e, int index)
		{
			if (e != null && e.Root != null) Behaviours.Fire(e, index, "use", true);
		}

		static void Warn(IslandWorldState.Entry e, List<One> all)
		{
			One nearest = null;
			float best = Range;
			foreach (One o in all)
			{
				if (o.Spec.SoundPath.Length == 0 || o.Spec.Seconds - Mathf.Repeat(Time.time, o.Spec.Seconds) > WarnSeconds || o.Ref == null) continue;
				foreach (Network_Player p in Players.All)
				{
					float d = p != null ? (p.transform.position - o.Ref.transform.position).magnitude : best;
					if (d >= best || !Awake(e, o)) continue;
					best = d;
					nearest = o;
				}
			}
			if (nearest == null) return;
			nextSound = Time.time + 0.95f;
			TriggerSounds.HostRun(e, true, nearest.Spec.SoundPath + "|" + nearest.Spec.Volume.ToString("0.##", CultureInfo.InvariantCulture) + "|once|near", new List<int> { nearest.Ref.Index });
		}

		internal static void Reset() { cache.Clear(); counts.Clear(); nextSound = 0f; }
	}
}
