using System.Collections.Generic;
using UnityEngine;

namespace DynamicIslands
{
	/// <summary>
	/// The tall sea vines (5 to 10 m) stay under the sea, as round Raft's own islands: in shallow water they are made smaller
	/// (12-27: the generator's finds in the shallows put them at full size, so a vine stood metres out of the water on most
	/// islands). In a world for every island, also older ones (IslandSpawner.SpawnBody); the editor shows what the file says.
	/// </summary>
	public static class SeaPlants
	{
		/// <summary>Their heights at size 1, from the foot.</summary>
		static readonly Dictionary<string, float> Heights = new Dictionary<string, float>
		{
			{ "SeaVine3", 7.51f }, { "SeaVine3_klump", 6.16f }, { "seavine_tongue", 10.4f }, { "Seavine_tongue", 10.36f },
		};
		/// <summary>How far under the sea's level the top stays (its waves).</summary>
		const float Under = 0.4f, Smallest = 0.12f;

		/// <summary>The size for a plant whose foot is at y: smaller when its top would stand out of the sea; one on land stays as it is.</summary>
		public static Vector3 Fit(string name, float y, Vector3 scale, float sea)
		{
			float height;
			if (name == null || !Heights.TryGetValue(name, out height)) return scale;
			float depth = sea - y, tall = height * Mathf.Abs(scale.y);
			if (depth < 0.3f || tall <= 0.01f || tall <= depth - Under) return scale;
			return scale * Mathf.Clamp((depth - Under) / tall, Smallest, 1f);
		}
	}
}
