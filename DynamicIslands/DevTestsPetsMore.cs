using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>More of CIPets: caught on an island, carried and named; the night; what the cat, the parrot and the dog do.</summary>
	public static partial class DevTests
	{
		const string PetIsland = "Animal Meadow";

		/// <summary>Each kind on the island: wild and strolling, netted, carried, named, put down on the raft: tame, at home there, with its name.</summary>
		static IEnumerator PtCatch(Network_Player me, PetKind only)
		{
			bool here = false; yield return MonsterMeadow(PetIsland, b => here = b); if (!here) yield break; IslandWorldState.Entry e = monsterEntry; bool ok = true; yield return new WaitForSeconds(2f);
			foreach (PetKind k in PetKinds.All)
			{
				if (!k.Made || only != null && k != only) continue; PetBody b = PetBody.All.FirstOrDefault(x => x != null && !x.Dead && !x.Tame && x.Kind == k); if (b == null) { Check(ref ok, false, "  no wild " + k.Label + " on the island"); continue; }
				PutPlayerNear(b.transform, 3f); yield return new WaitForSeconds(1f); for (float t = 0f; t < 30f && b != null && (b.Holder == null || b.Skin == null); t += Time.deltaTime) yield return null; if (b == null || b.Holder == null) { Check(ref ok, false, "  the wild " + k.Label + " got no model"); continue; } Vector3 from = b.transform.position; float far = 0f, high = 0f, top = 0f; string moods = ""; Vector3 last = from; float since = 0f; for (float t = 0f; t < 12f; t += Time.deltaTime) { yield return null; if (b == null) break; since += Time.deltaTime; if (since >= 0.5f) { top = Mathf.Max(top, (b.transform.position - last).magnitude / since); last = b.transform.position; since = 0f; } far = Mathf.Max(far, (b.transform.position - from).magnitude); high = Mathf.Max(high, Mathf.Abs(b.Holder.position.y - b.transform.position.y)); if (!moods.Contains(b.Mood.ToString())) moods += (moods.Length > 0 ? ", " : "") + b.Mood; }
				if (b == null) { Check(ref ok, false, "  the wild " + k.Label + " is gone"); continue; } yield return new WaitForEndOfFrame(); PtLook("wild_" + k.Name, b);
				if (b.Ai.captureScript == null || !b.Ai.captureScript.IsCapturable) { Check(ref ok, false, "  the " + k.Label + " can't be caught"); continue; }
				b.Ai.captureScript.IsCaptured = true; yield return new WaitForSeconds(1.5f); bool caught = b != null && b.Caught; yield return new WaitForEndOfFrame(); if (b != null) PtLook("net_" + k.Name, b);
				if (b == null) { Check(ref ok, false, "  the " + k.Label + " is gone in the net"); continue; }
				PutPlayerNear(b.transform); b.Ai.carryScript.OnStartCarry(me); for (float t = 0f; t < 10f && b != null && !b.Carried; t += Time.deltaTime) yield return null; bool carried = b != null && b.Carried; yield return new WaitForSeconds(1f); if (b == null) { Check(ref ok, false, "  the " + k.Label + " is gone when carried"); continue; }
				float off = (b.Holder.position - me.transform.position).magnitude; string name = k.Name == "Dog" ? "Rex" : k.Name + "y"; b.Ai.nameTag.SetTextNetworked(name); yield return new WaitForEndOfFrame(); Camera cam = Camera.main; if (cam != null) PtShot("carry_" + k.Name, cam.transform.position, cam.transform.position + cam.transform.forward, cam.fieldOfView);
				PetFloor.Clear(); List<Vector3> spots = PtSpots(0, 0.3f, 0.6f); if (spots.Count > 0) { PlayerMove.To(me, PetBody.Pivot.TransformPoint(spots[(k.Index * 5 + 2) % spots.Count] + Vector3.up * 1.2f)); KeepAlive(me); } for (float t = 0f; t < 8f && !me.PersonController.HasRaftAsParent; t += Time.deltaTime) yield return null; bool stood = me.PersonController.HasRaftAsParent; yield return new WaitForSeconds(1.5f);
				bool kept = b != null && b.Carried; if (b != null) b.Ai.carryScript.OnStopCarry(me, false); for (float t = 0f; t < 12f && b != null && !b.OnRaft; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(2f); if (b == null) { Check(ref ok, false, "  the " + k.Label + " is gone after it was put down"); continue; }
				Check(ref ok, (far > 0.2f || k.Name == "Tortoise") && top < k.Run * 1.5f + 0.2f, "  the wild " + k.Label + " strolls " + far.ToString("F1") + " m in 12 s, at most " + top.ToString("F1") + " m/s (its own running: " + k.Run.ToString("F1") + "; " + moods + "), its body " + high.ToString("F2") + " m from where Raft has it"); Check(ref ok, caught && carried && kept && off < 2.5f, "  netted " + caught + ", carried " + carried + " " + off.ToString("F1") + " m from me, all the way " + kept);
				Check(ref ok, b.OnRaft && b.Tame && PetWorld.LifeOf(b) != null && b.Name == name && Mathf.Abs(b.Brain.At.y) < 0.2f, "  on the raft " + b.OnRaft + (stood ? "" : " (I don't stand on it)") + ", tame " + b.Tame + ", called \"" + b.Called + "\", " + PtSay(b)); yield return new WaitForEndOfFrame(); PtLook("home_" + k.Name, b); PutPlayerNear(e.Root.transform);
			}
			OnRaftCommand(); Log((ok ? "PASS" : "FAIL") + ": pets catch");
		}

		static void PtLook(string file, PetBody b)
		{
			if (b == null || b.Holder == null) { Log("  (no picture " + file + ": it has no model yet)"); return; } float big = Mathf.Max(b.Kind.Length, b.Kind.Height) * b.Scale; Vector3 at = b.Holder.position + Vector3.up * b.Kind.Height * 0.6f * b.Scale; PtShot(file, at + b.Holder.rotation * new Vector3(0.75f, 0f, 1f).normalized * (big * 1.7f + 0.5f) + Vector3.up * (big * 0.6f + 0.1f), at + Vector3.up * 0.1f, 45f);
		}

		/// <summary>At night they lie down where they are; in the morning they walk again.</summary>
		static IEnumerator PtNight()
		{
			bool ok = true; float? keep = GapBehaviours.TestHour; try
			{
				PetWorld.StayFedForTest = true; GapBehaviours.TestHour = 23.5f; for (float t = 0f; t < 60f && PtAll.Any(b => b.Mood != PetMood.Sleep); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(3f); Check(ref ok, PtAll.All(b => b.Mood == PetMood.Sleep), "  asleep: " + PtAll.Count(b => b.Mood == PetMood.Sleep) + " of " + PtAll.Count);
				List<PetBody> lie = PtAll; int lap = 0; for (int i = 0; i < lie.Count; i++) for (int j = 0; j < i; j++) if ((lie[i].Brain.At - lie[j].Brain.At).magnitude < lie[i].Kind.Radius + lie[j].Kind.Radius) lap++; Check(ref ok, lap == 0, "  each on its own spot" + (lap > 0 ? ": " + lap + " pairs are not" : ""));
				foreach (PetBody b in PtAll) { yield return new WaitForEndOfFrame(); if (b != null) PtLook("sleep_" + b.Kind.Name + "_" + b.Index, b); }
				GapBehaviours.TestHour = 9f; for (float t = 0f; t < 30f && PtAll.Any(b => b.Mood == PetMood.Sleep); t += Time.deltaTime) yield return null; Check(ref ok, PtAll.All(b => b.Mood != PetMood.Sleep), "  awake in the morning: " + PtAll.Count(b => b.Mood != PetMood.Sleep) + " of " + PtAll.Count);
			}
			finally { GapBehaviours.TestHour = keep; PetWorld.StayFedForTest = false; }
			Log((ok ? "PASS" : "FAIL") + ": pets night");
		}

		/// <summary>The cat and the gulls, the parrot and the shark, the dog and a wild boar; hungry ones do nothing.</summary>
		static readonly List<Item_Base> ptGone = new List<Item_Base>();
		/// <summary>on: Raft forgets all the mod's items and animals, so the next world loads as it does without the mod (don't save it!); off: they are back; look: what stands on the raft.</summary>
		static void PtNoMod(string what)
		{
			bool ok = true; List<Item_Base> items = HarmonyLib.Traverse.Create(typeof(ItemManager)).Field("allAvailableItems").GetValue<List<Item_Base>>();
			if (what == "on") { ptGone.AddRange(items.Where(i => i != null && i.UniqueName.StartsWith("DI_"))); items.RemoveAll(i => ptGone.Contains(i)); PetWorld.Unknown = true; Log("  " + ptGone.Count + " items taken away"); }
			else if (what == "off") { items.AddRange(ptGone.Where(i => !items.Contains(i))); ptGone.Clear(); PetWorld.Unknown = false; Log("  " + items.Count(i => i != null && i.UniqueName.StartsWith("DI_")) + " items back"); }
			else
			{
				AI_NetworkBehaviour_Domestic[] all = UnityEngine.Object.FindObjectsOfType<AI_NetworkBehaviour_Domestic>().Where(x => x.transform.IsChildOf(PetBody.Pivot)).ToArray();
				foreach (AI_NetworkBehaviour_Domestic x in all) Log("  on the raft: " + x.GetType().Name.Replace("AI_NetworkBehaviour_", "") + " #" + x.ObjectIndex + (PetBody.Of(x) != null ? " " + PetBody.Of(x).Kind.Name : "") + " at " + PetBody.Pivot.InverseTransformPoint(x.transform.position).ToString("F2"));
				Check(ref ok, all.Length > 0, "  " + all.Length + " animals, " + PetBody.All.Count(b => b != null) + " of them ours, " + BlockCreator.GetPlacedBlocks().Count(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName.StartsWith("DI_")) + " of our blocks of " + BlockCreator.GetPlacedBlocks().Count);
			}
			Log((ok ? "PASS" : "FAIL") + ": pets nomod " + what);
		}

		/// <summary>The grazers on the grass plots: how high they stand over what one sees there, and a picture of each.</summary>
		static IEnumerator PtStand()
		{
			bool ok = true; string[] who = { "Rabbit", "Piglet", "Duck" }; Vector3[] at = { new Vector3(6f, 0f, -1.5f), new Vector3(6f, 0f, 1.5f), new Vector3(6f, 0f, 6f) };
			for (int i = 0; i < who.Length; i++)
			{
				PetBody b = PetWorld.Spawn(PetKinds.Of(who[i]), at[i], 90f, 1f, 0.6f); if (b == null) { Check(ref ok, false, "  no " + who[i]); continue; }
				for (float t = 0f; t < 20f && (b.Holder == null || b.Skin == null); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(0.3f);
				Vector3 p = PetBody.Pivot.TransformPoint(b.Brain.At); string s = "";
				foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 0.6f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Collide).OrderBy(x => x.distance)) if (!h.collider.transform.IsChildOf(b.transform)) s += ", " + h.collider.name + (h.collider.isTrigger ? " (trigger)" : "") + " " + LayerMask.LayerToName(h.collider.gameObject.layer) + " " + (h.point.y - p.y).ToString("0.000");
				Log("  " + PtSay(b) + ": under it" + s); Vector3 right = PetBody.Pivot.right, fore = PetBody.Pivot.forward;
				PtShot("stand_" + who[i], p + right * 0.5f - fore * 1.5f + Vector3.up * 0.35f, p + Vector3.up * 0.12f, 40f); yield return new WaitForSeconds(0.5f);
			}
			Log((ok ? "PASS" : "FAIL") + ": pets stand");
		}

		/// <summary>Beside a tortoise health rises, slowly; far from it not by the tortoise.</summary>
		static IEnumerator PtHeal(Network_Player me)
		{
			bool ok = true; PetBody b = PtAll.FirstOrDefault(x => x.Kind.Name == "Tortoise") ?? PtPut(PetKinds.Of("Tortoise"), 0, 3); yield return new WaitForSeconds(1f); Stat h = me.Stats.stat_health; float full = h.Value, max = h.Max; float[] got = new float[2];
			for (int i = 0; i < 2; i++)
			{
				h.Value = max * 0.3f; float end = Time.time + 20f; while (Time.time < end && b != null) { me.transform.position = i == 0 ? b.Middle + Vector3.up : PetBody.Pivot.TransformPoint(b.Brain.At.x > 1.5f ? new Vector3(-3f, 1.2f, b.Brain.At.z > 1.5f ? -3f : 7f) : new Vector3(7f, 1.2f, b.Brain.At.z > 1.5f ? -3f : 7f)); yield return null; }
				got[i] = h.Value / max * 100f;
			}
			h.Value = full; Check(ref ok, got[0] > got[1] + 1f, "  20 s beside a tortoise: health 30 -> " + got[0].ToString("F1") + " %, at the other end of the raft 30 -> " + got[1].ToString("F1") + " %"); Log((ok ? "PASS" : "FAIL") + ": pets near");
		}

		/// <summary>Put down in the sea beside the raft: it is on the raft again some seconds later, and still tame.</summary>
		static IEnumerator PtSea(PetKind only)
		{
			bool ok = true; foreach (PetKind k in PetKinds.All.Where(q => only == null || q == only))
			{
				PetBody b = PtAll.FirstOrDefault(x => x.Kind == k) ?? PtPut(k, 0, k.Index); if (b == null) { Check(ref ok, false, "  no " + k.Label); continue; } for (float w = 0f; w < 30f && b.Skin == null; w += Time.deltaTime) yield return null; yield return new WaitForSeconds(1f); // (its model may still be unpacked)
				b.transform.SetParent(null, true); b.transform.position = PetBody.Pivot.TransformPoint(new Vector3(-14f, 0f, -14f)); b.Ai.DomesticState = DomesticStateType.Water; yield return new WaitForSeconds(1f); bool out1 = !b.OnRaft; yield return new WaitForEndOfFrame(); PtLook("sea_" + k.Name, b);
				float t = 1f; for (; t < 15f && !b.OnRaft; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(2f); Check(ref ok, out1 && b != null && b.OnRaft && b.Tame && b.Brain.Running && Mathf.Abs(b.Brain.At.y) < 0.2f, "  a " + k.Label + " put in the sea " + out1 + ", back after " + t.ToString("F1") + " s: " + PtSay(b));
			}
			Log((ok ? "PASS" : "FAIL") + ": pets sea");
		}

		static IEnumerator PtSkills()
		{
			foreach (PetBody o in PtAll) PetWorld.Kill(o); yield return new WaitForSeconds(4f); bool ok = true; Network_Player me = RAPI.GetLocalPlayer(); PetWorld.StayFedForTest = true;
			try
			{
				Cropplot plot = PlantManager.allCropplots.FirstOrDefault(c => c != null && c.ContainsCrops && c.transform.IsChildOf(PetBody.Pivot)); Seagull gull = Resources.FindObjectsOfTypeAll<Seagull>().FirstOrDefault(); var ask = AccessTools.Method(typeof(Seagull), "PlayerIsWithinVicinity"); Check(ref ok, plot != null && gull != null && ask != null, "  a plot with a crop, and a gull to ask");
				if (plot != null && gull != null && ask != null)
				{
					Vector3 crop = plot.transform.position, mine = me.transform.position; Func<bool> shy = () => (bool)ask.Invoke(gull, new object[] { crop, 0.5f }); bool none = shy(); List<Vector3> near = PtSpots(0, 0.2f, 0.5f).OrderBy(p => (PetBody.Pivot.TransformPoint(p) - crop).sqrMagnitude).ToList(); PetBody cat = near.Count == 0 ? null : PetWorld.Spawn(PetKinds.Of("Cat"), near[0], 0f, 1f, 0.9f); yield return new WaitForSeconds(2.5f);
					bool with = cat != null && shy(); if (cat != null) PetWorld.Kill(cat); yield return new WaitForSeconds(4f); PetBody away = near.Count == 0 ? null : PetWorld.Spawn(PetKinds.Of("Cat"), near[near.Count - 1], 0f, 1f, 0.9f); yield return new WaitForSeconds(1.5f); float dist = away == null ? 0f : (away.transform.position - crop).magnitude; bool faraway = away != null && shy(); if (away != null) PetWorld.Kill(away);
					Check(ref ok, !none && with && !(faraway && dist > PetSkills.CatKeeps), "  gulls keep off the crop: without a cat " + none + ", with a cat beside it " + with + ", with a cat " + dist.ToString("F1") + " m away " + faraway + "; kept off " + PetSkills.GullsKept);
				}
				AI_StateMachine_Shark shark = UnityEngine.Object.FindObjectOfType<AI_StateMachine_Shark>(); PetBody parrot = PtPut(PetKinds.Of("Parrot"), 0, 3, 1f, 0.9f); yield return new WaitForSeconds(2.5f); int calls = PetSkills.Calls; PetWorld.AllSaid.Clear(); if (shark != null) { try { shark.ChangeState(shark.biteRaftState); } catch (Exception e) { Log("  shark: " + e.Message); } } yield return new WaitForSeconds(2f);
				Check(ref ok, shark != null && parrot != null && PetSkills.Calls == calls + 1 && PetWorld.AllSaid.Any(s => s.Contains("the shark is coming")), "  the shark goes for the raft, the parrot calls: \"" + string.Join(" / ", PetWorld.AllSaid.ToArray()) + "\"");
				if (shark != null) { AI_State_Attack_Block_Shark bite = shark.biteRaftState as AI_State_Attack_Block_Shark; float t0 = Time.time; while (bite != null && Time.time - t0 < 40f && shark.currentState == bite && !bite.isBitingRaft) yield return null; Log("  " + (bite != null && bite.isBitingRaft ? "it bites " + (Time.time - t0 + 2f).ToString("F1") + " s after the call" : "it didn't bite in " + (Time.time - t0).ToString("F0") + " s")); }
				PetBody dog = PtPut(PetKinds.Of("Dog"), 0, 5, 1f, 0.9f); yield return new WaitForSeconds(5f); int barks = PetSkills.Barks; float quiet = PetSkills.Barks; Network_Host_Entities host = ComponentManager<Network_Host_Entities>.Value; Vector3 w = PetBody.Pivot.TransformPoint(PtSpots(0, 0.3f, 0.6f).Last()); AI_NetworkBehaviour boar = null; try { boar = host.CreateAINetworkBehaviour(AI_NetworkBehaviourType.Boar, w, 1f, SaveAndLoad.GetUniqueObjectIndex(), SaveAndLoad.GetUniqueObjectIndex(), null); } catch (Exception e) { Log("  boar: " + e.Message); }
				yield return new WaitForSeconds(6f); Check(ref ok, dog != null && boar != null && PetSkills.Barks > barks, "  a boar comes on the raft: the dog barks (" + (PetSkills.Barks - barks) + " times), sound " + MonsterSounds.Last); if (boar != null) ComponentManager<Network_Host>.Value.DamageEntity(boar.networkEntity, boar.transform, 9999f, boar.transform.position, Vector3.up, EntityType.Player, null);
			}
			finally { PetWorld.StayFedForTest = false; }
			Log((ok ? "PASS" : "FAIL") + ": pets skills");
		}

		/// <summary>One line for each animal, tray and thing that lies there, alike on every machine (the test compares them; places a little apart are fine).</summary>
		static void PtState()
		{
			foreach (PetBody b in PetBody.All.Where(x => x != null && !x.Dead && x.Tame).OrderBy(x => x.Index)) { Vector3 at = PetBody.Pivot.InverseTransformPoint(b.Holder.position); PetLog("PET " + b.Kind.Name + " " + b.Index + " name=" + (b.Name ?? "-") + " age=" + b.Age.ToString("F1") + " hungry=" + b.Hungry + " mood=" + b.Mood + " carried=" + b.Carried + " points=" + b.Points.ToString("F0") + " skin=" + (b.Skin != null) + " at " + at.x.ToString("F2") + " " + at.y.ToString("F2") + " " + at.z.ToString("F2")); }
			foreach (PetThing t in PetThing.Trays.Where(x => x != null && x.Placed).OrderBy(x => x.Index)) PetLog("TRAY " + t.Index + " " + PetWorld.Holds(t.Index)); foreach (PetThing t in PetThing.Beds.Where(x => x != null && x.Placed).OrderBy(x => x.Index)) PetLog("BED " + t.Index + " " + PetWorld.OwnerOf(t.Index) + " " + PetWorld.BedSays(t).Replace("\n", " ")); foreach (PetWorld.Laid g in PetWorld.Gifts.OrderBy(x => x.Id)) PetLog("GIFT " + g.Id + " " + g.Item + " shown=" + (g.Shown != null)); foreach (string s in PetWorld.AllSaid) PetLog("SAID " + s); PetWorld.AllSaid.Clear(); Log("PASS: pets state");
		}

		/// <summary>The joined player: fills a tray, takes what lies there, names one, carries it, puts a basket down, kills one.</summary>
		static IEnumerator PtGuest(Network_Player me)
		{
			bool ok = true; PetFloor.Clear(); List<Vector3> spots = PtSpots(0, 0.3f, 0.6f); if (spots.Count > 0) { PlayerMove.To(me, PetBody.Pivot.TransformPoint(spots[spots.Count / 2] + Vector3.up * 1.2f)); KeepAlive(me); } for (float t = 0f; t < 8f && !me.PersonController.HasRaftAsParent; t += Time.deltaTime) yield return null; Check(ref ok, !Raft_Network.IsHost && me.PersonController.HasRaftAsParent, "  I have joined and stand on the raft");
			PetThing tray = PetThing.Trays.FirstOrDefault(t => t != null && t.Placed && t.Meat && PetWorld.Holds(t.Index) <= 6); Check(ref ok, tray != null, "  a meat tray with room");
			if (tray != null) { me.Inventory.AddItem("Raw_Herring", 5); GrHold(me, "Raw_Herring"); yield return new WaitForSeconds(0.4f); int had = PetWorld.Holds(tray.Index), mine = me.Inventory.GetItemCount("Raw_Herring"); for (int i = 0; i < 3; i++) { tray.UseForTest(); yield return new WaitForSeconds(0.8f); } Check(ref ok, PetWorld.Holds(tray.Index) >= had + 2 && mine - me.Inventory.GetItemCount("Raw_Herring") == 3, "  three herring in the tray: " + had + " -> " + PetWorld.Holds(tray.Index) + ", " + (mine - me.Inventory.GetItemCount("Raw_Herring")) + " gone from my hand"); me.Inventory.RemoveItem("Raw_Herring", me.Inventory.GetItemCount("Raw_Herring")); }
			PetWorld.Laid gift = PetWorld.Gifts.FirstOrDefault(); if (gift == null) Log("  nothing lies there"); else { string item = gift.Item; int had = me.Inventory.GetItemCount(item), id = gift.Id; PetWorld.Pick(gift); yield return new WaitForSeconds(1.5f); Check(ref ok, me.Inventory.GetItemCount(item) == had + 1 && PetWorld.Gifts.All(g => g.Id != id), "  took a " + item + " that lay there: " + had + " -> " + me.Inventory.GetItemCount(item)); }
			PetBody dog = PtAll.FirstOrDefault(b => b.Kind.Name == "Dog" && b.Age >= 1f); Check(ref ok, dog != null, "  a dog on the raft");
			if (dog != null)
			{
				PlayerMove.To(me, PetBody.Pivot.TransformPoint(dog.Brain != null && spots.Count > 0 ? spots.OrderBy(s => (PetBody.Pivot.TransformPoint(s) - dog.transform.position).sqrMagnitude).First() : Vector3.zero) + Vector3.up * 1.2f); for (float t = 0f; t < 6f && !me.PersonController.HasRaftAsParent; t += Time.deltaTime) yield return null; dog.Ai.carryScript.OnStartCarry(me); for (float t = 0f; t < 10f && !dog.Carried; t += Time.deltaTime) yield return null; bool up = dog.Carried; dog.Ai.nameTag.SetTextNetworked("Bella"); yield return new WaitForSeconds(2f); yield return new WaitForEndOfFrame(); Camera cam = Camera.main; if (cam != null) PtShot("guest_carries", cam.transform.position, cam.transform.position + cam.transform.forward, cam.fieldOfView); dog.Ai.carryScript.OnStopCarry(me, false); for (float t = 0f; t < 10f && dog.Carried; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(3f);
				Check(ref ok, up && !dog.Carried && dog.Ai.DomesticState == DomesticStateType.Raft && dog.Name == "Bella", "  carried the dog " + up + ", put it down " + !dog.Carried + " (" + dog.Ai.DomesticState + "), named it " + dog.Name);
			}
			var before = new HashSet<PetBody>(PetBody.All); Item_Base basket = ItemManager.GetItemByName("DI_BasketCat"); Vector3 down = PtSpots(0, 0.3f, 0.5f).OrderBy(s => (PetBody.Pivot.TransformPoint(s) - me.transform.position).sqrMagnitude).Skip(2).First();
			// (as Raft's own building does for one who joined: the host makes the block)
			me.SendP2P(new Message_BlockCreator_PlaceBlock(Messages.BlockCreator_PlaceBlock, me.BlockCreator, basket.UniqueIndex, 0, 0, 0, down, Vector3.zero, -1, DPS.Floor), Steamworks.EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game); yield return new WaitForSeconds(4f); PetBody cat = PetBody.All.FirstOrDefault(b => b != null && !before.Contains(b)); bool left = BlockCreator.GetPlacedBlocks().Any(b => b != null && b.buildableItem == basket); Check(ref ok, cat != null && cat.Kind.Name == "Cat" && cat.Tame && !left, "  a cat climbs out of the basket I put down: " + (cat != null ? cat.Kind.Name + " #" + cat.Index + ", tame " + cat.Tame : "no cat") + (left ? ", the basket is STILL there" : ""));
			PetBody rabbit = PtAll.FirstOrDefault(b => b.Kind.Name == "Rabbit"); Check(ref ok, rabbit != null, "  a rabbit on the raft"); if (rabbit != null) { int hits = 0; while (rabbit != null && !rabbit.Dead && hits < 8) { hits++; ComponentManager<Network_Host>.Value.DamageEntity(rabbit.Ai.networkEntity, rabbit.transform, 10f, rabbit.Middle, Vector3.up, EntityType.Player, null); yield return new WaitForSeconds(1f); } yield return new WaitForSeconds(5f); Check(ref ok, hits >= PetKinds.Hits && hits <= PetKinds.Hits + 1 && rabbit == null && PetWorld.Gifts.Any(g => g.Item == "Raw_GenericMeat"), "  the rabbit dead after " + hits + " hits, gone " + (rabbit == null) + ", its meat lies there " + PetWorld.Gifts.Count(g => g.Item == "Raw_GenericMeat")); }
			foreach (PetBody b in PtAll) { yield return new WaitForEndOfFrame(); if (b != null) PtLook("guest_" + b.Kind.Name + "_" + b.Index, b); } Log((ok ? "PASS" : "FAIL") + ": pets guest");
		}

		/// <summary>One put down on good floor within so many metres of a place (the raft may have a big deck elsewhere).</summary>
		static PetBody PtPutNear(PetKind k, int n, Vector3 at, float far) { List<Vector3> s = PtSpots(0, k.Radius, k.Height).Where(p => (p - at).magnitude < far).ToList(); return s.Count == 0 ? PtPut(k, 0, n) : PetWorld.Spawn(k, s[(n * 7 + 3) % s.Count], n * 77f, 1f, 0.6f); }
		/// <summary>Night: until all sleep, those with a bed in it; as long as the slowest needs for its way (a tortoise walks 16 cm a second). Says every 30 s who is still up.</summary>
		static IEnumerator PtToBed()
		{
			float most = 100f, next = 0f; Func<PetBody, bool> up = b => b.Mood != PetMood.Sleep || PetWorld.BedOf(b) != b.Brain.InBed;
			for (float t = 0f; t < most && PtAll.Any(up); t += Time.deltaTime)
			{
				if (t >= next)
				{
					foreach (PetBody b in PtAll.Where(up)) { PetThing bed = PetWorld.BedOf(b); float far = bed != null ? (bed.Floor - b.Brain.At).magnitude : 0f; most = Mathf.Min(400f, Mathf.Max(most, t + 60f + 1.7f * far / (b.Kind.Walk * Mathf.Sqrt(b.Scale)))); if (t > 1f) Log("  up after " + t.ToString("F0") + " s: " + PtSay(b) + (bed != null ? ", " + far.ToString("F1") + " m from its bed" : ", no bed") + ", no way " + b.Brain.NoWay + ", in its way " + b.Brain.Blocked + ", " + (1f / Mathf.Max(0.001f, Time.smoothDeltaTime)).ToString("F0") + " frames a second"); }
					next = t + 30f;
				}
				yield return null;
			}
		}
		static PetThing PtBed(PetBedKind k, float x, float z, float yaw) { Block b = GfBlock(k == PetBedKind.Cushion ? PetItems.BedCushion : k == PetBedKind.Straw ? PetItems.BedStraw : PetItems.BedPerch, new Vector3(x, 0f, z), yaw); return b != null ? b.GetComponent<PetThing>() : null; }
		static string PtBeds() { return string.Join(", ", PetThing.Beds.Where(t => t != null && t.Placed).OrderBy(t => t.Index).Select(t => t.Label + " #" + t.Index + " of " + PetWorld.OwnerOf(t.Index)).ToArray()); }

		/// <summary>The beds (12-29), on CIPets raft: each animal takes one of its kind, walks there at night, lies in it and is well rested; one too few sleeps on the floor as before; no young without a free bed; a bed taken away under a sleeper.</summary>
		static IEnumerator PtBedsRoutine(bool pics)
		{
			bool ok = true; float? keep = GapBehaviours.TestHour; foreach (PetBody o in PtAll) PetWorld.Kill(o); yield return new WaitForSeconds(4f); PetWorld.StayFedForTest = true; GapBehaviours.TestHour = 12f; PetWorld.TestSpeed = 1f;
			try
			{
				string[] who = { "Dog", "Cat", "Tortoise", "Penguin", "Rabbit", "Duck", "Parrot", "Dog" }; var all = new List<PetBody>(); for (int i = 0; i < who.Length; i++) { all.Add(PtPutNear(PetKinds.Of(who[i]), i, new Vector3(0.75f, 0f, -0.75f), 7f)); yield return null; } for (float t = 0f; t < 25f && all.Any(b => b == null || b.Skin == null); t += Time.deltaTime) yield return null;
				var beds = new List<PetThing>(); for (int i = 0; i < 4; i++) { beds.Add(PtBed(PetBedKind.Cushion, -1.5f + i * 1.5f, 0f, i * 90f)); yield return null; } beds.Add(PtBed(PetBedKind.Straw, 0f, -1.5f, 0f)); beds.Add(PtBed(PetBedKind.Straw, 1.5f, -1.5f, 30f)); beds.Add(PtBed(PetBedKind.Perch, 3f, -1.5f, 200f)); PetFloor.Clear(); Check(ref ok, beds.All(t => t != null), "  seven beds on the raft");
				for (float t = 0f; t < 30f && beds.Any(x => x != null && (!x.Placed || PetWorld.OwnerOf(x.Index) == 0)); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(3f); Log("  " + PtBeds()); Check(ref ok, beds.All(t => PetWorld.OwnerOf(t.Index) != 0) && beds.Select(t => PetWorld.OwnerOf(t.Index)).Distinct().Count() == 7, "  each bed has an animal of its own"); Check(ref ok, beds.All(t => { PetBody b = PtAll.FirstOrDefault(x => x.Index == PetWorld.OwnerOf(t.Index)); return b != null && b.Kind.Bed == t.Bed; }), "  each the right kind"); PetBody without = all.FirstOrDefault(b => b != null && PetThing.Beds.All(t => PetWorld.OwnerOf(t.Index) != b.Index)); Check(ref ok, without != null && without.Kind.Bed == PetBedKind.Cushion, "  one of eight has none: " + (without != null ? without.Kind.Name : "-")); Log("  a bed says: \"" + PetWorld.BedSays(beds[0]) + "\"");
				var tried = new HashSet<uint>(); for (float t = 0f; t < 90f && tried.Count < 7; t += Time.deltaTime) { foreach (PetBody b in PtAll) if (b.Brain.InBed != null) tried.Add(b.Index); yield return null; } Check(ref ok, tried.Count >= 6, "  by day " + tried.Count + " of 7 have tried theirs");
				GapBehaviours.TestHour = 23.5f; float t0 = Time.time; yield return PtToBed(); yield return new WaitForSeconds(2f);
				foreach (PetBody b in PtAll) { PetThing t = b.Brain.InBed; Vector3 at = b.Brain.At; bool good = b == without ? t == null && b.Mood == PetMood.Sleep : t != null && b.Mood == PetMood.Sleep && PetWorld.OwnerOf(t.Index) == b.Index && (at - t.Rest).magnitude < 0.02f; Check(ref ok, good, "  night: " + PtSay(b) + (t != null ? " in the " + t.Label + " #" + t.Index + ", " + (at - t.Rest).magnitude.ToString("F2") + " m from its middle" : " in no bed")); }
				Log("  all asleep after " + (Time.time - t0).ToString("F0") + " s"); if (pics) foreach (PetBody b in PtAll) { Vector3 p = PetBody.Pivot.TransformPoint(b.Brain.At); GapBehaviours.TestHour = 23.5f; AzureSkyHour(11f); yield return null; float far = b.Kind.Length > 0.6f ? 1.5f : 1.15f; PtShot("bed_" + b.Kind.Name + (b == without ? "_none" : ""), p + (PetBody.Pivot.right * 0.8f - PetBody.Pivot.forward * 0.6f).normalized * far + Vector3.up * far * 0.55f, p + Vector3.up * 0.1f, 40f); yield return new WaitForSeconds(0.4f); }
				// (saved and read again: whose bed, and that it knows the way)
				string[] saved = PetWorld.WriteLines().Where(l => l.StartsWith("@pet=", StringComparison.Ordinal)).ToArray(); Check(ref ok, saved.Count(l => l.Split(':').Length == 10 && l.Split(':')[7] != "0" && l.Split(':')[8] == "1") == 7, "  saved: " + (saved.Length > 0 ? saved[0] : "-"));
				// a bed taken away under a sleeper: it lies on the floor, its bed is nobody's
				PetThing gone = beds[6]; PetBody bird = PtAll.First(b => b.Kind.Name == "Parrot"); BlockCreator.RemoveBlockNetwork(gone.GetComponent<Block>(), null, false); yield return new WaitForSeconds(9f); Check(ref ok, bird != null && !bird.Dead && bird.Brain.InBed == null && Mathf.Abs(bird.Brain.At.y - bird.Brain.FloorY) < 0.01f && bird.Brain.At.y < 0.4f && PetWorld.LifeOf(bird).Bed == 0, "  its perch is taken away: " + PtSay(bird));
				GapBehaviours.TestHour = 9f; yield return new WaitForSeconds(1.5f); int rested = PtAll.Count(b => b.Rested); Check(ref ok, rested == 6 && !without.Rested && !bird.Rested, "  in the morning " + rested + " are well rested"); Log("  a bed says: \"" + PetWorld.BedSays(beds[0]) + "\"");
				PetBody dog = PtAll.First(b => b.Kind.Name == "Dog" && b.Rested), other = without; PetWorld.StayFedForTest = false; PetWorld.Life a = PetWorld.LifeOf(dog), c = PetWorld.LifeOf(other); a.Fed = c.Fed = 0.9f; PetWorld.TestSpeed = 12f; yield return new WaitForSeconds(20f); float da = 0.9f - a.Fed, dc = 0.9f - c.Fed; PetWorld.TestSpeed = 1f; PetWorld.StayFedForTest = true; Check(ref ok, da > 0.02f && Mathf.Abs(dc / da - PetKinds.RestedGain) < 0.08f, "  hunger, rested and not: " + da.ToString("F3") + " and " + dc.ToString("F3") + " (x" + (dc / Mathf.Max(0.0001f, da)).ToString("F2") + ")");
				var up = new HashSet<uint>(); for (float t = 0f; t < 70f && up.Count < PtAll.Count; t += Time.deltaTime) { foreach (PetBody b in PtAll) if (b.Brain.InBed == null) up.Add(b.Index); yield return null; } Check(ref ok, up.Count >= PtAll.Count - 1, "  " + up.Count + " of " + PtAll.Count + " have got up"); Check(ref ok, PtAll.All(b => b.Brain.Moved == 0), "  none was put on another floor");
				// young ones: a pair of rabbits and one free nest too few
				PetBody r1 = PtAll.First(b => b.Kind.Name == "Rabbit"); PetWorld.Kill(PtAll.First(b => b.Kind.Name == "Duck")); PetBody r2 = PtPut(r1.Kind, 0, 5); yield return new WaitForSeconds(3f); PetWorld.AllSaid.Clear(); PetWorld.TestSpeed = 60f; for (float t = 0f; t < 45f && PetWorld.AllSaid.Count == 0; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(8f); int two = PetWorld.Count(r1.Kind); PetWorld.TestSpeed = 1f; Check(ref ok, two == 2 && PetWorld.AllSaid.Count == 1 && PetWorld.Said.Contains("free straw nest"), "  no free nest: " + two + " rabbits, \"" + PetWorld.Said + "\"");
				// (born at night, over its parents' nest: it still finds its way into its own)
				GapBehaviours.TestHour = 23.5f; for (float t = 0f; t < 60f && (r1.Brain.InBed == null || r2.Brain.InBed == null); t += Time.deltaTime) yield return null; Log("  the pair in bed: " + (r1.Brain.InBed != null) + " " + (r2.Brain.InBed != null));
				PetThing more = PtBed(PetBedKind.Straw, 4.5f, -1.5f, 0f); PetWorld.TestSpeed = 20f; for (float t = 0f; t < 12f && PetWorld.Count(r1.Kind) < 3; t += Time.deltaTime) yield return null; PetWorld.TestSpeed = 1f; yield return new WaitForSeconds(1.5f); int three = PetWorld.Count(r1.Kind); PetBody young = PtAll.Where(b => b.Kind == r1.Kind).OrderBy(b => b.Age).First(); Check(ref ok, three == 3 && more != null && PetWorld.OwnerOf(more.Index) == young.Index, "  with a third nest: " + three + " rabbits, the nest is the young one's"); Log("  " + PtBeds());
				for (float t = 0f; t < 60f && young.Brain.InBed == null; t += Time.deltaTime) yield return null; Check(ref ok, young.Brain.InBed == more, "  the young one has gone to it: " + PtSay(young));
				// hit in its bed: out of it and away
				PetThing hitBed = null; PetBody hit = null; for (float t = 0f; t < 1f; t += 1f) { GapBehaviours.TestHour = 23.5f; for (float u = 0f; u < 60f && (hit = PtAll.FirstOrDefault(b => b.Brain.InBed != null && b.Mood == PetMood.Sleep && b.Kind.Name != "Tortoise")) == null; u += Time.deltaTime) yield return null; } if (hit != null) { hitBed = hit.Brain.InBed; Vector3 at = hit.Brain.At; hit.Brain.Hurt(hit.transform.position + Vector3.right); yield return new WaitForSeconds(3.2f); Check(ref ok, hit.Brain.InBed == null && (hit.Brain.At - at).magnitude > 1f, "  startled out of its bed: " + PtSay(hit)); } else Check(ref ok, false, "  nobody sleeps");
			}
			finally { GapBehaviours.TestHour = keep; PetWorld.StayFedForTest = false; PetWorld.TestSpeed = 1f; }
			Log((ok ? "PASS" : "FAIL") + ": pets beds");
		}

		/// <summary>On any machine, also the joined player's: every bed that is somebody's has its animal lying asleep in it, as seen here. Pictures bed2_<Kind>.</summary>
		static IEnumerator PtBedLook()
		{
			bool ok = true; int own = 0; for (float t = 0f; t < 25f && PtAll.Any(b => b.Skin == null); t += Time.deltaTime) yield return null;
			foreach (PetThing t in PetThing.Beds.Where(x => x != null && x.Placed).OrderBy(x => x.Index).ToList())
			{
				uint who = PetWorld.OwnerOf(t.Index); if (who == 0) continue; own++; PetBody b = PetBody.All.FirstOrDefault(x => x != null && x.Index == who); if (b == null) { Check(ref ok, false, "  " + t.Label + " #" + t.Index + ": its animal " + who + " isn't here"); continue; }
				Vector3 at = PetBody.Pivot.InverseTransformPoint(b.Holder.position); float off = (at - t.Rest).magnitude; Check(ref ok, b.Mood == PetMood.Sleep && off < 0.06f, "  " + t.Label + " #" + t.Index + ": " + b.Kind.Label + " " + b.Mood + ", " + off.ToString("F2") + " m from its middle; says \"" + PetWorld.BedSays(t) + "\"");
				if (own <= 8) { AzureSkyHour(11f); yield return null; Vector3 p = b.Holder.position; float far = b.Kind.Length > 0.6f ? 1.5f : 1.15f; PtShot("bed2_" + b.Kind.Name, p + new Vector3(far * 0.7f, far * 0.75f, -far * 0.7f), p + Vector3.up * 0.12f, 50f); }
			}
			Check(ref ok, own >= 5, "  beds with an animal: " + own); Log((ok ? "PASS" : "FAIL") + ": pets bedlook");
		}

		/// <summary>After CISave and CILoadWorld: every bed has its animal again, and those that lay in one lie there.</summary>
		static IEnumerator PtBedsLoaded()
		{
			bool ok = true; for (float t = 0f; t < 25f && (PtAll.Count == 0 || PtAll.Any(b => b.Skin == null)); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(8f); int own = PetThing.Beds.Count(t => t != null && t.Placed && PetWorld.OwnerOf(t.Index) != 0), beds = PetThing.Beds.Count(t => t != null && t.Placed); Log("  " + PtBeds()); foreach (PetBody b in PtAll) Log("  " + PtSay(b) + (b.Brain.InBed != null ? " in its " + b.Brain.InBed.Label : "") + (b.Rested ? ", rested" : ""));
			Check(ref ok, beds > 0 && own == Mathf.Min(beds, own) && own >= 5, "  " + own + " of " + beds + " beds have their animal"); Check(ref ok, PtAll.All(b => b.Brain.Moved == 0 && b.Brain.At.y > -0.2f && (b.Brain.InBed != null || b.Brain.At.y < 0.3f)), "  each lies in its bed or stands on the floor"); Log((ok ? "PASS" : "FAIL") + ": pets beds loaded");
		}

		/// <summary>Every sound of every kind is one of Raft's and plays.</summary>
		static void PtSounds()
		{
			bool ok = true; foreach (PetKind k in PetKinds.All) foreach (var s in k.Sounds) { int was = MonsterSounds.Played; MonsterSounds.Play(s.Value, RAPI.GetLocalPlayer().transform.position + Vector3.up, 1f); if (MonsterSounds.Played == was) { ok = false; Log("  WRONG: " + k.Name + " " + s.Key + " " + s.Value); } } Log((ok ? "PASS" : "FAIL") + ": pets sounds (" + PetKinds.All.Sum(k => k.Sounds.Count) + ")");
		}
	}
}
