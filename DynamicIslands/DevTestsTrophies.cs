using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>Tests of the twenty raft trophies and the ten cave decorations (Trophies): registered, placed by Raft, seen by day and by night, still there after a load.</summary>
	public static partial class DevTests
	{
		static string TrophyFile { get { return Path.Combine(DynamicIslands.assetpath, "trophies_kept.txt"); } }
		static readonly List<string> trophyWrong = new List<string>();
		static void TrophyCheck(bool good, string what) { if (!good) trophyWrong.Add(what); Log((good ? "  ok: " : "  WRONG: ") + what); }

		[ConsoleCommand(name: "CITrophies", docs: "Dev, world 'CI ...' (host): places all 20 raft trophies and the 10 cave decorations in three rows beside the raft (foundations added), checks item, picture, model, box, lights, music box; pictures shot_trophies_day1-12 and _night1-12.png (9-12: the decorations). They stay: CISave, CILoadWorld, then CITrophiesLoaded. 'CITrophies nopics': no pictures; 'CITrophies clear': takes them down")]
		public static void TrophiesTestCommand(string[] args) { StartTest(TrophiesRoutine(args ?? new string[0])); }

		[ConsoleCommand(name: "CITrophiesLoaded", docs: "Dev, after CITrophies, CISave and CILoadWorld: all 30 trophies and decorations stand where they stood, with their models")]
		public static void TrophiesLoadedCommand() { StartTest(TrophiesLoadedRoutine()); }

		static List<Block> TrophyBlocks() { return BlockCreator.GetPlacedBlocks().Where(b => b != null && b.buildableItem != null && Trophies.All.Any(u => u.Item != null && u.Item == b.buildableItem)).ToList(); }

		/// <summary>The PASS or FAIL line, and always the last one, which the runner waits for.</summary>
		static void TrophiesDone(string what)
		{
			if (trophyWrong.Count == 0) Log("PASS: trophies " + what); else Fail("trophies " + what + ": " + string.Join("; ", trophyWrong.ToArray()));
			Debug.Log("[trophies] DONE");
		}

		static IEnumerator TrophiesRoutine(string[] args)
		{
			trophyWrong.Clear(); Network_Player me = RAPI.GetLocalPlayer(); Raft raft = UnityEngine.Object.FindObjectOfType<Raft>();
			if (!CvInTestWorld("trophies") || !Raft_Network.IsHost || raft == null) { TrophyCheck(false, "host, in a test world"); TrophiesDone("placed"); yield break; }
			yield return EnsureAlive();
			foreach (Block old in TrophyBlocks()) BlockCreator.RemoveBlockNetwork(old, null, true); yield return null;
			if (args.Contains("clear")) { TrophyCheck(TrophyBlocks().Count == 0, "taken down"); TrophiesDone("cleared"); yield break; }

			List<Upgrade> all = Trophies.All.ToList(); List<Item_Base> items = ItemManager.GetAllItems();
			TrophyCheck(all.Count == 30 && TrophySpecs.All.Length == 30 && all.Take(TrophySpecs.Trophies).All(u => u.Name.StartsWith("DI_Trophy", StringComparison.Ordinal)) && all.Skip(TrophySpecs.Trophies).All(u => u.Name.StartsWith("DI_Decor", StringComparison.Ordinal)), all.Count + " trophies and decorations");
			for (int i = 0; i < all.Count; i++)
			{
				Upgrade u = all[i]; Item_Base it = u.Item; TrophyCheck(it != null && u.Index == (i < 20 ? 29500 + i : 29570 + i) && ItemManager.GetItemByIndex(u.Index) == it && ItemManager.GetItemByName(u.Name) == it, u.Name + " registered at " + u.Index); if (it == null) continue;
				List<string> same = items.Where(x => x != null && x != it && x.UniqueIndex == u.Index).Select(x => x.UniqueName).ToList(); TrophyCheck(same.Count == 0, u.Name + ": the only item " + u.Index + (same.Count > 0 ? " - also " + string.Join(", ", same.ToArray()) : ""));
				Sprite s = it.settings_Inventory.Sprite; TrophyCheck(s != null && s.texture != null && s.texture.width == 256 && s != u.Base.settings_Inventory.Sprite && ContentCatalog.ItemSprite(u.Name) != null && ContentCatalog.ItemExists(u.Name), u.Name + ": its own picture, '" + it.settings_Inventory.DisplayName + "', in the item picker");
				TrophyCheck(u.Cosmetic && !ExtraUpgrades.All.Contains(u) && !UpgradeTable.Teaches.Contains(u) && !ExtraUpgrades.Craftable(u) && !it.settings_recipe.Learned, u.Name + ": never crafted or taught");
			}
			List<string> preset = ContentCatalog.LootPresets.Where(p => p.Key == "Trophies").SelectMany(p => p.Value).ToList(); TrophyCheck(preset.Count == 6 && preset.All(x => ContentCatalog.ItemExists(x.Split('*')[0])), "chest preset Trophies: " + string.Join(" ", preset.ToArray()));
			preset = ContentCatalog.LootPresets.Where(p => p.Key == "Decorations").SelectMany(p => p.Value).ToList(); TrophyCheck(preset.Count == 10 && preset.All(x => x.StartsWith("DI_Decor", StringComparison.Ordinal) && ContentCatalog.ItemExists(x.Split('*')[0])), "chest preset Decorations: " + string.Join(" ", preset.ToArray()));
			if (all.Any(u => u.Item == null)) { TrophiesDone("placed"); yield break; }

			// a deck beside the raft: 8 cells wide, 9 deep
			List<Block> floors = StormSeas.Foundations(); if (floors.Count == 0) { TrophyCheck(false, "the raft has no foundation"); TrophiesDone("placed"); yield break; }
			// (the first run's deck is still there in a second one: started again from the same edge)
			Vector3 o = floors[0].transform.localPosition; var taken = new HashSet<Vector2Int>(floors.Select(b => StormSeas.CellOf(b.transform.localPosition, o))); Vector2Int from = TrophyDeck(taken); Item_Base floor = ItemManager.GetItemByName("Block_Foundation"); int added = 0; float floats = HeadStart.Floats;
			for (int z = 0; z < TrophyDeckDeep; z++) for (int x = 0; x < 8; x++)
			{
				var cell = new Vector2Int(from.x + x, from.y + z); if (taken.Contains(cell)) continue;
				try { if (me.BlockCreator.CreateBlockCheat(floor, o + new Vector3(cell.x * HeadStart.Cell, 0f, cell.y * HeadStart.Cell), Vector3.zero, DPS.Default, -1) != null) added++; } catch (Exception e) { Log("  (a foundation: " + e.Message + ")"); }
			}
			HeadStart.FloatAs(floats); Log("  " + added + " foundations added"); yield return new WaitForSeconds(0.5f);
			float top = HeadStart.FoundationTop(floors[0], raft); Vector3 corner = o + new Vector3(from.x * HeadStart.Cell, 0f, from.y * HeadStart.Cell);
			// three rows of ten, a metre apart: the first one looks at the raft, the others out to sea
			var placed = new List<Block>();
			for (int i = 0; i < all.Count; i++)
			{
				var at = new Vector3(corner.x + 0.6f + i % 10, top, corner.z + new[] { 1f, 3f, 7f }[i / 10] * HeadStart.Cell); Block b = null;
				try { b = me.BlockCreator.CreateBlockCheat(all[i].Item, at, new Vector3(0f, i < 10 ? 180f : 0f, 0f), DPS.Default, 0); } catch (Exception e) { Log("  (" + all[i].Name + ": " + e.Message + ")"); }
				placed.Add(b); TrophyCheck(b != null, all[i].Name + " placed");
			}
			// (one after the other, each unpacked beside the game: waited for as long as another one comes within a minute)
			float t0 = Time.realtimeSinceStartup, last = t0; for (int there = -1, now; (now = placed.Count(b => b != null && TrophyThere(b))) < placed.Count(b => b != null) && Time.realtimeSinceStartup - last < 60f;) { if (now != there) { there = now; last = Time.realtimeSinceStartup; } yield return null; }
			Log("  their models came in " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s");
			for (int i = 0; i < all.Count; i++) if (placed[i] != null) TrophyLook(all[i], placed[i]);
			File.WriteAllLines(TrophyFile, placed.Select((b, i) => b == null ? all[i].Name : all[i].Name + "|" + string.Join("|", new[] { b.transform.localPosition.x, b.transform.localPosition.y, b.transform.localPosition.z, b.transform.localEulerAngles.y }.Select(v => v.ToString("0.000", CultureInfo.InvariantCulture)).ToArray())).ToArray());

			// what moves, moves
			var before = placed.Select(TrophyJoints).ToList(); yield return new WaitForSeconds(0.7f);
			for (int i = 0; i < all.Count; i++) if (placed[i] != null) { bool should = all[i].Trophy.Moving.Length > 0; List<Matrix4x4> now = TrophyJoints(placed[i]); TrophyCheck(before[i].SequenceEqual(now) != should, all[i].Name + (should ? " moves" : " stands still")); }
			MusicBox box = placed.Where(b => b != null).Select(b => b.GetComponent<MusicBox>()).FirstOrDefault(m => m != null); TrophyCheck(box != null && box.transform.Find(CustomNote.HolderName) != null, "the music box can be used");
			if (box != null) { box.Play(); yield return new WaitForSeconds(1.5f); TrophyCheck(box.Playing, "the music box plays"); }

			bool pics = !args.Contains("nopics");
			try
			{
				foreach (bool night in new[] { false, true })
				{
					SetHour(night ? 23f : 12f); yield return new WaitForSeconds(night ? 5f : 4f); if (NightDanger.IsNight != night) Log("  (the sky says " + (NightDanger.IsNight ? "night" : "day") + ")");
					List<string> odd = placed.Where((b, i) => b != null && TrophyLit(b) != (night && all[i].Trophy.LightColor != 0)).Select(b => b.buildableItem.UniqueName).ToList();
					TrophyCheck(odd.Count == 0, (night ? "at night the lights are on" : "by day no light is on") + (odd.Count > 0 ? " - not so: " + string.Join(", ", odd.ToArray()) : ""));
					if (!pics) continue;
					for (int n = 0; n < 12; n++) yield return TrophyPicture("trophies_" + (night ? "night" : "day") + (n + 1), placed, n / 4 * 10 + new[] { 0, 3, 6, 7 }[n % 4], n < 4 ? -1f : 1f);
				}
			}
			finally { SetHour(12f); }
			TrophiesDone("placed (" + all.Count + ", items " + TrophySpecs.IndexOf(0) + "-" + TrophySpecs.IndexOf(19) + " and " + TrophySpecs.IndexOf(20) + "-" + TrophySpecs.IndexOf(29) + ")");
		}

		/// <summary>Where the deck begins: the first run beside the raft, later on the one already there.</summary>
		const int TrophyDeckDeep = 9;
		static Vector2Int TrophyDeck(HashSet<Vector2Int> taken)
		{
			foreach (Vector2Int c in taken) if (Enumerable.Range(0, 8 * TrophyDeckDeep).All(i => taken.Contains(new Vector2Int(c.x + i % 8, c.y + i / 8)))) return c;
			return new Vector2Int(Mathf.RoundToInt((float)taken.Average(c => c.x)) - 4, taken.Max(c => c.y) + 1);
		}

		static bool TrophyThere(Block b) { TrophyModel m = b.GetComponent<TrophyModel>(); return m != null && (m.Shown != null || m.Failed); }
		static bool TrophyLit(Block b) { TrophyModel m = b.GetComponent<TrophyModel>(); return m != null && m.Lamp != null && m.Lamp.enabled && m.Lamp.intensity > 0.01f; }
		static List<Matrix4x4> TrophyJoints(Block b) { TrophyModel m = b != null ? b.GetComponent<TrophyModel>() : null; return m == null || m.Shown == null ? new List<Matrix4x4>() : m.Shown.SelectMany(r => ((SkinnedMeshRenderer)r).bones).Select(t => Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale)).ToList(); }

		/// <summary>Its model is shown, the globe isn't, and the block's box is as big as the model.</summary>
		static void TrophyLook(Upgrade u, Block b)
		{
			TrophyModel m = b.GetComponent<TrophyModel>(); if (m == null || m.Shown == null) { TrophyCheck(false, u.Name + ": no model" + (m != null && m.Failed ? " (its files)" : "")); return; }
			int tris = m.Shown.Sum(r => ((SkinnedMeshRenderer)r).sharedMesh.triangles.Length / 3), wants = u.Trophy.Clear ? 2 : 1;
			TrophyCheck(tris > 0 && m.Shown.Length == wants && m.Shown.All(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMaterial != null), u.Name + ": " + tris + " triangles in " + m.Shown.Length + " (" + string.Join(", ", m.Shown.Select(r => r.sharedMaterial != null ? r.sharedMaterial.shader.name : "no material").ToArray()) + ")");
			List<string> globe = b.GetComponentsInChildren<Renderer>().Where(r => !m.Shown.Contains(r) && r.enabled).Select(r => r.name).ToList(); TrophyCheck(globe.Count == 0, u.Name + ": the globe is gone" + (globe.Count > 0 ? " - still " + string.Join(", ", globe.ToArray()) : ""));
			OccupyingComponent o = b.GetComponentInChildren<OccupyingComponent>(); TrophyCheck(o != null && m.Shown.All(r => o.renderers.Contains(r)), u.Name + ": Raft knows its model (for its red and green)");
			TrophyCheck(b.itemToReturnOnDestroy == u.Item, u.Name + ": picked up, it comes back");
			bool steam = u.Trophy.Moving.Any(x => x.How == TrophySpecs.How.Puff || x.How == TrophySpecs.How.Whiff); Bounds model = ((SkinnedMeshRenderer)m.Shown[0]).sharedMesh.bounds; if (!steam) foreach (Renderer r in m.Shown) model.Encapsulate(((SkinnedMeshRenderer)r).sharedMesh.bounds); Vector3 size = model.size * u.Trophy.Scale;
			AdvancedCollision hold = b.GetComponentInChildren<AdvancedCollision>(); BoxCollider box = hold != null ? hold.GetComponent<BoxCollider>() : null; Vector3 has = box != null ? Vector3.Scale(box.size, box.transform.lossyScale) : Vector3.zero;
			// (the box begins a few centimetres up, off what it stands on (Trophies.Prefab): a flat thing's is much lower than the thing, its top must be right)
			bool fits = true; for (int a = 0; a < 3; a++) fits &= Mathf.Abs(has[a] - size[a]) <= Mathf.Max(0.3f * size[a], a == 1 ? 0.05f : 0f); Vector3 off = box != null ? b.transform.InverseTransformPoint(box.transform.TransformPoint(box.center)) - model.center * u.Trophy.Scale : Vector3.one;
			float top = off.y + (has.y - size.y) / 2f; TrophyCheck(fits && off.magnitude < 0.1f && Mathf.Abs(top) <= Mathf.Max(0.03f, 0.15f * size.y), u.Name + ": box " + has.ToString("F2") + ", model " + size.ToString("F2") + ", " + (off.magnitude * 100f).ToString("0") + " cm apart, its top " + (top * 100f).ToString("0.0") + " cm above the model's");
		}

		/// <summary>Three of a row from near by, as shot_name.png. They ride on the raft: where the camera goes is worked out at the end of the frame.</summary>
		static IEnumerator TrophyPicture(string name, List<Block> placed, int first, float side)
		{
			Camera cam = Camera.main; List<Block> three = placed.Skip(first).Take(3).Where(b => b != null).ToList(); if (cam == null || three.Count == 0) yield break;
			yield return new WaitForEndOfFrame();
			Transform t = three[0].transform.parent; Vector3 middle = Vector3.zero; foreach (Block b in three) middle += b.transform.position / three.Count; Vector3 up = t.up, look = middle + up * 0.36f, eye = look + t.forward * side * 3.0f + up * 0.75f;
			Vector3 lp = cam.transform.localPosition; Quaternion lr = cam.transform.localRotation; float fov = cam.fieldOfView; int mask = cam.cullingMask; List<Behaviour> drops = ScreenDrops(cam); foreach (Behaviour b in drops) b.enabled = false;
			foreach (Renderer r in cam.GetComponentsInChildren<Renderer>(true)) if (r.gameObject.layer != 0) cam.cullingMask &= ~(1 << r.gameObject.layer);
			string file = Path.GetFullPath(Path.Combine(DynamicIslands.assetpath, "shot_" + name + ".png"));
			try { cam.transform.position = eye; cam.transform.LookAt(look, up); cam.fieldOfView = 31f; Texture2D pic = RenderCam(cam, 1920, 1080); File.WriteAllBytes(file, pic.EncodeToPNG()); UnityEngine.Object.Destroy(pic); Log("PICTURE " + file + " (" + string.Join(", ", three.Select(b => b.buildableItem.UniqueName).ToArray()) + ")"); }
			catch (Exception e) { TrophyCheck(false, "picture " + name + ": " + e.Message); }
			finally { cam.transform.localPosition = lp; cam.transform.localRotation = lr; cam.fieldOfView = fov; cam.cullingMask = mask; foreach (Behaviour b in drops) b.enabled = true; }
		}

		static IEnumerator TrophiesLoadedRoutine()
		{
			trophyWrong.Clear(); if (!CvInTestWorld("trophies")) { TrophyCheck(false, "in a test world"); TrophiesDone("loaded"); yield break; }
			string[] kept = File.Exists(TrophyFile) ? File.ReadAllLines(TrophyFile) : new string[0]; TrophyCheck(kept.Length == TrophySpecs.All.Length && kept.All(k => k.Contains("|")), kept.Length + " trophies remembered (CITrophies)"); yield return new WaitForSeconds(1f);
			List<Block> blocks = TrophyBlocks(); for (float w = 0f; w < 120f && blocks.Any(b => b != null && !TrophyThere(b)); w += Time.unscaledDeltaTime) yield return null;
			TrophyCheck(blocks.Count == kept.Length, blocks.Count + " trophies on the raft");
			foreach (string k in kept)
			{
				string[] w = k.Split('|'); if (w.Length < 5) continue; Upgrade u = Trophies.All.First(x => x.Name == w[0]); float[] v = w.Skip(1).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); var at = new Vector3(v[0], v[1], v[2]);
				Block b = blocks.Where(x => x != null && x.buildableItem == u.Item).OrderBy(x => (x.transform.localPosition - at).sqrMagnitude).FirstOrDefault(); if (b == null) { TrophyCheck(false, u.Name + " is gone"); continue; }
				TrophyCheck((b.transform.localPosition - at).magnitude < 0.05f && Mathf.Abs(Mathf.DeltaAngle(b.transform.localEulerAngles.y, v[3])) < 1f, u.Name + " stands where it stood"); TrophyLook(u, b);
			}
			TrophiesDone("loaded");
		}
	}
}
