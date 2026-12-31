using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;
using DynamicIslands.Editor;
using Debug = UnityEngine.Debug;

namespace DynamicIslands
{
	/// <summary>Water balloons and cream pies (Throwing).</summary>
	public static partial class DevTests
	{
		static readonly List<string> throwWrong = new List<string>();
		static void ThrowCheck(bool ok, string what) { Log("  " + (ok ? "ok   " : "WRONG ") + what); if (!ok) throwWrong.Add(what); }
		static void ThrowDone(string what) { if (throwWrong.Count == 0) Log("PASS: " + throwTag + " " + what); else Fail(throwTag + " " + what + ": " + string.Join("; ", throwWrong.ToArray())); Debug.Log("[" + throwTag + "] DONE"); }
		static string throwTag = "throw";

		[ConsoleCommand(name: "CIThrow", docs: "Dev, world 'CI ...' (host, on the raft): water balloons and cream pies - [items craft fly hit push world keep] [nopics]; pictures shot_throw_*.png; ends with [throw] DONE")]
		public static void ThrowCommand(string[] args) { StartTest(ThrowSafely(ThrowRoutine(args ?? new string[0]), args == null || args.Length == 0 ? "all" : string.Join(" ", args))); }

		/// <summary>Runs it to its end; whatever goes wrong, the last line comes.</summary>
		static IEnumerator ThrowSafely(IEnumerator run, string what, string tag = "throw")
		{
			throwTag = tag; throwWrong.Clear(); var stack = new Stack<IEnumerator>(); stack.Push(run);
			while (stack.Count > 0)
			{
				object next = null; bool more = false;
				try { more = stack.Peek().MoveNext(); if (more) next = stack.Peek().Current; } catch (Exception e) { throwWrong.Add(e.GetType().Name + ": " + e.Message); Debug.LogException(e); break; }
				if (!more) { stack.Pop(); continue; } var inner = next as IEnumerator; if (inner != null) stack.Push(inner); else yield return next;
			}
			ThrowHand.Button = null; IslandNetwork.Loopback = null; if (throwHeld != null && throwHeld.AnchorCount > 0) throwHeld.RemoveAnchor(1); throwHeld = null; ThrowDone(what);
		}

		static Raft throwHeld; static Vector3 throwDeck; static Transform throwFloor;
		/// <summary>Holds the raft where it is, until the test ends.</summary>
		static void ThrowAnchor() { if (throwHeld != null || !Raft_Network.IsHost) return; Raft r = ComponentManager<Raft>.Value ?? UnityEngine.Object.FindObjectOfType<Raft>(); if (r == null) return; r.AddAnchor(false, null); throwHeld = r; }
		/// <summary>The raft held, and beside it the trophies' deck of 8 by 9 foundations: room to throw, to be pushed about and to fall on.</summary>
		static IEnumerator ThrowStage(Network_Player me)
		{
			ThrowAnchor(); throwFloor = null; yield return AquaDeck(me, v => { throwDeck = v; throwFloor = StormSeas.Foundations()[0].transform.parent; }); ThrowCheck(throwHeld != null && throwFloor != null, "the raft is held and has a deck");
			// (Raft lets a held raft go up and down with the sea like any other; but no water may lie on it: that looks like white, burnt out legs in the pictures)
			if (throwFloor == null) yield break; float most = -9f; for (float t = 0f; t < 3f; t += Time.deltaTime) { most = Mathf.Max(most, ThrowWater(3.5f, 3.5f)); yield return null; } ThrowCheck(most < 0.12f, "no water over the deck (its top comes to " + (most * 100f).ToString("F0") + " cm of it)");
		}
		/// <summary>How far the sea stands over the deck here (m; below it: less than 0).</summary>
		static float ThrowWater(float x, float z) { float most = -9f; for (int i = 0; i < 9; i++) { Vector3 p = ThrowSpot(x + i % 3 - 1, z + i / 3 - 1); most = Mathf.Max(most, OreHand.SeaAt(p) - p.y); } return most; }
		static Vector3 ThrowSpot(float x, float z) { return throwFloor.TransformPoint(throwDeck + new Vector3(x, 0f, z) * HeadStart.Cell); }
		/// <summary>The player on the middle of the deck, whole, looking along it; every part begins so.</summary>
		static bool throwStands;
		static IEnumerator ThrowStand(Network_Player me, string part)
		{
			throwStands = false; if (throwFloor == null) yield break; Vector3 at = ThrowSpot(3.5f, 3.5f); HauntStand(me, at, at + throwFloor.forward * 6f + Vector3.up * 1.5f); yield return new WaitForSeconds(0.8f); KeepAlive(me); at = ThrowSpot(3.5f, 3.5f); float off = Vector3.Distance(me.FeetPosition, at);
			throwStands = off < 0.6f && me.PersonController.HasRaftAsParent; if (!throwStands) ThrowCheck(false, part + " not tried: the player isn't on the deck (" + off.ToString("F1") + " m from its middle)");
		}
		static Vector3 ThrowAboard(Network_Player me) { return throwFloor.InverseTransformPoint(me.transform.position); }

		static IEnumerator ThrowRoutine(string[] args)
		{
			var parts = args.Where(a => a != "nopics").ToList(); bool pics = !args.Contains("nopics"); Func<string, bool> want = p => parts.Count == 0 || parts.Contains(p); Network_Player me = RAPI.GetLocalPlayer();
			if (!CvInTestWorld("throw") || !Raft_Network.IsHost) { ThrowCheck(false, "host, in a test world"); yield break; } yield return EnsureAlive(); Item_Base[] made = Throwing.Items.Select(u => u.Item).ToArray();
			ThrowCheck(made.Length == 2 && made.All(i => i != null), "both are there"); if (made.Any(i => i == null)) yield break;

			if (want("items"))
			{
				ThrowCheck(made[0].UniqueIndex == 29408 && made[1].UniqueIndex == 29409, "their numbers: " + made[0].UniqueIndex + ", " + made[1].UniqueIndex); foreach (Item_Base i in made) { ThrowCheck(ItemManager.GetItemByName(i.UniqueName) == i && ItemManager.GetItemByIndex(i.UniqueIndex) == i, i.UniqueName + ": Raft finds it"); ThrowCheck(i.settings_Inventory.Sprite != null && i.settings_Inventory.StackSize == 20, i.UniqueName + ": picture, 20 to a stack (" + i.settings_Inventory.StackSize + ")"); }
				ThrowCheck(made[0].settings_Inventory.Sprite != made[1].settings_Inventory.Sprite, "each its own picture"); foreach (string m in new[] { Throwing.BalloonModel, Throwing.PieModel, "ThrowSplat", "ThrowFace" }) { MonsterLooks.Look l = MonsterLooks.Want(m, true); for (float t = 0f; !l.Ready && !l.Failed && t < 20f; t += Time.unscaledDeltaTime) yield return null; ThrowCheck(l.Ready && l.Mesh != null, "model " + m); }
			}
			if (want("craft"))
			{
				foreach (Item_Base i in made) { Traverse r = Traverse.Create(i.settings_recipe); CostMultiple[] cost = i.settings_recipe.NewCost; ThrowCheck(i.settings_recipe.CanCraft && i.settings_recipe.LearnedFromBeginning, i.UniqueName + ": can be crafted from the start (can: " + i.settings_recipe.CanCraft + ", from the beginning: " + i.settings_recipe.LearnedFromBeginning + ")"); ThrowCheck(cost != null && cost.Length >= 2 && cost.All(c => c.amount > 0 && c.items.Length > 0 && c.items.All(x => x != null)), i.UniqueName + ": costs " + (cost == null ? "nothing" : string.Join(", ", cost.Select(c => c.amount + " " + (c.items.Length > 0 && c.items[0] != null ? c.items[0].UniqueName : "?")).ToArray())) + ", makes " + r.Field("amountToCraft").GetValue<int>()); }
				CraftingMenu menu = ComponentManager<CraftingMenu>.Value; var all = menu != null ? Traverse.Create(menu).Field("allRecipes").GetValue<Dictionary<CraftingCategory, List<RecipeItem>>>() : null; ThrowCheck(all != null, "the crafting menu"); if (all != null) { var rows = all.SelectMany(k => k.Value).Where(r => r.recipes.Any(made.Contains)).ToList(); ThrowCheck(rows.Count == 1 && rows[0].recipes.Count == 2, "one row with both (" + string.Join(" / ", rows.Select(r => r.subCategory + ":" + r.recipes.Count).ToArray()) + ")"); ThrowCheck(all.Values.All(l => l.All(r => r.recipes.Count <= CraftRowsMost)), "no row is longer than " + CraftRowsMost); }
			}
			if (new[] { "fly", "hit", "push", "world" }.Any(want))
			{
				yield return ThrowStage(me);
				if (want("fly")) { yield return ThrowStand(me, "fly"); if (throwStands) yield return ThrowFly(me, pics); } if (want("hit")) { yield return ThrowStand(me, "hit"); if (throwStands) yield return ThrowHits(me, pics); }
				if (want("push")) { yield return ThrowStand(me, "push"); if (throwStands) yield return ThrowPush(me); } if (want("world")) { yield return ThrowStand(me, "world"); if (throwStands) yield return ThrowWorld(me, pics); }
			}
			if (want("keep"))
			{
				foreach (Item_Base i in made) { int before = me.Inventory.GetItemCount(i.UniqueName); me.Inventory.AddItem(i.UniqueName, 25); int now = me.Inventory.GetItemCount(i.UniqueName); ThrowCheck(now == before + 25, i.UniqueName + ": 25 more in the bag (" + before + " -> " + now + ")"); me.Inventory.RemoveItem(i.UniqueName, 25); }
				ThrowCheck(made.All(i => ContentCatalog.ItemExists(i.UniqueName)), "the island editor's chests know both"); ThrowAtNothing(me, 6); yield return null; Throwing.Reset(); yield return null; yield return null; ThrowCheck(Throwing.Flying.Count == 0 && ThrowingFx.Splats == 0 && ThrowThings() == 0, "a new world begins without any of it (" + ThrowThings() + " left)");
			}
		}
		const int CraftRowsMost = 7;
		static int ThrowThings() { return UnityEngine.Object.FindObjectsOfType<Transform>().Count(t => t.name == "CI_Thrown" || t.name == "CI_CreamSplat" || t.name == "CI_WetSplat" || t.name == "ThrowFace"); }
		static void ThrowAtNothing(Network_Player me, int n) { for (int i = 0; i < n; i++) Throwing.Launch(me, i % 2 == 1, me.FeetPosition + Vector3.up * 1.7f, Quaternion.Euler(0f, i * 360f / n, 0f) * Vector3.forward * 7f + Vector3.up * 3f); }
		static ThirdPerson ThrowThird(Network_Player me) { return me.GetComponentInChildren<ThirdPerson>(true) ?? UnityEngine.Object.FindObjectOfType<ThirdPerson>(); }

		/// <summary>In the hand (both views) and thrown with the button.</summary>
		static IEnumerator ThrowFly(Network_Player me, bool pics)
		{
			AzureSkyHour(12f); ThirdPerson third = ThrowThird(me); Transform cam = Camera.main.transform;
			foreach (string item in new[] { Throwing.Balloon, Throwing.Pie })
			{
				string label = item == Throwing.Pie ? "pie" : "balloon"; me.Inventory.AddItem(item, 5); ThrowHand.Button = false; ThrowCheck(GrHold(me, item), label + " in the hand"); ThrowHand h = null; for (float t = 0f; t < 6f && (h == null || !h.Shown); t += Time.unscaledDeltaTime) { h = me.GetComponentsInChildren<ThrowHand>().FirstOrDefault(x => x.IsPie == (item == Throwing.Pie)); yield return null; }
				ThrowCheck(h != null && h.Shown, label + ": its model is in the hand"); if (h == null) continue; yield return new WaitForSeconds(0.8f);
				if (pics) { Screenshot(new[] { "throw_hand_" + label }); yield return new WaitForSeconds(0.6f); if (third != null) { third.SetThirdPersonModel(true, true); yield return new WaitForSeconds(0.4f); ThrowCheck(h.SeenBy(Camera.main), label + ": seen in the hand from outside"); Vector3 f = me.transform.forward, m = me.FeetPosition + Vector3.up * 1.15f; yield return CameraShot(m + f * 1.5f + me.transform.right * 1.1f + Vector3.up * 0.25f, m, "throw_side_" + label); third.SetThirdPersonModel(false, true); yield return new WaitForSeconds(0.4f); } }
				float reach = 0f, near = 0f;
				foreach (float hold in new[] { 0.05f, 1f })
				{
					int had = me.Inventory.GetItemCount(item), bursts = Throwing.Bursts; ThrowHand.Button = true; yield return new WaitForSeconds(hold); ThrowHand.Button = false; yield return null; yield return null; ThrowCheck(me.Inventory.GetItemCount(item) == had - 1, label + ": one used (" + had + " -> " + me.Inventory.GetItemCount(item) + ")"); Throwing.Fly f = Throwing.Flying.LastOrDefault(); ThrowCheck(f != null || Throwing.Bursts > bursts, label + ": it flies"); if (f != null) { if (hold > 0.5f) reach = f.V0.magnitude; else near = f.V0.magnitude; }
					if (pics && hold > 0.5f && f != null) { yield return new WaitForSeconds(0.12f); if (f.Body != null) { Vector3 at = f.Body.transform.position; yield return CameraShot(at + cam.right * 1.1f + Vector3.up * 0.2f, at, "throw_air_" + label); } } yield return new WaitForSeconds(0.7f);
				}
				ThrowCheck(near > 0f && reach > near * 1.5f, label + ": held longer = faster (" + near.ToString("F1") + " / " + reach.ToString("F1") + " m/s)"); int left = me.Inventory.GetItemCount(item); if (left > 0) me.Inventory.RemoveItem(item, left);
			}
			for (float t = 0f; t < 9f && Throwing.Flying.Count > 0; t += Time.deltaTime) yield return null; ThrowCheck(Throwing.Flying.Count == 0, "all came down");
		}

		static Throwing.Fly ThrowFake(Vector3 from, Vector3 v, bool pie) { return new Throwing.Fly { By = 5UL, Id = 1, IsPie = pie, P0 = from, V0 = v }; }

		/// <summary>What a hit does to this machine's player, as if somebody else had thrown it.</summary>
		static IEnumerator ThrowHits(Network_Player me, bool pics)
		{
			Vector3 feet = me.FeetPosition, chest = feet + Vector3.up * 1.1f, side = me.transform.right; Throwing.Contact c; Throwing.Fly f = ThrowFake(chest + side * 1.2f, -side * 10f, false); ThrowCheck(Throwing.Meets(f, chest + side * 0.9f, chest - side * 0.9f, out c) && c.Of == Throwing.What.Player && c.Who == me, "one that flies through a player hits him (" + c.Of + ")"); ThrowCheck(!Throwing.Meets(f, chest + side * 0.9f + Vector3.up * 1.3f, chest - side * 0.9f + Vector3.up * 1.3f, out c) || c.Of != Throwing.What.Player, "one over his head doesn't");
			f = ThrowFake(chest, side, false); f.By = me.steamID.Id; ThrowCheck(!Throwing.Meets(f, chest + side * 0.9f, chest - side * 0.9f, out c) || c.Of != Throwing.What.Player, "nobody hits himself"); ThirdPerson third = ThrowThird(me); string mine = me.steamID.Id.ToString();
			foreach (bool pie in new[] { false, true })
			{
				string label = pie ? "pie" : "balloon"; yield return new WaitForSeconds(1.5f); float health = me.Stats.stat_health.Value; int hits = Throwing.Hits, pushes = Throwing.Pushes; Vector3 stood = ThrowAboard(me); ThrowBurst(me, pie, mine); yield return null; ThrowCheck(Throwing.Hits == hits + 1, label + ": the hit is felt"); ThrowCheck(Throwing.Pushes == pushes + 1, label + ": a push of " + Throwing.LastPush.magnitude.ToString("F1") + " m/s" + (Throwing.LastStay != null ? " (none: " + Throwing.LastStay + ")" : ""));
				ThrowCheck(Throwing.LastPush.magnitude <= Throwing.MostPush + Throwing.Lift, label + ": the push is small"); ThrowCheck(ThrowingFx.OnScreenNow > 0, label + ": " + ThrowingFx.OnScreenNow + " things on the screen" + (pie ? "" : ", Raft's own drops " + (ThrowingFx.RainOn ? "too" : "not"))); bool middle = false; if (pics) { yield return new WaitForSeconds(0.35f); Screenshot(new[] { "throw_screen_" + label }); }
				for (float t = 0f; t < 5.2f; t += Time.deltaTime) { middle |= ThrowingFx.CoversMiddle(); yield return null; } { Vector3 went = ThrowAboard(me) - stood; float way = new Vector2(went.x, went.z).magnitude; ThrowCheck(way > 0.15f && way < 2f, label + ": one hit moves him " + way.ToString("F2") + " m"); } ThrowCheck(!middle, label + ": the middle of the screen stays free"); ThrowCheck(ThrowingFx.OnScreenNow == 0, label + ": the screen is clean after 5 s"); ThrowCheck(me.Stats.stat_health.Value >= health - 0.05f, label + ": health " + health.ToString("F2") + " -> " + me.Stats.stat_health.Value.ToString("F2"));
			}
			ThrowCheck(ThrowingFx.Faces == 1, "cream on the face"); if (pics && third != null) { ThrowBurst(me, true, mine); third.SetThirdPersonModel(true, true); yield return new WaitForSeconds(1.2f); string hidden = ThrowingFx.FaceHidden(me, Camera.main); ThrowCheck(hidden == null, "the cream is seen from outside (" + (hidden ?? "on the nose") + ")"); Vector3 nose, fw;
				if (ThrowingFx.Nose(me, out nose, out fw)) yield return CameraShot(nose + fw * 0.8f + Vector3.Cross(Vector3.up, fw) * 0.3f, nose, "throw_face"); if (ThrowingFx.Nose(me, out nose, out fw)) yield return CameraShot(nose + fw * 0.3f + Vector3.Cross(Vector3.up, fw) * 0.8f, nose, "throw_face_side"); third.SetThirdPersonModel(false, true); }
			yield return new WaitForSeconds(ThrowingFx.FaceStays + 0.5f); ThrowCheck(ThrowingFx.Faces == 0, "and gone after " + ThrowingFx.FaceStays + " s");
			// (the host's checks: what a player may not do)
			int no = Throwing.Refused; var who = new Network_UserId(987654321UL); Throwing.OnMessage(ThrowFlyMessage(me, 1, 8f), who); ThrowCheck(Throwing.Refused == no + 1, "somebody who isn't here can't throw (" + Throwing.LastRefused + ")"); var self = new Network_UserId(me.steamID.Id); no = Throwing.Refused; Throwing.OnMessage(ThrowFlyMessage(me, 900001, 60f), self); ThrowCheck(Throwing.Refused == no + 1, "not faster than an arm (" + Throwing.LastRefused + ")");
			no = Throwing.Refused; for (int i = 0; i < 20; i++) Throwing.OnMessage(ThrowFlyMessage(me, 900010 + i, 8f), self); ThrowCheck(Throwing.Refused - no >= 11, "of 20 at once the host takes " + (20 - (Throwing.Refused - no))); no = Throwing.Refused; IslandNetMessage b = ThrowBurstMessage(me, false, mine); b.Index = 555; Throwing.OnMessage(b, self); ThrowCheck(Throwing.Refused == no + 1, "one that was never thrown can't burst (" + Throwing.LastRefused + ")"); Throwing.Reset();
		}
		static IslandNetMessage ThrowFlyMessage(Network_Player me, int id, float speed) { Vector3 p = me.FeetPosition + Vector3.up * 1.6f, v = me.transform.forward * speed; return new IslandNetMessage { Name = "fly", Index = id, Count = 0, Data = "5", Offsets = new[] { p.x, p.y, p.z, v.x, v.y, v.z } }; }
		static IslandNetMessage ThrowBurstMessage(Network_Player me, bool pie, string hit) { Vector3 w = me.transform.right, p = me.FeetPosition + Vector3.up * 1.4f - w * 0.3f; return new IslandNetMessage { Name = "burst", Index = 1, Count = (pie ? 1 : 2) | (int)Throwing.What.Player << 5, Data = "5|" + hit, Offsets = new[] { p.x, p.y, p.z, -w.x, -w.y, -w.z, w.x, w.y, w.z } }; }
		/// <summary>One of somebody else's bursts on this player: what every machine does when the host says so.</summary>
		static void ThrowBurst(Network_Player me, bool pie, string hit) { AccessTools.Method(typeof(Throwing), "Show").Invoke(null, new object[] { ThrowBurstMessage(me, pie, hit), 5UL }); }

		/// <summary>Twenty hits a second for three seconds: a shove, not a launch; and no harm.</summary>
		static IEnumerator ThrowPush(Network_Player me)
		{
			PersonController pc = me.PersonController; yield return new WaitForSeconds(2f); Vector3 start = ThrowAboard(me), right = me.transform.right; int began = Throwing.Pushes; float health = me.Stats.stat_health.Value, fastest = 0f, high = 0f, far = 0f, next = 0f; int n = 0; string mine = me.steamID.Id.ToString();
			for (float t = 0f; t < 3f; t += Time.deltaTime) { while (next <= t) { next += 0.05f; Throwing.Struck(me, n++ % 2 == 1, (int)t % 2 == 0 ? right : -right); } // (to and fro: it stays on the deck)
				 Vector3 v = pc.externalVelocity; fastest = Mathf.Max(fastest, new Vector2(v.x, v.z).magnitude); Vector3 d = ThrowAboard(me) - start; high = Mathf.Max(high, d.y); far = Mathf.Max(far, new Vector2(d.x, d.z).magnitude); yield return null; }
			ThrowCheck(n >= 55 && Throwing.Pushes >= began + n, n + " hits in 3 s, " + (Throwing.Pushes - began) + " pushes" + (Throwing.LastStay != null ? " (" + Throwing.LastStay + ")" : "")); ThrowCheck(fastest > 0.5f && fastest <= Throwing.MostPush + 0.3f, "pushed, but never faster than " + fastest.ToString("F2") + " m/s"); ThrowCheck(high < 0.9f, "never higher than " + high.ToString("F2") + " m"); ThrowCheck(far > 0.3f && far < 5f, "but moved, " + far.ToString("F1") + " m"); yield return new WaitForSeconds(3f); ThrowCheck(me.Stats.stat_health.Value >= health - 0.1f, "health " + health.ToString("F2") + " -> " + me.Stats.stat_health.Value.ToString("F2"));
			pc.climbing = true; int pushes = Throwing.Pushes; Throwing.Struck(me, false, me.transform.right); pc.climbing = false; ThrowCheck(Throwing.Pushes == pushes && Throwing.LastStay == "climbing", "no push on a ladder (" + Throwing.LastStay + ")");
		}

		/// <summary>Floors, walls, the sea, crops; all gone after a while; what it costs.</summary>
		static IEnumerator ThrowWorld(Network_Player me, bool pics)
		{
			AzureSkyHour(12f); Throwing.Reset(); Vector3 eye = me.FeetPosition + Vector3.up * 1.6f, fw = me.transform.forward, right = me.transform.right; float hp = me.Stats.stat_health.Value;
			for (int k = 0; k < 2; k++) { int had = Throwing.Bursts; Throwing.Fly f = Throwing.Launch(me, k == 1, eye, fw * 1.2f + right * (k == 0 ? -0.8f : 0.8f)); for (float t = 0f; t < 3f && Throwing.Bursts == had; t += Time.deltaTime) yield return null; ThrowCheck(Throwing.Bursts == had + 1 && Throwing.LastWhat == Throwing.What.Ground, (k == 1 ? "pie" : "balloon") + " on the floor: " + (Throwing.Bursts == had ? "came down nowhere" : Throwing.LastWhat.ToString())); }
			ThrowCheck(ThrowingFx.Splats == 2, "two splats on the floor (" + ThrowingFx.Splats + ")"); if (pics) { yield return new WaitForSeconds(0.4f); yield return CameraShot(eye + fw * 0.1f + Vector3.up * 0.3f, me.FeetPosition + fw * 0.8f, "throw_floor"); }
			// (a wall of our own to hit)
			GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.name = "CI_ThrowWall"; wall.transform.position = eye + fw * 3f; wall.transform.rotation = Quaternion.LookRotation(fw); wall.transform.localScale = new Vector3(4f, 3f, 0.2f); wall.GetComponent<Renderer>().material.color = new Color(0.55f, 0.42f, 0.30f); if (PetBody.Pivot != null) wall.transform.SetParent(PetBody.Pivot, true); yield return new WaitForFixedUpdate(); int before = ThrowingFx.Splats;
			Throwing.Launch(me, false, eye - right * 0.7f, fw * 12f + Vector3.up); Throwing.Launch(me, true, eye + right * 0.7f, fw * 12f + Vector3.up); yield return new WaitForSeconds(0.8f); ThrowCheck(ThrowingFx.Splats == before + 2, "two on the wall (" + (ThrowingFx.Splats - before) + ")"); if (pics) yield return CameraShot(eye + fw * 1.1f, eye + fw * 3f, "throw_wall"); UnityEngine.Object.Destroy(wall); yield return new WaitForSeconds(0.2f); ThrowCheck(ThrowingFx.Splats <= before, "a wall that goes takes them along (" + ThrowingFx.Splats + ")");
			{ int had = Throwing.Bursts; Vector3 sea = eye + Vector3.up * 2f; Throwing.Launch(me, false, sea, (fw + right).normalized * 15f + Vector3.up * 6f); for (float t = 0f; t < Throwing.MaxLife && Throwing.Bursts == had; t += Time.deltaTime) yield return null; ThrowCheck(Throwing.Bursts > had && Throwing.LastWhat == Throwing.What.Sea, "far out it falls into the sea: " + Throwing.LastWhat + " at " + Throwing.LastAt.ToString("F1")); }
			// (a dry plant of our own on a corner of the deck)
			if (!UnityEngine.Object.FindObjectsOfType<Cropplot>().Any(p => p.SlotsNeedWater()))
				try { Block b = me.BlockCreator.CreateBlockCheat(ItemManager.GetItemByName("Placeable_Cropplot_Small"), throwDeck + new Vector3(1f, 0f, 1f) * HeadStart.Cell, Vector3.zero, DPS.Default, 0); Cropplot p = b != null ? b.GetComponentInChildren<Cropplot>() : null; Plant seed = p != null ? p.acceptableItemTypes.Where(i => i != null).Select(i => me.PlantManager.GetPlantByIndex(i.UniqueIndex)).FirstOrDefault(x => x != null) : null; if (seed != null) p.PlantSeed(seed, SaveAndLoad.GetUniqueObjectIndex(), false, -1); } catch (Exception e) { Log("       (a crop plot of our own: " + e.Message + ")"); }
			yield return new WaitForSeconds(0.5f);
			Cropplot plot = UnityEngine.Object.FindObjectsOfType<Cropplot>().FirstOrDefault(p => p.SlotsNeedWater()); if (plot == null) Log("       (no dry crop plot with a plant here: watering not tried)"); else { int had = Throwing.Watered; Vector3 over = plot.GetSlots()[0].transform.position + Vector3.up * 1.5f + throwFloor.right * 0.1f; Throwing.Launch(me, false, over, Vector3.down); yield return new WaitForSeconds(1f); ThrowCheck(Throwing.Watered == had + 1 && !plot.SlotsNeedWater(), "a balloon waters a crop plot"); }
			// (what it costs: many in the air and on the ground)
			var w = new Stopwatch(); w.Start(); for (int i = 0; i < 100; i++) Throwing.Tick(); double idle = w.Elapsed.TotalMilliseconds / 100; var pushedBefore = Throwing.Pushes; float worst = 0f, sum = 0f; int frames = 0; for (int i = 0; i < 40; i++) { ThrowAtNothing(me, 1); yield return null; } for (float t = 0f; t < 1.5f; t += Time.deltaTime) { w.Restart(); Throwing.Tick(); float ms = (float)w.Elapsed.TotalMilliseconds; worst = Mathf.Max(worst, ms); sum += ms; frames++; yield return null; }
			ThrowCheck(sum / Mathf.Max(1, frames) < 1.5f, "with 40 thrown a frame costs " + (sum / Mathf.Max(1, frames)).ToString("F2") + " ms (worst " + worst.ToString("F2") + ", before " + idle.ToString("F3") + ")"); yield return new WaitForSeconds(30f);
			ThrowCheck(Throwing.Flying.Count == 0 && ThrowingFx.Splats == 0 && ThrowThings() == 0, "after 30 s nothing of it is left (" + Throwing.Flying.Count + " in the air, " + ThrowingFx.Splats + " splats, " + ThrowThings() + " things)"); w.Restart(); for (int i = 0; i < 1000; i++) Throwing.Tick(); ThrowCheck(w.Elapsed.TotalMilliseconds < 5, "at rest it costs nothing (" + (w.Elapsed.TotalMilliseconds / 1000).ToString("F5") + " ms)"); ThrowCheck(me.Stats.stat_health.Value >= hp - 1f, "health " + hp.ToString("F1") + " -> " + me.Stats.stat_health.Value.ToString("F1"));
		}

		[ConsoleCommand(name: "CIThrowMp", docs: "Dev, two players in a world 'CI ...', on one raft within 15 m of each other: 'throw balloon|pie' on the one (three at the other player), 'expect balloon|pie' on the other, first (hit, pushed, unhurt, cream seen); ends with [throw] DONE")]
		public static void ThrowMpCommand(string[] args) { StartTest(ThrowSafely(ThrowMpRoutine(args ?? new string[0]), "mp " + string.Join(" ", args ?? new string[0]))); }

		static IEnumerator ThrowMpRoutine(string[] args)
		{
			Network_Player me = RAPI.GetLocalPlayer(); bool pie = args.Contains("pie"); string label = pie ? "pie" : "balloon"; if (me == null || args.Length == 0 || (args[0] != "throw" && args[0] != "expect")) { ThrowCheck(false, "CIThrowMp throw|expect balloon|pie, in a world"); yield break; } yield return EnsureAlive(); Network_Player other = Players.All.FirstOrDefault(p => p != null && !p.IsLocalPlayer); ThrowCheck(other != null, "another player is here"); if (other == null) yield break; ThrowAnchor(); KeepAlive(me);
			if (args[0] == "expect")
			{
				int hits = Throwing.Hits, pushes = Throwing.Pushes, bursts = Throwing.Bursts; float health = me.Stats.stat_health.Value, sawAir = 0f; int faces = 0, felt = hits; float backAt = 0f, moved = 0f; Transform aboard = PetBody.Pivot; Vector3 home = aboard.InverseTransformPoint(me.transform.position);
				for (float t = 0f; t < 60f && (Throwing.Hits < hits + 3 || backAt > 0f); t += Time.unscaledDeltaTime) { if (Throwing.Hits != felt) { felt = Throwing.Hits; backAt = Time.time + 0.9f; } Vector3 off = aboard.InverseTransformPoint(me.transform.position) - home; off.y = 0f; moved = Mathf.Max(moved, off.magnitude); if (backAt > 0f && Time.time > backAt) { backAt = 0f; PlayerMove.To(me, aboard.TransformPoint(home) + Vector3.up * 0.05f, ControllerType.Ground); } // (back to where he stood: the raft is small)
				 sawAir = Mathf.Max(sawAir, Throwing.Flying.Count); faces = Mathf.Max(faces, ThrowingFx.Faces); yield return null; }
				ThrowCheck(sawAir > 0f, "seen in the air"); ThrowCheck(Throwing.Hits > hits, label + ": hit " + (Throwing.Hits - hits) + " times (" + (Throwing.Bursts - bursts) + " bursts seen)"); ThrowCheck(Throwing.Pushes > pushes, "pushed (" + (Throwing.LastStay ?? Throwing.LastPush.magnitude.ToString("F1") + " m/s") + ")"); ThrowCheck(moved > 0.15f, "moved by it, " + moved.ToString("F2") + " m"); Screenshot(new[] { "throw_mp_screen_" + label }); if (pie) ThrowCheck(Mathf.Max(faces, ThrowingFx.Faces) > 0, "cream on the own face"); yield return new WaitForSeconds(1.5f); ThrowCheck(me.Stats.stat_health.Value >= health - 0.5f, "health " + health.ToString("F1") + " -> " + me.Stats.stat_health.Value.ToString("F1")); yield break;
			}
			int landed = 0; bool face = false;
			for (int i = 0; i < 3; i++)
			{
				Vector3 to = other.FeetPosition + Vector3.up * 1.3f, from = me.FeetPosition + Vector3.up * 1.65f, d = to - from; float speed = 11f, time = Mathf.Max(0.05f, d.magnitude / speed); from += d.normalized * 0.4f; d = to - from; time = d.magnitude / speed; int had = Throwing.Bursts;
				Throwing.Launch(me, pie, from, d / time + Vector3.up * (0.5f * Throwing.Gravity * time)); for (float t = 0f; t < 5f && Throwing.Bursts == had; t += Time.deltaTime) yield return null; Log("       " + (i + 1) + ": " + Throwing.LastWhat + " at " + Throwing.LastAt.ToString("F1") + ", he stood at " + to.ToString("F1")); if (Throwing.LastWhat == Throwing.What.Player) landed++; face |= ThrowingFx.Faces > 0;
				if (i == 2) { yield return new WaitForSeconds(0.5f); Vector3 nose, front; if (pie) { string hidden = ThrowingFx.FaceHidden(other, Camera.main); ThrowCheck(hidden == null, "the cream on him is seen (" + (hidden ?? "on the nose") + ")"); } if (ThrowingFx.Nose(other, out nose, out front)) yield return CameraShot(nose + front * 1.1f + Vector3.Cross(Vector3.up, front) * 0.4f, nose, "throw_mp_other_" + label); } yield return new WaitForSeconds(1.5f);
			}
			ThrowCheck(landed > 0, landed + " of 3 hit the other player"); if (pie) ThrowCheck(face, "cream seen on his face");
		}
	}
}
