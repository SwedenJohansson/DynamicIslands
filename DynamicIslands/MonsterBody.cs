using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A monster on every player's machine: one of Raft's animals carries it (its place, health, death and loot go over Raft's own
	/// network), unseen; this shows the monster's own model there and moves it. What it does (attack, asleep, frozen) comes from the
	/// host (MonsterNet); the movements are worked out here, on each machine.
	/// </summary>
	public sealed class MonsterBody : MonoBehaviour
	{
		public static readonly List<MonsterBody> All = new List<MonsterBody>();

		public MonsterKind Kind { get; private set; }
		public AI_NetworkBehaviour Ai { get; private set; }
		public AI_StateMachine_Animal Machine { get; private set; }
		public MonsterMoves Moves { get; private set; }
		public MonsterBrain Brain { get; private set; }
		public SkinnedMeshRenderer Skin { get; private set; }
		/// <summary>The sea giants: until when a blow counts in full (while it strikes and just after); at other times it only grazes.</summary>
		public float OpenUntil; /// <summary>How many blows it has had since its last attack began.</summary>
		internal int Opened; /// <summary>When the last blow that counted in full fell (on the hitting player's machine).</summary>
		internal float FullAt = -99f; /// <summary>How much quicker its attacks go than they were made: the big sea monsters, by tier, more below half their health. Kept from one attack's beginning to the next.</summary>
		internal float Quick = 1f;
		public int Act = -1; public float ActStart; public Vector3 ActTarget;
		public bool Awake = true, Frozen;
		/// <summary>Which stage of its fight it is in (kinds with Stages), by its health.</summary>
		public int Stage = 1;
		internal float Born { get { return born; } }
		/// <summary>A player: the stage the host said (0: not said).</summary>
		internal int ToldStage;
		/// <summary>This attack has hit this machine's player already (a dash hits once).</summary>
		public bool Struck;
		/// <summary>Where the front of a charge was the frame before (null: it hasn't begun).</summary>
		public Vector3? DashAt;
		/// <summary>It has wound itself round this machine's player, since when.</summary>
		public bool Holding; public float HeldAt;
		public bool HurtSince(float when) { return hurtAt > when; }
		/// <summary>It and a player pass through each other.</summary>
		public void PassThrough(Collider player) { if (player != null) foreach (Collider c in boxes) if (c != null) Physics.IgnoreCollision(c, player, true); }
		public float ActTime { get { return Act < 0 ? 0f : (Time.time - ActStart) * Slow; } }
		/// <summary>A bigger one reaches further and swings slower: as much time to get away.</summary>
		public float Slow { get { return Quick / Mathf.Sqrt(Mathf.Clamp(Scale, 0.8f, 2.2f)); } }
		public float Scale { get { return Ai != null ? Mathf.Max(0.05f, Ai.scaledSize) : 1f; } }
		public bool Dead { get { return deadAt >= 0f; } }
		/// <summary>Less than half of its health left (the sea monsters fight for their lives then).</summary>
		public bool LowHealth { get { Stat_Health h = Ai != null && Ai.networkEntity != null ? Ai.networkEntity.stat_health : null; return h != null && h.Value > 0f && h.Value < h.Max * 0.5f; } }
		/// <summary>Where a dash began.</summary>
		public Vector3 DashFrom;
		/// <summary>Tests: its hits on this machine's player.</summary>
		public int Landed;
		/// <summary>What makes a ghost one (null: it isn't).</summary>
		public MonsterGhost Ghost { get; private set; }
		/// <summary>Tests: whether it can be hit now on this machine.</summary>
		public bool HitBoxesAreOn { get { return boxes.Any(c => c != null && c.enabled); } }
		internal void HitBoxesOn(bool on) { foreach (Collider c in boxes) if (c != null) c.enabled = on && !Dead; }
		public Transform Holder { get; private set; }
		public int HitBoxes { get { return boxes.Count; } }
		/// <summary>How far this place is from the nearest part of its body.</summary>
		public float HitBoxDistance(Vector3 p)
		{
			// (a hit box that is off answers with the asked place itself: a ghost out of sight was 0 m from everybody, 12-29)
			float d = float.MaxValue; foreach (Collider c in boxes) if (c != null && c.enabled) d = Mathf.Min(d, (c.ClosestPoint(p) - p).magnitude);
			return d < float.MaxValue ? d : Mathf.Max(0f, (Middle - p).magnitude - Kind.Radius * Scale);
		}
		/// <summary>The monster's middle, for effects and for aiming at it.</summary>
		public Vector3 Middle { get { return transform.position + Vector3.up * Kind.Middle * Scale; } }

		Transform[] bones; Transform model; MonsterLooks.Look look; float hurtAt = -99f, deadAt = -1f, yaw, nextIdle, nextStep, glow = -1f, wait, decayAt = -1f; int hitsDone, hitLayer; string hitTag = "Untagged"; bool hitTrigger, settled, heldHealth;
		readonly List<Collider> boxes = new List<Collider>(); BoxCollider take; MaterialPropertyBlock block; int healthTries;

		public static MonsterBody Of(AI_NetworkBehaviour ai) { return ai != null ? ai.GetComponent<MonsterBody>() : null; }
		public static MonsterBody Of(Network_Entity e)
		{
			if (e == null) return null;
			MonsterBody b = e.GetComponentInParent<MonsterBody>();
			return b != null ? b : e.GetComponentInChildren<MonsterBody>();
		}

		/// <summary>Makes one of Raft's animals carry a monster (host: right after it was made; a player: when the host said so).</summary>
		public static MonsterBody Put(AI_NetworkBehaviour ai, MonsterKind kind, bool awake)
		{
			if (ai == null || kind == null) return null;
			MonsterBody b = Of(ai);
			if (b != null) return b;
			b = ai.gameObject.AddComponent<MonsterBody>();
			b.Setup(ai, kind, awake);
			return b;
		}

		void Setup(AI_NetworkBehaviour ai, MonsterKind kind, bool awake)
		{
			Ai = ai; Kind = kind; Awake = awake; Machine = ai.GetComponent<AI_StateMachine_Animal>(); All.Add(this); born = Time.time; bornFrame = Time.frameCount;
			look = MonsterLooks.Want(kind); nextIdle = Time.time + UnityEngine.Random.Range(4f, 12f);
			try { HideDriver(); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] The " + kind.Label + "'s carrier: " + e); }
			try { OwnStates(); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] The " + kind.Label + "'s brain: " + e); }
			try { OwnLoot(); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] The " + kind.Label + "'s loot: " + e); }
			Stat_Health h = ai.networkEntity != null ? ai.networkEntity.stat_health : null;
			wantMax = wantValue = kind.Health; SetHealth(h);
			if (ai.networkEntity != null) ai.networkEntity.OnDamageTakenEvent += OnHurt;
			WorldShiftManager.OnWorldShift += OnShift;
			yaw = Heading();
		}

		void OnDestroy()
		{
			All.Remove(this);
			WorldShiftManager.OnWorldShift -= OnShift;
			if (Ai != null && Ai.networkEntity != null) Ai.networkEntity.OnDamageTakenEvent -= OnHurt;
		}

		void OnShift(Vector3 shift) { ground.Clear(); ActTarget -= shift; DashFrom -= shift; if (Ghost != null) Ghost.Shift(shift); if (Moves != null) Moves.Moved(-shift); }

		#region The animal that carries it

		void HideDriver()
		{
			Collider old = Ai.pickupItemChanneling != null ? Traverse.Create(Ai.pickupItemChanneling).Field("pickupCollider").GetValue<Collider>() : null;
			foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) { r.enabled = false; r.forceRenderingOff = true; }
			foreach (Animator a in GetComponentsInChildren<Animator>(true)) a.cullingMode = AnimatorCullingMode.CullCompletely;
			// (the boxes of its body tell which layer weapons and arrows look for)
			Collider[] all = GetComponentsInChildren<Collider>(true).Where(c => c != old).ToArray();
			Collider part = all.FirstOrDefault(c => !(c is CharacterController) && c.GetComponent<Network_Entity_Redirect>() != null && c.enabled) ?? all.FirstOrDefault(c => !(c is CharacterController) && c.GetComponentInParent<Network_Entity_Redirect>() != null) ?? all.FirstOrDefault(c => !(c is CharacterController) && !c.isTrigger);
			hitLayer = part != null ? part.gameObject.layer : gameObject.layer; if (part != null) { hitTag = part.gameObject.tag; hitTrigger = part.isTrigger; }
			foreach (Collider c in all) c.enabled = false;
			if (old != null) old.enabled = false;
			foreach (Rigidbody r in GetComponentsInChildren<Rigidbody>(true)) { r.isKinematic = true; r.useGravity = false; }
			foreach (DamageBox d in GetComponentsInChildren<DamageBox>(true)) d.enabled = false;
			AI_Movement m = Machine != null ? Machine.GetComponentInChildren<AI_Movement>(true) : null;
			if (m != null)
			{
				model = m.model; m.castRayToGround = false; m.snapToGround = false; m.useGravity = false;
				if (m.waterFloat != null) { try { m.waterFloat.DeActivate(); } catch { } m.waterFloat.enabled = false; }
			}
			// (the box to take its loot from: as big as the monster, on when it is dead)
			if (old != null)
			{
				take = old.gameObject.AddComponent<BoxCollider>(); take.isTrigger = old.isTrigger; take.enabled = false;
				Traverse.Create(Ai.pickupItemChanneling).Field("pickupCollider").SetValue(take);
			}
		}

		void OwnStates()
		{
			if (Machine == null) return;
			// Raft's own states would look for players and charge at them: off, but for the one that takes the body away
			foreach (AI_Component c in GetComponentsInChildren<AI_Component>(true)) c.enabled = false;
			foreach (AI_ComponentManager m in GetComponentsInChildren<AI_ComponentManager>(true))
			{
				System.Reflection.FieldInfo f = AccessTools.Field(typeof(AI_ComponentManager), "components_damageTakenEvent");
				if (f != null && f.FieldType.IsArray) f.SetValue(m, Array.CreateInstance(f.FieldType.GetElementType(), 0));
			}
			foreach (AI_State s in GetComponentsInChildren<AI_State>(true)) if (s != Machine.decayState) s.enabled = false;
			var go = new GameObject("CI_MonsterStates"); go.transform.SetParent(transform, false);
			Brain = go.AddComponent<MonsterBrain>(); Brain.stateIndex = MonsterBrain.Index; Brain.IsFearlessInState = true; Brain.Setup(this);
			var dead = go.AddComponent<MonsterDeadState>(); dead.stateIndex = MonsterDeadState.Index; dead.IsFearlessInState = true; dead.Body = this;
			Traverse.Create(dead).Field("decayState").SetValue(Machine.decayState);
			Traverse.Create(Machine).Field("startState").SetValue(Brain);
			Machine.deadState = dead; Machine.damageTakenState = null;
			// (its cry when hit is the monster's own: OnHurt)
			Traverse.Create(Machine).Field("playDamageFromAnimation").SetValue(true);
			// (straw, stone and leaves don't bleed: MonsterFx.Chips)
			if (!MonsterFx.Bleeds(Kind.Name)) Traverse.Create(Machine).Field("takeDamageParticleName").SetValue("");
		}

		uint lootOf; float nextPrint;
		/// <summary>Made a boss by the island's builder (a second phase, or this many times the health): more of its material, and always its
		/// head. Not by its health now: the world's monster difficulty and the night change that for all of them.</summary>
		const float BossHealth = 2.5f;
		public bool IsBoss { get; private set; }
		bool bossKnown; float nextBossLook;
		void LookForBoss()
		{
			if (bossKnown || Ai == null) return;
			CreatureSpawnPoint p = CreatureSpawner.SpotOf(Ai);
			if (p == null) return;
			bossKnown = true; IsBoss = !p.Summoned.Contains(Ai) && (Kind.Great || BossPhases.Has(p.Props) || ObjectProps.Health(p.Props) >= BossHealth);
		}
		/// <summary>Dead: the blueprint is on it as long as this machine's player hasn't got it.</summary>
		void PutBlueprint()
		{
			if (Time.time < nextPrint) return;
			nextPrint = Time.time + 0.5f;
			YieldHandler y = Ai.pickupItemChanneling != null ? Ai.pickupItemChanneling.YieldHandler : null;
			if (y == null || y.Yield == null || y.Yield.Count == 0) return;
			string want = MonsterGear.BlueprintOn(Kind); int at = y.Yield.FindIndex(c => c != null && c.item != null && c.item.UniqueName.StartsWith("Blueprint_DI_", StringComparison.Ordinal));
			if (want == null && at >= 0) y.Yield.RemoveAt(at); else if (want != null && at < 0) y.Yield.Insert(0, new Cost(ItemManager.GetItemByName(want), 1));
		}
		/// <summary>What its body will give: thrown from its number in the world, which is the same for every player.</summary>
		void OwnLoot()
		{
			YieldHandler y = Ai.pickupItemChanneling != null ? Ai.pickupItemChanneling.YieldHandler : GetComponentInChildren<YieldHandler>(true);
			if (y == null) { Debug.LogWarning("[CUSTOM ISLANDS] The animal that carries the " + Kind.Label + " has no loot to change"); return; }
			lootOf = Ai.ObjectIndex; y.Yield.Clear(); if (DeepLoot.Is(Kind.Name)) return;
			foreach (KeyValuePair<string, int> l in MonsterGear.LootOf(Kind, lootOf, IsBoss))
			{
				Item_Base item = ItemManager.GetItemByName(l.Key);
				if (item == null) { Debug.LogWarning("[CUSTOM ISLANDS] The " + Kind.Label + "'s loot: Raft has no item '" + l.Key + "'"); continue; }
				y.Yield.Add(new Cost(item, l.Value));
			}
		}

		/// <summary>Once Raft's own start-up of the animal has run: its health again if that set it, its animator let go.</summary>
		void Settle()
		{
			if (Machine != null)
			{
				Machine.animController = null; Machine.eventRef_footStep = null;
				if (Skin != null && Machine.decayState != null) { var d = Machine.decayState as AI_State_Decay; if (d != null) d.dissolvedRenderers = new Renderer[] { Skin }; }
			}
			settled = true;
		}

		float wantMax, wantValue;
		void SetHealth(Stat_Health h) { if (h == null) return; h.SetMaxValue(wantMax); h.Value = Mathf.Clamp(wantValue, 0f, wantMax); }

		/// <summary>Host: the builder's health setting.</summary>
		public void Tougher(float times)
		{
			wantMax = wantValue = Kind.Health * times; heldHealth = false; healthTries = 0;
			if (Ai.networkEntity != null) { SetHealth(Ai.networkEntity.stat_health); CreatureSpawner.HealthBefore[Ai] = Kind.Health; }
		}

		void HoldHealth()
		{
			// (Raft's own start-up may set the animal's health again in its first frames)
			Stat_Health h = Ai.networkEntity != null ? Ai.networkEntity.stat_health : null;
			if (h != null && !Mathf.Approximately(h.Max, wantMax)) SetHealth(h);
			if (++healthTries <= 4) return;
			heldHealth = true; if (Raft_Network.IsHost) MonsterNet.Tell(this);
		}

		#endregion

		#region The model

		void Build()
		{
			var go = new GameObject("CI_Monster"); go.transform.SetParent(transform, false); Holder = go.transform;
			MonsterShape s = look.Shape; bones = new Transform[s.Joints.Length];
			for (int i = 0; i < bones.Length; i++) { bones[i] = new GameObject(s.Joints[i]).transform; bones[i].SetParent(Holder, false); bones[i].localPosition = s.Binds[i]; }
			Skin = go.AddComponent<SkinnedMeshRenderer>();
			Skin.sharedMesh = look.Mesh; look.PutOn(Skin); Skin.bones = bones; Skin.rootBone = Holder; Skin.quality = SkinQuality.Bone4; Skin.updateWhenOffscreen = false;
			Bounds b = look.Mesh.bounds; b.Expand(b.size.magnitude * 0.6f); Skin.localBounds = b;
			Network_Entity entity = Ai.networkEntity;
			foreach (KeyValuePair<int, Bounds> x in look.Boxes)
			{
				var h = new GameObject("Hit"); h.layer = hitLayer; try { h.tag = hitTag; } catch { }
				h.transform.SetParent(bones[x.Key], false);
				var c = h.AddComponent<BoxCollider>(); c.center = x.Value.center; c.size = x.Value.size; c.isTrigger = hitTrigger; boxes.Add(c);
				if (entity != null) h.AddComponent<Network_Entity_Redirect>().entity = entity;
			}
			if (take != null)
			{
				Transform t = take.transform; Vector3 size = new Vector3(Mathf.Max(1.2f, look.Mesh.bounds.size.x * 0.8f), Mathf.Max(0.9f, Kind.Height * 0.7f), Mathf.Max(1.4f, Kind.Length)) * Scale, by = t.lossyScale;
				take.size = new Vector3(size.x / Mathf.Max(0.01f, by.x), size.y / Mathf.Max(0.01f, by.y), size.z / Mathf.Max(0.01f, by.z)); take.center = t.InverseTransformPoint(transform.position + Vector3.up * size.y * 0.5f);
			}
			Moves = MonsterMovesOf.Make(Kind.Name, s); Moves.Ground = Kind.Water && !Moves.LiesAlong ? (Func<Vector3, float>)null : GroundAt; if (Kind.Water && Moves.LiesAlong) Moves.Under = UnderAt; Moves.Awake = Awake;
			if (Kind.Ghostly) Ghost = new MonsterGhost(this);
			Dress();
		}

		/// <summary>The builder's colour of its spot, on the monster's own model.</summary>
		public void Dress()
		{
			if (Skin == null) return;
			CreatureSpawnPoint p = CreatureSpawner.SpotOf(Ai); if (Ghost != null) { Ghost.Dye(p != null ? p.Props : null); return; }
			if (p != null && ObjectProps.HasTint(p.Props)) ObjectProps.ApplyTint(Holder.gameObject, ObjectProps.Tint(p.Props), ObjectProps.TintStrength(p.Props));
			glow = -1f;
		}

		float Heading() { return model != null ? model.eulerAngles.y : transform.eulerAngles.y; }

		void LateUpdate()
		{
			if (Ai == null || Kind == null) return;
			if (!settled && Time.frameCount > bornFrame + 2) Settle(); if (!heldHealth) HoldHealth();
			if (Moves == null) { if (!look.Ready) { if (look.Failed) look = MonsterLooks.Want(Kind); return; } Build(); if (settled) Settle(); }
			bool dead = Ai.networkEntity != null && Ai.networkEntity.IsDead;
			// (Raft starts an animal's first state half a second after it was made, but not while a world is loading)
			if (Raft_Network.IsHost && !dead && Machine != null && Machine.currentState == null && Brain != null && Time.time - born > 1.5f) Machine.ChangeState(Brain);
			if (dead && deadAt < 0f) Die(); else if (!dead && deadAt >= 0f) deadAt = -1f;
			if (deadAt >= 0f) PutBlueprint(); else if (!bossKnown && Time.time > nextBossLook) { nextBossLook = Time.time + 1f; LookForBoss(); }
			if (deadAt < 0f) yaw = Heading();
			Holder.position = transform.position; Holder.rotation = Quaternion.AngleAxis(yaw, Vector3.up);
			float dt = Time.deltaTime; if (dt <= 0f) return;
			// (far off or out of sight and doing nothing: every few frames)
			Camera cam = Camera.main; float far = cam != null ? (cam.transform.position - transform.position).sqrMagnitude : 0f; bool seen = Skin.isVisible;
			wait += dt; float every = Act >= 0 && seen ? 0f : far > 14400f ? 0.25f : far > 3600f ? 0.066f : !seen && far > 400f ? 0.05f : 0f;
			if (wait < every) return; dt = Mathf.Min(wait, 0.1f); wait = 0f;
			if (Act >= 0 && (Act >= Moves.Acts.Length || ActTime > Moves.Acts[Act].Length)) Act = -1;
			Moves.At = transform.position; Moves.Yaw = yaw; Moves.Scale = Scale; Moves.Awake = Awake; if (Kind.Stages > 1) Moves.Stage = Q14.StageOf(this); Moves.Act = deadAt < 0f ? Act : -1; Moves.ActTime = ActTime; Moves.HurtTime = Time.time - hurtAt; Moves.DeadTime = deadAt < 0f ? -1f : Time.time - deadAt;
			LookAtPlayer();
			if (!Frozen || dead) Moves.Step(dt);
			MonsterRig rig = Moves.Rig; for (int i = 0; i < bones.Length; i++) { bones[i].localPosition = rig.P[i]; bones[i].localRotation = rig.R[i]; }
			if (Ghost != null) Ghost.Step(dt); else Glow(Moves.Glow);
			if (deadAt < 0f)
			{
				if (Kind.Deep != null) MonsterFxDeep.Each(this);
				// (many legs come down in one moment: at most some eight steps a second are heard; a flier's wings instead)
				if (Moves.Stepped && far < 1600f && Time.time > nextStep) { nextStep = Time.time + 0.12f; MonsterSounds.Play(Kind, "step", transform.position, Scale); }
				if (Awake && !Frozen && far < 400f && Time.time > nextStep && Kind.Sounds.ContainsKey("flap")) { nextStep = Time.time + 0.62f; MonsterSounds.Play(Kind, "flap", transform.position, Scale); }
				if (Act >= 0) { float[] hits = Moves.Acts[Act].Hits; while (hitsDone < hits.Length && ActTime >= hits[hitsDone]) { MonsterFx.Hit(this, Act, hitsDone); hitsDone++; } MonsterFx.During(this, Act, ActTime); }
				if (Time.time > nextIdle) { nextIdle = Time.time + UnityEngine.Random.Range(9f, 22f); if (Awake && !Frozen && Act < 0 && far < 2500f) MonsterSounds.Play(Kind, "idle", transform.position, Scale); }
			}
			Decay();
		}

		void LookAtPlayer()
		{
			Network_Player best = null; float near = Kind.Sight * 1.3f * Mathf.Max(1f, Scale); near *= near;
			if (Awake && deadAt < 0f) foreach (Network_Player p in Players.All) { if (p == null) continue; float d = (p.transform.position - transform.position).sqrMagnitude; if (d < near) { near = d; best = p; } }
			Moves.HasTarget = best != null; if (Act >= 0 && ActTarget != Vector3.zero) { Moves.HasTarget = true; Moves.Target = best != null && (best.transform.position - ActTarget).sqrMagnitude < 9f ? best.transform.position + Vector3.up * 0.5f : ActTarget; }
			else if (best != null) Moves.Target = best.transform.position + Vector3.up * 0.5f;
		}

		void Glow(float g)
		{
			if (Mathf.Abs(g - glow) < 0.03f || !look.Material.HasProperty("_EmissionColor")) return;
			glow = g; if (block == null) block = new MaterialPropertyBlock();
			Skin.GetPropertyBlock(block); block.SetColor("_EmissionColor", Color.white * (1.6f * Mathf.Max(0f, g))); Skin.SetPropertyBlock(block);
		}

		/// <summary>The body sinks away when Raft takes it (its own animals dissolve: that needs Raft's shader).</summary>
		void Decay()
		{
			if (Machine == null || Machine.decayState == null || Machine.currentState != Machine.decayState) return;
			if (decayAt < 0f) decayAt = Time.time;
			float q = Mathf.Clamp01((Time.time - decayAt) / 1.8f); Holder.localScale = Vector3.one * Mathf.Max(0.02f, 1f - 0.5f * q); Holder.position = transform.position + Vector3.down * (q * q * Kind.Height * 0.7f * Scale);
		}

		#endregion

		#region What happens to it

		/// <summary>An attack begins here (every machine; the host decided it).</summary>
		public void Play(int act, Vector3 target)
		{
			Quick = Kind == null || Kind.Deep == null || Kind.Deep.Tier < 2 ? 1f : Kind.Deep.Tier == 2 ? (LowHealth ? 1.12f : 1.05f) : LowHealth ? 1.2f : 1.1f;
			Act = act; ActStart = Time.time; ActTarget = target; hitsDone = 0; Opened = 0; OpenUntil = Time.time + (Kind != null && Kind.Deep != null && Moves != null && act >= 0 && act < Moves.Acts.Length ? Moves.Acts[act].Length / Mathf.Max(0.2f, Slow) + 0.5f : 0f); if (Ghost != null) Ghost.Aims.Clear(); Struck = false; Holding = false; DashAt = null; Awake = true; Frozen = false;
			MonsterSounds.Play(Kind, "act" + act, transform.position, Scale);
		}

		/// <summary>Where a joint is now in the world (its middle if there is no such joint).</summary>
		public Vector3 Joint(string name)
		{
			int i = look != null && look.Shape != null ? Array.IndexOf(look.Shape.Joints, name) : -1;
			return bones != null && i >= 0 ? bones[i].position : Middle;
		}

		/// <summary>The ground at a place near it.</summary>
		public Vector3 OnGround(Vector3 at) { at.y = Kind.Water ? at.y : GroundAt(at); return at; }

		/// <summary>A player: the health the host's one has (each hit after it goes through Raft's own messages).</summary>
		public void HostHealth(float max, float value)
		{
			Stat_Health h = Ai != null && Ai.networkEntity != null ? Ai.networkEntity.stat_health : null;
			if (Raft_Network.IsHost || h == null || max <= 0f || Dead) return;
			wantMax = max; wantValue = value; heldHealth = false; healthTries = 0; SetHealth(h);
		}

		public void SetAwake(bool on)
		{
			if (Awake == on) return;
			Awake = on; if (on) { Frozen = false; MonsterSounds.Play(Kind, "notice", transform.position, Scale); }
		}

		void OnHurt(float damage, Vector3 at, Vector3 normal, EntityType by, bool local)
		{
			if (damage <= 0f || Dead) return;
			hurtAt = Time.time; Awake = true; if (by != EntityType.None) MonsterFx.Chips(this, at, normal);
			if (Ai.networkEntity != null && !Ai.networkEntity.IsDead) MonsterSounds.Play(Kind, "hurt", transform.position, Scale);
			if (Raft_Network.IsHost && Brain != null) Brain.OnHurt(at);
		}

		void Die()
		{
			deadAt = Time.time; Act = -1; Frozen = false; Holding = false; if (Ai != null) try { LookForBoss(); OwnLoot(); } catch { }
			// (one that was dead already when this player came: lies there, no fall)
			if (Time.time - born < 1.5f) deadAt = Time.time - 60f; else MonsterSounds.Play(Kind, "die", transform.position, Scale);
			foreach (Collider c in boxes) c.enabled = false;
			if (take != null) { take.enabled = true; Vector3 size = Vector3.Scale(take.size, take.transform.lossyScale); take.center = take.transform.InverseTransformPoint(transform.position + Vector3.up * size.y * 0.35f); }
			// (one of the ten big ones of the sea: what it leaves comes up in a net, the body itself gives nothing)
			if (DeepLoot.Is(Kind.Name)) { if (take != null) take.enabled = false; try { DeepLoot.Died(this, deadAt < Time.time - 1f); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] The " + Kind.Label + "'s net: " + e); } return; }
			// (one much longer than itself lies behind its head, whichever way that is: the box goes over its front half)
			if (take != null && Kind.Length > 5f)
			{
				Transform t = take.transform; Vector3 f = t.InverseTransformDirection(Holder.forward), by = t.lossyScale; float l = Kind.Length * 0.55f * Scale, w = 1.3f * Scale;
				take.size = new Vector3((w + l * Mathf.Abs(f.x)) / Mathf.Max(0.01f, by.x), w / Mathf.Max(0.01f, by.y), (w + l * Mathf.Abs(f.z)) / Mathf.Max(0.01f, by.z)); take.center = t.InverseTransformPoint(transform.position - Holder.forward * l * 0.3f);
			}
		}

		float born; int bornFrame;

		/// <summary>A hit on it, on the hitting player's machine before it is sent: its hard and soft sides. Returns the damage that counts.</summary>
		public float Takes(float damage, Vector3 at)
		{
			if (damage <= 0f || Dead || Kind == null) return damage;
			if (Kind.Deep != null) return MonsterFxDeep.Takes(this, damage, at);
			switch (Kind.Name)
			{
				case "GiantCrab":
				{
					// the claw stuck in the ground: open; else its front is hard
					if (Act == 0 && ActTime > 1.08f && ActTime < 2.1f) return damage * 1.25f;
					Vector3 from = at - transform.position; from.y = 0f; float a = from.sqrMagnitude < 0.01f ? 180f : Vector3.Angle(Quaternion.AngleAxis(yaw, Vector3.up) * Vector3.forward, from);
					return a < 70f ? damage * 0.6f : damage;
				}
				case "Lion": return Act == 2 && ActTime > 0.8f && ActTime < 4.3f ? damage * 2f : damage;
				case "SeaTurtle":
				{
					// its shell takes half; its head, and all of it from in front, does not
					Vector3 from = Quaternion.Inverse(Holder.rotation) * (at - Middle) / Mathf.Max(0.1f, Scale);
					return from.z > 0.75f || from.z > 0f && Mathf.Abs(from.x) < from.z * 0.8f ? damage : damage * 0.5f;
				}
				case "StoneGiant": return Act >= 0 ? damage * 1.2f : damage;
				case "Q14": return Q14.Takes(this, damage);
			}
			return damage;
		}

		#endregion

		#region The ground under it

		struct Cell { public float High, Until; }
		readonly Dictionary<long, Cell> ground = new Dictionary<long, Cell>();
		static readonly RaycastHit[] rays = new RaycastHit[16];
		static int groundMask;

		/// <summary>The ground's height at a spot: read every 0.35 m and kept a while, straight lines in between.</summary>
		float GroundAt(Vector3 w)
		{
			const float grid = 0.35f; float x = w.x / grid, z = w.z / grid; int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z); x -= ix; z -= iz;
			float a = Read(ix, iz, grid), b = Read(ix + 1, iz, grid), c = Read(ix, iz + 1, grid), d = Read(ix + 1, iz + 1, grid);
			return Mathf.Lerp(Mathf.Lerp(a, b, x), Mathf.Lerp(c, d, x), z);
		}

		/// <summary>The sea bed (or a rock) under one joint of a long body, from its own height: the ground read above goes by the middle of the body, and a slope
		/// is metres higher at the other end of eight.</summary>
		float UnderAt(Vector3 w)
		{
			if (groundMask == 0) groundMask = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			float best = -9999f; int n = Physics.RaycastNonAlloc(w + Vector3.up * 1.5f * Scale, Vector3.down, rays, 2.6f * Scale, groundMask, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++)
			{
				Collider k = rays[i].collider; if (k == null || k.attachedRigidbody != null || rays[i].point.y <= best) continue;
				if (k.gameObject.layer == hitLayer && k.transform.IsChildOf(transform)) continue;
				best = rays[i].point.y;
			}
			return best;
		}

		float Read(int x, int z, float grid)
		{
			long key = ((long)x << 32) ^ (uint)z; Cell c; float now = Time.time;
			if (ground.TryGetValue(key, out c) && now < c.Until) return c.High;
			if (ground.Count > 700) ground.Clear();
			if (groundMask == 0) groundMask = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			float y = transform.position.y, up = Mathf.Max(0.8f, 0.9f * Scale), best = float.MinValue;
			int n = Physics.RaycastNonAlloc(new Vector3(x * grid, y + up, z * grid), Vector3.down, rays, up + Mathf.Max(1.6f, 1.6f * Scale), groundMask, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++)
			{
				Collider k = rays[i].collider; if (k == null || k.attachedRigidbody != null || rays[i].point.y <= best) continue;
				if (k.gameObject.layer == hitLayer && k.transform.IsChildOf(transform)) continue;
				best = rays[i].point.y;
			}
			c.High = best > float.MinValue ? best : y; c.Until = now + (Kind.Rooted ? 20f : 3f) + (key & 7) * 0.2f; ground[key] = c;
			return c.High;
		}

		#endregion
	}

	/// <summary>Dead: lies where it fell (in the water it sinks), and Raft takes the body away after its minute.</summary>
	public sealed class MonsterDeadState : AI_State_Dead
	{
		public const uint Index = 101;
		public MonsterBody Body;
		public override void EnterState()
		{
			base.EnterState();
			try { if (Raft_Network.IsHost) { stateMachine.movement.SetMovementType(MovementType.None); if (Body != null && Body.Kind.Ghostly && Body.Brain != null) Body.Brain.LayDown(); } } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] A monster's end: " + e.Message); }
		}
		public override void UpdateState()
		{
			if (!Raft_Network.IsHost || Body == null || !Body.Kind.Water) return;
			Vector3 p = stateMachine.transform.position; RaycastHit hit; float low = (Body.Kind.Deep != null ? 0.06f : 0.25f) * Body.Scale;
			int mask = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			if (!Physics.Raycast(p + Vector3.up * 0.2f, Vector3.down, out hit, 0.25f + low, mask, QueryTriggerInteraction.Ignore)) stateMachine.transform.position = p + Vector3.down * 0.45f * Time.deltaTime;
		}
	}

	/// <summary>Raft's own sounds for the monsters, each "event|volume|pitch".</summary>
	public static class MonsterSounds
	{
		static readonly HashSet<string> missing = new HashSet<string>();
		/// <summary>Tests: how many were played, and which one last.</summary>
		public static int Played; public static string Last = "";

		public static void Play(MonsterKind k, string what, Vector3 at, float size)
		{
			string spec;
			if (k == null || !k.Sounds.TryGetValue(what, out spec) || string.IsNullOrEmpty(spec)) return;
			foreach (string one in spec.Split('+')) Play(one, at, size);
		}

		public static void Play(string spec, Vector3 at, float size)
		{
			string[] f = spec.Split('|'); string path = f[0].Trim(); float volume = 1f, pitch = 1f;
			if (path.Length == 0 || missing.Contains(path)) return;
			if (f.Length > 1) float.TryParse(f[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out volume);
			if (f.Length > 2) float.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pitch);
			if (size > 1.05f) pitch *= Mathf.Pow(size, -0.35f);
			try
			{
				FMOD.Studio.EventDescription d;
				if (FMODUnity.RuntimeManager.StudioSystem.getEvent(path, out d) != FMOD.RESULT.OK) { missing.Add(path); Debug.LogWarning("[CUSTOM ISLANDS] Raft has no sound '" + path + "'"); return; }
				FMOD.Studio.EventInstance i = FMODUnity.RuntimeManager.CreateInstance(path);
				i.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(at)); i.setVolume(volume); i.setPitch(pitch * UnityEngine.Random.Range(0.96f, 1.04f)); i.start(); i.release();
				Played++; Last = path;
			}
			catch (Exception e) { missing.Add(path); Debug.LogWarning("[CUSTOM ISLANDS] A monster's sound '" + path + "': " + e.Message); }
		}
	}

	/// <summary>A hit on a monster: its hard and soft sides (worked out where the hit is made, before Raft sends it).</summary>
	[HarmonyPatch(typeof(Network_Host), "DamageEntity")]
	static class MonsterTakesPatch
	{
		static void Prefix(Network_Entity entity, ref float damage, Vector3 hitPoint, EntityType damageInflictorEntityType)
		{
			try
			{
				if (MonsterBody.All.Count == 0 || entity == null || damageInflictorEntityType != EntityType.Player || entity.entityType != EntityType.Enemy) return;
				MonsterBody b = MonsterBody.Of(entity); if (b != null) damage = b.Takes(damage, hitPoint);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] A hit on a monster: " + e.Message); }
		}
	}

	/// <summary>A monster's death isn't one of the Raft animal that carries it: no achievement for that, nor its cry.</summary>
	[HarmonyPatch(typeof(AI_StateMachine_Animal), "OnDeath")]
	static class MonsterDeathPatch
	{
		static bool Prefix(AI_StateMachine_Animal __instance) { return MonsterBody.All.Count == 0 || MonsterBody.Of(__instance.networkBehaviour) == null; }
	}
}
