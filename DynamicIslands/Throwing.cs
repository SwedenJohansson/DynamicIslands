using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UltimateWater;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Harmless throwing (12-30, the user's order): water balloons and cream pies for the players to throw at each other. Never any damage: who is hit gets a
	/// splash and a small push. Both are known from the start. The thrower's machine flies the thing and says what it hit; the hit player's own machine
	/// does the push (Shove); everybody sees both through the host (IslandNetMessage.Throw), who checks distance and rate. ThrowingHand.cs is the thing in
	/// the hand, ThrowingFx.cs all there is to see.
	/// </summary>
	public static class Throwing
	{
		/// <summary>For ever: they are in saves.</summary>
		public const int BalloonIndex = 29408, PieIndex = 29409;
		public const string Balloon = "DI_WaterBalloon", Pie = "DI_CreamPie", BalloonModel = "ThrowBalloon", PieModel = "ThrowPie";
		public static readonly Color[] Colours = { new Color(0.93f, 0.13f, 0.11f), new Color(0.13f, 0.42f, 0.95f), new Color(1f, 0.74f, 0.10f) };

		#region The items

		static List<Upgrade> items;
		public static List<Upgrade> Items { get { return items ?? (items = new List<Upgrade> {
			Make(BalloonIndex, Balloon, "Raw_Drumstick", "Water balloon", "ItemWaterBalloon", "Plastic 3, SeaVine 1", 6, "Full of water and good for nothing but fun. Hold the button to throw farther. It hurts nobody.", o => ThrowHand.PutBalloon(o)),
			Make(PieIndex, Pie, "ClayPlate_Sushi", "Cream pie", PieModel, "Egg 1, Coconut 1, Scrap 1", 3, "Not for eating: for a friend's face. Hold the button to throw farther. It hurts nobody.", o => ThrowHand.PutPie(o)) }); } }

		static Upgrade Make(int index, string name, string from, string label, string icon, string cost, int makes, string text, Action<GameObject> held)
		{
			var u = new Upgrade { Index = index, Name = name, BaseName = from, Display = label, Description = text, Tint = Color.white, ShineColor = Color.white, Icon = icon, Gear = true, Plain = true, CostFactor = 0, OwnCost = cost, Uses = 1, HideBase = true, Held = held };
			u.Finish = item =>
			{
				Traverse r = Traverse.Create(item.settings_recipe);
				r.Field("craftingCategory").SetValue(CraftingCategory.Tools); r.Field("categoryOrder").SetValue(890); r.Field("subCategory").SetValue(CraftRows.Own + "To throw"); r.Field("subCatergoryOrder").SetValue(index - BalloonIndex);
				r.Field("learnedFromBeginning").SetValue(true); r.Field("learnedViaBlueprint").SetValue(false); r.Field("amountToCraft").SetValue(makes); item.settings_recipe.Learned = true;
				// (neither eaten nor cooked, as their bases are)
				Item_Base plain = ItemManager.GetItemByName("Leather");
				if (plain != null) { if (plain.settings_cookable != null) item.settings_cookable = plain.settings_cookable.Clone(); if (plain.settings_consumeable != null) item.settings_consumeable = plain.settings_consumeable.Clone(); }
				Traverse.Create(item.settings_Inventory).Field("stackSize").SetValue(20);
				// (thrown by ThrowHand when the button is let go, not by Raft's click)
				Traverse s = Traverse.Create(item.settings_usable); s.Field("consumeUseAmount").SetValue(0); s.Field("animationOnUse").SetValue(PlayerAnimation.None); s.Field("allowHoldButton").SetValue(false); s.Field("useButtonCooldown").SetValue(0.2f);
			};
			return u;
		}

		#endregion

		#region Flying

		public enum What { Ground, Sea, Player, Creature }
		public const float Gravity = 9.81f, Radius = 0.09f, MaxLife = 7f, FullCharge = 0.8f, Slowest = 6f, FastestBalloon = 17f, FastestPie = 13f, Cooldown = 0.45f;

		/// <summary>One in the air. Its way is known from the start (P0, V0), in the raft's space when it was thrown aboard, so it is the same on every machine.</summary>
		public sealed class Fly
		{
			public ulong By; public int Id, Colour; public bool IsPie, Aboard, Dry, Mine, Gone; public Vector3 P0, V0, Hand; public float T; public GameObject Body;
			public Vector3 At(float t) { return P0 + V0 * t + Vector3.down * (0.5f * Gravity * t * t); }
			public Vector3 Place(float t) { return World(Aboard, At(t)); }
			public Vector3 Way(float t) { Vector3 v = V0 + Vector3.down * (Gravity * t); Transform p = PetBody.Pivot; return Aboard && p != null ? p.rotation * v : v; }
			public int Flags { get { return (IsPie ? 1 : 0) | Colour << 1 | (Aboard ? 8 : 0) | (Dry ? 16 : 0); } }
		}
		internal static Vector3 World(bool aboard, Vector3 v) { Transform p = PetBody.Pivot; return aboard && p != null ? p.TransformPoint(v) : v; }
		static Vector3 Local(bool aboard, Vector3 v) { Transform p = PetBody.Pivot; return aboard && p != null ? p.InverseTransformPoint(v) : v; }

		public static readonly List<Fly> Flying = new List<Fly>();
		static int count; static float nextThrow;
		static readonly Dictionary<ulong, int> lastSeen = new Dictionary<ulong, int>();
		static ulong Me { get { Network_Player p = RAPI.GetLocalPlayer(); return p != null ? p.steamID.Id : 0UL; } }

		/// <summary>The colour of a player's n-th balloon: by chance, but the same on every machine.</summary>
		static int ColourOf(ulong by, int n) { unchecked { uint h = (uint)by * 2654435761u ^ (uint)(n + 7) * 2246822519u; h ^= h >> 15; h *= 3266489917u; h ^= h >> 13; return (int)(h % (uint)Colours.Length); } }
		/// <summary>The one a player holds: the next to be thrown.</summary>
		internal static int NextColour(Network_Player p) { if (p == null) return 0; int n; lastSeen.TryGetValue(p.steamID.Id, out n); return ColourOf(p.steamID.Id, n + 1); }

		/// <summary>Can this machine's player throw now?</summary>
		internal static bool CanThrow(Network_Player me)
		{
			return me != null && Time.time >= nextThrow && me.PlayerScript != null && !me.PlayerScript.IsDead && CanvasHelper.ActiveMenu == MenuType.None && !PlayerItemManager.IsBusy && !(me.BedComponent != null && me.BedComponent.Sleeping);
		}

		/// <summary>This machine's player throws what it holds; charge 0-1. False: it can't here.</summary>
		internal static bool Throw(Network_Player me, bool pie, float charge, bool free = false)
		{
			Camera cam = Camera.main; if (me == null || cam == null) return false;
			if (me.PersonController.SubmersionState == SubmersionState.Full) { DynamicIslands.Notify("Not under water.", false, 3); return false; }
			string item = pie ? Pie : Balloon; if (!free && !OreHand.Holds(me, item)) return false;
			nextThrow = Time.time + Cooldown; if (!free) me.Inventory.RemoveSelectedHotSlotItem(1);
			try { me.Animator.SetAnimation(PlayerAnimation.Trigger_Plant, true); } catch (Exception e) { Once("the throwing arm", e); }
			// (a little up from where one looks: a friend ten steps away is hit by looking at him)
			Vector3 dir = (cam.transform.forward + Vector3.up * 0.10f).normalized; Launch(me, pie, cam.transform.position + cam.transform.forward * 0.25f, dir * Mathf.Lerp(Slowest, pie ? FastestPie : FastestBalloon, Mathf.Clamp01(charge))); return true;
		}

		/// <summary>One leaves this machine's player from here, this fast (world).</summary>
		internal static Fly Launch(Network_Player me, bool pie, Vector3 from, Vector3 v)
		{
			Transform pivot = PetBody.Pivot; bool aboard = pivot != null && me.transform.IsChildOf(pivot); int id = ++count; ulong by = me.steamID.Id;
			var f = new Fly { By = by, Id = id, IsPie = pie, Colour = ColourOf(by, id), Aboard = aboard, Mine = true, P0 = Local(aboard, from), V0 = aboard ? Quaternion.Inverse(pivot.rotation) * v : v };
			// (under the sea's level and yet not in the water: a dry cave)
			f.Dry = from.y < OreHand.SeaAt(from) - 0.1f; Begin(f, me);
			IslandNetwork.SendThrow(new IslandNetMessage { Name = "fly", Index = id, Count = f.Flags, Data = by.ToString(CultureInfo.InvariantCulture), Offsets = new[] { f.P0.x, f.P0.y, f.P0.z, f.V0.x, f.V0.y, f.V0.z } }, null); return f;
		}

		static void Begin(Fly f, Network_Player by)
		{
			lastSeen[f.By] = f.Id; if (Flying.Count >= 60) End(Flying[0]); f.Body = ThrowingFx.Body(f); Vector3 at = f.Place(0f); Transform hand = by != null ? by.rightHandParent : null;
			// (it is seen to leave the hand and is on its way a moment later)
			f.Hand = hand != null && (hand.position - at).sqrMagnitude < 4f ? Local(f.Aboard, hand.position) - f.P0 : Vector3.zero; Flying.Add(f); ThrowingFx.Pose(f); MonsterSounds.Play("event:/char/throw|0.8|" + (f.IsPie ? "0.9" : "1.15"), at, 1f);
		}
		static void End(Fly f) { Flying.Remove(f); if (f.Body != null) UnityEngine.Object.Destroy(f.Body); f.Body = null; }

		static readonly RaycastHit[] hits = new RaycastHit[24]; static int mask;
		static int One(LayerMask m) { int v = m; return v != 0 && (v & (v - 1)) == 0 ? v : 0; }
		/// <summary>All that is solid; not the water, the places where one can build, the players (they are measured) and what lies about.</summary>
		internal static int Solid { get { if (mask == 0) mask = ~(1 << 2 | One(LayerMasks.MASK_Water) | One(LayerMasks.MASK_BuildQuad) | One(LayerMasks.MASK_TransparentFX) | One(LayerMasks.MASK_Players) | One(LayerMasks.MASK_RemotePlayer) | One(LayerMasks.MASK_DroppedItem)); return mask; } }

		public struct Contact { public What Of; public Vector3 At, Normal; public Network_Player Who; }

		/// <summary>The first thing between two places on its way.</summary>
		internal static bool Meets(Fly f, Vector3 a, Vector3 b, out Contact c)
		{
			c = new Contact(); Vector3 d = b - a; float len = d.magnitude; if (len < 0.0001f) return false; d /= len; float best = len + 1f;
			int n = Physics.SphereCastNonAlloc(a, Radius, d, hits, len, Solid, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++)
			{
				RaycastHit h = hits[i]; if (h.collider == null || h.distance >= best || h.collider.GetComponentInParent<Network_Player>() != null) continue; bool inside = h.distance <= 0f && h.point == Vector3.zero;
				best = h.distance; c.At = inside ? a : h.point; c.Normal = inside ? -d : h.normal; c.Who = null; c.Of = h.collider.GetComponentInParent<AI_NetworkBehaviour>() != null || h.collider.GetComponentInParent<PetBody>() != null ? What.Creature : What.Ground;
			}
			foreach (Network_Player p in Players.All)
			{
				if (p == null || p.steamID.Id == f.By) continue; Vector3 feet = p.FeetPosition; float s, gap = Gap(a, d, len, feet + Vector3.up * 0.35f, feet + Vector3.up * 1.5f, out s); if (gap > 0.36f + Radius || s >= best) continue;
				best = s; Vector3 q = a + d * s, mid = new Vector3(feet.x, Mathf.Clamp(q.y, feet.y + 0.2f, feet.y + 1.75f), feet.z), off = q - mid; if (off.sqrMagnitude < 0.0001f) off = -d; off.Normalize(); c.At = mid + off * 0.28f; c.Normal = off; c.Who = p; c.Of = What.Player;
			}
			if (!f.Dry) { float sea = OreHand.SeaAt(b); if (b.y < sea && d.y < 0f) { float s = Mathf.Clamp01((a.y - sea) / Mathf.Max(0.0001f, a.y - b.y)) * len; if (s < best) { best = s; c.At = a + d * s; c.At.y = sea; c.Normal = Vector3.up; c.Who = null; c.Of = What.Sea; } } }
			return best <= len;
		}

		/// <summary>How near the way a + d*s (0-len) comes to an upright line (a player), and where.</summary>
		static float Gap(Vector3 a, Vector3 d, float len, Vector3 low, Vector3 high, out float s)
		{
			// (the line's nearest place for a place on the way, and back again: settles in a few rounds for two short straight lines)
			s = Mathf.Clamp(Vector3.Dot((low + high) * 0.5f - a, d), 0f, len); Vector3 on = low;
			for (int i = 0; i < 6; i++) { on = new Vector3(low.x, Mathf.Clamp(a.y + d.y * s, low.y, high.y), low.z); s = Mathf.Clamp(Vector3.Dot(on - a, d), 0f, len); }
			return (a + d * s - on).magnitude;
		}

		/// <summary>Every frame.</summary>
		internal static void Tick()
		{
			if (Flying.Count == 0 && !ThrowingFx.Busy) return;
			float dt = Time.deltaTime;
			for (int i = Flying.Count - 1; i >= 0; i--)
			{
				if (i >= Flying.Count) continue; Fly f = Flying[i]; float was = f.T; f.T += dt; Vector3 a = f.Place(was), b = f.Place(f.T); Contact c;
				if (f.T > MaxLife) { End(f); continue; }
				if (f.Mine) { if (Meets(f, a, b, out c)) Land(f, c); else ThrowingFx.Pose(f); }
				else if (!f.Gone) { if (Meets(f, a, b, out c)) { f.Gone = true; if (f.Body != null) f.Body.SetActive(false); } else ThrowingFx.Pose(f); }
			}
			ThrowingFx.Tick();
		}

		static void Land(Fly f, Contact c)
		{
			Vector3 way = f.Way(f.T).normalized, at = Local(f.Aboard, c.At); Quaternion back = f.Aboard && PetBody.Pivot != null ? Quaternion.Inverse(PetBody.Pivot.rotation) : Quaternion.identity; Vector3 n = back * c.Normal, w = back * way; ulong hit = c.Who != null ? c.Who.steamID.Id : 0UL;
			IslandNetwork.SendThrow(new IslandNetMessage { Name = "burst", Index = f.Id, Count = f.Flags | (int)c.Of << 5, Data = f.By.ToString(CultureInfo.InvariantCulture) + "|" + hit.ToString(CultureInfo.InvariantCulture), Offsets = new[] { at.x, at.y, at.z, n.x, n.y, n.z, w.x, w.y, w.z } }, null);
			Burst(f.By, f.Id, f.IsPie, f.Colour, c.Of, c.At, c.Normal, way, hit);
		}

		/// <summary>Tests: what the last ones hit here.</summary>
		internal static What LastWhat; internal static Vector3 LastAt; internal static int Bursts;

		/// <summary>It bursts, on every machine.</summary>
		static void Burst(ulong by, int id, bool pie, int colour, What what, Vector3 at, Vector3 n, Vector3 way, ulong hit)
		{
			Fly f = Flying.FirstOrDefault(x => x.By == by && x.Id == id); if (f != null) End(f); Bursts++; LastWhat = what; LastAt = at; Network_Player who = what == What.Player ? Players.All.FirstOrDefault(p => p != null && p.steamID.Id == hit) : null;
			ThrowingFx.Burst(pie, colour, what, at, n, way, who);
			if (!pie && what == What.Ground && Raft_Network.IsHost) Water(at);
			if (who != null && who.IsLocalPlayer) Struck(who, pie, way);
		}

		/// <summary>A balloon that comes down on a crop plot waters it (the host does it, Raft tells the others).</summary>
		static void Water(Vector3 at)
		{
			Cropplot best = null; float near = 9f; foreach (Collider c in Physics.OverlapSphere(at, 0.45f, ~0, QueryTriggerInteraction.Collide)) { Cropplot p = c.GetComponentInParent<Cropplot>(); if (p == null) continue; float d = (c.ClosestPointOnBounds(at) - at).sqrMagnitude; if (d < near) { near = d; best = p; } }
			if (best != null && best.SlotsNeedWater()) { best.AddWater(true); Watered++; }
		}
		internal static int Watered;

		#endregion

		#region Hit: a push, never damage

		/// <summary>Metres a second: one hit's push, and the most that any number of them give together; up: only one that stands, once in a while.</summary>
		public const float PushBalloon = 2.6f, PushPie = 2.1f, MostPush = 3f, Lift = 1.1f;
		static float many, liftAt; static float softUntil; static bool soft;
		internal static int Hits, Pushes; internal static Vector3 LastPush;

		internal static void Struck(Network_Player me, bool pie, Vector3 way)
		{
			Hits++; ThrowingFx.OnScreen(pie); PersonController pc = me.PersonController; string why = Stays(me); if (why != null || pc == null) { LastPush = Vector3.zero; LastStay = why; return; } LastStay = null;
			// (the second within a second gives half, the third a third...: a storm of them is still only a shove)
			Shove(pc, way, pie ? PushPie : PushBalloon);
		}
		internal static string LastStay;

		static void Shove(PersonController pc, Vector3 way, float push)
		{
			Vector3 flat = new Vector3(way.x, 0f, way.z); flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.zero; push /= 1f + many; many = Mathf.Min(many + 1f, 20f);
			Vector3 now = pc.externalVelocity + owed; now.y = 0f; Vector3 then = now + flat * push; float most = Mathf.Max(MostPush, now.magnitude); if (then.magnitude > most) then = then.normalized * most; Vector3 add = then - now;
			if (pc.IsGrounded) { if (Time.time - liftAt > 1f) { liftAt = Time.time; add.y = Lift; } soft = true; softUntil = Time.time + 6f; }
			LastPush = add; Pushes++; ThrowingFx.Wake(6.1f); bool going = owed != Vector3.zero && Time.time - owedAt < 2f; if (!going) { owed = Vector3.zero; owedAt = Time.time; } owed += add; if (!going) pc.StartCoroutine(PushOn(pc));
		}
		static Vector3 owed; static float owedAt;
		/// <summary>
		/// Raft takes the push down by the time the frame took before it moves anybody: a jerk (the first balloon's drops and sounds being
		/// loaded) ate the whole push. So it is given on the first frame that is no jerk.
		/// </summary>
		static System.Collections.IEnumerator PushOn(PersonController pc)
		{
			for (int i = 0; i < 30; i++) { yield return null; if (Time.deltaTime < 0.06f) break; }
			Vector3 give = owed; owed = Vector3.zero; if (pc != null) pc.AddExternalVelocity(give, 0.25f);
		}

		/// <summary>Why a player isn't pushed now (null: he is): on a ladder, sitting, lying, dead, carried, on a zipline, in a menu, at the wheel.</summary>
		internal static string Stays(Network_Player me)
		{
			PersonController pc = me.PersonController; if (pc == null) return "nobody"; if (me.PlayerScript != null && me.PlayerScript.IsDead) return "dead"; if (pc.climbing) return "climbing"; if (!pc.IsMovementFree) return "held"; // (a chair, a bed, being carried, a cutscene; not PersonController.lockedPivot: that is the raft itself)
			if (CanvasHelper.ActiveMenu != MenuType.None) return "menu"; if (me.BedComponent != null && me.BedComponent.Sleeping) return "asleep"; if (me.ZiplinePlayer != null && me.ZiplinePlayer.IsAttachedToZipline) return "zipline"; if (me.RessurectComponent != null && me.RessurectComponent.BeingCarried) return "carried";
			Camera cam = Camera.main; RaycastHit h; if (cam != null && Physics.Raycast(cam.transform.position, cam.transform.forward, out h, 2.5f, Solid, QueryTriggerInteraction.Collide) && h.collider.GetComponentInParent<SteeringWheel>() != null) return "at the wheel"; return null;
		}

		/// <summary>While something of it is under way (ThrowingFx.Tick): the pushes wear off; who was pushed off a roof or a cliff comes down softly.</summary>
		internal static void Settle(float dt)
		{
			many = Mathf.Max(0f, many - dt * 1.2f); if (!soft) return; Network_Player me = RAPI.GetLocalPlayer(); PersonController pc = me != null ? me.PersonController : null; if (pc == null || Time.time > softUntil || pc.SubmersionState != SubmersionState.None) { soft = false; return; }
			pc.ResetFallDuration(); if (pc.IsGrounded && Time.time > softUntil - 5.6f) soft = false;
		}

		#endregion

		#region Between the players

		sealed class Sender { public float Left = Burstful, At; public readonly Dictionary<int, float> Up = new Dictionary<int, float>(); }
		const float Burstful = 8f, PerSecond = 3f; static readonly Dictionary<ulong, Sender> senders = new Dictionary<ulong, Sender>(); internal static int Refused; internal static string LastRefused;
		static bool No(string why) { Refused++; LastRefused = why; return false; }
		static bool Sound(float[] o, int n) { if (o == null || o.Length != n) return false; foreach (float x in o) if (float.IsNaN(x) || float.IsInfinity(x)) return false; return true; }

		/// <summary>The host: may this player have thrown that? (From near himself, not faster than an arm, three a second.)</summary>
		static bool Allowed(ulong from, IslandNetMessage m)
		{
			Network_Player p = Players.All.FirstOrDefault(x => x != null && x.steamID.Id == from); if (p == null) return No("no player"); Sender s; if (!senders.TryGetValue(from, out s)) senders[from] = s = new Sender { At = Time.time }; bool aboard = (m.Count & 8) != 0;
			if (m.Name == "fly")
			{
				if (!Sound(m.Offsets, 6)) return No("numbers"); s.Left = Mathf.Min(Burstful, s.Left + (Time.time - s.At) * PerSecond); s.At = Time.time; if (s.Left < 1f) return No("rate"); Vector3 at = World(aboard, new Vector3(m.Offsets[0], m.Offsets[1], m.Offsets[2]));
				if ((at - p.transform.position).sqrMagnitude > 64f) return No("place"); if (new Vector3(m.Offsets[3], m.Offsets[4], m.Offsets[5]).magnitude > FastestBalloon * 1.1f) return No("speed");
				s.Left -= 1f; foreach (int old in s.Up.Where(x => Time.time - x.Value > MaxLife + 3f).Select(x => x.Key).ToList()) s.Up.Remove(old); s.Up[m.Index] = Time.time; return true;
			}
			if (m.Name != "burst" || !Sound(m.Offsets, 9)) return No("numbers"); if (!s.Up.Remove(m.Index)) return No("never thrown"); Vector3 to = World(aboard, new Vector3(m.Offsets[0], m.Offsets[1], m.Offsets[2])); if ((to - p.transform.position).sqrMagnitude > 80f * 80f) return No("place");
			ulong hit = Second(m.Data); if (hit != 0UL) { Network_Player q = Players.All.FirstOrDefault(x => x != null && x.steamID.Id == hit); if (q == null || hit == from || (q.transform.position - to).sqrMagnitude > 16f) return No("the hit player"); } return true;
		}
		static ulong Num(string s) { ulong x; ulong.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out x); return x; }
		static ulong Second(string data) { string[] w = (data ?? "").Split('|'); return w.Length > 1 ? Num(w[1]) : 0UL; }

		internal static void OnMessage(IslandNetMessage m, Network_UserId from)
		{
			ulong by = Num((m.Data ?? "").Split('|')[0]);
			if (Raft_Network.IsHost)
			{
				// (whoever sent it is who threw it)
				by = from.Id; if (!Allowed(by, m)) return; ulong hit = Second(m.Data); m.Data = by.ToString(CultureInfo.InvariantCulture) + (m.Name == "burst" ? "|" + hit.ToString(CultureInfo.InvariantCulture) : ""); Show(m, by); IslandNetwork.SendThrow(m, null); return;
			}
			if (by == Me) return; Show(m, by);
		}

		static void Show(IslandNetMessage m, ulong by)
		{
			bool pie = (m.Count & 1) != 0, aboard = (m.Count & 8) != 0; int colour = Mathf.Clamp(m.Count >> 1 & 3, 0, Colours.Length - 1); float[] o = m.Offsets;
			if (m.Name == "fly")
			{
				if (!Sound(o, 6)) return; Begin(new Fly { By = by, Id = m.Index, IsPie = pie, Colour = colour, Aboard = aboard, Dry = (m.Count & 16) != 0, P0 = new Vector3(o[0], o[1], o[2]), V0 = new Vector3(o[3], o[4], o[5]) }, Players.All.FirstOrDefault(p => p != null && p.steamID.Id == by));
			}
			else if (m.Name == "burst")
			{
				if (!Sound(o, 9)) return; Quaternion turn = aboard && PetBody.Pivot != null ? PetBody.Pivot.rotation : Quaternion.identity; Vector3 n = turn * new Vector3(o[3], o[4], o[5]), w = turn * new Vector3(o[6], o[7], o[8]);
				Burst(by, m.Index, pie, colour, (What)Mathf.Clamp(m.Count >> 5 & 3, 0, 3), World(aboard, new Vector3(o[0], o[1], o[2])), n.sqrMagnitude > 0.01f ? n.normalized : Vector3.up, w.sqrMagnitude > 0.01f ? w.normalized : Vector3.forward, Second(m.Data));
			}
		}

		#endregion

		static readonly HashSet<string> told = new HashSet<string>();
		internal static void Once(string what, Exception e) { if (told.Add(what)) Debug.LogWarning("[CUSTOM ISLANDS] [throw] " + what + ": " + e.Message); }

		/// <summary>Raft moves the world back to the middle now and then: what flies outside the raft goes with it (its splats hang on what they hit).</summary>
		static void Shift(Vector3 by) { foreach (Fly f in Flying) if (!f.Aboard) f.P0 -= by; }
		static bool listens;
		internal static void Listen() { if (listens) return; listens = true; WorldShiftManager.OnWorldShift += Shift; }

		/// <summary>Another world, or none.</summary>
		internal static void Reset()
		{
			if (listens) { listens = false; WorldShiftManager.OnWorldShift -= Shift; }
			foreach (Fly f in Flying.ToList()) End(f); ThrowingFx.Clear(); senders.Clear(); lastSeen.Clear(); many = 0f; soft = false; nextThrow = 0f;
		}
	}
}
