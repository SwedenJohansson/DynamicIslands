using System;
using DynamicIslands.Editor;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// An animal put down on an island stays on its ground. Raft sets it 0.9 m under its carrier's middle, on every game: for a
	/// player on the same PC that is a few cm over the ground, for a friend's body on the host's game it was 2 cm under it, and
	/// from there it fell through the terrain (llama Bramble, 4.5 m under The Tin Moon Fair, 12-31). Lifted onto the floor
	/// within 1.2 m over it; one on or over its floor is left as Raft put it.
	/// </summary>
	[HarmonyPatch(typeof(AI_NetworkBehaviour_Domestic), "SetStopCarriedOffsets")]
	static class AnimalDrop
	{
		const float Up = 1.2f, Over = 0.05f;

		static void Postfix(AI_NetworkBehaviour_Domestic __instance)
		{
			try
			{
				Transform t = __instance.transform;
				RaycastHit h;
				// (a friend standing right there is no floor)
				int mask = ((int)LayerMasks.MASK_GroundMask | (int)LayerMasks.MASK_GroundMask_NonRaft | (1 << IslandSpawner.TerrainLayer)) & ~LayerMask.GetMask("RemotePlayer", "LocalPlayer");
				if (Physics.Raycast(t.position + Vector3.up * Up, Vector3.down, out h, Up + Over, mask, QueryTriggerInteraction.Ignore) && h.normal.y > 0.4f && !h.transform.IsChildOf(t))
					t.position = new Vector3(t.position.x, h.point.y + Over, t.position.z);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] An animal put down: " + e.Message); }
		}
	}
}
