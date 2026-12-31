using System;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the mod hangs on something a player holds or wears is drawn by the camera that draws that thing. Raft draws its own player's hands with a camera of
	/// their own (layer HandCamera) and, when he is seen from outside, moves everything it knew on that layer when the player was made to the world's layer
	/// (PlayerFOVManager); what is hung there later it doesn't know: that vanished from outside, or was cut by walls once back. So no part keeps the layer
	/// it was made with; this one compares two numbers a frame, and only while the part is there.
	///   - Follow: a part of a thing in the hand, or under a worn model of Raft's: the layer of what it hangs on.
	///   - Worn: a part on one of the player's bones, which are there in both views: like Raft's own models, the one for his own eyes only on his forearms and
	///     hands, the one for everybody else only while Raft shows its model (nothing before his own eyes).
	/// </summary>
	public sealed class ViewLayer : MonoBehaviour
	{
		// (nothing of it is kept in a copy that is made of the part for elsewhere)
		[NonSerialized] Transform like; [NonSerialized] Network_Player player; [NonSerialized] GameObject model; [NonSerialized] bool eyes, others, arm, modelIsOwn; [NonSerialized] int layer = -1, seen = -1;
		static int hands = -1;
		/// <summary>Raft's layer for what a player sees of himself.</summary>
		internal static int Hands { get { if (hands < 0) hands = Mathf.Max(0, LayerMask.NameToLayer("HandCamera")); return hands; } }
		/// <summary>Is this machine's own player seen from outside?</summary>
		internal static bool Outside(Network_Player p) { CharacterModelModifications m = p.currentModel; return m != null && m.thirdPersonSettings != null && m.thirdPersonSettings.ThirdPersonModel; }

		static ViewLayer On(GameObject part) { ViewLayer v = part.GetComponent<ViewLayer>(); return v != null ? v : part.AddComponent<ViewLayer>(); }
		/// <summary>The part and all under it goes with the layer of this, if a player holds or wears it (anywhere else: nothing to follow).</summary>
		internal static void Follow(GameObject part, Transform like)
		{
			if (part == null || like == null || like.GetComponentInParent<Network_Player>(true) == null) return; ViewLayer v = On(part); v.like = like; v.LateUpdate();
		}
		/// <summary>A part on a player's bone. model: Raft's own model it belongs to (null: none); eyes: it is for the player's own eyes, others: for everybody else's and his own from outside.</summary>
		internal static void Worn(GameObject part, Network_Player p, string bone, GameObject model, bool eyes, bool others)
		{
			if (part == null || p == null) return; ViewLayer v = On(part); v.player = p; v.model = model; v.eyes = eyes; v.others = others; v.modelIsOwn = eyes && !others;
			v.arm = bone.IndexOf("forearm", StringComparison.OrdinalIgnoreCase) >= 0 || bone.IndexOf("hand", StringComparison.OrdinalIgnoreCase) >= 0; v.LateUpdate();
		}

		void LateUpdate()
		{
			int want;
			if (player != null)
			{
				bool outside = !player.IsLocalPlayer || Outside(player), show = outside ? others && (model == null || model.activeInHierarchy) : eyes && arm && (!modelIsOwn || model == null || model.activeInHierarchy);
				if (seen != (show ? 1 : 0)) { seen = show ? 1 : 0; foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !show; }
				if (!show) return; SkinnedMeshRenderer body = outside && player.currentModel != null ? player.currentModel.fullBodyMesh : null; want = !outside ? Hands : body != null ? body.gameObject.layer : 0;
			}
			else { if (like == null) return; want = like.gameObject.layer; }
			if (want == layer) return; layer = want; foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = want;
		}
	}
}
