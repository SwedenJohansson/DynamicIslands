using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>What a player has called an animal. Raft writes, saves and sends it (its own name tag); here it is only made safe to show.</summary>
	public static class PetNames
	{
		/// <summary>Raft's own limit on a clucker's tag, should the tag not say.</summary>
		public const int Longest = 10;
		static readonly Regex tags = new Regex("<[^<>]*>");

		/// <summary>One short line without tags, control letters or doubled spaces; empty: no name.</summary>
		public static string Clean(string raw, int most = Longest)
		{
			if (string.IsNullOrEmpty(raw)) return ""; if (raw.Length > 400) raw = raw.Substring(0, 400); string s = raw; for (int i = 0; i < 8; i++) { string t = tags.Replace(s, ""); if (t == s) break; s = t; }
			var b = new StringBuilder(); foreach (char c in s)
			{
				if (c == '<' || c == '>') continue; UnicodeCategory k = char.GetUnicodeCategory(c); if (k == UnicodeCategory.Format || k == UnicodeCategory.PrivateUse) continue;
				if (char.IsControl(c) || char.IsWhiteSpace(c)) { if (b.Length > 0 && b[b.Length - 1] != ' ') b.Append(' '); } else b.Append(c);
			}
			s = b.ToString().Trim(); if (s.Length > most) s = s.Substring(0, char.IsHighSurrogate(s[most - 1]) ? most - 1 : most).Trim(); return s;
		}
		/// <summary>The most letters its tag takes.</summary>
		public static int Most(TextWriterObject t) { int n = t != null ? t.maxLineCharacterCount : 0; return n > 0 ? n : Longest; }

		#region Who is looked at

		static int frame = -1; static PetBody looked; static float nextWall; static PetBody wallFor; static bool wall;
		/// <summary>Tests: this one, whoever looks where.</summary>
		internal static PetBody LookedForTest;
		/// <summary>The named animal this player looks at, from as far as a name can be read.</summary>
		public static PetBody Looked
		{
			get
			{
				if (LookedForTest != null) return LookedForTest; if (frame == Time.frameCount) return looked; frame = Time.frameCount; looked = null; Camera cam = Camera.main; if (cam == null) return null; Vector3 eye = cam.transform.position, dir = cam.transform.forward; float least = 0f;
				foreach (PetBody b in PetBody.All)
				{
					if (b == null || b.Dead || !b.Tame || b.Name == null) continue; Vector3 d = b.Middle - eye; float a = Vector3.Dot(d, dir); if (a < 0.2f || a > 10f) continue;
					float off = (d - dir * a).magnitude - (0.12f + 0.035f * a + 0.5f * Mathf.Max(b.Kind.Height, b.Kind.Length * 0.8f) * b.Scale); if (off < least) { least = off; looked = b; }
				}
				if (looked == null) return null; if (wallFor != looked || Time.time > nextWall) { wallFor = looked; nextWall = Time.time + 0.2f; wall = Between(eye, looked) != null; }
				if (wall) looked = null; return looked;
			}
		}
		static readonly RaycastHit[] between = new RaycastHit[24];
		/// <summary>What hides an animal from an eye. Not itself, a player or another animal, nor what one sees over or through: an aquarium, a bed, a tray.</summary>
		internal static Collider Between(Vector3 eye, PetBody b)
		{
			Vector3 d = b.Middle - eye; int n = Physics.RaycastNonAlloc(eye, d.normalized, between, d.magnitude, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) { Collider c = between[i].collider; if (c == null || c.transform.IsChildOf(b.transform) || c.GetComponentInParent<Network_Player>() != null || c.GetComponentInParent<PetBody>() != null || c.GetComponentInParent<AquaTank>() != null || c.GetComponentInParent<PetThing>() != null) continue; return c; }
			return null;
		}

		#endregion
	}

	/// <summary>
	/// Raft's own name tag on one of our animals: its ring round the neck and its plate, with the name on it, hanging from that (PetTagFit says where), from the
	/// day the animal is tame, as on Raft's own. And the name in the air over the animal a player looks at.
	/// </summary>
	public sealed class PetTag
	{
		readonly PetBody body; readonly Transform tag, ring; readonly TMPro.TextMeshPro text; readonly PetTagFit fit; readonly MonsterShape shape; readonly PetTagFit.Hang hang = new PetTagFit.Hang(); GameObject over; TMPro.TextMeshPro letters; string shown;

		#region Raft's tag, taken in two

		/// <summary>In the tag's own space: the ring's middle, and the way out of it to the head; the hole in the plate, and the side the name is on.</summary>
		static readonly Vector3 RingMiddle = new Vector3(0.0002f, 0.0015f, 0.0001f), RingAxis = new Vector3(0f, 0.6370f, 0.7708f), RingUp = new Vector3(0f, 0.7708f, -0.6370f), PlateFront = new Vector3(-0.5895f, 0f, 0.8078f), Hole = new Vector3(-0.0135f, -0.0560f, 0.0492f);
		const float RingRound = 0.0755f;
		sealed class Parts { public Mesh Plate; public Vector3[] At, Normal; public Vector4[] Tangent; public Vector2[] Uv; public int[] Ring; public readonly Dictionary<string, Mesh> Rings = new Dictionary<string, Mesh>(); }
		static Parts parts; static bool tried;
		/// <summary>Tests: whether Raft's tag could be taken in two (else it is worn in one piece).</summary>
		internal static bool InTwo { get { return parts != null; } }

		static Parts Take(Mesh m)
		{
			if (tried) return parts; tried = true;
			try
			{
				int n = m.vertexCount; if (m.subMeshCount != 1 || m.vertexBufferCount != 1 || n > 5000) throw new Exception(n + " points in " + m.vertexBufferCount + " streams"); byte[] raw, index; int stride;
				using (GraphicsBuffer b = m.GetVertexBuffer(0)) { stride = b.stride; raw = new byte[b.count * stride]; b.GetData(raw); } using (GraphicsBuffer b = m.GetIndexBuffer()) { index = new byte[b.count * b.stride]; b.GetData(index); }
				Func<VertexAttribute, int, float[]> read = (a, dim) =>
				{
					if (!m.HasVertexAttribute(a) || m.GetVertexAttributeFormat(a) != VertexAttributeFormat.Float32 || m.GetVertexAttributeDimension(a) < dim) throw new Exception("its " + a + " in another form"); int o = m.GetVertexAttributeOffset(a); var v = new float[n * dim]; for (int i = 0; i < n; i++) Buffer.BlockCopy(raw, i * stride + o, v, i * dim * 4, dim * 4); return v;
				};
				float[] p = read(VertexAttribute.Position, 3), q = read(VertexAttribute.Normal, 3), g = read(VertexAttribute.Tangent, 4), u = read(VertexAttribute.TexCoord0, 2); bool small = m.indexFormat == IndexFormat.UInt16; SubMeshDescriptor sub = m.GetSubMesh(0); var tri = new int[sub.indexCount];
				for (int i = 0; i < tri.Length; i++) tri[i] = sub.baseVertex + (small ? BitConverter.ToUInt16(index, (sub.indexStart + i) * 2) : BitConverter.ToInt32(index, (sub.indexStart + i) * 4));
				var x = new Parts { At = new Vector3[n], Normal = new Vector3[n], Tangent = new Vector4[n], Uv = new Vector2[n] }; for (int i = 0; i < n; i++) { x.At[i] = new Vector3(p[3 * i], p[3 * i + 1], p[3 * i + 2]); x.Normal[i] = new Vector3(q[3 * i], q[3 * i + 1], q[3 * i + 2]); x.Tangent[i] = new Vector4(g[4 * i], g[4 * i + 1], g[4 * i + 2], g[4 * i + 3]); x.Uv[i] = new Vector2(u[2 * i], u[2 * i + 1]); }
				// what hangs together: the piece that reaches lowest is the plate
				var same = new Dictionary<string, int>(); var of = new int[n]; for (int i = 0; i < n; i++) { string k = x.At[i].ToString("F4"); int had; if (!same.TryGetValue(k, out had)) same[k] = had = i; of[i] = had; } Func<int, int> root = null; root = i => { while (of[i] != i) i = of[i]; return i; };
				for (int i = 0; i < tri.Length; i += 3) { int a = root(tri[i]); of[root(tri[i + 1])] = a; of[root(tri[i + 2])] = a; } int lowest = root(tri[0]); float low = float.MaxValue; foreach (int i in tri) if (x.At[i].y < low) { low = x.At[i].y; lowest = root(i); }
				var plate = new List<int>(); var ringTris = new List<int>(); for (int i = 0; i < tri.Length; i += 3) (root(tri[i]) == lowest ? plate : ringTris).AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] }); if (plate.Count == 0 || ringTris.Count == 0 || low > -0.2f) throw new Exception("it is one piece");
				if (ringTris.Any(i => Mathf.Abs((x.At[i] - RingMiddle).magnitude - RingRound) > 0.03f)) throw new Exception("its ring is another"); x.Ring = ringTris.ToArray();
				x.Plate = new Mesh { name = "CI_PetPlate", vertices = x.At, normals = x.Normal, tangents = x.Tangent, uv = x.Uv, triangles = plate.ToArray() }; x.Plate.RecalculateBounds(); parts = x;
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] Raft's name tag stays in one piece: " + e.Message); }
			return parts;
		}

		/// <summary>The ring laid round a kind's neck, on the fur, and skinned to the same joints: it goes along with the neck in every pose.</summary>
		static Mesh RingOf(string kind, PetTagFit f, Mesh skin)
		{
			Mesh m; if (parts.Rings.TryGetValue(kind, out m) && m != null) return m; Func<Vector3, Vector3> own = v => new Vector3(v.x, Vector3.Dot(v, RingUp), Vector3.Dot(v, RingAxis)); var uv = new float[parts.Uv.Length * 2]; for (int i = 0; i < parts.Uv.Length; i++) { uv[2 * i] = parts.Uv[i].x; uv[2 * i + 1] = parts.Uv[i].y; }
			PetTagFit.Rope r = f.Bake(parts.At.Select(p => own(p - RingMiddle)).ToArray(), parts.Normal.Select(own).ToArray(), uv, parts.Ring); var to = new Vector2[r.At.Length]; var w = new BoneWeight[r.At.Length];
			for (int i = 0; i < to.Length; i++) { to[i] = new Vector2(r.Uv[2 * i], r.Uv[2 * i + 1]); w[i] = new BoneWeight { boneIndex0 = r.Joints[4 * i], boneIndex1 = r.Joints[4 * i + 1], boneIndex2 = r.Joints[4 * i + 2], boneIndex3 = r.Joints[4 * i + 3], weight0 = r.Weights[4 * i], weight1 = r.Weights[4 * i + 1], weight2 = r.Weights[4 * i + 2], weight3 = r.Weights[4 * i + 3] }; }
			m = new Mesh { name = "CI_PetRing_" + kind, vertices = r.At, normals = r.Normal, uv = to, triangles = r.Triangles, boneWeights = w, bindposes = skin.bindposes }; m.RecalculateTangents(); m.RecalculateBounds(); parts.Rings[kind] = m; return m;
		}

		#endregion

		public static PetTag Make(PetBody b, Transform tag, MonsterShape shape)
		{
			if (tag == null || b.Holder == null) return null; try { PetTagFit f = PetTagFit.Of(b.Kind.Name, shape); if (f == null) return null; return new PetTag(b, tag, f, shape); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] [pets] The " + b.Kind.Label + "'s name tag: " + e); return null; }
		}

		PetTag(PetBody b, Transform t, PetTagFit f, MonsterShape m)
		{
			body = b; tag = t; fit = f; shape = m; text = t.GetComponentInChildren<TMPro.TextMeshPro>(true); tag.SetParent(b.Holder, false); MeshFilter mf = t.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.sharedMesh != null && (text == null || x.transform != text.transform)); MeshRenderer worn = mf != null ? mf.GetComponent<MeshRenderer>() : null;
			if (mf == null || worn == null || Take(mf.sharedMesh) == null) return; mf.sharedMesh = parts.Plate;
			// (made small, the letters would lie so near the plate that they flicker in it)
			if (text != null) text.transform.localPosition += PlateFront * 0.004f;
			var r = new GameObject("CI_PetRing"); r.layer = mf.gameObject.layer; r.transform.SetParent(b.Holder, false); var s = r.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = RingOf(b.Kind.Name, f, b.Skin.sharedMesh); s.sharedMaterials = worn.sharedMaterials; s.bones = b.Skin.bones; s.rootBone = b.Skin.rootBone; s.quality = SkinQuality.Bone4; s.updateWhenOffscreen = false; s.localBounds = b.Skin.localBounds; r.SetActive(false); ring = r.transform;
		}

		/// <summary>After the animal's own movement: the tag along with it.</summary>
		public void Step(MonsterRig rig, float dt, bool free)
		{
			bool on = tag.gameObject.activeSelf; if (ring != null && ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on); if (!on) return; hang.Step(fit, rig, dt, free, body.Moves != null && body.Moves.Mood == PetMood.Sleep);
			if (ring == null) { Quaternion q = hang.RingTurn * Quaternion.Inverse(Quaternion.LookRotation(RingAxis, RingUp)); float k = (fit.Wide + fit.High) * 0.5f / RingRound; tag.localRotation = q; tag.localScale = Vector3.one * k; tag.localPosition = hang.RingAt - q * RingMiddle * k; return; }
			Quaternion p = hang.PlateTurn * Quaternion.Inverse(Quaternion.LookRotation(PlateFront, Vector3.up)); tag.localRotation = p; tag.localScale = Vector3.one * fit.Size; tag.localPosition = hang.PlateAt - p * Hole * fit.Size;
		}

		public void Hide() { if (ring != null) ring.gameObject.SetActive(false); if (over != null) over.SetActive(false); }

		/// <summary>Tests: how far the plate stands out from hanging straight down.</summary>
		internal float Out { get { return hang.Out; } }
		/// <summary>How high the plate's lower end is over the animal's floor.</summary>
		/// <summary>How the ring lies on the fur as the animal holds itself now (metres, in the animal's own full size); for the tests, it looks at the whole body.</summary>
		internal PetTagFit.Lie Lies() { return fit.Measure(shape, body.Moves.Rig); }

		/// <summary>From the plate's eye to the ring (metres, own size). Less than 0: the ring is in the shell, out of sight.</summary>
		internal float Loop { get { return hang.InShell > 0f ? -1f : fit.LoopGap(body.Moves.Rig, hang.PlateAt); } }
		internal float PlateLow { get { return (hang.PlateAt.y - PetTagFit.PlateLong * fit.Size * Mathf.Cos(hang.Out * Mathf.Deg2Rad)) * body.Scale; } }
		internal string Written { get { return text != null ? text.text : null; } }
		internal string InTheAir { get { return over != null && over.activeSelf && letters != null ? letters.text : null; } }
		internal Vector3 PlateMiddle { get { return ring == null ? tag.position : body.Holder.TransformPoint(hang.PlateAt + hang.PlateTurn * Vector3.down * PetTagFit.PlateLong * 0.5f * fit.Size); } }
		internal Vector3 PlateFace { get { return body.Holder.rotation * (hang.PlateTurn * Vector3.forward); } }

		#region The name in the air

		/// <summary>Over the animal this player looks at, turned to them; high: how far over its floor it starts.</summary>
		public void Over(bool on, Vector3 eye, float high)
		{
			string name = on ? body.Name : null; if (name == null || text == null) { if (over != null && over.activeSelf) over.SetActive(false); return; } if (over == null) Letters(); if (!over.activeSelf) over.SetActive(true); if (shown != name) letters.text = shown = name;
			Vector3 at = body.Holder.position + Vector3.up * high; float size = 1.5f * Mathf.Clamp((at - eye).magnitude / 5f, 1f, 1.8f); over.transform.position = at; over.transform.rotation = Quaternion.LookRotation(at - eye, Vector3.up); over.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, body.transform.lossyScale.x));
		}
		static bool said;
		void Letters()
		{
			over = UnityEngine.Object.Instantiate(text.gameObject, body.transform, false); over.name = "CI_PetName"; letters = over.GetComponent<TMPro.TextMeshPro>(); letters.enableWordWrapping = false; letters.richText = false; letters.alignment = TMPro.TextAlignmentOptions.Center;
			// (Raft's letters here take the light, and the sky made them blue on a blue sea: the plain letters)
			try { Material m = letters.fontMaterial; Shader plain = Shader.Find("TextMeshPro/Distance Field") ?? Shader.Find("TextMeshPro/Mobile/Distance Field"); if (plain != null && m.shader != plain) { if (!said) { said = true; Debug.Log("[CUSTOM ISLANDS] [pets] name letters: " + m.shader.name + " -> " + plain.name); } m.shader = plain; } if (m.HasProperty("_FaceColor")) m.SetColor("_FaceColor", Color.white); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] name letters: " + e.Message); }
			letters.color = new Color(1f, 0.96f, 0.86f); letters.outlineColor = new Color32(40, 28, 20, 255); letters.outlineWidth = 0.22f;
		}

		#endregion
	}

	/// <summary>What is written on the tag of one of our animals, by a player here or elsewhere or from the save: made safe first. Raft's other signs stay as they are.</summary>
	[HarmonyPatch(typeof(TextWriterObject), "SetText")]
	static class PetNamePatch
	{
		static void Prefix(TextWriterObject __instance, ref string __0) { Make(__instance, ref __0); }
		internal static void Make(TextWriterObject t, ref string s) { if (PetBody.All.Count == 0 || t == null || string.IsNullOrEmpty(s)) return; try { if (t.GetComponentInParent<PetBody>(true) != null) s = PetNames.Clean(s, PetNames.Most(t)); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [pets] a name: " + e.Message); } }
	}
	[HarmonyPatch(typeof(TextWriterObject), "SetTextFiltered")]
	static class PetNameSentPatch { static void Prefix(TextWriterObject __instance, ref string __0) { PetNamePatch.Make(__instance, ref __0); } }

	/// <summary>
	/// Raft's window for writing on tags and signs. Closing it switches its text field off, the field says that its writing has ended, and Raft finishes a second
	/// time in the middle of the first: that one sends the text and forgets the tag, and the first then breaks off on the forgotten tag. Here it is finished once.
	/// And for our animals: a cancelled name leaves the old one, and the window closes if the animal dies or is gone.
	/// </summary>
	[HarmonyPatch(typeof(TextWriterManager), "Button_Finished")]
	static class PetWriteFinishPatch
	{
		internal static bool Busy;
		static bool Prefix(TextWriterObject ___currentTextWriterObj, ref bool __state) { if (Busy || ___currentTextWriterObj == null) return false; __state = Busy = true; return true; }
		static void Finalizer(bool __state) { if (!__state) return; Busy = false; PetWriteStartPatch.Forget(); }
	}
	[HarmonyPatch(typeof(TextWriterManager), "StartWriting")]
	static class PetWriteStartPatch
	{
		internal static TextWriterObject Tag; internal static PetBody Pet; static string had;
		static void Postfix(TextWriterObject __0, TextWriterObject ___currentTextWriterObj) { if (__0 == null || __0 != ___currentTextWriterObj || ReferenceEquals(Tag, __0)) return; Forget(); PetBody b = PetBody.All.Count > 0 ? __0.GetComponentInParent<PetBody>(true) : null; if (b == null) return; Tag = __0; Pet = b; had = __0.GetText(); }
		internal static void Forget() { Tag = null; Pet = null; had = null; }
		internal static void Back() { if (Tag != null) Tag.SetText(had ?? "", false); Forget(); }
	}
	[HarmonyPatch(typeof(TextWriterManager), "AbortTyping")]
	static class PetWriteAbortPatch { static void Postfix(TextWriterObject ___currentTextWriterObj) { if (___currentTextWriterObj == null) PetWriteStartPatch.Back(); } }
	[HarmonyPatch(typeof(TextWriterManager), "Update")]
	static class PetWriteGonePatch
	{
		static void Postfix(TextWriterManager __instance, ref TextWriterObject ___currentTextWriterObj, Network_Player ___localPlayer, CanvasHelper ___canvas)
		{
			if (ReferenceEquals(PetWriteStartPatch.Tag, null) || PetWriteStartPatch.Tag != null && PetWriteStartPatch.Pet != null && !PetWriteStartPatch.Pet.Dead) return;
			if (__instance.IsWriting) { __instance.AbortTyping(); return; }
			PetWriteStartPatch.Forget(); ___currentTextWriterObj = null; if (___localPlayer != null) { if (!___localPlayer.CarryingComponent.IsCarrying) PlayerItemManager.IsBusy = false; ___localPlayer.PersonController.IsMovementFree = true; } if (___canvas != null && CanvasHelper.ActiveMenu == MenuType.TextWriter) { ___canvas.CloseMenu(MenuType.TextWriter); }
		}
	}
}
