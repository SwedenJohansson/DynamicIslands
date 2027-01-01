using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the placed ore things of a world have left (RareOres.Fuels), kept by the host and told to every player: a full load when a thing is put
	/// down, less as it works, a new load when somebody puts another ore in. In the world's own mod file ("orething", "orespent", "orebuoy",
	/// "orefinds" lines), never in Raft's save. A thing taken down and put up again goes on with what it had (spent).
	/// Every request of a player goes to the host, and the host answers the one who asked ("ok"): only then the item leaves their bag.
	/// </summary>
	public static class OreWorld
	{
		public sealed class Thing
		{
			public uint Index; public string Item; public float Left;
			/// <summary>The lightning mast: flat batteries in it, charged ones.</summary>
			public int Flat, Full;
			public OreBlock Body; public float Lost; public Vector3 Last; internal float Told = -1f; internal bool Empties;
			public bool Works { get { return Left > 0.0001f; } }
		}
		/// <summary>A moon buoy on the sea, at a place in the world (it moves with Raft's world shifts).</summary>
		public sealed class Buoy { public int Id; public Vector3 At; public float Left; public OreBuoy Shown; }

		static readonly Dictionary<uint, Thing> things = new Dictionary<uint, Thing>(); static readonly List<KeyValuePair<string, float>> spent = new List<KeyValuePair<string, float>>();
		static readonly List<Buoy> buoys = new List<Buoy>(); static int nextBuoy = 1;
		internal static int HornDay = -1; internal static float Balm;
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
		public static IEnumerable<Thing> Things { get { return things.Values; } }
		public static IList<Buoy> Buoys { get { return buoys.AsReadOnly(); } }
		public static Thing Of(uint i) { Thing t; return things.TryGetValue(i, out t) ? t : null; }

		internal static string N(float f) { return f.ToString("0.###", Inv); }
		internal static float F(string s) { float f; return float.TryParse(s, NumberStyles.Float, Inv, out f) ? f : 0f; }
		internal static ulong Me { get { try { return RAPI.GetLocalPlayer().steamID.Id; } catch { return 0; } } }
		internal static MonoBehaviour Host { get { return DynamicIslands.instance; } }
		static bool InWorld { get { return LoadSceneManager.IsGameSceneLoaded && RAPI.GetLocalPlayer() != null; } }

		internal static void Reset()
		{
			things.Clear(); spent.Clear(); foreach (Buoy b in buoys) if (b.Shown != null) UnityEngine.Object.Destroy(b.Shown.gameObject); buoys.Clear(); nextBuoy = 1; HornDay = -1; Balm = 0f; lastHour = -1f; owed = 0f; collars.Clear(); OreFinds.Reset(); OreForces.Reset();
		}

		#region Saved with the world

		internal static bool ReadLine(string key, string value)
		{
			string[] f = (value ?? "").Trim().Split(':'); uint i;
			switch (key)
			{
				case "orething": Thing t = Parse(f); if (t != null) things[t.Index] = t; return true;
				case "orespent": if (f.Length > 1) spent.Add(new KeyValuePair<string, float>(f[0], F(f[1]))); return true;
				case "orebuoy": if (f.Length > 3) buoys.Add(new Buoy { Id = nextBuoy++, At = new Vector3(F(f[0]), F(f[1]), F(f[2])), Left = F(f[3]) }); return true;
				case "orecollar": if (f.Length > 1 && uint.TryParse(f[0], out i)) collars[i] = F(f[1]); return true;
				case "orehorn": HornDay = (int)F(f[0]); return true;
				case "orestorm": OreFinds.StormDay = (int)F(f[0]); return true;
			}
			return false;
		}
		internal static IEnumerable<string> WriteLines()
		{
			var l = new List<string>(); if (!Raft_Network.IsHost) return l;
			foreach (Thing t in things.Values) l.Add("@orething=" + Line(t));
			foreach (KeyValuePair<string, float> s in spent) l.Add("@orespent=" + s.Key + ":" + N(s.Value));
			foreach (Buoy b in buoys) l.Add("@orebuoy=" + N(b.At.x) + ":" + N(b.At.y) + ":" + N(b.At.z) + ":" + N(b.Left));
			foreach (KeyValuePair<uint, float> c in collars) l.Add("@orecollar=" + c.Key.ToString(Inv) + ":" + N(c.Value));
			if (HornDay >= 0) l.Add("@orehorn=" + HornDay.ToString(Inv)); if (OreFinds.StormDay >= 0) l.Add("@orestorm=" + OreFinds.StormDay.ToString(Inv)); return l;
		}
		internal static bool HasState { get { return things.Count > 0 || spent.Count > 0 || buoys.Count > 0 || collars.Count > 0 || HornDay >= 0 || OreFinds.StormDay >= 0; } }

		static string Line(Thing t) { return string.Join(":", new[] { t.Index.ToString(Inv), t.Item, N(t.Left), t.Flat.ToString(Inv), t.Full.ToString(Inv) }); }
		static Thing Parse(string[] f) { uint i; return f.Length < 5 || !uint.TryParse(f[0], out i) ? null : new Thing { Index = i, Item = f[1], Left = F(f[2]), Flat = (int)F(f[3]), Full = (int)F(f[4]) }; }

		internal static void OnWorldShift(Vector3 shift) { foreach (Buoy b in buoys) { b.At -= shift; if (b.Shown != null) b.Shown.Moved(b.At); } OreFlare.OnWorldShift(shift); }

		#endregion

		#region The host's clock

		static float lastHour = -1f, owed, next;
		/// <summary>Tests: the days go so many times as fast.</summary>
		internal static float TestSpeed = 1f;
		static float Days(float dt)
		{
			float h = GapBehaviours.TestHour.HasValue ? -1f : GapBehaviours.Hour; if (h < 0f) { lastHour = -1f; return dt / 1200f * TestSpeed; }
			if (lastHour < 0f) { lastHour = h; return 0f; } float d = h - lastHour; if (d < -12f) d += 24f; lastHour = h; return d <= 0f || d > 14f ? 0f : d / 24f * TestSpeed;
		}

		/// <summary>Every frame (DynamicIslands.Update).</summary>
		internal static void Tick()
		{
			OreFlare.Tick(); if (!InWorld) { lastHour = -1f; return; } OreHand.Tick(); OreWorn.Tick(); OreForces.Tick(); OreFinds.Tick(); ShowBuoys();
			if (!Raft_Network.IsHost) return; owed += Days(Time.deltaTime); if (Time.time < next) return; next = Time.time + 0.5f; float days = owed; owed = 0f;
			foreach (OreBlock b in OreBlock.All) if (b != null && b.Placed && b.Index != 0 && b.Fuel != null) Meet(b);
			foreach (Thing t in things.Values.ToList())
			{
				if (t.Body == null) { t.Lost += 0.5f; if (t.Lost > (t.Told >= 0f && t.Empties ? 1f : 60f)) Gone(t); continue; }
				t.Lost = 0f; t.Last = t.Body.transform.position; RareOres.Fuel f = RareOres.FuelOf(t.Item); if (f != null && f.ByDay && t.Works) Use(t, days);
			}
			foreach (Buoy b in buoys.ToList()) if (b.Left > 0f) { float was = b.Left; b.Left = Mathf.Max(0f, b.Left - days); if (b.Left <= 0f || Mathf.Floor(was) != Mathf.Floor(b.Left)) SendBuoys(); }
			if (collars.Count > 0) foreach (uint i in collars.Keys.ToList()) { collars[i] -= days; if (collars[i] <= 0f) { collars.Remove(i); PetBody p = PetBody.All.FirstOrDefault(x => x != null && x.Index == i); if (p != null) PetWorld.TellAll(p.Called + "'s amber collar has worn through."); } }
		}

		/// <summary>A thing that stands on the raft: a new one is full, or goes on with what the last one of its kind had when it was taken down.</summary>
		static void Meet(OreBlock b)
		{
			Thing t; if (things.TryGetValue(b.Index, out t) && t.Item == b.Item) { if (t.Body != b) { t.Body = b; Tell(t); } t.Empties = true; return; }
			int at = spent.FindIndex(s => s.Key == b.Item); float left = b.Fuel.Full; if (at >= 0) { left = spent[at].Value; spent.RemoveAt(at); }
			things[b.Index] = t = new Thing { Index = b.Index, Item = b.Item, Left = left, Body = b, Empties = true }; Tell(t); RareOres.Log(b.Item + " #" + b.Index + " stands, " + N(left) + " " + b.Fuel.Unit + " left");
		}
		/// <summary>Taken down (or lost to a shark): what it had is kept for the next one, the batteries in it lie there.</summary>
		static void Gone(Thing t)
		{
			things.Remove(t.Index); RareOres.Fuel f = RareOres.FuelOf(t.Item); if (f != null && t.Left < f.Full * 0.98f) { spent.Add(new KeyValuePair<string, float>(t.Item, t.Left)); if (spent.Count > 40) spent.RemoveAt(0); }
			Item_Base battery = ItemManager.GetItemByName("Battery"); if (battery != null && t.Last != Vector3.zero) for (int i = 0; i < t.Flat + t.Full; i++) Helper.DropItem(new ItemInstance(battery, 1, i < t.Full ? battery.MaxUses : 1), t.Last + Vector3.up * 0.6f, Vector3.up * 0.3f, true);
			Send("gone", "", unchecked((int)t.Index), 0); RareOres.Log(t.Item + " #" + t.Index + " is gone, " + N(t.Left) + " left");
		}

		/// <summary>Host: it has worked this much.</summary>
		internal static void Use(Thing t, float n)
		{
			if (n <= 0f || !t.Works) return; t.Left = Mathf.Max(0f, t.Left - n);
			if (!t.Works) { Tell(t); OreBlock b = t.Body; if (b != null) PetWorld.TellAll("The " + b.Label.ToLowerInvariant() + " has used up its " + OreWord(b.Fuel) + "."); } else if (Mathf.Abs(t.Told - t.Left) >= 0.5f) Tell(t);
		}
		static string OreWord(RareOres.Fuel f) { Item_Base i = f != null ? ItemManager.GetItemByName(f.Ore) : null; return i != null ? i.settings_Inventory.DisplayName.ToLowerInvariant() : "ore"; }
		/// <summary>Host: the nearest working thing of a kind within so far of a place, or null.</summary>
		internal static Thing Near(string item, Vector3 at, float within)
		{
			Thing best = null; float d = within * within; foreach (Thing t in things.Values) if (t.Item == item && t.Works && t.Body != null) { float x = (t.Body.transform.position - at).sqrMagnitude; if (x <= d) { d = x; best = t; } } return best;
		}

		#endregion

		#region Collars

		static readonly Dictionary<uint, float> collars = new Dictionary<uint, float>();
		internal const float CollarDays = 20f;
		/// <summary>How fast this animal gets hungry (PetWorld.Live).</summary>
		internal static float Hunger(uint animal) { return collars.Count > 0 && collars.ContainsKey(animal) ? 0.5f : 1f; }
		internal static bool Collared(uint animal) { return collars.ContainsKey(animal); }

		/// <summary>How fast a young animal grows (PetWorld.Live): twice as fast near a warm nest.</summary>
		internal const float NestReach = 4f;
		internal static float Growth(Vector3 at) { return things.Count > 0 && Near("DI_WarmNest", at, NestReach) != null ? 2f : 1f; }
		/// <summary>A young one has grown up: the nest it was near has done its work once.</summary>
		internal static void Grown(Vector3 at) { Thing t = things.Count > 0 ? Near("DI_WarmNest", at, NestReach) : null; if (t != null) Use(t, 1f); }

		#endregion

		#region Asked of the host

		/// <summary>This player wants something done; Done runs on this machine once the host has said yes.</summary>
		internal static void Ask(string what, uint index, string data = "")
		{
			if (Raft_Network.IsHost) Answer(what, index, data, Me); else IslandNetwork.SendToTheHost(new IslandNetMessage { Kind = IslandNetMessage.Ores, Name = "ask", Index = unchecked((int)index), Data = what + "|" + data });
		}

		static void Answer(string what, uint index, string data, ulong who)
		{
			Thing t = Of(index); RareOres.Fuel f = t != null ? RareOres.FuelOf(t.Item) : null; bool ok = false; string more = "";
			switch (what)
			{
				case "feed": ok = f != null && t.Left <= f.Full * (f.Full <= 4f ? 0.76f : 0.5f); if (ok) { t.Left = Mathf.Min(f.Full, t.Left + f.Full); Tell(t); more = f.Ore; } break;
				case "repair": ok = t != null && t.Works; if (ok) Use(t, 1f); break;
				case "flatin": ok = t != null && t.Flat + t.Full < 2; if (ok) { t.Flat++; Tell(t); } break;
				case "fullin": ok = t != null && t.Flat + t.Full < 2; if (ok) { t.Full++; Tell(t); } break;
				case "out": ok = t != null && t.Flat + t.Full > 0; if (ok) { bool full = t.Full > 0; if (full) t.Full--; else t.Flat--; Tell(t); more = full ? "full" : "flat"; } break;
				case "horn": ok = HornDay != Today; more = ok ? OreForces.Call() : "The sea has heard the horn today. Try again tomorrow."; ok = more == null; if (ok) { HornDay = Today; Everyone("horn:" + data, who); } break;
				case "bell": OreForces.Bell(Vec(data)); Everyone("bell:" + data, who); ok = true; break;
				case "collar": ok = PetBody.All.Any(p => p != null && p.Index == index && p.Tame) && !collars.ContainsKey(index); if (ok) { collars[index] = CollarDays; SendCollars(); } break;
				case "tend": ok = PetWorld.Tend(index); break;
				case "buoy": { var b = new Buoy { Id = nextBuoy++, At = Vec(data), Left = RareOres.FuelOf("DI_MoonBuoy").Full }; int at = spent.FindIndex(s => s.Key == "DI_MoonBuoy"); if (at >= 0) { b.Left = spent[at].Value; spent.RemoveAt(at); } buoys.Add(b); SendBuoys(); ok = true; break; }
				case "buoyup": { Buoy b = buoys.FirstOrDefault(x => x.Id == (int)index); ok = b != null; if (ok) { Drop(b); if (b.Left < 19.5f) spent.Add(new KeyValuePair<string, float>("DI_MoonBuoy", b.Left)); SendBuoys(); } break; }
				case "buoyfeed": { Buoy b = buoys.FirstOrDefault(x => x.Id == (int)index); ok = b != null && b.Left < 10f; if (ok) { b.Left = 20f; SendBuoys(); } break; }
				case "flare": Everyone("flare:" + data, who); ok = true; break;
				case "harpoon": Everyone("harpoon:" + data, who); ok = true; break;
			}
			if (who == Me) Done(what, index, ok, more, data); else Send("ok", string.Join("|", new[] { who.ToString(Inv), what, ok ? "1" : "0", more ?? "", data }), unchecked((int)index), 0);
		}

		/// <summary>The host's answer, on the machine of the one who asked: now the item goes, or comes.</summary>
		static void Done(string what, uint index, bool ok, string more, string data)
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null || me.Inventory == null) return; LastAnswer = what + (ok ? " yes" : " no"); LastSaid = more ?? "";
			switch (what)
			{
				case "feed": if (ok) { me.Inventory.RemoveItem(more, 1); OreFx.Sound(me.transform.position, "place"); } break;
				case "repair": if (ok) OreBlock.Repair(me); else DynamicIslands.Notify("The anvil needs another star iron ingot.", false, 5); break;
				case "flatin": case "fullin": if (ok) OreBlock.TakeBattery(me, what == "fullin"); break;
				case "out": if (ok) { Item_Base i = ItemManager.GetItemByName("Battery"); if (i != null) me.Inventory.AddItem(new ItemInstance(i, 1, more == "full" ? i.MaxUses : 1), true); } break;
				case "horn": if (ok) { OreHand.Spend("DI_PearlHorn"); OreFx.Play("horn:" + data); } else DynamicIslands.Notify(more, false, 6); break;
				case "bell": if (ok) { OreHand.Spend("DI_AmberBell"); OreFx.Play("bell:" + data); } break;
				case "collar": if (ok) me.Inventory.RemoveItem("DI_AmberCollar", 1); else DynamicIslands.Notify("It wears a collar already.", false, 5); break;
				case "tend": if (ok) me.Inventory.RemoveItem("DI_AmberBalm", 1); break;
				case "buoy": if (ok) me.Inventory.RemoveItem("DI_MoonBuoy", 1); break;
				case "buoyup": if (ok) me.Inventory.AddItem("DI_MoonBuoy", 1); break;
				case "buoyfeed": if (ok) me.Inventory.RemoveItem("DI_Moonstone", 1); break;
				case "flare": if (ok) { me.Inventory.RemoveItem("DI_MoonFlare", 1); OreFx.Play("flare:" + data); } break;
				case "harpoon": if (ok) OreFx.Play("harpoon:" + data); break;
			}
		}
		/// <summary>Tests: the last answer.</summary>
		internal static string LastAnswer = "", LastSaid = "";
		internal static int Today { get { try { return WorldManager.DayCounter; } catch { return 0; } } }
		internal static string Txt(Vector3 v) { return N(v.x) + "," + N(v.y) + "," + N(v.z); }
		internal static Vector3 Vec(string s) { string[] f = (s ?? "").Split(','); return f.Length < 3 ? Vector3.zero : new Vector3(F(f[0]), F(f[1]), F(f[2])); }

		#endregion

		#region Messages

		internal static void Send(string name, string data, int index, int count) { if (Raft_Network.IsHost) IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.Ores, Name = name, Data = data, Index = index, Count = count }); }
		/// <summary>What all see and hear, but for the one who did it: that machine plays it itself with the host's answer (Done).</summary>
		static void Everyone(string fx, ulong who) { Send("fx", who.ToString(Inv) + "|" + fx, 0, 0); if (who != Me) OreFx.Play(fx); }
		static void Tell(Thing t) { t.Told = t.Left; Send("thing", Line(t), 0, 0); }
		internal static void TellThing(Thing t) { Tell(t); }
		static string BuoyLines() { return string.Join(";", buoys.Select(b => b.Id.ToString(Inv) + ":" + N(b.At.x) + ":" + N(b.At.y) + ":" + N(b.At.z) + ":" + N(b.Left)).ToArray()); }
		static void SendBuoys() { Send("buoys", BuoyLines(), 0, 0); }
		static string CollarLine() { return string.Join(";", collars.Keys.Select(k => k.ToString(Inv)).ToArray()); }
		static void SendCollars() { Send("collars", CollarLine(), 0, 0); }

		/// <summary>Host: all of it, for a player who joins.</summary>
		internal static IslandNetMessage Message()
		{
			if (!HasState) return null; return new IslandNetMessage { Kind = IslandNetMessage.Ores, Name = "all", Data = string.Join(";", things.Values.Select(Line).ToArray()) + "|" + BuoyLines() + "|" + CollarLine() + "|" + OreFinds.StormDay.ToString(Inv) };
		}

		internal static void OnMessage(IslandNetMessage m, Network_UserId from)
		{
			if (Raft_Network.IsHost) { if (m.Name == "ask") { int cut = (m.Data ?? "").IndexOf('|'); if (cut > 0) Answer(m.Data.Substring(0, cut), unchecked((uint)m.Index), m.Data.Substring(cut + 1), from.Id); } return; }
			switch (m.Name)
			{
				case "all": string[] p = (m.Data ?? "").Split('|'); things.Clear(); foreach (string s in p[0].Split(';')) Learn(s); if (p.Length > 1) TakeBuoys(p[1]); if (p.Length > 2) TakeCollars(p[2]); if (p.Length > 3) OreFinds.StormDay = (int)F(p[3]); break;
				case "thing": Learn(m.Data); break;
				case "gone": things.Remove(unchecked((uint)m.Index)); break;
				case "buoys": TakeBuoys(m.Data); break;
				case "collars": TakeCollars(m.Data); break;
				case "storm": OreFinds.StormDay = m.Count; break;
				case "sky": OreForces.NextSky = string.IsNullOrEmpty(m.Data) ? null : m.Data; break;
				case "ok": string[] a = (m.Data ?? "").Split(new[] { '|' }, 5); if (a.Length > 4 && a[0] == Me.ToString(Inv)) Done(a[1], unchecked((uint)m.Index), a[2] == "1", a[3], a[4]); break;
				// (the one who asked plays it with the answer)
				case "fx": { int cut = m.Data.IndexOf('|'); if (cut > 0 && m.Data.Substring(0, cut) != Me.ToString(Inv)) OreFx.Play(m.Data.Substring(cut + 1), true); break; }
			}
		}
		static void Learn(string s) { Thing t = Parse((s ?? "").Split(':')); if (t != null) things[t.Index] = t; }
		static void TakeCollars(string s) { collars.Clear(); uint i; foreach (string x in (s ?? "").Split(';')) if (uint.TryParse(x, out i)) collars[i] = 1f; }
		static void TakeBuoys(string s)
		{
			var now = new List<Buoy>(); foreach (string x in (s ?? "").Split(';')) { string[] f = x.Split(':'); int id; if (f.Length > 4 && int.TryParse(f[0], out id)) now.Add(new Buoy { Id = id, At = new Vector3(F(f[1]), F(f[2]), F(f[3])), Left = F(f[4]) }); }
			foreach (Buoy b in buoys.ToList()) { Buoy n = now.FirstOrDefault(x => x.Id == b.Id); if (n == null) Drop(b); else { b.Left = n.Left; now.Remove(n); } } buoys.AddRange(now);
		}
		static void Drop(Buoy b) { buoys.Remove(b); if (b.Shown != null) UnityEngine.Object.Destroy(b.Shown.gameObject); }
		static void ShowBuoys() { for (int i = 0; i < buoys.Count; i++) if (buoys[i].Shown == null) buoys[i].Shown = OreBuoy.Make(buoys[i]); }

		#endregion
	}
}
