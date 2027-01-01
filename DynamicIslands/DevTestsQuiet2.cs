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
	/// <summary>The quiet part with two players: what one of them has to see, feel and get of what the other's machine decides. What is logged names nothing.</summary>
	public static partial class DevTests
	{
		const string QuietIsland = "Quiet Floor", QuietKept = "DI_KeepThree";

		[ConsoleCommand(name: "CIMPQuiet", docs: "Dev, two players in a world 'CI ...' (the recipe quiet_floor built on the host first): 'CIMPQuiet host' on the host, within two minutes 'CIMPQuiet guest' on the joined one. About 5 minutes; each logs its own PASS or FAIL")]
		public static void MpQuietCommand(string[] args) { bool host = args != null && args.Contains("host"); StartTest(host ? MpQuietHost() : MpQuietGuest()); }

		/// <summary>Where the joined one stands for an attack (both machines reckon it the same way).</summary>
		static float MpQuietFar(MonsterBody b, MonsterAttack a) { return (a.Blind ? 5f : a.Act == 9 ? 2.5f : Mathf.Clamp(Mathf.Lerp(a.From, Mathf.Min(a.To, 8f), 0.55f), 1.9f, 8f)) * b.Scale; }
		static void MpQuietStand(Network_Player me, MonsterBody b, float far, float turn)
		{
			Vector3 p = b.transform.position + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far; float y; if (MonsterThing.Found(p, 4f, 3f, out y)) p.y = y; MonsterStand(me, b, p); LookAt(me, b.Middle);
		}
		static int MpQuietHas(Network_Player me) { return me.Inventory.GetItemCount(QuietKept); }

		static IEnumerator MpQuietHost()
		{
			if (!CvInTestWorld("quiet, two players") || !Raft_Network.IsHost) { Fail("quiet, two players: 'host' on the host, in a test world"); yield break; }
			quietWrong.Clear(); yield return EnsureAlive(); Network_Player me = RAPI.GetLocalPlayer(), other = null;
			for (float w = 0f; w < 120f && other == null; w += 0.5f) { other = Players.All.FirstOrDefault(p => p != null && p != me); if (other == null) { hbProg++; yield return new WaitForSeconds(0.5f); } }
			if (other == null) { Fail("quiet, two players: nobody joined"); yield break; }
			bool there = false; yield return MonsterMeadow(QuietIsland, x => there = x); if (!there) yield break;
			PlayerMove.To(me, monsterEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).First().transform.position + new Vector3(0f, 2f, -22f), ControllerType.Ground); KeepAlive(me); me.Inventory.RemoveItem(QuietKept, MpQuietHas(me));
			for (float w = 0f; w < 40f && (QuietOne() == null || QuietOne().Moves == null); w += 0.25f) { hbProg++; KeepAlive(me); yield return new WaitForSeconds(0.25f); }
			MonsterBody b = QuietOne(); if (b == null || b.Moves == null) { Fail("quiet, two players: nothing there to test"); yield break; }
			b.Brain.OnlyAct = 99; Stat_Health h = QuietHealth(b); Log("quiet, two players: now 'CIMPQuiet guest' on the other"); int landed = b.Landed, missed = 0;
			foreach (MonsterAttack a in b.Kind.Attacks)
			{
				// (until the other stands where this one reaches, and it has turned to them)
				float want = MpQuietFar(b, a), still = 0f, limit = a.Act == 0 ? 150f : 40f;
				for (float w = 0f; w < limit && still < 1.2f; w += Time.deltaTime)
				{
					hbProg++; KeepAlive(me); yield return null; if (b == null || b.Dead) break; Vector3 d = Vector3.ProjectOnPlane(other.FeetPosition - b.transform.position, Vector3.up);
					still = Mathf.Abs(d.magnitude - want) < 1.2f && Vector3.Angle(b.Holder.forward, d) < 14f && b.Brain.Target == other ? still + Time.deltaTime : 0f;
				}
				if (b == null || b.Dead) { QuietCheck(false, "it is gone"); break; }
				if (still < 1.2f) { missed++; Log("  (attack " + a.Act + ": the other one isn't in place: " + Flat(other.FeetPosition - b.transform.position).magnitude.ToString("0.0") + " m, wanted " + want.ToString("0.0") + ")"); }
				if (!b.Brain.Force(a.Act)) QuietCheck(false, "attack " + a.Act + " doesn't begin");
				float all = b.Moves.Acts[a.Act].Length / b.Slow + 2.6f; for (float w = 0f; w < all; w += Time.deltaTime) { hbProg++; KeepAlive(me); yield return null; } Agentless(b);
			}
			QuietCheck(missed == 0, "the other one stood in place for each attack"); if (b == null || b.Dead) { MpQuietEnd("host", me); yield break; }
			QuietCheck(b.Landed == landed, "none of them hit this player, 22 m away (" + (b.Landed - landed) + ")");
			// the other one's blow: 100, a little less because there are two
			float full = h.Max, each = 100f / (1f + Q14.MorePlayers); for (float w = 0f; w < 60f && h.Value > full - 1f; w += 0.1f) { hbProg++; KeepAlive(me); yield return new WaitForSeconds(0.1f); }
			float took = full - h.Value; QuietCheck(Mathf.Abs(took - each) < 2f, "the other one's blow of 100 took " + took.ToString("0.0") + " (wanted " + each.ToString("0.0") + ")");
			for (float w = 0f; w < 7f; w += 0.1f) { hbProg++; KeepAlive(me); yield return new WaitForSeconds(0.1f); } QuietCheck(Mathf.Abs(full - h.Value - took) < 0.6f, "the one from far away took nothing (" + (full - h.Value - took).ToString("0.0") + ")");
			foreach (float part in new[] { 0.6f, 0.3f, 1f })
			{
				h.Value = full * part; int stage = part > 0.9f ? 1 : part > 0.5f ? 2 : 3; for (float w = 0f; w < 4f && b.Stage != stage; w += Time.deltaTime) yield return null; QuietCheck(b.Stage == stage, "stage " + stage); if (part > 0.9f) MonsterNet.Tell(b);
				for (float w = 0f; w < 9f; w += Time.deltaTime) { hbProg++; KeepAlive(me); yield return null; }
			}
			// the other one wins: both get it
			for (float w = 0f; w < 60f && b != null && !b.Dead; w += 0.1f) { hbProg++; KeepAlive(me); yield return new WaitForSeconds(0.1f); } QuietCheck(b == null || b.Dead, "the other one won");
			for (float w = 0f; w < 25f && MpQuietHas(me) < 1; w += 0.25f) { hbProg++; yield return new WaitForSeconds(0.25f); } yield return new WaitForSeconds(3f); QuietCheck(MpQuietHas(me) == 1, "what is kept came to this player, once (" + MpQuietHas(me) + ")");
			MpQuietEnd("host", me);
		}

		static IEnumerator MpQuietGuest()
		{
			if (Raft_Network.IsHost) { Fail("quiet, two players: 'guest' on the joined player"); yield break; }
			quietWrong.Clear(); yield return EnsureAlive(); bool there = false; yield return MonsterMeadow(QuietIsland, x => there = x); if (!there) { Fail("quiet, two players: no island here (run 'host' first)"); yield break; }
			Network_Player me = RAPI.GetLocalPlayer(); Network_Host host = ComponentManager<Network_Host>.Value; yield return MonsterGoSpot(me, MonsterKinds.Quiet[0]);
			for (float w = 0f; w < 40f && (QuietOne() == null || QuietOne().Moves == null || QuietOne().Skin == null); w += 0.25f) { hbProg++; KeepAlive(me); yield return new WaitForSeconds(0.25f); }
			MonsterBody b = QuietOne(); if (b == null || b.Moves == null) { Fail("quiet, two players: nothing to see here"); yield break; }
			Stat_Health h = QuietHealth(b); QuietCheck(Mathf.Abs(b.Scale - 1.75f) < 0.05f && b.Stage == 1 && Mathf.Abs(h.Max - b.Kind.Health) < 1f, "it is here: size " + b.Scale.ToString("0.00") + ", stage " + b.Stage + ", health " + h.Value.ToString("0") + "/" + h.Max.ToString("0"));
			int rows = Q14Row.Made, rain = Q14Rain.Made, cells = Q14Cells.Made, n = 0;
			foreach (MonsterAttack a in b.Kind.Attacks)
			{
				float far = MpQuietFar(b, a), turn = 35f * n++; int landed = b.Landed; MpQuietStand(me, b, far, turn); bool seen = false; float start = -1f, aim = 0f, most = 0f;
				for (float w = 0f; w < 60f && b != null && !b.Dead; w += Time.deltaTime)
				{
					hbProg++; KeepAlive(me); yield return null; if (b == null) break;
					if (!seen && Mathf.Abs(Flat(me.FeetPosition - b.transform.position).magnitude - far) > 1f) MpQuietStand(me, b, far, turn);
					if (!seen && b.Act == a.Act) { seen = true; start = Time.time; } if (seen) aim = Mathf.Max(aim, Flat(b.ActTarget - b.transform.position).magnitude);
					if (b.Landed > landed) { landed = b.Landed; most = Mathf.Max(most, MonsterFx.LastDamage); }
					if (seen && Time.time - start > b.Moves.Acts[a.Act].Length / b.Slow + 2.2f) break;
				}
				if (b == null || b.Dead) { QuietCheck(false, "it is gone"); MpQuietEnd("guest", me); yield break; }
				QuietCheck(seen, "attack " + a.Act + " seen here"); if (seen) QuietCheck(most >= a.Damage * 0.9f && most <= 60f, "attack " + a.Act + " reaches this player who stands still: " + most.ToString("0"));
			}
			QuietCheck(Q14Row.Made > rows && Q14Rain.Made > rain && Q14Cells.Made > cells, "what its attacks make was made here too");
			for (float w = 0f; w < 12f && MonsterThing.All.Count > 0; w += Time.deltaTime) yield return null; QuietCheck(MonsterThing.All.Count == 0, "and is gone again (" + MonsterThing.All.Count + ")");
			// a blow from near, and one from too far
			MpQuietStand(me, b, 6f, 0f); yield return new WaitForSeconds(1.5f); host.DamageEntity(b.Ai.networkEntity, b.transform, 100f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(3f); KeepAlive(me);
			MpQuietStand(me, b, Q14.Near + 5f, 0f); yield return new WaitForSeconds(0.5f); host.DamageEntity(b.Ai.networkEntity, b.transform, 100f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(1f); MpQuietStand(me, b, 10f, 0f);
			foreach (int stage in new[] { 2, 3, 1 }) { for (float w = 0f; w < 40f && b != null && b.Stage != stage; w += Time.deltaTime) { hbProg++; KeepAlive(me); yield return null; } QuietCheck(b != null && b.Stage == stage, "stage " + stage + " seen here"); yield return null; if (b != null) QuietCheck(b.Moves.Stage == stage, "and looks it"); }
			yield return new WaitForSeconds(2f); QuietCheck(h.Value > h.Max - 1f, "whole again here too: " + h.Value.ToString("0"));
			// the last blow, with no room in the bag: what is kept waits, and comes when there is some
			me.Inventory.RemoveItem(QuietKept, MpQuietHas(me)); List<Slot> bag = me.Inventory.allSlots.Where(s => s != null && s.active && s.slotType != SlotType.Equipment).ToList(); Item_Base plank = ItemManager.GetItemByName("Plank"); foreach (Slot s in bag) s.SetItem(new ItemInstance(plank, plank.settings_Inventory.StackSize, plank.MaxUses));
			MpQuietStand(me, b, 6f, 0f); yield return new WaitForSeconds(1f); for (int i = 0; i < 3 && b != null && !b.Dead; i++) { host.DamageEntity(b.Ai.networkEntity, b.transform, 5000f, b.Middle, Vector3.up, EntityType.Player); yield return new WaitForSeconds(2f); } QuietCheck(b == null || b.Dead, "beaten, seen here");
			for (float w = 0f; w < 25f && QuietThings.Waiting < 1; w += 0.25f) { hbProg++; KeepAlive(me); yield return new WaitForSeconds(0.25f); } QuietCheck(QuietThings.Waiting == 1 && MpQuietHas(me) == 0, "no room: what is kept waits (" + QuietThings.Waiting + ", " + MpQuietHas(me) + ")");
			foreach (Slot s in bag) s.Reset(); for (float w = 0f; w < 12f && MpQuietHas(me) < 1; w += 0.25f) yield return new WaitForSeconds(0.25f); yield return new WaitForSeconds(3f); QuietCheck(MpQuietHas(me) == 1 && QuietThings.Waiting == 0, "room: there it is, once (" + MpQuietHas(me) + ")");
			MpQuietEnd("guest", me);
		}

		static void MpQuietEnd(string who, Network_Player me)
		{
			KeepAlive(me); MonsterAway(me); if (quietWrong.Count == 0) Log("PASS: quiet, two players, " + who); else Fail("quiet, two players, " + who + ": " + string.Join("; ", quietWrong.ToArray()));
		}
	}
}
