using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>The two ghosts, tested where they live: in a house of boxes with small rooms (recipe ghost_house).</summary>
	public static partial class DevTests
	{
		const string HauntHouse = "Ghost House";

		[ConsoleCommand(name: "CIHaunt", docs: "Dev, world (host, 'CI ...'; needs the island 'Ghost House' from CIRecipe ghost_house): the two ghosts indoors, in rooms of 4 x 4 m built of boxes. CIHaunt look (how they are drawn, pictures) | hits (each attack at a player who stands still) | dodge (five times each at one who gets out of the way) | rooms (left to itself in its room and upstairs) | walls (nothing goes through a wall, either way) | zone | fight (one beaten, what is left of it) | boss (her second half, the two she calls, what she leaves) | cloak (from how far one is noticed with and without it, how it wears; pictures of it worn) | mark, then save and load, check (one ghost beaten stays beaten, the rest are back on their storey). Several at once: CIHaunt hits dodge. nopics: no pictures; slow: at 6 frames a second")]
		public static void HauntCommand(string[] args) { StartTest(OnNormal(HauntOn(args ?? new string[0]))); }

		static Transform HauntRoot { get { return monsterEntry.Root.transform; } }
		/// <summary>A place in the house's own metres (the recipe's x, y over its floor, z).</summary>
		static Vector3 HauntAt(float x, float y, float z) { return hauntZero.TransformPoint(new Vector3(x, 0f, z)) + Vector3.up * y; }
		static Transform hauntZero;
		static MonsterBody HauntAlias(string kind, float x, float y, float z)
		{
			Vector3 at = HauntAt(x, y, z); return MonsterBody.All.Where(b => b != null && !b.Dead && b.Kind.Name == kind && b.Brain != null).OrderBy(b => (b.Brain.Home - at).magnitude).FirstOrDefault(b => (b.Brain.Home - at).magnitude < 2.5f);
		}
		static void HauntStand(Network_Player me, Vector3 feet, Vector3 look) { PlayerMove.To(me, feet + Vector3.up * (me.transform.position.y - me.FeetPosition.y + 0.08f), ControllerType.Ground); KeepAlive(me); LookAt(me, look); }
		static void HauntPut(MonsterBody b, Vector3 at, Vector3 look) { b.transform.position = at; b.Brain.Point(look - at); }
		static IEnumerator HauntPicture(string name, Vector3 from, Vector3 look, float light = 0f) { MonsterClock(0.01f); yield return PlayPicture("mon_haunt_" + name, from, look, light); MonsterClock(1f); }

		static IEnumerator HauntOn(string[] args)
		{
			// (before the first monster is loaded: at CIGfx low the pictures' textures went up at an eighth of their size and stayed so, at a picture's better quality too)
			if (args.Contains("sharp")) { QualitySettings.masterTextureLimit = 0; Log("PASS: haunt sharp: texture limit " + QualitySettings.masterTextureLimit); yield break; }
			if (!CvInTestWorld("haunt")) yield break;
			if (!Raft_Network.IsHost) { Fail("haunt: run as the host"); yield break; }
			bool pics = !args.Contains("nopics"), there = false; monsterDeep = false; monsterWrong.Clear(); MonsterClock(1f); yield return EnsureAlive();
			yield return MonsterMeadow(HauntHouse, x => there = x); if (!there) yield break;
			Network_Player me = RAPI.GetLocalPlayer(); CreatureSpawnPoint lady = monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).First(p => p.Kind != null && p.Kind.Monster != null && p.Kind.Monster.Name == "Banshee");
			// (the lady's spot is at 16, -1 with its face to the west: from there every other place is known)
			if (hauntZero != null) UnityEngine.Object.Destroy(hauntZero.gameObject); hauntZero = new GameObject("CIHauntZero").transform; hauntZero.SetParent(HauntRoot, false); hauntZero.rotation = lady.transform.rotation * Quaternion.Euler(0f, 90f, 0f); hauntZero.position = lady.transform.position; hauntZero.position = hauntZero.TransformPoint(new Vector3(-16f, 0f, 1f)) - Vector3.up * 0.02f;
			for (float w = 0f; w < 40f && MonsterBody.All.Count(b => b != null && b.Kind.Ghostly && !b.Dead && b.Brain != null && b.Brain.Home != Vector3.zero) < (args.Contains("check") ? 3 : 4); w += 0.5f) yield return new WaitForSeconds(0.5f);
			Log("  textures: limit " + QualitySettings.masterTextureLimit + ", pixel lights " + QualitySettings.pixelLightCount); Log("HAUNT: " + string.Join(", ", MonsterBody.All.Where(b => b != null && b.Kind.Ghostly).Select(b => b.Kind.Name + " " + hauntZero.InverseTransformPoint(b.transform.position).ToString("F1")).ToArray()));
			AzureSkyHour(args.Contains("day") ? 12f : 22f);
			MonsterSlow(args.Contains("slow"));
			foreach (string part in args.Where(a => a != "nopics" && a != "day" && a != "slow"))
			{
				int before = monsterWrong.Count; HauntHold(null); yield return EnsureAlive(); Log("HAUNT " + part);
				switch (part)
				{
					case "look": yield return HauntLook(me); break;
					case "hits": yield return HauntTrials(me, false, pics); break;
					case "dodge": yield return HauntTrials(me, true, false); break;
					case "rooms": yield return HauntRooms(me); break;
					case "walls": yield return HauntWalls(me); break;
					case "zone": yield return HauntZone(me); break;
					case "fight": yield return HauntFight(me, pics); break;
					case "boss": yield return HauntBoss(me, pics); break;
					case "cloak": yield return HauntCloak(me, pics); break;
					case "mark": yield return HauntMark(me); break;
					case "check": yield return HauntCheck(me); break;
					case "film": yield return HauntFilm(me); break;
					case "hard": yield return HauntHard(me); break;
					case "tint": yield return HauntTint(me); break;
					default: MonsterCheck(false, "no such part: " + part); break;
				}
				Log("HAUNT " + part + (monsterWrong.Count == before ? ": good" : ": " + (monsterWrong.Count - before) + " thing(s) wrong"));
			}
			foreach (MonsterBody b in MonsterBody.All) if (b != null && b.Brain != null) b.Brain.OnlyAct = -1;
			MonsterSlow(false); if (monsterWrong.Count == 0) Log("PASS: haunt " + string.Join(" ", args)); else Fail("haunt: " + string.Join("; ", monsterWrong.ToArray()));
		}

		/// <summary>All keep still but this one.</summary>
		static void HauntHold(MonsterBody but) { foreach (MonsterBody b in MonsterBody.All) if (b != null && b.Brain != null) b.Brain.OnlyAct = b == but ? -1 : 99; }
		static IEnumerator HauntModel(MonsterBody b) { for (float w = 0f; w < 25f && b != null && b.Skin == null; w += 0.1f) yield return new WaitForSeconds(0.1f); }

		static IEnumerator HauntLook(Network_Player me)
		{
			MonsterBody g = HauntAlias("Ghost", -4.4f, 0f, -0.8f), lady = HauntAlias("Banshee", 16f, 0f, -1f); if (g == null || lady == null) { MonsterCheck(false, "ghosts not there"); yield break; }
			HauntStand(me, HauntAt(-1.9f, 0f, -3.2f), g.Middle); yield return HauntModel(g); yield return HauntModel(lady); yield return new WaitForSeconds(1.5f);
			Log("  tried: " + GhostSkin.Report); MonsterCheck(GhostSkin.Taken.Length > 0 && GhostSkin.Taken != "none" && !GhostSkin.Adds, "drawn with: " + GhostSkin.Taken);
			Material[] m = g.Skin.sharedMaterials; Log("  materials: " + string.Join(", ", m.Select(x => x.shader.name + " [" + string.Join(" ", x.shaderKeywords) + "] " + x.renderQueue).ToArray()) + "; camera " + (Camera.main != null ? Camera.main.actualRenderingPath.ToString() : "?") + ", colours " + QualitySettings.activeColorSpace);
			foreach (MonsterBody other in MonsterBody.All) if (other != null && other != g && !other.Dead && other.Brain != null && other.Kind == g.Kind && (other.transform.position - g.transform.position).magnitude < 7f && Mathf.Abs(other.transform.position.y - g.transform.position.y) < 1f) HauntPut(other, HauntAt(4.4f, 0f, 3.2f), HauntAt(0f, 0f, 3.2f));
			HauntStand(me, HauntAt(-1.7f, 0f, -0.9f), HauntAt(-4.1f, 1.2f, -1.2f)); HauntPut(g, HauntAt(-4.1f, 0f, -1.2f), me.FeetPosition); yield return new WaitForSeconds(0.8f); Vector3 eye = HauntAt(-1.4f, 1.65f, -0.35f);
			yield return HauntPicture("ghost_faint", eye, g.Middle); yield return HauntPicture("ghost_faint_lamp", eye, g.Middle, 9f);
			foreach (MonsterAttack a in g.Kind.Attacks)
			{
				yield return EnsureAlive(); HauntStand(me, HauntAt(-1.7f, 0f, -0.9f), g.Middle); HauntPut(g, HauntAt(-4.1f, 0f, -1.2f), me.FeetPosition); yield return new WaitForSeconds(0.3f); g.Brain.Force(a.Act); float hit = g.Moves.Acts[a.Act].Hits[0];
				while (g.Act == a.Act && g.ActTime < hit * 0.75f) { KeepAlive(me); yield return null; } yield return HauntPicture("ghost_act" + a.Act + "_up", eye, g.Middle);
				if (a.Act == 0) { Vector3 near = g.Middle + (eye - g.Middle).normalized * 1.5f + Vector3.up * 0.35f; yield return HauntPicture("ghost_close", near, g.Joint("head")); yield return HauntPicture("ghost_close_lamp", near, g.Joint("head"), 5f); }
				while (g.Act == a.Act && g.ActTime < hit + 0.07f) { KeepAlive(me); yield return null; } yield return HauntPicture("ghost_act" + a.Act + "_hit", eye, g.Middle); while (g != null && g.Act == a.Act) { KeepAlive(me); yield return null; }
			}
			// the lady, from the player's side of the hall
			HauntStand(me, HauntAt(10.5f, 0f, 0f), lady.Middle); HauntPut(lady, HauntAt(16.5f, 0f, 0f), me.FeetPosition); yield return new WaitForSeconds(1.2f); eye = HauntAt(12.2f, 1.7f, 1.2f);
			yield return HauntPicture("lady_idle", eye, lady.Middle); yield return HauntPicture("lady_idle_lamp", eye, lady.Middle, 12f); yield return HauntPicture("lady_close", lady.Joint("head") + lady.Holder.forward * 1.5f + lady.Holder.right * 0.5f + Vector3.up * 0.1f, lady.Joint("head")); yield return HauntPicture("lady_back", HauntAt(19.4f, 1.8f, 0.9f), lady.Middle, 9f);
			foreach (MonsterAttack a in lady.Kind.Attacks)
			{
				yield return EnsureAlive(); HauntStand(me, HauntAt(10.5f, 0f, 0f), lady.Middle); HauntPut(lady, HauntAt(16.5f, 0f, 0f), me.FeetPosition); yield return new WaitForSeconds(0.4f); lady.Brain.Force(a.Act); float[] hits = lady.Moves.Acts[a.Act].Hits;
				while (lady.Act == a.Act && lady.ActTime < hits[0] * 0.85f) { KeepAlive(me); yield return null; } yield return HauntPicture("lady_act" + a.Act + "_up", eye, lady.Middle);
				while (lady.Act == a.Act && lady.ActTime < hits[0] + 0.30f) { KeepAlive(me); yield return null; } yield return HauntPicture("lady_act" + a.Act + "_hit", eye, a.Act == 0 ? HauntAt(15f, 0.5f, 0f) : lady.Middle);
				if (a.Act == 1) yield return HauntPicture("lady_act1_eyes", me.FeetPosition + Vector3.up * 1.6f, lady.Middle); while (lady != null && lady.Act == a.Act) { KeepAlive(me); yield return null; }
			}
		}

		/// <summary>Each attack of both, one after another, with room round them: does it hit somebody who stands there, and can one get out of its way?</summary>
		static IEnumerator HauntTrials(Network_Player me, bool dodge, bool pics)
		{
			foreach (string who in new[] { "Ghost", "Banshee" })
			{
				bool lady = who == "Banshee"; Vector3 place = lady ? HauntAt(18.2f, 0f, 0.4f) : HauntAt(-14f, 0f, 0f), front = lady ? HauntAt(9f, 0f, 0.4f) : HauntAt(-24f, 0f, 0f); MonsterBody b = lady ? HauntAlias(who, 16f, 0f, -1f) : HauntAlias(who, -14f, -3.1f, 0f);
				if (b == null) { MonsterCheck(false, who + ": not there"); continue; } { Vector3 first = Vector3.Lerp(place, front, 0.5f); first.y = MonsterGroundY(first); HauntStand(me, first, b.Middle); } yield return HauntModel(b);
				foreach (MonsterAttack a in b.Kind.Attacks)
				{
					int hits = 0, tries = 0, want = dodge ? 5 : 1; float damage = 0f, expect = MonsterFx.DamageOf(b, a);
					for (int all = 0; tries < want && all < want + 5; all++)
					{
						yield return EnsureAlive(); for (float w = 0f; w < 8f && b.Brain.Now == MonsterBrain.Doing.Attacks; w += Time.deltaTime) { KeepAlive(me); yield return null; }
						HauntHold(null); Vector3 at = place; if (!lady) at.y = b.OnGround(place).y; HauntPut(b, at, front); yield return null; bool hit = false;
						if (dodge && a.Reach == MonsterReach.Throw) yield return HauntRun(me, b, a, x => hit = x); else yield return MonsterTrial(me, b, a, dodge, pics, (x, d) => { hit = x; damage = d; });
						if (monsterHeld && dodge && a.Reach != MonsterReach.Throw) continue; tries++; if (hit) hits++; if (b == null || b.Dead) { MonsterCheck(false, who + ": gone in the middle"); yield break; }
					}
					if (dodge) MonsterCheck(hits == 0 && tries == want, who + " attack " + a.Act + " (" + a.Reach + "): hits " + hits + " of " + tries + " times a player who gets out of its way"); else MonsterCheck(hits == 1 && Mathf.Abs(damage - expect) < 0.6f, who + " attack " + a.Act + " (" + a.Reach + "): " + (hits == 1 ? "hits a player who stands still for " + damage.ToString("F0") : "MISSED a player who stands still") + " (wanted " + expect.ToString("F0") + ")");
				}
			}
		}

		static float hauntLeast; static IEnumerator HauntLeast(Network_Player me) { while (true) { hauntLeast = Mathf.Min(hauntLeast, me.Stats.stat_health.Value); yield return new WaitForEndOfFrame(); } }
		/// <summary>The world's monster setting: what a blow really takes from the player's health, and a stab from theirs, on Normal and on Nightmare.</summary>
		static IEnumerator HauntHard(Network_Player me)
		{
			int was = MonsterDifficulty.Current; float[,] took = new float[2, 2], gave = new float[2, 2]; Network_Host host = ComponentManager<Network_Host>.Value; GearNaked(me); MonsterBody g = HauntAlias("Ghost", -14f, -3.1f, 0f), lady = HauntAlias("Banshee", 16f, 0f, -1f); if (g == null || lady == null) { MonsterCheck(false, "ghosts not there"); yield break; }
			for (int l = 0; l < 2; l++)
			{
				MonsterDifficulty.Set(l == 0 ? MonsterDifficulty.Normal : MonsterDifficulty.Nightmare); yield return new WaitForSeconds(0.5f);
				for (int k = 0; k < 2; k++)
				{
					MonsterBody b = k == 0 ? g : lady; Vector3 place = k == 0 ? HauntAt(-14f, 0f, 0f) : HauntAt(18.2f, 0f, 0.4f), front = k == 0 ? HauntAt(-24f, 0f, 0f) : HauntAt(9f, 0f, 0.4f); if (k == 0) place.y = MonsterGroundY(place); HauntHold(null); { Vector3 by = Vector3.Lerp(place, front, 0.4f); if (k == 0) by.y = MonsterGroundY(by); HauntStand(me, by, b.Middle); } yield return HauntModel(b); yield return EnsureAlive(); HauntPut(b, place, front);
					took[l, k] = -1f; for (int n = 0; n < 3 && took[l, k] < 0f; n++) { bool hit = false; if (n > 0) HauntPut(b, place, front); hauntLeast = 999f; Coroutine watch = DynamicIslands.instance.StartCoroutine(HauntLeast(me)); yield return MonsterTrial(me, b, b.Kind.Attacks[k == 0 ? 0 : 2], false, false, (x, d) => hit = x); DynamicIslands.instance.StopCoroutine(watch); if (hit) took[l, k] = me.Stats.stat_health.Max - hauntLeast; } KeepAlive(me);
					Stat_Health h = b.Ai.networkEntity.stat_health; float v = h.Value; host.DamageEntity(b.Ai.networkEntity, b.transform, 10f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(0.3f); gave[l, k] = v - h.Value;
				}
			}
			MonsterDifficulty.Set(was);
			for (int k = 0; k < 2; k++) MonsterCheck(took[0, k] > 1f && Mathf.Abs(took[1, k] / took[0, k] - 2f) < 0.12f && Mathf.Abs(gave[0, k] / Mathf.Max(0.01f, gave[1, k]) - 2f) < 0.12f, (k == 0 ? "ghost" : "banshee") + ": a blow takes " + took[0, k].ToString("F1") + " health on Normal and " + took[1, k].ToString("F1") + " on Nightmare, a stab of 10 takes " + gave[0, k].ToString("F1") + " and " + gave[1, k].ToString("F1") + " from it");
		}

		/// <summary>Both ghosts' attacks in the hall, filmed from the side with Raft's own player in it (frames and cuts.txt as CIMonsterFilm's, in monfilm beside the game's temp folder).</summary>
		static IEnumerator HauntFilm(Network_Player me)
		{
			string dir = "D:/Temp/scratch_8e762ddb/video/ghostfilm"; MonsterBody g = HauntAlias("Ghost", -14f, -3.1f, 0f), lady = HauntAlias("Banshee", 16f, 0f, -1f); if (g == null || lady == null) { MonsterCheck(false, "ghosts not there"); yield break; }
			ThirdPerson third = me.GetComponentInChildren<ThirdPerson>(true) ?? UnityEngine.Object.FindObjectOfType<ThirdPerson>(); if (third == null) { MonsterCheck(false, "no third person view"); yield break; }
			MonsterClock(1f); GrHold(me, "Spear_Scrap"); HauntStand(me, HauntAt(10.5f, 0f, -1f), HauntAt(16f, 1.4f, -1f)); yield return HauntModel(g); yield return HauntModel(lady); yield return new WaitForSeconds(1f);
			third.SetThirdPersonModel(true, true); yield return new WaitForSeconds(0.5f); foreach (Renderer r in me.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 0;
			// (as dim as a room with one lamp in it: enough to see the player by)
			var lamp = new GameObject("CI_FilmLamp").AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 16f; lamp.intensity = 1.5f; lamp.color = new Color(1f, 0.86f, 0.68f); lamp.shadows = LightShadows.None; lamp.transform.position = HauntAt(11f, 3.6f, 3.4f);
			Directory.CreateDirectory(dir); filmCuts = new StreamWriter(Path.Combine(dir, "cuts.txt")) { AutoFlush = true }; RecStart(dir, 30, "cam"); recPaused = true; Time.captureFramerate = 0; Coroutine turned = DynamicIslands.instance.StartCoroutine(FilmBody(me)); int shots = 0;
			foreach (MonsterBody b in new[] { g, lady })
			{
				filmBody = b; MonsterBody other = b == g ? lady : g; other.Brain.OnlyAct = 99; if (b == lady) { g.Brain.MoveTo(null, null); } else { HauntPut(lady, HauntAt(18.6f, 0f, 4.6f), HauntAt(10f, 0f, 0f)); g.Brain.MoveTo(HauntAt(12.5f, 0f, -1f), hauntZero); }
				foreach (Renderer r in other.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; filmHidden.Add(r); }
				foreach (MonsterAttack a in b.Kind.Attacks)
					foreach (bool aside in a.Reach == MonsterReach.Dash || a.Reach == MonsterReach.Arc ? new[] { true, false } : new[] { true })
					{
						yield return EnsureAlive(); HauntPut(b, HauntAt(b == g ? 14.5f : 17f, 0f, -1f), HauntAt(8f, 0f, -1f)); HauntStand(me, HauntAt(10.5f, 0f, -1f), b.Middle); yield return new WaitForSeconds(0.5f); int from = recFrame;
						yield return HauntFilmShot(me, b, a, aside);
						if (recFrame > from) { yield return RecHold(0.4f); shots++; } recPaused = true; Time.captureFramerate = 0; filmCuts.WriteLine(from + " " + (recFrame - from) + " " + b.Kind.Name + " act" + a.Act + (aside ? "" : "hit"));
					}
				// the spear: twice, and it is gone
				yield return EnsureAlive(); for (float w = 0f; w < 6f && b.Brain.Now == MonsterBrain.Doing.Attacks; w += Time.deltaTime) yield return null; b.Brain.OnlyAct = 99; HauntPut(b, HauntAt(13.4f, 0f, -1f), HauntAt(8f, 0f, -1f)); HauntStand(me, HauntAt(11.4f, 0f, -1f), b.Middle); yield return new WaitForSeconds(0.6f); int start = recFrame; yield return HauntFilmOn(b);
				for (int i = 0; i < 2 && b != null && !b.Dead; i++)
				{
					try { me.Animator.SetAnimation(PlayerAnimation.Trigger_ItemHitTrigger, true); } catch (Exception e) { Log("  film: stab: " + e.Message); } yield return new WaitForSeconds(0.38f); if (b == null || b.Dead) break;
					ComponentManager<Network_Host>.Value.DamageEntity(b.Ai.networkEntity, b.transform, i == 0 ? 10f : 5000f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(i == 0 ? 0.9f : 3.4f); KeepAlive(me);
				}
				recPaused = true; Time.captureFramerate = 0; filmCuts.WriteLine(start + " " + (recFrame - start) + " " + (b == g ? "Ghost" : "Banshee") + " spear"); FilmAll();
			}
			filmBody = null; monsterFilm = null; DynamicIslands.instance.StopCoroutine(turned); filmCuts.Dispose(); recPaused = false; int frames = recFrame; yield return RecStopRoutine(); third.SetThirdPersonModel(false, true); UnityEngine.Object.Destroy(lamp.gameObject);
			MonsterCheck(shots >= 9 && frames > 600, "film: " + shots + " attacks, " + frames + " frames in " + dir);
		}

		/// <summary>One attack for the film: the player stands where it reaches, and gets out of its way or doesn't.</summary>
		static IEnumerator HauntFilmShot(Network_Player me, MonsterBody b, MonsterAttack a, bool aside)
		{
			bool ghost = !b.Kind.Great; float x = ghost ? 14f : 16f, d = a.Reach == MonsterReach.Arc ? 2.1f : a.Reach == MonsterReach.Dash ? (ghost ? 3.6f : 5.2f) : a.Reach == MonsterReach.Ring ? 3.6f : 5f; HauntPut(b, HauntAt(x, 0f, -1f), HauntAt(8f, 0f, -1f)); HauntStand(me, HauntAt(x - d, 0f, -1f), b.Middle); yield return new WaitForSeconds(0.4f);
			yield return HauntFilmOn(b); if (!b.Brain.Force(a.Act)) { Log("  film: " + b.Kind.Name + " doesn't start act " + a.Act); yield break; }
			MonsterAct how = b.Moves.Acts[a.Act]; float hit = how.Hits[0], began = Time.time, way = 1f; bool jumped = false; Vector3 back = -(HauntAt(1f, 0f, 0f) - HauntAt(0f, 0f, 0f)).normalized, side = (HauntAt(0f, 0f, 0f) - HauntAt(0f, 0f, 1f)).normalized;
			while (b != null && Time.time - began < Mathf.Max(how.Length, how.Hits.Last() + 1.2f))
			{
				yield return null; KeepAlive(me); float t = Time.time - began; CharacterController c = me.PersonController.controller; if (!aside || c == null || !c.enabled) continue; Vector3 local = hauntZero.InverseTransformPoint(me.FeetPosition);
				if (a.Reach == MonsterReach.Ring) { if (!jumped && t > hit + (d - 0.5f) / 6f - 0.28f) { jumped = true; me.PersonController.SetExternalVelocity(Vector3.up * me.PersonController.jumpSpeed, 0.1f); } }
				else if (a.Reach == MonsterReach.Arc) { if (t > 0.45f && t < 1.15f) c.Move(back * 3.6f * Time.deltaTime); }
				else if (a.Reach == MonsterReach.Dash) { if (t > a.GoFrom - a.Locks + 0.1f && t < a.GoFrom + 0.35f) c.Move(side * 4.5f * Time.deltaTime); }
				else if (t > hit - 0.35f && t < how.Hits.Last() + 0.7f) { if (local.z < -4f) way = -1f; else if (local.z > 1.2f) way = 1f; c.Move(side * way * 4.5f * Time.deltaTime); }
			}
		}

		/// <summary>The same moment with one light after the other switched off, and in other mixtures of shine and body: which one colours them.</summary>
		static IEnumerator HauntTint(Network_Player me)
		{
			MonsterBody g = HauntAlias("Ghost", -14f, -3.1f, 0f), lady = HauntAlias("Banshee", 16f, 0f, -1f); if (g == null || lady == null) { MonsterCheck(false, "ghosts not there"); yield break; } g.Brain.MoveTo(HauntAt(12.5f, 0f, -1f), hauntZero); HauntStand(me, HauntAt(10f, 0f, 0f), lady.Middle); yield return HauntModel(g); yield return HauntModel(lady);
			HauntPut(lady, HauntAt(15f, 0f, -1.6f), HauntAt(10f, 0f, 0.6f)); HauntPut(g, HauntAt(13.6f, 0f, 1.3f), HauntAt(10f, 0f, 0.6f)); yield return new WaitForSeconds(0.6f); lady.Brain.Force(1); g.Brain.Force(0); while (g.Act == 0 && g.ActTime < 0.85f) { KeepAlive(me); yield return null; } MonsterClock(0.01f);
			Light[] suns = UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.enabled && l.type == LightType.Directional).ToArray(); Log("  suns: " + string.Join(", ", suns.Select(l => l.name + " " + l.color + " x" + l.intensity.ToString("F2") + " " + l.renderMode).ToArray()) + "; sky's light " + RenderSettings.ambientProbe[0, 0].ToString("F3") + "/" + RenderSettings.ambientProbe[1, 0].ToString("F3") + "/" + RenderSettings.ambientProbe[2, 0].ToString("F3"));
			Vector3 eye = HauntAt(9.9f, 1.7f, 0.9f), look = HauntAt(14f, 1.4f, -0.1f); float body = MonsterGhost.Body, shine = MonsterGhost.Shine;
			for (int n = 0; n < 7; n++)
			{
				foreach (Light l in suns) l.enabled = n != 1; MonsterGhost.NoAir = n == 2; foreach (MonsterBody b in new[] { g, lady }) if (b.Skin.sharedMaterials.Length > 1) b.Skin.sharedMaterials[1].SetFloat("_BumpScale", n == 3 ? 0f : 1f);
				MonsterGhost.Body = n == 4 ? 1f : n == 5 ? 0.6f : n == 6 ? 0.4f : body; MonsterGhost.Shine = n == 4 ? 1f : n == 5 ? 3f : n == 6 ? 3f : shine;
				yield return new WaitForSecondsRealtime(0.6f); yield return PlayPicture("mon_haunt_tint" + n, eye, look, 0f); MonsterClock(0.01f);
			}
			foreach (Light l in suns) l.enabled = true; MonsterGhost.NoAir = false; MonsterGhost.Body = body; MonsterGhost.Shine = shine; MonsterClock(1f); g.Brain.MoveTo(null, null);
		}

		/// <summary>The camera along the hall's wall, turned to the middle of the two.</summary>
		static IEnumerator HauntFilmOn(MonsterBody b)
		{
			Network_Player me = RAPI.GetLocalPlayer(); KeepAlive(me); Vector3 look = FilmMiddle(b, me);
			RecPath(t =>
			{
				if (b == null || me == null) return null; look = Vector3.Lerp(look, FilmMiddle(b, me), 0.12f); Vector3 local = hauntZero.InverseTransformPoint(look);
				return new Pose(HauntAt(Mathf.Clamp(local.x - 0.8f, 8f, 17f), 1.75f, 3.9f), look + Vector3.up * (b.Kind.Great ? 0.35f : 0.15f));
			});
			Time.captureFramerate = 30; recPaused = false; yield return RecHold(0.5f);
		}

		/// <summary>Things fly at marked spots: the player keeps running, to and fro across the hall, as one would - and is faster than none of them.</summary>
		static IEnumerator HauntRun(Network_Player me, MonsterBody b, MonsterAttack a, Action<bool> done)
		{
			Vector3 mid = Vector3.Lerp(b.transform.position, HauntAt(9f, 0f, 0.4f), 0.75f), side = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(mid - b.transform.position, Vector3.up)).normalized; HauntStand(me, mid - side * 4.5f, b.Middle); yield return new WaitForSeconds(0.3f);
			int landed = b.Landed; float[] hits = b.Moves.Acts[a.Act].Hits; if (!b.Brain.Force(a.Act)) { done(false); yield break; } float way = 1f, t0 = Time.time; Vector3 went = side;
			while (Time.time - t0 < hits.Last() + 1.3f)
			{
				yield return null; KeepAlive(me); if (b == null || b.Dead) break; if (Time.time - t0 < hits[0] - a.Locks + 0.12f) continue; float off = Vector3.Dot(me.FeetPosition - mid, side); if (off > 4.6f) way = -1f; else if (off < -4.6f) way = 1f;
				// (away from the marks too, as anybody would who sees them)
				List<Vector3> aims = b.Ghost.Aims; Vector3 fore = Vector3.ProjectOnPlane(mid - b.transform.position, Vector3.up).normalized, go = side * way; float best = -99f;
				for (int k = 0; k < 16; k++)
				{
					Vector3 dir = Quaternion.Euler(0f, k * 22.5f, 0f) * side, at = me.FeetPosition + dir * 1.6f, o = at - mid; float free = 2.3f; for (int i = Mathf.Max(0, aims.Count - 3); i < aims.Count; i++) free = Mathf.Min(free, Vector3.ProjectOnPlane(at - aims[i], Vector3.up).magnitude);
					float worth = free + 0.5f * Vector3.Dot(dir, went) - 2f * Mathf.Max(0f, Mathf.Abs(Vector3.Dot(o, side)) - 4.6f) - 2f * Mathf.Max(0f, Mathf.Abs(Vector3.Dot(o, fore)) - 1.8f); if (worth > best) { best = worth; go = dir; }
				}
				went = go;
				CharacterController c = me.PersonController.controller; if (c != null && c.enabled) c.Move(go * 5f * Time.deltaTime);
			}
			done(b != null && b.Landed > landed);
		}

		/// <summary>A ghost left to itself with a player in its room: it comes, strikes and hits, keeps to its storey and its 12 metres, and never hits from where it isn't seen.</summary>
		static IEnumerator HauntRooms(Network_Player me)
		{
			foreach (bool up in new[] { false, true })
			{
				string who = up ? "ghost upstairs" : "ghost in its room"; float y = up ? 3f : 0f; MonsterBody b = up ? HauntAlias("Ghost", 3.1f, 3f, 1.4f) : HauntAlias("Ghost", -4.4f, 0f, -0.8f); if (b == null) { MonsterCheck(false, who + ": not there"); continue; }
				Vector3 mid = up ? HauntAt(3.0f, y, 1.6f) : HauntAt(-2.2f, y, -2.8f); HauntHold(b); HauntStand(me, mid, b.Middle); yield return HauntModel(b); b.Brain.OnlyAct = -1; int landed = b.Landed, tries = b.Brain.Attacked.Sum(), blind = 0, was = landed; float first = -1f, far = 0f, high = 0f, inWall = 0f, seen = 0f, all = 0f, faint = 0f, strange = 0f;
				for (float t = 0f; t < 45f && b != null && !b.Dead; t += Time.deltaTime)
				{
					yield return null; KeepAlive(me); LookAt(me, b.Middle); if ((me.FeetPosition - mid).magnitude > 0.9f) HauntStand(me, mid, b.Middle); // (knocked back: to the middle of the room again)
					float dt = Time.deltaTime; all += dt; far = Mathf.Max(far, Vector3.ProjectOnPlane(b.transform.position - b.Brain.Middle, Vector3.up).magnitude); high = Mathf.Max(high, Mathf.Abs(b.transform.position.y - mid.y)); if (b.Ghost.Seen) seen += dt; if (b.Act < 0 && b.Ghost.Solid < 0.3f) faint += dt;
					if (Physics.CheckSphere(b.Middle, 0.15f, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore)) inWall += dt;
					if (b.Landed > was) { was = b.Landed; if (first < 0f) first = t; if (!MonsterGhost.Way(me.FeetPosition + Vector3.up * 1.2f, b.Act == 1 ? b.DashFrom : b.Middle)) blind++; }
					if (b.HitBoxDistance(me.FeetPosition + Vector3.up) > 6f) strange += dt;
				}
				if (b == null) { MonsterCheck(false, who + ": gone in the middle"); continue; }
				MonsterCheck(b.Landed > landed, who + ": " + (b.Brain.Attacked.Sum() - tries) + " attacks in 45 s, " + (b.Landed - landed) + " hits on a player who stands still, the first after " + first.ToString("F1") + " s"); MonsterCheck(blind == 0, who + ": " + blind + " hits from behind a wall");
				MonsterCheck(far <= b.Brain.Within + 0.1f && high < b.Brain.Climbs + 0.05f, who + ": at most " + far.ToString("F1") + " m from the middle of its " + b.Brain.Within.ToString("F1") + " m, " + high.ToString("F2") + " m off its floor"); Log("  seen " + (100f * seen / all).ToString("F0") + " % of the time, faint " + (100f * faint / all).ToString("F0") + " %, in a wall " + (100f * inWall / all).ToString("F0") + " %, more than 6 m off " + (100f * strange / all).ToString("F0") + " %"); MonsterCheck(seen / all > 0.5f, who + ": is in sight most of the time");
				if (!up) continue;
				// the last room upstairs has a stairwell in its floor: it keeps to its own floor over it
				Vector3 well = HauntAt(2.4f, y, -2.4f); HauntStand(me, well, b.Middle); float low = 9f, top = -9f; landed = b.Landed; for (float t = 0f; t < 25f; t += Time.deltaTime) { yield return null; KeepAlive(me); LookAt(me, b.Middle); if ((me.FeetPosition - well).magnitude > 0.9f) HauntStand(me, well, b.Middle); float off = b.transform.position.y - HauntAt(0f, y, 0f).y; low = Mathf.Min(low, off); top = Mathf.Max(top, off); }
				MonsterCheck(low > -0.95f && top < 0.4f && b.Landed > landed, who + ": beside a stairwell it keeps to its floor (" + low.ToString("F2") + " to " + top.ToString("F2") + " m), " + (b.Landed - landed) + " hits");
				// the player goes downstairs: that is no longer its world
				HauntStand(me, HauntAt(3f, 0f, 1.6f), b.Middle); landed = b.Landed; for (float t = 0f; t < 9f; t += Time.deltaTime) { yield return null; KeepAlive(me); } MonsterCheck(b.Landed == landed && b.Brain.Target == null && Mathf.Abs(b.transform.position.y - mid.y) < 0.4f, who + ": lets the player go downstairs (" + b.Brain.Now + ", " + b.Brain.GaveUp + ", " + (b.transform.position.y - HauntAt(0f, 0f, 0f).y).ToString("F1") + " m up)");
			}
			HauntHold(null);
		}

		/// <summary>A wall between them: no attack of either gets through it, and neither can be hit through it; through the doorway both can.</summary>
		static IEnumerator HauntWalls(Network_Player me)
		{
			MonsterBody g = HauntAlias("Ghost", -4.4f, 0f, -0.8f), lady = HauntAlias("Banshee", 16f, 0f, -1f); if (g == null || lady == null) { MonsterCheck(false, "ghosts not there"); yield break; } HauntHold(null);
			// (the passage's wall is at -1.1, its door at -2.1: the ghost in the room at -0.9, the player in the passage right behind the wall)
			HauntStand(me, HauntAt(-0.5f, 0f, -0.9f), HauntAt(-1.7f, 1.2f, -0.9f)); yield return HauntModel(g); yield return HauntModel(lady);
			foreach (MonsterAttack a in g.Kind.Attacks)
			{
				yield return EnsureAlive(); HauntStand(me, HauntAt(-0.5f, 0f, -0.9f), HauntAt(-1.7f, 1.2f, -0.9f)); HauntPut(g, HauntAt(-1.65f, 0f, -0.9f), me.FeetPosition); yield return new WaitForSeconds(0.5f);
				MonsterCheck(!g.Ghost.Seen && !g.HitBoxesAreOn, "behind the wall: can't be seen, can't be hit"); int landed = g.Landed; g.Brain.Force(a.Act); for (float t = 0f; t < g.Moves.Acts[a.Act].Length + 0.2f; t += Time.deltaTime) { yield return null; KeepAlive(me); }
				MonsterCheck(g.Landed == landed, "Ghost attack " + a.Act + " through a wall: " + (g.Landed - landed) + " hits");
			}
			HauntStand(me, HauntAt(-0.5f, 0f, -2.1f), HauntAt(-2.6f, 1.2f, -2.1f)); HauntPut(g, HauntAt(-1.9f, 0f, -2.1f), me.FeetPosition); yield return new WaitForSeconds(0.5f); MonsterCheck(g.Ghost.Seen && g.HitBoxesAreOn, "in the doorway: can be seen, can be hit"); { int landed = g.Landed; g.Brain.Force(0); for (float t = 0f; t < 1.6f; t += Time.deltaTime) { yield return null; KeepAlive(me); } MonsterCheck(g.Landed > landed, "Ghost attack 0 through the doorway hits"); }
			// the lady inside, the player outside the hall's end (the wall is at 6.35)
			foreach (MonsterAttack a in lady.Kind.Attacks)
			{
				yield return EnsureAlive(); Vector3 stand = HauntAt(10f, 0f, -7.3f); stand.y = lady.OnGround(stand).y; HauntStand(me, stand, HauntAt(10f, 1.2f, -5f)); HauntPut(lady, HauntAt(10f, 0f, -4.9f), stand); yield return new WaitForSeconds(0.5f); int landed = lady.Landed; lady.Brain.Force(a.Act);
				for (float t = 0f; t < lady.Moves.Acts[a.Act].Length + 1.2f; t += Time.deltaTime) { yield return null; KeepAlive(me); } Vector3 at = hauntZero.InverseTransformPoint(lady.transform.position); MonsterCheck(lady.Landed == landed && at.z > -6.25f && at.z < 6.25f && at.x > 8.2f && at.x < 20.2f, "Banshee attack " + a.Act + " through a wall: " + (lady.Landed - landed) + " hits, she is at " + at.ToString("F1"));
			}
			// left to herself, with the player walking about in the hall and out of its door
			HauntHold(lady); Vector3 least = Vector3.one * 99f, most = -least; Vector3[] round = { HauntAt(10f, 0f, 4f), HauntAt(19f, 0f, 2.5f), HauntAt(18.5f, 0f, -5f), HauntAt(10f, 0f, -5f), HauntAt(6.6f, 0f, 0f), HauntAt(6.6f, 0f, 0f) };
			for (int i = 0; i < round.Length; i++) { yield return EnsureAlive(); Vector3 stand = round[i]; if (i > 3) stand.y = lady.OnGround(stand).y; HauntStand(me, stand, lady.Middle); for (float t = 0f; t < 6f; t += Time.deltaTime) { yield return null; KeepAlive(me); Vector3 at = hauntZero.InverseTransformPoint(lady.transform.position); least = Vector3.Min(least, at); most = Vector3.Max(most, at); } }
			MonsterCheck(least.x > 8.2f && most.x < 20.2f && least.z > -6.25f && most.z < 6.25f && Mathf.Abs(least.y) < 0.4f && Mathf.Abs(most.y) < 0.4f, "Banshee: stays in her hall (" + least.ToString("F1") + " to " + most.ToString("F1") + "), " + lady.Brain.Attacked.Sum() + " attacks"); HauntHold(null);
		}

		static IEnumerator HauntZone(Network_Player me)
		{
			Func<MonsterBody> its = () => HauntAlias("Ghost", 4.4f, 0f, 1.2f); CreatureSpawnPoint spot = monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).First(p => ObjectProps.Get(p.Props, ObjectProps.CreatureZone) == "wing"); bool waits = spot.Spawned.Count(a => a != null) == 0;
			HauntStand(me, HauntAt(0f, 0f, -3.4f), HauntAt(0f, 1.2f, 0f)); if (waits) MonsterCheck(its() == null || !spot.Spawned.Contains(its().Ai), "the zone's ghost isn't there before a player comes"); else Log("  (its zone was set off before)");
			MonsterBody b = null; float took = 0f; for (; took < 12f && b == null; took += Time.deltaTime) { yield return null; KeepAlive(me); b = spot.Spawned.Select(MonsterBody.Of).FirstOrDefault(x => x != null && !x.Dead); } MonsterCheck(b != null, "the zone's ghost came after " + took.ToString("F1") + " s"); if (b == null) yield break;
			HauntHold(b); yield return HauntModel(b); int tries = b.Brain.Attacked.Sum(); float far = 0f; for (float t = 0f; t < 25f; t += Time.deltaTime) { yield return null; KeepAlive(me); LookAt(me, b.Middle); far = Mathf.Max(far, Vector3.ProjectOnPlane(b.transform.position - b.Brain.Middle, Vector3.up).magnitude); }
			MonsterCheck(b.Brain.Attacked.Sum() > tries, "it goes for a player in the passage, through its room's wall: " + (b.Brain.Attacked.Sum() - tries) + " attacks in 25 s"); int landed = b.Landed; Vector3 outside = HauntAt(0f, 0f, -9f); outside.y = b.OnGround(outside).y; HauntStand(me, outside, b.Middle);
			for (float t = 0f; t < 10f; t += Time.deltaTime) { yield return null; KeepAlive(me); far = Mathf.Max(far, Vector3.ProjectOnPlane(b.transform.position - b.Brain.Middle, Vector3.up).magnitude); } MonsterCheck(b.Landed == landed && b.Brain.Target == null && far <= b.Brain.Within + 0.1f, "never leaves its zone: at most " + far.ToString("F1") + " of " + b.Brain.Within.ToString("F1") + " m, and lets a player outside go (" + b.Brain.GaveUp + ")");
			// (the zone is a ball and reaches into the storey above: a player up there is none of its business)
			HauntStand(me, HauntAt(0f, 3f, 0f), HauntAt(0f, 4f, 3f)); landed = b.Landed; float high = 0f; bool after = false; for (float t = 0f; t < 10f; t += Time.deltaTime) { yield return null; KeepAlive(me); after |= b.Brain.Target != null; high = Mathf.Max(high, Mathf.Abs(b.transform.position.y - HauntAt(0f, 0f, 0f).y)); } MonsterCheck(!after && b.Landed == landed && high < 0.4f, "a player on the storey above: left alone, it keeps to its floor (" + high.ToString("F2") + " m)"); HauntHold(null);
		}

		static IEnumerator HauntKill(MonsterBody b, float each, float pause)
		{
			Network_Host host = ComponentManager<Network_Host>.Value; for (int i = 0; i < 400 && b != null && !b.Dead; i++) { host.DamageEntity(b.Ai.networkEntity, b.transform, each, b.Middle, Vector3.up, EntityType.Player); KeepAlive(RAPI.GetLocalPlayer()); yield return new WaitForSeconds(pause); }
		}
		static string HauntLoot(MonsterBody b) { YieldHandler y = b.Ai.pickupItemChanneling != null ? b.Ai.pickupItemChanneling.YieldHandler : null; return y == null || y.Yield == null ? "none" : string.Join(", ", y.Yield.Select(c => c.item.UniqueName + " " + c.amount).ToArray()); }

		static IEnumerator HauntFight(Network_Player me, bool pics)
		{
			MonsterBody b = HauntAlias("Ghost", -4.4f, 0f, -0.8f); if (b == null) { MonsterCheck(false, "ghost not there"); yield break; } HauntHold(null); HauntStand(me, HauntAt(-2f, 0f, -3.2f), b.Middle); yield return HauntModel(b);
			// (beaten half in the wall: what it leaves has to be in the room)
			HauntPut(b, HauntAt(-5.25f, 0f, -1.2f), me.FeetPosition); yield return new WaitForSeconds(0.3f); Vector3 eye = me.FeetPosition + Vector3.up * 1.6f; yield return HauntKill(b, 10f, 0.25f); MonsterCheck(b != null && b.Dead, "beaten"); if (b == null) yield break;
			for (int i = 0; i < 3 && pics; i++) { yield return new WaitForSeconds(i == 0 ? 0.6f : 0.7f); yield return HauntPicture("ghost_dead" + i, eye, b.transform.position + Vector3.up * (i == 2 ? 0.4f : 1.2f), i == 2 ? 6f : 0f); }
			yield return new WaitForSeconds(2f); Vector3 at = hauntZero.InverseTransformPoint(b.transform.position); MonsterCheck(at.x > -5.1f && at.x < -1.2f && at.z > -4.1f && at.z < -0.1f && Mathf.Abs(b.transform.position.y - HauntAt(0f, 0f, 0f).y) < 0.15f, "what is left lies on its room's floor (" + at.ToString("F1") + ")");
			Transform cloth = b.Holder.Find("CI_GhostShroud"); MonsterCheck(cloth != null && cloth.GetComponent<MeshRenderer>() != null && !b.Skin.enabled, "the shroud lies there, the ghost is gone"); string loot = HauntLoot(b); MonsterCheck(loot.Contains("Wool 1"), "leaves: " + loot); if (pics) yield return HauntPicture("ghost_shroud", eye, b.transform.position + Vector3.up * 0.1f, 6f);
			// what a hundred leave
			MonsterKind k = b.Kind, l = MonsterKinds.Of("Banshee"); int wool = 0, clothes = 0; for (uint i = 1; i <= 400; i++) { List<KeyValuePair<string, int>> got = MonsterGear.LootOf(k, i * 7919, false); wool += got.Where(x => x.Key == "Wool").Sum(x => x.Value); clothes += got.Where(x => x.Key == "DI_GhostCloth").Sum(x => x.Value); }
			MonsterCheck(wool == 400 && clothes > 160 && clothes < 240, "400 ghosts: " + wool + " wool, " + clothes + " ghost cloth"); int least = 99; for (uint i = 1; i <= 200; i++) least = Mathf.Min(least, MonsterGear.LootOf(l, i * 7919, false).Where(x => x.Key == "DI_GhostCloth").Sum(x => x.Value)); MonsterCheck(least == 3, "a banshee leaves " + least + " ghost cloth");
		}

		static IEnumerator HauntBoss(Network_Player me, bool pics)
		{
			MonsterBody b = HauntAlias("Banshee", 16f, 0f, -1f); if (b == null) { MonsterCheck(false, "banshee not there"); yield break; } CreatureSpawnPoint spot = CreatureSpawner.SpotOf(b.Ai); HauntHold(null); HauntStand(me, HauntAt(10.5f, 0f, 0f), b.Middle); yield return HauntModel(b);
			Stat_Health h = b.Ai.networkEntity.stat_health; MonsterCheck(Mathf.Abs(h.Max - 480f) < 1f && b.IsBoss, "banshee: " + h.Value.ToString("F0") + "/" + h.Max.ToString("F0") + " health, counts as a boss: " + b.IsBoss); HauntPut(b, HauntAt(18.9f, 0f, -5.2f), me.FeetPosition); // (in a corner: whom she calls has to come up inside the hall)
			ComponentManager<Network_Host>.Value.DamageEntity(b.Ai.networkEntity, b.transform, h.Value * 0.55f, b.Middle, Vector3.up, EntityType.Player); float t = 0f; for (; t < 8f && spot.Summoned.Count(a => a != null) < 2; t += Time.deltaTime) { yield return null; KeepAlive(me); }
			List<MonsterBody> called = spot.Summoned.Where(a => a != null).Select(MonsterBody.Of).Where(x => x != null).ToList(); string where = string.Join(" ", called.Select(x => hauntZero.InverseTransformPoint(x.transform.position).ToString("F1")).ToArray()); MonsterCheck(called.Count == 2 && called.All(x => { Vector3 at = hauntZero.InverseTransformPoint(x.transform.position); return x.Kind.Name == "Ghost" && at.x > 8.2f && at.x < 20.2f && at.z > -6.25f && at.z < 6.25f && Mathf.Abs(at.y) < 0.4f; }), "calls two ghosts in her hall at half health: " + where);
			yield return new WaitForSeconds(1f); foreach (MonsterBody c in called) if (c != null && c.Brain != null) c.Brain.OnlyAct = -1; b.Brain.OnlyAct = -1; int storm = 0, from = b.Brain.Attacked[3], landed = called.Sum(c => c.Landed); bool shot = false;
			for (t = 0f; t < 40f && b != null; t += Time.deltaTime) { yield return null; KeepAlive(me); LookAt(me, b.Middle); if ((me.FeetPosition - HauntAt(11.5f, 0f, 0f)).magnitude > 3f) HauntStand(me, HauntAt(11.5f, 0f, 0f), b.Middle); storm = b.Brain.Attacked[3] - from; if (pics && !shot && b.Act == 3 && b.ActTime > 2.6f) { shot = true; yield return HauntPicture("lady_storm", me.FeetPosition + Vector3.up * 1.6f, b.Middle); } }
			MonsterCheck(storm > 0, "her storm: " + storm + " in 40 s (" + string.Join(" ", b.Brain.Attacked.Select(x => x.ToString()).ToArray()) + " of each attack)"); Log("  the two she called hit " + (called.Where(c => c != null).Sum(c => c.Landed) - landed) + " times"); HauntHold(null);
			yield return HauntKill(b, 60f, 0.2f); MonsterCheck(b != null && b.Dead, "beaten"); if (b == null) yield break; if (pics) { yield return new WaitForSeconds(1.2f); yield return HauntPicture("lady_dead", me.FeetPosition + Vector3.up * 1.6f, b.transform.position + Vector3.up * 1.6f); yield return new WaitForSeconds(3f); yield return HauntPicture("lady_shroud", b.transform.position + new Vector3(-1.8f, 1.6f, 0.8f), b.transform.position, 6f); }
			string loot = HauntLoot(b); MonsterCheck(loot.Contains("DI_GhostCloth 3"), "leaves: " + loot); bool quiet = false; for (t = 0f; t < 8f && !quiet; t += 0.5f) { quiet = Behaviours.HasSignal(monsterEntry, "hallquiet"); yield return new WaitForSeconds(0.5f); } MonsterCheck(quiet, "on.defeat: the hall is told");
			foreach (MonsterBody c in called) if (c != null && !c.Dead) yield return HauntKill(c, 25f, 0.1f); MonsterCheck(MonsterBody.All.All(x => x == null || x.Dead || !called.Contains(x)), "the ghosts she called can be beaten");
		}

		/// <summary>From how far the ghost on the open ground takes notice of the player: longest of the distances it goes for them at.</summary>
		static IEnumerator HauntNotice(Network_Player me, MonsterBody b, float far, Action<bool> done)
		{
			HauntHold(null); Vector3 home = HauntAt(-14f, 0f, 0f); home.y = b.OnGround(home).y; { Vector3 off = HauntAt(-14f, 0f, -26f); off.y = MonsterGroundY(off); HauntStand(me, off, home); }
			// (held it keeps the player as its target: let go of first, or it would only remember)
			b.Brain.OnlyAct = -1; for (float w = 0f; w < 8f && (b.Brain.Target != null || b.Brain.Now == MonsterBrain.Doing.Follows || b.Brain.Now == MonsterBrain.Doing.Attacks); w += Time.deltaTime) { yield return null; KeepAlive(me); } if (b.Brain.Target != null) Log("  it doesn't let go: " + b.Brain.Now); yield return new WaitForSeconds(1.8f); HauntPut(b, home, HauntAt(-24f, 0f, 0f)); Vector3 stand = HauntAt(-14f - far, 0f, 0f); stand.y = b.OnGround(stand).y; HauntStand(me, stand, b.Middle); b.Brain.OnlyAct = -1;
			bool saw = false; for (float t = 0f; t < 5f && !saw; t += Time.deltaTime) { yield return null; KeepAlive(me); saw = b.Brain.Target == me && (b.Brain.Now == MonsterBrain.Doing.Follows || b.Brain.Now == MonsterBrain.Doing.Attacks); if (!saw && (b.transform.position - home).magnitude > 0.6f) HauntPut(b, home, stand); } HauntHold(null); done(saw);
		}

		static IEnumerator HauntCloak(Network_Player me, bool pics)
		{
			MonsterBody b = HauntAlias("Ghost", -14f, -3.1f, 0f); if (b == null) { MonsterCheck(false, "ghost not there"); yield break; } { Vector3 first = HauntAt(-20f, 0f, 0f); first.y = MonsterGroundY(first); HauntStand(me, first, b.Middle); } yield return HauntModel(b); GearNaked(me); yield return null; bool saw = false;
			foreach (bool on in new[] { false, true })
			{
				if (on) { GrWear(me, "DI_GhostCloak", true); yield return new WaitForSeconds(1f); } MonsterCheck(MonsterGear.Wears("DI_GhostCloak") == on && Mathf.Abs(MonsterGear.Unseen(me) - (on ? 0.5f : 1f)) < 0.01f, (on ? "cloak on" : "no cloak") + ": seen from " + (100f * MonsterGear.Unseen(me)).ToString("F0") + " % of the distance");
				foreach (float far in new[] { 10f, 7.5f, 4.5f }) { yield return HauntNotice(me, b, far, x => saw = x); MonsterCheck(saw == (!on || far < 6f), (on ? "cloak on" : "no cloak") + ", " + far.ToString("F1") + " m: " + (saw ? "noticed" : "not noticed")); }
			}
			Slot_Equip slot = GearSlot(me, "DI_GhostCloak"); int uses = slot != null ? slot.itemInstance.Uses : -1; { Vector3 off = HauntAt(-24f, 0f, 0f); off.y = MonsterGroundY(off); HauntStand(me, off, b.Middle); } yield return new WaitForSeconds(10f); int near = uses - (slot != null && !slot.IsEmpty ? slot.itemInstance.Uses : 0); MonsterCheck(near >= 8 && near <= 12, "ten seconds near a ghost cost the cloak " + near + " uses of " + uses);
			if (!pics) { GearNaked(me); yield break; }
			AzureSkyHour(12f); ThirdPerson third = me.GetComponentInChildren<ThirdPerson>(true) ?? UnityEngine.Object.FindObjectOfType<ThirdPerson>(); if (third == null) { Log("  (no third person view: no picture of the cloak)"); GearNaked(me); yield break; }
			third.SetThirdPersonModel(true, true); yield return new WaitForSeconds(1f); var layers = me.GetComponentsInChildren<Renderer>(true).GroupBy(x => x.gameObject).ToDictionary(x => x.Key, x => x.Key.layer); foreach (GameObject g in layers.Keys) g.layer = 0; Vector3 mid = me.FeetPosition + Vector3.up * 1.1f, f = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized;
			foreach (int a in new[] { 0, 70, 180, 290 }) yield return HauntPicture("cloak_" + a, mid + Quaternion.Euler(0f, a, 0f) * f * 2.3f + Vector3.up * 0.3f, mid);
			foreach (KeyValuePair<GameObject, int> g in layers) if (g.Key != null) g.Key.layer = g.Value; third.SetThirdPersonModel(false, true); AzureSkyHour(22f); GearNaked(me);
		}

		static IEnumerator HauntMark(Network_Player me)
		{
			MonsterBody up = HauntAlias("Ghost", 3.1f, 3f, 1.4f), g = HauntAlias("Ghost", -4.4f, 0f, -0.8f), lady = HauntAlias("Banshee", 16f, 0f, -1f); MonsterCheck(up != null && g != null && lady != null, "all there before the save"); if (g == null || lady == null) yield break; HauntStand(me, HauntAt(0f, 0f, 9f), g.Middle);
			yield return HauntKill(g, 5000f, 0.2f); ComponentManager<Network_Host>.Value.DamageEntity(lady.Ai.networkEntity, lady.transform, 100f, lady.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(3f); MonsterCheck(HauntAlias("Ghost", -4.4f, 0f, -0.8f) == null, "the ghost of the first room is beaten before the save");
		}

		static IEnumerator HauntCheck(Network_Player me)
		{
			yield return new WaitForSeconds(4f); MonsterCheck(HauntAlias("Ghost", -4.4f, 0f, -0.8f) == null, "the ghost beaten before the save stays beaten"); MonsterBody up = HauntAlias("Ghost", 3.1f, 3f, 1.4f), lady = HauntAlias("Banshee", 16f, 0f, -1f), out4 = HauntAlias("Ghost", -14f, -3.1f, 0f);
			MonsterCheck(up != null && Mathf.Abs(up.transform.position.y - HauntAt(0f, 3f, 0f).y) < up.Brain.Climbs + 0.05f, "the ghost upstairs is back upstairs: " + (up != null ? (up.transform.position.y - HauntAt(0f, 0f, 0f).y).ToString("F2") + " m up" : "not there")); MonsterCheck(out4 != null, "the ghost outside is back");
			if (lady != null) { HauntStand(me, HauntAt(10.5f, 0f, 0f), lady.Middle); yield return HauntModel(lady); Stat_Health h = lady.Ai.networkEntity.stat_health; MonsterCheck(lady.Skin != null && Mathf.Abs(h.Max - 480f) < 1f, "the banshee is back, health " + h.Value.ToString("F0") + "/" + h.Max.ToString("F0")); } else MonsterCheck(false, "the banshee is gone after loading");
		}

		[ConsoleCommand(name: "CIHauntState", docs: "Dev, two players: one HAUNT line per ghost as this machine has it (place in the house, health, act, whether it can be hit here), then 'HAUNT end'")]
		public static void HauntStateCommand()
		{
			foreach (MonsterBody b in MonsterBody.All.Where(x => x != null && x.Kind.Ghostly).OrderBy(x => x.Ai.ObjectIndex)) Log("HAUNT " + b.Ai.ObjectIndex + " " + b.Kind.Name + (b.Dead ? " dead" : "") + " at " + (hauntZero != null ? hauntZero.InverseTransformPoint(b.transform.position).ToString("F1") : "?") + " health " + b.Ai.networkEntity.stat_health.Value.ToString("F0") + "/" + b.Ai.networkEntity.stat_health.Max.ToString("F0") + " act " + b.Act + " drawn " + (b.Skin != null) + (b.Ghost != null ? " seen here " + b.Ghost.Seen + " solid " + b.Ghost.Solid.ToString("F2") : ""));
			Log("HAUNT end");
		}

		[ConsoleCommand(name: "CIHauntGuest", docs: "Dev, two players, on the joined one, with the Ghost House brought by the host (CIHaunt rooms or the like): fight (the ghost outside and the banshee attack this player, who hits them) | walls (none through a wall) | cloak (this player's cloak counts for the host's ghosts) | kill (what they leave can be taken here). Several at once")]
		public static void HauntGuestCommand(string[] args) { StartTest(HauntGuestOn(args ?? new string[0])); }

		static IEnumerator HauntGuestOn(string[] args)
		{
			if (Raft_Network.IsHost) { Fail("haunt guest: run on the joined player"); yield break; } bool there = false; monsterWrong.Clear(); yield return EnsureAlive(); yield return MonsterMeadow(HauntHouse, x => there = x); if (!there) { Fail("haunt guest: the island isn't here"); yield break; }
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; CreatureSpawnPoint spot = monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).First(p => p.Kind != null && p.Kind.Monster != null && p.Kind.Monster.Name == "Banshee");
			if (hauntZero != null) UnityEngine.Object.Destroy(hauntZero.gameObject); hauntZero = new GameObject("CIHauntZero").transform; hauntZero.SetParent(HauntRoot, false); hauntZero.rotation = spot.transform.rotation * Quaternion.Euler(0f, 90f, 0f); hauntZero.position = spot.transform.position; hauntZero.position = hauntZero.TransformPoint(new Vector3(-16f, 0f, 1f)) - Vector3.up * 0.02f;
			Func<string, float, float, MonsterBody> near = (kind, x, z) => { Vector3 at = HauntAt(x, 0f, z); return MonsterBody.All.Where(b => b != null && !b.Dead && b.Kind.Name == kind && (b.transform.position - at).magnitude < 13f).OrderBy(b => (b.transform.position - at).magnitude).FirstOrDefault(); };
			foreach (string part in args)
			{
				Log("HAUNT guest " + part);
				foreach (string who in new[] { "Ghost", "Banshee" })
				{
					bool lady = who == "Banshee"; if (lady && part == "cloak") continue; Vector3 stand = lady ? HauntAt(11f, 0f, 0f) : HauntAt(-18f, 0f, 0f); if (!lady) stand.y = MonsterGroundY(stand); if (part == "cloak") { GearNaked(me); GrWear(me, "DI_GhostCloak", true); stand = HauntAt(-23f, 0f, 0f); stand.y = MonsterGroundY(stand); }
					HauntStand(me, stand + Vector3.up * 0.1f, lady ? HauntAt(16f, 1f, 0f) : HauntAt(-14f, 1f, 0f)); MonsterBody b = null; for (float w = 0f; w < 12f && b == null; w += 0.25f) { yield return new WaitForSeconds(0.25f); KeepAlive(me); b = near(who, lady ? 16f : -14f, 0f); } if (b == null) { MonsterCheck(false, who + ": not on this machine"); continue; } yield return HauntModel(b); int landed = b.Landed, acts = 0, last = -1; float t = 0f;
					if (part == "fight")
					{
						for (; t < 25f && b != null && b.Landed == landed; t += Time.deltaTime) { yield return null; KeepAlive(me); LookAt(me, b.Middle); if (b.Act >= 0 && b.Act != last) acts++; last = b.Act; } MonsterCheck(b != null && acts > 0 && b.Landed > landed, who + ": attacks seen here " + acts + " in " + t.ToString("F1") + " s, hits on this player " + (b != null ? b.Landed - landed : 0)); if (b == null) continue;
						Stat_Health h = b.Ai.networkEntity.stat_health; float was = h.Value; host.DamageEntity(b.Ai.networkEntity, b.transform, 10f, b.Middle, Vector3.up, EntityType.Player); for (float w = 0f; w < 2f && h.Value >= was; w += 0.1f) yield return new WaitForSeconds(0.1f); MonsterCheck(h.Value < was, who + ": this player's hit took " + (was - h.Value).ToString("F1"));
					}
					else if (part == "walls")
					{
						// (right behind the outer wall; the ghost's house has one at -5.2, the hall at 6.35 at both ends)
						Vector3 hide = lady ? HauntAt(14.6f, 0f, -7.2f) : HauntAt(-5.9f, 0f, -0.9f); hide.y = MonsterGroundY(hide); if (!lady) b = near(who, -4.4f, -0.8f); HauntStand(me, hide + Vector3.up * 0.1f, lady ? HauntAt(14.6f, 1f, 0f) : HauntAt(-3f, 1f, -0.9f)); int blind = 0, all = 0, was = b != null ? b.Landed : 0;
						for (; t < 20f && b != null; t += Time.deltaTime) { yield return null; KeepAlive(me); if (b == null) break; if (b.Landed > was) { was = b.Landed; all++; if (!MonsterGhost.Way(me.FeetPosition + Vector3.up * 1.2f, b.Act == 1 || b.Act == 2 ? b.DashFrom : b.Middle)) blind++; } } MonsterCheck(blind == 0, who + ": " + blind + " hits through the wall in 20 s (" + all + " in all)");
					}
					else if (part == "cloak") { for (; t < 9f; t += Time.deltaTime) { yield return null; KeepAlive(me); } MonsterCheck(MonsterGear.Wears("DI_GhostCloak") && b != null && b.Landed == landed, who + ": 9 m from it in a cloak, nothing came in 9 s (" + (b != null ? (b.transform.position - me.FeetPosition).magnitude.ToString("F1") : "?") + " m now)"); GearNaked(me); }
					else if (part == "kill")
					{
						host.DamageEntity(b.Ai.networkEntity, b.transform, 5000f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(4f); PickupChanneling take = b != null ? b.Ai.pickupItemChanneling : null; MonsterCheck(b != null && b.Dead && take != null && MonsterLootRight(b, take), who + ": beaten by this player, leaves here: " + (b != null ? HauntLoot(b) : "gone"));
					}
					yield return EnsureAlive();
				}
			}
			if (monsterWrong.Count == 0) Log("PASS: haunt guest " + string.Join(" ", args)); else Fail("haunt guest: " + string.Join("; ", monsterWrong.ToArray()));
		}
		static float MonsterGroundY(Vector3 at) { RaycastHit h; return Physics.Raycast(at + Vector3.up * 2.4f, Vector3.down, out h, 12f, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore) ? h.point.y : at.y; }
	}
}
