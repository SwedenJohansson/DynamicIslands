using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>CIPets names: each animal named as a player does it (picked up, Raft's own window), its tag on its neck, its name when looked at and in what is said.</summary>
	public static partial class DevTests
	{
		static readonly string[] petNames = { "Rex", "Misse", "Flopsy", "Donna", "Captain", "Bandit", "Pingo", "Olly", "Speedy", "Truffle" };

		/// <summary>Raft's window: open it for this tag, write, done. What the tag showed while it was written is given back.</summary>
		static IEnumerator PtWrite(TrophyTextwriter tag, string name, Action<string> live, string how = "enter")
		{
			TextWriterManager m = tag.textWriterMenu; tag.SendStartEditing(); InputField box = Traverse.Create(m).Field("inputField").GetValue<InputField>(); for (float t = 0f; t < 4f && !m.IsWriting; t += Time.deltaTime) yield return null; if (!m.IsWriting) { live("(Raft's window didn't open)"); yield break; }
			box.text = name; yield return null; yield return null; live(tag.GetText()); string broke = PtEndWrite(m, box, name, how); yield return null; if (broke != null) live(broke);
		}

		/// <summary>enter: as Raft does on Enter; field: the text field ends it first; cancel: Esc. What went wrong, or null; the window is never left open.</summary>
		static string PtEndWrite(TextWriterManager m, InputField box, string name, string how)
		{
			string broke = null; if (!m.IsWriting) return "(the window closed by itself)";
			try { if (how == "cancel") m.AbortTyping(); else { box.text = name; if (how == "field") { box.DeactivateInputField(); if (m.IsWriting) box.onEndEdit.Invoke(box.text); } else m.Button_Finished(); } }
			catch (Exception ex) { broke = "(" + ex.GetType().Name + " when it was ended: " + how + ")"; Debug.LogException(ex); }
			try { if (m.IsWriting) { broke = broke ?? "(the window stayed open: " + how + ")"; m.AbortTyping(); } } catch (Exception ex) { Debug.LogException(ex); } return broke;
		}

		/// <summary>A part that breaks off says so, gives back what it had set and ends with its FAIL line.</summary>
		static IEnumerator PtGuarded(IEnumerator e, string what)
		{
			var steps = new Stack<IEnumerator>(); steps.Push(e); while (steps.Count > 0)
			{
				bool more; try { more = steps.Peek().MoveNext(); }
				catch (Exception ex) { Debug.LogException(ex); while (steps.Count > 0) { try { IDisposable d = steps.Pop() as IDisposable; if (d != null) d.Dispose(); } catch (Exception ex2) { Debug.LogException(ex2); } } PetNames.LookedForTest = null; Log("FAIL: " + what + " broke off: " + ex.GetType().Name + ": " + ex.Message); yield break; }
				if (!more) { steps.Pop(); continue; } object now = steps.Peek().Current; var inner = now as IEnumerator; if (inner != null && !(now is CustomYieldInstruction)) { steps.Push(inner); continue; } yield return now;
			}
		}

		/// <summary>Raft's hint with this text as it stands on the screen now, with its key, or null. (Its lower three lines hang beside the DisplayTextManager, not under it: they are found in its own list.)</summary>
		static string PtPrompt(string term)
		{
			string want = Helper.GetTerm(term, false); foreach (DisplayText d in Traverse.Create(ComponentManager<DisplayTextManager>.Value).Field("displayTexts").GetValue<DisplayText[]>())
			{
				if (d == null || !d.gameObject.activeInHierarchy || Traverse.Create(d).Field("hide").GetValue<bool>()) continue; Text t = Traverse.Create(d).Field("textComponent").GetValue<Text>(), k = Traverse.Create(d).Field("buttonText").GetValue<Text>(); if (t == null || string.IsNullOrEmpty(t.text) || t.text.IndexOf(want, StringComparison.OrdinalIgnoreCase) < 0) continue;
				return (k != null && k.gameObject.activeInHierarchy ? "[" + k.text + "] " : "") + t.text;
			}
			return null;
		}

		static IEnumerator PtNames(Network_Player me)
		{
			bool ok = true; float? keep = GapBehaviours.TestHour; float speed = PetWorld.TestSpeed; if (!Raft_Network.IsHost) { Fail("pets names: only the host (the other player: CIPets names guest)"); yield break; }
			// what may stand on a tag
			foreach (string[] c in new[] { new[] { "<b>Rex</b>", "Rex" }, new[] { "  Old   Tom ", "Old Tom" }, new[] { "<color=red>", "" }, new[] { "<<b>size=9>Bo", "Bo" }, new[] { "a<b", "ab" }, new[] { "Bo\nb\t!", "Bo b !" }, new[] { "\u202Exe\u200BR", "xeR" }, new[] { "A very long name", "A very lon" }, new[] { "", "" }, new[] { "   ", "" }, new[] { "\u00C5sa-\u00D6rjan", "\u00C5sa-\u00D6rjan" }, new[] { "ABCDEFGHI\U0001F415", "ABCDEFGHI" } })
			{ string got = PetNames.Clean(c[0], 10); Check(ref ok, got == c[1], "  \"" + c[0].Replace("\n", "\\n") + "\" -> \"" + got + "\"" + (got == c[1] ? "" : ", not \"" + c[1] + "\"")); }
			try
			{
				ptLoose = 0; PetWorld.StayFedForTest = true; PetWorld.TestSpeed = 1f; GapBehaviours.TestHour = 11f; foreach (PetBody o in PtAll) PetWorld.Kill(o); yield return new WaitForSeconds(4f); ok &= PtLies("what the ones before left"); PetWorld.ClearLaid(); var all = new List<PetBody>(); for (int i = 0; i < PetKinds.All.Length; i++) { all.Add(PtPut(PetKinds.All[i], 0, i)); yield return null; }
				for (float t = 0f; t < 30f && all.Any(b => b == null || b.Skin == null); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(2f); Check(ref ok, all.All(b => b != null && b.Name == null && b.Tag != null && b.Ai.nameTag.gameObject.activeInHierarchy), "  ten animals, none has a name yet, each has an empty tag"); Check(ref ok, PetTag.InTwo, "  Raft's tag is taken in two (ring and plate)");
				for (int i = 0; i < all.Count; i++)
				{
					PetBody b = all[i]; if (b == null || b.Tag == null) { Check(ref ok, false, "  no " + PetKinds.All[i].Label); continue; } var carry = b.Ai.carryScript as Domestic_Carry; TrophyTextwriter tag = carry != null ? carry.nameTagWriter : null; if (tag == null) { Check(ref ok, false, "  the " + b.Kind.Label + " has no tag of Raft's"); continue; }
					yield return PtStandBy(me, b, 0f);
					carry.OnStartCarry(me); for (float t = 0f; t < 10f && !b.Carried; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(0.7f); bool up = b.Carried; string asks = PtPrompt("Game/RenamePet"); string live = null, write = i == 0 ? "<b>Rex</b>" : petNames[i]; yield return PtWrite(tag, write, x => live = x, i % 2 == 0 ? "enter" : "field"); yield return new WaitForSeconds(0.3f); bool edited = tag.GetIsBeingEdited(); string after = null; if (i < 2) { yield return PtWrite(tag, "Nobody", x => after = x, "cancel"); yield return new WaitForSeconds(0.3f); Check(ref ok, after == "Nobody" && tag.GetText() == petNames[i] && b.Name == petNames[i] && !tag.GetIsBeingEdited() && me.PersonController.IsMovementFree && !tag.textWriterMenu.IsWriting, "  another name written, then cancelled: \"" + after + "\", it is still \"" + tag.GetText() + "\""); }
					if (b.Carried && b.Tag != null) PtRing(b, "carried", b.Tag.Lies());
					if (i == 0 || b.Kind.Name == "Cat") { PetNames.LookedForTest = b; yield return new WaitForSeconds(0.3f); yield return new WaitForEndOfFrame(); if (b != null && b.Tag != null)
						{
							// (from before the player, on the side the plate faces: the animal in the arms with its tag)
							float big = Mathf.Max(b.Kind.Length * 0.8f, b.Kind.Height) * b.Scale; Vector3 ahead = me.transform.forward; ahead.y = 0f; ahead.Normalize(); Vector3 face = b.Tag.PlateFace; face.y = 0f; face = face.sqrMagnitude < 0.05f || Vector3.Dot(face.normalized, ahead) < -0.3f ? ahead : (face.normalized + ahead * 0.6f).normalized;
							Vector3 at = Vector3.Lerp(b.Tag.PlateMiddle, b.Middle, 0.5f); PtShot("name_carry_" + b.Kind.Name, at + face * (big * 1.5f + 0.45f) + Vector3.up * (big * 0.25f), at, 45f);
						}
						PetNames.LookedForTest = null; }
					bool free = !tag.textWriterMenu.IsWriting && CanvasHelper.ActiveMenu == MenuType.None; carry.OnStopCarry(me, false); for (float t = 0f; t < 12f && !b.OnRaft; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(0.5f);
					Check(ref ok, up && asks != null && live == petNames[i] && b.Name == petNames[i] && tag.GetText() == petNames[i] && b.Tag.Written == petNames[i] && free && !edited && b.OnRaft, "  picked up " + up + ", the screen says " + (asks != null ? "\"" + asks + "\"" : "NOTHING ABOUT RENAMING") + ", \"" + write + "\" written: the tag says \"" + live + "\", then \"" + b.Tag.Written + "\"; " + b.Called + (free ? "" : ", THE WINDOW IS STILL OPEN") + (edited ? ", STILL BEING WRITTEN ON" : "") + (b.OnRaft ? "" : ", NOT ON THE RAFT"));
				}
				// as somebody else's machine could send it: longer than Raft's window lets one write
				PetBody cat = all[1]; if (cat != null) { cat.Ai.nameTag.SetTextNetworked("<size=300><color=red>Misse the terrible</color>"); yield return null; Check(ref ok, cat.Name == "Misse the" && cat.Tag.Written == "Misse the", "  too long, with tags: \"" + cat.Tag.Written + "\""); cat.Ai.nameTag.SetTextNetworked(""); yield return null; Check(ref ok, cat.Name == null && cat.Called == "Your cat", "  empty: " + cat.Called); cat.Ai.nameTag.SetTextNetworked("Misse"); yield return null; }
				// the name over the one that is looked at, and over no other
				foreach (PetBody b in new[] { all[0], all[8] }) { if (b == null) continue; yield return PtStandBy(me, b, 1.1f); yield return new WaitForSeconds(0.5f); int seen = 0, tries = 0; var hides = new Dictionary<string, int>(); for (float t = 0f; t < 3f; t += Time.deltaTime) { LookAt(me, b.Middle); yield return null; tries++; string h = PtHides(me, b); int hn; if (h != null) { hides.TryGetValue(h, out hn); hides[h] = hn + 1; } if (b.Tag.InTheAir == b.Name && PtAll.Count(x => x.Tag.InTheAir != null) == 1) seen++; } LookAt(me, me.CameraTransform.position + Vector3.up * 5f); yield return new WaitForSeconds(0.5f); int up = PtAll.Count(x => x.Tag.InTheAir != null); Check(ref ok, seen > tries / 3 && up == 0, "  looked at " + b.Called + ": its name stands over it in " + seen + " of " + tries + " frames, looking up at the sky " + up + " do" + (hides.Count == 0 ? "" : "; hidden by " + string.Join(", ", hides.Select(h => h.Key + " in " + h.Value).ToArray()))); }
				yield return PtNamePics("stand", null); foreach (PetMood m in new[] { PetMood.Sit, PetMood.Eat }) yield return PtNamePics(m.ToString().ToLowerInvariant(), m); yield return PtRingsWalking(); Check(ref ok, ptLoose == 0, "  the rings lie on the fur, in the arms, standing, sitting, eating and walking (" + ptLoose + " do not)");
				// asleep: eight of them in beds, two on the floor
				var beds = new List<PetThing>(); PetFloor.Clear(); List<Vector3> room = PtSpots(0, 0.62f, 0.8f).OrderBy(s => s.sqrMagnitude).Take(8).ToList(); Check(ref ok, room.Count == 8, "  room for " + room.Count + " beds on free floor"); for (int i = 0; i < room.Count; i++) { beds.Add(PtBed(PetKinds.All[i].Bed, room[i].x, room[i].z, 0f)); yield return null; } PetFloor.Clear(); yield return new WaitForSeconds(3f); GapBehaviours.TestHour = 23.5f; yield return PtToBed(); yield return new WaitForSeconds(4f); Check(ref ok, PtAll.All(b => b.Mood == PetMood.Sleep), "  asleep: " + PtAll.Count(b => b.Mood == PetMood.Sleep) + " of " + PtAll.Count + ", " + PtAll.Count(b => b.Brain.InBed != null) + " in a bed"); ok &= PtAbed(PtAll); ok &= PtLies("what they gave"); PetWorld.ClearLaid(); ptLoose = 0; yield return PtNamePics("sleep", null); Check(ref ok, ptLoose == 0, "  the rings lie on the fur asleep (" + ptLoose + " do not)");
				foreach (PetBody b in PtAll) Check(ref ok, b.Tag.PlateLow > -0.015f, "  " + b.Called + " asleep: its plate lies " + (b.Tag.PlateLow * 100f).ToString("F1") + " cm over what it lies on, " + b.Tag.Out.ToString("F0") + " degrees from straight down"); PetBody inBed = PtAll.FirstOrDefault(b => b.Brain.InBed != null); if (inBed != null) { string says = PetWorld.BedSays(inBed.Brain.InBed); Check(ref ok, says.Contains(inBed.Name), "  a bed says \"" + says + "\""); }
				GapBehaviours.TestHour = 9f; for (float t = 0f; t < 40f && PtAll.Any(b => b.Mood == PetMood.Sleep); t += Time.deltaTime) yield return null;
				// what is said has the name in it
				PetWorld.AllSaid.Clear(); PetWorld.StayFedForTest = false; PetWorld.EmptyForTest = true; PetWorld.Life l = all[0] != null ? PetWorld.LifeOf(all[0]) : null; if (l != null) { foreach (PetBody b in PtAll) PetWorld.LifeOf(b).Fed = 1f; l.Fed = 0.0001f; l.Told = false; } string said = null; for (float t = 0f; t < 40f && said == null; t += Time.deltaTime) { yield return null; said = PetWorld.AllSaid.FirstOrDefault(s => s.Contains("is hungry")); } Check(ref ok, said != null && said.StartsWith("Rex the dog is hungry", StringComparison.Ordinal), "  said: \"" + said + "\"");
				PetBody dog = all[0]; if (dog != null) { PetNames.LookedForTest = dog; yield return new WaitForSeconds(1f); yield return new WaitForEndOfFrame(); PtLook("name_hungry_Dog", dog); PetNames.LookedForTest = null; } if (l != null) { l.Fed = 1f; l.Starved = 0f; }
			}
			finally { GapBehaviours.TestHour = keep; PetWorld.StayFedForTest = PetWorld.EmptyForTest = false; PetWorld.TestSpeed = speed; PetNames.LookedForTest = null; }
			Log((ok ? "PASS" : "FAIL") + ": pets names (now CISave, CILoadWorld, CIPets names loaded)");
		}

		/// <summary>What hides it from this player's eye now; null: nothing.</summary>
		static string PtHides(Network_Player me, PetBody b) { Collider c = PetNames.Between(me.CameraTransform.position, b); if (c == null) return null; Block k = c.GetComponentInParent<Block>(); return (k != null ? k.name + "/" : "") + c.name; }

		/// <summary>The player on free floor by the animal, high enough for him, at least so far from it and (if far) with nothing between: another spot when he doesn't get the raft under his feet there.</summary>
		static IEnumerator PtStandBy(Network_Player me, PetBody b, float least)
		{
			PetFloor.Clear(); Vector3 at = PtAt(b); List<Vector3> spots = PtSpots(0, 0.35f, 1.9f); if (spots.Count == 0) spots = PtSpots(0, 0.3f, 0.6f); spots = spots.Where(s => (s - at).magnitude >= least).OrderBy(s => (s - at).sqrMagnitude).ToList();
			if (least > 0f) { List<Vector3> free = spots.Where(s => PetNames.Between(PetBody.Pivot.TransformPoint(s) + Vector3.up * 1.7f, b) == null).ToList(); if (free.Count > 0) spots = free; }
			foreach (Vector3 s in spots.Take(5))
			{
				PlayerMove.To(me, PetBody.Pivot.TransformPoint(s) + Vector3.up * 0.6f); KeepAlive(me); yield return new WaitForSeconds(0.4f); for (float t = 0f; t < 4f && !(me.PersonController.HasRaftAsParent && me.PersonController.IsGrounded); t += Time.deltaTime) yield return null;
				if (me.PersonController.HasRaftAsParent) yield break; Log("  (no raft under the player at " + s.ToString("F1") + ", another spot)");
			}
		}

		/// <summary>Put down where Raft doesn't take the player for one on the raft: from the top of an aquarium, on one, beside one, over the edge. It must be on free floor of the raft within some seconds.</summary>
		static IEnumerator PtDown(Network_Player me)
		{
			bool ok = true; if (!Raft_Network.IsHost) { Fail("pets down: only the host"); yield break; } PetWorld.StayFedForTest = true; Block tank = null; var made = new List<PetBody>();
			try
			{
				PetFloor.Clear(); List<Vector3> room = PtSpots(0, 1.15f, 2.2f); if (room.Count == 0) room = PtSpots(0, 0.7f, 1.5f); if (room.Count == 0) { Fail("pets down: no free floor"); yield break; } Vector3 p = room.OrderBy(s => s.sqrMagnitude).First(), size = AquaSpecs.All[2].BoxSize; tank = GfBlock(Aquarium.Item(AquaSpecs.All[2]).UniqueName, p, 0f); if (tank == null) { Fail("pets down: no aquarium"); yield break; } yield return new WaitForSeconds(1.5f); PetFloor.Clear();
				Transform pivot = PetBody.Pivot; List<Vector3> all = PtSpots(0, 0.3f, 0.6f); Vector3 edge = all.OrderByDescending(s => s.x).First(); float side = edge.x + 0.75f;
				foreach (string name in new[] { "Dog", "Duck" })
				{
					PetKind k = PetKinds.Of(name); PetBody b = PtPut(k, 0, k.Index); if (b == null) { Check(ref ok, false, "  no " + name); continue; } made.Add(b); for (float t = 0f; t < 30f && b.Skin == null; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(1.5f);
					// as a player does it: up on the tank with it in the arms
					foreach (bool rim in new[] { false, true })
					{
						yield return PtStandBy(me, b, 0f); var carry = b.Ai.carryScript as Domestic_Carry; carry.OnStartCarry(me); for (float t = 0f; t < 10f && !b.Carried; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(0.5f);
						PlayerMove.To(me, pivot.TransformPoint(p + new Vector3(0f, size.y + 1.4f, rim ? size.z / 2f + 0.12f : 0f))); yield return new WaitForSeconds(3f); bool up = b.Carried, raft = me.PersonController.HasRaftAsParent; float high = pivot.InverseTransformPoint(me.FeetPosition).y; carry.OnStopCarry(me, false); yield return null; bool there = rim || high > p.y + size.y - 0.25f; yield return PtLands(b, "put down by a player " + high.ToString("F1") + " m up on " + (rim ? "the rim of " : "") + "an aquarium (Raft: " + (raft ? "on the raft" : "NOT on the raft") + (up ? "" : ", NOT CARRIED") + (there ? "" : ", HE ISN'T ON IT") + ")", v => ok &= v && up && there);
					}
					yield return PtStandBy(me, b, 0f);
					// Raft's own mistake, wherever it stands: no parent, "on an island"
					Action<Vector3> lost = at => { b.transform.SetParent(null, true); b.transform.position = pivot.TransformPoint(at); b.Ai.DomesticState = DomesticStateType.Landmark; };
					lost(p + Vector3.up * (size.y + 0.05f)); yield return PtLands(b, "left on top of an aquarium", v => ok &= v); lost(p); yield return PtLands(b, "left inside an aquarium", v => ok &= v); lost(p + new Vector3(0f, 0f, size.z / 2f + 0.05f)); yield return PtLands(b, "left close beside an aquarium", v => ok &= v);
					lost(new Vector3(side - 0.05f, edge.y, edge.z)); yield return PtLands(b, "left on the raft's edge", v => ok &= v); lost(new Vector3(side + 0.8f, edge.y, edge.z)); yield return PtLands(b, "left 0.8 m over the edge", v => ok &= v);
					// on the raft for Raft, but on top of a thing
					b.Brain.Leave(); b.transform.position = pivot.TransformPoint(p + Vector3.up * (size.y + 0.05f)); yield return PtLands(b, "set on top of an aquarium", v => ok &= v);
				}
			}
			finally { PetWorld.StayFedForTest = false; foreach (PetBody b in made) if (b != null) PetWorld.Kill(b); if (tank != null) BlockCreator.RemoveBlockNetwork(tank, null, false); PetFloor.Clear(); }
			Log((ok ? "PASS" : "FAIL") + ": pets down");
		}
		/// <summary>(CIPets ride, 12-31) A player who stands on a thing of the raft rides along with it - on ours as on Raft's own chest.</summary>
		static IEnumerator PtRide(Network_Player me)
		{
			bool ok = true; PetFloor.Clear(); List<Vector3> room = PtSpots(0, 1.15f, 2.2f); if (room.Count == 0) { Fail("pets ride: no free floor"); yield break; }
			Vector3 p = room.OrderBy(s => s.sqrMagnitude).First(); bool? own = null;
			foreach (string item in new[] { "Placeable_Storage_Small", "Placeable_Table_Square", Aquarium.Item(AquaSpecs.All[0]).UniqueName, Aquarium.Item(AquaSpecs.All[2]).UniqueName })
			{
				Block b = GfBlock(item, p, 0f); if (b == null) { Log("  no " + item); continue; } yield return new WaitForSeconds(1.5f);
				float top = p.y; foreach (Collider c in b.GetComponentsInChildren<Collider>()) if (!c.isTrigger && c.enabled) top = Mathf.Max(top, PetBody.Pivot.InverseTransformPoint(c.bounds.max).y);
				PlayerMove.To(me, PetBody.Pivot.TransformPoint(new Vector3(p.x, top + 1.4f, p.z))); yield return new WaitForSeconds(3f);
				Vector3 at = PetBody.Pivot.InverseTransformPoint(me.FeetPosition); bool raft = me.PersonController.HasRaftAsParent; RaycastHit h; bool hit = Physics.Raycast(me.FeetPosition + Vector3.up * 0.3f, Vector3.down, out h, 1f, ~(1 << me.gameObject.layer), QueryTriggerInteraction.Ignore);
				bool onIt = at.y > top - 0.25f && new Vector2(at.x - p.x, at.z - p.z).magnitude < 1.5f; if (own == null) own = raft;
				Check(ref ok, !onIt || raft || own == false, "  on " + item + " (" + (top - p.y).ToString("F2") + " m high): " + (onIt ? "stands on it" : "fell off it") + ", rides along " + raft + ", under the feet: " + (hit ? h.collider.name + ", layer " + LayerMask.LayerToName(h.collider.gameObject.layer) : "nothing"));
				PlayerMove.To(me, PetBody.Pivot.TransformPoint(p + new Vector3(1.6f, 1.2f, 0f))); BlockCreator.RemoveBlockNetwork(b, null, false); yield return new WaitForSeconds(1f);
			}
			if (ok) Log("PASS: pets ride"); else Fail("pets ride");
		}
		static IEnumerator PtLands(PetBody b, string how, Action<bool> good)
		{
			string was = b.Ai.DomesticState.ToString(); float t = 0f; for (; t < 10f && !(b.OnRaft && b.Brain.Running); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(1.5f); PetFloor.Clear(); float y; Vector3 at = b.Brain.At; bool on = b.OnRaft && b.Brain.Running && b.transform.parent == PetBody.Pivot, floor = on && PetFloor.Built(at, 0.5f, 0.5f, out y) && Mathf.Abs(at.y - y) < 0.05f; string thing = ""; float deep = on ? PetRoom.Deep(b, out thing) : 0f; bool ok = on && floor && deep <= PtDeep;
			good(ok); Log((ok ? "PASS" : "FAIL") + ":   a " + b.Kind.Name + " " + how + ": " + was + ", on the raft after " + t.ToString("F1") + " s, " + PtSay(b) + (floor ? "" : ", NOT ON ITS FLOOR") + (deep > PtDeep ? ", " + (deep * 100f).ToString("F1") + " cm in " + thing : ""));
		}

		/// <summary>At night: who is awake, or has a bed and isn't in it, each with what it does and where its bed is.</summary>
		static bool PtAbed(List<PetBody> all)
		{
			bool ok = true; Vector3 side; foreach (PetBody b in all)
			{
				PetThing t = PetWorld.BedOf(b); bool asleep = b.Mood == PetMood.Sleep, there = t == null || b.Brain.InBed == t; if (asleep && there) continue; ok = false;
				Log("FAIL:   " + b.Called + (asleep ? " sleeps on the floor" : " is awake") + ": " + PtSay(b) + ", its bed: " + (t == null ? "none" : t.Label + " #" + t.Index + " at " + t.Floor.ToString("F2") + ", " + (t.Floor - b.Brain.At).magnitude.ToString("F2") + " m away" + (PetFloor.Nearest(t.Floor, b.Kind.Radius * b.Scale, b.Kind.Height * b.Scale, 3, out side) ? "" : ", NO FREE FLOOR BESIDE IT")) + "; found no way " + b.Brain.NoWay + " times, something in its way " + b.Brain.Blocked + " times, walked " + b.Brain.Far.ToString("F1") + " m");
			}
			return ok;
		}

		/// <summary>Each kind set down close beside a post, a stair or a tray, where the nearest spot of its grid is behind that thing: it must find its bed all the same.</summary>
		static IEnumerator PtWays()
		{
			bool ok = true; float? keep = GapBehaviours.TestHour; float speed = PetWorld.TestSpeed; if (!Raft_Network.IsHost) { Fail("pets ways: only the host"); yield break; }
			try
			{
				PetWorld.StayFedForTest = true; PetWorld.TestSpeed = 1f; GapBehaviours.TestHour = 23.5f; foreach (PetBody o in PtAll) PetWorld.Kill(o); PetWorld.ClearLaid(); foreach (PetThing t in PetThing.Beds.ToList()) if (t != null && t.Placed) { BlockCreator.RemoveBlockNetwork(t.GetComponent<Block>(), null, false); yield return null; } yield return new WaitForSeconds(5f);
				for (int i = 0; i < PetKinds.All.Length; i++) { Check(ref ok, PtBed(PetKinds.All[i].Bed, -1.5f + (i % 5) * 1.5f, i < 5 ? 0f : -1.5f, 0f) != null, "  a bed for the " + PetKinds.All[i].Label); yield return null; } PetFloor.Clear(); yield return new WaitForSeconds(1f);
				var all = new List<PetBody>(); foreach (PetKind k in PetKinds.All)
				{
					var traps = new List<Vector3>(); float y0 = PtSpots(0, 0.3f, 0.6f)[0].y; for (float x = -3.6f; x < 8.3f; x += 0.13f) { for (float z = -3.6f; z < 8.3f; z += 0.13f) { var p = new Vector3(x, y0, z); if (!PetFloor.Stands(p, k.Radius, k.Height)) continue; var cell = new Vector3(Mathf.RoundToInt(x / PetFloor.Cell) * PetFloor.Cell, y0, Mathf.RoundToInt(z / PetFloor.Cell) * PetFloor.Cell); if (!PetFloor.Straight(p, cell, k.Radius, k.Height)) traps.Add(p); } yield return null; }
					if (traps.Count == 0) { Log("  " + k.Label + ": no such spot on this raft"); continue; } Vector3 at = traps[(k.Index * 37 + 11) % traps.Count]; PetBody b = PetWorld.Spawn(k, at, k.Index * 50f, 1f, 1f); Check(ref ok, b != null, "  a " + k.Label + " at " + at.ToString("F2") + ", one of " + traps.Count + " such spots"); if (b != null) all.Add(b);
				}
				Check(ref ok, all.Count >= 5, "  " + all.Count + " kinds set down in such a spot"); float t0 = Time.time; while (Time.time - t0 < 120f && all.Any(b => b != null && (b.Mood != PetMood.Sleep || b.Brain.InBed == null))) yield return null;
				Check(ref ok, PtAbed(all) && all.All(b => b.Brain.InBed != null), "  " + all.Count(b => b.Brain.InBed != null) + " of " + all.Count + " asleep in their beds after " + (Time.time - t0).ToString("F0") + " s; " + string.Join(", ", all.Select(b => b.Kind.Label + " " + b.Brain.Blocked + " stops").ToArray()));
			}
			finally { GapBehaviours.TestHour = keep; PetWorld.StayFedForTest = false; PetWorld.TestSpeed = speed; }
			Log((ok ? "PASS" : "FAIL") + ": pets ways");
		}

		/// <summary>Everything that lies there: how far its lowest point (of what is drawn) is over what is under it, and whether it is in a bed, a tray or another thing.</summary>
		static bool PtLies(string what)
		{
			bool ok = true; float worst = 0f; int n = 0; Transform pivot = PetBody.Pivot; var boxes = new List<KeyValuePair<PetWorld.Laid, Bounds>>(); var points = new Dictionary<PetWorld.Laid, List<Vector3>>();
			foreach (PetWorld.Laid g in PetWorld.Gifts)
			{
				var l = new List<Vector3>(); if (g.Shown != null) foreach (MeshRenderer r in g.Shown.GetComponentsInChildren<MeshRenderer>()) { MeshFilter f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue; Matrix4x4 m = pivot.worldToLocalMatrix * r.transform.localToWorldMatrix; foreach (Vector3 v in ItemModels.Points(f.sharedMesh)) l.Add(m.MultiplyPoint3x4(v)); }
				if (l.Count == 0) { ok = false; Log("FAIL:   " + g.Item + " #" + g.Id + " can't be seen"); continue; } var b = new Bounds(l[0], Vector3.zero); foreach (Vector3 v in l) b.Encapsulate(v); boxes.Add(new KeyValuePair<PetWorld.Laid, Bounds>(g, b)); points[g] = l;
			}
			foreach (KeyValuePair<PetWorld.Laid, Bounds> x in boxes)
			{
				PetWorld.Laid g = x.Key; Bounds b = x.Value; n++; Collider on = null; float y, floor = float.MinValue; List<Vector3> own = points[g]; int step = Mathf.Max(1, own.Count / 60); for (int i = -step; i < own.Count; i += step) { Vector3 p = i < 0 ? new Vector3(b.center.x, b.min.y, b.center.z) : new Vector3(own[i].x, b.min.y, own[i].z); if (PetFloor.Under(p, 0.08f, 14f, out y, true) && y > floor) { floor = y; on = PetFloor.Found; } }
				string bad = ""; foreach (Component t in PetThing.Beds.Concat(PetThing.Trays).Where(q => q != null && q.Placed).Cast<Component>().Concat(PlantManager.allCropplots.Where(q => q != null && q.transform.IsChildOf(pivot)).Cast<Component>())) { Collider c = t.GetComponentsInChildren<Collider>().FirstOrDefault(q => q.enabled && !q.isTrigger); if (c == null) continue; int inside = points[g].Count(v => { Vector3 w = pivot.TransformPoint(v); return (c.ClosestPoint(w) - w).sqrMagnitude < 1e-8f; }), over = points[g].Count(v => { Vector3 w = pivot.TransformPoint(v); w.y = c.bounds.center.y; return (c.ClosestPoint(w) - w).sqrMagnitude < 1e-8f; }); if (inside > 0 || over > 0) bad += (inside > 0 ? ", IN the " : ", OVER the ") + (t is PetThing ? ((PetThing)t).Label + " #" + ((PetThing)t).Index : t.name); }
				foreach (KeyValuePair<PetWorld.Laid, Bounds> o in boxes) { if (o.Key == g) continue; Bounds c = o.Value; bool near = b.min.x < c.max.x && c.min.x < b.max.x && b.min.z < c.max.z && c.min.z < b.max.z; if (near && c.max.y <= b.min.y + 0.03f) floor = Mathf.Max(floor, c.max.y); if (near && b.min.y < c.max.y - 0.02f && c.min.y < b.max.y - 0.02f && PtInside(points[o.Key], g)) bad += ", IN the " + o.Key.Item + " #" + o.Key.Id; }
				float gap = b.min.y - floor; if (floor == float.MinValue) bad += ", NOTHING UNDER IT"; else { if (gap < -0.012f || gap > 0.03f) bad += ", " + (gap * 100f).ToString("F1") + " cm OVER WHAT IS UNDER IT" + (on != null ? " (" + on.name + " of " + (on.GetComponentInParent<Block>() != null ? on.GetComponentInParent<Block>().name : on.transform.root.name) + ", " + LayerMask.LayerToName(on.gameObject.layer) + ")" : ""); worst = Mathf.Max(worst, Mathf.Abs(gap)); } if (bad.Length > 0) { ok = false; Log("FAIL:   " + g.Item + " #" + g.Id + " at " + g.At.ToString("F2") + bad); } else PetLog("LIES " + g.Id + " " + g.Item + " " + g.At.ToString("F2") + " gap " + (gap * 100f).ToString("F1") + " cm");
			}
			Log((ok ? "PASS" : "FAIL") + ":   " + what + ": " + n + " things lie there, none more than " + (worst * 100f).ToString("F1") + " cm from what is under it"); return ok;
		}
		/// <summary>Is any point of the one in the room the other takes?</summary>
		static bool PtInside(List<Vector3> of, PetWorld.Laid g) { Vector3 s = g.Shown.Size / 2f; Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, g.Turn, 0f)); return of.Any(v => { Vector3 q = back * (v - g.At); return Mathf.Abs(q.x) < s.x - 0.01f && Mathf.Abs(q.z) < s.z - 0.01f && q.y > 0.01f && q.y < s.y * 2f - 0.01f; }); }

		/// <summary>All ten die asleep, those with a bed in it: what they leave lies on the deck beside it. Then a bed is put where one of the things lies, and the floor under another is taken away.</summary>
		static IEnumerator PtLaid()
		{
			bool ok = true; float? keep = GapBehaviours.TestHour; float speed = PetWorld.TestSpeed; if (!Raft_Network.IsHost) { Fail("pets laid: only the host (the other player: CIPets laid here)"); yield break; }
			try
			{
				PetWorld.StayFedForTest = true; PetWorld.TestSpeed = 1f; GapBehaviours.TestHour = 23.5f; foreach (PetBody o in PtAll) PetWorld.Kill(o); foreach (PetThing t in PetThing.Beds.ToList()) if (t != null && t.Placed) { BlockCreator.RemoveBlockNetwork(t.GetComponent<Block>(), null, false); yield return null; } yield return new WaitForSeconds(5f); PetWorld.ClearLaid();
				for (int i = 0; i < PetKinds.All.Length; i++) { PtBed(PetKinds.All[i].Bed, -1.5f + (i % 5) * 1.5f, i < 5 ? 0f : -1.5f, 0f); yield return null; } PetFloor.Clear(); yield return new WaitForSeconds(1f); for (int i = 0; i < PetKinds.All.Length; i++) { PtPut(PetKinds.All[i], 0, i); yield return null; }
				for (float t = 0f; t < 120f && (PtAll.Count < 10 || PtAll.Any(b => b.Mood != PetMood.Sleep || b.Brain.InBed == null)); t += Time.deltaTime) yield return null; int beds = PtAll.Count(b => b.Brain.InBed != null), want = PtAll.Sum(b => b.Kind.Leaves.Sum(l => l.Value)); Check(ref ok, beds == 10, "  " + beds + " of 10 in their beds"); PetWorld.ClearLaid();
				foreach (PetBody b in PtAll) PetWorld.Kill(b); yield return new WaitForSeconds(5f); Check(ref ok, PetWorld.Gifts.Count == want, "  they left " + PetWorld.Gifts.Count + " things of " + want); ok &= PtLies("what they left"); AzureSkyHour(11f); yield return new WaitForEndOfFrame(); Vector3 mid = PetBody.Pivot.TransformPoint(new Vector3(1.5f, 0.2f, -0.75f)); PtShot("laid_beds", mid + PetBody.Pivot.rotation * new Vector3(0f, 2.6f, -4.2f), mid, 55f); GapBehaviours.TestHour = 11f;
				if (PetWorld.Gifts.Count > 1)
				{
					PetWorld.Laid one = PetWorld.Gifts[0]; Vector3 was = one.At; Block on = GfBlock(PetItems.TrayMeat, was, 0f); Check(ref ok, on != null, "  a tray put where the " + one.Item + " lies"); for (float t = 0f; t < 25f && one.At == was; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(1f); Check(ref ok, one.At != was, "  it lies " + (one.At - was).magnitude.ToString("F2") + " m beside it now"); ok &= PtLies("with the tray there"); if (on != null) BlockCreator.RemoveBlockNetwork(on, null, false);
					PetWorld.Laid two = PetWorld.Gifts.Last(); Block under = BlockCreator.GetPlacedBlocks().Where(q => q != null && q.buildableItem != null && q.buildableItem.UniqueName == "Block_Foundation").OrderBy(q => (PetBody.Pivot.InverseTransformPoint(q.transform.position) - two.At).sqrMagnitude).First(); Vector3 cell = under.transform.localPosition; was = two.At;
					List<PetWorld.Laid> there = PetWorld.Gifts.Where(g => Mathf.Abs(g.At.x - cell.x) < 0.7f && Mathf.Abs(g.At.z - cell.z) < 0.7f).ToList(); BlockCreator.RemoveBlockNetwork(under, null, false); PetFloor.Clear(); for (float t = 0f; t < 60f && there.Any(g => Mathf.Abs(g.At.x - cell.x) < 0.7f && Mathf.Abs(g.At.z - cell.z) < 0.7f); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(15f); Check(ref ok, two.At != was, "  its floor taken away: the " + two.Item + " lies " + (two.At - was).magnitude.ToString("F2") + " m from there"); ok &= PtLies("with a hole there"); GfBlock("Block_Foundation", cell, 0f); PetFloor.Clear();
				}
			}
			finally { GapBehaviours.TestHour = keep; PetWorld.StayFedForTest = false; PetWorld.TestSpeed = speed; }
			Log((ok ? "PASS" : "FAIL") + ": pets laid (now CISave, CILoadWorld, CIPets laid here; the other player: CIPets laid here)");
		}
		/// <summary>After a load, or for one who joined.</summary>
		static IEnumerator PtLaidHere() { for (float t = 0f; t < 30f && (PetWorld.Gifts.Count == 0 || PetWorld.Gifts.Any(g => g.Shown == null)); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(25f); bool ok = PetWorld.Gifts.Count > 0 && PtLies("here"); if (PetWorld.Gifts.Count == 0) Log("  nothing lies here: did anything lie there at CISave? (CIPets laid, and CIPets kill at its end, leave things)"); Log((ok ? "PASS" : "FAIL") + ": pets laid here (" + PetWorld.Gifts.Count + " things)"); }

		/// <summary>Each from its front side, near, with its tag and its name over it; one mood: it is held in that for the picture.</summary>
		/// <summary>Rings that did not lie on the fur since the last look.</summary>
		static int ptLoose;

		/// <summary>How a ring may lie (metres): air all round, air at any one place, how deep in the fur.</summary>
		const float RingAir = 0.005f, RingMostAir = 0.010f, RingDeep = 0.006f, RingLoop = 0.005f;

		/// <summary>The worst of two looks at a ring.</summary>
		static PetTagFit.Lie PtWorse(PetTagFit.Lie a, PetTagFit.Lie b) { if (b.MostAir > a.MostAir) { a.MostAir = b.MostAir; a.AirAt = b.AirAt; } if (b.Deep > a.Deep) { a.Deep = b.Deep; a.DeepAt = b.DeepAt; } a.Air = Mathf.Max(a.Air, b.Air); return a; }

		static void PtRing(PetBody b, string what, PetTagFit.Lie l)
		{
			float loop = b.Tag.Loop; bool good = l.Air <= RingAir && l.MostAir <= RingMostAir && (l.Deep <= RingDeep || loop < 0f || b.Kind.Name == "Tortoise" && l.Deep <= 0.009f) && loop <= RingLoop; // (a tortoise pulls its neck in: the ring goes into the shell with it, and a fold of skin lies over a few mm of the 11 mm rope at one spot) if (!good) ptLoose++;
			Log("  " + (good ? "ok" : "WRONG") + ": the ring of " + b.Called + " (" + b.Kind.Label + "), " + what + ": air " + (l.Air * 1000f).ToString("F1") + " mm, at most " + (l.MostAir * 1000f).ToString("F1") + " (" + l.AirAt * 5 + " deg), in the fur " + (l.Deep * 1000f).ToString("F1") + " (" + l.DeepAt * 5 + " deg); the plate " + b.Tag.Out.ToString("F0") + " degrees from straight down, " + (loop < 0f ? "under the shell's edge (the ring is in the shell)" : "its eye " + (loop * 1000f).ToString("F1") + " mm from the ring"));
		}

		/// <summary>The rings of those that walk of themselves, for a while (one animal a frame).</summary>
		static IEnumerator PtRingsWalking()
		{
			var worst = new Dictionary<PetBody, PetTagFit.Lie>(); var looks = new Dictionary<PetBody, int>(); var last = new Dictionary<PetBody, Vector3>(); int n = 0;
			for (float t = 0f; t < 25f && looks.Count(x => x.Value >= 12) < 10; t += Time.deltaTime)
			{
				yield return null; PetBody go = null; List<PetBody> all = PtAll;
				for (int i = 0; i < all.Count; i++) { PetBody b = all[(i + n) % all.Count]; if (b.Tag == null || !b.OnRaft) continue; Vector3 at = PetBody.Pivot.InverseTransformPoint(b.transform.position), was; bool had = last.TryGetValue(b, out was); last[b] = at; int k; looks.TryGetValue(b, out k); if (go == null && had && k < 12 && (at - was).magnitude > 0.12f * Time.deltaTime) go = b; }
				n++; if (go == null) continue; PetTagFit.Lie l; worst.TryGetValue(go, out l); worst[go] = PtWorse(l, go.Tag.Lies()); int c; looks.TryGetValue(go, out c); looks[go] = c + 1;
			}
			foreach (var w in worst) if (w.Key != null) PtRing(w.Key, "walking (" + looks[w.Key] + " looks)", w.Value); Log("  seen walking: " + worst.Count + " of " + PtAll.Count);
		}

		/// <summary>Where a camera sees it with nothing in between: as near to that side as there is.</summary>
		static Vector3 PtFreeSide(PetBody b, Vector3 at, Vector3 face, float away, float up)
		{
			Vector3 first = at + face * away + Vector3.up * up; foreach (float turn in new[] { 0f, -70f, -35f, 25f, -95f, 50f, 75f }) for (int high = 0; high < 2; high++)
			{
				Vector3 from = at + Quaternion.Euler(0f, turn, 0f) * face * away * (high == 0 ? 1f : 0.8f) + Vector3.up * (high == 0 ? up : up + away * 0.6f), way = at - from; bool free = true;
				foreach (Collider c in Physics.OverlapSphere(from, 0.15f, ~0, QueryTriggerInteraction.Ignore)) if (c.GetComponentInParent<PetBody>() != b) free = false;
				if (free) foreach (RaycastHit h in Physics.SphereCastAll(from, 0.07f, way.normalized, Mathf.Max(0.01f, way.magnitude - 0.15f), ~0, QueryTriggerInteraction.Ignore)) if (h.collider.GetComponentInParent<PetBody>() != b) free = false; if (free) return from;
			}
			return first;
		}

		static IEnumerator PtNamePics(string what, PetMood? mood)
		{
			foreach (PetBody b in PtAll)
			{
				// (a movement is looked at several times on its way, the worst counts)
				var lies = new PetTagFit.Lie(); float next = mood.HasValue ? 0.7f : 0f; PetNames.LookedForTest = b; bool rests = mood == PetMood.Stand || mood == PetMood.Sit || mood == PetMood.Sleep || mood == PetMood.Eat; if (rests && b != null && b.Brain != null) b.Brain.PlaceForTest(mood.Value);
				for (float t = 0f; t < (mood.HasValue ? 1.6f : 0.1f); t += Time.deltaTime) { if (b != null && mood.HasValue) { b.MoodForTest = mood; } if (b != null && b.Tag != null && t >= next) { next = t + 0.17f; lies = PtWorse(lies, b.Tag.Lies()); } yield return null; }
				if (b != null && b.Tag != null) PtRing(b, what, PtWorse(lies, b.Tag.Lies())); if (b == null || b.Holder == null) continue; if (rests) { string thing; float deep = PetRoom.Deep(b, out thing); if (deep > PtDeep) { ptLoose++; Log("  WRONG: " + b.Called + " (" + b.Kind.Label + "), " + what + ": " + (deep * 100f).ToString("F1") + " cm in " + thing); } }
				float? hour = GapBehaviours.TestHour; AzureSkyHour(11f); yield return new WaitForEndOfFrame(); if (b == null) continue;
				float big = Mathf.Max(b.Kind.Length * 0.8f, b.Kind.Height) * b.Scale; Vector3 face = b.Tag.PlateFace; face.y = 0f; if (face.sqrMagnitude < 0.05f) face = b.Holder.forward; face = (face.normalized + Vector3.Cross(Vector3.up, face.normalized) * 0.7f).normalized; Vector3 at = b.Tag.PlateMiddle + Vector3.up * big * 0.12f; PtShot("name_" + what + "_" + b.Kind.Name, PtFreeSide(b, at, face, big * 1.25f + 0.28f, big * 0.45f + 0.05f), at, 45f); if (mood.HasValue) b.MoodForTest = null; GapBehaviours.TestHour = hour;
			}
			PetNames.LookedForTest = null;
		}

		/// <summary>After CISave and CILoadWorld, or for one who joined: the ten still have their names, on their tags.</summary>
		static IEnumerator PtNamesHere(string what)
		{
			bool ok = true; for (float t = 0f; t < 40f && (PtAll.Count < petNames.Length || PtAll.Any(b => b.Skin == null)); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(3f);
			for (int i = 0; i < petNames.Length; i++) { PetKind k = PetKinds.All[i]; PetBody b = PtAll.FirstOrDefault(x => x.Kind == k && x.Name == petNames[i]); Check(ref ok, b != null && b.Tag != null && b.Tag.Written == petNames[i] && b.Ai.nameTag.gameObject.activeInHierarchy, "  the " + k.Label + ": " + (b != null ? b.Called + ", on its tag \"" + (b.Tag != null ? b.Tag.Written : null) + "\"" : "NOT HERE as " + petNames[i] + "; there is " + string.Join(", ", PtAll.Where(x => x.Kind == k).Select(x => x.Called).ToArray()))); }
			ptLoose = 0; yield return PtNamePics(what, null); Check(ref ok, ptLoose == 0, "  the rings lie on the fur (" + ptLoose + " do not)"); Log((ok ? "PASS" : "FAIL") + ": pets names " + what);
		}

		/// <summary>The other player names the dog in Raft's own window; the host sees it with "CIPets names is Bella".</summary>
		static IEnumerator PtNamesGuest(Network_Player me, string name)
		{
			bool ok = true; Check(ref ok, !Raft_Network.IsHost, "  I have joined"); PetBody dog = PtAll.FirstOrDefault(b => b.Kind.Name == "Dog"); if (dog == null) { Fail("pets names guest: no dog"); yield break; } var carry = dog.Ai.carryScript as Domestic_Carry; PetFloor.Clear(); List<Vector3> spots = PtSpots(0, 0.3f, 0.6f); Vector3 at = PetBody.Pivot.InverseTransformPoint(dog.transform.position); if (spots.Count > 0) PlayerMove.To(me, PetBody.Pivot.TransformPoint(spots.OrderBy(s => (s - at).sqrMagnitude).First()) + Vector3.up * 1.2f); KeepAlive(me); for (float t = 0f; t < 8f && !me.PersonController.HasRaftAsParent; t += Time.deltaTime) yield return null;
			carry.OnStartCarry(me); for (float t = 0f; t < 10f && !dog.Carried; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(0.7f); bool up = dog.Carried; string live = null; yield return PtWrite(carry.nameTagWriter, name, x => live = x); yield return new WaitForSeconds(2f); string after = null; yield return PtWrite(carry.nameTagWriter, "Nobody", x => after = x, "cancel"); yield return new WaitForSeconds(2f); Check(ref ok, after == "Nobody" && dog.Name == PetNames.Clean(name) && !carry.nameTagWriter.GetIsBeingEdited(), "  another name written, then cancelled: \"" + after + "\", it is still " + dog.Called); carry.OnStopCarry(me, false); for (float t = 0f; t < 10f && dog.Carried; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(2f);
			Check(ref ok, up && live == PetNames.Clean(name) && dog.Name == PetNames.Clean(name), "  picked up " + up + ", wrote \"" + name + "\": " + dog.Called); PetNames.LookedForTest = dog; yield return new WaitForSeconds(0.3f); yield return new WaitForEndOfFrame(); PtLook("name_guest_Dog", dog); PetNames.LookedForTest = null; Log((ok ? "PASS" : "FAIL") + ": pets names guest");
		}

		#region Room for the whole body

		/// <summary>How far a part of a resting animal may be in another thing (metres).</summary>
		const float PtDeep = 0.02f;

		/// <summary>How it lies in a bed, in the bed's own space: the same numbers on both players' machines.</summary>
		static void PtInBed(PetBody b)
		{
			if (b.Mood != PetMood.Sleep && b.Mood != PetMood.Sit) return; Vector3 at = PtAt(b); PetThing t = PetThing.Beds.Where(x => x != null && x.Placed && x.Bed == b.Kind.Bed).OrderBy(x => (x.Rest - at).sqrMagnitude).FirstOrDefault(); if (t == null || (t.Rest - at).magnitude > 0.8f) return;
			Vector3 v = t.transform.InverseTransformPoint(b.transform.position) - t.transform.InverseTransformPoint(PetBody.Pivot.TransformPoint(t.Rest)), drawn = t.transform.InverseTransformPoint(b.Holder.position) - t.transform.InverseTransformPoint(PetBody.Pivot.TransformPoint(t.Rest));
			Log("  IN BED " + b.Kind.Name + " #" + b.Index + ", " + t.Label + " #" + t.Index + ": from its lying place " + (v * 100f).ToString("F1") + " cm, drawn " + (drawn * 100f).ToString("F1") + " cm, turned " + Mathf.DeltaAngle(t.transform.eulerAngles.y, b.Holder.eulerAngles.y).ToString("F0") + (b.Brain.InBed == t ? "" : ", NOT TAKEN FOR IN IT"));
		}

		static bool PtRoomLook(PetBody b, string when, Dictionary<string, int> seen)
		{
			string thing; float deep = PetRoom.Deep(b, out thing); string pose = b.Mood.ToString(); int n; seen.TryGetValue(pose, out n); seen[pose] = n + 1; if (deep <= PtDeep) return true;
			Log("  WRONG: " + PtSay(b) + ", turned " + b.Brain.Turned.ToString("F0") + ", " + when + ": " + (deep * 100f).ToString("F1") + " cm in " + thing + (b.Brain.Cramped ? " (it found no room)" : "")); return false;
		}

		/// <summary>All ten are set down again and again close to plots, trays, beds and posts, turned anyhow; then they sit, lie down or stand, and nothing of them may be in a thing. "look": only as they are now (also after loading, and for one who joined).</summary>
		static IEnumerator PtRoom(bool look)
		{
			var seen = new Dictionary<string, int>(); int wrong = 0;
			if (look) { for (float t = 0f; t < 30f && PtAll.Any(b => b.Skin == null); t += Time.deltaTime) yield return null; yield return new WaitForSeconds(5f); // (only those that rest: on its way one may step over the rail of a plot, its grass is inside. Each is waited for; seen by its place, for one who joined too)
				var left = PtAll.Where(b => b.Mood != PetMood.Held).ToList(); int walking = 0; var was = left.ToDictionary(b => b, b => b.transform.localPosition); var still = left.ToDictionary(b => b, b => 0f);
				for (float t = 0f; t < 40f && left.Count > 0; t += Time.deltaTime) { yield return null; foreach (PetBody b in left.ToList()) { if (b == null || b.Dead) { left.Remove(b); continue; } bool moves = (b.transform.localPosition - was[b]).magnitude > 0.0005f || b.Brain.Running && !b.Brain.AtRest; was[b] = b.transform.localPosition; still[b] = moves ? 0f : still[b] + Time.deltaTime; if (still[b] < 1.5f) continue; left.Remove(b); PtInBed(b); if (b.transform.parent != PetBody.Pivot) { wrong++; Log("  WRONG: " + PtSay(b) + ": it isn't on the raft"); } else if (!PtRoomLook(b, "at rest", seen)) wrong++; break; } }
				foreach (PetBody b in left) { walking++; string thing; float deep = PetRoom.Deep(b, out thing); Log("  still on its way after 40 s, not judged: " + PtSay(b) + (deep > PtDeep ? ", " + (deep * 100f).ToString("F1") + " cm in " + thing : "")); }
				Log((wrong == 0 && seen.Count > 0 ? "PASS" : "FAIL") + ": pets room look, " + PtAll.Count + " animals, " + wrong + " in something, " + walking + " on their way"); yield break; }
			if (!Raft_Network.IsHost) { Fail("pets room: only the host's (or CIPets room look)"); yield break; }
			foreach (PetKind k in PetKinds.All) if (k.Made && !PtAll.Any(b => b.Kind == k)) { PtPut(k, 0, k.Index); yield return null; }
			if (PetThing.Beds.Count(t => t != null && t.Placed) == 0) { PtBed(PetBedKind.Cushion, 0.3f, -1.2f, 0f); PtBed(PetBedKind.Straw, 2f, -1.2f, 30f); PtBed(PetBedKind.Perch, 3.5f, -1.2f, 0f); }
			yield return new WaitForSeconds(4f); PetFloor.Clear(); Transform pivot = PetBody.Pivot; var near = new List<Vector3>(); float at0;
			foreach (Cropplot c in PlantManager.allCropplots) if (c != null && c.transform.IsChildOf(pivot)) for (int i = 0; i < 2; i++) near.Add(pivot.InverseTransformPoint(c.transform.position)); foreach (PetThing t in PetThing.Trays.Concat(PetThing.Beds)) if (t != null && t.Placed && t.Floor.y < 0.5f) near.Add(t.Floor);
			foreach (Block b in BlockCreator.GetPlacedBlocks()) if (b != null && b.buildableItem != null && b.transform.localPosition.y < 0.5f && (b.buildableItem.UniqueName.StartsWith("Block_Pillar", StringComparison.Ordinal) || b.buildableItem.UniqueName == "Block_Stair")) near.Add(pivot.InverseTransformPoint(b.transform.position));
			Log("  " + PetRoom.Rails().Count + " rails of plots, " + near.Count + " things to be near"); if (near.Count == 0 || PetRoom.Rails().Count == 0) { Fail("pets room: needs CIPets raft"); yield break; }
			bool fed = PetWorld.StayFedForTest; PetWorld.StayFedForTest = true; var rnd = new System.Random(5); Func<float, float, float> any = (a, b) => a + (float)rnd.NextDouble() * (b - a); int downs = 0, late = 0; float ms = 0f, most = 0f; string slowest = ""; int slow = 0;
			for (int round = 0; round < 9; round++)
			{
				List<PetBody> all = PtAll; foreach (PetBody b in all) for (int i = 0; i < 30; i++) { Vector3 p = near[rnd.Next(near.Count)] + Quaternion.Euler(0f, any(0f, 360f), 0f) * Vector3.forward * any(0.1f, 1.1f); p.y += 0.05f; if (!PetFloor.Under(p, 0.4f, 0.3f, out at0) || b.Brain.InBed != null && i < 29) { if (b.Brain.InBed == null) continue; } int gc = GC.CollectionCount(0); var w = System.Diagnostics.Stopwatch.StartNew(); bool put = b.Brain.PutForTest(p, any(0f, 360f)); float took = (float)w.Elapsed.TotalMilliseconds; if (!put) continue; ms += took; downs++; if (took > most) { most = took; slowest = b.Kind.Name + ", no. " + downs + " (floor " + PetBrain.Took[0].ToString("F1") + ", room there " + PetBrain.Took[1].ToString("F1") + ", beside " + PetBrain.Took[2].ToString("F1") + ", rest " + PetBrain.Took[3].ToString("F1") + (GC.CollectionCount(0) != gc ? ", garbage collected meanwhile" : "") + ")"; } if (took > 8f) slow++; break; }
				// (looked at as it lands and for 1.5 s after it: the place it is given must be right at once, its paws too)
				var bad = new Dictionary<PetBody, KeyValuePair<float, string>>(); var from = new Dictionary<PetBody, float>(); var till = new Dictionary<PetBody, float>(); float set = Time.time; int turn = 0; yield return null; yield return null;
				while (Time.time - set < 1.5f)
				{
					PetBody b = all[turn++ % all.Count]; if (b != null && !b.Dead && b.Brain.InBed == null && b.Brain.AtRest && !b.Brain.Placing && b.Mood == PetMood.Stand) { string thing; float deep = PetRoom.Deep(b, out thing), now = Time.time - set; KeyValuePair<float, string> was; bad.TryGetValue(b, out was); if (deep > PtDeep) { if (!from.ContainsKey(b)) from[b] = now; till[b] = now; if (deep > was.Key) bad[b] = new KeyValuePair<float, string>(deep, thing + ", " + PtSay(b) + ", turned " + b.Brain.Turned.ToString("F0")); } }
					if (turn % 2 == 0) yield return null;
				}
				foreach (var x in bad) { wrong++; Log("  WRONG: just set down, " + (x.Value.Key * 100f).ToString("F1") + " cm in " + x.Value.Value + ", seen from " + from[x.Key].ToString("F2") + " to " + till[x.Key].ToString("F2") + " s after it"); }
				foreach (PetBody b in all) if (b != null && b.Brain.InBed == null && b.Brain.AtRest && b.Mood == PetMood.Stand && !bad.ContainsKey(b) && !PtRoomLook(b, "1.5 s after it was set down", seen)) wrong++;
				foreach (PetBody b in all) if (b != null) b.Brain.SettleForTest(round % 3); var wait = all.Where(b => b != null).ToDictionary(b => b, b => 0f);
				for (float t = 0f; t < 25f && wait.Count > 0; t += Time.deltaTime)
				{
					yield return null; foreach (PetBody b in wait.Keys.ToList()) { if (b == null || b.Dead || b.Brain.InBed != null) { wait.Remove(b); continue; } bool rests = b.Brain.AtRest && (round % 3 == 0 || b.Mood != PetMood.Stand); float r = rests ? wait[b] + Time.deltaTime : 0f; wait[b] = r; if (r < 1.3f) continue; wait.Remove(b); if (!PtRoomLook(b, "round " + (round + 1), seen)) wrong++; }
				}
				foreach (PetBody b in wait.Keys) if (b != null) { late++; Log("  not at rest after 25 s: " + PtSay(b)); }
			}
			PetWorld.StayFedForTest = fed; Log("  set down " + downs + " times (" + (ms / Mathf.Max(1, downs)).ToString("F1") + " ms each, " + slow + " over 8 ms, at most " + most.ToString("F1") + ": " + slowest + "), looked at: " + string.Join(", ", seen.Select(x => x.Value + " " + x.Key).ToArray()));
			bool ok = true; Check(ref ok, wrong == 0, "  " + wrong + " of " + seen.Values.Sum() + " in something, more than 2 cm"); Check(ref ok, seen.ContainsKey("Sit") && seen.ContainsKey("Sleep") && seen.ContainsKey("Stand") && late <= 5, "  all poses seen, " + late + " never came to rest"); Log((ok ? "PASS" : "FAIL") + ": pets room");
		}

		#endregion

		static IEnumerator PtNamesPart(Network_Player me, string[] a)
		{
			switch (a.Length > 1 ? a[1] : "")
			{
				case "loaded": yield return PtGuarded(PtNamesHere("loaded"), "pets names loaded"); break;
				case "joined": yield return PtGuarded(PtNamesHere("joined"), "pets names joined"); break;
				case "guest": yield return PtGuarded(PtNamesGuest(me, a.Length > 2 ? a[2] : "Bella"), "pets names guest"); break;
				case "is": { PetBody dog = PtAll.FirstOrDefault(b => b.Kind.Name == "Dog"); string want = a.Length > 2 ? a[2] : "Bella"; bool good = dog != null && dog.Name == want && dog.Tag != null && dog.Tag.Written == want; Log((good ? "PASS" : "FAIL") + ": pets names, the dog is " + (dog != null ? dog.Called : "not here")); break; }
				default: yield return PtGuarded(PtNames(me), "pets names"); break;
			}
		}
	}
}
