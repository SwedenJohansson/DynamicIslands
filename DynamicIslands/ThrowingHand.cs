using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// A water balloon or a cream pie in the hand: hold the use button, let go, it flies; the longer, the farther (Raft's own ring shows how far, as with its
	/// anchor). The balloon is held on Raft's drumstick, its knot in the fist, the pie in the place of Raft's clay plate.
	/// </summary>
	public sealed class ThrowHand : MonoBehaviour
	{
		public bool IsPie; Bounds stick; Network_Player player; Transform root; Renderer look; int colour = -1; MaterialPropertyBlock block;
		float charge; bool pressed, wait = true;
		public bool Shown { get { return IsPie ? GetComponentsInChildren<GearPart>(true).Any(g => g.Shown) : look != null; } }
		/// <summary>Tests: is it drawn by this camera?</summary>
		internal bool SeenBy(Camera c) { return GetComponentsInChildren<GearPart>().Any(g => { Renderer r = g.GetComponent<Renderer>(); return g.Shown && r != null && r.enabled && (c.cullingMask & 1 << g.gameObject.layer) != 0; }); }
		/// <summary>Tests: the button is held (null: the real one).</summary>
		internal static bool? Button;
		/// <summary>How the balloon lies in the fist: place (m), turn (degrees), size; its model is four times as big, the knot down (-y).</summary>
		internal static string BalloonPose = ".115,.01,0 0,0,-90 .25";

		static ThrowHand Bare(GameObject o) { foreach (ConsumeComponent c in o.GetComponentsInChildren<ConsumeComponent>(true)) DestroyImmediate(c); foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) r.enabled = false; return o.GetComponent<ThrowHand>() ?? o.AddComponent<ThrowHand>(); }
		internal static void PutBalloon(GameObject o) { Bounds b = MonsterGearParts.BoxOf(o.transform, o); ThrowHand h = Bare(o); h.stick = b; }
		internal static void PutPie(GameObject o)
		{
			MeshFilter f = o.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && x.GetComponent<GearPart>() == null).OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
			ThrowHand h = Bare(o); h.IsPie = true; FishPart.Hang(f != null ? f.transform : o.transform, Throwing.PieModel, .2f); // (sculpted five times as big, as the dishes are)
		}

		void OnEnable() { charge = 0f; pressed = false; wait = true; colour = -1; if (IsPie) ThrowingFx.Ready(); }
		void OnDisable() { Ring(0f); charge = 0f; pressed = false; }

		void Update()
		{
			if (player == null) player = GetComponentInParent<Network_Player>(); if (!IsPie) Balloon(); if (player == null || !player.IsLocalPlayer) return;
			if (!OreHand.Holds(player, IsPie ? Throwing.Pie : Throwing.Balloon)) { Let(); return; }
			bool now = Down(); if (wait) { if (!now) wait = false; return; } // (the click that closed a menu or took it out doesn't throw it)
			if (now)
			{
				if (!pressed) { if (!Throwing.CanThrow(player)) { if (CanvasHelper.ActiveMenu != MenuType.None) wait = true; return; } pressed = true; charge = 0f; } else if (CanvasHelper.ActiveMenu != MenuType.None || player.PlayerScript.IsDead) { Let(); wait = true; return; }
				charge = Mathf.Min(1f, charge + Time.deltaTime / Throwing.FullCharge); Ring(Mathf.Max(0.02f, charge));
			}
			else if (pressed) { float c = charge; Let(); if (CanvasHelper.ActiveMenu == MenuType.None) Throwing.Throw(player, IsPie, c); }
		}
		void Let() { if (!pressed) return; Ring(0f); pressed = false; charge = 0f; }
		void Ring(float x) { if (x <= 0f && !pressed && charge <= 0f) return; CanvasHelper c = ComponentManager<CanvasHelper>.Value; if (c == null) return; if (x > 0f) c.SetLoadCircle(x); else c.SetLoadCircle(false); }

		/// <summary>The use button, mouse or gamepad.</summary>
		static bool Down()
		{
			if (Button.HasValue) return Button.Value;
			try { PlayerInput p = PlayerInput.GetPlayerByIndex(0); if (p != null) return SimpleMonoBehaviourSingleton<CustomInputConfig>.Instance.IsPressed(p.actions["Fire"], "LMB"); } catch (Exception e) { Throwing.Once("the use button", e); }
			return MyInput.GetButton("LMB");
		}

		void Balloon()
		{
			if (root == null)
			{
				// (the drumstick's long side is the fist's; the hand is a little before its middle, away from the meat: as OreHand.Show)
				string p; if (!MonsterGearParts.Tried.TryGetValue(Throwing.Balloon, out p)) p = BalloonPose; float[] v = p.Split(' ').SelectMany(MonsterGearParts.Nums).ToArray();
				Vector3 s = stick.size, big = transform.lossyScale; float one = 1f / Mathf.Max(0.001f, Mathf.Abs(big.x)), far = Mathf.Max(s.x, s.y, s.z); Quaternion along = far == s.x ? Quaternion.identity : far == s.z ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(0f, 0f, 90f);
				Renderer stickLook = GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => !(r is ParticleSystemRenderer)); var g = new GameObject("CI_Held") { layer = stickLook != null ? stickLook.gameObject.layer : gameObject.layer }; root = g.transform; root.SetParent(transform, false);
				root.localPosition = stick.center + along * new Vector3(-0.15f * far, 0f, 0f) + along * new Vector3(v[0], v[1], v[2]) * one; root.localRotation = along * Quaternion.Euler(v[3], v[4], v[5]); root.localScale = Vector3.one * v[6] * one; GearPart.Hang(root, Throwing.BalloonModel, null, null); ViewLayer.Follow(g, stickLook != null ? stickLook.transform : transform);
			}
			if (look == null) { GearPart g = root.GetComponentInChildren<GearPart>(true); if (g != null && g.Shown) look = g.GetComponent<Renderer>(); colour = -1; }
			int c = Throwing.NextColour(player); if (look == null || c == colour) return; colour = c; if (block == null) block = new MaterialPropertyBlock(); block.SetColor("_Color", Throwing.Colours[c]); look.SetPropertyBlock(block);
		}
		/// <summary>Tests: another pose.</summary>
		internal void Again() { if (root != null) DestroyImmediate(root.gameObject); root = null; look = null; }
	}
}
