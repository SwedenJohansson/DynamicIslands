using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>The old computer's sounds, made here: short notes and noise as a 16 bit mono WAV. No call into Unity.</summary>
	public static class PcTunes
	{
		public const int Rate = 22050;
		internal sealed class Tape
		{
			public readonly float[] A; public Tape(float seconds) { A = new float[(int)(seconds * Rate)]; }
			/// <summary>shape 0 a soft tone, 1 a square one, 2 a bell.</summary>
			public void Note(float at, float len, double hz, float loud, int shape = 0, double slide = 0)
			{
				int from = (int)(at * Rate), n = (int)(len * Rate); double p = 0;
				for (int i = 0; i < n && from + i < A.Length; i++)
				{
					float t = i / (float)Rate, e = Math.Min(1f, t / .006f) * (shape == 2 ? (float)Math.Exp(-t * 5 / len) : Math.Min(1f, (len - t) / (len * .5f))); p += (hz + slide * t) * 2 * Math.PI / Rate; double s = Math.Sin(p);
					double v = shape == 1 ? (s > 0 ? .5 : -.5) + s * .2 : shape == 2 ? s * .7 + Math.Sin(p * 2.01) * .22 * Math.Exp(-t * 6) + Math.Sin(p * 4.2) * .1 * Math.Exp(-t * 14) : s * .8 + Math.Sin(p * 2) * .15 + Math.Sin(p * 3) * .05; if (from + i >= 0) A[from + i] += (float)(v * e * loud);
				}
			}
			/// <summary>Noise that gets duller: soft 1 is dull from the start.</summary>
			public void Noise(float at, float len, float loud, float soft, int seed = 1) { var r = new Random(seed); int from = (int)(at * Rate), n = (int)(len * Rate); float y = 0; for (int i = 0; i < n && from + i < A.Length; i++) { float t = i / (float)n, k = (1 - soft) * (1 - t * .7f) + .02f; y += ((float)r.NextDouble() * 2 - 1 - y) * k; A[from + i] += y * loud * (1 - t) * (1 - t) * Math.Min(1f, i / 30f) / (float)Math.Sqrt(k + .05f) * .6f; } }
			public byte[] Wav()
			{
				var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(0x46464952); w.Write(36 + A.Length * 2); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write(A.Length * 2);
				foreach (float f in A) w.Write((short)(Math.Max(-1f, Math.Min(1f, f)) * 32000f)); w.Flush(); return m.ToArray();
			}
		}
		/// <summary>The sound as the bytes of a WAV file.</summary>
		static readonly Dictionary<PcSound, byte[]> ready = new Dictionary<PcSound, byte[]>();
		/// <summary>All of them made beforehand, on another thread (PcOs.WarmUp): the start tune alone takes 50 ms.</summary>
		internal static void Prepare() { foreach (PcSound s in new[] { PcSound.Start, PcSound.Stop, PcSound.Win }.Concat((PcSound[])Enum.GetValues(typeof(PcSound))).Distinct()) { lock (ready) if (ready.ContainsKey(s)) continue; byte[] b = Wav(s); lock (ready) ready[s] = b; } }
		/// <summary>The sound, from there when it is ready.</summary>
		public static byte[] Take(PcSound s) { byte[] b; lock (ready) if (ready.TryGetValue(s, out b)) return b; return Wav(s); }
		public static byte[] Wav(PcSound s)
		{
			Tape t;
			switch (s)
			{
				// (a wave that rolls in, and four notes of an open chord over it)
				case PcSound.Start: t = new Tape(2.6f); t.Noise(0, 2.2f, .12f, .97f); t.Note(0, 2.4f, 146.8, .16f); t.Note(.12f, 2.2f, 293.7, .2f, 2); t.Note(.34f, 2.1f, 440, .2f, 2); t.Note(.56f, 2f, 659.3, .18f, 2); t.Note(.9f, 1.6f, 880, .16f, 2); return t.Wav();
				case PcSound.Stop: t = new Tape(1.6f); t.Note(0, 1.2f, 659.3, .2f, 2); t.Note(.22f, 1.2f, 440, .2f, 2); t.Note(.46f, 1.1f, 293.7, .22f, 2); return t.Wav();
				case PcSound.Click: t = new Tape(.03f); t.Noise(0, .012f, .5f, .1f); t.Note(0, .02f, 1800, .12f); return t.Wav();
				case PcSound.Ding: t = new Tape(.5f); t.Note(0, .45f, 830.6, .3f, 2); t.Note(0, .3f, 1244.5, .12f, 2); return t.Wav();
				case PcSound.Boom: t = new Tape(1.1f); t.Noise(0, 1.05f, 1f, .93f); t.Noise(0, .12f, .5f, .4f, 2); t.Note(0, .5f, 95, .6f, 0, -110); return t.Wav();
				case PcSound.Eat: t = new Tape(.12f); t.Note(0, .05f, 523, .22f, 1); t.Note(.045f, .07f, 784, .22f, 1); return t.Wav();
				case PcSound.Card: t = new Tape(.09f); t.Noise(0, .035f, .5f, .35f); t.Noise(.03f, .05f, .3f, .6f, 3); return t.Wav();
				case PcSound.Win: t = new Tape(1.5f); double[] up = { 392, 523.3, 659.3, 784, 659.3, 784 }; float[] at = { 0, .13f, .26f, .39f, .58f, .71f }; for (int i = 0; i < up.Length; i++) t.Note(at[i], i == 5 ? .7f : .16f, up[i], .16f, 1); t.Note(.71f, .75f, 523.3, .1f, 1); return t.Wav();
				case PcSound.Splash: t = new Tape(.6f); t.Noise(0, .55f, .7f, .8f, 5); t.Note(.04f, .16f, 300, .1f, 0, 1400); return t.Wav();
				case PcSound.Knock: t = new Tape(.09f); t.Note(0, .07f, 210, .4f, 0, -900); t.Noise(0, .015f, .3f, .3f, 7); return t.Wav();
				case PcSound.Pop: t = new Tape(.08f); t.Note(0, .07f, 560, .24f, 1, 2600); return t.Wav();
				case PcSound.Row: t = new Tape(.5f); t.Note(0, .4f, 420, .16f, 1, -700); t.Noise(.12f, .36f, .5f, .8f, 6); return t.Wav();
				case PcSound.Jump: t = new Tape(.24f); t.Note(0, .22f, 260, .22f, 0, 1700); return t.Wav();
				case PcSound.Growl: t = new Tape(.9f); for (int i = 0; i < 9; i++) t.Note(i * .085f, .1f, 82 - Math.Abs(i - 4) * 4, .34f, 1, -40); t.Noise(0, .8f, .3f, .93f, 8); return t.Wav();
				default: t = new Tape(1f); double[] down = { 392, 370, 349.2, 329.6 }; for (int i = 0; i < 4; i++) t.Note(i * .17f, i == 3 ? .45f : .16f, down[i], .17f, 1, i == 3 ? -60 : 0); return t.Wav();
			}
		}
	}
}
