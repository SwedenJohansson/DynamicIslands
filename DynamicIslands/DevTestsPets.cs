using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>Dev commands for the animals of the raft (PetKinds).</summary>
	public static partial class DevTests
	{
		static void PetLog(string s) { Debug.Log("[CITEST] " + s); }

		[ConsoleCommand(name: "CIPetDump", docs: "Dev, in a world: how Raft's own animal is put together (what carries ours): its parts, components, layers, colliders. CIPetDump [Chicken]")]
		public static void PetDump(string[] args)
		{
			AI_NetworkBehaviourType t = args != null && args.Length > 0 ? (AI_NetworkBehaviourType)Enum.Parse(typeof(AI_NetworkBehaviourType), args[0]) : PetKinds.Carrier;
			Network_Host_Entities host = ComponentManager<Network_Host_Entities>.Value; AI_NetworkBehaviour p = CreatureSpawner.PrefabForTest(host, t);
			if (p == null) { Fail("no prefab " + t); return; }
			PetParts(p.transform, 0);
			foreach (AI_State s in p.GetComponentsInChildren<AI_State>(true)) PetLog("STATE " + s.stateIndex + " " + s.GetType().Name + " on " + s.name);
			var d = p as AI_NetworkBehaviour_Domestic; if (d != null) foreach (string f in new[] { "defaultRaftState", "defaultLandmarkState", "capturedState", "carriedState", "hungryState", "eatState", "waterState", "carryPosOffset", "carryRotOffset", "thirdPcarryPosOffset", "thirdPcarryRotOffset" })
			{
				object v = Traverse.Create(d).Field(f).GetValue(); PetLog("FIELD " + f + " = " + (v is AI_State ? v.GetType().Name + " " + ((AI_State)v).stateIndex : Convert.ToString(v)));
			}
			PetLog("MASKS raft " + LayerMasks.MASK_DomesticRaftCollision.value + " landmark " + LayerMasks.MASK_DomesticLandmarkCollision.value + " ground " + LayerMasks.MASK_GroundMask.value + " obstruction " + LayerMasks.MASK_Obstruction.value + " rays " + LayerMasks.MASK_RaycastInteractable.value);
			for (int i = 0; i < 32; i++) if (LayerMask.LayerToName(i).Length > 0) PetLog("LAYER " + i + " " + LayerMask.LayerToName(i));
			Log("PASS: pet dump");
		}

		static void PetParts(Transform t, int deep)
		{
			var s = new StringBuilder("PART " + new string('.', deep) + t.name + " [" + t.gameObject.layer + "] " + (t.gameObject.activeSelf ? "" : "OFF ") + (t.tag != "Untagged" ? "tag=" + t.tag + " " : "") + "at " + t.localPosition.ToString("F2") + " ");
			bool any = false;
			foreach (Component c in t.GetComponents<Component>())
			{
				if (c is Transform || c == null) continue; any = true; s.Append(" | " + c.GetType().Name); var b = c as Behaviour; if (b != null && !b.enabled) s.Append("(off)");
				var bx = c as BoxCollider; if (bx != null) s.Append(" " + bx.center.ToString("F2") + " " + bx.size.ToString("F2"));
				var sp = c as SphereCollider; if (sp != null) s.Append(" " + sp.center.ToString("F2") + " r" + sp.radius.ToString("F2"));
				var cp = c as CapsuleCollider; if (cp != null) s.Append(" " + cp.center.ToString("F2") + " r" + cp.radius.ToString("F2") + " h" + cp.height.ToString("F2"));
				var cc = c as CharacterController; if (cc != null) s.Append(" " + cc.center.ToString("F2") + " r" + cc.radius.ToString("F2") + " h" + cc.height.ToString("F2"));
				var k = c as Collider; if (k != null) s.Append((k.isTrigger ? " trigger" : "") + (k.enabled ? "" : " off"));
			}
			if (any || t.childCount == 0 && deep < 4) PetLog(s.ToString());
			foreach (Transform x in t) PetParts(x, deep + 1);
		}

		[ConsoleCommand(name: "CIPets", docs: "Dev, in a test world 'CI ...': the raft's animals. CIPets raft | map | put <Kind> <n> [floor] | walk <seconds> [times as fast] [sail] | eat | hungry | young | limit | kill | floor | basket <Kind> | many <n> | list | clear | ways | room [look] | laid [here] | names [loaded|joined|guest <name>|is <name>] | down | look <Kind> <name> | say")]
		public static void PetsCommand(string[] args) { StartTest(PetsRoutine(args ?? new string[0])); }

		static float PtF(string s, float or) { float f; return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) ? f : or; }
		static List<PetBody> PtAll { get { return PetBody.All.Where(b => b != null && !b.Dead && b.Tame).OrderBy(b => b.Index).ToList(); } }
		/// <summary>Where it is, in the raft's space, on either player's machine.</summary>
		static Vector3 PtAt(PetBody b) { return b.Brain.Running || PetBody.Pivot == null ? b.Brain.At : PetBody.Pivot.InverseTransformPoint(b.transform.position); }
		static string PtSay(PetBody b) { PetWorld.Life l = PetWorld.LifeOf(b); return b.Kind.Name + " #" + b.Index + (b.Name != null ? " \"" + b.Name + "\"" : "") + " at " + PtAt(b).ToString("F2") + (b.OnRaft || b.Carried ? "" : " NOT ON THE RAFT (" + b.Ai.DomesticState + ")") + " " + b.Brain.Doing + " " + b.Mood + " age " + b.Age.ToString("F2") + (l != null ? " fed " + l.Fed.ToString("F2") + " starved " + l.Starved.ToString("F2") + " pair " + l.Pair.ToString("F2") + " gift " + l.Gift.ToString("F2") : " NO LIFE") + (b.Hungry ? " HUNGRY" : "") + " points " + b.Points.ToString("F1") + (b.Name != null ? " '" + b.Name + "'" : ""); }

		/// <summary>The floors of the test raft: 0 = the deck, 1 = the floor above. Where there is good floor there.</summary>
		static List<Vector3> PtSpots(int floor, float radius, float height)
		{
			var l = new List<Vector3>(); foreach (Block f in BlockCreator.GetPlacedBlocks()) { if (f == null || f.buildableItem == null) continue; string n = f.buildableItem.UniqueName; if (n != (floor == 0 ? "Block_Foundation" : "Block_Floor_Wood")) continue; Vector3 p = PetBody.Pivot.InverseTransformPoint(f.transform.position); float y; if (!PetFloor.Under(p, 0.5f, 0.5f, out y)) continue; p.y = y; if (PetFloor.Stands(p, radius, height)) l.Add(p); }
			return l;
		}

		static void PtMap()
		{
			foreach (float deck in new[] { 0f, 1f })
			{
				List<Vector3> s = PtSpots((int)deck, 0.1f, 0.3f); if (s.Count == 0) continue; float y = s[0].y; PetLog("MAP floor " + deck + " at " + y.ToString("F2") + ", x from " + (s.Min(p => p.x) - 0.75f).ToString("F1") + ", z from " + (s.Min(p => p.z) - 0.75f).ToString("F1"));
				int x0 = Mathf.FloorToInt((s.Min(p => p.x) - 1.5f) / PetFloor.Cell), x1 = Mathf.CeilToInt((s.Max(p => p.x) + 1.5f) / PetFloor.Cell), z0 = Mathf.FloorToInt((s.Min(p => p.z) - 1.5f) / PetFloor.Cell), z1 = Mathf.CeilToInt((s.Max(p => p.z) + 1.5f) / PetFloor.Cell);
				for (int z = z1; z >= z0; z--) { var r = new StringBuilder("MAP "); for (int x = x0; x <= x1; x++) { Vector3 p = new Vector3(x * PetFloor.Cell, y, z * PetFloor.Cell); float u; r.Append(!PetFloor.Under(p, 0.2f, 0.2f, out u) ? '.' : PetFloor.Stands(p, 0.16f, 0.4f) ? '#' : 'o'); } PetLog(r.ToString()); }
			}
		}

		static IEnumerator PtRaft()
		{
			var there = new HashSet<string>(); Func<float, float, string> key = (x, z) => Mathf.RoundToInt(x / 1.5f) + "," + Mathf.RoundToInt(z / 1.5f); foreach (Block b in BlockCreator.GetPlacedBlocks()) if (b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Foundation") { there.Add(key(b.transform.localPosition.x, b.transform.localPosition.z)); PetLog("starts with a foundation at " + b.transform.localPosition.ToString("F2")); }
			// 8 by 8, a hole of two cells in the deck
			for (int x = -2; x < 6; x++) for (int z = -2; z < 6; z++) { if (x == 3 && (z == 2 || z == 3) || there.Contains(x + "," + z)) continue; GfBlock("Block_Foundation", new Vector3(x * 1.5f, 0f, z * 1.5f), 0f); if (z == 0) yield return null; }
			yield return null;
			// a floor above over half of it, with the stairs up through a gap in it
			for (int x = -2; x < 2; x++) for (int z = 1; z < 6; z++) { for (int c = 0; c < 4; c++) if ((c % 2 == 0 && x == -2 || c % 2 == 1) && (c < 2 && z == 1 || c >= 2)) GfBlock("Block_Pillar_Wood", new Vector3(x * 1.5f + (c % 2 == 0 ? -0.75f : 0.75f), 0f, z * 1.5f + (c < 2 ? -0.75f : 0.75f)), 0f); yield return null; }
			for (int x = -2; x < 2; x++) for (int z = 1; z < 6; z++) { if (x == 1 && (z == 2 || z == 3)) continue; GfBlock("Block_Floor_Wood", new Vector3(x * 1.5f, 2.42f, z * 1.5f), 0f); yield return null; }
			GfBlock("Block_Stair", new Vector3(1.5f, 0f, 3f), 0f); yield return null; GfBlock("Block_Ladder", new Vector3(3f, 0f, 7.5f), 0f); yield return null;
			// both trays and grass on the deck, a meat tray above
			GfBlock(PetItems.TrayMeat, new Vector3(-2.6f, 0f, -2.4f), 0f); GfBlock(PetItems.TrayGreens, new Vector3(-1.4f, 0f, -2.4f), 0f); GfBlock(PetItems.TrayMeat, new Vector3(-2.6f, 2.42f, 7.2f), 0f); GfBlock("Placeable_Cropplot_Grass", new Vector3(6f, 0f, -1.5f), 0f); GfBlock("Placeable_Cropplot_Grass", new Vector3(6f, 0f, 1.5f), 0f); GfBlock("Placeable_Cropplot_Grass", new Vector3(6f, 0f, 6f), 0f); yield return new WaitForSeconds(1f); PetFloor.Clear();
			foreach (Block b in BlockCreator.GetPlacedBlocks()) if (b != null && b.buildableItem != null && !b.buildableItem.UniqueName.StartsWith("Block_F", StringComparison.Ordinal) && !b.buildableItem.UniqueName.StartsWith("Block_P", StringComparison.Ordinal)) PetLog("BLOCK " + b.buildableItem.UniqueName + " " + b.transform.localPosition.ToString("F2") + " overlaps " + b.IsOverlapping());
			PtMap(); Log("PASS: pets raft");
		}

		/// <summary>Watches every animal in every frame: on floor of the height it began on, always with floor under all of it.</summary>
		static IEnumerator PtWalk(float seconds, float fast, bool sail)
		{
			bool ok = true; List<PetBody> all = PtAll; if (all.Count == 0) { Fail("pets walk: no animals here"); yield break; } var high = all.ToDictionary(b => b, b => b.Brain.At.y); var far = all.ToDictionary(b => b, b => b.Brain.Far); var falls = all.ToDictionary(b => b, b => b.Brain.Falls + b.Brain.Moved); var bad = new Dictionary<PetBody, string>(); var moods = all.ToDictionary(b => b, b => new Dictionary<PetMood, float>()); var cells = all.ToDictionary(b => b, b => new HashSet<string>());
			float end = Time.time + seconds, next = 0f, last = Time.time, drawn = 0f; int frames = 0; float began = Time.realtimeSinceStartup, keep = Time.timeScale; Raft raft = ComponentManager<Raft>.Value; Time.timeScale = fast; Vector3 from = PetBody.Pivot.position;
			try
			{
				while (Time.time < end)
				{
					yield return null; frames++; KeepAlive(RAPI.GetLocalPlayer()); float dt = Time.time - last; last = Time.time; bool look = Time.time > next; if (look) next = Time.time + 0.2f; if (sail && raft != null) raft.AddForce((Vector3.forward + Vector3.right * Mathf.Sin(Time.time * 0.1f)) * 8f, 6f, ForceMode.Acceleration, true);
					foreach (PetBody b in all)
					{
						if (b == null || b.Dead) { if (!bad.ContainsKey(b)) bad[b] = "dead or gone"; continue; } Vector3 a = b.Brain.At; float t; moods[b].TryGetValue(b.Mood, out t); moods[b][b.Mood] = t + dt; if (Mathf.Abs(a.y - high[b]) > 0.13f && !bad.ContainsKey(b)) bad[b] = "off its floor: " + a.ToString("F2") + ", began at " + high[b].ToString("F2");
						drawn = Mathf.Max(drawn, (b.Holder.position - PetBody.Pivot.TransformPoint(a)).magnitude); if (!look) continue; cells[b].Add(Mathf.RoundToInt(a.x / 1.5f) + "," + Mathf.RoundToInt(a.z / 1.5f)); float y; if (!PetFloor.Under(a, 0.3f, 0.3f, out y) && !bad.ContainsKey(b)) bad[b] = "no floor under it at " + a.ToString("F2");
					}
				}
			}
			finally { Time.timeScale = keep; }
			PetBody[] still = all.Where(b => b != null && (b.Mood == PetMood.Sit || b.Mood == PetMood.Sleep)).ToArray(); int lap = 0; for (int i = 0; i < still.Length; i++) for (int j = 0; j < i; j++) if ((still[i].Brain.At - still[j].Brain.At).magnitude < still[i].Kind.Radius + still[j].Kind.Radius) lap++; Check(ref ok, lap == 0, "  none sits in another (" + still.Length + " sit" + (lap > 0 ? ", " + lap + " pairs do" : "") + ")");
			foreach (PetBody b in all) { string why; bool good = !bad.TryGetValue(b, out why) && b.Brain.Falls + b.Brain.Moved == falls[b]; float went = b.Brain.Far - far[b]; if (good && seconds >= 50f && !PetBrain.Night && went < seconds * 0.02f * b.Kind.Walk) { good = false; why = "hardly walks"; } Check(ref ok, good, "  " + b.Kind.Name + " #" + b.Index + ": " + (b.Brain.Far - far[b]).ToString("F0") + " m, " + cells[b].Count + " cells, " + string.Join(", ", moods[b].Select(m => m.Key + " " + (m.Value / seconds * 100f).ToString("F0") + "%").ToArray()) + ", found no way " + b.Brain.NoWay + (why != null ? ", WRONG " + why : "") + (b.Brain.Falls + b.Brain.Moved > falls[b] ? ", fell" : "")); }
			Check(ref ok, drawn < 0.05f, "  each is drawn where it stands (at most " + drawn.ToString("F3") + " m off)"); if (sail) Log("  the raft went " + (PetBody.Pivot.position - from).magnitude.ToString("F0") + " m"); Log("  " + (frames / (Time.realtimeSinceStartup - began)).ToString("F0") + " frames a second"); Log((ok ? "PASS" : "FAIL") + ": pets walk (" + all.Count + ", " + seconds + " s)");
		}

		static PetBody PtPut(PetKind k, int floor, int n, float age = 1f, float fed = 0.6f) { List<Vector3> s = PtSpots(floor, k.Radius, k.Height); return s.Count == 0 ? null : PetWorld.Spawn(k, s[(n * 7 + 3) % s.Count], n * 77f, age, fed); }

		static IEnumerator PetsRoutine(string[] a)
		{
			if (a.Length > 1 && a[0] == "nomod" && a[1] != "look") { PtNoMod(a[1]); yield break; } // (one who joined and never opened a world has no name for the host's)
			bool joined = LoadSceneManager.IsGameSceneLoaded && !Raft_Network.IsHost && RAPI.GetLocalPlayer() != null && string.IsNullOrEmpty(SaveAndLoad.CurrentGameFileName); if (!joined && !CvInTestWorld("pets")) yield break; yield return EnsureAlive(); string part = a.Length > 0 ? a[0] : "list"; Network_Player me = RAPI.GetLocalPlayer(); PetKind k = a.Length > 1 ? PetKinds.Of(a[1]) : null; bool ok = true; float speed = PetWorld.TestSpeed;
			switch (part)
			{
				case "raft": yield return PtRaft(); break;
				case "map": PetFloor.Clear(); PtMap(); Log("PASS: pets map"); break;
				case "list": foreach (PetBody b in PetBody.All) if (b != null) Log("  " + PtSay(b)); foreach (PetThing t in PetThing.Trays) if (t != null && t.Placed) Log("  " + t.Label + " #" + t.Index + ": " + PetWorld.Holds(t.Index)); foreach (PetWorld.Laid g in PetWorld.Gifts) Log("  lies there: " + g.Item + " of " + (g.Kind.Length > 0 ? g.Kind : "a dead one") + " at " + g.At.ToString("F2") + (g.Shown == null ? " NOT SHOWN" : "")); Log("PASS: pets list (" + PtAll.Count + ")"); break;
				case "put":
				{
					int n = a.Length > 2 ? (int)PtF(a[2], 1f) : 1, floor = a.Length > 3 ? (int)PtF(a[3], 0f) : 0; bool every = k == null; for (int i = 0; i < (every ? PetKinds.All.Length : n); i++) { if (every) k = PetKinds.All[i]; PetBody b = PtPut(k, floor, i + PtAll.Count); Check(ref ok, b != null, "  a " + k.Label + (b != null ? " #" + b.Index : " (none)")); yield return null; }
					float since = Time.realtimeSinceStartup; while (PtAll.Any(b => b.Skin == null) && Time.realtimeSinceStartup - since < 30f) yield return null; Log("  all have their model after " + (Time.realtimeSinceStartup - since).ToString("F1") + " s"); yield return new WaitForSeconds(1.5f); foreach (PetBody b in PtAll) Check(ref ok, b.OnRaft && b.Brain.Running && b.Skin != null, "  " + PtSay(b)); Log((ok ? "PASS" : "FAIL") + ": pets put"); break;
				}
				case "walk": yield return PtWalk(a.Length > 1 ? PtF(a[1], 60f) : 60f, a.Length > 2 ? PtF(a[2], 1f) : 1f, a.Contains("sail")); break;
				case "clear": foreach (PetBody b in PtAll) PtKill(me, b); yield return new WaitForSeconds(4f); foreach (PetWorld.Laid g in PetWorld.Gifts.ToList()) PetWorld.Pick(g); Check(ref ok, PtAll.Count == 0, "none left on the raft (" + PtAll.Count + ")"); Log((ok ? "PASS" : "FAIL") + ": pets clear"); break;
				case "eat": yield return PtEat(me); break;
				case "hungry": yield return PtHungry(k ?? PetKinds.Of("Dog")); break;
				case "young": yield return PtYoung(k ?? PetKinds.Of("Rabbit")); break;
				case "kill": yield return PtKills(me); break;
				case "floor": yield return PtFloorGone(); break;
				case "basket": yield return PtBasket(k); break;
				case "gifts": yield return PtGifts(k); break;
				case "near": if (k != null && k.Name == "Tortoise") yield return PtHeal(me); else yield return PtNear(me); break;
				case "pics": yield return PtPics(k, a.Contains("sheet") ? null : a.Skip(1).FirstOrDefault(x => x.StartsWith("mood", StringComparison.Ordinal))); break;
				case "view": PtShot("view", PetBody.Pivot.TransformPoint(new Vector3(PtF(a[1], 0f), PtF(a[2], 3f), PtF(a[3], -6f))), PetBody.Pivot.TransformPoint(new Vector3(PtF(a[4], 2f), PtF(a[5], 0f), PtF(a[6], 2f))), 50f); Log("PASS: pets view"); break;
				case "sounds": PtSounds(); break;
				case "catch": yield return PtCatch(me, k); break;
				case "night": yield return PtNight(); break;
				case "state": PtState(); break;
				case "guest": yield return PtGuest(me); break;
				case "skills": yield return PtSkills(); break;
				case "nomod": PtNoMod(a.Length > 1 ? a[1] : "look"); break;
				case "stand": yield return PtStand(); break;
				case "beds": if (a.Contains("loaded")) yield return PtBedsLoaded(); else yield return PtBedsRoutine(!a.Contains("nopics")); break;
				case "hour": GapBehaviours.TestHour = a.Length > 1 && a[1] != "off" ? PtF(a[1], 23.5f) : (float?)null; Log("PASS: pets hour"); break; // (two players: the host makes it night for them)
				case "bedlook": yield return PtBedLook(); break;
				case "sea": yield return PtSea(k); break;
				case "hurt": { PetBody b = PtAll.FirstOrDefault(x => k == null || x.Kind == k); if (b != null) ComponentManager<Network_Host>.Value.DamageEntity(b.Ai.networkEntity, b.transform, 5f, b.Middle, Vector3.up, EntityType.Player, null); yield return new WaitForSeconds(1f); Check(ref ok, b != null && b.Points < PetKinds.Health - 5f, "  hit once: " + (b != null ? PtSay(b) : "none")); Log((ok ? "PASS" : "FAIL") + ": pets hurt"); break; }
				case "grow": foreach (Cropplot c in PlantManager.allCropplots) foreach (PlantationSlot s in c.GetSlots()) if (s != null && s.plant != null) { s.plant.SetGrowTimer(s.plant.growTimeSec + 1f); s.plant.Complete(); PetLog("PLANT " + s.plant.item.UniqueName + " grown " + s.plant.FullyGrown() + ", takes " + (s.plant.growTimeSec / 60f).ToString("F1") + " min"); } Log("PASS: pets grow"); break;
				case "names": yield return PtNamesPart(me, a); break;
				case "down": yield return PtGuarded(PtDown(me), "pets down"); break;
				case "stand": yield return PtGuarded(PtStand(me), "pets stand"); break;
				case "laid": yield return PtGuarded(a.Length > 1 && a[1] == "here" ? PtLaidHere() : PtLaid(), "pets laid"); break;
				case "room": yield return PtGuarded(PtRoom(a.Length > 1 && a[1] == "look"), "pets room"); break;
				case "ways": yield return PtGuarded(PtWays(), "pets ways"); break;
				case "many": yield return PtMany(a.Length > 1 ? (int)PtF(a[1], 30f) : 30); break;
				default: Fail("pets: no part " + part); break;
			}
			PetWorld.TestSpeed = speed;
		}

		static void PtKill(Network_Player me, PetBody b) { ComponentManager<Network_Host>.Value.DamageEntity(b.Ai.networkEntity, b.transform, 9999f, b.Middle, Vector3.up, EntityType.Player, null); }

		static IEnumerator PtEat(Network_Player me)
		{
			bool ok = true; List<PetBody> all = PtAll; PetThing[] trays = PetThing.Trays.Where(t => t != null && t.Placed).ToArray(); Check(ref ok, trays.Length >= 2, "trays on the raft: " + trays.Length);
			foreach (PetThing t in trays)
			{
				string item = t.Meat ? "Raw_Herring" : "Raw_Beet"; me.Inventory.AddItem(item, 12); GrHold(me, item); yield return new WaitForSeconds(0.3f); int before = me.Inventory.GetItemCount(item), had = PetWorld.Holds(t.Index), put = 0; while (put < 14 && t.UseForTest()) { put++; yield return null; }
				Check(ref ok, PetWorld.Holds(t.Index) == PetKinds.TrayHolds && before - me.Inventory.GetItemCount(item) == PetKinds.TrayHolds - had, "  " + t.Label + ": " + had + " -> " + PetWorld.Holds(t.Index) + ", " + (before - me.Inventory.GetItemCount(item)) + " " + item + " gone from the hand"); string no = t.Meat ? "Raw_Beet" : "Raw_Herring"; Check(ref ok, !PetWorld.Fits(ItemManager.GetItemByName(no), t.Meat) && !PetWorld.Fits(ItemManager.GetItemByName("Plank"), t.Meat), "  no " + no + " and no plank in it"); me.Inventory.RemoveItem(item, me.Inventory.GetItemCount(item));
			}
			int full = trays.Sum(t => PetWorld.Holds(t.Index)); foreach (PetBody b in all) PetWorld.LifeOf(b).Fed = 0.1f; float end = Time.time + 240f; var left = new HashSet<PetBody>(all); var inside = new HashSet<PetBody>(); while (left.Count > 0 && Time.time < end) { yield return new WaitForSeconds(0.25f); foreach (PetBody b in left) if (b != null && b.Mood == PetMood.Eat && b.Brain.AtRest) { string thing; float deep = PetRoom.Deep(b, out thing); if (deep > PtDeep) { inside.Add(b); Log("  WRONG: " + PtSay(b) + " eats " + (deep * 100f).ToString("F1") + " cm in " + thing); } } foreach (PetBody b in left.ToList()) if (PetWorld.LifeOf(b).Fed > 0.9f) { left.Remove(b); Log("  " + b.Kind.Name + " #" + b.Index + " ate after " + (Time.time - end + 240f).ToString("F0") + " s"); } }
			foreach (PetBody b in left) Log("  NOT EATEN: " + PtSay(b)); Check(ref ok, left.Count == 0, (all.Count - left.Count) + " animals ate, " + left.Count + " didn't"); Check(ref ok, inside.Count == 0, "  " + inside.Count + " of them stood in something meanwhile"); int ate = all.Count(b => (b.Kind.Eats & PetDiet.Grass) == 0 && !left.Contains(b)); Check(ref ok, full - trays.Sum(t => PetWorld.Holds(t.Index)) == ate, "  the trays have " + (full - trays.Sum(t => PetWorld.Holds(t.Index))) + " portions less for " + ate); Log((ok ? "PASS" : "FAIL") + ": pets eat");
		}

		static IEnumerator PtHungry(PetKind k)
		{
			// on the deck with nothing to eat: hungry after its time, warned, dead a day later
			foreach (PetBody o in PtAll) PetWorld.Kill(o); yield return new WaitForSeconds(4f);
			bool ok = true; PetBody b = PtPut(k, 0, 5, 1f, 0.05f); if (b == null) { Fail("pets hungry: none made"); yield break; } if (k.Name != "Cat") b.Ai.nameTag.SetTextNetworked(k.Label + "y"); PetWorld.AllSaid.Clear(); var hold = PetThing.Trays.Where(t => t != null && t.Placed).ToDictionary(t => t.Index, t => PetWorld.Holds(t.Index)); PetWorld.Said = ""; PetWorld.EmptyForTest = true; PetWorld.TestSpeed = 60f; float t0 = Time.time, hungry = -1f, warned = -1f, dead = -1f; bool shot = false; string first = null, second = null;
			while (Time.time - t0 < 90f && dead < 0f)
			{
				yield return null; if (b == null || b.Dead) { dead = Time.time - t0; break; } if (b.Hungry && hungry < 0f) hungry = Time.time - t0; if (hungry > 0f && !shot && Time.time - t0 > hungry + 3f) { shot = true; yield return new WaitForEndOfFrame(); if (b != null) PtLook("hungry_" + b.Kind.Name, b); } if (first == null) first = PetWorld.AllSaid.FirstOrDefault(s => s.Contains("is hungry")); if (second == null) { second = PetWorld.AllSaid.FirstOrDefault(s => s.Contains("will soon die")); if (second != null) warned = Time.time - t0; }
			}
			PetWorld.EmptyForTest = false; PetWorld.TestSpeed = 1f; yield return new WaitForSeconds(0.5f); Check(ref ok, hungry > 0f && first != null, "  hungry after " + hungry.ToString("F1") + " s: \"" + first + "\""); Check(ref ok, warned > hungry && second != null, "  warned after " + warned.ToString("F1") + " s: \"" + second + "\""); Check(ref ok, dead > warned && PetWorld.AllSaid.Count == 3 && PetWorld.Said.Contains("died of hunger"), "  dead after " + dead.ToString("F1") + " s: \"" + PetWorld.Said + "\""); Log((ok ? "PASS" : "FAIL") + ": pets hungry");
		}

		static IEnumerator PtYoung(PetKind k)
		{
			foreach (PetBody o in PtAll) PetWorld.Kill(o); yield return new WaitForSeconds(4f);
			bool ok = true; for (int i = 0; i < 2; i++) { PtPut(k, 0, i * 3); yield return null; } for (int i = 0; i < 8; i++) { PtBed(k.Bed, -1.5f + (i % 4) * 1.5f, i < 4 ? 0f : -1.5f, 0f); yield return null; } PetWorld.StayFedForTest = true; PetWorld.TestSpeed = 60f; float t0 = Time.time; int n = 0; var when = new List<string>(); float small = 1f; PetBody young = null; float grown = -1f, born = -1f;
			while (Time.time - t0 < 420f / 2f) { yield return null; int c = PetWorld.Count(k); if (c > n) { n = c; when.Add(c + " at " + (Time.time - t0).ToString("F0") + " s"); if (c == 3) { young = PetBody.All.Where(b => b != null && b.Kind == k).OrderBy(b => b.Age).First(); small = young.Scale; born = Time.time; } } if (young != null && grown < 0f && young.Age >= 1f) grown = Time.time - born; if (n >= PetKinds.MostOfAKind && Time.time - t0 > 100f) break; }
			yield return new WaitForSeconds(20f); int at = PetWorld.Count(k); PetWorld.TestSpeed = 1f; PetWorld.StayFedForTest = false; Log("  " + string.Join(", ", when.ToArray())); Check(ref ok, small < 0.6f && grown > 0f, "  the first young was " + small.ToString("F2") + " of its size, grown after " + grown.ToString("F0") + " s"); Check(ref ok, at == PetKinds.MostOfAKind, "  " + at + " of them, no more than " + PetKinds.MostOfAKind); Log((ok ? "PASS" : "FAIL") + ": pets young");
		}

		/// <summary>Each kind is hit as with a spear till it is dead; what it leaves lies there and can be taken.</summary>
		static IEnumerator PtKills(Network_Player me)
		{
			bool ok = true; foreach (PetKind k in PetKinds.All)
			{
				if (!k.Made) continue; foreach (PetWorld.Laid g in PetWorld.Gifts.ToList()) PetWorld.Pick(g); PetBody b = PtPut(k, 0, 4); if (b == null) { ok = false; continue; } yield return new WaitForSeconds(2.2f); int hits = 0; uint index = b.Index; while (b != null && !b.Dead && hits < 8) { hits++; ComponentManager<Network_Host>.Value.DamageEntity(b.Ai.networkEntity, b.transform, 10f, b.Middle, Vector3.up, EntityType.Player, null); yield return new WaitForSeconds(0.4f); }
				yield return new WaitForSeconds(0.3f); string lies = string.Join(", ", PetWorld.Gifts.Where(g => g.Kind.Length == 0).GroupBy(g => g.Item).Select(g => g.Count() + " " + g.Key).OrderBy(s => s).ToArray()), want = string.Join(", ", k.Leaves.Select(x => x.Value + " " + x.Key).OrderBy(s => s).ToArray()); Check(ref ok, hits == PetKinds.Hits && lies == want, "  " + k.Label + ": dead after " + hits + " hits, leaves " + lies + (lies == want ? "" : " (wanted " + want + ")"));
				yield return new WaitForSeconds(3.5f); Check(ref ok, b == null && !PetWorld.Lives.Any(l => l.Index == index), "  its body is gone" + (b != null ? " (STILL THERE, " + (b.Machine != null && b.Machine.currentState != null ? b.Machine.currentState.GetType().Name : "no state") + ", on the raft " + b.OnRaft + ")" : "")); var had = k.Leaves.ToDictionary(x => x.Key, x => me.Inventory.GetItemCount(x.Key)); // (another animal may have laid down one of the same meanwhile: a parrot's feather)
				var there = k.Leaves.ToDictionary(x => x.Key, x => PetWorld.Gifts.Count(g => g.Item == x.Key)); foreach (PetWorld.Laid g in PetWorld.Gifts.ToList()) PetWorld.Pick(g); string got = string.Join(", ", k.Leaves.Select(x => (me.Inventory.GetItemCount(x.Key) - had[x.Key]) + " of " + there[x.Key] + " " + x.Key).ToArray());
				Check(ref ok, k.Leaves.All(x => there[x.Key] >= x.Value && me.Inventory.GetItemCount(x.Key) == had[x.Key] + there[x.Key]), "  all of it taken (" + got + ")");
			}
			// (what the last one leaves stays: for CISave, CILoadWorld, CIPets laid here)
			PetBody left = PtPut(PetKinds.Of("Rabbit"), 0, 4); yield return new WaitForSeconds(2.2f); if (left != null) PetWorld.Kill(left); yield return new WaitForSeconds(4f); Check(ref ok, PetWorld.Gifts.Count > 0, "  " + PetWorld.Gifts.Count + " things left lying for CIPets laid here"); ok &= PtLies("what the last one left");
			Log((ok ? "PASS" : "FAIL") + ": pets kill");
		}

		/// <summary>The floor under one is taken away: from the one above it falls to the deck; on the deck it is put on the nearest floor.</summary>
		static IEnumerator PtFloorGone()
		{
			bool ok = true; foreach (int floor in new[] { 1, 0 })
			{
				PetBody b = PtPut(PetKinds.Of("Cat"), floor, 2); if (b == null) { Fail("pets floor: none made on " + floor); yield break; } yield return new WaitForSeconds(1f); Vector3 at = b.Brain.At; Block under = BlockCreator.GetPlacedBlocks().Where(x => x != null && x.buildableItem != null && x.buildableItem.UniqueName == (floor == 1 ? "Block_Floor_Wood" : "Block_Foundation")).OrderBy(x => (PetBody.Pivot.InverseTransformPoint(x.transform.position) - at).sqrMagnitude).First();
				Vector3 was = under.transform.localPosition; BlockCreator.RemoveBlockNetwork(under, null, false); float low = at.y, t = Time.time + 3f; while (Time.time < t) { yield return null; low = Mathf.Min(low, b.Brain.At.y); } Vector3 now = b.Brain.At; float y; Check(ref ok, PetFloor.Stands(now, b.Kind.Radius, b.Kind.Height) && PetFloor.Under(now, 0.1f, 0.1f, out y), "  floor " + floor + " gone under it at " + at.ToString("F2") + ": now at " + now.ToString("F2") + ", lowest " + low.ToString("F2") + ", falls " + b.Brain.Falls + ", put " + b.Brain.Moved);
				Check(ref ok, floor == 1 ? now.y < at.y - 1.5f : Mathf.Abs(now.y - at.y) < 0.1f && low > at.y - 0.1f, "  " + (floor == 1 ? "on the deck below" : "on the nearest floor, never in the sea")); GfBlock(floor == 1 ? "Block_Floor_Wood" : "Block_Foundation", was, 0f); yield return null; PetFloor.Clear();
			}
			Log((ok ? "PASS" : "FAIL") + ": pets floor");
		}

		static IEnumerator PtBasket(PetKind k)
		{
			bool ok = true; foreach (PetKind x in k != null ? new List<PetKind> { k } : PetKinds.All.Where(q => q.Made).ToList())
			{
				var before = new HashSet<PetBody>(PetBody.All); List<Vector3> s = PtSpots(0, 0.3f, 0.4f); Block b = GfBlock("DI_Basket" + x.Name, PetBody.Pivot.InverseTransformPoint(PetBody.Pivot.TransformPoint(s[s.Count / 2])), 90f); Check(ref ok, b != null, "  the basket of a " + x.Label + " is placed"); if (b == null) continue; yield return new WaitForSeconds(2.5f);
				PetBody p = PetBody.All.FirstOrDefault(q => q != null && !before.Contains(q)); Check(ref ok, p != null && p.Kind == x && p.Tame && p.OnRaft && b == null, "  " + (p != null ? PtSay(p) + (p.Tame ? ", tame" : ", NOT tame") : "nothing climbed out") + (b == null ? ", the basket is gone" : ", the basket is STILL there"));
			}
			Log((ok ? "PASS" : "FAIL") + ": pets basket");
		}

		static IEnumerator PtGifts(PetKind only)
		{
			bool ok = true; foreach (PetWorld.Laid g in PetWorld.Gifts.ToList()) PetWorld.Pick(g); List<PetKind> kinds = PetKinds.All.Where(q => q.Made && q.Gives.Length > 0 && (only == null || q == only)).ToList(); foreach (PetKind k in kinds) if (PetWorld.Count(k) == 0) { PtPut(k, 0, 6); yield return null; }
			PetWorld.StayFedForTest = true; float? hour = GapBehaviours.TestHour; GapBehaviours.TestHour = 12f; PetWorld.TestSpeed = 60f; float most = kinds.Max(q => q.GivesDays) * 1.15f; for (float t = 0f; t < (most * PetKinds.MostGifts + 1.5f) * 20f && kinds.Any(q => PetWorld.Gifts.Count(g => g.Kind == q.Name) < PetKinds.MostGifts); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(most * 22f); GapBehaviours.TestHour = hour; PetWorld.TestSpeed = 1f; PetWorld.StayFedForTest = false; foreach (PetKind k in kinds) { int n = PetWorld.Gifts.Count(g => g.Kind == k.Name); Check(ref ok, n == PetKinds.MostGifts, "  " + k.Label + ": " + n + " lie there (" + string.Join(", ", PetWorld.Gifts.Where(g => g.Kind == k.Name).Select(g => g.Item).ToArray()) + ")"); }
			Check(ref ok, PetWorld.Gifts.All(g => g.Shown != null && g.Shown.GetComponentInChildren<MeshRenderer>() != null), "  all of them can be seen"); ok &= PtLies("what they gave"); Log((ok ? "PASS" : "FAIL") + ": pets gifts");
		}

		/// <summary>Beside a dog hunger and thirst rise, to half and no further.</summary>
		static IEnumerator PtNear(Network_Player me)
		{
			bool ok = true; PetBody b = PtAll.FirstOrDefault(x => x.Kind.Name == "Dog") ?? PtPut(PetKinds.Of("Dog"), 0, 3); yield return new WaitForSeconds(1f); Stat h = me.Stats.stat_hunger.Normal, t = me.Stats.stat_thirst.Normal; float h0 = h.Value, t0 = t.Value; h.Value = h.Max * 0.3f; t.Value = t.Max * 0.3f; float end = Time.time + 20f; me.transform.position = b.Middle + Vector3.up * 0.5f; Vector3 way = me.transform.position; while (Time.time < end) { yield return null; if (b == null) break; me.transform.position = b.Middle + Vector3.up; }
			Check(ref ok, h.Value > h.Max * 0.32f && t.Value > t.Max * 0.32f, "  20 s beside a dog: hunger 30 -> " + (h.Value / h.Max * 100f).ToString("F1") + " %, thirst 30 -> " + (t.Value / t.Max * 100f).ToString("F1") + " %"); h.Value = h.Max * 0.51f; yield return new WaitForSeconds(3f); Check(ref ok, h.Value <= h.Max * 0.511f, "  not over half: " + (h.Value / h.Max * 100f).ToString("F1") + " %"); h.Value = h0; t.Value = t0; Log((ok ? "PASS" : "FAIL") + ": pets near");
		}

		/// <summary>A picture from anywhere, also while the game is minimised.</summary>
		static void PtShot(string file, Vector3 from, Vector3 at, float wide)
		{
			Camera cam = Camera.main; if (cam == null) return; var go = new GameObject("CI pet camera"); Camera c = go.AddComponent<Camera>(); c.CopyFrom(cam); c.enabled = false; go.transform.position = from; go.transform.rotation = Quaternion.LookRotation(at - from, Vector3.up); c.fieldOfView = wide; c.nearClipPlane = 0.03f; RenderTexture to = RenderTexture.GetTemporary(1280, 800, 24), was = RenderTexture.active; var t = new Texture2D(1280, 800, TextureFormat.RGB24, false);
			try { foreach (PetBody b in PetBody.All) if (b != null) { b.SignTo(from); b.TagTo(from); } c.targetTexture = to; c.aspect = 1.6f; c.Render(); RenderTexture.active = to; t.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); t.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(RecipeFolder, "play_pet_" + file + ".jpg"), t.EncodeToJPG(90)); Log("PICTURE pet_" + file); }
			finally { c.targetTexture = null; RenderTexture.active = was; RenderTexture.ReleaseTemporary(to); UnityEngine.Object.Destroy(t); UnityEngine.Object.Destroy(go); }
		}

		/// <summary>Each animal on the raft from its front side, as it is now, and at noon.</summary>
		static IEnumerator PtPics(PetKind k, string mood)
		{
			float? hour = GapBehaviours.TestHour; int n = 0; foreach (PetBody b in PtAll.Where(b => k == null || b.Kind == k))
			{
				yield return new WaitForEndOfFrame(); if (b == null || b.Holder == null) continue; float big = Mathf.Max(b.Kind.Length, b.Kind.Height) * b.Scale; Vector3 way = b.Holder.rotation * new Vector3(0.75f, 0f, 1f).normalized; Vector3 at = b.Holder.position + Vector3.up * b.Kind.Height * 0.5f * b.Scale; PtShot(b.Kind.Name + "_" + b.Index + "_" + b.Mood + (b.Hungry ? "_hungry" : ""), at + way * (big * 1.5f + 0.35f) + Vector3.up * (big * 0.55f), at + Vector3.up * (b.Hungry ? 0.2f : 0f), 45f); n++;
			}
			GapBehaviours.TestHour = hour; Log("PASS: pets pics (" + n + ")");
		}

		static IEnumerator PtMany(int n)
		{
			foreach (PetBody o in PtAll) PetWorld.Kill(o); yield return new WaitForSeconds(6f); int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(10f); float before = (Time.realtimeSinceStartup - t0) / (Time.frameCount - f0) * 1000f; int have = PtAll.Count; List<PetKind> made = PetKinds.All.Where(k => k.Made).ToList(); for (int i = have; i < n; i++) { PtPut(made[i % made.Count], i % 5 == 4 ? 1 : 0, i); yield return null; }
			yield return new WaitForSeconds(4f); f0 = Time.frameCount; t0 = Time.realtimeSinceStartup; int looks = PetFloor.Looks; yield return new WaitForSecondsRealtime(20f); int frames = Time.frameCount - f0; float after = (Time.realtimeSinceStartup - t0) / frames * 1000f; Log("  " + have + " animals: " + before.ToString("F2") + " ms a frame; " + PtAll.Count + ": " + after.ToString("F2") + " ms, " + ((PetFloor.Looks - looks) / (float)frames).ToString("F1") + " looks at the floor a frame"); Log((after - before < 6f ? "PASS" : "FAIL") + ": pets many");
		}
	}
}
