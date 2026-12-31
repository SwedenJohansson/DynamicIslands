using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands
{
	/// <summary>What the mod hangs on things in the hand and on the player, seen by his own eyes and from outside (ViewLayer).</summary>
	public static partial class DevTests
	{
		[ConsoleCommand(name: "CIHandLayers", docs: "Dev, world 'CI ...' (host, on the raft): one thing of every family in the hand and on the body, the view changed to outside and back (every second one taken in the other view): each part is drawn by the camera of the view, nothing worn hangs before the eyes. [all] every one, [parts of names], [pics] shot_hands_*.png and play_hands_*.jpg; 'other': two players, what the other one holds and wears now is seen here. Ends with [hands] DONE")]
		public static void HandLayersCommand(string[] args) { args = args ?? new string[0]; StartTest(ThrowSafely(args.Contains("other") ? HandsOther() : HandsRoutine(args), string.Join(" ", args), "hands")); }

		static bool HandsDrawn(Renderer r)
		{
			if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) return false; SkinnedMeshRenderer s = r as SkinnedMeshRenderer; MeshFilter f = r.GetComponent<MeshFilter>(); return s != null ? s.sharedMesh != null : f != null && f.sharedMesh != null;
		}
		static bool HandsOurs(Renderer r) { return r.GetComponentInParent<ViewLayer>() != null || UpgradeParts.IsPart(r) || UpgradeSculpts.Shows(r); }
		static List<Renderer> HandsSeen(GameObject o) { return o.GetComponentsInChildren<Renderer>().Where(r => HandsDrawn(r) && HandsOurs(r)).ToList(); }
		static string HandsLayers(IEnumerable<Renderer> l) { string s = string.Join(", ", l.Select(r => r.name + " (" + LayerMask.LayerToName(r.gameObject.layer) + ")").Distinct().Take(6).ToArray()); return s.Length == 0 ? "nothing" : s; }
		static GameObject HandsHeld(Network_Player p, string item)
		{
			UseItemController c = p.PlayerItemManager != null ? p.PlayerItemManager.useItemController : null; var d = c != null ? Traverse.Create(c).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>() : null; ItemConnection k; return d != null && d.TryGetValue(item, out k) && k != null ? k.obj : null;
		}
		static string HandsFamily(Upgrade u, GameObject o)
		{
			ThrowHand t = o.GetComponent<ThrowHand>(); if (t != null) return t.IsPie ? "pie" : "balloon"; if (o.GetComponent<OreHand>() != null) return "ore tool"; if (o.GetComponentInChildren<FishPart>(true) != null) return FishDishes.Items.Contains(u) ? "dish" : "fish";
			if (UpgradeSculpts.Has(u)) return "sculpt " + u.BaseName; if (u.Gear) return u.Model != null ? "meat" : "blade"; return "parts " + u.BaseName;
		}
		static string HandsWornFamily(Upgrade u) { string m = MonsterGearParts.MountsOf(u.Name); return UpgradeSculpts.Has(u) ? "sculpt " + u.BaseName : u.Gear && !string.IsNullOrEmpty(m) ? m.Split(' ')[0] + (u.HideBase ? " whole" : "") + (m.Contains("forearm") ? " arms" : "") + (u.BaseName == "HeadLight" ? " lamp" : "") : "parts " + u.BaseName; }

		static IEnumerator HandsView(ThirdPerson third, bool outside) { third.SetThirdPersonModel(outside, true); yield return new WaitForSeconds(0.35f); }

		static IEnumerator HandsRoutine(string[] args)
		{
			Network_Player me = RAPI.GetLocalPlayer(); if (!CvInTestWorld("hands") || !Raft_Network.IsHost || me == null) { ThrowCheck(false, "host, in a test world"); yield break; } yield return EnsureAlive(); bool pics = args.Contains("pics"), all = args.Contains("all"); string[] names = args.Where(a => a != "pics" && a != "all").ToArray();
			ThirdPerson third = ThrowThird(me); Camera cam = Camera.main, hand = Camera.allCameras.FirstOrDefault(c => c != null && c != cam && c.name == "HandCamera"); ThrowCheck(third != null && cam != null, "Raft's view from outside is there"); if (third == null || cam == null) yield break; Log("       the hands' camera: " + (hand != null ? "draws layer " + ViewLayer.Hands + ": " + ((hand.cullingMask & 1 << ViewLayer.Hands) != 0) + ", the world's camera: " + ((cam.cullingMask & 1 << ViewLayer.Hands) != 0) : "none"));
			yield return ThrowStage(me); yield return ThrowStand(me, "hands"); if (!throwStands) yield break; AzureSkyHour(12f); ThrowHand.Button = false;
			// (what a deck under water looks like, with nothing of ours in the picture: Raft's sea over it whitens what stands in it; and the same as it should be)
			float wet = -9f; if (pics)
			{
				yield return HandsView(third, true); float floats = HeadStart.Floats;
				foreach (bool sunk in new[] { true, false }) { HeadStart.FloatAs(floats - (sunk ? 0.9f : 0f)); yield return new WaitForSeconds(0.6f); float over = ThrowWater(3.5f, 3.5f); Vector3 m = me.FeetPosition + Vector3.up * 1.15f; int ours = HandsSeen(me.gameObject).Count; yield return CameraShot(m + me.transform.forward * 1.5f + me.transform.right * 1.1f + Vector3.up * 0.25f, m, sunk ? "hands_proof_sunk" : "hands_proof_dry"); ThrowCheck(sunk ? over > 0.3f : over < 0.12f, (sunk ? "the deck lowered by hand: " : "and put back: ") + (over * 100f).ToString("F0") + " cm of sea over it, " + ours + " things of ours in the picture"); }
				yield return ThrowStand(me, "hands"); if (!throwStands) yield break;
			}
			List<Upgrade> made = ((IEnumerable<Upgrade>)AccessTools.Property(typeof(ExtraUpgrades), "Made").GetValue(null, null)).ToList(); Func<Upgrade, bool> asked = u => names.Length == 0 || names.Any(n => u.Name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0); var bad = new HashSet<string>(); int n1 = 0, n2 = 0;

			// in the hand
			var held = made.Where(u => u.Held != null && asked(u)).Select(u => new { U = u, O = HandsHeld(me, u.Name) }).Where(x => x.O != null && (x.U.Gear || UpgradeSculpts.Has(x.U) || UpgradeParts.SpecOf(x.U, x.O) != null)).Select(x => new { x.U, x.O, Family = HandsFamily(x.U, x.O) }).ToList(); if (!all && names.Length == 0) held = held.GroupBy(x => x.Family).Select(g => g.First()).ToList();
			foreach (var x in held)
			{
				bool from = n1++ % 2 == 1; yield return HandsView(third, from); KeepAlive(me); if (!GrHold(me, x.U.Name)) { ThrowCheck(false, x.U.Name + ": not in the hand"); continue; } for (float t = 0f; t < 25f && HandsSeen(x.O).Count == 0; t += Time.unscaledDeltaTime) yield return null; yield return new WaitForSeconds(0.3f);
				string wrong = "";
				foreach (bool outside in new[] { from, !from, from })
				{
					yield return HandsView(third, outside); List<Renderer> seen = HandsSeen(x.O); bool own = !outside && x.O.GetComponentsInChildren<Transform>(true).Any(t => t.gameObject.layer == ViewLayer.Hands); List<Renderer> off = seen.Where(r => outside ? (cam.cullingMask & 1 << r.gameObject.layer) == 0 || r.gameObject.layer == ViewLayer.Hands : own && r.gameObject.layer != ViewLayer.Hands).ToList();
					if (seen.Count == 0 || off.Count > 0) wrong += (outside ? "from outside " : "own eyes ") + HandsLayers(seen.Count == 0 ? seen : off) + "; ";
					if (pics && outside) { Vector3 m = me.FeetPosition + Vector3.up * 1.15f; yield return CameraShot(m + me.transform.forward * 1.5f + me.transform.right * 1.1f + Vector3.up * 0.25f, m, "hands_" + x.U.Name); wet = Mathf.Max(wet, ThrowWater(3.5f, 3.5f)); }
				}
				ThrowCheck(wrong.Length == 0, "held, " + x.Family + ": " + x.U.Name + (from ? " (taken outside)" : "") + (wrong.Length > 0 ? " - " + wrong : "")); if (wrong.Length > 0) bad.Add("held " + x.Family); me.Inventory.RemoveItem(x.U.Name, me.Inventory.GetItemCount(x.U.Name)); yield return null;
			}

			// worn
			// (not those that are Raft's own model in another colour)
			var worn = made.Where(u => u.Worn != null && asked(u) && (UpgradeSculpts.Has(u) || (u.Gear ? !string.IsNullOrEmpty(MonsterGearParts.MountsOf(u.Name)) : HandsWornParts(me, u)))).Select(u => new { U = u, Family = HandsWornFamily(u) }).ToList(); foreach (var x in worn) GrWear(me, x.U.Name, false); if (!all && names.Length == 0) worn = worn.GroupBy(x => x.Family).Select(g => g.First()).ToList();
			var inHand = new HashSet<Transform>(me.PlayerItemManager.useItemController.allConnections.Where(k => k != null && k.obj != null).Select(k => k.obj.transform)); Func<Renderer, bool> onBody = r => { for (Transform t = r.transform; t != null; t = t.parent) if (inHand.Contains(t)) return false; return true; };
			foreach (var x in worn)
			{
				bool from = n2++ % 2 == 1; yield return HandsView(third, from); KeepAlive(me); if (!GrWear(me, x.U.Name, true)) { ThrowCheck(false, x.U.Name + ": not put on"); continue; } yield return HandsView(third, true); for (float t = 0f; t < 25f && !HandsSeen(me.gameObject).Any(onBody); t += Time.unscaledDeltaTime) yield return null; for (float t = 0f; t < 25f && GearOnBody(me).Any(p => !p.Shown); t += Time.unscaledDeltaTime) yield return null;
				string wrong = "", eyes = ""; Equipment e = UsEquipment(me, x.U.Item); Transform local = e != null ? Traverse.Create(e).Field("localModel").GetValue<Transform>() : null;
				foreach (bool outside in new[] { from, !from, from })
				{
					yield return HandsView(third, outside); List<Renderer> seen = HandsSeen(me.gameObject).Where(onBody).ToList(); List<Renderer> off = seen.Where(r => outside ? (cam.cullingMask & 1 << r.gameObject.layer) == 0 || r.gameObject.layer == ViewLayer.Hands : r.gameObject.layer != ViewLayer.Hands || !HandsOnArm(r, local)).ToList();
					if ((outside && seen.Count == 0) || off.Count > 0) wrong += (outside ? "from outside " : "before the eyes ") + HandsLayers(off) + "; "; if (!outside) eyes = HandsLayers(seen); bool forearm = (MonsterGearParts.MountsOf(x.U.Name) ?? "").Contains("forearm"); if (!outside && x.U.Gear && forearm && !UpgradeSculpts.Has(x.U) && seen.Count == 0) wrong += "nothing on one's own arm; ";
					if (pics && outside) { Vector3 m = me.FeetPosition + Vector3.up * 1.2f; yield return CameraShot(m + me.transform.forward * 1.9f + me.transform.right * 0.8f + Vector3.up * 0.2f, m, "hands_" + x.U.Name); wet = Mathf.Max(wet, ThrowWater(3.5f, 3.5f)); } else if (pics) { yield return new WaitForEndOfFrame(); GearEyes("hands_" + x.U.Name + "_eyes"); }
				}
				ThrowCheck(wrong.Length == 0, "worn, " + x.Family + ": " + x.U.Name + (from ? " (put on outside)" : "") + (wrong.Length > 0 ? " - " + wrong : ", own eyes see " + eyes)); if (wrong.Length > 0) bad.Add("worn " + x.Family); GrWear(me, x.U.Name, false); yield return null;
			}

			// cream on the face: from outside only, however the view was when it came
			if (names.Length == 0) foreach (bool from in new[] { false, true })
			{
				Throwing.Reset(); yield return HandsView(third, from); ThrowBurst(me, true, me.steamID.Id.ToString()); string now = ""; float late = 0f; while (late < 10f && ThrowingFx.FaceHidden(me, cam) == "no model") { late += Time.unscaledDeltaTime; yield return null; } if (late > 1f) now = "its model came " + late.ToString("F1") + " s late; ";
				foreach (bool outside in new[] { from, !from, from }) { yield return HandsView(third, outside); string hidden = ThrowingFx.FaceHidden(me, cam); if (outside != (hidden == null)) now += (outside ? "from outside " : "own eyes ") + (hidden ?? "seen") + "; "; } ThrowCheck(now.Length == 0, "cream on the face" + (from ? " (come outside)" : "") + (now.Length > 0 ? " - " + now : "")); if (now.Length > 0) bad.Add("cream");
			}
			if (pics) ThrowCheck(wet < 0.12f, "no water over the deck in any picture (at most " + (wet * 100f).ToString("F0") + " cm)");
			yield return HandsView(third, false); Throwing.Reset(); ThrowCheck(n1 + n2 > 0, n1 + " held and " + n2 + " worn looked at"); Log("       families wrong: " + (bad.Count == 0 ? "none" : string.Join(", ", bad.ToArray())));
		}
		static bool HandsWornParts(Network_Player me, Upgrade u) { Equipment e = UsEquipment(me, u.Item); return e != null && new[] { "localModel", "remoteModel" }.Select(f => Traverse.Create(e).Field(f).GetValue<Transform>()).Any(t => t != null && UpgradeParts.SpecOf(u, t.gameObject) != null); }
		static bool HandsOnArm(Renderer r, Transform local) { if (local != null && r.transform.IsChildOf(local)) return true; for (Transform t = r.transform; t != null; t = t.parent) if (t.name.IndexOf("forearm", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("DEF-hand", StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }

		/// <summary>What the other player holds and wears now, on this machine.</summary>
		static IEnumerator HandsOther()
		{
			Network_Player other = Players.All.FirstOrDefault(p => p != null && !p.IsLocalPlayer); Camera cam = Camera.main; ThrowCheck(other != null && cam != null, "another player is here"); if (other == null || cam == null) yield break; List<Renderer> seen = new List<Renderer>(); for (float t = 0f; t < 25f && seen.Count == 0; t += Time.unscaledDeltaTime) { seen = HandsSeen(other.gameObject); yield return null; } yield return new WaitForSeconds(1f); seen = HandsSeen(other.gameObject);
			ThrowCheck(seen.Count > 0, "on him: " + HandsLayers(seen)); List<Renderer> off = seen.Where(r => (cam.cullingMask & 1 << r.gameObject.layer) == 0 || r.gameObject.layer == ViewLayer.Hands).ToList(); ThrowCheck(off.Count == 0, "all of it seen here" + (off.Count > 0 ? ", not " + HandsLayers(off) : ""));
		}
	}
}
