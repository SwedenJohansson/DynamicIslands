using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// The library content's play tests: a saved island brought into a world and played as a player would, from a
	/// script (Mods\DynamicIslands\recipes\&lt;name&gt;.play; the sources are in the repository's content\tests). Positions
	/// are metres from the island's land middle, as in its recipe. Steps:
	///   island &lt;name&gt; [keep]           the island brought ahead of the raft (removed at the end unless kept)
	///   stand | at x z [y=|h=]          the player on its highest gentle spot / at a point (on what is there, y= above it,
	///                                   h= above the sea)
	///   walk x z to x z [to x z ...]    walked with Raft's own controller (no jumping, no flying): it must get there
	///   climb x z h=                    the player at a ladder's foot: Raft's controller takes hold of the ladder
	///   zone id | read title | open title | openat x z | use name | kill label | catch label [n]
	///   reach title                     a chest the player can open from where the walk left them (Raft's use reach,
	///                                   2.5 m from the eye, nothing in between) - "open" puts the player next to it
	///   air id                          a diver in an air pocket (a shown zone with Air): breath back to full
	///   expect step n | story id n | shown name | hidden name | message text | item name n | animals label n | stand x z h= |
		///                                   height h (the player, above the sea); use name stay: used where the player stands
	///   wait s | wait covers (until the caves' hill and the rock over the dens' mouths stand, 120 s at most) | log text | hour h | picture file x y z lookx looky lookz (Raft's camera, its water - for the guide;
	///                                   heights above the sea, or "+h" above what is below)
	/// A world plan's test plays its story the same way (only in a test world 'CI ...'):
	///   plan &lt;name&gt; | plan end          the world gets the plan from its start / the world's story back to Raft's
	///   note &lt;Raft story island&gt;        Raft's note that gives that island's frequency read (the Receiver's own: RadioTower)
	///   tune &lt;rule&gt;                     the Receiver tuned to a plan island's frequency: it comes, and "island &lt;name&gt;"
	///                                   (an island's own test, included) plays the one the plan brought
	///   arrive &lt;rule&gt;                   the island a rule brings by itself (ahead, near another one) comes and is played
	///   sail km                         the raft has sailed that much further (a plan's km rules: its side trips)
	///   expect chain &lt;rule|Raft island&gt; done|unlocked|locked     its place in the story
	/// </summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIPlay", docs: "Dev, world (host, a test world 'CI ...'): plays a library island from Mods\\DynamicIslands\\recipes\\<name>.play - the island brought into the world, walked, climbed, its quest done step by step with checks. CIPlay <name>")]
		public static void PlayCommand(string[] args)
		{
			if (args == null || args.Length == 0) { Fail("CIPlay <name>"); return; }
			StartTest(PlayKeptRoutine(string.Join(" ", args)));
		}

		/// <summary>How fast a play's own time runs (CIPace; 1 = as in the game): the test round walks, opens doors and waits for timers
		/// faster. What takes real time - an island coming in, a picture - always runs at 1, and a play that fails is
		/// done again at 1 by the list's runner before it counts.</summary>
		static float playPace = 1f;
		static float paceFrom;
		/// <summary>The steps that may run faster: the player's own doings and the island's behaviours.</summary>
		static readonly HashSet<string> PlayPaceVerbs = new HashSet<string> { "at", "walk", "swim", "climb", "climbdown", "climbup", "zone", "read", "open", "openat", "use", "code", "term", "give", "takeall", "empty", "kill", "expect", "fire", "reach", "wear", "unwear", "hide", "show", "offset", "log" };

		/// <summary>The time scale for the play's line li. A wait takes the pace of what it waits for: 1 before a picture.</summary>
		static float PlayPaceAt(List<RLine> lines, int li, string verb)
		{
			if (playPace <= 1f || ComponentManager<Raft_Network>.Value.remoteUsers.Count > 1) return 1f;
			// (the island's rock, animals and their ground are still being made: real time)
			if (Time.realtimeSinceStartup - paceFrom < 12f) return 1f;
			for (int k = li; k < lines.Count && (verb == "wait" || verb == "log" || verb == "at"); k++) verb = Tokens(lines[k].Text.Trim())[0].ToLowerInvariant();
			// (a swimmer is carried up by the water each frame: at 3 it hung over the first deep point, The Foundation Piles)
			if (verb == "swim") return Mathf.Min(playPace, 1.5f);
			return verb == "wait" || verb == "at" || PlayPaceVerbs.Contains(verb) ? playPace : 1f;
		}

		[ConsoleCommand(name: "CIPace", docs: "Dev: how fast the time runs in plays (CIPace 3; 1 = as in the game; pictures and loading always 1). 'CIPace 3 clear' also takes away the islands an earlier play kept, for the next play in the same world.")]
		public static void PaceCommand(string[] args)
		{
			float p;
			if (args != null && args.Length > 0 && float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out p)) playPace = Mathf.Clamp(p, 1f, 5f);
			Time.timeScale = 1f;
			if (args == null || !args.Contains("clear")) { Log("PASS: pace " + playPace); return; }
			StartTest(PaceClear());
		}

		static IEnumerator PaceClear()
		{
			var left = IslandWorldState.Islands.Select(e => e.Id).ToList();
			OnRaftCommand();
			if (left.Count > 0) yield return RemoveIslandsAndWait(left);
			playEntry = null;
			Log("PASS: pace " + playPace + ", " + left.Count + " island(s) taken away");
		}

		static IslandWorldState.Entry playEntry;
		static readonly Dictionary<string, List<Vector3>> animalsSeen = new Dictionary<string, List<Vector3>>();

		/// <summary>animalsmoved's measure (fix1107): each animal's own start (at the last expect animals of its label) and the
		/// furthest it got from it, sampled every 0.2 s - only its place at the check missed a rat that ran off and came back
		/// (the_abyss_rats: "moved 0.8 m", a rat wandering round its den).</summary>
		static readonly Dictionary<string, Dictionary<AI_NetworkBehaviour, Vector3>> animalsStart = new Dictionary<string, Dictionary<AI_NetworkBehaviour, Vector3>>();
		static readonly Dictionary<string, Dictionary<AI_NetworkBehaviour, float>> animalsFurthest = new Dictionary<string, Dictionary<AI_NetworkBehaviour, float>>();
		static readonly Dictionary<string, int> animalsSampleRun = new Dictionary<string, int>();

		static void AnimalsSample(string label)
		{
			Dictionary<AI_NetworkBehaviour, Vector3> st;
			Dictionary<AI_NetworkBehaviour, float> far;
			if (!animalsStart.TryGetValue(label, out st) || !animalsFurthest.TryGetValue(label, out far)) return;
			foreach (KeyValuePair<AI_NetworkBehaviour, Vector3> kv in st.ToList())
				if (kv.Key != null) far[kv.Key] = Mathf.Max(far[kv.Key], Vector3.Distance(kv.Value, kv.Key.transform.position));
		}

		static IEnumerator AnimalsSampler(string label, int run)
		{
			// (until the label is counted again; at most 10 minutes)
			for (float t = 0f; t < 600f && animalsSampleRun[label] == run; t += 0.2f)
			{
				AnimalsSample(label);
				yield return new WaitForSeconds(0.2f);
			}
		}

		/// <summary>How far an animal's feet are over the first thing under them that is not itself (-1: nothing within 3 m).</summary>
		static float AnimalFloorGap(AI_NetworkBehaviour a)
		{
			Vector3 from = a.transform.position + Vector3.up * 0.5f;
			float best = -1f;
			foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 3.5f, ~0, QueryTriggerInteraction.Ignore))
				if (!h.collider.transform.IsChildOf(a.transform) && (best < 0 || h.distance < best)) best = h.distance;
			return best < 0 ? -1f : Mathf.Max(0f, best - 0.5f);
		}
		[ConsoleCommand(name: "CINavBoxes", docs: "Dev: CINavBoxes on|off - the animals' ground takes low things (snowdrifts, flat rocks) as plain boxes, as before 12-26, for islands that come after this (to compare with CINavHover)")]
		public static void NavBoxesCommand(string[] args)
		{
			CreatureSpawner.NavLowAsBoxes = args == null || args.Length == 0 || args[0] != "off";
			Log("PASS: low things in the animals' ground " + (CreatureSpawner.NavLowAsBoxes ? "as boxes (the old way)" : "by their real shape"));
		}

		[ConsoleCommand(name: "CINavHover", docs: "Dev, in a play on an island whose animals are there: CINavHover [most=0.6] - how high the ground animals walk on (NavMesh) lies over what can be seen under it: the share over 0.45 m and over [most], and the worst places with what stands there")]
		public static void NavHoverCommand(string[] args)
		{
			if (playEntry == null || playEntry.Root == null) { Fail("CINavHover (in a play, on an island)"); return; }
			float most = args != null && args.Length > 0 ? F(args[0]) : 0.6f;
			Physics.SyncTransforms();
			UnityEngine.AI.NavMeshTriangulation tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
			int n = 0, some = 0, over = 0;
			var worst = new List<KeyValuePair<float, Vector3>>();
			// (only places the island's animals get to from where they live, asked once per 3 m)
			var homes = UnityEngine.Object.FindObjectsOfType<AI_NetworkBehaviour>().Where(x => Vector3.Distance(x.transform.position, playEntry.Position) < 300f)
				.Select(x => new KeyValuePair<AI_NetworkBehaviour, UnityEngine.AI.NavMeshAgent>(x, x.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>(true) ?? x.GetComponentInParent<UnityEngine.AI.NavMeshAgent>())).Where(x => x.Value != null).ToList();
			var known = new Dictionary<Vector3Int, bool>(); var path = new UnityEngine.AI.NavMeshPath();
			Func<Vector3, bool> reached = p =>
			{
				Vector3Int k = Vector3Int.RoundToInt(p / 3f); bool r;
				if (known.TryGetValue(k, out r)) return r;
				return known[k] = homes.Count == 0 || homes.Any(x =>
				{
					var f = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = x.Value.agentTypeID, areaMask = -1 }; UnityEngine.AI.NavMeshHit from, to;
					return UnityEngine.AI.NavMesh.SamplePosition(p, out to, 0.5f, f) && UnityEngine.AI.NavMesh.SamplePosition(x.Key.transform.position, out from, 2f, f)
						&& UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position, f, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
				});
			};
			for (int i = 0; i + 2 < tri.indices.Length && n < 60000; i += 3)
			{
				Vector3 a = tri.vertices[tri.indices[i]], b = tri.vertices[tri.indices[i + 1]], c = tri.vertices[tri.indices[i + 2]];
				Vector3 at = playEntry.Position;
				if (new Vector2(a.x - at.x, a.z - at.z).magnitude > 300f || a.y < at.y - 3f) continue; // (another island's; the sea floor's)
				float area = Vector3.Cross(b - a, c - a).magnitude / 2f;
				int k = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(area) / 0.7f), 1, 40);
				for (int u = 0; u < k; u++)
					for (int v = 0; v < k - u; v++)
					{
						float fu = (u + 0.33f) / k, fv = (v + 0.33f) / k;
						Vector3 p = a + (b - a) * fu + (c - a) * fv;
						// (the triangles are the outline only: the height an animal walks at is the finer mesh's)
						UnityEngine.AI.NavMeshHit real;
						if (!UnityEngine.AI.NavMesh.SamplePosition(p, out real, 4f, -1) || new Vector2(real.position.x - p.x, real.position.z - p.z).magnitude > 0.3f) continue;
						p = real.position;
						float best = 99f;
						foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 0.6f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore))
							if (h.distance < best && h.collider.GetComponentInParent<AI_NetworkBehaviour>() == null && h.collider.GetComponentInParent<Network_Player>() == null) best = h.distance;
						float gap = best > 50f ? 0f : best - 0.6f; // (nothing at all: the ray began under a slope's ground)
						n++;
						if (gap > 0.45f && !reached(p)) continue;
						if (gap > 0.45f) some++;
						if (gap > most) { over++; worst.Add(new KeyValuePair<float, Vector3>(gap, p)); }
					}
			}
			var shown = new List<Vector3>();
			foreach (var w in worst.OrderByDescending(x => x.Key))
			{
				if (shown.Count >= 12) break;
				if (shown.Any(q => Vector3.Distance(q, w.Value) < 4f)) continue;
				shown.Add(w.Value);
				string by = string.Join(", ", Physics.OverlapSphere(w.Value, 1.5f, ~0, QueryTriggerInteraction.Ignore).Where(c => !(c is TerrainCollider)).Select(c => c.name).Distinct().Take(4));
				Vector3 r = w.Value - playEntry.Position;
				Log("  " + w.Key.ToString("0.00") + " m at " + (r.x + playOffset.x).ToString("0.0") + " " + (r.z + playOffset.y).ToString("0.0") + " h=" + r.y.ToString("0.0") + ": " + (by.Length > 0 ? by : "nothing"));
			}
			foreach (var g in CreatureSpawner.NavStillBoxes.Where(c => c != null).GroupBy(c => c.name + (c.transform.parent != null ? " of " + c.transform.parent.name : "")).OrderByDescending(g => g.Count()).Take(12))
				Log("  still a box: " + g.Count() + " " + g.Key + " " + g.First().bounds.size.ToString("F1"));
			Log((n > 0 ? "PASS" : "FAIL") + ": animals' ground over what is seen: " + n + " places, " + (100f * some / Mathf.Max(1, n)).ToString("0.0") + "% over 0.45 m, " + (100f * over / Mathf.Max(1, n)).ToString("0.0") + "% over " + most.ToString("0.##") + " m (where the " + homes.Count + " animals get to)");
		}
		// Raft story blueprints the player held during this play (hands are emptied at each island: 'expect blueprints' counts these)
		static readonly HashSet<string> playBlueprints = new HashSet<string>();
		// (Hazards.Taken at the play's start or its last expect hurt / unhurt)
		static float playHurtFrom;
		static void NotePlayBlueprints(Network_Player me)
		{
			if (me == null || me.Inventory == null) return;
			ScrambledBlueprints.Read();
			foreach (string bp in ScrambledBlueprints.OnIslands.Keys) if (me.Inventory.GetItemCount(bp) > 0) playBlueprints.Add(bp);
		}

		/// <summary>A world plan's test is playing ("plan" step): "island" plays the island the plan brought.</summary>
		static bool planMode;

		/// <summary>A point of the played island (metres from its land middle) in the world.</summary>
		/// <summary>The strongest terrain ground texture under a world point (its name), or "-" off every terrain.</summary>
		static string GroundPaintAt(Vector3 p)
		{
			foreach (Terrain t in Terrain.activeTerrains)
			{
				TerrainData td = t.terrainData;
				if (td == null || td.terrainLayers == null || td.alphamapLayers == 0) continue;
				float u = (p.x - t.transform.position.x) / td.size.x, v = (p.z - t.transform.position.z) / td.size.z;
				if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
				int ar = td.alphamapResolution, ax = Mathf.Clamp((int)(u * ar), 0, ar - 1), az = Mathf.Clamp((int)(v * ar), 0, ar - 1), best = 0;
				float[,,] a = td.GetAlphamaps(ax, az, 1, 1);
				for (int l = 1; l < td.alphamapLayers; l++) if (a[0, 0, l] > a[0, 0, best]) best = l;
				TerrainLayer tl = best < td.terrainLayers.Length ? td.terrainLayers[best] : null;
				return (tl != null && tl.diffuseTexture != null ? tl.diffuseTexture.name : "layer" + best) + ":" + a[0, 0, best].ToString("F2", CultureInfo.InvariantCulture);
			}
			return "-";
		}
		static Vector3 PlayPoint(float x, float z) { return playEntry.Position + new Vector3(x - playOffset.x, 0f, z - playOffset.y); }

		/// <summary>How far the island's land centre lies from its recipe's origin ("offset" step; the recipe logs it when it
		/// saves): a world spawns an island by its land centre, the recipe's points are from its origin.</summary>
		static Vector2 playOffset;

		/// <summary>The top of what is at a point (land, a deck, a roof), below a height.</summary>
		// A keypad high up (Riverfork's crane pad on its jib, 46 m over the ground): PutPlayerNear stands the player on the
		// terrain, past CodeLock's 8 m - stand them on what is under the pad instead, as a player who climbed there would.
		static void PutPlayerByHighPad(Transform pad)
		{
			Network_Player player = RAPI.GetLocalPlayer();
			if (player == null || pad == null || Vector3.Distance(player.transform.position, pad.position) <= 6f) return;
			foreach (Vector3 side in new[] { new Vector3(0.9f, 0f, 0f), new Vector3(-0.9f, 0f, 0f), new Vector3(0f, 0f, 0.9f), new Vector3(0f, 0f, -0.9f) })
			{
				RaycastHit[] hits = Physics.RaycastAll(pad.position + side + Vector3.up * 1.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
				foreach (RaycastHit h in hits.OrderBy(x => x.distance))
				{
					if (h.collider.transform.IsChildOf(pad) || h.collider.transform.IsChildOf(player.transform)) continue;
					PlayerMove.To(player, h.point + Vector3.up * 1.2f);
					return;
				}
			}
		}

		static float PlaySurface(Vector3 p, float below = 400f, bool inCave = false)
		{
			if (inCave)
			{
				// (a cave's mountain over the spot with room under it: the walk starts in the cave, not on the hill over it - AU83,
				// Ironreef's Bear Hall)
				// (each surface down, one after another: RaycastAll gives each collider once - a cave piece's roof, not its floor
				// under it - and the walk started on the ground let down under that floor, X7: Ironreef's Bear Hall again)
				var hits = new List<RaycastHit>();
				Vector3 from = new Vector3(p.x, below, p.z);
				RaycastHit down;
				while (hits.Count < 40 && DownPastPlayers(from, from.y + 300f, out down))
				{
					hits.Add(down);
					from = down.point + Vector3.down * 0.02f;
				}
				if (hits.Count > 0 && hits[0].collider.name == CaveMountain.SkinName)
				{
					RaycastHit under = hits.Skip(1).FirstOrDefault(h => h.point.y < hits[0].point.y - 2.5f && h.collider.name != CaveMountain.SkinName);
					if (under.collider != null) return under.point.y;
				}
				// (a dug tunnel under the spot - 11-05: the first surface down with the passage over it, its floor - not the hill
				// over the tunnel; Ironreef's plays worked round it with below=)
				// (below= just over a floor means that floor: a dome's floor over an ice cave - Yesterday's Winter, 12-20)
				if (below < 399f && hits.Count > 0 && hits[0].point.y > below - 3f && hits[0].collider.name != CaveMountain.SkinName) return hits[0].point.y;
				if (DigTunnel.AnyLive)
					foreach (RaycastHit dh in hits)
						if (DigTunnel.InPassage(dh.point + Vector3.up * 0.6f)) return dh.point.y;
			}
			RaycastHit hit;
			return DownPastPlayers(new Vector3(p.x, below, p.z), below + 300f, out hit) ? hit.point.y : playEntry.Position.y;
		}

		/// <summary>The first surface straight down, through any player (11-06: 'expect stand' at Shelter Atoll's blast gate
		/// read 3.1-3.2 m instead of the landing's 1.68 on and off - its ray met the top of the walker's own body when the
		/// walk had stopped right on the point, and the deck under it when a little to one side).</summary>
		static bool DownPastPlayers(Vector3 from, float dist, out RaycastHit hit)
		{
			for (int i = 0; i < 8; i++)
			{
				if (!Physics.Raycast(from, Vector3.down, out hit, dist, ~0, QueryTriggerInteraction.Ignore)) return false;
				if (hit.collider.GetComponentInParent<Network_Player>() == null) return true;
				float past = from.y - hit.point.y + 0.02f;
				from.y -= past;
				dist -= past;
			}
			hit = default(RaycastHit);
			return false;
		}

		/// <summary>Ends the mod's timed suit and takes off Raft's hazmat suit (a play starts without one).</summary>
		static void TakeOffSuit(Network_Player p)
		{
			Hazards.SuitUntil = 0f;
			try { if (p != null && p.HazmatSuit != null && p.HazmatSuit.Equipped) p.HazmatSuit.UnEquip(); } catch (Exception ex) { Log("  (hazmat suit off: " + ex.Message + ")"); }
		}

		[ConsoleCommand(name: "CIPlaySuitReset", docs: "Dev, in a world: a suit put on before a play is off when the next play starts (w16F: a 180 s suit carried from one play into the next)")]
		public static void PlaySuitResetCommand() { StartTest(PlaySuitResetRoutine()); }

		static IEnumerator PlaySuitResetRoutine()
		{
			if (!LoadSceneManager.IsGameSceneLoaded) { Fail("play suit reset: in a world"); yield break; }
			Network_Player p = RAPI.GetLocalPlayer();
			Hazards.PutOnSuit("180");
			yield return null;
			bool before = Hazards.SuitOn(p);
			TakeOffSuit(p);
			yield return null;
			bool after = Hazards.SuitOn(p);
			if (before && !after && Hazards.SuitUntil == 0f) Log("PASS: play suit reset (a 180 s suit was on, and off after a play's start)");
			else Fail("play suit reset: on before " + before + ", on after " + after);
		}

		/// <summary>CIPlay's modes (12-20, quests played as players do, not only straight): "reloads" - the world saved,
		/// left and loaded again at a third and two thirds of the quest, the island alone reloaded half way (a player who
		/// logs out and comes back later); "early" - at each step the next step's work is done first (quietly: what can't
		/// be done yet is fine), the player put back, and the quest must not break: still at that step or beyond, and the
		/// play then ends done (its "expect step n" read as "n or beyond": work done early may count later).</summary>
		static string playMode = "";

		/// <summary>A play, and what its "seamless" lines switched put back however it ends (stopped too).</summary>
		static IEnumerator PlayKeptRoutine(string name)
		{
			bool corner = CaveCorner.On, sheets = CaveSheets.On, holes = CaveGround.CloseCells, edge = CaveMountain.SkirtsLow; // (as they were: one set by hand with CISeamless stays)
			try { yield return PlayRoutine(name); }
			finally { CaveCorner.On = corner; CaveSheets.On = sheets; CaveGround.CloseCells = holes; CaveMountain.SkirtsLow = edge; }
		}

		/// <summary>Commands a play waits for till they are done: they wait for the hill first, and the play's end takes the island away.</summary>
		static readonly HashSet<string> PlayRunWaits = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CIDenHoles", "CICaveInside", "CIDigMouthLook" };

		static IEnumerator PlayRoutine(string name)
		{
			playMode = "";
			foreach (string m in new[] { " early", " reloads", " skips", " skips2", " guest" })
				if (name.EndsWith(m)) { playMode = m.Trim(); name = name.Substring(0, name.Length - m.Length).Trim(); }
			string path = Path.Combine(RecipeFolder, name.EndsWith(".play") ? name : name + ".play");
			if (!File.Exists(path)) { Fail("play: no file " + path); yield break; }
			// (12-23: up to 90 s for the world - a play sent just after a new world, while Raft still loaded its landmark
			// scenes, failed here at once: "host, in a world" with the world there a moment later)
			// (12-24, mode guest: the whole quest played by the second player, the host only brings the island - CIPlayGuest)
			bool guest = playMode == "guest";
			for (float t = 0; t < 90 && !(LoadSceneManager.IsGameSceneLoaded && Raft_Network.IsHost != guest); t += 1) yield return new WaitForSecondsRealtime(1);
			if (!LoadSceneManager.IsGameSceneLoaded || Raft_Network.IsHost == guest) { Fail("play " + name + ": " + (guest ? "player 2" : "host") + ", in a world"); yield break; }
			List<RLine> lines;
			try { lines = ExpandRecipe(path); }
			catch (Exception e) { Fail("play " + name + ": " + e.Message); yield break; }
			// (12-23, modes skips: "keep use domebar" - the way on that the step is not about, a door's bar, the bell that makes
			// it night so the pipe is open, another quest's note - stays when its step is skipped; "work climb 6 -30.5" - a move
			// that is the step's own work, up a ladder the step puts up - goes with it; "ifskip use levd" - what a player who skipped
			// the step must do that one who did it need not, such as calling back the lift the skip sent down empty - runs only
			// when its step is skipped. The word is dropped here in every mode)
			var ways = new HashSet<RLine>();
			var works = new HashSet<RLine>();
			var onlies = new HashSet<RLine>();
			// ("ifearly " lines: only in mode early, and not part of the work done early - a lift its early ride left below, called back)
			var notNow = new HashSet<RLine>();
			earlyOnly.Clear(); earlyUsed.Clear();
			foreach (RLine r in lines)
			{
				string tx = r.Text.TrimStart();
				if (tx.StartsWith("keep ", StringComparison.OrdinalIgnoreCase)) { r.Text = tx.Substring(5); ways.Add(r); }
				else if (tx.StartsWith("work ", StringComparison.OrdinalIgnoreCase)) { r.Text = tx.Substring(5); works.Add(r); }
				else if (tx.StartsWith("ifskip ", StringComparison.OrdinalIgnoreCase)) { r.Text = tx.Substring(7); onlies.Add(r); }
				else if (tx.StartsWith("ifearly ", StringComparison.OrdinalIgnoreCase)) { r.Text = tx.Substring(8); if (playMode == "early" && !guest) earlyOnly.Add(r); else notNow.Add(r); }
			}
			lines.RemoveAll(notNow.Contains);
			if (playMode == "" || guest) lines.RemoveAll(onlies.Contains);
			else { lines = PlayModeLines(lines, playMode, ways, works, onlies); Log("  play " + name + ", mode " + playMode + ": " + lines.Count + " lines"); }
			yield return EnsureAlive();
			Network_Player me = RAPI.GetLocalPlayer();
			bool earlyOk = true;
			Vector3 earlyAt = Vector3.zero, earlyShift = Vector3.zero;
			// (each play starts without a suit: sulphur_vent_acidsuit's 180 s suit carried into the next play in the world,
			// vi_wingfall_mire_acid's bog pools hurt nobody - w16F; fix-open 11-19)
			TakeOffSuit(me);
			bool ok = true, keep = false;
			var made = new List<IslandWorldState.Entry>();
			playEntry = null; nameEntry = null;
			playBlueprints.Clear();
			playHurtFrom = Hazards.Taken;
			int checks = 0;
			// (settle time: a step's wait after its action is owed, not slept. The expects right after it are polled and
			// checked as soon as all of them hold - only when each was false before the action, so nothing true all along
			// passes early. Any other step, or an expect that can't pass early, waits the whole time as before; a step
			// that moves or looks (walk, at, picture...) after an early group still waits out the time it saved)
			float owed = 0f, settleLeft = 0f;
			List<RLine> settleGroup = null;
			bool settleAllFalse = false;
			int groupLeft = 0;
			for (int li = 0; li < lines.Count; li++)
			{
				hbWhat = "play " + name; hbStep = li; hbProg++;
				PutAwayBlueprint();
				RLine rl = lines[li];
				string line = rl.Text.Trim();
				string[] t = Tokens(line);
				string verb = t[0].ToLowerInvariant();
				var opt = Options(t.Skip(1));
				bool plainExpect = verb == "expect" && PlayPlainExpect(rl);
				bool okBefore = ok;
				if (verb == "island") paceFrom = Time.realtimeSinceStartup;
				Time.timeScale = PlayPaceAt(lines, li, verb);
				// (12-24, mode guest: what a use does on player 2's game comes after the host's answer; a second use before it is left out;
				// not before a wait: the play's own timing, The Tin Moon Fair's needle)
				if (guest && verb != "wait" && owed > 0f && li > 0 && lines[li - 1].Text.TrimStart().StartsWith("use ", StringComparison.OrdinalIgnoreCase)) owed += 1f;
				if (!plainExpect) groupLeft = 0;
				if (!plainExpect && verb != "wait" && verb != "log" && owed > 0f) { yield return new WaitForSeconds(owed); owed = 0f; settleGroup = null; }
				// (an expect that reads where things are - height, stand - waits it out too: right after an early group of shown/hidden
				// it read a lift or hoist still on its way - Rookery hoist, 10-27)
				if (!plainExpect && verb != "log" && settleLeft > 0f) { if (!PlayNoSettleVerbs.Contains(verb) || (verb == "expect" && t.Length > 1 && PlayMotionExpects.Contains(t[1].ToLowerInvariant()))) yield return new WaitForSeconds(settleLeft); settleLeft = 0f; }
				if (PlayDeferVerbs.Contains(verb) && settleGroup == null && playEntry != null)
				{
					settleGroup = PlayExpectGroup(lines, li + 1);
					settleAllFalse = settleGroup.Count > 0 && settleGroup.All(g => !PlayQuiet(g));
				}
				// (sail only counts distance: a plan whose first rule wants km sails before any island - Relic of the Seventh Tide)
				bool storyStep = verb == "plan" || verb == "note" || verb == "tune" || verb == "arrive" || verb == "sail" || (verb == "expect" && t.Length > 1 && (t[1] == "chain" || t[1] == "quests"));
				if (verb != "island" && verb != "seamless" && verb != "log" && verb != "wait" && verb != "hour" && !storyStep && playEntry == null) { Fail("play " + name + ", " + rl.Where + ": no island yet"); yield break; }
				// (the island step goes to a plan's island that isn't loaded yet - one a tuned frequency brought beyond the load distance)
				if (playEntry != null && playEntry.Root == null && verb != "log" && verb != "island" && !storyStep) { Fail("play " + name + ", " + rl.Where + ": the island isn't loaded"); yield break; }
				KeepAlive(me);
				switch (verb)
				{
					case "island":
					{
						// (PQ11: the island the play leaves, measured in the state the quest left it - CIReachOn)
						if (reachHook && playEntry != null && playEntry.Root != null) yield return ReachAnalyze(playEntry, playOffset, "after play " + name, n => { });
						string island = Rest(line, 1).Replace(" keep", "").Trim();
						keep = line.EndsWith(" keep");
						playOffset = Vector2.zero;
						// (a plan's test: the copy the plan brought - tuned to - is the one played; "island <rule>" names it by the
						// plan's rule - a generated island without a play of its own, The Abyss Expedition's sunken island)
						IslandWorldState.Entry planned = planMode ? IslandWorldState.Islands.FirstOrDefault(x => !string.IsNullOrEmpty(x.Rule) && (string.Equals(x.HostName, island, StringComparison.OrdinalIgnoreCase) || x.Rule == island)) : null;
						Vector3 offIsland = planned != null ? me.transform.position - planned.Position : Vector3.zero;
						offIsland.y = 0f;
						if (planned != null && (planned.Root == null || offIsland.magnitude > 300f))
						{
							// (it came where the plan brings it, ahead of the raft - out of reach of a player still on the last island:
							// it isn't loaded, or unloads a moment later. The player goes there, as a player sails there, and it loads)
							Vector3 toward = me.transform.position - planned.Position;
							toward.y = 0f;
							Vector3 near = planned.Position + (toward.sqrMagnitude > 1f ? toward.normalized : Vector3.back) * 150f;
							near.y = 0.5f;
							PlayerMove.To(me, near);
							for (float w = 0f; w < 40f && planned.Root == null; w += 0.1f) yield return new WaitForSeconds(0.1f);
							Log("  went to the plan's '" + island + "' (" + (planned.Root != null ? "loaded" : "still not loaded") + ")");
						}
						if (guest)
						{
							yield return GuestIsland(island);
							if (playEntry == null) { Fail("play " + name + ": player 2 has no copy of '" + island + "'"); yield break; }
						}
						else if (planned != null && planned.Root != null) playEntry = planned;
						else if (planned != null) { Fail("play " + name + ": the plan's '" + island + "' didn't load when the player came"); yield break; }
						else
						{
							// (a copy left by an earlier run that stopped half way: removed first)
							// (11-09 w03: a play started the moment a new world was ready brought its island before the director's
							// new-world start, which cleared the world's islands - "didn't come". It waits for that start first)
							for (float wt = 0f; wt < 60f && !(LoadSceneManager.IsGameSceneLoaded && WorldDirector.WorldHandled); wt += Time.unscaledDeltaTime) yield return null;
							// (look plays, eight islands in a row: the ones before are taken away - they all stayed, and the Raft grew to 10 GB, 12-31)
							if (name.StartsWith("zz_den_", StringComparison.Ordinal))
							{
								var others = IslandWorldState.Islands.Where(x => !string.Equals(x.HostName, island, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id).ToList();
								if (others.Count > 0) { yield return RemoveIslandsAndWait(others); yield return new WaitForSecondsRealtime(12f); }
								long was = Committed();
								yield return Resources.UnloadUnusedAssets();
								GC.Collect();
								yield return null;
								Log("  memory: " + (was >> 20) + " MB, " + (Committed() >> 20) + " after what nothing uses was given back; " + others.Count + " island(s) taken away, " + IslandSpawner.Freed + " thing(s) freed so far");
							}
							var left = IslandWorldState.Islands.Where(x => string.Equals(x.HostName, island, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id).ToList();
							if (left.Count > 0) { Log("  (removed " + left.Count + " copy/copies of '" + island + "' left by an earlier run)"); yield return RemoveIslandsAndWait(left); }
							Vector3 raftWas = CustomIslandSpawner.RaftPosition ?? Vector3.zero;
							Vector3? spot = ScSpot(island, 400f, IslandSpawner.ElevationOf(island));  // (a flying island flies here too)
							// (two players and the raft moved 600 m for it: until the other's raft has followed, as CIPlayGuest bring does)
							if (Players.All.Length > 1 && Flat((CustomIslandSpawner.RaftPosition ?? raftWas) - raftWas).magnitude > 100f)
							{
								yield return new WaitForSecondsRealtime(15f);
								spot = ScSpot(island, 400f, IslandSpawner.ElevationOf(island));
							}
							if (!spot.HasValue) { Fail("play " + name + ": no open sea for '" + island + "'"); yield break; }
							yield return ScBring(island, spot.Value, made);
							playEntry = made.LastOrDefault();
							if (playEntry == null || playEntry.Root == null) { Fail("play " + name + ": '" + island + "' didn't come"); yield break; }
						}
						yield return WaitIslandSettled(playEntry, 0.5f, 3f); // (until it is all there and still: 3 s at most, as before)
						// (a clean start: the crew holds none of the island's story items - an earlier run in this world left them)
						if (!guest) foreach (StoryItemDef d in StoryItems.Of(IslandCache.PropsOf(playEntry)))
						{
							if (StoryBook.Count(d.Id) > 0) StoryBook.Take(d.Id, StoryBook.Count(d.Id));
							if (IsTestWorld() && StoryBook.FoundCount(d.Id) > 0) StoryBook.ForgetForTest(d.Id); // (and its finds: a collect step counts them)
						}
						// (and not paid yet: a second way of playing the island in the same world was refused its quest's reward - 12-28)
						if (!guest && IsTestWorld()) QuestRewards.ForgetIsland(island);
						// (and empty hands in a test world: after many runs a full inventory took no more loot - 'expect item' failed)
						if ((guest || (SaveAndLoad.CurrentGameFileName ?? "").StartsWith("CI ")) && me.Inventory != null) { NotePlayBlueprints(me); me.Inventory.Clear(); }
						// (12-22: and whole again in a test world - the player waits in the sea while the island comes and can drown
						// to 2 hp there, then dies at the first knock of the play: lg_08's run died at step 9 that way)
						if (guest || (SaveAndLoad.CurrentGameFileName ?? "").StartsWith("CI ")) GapBehaviours.Heal("all");
						Log("  '" + island + "' is in the world at " + playEntry.Position.ToString("F0"));
						try { GroundInRooms(island); } catch (Exception gx) { Log("  (rooms not looked at for ground: " + gx.Message + ")"); }
						// (a flying island: seen from below, no sky between its underside and its ground - 10-16)
						if (playEntry.Position.y > IslandSpawner.FlyingThreshold)
						{
							string open = FlyingOpenFromBelow(playEntry.Root);
							Check(ref ok, open == null, "flying '" + island + "' seen from below: the underside meets the ground all round the coast" + (open != null ? " - " + open : ""));
						}
						break;
					}
					case "stand":
						yield return StandRoutine(playEntry.Root);
						break;
					case "ores":
					{
						// ores <name>: the island's own ore lumps - two, shown, on the ground, reached and hooked up, a picture of each (DevTestsOres.cs)
						monsterWrong.Clear(); yield return OreIsle(me, t.Length > 1 ? t[1] : "isle");
						Check(ref ok, monsterWrong.Count == 0, "the ore lumps: " + string.Join("; ", monsterWrong.ToArray()));
						break;
					}
					case "fight":
					{
						// fight <weapon> <none|leather|studded> <seconds> [clocks=<object>,<object>] [until=<object shown>]: one stand-in
						// player fights every monster near until none is left (DevTestsFight.cs)
						bool won = false; string how = "";
						yield return PlayFight(me, t, (w, h) => { won = w; how = h; });
						Check(ref ok, won, "the fight: " + how);
						break;
					}
					case "quiet":
					{
						// quiet <part>: a part of DevTestsQuiet.cs (what they are: the storyline's spoiler doc)
						bool good = false; string how = "";
						yield return QuietPart(me, t.Length > 1 ? t[1] : "1", (w, h) => { good = w; how = h; });
						Check(ref ok, good, "quiet part " + (t.Length > 1 ? t[1] : "1") + ": " + how);
						break;
					}
					case "calm":
					{
						// calm <zone.id>: waits till that pulsing zone (zone.pulse: a wind machine, a fan) has just gone off, as a player
						// who watches the fan does
						string wid = string.Join(" ", t.Skip(1).ToArray()); TriggerZone wz = playEntry.Root.GetComponentsInChildren<TriggerZone>().FirstOrDefault(z => ObjectProps.Get(z.Props, "zone.id") == wid);
						Check(ref ok, wz != null, "a zone '" + wid + "' to wait for");
						if (wz == null) break;
						for (float s = 0f; s < 30f && !MechFeatures.PulseOn(wz.Props); s += Time.deltaTime) { hbProg++; yield return null; }
						for (float s = 0f; s < 30f && MechFeatures.PulseOn(wz.Props); s += Time.deltaTime) { hbProg++; yield return null; }
						break;
					}
					case "track":
					{
						// track <seconds>: the player's own way, every 0.2 s in the test's coordinates, feet above the sea (a throw, a fall)
						float hi = float.MinValue; var way = new System.Text.StringBuilder(); float next = 0f;
						for (float s = 0f; s < F(t[1]); s += Time.deltaTime)
						{
							Vector3 f = ReachFeet(me) - playEntry.Position; hi = Mathf.Max(hi, f.y);
							if (s >= next) { next += 0.2f; way.Append(" ").Append((f.x + playOffset.x).ToString("F1")).Append(",").Append((f.z + playOffset.y).ToString("F1")).Append(" h").Append(f.y.ToString("F1")); }
							hbProg++; yield return null;
						}
						Log("  the player's way:" + way + " (highest " + hi.ToString("F2") + ")");
						break;
					}
					case "at":
					{
						Vector3 p = PlayPoint(F(t[1]), F(t[2]));
						// (on what is there: the player's middle a metre above it - put lower, the player started inside bare
						// ground and fell through it into the sea, and the island's pictures showed the water's wobble)
						p.y = opt.ContainsKey("h") ? playEntry.Position.y + F(opt["h"]) : PlaySurface(p) + 1.1f + (opt.ContainsKey("y") ? F(opt["y"]) : 0f);
						PlayerMove.To(me, p);
						yield return new WaitForSeconds(1f);
						break;
					}
					case "beside":
					{
						// beside <chest title>: the player put on the ground next to that chest, where its lid is within reach (01-02: an "at" missed the
						// new supply crates by metres - an island's land centre moves a little with every rebuild)
						string bt = Rest(line, 1).Trim(); LootCrate bc = ScChest(playEntry, bt); string bw = bc == null ? "no such chest" : "no spot round it";
						for (int i = 0; bc != null && i < 16 && bw != null; i++)
						{
							Vector3 p = bc.transform.position + Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * (i < 8 ? 1.3f : 1.7f);
							float y = PlaySurface(p); if (Mathf.Abs(y - bc.transform.position.y) > 1.2f) continue;
							p.y = y + 1.1f; PlayerMove.To(me, p); hbProg++;
							yield return new WaitForSeconds(0.6f);
							bw = ScReach(playEntry, bt);
						}
						Check(ref ok, bw == null, "the player beside chest '" + bt + "'" + (bw != null ? " - " + bw : ""));
						break;
					}
					case "walk":
					{
						// walk x z to x z ...: from the first point, with Raft's controller at walking speed; stuck = failed
						// (h=: the walk ends about this high above the sea - on the deck, not fallen off it)
						var points = new List<Vector3>();
						var wopt = Options(t.Where(x => x.Contains("=")));
						string[] coords = t.Where(x => !x.Contains("=")).ToArray();
						bool blocked = coords.Contains("blocked");
						coords = coords.Where(x => x != "blocked").ToArray();
						for (int i = 1; i + 1 < coords.Length; i += 3) points.Add(PlayPoint(F(coords[i]), F(coords[i + 1])));
						Vector3 start = points[0];
						// (a little above what is there: the player lands on it, not half inside a thick plank)
						// (below=: what is there under that height - a deck under a crane's jib)
						start.y = PlaySurface(start, wopt.ContainsKey("below") ? playEntry.Position.y + F(wopt["below"]) : 400f, !wopt.ContainsKey("top")) + 1.1f;
						// (top=1: on the hill, not in the dug tunnel under it - Opening Move's die stands over the hall in its hill, 12-31)
						// (a walk on from where the player stands goes on from there, as a player would: the top surface was the
						// tower's roof, 36 m over the lobby the last walk ended in - lg_10, 12-23)
						Vector3 mine = me.transform.position;
						if (!wopt.ContainsKey("below") && ScFlat(mine, start) < 1f && Mathf.Abs(mine.y - start.y) > 2f && me.PersonController.controller.isGrounded)
						{
							Log("  (the walk starts where the player stands, " + (mine.y - playEntry.Position.y).ToString("0.0") + " m up: not on the top surface at " + (start.y - playEntry.Position.y).ToString("0.0") + " m)");
							start = mine;
						}
						PlayerMove.To(me, start);
						Vector3 islandAt = playEntry.Position;
						yield return new WaitForSeconds(1f);
						// (the points follow a world shift made in that second: they were 1000 m off - Frost Hollow, 11-07)
						Vector3 moved = playEntry.Position - islandAt;
						if (moved.sqrMagnitude > 1f) points = points.Select(q => q + moved).ToList();
						bool got = true;
						string where = "";
						yield return PlayWalk(me, points.Skip(1).ToList(), (g, w) => { got = g; where = w; });
						if (got && wopt.ContainsKey("h") && Mathf.Abs(me.transform.position.y - playEntry.Position.y - F(wopt["h"])) > 1.6f) { got = false; where += " - not at " + wopt["h"] + " m"; }
						// ("blocked": the way must be shut - a locked gate, a wall)
						if (blocked) Check(ref ok, !got, "the way " + line.Substring(5) + " is blocked: " + where);
						else Check(ref ok, got, "walked " + line.Substring(5) + ": " + where);
						checks++;
						break;
					}
					case "swim":
					{
						// swim x z h to x z h ...: under the sea, from the first point straight through the others with Raft's water
						// controller at swimming speed, up and down too; stuck = failed. A walk only goes along the floor - a flooded
						// cave's drop into a dug gallery and the climb back out (Lumen Shelf, The Stalker's Hollow, w03 11-09)
						string[] sc = t.Skip(1).Where(x => x != "to").ToArray();
						var spts = new List<Vector3>();
						for (int i = 0; i + 2 < sc.Length; i += 3) spts.Add(PlayPoint(F(sc[i]), F(sc[i + 1])) + Vector3.up * F(sc[i + 2]));
						if (spts.Count < 2) { Check(ref ok, false, "swim: two points or more (x z h to x z h)"); checks++; break; }
						PlayerMove.To(me, spts[0], ControllerType.Water);
						Vector3 sIsland = playEntry.Position;
						yield return new WaitForSeconds(1f);
						Vector3 sMoved = playEntry.Position - sIsland;
						if (sMoved.sqrMagnitude > 1f) spts = spts.Select(q => q + sMoved).ToList();
						bool sGot = true;
						string sWhere = "";
						yield return PlaySwim(me, spts.Skip(1).ToList(), (g, w) => { sGot = g; sWhere = w; });
						Check(ref ok, sGot, "swam " + line.Substring(5) + ": " + sWhere);
						checks++;
						break;
					}
					case "carry":
					{
						// carry <name> to <x> <z> [below=]: a piece of that name not yet in its stack zone (none: within 1.2 m of x z) is picked up as a player's use key does
						// (its on.use must hold carry|), and put down in front of the player, who stands 1.3 m short of x z
						int to = Array.LastIndexOf(t, "to");
						Check(ref ok, to > 1 && t.Length > to + 2, "carry <name> to <x> <z>");
						if (to < 2 || t.Length < to + 3) break;
						string cName = string.Join(" ", t.Skip(1).Take(to - 1).ToArray());
						Vector3 cTo = PlayPoint(F(t[to + 1]), F(t[to + 2]));
						// (12-21: a piece with a stack zone of its name counts as placed only inside one, as StackCount counts - one put down
						// short of its place or up on a shelf by it is carried again; with no such zone, within 1.2 m of x z. Wren's Move early)
						string cStackName; int cNeed;
						var cZones = playEntry.Root.GetComponentsInChildren<TriggerZone>(true).Where(z => MechFeatures.StackOf(z.Props, out cStackName, out cNeed)
							&& string.Equals(cStackName, cName, StringComparison.OrdinalIgnoreCase)).ToList();
						Func<IslandObjectRef, bool> cPlaced = o => cZones.Count > 0 ? cZones.Any(z => (o.transform.position - z.transform.position).sqrMagnitude <= z.Radius * z.Radius)
							: new Vector2(o.transform.position.x - cTo.x, o.transform.position.z - cTo.z).magnitude <= 1.2f;
						IslandObjectRef piece = playEntry.Root.GetComponentsInChildren<IslandObjectRef>().FirstOrDefault(o => string.Equals(o.Name, cName, StringComparison.OrdinalIgnoreCase) && !cPlaced(o));
						Check(ref ok, piece != null, "a piece '" + cName + "' still to carry");
						if (piece == null) break;
						Network_Player cMe = RAPI.GetLocalPlayer();
						PutPlayerNear(piece.transform);
						yield return new WaitForSeconds(0.5f);
						Behaviours.Fire(playEntry, piece.Index, "use", true);
						yield return new WaitForSeconds(0.5f);
						// (the joined player: the host answers, and while it saves its world that takes a second or two)
						for (float cT = 0f; cT < 6f && !MechFeatures.CarryingLocal; cT += Time.unscaledDeltaTime) yield return null;
						Check(ref ok, MechFeatures.CarryingLocal, "the player carries '" + cName + "'");
						if (!MechFeatures.CarryingLocal) break;
						// the player's own turn is kept (Raft's mouse look sets it again each frame): the place to stand follows from it
						Vector3 cFwd = new Vector3(cMe.transform.forward.x, 0f, cMe.transform.forward.z).normalized;
						// (below=: what is there under that height - a cabin under the decks over it)
						var cOpt = Options(t.Where(x => x.Contains("=")));
						float cBelow = cOpt.ContainsKey("below") ? playEntry.Position.y + F(cOpt["below"]) : 400f;
						// (12-23: the place to stand is on the floor of x z with nothing between - facing east by the floor lamp's patch of
						// Wren's Move, 1.3 m back was the yard outside the west wall, 11 m down; then the player is turned to a way that is)
						float cFloor = PlaySurface(cTo, cBelow);
						// (12-24: and the line both ways, with room to stand there: facing south-west by the globe's patch, 1.3 m back was
						// inside the parlour's wall, which a line from inside it does not meet - the player was pushed out into the hall)
						Func<Vector3, bool> cGood = d =>
						{
							Vector3 s = cTo - d * 1.3f;
							Vector3 sHead = new Vector3(s.x, cFloor + 1.4f, s.z), toHead = new Vector3(cTo.x, cFloor + 1.4f, cTo.z);
							return Mathf.Abs(PlaySurface(s, cBelow) - cFloor) < 0.6f
								&& !Physics.Linecast(sHead, toHead, ~0, QueryTriggerInteraction.Ignore) && !Physics.Linecast(toHead, sHead, ~0, QueryTriggerInteraction.Ignore)
								&& !Physics.CheckCapsule(new Vector3(s.x, cFloor + 0.5f, s.z), new Vector3(s.x, cFloor + 1.6f, s.z), 0.3f, ~0, QueryTriggerInteraction.Ignore);
						};
						if (!cGood(cFwd))
						{
							float cYaw0 = Mathf.Atan2(cFwd.x, cFwd.z) * Mathf.Rad2Deg;
							for (int a = 1; a < 8; a++)
							{
								float yaw = cYaw0 + a * 45f;
								Vector3 d = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
								if (!cGood(d)) continue;
								Look(cMe, yaw, 0f);
								yield return new WaitForSeconds(0.3f);
								cFwd = new Vector3(cMe.transform.forward.x, 0f, cMe.transform.forward.z).normalized;
								break;
							}
						}
						Vector3 cStand = cTo - cFwd * 1.3f;
						cStand.y = PlaySurface(cStand, cBelow) + 1.1f;
						PlayerMove.To(cMe, cStand);
						yield return new WaitForSeconds(0.7f);
						MechFeatures.DropMine();
						for (float cT = 0f; cT < 6f && MechFeatures.CarryingLocal; cT += Time.unscaledDeltaTime) yield return null;
						yield return new WaitForSeconds(0.7f);
						Vector3 cd = piece.transform.position - cTo;
						Check(ref ok, !MechFeatures.CarryingLocal && new Vector2(cd.x, cd.z).magnitude < 2f, "'" + cName + "' put down by " + t[to + 1] + " " + t[to + 2] + " ("
							+ new Vector2(cd.x, cd.z).magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m off, " + (piece.transform.position.y - playEntry.Position.y).ToString("F2", CultureInfo.InvariantCulture) + " m above the sea)");
						// (12-24: put down but not in its stack zone - where the player stood and what was in front of them, low and at head height)
						if (cZones.Count > 0 && !cPlaced(piece))
						{
							Vector3 cAt = cMe.transform.position, cF = new Vector3(cMe.transform.forward.x, 0f, cMe.transform.forward.z).normalized;
							Func<float, string> cAhead = cUp => string.Join(", ", Physics.RaycastAll(cAt + Vector3.up * cUp, cF, 1.6f, ~0, QueryTriggerInteraction.Ignore)
								.Where(ch => !ch.transform.IsChildOf(cMe.transform)).OrderBy(ch => ch.distance)
								.Select(ch => ch.collider.name + " " + ch.distance.ToString("F2", CultureInfo.InvariantCulture)).ToArray());
							Log("  not in its place: the player " + (cAt - cTo).ToString("F2") + " from it facing " + cF.ToString("F2") + ", the piece " + cd.ToString("F2")
								+ " from it; ahead at 0.5 m: [" + cAhead(0.5f) + "], at 1.5 m: [" + cAhead(1.5f) + "]");
						}
						owed += 1.2f;
						break;
					}
					case "zipride":
					{
						// zipride <x> <z> [seconds]: the zipline line whose near end is nearest x z, ridden with Raft's zipline tool from
						// that end: it must carry the player to within FarSkip+2 m of its far end, and the player must stay over the
						// ground on the way (but the far end's own stretch) - a line inside a ridge's shoulder (Outer Breakwater, 11-20)
						Vector3 zAt = PlayPoint(F(t[1]), F(t[2]));
						float zSecs = t.Length > 3 ? F(t[3]) : 15f;
						MeshPath_Zipline_Landmark zl = null;
						Vector3 zNear = Vector3.zero, zFar = Vector3.zero, zn, zf;
						foreach (MeshPath_Zipline_Landmark c in playEntry.Root.GetComponentsInChildren<MeshPath_Zipline_Landmark>(true))
							if (ZiplineEnds.Ends(c.gameObject, null, Vector3.zero, out zn, out zf) && (zl == null || (new Vector2(zn.x - zAt.x, zn.z - zAt.z)).sqrMagnitude < (new Vector2(zNear.x - zAt.x, zNear.z - zAt.z)).sqrMagnitude))
							{ zl = c; zNear = zn; zFar = zf; }
						if (zl == null) { Check(ref ok, false, "zipride: no zipline line on the island"); checks++; break; }
						// ("show": a line the quest shows later, ridden without the quest)
						if (t.Contains("show")) for (Transform zs = zl.transform; zs != null && zs != playEntry.Root.transform; zs = zs.parent) zs.gameObject.SetActive(true);
						ZiplinePlayer zp = me.GetComponentInChildren<ZiplinePlayer>(true);
						if (zp == null) { Check(ref ok, false, "zipride: the player has no ZiplinePlayer"); checks++; break; }
						me.Inventory.AddItem(ContentCatalog.ZiplineItem, 1);
						Vector3 zFloor = ZiplineEnds.NearFloor(zl.gameObject) ?? zNear;
						// ("up": the other way, from the far end, with the electric tool worn and its walk key held)
						// ("stay": hooked on at the far, low end with the plain tool, which can't go up: back on the ground there, not under it)
						bool zStay = t.Contains("stay"), zUp2 = t.Contains("up") || zStay;
						if (zUp2)
						{
							if (!zStay) Check(ref ok, ZipElectric(me, true), "zipride: the electric tool worn");
							Vector3 zs2 = zNear; zNear = zFar; zFar = zs2;
							zFloor = zNear;
						}
						PlayerMove.To(me, zFloor + Vector3.up * 1.2f, ControllerType.Ground);
						yield return new WaitForSeconds(1f);
						if (zUp2)
						{
							Vector3 zTo = zFar - me.transform.position; zTo.y = 0f;
							me.transform.rotation = Quaternion.LookRotation(zTo);
							yield return null;
						}
						Vector3 z0 = me.transform.position;
						Func<Vector3, float> zGround = p => { RaycastHit h; return Physics.Raycast(new Vector3(p.x, p.y + 40f, p.z), Vector3.down, out h, 120f, 1 << IslandSpawner.TerrainLayer) ? h.point.y : float.MinValue; };
						// (a roof over the rider is no ground: when the highest thing is above him, what is under him counts. In a hill there is
						// nothing under him - terrain isn't hit from inside - and the hill's height stays)
						Func<Vector3, float> zUnder = p => { float top = zGround(p); RaycastHit h; return top > p.y && Physics.Raycast(p, Vector3.down, out h, 80f, 1 << IslandSpawner.TerrainLayer) ? h.point.y : top; };
						try { zp.DetachFromCurrentZipline(); } catch { }
						zp.AttachToZipline(zl, 0);
						List<Vector3> zr2 = ZiplineEnds.Rope(zl);
						ZiplineLanding.TestWalk = !zUp2 || zStay ? 0f : zr2.Count > 1 && ScFlat(zr2[0], zNear) > ScFlat(zr2[zr2.Count - 1], zNear) ? -1f : 1f;
						if (zUp2) Log("  zipride: hooked on at " + new Vector2(me.transform.position.x - zNear.x, me.transform.position.z - zNear.z).magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m from that end");
						float zLen = new Vector2(zFar.x - zNear.x, zFar.z - zNear.z).magnitude, zLow = 999f, zHang = -999f, zSag = 0f;
						Vector3 zLowAt = z0, zLast = z0, zOffAt = Vector3.zero;
						// (the rope as Raft made it: the rider hangs under it, and it sags under the straight line between the ends)
						List<Vector3> zRope = ZiplineEnds.Rope(zl);
						if (zRope.Count > 1)
						{
							Vector3 zi = playEntry.Position - new Vector3(playOffset.x, 0f, playOffset.y), zra; float zrt;
							Func<Vector3, string> zx = v => (v.x - zi.x).ToString("F2", CultureInfo.InvariantCulture) + " " + (v.z - zi.z).ToString("F2", CultureInfo.InvariantCulture) + " h=" + (v.y - zi.y).ToString("F2", CultureInfo.InvariantCulture);
							float zrl = ZiplineEnds.RopeLowest(zRope, zNear, zFar, (x, z) => { float g = zGround(new Vector3(x, 0f, z)); return g > float.MinValue ? g : -999f; }, ZiplineEnds.NearSkip, ZiplineEnds.FarSkip, null, out zra, out zrt);
							RaycastHit zwh; string zWhat = Physics.Raycast(new Vector3(zra.x, zra.y + 40f, zra.z), Vector3.down, out zwh, 120f, 1 << IslandSpawner.TerrainLayer) && !(zwh.collider is TerrainCollider) ? " (on " + zwh.collider.transform.root.name + "'s " + zwh.collider.name + ")" : "";
							Log("  zipride rope: " + zRope.Count + " points, " + zx(zRope[0]) + " .. " + zx(zRope[zRope.Count / 2]) + " .. " + zx(zRope[zRope.Count - 1]) + "; near " + zx(zNear) + ", far " + zx(zFar) +
								", slack " + ZiplineEnds.Slack(zl).ToString("F3", CultureInfo.InvariantCulture) + "; lowest " + zrl.ToString("F2", CultureInfo.InvariantCulture) + " m over the ground at " + zx(zra) + zWhat);
						}
						foreach (Vector3 rp in zRope)
						{
							float rt = Mathf.Clamp01(new Vector2(rp.x - zNear.x, rp.z - zNear.z).magnitude / Mathf.Max(0.1f, zLen));
							zSag = Mathf.Max(zSag, Mathf.Lerp(zNear.y, zFar.y, rt) - rp.y);
						}
						System.Reflection.PropertyInfo zAttached = typeof(ZiplinePlayer).GetProperty("IsAttachedToZipline", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
						Func<bool> zOn = () => { try { return zAttached == null || (bool)zAttached.GetValue(zp, null); } catch { return true; } };
						string zParams = "";
						foreach (string fn in new[] { "zipplineYOffset", "minDistanceFromGround", "AbortGroundOffset", "AbortCollision" })
						{
							System.Reflection.FieldInfo fi = typeof(ZiplinePlayer).GetField(fn, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
							if (fi != null) try { zParams += " " + fn + "=" + Convert.ToString(fi.GetValue(fi.IsStatic ? null : zp), CultureInfo.InvariantCulture); } catch { }
						}
						Vector3 zIslAt = playEntry.Position;
						for (float s = 0f; s < (zStay ? 12f : zSecs); s += 0.25f)
						{
							yield return new WaitForSeconds(0.25f);
							// (a world shift in the middle of the ride, 12-16 Opening Move: Raft moves everything a kilometre, so the points taken before it go along)
							Vector3 zShift = playEntry.Position - zIslAt;
							if (zShift.sqrMagnitude > 1f)
							{
								zIslAt = playEntry.Position; z0 += zShift; zLast += zShift; zNear += zShift; zFar += zShift; zLowAt += zShift;
								for (int ri = 0; ri < zRope.Count; ri++) zRope[ri] += zShift;
								Log("  zipride: a world shift by " + zShift.ToString("F0") + " during the ride");
							}
							Vector3 p = me.transform.position;
							zLast = p;
							float left = new Vector2(zFar.x - p.x, zFar.z - p.z).magnitude;
							if (left < ZiplineEnds.FarSkip + 2f) break;
							// (not the first NearSkip m, as the save's zipto: the rider sets off hanging under the rope's start, under his own deck's
							// floor and posts - 11-21, Engine Court's tower lines read -3 m there, their riders carried on)
							float g = new Vector2(p.x - zNear.x, p.z - zNear.z).magnitude < (zUp2 ? 8f : ZiplineEnds.NearSkip) ? float.MinValue : zUnder(p);
							if (g > float.MinValue && p.y - g < zLow) { zLow = p.y - g; zLowAt = p; }
							if (zRope.Count > 1)
							{
								Vector3 rq = zRope.OrderBy(rp => new Vector2(rp.x - p.x, rp.z - p.z).sqrMagnitude).First();
								zHang = Mathf.Max(zHang, rq.y - p.y);
							}
							if (s > 0.5f && !zOn()) { zOffAt = p; break; }
						}
						// (12-25: and how the ride ends. It went on only to FarSkip+2 m from the end, and the test took the player off the
						// line there: nobody saw that a rope that comes down to a deck's floor may let its rider off under that deck)
						bool zLetGo = !zOn();
						for (float s = 0f; s < 10f && !zLetGo; s += 0.1f)
						{
							yield return new WaitForSeconds(0.1f);
							zLetGo = !zOn();
						}
						ZiplineLanding.TestWalk = 0f;
						if (zUp2) ZipElectric(me, false);
						float zOffY = me.transform.position.y - playEntry.Position.y;
						try { zp.DetachFromCurrentZipline(); } catch { }
						yield return new WaitForSeconds(1.5f);
						Vector3 zStand = me.transform.position, zFloorFar = zFar + (playEntry.Position - zIslAt), zIsle = playEntry.Position - new Vector3(playOffset.x, 0f, playOffset.y);
						float zFeet = zStand.y - 0.88f, zRoof = 99f;
						RaycastHit zUp;
						if (Physics.Raycast(new Vector3(zStand.x, zFeet + 0.3f, zStand.z), Vector3.up, out zUp, 6f, 1 << IslandSpawner.TerrainLayer, QueryTriggerInteraction.Ignore)) zRoof = zUp.point.y - zFeet;
						float zEndOff = new Vector2(zStand.x - zFloorFar.x, zStand.z - zFloorFar.z).magnitude;
						bool zUnderDeck = zRoof < 1.9f || (zRoof < 6f && zEndOff < 4f && zFeet < zFloorFar.y - 0.7f);
						Func<float, string> zF = v => v.ToString("F2", CultureInfo.InvariantCulture);
						float zFell = zOffY - (zStand.y - playEntry.Position.y);
						if (zStay)
						{
							float zFrom = new Vector2(zStand.x - zNear.x, zStand.z - zNear.z).magnitude;
							Check(ref ok, !zUnderDeck && zFrom < 14f && zFell < 3f && zFeet > zUnder(zStand + Vector3.up) - 0.5f, "zipride " + t[1] + " " + t[2] + ": hooked on at the low end with the plain tool, then " + (zLetGo ? "off by itself (" + ZiplineLanding.LastWay + ")" : "taken off") + ": feet h=" + zF(zFeet - zIsle.y) + ", the ground h=" + zF(zUnder(zStand + Vector3.up) - zIsle.y) + ", " + zF(zFrom) + " m from the end");
							checks++;
							break;
						}
						bool zBad = zUnderDeck || !zLetGo || zFell > 3f || zEndOff > 10f || zFeet < zFloorFar.y - Mathf.Min(3f, 1f + 0.45f * zEndOff);
						Check(ref ok, !zBad, "zipride " + t[1] + " " + t[2] + ": off the line " + (zLetGo ? "by itself (" + (ZiplineLanding.LastWay == "" ? "Raft" : ZiplineLanding.LastWay) + ")" : "only when taken off") + (zFell > 1f ? ", " + zF(zFell) + " m down" : "") + ", standing at " + zF(zStand.x - zIsle.x) + " " + zF(zStand.z - zIsle.z) + ", feet h=" + zF(zFeet - zIsle.y) +
							" (the end's floor h=" + zF(zFloorFar.y - zIsle.y) + ", " + zF(zEndOff) + " m on" + (zRoof < 6f ? "; " + zF(zRoof) + " m of room under " + zUp.collider.name : "") + ")" + (zUnderDeck ? ": UNDER the end's floor" : ""));
						checks++;
						float zLeft = new Vector2(zFar.x - zLast.x, zFar.z - zLast.z).magnitude;
						Vector3 zIsl = playEntry.Position - new Vector3(playOffset.x, 0f, playOffset.y);
						Log("  zipride: line " + zLen.ToString("F1", CultureInfo.InvariantCulture) + " m, its rope " + zRope.Count + " points sagging " + zSag.ToString("F2", CultureInfo.InvariantCulture) + " m, the player hangs " + zHang.ToString("F2", CultureInfo.InvariantCulture) + " m under the rope at the most; lowest over the ground " +
							zLow.ToString("F2", CultureInfo.InvariantCulture) + " m at " + (zLowAt.x - zIsl.x).ToString("F1", CultureInfo.InvariantCulture) + " " + (zLowAt.z - zIsl.z).ToString("F1", CultureInfo.InvariantCulture) +
							(zOffAt != Vector3.zero ? "; let go of the line at " + (zOffAt.x - zIsl.x).ToString("F1", CultureInfo.InvariantCulture) + " " + (zOffAt.z - zIsl.z).ToString("F1", CultureInfo.InvariantCulture) + " " + (zOffAt.y - zUnder(zOffAt)).ToString("F2", CultureInfo.InvariantCulture) + " m over the ground" : "") + ";" + zParams);
						// (a gentle line lets go further from its end, ~1.4 m / slope: right when there is a floor close under him)
						bool zDown = zOffAt != Vector3.zero && zLeft < ZiplineEnds.FarSkip + 5f && zOffAt.y - zUnder(zOffAt) < 3f && zOffAt.y - zUnder(zOffAt) > -0.2f;
						Check(ref ok, zLeft < ZiplineEnds.FarSkip + 2.5f || zDown || (ZiplineLanding.LastWay == "feet" && zLeft < ZiplineLanding.TouchNear + 0.5f), "zipride " + t[1] + " " + t[2] + ": carried " + Vector3.Distance(z0, zLast).ToString("F1", CultureInfo.InvariantCulture) + " m, " + zLeft.ToString("F1", CultureInfo.InvariantCulture) + " m short of the far end");
						Check(ref ok, zLow > -0.2f, "zipride " + t[1] + " " + t[2] + ": the rider stays over the ground (lowest " + zLow.ToString("F2", CultureInfo.InvariantCulture) + " m)");
						checks += 2;
						yield return new WaitForSeconds(1f);
						break;
					}
					case "climb":
					{
						// the ladder nearest the point (its own climb collider): the player in it, a metre above its foot - Raft's
						// controller takes hold of the ladder
						Vector3 p = PlayPoint(F(t[1]), F(t[2]));
						Collider grip = playEntry.Root.GetComponentsInChildren<Collider>(true).Where(c => c.name.IndexOf("climb", StringComparison.OrdinalIgnoreCase) >= 0)
							.OrderBy(c => ScFlat(c.bounds.center, p)).FirstOrDefault();
						if (grip == null || ScFlat(grip.bounds.center, p) > 3f) { Check(ref ok, false, "a ladder near " + t[1] + "," + t[2] + (grip != null ? " (the nearest is " + ScFlat(grip.bounds.center, p).ToString("F1") + " m off: " + grip.transform.parent?.name + "/" + grip.name + " at " + (grip.bounds.center - playEntry.Position).ToString("F1") + ")" : "")); checks++; break; }
						float foot = opt.ContainsKey("h") ? playEntry.Position.y + F(opt["h"]) : grip.bounds.min.y;
						p = new Vector3(grip.bounds.center.x, Mathf.Max(foot, grip.bounds.min.y) + 1f, grip.bounds.center.z);
						PlayerMove.To(me, p);
						yield return new WaitForSeconds(0.3f);
						bool held = false;
						for (float s = 0f; s < 3f && !held; s += Time.deltaTime)
						{
							held = Climbing(me);
							yield return null;
						}
						Check(ref ok, held, "a ladder at " + F(t[1]) + "," + F(t[2]) + " takes hold of the player" + (held ? "" : " (Raft's controller isn't climbing)"));
						checks++;
						PlayerMove.To(me, p + Vector3.up * 0.1f);
						break;
					}
					case "climbdown": // (12-26: the same ladder down again, from the floor at its top to its foot, unhurt)
					case "climbup":
					{
						// climbup x z [h=]: the ladder nearest the point (of several over each other the one at that height) climbed with Raft's own keys, off at its top (climb only checks that Raft
						// takes hold) - on the island as the quest has left it: a hatch open by now
						Vector3 p = PlayPoint(F(t[1]), F(t[2]));
						List<Collider> lad = LadderChains(playEntry).OrderBy(c => Mathf.Round(c.Min(o => ScFlat(o.bounds.center, p)))).ThenBy(c => opt.ContainsKey("h") ? c.Min(o => Mathf.Abs(o.bounds.center.y - playEntry.Position.y - F(opt["h"]))) : 0f).FirstOrDefault();
						if (lad == null || lad.Min(o => ScFlat(o.bounds.center, p)) > 3f) { Check(ref ok, false, "a ladder near " + t[1] + "," + t[2]); break; }
						Bounds lb = lad[0].bounds;
						foreach (Collider c in lad) lb.Encapsulate(c.bounds);
						Vector3 lf = LadderRoot(lad[0]).forward; lf.y = 0f; lf.Normalize();
						if (reachMask == 0) reachMask = ~0;
						// (12-24: a camera flight holds the player - Opening Move's board, 23 s as the ladder appears: waited out)
						for (float w = 0f; w < 60f && me.PersonController != null && !me.PersonController.enabled; w += 0.5f) { hbProg++; yield return new WaitForSeconds(0.5f); }
						bool gotUp = false; string how = "";
						ReachInputOn(1);
						try
						{
							if (verb == "climbdown") yield return LadderClimbDownOne(me, playEntry, lb, lf, playOffset, (o, w) => { gotUp = o; how = w; });
							else yield return LadderClimbOne(me, playEntry, lb, lf, playOffset, (o, w) => { gotUp = o; how = w; });
						}
						finally { ReachInputOff(); }
						Check(ref ok, gotUp, "climbed " + (verb == "climbdown" ? "down " : "") + "the ladder at " + F(t[1]) + "," + F(t[2]) + " with the keys: " + how);
						checks++;
						break;
					}
					case "zone":
						Check(ref ok, ScEnterZone(playEntry, Rest(line, 1).Trim()), "zone '" + Rest(line, 1).Trim() + "' there");
						owed += 1.2f;
						break;
					case "air":
					{
						// air <zone id> [here]: a diver in the air pocket breathes - put there with little breath left, it is full again a
						// moment later (only a shown zone: one still hidden isn't found). here: not put there - the player came in on
						// their own (a walk or swim before it) and must stand in the pocket already
						string[] aw = Rest(line, 1).Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
						string zid = aw.Length > 0 ? aw[0] : "";
						bool airHere = aw.Length > 1 && aw[1] == "here";
						TriggerZone pocket = playEntry.Root.GetComponentsInChildren<TriggerZone>(false).FirstOrDefault(x => x.Id == zid && x.Air);
						Check(ref ok, pocket != null, "an air pocket '" + zid + "' there");
						if (pocket == null) break;
						if (airHere)
						{
							float off = Vector3.Distance(me.transform.position, pocket.transform.position);
							Check(ref ok, off <= pocket.Radius + 0.5f, "the player in the air pocket '" + zid + "' on their own (" + off.ToString("F1") + " m from its middle, radius " + pocket.Radius.ToString("F1") + ")");
						}
						else PlayerMove.To(me, pocket.transform.position);
						yield return new WaitForSeconds(0.5f);
						me.Stats.stat_oxygen.Value = me.Stats.stat_oxygen.Max * 0.1f;
						yield return new WaitForSeconds(1.2f);
						float breath = me.Stats.stat_oxygen.Value / Mathf.Max(0.01f, me.Stats.stat_oxygen.Max);
						Check(ref ok, breath > 0.9f, "breathing in the air pocket '" + zid + "': breath back to " + (breath * 100f).ToString("F0") + " %");
						break;
					}
					case "read":
					{
						// (a note, or the note in a chest - read once the chest is emptied, as its hint says)
						string title = Rest(line, 1).Trim();
						CustomNote inChest = playEntry.Root.GetComponentsInChildren<CustomNote>(true).FirstOrDefault(c => c.GetComponent<LootCrate>() != null && (c.Title ?? "").IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0);
						bool plain = playEntry.Root.GetComponentsInChildren<CustomNote>(true).Any(c => c.GetComponent<LootCrate>() == null && (c.Title ?? "").IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0);
						if (!plain && inChest != null) { PutPlayerNear(inChest.transform); NoteReader.Open(inChest); NoteReader.Close(); }
						else ScReadNote(playEntry, title);
						Check(ref ok, plain || inChest != null, "a note '" + title + "' to read");
						owed += 1.2f;
						break;
					}
					case "dig":
					{
						// (dig [n]: the island's buried treasure n (0 = the first) dug up as a player's shovel does - three digs -
						// and its chest picked up)
						bool digAt = t.Length > 3 && t[1] == "at";
						int dn = t.Length > 1 && !digAt ? int.Parse(t[1], CultureInfo.InvariantCulture) : 0;
						BuriedTreasure bt = digAt ? playEntry.Root.GetComponentsInChildren<BuriedTreasure>(true).OrderBy(b => ScFlat(b.transform.position, PlayPoint(F(t[2]), F(t[3])))).FirstOrDefault(b => ScFlat(b.transform.position, PlayPoint(F(t[2]), F(t[3]))) < 4f)
							: playEntry.Root.GetComponentsInChildren<BuriedTreasure>(true).FirstOrDefault(b => b.Number == dn);
						Check(ref ok, bt != null && bt.Point != null, "buried treasure " + dn + " there");
						if (bt == null || bt.Point == null) break;
						MethodInfo digOnce = typeof(TreasurePoint).GetMethod("ProgressExcevation", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
						PutPlayerNear(bt.transform, 1.5f);
						for (int di = 0; di < 3; di++) { digOnce.Invoke(bt.Point, new object[] { 1, true }); yield return new WaitForSeconds(0.6f); }
						yield return new WaitForSeconds(1.5f);
						PickupItem dug = bt.Point.pickupNetworked != null ? bt.Point.pickupNetworked.GetComponent<PickupItem>() : null;
						Check(ref ok, dug != null && !bt.Point.IsBuried, "treasure " + dn + " dug up");
						Pickup digger = RAPI.GetLocalPlayer().GetComponentInChildren<Pickup>(true);
						if (dug != null && digger != null) digger.PickupItemByType(dug, true);
						checks++;
						owed += 1.5f;
						break;
					}
					case "open":
						Check(ref ok, ScOpenChest(playEntry, Rest(line, 1).Trim()) != null, "chest '" + Rest(line, 1).Trim() + "' opened");
						owed += 1.2f;
						break;
					case "hand": // (a "Bring items" step whose receiver is a chest: what the player carries goes in)
						Check(ref ok, QuestSteps.HandIn(playEntry, Rest(line, 1).Trim()), "'" + Rest(line, 1).Trim() + "' took what the player brought");
						owed += 1.2f;
						break;
					case "reach":
					{
						string why = ScReach(playEntry, Rest(line, 1).Trim());
						Check(ref ok, why == null, "chest '" + Rest(line, 1).Trim() + "' within reach of the player's eye" + (why != null ? " - " + why : ""));
						break;
					}
					case "openat":
					{
						Vector3 p = PlayPoint(F(t[1]), F(t[2]));
						LootCrate chest = playEntry.Root.GetComponentsInChildren<LootCrate>(true).OrderBy(c => ScFlat(c.transform.position, p)).FirstOrDefault();
						Check(ref ok, chest != null && ScFlat(chest.transform.position, p) < 4f, "a chest at " + t[1] + "," + t[2] + (chest != null ? " (" + ScFlat(chest.transform.position, p).ToString("F1") + " m off)" : ""));
						if (chest != null) { PutPlayerNear(chest.transform); chest.LastGiven = new List<string>(); chest.Open(); }
						checks++;
						owed += 1.2f;
						break;
					}
					case "use":
					{
						// (use <name> stay: used from where the player is - standing on a lift, it carries them)
						string what = Rest(line, 1).Trim();
						// (use <islander> pick <n>, 11-05: answer n of the islander's dialogue picked as a player's click does - ends in
						// Islanders.Talked with that choice, so its on.choice effects are checked in this play; a CITalk after the play
						// can't be, as the next play spawns the island again)
						// (use <islander> hidden <n>, 12-24: its dialogue paged on to its answers, answer n not among them - a gift asked
						// for once, "-> end +flag ?!flag", is gone the next time; closed without a pick)
						System.Text.RegularExpressions.Match hm = System.Text.RegularExpressions.Regex.Match(what, @"^(.+?)\s+hidden\s+(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
						if (hm.Success)
						{
							string who = hm.Groups[1].Value.Trim();
							int answer = int.Parse(hm.Groups[2].Value);
							IslandObjectRef talker = ScObjOf(playEntry, who);
							Islander isl = talker != null ? talker.GetComponentInChildren<Islander>(true) : null;
							Check(ref ok, isl != null, "islander '" + who + "' there");
							if (isl == null) break;
							PutPlayerNear(talker.transform);
							isl.Talk();
							yield return new WaitForSeconds(0.4f);
							for (int pg = 0; pg < 12 && DialoguePanel.IsOpen && DialoguePanel.ShownNumbers.Count == 0; pg++) { DialoguePanel.Next(); yield return new WaitForSeconds(0.1f); }
							List<string> shown = DialoguePanel.ShownAnswers;
							Check(ref ok, DialoguePanel.IsOpen && shown.Count > 0 && !DialoguePanel.ShownNumbers.Contains(answer), "'" + who + "': answer " + answer + " not shown (" + string.Join(" / ", shown.ToArray()) + ")");
							DialoguePanel.Close();
							owed += 1.2f;
							break;
						}
						System.Text.RegularExpressions.Match pm = System.Text.RegularExpressions.Regex.Match(what, @"^(.+?)\s+pick\s+(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
						if (pm.Success)
						{
							string who = pm.Groups[1].Value.Trim();
							int answer = int.Parse(pm.Groups[2].Value);
							IslandObjectRef talker = ScObjOf(playEntry, who);
							Islander isl = talker != null ? talker.GetComponentInChildren<Islander>(true) : null;
							Check(ref ok, isl != null, "islander '" + who + "' there");
							if (isl == null) break;
							PutPlayerNear(talker.transform);
							int talks = Islanders.Talks;
							DialoguePanel.LastClose = null;
							isl.Talk();
							Check(ref ok, DialoguePanel.IsOpen, "'" + who + "' opens a dialogue");
							yield return new WaitForSeconds(0.4f);
							Check(ref ok, DialoguePanel.IsOpen, "'" + who + "''s dialogue stays open (" + (DialoguePanel.LastClose ?? "-") + ")");
							DialoguePanel.Pick(answer);
							Check(ref ok, !DialoguePanel.IsOpen && Islanders.Talks > talks, "answer " + answer + " picked: dialogue closed, Islanders.Talked ran");
							Log("  (islander '" + who + "': answer " + answer + " picked)");
							owed += 1.2f;
							break;
						}
						bool stay = what.EndsWith(" stay");
						if (stay) what = what.Substring(0, what.Length - 5).Trim();
						// (use <name> at <x> <z>, 12-16: the piece of that name nearest to x z that has a use of its own - pieces shown and
						// hidden together share one name)
						System.Text.RegularExpressions.Match am = System.Text.RegularExpressions.Regex.Match(what, @"^(.+?)\s+at\s+(-?[\d.]+)\s+(-?[\d.]+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
						IslandObjectRef used;
						if (am.Success)
						{
							what = am.Groups[1].Value.Trim();
							used = ScObjNear(playEntry, what, PlayPoint(F(am.Groups[2].Value), F(am.Groups[3].Value)));
							// (mode early: a piece that hides once used - the moon off its hook - was used by the next step's work already)
							if (used != null) { if (quietCheck) earlyUsed.Add(am.Value); }
							else if (!quietCheck && playMode == "early" && earlyUsed.Contains(am.Value)) { Log("  (early, used already: '" + what + "')"); break; }
							Check(ref ok, used != null, "object '" + what + "' with a use, shown, within 3 m of " + am.Groups[2].Value + " " + am.Groups[3].Value);
						}
						else
						{
							used = ScObjOf(playEntry, what);
							Check(ref ok, used != null, "object '" + what + "' there");
							if (used == null) // (why: the island gone, or only this piece)
								Log("  (island root " + (playEntry == null ? "no entry" : playEntry.Root == null ? "gone" : playEntry.Root.GetComponentsInChildren<IslandObjectRef>(true).Length + " named pieces, entry " + playEntry.Name) + ")");
						}
						// (standing on a lift: its ride takes the full time, as before)
						if (stay) { if (used != null) Behaviours.Fire(playEntry, used.Index, "use", true); yield return new WaitForSeconds(1.2f); }
						else { if (used != null) ScUse(playEntry, used, what); owed += 1.2f; }
						// (12-24, mode guest: until the host has answered, and how long that took)
						if (guest && used != null && playEntry.Root != null)
						{
							float asked = Time.unscaledTime;
							while (used != null && Time.unscaledTime - asked < 6f && (Behaviours.AwaitingForTest(playEntry, used.Index, "use") || Behaviours.SignalLockedForTest(playEntry, used.Index, "use"))) yield return null;
							if (Time.unscaledTime - asked > 0.05f) Log("  the host answered after " + (Time.unscaledTime - asked).ToString("F2") + " s");
						}
						break;
					}
					case "code":
					{
						// (code <name> <digits> [wrong]: the object's keypad code lock opened as a player does it - CodeLock;
						// "wrong": the digits must not open it)
						bool wrong = t.Length > 3 && t[t.Length - 1] == "wrong";
						int dn = wrong ? t.Length - 2 : t.Length - 1;
						string digits = t[dn];
						string what = string.Join(" ", t.Skip(1).Take(dn - 1).ToArray());
						IslandObjectRef pad = ScObjOf(playEntry, what);
						Check(ref ok, pad != null && CodeLock.HasCode(pad.Props), "object '" + what + "' with a keypad code");
						if (pad == null || !CodeLock.HasCode(pad.Props)) break;
						PutPlayerNear(pad.transform);
						PutPlayerByHighPad(pad.transform);
						CodeLock.Use(playEntry, pad.Index, ObjectProps.Get(pad.Props, CodeLock.Code), pad.transform);
						yield return new WaitForSeconds(0.6f);
						foreach (char c in digits) CodeLock.Press(c.ToString());
						CodeLock.Press("OK");
						yield return new WaitForSeconds(1.2f);
						if (wrong) Check(ref ok, !CodeLock.Unlocked(playEntry, pad.Index), "code " + digits + " doesn't open '" + what + "'");
						else Check(ref ok, !CodeLock.IsOpen && CodeLock.Unlocked(playEntry, pad.Index), "code " + digits + " opens '" + what + "'");
						CodeLock.Close();
						break;
					}
					case "term":
					{
						// (term <name> <test>[,<test>...]: the computer's tests (1 = its first) played right on its screen
						// as a player does it - Terminal; each must end passed)
						string what = string.Join(" ", t.Skip(1).Take(t.Length - 2).ToArray());
						IslandObjectRef pc = ScObjOf(playEntry, what);
						Check(ref ok, pc != null && Terminal.Has(pc.Props), "object '" + what + "' with tests (term.tests)");
						if (pc == null || !Terminal.Has(pc.Props)) break;
						PutPlayerNear(pc.transform);
						PutPlayerByHighPad(pc.transform);
						foreach (string n in t[t.Length - 1].Split(','))
						{
							int k = (int)F(n) - 1;
							Terminal.Use(playEntry, pc.Index, pc.Props, pc.transform);
							yield return new WaitForSeconds(0.4f);
							bool passed = false;
							yield return Terminal.PlayRight(k, v => passed = v);
							Check(ref ok, passed, "test " + n + " (" + (k >= 0 && k < Terminal.TestsOf(pc.Props).Length ? Terminal.TestsOf(pc.Props)[k] : "none") + ") of '" + what + "' passed");
							yield return new WaitForSeconds(1.6f);
						}
						Terminal.Close();
						break;
					}
					case "kill":
					{
						string label = Rest(line, 1).Trim();
						yield return ScWaitAnimals(playEntry, label, 1, 15f);
						List<AI_NetworkBehaviour> animals = ScAnimals(playEntry, label);
						if (animals.Count == 0)
						{
							// (12-24, none found - The Deep Count's angler fish on player 2's game: where every one of the kind is, hidden ones too)
							var kinds = new HashSet<AI_NetworkBehaviourType>(playEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true).Where(p => p.Kind != null && label.StartsWith(p.Kind.Label, StringComparison.OrdinalIgnoreCase)).Select(p => p.Kind.Type));
							foreach (AI_NetworkBehaviour a in Resources.FindObjectsOfTypeAll<AI_NetworkBehaviour>().Where(a => a != null && a.gameObject.scene.IsValid() && kinds.Contains(a.behaviourType)).Take(12))
								Log("  a " + a.behaviourType + " #" + a.ObjectIndex + " at " + (a.transform.position - playEntry.Position).ToString("F0") + " from the island, " + (a.gameObject.activeInHierarchy ? "active" : "NOT active") + (a.networkEntity == null ? ", no entity" : a.networkEntity.IsDead ? ", dead" : ", alive " + a.networkEntity.stat_health.Value.ToString("0")));
							if (guest) { Log("HOSTDO CICreatures " + playEntry.HostName); yield return new WaitForSeconds(5f); }
						}
						Check(ref ok, animals.Count > 0, "animals '" + label + "' to defeat (" + animals.Count + ")");
						// (then back where the player stood: left by the last animal, a later 'reach' step was done before the play
						// walked there)
						Network_Player killer = RAPI.GetLocalPlayer();
						Vector3 back = killer != null ? killer.transform.position - playEntry.Position : Vector3.zero;
						ControllerType backType = killer != null ? killer.PersonController.controllerType : ControllerType.Ground;
						foreach (AI_NetworkBehaviour a in animals) { if (a == null) continue; PutPlayerNear(a.transform); ScKill(a); yield return new WaitForSeconds(0.4f); } // (a puffer fish that burst is gone: Rootcellar Deep 10-25)
						if (killer != null && animals.Count > 0) { PlayerMove.To(killer, playEntry.Position + back, backType); KeepAlive(killer); }
						owed += 2f;
						break;
					}
					case "deep": // deep <label>: the big sea monster that lives here: warns, comes, a whole real fight, its net (DevTestsDeepMonsters)
					{
						bool beaten = false; yield return DeepPlay(playEntry, Rest(line, 1).Trim(), g => beaten = g); Check(ref ok, beaten, "the big one here: " + (beaten ? "beaten, and its net came up" : string.Join("; ", monsterWrong.ToArray()))); checks++; break;
					}
					case "catch":
					{
						// catch <label> [n]: animals caught as Raft's net does it (captured, carried off)
						string label = t.Length > 2 && !char.IsLetter(t[t.Length - 1][0]) ? string.Join(" ", t.Skip(1).Take(t.Length - 2).ToArray()) : Rest(line, 1).Trim();
						int want = t.Length > 2 && !char.IsLetter(t[t.Length - 1][0]) ? (int)F(t[t.Length - 1]) : 1;
						yield return ScWaitAnimals(playEntry, label, want, 15f);
						// (only the island's own: animals caught in an earlier run stay in the world, without a spawn spot)
						var animals = ScAnimals(playEntry, label).OfType<AI_NetworkBehaviour_Domestic>()
							.Where(an => guest || (an.connectedSpawner != null && an.connectedSpawner.transform.IsChildOf(playEntry.Root.transform))).Take(want).ToList();
						Check(ref ok, animals.Count >= want, "animals '" + label + "' to catch (" + animals.Count + " of " + want + ")");
						foreach (AI_NetworkBehaviour_Domestic a in animals) yield return ScCarryHome(a, false);
						owed += 1f;
						break;
					}
					case "craft":
					case "fish":
					{
						// craft <Item> [n] / fish <Item> [n]: the player made it (crafted or cooked) / caught it with the rod: the item in
						// the bag and the quest told, as Raft's own machines and rod do
						string item = t[1];
						int n = t.Length > 2 ? (int)F(t[2]) : 1;
						Check(ref ok, ItemManager.GetItemByName(item) != null, "Raft has an item '" + item + "' to " + t[0]);
						if (ItemManager.GetItemByName(item) == null) break;
						me.Inventory.AddItem(item, n);
						if (t[0] == "craft") QuestSteps.Made(item, n); else QuestSteps.Caught(item, n);
						owed += 1.2f;
						break;
					}
					case "gather":
					{
						// gather <Item> [n]: picks up the island's own pickups that give it, the nearest first, the player at each and
						// Raft's own hand pickup, until n of it came into the bag (a "Gather" step counts as in play)
						string item = t[1];
						int n = t.Length > 2 ? (int)F(t[2]) : 1, had = me.Inventory.GetItemCount(item), tries = 0;
						Pickup hands = me.GetComponentInChildren<Pickup>();
						var tried = new HashSet<PickupItem>();
						while (hands != null && me.Inventory.GetItemCount(item) - had < n && tries < n * 2 + 6)
						{
							PickupItem next = playEntry.Root.GetComponentsInChildren<PickupItem>().Where(q => q != null && !tried.Contains(q) && q.canBePickedUp && GatherGives(q, item))
								.OrderBy(q => Vector3.Distance(q.transform.position, me.transform.position)).FirstOrDefault();
							if (next == null) break;
							tried.Add(next);
							tries++;
							PlayerMove.To(me, next.transform.position + Vector3.up * 1.2f);
							KeepAlive(me);
							yield return new WaitForSeconds(0.3f);
							try { hands.PickupItem(next, true, false); }
							catch (Exception e) { Log("  gather: " + next.name + ": " + e.Message); }
							yield return new WaitForSeconds(0.4f);
						}
						int got = me.Inventory.GetItemCount(item) - had;
						Check(ref ok, got >= n, "gathered " + got + " of " + n + " " + item + " (" + tries + " picked up)");
						owed += 1f;
						break;
					}
					case "tame":
					{
						// tame <spot or animal> to <x> <z> [to <x> <z> …] (the last is the pen, the ones before are the way round things): feeds one of the island's animals by hand (the food held within 3 m, as a
						// player does) and walks to x z a few steps at a time with it following, until it is in its pen
						int to = Array.IndexOf(t, "to");
						if (to < 2 || t.Length < to + 3) { Fail("play " + name + ": tame <spot or animal> to <x> <z>"); ok = false; break; }
						string who = string.Join(" ", t.Skip(1).Take(to - 1).ToArray());
						var way = new List<Vector3>();
						for (int w = to; w + 2 < t.Length && t[w] == "to"; w += 3) way.Add(PlayPoint(F(t[w + 1]), F(t[w + 2])));
						Vector3 pen = way[way.Count - 1];
						var spots = Taming.Spots(playEntry, who);
						Check(ref ok, spots.Count > 0, "a spot of '" + who + "' to tame");
						if (spots.Count == 0) break;
						// (12-24, mode guest: a spot's own list and the penned count are the host's - player 2 goes by the animals its game shows
						// near the spot, not those already at the pen, and by the quest's own count)
						Func<CreatureSpawnPoint, IEnumerable<AI_NetworkBehaviour>> herd = sp => guest
							? Animals.All.Where(a => a != null && a.behaviourType == sp.Kind.Type && ScFlat(a.transform.position, sp.transform.position) < 60f && ScFlat(a.transform.position, pen) > 5f)
							: sp.Spawned.Where(a => a != null);
						Func<int> pennedNow = () => guest ? Taming.Found(playEntry, who) : Taming.Penned;
						for (float w = 0f; w < 20f && !spots.Any(q => herd(q.Value).Any()); w += 0.5f) yield return new WaitForSeconds(0.5f);
						int fed = Taming.Fed, penned = pennedNow();
						AI_NetworkBehaviour beast = null;
						float t0 = Time.realtimeSinceStartup;
						while (Taming.Fed == fed && Time.realtimeSinceStartup - t0 < 15f)
						{
							var near = spots.SelectMany(q => herd(q.Value).Select(a => new KeyValuePair<AI_NetworkBehaviour, string>(a, Taming.FoodOf(q.Key.Props, q.Value.Kind.Type))))
								.OrderBy(q => Vector3.Distance(q.Key.transform.position, me.transform.position)).ToList();
							if (near.Count == 0) break;
							if (beast == null)
							{
								Gw4Take(me, near[0].Value);
								me.Inventory.AddItem(near[0].Value, 2);
								Check(ref ok, GrHold(me, near[0].Value), "the player holds " + near[0].Value);
							}
							beast = near[0].Key;
							if (Vector3.Distance(beast.transform.position, me.transform.position) > 2f) PlayerMove.To(me, beast.transform.position + Vector3.up * 1.2f + Vector3.right * 1.2f);
							KeepAlive(me);
							yield return new WaitForSeconds(0.25f);
						}
						Check(ref ok, Taming.Fed > fed, "'" + who + "' eats from the hand (" + Taming.Why + ")");
						if (Taming.Fed == fed || beast == null) break;
						int leg = 0, back = 0;
						for (int i = 0; i < 90 && pennedNow() == penned; i++)
						{
							// (left behind - it stays where it is, still tame: back to it, as a player does, and the way again from there.
							// Supper for Eight 12-24: the goat had run off in the first steps and the player walked to the pen alone)
							if (beast != null && back < 4 && Vector3.Distance(Flat(beast.transform.position), Flat(me.transform.position)) > 9f)
							{
								back++; leg = 0;
								Log("  went back for '" + who + "', " + Vector3.Distance(Flat(beast.transform.position), Flat(me.transform.position)).ToString("F1") + " m behind");
								PlayerMove.To(me, beast.transform.position + Vector3.up * 1.2f + Vector3.right * 1.6f);
								KeepAlive(me);
								yield return new WaitForSeconds(2f);
							}
							while (leg < way.Count && Vector3.Distance(Flat(me.transform.position), Flat(way[leg])) <= 0.6f) leg++;
							if (leg >= way.Count) break;
							Vector3 goal = way[leg];
							Vector3 dir = goal - me.transform.position; dir.y = 0f;
							Vector3 next = dir.magnitude < 4.5f ? new Vector3(goal.x, me.transform.position.y, goal.z) : me.transform.position + dir.normalized * 3.5f;
							MovePlayerTo(next);
							KeepAlive(me);
							yield return new WaitForSeconds(1.2f);
							for (float w = 0f; w < 6f && beast != null && Vector3.Distance(Flat(beast.transform.position), Flat(me.transform.position)) > 6f; w += 0.25f) yield return new WaitForSeconds(0.25f);
						}
						for (float w = 0f; w < 25f && pennedNow() == penned; w += 0.25f) { KeepAlive(me); yield return new WaitForSeconds(0.25f); }
						Check(ref ok, pennedNow() > penned, "'" + who + "' is in its pen (" + (beast == null ? "gone" : Vector3.Distance(Flat(beast.transform.position), Flat(pen)).ToString("F1") + " m from it, at " + beast.transform.position.ToString("F1")) + "; " + Taming.Why + ")");
						owed += 1f;
						break;
					}
					case "plan":
					{
						// plan <name>: the test world plays a world plan from its start (a clean slate of the story first);
						// plan end: the world's story back to Raft's, the plan's islands gone
						if (!(SaveAndLoad.CurrentGameFileName ?? "").StartsWith("CI ")) { Fail("play " + name + ": a plan only in a test world 'CI ...' (it changes the world's story)"); yield break; }
						string plan = Rest(line, 1).Trim();
						// (11-09 w03: a play started the moment a new world was ready set its plan before the director's new-world
						// start, which set the world's plan back to 'Random islands' - the story stayed Raft's. It waits for that first)
						for (float wt = 0f; wt < 60f && !(LoadSceneManager.IsGameSceneLoaded && WorldDirector.WorldHandled); wt += Time.unscaledDeltaTime) yield return null;
						PlanCleanSlate();
						if (plan == "end")
						{
							WorldDirector.SetPlan(WorldPlan.RandomName, false);
							StoryChain.OnWorldRead();
							IslandWorldState.Save();
							planMode = false;
							playEntry = null;
							Log("  the world's story is Raft's again");
							break;
						}
						Check(ref ok, ScSetPlan(plan, true), "the world gets the plan '" + plan + "'");
						checks++;
						planMode = true;
						playEntry = null;
						yield return new WaitForSeconds(1f);
						Log("  the story: " + string.Join(" > ", StoryChain.Steps.Select(StoryChain.StepName).ToArray()));
						break;
					}
					case "note":
					{
						// note <Raft story island>: Raft's note that gives its frequency read, as reading it in the game does
						ChunkPointType nt = StoryOrder.Parse(Rest(line, 1).Trim());
						if (nt == ChunkPointType.None) { Check(ref ok, false, rl.Where + ": no Raft story island '" + Rest(line, 1).Trim() + "'"); break; }
						PlayNote(nt);
						StoryChain.Tick();
						yield return new WaitForSeconds(1f);
						break;
					}
					case "tune":
					{
						// tune <rule>: the Receiver tuned to a plan island's frequency (unlocked by then): the island comes
						string rule = Rest(line, 1).Trim();
						StoryChain.Tick();
						string freq = StoryChain.FrequencyOf(rule);
						Check(ref ok, freq != null, "a frequency on the Receiver for '" + rule + "' (" + (freq ?? "none") + ")");
						// (brought is enough: with the test's raft standing still, earlier islands take the spots ahead and one may come
						// beyond the load distance - Thornwood 1530 m off - loading as the player goes there, as in a game)
						yield return TuneTo(rule, 60f, false, () => StoryChain.WaitsForRoom(rule));
						// (no room ahead of the test's raft, which stood still while the player went from island to island: the earlier
						// islands lie all round it. In a game the raft is at the last island. The raft moved 600 m on, up to 4 times -
						// The End of the Ocean's Command Well (300 m) and The City That Never Sank's Foundation Piles (400 m), 11-07)
						for (int move = 0; move < 4 && !IslandWorldState.Islands.Any(x => x.Rule == rule) && StoryChain.WaitsForRoom(rule); move++)
						{
							Raft raft = UnityEngine.Object.FindObjectOfType<Raft>();
							if (raft == null || raft.body == null) break;
							Vector3 dir = Flat(Raft.direction).sqrMagnitude > 0.01f ? Flat(Raft.direction).normalized : Vector3.forward;
							raft.body.position = raft.body.position + dir * 600f;
							raft.body.velocity = Vector3.zero;
							Physics.SyncTransforms();
							OnRaftCommand();
							Log("  (no room for '" + rule + "' ahead of the raft, which stood still: the raft moved 600 m on)");
							yield return new WaitForSeconds(3f);
							StoryChain.RetryNow(rule);
							yield return TuneTo(rule, 40f, false);
						}
						// (one that comes within the load distance spawns a moment later: the steps after it need it loaded - The
						// Abyss Expedition's sunken island, 293 m off, wasn't yet)
						yield return WaitFor(() => IslandWorldState.Islands.Any(x => x.Rule == rule && (x.Root != null || (x.Position - me.transform.position).magnitude > 450f)), 30f);
						IslandWorldState.Entry e = IslandWorldState.Islands.FirstOrDefault(x => x.Rule == rule);
						Check(ref ok, e != null, "tuned to " + freq + ": '" + rule + "' comes" + (e != null ? " ('" + e.HostName + "', " + (e.Position - me.transform.position).magnitude.ToString("F0") + " m away" + (e.Root == null ? ", loads as players come near" : "") + ")" : ""));
						checks += 2;
						if (e != null) { playEntry = e; playOffset = Vector2.zero; }
						break;
					}
					case "sail":
					{
						// sail <km>: the raft has sailed that much further - as the distance sailed counts it, for a plan's
						// km rules (The Long Voyage's side trips come at 2 to 32 km); "arrive <rule>" then waits for the island
						float km = t.Length > 1 ? F(t[1]) : 1f;
						WorldDirector.Sailed += km * 1000f;
						Log("  sailed " + Num(km) + " km more: " + (WorldDirector.Sailed / 1000f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " km in all");
						yield return new WaitForSeconds(0.5f);
						break;
					}
					case "arrive":
					{
						// arrive <rule>: the island a plan rule brings by itself (ahead of the raft at the start, near another island
						// when a quest is done, after a visit) comes; the steps after it play on it
						string rule = Rest(line, 1).Trim();
						StoryChain.Tick();
						// (brought is enough: one brought past the unload distance from a player still on the last island loads,
						// unloads a moment later and loads again as the raft comes near - "island" takes the player there. Waiting for
						// it loaded failed a plan run now and then: Silver Screen's Keeper's Light brought 900 m off, 2026-10-19)
						Func<bool> came = () => IslandWorldState.Islands.Any(x => x.Rule == rule && !x.Failed && (x.Root != null || !x.Loading));
						yield return WaitFor(came, 20f);
						// (not yet: most often no free spot ahead of the test's raft, which stood still while the earlier islands came
						// all round it - in a game it sails on. The raft moves 600 m on, up to 4 times: The Long Voyage's Crane Yard
						// waited with Thornwood 148 m off while the player swam at Mayor's Wharf, and a puffer fish killed him, 11-07)
						for (int move = 0; move < 4 && !came(); move++)
						{
							Raft raft = UnityEngine.Object.FindObjectOfType<Raft>();
							if (raft == null || raft.body == null) break;
							Vector3 dir = Flat(Raft.direction).sqrMagnitude > 0.01f ? Flat(Raft.direction).normalized : Vector3.forward;
							raft.body.position = raft.body.position + dir * 600f;
							raft.body.velocity = Vector3.zero;
							Physics.SyncTransforms();
							OnRaftCommand();
							Log("  ('" + rule + "' not here after a while: the raft, which stood still, moved 600 m on)");
							yield return WaitFor(came, 20f);
						}
						IslandWorldState.Entry e = IslandWorldState.Islands.FirstOrDefault(x => x.Rule == rule && !x.Failed);
						Check(ref ok, e != null, "'" + rule + "' comes" + (e != null ? " ('" + e.HostName + "', " + (e.Position - me.transform.position).magnitude.ToString("F0") + " m away" + (e.Root == null ? ", not loaded yet" : "") + ")" : ""));
						checks++;
						if (e != null) { playEntry = e; playOffset = Vector2.zero; }
						break;
					}
					case "expect":
						checks++;
						if (t.Length > 2 && t[1] == "chain")
						{
							// expect chain <rule|Raft story island> done|unlocked|locked: its place in the story (a moment allowed)
							ChunkPointType ct = StoryOrder.Parse(t[2]);
							string key = ct != ChunkPointType.None ? StoryChain.RaftKey(ct) : "rule:" + t[2], state = t.Length > 3 ? t[3].ToLowerInvariant() : "done";
							Func<bool> holds = () => state == "done" ? StoryChain.Done.Contains(key) : state == "locked" ? !StoryChain.Unlocked.Contains(key) && !StoryChain.Done.Contains(key) : StoryChain.Unlocked.Contains(key);
							for (float w = 0f; w < 15f && !holds(); w += 0.5f) { StoryChain.Tick(); yield return new WaitForSeconds(0.5f); }
							Check(ref ok, holds(), "the story: " + StoryChain.StepName(key) + " " + state + " (" + string.Join(" > ", StoryChain.Steps.Select(x => StoryChain.StepName(x) + (StoryChain.Done.Contains(x) ? " (done)" : StoryChain.Unlocked.Contains(x) ? " (unlocked)" : "")).ToArray()) + ")");
							break;
						}
						if (t.Length > 2 && t[1] == "quests")
						{
							// expect quests <story steps done> [sidetrips]: the journal's count (QC5) - the plan's story group with that many
							// done; sidetrips: the plan's other islands counted already, before they come
							int want = (int)F(t[2]), sd = -1, sn = 0, on = 0;
							for (float w = 0f; w < 15f; w += 0.5f)
							{
								List<QuestCount.Quest> qs = QuestCount.All();
								sd = qs.Count(x => x.Group == QuestCount.PlanStory && x.Done); sn = qs.Count(x => x.Group == QuestCount.PlanStory);
								on = qs.Count(x => x.Group == QuestCount.PlanIslands);
								if (sd == want) break;
								StoryChain.Tick(); yield return new WaitForSeconds(0.5f);
							}
							int qd, qt;
							QuestCount.Count(QuestCount.All(), out qd, out qt);
							Check(ref ok, sd == want, "the journal's count: the plan's story " + sd + " of " + sn + " done (expected " + want + "), all " + qd + "/" + qt);
							if (t.Length > 3 && t[3] == "sidetrips") Check(ref ok, on > 0, "the journal counts the plan's side trips from the start (" + on + ")");
							break;
						}
						if (t.Length > 2 && t[1] == "spinsown")
						{
							// (turning around its own up axis: that axis stays put while the object turns - a water wheel)
							IslandObjectRef r = ScObjOf(playEntry, t[2]);
							if (r == null) { Check(ref ok, false, "'" + t[2] + "' to spin (not there)"); break; }
							Vector3 up0 = r.transform.up, fwd0 = r.transform.forward;
							// (up to 3 s: a camera that sweeps to and fro may be at its turning point in the first second - SL6, 2026-10-19)
							float tilt = 0f, turned = 0f;
							for (int k = 0; k < 3 && turned <= 5f; k++)
							{
								yield return new WaitForSeconds(1f);
								tilt = Mathf.Max(tilt, Vector3.Angle(up0, r.transform.up)); turned = Mathf.Max(turned, Vector3.Angle(fwd0, r.transform.forward));
							}
							Check(ref ok, tilt < 2f && turned > 5f, "'" + t[2] + "' turns around its own axis (its axis moved " + tilt.ToString("F1") + " deg, it turned " + turned.ToString("F1") + " deg)");
							break;
						}
						if (groupLeft > 0) groupLeft--;  // (its group held together: checked at once)
						else if (owed > 0f && settleAllFalse && settleGroup != null && settleGroup.Count > 0 && settleGroup[0] == rl)
						{
							// (polled for at most the time it waited before: owed + its 0.3 s)
							float budget = owed + 0.3f, w = 0f;
							bool all = settleGroup.All(PlayQuiet);
							while (!all && w < budget) { yield return new WaitForSeconds(0.1f); w += 0.1f; all = settleGroup.All(PlayQuiet); }
							settleLeft = Mathf.Max(0f, budget - w);
							groupLeft = all ? settleGroup.Count - 1 : 0;
							owed = 0f; settleGroup = null;
						}
						else { yield return new WaitForSeconds(owed + 0.3f); owed = 0f; settleGroup = null; }
						try { PlayExpect(t, line, ref ok); }
						catch (Exception e) { Check(ref ok, false, rl.Where + " (" + line + "): " + e.Message); }
						break;
					case "wait":
						if (t.Length > 1 && t[1] == "covers")
						{
							// (the hill over the island's caves and the rock over its dens' mouths: a picture before them shows gaps a player never comes
							// near in time, 2027-01-02)
							float from = Time.realtimeSinceStartup; string noHill = null;
							yield return HillWait.For(() => playEntry != null ? playEntry.Root : null, 120f, s => noHill = s);
							checks++;
							Check(ref ok, noHill == null, "the hill over the caves and the rock over the dens' mouths are done, " + Took(from) + " waited" + (noHill != null ? " - " + noHill : ""));
							break;
						}
						owed += t.Length > 1 ? F(t[1]) : 1f;
						break;
					case "look": // look <object's name> [seconds]: the player's view turned on it and kept there ("Look at" steps)
					{
						float lookFor;
						string thing = Rest(line, 1).Trim();
						if (t.Length > 2 && float.TryParse(t[t.Length - 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out lookFor)) thing = thing.Substring(0, thing.LastIndexOf(' ')).Trim();
						else lookFor = 2f;
						IslandObjectRef seen = ScObjOf(playEntry, thing);
						Check(ref ok, seen != null, "something named '" + thing + "' to look at");
						checks++;
						if (seen == null) break;
						for (float until = Time.time + lookFor; Time.time < until;) { LookAt(RAPI.GetLocalPlayer(), seen.transform.position); yield return null; }
						break;
					}
					case "hour":
						AzureSkyHour(F(t[1]));
						if (guest) { Log("HOSTDO CITime " + t[1]); yield return new WaitForSeconds(6f); AzureSkyHour(F(t[1])); }
						yield return new WaitForSeconds(1f);
						break;
					case "day":
					{
						// day <n> | day +<n>: Raft's day counter set (or moved on), for a plan's later islands
						int want = t[1].StartsWith("+") ? WorldManager.DayCounter + int.Parse(t[1].Substring(1)) : int.Parse(t[1]);
						SetDay(want);
						Check(ref ok, WorldManager.DayCounter == want, "day " + want + " (" + WorldManager.DayCounter + ")");
						StoryChain.Tick();
						yield return new WaitForSeconds(1f);
						break;
					}
					case "seamless":
						// seamless corner|sheets|holes|edge on|off: before the island line - the hills that come then are made so; put back at the play's end
						if (t.Length != 3 || !new[] { "corner", "sheets", "holes", "edge" }.Contains(t[1]) || (t[2] != "on" && t[2] != "off")) { Check(ref ok, false, rl.Where + ": seamless corner|sheets|holes|edge on|off"); break; }
						if (made.Count > 0) { Check(ref ok, false, rl.Where + ": seamless comes before the island line"); break; }
						if (t[1] == "corner") CaveCorner.On = t[2] == "on"; else if (t[1] == "sheets") CaveSheets.On = t[2] == "on"; else if (t[1] == "holes") CaveGround.CloseCells = t[2] == "on"; else CaveMountain.SkirtsLow = t[2] == "on";
						Log("  seamless " + t[1] + ": " + t[2]);
						break;
					case "pixel":
						// pixel <x> <y> [...]: what draws these places of the last picture (CIPixel)
						{
							bool told = false;
							yield return PixelRoutine(t.Skip(1).ToArray(), r => told = r);
							checks++;
							Check(ref ok, told, "pixel " + Rest(line, 1) + " looked at");
						}
						break;
					case "offset":
						// offset <x> <z>: the island's land centre from its recipe's origin (the recipe says so when it saves)
						playOffset = new Vector2(F(t[1]), F(t[2]));
						break;
					case "storespot":
						// storespot [x z] [n] [size]: flat clear ground for a store, nearest to x z (SL7)
						StoreSpots(playEntry, playOffset, t.Length > 2 ? new Vector2(F(t[1]), F(t[2])) : Vector2.zero, t.Length > 3 ? (int)F(t[3]) : 6, t.Length > 4 ? F(t[4]) : 8f);
						break;
					case "where":
					{
						// where <name>: logs where the island's objects of that name are, in the test's island coordinates
						string what = Rest(line, 1).Trim();
						foreach (Transform tr in playEntry.Root.GetComponentsInChildren<Transform>(true).Where(x => x.parent != null && x.name.StartsWith(what, StringComparison.OrdinalIgnoreCase) && x.parent.name.IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0))
						{
							Vector3 d = tr.position - playEntry.Position + new Vector3(playOffset.x, 0f, playOffset.y);
							// (and its solid colliders' extent x/z, in the same coordinates: what a walk meets - 11-07)
							Vector3 sh = new Vector3(playOffset.x, 0f, playOffset.y) - playEntry.Position;
							string solid = string.Join(" ", tr.GetComponentsInChildren<Collider>(false).Where(c => c.enabled && !c.isTrigger).Select(c =>
								"x " + (c.bounds.min.x + sh.x).ToString("F2", CultureInfo.InvariantCulture) + ".." + (c.bounds.max.x + sh.x).ToString("F2", CultureInfo.InvariantCulture)
								+ " z " + (c.bounds.min.z + sh.z).ToString("F2", CultureInfo.InvariantCulture) + ".." + (c.bounds.max.z + sh.z).ToString("F2", CultureInfo.InvariantCulture)).ToArray());
							Log("  where " + tr.name + ": " + d.x.ToString("F1", CultureInfo.InvariantCulture) + " " + d.z.ToString("F1", CultureInfo.InvariantCulture) + " h=" + d.y.ToString("F1", CultureInfo.InvariantCulture) + (solid.Length > 0 ? " solid " + solid : ""));
						}
						break;
					}
					case "surface":
					{
						// surface <x0> <z0> <x1> <z1> [step]: logs the top surface's height (island frame, as stand) on a grid - where
						// a cave hill's dome really lies before a pit or a dig goes near it (w03 11-09: the bone pit was buried)
						// (a last word paint: each height also names the terrain's strongest ground texture there - a pale patch in a
						// picture: seabed paint or only bright sand, 11-18 w15P)
						bool paint = t[t.Length - 1] == "paint";
						int tn = paint ? t.Length - 1 : t.Length;
						float sx0 = F(t[1]), sz0 = F(t[2]), sx1 = F(t[3]), sz1 = F(t[4]), sst = tn > 5 ? F(t[5]) : 4f;
						for (float sz = sz1; sz >= sz0 - 0.01f; sz -= sst)
						{
							var row = new System.Text.StringBuilder("  surface z=" + sz.ToString("F1", CultureInfo.InvariantCulture) + ":");
							for (float sx = sx0; sx <= sx1 + 0.01f; sx += sst)
								row.Append(" " + (PlaySurface(PlayPoint(sx, sz), 400f) - playEntry.Position.y).ToString("F1", CultureInfo.InvariantCulture) + (paint ? "/" + GroundPaintAt(PlayPoint(sx, sz)) : ""));
							Log(row.ToString());
						}
						break;
					}
					case "weather":
						// weather <name>: Raft's weather changed at once (pictures in clear weather); weather alone lists them
						PlayWeather(t.Length > 1 ? Rest(line, 1).Trim() : "");
						yield return new WaitForSeconds(3f);
						break;
					case "log":
						Log("  " + Rest(line, 1));
						break;
					case "run":
						// (run <command> [args]: one of the mod's own dev commands in the middle of a play - 12-26: a play takes its
						// island away at its end, so what a command changes on it can't be pictured by a second play)
						{
							var before = new HashSet<int>(runningIds);
							RunCommand(Rest(line, 1));
							yield return new WaitForSecondsRealtime(0.5f);
							if (t.Length > 1 && PlayRunWaits.Contains(t[1]))
							{
								float ranFrom = Time.realtimeSinceStartup;
								while (runningIds.Any(id => !before.Contains(id)) && Time.realtimeSinceStartup < ranFrom + 400f) { hbProg++; yield return new WaitForSecondsRealtime(0.25f); }
								if (runningIds.Any(id => !before.Contains(id))) { checks++; Check(ref ok, false, rl.Where + ": " + t[1] + " not done after 400 s"); }
							}
						}
						break;
					case "hide":
					case "show":
					{
						// hide <name> / show <name>: the island's renderers on objects of that exact name ("<name>/": and all under
						// them) turned off or on - which piece draws an odd look in a picture (the den wall's blades, 11-07)
						string what = Rest(line, 1).Trim();
						bool under = what.EndsWith("/");
						what = what.TrimEnd('/');
						int count = 0;
						foreach (Renderer r in playEntry.Root.GetComponentsInChildren<Renderer>(true))
						{
							bool hit = false;
							for (Transform tr = r.transform; tr != null && tr != playEntry.Root.transform && !hit; tr = under ? tr.parent : null)
								hit = string.Equals(tr.name, what, StringComparison.OrdinalIgnoreCase);
							if (!hit) continue;
							r.enabled = verb == "show";
							count++;
						}
						Log("  " + verb + " " + what + ": " + count + " renderer(s)");
						break;
					}
					case "fire":
					{
						// (12-27, pictures of a set piece: an object's event without its checks - "fire use bowlever")
						IslandObjectRef fr = ScObjOf(playEntry, Rest(line, 2).Trim());
						Check(ref ok, fr != null, "fire " + t[1] + " on '" + Rest(line, 2).Trim() + "'");
						if (fr != null) Behaviours.Fire(playEntry, fr.Index, t[1], true, true);
						break;
					}
					case "skipstep":
					{
						// (mode skips: Skip current quest step on this step, as a player stuck there would)
						int at = (int)F(t[1]);
						bool did = QuestSkip.Skip(playEntry, 0, at);
						yield return new WaitForSeconds(1.5f);
						int now = QuestTracker.StepOf(playEntry);
						Check(ref ok, did && now > at, "Skip current quest step at step " + at + ": the quest went on (now " + now + ")");
						break;
					}
					case "earlybegin":
						// (mode early: the next step's work done first, quietly)
						earlyOk = ok; quietCheck = true; earlySeen.Clear(); earlyFrom = IslandInfo.Recent.Count; earlyAt = me.transform.position; earlyShift = IslandWorldState.ShiftedBy;
						Log("  early: at step " + QuestTracker.StepOf(playEntry) + ", the next step's work done first");
						break;
					case "earlyend":
					{
						quietCheck = false; ok = earlyOk;
						earlySeen.AddRange(IslandInfo.Recent.Skip(Math.Max(0, Math.Min(earlyFrom, IslandInfo.Recent.Count - 1)))); earlySeen.Add(Behaviours.LastMessage); earlySeen.Add(IslandInfo.LastMessage); earlySeen.Add(QuestTracker.LastMessage);
						yield return new WaitForSeconds(1f);
						PlayerMove.To(me, earlyAt - (IslandWorldState.ShiftedBy - earlyShift)); // (where it was on the island: the world may have shifted during the early work)
						yield return new WaitForSeconds(0.5f);
						int at = (int)F(t[1]), now = QuestTracker.StepOf(playEntry);
						Check(ref ok, now >= at, "the next step's work done early didn't break the quest: at step " + now + (now > at ? " (it went on)" : "") + ", was " + at);
						break;
					}
					case "reload":
					{
						// reload [island] (12-20, quests across a log out): the world saved, left for the main menu and loaded
						// again (a player who stops and comes back later), then the play goes on where it was. With "island":
						// only the island unloaded and loaded again (out of reach and back). Only in a test world.
						if (!Raft_Network.IsHost) { Log("  (reload left out: a player who joined can't load the world again)"); break; }
						if (!IsTestWorld()) { Fail("play " + name + ", " + rl.Where + ": reload only in a test world 'CI ...'"); yield break; }
						// (12-23: a last word quest=<k> names the quest that must stay at its step - the main quest of Hush moved on by
						// itself when the player came back near its porch; every quest of the island is also checked not to lose a step)
						int rq = 0;
						if (t.Length > 1 && t[t.Length - 1].StartsWith("quest=", StringComparison.OrdinalIgnoreCase))
						{ rq = Mathf.Clamp((int)F(t[t.Length - 1].Substring(6)) - 1, 0, 8); t = t.Take(t.Length - 1).ToArray(); }
						int stepBefore = QuestTracker.StepOf(playEntry, rq);
						int[] allBefore = new int[QuestTracker.QuestsOf(playEntry)];
						for (int k = 0; k < allBefore.Length; k++) allBefore[k] = QuestTracker.StepOf(playEntry, k);
						if (t.Length > 1 && t[1].ToLowerInvariant() == "island")
						{
							yield return GwReload(playEntry);
							if (playEntry.Root == null) { Fail("play " + name + ", " + rl.Where + ": the island didn't load again"); yield break; }
						}
						else
						{
							string world = SaveAndLoad.CurrentGameFileName;
							// (12-21: an island's Id is new each time a world is read - found again by its name and place)
							var playKey = KeyOf(playEntry); var nameKey = nameEntry != null ? KeyOf(nameEntry) : (KeyValuePair<string, Vector3>?)null;
							var madeKeys = made.Select(KeyOf).ToList();
							float t0 = Time.realtimeSinceStartup;
							Log("  reload: saving and leaving '" + world + "' at quest step " + stepBefore);
							ComponentManager<Raft_Network>.Value.LeaveGame((DisconnectReason)2, (SceneName)1, true, false);
							yield return WaitForMainMenu();
							if (MenuNewGameBox() == null) { Fail("play " + name + ", " + rl.Where + ": reload - the main menu didn't come"); yield break; }
							yield return LoadWorldRoutine(world);
							me = RAPI.GetLocalPlayer();
							if (me == null || !LoadSceneManager.IsGameSceneLoaded) { Fail("play " + name + ", " + rl.Where + ": reload - '" + world + "' didn't load again"); yield break; }
							for (float w = 0f; w < 60f && !WorldDirector.WorldHandled; w += 0.1f) yield return new WaitForSeconds(0.1f);
							playEntry = FindKey(playKey);
							if (playEntry == null) { Fail("play " + name + ", " + rl.Where + ": reload - the island isn't in the world any more"); yield break; }
							for (float w = 0f; w < 60f && playEntry.Root == null; w += 0.1f) yield return new WaitForSeconds(0.1f);
							if (playEntry.Root == null) { Fail("play " + name + ", " + rl.Where + ": reload - the island didn't load near the player"); yield break; }
							nameEntry = nameKey.HasValue ? FindKey(nameKey.Value) : null;
							made.Clear();
							made.AddRange(madeKeys.Select(FindKey).Where(x => x != null));
							Log("  reload: back in '" + world + "' after " + Took(t0));
						}
						yield return WaitIslandSettled(playEntry, 0.5f, 4f);
						KeepAlive(me);
						int stepAfter = QuestTracker.StepOf(playEntry, rq);
						Check(ref ok, stepAfter == stepBefore, "after the reload the quest" + (rq > 0 ? " " + (rq + 1) : "") + " is still at step " + stepBefore + " (now " + stepAfter + ")");
						for (int k = 0; k < allBefore.Length && k < QuestTracker.QuestsOf(playEntry); k++)
							if (QuestTracker.StepOf(playEntry, k) < allBefore[k]) Check(ref ok, false, "after the reload quest " + (k + 1) + " lost a step (" + allBefore[k] + " -> " + QuestTracker.StepOf(playEntry, k) + ")");
						break;
					}
					case "empty":
						// the player's inventory emptied, as a player makes room (a long play carries a full bag by a vault whose plans
						// would drop to the floor - Sundown's bank, SL6 2026-10-19); only in a CI world, its blueprints noted first
						if (IsTestWorld() && me != null && me.Inventory != null) { NotePlayBlueprints(me); me.Inventory.Clear(); Log("  inventory emptied"); }
						break;
					case "give":
					case "takeall":
						// give <item> [n] / takeall <item>: the player's bag gets an item or loses every one of it (3.6.4: the vines
						// with no machete, the titanium one, the plain one)
						if (verb == "give" && t.Length > 1 && StoryItems.IsStory(t[1]))
						{
							// give story:<id> [n]: a story item from an earlier island (The Final Square asks for nine)
							StoryBook.Give(t[1], t.Length > 2 ? (int)F(t[2]) : 1);
							Log("  give " + t[1] + ": now " + StoryBook.Count(StoryItems.IdOf(t[1])));
						}
						else if (me != null && me.Inventory != null && t.Length > 1)
						{
							if (verb == "give")
							{
								int had = me.Inventory.GetItemCount(t[1]), more = t.Length > 2 ? (int)F(t[2]) : 1;
								me.Inventory.AddItem(t[1], more);
								// (12-24: a bag full of the island's loot took nothing, and the step after it failed: a stack out, as a player does)
								Slot junk = me.Inventory.GetItemCount(t[1]) >= had + more ? null : me.Inventory.allSlots.Where(x => x != null && x.active && x.HasValidItemInstance() && x.itemInstance.UniqueName != t[1] && x.itemInstance.Amount > 1).OrderByDescending(x => x.itemInstance.Amount).FirstOrDefault();
								if (junk != null)
								{
									Log("  the bag is full (" + me.Inventory.allSlots.Count(x => x != null && x.HasValidItemInstance()) + " stacks): " + junk.itemInstance.Amount + " " + junk.itemInstance.UniqueName + " out");
									junk.SetItem(null);
									me.Inventory.AddItem(t[1], had + more - me.Inventory.GetItemCount(t[1]));
								}
							}
							else { int had = me.Inventory.GetItemCount(t[1]); if (had > 0) me.Inventory.RemoveItem(t[1], had); }
							Log("  " + verb + " " + t[1] + ": now " + me.Inventory.GetItemCount(t[1]));
						}
						break;
					case "wear":
					case "unwear":
						// wear <item> / unwear <item>: put on as play does, in an equip slot (a hat - wears|Hat_Pirate)
						if (me != null && t.Length > 1) Check(ref ok, GrWear(me, t[1], verb == "wear"), verb + " " + t[1]);
						break;
					case "picture":
					{
						// (a height "+h": that far above what is below the camera - the sand, a roof, the reef)
						string file = t[1];
						Vector3 from = PlayPoint(F(t[2]), F(t[4]));
						from.y = t[3].StartsWith("+") ? PlaySurface(from) + F(t[3].Substring(1)) : playEntry.Position.y + F(t[3]);
						Vector3 look = PlayPoint(F(t[5]), F(t[7]));
						look.y = t[6].StartsWith("+") ? PlaySurface(look) + F(t[6].Substring(1)) : playEntry.Position.y + F(t[6]);
						// (aim=<animals label>: turned to the living animals of that label - rats move, and a picture at their spawn
						// showed an empty drift; light[=m]: a spot light from the camera along the look, as a player's flashlight -
						// a dug tunnel is dark. Old Mine round 6, 11-06)
						string aimL;
						if (opt.TryGetValue("aim", out aimL))
						{
							aimL = aimL.Replace('_', ' '); // (aim=Cave_crawler: a name with a space)
							List<AI_NetworkBehaviour> an = ScAnimals(playEntry, aimL).Where(a => Vector3.Distance(a.transform.position, from) < 30f).ToList();
							if (an.Count > 0) { Vector3 m = Vector3.zero; foreach (AI_NetworkBehaviour a in an) m += a.transform.position; look = m / an.Count + Vector3.up * 0.25f; }
							Log("  picture " + file + ": " + an.Count + " living '" + aimL + "' within 30 m" + (an.Count > 0 ? ", aimed at their middle" : ", aimed as written"));
						}
						float lightM = opt.ContainsKey("light") ? (opt["light"] == "" ? 25f : F(opt["light"])) : 0f;
						yield return PlayPicture(file, from, look, lightM);
						// (cv48: and nothing in it seen through the island - Overpass Shoal's op_bank stood inside the hill, the
						// room seen through its outside and the sky through the ground, and the play passed)
						if (playEntry != null && playEntry.Root != null)
						{
							var seeLines = new List<string>();
							int seeBad = PictureSeeThrough(playEntry, from, look, seeLines);
							if (seeBad > 0) foreach (string sl in seeLines) Log("  picture " + file + ": " + sl);
							Check(ref ok, seeBad <= PictureSeeThroughAllowed, "picture " + file + ": " + seeBad + " of 64x36 rays see through the island (" + PictureSeeThroughAllowed + " allowed; CIPictureSeeThrough)");
							checks++;
						}
						break;
					}
					case "furnish":
					{
						// (furnish <picture name> <theme> <x> <z> <height> [seed=n] [fill=0.24]: a room furnished there and then, its recipe lines in recipes\furn_<picture name>.txt - DevTestsFurnish.cs)
						if (t.Length < 6) { Check(ref ok, false, rl.Where + ": furnish <picture name> <theme> <x> <z> <height>"); break; }
						int fs = 1; float ff = 0f;
						foreach (string x in t.Skip(6)) { if (x.StartsWith("seed=")) fs = int.Parse(x.Substring(5)); if (x.StartsWith("fill=")) ff = F(x.Substring(5)); }
						bool more = furnishedBefore == t[1]; furnishedBefore = t[1];
						string fr = "";
						yield return Furnish(t[1], t[2], new Vector3(F(t[3]), F(t[5]), F(t[4])), fs, ff, more, x => fr = x);
						Log("furnish " + string.Join(" ", t.Skip(1).ToArray()) + ": " + fr);
						checks++;
						break;
					}
					case "innerpics":
						// (innerpics <picture name> [bare]: every room of the island listed with what stands in it, and pictured - DevTestsInner.cs)
						if (t.Length < 2) { Check(ref ok, false, rl.Where + ": innerpics <picture name> [bare]"); break; }
						yield return InnerPics(t[1], t.Length > 2 && t[2] == "bare", (x, y) => Log("innerpics " + t[1] + ": " + x + " rooms, " + y + " with little in them"));
						checks++;
						break;
					case "roompics":
					{
						// (roompics <picture name>: a picture from inside every room whose floor the ground comes up through -
						// DevTestsObjPics.cs, 12-27; how bad it looks is for the eye: it never fails)
						if (t.Length < 2) { Check(ref ok, false, rl.Where + ": roompics <picture name>"); break; }
						yield return RoomPics(t[1], (x, y) => Log("roompics " + t[1] + ": " + x + " rooms, " + y + " with ground in them"));
						checks++;
						break;
					}
					case "sunk": // (sunk [share=0.35]: what a floor or the ground covers - DevTestsObjPics.cs, 12-30; it never fails)
						Sunk(opt.ContainsKey("share") ? F(opt["share"]) : 0.35f);
						checks++;
						break;
					case "objpics":
					{
						// (objpics <object> <picture name> [scale=min]: a picture of every such object on the island and what it
						// stands on; one that hangs in the air fails - DevTestsObjPics.cs, 12-27)
						if (t.Length < 3) { Check(ref ok, false, rl.Where + ": objpics <object> <picture name> [scale=min]"); break; }
						int opN = 0, opLoose = 0;
						yield return ObjPics(t[1], t[2], opt.ContainsKey("scale") ? F(opt["scale"]) : 0f, (x, y) => { opN = x; opLoose = y; });
						Check(ref ok, opN > 0 && opLoose == 0, "objpics " + t[1] + ": " + opN + " pictured, " + opLoose + " hanging in the air");
						checks++;
						break;
					}
					case "beam":
					{
						// (beam <emitter>: its beam traced now and logged - where it starts, by which mirrors, what it ends on; the
						// emitter's renderers once each, as they put the beam's start at their middle)
						if (t.Length < 2) { Check(ref ok, false, rl.Where + ": beam <emitter>"); break; }
						IslandObjectRef o = ScObjOf(playEntry, t[1]);
						LaserBeam lb = o != null ? o.GetComponent<LaserBeam>() : null;
						Check(ref ok, lb != null, "laser emitter '" + t[1] + "' there");
						if (lb == null) break;
						Physics.SyncTransforms();
						lb.Trace();
						Vector3 e0 = playEntry.Position;
						Log("  beam '" + t[1] + "': at " + (o.transform.position - e0).ToString("F2") + ", forward " + o.transform.forward.ToString("F2") + ", starts " + (lb.Origin - e0).ToString("F2")
							+ "; " + lb.Points.Count + " points " + string.Join(" -> ", lb.Points.Select(p => (p - e0).ToString("F1")).ToArray()) + ", mirrors " + lb.Mirrors.Count
							+ ", ends on " + (lb.Hit != null ? lb.Hit.Name : lb.HitCollider != null ? "'" + lb.HitCollider.name + "' (" + (lb.HitCollider.transform.root != null ? lb.HitCollider.transform.root.name : "-") + ")" : "nothing"));
						// (the island's mirrors: where they stand and face, active, their colliders - a beam that passes one)
						foreach (IslandObjectRef m in playEntry.Root.GetComponentsInChildren<IslandObjectRef>(true).Where(LaserBeam.IsMirror))
							Log("    mirror '" + m.Name + "' at " + (m.transform.position - e0).ToString("F2") + ", forward " + m.transform.forward.ToString("F2") + (m.gameObject.activeInHierarchy ? "" : " (inactive)") + ", colliders: " +
								string.Join(", ", m.GetComponentsInChildren<Collider>(true).Select(c => c.name + (c.enabled ? "" : " off") + (c.isTrigger ? " trigger" : "") + " " + (c.bounds.center - e0).ToString("F1") + " size " + c.bounds.size.ToString("F1")).ToArray()));
						foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true))
							Log("    " + r.GetType().Name + " '" + r.name + "' " + (r.enabled ? "on" : "off") + (r.gameObject.activeInHierarchy ? "" : " (inactive)") + ", middle " + (r.bounds.center - e0).ToString("F2") + ", size " + r.bounds.size.ToString("F2"));
						break;
					}
					case "snap":
					{
						// (snap <file> <object> [from] [dist] [up]: the object's middle seen from compass bearing "from" (0 = from the north), dist m off, up m higher;
						// dist defaults to twice its size, at least 4 m)
						if (t.Length < 3) { Check(ref ok, false, rl.Where + ": snap <file> <object> [from] [dist] [up]"); break; }
						// (the object's name may have spaces - an islander's obj.name, "Harbourmistress Elaine", w03 11-09: the numbers
						// at the end are from/dist/up, the words before them the name)
						{
							int nEnd = t.Length; float tmpF;
							while (nEnd > 3 && t.Length - nEnd < 3 && float.TryParse(t[nEnd - 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out tmpF)) nEnd--;
							if (nEnd > 3) t = new[] { t[0], t[1], string.Join(" ", t, 2, nEnd - 2) }.Concat(t.Skip(nEnd)).ToArray();
						}
						IslandObjectRef o = ScObjOf(playEntry, t[2]);
						if (o == null)
						{
							// (not under the island's root: anywhere in the world, said so)
							o = Resources.FindObjectsOfTypeAll<IslandObjectRef>().FirstOrDefault(x => x.gameObject.scene.IsValid() && string.Equals(x.Name, t[2], StringComparison.OrdinalIgnoreCase));
							if (o != null) Log("  (snap: '" + t[2] + "' is not under the island's root but under '" + (o.transform.root != null ? o.transform.root.name : "-") + "', active " + o.gameObject.activeInHierarchy + ")");
						}
						Check(ref ok, o != null, "object '" + t[2] + "' there");
						if (o == null) break;
						Renderer[] rs = o.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
						Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(o.transform.position, Vector3.one);
						foreach (Renderer r in rs) b.Encapsulate(r.bounds);
						float bearing = t.Length > 3 ? F(t[3]) : 180f;
						float dist = t.Length > 4 ? F(t[4]) : Mathf.Max(4f, 2f * b.size.magnitude);
						float up = t.Length > 5 ? F(t[5]) : dist * 0.4f;
						Vector3 dir = new Vector3(Mathf.Sin(bearing * Mathf.Deg2Rad), 0f, Mathf.Cos(bearing * Mathf.Deg2Rad));
						Log("  snap '" + t[2] + "' at " + (o.transform.position - playEntry.Position).ToString("F1") + ", size " + b.size.ToString("F1"));
						yield return PlayPicture(t[1], b.center + dir * dist + Vector3.up * up, b.center);
						break;
					}
					default:
						Check(ref ok, false, rl.Where + ": unknown step '" + verb + "'");
						break;
				}
				// (fail fast: a quest or story step that didn't come leaves every later step waiting out its time for what
				// follows from it - a plan's next tune/arrive 90 s, an island 40 s. The play ends at that FAIL)
				string kind = t.Length > 1 ? t[1].ToLowerInvariant() : "";
				if (okBefore && !ok && (verb == "tune" || verb == "arrive" || (verb == "expect" && (kind == "step" || kind == "done" || kind == "chain"))))
				{
					Log("  (play ended at this FAIL, " + rl.Where + ": the " + (lines.Count - li - 1) + " steps after it follow from it)");
					break;
				}
			}
			if (owed > 0f) yield return new WaitForSeconds(owed);
			if (reachHook && playEntry != null && playEntry.Root != null) yield return ReachAnalyze(playEntry, playOffset, "after play " + name, n => { });
			if (!keep && made.Count > 0) { ScRemove(made); OnRaftCommand(); }
			if (planMode) { PlanCleanSlate(); WorldDirector.SetPlan(WorldPlan.RandomName, false); StoryChain.OnWorldRead(); IslandWorldState.Save(); planMode = false; OnRaftCommand(); }
			if (ok) Log("PASS: play " + name + " (" + checks + " checks)"); else Fail("play " + name);
		}

		/// <summary>A test world's story from nothing: none of Raft's story notes read, no plan island in the world, the story
		/// chain and the rules' state forgotten (as a new world's).</summary>
		static void PlanCleanSlate()
		{
			Dictionary<int, ChunkPointType> notes = StoryOrder.FrequencyNotes();
			NoteBook.unlockedNoteBookIndexes.RemoveAll(i => notes.ContainsKey(i));
			NoteBook.unlockedChunkPointType.RemoveAll(c => Chain.Contains(c) || (int)c >= StoryChain.ModTypeBase);
			IslandWorldState.RemoveIds(IslandWorldState.Islands.Where(x => !string.IsNullOrEmpty(x.Rule)).Select(x => x.Id).ToList(), true);
			IslandCache.Forget();
			StoryChain.Reset();
			WorldDirector.Done.Clear();
			// (from the start: nothing sailed yet - a test world sailed 40 km in earlier tests brought every side trip at once)
			WorldDirector.Sailed = 0f;
		}

		// (steps whose wait after the action is settle time, owed to the expects after them)
		/// <summary>Whether a pickup on the island gives this item (its own item or its loot table).</summary>
		static bool GatherGives(PickupItem p, string item)
		{
			var items = new SortedSet<string>(StringComparer.Ordinal);
			CollectItems(p.itemInstance, 4, items);
			foreach (MonoBehaviour m in p.GetComponents<MonoBehaviour>()) if (m != null) CollectItems(m, 5, items);
			return items.Any(i => i == item || i.StartsWith(item + "*") || i.StartsWith(item + " "));
		}

		static readonly HashSet<string> PlayDeferVerbs = new HashSet<string> { "zone", "read", "open", "openat", "use", "kill", "catch", "dig", "wait" };
		// (steps that may follow an early group at once: they act on what the expects saw, they don't move or look)
		static readonly HashSet<string> PlayNoSettleVerbs = new HashSet<string> { "zone", "read", "open", "openat", "use", "code", "term", "dig", "reach", "expect", "note" };
		// (expects that read where things are: they wait out a step's whole settle time, also after an early group)
		// (hurt/unhurt measure what the time did: after an early "expect message" group they were checked at once and saw one
		// hit of a 16-20 s wait - Blightmire and Engine Court hurt plays, 11-05)
		static readonly HashSet<string> PlayMotionExpects = new HashSet<string> { "height", "stand", "hurt", "unhurt", "animalsmoved" };
		// (expects that only read the state - no wait of their own, no side effect)
		static readonly HashSet<string> PlayQuietKinds = new HashSet<string> { "step", "title", "done", "story", "survivor", "shown", "hidden", "message", "item", "animals", "animalsinside" };

		// (what the next step's work leaves out when done early: checks, pictures, the story and what only a test does)
		/// <summary>Mode skips: the lines that do a step's work, left out of a skipped step (walks, rides, climbs, gives and waits stay).</summary>
		static readonly HashSet<string> PlaySkipWork = new HashSet<string> { "use", "read", "open", "openat", "zone", "kill", "dig", "code", "term", "tame", "fish", "craft", "catch", "carry", "empty", "expect", "picture", "talk", "pick", "hit", "light", "plant", "cook" };
		static readonly HashSet<string> PlayNotEarly = new HashSet<string> { "expect", "picture", "pixel", "seamless", "snap", "surface", "where", "storespot", "beam", "hide", "show", "log", "reload", "island", "plan", "note", "tune", "arrive", "sail", "empty", "hour", "day", "weather", "wait", "air", "reach", "offset", "craft", "fish" };

		static bool PlayStepMark(RLine r, out int n)
		{
			n = -1;
			string[] t = Tokens(r.Text.Trim());
			if (t.Length != 3 || t[0].ToLowerInvariant() != "expect" || t[1].ToLowerInvariant() != "step") return false;
			n = (int)F(t[2]);
			return true;
		}

		/// <summary>The lines of a play in mode early or reloads (see playMode).</summary>
		static List<RLine> PlayModeLines(List<RLine> lines, string mode, HashSet<RLine> ways = null, HashSet<RLine> works = null, HashSet<RLine> onlies = null)
		{
			if (onlies == null) onlies = new HashSet<RLine>();
			if (mode != "skips" && mode != "skips2") lines = lines.FindAll(l => !onlies.Contains(l));
			var marks = new List<int>();
			int n;
			int last = -1;
			for (int i = 0; i < lines.Count; i++) if (PlayStepMark(lines[i], out n) && n != last) { marks.Add(i); last = n; } // (the first mark of each step)
			var add = new Dictionary<int, List<RLine>>();
			if (mode == "reloads" && marks.Count > 0)
			{
				int a = marks[marks.Count / 3], b = marks[marks.Count / 2], c = marks[Math.Min(marks.Count - 1, marks.Count * 2 / 3)];
				add[a] = new List<RLine> { new RLine { Text = "reload", Where = lines[a].Where + " (reload)" } };
				if (b != a) add[b] = new List<RLine> { new RLine { Text = "reload island", Where = lines[b].Where + " (reload island)" } };
				if (c != a && c != b) add[c] = new List<RLine> { new RLine { Text = "reload", Where = lines[c].Where + " (reload)" } };
			}
			// (skips, 12-23: the F10 / Esc "Skip current quest step" used on every other step - skips the odd ones, skips2 the even
			// ones - its work left out (what moves the player stays), and the play must still end done: a skipped step must leave
			// what the steps after it need)
			if (mode == "skips" || mode == "skips2")
			{
				var drop = new HashSet<int>();
				var inSkip = new HashSet<RLine>();
				for (int k = mode == "skips" ? 1 : 0; k < marks.Count; k += 2)
				{
					PlayStepMark(lines[marks[k]], out n);
					int to = k + 1 < marks.Count ? marks[k + 1] : lines.Count;
					// (12-24: the last step's work ends at the main quest's 'expect done' - what follows is the other quests'
					// (lg_13+skips dropped the read that starts Something for Sunday, so the fruit bowl took nothing)
					if (k + 1 >= marks.Count)
						for (int i = marks[k] + 1; i < to; i++)
						{
							string[] d = Tokens(lines[i].Text.Trim());
							if (d.Length == 2 && d[0].ToLowerInvariant() == "expect" && d[1].ToLowerInvariant() == "done") { to = i; break; }
						}
					for (int i = marks[k] + 1; i < to; i++)
					{
						string[] t = Tokens(lines[i].Text.Trim());
						if (t.Length == 0) continue;
						if (t[0].ToLowerInvariant() == "island") break;
						if (onlies.Contains(lines[i])) { inSkip.Add(lines[i]); continue; }
						if ((PlaySkipWork.Contains(t[0].ToLowerInvariant()) || (works != null && works.Contains(lines[i]))) && (ways == null || !ways.Contains(lines[i]))) drop.Add(i);
					}
					add[marks[k]] = new List<RLine> { new RLine { Text = "skipstep " + n, Where = lines[marks[k]].Where + " (skipped)" } };
				}
				var kept = new List<RLine>();
				var add2 = new Dictionary<int, List<RLine>>();
				for (int i = 0; i < lines.Count; i++)
				{
					if (drop.Contains(i) || (onlies.Contains(lines[i]) && !inSkip.Contains(lines[i]))) continue;
					List<RLine> more; if (add.TryGetValue(i, out more)) add2[kept.Count] = more;
					kept.Add(lines[i]);
				}
				lines = kept; add = add2;
			}
			if (mode == "early")
				for (int k = 0; k + 1 < marks.Count; k++)
				{
					int from = marks[k + 1] + 1, to = k + 2 < marks.Count ? marks[k + 2] : lines.Count;
					var work = new List<RLine>();
					for (int i = from; i < to; i++)
					{
						string[] t = Tokens(lines[i].Text.Trim());
						if (t.Length == 0) continue;
						if (t[0].ToLowerInvariant() == "island") { work.Clear(); break; } // (the next island's: not this one's)
						if (!PlayNotEarly.Contains(t[0].ToLowerInvariant()) && !earlyOnly.Contains(lines[i])) work.Add(new RLine { Text = lines[i].Text, Where = lines[i].Where + " (early)" });
					}
					if (work.Count == 0) continue;
					PlayStepMark(lines[marks[k]], out n);
					work.Insert(0, new RLine { Text = "earlybegin", Where = lines[marks[k]].Where + " (early)" });
					work.Add(new RLine { Text = "earlyend " + n, Where = lines[marks[k]].Where + " (early)" });
					add[marks[k]] = work;
				}
			var all = new List<RLine>();
			for (int i = 0; i < lines.Count; i++) { all.Add(lines[i]); List<RLine> more; if (add.TryGetValue(i, out more)) all.AddRange(more); }
			return all;
		}

		static bool PlayPlainExpect(RLine r)
		{
			string[] t = Tokens(r.Text.Trim());
			return t.Length > 1 && t[0].ToLowerInvariant() == "expect" && PlayQuietKinds.Contains(t[1].ToLowerInvariant());
		}

		/// <summary>The plain expects right after a step (past any 'wait' lines): the ones its settle time is for.</summary>
		static List<RLine> PlayExpectGroup(List<RLine> lines, int from)
		{
			var g = new List<RLine>();
			int i = from;
			while (i < lines.Count && Tokens(lines[i].Text.Trim()).FirstOrDefault() == "wait") i++;
			while (i < lines.Count && PlayPlainExpect(lines[i])) g.Add(lines[i++]);
			return g;
		}

		/// <summary>An expect's result without logging it.</summary>
		static bool PlayQuiet(RLine r)
		{
			bool ok = true;
			quietCheck = true;
			try { string line = r.Text.Trim(); PlayExpect(Tokens(line), line, ref ok); }
			catch { ok = false; }
			finally { quietCheck = false; }
			return ok;
		}

		static KeyValuePair<string, Vector3> KeyOf(IslandWorldState.Entry e) { return new KeyValuePair<string, Vector3>(e.HostName, e.Position); }
		static IslandWorldState.Entry FindKey(KeyValuePair<string, Vector3> k)
		{
			return IslandWorldState.Islands.Where(x => string.Equals(x.HostName, k.Key, StringComparison.OrdinalIgnoreCase))
				.OrderBy(x => (x.Position - k.Value).sqrMagnitude).FirstOrDefault();
		}
		static readonly HashSet<RLine> earlyOnly = new HashSet<RLine>();
		static readonly HashSet<string> earlyUsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // (mode early: the "use x at ..." its early work did)
		static int earlyFrom; static readonly List<string> earlySeen = new List<string>(); // (mode early: the messages of the last early work)
		static void PlayExpect(string[] t, string line, ref bool ok)
		{
			// (a last word quest=<k>: the island's further quest k, 2..9, as the recipe's quest2..quest9; else the main quest)
			int qn = 0;
			if (t.Length > 2 && t[t.Length - 1].StartsWith("quest=", StringComparison.OrdinalIgnoreCase))
			{
				qn = Mathf.Clamp((int)F(t[t.Length - 1].Substring(6)) - 1, 0, 8);
				line = line.Substring(0, line.LastIndexOf(t[t.Length - 1])).TrimEnd();
				t = t.Take(t.Length - 1).ToArray();
			}
			string what = t.Length > 1 ? t[1].ToLowerInvariant() : "";
			IslandQuest q = QuestTracker.QuestOf(playEntry, qn);
			int step = QuestTracker.StepOf(playEntry, qn);
			switch (what)
			{
				case "step":
					Check(ref ok, playMode == "early" || playMode.StartsWith("skips") ? step >= (int)F(t[2]) : step == (int)F(t[2]), "the quest at step " + t[2] + " of " + q.Steps.Count + " (" + step + (step < q.Steps.Count ? ": " + q.Steps[step].Describe() : ": done") + ")");
					break;
				case "title":
					Check(ref ok, q.Title == Rest(line, 2).Trim(), "the quest's title '" + q.Title + "' (expected '" + Rest(line, 2).Trim() + "')");
					break;
				case "done":
					Check(ref ok, q.Exists && step >= q.Steps.Count, "the quest '" + q.Title + "' done (" + step + " of " + q.Steps.Count + ")");
					break;
				case "story":
					Check(ref ok, StoryBook.Count(t[2]) == (int)F(t[3]), "story item " + t[2] + ": " + StoryBook.Count(t[2]) + " (expected " + t[3] + ")");
					break;
				case "noprompt":
				{
					// (a thing that has done its one job shows no hint any more - Behaviours.UsedUp; after skipped steps it may still be to do)
					IslandObjectRef spent = ScObjOf(playEntry, Rest(line, 2).Trim());
					UseInteract hint = spent == null ? null : spent.GetComponentsInChildren<UseInteract>(true).FirstOrDefault(u => u.Ref == spent);
					bool gone = hint != null && Behaviours.UsedUp(playEntry, spent.Index) && !hint.HintForTest();
					if (!gone && playMode.StartsWith("skips")) Log("  (skips: '" + Rest(line, 2).Trim() + "' still to be used)");
					else Check(ref ok, gone, "'" + Rest(line, 2).Trim() + "' has done its job, no hint on it");
					break;
				}
				case "blueprints":
				{
					// expect blueprints: every one of Raft's story-island blueprints (raft_blueprints.txt) learned or picked up in this play - or
					// lying on one of Raft's story islands the world's plan keeps (the test doesn't sail to those)
					NotePlayBlueprints(RAPI.GetLocalPlayer());
					List<string> notYet = StoryBlueprintsNotLearned().Where(b => !playBlueprints.Contains(b.Split(' ')[0])).ToList();
					List<string> kept = WorldDirector.Plan != null ? PlanChecker.Progression(WorldDirector.Plan, false).Kept : new List<string>();
					List<string> onKept = notYet.Where(b => kept.Contains(b)).ToList();
					notYet = notYet.Where(b => !kept.Contains(b)).ToList();
					Check(ref ok, notYet.Count == 0, "all of Raft's story blueprints learned" + (onKept.Count > 0 ? " or on Raft's story islands the plan keeps (" + onKept.Count + ")" : "") + (notYet.Count > 0 ? " - never: " + string.Join(", ", notYet.ToArray()) : ""));
					break;
				}
				case "survivor":
					Check(ref ok, Survivors.Has(t[2]), "survivor '" + t[2] + "' rescued (" + Survivors.All.Count + " on the list)");
					break;
				case "shown":
				case "hidden":
				{
					// (a name may hold spaces: the whole rest of the line first)
					IslandObjectRef r = ScObjOf(playEntry, Rest(line, 2).Trim()) ?? ScObjOf(playEntry, t[2]);
					bool shown = r != null && r.gameObject.activeInHierarchy;
					Check(ref ok, r != null && shown == (what == "shown"), "'" + Rest(line, 2).Trim() + "' " + what + (r == null ? " (not there)" : ""));
					break;
				}
				case "message":
				{
					string want = Rest(line, 2).Trim();
					string[] got = new[] { Behaviours.LastMessage, IslandInfo.LastMessage, QuestTracker.LastMessage }.Concat(IslandInfo.Recent.Skip(Math.Max(0, IslandInfo.Recent.Count - 6))).ToArray();
					// (mode early: when the next step's work did this step's too - the same die used twice - its message came then)
					if (!got.Any(m => (m ?? "").IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0) && earlySeen.Any(m => (m ?? "").IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0))
					{ Log("  (message '" + want + "' came during the early work)"); break; }
					Check(ref ok, got.Any(m => (m ?? "").IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0), "a message with '" + want + "' (last: '" + string.Join("' / '", got.Take(3).Select(m => m ?? "").ToArray()) + "')");
					break;
				}
				case "hurt":
				case "unhurt":
				{
					// expect hurt [min] / expect unhurt: the health hazard zones took from the player since the play's start or the
					// last of these (Hazards.Taken, measured round each hit). 11-05: the acid run passed with 0 taken - its health
					// watch had ended before the play began; a hazard play now checks itself
					float took = Hazards.Taken - playHurtFrom, min = what == "hurt" ? (t.Length > 2 ? F(t[2]) : 1f) : 0f;
					bool hurtOk = what == "hurt" ? took >= min : took <= 0.001f;
					if (!quietCheck) playHurtFrom = Hazards.Taken;
					Check(ref ok, hurtOk, "hazards took " + took.ToString("F2", CultureInfo.InvariantCulture) + " health" + (what == "hurt" ? " (at least " + min.ToString("F1", CultureInfo.InvariantCulture) + ")" : " (none wanted)"));
					break;
				}
				case "item":
				{
					Network_Player p = RAPI.GetLocalPlayer();
					int have = p != null && p.Inventory != null ? p.Inventory.GetItemCount(t[2]) : 0;
					Check(ref ok, have >= (int)F(t[3]), "the player has " + t[2] + " x" + have + " (at least " + t[3] + ")");
					break;
				}
				case "page":
				{
					// expect page <title>: the note read stands in the crew's book (Raft's notebook on a main story island, the journal else)
					string want = Rest(line, 2).Trim();
					Check(ref ok, StoryBook.Pages.Any(x => want.Equals((x.Title ?? "").Trim(), StringComparison.OrdinalIgnoreCase)), "the crew's book has the note '" + want + "' (" + StoryBook.Pages.Count + " pages)");
					break;
				}
				case "animals":
				{
					// (expect animals <label, may have spaces> <count>)
					string label = string.Join(" ", t.Skip(2).Take(t.Length - 3).ToArray());
					int n = ScAnimals(playEntry, label).Count;
					// (harmless sea animals with no quest step stay in Raft's own sea events: when Raft's dolphin event ends it
					// sends them away, any time, and the island keeps them as "taken away" - not a fault. Highmoor Lodge's two
					// dolphins went the moment the island loaded in Silver Screen Seas, 11-07)
					int strayed = playEntry != null && playEntry.Root != null ? playEntry.Root.GetComponentsInChildren<CreatureSpawnPoint>(true)
						.Where(p => p.Kind != null && p.Kind.Label.Equals(label, StringComparison.OrdinalIgnoreCase) && (p.Kind.Type == AI_NetworkBehaviourType.Dolphin || p.Kind.Type == AI_NetworkBehaviourType.Turtle || p.Kind.Type == AI_NetworkBehaviourType.Stingray || p.Kind.Type == AI_NetworkBehaviourType.Whale)).Sum(p => p.Strayed) : 0;
					int want = (int)F(t[t.Length - 1]);
					if (n < want && n + strayed >= want) Log("  " + (want - n) + " " + label + "(s) taken away by Raft's own sea event (harmless, back with the island): counted");
					Check(ref ok, n == want || (n < want && n + strayed >= want), "animals '" + label + "' alive: " + n + (strayed > 0 ? " + " + strayed + " taken away by Raft" : "") + " (expected " + t[t.Length - 1] + ")");
					// (each one's place in recipe coordinates and its gap over the floor under it, kept for animalsmoved)
					List<Vector3> at = new List<Vector3>();
					foreach (AI_NetworkBehaviour a in ScAnimals(playEntry, label))
					{
						Vector3 w = a.transform.position;
						at.Add(w);
						float gap = AnimalFloorGap(a);
						Vector3 r = w - playEntry.Position;
						Log("  " + label + " at " + (r.x + playOffset.x).ToString("0.0") + " " + (r.z + playOffset.y).ToString("0.0") + " y " + w.y.ToString("0.00")
							+ ", over its floor " + (gap < 0 ? "nothing within 3 m" : gap.ToString("0.00") + " m"));
						var foot = a.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>(true);
						// (12-24: one on the run crosses a ramp's lip on the straight line of its path, up to 0.8 m over the dip under it for a
						// moment - Rootweave's rats coming up at the player; standing there 0.24 m)
						float most = foot != null && foot.velocity.magnitude > 0.3f ? 1f : 0.6f;
						var body = a.GetComponentInChildren<MonsterBody>(true); // (the sea's own swim)
						if (foot != null && (body == null || body.Kind == null || !body.Kind.Water)) Check(ref ok, gap >= 0 && gap < most, label + (most > 0.6f ? " runs" : " stands") + " on its floor (gap " + gap.ToString("0.00") + ", under " + most.ToString("0.0") + ")");
					}
					animalsSeen[label] = at;
					Dictionary<AI_NetworkBehaviour, Vector3> st = new Dictionary<AI_NetworkBehaviour, Vector3>();
					foreach (AI_NetworkBehaviour a in ScAnimals(playEntry, label)) if (a != null) st[a] = a.transform.position;
					animalsStart[label] = st;
					animalsFurthest[label] = st.Keys.ToDictionary(a => a, a => 0f);
					int sr;
					animalsSampleRun.TryGetValue(label, out sr);
					animalsSampleRun[label] = ++sr;
					DynamicIslands.instance.StartCoroutine(AnimalsSampler(label, sr));
					break;
				}
				case "animalsinside":
				{
					// (expect animalsinside <label> <n>: n of them have rock or a roof over them within 12 m - in the cave, not
					// on the hill over it: a herd's ring in a narrow tunnel put rats on the slope outside, standing on a floor - 11-05)
					string label = string.Join(" ", t.Skip(2).Take(t.Length - 3).ToArray());
					int inside = 0;
					foreach (AI_NetworkBehaviour a in ScAnimals(playEntry, label))
					{
						bool roof = false;
						foreach (RaycastHit h in Physics.RaycastAll(a.transform.position + Vector3.up * 0.3f, Vector3.up, 12f, ~0, QueryTriggerInteraction.Ignore))
							if (!h.collider.transform.IsChildOf(a.transform) && h.collider.GetComponentInParent<Network_Player>() == null && h.collider.GetComponentInParent<AI_NetworkBehaviour>() == null) { roof = true; break; } // (12-29: Thornwood's boars at the player's feet had the player for a roof)
						if (roof) inside++;
						else Log("  " + label + " with open sky over it at " + (a.transform.position - playEntry.Position + new Vector3(playOffset.x, 0f, playOffset.y)).ToString("F1"));
					}
					Check(ref ok, inside == (int)F(t[t.Length - 1]), "animals '" + label + "' under a roof: " + inside + " (expected " + t[t.Length - 1] + ")");
					break;
				}
				case "animalsmoved":
				{
					// (expect animalsmoved <label> <metres>: the one that went furthest from its own start since the last expect
					// animals of it - the furthest it got, sampled, not only where it is now: fix1107)
					string label = string.Join(" ", t.Skip(2).Take(t.Length - 3).ToArray());
					List<Vector3> was;
					float most = 0f;
					if (animalsSeen.TryGetValue(label, out was))
					{
						AnimalsSample(label);
						Dictionary<AI_NetworkBehaviour, float> far;
						if (animalsFurthest.TryGetValue(label, out far) && far.Count > 0) most = far.Values.Max();
					}
					Check(ref ok, was != null && most >= F(t[t.Length - 1]), "animals '" + label + "' moved " + most.ToString("0.0") + " m (at least " + t[t.Length - 1] + ")");
					break;
				}
				case "height":
				{
					// expect height h: the player is about this high above the sea (carried up by a lift)
					Network_Player me = RAPI.GetLocalPlayer();
					float hh = me != null ? me.transform.position.y - playEntry.Position.y : -99f;
					Check(ref ok, Mathf.Abs(hh - F(t[2])) < 1.2f, "the player " + hh.ToString("F2") + " m above the sea (expected " + t[2] + ")");
					break;
				}
				case "me":
				{
					// expect me x z r [h=]: the player themself is within r of there, their feet about that high above the sea
					// ('stand' only looks at what is there: a seesaw that threw nobody passed, 12-28)
					Vector3 p = PlayPoint(F(t[2]), F(t[3])), feet = ReachFeet(RAPI.GetLocalPlayer());
					var o = Options(t.Skip(5));
					float off = ScFlat(feet, p), high = feet.y - playEntry.Position.y;
					Check(ref ok, off <= F(t[4]) && (!o.ContainsKey("h") || Mathf.Abs(high - F(o["h"])) < 0.8f), "the player is at " + t[2] + "," + t[3] + ": " + off.ToString("F1") + " m from it, feet " + high.ToString("F2") + " m above the sea");
					break;
				}
				case "stand":
				{
					// expect stand x z h=: what a player stands on there is about this high above the sea (a floor, a deck)
					// (below=: looked for under that height above the sea - a room's floor under its roof)
					Vector3 p = PlayPoint(F(t[2]), F(t[3]));
					var o = Options(t.Skip(4));
					float top = PlaySurface(p, o.ContainsKey("below") ? playEntry.Position.y + F(o["below"]) : 400f) - playEntry.Position.y, want = o.ContainsKey("h") ? F(o["h"]) : 0f;
					RaycastHit body;
					if (Physics.Raycast(new Vector3(p.x, o.ContainsKey("below") ? playEntry.Position.y + F(o["below"]) : 400f, p.z), Vector3.down, out body, 700f, ~0, QueryTriggerInteraction.Ignore)
						&& body.collider.GetComponentInParent<Network_Player>() != null)
						Log("  (a player stands there: looked past " + body.collider.name + " at " + (body.point.y - playEntry.Position.y).ToString("F2") + " m)");
					Check(ref ok, Mathf.Abs(top - want) < 0.6f, "standing at " + t[2] + "," + t[3] + ": " + top.ToString("F2") + " m above the sea (expected " + want + ")");
					break;
				}
				default:
					Check(ref ok, false, "unknown expectation '" + what + "'");
					break;
			}
		}

		/// <summary>Whether Raft's player controller is on a ladder (PersonController's own climbing state).</summary>
		static bool Climbing(Network_Player p)
		{
			PersonController pc = p != null ? p.PersonController : null;
			if (pc == null) return false;
			var f = typeof(PersonController).GetField("climbing", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
			return f != null && (bool)f.GetValue(pc);
		}

		static float standY;
		static int standFrame;

		/// <summary>
		/// Called each frame before a test's own level Move: that Move leaves the controller "not grounded", so Raft's gravity
		/// piles up (20 m/s more each second) under a walker who stands on a floor all the time - after 2.5 s it pulled at 50 m/s,
		/// and in a 60 ms frame (two games on one computer) the walker went through two 30 cm floors (12-31, a two-player play).
		/// A real player's walk never gets there: standing, his fall speed starts over. Kept at 6 m/s: enough to follow stairs.
		/// </summary>
		static void StandFall(PersonController pc)
		{
			float y = pc.controller.transform.position.y, v = pc.externalVelocity.y;
			// (grounded by Raft's own Move just now, or not come down as that speed would have taken him)
			bool held = pc.controller.isGrounded || (standFrame == Time.frameCount - 1 && standY - y < -v * Time.deltaTime * 0.5f);
			standY = y;
			standFrame = Time.frameCount;
			if (held && v < -6f) pc.externalVelocity.y = -6f;
		}

		/// <summary>
		/// Walks the player through points with Raft's own CharacterController at walking speed (as BringIn does, without
		/// jumps): stairs and ramps the controller steps up, walls and gaps stop it. Each point must be reached (within
		/// 0.7 m) before it has been stuck for 2 s. An animal standing in the way is waited for, then moved aside (a player
		/// walks round it: Ranger's Rest's goats wander across its terrace); what stops it otherwise is named.
		/// </summary>
		static IEnumerator PlayWalk(Network_Player player, List<Vector3> points, Action<bool, string> result)
		{
			PersonController pc = player.PersonController;
			CharacterController cc = pc.controller;
			pc.SwitchControllerType(ControllerType.Ground);
			// (the points from the island: Raft shifts the whole world by 1000 m when the player wanders far from its
			// middle - a walk aimed at a point fixed in the world then went 1000 m off)
			foreach (Vector3 rel in points.Select(q => q - playEntry.Position).ToList())
			{
				float stuck = 0f, total = 0f;
				int animalWaits = 0, sidesteps = 0, hops = 0;
				Vector3 last = player.transform.position;
				Vector3 floorAt = last;
				float floorY = last.y;
				Vector3 target = playEntry.Position + rel;
				Vector3 shifted = IslandWorldState.ShiftedBy;
				while (ScFlat(player.transform.position, target = playEntry.Position + rel) > 0.7f)
				{
					KeepAlive(player);
					// (a world shift mid-walk: the controller kept its place from before it and the next Move put the player back
					// there, 1000 m off the island - Frost Hollow in The Long Voyage, 11-07; the player goes where the shift put it)
					if (IslandWorldState.ShiftedBy != shifted)
					{
						player.transform.position = last - (IslandWorldState.ShiftedBy - shifted);
						shifted = IslandWorldState.ShiftedBy;
						Physics.SyncTransforms();
						last = player.transform.position;
						Log("  (the world shifted during the walk: the player kept its place on the island)");
						yield return null;
						continue;
					}
					Vector3 d = target - player.transform.position;
					d.y = 0f;
					Vector3 dir = d.normalized;
					Look(player, Quaternion.LookRotation(dir).eulerAngles.y, 0f);
					StandFall(pc);
					// (at a faster pace or few frames: in steps of 0.25 m at most, as a player's own frames; not past the point)
					float stride = playPace > 1f ? Mathf.Min(pc.normalSpeed * Time.deltaTime, d.magnitude) : pc.normalSpeed * Time.deltaTime;
					int strides = playPace > 1f ? Mathf.Max(1, Mathf.CeilToInt(stride / 0.25f)) : 1;
					for (int st = 0; st < strides; st++) cc.Move(dir * (stride / strides) + (st > 0 && cc.isGrounded ? Vector3.down * 0.05f : Vector3.zero));
					Vector3 now = player.transform.position;
					stuck = ScFlat(now, last) < pc.normalSpeed * Time.deltaTime * 0.3f ? stuck + Time.deltaTime : 0f;
					last = now;
					total += Time.deltaTime;
					// (walked off something: say where, or a fail names only the place at the bottom where it got stuck)
					if (cc.isGrounded)
					{
						if (floorY - now.y > 1.5f) Log("  (the walk dropped " + (floorY - now.y).ToString("0.0") + " m: left the floor at " + (floorAt - playEntry.Position).ToString("0.0") + ", landed at " + (now - playEntry.Position).ToString("0.0") + ")");
						floorY = now.y;
						floorAt = now;
					}
					if (stuck > 2f || total > 40f)
					{
						Collider blocker = WhatBlocks(player, dir);
						AI_NetworkBehaviour animal = blocker != null ? blocker.GetComponentInParent<AI_NetworkBehaviour>() : null;
						// (nothing ahead, but an animal close by: a warthog charging from the side knocks the player about -
						// Thornwood's king and his guards round its stone ring, 2026-10-03)
						if (blocker == null) animal = NearestAnimal(now, 3f);
						if (animal != null && animalWaits < 2 && total < 40f)
						{
							animalWaits++;
							if (animalWaits == 2)
							{
								Vector3 aside = animal.transform.position + Vector3.Cross(Vector3.up, dir).normalized * 3f;
								UnityEngine.AI.NavMeshAgent agent = animal.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>();
								if (agent != null && agent.isOnNavMesh) agent.Warp(aside); else animal.transform.position = aside;
								Log("  " + animal.name + " stood in the way: moved aside");
							}
							else Log("  " + animal.name + " stands in the way: waiting for it");
							stuck = 0f;
							yield return new WaitForSeconds(3f);
							continue;
						}
						// (nothing a sphere at knee height finds ahead - a low lip of rock or ground: a player steps round it, one
						// way and then the other)
						if (blocker == null && sidesteps < 2 && total < 40f)
						{
							Vector3 side = Vector3.Cross(Vector3.up, dir).normalized * (sidesteps == 0 ? 1f : -1f);
							sidesteps++;
							Log("  stuck with nothing ahead: a step to the side");
							for (float t = 0f; t < 0.6f; t += Time.deltaTime)
							{
								KeepAlive(player);
								StandFall(pc);
								cc.Move(side * pc.normalSpeed * Time.deltaTime);
								yield return null;
							}
							stuck = 0f;
							last = player.transform.position;
							continue;
						}
						// (still stuck with nothing ahead, hanging a little over a slope and not grounded: a player jumps - the walker
						// hops forward too, twice at most: Starfall Crater's rim path and Crater Lair late in a plan, 2026-10-05)
						if (blocker == null && hops < 2 && total < 40f)
						{
							hops++;
							Log("  stuck with nothing ahead (grounded " + cc.isGrounded + "): a hop forward");
							for (float t = 0f; t < 0.5f; t += Time.deltaTime)
							{
								KeepAlive(player);
								cc.Move((Vector3.up * (t < 0.25f ? 3f : -3f) + dir * pc.normalSpeed) * Time.deltaTime);
								yield return null;
							}
							stuck = 0f;
							last = player.transform.position;
							continue;
						}
						result(false, "stuck at " + (now - playEntry.Position).ToString("F1") + " on the way to " + (target - playEntry.Position).ToString("F1") +
							" (in the way: " + (blocker != null ? BlockerName(blocker) : "nothing found ahead") + ")" +
							// (what the player's own state was - the walks that stall with nothing ahead, 2026-10-05)
							" [speed " + pc.normalSpeed.ToString("F2") + ", controller " + (cc.enabled ? "on" : "OFF") + ", grounded " + cc.isGrounded +
							", parent " + (player.transform.parent != null ? player.transform.parent.name : "-") + "]");
						yield break;
					}
					yield return null;
				}
			}
			result(true, "got there, " + (player.transform.position.y - playEntry.Position.y).ToString("F2") + " m above the sea");
		}

		/// <summary>The world CINewWorld last made in this session (its name).</summary>
		internal static string MadeWorld;

		/// <summary>A world the tests may empty the bag in: one named 'CI ...', or one CINewWorld made in this session (a
		/// world named otherwise to keep its bag across islands still fills up with loot - 11-09 w03: a full bag dropped
		/// Caisson Yard's zipline plans and the quest waited for them). The play's `empty` works there; an `island` line
		/// still empties the bag only in a 'CI ...' world, so a play can carry a tool on from an earlier island.</summary>
		static bool IsTestWorld()
		{
			string w = SaveAndLoad.CurrentGameFileName ?? "";
			return w.StartsWith("CI ") || (MadeWorld != null && w == MadeWorld);
		}

		/// <summary>
		/// The play's `swim`: the player moved straight at each point in turn (up and down too) with Raft's water controller at
		/// swimming speed; within 0.7 m it is reached, 2 s without headway (or 40 s in all) is stuck - what is in the way then.
		/// </summary>
		static IEnumerator PlaySwim(Network_Player player, List<Vector3> points, Action<bool, string> result)
		{
			PersonController pc = player.PersonController;
			CharacterController cc = pc.controller;
			pc.SwitchControllerType(ControllerType.Water);
			float speed = Mathf.Max(2f, pc.swimSpeed);
			foreach (Vector3 rel in points.Select(q => q - playEntry.Position).ToList())
			{
				float stuck = 0f, total = 0f, afloat = 0f;
				int dives = 0;
				Vector3 last = player.transform.position;
				Vector3 target;
				while (((target = playEntry.Position + rel) - player.transform.position).magnitude > 0.7f)
				{
					KeepAlive(player);
					if (pc.controllerType != ControllerType.Water) pc.SwitchControllerType(ControllerType.Water);
					Vector3 d = target - player.transform.position;
					Vector3 dir = d.normalized;
					Vector3 flat = new Vector3(d.x, 0f, d.z);
					if (flat.sqrMagnitude > 0.01f) Look(player, Quaternion.LookRotation(flat).eulerAngles.y, 0f);
					cc.Move(dir * Mathf.Min(speed * Time.deltaTime, d.magnitude));
					Vector3 now = player.transform.position;
					stuck = (now - last).magnitude < speed * Time.deltaTime * 0.3f ? stuck + Time.deltaTime : 0f;
					last = now;
					total += Time.deltaTime;
					// (held at the surface with open water below: a dive, as a player who looks down and swims - Raft floats a swimmer up.
					// The Deep Count as player 2, 12-24)
					// (bobbing up and down there is no headway either: 40 s over the first shell, 12-25)
					afloat = d.y < -0.8f && flat.sqrMagnitude < 1f && now.y - playEntry.Position.y > -1.3f ? afloat + Time.deltaTime : 0f;
					if ((stuck > 1.2f || afloat > 3f) && dives < 3 && d.y < -0.8f && now.y - playEntry.Position.y > -1.3f && !Physics.SphereCast(now + Vector3.up * 0.3f, 0.25f, Vector3.down, out _, 2.2f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore))
					{
						dives++; stuck = 0f; afloat = 0f;
						Log("  held at the surface: a dive");
						cc.Move(Vector3.down * Mathf.Min(1.5f, -d.y));
						last = player.transform.position;
					}
					if (stuck > 2f || total > 40f)
					{
						RaycastHit h;
						Vector3 eye = now + Vector3.up * 0.5f;
						string what = Physics.SphereCast(eye, 0.3f, dir, out h, 1.5f, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<Network_Player>() == null
							? BlockerName(h.collider) : "nothing found ahead; touching " + Touching(player, 0.15f);
						result(false, "stuck at " + (now - playEntry.Position).ToString("F1") + " on the way to " + rel.ToString("F1") + " (in the way: " + what + ", " + pc.controllerType + ")");
						yield break;
					}
					yield return null;
				}
			}
			result(true, "got there, " + (player.transform.position.y - playEntry.Position.y).ToString("F2") + " m above the sea");
		}

		/// <summary>The colliders within this far of the player's own capsule, by name - what holds a swimmer a cast ahead misses.</summary>
		static string Touching(Network_Player player, float within)
		{
			CharacterController cc = player.PersonController.controller;
			Vector3 mid = cc.bounds.center, half = Vector3.up * Mathf.Max(0f, cc.height / 2f - cc.radius);
			List<string> names = Physics.OverlapCapsule(mid - half, mid + half, cc.radius + within, ~0, QueryTriggerInteraction.Ignore)
				.Where(c => c.GetComponentInParent<Network_Player>() == null)
				.Select(c => BlockerName(c) + " [" + c.GetType().Name + ", layer " + LayerMask.LayerToName(c.gameObject.layer) + (Physics.GetIgnoreLayerCollision(cc.gameObject.layer, c.gameObject.layer) ? ", which the player passes" : "") + "]").Distinct().Take(6).ToList();
			return (names.Count == 0 ? "nothing" : string.Join(", ", names.ToArray())) + " (capsule " + cc.radius.ToString("F2") + " x " + cc.height.ToString("F2") + " m)";
		}

		/// <summary>What stops a walking player: the nearest collider within a metre ahead at waist height, not the player's own.</summary>
		/// <summary>
		/// Whether the player, standing where the walk left them, can open a chest: within Raft's use reach of the eye (2.5 m,
		/// Player.UseDistanceDefault) with nothing in between - Vasagatan Remade's safe behind a doorway too low to walk
		/// through is opened from the doorway (the review, 2026-10-03). Null when they can, else why not.
		/// </summary>
		static string ScReach(IslandWorldState.Entry e, string title)
		{
			LootCrate chest = e.Root.GetComponentsInChildren<LootCrate>(true).FirstOrDefault(c =>
			{
				IslandObjectRef r = c.GetComponentInParent<IslandObjectRef>();
				return r != null && ObjectProps.Get(r.Props, ObjectProps.NoteTitle).Equals(title, StringComparison.OrdinalIgnoreCase);
			});
			if (chest == null) return "no chest '" + title + "'";
			Camera cam = Camera.main;
			if (cam == null) return "no camera";
			Transform root = chest.GetComponentInParent<IslandObjectRef>().transform;
			Renderer[] parts = root.GetComponentsInChildren<Renderer>(false);
			Vector3 to = root.position;
			if (parts.Length > 0) { Bounds b = parts[0].bounds; foreach (Renderer p in parts) b.Encapsulate(p.bounds); to = b.center; }
			Vector3 eye = cam.transform.position;
			float dist = Vector3.Distance(eye, to);
			// (the chest's own colliders count whether solid or a trigger - Raft uses chests through either; anything else
			// solid on the way is in the way, other triggers - zones - are not)
			foreach (RaycastHit hit in Physics.RaycastAll(eye, (to - eye).normalized, 2.5f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
			{
				if (hit.collider.transform.IsChildOf(root)) return null;
				if (hit.collider.isTrigger || hit.collider.transform.IsChildOf(cam.transform.root)) continue;
				// (a slain creature's body (Body_Ragdoll) is loose and pushed aside, not part of the island - Sun Atoll's
				// roaches fell in front of the locker now and then, 2026-10-19)
				if (hit.collider.name.IndexOf("Ragdoll", StringComparison.OrdinalIgnoreCase) >= 0) continue;
				return hit.collider.name + " in the way " + hit.distance.ToString("F1") + " m from the eye (the chest " + dist.ToString("F1") + " m)";
			}
			return "nothing of it within 2.5 m toward it (it is " + dist.ToString("F1") + " m from the eye)";
		}

		/// <summary>The nearest living animal within this many metres of a point (or null).</summary>
		static AI_NetworkBehaviour NearestAnimal(Vector3 at, float within)
		{
			return UnityEngine.Object.FindObjectsOfType<AI_NetworkBehaviour>().Where(a => a != null && a.isActiveAndEnabled && Vector3.Distance(a.transform.position, at) <= within)
				.OrderBy(a => Vector3.Distance(a.transform.position, at)).FirstOrDefault();
		}

		static Collider WhatBlocks(Network_Player player, Vector3 dir)
		{
			RaycastHit[] hits = Physics.SphereCastAll(player.transform.position + Vector3.up * 0.6f, 0.35f, dir, 1.2f, ~0, QueryTriggerInteraction.Ignore);
			return hits.Where(h => h.collider != null && !h.collider.transform.IsChildOf(player.transform)).OrderBy(h => h.distance).Select(h => h.collider).FirstOrDefault();
		}

		/// <summary>A collider's object as the island has it (its name, under which object of the island).</summary>
		static string BlockerName(Collider c)
		{
			if (c.GetComponent<Terrain>() != null) return "the ground (a step too high)";
			IslandWorldState.Entry on = nameEntry != null && nameEntry.Root != null ? nameEntry : playEntry; // (a reach's own island: bugfix 11-27)
			Transform t = c.transform, island = on != null && on.Root != null ? on.Root.transform : null;
			while (t.parent != null && island != null && t.parent != island && t.parent.parent != island) t = t.parent;
			return t.name + (t != c.transform ? " (" + c.name + ")" : "") + " at " + (c.bounds.center - (on != null ? on.Position : Vector3.zero)).ToString("F1");
		}

		/// <summary>A picture with Raft's own camera (its water and light, no HUD, no held tool) for the guide:
		/// Mods\DynamicIslands\recipes\play_&lt;file&gt;.jpg 1280x720.</summary>
		/// <summary>
		/// Raft's weather set at once, by the name of one of its weathers, through Raft's weather manager (found by
		/// reflection) - the library's pictures were taken in a passing fog. Without a name (or none matching) it logs the
		/// weathers there are and how the manager sets one.
		/// </summary>
		static void PlayWeather(string name)
		{
			const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
			Type managerType = typeof(Network_Player).Assembly.GetType("WeatherManager");
			UnityEngine.Object manager = managerType != null ? UnityEngine.Object.FindObjectOfType(managerType) : null;
			if (manager == null) { Log("  weather: Raft's weather manager isn't there"); return; }
			Type weatherType = managerType.Assembly.GetType("Weather");
			List<UnityEngine.Object> weathers = weatherType != null ? Resources.FindObjectsOfTypeAll(weatherType).ToList() : new List<UnityEngine.Object>();
			// (Raft: SetWeather(Weather weather, bool instant))
			MethodInfo set = managerType.GetMethods(all).FirstOrDefault(m => m.Name == "SetWeather" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == weatherType);
			UnityEngine.Object pick = name.Length == 0 ? null : weathers.FirstOrDefault(w => w.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
			if (pick == null || set == null)
			{
				Log("  weathers: " + string.Join(", ", weathers.Select(w => w.name).Distinct().ToArray()) + " | set by: " + (set != null ? set.Name + "(" + string.Join(", ", set.GetParameters().Select(p => p.ParameterType.Name).ToArray()) + ")" : "-"));
				foreach (MethodInfo m in managerType.GetMethods(all).Where(m => m.DeclaringType == managerType))
					Log("  manager: " + m.Name + "(" + string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name).ToArray()) + ")");
				return;
			}
			object[] args = { pick, true };
			try { set.Invoke(set.IsStatic ? null : manager, args); Log("  weather: " + pick.name); }
			catch (Exception e) { Log("  weather: " + pick.name + " failed - " + (e.InnerException ?? e).Message); }
		}

		/// <summary>The camera's effects that draw water drops running down the screen (Raft's WaterDropsIME), switched on.</summary>
		internal static List<Behaviour> ScreenDrops(Camera cam)
		{
			return cam.GetComponents<Behaviour>().Where(b => b != null && b.enabled && !(b is Camera) && b.GetType().Name.IndexOf("WaterDrops", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
		}

		/// <summary>What a picture shows, by name: the first solid thing hit through 5 x 3 points of the frame (left to
		/// right, top to bottom) with its distance - to name a piece seen in a shot (11-05: a flat wall and a box in The Abyss's
		/// acid shots). Logs a FRAME line per row.</summary>
		static void LogFrameHits(Camera cam)
		{
			var rows = new List<string>();
			bool backs = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
				Physics.SyncTransforms();
				foreach (float vy in new[] { 0.75f, 0.5f, 0.25f })
				{
					var parts = new List<string>();
					foreach (float vx in new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f })
					{
						RaycastHit h;
						Ray ray = cam.ViewportPointToRay(new Vector3(vx, vy, 0f));
						string what = "-";
						if (Physics.Raycast(ray, out h, 400f, ~0, QueryTriggerInteraction.Ignore))
						{
							Transform tr = h.collider.transform;
							what = (tr.parent != null ? tr.parent.name + "/" : "") + tr.name + " " + h.distance.ToString("F1", CultureInfo.InvariantCulture);
						}
						parts.Add(what);
					}
					rows.Add("FRAME " + (vy > 0.6f ? "top" : vy > 0.4f ? "mid" : "low") + ": " + string.Join(" | ", parts.ToArray()));
				}
			}
			catch (Exception e) { rows.Add("FRAME (" + e.Message + ")"); }
			finally { Physics.queriesHitBackfaces = backs; }
			foreach (string r in rows) Log(r);
		}

		/// <summary>The last play picture's camera, from its island's land centre in the island's turn, and the island's name
		/// (CIRayLook picture: what one odd bit of it is - the play's island is gone by then, so it is brought again).</summary>
		internal static Vector3? LastPictureFrom, LastPictureLook;
		internal static string LastPictureIsland;

		/// <summary>Set: a picture's places are from this one as it is when the picture is taken (someone on the raft, which floats on).</summary>
		static Transform pictureRides;
		static IEnumerator PlayPicture(string file, Vector3 from, Vector3 look, float lightM = 0f)
		{
			if (playEntry != null && playEntry.Root != null)
			{
				Quaternion back = Quaternion.Inverse(playEntry.Root.transform.rotation);
				LastPictureFrom = back * (from - playEntry.Position); LastPictureLook = back * (look - playEntry.Position); LastPictureIsland = playEntry.Name;
			}
			lastPictureLight = lightM;
			Camera cam = Camera.main;
			if (cam == null) yield break;
			// (CIGfx low: the user's quality for the picture, two frames for the water to follow)
			bool gfx = GfxShotBegin();
			if (gfx) { yield return null; yield return null; }
			yield return new WaitForEndOfFrame();
			int mask = cam.cullingMask;
			foreach (Renderer r in cam.GetComponentsInChildren<Renderer>(true)) if (r.gameObject.layer != 0) cam.cullingMask &= ~(1 << r.gameObject.layer);
			Vector3 lp = cam.transform.localPosition; Quaternion lr = cam.transform.localRotation;
			// (the drops on the screen after the player came out of the water bent every picture of the play that followed a
			// dive - Shelter Atoll's storeroom and Dr. Shogo wavy, the review 11-05: off for the picture; the underwater look stays)
			List<Behaviour> drops = ScreenDrops(cam);
			foreach (Behaviour b in drops) b.enabled = false;
			byte[] pic;
			GameObject lamp = null;
			try
			{
				if (pictureRides != null) { from += pictureRides.position; look += pictureRides.position; }
				cam.transform.position = from;
				cam.transform.LookAt(look);
				if (lightM > 0f)
				{
					lamp = new GameObject("CIPictureLight");
					lamp.transform.position = from;
					lamp.transform.rotation = cam.transform.rotation;
					Light li = lamp.AddComponent<Light>();
					li.type = LightType.Spot; li.range = lightM; li.spotAngle = 70f; li.intensity = 1.6f; li.shadows = LightShadows.None;
				}
				pic = RenderCam(cam, 1280, 720).EncodeToJPG(88);
				LogFrameHits(cam);
				if (DigTunnel.BakeLog) LogBakes(file);
				if (pictureCost) LogPictureCost(cam, file);
			}
			finally
			{
				if (lamp != null) UnityEngine.Object.Destroy(lamp);
				cam.transform.localPosition = lp; cam.transform.localRotation = lr;
				cam.cullingMask = mask;
				foreach (Behaviour b in drops) b.enabled = true;
				GfxShotEnd(gfx);
			}
			if (drops.Count > 0) Log("  (the screen's water drops off for the picture: " + string.Join(", ", drops.Select(b => b.GetType().Name).ToArray()) + ")");
			string path = Path.Combine(RecipeFolder, "play_" + file + ".jpg");
			File.WriteAllBytes(path, pic);
			Network_Player me = RAPI.GetLocalPlayer();
			PersonController pc = me != null ? me.PersonController : null;
			Log("PICTURE " + Path.GetFullPath(path) + (pc != null ? " (the player " + pc.controllerType + " at " + (me.transform.position - (playEntry != null ? playEntry.Position : Vector3.zero)).ToString("F1") + ")" : ""));
		}
	}
}
