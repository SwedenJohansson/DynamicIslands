using System;
using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Where Raft's name tag (a ring with a long plate on it) sits on one of the raft's animals: the ring as wide as the animal is there, measured from its
	/// model once, and going along with the skin under it; the plate hanging from the ring's lowest point, never into the body, the legs or the floor.
	/// Only numbers, in the animal's own space (y = 0 its floor, z its nose), so that tools can check it without Raft.
	/// </summary>
	public sealed class PetTagFit
	{
		/// <summary>Raft's plate (its mesh is 0.29 long, 0.093 wide): how far it goes under its hole at size 1, and half its width.</summary>
		public const float PlateLong = 0.283f, PlateHalf = 0.047f, PlateThick = 0.009f, RopeThick = 0.011f, RaftsRope = 0.0157f;

		/// <summary>Of a kind: the ring's middle height and depth, how steep the neck stands there (degrees up from flat), the plate's size, the joint the ring
		/// stays with whatever the neck does (null: with the skin under it; "neck": it goes round that alone).</summary>
		struct Spot { public float Y, Z, Tilt, Size; public string Joint; public Spot(float y, float z, float tilt, float size, string joint = null) { Y = y; Z = z; Tilt = tilt; Size = size; Joint = joint; } }
		static readonly Dictionary<string, Spot> spots = new Dictionary<string, Spot>
		{
			{ "Dog", new Spot(0.530f, 0.274f, 50f, 0.62f) }, { "Cat", new Spot(0.299f, 0.168f, 48f, 0.40f) }, { "Rabbit", new Spot(0.156f, 0.113f, 42f, 0.27f) }, { "Duck", new Spot(0.246f, 0.136f, 67f, 0.34f) },
			{ "Parrot", new Spot(0.238f, 0.055f, 62f, 0.27f) }, { "Raccoon", new Spot(0.233f, 0.155f, 28f, 0.34f) }, { "Penguin", new Spot(0.436f, 0.001f, 85f, 0.46f) }, { "Otter", new Spot(0.168f, 0.203f, 39f, 0.34f) },
			{ "Tortoise", new Spot(0.161f, 0.216f, 34f, 0.22f, "neck") }, { "Piglet", new Spot(0.245f, 0.159f, 20f, 0.42f) }
		};
		/// <summary>Where the skin folds up under the rope in some pose (the throat of one that eats, the side a sleeper's head is turned to) the rope lies that much further out or in, at each
		/// of its 72 places in half millimetres (k = 0). Measured offline over all poses (the tool runs PetMoves and Measure); a kind that isn't here needs none.</summary>
		static readonly Dictionary<string, string> Lift = new Dictionary<string, string>
		{
			{ "Dog", "kkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkklmnoooopqrrrqqppooonmlkkk" },
			{ "Rabbit", "kkkkkkkkkkjihghhhgfghiiihgfghghghijkkkkkkkjihiijklkkkjijjjjjihhhhijkkkkk" },
			{ "Raccoon", "gggggfeeefffgggfgfffffffffffgghhgffffffffffefghhhgfffeededefggggffggffff" },
			{ "Otter", "hgfgfggggggghhggghiiiihgggggggggghghijkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkji" },
			{ "Tortoise", "klkjihgfeefgfedefgffeddeddedcdehijjklmnopppponmlkjjjjiiijkkjkkkkllmmmllk" },
			{ "Piglet", "feeefghhihgffeefefggfgghhhghhhhgfgfefggfeeefeeedefedeeeeeddeedeeffeeeefg" }
		};
		/// <summary>Those that lie with the head on or beside the paws: asleep, their plate has slid round to the free side of the neck.</summary>
		static readonly HashSet<string> Lying = new HashSet<string> { "Dog", "Cat", "Rabbit", "Raccoon", "Otter", "Piglet" };
		readonly bool slides; readonly int head;
		static readonly string[] Neck = { "hips", "chest", "neck", "neck2" }, Under = { "hips", "chest", "neck", "neck2", "fL1", "fR1", "fL2", "fR2", "fL3", "fR3", "wingL1", "wingR1", "wingL2", "wingR2" };

		static readonly Dictionary<string, PetTagFit> made = new Dictionary<string, PetTagFit>();
		/// <summary>Of a kind, measured the first time. Null: it has no place for a tag.</summary>
		public static PetTagFit Of(string kind, MonsterShape shape) { PetTagFit f; if (made.TryGetValue(kind, out f)) return f; Spot s; string lift; Lift.TryGetValue(kind, out lift); made[kind] = f = spots.TryGetValue(kind, out s) ? new PetTagFit(shape, s, Lying.Contains(kind), lift) : null; return f; }
		/// <summary>Tools: with another lift.</summary>
		internal static PetTagFit Try(string kind, MonsterShape shape, string lift) { return new PetTagFit(shape, spots[kind], Lying.Contains(kind), lift); }
		/// <summary>Tools: another place than the one in the list.</summary>
		internal static PetTagFit Try(MonsterShape m, float y, float z, float tilt, float size, string joint, bool lies) { return new PetTagFit(m, new Spot(y, z, tilt, size, joint), lies); }
		internal float Gap;
		internal static void Forget() { made.Clear(); }

		/// <summary>The ring as sculpted: its middle, its turn (z out of the ring towards the head, y up) and half its width and height, in metres.</summary>
		public readonly Vector3 Middle; public readonly Quaternion Turned; public readonly float Wide, High, Size;
		readonly int[] ringJoints; readonly float[] ringWeights; readonly Skin before, beside; readonly int shell = -1, joint; readonly Vector3 lip; sealed class Skin { public Vector3[] At; public int[] Joints; public float[] Weights; }

		PetTagFit(MonsterShape m, Spot s, bool lies, string lift = null)
		{
			slides = lies; head = Array.IndexOf(m.Joints, "head");
			float r = s.Tilt * Mathf.Deg2Rad; Vector3 axis = new Vector3(0f, Mathf.Sin(r), Mathf.Cos(r)), up = new Vector3(0f, Mathf.Cos(r), -Mathf.Sin(r)), at = new Vector3(0f, s.Y, s.Z); Size = s.Size; Turned = Quaternion.LookRotation(axis, up);
			var neck = new HashSet<int>(); foreach (string n in Neck) { int i = Array.IndexOf(m.Joints, n); if (i >= 0 && (s.Joint != "neck" || n == "neck")) neck.Add(i); } var weight = new Dictionary<int, float>(); var cut = new List<Vector2>(); var cutOf = new List<int>(); var cutShare = new List<float>();
			// (where the ring's plane cuts the skin)
			for (int t = 0; t + 2 < m.Triangles.Length; t += 3)
			{
				bool ours = true; for (int k = 0; k < 3; k++) if (!neck.Contains(m.Bones[4 * m.Triangles[t + k]])) ours = false; if (!ours) continue;
				for (int k = 0; k < 3; k++)
				{
					int ia = m.Triangles[t + k], ib = m.Triangles[t + (k + 1) % 3]; Vector3 a = m.Points[ia] - at, b = m.Points[ib] - at; float da = Vector3.Dot(a, axis), db = Vector3.Dot(b, axis); if (da > 0f == db > 0f) continue;
					Vector3 p = a + (b - a) * (da / (da - db)); cut.Add(new Vector2(p.x, Vector3.Dot(p, up))); cutOf.Add(ia); cutOf.Add(ib); cutShare.Add(da / (da - db)); foreach (int i in new[] { ia, ib }) for (int j = 0; j < 4; j++) { float w = m.Weights[4 * i + j]; if (w <= 0f) continue; float had; weight.TryGetValue(m.Bones[4 * i + j], out had); weight[m.Bones[4 * i + j]] = had + w; }
				}
			}
			float low = float.MaxValue, high = float.MinValue, wide = 0.01f; foreach (Vector2 c in cut) { low = Mathf.Min(low, c.y); high = Mathf.Max(high, c.y); wide = Mathf.Max(wide, Mathf.Abs(c.x)); } if (cut.Count == 0) { low = -0.05f; high = 0.05f; wide = 0.05f; }
			float mid = (low + high) * 0.5f, tall = Mathf.Max(0.01f, (high - low) * 0.5f), most = 1f; foreach (Vector2 c in cut) most = Mathf.Max(most, Mathf.Sqrt(c.x * c.x / (wide * wide) + (c.y - mid) * (c.y - mid) / (tall * tall)));
			// (as wide as the skin and a little into the fur: it neither floats nor sinks)
			float rope = RopeThick * RopeSize; Wide = wide * most + rope * 0.15f; High = tall * most + rope * 0.15f; Middle = at + up * mid;
			Lay(m, s, cut, cutOf, cutShare, mid, tall, at, up); if (lift != null) for (int i = 0; i < Round; i++) { float t = i * 2f * Mathf.PI / Round; loop[i] += (Vector3.right * Mathf.Cos(t) + up * Mathf.Sin(t)) * ((lift[i] - 'k') * 0.0005f); }
			if (s.Joint != null) { ringJoints = new[] { Array.IndexOf(m.Joints, s.Joint) }; ringWeights = new[] { 1f }; }
			else { ringJoints = new int[weight.Count]; ringWeights = new float[weight.Count]; float all = 0f; foreach (float w in weight.Values) all += w; int n = 0; foreach (KeyValuePair<int, float> w in weight) { ringJoints[n] = w.Key; ringWeights[n++] = w.Value / Mathf.Max(1e-6f, all); } if (n == 0) { ringJoints = new[] { 0 }; ringWeights = new[] { 1f }; } }
			// the skin the plate could go into: what lies under the ring, on the body's side of it (a neck that bends down to eat hangs before it)
			var under = new HashSet<int>(); foreach (string n in Under) { int i = Array.IndexOf(m.Joints, n); if (i >= 0) under.Add(i); } Vector3 hole = Middle - up * High; float half = PlateHalf * Size, reach = PlateLong * Size; var pick = new List<int>(); var taken = new HashSet<long>();
			for (int i = 0; i < m.Points.Length; i++)
			{
				Vector3 p = m.Points[i]; if (!under.Contains(m.Bones[4 * i]) || Mathf.Abs(p.x) > half * 1.5f + 0.02f || p.z < hole.z - reach * 0.7f || (p - hole).magnitude > reach * 1.6f + 0.02f || m.Normals[i].z < -0.35f || Vector3.Dot(p - Middle, axis) > 0.004f) continue;
				float g = Mathf.Max(0.006f, reach * 0.09f); long key = (long)(int)Mathf.Floor(p.x / g + 500f) * 1000000L + (int)Mathf.Floor(p.y / g + 500f) * 1000L + (int)Mathf.Floor(p.z / g + 500f); if (taken.Add(key)) pick.Add(i);
			}
			before = Of(m, pick); pick.Clear(); taken.Clear();
			// (and what lies beside the neck, for the plate that has slid round)
			for (int i = 0; i < m.Points.Length; i++)
			{
				Vector3 p = m.Points[i]; if (!under.Contains(m.Bones[4 * i]) || Mathf.Abs(p.x) < Wide * 0.3f && Mathf.Abs(p.x) < half || p.y > Middle.y + High) continue; bool leg = m.Joints[m.Bones[4 * i]].StartsWith("f", StringComparison.Ordinal); if (!leg && (m.Normals[i].x * p.x < 0f || Vector3.Dot(p - Middle, axis) > 0.004f)) continue; float near = float.MaxValue; for (int k = 0; k < Round; k += 4) near = Mathf.Min(near, (p - loop[k]).magnitude); if (near > reach * 1.1f && !leg) continue;
				float g = Mathf.Max(0.008f, reach * (near > reach * 1.1f ? 0.2f : 0.12f)); long key = (long)(int)Mathf.Floor(p.x / g + 500f) * 1000000L + (int)Mathf.Floor(p.y / g + 500f) * 1000L + (int)Mathf.Floor(p.z / g + 500f); if (taken.Add(key)) pick.Add(i);
			}
			beside = Of(m, pick);
			// (a neck that is pulled into a shell: the shell's front edge)
			if (s.Joint == "neck") { shell = Array.IndexOf(m.Joints, "chest"); if (shell < 0) shell = 0; joint = Array.IndexOf(m.Joints, "neck"); float ahead = float.MinValue; for (int pass = 0; pass < 2; pass++) for (int i = 0; i < m.Points.Length; i++) { string on = m.Joints[m.Bones[4 * i]]; Vector3 p = m.Points[i]; if (on != "chest" && on != "hips" || Mathf.Abs(p.x) > 0.05f) continue; if (pass == 0) ahead = Mathf.Max(ahead, p.z); else if (p.z > ahead - 0.012f && (lip.z == 0f || p.y < lip.y)) lip = p; } lip = new Vector3(0f, lip.y - 0.004f, lip.z - 0.006f); }
		}
		static Skin Of(MonsterShape m, List<int> pick)
		{
			var s = new Skin { At = new Vector3[pick.Count], Joints = new int[pick.Count * 4], Weights = new float[pick.Count * 4] }; for (int i = 0; i < pick.Count; i++) { s.At[i] = m.Points[pick[i]]; for (int j = 0; j < 4; j++) { s.Joints[4 * i + j] = m.Bones[4 * pick[i] + j]; s.Weights[4 * i + j] = m.Weights[4 * pick[i] + j]; } } return s;
		}

		#region The rope round the neck

		/// <summary>So many places round the neck (0 = its left side, a quarter on = its nape): how far the rope is from the middle there, and the joints it goes with.</summary>
		const int Round = 72; readonly float[] away = new float[Round]; readonly int[] loopJoints = new int[Round * 4]; readonly float[] loopWeights = new float[Round * 4]; readonly Vector3[] loop = new Vector3[Round];

		/// <summary>A taut rope round what the ring's plane cuts of the neck: on the fur at the nape and the sides, a little loose at the throat, and each part of it goes
		/// with the skin it lies on.</summary>
		void Lay(MonsterShape m, Spot s, List<Vector2> cut, List<int> of, List<float> share, float mid, float tall, Vector3 at, Vector3 up)
		{
			float rope = RopeThick * RopeSize; if (cut.Count < 3) { for (int i = 0; i < Round; i++) { away[i] = Wide; loopWeights[4 * i] = 1f; float t = i * 2f * Mathf.PI / Round; loop[i] = Middle + (Vector3.right * Mathf.Cos(t) + up * Mathf.Sin(t)) * Wide; } return; }
			// (its hull: the furthest skin in each direction bounds the rope there)
			var turns = new List<float>(); foreach (Vector2 p in cut) turns.Add(Mathf.Atan2(p.y - mid, p.x)); turns.Sort(); Gap = turns[0] + 2f * Mathf.PI - turns[turns.Count - 1]; for (int i = 1; i < turns.Count; i++) Gap = Mathf.Max(Gap, turns[i] - turns[i - 1]);
			var reach = new float[Round]; for (int d = 0; d < Round; d++) { float t = d * 2f * Mathf.PI / Round, c = Mathf.Cos(t), n = Mathf.Sin(t), far = float.MinValue; foreach (Vector2 p in cut) far = Mathf.Max(far, p.x * c + (p.y - mid) * n); reach[d] = Mathf.Max(0.002f, far); }
			for (int i = 0; i < Round; i++)
			{
				float r = float.MaxValue; for (int d = 0; d < Round; d++) { float c = Mathf.Cos((i - d) * 2f * Mathf.PI / Round); if (c > 0.05f) r = Mathf.Min(r, reach[d] / c); }
				float down = Mathf.Max(0f, -Mathf.Sin(i * 2f * Mathf.PI / Round)); away[i] = r + rope * 0.28f + tall * 0.05f * down * down * down;
			}
			int joint = s.Joint != null ? Array.IndexOf(m.Joints, s.Joint) : -1; var got = new Dictionary<int, float>();
			for (int i = 0; i < Round; i++)
			{
				float t = i * 2f * Mathf.PI / Round; loop[i] = Middle + (Vector3.right * Mathf.Cos(t) + up * Mathf.Sin(t)) * away[i]; if (joint >= 0) { loopJoints[4 * i] = joint; loopWeights[4 * i] = 1f; continue; }
				got.Clear(); for (int k = 0; k < cut.Count; k++)
				{
					float o = Mathf.Atan2(cut[k].y - mid, cut[k].x) - t; while (o > Mathf.PI) o -= 2f * Mathf.PI; while (o < -Mathf.PI) o += 2f * Mathf.PI; float near = Mathf.Exp(-o * o * 12f); if (near < 0.002f) continue;
					for (int e = 0; e < 2; e++) for (int j = 0; j < 4; j++) { float w = m.Weights[4 * of[2 * k + e] + j] * near * (e == 0 ? 1f - share[k] : share[k]); if (w <= 0f) continue; float had; int b = m.Bones[4 * of[2 * k + e] + j]; got.TryGetValue(b, out had); got[b] = had + w; }
				}
				Four(got, loopJoints, loopWeights, 4 * i);
			}
			Sit(m, up, joint >= 0);
		}

		/// <summary>The rope pressed on the skin itself: every place of it a little in the fur of the nearest skin (the plane's cut alone knows nothing of a cheek or a
		/// shoulder just beside it), taut over hollows of a few millimetres, and going along with just that skin.</summary>
		void Sit(MonsterShape m, Vector3 up, bool one)
		{
			float half = RopeThick * RopeSize * 0.5f, far = Mathf.Max(Wide, High) + 0.05f; var near = new List<int>(); for (int t = 0; t + 2 < m.Triangles.Length; t += 3) if ((m.Points[m.Triangles[t]] - Middle).magnitude < far && !Heads(m, t)) near.Add(t);
			Vector3 axis = Turned * Vector3.forward; var over = new float[Round]; var step = new float[Round]; var tri = new int[Round]; var at = new Vector2[Round];
			for (int turn = 0; turn < 7; turn++)
			{
				for (int i = 0; i < Round; i++)
				{
					float best = float.MaxValue, side = 1f; Vector3 c = loop[i]; foreach (int t in near)
					{
						int a = m.Triangles[t], b = m.Triangles[t + 1], d = m.Triangles[t + 2]; Vector3 on; float u, v; Nearest(c, m.Points[a], m.Points[b], m.Points[d], out on, out u, out v); float q = (c - on).sqrMagnitude; if (q >= best) continue;
						best = q; tri[i] = t; at[i] = new Vector2(u, v); side = Vector3.Dot(c - on, m.Normals[a] * (1f - u - v) + m.Normals[b] * u + m.Normals[d] * v) < 0f ? -1f : 1f;
					}
					over[i] = Mathf.Sqrt(best) * side;
				}
				if (turn == 6) break;
				for (int i = 0; i < Round; i++) { float off = half * 0.75f - over[i]; step[i] = off > 0f ? off : Mathf.Min(0f, off + 0.0010f); }
				for (int i = 0; i < Round; i++) { float even = (step[(i + Round - 1) % Round] + 2f * step[i] + step[(i + 1) % Round]) * 0.25f; away[i] = Mathf.Max(0.005f, away[i] + Mathf.Max(step[i] > 0f ? step[i] * 0.8f : -1f, even)); }
				for (int i = 0; i < Round; i++) { float t = i * 2f * Mathf.PI / Round; loop[i] = Middle + (Vector3.right * Mathf.Cos(t) + up * Mathf.Sin(t)) * away[i]; }
			}
			if (one) return; var got = new Dictionary<int, float>();
			for (int i = 0; i < Round; i++)
			{
				got.Clear(); for (int o = -3; o <= 3; o++) { int k = (i + o + Round) % Round; float w0 = 4f - Mathf.Abs(o); for (int e = 0; e < 3; e++) { int p = m.Triangles[tri[k] + e]; float share = (e == 0 ? 1f - at[k].x - at[k].y : e == 1 ? at[k].x : at[k].y) * w0; for (int j = 0; j < 4; j++) { float w = m.Weights[4 * p + j] * share; if (w <= 0f) continue; float had; got.TryGetValue(m.Bones[4 * p + j], out had); got[m.Bones[4 * p + j]] = had + w; } } }
				Four(got, loopJoints, loopWeights, 4 * i);
			}
		}

		/// <summary>A piece of the head (its cheek or ear beside the rope is not what the rope lies on).</summary>
		static bool Heads(MonsterShape m, int t)
		{
			for (int e = 0; e < 3; e++) { int p = m.Triangles[t + e]; float w = 0f; for (int j = 0; j < 4; j++) { string s = m.Joints[m.Bones[4 * p + j]]; if (s == "head" || Array.IndexOf(Under, s) < 0) w += m.Weights[4 * p + j]; } if (w > 0.6f) return true; } return false;
		}

		/// <summary>The four that count most, together 1.</summary>
		static void Four(Dictionary<int, float> got, int[] joints, float[] weights, int to)
		{
			float all = 0f; for (int j = 0; j < 4; j++) { int best = -1; float most = 0f; foreach (KeyValuePair<int, float> g in got) if (g.Value > most) { most = g.Value; best = g.Key; } joints[to + j] = best < 0 ? 0 : best; weights[to + j] = most; all += most; if (best >= 0) got.Remove(best); }
			if (all <= 0f) { weights[to] = 1f; return; } for (int j = 0; j < 4; j++) weights[to + j] /= all;
		}

		/// <summary>Raft's ring laid along that: points in the animal's own space, with their joints.</summary>
		public sealed class Rope { public Vector3[] At, Normal; public float[] Uv, Weights; public int[] Triangles, Joints; }

		/// <summary>own, normal: Raft's round ring from its middle, x to the side, y up in its plane, z out of it to the head. Its ten straight pieces are cut in four.</summary>
		public Rope Bake(Vector3[] own, Vector3[] normal, float[] uv, int[] triangles)
		{
			// (Raft's isn't quite round: the middle of its rope at each of its corners)
			var used = new List<int>(new HashSet<int>(triangles)); Func<int, float> turn = i => Mathf.Atan2(own[i].y, own[i].x); used.Sort((a, b) => turn(a).CompareTo(turn(b))); var middle = new Dictionary<int, Vector2>();
			for (int i = 0; i < used.Count; ) { int e = i + 1; while (e < used.Count && turn(used[e]) - turn(used[e - 1]) < 0.17f) e++; float r0 = float.MaxValue, r1 = 0f, z0 = float.MaxValue, z1 = float.MinValue; for (int j = i; j < e; j++) { Vector3 o = own[used[j]]; float d = Mathf.Sqrt(o.x * o.x + o.y * o.y); r0 = Mathf.Min(r0, d); r1 = Mathf.Max(r1, d); z0 = Mathf.Min(z0, o.z); z1 = Mathf.Max(z1, o.z); } for (; i < e; i++) middle[used[i]] = new Vector2((r0 + r1) * 0.5f, (z0 + z1) * 0.5f); }
			// (a point as its place round the ring, how far out and how far along it lies from the rope's middle line; so a straight piece bends when it is cut)
			var v = new List<float[]>(); var had = new Dictionary<int, int>(); var tris = new List<int>(); foreach (int i in triangles)
			{
				int n; if (!had.TryGetValue(i, out n))
				{
					had[i] = n = v.Count; float t = Mathf.Atan2(own[i].y, own[i].x), c = Mathf.Cos(t), d = Mathf.Sin(t); v.Add(new[] { t, own[i].x * c + own[i].y * d - middle[i].x, own[i].z - middle[i].y, normal[i].x * c + normal[i].y * d, normal[i].y * c - normal[i].x * d, normal[i].z, uv[2 * i], uv[2 * i + 1] });
				}
				tris.Add(n);
			}
			for (int cut = 0; cut < 2; cut++)
			{
				var half = new Dictionary<long, int>(); Func<int, int, int> between = (a, b) =>
				{
					long key = a < b ? a * 100000L + b : b * 100000L + a; int n; if (half.TryGetValue(key, out n)) return n; float[] p = v[a], q = v[b]; var o = new float[8]; for (int i = 0; i < 8; i++) o[i] = (p[i] + q[i]) * 0.5f; if (Mathf.Abs(p[0] - q[0]) > Mathf.PI) o[0] += Mathf.PI; half[key] = n = v.Count; v.Add(o); return n;
				};
				var next = new List<int>(); for (int i = 0; i + 2 < tris.Count; i += 3) { int a = tris[i], b = tris[i + 1], c = tris[i + 2], ab = between(a, b), bc = between(b, c), ca = between(c, a); next.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca }); } tris = next;
			}
			int count = v.Count; var r = new Rope { At = new Vector3[count], Normal = new Vector3[count], Uv = new float[2 * count], Joints = new int[4 * count], Weights = new float[4 * count], Triangles = tris.ToArray() }; Vector3 up = Turned * Vector3.up, axis = Turned * Vector3.forward; float k = RopeSize * RopeThick / RaftsRope; var got = new Dictionary<int, float>();
			for (int i = 0; i < count; i++)
			{
				float[] p = v[i]; float on = p[0] / (2f * Mathf.PI) * Round; on -= Mathf.Floor(on / Round) * Round; int a = (int)Mathf.Floor(on) % Round, b = (a + 1) % Round; float f = on - Mathf.Floor(on); Vector3 along = (loop[(b + 1) % Round] - loop[(a + Round - 1) % Round]).normalized, side = Vector3.Cross(along, axis).normalized;
				r.At[i] = loop[a] + (loop[b] - loop[a]) * f + side * (p[1] * k) + axis * (p[2] * k); r.Normal[i] = (side * p[3] + along * p[4] + axis * p[5]).normalized; r.Uv[2 * i] = p[6]; r.Uv[2 * i + 1] = p[7];
				got.Clear(); for (int j = 0; j < 4; j++) { float w = loopWeights[4 * a + j] * (1f - f), had1; got.TryGetValue(loopJoints[4 * a + j], out had1); got[loopJoints[4 * a + j]] = had1 + w; w = loopWeights[4 * b + j] * f; got.TryGetValue(loopJoints[4 * b + j], out had1); got[loopJoints[4 * b + j]] = had1 + w; } Four(got, r.Joints, r.Weights, 4 * i);
			}
			return r;
		}

		/// <summary>Where the rope is now at one of its places.</summary>
		Vector3 Now(MonsterRig rig, int i) { Vector3 p = Vector3.zero; for (int j = 0; j < 4; j++) { float w = loopWeights[4 * i + j]; if (w > 0f) p += rig.Point(loopJoints[4 * i + j], loop[i]) * w; } return p; }

		#endregion

		/// <summary>Checks: how the rope lies on the skin now, all round. Metres: the air under it on average and at most, and how deep it cuts in at most.</summary>
		/// <summary>How far the plate's eye is from the rope (metres, from the rope's own middle line).</summary>
		public float LoopGap(MonsterRig rig, Vector3 eye) { var l = new Vector3[Round]; for (int i = 0; i < Round; i++) l[i] = Now(rig, i); return (OnRope(l, eye) - eye).magnitude; }
		/// <summary>The rope's place nearest to a point.</summary>
		Vector3 OnRope(Vector3[] l, Vector3 p)
		{
			float near = float.MaxValue; Vector3 best = p, a = l[Round - 1]; for (int i = 0; i < Round; i++) { Vector3 b = l[i], d = b - a; float t = d.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude); Vector3 q = a + d * t; float e = (q - p).sqrMagnitude; if (e < near) { near = e; best = q; } a = b; } return best;
		}
		/// <summary>Where a point of the body is as the bones stand now.</summary>
		public static Vector3 Skinned(MonsterShape m, MonsterRig rig, int i) { Vector3 p = Vector3.zero; for (int j = 0; j < 4; j++) { float w = m.Weights[4 * i + j]; if (w > 0f) p += rig.Point(m.Bones[4 * i + j], m.Points[i]) * w; } return p; }
		public struct Lie { public float Air, MostAir, Deep, Slope; public int AirAt, DeepAt; }
		public Lie Measure(MonsterShape m, MonsterRig rig, float[] over72 = null)
		{
			int n = m.Points.Length; var p = new Vector3[n]; var q = new Vector3[n]; for (int i = 0; i < n; i++) for (int j = 0; j < 4; j++) { float w = m.Weights[4 * i + j]; if (w <= 0f) continue; int b = m.Bones[4 * i + j]; p[i] += rig.Point(b, m.Points[i]) * w; q[i] += rig.R[b] * m.Normals[i] * w; }
			// (Slope: how steep the skin goes away under the rope, 0 = along the neck, 1 = the rope stands on a shelf and looks like a loose hoop, however near it is)
			Vector3 middle = Vector3.zero, axis = Vector3.zero; for (int i = 0; i < Round; i++) middle += Now(rig, i) / Round; for (int i = 0; i < Round; i++) axis += Vector3.Cross(Now(rig, i) - middle, Now(rig, (i + 1) % Round) - middle); axis = axis.normalized;
			float half = RopeThick * RopeSize * 0.5f; var r = new Lie(); for (int i = 0; i < Round; i++)
			{
				Vector3 c = Now(rig, i), face = Vector3.up; float near = float.MaxValue, side = 1f; for (int t = 0; t + 2 < m.Triangles.Length; t += 3)
				{
					int a = m.Triangles[t], b = m.Triangles[t + 1], d = m.Triangles[t + 2]; if (Mathf.Abs(p[a].x - c.x) > 0.12f || Mathf.Abs(p[a].y - c.y) > 0.12f || Mathf.Abs(p[a].z - c.z) > 0.12f) continue; Vector3 on; float u, v; Nearest(c, p[a], p[b], p[d], out on, out u, out v); float far = (c - on).sqrMagnitude; if (far >= near) continue;
					near = far; face = q[a] * (1f - u - v) + q[b] * u + q[d] * v; side = Vector3.Dot(c - on, face) < 0f ? -1f : 1f;
				}
				float over = Mathf.Sqrt(near) * side; if (over72 != null) over72[i] = over - half; float air = Mathf.Max(0f, over - half), deep = half - over; r.Air += air / Round; r.Slope += Mathf.Abs(Vector3.Dot(face.normalized, axis)) / Round; if (air > r.MostAir) { r.MostAir = air; r.AirAt = i; } if (deep > r.Deep) { r.Deep = deep; r.DeepAt = i; }
			}
			return r;
		}
		/// <summary>The place on a triangle nearest to a point: a + u (b - a) + v (c - a).</summary>
		static void Nearest(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out Vector3 on, out float u, out float v)
		{
			Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0f && d2 <= 0f) { u = v = 0f; on = a; return; } Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0f && d4 <= d3) { u = 1f; v = 0f; on = b; return; }
			float vc = d1 * d4 - d3 * d2; if (vc <= 0f && d1 >= 0f && d3 <= 0f) { u = d1 / (d1 - d3); v = 0f; on = a + ab * u; return; } Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0f && d5 <= d6) { u = 0f; v = 1f; on = c; return; }
			float vb = d5 * d2 - d1 * d6; if (vb <= 0f && d2 >= 0f && d6 <= 0f) { v = d2 / (d2 - d6); u = 0f; on = a + ac * v; return; } float va = d3 * d6 - d5 * d4; if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) { v = (d4 - d3) / (d4 - d3 + (d5 - d6)); u = 1f - v; on = b + (c - b) * v; return; }
			float k = 1f / (va + vb + vc); u = vb * k; v = vc * k; on = a + ab * u + ac * v;
		}

		public int Watched { get { return before.At.Length + (beside != null ? beside.At.Length : 0); } }
		/// <summary>How thick the ring's rope is against Raft's (a clucker's).</summary>
		public float RopeSize { get { return Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((Size - 0.25f) / 0.40f)); } }

		/// <summary>One animal's tag now.</summary>
		public sealed class Hang
		{
			public Vector3 RingAt, PlateAt; public Quaternion RingTurn = Quaternion.identity, PlateTurn = Quaternion.identity;
			/// <summary>How far the plate stands out from hanging straight down, degrees.</summary>
			public float Out, InShell; bool begun, blocked; float look, turnTo, turnNow; Vector3[] now; float aside, way = 1f, to = 1f;

			/// <summary>free: it is held in the air, there is no floor under it; lies: it is asleep.</summary>
			public void Step(PetTagFit f, MonsterRig rig, float dt, bool free, bool lies)
			{
				Vector3 at = Vector3.zero; float x = 0f, y = 0f, z = 0f, w = 0f; Quaternion first = rig.R[f.ringJoints[0]];
				for (int i = 0; i < f.ringJoints.Length; i++) { int j = f.ringJoints[i]; float k = f.ringWeights[i]; at += rig.Point(j, f.Middle) * k; Quaternion q = rig.R[j]; if (Quaternion.Dot(first, q) < 0f) k = -k; x += q.x * k; y += q.y * k; z += q.z * k; w += q.w * k; }
				float l = Mathf.Sqrt(x * x + y * y + z * z + w * w); Quaternion turn = l < 1e-4f ? first : new Quaternion(x / l, y / l, z / l, w / l); RingAt = at; RingTurn = turn * f.Turned;
				Vector3 front = turn * Vector3.forward; front.y = 0f; front = front.sqrMagnitude < 1e-4f ? Vector3.forward : front.normalized; Vector3 pull = Vector3.down + front * 0.55f; if (now == null) now = new Vector3[Round];
				float most = float.MinValue, all = 0f, soft = 0.004f + 0.03f * f.High, size = f.Size, length = PlateLong * size; Vector3 mid = Vector3.zero; for (int i = 0; i < Round; i++) { now[i] = f.Now(rig, i); mid += now[i] / Round; most = Mathf.Max(most, Vector3.Dot(now[i], pull)); }
				// the rope's lowest place, on the breast's side (of several as low the middle, so that it doesn't jump from one to the next)
				Vector3 hole = Vector3.zero; for (int i = 0; i < Round; i++) { float k = (most - Vector3.Dot(now[i], pull)) / soft; if (k > 6f) continue; k = Mathf.Exp(-k); hole += now[i] * k; all += k; } hole = hole / all;
				float need = Need(f, rig, ref hole, front, free);
				// no room there (it would stand out on the floor or on the legs), or the head lies on it: it has slid round to the free side of the neck, to where it hangs at its full length, against the body
				blocked = blocked ? need > 18f : need > 32f; bool round = f.beside != null && (blocked || lies && f.slides);
				if (f.beside != null && (round || aside > 0f))
				{
					Vector3 right = Vector3.Cross(Vector3.up, front); float turned = f.head >= 0 ? Vector3.Dot(rig.P[f.head] - at, right) : 0f; if (Mathf.Abs(turned) > f.Wide * 0.2f) to = turned > 0f ? -1f : 1f; way = !begun || aside <= 0f ? to : Mathf.Clamp(way + (to - way) * Mathf.Clamp01(dt * 3f), -1f, 1f); aside = !begun ? (round ? 1f : 0f) : Mathf.Clamp01(aside + (round ? dt : -dt) * 1.4f); float s = aside * aside * (3f - 2f * aside);
					Vector3 there = Vector3.zero; float top = 0f, wide = 0.001f; for (int i = 0; i < Round; i++) { float o = Vector3.Dot(now[i] - mid, right) * way; wide = Mathf.Max(wide, o); } for (int i = 0; i < Round; i++) if (Vector3.Dot(now[i] - mid, right) * way > wide * 0.72f) top = Mathf.Max(top, now[i].y);
					float high = free ? mid.y : Mathf.Min(length + 0.012f, top), sum = 0f; for (int i = 0; i < Round; i++) { float o = Vector3.Dot(now[i] - mid, right) * way / wide; if (o < 0.3f) continue; float d = Mathf.Abs(now[i].y - high) / soft + (1f - o) * 1.2f; if (d > 9f) continue; float k = Mathf.Exp(-d); there += now[i] * k; sum += k; }
					if (sum > 0f)
					{
						// (which way it faces, and how high on the rope: where it lies closest to the body; looked for a few times a second)
						there = there / sum; Vector3 off = there - mid; off.y = 0f; Vector3 sideways = off.sqrMagnitude < 1e-6f ? right * way : (off.normalized + right * way).normalized;
						if (!begun || (look -= dt) <= 0f)
						{
							look = 0.3f; float least = float.MaxValue, best = turnTo; for (int q = 0; q <= 5; q++) { float u = q * 0.18f - 0.36f; Vector3 h0 = there; float a = Need(f, rig, ref h0, Facing(front, sideways, u), free) + (Mathf.Abs(u - turnTo) < 0.01f ? -4f : 0f) + Mathf.Abs(u) * 6f; if (a < least) { least = a; best = u; } } turnTo = best;
						}
						turnNow = !begun || aside <= 0.05f ? turnTo : Mathf.Lerp(turnNow, turnTo, 1f - Mathf.Exp(-dt * 5f)); sideways = Facing(front, sideways, turnNow);
						float need2 = Need(f, rig, ref there, sideways, free); hole += (there - hole) * s; front = (front + (sideways - front) * s).normalized; need += (need2 - need) * s;
					}
				}
				// its eye is on the rope, always (on its way round it goes along it)
				hole = f.OnRope(now, hole);
				// (the neck pulled in, the ring out of sight in the shell: it hangs out under the shell's lip)
				if (f.shell >= 0)
				{
					InShell = 0f; float s = Mathf.Clamp01((Vector3.Dot(rig.Bind[f.joint] - rig.Bind[f.shell], Vector3.forward) - Vector3.Dot(Quaternion.Inverse(rig.R[f.shell]) * (rig.P[f.joint] - rig.P[f.shell]), Vector3.forward) - 0.012f) / 0.03f); s = s * s * (3f - 2f * s);
					if (s > 0f) { InShell = s; Vector3 ahead = rig.R[f.shell] * Vector3.forward, eye = rig.Point(f.shell, f.lip); ahead.y = 0f; ahead = ahead.normalized; float need2 = Need(f, rig, ref eye, ahead, free); hole += (eye - hole) * s; front = (front + (ahead - front) * s).normalized; need += (need2 - need) * s; }
				}
				need = Mathf.Min(need, 90f); Out = !begun ? need : Mathf.Lerp(Out, need, 1f - Mathf.Exp(-dt * (need > Out ? 22f : 7f))); begun = true; PlateAt = hole; PlateTurn = Quaternion.LookRotation(front, Vector3.up) * Quaternion.Euler(-Out, 0f, 0f);
			}

			static Vector3 Facing(Vector3 front, Vector3 side, float forward) { Vector3 v = side + front * (forward * 1.2f); v.y = 0f; return v.normalized; }

			/// <summary>How far the plate must stand out from hanging straight down at this place to go into neither the skin nor the floor.</summary>
			static float Need(PetTagFit f, MonsterRig rig, ref Vector3 hole, Vector3 front, bool free)
			{
				float size = f.Size, length = PlateLong * size, half = PlateHalf * size, off = PlateThick * size * 0.5f + 0.0045f, need = 0f; Vector3 side = Vector3.Cross(Vector3.up, front);
				for (int one = 0; one < 2; one++) { Skin skin = one == 0 ? f.before : f.beside; for (int i = 0; i < skin.At.Length; i++)
				{
					Vector3 p = Vector3.zero; for (int j = 0; j < 4; j++) { float k = skin.Weights[4 * i + j]; if (k > 0f) p += rig.Point(skin.Joints[4 * i + j], skin.At[i]) * k; }
					p -= hole; if (Mathf.Abs(Vector3.Dot(p, side)) > half + 0.002f) continue; float ahead = Vector3.Dot(p, front), under = -p.y, far = Mathf.Sqrt(ahead * ahead + under * under); if (far < length * 0.12f || far > length + 0.004f) continue;
					float angle = Mathf.Atan2(ahead, under) * Mathf.Rad2Deg + Mathf.Asin(Mathf.Clamp01(off / far)) * Mathf.Rad2Deg; if (angle > need && angle < 125f) need = angle;
				} }
				if (!free) { float high = hole.y - PlateThick * size * 0.5f - 0.002f; if (high < length) need = Mathf.Max(need, Mathf.Acos(Mathf.Clamp(high / length, 0f, 1f)) * Mathf.Rad2Deg); if (high < 0f) hole.y -= high; } return need;
			}
		}
	}
}
