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
	/// <summary>The quiet parts of a storyline (its spoiler doc says what each part is). What is logged names nothing on purpose.</summary>
	public static partial class DevTests
	{
		static readonly List<string> quietWrong = new List<string>();
		static void QuietCheck(bool good, string what) { if (!good) quietWrong.Add(what); Log((good ? "  ok: " : "  WRONG: ") + what); }

		[ConsoleCommand(name: "CIQuiet", docs: "Dev, world (host, 'CI ...'): the quiet part that needs no island (see the spoiler doc). [nopics]")]
		public static void QuietCommand(string[] args) { StartTest(QuietAlone(args ?? new string[0])); }

		static IEnumerator QuietAlone(string[] args)
		{
			if (!CvInTestWorld("quiet")) yield break; quietWrong.Clear(); yield return QuietReward(!args.Contains("nopics"));
			if (quietWrong.Count == 0) Log("PASS: quiet part 0"); else Fail("quiet part 0: " + string.Join("; ", quietWrong.ToArray()));
		}

		static MonsterBody QuietOne() { return MonsterBody.All.FirstOrDefault(b => b != null && !b.Dead && b.Kind != null && b.Kind.Stages > 1 && b.isActiveAndEnabled); }

		/// <summary>In a play: quiet &lt;part&gt;.</summary>
		static IEnumerator QuietPart(Network_Player me, string part, Action<bool, string> done)
		{
			quietWrong.Clear(); MonsterClock(1f); yield return EnsureAlive(); me = RAPI.GetLocalPlayer(); string counts = QuietCounts();
			if (part == "0") yield return QuietReward(true);
			else
			{
				for (float w = 0f; w < 25f && (QuietOne() == null || QuietOne().Moves == null); w += 0.25f) { hbProg++; yield return new WaitForSeconds(0.25f); }
				MonsterBody b = QuietOne(); if (b == null || b.Moves == null) { done(false, "nothing there to test"); yield break; }
				if (b.Brain != null) b.Brain.OnlyAct = 99;
				switch (part)
				{
					case "1": yield return QuietBasics(me, b); break;
					case "2": yield return QuietActs(me, b, false); break;
					case "3": yield return QuietActs(me, b, true); break;
					case "4": yield return QuietStages(me, b); break;
					case "5": yield return QuietUnfair(me, b); break;
					case "6": yield return QuietAway(me, b); break;
					case "7": yield return QuietLooks(me, b); break;
				}
				if (b != null && b.Brain != null) b.Brain.OnlyAct = -1;
			}
			MonsterClock(1f); yield return EnsureAlive(); KeepAlive(RAPI.GetLocalPlayer());
			// (everything an attack made is gone again: a long fight must not fill the memory)
			for (float w = 0f; w < 12f && MonsterThing.All.Count > 0; w += Time.deltaTime) { hbProg++; yield return null; } yield return null;
			int things = MonsterThing.All.Count, drawn = Resources.FindObjectsOfTypeAll<Mesh>().Count(x => x.name == "CI_MonsterMark" || x.name == "CI_MonsterRing" || x.name == "CI_Q14Cells"); QuietCheck(things == 0 && drawn == 0, "nothing it made is left: " + things + " things, " + drawn + " meshes");
			Log("  counts before " + counts + ", after " + QuietCounts());
			Log("quiet part " + part + (quietWrong.Count == 0 ? " PASS" : " FAIL")); done(quietWrong.Count == 0, quietWrong.Count == 0 ? "good" : string.Join("; ", quietWrong.ToArray()));
		}

		static string QuietCounts() { return Resources.FindObjectsOfTypeAll<Mesh>().Length + " meshes, " + Resources.FindObjectsOfTypeAll<Material>().Length + " materials, " + Resources.FindObjectsOfTypeAll<Texture>().Length + " textures, " + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20) + " MB + " + (GC.GetTotalMemory(false) >> 20) + " MB"; }
		static Stat_Health QuietHealth(MonsterBody b) { return b.Ai.networkEntity.stat_health; }
		static IEnumerator QuietCalm(Network_Player me, MonsterBody b) { for (float w = 0f; w < 14f && (b.Brain.Now == MonsterBrain.Doing.Attacks || MonsterThing.All.Count > 0); w += Time.deltaTime) { hbProg++; KeepAlive(me); yield return null; } }

		/// <summary>1: it is what it should be, and in no list.</summary>
		static IEnumerator QuietBasics(Network_Player me, MonsterBody b)
		{
			Stat_Health h = QuietHealth(b); CreatureSpawnPoint p = CreatureSpawner.SpotOf(b.Ai);
			QuietCheck(Mathf.Abs(h.Max - b.Kind.Health) < 1f && h.Value > h.Max - 1f, "its health: " + h.Value.ToString("0") + "/" + h.Max.ToString("0")); QuietCheck(Q14.ByHealth(b) == 1 && b.Stage == 1, "in its first stage");
			QuietCheck(Mathf.Abs(b.Scale - 1.75f) < 0.05f, "its size " + b.Scale.ToString("0.00")); QuietCheck(p != null, "its spot is known");
			QuietCheck(b.Moves.Acts.Length == b.Kind.Attacks.Length && b.Kind.Attacks.All(a => a.Act < b.Moves.Acts.Length), "a movement for each of its " + b.Kind.Attacks.Length + " attacks");
			foreach (MonsterKind k in MonsterKinds.Quiet) { ContentCatalog.CreatureKind c = ContentCatalog.CreatureOf("Creature_" + k.Name); QuietCheck(c != null && c.Monster == k, "it can be placed"); QuietCheck(!MonsterKinds.All.Contains(k), "not with the others"); QuietCheck(PlaceableCatalog.IsHidden("Creature_" + k.Name), "not in the editor's list"); }
			foreach (string prop in new[] { "PropQ14Tower", "PropQ14Pawn" }) { MonsterLooks.Want(prop); for (float w = 0f; w < 15f && !MonsterLooks.Want(prop).Ready && !MonsterLooks.Want(prop).Failed; w += Time.deltaTime) yield return null; QuietCheck(MonsterLooks.Want(prop).Ready, "a thing of its loads"); }
		}

		/// <summary>2: every attack reaches one who stands still. 3: and misses one who does what can be seen to be right, each time.</summary>
		static IEnumerator QuietActs(Network_Player me, MonsterBody b, bool dodge)
		{
			foreach (MonsterAttack a in b.Kind.Attacks)
			{
				int hit = 0, tries = dodge ? 4 : 1; float most = 0f; string where = "";
				for (int i = 0; i < tries && b != null && !b.Dead; i++)
				{
					hbProg++; yield return QuietCalm(me, b); yield return EnsureAlive();
					float far = a.Blind ? 9f : Mathf.Clamp(Mathf.Lerp(a.From, Mathf.Min(a.To, 8f), 0.55f), 1.9f, 8f) * b.Scale; Vector3 feet = QuietFloor(b, far, i); MonsterStand(me, b, feet); LookAt(me, b.Middle);
					for (float w = 0f; w < 4f && Vector3.Angle(b.Holder.forward, Vector3.ProjectOnPlane(me.FeetPosition - b.transform.position, Vector3.up)) > 12f; w += Time.deltaTime) { KeepAlive(me); yield return null; }
					int landed = b.Landed; if (!b.Brain.Force(a.Act)) { QuietCheck(false, "attack " + a.Act + " doesn't begin"); break; }
					float t0 = Time.time, all = b.Moves.Acts[a.Act].Length / b.Slow + (a.Reach == MonsterReach.Cells ? 0.5f : 2.4f); bool hopped = false; float hopAt = -9f;
					while (Time.time - t0 < all && b != null && !b.Dead)
					{
						yield return null; hbProg++; KeepAlive(me); if (b.Landed > landed) { landed = b.Landed; hit++; most = Mathf.Max(most, MonsterFx.LastDamage); where += " " + (Time.time - t0).ToString("0.00"); if (!dodge && a.Reach != MonsterReach.Cells) break; }
						if (!dodge) continue;
						bool hop; Vector3 go = QuietGo(b, me, out hop); if (hop && Time.time - hopAt > 0.7f) { hopAt = Time.time; hopped = true; me.PersonController.SetExternalVelocity(Vector3.up * me.PersonController.jumpSpeed, 0.1f); }
						if (go != Vector3.zero && me.PersonController.controller.enabled) me.PersonController.controller.Move(go * 4.6f * Time.deltaTime);
					}
					if (dodge && (a.Act == 8 || a.Act == 9) && !hopped) QuietCheck(false, "attack " + a.Act + ": no wave came");
				}
				if (b == null || b.Dead) { QuietCheck(false, "it is gone"); yield break; }
				if (dodge) QuietCheck(hit <= (a.Reach == MonsterReach.Line || b.Moves.Acts[a.Act].Hits.Length > 1 ? 1 : 0), "attack " + a.Act + ": " + hit + " hits in " + tries + " tries on one who gets out of its way" + (where.Length > 0 ? " (at" + where + " s)" : ""));
				else QuietCheck(hit > 0 && most >= a.Damage * 0.9f && most <= 60f, "attack " + a.Act + " reaches one who stands still: " + hit + ", " + most.ToString("0"));
				Agentless(b);
			}
			QuietCheck(Q14Row.Made > 0 && Q14Rain.Made > 0 && Q14Cells.Made > 0, "its three own attacks were made: " + Q14Row.Made + " " + Q14Rain.Made + " " + Q14Cells.Made);
		}
		/// <summary>Back in the middle of its ground between two tries.</summary>
		static void Agentless(MonsterBody b) { var g = b.Ai.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>(); if (g != null && g.enabled && g.isOnNavMesh) g.Warp(b.Brain.Home); }

		/// <summary>A place on its floor so far from it, with no piece of stone on it.</summary>
		static Vector3 QuietFloor(MonsterBody b, float far, int turn)
		{
			Vector3 at = b.transform.position, mid = b.Brain.Home;
			for (float shrink = 1f; shrink > 0.3f; shrink -= 0.15f) for (int i = 0; i < 16; i++)
			{
				Vector3 p = at + Quaternion.Euler(0f, 90f + (i % 2 == 0 ? 1f : -1f) * 22f * ((i + 1) / 2) + 15f * turn, 0f) * (b.Spin()) * far * shrink; float y;
				if (Q14.Floor(mid, p, 4f, 0.4f, out y) && Mathf.Abs(y - at.y) < 0.3f && QuietRoom(p, 1.2f)) { p.y = y; return p; }
			}
			return at + (mid - at).normalized * far;
		}
		static Vector3 Spin(this MonsterBody b) { CreatureSpawnPoint p = CreatureSpawner.SpotOf(b.Ai); return p != null ? Quaternion.Euler(0f, -90f, 0f) * Vector3.ProjectOnPlane(p.transform.forward, Vector3.up).normalized : Vector3.forward; }
		static bool QuietRoom(Vector3 p, float r) { foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right }) { float y; if (!MonsterThing.Found(p + d * r, 4f, 0.5f, out y) || Mathf.Abs(y - p.y) > 0.6f) return false; } return true; }

		static float quietSaw; static int quietAct = -1; static float quietStart;
		/// <summary>
		/// What a player who knows it does now: away from under what falls, off the squares that are lit, out of a row's line, back from its staff,
		/// over a wave - a third of a second after it can be seen, and never over the edge. Zero: nothing to get away from.
		/// </summary>
		static Vector3 QuietGo(MonsterBody b, Network_Player me, out bool hop)
		{
			hop = false; if (b == null || b.Dead || b.Moves == null) return Vector3.zero; Vector3 feet = me.FeetPosition, d = Flat(feet - b.transform.position), go = Vector3.zero; float s = b.Scale;
			float lead = 0.13f + 1.3f * Mathf.Clamp(Time.smoothDeltaTime, 0.016f, 0.2f);
			foreach (MonsterRing r in MonsterThing.All.OfType<MonsterRing>()) { float far = Flat(feet - r.transform.position).magnitude - r.Front; if (far > 0.1f && far < r.Fast * lead) hop = true; }
			foreach (Q14Rain r in MonsterThing.All.OfType<Q14Rain>()) { Vector3 away; if (r.Threat(feet, out away)) go += away; }
			Q14Cells c = Q14Cells.Last; if (c != null && c.Since > 0.33f && c.Lit >= 0) { Vector3 away; if (c.Threat(feet, out away)) go = away; }
			if (b.Act >= 0 && b.Act < b.Kind.Attacks.Length)
			{
				if (b.Act != quietAct || b.ActStart != quietStart) { quietAct = b.Act; quietStart = b.ActStart; quietSaw = Time.time; }
				MonsterAttack a = b.Kind.Attacks[b.Act]; float[] hits = b.Moves.Acts[b.Act].Hits; float t = b.ActTime, seen = (Time.time - quietSaw);
				// (near it the wave is there at once: a player jumps as the blow falls)
				if (a.Reach == MonsterReach.Ring || a.Reach == MonsterReach.Landing) foreach (float h in hits) { Vector3 from = a.Reach == MonsterReach.Landing ? b.ActTarget : b.transform.position + b.Holder.forward * 0.9f * s; float there = (h - t) / b.Slow + Mathf.Max(0f, Flat(feet - from).magnitude - (a.Reach == MonsterReach.Landing ? a.Radius * s + 0.5f : 0.5f * s) - 0.5f) / Q14.WaveFast(s); if (h > t && there < lead) hop = true; }
				if ((a.Reach == MonsterReach.Spot || a.Reach == MonsterReach.Arc) && seen > 0.35f && t < hits[hits.Length - 1] + 0.05f && d.magnitude < (a.Reach == MonsterReach.Arc ? a.Radius : a.Ahead + a.Radius) * s + 0.9f) go = d.normalized;
				if (a.Reach == MonsterReach.Landing && t > a.GoFrom - a.Early + 0.2f && t < hits[0] + 0.05f) { Vector3 e = Flat(feet - b.ActTarget); if (e.magnitude < a.Radius * s + 0.8f) go = e.magnitude > 0.2f ? e.normalized : Vector3.Cross(Vector3.up, d).normalized; }
				if (a.Reach == MonsterReach.Line && t > hits[0] - a.Locks + 0.2f && t < hits[0] + 1.4f)
				{
					Vector3 w = Flat(b.ActTarget - b.transform.position).normalized; float best = 99f; for (int i = 0; i < a.Rays; i++) { Vector3 r = Q14.Ray(w, a, i); float along = Vector3.Dot(d, r); if (along < 0f) continue; Vector3 off = d - r * along; if (off.magnitude < a.Radius * s + 0.9f && off.magnitude < best) { best = off.magnitude; go = off.magnitude > 0.1f ? off.normalized : Vector3.Cross(Vector3.up, r); } }
				}
			}
			if (go == Vector3.zero) return go; go = Flat(go).normalized;
			foreach (float turn in new[] { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 160f, -160f }) { Vector3 w = Quaternion.Euler(0f, turn, 0f) * go; float y, y2; if (MonsterThing.Found(feet + w * 1.1f, 2f, 1f, out y) && Mathf.Abs(y - feet.y) < 0.6f && MonsterThing.Found(feet + w * 0.6f, 2f, 1f, out y2) && Mathf.Abs(y2 - feet.y) < 0.6f) return w; }
			return Vector3.zero;
		}

		/// <summary>4: its stages come with its health, each is shown, changes what it does, and goes back with the health.</summary>
		static IEnumerator QuietStages(Network_Player me, MonsterBody b)
		{
			Stat_Health h = QuietHealth(b); MonsterBrain brain = b.Brain; brain.OnlyAct = -1;
			var did = new List<int>[4]; for (int st = 1; st <= 3; st++)
			{
				yield return EnsureAlive(); MonsterStand(me, b, QuietFloor(b, 7f, st)); int nine = brain.Attacked[9]; int[] was = (int[])brain.Attacked.Clone();
				h.Value = h.Max * (st == 1 ? 1f : st == 2 ? 0.6f : 0.3f); yield return new WaitForSeconds(0.3f); for (float w = 0f; w < 3f && b.Stage != st; w += Time.deltaTime) { KeepAlive(me); yield return null; }
				QuietCheck(b.Stage == st, "stage " + st + " at " + (h.Value / h.Max * 100f).ToString("0") + "% health (" + b.Stage + ")"); if (st > 1) { for (float w = 0f; w < 2f && brain.Attacked[9] == nine; w += Time.deltaTime) { KeepAlive(me); yield return null; } QuietCheck(brain.Attacked[9] == nine + 1, "it shows that it changed, once"); QuietCheck(b.Moves.Stage == st, "and looks it"); if (st == 2) { yield return new WaitForSeconds(1.9f); yield return QuietShot(b, "stage2"); } else { yield return new WaitForSeconds(1.9f); yield return QuietShot(b, "stage3"); } }
				Func<int> kinds = () => b == null ? 9 : b.Kind.Attacks.Count(a => a.Weight > 0f && brain.Attacked[a.Act] > was[a.Act]); float since = Time.time; while (Time.time - since < 50f || Time.time - since < 90f && kinds() < 3) { yield return null; hbProg++; KeepAlive(me); if (b == null || b.Dead) { QuietCheck(false, "it is gone"); yield break; } h.Value = h.Max * (st == 1 ? 1f : st == 2 ? 0.6f : 0.3f); bool hop; Vector3 go = QuietGo(b, me, out hop); if (go == Vector3.zero && Time.time % 6f > 4f) go = Flat(b.transform.position - me.FeetPosition).magnitude > 5f ? Flat(b.transform.position - me.FeetPosition).normalized : Vector3.zero; if (go != Vector3.zero && me.PersonController.controller.enabled) me.PersonController.controller.Move(go * 4.5f * Time.deltaTime); float y; if (!Q14.Floor(b.Brain.Home, b.transform.position, 1f, 1f, out y)) { QuietCheck(false, "it left its floor"); break; } if (me.FeetPosition.y < b.Brain.Home.y - 1f) MonsterStand(me, b, QuietFloor(b, 7f, 0)); }
				did[st] = b.Kind.Attacks.Where(a => a.Weight > 0f && brain.Attacked[a.Act] > was[a.Act]).Select(a => a.Act).ToList();
				QuietCheck(did[st].Count >= 3, "stage " + st + ": " + did[st].Count + " different attacks (" + string.Join(" ", did[st].Select(x => x + "x" + (brain.Attacked[x] - was[x])).ToArray()) + ") in " + (Time.time - since).ToString("0") + " s"); QuietCheck(did[st].All(x => b.Kind.Attacks[x].Stage <= st && b.Kind.Attacks[x].StageTo >= st), "only those of this stage");
			}
			QuietCheck(did[2].Concat(did[3]).Any(x => !did[1].Contains(x)), "later ones have attacks the first hasn't"); h.Value = h.Max; yield return new WaitForSeconds(1f); QuietCheck(b.Stage == 1, "whole again: the first stage"); brain.OnlyAct = 99; yield return QuietCalm(me, b);
		}

		/// <summary>5: nothing counts from the raft, the water or far away; one it can't get at is found all the same; two are harder to win with than one.</summary>
		static IEnumerator QuietUnfair(Network_Player me, MonsterBody b)
		{
			MonsterStand(me, b, QuietFloor(b, 6f, 0)); yield return new WaitForSeconds(0.5f); QuietCheck(Mathf.Abs(b.Takes(10f, b.Middle) - 10f) < 0.01f, "a hit from near counts");
			Vector3 stood = me.transform.position; PlayerMove.To(me, b.transform.position + Vector3.up * 2f + b.Holder.forward * (Q14.Near + 4f), ControllerType.Ground); QuietCheck(b.Takes(10f, b.Middle) == 0f, "one from very far doesn't");
			PlayerMove.To(me, stood + Vector3.down * 1f, ControllerType.Water); QuietCheck(b.Takes(10f, b.Middle) == 0f, "one out of the water doesn't"); PlayerMove.To(me, stood, ControllerType.Ground); yield return new WaitForSeconds(0.5f);
			// (up on something it can't come to: in its first stage what falls from above comes too, and finds one who stays there)
			Vector3 top = Vector3.zero; for (float r = 4f; r < 26f && top == Vector3.zero; r += 0.5f) for (int i = 0; i < 48; i++) { Vector3 p = b.Brain.Home + Quaternion.Euler(0f, i * 7.5f, 0f) * Vector3.forward * r; float y; if (MonsterThing.Found(p, 6f, 0.3f, out y) && y > b.Brain.Home.y + 1.6f && y < b.Brain.Home.y + 3.4f) { p.y = y; top = p; break; } }
			if (top == Vector3.zero) { QuietCheck(false, "nothing to stand on there"); yield break; }
			MonsterStand(me, b, top); b.Brain.OnlyAct = -1; int rain = b.Brain.Attacked[5], landed = b.Landed; float t0 = Time.time; for (; Time.time - t0 < 45f && (b.Brain.Attacked[5] == rain || b.Landed == landed); ) { yield return null; hbProg++; KeepAlive(me); if (me.FeetPosition.y < top.y - 0.8f) MonsterStand(me, b, top); }
			QuietCheck(b.Stage == 1 && b.Brain.Attacked[5] > rain, "up there it finds the player another way (after " + (Time.time - t0).ToString("0") + " s)"); QuietCheck(b.Landed > landed, "and hits one who stays"); float g; QuietCheck(Q14.Floor(b.Brain.Home, b.transform.position, 1f, 1f, out g), "it is still on its floor"); b.Brain.OnlyAct = 99; yield return QuietCalm(me, b);
		}

		/// <summary>6: everybody away: it is whole again in its first stage, at home, and alone.</summary>
		static IEnumerator QuietAway(Network_Player me, MonsterBody b)
		{
			b.Brain.OnlyAct = -1; Stat_Health h = QuietHealth(b); CreatureSpawnPoint p = CreatureSpawner.SpotOf(b.Ai); MonsterStand(me, b, QuietFloor(b, 7f, 0)); h.Value = h.Max * 0.3f; for (float w = 0f; w < 8f && b.Stage != 3; w += Time.deltaTime) { KeepAlive(me); yield return null; } QuietCheck(b.Stage == 3, "hurt"); yield return new WaitForSeconds(2f);
			Vector3 back = me.transform.position; for (float w = 0f; w < 27f; w += Time.deltaTime) { KeepAlive(me); PlayerMove.To(me, b.Brain.Home + b.Holder.right * 0f + Vector3.up * 30f + Vector3.forward * 45f, ControllerType.Water); hbProg++; yield return null; }
			QuietCheck(h.Value > h.Max - 1f, "left alone it is whole again: " + h.Value.ToString("0")); QuietCheck(b.Stage == 1, "in its first stage"); QuietCheck(CreatureSpawner.SummonedAlive(p) == 0, "those it called are gone"); QuietCheck(Flat(b.transform.position - b.Brain.Home).magnitude < 10.5f, "back in its place (it strolls up to 9 m round it): " + Flat(b.transform.position - b.Brain.Home).magnitude.ToString("0.0") + " m");
			PlayerMove.To(me, back, ControllerType.Ground); yield return new WaitForSeconds(1f); QuietCheck(!b.Dead, "and there");
		}

		static IEnumerator QuietShot(MonsterBody b, string name, float far = 8.5f, float turn = 25f)
		{
			Vector3 from = b.transform.position + Quaternion.Euler(0f, turn, 0f) * b.Holder.forward * far + Vector3.up * 2.6f; MonsterClock(0.01f); yield return PlayPicture("quiet_" + name, from, b.Middle, 0f); MonsterClock(1f);
		}

		/// <summary>7: pictures of it, from all sides and in each of its attacks (only for who reads the spoiler doc).</summary>
		static IEnumerator QuietLooks(Network_Player me, MonsterBody b)
		{
			MonsterStand(me, b, QuietFloor(b, 7f, 0)); yield return new WaitForSeconds(1f); for (int i = 0; i < 4; i++) yield return QuietShot(b, "side" + i, 8.5f, 90f * i + 15f);
			foreach (MonsterAttack a in b.Kind.Attacks)
			{
				yield return QuietCalm(me, b); yield return EnsureAlive(); MonsterStand(me, b, QuietFloor(b, Mathf.Clamp(a.To, 3f, 5f) * b.Scale, 0)); yield return new WaitForSeconds(0.8f); if (!b.Brain.Force(a.Act)) continue; float hit = b.Moves.Acts[a.Act].Hits[0];
				while (b.Act == a.Act && b.ActTime < hit - 0.1f) { KeepAlive(me); yield return null; } yield return QuietShot(b, "act" + a.Act + "a", 11f, 40f); float t0 = Time.time, more = a.Reach == MonsterReach.Cells ? 1.0f : a.Reach == MonsterReach.Rain ? 1.3f : 0.55f; while (Time.time - t0 < more) { KeepAlive(me); yield return null; } yield return QuietShot(b, "act" + a.Act + "b", a.Reach == MonsterReach.Cells || a.Reach == MonsterReach.Rain ? 17f : 12f, 40f);
			}
			yield return QuietCalm(me, b); QuietCheck(true, "pictures taken");
		}

		/// <summary>0: the keepsake: an item with a picture and a model, in no list, given once, kept when there is no room, stands on the raft and comes back.</summary>
		static IEnumerator QuietReward(bool pics)
		{
			Network_Player me = RAPI.GetLocalPlayer(); ExtraUpgrades.Upgrade u = QuietThings.Items[0]; string n = u.Name; PlayerInventory bag = me.Inventory;
			QuietCheck(u.Item != null && u.Item.UniqueIndex == u.Index && u.Item.settings_Inventory.Sprite != null && u.Item.settings_buildable != null, "an item with a picture and a block (" + u.Index + ")"); if (u.Item == null) yield break;
			QuietCheck(QuietThings.Hidden(u.Item) && !ShopGoods.Goods.Any(g => g.Item == n) && !ContentCatalog.LootPresets.Any(p => p.Value.Any(v => v.StartsWith(n, StringComparison.Ordinal))) && !Trophies.All.Any(t => t.Name == n), "in no list, shop or chest");
			QuietCheck(u.Item.settings_recipe == null || !u.Item.settings_recipe.Learned, "it can't be made");
			if (bag.GetItemCount(n) > 0) bag.RemoveItem(n, bag.GetItemCount(n)); yield return null;
			var give = new[] { new KeyValuePair<string, int>(n, 1) }; TriggerZone.Give(give); QuietCheck(bag.GetItemCount(n) == 1 && QuietThings.Waiting == 0, "given, into the bag"); bag.RemoveItem(n, 1); yield return null;
			// (a full bag: nothing falls on the ground, it waits; then room for one)
			List<Slot> filled = bag.allSlots.Where(s => s != null && s.IsEmpty && s.active && s.slotType != SlotType.Equipment).ToList(); foreach (Slot s in filled) s.SetItem(ItemManager.GetItemByName("Hammer"), 1); yield return null; int lying = UnityEngine.Object.FindObjectsOfType<PickupItem_Networked>().Length;
			TriggerZone.Give(give); yield return new WaitForSeconds(3f); QuietCheck(bag.GetItemCount(n) == 0 && QuietThings.Waiting == 1, "no room: it waits (" + bag.GetItemCount(n) + ", " + QuietThings.Waiting + ")"); QuietCheck(UnityEngine.Object.FindObjectsOfType<PickupItem_Networked>().Length <= lying, "and lies nowhere");
			QuestRewards.Forget(); QuietCheck(QuietThings.Waiting == 1, "it waits after the file was read again too");
			foreach (Slot s in filled.Skip(filled.Count - 1)) s.Reset(); yield return new WaitForSeconds(3.5f); QuietCheck(bag.GetItemCount(n) == 1 && QuietThings.Waiting == 0, "room: there it is, once"); foreach (Slot s in filled) if (s.HasValidItemInstance() && s.itemInstance.UniqueName == "Hammer") s.Reset();
			if (!Raft_Network.IsHost) yield break; Vector3 deck = Vector3.zero; yield return AquaDeck(me, v => deck = v); if (deck == Vector3.zero) { QuietCheck(false, "a deck"); yield break; }
			Block b = me.BlockCreator.CreateBlockCheat(u.Item, deck + new Vector3(1.5f, 0f, 1.5f), new Vector3(0f, 90f, 0f), DPS.Floor, -1); QuietCheck(b != null, "it stands on the raft"); if (b == null) yield break;
			TrophyModel m = null; for (float w = 0f; w < 12f && (m == null || m.Shown == null); w += 0.25f) { m = b.GetComponentInChildren<TrophyModel>(); yield return new WaitForSeconds(0.25f); } QuietCheck(m != null && m.Shown != null && m.Shown.Any(r => r.enabled && r.bounds.size.y > 0.3f), "with its own model");
			if (pics) { Vector3 at = b.transform.position; foreach (int i in new[] { 0, 1, 2 }) yield return PlayPicture("quiet_kept" + i, at + Quaternion.Euler(0f, 120f * i, 0f) * new Vector3(0f, 0.75f, 1.25f), at + Vector3.up * 0.22f, 0f); }
			yield return ProtPickUp(me, b, n);
		}
		/// <summary>Taken off the raft as a player does: the block goes, and the item is there to take again.</summary>
		static IEnumerator ProtPickUp(Network_Player me, Block b, string n)
		{
			int had = me.Inventory.GetItemCount(n); QuietCheck(b.buildableItem != null && b.buildableItem.UniqueName == n, "its block is that item"); BlockCreator.RemoveBlockNetwork(b, me, true); yield return new WaitForSeconds(1.5f);
			QuietCheck(b == null || !b.gameObject.activeInHierarchy, "taken off the raft"); Log("  bag: " + had + " -> " + me.Inventory.GetItemCount(n)); int now = me.Inventory.GetItemCount(n); if (now > 0) me.Inventory.RemoveItem(n, now);
		}
	}
}
