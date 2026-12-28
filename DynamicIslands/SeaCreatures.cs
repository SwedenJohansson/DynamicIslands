using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>One sea visitor (SeaVisitors' kinds), made of the mod's own shapes: nose along +z, its middle at 0. Looks only.</summary>
	public class SeaCreature : MonoBehaviour
	{
		int kind, part;
		float beat, turned;
		Transform head, tail, left, right;

		public static SeaCreature Make(Transform parent, int kind, float look, int part)
		{
			var go = new GameObject(SeaVisitors.Names[kind]);
			go.transform.SetParent(parent, false);
			SeaCreature c = go.AddComponent<SeaCreature>();
			c.kind = kind;
			c.part = part;
			c.beat = look * 10f;
			switch (kind)
			{
				case SeaVisitors.Penguins: c.Penguin(); break;
				case SeaVisitors.Narwhals: c.Narwhal(look); break;
				case SeaVisitors.FlyingFish: c.FlyingFish(); break;
				case SeaVisitors.Orcas: c.Orca(look); break;
				case SeaVisitors.Sailfish: c.Sailfish(look); break;
				case SeaVisitors.Sunfish: c.Sunfish(look); break;
				case SeaVisitors.Otters: c.Otter(look); break;
				default: c.Serpent(); break;
			}
			return c;
		}

		static Material Black { get { return SeaModels.Plain("Black", new Color(0.02f, 0.02f, 0.02f), 0.9f); } }
		static Mesh Ball { get { return SeaModels.Shared("SmallBall", () => { var z = new float[9]; var r = new float[9]; for (int i = 0; i < 9; i++) { z[i] = -Mathf.Cos(Mathf.PI * i / 8f); r[i] = Mathf.Max(0.002f, Mathf.Sin(Mathf.PI * i / 8f)); } return SeaModels.Turned(z, r, 12); }); } }

		void Penguin()
		{
			const float S = 1.35f;
			Color back = new Color(0.09f, 0.11f, 0.16f), white = new Color(0.96f, 0.96f, 0.93f), gold = new Color(1f, 0.72f, 0.16f);
			Material coat = SeaModels.Painted("PenguinCoat", 128, 64, 0.45f, (u, v) =>
			{
				Color c = Color.Lerp(back, white, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.48f, v)));
				return Color.Lerp(c, gold, v > 0.45f ? 0.6f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.98f, u)) : 0f);
			});
			Material face = SeaModels.Painted("PenguinHead", 64, 64, 0.45f, (u, v) =>
			{
				// (a golden patch behind each eye, the throat dark)
				float du = (u - 0.3f) / 0.24f, dv = (v - 0.52f) / 0.17f;
				return Color.Lerp(gold, back * 0.8f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1.05f, Mathf.Sqrt(du * du + dv * dv))));
			});
			Material bill = SeaModels.Painted("PenguinBill", 16, 16, 0.6f, (u, v) => v > 0.45f && v < 0.8f ? new Color(0.95f, 0.45f, 0.15f) : new Color(0.08f, 0.08f, 0.1f));
			Material foot = SeaModels.Plain("PenguinFoot", new Color(0.16f, 0.14f, 0.14f), 0.4f);
			SeaModels.Part(transform, "Body", SeaModels.Shared("PenguinBody", () => SeaModels.Turned(
				new[] { -0.56f, -0.5f, -0.38f, -0.22f, -0.04f, 0.14f, 0.28f, 0.39f, 0.46f }.Select(x => x * S).ToArray(),
				new[] { 0.015f, 0.07f, 0.135f, 0.182f, 0.2f, 0.19f, 0.155f, 0.115f, 0.085f }.Select(x => x * S).ToArray(), 16, 1.06f, 0.96f)), coat, Vector3.zero);
			head = new GameObject("Neck").transform;
			head.SetParent(transform, false);
			head.localPosition = new Vector3(0f, 0.01f, 0.4f) * S;
			SeaModels.Part(head, "Head", SeaModels.Shared("PenguinHeadMesh", () => SeaModels.Turned(
				new[] { -0.08f, -0.02f, 0.05f, 0.12f, 0.18f, 0.225f, 0.24f }.Select(x => x * S).ToArray(),
				new[] { 0.07f, 0.1f, 0.112f, 0.112f, 0.088f, 0.045f, 0.012f }.Select(x => x * S).ToArray(), 14)), face, Vector3.zero);
			SeaModels.Part(head, "Bill", SeaModels.Shared("PenguinBillMesh", () => SeaModels.Turned(
				new[] { 0.19f, 0.24f, 0.31f, 0.37f, 0.4f }.Select(x => x * S).ToArray(),
				new[] { 0.045f, 0.034f, 0.02f, 0.011f, 0.002f }.Select(x => x * S).ToArray(), 8, 0.85f, 1f, new[] { 0f, 0f, -0.004f, -0.012f, -0.02f }.Select(x => x * S).ToArray())), bill, Vector3.zero);
			for (int k = -1; k <= 1; k += 2)
			{
				Transform eye = SeaModels.Part(head, "Eye", Ball, Black, new Vector3(0.088f * k, 0.045f, 0.135f) * S);
				eye.localScale = Vector3.one * 0.016f * S;
				Transform wing = new GameObject(k < 0 ? "LeftFlipper" : "RightFlipper").transform;
				wing.SetParent(transform, false);
				wing.localPosition = new Vector3(0.17f * k, 0.01f, 0.2f) * S;
				Mesh blade = SeaModels.Shared("PenguinFlipper", () => SeaModels.Turned(
					new[] { 0f, 0.06f, 0.18f, 0.3f, 0.4f, 0.44f }.Select(x => x * S).ToArray(), new[] { 0.03f, 0.055f, 0.065f, 0.052f, 0.03f, 0.004f }.Select(x => x * S).ToArray(), 10, 1f, 0.22f));
				SeaModels.Part(wing, "Blade", blade, coat, Vector3.zero, Quaternion.Euler(0f, 118f * k, 0f));
				if (k < 0) left = wing; else right = wing;
				SeaModels.Part(transform, "Foot", SeaModels.Shared("PenguinFootMesh", () => SeaModels.Flat(new Vector3(0f, 0f, 0f), new Vector3(-0.06f, 0f, -0.16f) * S, new Vector3(0f, 0f, -0.19f) * S, new Vector3(0.06f, 0f, -0.16f) * S)),
					foot, new Vector3(0.06f * k, -0.05f, -0.46f) * S, Quaternion.Euler(0f, -10f * k, 0f));
			}
			SeaModels.Part(transform, "Tail", SeaModels.Shared("PenguinTail", () => SeaModels.Flat(new Vector3(0f, 0f, 0.05f) * S, new Vector3(-0.05f, 0f, -0.12f) * S, new Vector3(0.05f, 0f, -0.12f) * S)), foot, new Vector3(0f, 0.01f, -0.52f) * S);
		}

		/// <summary>One half of a whale's tail (k -1 left, 1 right).</summary>
		static Mesh Lobe(int k)
		{
			return SeaModels.Shared("NarwhalLobe" + k, () => SeaModels.Flat(new Vector3(0f, 0.01f, 0.1f), new Vector3(0.28f * k, 0f, 0f), new Vector3(0.62f * k, 0f, -0.2f), new Vector3(0.72f * k, 0f, -0.36f),
					new Vector3(0.5f * k, 0f, -0.42f), new Vector3(0.2f * k, 0f, -0.42f), new Vector3(0.02f * k, 0f, -0.3f)));
		}

		void Narwhal(float look)
		{
			Material hide = SeaModels.Painted("NarwhalHide", 256, 128, 0.6f, (u, v) =>
			{
				Color belly = new Color(0.9f, 0.9f, 0.87f), grey = new Color(0.66f, 0.68f, 0.7f), spot = new Color(0.24f, 0.26f, 0.31f);
				float n = SeaModels.Blotch(u, v * 0.6f, 44f, 5.2f), thick = Mathf.Lerp(0.42f, 0.86f, Mathf.InverseLerp(0.05f, 0.75f, v)) - 0.12f * Mathf.InverseLerp(0.75f, 1f, u);
				Color c = Color.Lerp(grey, belly, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.75f, v)));
				return Color.Lerp(c, spot, 0.85f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(thick, thick + 0.09f, n)));
			});
			Material fin = SeaModels.Painted("NarwhalFin", 32, 32, 0.55f, (u, v) => Color.Lerp(new Color(0.42f, 0.44f, 0.48f), new Color(0.2f, 0.21f, 0.26f), u));
			Material ivory = SeaModels.Painted("NarwhalTusk", 128, 32, 0.6f, (u, v) => Color.Lerp(new Color(0.95f, 0.9f, 0.78f), new Color(0.66f, 0.56f, 0.4f), Mathf.Pow(0.5f + 0.5f * Mathf.Sin((u * 13f + v) * 2f * Mathf.PI), 3f)));
			float size = Mathf.Lerp(0.92f, 1.1f, look);
			transform.localScale = Vector3.one * size;
			SeaModels.Part(transform, "Body", SeaModels.Shared("NarwhalBody", () => SeaModels.Turned(
				new[] { -1.15f, -0.8f, -0.3f, 0.3f, 0.9f, 1.4f, 1.78f, 2.02f, 2.16f, 2.22f },
				new[] { 0.4f, 0.5f, 0.6f, 0.64f, 0.62f, 0.57f, 0.5f, 0.4f, 0.24f, 0.02f }, 20, 1f, 0.96f, new[] { 0.02f, 0f, 0f, 0f, 0f, 0.01f, 0.03f, 0.04f, 0.03f, 0.02f })), hide, Vector3.zero);
			tail = new GameObject("Tail").transform;
			tail.SetParent(transform, false);
			tail.localPosition = new Vector3(0f, 0.02f, -1.1f);
			SeaModels.Part(tail, "Stem", SeaModels.Shared("NarwhalStem", () => SeaModels.Turned(
				new[] { -1.35f, -1.1f, -0.75f, -0.4f, -0.05f, 0.12f }, new[] { 0.05f, 0.1f, 0.19f, 0.3f, 0.4f, 0.4f }, 20, 0.86f, 1f)), hide, Vector3.zero);
			left = new GameObject("Fluke").transform;
			left.SetParent(tail, false);
			left.localPosition = new Vector3(0f, 0f, -1.2f);
			for (int k = -1; k <= 1; k += 2)
			{
				SeaModels.Part(left, "Lobe", Lobe(k), fin, Vector3.zero);
				SeaModels.Part(transform, "Flipper", SeaModels.Shared("NarwhalFlipper" + k, () => SeaModels.Flat(new Vector3(0f, 0f, 0.12f), new Vector3(0.24f * k, -0.05f, 0.02f), new Vector3(0.44f * k, -0.05f, -0.22f), new Vector3(0.36f * k, -0.05f, -0.36f), new Vector3(0.14f * k, 0f, -0.28f), new Vector3(0f, 0f, -0.16f))),
					fin, new Vector3(0.44f * k, -0.36f, 1.15f), Quaternion.Euler(0f, 0f, -18f * k));
				Transform eye = SeaModels.Part(transform, "Eye", Ball, Black, new Vector3(0.44f * k, 0.1f, 1.84f));
				eye.localScale = Vector3.one * 0.035f;
			}
			// (a low ridge where others have a fin)
			SeaModels.Part(transform, "Ridge", SeaModels.Shared("NarwhalRidge", () => SeaModels.Flat(new Vector3(0f, 0.55f, 0.1f), new Vector3(0f, 0.67f, -0.25f), new Vector3(0f, 0.58f, -0.8f), new Vector3(0f, 0.4f, -0.8f))), fin, Vector3.zero);
			// (the tusk grows out left of the middle, as it does)
			SeaModels.Part(transform, "Tusk", SeaModels.Shared("NarwhalTuskMesh", () => SeaModels.Turned(new[] { -0.15f, 0.3f, 0.8f, 1.3f, 1.7f, 1.9f }, new[] { 0.062f, 0.058f, 0.046f, 0.033f, 0.02f, 0.004f }, 10)), ivory, new Vector3(-0.07f, 0.03f, 2.1f), Quaternion.Euler(-3f, -1.5f, 0f));
		}

		void FlyingFish()
		{
			// (twice a real one: seen from the raft they were specks)
			transform.localScale = Vector3.one * 1.9f;
			Material scales = SeaModels.Painted("FlyingFish", 64, 64, 0.85f, (u, v) => Color.Lerp(new Color(0.07f, 0.2f, 0.46f), new Color(0.86f, 0.91f, 0.95f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.55f, v))));
			Material wing = SeaModels.Painted("FlyingFishWing", 64, 64, 0.7f, (u, v) => Color.Lerp(new Color(0.24f, 0.42f, 0.68f), new Color(0.72f, 0.84f, 0.94f), Mathf.Clamp01(u * 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(v * 25f)))));
			SeaModels.Part(transform, "Body", SeaModels.Shared("FlyingFishBody", () => SeaModels.Turned(
				new[] { -0.3f, -0.24f, -0.14f, 0f, 0.12f, 0.22f, 0.28f, 0.31f }, new[] { 0.014f, 0.024f, 0.045f, 0.062f, 0.064f, 0.052f, 0.03f, 0.004f }, 12, 0.85f, 1f)), scales, Vector3.zero);
			for (int k = -1; k <= 1; k += 2)
			{
				Transform w = SeaModels.Part(transform, k < 0 ? "LeftWing" : "RightWing", SeaModels.Shared("FlyingFishWing" + k, () => SeaModels.Flat(new Vector3(0f, 0f, 0.02f), new Vector3(0.2f * k, 0.02f, 0.05f), new Vector3(0.38f * k, 0.03f, 0f), new Vector3(0.4f * k, 0.03f, -0.07f),
					new Vector3(0.3f * k, 0.02f, -0.14f), new Vector3(0.15f * k, 0f, -0.16f), new Vector3(0f, 0f, -0.07f))), wing, new Vector3(0.045f * k, 0.03f, 0.13f));
				if (k < 0) left = w; else right = w;
				SeaModels.Part(transform, "RearWing", SeaModels.Shared("FlyingFishRear" + k, () => SeaModels.Flat(new Vector3(0f, 0f, 0.01f), new Vector3(0.13f * k, 0f, -0.03f), new Vector3(0.13f * k, 0f, -0.08f), new Vector3(0f, 0f, -0.05f))), wing, new Vector3(0.03f * k, -0.01f, -0.12f));
				Transform eye = SeaModels.Part(transform, "Eye", Ball, Black, new Vector3(0.034f * k, 0.012f, 0.245f));
				eye.localScale = Vector3.one * 0.013f;
			}
			tail = SeaModels.Part(transform, "Tail", SeaModels.Shared("FlyingFishTail", () => SeaModels.Flat(new Vector3(0f, 0f, 0.02f), new Vector3(0f, 0.1f, -0.1f), new Vector3(0f, 0.09f, -0.13f), new Vector3(0f, 0.01f, -0.05f), new Vector3(0f, -0.14f, -0.17f), new Vector3(0f, -0.13f, -0.12f))), wing, new Vector3(0f, 0f, -0.28f));
		}

		#region The five of 12-25

		static float Step01(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }
		/// <summary>How far (1 = on its edge) a spot of the skin is from the middle of an oval.</summary>
		static float Oval(float u, float v, float cu, float cv, float du, float dv) { float a = (u - cu) / du, b = (v - cv) / dv; return Mathf.Sqrt(a * a + b * b); }
		static readonly Quaternion Upright = Quaternion.Euler(-90f, 0f, 0f);

		Transform Joint(string name, Transform parent, Vector3 at) { Transform t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = at; return t; }
		static void Dot(Transform parent, string name, Material m, Vector3 at, Vector3 size) { SeaModels.Part(parent, name, Ball, m, at).localScale = size; }
		static void Dot(Transform parent, string name, Material m, Vector3 at, float size) { Dot(parent, name, m, at, Vector3.one * size); }

		void Orca(float look)
		{
			Color black = new Color(0.04f, 0.045f, 0.06f), white = new Color(0.95f, 0.95f, 0.93f), saddle = new Color(0.42f, 0.45f, 0.5f);
			Material skin = SeaModels.Painted("OrcaSkin", 256, 128, 0.75f, (u, v) =>
			{
				float q = (u - 0.16f) / 0.09f, edge = 0.74f - 0.12f * Step01(0.72f, 0.9f, u) - 0.16f * Mathf.Exp(-q * q);
				Color c = Color.Lerp(black, white, Step01(edge - 0.012f, edge + 0.012f, v));
				c = Color.Lerp(c, white, 1f - Step01(0.9f, 1.08f, Oval(u, v, 0.8f, 0.4f, 0.055f, 0.06f)));
				return Color.Lerp(c, saddle, 0.8f * (1f - Step01(0.6f, 1.1f, Oval(u, v, 0.36f, 0f, 0.09f, 0.2f))));
			});
			Material plain = SeaModels.Plain("OrcaBlack", black, 0.75f);
			transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1.08f, look);
			SeaModels.Part(transform, "Body", SeaModels.Shared("OrcaBody", () => SeaModels.Turned(new[] { -1.9f, -1.2f, -0.4f, 0.4f, 1.2f, 1.9f, 2.4f, 2.8f, 3.02f, 3.1f },
				new[] { 0.5f, 0.72f, 0.88f, 0.93f, 0.86f, 0.72f, 0.56f, 0.36f, 0.17f, 0.02f }, 22, 0.95f, 1f, new[] { 0.05f, 0.02f, 0f, 0f, 0f, 0f, -0.02f, -0.05f, -0.07f, -0.08f })), skin, Vector3.zero);
			tail = Joint("Tail", transform, new Vector3(0f, 0.05f, -1.8f));
			SeaModels.Part(tail, "Stem", SeaModels.Shared("OrcaStem", () => SeaModels.Turned(new[] { -1.75f, -1.4f, -1f, -0.5f, 0f, 0.12f }, new[] { 0.07f, 0.13f, 0.24f, 0.38f, 0.5f, 0.5f }, 20, 0.8f, 1f)), plain, Vector3.zero);
			left = Joint("Fluke", tail, new Vector3(0f, 0f, -1.6f));
			for (int k = -1; k <= 1; k += 2)
			{
				SeaModels.Part(left, "Lobe", Lobe(k), plain, Vector3.zero).localScale = Vector3.one * 1.6f;
				SeaModels.Part(transform, "Flipper", SeaModels.Shared("OrcaFlipper", () => SeaModels.Turned(new[] { 0f, 0.15f, 0.5f, 0.9f, 1.15f, 1.25f }, new[] { 0.14f, 0.27f, 0.38f, 0.36f, 0.2f, 0.02f }, 12, 0.16f, 1f, new[] { 0f, 0f, 0.05f, 0.12f, 0.2f, 0.25f })),
					plain, new Vector3(0.7f * k, -0.45f, 1.35f), Quaternion.Euler(15f, 110f * k, -100f * k));
				Dot(transform, "Eye", Black, new Vector3(0.6f * k, 0.03f, 2.2f), 0.045f);
			}
			SeaModels.Part(transform, "Fin", SeaModels.Shared("OrcaFin", () => SeaModels.Turned(new[] { 0f, 0.3f, 0.7f, 1.1f, 1.4f, 1.5f }, new[] { 0.52f, 0.42f, 0.3f, 0.19f, 0.09f, 0.01f }, 14, 0.13f, 1f, new[] { 0f, 0.08f, 0.2f, 0.36f, 0.5f, 0.56f })),
				plain, new Vector3(0f, 0.8f, 0.35f), Upright);
		}

		void Sailfish(float look)
		{
			Color dark = new Color(0.05f, 0.13f, 0.33f), silver = new Color(0.82f, 0.88f, 0.92f), bars = new Color(0.35f, 0.62f, 0.86f);
			Material skin = SeaModels.Painted("SailfishSkin", 128, 64, 0.85f, (u, v) => Color.Lerp(Color.Lerp(dark, silver, Step01(0.42f, 0.62f, v)), bars, Mathf.Sin(u * 60f) > 0.72f ? 0.55f * (1f - Step01(0.5f, 0.7f, v)) : 0f));
			Material sail = SeaModels.Painted("SailfishSail", 128, 64, 0.7f, (u, v) => Color.Lerp(Color.Lerp(new Color(0.13f, 0.25f, 0.62f), new Color(0.05f, 0.08f, 0.28f), Mathf.Pow(0.5f + 0.5f * Mathf.Sin(v * 70f), 4f) * 0.7f),
				new Color(0.03f, 0.05f, 0.18f), 0.8f * Step01(0.66f, 0.74f, SeaModels.Blotch(u, v, 16f, 2.2f))));
			Material plain = SeaModels.Plain("SailfishDark", dark, 0.7f);
			transform.localScale = Vector3.one * Mathf.Lerp(1.05f, 1.35f, look);
			SeaModels.Part(transform, "Body", SeaModels.Shared("SailfishBody", () => SeaModels.Turned(new[] { -1.15f, -0.8f, -0.3f, 0.2f, 0.6f, 0.9f, 1.08f, 1.2f }, new[] { 0.045f, 0.1f, 0.19f, 0.24f, 0.23f, 0.17f, 0.1f, 0.04f }, 16, 0.6f, 1f)), skin, Vector3.zero);
			SeaModels.Part(transform, "Sword", SeaModels.Shared("SailfishSword", () => SeaModels.Turned(new[] { -0.05f, 0.3f, 0.6f, 0.85f }, new[] { 0.045f, 0.03f, 0.017f, 0.003f }, 8)), plain, new Vector3(0f, 0.02f, 1.17f), Quaternion.Euler(-3f, 0f, 0f));
			SeaModels.Part(transform, "Sail", SeaModels.Shared("SailfishSailMesh", () => SeaModels.Flat(new Vector3(0f, 0.16f, 0.62f), new Vector3(0f, 0.62f, 0.62f), new Vector3(0f, 0.9f, 0.42f), new Vector3(0f, 0.98f, 0.1f), new Vector3(0f, 0.9f, -0.25f), new Vector3(0f, 0.62f, -0.58f), new Vector3(0f, 0.12f, -0.72f))), sail, Vector3.zero);
			tail = Joint("Tail", transform, new Vector3(0f, 0f, -1.12f));
			for (int k = -1; k <= 1; k += 2)
			{
				SeaModels.Part(tail, "Lobe", SeaModels.Shared("SailfishLobe" + k, () => SeaModels.Flat(new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0.3f * k, -0.16f), new Vector3(0f, 0.62f * k, -0.42f), new Vector3(0f, 0.58f * k, -0.48f), new Vector3(0f, 0.2f * k, -0.3f), new Vector3(0f, 0f, -0.18f))), plain, Vector3.zero);
				SeaModels.Part(transform, "SideFin", SeaModels.Shared("SailfishSide" + k, () => SeaModels.Flat(new Vector3(0f, 0f, 0.05f), new Vector3(0.12f * k, -0.1f, -0.1f), new Vector3(0.3f * k, -0.22f, -0.42f), new Vector3(0.05f * k, -0.06f, -0.12f))), plain, new Vector3(0.1f * k, -0.08f, 0.55f));
				Dot(transform, "Eye", SeaModels.Plain("SailfishEye", new Color(0.9f, 0.85f, 0.6f), 0.9f), new Vector3(0.082f * k, 0.05f, 0.98f), 0.04f);
				Dot(transform, "Pupil", Black, new Vector3(0.1f * k, 0.05f, 0.985f), 0.027f);
			}
		}

		void Sunfish(float look)
		{
			Color grey = new Color(0.5f, 0.55f, 0.6f), pale = new Color(0.84f, 0.86f, 0.85f), dark = new Color(0.27f, 0.31f, 0.37f);
			Material skin = SeaModels.Painted("SunfishSkin", 128, 128, 0.6f, (u, v) =>
			{
				Color c = Color.Lerp(grey, pale, Step01(0.35f, 0.85f, v));
				c = Color.Lerp(c, dark, 0.55f * Step01(0.6f, 0.75f, SeaModels.Blotch(u, v, 9f, 1.3f)) * (1f - v * 0.6f));
				return Color.Lerp(c, pale, 0.6f * Step01(0.7f, 0.8f, SeaModels.Blotch(u, v, 20f, 6.1f)));
			});
			Material fin = SeaModels.Painted("SunfishFin", 64, 32, 0.5f, (u, v) => Color.Lerp(dark, grey, 0.5f + 0.5f * Mathf.Sin(v * 40f)));
			transform.localScale = Vector3.one * Mathf.Lerp(1.05f, 1.35f, look);
			SeaModels.Part(transform, "Body", SeaModels.Shared("SunfishBody", () => SeaModels.Turned(new[] { -0.96f, -0.94f, -0.7f, -0.3f, 0.1f, 0.5f, 0.8f, 0.95f, 1.02f }, new[] { 0.02f, 0.62f, 0.76f, 0.88f, 0.9f, 0.74f, 0.46f, 0.26f, 0.1f }, 24, 0.3f, 1f)), skin, Vector3.zero);
			SeaModels.Part(transform, "Rudder", SeaModels.Shared("SunfishRudder", () => SeaModels.Turned(new[] { -0.2f, -0.12f, 0f, 0.1f }, new[] { 0.3f, 0.66f, 0.7f, 0.62f }, 20, 0.07f, 1f)), fin, new Vector3(0f, 0f, -0.95f));
			Dot(transform, "Mouth", SeaModels.Plain("SunfishMouth", new Color(0.12f, 0.08f, 0.09f), 0.4f), new Vector3(0f, 0f, 1f), new Vector3(0.045f, 0.07f, 0.05f));
			Mesh blade = SeaModels.Shared("SunfishBlade", () => SeaModels.Turned(new[] { 0f, 0.2f, 0.6f, 1f, 1.25f, 1.35f }, new[] { 0.34f, 0.33f, 0.26f, 0.18f, 0.1f, 0.01f }, 12, 0.13f, 1f, new[] { 0f, 0.03f, 0.12f, 0.25f, 0.36f, 0.42f }));
			// (the fin above and the one below swing the same way: that is how it swims)
			left = Joint("FinAbove", transform, new Vector3(0f, 0.68f, -0.55f));
			SeaModels.Part(left, "Blade", blade, fin, Vector3.zero, Upright);
			right = Joint("FinBelow", transform, new Vector3(0f, -0.68f, -0.55f));
			SeaModels.Part(right, "Blade", blade, fin, Vector3.zero, Quaternion.Euler(0f, 0f, 180f) * Upright);
			for (int k = -1; k <= 1; k += 2)
			{
				Dot(transform, "Eye", SeaModels.Plain("SunfishEye", new Color(0.9f, 0.9f, 0.86f), 0.8f), new Vector3(0.195f * k, 0.12f, 0.68f), new Vector3(0.05f, 0.105f, 0.105f));
				Dot(transform, "Pupil", Black, new Vector3(0.222f * k, 0.12f, 0.685f), new Vector3(0.04f, 0.07f, 0.07f));
				SeaModels.Part(transform, "SideFin", SeaModels.Shared("SunfishSide", () => SeaModels.Turned(new[] { 0f, 0.1f, 0.25f, 0.33f }, new[] { 0.08f, 0.13f, 0.1f, 0.01f }, 8, 0.15f, 1f)), fin, new Vector3(0.26f * k, -0.05f, 0.25f), Quaternion.Euler(0f, 140f * k, 0f));
			}
		}

		void Otter(float look)
		{
			Color brown = new Color(0.33f, 0.2f, 0.12f), belly = new Color(0.52f, 0.36f, 0.24f), cream = new Color(0.86f, 0.76f, 0.62f);
			Material fur = SeaModels.Painted("OtterFur", 128, 64, 0.35f, (u, v) => Color.Lerp(Color.Lerp(belly, brown, Step01(0.2f, 0.6f, v)), brown * 0.75f, 0.35f * SeaModels.Blotch(u, v, 30f, 4.4f)));
			Material face = SeaModels.Painted("OtterFace", 64, 64, 0.35f, (u, v) => Color.Lerp(brown, cream, Step01(0.42f, 0.62f, u + 0.1f * Mathf.Cos(v * 2f * Mathf.PI))));
			Material plain = SeaModels.Plain("OtterBrown", brown, 0.35f), muzzle = SeaModels.Plain("OtterMuzzle", cream, 0.35f), web = SeaModels.Plain("OtterFeet", brown * 0.8f, 0.35f);
			Material shell = SeaModels.Painted("OtterShell", 32, 16, 0.6f, (u, v) => Color.Lerp(new Color(0.95f, 0.62f, 0.45f), new Color(0.98f, 0.88f, 0.78f), 0.5f + 0.5f * Mathf.Sin(u * 50f)));
			transform.localScale = Vector3.one * Mathf.Lerp(1.1f, 1.35f, look);
			// (it lies on its back: its belly is up, the head leads)
			SeaModels.Part(transform, "Body", SeaModels.Shared("OtterBody", () => SeaModels.Turned(new[] { -0.62f, -0.55f, -0.35f, -0.05f, 0.25f, 0.45f, 0.58f }, new[] { 0.03f, 0.13f, 0.2f, 0.235f, 0.22f, 0.17f, 0.12f }, 18, 1.1f, 0.85f)), fur, Vector3.zero);
			head = Joint("Neck", transform, new Vector3(0f, 0.1f, 0.68f));
			SeaModels.Part(head, "Head", SeaModels.Shared("OtterHead", () => SeaModels.Turned(new[] { -0.17f, -0.13f, -0.04f, 0.06f, 0.13f, 0.19f, 0.22f }, new[] { 0.03f, 0.11f, 0.165f, 0.165f, 0.125f, 0.07f, 0.01f }, 16, 1.08f, 1f)), face, Vector3.zero);
			Dot(head, "Nose", Black, new Vector3(0f, 0.035f, 0.215f), new Vector3(0.034f, 0.024f, 0.02f));
			for (int k = -1; k <= 1; k += 2)
			{
				Dot(head, "Eye", Black, new Vector3(0.075f * k, 0.06f, 0.135f), 0.021f);
				Dot(head, "Ear", plain, new Vector3(0.145f * k, 0.1f, -0.02f), new Vector3(0.035f, 0.04f, 0.025f));
				Dot(head, "Cheek", muzzle, new Vector3(0.04f * k, -0.015f, 0.18f), new Vector3(0.05f, 0.042f, 0.04f));
				SeaModels.Part(transform, "Arm", SeaModels.Shared("OtterArm", () => SeaModels.Turned(new[] { 0f, 0.08f, 0.2f, 0.27f, 0.3f }, new[] { 0.05f, 0.06f, 0.05f, 0.045f, 0.01f }, 10)), fur, new Vector3(0.17f * k, 0.12f, 0.34f), Quaternion.Euler(-28f, -132f * k, 0f));
				Transform foot = Joint(k < 0 ? "LeftFoot" : "RightFoot", transform, new Vector3(0.1f * k, 0.08f, -0.52f));
				SeaModels.Part(foot, "Web", SeaModels.Shared("OtterFoot", () => SeaModels.Turned(new[] { 0f, 0.08f, 0.2f, 0.27f }, new[] { 0.035f, 0.075f, 0.085f, 0.01f }, 10, 1f, 0.3f)), web, Vector3.zero, Quaternion.Euler(-50f, 180f - 14f * k, 0f));
				if (k < 0) left = foot; else right = foot;
			}
			tail = Joint("Tail", transform, new Vector3(0f, -0.02f, -0.55f));
			SeaModels.Part(tail, "Stem", SeaModels.Shared("OtterTail", () => SeaModels.Turned(new[] { -0.42f, -0.36f, -0.15f, 0f }, new[] { 0.01f, 0.05f, 0.075f, 0.09f }, 10, 1f, 0.45f)), fur, Vector3.zero);
			SeaModels.Part(transform, "Shell", SeaModels.Shared("OtterShellMesh", () => SeaModels.Turned(new[] { -0.1f, -0.07f, 0f, 0.07f, 0.1f }, new[] { 0.005f, 0.07f, 0.1f, 0.07f, 0.005f }, 10, 1f, 0.45f)), shell, new Vector3(0f, 0.27f, 0.13f));
		}

		/// <summary>The serpent comes in parts, each following the one before: 0 the neck and head, 1-3 its humps, 4 the tail.</summary>
		void Serpent()
		{
			Color teal = new Color(0.05f, 0.38f, 0.4f), cream = new Color(0.93f, 0.86f, 0.62f);
			Material skin = SerpentSkin();
			Material fin = SeaModels.Painted("SerpentFin", 32, 32, 0.5f, (u, v) => Color.Lerp(new Color(0.96f, 0.45f, 0.25f), new Color(1f, 0.75f, 0.4f), u));
			if (part == 0)
			{
				Material face = SeaModels.Painted("SerpentFace", 128, 64, 0.7f, (u, v) => Mathf.Abs(v - 0.64f) < 0.014f && u > 0.42f ? new Color(0.05f, 0.1f, 0.12f) : v > 0.64f ? cream : teal);
				Material horn = SeaModels.Plain("SerpentHorn", cream, 0.5f), white = SeaModels.Plain("SerpentEye", new Color(0.98f, 0.93f, 0.7f), 0.85f);
				tail = Joint("Neck", transform, new Vector3(0f, -1.2f, 0f));
				SeaModels.Part(tail, "Skin", SeaModels.Shared("SerpentNeck", () => SeaModels.Turned(new[] { -0.3f, 0f, 0.6f, 1.2f, 1.8f, 2.3f, 2.6f }, new[] { 0.46f, 0.45f, 0.4f, 0.34f, 0.29f, 0.26f, 0.24f }, 18, 1f, 1f,
					new[] { 0.26f, 0.29f, 0.3f, 0.24f, 0.08f, -0.12f, -0.26f })), skin, new Vector3(0f, 1.2f, 0f), Upright);
				Vector2[] spikes = { new Vector2(2.35f, -0.18f), new Vector2(1.9f, -0.36f), new Vector2(1.4f, -0.58f), new Vector2(0.85f, -0.71f), new Vector2(0.3f, -0.74f) };
				foreach (Vector2 s in spikes) SeaModels.Part(tail, "Spike", SeaModels.Shared("SerpentSpike", () => SeaModels.Flat(new Vector3(0f, 0.14f, 0f), new Vector3(0f, 0.05f, -0.27f), new Vector3(0f, -0.16f, 0.02f))), fin, new Vector3(0f, s.x + 1.2f, s.y + 0.1f));
				head = Joint("Head", tail, new Vector3(0f, 3.82f, 0.28f));
				SeaModels.Part(head, "Skull", SeaModels.Shared("SerpentHead", () => SeaModels.Turned(new[] { -0.4f, -0.3f, -0.08f, 0.2f, 0.5f, 0.75f, 0.88f, 0.93f }, new[] { 0.03f, 0.2f, 0.3f, 0.3f, 0.235f, 0.215f, 0.15f, 0.02f }, 18, 1f, 0.88f, new[] { 0f, 0f, 0.02f, 0.02f, -0.03f, -0.05f, -0.06f, -0.06f })), face, Vector3.zero);
				for (int k = -1; k <= 1; k += 2)
				{
					Dot(head, "Eye", white, new Vector3(0.2f * k, 0.17f, 0.24f), 0.12f);
					Dot(head, "Pupil", Black, new Vector3(0.262f * k, 0.185f, 0.29f), new Vector3(0.055f, 0.08f, 0.07f));
					Dot(head, "Nostril", Black, new Vector3(0.09f * k, 0.09f, 0.84f), 0.026f);
					SeaModels.Part(head, "Horn", SeaModels.Shared("SerpentHornMesh", () => SeaModels.Turned(new[] { 0f, 0.15f, 0.3f, 0.36f }, new[] { 0.05f, 0.04f, 0.045f, 0.01f }, 8)), horn, new Vector3(0.11f * k, 0.24f, -0.05f), Quaternion.Euler(-70f, -12f * k, 0f));
					SeaModels.Part(head, "Ear", SeaModels.Shared("SerpentEar" + k, () => SeaModels.Flat(new Vector3(0f, 0f, 0f), new Vector3(0.3f * k, 0.28f, -0.1f), new Vector3(0.46f * k, 0.1f, -0.22f), new Vector3(0.4f * k, -0.12f, -0.25f), new Vector3(0.2f * k, -0.16f, -0.12f))), fin, new Vector3(0.24f * k, 0.05f, -0.12f));
				}
				return;
			}
			if (part < 4)
			{
				transform.localScale = Vector3.one * (1.1f - 0.1f * part);
				Func<float, float> arch = z => 0.5f * (Mathf.Cos(1.85f * z) - 1f);
				for (int k = -1; k <= 1; k++)
				{
					float z = 0.5f * k, y = arch(z);
					SeaModels.Part(transform, "Spike", SeaModels.Shared("SerpentHumpSpike" + k, () => SeaModels.Flat(new Vector3(0f, 0.28f + y, z + 0.24f), new Vector3(0f, 0.78f + y, z - 0.12f), new Vector3(0f, 0.28f + y, z - 0.24f))), fin, Vector3.zero);
				}
				return;
			}
			tail = Joint("Tail", transform, Vector3.zero);
			for (int k = -1; k <= 1; k += 2)
				SeaModels.Part(tail, "Fin", SeaModels.Shared("SerpentTailFin" + k, () => SeaModels.Flat(new Vector3(0f, 0f, 0.1f), new Vector3(0.3f * k, 0f, -0.1f), new Vector3(0.5f * k, 0f, -0.5f), new Vector3(0.22f * k, 0f, -0.42f), new Vector3(0f, 0f, -0.3f))), fin, new Vector3(0f, 0f, -1.65f));
		}

		/// <summary>Where the serpent's long body goes through this part (world places, from the head's side to the tail's).</summary>
		internal void Through(List<Vector3> way)
		{
			if (part == 0) { way.Add(tail.TransformPoint(0f, 1.1f, -0.27f)); way.Add(tail.TransformPoint(0f, 0.55f, -0.42f)); }
			else if (part < 4) way.Add(transform.position);
			else { way.Add(tail.TransformPoint(0f, 0f, 0.4f)); way.Add(tail.TransformPoint(0f, 0f, -0.7f)); way.Add(tail.TransformPoint(0f, 0f, -1.7f)); }
		}

		internal static Material SerpentSkin()
		{
			Color teal = new Color(0.05f, 0.38f, 0.4f), deep = new Color(0.03f, 0.22f, 0.29f), green = new Color(0.25f, 0.68f, 0.6f), cream = new Color(0.93f, 0.86f, 0.62f);
			return SeaModels.Painted("SerpentSkin", 128, 128, 0.7f, (u, v) =>
			{
				if (v > 0.66f) return Color.Lerp(cream, cream * 0.72f, Mathf.Pow(0.5f + 0.5f * Mathf.Sin(u * 75f), 6f));
				return Color.Lerp(Color.Lerp(teal, deep, Step01(0.5f, 0.7f, SeaModels.Blotch(u, v, 10f, 7.7f))), green, 0.7f * Step01(0.66f, 0.76f, SeaModels.Blotch(u, v, 22f, 3.9f)));
			});
		}

		#endregion

		// (x, y, z, radius) in its own space: what a hit can reach
		static readonly Vector4[][] balls =
		{
			new[] { new Vector4(0f, 0f, -0.35f, 0.24f), new Vector4(0f, 0f, 0.1f, 0.3f), new Vector4(0f, 0.05f, 0.62f, 0.22f) },
			new[] { new Vector4(0f, 0f, -1.8f, 0.3f), new Vector4(0f, 0f, -0.9f, 0.5f), new Vector4(0f, 0f, 0f, 0.64f), new Vector4(0f, 0f, 0.9f, 0.62f), new Vector4(0f, 0f, 1.7f, 0.5f) },
			new[] { new Vector4(0f, 0f, 0f, 0.28f) },
			new[] { new Vector4(0f, 0f, -2.8f, 0.4f), new Vector4(0f, 0f, -1.6f, 0.65f), new Vector4(0f, 0f, -0.3f, 0.9f), new Vector4(0f, 0f, 1f, 0.9f), new Vector4(0f, 0f, 2.2f, 0.65f), new Vector4(0f, 1.4f, 0.1f, 0.45f) },
			new[] { new Vector4(0f, 0f, -0.8f, 0.2f), new Vector4(0f, 0f, 0f, 0.28f), new Vector4(0f, 0f, 0.75f, 0.24f), new Vector4(0f, 0.55f, 0f, 0.42f) },
			new[] { new Vector4(0f, 0f, 0f, 0.78f), new Vector4(0f, 0f, 0.65f, 0.4f), new Vector4(0f, 1.2f, -0.7f, 0.35f) },
			new[] { new Vector4(0f, 0f, -0.35f, 0.24f), new Vector4(0f, 0f, 0.1f, 0.28f), new Vector4(0f, 0.1f, 0.7f, 0.22f) },
			new[] { new Vector4(0f, 0.2f, -0.35f, 0.55f), new Vector4(0f, 1f, -0.35f, 0.48f), new Vector4(0f, 1.8f, -0.12f, 0.42f), new Vector4(0f, 2.6f, 0.45f, 0.45f) },
		};
		static readonly Vector4[] hump = { new Vector4(0f, 0f, 0f, 0.55f), new Vector4(0f, -0.35f, 0.8f, 0.5f), new Vector4(0f, -0.35f, -0.8f, 0.5f) }, tailEnd = { new Vector4(0f, 0f, 0f, 0.35f), new Vector4(0f, 0.6f, -0.9f, 0.3f) };

		/// <summary>Its body as balls (world place, radius).</summary>
		internal void Spheres(List<Vector4> list)
		{
			float k = transform.lossyScale.x;
			foreach (Vector4 b in kind != SeaVisitors.Serpent || part == 0 ? balls[kind] : part < 4 ? hump : tailEnd)
			{
				Vector3 p = transform.TransformPoint(new Vector3(b.x, b.y, b.z));
				list.Add(new Vector4(p.x, p.y, p.z, b.w * k + 0.1f));
			}
		}

		/// <summary>One frame: flap 0..1 how hard it beats, nod degrees the head is up, raft the turn (degrees) to the raft.</summary>
		public void Move(float flap, float nod, float raft, float dt)
		{
			if (kind == SeaVisitors.Penguins)
			{
				beat += dt * Mathf.Lerp(3f, 11f, flap);
				float a = Mathf.Sin(beat) * Mathf.Lerp(10f, 34f, flap);
				left.localRotation = Quaternion.Euler(0f, 0f, -a);
				right.localRotation = Quaternion.Euler(0f, 0f, a);
				head.localRotation = Quaternion.Euler(-nod, nod > 1f ? 14f * Mathf.Sin(beat * 0.23f) : 0f, 0f);
			}
			else if (kind == SeaVisitors.Narwhals || kind == SeaVisitors.Orcas)
			{
				beat += dt * Mathf.Lerp(1.2f, 2.8f, flap);
				tail.localRotation = Quaternion.Euler(Mathf.Sin(beat) * 11f, 0f, 0f);
				left.localRotation = Quaternion.Euler(Mathf.Sin(beat - 0.9f) * 22f, 0f, 0f);
			}
			else if (kind == SeaVisitors.Sailfish)
			{
				beat += dt * Mathf.Lerp(6f, 20f, flap);
				tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(beat) * Mathf.Lerp(8f, 26f, flap), 0f);
			}
			else if (kind == SeaVisitors.Sunfish)
			{
				beat += dt * Mathf.Lerp(1f, 2.4f, flap);
				float a = Mathf.Sin(beat) * Mathf.Lerp(8f, 26f, flap);
				left.localRotation = Quaternion.Euler(0f, 0f, a);
				right.localRotation = Quaternion.Euler(0f, 0f, -a);
			}
			else if (kind == SeaVisitors.Otters)
			{
				beat += dt * Mathf.Lerp(2f, 8f, flap);
				head.localRotation = Quaternion.Euler(-52f - nod, 9f * Mathf.Sin(beat * 0.31f), 0f);
				left.localRotation = Quaternion.Euler(Mathf.Sin(beat) * 18f, 0f, 0f);
				right.localRotation = Quaternion.Euler(-Mathf.Sin(beat) * 18f, 0f, 0f);
				tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(beat * 0.5f) * 16f, 0f);
			}
			else if (kind == SeaVisitors.Serpent)
			{
				beat += dt;
				if (part == 0)
				{
					// (the neck sways, the head turns to the raft and nods)
					tail.localRotation = Quaternion.Euler(4f * Mathf.Sin(beat * 0.8f), 0f, 5f * Mathf.Sin(beat * 0.55f));
					turned = Mathf.LerpAngle(turned, Mathf.Clamp(raft, -65f, 65f) * (0.75f + 0.25f * Mathf.Sin(beat * 0.3f)), 1f - Mathf.Exp(-1.5f * dt));
					head.localRotation = Quaternion.Euler(8f + 6f * Mathf.Sin(beat * 1.3f), turned, 0f);
				}
				else if (part == 4) tail.localRotation = Quaternion.Euler(38f + 9f * Mathf.Sin(beat * 1.5f), 14f * Mathf.Sin(beat * 1.1f), 0f);
			}
			else
			{
				beat += dt * Mathf.Lerp(14f, 60f, flap);
				float a = 8f + Mathf.Sin(beat) * Mathf.Lerp(1.5f, 14f, flap);
				left.localRotation = Quaternion.Euler(0f, 0f, -a);
				right.localRotation = Quaternion.Euler(0f, 0f, a);
				tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(beat * 0.8f) * Mathf.Lerp(4f, 24f, flap), 0f);
			}
		}
	}
}
