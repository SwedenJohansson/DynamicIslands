using System;
using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The kraken's own shapes and skins (Kraken): smooth arms with two rows of suckers, claws and a barbed club at the tip,
	/// and the head that watches the raft from the sea. Plain arithmetic, no calls into Unity's engine (as UpgradePartsMesh):
	/// it runs on another thread while the game goes on, and outside Raft, where the shapes were designed.
	/// </summary>
	public static class KrakenMesh
	{
		public const int Skin = 0, Suckers = 1, Claws = 2;

		static float Cos(double a) { return (float)Math.Cos(a); }
		static float Sin(double a) { return (float)Math.Sin(a); }
		static float Clamp01(float x) { return x < 0f ? 0f : x > 1f ? 1f : x; }
		static float Step(float a, float b, float x) { x = Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
		static float Mix(float a, float b, float k) { return a + (b - a) * k; }
		static Vector3 Unit(Vector3 v)
		{
			float l = (float)Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
			return l < 1e-9f ? new Vector3(0f, 1f, 0f) : new Vector3(v.x / l, v.y / l, v.z / l);
		}

		#region Arms

		/// <summary>An arm's thickness at t (metres, for a thickness of 1); surface = the t where it comes out of the water.</summary>
		public static float Radius(float t, float surface)
		{
			return t < surface ? Mix(1.2f, 0.88f, Clamp01(t / surface)) : Mix(0.88f, 0.06f, (float)Math.Pow(Clamp01((t - surface) / (1f - surface)), 0.85));
		}

		/// <summary>
		/// One arm, straightened out: every vertex follows one place along the arm (a ring of its skin, a sucker, a claw), so
		/// bending it is one small sum per vertex. x = along the arm, y = towards the inside of its curl (the suckers' side),
		/// z = sideways.
		/// </summary>
		public class Arm
		{
			/// <summary>The places vertices follow, 0..1 along the arm; the first Rings of them are its skin's rings, evenly spaced.</summary>
			public readonly List<float> At = new List<float>();
			public int Rings;
			public readonly List<int> Follows = new List<int>();
			public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>();
			public readonly List<Vector2> Uv = new List<Vector2>();
			public readonly List<int>[] Tris = { new List<int>(), new List<int>(), new List<int>() };
			/// <summary>The bent arm (Pose).</summary>
			public Vector3[] V, Normals;
			Vector3[] fp, ft, fi, fs;
			int[] follows; Vector3[] p, n; float[] at;

			/// <summary>rings - 1 = the curve's steps; sides round it; radius(t) in metres; length in metres; suckers from
			/// t = from on (cup corners each, none smaller than least); club = a wide barbed end.</summary>
			public Arm(int rings, int sides, Func<float, float> radius, float length, float from, bool club, int cup, float least)
			{
				Rings = rings;
				for (int i = 0; i < rings; i++) At.Add(i / (float)(rings - 1));
				// ---- the skin
				var pos = new Vector3[rings, sides + 1];
				for (int i = 0; i < rings; i++)
					for (int k = 0; k <= sides; k++) pos[i, k] = Surface(At[i], 2.0 * Math.PI * k / sides, radius, length, club, i == rings - 1);
				for (int i = 0; i < rings; i++)
					for (int k = 0; k <= sides; k++)
					{
						Vector3 along = pos[Math.Min(i + 1, rings - 1), k] - pos[Math.Max(i - 1, 0), k];
						along.x += (Math.Min(i + 1, rings - 1) - Math.Max(i - 1, 0)) * length / (rings - 1);
						Vector3 round = pos[i, k == sides ? 1 : k + 1] - pos[i, k == 0 ? sides - 1 : k - 1];
						Vector3 nor = Vector3.Cross(along, round);
						if (nor.sqrMagnitude < 1e-12f) nor = new Vector3(1f, 0f, 0f);
						if (nor.y * pos[i, k].y + nor.z * pos[i, k].z < 0f) nor = -nor;
						Add(i, pos[i, k], Unit(nor), new Vector2(k / (float)sides, At[i] * length / 4f));
					}
				for (int i = 0; i + 1 < rings; i++)
					for (int k = 0; k < sides; k++)
					{
						int a = i * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1;
						Tris[Skin].AddRange(new[] { a, d, c, a, b, d });
					}
				// ---- two rows of suckers on the inside, smaller towards the tip
				for (float t = from; t < 0.985f;)
				{
					float r = radius(t), w = Width(t, club);
					float s = Math.Max(least, r * 0.31f) * (w > 1.05f ? 1.2f : 1f);
					for (int side = -1; side <= 1; side += 2)
						Cup(t + (side > 0 ? 0.5f * s / length : 0f), side * (w > 1.05f ? 0.62 : 0.5), s, cup, radius, length, club);
					t += 2.5f * s / length;
				}
				// ---- claws: down the middle of the outer arm, and round the edge of the club
				for (float t = club ? 0.56f : 0.66f; t < (club ? 0.84f : 0.94f); t += Math.Max(0.03f, 2.2f * radius(t) / length))
					Claw(t, 0.0, Math.Max(0.16f, radius(t) * 0.8f), radius, length, club, true);
				if (club)
					for (int k = 0; k < 5; k++)
						for (int side = -1; side <= 1; side += 2)
							Claw(0.86f + 0.027f * k, side * 1.32, 0.34f - 0.035f * k, radius, length, true, false);
				follows = Follows.ToArray(); p = P.ToArray(); n = N.ToArray(); at = At.ToArray();
				V = new Vector3[p.Length]; Normals = new Vector3[p.Length];
				fp = new Vector3[at.Length]; ft = new Vector3[at.Length]; fi = new Vector3[at.Length]; fs = new Vector3[at.Length];
			}

			static float Width(float t, bool club)
			{
				if (!club || t < 0.82f) return 1f;
				float s = (t - 0.82f) / 0.18f;
				return 1f + 2.3f * (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1f, s * 0.93f + 0.02f)), 0.8);
			}

			/// <summary>The skin at t, a radians round from the inside: flatter there, wrinkled on its back.</summary>
			static Vector3 Surface(float t, double a, Func<float, float> radius, float length, bool club, bool tip)
			{
				if (tip) return Vector3.zero;
				float r = radius(t), c = Cos(a), s = Sin(a), w = Width(t, club);
				float back = 0.5f - 0.5f * c;
				float wrinkle = 1f + 0.035f * Sin(t * length * 2.0 * Math.PI / 0.62 + 1.4 * Math.Sin(2.0 * a)) * back + 0.05f * back * back * back;
				return new Vector3(0f, (c > 0f ? c * 0.76f : c) * r * (1f + 0.35f * (w - 1f) / 2.3f) * wrinkle, s * 1.05f * r * w * wrinkle);
			}

			int Add(int follow, Vector3 v, Vector3 nor, Vector2 uv) { Follows.Add(follow); P.Add(v); N.Add(nor); Uv.Add(uv); return P.Count - 1; }

			/// <summary>A place on the inside of the skin at t, side * a radians off its middle, and the way it looks.</summary>
			int Place(float t, double a, Func<float, float> radius, float length, bool club, out Vector3 at, out Vector3 looks)
			{
				t = Math.Min(t, 0.995f);
				at = Surface(t, a, radius, length, club, false);
				Vector3 q = Surface(t, a + 0.05, radius, length, club, false) - at;
				looks = Unit(new Vector3(0f, q.z, -q.y));
				if (looks.y * at.y + looks.z * at.z < 0f) looks = -looks;
				At.Add(t);
				return At.Count - 1;
			}

			static readonly float[] CupR = { 1.02f, 1.04f, 0.72f, 0f }, CupH = { -0.15f, 0.42f, 0.42f, 0.05f }, CupV = { 0.02f, 0.32f, 0.52f, 0.98f };

			void Cup(float t, double a, float r, int n, Func<float, float> radius, float length, bool club)
			{
				Vector3 at, up;
				int f = Place(t, a, radius, length, club, out at, out up);
				Vector3 x = new Vector3(1f, 0f, 0f), y = Unit(Vector3.Cross(up, x));
				int first = P.Count, m = CupR.Length;
				for (int j = 0; j < m; j++)
					for (int k = 0; k <= n; k++)
					{
						double q = 2.0 * Math.PI * k / n;
						Vector3 o = x * Cos(q) + y * Sin(q);
						float dr = CupR[Math.Min(j + 1, m - 1)] - CupR[Math.Max(j - 1, 0)], dh = CupH[Math.Min(j + 1, m - 1)] - CupH[Math.Max(j - 1, 0)];
						Add(f, at + o * (CupR[j] * r) + up * (CupH[j] * r), Unit(o * dh - up * dr), new Vector2(k / (float)n, CupV[j]));
					}
				Grid(Tris[Suckers], first, m, n + 1, up);
			}

			/// <summary>A curved claw that points out of the skin and back towards the arm's root.</summary>
			void Claw(float t, double a, float len, Func<float, float> radius, float length, bool club, bool back)
			{
				Vector3 at, up;
				int f = Place(t, a, radius, length, club, out at, out up);
				Vector3 to = back ? new Vector3(-1f, 0f, 0f) : Unit(new Vector3(-0.45f, 0.9f, 0f));
				Horn(this, f, at - up * (len * 0.06f), up, to, len * 0.17f, len, 75f, 4, 5);
			}

			internal static void Horn(Arm m, int f, Vector3 at, Vector3 up, Vector3 to, float r, float len, float bend, int rows, int n)
			{
				var v = new List<Vector3>(); var nor = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
				KrakenMesh.Horn(v, nor, uv, tr, at, up, to, r, len, bend, rows, n);
				int first = m.P.Count;
				for (int i = 0; i < v.Count; i++) m.Add(f, v[i], nor[i], uv[i]);
				foreach (int i in tr) m.Tris[Claws].Add(first + i);
			}

			void Grid(List<int> tris, int first, int rows, int cols, Vector3 outside)
			{
				for (int j = 0; j + 1 < rows; j++)
					for (int k = 0; k + 1 < cols; k++) KrakenMesh.Quad(tris, P, N, first + j * cols + k, first + j * cols + k + 1, first + (j + 1) * cols + k + 1, first + (j + 1) * cols + k);
			}

			/// <summary>
			/// Bends the arm along pts (Rings points, evenly spaced in t), its suckers turned to "inside" at the root and carried
			/// round every bend from there without twisting. The result is in V and Normals. thick: how thick it is.
			/// </summary>
			public void Pose(Vector3[] pts, Vector3 inside, float thick)
			{
				int last = Rings - 1;
				Vector3 keep = inside;
				for (int i = 0; i <= last; i++)
				{
					Vector3 t = Unit(pts[Math.Min(i + 1, last)] - pts[Math.Max(i - 1, 0)]);
					keep = Unit(keep - t * Vector3.Dot(keep, t));
					fp[i] = pts[i]; ft[i] = t; fi[i] = keep; fs[i] = Vector3.Cross(t, keep);
				}
				for (int i = Rings; i < at.Length; i++)
				{
					float f = at[i] * last; int a = Math.Min((int)f, last - 1); float k = f - a;
					fp[i] = fp[a] + (fp[a + 1] - fp[a]) * k; ft[i] = Unit(ft[a] + (ft[a + 1] - ft[a]) * k);
					Vector3 q = fi[a] + (fi[a + 1] - fi[a]) * k;
					fi[i] = Unit(q - ft[i] * Vector3.Dot(q, ft[i])); fs[i] = Vector3.Cross(ft[i], fi[i]);
				}
				for (int i = 0; i < p.Length; i++)
				{
					int f = follows[i];
					Vector3 o = fp[f], t = ft[f], u = fi[f], s = fs[f], q = p[i], m = n[i];
					float x = q.x * thick, y = q.y * thick, z = q.z * thick;
					V[i] = new Vector3(o.x + t.x * x + u.x * y + s.x * z, o.y + t.y * x + u.y * y + s.y * z, o.z + t.z * x + u.z * y + s.z * z);
					Normals[i] = new Vector3(t.x * m.x + u.x * m.y + s.x * m.z, t.y * m.x + u.y * m.y + s.y * m.z, t.z * m.x + u.z * m.y + s.z * m.z);
				}
			}
		}

		/// <summary>A curved, pointed horn from "at" along "up", bending over towards "to".</summary>
		static void Horn(List<Vector3> v, List<Vector3> nor, List<Vector2> uv, List<int> tris, Vector3 at, Vector3 up, Vector3 to, float r, float len, float bend, int rows, int n)
		{
			to = Unit(to - up * Vector3.Dot(to, up));
			Vector3 side = Vector3.Cross(up, to), c = at;
			int first = v.Count;
			for (int j = 0; j <= rows; j++)
			{
				float k = j / (float)rows; double b = bend * k * Math.PI / 180.0;
				Vector3 d = up * Cos(b) + to * Sin(b), e = to * Cos(b) - up * Sin(b);
				if (j > 0) c += d * (len / rows);
				float q = r * (float)Math.Pow(1f - k, 0.75);
				for (int i = 0; i <= n; i++)
				{
					double a = 2.0 * Math.PI * i / n;
					Vector3 o = e * Cos(a) + side * Sin(a);
					v.Add(c + o * q); nor.Add(Unit(o + d * (r / len))); uv.Add(new Vector2(i / (float)n, k));
				}
			}
			for (int j = 0; j < rows; j++)
				for (int i = 0; i < n; i++) Quad(tris, v, nor, first + j * (n + 1) + i, first + j * (n + 1) + i + 1, first + (j + 1) * (n + 1) + i + 1, first + (j + 1) * (n + 1) + i);
		}

		/// <summary>Four corners as two triangles that face the way their normals look (Unity: clockwise from outside).</summary>
		static void Quad(List<int> tris, List<Vector3> v, List<Vector3> n, int a, int b, int c, int d)
		{
			Vector3 q = Vector3.Cross(v[c] - v[a], v[d] - v[b]);
			bool flip = Vector3.Dot(q, n[a] + n[b] + n[c] + n[d]) < 0f;
			tris.Add(a); tris.Add(flip ? c : b); tris.Add(flip ? b : c);
			tris.Add(a); tris.Add(flip ? d : c); tris.Add(flip ? c : d);
		}

		#endregion

		#region The head

		/// <summary>The head's mesh: +z looks at the raft, y = 0 is the sea. Eyes are balls of their own (they move).</summary>
		public class Head
		{
			public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
			public readonly List<Vector2> Uv = new List<Vector2>();
			/// <summary>Skin (its own painted texture), then the horns.</summary>
			public readonly List<int>[] Tris = { new List<int>(), new List<int>() };
			public const int Tex = 256;
		}

		/// <summary>Where the eyes sit (the other one at -x) and how big they are.</summary>
		public static readonly Vector3 EyeAt = new Vector3(1.6f, 1.88f, 1.42f);
		public const float EyeRadius = 0.56f;
		static readonly Vector3 Middle = new Vector3(0f, 1.3f, -0.5f);
		const int Round = 104, Up = 60;

		static float Ball(Vector3 p, float cx, float cy, float cz, float rx, float ry, float rz)
		{
			float x = (p.x - cx) / rx, y = (p.y - cy) / ry, z = (p.z - cz) / rz, k = (float)Math.Sqrt(x * x + y * y + z * z);
			float m = Math.Min(rx, Math.Min(ry, rz));
			if (k < 1e-4f) return -m;
			// (the distance to an ellipsoid, near enough close to it)
			float gx = x / rx, gy = y / ry, gz = z / rz, g = (float)Math.Sqrt(gx * gx + gy * gy + gz * gz);
			return k * (k - 1f) / g;
		}

		static float Rod(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
		{
			Vector3 ab = b - a, ap = p - a;
			float k = Clamp01(Vector3.Dot(ap, ab) / Vector3.Dot(ab, ab));
			return (ap - ab * k).magnitude - Mix(ra, rb, k);
		}

		static float Join(float a, float b, float k) { float h = Clamp01(0.5f + 0.5f * (b - a) / k); return Mix(b, a, h) - k * h * (1f - h); }

		/// <summary>How far a point is outside the head (less than 0: inside).</summary>
		static float Shape(Vector3 p)
		{
			p.x = Math.Abs(p.x);
			// the bag behind and above the eyes, leaning back
			double tilt = 0.5;
			float y = p.y - 3.1f, z = p.z + 2.3f;
			float d = Ball(new Vector3(p.x, y * Cos(tilt) + z * Sin(tilt), z * Cos(tilt) - y * Sin(tilt)), 0f, 0f, 0f, 2.35f, 2.05f, 3.3f);
			// folds along the bag
			d += 0.05f * Sin(p.x * 5.2) * Step(-0.6f, -2.2f, p.z);
			d = Join(d, Ball(p, 0f, 0.7f, 0.2f, 2.15f, 1.75f, 1.75f), 0.9f);
			// eye sockets and the heavy brows over them, low in the middle: it is angry
			d = Join(d, Ball(p, 1.45f, 1.85f, 1.0f, 0.95f, 0.9f, 0.9f), 0.45f);
			d = Join(d, Rod(p, new Vector3(0.62f, 2.02f, 2.0f), new Vector3(2.25f, 2.95f, 1.15f), 0.27f, 0.38f), 0.28f);
			// three folds down its front, and the roots of its arms
			d += 0.045f * Cos(p.x * 7.5) * Step(0.9f, 1.7f, p.z) * Step(-0.2f, 0.6f, p.y) * (1f - Step(0.7f, 1.0f, p.x));
			d = Join(d, Rod(p, new Vector3(0.7f, 0.1f, 1.5f), new Vector3(1.5f, -2.2f, 3.1f), 0.75f, 0.6f), 0.5f);
			d = Join(d, Rod(p, new Vector3(1.4f, 0.1f, 0.6f), new Vector3(3.3f, -2.2f, 1.4f), 0.75f, 0.6f), 0.5f);
			d = Join(d, Rod(p, new Vector3(1.4f, 0.0f, -0.6f), new Vector3(3.2f, -2.2f, -1.6f), 0.75f, 0.6f), 0.5f);
			// the hollow the eye lies in
			d = -Join(-d, Ball(p, EyeAt.x + 0.12f, EyeAt.y, EyeAt.z + 0.3f, 0.62f, 0.5f, 0.6f), 0.15f);
			return d;
		}

		static Vector3 Slope(Vector3 p, float e)
		{
			return Unit(new Vector3(
				Shape(new Vector3(p.x + e, p.y, p.z)) - Shape(new Vector3(p.x - e, p.y, p.z)),
				Shape(new Vector3(p.x, p.y + e, p.z)) - Shape(new Vector3(p.x, p.y - e, p.z)),
				Shape(new Vector3(p.x, p.y, p.z + e)) - Shape(new Vector3(p.x, p.y, p.z - e))));
		}

		/// <summary>The outermost point of the head from its middle along d.</summary>
		static Vector3 Skinned(Vector3 d)
		{
			float r = 9f, near = 0f;
			for (int i = 0; i < 60; i++) { float s = Shape(Middle + d * r); if (s < 0.004f) { near = r; break; } r -= s * 0.85f; if (r < 0.2f) break; }
			return Middle + d * (near > 0f ? near : Math.Max(r, 0.2f));
		}

		/// <summary>Half a ball of radius 1 round +z, for an eye or a lid; its picture is laid on it from the front.</summary>
		public static void HalfBall(int round, int rows, List<Vector3> v, List<Vector2> uv, List<int> tris)
		{
			for (int j = 0; j <= rows; j++)
				for (int i = 0; i <= round; i++)
				{
					double e = 0.5 * Math.PI * j / rows, a = 2.0 * Math.PI * i / round;
					Vector3 d = new Vector3(Cos(a) * Sin(e), Sin(a) * Sin(e), Cos(e));
					v.Add(d); uv.Add(new Vector2(0.5f + 0.49f * d.x, 0.5f + 0.49f * d.y));
				}
			for (int j = 0; j < rows; j++)
				for (int i = 0; i < round; i++) { int o = j * (round + 1) + i; Quad(tris, v, v, o, o + 1, o + round + 2, o + round + 1); }
		}

		static Vector3 Way(float u, float v) { double a = 2.0 * Math.PI * u, e = Math.PI * (v - 0.5); return new Vector3(Cos(e) * Sin(a), Sin(e), Cos(e) * Cos(a)); }

		public static Head MakeHead()
		{
			var h = new Head();
			for (int j = 0; j <= Up; j++)
				for (int i = 0; i <= Round; i++)
				{
					float u = i / (float)Round, v = j / (float)Up;
					Vector3 p = Skinned(Way(u, v));
					h.V.Add(p); h.N.Add(Slope(p, 0.03f)); h.Uv.Add(new Vector2(u, v));
				}
			for (int j = 0; j < Up; j++)
				for (int i = 0; i < Round; i++)
				{
					int a = j * (Round + 1) + i;
					Quad(h.Tris[0], h.V, h.N, a, a + 1, a + Round + 2, a + Round + 1);
				}
			// horns: over the brows, and in two rows back over the bag
			Action<Vector3, float, float> horn = (d, len, thick) =>
			{
				foreach (float s in new[] { -1f, 1f })
				{
					Vector3 p = Skinned(Unit(new Vector3(d.x * s, d.y, d.z))), n = Slope(p, 0.1f);
					Horn(h.V, h.N, h.Uv, h.Tris[1], p - n * (thick * 0.9f), n, new Vector3(0f, 0.35f, -1f), thick, len, 55f, 7, 8);
				}
			};
			horn(new Vector3(0.42f, 0.55f, 0.95f), 0.55f, 0.13f);
			horn(new Vector3(0.72f, 0.66f, 0.78f), 0.8f, 0.17f);
			horn(new Vector3(0.98f, 0.72f, 0.5f), 0.95f, 0.18f);
			horn(new Vector3(0.34f, 1.05f, 0.3f), 0.6f, 0.15f);
			horn(new Vector3(0.36f, 1.1f, -0.25f), 0.7f, 0.16f);
			horn(new Vector3(0.36f, 0.95f, -0.75f), 0.6f, 0.15f);
			return h;
		}

		#endregion

		#region Skins

		/// <summary>The three colourings (Kraken.Colouring): its back, dark spots, pale inside, suckers.</summary>
		static readonly Vector3[][] Palette =
		{
			new[] { new Vector3(0.42f, 0.13f, 0.25f), new Vector3(0.15f, 0.05f, 0.14f), new Vector3(0.80f, 0.52f, 0.50f), new Vector3(0.93f, 0.72f, 0.66f) },
			new[] { new Vector3(0.24f, 0.37f, 0.20f), new Vector3(0.07f, 0.14f, 0.10f), new Vector3(0.70f, 0.72f, 0.47f), new Vector3(0.86f, 0.88f, 0.64f) },
			new[] { new Vector3(0.16f, 0.27f, 0.45f), new Vector3(0.05f, 0.09f, 0.22f), new Vector3(0.58f, 0.68f, 0.76f), new Vector3(0.78f, 0.87f, 0.92f) },
		};

		static uint Hash(int x, int y, int z) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16); } }
		static float Rnd(int x, int y, int z) { return (Hash(x, y, z) & 0xFFFFFF) / 16777216f; }
		static int Wrap(int a, int n) { if (n <= 0) return a; a %= n; return a < 0 ? a + n : a; }

		/// <summary>Soft noise, 0..1; repeats every wx, wy cells (0 = never).</summary>
		static float Noise(float x, float y, float z, int wx, int wy)
		{
			int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y), zi = (int)Math.Floor(z);
			float fx = x - xi, fy = y - yi, fz = z - zi, r = 0f;
			fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
			for (int k = 0; k < 8; k++)
				r += Rnd(Wrap(xi + (k & 1), wx), Wrap(yi + ((k >> 1) & 1), wy), zi + (k >> 2)) * ((k & 1) == 0 ? 1f - fx : fx) * ((k & 2) == 0 ? 1f - fy : fy) * ((k & 4) == 0 ? 1f - fz : fz);
			return r;
		}

		/// <summary>How far the nearest of the scattered spots is (cells of size 1), 0..~1.</summary>
		static float Spots(float x, float y, float z, int wx, int wy, bool flat)
		{
			int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y), zi = (int)Math.Floor(z);
			float best = 9f;
			for (int c = flat ? 0 : -1; c <= (flat ? 0 : 1); c++)
				for (int b = -1; b <= 1; b++)
					for (int a = -1; a <= 1; a++)
					{
						int cx = xi + a, cy = yi + b, cz = zi + c, qx = Wrap(cx, wx), qy = Wrap(cy, wy);
						float dx = cx + 0.15f + 0.7f * Rnd(qx, qy, cz * 7 + 1) - x, dy = cy + 0.15f + 0.7f * Rnd(qx, qy, cz * 7 + 2) - y, dz = flat ? 0f : cz + 0.15f + 0.7f * Rnd(qx, qy, cz * 7 + 3) - z;
						best = Math.Min(best, dx * dx + dy * dy + dz * dz);
					}
			return (float)Math.Sqrt(best);
		}

		static Color32 Rgb(Vector3 c) { return new Color32((byte)(255f * Clamp01(c.x)), (byte)(255f * Clamp01(c.y)), (byte)(255f * Clamp01(c.z)), 255); }

		/// <summary>Skin colour from its patterns: blotch 0..1, spot = the distance to a dark spot, pale 0..1.</summary>
		static Vector3 Hide(Vector3[] pal, float blotch, float spot, float fine, float pale)
		{
			Vector3 c = pal[0] * Mix(0.72f, 1.3f, blotch);
			// a dark spot with a light rim round it, as an octopus has
			c = Vector3.Lerp(c, pal[1], 0.85f * (1f - Step(0.2f, 0.34f, spot)));
			c = Vector3.Lerp(c, pal[2] * 0.85f, 0.4f * (1f - Step(0.03f, 0.09f, Math.Abs(spot - 0.4f))));
			c = Vector3.Lerp(c, pal[2], pale);
			return c * Mix(0.86f, 1.1f, fine);
		}

		/// <summary>The arms' skin (size x size, tiles): across = round the arm (its inside at the edges), up = along it.</summary>
		public static Color32[] ArmSkin(int colouring, int size)
		{
			Vector3[] pal = Palette[colouring];
			var px = new Color32[size * size];
			for (int y = 0; y < size; y++)
				for (int x = 0; x < size; x++)
				{
					float u = (x + 0.5f) / size, v = (y + 0.5f) / size, inside = Cos(u * 2.0 * Math.PI);
					float blotch = 0.65f * Noise(u * 4f, v * 5f, 0.5f, 4, 5) + 0.35f * Noise(u * 9f, v * 11f, 3.5f, 9, 11);
					float fine = Noise(u * 40f, v * 50f, 7.5f, 40, 50), spot = Spots(u * 9f, v * 10f, 0f, 9, 10, true) + 0.1f * (fine - 0.5f);
					Vector3 c = Hide(pal, blotch, spot, fine, Step(0.35f, 0.8f, inside + 0.25f * (blotch - 0.5f)));
					// (the folds across its back)
					float fold = 0.5f + 0.5f * Sin(2.0 * Math.PI * (v * 6.0 + 0.22 * Math.Sin(4.0 * Math.PI * u)));
					c = c * Mix(1f, Mix(0.8f, 1.06f, fold), 0.5f - 0.5f * inside);
					px[y * size + x] = Rgb(c);
				}
			return px;
		}

		/// <summary>The suckers' colours (8 x 32): dark at the root, a pale rim, a dark hollow.</summary>
		public static Color32[] SuckerSkin(int colouring)
		{
			var px = new Color32[8 * 32];
			for (int y = 0; y < 32; y++)
			{
				float v = (y + 0.5f) / 32f, k = v < 0.3f ? Mix(0.55f, 0.95f, v / 0.3f) : v < 0.55f ? 1.05f : Mix(0.75f, 0.2f, Step(0.6f, 0.95f, v));
				for (int x = 0; x < 8; x++) px[y * 8 + x] = Rgb(Palette[colouring][3] * k);
			}
			return px;
		}

		/// <summary>The head's skin, painted on its own shape: spots and blotches of the arms', dark hollows, pale below, old scars.</summary>
		public static Color32[] HeadSkin(int colouring, int size)
		{
			Vector3[] pal = Palette[colouring];
			var px = new Color32[size * size];
			// (the shape at a quarter of the size, points in between)
			int q = size / 4;
			var at = new Vector3[(q + 1) * (q + 1)]; var dark = new float[(q + 1) * (q + 1)];
			for (int y = 0; y <= q; y++)
				for (int x = 0; x <= q; x++)
				{
					Vector3 p = Skinned(Way(x / (float)q, y / (float)q)), n = Slope(p, 0.05f);
					at[y * (q + 1) + x] = p;
					// (how much of the way out from here is open: hollows are darker)
					dark[y * (q + 1) + x] = Mix(0.35f, 1f, Clamp01(0.5f * (Shape(p + n * 0.25f) / 0.25f + Shape(p + n * 0.7f) / 0.7f)));
				}
			for (int y = 0; y < size; y++)
				for (int x = 0; x < size; x++)
				{
					float fx = (x + 0.5f) / size * q, fy = (y + 0.5f) / size * q;
					int xi = Math.Min((int)fx, q - 1), yi = Math.Min((int)fy, q - 1); fx -= xi; fy -= yi;
					int o = yi * (q + 1) + xi;
					Vector3 p = Vector3.Lerp(Vector3.Lerp(at[o], at[o + 1], fx), Vector3.Lerp(at[o + q + 1], at[o + q + 2], fx), fy);
					float open = Mix(Mix(dark[o], dark[o + 1], fx), Mix(dark[o + q + 1], dark[o + q + 2], fx), fy);
					float blotch = 0.65f * Noise(p.x * 0.7f + 40f, p.y * 0.7f + 40f, p.z * 0.7f + 40f, 0, 0) + 0.35f * Noise(p.x * 1.9f + 40f, p.y * 1.9f + 40f, p.z * 1.9f + 40f, 0, 0);
					float fine = Noise(p.x * 9f + 90f, p.y * 9f + 90f, p.z * 9f + 90f, 0, 0), spot = Spots(p.x * 1.7f + 30f, p.y * 1.7f + 30f, p.z * 1.7f + 30f, 0, 0, false) + 0.1f * (fine - 0.5f);
					Vector3 c = Hide(pal, blotch, spot, fine, 0.75f * Step(0.7f, -1f, p.y + 0.8f * (blotch - 0.5f)));
					// three old scars down the left of the bag
					for (int s = 0; s < 3; s++)
					{
						float e = Math.Abs(p.x + 0.35f + 0.42f * s + 0.25f * (p.y - 3.4f) + 0.06f * Sin(p.y * 7.0 + s));
						if (p.z > -0.6f && p.y > 2.9f - 0.2f * s && p.y < 4.5f - 0.15f * s) c = Vector3.Lerp(c, pal[2] * 1.05f, 0.8f * (1f - Step(0.03f, 0.075f, e)));
					}
					px[y * size + x] = Rgb(c * open);
				}
			return px;
		}

		/// <summary>An eye seen from the front (size x size): a fiery ring, a wide black slit, a dark edge.</summary>
		public static Color32[] Eye(int colouring, int size)
		{
			Vector3 hot = colouring == 1 ? new Vector3(0.95f, 0.95f, 0.25f) : colouring == 2 ? new Vector3(0.45f, 0.95f, 1f) : new Vector3(1f, 0.72f, 0.12f);
			Vector3 deep = colouring == 1 ? new Vector3(0.35f, 0.55f, 0.05f) : colouring == 2 ? new Vector3(0.05f, 0.3f, 0.75f) : new Vector3(0.85f, 0.2f, 0.03f);
			var px = new Color32[size * size];
			for (int y = 0; y < size; y++)
				for (int x = 0; x < size; x++)
				{
					float u = 2f * (x + 0.5f) / size - 1f, v = 2f * (y + 0.5f) / size - 1f, r = (float)Math.Sqrt(u * u + v * v);
					double a = Math.Atan2(v, u);
					float ray = Noise((float)(a / Math.PI * 14.0) + 14f, r * 3f, 0.5f, 28, 0);
					Vector3 c = Vector3.Lerp(hot, deep, Step(0.25f, 0.72f, r + 0.22f * (ray - 0.5f)));
					c = Vector3.Lerp(c, new Vector3(0.05f, 0.02f, 0.03f), Step(0.7f, 0.82f, r));
					// the slit: wide, narrow at both ends
					float slit = 0.2f * (float)Math.Sqrt(Math.Max(0f, 1f - (u / 0.6f) * (u / 0.6f)));
					c = Vector3.Lerp(new Vector3(0.01f, 0.005f, 0.01f), c, Math.Abs(u) > 0.6f ? 1f : Step(slit - 0.03f, slit + 0.03f, Math.Abs(v)));
					px[y * size + x] = Rgb(c);
				}
			return px;
		}

		#endregion
	}
}
