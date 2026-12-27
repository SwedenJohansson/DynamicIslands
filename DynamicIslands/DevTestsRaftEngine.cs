using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIRaftEngine", docs: "Dev, in game (host, a fresh world without an engine on the raft): a plan rule's 'engine=yes' (the storyline editor's tick box, item 511) - the line kept; the plan check names it when no island before it gives the engine's blueprint; no engine on the raft: its island doesn't come and the text says what is missing; an engine built: it comes against the wind; four sails open can't take the raft that way, the engine does")]
		public static void RaftEngineCommand(string[] args) { StartTest(RaftEngineRoutine()); }

		static IEnumerator RaftEngineRoutine()
		{
			Network_Player me = RAPI.GetLocalPlayer();
			Vector3? raft = CustomIslandSpawner.RaftPosition;
			if (me == null || !raft.HasValue || !Raft_Network.IsHost) { Fail("run in a world, as the host"); yield break; }
			RaftEngine.LookAgain();
			if (RaftEngine.OnRaft) { Fail("this raft has an engine already: use a fresh world"); yield break; }
			bool ok = true;
			IntroRule a = IntroRule.Parse("far | island:ciraftengine | start | receiver:700:engine=yes | | Far Isle");
			IntroRule n = IntroRule.Parse("side | island:ciraftengine | start | near:far:900:west:needs=steering:engine=yes | | ");
			IntroRule old = IntroRule.Parse("plain | island:ciraftengine | start | near:engine:400 | | ");
			Check(ref ok, a != null && a.Engine && a.Where == "receiver" && a.Distance == 700f && string.IsNullOrEmpty(a.BadDistance) && a.ToLine().Contains("receiver:700:engine=yes") && IntroRule.Parse(a.ToLine()).Engine, "engine=yes read and written back: " + (a != null ? a.ToLine() : "null"));
			Check(ref ok, n != null && n.Engine && n.Needs == "Blueprint_SteeringWheel" && n.Where == "near" && n.WhereRef == "far" && n.Distance == 900f && n.Direction == "west", "beside a needs= part, on a near rule: " + (n != null ? n.ToLine() : "null"));
			Check(ref ok, old != null && !old.Engine && old.WhereRef == "engine" && !old.ToLine().Contains("engine=yes"), "a rule near an island called 'engine' isn't one: " + (old != null ? old.ToLine() : "null"));
			yield return EnsureAlive();
			const string name = "ciraftengine";
			var s = new IslandGenSettings { Seed = 8995, Radius = 25f, Height = 5f, Trees = 0f, Bushes = 0f, Rocks = 0f, Harvest = 0f, BeachThings = 0f, Water = 0f, SeaRocks = 0f, SeaFinds = 0f, Sunken = 0f };
			IslandGenerator.CreateFile(s, name).Save(IslandSpawner.PathFor(name));
			IslandWorldState.Remove(name);
			PlanChecker.Progress p = PlanChecker.Progression(new WorldPlan { Name = "CI raft engine", Random = false, Rules = { a } }, false);
			Check(ref ok, p.NoEngine.Count == 2, "the plan check: no island before it gives the engine's or the steering wheel's blueprint (" + string.Join(", ", p.NoEngine.Select(x => x.Value).ToArray()) + ")");
			WorldPlan keep = WorldDirector.Plan;
			var made = new List<Block>();
			var sails = new List<Block>();
			try
			{
				WorldDirector.Plan = new WorldPlan { Name = "CI raft engine", Random = true, Rules = { a } };
				string why = WorldDirector.Bring(a, null, null);
				Check(ref ok, why == RaftEngine.Waits, "no engine on the raft: its island waits (" + (why ?? "it came") + ")");
				RaftEngine.Tell(a);
				yield return null;
				string text = RaftEngine.Needed("Far Isle");
				Check(ref ok, text.Contains("An engine: not on the raft yet") && StoryChain.LastBanner.Contains("against the wind"), "what the raft needs: " + text.Replace("\n", " / "));
				// (four sails, all turned against the drift: Raft adds them up)
				Raft body = ComponentManager<Raft>.Value;
				Block floor = BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem != null && b.buildableItem.UniqueName == "Block_Foundation").OrderBy(b => b.ObjectIndex).FirstOrDefault();
				Item_Base sailItem = ItemManager.GetItemByName("Placeable_Sail"), engineItem = ItemManager.GetItemByName("Placeable_MotorWheel");
				if (floor == null || body == null || engineItem == null) { Fail("raft engine: no foundation, raft or engine item"); yield break; }
				if (sailItem != null)
					for (int i = 0; i < 4; i++)
					{
						Block prefab = sailItem.settings_buildable.GetBlockPrefab(DPS.Default) ?? sailItem.settings_buildable.GetBlockPrefabs()[0];
						Block b = me.BlockCreator.CreateBlock(sailItem, UmCell(floor, i), Vector3.zero, prefab.dpsType, -1, false, 0u, 0u, 0u);
						if (b != null) { sails.Add(b); made.Add(b); }
					}
				yield return new WaitForSeconds(1f);
				foreach (Block b in sails)
				{
					Sail sail = b.GetComponentInChildren<Sail>(true);
					if (sail == null) continue;
					HarmonyLib.AccessTools.Method(typeof(Sail), "Open").Invoke(sail, null);
					// (turned until it pulls straight back)
					for (int k = 0; k < 36 && Vector3.Dot(sail.GetNormalizedDirection().normalized, -RaftEngine.Drift) < 0.99f; k++)
						HarmonyLib.AccessTools.Method(typeof(Sail), "SetRotation").Invoke(sail, new object[] { k * 10f });
				}
				yield return new WaitForSeconds(6f);
				float z = body.transform.position.z;
				yield return new WaitForSeconds(12f);
				float moved = body.transform.position.z - z;
				// (Raft moves the whole world back to the middle now and then)
				bool shifted = Mathf.Abs(moved) > 200f;
				Log("  raft: anchored " + body.IsAnchored + ", speed " + body.speed + ", direction " + body.moveDirection);
				Check(ref ok, shifted || body.IsAnchored || moved > -0.5f, sails.Count + " sails open against the drift: the raft went " + Gf(moved, "F1") + " m its way in 12 s, never back");
				foreach (Block b in sails) if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true);
				// (an engine on the raft)
				Block ep = engineItem.settings_buildable.GetBlockPrefab(DPS.Default) ?? engineItem.settings_buildable.GetBlockPrefabs()[0];
				Block eb = me.BlockCreator.CreateBlock(engineItem, UmCell(floor, 9), Vector3.zero, ep.dpsType, -1, false, 0u, 0u, 0u);
				if (eb != null) made.Add(eb);
				RaftEngine.LookAgain();
				MotorWheel m = eb != null ? eb.GetComponentInChildren<MotorWheel>() : null;
				Check(ref ok, m != null && RaftEngine.OnRaft, "an engine built: seen on the raft");
				if (m == null) yield break;
				why = WorldDirector.Bring(a, null, null);
				Check(ref ok, why == null, "now its island comes (" + (why ?? "on its way") + ")");
				IslandWorldState.Entry e = null;
				for (float t = 0f; t < 30f && (e == null || e.Root == null); t += 0.5f) { e = IslandWorldState.Islands.LastOrDefault(i => i.HostName == name && i.Rule == "far"); yield return new WaitForSeconds(0.5f); }
				if (e == null) { Fail("raft engine: the island did not come"); yield break; }
				Vector3 to = e.Position - CustomIslandSpawner.RaftPosition.Value;
				float off = Vector2.Angle(new Vector2(-RaftEngine.Drift.x, -RaftEngine.Drift.z), new Vector2(to.x, to.z));
				Check(ref ok, off <= 61f, "it lies against the wind: " + Gf(off, "F0") + " deg off it, " + Gf(new Vector2(to.x, to.z).magnitude, "F0") + " m away");
				// (and the engine takes the raft there: fuel in, its lever on, pushing back)
				m.FuelTank.SetTankAmount(m.FuelTank.maxCapacity);
				yield return new WaitForSeconds(0.5f);
				if (!m.engineSwitchOn) m.ToggleEngine();
				if (Vector3.Dot(m.PushDirection, -RaftEngine.Drift) < 0f) m.InversePushDirection();
				yield return new WaitForSeconds(8f);
				float before = Vector2.Distance(new Vector2(body.transform.position.x, body.transform.position.z), new Vector2(e.Position.x, e.Position.z));
				yield return new WaitForSeconds(15f);
				float after = Vector2.Distance(new Vector2(body.transform.position.x, body.transform.position.z), new Vector2(e.Position.x, e.Position.z));
				Log("  raft: anchored " + body.IsAnchored + ", engine on " + m.MotorState + ", push " + m.PushDirection + ", motors " + RaftVelocityManager.MotorDirection);
				Check(ref ok, body.IsAnchored || after < before - 5f, "the engine takes the raft there: " + Gf(before, "F0") + " m away, 15 s later " + Gf(after, "F0") + " m");
			}
			finally
			{
				foreach (Block b in made) if (b != null) BlockCreator.RemoveBlockNetwork(b, null, true);
				RaftEngine.LookAgain();
				WorldDirector.Plan = keep;
				IslandWorldState.Remove(name);
			}
			if (ok) Log("PASS: raft engine"); else Fail("raft engine");
		}
	}
}
