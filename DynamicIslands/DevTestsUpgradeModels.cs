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
			var missing = new List<string>(); var pieces = new List<Renderer>(); var raft = new List<Renderer>();
			foreach (UpgradeSculptSpecs.Piece p in s.Pieces)
			{
				Transform t = UpgradeSculpts.NodeOf(ours, p), q = rafts != null ? UpgradeSculpts.NodeOf(rafts, p) : null; Renderer r = t != null ? t.GetComponent<Renderer>() : null, o = q != null ? q.GetComponent<Renderer>() : null;
				if (r == null || !UpgradeSculpts.Shows(r)) missing.Add(p.Node); else if (UmoMesh(r).vertexCount > 0) pieces.Add(r); if (o != null) raft.Add(o);
			}
			foreach (string h in s.Hide) { Transform q = rafts != null ? UpgradeSculpts.NodeOf(rafts, new UpgradeSculptSpecs.Piece { Node = h }) : null; Renderer o = q != null ? q.GetComponent<Renderer>() : null; if (o != null) raft.Add(o); }
			string[] both = raft.Where(UpgradeSculpts.Shows).Select(r => r.name).ToArray(); bool pictured = pieces.All(r => r.sharedMaterial != null && r.sharedMaterial.mainTexture != null);
			Bounds a, b; bool fits = false; string sizes = "nothing to measure";
			if (UmoBox(ours, pieces, out a) && raft.Count > 0 && UmoBox(rafts, raft, out b))
			{
				float la = a.size.magnitude, lb = b.size.magnitude, off = (a.center - b.center).magnitude / Mathf.Max(0.0001f, lb); fits = la > lb * (u.Cosmetic ? 0.45f : 0.6f) && la < lb * 1.9f && off < 0.35f;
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
				return c.GetType().Name + (b != null ? b.size.ToString("F2") : "") + (Mathf.Round(at.x * 5f) / 5f + 0f).ToString("F1") + "," + (Mathf.Round(at.y * 5f) / 5f + 0f).ToString("F1") + "," + (Mathf.Round(at.z * 5f) / 5f + 0f).ToString("F1");
			}).OrderBy(x => x, StringComparer.Ordinal).ToArray());
		}

		[ConsoleCommand(name: "CIUpgradeModels", docs: "Dev, world (host): the upgrades' own whole models. No word: files (every model and icon is read), blocks (each placed beside Raft's: all pieces ours, same place and size, same colliders, Raft's own unchanged), hands (every hand model; the deep detector's lamps follow Raft's signal), worn (put on and taken off again: Raft's look back). 'CIUpgradeModels <part> [name]' one part. 'CIUpgradeModels state' (either player): every placed upgrade shows its model, with a fingerprint to compare. 'CIUpgradeModels wear' puts on every worn upgrade for real in turn, 'CIUpgradeModels watch' on the other player's side at the same time: each is seen on them, and Raft's look after. 'CIUpgradeModels figures': each of Raft's characters in the worn upgrades, next to them in Raft's own, measured and pictured ('CIUpgradeModels measure': first how far everybody's arms and legs reach, to upgrade_shapes.txt for UpgradeSculptShapes.cs). 'CIUpgradeModels bodies': writes every character's worn meshes to upgrade_bodies.txt")]
		public static void UpgradeModelsCommand(string[] args)
		{
			string part = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "", only = args != null && args.Length > 1 ? args[1] : "";
			StartTest(part == "bodies" ? UmoBodies() : part == "state" || part == "reinforce" ? UmoState(part == "reinforce") : part == "wear" ? UmoWear() : part == "watch" ? UmoWatch() : part == "figures" || part == "measure" ? UmoFigures(part == "measure") : UmoRoutine(part, only));
		}

		static IEnumerator UmoRoutine(string part, string only)
		{
			Network_Player player = RAPI.GetLocalPlayer(); if (player == null || !CustomIslandSpawner.RaftPosition.HasValue || !Raft_Network.IsHost) { Fail("upgrade models: host, in a world"); yield break; }
			bool ok = true; float start = Time.realtimeSinceStartup; yield return UpgradeSculpts.ReadAll(); Log("upgrade models: all read in " + (Time.realtimeSinceStartup - start).ToString("F1") + " s");
			List<ExtraUpgrades.Upgrade> all = UmoAll().Where(u => u.Item != null && u.Base != null && UsMatch(u, only)).ToList(); int blocks = 0, hands = 0, worn = 0;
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
						yield return null; yield return null; yield return null; if (a != null) foreach (BitmaskTile tile in a.GetComponentsInChildren<BitmaskTile>(true)) tile.Refresh(false);
						string what, tag = u.Display + (pa.Length > 1 ? " (" + pa[i].dpsType + ")" : "");
						if (a == null || b == null) Check(ref ok, false, tag + ": not placed");
						else { bool good = UmoFits(u, a.gameObject, b.gameObject, out what); Check(ref ok, good, tag + ": " + what); string ca = UmoColliders(a.gameObject), cb = UmoColliders(b.gameObject); if (ca != cb && !u.Cosmetic && u.Name != "DI_WideNet" && u.Name != "DI_LongNet") Check(ref ok, false, tag + ": colliders " + ca + " but Raft's " + cb); blocks++; }
						if (a is Block_Foundation) yield return UmoSteel(u.Display, a, x => ok &= x);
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

		/// <summary>A net is a foundation: reinforced it shows our steel plates, plain again and damaged it is still ours.</summary>
		static IEnumerator UmoSteel(string name, Block net, Action<bool> res)
		{
			bool ok = true; Func<Mesh> now = () => { Renderer r = UmoShown(net.gameObject).FirstOrDefault(); return r != null ? UmoMesh(r) : null; }; Mesh plain = now(); net.Reinforced = true; yield return null; Mesh steel = now(); net.Reinforced = false; yield return null; Mesh back = now();
			Block_DamageVisual hurt = net.GetComponentInChildren<Block_DamageVisual>(true); Array looks = hurt != null ? Traverse.Create(hurt).Field("damageConnections").GetValue() as Array : null; int raft = 0; if (looks != null) foreach (object c in looks) { Mesh m = c != null ? Traverse.Create(c).Field("mesh").GetValue<Mesh>() : null; if (m != null && m != plain) raft++; }
			Check(ref ok, plain != null && steel != null && steel != plain && steel.vertexCount > plain.vertexCount && back == plain && raft == 0, name + ": reinforced it shows its steel (" + (plain != null ? plain.vertexCount : 0) + " points, then " + (steel != null ? steel.vertexCount : 0) + "), plain again " + (back == plain) + "; looks for damage " + (looks != null ? looks.Length : 0) + ", Raft's among them " + raft); res(ok);
		}

		/// <summary>The detector's lamps, really held: Raft writes how strong the signal is on its lamp picture; as many of ours are lit.</summary>
		static IEnumerator UmoLamps(ExtraUpgrades.Upgrade u, GameObject held, DetectorLamps lamps, Action<bool> res)
		{
			bool ok = true; Network_Player me = RAPI.GetLocalPlayer(); if (lamps == null || !GrHold(me, u.Name)) { Check(ref ok, false, u.Display + ": " + (lamps == null ? "no lamps" : "can't be held")); res(ok); yield break; }
			yield return new WaitForSeconds(1.5f); MetalDetector raft = held.GetComponentInChildren<MetalDetector>(true); if (raft != null) raft.enabled = false;
			float[] steps = Traverse.Create(typeof(MetalDetector)).Field("lampThresholds").GetValue<float[]>(); Renderer from = raft != null ? Traverse.Create(raft).Field("lampRenderer").GetValue<MeshRenderer>() : null; var block = new MaterialPropertyBlock(); var got = new List<string>(); bool all = steps != null && steps.Length > 1 && from != null && held.activeInHierarchy;
			for (int i = 0; from != null && steps != null && i < steps.Length; i++) { from.GetPropertyBlock(block); block.SetFloat("_Lights", steps[i]); from.SetPropertyBlock(block); yield return null; yield return null; int lit = held.GetComponentsInChildren<Renderer>(true).Count(r => UpgradeParts.IsPart(r.transform) && r.enabled); got.Add(lamps.Lit + "/" + lit); all &= lamps.Lit == i && lit == i; }
			if (raft != null) raft.enabled = true; Check(ref ok, all, u.Display + " in the hand (" + held.activeInHierarchy + "): lamps lit for Raft's signal 0-" + (steps != null ? steps.Length - 1 : 0) + ": " + string.Join(" ", got.ToArray())); res(ok);
		}

		/// <summary>Raft's characters side by side in the worn upgrades (below) and in Raft's own (above): everybody has clothes of their own shape.</summary>
		static IEnumerator UmoFigures(bool measure)
		{
			Network_Player player = RAPI.GetLocalPlayer(); if (player == null || !CustomIslandSpawner.RaftPosition.HasValue) { Fail("upgrade models figures: in a world"); yield break; } yield return UpgradeSculpts.ReadAll();
			bool ok = true; int fits = 0; CharacterModelModifications[] who = Resources.FindObjectsOfTypeAll<CharacterModelModifications>().Where(c => c != null && !c.gameObject.scene.IsValid()).GroupBy(c => c.name).Select(g => g.First()).OrderBy(c => c.name, StringComparer.Ordinal).ToArray(); Check(ref ok, who.Length >= 6, who.Length + " characters: " + string.Join(", ", who.Select(c => c.name).ToArray()));
			var run = new UsRun { Player = player, Spot = CustomIslandSpawner.RaftPosition.Value + new Vector3(0f, 26f, 0f) }; List<ExtraUpgrades.Upgrade> worn = UmoWornUps(); usHour = 12f; var through = new Dictionary<string, float>();
			// (hers first: the others are told from hers)
			who = who.OrderBy(c => c.name.Contains("Maya") ? 0 : 1).ToArray();
			foreach (string set in new[] { "clothes", "DI_BrightHeadLight", "DI_Floodlight" })
			{
				var bodies = new List<SkinnedMeshRenderer>(); bool lamp = set != "clothes"; float wide = lamp ? 0.6f : 1.3f; ExtraUpgrades.Upgrade[] ups = worn.Where(u => lamp ? u.Name == set : u.Name != "DI_BrightHeadLight" && u.Name != "DI_Floodlight").ToArray(); var heads = new List<Vector3>();
				// (the hair as Raft has it under what is on the head: Equipment_Helmet and Equipment_Hat change it when they are put on)
				HairStyle? hair = ups.Select(u => UmoHair(UsEquipment(player, u.Item))).FirstOrDefault(h => h.HasValue); Log("  (" + set + ": hair " + (hair.HasValue ? hair.Value.ToString() : "as it is") + ")");
				for (int i = 0; i < who.Length; i++)
				{
					GameObject[] two = new GameObject[2];
					for (int k = 0; k < 2; k++)
					{
						GameObject g = UnityEngine.Object.Instantiate(who[i].gameObject, run.Spot + new Vector3((i - (who.Length - 1) * 0.5f) * wide, k * (lamp ? 0.6f : 2.1f), k * (lamp ? 0.7f : 0f)), Quaternion.Euler(0f, 180f, 0f)); run.Objs.Add(g); two[k] = g; g.name = "US_figure"; CharacterModelModifications c = g.GetComponent<CharacterModelModifications>();
						try { if (c.fullBodyMesh != null) { c.fullBodyMesh.gameObject.SetActive(true); c.fullBodyMesh.enabled = true; } if (c.armMesh != null) c.armMesh.gameObject.SetActive(false); if (hair.HasValue) { HairStyleConnection[] styles = Traverse.Create(c).Field("hairStyles").GetValue<HairStyleConnection[]>(); if (!styles.Any(h => h.hairStyle == hair.Value)) Log("  (" + who[i].name + " has no hair " + hair.Value + ")"); foreach (HairStyleConnection h in styles) h.SetState(false); foreach (HairStyleConnection h in styles.Where(h => h.hairStyle == hair.Value)) h.SetState(true); } if (k == 0) { heads.Add(c.headBone.position); bodies.Add(c.fullBodyMesh); } foreach (ThirdPerson tp in g.GetComponentsInChildren<ThirdPerson>(true)) UnityEngine.Object.DestroyImmediate(tp); UnityEngine.Object.DestroyImmediate(c); } catch (Exception e) { Log("  (" + who[i].name + ": " + e.Message + ")"); }
						g.SetActive(true);
					}
					if (measure && !lamp && bodies.Count > i && bodies[i] != null)
					{
						SkinnedMeshRenderer[] theirs = two[0].GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null && r.sharedMesh.name.StartsWith("Armor_Leather_", StringComparison.Ordinal)).ToArray(); if (theirs.Length == 0) Check(ref ok, false, who[i].name + ": no leather to tell whose it is");
						else
						{
							string whose = UpgradeSculptBodies.Whose(theirs[0].sharedMesh); yield return null; Vector3[] skin; int[] tris = UmoSkin(bodies[i], out skin); int n = 0;
							foreach (Transform t in theirs[0].bones) if (t != null && UmoLimb(t.name) > 0f) { UpgradeSculptBodies.Shapes[whose + "|" + t.name] = UmoShape(skin, tris, t, UmoLimb(t.name)); n++; yield return null; }
							foreach (SkinnedMeshRenderer r in theirs) UpgradeSculpts.Refit(r.sharedMesh); Log("  (" + who[i].name + " measured: " + whose + ", " + n + " bones)");
						}
					}
					foreach (ExtraUpgrades.Upgrade u in ups)
					{
						Equipment e = UsEquipment(player, u.Item); string name = e != null ? Traverse.Create(e).Field("remoteModelName").GetValue<string>() : null; var at = new GameObject[2];
						for (int k = 0; k < 2; k++) { Transform t = two[k].GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name); if (t == null) continue; at[k] = t.gameObject; for (Transform x = t; x != null; x = x.parent) x.gameObject.SetActive(true); foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = true; }
						if (at[0] == null || at[1] == null) { Log("  (" + who[i].name + " has no " + name + ")"); continue; }
						/* (several share one of Raft's places: the last one off first) */ UpgradeSculpts.Restore(at[0]); UpgradeSculpts.Put(at[0], u, true); yield return null; string what; bool good = UmoFits(u, at[0], at[1], out what);
						// (does the body show through?)
						SkinnedMeshRenderer mine = at[0].GetComponent<SkinnedMeshRenderer>(), hers = at[1].GetComponent<SkinnedMeshRenderer>();
						if (!lamp && mine != null && hers != null && (u.Name == "DI_StuddedArmor" || u.Name == "DI_StuddedGreaves") && bodies.Count > i && bodies[i] != null)
						{
							float much = UmoThrough(bodies[i], mine); string whose = UpgradeSculptBodies.Whose(hers.sharedMesh); through[whose + " " + u.Name] = much; what += ", the body in front of it at " + (much * 100f).ToString("F0") + "% of the places";
							// (which margin would be best: tried and put back)
							if (measure && whose != "Female")
							{
								float had = UpgradeSculptBodies.Margin; var tried = new List<string>(); foreach (float m in new[] { 0f, 0.004f, 0.008f, 0.012f, 0.018f, had }) { UpgradeSculptBodies.Margin = m; UpgradeSculpts.Restore(at[0]); UpgradeSculpts.Refit(hers.sharedMesh); UpgradeSculpts.Put(at[0], u, true); yield return null; tried.Add((m * 1000f).ToString("F0") + " mm " + (UmoThrough(bodies[i], mine) * 100f).ToString("F1") + "%"); }
								Log("  MARGIN " + whose + " " + u.Name + ": " + string.Join(", ", tried.ToArray()));
							}
						}
						Check(ref ok, good, who[i].name + ", " + u.Display + ": " + what); if (good) fits++;
					}
				}
				yield return null; yield return null;
				for (int half = 0; half < 2; half++)
				{
					Bounds b = new Bounds(); bool any = false; for (int i = half * who.Length / 2; i < (half + 1) * who.Length / 2 && i < heads.Count; i++) { Vector3 h = heads[i]; var one = lamp ? new Bounds(h + new Vector3(0f, 0.35f, 0f), new Vector3(0.5f, 0.95f, 0.3f)) : new Bounds(h + new Vector3(0f, 0.15f, 0f), new Vector3(1.2f, 4f, 0.4f)); if (!any) { b = one; any = true; } else b.Encapsulate(one); }
					foreach (int yaw in new[] { 0, 150 }) yield return UsShoot(run, "figures " + set + " " + half + " " + yaw, b, yaw, "upfig_" + set.Replace("DI_", "") + "_" + half + "_" + yaw, 0.8f);
				}
				foreach (GameObject g in run.Objs) if (g != null) foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) r.enabled = false; UsRemove(run); yield return null;
			}
			foreach (string g in new[] { "DI_StuddedArmor", "DI_StuddedGreaves" }) { float hers; if (through.TryGetValue("Female " + g, out hers)) foreach (KeyValuePair<string, float> t in through.Where(t => t.Key.EndsWith(" " + g, StringComparison.Ordinal))) Check(ref ok, t.Value <= hers + 0.06f, t.Key + ": the body in front of it at " + (t.Value * 100f).ToString("F0") + "% of the places (hers " + (hers * 100f).ToString("F0") + "%)"); }
			if (measure) { string path = Path.Combine(DynamicIslands.assetpath, "upgrade_shapes.txt"); File.WriteAllText(path, string.Join("\r\n", UpgradeSculptBodies.Shapes.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => "\t\t\t{ \"" + s.Key + "\", \"" + s.Value + "\" },").ToArray())); Log("  (" + UpgradeSculptBodies.Shapes.Count + " shapes written to " + path + ")"); }
			if (ok && run.Fails == 0) Log("PASS: upgrade models figures (" + who.Length + " characters, " + fits + " fits, " + run.Shots + " pictures)"); else Fail("upgrade models figures");
		}

		/// <summary>The hair Raft gives a player who puts this on (null: it leaves the hair alone).</summary>
		static HairStyle? UmoHair(Equipment e) { return e is Equipment_Helmet || e is Equipment_Hat ? Traverse.Create(e).Field("hairStyle").GetValue<HairStyle>() : (HairStyle?)null; }

		/// <summary>How far round a bone belongs to an arm or a leg (0: neither).</summary>
		static float UmoLimb(string bone) { return bone.StartsWith("DEF-upper_arm", StringComparison.Ordinal) || bone.StartsWith("DEF-forearm", StringComparison.Ordinal) ? 0.1f : bone.StartsWith("DEF-thigh_02", StringComparison.Ordinal) || bone.StartsWith("DEF-shin", StringComparison.Ordinal) || bone.StartsWith("DEF-foot", StringComparison.Ordinal) || bone.StartsWith("DEF-toe", StringComparison.Ordinal) ? 0.12f : 0f; }

		/// <summary>A bent mesh as it stands now, in the world.</summary>
		static int[] UmoSkin(SkinnedMeshRenderer r, out Vector3[] points) { var m = new Mesh(); r.BakeMesh(m, true); Matrix4x4 to = r.transform.localToWorldMatrix; points = m.vertices.Select(p => to.MultiplyPoint3x4(p)).ToArray(); int[] t = m.triangles; UnityEngine.Object.Destroy(m); return t; }

		/// <summary>How far a surface reaches round a bone: its triangles sampled every 6 mm, the furthest in each direction and stretch.</summary>
		static string UmoShape(Vector3[] p, int[] tris, Transform bone, float limit)
		{
			const int R = UpgradeSculptBodies.Round, A = UpgradeSculptBodies.Along; var far = new float[R * A]; Vector3 at = bone.position, x = bone.up, y = bone.right, z = bone.forward; float reach = limit + UpgradeSculptBodies.From + UpgradeSculptBodies.Step * A + 0.1f;
			for (int i = 0; i < tris.Length; i += 3)
			{
				Vector3 a = p[tris[i]] - at, b = p[tris[i + 1]] - at, c = p[tris[i + 2]] - at; if (a.sqrMagnitude > reach * reach && b.sqrMagnitude > reach * reach && c.sqrMagnitude > reach * reach) continue;
				int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((b - a).magnitude, Mathf.Max((c - a).magnitude, (c - b).magnitude)) / 0.006f), 1, 40);
				for (int u = 0; u <= n; u++) for (int v = 0; v <= n - u; v++)
				{
					Vector3 q = a + (b - a) * ((float)u / n) + (c - a) * ((float)v / n); float t = Vector3.Dot(q, y), qx = Vector3.Dot(q, x), qz = Vector3.Dot(q, z), r = Mathf.Sqrt(qx * qx + qz * qz); int k = Mathf.FloorToInt((t - UpgradeSculptBodies.From) / UpgradeSculptBodies.Step); if (k < 0 || k >= A || r > limit) continue;
					int o = k * R + Mathf.Clamp(Mathf.FloorToInt((Mathf.Atan2(qz, qx) / (2f * Mathf.PI) + 0.5f) * R), 0, R - 1); if (r > far[o]) far[o] = r;
				}
			}
			return new string(far.Select(r => r > 0f ? UpgradeSculptBodies.Digit(r) : '0').ToArray());
		}

		/// <summary>The share of the places covered by ours (round every bone of it) where the body reaches further out: hers says how much of that is only the edges.</summary>
		static float UmoThrough(SkinnedMeshRenderer body, SkinnedMeshRenderer ours)
		{
			Vector3[] a, b; int[] ta = UmoSkin(body, out a), tb = UmoSkin(ours, out b); BoneWeight[] w = ours.sharedMesh.boneWeights; Transform[] bones = ours.bones; int all = 0, bad = 0;
			foreach (int no in w.Select(x => x.boneIndex0).Distinct().ToArray())
			{
				Transform t = bones[no]; if (t == null || UmoLimb(t.name) <= 0f) continue; var mine = new List<int>(); for (int i = 0; i < tb.Length; i += 3) if (w[tb[i]].boneIndex0 == no) { mine.Add(tb[i]); mine.Add(tb[i + 1]); mine.Add(tb[i + 2]); }
				string o = UmoShape(b, mine.ToArray(), t, 0.14f), s = UmoShape(a, ta, t, UmoLimb(t.name)); for (int i = 0; i < o.Length; i++) if (o[i] != '0' && s[i] != '0') { all++; if (UmoRank(s[i]) - UmoRank(o[i]) > 1) bad++; }
			}
			return all > 0 ? (float)bad / all : 1f;
		}
		static int UmoRank(char c) { return c <= '9' ? c - '0' : c <= 'Z' ? c - 'A' + 10 : c - 'a' + 36; }

		static IEnumerator UmoState(bool steel)
		{
			if (steel) foreach (Block b in BlockCreator.GetPlacedBlocks().Where(b => b is Block_Foundation && b.GetComponent<UpgradeBlock>() != null)) b.Reinforced = true;
			float start = Time.realtimeSinceStartup; List<Block> blocks = null; var bare = new List<string>();
			while (Time.realtimeSinceStartup - start < 20f)
			{
				blocks = BlockCreator.GetPlacedBlocks().Where(b => b != null && b.GetComponent<UpgradeBlock>() != null && b.GetComponent<UpgradeBlock>().Upgrade != null && UmoOwn(b.GetComponent<UpgradeBlock>().Upgrade)).ToList();
				bare = blocks.Where(b => UmoShown(b.gameObject).Count == 0).Select(b => b.GetComponent<UpgradeBlock>().Upgrade.Display).ToList(); if (blocks.Count > 0 && bare.Count == 0) break; yield return new WaitForSeconds(0.25f);
			}
			uint print = 2166136261; foreach (string x in blocks.Select(b => b.buildableItem.UniqueName + " " + UmoShown(b.gameObject).Sum(r => UmoMesh(r).vertexCount)).OrderBy(x => x, StringComparer.Ordinal)) foreach (char c in x) print = (print ^ c) * 16777619;
			Block[] nets = blocks.Where(b => b is Block_Foundation).ToArray(); if (nets.Length > 0) Log("  (" + nets.Length + " nets, " + nets.Count(b => b.Reinforced) + " reinforced)");
			bool ok = true; Check(ref ok, nets.All(b => { Mesh w = Traverse.Create(b).Field(b.Reinforced ? "armoredMesh" : "defaultMesh").GetValue<Mesh>(); return w != null && UmoShown(b.gameObject).Any(r => UmoMesh(r) == w); }), "nets as reinforced as they are"); Check(ref ok, blocks.Count > 0 && bare.Count == 0, blocks.Count + " placed upgrades show their models after " + (Time.realtimeSinceStartup - start).ToString("F1") + " s" + (bare.Count > 0 ? ", NOT " + string.Join(", ", bare.ToArray()) : ""));
			if (ok) Log("PASS: upgrade models state, " + blocks.Count + " blocks, fingerprint " + print.ToString("X8")); else Fail("upgrade models state");
		}

		/// <summary>The upgrades, and everything else of ours with a whole model in the place of Raft's: monster gear, reward hats and trophies, deep-sea tools.</summary>
		static IEnumerable<ExtraUpgrades.Upgrade> UmoAll() { return ExtraUpgrades.All.Concat(Cosmetics.All).Concat(MonsterGear.Items).Concat(RareOres.Items).Where(u => ExtraUpgrades.All.Contains(u) || UpgradeSculpts.Has(u)).Distinct(); }
		static List<ExtraUpgrades.Upgrade> UmoWornUps() { return UmoAll().Where(u => u.Item != null && u.Held == null && (u.Worn != null || u.Wearing != null) && UmoOwn(u)).ToList(); }

		/// <summary>The models of a worn upgrade on a player that are switched on now (the local one, the one others see).</summary>
		static List<GameObject> UmoWornModels(ExtraUpgrades.Upgrade u, Network_Player p)
		{
			Equipment e = UsEquipment(p, u.Item); var r = new List<GameObject>(); if (e == null) return r;
			foreach (string f in new[] { "remoteModel", "localModel" }) { Transform t = Traverse.Create(e).Field(f).GetValue<Transform>(); if (t != null && t.gameObject.activeInHierarchy && t.GetComponentInChildren<Renderer>(true) != null) r.Add(t.gameObject); }
			return r;
		}

		/// <summary>Every worn upgrade put on for real, 5 s each (a busy computer took 3 s to unpack one), and taken off again.</summary>
		static IEnumerator UmoWear()
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null) { Fail("upgrade models wear: in a world"); yield break; } bool ok = true; List<ExtraUpgrades.Upgrade> ups = UmoWornUps(); GearNaked(me); yield return new WaitForSeconds(1f);
			foreach (ExtraUpgrades.Upgrade u in ups)
			{
				bool on = GrWear(me, u.Name, true); float since = Time.realtimeSinceStartup, took = -1f; Equipment e = UsEquipment(me, u.Item); int own = 0;
				while (Time.realtimeSinceStartup - since < 5f) { yield return null; own = 0; if (e != null) foreach (string f in new[] { "remoteModel", "localModel" }) { Transform t = Traverse.Create(e).Field(f).GetValue<Transform>(); if (t != null) own += UmoShown(t.gameObject).Count; } if (own > 0 && took < 0f) took = Time.realtimeSinceStartup - since; }
				Check(ref ok, on && own > 0, u.Display + ": put on, " + own + " of its own models, the first after " + took.ToString("F2") + " s");
				HairStyle under = me.currentModel.CurrentHairStyle; bool head = UmoHair(e).HasValue; GrWear(me, u.Name, false);
				// (the same hair under it as under Raft's own)
				if (head) { yield return new WaitForSeconds(0.5f); HairStyle bare = me.currentModel.CurrentHairStyle; GrWear(me, u.Base.UniqueName, true); yield return new WaitForSeconds(0.5f); HairStyle raft = me.currentModel.CurrentHairStyle; GrWear(me, u.Base.UniqueName, false); Check(ref ok, under == raft, u.Display + ": hair " + under + " under it, " + raft + " under Raft's " + u.Base.UniqueName + ", " + bare + " without"); } yield return new WaitForSeconds(1f);
			}
			if (ok) Log("PASS: upgrade models wear (" + ups.Count + ")"); else Fail("upgrade models wear");
		}

		static IEnumerator UmoWatch()
		{
			Network_Player me = RAPI.GetLocalPlayer(), other = me != null ? me.Network.remoteUsers.Values.FirstOrDefault(p => p != null && p != me) : null; if (other == null) { Fail("upgrade models watch: nobody else here"); yield break; }
			bool ok = true; List<ExtraUpgrades.Upgrade> ups = UmoWornUps(); var seen = new Dictionary<string, float>(); var ours = new Dictionary<string, float>(); float start = Time.realtimeSinceStartup, last = start;
			while (ours.Count < ups.Count && Time.realtimeSinceStartup - start < 40f + 9f * ups.Count && Time.realtimeSinceStartup - last < (seen.Count == 0 ? 40f : 14f))
			{
				foreach (ExtraUpgrades.Upgrade u in ups)
				{
					Equipment e = UsEquipment(other, u.Item); if (e == null || !e.Equipped) continue; float now = Time.realtimeSinceStartup; if (!seen.ContainsKey(u.Name)) { seen[u.Name] = now; last = now; }
					if (!ours.ContainsKey(u.Name) && UmoWornModels(u, other).Any(o => UmoShown(o).Any(r => r.enabled && r.gameObject.activeInHierarchy))) ours[u.Name] = now - seen[u.Name];
				}
				yield return null;
			}
			yield return new WaitForSeconds(5f); string[] not = ups.Where(u => !ours.ContainsKey(u.Name)).Select(u => u.Display + (seen.ContainsKey(u.Name) ? " (worn, Raft's look)" : " (never seen worn)")).ToArray();
			Check(ref ok, not.Length == 0, ours.Count + " of " + ups.Count + " worn upgrades seen on the other player, the slowest after " + (ours.Count > 0 ? ours.Values.Max() : 0f).ToString("F2") + " s" + (not.Length > 0 ? ", NOT " + string.Join(", ", not) : ""));
			string[] left = ups.Where(u => { Equipment e = UsEquipment(other, u.Item); if (e == null) return false; return new[] { "remoteModel", "localModel" }.Any(f => { Transform t = Traverse.Create(e).Field(f).GetValue<Transform>(); return t != null && UmoShown(t.gameObject).Count > 0; }); }).Select(u => u.Display).ToArray();
			Check(ref ok, left.Length == 0, "all taken off: Raft's look is back on the other player" + (left.Length > 0 ? ", NOT " + string.Join(", ", left) : "")); if (ok) Log("PASS: upgrade models watch (" + ours.Count + ")"); else Fail("upgrade models watch");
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
			foreach (MeshFilter f in Resources.FindObjectsOfTypeAll<MeshFilter>())
			{
				Mesh m = f != null ? f.sharedMesh : null; Transform top = f.transform; string way = f.name; while (top.parent != null) { top = top.parent; way = top.name + "/" + way; } if (m == null || way.IndexOf("HeadLight", StringComparison.OrdinalIgnoreCase) < 0 || top.name.StartsWith("DI_", StringComparison.Ordinal)) continue;
				s.AppendLine("still " + way + " | mesh " + m.name + " | verts " + m.vertexCount + " | box " + m.bounds.center.ToString("F3") + " " + m.bounds.size.ToString("F3") + " | at " + f.transform.localPosition.ToString("F3") + " turned " + f.transform.localEulerAngles.ToString("F1") + " scale " + f.transform.localScale.ToString("F3") + " under " + (f.transform.parent != null ? f.transform.parent.name : "-"));
			}
			string path = Path.Combine(DynamicIslands.assetpath, "upgrade_bodies.txt"); File.WriteAllText(path, s.ToString()); Log("PASS: upgrade bodies: " + done.Count + " worn meshes written to " + path);
		}
	}
}
