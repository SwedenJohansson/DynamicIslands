using System;
using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The three aquariums (12-30) in one table, which fish fit in which, and how fish swim in them: plain maths, no Unity objects,
	/// also compiled into the sculpting program (tools/monsters: "sculpt aqua swim"), which checks the swimming without the game.
	/// A tank stands on y = 0, its front to +z, in metres. The numbers here belong to the models AquaBowl, AquaMedium and AquaLarge:
	/// the sculpting program reads the water, the sand and what stands in it from this table, so they can't drift apart.
	/// </summary>
	public static partial class AquaSpecs
	{
		/// <summary>What a fish keeps clear of: a plant, a stone, the wreck. A line with a thickness.</summary>
		public struct Thing { public Vector3 A, B; public float R; public Thing(float ax, float ay, float az, float bx, float by, float bz, float r) { A = new Vector3(ax, ay, az); B = new Vector3(bx, by, bz); R = r; } }

		public sealed class Tank
		{
			public int Index; public string Name, Label, Model, Description; public int Places;
			/// <summary>Round (a ball of glass, Middle and Radius) or a box (Half: half its width and half its depth). The water goes from Sand to Surface.</summary>
			public bool Round; public Vector3 Middle; public float Radius, Sand, Surface; public Vector2 Half;
			/// <summary>How long a fish of 40 cm is shown, and the longest any fish is.</summary>
			public float Shown, Longest;
			public Thing[] Things;
			/// <summary>The solid box that players walk into and Raft builds with.</summary>
			public Vector3 BoxMiddle, BoxSize;
			public Vector3 Bubbles, Lamp; public float LampRange, LampPower; public bool FloorOnly;
			/// <summary>Raft's item and how many, one after the other.</summary>
			public string[] Cost;
			/// <summary>Half the water's width, depth.</summary>
			public Vector2 Reach { get { return Round ? new Vector2(Radius, Radius) : Half; } }
		}

		public static readonly Tank Bowl = new Tank {
			Index = 29380, Name = "DI_AquariumSmall", Label = "Fish bowl", Model = "AquaBowl", Places = 2, Description = "A round glass bowl for two small fish. Hold a raw fish and look at the bowl to put it in. It glows softly at night.",
			Round = true, Middle = new Vector3(0f, .250f, 0f), Radius = .222f, Sand = .108f, Surface = .360f, Shown = .165f, Longest = .135f,
			Things = new[] { new Thing(-.095f, .09f, -.075f, -.10f, .25f, -.080f, .022f), new Thing(.085f, .10f, -.085f, .085f, .115f, -.085f, .040f) },
			BoxMiddle = new Vector3(0f, .24f, 0f), BoxSize = new Vector3(.48f, .46f, .48f), Bubbles = new Vector3(.030f, .115f, -.120f), Lamp = new Vector3(0f, .30f, 0f), LampRange = 2.6f, LampPower = .75f,
			Cost = new[] { "Glass", "4", "MetalIngot", "1", "Plastic", "2", "Sand", "1" } };
		public static readonly Tank Medium = new Tank {
			Index = 29381, Name = "DI_AquariumMedium", Label = "Aquarium", Model = "AquaMedium", Places = 5, Description = "A glass tank in a wooden frame, for five small fish. Hold a raw fish and look at the tank to put it in. Lit at night.",
			Half = new Vector2(.492f, .172f), Sand = .140f, Surface = .545f, Shown = .21f, Longest = .28f,
			Things = new[] { new Thing(-.40f, .12f, -.09f, -.40f, .40f, -.09f, .035f), new Thing(.41f, .12f, -.08f, .41f, .34f, -.08f, .038f), new Thing(.235f, .155f, -.085f, .34f, .16f, -.10f, .050f), new Thing(-.13f, .165f, -.05f, .02f, .175f, -.07f, .062f) },
			BoxMiddle = new Vector3(0f, .335f, 0f), BoxSize = new Vector3(1.10f, .66f, .45f), Bubbles = new Vector3(.125f, .150f, -.100f), Lamp = new Vector3(0f, .52f, .02f), LampRange = 3.6f, LampPower = 1.0f,
			Cost = new[] { "Glass", "8", "MetalIngot", "3", "Plank", "4", "Bolt", "4", "Sand", "2" } };
		public static readonly Tank Large = new Tank {
			Index = 29382, Name = "DI_AquariumLarge", Label = "Large aquarium", Model = "AquaLarge", Places = 10, Description = "A big glass tank on its own stand, with a sunken wreck. Ten places, and the only one with room for big fish such as salmon and tuna. Lit at night.",
			Half = new Vector2(1.025f, .325f), Sand = .500f, Surface = 1.110f, Shown = .25f, Longest = .48f,
			// the wreck's hull and its mast, the stone arch (two feet and a top), the kelp
			Things = new[] { new Thing(-.62f, .550f, -.10f, -.16f, .575f, -.06f, .095f), new Thing(-.36f, .60f, -.08f, -.27f, .90f, -.10f, .020f),
				new Thing(.30f, .49f, -.13f, .33f, .70f, -.12f, .055f), new Thing(.70f, .49f, -.10f, .66f, .70f, -.11f, .058f), new Thing(.33f, .72f, -.12f, .66f, .73f, -.11f, .050f),
				new Thing(-.90f, .49f, -.18f, -.90f, .98f, -.18f, .040f), new Thing(.91f, .49f, -.17f, .91f, .90f, -.17f, .042f), new Thing(.02f, .49f, -.22f, .02f, .68f, -.22f, .040f) },
			BoxMiddle = new Vector3(0f, .64f, 0f), BoxSize = new Vector3(2.22f, 1.28f, .80f), Bubbles = new Vector3(-.05f, .515f, .02f), Lamp = new Vector3(0f, 1.08f, .05f), LampRange = 5.0f, LampPower = 1.25f, FloorOnly = true,
			Cost = new[] { "Glass", "16", "MetalIngot", "6", "Plank", "8", "Bolt", "8", "CircuitBoard", "1", "Sand", "4" } };
		public static readonly Tank[] All = { Bowl, Medium, Large };
		public static Tank Of(int index) { foreach (Tank t in All) if (t.Index == index) return t; return null; }

		/// <summary>A fish that can swim in a tank. Places: how much of a tank it takes; Bowl: small enough for the bowl; LargeOnly: takes three places on
		/// a grill, so only the large tank has room for it. Up, Down, Side: its height above and below its line and half its thickness, in lengths (the
		/// game measures its model again).</summary>
		public sealed class Kind
		{
			public string Item, Label, Model; public float Length; public int Places = 1; public bool Bowl, LargeOnly, Breeds = true; public float Up = .16f, Down = .16f, Side = .07f;
		}
		static Kind K(string item, string label, float length, float up, float side, bool bowl = false, bool large = false) { return new Kind { Item = item, Label = label, Length = length, Up = up, Down = up, Side = side, Bowl = bowl, Places = large ? 2 : 1, LargeOnly = large }; }
		static Kind[] kinds;
		/// <summary>Every raw fish there is: Raft's six, and all of the mod's (More: from NewFish.Kinds, so a new kind there is one here too).</summary>
		public static Kind[] Kinds
		{
			get
			{
				if (kinds != null) return kinds;
				var l = new List<Kind> { K("Raw_Herring", "herring", .30f, .15f, .06f, true), K("Raw_Pomfret", "pomfret", .34f, .27f, .07f, true), K("Raw_Mackerel", "mackerel", .40f, .14f, .07f), K("Raw_Tilapia", "tilapia", .40f, .24f, .08f),
					K("Raw_Catfish", "catfish", .62f, .15f, .10f, false, true), K("Raw_Salmon", "salmon", .72f, .16f, .08f, false, true) };
				More(l); return kinds = l.ToArray();
			}
		}
		static partial void More(List<Kind> all);
		/// <summary>One of the mod's, by the fish of Raft's it is a copy of: a herring is small, a salmon fills three places on a grill.</summary>
		static Kind Copy(string name, string label, string of, float length)
		{
			bool large = of == "Raw_Salmon"; return new Kind { Item = "DI_Raw_" + name, Model = "Fish" + name, Label = label.Substring(0, 1).ToLowerInvariant() + label.Substring(1), Length = length, Up = .22f, Down = .20f, Side = .08f, Bowl = of == "Raw_Herring", LargeOnly = large,
				Places = !large ? 1 : length >= .9f || name == "Moonfish" ? 3 : 2, Breeds = name != "BluefinTuna" && name != "Moonfish" && name != "Swordfish" };
		}
		public static Kind KindOf(string item) { foreach (Kind k in Kinds) if (k.Item == item) return k; return null; }
		public static bool Fits(Tank t, Kind k) { return t != null && k != null && (!t.Round || k.Bowl) && (!k.LargeOnly || t == Large); }
		/// <summary>How long a grown fish of a kind is shown in a tank: small ones look small, but the big ones are shown smaller than life.</summary>
		public static float ShownLength(Tank t, Kind k) { return Mathf.Min(t.Longest, t.Shown * Mathf.Pow(k.Length / .4f, .75f)); }

		/// <summary>How far a point is outside of the water (0 or less: in it).</summary>
		public static float Outside(Tank t, Vector3 p)
		{
			float d = Mathf.Max(t.Sand - p.y, p.y - t.Surface);
			return t.Round ? Mathf.Max(d, (p - t.Middle).magnitude - t.Radius) : Mathf.Max(d, Mathf.Max(Mathf.Abs(p.x) - t.Half.x, Mathf.Abs(p.z) - t.Half.y));
		}
	}

	/// <summary>One fish in a tank: where it is and where it goes. In the tank's own space, so a rocking raft doesn't matter.</summary>
	public sealed class AquaFish
	{
		public int Id; public AquaSpecs.Kind Kind; public float Length;
		/// <summary>Its size in metres: before and behind its middle, above, below, half its thickness (with the swing of its tail).</summary>
		public float Front, Back, Up, Down, Side;
		/// <summary>How wide it still is at its nose and at the end of its tail, and how high at its nose, of its greatest (measured on its model: a catfish has its whiskers and fins in front).</summary>
		public float NoseWide = .55f, TailWide = .5f, NoseHigh = .8f;
		public Vector3 At; public float Yaw, Pitch, Speed, Phase, Bend, Turning;
		internal Vector3 Goal; internal float Until, Rest, Lane, Swim; internal uint Seed;
		/// <summary>Points along its line: 0 the middle, 1 the nose, -1 the tail.</summary>
		public Vector3 Nose { get { return new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch)); } }
		public Quaternion Turn { get { return Quaternion.Euler(-Pitch * Mathf.Rad2Deg, Yaw * Mathf.Rad2Deg, 0f); } }
		internal float Next() { Seed = Seed * 1664525u + 1013904223u; return (Seed >> 8) / 16777216f; }
		/// <summary>Its size from its length and its shape in lengths.</summary>
		public void Grow(float length, float front, float back, float up, float down, float side) { Length = length; Front = length * front; Back = length * back; Up = length * up; Down = length * down; Side = length * side; }
	}

	/// <summary>
	/// A tank full of fish, a small step at a time. Each fish picks a place, turns to it no faster than it can, keeps clear of the
	/// others, the plants and the stones, and rests now and then; after every step it is put back wholly inside the water, corners
	/// and all, so nothing can ever stick out through the glass, the sand or the surface. Makes no garbage.
	/// </summary>
	public sealed class AquaSwim
	{
		public readonly AquaSpecs.Tank Tank; public readonly List<AquaFish> Fish = new List<AquaFish>(); public float Time;
		/// <summary>Crumbs of food, sinking slowly; w: how long it still is there (0: none).</summary>
		public readonly Vector3[] Crumbs = new Vector3[8]; public readonly float[] CrumbLeft = new float[8];
		const float Clear = .010f;
		/// <summary>The room a fish keeps to the glass, the sand and the surface: more for a long one, whose whiskers and fins reach further out than its nose, its middle and its tail tell. Also straight before its nose: a fish that looked right at the glass had none there.</summary>
		static float Room(AquaFish f) { return Clear + .01f * f.Length; }
		public AquaSwim(AquaSpecs.Tank tank) { Tank = tank; }

		public AquaFish Add(int id, AquaSpecs.Kind kind, float length, float front = .44f, float back = .60f, float up = 0f, float down = 0f, float side = 0f)
		{
			var f = new AquaFish { Id = id, Kind = kind, Seed = (uint)(id * 7919 + kind.Item.Length * 131 + 17) }; f.Grow(length, front, back, up > 0f ? up : kind.Up, down > 0f ? down : kind.Down, side > 0f ? side : kind.Side);
			for (int i = 0; i < 6; i++) f.Next(); f.Lane = (Fish.Count * .618f + .2f) % 1f; f.Yaw = f.Next() * 6.28f; f.Phase = f.Next() * 6.28f; f.Swim = Cruise(f); f.Speed = f.Swim;
			// (the freest of a few places)
			float best = -1e9f; Vector3 at = Vector3.zero; for (int i = 0; i < 12; i++) { Vector3 p = Place(f); float free = 1f; foreach (AquaFish o in Fish) free = Mathf.Min(free, (o.At - p).magnitude); if (free > best) { best = free; at = p; } }
			f.At = at; Hold(f); f.Goal = Place(f); f.Until = Time + 3f + 4f * f.Next(); Fish.Add(f); return f;
		}

		/// <summary>Small ones are quicker for their size, big ones calm.</summary>
		float Cruise(AquaFish f) { return (Tank.Round ? .055f : .075f) + (Tank.Round ? .25f : .32f) * f.Length * (.75f + .5f * f.Next()); }

		/// <summary>Food in the water: the fish come up for it.</summary>
		public void Feed()
		{
			Vector2 r = Tank.Reach * (Tank.Round ? .45f : .6f); if (Fish.Count == 0) return; AquaFish by = Fish[0];
			for (int i = 0; i < Crumbs.Length; i++) { Crumbs[i] = new Vector3((by.Next() * 2f - 1f) * r.x, Tank.Surface - .004f, (by.Next() * 2f - 1f) * r.y); CrumbLeft[i] = 14f + 5f * by.Next(); }
			foreach (AquaFish f in Fish) { f.Rest = 0f; f.Until = 0f; }
		}
		public bool Eating { get { foreach (float c in CrumbLeft) if (c > 0f) return true; return false; } }

		/// <summary>A place to swim to: anywhere in the water that isn't in a stone, mostly in the layer the fish likes.</summary>
		Vector3 Place(AquaFish f)
		{
			Vector3 p = Vector3.zero; Vector2 r = Tank.Reach; float low = Tank.Sand + f.Down + Room(f), high = Tank.Surface - f.Up - Room(f);
			for (int i = 0; i < 8; i++)
			{
				float y = Mathf.Lerp(low, high, Mathf.Clamp01(.08f + .84f * f.Lane + (f.Next() - .5f) * .55f) * (Tank.Round ? .78f : 1f)), x = f.Next() * 2f - 1f, z = f.Next() * 2f - 1f;
				if (Tank.Round) { float wide = Mathf.Sqrt(Mathf.Max(0f, Tank.Radius * Tank.Radius - (y - Tank.Middle.y) * (y - Tank.Middle.y))) - f.Length * .45f; p = new Vector3(Mathf.Sin(x * 3.14f) * wide * Mathf.Abs(z), y, Mathf.Cos(x * 3.14f) * wide * Mathf.Abs(z)); }
				else p = new Vector3(x * Mathf.Max(.02f, r.x - f.Length * .55f), y, z * Mathf.Max(.02f, r.y - Mathf.Max(f.Side + .02f, f.Length * .30f)));
				bool free = true; foreach (AquaSpecs.Thing t in Tank.Things) free &= (p - On(t.A, t.B, p)).magnitude > t.R + f.Up + .02f; if (free) break;
			}
			return p;
		}

		/// <summary>A few seconds unseen, so that many put in at once have found room for each other.</summary>
		public void Settle() { for (int i = 0; i < 120; i++) Step(.05f); }

		public void Step(float dt)
		{
			if (dt <= 0f) return; Time += dt;
			for (int i = 0; i < Crumbs.Length; i++) if (CrumbLeft[i] > 0f) { CrumbLeft[i] -= dt; Crumbs[i].y = Mathf.Max(Tank.Sand + .01f, Crumbs[i].y - .007f * dt); }
			for (int i = 0; i < Fish.Count; i++) Move(Fish[i], dt);
			// what still touches is eased apart, never in a jump; the water's edge comes last and always holds
			float most = .18f * dt;
			for (int i = 0; i < Fish.Count; i++) for (int j = i + 1; j < Fish.Count; j++) Part(Fish[i], Fish[j], most, dt);
			for (int i = 0; i < Fish.Count; i++) { AquaFish f = Fish[i]; foreach (AquaSpecs.Thing t in Tank.Things) { Vector3 d; float deep = Touch(f, t.A, t.B, t.R, out d); if (deep > 0f) f.At += d * Mathf.Min(deep, most * 2f); } Hold(f); }
		}

		void Move(AquaFish f, float dt)
		{
			// where to
			int crumb = -1; float near = 1e9f; Vector3 nose = f.At + f.Nose * f.Front;
			for (int i = 0; i < Crumbs.Length; i++) if (CrumbLeft[i] > 0f) { float d = (Crumbs[i] - nose).sqrMagnitude * (1f + .35f * ((i + f.Id) % 4)); if (d < near) { near = d; crumb = i; } }
			bool eats = crumb >= 0; if (eats) { f.Goal = Crumbs[crumb]; f.Rest = 0f; if ((Crumbs[crumb] - nose).magnitude < .030f + f.Length * .12f) CrumbLeft[crumb] = 0f; f.Until = Time + 1f; }
			else if (Time > f.Until || (f.Goal - f.At).magnitude < f.Length * .5f)
			{
				f.Goal = Place(f); f.Until = Time + 4f + 6f * f.Next(); f.Swim = Cruise(f); if (f.Next() < .22f) f.Rest = 2f + 4f * f.Next();
			}
			Vector3 to = f.Goal - f.At; float far = to.magnitude; Vector3 want = far > .001f ? to / far : f.Nose;
			// away from the others, the plants and the stones, before it touches them
			Vector3 push = Vector3.zero; float room = f.Length * .55f + .03f;
			foreach (AquaFish o in Fish) { if (o == f) continue; Vector3 d = f.At - o.At; float l = d.magnitude, r = room + o.Length * .55f; if (l >= r || l < .0001f) continue; float much = (r - l) / r; push += d / l * (2.6f * much);
				// (one a little up, the other a little down: they pass over each other)
				f.At.y += (d.y > 0f || (d.y == 0f && f.Id > o.Id) ? 1f : -1f) * Mathf.Min(.07f, much * .22f) * dt; }
			Vector3 ahead = f.At + f.Nose * (f.Front * .8f);
			foreach (AquaSpecs.Thing t in Tank.Things) { Vector3 d = ahead - On(t.A, t.B, ahead); float l = d.magnitude, r = t.R + f.Side + .055f + f.Length * .22f; if (l < r && l > .0001f) push += d / l * (2.2f * (r - l) / r); }
			// away from the glass it swims at
			Vector3 tip = f.At + f.Nose * (f.Front + .05f + f.Speed * .5f);
			if (Tank.Round) { Vector3 d = tip - Tank.Middle; d.y = 0f; float over = d.magnitude - Tank.Radius * .86f; if (over > 0f) push -= d.normalized * Mathf.Min(2f, over * 26f); }
			else { float ox = Mathf.Abs(tip.x) - Tank.Half.x, oz = Mathf.Abs(tip.z) - Tank.Half.y; if (ox > 0f) push.x -= Mathf.Sign(tip.x) * Mathf.Min(1.6f, ox * 18f); if (oz > 0f) push.z -= Mathf.Sign(tip.z) * Mathf.Min(1.6f, oz * 18f); }
			push.y *= .6f; want += push; if (want.sqrMagnitude < .0001f) want = f.Nose;

			// turning: no faster than its size allows, gently in and out of it, nose first
			float yaw = Mathf.Atan2(want.x, want.z), off = Around(yaw - f.Yaw), quick = Mathf.Lerp(3.4f, 1.7f, Mathf.Clamp01((f.Length - .08f) / .35f));
			bool rests = f.Rest > 0f; if (rests) f.Rest -= dt;
			float rate = Mathf.Clamp(off * 2.6f, -quick, quick); if (rests) rate *= .30f; f.Turning += (rate - f.Turning) * Mathf.Clamp01(dt * 5f); f.Yaw = Around(f.Yaw + f.Turning * dt);
			float flat = Mathf.Sqrt(want.x * want.x + want.z * want.z), pitch = Mathf.Clamp(Mathf.Atan2(want.y, Mathf.Max(flat, .25f)), eats ? -.6f : -.38f, eats ? .6f : .38f); f.Pitch += (rests ? -f.Pitch * .8f : (pitch - f.Pitch) * 1.9f) * Mathf.Clamp01(dt);
			// slower in a sharp turn and at the goal, quick at food
			float speed = rests ? .012f : f.Swim * (eats ? 1.9f : 1f) * Mathf.Lerp(1f, .35f, Mathf.Clamp01(Mathf.Abs(off) / 2.2f)); if (eats && far < f.Front + .08f) speed *= .5f;
			f.Speed += (speed - f.Speed) * Mathf.Clamp01(dt * 1.6f); f.At += f.Nose * (f.Speed * dt);
			// (it can go straight up or down a little without tilting, as fish do)
			f.At.y += Mathf.Clamp(f.Goal.y - f.At.y, -.04f, .04f) * .35f * dt * (rests ? .15f : 1f);
			// the tail beats with the speed; the body bows into a turn
			float beat = 2.4f + 26f * f.Speed / Mathf.Max(.10f, f.Length) * .42f; f.Phase += beat * dt; if (f.Phase > 628.3f) f.Phase -= 628.3f; f.Bend += (Mathf.Clamp(f.Turning * .13f, -.24f, .24f) - f.Bend) * Mathf.Clamp01(dt * 4f);
		}

		static float Around(float a) { while (a > 3.14159265f) a -= 6.2831853f; while (a < -3.14159265f) a += 6.2831853f; return a; }
		/// <summary>The nearest point of a line to p.</summary>
		static Vector3 On(Vector3 a, Vector3 b, Vector3 p) { Vector3 ab = b - a; float l = ab.sqrMagnitude; return l < 1e-9f ? a : a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / l); }

		/// <summary>How thick a fish is towards d (a length of one).</summary>
		static float Thick(AquaFish f, Vector3 d) { var right = new Vector3(Mathf.Cos(f.Yaw), 0f, -Mathf.Sin(f.Yaw)); Vector3 up = Vector3.Cross(f.Nose, right); float s = Vector3.Dot(d, right) * f.Side, u = Vector3.Dot(d, up); u *= u > 0f ? f.Up : f.Down; return Mathf.Sqrt(s * s + u * u) * .9f; }

		/// <summary>How deep a fish is in something round about a line, and the way out of it.</summary>
		static float Touch(AquaFish f, Vector3 a, Vector3 b, float r, out Vector3 way) { Vector3 p, q; Closest(f.At + f.Nose * (f.Front * .86f), f.At - f.Nose * (f.Back * .86f), a, b, out p, out q); way = p - q; float l = way.magnitude; way = l > 1e-5f ? way / l : Vector3.up; return r + Thick(f, -way) - l; }
		void Part(AquaFish a, AquaFish b, float most, float dt)
		{
			float r = (a.Length + b.Length) * .7f; if ((a.At - b.At).sqrMagnitude > r * r) return; Vector3 d; float deep = Overlap(a, b, out d) + .006f; if (deep <= 0f) return;
			float move = Mathf.Min(deep * Mathf.Min(1f, 9f * dt), most), heavy = a.Length / (a.Length + b.Length); a.At += d * (move * (1f - heavy)); b.At -= d * (move * heavy);
		}
		/// <summary>How deep two fish are in each other (below 0: clear of each other), and the way out for the first.</summary>
		public static float Overlap(AquaFish a, AquaFish b, out Vector3 way) { Vector3 p, q; Closest(a.At + a.Nose * (a.Front * .86f), a.At - a.Nose * (a.Back * .86f), b.At + b.Nose * (b.Front * .86f), b.At - b.Nose * (b.Back * .86f), out p, out q); way = p - q; float l = way.magnitude; way = l > 1e-5f ? way / l : Vector3.up; return Thick(a, -way) + Thick(b, way) - l; }
		/// <summary>The nearest points of two lines.</summary>
		static void Closest(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
		{
			Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2; float a = Mathf.Max(1e-9f, d1.sqrMagnitude), e = Mathf.Max(1e-9f, d2.sqrMagnitude), f = Vector3.Dot(d2, r), c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), den = a * e - b * b;
			float s = den > 1e-12f ? Mathf.Clamp01((b * f - c * e) / den) : .5f, t = (b * s + f) / e; if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); } else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
			c1 = p1 + d1 * s; c2 = p2 + d2 * t;
		}

		/// <summary>Of a model's points (in lengths) and its size: how wide its nose and its tail and how high its nose must be taken, so that no point lies outside of a body that goes straight from there to its middle.</summary>
		public static void Taper(Vector3[] points, float front, float back, float up, float down, float side, out float noseWide, out float tailWide, out float noseHigh)
		{
			noseWide = .55f; tailWide = .5f; noseHigh = .8f;
			foreach (Vector3 p in points)
			{
				float t = p.z > 0f ? p.z / front : -p.z / back; if (t < .02f) continue; float wide = 1f - (1f - Mathf.Abs(p.x) / side) / t, high = 1f - (1f - (p.y > 0f ? p.y / up : -p.y / down)) / t;
				if (p.z > 0f) { noseWide = Mathf.Max(noseWide, wide); noseHigh = Mathf.Max(noseHigh, high); } else tailWide = Mathf.Max(tailWide, wide);
			}
			noseWide = Mathf.Min(1f, noseWide); tailWide = Mathf.Min(1f, tailWide); noseHigh = Mathf.Min(1f, noseHigh);
		}

		/// <summary>Puts a fish wholly inside the water: its nose, its middle and its tail with their height and thickness, as the body is bent just now.</summary>
		void Hold(AquaFish f)
		{
			Vector3 n = f.Nose, right = new Vector3(Mathf.Cos(f.Yaw), 0f, -Mathf.Sin(f.Yaw)), up = Vector3.Cross(n, right); float nose, tail; Bow(f, out nose, out tail);
			if (Tank.Round)
			{
				// (the furthest point pushed in, one after the other; what is left is drawn to the middle)
				float R = Tank.Radius - Room(f); bool well = false;
				for (int k = 0; k < 30 && !well; k++) { Vector3 w; float over = Corner(f, n, right, up, nose, tail, R, out w); if (over <= 0f) { well = true; break; } if (k > 5) { f.At.x += (Tank.Middle.x - f.At.x) * .2f; f.At.z += (Tank.Middle.z - f.At.z) * .2f; f.At.y += (Tank.Middle.y - f.At.y) * .05f; } else { w.y *= .25f; f.At -= w * ((over + .0005f) / Mathf.Max(.0001f, w.magnitude)); } Flat(f, n, up); }
				Flat(f, n, up); return;
			}
			float x0 = 0f, x1 = 0f, z0 = 0f, z1 = 0f, room = Room(f);
			for (int e = 0; e < 3; e++)
			{
				Vector3 p = e == 0 ? n * f.Front + right * nose : e == 1 ? n * -f.Back + right * tail : Vector3.zero; float s = f.Side * (e == 0 ? f.NoseWide : e == 1 ? f.TailWide : 1f), u = Mathf.Max(f.Up, f.Down) * (e == 0 ? f.NoseHigh : 1f), ex = Mathf.Abs(right.x) * s + Mathf.Abs(up.x) * u + room, ez = Mathf.Abs(right.z) * s + Mathf.Abs(up.z) * u + room;
				x0 = Mathf.Min(x0, p.x - ex); x1 = Mathf.Max(x1, p.x + ex); z0 = Mathf.Min(z0, p.z - ez); z1 = Mathf.Max(z1, p.z + ez);
			}
			f.At.x = Between(f.At.x, -Tank.Half.x - x0, Tank.Half.x - x1); f.At.z = Between(f.At.z, -Tank.Half.y - z0, Tank.Half.y - z1); Flat(f, n, up);
		}
		/// <summary>Over the sand and under the surface.</summary>
		void Flat(AquaFish f, Vector3 n, Vector3 up) { float a = n.y * f.Front, b = -n.y * f.Back, c = up.y; f.At.y = Between(f.At.y, Tank.Sand - Mathf.Min(Mathf.Min(a - f.Down * c * f.NoseHigh, b - f.Down * c), -f.Down * c) + Room(f), Tank.Surface - Mathf.Max(Mathf.Max(a + f.Up * c * f.NoseHigh, b + f.Up * c), f.Up * c) - Room(f)); }
		/// <summary>How far its nose and the end of its tail are to the right of its line, as it is bent now.</summary>
		public static void Bow(AquaFish f, out float nose, out float tail)
		{
			float l = f.Length, a1 = Sway(f, 1) * Mathf.Deg2Rad, a0 = a1 + Sway(f, 0) * Mathf.Deg2Rad, a2 = a1 + Sway(f, 2) * Mathf.Deg2Rad, a3 = a2 + Sway(f, 3) * Mathf.Deg2Rad;
			nose = .10f * l * Mathf.Sin(a1) + (f.Front - .10f * l) * Mathf.Sin(a0); tail = -(.10f * l * Mathf.Sin(a1) + .20f * l * Mathf.Sin(a2) + (f.Back - .30f * l) * Mathf.Sin(a3));
		}
		float Corner(AquaFish f, Vector3 n, Vector3 right, Vector3 up, float nose, float tail, float R, out Vector3 worst)
		{
			worst = Vector3.zero; float most = 0f; Vector3 c = f.At - Tank.Middle;
			for (int e = 0; e < 3; e++)
			{
				Vector3 p = e == 0 ? c + n * f.Front + right * nose : e == 1 ? c - n * f.Back + right * tail : c; float ks = e == 0 ? f.NoseWide : e == 1 ? f.TailWide : 1f, ku = e == 0 ? f.NoseHigh : 1f;
				for (int i = 0; i < 4; i++) { Vector3 q = p + (i < 2 ? right * ((i == 0 ? f.Side : -f.Side) * ks) : up * ((i == 2 ? f.Up : -f.Down) * ku)); float l = q.magnitude; if (l > most) { most = l; worst = q; } }
			}
			return most - R;
		}
		static float Between(float x, float a, float b) { return a > b ? (a + b) * .5f : x < a ? a : x > b ? b : x; }

		/// <summary>A fish bends at four joints, all round its height: 1 the body (in its middle, all the others hang on it), 0 the head, 2 and 3 (on 2) the tail.
		/// Where along its line each is, in lengths.</summary>
		public static readonly float[] Joints = { .10f, 0f, -.10f, -.30f };
		/// <summary>Which two joints a point at z (in lengths) follows, and how much the second.</summary>
		public static void Weight(float z, out int a, out int b, out float much)
		{
			if (z > .05f) { a = 1; b = 0; much = Mathf.Clamp01((z - .05f) / .16f); } else if (z > -.20f) { a = 1; b = 2; much = Mathf.Clamp01(-z / .20f); } else { a = 2; b = 3; much = Mathf.Clamp01((-.20f - z) / .20f); }
		}
		/// <summary>How far a joint is turned sideways (to the right), in degrees: a wave running to the tail, more when it is quick, and the bow of a turn.</summary>
		public static float Sway(AquaFish f, int joint)
		{
			float quick = Mathf.Clamp01(f.Speed / Mathf.Max(.02f, f.Length * .7f)), much = joint == 0 ? 1.8f : joint == 1 ? 2.2f : joint == 2 ? 5.5f : 9f, bow = f.Bend * Mathf.Rad2Deg;
			return Mathf.Sin(f.Phase - joint * .8f) * much * (.35f + .65f * quick) + (joint == 0 ? bow * .25f : joint == 1 ? 0f : -bow * .35f);
		}
	}
}
