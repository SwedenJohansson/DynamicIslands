using DynamicIslands.Editor;
using HMLLibrary;
using RaftModLoader;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>Dev tests of the player-feedback items (ROADMAP 3f, PF-D1 to PF-D5) that have no file of their own.</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIWorldHint", docs: "Dev (ROADMAP PF-D5): the Esc > Custom Islands tip - due in a world while it was shown fewer than 3 times, counted when shown, never again once the window was opened; the New Game box's line names it. The PC's own state is put back")]
		public static void WorldHintCommand() { StartTest(WorldHintRoutine()); }

		static IEnumerator WorldHintRoutine()
		{
			bool ok = true;
			string kept = WorldWindowHint.Kept;
			try
			{
				WorldWindowHint.Restore(null);
				WorldWindowHint.OnWorldLoaded();
				Check(ref ok, WorldWindowHint.State == 0 && WorldWindowHint.Pending, "a PC that never saw it: the tip is due (state " + WorldWindowHint.State + ")");
				WorldWindowHint.Show();
				Check(ref ok, WorldWindowHint.State == 1, "shown once: counted (" + WorldWindowHint.State + ")");
				WorldWindowHint.Show(); WorldWindowHint.Show(); WorldWindowHint.Show();
				Check(ref ok, WorldWindowHint.State == WorldWindowHint.Times, "shown at most " + WorldWindowHint.Times + " times (" + WorldWindowHint.State + ")");
				WorldWindowHint.OnWorldLoaded();
				Check(ref ok, !WorldWindowHint.Pending, "after " + WorldWindowHint.Times + " worlds it is not due any more");
				WorldWindowHint.Restore(null);
				WorldWindowHint.Opened();
				WorldWindowHint.OnWorldLoaded();
				Check(ref ok, WorldWindowHint.State == -1 && !WorldWindowHint.Pending, "the window opened once: never again (state " + WorldWindowHint.State + ")");
				Check(ref ok, NewWorldOptions.WorldWindowLine.Contains("Esc > Custom Islands") && WorldWindowHint.Text.Contains("Esc > Custom Islands"), "the New Game box line and the tip name Esc > Custom Islands");
			}
			finally { WorldWindowHint.Restore(kept); }
			if (ok) Log("PASS: Esc > Custom Islands tip (PF-D5)"); else Fail("Esc > Custom Islands tip (PF-D5)");
			yield break;
		}

		[ConsoleCommand(name: "CIFlyHint", docs: "Dev, in game (host): the flying-island tip - spawns the sample island flying at 30 m (the highest), puts the player in the sea under it: the tip shows once, not again while there nor after the world's state is read again; not away from it or high above the sea. CIFlyHint [keep|after] (keep: leave the island and the tip's file for a save and load, then CIFlyHint after checks it stays silent and cleans up)")]
		public static void FlyHintCommand(string[] args)
		{
			string mode = args != null && args.Length > 0 ? args[0] : "";
			StartTest(FlyHintRoutine(mode == "keep", mode == "after"));
		}

		static string FlyHintBackup { get { return System.IO.Path.Combine(DynamicIslands.assetpath, "flyhint_cikept.txt"); } }

		/// <summary>A point in the sea under the flying island's underside, or null.</summary>
		static Vector3? UnderFlying(GameObject root)
		{
			MeshFilter underside = root != null ? root.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m => m.name == "Underside") : null;
			if (underside == null) return null;
			Bounds b = underside.GetComponent<Renderer>().bounds;
			for (float r = 0f; r < Mathf.Max(b.extents.x, b.extents.z); r += 6f)
				for (int a = 0; a < (r == 0f ? 1 : 12); a++)
				{
					Vector3 p = new Vector3(b.center.x + r * Mathf.Cos(a * Mathf.PI / 6f), 0.5f, b.center.z + r * Mathf.Sin(a * Mathf.PI / 6f));
					if (FlyingIslandHint.Under(p)) return p;
				}
			return null;
		}

		static IEnumerator FlyHintRoutine(bool keep, bool after)
		{
			Vector3? raftPos = CustomIslandSpawner.RaftPosition;
			Network_Player player = RAPI.GetLocalPlayer();
			if (!raftPos.HasValue || player == null) { Fail("not in a world"); yield break; }
			bool ok = true;
			string what = after ? "flying-island tip after a save and load" : "flying-island tip";

			if (after)
			{
				// A save and a load later: the tip stays silent under the same island
				IslandWorldState.Entry kept = IslandWorldState.Islands.LastOrDefault(e => e.Root != null && UnderFlying(e.Root).HasValue);
				if (kept == null) { Fail(what + ": no flying island in this world (run CIFlyHint keep, CISave, then load the world)"); yield break; }
				Check(ref ok, FlyingIslandHint.Shown, "the tip's file says it was shown");
				int count = FlyingIslandHint.ShownCount;
				yield return EnsureAlive();
				PlayerMove.To(player, UnderFlying(kept.Root).Value + Vector3.up * 0.5f);
				yield return new WaitForSeconds(4f);
				Check(ref ok, FlyingIslandHint.Under(player.transform.position), "the player is in the sea under the island at " + player.transform.position);
				Check(ref ok, FlyingIslandHint.ShownCount == count, "not shown again (" + (FlyingIslandHint.ShownCount - count) + " times)");
				PlayerMove.To(player, CustomIslandSpawner.RaftPosition.Value + Vector3.up * 3f);
				IslandWorldState.RemoveIds(new[] { kept.Id }, true);
				RemoveSampleIsland();
				string back = System.IO.File.Exists(FlyHintBackup) ? System.IO.File.ReadAllText(FlyHintBackup) : "<none>";
				FlyingIslandHint.Restore(back == "<none>" ? null : back);
				try { System.IO.File.Delete(FlyHintBackup); } catch { }
				if (ok) Log("PASS: " + what); else Fail(what);
				yield break;
			}

			string before = FlyingIslandHint.Kept;
			if (keep) SafeFile.WriteAllText(FlyHintBackup, before ?? "<none>");
			IslandWorldState.Entry fly = null;
			try
			{
				FlyingIslandHint.Restore(null);
				Check(ref ok, !FlyingIslandHint.Shown, "a PC that never had it: still to show");
				string name = SaveSampleIsland();
				Vector3 pos = raftPos.Value + Vector3.forward * 250f; pos.y = IslandSpawner.MaxElevation; // (12-09: 30 m, was 60)
				int n = IslandWorldState.Islands.Count;
				yield return DynamicIslands.instance.SpawnIslandFile(name, pos, true);
				fly = IslandWorldState.Islands.Skip(n).FirstOrDefault();
				if (fly == null || fly.Root == null) { Fail(what + ": the flying island did not spawn"); yield break; }
				yield return new WaitForSeconds(0.5f);
				Vector3? under = UnderFlying(fly.Root);
				if (!under.HasValue) { Fail(what + ": no point under the island's underside"); yield break; }
				Check(ref ok, !FlyingIslandHint.Under(new Vector3(raftPos.Value.x, 1f, raftPos.Value.z)), "on the raft, 250 m away: not under it");
				Check(ref ok, !FlyingIslandHint.Under(under.Value + Vector3.up * 20f), "20 m up (on a tower under it): not near the sea, no tip");

				int count = FlyingIslandHint.ShownCount;
				yield return new WaitForSeconds(2f);
				Check(ref ok, FlyingIslandHint.ShownCount == count, "not shown while the player is away from it");
				yield return EnsureAlive();
				PlayerMove.To(player, under.Value + Vector3.up * 0.5f);
				for (float t = 0f; t < 5f && FlyingIslandHint.ShownCount == count; t += 0.25f) yield return new WaitForSeconds(0.25f);
				Check(ref ok, FlyingIslandHint.ShownCount == count + 1 && FlyingIslandHint.Shown, "in the sea under it (" + player.transform.position + "): shown (" + (FlyingIslandHint.ShownCount - count) + " times)");
				Check(ref ok, (FlyingIslandHint.Kept ?? "").Contains("shown"), "kept in " + FlyingIslandHint.FileName);
				yield return new WaitForSeconds(3f);
				Check(ref ok, FlyingIslandHint.ShownCount == count + 1, "staying under it: not again");
				FlyingIslandHint.OnWorldLoaded(); // (as a world loading: the file is read again)
				yield return new WaitForSeconds(3f);
				Check(ref ok, FlyingIslandHint.ShownCount == count + 1 && FlyingIslandHint.Shown, "the file read again (as a world load): not again");
				PlayerMove.To(player, CustomIslandSpawner.RaftPosition.Value + Vector3.up * 3f);
			}
			finally
			{
				if (!keep)
				{
					if (fly != null) IslandWorldState.RemoveIds(new[] { fly.Id }, true);
					RemoveSampleIsland();
					FlyingIslandHint.Restore(before);
				}
			}
			if (keep) IslandWorldState.Save();
			if (ok) Log("PASS: " + what + (keep ? " (island and tip kept: CISave, load the world, CIFlyHint after)" : "")); else Fail(what);
		}

		[ConsoleCommand(name: "CIGenFuller", docs: "Dev, editor or menu (ROADMAP PF-D1): the world option Fuller random islands - off, islands made while sailing roll as before; on, over 400 rolls about 70 % get one hostile animal and 50 % one friendly, each alone and never coming back; the same seed rolls the same settings; a generated island has more on land and under water than the old roll of the same island")]
		public static void GenFullerCommand() { StartTest(GenFullerRoutine()); }

		static IEnumerator GenFullerRoutine()
		{
			bool ok = true;
			yield return PlaceableCatalog.EnsureBuilt();
			int[] styles = { TerrainPainter.Tropical, TerrainPainter.Snowy, TerrainPainter.Desert, TerrainPainter.Forest, TerrainPainter.Volcanic };
			// The world option: off (the default) the islands roll as they always did; on, fuller
			Check(ref ok, WorldOptions.Offered.Contains(WorldOptions.FullerIslands), "'" + WorldOptions.Label(WorldOptions.FullerIslands) + "' is a world option (the New Game box and Esc > Custom Islands; a world has none until ticked)");
			var was = new HashSet<string>(WorldOptions.Current);
			bool offSame = true, onFuller = true;
			try
			{
				WorldOptions.Current.Remove(WorldOptions.FullerIslands);
				for (int i = 0; i < 50; i++)
				{
					IslandGenSettings off = CustomIslandSpawner.RollGenerated(new System.Random(3000 + i), styles), plain = IslandGenerator.RandomSettings(new System.Random(3000 + i), styles);
					if (off.ToText() != plain.ToText() || off.LoneAnimals) offSame = false;
				}
				WorldOptions.Current.Add(WorldOptions.FullerIslands);
				for (int i = 0; i < 50; i++)
				{
					IslandGenSettings on = CustomIslandSpawner.RollGenerated(new System.Random(3000 + i), styles), plain = IslandGenerator.RandomSettings(new System.Random(3000 + i), styles);
					if (!on.LoneAnimals || on.ToText() == plain.ToText()) onFuller = false;
				}
			}
			finally { WorldOptions.Current.Clear(); WorldOptions.Current.UnionWith(was); }
			Check(ref ok, offSame, "option off: islands generated while sailing roll exactly as before (50 seeds)");
			Check(ref ok, onFuller, "option on: they roll fuller, animals alone (50 seeds)");

			int hostile = 0, friendly = 0, n = 400;
			bool lone = true, same = true;
			for (int i = 0; i < n; i++)
			{
				IslandGenSettings a = IslandGenerator.RandomSettings(new System.Random(1000 + i), styles, true), b = IslandGenerator.RandomSettings(new System.Random(1000 + i), styles, true);
				if (a.ToText() != b.ToText()) same = false;
				if (a.Hostiles > 1 || a.Friendly > 1 || !a.LoneAnimals) lone = false;
				hostile += a.Hostiles; friendly += a.Friendly;
			}
			Check(ref ok, Mathf.Abs(hostile / (float)n - 0.7f) < 0.08f && Mathf.Abs(friendly / (float)n - 0.5f) < 0.08f && lone, "over " + n + " rolls: " + hostile + " with a hostile animal (70 %), " + friendly + " with a friendly one (50 %), never more than one each: " + lone);
			Check(ref ok, same, "the same seed rolls the same settings (a world seed gives the same island on every PC and after a reload)");

			// One island with both animals, generated as while sailing, against the old roll of the same island
			IslandGenSettings s = null;
			for (int i = 0; i < 200 && s == null; i++)
			{
				IslandGenSettings t = IslandGenerator.RandomSettings(new System.Random(5000 + i), new[] { TerrainPainter.Tropical }, true);
				if (t.Hostiles == 1 && t.Friendly == 1 && t.Radius > 60f) s = t;
			}
			if (s == null) { Fail("no roll with both animals"); yield break; }
			IslandFile f = IslandGenerator.CreateFile(s, "ci-fuller");
			IslandGenSettings old = s.Copy();
			old.Trees = old.Bushes = old.Rocks = old.Harvest = old.BeachThings = -1f;
			old.Water = old.SeaRocks = old.SeaFinds = old.Sunken = -1f;
			old.Features = 0; old.Buildings = false; old.Hostiles = old.Friendly = 0; old.LoneAnimals = false; old.Gather = old.Shallows = 0f;
			IslandFile g = IslandGenerator.CreateFile(old, "ci-fuller-old");
			System.Func<IslandFile, bool, int> count = (file, land) => file.Objects.Count(o => !o.Name.StartsWith("Creature_") && (land ? o.Position.y > file.WaterLevel + 0.5f : o.Position.y < file.WaterLevel - 1f));
			int landNew = count(f, true), landOld = count(g, true), seaNew = count(f, false), seaOld = count(g, false);
			Check(ref ok, landNew > landOld && seaNew > seaOld, "seed " + s.Seed + " (" + s.Radius.ToString("F0") + " m): on land " + landOld + " -> " + landNew + ", under water " + seaOld + " -> " + seaNew + " objects");
			var animals = f.Objects.Where(o => o.Name.StartsWith("Creature_") && o.Position.y > f.WaterLevel).ToList();
			string Describe = string.Join(", ", animals.Select(o => o.Name + " x" + ObjectProps.Get(o.Props, ObjectProps.CreatureCount, "?") + " respawn " + ObjectProps.Get(o.Props, ObjectProps.CreatureRespawn, "yes")).ToArray());
			bool oneEach = animals.Count == 2 && animals.All(o => ObjectProps.Get(o.Props, ObjectProps.CreatureCount, "") == "1" && !ObjectProps.Respawns(o.Props))
				&& animals.Count(o => ContentCatalog.CreatureOf(o.Name) != null && ContentCatalog.CreatureOf(o.Name).Category == ContentCatalog.HostileCategory) == 1;
			Check(ref ok, oneEach, "its land animals: one hostile and one friendly, each alone and never back: " + Describe);
			if (ok) Log("PASS: fuller islands while sailing (PF-D1)"); else Fail("fuller islands while sailing (PF-D1)");
		}
	}
}
