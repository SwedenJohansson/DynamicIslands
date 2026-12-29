using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DynamicIslands.Editor;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands
{
	/// <summary>
	/// Dev tools for the extra upgrades' own 3D parts (UpgradeParts): CIUpgradeGeometry writes the exact shape of each
	/// upgrade's base models to files, to design the part lists outside Raft; CIUpgradeParts checks every upgrade's parts
	/// (or tries out a list from a file).
	/// </summary>
	public static partial class DevTests
	{
		/// <summary>The models an upgrade's parts go on, as Raft has them (the base item's): block prefabs, the hand model, the
		/// worn models, the battery in a machine's slot.</summary>
		static List<KeyValuePair<string, GameObject>> UpModels(ExtraUpgrades.Upgrade u)
		{
			var list = new List<KeyValuePair<string, GameObject>>();
			Network_Player player = RAPI.GetLocalPlayer();
			if (u.Name == ExtraUpgrades.LargeBatteryName)
			{
				foreach (Item_Base i in ItemManager.GetAllItems().Where(x => x != null && x.settings_buildable != null))
				{
					Block[] p = null;
					try { p = i.settings_buildable.GetBlockPrefabs(); } catch { }
					if (p == null) continue;
					foreach (Battery b in p.Where(x => x != null).SelectMany(x => x.GetComponentsInChildren<Battery>(true)))
					{
						if (b.itemEnabler == null) continue;
						ItemModelConnection c = (b.itemEnabler.GetObjectConnections() ?? new ItemModelConnection[0]).FirstOrDefault(x => x != null && x.item != null && x.model != null && x.item.UniqueName == "Battery");
						if (c != null) { list.Add(new KeyValuePair<string, GameObject>("battery", c.model)); return list; }
					}
				}
				return list;
			}
			if (u.Held != null)
			{
				var c = player != null ? player.GetComponentInChildren<UseItemController>(true) : null;
				var dict = c != null ? Traverse.Create(c).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>() : null;
				ItemConnection k;
				if (dict != null && dict.TryGetValue(u.BaseName, out k) && k != null && k.obj != null) list.Add(new KeyValuePair<string, GameObject>("held", k.obj));
			}
			else if (u.Worn != null || u.Wearing != null)
			{
				Equipment e = player != null ? UsEquipment(player, u.Base) : null;
				if (e == null) return list;
				UsInitEquipment(player, e);
				foreach (string f in new[] { "remoteModel", "localModel" })
				{
					Transform m = Traverse.Create(e).Field(f).GetValue<Transform>();
					if (m != null) list.Add(new KeyValuePair<string, GameObject>(f, m.gameObject));
				}
			}
			else if (u.Base.settings_buildable != null)
				foreach (Block b in u.Base.settings_buildable.GetBlockPrefabs() ?? new Block[0])
					if (b != null) list.Add(new KeyValuePair<string, GameObject>("block", b.gameObject));
			return list;
		}

		/// <summary>How many objects with an upgrade's own 3D parts a model has (drawn, with triangles).</summary>
		static int UpPartCount(GameObject root)
		{
			if (root == null) return 0;
			return root.GetComponentsInChildren<Renderer>(true).Count(r => (UpgradeParts.IsPart(r) || UpgradeSculpts.Shows(r)) && r.enabled && r.sharedMaterials.Length > 0 && r.sharedMaterials.All(m => m != null)
				&& (r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : r.GetComponent<MeshFilter>().sharedMesh) != null);
		}

		static int UpPartColliders(GameObject root)
		{
			return root.GetComponentsInChildren<Transform>(true).Where(t => t.name == UpgradeParts.PartsName).Sum(t => t.GetComponentsInChildren<Collider>(true).Length);
		}

		/// <summary>A hand-held upgrade's own model has 3D parts and its base's has none; a worn one's model has them while the
		/// upgrade is worn and not after (the model is shared with the base).</summary>
		static bool UpHandParts(ExtraUpgrades.Upgrade u, Network_Player player, out string what)
		{
			if (u.Held != null)
			{
				GameObject a, b;
				if (!GearHand(u, player, out a, out b)) { what = "3D parts: no hand model of its own"; return false; }
				what = "3D parts of its own in the hand (" + UpPartCount(a) + "), on Raft's " + UpPartCount(b);
				return UpPartCount(a) > 0 && UpPartCount(b) == 0 && UpPartColliders(a) == 0;
			}
			Equipment e, basis;
			if (!GearWorn(u, player, out e, out basis)) { what = "3D parts: no equipment of its own"; return false; }
			UsInitEquipment(player, e);
			int models = 0, on = 0, off = 0;
			var tr = new[] { "localModel", "remoteModel" }.Select(f => Traverse.Create(e).Field(f).GetValue<Transform>()).Where(t => t != null && t.GetComponentInChildren<Renderer>(true) != null).Distinct().ToList();
			ExtraUpgrades.WornChanged(e, true);
			foreach (Transform t in tr) { models++; if (UpPartCount(t.gameObject) > 0) on++; }
			ExtraUpgrades.WornChanged(e, false);
			foreach (Transform t in tr) if (UpPartCount(t.gameObject) > 0) off++;
			what = "3D parts of its own on " + on + " of its " + models + " worn models, on " + off + " after taking it off";
			return models > 0 && on == models && off == 0;
		}

		[ConsoleCommand(name: "CIUpgradeGeometry", docs: "Dev, world: writes the shape of every upgrade's base models (block prefabs, hand and worn models, the battery) to geo\\<Name>__<n>_<model>.txt with their textures, to design the upgrades' own parts (UpgradePartsSpecs) outside Raft. CIUpgradeGeometry [name filter]")]
		public static void UpgradeGeometryCommand(string[] args)
		{
			string filter = args != null && args.Length > 0 ? string.Join(" ", args) : null;
			string dir = Path.Combine(DynamicIslands.assetpath, "geo");
			Directory.CreateDirectory(dir);
			int files = 0, bad = 0;
			foreach (ExtraUpgrades.Upgrade u in ExtraUpgrades.All.Concat(Cosmetics.All).Concat(MonsterGear.Items.Where(x => x.Worn != null)).Distinct().Where(x => x.Item != null && x.Base != null && UsMatch(x, filter)))
			{
				int i = 0;
				List<KeyValuePair<string, GameObject>> models;
				try { models = UpModels(u); } catch (Exception e) { bad++; Log("  " + u.Name + ": " + e.Message); continue; }
				if (models.Count == 0) { bad++; Log("  " + u.Name + ": no model found"); }
				foreach (var kv in models)
				{
					try
					{
						File.WriteAllText(Path.Combine(dir, UsName(u) + "__" + (i++) + "_" + kv.Key + "_" + UpgradeParts.CleanName(kv.Value).Replace(' ', '-') + ".txt"), UpDump(u, kv.Value, dir));
						files++;
					}
					catch (Exception e) { bad++; Log("  " + u.Name + " " + kv.Value.name + ": " + e); }
				}
			}
			// (the six characters, for what is worn)
			if (filter == null) foreach (CharacterModelModifications c in Resources.FindObjectsOfTypeAll<CharacterModelModifications>().Where(x => x != null && !x.gameObject.scene.IsValid()).GroupBy(x => x.name).Select(g => g.First()))
				try { File.WriteAllText(Path.Combine(dir, "Body_" + UpgradeParts.CleanName(c.gameObject).Replace(' ', '-') + ".txt"), UpDump(null, c.gameObject, dir)); files++; } catch (Exception e) { bad++; Log("  body " + c.name + ": " + e.Message); }
			if (bad == 0 && files > 0) Log("PASS: upgrade geometry (" + files + " files in " + dir + ")"); else Fail("upgrade geometry: " + bad + " failed, " + files + " files");
		}

		static string UpF(float f) { return f.ToString("0.#####", CultureInfo.InvariantCulture); }

		static string UpDump(ExtraUpgrades.Upgrade u, GameObject root, string dir)
		{
			var s = new StringBuilder();
			s.AppendLine("root " + root.name + " | scale " + root.transform.lossyScale.ToString("F4"));
			if (u != null) s.AppendLine("tint " + UpF(u.Tint.r) + " " + UpF(u.Tint.g) + " " + UpF(u.Tint.b) + " shine " + UpF(u.ShineColor.r) + " " + UpF(u.ShineColor.g) + " " + UpF(u.ShineColor.b));
			foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
			{
				bool shown = true;
				for (Transform p = t; p != null && p != root.transform; p = p.parent) if (!p.gameObject.activeSelf) shown = false;
				Renderer r = t.GetComponent<Renderer>();
				Vector3 at = root.transform.InverseTransformPoint(t.position);
				s.AppendLine("node " + (t == root.transform ? "." : t.name) + " | parent " + (t == root.transform || t.parent == root.transform ? "." : t.parent.name) + " | at " + UpF(at.x) + "," + UpF(at.y) + "," + UpF(at.z) + (r != null ? " | own " + UpF(t.localPosition.x) + "," + UpF(t.localPosition.y) + "," + UpF(t.localPosition.z) + "/" + UpF(t.localEulerAngles.x) + "," + UpF(t.localEulerAngles.y) + "," + UpF(t.localEulerAngles.z) + "/" + UpF(t.lossyScale.x) + "," + UpF(t.lossyScale.y) + "," + UpF(t.lossyScale.z) : "") + (shown ? "" : " | hidden") + (r != null ? " | " + r.GetType().Name + (r.enabled ? "" : " off") : "") + (t.GetComponent<Animator>() != null || t.GetComponent<Animation>() != null ? " | animated" : ""));
				SkinnedMeshRenderer sk = r as SkinnedMeshRenderer;
				MeshFilter mf = r is MeshRenderer ? t.GetComponent<MeshFilter>() : null;
				Mesh m = sk != null ? sk.sharedMesh : mf != null ? mf.sharedMesh : null;
				if (m == null) continue;
				Vector3[] v; Vector2[] uv; int[] tr, bw;
				UpRead(m, out v, out uv, out tr, out bw);
				// (a bending model stays in its own space: its parts are placed there too)
				Matrix4x4 to = sk != null ? Matrix4x4.identity : root.transform.worldToLocalMatrix * t.localToWorldMatrix;
				Material mat = r.sharedMaterial;
				Texture tex = mat != null ? mat.mainTexture : null;
				string texName = tex != null ? UpTexture(tex, dir) : "-";
				s.AppendLine("mesh " + m.name + " | verts " + v.Length + " | readable " + m.isReadable + " | tex " + texName + " | mat " + (mat != null ? mat.name + " / " + mat.shader.name : "-"));
				s.AppendLine("matrix " + string.Join(" ", Enumerable.Range(0, 12).Select(i => to[i / 4, i % 4].ToString("G7", CultureInfo.InvariantCulture)).ToArray()));
				if (sk != null)
				{
					s.AppendLine("bones " + string.Join(",", sk.bones.Select(b => b != null ? b.name : "?").ToArray()));
					Matrix4x4[] bp = m.bindposes;
					for (int i = 0; i < bp.Length && i < sk.bones.Length; i++) { Vector3 b = bp[i].inverse.MultiplyPoint3x4(Vector3.zero); s.AppendLine("b " + i + " " + UpF(b.x) + " " + UpF(b.y) + " " + UpF(b.z)); }
				}
				for (int i = 0; i < v.Length; i++)
				{
					Vector3 p = to.MultiplyPoint3x4(v[i]);
					Vector2 q = uv.Length > i ? uv[i] : Vector2.zero;
					s.Append("v ").Append(UpF(p.x)).Append(' ').Append(UpF(p.y)).Append(' ').Append(UpF(p.z)).Append(' ').Append(UpF(q.x)).Append(' ').Append(UpF(q.y));
					if (sk != null && bw.Length > i) s.Append(' ').Append(bw[i]);
					s.Append('\n');
				}
				for (int i = 0; i + 2 < tr.Length; i += 3) s.Append("f ").Append(tr[i]).Append(' ').Append(tr[i + 1]).Append(' ').Append(tr[i + 2]).Append('\n');
			}
			return s.ToString();
		}

		[ConsoleCommand(name: "CIUpgradeTableTree", docs: "Dev, world: writes the research menu's objects (names, places, sizes, texts) to geo\\menu.txt")]
		public static void UpgradeTableTreeCommand()
		{
			var inv = ComponentManager<Inventory_ResearchTable>.Value;
			if (inv == null) { Fail("upgrade table tree: no research menu"); return; }
			var s = new StringBuilder();
			Transform top = inv.transform;
			while (top.parent != null && top.parent.GetComponent<Canvas>() == null) top = top.parent;
			Action<Transform, int> walk = null;
			walk = (t, d) =>
			{
				var rt = t as RectTransform; var tx = t.GetComponent<UnityEngine.UI.Text>();
				s.AppendLine(new string(' ', d * 2) + t.name + (t.gameObject.activeSelf ? "" : " [off]") + (rt != null ? " at " + rt.anchoredPosition.ToString("F0") + " size " + rt.rect.size.ToString("F0") + " world " + rt.position.ToString("F0") : "")
					+ (tx != null ? " text '" + tx.text + "' font " + tx.fontSize + (tx.resizeTextForBestFit ? " best " + tx.resizeTextMinSize + "-" + tx.resizeTextMaxSize : "") + " overflow " + tx.horizontalOverflow + "/" + tx.verticalOverflow : "") + " {" + string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform) && !(c is CanvasRenderer)).Select(c => c.GetType().Name).ToArray()) + "}");
				int k = 0;
				foreach (Transform c in t) { if (k++ > 7 && (t.name.Contains("ontent") || t.childCount > 30)) { s.AppendLine(new string(' ', d * 2 + 2) + "... " + t.childCount); break; } walk(c, d + 1); }
			};
			walk(inv.transform, 0);
			s.AppendLine("==== the whole menu");
			walk(top, 0);
			string dir = Path.Combine(DynamicIslands.assetpath, "geo");
			Directory.CreateDirectory(dir);
			File.WriteAllText(Path.Combine(dir, "menu.txt"), s.ToString());
			Log("PASS: upgrade table tree (" + s.Length + " characters)");
		}

		static readonly Dictionary<int, string> upTextures = new Dictionary<int, string>();
		static string UpTexture(Texture tex, string dir)
		{
			string name;
			if (upTextures.TryGetValue(tex.GetInstanceID(), out name)) return name;
			name = "tex_" + new string(tex.name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray()) + ".png";
			int w = Mathf.Min(256, tex.width), h = Mathf.Min(256, tex.height);
			RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), was = RenderTexture.active;
			Graphics.Blit(tex, rt);
			RenderTexture.active = rt;
			var copy = new Texture2D(w, h, TextureFormat.RGB24, false);
			copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
			copy.Apply();
			RenderTexture.active = was;
			RenderTexture.ReleaseTemporary(rt);
			File.WriteAllBytes(Path.Combine(dir, name), copy.EncodeToPNG());
			UnityEngine.Object.Destroy(copy);
			upTextures[tex.GetInstanceID()] = name;
			return name;
		}

		/// <summary>A graphics buffer's bytes. In one go, a model that doesn't bend came back as zeros over 16 KB: piece by piece and
		/// Unity's other way are tried then, but so far neither has given such a model (such shapes are measured from photos).</summary>
		static byte[] UpFetch(GraphicsBuffer b)
		{
			var d = new byte[b.stride * b.count];
			b.GetData(d);
			if (d.Any(x => x != 0)) return d;
			int step = Mathf.Max(1, 8192 / b.stride) * b.stride;
			try { for (int at = 0; at < d.Length; at += step) b.GetData(d, at, at, Mathf.Min(step, d.Length - at)); }
			catch (Exception e) { Log("  (piece by piece: " + e.Message + ")"); }
			if (d.Any(x => x != 0)) { Log("  (fetched piece by piece: " + d.Length + " bytes)"); return d; }
			try
			{
				AsyncGPUReadbackRequest q = AsyncGPUReadback.Request(b);
				q.WaitForCompletion();
				if (!q.hasError) q.GetData<byte>().CopyTo(d);
				Log("  (fetched by readback: " + d.Length + " bytes, " + (q.hasError ? "error" : d.Any(x => x != 0) ? "fine" : "zeros") + ")");
			}
			catch (Exception e) { Log("  (by readback: " + e.Message + ")"); }
			return d;
		}

		/// <summary>A mesh's points, texture places, triangles and (bending ones) first bones: also of the ones Raft keeps only
		/// on the graphics card, as most are - their buffers fetched back and read byte by byte (put into a new Mesh, everything
		/// over 16 KB came out as zeros).</summary>
		static void UpRead(Mesh m, out Vector3[] v, out Vector2[] uv, out int[] tris, out int[] bones)
		{
			if (m.isReadable)
			{
				v = m.vertices; uv = m.uv; bones = m.boneWeights.Select(b => b.boneIndex0).ToArray();
				tris = Enumerable.Range(0, m.subMeshCount).Where(k => m.GetTopology(k) == MeshTopology.Triangles).SelectMany(k => m.GetTriangles(k)).ToArray();
				return;
			}
			var data = new byte[m.vertexBufferCount][]; var stride = new int[m.vertexBufferCount];
			for (int k = 0; k < data.Length; k++)
				using (GraphicsBuffer b = m.GetVertexBuffer(k)) { stride[k] = b.stride; data[k] = UpFetch(b); }
			// (a mesh never drawn may not be on the card yet: drawn once into nothing, then asked again)
			if (data.All(d => d.All(x => x == 0)))
			{
				RenderTexture was = RenderTexture.active, rt = RenderTexture.GetTemporary(16, 16, 16); RenderTexture.active = rt; var paint = new Material(Shader.Find("Hidden/Internal-Colored")); paint.SetPass(0); for (int k = 0; k < m.subMeshCount; k++) Graphics.DrawMeshNow(m, Matrix4x4.identity, k);
				GL.Flush(); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.DestroyImmediate(paint);
				for (int k = 0; k < data.Length; k++) using (GraphicsBuffer b = m.GetVertexBuffer(k)) data[k] = UpFetch(b);
				Log("  (" + m.name + " drawn once: " + (data.Any(d => d.Any(x => x != 0)) ? "now there" : "still nothing") + ")");
			}
			int n = m.vertexCount;
			Func<VertexAttribute, int, float[]> read = (a, want) =>
			{
				if (!m.HasVertexAttribute(a)) return null;
				int st = m.GetVertexAttributeStream(a), off = m.GetVertexAttributeOffset(a), dim = Mathf.Min(want, m.GetVertexAttributeDimension(a));
				VertexAttributeFormat f = m.GetVertexAttributeFormat(a);
				var o = new float[n * want];
				for (int i = 0; i < n; i++)
					for (int d = 0; d < dim; d++)
					{
						int at = i * stride[st] + off;
						o[i * want + d] = f == VertexAttributeFormat.Float32 ? BitConverter.ToSingle(data[st], at + 4 * d)
							: f == VertexAttributeFormat.Float16 ? Mathf.HalfToFloat(BitConverter.ToUInt16(data[st], at + 2 * d))
							: f == VertexAttributeFormat.UInt32 || f == VertexAttributeFormat.SInt32 ? BitConverter.ToInt32(data[st], at + 4 * d)
							: f == VertexAttributeFormat.UInt16 || f == VertexAttributeFormat.SInt16 ? BitConverter.ToUInt16(data[st], at + 2 * d) : data[st][at + d];
					}
				return o;
			};
			float[] p = read(VertexAttribute.Position, 3), t = read(VertexAttribute.TexCoord0, 2), bi = read(VertexAttribute.BlendIndices, 1);
			v = Enumerable.Range(0, n).Select(i => new Vector3(p[3 * i], p[3 * i + 1], p[3 * i + 2])).ToArray();
			uv = t == null ? new Vector2[0] : Enumerable.Range(0, n).Select(i => new Vector2(t[2 * i], t[2 * i + 1])).ToArray();
			bones = bi == null ? new int[0] : bi.Select(x => (int)x).ToArray();
			var tr = new List<int>();
			using (GraphicsBuffer b = m.GetIndexBuffer())
			{
				byte[] d = UpFetch(b);
				for (int k = 0; k < m.subMeshCount; k++)
				{
					SubMeshDescriptor sm = m.GetSubMesh(k);
					if (sm.topology == MeshTopology.Triangles)
						for (int i = sm.indexStart; i < sm.indexStart + sm.indexCount; i++) tr.Add(sm.baseVertex + (b.stride == 2 ? BitConverter.ToUInt16(d, 2 * i) : BitConverter.ToInt32(d, 4 * i)));
				}
			}
			tris = tr.ToArray();
		}

		/// <summary>On this computer: every player in the world (this one and the others) has every hand-held upgrade's model
		/// with its parts, and a fingerprint of all part meshes to compare between the computers.</summary>
		static void UpPlayersCheck()
		{
			bool ok = true;
			List<ExtraUpgrades.Upgrade> held = ExtraUpgrades.Registered.Where(u => u.Held != null).ToList();
			Network_Player[] all = UnityEngine.Object.FindObjectsOfType<Network_Player>();
			foreach (Network_Player p in all)
			{
				string[] without = held.Where(u => { GameObject a, b; return !GearHand(u, p, out a, out b) || UpPartCount(a) == 0 || UpPartCount(b) != 0; }).Select(u => u.Name).ToArray();
				Check(ref ok, without.Length == 0, (p.IsLocalPlayer ? "this player" : "another player") + ": " + (held.Count - without.Length) + " of " + held.Count + " hand-held upgrades with their parts" + (without.Length > 0 ? ", not " + string.Join(", ", without) : ""));
			}
			uint print = 2166136261;
			foreach (var kv in UpgradePartsSpecs.All.OrderBy(k => k.Key, StringComparer.Ordinal))
				foreach (UpgradePartsMesh.Group g in UpgradePartsMesh.Make(kv.Value).Groups)
					foreach (Vector3 v in g.V) { print = (print ^ (uint)Mathf.RoundToInt(v.x * 1000f)) * 16777619; print = (print ^ (uint)Mathf.RoundToInt(v.y * 1000f)) * 16777619; print = (print ^ (uint)Mathf.RoundToInt(v.z * 1000f)) * 16777619; }
			if (ok) Log("PASS: upgrade parts of " + all.Length + " player(s), fingerprint " + print.ToString("X8")); else Fail("upgrade parts of the players");
		}

		[ConsoleCommand(name: "CIUpgradeParts", docs: "Dev, world or menu: every upgrade (and the upgrade table) has a list of its own 3D parts, every list makes triangles in known materials, and no two upgrades have the same list. 'CIUpgradeParts file <path>': tries out the lists of a text file instead (a line '= Name' or '= Name@model', then its parts), 'CIUpgradeParts file' without a path: back to the mod's own. 'CIUpgradeParts players' (both computers): every player's hand-held upgrades have their parts, and a fingerprint of all parts to compare")]
		public static void UpgradePartsCommand(string[] args)
		{
			if (args != null && args.Length > 0 && args[0] == "file")
			{
				UpgradeParts.Tried.Clear();
				if (args.Length > 1)
				{
					string name = null; var sb = new StringBuilder();
					foreach (string line in File.ReadAllLines(string.Join(" ", args.Skip(1).ToArray())).Concat(new[] { "= " }))
					{
						if (!line.StartsWith("= ")) { sb.Append(line).Append('\n'); continue; }
						if (name != null) UpgradeParts.Tried[name] = sb.ToString();
						name = line.Substring(2).Trim(); sb.Length = 0;
					}
				}
				Log("PASS: upgrade parts tried out: " + UpgradeParts.Tried.Count + " list(s)");
				return;
			}
			if (args != null && args.Length > 0 && args[0] == "players") { UpPlayersCheck(); return; }
			bool ok = true;
			var seen = new Dictionary<string, string>();
			int shapes = 0, tris = 0, lists = 0;
			foreach (ExtraUpgrades.Upgrade u in ExtraUpgrades.All)
			{
				var keys = UpgradePartsSpecs.All.Keys.Where(k => k == u.Name || k.StartsWith(u.Name + "@")).ToList();
				if (keys.Count == 0) { Check(ref ok, false, u.Display + ": no part list"); continue; }
				foreach (string k in keys)
				{
					try
					{
						UpgradePartsMesh m = UpgradePartsMesh.Make(UpgradePartsSpecs.All[k]);
						int t = m.Groups.Sum(g => g.Tris.Sum(x => x.Count)) / 3;
						lists++; shapes += m.Shapes; tris += t;
						string[] unknown = m.Groups.SelectMany(g => g.Mats).Where(x => !UpgradePartsSpecs.Materials.ContainsKey(x)).Distinct().ToArray();
						bool sound = m.Groups.All(g => g.V.All(v => !float.IsNaN(v.x + v.y + v.z)) && g.N.All(n => Mathf.Abs(n.magnitude - 1f) < 0.01f));
						if (m.Shapes < 3 || t < 12 || t > 12000 || unknown.Length > 0 || !sound) Check(ref ok, false, k + ": " + m.Shapes + " shapes, " + t + " triangles" + (unknown.Length > 0 ? ", unknown material " + string.Join(", ", unknown) : "") + (sound ? "" : ", broken points"));
					}
					catch (Exception e) { Check(ref ok, false, k + ": " + e.Message); }
					string other;
					if (seen.TryGetValue(UpgradePartsSpecs.All[k], out other) && !other.StartsWith(u.Name)) Check(ref ok, false, k + ": the same parts as " + other);
					seen[UpgradePartsSpecs.All[k]] = k;
				}
			}
			string[] lost = UpgradePartsSpecs.All.Keys.Where(k => !ExtraUpgrades.All.Any(u => k == u.Name || k.StartsWith(u.Name + "@"))).ToArray();
			Check(ref ok, lost.Length == 0, "every part list belongs to an upgrade" + (lost.Length > 0 ? ": not " + string.Join(", ", lost) : ""));
			if (ok) Log("PASS: upgrade parts (" + lists + " lists for " + ExtraUpgrades.All.Count + " upgrades, " + shapes + " shapes, " + tris + " triangles)"); else Fail("upgrade parts");
		}
	}
}
