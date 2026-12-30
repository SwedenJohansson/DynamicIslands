using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The twenty raft trophies (what each is: TrophySpecs; how they are sculpted: tools/monsters, "sculpt trophy"): things a player gets
	/// for finishing an island of The Drowned Gambit (the first fourteen) or finds hidden on one (the last six), and puts on the raft to look at;
	/// and the ten decorations hidden in caves (DI_Decor...), which are the same in everything but their name, indexes and loot preset.
	/// Each is a copy of Raft's world globe (so Raft places it on floors, foundations and tables, picks it up again and saves it), made by
	/// ExtraUpgrades like the Cosmetics - never crafted, learned or shown at a table - with its own model instead of the globe's.
	///   - Item indexes 29500-29519 and 29590-29599 (TrophySpecs.IndexOf); they must never change.
	///   - Only looks: nothing is sent between players, nothing but Raft's own block is saved.
	/// </summary>
	public static class Trophies
	{
		public const string BaseName = "Placeable_WorldGlobe";
		/// <summary>How many of them (the first) are given for finishing islands; the other trophies lie hidden.</summary>
		public const int Earned = 14;
		/// <summary>The chest loot preset (ContentCatalog.LootPresets): the hidden ones.</summary>
		public static readonly string[] PresetLoot = TrophySpecs.All.Take(TrophySpecs.Trophies).Skip(Earned).Select(s => s.Name + "*1").ToArray();
		/// <summary>The chest loot preset Decorations: the ten from the caves.</summary>
		public static readonly string[] PresetDecor = TrophySpecs.All.Skip(TrophySpecs.Trophies).Select(s => s.Name + "*1").ToArray();

		internal static List<ExtraUpgrades.Upgrade> Defs()
		{
			var l = new List<ExtraUpgrades.Upgrade>();
			for (int i = 0; i < TrophySpecs.All.Length; i++)
			{
				TrophySpecs.Spec s = TrophySpecs.All[i];
				l.Add(new ExtraUpgrades.Upgrade { Index = TrophySpecs.IndexOf(i), Name = s.Name, BaseName = BaseName, Display = s.Display, Description = s.Text + (s.Tune ? " Place it on the raft and use it for a tune." : " Place it on the raft."),
					Tint = Color.white, Whiten = true, CostFactor = 1, Icon = s.Model, Trophy = s, PrefabSetup = go => Prefab(go, s), Finish = NoPaint });
			}
			return l;
		}

		/// <summary>An item with a model of its own on the globe's block, that isn't one of the trophies (the trading post's goods, ShopGoods).</summary>
		internal static ExtraUpgrades.Upgrade Like(int index, TrophySpecs.Spec s, string text, Action<GameObject> more)
		{
			return new ExtraUpgrades.Upgrade { Index = index, Name = s.Name, BaseName = BaseName, Display = s.Display, Description = text, Tint = Color.white, ShineColor = Color.white, Whiten = true, CostFactor = 1, Icon = s.Model, Trophy = s, Cosmetic = true,
				PrefabSetup = go => { Prefab(go, s); if (more != null) more(go); }, Finish = NoPaint };
		}

		public static IEnumerable<ExtraUpgrades.Upgrade> All { get { return ExtraUpgrades.CosmeticItems.Where(u => u.Trophy != null); } }

		/// <summary>The globe off the block, its box round ours. (The same box: the block and its overlap check know it.)</summary>
		static void Prefab(GameObject go, TrophySpecs.Spec s)
		{
			int layer = go.layer;
			foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) { layer = r.gameObject.layer; MeshFilter f = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (f != null) UnityEngine.Object.DestroyImmediate(f); }
			AdvancedCollision hold = go.GetComponentInChildren<AdvancedCollision>(true); BoxCollider box = hold != null ? hold.GetComponent<BoxCollider>() : null;
			if (box != null)
			{
				// (a little over the ground, as the globe's: it must not overlap the floor it stands on)
				// (one whose model reaches under the floor could never be put down: red everywhere)
				const float Lift = 0.03f; Vector3 middle = s.Middle, size = s.Size; float under = Lift + Mathf.Max(0f, size.y / 2f - middle.y); middle.y += under / 2f; size.y -= under;
				box.center = box.transform.InverseTransformPoint(go.transform.TransformPoint(middle)); Vector3 k = box.transform.localScale; box.size = new Vector3(size.x / k.x, size.y / k.y, size.z / k.z);
			}
			else Debug.LogWarning("[CUSTOM ISLANDS] " + s.Display + ": the globe has no box");
			TrophyModel m = go.AddComponent<TrophyModel>(); m.Trophy = s.Name; m.Layer = layer;
		}

		/// <summary>Their paint is in their own pictures: a brush would only waste the player's.</summary>
		static void NoPaint(Item_Base i) { if (i.settings_buildable != null) Traverse.Create(i.settings_buildable).Field("primaryPaintAxis").SetValue(Axis.None); }

		[ConsoleCommand(name: "Trophies", docs: "The twenty raft trophies and the ten cave decorations: Trophies = the list and whether each is registered; Trophies give = one of each to this player - tests")]
		public static void TrophiesCommand(string[] args)
		{
			foreach (ExtraUpgrades.Upgrade u in All) Debug.Log("[CUSTOM ISLANDS] Trophy " + u.Name + " (" + u.Index + "): " + u.Display + (u.Item != null ? "" : " - NOT registered"));
			if (args != null && args.Length > 0 && args[0] == "give") Debug.Log("[CUSTOM ISLANDS] Trophies given: " + string.Join(", ", TriggerZone.Give(All.Where(u => u.Item != null).Select(u => new KeyValuePair<string, int>(u.Name, 1))).ToArray()));
		}
	}

	/// <summary>A trophy's model on its block (also on the one that shows where it will stand): put there when its files are read, then moved joint by
	/// joint, its glow and its light turned up at night. Still, and dark, when the camera is far away. Makes no garbage.</summary>
	public sealed class TrophyModel : MonoBehaviour
	{
		/// <summary>The item's name (Raft copies the block, and these with it).</summary>
		public string Trophy; public int Layer;
		const float Awake40 = 40f;
		static readonly int Emission = Shader.PropertyToID("_EmissionColor");

		sealed class Part { public Transform T; public Vector3 Rest; public TrophySpecs.Move[] Moves, Used; }

		TrophySpecs.Spec spec; Part[] parts; Renderer[] shown; MaterialPropertyBlock mine; Block block; Light lamp; bool failed, near = true, night; float level, was = -1f, look, seed; ShopUse use;

		public TrophySpecs.Spec Spec { get { return spec ?? (spec = TrophySpecs.Find(Trophy)); } }
		/// <summary>What is shown, or null while it isn't there yet (tests).</summary>
		public Renderer[] Shown { get { return shown; } }
		public Light Lamp { get { return lamp; } }
		public bool Failed { get { return failed; } }

		void Update()
		{
			if (failed) return;
			if (shown == null) { Show(); if (shown == null) return; }
			float t = Time.time;
			if (t >= look)
			{
				look = t + 0.5f; Camera c = Camera.main; near = c == null || (c.transform.position - transform.position).sqrMagnitude < Awake40 * Awake40; night = NightDanger.IsNight;
				bool lit = near && night && spec.LightColor != 0 && block != null && block.hasBeenPlaced;
				if (lit && lamp == null) lamp = MakeLamp(); if (lamp != null && lamp.enabled != lit) lamp.enabled = lit;
			}
			if (!near) return;
			float used = use != null ? use.Weight : 0f; t += seed; for (int i = 0; i < parts.Length; i++) Put(parts[i], t, used, use != null ? use.Since : 0f);
			level = Mathf.MoveTowards(level, night ? spec.GlowNight : spec.GlowDay, Time.deltaTime * 0.5f); float live = Life(t), glow = level * live;
			if (Mathf.Abs(glow - was) > 0.012f) { was = glow; var e = new Color(1.6f * glow, 1.6f * glow, 1.6f * glow); for (int i = 0; i < shown.Length; i++) { shown[i].GetPropertyBlock(mine); mine.SetColor(Emission, e); shown[i].SetPropertyBlock(mine); } }
			if (lamp != null && lamp.enabled) { lamp.intensity = spec.LightPower * live; if (disco) Dance(t); }
		}

		static void Put(Part p, float time, float used, float since)
		{
			Quaternion turn = Quaternion.identity; Vector3 at = p.Rest; float size = 1f;
			for (int i = 0; i < p.Moves.Length; i++) { Quaternion q; Vector3 off; float k; TrophySpecs.At(p.Moves[i], time, out q, out off, out k); turn = q * turn; at += off; size *= k; }
			// (being used: its other movements come over these, and go again)
			if (used > 0f) for (int i = 0; i < p.Used.Length; i++) { Quaternion q; Vector3 off; float k; TrophySpecs.At(p.Used[i], since, out q, out off, out k); turn = Quaternion.Slerp(Quaternion.identity, q, used) * turn; at += off * used; size *= Mathf.Lerp(1f, k, used); }
			p.T.localPosition = at; p.T.localRotation = turn; p.T.localScale = new Vector3(size, size, size);
		}

		/// <summary>How its light lives, about 1.</summary>
		float Life(float t)
		{
			switch (spec.Glow)
			{
				case "candle": return 0.80f + 0.30f * Mathf.PerlinNoise(t * 3.1f, seed) + 0.10f * Mathf.Sin(t * 9.7f) * Mathf.PerlinNoise(t * 0.7f, 3f);
				case "pulse": return 0.80f + 0.20f * Mathf.Sin(t * 1.25f);
				case "storm":
					// (dim, and now and then two or three quick flashes)
					float k = t / 5.3f, u = (k - Mathf.Floor(k)) * 5.3f, late = 1.1f * Mathf.PerlinNoise(Mathf.Floor(k) * 0.73f, 5f); u -= late; float f = 0f;
					if (u > 0f && u < 0.9f) f = Mathf.Max(Mathf.Max(Flash(u, 0f), 0.7f * Flash(u, 0.17f)), Flash(u, 0.42f)); return 0.30f + 0.95f * f;
				default: return 1f;
			}
		}
		static float Flash(float u, float at) { u -= at; return u < 0f ? 0f : u < 0.03f ? u / 0.03f : Mathf.Clamp01(1f - (u - 0.03f) / 0.22f); }

		void Show()
		{
			if (Spec == null) { failed = true; return; }
			MonsterLooks.Look body = MonsterLooks.Want(spec.Model, true), clear = spec.Clear ? MonsterLooks.Want(spec.Model + "Clear", true) : null;
			if (body.Failed) { failed = true; Debug.LogError("[CUSTOM ISLANDS] " + spec.Display + " has no model"); return; }
			if (!body.Ready || (clear != null && !clear.Ready && !clear.Failed)) return;
			// (the same in every game, and not the same for two beside each other)
			Vector3 p = transform.localPosition; seed = Mathf.Repeat(p.x * 3.7f + p.y * 5.1f + p.z * 7.3f + 100f, 40f); block = GetComponent<Block>(); mine = new MaterialPropertyBlock();
			var root = new GameObject("Trophy"); root.layer = Layer; root.transform.SetParent(transform, false); root.transform.localScale = Vector3.one * spec.Scale;
			var moved = new List<Part>(); var made = new List<Renderer> { Hang(root.transform, body, moved, false) }; if (clear != null && clear.Ready && clear.Mesh != null && SystemInfo.SupportsTextureFormat(TextureFormat.DXT5)) made.Add(Hang(root.transform, clear, moved, true));
			parts = moved.ToArray(); foreach (Part x in parts) Put(x, seed, 0f, 0f); night = NightDanger.IsNight; level = night ? spec.GlowNight : spec.GlowDay; shown = made.ToArray(); Known();
			if (spec.Tune && block != null) gameObject.AddComponent<MusicBox>();
			if (spec.Use != "" && block != null) use = GetComponent<ShopUse>() ?? gameObject.AddComponent<ShopUse>(); disco = spec.Glow == "disco";
		}

		Renderer Hang(Transform root, MonsterLooks.Look l, List<Part> moved, bool clear)
		{
			var go = new GameObject(l.Name); go.layer = Layer; go.transform.SetParent(root, false); MonsterShape s = l.Shape; var bones = new Transform[s.Joints.Length];
			for (int i = 0; i < bones.Length; i++)
			{
				var j = new GameObject(s.Joints[i]); j.layer = Layer; bones[i] = j.transform; int up = s.Parents[i]; bones[i].SetParent(up < 0 ? go.transform : bones[up], false); bones[i].localPosition = up < 0 ? s.Binds[i] : s.Binds[i] - s.Binds[up];
				// (the pieces of three in a row are put by their board: ThreeBlock)
				if (spec == TrophySpecs.Board) continue;
				TrophySpecs.Move[] m = spec.Moving.Where(x => x.Joint == s.Joints[i]).ToArray(), u = spec.Using.Where(x => x.Joint == s.Joints[i]).ToArray(); if (m.Length + u.Length > 0) moved.Add(new Part { T = bones[i], Rest = bones[i].localPosition, Moves = m, Used = u });
			}
			SkinnedMeshRenderer r = go.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = l.Mesh; r.bones = bones; r.rootBone = go.transform; r.quality = SkinQuality.Bone2; r.updateWhenOffscreen = false; r.skinnedMotionVectors = false;
			Bounds b = l.Mesh.bounds; float most = 0.05f; foreach (TrophySpecs.Move m in spec.Moving) if (m.How == TrophySpecs.How.Puff || m.How == TrophySpecs.How.Whiff) most = Mathf.Max(most, m.Amount + 0.05f); b.Expand(2f * (clear ? most : 0.10f)); r.localBounds = b;
			r.sharedMaterial = l.Material; r.shadowCastingMode = clear ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = !clear; return r;
		}

		/// <summary>Raft's block looked for its renderers when it was made (for its green and red while it is placed, and the red when it is taken down): again, now that there are some.</summary>
		void Known()
		{
			OccupyingComponent o = GetComponentInChildren<OccupyingComponent>(true); if (o == null) return;
			try { AccessTools.Method(typeof(OccupyingComponent), "Awake").Invoke(o, null); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] " + spec.Display + ": Raft doesn't know its model: " + e.Message); }
		}

		Light MakeLamp()
		{
			var go = new GameObject("Light"); go.transform.SetParent(transform, false); go.transform.localPosition = spec.LightAt; Light l = go.AddComponent<Light>(); int c = spec.LightColor;
			l.type = LightType.Point; l.color = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255); l.range = spec.LightRange; l.intensity = spec.LightPower; l.shadows = LightShadows.None; l.bounceIntensity = 0f; if (disco) l.cookie = Spots(); return l;
		}

		#region The mirror ball's light

		bool disco; static Cubemap spots;
		/// <summary>The colours go round, and the spots with the ball.</summary>
		void Dance(float t) { lamp.color = Color.HSVToRGB(Mathf.Repeat(t * 0.045f, 1f), 0.45f, 1f); lamp.transform.localRotation = Quaternion.Euler(0f, t * 17f % 360f, 0f); }

		/// <summary>What the ball throws round: some light everywhere, and in it bright round spots in rows (made once).</summary>
		static Cubemap Spots()
		{
			if (spots != null) return spots;
			const int N = 64; spots = new Cubemap(N, TextureFormat.RGBA32, false) { name = "DI_MirrorSpots", hideFlags = HideFlags.DontUnloadUnusedAsset, filterMode = FilterMode.Bilinear }; var px = new Color[N * N];
			for (int f = 0; f < 6; f++)
			{
				for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
				{
					float a = (x + 0.5f) / N * 2f - 1f, b = 1f - (y + 0.5f) / N * 2f; Vector3 d = f == 0 ? new Vector3(1f, b, -a) : f == 1 ? new Vector3(-1f, b, a) : f == 2 ? new Vector3(a, 1f, -b) : f == 3 ? new Vector3(a, -1f, b) : f == 4 ? new Vector3(a, b, 1f) : new Vector3(-a, b, -1f); d.Normalize();
					const float Row = 13f; float up = Mathf.Asin(d.y) * Mathf.Rad2Deg, row = Mathf.Round(up / Row), round = Mathf.Cos(row * Row * Mathf.Deg2Rad); int many = Mathf.Max(1, Mathf.RoundToInt(20f * round)); float on = 360f / many;
					float at = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + row * 47f, 360f), side = (at / on - Mathf.Round(at / on)) * on * round, high = up - row * Row, far = Mathf.Sqrt(side * side + high * high);
					float s = 0.22f + 0.78f * Mathf.Clamp01((4.6f - far) / 1.6f); px[y * N + x] = new Color(s, s, s, s);
				}
				spots.SetPixels(px, (CubemapFace)f);
			}
			spots.Apply(false); return spots;
		}

		#endregion
	}

	/// <summary>The music box: used, it plays a short waltz on Raft's own piano, high up. Only the one who used it hears it.</summary>
	public sealed class MusicBox : MonoBehaviour, IRaycastable
	{
		const string Piano = "event:/raft/piano"; const float Beat = 0.36f;
		/// <summary>Three beats a bar: Raft's piano keys (1 to 24, white keys, 8 and 15 are C), 0: the last one rings on. Under them the first note of each bar.</summary>
		static readonly int[] High = { 17, 19, 22, 21, 0, 19, 20, 18, 20, 19, 0, 0, 18, 20, 22, 21, 19, 17, 16, 19, 18, 17, 0, 0, 17, 19, 22, 24, 23, 22, 20, 22, 21, 22, 0, 0 };
		static readonly int[] Low = { 8, 12, 11, 8, 11, 10, 12, 8, 8, 12, 12, 8 };
		readonly List<FMOD.Studio.EventInstance> ringing = new List<FMOD.Studio.EventInstance>();
		Block block; Coroutine playing; bool ready;
		public bool Playing { get { return playing != null; } }

		void Update()
		{
			// (the one that only shows where it will stand can't be used)
			if (ready) return; if (block == null) block = GetComponent<Block>(); if (block == null || !block.hasBeenPlaced) return;
			ready = true; try { GameObject h = CustomNote.InteractHolder(gameObject); h.GetComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { this }); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The music box can't be used: " + e.Message); }
		}

		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; if (playing != null) return;
			if (hints != null) hints.ShowText("Wind up", CustomNote.InteractKey, 0, 0, true);
			if (!CustomNote.InteractPressed()) return; if (hints != null) hints.HideDisplayTexts(); Play();
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }

		public void Play() { if (playing == null && isActiveAndEnabled) playing = StartCoroutine(Tune()); }

		IEnumerator Tune()
		{
			var wait = new WaitForSeconds(Beat);
			for (int i = 0; i < High.Length; i++)
			{
				bool bar = i % 3 == 0; if (bar) { while (ringing.Count > 4) Stop(0); Note(Low[i / 3], 0.28f); }
				if (High[i] > 0) Note(High[i], 0.42f); yield return wait;
			}
			yield return new WaitForSeconds(1.2f); while (ringing.Count > 0) Stop(0); playing = null;
		}

		void Note(int key, float loud)
		{
			try
			{
				FMOD.Studio.EventInstance n = FMODUnity.RuntimeManager.CreateInstance(Piano); n.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(transform.position)); n.setVolume(loud);
				n.setParameterByName("pitch", key); n.start(); n.setParameterByName("pitch", key); ringing.Add(n);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The music box: " + e.Message); }
		}
		void Stop(int i) { try { ringing[i].stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT); ringing[i].release(); } catch { } ringing.RemoveAt(i); }
		void OnDisable() { while (ringing.Count > 0) Stop(0); playing = null; }
	}
}
