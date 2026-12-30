using System;
using System.Collections.Generic;
using System.Linq;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The goods of the trading post that do something when they are used (TrophySpecs.Spec.Use): the fish sings its one song on Raft's own piano, the tin
	/// deckhand is wound up and marches on the spot, the clam opens and answers the question somebody has thought of. Everyone near by sees and hears it:
	/// a player tells the host, the host everyone (IslandNetMessage.Shop, Name "use": Index = the block, Count = which answer). Nothing is saved.
	/// How the joints move meanwhile: Spec.UseMoves, over the usual movements (TrophyModel).
	/// </summary>
	public sealed class ShopUse : MonoBehaviour, IRaycastable
	{
		public static readonly List<ShopUse> All = new List<ShopUse>();
		const float Near = 14f, HearAnswer = 7f; const string Piano = "event:/raft/piano";

		/// <summary>"Drunken Sailor", as old as the sea shanties are: the piano's white keys (1 to 24; 8 and 15 are C) and how many short steps each lasts.</summary>
		static readonly int[] Song = { 13, 2, 13, 1, 13, 1, 13, 2, 13, 1, 13, 1, 13, 2, 9, 2, 11, 2, 13, 2, 12, 2, 12, 1, 12, 1, 12, 2, 12, 1, 12, 1, 12, 2, 8, 2, 10, 2, 12, 2,
			13, 2, 13, 1, 13, 1, 13, 2, 13, 1, 13, 1, 13, 2, 14, 2, 15, 2, 16, 2, 15, 2, 13, 2, 12, 2, 10, 2, 9, 4, 9, 4 };
		const float Step = 0.135f, March = 20f, Opened = 9f;
		static readonly int[] Chime = { 16, 18, 20, 23 };

		/// <summary>What the clam says. (A question with a yes or a no in mind; some answers are only the sea's.)</summary>
		public static readonly string[] Answers =
		{
			"Yes. The tide says so, and the tide is never late.", "No. Ask the gulls, they said no as well.", "Yes, but bring a rope.", "Not today. Tomorrow has better weather.", "Certainly. I would bet a pearl on it.", "I see... seaweed. A great deal of seaweed.",
			"It will happen when you have stopped waiting for it.", "Only if you are kind to the shark.", "The answer is under your feet. Mind the planks.", "No, and you knew that already.", "Yes, and sooner than you have packed.", "The pearl is cloudy. Give it a wipe and ask again.",
			"Two people know. One of them is a crab.", "Sail on. You will laugh about it later.", "Yes. Do not tell the others I was so sure.", "It would be wiser to eat something first.", "The wind is against it, but the wind is often wrong.", "I would not. But I am a clam.",
			"What you look for floats. Look on the other side.", "Ask me again when the moon is up. I am better by moonlight.",
		};

		TrophySpecs.Spec spec; Block block; bool ready; float started = -100f, until = -100f; int note, lastStep = -1; float nextNote; readonly List<FMOD.Studio.EventInstance> ringing = new List<FMOD.Studio.EventInstance>();

		/// <summary>How much of its use shows: 0 = none, 1 = all of it.</summary>
		public float Weight { get; private set; }
		public float Since { get { return Time.time - started; } }
		public bool Busy { get { return Time.time < until; } }
		public uint Index { get { return block != null ? block.ObjectIndex : 0u; } }
		/// <summary>Tests: how often it was used, its last answer and how many notes it has sung.</summary>
		public int Uses { get; private set; } public string Answer { get; private set; } public int Notes { get; private set; }

		void OnEnable() { All.Add(this); }
		void OnDisable() { All.Remove(this); while (ringing.Count > 0) Stop(0); until = -100f; Weight = 0f; }

		void Update()
		{
			if (!ready)
			{
				// (the one that only shows where it will stand can't be used)
				if (block == null) block = GetComponent<Block>(); if (block == null || !block.hasBeenPlaced) return; TrophyModel m = GetComponent<TrophyModel>(); spec = m != null ? m.Spec : null; if (spec == null) return;
				ready = true; try { GameObject h = CustomNote.InteractHolder(gameObject); h.GetComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { this }); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] " + spec.Display + " can't be used: " + e.Message); }
			}
			bool busy = Busy; if (!busy && Weight <= 0f) { if (ringing.Count > 0) Stop(0); return; }
			Weight = Mathf.MoveTowards(Weight, busy ? 1f : 0f, Time.deltaTime * (spec.Use == "ask" ? 1.6f : 3f)); if (!busy) return;
			if (spec.Use == "sing") { if (Time.time >= nextNote && note < Song.Length) { while (ringing.Count > 3) Stop(0); Note(Song[note], 0.5f); Notes++; nextNote += Song[note + 1] * Step; note += 2; } }
			else if (spec.Use == "wind") { int s = (int)(Since / 0.4f); if (s != lastStep) { lastStep = s; ThreeBlock.Knock(transform.position); } }
			else if (note < Chime.Length && Time.time >= nextNote) { Note(Chime[note++], 0.3f); nextNote += 0.16f; }
		}

		string Hint { get { return spec.Use == "sing" ? "Ask for a song" : spec.Use == "wind" ? "Wind up" : "Think of a question and ask"; } }

		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; if (Busy || spec == null) return;
			if (hints != null) hints.ShowText(Hint, CustomNote.InteractKey, 0, 0, true);
			if (!CustomNote.InteractPressed()) return; if (hints != null) hints.HideDisplayTexts(); Use();
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }

		/// <summary>This player uses it: seen here at once, and by the others through the host.</summary>
		public void Use()
		{
			if (Busy) return; int n = UnityEngine.Random.Range(0, Answers.Length); Begin(n);
			IslandNetwork.SendShop(new IslandNetMessage { Name = "use", Index = unchecked((int)Index), Count = n }, null);
		}

		void Begin(int n)
		{
			if (Busy || !ready) return; started = Time.time; note = 0; lastStep = -1; nextNote = Time.time + 0.15f; Uses++;
			float length = spec.Use == "wind" ? March : Opened; if (spec.Use == "sing") { length = 0.3f; for (int i = 1; i < Song.Length; i += 2) length += Song[i] * Step; }
			until = Time.time + length; if (spec.Use != "ask") return;
			Answer = Answers[((n % Answers.Length) + Answers.Length) % Answers.Length]; Network_Player me = RAPI.GetLocalPlayer();
			if (me != null && (me.transform.position - transform.position).sqrMagnitude < HearAnswer * HearAnswer) DynamicIslands.Notify(spec.Display + ": \"" + Answer + "\"");
		}

		/// <summary>Someone used one of them: the host passes it on, everybody sees it.</summary>
		internal static void OnMessage(IslandNetMessage msg)
		{
			uint i = unchecked((uint)msg.Index); ShopUse u = i == 0 ? null : All.FirstOrDefault(x => x.Index == i && x.ready);
			// (the host only passes on what it can see: one of these, and not in use already)
			if (Raft_Network.IsHost) { if (u == null || u.Busy) return; IslandNetwork.SendShop(new IslandNetMessage { Name = "use", Index = msg.Index, Count = msg.Count }, null); }
			if (u != null) u.Begin(msg.Count);
		}

		void Note(int key, float loud)
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null || (me.transform.position - transform.position).sqrMagnitude > Near * Near) return;
			try
			{
				FMOD.Studio.EventInstance n = FMODUnity.RuntimeManager.CreateInstance(Piano); n.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(transform.position)); n.setVolume(loud);
				n.setParameterByName("pitch", key); n.start(); n.setParameterByName("pitch", key); ringing.Add(n);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] " + spec.Display + ": " + e.Message); }
		}
		void Stop(int i) { try { ringing[i].stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT); ringing[i].release(); } catch { } ringing.RemoveAt(i); }
	}
}
