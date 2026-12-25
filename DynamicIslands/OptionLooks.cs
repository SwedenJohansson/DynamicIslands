using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the world options look like: keeps the right 3D parts (OptionParts) on the things they change, on every computer
	/// by itself - from the options, the monster level and the lists every computer already has, so nothing is sent.
	///   - Sharks and monsters: scars, spikes and armour that grow with the monster level (Fierce, Savage, Nightmare); the
	///     rogue shark and its giant have looks of their own; eyes that glow at night with Night is dangerous.
	///   - Private storages: a padlock with a tag in its builder's colour. Iron raft: iron on the raft's outer edges.
	/// Looks only: parts have no colliders, and health, damage and what opens stay where they are decided.
	/// </summary>
	public static class OptionLooks
	{
		static float nextAnimals, nextRaft;
		static int floorCount = -1, floorLast;
		// (what each model has now, by its instance)
		static readonly Dictionary<int, string> animals = new Dictionary<int, string>(), storages = new Dictionary<int, string>(), floors = new Dictionary<int, string>();

		static void Log(string msg) { Debug.Log("[CUSTOM ISLANDS] [looks] " + msg); }

		internal static void Reset() { animals.Clear(); storages.Clear(); floors.Clear(); nextAnimals = nextRaft = 0f; floorCount = -1; }

		public static void Tick()
		{
			if (!LoadSceneManager.IsGameSceneLoaded) return;
			float t = Time.unscaledTime;
			if (t >= nextAnimals) { nextAnimals = t + 1f; Animals(); }
			if (t >= nextRaft) { nextRaft = t + 2f; Storages(); Floors(); Wrecks(); }
		}

		/// <summary>Looks at everything again at once (tests, an option changed).</summary>
		internal static void Now() { nextAnimals = nextRaft = 0f; floorCount = -1; Tick(); }

		static bool Forget(Dictionary<int, string> kept, HashSet<int> seen)
		{
			if (kept.Count <= seen.Count + 32) return false;
			foreach (int gone in kept.Keys.Where(k => !seen.Contains(k)).ToList()) kept.Remove(gone);
			return true;
		}

		#region Sharks and monsters

		/// <summary>The list names an animal's kind goes by (some kinds share a model).</summary>
		static string KindOf(AI_NetworkBehaviourType type)
		{
			switch (type)
			{
				// (the same bodies in another fur)
				case AI_NetworkBehaviourType.Rat_Tangaroa: return "Rat";
				case AI_NetworkBehaviourType.StoneBird_Caravan: return "StoneBird";
				case AI_NetworkBehaviourType.MamaBear:
				case AI_NetworkBehaviourType.PolarBear: return "Bear";
				default: return type.ToString();
			}
		}

		/// <summary>The part lists an animal should have now ("A+B"), or "" for none.</summary>
		public static string KeyOf(AI_NetworkBehaviour ai)
		{
			if (ai == null || !MonsterDifficulty.IsMonsterType(ai.behaviourType) || MonsterBody.Of(ai) != null) return "";
			string kind = KindOf(ai.behaviourType), key = "";
			if (RogueShark.IsRogue(ai)) key = RogueShark.Giant || ai.ObjectIndex == giantIndex ? "SharkGiant" : "SharkRogue";
			else
				// (the look of its level, or of the nearest one below that this kind has)
				for (int level = MonsterDifficulty.Current; level > MonsterDifficulty.Normal; level--)
					if (OptionParts.SpecOf(kind + level) != null) { key = kind + level; break; }
			// (Nightmare's and the giant's own eyes are lit already)
			bool lit = key == kind + MonsterDifficulty.Nightmare || key == "SharkGiant";
			if (!lit && NightDanger.On && NightDanger.IsNight && OptionParts.SpecOf(kind + "Eyes") != null) key += (key.Length > 0 ? "+" : "") + kind + "Eyes";
			return key;
		}

		// (a giant rogue's body keeps its look after the kill: Giant is false by then)
		static uint giantIndex;

		static void Animals()
		{
			if (RogueShark.Giant && RogueShark.Index != 0) giantIndex = RogueShark.Index;
			var seen = new HashSet<int>();
			foreach (AI_NetworkBehaviour ai in Editor.Animals.All)
			{
				if (ai == null) continue;
				int id = ai.GetInstanceID();
				seen.Add(id);
				string key = KeyOf(ai), was;
				if (!animals.TryGetValue(id, out was)) was = "";
				if (key == was) continue;
				GameObject body = BodyRoot(ai);
				if (body == null) continue;
				animals[id] = key;
				int n = OptionParts.Set(body, key.Length > 0 ? key : null);
				if (key.Length > 0) Log(ai.behaviourType + " #" + ai.ObjectIndex + ": " + key + " (" + n + ")");
			}
			Forget(animals, seen);
		}

		/// <summary>The object an animal's bending body hangs under (the shark's lives apart from it).</summary>
		internal static GameObject BodyRoot(AI_NetworkBehaviour ai)
		{
			SkinnedMeshRenderer r = WorldRandomizer.BodyOf(ai).OfType<SkinnedMeshRenderer>().FirstOrDefault(x => x != null && x.sharedMesh != null);
			return r == null ? null : r.transform.parent != null ? r.transform.parent.gameObject : r.gameObject;
		}

		#endregion

		#region Ghost ships, ghost rafts, traders

		const string WreckName = "DI_WreckParts";

		/// <summary>The islands that are rafts and ships of these options get their own parts, once. Every machine builds them
		/// from the same file, so nothing is sent; they hang on the island and sink or go with it.</summary>
		static void Wrecks()
		{
			foreach (IslandWorldState.Entry e in IslandWorldState.Islands)
				if (e != null && e.Root != null && e.HostName != null && e.HostName.StartsWith(CustomIslandSpawner.GeneratedPrefix, StringComparison.OrdinalIgnoreCase)) Wreck(e.Root, e.HostName);
		}

		internal static int Wreck(GameObject root, string name)
		{
			bool ship = name.IndexOf("-" + GhostShip.TypeName + "-", StringComparison.OrdinalIgnoreCase) >= 0, raft = name.IndexOf("-" + GhostRafts.TypeName + "-", StringComparison.OrdinalIgnoreCase) >= 0,
				trader = name.IndexOf("-" + TraderRaft.TypeName + "-", StringComparison.OrdinalIgnoreCase) >= 0;
			if (!ship && !raft && !trader || root.transform.Find(WreckName) != null) return 0;
			// (all is measured from one thing on the deck: the ship's flag, the ghost raft's first barrel, the trader's stalls)
			string from = ship ? "BoatLandmark_Flag" : raft ? "Loot_Barrel" : TradeStand.StallObject;
			List<Transform> at = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(from, StringComparison.Ordinal) && (t.parent == null || !t.parent.name.StartsWith(from, StringComparison.Ordinal))).ToList();
			if (at.Count == 0) return 0;
			var all = new GameObject(WreckName);
			all.transform.SetParent(root.transform, false);
			int n = Hang(all.transform, at[0].position, ship ? "GhostShip" : raft ? "GhostRaft" : "TraderRaft");
			if (trader) for (int i = 0; i < at.Count; i++) n += Hang(all.transform, at[i].position, "TraderStall" + i % 4);
			Log(name + ": " + n + " own parts");
			return n;
		}

		static int Hang(Transform on, Vector3 place, string key)
		{
			var go = new GameObject(key);
			go.transform.SetParent(on, false);
			go.transform.position = place;
			return OptionParts.Set(go, key);
		}

		#endregion

		#region Private storages

		/// <summary>The tag's colour of a player: one of eight, the same on every computer.</summary>
		public static Color ColourOf(ulong player)
		{
			unchecked
			{
				uint h = (uint)(player ^ (player >> 32)) * 2654435761u;
				return Color.HSVToRGB((h >> 24) % 8 / 8f, 0.78f, 0.92f);
			}
		}

		static void Storages()
		{
			bool on = WorldOptions.On(WorldOptions.PrivateStorage);
			if (!on && storages.Count == 0) return;
			var seen = new HashSet<int>();
			foreach (Storage_Small s in StorageManager.allStorages)
			{
				if (s == null) continue;
				ulong who = on ? PrivateStorage.BuilderOf(s.ObjectIndex) : 0UL;
				string at = who != 0UL ? LockOf(s) : null, key = at != null ? at + "/" + who : "", was;
				int id = s.GetInstanceID();
				seen.Add(id);
				if (!storages.TryGetValue(id, out was)) was = "";
				if (key == was) continue;
				storages[id] = key;
				OptionParts.Set(s.gameObject, at, ColourOf(who));
			}
			Forget(storages, seen);
		}

		/// <summary>The padlock's list for this kind of storage (each has its lock in another place), or null.</summary>
		static string LockOf(Storage_Small s)
		{
			string key = "Lock@" + UpgradeParts.CleanName(s.gameObject);
			return OptionParts.SpecOf(key) != null ? key : null;
		}

		#endregion

		#region Iron raft

		static void Floors()
		{
			bool on = WorldOptions.On(WorldOptions.IronRaft);
			if (!on && floors.Count == 0) return;
			// (only when a block came or went: going through a big raft every time would cost frames)
			List<Block> placed = BlockCreator.GetPlacedBlocks();
			int count = placed != null ? placed.Count : 0, last = count > 0 && placed[count - 1] != null ? placed[count - 1].GetInstanceID() : 0;
			if (on && count == floorCount && last == floorLast) return;
			floorCount = on ? count : -1; floorLast = last;
			var seen = new HashSet<int>();
			List<Block> all = (placed ?? new List<Block>()).Where(b => b != null && b.name.Contains("Foundation") && !b.name.Contains("Counter")).ToList();
			if (on)
			{
				Dictionary<Vector2Int, Block> grid = StormSeas.Grid(all);
				foreach (var kv in grid)
				{
					int open = 0, id = kv.Value.GetInstanceID();
					for (int i = 0; i < StormSeas.Sides.Length; i++) if (!grid.ContainsKey(kv.Key + StormSeas.Sides[i])) open |= 1 << i;
					seen.Add(id);
					// (its open sides in its own turned axes: a floor can be placed any way round)
					// (a three-cornered floor has no straight edges along the grid)
					string key = open == 0 || kv.Value.name.Contains("Triangular") ? "" : IronOf(kv.Value, open), was;
					if (!floors.TryGetValue(id, out was)) was = "";
					if (key == was) continue;
					floors[id] = key;
					OptionParts.Set(kv.Value.gameObject, key.Length > 0 ? key : null);
				}
				Forget(floors, seen);
				return;
			}
			foreach (Block b in all) if (b != null && floors.ContainsKey(b.GetInstanceID())) OptionParts.Set(b.gameObject, null);
			floors.Clear();
		}

		static string IronOf(Block b, int open)
		{
			var names = new List<string>();
			for (int i = 0; i < StormSeas.Sides.Length; i++)
			{
				if ((open & (1 << i)) == 0) continue;
				Vector2Int s = StormSeas.Sides[i];
				Vector3 d = Quaternion.Inverse(b.transform.localRotation) * new Vector3(s.x, 0f, s.y);
				names.Add("Iron" + (Mathf.Abs(d.x) > Mathf.Abs(d.z) ? (d.x > 0f ? "E" : "W") : (d.z > 0f ? "N" : "S")));
			}
			names.Sort(StringComparer.Ordinal);
			return string.Join("+", names.ToArray());
		}

		#endregion
	}
}
