using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>Plays the old computer's sounds (PcTunes): quietly, under Raft's sliders and the computer's own.</summary>
	static class OldComputerSound
	{
		const float Loud = .28f; static readonly Dictionary<PcSound, FMOD.Sound> sounds = new Dictionary<PcSound, FMOD.Sound>(); static bool failed;
		/// <summary>Tests: the last one played, and how loud.</summary>
		internal static PcSound Last; internal static float LastVolume = -1f; internal static int Played;
		internal static void Play(PcSound what, PcSet set)
		{
			if (failed || set.Mute || set.Volume <= 0) return;
			try
			{
				FMOD.Sound s; if (!sounds.TryGetValue(what, out s)) { byte[] wav = PcTunes.Take(what); var info = new FMOD.CREATESOUNDEXINFO { cbsize = Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)), length = (uint)wav.Length }; if (FMODUnity.RuntimeManager.CoreSystem.createSound(wav, FMOD.MODE.OPENMEMORY | FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, ref info, out s) != FMOD.RESULT.OK) { failed = true; OldComputer.Warn("it stays silent"); return; } sounds[what] = s; }
				float v = Loud * ScareScream.Volume * set.Volume / 6f; FMOD.Channel c; if (FMODUnity.RuntimeManager.CoreSystem.playSound(s, ScareScream.MainGroup(), true, out c) != FMOD.RESULT.OK) return; c.setVolume(v); c.setPaused(false); Last = what; LastVolume = v; Played++;
			}
			catch (Exception e) { failed = true; OldComputer.Warn("it stays silent: " + e.Message); }
		}

		#region The radio

		static int tune = -1; static System.Threading.Tasks.Task<byte[]> cooking; static FMOD.Sound song; static bool loaded, playing; static FMOD.Channel air;
		/// <summary>Tests: the tune that is on, -1: none.</summary>
		internal static int TuneOn { get { return playing ? tune : -1; } }
		/// <summary>This one of the radio's tunes from its beginning (made on another thread, a second at most); -1: silence.</summary>
		internal static void Tune(int which)
		{
			if (tune < 0 && which < 0) return; if (loaded) { try { air.stop(); song.release(); } catch (Exception) { } } loaded = playing = false; cooking = null; tune = failed ? -1 : which; if (tune >= 0) { int n = tune; cooking = System.Threading.Tasks.Task.Run(() => PcSongs.Wav(n)); }
		}
		/// <summary>Seconds into it, as loud as the sliders stand now; -1: nothing is heard (yet, or any longer).</summary>
		internal static float TuneAt(PcSet set)
		{
			if (tune < 0 || set == null) return -1f;
			try
			{
				if (cooking != null)
				{
					if (!cooking.IsCompleted) return -1f; byte[] wav = cooking.IsFaulted ? null : cooking.Result; if (cooking.IsFaulted) OldComputer.Warn("a tune can't be made: " + cooking.Exception); cooking = null; if (wav == null) { tune = -1; return -1f; }
					var info = new FMOD.CREATESOUNDEXINFO { cbsize = Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)), length = (uint)wav.Length }; if (FMODUnity.RuntimeManager.CoreSystem.createSound(wav, FMOD.MODE.OPENMEMORY | FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, ref info, out song) != FMOD.RESULT.OK) { tune = -1; OldComputer.Warn("the radio stays silent"); return -1f; }
					loaded = true; if (FMODUnity.RuntimeManager.CoreSystem.playSound(song, ScareScream.MainGroup(), true, out air) != FMOD.RESULT.OK) return -1f; Louder(set); air.setPaused(false); playing = true; return 0f;
				}
				if (!playing) return -1f; bool still; uint ms; if (air.isPlaying(out still) != FMOD.RESULT.OK || !still) { playing = false; return -1f; } Louder(set); air.getPosition(out ms, FMOD.TIMEUNIT.MS); return ms / 1000f;
			}
			catch (Exception e) { tune = -1; playing = false; cooking = null; OldComputer.Warn("the radio stays silent: " + e.Message); return -1f; }
		}
		static void Louder(PcSet set) { air.setVolume(set.Mute ? 0f : .34f * ScareScream.Volume * set.Volume / 6f); }

		#endregion
	}
}
