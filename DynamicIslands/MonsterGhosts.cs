using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The ghosts' own way about (MonsterKind.Ghostly), on the host like the rest of the brain: they need no ground made for walking, only a
	/// floor under their spot, and go straight through walls, doors and furniture. So that this stays fair in small rooms:
	///   - they never leave their zone (creature.zone's radius, else 12 m round their spot) nor their storey;
	///   - they strike only where player and ghost see each other, and never from inside a wall;
	///   - they come round to where the player looks before they strike.
	/// </summary>
	public sealed partial class MonsterBrain
	{
		public const float GhostRange = 12f;
		/// <summary>A ghost climbs and sinks at most this far from its spot's floor: stairs' lower half, a dais, not the next storey.</summary>
		const float Storey = 0.9f;
		Transform around; float within, wallsAt = 2.4f, climbs = Storey; internal float Climbs { get { return climbs; } } float waited, turnOf; bool zoned, foundWall; int aims; static readonly RaycastHit[] through = new RaycastHit[16];

		/// <summary>Where its zone is and how far it goes (tests too).</summary>
		/// <summary>Tests: another place is its own for a while, then its real one again (null; the world may have moved in between).</summary>
		Transform lentFrom, lentAround; Vector3 lentHome;
		internal void MoveTo(Vector3? at, Transform fixedTo)
		{
			if (at != null) { if (lentFrom == null) { lentFrom = fixedTo; lentHome = fixedTo.InverseTransformPoint(Home); lentAround = around; } Home = at.Value; around = null; }
			else if (lentFrom != null) { Home = lentFrom.TransformPoint(lentHome); around = lentAround; lentFrom = null; }
			body.transform.position = Home;
		}
		public Vector3 Middle { get { return around != null ? around.position : Home; } }
		public float Within { get { return within; } }

		static int Solid { get { if (solid == 0) solid = (int)LayerMasks.MASK_GroundMask_NonRaft | (int)LayerMasks.MASK_Obstruction | (1 << IslandSpawner.TerrainLayer); return solid; } }

		void BeginGhost(CreatureSpawnPoint p)
		{
			if (Agent != null) Agent.enabled = false;
			within = GhostRange; turnOf = UnityEngine.Random.value * 10f; around = p != null ? p.transform : null;
			IslandWorldState.Entry e = p != null ? IslandWorldState.Islands.FirstOrDefault(x => x.Root != null && p.transform.IsChildOf(x.Root.transform)) : null; string id = p != null ? ObjectProps.Get(p.Props, ObjectProps.CreatureZone) : "";
			TriggerZone z = id.Length > 0 && e != null ? CreatureSpawner.ZoneOf(e.Root.GetComponentsInChildren<TriggerZone>(true), p, id) : null;
			// (its own spot always belongs to it, also where the zone is a doorway some way off)
			if (z != null) { zoned = true; around = z.transform; within = Mathf.Max(z.Radius, Flat(Home - z.transform.position).magnitude + 0.5f); }
			// (its storey is the floor under the spot itself: the carrier may have been drawn to walkable ground a storey lower, or to the island's)
			Vector3 at = At; if (p != null) { float off = at.y - p.transform.position.y; at.y = p.transform.position.y; if (Mathf.Abs(off) > 1.2f && p.Spawned.Count(x => x != null) < 2 && !p.Summoned.Contains(body.Ai)) at = p.transform.position; }
			float y; if (Floor(at, out y)) at.y = y; body.transform.position = at; Home = at; from = stuckAt = at;
			// (its walls are felt for over the furniture and over the doors, under the ceiling)
			RaycastHit up; float roof = Physics.Raycast(Home + Vector3.up * 0.8f, Vector3.up, out up, 6f, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore) ? up.distance + 0.8f : 6f; wallsAt = Mathf.Clamp(roof - 0.35f, 1.2f, 3.1f);
			// (over a bed or a step only as far as its head stays under the ceiling; through the rest of it)
			climbs = Mathf.Clamp(roof - kind.Height * 1.25f * body.Scale, 0.05f, Storey);
		}

		static bool Other(Collider c) { return c == null || c.attachedRigidbody != null || c.GetComponentInParent<Network_Player>() != null || c.GetComponentInParent<AI_NetworkBehaviour>() != null; }

		/// <summary>The floor at a place: the highest one up to a step over it and less than a storey under it.</summary>
		bool Floor(Vector3 at, out float y)
		{
			y = float.MinValue; int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.6f, Vector3.down, through, 3.1f, Solid, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) if (through[i].point.y > y && !Other(through[i].collider)) y = through[i].point.y;
			return y > float.MinValue;
		}

		/// <summary>How far one can look from there before something stands in the way.</summary>
		static float Free(Vector3 from, Vector3 dir, float far)
		{
			float best = far; int n = Physics.RaycastNonAlloc(from, dir, through, far, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < n; i++) if (through[i].distance < best && !Other(through[i].collider)) best = through[i].distance;
			return best;
		}

		public bool Inside(Vector3 at, float more = 0f) { return Flat(at - Middle).magnitude < within + more; }

		/// <summary>Moves it by this much: never out of its zone; one that keeps to its room slides along the walls; up and down with the floor.</summary>
		void Pass(Vector3 step, float dt)
		{
			step.y = 0f; Vector3 at = At, next = at + step, off = Flat(next - Middle); float m = step.magnitude; foundWall = false;
			if (kind.KeepsRoom && m > 0.0001f)
			{
				Vector3 eye = at; eye.y = Home.y + wallsAt; float r = kind.Radius * Reach + 0.25f, far = Free(eye, step / m, r + m);
				if (far < r + m - 0.001f) // (Raft's Mono reckons floats as doubles: with nothing in the way 'far' is r + m rounded, and without the millimetre every other frame had a wall - the banshee never strolled, 2027-01-02)
				{
					foundWall = true; RaycastHit h; Vector3 n = Physics.Raycast(eye, step / m, out h, r + m + 0.1f, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore) ? Flat(h.normal).normalized : -step / m;
					// (first as far as it is free: the whole step left out, a dash on a stuttering machine ended metres before the player, 12-27)
					Vector3 there = step / m * Mathf.Clamp(far - r, 0f, m); step = Vector3.ProjectOnPlane(step - there, n); float q = step.magnitude; if (q > 0.0001f && Free(eye + there, step / q, r + q) < r + q - 0.001f) step = Vector3.zero;
					step += there; next = at + step;
				}
				off = Flat(next - Middle);
			}
			if (off.magnitude > within) { off = off.normalized * within; next.x = Middle.x + off.x; next.z = Middle.z + off.z; }
			float y; if (Floor(next, out y)) next.y = Mathf.MoveTowards(at.y, y < Home.y - Storey ? Home.y : Mathf.Min(y, Home.y + climbs), 1.8f * dt); else next.y = Mathf.MoveTowards(at.y, Home.y, 1.8f * dt); // (over a stairwell, or outside over nothing, it keeps the height of its own floor)
			body.transform.position = next;
		}

		bool Drift(Vector3 to, float speed, float dt, bool face)
		{
			Vector3 want = Flat(to - At); float m = want.magnitude; want = m < 0.03f ? Vector3.zero : want / m * speed * Mathf.Clamp01(m / 0.9f);
			velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-dt * 3.2f)); Pass(velocity * dt, dt); if (face && velocity.sqrMagnitude > 0.02f) Face(velocity, dt);
			return !foundWall;
		}

		/// <summary>A player it could see from here: the zone it was called to is its whole world, there it feels them through the walls.</summary>
		bool Feels(Network_Player p) { return Inside(p.FeetPosition) && (zoned && !kind.KeepsRoom && Flat(p.FeetPosition - Middle).magnitude < within || Sees(p, kind.Sight * MonsterGear.Unseen(p) * Mathf.Max(1f, Mathf.Sqrt(Reach)))); }

		/// <summary>Round the player, half there; nearer and in front of their eyes when it is about to strike.</summary>
		void Haunt(float dt)
		{
			Vector3 feet = Target.FeetPosition, d = feet - At; float dist = Dist(Target); stuckSince = Time.time; stuckAt = At;
			if (Time.time < wakeUntil) { Face(d, dt, 0.5f); return; }
			if (Time.time >= nextAttack && Choose(dist, d)) return;
			bool soon = Time.time > nextAttack - 1.3f; Vector3 look = Flat(Target.transform.forward); float ahead = look.sqrMagnitude > 0.01f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : 0f, now = Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
			// (goes round the player, not through them: at most so far round at a time)
			float to = Mathf.MoveTowardsAngle(now, ahead + side * (soon ? 20f : 65f) + 26f * Mathf.Sin(Time.time * 0.45f + turnOf), soon ? 80f : 50f), want = (kind.KeepsRoom ? soon ? 4.2f : 5.2f : soon ? 2.2f : 3.4f) * Mathf.Sqrt(Reach);
			Vector3 dir = Quaternion.Euler(0f, to, 0f) * Vector3.forward; float r = Mathf.Clamp(Free(feet + Vector3.up * 1.3f, dir, want + 0.6f) - 0.6f, 1.2f, want);
			Drift(feet + dir * r, (dist > 6f ? kind.Run * 1.5f : soon ? kind.Run : Mathf.Lerp(kind.Walk, kind.Run, 0.6f)) * Speed, dt, false); Face(d, dt);
		}

		/// <summary>Whether it may strike from here: both see each other, it isn't in a wall, and the player looks its way (or has kept it waiting).</summary>
		bool Fair()
		{
			Vector3 mid = body.Middle, chest = Target.FeetPosition + Vector3.up * 1.2f, d = chest - mid; float m = d.magnitude; if (m < 0.05f) return true;
			if (Physics.CheckSphere(mid, 0.22f, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore) || Free(mid, d / m, m) < m - 0.001f || Free(chest, -d / m, m) < m - 0.001f) { waited = 0f; return false; }
			if (waited <= 0f) waited = Time.time;
			return Vector3.Angle(Flat(Target.transform.forward), Flat(-d)) < 70f || Time.time - waited > 4f;
		}

		/// <summary>The next thing it throws: where (everyone sees it marked), on the player or, of a storm, now and then beside them.</summary>
		void AimNext(MonsterAct how, float t)
		{
			while (aims < how.Hits.Length && t >= how.Hits[aims] - act.Locks)
			{
				Network_Player p = Target; if (act.Boss) { List<Network_Player> all = Players.All.Where(x => Valid(x) && Inside(x.FeetPosition, 1f)).ToList(); if (all.Count > 0) p = all[aims % all.Count]; }
				Vector3 to = p != null ? p.FeetPosition : At + dash * 3f;
				if (kind.Deep != null) to += Lead(aims);
				if (act.Boss && aims % 2 == 1) { float a = UnityEngine.Random.value * 360f, r = UnityEngine.Random.Range(1.3f, 2.6f); Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward; to += dir * Mathf.Max(0f, Free(to + Vector3.up * 1.1f, dir, r + 0.4f) - 0.4f); }
				aims++; MonsterNet.SendAim(body, to);
			}
		}

		/// <summary>Beaten while it is half in a wall or over a stairwell: what it leaves falls on the side of the player nearest to it.</summary>
		internal void LayDown()
		{
			Network_Player p = Players.All.Where(x => x != null && Dist(x) < 25f).OrderBy(x => Dist(x)).FirstOrDefault(); Vector3 at = At; float y;
			if (p != null)
			{
				Vector3 chest = p.FeetPosition + Vector3.up * 1.2f, d = at + Vector3.up * 1.2f - chest; float m = d.magnitude;
				if (m > 0.3f) { float free = Free(chest, d / m, m + 0.4f); if (free < m + 0.399f) at = chest + d / m * Mathf.Max(0.2f, free - 0.5f) - Vector3.up * 1.2f; }
				if (!Floor(at, out y)) at = p.FeetPosition;
			}
			if (Floor(at, out y)) at.y = y;
			body.transform.position = at;
		}
	}

	/// <summary>
	/// What makes a ghost a ghost on each player's screen: how solid it is now, its cold light, the mist it trails; its body that can be hit
	/// only while this player sees it; the shroud that is left of it. Belongs to one MonsterBody (Kind.Ghostly).
	/// </summary>
	public sealed class MonsterGhost
	{
		readonly MonsterBody body; readonly Light light; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); Color dye = Color.white; float solid, mist, look, madeFor = -1f, shownAt = -9f, bright; bool told; GameObject shroud; float fell = -1f;
		public static readonly Color Cold = new Color(0.62f, 0.95f, 0.90f), Mist = new Color(0.72f, 0.95f, 0.93f, 0.10f);
		/// <summary>How much of it is there, 0-1; whether this machine's player sees it (tests too).</summary>
		public float Solid { get { return solid; } }
		public bool Seen { get; private set; }
		/// <summary>Where the things it throws come down, in their order (the host's word: MonsterNet).</summary>
		public readonly List<Vector3> Aims = new List<Vector3>();
		public static readonly string[] Things = { "PropPlate", "PropBook", "PropChair" };

		public MonsterGhost(MonsterBody b)
		{
			body = b; solid = Faint; Seen = true; b.Skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; b.Skin.receiveShadows = false; b.Skin.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.CustomProvided;
			var go = new GameObject("CI_GhostLight"); go.transform.SetParent(b.Holder, false); go.transform.localPosition = new Vector3(0f, b.Kind.Middle * b.Scale, 0.55f * b.Scale);
			light = go.AddComponent<Light>(); light.type = LightType.Point; light.color = Cold; light.range = 5.5f * b.Scale * (b.Kind.Great ? 1.5f : 1f); light.shadows = LightShadows.None; light.intensity = 0f;
			MonsterLooks.Want("PropShroud", true); if (b.Kind.Attacks.Any(a => a.Reach == MonsterReach.Throw)) foreach (string s in Things) MonsterLooks.Want(s, true);
		}

		/// <summary>Hardly there while it only drifts.</summary>
		float Faint { get { return body.Kind.Great ? 0.50f : 0.15f; } }

		public void Dye(IDictionary<string, string> props) { dye = props != null && ObjectProps.HasTint(props) ? Color.Lerp(Color.white, ObjectProps.Tint(props), ObjectProps.TintStrength(props)) : Color.white; }
		public void Shift(Vector3 by) { for (int i = 0; i < Aims.Count; i++) Aims[i] -= by; }

		public void Step(float dt)
		{
			MonsterMoves m = body.Moves; float want = Faint, dead = m.DeadTime, quick = 2.2f;
			if (dead >= 0f) { want = 0.95f * (1f - MonsterMoves.Ease(0.5f, 2.3f, dead)); quick = 20f; Leave(dead, dt); }
			else if (body.Act >= 0) { float t = body.ActTime, end = m.Acts[body.Act].Length; want = t < end - 0.55f ? 0.96f : Faint; quick = t < 1f ? 2.6f : 1.8f; }
			else if (m.HurtTime < 0.6f) { want = 0.8f; quick = 9f; }
			solid = Mathf.MoveTowards(solid, want, quick * dt); Skin(m.Glow, dead);
			Camera cam = Camera.main; float far = cam != null ? (cam.transform.position - body.Middle).magnitude : 99f;
			float shine = far > 40f ? 0f : dead >= 0f ? 1.6f * solid : (body.Kind.Great ? 0.55f : 0.22f) + 0.75f * Mathf.Clamp01((solid - 0.2f) / 0.7f); bright = Mathf.MoveTowards(bright, shine, 2.5f * dt); light.intensity = bright; light.enabled = bright > 0.02f;
			// (it can be hit where it can be seen, and nowhere else: not through the wall it is behind)
			if (Time.time > look && dead < 0f) { look = Time.time + 0.09f; bool see = cam == null || Sees(cam.transform.position); if (see != Seen) { Seen = see; body.HitBoxesOn(see); } }
			if (dead < 0f && far < 28f && Seen) { mist += dt * (body.Kind.Great ? 9f : 5f) * (1f + solid); while (mist > 1f) { mist -= 1f; Trail(); } }
			Lift();
		}

		/// <summary>The light of the air on it, as strong as on everything there but always cold and pale: Raft's own is deep blue at night.</summary>
		readonly UnityEngine.Rendering.SphericalHarmonicsL2[] air = new UnityEngine.Rendering.SphericalHarmonicsL2[1]; float airAt; static readonly Vector3 Pale = new Vector3(0.96f, 1.24f, 1.18f);
		/// <summary>How much of it is lit by what is round it, and how much shines by itself.</summary>
		internal static float Body = 0.6f, Shine = 1.8f; internal static bool NoAir;
		void Air()
		{
			if (Time.unscaledTime < airAt) return; airAt = Time.unscaledTime + 0.4f; UnityEngine.Rendering.SphericalHarmonicsL2 sh; LightProbes.GetInterpolatedProbe(body.Middle, body.Skin, out sh);
			for (int k = 0; k < 9; k++) { float l = 0.30f * sh[0, k] + 0.42f * sh[1, k] + 0.28f * sh[2, k]; for (int c = 0; c < 3; c++) sh[c, k] = NoAir ? 0f : l * Pale[c]; } air[0] = sh;
		}

		void Skin(float glow, float dead)
		{
			SkinnedMeshRenderer s = body.Skin; bool there = solid > 0.015f; if (s.enabled != there) s.enabled = there; if (!there) return;
			// (what shines on it fades with the rest of it: its eyes are kept as bright)
			float a = Mathf.Clamp01(solid); Color c = dye; c.a = a; if (GhostSkin.Adds) { c *= a; c.a = 1f; }
			Air(); if (s.sharedMaterials.Length > 2) { s.GetPropertyBlock(block, 1); block.CopySHCoefficientArraysFrom(air); block.SetColor("_Color", new Color(c.r * Body, c.g * Body, c.b * Body, c.a)); s.SetPropertyBlock(block, 1); s.GetPropertyBlock(block, 2); block.SetColor("_EmissionColor", dye * (Shine * Mathf.Max(0f, glow) * Mathf.Min(1f, a / 0.35f))); s.SetPropertyBlock(block, 2); return; }
			int i = s.sharedMaterials.Length - 1; s.GetPropertyBlock(block, i); block.CopySHCoefficientArraysFrom(air); block.SetColor("_Color", c); block.SetColor("_EmissionColor", dye * (1.6f * Mathf.Max(0f, glow) * (GhostSkin.Adds ? 1f : 1f / Mathf.Max(0.3f, a)))); s.SetPropertyBlock(block, i);
		}

		bool Sees(Vector3 eye)
		{
			float s = body.Scale; Vector3 at = body.transform.position;
			return Way(eye, body.Middle) || Way(eye, at + Vector3.up * body.Kind.Height * 0.86f * s) || Way(eye, at + Vector3.up * 0.6f * s);
		}
		internal static bool Way(Vector3 a, Vector3 b)
		{
			Vector3 d = b - a; float m = d.magnitude; if (m < 0.05f) return true; RaycastHit h; int mask = LayerMasks.MASK_Obstruction;
			// (a wall is there from one side only for a ray: looked at from both)
			return !(Physics.Raycast(a, d / m, out h, m, mask, QueryTriggerInteraction.Ignore) && h.collider.attachedRigidbody == null) && !(Physics.Raycast(b, -d / m, out h, m, mask, QueryTriggerInteraction.Ignore) && h.collider.attachedRigidbody == null);
		}

		void Trail()
		{
			Vector3 o = UnityEngine.Random.insideUnitSphere * 0.4f * body.Scale; o.y = Mathf.Abs(o.y) * 0.8f + 0.1f; Color c = Mist; c.a *= UnityEngine.Random.Range(0.5f, 1.1f) * (0.6f + 0.6f * solid);
			MonsterFx.Emit(MonsterFx.Puffs, body.transform.position + o, UnityEngine.Random.insideUnitSphere * 0.15f + Vector3.up * 0.12f, c, UnityEngine.Random.Range(0.35f, 0.8f) * body.Scale, UnityEngine.Random.Range(1.2f, 2.2f));
		}

		/// <summary>What it is going to throw rises round it as the attack begins (each machine the same: all follow the act).</summary>
		void Lift()
		{
			if (body.Act < 0 || body.Act >= body.Kind.Attacks.Length || madeFor == body.ActStart) return;
			MonsterAttack a = body.Kind.Attacks[body.Act]; madeFor = body.ActStart; if (a.Reach != MonsterReach.Throw) return;
			float[] hits = body.Moves.Acts[body.Act].Hits; for (int i = 0; i < hits.Length; i++) MonsterFlung.Start(body, a, i, hits.Length, hits[i]);
		}

		/// <summary>Beaten: it rises and thins away, and its shroud falls to the floor. That is what gives its loot.</summary>
		void Leave(float dead, float dt)
		{
			if (shroud == null)
			{
				if (dead < 0.7f) return;
				shroud = new GameObject("CI_GhostShroud"); shroud.transform.SetParent(body.Holder, false); MonsterProps.Dress(shroud, "PropShroud"); shroud.transform.localScale = Vector3.one * body.Scale * (body.Kind.Great ? 1.35f : 1f); fell = dead > 30f ? 2f : 0f;
			}
			if (shroud.GetComponent<MeshFilter>() == null) MonsterProps.Dress(shroud, "PropShroud");
			fell += dt; float q = Mathf.Clamp01(fell / 1.1f), y = (1f - q * q) * 1.15f * body.Scale; if (q >= 1f && !told) { told = true; if (dead < 30f) MonsterSounds.Play(body.Kind, "shroud", body.transform.position, body.Scale); }
			// (a cloth in the air is long and narrow, and wide once it lies)
			float wide = Mathf.Lerp(0.55f, 1f, q * q), s = body.Scale * (body.Kind.Great ? 1.35f : 1f); shroud.transform.localPosition = new Vector3(0.12f * Mathf.Sin(fell * 5f) * (1f - q), y, 0f); shroud.transform.localRotation = Quaternion.Euler(12f * Mathf.Sin(fell * 6f) * (1f - q), 35f * fell * (1f - q), 0f); shroud.transform.localScale = new Vector3(wide, Mathf.Lerp(3.2f, 1f, q * q), wide) * s;
		}
	}

	/// <summary>A plate, a book or a chair a banshee throws: rises beside her, hangs there, flies at its marked spot and breaks.</summary>
	sealed class MonsterFlung : MonsterThing
	{
		int n; float when, hung, flight, turn, high, wide, began; bool flies, falls, stopped; Vector3 from, to, spin; string what;
		static readonly float[] sizes = { 0.36f, 0.36f, 0.95f };
		static readonly Color[] colours = { new Color(0.86f, 0.87f, 0.84f, 0.5f), new Color(0.80f, 0.72f, 0.55f, 0.5f), new Color(0.42f, 0.29f, 0.18f, 0.5f) };

		public static void Start(MonsterBody b, MonsterAttack a, int n, int of, float when)
		{
			MonsterFlung f = Make<MonsterFlung>("MonsterFlung", b, a, b.transform.position); int k = (n + (int)b.Ai.ObjectIndex) % 3; f.n = n; f.when = when; f.began = b.ActStart; f.what = MonsterGhost.Things[k]; f.hung = 0.05f + 0.10f * n; f.turn = n * 360f / of + 40f; f.high = 1.5f + 0.35f * (n % 3); f.wide = 1.15f + 0.2f * (n % 2);
			f.spin = UnityEngine.Random.onUnitSphere * (k == 2 ? 260f : 420f); f.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f); f.transform.localScale = Vector3.one * 0.01f; MonsterProps.Dress(f.gameObject, f.what); f.Hang(0f);
		}
		protected override void Shift(Vector3 by) { base.Shift(by); from -= by; to -= by; }

		void Hang(float q)
		{
			Vector3 mid = Of.transform.position, dir = Quaternion.Euler(0f, turn + T * 28f, 0f) * Vector3.forward, at = mid + dir * wide * Size, up = Vector3.up * (Mathf.Lerp(0.15f, high, q * q * (3f - 2f * q)) * Size + 0.05f * Mathf.Sin(T * 3f + n));
			RaycastHit h; if (Physics.Raycast(mid + Vector3.up * 1.2f, dir, out h, wide * Size + 0.3f, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore)) at = mid + dir * Mathf.Max(0.1f, h.distance - 0.3f);
			transform.position = at + up;
		}

		void Update()
		{
			float dt = Time.deltaTime; T += dt; Transform t = transform; if (!cold) Chill(); Vector3 size = Vector3.one * sizes[Array.IndexOf(MonsterGhost.Things, what)] * Mathf.Min(1.4f, Size);
			if (GetComponent<MeshFilter>() == null) MonsterProps.Dress(gameObject, what);
			if (Of == null) { Destroy(gameObject); return; }
			if (falls) { from += Vector3.down * 9f * dt; t.position += from * dt; t.Rotate(spin * dt, Space.World); if (T > hung) { MonsterFx.Break(t.position, colours[Array.IndexOf(MonsterGhost.Things, what)], 0.5f, 6); Destroy(gameObject); } return; }
			if (!flies)
			{
				float q = Mathf.Clamp01((T - hung) / 0.55f); t.localScale = size * Mathf.Clamp01((T - hung) / 0.2f); Hang(q); t.Rotate(spin * 0.18f * dt, Space.World);
				if (Of.Dead || Of.Act < 0 || Of.ActStart != began) { falls = true; from = Vector3.zero; hung = T + 0.6f; return; }
				if (Of.ActTime < when) return;
				List<Vector3> aims = Of.Ghost != null ? Of.Ghost.Aims : null; if (aims == null || aims.Count <= n) { if (Of.ActTime > when + 0.35f) { falls = true; from = Vector3.zero; hung = T + 0.6f; } return; }
				flies = true; T = 0f; from = t.position; to = aims[n]; to.y = Ground(to + Vector3.up * 0.4f, 0.6f, 3f) + 0.15f;
				// (a wall in its way: it breaks there)
				Vector3 way = to + Vector3.up * 0.5f - from; RaycastHit h; stopped = Physics.Raycast(from, way.normalized, out h, way.magnitude, LayerMasks.MASK_Obstruction, QueryTriggerInteraction.Ignore) && h.collider.attachedRigidbody == null && (h.point - to).magnitude > 1.2f; if (stopped) to = h.point - way.normalized * 0.12f;
				flight = Flight(from, to); return;
			}
			float p = T / flight; t.position = Vector3.Lerp(from, to, p) + Vector3.up * 1.4f * p * (1f - p); t.Rotate(spin * 1.6f * dt, Space.World);
			if (p < 1f) return;
			int k = Array.IndexOf(MonsterGhost.Things, what); MonsterFx.Break(to, colours[k], k == 2 ? 1f : 0.7f, k == 2 ? 20 : 14); MonsterSounds.Play(Of.Kind, what.Substring(4).ToLowerInvariant(), to, Size); Vector3 feet; bool ground;
			if (!stopped && MonsterFx.Feet(out feet, out ground)) { Vector3 d = feet - to; if (Mathf.Abs(d.y) < 1.7f) { d.y = 0f; if (d.magnitude < A.Radius * Size + 0.25f && MonsterGhost.Way(to + Vector3.up * 0.8f, feet + Vector3.up * 1.0f)) MonsterFx.Struck(Of, A, to - (to - from).normalized); } }
			Destroy(gameObject);
		}
		/// <summary>Her cold light clings to what she throws: seen from the front, with her light behind it, it would be black.</summary>
		bool cold; static readonly Dictionary<string, Material> chilled = new Dictionary<string, Material>();
		void Chill()
		{
			MeshRenderer r = GetComponent<MeshRenderer>(); if (r == null || r.sharedMaterial == null) return; cold = true; Material m; if (!chilled.TryGetValue(what, out m) || m == null) { m = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + "_cold" }; m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetTexture("_EmissionMap", m.mainTexture); m.SetColor("_EmissionColor", MonsterGhost.Cold * 0.35f); chilled[what] = m; } r.sharedMaterial = m;
		}
		public static float Flight(Vector3 from, Vector3 to) { return Mathf.Clamp((to - from).magnitude / 11f, 0.45f, 0.8f); }
	}

	/// <summary>
	/// A half see-through material for a sculpted model, out of what Raft's build has: Unity leaves out every variant of its shader the game
	/// itself doesn't use, and one that is missing comes out solid. So the ways to do it are tried once on a small square, and looked at.
	/// </summary>
	public static class GhostSkin
	{
		sealed class Way { public string Name, Shader; public string[] Keys; public int Src, Dst; public bool Add; }
		static readonly string[] Bump = { "_NORMALMAP" }, Shine = { "_METALLICGLOSSMAP" }, Emit = { "_EMISSION" };
		static Way way, folds, glows; static bool tried;
		/// <summary>Drawn in two layers: the body with every fold of its surface, and over it only its glow (Raft has no way that does both at once).</summary>
		public static bool Layered { get { return folds != null && glows != null; } }
		/// <summary>Which way was taken, and what each looked like (tests).</summary>
		public static string Taken = "", Report = "";
		/// <summary>Only adds its light to what is behind it: fainter is darker.</summary>
		public static bool Adds { get { return way != null && way.Add; } }

		static IEnumerable<Way> Ways()
		{
			foreach (bool pre in new[] { false, true }) foreach (string[] rest in new[] { Bump.Concat(Shine).Concat(Emit).ToArray(), Bump.Concat(Emit).ToArray(), Shine.Concat(Emit).ToArray(), Emit, Bump.Concat(Shine).ToArray(), Bump, new string[0] })
				yield return new Way { Name = (pre ? "premultiplied" : "fade") + string.Concat(rest), Shader = "Standard", Keys = new[] { pre ? "_ALPHAPREMULTIPLY_ON" : "_ALPHABLEND_ON" }.Concat(rest).ToArray(), Src = pre ? 1 : 5, Dst = 10 };
			foreach (string[] rest in new[] { Bump.Concat(Shine).Concat(Emit).ToArray(), Bump.Concat(Emit).ToArray(), Emit, Bump.Concat(Shine).ToArray(), Bump }) yield return new Way { Name = "adding" + string.Concat(rest), Shader = "Standard", Keys = rest, Src = 1, Dst = 1, Add = true };
		}

		static Material New(Way w, string name)
		{
			Shader s = Shader.Find(w.Shader); if (s == null) return null;
			var m = new Material(s) { name = name, renderQueue = 3000 }; foreach (string k in m.shaderKeywords) m.DisableKeyword(k); foreach (string k in w.Keys) m.EnableKeyword(k);
			m.SetOverrideTag("RenderType", "Transparent"); m.SetFloat("_Mode", 2f); m.SetInt("_SrcBlend", w.Src); m.SetInt("_DstBlend", w.Dst); m.SetInt("_ZWrite", 0); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; return m;
		}

		/// <summary>The material, and one that is drawn before it and only says where its front is (else its insides show through).</summary>
		public static Material Make(string name, Texture colour, Texture bumps, Texture shine, Texture glow, out Material front)
		{
			if (!tried) { tried = true; try { Try(); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The ghosts' see-through look can't be tried out: " + e); } }
			Way w = way ?? Ways().First(); Material m = New(w, "CI_" + name); front = null; if (m == null) return new Material(Shader.Find("Sprites/Default")) { name = "CI_" + name, mainTexture = colour };
			m.mainTexture = colour; m.color = new Color(1f, 1f, 1f, 0.7f); m.SetFloat("_Glossiness", 0.15f); m.SetFloat("_Metallic", 0f);
			if (w.Keys.Contains("_NORMALMAP") && bumps != null) m.SetTexture("_BumpMap", bumps);
			if (w.Keys.Contains("_METALLICGLOSSMAP") && shine != null) { m.SetTexture("_MetallicGlossMap", shine); m.SetFloat("_GlossMapScale", 0.7f); }
			if (w.Keys.Contains("_EMISSION")) { m.SetTexture("_EmissionMap", glow != null ? glow : Texture2D.blackTexture); m.SetColor("_EmissionColor", Color.white * 1.6f); }
			front = New(new Way { Shader = "Standard", Keys = new[] { "_ALPHATEST_ON" }, Src = 0, Dst = 1 }, "CI_" + name + "_front"); front.renderQueue = 2999; front.SetInt("_ZWrite", 1); front.mainTexture = colour; front.SetFloat("_Cutoff", 0.3f); front.color = Color.white;
			return m;
		}

		/// <summary>The same in two layers where Raft can: the glow is a third material (null: it is in the first one).</summary>
		public static Material Make(string name, Texture colour, Texture bumps, Texture shine, Texture glow, out Material front, out Material over)
		{
			over = null; Material m = Make(name, colour, bumps, shine, glow, out front); if (!Layered || front == null || bumps == null || shine == null) return m;
			UnityEngine.Object.Destroy(m); m = New(folds, "CI_" + name); m.mainTexture = colour; m.color = new Color(1f, 1f, 1f, 0.7f); m.SetTexture("_BumpMap", bumps); m.SetFloat("_BumpScale", QualitySettings.masterTextureLimit >= 2 ? 0.15f : 1f); m.SetTexture("_MetallicGlossMap", shine); // (Raft's lowest texture settings: the folds run into one another, and show as patches) m.SetFloat("_GlossMapScale", 0.12f); m.SetFloat("_Metallic", 0f); // (hardly any shine: the sky mirrored in it makes it blue)
			over = New(glows, "CI_" + name + "_glow"); over.renderQueue = 3001; over.color = Color.black; over.SetFloat("_Glossiness", 0f); over.SetFloat("_Metallic", 0f); over.SetTexture("_EmissionMap", glow != null ? glow : Texture2D.blackTexture); over.SetColor("_EmissionColor", Color.white); return m;
		}

		/// <summary>A black square, a quarter there and shining green, over red: seen through it is three quarters red with some green.</summary>
		static void Try()
		{
			const int Layer = 30; var stage = new Vector3(0f, -4000f, 0f); bool fog = RenderSettings.fog; RenderSettings.fog = false;
			var eye = new GameObject("CI_GhostEye"); eye.transform.position = stage - Vector3.forward; Camera cam = eye.AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true; cam.orthographicSize = 0.4f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 3f; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(1f, 0f, 0f, 1f); cam.renderingPath = RenderingPath.Forward; cam.allowHDR = false; cam.allowMSAA = false;
			var rt = new RenderTexture(8, 8, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); cam.targetTexture = rt; var read = new Texture2D(8, 8, TextureFormat.RGBA32, false, true); GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(quad.GetComponent<Collider>()); quad.transform.position = stage; quad.layer = Layer;
			var dull = new Texture2D(1, 1, TextureFormat.RGBA32, false, true); dull.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.1f)); dull.Apply(); RenderTexture was = RenderTexture.active; float best = 0f; var said = new List<string>();
			try
			{
				foreach (Way w in Ways())
				{
					Material m = New(w, "CI_GhostTry"); if (m == null) continue;
					m.color = new Color(0f, 0f, 0f, 0.25f); m.SetFloat("_Glossiness", 0f); m.SetTexture("_MetallicGlossMap", dull); m.SetFloat("_GlossMapScale", 0f); m.SetTexture("_EmissionMap", Texture2D.whiteTexture); m.SetColor("_EmissionColor", new Color(0f, 1f, 0f)); quad.GetComponent<MeshRenderer>().sharedMaterial = m;
					cam.Render(); RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); read.Apply(); Color c = read.GetPixel(4, 4); UnityEngine.Object.Destroy(m);
					bool through = w.Add ? c.r > 0.9f : c.r > 0.5f && c.r < 0.92f, glows = c.g > (w.Add ? 0.5f : 0.12f); said.Add(w.Name + " " + c.r.ToString("0.00") + "/" + c.g.ToString("0.00"));
					// (seen through first of all; then its glow; then how much of its surface can be used; what only adds light comes last)
					float good = !through ? 0f : (w.Add ? 1f : 10f) + (glows ? 5f : 0f) + (w.Keys.Contains("_NORMALMAP") ? 1f : 0f) + (w.Keys.Contains("_METALLICGLOSSMAP") ? 0.5f : 0f); if (good > best) { best = good; way = w; }
					if (through && !w.Add && folds == null && w.Keys.Contains("_NORMALMAP") && w.Keys.Contains("_METALLICGLOSSMAP") && !w.Keys.Contains("_EMISSION")) folds = w; if (through && w.Add && glows && w.Keys.Length == 1 && w.Keys[0] == "_EMISSION") GhostSkin.glows = w;
				}
			}
			finally { RenderTexture.active = was; cam.targetTexture = null; RenderSettings.fog = fog; UnityEngine.Object.Destroy(eye); UnityEngine.Object.Destroy(quad); UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(read); UnityEngine.Object.Destroy(dull); }
			Report = string.Join(", ", said.ToArray()); Taken = way == null ? "none" : Layered ? folds.Name + " under " + glows.Name : way.Name; Debug.Log("[CUSTOM ISLANDS] The ghosts are drawn with: " + Taken);
		}
	}
}
