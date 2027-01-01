using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Spec = DynamicIslands.Editor.UpgradeSculptSpecs.Spec;
using Piece = DynamicIslands.Editor.UpgradeSculptSpecs.Piece;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Puts an upgrade's own whole model (UpgradeSculptSpecs; sculpted with tools/monsters, "sculpt upgrade") in the place of Raft's:
	/// Raft's objects stay with everything that is on them, only the mesh and the material they draw become ours. Until a model
	/// is read (a fraction of a second, the first time one is seen) Raft's is shown; also when it can't be read.
	/// The same on every computer, nothing is sent.
	/// </summary>
	public static class UpgradeSculpts
	{
		sealed class Wait { public GameObject Root; public ExtraUpgrades.Upgrade U; public Spec S; public bool Keep; }
		sealed class Was { public Renderer R; public Mesh Mesh; public Material[] Materials; }

		static readonly List<Wait> waiting = new List<Wait>();
		static bool running;
		/// <summary>Where Raft's objects are in a model at rest: from the model's own space to the object's.</summary>
		static readonly Dictionary<string, Matrix4x4> rest = new Dictionary<string, Matrix4x4>();
		static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
		/// <summary>The prefabs of a spec: changed too once its model is there, so the next block has it from the start.</summary>
		static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
		/// <summary>What a shared model (a worn thing's) showed before, to give it back.</summary>
		static readonly Dictionary<int, List<Was>> kept = new Dictionary<int, List<Was>>();
		const string MeshName = "CI_Up/";

		static void Warn(string msg) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrade models] " + msg); }

		public static Spec SpecOf(ExtraUpgrades.Upgrade u, GameObject root) { return u == null || root == null ? null : UpgradeSculptSpecs.Of(u.Name, UpgradeParts.CleanName(root)); }

		/// <summary>It has a whole model of its own (monster gear without one is dressed with parts: MonsterGearParts).</summary>
		public static bool Has(ExtraUpgrades.Upgrade u) { return ModelOf(u) != null; }

		/// <summary>The name of an upgrade's own icon (monsters/Name_i.png), or null.</summary>
		public static string IconOf(ExtraUpgrades.Upgrade u) { return ModelOf(u) == null ? null : UpgradeSculptSpecs.Icon(u.Name); }

		/// <summary>The model an upgrade wears, null when it has none of its own.</summary>
		static string ModelOf(ExtraUpgrades.Upgrade u)
		{
			string key = UpgradeSculptSpecs.All.Keys.FirstOrDefault(k => k == u.Name || k.StartsWith(u.Name + "@", StringComparison.Ordinal));
			return key == null ? null : UpgradeSculptSpecs.Read(key, UpgradeSculptSpecs.All[key]).Model;
		}

		/// <summary>Whether a renderer shows one of these models.</summary>
		public static bool Shows(Renderer r) { Mesh m = MeshOf(r); return m != null && m.name.StartsWith(MeshName, StringComparison.Ordinal); }
		static Mesh MeshOf(Renderer r) { var s = r as SkinnedMeshRenderer; if (s != null) return s.sharedMesh; MeshFilter f = r != null ? r.GetComponent<MeshFilter>() : null; return f != null ? f.sharedMesh : null; }

		/// <summary>A block prefab of an upgrade: how its pieces lie at rest is noted here, before anything moves them.</summary>
		public static void Prefab(GameObject prefab, ExtraUpgrades.Upgrade u) { Spec s = SpecOf(u, prefab); if (s == null) return; Learn(prefab, s); prefabs[s.Key] = prefab; }

		/// <summary>Gives a model of Raft's an upgrade's own look, now or as soon as it is read. False: the upgrade has none (or it can't be read).</summary>
		/// <param name="keep">The model is shared with other items: Restore gives it Raft's look back.</param>
		public static bool Put(GameObject root, ExtraUpgrades.Upgrade u, bool keep = false)
		{
			Spec s = SpecOf(u, root); if (s == null) return false;
			Learn(root, s); waiting.RemoveAll(w => w.Root == root || w.Root == null);
			if (MonsterLooks.Loaded(s.Model) && (!s.Clear || MonsterLooks.Loaded(s.Model + "Clear"))) { Swap(root, s, keep); return true; }
			// (a hand model lies ready long before it is held: its files are read when it is, or when the player carries one)
			waiting.Add(new Wait { Root = root, U = u, S = s, Keep = keep });
			// (what is worn is read as soon as it is put on, also where nobody sees it just now: on yourself)
			if (keep) { MonsterLooks.Want(s.Model, true); if (s.Clear) MonsterLooks.Want(s.Model + "Clear", true); }
			if (!running && DynamicIslands.instance != null) { running = true; DynamicIslands.instance.StartCoroutine(Waiting()); }
			return true;
		}

		/// <summary>What the player carries is read before it is taken in hand or put on.</summary>
		internal static void Fetch(Network_Player me)
		{
			if (me == null || me.Inventory == null) return;
			foreach (ExtraUpgrades.Upgrade f in NewFish.Items.Concat(FishDishes.Items)) if (f.Item != null && !MonsterLooks.Loaded(f.Model) && me.Inventory.GetItemCount(f.Item) > 0) MonsterLooks.Want(f.Model, true);
			foreach (ExtraUpgrades.Upgrade u in ExtraUpgrades.All.Concat(Cosmetics.All).Concat(MonsterGear.Items).Concat(RareOres.Items).Concat(ShopGoods.Items).Concat(DeepGear.Items).Where(x => x.Item != null && (x.Held != null || x.Worn != null || x.Wearing != null))) { string m = ModelOf(u); if (m != null && !MonsterLooks.Loaded(m) && me.Inventory.GetItemCount(u.Item) > 0) MonsterLooks.Want(m, true); }
		}

		/// <summary>For the tests: whether an upgrade's own model is read (or it has none).</summary>
		internal static bool Here(ExtraUpgrades.Upgrade u) { string m = u != null ? ModelOf(u) : null; return m == null || MonsterLooks.Loaded(m); }

		/// <summary>The files of all models.</summary>
		internal static IEnumerable<string> Models() { return UpgradeSculptSpecs.All.Keys.Select(k => { int at = k.IndexOf('@'); return UpgradeSculptSpecs.Of(at < 0 ? k : k.Substring(0, at), at < 0 ? "" : k.Substring(at + 1)); }).Where(s => s != null).SelectMany(s => s.Clear ? new[] { s.Model, s.Model + "Clear" } : new[] { s.Model }).Distinct(); }

		/// <summary>For the tests: reads every model now; what waits for its own (also a hand model nobody holds) shows it after this.</summary>
		internal static IEnumerator ReadAll()
		{
			string[] all = Models().ToArray(); foreach (string m in all) MonsterLooks.Want(m, true);
			float until = Time.realtimeSinceStartup + 60f; while (Time.realtimeSinceStartup < until && all.Any(m => !MonsterLooks.Want(m, true).Ready && !MonsterLooks.Want(m, true).Failed)) yield return null;
			foreach (Wait w in waiting.ToArray()) if (w.Root != null && MonsterLooks.Loaded(w.S.Model) && (!w.S.Clear || MonsterLooks.Loaded(w.S.Model + "Clear"))) { waiting.Remove(w); try { Swap(w.Root, w.S, w.Keep); } catch (Exception e) { Warn(w.U.Display + ": " + e); } }
		}

		static IEnumerator Waiting()
		{
			while (waiting.Count > 0)
			{
				for (int i = waiting.Count - 1; i >= 0; i--)
				{
					Wait w = waiting[i]; if (w.Root == null) { waiting.RemoveAt(i); continue; }
					if (!w.Root.activeInHierarchy && !w.Keep) continue;
					MonsterLooks.Look l = MonsterLooks.Want(w.S.Model, true), c = w.S.Clear ? MonsterLooks.Want(w.S.Model + "Clear", true) : null;
					if (l.Failed) { waiting.RemoveAt(i); Warn(w.U.Display + " keeps Raft's look: its model can't be read"); continue; }
					if (!l.Ready || l.Mesh == null || (c != null && !c.Ready && !c.Failed)) continue;
					waiting.RemoveAt(i);
					try { GameObject pre; if (prefabs.TryGetValue(w.S.Key, out pre) && pre != null) Swap(pre, w.S, false); Swap(w.Root, w.S, w.Keep); }
					catch (Exception e) { Warn(w.U.Display + ": " + e); }
				}
				yield return null;
			}
			running = false;
		}

		/// <summary>Raft's object of a piece: only what shows a model counts (Raft's charger, engine and electric purifier sit in an empty object of the same name).</summary>
		internal static Transform NodeOf(GameObject root, Piece p)
		{
			if (p.Node == ".") return root.transform;
			int n = p.Nth; foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == p.Node && t != root.transform && !UpgradeParts.IsPart(t) && (t.GetComponent<MeshRenderer>() != null || t.GetComponent<SkinnedMeshRenderer>() != null) && n-- == 0) return t;
			// (a placed anchor hangs on the raft, no longer on its block)
			Anchor_Stationary a = root.GetComponentInChildren<Anchor_Stationary>(true); Rigidbody body = a != null ? Traverse.Create(a).Field("anchorBody").GetValue<Rigidbody>() : null;
			if (body != null && !body.transform.IsChildOf(root.transform)) foreach (MeshRenderer r in body.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == p.Node && !UpgradeParts.IsPart(r.transform)) return r.transform;
			return null;
		}

		static void Learn(GameObject root, Spec s)
		{
			for (int i = 0; i < s.Pieces.Length; i++)
			{
				string key = s.Key + "|" + i; if (rest.ContainsKey(key) || bends.ContainsKey(key)) continue;
				Transform t = NodeOf(root, s.Pieces[i]); if (t == null) { Warn(s.Key + ": no " + s.Pieces[i].Node + " in " + root.name); continue; }
				if (s.Pieces[i].Bent) { if (s.Pieces[i].Posed || root.GetComponent<Block>() != null) LearnBend(root, t.GetComponent<SkinnedMeshRenderer>(), key); continue; }
				rest[key] = t.worldToLocalMatrix * root.transform.localToWorldMatrix;
			}
		}

		/// <summary>Where Raft's bones carry the points of a bent mesh while a block stands still, bone by bone: the mesh may lie turned, moved or far bigger in its file (its battery charger, its engine). What is worn or held is sculpted where the mesh has it, except where the list says ~^ (the bow, whose mesh is tiny).</summary>
		static readonly Dictionary<string, Dictionary<string, Matrix4x4>> bends = new Dictionary<string, Dictionary<string, Matrix4x4>>();
		static void LearnBend(GameObject root, SkinnedMeshRenderer k, string key)
		{
			if (k == null || k.sharedMesh == null) return; Matrix4x4[] bind = k.sharedMesh.bindposes; Transform[] bones = k.bones; var at = new Dictionary<string, Matrix4x4>();
			for (int i = 0; i < bones.Length && i < bind.Length; i++) if (bones[i] != null) at[bones[i].name] = root.transform.worldToLocalMatrix * bones[i].localToWorldMatrix * bind[i];
			if (at.Count > 0) bends[key] = at;
		}

		/// <summary>Our points put where that mesh has them, so Raft's bones bring them back to where they were sculpted.</summary>
		static void IntoMesh(Mesh m, MonsterShape s, Transform[] bones, int[] no, Dictionary<string, Matrix4x4> at)
		{
			int n = s.Points.Length; var points = new Vector3[n]; var normals = new Vector3[n]; var tangents = new Vector4[n]; Matrix4x4 one;
			for (int v = 0; v < n; v++)
			{
				Matrix4x4 sum = Matrix4x4.zero; float all = 0f;
				for (int k = 0; k < 4; k++) { float w = s.Weights[4 * v + k]; Transform b = bones[no[s.Bones[4 * v + k]]]; if (w <= 0f || b == null || !at.TryGetValue(b.name, out one)) continue; all += w; for (int e = 0; e < 16; e++) sum[e] += w * one[e]; }
				if (all <= 0f) sum = Matrix4x4.identity; else for (int e = 0; e < 16; e++) sum[e] /= all;
				Matrix4x4 back = sum.inverse; points[v] = back.MultiplyPoint3x4(s.Points[v]); normals[v] = sum.transpose.MultiplyVector(s.Normals[v]).normalized;
				Vector3 a = back.MultiplyVector(new Vector3(s.Tangents[4 * v], s.Tangents[4 * v + 1], s.Tangents[4 * v + 2])).normalized; tangents[v] = new Vector4(a.x, a.y, a.z, s.Tangents[4 * v + 3]);
			}
			m.vertices = points; m.normals = normals; m.tangents = tangents; m.RecalculateBounds();
		}

		/// <summary>For the tests: what was made to follow this mesh of Raft's is made anew.</summary>
		internal static void Refit(Mesh raft) { foreach (string k in meshes.Keys.Where(k => k.EndsWith("|" + raft.GetInstanceID(), StringComparison.Ordinal)).ToArray()) meshes.Remove(k); }

		static void Turn(Mesh m, Matrix4x4 by)
		{
			Vector3[] p = m.vertices, n = m.normals; Vector4[] t = m.tangents;
			for (int i = 0; i < p.Length; i++) { p[i] = by.MultiplyPoint3x4(p[i]); n[i] = by.MultiplyVector(n[i]); Vector3 a = by.MultiplyVector(t[i]); t[i] = new Vector4(a.x, a.y, a.z, t[i].w); }
			m.vertices = p; m.normals = n; m.tangents = t; m.RecalculateBounds();
		}

		static void Swap(GameObject root, Spec s, bool keep)
		{
			MonsterLooks.Look l = MonsterLooks.Want(s.Model, true), c = s.Clear ? MonsterLooks.Want(s.Model + "Clear", true) : null; if (!l.Ready || l.Mesh == null) return;
			var done = new List<Renderer>(); List<Was> was = null; if (keep && !kept.TryGetValue(root.GetInstanceID(), out was)) kept[root.GetInstanceID()] = was = new List<Was>();
			OccupyingComponent placing = root.GetComponentInChildren<OccupyingComponent>(true);
			for (int i = 0; i < s.Pieces.Length; i++)
			{
				Piece p = s.Pieces[i]; Transform t = NodeOf(root, p); if (t == null) continue; string key = s.Key + "|" + i;
				Renderer r = p.Bent ? (Renderer)t.GetComponent<SkinnedMeshRenderer>() : t.GetComponent<MeshRenderer>(); if (r == null) { if (p.Node != ".") Warn(s.Key + ": " + p.Node + " shows nothing"); continue; } // (a head light on yourself is only its light)
				done.Add(r); if (Shows(r)) continue;
				if (was != null) was.Add(new Was { R = r, Mesh = MeshOf(r), Materials = r.sharedMaterials });
				if (p.Bent) { var k = (SkinnedMeshRenderer)r; Mesh m = Bent(l, p, k, key); if (m == null) continue; k.sharedMesh = m; }
				else { Mesh m = Cut(l, p, key); if (m == null) continue; t.GetComponent<MeshFilter>().sharedMesh = m; }
				Dress(r, l.Material, placing);
				if (c != null && c.Ready && c.Mesh != null && !p.Bent && p.Groups.Any(g => g.Joints.Any(j => Array.IndexOf(c.Shape.Joints, j) >= 0))) done.Add(Glass(t, r, Cut(c, p, key + "|clear"), c.Material, root));
				if (!p.Bent && Array.IndexOf(l.Shape.Joints, "lamp1") >= 0) DetectorLamps.On(r, LampsOf(l, s, key, t, r));
			}
			foreach (string h in s.Hide) { Transform t = NodeOf(root, new Piece { Node = h }); Renderer r = t != null ? t.GetComponent<Renderer>() : null; if (r != null) r.forceRenderingOff = true; }
			Foundation(root, l, s); Far(root, done); Block b = root.GetComponent<Block>(); if (b != null && (b.currentColorA != null || b.currentColorB != null)) Wash(b);
		}

		const string Armour = "armour";
		/// <summary>A net is a foundation: Raft keeps two looks of it (plain and reinforced with the hammer) and puts one of them on when it is reinforced and
		/// when a world is loaded or joined, and it may have broken ones for the damage a shark did. All of them are ours, the reinforced one with its steel plates.</summary>
		static void Foundation(GameObject root, MonsterLooks.Look l, Spec s)
		{
			Block_Foundation f = root.GetComponent<Block_Foundation>(); if (f == null || Array.IndexOf(l.Shape.Joints, Armour) < 0) return; Traverse has = Traverse.Create(f); MeshFilter shows = has.Field("meshFilter").GetValue<MeshFilter>(); if (shows == null) return;
			for (int i = 0; i < s.Pieces.Length; i++)
			{
				Piece p = s.Pieces[i]; Transform t = NodeOf(root, p); if (t == null || t != shows.transform) continue; string key = s.Key + "|" + i; Mesh plain = Cut(l, p, key);
				Mesh steel = Cut(l, new Piece { Node = p.Node, Nth = p.Nth, Groups = p.Groups.Select(g => new UpgradeSculptSpecs.Group { Joints = g.Joints.Concat(new[] { Armour }).ToArray(), At = g.At, Turn = g.Turn, Size = g.Size }).ToArray() }, key + "|" + Armour); if (plain == null || steel == null) return;
				has.Field("defaultMesh").SetValue(plain); has.Field("armoredMesh").SetValue(steel); has.Field("defaultMaterial").SetValue(l.Material); has.Field("armoredMaterial").SetValue(l.Material); shows.sharedMesh = f.Reinforced ? steel : plain;
				Block_DamageVisual hurt = root.GetComponentInChildren<Block_DamageVisual>(true); Array looks = hurt != null ? Traverse.Create(hurt).Field("damageConnections").GetValue() as Array : null; if (looks == null || Traverse.Create(hurt).Field("meshFilter").GetValue<MeshFilter>() != shows) return;
				for (int k = 0; k < looks.Length; k++) { object c = looks.GetValue(k); if (c == null) continue; Traverse.Create(c).Field("mesh").SetValue(plain); looks.SetValue(c, k); }
				return;
			}
		}

		/// <summary>Our material on it; where Raft shows it green or red just now (while it is placed), it is what comes after that.</summary>
		static void Dress(Renderer r, Material ours, OccupyingComponent placing)
		{
			Material[] now = r.sharedMaterials; bool coloured = false;
			Array known = placing != null ? Traverse.Create(placing).Field("materialConnections").GetValue() as Array : null;
			for (int i = 0; known != null && i < known.Length; i++)
			{
				var k = (MaterialRendConnection)known.GetValue(i); if (k.renderer != r) continue;
				coloured = k.originalMaterials != null && !k.originalMaterials.SequenceEqual(now); k.originalMaterials = new[] { ours }; known.SetValue(k, i);
			}
			r.sharedMaterials = new[] { coloured && now.Length > 0 ? now[0] : ours };
		}

		static readonly int Main = Shader.PropertyToID("_Color");
		static MaterialPropertyBlock mine;
		/// <summary>A painted block: its (first) colour over our model.</summary>
		internal static void Wash(Block b)
		{
			if (b == null || b.occupyingComponent == null || b.occupyingComponent.renderers == null || b.GetComponent<UpgradeBlock>() == null) return;
			SO_ColorValue paint = b.currentColorA ?? b.currentColorB; if (mine == null) mine = new MaterialPropertyBlock();
			Color c = Color.white; if (paint != null && paint.uniqueColorIndex != 0) { c = Color.Lerp(Color.white, paint.paintColor, 0.8f); c.a = 1f; }
			foreach (Renderer r in b.occupyingComponent.renderers) if (r != null && Shows(r)) { r.GetPropertyBlock(mine); mine.SetColor(Main, c); r.SetPropertyBlock(mine); }
		}

		static Renderer Glass(Transform on, Renderer like, Mesh mesh, Material m, GameObject root)
		{
			var go = new GameObject(UpgradeParts.PartsName) { layer = like.gameObject.layer }; go.transform.SetParent(on, false); ViewLayer.Follow(go, like.transform);
			// (Raft doesn't colour what has this tag while it is placed: clear stays clear)
			try { go.tag = "OccupyingComponentExclude"; } catch (UnityException) { }
			go.AddComponent<MeshFilter>().sharedMesh = mesh; MeshRenderer r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return r;
		}

		/// <summary>A row of lamps ("lamp1", "lamp2"...), each a small model of its own, dark until something lights them.</summary>
		static List<Renderer> LampsOf(MonsterLooks.Look l, Spec s, string key, Transform t, Renderer like)
		{
			var lamps = new List<Renderer>();
			for (int n = 1; Array.IndexOf(l.Shape.Joints, "lamp" + n) >= 0; n++)
			{
				string own = key + "|lamp" + n; rest[own] = rest[key]; Mesh m = Cut(l, new Piece { Node = "lamp" + n, Groups = new[] { new UpgradeSculptSpecs.Group { Joints = new[] { "lamp" + n } } } }, own);
				if (m == null) continue; Renderer r = Glass(t, like, m, l.Material, null); r.enabled = false; lamps.Add(r);
			}
			return lamps;
		}

		/// <summary>From afar Raft shows a simpler model of its own: ours there too.</summary>
		static void Far(GameObject root, List<Renderer> ours)
		{
			foreach (LODGroup g in root.GetComponentsInChildren<LODGroup>(true))
			{
				LOD[] l = g.GetLODs(); if (l.Length < 2 || !l[0].renderers.Any(ours.Contains)) continue; Renderer[] first = l[0].renderers;
				for (int i = 1; i < l.Length; i++) { foreach (Renderer r in l[i].renderers) if (r != null && !first.Contains(r) && !(r is ParticleSystemRenderer)) r.forceRenderingOff = true; l[i].renderers = l[i].renderers.Union(first).ToArray(); }
				g.SetLODs(l);
			}
		}

		/// <summary>A shared model shows what it did before.</summary>
		public static void Restore(GameObject root)
		{
			if (root == null) return; waiting.RemoveAll(w => w.Root == root); List<Was> was; if (!kept.TryGetValue(root.GetInstanceID(), out was)) return; kept.Remove(root.GetInstanceID());
			foreach (Was w in was)
			{
				if (w.R == null) continue; var k = w.R as SkinnedMeshRenderer; if (k != null) k.sharedMesh = w.Mesh; else w.R.GetComponent<MeshFilter>().sharedMesh = w.Mesh; w.R.sharedMaterials = w.Materials;
			}
			foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
		}

		/// <summary>The part of a model that hangs on some of its joints, in the space of Raft's object that shows it. Made once.</summary>
		static Mesh Cut(MonsterLooks.Look l, Piece p, string key)
		{
			Mesh had; if (meshes.TryGetValue(key, out had) && had != null) return had; Matrix4x4 to; if (!rest.TryGetValue(key.Replace("|clear", "").Replace("|" + Armour, ""), out to)) return null;
			MonsterShape s = l.Shape; bool flip = to.determinant < 0f; var tris = new List<int>(); var points = new List<Vector3>(); var normals = new List<Vector3>(); var tangents = new List<Vector4>(); var uv = new List<Vector2>();
			foreach (UpgradeSculptSpecs.Group g in p.Groups)
			{
				var on = new HashSet<int>(g.Joints.Select(j => Array.IndexOf(s.Joints, j))); if (on.Contains(-1) && !key.EndsWith("|clear", StringComparison.Ordinal)) Warn(l.Name + " has no joint " + string.Join(", ", g.Joints.Where(j => Array.IndexOf(s.Joints, j) < 0).ToArray()));
				Matrix4x4 at = to * Matrix4x4.TRS(new Vector3(g.At[0], g.At[1], g.At[2]), Quaternion.Euler(g.Turn[0], g.Turn[1], g.Turn[2]), Vector3.one * g.Size), nt = at.inverse.transpose; var no = new Dictionary<int, int>();
				for (int t = 0; t < s.Triangles.Length; t += 3)
				{
					if (!on.Contains(Most(s, s.Triangles[t]))) continue;
					for (int k = 0; k < 3; k++)
					{
						int v = s.Triangles[t + (flip ? 2 - k : k)], n;
						if (!no.TryGetValue(v, out n))
						{
							no[v] = n = points.Count; points.Add(at.MultiplyPoint3x4(s.Points[v])); normals.Add(nt.MultiplyVector(s.Normals[v]).normalized); uv.Add(new Vector2(s.Uv[2 * v], s.Uv[2 * v + 1]));
							Vector3 a = at.MultiplyVector(new Vector3(s.Tangents[4 * v], s.Tangents[4 * v + 1], s.Tangents[4 * v + 2])).normalized; tangents.Add(new Vector4(a.x, a.y, a.z, flip ? -s.Tangents[4 * v + 3] : s.Tangents[4 * v + 3]));
						}
						tris.Add(n);
					}
				}
			}
			var m = new Mesh { name = MeshName + l.Name + "/" + p.Node, hideFlags = HideFlags.DontUnloadUnusedAsset }; m.SetVertices(points); m.SetNormals(normals); m.SetTangents(tangents); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateBounds(); meshes[key] = m; return m;
		}

		/// <summary>The joint a point hangs on most.</summary>
		static int Most(MonsterShape s, int v) { int best = 0; for (int k = 1; k < 4; k++) if (s.Weights[4 * v + k] > s.Weights[4 * v + best]) best = k; return s.Bones[4 * v + best]; }

		/// <summary>A whole model that follows the bones of one Raft bends: our joints carry their names. (The hand model and the one others see may number them differently: a mesh for each.)</summary>
		static Mesh Bent(MonsterLooks.Look l, Piece p, SkinnedMeshRenderer on, string key)
		{
			Dictionary<string, Matrix4x4> at; bends.TryGetValue(key, out at); if (on.sharedMesh == null) return null; key += "|" + on.sharedMesh.GetInstanceID(); Mesh m; if (meshes.TryGetValue(key, out m) && m != null) return m;
			MonsterShape s = l.Shape; Transform[] bones = on.bones; int[] no = s.Joints.Select(j => Array.FindIndex(bones, b => b != null && b.name == j)).ToArray(); int any = no.FirstOrDefault(x => x >= 0);
			for (int i = 0; i < no.Length; i++) if (no[i] < 0) { if (s.Joints[i] != "root") Warn(l.Name + ": Raft's " + on.name + " has no bone " + s.Joints[i]); int up = s.Parents[i]; no[i] = up >= 0 && up < i ? no[up] : any; }
			m = UnityEngine.Object.Instantiate(l.Mesh); m.name = MeshName + l.Name + "/" + on.name; m.hideFlags = HideFlags.DontUnloadUnusedAsset; var w = new BoneWeight[s.Points.Length];
			for (int v = 0; v < w.Length; v++) w[v] = new BoneWeight { boneIndex0 = no[s.Bones[4 * v]], boneIndex1 = no[s.Bones[4 * v + 1]], boneIndex2 = no[s.Bones[4 * v + 2]], boneIndex3 = no[s.Bones[4 * v + 3]], weight0 = s.Weights[4 * v], weight1 = s.Weights[4 * v + 1], weight2 = s.Weights[4 * v + 2], weight3 = s.Weights[4 * v + 3] };
			m.boneWeights = w; m.bindposes = on.sharedMesh.bindposes; if (at != null) IntoMesh(m, s, bones, no, at);
			// (some of Raft's clothes lie on their back in their own space)
			if (at == null && p.Groups.Length > 0 && p.Groups[0].Turn.Any(x => x != 0f)) { float[] q = p.Groups[0].Turn, o = p.Groups[0].At; Turn(m, Matrix4x4.TRS(new Vector3(o[0], o[1], o[2]), Quaternion.Euler(q[0], q[1], q[2]), Vector3.one)); }
			// (and each character has clothes of its own)
			if (at == null) UpgradeSculptBodies.Fit(l.Name, m, s, bones, no, on.sharedMesh);
			if (p.Groups.Length > 0) { var mine = new HashSet<int>(p.Groups.SelectMany(g => g.Joints).Select(j => Array.IndexOf(s.Joints, j))); var tris = new List<int>(); for (int t = 0; t < s.Triangles.Length; t += 3) if (mine.Contains(Most(s, s.Triangles[t]))) { tris.Add(s.Triangles[t]); tris.Add(s.Triangles[t + 1]); tris.Add(s.Triangles[t + 2]); } m.SetTriangles(tris, 0); }
			meshes[key] = m; return m;
		}
	}

	/// <summary>The deep detector's lamps: as many are lit as Raft lights on its own detector (it tells its shader so on the lamp picture; ours reads that).</summary>
	public sealed class DetectorLamps : MonoBehaviour
	{
		static readonly int Lights = Shader.PropertyToID("_Lights"); static float[] steps; static MaterialPropertyBlock block;
		// (kept when Raft copies the model)
		[SerializeField] Renderer from; [SerializeField] Renderer host; [SerializeField] Renderer[] lamps; int lit = -1;
		/// <summary>How many are lit now.</summary>
		public int Lit { get { return Math.Max(0, lit); } }
		internal static void On(Renderer host, List<Renderer> lamps)
		{
			if (lamps.Count == 0) return; if (steps == null) steps = Traverse.Create(typeof(MetalDetector)).Field("lampThresholds").GetValue<float[]>() ?? new float[0];
			var d = host.gameObject.AddComponent<DetectorLamps>(); d.host = host; d.lamps = lamps.ToArray(); MetalDetector raft = host.GetComponentInParent<MetalDetector>(); Renderer own = raft != null ? Traverse.Create(raft).Field("lampRenderer").GetValue<MeshRenderer>() : null; d.from = own != null ? own : host;
		}
		void LateUpdate()
		{
			if (from == null || host == null || lamps == null) return; if (steps == null) steps = Traverse.Create(typeof(MetalDetector)).Field("lampThresholds").GetValue<float[]>() ?? new float[0]; if (block == null) block = new MaterialPropertyBlock(); from.GetPropertyBlock(block); float v = block.GetFloat(Lights); int n = 0; for (int i = 0; i < steps.Length; i++) if (v >= steps[i] - 0.0001f) n = i;
			bool seen = host.enabled && !host.forceRenderingOff; int layer = host.gameObject.layer; lit = n;
			for (int i = 0; i < lamps.Length; i++) { Renderer r = lamps[i]; if (r == null) continue; bool on = seen && i < n; if (r.enabled != on) r.enabled = on; if (r.gameObject.layer != layer) r.gameObject.layer = layer; }
		}
	}

	/// <summary>Raft picks a grass plot's mesh by the plots beside it, each time one of them comes or goes: ours is put back.</summary>
	[HarmonyPatch(typeof(BitmaskTile), "AssignMeshesFromConnection")]
	static class UpgradeSculptTilePatch
	{
		static void Postfix(BitmaskTile __instance)
		{
			UpgradeBlock b = __instance != null ? __instance.GetComponentInParent<UpgradeBlock>() : null; if (b == null || b.Upgrade == null) return;
			try { UpgradeSculpts.Put(b.gameObject, b.Upgrade); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrade models] Tile: " + e.Message); }
		}
	}

	/// <summary>Raft's paint has a material of its own that only its own models wear: on ours the brush's colour lies over the whole thing.</summary>
	[HarmonyPatch(typeof(Block), "SetInstanceColorAndPattern")]
	static class UpgradeSculptPaintPatch
	{
		static void Postfix(Block __instance)
		{
			try { UpgradeSculpts.Wash(__instance); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [upgrade models] Paint: " + e.Message); }
		}
	}
}
