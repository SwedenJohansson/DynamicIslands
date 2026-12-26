using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The shadow of a dug tunnel's rock: its lining's alone, thrown by a mesh of its own that is never drawn (12-26). The rock used to throw
	/// it whole, and the rim round the mouth shaded its own inside: a black, jagged ring between the hill and the lit passage behind it.
	/// The lining still keeps the sun off the passage's floor where the ground over it is cut away, and a passage over the ground still has
	/// a shadow beside it.
	/// </summary>
	public class TunnelShade : MonoBehaviour
	{
		public const string ShadeName = "DigShade";
		Mesh mesh;

		/// <summary>Hangs the shade under the rock, from the rock's mesh as it is now (its part 0, the lining).</summary>
		public static void Throw(MeshRenderer rock)
		{
			if (rock == null) return;
			MeshFilter mf = rock.GetComponent<MeshFilter>();
			Mesh from = mf != null ? mf.sharedMesh : null;
			Transform had = rock.transform.Find(ShadeName);
			int[] tri = from != null && from.subMeshCount > 0 ? from.GetTriangles(0) : new int[0];
			rock.shadowCastingMode = tri.Length > 0 ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
			if (tri.Length == 0) { if (had != null) Destroy(had.gameObject); return; }
			// (both sides: a shadow mesh is culled as its shader says, and the sun meets the roof from behind)
			var both = new int[tri.Length * 2];
			for (int i = 0; i < tri.Length; i += 3)
			{
				both[i] = both[tri.Length + i] = tri[i];
				both[i + 1] = both[tri.Length + i + 2] = tri[i + 1];
				both[i + 2] = both[tri.Length + i + 1] = tri[i + 2];
			}
			GameObject go = had != null ? had.gameObject : new GameObject(ShadeName);
			go.transform.SetParent(rock.transform, false);
			go.layer = rock.gameObject.layer;
			TunnelShade me = UIKit.Ensure<TunnelShade>(go);
			if (me.mesh == null) me.mesh = new Mesh { name = ShadeName };
			me.mesh.Clear();
			me.mesh.indexFormat = from.indexFormat;
			me.mesh.vertices = from.vertices;
			me.mesh.triangles = both;
			me.mesh.RecalculateBounds();
			UIKit.Ensure<MeshFilter>(go).sharedMesh = me.mesh;
			MeshRenderer mr = UIKit.Ensure<MeshRenderer>(go);
			mr.sharedMaterial = rock.sharedMaterials[0];
			mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
			mr.receiveShadows = false;
		}

		void OnDestroy() { if (mesh != null) Destroy(mesh); }
	}
}
