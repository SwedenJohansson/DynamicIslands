using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The old computer: a beige machine of the nineties for a table, a shelf or the floor, sold at the trading post (ShopGoods). The use key sits the player down at its
	/// screen (OldComputerWindow); what it keeps is the world's (OldComputers). Its screen shines while somebody uses it and a while after. Placed as the globe is, whose block it copies.
	/// </summary>
	public sealed class OldComputer : MonoBehaviour, IRaycastable
	{
		public const string Item = "DI_OldComputer", Model = "OldComputer"; public const int ItemIndex = 29537;
		/// <summary>The model is this much smaller than its file, and moved back so that the box is round its middle.</summary>
		internal const float Scale = .44f, Back = -.024f; static readonly Vector3 boxSize = new Vector3(.466f, .435f, .506f), boxMiddle = new Vector3(0f, .2175f, 0f);
		public static readonly List<OldComputer> All = new List<OldComputer>();
		/// <summary>The one the player sits at; null: none.</summary>
		public static OldComputer Current { get { return OldComputerWindow.IsOpen ? OldComputerWindow.At : null; } }

		#region The item

		static List<Upgrade> items;
		/// <summary>As ExtraUpgrades.Everything wants it: bought, never crafted.</summary>
		public static List<Upgrade> Items
		{
			get
			{
				return items ?? (items = new List<Upgrade> { new Upgrade {
					Index = ItemIndex, Name = Item, BaseName = Trophies.BaseName, Display = "Old computer", Description = "Fished up, dried in the sun and still running, nobody knows on what. Put it on a table or the floor and sit down at it.", Tint = Color.white, ShineColor = Color.white, Gear = true, Plain = true, Icon = Model,
					CostFactor = 0, OwnCost = "", PrefabSetup = go => { int layer = Stand(go, boxSize, boxMiddle); go.AddComponent<OldComputer>().Layer = layer; }, Finish = NoPaint }, OldComputerFrame.New() });
			}
		}
		internal static void NoPaint(Item_Base i) { if (i.settings_buildable != null) Traverse.Create(i.settings_buildable).Field("primaryPaintAxis").SetValue(Axis.None); }
		static bool Is(Item_Base i) { return i != null && (i.UniqueName == Item || i.UniqueName == OldComputerFrame.Item); }

		/// <summary>The block: the globe off, its building box as big as the machine, and a solid box (as Aquarium.Stand). Returns the layer its model lies on.</summary>
		internal static int Stand(GameObject go, Vector3 size, Vector3 middle)
		{
			int layer = go.layer; foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) { layer = r.gameObject.layer; MeshFilter f = r.GetComponent<MeshFilter>(); DestroyImmediate(r); if (f != null) DestroyImmediate(f); }
			foreach (LODGroup l in go.GetComponentsInChildren<LODGroup>(true)) DestroyImmediate(l);
			AdvancedCollision hold = go.GetComponentInChildren<AdvancedCollision>(true); BoxCollider box = hold != null ? hold.GetComponent<BoxCollider>() : null; float lift = .03f; if (box != null) lift = Mathf.Clamp(go.transform.InverseTransformPoint(box.transform.TransformPoint(box.center - new Vector3(0f, box.size.y / 2f, 0f))).y, lift, .08f); size.y -= lift; middle.y += lift / 2f;
			if (box != null) { Vector3 k = box.transform.localScale; box.center = box.transform.InverseTransformPoint(go.transform.TransformPoint(middle)); box.size = new Vector3(size.x / k.x, size.y / k.y, size.z / k.z); } else Warn("the globe has no box");
			int solid = go.layer; foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger && c != box) { solid = c.gameObject.layer; break; } else if (!c.isTrigger) solid = c.gameObject.layer;
			var s = new GameObject("CI_ComputerSolid") { layer = solid }; s.transform.SetParent(go.transform, false); s.transform.localScale = Unscaled(go.transform.localScale); BoxCollider b = s.AddComponent<BoxCollider>(); b.center = middle; b.size = size - Vector3.one * .02f; b.enabled = false; Block block = go.GetComponent<Block>();
			if (block != null) block.onoffColliders = (block.onoffColliders ?? new Collider[0]).Where(c => c != null).Concat(new Collider[] { b }).ToArray(); else b.enabled = true; return layer;
		}
		static Vector3 Unscaled(Vector3 s) { return s.x != 0f && s.y != 0f && s.z != 0f ? new Vector3(1f / s.x, 1f / s.y, 1f / s.z) : Vector3.one; }
		internal static void Warn(string s) { Debug.LogWarning("[CUSTOM ISLANDS] [computer] " + s); }

		#endregion

		/// <summary>The layer its model lies on (Raft copies the block, and this with it).</summary>
		public int Layer;
		Block block; Transform root; MeshRenderer body, glass; Texture2D picture; Material shine; Light lamp; bool failed, ready, far; float look, wait; int drawn = -1; bool own;
		public bool Placed { get { return block != null && block.hasBeenPlaced; } }
		public uint Index { get { return block != null ? block.ObjectIndex : 0u; } }
		public Block Block { get { return block; } }
		public OldComputers.Machine State { get { return Placed && Index != 0 ? OldComputers.Of(Index) : null; } }
		/// <summary>In front of its screen, and which way it looks.</summary>
		public Vector3 Front { get { return transform.TransformPoint(Vector3.Scale(new Vector3(0f, .29f, .1f), Unscaled(transform.localScale))); } }
		/// <summary>Tests: its model, its lit screen, its light.</summary>
		internal Renderer Shown { get { return body; } } internal bool Lit { get { return glass != null && glass.enabled; } } internal Light Lamp { get { return lamp; } }

		void OnEnable() { if (!All.Contains(this)) All.Add(this); PcOs.WarmUp(); }
		void OnDisable() { All.Remove(this); }
		void OnDestroy() { All.Remove(this); if (picture != null) Destroy(picture); if (shine != null) Destroy(shine); }

		/// <summary>Four times a second at most: nothing here costs a frame.</summary>
		void Update()
		{
			if (failed || Time.time < look) return; look = Time.time + .25f; if (block == null) block = GetComponent<Block>(); if (body == null) { Show(); if (body == null) return; } if (Placed && !ready && Index != 0) { ready = true; Usable(gameObject, boxSize, boxMiddle, this); }
			Camera c = Camera.main; far = c != null && (c.transform.position - transform.position).sqrMagnitude > 30f * 30f; OldComputers.Machine s = State; bool on = s != null && s.Shining && !far;
			// (a letter lies there for the player here: it blinks, on a dark screen too)
			bool letter = s != null && !far && s.User == 0 && Post() && (int)(Time.time * 2f) % 2 == 0, own1 = own && OldComputerWindow.IsOpen && OldComputerWindow.At == this;
			if ((on || letter) && glass == null) MakeGlass(); if (glass == null) return; if (letter != posted) { posted = letter; Texture t = letter ? Envelope() : picture; shine.SetTexture("_MainTex", t); shine.SetTexture("_EmissionMap", t); } if (glass.enabled != (on || letter)) glass.enabled = on || letter; bool night = on && NightDanger.IsNight; if (night && lamp == null) MakeLamp(); if (lamp != null && lamp.enabled != night) lamp.enabled = night;
			if (on && !own1 && drawn != s.Data.Version && Time.time - s.Changed > .3f) { drawn = s.Data.Version; own = false; Put(PcOs.Still(s.Data).Px); }
		}
		bool posted; static float postAt = -9f; static bool post; static Texture2D envelope;
		/// <summary>Is there a letter the player here hasn't read? Asked twice a second at most, for all of them.</summary>
		static bool Post() { if (Time.time > postAt + .5f || Time.time < postAt) { postAt = Time.time; string kept = OldComputers.Kept(PcMail.Key); post = kept.Length > 0 && PcMail.Unread(kept, PcData.Name(PrivateStorage.NameOf(OldComputers.Me))) > 0; } return post; }
		/// <summary>Tests: the letter is on its screen now.</summary>
		internal bool Letter { get { return posted && glass != null && glass.enabled; } }
		static Texture2D Envelope()
		{
			if (envelope != null) return envelope; var g = new PcScreen(PcOs.W, PcOs.H); PcScreen i = PcArt.Icon("post"); g.Fill(0, 0, PcOs.W, PcOs.H, 0x0A2A34); for (int y = 0; y < i.H; y++) for (int x = 0; x < i.W; x++) { uint p = i.Px[y * i.W + x]; if (p >> 24 != 0) g.Fill(PcOs.W / 2 - i.W * 5 + x * 10, PcOs.H / 2 - i.H * 5 + y * 10, 10, 10, (int)((p & 0xFF) << 16 | p & 0xFF00 | p >> 16 & 0xFF)); }
			envelope = new Texture2D(PcOs.W, PcOs.H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "CI_ComputerLetter", hideFlags = HideFlags.DontUnloadUnusedAsset }; envelope.SetPixelData(g.Px, 0); envelope.Apply(true); return envelope;
		}
		/// <summary>Its screen shows this picture (640 x 480, the first row on top).</summary>
		internal void Put(uint[] px) { if (glass == null) { if (root == null) return; MakeGlass(); } picture.SetPixelData(px, 0); picture.Apply(true); }
		/// <summary>The player leaves it: it goes on showing what was on it.</summary>
		internal void Leave(uint[] px) { Put(px); OldComputers.Machine s = State; own = true; if (s != null) drawn = s.Data.Version; }

		void Show()
		{
			MonsterLooks.Look l = MonsterLooks.Want(Model, true); if (l.Failed) { failed = true; Debug.LogError("[CUSTOM ISLANDS] The old computer has no model"); return; } if (!l.Ready) return;
			body = Dress(this, Layer, Scale, new Vector3(0f, 0f, Back), l); root = body.transform.parent;
		}

		/// <summary>The model on a block, so much smaller than its file, and Raft told of it (the green ghost, the outline).</summary>
		internal static MeshRenderer Dress(MonoBehaviour on, int layer, float scale, Vector3 at, MonsterLooks.Look l)
		{
			Transform root = new GameObject("CI_Model") { layer = layer }.transform; root.SetParent(on.transform, false); root.localScale = Unscaled(on.transform.lossyScale); var go = new GameObject("Body") { layer = layer }; go.transform.SetParent(root, false); go.transform.localScale = Vector3.one * scale; go.transform.localPosition = at;
			go.AddComponent<MeshFilter>().sharedMesh = l.Mesh; MeshRenderer body = go.AddComponent<MeshRenderer>(); body.sharedMaterial = l.Material;
			OccupyingComponent o = on.GetComponentInChildren<OccupyingComponent>(true); if (o != null) try { AccessTools.Method(typeof(OccupyingComponent), "Awake").Invoke(o, null); } catch (Exception e) { Warn("Raft doesn't know its model: " + e.Message); } return body;
		}

		static Mesh pane; static Texture2D flat;
		/// <summary>The picture on its screen, a hair in front of the dark glass of the model.</summary>
		void MakeGlass()
		{
			if (pane == null) { const float hx = .280f, hy = .210f; pane = new Mesh { name = "CI_ComputerScreen", vertices = new[] { new Vector3(hx, hy, 0f), new Vector3(-hx, hy, 0f), new Vector3(-hx, -hy, 0f), new Vector3(hx, -hy, 0f) }, normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward }, uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, hideFlags = HideFlags.DontUnloadUnusedAsset }; flat = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.DontUnloadUnusedAsset }; flat.SetPixel(0, 0, new Color(0f, 0f, 0f, .75f)); flat.Apply(); }
			picture = new Texture2D(PcOs.W, PcOs.H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "CI_ComputerPicture" };
			shine = new Material(body.sharedMaterial) { name = "CI_ComputerScreen" }; shine.SetTexture("_MainTex", picture); shine.color = new Color(.35f, .35f, .35f); if (shine.HasProperty("_BumpMap")) { shine.SetTexture("_BumpMap", null); shine.DisableKeyword("_NORMALMAP"); } if (shine.HasProperty("_MetallicGlossMap")) { shine.SetTexture("_MetallicGlossMap", flat); shine.EnableKeyword("_METALLICGLOSSMAP"); }
			shine.EnableKeyword("_EMISSION"); shine.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; shine.SetTexture("_EmissionMap", picture); shine.SetColor("_EmissionColor", new Color(.8f, .8f, .8f));
			var go = new GameObject("Screen") { layer = Layer }; go.transform.SetParent(body.transform, false); go.transform.localPosition = new Vector3(0f, .650f, .1735f); go.AddComponent<MeshFilter>().sharedMesh = pane; glass = go.AddComponent<MeshRenderer>(); glass.sharedMaterial = shine; glass.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; glass.enabled = false;
		}
		void MakeLamp() { var go = new GameObject("Light"); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(0f, .30f, .26f); lamp = go.AddComponent<Light>(); lamp.type = LightType.Point; lamp.shadows = LightShadows.None; lamp.bounceIntensity = 0f; lamp.color = new Color(.55f, .9f, .92f); lamp.range = 1.6f; lamp.intensity = .55f; }

		#region The use key

		/// <summary>The use key works on this block.</summary>
		internal static void Usable(GameObject on, Vector3 size, Vector3 middle, IRaycastable what)
		{
			try { GameObject h = CustomNote.InteractHolder(on); h.transform.localScale = Unscaled(on.transform.localScale); BoxCollider b = h.GetComponent<BoxCollider>(); b.center = middle; b.size = size + Vector3.one * .02f; h.GetComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { what }); }
			catch (Exception e) { Warn("it can't be used: " + e.Message); }
		}
		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; if (hints == null || !Placed || OldComputerWindow.IsOpen) return; OldComputers.Machine s = State; if (s == null) return;
			if (s.User != 0 && s.User != OldComputers.Me) { hints.ShowText("Old computer\n" + PrivateStorage.NameOf(s.User) + " is using it", 0, true, 0); return; }
			hints.ShowText("Old computer\nSit down at it", CustomNote.InteractKey, 0, 0, true); if (!CustomNote.InteractPressed() || Time.time < wait || Time.frameCount <= OldComputerWindow.ClosedFrame + 2) return; wait = Time.time + .4f; hints.HideDisplayTexts(); OldComputerWindow.OpenFor(this);
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }

		#endregion

		/// <summary>It stands on tables and shelves too, wherever Raft's candles do.</summary>
		[HarmonyPatch(typeof(SO_BlockQuadType), "AcceptsBlock")]
		static class OldComputerSurfacePatch { static void Postfix(SO_BlockQuadType __instance, Item_Base __0, ref bool __result) { if (__result || !Is(__0)) return; try { __result = ChessBoard.TakesLikes(__instance); } catch (Exception e) { Warn("Surface check: " + e.Message); } } }
		/// <summary>Only on what lies flat.</summary>
		[HarmonyPatch(typeof(BlockQuad), "AcceptsBlock")]
		static class OldComputerFlatPatch { static void Postfix(Item_Base __0, Vector3 __1, ref bool __result) { if (__result && __1.y < .7f && Is(__0)) __result = false; } }
		/// <summary>Taken down: what is on it waits for the next one that is put down.</summary>
		[HarmonyPatch(typeof(BlockCreator), "DestroyBlock")]
		static class OldComputerDestroyPatch { static void Prefix(Block __0) { if (__0 == null || !Raft_Network.IsHost || !Is(__0.buildableItem)) return; try { OldComputers.TakenDown(__0.ObjectIndex); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [computer] Taking it down: " + e); } } }
		/// <summary>No key of the keyboard is Raft's while somebody types on it.</summary>
		[HarmonyPatch(typeof(MyInput), "CanGetInput", MethodType.Getter)]
		static class OldComputerKeysPatch { static void Postfix(ref bool __result) { if (OldComputerWindow.IsOpen) __result = false; } }
	}
}
