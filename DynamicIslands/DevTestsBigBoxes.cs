using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// Dev test (12-27, item 490): CIBigBoxes lists the catalog's objects that have a collider reaching far past what is
	/// seen of them. Utopia's lift lever kept a trigger box of tens of metres: in the editor every click near it took the
	/// lever. A solid one would be an invisible wall in the world.
	/// </summary>
	public static partial class DevTests
	{
		static Bounds? CornersIn(Transform root, Transform t, Vector3 center, Vector3 size, Bounds? sum)
		{
			Matrix4x4 m = root.worldToLocalMatrix * t.localToWorldMatrix;
			for (int i = 0; i < 8; i++)
			{
				Vector3 p = m.MultiplyPoint3x4(center + new Vector3((i & 1) == 0 ? -size.x : size.x, (i & 2) == 0 ? -size.y : size.y, (i & 4) == 0 ? -size.z : size.z) * 0.5f);
				if (!sum.HasValue) sum = new Bounds(p, Vector3.zero); else { Bounds b = sum.Value; b.Encapsulate(p); sum = b; }
			}
			return sum;
		}

		static bool ShownInside(Transform t, Transform root)
		{
			for (; t != null; t = t.parent) { if (!t.gameObject.activeSelf && t != root) return false; if (t == root) return true; }
			return true;
		}

		[ConsoleCommand(name: "CIBigBoxes", docs: "Dev test: catalog objects with a collider reaching far past what is seen of them. CIBigBoxes [metres past, 3]")]
		public static void BigBoxes(string[] args)
		{
			float past = args != null && args.Length > 0 ? float.Parse(args[0], System.Globalization.CultureInfo.InvariantCulture) : 3f;
			int looked = 0, triggers = 0, solids = 0;
			foreach (string name in PlaceableCatalog.LoadedNames.OrderBy(n => n, StringComparer.Ordinal).ToList())
			{
				GameObject go = PlaceableCatalog.Get(name);
				if (go == null) continue;
				looked++;
				Transform root = go.transform;
				Bounds? seen = null;
				foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
				{
					if (!r.enabled || !ShownInside(r.transform, root)) continue;
					MeshFilter mf = r.GetComponent<MeshFilter>();
					SkinnedMeshRenderer sk = r as SkinnedMeshRenderer;
					if (sk != null) { Transform bone = sk.rootBone != null ? sk.rootBone : r.transform; seen = CornersIn(root, bone, sk.localBounds.center, sk.localBounds.size, seen); }
					else if (mf != null && mf.sharedMesh != null) seen = CornersIn(root, r.transform, mf.sharedMesh.bounds.center, mf.sharedMesh.bounds.size, seen);
				}
				if (!seen.HasValue) continue;
				foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
				{
					if (!c.enabled || !ShownInside(c.transform, root)) continue;
					BoxCollider box = c as BoxCollider; SphereCollider ball = c as SphereCollider; CapsuleCollider cap = c as CapsuleCollider; MeshCollider mc = c as MeshCollider;
					Bounds? b = null;
					if (box != null) b = CornersIn(root, c.transform, box.center, box.size, null);
					else if (ball != null) b = CornersIn(root, c.transform, ball.center, Vector3.one * ball.radius * 2f, null);
					else if (cap != null) b = CornersIn(root, c.transform, cap.center, new Vector3(cap.direction == 0 ? cap.height : cap.radius * 2f, cap.direction == 1 ? cap.height : cap.radius * 2f, cap.direction == 2 ? cap.height : cap.radius * 2f), null);
					else if (mc != null && mc.sharedMesh != null) b = CornersIn(root, c.transform, mc.sharedMesh.bounds.center, mc.sharedMesh.bounds.size, null);
					if (!b.HasValue) continue;
					Vector3 scale = root.lossyScale;
					Vector3 lo = Vector3.Scale(seen.Value.min - b.Value.min, scale), hi = Vector3.Scale(b.Value.max - seen.Value.max, scale);
					float over = Mathf.Max(Mathf.Max(lo.x, lo.y, lo.z), Mathf.Max(hi.x, hi.y, hi.z));
					if (over < past) continue;
					if (c.isTrigger) triggers++; else solids++;
					Log("  BIGBOX " + (c.isTrigger ? "trigger" : "SOLID") + " " + name + ": '" + c.name + "' " + c.GetType().Name + " layer " + LayerMask.LayerToName(c.gameObject.layer) + ", " + over.ToString("0.0") + " m past the object (" + Vector3.Scale(b.Value.size, scale).ToString("0.0") + " against " + Vector3.Scale(seen.Value.size, scale).ToString("0.0") + ")");
				}
			}
			Log("PASS: big boxes: " + looked + " objects looked at, " + triggers + " trigger(s) and " + solids + " solid collider(s) reach more than " + past + " m past what is seen");
		}

		[ConsoleCommand(name: "CIPickWhy", docs: "Dev test, editor: what a click in the middle of the view would take, in order, and which mesh or collider of each lies in the way")]
		public static void PickWhy(string[] args)
		{
			Camera cam = DynamicIslands.EditorGizmoHandler != null ? DynamicIslands.EditorGizmoHandler.GetComponent<Camera>() : Camera.main;
			if (cam == null) { Log("FAIL: pick why: no camera"); return; }
			Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
			int n = 0;
			foreach (ObjectPick.Candidate c in ObjectPick.Candidates(ray, ~0))
			{
				Log("  PICK " + (++n) + ". " + c.Root.name + ": " + c.Distance.ToString("0.0") + " m away, size " + c.Size.ToString("0.0") + (c.Exact ? ", its surface" : ", its box") + (c.Solid ? ", solid" : ""));
				foreach (Renderer r in c.Root.GetComponentsInChildren<Renderer>())
				{
					float d, at; bool exact;
					if (!r.enabled || r is ParticleSystemRenderer || !r.bounds.IntersectRay(ray, out d) || !ObjectPick.MeshHit(r, ray, out exact, out at)) continue;
					Log("      " + r.GetType().Name + " '" + r.name + "' " + (exact ? "surface at " + at.ToString("0.0") : "box at " + d.ToString("0.0")) + " m, box " + r.bounds.size.ToString("0.0") + (r.isPartOfStaticBatch ? ", merged by Raft" : ""));
				}
				foreach (Collider k in c.Root.GetComponentsInChildren<Collider>())
				{
					RaycastHit hit;
					if (k.enabled && k.Raycast(ray, out hit, 5000f)) Log("      " + k.GetType().Name + " '" + k.name + "' at " + hit.distance.ToString("0.0") + " m, box " + k.bounds.size.ToString("0.0") + (k.isTrigger ? ", trigger" : ""));
				}
			}
			foreach (LineRenderer line in UnityEngine.Object.FindObjectsOfType<LineRenderer>())
			{
				Vector3[] at = new Vector3[line.positionCount];
				line.GetPositions(at);
				Log("  LINE '" + line.name + "' of " + line.transform.root.name + "/" + (line.transform.parent != null ? line.transform.parent.name : "-") + ", " + (line.useWorldSpace ? "world" : "own") + " space, on " + line.enabled + ", width " + line.widthMultiplier + ", box " + line.bounds.size.ToString("0.0") + " at " + line.bounds.center.ToString("0.0") + ", object at " + line.transform.position.ToString("0.0") + ", points " + string.Join(" ", at.Take(4).Select(v => v.ToString("0.0")).ToArray()));
			}
			Log("PASS: pick why: " + n + " object(s)");
		}
	}
}
