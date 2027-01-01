using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The monsters' attacks as one player sees them: dust, spikes, boulders, marks on the ground - and whether they hit that player.
	/// Every player's machine works this out for its own player only, at its own place and time: what you see is what hits you. The
	/// damage then goes Raft's own way (Network_Host.DamageEntity: game mode, armour, other players).
	/// </summary>
	public static class MonsterFx
	{
		/// <summary>Tests: hits on this machine's player: how many, the last one's damage and whose it was.</summary>
		public static int Landed; public static float LastDamage; public static string LastFrom = ""; internal static System.Action<string, float> Blow;

		static Network_Player Me { get { Raft_Network n = ComponentManager<Raft_Network>.Value; try { return n != null ? n.GetLocalPlayer() : null; } catch { return null; } } }

		internal static Network_Player MyPlayer { get { return Me; } }

		static bool CanBeHit(Network_Player me, bool water)
		{
			if (me == null || me.Stats == null || me.PlayerScript == null || me.PlayerScript.IsDead || me.PersonController == null || me.PersonController.HasRaftAsParent) return false;
			return true;
		}

		/// <summary>The builder's damage setting of the monster's spot (one a boss called: Raft's own numbers).</summary>
		public static float Harder(MonsterBody b)
		{
			CreatureSpawnPoint p = CreatureSpawner.SpotOf(b.Ai);
			return p == null || p.Summoned.Contains(b.Ai) ? 1f : ObjectProps.Damage(p.Props);
		}

		/// <summary>What one hit takes on Normal, before armour (never more than the hardest hit allowed for made-stronger animals).</summary>
		public static float DamageOf(MonsterBody b, MonsterAttack a)
		{
			EntityVariables v = MonsterBrain.Mode(b); if (v != null && v.isTame) return 0f;
			return Mathf.Max(a.Damage, Mathf.Min(a.Damage * Harder(b), CreatureSpawner.HardestHit)) * Mathf.Min(1f, Harder(b) < 1f ? Harder(b) : 1f) * (v != null ? v.damageMultiplier : 1f);
		}

		/// <summary>Hits this machine's player.</summary>
		static void Strike(MonsterBody b, MonsterAttack a, Vector3 from, float share = 1f)
		{
			Network_Player me = Me; if (!CanBeHit(me, b.Kind.Water)) return;
			float damage = DamageOf(b, a) * share; if (b.Kind.Deep != null) damage = MonsterFxDeep.Fair(b, a, damage, me); Landed++; b.Landed++; LastDamage = damage; LastFrom = b.Kind.Name + "/" + a.Act; if (damage <= 0f) return;
			Network_Host host = ComponentManager<Network_Host>.Value; Vector3 at = me.FeetPosition + Vector3.up, away = at - from; away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : b.transform.forward;
			if (Blow != null) Blow((b.Kind.Secret ? "quiet" : b.Kind.Label) + " " + a.Act, damage);
			if (host != null) host.DamageEntity(me.Stats, null, damage, at, -away, EntityType.Enemy);
			float push = Mathf.Lerp(1f, b.Scale, 0.4f);
			if (a.Push != 0f || a.Lift > 0f) me.PersonController.AddExternalVelocity(away * a.Push * push + Vector3.up * a.Lift * push * (b.Kind.Water ? 0f : 1f), 0.25f);
			MonsterSounds.Play(b.Kind, "land" + a.Act, at, b.Scale);
		}

		static bool Between(MonsterBody b, Vector3 from, Vector3 to) { return !Helper.HasClearVision(from, to, LayerMasks.MASK_Obstruction, (to - from).magnitude - 0.4f); }

		/// <summary>An attack's moment to hit (its n-th) has come here.</summary>
		public static void Hit(MonsterBody b, int act, int n)
		{
			MonsterAttack a = act < b.Kind.Attacks.Length ? b.Kind.Attacks[act] : null; if (a == null) return;
			float s = b.Scale; Vector3 at = b.transform.position, fwd = b.Holder.forward; string name = b.Kind.Name;
			MonsterSounds.Play(b.Kind, "hit" + act, at + fwd * a.Ahead * s, s);
			if (b.Kind.Deep != null) { MonsterFxDeep.Hit(b, a, n); return; }
			if (b.Kind.Stages > 1 && Q14.Hit(b, a, n, at, fwd)) return;
			switch (a.Reach)
			{
				case MonsterReach.Throw: if (b.Kind.Ghostly) return; MonsterBoulder.Throw(b, a, b.Joint("aR3"), b.ActTarget); return;
				case MonsterReach.Ring: { Vector3 c = b.OnGround(b.Kind.Ghostly ? at : at + fwd * 0.9f * s); MonsterRing.Start(b, a, c); if (b.Kind.Ghostly) { Wail(b.Joint("jaw"), s); Shake(c, 0.7f * s); return; } Dust(c, 1.5f * s, 26, Stone); Shake(c, 0.5f * s); return; }
				case MonsterReach.Cloud: MonsterCloud.Start(b, a, b.Kind.Water ? b.Middle + fwd * a.Ahead * s : at + fwd * a.Ahead * s + Vector3.up * 0.9f * s); return;
				case MonsterReach.Dash: case MonsterReach.None: return;
				case MonsterReach.Coil:
					// (the first is the catch, the others squeeze whoever it caught)
					Bubbles(b.Middle, a.Radius * s, n == 0 ? 30 : 14);
					if (n == 0 && Reaches(b, a, at, fwd)) { b.Holding = true; b.HeldAt = Time.time; b.PassThrough(Me.PersonController.controller); Strike(b, a, at); if (Time.time > nextTold) { nextTold = Time.time + 45f; IslandInfo.ShowMessage("The " + b.Kind.Label.ToLowerInvariant() + " has you in its coils: hit it and it lets go!"); } }
					else if (n > 0 && b.Holding && !b.HurtSince(b.HeldAt)) Strike(b, a, at);
					return;
				case MonsterReach.Line: if (name == "Frosthorn") { MonsterSpikes.Start(b, a, at + fwd * 1.3f * s, fwd); Shake(at, 0.35f * s); return; } break;
				case MonsterReach.Landing: Dust(b.OnGround(at), a.Radius * s, 22, name == "Warhorse" ? Pale : Sand); Shake(at, 0.4f * s); break;
				case MonsterReach.Spot: if (name == "GiantCrab") { Vector3 c = b.OnGround(at + fwd * a.Ahead * s); Dust(c, a.Radius * s, 24, Sand); Shake(c, 0.45f * s); } else if (b.Kind.Water) Bubbles(b.Middle + fwd * a.Ahead * s, a.Radius * s, name == "MantisShrimp" ? 40 : 12); break;
				case MonsterReach.Ball: if (name == "StormJelly") Spark(b.Middle, a.Radius * s, act == 0); else Bubbles(b.Middle, a.Radius * 1.6f * s, 40); break;
			}
			if (Reaches(b, a, at, fwd)) Strike(b, a, at);
		}

		/// <summary>Whether an attack's shape reaches this machine's player now.</summary>
		static bool Reaches(MonsterBody b, MonsterAttack a, Vector3 at, Vector3 fwd)
		{
			Network_Player me = Me; if (!CanBeHit(me, b.Kind.Water)) return false;
			float s = b.Scale, body = 0.3f; Vector3 feet = me.FeetPosition, chest = feet + Vector3.up * 0.9f, d = chest - b.Middle; if (Between(b, b.Middle, chest)) return false;
			if (b.Kind.Water) { if (a.Reach == MonsterReach.Ball) return d.magnitude < a.Radius * s + body; return (chest - (b.Middle + fwd * a.Ahead * s)).magnitude < a.Radius * s + body + 0.25f; }
			float up = feet.y - at.y; if (up > Mathf.Max(1.6f, b.Kind.Height * 0.9f) * s + 0.2f || up < -1.9f - 0.4f * s) return false;
			d = feet - at; d.y = 0f; float m = d.magnitude;
			switch (a.Reach)
			{
				case MonsterReach.Spot: { Vector3 e = d - fwd * a.Ahead * s; e.y = 0f; return e.magnitude < a.Radius * s + body; }
				case MonsterReach.Arc: return m < a.Radius * s + body && (m < 0.5f * s || Vector3.Angle(fwd, d) < a.Angle * 0.5f + 6f);
				case MonsterReach.Line: { float along = Vector3.Dot(d, fwd); return along > -0.2f && along < a.Ahead * s + body && (d - fwd * along).magnitude < a.Radius * s + body; }
				case MonsterReach.Landing: { Vector3 e = feet - (b.ActTarget != Vector3.zero ? b.ActTarget : at); e.y = 0f; return Mathf.Min(m, e.magnitude) < a.Radius * s + body && e.magnitude < a.Radius * s + 1f; }
			}
			return false;
		}

		static float nextTold;
		/// <summary>In its coils: this machine's player is kept in the middle of them until it is hit, or lets go by itself.</summary>
		static void Hold(MonsterBody b, MonsterAttack a, float t)
		{
			if (!b.Holding) return;
			Network_Player me = Me; Vector3 d = Vector3.zero; if (me != null) d = b.Middle - (me.FeetPosition + Vector3.up * 0.9f);
			if (!CanBeHit(me, true) || b.HurtSince(b.HeldAt) || t > a.Holds || d.magnitude > 4f * b.Scale) { b.Holding = false; return; }
			CharacterController cc = me.PersonController.controller; if (cc == null || !cc.enabled) return;
			cc.Move(Vector3.ClampMagnitude(d, 7f * Time.deltaTime));
		}

		/// <summary>Every frame of an attack: a dash hits whoever is in its way, once; a coil holds.</summary>
		public static void During(MonsterBody b, int act, float t)
		{
			MonsterAttack a = act >= 0 && act < b.Kind.Attacks.Length ? b.Kind.Attacks[act] : null;
			if (a != null && b.Kind.Deep != null) { MonsterFxDeep.During(b, a, t); return; }
			if (a != null && a.Reach == MonsterReach.Coil) { Hold(b, a, t); return; }
			if (a == null || a.Reach != MonsterReach.Dash) return;
			if (t < a.GoFrom) { b.DashAt = b.Middle + b.Holder.forward * a.Ahead * b.Scale; b.DashFrom = b.Middle; return; }
			bool last = t > a.GoTo + 0.06f; if (last && b.DashAt == null) return;
			if ((b.Kind.Name == "Lion" || b.Kind.Name == "Crocodile" || b.Kind.Name == "Gorilla") && UnityEngine.Random.value < 0.4f) Dust(b.OnGround(b.transform.position - b.Holder.forward * 0.6f * b.Scale), 0.5f * b.Scale, 3, Sand);
			// (the whole way since the last frame counts: on a slow machine it is metres further at once)
			float s = b.Scale; Vector3 head = b.Middle + b.Holder.forward * a.Ahead * s, was = b.DashAt ?? head; b.DashAt = last ? (Vector3?)null : head; if (b.Struck) return;
			Network_Player me = Me; if (!CanBeHit(me, b.Kind.Water)) return;
			Vector3 chest = me.FeetPosition + Vector3.up * 0.9f, way = head - was; float along = way.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(chest - was, way) / way.sqrMagnitude) : 1f; Vector3 d = chest - (was + way * along);
			if (!b.Kind.Water) { if (Mathf.Abs(d.y) > b.Kind.Height * 0.5f * s + 0.9f) return; d.y = 0f; }
			if (d.magnitude > a.Radius * s + 0.3f || Between(b, was + way * along - b.Holder.forward * a.Ahead * s, chest)) return;
			// (a ghost flies through walls, but one who got behind a wall in time is safe from it)
			if (b.Kind.Ghostly && !MonsterGhost.Way(b.DashFrom, chest)) return;
			b.Struck = true; Strike(b, a, b.transform.position);
		}

		/// <summary>The host has decided where a leap or a boulder comes down, or where the ice runs: marked on the ground.</summary>
		public static void Aim(MonsterBody b, Vector3 to)
		{
			MonsterAttack a = b.Act >= 0 && b.Act < b.Kind.Attacks.Length ? b.Kind.Attacks[b.Act] : null; if (a == null) return;
			if (b.Kind.Deep != null) { MonsterFxDeep.Aim(b, to); return; }
			if (b.Kind.Stages > 1) { Q14.Aim(b, a, to); return; }
			if (a.Reach == MonsterReach.Line) { MonsterMark.Line(b, b.transform.position, to, a.Radius * b.Scale, 1.1f / b.Slow); return; }
			if (b.Kind.Ghostly && a.Reach == MonsterReach.Throw) { b.Ghost?.Aims.Add(to); MonsterMark.Spot(b, to, a.Radius * b.Scale, a.Locks / b.Slow + MonsterFlung.Flight(b.Middle, to)); return; }
			float wait = a.Reach == MonsterReach.Throw ? 1.5f : 0.8f / b.Slow;
			MonsterMark.Spot(b, to, a.Radius * b.Scale, wait);
		}

		internal static void Struck(MonsterBody b, MonsterAttack a, Vector3 from) { if (b != null) Strike(b, a, from); }
		internal static bool Feet(out Vector3 feet, out bool ground, bool water = false)
		{
			feet = Vector3.zero; ground = false; Network_Player me = Me; if (!CanBeHit(me, water)) return false;
			feet = me.FeetPosition; try { ground = me.PersonController.controller.isGrounded; } catch { } return true;
		}

		#region Dust and the like

		public static readonly Color Sand = new Color(0.80f, 0.70f, 0.52f, 0.55f), Stone = new Color(0.62f, 0.58f, 0.52f, 0.6f), Pale = new Color(0.86f, 0.82f, 0.74f, 0.5f), Ice = new Color(0.85f, 0.95f, 1f, 0.6f), Moth = new Color(0.62f, 0.38f, 0.90f, 0.85f), Ink = new Color(0.05f, 0.03f, 0.08f, 0.95f);
		static ParticleSystem puffs, bits;

		static ParticleSystem Make(string name, float gravity, float grow)
		{
			var go = new GameObject("CI_Monster" + name); UnityEngine.Object.DontDestroyOnLoad(go); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
			var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = false; main.loop = false; main.maxParticles = 900; main.gravityModifier = gravity;
			var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
			var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) }); col.color = g;
			var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, grow));
			var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.dampen = 0.12f; lim.limit = 0.4f;
			var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = AtmosphereZone.ParticleMaterial(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = 3f; return ps;
		}
		internal static ParticleSystem Puffs { get { if (puffs == null) puffs = Make("Puffs", -0.02f, 1.6f); return puffs; } }
		internal static ParticleSystem Bits { get { if (bits == null) bits = Make("Bits", 0.9f, 0.4f); return bits; } }

		static bool Far(Vector3 at) { Camera c = Camera.main; return c == null || (c.transform.position - at).sqrMagnitude > 90f * 90f; }

		internal static void Emit(ParticleSystem ps, Vector3 at, Vector3 v, Color c, float size, float life)
		{
			var p = new ParticleSystem.EmitParams { position = at, velocity = v, startColor = c, startSize = size, startLifetime = life, rotation = UnityEngine.Random.value * 360f }; ps.Emit(p, 1);
		}

		/// <summary>Dust thrown up round a place, with some crumbs in it.</summary>
		public static void Dust(Vector3 at, float r, int n, Color c)
		{
			if (Far(at)) return;
			for (int i = 0; i < n; i++)
			{
				float a = UnityEngine.Random.value * Mathf.PI * 2f; Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); float k = Mathf.Sqrt(UnityEngine.Random.value);
				Emit(Puffs, at + o * r * k * 0.8f + Vector3.up * 0.15f, o * UnityEngine.Random.Range(0.8f, 2.2f) + Vector3.up * UnityEngine.Random.Range(0.4f, 1.6f), new Color(c.r, c.g, c.b, c.a * UnityEngine.Random.Range(0.5f, 1f)), UnityEngine.Random.Range(0.5f, 1.1f) * Mathf.Clamp(r, 0.5f, 2f), UnityEngine.Random.Range(0.6f, 1.4f));
				if (i % 2 == 0) Emit(Bits, at + o * r * k * 0.6f + Vector3.up * 0.1f, o * UnityEngine.Random.Range(1f, 3f) + Vector3.up * UnityEngine.Random.Range(2f, 4.5f), new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 1f), UnityEngine.Random.Range(0.05f, 0.13f), 0.8f);
			}
		}

		/// <summary>What flies off one without blood when it is hit: straw, stone, splinters, sparks, sap (null: Raft's blood).</summary>
		static readonly Dictionary<string, Color[]> chips = new Dictionary<string, Color[]>
		{
			{ "Q14", new[] { new Color(0.13f, 0.12f, 0.15f), new Color(1f, 0.62f, 0.20f) } },
			{ "StoneGiant", new[] { new Color(0.52f, 0.51f, 0.48f), new Color(0.36f, 0.35f, 0.34f) } },
			{ "StrawMan", new[] { new Color(0.93f, 0.77f, 0.33f), new Color(0.76f, 0.56f, 0.20f) } },
			{ "Snapvine", new[] { new Color(0.45f, 0.72f, 0.20f), new Color(0.24f, 0.46f, 0.13f) } }, { "DuskMoth", new[] { new Color(0.66f, 0.46f, 0.86f), new Color(0.86f, 0.74f, 0.92f) } },
			{ "StormJelly", new[] { new Color(0.62f, 0.90f, 1f), new Color(0.85f, 0.75f, 1f) } },
			{ "Ghost", new[] { new Color(0.70f, 0.95f, 0.92f, 0.35f), new Color(0.82f, 0.95f, 0.93f) } }, { "Banshee", new[] { new Color(0.72f, 0.86f, 0.98f, 0.35f), new Color(0.84f, 0.92f, 0.98f) } }
		};
		public static bool Bleeds(string kind) { return !chips.ContainsKey(kind); }

		public static void Chips(MonsterBody b, Vector3 at, Vector3 off)
		{
			Color[] c; if (!chips.TryGetValue(b.Kind.Name, out c)) return; if ((at - b.Middle).magnitude > 4f * b.Scale) at = b.Middle; if (Far(at)) return;
			if (off.sqrMagnitude < 0.01f) off = Vector3.up; bool wet = b.Kind.Water;
			for (int i = 0; i < 16; i++) Emit(Bits, at + UnityEngine.Random.insideUnitSphere * 0.08f, (off.normalized * UnityEngine.Random.Range(0.8f, 3f) + UnityEngine.Random.insideUnitSphere * 1.8f) * (wet ? 0.5f : 1f) + Vector3.up * (wet ? 0f : 1f), c[i % 2], UnityEngine.Random.Range(0.03f, 0.10f), UnityEngine.Random.Range(0.4f, 0.9f));
			for (int i = 0; i < 5; i++) Emit(Puffs, at, off.normalized * UnityEngine.Random.Range(0.3f, 1f) + UnityEngine.Random.insideUnitSphere * 0.5f, new Color(c[1].r, c[1].g, c[1].b, 0.55f), UnityEngine.Random.Range(0.2f, 0.45f), UnityEngine.Random.Range(0.3f, 0.7f));
		}

		public static void Bubbles(Vector3 at, float r, int n)
		{
			if (Far(at)) return;
			for (int i = 0; i < n; i++) Emit(Puffs, at + UnityEngine.Random.insideUnitSphere * r * 0.5f, UnityEngine.Random.insideUnitSphere * 1.6f + Vector3.up * 0.6f, new Color(0.85f, 0.96f, 1f, 0.7f), UnityEngine.Random.Range(0.05f, 0.22f), UnityEngine.Random.Range(0.5f, 1.3f));
		}

		/// <summary>Something thrown breaks: pieces and a little dust.</summary>
		public static void Break(Vector3 at, Color c, float r, int n)
		{
			if (Far(at)) return;
			for (int i = 0; i < n; i++) Emit(Bits, at + UnityEngine.Random.insideUnitSphere * 0.12f, UnityEngine.Random.insideUnitSphere * 2.2f + Vector3.up * UnityEngine.Random.Range(1f, 2.6f), new Color(c.r, c.g, c.b, 1f) * UnityEngine.Random.Range(0.7f, 1f), UnityEngine.Random.Range(0.04f, 0.12f) * r + 0.02f, UnityEngine.Random.Range(0.5f, 0.9f));
			for (int i = 0; i < n / 3; i++) Emit(Puffs, at, UnityEngine.Random.insideUnitSphere * 0.8f + Vector3.up * 0.3f, new Color(c.r, c.g, c.b, 0.28f), 0.45f * r, UnityEngine.Random.Range(0.4f, 0.8f));
		}

		/// <summary>A scream one can see: the air runs away from her mouth in all directions.</summary>
		static void Wail(Vector3 at, float s)
		{
			if (Far(at)) return;
			for (int k = 0; k < 3; k++) for (int i = 0; i < 26; i++) { float a = i * Mathf.PI * 2f / 26f + k * 0.12f; Vector3 d = new Vector3(Mathf.Cos(a), (k - 1) * 0.22f, Mathf.Sin(a)); Emit(Puffs, at + d * 0.3f * s, d * (9f + 2.5f * k) * s, new Color(0.78f, 0.94f, 0.96f, 0.22f), UnityEngine.Random.Range(0.35f, 0.7f) * s, UnityEngine.Random.Range(0.5f, 0.8f)); }
		}

		/// <summary>The jelly's shock: a ball of light that flies apart.</summary>
		public static void Spark(Vector3 at, float r, bool big)
		{
			if (Far(at)) return;
			for (int i = 0; i < (big ? 90 : 24); i++) { Vector3 d = UnityEngine.Random.onUnitSphere; Emit(Puffs, at + d * r * 0.2f, d * r * 3.4f, new Color(0.6f, 0.9f, 1f, 0.9f), UnityEngine.Random.Range(0.12f, 0.34f), UnityEngine.Random.Range(0.35f, 0.6f)); }
			if (!big) return;
			var go = new GameObject("CI_MonsterFlash"); go.transform.position = at; var l = go.AddComponent<Light>(); l.color = new Color(0.55f, 0.85f, 1f); l.range = r * 3f; l.intensity = 4f; l.shadows = LightShadows.None; go.AddComponent<MonsterFade>();
		}

		/// <summary>The ground shakes a little for a player standing near.</summary>
		internal static void Shake(Vector3 at, float by, float reach = 14f)
		{
			Camera c = Camera.main; if (c == null) return; float d = (c.transform.position - at).magnitude; if (d > reach) return;
			try { if (EZCameraShake.CameraShaker.Instance != null) EZCameraShake.CameraShaker.Instance.ShakeOnce(3.2f * by * (1f - d / reach), 7f, 0.04f, 0.5f); } catch { }
		}

		#endregion
	}

	/// <summary>A light that goes out within half a second.</summary>
	sealed class MonsterFade : MonoBehaviour
	{
		Light l; float t; void Start() { l = GetComponent<Light>(); } void Update() { t += Time.deltaTime; if (l != null) l.intensity = 4f * Mathf.Clamp01(1f - t / 0.45f); if (t > 0.5f) Destroy(gameObject); }
	}

	/// <summary>Something of an attack that lives on for a while; moves along when Raft moves its world.</summary>
	abstract class MonsterThing : MonoBehaviour
	{
		protected MonsterBody Of; protected MonsterAttack A; protected float T; protected float Size = 1f;
		protected static TOne Make<TOne>(string name, MonsterBody b, MonsterAttack a, Vector3 at) where TOne : MonsterThing { var go = new GameObject("CI_" + name); go.transform.position = at; TOne t = go.AddComponent<TOne>(); t.Of = b; t.A = a; t.Size = b != null ? b.Scale : 1f; return t; }
		/// <summary>Those there are now (looking for them through the whole world every frame is slow).</summary>
		internal static readonly List<MonsterThing> All = new List<MonsterThing>();
		void OnEnable() { WorldShiftManager.OnWorldShift += Shift; All.Add(this); }
		void OnDisable() { WorldShiftManager.OnWorldShift -= Shift; All.Remove(this); }
		protected virtual void Shift(Vector3 by) { transform.position -= by; }
		static int mask;
		/// <summary>The ground under (or a little over) a place.</summary>
		public static float Ground(Vector3 at, float up = 1.6f, float down = 4f)
		{
			float y; return Found(at, up, down, out y) ? y : at.y;
		}
		/// <summary>The same, and whether there is any.</summary>
		public static bool Found(Vector3 at, float up, float down, out float y)
		{
			if (mask == 0) mask = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			bool land; return Found(at, up, down, out y, out land);
		}
		/// <summary>The same, and whether it is the island's own ground (not something built on it).</summary>
		public static bool Found(Vector3 at, float up, float down, out float y, out bool land)
		{
			if (mask == 0) mask = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer);
			RaycastHit h; y = at.y; land = false; if (!Physics.Raycast(at + Vector3.up * up, Vector3.down, out h, up + down, mask, QueryTriggerInteraction.Ignore) || h.collider.GetComponentInParent<AI_NetworkBehaviour>() != null) return false;
			y = h.point.y; land = h.collider.gameObject.layer == IslandSpawner.TerrainLayer; return true;
		}
	}

	/// <summary>A mark on the ground where something will come down (a ring that closes in), or where the ice will run.</summary>
	sealed class MonsterMark : MonsterThing
	{
		Mesh mesh; float life; Vector3[] v; Color[] c; float[] edge; static Material material;
		internal static Material Look() { if (material == null) material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent")) { name = "CI_MonsterMark" }; return material; }

		public static void Spot(MonsterBody b, Vector3 at, float r, float life)
		{
			MonsterMark m = Make<MonsterMark>("MonsterMark", b, null, at); m.life = life; const int N = 40; float[] rings = { 0f, 0.72f, 0.86f, 1f }; m.Begin(N * rings.Length); var t = new List<int>();
			for (int k = 0; k < rings.Length; k++) for (int i = 0; i < N; i++)
			{
				float a = i * Mathf.PI * 2f / N, x = Mathf.Cos(a), z = Mathf.Sin(a); Vector3 p = new Vector3(x, 0f, z) * r * rings[k]; p.y = Ground(at + p) - at.y + 0.07f;
				int j = k * N + i; m.v[j] = p; m.edge[j] = k == 0 ? 0.10f : k == 1 ? 0.22f : k == 2 ? 0.95f : 0f; if (k == 0) continue; int i2 = (i + 1) % N, a0 = (k - 1) * N; t.AddRange(new[] { a0 + i, a0 + N + i, a0 + i2, a0 + i2, a0 + N + i, a0 + N + i2 });
			}
			m.End(t);
		}

		public static void Line(MonsterBody b, Vector3 from, Vector3 to, float half, float life, Color? tint = null)
		{
			Vector3 d = to - from; d.y = 0f; float len = d.magnitude; if (len < 0.5f) return; d /= len; Vector3 side = new Vector3(d.z, 0f, -d.x); const int N = 14; float[] across = { -1f, -0.8f, 0f, 0.8f, 1f };
			MonsterMark m = Make<MonsterMark>("MonsterMark", b, null, from); m.life = life; m.Begin((N + 1) * across.Length); var t = new List<int>(); float s = b.Scale;
			for (int i = 0; i <= N; i++) for (int k = 0; k < across.Length; k++)
			{
				float q = i / (float)N; Vector3 p = d * Mathf.Lerp(1.1f * s, len, q) + side * across[k] * half * (0.65f + 0.35f * q); p.y = Ground(from + p) - from.y + 0.07f; int j = i * across.Length + k; m.v[j] = p; m.edge[j] = (Mathf.Abs(across[k]) > 0.9f ? 0f : Mathf.Abs(across[k]) > 0.5f ? 0.8f : 0.25f) * Mathf.Min(1f, 6f * (1f - q) + 0.05f);
				if (i > 0 && k > 0) { int w = across.Length; t.AddRange(new[] { j - w - 1, j - 1, j - w, j - w, j - 1, j }); }
			}
			m.colour = tint ?? new Color(0.75f, 0.95f, 1f); m.End(t);
		}

		Color colour = new Color(1f, 0.32f, 0.14f);
		void Begin(int n) { v = new Vector3[n]; c = new Color[n]; edge = new float[n]; }
		void End(List<int> t)
		{
			mesh = new Mesh { name = "CI_MonsterMark" }; mesh.vertices = v; mesh.triangles = t.ToArray(); Paint(0f); mesh.RecalculateBounds(); gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = Look(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
		}
		void Paint(float t) { float on = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((life - t) / 0.15f) * (0.75f + 0.25f * Mathf.Sin(t * 16f)); for (int i = 0; i < c.Length; i++) c[i] = new Color(colour.r, colour.g, colour.b, edge[i] * on); mesh.colors = c; }
		void Update() { T += Time.deltaTime; if (T > life) { Destroy(gameObject); return; } Paint(T); }
		void OnDestroy() { if (mesh != null) Destroy(mesh); }
	}

	/// <summary>The giant's boulder: flies in an arc to the marked spot and breaks there.</summary>
	sealed class MonsterBoulder : MonsterThing
	{
		Vector3 from, to, spin; float flight;
		public static void Throw(MonsterBody b, MonsterAttack a, Vector3 hand, Vector3 to)
		{
			MonsterBoulder m = Make<MonsterBoulder>("MonsterBoulder", b, a, hand); m.from = hand; m.to = to; m.to.y = Ground(to) + 0.25f * b.Scale; m.flight = Mathf.Clamp((to - hand).magnitude / 13f, 0.85f, 1.25f); m.spin = UnityEngine.Random.onUnitSphere * 320f; m.transform.rotation = UnityEngine.Random.rotation; m.transform.localScale = Vector3.one * 0.95f * b.Scale; MonsterProps.Dress(m.gameObject, "PropBoulder");
		}
		protected override void Shift(Vector3 by) { base.Shift(by); from -= by; to -= by; }
		void Update()
		{
			T += Time.deltaTime; float q = T / flight, up = 0.12f * (to - from).magnitude + 1.2f;
			transform.position = Vector3.Lerp(from, to, q) + Vector3.up * 4f * up * q * (1f - q); transform.Rotate(spin * Time.deltaTime, Space.World);
			if (q < 1f) return;
			MonsterFx.Dust(to, A.Radius * Size, 34, MonsterFx.Stone); if (Of != null) MonsterSounds.Play(Of.Kind, "boulder", to, Size);
			Vector3 feet; bool ground; if (Of != null && MonsterFx.Feet(out feet, out ground)) { Vector3 d = feet - to; if (Mathf.Abs(d.y) < 2f) { d.y = 0f; if (d.magnitude < A.Radius * Size + 0.3f) MonsterFx.Struck(Of, A, to); } }
			Destroy(gameObject);
		}
	}

	/// <summary>The giant's pound: a wave runs out over the ground; whoever is in the air when it passes isn't hit.</summary>
	sealed class MonsterRing : MonsterThing
	{
		float r, puff; bool hit; /// <summary>Tests: how far out it is.</summary>
		internal float Front { get { return r; } }
		/// <summary>Metres a second it runs out (slower in a long fight: there are many of them).</summary>
		internal float Fast { get { return Of != null && Of.Kind.Stages > 1 ? Q14.WaveFast(Size) : (Pale ? 6f : 7.5f) * Mathf.Lerp(1f, Size, 0.5f); } }
		public static void Start(MonsterBody b, MonsterAttack a, Vector3 at, float from = 0f) { MonsterRing m = Make<MonsterRing>("MonsterRing", b, a, at); m.r = Mathf.Max(from, 0.5f * b.Scale); m.Begin(); }
		/// <summary>A wail's ring: cold light, no stones.</summary>
		bool Pale { get { return Of != null && Of.Kind.Ghostly; } }
		Mesh mesh; const int N = 64; Vector3[] v; Color[] c; float[] high; static Material material;
		/// <summary>A wail's ring from the outside in: how far behind its front, how high, how strong. Thin ripples in the air, one behind the other.</summary>
		static readonly Vector3[] Ripples = { new Vector3(-0.10f, 0.02f, 0f), new Vector3(0f, 0.26f, 1f), new Vector3(0.15f, 0.05f, 0.10f), new Vector3(0.42f, 0.15f, 0.5f), new Vector3(0.57f, 0.04f, 0.05f), new Vector3(0.88f, 0.09f, 0.24f), new Vector3(1.15f, 0.03f, 0f) };
		void Begin()
		{
			int rows = Pale ? Ripples.Length : 3; v = new Vector3[N * rows]; c = new Color[N * rows]; high = new float[N]; var t = new List<int>(); for (int k = 0; k < rows - 1; k++) for (int i = 0; i < N; i++) { int j = (i + 1) % N, a = k * N; t.AddRange(new[] { a + i, a + N + i, a + j, a + j, a + N + i, a + N + j }); }
			mesh = new Mesh { name = "CI_MonsterRing" }; mesh.vertices = v; mesh.triangles = t.ToArray(); gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var q = gameObject.AddComponent<MeshRenderer>(); if (material == null) material = new Material(Shader.Find("Sprites/Default")) { name = "CI_MonsterRing" }; q.sharedMaterial = material; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Draw();
		}
		void Draw()
		{
			float end = A.Ahead * Size, on = Mathf.Clamp01((end - r) / (0.35f * end)) * Mathf.Clamp01((r - 0.7f * Size) / (0.8f * Size)) * (Pale ? 0.62f : 0.85f), h = 0.42f * Mathf.Min(1.4f, Size);
			for (int i = 0; i < N; i++)
			{
				float a = i * Mathf.PI * 2f / N; Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); if ((Time.frameCount + i) % 3 == 0 || T == 0f) high[i] = Ground(transform.position + d * r, 1.6f, 2.5f) - transform.position.y;
				// (on a flat floor: it doesn't climb what stands on it)
				if (Of != null && Of.Kind.Stages > 1) high[i] = Mathf.Clamp(high[i], -0.4f, 0.4f);
				if (Pale)
				{
					for (int k = 0; k < Ripples.Length; k++) { Vector3 w = Ripples[k]; float back = r - w.x * Size; v[k * N + i] = d * Mathf.Max(0.05f, back) + Vector3.up * (high[i] + 0.03f + w.y * Mathf.Min(1.4f, Size)); c[k * N + i] = new Color(0.17f, 0.44f, 0.42f, on * w.z * Mathf.Clamp01(back / (0.6f * Size))); }
					continue;
				}
				v[i] = d * Mathf.Max(0.05f, r - 0.7f * Size) + Vector3.up * (high[i] + 0.05f); v[N + i] = d * r + Vector3.up * (high[i] + h); v[2 * N + i] = d * (r + 0.22f * Size) + Vector3.up * (high[i] + 0.03f);
				bool lit = Of != null && Of.Kind.Stages > 1; c[i] = new Color(0.80f, 0.72f, 0.58f, 0f); c[N + i] = lit ? new Color(1f, 0.60f, 0.18f, on) : new Color(0.86f, 0.78f, 0.62f, on); c[2 * N + i] = new Color(0.55f, 0.48f, 0.38f, on * 0.7f);
			}
			mesh.vertices = v; mesh.colors = c; mesh.RecalculateBounds();
		}
		void Update()
		{
			float dt = Time.deltaTime, was = r; T += dt; r += Fast * dt; Draw(); puff += dt;
			if (puff > 0.05f) { puff = 0f; for (int i = 0; i < 7; i++) { float a = UnityEngine.Random.value * Mathf.PI * 2f; Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); MonsterFx.Emit(MonsterFx.Puffs, transform.position + d * r + Vector3.up * 0.2f, d * 1.2f + Vector3.up * (Pale ? 0.3f : 0.8f), Pale ? new Color(0.75f, 0.95f, 0.96f, 0.22f) : MonsterFx.Stone, 0.6f, 0.6f); } }
			Vector3 feet; bool ground;
			if (!hit && Of != null && !(Of.Dead && Of.Kind.Stages > 1) && MonsterFx.Feet(out feet, out ground))
			{
				Vector3 d = feet - transform.position; float up = feet.y - Ground(feet, 0.6f, 2.5f), m = new Vector2(d.x, d.z).magnitude;
				if (Mathf.Abs(d.y) < 2.4f && m > was - A.Radius * Size && m < r + A.Radius * 0.5f && (ground || up < 0.22f) && (!Pale || MonsterGhost.Way(transform.position + Vector3.up * 1.2f, feet + Vector3.up * 1.0f))) { hit = true; MonsterFx.Struck(Of, A, transform.position); }
			}
			if (r > A.Ahead * Size) Destroy(gameObject);
		}
		void OnDestroy() { if (mesh != null) Destroy(mesh); }
	}

	/// <summary>The frosthorn's ice: spikes shoot up one after another along a line, stand a moment and sink again.</summary>
	sealed class MonsterSpikes : MonsterThing
	{
		Vector3 dir; float gone; int next; bool hit; readonly List<KeyValuePair<Transform, float>> up = new List<KeyValuePair<Transform, float>>();
		const float Gap = 1.0f, Fast = 13f;
		public static void Start(MonsterBody b, MonsterAttack a, Vector3 at, Vector3 dir) { MonsterSpikes m = Make<MonsterSpikes>("MonsterSpikes", b, a, at); m.dir = dir; }
		void Update()
		{
			float dt = Time.deltaTime, was = gone, end = A.Ahead * Size - 1.3f * Size; T += dt; gone = Mathf.Min(end, gone + Fast * dt);
			while (next * Gap * Size <= gone && next * Gap * Size <= end)
			{
				Vector3 at = transform.position + dir * next * Gap * Size + Vector3.Cross(Vector3.up, dir) * UnityEngine.Random.Range(-0.22f, 0.22f) * Size; at.y = Ground(at, 1.8f, 3f) - 0.05f; var go = new GameObject("Ice"); go.transform.SetParent(transform, true); go.transform.position = at; go.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, UnityEngine.Random.Range(-40f, 40f), 0f); MonsterProps.Dress(go, "PropIce"); go.transform.localScale = Vector3.one * 0.05f;
				up.Add(new KeyValuePair<Transform, float>(go.transform, T)); MonsterFx.Dust(at, 0.5f * Size, 5, MonsterFx.Ice); next++;
			}
			foreach (KeyValuePair<Transform, float> u in up)
			{
				if (u.Key == null) continue; float t = T - u.Value, s = Mathf.Clamp01(t / 0.10f) * (1f + 0.18f * Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI)), down = Mathf.Clamp01((t - 1.5f) / 0.7f); float big = Mathf.Lerp(0.75f, 1.05f, Mathf.Abs(Mathf.Sin(u.Value * 91f))) * Size;
				u.Key.localScale = new Vector3(big, big * Mathf.Max(0.02f, s * (1f - down)), big);
			}
			Vector3 feet; bool ground;
			if (!hit && Of != null && was < end && MonsterFx.Feet(out feet, out ground))
			{
				Vector3 d = feet - transform.position; float along = d.x * dir.x + d.z * dir.z; Vector3 off = d - dir * along; off.y = 0f;
				if (along > was - 0.6f && along < gone + 0.5f && off.magnitude < A.Radius * Size + 0.3f && Mathf.Abs(d.y) < 3f && feet.y - Ground(feet, 0.6f, 3f) < 1.3f * Size) { hit = true; MonsterFx.Struck(Of, A, feet - dir + Vector3.zero); }
			}
			if (gone >= end && T > end / Fast + 2.4f) Destroy(gameObject);
		}
	}

	/// <summary>The moth's dust: a cloud that stays some seconds and stings whoever stands in it.</summary>
	sealed class MonsterCloud : MonsterThing
	{
		public const float Lasts = 5f, Every = 0.8f; float puff, tick;
		public static void Start(MonsterBody b, MonsterAttack a, Vector3 at) { MonsterCloud m = Make<MonsterCloud>("MonsterCloud", b, a, at); m.tick = 0.5f; for (int i = 0; i < 44; i++) m.Puff(0.4f); }
		void Puff(float share) { Vector3 o = UnityEngine.Random.insideUnitSphere * A.Radius * Size * Mathf.Min(1f, share + 0.6f); o.y *= 0.55f; Color c = Of != null && Of.Kind.Water ? MonsterFx.Ink : MonsterFx.Moth; c.a *= UnityEngine.Random.Range(0.55f, 1f); MonsterFx.Emit(MonsterFx.Puffs, transform.position + o, UnityEngine.Random.insideUnitSphere * 0.3f, c, UnityEngine.Random.Range(0.9f, 1.8f) * Size, UnityEngine.Random.Range(1.2f, 2.2f)); if (UnityEngine.Random.value < 0.5f) MonsterFx.Emit(MonsterFx.Puffs, transform.position + o, UnityEngine.Random.insideUnitSphere * 0.4f, new Color(1f, 0.92f, 0.6f, 0.9f), 0.06f, 1.4f); }
		void Update()
		{
			T += Time.deltaTime; if (T > Lasts) { Destroy(gameObject); return; }
			puff += Time.deltaTime; while (puff > 0.03f && T < Lasts - 1.2f) { puff -= 0.03f; Puff(1f); }
			if (T < tick) return;
			tick = T + Every; Vector3 feet; bool ground; if (Of == null || !MonsterFx.Feet(out feet, out ground, Of.Kind.Water)) return;
			Vector3 d = feet + Vector3.up * 0.9f - transform.position; d.y *= 0.8f; if (d.magnitude < A.Radius * Size + 0.2f) MonsterFx.Struck(Of, A, transform.position);
		}
	}

	/// <summary>The sculpted things they throw and raise.</summary>
	static class MonsterProps
	{
		public static void Dress(GameObject go, string name)
		{
			MonsterLooks.Look l = MonsterLooks.Want(name); if (!l.Ready) return;
			go.AddComponent<MeshFilter>().sharedMesh = l.Mesh; go.AddComponent<MeshRenderer>().sharedMaterial = l.Material;
		}
	}

	/// <summary>The monsters' messages: the host tells every player which animal carries which monster, and what it does.</summary>
	public static class MonsterNet
	{
		// what a monster does: 0-9 an attack begins (and its target), 20-29 where that attack will come down, then these
		public const int AimAt = 20, Awake = 100, Asleep = 101, Froze = 102, Thawed = 103, Noticed = 104, StageIs = 110;

		sealed class Sent { public MonsterKind Kind; public bool Awake; public float Max, Value, When; }
		static readonly Dictionary<uint, Sent> known = new Dictionary<uint, Sent>();
		/// <summary>Tests: messages taken here.</summary>
		public static int Taken;

		static string N(float f) { return f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); }

		/// <summary>Host: which animals are monsters (one, or all of them for a player who joins).</summary>
		public static IslandNetMessage Message(MonsterBody only)
		{
			var parts = new List<string>();
			foreach (MonsterBody b in MonsterBody.All)
			{
				if (b == null || b.Ai == null || b.Kind == null || (only != null && b != only)) continue;
				Stat_Health h = b.Ai.networkEntity != null ? b.Ai.networkEntity.stat_health : null;
				parts.Add(b.Ai.ObjectIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + b.Kind.Name + ":" + (b.Awake ? 1 : 0) + ":" + N(h != null ? h.Max : 0f) + ":" + N(h != null ? h.Value : 0f));
			}
			return parts.Count == 0 ? null : new IslandNetMessage { Kind = IslandNetMessage.Monsters, Data = string.Join(";", parts.ToArray()) };
		}

		public static void Tell(MonsterBody b) { if (!Raft_Network.IsHost) return; IslandNetMessage m = Message(b); if (m != null) IslandNetwork.SendToEveryone(m); }

		/// <summary>A player: the host's list.</summary>
		public static void OnMonsters(string data)
		{
			if (Raft_Network.IsHost) return;
			foreach (string part in (data ?? "").Split(';'))
			{
				string[] f = part.Split(':'); uint idx; float max, value; var inv = System.Globalization.CultureInfo.InvariantCulture;
				if (f.Length < 5 || !uint.TryParse(f[0], out idx) || !float.TryParse(f[3], System.Globalization.NumberStyles.Float, inv, out max) || !float.TryParse(f[4], System.Globalization.NumberStyles.Float, inv, out value)) continue;
				MonsterKind k = MonsterKinds.Of(f[1]); if (k == null) { Debug.LogWarning("[CUSTOM ISLANDS] The host has a monster this version doesn't know: " + f[1]); continue; }
				if (known.Count > 512) foreach (uint old in known.Where(x => Time.realtimeSinceStartup - x.Value.When > 900f).Select(x => x.Key).ToList()) known.Remove(old);
				known[idx] = new Sent { Kind = k, Awake = f[2] == "1", Max = max, Value = value, When = Time.realtimeSinceStartup }; Taken++; Attach(idx);
			}
		}

		/// <summary>A player: puts the monster on its animal, when both the animal and the host's word are here (either comes first).</summary>
		public static bool Attach(uint idx)
		{
			Sent s; if (Raft_Network.IsHost || !known.TryGetValue(idx, out s)) return false;
			AI_NetworkBehaviour ai = null; try { ai = NetworkIDManager.GetNetworkIDFromObjectIndex<AI_NetworkBehaviour>(idx); } catch { }
			if (ai == null) return false;
			MonsterBody b = MonsterBody.Put(ai, s.Kind, s.Awake); if (b == null) return false;
			b.HostHealth(s.Max, s.Value); known.Remove(idx); return true;
		}

		static float nextTry;
		/// <summary>Once a second: monsters whose animal came after the host's word.</summary>
		public static void Tick()
		{
			if (known.Count == 0 || Time.time < nextTry || Raft_Network.IsHost) return;
			nextTry = Time.time + 0.5f; foreach (uint idx in known.Keys.ToList()) Attach(idx);
		}

		public static void Forget() { known.Clear(); }

		/// <summary>Host: an attack begins, on this machine and the others'.</summary>
		public static void SendAct(MonsterBody b, int act, Vector3 target) { Send(b, act, target); }
		public static void SendAim(MonsterBody b, Vector3 at) { Send(b, AimAt + Mathf.Max(0, b.Act), at); }
		public static void SendState(MonsterBody b, int state) { Send(b, state, b.transform.position); }

		static void Send(MonsterBody b, int code, Vector3 at)
		{
			if (!Raft_Network.IsHost || b == null || b.Ai == null) return;
			Do(b, code, at); IslandNetwork.SendToEveryone(new IslandNetMessage { Kind = IslandNetMessage.MonsterAct, Index = unchecked((int)b.Ai.ObjectIndex), Count = code, Offsets = new[] { at.x, at.y, at.z } });
		}

		public static void OnAct(IslandNetMessage m)
		{
			if (Raft_Network.IsHost || m.Offsets == null || m.Offsets.Length < 3) return;
			uint idx = unchecked((uint)m.Index); Sent s; if (known.TryGetValue(idx, out s)) { if (m.Count == Asleep) s.Awake = false; else if (m.Count < AimAt || m.Count == Awake) s.Awake = true; }
			MonsterBody b = MonsterBody.All.FirstOrDefault(x => x != null && x.Ai != null && x.Ai.ObjectIndex == idx); if (b == null) return;
			Taken++; Do(b, m.Count, new Vector3(m.Offsets[0], m.Offsets[1], m.Offsets[2]));
		}

		static void Do(MonsterBody b, int code, Vector3 at)
		{
			if (code < AimAt) { b.Play(code, at); return; }
			if (code < Awake) { if (b.Act == code - AimAt) { b.ActTarget = at; MonsterFx.Aim(b, at); } return; }
			switch (code)
			{
				case Awake: b.SetAwake(true); break;
				case Asleep: b.SetAwake(false); break;
				case Froze: b.Frozen = true; break;
				case Thawed: b.Frozen = false; break;
				case StageIs + 1: case StageIs + 2: case StageIs + 3: Q14.Told(b, code - StageIs); break;
				case Noticed: MonsterSounds.Play(b.Kind, "notice", b.transform.position, b.Scale); break;
			}
		}
	}
}
