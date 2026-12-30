using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The deck radio's tunes, written by rule and played by arithmetic: every one has its chords, a figure of two bars that comes back changed, a bass and a little percussion. The same
	/// notes on every machine. No call into Unity; Wav takes a moment and may run on another thread.
	/// </summary>
	public static class PcSongs
	{
		public sealed class Note { public float At, Long; public int Key; public float Loud; public int Shape; }
		public sealed class Song { public string Name, By; public int Pace, Beats, Root, Seed; public bool Minor; public int[] Chords; public int Lead, Bass; public float Swing; internal List<Note> notes; internal float seconds; }
		public static readonly Song[] All = {
			new Song { Name = "Low tide", By = "The Driftwood Trio", Pace = 104, Beats = 3, Root = 62, Seed = 11, Chords = new[] { 0, 5, 3, 4, 0, 2, 3, 4, 5, 2, 3, 0, 3, 1, 4, 4 }, Lead = 2, Bass = 0 },
			new Song { Name = "Barrel hop", By = "Nets & Hooks", Pace = 148, Beats = 4, Root = 60, Seed = 23, Chords = new[] { 0, 0, 3, 3, 0, 5, 1, 4, 3, 3, 0, 5, 1, 4, 0, 4 }, Lead = 1, Bass = 1, Swing = .16f },
			new Song { Name = "Night shift", By = "Lantern Club", Pace = 84, Beats = 4, Root = 57, Seed = 37, Minor = true, Chords = new[] { 0, 5, 2, 6, 0, 3, 5, 4, 5, 6, 0, 2, 3, 5, 4, 4 }, Lead = 0, Bass = 2 },
			new Song { Name = "Gull parade", By = "The Beak Street Band", Pace = 126, Beats = 4, Root = 65, Seed = 53, Chords = new[] { 0, 4, 0, 3, 1, 4, 5, 4, 3, 0, 1, 5, 3, 4, 0, 0 }, Lead = 1, Bass = 3 } };
		static readonly int[] major = { 0, 2, 4, 5, 7, 9, 11 }, minor = { 0, 2, 3, 5, 7, 8, 10 };
		static int Key(Song s, int step) { int o = (int)Math.Floor(step / 7.0), d = step - o * 7; int[] scale = s.Minor ? minor : major; return s.Root + o * 12 + scale[d]; }
		public static float Seconds(Song s) { Notes(s); return s.seconds; }

		/// <summary>The notes, in their order.</summary>
		public static List<Note> Notes(Song s)
		{
			lock (s)
			{
				if (s.notes != null) return s.notes; var l = new List<Note>(); var r = new Random(s.Seed); float beat = 60f / s.Pace; int bars = s.Chords.Length; Func<float, float> when = b => { int whole = (int)Math.Floor(b); float part = b - whole; if (s.Swing > 0f && part > .4f && part < .6f) part += s.Swing; return (whole + part) * beat; };
				// (two figures of rhythm, half beats a bar: where notes begin)
				var figures = new List<int[]>(); for (int f = 0; f < 4; f++) { var starts = new List<int> { 0 }; for (int h = 1; h < s.Beats * 2; h++) if (r.NextDouble() < (h % 2 == 0 ? .72 : s.Pace > 120 ? .34 : .24) * (f == 3 ? .5 : 1)) starts.Add(h); figures.Add(starts.ToArray()); } int[] order = { 0, 1, 0, 2, 0, 1, 0, 3, 2, 2, 1, 3, 0, 1, 2, 3 };
				for (int turn = 0; turn < 2; turn++)
				{
					int step = 7, bar0 = turn * bars; var figureSteps = new Dictionary<int, int[]>();
					for (int b = 0; b < bars; b++)
					{
						int chord = s.Chords[b], fig = order[b % order.Length]; int[] starts = figures[fig]; float t0 = (bar0 + b) * s.Beats; int[] moves; if (!figureSteps.TryGetValue(fig, out moves)) { moves = new int[starts.Length]; for (int i = 1; i < moves.Length; i++) moves[i] = r.Next(100) < 62 ? r.Next(2) == 0 ? 1 : -1 : r.Next(2) == 0 ? 2 : -2; figureSteps[fig] = moves; }
						for (int i = 0; i < starts.Length; i++)
						{
							int want = step + moves[i]; bool strong = starts[i] == 0 || starts[i] == (s.Beats == 4 ? 4 : 99) || i == starts.Length - 1; if (strong) want = Near(want, chord); while (want > 12) want = Near(want - 3, chord); while (want < 4) want = Near(want + 3, chord); step = want; float a = t0 + starts[i] / 2f, end = t0 + (i + 1 < starts.Length ? starts[i + 1] / 2f : s.Beats); if (b == bars - 1 && turn == 1 && i > 0) continue; if (b == bars - 1 && turn == 1) { step = want = 7; end = t0 + s.Beats; }
							l.Add(new Note { At = when(a), Long = Math.Max(.09f, (when(end) - when(a)) * (s.Bass == 1 ? .6f : .92f)), Key = Key(s, want), Loud = strong ? .2f : .16f, Shape = s.Lead }); if (turn == 1 && strong && b % 2 == 1) l.Add(new Note { At = when(a), Long = (when(end) - when(a)) * .9f, Key = Key(s, Near(want - 2, chord)), Loud = .08f, Shape = s.Lead });
						}
						int root = Key(s, chord) - 24, fifth = Key(s, chord + 4) - 24; if (root < 36) { root += 12; fifth += 12; }
						if (s.Bass == 0) { l.Add(N(when(t0), beat * 2.6f, root, .2f, 0)); for (int k = 1; k < 3; k++) foreach (int c in new[] { 2, 4 }) l.Add(N(when(t0 + k), beat * .7f, Key(s, chord + c) - 12, .07f, 2)); }
						else if (s.Bass == 1) for (int k = 0; k < 4; k++) { l.Add(N(when(t0 + k), beat * .55f, k % 2 == 0 ? root : fifth, .2f, 0)); foreach (int c in new[] { 2, 4 }) l.Add(N(when(t0 + k + .5f), beat * .25f, Key(s, chord + c) - 12, .06f, 1)); l.Add(N(when(t0 + k + .5f), .04f, -1, .05f, 9)); }
						else if (s.Bass == 2) { l.Add(N(when(t0), beat * 3.8f, root, .2f, 0)); for (int k = 0; k < 8; k++) l.Add(N(when(t0 + k * .5f), beat * .9f, Key(s, chord + new[] { 0, 2, 4, 7, 4, 2, 4, 2 }[k]) - 12, .055f, 2)); }
						else for (int k = 0; k < 4; k++) { l.Add(N(when(t0 + k), beat * .4f, k == 0 ? root : k == 2 ? fifth : root + 12, .2f, 0)); if (k % 2 == 1) { l.Add(N(when(t0 + k), .09f, -1, .12f, 9)); foreach (int c in new[] { 0, 2, 4 }) l.Add(N(when(t0 + k), beat * .3f, Key(s, chord + c) - 12, .05f, 1)); } if (b % 4 == 3 && k == 3) { l.Add(N(when(t0 + 3.5f), .06f, -1, .1f, 9)); } }
					}
				}
				s.seconds = bars * 2 * s.Beats * beat + 1.2f; return s.notes = l.OrderBy(n => n.At).ToList();
			}
		}
		static Note N(float at, float len, int key, float loud, int shape) { return new Note { At = at, Long = len, Key = key, Loud = loud, Shape = shape }; }
		/// <summary>The step of this chord next to that step.</summary>
		static int Near(int step, int chord) { for (int d = 0; ; d++) for (int g = -1; g <= 1; g += 2) { int q = ((step + d * g - chord) % 7 + 7) % 7; if (q == 0 || q == 2 || q == 4) return step + d * g; } }
		public static double Hertz(int key) { return 440 * Math.Pow(2, (key - 69) / 12.0); }
		public static byte[] Wav(int tune) { Song s = All[tune]; List<Note> l = Notes(s); var t = new PcTunes.Tape(s.seconds); int i = 0; foreach (Note n in l) { if (n.Shape == 9) t.Noise(n.At, n.Long, n.Loud, .25f, ++i % 5 + 1); else t.Note(n.At, n.Long, Hertz(n.Key), n.Loud, n.Shape); } return t.Wav(); }
	}

	/// <summary>The deck radio: four tunes, a lamp, and bars that dance.</summary>
	public sealed class PcRadio : PcWindow
	{
		int held = -1, tune; bool on, heard; float t, since; readonly float[] bars = new float[14]; static readonly string[] keys = { "back", "play", "stop", "next" };
		public PcRadio() { Icon = "radio"; Title = "Deck radio"; W = 288; H = 196; }
		public bool On { get { return on; } } public override bool Restless { get { return on; } }
		PcSongs.Song S { get { return PcSongs.All[tune]; } }
		public void Go(int n) { tune = (n + PcSongs.All.Length) % PcSongs.All.Length; on = true; heard = false; since = 0f; IPcMore m = Os.Near.More; if (m != null) m.Play(tune); Os.Dirty(); }
		void Stop() { on = false; IPcMore m = Os.Near.More; if (m != null) m.Play(-1); Os.Dirty(); }
		public override void Closing() { if (on) Stop(); } public override void Left() { if (on) Stop(); }
		float At { get { IPcMore m = Os.Near.More; return on && m != null ? m.Playing : -1f; } }
		public override bool Tick(float dt)
		{
			t += dt; bool moves = false; float at = At; if (on) { since += dt; if (at >= 0f) heard = true; else if (heard || since > 12f) { Go(tune + 1); return true; } }
			var up = new float[bars.Length]; if (at >= 0f) { List<PcSongs.Note> l = PcSongs.Notes(S); for (int i = 0; i < l.Count; i++) { if (l[i].At > at) break; float a = at - l[i].At; if (a > l[i].Long) continue; int k = l[i].Key < 0 ? 12 + i % 2 : Math.Max(0, Math.Min(13, (l[i].Key - 36) / 4)); up[k] = Math.Max(up[k], (.45f + l[i].Loud * 2.6f) * (1f - .6f * a / l[i].Long)); } }
			for (int i = 0; i < bars.Length; i++) { float was = bars[i]; bars[i] = Math.Max(Math.Min(1f, up[i]), was - dt * 1.7f); if (bars[i] < 0f) bars[i] = 0f; if (Math.Abs(bars[i] - was) > .001f) moves = true; } return on || moves;
		}
		public override void Draw(PcScreen g)
		{
			g.Fill(8, 8, W - 16, 74, 0x101814); g.Sunken(8, 8, W - 16, 74); float at = At; string time = at >= 0f ? (int)at / 60 + ":" + ((int)at % 60).ToString("00") : "-:--"; const int lit = 0x5CE08C, dim = 0x1E4A30; g.Text(18, 17, S.Name, on ? lit : dim, true); g.Text(18, 30, S.By, on ? 0x3CA064 : dim); g.Right(W - 18, 17, time, on ? lit : dim, true); int all = (int)PcSongs.Seconds(S); g.Right(W - 18, 30, "of " + all / 60 + ":" + (all % 60).ToString("00"), on ? 0x3CA064 : dim);
			for (int i = 0; i < bars.Length; i++) for (int k = 0; k < 8; k++) { bool y = bars[i] * 8 > k; g.Fill(18 + i * 18, 74 - k * 4, 15, 3, y ? k > 6 ? 0xE8542C : k > 4 ? 0xF8D038 : lit : 0x18241C); }
			for (int i = 0; i < 4; i++) { int x = 8 + i * 48; bool d = held == i || i == 1 && on; if (d) g.Pushed(x, 92, 44, 24); else g.Raised(x, 92, 44, 24); int o = d ? 1 : 0, cx = x + 16 + o, cy = 99 + o; if (i == 1) g.Poly(0x1E6E2C, 0, cx + 1, cy, cx + 11, cy + 5, cx + 1, cy + 10); else if (i == 2) g.Fill(cx + 1, cy, 10, 10, 0x8A1420); else if (i == 3) { g.Poly(0, -1, cx, cy, cx + 8, cy + 5, cx, cy + 10); g.Fill(cx + 9, cy, 3, 11, 0); } else { g.Poly(0, -1, cx + 11, cy, cx + 3, cy + 5, cx + 11, cy + 10); g.Fill(cx, cy, 3, 11, 0); } }
			g.Oval(W - 74, 98, 12, 12, on && (int)(t * 2) % 2 == 0 ? 0xF83030 : 0x6A1010, 0x2A0808); g.Text(W - 56, 101, on ? "ON THE AIR" : "silence", on ? 0 : PcLook.Shade);
			g.Fill(8, 126, W - 16, 60, 0xFFFFFF); g.Sunken(8, 126, W - 16, 60); for (int i = 0; i < PcSongs.All.Length; i++) { int y = 127 + i * 14 + 1; if (i == tune) g.Fill(8, y, W - 16, 14, PcLook.Chosen); int c = i == tune ? 0xFFFFFF : 0; g.Text(14, y + 4, i + 1 + ".  " + PcSongs.All[i].Name, c, i == tune && on); g.Right(W - 14, y + 4, PcSongs.All[i].By, i == tune ? 0xD0D8F0 : PcLook.Shade); }
		}
		int Hit(int x, int y) { return y >= 92 && y < 116 && x >= 8 && x < 200 && (x - 8) % 48 < 44 ? (x - 8) / 48 : -1; }
		public override void Down(int x, int y, int b, bool twice) { held = Hit(x, y); int r = (y - 128) / 14; if (y >= 128 && r < PcSongs.All.Length && x >= 8 && x < W - 8) { if (twice || on) Go(r); else tune = r; } }
		public override void Up(int x, int y, int b) { int h = held; held = -1; if (h < 0 || Hit(x, y) != h) return; if (h == 0) Pick(tune - 1); else if (h == 3) Pick(tune + 1); else if (h == 1) Go(tune); else Stop(); }
		void Pick(int n) { if (on) Go(n); else tune = (n + PcSongs.All.Length) % PcSongs.All.Length; }
		public override void Press(PcKey k) { if (k == PcKey.Enter) { if (on) Stop(); else Go(tune); } else if (k == PcKey.Up) Pick(tune - 1); else if (k == PcKey.Down) Pick(tune + 1); }
		public override void Type(char c) { if (c == ' ') Press(PcKey.Enter); }
	}
}
