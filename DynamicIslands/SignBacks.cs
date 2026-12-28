using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Raft's wooden sign (Note_Sign) has its paper and its title on one side only (its own -z), so who walks up from the other
	/// side meets a bare board on a post: about a third of the signs on The Drowned Gambit's islands stood that way (12-26), and
	/// there are signs on 146 older recipes. Every readable sign gets its written face on both sides: a second copy of the
	/// boards, the paper and the title, turned round the post. Not where something stands against its back (a wall): it would
	/// stick into it, and nobody reads it from there.
	/// </summary>
	public class SignBacks : MonoBehaviour
	{
		public const string BackName = "CI_SignBack", SignName = "Note_Sign";

		/// <summary>Marks a sign to look at when its island is up (the wall behind it may be spawned after it).</summary>
		public static void Mark(GameObject go, string name)
		{
			if (name == SignName && go.GetComponent<SignBacks>() == null) go.AddComponent<SignBacks>();
		}

		public static void OnIslandReady(GameObject root)
		{
			SignBacks[] signs = root.GetComponentsInChildren<SignBacks>(true);
			if (signs.Length == 0) return;
			Physics.SyncTransforms();
			int made = 0;
			foreach (SignBacks s in signs)
			{
				if (!Against(s.transform) && Show(s.gameObject)) made++;
				Destroy(s);
			}
			Debug.Log("[CUSTOM ISLANDS] " + made + " of " + signs.Length + " signs written on both sides");
		}

		/// <summary>Something solid where the second face would be: a wall, a rock, the ground of a slope.</summary>
		static bool Against(Transform sign)
		{
			Vector3 s = sign.lossyScale;
			foreach (Collider c in Physics.OverlapBox(sign.TransformPoint(new Vector3(0f, 0.85f, 0.11f)), Vector3.Scale(new Vector3(0.34f, 0.17f, 0.06f), new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z))),
				sign.rotation, ~0, QueryTriggerInteraction.Ignore))
				if (!c.transform.IsChildOf(sign) && c.GetComponentInParent<Network_Player>() == null) return true;
			return false;
		}

		/// <summary>The second face made (again: the title may have changed). False when the sign shows nothing to copy.</summary>
		public static bool Show(GameObject sign)
		{
			Hide(sign);
			Transform t = sign.transform;
			List<MeshRenderer> all = sign.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToList();
			if (all.Count == 0) return false;
			// Turned round the post, which stands on the sign's pivot; a hair slimmer, so the two posts don't lie in one another's faces
			Transform back = new GameObject(BackName).transform;
			back.SetParent(t, false);
			back.localRotation = Quaternion.Euler(0f, 180f, 0f);
			back.localScale = new Vector3(0.97f, 0.995f, 0.97f);
			var copies = new Dictionary<Renderer, Renderer>();
			foreach (MeshRenderer r in all)
			{
				GameObject c;
				TextMesh text = r.GetComponent<TextMesh>();
				if (text != null) c = Instantiate(r.gameObject);
				else
				{
					MeshFilter mf = r.GetComponent<MeshFilter>();
					if (mf == null || mf.sharedMesh == null) continue;
					c = new GameObject(r.name);
					c.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
					MeshRenderer cr = c.AddComponent<MeshRenderer>();
					cr.sharedMaterials = r.sharedMaterials;
					cr.shadowCastingMode = r.shadowCastingMode;
					cr.receiveShadows = r.receiveShadows;
					var block = new MaterialPropertyBlock();
					r.GetPropertyBlock(block); // (a tinted sign)
					if (!block.isEmpty) cr.SetPropertyBlock(block);
				}
				c.layer = r.gameObject.layer;
				c.transform.SetParent(back, false);
				c.transform.localPosition = t.InverseTransformPoint(r.transform.position);
				c.transform.localRotation = Quaternion.Inverse(t.rotation) * r.transform.rotation;
				Vector3 a = r.transform.lossyScale, b = t.lossyScale;
				c.transform.localScale = new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
				copies[r] = c.GetComponent<Renderer>();
			}
			// (each copy drawn at the distances its own original is)
			LODGroup g = sign.GetComponentInChildren<LODGroup>(true);
			if (g != null)
			{
				LOD[] lods = g.GetLODs();
				for (int i = 0; i < lods.Length; i++)
					lods[i].renderers = lods[i].renderers.Where(r => r != null).Concat(lods[i].renderers.Where(r => r != null && copies.ContainsKey(r)).Select(r => copies[r])).ToArray();
				g.SetLODs(lods);
			}
			return copies.Count > 0;
		}

		public static void Hide(GameObject sign)
		{
			foreach (Transform old in sign.transform.Cast<Transform>().Where(c => c.name == BackName).ToList()) { old.SetParent(null, false); Destroy(old.gameObject); } // (off the sign first: its faces are counted right after)
		}
	}
}
