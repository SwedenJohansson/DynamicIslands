using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using DynamicIslands.Editor;
using RaftModLoader;

namespace DynamicIslands
{
	// The raft's part of a guide video (12-26): "raft ..." lines of a CIGuideFilm script, for a film about a storyline: a
	// raft with a second floor and a real, working Receiver, its frequency dialled digit by digit, the way to the island.
	public static partial class DevTests
	{
		static Raft GfRaftOf() { return UnityEngine.Object.FindObjectOfType<Raft>(); }

		static Block GfBlock(string item, Vector3 pos, float yaw)
		{
			Network_Player me = RAPI.GetLocalPlayer(); Item_Base it = ItemManager.GetItemByName(item);
			if (me == null || it == null) { gfBad++; Log("  GUIDE: no item " + item); return null; }
			return me.BlockCreator.CreateBlockCheat(it, pos, new Vector3(0f, yaw, 0f), DPS.Default, -1);
		}

		static Reciever GfReceiver() { return Reciever.AllRecievers != null ? Reciever.AllRecievers.FirstOrDefault(r => r != null && r.gameObject.scene.IsValid()) : null; }

		/// <summary>The island of a plan's rule in this world (its id), or null while it hasn't come.</summary>
		static IslandWorldState.Entry GfRuleIsland(string rule) { return IslandWorldState.Islands.FirstOrDefault(e => e != null && string.Equals(e.Rule, rule, StringComparison.OrdinalIgnoreCase)); }

		static IEnumerator GfRaft(string[] t, string rest)
		{
			Network_Player me = RAPI.GetLocalPlayer(); Raft raft = GfRaftOf();
			if (me == null || raft == null) { gfBad++; Log("  GUIDE: 'raft' needs a world"); yield break; }
			Transform root = me.transform.root != me.transform && me.transform.parent != null ? me.transform.parent : raft.transform;
			switch (t[0])
			{
				case "block": GfBlock(t[1], new Vector3(GfF(t[2]), GfF(t[3]), GfF(t[4])), t.Length > 5 ? GfF(t[5]) : 0f); yield return GfFrames(2); break; // raft block <item> x y z [yaw]
				case "tower": // raft tower x z storeys [film frames a storey] [bridge]: a ladder tower from the deck, as builders put up to a floating island; its top has a floor and so many boards on towards + z
				{
					float x = GfF(t[1]), z = GfF(t[2]); int n = int.Parse(t[3]), gap = t.Length > 4 ? int.Parse(t[4]) : 3, over = t.Length > 5 ? int.Parse(t[5]) : 0;
					for (int k = 0; k < n; k++)
					{
						for (int c = 0; c < 4; c++) GfBlock("Block_Pillar_Wood", new Vector3(x + (c % 2 == 0 ? -0.75f : 0.75f), 2.42f * k, z + (c < 2 ? -0.75f : 0.75f)), 0f);
						GfBlock("Block_Ladder", new Vector3(x, 2.42f * k, z + 0.75f), 0f); yield return GfFrames(gap);
					}
					for (int k = 0; k <= over; k++) { GfBlock("Block_Floor_Wood", new Vector3(x, 2.42f * n, z + 1.5f * (k + 1)), 0f); yield return GfFrames(2); }
					break;
				}
				case "list": foreach (Block b in BlockCreator.GetPlacedBlocks()) if (b != null) Log("GUIDE block " + (b.buildableItem != null ? b.buildableItem.UniqueName : b.name) + " " + b.transform.localPosition.ToString("F2") + " " + b.transform.localEulerAngles.ToString("F0")); break;
				case "battery": // a full battery in the Receiver
				{
					Reciever r = GfReceiver(); Item_Base bat = ItemManager.GetItemByName("Battery");
					if (r == null || r.battery == null || bat == null) { gfBad++; Log("  GUIDE: no Receiver or battery"); break; }
					r.battery.Insert(me, bat.MaxUses); yield return GfFrames(4); break;
				}
				case "book": // raft book <rule>|end|first|off [secs]: Raft's notebook open at that island's tab, held so long
				{
					NoteBookUI ui = me.NoteBookUI; if (ui == null) { gfBad++; Log("  GUIDE: no notebook"); break; }
					bool show = t[1] != "off"; if (ui.isDisplayed != show) ui.SetBookActive(show);
					int page = t[1] == "first" ? 0 : t[1] == "end" ? QuestBook.FirstPageOfStep("end") : show ? StoryChain.Steps.Where(q => string.Equals(StoryChain.RuleIdOf(q), t[1], StringComparison.OrdinalIgnoreCase)).Select(q => QuestBook.FirstPageOfStep(q)).DefaultIfEmpty(-1).First() : -2;
					if (page == -1) { gfBad++; Log("  GUIDE: no tab of " + t[1]); } else if (page >= 0) ui.FlipToPageLocally((uint)page);
					yield return GfFrames(t.Length > 2 ? Mathf.RoundToInt(GfF(t[2]) * 30f) : 2); break;
				}
				case "walk": if (!gfPlaying) { gfPlaying = true; DynamicIslands.instance.StartCoroutine(GfHead()); } yield return GfGo(me, t); break; // raft walk x z [x z ...] [look x z h] [speed s]
				case "on": case "off": // the Receiver's battery switched on or off, as with a press on its lever
				{
					Reciever r = GfReceiver(); if (r == null || r.battery == null) { gfBad++; Log("  GUIDE: no Receiver to switch " + t[0]); break; }
					r.battery.On = t[0] == "on"; yield return GfFrames(4); Log("GUIDE receiver " + (r.battery.On ? "on" : "off")); break;
				}
				case "origin": // raft origin receiver|0: what the places of at, look and cam are measured from (the head start lies a cell this way or that)
				{
					Reciever r = GfReceiver(); if (t[1] == "receiver" && r == null) { gfBad++; Log("  GUIDE: no Receiver"); break; }
					gfRaftO = t[1] == "receiver" ? r.transform.localPosition : Vector3.zero; Log("GUIDE raft origin " + gfRaftO.ToString("F2")); break;
				}
				case "receiver": // what Raft says about it
				{
					Reciever r = GfReceiver(); if (r == null) { gfBad++; Log("  GUIDE: no Receiver"); break; }
					Log("GUIDE receiver at " + r.transform.localPosition.ToString("F2") + " height ok " + r.HasCorrectAltitude + ", signal " + r.hasSignal + ", battery " + (r.battery != null && r.battery.CanGiveElectricity) + ", number " + (r.CurrentFrequency != null ? string.Concat(r.CurrentFrequency.numbers.Select(n => n.ToString()).ToArray()) : "-") + "; island dots " + IslandRadar.DotsOf(r).Count(d => d != null && d.gameObject.activeSelf));
					foreach (Reciever_Antenna a in r.antennas) if (a != null) Log("GUIDE   antenna " + a.transform.localPosition.ToString("F2") + " ok " + a.HasValidConnection + " (near " + a.toCloseToReciever + ", far " + a.toFarAwayFromReciever + ", near another " + a.toCloseToOtherAntenna + ", height " + a.onSameAltitudeAsReciever + ")");
					break;
				}
				case "frequency": Log("GUIDE frequency of " + t[1] + ": " + (StoryChain.FrequencyOf(t[1]) ?? "none")); break;
				case "number": // raft number <rule> <1234>: this world's number for that island (the film shows the same one as the notebook preview)
				{
					int i = StoryChain.Frequencies.FindIndex(kv => kv.Key.Equals(t[1], StringComparison.OrdinalIgnoreCase)); if (i < 0) { gfBad++; Log("  GUIDE: no number of " + t[1]); break; }
					int[] was = StoryChain.Frequencies[i].Value; string old = StoryChain.FrequencyOf(t[1]);
					if (RecieverFrequency.AllFrequencies != null) foreach (RecieverFrequency f in RecieverFrequency.AllFrequencies) if (f != null && f.numbers != null && f.numbers != was && f.numbers.SequenceEqual(was)) for (int k = 0; k < 4; k++) f.numbers[k] = t[2][k] - '0';
					for (int k = 0; k < 4; k++) was[k] = t[2][k] - '0';
					QuestBook.Refresh(); Log("GUIDE number of " + t[1] + ": " + old + " -> " + StoryChain.FrequencyOf(t[1])); break;
				}
				case "dial": yield return GfDial(t[1], t.Length > 2 ? int.Parse(t[2]) : 5); break; // raft dial <rule|1234> [film frames a press]
				case "at": // raft at x y z - the player's feet, in the raft's own directions
				{
					Vector3 p = raft.transform.TransformPoint(gfRaftO + new Vector3(GfF(t[1]), GfF(t[2]), GfF(t[3])));
					PlayerMove.To(me, p + Vector3.up * (me.transform.position.y - me.FeetPosition.y + 0.05f), ControllerType.Ground); yield return GfFrames(3); break;
				}
				case "look": // raft look x y z [seconds] - in the raft's own directions; raft look <rule> [seconds]: the island
				{
					float n; bool point = t.Length > 3 && float.TryParse(t[1], NumberStyles.Float, CultureInfo.InvariantCulture, out n); int k = point ? 4 : 2;
					float s = t.Length > k ? GfF(t[k]) : 1f; Vector3 rel = point ? gfRaftO + new Vector3(GfF(t[1]), GfF(t[2]), GfF(t[3])) : Vector3.zero; string rule = t[1];
					if (!gfPlaying) { gfPlaying = true; DynamicIslands.instance.StartCoroutine(GfHead()); }
					gfLookTime = s / 3.2f;
					if (point) gfLook = () => raft != null ? raft.transform.TransformPoint(rel) : (Vector3?)null;
					else gfLook = () => { IslandWorldState.Entry e = GfRuleIsland(rule); return e != null ? e.Position + Vector3.up * 12f : (Vector3?)null; };
					yield return GfFrames(Mathf.RoundToInt(s * 30f)); break;
				}
				case "sail": yield return GfSail(raft, t[1], GfF(t[2]), GfF(t[3])); break; // raft sail <rule> <metres from its middle at the end> <seconds>
				case "jump": // raft jump <rule> <metres from its middle> [compass way it lies in from the island]: there at once, between two shots
				{
					IslandWorldState.Entry e = GfRuleIsland(t[1]); if (e == null) { gfBad++; Log("  GUIDE: no island of " + t[1]); break; }
					Vector3 d = t.Length > 3 ? Quaternion.Euler(0f, GfF(t[3]), 0f) * Vector3.forward : Flat(raft.body.position - e.Position).normalized;
					Vector3 to = e.Position + d * GfF(t[2]); to.y = raft.body.position.y; Vector3 by = to - raft.body.position;
					bool on = me.transform.IsChildOf(raft.transform) || me.PersonController.HasRaftAsParent; raft.body.position = to; raft.transform.position = to;
					if (!on) me.transform.position += by;
					yield return GfFrames(5); break;
				}
				case "turn": raft.body.rotation = Quaternion.Euler(0f, GfF(t[1]), 0f); raft.transform.rotation = raft.body.rotation; yield return GfFrames(2); break;
				case "cam": // raft cam x y z lx ly lz  x y z lx ly lz secs - a camera that goes along with the raft (its place, not its turns)
				{
					float[] v = t.Skip(1).Select(GfF).ToArray(); float secs = v[v.Length - 1]; Func<int, Vector3> at = i => new Vector3(v[i], v[i + 1], v[i + 2]);
					RecPath(s => { float e = Mathf.Clamp01(s / secs); e = e * e * (3f - 2f * e); Vector3 o = raft.transform.position + gfRaftO; return new Pose(o + Vector3.Lerp(at(0), at(6), e), o + Vector3.Lerp(at(3), at(9), e)); });
					yield return RecHold(secs); break;
				}
				default: gfBad++; Log("  GUIDE: 'raft " + t[0] + "' is no command"); break;
			}
		}

		static Vector3 gfRaftO;

		/// <summary>The Receiver's own buttons pressed till it shows the number: down/up on a digit, then on to the next one.</summary>
		static IEnumerator GfDial(string what, int gap)
		{
			Reciever r = GfReceiver(); string f = what.Length == 4 && what.All(char.IsDigit) ? "#" + what : StoryChain.FrequencyOf(what);
			if (r == null || f == null || r.CurrentFrequency == null) { gfBad++; Log("  GUIDE: can't dial " + what); yield break; }
			int[] want = f.Substring(1).Select(c => c - '0').ToArray();
			for (int d = 0; d < want.Length; d++)
			{
				while (r.FrequencyNumberIndex != d) { CallPrivate(r, "OnButtonCyclePressed"); yield return GfFrames(gap + 3); }
				int up = (want[d] - r.CurrentFrequency.numbers[d] + 10) % 10; bool down = up > 5; int n = down ? 10 - up : up;
				for (int k = 0; k < n; k++) { CallPrivate(r, down ? "OnButtonDownPressed" : "OnButtonUpPressed"); yield return GfFrames(gap); }
			}
			yield return GfFrames(3);
			string now = string.Concat(r.CurrentFrequency.numbers.Select(q => q.ToString()).ToArray());
			if (now != f.Substring(1)) { gfBad++; Log("  GUIDE: the Receiver shows " + now + ", not " + f); } else Log("GUIDE dialled " + f);
		}

		/// <summary>The raft sails straight for a rule's island, softly off and softly in, everyone on board with it.</summary>
		static IEnumerator GfSail(Raft raft, string rule, float end, float secs)
		{
			for (int k = 0; k < 600 && GfRuleIsland(rule) == null; k++) { hbProg++; yield return null; }
			IslandWorldState.Entry e = GfRuleIsland(rule); if (e == null) { gfBad++; Log("  GUIDE: no island of " + rule); yield break; }
			float far = Flat(raft.body.position - e.Position).magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(secs * 30f)); float was = 0f;
			for (int i = 1; i <= n; i++)
			{
				float s = i / (float)n, w = (s * s * (3f - 2f * s)) * (far - end); Vector3 d = Flat(e.Position - raft.body.position).normalized;
				raft.body.position += d * (w - was); was = w; hbProg++;
				yield return null;
			}
			raft.body.velocity = Vector3.zero; Log("GUIDE sailed " + (far - end).ToString("F0") + " m to " + rule);
		}
	}
}
