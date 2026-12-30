using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What swims in the aquariums (12-30): kept by the host in the world's file (@aquarium lines), told to every player (message 48), by the block's own
	/// number. The host decides about every fish that goes in or out. A fish is never lost on the way: a player's machine takes it out of the hand and
	/// asks; "no", or no answer at all (a host without this version), and it is back in the bag. One that comes out is owed by the host until the
	/// player's machine says it has it; if that player has left, it goes back into the tank. A tank that is taken down gives its fish to that player;
	/// one that is destroyed leaves them on the raft. How they swim: AquaSwim; how it looks: AquaTank.
	/// </summary>
	public static class AquaWorld
	{
		public sealed class Fish { public int Id; public string Item; public float Age = 1f; public bool Grown { get { return Age >= 1f; } } }
		public sealed class Tank
		{
			public uint Index; public string Item; public int NextId = 1, Meals, Version;
			/// <summary>Days of food left, and how far on a young one is (days).</summary>
			public float Fed, Young;
			public readonly List<Fish> Fish = new List<Fish>();
			public AquaTank Body; internal bool Met; internal float Lost; internal Vector3 Last; internal string Told = "";
			/// <summary>The places its fish take; a kind this version doesn't know takes one.</summary>
			public int Used { get { int n = 0; foreach (Fish f in Fish) { AquaSpecs.Kind k = AquaSpecs.KindOf(f.Item); n += k != null ? k.Places : 1; } return n; } }
			public AquaSpecs.Tank Spec { get { return AquaSpecs.All.FirstOrDefault(t => t.Name == Item); } }
		}

		/// <summary>One feeding lasts a day; more isn't taken while over half of it is left. A pair of a kind that is fed two days in all has a young one, which grows up in two days.</summary>
		internal const float MealDays = 1f, FedEnough = .5f, YoungDays = 2f, GrowDays = 2f;
		const float Again = 3f, GiveUp = 20f, OweFor = 30f;

		static readonly Dictionary<uint, Tank> tanks = new Dictionary<uint, Tank>(); static readonly CultureInfo Inv = CultureInfo.InvariantCulture; static int versions;
		public static IEnumerable<Tank> Tanks { get { return tanks.Values; } }
		public static Tank Of(uint i) { Tank t; return tanks.TryGetValue(i, out t) ? t : null; }
		static ulong Me { get { return OreWorld.Me; } }
		static string N(float f) { return f.ToString("0.###", Inv); }
		static float F(string s) { float f; return float.TryParse(s, NumberStyles.Float, Inv, out f) ? f : 0f; }
		static bool InWorld { get { return LoadSceneManager.IsGameSceneLoaded && RAPI.GetLocalPlayer() != null; } }
		static void Log(string s) { Debug.Log("[CUSTOM ISLANDS] [aquarium] " + s); }
		internal static string LabelOf(string item) { AquaSpecs.Kind k = AquaSpecs.KindOf(item); if (k != null) return k.Label; Item_Base i = ItemManager.GetItemByName(item); return i != null ? i.settings_Inventory.DisplayName : item; }

		internal static void Reset() { tanks.Clear(); mine.Clear(); gaveUp.Clear(); had.Clear(); answers.Clear(); order.Clear(); owed.Clear(); lastHour = -1f; days = 0f; inWorld = 0f; TestDeaf = false; TestSpeed = 1f; }

		#region Saved with the world

		/// <summary>@aquarium=block:item:next fish:fed:young:fish;fish;...:meals - a fish: number,item,age.</summary>
		internal static bool ReadLine(string key, string value) { if (key != "aquarium") return false; Tank t = Parse(value); if (t != null) tanks[t.Index] = t; else Debug.LogWarning("[CUSTOM ISLANDS] [aquarium] A line of the world's file can't be read: " + value); return true; }
		internal static IEnumerable<string> WriteLines()
		{
			var l = new List<string>(); if (!Raft_Network.IsHost) return l;
			// (one on its way to a player still counts as in its tank: rather twice than gone, if the game stops this very moment)
			foreach (Tank t in tanks.Values) l.Add("@aquarium=" + Line(t, owed.Values.Where(o => o.Tank == t.Index && !o.Back).Select(o => o.Fish))); return l;
		}
		internal static bool HasState { get { return tanks.Count > 0; } }
		static string Line(Tank t, IEnumerable<Fish> more = null)
		{
			IEnumerable<Fish> all = more == null ? t.Fish : t.Fish.Concat(more); return string.Join(":", new[] { t.Index.ToString(Inv), t.Item, t.NextId.ToString(Inv), N(t.Fed), N(t.Young), string.Join(";", all.Select(f => f.Id.ToString(Inv) + "," + f.Item + "," + N(f.Age)).ToArray()), t.Meals.ToString(Inv) });
		}
		static Tank Parse(string s)
		{
			string[] f = (s ?? "").Trim().Split(':'); uint i; if (f.Length < 6 || !uint.TryParse(f[0], out i)) return null; var t = new Tank { Index = i, Item = f[1], NextId = Math.Max(1, (int)F(f[2])), Fed = F(f[3]), Young = F(f[4]), Meals = f.Length > 6 ? (int)F(f[6]) : 0, Version = ++versions };
			foreach (string x in f[5].Split(';')) { string[] p = x.Split(','); int id; if (p.Length < 3 || p[1].Length == 0 || !int.TryParse(p[0], out id)) continue; if (id <= 0 || t.Fish.Any(y => y.Id == id)) id = t.NextId; t.NextId = Math.Max(t.NextId, id + 1); t.Fish.Add(new Fish { Id = id, Item = p[1], Age = Mathf.Clamp01(F(p[2])) }); } return t;
		}

		#endregion

		#region The clock

		static float lastHour = -1f, days, next, inWorld; static readonly List<Tank> gone = new List<Tank>();
		/// <summary>Tests: the days in the tanks go so many times as fast.</summary>
		internal static float TestSpeed = 1f;
		static float Days(float dt)
		{
			float h = GapBehaviours.TestHour.HasValue ? -1f : GapBehaviours.Hour; if (h < 0f) { lastHour = -1f; return dt / 1200f * TestSpeed; }
			if (lastHour < 0f) { lastHour = h; return 0f; } float d = h - lastHour; if (d < -12f) d += 24f; lastHour = h; return d <= 0f || d > 14f ? 0f : d / 24f * TestSpeed;
		}

		/// <summary>Every frame (DynamicIslands.Update).</summary>
		internal static void Tick()
		{
			if (!InWorld) { lastHour = -1f; inWorld = 0f; return; } if (mine.Count > 0) Remind(); if (!Raft_Network.IsHost) return;
			if (tanks.Count > 0) days += Days(Time.deltaTime); if (Time.time < next) return; next = Time.time + .5f; inWorld += .5f; float d = days; days = 0f;
			for (int i = 0; i < AquaTank.All.Count; i++) { AquaTank a = AquaTank.All[i]; if (a != null && a.Placed && a.Index != 0) Meet(a); }
			if (owed.Count > 0) Chase(); if (tanks.Count == 0) return; gone.Clear();
			foreach (Tank t in tanks.Values)
			{
				// (its block is gone though nobody told us; or it never came with the world: only after a good while. Not while a whole raft is being put away)
				if (t.Body == null) { t.Lost += .5f; if (t.Lost > (t.Met ? 2f : 60f) && inWorld > 5f && AnyBlock) gone.Add(t); continue; }
				t.Lost = 0f; t.Last = t.Body.transform.position; if (d > 0f && t.Fish.Count > 0) Live(t, d);
			}
			foreach (Tank t in gone) { Log(t.Item + " #" + t.Index + (t.Met ? " is gone" : " isn't in this world") + " with " + t.Fish.Count + " fish"); Empty(t, null); }
		}
		static bool AnyBlock { get { try { return BlockCreator.GetPlacedBlocks().Any(b => b != null); } catch { return false; } } }

		static void Meet(AquaTank a)
		{
			Tank t; if (tanks.TryGetValue(a.Index, out t)) { if (t.Item == a.Item) { if (t.Body != a) { t.Body = a; t.Met = true; Tell(t); } return; } t.Met = true; t.Last = a.transform.position; Empty(t, null); }
			tanks[a.Index] = t = new Tank { Index = a.Index, Item = a.Item, Body = a, Met = true, Last = a.transform.position }; Tell(t); Log(a.Item + " #" + a.Index + " stands");
		}

		/// <summary>So much of a day has gone by: they eat, young ones grow, and a well fed pair may have a young one.</summary>
		static void Live(Tank t, float d)
		{
			foreach (Fish f in t.Fish) if (f.Age < 1f) f.Age = Mathf.Min(1f, f.Age + d / GrowDays);
			if (t.Fed > 0f) { float fed = Mathf.Min(d, t.Fed); t.Fed -= fed; if (t.Fed < 1e-4f) t.Fed = 0f; if (Pair(t) != null) { t.Young += fed; if (t.Young >= YoungDays - 1e-3f) Born(t); } }
			if (Now(t) != t.Told) Tell(t);
		}
		/// <summary>A kind that could have a young one here: two grown ones of it, and room.</summary>
		static AquaSpecs.Kind Pair(Tank t)
		{
			AquaSpecs.Tank s = t.Spec; if (s == null) return null; int free = s.Places - t.Used; if (free <= 0) return null; AquaSpecs.Kind got = null; int n = 0;
			foreach (AquaSpecs.Kind k in AquaSpecs.Kinds) { if (!k.Breeds || k.Places > free) continue; int c = 0; foreach (Fish f in t.Fish) if (f.Item == k.Item && f.Grown) c++; if (c >= 2 && UnityEngine.Random.Range(0, ++n) == 0) got = k; } return got;
		}
		static void Born(Tank t) { AquaSpecs.Kind k = Pair(t); if (k == null) return; t.Young = 0f; t.Fed = 0f; t.Fish.Add(new Fish { Id = t.NextId++, Item = k.Item, Age = 0f }); Log("a young " + k.Label + " in " + t.Item + " #" + t.Index); PetWorld.TellAll("There is a young " + k.Label + " in the " + t.Spec.Label.ToLowerInvariant() + "."); }
		/// <summary>What the others need to know; told again when it has changed.</summary>
		static string Now(Tank t) { var b = new System.Text.StringBuilder(t.Fed > FedEnough ? "f" : "h"); b.Append(t.Meals); foreach (Fish f in t.Fish) if (f.Age < 1f) b.Append(',').Append(f.Id).Append('=').Append((int)(f.Age * 10f)); else b.Append(',').Append(f.Id); return b.ToString(); }

		#endregion

		#region Taken down

		/// <summary>Host: this block is being taken away, by a player or by the sea.</summary>
		internal static void TakenDown(Block b, Network_Player by) { Tank t = Of(b.ObjectIndex); if (t == null || t.Item != b.buildableItem.UniqueName) return; t.Met = true; t.Last = b.transform.position; Log(t.Item + " #" + t.Index + " is taken down with " + t.Fish.Count + " fish"); Empty(t, by); }

		/// <summary>The tank is no more: all its fish, young ones too, to that player, or on the raft where it stood (one that never came with the world: to
		/// the host's own player). Ones this version has no item for stay in the world's file.</summary>
		static void Empty(Tank t, Network_Player to)
		{
			Network_Player me = RAPI.GetLocalPlayer(); bool never = !t.Met; if (never) to = me; var left = new List<Fish>(); int n = 0;
			foreach (Fish f in t.Fish) { if (ItemManager.GetItemByName(f.Item) == null) { left.Add(f); continue; } if (to != null) Give(to, t.Index, f, t.Last); else Drop(f.Item, t.Last, n); n++; }
			t.Fish.Clear(); t.Fish.AddRange(left); t.Body = null; if (left.Count > 0) { t.Met = false; t.Lost = float.MinValue; } else tanks.Remove(t.Index); Send("gone", "", t.Index);
			if (n > 0 && never) DynamicIslands.Notify("An aquarium isn't on the raft any more. You have its fish (" + n + ").", false, 8); else if (n > 0 && to == null) PetWorld.TellAll(n == 1 ? "A fish from an aquarium lies on the raft." : n + " fish from an aquarium lie on the raft.");
		}
		static void Drop(string fish, Vector3 at, int n)
		{
			Item_Base item = ItemManager.GetItemByName(fish); if (item == null) return; if (at == Vector3.zero) { Network_Player me = RAPI.GetLocalPlayer(); at = me.transform.position + me.transform.forward * .6f; }
			float a = n * 2.4f; Helper.DropItem(new ItemInstance(item, 1, item.MaxUses), at + new Vector3(Mathf.Cos(a) * .15f, .5f + .06f * (n % 4), Mathf.Sin(a) * .15f), Vector3.up * .3f, true);
		}

		#endregion

		#region Asked of the host

		/// <summary>On this machine: a thing taken out of the hand that the host hasn't answered about yet, or a fish it is asked for.</summary>
		sealed class Wish { public string Id, What, Item; public uint Tank; public int Fish; public bool Held; public float Since, Told; }
		static readonly Dictionary<string, Wish> mine = new Dictionary<string, Wish>(), gaveUp = new Dictionary<string, Wish>(); static readonly List<Wish> late = new List<Wish>(); static readonly HashSet<string> had = new HashSet<string>(); static int wishes = Environment.TickCount & 0xfffffff;
		/// <summary>Tests: the host doesn't answer others; what the last answer was; how many wishes wait; how many fish are on their way.</summary>
		internal static bool TestDeaf; internal static string LastAnswer = ""; internal static int Waiting { get { return mine.Count; } } internal static int Owes { get { return owed.Values.Count(o => !o.Back); } }

		/// <summary>One of what is in the hand goes in ("in": a fish, "feed": food): out of the hand at once, so it can't go twice.</summary>
		internal static void GiveIn(string what, uint tank, Network_Player me)
		{
			ItemInstance h = me.Inventory.GetSelectedHotbarItem(); if (h == null || h.baseItem == null) return; string item = h.baseItem.UniqueName; int before = me.Inventory.GetItemCount(item); me.Inventory.RemoveSelectedHotSlotItem(1);
			Ask(new Wish { What = what, Tank = tank, Item = item, Held = me.Inventory.GetItemCount(item) < before });
		}
		internal static void TakeOut(uint tank, int fish) { foreach (Wish w in mine.Values) if (w.What == "out" && w.Tank == tank && w.Fish == fish) return; Ask(new Wish { What = "out", Tank = tank, Fish = fish, Item = "" }); }
		static void Ask(Wish w) { w.Id = Me.ToString(Inv) + "-" + (wishes++).ToString(Inv); w.Since = w.Told = Time.time; mine[w.Id] = w; if (Raft_Network.IsHost) Answer(w.Id, w.What, w.Tank, w.Item, w.Fish, Me); else Tell(w); }
		static void Tell(Wish w) { IslandNetwork.SendToTheHost(new IslandNetMessage { Kind = IslandNetMessage.Aquarium, Name = "ask", Index = unchecked((int)w.Tank), Count = w.Fish, Hash = w.Id, Data = w.What + "|" + w.Item }); }
		/// <summary>No answer yet: asked again (the host knows it by its number, nothing happens twice); after a while it is given up and what was in the hand comes back.</summary>
		static void Remind()
		{
			late.Clear(); foreach (Wish w in mine.Values) if (Time.time - w.Told > Again) late.Add(w);
			foreach (Wish w in late)
			{
				w.Told = Time.time; if (Time.time - w.Since < GiveUp) { if (!Raft_Network.IsHost) Tell(w); continue; } mine.Remove(w.Id); LastAnswer = w.What + " none"; if (w.Held) { Bag(w.Item); gaveUp[w.Id] = w; }
				DynamicIslands.Notify("The host doesn't answer about the aquarium." + (w.Held ? " You have the " + LabelOf(w.Item) + " back." : ""), true, 6);
			}
		}
		static void Bag(string item) { Network_Player me = RAPI.GetLocalPlayer(); Item_Base i = ItemManager.GetItemByName(item); if (me != null && me.Inventory != null && i != null) me.Inventory.AddItem(new ItemInstance(i, 1, i.MaxUses), true); }

		static readonly Dictionary<string, string> answers = new Dictionary<string, string>(); static readonly Queue<string> order = new Queue<string>();
		/// <summary>Host: yes ("") or why not. A wish asked again gets the answer it had.</summary>
		static void Answer(string id, string what, uint index, string item, int fish, ulong who)
		{
			if (TestDeaf && who != Me) return; string say; if (answers.TryGetValue(id, out say)) { if (say != "give") Reply(id, say, who); return; } Tank t = Of(index); AquaSpecs.Tank s = t != null ? t.Spec : null; say = "The aquarium isn't there any more.";
			if (s != null && t.Body != null) switch (what)
			{
				case "in": AquaSpecs.Kind k = AquaSpecs.KindOf(item); say = k == null || !AquaSpecs.Fits(s, k) ? "That fish doesn't fit in there." : t.Used + k.Places > s.Places ? "There is no room left for the " + k.Label + "." : ""; if (say.Length == 0) { t.Fish.Add(new Fish { Id = t.NextId++, Item = item }); Tell(t); } break;
				case "feed": say = t.Fish.Count == 0 ? "There is no fish in it." : t.Fed > FedEnough ? "The fish aren't hungry." : !PetWorld.Fits(ItemManager.GetItemByName(item), false) ? "Fish don't eat that." : ""; if (say.Length == 0) { t.Fed = MealDays; t.Meals++; Tell(t); } break;
				case "out":
					Fish f = t.Fish.FirstOrDefault(x => x.Id == fish); say = f == null ? "Somebody else was quicker." : !f.Grown ? "It is still too small." : ItemManager.GetItemByName(f.Item) == null ? "This version doesn't know that fish." : "";
					if (say.Length == 0) { t.Fish.Remove(f); Tell(t); if (who == Me) Bag(f.Item); else { say = "give"; Owe(id, who, index, f, t.Last); } } break;
				default: say = "This host doesn't know how."; break;
			}
			answers[id] = say; order.Enqueue(id); while (order.Count > 400) answers.Remove(order.Dequeue()); if (say != "give") Reply(id, say, who);
		}
		static void Reply(string id, string say, ulong who) { if (who == Me) Done(id, say); else Send("ok", say, 0, id); }
		/// <summary>The answer, on the machine of the one who asked: "" is yes.</summary>
		static void Done(string id, string say)
		{
			Wish w; if (!mine.TryGetValue(id, out w))
			{
				// (a yes after all, long after it was given up: what came back goes again, so the fish isn't there twice)
				if (say.Length == 0 && gaveUp.TryGetValue(id, out w)) { gaveUp.Remove(id); Network_Player me = RAPI.GetLocalPlayer(); if (me != null && me.Inventory.GetItemCount(w.Item) > 0) me.Inventory.RemoveItem(w.Item, 1); } return;
			}
			mine.Remove(id); LastAnswer = w.What + (say.Length == 0 ? " yes" : " no: " + say); if (say.Length == 0) { Sound(); return; } if (w.Held) Bag(w.Item); DynamicIslands.Notify(say, false, 5);
		}
		static void Sound() { Network_Player me = RAPI.GetLocalPlayer(); if (me != null) OreFx.Sound(me.transform.position, "place"); }

		#endregion

		#region Owed to a player

		/// <summary>Host: a fish on its way to another player's bag.</summary>
		sealed class Owed { public string Id; public ulong To; public uint Tank; public Fish Fish; public float Since, Told; public bool Back; public Vector3 At; }
		static readonly Dictionary<string, Owed> owed = new Dictionary<string, Owed>(); static int gifts = Environment.TickCount & 0xfffffff;
		static void Give(Network_Player to, uint tank, Fish f, Vector3 at) { if (to.IsLocalPlayer) Bag(f.Item); else Owe("h" + (gifts++).ToString(Inv), to.steamID.Id, tank, f, at); }
		static void Owe(string id, ulong to, uint tank, Fish f, Vector3 at) { var o = new Owed { Id = id, To = to, Tank = tank, Fish = f, Since = Time.time, At = at }; owed[id] = o; Deliver(o); }
		static void Deliver(Owed o) { o.Told = Time.time; Send("give", o.To.ToString(Inv) + "|" + o.Fish.Item, o.Tank, o.Id); }
		/// <summary>Not confirmed: said again; the player has left, or never says so: back into the tank, or onto the raft.</summary>
		static void Chase()
		{
			foreach (Owed o in owed.Values.ToList())
			{
				if (o.Back) { if (Time.time - o.Since > 120f) owed.Remove(o.Id); continue; } bool here = Players.All.Any(p => p != null && p.steamID.Id == o.To);
				if (Time.time - o.Since > (here ? OweFor : 6f)) { o.Back = true; o.Since = Time.time; Tank t = Of(o.Tank); AquaSpecs.Kind k = AquaSpecs.KindOf(o.Fish.Item); bool room = t != null && t.Body != null && t.Spec != null && k != null && t.Used + k.Places <= t.Spec.Places; Log("a fish couldn't be handed over: " + (room ? "back in its tank" : "on the raft")); if (room) { t.Fish.Add(o.Fish); Tell(t); } else { Drop(o.Fish.Item, o.At, 0); o.Fish = null; } }
				else if (Time.time - o.Told > Again) Deliver(o);
			}
		}
		static void Got(string id, ulong who) { Owed o; if (!owed.TryGetValue(id, out o) || o.To != who) return; owed.Remove(id); if (!o.Back || o.Fish == null) return; Tank t = Of(o.Tank); if (t != null && t.Fish.Remove(o.Fish)) Tell(t); }

		#endregion

		#region Messages

		static void Send(string name, string data, uint index, string id = "") { if (Raft_Network.IsHost) IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.Aquarium, Name = name, Data = data, Index = unchecked((int)index), Hash = id }); }
		static void Tell(Tank t) { t.Version = ++versions; t.Told = Now(t); Send("tank", Line(t), 0); }

		/// <summary>Host: all of them, for a player who joins.</summary>
		internal static IslandNetMessage Message() { return tanks.Count == 0 ? null : new IslandNetMessage { Kind = IslandNetMessage.Aquarium, Name = "all", Data = string.Join("|", tanks.Values.Select(t => Line(t)).ToArray()) }; }

		internal static void OnMessage(IslandNetMessage m, Network_UserId from)
		{
			string d = m.Data ?? "", id = m.Hash ?? "";
			if (Raft_Network.IsHost)
			{
				if (m.Name == "got") Got(id, from.Id); else if (m.Name == "ask") { int cut = d.IndexOf('|'); if (cut > 0 && id.StartsWith(from.Id.ToString(Inv) + "-", StringComparison.Ordinal)) Answer(id, d.Substring(0, cut), unchecked((uint)m.Index), d.Substring(cut + 1), m.Count, from.Id); } return;
			}
			switch (m.Name)
			{
				case "all": tanks.Clear(); foreach (string s in d.Split('|')) Learn(s); break;
				case "tank": Learn(d); break;
				case "gone": tanks.Remove(unchecked((uint)m.Index)); break;
				case "ok": Done(id, d); break;
				case "give":
					string[] p = d.Split('|'); if (p.Length < 2 || p[0] != Me.ToString(Inv) || !InWorld) break; if (had.Add(id)) { mine.Remove(id); LastAnswer = "out yes"; Bag(p[1]); Sound(); }
					IslandNetwork.SendToTheHost(new IslandNetMessage { Kind = IslandNetMessage.Aquarium, Name = "got", Hash = id }); break;
			}
		}
		static void Learn(string s) { Tank t = Parse(s); if (t != null) tanks[t.Index] = t; }

		#endregion

		/// <summary>Tests: so many days in one tank at once; another player asks, or says it has the fish; the fish on their way get older.</summary>
		internal static void LiveForTest(uint index, float d) { Tank t = Of(index); if (t != null) for (; d > 1e-4f; d -= .05f) Live(t, Mathf.Min(d, .05f)); }
		internal static void AskForTest(string id, string what, uint index, string item, int fish, ulong who) { Answer(id, what, index, item, fish, who); }
		internal static void GotForTest(string id, ulong who) { Got(id, who); }
		internal static void ChaseForTest(float older) { foreach (Owed o in owed.Values) o.Since -= older; Chase(); }
		internal static string SaveText { get { return string.Join("\n", WriteLines().ToArray()); } }
	}
}
