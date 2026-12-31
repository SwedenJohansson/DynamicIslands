using System;
using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The room each raft animal's body takes in each pose: squares of 5 cm with the lowest and highest point over them, own size, at 0,0,0, looking to +z.
	/// All it does in that pose is in it: breathing, the tail swinging and wagging, looking at a player to any side, paws that stand where the walk ended, turned or set
	/// down just now. Worked out beforehand (PetHullTable, written by tools/monsters "sculpt.sh hulls"): do that again when a model or a movement of an animal changes.
	/// </summary>
	public static partial class PetHulls
	{
		public sealed class Map { public Vector2[] Cell; public float[] Low, High; public Vector3 Mid, Size; public Vector2[] Feet; }
		public const float Grid = 0.05f;

		/// <summary>Where a point of the body is as the bones stand now.</summary>
		public static Vector3 Skinned(MonsterShape m, MonsterRig rig, int i) { Vector3 p = new Vector3(0f, 0f, 0f); for (int j = 0; j < 4; j++) { float w = m.Weights[4 * i + j]; if (w > 0f) p += rig.Point(m.Bones[4 * i + j], m.Points[i]) * w; } return p; }

		static readonly Vector3[] Aims = { new Vector3(-2f, 1.3f, 0.4f), new Vector3(2f, 1.3f, 0.4f), new Vector3(0f, 1.4f, 1.6f), new Vector3(-1f, 0.3f, 1.6f), new Vector3(1f, 0.3f, 1.6f), new Vector3(-1.5f, 1.3f, -1f), new Vector3(1.5f, 1.3f, -1f) };

		/// <summary>Works a map out as text: the points of the model, then x, z, low and high of each square (cm). Slow (seconds).</summary>
		public static string Make(string kind, MonsterShape s, PetMood pose, float walk)
		{
			var low = new SortedDictionary<int, float>(); var high = new Dictionary<int, float>();
			for (int run = 0; run < 14; run++)
			{
				// 0 alone, 1 with somebody to look at, 2 set down, 3-9 it stopped at some moment of its walk, 10-13 it turned where it stands
				PetMoves m = PetMoves.Make(kind, s); m.Ground = p => 0f; m.Awake = true; m.Glad = run == 0 ? 0.15f : 1f; m.Mood = PetMood.Stand; const float dt = 1f / 30f;
				if (run >= 3 && run < 10) { int n = 60 + run * 3; for (int i = n; i > 0; i--) { m.At = new Vector3(0f, 0f, -walk * i * dt); m.Step(dt); } m.At = new Vector3(0f, 0f, 0f); }
				if (run >= 10) { float from = run == 10 ? 60f : run == 11 ? -60f : run == 12 ? 130f : -130f; m.Yaw = from; for (int i = 0; i < 30; i++) m.Step(dt); while (Mathf.Abs(from) > 0.1f) { from -= Mathf.Sign(from) * Mathf.Min(Mathf.Abs(from), 150f * dt); m.Yaw = from; m.Step(dt); } m.Yaw = 0f; }
				bool stands = pose == PetMood.Stand; int begin = run == 2 && stands ? 3 : run < 3 && stands ? 60 : stands ? 24 : 45, end = run == 0 ? 1200 : run == 1 ? 7 * 90 : run == 2 ? 90 : 150; m.Mood = pose;
				for (int f = 1; f <= end; f++)
				{
					if (run == 1) { m.HasTarget = true; m.Target = Aims[(f - 1) / 90 % 7]; } m.Step(dt); if (f < begin || f % (run == 0 ? 5 : 3) != 0) continue;
					for (int i = 0; i < s.Points.Length; i++) { Vector3 p = Skinned(s, m.Rig, i); int key = ((int)Math.Floor(p.x / Grid) + 64) * 128 + (int)Math.Floor(p.z / Grid) + 64; float was; if (!low.TryGetValue(key, out was) || p.y < was) low[key] = p.y; if (!high.TryGetValue(key, out was) || p.y > was) high[key] = p.y; }
				}
			}
			var data = new byte[low.Count * 4]; int k = 0; foreach (var c in low) { data[k++] = (byte)(c.Key / 128); data[k++] = (byte)(c.Key % 128); data[k++] = (byte)Math.Max(0, Math.Floor(c.Value * 100f + 0.2f)); data[k++] = (byte)Math.Max(1, Math.Ceiling(high[c.Key] * 100f)); }
			return s.Points.Length + ":" + Convert.ToBase64String(data);
		}

		/// <summary>Null: made of another model.</summary>
		public static Map Read(string text, int points)
		{
			int colon = text.IndexOf(':'); if (text.Substring(0, colon) != points.ToString(System.Globalization.CultureInfo.InvariantCulture)) return null; byte[] d = Convert.FromBase64String(text.Substring(colon + 1)); int n = d.Length / 4;
			var m = new Map { Cell = new Vector2[n], Low = new float[n], High = new float[n] }; float x0 = 99f, x1 = -99f, z0 = 99f, z1 = -99f, y1 = 0f;
			for (int i = 0; i < n; i++) { float x = (d[4 * i] - 64 + 0.5f) * Grid, z = (d[4 * i + 1] - 64 + 0.5f) * Grid; m.Cell[i] = new Vector2(x, z); m.Low[i] = d[4 * i + 2] * 0.01f; m.High[i] = d[4 * i + 3] * 0.01f; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z); y1 = Mathf.Max(y1, m.High[i]); }
			m.Mid = new Vector3((x0 + x1) * 0.5f, y1 * 0.5f, (z0 + z1) * 0.5f); m.Size = new Vector3(x1 - x0 + Grid, y1, z1 - z0 + Grid);
			// (what touches the floor, farthest out to each side)
			var feet = new List<Vector2>(); var had = new HashSet<int>(); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f, far = 0f; int best = -1; for (int k = 0; k < n; k++) { if (m.Low[k] > 0.015f) continue; float e = m.Cell[k].x * Mathf.Sin(a) + m.Cell[k].y * Mathf.Cos(a); if (e > far) { far = e; best = k; } } if (best >= 0 && had.Add(best)) feet.Add(m.Cell[best]); }
			m.Feet = feet.ToArray(); return m;
		}
	}
}
