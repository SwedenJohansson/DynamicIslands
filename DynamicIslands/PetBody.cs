using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// One of the raft's own animals (PetKinds), carried unseen by Raft's clucker: Raft catches it, carries it, names it, saves it and sends where it is;
	/// this shows it, says what it is doing and takes the hits. On an island Raft's clucker walks for it; on the raft PetBrain does (host).
	/// </summary>
	public sealed class PetBody : MonoBehaviour
	{
		public static readonly List<PetBody> All = new List<PetBody>();

		public PetKind Kind { get; private set; }
		public AI_NetworkBehaviour_Domestic Ai { get; private set; }
		public AI_StateMachine_Domestic Machine { get; private set; }
		public AI_Movement Move { get; private set; }
		public PetMoves Moves { get; private set; }
		public PetBrain Brain { get; private set; }
		public SkinnedMeshRenderer Skin { get; private set; }
		public Transform Holder { get; private set; }

		/// <summary>0 just born, 1 grown.</summary>
		public float Age = 1f;
		public bool Hungry;
		/// <summary>It has slept in its own bed.</summary>
		public bool Rested;
		/// <summary>What it does on the raft (the host decides).</summary>
		public PetMood Mood = PetMood.Stand;
		/// <summary>Tests: it stays in this one, where it is.</summary>
		internal PetMood? MoodForTest;

		/// <summary>The brain has put it somewhere (or turned it) at once: its paws stand there.</summary>
		internal void SetDown() { setDown = true; } bool setDown;
		internal MonsterShape Shape { get { return look != null && look.Ready ? look.Shape : null; } }
		public uint Index { get { return Ai != null ? Ai.ObjectIndex : 0u; } }
		public bool Grown { get { return Age >= 1f; } }
		public float Scale { get { return (Ai != null ? Mathf.Max(0.05f, Ai.scaledSize) : 1f) * Young; } }
		float Young { get { return Mathf.Lerp(PetKinds.YoungSize, 1f, Age); } }
		public bool Dead { get { return deadAt >= 0f; } }
		public bool Carried { get { return Ai != null && Ai.carryScript != null && Ai.carryScript.IsBeingCarried; } }
		public bool Caught { get { return Ai != null && Ai.captureScript != null && Ai.captureScript.IsCaptured; } }
		public bool Tame { get { return Ai != null && Ai.IsTamed; } }
		/// <summary>Stands on the raft by itself: PetBrain's.</summary>
		public bool OnRaft { get { return Ai != null && !Dead && Ai.DomesticState == DomesticStateType.Raft && !Carried && !Caught; } }
		public static Transform Pivot { get { GameManager g = SingletonGeneric<GameManager>.Singleton; return g != null ? g.lockedPivot : null; } }
		public Vector3 Middle { get { return (Holder != null ? Holder.position : transform.position) + Vector3.up * Kind.Height * 0.55f * Scale; } }
		/// <summary>What a player has called it (Raft's name tag), made safe to show; null: nothing yet.</summary>
		public string Name { get { try { string n = Ai != null && Ai.nameTag != null ? Ai.nameTag.GetText() : null; if (string.IsNullOrEmpty(n)) return null; if (n != rawName) { rawName = n; cleanName = PetNames.Clean(n, PetNames.Most(Ai.nameTag)); if (cleanName.Length == 0) cleanName = null; } return cleanName; } catch { return null; } } }
		string rawName, cleanName; public PetTag Tag { get; private set; }
		/// <summary>"Your dog", or "Rex the dog".</summary>
		public string Called { get { string n = Name; return n == null ? "Your " + Kind.Label.ToLowerInvariant() : n + " the " + Kind.Label.ToLowerInvariant(); } }

		MonsterLooks.Look look; Transform[] bones; Transform net, tag, carryBox; readonly List<Collider> boxes = new List<Collider>(); GameObject sign; Renderer signFace;
		float hurtAt = -99f, deadAt = -1f, yaw, nextIdle, nextStep, wait, born, boxFor = -1f, healthFor = -1f; bool inRaft, placed, gone, removed; Vector3 lastAt; int healthTries; Collider take;

		public static PetBody Of(AI_NetworkBehaviour ai) { return ai != null ? ai.GetComponent<PetBody>() : null; }
		public static PetBody Of(Network_Entity e) { return e == null ? null : e.GetComponentInParent<PetBody>(); }

		public static PetBody Put(AI_NetworkBehaviour ai, PetKind kind, float age = 1f)
		{
			var d = ai as AI_NetworkBehaviour_Domestic; if (d == null || kind == null) return null;
			PetBody b = Of(ai); if (b != null) { if (b.Kind == kind) return b; Debug.LogWarning("[CUSTOM ISLANDS] #" + ai.ObjectIndex + " is a " + b.Kind.Label + ", not a " + kind.Label); return b; }
			b = ai.gameObject.AddComponent<PetBody>(); b.Setup(d, kind, age); return b;
		}

		void Setup(AI_NetworkBehaviour_Domestic ai, PetKind kind, float age)
		{
			Ai = ai; Kind = kind; Age = age; All.Add(this); born = Time.time; Machine = ai.GetComponent<AI_StateMachine_Domestic>(); Move = ai.GetComponentInChildren<AI_Movement>(true); look = MonsterLooks.Want(kind.Name, true);
			nextIdle = Time.time + UnityEngine.Random.Range(5f, 20f); yaw = Heading();
			try { HideClucker(); } catch (Exception e) { Debug.LogError("[CUSTOM ISLANDS] The " + kind.Label + "'s carrier: " + e); }
			if (ai.networkEntity != null) ai.networkEntity.OnDamageTakenEvent += OnHurt;
			WorldShiftManager.OnWorldShift += OnShift; Brain = new PetBrain(this);
		}

		void OnDestroy()
		{
			All.Remove(this); WorldShiftManager.OnWorldShift -= OnShift;
			if (Ai != null && Ai.networkEntity != null) Ai.networkEntity.OnDamageTakenEvent -= OnHurt;
			if (Dead && !gone && Holder != null) Puff();
		}

		void OnShift(Vector3 shift) { if (Moves != null && !inRaft) { Moves.Moved(-shift); lastAt -= shift; } }

		#region The clucker under it

		void HideClucker()
		{
			CaptureAnimal c = Ai.captureScript; Traverse m = Traverse.Create(Machine); GameObject n = null;
			foreach (AI_State_Captured s in GetComponentsInChildren<AI_State_Captured>(true)) n = Traverse.Create(s).Field("capturedNetModel").GetValue<GameObject>() ?? n;
			net = n != null ? n.transform : null; tag = Ai.nameTag != null ? Ai.nameTag.transform : null; carryBox = Ai.carryScript != null ? Ai.carryScript.transform : null;
			foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
			{
				if (net != null && r.transform.IsChildOf(net) || tag != null && r.transform.IsChildOf(tag)) continue;
				r.enabled = false; r.forceRenderingOff = true;
			}
			foreach (Animator a in GetComponentsInChildren<Animator>(true)) a.cullingMode = AnimatorCullingMode.CullCompletely;
			take = Ai.pickupItemChanneling != null ? Traverse.Create(Ai.pickupItemChanneling).Field("pickupCollider").GetValue<Collider>() : null; if (take != null) take.enabled = false;
			// its body's own boxes are a clucker's: ours are on our joints (Build)
			foreach (RagdollPart p in GetComponentsInChildren<RagdollPart>(true))
			{
				foreach (Collider k in p.GetComponentsInChildren<Collider>(true)) if (k != take && (carryBox == null || !k.transform.IsChildOf(carryBox))) k.enabled = false;
				Rigidbody b = p.GetComponent<Rigidbody>(); if (b != null) { b.isKinematic = true; b.useGravity = false; }
			}
			// its cries are not our animal's, and it doesn't bleed
			m.Field("playDamageFromAnimation").SetValue(true); m.Field("takeDamageParticleName").SetValue("");
			var dead = new GameObject("CI_PetDead"); dead.transform.SetParent(transform, false); var d = dead.AddComponent<PetDeadState>(); d.stateIndex = PetDeadState.Index; d.IsFearlessInState = true; d.Body = this; Machine.deadState = d; Machine.damageTakenState = null;
			// (Raft's tag waits unseen for our model's neck; a name from before we knew the animal is made safe too)
			if (tag != null) { tag.SetParent(transform, true); tag.localScale = Vector3.one * 0.0001f; string n0 = Ai.nameTag.GetText(); if (!string.IsNullOrEmpty(n0)) Ai.nameTag.SetText(PetNames.Clean(n0, PetNames.Most(Ai.nameTag)), false); }
		}

		/// <summary>The boxes to pick it up by and the net it is caught in are as big as it is.</summary>
		void Fit()
		{
			float s = Scale; if (Mathf.Abs(boxFor - s) < 0.02f) return; boxFor = s;
			if (carryBox != null)
			{
				BoxCollider[] b = carryBox.GetComponents<BoxCollider>(); Vector3 by = carryBox.lossyScale; float w = Mathf.Max(0.30f, Kind.Radius * 2.2f * s), h = Mathf.Max(0.32f, Kind.Height * s), l = Mathf.Max(0.34f, Kind.Length * s);
				for (int i = 0; i < b.Length; i++)
				{
					Vector3 mid = i == 0 ? new Vector3(0f, h * 0.5f, 0f) : new Vector3(0f, h * 0.75f, l * 0.25f), size = i == 0 ? new Vector3(w, h, l) : new Vector3(w * 0.6f, h * 0.5f, l * 0.45f);
					b[i].size = new Vector3(size.x / Mathf.Max(0.01f, by.x), size.y / Mathf.Max(0.01f, by.y), size.z / Mathf.Max(0.01f, by.z)); Transform up = Move != null && Move.model != null ? Move.model : transform;
					b[i].center = carryBox.InverseTransformPoint(up.position + up.rotation * mid);
				}
			}
			if (net != null) { float k = Mathf.Max(Kind.Length / 0.60f, Kind.Height / 0.62f) * Young; net.localScale = new Vector3(Mathf.Max(0.5f, k * 0.9f), Mathf.Max(0.4f, k * 0.8f), Mathf.Max(0.5f, k)); }
		}

		#endregion

		#region The model

		void Build()
		{
			var go = new GameObject("CI_Pet"); go.transform.SetParent(transform, false); Holder = go.transform; MonsterShape s = look.Shape; bones = new Transform[s.Joints.Length];
			for (int i = 0; i < bones.Length; i++) { bones[i] = new GameObject(s.Joints[i]).transform; bones[i].SetParent(Holder, false); bones[i].localPosition = s.Binds[i]; }
			Skin = go.AddComponent<SkinnedMeshRenderer>(); Skin.sharedMesh = look.Mesh; look.PutOn(Skin); Skin.bones = bones; Skin.rootBone = Holder; Skin.quality = SkinQuality.Bone4; Skin.updateWhenOffscreen = false; Bounds b = look.Mesh.bounds; b.Expand(b.size.magnitude * 0.7f); Skin.localBounds = b;
			int layer = LayerMask.NameToLayer("Ragdoll"); if (layer < 0) layer = 30;
			foreach (KeyValuePair<int, Bounds> x in look.Boxes)
			{
				var h = new GameObject("Hit"); h.layer = layer; h.transform.SetParent(bones[x.Key], false); var c = h.AddComponent<BoxCollider>(); c.center = x.Value.center; c.size = x.Value.size; boxes.Add(c);
				if (Ai.networkEntity != null) h.AddComponent<Network_Entity_Redirect>().entity = Ai.networkEntity;
			}
			Moves = PetMoves.Make(Kind.Name, s); Moves.Ground = GroundAt; Moves.Awake = true; Tint(); Tag = PetTag.Make(this, tag, s); placed = false;
		}

		/// <summary>The builder's colour of its spot on an island.</summary>
		void Tint() { CreatureSpawnPoint p = CreatureSpawner.SpotOf(Ai); if (p != null && ObjectProps.HasTint(p.Props)) ObjectProps.ApplyTint(Holder.gameObject, ObjectProps.Tint(p.Props), ObjectProps.TintStrength(p.Props)); }

		float Heading() { return Move != null && Move.model != null ? Move.model.eulerAngles.y : transform.eulerAngles.y; }

		void Update()
		{
			// (the host: Raft's own walking on the raft is off, PetBrain walks)
			if (Ai == null) return; Health();
			// (its body goes away from here, not from the dead state: Raft may put a dead animal in another state, when the floor under it goes for one, and then it would lie there for good)
			if (Dead && !removed && Raft_Network.IsHost && Time.time - deadAt > PetDeadState.Lies + 0.4f) { removed = true; NetworkIDManager.SendIDBehaviourDead(Index, typeof(AI_NetworkBehaviour), true); return; }
			if (Raft_Network.IsHost) { FromSea(); Astray(); }
			if (Raft_Network.IsHost && OnRaft && Machine != null && Machine.currentState != null) { if (!MoodForTest.HasValue) Brain.Tick(Time.deltaTime); } else if (Raft_Network.IsHost) Brain.Leave();
		}

		/// <summary>Points it has left (of PetKinds.Health): the same on every player's machine.</summary>
		internal float Points { get { Stat_Health h = Ai != null && Ai.networkEntity != null ? Ai.networkEntity.stat_health : null; return h != null ? h.Value : -1f; } }
		float wet;
		/// <summary>Host: a tame one that was put down in the sea swims for some seconds and climbs on the raft again, wherever that has sailed.</summary>
		void FromSea()
		{
			if (!Tame || Dead || Carried || Caught || Ai.DomesticState != DomesticStateType.Water || Pivot == null) { wet = 0f; return; }
			wet += Time.deltaTime; if (wet < 5f) return; wet = 3f; Vector3 spot; if (!Brain.Home(out spot)) return;
			transform.position = Pivot.TransformPoint(spot); transform.SetParent(Pivot, true); Ai.QuickTameLate(); PetWorld.TellSound(this, "step"); PetWorld.Log("the " + Kind.Label + " #" + Index + " is out of the sea, on the raft at " + spot.ToString("F1"));
		}
		float astray;
		/// <summary>Host: a tame one that Raft takes for one on an island though it stands on the raft. Raft asks the player who puts it down, not the animal: one who stands on the
		/// rim of a thing (his middle beside it, his feet too high over the deck for Raft's 1 m ray) isn't "on the raft", so the animal was left to the world, nobody led it, and
		/// the raft sailed off from under it. Within a second or so it is on the raft's floor. Also one put down just over the edge. On an island it stays where it was put.</summary>
		void Astray()
		{
			if (!Tame || Dead || Carried || Caught || Ai.DomesticState != DomesticStateType.Landmark || Pivot == null) { astray = 0f; return; }
			astray += Time.deltaTime; if (astray < 1.2f) return; astray = 0.7f; int under = PetFloor.Below(transform.position); if (under == 2) return; Vector3 spot; if (!Brain.Down(out spot)) { astray = -4f; return; }
			if (under == 0) { Vector3 off = Pivot.InverseTransformPoint(transform.position) - spot; off.y = 0f; if (off.magnitude > 4f) { astray = -4f; return; } }
			transform.position = Pivot.TransformPoint(spot); transform.SetParent(Pivot, true); Ai.QuickTameLate(); PetWorld.TellSound(this, "step"); PetWorld.Log("the " + Kind.Label + " #" + Index + " was put down " + (under == 1 ? "on the raft from the top of a thing" : "beside the raft") + ", it is on its floor at " + spot.ToString("F1"));
		}

		/// <summary>Its health is the same whatever it is hit with: so many hits.</summary>
		void Health()
		{
			if (healthTries > 6 && Mathf.Approximately(healthFor, Age)) return; Stat_Health h = Ai.networkEntity != null ? Ai.networkEntity.stat_health : null; if (h == null) return;
			healthTries++; healthFor = Age; if (Mathf.Approximately(h.Max, PetKinds.Health)) return; 
			// (never by its share: Raft's save and its message to one who joins carry the points themselves, and give them to a clucker, which has more: each load would weaken it)
			float max = h.Max, points = h.Value; h.SetMaxValue(PetKinds.Health); if (points > 0f) h.Value = max < PetKinds.Health && points >= max - 0.01f ? PetKinds.Health : Mathf.Min(points, PetKinds.Health);
		}

		void LateUpdate()
		{
			if (Ai == null || Kind == null) return; if (Moves == null) { if (!look.Ready) { if (look.Failed) look = MonsterLooks.Want(Kind.Name, true); return; } Build(); }
			bool dead = Ai.networkEntity != null && Ai.networkEntity.IsDead; if (dead && deadAt < 0f) Die(); Fit();
			float dt = Time.deltaTime; if (dt <= 0f) return; Transform pivot = Pivot; bool raft = pivot != null && transform.parent == pivot && !Carried; float scale = Scale, own = Ai.transform.lossyScale.x; Holder.localScale = Vector3.one * (scale / Mathf.Max(0.01f, own));
			PetMood mood = dead ? PetMood.Stand : Carried ? PetMood.Held : Caught ? PetMood.Down : raft ? MoodForTest ?? Mood : PetMood.Stand;
			Vector3 at; Quaternion turn;
			if (Carried) Hold(out at, out turn, scale); else { if (!dead) yaw = Heading(); at = transform.position; turn = Quaternion.AngleAxis(yaw, Vector3.up); if (!dead && Ai.DomesticState == DomesticStateType.Water) at += Vector3.down * Mathf.Max(0f, Kind.Height * 0.62f * scale - 0.18f); }
			Holder.position = at; Holder.rotation = turn;
			// the space it walks in: the raft's own while it is on it, so that the raft's sailing and turning is no walking
			Vector3 mine = raft ? pivot.InverseTransformPoint(at) : at; float way = raft ? (Quaternion.Inverse(pivot.rotation) * turn).eulerAngles.y : turn.eulerAngles.y;
			if (raft != inRaft || !placed) { if (placed) Moves.Moved(mine - lastAt); inRaft = raft; placed = true; ground.Clear(); if (setDown) Moves.Replant(); }
			else { Vector3 jump = mine - lastAt; jump.y = 0f; if (setDown || jump.magnitude > 0.2f + 1.5f * Kind.Run * dt) Moves.Replant(); } // (set down, not walked: the host knows it from the brain, the others see the jump)
			setDown = false;
			lastAt = mine;
			Sign(); Named();
			Camera cam = Camera.main; float far = cam != null ? (cam.transform.position - at).sqrMagnitude : 0f; bool seen = Skin.isVisible; wait += dt;
			float every = far > 14400f ? 0.25f : far > 3600f ? 0.066f : !seen && far > 100f ? 0.1f : 0f; if (wait < every) return; dt = Mathf.Min(wait, 0.1f); wait = 0f;
			Moves.At = mine; Moves.Yaw = way; Moves.Scale = scale; Moves.Mood = mood; Moves.HurtTime = Time.time - hurtAt; Moves.DeadTime = deadAt < 0f ? -1f : Time.time - deadAt; Look(raft, pivot);
			Moves.Step(dt); MonsterRig rig = Moves.Rig; for (int i = 0; i < bones.Length; i++) { bones[i].localPosition = rig.P[i]; bones[i].localRotation = rig.R[i]; }
			if (Tag != null) Tag.Step(rig, dt, Carried);
			if (dead) { if (!gone && Time.time - deadAt > PetDeadState.Lies) Puff(); return; }
			if (Moves.Stepped && far < 400f && Time.time > nextStep) { nextStep = Time.time + 0.14f; Sound("step"); }
			if (Time.time > nextIdle) { nextIdle = Time.time + UnityEngine.Random.Range(14f, 40f) * (Hungry ? 0.5f : 1f); if (mood != PetMood.Sleep && far < 900f) Sound(Hungry ? "hungry" : "idle"); }
		}

		public void Sound(string what) { string spec; if (Kind.Sounds.TryGetValue(what, out spec) || what == "hungry" && Kind.Sounds.TryGetValue("idle", out spec)) foreach (string one in spec.Split('+')) MonsterSounds.Play(one, Middle, Scale < 0.8f ? 0.6f : 1f); }

		/// <summary>In a player's arms: across their chest, or low in front of this machine's own player.</summary>
		void Hold(out Vector3 at, out Quaternion turn, float scale)
		{
			Network_Player p = Ai.carryScript.carryingPlayer; Camera cam = Camera.main; bool third = true; try { third = p.currentModel == null || p.currentModel.thirdPersonSettings.ThirdPersonState; } catch { }
			if (p.IsLocalPlayer && !third && cam != null)
			{
				Transform c = cam.transform; float y = c.eulerAngles.y, down = Mathf.DeltaAngle(0f, c.eulerAngles.x); Quaternion flat = Quaternion.Euler(Mathf.Clamp(down, -25f, 35f) * 0.6f, y, 0f);
				at = c.position + flat * new Vector3(0.05f, -0.30f, 0.62f) + Vector3.down * (Kind.Height * 0.86f * scale); turn = Quaternion.Euler(0f, y - 68f, 0f); return;
			}
			float body = p.currentModel != null ? p.currentModel.transform.eulerAngles.y : p.transform.eulerAngles.y; Quaternion b = Quaternion.Euler(0f, body, 0f);
			at = p.transform.position + b * new Vector3(0.02f, 0f, 0.36f) + Vector3.up * (0.24f - Kind.Height * 0.62f * scale); turn = b * Quaternion.Euler(0f, -84f, 0f);
		}

		/// <summary>Its head turns to a player near it, now and then, and to what it eats.</summary>
		void Look(bool raft, Transform pivot)
		{
			Moves.HasTarget = false; if (Dead || Mood == PetMood.Sleep) return; Network_Player best = null; float near = 4.5f * 4.5f; Vector3 me = Middle;
			foreach (Network_Player p in Players.All) { if (p == null) continue; float d = (p.transform.position - me).sqrMagnitude; if (d < near) { near = d; best = p; } }
			Moves.Glad = Mathf.MoveTowards(Moves.Glad, Hungry ? 0f : best != null ? 1f : 0.15f, Time.deltaTime * 0.7f); if (best == null || Mathf.PerlinNoise(Time.time * 0.13f, Index % 97) < 0.38f) return;
			Vector3 t = best.transform.position + Vector3.up * 0.5f; Moves.HasTarget = true; Moves.Target = raft ? pivot.InverseTransformPoint(t) : t;
		}

		#endregion

		#region Over it: hungry, and its name

		/// <summary>Hungry: what it wants to eat stands over it, for every player, until it has eaten.</summary>
		void Sign()
		{
			bool on = Hungry && !Dead && Tame; if (!on) { if (sign != null && sign.activeSelf) sign.SetActive(false); return; }
			if (sign == null) { sign = PetSign.Make(Kind, out signFace); sign.transform.SetParent(transform, false); }
			if (!sign.activeSelf) sign.SetActive(true); if (Camera.main != null) SignTo(Camera.main.transform.position);
		}
		/// <summary>The sign turns to the eye that looks (and to the camera of a test picture).</summary>
		float signSize = 0.27f;
		internal void SignTo(Vector3 eye)
		{
			if (sign == null || !sign.activeSelf || Holder == null) return;
			signSize = 0.27f * Mathf.Clamp((Holder.position - eye).magnitude / 6f, 1f, 2.2f); Vector3 at = Holder.position + Vector3.up * (Kind.Height * Scale + 0.06f + 0.5f * signSize + 0.015f * Mathf.Sin(Time.time * 2.2f)); sign.transform.position = at; sign.transform.rotation = Quaternion.LookRotation(at - eye, Vector3.up);
			float s = signSize / Mathf.Max(0.01f, transform.lossyScale.x); sign.transform.localScale = new Vector3(s, s, s);
		}

		/// <summary>Raft's tag on its neck from the day it is tame, and its name over it while this player looks at it.</summary>
		void Named()
		{
			if (tag == null || Tag == null) return; bool on = Tame && !Dead; if (on && !tag.gameObject.activeSelf) Ai.SetNameTagEnabled(true); if (Camera.main != null) TagTo(Camera.main.transform.position);
		}
		internal void TagTo(Vector3 eye) { if (Tag != null && Holder != null) Tag.Over(!Dead && Tame && PetNames.Looked == this, eye, Kind.Height * Scale + (Hungry ? signSize + 0.18f : 0.16f)); }

		#endregion

		#region Hits and death

		void OnHurt(float damage, Vector3 at, Vector3 normal, EntityType by, bool local)
		{
			if (damage <= 0f || Dead) return; hurtAt = Time.time; Color c = Fur; for (int i = 0; i < 9; i++) MonsterFx.Emit(MonsterFx.Puffs, at + UnityEngine.Random.insideUnitSphere * 0.06f, normal * 0.5f + UnityEngine.Random.insideUnitSphere * 0.7f, c, UnityEngine.Random.Range(0.05f, 0.12f), UnityEngine.Random.Range(0.4f, 0.8f));
			if (Ai.networkEntity != null && !Ai.networkEntity.IsDead) Sound("hurt"); if (Raft_Network.IsHost) Brain.Hurt(at);
		}

		Color Fur { get { switch (Kind.Name) { case "Dog": return new Color(0.80f, 0.60f, 0.38f, 0.8f); case "Cat": return new Color(0.62f, 0.58f, 0.54f, 0.8f); case "Rabbit": return new Color(0.66f, 0.54f, 0.40f, 0.8f); case "Tortoise": return new Color(0.5f, 0.48f, 0.34f, 0.8f); case "Piglet": return new Color(0.9f, 0.68f, 0.62f, 0.8f); default: return new Color(0.75f, 0.74f, 0.72f, 0.8f); } } }

		void Die()
		{
			deadAt = Time.time; if (Time.time - born < 1.5f) deadAt = Time.time - 10f; else Sound("die"); foreach (Collider c in boxes) c.enabled = false; if (carryBox != null) foreach (Collider c in carryBox.GetComponents<Collider>()) c.enabled = false; if (tag != null) tag.gameObject.SetActive(false); if (Tag != null) Tag.Hide();
			if (net != null) net.gameObject.SetActive(false);
		}

		void Puff() { gone = true; if (Skin != null) Skin.enabled = false; Vector3 at = Holder.position; Color c = Fur; float s = Kind.Length * Scale; for (int i = 0; i < 26; i++) MonsterFx.Emit(MonsterFx.Puffs, at + new Vector3(UnityEngine.Random.Range(-s, s) * 0.4f, UnityEngine.Random.Range(0.02f, 0.25f) * (0.5f + s), UnityEngine.Random.Range(-s, s) * 0.4f), Vector3.up * UnityEngine.Random.Range(0.1f, 0.6f) + UnityEngine.Random.insideUnitSphere * 0.4f, c, UnityEngine.Random.Range(0.12f, 0.30f), UnityEngine.Random.Range(0.7f, 1.3f)); }

		#endregion

		#region The ground under its feet

		struct Cell { public float High, Until; }
		readonly Dictionary<long, Cell> ground = new Dictionary<long, Cell>(); static readonly RaycastHit[] rays = new RaycastHit[16]; static int groundMask;

		/// <summary>The height under a foot: on the raft its floor, on an island the ground (read every quarter of a metre and kept a while).</summary>
		float GroundAt(Vector3 p)
		{
			if (inRaft || Carried) return lastAt.y; if (Ai.DomesticState == DomesticStateType.Water && Tame) return lastAt.y - 0.3f;
			const float grid = 0.25f; float x = p.x / grid, z = p.z / grid; int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z); x -= ix; z -= iz;
			return Mathf.Lerp(Mathf.Lerp(Read(ix, iz, grid), Read(ix + 1, iz, grid), x), Mathf.Lerp(Read(ix, iz + 1, grid), Read(ix + 1, iz + 1, grid), x), z);
		}
		float Read(int x, int z, float grid)
		{
			long key = ((long)x << 32) ^ (uint)z; Cell c; float now = Time.time; if (ground.TryGetValue(key, out c) && now < c.Until) return c.High; if (ground.Count > 400) ground.Clear();
			if (groundMask == 0) groundMask = (int)LayerMasks.MASK_GroundMask | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			float y = transform.position.y, best = float.MinValue; int n = Physics.RaycastNonAlloc(new Vector3(x * grid, y + 0.45f, z * grid), Vector3.down, rays, 0.95f, groundMask, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) { Collider k = rays[i].collider; if (k == null || k.attachedRigidbody != null || rays[i].point.y <= best || k.transform.IsChildOf(transform)) continue; best = rays[i].point.y; }
			c.High = best > float.MinValue ? best : y; c.Until = now + 3f + (key & 7) * 0.2f; ground[key] = c; return c.High;
		}

		#endregion
	}

	/// <summary>Dead: it lies a moment, then it is gone in a puff; what it leaves lies there at once (PetWorld).</summary>
	public sealed class PetDeadState : AI_State
	{
		public const uint Index = 102; public const float Lies = 1.7f;
		public PetBody Body;
		public override void EnterState()
		{
			base.EnterState(); if (!Raft_Network.IsHost || Body == null) return;
			try { if (Body.Ai.carryScript != null && Body.Carried) Body.Ai.carryScript.OnStopCarry(Body.Ai.carryScript.carryingPlayer, false); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] A dead animal in somebody's arms: " + e.Message); }
			try { stateMachine.movement.SetMovementType(MovementType.None); } catch { }
			PetWorld.Died(Body);
		}
	}

	/// <summary>The sign over a hungry animal: a bubble with what it eats in it.</summary>
	static class PetSign
	{
		static Texture2D bubble; static Material bubbleLook; static readonly Dictionary<PetDiet, Material> foods = new Dictionary<PetDiet, Material>(); static Mesh quad;

		static Mesh Quad { get { if (quad == null) quad = Card(new Rect(0f, 0f, 1f, 1f)); return quad; } }
		static Mesh Card(Rect r) { var card = new Mesh { name = "CI_PetSign", vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) }, uv = new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; card.RecalculateBounds(); return card; }
		/// <summary>Raft's icons lie many on one picture, and the sprites' shader takes no offset: the card itself shows only its part.</summary>
		static readonly Dictionary<PetDiet, Mesh> cards = new Dictionary<PetDiet, Mesh>();

		public static GameObject Make(PetKind k, out Renderer face)
		{
			var go = new GameObject("CI_PetHungry"); go.AddComponent<MeshFilter>().sharedMesh = Quad; face = go.AddComponent<MeshRenderer>(); if (bubbleLook == null) bubbleLook = Look(Bubble(), 3010); Plain(face, bubbleLook);
			var f = new GameObject("Food"); f.transform.SetParent(go.transform, false); f.transform.localPosition = new Vector3(0f, 0.06f, -0.02f); f.transform.localScale = new Vector3(0.62f, 0.62f, 1f); MeshFilter shape = f.AddComponent<MeshFilter>(); Material m; Sprite s = null; Mesh card;
			if (!foods.TryGetValue(k.Eats, out m) || m == null)
			{
				Item_Base i = (k.Eats & PetDiet.Grass) != 0 ? ItemManager.GetItemByName("Placeable_Cropplot_Grass") : PetItems.Tray((k.Eats & PetDiet.Meat) != 0); if (i != null && i.settings_Inventory != null) s = i.settings_Inventory.Sprite;
				foods[k.Eats] = m = Look(s != null ? s.texture : Texture2D.whiteTexture, 3011); if (s != null) { Rect r = s.textureRect; Texture t = s.texture; cards[k.Eats] = Card(new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height)); }
			}
			shape.sharedMesh = cards.TryGetValue(k.Eats, out card) && card != null ? card : Quad; Renderer fr = f.AddComponent<MeshRenderer>(); Plain(fr, m); return go;
		}
		static void Plain(Renderer r, Material m) { r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; }
		static Material Look(Texture t, int queue) { return new Material(Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default")) { mainTexture = t, renderQueue = queue }; }

		/// <summary>A white bubble with a red rim and a little tail.</summary>
		static Texture2D Bubble()
		{
			if (bubble != null) return bubble; const int n = 128; bubble = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "CI_PetBubble", wrapMode = TextureWrapMode.Clamp }; var px = new Color[n * n];
			for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
			{
				float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.56f, d = Mathf.Sqrt(u * u + v * v) - 0.40f, low = (y + 0.5f) / n, w = Mathf.Max(0f, (low - 0.03f) * 0.62f), tail = low < 0.22f ? Mathf.Abs(u) - w : 1f; d = Mathf.Min(d, tail);
				float a = Mathf.Clamp01(0.5f - d * n * 0.5f), rim = Mathf.Clamp01(0.5f + (d + 0.045f) * n * 0.5f); Color c = Color.Lerp(new Color(0.98f, 0.96f, 0.90f), new Color(0.80f, 0.22f, 0.14f), rim); c.a = a; px[y * n + x] = c;
			}
			bubble.SetPixels(px); bubble.Apply(true, true); return bubble;
		}
	}
}
