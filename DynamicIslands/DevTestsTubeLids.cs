using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>Dev test (2027-01-02): CITubeLids - Raft's open tubes (the concrete footing RT_GroundPillar, ice pillars, beams) are closed at their ends (TubeLids).</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CITubeLids", docs: "Dev, a world (host) or the editor: the open tubes of Raft's (concrete footing plain, stretched, painted, hanging and lying; ice pillars, beams, mirror housing...) have closed ends: a ray at each end meets a face that looks out, with the tube's levels of detail, tint and material; one can stand on the footing. Pictures shot_lids_*.png (not with 'nopics').")]
		public static void TubeLidsCommand(string[] args) { StartTest(TubeLidsRoutine(args != null && args.Contains("nopics"))); }

		static IEnumerator TubeLidsRoutine(bool nopics)
		{
			bool editor = DynamicIslands.InEditor();
			if (editor) yield return WaitForEditor(false);
			else if (!LoadSceneManager.IsGameSceneLoaded) { Fail("tube lids: in a world or the editor"); yield break; }
			const string pillar = "RT_GroundPillar";
			yield return PlaceableCatalog.EnsureBuilt();
			yield return PlaceableCatalog.EnsureLoaded(TubeLids.Pieces.Concat(new[] { "RT_GroundPillarCap" }).ToList());
			bool ok = true;
			const float ground = 8f;
			var red = new Dictionary<string, string> { { ObjectProps.TintColor, "#FF3020" }, { ObjectProps.TintAmount, "1" }, { ObjectProps.Skin, ObjectProps.SkinPaint } };
			Func<string, float, float, float, Vector3, Vector3, Dictionary<string, string>, IslandObject> obj = (n, x, up, z, turn, size, props) =>
				new IslandObject { Name = n, Position = new Vector3(32f + x, ground + up, 32f + z), EulerRotation = turn, Scale = size, Props = props };
			var f = new IslandFile { Name = "ci_tubelids", TerrainSize = new Vector3(64, 40, 64), HeightmapResolution = 33, Heights = new float[33, 33], WaterLevel = 0 };
			for (int a = 0; a < 33; a++) for (int b = 0; b < 33; b++) f.Heights[a, b] = ground / 40f;
			f.Objects.AddRange(new[]
			{
				obj(pillar, -14f, 2.6f, -8f, Vector3.zero, Vector3.one, null),
				obj(pillar, -8f, 4f, -8f, new Vector3(0f, 30f, 0f), new Vector3(0.75f, 3.07f, 4.25f), null), // (as Kingsrest Isle's castle wall)
				obj(pillar, -1f, 2.6f, -8f, Vector3.zero, Vector3.one, red),
				obj(pillar, 5f, 6.5f, -8f, Vector3.zero, Vector3.one, null), // (hanging: its underside is seen)
				obj(pillar, 10f, 1.2f, -8f, new Vector3(0f, 0f, 90f), Vector3.one, null),
				obj("RT_GroundPillarCap", 17f, 2.6f, -8f, Vector3.zero, Vector3.one, null)
			});
			float px = -26f;
			foreach (string n in TubeLids.Pieces.Where(n => n != pillar))
			{
				GameObject proto = PlaceableCatalog.Get(n);
				if (proto == null) { Check(ref ok, false, n + " isn't in the catalogue"); continue; }
				f.Objects.Add(obj(n, px, n.StartsWith("RT_Beam") || n == "TP_LaserEmitter" || n == "RT_Spotlight" ? 1.5f : 0f, 8f, n == "TP_LaserEmitter" ? new Vector3(0f, 0f, 90f) : n.StartsWith("RT_Beam") ? new Vector3(0f, 90f, 0f) : Vector3.zero, proto.transform.localScale, null));
				px += 5.5f;
			}

			GameObject root = null;
			var mine = new List<GameObject>();
			try
			{
				if (editor)
				{
					Transform placed = GameObject.Find("PlacedObjects").transform;
					Vector3 o0 = terraineditor.terrain.transform.position + new Vector3(468f, DynamicIslands.EditorWaterLevel + 20f, 468f);
					foreach (IslandObject o in f.Objects)
					{
						GameObject go = PlaceableCatalog.Spawn(o.Name, placed);
						if (go == null) continue;
						go.transform.position = o0 + o.Position; go.transform.rotation = Quaternion.Euler(o.EulerRotation); go.transform.localScale = o.Scale;
						foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.enabled = true;
						EditorGameObject.Attach(go, o.Name, o.Props);
						mine.Add(go);
					}
				}
				else
				{
					Network_Player me = RAPI.GetLocalPlayer();
					Vector3 at = (me != null ? me.transform.position : Vector3.zero) + new Vector3(400f, 0f, 400f);
					root = IslandSpawner.SpawnInWorld(f, new Vector3(at.x, 0f, at.z));
					mine = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "RT_GroundPillarCap" || TubeLids.Is(t.name) && (t.parent == null || !TubeLids.Is(t.parent.name))).Select(t => t.gameObject).ToList();
				}
			}
			catch (Exception e) { Check(ref ok, false, "threw " + e); }
			yield return null; yield return null;
			try
			{
				Physics.SyncTransforms();
				Check(ref ok, mine.Count == f.Objects.Count, mine.Count + " of " + f.Objects.Count + " pieces stand there");
				foreach (GameObject go in mine) TubeLidsCheck(ref ok, go);
				// (the coloured one: painted, as the footing's concrete has no colour of its own to tint; a tint alone goes to lids and sides alike)
				Func<Renderer, string> look = r => { var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b); return string.Join(" ", r.sharedMaterials.Select(m => m != null ? m.GetInstanceID().ToString() : "-").ToArray()) + b.GetColor("_Color"); };
				var pillars = mine.Where(g => g.name == pillar).ToList();
				var looks = pillars.Select(g => g.GetComponentsInChildren<MeshRenderer>(true).Select(look).Distinct().ToList()).ToList();
				Check(ref ok, looks.All(l => l.Count == 1), "each footing has one look, lids and sides alike (" + string.Join(", ", looks.Select(l => l.Count.ToString()).ToArray()) + ")");
				Check(ref ok, looks.Count > 2 && looks[2][0] != looks[0][0], "the red footing is painted, the plain one not");
				// (standing on it: what the player's feet meet over the plain and the stretched one, as before)
				foreach (GameObject g in pillars.Take(3))
				{
					RaycastHit h;
					bool hit = Physics.Raycast(g.transform.position + Vector3.up, Vector3.down, out h, 3f, ~0, QueryTriggerInteraction.Ignore);
					Check(ref ok, hit && h.collider.transform.IsChildOf(g.transform) && Mathf.Abs(h.point.y - g.transform.position.y) < 0.03f, "one can stand on it: " + (hit ? h.collider.name + " at " + (h.point.y - g.transform.position.y).ToString("F3") + " from its top" : "nothing there"));
				}
			}
			catch (Exception e) { Check(ref ok, false, "threw " + e); }
			if (!nopics && mine.Count > 6)
			{
				Vector3 a = mine[2].transform.position, b = mine[mine.Count / 2 + 3].transform.position;
				yield return CameraShot(a + new Vector3(0f, 11f, -15f), a + new Vector3(1f, -1f, 0f), "lids_row");
				yield return CameraShot(mine[0].transform.position + new Vector3(3f, 4f, -4f), mine[0].transform.position, "lids_plain");
				yield return CameraShot(mine[1].transform.position + new Vector3(4f, 5f, -6f), mine[1].transform.position, "lids_wall");
				yield return CameraShot(mine[3].transform.position + new Vector3(3f, -5.2f, -5f), mine[3].transform.position + Vector3.down * 2.5f, "lids_under");
				yield return CameraShot(b + new Vector3(0f, 14f, 20f), b + Vector3.up * 2f, "lids_others");
				foreach (GameObject g in mine.Skip(6).Where(g => !g.name.StartsWith("RT_Beam")))
				{
					Bounds all = new Bounds(g.transform.position, Vector3.zero);
					foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>()) all.Encapsulate(r.bounds);
					yield return CameraShot(all.center + new Vector3(0.7f, 1.3f, 0.8f) * (all.extents.magnitude * 1.5f), all.center + Vector3.up * all.extents.y * 0.6f, "lids_" + g.name);
				}
			}
			if (root != null) IslandSpawner.Despawn(root);
			else foreach (GameObject g in mine) UnityEngine.Object.Destroy(g);
			if (ok) Log("PASS: tube lids"); else Fail("tube lids");
		}

		/// <summary>A piece's lids: as many as its tube has levels, each in its tube's level, and a ray at every end from outside meets it from its front.</summary>
		static void TubeLidsCheck(ref bool ok, GameObject go)
		{
			MeshFilter[] lids = go.GetComponentsInChildren<MeshFilter>(true).Where(m => m.name == TubeLids.Name).ToArray();
			if (!TubeLids.Is(go.name)) { Check(ref ok, lids.Length == 0, go.name + " is solid already: no lid (" + lids.Length + ")"); return; }
			int ends = 0, met = 0;
			bool alike = true, levels = true;
			foreach (MeshFilter m in lids)
			{
				MeshRenderer own = m.GetComponent<MeshRenderer>(), tube = m.transform.parent.GetComponent<MeshRenderer>();
				if (!own.sharedMaterials.SequenceEqual(tube.sharedMaterials) || own.enabled != tube.enabled) alike = false;
				foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>(true))
					foreach (LOD l in g.GetLODs()) if (l.renderers.Contains(tube) != l.renderers.Contains(own)) levels = false;
				// (a collider of the drawn faces, for this one ray: a ray meets only the side they are drawn on)
				var probe = new GameObject("CI lid probe");
				probe.transform.SetParent(m.transform, false);
				MeshCollider c = probe.AddComponent<MeshCollider>();
				c.sharedMesh = m.sharedMesh;
				Physics.SyncTransforms();
				Vector3[] p = m.sharedMesh.vertices, n = m.sharedMesh.normals;
				foreach (var end in Enumerable.Range(0, p.Length).GroupBy(i => Vector3Int.RoundToInt(n[i])))
				{
					ends++;
					Vector3 middle = Vector3.zero;
					foreach (int i in end) middle += p[i] / end.Count();
					Vector3 at = m.transform.TransformPoint(middle), away = (at - m.transform.parent.TransformPoint(m.transform.parent.GetComponent<MeshFilter>().sharedMesh.bounds.center)).normalized;
					Vector3 look = m.transform.TransformDirection(n[end.First()]);
					RaycastHit h;
					if (Vector3.Dot(away, look) > 0.9f && c.Raycast(new Ray(at + look, -look), out h, 2f) && Mathf.Abs(h.distance - 1f) < 0.03f) met++;
				}
				UnityEngine.Object.DestroyImmediate(probe);
			}
			Check(ref ok, lids.Length > 0 && ends >= lids.Length && met == ends, go.name + " " + go.transform.localScale.ToString("F2") + ": " + lids.Length + " lid meshes, " + met + " of " + ends + " ends met from outside");
			Check(ref ok, alike && levels, go.name + ": its lids have its material and come and go with it");
		}
	}
}
