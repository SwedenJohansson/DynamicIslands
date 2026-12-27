using System;
using System.Collections.Generic;
using System.Linq;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// "Only reached with an engine" (a world plan rule's tick box, WHERE part "engine=yes"; the user 2026-12-27: "a tick box in
	/// the storyline editor for if the engine is required to travel to the location").
	///   - The sea carries a raft along the world's +z and no sail turns it round: Raft.FixedUpdate adds the open sails to that
	///     drift and lets them take at most 0.8 of it away. So such an island comes straight AGAINST the wind (-z of the raft),
	///     where only an engine gets a raft to; a "near" one lies where its rule says.
	///   - It comes only once an engine stands on the raft. Until then the banner (when its frequency is tuned, or its moment
	///     came) and its quest book tab say what the raft still needs and which island has the plans.
	/// </summary>
	public static class RaftEngine
	{
		public const string EngineBlueprint = "Blueprint_MotorWheel", WheelBlueprint = "Blueprint_SteeringWheel";
		/// <summary>Why a rule's island doesn't come yet (WorldDirector.Bring's answer).</summary>
		internal const string Waits = "the raft has no engine yet";
		/// <summary>The way the sea carries every raft, sails or not.</summary>
		public static readonly Vector3 Drift = Vector3.forward;
		/// <summary>Tests: an engine (1) or none (0) whatever stands on the raft; -1 = as it is.</summary>
		internal static int Pretend = -1;

		static float lookedAt = -10f;
		static bool engine, wheel;

		static void Look()
		{
			if (Time.unscaledTime - lookedAt < 1f && Time.unscaledTime >= lookedAt) return;
			lookedAt = Time.unscaledTime;
			engine = wheel = false;
			try
			{
				foreach (Block b in BlockCreator.GetPlacedBlocks())
				{
					if (b == null || b.buildableItem == null) continue;
					if (!engine && b.GetComponentInChildren<MotorWheel>() != null) engine = true;
					else if (!wheel && b.GetComponentInChildren<SteeringWheel>() != null) wheel = true;
					if (engine && wheel) return;
				}
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [engine] " + e.Message); }
		}
		internal static void LookAgain() { lookedAt = -10f; }

		/// <summary>Whether an engine (Raft's or the turbo engine) stands on the raft; looked at once a second.</summary>
		public static bool OnRaft { get { if (Pretend >= 0) return Pretend > 0; Look(); return engine; } }
		public static bool WheelOnRaft { get { Look(); return wheel; } }

		/// <summary>The rule's island waits for the engine.</summary>
		internal static bool Missing(IntroRule r) { return r != null && r.Engine && !OnRaft; }

		/// <summary>Where the crew finds a blueprint: the first island of the plan that has it and is open to them, or "".</summary>
		static string PlansAt(string bp)
		{
			if (BlueprintSteps.Has(bp)) return "you have its plans";
			foreach (IntroRule r in StoryChain.BookRules)
			{
				if (r.What != "island" || !BlueprintBarrels.Of(r.WhatArg.Trim()).Contains(bp, StringComparer.OrdinalIgnoreCase)) continue;
				return StoryChain.Fired.Contains(r.Id) || StoryChain.Brought.Contains(r.Id) ? "its plans are on " + r.TabName : "its plans are on an island before it";
			}
			return "";
		}

		static string Line(string what, bool there, string bp)
		{
			string at = there ? "" : PlansAt(bp);
			return "- " + what + (there ? ": on the raft" : ": not on the raft yet" + (at.Length > 0 ? " (" + at + ")" : ""));
		}

		/// <summary>What the raft needs for the way to this island, one line each.</summary>
		public static string Needed(string title)
		{
			return title + " lies against the wind. Sails can't take the raft there, an engine can.\n" +
				Line("An engine", OnRaft, EngineBlueprint) + "\n" + Line("A steering wheel, to turn the raft", WheelOnRaft, WheelBlueprint) +
				"\n- Fuel in the engine";
		}

		/// <summary>Host: tells everyone what the way there needs.</summary>
		internal static void Tell(IntroRule r)
		{
			StoryChain.Banner(r.Label.Length > 0 ? r.Label : "Against the wind", Needed(r.Label.Length > 0 ? r.Label : "The next island"));
		}
	}
}
