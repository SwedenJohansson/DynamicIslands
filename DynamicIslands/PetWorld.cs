using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The life of the raft's animals (host): hunger, death, growing up, young, what they give; the trays and what lies on the raft. Kept in the world's own
	/// mod file ("pet", "tray" and "gift" lines), never in Raft's save: a world opened without the mod just has cluckers. The host tells every player.
	/// </summary>
	public static class PetWorld
	{
		/// <summary>Host: one tame animal. Days are Raft's.</summary>
		public sealed class Life
		{
			public uint Index; public PetKind Kind; public float Age = 1f, Fed = 0.6f, Starved, Pair, Gift; public PetBody Body;
			/// <summary>Its bed (the block's number, 0: none), whether it has found the way there, and how much of a day it is still well rested.</summary>
			public uint Bed; public bool BedFound; public float BedLost, Rested; public bool Told, Warned; public float Lost;
			public bool Hungry { get { return Fed <= 0f; } }
		}
		/// <summary>Something an animal has laid down on the raft.</summary>
		public sealed class Laid { public int Id; public string Item, Kind; public Vector3 At; public float Turn; public PetGift Shown; internal int Bad; internal float Later; }

		static readonly Dictionary<uint, Life> lives = new Dictionary<uint, Life>(); static readonly Dictionary<uint, int> trays = new Dictionary<uint, int>(); static readonly List<Laid> laid = new List<Laid>(); static int nextLaid = 1;
		public static IEnumerable<Life> Lives { get { return lives.Values; } }
		public static IList<Laid> Gifts { get { return laid.AsReadOnly(); } }
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
		internal static void Log(string s) { Debug.Log("[CUSTOM ISLANDS] [pets] " + s); }

		internal static void Reset()
		{
			lives.Clear(); trays.Clear(); known.Clear(); asWas.Clear(); foreach (Laid g in laid) if (g.Shown != null) UnityEngine.Object.Destroy(g.Shown.gameObject); laid.Clear(); nextLaid = 1; inWorld = nextLies = 0f; lastHour = -1f; owed = 0f; hungryNow.Clear(); dyingNow.Clear(); PetFloor.Clear(); owners.Clear(); bedsSent = ""; wasNight = null; toldBeds.Clear(); PetSkills.Reset();
		}

		#region Saved with the world

		static string N(float f) { return f.ToString("0.###", Inv); }
		static float F(string s) { float f; return float.TryParse(s, NumberStyles.Float, Inv, out f) ? f : 0f; }

		/// <summary>Tests: loads a world as Raft does without the mod: nobody knows the animals, and our lines stay in the file as they were.</summary>
		internal static bool Unknown; static readonly List<string> asWas = new List<string>();
		internal static bool ReadLine(string key, string value)
		{
			if (Unknown) { bool ours = key == "pet" || key == "tray" || key == "gift"; if (ours) asWas.Add("@" + key + "=" + value); return ours; }
			string[] f = (value ?? "").Trim().Split(':'); uint i;
			switch (key)
			{
				case "pet":
					PetKind k = f.Length > 6 ? PetKinds.Of(f[1]) : null; if (k == null || !uint.TryParse(f[0], out i)) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] A saved animal can't be read: " + value); return true; }
					lives[i] = new Life { Index = i, Kind = k, Age = Mathf.Clamp01(F(f[2])), Fed = F(f[3]), Starved = F(f[4]), Pair = F(f[5]), Gift = F(f[6]) }; if (f.Length > 9) { uint bed; if (uint.TryParse(f[7], out bed)) lives[i].Bed = bed; lives[i].BedFound = f[8] == "1"; lives[i].Rested = Mathf.Clamp01(F(f[9])); } lives[i].Told = lives[i].Hungry; lives[i].Warned = lives[i].Starved > PetKinds.DiesAfter - PetKinds.LastWarning; return true;
				case "tray": if (f.Length > 1 && uint.TryParse(f[0], out i)) trays[i] = Mathf.Clamp((int)F(f[1]), 0, PetKinds.TrayHolds); return true;
				case "gift": Laid g = Parse(f); if (g != null) { laid.Add(g); nextLaid = Mathf.Max(nextLaid, g.Id + 1); } return true;
			}
			return false;
		}
		static string Line(Laid g) { return string.Join(":", new[] { g.Id.ToString(Inv), g.Item, g.Kind, N(g.At.x), N(g.At.y), N(g.At.z), N(g.Turn) }); }
		static Laid Parse(string[] f) { int id; return f.Length < 7 || !int.TryParse(f[0], out id) ? null : new Laid { Id = id, Item = f[1], Kind = f[2], At = new Vector3(F(f[3]), F(f[4]), F(f[5])), Turn = F(f[6]) }; }

		internal static IEnumerable<string> WriteLines()
		{
			var l = new List<string>(); if (!Raft_Network.IsHost) return l; if (Unknown) return asWas;
			foreach (Life x in lives.Values) l.Add("@pet=" + string.Join(":", new[] { x.Index.ToString(Inv), x.Kind.Name, N(x.Age), N(x.Fed), N(x.Starved), N(x.Pair), N(x.Gift), x.Bed.ToString(Inv), x.BedFound ? "1" : "0", N(x.Rested) }));
			foreach (KeyValuePair<uint, int> t in trays) if (t.Value > 0) l.Add("@tray=" + t.Key.ToString(Inv) + ":" + t.Value); foreach (Laid g in laid) l.Add("@gift=" + Line(g)); return l;
		}
		internal static bool HasState { get { return asWas.Count > 0 || lives.Count > 0 || trays.Values.Any(v => v > 0) || laid.Count > 0; } }

		#endregion

		#region The clock

		static float lastHour = -1f, owed, next, nextEffect, nextLook;
		/// <summary>Tests: the animals' days go so many times as fast.</summary>
		internal static float TestSpeed = 1f;
		/// <summary>Tests: nothing to eat anywhere; none gets hungry.</summary>
		internal static bool EmptyForTest, StayFedForTest;

		/// <summary>How much of a day has gone since the last look (a night slept away counts as a night).</summary>
		static float Days(float dt)
		{
			float h = GapBehaviours.TestHour.HasValue ? -1f : GapBehaviours.Hour; if (h < 0f) { lastHour = -1f; return dt / 1200f * TestSpeed; }
			if (lastHour < 0f) { lastHour = h; return 0f; } float d = h - lastHour; if (d < -12f) d += 24f; lastHour = h; return d <= 0f || d > 14f ? 0f : d / 24f * TestSpeed;
		}

		static bool Feeds { get { try { return GameManager.GameMode != GameMode.Creative; } catch { return true; } } }
		static bool InWorld { get { return PetBody.Pivot != null && RAPI.GetLocalPlayer() != null; } }

		/// <summary>Every frame (DynamicIslands.Update).</summary>
		internal static void Tick()
		{
			if (Time.time > nextEffect) { nextEffect = Time.time + 0.5f; Near(0.5f); }
			if (!Raft_Network.IsHost) { TryKnown(); return; }
			if (!InWorld) { lastHour = -1f; inWorld = 0f; return; } owed += Days(Time.deltaTime); if (Time.time < next) return; next = Time.time + 0.5f; float days = owed; owed = 0f;
			Attach(); try { Beds(); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [pets] beds: " + e); } foreach (Life l in lives.Values.ToList()) { try { Live(l, days); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [pets] " + l.Kind.Label + " #" + l.Index + ": " + e); } }
			try { Young(days); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [pets] young: " + e); } Tell(); ShowGifts();
			try { Settle(); } catch (Exception e) { nextLies = Time.time + 30f; Debug.LogError("[CUSTOM ISLANDS] [pets] what lies there: " + e); }
			try { PetSkills.Tick(); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [pets] skills: " + e); }
		}

		/// <summary>Saved animals get their looks again once Raft has made them; one just tamed begins its life here.</summary>
		static void Attach()
		{
			foreach (Life l in lives.Values.ToList())
			{
				if (l.Body != null) { l.Lost = 0f; continue; } AI_NetworkBehaviour ai = null; try { ai = NetworkIDManager.GetNetworkIDFromObjectIndex<AI_NetworkBehaviour>(l.Index); } catch { }
				if (ai != null && ai.behaviourType == PetKinds.Carrier) { l.Body = PetBody.Put(ai, l.Kind, l.Age); if (l.Body != null) { l.Body.Hungry = l.Hungry; l.Body.Rested = l.Rested > 0f; TellPet(l.Body); continue; } }
				l.Lost += 0.5f; if (l.Lost > 40f) { lives.Remove(l.Index); Log("the " + l.Kind.Label + " #" + l.Index + " is gone from the world"); }
			}
			foreach (PetBody b in PetBody.All.ToList()) if (b != null && b.Tame && !b.Dead && !(b.Ai.networkEntity != null && b.Ai.networkEntity.IsDead) && b.Index != 0 && !lives.ContainsKey(b.Index)) { lives[b.Index] = new Life { Index = b.Index, Kind = b.Kind, Body = b, Age = b.Age, Gift = b.Kind.GivesDays }; Log("a " + b.Kind.Label + " #" + b.Index + " is tame"); }
		}

		static void Live(Life l, float days)
		{
			PetBody b = l.Body; if (b == null || b.Dead) return; if (l.Rested > 0f) l.Rested = Mathf.Max(0f, l.Rested - days); float well = l.Rested > 0f ? PetKinds.RestedGain : 1f; if (b.Rested != l.Rested > 0f) { b.Rested = l.Rested > 0f; TellPet(b); }
			if (l.Age < 1f) { l.Age = Mathf.Min(1f, l.Age + days / PetKinds.GrowsIn * well * OreWorld.Growth(b.transform.position)); if (l.Age >= 1f) OreWorld.Grown(b.transform.position); if (l.Age >= 1f || Mathf.Abs(l.Age - b.Age) > 0.04f) { b.Age = l.Age; TellPet(b); } }
			// (hunger and what it gives only on the raft: one in a net, in somebody's arms or on an island waits)
			if (!b.OnRaft || !Feeds) return; bool was = l.Hungry;
			if (StayFedForTest) l.Fed = 1f; else if (l.Fed > 0f) l.Fed -= days / PetKinds.HungryAfter / well * OreWorld.Hunger(l.Index); else l.Starved += days;
			if (l.Hungry != was) { b.Hungry = l.Hungry; TellPet(b); }
			if (l.Hungry)
			{
				if (!l.Told) { l.Told = true; hungryNow.Add(b); } if (!l.Warned && l.Starved > PetKinds.DiesAfter - PetKinds.LastWarning) { l.Warned = true; dyingNow.Add(b); }
				if (l.Starved >= PetKinds.DiesAfter) { Say(b.Called + " has died of hunger."); Kill(b); } return;
			}
			if (l.Age >= 1f && l.Kind.Gives.Length > 0 && l.Kind.GivesDays > 0f) { l.Gift -= days * well; if (l.Gift <= 0f && !Night(b)) { if (Lay(b)) l.Gift = l.Kind.GivesDays * UnityEngine.Random.Range(0.85f, 1.15f); else l.Gift = 0.02f; } }
		}
		/// <summary>Host: amber balm on an animal: full, well, and no longer starving. False when it needs nothing.</summary>
		internal static bool Tend(uint index)
		{
			Life l; if (!lives.TryGetValue(index, out l) || l.Body == null || l.Body.Dead) return false; Network_Entity e = l.Body.Ai != null ? l.Body.Ai.networkEntity : null; bool hurt = e != null && e.stat_health != null && e.stat_health.Value < e.stat_health.Max * 0.98f; if (!hurt && l.Fed > 0.7f) return false;
			if (hurt) e.stat_health.Value = e.stat_health.Max; l.Fed = 1f; l.Starved = 0f; l.Told = l.Warned = false; if (l.Body.Hungry) { l.Body.Hungry = false; TellPet(l.Body); } return true;
		}
		static bool Night(PetBody b) { return b.Mood == PetMood.Sleep; }

		/// <summary>Raft's own way to die, with nobody's hand in it.</summary>
		internal static void Kill(PetBody b) { Network_Host h = ComponentManager<Network_Host>.Value; if (h != null && b.Ai.networkEntity != null) h.DamageEntity(b.Ai.networkEntity, b.transform, 9999f, b.Middle, Vector3.up, EntityType.None, null); }

		/// <summary>Host, from its death: what it leaves lies there at once.</summary>
		internal static void Died(PetBody b)
		{
			Life l; float age = b.Age; if (lives.TryGetValue(b.Index, out l)) { age = l.Age; lives.Remove(b.Index); } if (age < 0.5f) return; Transform pivot = PetBody.Pivot; bool raft = pivot != null && b.transform.parent == pivot; int n = 0;
			foreach (KeyValuePair<string, int> x in b.Kind.Leaves) for (int i = 0; i < x.Value; i++)
			{
				Item_Base item = ItemManager.GetItemByName(x.Key); if (item == null) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] Raft has no item " + x.Key); continue; } float a = n++ * 2.4f + 0.6f; Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.22f;
				if (raft) Put(b, x.Key, b.Brain.At + off, true); else Helper.DropItem(new ItemInstance(item, 1, item.MaxUses), b.Middle + off, Vector3.up * 0.3f, false);
			}
			Log("a " + b.Kind.Label + " #" + b.Index + " died, " + n + " things left" + (raft ? "" : " (not on the raft)"));
		}

		#endregion

		#region Hungry: said once to everybody

		static readonly List<PetBody> hungryNow = new List<PetBody>(), dyingNow = new List<PetBody>();

		static void Tell()
		{
			if (Time.time < nextLook) return; nextLook = Time.time + 2f; Many(hungryNow, "is hungry", "are hungry"); Many(dyingNow, "will soon die of hunger", "will soon die of hunger");
		}
		static string Wants(PetDiet d) { return d == PetDiet.Grass ? "it needs grown grass in a grass plot on its floor" : d == PetDiet.Meat ? "put meat or fish in a meat tray on its floor" : d == PetDiet.Greens ? "put vegetables or fruit in a greens tray on its floor" : "put food in a meat or greens tray on its floor"; }
		/// <summary>One line for all that eat the same.</summary>
		static void Many(List<PetBody> all, string one, string more)
		{
			all.RemoveAll(b => b == null || b.Dead || !b.Hungry); if (all.Count == 0) return;
			foreach (List<PetBody> l in all.GroupBy(b => b.Kind.Eats).Select(g => g.ToList()))
			{
				List<string> names = l.Select(b => b.Called).Distinct().ToList(); PetBody first = l[0]; string rest = Wants(first.Kind.Eats); if (l.Count > 1) rest = rest.Replace("it needs", "they need").Replace("its floor", "their floor");
				string who = names.Count == 1 && l.Count > 1 ? l.Count + " of your " + first.Kind.Plural : names.Count > 3 ? l.Count + " of your animals" : names.Count > 1 ? names[0] + string.Join("", names.Skip(1).Take(names.Count - 2).Select(n => ", " + Low(n)).ToArray()) + " and " + Low(names[names.Count - 1]) : names[0]; Say(who + " " + (l.Count == 1 ? one : more) + ": " + rest + ".");
			}
			all.Clear();
		}
		static string Low(string s) { return s.StartsWith("Your ", StringComparison.Ordinal) ? "your " + s.Substring(5) : s; }

		/// <summary>Tests: what was said last.</summary>
		public static string Said = ""; public static readonly List<string> AllSaid = new List<string>();
		internal static void TellAll(string text) { Say(text); }
		/// <summary>Host: one of its sounds, on every machine.</summary>
		internal static void TellSound(PetBody b, string what) { b.Sound(what); Send("sound", b.Index.ToString(Inv) + ":" + what, 0, 0); }
		static void Say(string text) { Said = text; AllSaid.Add(text); if (AllSaid.Count > 60) AllSaid.RemoveAt(0); DynamicIslands.Notify(text, false, 7); IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.Pets, Name = "say", Data = text }); }

		#endregion

		#region Young

		/// <summary>How many tame ones live on the raft.</summary>
		public static int Count(PetKind k) { return lives.Values.Count(l => (k == null || l.Kind == k) && l.Body != null && !l.Body.Dead); }

		static void Young(float days)
		{
			if (days <= 0f || !Feeds) return;
			foreach (PetKind k in PetKinds.All)
			{
				List<Life> ready = lives.Values.Where(l => l.Kind == k && l.Age >= 1f && !l.Hungry && l.Body != null && l.Body.OnRaft && l.Body.Brain.Running).OrderBy(l => l.Index).ToList(); if (ready.Count < 2) continue;
				while (ready.Count > 1)
				{
					Life a = ready[0]; ready.RemoveAt(0); Life o = ready.FirstOrDefault(x => Mathf.Abs(x.Body.Brain.FloorY - a.Body.Brain.FloorY) < 0.3f); if (o == null) continue; ready.Remove(o);
					a.Pair += days; o.Pair = 0f; if (a.Pair < k.YoungDays) continue; if (Count(k) >= PetKinds.MostOfAKind || Count(null) >= PetKinds.MostInAll) { a.Pair = k.YoungDays; continue; }
					// (a bed of its own for the young one: 12-29)
					PetThing bed = FreeBed(k, a.Body.Brain.FloorY, a.Body.Brain.At, null); if (bed == null) { a.Pair = k.YoungDays; if (toldBeds.Add(k.Name)) Say("Your " + k.Plural + " will have a young one when there is a free " + PetItems.BedName(k.Bed) + " on their floor."); continue; }
					a.Pair = 0f; Vector3 at = Vector3.Lerp(a.Body.Brain.At, o.Body.Brain.At, 0.15f); at.y = a.Body.Brain.FloorY; PetBody y = Spawn(k, at, a.Body.transform.eulerAngles.y, 0f, 0.8f); if (y != null) { lives[y.Index].Bed = bed.Index; Log("a young " + k.Label + " #" + y.Index); Say(a.Body.Name == null && o.Body.Name == null ? "A young " + k.Label.ToLowerInvariant() + " was born on your raft." : a.Body.Called + " and " + Low(o.Body.Called) + " have had a young one."); }
				}
			}
		}

		/// <summary>Host: a tame animal on the raft at a place in its space.</summary>
		public static PetBody Spawn(PetKind k, Vector3 at, float turn, float age, float fed)
		{
			Transform pivot = PetBody.Pivot; Network_Host_Entities host = ComponentManager<Network_Host_Entities>.Value; Raft_Network net = ComponentManager<Raft_Network>.Value; if (!Raft_Network.IsHost || pivot == null || host == null) return null; Vector3 w = pivot.TransformPoint(at);
			AI_NetworkBehaviour ai = host.CreateAINetworkBehaviour(PetKinds.Carrier, w, 1f, SaveAndLoad.GetUniqueObjectIndex(), SaveAndLoad.GetUniqueObjectIndex(), null); PetBody b = PetBody.Put(ai, k, age); if (b == null) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] Raft made no animal for a " + k.Label); return null; }
			b.transform.SetParent(pivot, true); if (b.Move != null && b.Move.model != null) b.Move.model.rotation = Quaternion.Euler(0f, turn, 0f); lives[b.Index] = new Life { Index = b.Index, Kind = k, Body = b, Age = age, Fed = fed, Gift = k.GivesDays }; TellPet(b);
			if (net != null) net.RPC(new Message_CreateAINetworkBehaviour(Messages.CreateAINetworkBehaviour, net.NetworkIDManager, host.ObjectIndex, w, ai, null), Target.Other, Steamworks.EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
			b.Ai.QuickTameLate(); return b;
		}

		/// <summary>Host: a basket was put down on the raft: the animal climbs out and the basket is gone.</summary>
		internal static void Open(Block basket, PetKind k)
		{
			Transform pivot = PetBody.Pivot; if (pivot == null || basket == null) return; Vector3 at = pivot.InverseTransformPoint(basket.transform.position); float turn = basket.transform.eulerAngles.y; BlockCreator.RemoveBlockNetwork(basket, null, false);
			PetFloor.Clear(); PetBody b = Spawn(k, at, turn, 1f, 0.6f); if (b != null) Log("a " + k.Label + " #" + b.Index + " climbs out of its basket at " + at.ToString("F1"));
		}

		#endregion

		#region Beds

		/// <summary>Which bed is whose (bed, animal): every machine. The host's lives say it.</summary>
		static readonly Dictionary<uint, uint> owners = new Dictionary<uint, uint>(); static string bedsSent = ""; static bool? wasNight; static readonly HashSet<string> toldBeds = new HashSet<string>();
		public static uint OwnerOf(uint bed) { uint p; return owners.TryGetValue(bed, out p) ? p : 0u; }
		static string BedLines() { return string.Join(";", owners.OrderBy(o => o.Key).Select(o => o.Key.ToString(Inv) + ":" + o.Value.ToString(Inv)).ToArray()); }
		static void TakeBeds(string data) { owners.Clear(); foreach (string s in (data ?? "").Split(';')) { string[] f = s.Split(':'); uint b, p; if (f.Length > 1 && uint.TryParse(f[0], out b) && uint.TryParse(f[1], out p)) owners[b] = p; } }

		static PetThing BedOf(uint bed) { if (bed != 0) foreach (PetThing t in PetThing.Beds) if (t != null && t.Placed && t.Index == bed) return t; return null; }
		/// <summary>The animal's own bed, when it stands there.</summary>
		internal static PetThing BedOf(PetBody b) { Life l = LifeOf(b); return l != null ? BedOf(l.Bed) : null; }
		static bool OnFloor(PetThing t, float y) { return t.transform.IsChildOf(PetBody.Pivot) && Mathf.Abs(t.Floor.y - y) < 0.6f; }

		/// <summary>The nearest bed for its kind on that floor that is nobody's.</summary>
		static PetThing FreeBed(PetKind k, float floor, Vector3 at, PetBrain not)
		{
			PetThing best = null; float near = float.MaxValue; foreach (PetThing t in PetThing.Beds) { if (t == null || !t.Placed || t.Index == 0 || t.Bed != k.Bed || !OnFloor(t, floor) || lives.Values.Any(l => l.Bed == t.Index) || not != null && !not.WouldTry(t)) continue; float d = (t.Floor - at).sqrMagnitude; if (d < near) { near = d; best = t; } } return best;
		}

		/// <summary>Host, twice a second: an animal without a bed takes a free one of its floor, one whose bed is gone or on another floor gives it up; in the morning all with a bed are well rested.</summary>
		static void Beds()
		{
			bool night = PetBrain.Night, morning = wasNight == true && !night; wasNight = night;
			foreach (Life l in lives.Values)
			{
				if (l.Body == null || l.Body.Dead) continue; if (!l.Body.OnRaft || !l.Body.Brain.Running) { if (l.Bed != 0 && l.Body.Carried) l.BedFound = false; continue; } PetThing t = BedOf(l.Bed);
				if (l.Bed != 0) { if (t == null) { l.BedLost += 0.5f; if (l.BedLost > 6f) Drop(l); } else { l.BedLost = 0f; if (!OnFloor(t, l.Body.Brain.FloorY)) Drop(l); } }
				if (l.Bed == 0 && PetThing.Beds.Count > 0 && (t = FreeBed(l.Kind, l.Body.Brain.FloorY, l.Body.Brain.At, l.Body.Brain)) != null) { l.Bed = t.Index; l.BedFound = false; l.BedLost = 0f; l.Body.Brain.TryBed(); Log("the " + l.Kind.Label + " #" + l.Index + " takes the " + t.Label.ToLowerInvariant() + " #" + t.Index); }
				if (morning && l.Bed != 0 && l.BedFound) l.Rested = 1f;
			}
			owners.Clear(); foreach (Life l in lives.Values) if (l.Bed != 0) owners[l.Bed] = l.Index; string now = BedLines(); if (now != bedsSent) { bedsSent = now; Send("beds", now, 0, 0); }
		}
		static void Drop(Life l) { l.Bed = 0; l.BedFound = false; l.BedLost = 0f; }
		/// <summary>Its way to its bed: found, or there is none (the bed is free for another).</summary>
		internal static void WayToBed(PetBody b, bool found) { Life l = LifeOf(b); if (l == null) return; if (found) l.BedFound = true; else Drop(l); }

		/// <summary>What a bed says to who looks at it.</summary>
		internal static string BedSays(PetThing t)
		{
			PetBody b = Find(OwnerOf(t.Index)); if (b != null) return t.Label + ": " + (b.Called.StartsWith("Your ", StringComparison.Ordinal) ? "your " + b.Called.Substring(5) : b.Called) + " sleeps here" + (b.Rested ? " (well rested)" : "");
			return t.Label + ": free - for a " + string.Join(", ", PetKinds.All.Where(k => k.Bed == t.Bed && k.Made).Select(k => k.Label.ToLowerInvariant()).ToArray()) + " on this floor";
		}

		#endregion

		#region Food

		public static bool WantsFood(PetBody b) { Life l; return b != null && lives.TryGetValue(b.Index, out l) && l.Fed < 0.25f && Feeds; }
		public static Life LifeOf(PetBody b) { Life l; return b != null && lives.TryGetValue(b.Index, out l) ? l : null; }

		/// <summary>Host: it has eaten a portion.</summary>
		internal static void Ate(PetBody b)
		{
			Life l = LifeOf(b); if (l == null) return; bool was = l.Hungry; l.Fed = 1f; l.Starved = 0f; l.Told = l.Warned = false; b.Hungry = false; if (was) TellPet(b); TellSound(b, "eat"); Log("the " + b.Kind.Label + " #" + b.Index + " has eaten");
		}

		/// <summary>All that is there to eat for it on the raft now.</summary>
		internal static List<PetFood> FoodFor(PetBody b)
		{
			var all = new List<PetFood>(); Transform pivot = PetBody.Pivot; PetDiet d = b.Kind.Eats; if (pivot == null || EmptyForTest) return all;
			if ((d & (PetDiet.Meat | PetDiet.Greens)) != 0) foreach (PetThing t in PetThing.Trays) if (t != null && t.Placed && Holds(t.Index) > 0 && (d & (t.Meat ? PetDiet.Meat : PetDiet.Greens)) != 0 && t.transform.IsChildOf(pivot)) { PetThing x = t; all.Add(new PetFood { Thing = x, At = pivot.InverseTransformPoint(x.transform.position), Reach = 0.26f, There = () => x != null && x.Placed && Holds(x.Index) > 0, Take = () => Eat(x) }); }
			if ((d & PetDiet.Grass) != 0) foreach (Cropplot c in Plots()) { if (c == null || !c.transform.IsChildOf(pivot)) continue; foreach (PlantationSlot s in c.GetSlots()) { if (s == null || !IsGrass(s.plant)) continue; PlantationSlot x = s; Plant p = s.plant; all.Add(new PetFood { Thing = p, At = pivot.InverseTransformPoint(p.transform.position), Reach = 0.34f, There = () => x != null && x.plant == p && IsGrass(p), Take = () => Graze(p) }); } }
			return all;
		}

		static Item_Base grass; static PlantManager plants;
		static IEnumerable<Cropplot> Plots() { List<Cropplot> l = null; try { l = PlantManager.allCropplots; } catch { } return l ?? new List<Cropplot>(); }
		/// <summary>What Raft's own clucker eats, grown.</summary>
		static bool IsGrass(Plant p)
		{
			if (p == null || p.item == null || !p.FullyGrown()) return false; if (grass == null) { foreach (PetBody b in PetBody.All) { AI_State_Domestic_Eat e = b != null ? b.GetComponentInChildren<AI_State_Domestic_Eat>(true) : null; if (e != null) { grass = Traverse.Create(e).Field("itemToEat").GetValue<Item_Base>(); break; } } if (grass == null) return false; Log("grass is " + grass.UniqueName); }
			return p.item.UniqueIndex == grass.UniqueIndex;
		}
		static bool Graze(Plant p)
		{
			if (!IsGrass(p)) return false; if (plants == null) { Network_Player me = RAPI.GetLocalPlayer(); plants = me != null ? me.PlantManager : null; } if (plants == null) return false; Raft_Network net = ComponentManager<Raft_Network>.Value;
			net.RPC(new Message_HarvestPlant(Messages.PlantManager_HarvestPlant, plants, p, false), Target.Other, Steamworks.EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game); plants.Harvest(p, false); return true;
		}

		/// <summary>How many portions a tray holds.</summary>
		public static int Holds(uint tray) { int n; return trays.TryGetValue(tray, out n) ? n : 0; }
		static void SetTray(uint tray, int n) { trays[tray] = Mathf.Clamp(n, 0, PetKinds.TrayHolds); Send("tray", null, unchecked((int)tray), trays[tray]); }
		static bool Eat(PetThing t) { int n = Holds(t.Index); if (n <= 0) return false; SetTray(t.Index, n - 1); return true; }
		internal static void Removed(uint tray) { if (!trays.Remove(tray) || !Raft_Network.IsHost) return; }

		/// <summary>May this go in that tray?</summary>
		public static bool Fits(Item_Base item, bool meat)
		{
			if (item == null) return false; string n = item.UniqueName; bool greens = n == "Raw_Potato" || n == "Cooked_Potato" || n == "Raw_Beet" || n == "Cooked_Beet" || Greens.Contains(n); if (!meat) return greens;
			return !greens && (n.StartsWith("Raw_", StringComparison.Ordinal) || n.StartsWith("Cooked_", StringComparison.Ordinal) || n.StartsWith("DI_Raw", StringComparison.Ordinal) || n.StartsWith("DI_Cooked", StringComparison.Ordinal));
		}
		static readonly HashSet<string> Greens = new HashSet<string> { "Banana", "Berries_Red", "Mango", "Pineapple", "Strawberry", "Watermelon", "Coconut", "Chili", "Turmeric", "Juniper", "CaveMushroom" };

		/// <summary>This machine's player puts one piece from the hand in a tray: the host has the say, and only then it leaves the hand.</summary>
		internal static void Put(PetThing t, Item_Base item) { ulong me = Me; if (Raft_Network.IsHost) Give(t.Index, item.UniqueName, me); else IslandNetwork.SendToTheHost(new IslandNetMessage { Kind = IslandNetMessage.Pets, Name = "put", Data = item.UniqueName, Index = unchecked((int)t.Index) }); }
		static ulong Me { get { try { return RAPI.GetLocalPlayer().steamID.Id; } catch { return 0; } } }
		static void Give(uint tray, string item, ulong player)
		{
			PetThing t = PetThing.Trays.FirstOrDefault(x => x != null && x.Placed && x.Index == tray); Item_Base i = ItemManager.GetItemByName(item); if (t == null || !Fits(i, t.Meat) || Holds(tray) >= PetKinds.TrayHolds) return;
			SetTray(tray, Holds(tray) + 1); if (player == Me) TakeFromHand(item); else Send("putok", item + ":" + player.ToString(Inv), 0, 0);
		}
		static void TakeFromHand(string item) { Network_Player p = RAPI.GetLocalPlayer(); if (p == null) return; ItemInstance h = p.Inventory.GetSelectedHotbarItem(); if (h != null && h.UniqueName == item) p.Inventory.RemoveSelectedHotSlotItem(1); else p.Inventory.RemoveItem(item, 1); }

		#endregion

		#region What they lay down

		/// <summary>Lays one of its things beside it. False: enough of them lie there already.</summary>
		static bool Lay(PetBody b)
		{
			if (laid.Count(g => g.Kind == b.Kind.Name) >= PetKinds.MostGifts) return false; int all = b.Kind.Gives.Sum(g => g.Value), r = UnityEngine.Random.Range(0, all); string item = null; foreach (KeyValuePair<string, int> g in b.Kind.Gives) { if (r < g.Value) { item = g.Key; break; } r -= g.Value; }
			if (ItemManager.GetItemByName(item) == null) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] Raft has no item " + item); return true; } float a = UnityEngine.Random.Range(0f, 6.28f); Vector3 at = b.Brain.At + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (b.Kind.Radius + 0.12f); Put(b, item, at, false); Log("the " + b.Kind.Label + " #" + b.Index + " lays down " + item); return true;
		}
		static void Put(PetBody b, string item, Vector3 at, bool left)
		{
			// (the floor under the animal itself: it may lie in a bed, or be on its way in or out)
			float y; if (PetFloor.Under(b.Brain.At, 0.1f, 14f, out y, true)) at.y = y; var g = new Laid { Id = nextLaid++, Item = item, Kind = left ? "" : b.Kind.Name, At = at, Turn = UnityEngine.Random.Range(0f, 360f) }; laid.Add(g); ShowGifts(); Vector3 to; if (g.Shown != null && Spot(g, at, out to)) { g.At = to; g.Shown.At(); } SendGifts();
		}

		static float Wide(Laid g) { Vector3 s = g.Shown != null ? g.Shown.Size : new Vector3(0.3f, 0.3f, 0.3f); return new Vector2(s.x, s.z).magnitude / 2f; }
		static float High(Laid g) { return g.Shown != null ? g.Shown.Size.y : 0.3f; }
		static bool Touch(Laid g, Vector3 at, Laid o) { return o != g && Flat(o.At - at) < Wide(g) + Wide(o) - 0.02f && at.y < o.At.y + High(o) - 0.02f && o.At.y < at.y + High(g) - 0.02f; }
		static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

		/// <summary>Where a thing can lie, nearest to a place on a floor: level floor under all of it, nothing of the raft and no other thing in it. No room: on another thing. No floor: on the floor below, or the nearest there is.</summary>
		static bool Spot(Laid g, Vector3 near, out Vector3 to)
		{
			float y; to = near; if (Round(g, near, out to)) return true; if (PetFloor.Under(near, 0.1f, 14f, out y, true) && near.y - y > 0.05f && Round(g, new Vector3(near.x, y, near.z), out to)) return true;
			var floors = new List<Vector3>(); foreach (Block o in BlockCreator.GetPlacedBlocks()) { if (o == null || o.buildableItem == null || !(Block.IsBlockIndexFoundation(o.buildableItem.UniqueIndex) || Block.IsBlockIndexFloor(o.buildableItem.UniqueIndex))) continue; Vector3 p = PetBody.Pivot.InverseTransformPoint(o.transform.position); if (PetFloor.Under(p, 0.4f, 0.4f, out y, true)) floors.Add(new Vector3(p.x, y, p.z)); }
			floors.Sort((a, b) => (a - near).sqrMagnitude.CompareTo((b - near).sqrMagnitude)); foreach (Vector3 p in floors.Take(60)) if (Free(g, p, 0.03f, out to)) return true;
			// (a raft full of things: on top of what lies there)
			foreach (Vector3 p in floors.Take(20)) { if (!PetFloor.Lies(p, g.Turn, g.Shown.Size, 0.03f, out y)) continue; to = new Vector3(p.x, y, p.z); for (int i = 0; i < 12; i++) { Laid under = null; foreach (Laid o in laid) if (Touch(g, to, o)) under = o; if (under == null) return true; to.y = under.At.y + High(under); } }
			return false;
		}
		static bool Free(Laid g, Vector3 p, float from, out Vector3 to) { float y; to = p; if (laid.Any(o => Touch(g, p, o)) || !PetFloor.Lies(p, g.Turn, g.Shown.Size, from, out y)) return false; to.y = y; return !laid.Any(o => Touch(g, new Vector3(p.x, y, p.z), o)); }
		static bool Round(Laid g, Vector3 near, out Vector3 to)
		{
			// (second: floors with a rim or a step on them)
			to = near; foreach (float from in new[] { 0.03f, 0.13f }) for (int ring = 0; ring <= 14; ring++) { int n = ring == 0 ? 1 : 4 + ring * 2; for (int i = 0; i < n; i++) { float a = (i + ring * 0.38f) * Mathf.PI * 2f / n; if (Free(g, near + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (ring * 0.15f), from, out to)) return true; } }
			return false;
		}

		/// <summary>Does it lie well where it is? (On the floor or on another thing, and neither in anything nor in the air.)</summary>
		static bool LiesWell(Laid g)
		{
			float y; if (laid.Any(o => Touch(g, g.At, o))) return false; if (PetFloor.Lies(g.At, g.Turn, g.Shown.Size, 0.13f, out y)) { if (Mathf.Abs(y - g.At.y) < 0.02f) return true; } return laid.Any(o => o != g && Flat(o.At - g.At) < Wide(g) + Wide(o) - 0.02f && Mathf.Abs(o.At.y + High(o) - g.At.y) < 0.02f);
		}

		static float inWorld, nextLies; static int lookAt;
		/// <summary>Host, twice a second, one thing at a time: the floor may be gone, something may have been built there, or a world from before 12-30 has it hanging over a bed. Then it is laid anew. (Three looks: not while the raft is still being built up or something is only held there.)</summary>
		static void Settle()
		{
			inWorld += 0.5f; if (inWorld < 8f || laid.Count == 0 || Time.time < nextLies) return; Laid g = laid.FirstOrDefault(x => x.Bad > 0 && Time.time > x.Later) ?? laid[lookAt++ % laid.Count]; if (g.Shown == null || Time.time < g.Later) return; if (LiesWell(g)) { g.Bad = 0; return; } if (++g.Bad < 3) return; g.Bad = 0;
			Vector3 to, from = g.At; float y; if (PetFloor.Under(from, 0.1f, 1.2f, out y, true)) from.y = y; if (!Spot(g, from, out to)) { g.Later = Time.time + 30f; return; } Log("the " + g.Item + " that lay at " + g.At.ToString("F2") + " lies at " + to.ToString("F2") + " now"); g.At = to; g.Shown.At(); SendGifts();
		}
		/// <summary>Tests: all of it away.</summary>
		internal static void ClearLaid() { foreach (Laid g in laid.ToList()) Gone(g); SendGifts(); }

		/// <summary>Each lies on the raft for everybody; one whose floor is gone is laid on the floor below (Settle).</summary>
		static void ShowGifts() { if (!InWorld) return; foreach (Laid g in laid) if (g.Shown == null) g.Shown = PetGift.Make(g); }
		internal static void Pick(Laid g) { if (Raft_Network.IsHost) Picked(g.Id, Me); else IslandNetwork.SendToTheHost(new IslandNetMessage { Kind = IslandNetMessage.Pets, Name = "take", Index = g.Id }); }
		static void Picked(int id, ulong player) { Laid g = laid.FirstOrDefault(x => x.Id == id); if (g == null) return; Gone(g); SendGifts(); if (player == Me) Got(g.Item); else Send("got", g.Item + ":" + player.ToString(Inv), 0, 0); }
		static void Gone(Laid g) { laid.Remove(g); if (g.Shown != null) UnityEngine.Object.Destroy(g.Shown.gameObject); }
		static void Got(string item) { Network_Player p = RAPI.GetLocalPlayer(); Item_Base i = ItemManager.GetItemByName(item); if (p == null || i == null) return; p.Inventory.AddItem(item, 1); }

		#endregion

		#region Being near them (each machine for its own player)

		/// <summary>Near a dog hunger and thirst rise slowly to half, near a tortoise health rises slowly; several do no more than one.</summary>
		static void Near(float dt)
		{
			if (PetBody.All.Count == 0) return; Network_Player me = null; try { me = RAPI.GetLocalPlayer(); } catch { } if (me == null || me.Stats == null || me.PlayerScript == null || me.PlayerScript.IsDead) return; float dog = 0f, tortoise = 0f; Vector3 p = me.transform.position;
			foreach (PetBody b in PetBody.All) { if (b == null || b.Hungry || !b.OnRaft || (b.Middle - p).sqrMagnitude > 16f) continue; float well = b.Rested ? PetKinds.RestedGain : 1f; if (b.Kind.Name == "Dog") dog = Mathf.Max(dog, well); else if (b.Kind.Name == "Tortoise") tortoise = Mathf.Max(tortoise, well); }
			if (dog > 0f) { Rise(me.Stats.stat_hunger.Normal, 0.5f, dt * dog); Rise(me.Stats.stat_thirst.Normal, 0.5f, dt * dog); } if (tortoise > 0f) Rise(me.Stats.stat_health, 1f, dt * tortoise);
		}
		/// <summary>A hundredth of it in four seconds.</summary>
		static void Rise(Stat s, float to, float dt) { if (s != null && s.Value < s.Max * to && s.Value > 0f) s.Value = Mathf.Min(s.Max * to, s.Value + s.Max * 0.0025f * dt); }

		#endregion

		#region Messages

		static readonly Dictionary<uint, string[]> known = new Dictionary<uint, string[]>(); static float nextTry;
		static string One(PetBody b) { return string.Join(":", new[] { b.Index.ToString(Inv), b.Kind.Name, N(b.Age), b.Hungry ? "1" : "0", ((int)b.Mood).ToString(Inv), b.Rested ? "1" : "0" }); }
		static void Send(string name, string data, int index, int count) { if (Raft_Network.IsHost) IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.Pets, Name = name, Data = data, Index = index, Count = count }); }
		internal static void TellPet(PetBody b) { if (b != null && b.Index != 0) Send("pet", One(b), 0, 0); }
		internal static void TellMood(PetBody b) { if (b != null && b.Index != 0) Send("mood", b.Index.ToString(Inv), 0, (int)b.Mood); }
		static void SendGifts() { Send("gifts", GiftLines(), 0, 0); }
		static string GiftLines() { return string.Join(";", laid.Select(Line).ToArray()); }

		/// <summary>Host: all of it, for a player who joins.</summary>
		internal static IslandNetMessage Message()
		{
			if (PetBody.All.Count == 0 && !HasState) return null;
			return new IslandNetMessage { Kind = IslandNetMessage.Pets, Name = "all", Data = string.Join(";", PetBody.All.Where(b => b != null && b.Index != 0).Select(One).ToArray()) + "|" + string.Join(";", trays.Where(t => t.Value > 0).Select(t => t.Key.ToString(Inv) + ":" + t.Value).ToArray()) + "|" + GiftLines() + "|" + BedLines() };
		}

		internal static void OnMessage(IslandNetMessage m, Network_UserId from)
		{
			if (Raft_Network.IsHost) { if (m.Name == "put") Give(unchecked((uint)m.Index), m.Data, from.Id); else if (m.Name == "take") Picked(m.Index, from.Id); return; }
			string[] f; uint i;
			switch (m.Name)
			{
				case "all": string[] p = (m.Data ?? "").Split('|'); foreach (string s in p[0].Split(';')) Learn(s); trays.Clear(); if (p.Length > 1) foreach (string s in p[1].Split(';')) { f = s.Split(':'); if (f.Length > 1 && uint.TryParse(f[0], out i)) trays[i] = (int)F(f[1]); } if (p.Length > 2) TakeGifts(p[2]); if (p.Length > 3) TakeBeds(p[3]); break;
				case "pet": Learn(m.Data); break;
				case "mood": if (uint.TryParse(m.Data, out i)) { PetBody b = Find(i); if (b != null) b.Mood = (PetMood)Mathf.Clamp(m.Count, 0, 5); else if (known.TryGetValue(i, out f)) f[4] = m.Count.ToString(Inv); } break;
				case "sound": f = (m.Data ?? "").Split(':'); if (f.Length > 1 && uint.TryParse(f[0], out i)) { PetBody b = Find(i); if (b != null) b.Sound(f[1]); } break;
				case "tray": trays[unchecked((uint)m.Index)] = m.Count; break;
				case "gifts": TakeGifts(m.Data); break;
				case "beds": TakeBeds(m.Data); break;
				case "say": Said = m.Data; AllSaid.Add(m.Data); if (AllSaid.Count > 60) AllSaid.RemoveAt(0); DynamicIslands.Notify(m.Data, false, 7); break;
				case "putok": f = (m.Data ?? "").Split(':'); if (f.Length > 1 && f[1] == Me.ToString(Inv)) TakeFromHand(f[0]); break;
				case "got": f = (m.Data ?? "").Split(':'); if (f.Length > 1 && f[1] == Me.ToString(Inv)) Got(f[0]); break;
			}
		}
		static PetBody Find(uint i) { foreach (PetBody b in PetBody.All) if (b != null && b.Index == i) return b; return null; }
		static void Learn(string s) { string[] f = (s ?? "").Split(':'); uint i; if (f.Length < 5 || !uint.TryParse(f[0], out i)) return; known[i] = f; TryKnown(i); }
		static void TakeGifts(string data)
		{
			List<Laid> now = (data ?? "").Split(';').Select(s => Parse(s.Split(':'))).Where(g => g != null).ToList(); foreach (Laid g in laid.ToList()) if (!now.Any(n => n.Id == g.Id)) Gone(g); foreach (Laid n in now) { Laid had = laid.FirstOrDefault(g => g.Id == n.Id); if (had == null) laid.Add(n); else if (had.At != n.At || had.Turn != n.Turn) { had.At = n.At; had.Turn = n.Turn; if (had.Shown != null) had.Shown.At(); } } ShowGifts();
		}

		/// <summary>A player: the animal's looks, once both Raft's animal and the host's word are here (either comes first).</summary>
		internal static bool TryKnown(uint i)
		{
			string[] f; if (Raft_Network.IsHost || !known.TryGetValue(i, out f)) return false; PetBody b = Find(i);
			if (b == null) { AI_NetworkBehaviour ai = null; try { ai = NetworkIDManager.GetNetworkIDFromObjectIndex<AI_NetworkBehaviour>(i); } catch { } if (ai == null) return false; PetKind k = PetKinds.Of(f[1]); if (k == null) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] The host has an animal this version doesn't know: " + f[1]); known.Remove(i); return false; } b = PetBody.Put(ai, k, F(f[2])); if (b == null) return false; }
			b.Age = F(f[2]); b.Hungry = f[3] == "1"; b.Rested = f.Length > 5 && f[5] == "1"; b.Mood = (PetMood)Mathf.Clamp((int)F(f[4]), 0, 5); known.Remove(i); return true;
		}
		static void TryKnown() { if (known.Count > 0 && Time.time > nextTry) { nextTry = Time.time + 0.5f; foreach (uint i in known.Keys.ToList()) TryKnown(i); } if (laid.Count > 0) ShowGifts(); }

		#endregion
	}
}
