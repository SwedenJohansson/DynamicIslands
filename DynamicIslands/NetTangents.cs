using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The directions a net's pictures lie in (tangents), so a rock's relief is lit as it lies. The cave hills' nets had none: each took
	/// one fixed direction, turned with its object, and the rock over a bear cave's mouth, which stands turned as the den, was lit
	/// otherwise than the hill round it: a darker upright panel round the mouth with straight edges (12-31, Biome Seven, Caisson Yard).
	/// Plain sums, no Unity net touched: may run beside the game.
	/// </summary>
	public static class NetTangents
	{
		public static Vector4[] Of(IList<Vector3> v, IList<Vector3> n, IList<Vector2> uv, IList<int> t)
		{
			var a = new Vector3[v.Count]; var b = new Vector3[v.Count]; var got = new Vector4[v.Count];
			for (int f = 0; f + 2 < t.Count; f += 3)
			{
				int i = t[f], j = t[f + 1], k = t[f + 2];
				Vector3 e = v[j] - v[i], g = v[k] - v[i];
				Vector2 p = uv[j] - uv[i], q = uv[k] - uv[i];
				float r = p.x * q.y - q.x * p.y;
				if (r > -1e-12f && r < 1e-12f) continue;
				r = r > 0f ? 1f : -1f; // (each face by its size)
				Vector3 along = (e * q.y - g * p.y) * r, up = (g * p.x - e * q.x) * r;
				a[i] += along; a[j] += along; a[k] += along;
				b[i] += up; b[j] += up; b[k] += up;
			}
			for (int i = 0; i < got.Length; i++)
			{
				Vector3 m = n[i], x = a[i] - m * Vector3.Dot(m, a[i]);
				if (x.sqrMagnitude < 1e-12f) { x = Vector3.Cross(m, Mathf.Abs(m.y) < 0.9f ? Vector3.up : Vector3.right); if (x.sqrMagnitude < 1e-12f) x = Vector3.right; }
				x = x.normalized;
				got[i] = new Vector4(x.x, x.y, x.z, Vector3.Dot(Vector3.Cross(m, x), b[i]) < 0f ? -1f : 1f);
			}
			return got;
		}

		/// <summary>Faces wound against all three of their corners' directions turned over (lit from inside the hill they were black: Camp Blackwater's
		/// foot in the sea, 80 of them, 12-31). Gives how many.</summary>
		public static int TurnFronts(IList<Vector3> v, IList<Vector3> n, IList<int> t)
		{
			int turned = 0;
			for (int f = 0; f + 2 < t.Count; f += 3)
			{
				int i = t[f], j = t[f + 1], k = t[f + 2];
				Vector3 c = Vector3.Cross(v[j] - v[i], v[k] - v[i]);
				if (Vector3.Dot(c, n[i]) >= 0f || Vector3.Dot(c, n[j]) >= 0f || Vector3.Dot(c, n[k]) >= 0f) continue;
				t[f + 1] = k; t[f + 2] = j; turned++;
			}
			return turned;
		}

		/// <summary>The same for a net seen from both sides, its second half the first turned over.</summary>
		public static Vector4[] BothSides(Vector4[] one)
		{
			var two = new Vector4[one.Length * 2];
			for (int i = 0; i < one.Length; i++) { Vector4 t = one[i]; two[i] = t; t.w = -t.w; two[one.Length + i] = t; }
			return two;
		}
	}
}
