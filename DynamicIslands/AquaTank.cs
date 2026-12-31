using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// An aquarium on its block (also on the one that shows where it will stand): the model with its glass, the fish that swim in it (AquaSwim), bubbles,
	/// crumbs of food, its light at night, and what the player who looks at it reads and may do. What swims in it: AquaWorld; where each fish is at this
	/// moment every machine makes up for itself, nothing of it is sent. Everything is in the tank's own space, so it rides along with the raft.
	/// </summary>
	public sealed class AquaTank : MonoBehaviour, IRaycastable
	{
		public static readonly List<AquaTank> All = new List<AquaTank>();
		/// <summary>The item's name (Raft copies the block, and these with it), and the layer its model lies on.</summary>
		public string Item; public int Layer;

		/// <summary>A fish as it is seen. Two ways: Skin bends at three joints (and turns at its middle), Stiff is the same body that only turns to and fro as a whole.</summary>
		public sealed class Shown { public int Id; public AquaFish Fish; public AquaBodies.Body Body; public Transform Root; public Transform[] Bones; public SkinnedMeshRenderer Skin; public Renderer Stiff; internal float Age, Rank; internal bool Bends; internal Vector3 At0, At1; internal Quaternion Turn0, Turn1; }

		// What it costs: the fish swim in steps of a thirtieth of a second and glide between them; only the MostBending fish nearest to the player bend, and only
		// from near by (a bending mesh costs many times a still one); nothing moves when no camera sees the tank or from Quiet metres on; from there on its fish,
		// bubbles and light are away too (back within half a second, a little nearer, so that they don't flicker at the edge).
		static readonly int Emission = Shader.PropertyToID("_EmissionColor"); const float Quiet = 15f, Back = 14f, BendNear = 5f, BubblesNear = 8f, Beat = 1f / 30f; internal const int MostBending = 10, MostLights = 4;
		Block block; AquaSpecs.Tank spec; Transform root; Renderer[] shown; MaterialPropertyBlock mine; AquaSwim swim; Light lamp; bool failed, ready, far, night, gone; float look, away, left, level = -1f, was = -1f, wait; int version = -1; Bubbles bubbles;
		readonly List<Shown> fish = new List<Shown>();

		public bool Placed { get { return block != null && block.hasBeenPlaced; } }
		public uint Index { get { return block != null ? block.ObjectIndex : 0u; } }
		public Block Block { get { return block; } }
		public AquaSpecs.Tank Spec { get { return spec ?? (spec = AquaSpecs.All.FirstOrDefault(t => t.Name == Item)); } }
		public string Label { get { return Spec.Label; } }
		AquaWorld.Tank State { get { return Placed && Index != 0 ? AquaWorld.Of(Index) : null; } }
		/// <summary>Tests: its model, its fish, its swimming, its light; Always: it is awake wherever the camera is.</summary>
		internal Renderer[] Model { get { return shown; } }
		internal List<Shown> Fishes { get { return fish; } }
		internal AquaSwim Swim { get { return swim; } }
		internal Light Lamp { get { return lamp; } }
		internal Transform Root { get { return root; } }
		internal bool Asleep { get; private set; }
		internal static bool Always { get { return always; } set { always = value; LookAgain(); } } static bool always;
		/// <summary>Tests: that much further away than it is; all fish bend; what is hidden (1 fish, 2 bubbles, 4 lights, 8 the tanks themselves).</summary>
		internal static float TestAway; internal static bool TestBendAll; internal static int TestHide; internal static float TestSpeed = 1f;
		internal static void LookAgain() { foreach (AquaTank a in All) a.look = 0f; chosen = 0f; }
		/// <summary>Tests: how far it takes the player to be, and whether its fish are put away for that.</summary>
		internal float Away { get { return away; } }
		internal bool Far { get { return far; } }

		void OnEnable() { if (!All.Contains(this)) All.Add(this); }
		void OnDisable() { All.Remove(this); }
		void OnDestroy() { All.Remove(this); if (bubbles != null) bubbles.Gone(); }

		void Update()
		{
			if (block == null) block = GetComponent<Block>(); if (failed) return; if (shown == null) { Show(); if (shown == null) return; }
			if (Time.time >= look)
			{
				look = Time.time + .4f; night = NightDanger.IsNight; away = Always ? 0f : Distance(transform.position) + TestAway; far = away > (far ? Back : Quiet); Dress();
				if (Placed && !ready && Index != 0) { ready = true; Use(); }
			}
			AquaWorld.Tank s = State; if (s != null && (s.Version != version || waiting)) Sync(s);
			float to = night ? 1f : .30f; if (level < 0f) level = to; else if (level != to) level = Mathf.MoveTowards(level, to, Time.deltaTime * .5f);
			if (Mathf.Abs(level - was) > .012f) { was = level; var e = new Color(1.6f * level, 1.6f * level, 1.6f * level); for (int i = 0; i < shown.Length; i++) { shown[i].GetPropertyBlock(mine); mine.SetColor(Emission, e); shown[i].SetPropertyBlock(mine); } if (lamp != null) lamp.intensity = Spec.LampPower * level; }
			// (its glass throws no shadow: seen means seen by a camera, not by the sun)
			Asleep = far || !Always && (TestHide & 8) == 0 && !shown[shown.Length - 1].isVisible; if (Asleep) return; if (Time.time >= chosen) Choose(); Live(Mathf.Min(Time.deltaTime, .1f) * TestSpeed);
		}

		/// <summary>From the player or the camera, whichever is nearer (right after loading the camera may still be somewhere else).</summary>
		static float Distance(Vector3 p)
		{
			Camera c = Camera.main; Network_Player me = RAPI.GetLocalPlayer(); float d = c != null ? (c.transform.position - p).magnitude : 1e9f; if (me != null) d = Mathf.Min(d, (me.transform.position - p).magnitude); return d < 1e8f ? d : 0f;
		}
		/// <summary>What is there and what isn't, for how far away the player is and for the time of day.</summary>
		void Dress()
		{
			bool there = !far && (TestHide & 1) == 0; for (int i = 0; i < fish.Count; i++) if (fish[i].Root.gameObject.activeSelf != there) fish[i].Root.gameObject.SetActive(there);
			if (bubbles != null) bubbles.Show(!far && away < BubblesNear && (TestHide & 2) == 0); int before = 0; for (int i = 0; i < All.Count; i++) if (All[i].Placed && (All[i].away < away || All[i].away == away && i < All.IndexOf(this))) before++; bool lit = Placed && !far && night && before < MostLights && (TestHide & 4) == 0; if (lit && lamp == null) MakeLamp(); if (lamp != null && lamp.enabled != lit) lamp.enabled = lit;
			if (gone != ((TestHide & 8) != 0)) { gone = !gone; for (int i = 0; i < shown.Length; i++) shown[i].enabled = !gone; } if (shown.Length > 1) { var cast = far ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On; if (shown[0].shadowCastingMode != cast) shown[0].shadowCastingMode = cast; }
		}

		static float chosen; static readonly List<Shown> candidates = new List<Shown>(); static readonly Comparison<Shown> nearer = (a, b) => a.Rank.CompareTo(b.Rank);
		/// <summary>Which fish bend: of all tanks near by the nearest and largest ones, a few times a second.</summary>
		static void Choose()
		{
			chosen = Time.time + .25f; candidates.Clear();
			foreach (AquaTank a in All) for (int i = 0; i < a.fish.Count; i++) { Shown f = a.fish[i]; if (f.Bones == null) continue; if (TestBendAll) { Bend(f, true); continue; } if (a.far || a.Asleep || a.away > BendNear) { Bend(f, false); continue; } f.Rank = a.away - f.Fish.Length * 2f - (f.Bends ? .15f : 0f); candidates.Add(f); }
			candidates.Sort(nearer); for (int i = 0; i < candidates.Count; i++) Bend(candidates[i], i < MostBending);
		}
		static void Bend(Shown f, bool on) { if (f.Bends == on) return; f.Bends = on; f.Skin.enabled = on; f.Stiff.enabled = !on; }

		/// <summary>One frame: the water moves on when its next step is due, the fish glide from one step to the next.</summary>
		void Live(float dt)
		{
			left -= dt; bool moved = left <= 0f; while (left <= 0f) { left += Beat; swim.Step(Beat); for (int i = 0; i < fish.Count; i++) { Shown f = fish[i]; f.At0 = f.At1; f.Turn0 = f.Turn1; Aim(f); } } if (moved && bubbles != null) bubbles.Move(swim, root);
			float t = 1f - Mathf.Clamp01(left / Beat); for (int i = 0; i < fish.Count; i++) { Shown f = fish[i]; f.Root.localPosition = Vector3.LerpUnclamped(f.At0, f.At1, t); f.Root.localRotation = Quaternion.LerpUnclamped(f.Turn0, f.Turn1, t); }
		}
		/// <summary>Where a fish is after a step, and how it is bent. (Its middle joint is the fish itself.)</summary>
		static void Aim(Shown f)
		{
			AquaFish a = f.Fish; f.At1 = a.At; if (!f.Bends) { f.Turn1 = a.Turn * Quaternion.Euler(0f, AquaSwim.Sway(a, 1) * 1.8f, Mathf.Sin(a.Phase * .5f) * 2.5f); return; }
			f.Turn1 = a.Turn * Quaternion.AngleAxis(AquaSwim.Sway(a, 1), Vector3.up); f.Bones[0].localRotation = Quaternion.AngleAxis(AquaSwim.Sway(a, 0), Vector3.up); f.Bones[2].localRotation = Quaternion.AngleAxis(AquaSwim.Sway(a, 2), Vector3.up); f.Bones[3].localRotation = Quaternion.AngleAxis(AquaSwim.Sway(a, 3), Vector3.up);
		}
		static void Put(Shown f) { Aim(f); f.At0 = f.At1; f.Turn0 = f.Turn1; f.Root.localPosition = f.At1; f.Root.localRotation = f.Turn1; }

		/// <summary>Tests: a little time in the water at once, in steps of a twentieth of a second at most.</summary>
		internal void Move(float dt)
		{
			while (dt > 0f) { float s = Mathf.Min(dt, .05f); swim.Step(s); dt -= s; } for (int i = 0; i < fish.Count; i++) Put(fish[i]); if (bubbles != null) bubbles.Move(swim, root);
		}
		/// <summary>Tests: what a frame costs of our own.</summary>
		internal void LiveForTest(float dt) { Live(dt); }

		#region What swims in it

		bool waiting;
		/// <summary>The fish that came are put in, those that are gone taken out; young ones grow.</summary>
		void Sync(AquaWorld.Tank s)
		{
			if (version >= 0 && s.Meals != meals && s.Meals > 0) swim.Feed(); meals = s.Meals; version = s.Version; waiting = false; int came = 0;
			for (int i = fish.Count - 1; i >= 0; i--) if (s.Fish.All(x => x.Id != fish[i].Id)) { swim.Fish.Remove(fish[i].Fish); Destroy(fish[i].Root.gameObject); fish.RemoveAt(i); }
			foreach (AquaWorld.Fish x in s.Fish)
			{
				Shown f = fish.FirstOrDefault(y => y.Id == x.Id); AquaSpecs.Kind k = AquaSpecs.KindOf(x.Item); if (k == null) continue; // (a kind only a newer version knows: kept in the world's file, not shown)
				if (f != null) { if (Mathf.Abs(f.Age - x.Age) > .02f) { f.Age = x.Age; Size(f); } continue; }
				AquaBodies.Body b = AquaBodies.Of(k); if (b == null) { waiting = true; continue; } fish.Add(Hang(x, k, b)); came++;
			}
			if (came > 1) swim.Settle(); if (came > 0) { for (int i = 0; i < fish.Count; i++) Put(fish[i]); chosen = 0f; }
		}
		int meals = -1;

		float LengthOf(AquaSpecs.Kind k, float age) { return AquaSpecs.ShownLength(Spec, k) * Mathf.Lerp(.42f, 1f, age); }
		void Size(Shown f) { AquaBodies.Body b = f.Body; float l = LengthOf(f.Fish.Kind, f.Age); f.Fish.Grow(l, b.Front, b.Back, b.Up, b.Down, b.Side); f.Fish.NoseWide = b.NoseWide; f.Fish.TailWide = b.TailWide; f.Fish.NoseHigh = b.NoseHigh; f.Root.localScale = Vector3.one * (l * (b.Bends ? 1f : 1f / Mathf.Max(.0001f, b.Mesh.bounds.size.z))); }

		Shown Hang(AquaWorld.Fish x, AquaSpecs.Kind k, AquaBodies.Body b)
		{
			var f = new Shown { Id = x.Id, Body = b, Age = x.Age }; f.Fish = swim.Add(x.Id, k, LengthOf(k, x.Age), b.Front, b.Back, b.Up, b.Down, b.Side); var go = new GameObject("CI_AquaFish_" + k.Item) { layer = Layer }; f.Root = go.transform; f.Root.SetParent(root, false); go.SetActive(!far && (TestHide & 1) == 0);
			var g = new GameObject("Mesh") { layer = Layer }; g.transform.SetParent(f.Root, false); if (!b.Bends) g.transform.localPosition = -b.Mesh.bounds.center; g.AddComponent<MeshFilter>().sharedMesh = b.Mesh; MeshRenderer still = g.AddComponent<MeshRenderer>(); still.sharedMaterials = b.Skin; still.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; f.Stiff = still;
			if (b.Bends)
			{
				f.Bones = new Transform[4]; f.Bones[1] = f.Root; foreach (int j in new[] { 0, 2, 3 }) f.Bones[j] = new GameObject("j" + j) { layer = Layer }.transform; float[] at = AquaSwim.Joints; Set(f.Bones[0], f.Root, at[0] - at[1]); Set(f.Bones[2], f.Root, at[2] - at[1]); Set(f.Bones[3], f.Bones[2], at[3] - at[2]);
				SkinnedMeshRenderer r = f.Skin = go.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = b.Mesh; r.bones = f.Bones; r.rootBone = f.Root; r.quality = SkinQuality.Bone2; r.updateWhenOffscreen = false; r.skinnedMotionVectors = false; r.localBounds = b.Mesh.bounds; r.sharedMaterials = b.Skin; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.enabled = false;
			}
			Size(f); Put(f); return f;
		}
		static void Set(Transform t, Transform on, float z) { t.SetParent(on, false); t.localPosition = new Vector3(0f, 0f, z); }

		#endregion

		#region The model

		void Show()
		{
			if (Spec == null) { failed = true; return; } MonsterLooks.Look body = MonsterLooks.Want(Spec.Model, true), clear = MonsterLooks.Want(Spec.Model + "Clear", true); if (body.Failed) { failed = true; Debug.LogError("[CUSTOM ISLANDS] " + Item + " has no model"); return; } if (!body.Ready || (!clear.Ready && !clear.Failed)) return;
			mine = new MaterialPropertyBlock(); root = new GameObject("CI_" + Item) { layer = Layer }.transform; root.SetParent(transform, false); Vector3 s = transform.lossyScale; if (s.x != 0f && s.y != 0f && s.z != 0f) root.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
			swim = new AquaSwim(Spec); night = NightDanger.IsNight; shown = clear.Ready && clear.Mesh != null ? new[] { Part(body, false), Part(clear, true) } : new[] { Part(body, false) };
			if (GetComponent<Block>() != null && GetComponent<Block>().hasBeenPlaced) bubbles = new Bubbles(root, Layer, Spec);
			OccupyingComponent o = GetComponentInChildren<OccupyingComponent>(true); if (o != null) try { AccessTools.Method(typeof(OccupyingComponent), "Awake").Invoke(o, null); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] " + Item + ": Raft doesn't know its model: " + e.Message); }
		}
		Renderer Part(MonsterLooks.Look l, bool clear)
		{
			var go = new GameObject(l.Name) { layer = Layer }; go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = l.Mesh; MeshRenderer r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = l.Material; r.shadowCastingMode = clear ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = !clear; return r;
		}
		void MakeLamp()
		{
			var go = new GameObject("Light"); go.transform.SetParent(root, false); go.transform.localPosition = Spec.Lamp; lamp = go.AddComponent<Light>(); lamp.type = LightType.Point; lamp.shadows = LightShadows.None; lamp.bounceIntensity = 0f; lamp.color = Spec.Round ? new Color(.60f, .95f, 1f) : new Color(1f, .94f, .80f); lamp.range = Spec.LampRange; lamp.intensity = Spec.LampPower * Mathf.Max(0f, level);
		}

		/// <summary>Bubbles that rise in a string, and the crumbs of a feeding: small round pictures turned to the camera, all in one mesh, without garbage.</summary>
		sealed class Bubbles
		{
			const int Rising = 14; static Material paint; static int[] order; readonly Vector3[] at; readonly Color32[] colour; readonly Mesh mesh; readonly AquaSpecs.Tank tank; readonly GameObject go;
			public Bubbles(Transform on, int layer, AquaSpecs.Tank t)
			{
				tank = t; int n = Rising + 8; at = new Vector3[4 * n]; colour = new Color32[4 * n]; var uv = new Vector2[4 * n]; if (order == null) { order = new int[6 * n]; for (int i = 0; i < n; i++) { int o = 6 * i, v = 4 * i; order[o] = v; order[o + 1] = v + 1; order[o + 2] = v + 2; order[o + 3] = v; order[o + 4] = v + 2; order[o + 5] = v + 3; } }
				for (int i = 0; i < n; i++) { float u = i < Rising ? 0f : .5f; uv[4 * i] = new Vector2(u, 0f); uv[4 * i + 1] = new Vector2(u, 1f); uv[4 * i + 2] = new Vector2(u + .5f, 1f); uv[4 * i + 3] = new Vector2(u + .5f, 0f); for (int k = 0; k < 4; k++) colour[4 * i + k] = i < Rising ? new Color32(214, 244, 250, 150) : i % 2 == 0 ? new Color32(150, 88, 44, 255) : new Color32(120, 140, 58, 255); }
				mesh = new Mesh { name = "CI_AquaBubbles" }; mesh.MarkDynamic(); mesh.vertices = at; mesh.uv = uv; mesh.colors32 = colour; mesh.triangles = order; mesh.bounds = new Bounds(new Vector3(0f, (t.Sand + t.Surface) / 2f, 0f), new Vector3(t.Reach.x * 2f, t.Surface - t.Sand, t.Reach.y * 2f));
				go = new GameObject("Bubbles") { layer = layer }; go.transform.SetParent(on, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; MeshRenderer r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Paint(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
			}
			/// <summary>One picture: left a bubble (a pale ring with a shine), right a crumb.</summary>
			static Material Paint()
			{
				if (paint != null) return paint; const int N = 32; var px = new Color32[2 * N * N];
				for (int y = 0; y < N; y++) for (int x = 0; x < 2 * N; x++) { float dx = x % N - 15.5f, dy = y - 15.5f, r = Mathf.Sqrt(dx * dx + dy * dy) / 14.5f, a; if (x < N) { a = Mathf.Clamp01((1f - r) * 8f) * (.16f + .84f * Mathf.Clamp01((r - .62f) * 3.2f)); float sx = dx + 5f, sy = dy - 5f; a = Mathf.Max(a, Mathf.Clamp01(1.5f - Mathf.Sqrt(sx * sx + sy * sy) / 2.4f)); } else a = Mathf.Clamp01((1f - r) * 9f); px[y * 2 * N + x] = new Color32(255, 255, 255, (byte)(255f * a)); }
				var t = new Texture2D(2 * N, N, TextureFormat.RGBA32, true) { name = "CI_AquaBubble", wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(true, true); paint = new Material(Shader.Find("Sprites/Default")) { name = "CI_AquaBubble", mainTexture = t, renderQueue = UpgradeParts.OverSea - 1 }; return paint;
			}
			public void Move(AquaSwim s, Transform root)
			{
				if (!go.activeSelf) return; Camera c = Camera.main; Vector3 right = Vector3.right, up = Vector3.up; if (c != null) { right = root.InverseTransformDirection(c.transform.right); up = root.InverseTransformDirection(c.transform.up); }
				float high = tank.Surface - tank.Bubbles.y;
				for (int i = 0; i < Rising; i++)
				{
					// (they come in little bursts: the place of each in the string is uneven, but always the same)
					float t = s.Time * (.11f + .02f * (i % 3)) / high + i * .618f; t -= Mathf.Floor(t); float w = s.Time * 3.1f + i * 1.9f, big = (tank.Round ? .0026f : .0034f) * (1f + .35f * (i % 3)) * (.7f + .5f * t);
					Quad(i, tank.Bubbles + new Vector3(Mathf.Sin(w) * .0045f * (1f + 2f * t), high * t - big, Mathf.Cos(w * .8f) * .0045f * (1f + 2f * t)), right * big, up * big);
				}
				for (int i = 0; i < 8; i++) { bool there = s.CrumbLeft[i] > 0f; float big = there ? (tank == AquaSpecs.Large ? .0065f : tank.Round ? .0032f : .0045f) : 0f; Quad(Rising + i, there ? s.Crumbs[i] : tank.Bubbles, right * big, up * big); }
				mesh.vertices = at;
			}
			void Quad(int i, Vector3 p, Vector3 r, Vector3 u) { i *= 4; at[i] = p - r - u; at[i + 1] = p - r + u; at[i + 2] = p + r + u; at[i + 3] = p + r - u; }
			public void Show(bool on) { if (go.activeSelf != on) go.SetActive(on); }
			public void Gone() { UnityEngine.Object.Destroy(mesh); }
		}

		#endregion

		#region Used by the player

		/// <summary>The box a player's look finds: as big as the tank.</summary>
		void Use()
		{
			try
			{
				if (bubbles == null) bubbles = new Bubbles(root, Layer, Spec);
				GameObject h = CustomNote.InteractHolder(gameObject); Vector3 s = transform.localScale; h.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z); BoxCollider b = h.GetComponent<BoxCollider>(); b.center = Spec.BoxMiddle; b.size = Spec.BoxSize + Vector3.one * .02f; h.GetComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { this });
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] " + Label + " can't be used: " + e.Message); }
		}

		/// <summary>The fish the player looks at: the nearest to the line of sight; none near it: the last one put in that is grown.</summary>
		internal AquaWorld.Fish Looked(AquaWorld.Tank s)
		{
			Camera c = Camera.main; AquaWorld.Fish best = null; float least = 1f;
			if (c != null && root != null)
			{
				Vector3 from = root.InverseTransformPoint(c.transform.position), way = root.InverseTransformDirection(c.transform.forward).normalized;
				foreach (Shown f in fish) { AquaWorld.Fish x = s.Fish.FirstOrDefault(y => y.Id == f.Id); if (x == null || !x.Grown) continue; Vector3 d = f.Fish.At - from; float along = Vector3.Dot(d, way); if (along < 0f) continue; float off = (d - way * along).magnitude / (f.Fish.Length * .55f + .04f); if (off < least) { least = off; best = x; } }
			}
			return best ?? s.Fish.LastOrDefault(x => x.Grown && AquaSpecs.KindOf(x.Item) != null && ItemManager.GetItemByName(x.Item) != null);
		}

		/// <summary>What the use key would do now, and what is read about it: "in", "feed", "out" or null.</summary>
		internal string Offers(Network_Player me, out string says, out AquaWorld.Fish which)
		{
			AquaWorld.Tank s = State; which = null; int used = s != null ? s.Used : 0; string holds = Label + ": " + (used == 0 ? "empty" : used + " of " + Spec.Places + " places") + (s != null && s.Fish.Any(x => !x.Grown) ? ", with young" : ""); says = holds; if (s == null || me == null || me.Inventory == null) return null;
			ItemInstance h = me.Inventory.GetSelectedHotbarItem(); Item_Base i = h != null ? h.baseItem : null; AquaSpecs.Kind k = i != null ? AquaSpecs.KindOf(i.UniqueName) : null;
			if (k != null)
			{
				if (!AquaSpecs.Fits(Spec, k)) { says = holds + "\n" + Cap(k.Label) + (k.LargeOnly ? ": only the large aquarium has room for it" : ": too big for the bowl"); return null; }
				if (used + k.Places > Spec.Places) { says = holds + "\nNo room for the " + k.Label + (k.Places > 1 ? " (it takes " + k.Places + " places)" : ""); return null; }
				if (h.baseItem.MaxUses > 1 && h.Uses < h.baseItem.MaxUses) { says = holds + "\nOnly a whole fish can go in"; return null; }
				says = holds + "\nPut in " + k.Label + (k.Places > 1 ? " (" + k.Places + " places)" : ""); return "in";
			}
			if (i != null && PetWorld.Fits(i, false) && s.Fish.Count > 0) { if (s.Fed > AquaWorld.FedEnough) { says = holds + "\nThe fish aren't hungry"; return null; } says = holds + "\nFeed (" + i.settings_Inventory.DisplayName + ")"; return "feed"; }
			if (s.Fish.Count == 0) { says = holds + "\nHold a raw fish to put it in"; return null; }
			which = Looked(s); if (which == null) return null; says = holds + "\nTake out " + AquaWorld.LabelOf(which.Item); return "out";
		}
		static string Cap(string s) { return char.ToUpperInvariant(s[0]) + s.Substring(1); }

		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; Network_Player me = RAPI.GetLocalPlayer(); if (hints == null || me == null || !Placed) return; string says; AquaWorld.Fish f; string what = Offers(me, out says, out f);
			if (what == null) { hints.ShowText(says, 0, true, 0); return; } hints.ShowText(says, CustomNote.InteractKey, 0, 0, true); if (!CustomNote.InteractPressed() || Time.time < wait) return; wait = Time.time + .3f; Do(what, f, me);
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }
		void Do(string what, AquaWorld.Fish f, Network_Player me) { if (what == "out") AquaWorld.TakeOut(Index, f.Id); else AquaWorld.GiveIn(what, Index, me); }
		/// <summary>Tests: the use key, with what is in the hand and what is looked at now; returns what it did.</summary>
		internal string UseForTest() { string says; AquaWorld.Fish f; Network_Player me = RAPI.GetLocalPlayer(); string what = Offers(me, out says, out f); if (what != null) Do(what, f, me); return what; }

		#endregion
	}
}
