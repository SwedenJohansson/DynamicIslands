using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// What draws a pixel of a play's picture (2027-01-02: black strips on a den's floor, guessed at for three versions): the last picture
	/// drawn again with each renderer on the pixel's line off in turn; what changes the pixel's colour is named. So for the lights.
	/// </summary>
	public static partial class DevTests
	{
		static float lastPictureLight;
		const int PixelW = 1280, PixelH = 720, PixelMost = 90;
		const float PixelTells = 0.03f;

		[ConsoleCommand(name: "CIPixel", docs: "Dev, in a world: what draws a pixel of CIPlay's last picture - every renderer on its line whose absence changes the colour there, nearest first, with where its mesh is met; and each light, and its shadows. The island must be there still: in a play, the step 'pixel <x> <y> ...' after the picture. x y in pixels of 1280 x 720 from the top left, or parts of it (0.5 0.5): CIPixel <x> <y> [<x> <y> ...]")]
		public static void PixelCommand(string[] args) { StartTest(PixelRoutine(args ?? new string[0], null)); }

		static IEnumerator PixelRoutine(string[] args, Action<bool> result)
		{
			Action<string> bad = s => { if (result != null) { Log("  pixel: " + s); result(false); } else Fail("pixel: " + s); };
			var at = new List<Vector2>();
			for (int i = 0; i + 1 < args.Length; i += 2)
			{
				float x, y;
				if (!float.TryParse(args[i], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) { bad("'" + args[i] + " " + args[i + 1] + "' is no place"); yield break; }
				if (args[i].Contains(".") && x <= 1f && y <= 1f) { x *= PixelW; y *= PixelH; }
				at.Add(new Vector2(Mathf.Clamp(x, 1f, PixelW - 2f), Mathf.Clamp(y, 1f, PixelH - 2f)));
			}
			if (at.Count == 0) { bad("CIPixel <x> <y> [<x> <y> ...]"); yield break; }
			IslandWorldState.Entry e = IslandWorldState.Islands.LastOrDefault(x => x.Root != null && x.Name == LastPictureIsland);
			Camera cam = Camera.main;
			if (!LastPictureFrom.HasValue || !LastPictureLook.HasValue || e == null || cam == null) { bad("no play picture, or its island is gone"); yield break; }
			Quaternion turned = e.Root.transform.rotation;
			Vector3 from = e.Position + turned * LastPictureFrom.Value, look = e.Position + turned * LastPictureLook.Value;
			Color[] plain = null;
			var found = new List<KeyValuePair<string, Color[]>>();
			// (each look in a frame of its own; whatever is off is on again before the frame ends)
			Func<Color[]> shot = () => PixelShot(cam, from, look, at);
			yield return new WaitForEndOfFrame();
			plain = shot();
			Color[] again = shot(); // (what flickers by itself: water, leaves)
			var rays = new List<Ray>();
			PixelView(cam, from, look, () =>
			{
				cam.aspect = PixelW / (float)PixelH;
				foreach (Vector2 p in at) rays.Add(cam.ViewportPointToRay(new Vector3((p.x + 0.5f) / PixelW, 1f - (p.y + 0.5f) / PixelH, 0f)));
				cam.ResetAspect();
			});
			var near = new List<KeyValuePair<float, Component>>();
			foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
			{
				if (!r.enabled || r.transform.IsChildOf(cam.transform)) continue;
				Bounds b = r.bounds; b.Expand(0.1f);
				float best = float.MaxValue, d;
				foreach (Ray ray in rays) if (b.IntersectRay(ray, out d)) best = Mathf.Min(best, d);
				if (best < 120f) near.Add(new KeyValuePair<float, Component>(best, r));
			}
			foreach (Terrain t in e.Root.GetComponentsInChildren<Terrain>()) near.Add(new KeyValuePair<float, Component>(0f, t));
			int all = near.Count;
			near = near.OrderBy(n => n.Key).Take(PixelMost).ToList();
			var lines = at.Select(p => new List<KeyValuePair<float, string>>()).ToArray();
			Action<Color[], Func<int, KeyValuePair<float, string>>> tell = (got, what) =>
			{
				for (int i = 0; i < at.Count; i++)
					if (PixelOff(got[i], plain[i]) > PixelTells + PixelOff(again[i], plain[i])) { KeyValuePair<float, string> w = what(i); lines[i].Add(new KeyValuePair<float, string>(w.Key, w.Value + ": without it " + PixelText(got[i]))); }
			};
			foreach (var n in near)
			{
				yield return new WaitForEndOfFrame();
				if (n.Value == null || cam == null || e.Root == null) continue;
				var r = n.Value as Renderer; var t = n.Value as Terrain;
				Color[] got;
				if (r != null) { r.enabled = false; try { got = shot(); } finally { r.enabled = true; } }
				else { bool was = t.drawHeightmap; t.drawHeightmap = false; try { got = shot(); } finally { t.drawHeightmap = was; } }
				tell(got, i => PixelMet(n.Value, rays[i], e));
			}
			foreach (Light l in UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.enabled && (l.type == LightType.Directional || (l.transform.position - look).magnitude < l.range + 20f)).Take(20).ToList())
			{
				yield return new WaitForEndOfFrame();
				if (l == null || cam == null) continue;
				string name = "light '" + l.name + "' (" + l.type + ")";
				if (l.shadows != LightShadows.None)
				{
					LightShadows was = l.shadows; Color[] got;
					l.shadows = LightShadows.None; try { got = shot(); } finally { l.shadows = was; }
					tell(got, i => new KeyValuePair<float, string>(1000f, "the SHADOW of " + name));
				}
				Color[] dark;
				l.enabled = false; try { dark = shot(); } finally { l.enabled = true; }
				tell(dark, i => new KeyValuePair<float, string>(1001f, name));
			}
			for (int i = 0; i < at.Count; i++)
			{
				Log("  PIXEL " + at[i].x.ToString("0") + " " + at[i].y.ToString("0") + ": " + PixelText(plain[i]) + (PixelOff(again[i], plain[i]) > PixelTells ? " (flickers by itself)" : "") + ", " + lines[i].Count + " thing(s) make it" + (all > near.Count ? " (" + near.Count + " of " + all + " looked at)" : ""));
				foreach (var l in lines[i].OrderBy(l => l.Key)) Log("    " + l.Value);
			}
			if (result != null) result(true); else Log("PASS: pixel: " + at.Count + " looked at");
		}

		static float PixelOff(Color a, Color b) { return Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b))); }
		static string PixelText(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }

		/// <summary>The camera where the last picture was taken, as PlayPicture sets it, for what is done then.</summary>
		static void PixelView(Camera cam, Vector3 from, Vector3 look, Action then)
		{
			int mask = cam.cullingMask;
			foreach (Renderer r in cam.GetComponentsInChildren<Renderer>(true)) if (r.gameObject.layer != 0) cam.cullingMask &= ~(1 << r.gameObject.layer);
			Vector3 lp = cam.transform.localPosition; Quaternion lr = cam.transform.localRotation;
			List<Behaviour> drops = ScreenDrops(cam);
			foreach (Behaviour b in drops) b.enabled = false;
			GameObject lamp = null;
			try
			{
				cam.transform.position = from; cam.transform.LookAt(look);
				if (lastPictureLight > 0f)
				{
					lamp = new GameObject("CIPictureLight");
					lamp.transform.position = from; lamp.transform.rotation = cam.transform.rotation;
					Light li = lamp.AddComponent<Light>();
					li.type = LightType.Spot; li.range = lastPictureLight; li.spotAngle = 70f; li.intensity = 1.6f; li.shadows = LightShadows.None;
				}
				then();
			}
			finally
			{
				if (lamp != null) UnityEngine.Object.DestroyImmediate(lamp);
				cam.transform.localPosition = lp; cam.transform.localRotation = lr; cam.cullingMask = mask;
				foreach (Behaviour b in drops) b.enabled = true;
			}
		}

		static Color[] PixelShot(Camera cam, Vector3 from, Vector3 look, List<Vector2> at)
		{
			Color[] got = null;
			PixelView(cam, from, look, () =>
			{
				Texture2D pic = RenderCam(cam, PixelW, PixelH);
				got = at.Select(p => pic.GetPixel(Mathf.RoundToInt(p.x), PixelH - 1 - Mathf.RoundToInt(p.y))).ToArray();
				UnityEngine.Object.Destroy(pic);
			});
			return got;
		}

		/// <summary>A renderer's name and where the line first meets its mesh (in the play's points), when that can be read.</summary>
		static KeyValuePair<float, string> PixelMet(Component c, Ray ray, IslandWorldState.Entry e)
		{
			string name = c.name;
			Transform up = c.transform.parent;
			for (int i = 0; i < 2 && up != null; i++, up = up.parent) name = up.name + "/" + name;
			float far = 999f; string where = "";
			RaycastHit hit;
			if (c is Terrain)
			{
				TerrainCollider tc = c.GetComponent<TerrainCollider>();
				if (tc != null && tc.Raycast(ray, out hit, 200f)) { far = hit.distance; where = PixelPoint(hit.point, hit.normal, e); }
				return new KeyValuePair<float, string>(far, name + " [terrain]" + where);
			}
			Renderer r = (Renderer)c;
			MeshFilter mf = c.GetComponent<MeshFilter>();
			Mesh m = mf != null ? mf.sharedMesh : null;
			if (m != null && m.isReadable)
			{
				Matrix4x4 to = c.transform.worldToLocalMatrix;
				Vector3 o = to.MultiplyPoint3x4(ray.origin), d = to.MultiplyVector(ray.direction); // (not made one long: its length along stays metres in the world)
				Vector3[] v = m.vertices; Vector3 n = Vector3.up; int part = -1;
				for (int s = 0; s < m.subMeshCount; s++)
				{
					if (m.GetTopology(s) != MeshTopology.Triangles) continue;
					int[] t = m.GetTriangles(s);
					for (int i = 0; i + 2 < t.Length; i += 3)
					{
						Vector3 a = v[t[i]], e1 = v[t[i + 1]] - a, e2 = v[t[i + 2]] - a, p = Vector3.Cross(d, e2);
						float det = Vector3.Dot(e1, p);
						if (det < 1e-12f) continue; // (drawn from its front only)
						Vector3 q = o - a; float x = Vector3.Dot(q, p) / det;
						if (x < 0f || x > 1f) continue;
						Vector3 w = Vector3.Cross(q, e1); float y = Vector3.Dot(d, w) / det, far1 = Vector3.Dot(e2, w) / det;
						if (y < 0f || x + y > 1f || far1 <= 0f || far1 >= far) continue;
						far = far1; part = s; n = Vector3.Cross(e1, e2);
					}
				}
				if (part >= 0) where = PixelPoint(ray.GetPoint(far), c.transform.TransformDirection(n).normalized, e) + (m.subMeshCount > 1 ? ", part " + part : "");
				else where = ", its mesh not met by the line (a shadow of it?)";
			}
			else where = m != null ? ", its mesh can't be read" : ", no mesh";
			return new KeyValuePair<float, string>(far, name + " [" + (m != null ? m.name : r.GetType().Name) + ", " + string.Join("+", r.sharedMaterials.Select(x => x != null ? x.name + " (" + x.shader.name + ")" : "none").Distinct().Take(3).ToArray()) + "]" + where);
		}

		static string PixelPoint(Vector3 p, Vector3 n, IslandWorldState.Entry e)
		{
			Vector3 l = p - e.Position;
			return string.Format(CultureInfo.InvariantCulture, ", met at {0:0.00} {1:0.00} {2:0.00} (the play's points), facing {3:0.0} {4:0.0} {5:0.0}", l.x + playOffset.x, l.y, l.z + playOffset.y, n.x, n.y, n.z);
		}
	}
}
