using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The mesh maker of the upgrades' own 3D parts (UpgradeParts): turns one part list (UpgradePartsSpecs, a short text) into
	/// triangles. Only plain arithmetic, no calls into Unity's engine: the same code runs outside Raft, where the part lists
	/// are drawn and previewed.
	///
	/// A part list is statements divided by ';'. Lengths are in the model's own units, turns in degrees.
	///   Places the parts after it:
	///     at x,y,z          the origin (mirrors and spins go round it)
	///     turn ex,ey,ez     turns the axes at the origin (Unity's order: Z, X, Y)
	///     on Name           the parts hang on that child of the model (a wheel, a lid) and move with it; "on -" the model itself
	///     bone Name         a worn model that bends with the player: the parts follow that bone
	///     rotor speed       the parts turn round the origin's Y axis, degrees a second; "rotor 0" ends it
	///     mat name          the material of parts without their own (m=)
	///   Shapes (P = x,y,z):
	///     box P sx,sy,sz [b=bevel]       cyl P r,h [t=top share] [n=sides]     cone P r,h        tube P R,h,wall
	///     frame P sx,sy,sz,wall          ring P R,r [a=arc]                    ball P r | rx,ry,rz    dome P r,h
	///     gem P r,h [n]                  gear P R,h [n=teeth]                  coil P R,h,wire [n=turns]
	///     fin P sx,sy,sz                 leaf P width,length,bend              pipe r P P P ...
	///     horn P r,length[,bend]         (curved and pointed: a tusk, a spike, a hook; bends towards +Z, degrees)
	///     lathe P r,y r,y r,y ...        (a turned profile, bottom to top: a hull, a bell, a bottle)
	///   Every shape: r=ex,ey,ez turned; m=material; *x *y *z also mirrored; spin=k that many round the Y axis;
	///     rep=k:dx,dy,dz that many in a row.
	/// </summary>
	public class UpgradePartsMesh
	{
		/// <summary>The parts of one list that hang on the same thing: one mesh, a triangle list per material.</summary>
		public class Group
		{
			public string On, Rotor;
			public float RotorSpeed;
			/// <summary>A rotor's origin and turned axes (columns), in the model's units; its vertices are relative to them.</summary>
			public Vector3 Pivot, AxisX = Vector3.right, AxisY = Vector3.up, AxisZ = Vector3.forward;
			public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
			public readonly List<Vector2> U = new List<Vector2>();
			/// <summary>Per vertex: which of Bones it follows (-1: none, a model that doesn't bend).</summary>
			public readonly List<int> Bone = new List<int>();
			public readonly List<string> Bones = new List<string>(), Mats = new List<string>();
			public readonly List<List<int>> Tris = new List<List<int>>();
			public bool Skinned { get { return Bones.Count > 0; } }
		}

		public readonly List<Group> Groups = new List<Group>();
		/// <summary>How many shapes the list makes (mirrored and repeated ones too).</summary>
		public int Shapes;

		// ---- the state while a list is read
		Vector3 origin; float[] turn = Identity();
		string on, bone, mat = "steel";
		float rotor;
		int rotorNo;
		// ---- the shape being made, before its copies
		readonly List<Vector3> sv = new List<Vector3>(), sn = new List<Vector3>();
		readonly List<int> st = new List<int>();

		public static UpgradePartsMesh Make(string spec)
		{
			var m = new UpgradePartsMesh();
			foreach (string raw in (spec ?? "").Split(';', '\n'))
			{
				string line = raw.Trim();
				if (line.Length == 0 || line.StartsWith("//")) continue;
				try { m.Statement(line); }
				catch (Exception e) { throw new FormatException("'" + line + "': " + e.Message); }
			}
			foreach (Group g in m.Groups) Uvs(g);
			return m;
		}

		void Statement(string line)
		{
			string[] w = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			switch (w[0])
			{
				case "at": origin = Vec(w[1]); if (rotor != 0f) rotorNo++; return;
				case "turn": turn = Rot(Vec(w[1])); if (rotor != 0f) rotorNo++; return;
				case "on": on = w[1] == "-" ? null : line.Substring(3).Trim(); return;
				case "bone": bone = w[1] == "-" ? null : line.Substring(5).Trim(); return;
				case "rotor": rotor = Num(w[1]); rotorNo++; return;
				case "mat": mat = w[1]; return;
			}
			var args = new List<float[]>();
			Vector3 rot = Vector3.zero, step = Vector3.zero;
			string own = mat;
			int n = 0, spin = 1, rep = 1;
			float t = -1f, arc = 360f, bevel = -1f;
			bool mx = false, my = false, mz = false;
			for (int i = 1; i < w.Length; i++)
			{
				string a = w[i];
				if (a == "*x") { mx = true; continue; }
				if (a == "*y") { my = true; continue; }
				if (a == "*z") { mz = true; continue; }
				int eq = a.IndexOf('=');
				if (eq < 0) { args.Add(Nums(a)); continue; }
				string k = a.Substring(0, eq), v = a.Substring(eq + 1);
				switch (k)
				{
					case "r": rot = Vec(v); break;
					case "m": own = v; break;
					case "n": n = (int)Num(v); break;
					case "t": t = Num(v); break;
					case "a": arc = Num(v); break;
					case "b": bevel = Num(v); break;
					case "spin": spin = (int)Num(v); break;
					case "rep": { int c = v.IndexOf(':'); rep = (int)Num(v.Substring(0, c)); step = Vec(v.Substring(c + 1)); break; }
					default: throw new FormatException("unknown option " + k);
				}
			}
			sv.Clear(); sn.Clear(); st.Clear();
			Vector3 p = Vector3.zero;
			if (w[0] == "pipe")
			{
				var pts = new List<Vector3>();
				for (int i = 1; i < args.Count; i++) pts.Add(ToVec(args[i]));
				Pipe(args[0][0], pts, n > 0 ? n : 8);
			}
			else
			{
				p = ToVec(args[0]);
				float[] s = args.Count > 1 ? args[1] : new float[0];
				switch (w[0])
				{
					case "box": Box(new Vector3(s[0], s[1], s[2]), bevel >= 0f ? bevel : 0.12f * Mathf.Min(s[0], Mathf.Min(s[1], s[2]))); break;
					case "cyl": Cyl(s[0], s[0] * (t >= 0f ? t : 1f), s[1], n > 0 ? n : 14, true); break;
					case "cone": Cyl(s[0], s[0] * (t >= 0f ? t : 0f), s[1], n > 0 ? n : 12, n == 0 || n > 8); break;
					case "tube": Tube(s[0], s[1], s[2], n > 0 ? n : 18); break;
					case "frame": FrameBand(s[0], s[1], s[2], s[3], bevel); break;
					case "ring": Ring(s[0], s[1], arc, n > 0 ? n : 20); break;
					case "ball": Ball(s.Length > 2 ? new Vector3(s[0], s[1], s[2]) : new Vector3(s[0], s[0], s[0]), false, n > 0 ? n : 12); break;
					case "dome": Ball(new Vector3(s[0], s[1], s.Length > 2 ? s[2] : s[0]), true, n > 0 ? n : 14); break;
					case "gem": Gem(s[0], s[1], n > 0 ? n : 6); break;
					case "gear": Gear(s[0], s[1], n > 0 ? n : 10); break;
					case "coil": Coil(s[0], s[1], s[2], n > 0 ? n : 5); break;
					case "fin": Fin(new Vector3(s[0], s[1], s[2])); break;
					case "horn": Horn(s[0], s[1], s.Length > 2 ? s[2] : 0f, n > 0 ? n : 8); break;
					case "lathe": Lathe(args, n > 0 ? n : 20); break;
					case "leaf": Leaf(s[0], s[1], s.Length > 2 ? s[2] : 0f); break;
					default: throw new FormatException("unknown shape " + w[0]);
				}
			}
			float[] r = Rot(rot);
			for (int i = 0; i < sv.Count; i++) { sv[i] = Mul(r, sv[i]) + p; sn[i] = Mul(r, sn[i]); }
			for (int k = 0; k < rep; k++)
				for (int s = 0; s < spin; s++)
					for (int f = 0; f < 8; f++)
					{
						if (((f & 1) != 0 && !mx) || ((f & 2) != 0 && !my) || ((f & 4) != 0 && !mz)) continue;
						Emit(own, step * k, 360f * s / spin, new Vector3((f & 1) != 0 ? -1f : 1f, (f & 2) != 0 ? -1f : 1f, (f & 4) != 0 ? -1f : 1f));
					}
		}

		/// <summary>One copy of the shape: moved, mirrored, spun, then placed at the origin with its turn.</summary>
		void Emit(string material, Vector3 move, float spinY, Vector3 mirror)
		{
			Shapes++;
			Group g = GroupNow();
			int b = -1;
			if (bone != null) { b = g.Bones.IndexOf(bone); if (b < 0) { b = g.Bones.Count; g.Bones.Add(bone); } }
			int mi = g.Mats.IndexOf(material);
			if (mi < 0) { mi = g.Mats.Count; g.Mats.Add(material); g.Tris.Add(new List<int>()); }
			float[] sp = Rot(new Vector3(0f, spinY, 0f));
			int first = g.V.Count;
			for (int i = 0; i < sv.Count; i++)
			{
				Vector3 v = Mul(sp, Vector3.Scale(sv[i] + move, mirror)), nn = Mul(sp, Vector3.Scale(sn[i], mirror));
				// (a rotor's parts stay relative to its pivot: the object that turns carries the pivot and the axes)
				if (g.Rotor == null) { v = Mul(turn, v) + origin; nn = Mul(turn, nn); }
				g.V.Add(v); g.N.Add(nn.normalized); g.Bone.Add(b);
			}
			bool flip = mirror.x * mirror.y * mirror.z < 0f;
			List<int> t = g.Tris[mi];
			for (int i = 0; i < st.Count; i += 3)
			{
				t.Add(first + st[i]);
				t.Add(first + st[flip ? i + 2 : i + 1]);
				t.Add(first + st[flip ? i + 1 : i + 2]);
			}
		}

		Group GroupNow()
		{
			string key = rotor != 0f ? "rotor" + rotorNo : null;
			foreach (Group x in Groups) if (x.On == on && x.Rotor == key && x.Skinned == (bone != null)) return x;
			var g = new Group { On = on, Rotor = key, RotorSpeed = rotor };
			if (key != null)
			{
				g.Pivot = origin;
				g.AxisX = Mul(turn, Vector3.right); g.AxisY = Mul(turn, Vector3.up); g.AxisZ = Mul(turn, Vector3.forward);
			}
			Groups.Add(g);
			if (bone != null) g.Bones.Add(bone);
			return g;
		}

		#region Shapes (round the origin, Y up)

		/// <summary>Length 1, however short it was (Unity's normalized gives zero below 0.00001: some hand models are that small).</summary>
		static Vector3 Norm(Vector3 v)
		{
			double l = Math.Sqrt((double)v.x * v.x + (double)v.y * v.y + (double)v.z * v.z);
			return l < 1e-20 ? Vector3.zero : new Vector3((float)(v.x / l), (float)(v.y / l), (float)(v.z / l));
		}

		void Tri(Vector3 a, Vector3 b, Vector3 c)
		{
			Vector3 n = Vector3.Cross(b - a, c - a);
			n = Norm(n);
			if (n == Vector3.zero) return;
			Tri(a, b, c, n, n, n);
		}

		void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
		{
			// (Unity's front faces run clockwise seen from outside: a, b, c with Cross(b-a, c-a) pointing out)
			int i = sv.Count;
			sv.Add(a); sv.Add(b); sv.Add(c); sn.Add(na); sn.Add(nb); sn.Add(nc);
			st.Add(i); st.Add(i + 1); st.Add(i + 2);
		}

		/// <summary>A flat face, turned so that it looks away from the point "from".</summary>
		void Face(Vector3 from, params Vector3[] p)
		{
			Vector3 mid = Vector3.zero;
			foreach (Vector3 v in p) mid += v;
			mid /= p.Length;
			bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), mid - from) < 0f;
			for (int i = 1; i + 1 < p.Length; i++) { if (flip) Tri(p[0], p[i + 1], p[i]); else Tri(p[0], p[i], p[i + 1]); }
		}

		void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
		{
			if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), na + nb + nc + nd) < 0f)
			{ Tri(a, c, b, na, nc, nb); Tri(a, d, c, na, nd, nc); }
			else { Tri(a, b, c, na, nb, nc); Tri(a, c, d, na, nc, nd); }
		}

		/// <summary>A box with its edges cut off (they catch the light, as Raft's own models').</summary>
		void Box(Vector3 size, float b, Vector3 at = default(Vector3))
		{
			Vector3 h = size * 0.5f;
			b = Mathf.Max(0f, Mathf.Min(b, 0.95f * Mathf.Min(h.x, Mathf.Min(h.y, h.z))));
			float[] e = { h.x, h.y, h.z };
			for (int ax = 0; ax < 3; ax++)
			{
				int u = (ax + 1) % 3, v = (ax + 2) % 3;
				for (int s = -1; s <= 1; s += 2)
				{
					Face(at, at + Pt(ax, s * e[ax], u, -(e[u] - b), v, -(e[v] - b)), at + Pt(ax, s * e[ax], u, e[u] - b, v, -(e[v] - b)),
						at + Pt(ax, s * e[ax], u, e[u] - b, v, e[v] - b), at + Pt(ax, s * e[ax], u, -(e[u] - b), v, e[v] - b));
					if (b <= 0f) continue;
					// the cut edge between this face and the next axis' one, along v
					for (int q = -1; q <= 1; q += 2)
						Face(at, at + Pt(ax, s * e[ax], u, q * (e[u] - b), v, -(e[v] - b)), at + Pt(ax, s * e[ax], u, q * (e[u] - b), v, e[v] - b),
							at + Pt(ax, s * (e[ax] - b), u, q * e[u], v, e[v] - b), at + Pt(ax, s * (e[ax] - b), u, q * e[u], v, -(e[v] - b)));
				}
			}
			if (b <= 0f) return;
			for (int c = 0; c < 8; c++)
			{
				float x = (c & 1) == 0 ? -1f : 1f, y = (c & 2) == 0 ? -1f : 1f, z = (c & 4) == 0 ? -1f : 1f;
				Face(at, at + new Vector3(x * h.x, y * (h.y - b), z * (h.z - b)), at + new Vector3(x * (h.x - b), y * h.y, z * (h.z - b)), at + new Vector3(x * (h.x - b), y * (h.y - b), z * h.z));
			}
		}

		static Vector3 Pt(int a, float av, int b, float bv, int c, float cv)
		{
			var v = new float[3];
			v[a] = av; v[b] = bv; v[c] = cv;
			return new Vector3(v[0], v[1], v[2]);
		}

		static Vector3 Round(float r, float y, float deg) { double a = deg * Math.PI / 180.0; return new Vector3(r * (float)Math.Cos(a), y, r * (float)Math.Sin(a)); }

		/// <summary>A cylinder or (top radius smaller) cone, round-shaded or with flat sides.</summary>
		void Cyl(float r0, float r1, float h, int n, bool smooth)
		{
			float y = h * 0.5f, slope = (r0 - r1) / Mathf.Max(1e-6f, h);
			for (int i = 0; i < n; i++)
			{
				float a = 360f * i / n, b = 360f * (i + 1) / n;
				Vector3 a0 = Round(r0, -y, a), b0 = Round(r0, -y, b), a1 = Round(r1, y, a), b1 = Round(r1, y, b);
				if (smooth)
				{
					Vector3 na = (Round(1f, 0f, a) + Vector3.up * slope).normalized, nb = (Round(1f, 0f, b) + Vector3.up * slope).normalized;
					Quad(a0, b0, b1, a1, na, nb, nb, na);
				}
				else Face(Vector3.zero, a0, b0, b1, a1);
				Vector3 lo = new Vector3(0f, -y, 0f), hi = new Vector3(0f, y, 0f);
				if (r0 > 1e-6f) Face(Vector3.zero, lo, a0, b0);
				if (r1 > 1e-6f) Face(Vector3.zero, hi, a1, b1);
			}
		}

		/// <summary>A round band: a hollow cylinder.</summary>
		void Tube(float r, float h, float wall, int n)
		{
			float y = h * 0.5f, q = Mathf.Max(0f, r - wall);
			for (int i = 0; i < n; i++)
			{
				float a = 360f * i / n, b = 360f * (i + 1) / n;
				Vector3 na = Round(1f, 0f, a), nb = Round(1f, 0f, b);
				Quad(Round(r, -y, a), Round(r, -y, b), Round(r, y, b), Round(r, y, a), na, nb, nb, na);
				Quad(Round(q, -y, a), Round(q, -y, b), Round(q, y, b), Round(q, y, a), -na, -nb, -nb, -na);
				foreach (float s in new[] { -1f, 1f })
				{
					Vector3 up = Vector3.up * s;
					Quad(Round(q, s * y, a), Round(q, s * y, b), Round(r, s * y, b), Round(r, s * y, a), up, up, up, up);
				}
			}
		}

		/// <summary>A square band round something: four bars.</summary>
		void FrameBand(float sx, float sy, float sz, float wall, float bevel)
		{
			float b = bevel >= 0f ? bevel : 0.15f * Mathf.Min(wall, sy);
			foreach (float s in new[] { -1f, 1f })
			{
				Box(new Vector3(sx, sy, wall), b, new Vector3(0f, 0f, s * (sz - wall) * 0.5f));
				Box(new Vector3(wall, sy, Mathf.Max(1e-4f, sz - 2f * wall)), 0f, new Vector3(s * (sx - wall) * 0.5f, 0f, 0f));
			}
		}

		void Ring(float big, float small, float arc, int n)
		{
			const int M = 8;
			bool open = arc < 359.9f;
			for (int i = 0; i < n; i++)
			{
				float a = arc * i / n, b = arc * (i + 1) / n;
				for (int j = 0; j < M; j++)
				{
					float c = 360f * j / M, d = 360f * (j + 1) / M;
					Vector3 n0, n1, n2, n3;
					Vector3 p0 = Torus(big, small, a, c, out n0), p1 = Torus(big, small, b, c, out n1), p2 = Torus(big, small, b, d, out n2), p3 = Torus(big, small, a, d, out n3);
					Quad(p0, p1, p2, p3, n0, n1, n2, n3);
				}
			}
			if (!open) return;
			foreach (float end in new[] { 0f, arc })
			{
				Vector3 mid = Round(big, 0f, end), inside = Round(big, 0f, end == 0f ? 1f : arc - 1f), x;
				for (int j = 0; j < M; j++) Face(inside, mid, Torus(big, small, end, 360f * j / M, out x), Torus(big, small, end, 360f * (j + 1) / M, out x));
			}
		}

		static Vector3 Torus(float big, float small, float a, float c, out Vector3 n)
		{
			double q = c * Math.PI / 180.0;
			n = Round((float)Math.Cos(q), (float)Math.Sin(q), a);
			return Round(big, 0f, a) + n * small;
		}

		void Ball(Vector3 r, bool half, int n)
		{
			int rows = half ? Mathf.Max(3, n / 3) : Mathf.Max(4, n / 2);
			float from = half ? 0f : -90f;
			for (int j = 0; j < rows; j++)
			{
				float e0 = from + (90f - from) * j / rows, e1 = from + (90f - from) * (j + 1) / rows;
				for (int i = 0; i < n; i++)
				{
					float a = 360f * i / n, b = 360f * (i + 1) / n;
					Vector3 p0 = Sph(e0, a), p1 = Sph(e0, b), p2 = Sph(e1, b), p3 = Sph(e1, a);
					var inv = new Vector3(1f / r.x, 1f / r.y, 1f / r.z);
					Quad(Vector3.Scale(p0, r), Vector3.Scale(p1, r), Vector3.Scale(p2, r), Vector3.Scale(p3, r),
						Norm(Vector3.Scale(p0, inv)), Norm(Vector3.Scale(p1, inv)), Norm(Vector3.Scale(p2, inv)), Norm(Vector3.Scale(p3, inv)));
				}
			}
			if (!half) return;
			for (int i = 0; i < n; i++) Face(Vector3.up * r.y, Vector3.zero, Vector3.Scale(Sph(0f, 360f * i / n), r), Vector3.Scale(Sph(0f, 360f * (i + 1) / n), r));
		}

		static Vector3 Sph(float elev, float a) { double e = elev * Math.PI / 180.0; return Round((float)Math.Cos(e), (float)Math.Sin(e), a); }

		/// <summary>A cut crystal: a short prism with a point at both ends.</summary>
		void Gem(float r, float h, int n)
		{
			float y = h * 0.5f, w = h * 0.12f;
			for (int i = 0; i < n; i++)
			{
				float a = 360f * i / n, b = 360f * (i + 1) / n;
				Face(Vector3.zero, Round(r, -w, a), Round(r, -w, b), Round(r, w, b), Round(r, w, a));
				Face(Vector3.zero, Round(r, w, a), Round(r, w, b), new Vector3(0f, y, 0f));
				Face(Vector3.zero, Round(r, -w, a), Round(r, -w, b), new Vector3(0f, -y, 0f));
			}
		}

		void Gear(float r, float h, int teeth)
		{
			float root = r * 0.8f, y = h * 0.5f, step = 360f / teeth;
			for (int i = 0; i < teeth; i++)
			{
				float a = step * i;
				float[] ang = { a, a + step * 0.22f, a + step * 0.32f, a + step * 0.68f, a + step * 0.78f, a + step };
				float[] rad = { root, root, r, r, root, root };
				for (int k = 0; k < 5; k++)
				{
					Vector3 p = Round(rad[k], 0f, ang[k]), q = Round(rad[k + 1], 0f, ang[k + 1]), up = Vector3.up * y;
					Face(Vector3.zero, p - up, q - up, q + up, p + up);
					Face(Vector3.zero, up, p + up, q + up);
					Face(Vector3.zero, -up, p - up, q - up);
				}
			}
		}

		void Coil(float r, float h, float wire, int turns)
		{
			var pts = new List<Vector3>();
			int per = 14, all = turns * per;
			for (int i = 0; i <= all; i++) pts.Add(Round(r, -h * 0.5f + h * i / all, 360f * i / per));
			Pipe(wire, pts, 6);
		}

		void Pipe(float r, List<Vector3> pts, int n)
		{
			if (pts.Count < 2) throw new FormatException("a pipe needs two points");
			Vector3 side = Vector3.zero, before = Vector3.zero;
			Vector3[] last = null, lastN = null;
			for (int i = 0; i < pts.Count; i++)
			{
				Vector3 to = i + 1 < pts.Count ? Norm(pts[i + 1] - pts[i]) : before, d = i == 0 ? to : Norm(before + to);
				side = i == 0 ? Norm(Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right)) : Along(side, before, d);
				Vector3 other = Vector3.Cross(d, side);
				var ring = new Vector3[n]; var nor = new Vector3[n];
				for (int k = 0; k < n; k++)
				{
					double a = 2.0 * Math.PI * k / n;
					nor[k] = side * (float)Math.Cos(a) + other * (float)Math.Sin(a);
					ring[k] = pts[i] + nor[k] * r;
				}
				if (last != null) for (int k = 0; k < n; k++) { int q = (k + 1) % n; Quad(last[k], last[q], ring[q], ring[k], lastN[k], lastN[q], nor[q], nor[k]); }
				if (i == 0 || i == pts.Count - 1)
				{
					Vector3 inside = i == 0 ? pts[0] + d * r : pts[i] - d * r;
					for (int k = 0; k < n; k++) Face(inside, pts[i], ring[k], ring[(k + 1) % n]);
				}
				last = ring; lastN = nor;
				side = Along(side, d, to); before = to;
			}
		}

		/// <summary>A side of a pipe that runs along a (both of length 1), carried round a bend to b: still square to it.</summary>
		static Vector3 Along(Vector3 side, Vector3 a, Vector3 b)
		{
			float k = 1f + Vector3.Dot(a, b);
			return k < 1e-4f ? side : Norm(side - (a + b) * (Vector3.Dot(b, side) / k));
		}

		/// <summary>A blade: a right-angled triangle in X and Y (the upright side at -X), Z thick.</summary>
		void Fin(Vector3 s)
		{
			Vector3 h = s * 0.5f;
			Vector3 a = new Vector3(-h.x, -h.y, 0f), b = new Vector3(h.x, -h.y, 0f), c = new Vector3(-h.x, h.y, 0f), z = new Vector3(0f, 0f, h.z), mid = (a + b + c) / 3f;
			Face(mid, a + z, b + z, c + z); Face(mid, a - z, b - z, c - z);
			Face(mid, a - z, b - z, b + z, a + z); Face(mid, b - z, c - z, c + z, b + z); Face(mid, c - z, a - z, a + z, c + z);
		}

		/// <summary>A curved horn growing up from the origin, thinner to a point, bending over towards +Z.</summary>
		void Horn(float r, float len, float bend, int n)
		{
			int rows = Mathf.Abs(bend) > 1f ? 6 : 3;
			Vector3 c = Vector3.zero;
			Vector3[] last = null, lastN = null;
			for (int j = 0; j <= rows; j++)
			{
				float k = j / (float)rows; double b = bend * k * Math.PI / 180.0;
				Vector3 d = new Vector3(0f, (float)Math.Cos(b), (float)Math.Sin(b)), e = new Vector3(0f, -(float)Math.Sin(b), (float)Math.Cos(b));
				if (j > 0) c += d * (len / rows);
				float q = r * (float)Math.Pow(1f - k, 0.8);
				var ring = new Vector3[n]; var nor = new Vector3[n];
				for (int i = 0; i < n; i++)
				{
					double a = 2.0 * Math.PI * i / n;
					Vector3 o = Vector3.right * (float)Math.Cos(a) + e * (float)Math.Sin(a);
					ring[i] = c + o * q; nor[i] = Norm(o + d * (r / len));
				}
				if (last != null) for (int i = 0; i < n; i++) { int x = (i + 1) % n; Quad(last[i], last[x], ring[x], ring[i], lastN[i], lastN[x], nor[x], nor[i]); }
				else for (int i = 0; i < n; i++) Face(Vector3.up * len, Vector3.zero, ring[i], ring[(i + 1) % n]);
				last = ring; lastN = nor;
			}
		}

		/// <summary>A profile (r,y pairs, bottom to top) turned round Y: smooth over shallow bends, an edge at sharp ones.</summary>
		void Lathe(List<float[]> args, int n)
		{
			int m = args.Count - 1;
			if (m < 2) throw new FormatException("a lathe needs two points");
			var nor = new Vector2[m - 1];
			for (int j = 0; j + 1 < m; j++)
			{
				float dr = args[j + 2][0] - args[j + 1][0], dy = args[j + 2][1] - args[j + 1][1], l = (float)Math.Sqrt(dr * dr + dy * dy);
				nor[j] = l < 1e-9f ? new Vector2(1f, 0f) : new Vector2(dy / l, -dr / l);
			}
			for (int j = 0; j + 1 < m; j++)
			{
				Vector2 lo = nor[j], hi = nor[j];
				if (j > 0 && Vector2.Dot(nor[j - 1], nor[j]) > 0.75f) lo = nor[j - 1] + nor[j];
				if (j + 2 < m && Vector2.Dot(nor[j + 1], nor[j]) > 0.75f) hi = nor[j + 1] + nor[j];
				float r0 = args[j + 1][0], y0 = args[j + 1][1], r1 = args[j + 2][0], y1 = args[j + 2][1];
				for (int i = 0; i < n; i++)
				{
					float a = 360f * i / n, b = 360f * (i + 1) / n;
					Quad(Round(r0, y0, a), Round(r0, y0, b), Round(r1, y1, b), Round(r1, y1, a), Norm(Round(lo.x, lo.y, a)), Norm(Round(lo.x, lo.y, b)), Norm(Round(hi.x, hi.y, b)), Norm(Round(hi.x, hi.y, a)));
				}
			}
		}

		/// <summary>A leaf growing up from the origin, seen from both sides, bending over towards +Z.</summary>
		void Leaf(float w, float l, float bend)
		{
			const int K = 5;
			Vector3[] mid = new Vector3[K + 1]; float[] half = new float[K + 1];
			for (int i = 0; i <= K; i++)
			{
				float f = i / (float)K;
				mid[i] = new Vector3(0f, l * f * (1f - 0.25f * Mathf.Abs(bend) * f), l * bend * f * f);
				half[i] = w * 0.5f * (float)Math.Sin(Math.PI * Math.Min(1.0, 0.12 + 0.88 * f));
			}
			for (int i = 0; i < K; i++)
				foreach (float s in new[] { -1f, 1f })
				{
					Vector3 fold = new Vector3(0f, 0f, w * 0.12f);
					Vector3 a = mid[i], b = mid[i + 1], c = b + Vector3.right * s * half[i + 1] + fold, d = a + Vector3.right * s * half[i] + fold;
					Tri(a, b, c); Tri(a, c, b); Tri(a, c, d); Tri(a, d, c);
				}
		}

		#endregion

		#region Numbers

		/// <summary>Texture places: each vertex from the side its triangle looks to, about two tiles over the whole of the parts.</summary>
		static void Uvs(Group g)
		{
			if (g.V.Count == 0) return;
			Vector3 lo = g.V[0], hi = g.V[0];
			foreach (Vector3 v in g.V) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
			Vector3 s = hi - lo;
			float k = 2f / Mathf.Max(1e-5f, Mathf.Max(s.x, Mathf.Max(s.y, s.z)));
			for (int i = 0; i < g.V.Count; i++)
			{
				// (three vertices to a triangle, one after the other: all three from the first one's side)
				Vector3 n = g.N[i - i % 3], v = (g.V[i] - lo) * k;
				float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
				g.U.Add(x >= y && x >= z ? new Vector2(v.z, v.y) : y >= z ? new Vector2(v.x, v.z) : new Vector2(v.x, v.y));
			}
		}

		static float[] Identity() { return new[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f }; }

		/// <summary>Quaternion.Euler as a matrix (about Z, then X, then Y).</summary>
		static float[] Rot(Vector3 e)
		{
			double x = e.x * Math.PI / 180.0, y = e.y * Math.PI / 180.0, z = e.z * Math.PI / 180.0;
			double cx = Math.Cos(x), sx = Math.Sin(x), cy = Math.Cos(y), sy = Math.Sin(y), cz = Math.Cos(z), sz = Math.Sin(z);
			return new[]
			{
				(float)(cy * cz + sy * sx * sz), (float)(-cy * sz + sy * sx * cz), (float)(sy * cx),
				(float)(cx * sz), (float)(cx * cz), (float)-sx,
				(float)(-sy * cz + cy * sx * sz), (float)(sy * sz + cy * sx * cz), (float)(cy * cx),
			};
		}

		static Vector3 Mul(float[] m, Vector3 v) { return new Vector3(m[0] * v.x + m[1] * v.y + m[2] * v.z, m[3] * v.x + m[4] * v.y + m[5] * v.z, m[6] * v.x + m[7] * v.y + m[8] * v.z); }

		static float Num(string s) { return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }

		static float[] Nums(string s)
		{
			string[] p = s.Split(',');
			var r = new float[p.Length];
			for (int i = 0; i < p.Length; i++) r[i] = Num(p[i]);
			return r;
		}

		static Vector3 ToVec(float[] f)
		{
			if (f.Length != 3) throw new FormatException("three numbers wanted");
			return new Vector3(f[0], f[1], f[2]);
		}

		static Vector3 Vec(string s) { return ToVec(Nums(s)); }

		#endregion
	}
}
