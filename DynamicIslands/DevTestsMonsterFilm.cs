using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DynamicIslands.Editor;
using HarmonyLib;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>12-26: short films of the mod's monsters in a fight, seen from the side, with Raft's own character as the other one
	/// (recorded frame by frame by CIRecord's recorder: Raft stays minimised).</summary>
	public partial class DevTests
	{
		/// <summary>Called by MonsterTrial right before an attack begins: the film's camera goes on here.</summary>
		static Func<MonsterBody, IEnumerator> monsterFilm;
		static StreamWriter filmCuts;
		static Vector3 filmLook, filmSide; static float filmFar, filmUp;

		[ConsoleCommand(name: "CIMonsterFilm", docs: "Dev, world (host, 'CI ...', island 'Monster Meadow'): films a fight with each of these monsters from the side - its attacks (the player steps aside from the first, is hit by the others), then the spear, its death. CIMonsterFilm <dir> <name ...>. Frames as CIRecord's, cuts.txt: first frame, frames, monster, what")]
		public static void MonsterFilmCommand(string[] args) { StartTest(MonsterFilmRoutine(args ?? new string[0])); }

		static IEnumerator MonsterFilmRoutine(string[] args)
		{
			if (args.Length < 2) { Fail("CIMonsterFilm <dir> <name ...>"); yield break; }
			if (!CvInTestWorld("monster film")) yield break;
			bool there = false; MonsterClock(1f); yield return EnsureAlive();
			yield return MonsterMeadow(MonsterIsland, x => there = x); if (!there) yield break;
			Network_Player me = RAPI.GetLocalPlayer();
			string[] names = args.Skip(1).Where(n => MonsterKinds.Of(n) != null).ToArray();
			for (float w = 0f; w < 40f && names.Any(n => MonsterAt(n) == null); w += 0.5f) yield return new WaitForSeconds(0.5f);
			AzureSkyHour(11f);
			GrHold(me, "Spear_Scrap"); yield return new WaitForSeconds(0.6f); bool spear = GapChecks.Holds("Spear_Scrap");
			ThirdPerson third = me.GetComponentInChildren<ThirdPerson>(true) ?? UnityEngine.Object.FindObjectOfType<ThirdPerson>();
			if (third == null) { Fail("monster film: no third person view"); yield break; }
			third.SetThirdPersonModel(true, true);
			yield return new WaitForSeconds(0.5f);
			// (the player's own body and tool are on layers the player's camera leaves out: the film's camera is the same one)
			foreach (Renderer r in me.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 0;
			Animator an = me.Animator.anim;
			Log("film: spear " + spear + ", third person " + third.ThirdPersonModel + ", animator " + (an != null && an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name + " " + string.Join(" ", an.parameters.Select(p => p.name + ":" + p.type).ToArray()) : "none"));
			Directory.CreateDirectory(args[0]);
			filmCuts = new StreamWriter(Path.Combine(args[0], "cuts.txt")) { AutoFlush = true };
			RecStart(args[0], 30, "cam"); recPaused = true; Time.captureFramerate = 0;
			var body = DynamicIslands.instance.StartCoroutine(FilmBody(me));
			int good = 0;
			foreach (string name in names)
			{
				MonsterBody b = MonsterAt(name); if (b == null) { Log("  film: " + name + " not there"); continue; }
				foreach (MonsterBody other in MonsterBody.All) if (other != null && other.Brain != null) other.Brain.OnlyAct = 99;
				filmBody = b;
				MonsterStand(me, b, MonsterOpen(b, 6f * Mathf.Max(1f, b.Scale)));
				for (float w = 0f; w < 12f && b != null && b.Skin == null; w += Time.deltaTime) yield return null;
				if (b == null || b.Skin == null) { Log("  film: " + name + " has no model"); continue; }
				b.Brain.OnlyAct = 99; yield return new WaitForSeconds(1f);
				bool first = true;
				foreach (MonsterAttack a in b.Kind.Attacks)
				{
					if (a.Boss && !(a.Reach == MonsterReach.Coil && b.IsBoss) || a.Reach == MonsterReach.None && a.Weight <= 0f) continue;
					yield return EnsureAlive();
					int from = recFrame;
					monsterFilm = FilmOn;
					if (a.Reach == MonsterReach.None)
					{
						// (a roar or the like: nothing to hit)
						MonsterStand(me, b, MonsterOpen(b, 5.5f * Mathf.Max(1f, b.Scale))); FilmFace(me, b); yield return new WaitForSeconds(0.8f);
						yield return FilmOn(b); b.Brain.Force(a.Act);
						for (float t = 0f; t < b.Moves.Acts[a.Act].Length && b != null; t += Time.deltaTime) { KeepAlive(me); yield return null; }
					}
					else if (a.Reach == MonsterReach.Coil)
					{
						// (a boss coils round the player and lets go)
						Vector3 feet = MonsterOpen(b, a.To * 0.5f * b.Scale); feet.y = b.Middle.y - 0.9f; MonsterStand(me, b, feet + Vector3.up * (me.transform.position.y - me.FeetPosition.y)); FilmFace(me, b); yield return new WaitForSeconds(0.8f);
						yield return FilmOn(b); if (!b.Brain.Force(a.Act)) Log("  film: the coil doesn't start");
						for (float t = 0f; t < b.Moves.Acts[a.Act].Length + 0.8f && b != null; t += Time.deltaTime) { KeepAlive(me); yield return null; }
					}
					else yield return MonsterTrial(me, b, a, first && (a.Reach == MonsterReach.Dash || a.Reach == MonsterReach.Landing || a.Reach == MonsterReach.Line) || a.Reach == MonsterReach.Ring, false, (x, d) => { });
					monsterFilm = null;
					if (recFrame > from) yield return RecHold(0.45f);
					recPaused = true; Time.captureFramerate = 0;
					if (b == null || b.Dead) break;
					filmCuts.WriteLine(from + " " + (recFrame - from) + " " + name + " act" + a.Act);
					if (a.Reach != MonsterReach.None) first = false;
				}
				if (b == null || b.Dead) continue;
				// the spear: twice, and it falls
				yield return EnsureAlive(); b.Brain.OnlyAct = 99;
				for (float w = 0f; w < 6f && b.Brain.Now == MonsterBrain.Doing.Attacks; w += Time.deltaTime) yield return null;
				for (float w = 0f; w < 7f && UnityEngine.Object.FindObjectsOfType<MonsterThing>().Length > 0; w += Time.deltaTime) { KeepAlive(me); yield return null; }
				MonsterStand(me, b, MonsterOpen(b, b.Kind.Length * 0.5f * b.Scale + 1.5f)); FilmFace(me, b); yield return new WaitForSeconds(0.6f);
				int start = recFrame; yield return FilmOn(b);
				Network_Host host = ComponentManager<Network_Host>.Value;
				for (int i = 0; i < 2 && b != null; i++)
				{
					try { me.Animator.SetAnimation(PlayerAnimation.Trigger_ItemHitTrigger, true); } catch (Exception e) { Log("  film: stab: " + e.Message); }
					yield return new WaitForSeconds(0.38f);
					if (b == null || b.Dead) break;
					host.DamageEntity(b.Ai.networkEntity, b.transform, i == 0 ? 10f : 5000f, b.Middle, Vector3.up, EntityType.Player);
					yield return new WaitForSeconds(i == 0 ? 0.85f : b.Kind.Height * b.Scale > 2.4f ? 3.6f : 2.4f); KeepAlive(me);
				}
				recPaused = true; Time.captureFramerate = 0;
				filmCuts.WriteLine(start + " " + (recFrame - start) + " " + name + " spear");
				good++;
			}
			filmBody = null; monsterFilm = null; DynamicIslands.instance.StopCoroutine(body); FilmAll();
			filmCuts.Dispose(); recPaused = false;
			int frames = recFrame; yield return RecStopRoutine();
			third.SetThirdPersonModel(false, true);
			foreach (MonsterBody other in MonsterBody.All) if (other != null && other.Brain != null) other.Brain.OnlyAct = -1;
			if (good == names.Length && frames > 0) Log("PASS: monster film: " + good + " monster(s), " + frames + " frames in " + args[0]); else Fail("monster film: " + good + " of " + names.Length + " monster(s), " + frames + " frames");
		}

		static MonsterBody filmBody;

		/// <summary>Turned to it, but level: in the third person view the whole body tips with the look, and lay flat in the air over a monster close by.</summary>
		static void FilmFace(Network_Player me, MonsterBody b)
		{
			Vector3 at = b.transform.position; at.y = me.CameraTransform.position.y; if (Vector3.ProjectOnPlane(at - me.CameraTransform.position, Vector3.up).magnitude > 0.3f) LookAt(me, at);
		}

		/// <summary>The player seen from outside: turned to the monster all the while, the legs running as fast as it is moved.</summary>
		static IEnumerator FilmBody(Network_Player me)
		{
			Vector3 was = me.FeetPosition, v = Vector3.zero;
			while (true)
			{
				yield return null; // (behind PlayerAnimator's own Update, before the animators run)
				if (me == null) yield break;
				Vector3 now = me.FeetPosition, d = now - was; was = now;
				if (filmBody != null && !filmBody.Dead) FilmFace(me, filmBody);
				Vector3 want = Time.deltaTime > 0f && d.magnitude < 1.5f ? me.transform.InverseTransformDirection(d / Time.deltaTime) : Vector3.zero; want.y = 0f;
				v = Vector3.Lerp(v, Vector3.ClampMagnitude(want, 5f), Mathf.Clamp01(Time.deltaTime * 10f));
				Animator an = me.Animator != null ? me.Animator.anim : null; if (an == null || !an.isActiveAndEnabled) continue;
				foreach (AnimatorControllerParameter p in an.parameters)
					if (p.type == AnimatorControllerParameterType.Float)
					{
						if (p.name == "VelocityX") an.SetFloat(p.name, v.x); else if (p.name == "VelocityZ") an.SetFloat(p.name, v.z);
					}
			}
		}

		/// <summary>The camera on, from the side where the fewest things stand in between, and a moment before the attack begins.</summary>
		static IEnumerator FilmOn(MonsterBody b)
		{
			Network_Player me = RAPI.GetLocalPlayer(); KeepAlive(me);
			// (the animals' walking ground cuts across a hilltop: set down on it the player stood in the slope to the waist, and fell through)
			Vector3 feet = me.FeetPosition; RaycastHit top;
			if (!MonsterWet(b) && Physics.Raycast(new Vector3(feet.x, feet.y + 6f, feet.z), Vector3.down, out top, 12f, 1 << IslandSpawner.TerrainLayer, QueryTriggerInteraction.Ignore) && top.point.y > feet.y + 0.03f)
			{
				Log("  film: the player set " + (top.point.y - feet.y).ToString("F2") + " m up onto the ground"); MonsterStand(me, b, top.point); yield return null; yield return null;
			}
			Vector3 mid = FilmMiddle(b, me), line = Vector3.ProjectOnPlane(me.FeetPosition - b.transform.position, Vector3.up); float apart = line.magnitude; line = line.sqrMagnitude > 0.01f ? line.normalized : b.Holder.forward;
			float size = Mathf.Max(b.Kind.Length, b.Kind.Height) * b.Scale;
			filmFar = FilmDistance(apart, size); filmUp = 0.35f + size * 0.22f + filmFar * 0.1f;
			Renderer[] things = monsterEntry.Root.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.bounds.size.magnitude < 14f && (r.bounds.center - mid).magnitude < filmFar + 6f && !r.transform.IsChildOf(b.transform) && !(r is ParticleSystemRenderer)).ToArray();
			int least = int.MaxValue;
			foreach (float turn in new[] { -78f, -62f, -95f, 78f, 62f, -45f, 95f, 45f })
			{
				Vector3 side = Quaternion.AngleAxis(turn, Vector3.up) * line, p = FilmFrom(b, mid, side); float at; int n = 0;
				foreach (Vector3 look in new[] { b.Middle, me.FeetPosition + Vector3.up, mid })
				{
					var ray = new Ray(p, look - p); float way = (look - p).magnitude; n += things.Count(r => r.bounds.IntersectRay(ray, out at) && at < way - 0.5f);
					RaycastHit h; if (Physics.Linecast(p, look, out h, 1 << IslandSpawner.TerrainLayer)) n += 5;
				}
				if (n < least) { least = n; filmSide = side; } if (n == 0) break;
			}
			FilmAll(); FilmAlone(b);
			filmLook = mid;
			RecPath(t =>
			{
				if (b == null || me == null) return null;
				filmLook = Vector3.Lerp(filmLook, FilmMiddle(b, me), 0.12f);
				// (further off as the two move apart)
				float now = Vector3.ProjectOnPlane(me.FeetPosition - b.transform.position, Vector3.up).magnitude;
				filmFar = Mathf.Lerp(filmFar, FilmDistance(now, size), 0.1f); filmUp = 0.35f + size * 0.22f + filmFar * 0.1f;
				return new Pose(FilmFrom(b, filmLook, filmSide), filmLook);
			});
			// (the fixed clock only while it films: the waits in between at the game's own pace)
			Time.captureFramerate = 30; recPaused = false;
			yield return RecHold(0.5f);
		}

		static float FilmDistance(float apart, float size) { return Mathf.Clamp((apart + size) * 0.62f + 1.5f, 3.9f, 17f); }

		/// <summary>No other monster walks into the picture: those near are not drawn while it films.</summary>
		static readonly List<Renderer> filmHidden = new List<Renderer>();
		static void FilmAlone(MonsterBody b)
		{
			foreach (MonsterBody other in MonsterBody.All)
				if (other != null && other != b && (other.transform.position - b.transform.position).magnitude < 28f)
					foreach (Renderer r in other.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; filmHidden.Add(r); }
		}
		static void FilmAll() { foreach (Renderer r in filmHidden) if (r != null) r.enabled = true; filmHidden.Clear(); }

		static Vector3 FilmMiddle(MonsterBody b, Network_Player me)
		{
			Vector3 chest = me.FeetPosition + Vector3.up * 0.9f, its = b.Middle; return Vector3.Lerp(its, chest, Mathf.Lerp(0.42f, 0.52f, ((chest - its).magnitude - 3f) / 8f));
		}

		static Vector3 FilmFrom(MonsterBody b, Vector3 look, Vector3 side)
		{
			Vector3 p = look + side * filmFar + Vector3.up * filmUp; if (MonsterWet(b)) p.y = Mathf.Min(p.y, -1.2f); else p.y = Mathf.Max(p.y, b.OnGround(p).y + 0.6f); return p; // (a swimmer from under the surface)
		}
	}
}
