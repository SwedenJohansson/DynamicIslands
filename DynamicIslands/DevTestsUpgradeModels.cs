using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;

namespace DynamicIslands
{
	/// <summary>
	/// CIUpgradeModels (12-28): the upgrades' own whole models in the game. What they do is tested elsewhere (CIRaftUpgrades,
	/// CIUpgradesGear, CIUpgradePlace, CIUMp); here only that each is really ours, sits where Raft's sat, takes nothing of
	/// Raft's away (colliders) and leaves Raft's own things alone.
	/// </summary>
	public static partial class DevTests
	{
		/// <summary>Whether an upgrade has a whole model of its own (no tint, no glints, no added parts then).</summary>
		static bool UmoOwn(ExtraUpgrades.Upgrade u) { return UpgradeSculpts.IconOf(u) != null; }

		/// <summary>Raft's objects under this that show our model now.</summary>
		static List<Renderer> UmoShown(GameObject root) { return root == null ? new List<Renderer>() : root.GetComponentsInChildren<Renderer>(true).Where(UpgradeSculpts.Shows).ToList(); }

		static Mesh UmoMesh(Renderer r) { var k = r as SkinnedMeshRenderer; if (k != null) return k.sharedMesh; MeshFilter f = r.GetComponent<MeshFilter>(); return f != null ? f.sharedMesh : null; }

		/// <summary>The box of these models in the space of root. A bent one as its bones hold it now.</summary>
		static bool UmoBox(GameObject root, IEnumerable<Renderer> of, out Bounds box)
		{
			box = new Bounds(); bool any = false; Matrix4x4 to = root.transform.worldToLocalMatrix;
			foreach (Renderer r in of)
			{
				var k = r as SkinnedMeshRenderer; Mesh m = UmoMesh(r); if (m == null) continue; Bounds b; Matrix4x4 at = r.transform.localToWorldMatrix; Mesh baked = null;
				if (k != null) { baked = new Mesh(); k.BakeMesh(baked, true); baked.RecalculateBounds(); b = baked.bounds; if (baked.vertexCount == 0 && k.bones.Length > 0 && k.bones[0] != null) { b = m.bounds; at = k.bones[0].localToWorldMatrix * m.bindposes[0]; } } else b = m.bounds;
				for (int i = 0; i < 8; i++) { Vector3 p = to.MultiplyPoint3x4(at.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))); if (!any) { box = new Bounds(p, Vector3.zero); any = true; } else box.Encapsulate(p); }
				if (baked != null) UnityEngine.Object.Destroy(baked);
			}
			return any;
		}

		/// <summary>Ours against Raft's: every piece of the list shown, the box where Raft's is and about as large.</summary>
		static bool UmoFits(ExtraUpgrades.Upgrade u, GameObject ours, GameObject rafts, out string what)
		{
			UpgradeSculptSpecs.Spec s = UpgradeSculpts.SpecOf(u, ours); if (s == null) { what = "no list for " + UpgradeParts.CleanName(ours); return false; }
			List<Renderer> shown = UmoShown(ours); var missing = new List<string>(); var pieces = new List<Renderer>(); var raft = new List<Renderer>();
			foreach (UpgradeSculptSpecs.Piece p in s.Pieces)
			{
				Transform t = UpgradeSculpts.NodeOf(ours, p), q = rafts != null ? UpgradeSculpts.NodeOf(rafts, p) : null; Renderer r = t != null ? t.GetComponent<Renderer>() : null, o = q != null ? q.GetComponent<Renderer>() : null;
				if (r == null || !shown.Contains(r)) missing.Add(p.Node); else if (UmoMesh(r).vertexCount > 0) pieces.Add(r); if (o != null) raft.Add(o);
			}
			foreach (string h in s.Hide) { Transform q = rafts != null ? UpgradeSculpts.NodeOf(rafts, new UpgradeSculptSpecs.Piece { Node = h }) : null; Renderer o = q != null ? q.GetComponent<Renderer>() : null; if (o != null) raft.Add(o); }
			string[] both = raft.Where(UpgradeSculpts.Shows).Select(r => r.name).ToArray(); bool pictured = pieces.All(r => r.sharedMaterial != null && r.sharedMaterial.mainTexture != null);
			Bounds a, b; bool fits = false; string sizes = "nothing to measure";
			if (UmoBox(ours, pieces, out a) && raft.Count > 0 && UmoBox(rafts, raft, out b))
			{
				float la = a.size.magnitude, lb = b.size.magnitude, off = (a.center - b.center).magnitude / Mathf.Max(0.0001f, lb); fits = la > lb * 0.6f && la < lb * 1.9f && off < 0.35f;
				sizes = "size " + a.size.ToString("F2") + " (Raft's " + b.size.ToString("F2") + "), middle off by " + (off * 100f).ToString("F0") + "%";
			}
			what = pieces.Count + " of " + s.Pieces.Length + " pieces, " + sizes + (missing.Count > 0 ? ", NOT ours: " + string.Join(", ", missing.ToArray()) : "") + (both.Length > 0 ? ", OURS ON RAFT'S OWN: " + string.Join(", ", both) : "") + (pictured ? "" : ", no picture");
			return missing.Count == 0 && both.Length == 0 && pictured && fits;
		}

		/// <summary>A block's colliders, as they lie in it.</summary>
		static string UmoColliders(GameObject o)
		{
			Matrix4x4 to = o.transform.worldToLocalMatrix;
			return string.Join(" ", o.GetComponentsInChildren<Collider>(true).Where(c => c.GetComponentsInParent<Transform>(true).All(t => !UpgradeParts.IsPart(t))).Select(c =>
			{
				var b = c as BoxCollider; Vector3 at = to.MultiplyPoint3x4(c.transform.TransformPoint(b != null ? b.center : Vector3.zero));
				return c.GetType().Name + (b != null ? b.size.ToString("F2") : "") + at.ToString("F1");
			}).OrderBy(x => x, StringComparer.Ordinal).ToArray());
		}

		[ConsoleCommand(name: "CIUpgradeModels", docs: "Dev, world (host): the upgrades' own whole models. No word: files (every model and icon is read), blocks (each placed beside Raft's: all pieces ours, same place and size, same colliders, Raft's own unchanged), hands (every hand model; the deep detector's lamps follow Raft's signal), worn (put on and taken off again: Raft's look back). 'CIUpgradeModels <part> [name]' one part. 'CIUpgradeModels state' (either player): every placed upgrade shows its model, with a fingerprint to compare. 'CIUpgradeModels bodies': writes every character's worn meshes to upgrade_bodies.txt")]
		public static void UpgradeModelsCommand(string[] args)
		{
			string part = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "", only = args != null && args.Length > 1 ? args[1] : "";
			StartTest(part == "bodies" ? UmoBodies() : part == "state" ? UmoState() : UmoRoutine(part, only));
		}

		static IEnumerator UmoRoutine(string part, string only)
		{
			Network_Player player = RAPI.GetLocalPlayer(); if (player == null || !CustomIslandSpawner.RaftPosition.HasValue || !Raft_Network.IsHost) { Fail("upgrade models: host, in a world"); yield break; }
			bool ok = true; float start = Time.realtimeSinceStartup; yield return UpgradeSculpts.ReadAll(); Log("upgrade models: all read in " + (Time.realtimeSinceStartup - start).ToString("F1") + " s");
			List<ExtraUpgrades.Upgrade> all = ExtraUpgrades.All.Where(u => u.Item != null && u.Base != null && UsMatch(u, only)).ToList(); int blocks = 0, hands = 0, worn = 0;
			if (part == "" || part == "files")
			{
				string[] without = all.Where(u => !UmoOwn(u)).Select(u => u.Name).ToArray(); Check(ref ok, without.Length == 0, all.Count + " upgrades with a model of their own" + (without.Length > 0 ? ", NOT " + string.Join(", ", without) : ""));
				foreach (string m in UpgradeSculpts.Models()) if (!MonsterLooks.Loaded(m)) Check(ref ok, false, "the model " + m + " can't be read");
				foreach (ExtraUpgrades.Upgrade u in all) { Sprite s = u.Item.settings_Inventory.Sprite; if (s == null || s == u.Base.settings_Inventory.Sprite) Check(ref ok, false, u.Display + ": no icon of its own"); }
			}
			var run = new UsRun { Player = player, Spot = CustomIslandSpawner.RaftPosition.Value + new Vector3(0f, 22f, 0f) };
			if (part == "" || part == "blocks")
				foreach (ExtraUpgrades.Upgrade u in all.Where(x => x.Held == null && x.Worn == null && x.Wearing == null && x.Name != ExtraUpgrades.LargeBatteryName && UmoOwn(x)))
				{
					Block[] pa = u.Item.settings_buildable.GetBlockPrefabs(), pb = u.Base.settings_buildable.GetBlockPrefabs(); if (pa == null || pb == null || pa.Length != pb.Length) { Check(ref ok, false, u.Display + ": not as many blocks as Raft's"); continue; }
					// (each way it can stand: floor, wall, ceiling)
					for (int i = 0; i < pa.Length; i++)
					{
						if (pa[i] == null || pb[i] == null || pb.Take(i).Contains(pb[i])) continue; Block a = null, b = null;
						try { a = player.BlockCreator.CreateBlockCheat(u.Item, new Vector3(-6f, 34f, 0f), Vector3.zero, pa[i].dpsType, 0); if (a != null) run.Blocks.Add(a); b = player.BlockCreator.CreateBlockCheat(u.Base, new Vector3(6f, 34f, 0f), Vector3.zero, pb[i].dpsType, 0); if (b != null) run.Blocks.Add(b); }
						catch (Exception e) { Check(ref ok, false, u.Display + ": placing: " + e.Message); }
						yield return null; yield return null; yield return null; string what, tag = u.Display + (pa.Length > 1 ? " (" + pa[i].dpsType + ")" : "");
						if (a == null || b == null) Check(ref ok, false, tag + ": not placed");
						else { bool good = UmoFits(u, a.gameObject, b.gameObject, out what); Check(ref ok, good, tag + ": " + what); string ca = UmoColliders(a.gameObject), cb = UmoColliders(b.gameObject); if (ca != cb) Check(ref ok, false, tag + ": colliders " + ca + " but Raft's " + cb); blocks++; }
						UsRemove(run); yield return null;
					}
				}
			if (part == "" || part == "hands")
				foreach (ExtraUpgrades.Upgrade u in all.Where(x => x.Held != null && UmoOwn(x)))
				{
					GameObject a, b; if (!GearHand(u, player, out a, out b)) { Check(ref ok, false, u.Display + ": no hand model"); continue; }
					string what; bool good = UmoFits(u, a, b, out what); Check(ref ok, good, u.Display + " in the hand: " + what); hands++;
					DetectorLamps lamps = a.GetComponentInChildren<DetectorLamps>(true); if (u.Name == "DI_DeepDetector") yield return UmoLamps(u, a, lamps, x => ok &= x);
				}
			if (part == "" || part == "worn")
				foreach (ExtraUpgrades.Upgrade u in all.Where(x => x.Held == null && (x.Worn != null || x.Wearing != null) && UmoOwn(x)))
				{
					Equipment e = UsEquipment(player, u.Item), basis = UsEquipment(player, u.Base); if (e == null || basis == null) { Check(ref ok, false, u.Display + ": no equipment"); continue; }
					UsInitEquipment(player, e); UsInitEquipment(player, basis);
					foreach (string f in new[] { "remoteModel", "localModel" })
					{
						Transform t = Traverse.Create(e).Field(f).GetValue<Transform>(); if (t == null || t.GetComponentInChildren<Renderer>(true) == null) continue; GameObject raft = UnityEngine.Object.Instantiate(t.gameObject, t.parent, false); raft.name = t.name; run.Objs.Add(raft);
						ExtraUpgrades.WornChanged(e, true); yield return null; string what; bool good = UmoFits(u, t.gameObject, raft, out what); Check(ref ok, good, u.Display + " worn (" + f + ", " + string.Join(", ", raft.GetComponentsInChildren<Renderer>(true).Select(r => { Mesh m = UmoMesh(r); return m != null ? m.name : "-"; }).ToArray()) + "): " + what);
						ExtraUpgrades.WornChanged(e, false); yield return null; Check(ref ok, UmoShown(t.gameObject).Count == 0 && t.GetComponentsInChildren<Renderer>(true).All(r => !r.forceRenderingOff), u.Display + " taken off (" + f + "): Raft's look is back"); worn++; UsRemove(run);
					}
				}
			UsRemove(run); if (ok) Log("PASS: upgrade models (" + all.Count + " upgrades, " + blocks + " blocks, " + hands + " hand models, " + worn + " worn models)"); else Fail("upgrade models");
		}

		/// <summary>The detector's lamps: Raft writes how strong the signal is on its lamp picture; as many of ours are lit.</summary>
		static IEnumerator UmoLamps(ExtraUpgrades.Upgrade u, GameObject held, DetectorLamps lamps, Action<bool> res)
		{
			bool ok = true; if (lamps == null) { Check(ref ok, false, u.Display + ": no lamps"); res(ok); yield break; }
			GameObject copy = UnityEngine.Object.Instantiate(held); copy.transform.position = RAPI.GetLocalPlayer().transform.position + Vector3.up * 6f; MetalDetector raft = copy.GetComponentInChildren<MetalDetector>(true); if (raft != null) raft.enabled = false; DetectorLamps mine = copy.GetComponentInChildren<DetectorLamps>(true); copy.SetActive(true);
			float[] steps = Traverse.Create(typeof(MetalDetector)).Field("lampThresholds").GetValue<float[]>(); Renderer from = raft != null ? Traverse.Create(raft).Field("lampRenderer").GetValue<MeshRenderer>() : null; if (from == null) from = mine.GetComponent<Renderer>(); var block = new MaterialPropertyBlock(); var got = new List<string>(); bool all = steps != null && steps.Length > 1;
			for (int i = 0; steps != null && i < steps.Length; i++) { from.GetPropertyBlock(block); block.SetFloat("_Lights", steps[i]); from.SetPropertyBlock(block); yield return null; yield return null; int lit = copy.GetComponentsInChildren<Renderer>(true).Count(r => UpgradeParts.IsPart(r) && r.enabled); got.Add(mine.Lit + "/" + lit); all &= mine.Lit == i && lit == i; }
			Check(ref ok, all, u.Display + ": lamps lit for Raft's signal 0-" + (steps != null ? steps.Length - 1 : 0) + ": " + string.Join(" ", got.ToArray())); UnityEngine.Object.Destroy(copy); res(ok);
		}

		static IEnumerator UmoState()
		{
			float start = Time.realtimeSinceStartup; List<Block> blocks = null; var bare = new List<string>();
			while (Time.realtimeSinceStartup - start < 20f)
			{
				blocks = BlockCreator.GetPlacedBlocks().Where(b => b != null && b.GetComponent<UpgradeBlock>() != null && b.GetComponent<UpgradeBlock>().Upgrade != null && UmoOwn(b.GetComponent<UpgradeBlock>().Upgrade)).ToList();
				bare = blocks.Where(b => UmoShown(b.gameObject).Count == 0).Select(b => b.GetComponent<UpgradeBlock>().Upgrade.Display).ToList(); if (blocks.Count > 0 && bare.Count == 0) break; yield return new WaitForSeconds(0.25f);
			}
			uint print = 2166136261; foreach (string x in blocks.Select(b => b.buildableItem.UniqueName + " " + UmoShown(b.gameObject).Sum(r => UmoMesh(r).vertexCount)).OrderBy(x => x, StringComparer.Ordinal)) foreach (char c in x) print = (print ^ c) * 16777619;
			bool ok = true; Check(ref ok, blocks.Count > 0 && bare.Count == 0, blocks.Count + " placed upgrades show their models after " + (Time.realtimeSinceStartup - start).ToString("F1") + " s" + (bare.Count > 0 ? ", NOT " + string.Join(", ", bare.ToArray()) : ""));
			if (ok) Log("PASS: upgrade models state, " + blocks.Count + " blocks, fingerprint " + print.ToString("X8")); else Fail("upgrade models state");
		}

		/// <summary>Raft has several characters; what they wear is a mesh of its own for each. Written out: names, sizes and how the bones lie in them.</summary>
		static IEnumerator UmoBodies()
		{
			var s = new StringBuilder(); string[] kinds = { "Armor_Leather", "Flippers", "OxygenBottle", "HeadLight" };
			foreach (Equipment_Model e in Resources.FindObjectsOfTypeAll<Equipment_Model>().Where(e => e != null && e.equipableItem != null).OrderBy(e => e.equipableItem.UniqueName, StringComparer.Ordinal))
				if (kinds.Any(k => (Traverse.Create(e).Field("remoteModelName").GetValue<string>() ?? "").Contains(k))) s.AppendLine("equipment " + e.equipableItem.UniqueName + " | by name " + Traverse.Create(e).Field("getModelByName").GetValue<bool>() + " | " + Traverse.Create(e).Field("remoteModelName").GetValue<string>() + " | " + Traverse.Create(e).Field("localModelName").GetValue<string>());
			foreach (CharacterModelModifications c in Resources.FindObjectsOfTypeAll<CharacterModelModifications>()) if (c != null) s.AppendLine("character " + c.name + " | in the world " + c.gameObject.scene.IsValid() + " | height " + (c.headBone != null && c.skeletonBone != null ? (c.headBone.position - c.skeletonBone.position).magnitude.ToString("F3") : "-"));
			var done = new HashSet<int>();
			foreach (SkinnedMeshRenderer r in Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>())
			{
				Mesh m = r != null ? r.sharedMesh : null; if (m == null || UpgradeSculpts.Shows(r) || !kinds.Any(k => m.name.Contains(k) || r.name.Contains(k))) continue; Transform top = r.transform; while (top.parent != null) top = top.parent;
				s.AppendLine("on " + r.name + " | mesh " + m.name + " | verts " + m.vertexCount + " | box " + m.bounds.center.ToString("F3") + " " + m.bounds.size.ToString("F3") + " | of " + top.name); if (!done.Add(m.GetInstanceID())) continue;
				Matrix4x4[] bind = m.bindposes; Transform[] bones = r.bones; string[] wanted = { "DEF-head", "DEF-shoulder_", "DEF-upper_arm_", "DEF-forearm_", "DEF-hand_", "DEF-thigh_", "DEF-shin_", "DEF-foot_", "DEF-toe_" };
				for (int i = 0; i < bind.Length && i < bones.Length; i++) if (bones[i] != null && wanted.Any(bones[i].name.StartsWith)) { Matrix4x4 b = bind[i]; s.AppendLine("  bind " + bones[i].name + " " + string.Join(" ", Enumerable.Range(0, 12).Select(k => b[k / 4, k % 4].ToString("R", System.Globalization.CultureInfo.InvariantCulture)).ToArray())); }
				yield return null;
			}
			string path = Path.Combine(DynamicIslands.assetpath, "upgrade_bodies.txt"); File.WriteAllText(path, s.ToString()); Log("PASS: upgrade bodies: " + done.Count + " worn meshes written to " + path);
		}
	}
}
