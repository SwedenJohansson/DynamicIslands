using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using DynamicIslands.Editor;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// The recipe step "clearrooms [max=&lt;m&gt;]" (12-27, item 505: on 40 islands the ground came up through the floor of about 60
	/// rooms - grass over a radio house's floor, the basin's rim 1.6 m up in an office): under every room (an RT_Floor with
	/// another a storey over it) the ground that stands above its floor is let down to just under it. The ground grid is coarse
	/// (about 2 m), so the first metre or two outside the wall goes down with it; what stood on that ground goes down too, and
	/// what stood on the ground inside goes down to the floor. A room with more than max m (1.6) of ground in it is left as it
	/// is and named: it is built into a hill. Put the step after the last thing placed, before "save".
	/// </summary>
	public static partial class DevTests
	{
		const float RoomUnder = 0.12f;
		static readonly Regex RoomPart = new Regex(@"^(RT_(Floor|Wall|Fence|Pillar|Stair|Railing|Roof|Crossbeam)|Block_|Zone_|LandmarkLadder|ZiplinePath)");

		static string ClearRooms(float most)
		{
			Terrain land = terraineditor.terrain;
			if (land == null || land.terrainData == null) return "clearrooms: no ground here";
			TerrainData td = land.terrainData;
			int res = td.heightmapResolution, ares = td.alphamapResolution;
			Vector3 tp = land.transform.position, size = td.size;
			float sx = size.x / (res - 1), sz = size.z / (res - 1);
			float[,] before = td.GetHeights(0, 0, res, res), after = (float[,])before.Clone();
			Func<float, float, float> landY = (x, z) => land.SampleHeight(new Vector3(x, 0f, z)) + tp.y;
			List<EditorGameObject> placed = PlacedEditorObjects();
			List<Transform> floors = placed.Where(o => o.GameObjectName == "RT_Floor" && o.gameObject.activeInHierarchy && o.transform.up.y > 0.99f).Select(o => o.transform).ToList();
			// (a floor's own x -6.04..0, z -9..0: how far a point of the ground is outside it, in metres along its sides)
			Func<Transform, float, float, float> outside = (f, x, z) =>
			{
				Vector3 p = f.InverseTransformPoint(new Vector3(x, f.position.y, z)), s = f.lossyScale;
				float dx = Mathf.Max(-6.04f - p.x, p.x, 0f) * Mathf.Abs(s.x), dz = Mathf.Max(-9f - p.z, p.z, 0f) * Mathf.Abs(s.z);
				return Mathf.Max(dx, dz);
			};
			var rooms = new List<Transform>();
			Vector3 corner = new Vector3(TopFrame.Origin.x, 0f, TopFrame.Origin.y);
			int points = 0, left = 0;
			foreach (Transform f in floors)
			{
				if (!floors.Any(o => o != f && new Vector2(o.position.x - f.position.x, o.position.z - f.position.z).magnitude < 1f && o.position.y - f.position.y > 2f && o.position.y - f.position.y < 3.6f)) continue;
				float up = 0f; int over = 0;
				for (int i = 0; i < 8; i++)
					for (int j = 0; j < 12; j++)
					{
						Vector3 p = f.TransformPoint(new Vector3(-0.3f - 5.44f * i / 7f, 0f, -0.3f - 8.4f * j / 11f));
						float d = landY(p.x, p.z) - f.position.y;
						if (d > 0.02f && d < 2.95f) { over++; up = Mathf.Max(up, d); }
					}
				if (over == 0) continue;
				string where = Num(f.position.x - corner.x) + " " + Num(f.position.z - corner.z) + " h=" + Num(f.position.y - tp.y - DynamicIslands.EditorWaterLevel);
				if (up > most) { left++; Log("  clearrooms: the room at " + where + " left as it is - ground up to " + Num(up) + " m over its floor"); continue; }
				// (every point of the ground grid whose square reaches into the room; a turned room's squares reach by their corner)
				float turn = Mathf.Abs(Mathf.DeltaAngle(0f, f.eulerAngles.y * 4f)) / 4f, reach = Mathf.Max(sx, sz) * (turn < 3f ? 1f : 1.42f);
				int here = 0;
				for (int z = 0; z < res; z++)
					for (int x = 0; x < res; x++)
					{
						float wx = tp.x + x * sx, wz = tp.z + z * sz;
						if (Mathf.Abs(wx - f.position.x) > 14f || Mathf.Abs(wz - f.position.z) > 14f || outside(f, wx, wz) >= reach) continue;
						float want = (f.position.y - RoomUnder - tp.y) / size.y;
						if (after[z, x] > want) { after[z, x] = want; here++; }
					}
				if (here == 0) continue;
				rooms.Add(f); points += here;
				Log("  clearrooms: the room at " + where + ": ground up to " + Num(up) + " m over its floor let down (" + here + " points)");
			}
			if (rooms.Count == 0) { Log("  clearrooms: no room with ground in it" + (left > 0 ? " but " + left + " left as they are" : "")); return null; }
			// (what stands on that ground, before it goes down: by its lowest part)
			var riders = new List<KeyValuePair<EditorGameObject, float>>();
			foreach (EditorGameObject o in placed)
			{
				if (o == null || !o.gameObject.activeInHierarchy) continue;
				Vector3 p = o.transform.position;
				if (Mathf.Abs(p.y - landY(p.x, p.z)) > 6f || !rooms.Any(f => outside(f, p.x, p.z) < 3f)) continue;
				riders.Add(new KeyValuePair<EditorGameObject, float>(o, landY(p.x, p.z)));
			}
			td.SetHeights(0, 0, after);
			int rode = 0;
			foreach (KeyValuePair<EditorGameObject, float> kr in riders)
			{
				Transform t = kr.Key.transform; Vector3 p = t.position;
				Transform inside = rooms.FirstOrDefault(f => outside(f, p.x, p.z) <= 0f && p.y > f.position.y - 0.3f && p.y < f.position.y + 2.95f);
				float now = landY(p.x, p.z), to = inside != null ? Mathf.Max(now, inside.position.y) : now, drop = kr.Value - to;
				if (drop < 0.02f) continue;
				Renderer[] rs = t.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !(r is ParticleSystemRenderer) && r.name != ContentCatalog.MarkerOnly).ToArray();
				float foot = rs.Length > 0 ? rs.Min(r => r.bounds.min.y) : p.y;
				// (it stood on the ground: its foot or its pivot within 0.3 m of it; a tree's or a rock's foot is in it)
				if (Mathf.Min(Mathf.Abs(foot - kr.Value), Mathf.Abs(p.y - kr.Value)) > 0.3f) continue;
				if (RoomPart.IsMatch(kr.Key.GameObjectName ?? "")) { if (foot > now + 0.1f) Log("  WARNING: clearrooms: " + kr.Key.GameObjectName + " at " + Num(p.x - corner.x) + " " + Num(p.z - corner.z) + " now ends " + Num(foot - now) + " m over the ground"); continue; }
				t.position = p - Vector3.up * drop; rode++;
			}
			Physics.SyncTransforms();
			Log("  clearrooms: " + rooms.Count + " room(s) cleared, " + points + " points of the ground let down, " + rode + " thing(s) set down with it" + (left > 0 ? ", " + left + " room(s) left as they are" : ""));
			return null;
		}
	}
}
