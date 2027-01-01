using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A monster's shape as tools/monsters wrote it (name.mon): joints and mesh. Plain numbers, so it can be read on another
	/// thread, and the sculpting tool reads the same file for its previews.
	/// </summary>
	public sealed class MonsterShape
	{
		public string[] Joints; public int[] Parents; public Vector3[] Binds;
		public Vector3[] Points, Normals; public float[] Tangents, Uv, Weights; public byte[] Bones; public int[] Triangles;
		public Vector3 Min, Size;

		public static MonsterShape Read(Stream s)
		{
			using (var r = new BinaryReader(s))
			{
				int kind = r.ReadByte(); if (kind != 1 && kind != 2) throw new InvalidDataException("not a monster file this version knows");
				var m = new MonsterShape(); int n = r.ReadByte();
				m.Joints = new string[n]; m.Parents = new int[n]; m.Binds = new Vector3[n];
				for (int i = 0; i < n; i++)
				{
					m.Joints[i] = r.ReadString(); m.Parents[i] = r.ReadSByte();
					m.Binds[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
				}
				int c = r.ReadUInt16();
				m.Min = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); m.Size = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
				m.Points = new Vector3[c]; m.Normals = new Vector3[c]; m.Tangents = new float[4 * c]; m.Uv = new float[2 * c]; m.Bones = new byte[4 * c]; m.Weights = new float[4 * c];
				if (kind == 2) { m.Read2(r, c); return m; }
				for (int a = 0; a < 3; a++)
				{
					ushort u = 0; float lo = m.Min[a], k = m.Size[a] / 65535f;
					for (int i = 0; i < c; i++) { u += r.ReadUInt16(); m.Points[i][a] = lo + k * u; }
				}
				for (int i = 0; i < c; i++) m.Normals[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
				for (int i = 0; i < 4 * c; i++) m.Tangents[i] = i % 4 == 3 ? r.ReadSByte() : r.ReadSByte() / 127f;
				for (int i = 0; i < c; i++) m.Uv[2 * i] = r.ReadUInt16() / 65535f;
				for (int i = 0; i < c; i++) m.Uv[2 * i + 1] = r.ReadUInt16() / 65535f;
				m.Bones = r.ReadBytes(4 * c);
				for (int i = 0; i < c; i++)
				{
					float a = r.ReadByte(), b = r.ReadByte(), d = r.ReadByte(), e = r.ReadByte(), sum = Mathf.Max(1f, a + b + d + e);
					m.Weights[4 * i] = a / sum; m.Weights[4 * i + 1] = b / sum; m.Weights[4 * i + 2] = d / sum; m.Weights[4 * i + 3] = e / sum;
				}
				m.Triangles = new int[r.ReadInt32()]; int p = 0;
				for (int i = 0; i < m.Triangles.Length; i++) m.Triangles[i] = p += r.ReadInt16();
				return m;
			}
		}

		/// <summary>The second kind of file (the upgrades' models, tools/monsters Bake.Tight): neighbours follow each other, numbers as steps with low and high bytes apart, normals in two bytes, tangents in one.</summary>
		void Read2(BinaryReader r, int c)
		{
			for (int a = 0; a < 3; a++) { int[] q = Steps(r, c); float k = Size[a] / 16383f; for (int i = 0; i < c; i++) Points[i][a] = Min[a] + k * q[i]; }
			for (int a = 0; a < 2; a++) { int[] q = Steps(r, c); for (int i = 0; i < c; i++) Uv[2 * i + a] = q[i] / 8191f; }
			byte[] nx = r.ReadBytes(c), ny = r.ReadBytes(c), turn = r.ReadBytes(c); byte x = 0, y = 0;
			for (int i = 0; i < c; i++)
			{
				x += nx[i]; y += ny[i]; Vector3 n = Unfold(x / 127f - 1f, y / 127f - 1f), a = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? new Vector3(0f, 1f, 0f) : new Vector3(1f, 0f, 0f)).normalized, b = Vector3.Cross(n, a);
				float g = (turn[i] >> 1) / 128f * 2f * Mathf.PI; Vector3 t = a * Mathf.Cos(g) + b * Mathf.Sin(g); Normals[i] = n; Tangents[4 * i] = t.x; Tangents[4 * i + 1] = t.y; Tangents[4 * i + 2] = t.z; Tangents[4 * i + 3] = (turn[i] & 1) == 1 ? -1f : 1f;
			}
			for (int k = 0; k < 4; k++) { byte[] q = r.ReadBytes(c); for (int i = 0; i < c; i++) Bones[4 * i + k] = q[i]; }
			for (int k = 0; k < 4; k++) { byte[] q = r.ReadBytes(c); for (int i = 0; i < c; i++) Weights[4 * i + k] = q[i]; }
			for (int i = 0; i < c; i++) { float sum = Mathf.Max(1f, Weights[4 * i] + Weights[4 * i + 1] + Weights[4 * i + 2] + Weights[4 * i + 3]); for (int k = 0; k < 4; k++) Weights[4 * i + k] /= sum; }
			int count = r.ReadInt32(), next = 0; byte[] lo = r.ReadBytes(count), hi = r.ReadBytes(count); Triangles = new int[count];
			for (int i = 0; i < count; i++) { int d = lo[i] | hi[i] << 8; Triangles[i] = next - d; if (d == 0) next++; }
		}

		static int[] Steps(BinaryReader r, int c)
		{
			byte[] lo = r.ReadBytes(c), hi = r.ReadBytes(c); var q = new int[c]; int at = 0; for (int i = 0; i < c; i++) { int z = lo[i] | hi[i] << 8; q[i] = at += (z >> 1) ^ -(z & 1); } return q;
		}

		static Vector3 Unfold(float x, float y)
		{
			float z = 1f - Mathf.Abs(x) - Mathf.Abs(y); if (z < 0f) { float a = (1f - Mathf.Abs(y)) * (x < 0f ? -1f : 1f), b = (1f - Mathf.Abs(x)) * (y < 0f ? -1f : 1f); x = a; y = b; } return new Vector3(x, y, z).normalized;
		}
	}

	/// <summary>
	/// A monster's joints while it moves. Turn and Shift are this frame's pose, in the parent's frame, on top of the sculpted
	/// one (where no joint is turned); Solve makes P and R of them, in the monster's own space. Hold gives a joint its turn in
	/// that space instead: feet on the ground, tails that hang.
	/// </summary>
	public sealed class MonsterRig
	{
		public readonly string[] Names; public readonly int[] Parent; public readonly Vector3[] Bind, Arm;
		public readonly Quaternion[] Turn, R; public readonly Vector3[] Shift, P;
		readonly bool[] held;
		/// <summary>The whole body's place and turn before the joints (leaning with the ground, falling over).</summary>
		public Vector3 BodyShift; public Quaternion BodyTurn = Quaternion.identity;

		public MonsterRig(MonsterShape s)
		{
			int n = s.Joints.Length; Names = s.Joints; Parent = s.Parents; Bind = s.Binds; Arm = new Vector3[n]; Turn = new Quaternion[n]; R = new Quaternion[n]; Shift = new Vector3[n]; P = new Vector3[n]; held = new bool[n];
			for (int i = 0; i < n; i++)
			{
				if (Parent[i] >= i) throw new InvalidDataException("a joint before its parent: " + Names[i]);
				Arm[i] = Parent[i] < 0 ? Bind[i] : Bind[i] - Bind[Parent[i]];
			}
			Rest(); Solve();
		}

		public int Find(string name) { int i = Array.IndexOf(Names, name); if (i < 0) throw new ArgumentException("no joint " + name); return i; }
		public bool Has(string name) => Array.IndexOf(Names, name) >= 0;

		public void Rest()
		{
			for (int i = 0; i < Turn.Length; i++) { Turn[i] = Quaternion.identity; Shift[i] = Vector3.zero; held[i] = false; }
			BodyShift = Vector3.zero; BodyTurn = Quaternion.identity;
		}

		public void Add(int j, float x, float y, float z) { Turn[j] = Turn[j] * Quaternion.Euler(x, y, z); }
		public void Hold(int j, Quaternion r) { R[j] = r; held[j] = true; Place(j); }
		/// <summary>One joint's place and turn from its parent's.</summary>
		public void Place(int j)
		{
			int p = Parent[j]; Quaternion pr = p < 0 ? BodyTurn : R[p];
			P[j] = (p < 0 ? BodyShift : P[p]) + pr * (Arm[j] + Shift[j]);
			if (!held[j]) R[j] = pr * Turn[j];
		}
		public void Solve() { for (int i = 0; i < R.Length; i++) Place(i); }
		/// <summary>Where a point of the sculpted monster on joint j is now.</summary>
		public Vector3 Point(int j, Vector3 sculpted) => P[j] + R[j] * (sculpted - Bind[j]);
	}

	/// <summary>
	/// A movement in keys: K("neck", 0.4f, x, y, z) turns a joint that far by then; a joint starts and ends at rest unless
	/// told otherwise, and eases into every key where it turns back. '?' in a name is both sides, the right one mirrored.
	/// </summary>
	public sealed class MonsterClip
	{
		sealed class Track { public string Joint; public int Index = -1; public readonly List<float> T = new List<float>(); public readonly List<Vector3> A = new List<Vector3>(), S = new List<Vector3>(); }
		public readonly float Length; public readonly bool Stay;
		readonly List<Track> tracks = new List<Track>(); MonsterRig bound;

		/// <param name="stay">Ends in its last keys and stays there (falling over), not back at rest.</param>
		public MonsterClip(float length, bool stay = false) { Length = length; Stay = stay; }

		public MonsterClip K(string joint, float t, float x, float y, float z, float sx = 0f, float sy = 0f, float sz = 0f)
		{
			int q = joint.IndexOf('?');
			if (q >= 0) { Key(joint.Replace('?', 'L'), t, new Vector3(x, y, z), new Vector3(sx, sy, sz)); Key(joint.Replace('?', 'R'), t, new Vector3(x, -y, -z), new Vector3(-sx, sy, sz)); }
			else Key(joint, t, new Vector3(x, y, z), new Vector3(sx, sy, sz));
			return this;
		}

		void Key(string joint, float t, Vector3 a, Vector3 s)
		{
			Track k = tracks.Find(o => o.Joint == joint);
			if (k == null) { k = new Track { Joint = joint }; tracks.Add(k); if (t > 0f) { k.T.Add(0f); k.A.Add(Vector3.zero); k.S.Add(Vector3.zero); } }
			k.T.Add(t); k.A.Add(a); k.S.Add(s);
		}

		public void Play(MonsterRig rig, float t, float weight = 1f)
		{
			if (weight <= 0f) return;
			if (bound != rig)
			{
				foreach (Track k in tracks)
				{
					if (!Stay && k.T[k.T.Count - 1] < Length - 0.001f) { k.T.Add(Length); k.A.Add(Vector3.zero); k.S.Add(Vector3.zero); }
					k.Index = k.Joint == "*" ? -1 : rig.Find(k.Joint);
				}
				bound = rig;
			}
			t = Mathf.Clamp(t, 0f, Length);
			foreach (Track k in tracks)
			{
				int n = k.T.Count, i = 0; while (i < n - 2 && t > k.T[i + 1]) i++;
				Vector3 a, s;
				if (n == 1 || t >= k.T[n - 1]) { a = k.A[n - 1]; s = k.S[n - 1]; }
				else { a = Ease(k.T, k.A, i, t); s = Ease(k.T, k.S, i, t); }
				if (k.Index < 0) { rig.BodyTurn = rig.BodyTurn * Quaternion.Euler(a.x * weight, a.y * weight, a.z * weight); rig.BodyShift += s * weight; }
				else { rig.Add(k.Index, a.x * weight, a.y * weight, a.z * weight); rig.Shift[k.Index] += s * weight; }
			}
		}

		static Vector3 Ease(List<float> t, List<Vector3> v, int i, float x)
		{
			float h = Mathf.Max(0.0001f, t[i + 1] - t[i]), u = Mathf.Clamp01((x - t[i]) / h); var r = new Vector3();
			for (int a = 0; a < 3; a++)
			{
				float d = (v[i + 1][a] - v[i][a]) / h, m0 = i == 0 ? 0f : Slope((v[i][a] - v[i - 1][a]) / Mathf.Max(0.0001f, t[i] - t[i - 1]), d), m1 = i + 2 >= t.Count ? 0f : Slope(d, (v[i + 2][a] - v[i + 1][a]) / Mathf.Max(0.0001f, t[i + 2] - t[i + 1]));
				float u2 = u * u, u3 = u2 * u;
				r[a] = (2f * u3 - 3f * u2 + 1f) * v[i][a] + (u3 - 2f * u2 + u) * h * m0 + (3f * u2 - 2f * u3) * v[i + 1][a] + (u3 - u2) * h * m1;
			}
			return r;
		}
		/// <summary>The speed through a key: none where the movement turns back, else never so much that it overshoots.</summary>
		static float Slope(float a, float b) => a * b <= 0f ? 0f : 2f * a * b / (a + b);
	}

	/// <summary>One leg that stands: its foot stays where it was put down until it is lifted for the next step.</summary>
	public sealed class MonsterLeg
	{
		public int Hip, Knee, Foot = -1, Group; public Vector3 Sole; // the foot's point on the ground, as sculpted
		public float Phase, Lift = 0.12f; public int Carry = -1; public float Weight = 1f, Free; // Carry: the joint it goes along with; Free: let go by the pose, 0..1
		public Vector3 Home; // how far from there it likes to stand now (sitting), own size
		public Vector3 At, From; public bool Up; public float Air; // in the world; Air 0..1 through the step
		public float Slack; // how far the ground was out of reach, for the checks
	}

	/// <summary>An attack as it looks: when it hits, how long it takes, what the body does. The numbers of the fight are in MonsterKinds.</summary>
	public sealed class MonsterAct
	{
		public readonly string Name; public readonly float Hit; public readonly float[] Hits; public readonly MonsterClip Clip;
		public float Length => Clip.Length;
		public MonsterAct(string name, MonsterClip clip, params float[] hits) { Name = name; Hit = hits[0]; Hits = hits; Clip = clip; }
	}

	/// <summary>
	/// How one monster moves: from where it is, what it does and the ground, all its joints. Every computer works this out for
	/// itself from the few things that are sent (place, attack, target, hurt, dead).
	/// </summary>
	public abstract class MonsterMoves
	{
		public readonly MonsterRig Rig; public readonly MonsterAct[] Acts; protected readonly MonsterClip HurtClip, DeathClip;
		readonly List<MonsterLeg> legs = new List<MonsterLeg>(); readonly MonsterShape shape;

		// what goes in
		public Vector3 At; public float Yaw; public float Scale = 1f; public Func<Vector3, float> Ground;
		/// <summary>What lies right under a point, measured from a little above it; far down when nothing does (a long swimmer's body over the sea bed).</summary>
		public Func<Vector3, float> Under;
		public bool HasTarget; public Vector3 Target; public int Act = -1; public float ActTime; public bool Awake = true; public float HurtTime = 9f, DeadTime = -1f;
		/// <summary>Which part of a long fight it is in (1: the first; kinds with MonsterKind.Stages).</summary>
		public int Stage = 1;
		// what comes out, besides the joints
		public float Glow = 1f; public bool Stepped; public float Time;
		/// <summary>How far the legs were from reaching the ground, and how far planted feet moved: for the tool's checks.</summary>
		public IList<MonsterLeg> Legs => legs;

		protected Vector3 Velocity; protected float Speed, Turning, Pace; // m/s in the monster's own size, degrees/s
		Vector3 lastAt; float lastYaw, phase; bool started, went; float height, pitch, roll, sunk;
		protected float StrideLength = 1f, SwingPart = 0.42f, StepSlack = 0.10f, TurnReach = 0.6f, TiltPart = 1f, LegWeight = 1f, Relax;

		protected MonsterMoves(MonsterShape shape, MonsterAct[] acts, MonsterClip hurt, MonsterClip death) { this.shape = shape; Rig = new MonsterRig(shape); Acts = acts; HurtClip = hurt; DeathClip = death; }

		/// <summary>A leg of hip, knee and (or none) foot joint; its sole is the lowest of the mesh that hangs on it.</summary>
		protected MonsterLeg Leg(string hip, string knee, string foot, float phase, int group, float lift = 0.12f)
		{
			var l = new MonsterLeg { Hip = Rig.Find(hip), Knee = Rig.Find(knee), Foot = foot == null ? -1 : Rig.Find(foot), Phase = phase, Group = group, Lift = lift };
			float low = float.MaxValue; int last = l.Foot >= 0 ? l.Foot : l.Knee;
			for (int pass = 0; pass < 2; pass++)
			{
				Vector3 sum = Vector3.zero; int n = 0;
				for (int i = 0; i < shape.Points.Length; i++)
				{
					int b = shape.Bones[4 * i]; while (b > last) b = Rig.Parent[b]; if (b != last) continue;
					Vector3 p = shape.Points[i]; if (pass == 0) low = Mathf.Min(low, p.y); else if (p.y < low + 0.025f) { sum += p; n++; }
				}
				if (pass == 1) { l.Sole = n > 0 ? sum / n : Rig.Bind[last]; l.Sole.y = low; }
			}
			legs.Add(l); return l;
		}

		sealed class Guarded { public int Pivot; public int[] Joint; public Vector3[] Point; public float Deep; }
		readonly List<Guarded> guards = new List<Guarded>(); Guarded whole; float settled;
		/// <summary>Whether a body that fell settles on the ground by itself (its lowest point just touches it).</summary>
		protected bool Settles = true;

		/// <summary>Keeps a part out of the ground: if anything on the joint would go in, the pivot turns it up (deep: how far it may).</summary>
		protected void Guard(string pivot, string joint, float deep = 0.02f)
		{
			int j = Rig.Find(joint); guards.Add(Outer(i => { while (i > j) i = Rig.Parent[i]; return i == j; }, 14)); guards[guards.Count - 1].Pivot = Rig.Find(pivot); guards[guards.Count - 1].Deep = deep;
		}

		/// <summary>The outermost points of the mesh on some joints.</summary>
		Guarded Outer(Func<int, bool> of, int ways)
		{
			var best = new int[ways]; var far = new float[ways]; for (int k = 0; k < ways; k++) { best[k] = -1; far[k] = float.MinValue; }
			for (int i = 0; i < shape.Points.Length; i++)
			{
				if (!of(shape.Bones[4 * i])) continue;
				for (int k = 0; k < ways; k++)
				{
					float y = 1f - 2f * (k + 0.5f) / ways, a = k * 2.39996f, r = Mathf.Sqrt(1f - y * y), d = Vector3.Dot(shape.Points[i], new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)));
					if (d > far[k]) { far[k] = d; best[k] = i; }
				}
			}
			var set = new List<int>(); foreach (int b in best) if (b >= 0 && !set.Contains(b)) set.Add(b);
			return new Guarded { Joint = set.ConvertAll(i => (int)shape.Bones[4 * i]).ToArray(), Point = set.ConvertAll(i => shape.Points[i]).ToArray() };
		}

		/// <summary>How far the deepest of some points is under the ground (own size; less than nothing: over it), and which it is.</summary>
		float Deepest(Guarded g, out Vector3 at)
		{
			float worst = float.MinValue; at = Vector3.zero;
			for (int i = 0; i < g.Point.Length; i++)
			{
				Vector3 p = Rig.Point(g.Joint[i], g.Point[i]); if (p.y > worst * -1f + 1.2f && worst > float.MinValue) continue;
				Vector3 w = ToWorld(p); float d = (GroundAt(w) - w.y) / Scale; if (d > worst) { worst = d; at = p; }
			}
			return worst;
		}

		void KeepAbove()
		{
			foreach (Guarded g in guards)
			{
				for (int pass = 0; pass < 2; pass++)
				{
					float d = Deepest(g, out Vector3 p) - g.Deep; if (d <= 0.002f) break;
					Vector3 arm = p - Rig.P[g.Pivot], axis = Vector3.Cross(arm, Vector3.up); float reach = Mathf.Sqrt(arm.x * arm.x + arm.z * arm.z); if (reach < 0.05f) break;
					Quaternion up = Quaternion.AngleAxis(Mathf.Min(80f, Mathf.Atan2(d, reach) * Mathf.Rad2Deg * 1.05f), axis.normalized), of = Rig.Parent[g.Pivot] < 0 ? Rig.BodyTurn : Rig.R[Rig.Parent[g.Pivot]];
					Rig.Turn[g.Pivot] = Quaternion.Inverse(of) * (up * Rig.R[g.Pivot]); Rig.Solve();
				}
			}
		}

		/// <summary>A body that fell lies on the ground as it is there.</summary>
		void Settle(float dt)
		{
			if (whole == null) whole = Outer(i => true, 64);
			float d = Deepest(whole, out Vector3 _) - 0.03f; settled = Mathf.Lerp(settled, 1f, Near(3.5f, dt)); if (DeadTime < 0.5f) settled = 0f;
			if (d > 0f || settled > 0.01f) { Rig.BodyShift += new Vector3(0f, d > 0f ? d : d * settled, 0f); Rig.Solve(); }
		}

		/// <summary>How much longer than usual a step gets at speed, and how far a leg that doesn't reach may pull the body down.</summary>
		protected float StrideMost = 1.9f, SinkMost = 0.35f;

		public Quaternion Facing => Quaternion.AngleAxis(Yaw, Vector3.up);
		public Vector3 ToWorld(Vector3 p) => At + Facing * (p * Scale);
		public Vector3 ToOwn(Vector3 w) => Quaternion.AngleAxis(-Yaw, Vector3.up) * (w - At) / Scale;
		protected static float Near(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);
		protected static float Wave(float x) => Mathf.Sin(x * 2f * Mathf.PI);
		public static float Ease(float a, float b, float x) => Smooth(a, b, x);
		protected static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
		protected float GroundAt(Vector3 w) => Ground == null ? At.y : Ground(w);
		public bool Dead => DeadTime >= 0f;
		/// <summary>The world was moved (Raft does that far out): what is remembered of it moves along.</summary>
		public virtual void Moved(Vector3 by) { lastAt += by; foreach (MonsterLeg l in legs) { l.At += by; l.From += by; } }

		/// <summary>It was put somewhere else at once: its feet stand there, it doesn't run after them.</summary>
		public virtual void Replant() { started = false; plant = true; }
		bool plant;

		public void Step(float dt)
		{
			dt = Mathf.Clamp(dt, 0.0001f, 0.1f); Time += dt; Stepped = false;
			if (!started || (At - lastAt).sqrMagnitude > 9f * Scale * Scale) Start();
			Vector3 v = (At - lastAt) / (dt * Scale); float near = Near(10f, dt);
			Velocity = Vector3.Lerp(Velocity, v, near); Vector3 flat = Velocity; flat.y = 0f; Speed = flat.magnitude;
			Turning = Mathf.Lerp(Turning, Mathf.DeltaAngle(lastYaw, Yaw) / dt, near); lastAt = At; lastYaw = Yaw;
			Rig.Rest(); Glow = 1f; LegWeight = 1f;
			if (legs.Count > 0) Lean(dt);
			Pose(dt);
			if (Act >= 0 && Act < Acts.Length && !Dead) Acts[Act].Clip.Play(Rig, ActTime);
			if (HurtTime < HurtClip.Length && !Dead) HurtClip.Play(Rig, HurtTime);
			if (Dead) DeathClip.Play(Rig, DeadTime);
			Rig.Solve();
			if (Dead && Settles) Settle(dt);
			else if (guards.Count > 0) KeepAbove();
			Trunk(dt);
			if (legs.Count > 0) { Rig.Solve(); Walk(dt); Rig.Solve(); }
			After(dt); Rig.Solve();
		}

		void Start()
		{
			started = true; lastAt = At; lastYaw = Yaw; Velocity = Vector3.zero; height = pitch = roll = 0f; sunk = 0.02f; Turning = 0f;
			foreach (MonsterLeg l in legs) { l.At = Put(ToWorld(l.Sole)); l.Up = false; l.Air = 0f; l.Weight = 1f; }
			Begin();
		}
		/// <summary>A long body that lies along the ground all its length when it is dead: needs to know the ground, in the water too.</summary>
		public virtual bool LiesAlong => false;
		protected virtual void Begin() { }
		/// <summary>The pose without the attack: breathing, walking, looking.</summary>
		protected abstract void Pose(float dt);
		/// <summary>What the legs go along with, before they are placed (a long body that follows its front).</summary>
		protected virtual void Trunk(float dt) { }
		/// <summary>What hangs or follows, once the body and legs are placed (tails, tentacles).</summary>
		protected virtual void After(float dt) { }

		Vector3 Put(Vector3 w) { w.y = GroundAt(w) + 0f; return w; }

		/// <summary>Tests: how far the standing feet are over (or, below zero, under) the ground: the lowest and the highest (-99: no feet).</summary>
		public void Soles(out float low, out float high)
		{
			low = high = -99f; bool any = false;
			foreach (MonsterLeg l in legs)
			{
				if (l.Up) continue; int j = l.Foot >= 0 ? l.Foot : l.Knee; Vector3 p = ToWorld(Rig.Point(j, l.Sole)); float d = p.y - GroundAt(p);
				if (!any) { low = high = d; any = true; } else { low = Mathf.Min(low, d); high = Mathf.Max(high, d); }
			}
		}

		/// <summary>The body's height and lean from the ground under its feet.</summary>
		void Lean(float dt)
		{
			float sum = 0f, sx = 0f, sz = 0f, xx = 0f, zz = 0f; int n = legs.Count;
			foreach (MonsterLeg l in legs)
			{
				Vector3 h = l.Sole; h.y = 0f; float y = (GroundAt(ToWorld(h)) - At.y) / Scale; y = Mathf.Clamp(y, -0.9f, 0.9f);
				sum += y; sx += y * h.x; sz += y * h.z; xx += h.x * h.x; zz += h.z * h.z;
			}
			float near = Near(9f, dt); height = Mathf.Lerp(height, sum / n, near);
			pitch = Mathf.Lerp(pitch, Mathf.Clamp(-Mathf.Atan2(sz, Mathf.Max(0.0001f, zz)) * Mathf.Rad2Deg, -32f, 32f) * TiltPart, near);
			roll = Mathf.Lerp(roll, Mathf.Clamp(Mathf.Atan2(sx, Mathf.Max(0.0001f, xx)) * Mathf.Rad2Deg, -26f, 26f) * TiltPart, near);
			// (a leg that couldn't reach the ground pulls the body down)
			float slack = 0f; foreach (MonsterLeg l in legs) if (!l.Up && l.Free < 0.01f && l.Slack < 0.3f) slack = Mathf.Max(slack, l.Slack);
			sunk = Dead ? sunk : Mathf.Clamp(slack > 0.002f ? sunk + slack * Near(20f, dt) : sunk - 0.03f * dt, 0f, SinkMost);
			Rig.BodyShift = new Vector3(0f, height - sunk, 0f); Rig.BodyTurn = Quaternion.Euler(pitch, 0f, roll);
		}

		void Walk(float dt)
		{
			Vector3 v = Velocity * Scale; v.y = 0f; float turn = Mathf.Abs(Turning) * Mathf.Deg2Rad * TurnReach, pace = Speed + turn; Pace = pace;
			float stride = StrideLength * Mathf.Clamp(0.55f + 0.45f * pace / Mathf.Max(0.01f, StrideLength * 1.4f), 0.55f, StrideMost), before = phase;
			bool going = pace > 0.12f && !Dead;
			if (going && !went) before = phase = Mathf.Floor(phase) + 0.999f; // (the first leg goes at once)
			went = going; if (going) phase += pace * dt / stride;
			float cycle = stride / Mathf.Max(0.12f, pace), air = Mathf.Clamp(cycle * SwingPart, 0.10f, 0.42f);
			Quaternion spin = Quaternion.AngleAxis(Mathf.Clamp(Turning * (cycle * 0.29f), -40f, 40f), Vector3.up);
			foreach (MonsterLeg l in legs)
			{
				Vector3 sole = l.Sole + l.Home; if (l.Carry >= 0) { sole = Rig.P[l.Carry] + Quaternion.AngleAxis(Rig.R[l.Carry].eulerAngles.y, Vector3.up) * (l.Sole - Rig.Bind[l.Carry]); sole.y = l.Sole.y; }
				if (plant && !Dead) { l.At = Put(ToWorld(sole)); l.Up = false; l.Air = 0f; }
				Vector3 home = ToWorld(sole), ahead = At + spin * (home - At) + v * (cycle * (1f - SwingPart) * 0.5f);
				if (!l.Up && !Dead)
				{
					bool due = going && Mathf.Floor(before + l.Phase) != Mathf.Floor(phase + l.Phase);
					Vector3 off = l.At - home; off.y = 0f; float far = off.magnitude / Scale;
					if (!due && !going && far > StepSlack && !AnyUp(l.Group)) due = true;
					float stance = stride * (1f - SwingPart) * 0.5f; if (!due && far > stance * 1.3f + StepSlack * 0.5f && (far > stance * 1.9f + StepSlack || !AnyUp(l.Group))) due = true; // left behind
					if (due) { l.Up = true; l.Air = 0f; l.From = l.At; }
				}
				if (l.Up)
				{
					l.Air += dt / (going ? air : 0.26f); Vector3 to = Put(going ? ahead + v * (air * Mathf.Max(0f, 1f - l.Air)) : home);
					if (l.Air >= 1f) { l.Up = false; l.At = to; Stepped = true; }
					else { float u = l.Air * l.Air * (3f - 2f * l.Air); l.At = Vector3.Lerp(l.From, to, u); l.At.y += Mathf.Sin(l.Air * Mathf.PI) * l.Lift * Scale; float floor = GroundAt(l.At); if (l.At.y < floor) l.At.y = floor; }
				}
				if (LegWeight > 0.001f) Reach(l, dt); if (LegWeight < 0.9f) l.Slack = 0f; // (in the air nothing pulls it down)
			}
			plant = false;
		}

		bool AnyUp(int not) { foreach (MonsterLeg l in legs) if (l.Up && l.Group != not) return true; return false; }

		/// <summary>Bends a leg so that its sole is where the foot stands: the knee keeps to the side it was sculpted to.</summary>
		void Reach(MonsterLeg l, float step)
		{
			int h = l.Hip, k = l.Knee, f = l.Foot; Vector3 end = f >= 0 ? Rig.Bind[f] : l.Sole, target = ToOwn(l.At); Quaternion foot = Quaternion.identity;
			if (f >= 0)
			{
				// the foot lies along the ground; on its way it hangs a little
				Vector3 a = l.At + Facing * new Vector3(0f, 0f, 0.22f * Scale), b = l.At - Facing * new Vector3(0f, 0f, 0.22f * Scale), c = l.At + Facing * new Vector3(0.2f * Scale, 0f, 0f), d = l.At - Facing * new Vector3(0.2f * Scale, 0f, 0f);
				float px = l.Up ? Mathf.Sin(l.Air * Mathf.PI) * 24f : 0f;
				foot = Quaternion.Euler(Mathf.Clamp(-Mathf.Atan2(GroundAt(a) - GroundAt(b), 0.44f * Scale) * Mathf.Rad2Deg, -35f, 35f) + px, 0f, Mathf.Clamp(Mathf.Atan2(GroundAt(c) - GroundAt(d), 0.4f * Scale) * Mathf.Rad2Deg, -30f, 30f));
				target += foot * (end - l.Sole);
			}
			Vector3 hip = Rig.P[h], a0 = Rig.Bind[k] - Rig.Bind[h], b0 = end - Rig.Bind[k]; float la = a0.magnitude, lb = b0.magnitude;
			Vector3 to = target - hip; float dist = to.magnitude, max = (la + lb) * 0.998f, min = Mathf.Abs(la - lb) * 1.02f + 0.001f; l.Slack = Mathf.Max(0f, dist - max); float len = Mathf.Clamp(dist, min, max);
			Vector3 d0 = (end - Rig.Bind[h]).normalized, p0 = (a0 - d0 * Vector3.Dot(a0, d0)); if (p0.sqrMagnitude < 1e-6f) p0 = Vector3.up; p0 = p0.normalized;
			Quaternion body = Rig.Parent[h] < 0 ? Rig.BodyTurn : Rig.R[Rig.Parent[h]]; Vector3 d1 = to / Mathf.Max(0.0001f, dist), p1 = body * p0; p1 = p1 - d1 * Vector3.Dot(p1, d1); if (p1.sqrMagnitude < 1e-5f) p1 = body * Vector3.up - d1 * Vector3.Dot(body * Vector3.up, d1); p1 = p1.normalized;
			Quaternion turn = Quaternion.LookRotation(d1, p1) * Quaternion.Inverse(Quaternion.LookRotation(d0, p0)); Vector3 axis = Vector3.Cross(d1, p1);
			float was = Mathf.Acos(Mathf.Clamp(Vector3.Dot(a0 / la, d0), -1f, 1f)), now = Mathf.Acos(Mathf.Clamp((la * la + len * len - lb * lb) / (2f * la * len), -1f, 1f));
			Quaternion r1 = Quaternion.AngleAxis((now - was) * Mathf.Rad2Deg, axis) * turn; Vector3 knee = hip + r1 * a0, tip = hip + d1 * len; Quaternion r2 = Quaternion.FromToRotation(r1 * b0, tip - knee) * r1;
			float want = (1f - l.Free) * (1f - Smooth(0.10f, 0.32f, l.Slack)); l.Weight = Mathf.MoveTowards(l.Weight, want, step * 9f); float w = LegWeight * Mathf.Min(l.Weight, 1f - l.Free); if (w < 0.999f) { r1 = Quaternion.Slerp(Rig.R[h], r1, w); r2 = Quaternion.Slerp(Rig.R[k], r2, w); if (f >= 0) foot = Quaternion.Slerp(Rig.R[f], foot, w); }
			Rig.Hold(h, r1); for (int i = h + 1; i <= k; i++) Rig.Place(i); Rig.Hold(k, r2); if (f >= 0) { for (int i = k + 1; i <= f; i++) Rig.Place(i); Rig.Hold(f, foot); }
		}

		/// <summary>Turns a head or neck towards the target, no further than it can, smoothly.</summary>
		protected sealed class Gaze { public float Yaw, Pitch; }
		protected void Look(Gaze g, float dt, float maxYaw, float maxPitch, Vector3 from, params int[] joints)
		{
			float y = 0f, p = 0f;
			if (HasTarget && !Dead)
			{
				Vector3 d = ToOwn(Target) - from; y = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; if (Mathf.Abs(y) > 130f) y = 0f;
				p = -Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z)) * Mathf.Rad2Deg;
			}
			float near = Near(5f, dt); g.Yaw = Mathf.Lerp(g.Yaw, Mathf.Clamp(y, -maxYaw, maxYaw), near); g.Pitch = Mathf.Lerp(g.Pitch, Mathf.Clamp(p, -maxPitch, maxPitch), near);
			foreach (int j in joints) Rig.Add(j, g.Pitch / joints.Length, g.Yaw / joints.Length, 0f);
		}

		/// <summary>A tail that hangs from its first joint, its end as far past the last joint as that is past the one before.</summary>
		protected Hanging Tail(float stiff, float drag, float bend, params string[] j)
		{
			Vector3 last = Rig.Bind[Rig.Find(j[j.Length - 1])], before = Rig.Bind[Rig.Find(j[j.Length - 2])]; return new Hanging(Rig, last + (last - before), j) { Stiff = stiff, Drag = drag, Bend = bend };
		}

		/// <summary>Joints that swing after the body: each keeps its length, lags behind and falls back into place.</summary>
		protected sealed class Hanging
		{
			readonly int[] j; readonly Vector3[] tip, speed; readonly Vector3 end; bool begun;
			public float Stiff = 40f, Drag = 6f, Bend = 60f; public Vector3 Pull;
			/// <param name="end">Where the last joint ends, as sculpted.</param>
			public Hanging(MonsterRig r, Vector3 end, params string[] names) { j = Array.ConvertAll(names, r.Find); tip = new Vector3[j.Length]; speed = new Vector3[j.Length]; this.end = end; }
			public void Moved(Vector3 by) { for (int i = 0; i < tip.Length; i++) tip[i] += by; }
			public void Swing(MonsterMoves m, float dt, Func<int, Vector3> push = null)
			{
				MonsterRig r = m.Rig;
				for (int i = 0; i < j.Length; i++)
				{
					int q = j[i]; r.Place(q); Quaternion rest = (r.Parent[q] < 0 ? r.BodyTurn : r.R[r.Parent[q]]) * r.Turn[q];
					Vector3 arm = (i + 1 < j.Length ? r.Bind[j[i + 1]] : end) - r.Bind[q]; float len = arm.magnitude; Vector3 want = r.P[q] + rest * arm; Vector3 ww = m.ToWorld(want);
					if (!begun || (tip[i] - ww).sqrMagnitude > 25f * m.Scale * m.Scale) { tip[i] = ww; speed[i] = Vector3.zero; }
					Vector3 force = (ww - tip[i]) * Stiff + Pull * m.Scale; if (push != null) force += push(i) * m.Scale;
					speed[i] += force * dt; speed[i] *= Mathf.Exp(-Drag * dt); tip[i] += speed[i] * dt;
					Vector3 dir = m.ToOwn(tip[i]) - r.P[q]; Vector3 aim = rest * arm; float a = Vector3.Angle(aim, dir); if (a > Bend) dir = Vector3.Slerp(aim.normalized, dir.normalized, Bend / a);
					dir = dir.normalized * len; tip[i] = m.ToWorld(r.P[q] + dir); r.Hold(q, Quaternion.FromToRotation(aim, dir) * rest);
				}
				begun = true;
			}
		}

		/// <summary>A long body that follows where its front went, like a rope pulled over the ground or through the water.</summary>
		protected sealed class Following
		{
			readonly int[] j; readonly Vector3[] at; readonly Vector3 end; bool begun; public float Bend = 34f; public float Keep = 2.5f;
			public Following(MonsterRig r, Vector3 end, params string[] names) { j = Array.ConvertAll(names, r.Find); at = new Vector3[j.Length + 1]; this.end = end; }
			public void Moved(Vector3 by) { for (int i = 0; i < at.Length; i++) at[i] += by; }
			/// <param name="height">The height over the ground a joint keeps to (own size), or none for a swimmer.</param>
			/// <param name="sway">Added to each joint, in the monster's own directions.</param>
			public void Follow(MonsterMoves m, float dt, float? height, Func<int, Vector3> sway)
			{
				MonsterRig r = m.Rig; Quaternion last = r.Parent[j[0]] < 0 ? r.BodyTurn : r.R[r.Parent[j[0]]]; Vector3 lastDir = Vector3.zero;
				for (int i = 0; i < j.Length; i++)
				{
					int q = j[i]; r.Place(q); Vector3 from = r.P[q], arm = (i + 1 < j.Length ? r.Bind[j[i + 1]] : end) - r.Bind[q]; float len = arm.magnitude; Vector3 rest = last * arm;
					if (!begun) at[i + 1] = m.ToWorld(from + rest);
					Vector3 p = m.ToOwn(at[i + 1]); p = Vector3.Lerp(p, from + rest, Near(m.Dead ? 0f : m.Speed > 0.15f ? 0.4f : Keep * 0.3f, dt)); Vector3 dir = p - from; if (dir.sqrMagnitude < 1e-6f) dir = rest;
					dir = dir.normalized * len; Vector3 tip = from + dir;
					if (height.HasValue) { tip.y = (m.GroundAt(m.ToWorld(tip)) - m.At.y) / m.Scale + height.Value; dir = (tip - from).normalized * len; }
					float a = Vector3.Angle(rest, dir); if (a > Bend) dir = Vector3.Slerp(rest.normalized, dir.normalized, Bend / a) * len;
					at[i + 1] = m.ToWorld(from + dir);
					Vector3 shown = dir + (sway == null ? Vector3.zero : last * sway(i)); shown = shown.normalized; Quaternion now = Quaternion.FromToRotation(arm, shown) ;
					// (keeps its back up: a plain turn from the sculpted direction would roll it over when it curls round)
					Vector3 f = -shown, up = Vector3.up - f * f.y; if (up.sqrMagnitude > 0.01f && arm.z < -0.5f * len) { Vector3 f0 = -arm / len, u0 = Vector3.up - f0 * f0.y; now = Quaternion.LookRotation(f, up) * Quaternion.Inverse(Quaternion.LookRotation(f0, u0)); }
					r.Hold(q, now * r.Turn[q]); last = Quaternion.FromToRotation(arm, dir); if (arm.z < -0.5f * len) { Vector3 f1 = -dir / len, u1 = Vector3.up - f1 * f1.y, f0 = -arm / len, u0 = Vector3.up - f0 * f0.y; if (u1.sqrMagnitude > 0.01f) last = Quaternion.LookRotation(f1, u1) * Quaternion.Inverse(Quaternion.LookRotation(f0, u0)); }
				}
				begun = true;
			}
		}
	}
}
