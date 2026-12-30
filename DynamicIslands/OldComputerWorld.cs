using Steamworks;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the old computers of a world keep (PcData, by the number of their block), who sits at which, the lists of best results and what a program keeps for the whole
	/// world. The host has the truth and checks what comes; players send each change when it is made ("set": one part, PcData.Text) and are told everything.
	/// Saved as @pc=block:part:text and, for one that was taken down and not put up again, @pcbox=number:part:text. Block 0: s... the lists, k... the kept things.
	/// The pictures in the frames (@pcframe) and documents sent from one to another: OldComputerFrame.cs.
	/// </summary>
	public static partial class OldComputers
	{
		public sealed class Machine
		{
			public uint Index; public PcData Data = new PcData(); /// <summary>Who sits at it, 0: nobody.</summary>
			public ulong User; /// <summary>Its screen is lit until then; when it changed last (Time.time); goes up when it is shut down.</summary>
			public float ShineUntil, Changed; public int Offs; internal OldComputer Body; internal bool Met; internal float Lost;
			public bool Shining { get { return User != 0 || Time.time < ShineUntil; } }
		}
		/// <summary>Seconds a screen stays lit when the player has left.</summary>
		internal const float After = 300f; const float Reach = 6f;

		static readonly Dictionary<uint, Machine> machines = new Dictionary<uint, Machine>(); static readonly List<PcData> boxes = new List<PcData>(); static readonly Dictionary<string, string> kept = new Dictionary<string, string>(); static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
		public static PcBook Book { get; private set; } = new PcBook();
		public static IEnumerable<Machine> Machines { get { return machines.Values; } }
		internal static int Boxes { get { return boxes.Count; } }
		/// <summary>Tests: what the taken down ones kept is forgotten.</summary>
		internal static void DropBoxes() { boxes.Clear(); }
		public static Machine Of(uint index) { Machine m; return machines.TryGetValue(index, out m) ? m : null; }
		static Machine Get(uint index) { Machine m; if (!machines.TryGetValue(index, out m)) { machines[index] = m = new Machine { Index = index }; m.Data.Book = Book; } return m; }
		public static ulong Me { get { return OreWorld.Me; } }
		static bool InWorld { get { return LoadSceneManager.IsGameSceneLoaded && RAPI.GetLocalPlayer() != null; } }
		static void Log(string s) { Debug.Log("[CUSTOM ISLANDS] [computer] " + s); }

		internal static void Reset() { OldComputerWindow.Forget(); machines.Clear(); boxes.Clear(); kept.Clear(); hung.Clear(); pictures.Clear(); Book = new PcBook(); inWorld = 0f; saveAt = 0f; }

		#region Saved with the world

		static string Pack(string s) { return Convert.ToBase64String(PcData.Pack(Encoding.UTF8.GetBytes(s))); }
		static string Unpack(string s) { byte[] b = PcData.Unpack(Convert.FromBase64String(s), PcData.KeptMost * 4); return b == null ? null : Encoding.UTF8.GetString(b); }
		internal static bool ReadLine(string key, string value)
		{
			if (key != "pc" && key != "pcbox" && key != "pcframe") return false;
			try
			{
				string[] f = (value ?? "").Trim().Split(new[] { ':' }, 3); uint i; if (f.Length < 3 || !uint.TryParse(f[0], NumberStyles.None, Inv, out i)) { OldComputer.Warn("A line of the world's file can't be read"); return true; }
				if (key == "pcframe") { if (!TakeFrame(i, f[1], f[2])) OldComputer.Warn("The picture of frame #" + i + " can't be read"); return true; }
				if (key == "pcbox") { while (boxes.Count <= i && boxes.Count < 20) boxes.Add(new PcData { Book = Book }); if (i < boxes.Count && f[1].Length > 0 && !boxes[(int)i].Take(f[1], f[2])) OldComputer.Warn("A stored computer: part " + f[1] + " can't be read"); return true; }
				if (i == 0) { if (f[1].StartsWith("s", StringComparison.Ordinal)) Book.Take(f[1].Substring(1), f[2]); else if (f[1].StartsWith("k", StringComparison.Ordinal) && PcData.Key(f[1].Substring(1))) { string t = Unpack(f[2]); if (t != null) kept[f[1].Substring(1)] = t; } return true; }
				Machine m = Get(i); if (f[1].Length > 0 && !m.Data.Take(f[1], f[2])) OldComputer.Warn("Computer #" + i + ": part " + f[1] + " can't be read");
			}
			catch (Exception e) { OldComputer.Warn("A line of the world's file: " + e.Message); }
			return true;
		}
		internal static IEnumerable<string> WriteLines()
		{
			var l = new List<string>(); if (!Raft_Network.IsHost) return l; foreach (string b in Book.Parts()) l.Add("@pc=0:s" + b + ":" + Book.Text(b)); foreach (var k in kept) l.Add("@pc=0:k" + k.Key + ":" + Pack(k.Value));
			// (an empty one too: so that it is known, and doesn't take what lies in a box for a new one)
			foreach (Machine m in machines.Values) { string a = "@pc=" + m.Index.ToString(Inv) + ":"; List<string> p = m.Data.Parts().ToList(); if (p.Count == 0) l.Add(a + ":"); foreach (string x in p) l.Add(a + x + ":" + m.Data.Text(x)); }
			for (int i = 0; i < boxes.Count; i++) foreach (string x in boxes[i].Parts()) l.Add("@pcbox=" + i.ToString(Inv) + ":" + x + ":" + boxes[i].Text(x)); l.AddRange(FrameLines()); return l;
		}
		internal static bool HasState { get { return machines.Count > 0 || boxes.Count > 0 || kept.Count > 0 || hung.Count > 0 || Book.Parts().Any(); } }
		static float saveAt; static void SaveSoon() { if (saveAt <= 0f) saveAt = Time.unscaledTime + 5f; }

		#endregion

		#region The clock

		static float next, inWorld; static readonly List<Machine> lost = new List<Machine>();
		/// <summary>Every frame (DynamicIslands.Update).</summary>
		internal static void Tick()
		{
			if (Time.time < next && Time.time > next - 2f) return; next = Time.time + .5f; if (!InWorld) { inWorld = 0f; return; } if (!Raft_Network.IsHost) return; inWorld += .5f; TickFrames();
			for (int i = 0; i < OldComputer.All.Count; i++) { OldComputer c = OldComputer.All[i]; if (c != null && c.Placed && c.Index != 0) Meet(c); }
			if (saveAt > 0f && Time.unscaledTime > saveAt) { saveAt = 0f; IslandWorldState.Save(); } if (machines.Count == 0) return; lost.Clear();
			foreach (Machine m in machines.Values)
			{
				if (m.Body == null) { m.Lost += .5f; if (m.Lost > (m.Met ? 2f : 60f) && inWorld > 5f && AnyBlock) lost.Add(m); continue; } m.Lost = 0f;
				if (m.User == 0 || m.User == Me && OldComputerWindow.IsOpen) continue; Network_Player p = m.User == Me ? null : PlayerOf(m.User); if (p == null || Players.Down(p) || (p.transform.position - m.Body.transform.position).sqrMagnitude > Reach * Reach) Sit(m, 0, true);
			}
			foreach (Machine m in lost) { Log("#" + m.Index + (m.Met ? " is gone" : " isn't in this world")); Box(m); }
		}
		static bool AnyBlock { get { try { return BlockCreator.GetPlacedBlocks().Any(b => b != null); } catch { return false; } } }
		static Network_Player PlayerOf(ulong id) { return Players.All.FirstOrDefault(p => p != null && p.steamID.Id == id); }

		static void Meet(OldComputer c)
		{
			Machine m = Of(c.Index); if (m != null) { if (m.Body != c) { m.Body = c; m.Met = true; m.Lost = 0f; } return; } m = Get(c.Index); m.Body = c; m.Met = true;
			if (boxes.Count > 0) { m.Data = boxes[boxes.Count - 1]; m.Data.Book = Book; boxes.RemoveAt(boxes.Count - 1); Log("#" + c.Index + " stands, with what a stored one had on it: " + m.Data.Files.Count + " documents"); } else Log("#" + c.Index + " stands"); TellAll(m); SaveSoon();
		}
		/// <summary>Host: taken down, eaten or fallen. What is on it goes to the next one that is put down.</summary>
		internal static void TakenDown(uint index) { Machine m = Of(index); if (m != null) Box(m); Unhang(index); }
		static void Box(Machine m) { machines.Remove(m.Index); if (!m.Data.Empty) { boxes.Add(m.Data); while (boxes.Count > 20) boxes.RemoveAt(0); } if (OldComputerWindow.IsOpen && OldComputerWindow.Seat == m) OldComputerWindow.Close(); Send("gone", m.Index); SaveSoon(); }

		#endregion

		#region Changes

		/// <summary>The player here sits down: at once, and the host is told (who may say that somebody else was quicker).</summary>
		internal static void Open(Machine m) { if (Raft_Network.IsHost) Sit(m, Me, true); else { m.User = Me; Ask("open", m.Index); } }
		internal static void Close(Machine m, bool off) { if (off) m.Offs++; if (Raft_Network.IsHost) Sit(m, 0, !off); else { m.User = 0; m.ShineUntil = off ? 0f : Time.time + After; Ask("close", m.Index, "", "", off ? 1 : 0); } }
		static void Sit(Machine m, ulong who, bool shine) { m.User = who; m.ShineUntil = shine ? Time.time + After : 0f; if (!shine) m.Offs++; Send("user", m.Index, "", who.ToString(Inv), shine ? 1 : 0); }
		/// <summary>A part was changed here (it is in the data already).</summary>
		internal static void Changed(Machine m, string part) { m.Changed = Time.time; string t = m.Data.Text(part); if (Raft_Network.IsHost) { Send("set", m.Index, part, t); SaveSoon(); } else Ask("set", m.Index, part, t); }
		internal static void Scored(string board, int value) { if (Raft_Network.IsHost) { Send("set", 0, "s" + board, Book.Text(board)); SaveSoon(); } else Ask("score", 0, board, "", value); }
		public static string Kept(string key) { string s; return kept.TryGetValue(key ?? "", out s) ? s : ""; }
		public static void Keep(string key, string text) { if (!PcData.Key(key) || text == null) return; if (Raft_Network.IsHost) Joined(key, text); else Ask("keep", 0, key, text); }
		static void Joined(string key, string came)
		{
			if (came.Length > PcData.KeptMost) return; string had = Kept(key); if (had.Length == 0 && !kept.ContainsKey(key) && kept.Count >= PcData.KeysMost) return; Func<string, string, string> join; if (PcData.Join.TryGetValue(key, out join)) try { came = join(had, came); } catch (Exception e) { OldComputer.Warn("Keeping " + key + ": " + e.Message); return; }
			if (came == null || came == had || came.Length > PcData.KeptMost) return; kept[key] = came; Send("kept", 0, key, came); SaveSoon(); OldComputerWindow.Reread(null);
		}
		public static void Tell(string program, string text) { if (text == null || text.Length > 1000 || !PcData.Key(program)) return; if (Raft_Network.IsHost) Send("tell", 0, program, PcData.Name(PrivateStorage.NameOf(Me)) + "\n" + text); else Ask("tell", 0, program, text); }

		#endregion

		#region Messages

		static IslandNetMessage New(string name, uint index, string part, string data, int count) { return new IslandNetMessage { Kind = IslandNetMessage.OldComputer, Name = name, Index = unchecked((int)index), Hash = part, Data = data, Count = count }; }
		static void Ask(string name, uint index, string part = "", string data = "", int count = 0) { IslandNetwork.SendOldComputer(New(name, index, part, data, count), null); }
		static void Send(string name, uint index, string part = "", string data = "", int count = 0, Network_UserId? to = null) { if (Raft_Network.IsHost) IslandNetwork.SendOldComputer(New(name, index, part, data, count), to); }
		static void TellAll(Machine m, Network_UserId? to = null) { Send("user", m.Index, "", m.User.ToString(Inv), m.Shining ? 1 : 0, to); foreach (string p in m.Data.Parts().ToList()) Send("set", m.Index, p, m.Data.Text(p), 0, to); }
		/// <summary>Host: everything, for a player who joins, one part a message.</summary>
		internal static void TellNew(Network_UserId who)
		{
			if (!HasState) return; Send("wipe", 0, "", "", 0, who); foreach (string b in Book.Parts()) Send("set", 0, "s" + b, Book.Text(b), 0, who); foreach (var k in kept) Send("kept", 0, k.Key, k.Value, 0, who); foreach (Machine m in machines.Values.ToList()) TellAll(m, who); foreach (var h in hung) Send("frame", h.Key, Source(h.Value), h.Value.File.Line, 0, who);
		}
		/// <summary>Tests: how many messages the host refused.</summary>
		internal static int Refused;

		internal static void OnMessage(IslandNetMessage m, Network_UserId from)
		{
			string part = m.Hash ?? "", data = m.Data ?? ""; uint index = unchecked((uint)m.Index); Machine at = index != 0 ? Of(index) : null;
			if (Raft_Network.IsHost)
			{
				switch (m.Name)
				{
					case "open": if (at == null) return; if (at.User != 0 && at.User != from.Id) { Send("user", index, "", at.User.ToString(Inv), 1, from); return; } Sit(at, from.Id, true); break;
					case "close": if (at != null && at.User == from.Id) Sit(at, 0, m.Count == 0); break;
					case "set":
						if (at == null) return; if (at.User != 0 && at.User != from.Id || !at.Data.Take(part, data)) { Refused++; Send("set", index, part, at.Data.Text(part), 1, from); return; }
						at.Changed = Time.time; Send("set", index, part, data); SaveSoon(); OldComputerWindow.Reread(at); break;
					case "score": if (Book.Score(part, PrivateStorage.NameOf(from.Id), m.Count)) { SaveSoon(); OldComputerWindow.Reread(null); } if (PcBook.BoardOf(part) != null) Send("set", 0, "s" + part, Book.Text(part)); break;
					case "keep": if (PcData.Key(part)) Joined(part, data); break;
					case "give": if (!Given(index, data, m.Count != 0)) Refused++; break;
					case "hang": uint source; if (!uint.TryParse(part, NumberStyles.None, Inv, out source) || !Hang(index, source, m.Count)) Refused++; break;
					case "tell": if (PcData.Key(part) && data.Length <= 1000) { string name = PcData.Name(PrivateStorage.NameOf(from.Id)); Send("tell", 0, part, name + "\n" + data, 0); OldComputerWindow.Heard(part, name, data); } break;
				}
				return;
			}
			switch (m.Name)
			{
				case "wipe": Reset(); break;
				case "gone": if (at != null) { machines.Remove(index); if (OldComputerWindow.IsOpen && OldComputerWindow.Seat == at) OldComputerWindow.Close(); } break;
				case "user":
					ulong who; ulong.TryParse(data, NumberStyles.None, Inv, out who); at = Get(index); bool mine = at.User == Me; at.User = who; at.ShineUntil = m.Count != 0 ? Time.time + After : 0f; if (m.Count == 0) at.Offs++;
					// (somebody else was quicker)
					if (mine && who != Me && who != 0 && OldComputerWindow.IsOpen && OldComputerWindow.Seat == at) { OldComputerWindow.Close(false, true); DynamicIslands.Notify(PrivateStorage.NameOf(who) + " is using it.", false, 5); } break;
				case "set":
					if (index == 0) { if (part.Length > 1) Book.Take(part.Substring(1), data); OldComputerWindow.Reread(null); break; } at = Get(index);
					// (what the player here wrote comes back from the host: not again, it may be older than what is there now)
					if (at.User == Me && OldComputerWindow.IsOpen && OldComputerWindow.Seat == at && m.Count == 0) break; if (at.Data.Take(part, data)) { at.Changed = Time.time; OldComputerWindow.Reread(at); } break;
				case "frame": TakeFrame(index, part, data); break;
				case "bare": hung.Remove(index); break;
				case "kept": kept[part] = data; OldComputerWindow.Reread(null); break;
				case "tell": int cut = data.IndexOf('\n'); if (cut > 0) OldComputerWindow.Heard(part, data.Substring(0, cut), data.Substring(cut + 1)); break;
			}
		}

		#endregion
	}
}
