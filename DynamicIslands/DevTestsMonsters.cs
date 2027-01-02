using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>The mod's own monsters in the game: every one on the test island 'Monster Meadow' (recipe monster_meadow) looked at,
	/// walked with, attacked by, dodged, hurt, killed and taken from.</summary>
	public static partial class DevTests
	{
		const string MonsterIsland = "Monster Meadow", MonsterCrag = "Monster Crag";
		static IslandWorldState.Entry monsterEntry;

		[ConsoleCommand(name: "CIMonsters", docs: "Dev, world (host, 'CI ...'; needs the island 'Monster Meadow' from CIRecipe monster_meadow): the mod's monsters one after another - carried by a hidden animal, the model on, health, strolls on the ground, notices, every attack hits a player who stands still and misses one who steps aside in time, hurt, death, loot. CIMonsters [name ...] [nopics] [quick: no dodging] [dodge: only the dodging, five times per attack] [slow: at 6 frames a second]. Pictures play_mon_*.jpg")]
		public static void MonstersCommand(string[] args) { StartTest(OnNormal(MonstersOn(MonsterIsland, MonsterKinds.All.Where(k => k.Deep == null).Select(k => k.Name).ToArray(), args ?? new string[0]))); }

		static IEnumerator MonsterMeadow(string island, Action<bool> done)
		{
			// (WorldHandled is the host's: a joined player waited the whole minute here, beside the monster of the test before, and was dead when its own began)
			for (float w = 0f; w < 60f && !(LoadSceneManager.IsGameSceneLoaded && (Raft_Network.IsHost ? WorldDirector.WorldHandled : IslandWorldState.Islands.Any(x => x.HostName == island && x.Root != null))); w += Time.unscaledDeltaTime) yield return null;
			monsterEntry = IslandWorldState.Islands.FirstOrDefault(x => x.HostName == island && x.Root != null);
			if (monsterEntry == null && Raft_Network.IsHost)
			{
				Vector3? spot = ScSpot(island, 400f, IslandSpawner.ElevationOf(island));
				if (!spot.HasValue) { Fail("monsters: no open sea for '" + island + "'"); done(false); yield break; }
				var made = new List<IslandWorldState.Entry>(); yield return ScBring(island, spot.Value, made); monsterEntry = made.LastOrDefault();
				if (monsterEntry == null || monsterEntry.Root == null) { Fail("monsters: '" + island + "' didn't come"); done(false); yield break; }
				yield return WaitIslandSettled(monsterEntry, 0.5f, 4f);
			}
			done(monsterEntry != null);
		}

		[ConsoleCommand(name: "CIMonsterStatues", docs: "Dev, editor (island 'Monster Meadow' open, e.g. after CIRecipe monster_meadow; pets = the raft's animals, after CIRecipe pet_meadow; deep = the ten big sea monsters, after CIRecipe monster_deep): every monster placed there shows its model with its colours, not the stand-in shape, and the object list's tiles have their pictures; a picture of each: shot_statue_<name>.png")]
		public static void MonsterStatuesCommand(string[] args) { StartTest(MonsterStatuesOn(args != null && args.Contains("pets") ? PetKinds.All.Where(k => k.Made).Select(k => k.Name) : MonsterKinds.All.Where(k => (k.Deep != null) == (args != null && args.Contains("deep"))).Select(k => k.Name))); }

		static IEnumerator MonsterStatuesOn(IEnumerable<string> names)
		{
			yield return WaitForEditor(false); monsterWrong.Clear(); float began = Time.realtimeSinceStartup;
			GameObject placed = GameObject.Find("PlacedObjects"); string[] want = names.ToArray(); Func<bool> here = () => placed != null && placed.GetComponentsInChildren<MonsterStatue>().Any(x => want.Contains(x.Monster));
			// (another island open: the sea monsters' own one, if this Raft has it)
			if (!here() && want.Any(x => MonsterKindsDeep.All.Any(k => k.Name == x)) && System.IO.File.Exists(IslandSpawner.PathFor("Monster Deep"))) { DynamicIslands.LoadIsland("Monster Deep"); for (float w = 0f; w < 90f && !here(); w += Time.unscaledDeltaTime) { yield return null; placed = GameObject.Find("PlacedObjects"); } yield return new WaitForSecondsRealtime(3f); }
			if (placed == null) { Fail("monster statues: no island open in the editor"); yield break; }
			foreach (string k in names)
			{
				MonsterStatue s = placed.GetComponentsInChildren<MonsterStatue>().FirstOrDefault(x => x.Monster == k); if (s == null) { MonsterCheck(false, k + ": not on the island"); continue; }
				for (float w = 0f; w < 40f && !s.Shown; w += Time.unscaledDeltaTime) yield return null;
				Transform model = s.transform.Find("Model"); MeshRenderer r = model != null ? model.GetComponent<MeshRenderer>() : null;
				MonsterCheck(r != null && r.sharedMaterial != null && r.sharedMaterial.mainTexture != null, k + ": its model stands there, with its colours"); if (r == null) continue;
				float size = r.bounds.extents.magnitude; Vector3 look = r.bounds.center, from = look + (s.transform.forward * 1.0f + s.transform.right * 0.7f).normalized * size * 2.1f + Vector3.up * size * 0.5f;
				yield return CameraShot(from, look, "statue_" + k);
			}
			Log("longest step of loading a model: " + MonsterLooks.LongestStep.ToString("F0") + " ms (" + MonsterLooks.LongestWhat + "), all there after " + (Time.realtimeSinceStartup - began).ToString("F0") + " s");
			if (monsterWrong.Count == 0) Log("PASS: monster statues"); else Fail("monster statues: " + string.Join("; ", monsterWrong.ToArray()));
		}

		/// <summary>The one on the sea floor is meant (CIMonsterBosses GiantCrab deep).</summary>
		static bool monsterDeep;
		static MonsterBody MonsterAt(string name)
		{
			if (Raft_Network.IsHost && monsterEntry != null && monsterEntry.Root != null)
				foreach (CreatureSpawnPoint p in monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true)) if (p.Kind != null && p.Kind.Monster != null && p.Kind.Monster.Name == name && (p.Kind.Monster.Water || monsterDeep == p.transform.position.y < -1.6f)) { MonsterBody b = p.Spawned.Select(MonsterBody.Of).FirstOrDefault(x => x != null && !x.Dead); if (b != null) return b; }
			return monsterDeep ? null : MonsterBody.All.FirstOrDefault(b => b != null && b.Kind.Name == name && !b.Dead);
		}

		/// <summary>A place on the ground (or in the water) this far from a monster, in a direction from its front.</summary>
		/// <summary>In the sea: it swims there, or it is one of the shore on the sea floor.</summary>
		static bool MonsterWet(MonsterBody b) { return b.Kind.Water || b.transform.position.y < -1.6f; }

		static Vector3 MonsterNear(MonsterBody b, float far, float angle)
		{
			Vector3 d = Quaternion.AngleAxis(angle, Vector3.up) * (b.Holder != null ? b.Holder : b.transform).forward, at = b.transform.position + d * far; if (!b.Kind.Water) at.y = b.OnGround(at).y + 0.05f; return at;
		}

		/// <summary>This far off, behind it if there is dry land (for one that lives on land): a player set down in the sea stays a swimmer, and drifts up into the air.</summary>
		static Vector3 MonsterDry(MonsterBody b, float far)
		{
			if (!MonsterWet(b)) foreach (float a in new[] { 180f, 150f, -150f, 120f, -120f, 90f, -90f, 60f, -60f, 0f }) { Vector3 p = MonsterNear(b, far, a); if (p.y > 0.8f) return p; }
			return MonsterNear(b, far, 180f);
		}

		static void MonsterStand(Network_Player me, MonsterBody b, Vector3 feet)
		{
			// (the player's own point is a metre or so over the feet)
			float up = me.transform.position.y - me.FeetPosition.y; PlayerMove.To(me, b.Kind.Water ? feet : feet + Vector3.up * (up + 0.08f), MonsterWet(b) ? ControllerType.Water : ControllerType.Ground); KeepAlive(me);
		}

		/// <summary>What is drawn near a monster and belongs neither to it, the island nor the player: a thing left hanging in the air shows here by name.</summary>
		static string MonsterStrangers(MonsterBody b, Network_Player me)
		{
			Transform root = monsterEntry != null && monsterEntry.Root != null ? monsterEntry.Root.transform : null;
			return string.Join(", ", UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer) && (r.bounds.center - b.transform.position).magnitude < 12f && r.bounds.size.magnitude < 14f && !r.transform.IsChildOf(b.transform) && !r.transform.IsChildOf(me.transform) && (root == null || !r.transform.IsChildOf(root)))
				.Select(r => { string n = r.name; for (Transform t = r.transform.parent; t != null; t = t.parent) n = t.name + "/" + n; return n + " " + (r.bounds.center.y - b.transform.position.y).ToString("F1") + " m up"; }).Distinct().Take(12).ToArray());
		}

		static IEnumerator MonsterPicture(MonsterBody b, string what, float angle = 35f, float far = 2.3f, float up = 0.55f)
		{
			bool wet = MonsterWet(b); float size = Mathf.Max(b.Kind.Length, b.Kind.Height) * b.Scale; if (wet) size = Mathf.Min(size, 5f); Vector3 look = b.Kind.Water ? b.transform.position + Vector3.up * (b.Kind.High - b.Kind.Low) * 0.5f * b.Scale : b.transform.position + Vector3.up * b.Kind.Height * 0.45f * b.Scale, from = look; int least = int.MaxValue;
			// (from the side with the fewest plants in the way)
			Renderer[] things = monsterEntry != null && monsterEntry.Root != null ? monsterEntry.Root.GetComponentsInChildren<Renderer>().Where(r => r.bounds.size.magnitude < 14f && (r.bounds.center - look).magnitude < size * far + 8f && !r.transform.IsChildOf(b.transform)).ToArray() : new Renderer[0];
			foreach (float a in new[] { angle, -angle, angle + 25f, -angle - 25f, angle * 0.4f, -angle * 0.4f, 180f - angle, angle - 180f })
			{
				Vector3 p = look + Quaternion.AngleAxis(a, Vector3.up) * b.Holder.forward * size * far * 0.75f + Vector3.up * size * up; if (wet) { RaycastHit bed; p.y = Mathf.Min(p.y, -1.6f); if (Physics.Raycast(new Vector3(p.x, 0f, p.z), Vector3.down, out bed, 40f, (int)LayerMasks.MASK_GroundMask_NonRaft | (1 << IslandSpawner.TerrainLayer), QueryTriggerInteraction.Ignore)) { if (bed.point.y > -2.3f) continue; p.y = Mathf.Max(p.y, bed.point.y + 0.6f); } } var ray = new Ray(p, look - p); float way = (look - p).magnitude; int n = things.Count(r => { float at; return r.bounds.Contains(p) || (r.bounds.IntersectRay(ray, out at) && at < way * 0.85f); });
				if (n < least) { least = n; from = p; } if (n == 0) break;
			}
			if (least == int.MaxValue) from = look + b.Holder.right * size + Vector3.up * 0.8f; // (shallow all round)
			// (a long swimmer from near by and from under the surface: from 17 m away and 5 m up only the sea was seen, 12-27)
			if (!wet) from.y = Mathf.Max(from.y, b.OnGround(from).y + 0.4f);
			// (time nearly stands still meanwhile: the picture shows the moment it was asked for)
			MonsterClock(0.01f); yield return PlayPicture("mon_" + monsterTag + b.Kind.Name + "_" + what, from, look, MonsterWet(b) ? 14f : 0f); MonsterClock(1f);
		}

		/// <summary>The game's clock, and the sea's with it. The sea's stands quite still while the game's nearly does: Raft works a wave's height out between two moments,
		/// and with those a hair apart everything afloat (loose planks, a swimmer) is thrown up to 60 m up and down for minutes (mon3 12-25).</summary>
		static void MonsterClock(float speed)
		{
			Time.timeScale = speed; GameManager g = SingletonGeneric<GameManager>.Singleton; if (g != null && g.water != null) g.water.Time = speed < 1f ? Time.time : -1f;
		}

		/// <summary>'slow': 6 frames a second, as on a machine that stutters (Raft's own static is set too: it puts that one into Unity's every frame).</summary>
		static void MonsterSlow(bool on)
		{
			if (on == monsterSlow) return; monsterSlow = on;
			if (on) { monsterCap = GameManager.targetFrameRate; monsterSync = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0; GameManager.targetFrameRate = Application.targetFrameRate = 6; }
			else { QualitySettings.vSyncCount = monsterSync; GameManager.targetFrameRate = Application.targetFrameRate = monsterCap; }
		}
		static bool monsterSlow; static int monsterCap, monsterSync;

		/// <summary>A picture with one of Raft's characters (1.8 m tall) standing beside it: how big it is.</summary>
		static IEnumerator MonsterBeside(MonsterBody b)
		{
			GameObject man = null; try { man = Survivors.Model(Behaviours.Characters().First(c => c != null && c.modelPrefab != null), "CIBeside"); } catch (Exception e) { Log("  no figure to stand beside it: " + e.Message); }
			if (man == null) yield break;
			float wide = Mathf.Max(b.Kind.Length, b.Kind.Height) * b.Scale; Vector3 side = b.Holder.right, at = b.transform.position + side * (wide * 0.62f + 0.55f); at.y = b.Kind.Water ? b.transform.position.y - 0.2f : b.OnGround(at).y;
			man.transform.position = at; Vector3 look = (b.transform.position + at) * 0.5f + Vector3.up * 0.85f, from = look + (b.Holder.forward * 1.0f + side * 0.25f).normalized * (wide + 2.6f) + Vector3.up * 0.7f; if (!MonsterWet(b)) from.y = Mathf.Max(from.y, b.OnGround(from).y + 0.5f);
			man.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(from - at, Vector3.up)); man.SetActive(true); yield return new WaitForSeconds(0.3f); yield return PlayPicture("mon_" + monsterTag + b.Kind.Name + "_beside", from, look, MonsterWet(b) ? 14f : 0f); UnityEngine.Object.Destroy(man);
		}

		static string monsterTag = "";
		static readonly List<string> monsterWrong = new List<string>();
		static void MonsterCheck(bool good, string what) { if (!good) monsterWrong.Add(what); Log((good ? "  ok: " : "  WRONG: ") + what); }

		static IEnumerator MonstersOn(string island, string[] all, string[] args)
		{
			if (!CvInTestWorld("monsters")) yield break;
			if (!Raft_Network.IsHost) { Fail("monsters: run as the host"); yield break; }
			bool pics = !args.Contains("nopics"), quick = args.Contains("quick"), there = false; monsterDeep = args.Contains("deep"); List<string> names = all.Where(n => !args.Any(a => MonsterKinds.Of(a) != null) || args.Any(a => MonsterKinds.Of(a) != null && MonsterKinds.Of(a).Name == n)).ToList();
			MonsterClock(1f); yield return EnsureAlive(); monsterWrong.Clear(); float began = Time.realtimeSinceStartup;
			yield return MonsterMeadow(island, x => there = x); if (!there) yield break;
			Network_Player me = RAPI.GetLocalPlayer(); int passed = 0;
			// (the animals come some seconds after the island: its walking ground is made first)
			for (float w = 0f; w < 40f && names.Any(n => MonsterAt(n) == null); w += 0.5f) yield return new WaitForSeconds(0.5f);
			Log("MONSTERS on '" + island + "': " + MonsterBody.All.Count + " of " + all.Length + " after " + (Time.realtimeSinceStartup - began).ToString("F0") + " s; longest step of loading a model " + MonsterLooks.LongestStep.ToString("F0") + " ms (" + MonsterLooks.LongestWhat + ")");
			MonsterSlow(args.Contains("slow"));
			foreach (string name in names)
			{
				int before = monsterWrong.Count; MonsterBody b = MonsterAt(name); if (b == null) { MonsterCheck(false, name + ": not there"); continue; }
				if (args.Contains("dodge")) yield return MonsterDodges(me, b); else yield return MonsterOne(me, b, pics, quick);
				foreach (MonsterBody other in MonsterBody.All) if (other != null && other.Brain != null) other.Brain.OnlyAct = -1;
				if (monsterWrong.Count == before) passed++; Log("MONSTER " + name + (monsterWrong.Count == before ? ": good" : ": " + (monsterWrong.Count - before) + " thing(s) wrong"));
				yield return EnsureAlive();
			}
			Log("longest step of loading a model: " + MonsterLooks.LongestStep.ToString("F0") + " ms (" + MonsterLooks.LongestWhat + "); sounds played " + MonsterSounds.Played);
			MonsterSlow(false);
			if (monsterWrong.Count == 0 && passed == names.Count) Log("PASS: monsters (" + passed + ") in " + (Time.realtimeSinceStartup - began).ToString("F0") + " s"); else Fail("monsters: " + string.Join("; ", monsterWrong.ToArray()));
		}

		/// <summary>'dodge': every attack begun five times against a player who gets out of its way in time, and none may hit (one try can be luck).</summary>
		static IEnumerator MonsterDodges(Network_Player me, MonsterBody b)
		{
			foreach (MonsterBody other in MonsterBody.All) if (other != null && other.Brain != null) other.Brain.OnlyAct = 99;
			// (its model first: begun 7 s after the island, its moves weren't there yet, 2027-01-02)
			MonsterStand(me, b, MonsterDry(b, Mathf.Max(b.Kind.Sight, b.Kind.Wakes) * 1.35f + 2f)); for (float w = 0f; w < 60f && b != null && (b.Skin == null || b.Moves == null || b.Holder == null); w += Time.deltaTime) { KeepAlive(me); yield return null; }
			if (b == null || b.Moves == null || b.Holder == null) { MonsterCheck(false, (b != null ? b.Kind.Name : "it") + ": its model never came"); yield break; }
			foreach (MonsterAttack a in b.Kind.Attacks)
			{
				if (a.Damage <= 0f || a.Reach == MonsterReach.Cloud) continue;
				int hits = 0, tries = 0; for (int all = 0; tries < 5 && all < 12 && b != null && !b.Dead; all++) { bool hit = false; yield return EnsureAlive(); yield return MonsterTrial(me, b, a, true, false, (x, d) => hit = x); if (monsterHeld) continue; tries++; if (hit) hits++; }
				MonsterCheck(hits == 0 && tries == 5, b.Kind.Name + " attack " + a.Act + ": hits " + hits + " of " + tries + " times a player who steps aside in time");
				// (a swimmer that hasn't turned to the player yet as it strikes, and the player gets out of the way on the side where its nose still points)
				if (!b.Kind.Water || a.Reach != MonsterReach.Dash) continue;
				hits = tries = 0; for (int all = 0; tries < 4 && all < 10 && b != null && !b.Dead; all++) { bool hit = false; monsterTurned = all % 2 == 0 ? 150f : -150f; yield return EnsureAlive(); yield return MonsterTrial(me, b, a, true, false, (x, d) => hit = x); monsterTurned = 0f; if (monsterHeld) continue; tries++; if (hit) hits++; }
				MonsterCheck(hits == 0 && tries == 4, b.Kind.Name + " attack " + a.Act + ", begun while turned away: hits " + hits + " of " + tries + " times a player who steps aside in time");
			}
		}

		static IEnumerator MonsterOne(Network_Player me, MonsterBody b, bool pics, bool quick)
		{
			MonsterKind k = b.Kind; string n = k.Name; MonsterBrain brain = b.Brain; monsterTag = "";
			foreach (MonsterBody other in MonsterBody.All) if (other != null && other.Brain != null) other.Brain.OnlyAct = other == b ? -1 : 99; // (its neighbours keep still)
			// near enough to be drawn, too far to be noticed
			MonsterStand(me, b, MonsterDry(b, Mathf.Max(k.Sight, k.Wakes) * 1.35f + 2f)); yield return new WaitForSeconds(0.4f);
			for (float w = 0f; w < 12f && b != null && b.Skin == null; w += 0.1f) yield return new WaitForSeconds(0.1f);
			if (b == null || b.Skin == null) { MonsterCheck(false, n + ": its model never came"); yield break; }
			yield return new WaitForSeconds(0.6f);
			Stat_Health h = b.Ai.networkEntity.stat_health; CreatureSpawnPoint spot = CreatureSpawner.SpotOf(b.Ai); float times = spot != null ? ObjectProps.GetFloat(spot.Props, ObjectProps.CreatureHealth, 1f) : 1f, size = spot != null ? ObjectProps.GetFloat(spot.Props, ObjectProps.CreatureSize, 1f) : 1f; bool boss = times > 1.5f; if (boss) monsterTag = "boss_";
			MonsterCheck(Mathf.Abs(h.Max - k.Health * times) < 0.6f && Mathf.Abs(h.Value - h.Max) < 0.6f && Mathf.Abs(b.Scale - size) < 0.02f, n + ": health " + h.Value + "/" + h.Max + " (wanted " + k.Health * times + "), size " + b.Scale.ToString("F2"));
			MonsterCheck(!b.GetComponentsInChildren<Renderer>(true).Any(r => r != b.Skin && r.enabled && !(r is ParticleSystemRenderer) && !r.transform.IsChildOf(b.Holder)), n + ": the animal that carries it isn't seen");
			MonsterCheck(b.Skin.sharedMaterial != null && b.Skin.sharedMaterial.mainTexture != null, n + ": its colours are on");
			MonsterCheck(b.HitBoxes >= 3, n + ": " + b.HitBoxes + " hit boxes");
			if (!k.Water) { float low, high; b.Moves.Soles(out low, out high); if (low > -90f) MonsterCheck(low > -0.1f && high < 0.1f, n + ": its feet are on the ground (" + (low * 100f).ToString("F0") + " to " + (high * 100f).ToString("F0") + " cm)"); }
			if (pics) { yield return MonsterPicture(b, k.Wakes > 0f ? "asleep" : "idle"); yield return MonsterBeside(b); }

			// it strolls (not a plant, not one asleep)
			if (!k.Rooted && k.Wakes <= 0f)
			{
				Vector3 from = b.transform.position; float went = 0f; Vector3 last = from; bool shot = false;
				for (float w = 0f; w < 14f && went < 2.5f; w += Time.deltaTime) { if (k.Shy) LookAt(me, me.transform.position * 2f - b.transform.position); yield return null; if (b == null) yield break; went += (b.transform.position - last).magnitude; last = b.transform.position; if (pics && !shot && went > 1.2f) { shot = true; yield return MonsterPicture(b, "walk", 70f); } }
				MonsterCheck(went > 1f, n + ": strolled " + went.ToString("F1") + " m" + " (" + brain.Now + (b.Frozen ? ", frozen" : "") + ", the player " + (me.FeetPosition - b.transform.position).magnitude.ToString("F0") + " m away)");
			}
			// it notices the player and comes
			MonsterStand(me, b, k.Rooted ? MonsterNear(b, k.Attacks.Max(a => a.To) * 0.75f * b.Scale, 0f) : MonsterOpen(b, k.Wakes > 0f ? k.Wakes * 0.8f : Mathf.Min(8f, k.Sight * 0.7f))); // (where it can see the player: on a slope the first spot was behind a rise of sand, 12-27)
			if (k.Water) for (int turn = 1; turn < 12 && MonsterSight(b, me) != "in plain sight"; turn++) MonsterStand(me, b, b.transform.position + Quaternion.AngleAxis((turn % 2 == 0 ? -15f : 15f) * turn, Vector3.up) * b.Holder.forward * Mathf.Min(8f, k.Sight * 0.7f));
			int hitsBefore = b.Landed; float took = 0f, start = (me.FeetPosition - b.transform.position).magnitude;
			for (; took < 14f && brain.Attacked.Sum() == 0; took += Time.deltaTime) { yield return null; KeepAlive(me); if (k.Shy) LookAt(me, me.transform.position * 2f - b.transform.position); }
			MonsterCheck(brain.Attacked.Sum() > 0, n + ": first attack " + took.ToString("F1") + " s after the player came to " + start.ToString("F1") + " m" + (brain.Attacked.Sum() > 0 ? "" : " (" + brain.Now + ", " + (me.FeetPosition - b.transform.position).magnitude.ToString("F1") + " m away, gave up: " + (brain.GaveUp ?? "no") + ", " + MonsterSight(b, me) + ")"));
			MonsterCheck(b.Awake, n + ": awake");

			// each attack: on a player who stands still, then on one who steps aside when it can be seen where it goes
			foreach (MonsterAttack a in k.Attacks)
			{
				if (a.Reach == MonsterReach.None || a.Boss && !boss && a.Deep == null) continue;
				bool? hit = null; float damage = 0f; yield return MonsterTrial(me, b, a, false, pics, (x, d) => { hit = x; damage = d; });
				if (b == null || b.Dead) { MonsterCheck(false, n + ": gone in the middle"); yield break; }
				float want = MonsterFx.DamageOf(b, a); MonsterCheck(hit == true && Mathf.Abs(damage - want) < 0.6f, n + " attack " + a.Act + " (" + a.Reach + "): " + (hit == true ? "hits a player who stands still for " + damage.ToString("F0") : "MISSED a player who stands still") + " (wanted " + want.ToString("F0") + ")");
				if (k.Water && a.Reach == MonsterReach.Dash)
				{
					monsterLow = true; bool low = false, deep = false; yield return MonsterTrial(me, b, a, false, false, (x, d) => { low = x; deep = d < 0f; }); monsterLow = false;
					if (deep) Log("  (the sea floor is out of its reach here)"); else MonsterCheck(low, n + " attack " + a.Act + ": " + (low ? "hits" : "MISSED") + " a player who swims a metre over the sea floor");
				}
				if (a.Reach == MonsterReach.Coil) yield return MonsterCoil(me, b, a, pics);
				if (quick || a.Reach == MonsterReach.Cloud) continue;
				for (int all = 0; all < 4 && (all == 0 || monsterHeld); all++) yield return MonsterTrial(me, b, a, true, false, (x, d) => hit = x);
				MonsterCheck(hit == false, n + " attack " + a.Act + (hit == true ? ": hits a player who steps aside in time" : ": can be stepped aside from"));
			}

			// one on land, left to itself, with the player in between its long and its short attacks
			if (!k.Water && b != null)
			{
				float s = Mathf.Max(1f, b.Scale), t = 0f; yield return EnsureAlive(); Vector3 back = brain.Home - b.transform.position; back.y = 0f; // (towards its place when it was led far from it: it gives up there, as it should)
				MonsterStand(me, b, k.Rooted ? MonsterNear(b, 2.4f, 0f) : back.magnitude > 8f ? b.OnGround(b.transform.position + back.normalized * 3f * s) : MonsterOpen(b, 3f * s)); int old = b.Landed, tries = brain.Attacked.Sum(); brain.OnlyAct = -1; brain.GaveUp = "";
				for (; t < 16f && b != null && b.Landed == old; t += Time.deltaTime) { KeepAlive(me); if (k.Shy) LookAt(me, me.transform.position * 2f - b.transform.position); yield return null; }
				MonsterCheck(b.Landed > old, n + ": left to itself, " + (b.Landed > old ? "hits" : "NEVER hit") + " a player 3 m away, after " + t.ToString("F1") + " s and " + (brain.Attacked.Sum() - tries) + " attack(s) (" + brain.Now + (brain.GaveUp.Length > 0 ? ", gave up: " + brain.GaveUp : "") + (b != null ? ", " + (me.FeetPosition - b.transform.position).magnitude.ToString("F1") + " m away now" : "") + ")");
				yield return EnsureAlive();
			}

			// one that lives in the water, left to itself, with the player a metre over the sea floor
			if (k.Water && b != null)
			{
				Vector3 at = MonsterOpen(b, 6f); RaycastHit sand; if (Physics.Raycast(new Vector3(at.x, -0.3f, at.z), Vector3.down, out sand, 60f, 1 << IslandSpawner.TerrainLayer, QueryTriggerInteraction.Ignore)) at.y = sand.point.y + 1f; float up = me.transform.position.y - me.FeetPosition.y;
				PlayerMove.To(me, at + Vector3.up * up, ControllerType.Water); KeepAlive(me); float over = me.FeetPosition.y - (at.y - 1f); int old = b.Landed, tries = brain.Attacked.Sum(); brain.OnlyAct = -1; float t = 0f;
				for (; t < 20f && b.Landed == old && b != null; t += Time.deltaTime) { yield return null; if (b.Landed == old) KeepAlive(me); }
				if (b == null) { MonsterCheck(false, n + ": gone in the middle"); yield break; }
				MonsterCheck(b.Landed > old, n + ": left to itself, " + (b.Landed > old ? "hits" : "NEVER hit") + " a player who swims " + over.ToString("F1") + " m over the sea floor, after " + t.ToString("F1") + " s and " + (brain.Attacked.Sum() - tries) + " attack(s), " + (me.FeetPosition - b.transform.position).magnitude.ToString("F1") + " m away, " + MonsterSight(b, me)); KeepAlive(me);
			}

			// hits on it, from a place where a weapon would look for it
			brain.OnlyAct = 99; for (float w = 0f; w < 6f && brain.Now == MonsterBrain.Doing.Attacks; w += Time.deltaTime) yield return null;
			MonsterStand(me, b, MonsterNear(b, 2.2f + k.Length * 0.3f * b.Scale, 180f)); yield return null; Physics.SyncTransforms();
			Vector3 eye = me.FeetPosition + Vector3.up * 1.6f, to = b.Middle - eye; RaycastHit[] rays = Physics.SphereCastAll(eye, 0.12f, to.normalized, to.magnitude + 1.5f, ~0, QueryTriggerInteraction.Collide); var found = rays.Select(r => r.collider.GetComponentInParent<Network_Entity_Redirect>()).FirstOrDefault(r => r != null && r.entity == b.Ai.networkEntity);
			MonsterCheck(found != null, n + ": a weapon's reach finds it" + (found != null ? " (layer " + LayerMask.LayerToName(found.gameObject.layer) + ")" : ""));
			float was = h.Value; Network_Host host = ComponentManager<Network_Host>.Value; host.DamageEntity(b.Ai.networkEntity, found != null ? found.transform : b.transform, 10f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(0.15f);
			string others = MonsterStrangers(b, me); if (others.Length > 0) Log("  near it: " + others);
			if (pics) yield return MonsterPicture(b, "hurt");
			MonsterCheck(h.Value < was && h.Value > 0f, n + ": a hit of 10 took " + (was - h.Value).ToString("F1"));

			if (boss) yield return MonsterPhase(me, b, spot); if (b == null) yield break;

			// death and loot
			host.DamageEntity(b.Ai.networkEntity, b.transform, 5000f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(2.6f);
			MonsterCheck(b != null && b.Dead && b.Machine.currentState == b.Machine.deadState, n + ": dead");
			if (b == null) yield break; if (pics) yield return MonsterPicture(b, "dead"); if (k.Deep != null) { DeepLeft(b); yield break; }
			PickupChanneling take = b.Ai.pickupItemChanneling; var box = take != null ? HarmonyLib.Traverse.Create(take).Field("pickupCollider").GetValue<Collider>() : null;
			MonsterCheck(box != null && box.enabled, n + ": its body can be taken from (" + (take != null && take.YieldHandler != null ? string.Join(", ", take.YieldHandler.Yield.Where(c => c != null && c.item != null).Select(c => c.amount + " " + c.item.UniqueName).ToArray()) : "no loot") + ")");
			MonsterCheck(take != null && take.YieldHandler != null && MonsterLootRight(b, take), n + ": on it " + MonsterLootText(MonsterGear.LootOf(k, b.Ai.ObjectIndex, b.IsBoss)));
		}

		/// <summary>One attack on this player, who stands still or steps aside once it is seen where it goes.</summary>
		/// <summary>A place this far from it that it can run to straight and see: in front of it if there is one.</summary>
		static Vector3 MonsterOpen(MonsterBody b, float far)
		{
			if (b.Kind.Water)
			{
				// (back towards its place when it is a way off: strike after strike straight on, it came too far from home and gave up, as it should)
				Vector3 home = b.Brain.Home - b.transform.position; home.y = 0f;
				return home.magnitude > 8f ? b.transform.position + home.normalized * far : MonsterNear(b, far, 0f);
			}
			// (a ghost has no agent, but walls all the same: only a place it can see, nearer by if there is none - the stand-in stood behind a wall, 12-29)
			if (b.Ai.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>() == null)
				foreach (float r in new[] { far, far * 0.6f, 1.6f }) foreach (float a in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 130f, -130f, 180f })
				{ Vector3 p = MonsterNear(b, r, a); if (b.Kind.Ghostly && !b.Brain.Inside(p, -1f)) continue; if (Helper.HasClearVision(b.Middle, p + Vector3.up * 0.9f, LayerMasks.MASK_Obstruction, r)) return p; }
			foreach (float a in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 130f, -130f, 180f })
			{
				Vector3 p = MonsterNear(b, far, a); UnityEngine.AI.NavMeshHit h; UnityEngine.AI.NavMeshAgent g = b.Ai.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>(); if (g == null) return p;
				if (!UnityEngine.AI.NavMesh.Raycast(b.transform.position, p, out h, new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = g.agentTypeID, areaMask = g.areaMask }) && Helper.HasClearVision(b.Middle, p + Vector3.up * 0.9f, LayerMasks.MASK_Obstruction, far - 0.6f)) return p;
			}
			return MonsterNear(b, far, 0f);
		}

		/// <summary>The middle of the test island (its root stands at the corner of its ground).</summary>
		static Vector3 MonsterMiddle()
		{
			Vector3[] p = monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).Where(x => x.Kind != null && x.Kind.Monster != null && !x.Kind.Monster.Water).Select(x => x.transform.position).ToArray();
			return p.Length == 0 ? monsterEntry.Root.transform.position : new Vector3(p.Average(x => x.x), p.Average(x => x.y), p.Average(x => x.z));
		}

		/// <summary>The player to the dry place farthest from every monster: with two players the host stands here while the other one fights.</summary>
		static void MonsterAway(Network_Player me)
		{
			if (monsterEntry == null || monsterEntry.Root == null) return; Vector3 mid = MonsterMiddle(), best = Vector3.zero; float most = 0f;
			for (int r = 0; r <= 84; r += 7) for (int a = 0; a < 360; a += 20)
			{
				Vector3 p = mid + Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward * r; p.y = 40f; p.y = MonsterThing.Ground(p, 1f, 80f); if (p.y > 39f || p.y < 1.2f) continue;
				float near = MonsterBody.All.Where(b => b != null && !b.Dead).Select(b => Mathf.Min(new Vector2(b.transform.position.x - p.x, b.transform.position.z - p.z).magnitude, new Vector2((b.Brain != null ? b.Brain.Home : b.transform.position).x - p.x, (b.Brain != null ? b.Brain.Home : b.transform.position).z - p.z).magnitude)).DefaultIfEmpty(99f).Min(); if (near > most) { most = near; best = p; }
			}
			if (most > 0f) PlayerMove.To(me, best + Vector3.up * (me.transform.position.y - me.FeetPosition.y + 0.1f), ControllerType.Ground); LookAt(me, me.transform.position * 2f - new Vector3(mid.x, me.transform.position.y, mid.z)); /* (the straw man stands still for anyone who looks at it) */ KeepAlive(me); Log("  the host stands " + most.ToString("F0") + " m from the nearest monster");
		}

		static string MonsterSight(MonsterBody b, Network_Player me)
		{
			Vector3 to = me.FeetPosition + Vector3.up * 0.9f; RaycastHit h; return Physics.Linecast(b.Middle, to, out h, LayerMasks.MASK_Obstruction) && (h.point - to).magnitude > 0.7f ? h.collider.name + " in between" : "in plain sight";
		}

		/// <summary>In the water: the player swims a metre over the sea floor instead of level with the monster.</summary>
		static bool monsterLow, monsterHeld; static float monsterTurned;
		static IEnumerator MonsterTrial(Network_Player me, MonsterBody b, MonsterAttack a, bool dodge, bool pics, Action<bool, float> done)
		{
			MonsterBrain brain = b.Brain; brain.OnlyAct = 99; float s = b.Scale;
			for (float w = 0f; w < 8f && brain.Now == MonsterBrain.Doing.Attacks; w += Time.deltaTime) yield return null;
			for (float w = 0f; w < 3f && b.Frozen; w += Time.deltaTime) yield return null;
			float far = Mathf.Lerp(a.From, a.To, a.Reach == MonsterReach.Dash || a.Reach == MonsterReach.Landing || a.Reach == MonsterReach.Throw || a.Reach == MonsterReach.Line || a.Reach == MonsterReach.Coil ? 0.55f : 0.6f) * s; if (a.Reach == MonsterReach.Cloud) far = a.Ahead * s;
			if (monsterFilm != null && far < 5f) far = Mathf.Lerp(a.From, a.To, 0.85f) * s; // (filmed: not in between its claws)
			Vector3 feet = MonsterOpen(b, far);
			// (a swimmer: the player's chest as high as its middle, but the feet not in the sand)
			if (b.Kind.Water) { RaycastHit sand; feet.y = b.Middle.y - 0.9f; if (Physics.Raycast(new Vector3(feet.x, -0.3f, feet.z), Vector3.down, out sand, 60f, 1 << IslandSpawner.TerrainLayer, QueryTriggerInteraction.Ignore)) 
				{
					if (monsterLow)
					{
						// (as far off as meant in all, not only along: over deep water the floor alone is out of its reach)
						float down = Mathf.Abs(sand.point.y + 1.9f - b.Middle.y); if (down > far * 0.9f) { done(false, -1f); yield break; }
						Vector3 flat = feet - b.transform.position; flat.y = 0f; feet = b.transform.position + flat.normalized * Mathf.Sqrt(far * far - down * down); feet.y = sand.point.y + 1f;
					}
					else feet.y = Mathf.Max(feet.y, sand.point.y + 0.15f);
				} feet.y += me.transform.position.y - me.FeetPosition.y; } MonsterStand(me, b, feet); for (int i = 0; i < 5 && !MonsterWet(b) && me.PersonController.controllerType != ControllerType.Ground; i++) { yield return null; MonsterStand(me, b, feet); }
			LookAt(me, b.Kind.Shy ? me.transform.position * 2f - b.transform.position : b.Middle); yield return new WaitForSeconds(0.15f);
			for (float w = 0f; w < 7f && UnityEngine.Object.FindObjectsOfType<MonsterThing>().Length > 0; w += Time.deltaTime) { KeepAlive(me); yield return null; } // (an earlier cloud or boulder gone first)
			for (float w = 0f; w < 3f && !b.Kind.Shy && Vector3.Angle(b.Holder.forward, Vector3.ProjectOnPlane(me.FeetPosition - b.transform.position, Vector3.up)) > 35f; w += Time.deltaTime) { KeepAlive(me); yield return null; } // (it only strikes at what is before it)
			float d0 = (me.FeetPosition - b.transform.position).magnitude; Vector3 its = b.transform.position; int landed = b.Landed; MonsterAct how = b.Moves.Acts[a.Act]; float hit = how.Hits[0], aim = a.Reach == MonsterReach.Landing ? a.GoFrom : a.Reach == MonsterReach.Dash || a.Reach == MonsterReach.Coil ? a.GoFrom - a.Locks : hit - a.Locks, end = how.Length + (a.Reach == MonsterReach.Throw ? 1.5f : a.Reach == MonsterReach.Cloud ? 2f : 0.9f), t0 = Time.time; bool shot1 = false, shot2 = false; float damage = 0f;
			if (monsterTurned != 0f) brain.Point(Quaternion.AngleAxis(monsterTurned, Vector3.up) * Vector3.ProjectOnPlane(me.FeetPosition - its, Vector3.up));
			if (monsterFilm != null) yield return monsterFilm(b);
			if (!brain.Force(a.Act)) { done(false, 0f); yield break; }
			bool back = a.Reach == MonsterReach.Arc || a.Reach == MonsterReach.Ball || a.Reach == MonsterReach.Spot, jumped = false; DeepAway? away = a.Away; if (away.HasValue) back = away.Value == DeepAway.Back; Vector3 updown = Vector3.zero; float upMost = 0f; Vector3 aside = Vector3.zero, stood = me.FeetPosition; if (back || away == DeepAway.Up && a.Reach != MonsterReach.Dash) aim = 0.25f; if (away == DeepAway.Up) { RaycastHit under; updown = me.FeetPosition.y > -5f && Physics.Raycast(me.FeetPosition, Vector3.down, out under, 60f, 1 << IslandSpawner.TerrainLayer) && under.distance > 4.5f ? Vector3.down : Vector3.up; } float last = how.Hits[how.Hits.Length - 1]; // (a third of a second to see it begin)
			Vector3 line = Vector3.ProjectOnPlane(stood - its, Vector3.up).normalized; monsterHeld = false; bool stalled = false, told = !dodge || a.Reach != MonsterReach.Dash;
			while ((Time.time - t0) * b.Slow < end)
			{
				yield return null; if (b == null || b.Dead) break; float t = (Time.time - t0) * b.Slow;
				if (!told && (b.Landed != landed || t > a.GoTo))
				{
					told = true; Vector3 went = Vector3.ProjectOnPlane(me.FeetPosition - stood, Vector3.up); float along = Vector3.Dot(went, line), off = Mathf.Max((went - line * along).magnitude, updown == Vector3.zero ? 0f : Mathf.Abs(me.FeetPosition.y - stood.y)), free = (MonsterWet(b) ? 3f : 5f) * Mathf.Max(0f, t - aim - 0.12f) / b.Slow; monsterHeld = off < free * 0.6f;
					Log("  dodged " + off.ToString("F1") + " m aside and " + along.ToString("F1") + " m along its line, of " + free.ToString("F1") + " m; it left its own line by " + Vector3.Cross(line, Vector3.ProjectOnPlane(b.transform.position - its, Vector3.up)).magnitude.ToString("F1") + " m" + (b.Landed != landed ? ", HIT" : "") + (monsterHeld ? " (something held the player up: doesn't count)" : ""));
				}
				upMost = Mathf.Max(upMost, me.FeetPosition.y - stood.y); if (jumped && b.Landed == landed && Time.unscaledDeltaTime > 0.2f) stalled = true; if (jumped && b.Landed != landed && damage == 0f && (stalled || Time.unscaledDeltaTime > 0.2f)) { monsterHeld = true; Log("  (the computer stood still while the player was in the air: doesn't count)"); }
				if (b.Landed == landed) KeepAlive(me); else if (damage == 0f) { if (jumped) Log("  jumped: " + upMost.ToString("F2") + " m at most, " + (me.FeetPosition.y - stood.y).ToString("F2") + " m up when it hit"); damage = MonsterFx.LastDamage; if (dodge) Log("  " + MonsterFx.LastFrom + " hit at " + t.ToString("F2") + " s of the attack, " + Vector3.ProjectOnPlane(me.FeetPosition - stood, Vector3.up).magnitude.ToString("F1") + " m from where it stood; " + d0.ToString("F1") + " m from the monster at first, " + (me.FeetPosition - b.transform.position).magnitude.ToString("F1") + " m now, which moved " + (b.transform.position - its).magnitude.ToString("F1") + " m"); }
				// (a player's own running pace; a jump for the wave)
				if (dodge && a.Reach == MonsterReach.Ring && a.Deep == null) { if (!jumped && t > hit + 0.02f) { jumped = true; me.PersonController.SetExternalVelocity(Vector3.up * me.PersonController.jumpSpeed, 0.1f); } }
				else if (dodge && t > aim + 0.12f && t < Mathf.Max(hit + 1.3f, last + 0.5f))
				{
					CharacterController c = me.PersonController.controller;
					// (straight to the side with the freer way, as somebody would run: not round it in a circle)
					Vector3 off = Vector3.ProjectOnPlane(me.FeetPosition - b.transform.position, Vector3.up).normalized; if (aside == Vector3.zero) { aside = Vector3.Cross(Vector3.up, off); Vector3 chest = me.FeetPosition + Vector3.up * 0.9f; RaycastHit w1, w2; int inWay = (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer); float free1 = Physics.SphereCast(chest, 0.3f, aside, out w1, 5f, inWay) ? w1.distance : 5f, free2 = Physics.SphereCast(chest, 0.3f, -aside, out w2, 5f, inWay) ? w2.distance : 5f; if (monsterTurned != 0f ? monsterTurned < 0f : free2 > free1) aside = -aside; }
					Vector3 side = updown != Vector3.zero ? updown : back ? off : aside;
					if (c != null && c.enabled) c.Move(side * (MonsterWet(b) ? 3f : 5f) * Time.deltaTime); else me.transform.position += side * (MonsterWet(b) ? 3f : 5f) * Time.deltaTime;
				}
				if (pics && !shot1 && t > hit * 0.72f) { shot1 = true; yield return MonsterPicture(b, "act" + a.Act + "_windup", 62f, 2.6f); }
				if (pics && !shot2 && t > hit + 0.08f) { shot2 = true; yield return MonsterPicture(b, "act" + a.Act + "_hit", 62f, 3.2f, 0.7f); }
			}
			bool got = b.Landed > landed; if (got && damage == 0f) damage = MonsterFx.LastDamage; if (!got && !dodge && b != null) { Vector3 c = me.FeetPosition + Vector3.up * 0.9f - b.Middle; Log("  it missed: at first " + d0.ToString("F1") + " m away, now " + Vector3.Dot(c, b.Holder.forward).ToString("F1") + " m ahead of its middle, " + Vector3.Dot(c, b.Holder.right).ToString("F1") + " m to the side, " + c.y.ToString("F1") + " m up, " + MonsterSight(b, me)); } KeepAlive(me); done(got, damage);
		}
	}
}
