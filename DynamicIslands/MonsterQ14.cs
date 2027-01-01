using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The long fight of one quiet kind (the spoiler doc of the storyline says which, and what each thing is for): its stages, its
	/// attacks that are its own, and what does not count as a hit. Each machine shows all of it and decides only about its own player,
	/// as with every other monster (MonsterFx); the host decides what it does (MonsterBrain).
	/// </summary>
	public static class Q14
	{
		/// <summary>A landing's wave, and how near a hitter has to stand.</summary>
		static readonly MonsterAttack Wave = new MonsterAttack { Act = 4, Reach = MonsterReach.Ring, Ahead = 6.5f, Radius = 0.55f, Damage = 16f, Push = 4f, Lift = 4f };
		internal static float WaveFast(float size) { return 6f * Mathf.Lerp(1f, size, 0.5f); }
		public const float Near = 26f, MorePlayers = 0.6f, Fast = 12f;
		internal static readonly Color Dark = new Color(0.20f, 0.19f, 0.22f, 0.6f), Ember = new Color(1f, 0.60f, 0.20f, 0.9f);

		#region Stages

		/// <summary>The stage it is in: the host's word, or what its health says (one who just joined).</summary>
		internal static int StageOf(MonsterBody b)
		{
			if (b.Dead) return b.Stage;
			int now = Raft_Network.IsHost || b.ToldStage == 0 ? ByHealth(b) : b.ToldStage;
			if (now == b.Stage) return now;
			bool up = now > b.Stage; b.Stage = now;
			if (up && Time.time - b.Born > 3f) { MonsterSounds.Play(b.Kind, "crack", b.Middle, b.Scale); MonsterFx.Break(b.Middle, new Color(0.2f, 0.19f, 0.22f), 1.2f * b.Scale, 50); MonsterFx.Shake(b.transform.position, 0.6f * b.Scale, 24f); }
			return now;
		}

		internal static int ByHealth(MonsterBody b)
		{
			Stat_Health h = b.Ai != null && b.Ai.networkEntity != null ? b.Ai.networkEntity.stat_health : null; if (h == null || h.Max <= 0f) return 1;
			return Mathf.Clamp(1 + Mathf.FloorToInt((1f - h.Value / h.Max) * b.Kind.Stages - 0.001f), 1, b.Kind.Stages);
		}

		/// <summary>The host's word about its stage has come (Play begins what belongs to it).</summary>
		internal static void Told(MonsterBody b, int stage) { b.ToldStage = stage; }

		#endregion

		#region Hits on it

		static float nextTold;
		/// <summary>A hit of this machine's player on it: none from the raft, out of the water or from very far; each one a little less when there are more of them.</summary>
		internal static float Takes(MonsterBody b, float damage)
		{
			Network_Player me = MonsterFx.MyPlayer; if (me == null) return damage;
			string why = OnRaft(me) ? "It does not count from the raft: it happens on the board." : Swims(me) ? "It does not count from the water: it happens on the board." : (me.FeetPosition - b.transform.position).magnitude > Near ? "From this far it only glances off." : null;
			if (why != null) { if (Time.time > nextTold) { nextTold = Time.time + 12f; IslandInfo.ShowMessage(why); } return 0f; }
			int n = Players.All.Count(p => p != null && (p.FeetPosition - b.transform.position).sqrMagnitude < 45f * 45f); return damage / (1f + MorePlayers * Mathf.Max(0, n - 1));
		}

		internal static bool OnRaft(Network_Player p) { try { return p.PersonController != null && p.PersonController.HasRaftAsParent; } catch { return false; } }
		internal static bool Swims(Network_Player p) { try { return p.PersonController != null && p.PersonController.controllerType == ControllerType.Water; } catch { return false; } }

		#endregion

		#region Attacks

		/// <summary>Its own floor: one that was built ends where the sand beside it begins, be it as high (squares lit up on the beach).</summary>
		internal static bool Floor(Vector3 home, Vector3 at, float up, float down, out float y) { float h; bool built = MonsterThing.Found(home, 1.5f, 1f, out h, out bool land) && !land; return MonsterThing.Found(at, up, down, out y, out land) && !(built && land); }

		internal static Vector3 Ray(Vector3 fwd, MonsterAttack a, int i) { return Quaternion.Euler(0f, a.Rays == 4 ? 90f * i : (i - (a.Rays - 1) * 0.5f) * a.Spread, 0f) * fwd; }

		/// <summary>Where it will strike, shown before it does.</summary>
		internal static void Aim(MonsterBody b, MonsterAttack a, Vector3 to)
		{
			if (a.Reach == MonsterReach.Line)
			{
				Vector3 at = b.transform.position, d = to - at; d.y = 0f; d = d.sqrMagnitude > 0.01f ? d.normalized : b.Holder.forward; float far = a.Ahead * b.Scale;
				for (int i = 0; i < a.Rays; i++) { Vector3 r = Ray(d, a, i); MonsterMark.Line(b, at, at + r * Ends(b, at, r, far), a.Radius * b.Scale, (a.Locks + 0.35f) / b.Slow, Ember); }
				return;
			}
			if (a.Reach == MonsterReach.Landing) MonsterMark.Spot(b, to, a.Radius * b.Scale, (a.Early + a.GoTo - a.GoFrom) / b.Slow + 0.1f);
		}

		/// <summary>How far a row runs: to the end, or to the edge of what it stands on.</summary>
		internal static float Ends(MonsterBody b, Vector3 at, Vector3 d, float far)
		{
			for (float f = 2f; f < far; f += 1f) { Vector3 p = at + d * f; float g; if (!Floor(at, p, 3.5f, 1.2f, out g)) return Mathf.Max(2f, f - 1f); }
			return far;
		}

		/// <summary>An attack's moment (its n-th). True: done here; else it reaches whoever its shape reaches, as with the others.</summary>
		internal static bool Hit(MonsterBody b, MonsterAttack a, int n, Vector3 at, Vector3 fwd)
		{
			float s = b.Scale;
			switch (a.Reach)
			{
				case MonsterReach.Spot: { Vector3 c = b.OnGround(at + fwd * a.Ahead * s); MonsterFx.Dust(c, a.Radius * s, 26, Dark); MonsterFx.Break(c + Vector3.up * 0.2f, Ember, s, 18); MonsterFx.Shake(c, 0.5f * s); return false; }
				case MonsterReach.Line:
				{
					Vector3 d = b.ActTarget - at; d.y = 0f; d = d.sqrMagnitude > 0.01f ? d.normalized : fwd; MonsterFx.Shake(at, 0.35f * s);
					for (int i = 0; i < a.Rays; i++) Q14Row.Start(b, a, at, Ray(d, a, i)); return true;
				}
				case MonsterReach.Landing: { Vector3 c = b.OnGround(at); MonsterFx.Dust(c, a.Radius * s, 30, Dark); MonsterFx.Shake(c, 0.7f * s, 22f); MonsterRing.Start(b, Wave, c, a.Radius * s + 0.5f); return false; }
				case MonsterReach.Rain: Q14Rain.Start(b, a); return true;
				case MonsterReach.Cells: Q14Cells.Start(b, a); return true;
			}
			return false;
		}

		#endregion
	}

	public sealed partial class MonsterBrain
	{
		/// <summary>An attack that belongs to the stage it is in. What falls from above comes in the first one too, at somebody it can't get at.</summary>
		bool InStage(MonsterAttack a)
		{
			if (kind.Stages <= 1) return true;
			return a.Reach == MonsterReach.Rain && OutOfReach() || body.Stage >= a.Stage && body.Stage <= a.StageTo;
		}

		/// <summary>The player stands where it can't come: up on something, off its ground, or behind something for a while.</summary>
		internal bool OutOfReach()
		{
			if (Target == null) return false; Vector3 f = Target.FeetPosition;
			return f.y - At.y > 1.3f || farSince >= 0f && Time.time - farSince > 2f || lostSince >= 0f && Time.time - lostSince > 3f || Flat(Fenced(f) - f).magnitude > 2f;
		}

		/// <summary>A place on its own ground: this one, or the last one before the edge on the way there from its home.</summary>
		Vector3 Fenced(Vector3 to)
		{
			for (int i = 0; i <= 12; i++)
			{
				Vector3 p = Vector3.Lerp(to, Home, i / 12f); p.y = Home.y; float g;
				if (Q14.Floor(Home, p, 4f, 0.45f, out g) && g < Home.y + 3.6f) { p.y = g > Home.y + 0.45f ? Home.y : g; return p; }
			}
			return Home;
		}

		float StagePace() { float p = body.Stage >= 3 ? 0.68f : body.Stage == 2 ? 0.82f : 1f; return act != null && act.Reach == MonsterReach.Rain && OutOfReach() ? p * 0.45f : p; }

		int stageWas;
		/// <summary>Host: its health has come to the next stage: whatever it was doing, it stops, and shows it. True: that was this frame.</summary>
		bool StageTurn()
		{
			if (body.Ai == null || Time.time - body.Born < 2f) return false;
			int now = Q14.ByHealth(body); if (stageWas == 0) { stageWas = now; if (now > 1) MonsterNet.SendState(body, MonsterNet.StageIs + now); return false; }
			if (now == stageWas) return false;
			bool up = now > stageWas; stageWas = now; MonsterNet.SendState(body, MonsterNet.StageIs + now);
			if (!up || Target == null) return false;
			if (OnGround) { Agent.ResetPath(); Agent.velocity = Vector3.zero; }
			Launch(kind.Attacks[9]); return true;
		}
	}

	/// <summary>A row of stones that comes up out of the ground, one after another.</summary>
	sealed class Q14Row : MonsterThing
	{
		Vector3 dir; float gone, end; int next; readonly List<KeyValuePair<Transform, float>> up = new List<KeyValuePair<Transform, float>>();
		const float Gap = 0.95f;
		public static int Made;
		public static void Start(MonsterBody b, MonsterAttack a, Vector3 at, Vector3 dir) { Q14Row m = Make<Q14Row>("Q14Row", b, a, at); m.dir = dir; m.gone = 1.1f * b.Scale; m.next = Mathf.CeilToInt(m.gone / (Gap * b.Scale)); m.end = Q14.Ends(b, at, dir, a.Ahead * b.Scale); Made++; }
		void Update()
		{
			float dt = Time.deltaTime, was = gone; T += dt; gone = Mathf.Min(end, gone + Q14.Fast * dt); float gap = Gap * Size;
			while (next * gap <= gone && next * gap <= end)
			{
				Vector3 at = transform.position + dir * next * gap; at.y = Ground(at, 3.5f, 3f) - 0.05f; var go = new GameObject("Stone"); go.transform.SetParent(transform, true); go.transform.position = at;
				go.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(UnityEngine.Random.Range(-7f, 7f), 90f * UnityEngine.Random.Range(0, 4) + UnityEngine.Random.Range(-12f, 12f), UnityEngine.Random.Range(-7f, 7f)); MonsterProps.Dress(go, "PropQ14Tower"); go.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
				up.Add(new KeyValuePair<Transform, float>(go.transform, T)); MonsterFx.Dust(at, 0.5f * Size, 6, Q14.Dark); next++;
			}
			foreach (KeyValuePair<Transform, float> u in up)
			{
				if (u.Key == null) continue; float t = T - u.Value, s = Mathf.Clamp01(t / 0.09f) * (1f + 0.16f * Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI)), down = Mathf.Clamp01((t - 1.0f) / 0.5f); float big = Mathf.Lerp(0.72f, 0.95f, Mathf.Abs(Mathf.Sin(u.Value * 91f))) * Size;
				u.Key.localScale = new Vector3(big, big * Mathf.Max(0.01f, s * (1f - down * down)), big);
			}
			Vector3 feet; bool ground;
			if (Of != null && !Of.Dead && !Of.Struck && was < end && MonsterFx.Feet(out feet, out ground))
			{
				Vector3 d = feet - transform.position; float along = d.x * dir.x + d.z * dir.z; Vector3 off = d - dir * along; off.y = 0f;
				if (along > was - 0.5f && along < gone + 0.4f && off.magnitude < A.Radius * Size + 0.25f && Mathf.Abs(d.y) < 4f && feet.y - Ground(feet, 0.6f, 3f) < 1.2f * Size) { Of.Struck = true; MonsterFx.Struck(Of, A, feet - dir); }
			}
			if (gone >= end && T > end / Q14.Fast + 1.8f) Destroy(gameObject);
		}
	}

	/// <summary>Pieces that come down out of the air round everybody: each place is marked a good second before.</summary>
	sealed class Q14Rain : MonsterThing
	{
		sealed class Piece { public Transform T; public Vector3 At; public float Falls; public bool Down; }
		readonly List<Piece> pieces = new List<Piece>(); readonly Dictionary<Network_Player, Vector3> was = new Dictionary<Network_Player, Vector3>(); int shots, done; float hitAt = -9f;
		public const float Warn = 1.1f, Every = 0.48f, High = 13f, Fall = 0.55f;
		public static int Made;
		public static void Start(MonsterBody b, MonsterAttack a) { Q14Rain m = Make<Q14Rain>("Q14Rain", b, a, b.transform.position); m.shots = 3 + b.Stage; Made++; }
		void Update()
		{
			T += Time.deltaTime; if (Of == null || Of.Dead) { shots = 0; }
			while (done < shots && T >= done * Every)
			{
				foreach (Network_Player p in Players.All)
				{
					if (p == null || Players.Down(p) || Q14.OnRaft(p) || Q14.Swims(p) || (p.FeetPosition - transform.position).sqrMagnitude > 50f * 50f) continue;
					// (one at where they stand, the next at where they are going)
					Vector3 f = p.FeetPosition - transform.position, w; Vector3 go = was.TryGetValue(p, out w) ? Vector3.ClampMagnitude(f - w, 4f * Every) / Every : Vector3.zero; go.y = 0f; was[p] = f;
					Drop(f + (done % 2 == 1 ? go * 0.8f : Vector3.zero));
				}
				Vector2 o = UnityEngine.Random.insideUnitCircle * 11f; Drop(new Vector3(o.x, 0f, o.y)); done++;
			}
			foreach (Piece p in pieces)
			{
				float t = T - p.Falls; if (p.T == null) continue;
				if (t < Warn - Fall) { p.T.localPosition = p.At + Vector3.up * High; continue; }
				float q = Mathf.Clamp01((t - Warn + Fall) / Fall); p.T.localPosition = p.At + Vector3.up * High * (1f - q * q);
				if (q >= 1f && !p.Down)
				{
					p.Down = true; Vector3 at = transform.position + p.At; MonsterFx.Dust(at, A.Radius * Size, 14, Q14.Dark); MonsterFx.Break(at + Vector3.up * 0.4f, Q14.Ember, 1f, 10); MonsterFx.Shake(at, 0.3f, 9f); if (Of != null) MonsterSounds.Play(Of.Kind, "piece", at, 1f);
					Vector3 feet; bool ground; if (Of != null && !Of.Dead && T - hitAt > 0.7f && MonsterFx.Feet(out feet, out ground)) { Vector3 d = feet - at; if (Mathf.Abs(d.y) < 1.9f) { d.y = 0f; if (d.magnitude < A.Radius * Size + 0.25f) { hitAt = T; MonsterFx.Struck(Of, A, at); } } }
				}
				// (it stands there a moment, leans, and is gone into the ground)
				float s = t - Warn; if (s > 0.9f) { float k = Mathf.Clamp01((s - 0.9f) / 0.6f); p.T.localPosition = p.At + Vector3.down * k * k * 1.8f; if (k >= 1f) { Destroy(p.T.gameObject); p.T = null; } }
			}
			if (done >= shots && pieces.All(p => p.T == null)) Destroy(gameObject);
		}
		/// <summary>Tests: the way out from under the next one, a third of a second after its mark is there.</summary>
		internal bool Threat(Vector3 feet, out Vector3 away)
		{
			away = Vector3.zero; foreach (Piece p in pieces) { if (p.Down || p.T == null || T - p.Falls < 0.33f) continue; Vector3 d = feet - (transform.position + p.At); d.y = 0f; if (d.magnitude < A.Radius * Size + 0.7f) away += d.magnitude > 0.1f ? d.normalized : Vector3.right; }
			return away.sqrMagnitude > 0.01f;
		}
		void Drop(Vector3 at)
		{
			Vector3 w = transform.position + at; float g; if (!Found(w, 4f, 6f, out g) || g < 0.1f) return; at.y = g - transform.position.y;
			var go = new GameObject("Piece"); go.transform.SetParent(transform, false); go.transform.localPosition = at + Vector3.up * High; go.transform.localRotation = Quaternion.Euler(UnityEngine.Random.Range(-9f, 9f), UnityEngine.Random.value * 360f, UnityEngine.Random.Range(-9f, 9f)); go.transform.localScale = Vector3.one * 1.45f; MonsterProps.Dress(go, "PropQ14Pawn");
			pieces.Add(new Piece { T = go.transform, At = at, Falls = T }); MonsterMark.Spot(Of, transform.position + at, A.Radius * Size, Warn + 0.08f);
		}
	}

	/// <summary>All the squares of one colour light up, and a moment later they strike; then the other colour; then the first again.</summary>
	sealed class Q14Cells : MonsterThing
	{
		const float Side = 4f; const int Reach = 9; public const float Warn = 1.55f, Gap = 0.25f;
		public static int Made; public static Q14Cells Last;
		/// <summary>Tests: how long this colour has been lit, and the shortest way off a square that is.</summary>
		internal float Since { get { return now < 0 ? 0f : T - now * (Warn + Gap); } }
		internal bool Threat(Vector3 feet, out Vector3 away)
		{
			away = Vector3.zero; if (Lit < 0 || ColourAt(feet) != Lit) return false; Vector3 d = feet - transform.position; float x = Vector3.Dot(d, right), z = Vector3.Dot(d, fwd), u = x - Mathf.Round(x / Side) * Side, v = z - Mathf.Round(z / Side) * Side, far = 99f;
			foreach (Vector3Int w in new[] { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0) })
			{
				int a = Mathf.RoundToInt(x / Side) + w.x, b = Mathf.RoundToInt(z / Side) + w.y, at = cells.FindIndex(k => k.x == a && k.y == b); if (at < 0 || high[at] > transform.position.y + 0.5f) continue;
				float m = Side * 0.5f - (w.x * u + w.y * v); if (m < far) { far = m; away = right * w.x + fwd * w.y; }
			}
			return far < 90f;
		}
		Vector3 right, fwd; int first, now = -1; bool struck; Mesh mesh; Color[] c; readonly List<Vector3Int> cells = new List<Vector3Int>(); readonly List<float> high = new List<float>();
		/// <summary>Tests: the squares it found, and the colour that is lit (0, 1; -1: none).</summary>
		public int Cells { get { return cells.Count; } } public int Lit { get { return now < 0 || T - now * (Warn + Gap) > Warn ? -1 : (first + now) & 1; } }

		public static void Start(MonsterBody b, MonsterAttack a)
		{
			CreatureSpawnPoint p = CreatureSpawner.SpotOf(b.Ai); Transform f = p != null ? p.transform : b.Holder; Vector3 at = f.position;
			Q14Cells m = Make<Q14Cells>("Q14Cells", b, a, at); Vector3 w = f.forward; w.y = 0f; m.fwd = w.sqrMagnitude > 0.01f ? w.normalized : Vector3.forward; m.right = Vector3.Cross(Vector3.up, m.fwd);
			for (int u = -Reach; u <= Reach; u++) for (int v = -Reach; v <= Reach; v++) { float h; if (m.Stands(u, v, out h)) { m.cells.Add(new Vector3Int(u, v, (u + v) & 1)); m.high.Add(h); } }
			m.first = m.ColourAt(b.ActTarget); m.Draw(); Made++; Last = m;
		}

		Vector3 Middle(int u, int v) { return transform.position + right * u * Side + fwd * v * Side; }
		/// <summary>A square of its floor: most of it is at the floor's height (a piece may stand on it).</summary>
		bool Stands(int u, int v, out float h)
		{
			h = transform.position.y; int good = 0; float low = float.MaxValue;
			for (int k = 0; k < 5; k++)
			{
				Vector3 p = Middle(u, v) + (k == 4 ? Vector3.zero : right * (k % 2 == 0 ? 1.55f : -1.55f) + fwd * (k < 2 ? 1.55f : -1.55f)); float g;
				if (Q14.Floor(transform.position, p, 4.5f, 0.4f, out g) && g - transform.position.y < 3.6f) { good++; low = Mathf.Min(low, g); }
			}
			if (good < 4) return false; h = low; return true;
		}
		internal int ColourAt(Vector3 at) { Vector3 d = at - transform.position; return (Mathf.RoundToInt(Vector3.Dot(d, right) / Side) + Mathf.RoundToInt(Vector3.Dot(d, fwd) / Side)) & 1; }

		void Draw()
		{
			var v = new List<Vector3>(); var t = new List<int>();
			for (int i = 0; i < cells.Count; i++)
			{
				Vector3 m = Middle(cells[i].x, cells[i].y) - transform.position; m.y = high[i] - transform.position.y + 0.13f; int j = v.Count;
				foreach (float r in new[] { 1.88f, 1.60f, 1.58f }) foreach (int k in new[] { 0, 1, 2, 3 }) v.Add(m + right * (k == 0 || k == 3 ? -r : r) + fwd * (k < 2 ? -r : r));
				for (int ring = 0; ring < 2; ring++) for (int k = 0; k < 4; k++) { int a = j + ring * 4 + k, b = j + ring * 4 + (k + 1) % 4; t.AddRange(new[] { a, a + 4, b, b, a + 4, b + 4 }); }
				t.AddRange(new[] { j + 8, j + 11, j + 9, j + 9, j + 11, j + 10 });
			}
			mesh = new Mesh { name = "CI_Q14Cells" }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); c = new Color[v.Count]; mesh.colors = c; mesh.RecalculateBounds();
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var q = gameObject.AddComponent<MeshRenderer>(); q.sharedMaterial = MonsterMark.Look(); q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; q.receiveShadows = false;
		}

		void Update()
		{
			T += Time.deltaTime; const float one = Warn + Gap; int k = Mathf.FloorToInt(T / one);
			if (k > 2 || Of == null || Of.Dead) { Destroy(gameObject); return; }
			if (k != now) { now = k; struck = false; if (k > 0) MonsterSounds.Play(Of.Kind, "hit7", transform.position, Size); }
			float t = T - k * one, q = Mathf.Clamp01(t / Warn), glow = t > Warn ? 1f - (t - Warn) / Gap : (0.30f + 0.62f * q) * Mathf.Clamp01(t / 0.2f) * (0.78f + 0.22f * Mathf.Sin(t * Mathf.Lerp(8f, 30f, q))); int lit = (first + k) & 1;
			for (int i = 0; i < cells.Count; i++) { bool on = cells[i].z == lit; Color o = t > Warn ? new Color(1f, 0.86f, 0.55f, glow * 0.9f) : new Color(1f, 0.52f, 0.14f, glow); for (int j = 0; j < 12; j++) { o.a = !on ? 0f : j < 4 ? 0f : j < 8 ? Mathf.Min(1f, glow * 1.5f) : glow * 0.9f; c[i * 12 + j] = o; } }
			mesh.colors = c;
			if (struck || t < Warn) return; struck = true;
			MonsterSounds.Play(Of.Kind, "cells", Of.transform.position, Size); MonsterFx.Shake(Of.transform.position, 0.8f * Size, 34f);
			for (int i = 0; i < cells.Count; i++) if (cells[i].z == lit) { Vector3 m = Middle(cells[i].x, cells[i].y); m.y = high[i]; for (int n = 0; n < 7; n++) MonsterFx.Emit(MonsterFx.Puffs, m + right * UnityEngine.Random.Range(-1.7f, 1.7f) + fwd * UnityEngine.Random.Range(-1.7f, 1.7f) + Vector3.up * 0.2f, Vector3.up * UnityEngine.Random.Range(3f, 6.5f), new Color(1f, UnityEngine.Random.Range(0.4f, 0.75f), 0.18f, 0.8f), UnityEngine.Random.Range(0.35f, 0.8f), UnityEngine.Random.Range(0.3f, 0.6f)); }
			Vector3 feet; bool ground; if (!MonsterFx.Feet(out feet, out ground)) return;
			for (int i = 0; i < cells.Count; i++)
			{
				if (cells[i].z != lit) continue; Vector3 d = feet - Middle(cells[i].x, cells[i].y);
				if (Mathf.Abs(Vector3.Dot(d, right)) < 1.85f && Mathf.Abs(Vector3.Dot(d, fwd)) < 1.85f && d.y > -0.6f && d.y < 4.2f) { MonsterFx.Struck(Of, A, feet - Of.Holder.forward); break; }
			}
		}
		void OnDestroy() { if (mesh != null) Destroy(mesh); if (Last == this) Last = null; }
	}
}
