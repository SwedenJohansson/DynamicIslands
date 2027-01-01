using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Raft has six characters and a mesh of its own for what each of them wears: a little wider or narrower, and some of them moved,
	/// turned or eight times as large in their file. Ours are sculpted on one (Maya's); here is how her bones lie in her meshes, so
	/// our points can be carried over bone by bone to where they belong in the mesh of whoever wears it. Written out by CIUpgradeModels bodies.
	/// </summary>
	public static class UpgradeSculptBodies
	{
		/// <summary>Model: the middle and size of her mesh, then each bone's bind pose (three rows of four).</summary>
		static readonly Dictionary<string, string> Sculpted = new Dictionary<string, string>
		{
			{ "UpSwiftFlippers", "-0.009 0.03 0.105 | 0.926 0.104 0.484 | DEF-foot_L 0.318804 0.507606 -0.800437 -0.0245637 0.935204 -0.0311304 0.352738 0.233948 0.154134 -0.861026 -0.48464 0.097767 | DEF-toe_L 0.286206 -0.0197725 -0.957963 0.152726 -0.958168 -0.00588797 -0.286145 -0.24461 1.73372e-05 0.999787 -0.0206305 -0.0194635 | DEF-foot_R -0.318803 0.507606 -0.800437 -0.0245637 0.935204 0.03113 -0.352738 -0.233948 -0.154134 -0.861026 -0.48464 0.0977671 | DEF-toe_R -0.286206 -0.0197725 -0.957963 0.152726 -0.958168 0.00588853 0.286145 0.24461 -1.67962e-05 0.999787 -0.0206307 -0.0194637" },
			{ "UpLargeAirTank", "-0.008 1.57 0.027 | 0.232 0.194 0.368 | DEF-head 7.88256e-08 -0.999679 -0.0253285 1.53699 1 8.49255e-08 -2.39758e-07 -1.33495e-07 2.41832e-07 -0.0253285 0.999679 0.0510335" },
			{ "UpStuddedHelmet", "0 0.009 1.616 | 0.188 0.224 0.262 | DEF-head 7.88256e-08 0.0253286 -0.999679 1.53691 1 2.39758e-07 8.49256e-08 -1.34215e-07 2.41832e-07 -0.999679 -0.0253286 0.0540326" },
			{ "UpStuddedArmor", "0 0.044 1.287 | 0.828 0.142 0.314 | DEF-upper_arm_01_L 0.76171 -0.0680283 0.644336 -0.750454 -0.642097 0.0537411 0.764737 -1.13825 -0.0866511 -0.996235 -0.00274562 0.0331685 | DEF-upper_arm_02_L 0.76171 -0.0680282 0.644336 -0.646891 -0.642097 0.0537411 0.764737 -1.13825 -0.0866511 -0.996235 -0.00274559 0.0331685 | DEF-forearm_01_L 0.834118 0.15561 0.529181 -0.392823 -0.5346 -0.00818124 0.845066 -1.19899 0.13583 -0.987785 0.0763647 0.00600851 | DEF-forearm_02_L 0.834119 0.15561 0.52918 -0.279753 0.131714 -0.987819 0.0828621 -0.00321355 0.535628 0.00058346 -0.844454 1.199 | DEF-upper_arm_01_R -0.761711 -0.0680283 0.644336 -0.750454 -0.642097 -0.0537411 -0.764737 1.13825 0.0866511 -0.996235 -0.00274562 0.0331685 | DEF-upper_arm_02_R -0.761711 -0.0680283 0.644336 -0.646891 -0.642097 -0.0537411 -0.764737 1.13825 0.0866511 -0.996235 -0.00274559 0.0331685 | DEF-forearm_01_R -0.834118 0.155609 0.529181 -0.392823 -0.5346 0.00818122 -0.845066 1.19899 -0.13583 -0.987785 0.0763647 0.00600852 | DEF-forearm_02_R -0.834119 0.15561 0.52918 -0.279753 0.131714 0.987819 -0.0828622 0.00321359 -0.535628 0.000583455 -0.844454 1.199" },
			{ "UpStuddedGreaves", "0 -0.017 0.298 | 0.681 0.303 0.613 | DEF-thigh_02_L 0.100135 -0.0367719 0.994294 -0.707771 0.992812 -0.0621415 -0.102284 0.218861 0.0655481 0.997389 0.030285 -0.0264998 | DEF-shin_01_L 0.14357 -0.0786804 0.986507 -0.486585 0.987204 -0.0585136 -0.148338 0.241759 0.0693954 0.99518 0.0692728 -0.0460522 | DEF-shin_02_L 0.14357 -0.0786804 0.986507 -0.276176 0.894279 -0.41662 -0.163376 0.241943 0.423853 0.905669 0.0105481 0.0450737 | DEF-foot_L 0.318804 0.800435 0.507609 -0.0245637 0.935204 -0.352738 -0.0311317 0.233948 0.154134 0.484643 -0.861025 0.097767 | DEF-toe_L 0.286206 0.957963 -0.019769 0.152726 -0.958168 0.286145 -0.00588693 -0.24461 1.73372e-05 0.0206269 0.999787 -0.0194635 | DEF-thigh_02_R -0.100135 -0.0367719 0.994294 -0.707771 0.992812 0.0621418 0.102284 -0.218861 -0.0655484 0.997388 0.0302849 -0.0264997 | DEF-shin_01_R -0.14357 -0.0786804 0.986507 -0.486585 0.987204 0.0585139 0.148338 -0.241759 -0.0693957 0.99518 0.0692727 -0.0460521 | DEF-shin_02_R -0.14357 -0.0786804 0.986508 -0.276176 0.894279 0.41662 0.163376 -0.241943 -0.423853 0.905668 0.0105481 0.0450738 | DEF-foot_R -0.318803 0.800435 0.507609 -0.0245637 0.935204 0.352738 0.0311313 -0.233948 -0.154134 0.484643 -0.861025 0.0977671 | DEF-toe_R -0.286206 0.957963 -0.019769 0.152726 -0.958168 -0.286145 0.0058875 0.24461 -1.67962e-05 0.0206271 0.999787 -0.0194637" },
		};

		// ---- how far everybody's arms and legs reach round their bones: ours is pushed out where somebody's reach further than hers
		public const int Round = 16, Along = 16; public const float From = -0.30f, Step = 0.03f, Unit = 0.0025f; const string Digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
		/// <summary>"Whose|bone": the furthest skin or cloth in each direction round the bone (16), every 3 cm along it (16; an arm or a leg runs along its bone's X, not its Y), in steps of 2.5 mm; 0 = nothing there. CIUpgradeModels measure sets and writes them.</summary>
		public static readonly Dictionary<string, string> Shapes = UpgradeSculptShapes.All;
		/// <summary>Whose clothes a mesh is: the end of its name (Armor_Leather_Boots_Scientist).</summary>
		public static string Whose(Mesh raft) { string n = raft.name.Replace(" Instance", ""); return n.Substring(n.LastIndexOf('_') + 1); }
		public static char Digit(float r) { return Digits[Mathf.Clamp(Mathf.RoundToInt(r / Unit), 1, Digits.Length - 1)]; }

		/// <summary>How far that shape reaches at a place (the angle in turns, the way along in metres), between its four neighbours; -1: nothing there.</summary>
		/// <summary>Where somebody is wider than her, ours stands off so much more (loose cloth has folds between the places measured).</summary>
		public static float Margin = 0.008f;

		/// <summary>The same shape with every place as wide as halfway to a wider neighbour.</summary>
		static string Wider(string shape)
		{
			var o = new char[shape.Length]; for (int t = 0; t < Along; t++) for (int a = 0; a < Round; a++) { int at = t * Round + a, r = Digits.IndexOf(shape[at]), most = r; if (r > 0) foreach (int n in new[] { t * Round + (a + 1) % Round, t * Round + (a + Round - 1) % Round, t > 0 ? at - Round : at, t < Along - 1 ? at + Round : at }) most = Mathf.Max(most, (r + Digits.IndexOf(shape[n]) + 1) / 2); o[at] = Digits[most]; }
			return new string(o);
		}

		static float Reach(string shape, float turn, float along)
		{
			float a = turn * Round - 0.5f, t = Mathf.Clamp((along - From) / Step - 0.5f, 0f, Along - 1.001f); int a0 = Mathf.FloorToInt(a), t0 = Mathf.FloorToInt(t); float fa = a - a0, ft = t - t0, sum = 0f, all = 0f;
			for (int i = 0; i < 4; i++) { int r = Digits.IndexOf(shape[(t0 + i / 2) * Round + ((a0 + i % 2) % Round + Round) % Round]); float w = (i % 2 == 0 ? 1f - fa : fa) * (i / 2 == 0 ? 1f - ft : ft); if (r > 0) { sum += w * r * Unit; all += w; } }
			return all > 0.05f ? sum / all : -1f;
		}

		/// <summary>One bone of who wears it: where it lies in the mesh, her shape round it and theirs.</summary>
		sealed class Limb { public Vector3 At, X, Y, Z; public string Hers, Theirs; }
		static Vector3 Push(Limb l, Vector3 p)
		{
			Vector3 d = p - l.At; float along = Vector3.Dot(d, l.Y), x = Vector3.Dot(d, l.X), z = Vector3.Dot(d, l.Z), r = Mathf.Sqrt(x * x + z * z); if (r < 0.002f) return Vector3.zero;
			float turn = Mathf.Atan2(z, x) / (2f * Mathf.PI) + 0.5f, hers = Reach(l.Hers, turn, along), theirs = Reach(l.Theirs, turn, along); if (hers < 0f || theirs <= hers) return Vector3.zero;
			// (what lies close moves the whole way, what stands off already less: never through each other)
			float more = Mathf.Min(0.06f, theirs - hers + Margin * Mathf.Clamp01((theirs - hers) / 0.006f)), fade = Mathf.Max(0.015f, 2f * more); return (l.X * x + l.Z * z) * (more * Mathf.Exp(-Mathf.Max(0f, r - hers) / fade) / r);
		}

		/// <summary>How much larger than hers a mesh may be for ours to grow with it.</summary>
		const float Most = 1.25f;

		sealed class Body { public Bounds Box; public Dictionary<string, Matrix4x4> Bones = new Dictionary<string, Matrix4x4>(); public string First; }
		static readonly Dictionary<string, Body> read = new Dictionary<string, Body>();

		/// <summary>Sculpted in the same mesh of hers as that one (what lies on the chest and back goes with the arms).</summary>
		static readonly Dictionary<string, string> Like = new Dictionary<string, string> { { "GearShellHelmet", "UpStuddedHelmet" }, { "GearShellArmor", "UpStuddedArmor" }, { "GearSerpentSuit", "UpStuddedArmor" }, { "GearShellGreaves", "UpStuddedGreaves" }, { "GearRunnerBoots", "UpStuddedGreaves" }, { "GearSpringBoots", "UpStuddedGreaves" }, { "OrePearlFlippers", "UpSwiftFlippers" }, { "OrePearlTank", "UpLargeAirTank" }, { "DeepHammerFins", "UpSwiftFlippers" }, { "DeepWhorlFins", "UpSwiftFlippers" }, { "DeepSawFins", "UpSwiftFlippers" }, { "DeepPaddleFins", "UpSwiftFlippers" }, { "DeepNautilusFins", "UpSwiftFlippers" }, { "DeepSquidTank", "UpLargeAirTank" }, { "DeepThunderTank", "UpLargeAirTank" }, { "DeepMosaTank", "UpLargeAirTank" }, { "DeepCrabTank", "UpLargeAirTank" }, { "DeepPlateTank", "UpLargeAirTank" } };

		static Body Of(string model)
		{
			Body b; string s, like; if (read.TryGetValue(model, out b)) return b; if (!Sculpted.TryGetValue(Like.TryGetValue(model, out like) ? like : model, out s)) return read[model] = null;
			string[] part = s.Split('|'); Func<string, float[]> nums = x => x.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(y => float.Parse(y, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
			float[] c = nums(part[0]), z = nums(part[1]); b = new Body { Box = new Bounds(new Vector3(c[0], c[1], c[2]), new Vector3(z[0], z[1], z[2])) };
			for (int i = 2; i < part.Length; i++)
			{
				string t = part[i].Trim(), name = t.Substring(0, t.IndexOf(' ')); float[] f = nums(t.Substring(name.Length)); Matrix4x4 m = Matrix4x4.identity; for (int k = 0; k < 12; k++) m[k / 4, k % 4] = f[k];
				b.Bones[name] = m; if (b.First == null) b.First = name;
			}
			return read[model] = b;
		}

		/// <summary>Our points, sculpted in her mesh, put where they belong in this one. Nothing happens for her own.</summary>
		/// <param name="no">Our joints: the numbers of Raft's bones.</param>
		internal static void Fit(string model, Mesh m, MonsterShape s, Transform[] bones, int[] no, Mesh raft)
		{
			Body b = Of(model); if (b == null || raft == null) return; Matrix4x4[] bind = raft.bindposes; var carry = new Matrix4x4[s.Joints.Length]; Matrix4x4 hers, first = Matrix4x4.identity; bool same = true;
			for (int i = 0; i < carry.Length; i++)
			{
				Transform bone = no[i] >= 0 && no[i] < bones.Length ? bones[no[i]] : null; if (bone == null || no[i] >= bind.Length || !b.Bones.TryGetValue(bone.name, out hers)) { carry[i] = Matrix4x4.identity; if (bone != null && b.Bones.TryGetValue(b.First, out hers)) { int f = Array.FindIndex(bones, x => x != null && x.name == b.First); if (f >= 0 && f < bind.Length) carry[i] = bind[f].inverse * hers; } continue; }
				carry[i] = bind[no[i]].inverse * hers; if (bone.name == b.First) first = carry[i];
			}
			// (arms and legs: her shape round each bone against theirs)
			var limbs = new Limb[carry.Length]; string whose = Whose(raft);
			for (int i = 0; i < carry.Length && b.Bones.Count > 1; i++)
			{
				Transform bone = no[i] >= 0 && no[i] < bones.Length ? bones[no[i]] : null; string h, t2; if (bone == null || no[i] >= bind.Length || !Shapes.TryGetValue("Female|" + bone.name, out h) || !Shapes.TryGetValue(whose + "|" + bone.name, out t2) || whose == "Female") continue;
				Matrix4x4 lies = bind[no[i]].inverse; limbs[i] = new Limb { At = lies.MultiplyPoint3x4(Vector3.zero), X = lies.MultiplyVector(Vector3.up).normalized, Y = lies.MultiplyVector(Vector3.right).normalized, Z = lies.MultiplyVector(Vector3.forward).normalized, Hers = h, Theirs = Wider(t2) }; same = false;
			}
			foreach (Matrix4x4 c in carry) for (int e = 0; e < 16; e++) if (Mathf.Abs(c[e] - Matrix4x4.identity[e]) > 0.001f) same = false;
			// (her box carried over: how much larger than that is this one? Never smaller: the body under it is not)
			Bounds box = new Bounds(first.MultiplyPoint3x4(b.Box.center), Vector3.zero); for (int i = 0; i < 8; i++) box.Encapsulate(first.MultiplyPoint3x4(b.Box.center + Vector3.Scale(b.Box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
			Bounds to = raft.bounds; Vector3 grow = Vector3.one, move = b.Bones.Count == 1 ? to.center - box.center : Vector3.zero; for (int a = 0; a < 3; a++) grow[a] = b.Bones.Count == 1 && box.size[a] > 1e-6f ? Mathf.Clamp(to.size[a] / box.size[a], 1f, Most) : 1f;
			if (same && (grow - Vector3.one).magnitude < 0.004f && move.magnitude < 0.002f * box.size.magnitude) return;
			Vector3[] p = m.vertices, n = m.normals; Vector4[] t = m.tangents;
			for (int v = 0; v < p.Length; v++)
			{
				Matrix4x4 sum = Matrix4x4.zero; float all = 0f; for (int k = 0; k < 4; k++) { float w = s.Weights[4 * v + k]; if (w <= 0f) continue; Matrix4x4 c = carry[s.Bones[4 * v + k]]; all += w; for (int e = 0; e < 16; e++) sum[e] += w * c[e]; }
				if (all <= 0f) continue; for (int e = 0; e < 16; e++) sum[e] /= all;
				p[v] = box.center + move + Vector3.Scale(sum.MultiplyPoint3x4(p[v]) - box.center, grow); Vector3 a = sum.inverse.transpose.MultiplyVector(n[v]); n[v] = new Vector3(a.x / grow.x, a.y / grow.y, a.z / grow.z).normalized;
				Vector3 push = Vector3.zero; for (int k = 0; k < 4; k++) { float w = s.Weights[4 * v + k]; Limb l = limbs[s.Bones[4 * v + k]]; if (w > 0f && l != null) push += w / all * Push(l, p[v]); } p[v] += push;
				Vector3 g = Vector3.Scale(sum.MultiplyVector(t[v]), grow).normalized; t[v] = new Vector4(g.x, g.y, g.z, t[v].w);
			}
			m.vertices = p; m.normals = n; m.tangents = t; m.RecalculateBounds();
		}
	}
}
