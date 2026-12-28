using System;
using System.Collections.Generic;
using System.Linq;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Quest step kinds of The Drowned Gambit (12-16) about what one player does with eyes, feet and light:
	///   - "look" ("Look at"): target = object (obj.name), or object@zone to stand in; count = seconds the view is kept on it.
	///   - "still" ("Stand still"): target = a trigger zone; count = seconds without moving (looking around is fine).
	///   - "dark" ("Stay in the dark"): target = a trigger zone; count = seconds in it with no headlight worn.
	/// Each player's machine watches its own player (only it knows the view) and reports the finished step as a deed, like
	/// "reach" (QuestTracker.Event), so it moves on for everyone. The seconds start again when the player stops.
	/// </summary>
	public static class QuestSenseSteps
	{
		public const string Look = "look", Still = "still", Dark = "dark";
		public static readonly string[] Kinds = { Look, Still, Dark };
		public static bool Is(string type) { return type == Look || type == Still || type == Dark; }

		/// <summary>How far off the middle of the view the object may be, and how far a player standing still may drift (the sea
		/// moves a swimmer; a walk is well over it).</summary>
		public const float LookAngle = 7f, StillDrift = 0.6f, StillDriftUp = 1.5f;
		const float Every = 0.2f;
		/// <summary>The looked-at object's event when a "look" step with it is done, and the zone's when a "still" or "dark" step in it is (shared actions once).</summary>
		public const string Event = "look";

		class Hold { public float Since, Seen; public Vector3 At; }
		/// <summary>The steps this player is doing now, by island, quest and step.</summary>
		static readonly Dictionary<string, Hold> holds = new Dictionary<string, Hold>();
		static float next;
		/// <summary>Tests: a headlight worn or not, in place of the real one (null: the real one).</summary>
		public static bool? TestLight;

		static string KeyOf(IslandWorldState.Entry e, int n, int step) { return e.Id + ":" + n + ":" + step; }

		/// <summary>"object@zone" apart (zone "" when none is named).</summary>
		public static void Split(string type, string target, out string thing, out string zone)
		{
			target = (target ?? "").Trim();
			if (type != Look) { thing = ""; zone = target; return; }
			int at = target.LastIndexOf('@');
			thing = at < 0 ? target : target.Substring(0, at).Trim();
			zone = at < 0 ? "" : target.Substring(at + 1).Trim();
		}

		/// <summary>Seconds of the step this player has kept up (the quest panel).</summary>
		internal static int Progress(IslandWorldState.Entry e, int n, int step, int need)
		{
			Hold h;
			return e != null && holds.TryGetValue(KeyOf(e, n, step), out h) && Time.time - h.Seen < 1f ? Mathf.Clamp(Mathf.FloorToInt(Time.time - h.Since), 0, need) : 0;
		}

		/// <summary>Every frame (DynamicIslands.Update); looks five times a second.</summary>
		public static void Tick()
		{
			if (!LoadSceneManager.IsGameSceneLoaded) { holds.Clear(); return; }
			if (Time.time < next && next - Time.time <= Every) return;
			next = Time.time + Every;
			Network_Player p = RAPI.GetLocalPlayer();
			if (p == null || (p.PlayerScript != null && p.PlayerScript.IsDead)) { holds.Clear(); return; }
			foreach (IslandWorldState.Entry e in IslandWorldState.Islands.ToList())
			{
				if (e.Root == null) continue;
				int count = QuestTracker.QuestsOf(e);
				for (int n = 0; n < count; n++)
				{
					IslandQuest q = QuestTracker.QuestOf(e, n);
					int step = QuestTracker.StepOf(e, n);
					if (!q.Exists || step >= q.Steps.Count || !Is(q.Steps[step].Type)) continue;
					IslandQuest.Step s = q.Steps[step];
					string key = KeyOf(e, n, step);
					if (!Doing(e, s, p)) { holds.Remove(key); continue; }
					Hold h;
					Vector3 at = p.transform.position - e.Root.transform.position;
					if (!holds.TryGetValue(key, out h) || Time.time - h.Seen > 1f || (s.Type == Still && Moved(h.At, at))) holds[key] = h = new Hold { Since = Time.time, At = at };
					h.Seen = Time.time;
					if (Time.time - h.Since < Mathf.Max(1, s.Count)) continue;
					holds.Remove(key);
					QuestTracker.Event(e, n, s.Type, s.Target, Mathf.Max(1, s.Count));
					SetOff(e, s);
				}
			}
		}

		/// <summary>A "look", "still" or "dark" step done: the looked-at object's "look" event, or the zone's (Tick; and
		/// QuestSkip 12-23, a skipped step: the painted wall it takes away - before, a skip left it standing). True when one fired.</summary>
		internal static bool SetOff(IslandWorldState.Entry e, IslandQuest.Step s)
		{
			if (e == null || e.Root == null || s == null || !Is(s.Type)) return false;
			string thing, zone;
			Split(s.Type, s.Target, out thing, out zone);
			if (s.Type != Look)
			{
				// (standing still or in the dark: the event of the zone itself - the glow worms come out)
				TriggerZone where = zone.Length > 0 ? GapWorld.FindZone(e, -1, zone) : null;
				IslandObjectRef at2 = where == null ? null : where.GetComponent<IslandObjectRef>();
				if (at2 == null) return false;
				Behaviours.Fire(e, at2.Index, Event, true);
				return true;
			}
			foreach (IslandObjectRef r in Behaviours.ChildCache<IslandObjectRef>.Of(e.Root))
				if (r != null && r.gameObject.activeInHierarchy && (r.Name ?? "").Trim().Equals(thing, StringComparison.OrdinalIgnoreCase)) { Behaviours.Fire(e, r.Index, Event, true); return true; }
			return false;
		}

		static bool Moved(Vector3 from, Vector3 to)
		{
			float up = Mathf.Abs(to.y - from.y);
			to.y = from.y;
			return up > StillDriftUp || (to - from).sqrMagnitude > StillDrift * StillDrift;
		}

		/// <summary>Whether the player does what the step asks right now.</summary>
		static bool Doing(IslandWorldState.Entry e, IslandQuest.Step s, Network_Player p)
		{
			string thing, zone;
			Split(s.Type, s.Target, out thing, out zone);
			if (zone.Length > 0)
			{
				TriggerZone z = GapWorld.FindZone(e, -1, zone);
				if (z == null || (p.transform.position - z.transform.position).sqrMagnitude > z.Radius * z.Radius) return false;
			}
			else if (s.Type != Look) return false;
			else
			{
				// (no zone named: anywhere on the island or close off its shore)
				Vector3 d = p.transform.position - e.Root.transform.position;
				d.y = 0f;
				if (d.magnitude > Mathf.Max(0f, CustomIslandSpawner.LandRadius(e.Name)) + 60f) return false;
			}
			if (s.Type == Dark) return !(TestLight ?? GapChecks.Wears("HeadLight*"));
			return s.Type != Look || LooksAt(e, thing, p);
		}

		/// <summary>An object of that name shown now and in the middle of the view (its place or the middle of what is seen of it).</summary>
		static bool LooksAt(IslandWorldState.Entry e, string thing, Network_Player p)
		{
			Transform cam = p.CameraTransform;
			if (cam == null || thing.Length == 0) return false;
			foreach (IslandObjectRef r in Behaviours.ChildCache<IslandObjectRef>.Of(e.Root))
			{
				if (r == null || !r.gameObject.activeInHierarchy || !(r.Name ?? "").Trim().Equals(thing, StringComparison.OrdinalIgnoreCase)) continue;
				if (InView(cam, r.transform.position)) return true;
				foreach (Renderer d in r.GetComponentsInChildren<Renderer>())
					if (d.enabled && InView(cam, d.bounds.center)) return true;
			}
			return false;
		}

		static bool InView(Transform cam, Vector3 at) { return Vector3.Angle(cam.forward, at - cam.position) <= LookAngle; }

		/// <summary>A step's words (Step.Describe), or null.</summary>
		internal static string Describe(string type, string target, int count)
		{
			if (!Is(type)) return null;
			string thing, zone;
			Split(type, target, out thing, out zone);
			if (type == Look) return "Look at " + (thing.Length > 0 ? thing : "something") + (zone.Length > 0 ? " from " + zone : "");
			string where = zone.Length > 0 ? " in " + zone : "";
			return (type == Still ? "Stand still" + where : "Stay in the dark" + where + ", headlight off") + " for " + Mathf.Max(1, count) + (count > 1 ? " seconds" : " second");
		}

		/// <summary>What is wrong with a step of these kinds (null = fine; plan check). zones = the island's zone ids, names = its objects' names.</summary>
		public static string StepProblem(ICollection<string> zones, ICollection<string> names, string type, string target, int count)
		{
			if (!Is(type)) return null;
			string thing, zone;
			Split(type, target, out thing, out zone);
			if (type == Look && thing.Length == 0) return "it names no object to look at (object or object@zone)";
			if (type == Look && names != null && !names.Contains(thing)) return "the island has no object named '" + thing + "' to look at";
			if (type != Look && zone.Length == 0) return "it names no trigger zone to stand in";
			if (zone.Length > 0 && zones != null && !zones.Contains(zone)) return "the island has no trigger zone '" + zone + "'" + (zones.Count > 0 ? " (it has " + string.Join(", ", zones.ToArray()) + ")" : "");
			if (count > 60) return "it wants " + count + " seconds; keep it to 60 or less";
			return null;
		}

		/// <summary>A target after its object's or zone's name changed, or null when it doesn't name it (EditorRenames).</summary>
		internal static string Renamed(string type, string target, bool ofZone, string from, string to)
		{
			if (!Is(type)) return null;
			string thing, zone;
			Split(type, target, out thing, out zone);
			if (!(ofZone ? zone : thing).Equals(from, StringComparison.OrdinalIgnoreCase)) return null;
			if (ofZone) zone = to; else thing = to;
			return type != Look ? zone : thing + (zone.Length > 0 ? "@" + zone : "");
		}

		/// <summary>The names the quest editor's list offers, or null.</summary>
		internal static List<DropList.Option> NamesFor(string type, IEnumerable<EditorGameObject> all)
		{
			if (!Is(type)) return null;
			bool look = type == Look;
			return all.Where(g => look || g.GameObjectName == ContentCatalog.TriggerZone).Select(g => ObjectProps.Get(g.Props, look ? BehaviourProps.Name : ObjectProps.ZoneId).Trim()).Where(n => n.Length > 0)
				.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
				.Select(n => new DropList.Option(n, n, look ? "An object on this island with that name; add @zone to say where to stand" : "A trigger zone on this island")).ToList();
		}
	}
}
