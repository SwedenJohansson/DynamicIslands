using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The twenty trophies' and the ten cave decorations' own numbers: what each is called, its model (monsters/Trophy*.mon and
	/// Decor*.mon, made by tools/monsters Models/Trophies*.cs and Decor*.cs), its box, how its joints move and its light. Plain arithmetic, no calls into Unity's engine: the
	/// sculpting program reads the same list for its pictures and icons.
	/// </summary>
	public static class TrophySpecs
	{
		/// <summary>Item indexes 29500-29519 for the trophies and 29590-29599 for the decorations, in the order of All: fixed for ever,
		/// worlds save them (29470-29499 are the raft upgrades, 29520-29539 the chessboard and the animals, 29540-29589 the monster gear,
		/// 29600 on are ExtraUpgrades.ClashBase's). Both runs are full: a new thing needs a run of its own.</summary>
		public const int FirstIndex = 29500, Trophies = 20, FirstDecor = 29590;
		/// <summary>The item index of the i-th of All.</summary>
		public static int IndexOf(int i) { return i < Trophies ? FirstIndex + i : FirstDecor + i - Trophies; }

		public sealed class Spec
		{
			/// <summary>The item's name in saves and quests, for ever; the model's file name; the shown name and the line under it.</summary>
			public string Name, Model, Display, Text;
			/// <summary>The model's size times this is metres.</summary>
			public float Scale = 0.7f;
			/// <summary>The box round it at rest (metres, from the ground under its middle): its colliders.</summary>
			public Vector3 Middle, Size;
			/// <summary>It has a second model, seen through: glass, steam (Model + "Clear").</summary>
			public bool Clear;
			/// <summary>"joint how axis amount seconds phase; ...": see Move.</summary>
			public string Moves = "";
			/// <summary>How bright its glowing places are by day and at night (1: as painted).</summary>
			public float GlowDay = 0.15f, GlowNight = 1f;
			/// <summary>How the glow and the light live: steady, "candle", "pulse" (slow), "storm" (dark, then a flash).</summary>
			public string Glow = "steady";
			/// <summary>Its light at night (0: none): colour, reach in metres, strength, place in metres.</summary>
			public int LightColor;
			public float LightRange, LightPower;
			public Vector3 LightAt;
			/// <summary>Plays a tune when used (the music box).</summary>
			public bool Tune;
			Move[] moves;
			public Move[] Moving { get { return moves ?? (moves = Parse(Moves)); } }
		}

		public enum How { Turn, Sway, Bob, Beat, Puff, Breathe, Open, Drop, Ring, Whiff }

		/// <summary>One movement of one joint:
		///   turn axis degrees-a-second        round and round
		///   sway axis degrees seconds phase   to and fro
		///   beat axis degrees seconds phase   a wing: quicker down than up
		///   bob axis distance seconds phase   to and fro along the axis (model units)
		///   breathe - share seconds phase     a little larger and smaller
		///   puff axis distance seconds phase  steam: grows, drifts along the axis, is gone, begins again
		///   open axis degrees seconds phase   now and then turned that far and back again, with a flutter
		///   drop axis distance seconds phase  a drop: grows, lets go, falls, is gone (0.70 of the way), begins again
		///   ring axis distance seconds phase  a ring in the water: spreads, sinks that far, is gone, begins again
		///   whiff axis distance seconds phase a puff, but only in the first third of the time
		/// The axis is x, y, z or three numbers with commas; the phase (0 to 1) may be left out.</summary>
		public sealed class Move { public string Joint; public How How; public Vector3 Axis; public float Amount, Seconds = 1f, Phase; }

		static float Num(string s) { return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }

		public static Move[] Parse(string text)
		{
			var l = new List<Move>();
			foreach (string one in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] w = one.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) continue;
				if (w.Length < 4) throw new FormatException("a trophy's movement: '" + one + "'");
				var m = new Move { Joint = w[0], How = (How)Enum.Parse(typeof(How), w[1], true), Amount = Num(w[3]) };
				switch (w[2])
				{
					case "x": m.Axis = Vector3.right; break;
					case "y": case "-": m.Axis = Vector3.up; break;
					case "z": m.Axis = Vector3.forward; break;
					default: { string[] a = w[2].Split(','); m.Axis = new Vector3(Num(a[0]), Num(a[1]), Num(a[2])).normalized; break; }
				}
				if (w.Length > 4) m.Seconds = Num(w[4]);
				if (w.Length > 5) m.Phase = Num(w[5]);
				l.Add(m);
			}
			return l.ToArray();
		}

		/// <summary>What a movement does to its joint at a time: turned, moved along its axis (model units), made larger.</summary>
		public static void At(Move m, float time, out Quaternion turn, out Vector3 off, out float size)
		{
			turn = Quaternion.identity; off = Vector3.zero; size = 1f;
			float k = time / m.Seconds + m.Phase, a = 2f * Mathf.PI * (k - Mathf.Floor(k));
			switch (m.How)
			{
				case How.Turn: turn = Quaternion.AngleAxis(Mathf.Repeat(time * m.Amount + 360f * m.Phase, 360f), m.Axis); break;
				case How.Sway: turn = Quaternion.AngleAxis(m.Amount * Mathf.Sin(a), m.Axis); break;
				case How.Beat: turn = Quaternion.AngleAxis(m.Amount * (Mathf.Sin(a) + 0.28f * Mathf.Sin(2f * a)), m.Axis); break;
				case How.Bob: off = m.Axis * (m.Amount * Mathf.Sin(a)); break;
				case How.Breathe: size = 1f + m.Amount * Mathf.Sin(a); break;
				case How.Open: { float u = a / (2f * Mathf.PI) / 0.26f, s = u < 1f ? Mathf.Sin(Mathf.PI * u) : 0f; turn = Quaternion.AngleAxis(m.Amount * s * s * (1f + 0.16f * Mathf.Sin(u * 25f)), m.Axis); break; }
				case How.Drop: { float u = a / (2f * Mathf.PI), f = Mathf.Clamp01((u - 0.55f) / 0.15f); off = m.Axis * (m.Amount * f * f); size = u < 0.70f ? Mathf.Clamp01(u / 0.45f) : 0f; break; }
				case How.Ring: { float u = Mathf.Clamp01(a / (2f * Mathf.PI) / 0.45f); off = m.Axis * (m.Amount * u * u); size = u < 1f ? 0.20f + 0.80f * Mathf.Sqrt(u) : 0f; break; }
				case How.Whiff: { float u = Mathf.Clamp01(a / (2f * Mathf.PI) / 0.36f); off = m.Axis * (m.Amount * u); size = u < 1f ? Mathf.Clamp01(1.25f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(u))) : 0f; break; }
				case How.Puff: { float u = a / (2f * Mathf.PI); off = m.Axis * (m.Amount * u); size = Mathf.Clamp01(1.25f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(u))); break; }
			}
		}

		public static readonly Spec[] All =
		{
			new Spec { Name = "DI_TrophyLadder", Model = "TrophyLadder", Display = "The snake's ladder", Text = "Every rung was a promise, and the snake has read them all.", Moves = "head sway y 12 6; neck sway z 4 5 .3; tongue bob z .022 1.3", Middle = new Vector3(0f, 0.373f, 0.017f), Size = new Vector3(0.385f, 0.754f, 0.419f) },
			new Spec { Name = "DI_TrophyWalker", Model = "TrophyWalker", Display = "The tightrope walker", Text = "He has not fallen yet, and he would like you not to mention it.", Moves = "man sway z 7 4.6; pole sway z -10 4.6 .06", Middle = new Vector3(0f, 0.318f, -0.002f), Size = new Vector3(0.663f, 0.656f, 0.595f) },
			new Spec { Name = "DI_TrophyLiner", Model = "TrophyLiner", Display = "Liner in a bottle", Text = "A very large ship in a very small sea. The band is still playing.", Scale = 0.85f, Clear = true, Moves = "ship sway x 4 5.2; ship sway z 1.6 3.7; ship bob y .004 3.1", Middle = new Vector3(0.044f, 0.216f, 0f), Size = new Vector3(0.880f, 0.434f, 0.365f) },
			new Spec { Name = "DI_TrophyStraw", Model = "TrophyStraw", Display = "The straw man who counts", Text = "He counts the days, the gulls and the biscuits, and is never wrong about the biscuits.", Moves = "arm sway y 5 1.1; head sway y 9 5; head sway z 4 3.7", Middle = new Vector3(0.001f, 0.321f, 0.011f), Size = new Vector3(0.333f, 0.650f, 0.335f) },
			new Spec { Name = "DI_TrophyStage", Model = "TrophyStage", Display = "The smallest theatre", Text = "One seat, one act, one onion. There is never a dry eye.", Scale = 0.8f, Clear = true, Moves = "onion sway x 7 3.4; onion sway y 20 7", LightColor = 0xffd08a, LightRange = 2.6f, LightPower = 0.8f, LightAt = new Vector3(0f, 0.32f, 0.12f), Middle = new Vector3(0f, 0.373f, 0f), Size = new Vector3(0.760f, 0.748f, 0.360f) },
			new Spec { Name = "DI_TrophyGhost", Model = "TrophyGhost", Display = "Ghost in a jar", Text = "It moved in by itself. Please do not tap on the glass.", Clear = true, GlowDay = 0.55f, Moves = "ghost bob y .030 4.4; ghost sway y 16 7.5; ghost sway z 4 5.3; tail sway z 13 2.9; label sway z 3 3.8", Glow = "pulse", LightColor = 0x9cf0d8, LightRange = 2.6f, LightPower = 0.75f, LightAt = new Vector3(0f, 0.32f, 0f), Middle = new Vector3(0f, 0.292f, 0f), Size = new Vector3(0.404f, 0.591f, 0.404f) },
			new Spec { Name = "DI_TrophyMoon", Model = "TrophyMoon", Display = "The tin moon", Text = "Not as bright as the real one, but it never sets.", Scale = 0.8f, Moves = "moon sway z 3 5; moon sway y 9 8.5; star sway z 7 2.7", LightColor = 0xffd48a, LightRange = 3.5f, LightPower = 0.95f, LightAt = new Vector3(0f, 0.42f, 0.15f), Middle = new Vector3(0.040f, 0.404f, 0f), Size = new Vector3(0.490f, 0.817f, 0.408f) },
			new Spec { Name = "DI_TrophyGlobe", Model = "TrophyGlobe", Display = "Yesterday's snow globe", Text = "It is always yesterday in there, and always just about to clear up.", Clear = true, Moves = "snowa turn y 26; snowa bob y .012 5; snowb turn y -17; snowb bob y .016 7 .4; snowc turn y 38; snowc bob y .010 4 .7", Glow = "candle", LightColor = 0xffd08a, LightRange = 2.2f, LightPower = 0.6f, LightAt = new Vector3(0f, 0.36f, 0.12f), Middle = new Vector3(0f, 0.292f, 0f), Size = new Vector3(0.455f, 0.591f, 0.455f) },
			new Spec { Name = "DI_TrophyHelmet", Model = "TrophyHelmet", Display = "The deep lamp", Text = "Someone went down, and only the light came up again.", GlowDay = 0.35f, Moves = "kelp sway z 4 4.4; kelp sway x 3 5.7; kelptip sway z 9 4.4 .15; kelptip sway x 5 5.7 .2", Glow = "candle", LightColor = 0xffb050, LightRange = 3.5f, LightPower = 0.95f, LightAt = new Vector3(0f, 0.42f, 0.3f), Middle = new Vector3(0f, 0.300f, 0f), Size = new Vector3(0.499f, 0.608f, 0.498f) },
			new Spec { Name = "DI_TrophyPawn", Model = "TrophyPawn", Display = "The last pawn", Text = "Everybody else has gone home. It is still its turn.", Moves = "board turn y 9", Middle = new Vector3(0f, 0.285f, 0f), Size = new Vector3(0.582f, 0.576f, 0.582f) },
			new Spec { Name = "DI_TrophyQueen", Model = "TrophyQueen", Display = "The white queen", Text = "She keeps two candles burning, and she sees every move you make.", Scale = 0.85f, GlowDay = 0.8f, Moves = "flamel sway z 7 1.3; flamel breathe - .13 .8; flamer sway z 7 1.1 .3; flamer breathe - .13 .7 .5", Glow = "candle", LightColor = 0xffb860, LightRange = 3f, LightPower = 0.85f, LightAt = new Vector3(0f, 0.42f, 0.16f), Middle = new Vector3(0f, 0.359f, 0f), Size = new Vector3(0.536f, 0.719f, 0.399f) },
			new Spec { Name = "DI_TrophyWhale", Model = "TrophyWhale", Display = "The whale's tail", Text = "The rest of the whale is said to be very nice too.", Scale = 0.8f, Moves = "tail sway z 5 5.4; tail sway y 6 7.3; fluke sway x 11 3.6; fluke sway z 4 5.4 .15", Middle = new Vector3(0f, 0.359f, 0f), Size = new Vector3(0.541f, 0.729f, 0.517f) },
			new Spec { Name = "DI_TrophyTea", Model = "TrophyTea", Display = "The quiet table", Text = "The tea is still warm, so whoever it is cannot be far away.", Scale = 0.95f, Clear = true, Moves = "flowers sway z 2.5 4.1; flowers sway x 2 5.3; puff0 puff y .17 3.6 0; puff1 puff y .17 3.6 .33; puff2 puff y .17 3.6 .67", Middle = new Vector3(0f, 0.392f, 0f), Size = new Vector3(0.625f, 0.785f, 0.650f) },
			new Spec { Name = "DI_TrophyHouse", Model = "TrophyHouse", Display = "Somewhere to stay", Text = "The door is not locked. It has never been locked.", Scale = 0.8f, Clear = true, GlowDay = 0.1f, Moves = "puff0 puff .25,1,0 .26 5.4 0; puff1 puff .25,1,0 .26 5.4 .33; puff2 puff .25,1,0 .26 5.4 .67", LightColor = 0xffc870, LightRange = 2.8f, LightPower = 0.8f, LightAt = new Vector3(0f, 0.25f, 0.34f), Middle = new Vector3(0.004f, 0.297f, 0.014f), Size = new Vector3(0.616f, 0.598f, 0.535f) },
			// hidden on islands
			new Spec { Name = "DI_TrophyGull", Model = "TrophyGull", Display = "The clockwork gull", Text = "Wind it up and it flies, though never as far as your lunch.", Scale = 0.8f, Moves = "wingL beat z 24 1.5; tipL beat z 20 1.5 .14; wingR beat z -24 1.5; tipR beat z -20 1.5 .14; gull bob y .014 1.5 .5; key turn z 60; gear1 turn z 50; gear2 turn z -50; gear3 turn z 88", Middle = new Vector3(0f, 0.343f, 0.017f), Size = new Vector3(0.758f, 0.686f, 0.430f) },
			new Spec { Name = "DI_TrophyStorm", Model = "TrophyStorm", Display = "Storm in a bottle", Text = "Small, but it has the temper of a big one. Keep the cork in.", Clear = true, GlowDay = 0.7f, Moves = "cloud sway y 14 8; cloud bob y .008 3.3", Glow = "storm", LightColor = 0xc8d8ff, LightRange = 3f, LightPower = 1.1f, LightAt = new Vector3(0f, 0.3f, 0f), Middle = new Vector3(0f, 0.326f, 0f), Size = new Vector3(0.382f, 0.660f, 0.382f) },
			new Spec { Name = "DI_TrophyDancer", Model = "TrophyDancer", Display = "The music box", Text = "She only knows one dance, but she has had a lot of practice.", Scale = 0.85f, Moves = "dancer turn y 42; drum turn z 24; crank turn x 24", Tune = true, Middle = new Vector3(-0.031f, 0.276f, -0.048f), Size = new Vector3(0.609f, 0.559f, 0.491f) },
			new Spec { Name = "DI_TrophyArm", Model = "TrophyArm", Display = "The buoy that lost", Text = "The buoy held out for almost a minute.", Scale = 0.75f, Moves = "tip sway z 9 2.9; tip sway x 7 4.3", LightColor = 0xffd070, LightRange = 2f, LightPower = 0.55f, LightAt = new Vector3(0.08f, 0.6f, 0.05f), Middle = new Vector3(0.030f, 0.305f, 0.005f), Size = new Vector3(0.535f, 0.719f, 0.463f) },
			new Spec { Name = "DI_TrophyVolcano", Model = "TrophyVolcano", Display = "A very small volcano", Text = "It has been about to erupt for as long as anyone can remember.", Clear = true, GlowDay = 0.55f, Moves = "palmaa sway z 6 3.7; palmaa sway x 4 4.9; palmbb sway z 6 3.3 .4; palmbb sway x 4 4.4; puff0 puff .2,1,0 .30 6 0; puff1 puff .2,1,0 .30 6 .25; puff2 puff .2,1,0 .30 6 .5; puff3 puff .2,1,0 .30 6 .75", Glow = "pulse", LightColor = 0xff7830, LightRange = 2.8f, LightPower = 0.8f, LightAt = new Vector3(0f, 0.36f, 0.24f), Middle = new Vector3(-0.002f, 0.201f, 0f), Size = new Vector3(0.572f, 0.408f, 0.565f) },
			new Spec { Name = "DI_TrophyGeode", Model = "TrophyGeode", Display = "The night geode", Text = "A grey stone all day. At night it remembers what it is.", Scale = 0.85f, GlowDay = 0.1f, Glow = "pulse", LightColor = 0xa070ff, LightRange = 3f, LightPower = 0.9f, LightAt = new Vector3(0f, 0.32f, 0.26f), Middle = new Vector3(0f, 0.269f, -0.013f), Size = new Vector3(0.632f, 0.547f, 0.476f) },
			// hidden in caves (indexes 29590-29599): the loot preset Decorations
			new Spec { Name = "DI_DecorBat", Model = "DecorBat", Display = "The upside-down lodger", Text = "He pays his rent in moths, and always exactly on time.", Scale = 0.75f, Moves = "bat sway z 4 3.8; bat sway x 2.5 5.1; wingL open y 30 6.3; wingR open y -30 6.3; head sway y 9 7.7; earL open z -14 4.1 .4; earR open z 14 5.3 .7", Middle = new Vector3(-0.058f, 0.375f, 0.001f), Size = new Vector3(0.616f, 0.754f, 0.378f) },
			new Spec { Name = "DI_DecorMushroom", Model = "DecorMushroom", Display = "Mushroom town", Text = "Population nine. Ten, when the snail is at home.", Scale = 0.75f, GlowDay = 0.12f, Moves = "capa sway z 1.6 5.3; capb sway z 2.2 4.3 .3; capc sway z 2.6 3.7 .6; lamp sway z 9 2.6; snail bob x .030 23", LightColor = 0xffc468, LightRange = 2.8f, LightPower = 0.85f, LightAt = new Vector3(0f, 0.22f, 0.30f), Middle = new Vector3(-0.006f, 0.312f, -0.015f), Size = new Vector3(0.659f, 0.630f, 0.548f) },
			new Spec { Name = "DI_DecorCart", Model = "DecorCart", Display = "The last load", Text = "It has been leaving for years, but it keeps coming back for something.", Scale = 0.8f, GlowDay = 0.15f, Moves = "cart bob x .055 5.2; wheela sway z -50.8 5.2; wheelb sway z -50.8 5.2; lamp sway z 9 2.6", Glow = "candle", LightColor = 0xffc060, LightRange = 2.8f, LightPower = 0.8f, LightAt = new Vector3(0.28f, 0.30f, 0.16f), Middle = new Vector3(0.001f, 0.359f, 0.001f), Size = new Vector3(0.785f, 0.744f, 0.428f) },
			new Spec { Name = "DI_DecorSkull", Model = "DecorSkull", Display = "Old Bear's birthday", Text = "He is far too old for so few candles, and far too polite to say so.", Scale = 0.75f, GlowDay = 0.8f, Moves = "flamea sway z 7 1.3; flamea breathe - .13 .8; flameb sway z 7 1.1 .3; flameb breathe - .13 .7 .5; flamec sway z 7 1.2 .6; flamec breathe - .13 .75 .2", Glow = "candle", LightColor = 0xffb050, LightRange = 3.2f, LightPower = 0.9f, LightAt = new Vector3(0f, 0.68f, 0.14f), Middle = new Vector3(-0.003f, 0.347f, -0.001f), Size = new Vector3(0.577f, 0.700f, 0.519f) },
			new Spec { Name = "DI_DecorFossil", Model = "DecorFossil", Display = "The stone fish", Text = "It has been holding its breath for a very long time.", Middle = new Vector3(0f, 0.300f, 0.016f), Size = new Vector3(0.540f, 0.600f, 0.227f) },
			new Spec { Name = "DI_DecorDrip", Model = "DecorDrip", Display = "The drip clock", Text = "Always on time, though it has never said which time.", Scale = 0.8f, GlowDay = 0.1f, GlowNight = 0.8f, Moves = "drop drop y -.215 3.4 .62; ringa breathe - .07 3.4; ringb ring y -.012 3.4 .92", LightColor = 0x70c8ff, LightRange = 2.2f, LightPower = 0.5f, LightAt = new Vector3(0f, 0.34f, 0.10f), Middle = new Vector3(-0.003f, 0.395f, 0.027f), Size = new Vector3(0.755f, 0.805f, 0.454f) },
			new Spec { Name = "DI_DecorPainting", Model = "DecorPainting", Display = "The oldest postcard", Text = "Weather fine, whale large, wish you were here.", Scale = 0.75f, GlowDay = 0.7f, Moves = "flame sway z 7 1.2; flame sway x 5 .9; flame breathe - .12 .7; flamein sway z 9 .8; flamein breathe - .15 .5", Glow = "candle", LightColor = 0xffa040, LightRange = 3.2f, LightPower = 0.95f, LightAt = new Vector3(0.24f, 0.46f, 0.22f), Middle = new Vector3(-0.023f, 0.347f, 0.022f), Size = new Vector3(0.647f, 0.698f, 0.481f) },
			new Spec { Name = "DI_DecorDragon", Model = "DecorDragon", Display = "The stone that snores", Text = "A perfectly ordinary stone. Please keep your voice down all the same.", Scale = 0.8f, Clear = true, Moves = "body breathe - .022 4.6; head bob y .007 4.6 .05; tail sway y 2.5 9.2; puff0 whiff -.5,1,.5 .22 9.2 .10; puff1 whiff -.5,1,.45 .18 9.2 .04", Middle = new Vector3(0.003f, 0.162f, 0.005f), Size = new Vector3(0.709f, 0.332f, 0.676f) },
			new Spec { Name = "DI_DecorKnight", Model = "DecorKnight", Display = "The unfinished knight", Text = "The sculptor only went out for lunch. The knight is being very patient about it.", Scale = 0.75f, GlowDay = 0.1f, GlowNight = 0.75f, Glow = "pulse", LightColor = 0xff90a8, LightRange = 2.6f, LightPower = 0.7f, LightAt = new Vector3(0f, 0.42f, 0.26f), Middle = new Vector3(0.002f, 0.345f, 0.005f), Size = new Vector3(0.555f, 0.698f, 0.449f) },
			new Spec { Name = "DI_DecorWorms", Model = "DecorWorms", Display = "Glow-worm curtain", Text = "Best hung somewhere dark. The worms would like it known that they are not beads.", Scale = 0.75f, GlowDay = 0.12f, Moves = "t0 sway z 5 3.6 0.0; t0 sway x 3 4.9 0.0; t1 sway z 4 4.1 0.13; t1 sway x 4 5.6 0.29; t2 sway z 6 3.3 0.26; t2 sway x 3.5 4.3 0.58; t3 sway z 5 4.6 0.39; t3 sway x 3 4.9 0.87; t4 sway z 4.5 3.6 0.52; t4 sway x 4 5.6 0.16; t5 sway z 5 4.1 0.65; t5 sway x 3.5 4.3 0.45; t6 sway z 4 3.3 0.78; t6 sway x 3 4.9 0.74; t7 sway z 6 4.6 0.91; t7 sway x 4 5.6 0.03; t8 sway z 5 3.6 0.04; t8 sway x 3.5 4.3 0.32; t9 sway z 4.5 4.1 0.17; t9 sway x 3 4.9 0.61; t10 sway z 5 3.3 0.3; t10 sway x 4 5.6 0.9; t11 sway z 4 4.6 0.43; t11 sway x 3.5 4.3 0.19; t12 sway z 6 3.6 0.56; t12 sway x 3 4.9 0.48", Glow = "pulse", LightColor = 0x50f0d0, LightRange = 3.2f, LightPower = 0.95f, LightAt = new Vector3(0f, 0.30f, 0.08f), Middle = new Vector3(0.002f, 0.327f, 0.003f), Size = new Vector3(0.827f, 0.685f, 0.396f) },
		};
	}
}
