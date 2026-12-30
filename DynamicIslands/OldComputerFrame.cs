using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The pixel frame: a small standing frame that shows a picture painted on one of the world's old computers, sold at the trading post (ShopGoods). The use key hangs the next one.
	/// It keeps a copy of its own (OldComputers.Hung), so the picture stays when the one on the disk is thrown away. Built and placed as the computer is (OldComputer.Stand).
	/// </summary>
	public sealed class OldComputerFrame : MonoBehaviour, IRaycastable
	{
		public const string Item = "DI_PixelFrame", Model = "PixelFrame"; public const int ItemIndex = 29539;
		const float Scale = .52f, Back = .035f; static readonly Vector3 boxSize = new Vector3(.52f, .392f, .19f), boxMiddle = new Vector3(0f, .196f, 0f);
		public static readonly List<OldComputerFrame> All = new List<OldComputerFrame>();
		internal static Upgrade New() { return new Upgrade { Index = ItemIndex, Name = Item, BaseName = Trophies.BaseName, Display = "Pixel frame", Description = "Shows what was painted on an old computer. Every dot of it.", Tint = Color.white, ShineColor = Color.white, Gear = true, Plain = true, Icon = Model,
			CostFactor = 0, OwnCost = "", PrefabSetup = go => { int layer = OldComputer.Stand(go, boxSize, boxMiddle); go.AddComponent<OldComputerFrame>().Layer = layer; }, Finish = OldComputer.NoPaint }; }

		public int Layer; Block block; MeshRenderer body, sheet; Texture2D picture; Material cloth; bool failed, ready; float look, wait; PcFile shown;
		public bool Placed { get { return block != null && block.hasBeenPlaced; } }
		public uint Index { get { return block != null ? block.ObjectIndex : 0u; } }
		/// <summary>Tests: its model, and the picture it shows.</summary>
		internal Renderer Body { get { return body; } } internal PcFile Shown { get { return sheet != null && sheet.enabled ? shown : null; } }

		void OnEnable() { if (!All.Contains(this)) All.Add(this); }
		void OnDisable() { All.Remove(this); }
		void OnDestroy() { All.Remove(this); if (picture != null) Destroy(picture); if (cloth != null) Destroy(cloth); }

		void Update()
		{
			if (failed || Time.time < look) return; look = Time.time + .5f; if (block == null) block = GetComponent<Block>(); if (body == null) { Show(); if (body == null) return; } if (!Placed || Index == 0) return;
			if (!ready) { ready = true; OldComputer.Usable(gameObject, boxSize, boxMiddle, this); } PcFile f = OldComputers.HungIn(Index); if (!ReferenceEquals(f, shown)) { shown = f; Put(f); }
		}
		void Show()
		{
			MonsterLooks.Look l = MonsterLooks.Want(Model, true); if (l.Failed) { failed = true; Debug.LogError("[CUSTOM ISLANDS] The pixel frame has no model"); return; } if (!l.Ready) return;
			body = OldComputer.Dress(this, Layer, Scale, new Vector3(0f, 0f, Back), l);
		}

		static Mesh pane; static Texture2D flat;
		/// <summary>The picture lies a hair in front of the canvas of the model (tools/monsters/Models/Computer2.cs: PfMid, PfHalf, PfLean).</summary>
		void Put(PcFile f)
		{
			if (sheet == null)
			{
				if (f == null) return; const float hx = .402f, hy = .268f; if (pane == null) { pane = new Mesh { name = "CI_FramePicture", vertices = new[] { new Vector3(hx, hy, 0f), new Vector3(-hx, hy, 0f), new Vector3(-hx, -hy, 0f), new Vector3(hx, -hy, 0f) }, normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward }, uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, hideFlags = HideFlags.DontUnloadUnusedAsset }; pane.RecalculateBounds(); }
				if (flat == null) { flat = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.DontUnloadUnusedAsset, name = "CI_FrameDull" }; flat.SetPixel(0, 0, new Color(0f, 1f, 0f, .12f)); flat.Apply(false); }
				picture = new Texture2D(PcData.PictureW, PcData.PictureH, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "CI_FramePicture" };
				cloth = new Material(body.sharedMaterial) { name = "CI_FramePicture" }; cloth.SetTexture("_MainTex", picture); cloth.color = Color.white; if (cloth.HasProperty("_BumpMap")) { cloth.SetTexture("_BumpMap", null); cloth.DisableKeyword("_NORMALMAP"); } if (cloth.HasProperty("_MetallicGlossMap")) { cloth.SetTexture("_MetallicGlossMap", flat); cloth.EnableKeyword("_METALLICGLOSSMAP"); } if (cloth.HasProperty("_EmissionColor")) { cloth.SetColor("_EmissionColor", Color.black); cloth.DisableKeyword("_EMISSION"); }
				var go = new GameObject("Picture") { layer = Layer }; go.transform.SetParent(body.transform, false); go.transform.localRotation = Quaternion.Euler(-9f, 0f, 0f); go.transform.localPosition = new Vector3(0f, .010f, .060f) + go.transform.localRotation * new Vector3(0f, .365f, .0085f); go.AddComponent<MeshFilter>().sharedMesh = pane; sheet = go.AddComponent<MeshRenderer>(); sheet.sharedMaterial = cloth; sheet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
			sheet.enabled = f != null; if (f == null) return; var px = new uint[f.Dots.Length]; for (int i = 0; i < px.Length; i++) px[i] = PcScreen.Dot(PcLook.Sixteen[f.Dots[i] & 15]); picture.SetPixelData(px, 0); picture.Apply(true);
		}

		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; if (hints == null || !Placed || OldComputerWindow.IsOpen) return; string say = "Pixel frame"; if (shown != null) { string n = shown.Name; int dot = n.LastIndexOf('.'); say = "\"" + (dot > 0 ? n.Substring(0, dot) : n) + "\" by " + shown.By; }
			if (!OldComputers.AnyPicture(Index)) { hints.ShowText(say + (shown != null ? "" : "\nPaint a picture on an old computer first"), 0, true, 0); return; }
			hints.ShowText(say + (shown != null ? "\nHang another picture" : "\nHang a picture"), CustomNote.InteractKey, 0, 0, true); if (!CustomNote.InteractPressed() || Time.time < wait) return; wait = Time.time + .4f; look = 0f; OldComputers.HangNext(Index);
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }
	}

	/// <summary>What hangs in the pixel frames (by the number of their block), and documents that go from one computer to another. Saved as @pcframe=block:computer.document:the picture's line.</summary>
	public static partial class OldComputers
	{
		internal sealed class Hanging { public uint From; public int Id; public PcFile File; internal bool Met; internal float Lost; }
		const int FramesMost = 60; static readonly Dictionary<uint, Hanging> hung = new Dictionary<uint, Hanging>();
		internal static Hanging Hung(uint frame) { Hanging h; return hung.TryGetValue(frame, out h) ? h : null; }
		public static PcFile HungIn(uint frame) { Hanging h = Hung(frame); return h != null ? h.File : null; }

		static List<KeyValuePair<uint, PcFile>> pictures = new List<KeyValuePair<uint, PcFile>>(); static float picturesAt = -9f;
		/// <summary>All pictures of the world's computers but those in a bin, always in the same order.</summary>
		static List<KeyValuePair<uint, PcFile>> Pictures(bool now) { if (now || Time.time > picturesAt + 1f || Time.time < picturesAt) { picturesAt = Time.time; pictures = machines.Values.OrderBy(m => m.Index).SelectMany(m => m.Data.Files.Values.Where(f => f.Picture && f.Place != PcFile.Bin).OrderBy(f => f.Id).Select(f => new KeyValuePair<uint, PcFile>(m.Index, f))).ToList(); } return pictures; }
		/// <summary>Is there another one to hang (or a newer one of the same)?</summary>
		internal static bool AnyPicture(uint frame) { List<KeyValuePair<uint, PcFile>> l = Pictures(false); Hanging h = Hung(frame); return h == null ? l.Count > 0 : l.Any(p => p.Key != h.From || p.Value.Id != h.Id || p.Value.Stamp != h.File.Stamp); }
		/// <summary>The player here wants the next one in it (the same again when it was painted on since).</summary>
		internal static void HangNext(uint frame)
		{
			List<KeyValuePair<uint, PcFile>> l = Pictures(true); if (l.Count == 0) return; Hanging h = Hung(frame); int at = h == null ? -1 : l.FindIndex(p => p.Key == h.From && p.Value.Id == h.Id); if (h != null && at < 0) at = l.FindLastIndex(p => p.Key < h.From || p.Key == h.From && p.Value.Id < h.Id);
			else if (at >= 0 && l[at].Value.Stamp != h.File.Stamp) at--; KeyValuePair<uint, PcFile> next = l[(at + 1) % l.Count]; if (Raft_Network.IsHost) Hang(frame, next.Key, next.Value.Id); else Ask("hang", frame, next.Key.ToString(Inv), "", next.Value.Id);
		}
		static bool Hang(uint frame, uint from, int id)
		{
			Machine m = Of(from); PcFile f = m != null ? m.Data.File(id) : null; if (f == null || !f.Picture || !OldComputerFrame.All.Any(x => x != null && x.Placed && x.Index == frame) || Hung(frame) == null && hung.Count >= FramesMost) return false;
			var h = hung[frame] = new Hanging { From = from, Id = id, File = f.Copy(), Met = true }; Send("frame", frame, Source(h), h.File.Line); SaveSoon(); return true;
		}
		static PcFile ReadFile(int id, string line) { try { return PcFile.Read(id, line); } catch (Exception) { return null; } }
		static string Source(Hanging h) { return h.From.ToString(Inv) + "." + h.Id.ToString(Inv); }
		static bool TakeFrame(uint frame, string source, string line)
		{
			string[] s = (source ?? "").Split('.'); uint from; int id; if (frame == 0 || s.Length != 2 || !uint.TryParse(s[0], NumberStyles.None, Inv, out from) || !PcFile.Int(s[1], PcData.IdMost, out id)) return false;
			PcFile f = ReadFile(id, line); if (f == null || !f.Picture) return false; hung[frame] = new Hanging { From = from, Id = id, File = f }; return true;
		}
		static IEnumerable<string> FrameLines() { return hung.Select(h => "@pcframe=" + h.Key.ToString(Inv) + ":" + Source(h.Value) + ":" + h.Value.File.Line); }
		static void Unhang(uint frame) { if (hung.Remove(frame)) { Send("bare", frame); SaveSoon(); } }
		static readonly List<uint> bare = new List<uint>();
		/// <summary>Host, twice a second: a frame that is no more keeps nothing.</summary>
		static void TickFrames()
		{
			if (hung.Count == 0) return; bare.Clear(); foreach (var h in hung) { bool there = false; for (int i = 0; i < OldComputerFrame.All.Count && !there; i++) { OldComputerFrame f = OldComputerFrame.All[i]; there = f != null && f.Placed && f.Index == h.Key; } if (there) { h.Value.Met = true; h.Value.Lost = 0f; } else { h.Value.Lost += .5f; if (h.Value.Lost > (h.Value.Met ? 2f : 60f) && inWorld > 5f && AnyBlock) bare.Add(h.Key); } }
			foreach (uint i in bare) Unhang(i);
		}

		#region From one computer to another

		/// <summary>A copy of a document of the player here goes to that computer, as its wallpaper too when asked.</summary>
		internal static void Give(uint to, PcFile f, bool wall) { if (f == null) return; if (Raft_Network.IsHost) Given(to, f.Line, wall); else Ask("give", to, "", f.Line, wall ? 1 : 0); }
		/// <summary>Host: it lies among the documents there, under a name of its own. False: that disk is full, or it isn't one.</summary>
		internal static bool Given(uint to, string line, bool wall)
		{
			Machine m = Of(to); if (m == null) return false; int id = m.Data.NextId; PcFile f = ReadFile(id, line); if (f == null || id == 0) return false;
			f.Place = PcFile.Documents; f.From = 0; f.Name = m.Data.Free(PcFile.Documents, f.Name); f = f.Copy(); if (!m.Data.Take("f" + id.ToString(Inv), f.Line)) return false; m.Changed = Time.time; Send("set", m.Index, "f" + id.ToString(Inv), m.Data.Text("f" + id.ToString(Inv)), 1);
			if (wall && f.Picture) { m.Data.Set.Own = id; m.Data.Version++; Send("set", m.Index, "c", m.Data.Text("c"), 1); } SaveSoon(); OldComputerWindow.Reread(m); return true;
		}

		#endregion
	}
}
