using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// Dev tests of the world options' own 3D looks (OptionLooks, OptionParts): CIOptionParts checks every part list,
	/// CIOptionLooks that the options put them on and take them off, CIOptionShots photographs any list on Raft's model.
	/// </summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIOptionParts", docs: "Dev, world or menu: every part list of the world options' looks makes triangles in known materials, and no two are the same. 'CIOptionParts file <path>' tries lists out in game before they are in the code ('= Name' heads each; no path: the mod's own again)")]
		public static void OptionPartsCommand(string[] args)
		{
			if (args != null && args.Length > 0 && args[0] == "file")
			{
				OptionParts.Tried.Clear();
				if (args.Length > 1)
				{
					string name = null; var sb = new StringBuilder();
					foreach (string line in File.ReadAllLines(string.Join(" ", args.Skip(1).ToArray())).Concat(new[] { "= " }))
					{
						if (!line.StartsWith("= ")) { sb.Append(line).Append('\n'); continue; }
						if (name != null) OptionParts.Tried[name] = sb.ToString();
						name = line.Substring(2).Split('|')[0].Trim(); sb.Length = 0;
					}
				}
				OptionLooks.Reset();
				Log("PASS: option parts tried out: " + OptionParts.Tried.Count + " list(s)");
				return;
			}
			bool ok = true;
			int shapes = 0, tris = 0;
			var seen = new Dictionary<string, string>();
			foreach (string k in OptionPartsSpecs.All.Keys)
			{
				string spec = OptionPartsSpecs.All[k], other;
				try
				{
					UpgradePartsMesh m = UpgradePartsMesh.Make(spec);
					int t = m.Groups.Sum(g => g.Tris.Sum(x => x.Count)) / 3;
					shapes += m.Shapes; tris += t;
					string[] unknown = m.Groups.SelectMany(g => g.Mats).Where(x => !(x[0] == '#' && x.IndexOf('/') == 7 && UpgradePartsSpecs.Materials.ContainsKey(x.Substring(8))) && !UpgradePartsSpecs.Materials.ContainsKey(x)).Distinct().ToArray();
					bool sound = m.Groups.All(g => g.V.All(v => !float.IsNaN(v.x + v.y + v.z)) && g.N.All(n => Mathf.Abs(n.magnitude - 1f) < 0.01f));
					if (m.Shapes < 1 || t < 12 || t > 16000 || unknown.Length > 0 || !sound) Check(ref ok, false, k + ": " + m.Shapes + " shapes, " + t + " triangles" + (unknown.Length > 0 ? ", unknown material " + string.Join(", ", unknown) : "") + (sound ? "" : ", a point or normal is off"));
				}
				catch (Exception e) { Check(ref ok, false, k + ": " + e.Message); }
				if (seen.TryGetValue(spec, out other)) Check(ref ok, false, k + ": the same parts as " + other);
				seen[spec] = k;
			}
			if (ok) Log("PASS: option parts (" + OptionPartsSpecs.All.Count + " lists, " + shapes + " shapes, " + tris + " triangles)"); else Fail("option parts");
		}

		/// <summary>The mod's own parts on a model, or null.</summary>
		static Transform OlParts(GameObject root) { return root == null ? null : root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t != null && t.name == OptionParts.PartsName && t.GetComponentInChildren<Renderer>(true) != null); }

		[ConsoleCommand(name: "CIOptionLooks", docs: "Dev, world (host): the world options put their own 3D parts on and take them off - the shark by monster level (none at Normal, another list for Fierce, Savage and Nightmare), its eyes at night with Night is dangerous, a silver and a golden barrel (and none once it turns plain), the padlock of a private storage in its builder's colour, iron on the raft's outer edges with Iron raft. No part has a collider. Puts every option back.")]
		public static void OptionLooksCommand(string[] args) { StartTest(OptionLooksRoutine()); }

		static IEnumerator OptionLooksRoutine()
		{
			bool ok = true;
			int levelBefore = MonsterDifficulty.Current;
			var before = WorldOptions.Current.ToList();
			Action<string, bool> put = (key, on) =>
			{
				var o = WorldOptions.Current.ToList();
				o.Remove(key); if (on) o.Add(key);
				WorldOptions.Set(o);
			};
			// The sharks and the other monsters
			AI_NetworkBehaviour shark = Editor.Animals.All.FirstOrDefault(a => a != null && a.behaviourType == AI_NetworkBehaviourType.Shark && !RogueShark.IsRogue(a));
			if (shark == null) Log("  (no shark in the world: its looks aren't checked)");
			else
			{
				put(WorldOptions.NightDanger, false);
				var keys = new List<string>();
				foreach (int l in new[] { MonsterDifficulty.Normal, MonsterDifficulty.Fierce, MonsterDifficulty.Savage, MonsterDifficulty.Nightmare })
				{
					MonsterDifficulty.Set(l);
					OptionLooks.Now();
					yield return null;
					GameObject body = OptionLooks.BodyRoot(shark);
					string key = OptionLooks.KeyOf(shark);
					bool has = OlParts(body) != null;
					Check(ref ok, l == MonsterDifficulty.Normal ? key == "" && !has : key != "" && has && !keys.Contains(key), "shark at monster level " + l + ": " + (key == "" ? "Raft's own" : key) + (has ? ", parts on" : ", no parts"));
					keys.Add(key);
				}
				MonsterDifficulty.Set(MonsterDifficulty.Normal);
				put(WorldOptions.NightDanger, true);
				foreach (bool night in new[] { true, false })
				{
					NightDanger.TestNight = night;
					OptionLooks.Now();
					yield return null;
					string key = OptionLooks.KeyOf(shark);
					Check(ref ok, night ? key == "SharkEyes" && OlParts(OptionLooks.BodyRoot(shark)) != null : key == "" && OlParts(OptionLooks.BodyRoot(shark)) == null, "Night is dangerous, " + (night ? "night: glowing eyes" : "day: Raft's own eyes") + " (" + key + ")");
				}
				NightDanger.TestNight = null;
			}
			// A private storage and the iron edges, on blocks the test puts there itself
			Dictionary<Vector2Int, Block> grid = StormSeas.Grid(StormSeas.Foundations());
			put(WorldOptions.IronRaft, true);
			OptionLooks.Now();
			yield return null;
			int edges = 0, wrong = 0;
			foreach (var kv in grid)
			{
				bool edge = StormSeas.Sides.Any(s => !grid.ContainsKey(kv.Key + s));
				if (edge) edges++;
				if (edge != (OlParts(kv.Value.gameObject) != null)) wrong++;
			}
			Check(ref ok, edges > 0 && wrong == 0, "Iron raft: iron on the " + edges + " outer floors only (" + wrong + " wrong of " + grid.Count + ")");
			put(WorldOptions.IronRaft, false);
			OptionLooks.Now();
			yield return null;
			Check(ref ok, grid.Values.All(b => b == null || OlParts(b.gameObject) == null), "Iron raft off: no iron left");
			// No part of any look can be bumped into
			int colliders = Resources.FindObjectsOfTypeAll<Collider>().Count(c => c != null && c.transform.parent != null && c.GetComponentsInParent<Transform>(true).Any(t => t.name == OptionParts.PartsName));
			Check(ref ok, colliders == 0, "no part has a collider (" + colliders + ")");
			MonsterDifficulty.Set(levelBefore);
			WorldOptions.Set(before);
			OptionLooks.Now();
			if (ok) Log("PASS: option looks"); else Fail("option looks");
		}

		static HashSet<string> olmOptions; static int olmLevel; static Block olmStorage;

		[ConsoleCommand(name: "CIOptionLooksMp", docs: "Dev, world 'CI ...' with two players: the settings' looks on both. CIOptionLooksMp on (host: monster level Savage, Iron raft, Private storage, a small storage of the host's put on the raft) / sign (either: what wears parts here, by network id - one line OLM SIGN that must be the same on both) / off (host: all as before)")]
		public static void OptionLooksMpCommand(string[] args) { StartTest(OptionLooksMpRoutine(args != null && args.Length > 0 ? args[0] : "")); }

		static IEnumerator OptionLooksMpRoutine(string part)
		{
			Network_Player player = RAPI.GetLocalPlayer();
			if (player == null || !CustomIslandSpawner.RaftPosition.HasValue || !(SaveAndLoad.CurrentGameFileName ?? "CI ").StartsWith("CI ")) { Fail("option looks mp: in a test world 'CI ...'"); yield break; }
			if (part != "sign" && !Raft_Network.IsHost) { Fail("option looks mp " + part + ": run as the host"); yield break; }
			bool ok = true;
			string who = Raft_Network.IsHost ? "host" : "client";
			if (part == "on")
			{
				if (olmOptions == null) { olmOptions = new HashSet<string>(WorldOptions.Current); olmLevel = MonsterDifficulty.Current; }
				MonsterDifficulty.Set(MonsterDifficulty.Savage);
				WorldOptions.Set(new HashSet<string>(WorldOptions.Current) { WorldOptions.IronRaft, WorldOptions.PrivateStorage });
				yield return new WaitForSeconds(0.5f);
				Block floor = BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Foundation").OrderBy(b => b.ObjectIndex).FirstOrDefault();
				Item_Base box = ItemManager.GetItemByName("Placeable_Storage_Small");
				if (floor == null || box == null) { Fail("option looks mp: no floor or no storage item"); yield break; }
				Collider[] cs = floor.GetComponentsInChildren<Collider>();
				float top = cs.Length > 0 ? cs.Max(c => c.bounds.max.y) - floor.transform.position.y : 0.5f;
				if (olmStorage == null) olmStorage = player.BlockCreator.CreateBlockCheat(box, floor.transform.localPosition + Vector3.up * top, Vector3.zero, DPS.Default, 0);
				yield return new WaitForSeconds(1f);
				Check(ref ok, olmStorage != null && PrivateStorage.BuilderOf(olmStorage.ObjectIndex) != 0UL, "a small storage of the host's on the raft");
			}
			else if (part == "sign")
			{
				float wait = 0f;
				while (wait < 10f && !(MonsterDifficulty.Current == MonsterDifficulty.Savage && WorldOptions.On(WorldOptions.IronRaft) && WorldOptions.On(WorldOptions.PrivateStorage))) { yield return new WaitForSeconds(0.5f); wait += 0.5f; }
				OptionLooks.Now();
				yield return new WaitForSeconds(0.5f);
				List<string> monsters = Editor.Animals.All.Where(a => a != null && a.behaviourType == AI_NetworkBehaviourType.Shark && OlParts(OptionLooks.BodyRoot(a)) != null).OrderBy(a => a.ObjectIndex).Select(a => a.ObjectIndex + ":" + OptionLooks.KeyOf(a)).ToList();
				List<uint> iron = StormSeas.Grid(StormSeas.Foundations()).Values.Where(b => b != null && OlParts(b.gameObject) != null).Select(b => b.ObjectIndex).OrderBy(i => i).ToList();
				List<string> locks = StorageManager.allStorages.Where(s => s != null && OlParts(s.gameObject) != null).OrderBy(s => s.ObjectIndex).Select(s => s.ObjectIndex + ":" + PrivateStorage.BuilderOf(s.ObjectIndex)).ToList();
				Check(ref ok, monsters.Count > 0, who + ": " + monsters.Count + " shark(s) with the looks of monster level " + MonsterDifficulty.Current);
				Check(ref ok, iron.Count > 0, who + ": iron on " + iron.Count + " outer floors");
				Check(ref ok, locks.Count > 0, who + ": a padlock on " + locks.Count + " storage(s)");
				Log("OLM SIGN sharks " + string.Join(",", monsters.ToArray()) + " iron " + string.Join(",", iron.Select(i => i.ToString()).ToArray()) + " locks " + string.Join(",", locks.ToArray()));
			}
			else if (part == "off")
			{
				if (olmStorage != null) BlockCreator.RemoveBlockNetwork(olmStorage, null, true);
				olmStorage = null;
				if (olmOptions != null) { MonsterDifficulty.Set(olmLevel); WorldOptions.Set(olmOptions); }
				olmOptions = null;
				yield return new WaitForSeconds(0.5f);
			}
			else { Fail("CIOptionLooksMp on|sign|off"); yield break; }
			if (ok) Log("PASS: option looks mp " + part + " " + who); else Fail("option looks mp " + part + " " + who);
		}

		[ConsoleCommand(name: "CIOptionShots", docs: "Dev, world: pictures shot_ol_<what>_<list>.png of a model wearing part lists, a copy posed over the raft in midday light. CIOptionShots <animal kind, storage or block name> <list or -> [more lists] [yaw=<deg>] [pitch=<deg>] [zoom=<x>]")]
		public static void OptionShotsCommand(string[] args) { StartTest(OptionShotsRoutine(args ?? new string[0])); }

		static IEnumerator OptionShotsRoutine(string[] args)
		{
			var words = args.Where(a => a.IndexOf('=') < 0).ToList();
			Func<string, float, float> num = (k, d) => { string v = args.FirstOrDefault(a => a.StartsWith(k + "=")); float f; return v != null && float.TryParse(v.Substring(k.Length + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) ? f : d; };
			if (words.Count < 2) { Fail("CIOptionShots <what> <list or -> ..."); yield break; }
			string what = words[0];
			GameObject model = null;
			foreach (AI_NetworkBehaviour a in Resources.FindObjectsOfTypeAll<AI_NetworkBehaviour>().Where(x => x != null && string.Equals(x.behaviourType.ToString(), what, StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.gameObject.scene.IsValid() ? 0 : 1))
			{
				model = OptionLooks.BodyRoot(a);
				if (model != null) break;
			}
			if (model == null)
				foreach (Block b in Resources.FindObjectsOfTypeAll<Block>()) if (b != null && UpgradeParts.CleanName(b.gameObject) == what) { model = b.gameObject; break; }
			if (model == null)
				foreach (PickupItem_Networked p in Resources.FindObjectsOfTypeAll<PickupItem_Networked>()) if (p != null && UpgradeParts.CleanName(p.gameObject).IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0) { model = p.gameObject; break; }
			Vector3? raft = CustomIslandSpawner.RaftPosition;
			if (model == null || !raft.HasValue) { Fail("option shots: no " + what + " to copy"); yield break; }
			int shots = 0;
			SetHour(num("hour", 12f));
			// (the box round each piece in the model's own measure: for placing parts on a model whose shape can't be read)
			if (words.Contains("-"))
				foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && !UpgradeParts.IsPart(f.GetComponent<Renderer>())).Take(12))
				{
					Matrix4x4 to = model.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
					Bounds m = f.sharedMesh.bounds, own = new Bounds(to.MultiplyPoint3x4(m.center), Vector3.zero);
					for (int i = 0; i < 8; i++) own.Encapsulate(to.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
					Log("  " + what + " " + f.name + (f.gameObject.activeInHierarchy ? "" : " (hidden)") + ": " + own.min.ToString("F3") + " to " + own.max.ToString("F3"));
				}
			foreach (string key in words.Skip(1))
			{
				var holder = new GameObject("CITEST_OptionShot");
				holder.SetActive(false);
				GameObject copy = UnityEngine.Object.Instantiate(model, holder.transform);
				foreach (MonoBehaviour m in copy.GetComponentsInChildren<MonoBehaviour>(true)) if (m != null) UnityEngine.Object.DestroyImmediate(m);
				foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
				foreach (Rigidbody r in copy.GetComponentsInChildren<Rigidbody>(true)) if (r != null) r.isKinematic = true;
				foreach (Animator an in copy.GetComponentsInChildren<Animator>(true)) if (an != null) an.enabled = false;
				copy.SetActive(true);
				holder.transform.position = raft.Value + Vector3.up * 14f;
				copy.transform.localPosition = Vector3.zero;
				copy.transform.localRotation = Quaternion.identity;
				if (key.StartsWith("Barrel")) OptionParts.SetFitted(copy, key);
				else OptionParts.Set(copy, key == "-" ? null : key, OptionLooks.ColourOf(76561198000000001UL));
				holder.SetActive(true);
				yield return null;
				yield return null;
				Bounds b = new Bounds(holder.transform.position, Vector3.zero);
				bool any = false;
				foreach (Renderer r in copy.GetComponentsInChildren<Renderer>())
				{
					if (!r.enabled || r is ParticleSystemRenderer) continue;
					var sk = r as SkinnedMeshRenderer;
					if (sk != null) sk.updateWhenOffscreen = true;
					if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
				}
				yield return null;
				Vector3 dir = Quaternion.Euler(num("pitch", 14f), 0f, 0f) * Vector3.back;
				dir = Quaternion.Euler(0f, num("yaw", 135f), 0f) * dir;
				yield return CameraShot(b.center + dir * (b.extents.magnitude * 2.1f / num("zoom", 1f)), b.center, "ol_" + what + "_" + (key == "-" ? "Raft" : key.Replace('@', '_').Replace('+', '_')));
				shots++;
				UnityEngine.Object.Destroy(holder);
				yield return null;
			}
			Log("PASS: option shots (" + shots + ")");
		}

		[ConsoleCommand(name: "CIOptionWrecks", docs: "Dev, world (host, 'CI ...'): a ghost ship, a ghost raft and a trader's raft beside the raft wear their own 3D parts, once, standing on their decks; an ordinary generated island gets none. Pictures shot_ol_wreck_<type>_<side>.png at the world's hour (the ghost ship: as at night). Takes them away again. CIOptionWrecks [ghostship|ghostraft|traderraft] = only that one.")]
		public static void OptionWrecksCommand(string[] args) { StartTest(OptionWrecksRoutine(args ?? new string[0])); }

		static IEnumerator OptionWrecksRoutine(string[] args)
		{
			bool ok = true;
			Network_Player me = RAPI.GetLocalPlayer();
			Vector3? raft = CustomIslandSpawner.RaftPosition;
			if (!Raft_Network.IsHost || me == null || !raft.HasValue || !(SaveAndLoad.CurrentGameFileName ?? "").StartsWith("CI ")) { Fail("CIOptionWrecks: the host, in a test world 'CI ...'"); yield break; }
			var plain = new GameObject("CITEST_Plain");
			Check(ref ok, OptionLooks.Wreck(plain, "gen-tropical-5") == 0 && plain.transform.childCount == 0, "an ordinary generated island gets no parts");
			UnityEngine.Object.Destroy(plain);
			bool? nightBefore = GhostShip.TestNight;
			var optionsBefore = new HashSet<string>(WorldOptions.Current);
			var types = new[] { GhostShip.TypeName, GhostRafts.TypeName, TraderRaft.TypeName }.Where(t => args.Length == 0 || args.Contains(t)).ToArray();
			for (int i = 0; i < types.Length; i++)
			{
				string type = types[i];
				bool ship = type == GhostShip.TypeName;
				// (with its option off GhostShip.Tick takes a ghost ship away again)
				if (ship) { GhostShip.TestNight = true; WorldOptions.Set(new HashSet<string>(WorldOptions.Current) { WorldOptions.GhostShip }); }
				SetHour(ship ? 22.5f : 12f);
				MapType mt = MapTypes.Get(type);
				float el;
				IslandGenSettings s = MapTypes.Roll(mt, new System.Random(41 + i), out el);
				string name = CustomIslandSpawner.FreeName(ship ? GhostShip.NamePrefix + s.Seed : CustomIslandSpawner.GeneratedPrefix + type + "-" + s.Seed);
				Vector3 place = raft.Value + Quaternion.Euler(0f, 120f * i, 0f) * new Vector3(0f, 0f, 90f);
				place.y = 0f;
				IslandWorldState.Entry e = IslandWorldState.Add(name, place, null, false);
				e.Loading = true;
				DynamicIslands.instance.StartCoroutine(CustomIslandSpawner.GenerateAndSpawn(() => MapTypes.Create(mt, s, el, name), name, e));
				for (float t = 0f; t < 40f && (e.Root == null || e.Loading); t += 0.5f) { yield return new WaitForSeconds(0.5f); KeepAlive(me); }
				if (e.Root == null) { Check(ref ok, false, type + " came"); continue; }
				yield return new WaitForSeconds(2.5f);
				OptionLooks.Now();
				yield return null;
				List<Renderer> own = e.Root.GetComponentsInChildren<Renderer>().Where(r => UpgradeParts.IsPart(r)).ToList();
				Check(ref ok, own.Count > 0, type + ": its own parts (" + own.Count + ")");
				Check(ref ok, OptionLooks.Wreck(e.Root, name) == 0, type + ": only once");
				if (own.Count > 0)
				{
					Bounds b = own[0].bounds;
					foreach (Renderer r in own) b.Encapsulate(r.bounds);
					Renderer[] floor = e.Root.GetComponentsInChildren<Renderer>().Where(r => !UpgradeParts.IsPart(r) && r.GetComponentsInParent<Transform>(true).Any(x => x.name.StartsWith("Block_Foundation"))).ToArray();
					Bounds d = floor.Length > 0 ? floor[0].bounds : b;
					foreach (Renderer r in floor) d.Encapsulate(r.bounds);
					Log("  " + type + ": deck " + d.min.ToString("F2") + " to " + d.max.ToString("F2") + ", parts " + b.min.ToString("F2") + " to " + b.max.ToString("F2"));
					Vector3 off = b.center - d.center;
					Check(ref ok, Mathf.Abs(off.x) < 4f && Mathf.Abs(off.z) < 4f && b.min.y < d.max.y + 0.1f, type + ": the parts stand on its deck");
					// (away from the raft, so nothing of it stands in the way)
					Vector3 mid = new Vector3(d.center.x, d.max.y + 1.5f, d.center.z);
					float far = Mathf.Max(d.size.x, d.size.z) * 0.85f + 5f;
					foreach (int yaw in new[] { 35, 150, 215, 325 })
						yield return CameraShot(mid + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * far + Vector3.up * (yaw == 215 ? 6f : 2.2f), mid, "ol_wreck_" + type + "_" + yaw);
				}
				GhostShip.Remove(e, "the test's end");
				yield return new WaitForSeconds(1f);
				Check(ref ok, IslandWorldState.Islands.All(x => x.HostName != name), type + ": gone again");
			}
			GhostShip.TestNight = nightBefore;
			WorldOptions.Set(optionsBefore);
			SetHour(12f);
			if (ok) Log("PASS: option wrecks"); else Fail("option wrecks");
		}
	}
}
