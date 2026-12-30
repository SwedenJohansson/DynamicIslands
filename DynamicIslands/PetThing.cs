using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>A tray, a bed or a basket on its block, also on the one that shows where it will stand: its model, put there when its files are read. A tray is filled
	/// from the hand and shows each portion in it; a basket that was put down lets its animal out (the host).</summary>
	public sealed class PetThing : MonoBehaviour, IRaycastable
	{
		public static readonly List<PetThing> Trays = new List<PetThing>(), Beds = new List<PetThing>();
		/// <summary>The item's name (Raft copies the block, and these with it).</summary>
		public string Item; public int Layer;

		Block block; Transform[] pieces; bool shown, failed, ready; int seen = -1; float since = -1f, wait;
		public bool Meat { get { return Item == PetItems.TrayMeat; } }
		bool IsTray { get { return Meat || Item == PetItems.TrayGreens; } }
		public bool IsBed { get { return PetItems.IsBed(Item); } }
		public PetBedKind Bed { get { return Item == PetItems.BedCushion ? PetBedKind.Cushion : Item == PetItems.BedStraw ? PetBedKind.Straw : PetBedKind.Perch; } }
		public bool Placed { get { return block != null && block.hasBeenPlaced; } }
		public uint Index { get { return block != null ? block.ObjectIndex : 0u; } }
		public string Label { get { return IsBed ? (Bed == PetBedKind.Cushion ? "Cushion basket" : Bed == PetBedKind.Straw ? "Straw nest" : "Perch") : Meat ? "Meat tray" : "Greens tray"; } }

		void OnEnable() { if (IsTray && !Trays.Contains(this)) Trays.Add(this); if (IsBed && !Beds.Contains(this)) Beds.Add(this); }
		void OnDisable() { Trays.Remove(this); Beds.Remove(this); }
		void OnDestroy() { Trays.Remove(this); Beds.Remove(this); }

		/// <summary>Where an animal lies in it, in the raft's space.</summary>
		public Vector3 Rest { get { return PetBody.Pivot.InverseTransformPoint(transform.TransformPoint(Vector3.up * PetItems.BedHigh[(int)Bed])); } }
		/// <summary>The floor it stands on, in the raft's space.</summary>
		public Vector3 Floor { get { return PetBody.Pivot.InverseTransformPoint(transform.position); } }
		public float Turned { get { return (Quaternion.Inverse(PetBody.Pivot.rotation) * transform.rotation).eulerAngles.y; } }
		/// <summary>How far a spot on its floor is from its side.</summary>
		public float Gap(Vector3 local) { Vector3 q = transform.InverseTransformPoint(PetBody.Pivot.TransformPoint(local)), b = PetItems.BedBox[(int)Bed] / 2f; return new Vector2(Mathf.Max(0f, Mathf.Abs(q.x) - b.x), Mathf.Max(0f, Mathf.Abs(q.z) - b.z)).magnitude; }

		void Update()
		{
			if (failed) return; if (!shown) { Show(); return; } if (block == null) block = GetComponent<Block>(); if (!Placed) return;
			if (!IsTray && !IsBed)
			{
				// (a moment on the floor first, and not while a world still loads)
				if (!Raft_Network.IsHost || Index == 0) return; if (since < 0f) { since = Time.time; return; } if (Time.time - since < 0.8f) return; failed = true; PetKind k = PetKinds.Of(Item.Substring(9)); if (k != null) PetWorld.Open(block, k); return;
			}
			if (!ready) { ready = true; OnEnable(); try { GameObject h = CustomNote.InteractHolder(gameObject); h.GetComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { this }); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] " + Label + " can't be used: " + e.Message); } }
			if (IsBed) return; int n = PetWorld.Holds(Index); if (n != seen) { seen = n; Fill(n); }
		}

		/// <summary>So many of its ten pieces lie in it.</summary>
		void Fill(int n) { if (pieces != null) for (int i = 0; i < pieces.Length; i++) if (pieces[i] != null) pieces[i].localScale = i < n ? Vector3.one : Vector3.one * 0.001f; }

		void Show()
		{
			MonsterLooks.Look l = MonsterLooks.Want(IsTray || IsBed ? "Item" + Item.Substring(3) : "ItemBasket", true); if (l.Failed) { failed = true; Debug.LogError("[CUSTOM ISLANDS] " + Item + " has no model"); return; } if (!l.Ready) return; shown = true;
			var go = new GameObject("CI_" + Item) { layer = Layer }; go.transform.SetParent(transform, false); MonsterShape s = l.Shape; var bones = new Transform[s.Joints.Length]; pieces = new Transform[PetKinds.TrayHolds];
			for (int i = 0; i < bones.Length; i++)
			{
				var j = new GameObject(s.Joints[i]) { layer = Layer }; bones[i] = j.transform; int up = s.Parents[i]; bones[i].SetParent(up < 0 ? go.transform : bones[up], false); bones[i].localPosition = up < 0 ? s.Binds[i] : s.Binds[i] - s.Binds[up]; int n; if (s.Joints[i].Length == 2 && s.Joints[i][0] == 'f' && int.TryParse(s.Joints[i].Substring(1), out n) && n < pieces.Length) pieces[n] = bones[i];
			}
			SkinnedMeshRenderer r = go.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = l.Mesh; r.bones = bones; r.rootBone = go.transform; r.quality = SkinQuality.Bone1; r.updateWhenOffscreen = false; r.skinnedMotionVectors = false; r.localBounds = l.Mesh.bounds; r.sharedMaterial = l.Material; Fill(0);
			OccupyingComponent o = GetComponentInChildren<OccupyingComponent>(true); if (o != null) try { AccessTools.Method(typeof(OccupyingComponent), "Awake").Invoke(o, null); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] " + Item + ": Raft doesn't know its model: " + e.Message); }
		}

		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; Network_Player me = RAPI.GetLocalPlayer(); if (hints == null || me == null || !Placed) return; if (IsBed) { hints.ShowText(PetWorld.BedSays(this), 0, true, 0); return; } int n = PetWorld.Holds(Index); string holds = Label + ": " + n + " of " + PetKinds.TrayHolds; ItemInstance h = me.Inventory.GetSelectedHotbarItem(); Item_Base i = h != null ? h.baseItem : null;
			if (n >= PetKinds.TrayHolds) { hints.ShowText(holds + " - full", 0, true, 0); return; }
			if (!PetWorld.Fits(i, Meat)) { hints.ShowText(holds + (Meat ? " - hold meat or fish to put it in" : " - hold vegetables, fruit or mushrooms to put them in"), 0, true, 0); return; }
			hints.ShowText("Put in " + i.settings_Inventory.DisplayName + " (" + n + " of " + PetKinds.TrayHolds + ")", CustomNote.InteractKey, 0, 0, true); if (!CustomNote.InteractPressed() || Time.time < wait) return; wait = Time.time + 0.25f; PetWorld.Put(this, i);
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }
		/// <summary>Tests: used by this machine's player with what is in the hand.</summary>
		internal bool UseForTest() { ItemInstance h = RAPI.GetLocalPlayer().Inventory.GetSelectedHotbarItem(); if (h == null || !PetWorld.Fits(h.baseItem, Meat) || PetWorld.Holds(Index) >= PetKinds.TrayHolds) return false; PetWorld.Put(this, h.baseItem); return true; }
	}

	/// <summary>Something an animal has laid down: lies on the raft until somebody takes it.</summary>
	public sealed class PetGift : MonoBehaviour, IRaycastable
	{
		public PetWorld.Laid Thing; float wait;
		/// <summary>How much room it takes as it lies there (before its turn).</summary>
		public Vector3 Size = new Vector3(0.3f, 0.3f, 0.3f);
		public void At() { transform.localPosition = Thing.At; transform.localRotation = Quaternion.Euler(0f, Thing.Turn, 0f); }

		public static PetGift Make(PetWorld.Laid g)
		{
			Transform pivot = PetBody.Pivot; var go = new GameObject("CI_PetGift_" + g.Item); go.transform.SetParent(pivot, false); go.transform.localPosition = g.At; go.transform.localRotation = Quaternion.Euler(0f, g.Turn, 0f); PetGift p = go.AddComponent<PetGift>(); p.Thing = g;
			Item_Base item = ItemManager.GetItemByName(g.Item); try { if (ItemModels.Put(go.transform, item, 0.30f)) p.Size = ItemModels.Size; } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] " + g.Item + " can't be shown: " + e.Message); }
			var h = new GameObject("Take") { layer = LayerMask.NameToLayer("RaycastInteractable") }; h.transform.SetParent(go.transform, false); var b = h.AddComponent<BoxCollider>(); b.isTrigger = true; b.center = new Vector3(0f, 0.11f, 0f); b.size = new Vector3(0.36f, 0.24f, 0.36f); h.AddComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { p }); return p;
		}
		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; Item_Base i = ItemManager.GetItemByName(Thing.Item); if (hints == null || i == null) return; hints.ShowText("Pick up " + i.settings_Inventory.DisplayName, CustomNote.InteractKey, 0, 0, true);
			if (!CustomNote.InteractPressed() || Time.time < wait) return; wait = Time.time + 1f; hints.HideDisplayTexts(); PetWorld.Pick(Thing);
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }
	}

	/// <summary>How an item looks lying there: as Raft shows it in a hand or as a block, made as big as wanted; else a little sack.</summary>
	public static class ItemModels
	{
		/// <summary>Tests: where the last one came from.</summary>
		public static string Last = "";
		/// <summary>The size of the last one as it lies.</summary>
		public static Vector3 Size;
		static readonly Dictionary<Mesh, Vector3[]> points = new Dictionary<Mesh, Vector3[]>();

		/// <summary>A mesh's points, from the graphics card where Raft keeps them only there; if that fails the corners of its box.</summary>
		internal static Vector3[] Points(Mesh m)
		{
			Vector3[] p; if (points.TryGetValue(m, out p)) return p;
			try
			{
				if (m.isReadable) p = m.vertices; else if (m.HasVertexAttribute(VertexAttribute.Position) && m.GetVertexAttributeFormat(VertexAttribute.Position) == VertexAttributeFormat.Float32 && m.GetVertexAttributeDimension(VertexAttribute.Position) >= 3)
				{
					int n = m.vertexCount, from = m.GetVertexAttributeOffset(VertexAttribute.Position); using (GraphicsBuffer b = m.GetVertexBuffer(m.GetVertexAttributeStream(VertexAttribute.Position))) { int stride = b.stride; var raw = new byte[b.count * stride]; b.GetData(raw); var q = new Vector3[n]; Bounds box = m.bounds; box.Expand(box.size.magnitude * 0.02f + 0.001f); bool good = true; for (int i = 0; i < n; i++) { q[i] = new Vector3(BitConverter.ToSingle(raw, i * stride + from), BitConverter.ToSingle(raw, i * stride + from + 4), BitConverter.ToSingle(raw, i * stride + from + 8)); if (!box.Contains(q[i])) { good = false; break; } } if (good) p = q; }
				}
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] the points of " + m.name + " can't be read: " + e.Message); }
			if (p == null || p.Length == 0) { p = new Vector3[8]; for (int i = 0; i < 8; i++) p[i] = m.bounds.center + Vector3.Scale(m.bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)); } points[m] = p; return p;
		}
		static Bounds Box(List<Vector3> l, Quaternion turn) { var b = new Bounds(turn * l[0], Vector3.zero); foreach (Vector3 v in l) b.Encapsulate(turn * v); return b; }
		static float Bulk(Bounds b) { return (b.size.x + 0.001f) * (b.size.y + 0.001f) * (b.size.z + 0.001f); }

		public static bool Put(Transform on, Item_Base item, float size)
		{
			if (NewFish.Lay(on, item, size)) { Last = "fish"; NewFish.Kind fish = NewFish.Of(item.UniqueName); float s = Mathf.Min(size, fish.Length); Size = new Vector3(s * 0.6f, Mathf.Max(0.02f, fish.Half * 2f * s), s); return true; }
			GameObject from = InHand(item); Last = "hand"; if (from == null || !Any(from)) { from = null; Block b = item != null && item.settings_buildable != null ? item.settings_buildable.GetBlockPrefab(0) : null; if (b != null && Any(b.gameObject)) { from = b.gameObject; Last = "block"; } }
			if (from == null) { from = Traverse.Create(typeof(PickupObjectManager)).Field("dropboxPrefabStatic").GetValue<GameObject>(); Last = "sack"; if (from == null || !Any(from)) { Last = "none"; return false; } }
			var root = new GameObject("Model"); root.transform.SetParent(on, false); Matrix4x4 back = from.transform.worldToLocalMatrix; var all = new List<Vector3>(); Quaternion main = Quaternion.identity; float most = 0f;
			foreach (Renderer r in from.GetComponentsInChildren<Renderer>(true))
			{
				Mesh m = MeshOf(r); if (m == null || !Shown(r.transform, from.transform)) continue; var g = new GameObject(r.name); g.transform.SetParent(root.transform, false); Matrix4x4 at = back * r.transform.localToWorldMatrix; g.transform.localPosition = at.GetColumn(3); g.transform.localRotation = at.rotation; g.transform.localScale = at.lossyScale;
				g.AddComponent<MeshFilter>().sharedMesh = m; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = r.sharedMaterials;
				foreach (Vector3 v in Points(m)) all.Add(at.MultiplyPoint3x4(v)); float bulk = Bulk(new Bounds(Vector3.zero, Vector3.Scale(m.bounds.size, at.lossyScale))); if (Mathf.Abs(bulk) > most) { most = Mathf.Abs(bulk); main = at.rotation; }
			}
			if (all.Count == 0) { Last = "none"; UnityEngine.Object.Destroy(root); return false; }
			// on its flattest side; one that is held at a slant in the hand lies by its own sides, not by the hand's
			Quaternion own = Quaternion.identity; Bounds round = Box(all, own), other = Box(all, Quaternion.Inverse(main)); if (Bulk(other) < Bulk(round) * 0.97f) { own = Quaternion.Inverse(main); round = other; }
			Vector3 e = round.size; Quaternion lie = e.x < e.y && e.x < e.z ? Quaternion.Euler(0f, 0f, 90f) : e.z < e.y && e.z < e.x ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity; float big = Mathf.Max(e.x, Mathf.Max(e.y, e.z)), k = big > 0.0001f ? Mathf.Min(size / big, big < 0.12f ? 1.6f : size / big) : 1f, low = Mathf.Min(e.x, Mathf.Min(e.y, e.z)) * 0.5f * k;
			root.transform.localRotation = lie * own; root.transform.localScale = Vector3.one * k; root.transform.localPosition = lie * (-round.center * k) + Vector3.up * (low + 0.004f); Vector3 s2 = lie * e * k; Size = new Vector3(Mathf.Abs(s2.x), Mathf.Abs(s2.y), Mathf.Abs(s2.z)); return true;
		}

		static bool Any(GameObject g) { return g.GetComponentsInChildren<Renderer>(true).Any(r => MeshOf(r) != null && Shown(r.transform, g.transform)); }
		static bool Shown(Transform t, Transform top) { for (; t != null && t != top; t = t.parent) if (!t.gameObject.activeSelf) return false; return true; }
		static Mesh MeshOf(Renderer r) { if (r is SkinnedMeshRenderer) return ((SkinnedMeshRenderer)r).sharedMesh; MeshFilter f = r is MeshRenderer ? r.GetComponent<MeshFilter>() : null; return f != null ? f.sharedMesh : null; }

		static GameObject InHand(Item_Base item)
		{
			if (item == null) return null; Network_Player me = RAPI.GetLocalPlayer(); UseItemController c = me != null && me.PlayerItemManager != null ? me.PlayerItemManager.useItemController : null; if (c == null) return null;
			var d = Traverse.Create(c).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>(); ItemConnection k; return d != null && d.TryGetValue(item.UniqueName, out k) && k != null ? k.obj : null;
		}
	}
}
