using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RaftModLoader;
using DynamicIslands.Editor;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>Dev: a house of building pieces follows a ground stroke in one piece or not at all (terraineditor.HousesTogether, FIXQUEUE 530, 12-27).</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIHouseStroke", docs: "Dev, editor: a 6 x 9 m room of metal pieces with a barrel in it - a stroke of Lower at one end leaves the room whole where it is, one under all of it takes the room down alike, Ctrl+Z puts it back")]
		public static void HouseStrokeCommand() { StartTest(HouseStrokeRoutine()); }

		static IEnumerator HouseStrokeRoutine()
		{
			yield return WaitForEditor(false);
			var bad = new List<string>();
			Action<bool, string> say = (good, what) => { Log((good ? "  ok: " : "  NOT: ") + what); if (!good) bad.Add(what); };
			IslandGenerator.GenerateInEditor(IslandGenSettings.FromText("Seed=5\nRadius=80\nHeight=5\nRoughness=0.1\nPeaks=0\nShape=0\nStyle=0\nObjectDensity=0"));
			yield return null;
			Physics.SyncTransforms();
			float sea = DynamicIslands.EditorWaterLevel;
			Vector2 mid = EditorLandCentre(true);
			terraineditor editor = UnityEngine.Object.FindObjectOfType<terraineditor>();
			terraineditor.strength = 6f;
			// A house stays whole: a stroke under one end of a 6 x 9 m room leaves all of it where it is, one over all of
			// it takes floor, walls, ceiling and the crate on the floor down alike; one undo puts them back
			Vector3 house = Vector3.zero;
			for (float x = -40f; x <= 40f && house == Vector3.zero; x += 3f)
				for (float z = -40f; z <= 40f; z += 3f)
				{
					Vector3 point, normal;
					if (PlacementOptions.GroundAt(new Vector3(mid.x + x, 0f, mid.y + z), out point, out normal) && point.y > sea + 3f && Vector3.Angle(normal, Vector3.up) < 6f) { house = point; break; }
				}
			yield return PlaceableCatalog.EnsureLoaded(new List<string> { "RT_Floor", "RT_Wall1", "TP_Moontown_Barrel01" });
			var pieces = new List<Transform>();
			Action<string, float, float, float, float> build = (n, x, y, z, yaw) =>
			{
				GameObject g = PlaceableCatalog.Spawn(n, GameObject.Find("PlacedObjects").transform);
				if (g == null) return;
				EditorGameObject.Attach(g, n);
				g.transform.SetPositionAndRotation(house + new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
				pieces.Add(g.transform);
			};
			build("RT_Floor", 0f, 0.1f, 4.5f, 0f); build("RT_Floor", 0f, 3.1f, 4.5f, 0f);
			foreach (float x in new[] { -3f, 0f }) { build("RT_Wall1", x, 0.1f, 4.5f, 0f); build("RT_Wall1", x, 0.1f, -4.5f, 0f); }
			foreach (float z in new[] { -4.5f, -1.5f, 1.5f }) { build("RT_Wall1", -6.04f, 0.1f, z, 90f); build("RT_Wall1", 0f, 0.1f, z, 90f); }
			build("TP_Moontown_Barrel01", -3f, 0.16f, 0f, 0f);
			Physics.SyncTransforms();
			if (house == Vector3.zero || pieces.Count != 13) { Fail("house stroke: no flat ground or room pieces (" + pieces.Count + " of 13)"); yield break; }
			float[] stoodAt = pieces.Select(t => t.position.y).ToArray();
			Func<string> spread = () => { float[] d = pieces.Select((t, i) => t.position.y - stoodAt[i]).ToArray(); return d.Min().ToString("F2") + " .. " + d.Max().ToString("F2"); };
			terraineditor.modificationAction = terraineditor.TerrainModificationAction.Lower;
			terraineditor.brushRadius = 5f;
			editor.SimulateStroke(house + new Vector3(-3f, 0f, 8f), 20, 0.05f);
			yield return null;
			string oneEnd = spread();
			say(pieces.Select((t, i) => Mathf.Abs(t.position.y - stoodAt[i])).Max() < 0.01f, "ground lowered under one end of a room leaves the room whole (moved " + oneEnd + " m)");
			CommandUndoRedo.UndoRedoManager.Undo();
			yield return null;
			terraineditor.brushRadius = 60f;
			TerrainBrushes.Falloff edge = TerrainBrushes.BrushFalloff;
			TerrainBrushes.BrushFalloff = TerrainBrushes.Falloff.Hard;
			editor.SimulateStroke(house + new Vector3(-3f, 0f, 0f), 20, 0.05f);
			TerrainBrushes.BrushFalloff = edge;
			yield return null;
			float[] went = pieces.Select((t, i) => t.position.y - stoodAt[i]).ToArray();
			say(went.Max() < -0.5f && went.Max() - went.Min() < 0.01f, "ground lowered under all of it takes the room down whole, ceiling and barrel too (moved " + spread() + " m)");
			CommandUndoRedo.UndoRedoManager.Undo();
			yield return null;
			say(pieces.Select((t, i) => Mathf.Abs(t.position.y - stoodAt[i])).Max() < 0.01f, "Ctrl+Z puts the room back (" + spread() + " m off)");
			terraineditor.modificationAction = terraineditor.TerrainModificationAction.Raise;
			foreach (Transform t in pieces) UnityEngine.Object.Destroy(t.gameObject);
			yield return null;
			if (bad.Count == 0) Log("PASS: house stroke"); else Fail("house stroke: " + string.Join("; ", bad.ToArray()));
		}
	}
}
