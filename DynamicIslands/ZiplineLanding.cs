using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The end of a zipline on a custom island sets its rider down on the floor the rope is fixed to (12-25). Raft fixes the
	/// rope to the floor itself and hangs the rider 1.2 m under it, so its own ride ends well only where the ground comes up
	/// under a falling rope. Everywhere else:
	///   - a deck or tower: the rider met its side, bounced, ran back and hung in the air (Wirewalker: 12 and 18 m up);
	///   - a fast ride at a low frame rate: more than the 0.4 m Raft looks ahead in one frame, so through the ground and out
	///     under the island (The Green Room, Supper for Eight).
	///   - a slack rope: it dips under its lower end, and the rider ran back and hung over nothing (The Tin Moon Fair: 15 m short).
	/// On the way to the lower end a ride keeps Creep m/s at least (not with the electric tool: its rider drives). Three rules, for either end (an electric tool rides up as well), once the rider has been Away m from it:
	///   feet     within TouchNear m of the end, a floor at the rider's feet or above them: off, on that floor;
	///   end      within EndNear m of the end, or stopped or turned by something within StopNear m of it: up onto the floor by the rope's
	///            end, in a short swing (Swing seconds);
	///   neither  Raft's own ride, as before (jump lets go anywhere).
	/// And how it begins: Raft hooks the player on at the rope's nearest point, whatever is there. By the lower end, or on a deck, that is with the
	/// body in the ground: he hung in it, and jumping off left him under the island (The Green Room, 12-25, with the electric tool). So he is hooked
	/// on at the nearest point where he fits (HookFar m at most), and whoever lets go with a floor between rope and feet is put on that floor.
	/// On the way a rider whose feet would go into the ground pulls them up (Lift, Hang m at most): a rope 1.3-2 m over a slope set him down in the
	/// middle of the ride (Cooling Spire, 33 m short).
	/// Raft's own islands and the lines players build are left alone. Each player's own game does it for that player.
	/// </summary>
	public static class ZiplineLanding
	{
		public const float Away = 5f, TouchNear = 9f, EndNear = 1.2f, StopNear = 6f, FeetUnder = 0.88f, FloorOff = 3f, Swing = 0.35f, Creep = 3f, HookFar = 12f, Clear = 6f, Hang = 1.19f;

		static readonly FieldInfo pointA = AccessTools.Field(typeof(MeshPath_Zipline_Landmark), "pointA"), pointB = AccessTools.Field(typeof(MeshPath_Zipline_Landmark), "pointB"),
			hangField = AccessTools.Field(typeof(ZiplinePlayer), "zipplineYOffset");
		static MeshPath_Zipline riding;
		static readonly bool[] left = new bool[2], coming = new bool[2];
		static readonly float[] last = new float[2], start = new float[2];
		static readonly RaycastHit[] hits = new RaycastHit[24];
		static readonly Collider[] near = new Collider[24];
		static Transform swingEnd;
		static Vector3 swingFrom, swingTo;
		static float swing;
		static bool fits;
		static float lift, own;
		static Vector3 before;

		/// <summary>How the last ride ended ("feet", "end", or "" for Raft's own way) - tests.</summary>
		public static string LastWay = "";
		/// <summary>Tests: the electric tool driven along the rope's points (1 = to its last, -1 = to its first), 0 = the real keys.</summary>
		public static float TestWalk;

		static Transform End(MeshPath_Zipline_Landmark line, int e)
		{
			FieldInfo f = e == 0 ? pointA : pointB;
			return f != null ? f.GetValue(line) as Transform : null;
		}

		/// <summary>After each step of the local player's ride.</summary>
		internal static void Step(ZiplinePlayer zp, MeshPath_Zipline path, Network_Player p, ref float speed, bool motor)
		{
			var line = path as MeshPath_Zipline_Landmark;
			if (line == null || p == null || !p.IsLocalPlayer) return;
			if (riding != path)
			{
				riding = path;
				LastWay = "";
				for (int e = 0; e < 2; e++) { left[e] = coming[e] = false; last[e] = float.MaxValue; }
				Down(zp);
				before = p.transform.position;
			}
			if (swingEnd != null || line.GetComponentInParent<IslandInfoTag>() == null) return;
			// (where the rider would hang without Lift: the ends are told by that)
			Vector3 at = p.transform.position + Vector3.down * lift;
			Transform a = End(line, 0), b = End(line, 1);
			for (int e = 0; e < 2; e++)
			{
				Transform end = e == 0 ? a : b, other = e == 0 ? b : a;
				if (end == null || other == null) continue;
				float d = Flat(at, end.position);
				// (the ride's first step: nothing to compare with yet. Raft may hook the rider on at the rope's second point, 5.5 m along
				// a long one: that looked like coming on and turning, and The Final Square's ride ended where it began)
				if (last[e] == float.MaxValue) { last[e] = start[e] = d; left[e] = d > StopNear + 1f; continue; }
				bool turned = coming[e] && d > last[e] + 0.001f;
				if (Mathf.Abs(d - last[e]) > 0.001f) coming[e] = d < last[e];
				last[e] = d;
				if (d > Away && d > start[e] + 1.5f) left[e] = true;
				bool lower = end.position.y < other.position.y;
				if (!left[e] && !(fits && lower)) continue;
				// (home: a plain tool can't climb. Hooked on at the lower end, its rider swings out in the rope's sag and would hang there, over nothing
				// at a tower: when he comes back he is set on the floor he came from)
				bool home = left[e] || !zp.ViableForMotorUsage;
				if (!motor && coming[e] && lower && d < 0.7f * Flat(end.position, other.position) && Mathf.Abs(speed) < Creep && speed != 0f) speed = Creep * Mathf.Sign(speed);
				Vector3 floor;
				if (d < TouchNear && coming[e] && Mathf.Abs(at.y - end.position.y) < FloorOff + 1f && Touches(p, line, at, end.position.y, out floor)
					// (the end's own floor, or the ground on the way to it - not a landing 2.4 m under a tower's top)
					&& Mathf.Abs(floor.y - end.position.y) < 0.6f + 0.45f * d) { Off(zp, p, end, floor, "feet"); return; }
				if (home && ((d < EndNear && coming[e]) || (turned && d < StopNear)) && ByEnd(p, line, end.position, at, out floor)) { Off(zp, p, end, floor, "end"); return; }
			}
			Lift(zp, p, line, at);
		}

		/// <summary>The feet kept over the ground and whatever stands level under the rope. Raft looks 0.4 m ahead from the height the rider hangs at
		/// and lets go when it meets the ground, so that height itself is raised (from the next step on), and the rider with it.</summary>
		static void Lift(ZiplinePlayer zp, Network_Player p, MeshPath_Zipline line, Vector3 at)
		{
			if (hangField == null) return;
			Vector3 on = at - before;
			before = at;
			on = on.sqrMagnitude > 0.000001f && on.sqrMagnitude < 25f ? on.normalized : Vector3.zero;
			Vector3 flat = new Vector3(on.x, 0f, on.z);
			float want = 0f;
			int mask = ~(1 << LayerMask.NameToLayer("LocalPlayer"));
			for (float ahead = 0f; ahead < 2.1f; ahead += 0.5f)
			{
				int n = Physics.RaycastNonAlloc(at + flat * ahead + Vector3.up * (Hang + 0.1f), Vector3.down, hits, Hang + 0.1f + FeetUnder, mask, QueryTriggerInteraction.Ignore);
				for (int i = 0; i < n; i++) if (hits[i].collider != null && hits[i].normal.y > 0.5f && !NotSolid(hits[i].collider, p, line)) want = Mathf.Max(want, hits[i].point.y + 0.06f - (at.y - FeetUnder));
				if (on == Vector3.zero) break;
			}
			float to = Mathf.MoveTowards(lift, Mathf.Min(want, Hang), (want > lift ? 7f : 2f) * Time.deltaTime);
			// (never so low that Raft's own look ahead meets the ground: a fast ride on a slow computer)
			for (int k = 0; k < 8 && on != Vector3.zero && to < Hang; k++)
			{
				bool meets = false;
				int n = Physics.RaycastNonAlloc(at + Vector3.up * to, on, hits, 0.5f, mask, QueryTriggerInteraction.Ignore);
				for (int i = 0; i < n && !meets; i++) meets = hits[i].collider != null && hits[i].normal.y > 0.5f && !NotSolid(hits[i].collider, p, line);
				if (!meets) break;
				to = Mathf.Min(Hang, to + 0.15f);
			}
			if (own == 0f) own = (float)hangField.GetValue(zp);
			if (to != lift) hangField.SetValue(zp, own + to);
			lift = to;
		}

		/// <summary>The ride is over: the next one hangs at Raft's own height again.</summary>
		internal static void Down(ZiplinePlayer zp)
		{
			if (lift != 0f && own != 0f && zp != null) hangField.SetValue(zp, own);
			lift = 0f;
		}

		/// <summary>Raft is about to bounce the rider off something: true when that was the end's own deck, and they stand on it now.</summary>
		internal static bool Stopped(ZiplinePlayer zp, MeshPath_Zipline path, Network_Player p)
		{
			var line = path as MeshPath_Zipline_Landmark;
			if (line == null || riding != path || swingEnd != null || p == null || !p.IsLocalPlayer || line.GetComponentInParent<IslandInfoTag>() == null) return false;
			for (int e = 0; e < 2; e++)
			{
				Transform end = End(line, e);
				Vector3 floor;
				if (end == null || !left[e] || !coming[e] || Flat(p.transform.position, end.position) > StopNear) continue;
				if (ByEnd(p, line, end.position, p.transform.position, out floor)) { Off(zp, p, end, floor, "end"); return true; }
			}
			return false;
		}

		static float Flat(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }

		/// <summary>The highest floor between the rider's head and feet: solid, about level, at the height of the rope's end.</summary>
		static bool Touches(Network_Player p, MeshPath_Zipline line, Vector3 at, float endY, out Vector3 floor)
		{
			return Floor(p, line, new Vector3(at.x, at.y + 1.6f, at.z), 1.6f + FeetUnder, endY, 0.7f, out floor);
		}

		/// <summary>A place to stand by the rope's end: past it, beside it, before it, on it.</summary>
		static bool ByEnd(Network_Player p, MeshPath_Zipline line, Vector3 end, Vector3 from, out Vector3 floor)
		{
			Vector3 on = new Vector3(end.x - from.x, 0f, end.z - from.z);
			on = on.sqrMagnitude > 0.01f ? on.normalized : Vector3.forward;
			Vector3 side = new Vector3(on.z, 0f, -on.x);
			foreach (float r in new[] { 1f, 1.7f })
				foreach (Vector3 to in new[] { on, side, -side, -on })
					if (Floor(p, line, end + to * r + Vector3.up * 1.8f, 2.8f, end.y, 0.8f, out floor)) return true;
			return Floor(p, line, end + Vector3.up * 1.8f, 2.8f, end.y, 0.7f, out floor);
		}

		static bool Floor(Network_Player p, MeshPath_Zipline line, Vector3 from, float reach, float endY, float level, out Vector3 floor)
		{
			floor = Vector3.zero;
			int mask = ~(1 << LayerMask.NameToLayer("LocalPlayer"));
			int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, reach, mask, QueryTriggerInteraction.Ignore);
			float best = float.MinValue;
			for (int i = 0; i < n; i++)
			{
				RaycastHit h = hits[i];
				if (h.collider == null || h.normal.y < level || h.point.y <= best || Mathf.Abs(h.point.y - endY) > FloorOff || NotSolid(h.collider, p, line)) continue;
				best = h.point.y;
				floor = h.point;
			}
			if (best == float.MinValue) return false;
			// (room for a player there: not in a post, a wall or under a low beam)
			n = Physics.OverlapCapsuleNonAlloc(floor + Vector3.up * 0.5f, floor + Vector3.up * 1.5f, 0.28f, near, mask, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) if (near[i] != null && !(near[i] is TerrainCollider) && !NotSolid(near[i], p, line)) return false;
			return true;
		}

		static bool NotSolid(Collider c, Network_Player p, MeshPath_Zipline line)
		{
			return c.transform.IsChildOf(p.transform) || c.transform.IsChildOf(line.transform) || c.GetComponentInParent<Network_Player>() != null;
		}

		static void Off(ZiplinePlayer zp, Network_Player p, Transform end, Vector3 floor, string way)
		{
			LastWay = way;
			Vector3 to = floor + Vector3.up * (FeetUnder + 0.08f);
			if (way == "feet") { Done(zp, p, to); return; }
			// (the swing is part of the ride: Raft holds the player on the rope meanwhile, and the ride's own step waits - SwingStep.
			// Kept from the rope's end, so a world shift in the middle takes it along)
			swingEnd = end;
			swingFrom = p.transform.position - end.position;
			swingTo = to - end.position;
			swing = 0f;
		}

		static void Done(ZiplinePlayer zp, Network_Player p, Vector3 to)
		{
			riding = null;
			swingEnd = null;
			zp.DetachFromCurrentZipline(false);
			Impact(zp);
			PlayerMove.To(p, to);
		}

		/// <summary>One frame of the swing up over the deck's edge and down onto it; false when there is none (Raft's ride goes on).</summary>
		internal static bool SwingStep(ZiplinePlayer zp, MeshPath_Zipline path, Network_Player p)
		{
			if (swingEnd == null || riding != path || p == null || !p.IsLocalPlayer) return false;
			swing += Time.deltaTime / Swing;
			if (swing >= 1f) { Done(zp, p, swingEnd.position + swingTo); return true; }
			float top = Mathf.Max(swingFrom.y, swingTo.y) + 0.35f, flat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, swing));
			float y = swing < 0.6f ? Mathf.Lerp(swingFrom.y, top, Mathf.SmoothStep(0f, 1f, swing / 0.6f)) : Mathf.Lerp(top, swingTo.y, (swing - 0.6f) / 0.4f);
			p.transform.position = swingEnd.position + new Vector3(Mathf.Lerp(swingFrom.x, swingTo.x, flat), y, Mathf.Lerp(swingFrom.z, swingTo.z, flat));
			return true;
		}

		/// <summary>A new ride (the same line taken twice: the last ride's marks would end it at once).</summary>
		internal static void NewRide(ZiplinePlayer zp)
		{
			Down(zp);
			riding = null;
			swingEnd = null;
		}

		/// <summary>The local player takes hold of a line: at the nearest point of the rope where there is room to hang.</summary>
		internal static void HookOn(ZiplinePlayer zp, MeshPath_Zipline path, Network_Player p)
		{
			NewRide(zp);
			fits = false;
			var line = path as MeshPath_Zipline_Landmark;
			if (line == null || p == null || zp.IsAttachedToZipline || line.GetComponentInParent<IslandInfoTag>() == null) return;
			List<Vector3> rope = ZiplineEnds.Rope(line);
			if (rope.Count < 3) return;
			Vector3 at = p.transform.position;
			int n = 0;
			for (int i = 1; i < rope.Count; i++) if ((rope[i] - at).sqrMagnitude < (rope[n] - at).sqrMagnitude) n = i;
			for (int k = 0; k < rope.Count; k++)
				for (int way = 1; way >= (k == 0 ? 1 : -1); way -= 2)
				{
					int i = n + k * way;
					if (i < 0 || i >= rope.Count || (rope[i] - rope[n]).magnitude > HookFar || !Hangs(p, line, rope[i]) || !Out(p, line, rope, i)) continue;
					fits = true;
					if (k > 0) p.transform.position = rope[i];
					return;
				}
		}

		/// <summary>Room for a rider under this point of the rope: no floor between it and the feet, nothing solid at the body.</summary>
		static bool Hangs(Network_Player p, MeshPath_Zipline line, Vector3 rope)
		{
			int mask = ~(1 << LayerMask.NameToLayer("LocalPlayer"));
			int n = Physics.RaycastNonAlloc(rope + Vector3.up * 0.4f, Vector3.down, hits, 0.4f + Hang + FeetUnder, mask, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) if (hits[i].collider != null && !NotSolid(hits[i].collider, p, line)) return false;
			return Free(p, line, rope, 0.28f, 0.55f);
		}

		static bool Free(Network_Player p, MeshPath_Zipline line, Vector3 rope, float r, float under)
		{
			int mask = ~(1 << LayerMask.NameToLayer("LocalPlayer"));
			Vector3 at = rope + Vector3.down * Hang;
			int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.down * under, at + Vector3.up * 0.55f, r, near, mask, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) if (near[i] != null && !NotSolid(near[i], p, line)) return false;
			return true;
		}

		/// <summary>The way from here along the rope, off the end it is near, is free for Clear m. (A steep rope from a walled deck goes down through the
		/// deck and out through the tower's wall: hooked on inside, the rider ran into that wall and hung there - Sealkeeper Spire, 12-25.)</summary>
		static bool Out(Network_Player p, MeshPath_Zipline line, List<Vector3> rope, int from)
		{
			int way = from < rope.Count / 2 ? 1 : -1;
			float gone = 0f;
			for (int i = from; i + way >= 0 && i + way < rope.Count && gone < Clear; i += way)
			{
				float len = Vector3.Distance(rope[i], rope[i + way]);
				for (float s = 0.3f; s < len && gone + s < Clear; s += 0.3f) if (!Free(p, line, Vector3.Lerp(rope[i], rope[i + way], s / len), 0.2f, -0.1f)) return false;
				gone += len;
			}
			return true;
		}

		/// <summary>1 when the player looks to the rope's last point, -1 to its first - as Raft reads the walk key on a rope.</summary>
		internal static float Facing(MeshPath_Zipline path, Network_Player p)
		{
			if (path == null || path.points == null || path.points.Count < 2) return 1f;
			return Vector3.Angle(p.playerPivot.forward, path.GetWorldPointPositionFromIndex(path.points.Count - 1) - path.GetWorldPointPositionFromIndex(0)) > 90f ? -1f : 1f;
		}

		/// <summary>The line the local player rides, for LetGo.</summary>
		internal static MeshPath_Zipline_Landmark Riding(Network_Player p) { return riding != null && p != null && p.IsLocalPlayer ? riding as MeshPath_Zipline_Landmark : null; }

		/// <summary>The rider let go (jump, or Raft's own way): with a floor between the rope and the feet, onto that floor.</summary>
		internal static void LetGo(MeshPath_Zipline_Landmark line, Network_Player p, Vector3 at)
		{
			Vector3 floor;
			if (line == null || line.GetComponentInParent<IslandInfoTag>() == null || !Touches(p, line, at, at.y, out floor) || floor.y < at.y - FeetUnder + 0.05f) return;
			PlayerMove.To(p, floor + Vector3.up * (FeetUnder + 0.08f));
		}

		/// <summary>Raft's own thud of a landing.</summary>
		static void Impact(ZiplinePlayer zp)
		{
			try
			{
				object sounds = AccessTools.Field(typeof(ZiplinePlayer), "soundManager").GetValue(zp);
				MethodInfo play = sounds != null ? AccessTools.Method(sounds.GetType(), "PlayOneShotNetworked") : null;
				if (play == null) return;
				ParameterInfo[] ps = play.GetParameters();
				var args = new object[ps.Length];
				args[0] = AccessTools.Field(typeof(ZiplinePlayer), "er_ZiplineImpact").GetValue(zp);
				args[1] = zp.transform.position;
				for (int i = 2; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
				play.Invoke(sounds, args);
			}
			catch { }
		}
	}

	[HarmonyPatch(typeof(ZiplinePlayer), "UpdateZiplineMovement")]
	static class ZiplineLandingPatch
	{
		static bool Prefix(ZiplinePlayer __instance, MeshPath_Zipline ___ziplinePath, Network_Player ___player, ref float ___movementInput, ref bool ___usingMotor)
		{
			if (ZiplineLanding.TestWalk != 0f && ___player != null && ___player.IsLocalPlayer) { ___movementInput = ZiplineLanding.TestWalk * ZiplineLanding.Facing(___ziplinePath, ___player); ___usingMotor = true; }
			try { return ___ziplinePath == null || !ZiplineLanding.SwingStep(__instance, ___ziplinePath, ___player); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The end of a zipline: " + e.Message); ZiplineLanding.NewRide(__instance); return true; }
		}

		static void Postfix(ZiplinePlayer __instance, MeshPath_Zipline ___ziplinePath, Network_Player ___player, ref float ___ziplineSpeed, bool ___usingMotor)
		{
			try { if (___ziplinePath != null) ZiplineLanding.Step(__instance, ___ziplinePath, ___player, ref ___ziplineSpeed, ___usingMotor); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The end of a zipline: " + e.Message); }
		}
	}

	[HarmonyPatch(typeof(ZiplinePlayer), "BounceZiplineSpeed")]
	static class ZiplineStopPatch
	{
		static bool Prefix(ZiplinePlayer __instance, MeshPath_Zipline ___ziplinePath, Network_Player ___player)
		{
			try { return ___ziplinePath == null || !ZiplineLanding.Stopped(__instance, ___ziplinePath, ___player); }
			catch { return true; }
		}
	}

	[HarmonyPatch(typeof(ZiplinePlayer), "AttachToZipline")]
	static class ZiplineNewRidePatch
	{
		static void Prefix(ZiplinePlayer __instance, MeshPath_Zipline ziplinePath, Network_Player ___player)
		{
			if (___player != null && !___player.IsLocalPlayer) return;
			try { ZiplineLanding.HookOn(__instance, ziplinePath, ___player); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The start of a zipline: " + e.Message); }
		}
	}

	[HarmonyPatch(typeof(ZiplinePlayer), "DetachFromCurrentZipline")]
	static class ZiplineLetGoPatch
	{
		static void Prefix(Network_Player ___player, out KeyValuePair<MeshPath_Zipline_Landmark, Vector3> __state)
		{
			__state = new KeyValuePair<MeshPath_Zipline_Landmark, Vector3>(ZiplineLanding.Riding(___player), ___player != null ? ___player.transform.position : Vector3.zero);
		}

		static void Postfix(ZiplinePlayer __instance, Network_Player ___player, KeyValuePair<MeshPath_Zipline_Landmark, Vector3> __state)
		{
			if (___player != null && ___player.IsLocalPlayer) ZiplineLanding.Down(__instance);
			try { if (__state.Key != null) ZiplineLanding.LetGo(__state.Key, ___player, __state.Value); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Off a zipline: " + e.Message); }
		}
	}
}
