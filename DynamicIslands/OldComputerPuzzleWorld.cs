using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FMODUnity;
using HarmonyLib;
using RaftModLoader;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// What the chest of Olga's Locks (PcLocks) does outside of the computer. Everything is kept with the world by the computer's own shelf (OldComputers.Keep):
	///   "locks"  the book of the locks (PzBook). The host puts every player's word into it.
	///   "keeps"  the two keepsakes: a letter for each, 0 still to be taken, 1 taken. Only the host writes it. As long as one hasn't been taken, the host
	///            sees to it that it lies in front of the computer: Raft lets dropped things vanish after a while, and doesn't save them.
	///   "sky"    the last order of Skies: "number|what|day of the last weather". Every computer sees the number change and plays its rockets.
	/// </summary>
	public static class PzWorld
	{
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture; internal const string Keeps = "keeps", Sky = "sky"; static void Log(string s) { Debug.Log("[CUSTOM ISLANDS] [computer] " + s); }

		#region The two keepsakes, as items

		static readonly int[] index = { 29389, 29410 }; static List<ExtraUpgrades.Upgrade> items;
		/// <summary>As ExtraUpgrades.Everything wants them: never crafted, sold, found or offered anywhere else.</summary>
		public static List<ExtraUpgrades.Upgrade> Items { get { return items ?? (items = TrophySpecs.Keep.Select((s, i) => Trophies.Like(index[i], s, s.Text + " Place it on the raft.", null)).ToList()); } }
		public static int Which(string item) { return Array.FindIndex(TrophySpecs.Keep, s => s.Name == item); }
		/// <summary>Left out of every list a player chooses from (the editor's items and buildings).</summary>
		public static bool Hidden(Item_Base i) { return i != null && Which(i.UniqueName) >= 0; }

		#endregion

		static PzWorld()
		{
			PzLink.Seed = () => { unchecked { uint h = 2166136261; foreach (char c in SaveAndLoad.WorldGuid.ToString() + WorldOptions.Seed) h = (h ^ c) * 16777619; return h == 0 ? 1 : h; } };
			PzLink.Here = os => Age.ToString("0.###", Inv) + "," + (OldComputer.Current != null ? OldComputer.Current.Index : 0u).ToString(Inv); PzLink.Sky = Order;
			PcData.Join[PcLocks.Key] = Opened; PcData.Join[Keeps] = (had, came) => writing ? came : null; PcData.Join[Sky] = Ordered;
		}
		static float Age { get { return Mathf.Max(.01f, DayLevels.Today * 24f + GapBehaviours.Hour); } }

		#region The host: the keepsakes

		static bool writing, moving; static string seen; static bool open; static uint block; static float next, inWorld; static readonly PickupItem_Networked[] lying = new PickupItem_Networked[2]; static readonly int[] fell = new int[2];
		/// <summary>How many were dropped (tests).</summary>
		internal static int Dropped;

		static string Opened(string had, string came)
		{
			string now = PzBook.Join(had, came, PzLink.Seed()); if (now == null) return null; PzBook was = PzBook.Read(had), b = PzBook.Read(now);
			if (b != null && b.ChestAt > 0f && (was == null || was.ChestAt <= 0f)) { Log("The chest is open"); next = 0f; SaveSoon.Request("the chest"); } else if (b != null && b.Done != (was != null ? was.Done : 0)) SaveSoon.Request("a lock"); return now;
		}
		static string State { get { string s = OldComputers.Kept(Keeps); return s.Length == 2 ? s : "00"; } }
		static void Taken(int i) { char[] c = State.ToCharArray(); if (c[i] == '1') return; c[i] = '1'; writing = true; try { OldComputers.Keep(Keeps, new string(c)); } finally { writing = false; } lying[i] = null; Log("Keepsake " + (i + 1) + " was taken"); SaveSoon.Request("a keepsake"); }

		static void Reset() { seen = null; open = false; inWorld = 0f; lying[0] = lying[1] = null; fell[0] = fell[1] = 0; order = null; rockets.Clear(); }

		/// <summary>Every frame (DynamicIslands.Update).</summary>
		internal static void Tick()
		{
			if (rockets.Count > 0) { watch.Reset(); watch.Start(); Fly(); watch.Stop(); FlyMs = (float)watch.Elapsed.TotalMilliseconds; } if (Time.unscaledTime < next && Time.unscaledTime > next - 2f) return; next = Time.unscaledTime + .4f; if (Raft_Network.InMenuScene || !LoadSceneManager.IsGameSceneLoaded || RAPI.GetLocalPlayer() == null) { if (inWorld > 0f || seen != null) Reset(); return; } inWorld += .4f;
			Look(); string s = OldComputers.Kept(PcLocks.Key); if (!ReferenceEquals(s, seen)) { seen = s; PzBook b = PzBook.Read(s); bool was = open; open = b != null && b.ChestAt > 0f; block = b != null ? b.ChestBy : 0u; if (open && !was) { Warm(); looks = Looks; } if (b != null && b.Done >= 4 && b.Done < 7) PzCabins.Warm(b.Seed); } if (open && looks > 0) Dress(); if (!open || !Raft_Network.IsHost || inWorld < 4f) return;
			string state = State; for (int i = 0; i < 2; i++) if (state[i] == '0') See(i);
		}

		/// <summary>So often it is looked for a keepsake (every .4 s) after one was dropped or arrived, or the chest was seen open; then no more until the next comes.</summary>
		const int Looks = 10; static int looks;
		/// <summary>The dearest look for them, in ms, and how many looks are left (tests).</summary>
		internal static float DressMs; internal static int LooksLeft { get { return looks; } } static readonly System.Diagnostics.Stopwatch dressing = new System.Diagnostics.Stopwatch();
		/// <summary>Raft's own list of what can be picked up, read as it is (a search through the whole scene takes 40 ms; NetworkIDManager.GetNetworkdIDs asks every thing for its parts and logs each one that is gone).</summary>
		static IEnumerable<PickupItem_Networked> AllLying()
		{
			if (ids == null) ids = AccessTools.Field(typeof(NetworkIDManager), "networkIDs").GetValue(null) as Dictionary<Type, Dictionary<NetworkIDTag, HashSet<MonoBehaviour_ID_Network>>>; Dictionary<NetworkIDTag, HashSet<MonoBehaviour_ID_Network>> tags; if (ids == null || !ids.TryGetValue(typeof(PickupItem_Networked), out tags)) return new PickupItem_Networked[0];
			var all = new List<PickupItem_Networked>(); foreach (var t in tags.Values) foreach (MonoBehaviour_ID_Network n in t) { var p = n as PickupItem_Networked; if (p != null) all.Add(p); } return all;
		}
		static Dictionary<Type, Dictionary<NetworkIDTag, HashSet<MonoBehaviour_ID_Network>>> ids;
		/// <summary>How many things that list holds (tests).</summary>
		internal static int ListLength { get { return AllLying().Count(); } }
		/// <summary>Tests: a look with nothing to find, what it costs.</summary>
		internal static float LookOnce() { looks = 1; DressMs = 0f; Dress(); return DressMs; }

		/// <summary>On every computer: what lies there shows itself, not Raft's cardboard box.</summary>
		static void Dress()
		{
			looks--; dressing.Reset(); dressing.Start();
			foreach (PickupItem_Networked p in AllLying()) { int i = Of(p); if (i >= 0 && p.GetComponent<KeepsakeShown>() == null) p.gameObject.AddComponent<KeepsakeShown>().Of(p, i); } dressing.Stop(); DressMs = Mathf.Max(DressMs, (float)dressing.Elapsed.TotalMilliseconds);
		}

		/// <summary>A keepsake that lies somewhere: its own model, smaller and upright, where the box is that Raft drops everything in (the box stays what is looked at and picked up).</summary>
		internal sealed class KeepsakeShown : MonoBehaviour
		{
			internal static int Count; PickupItem_Networked thing; int which; TrophyModel model; Renderer[] box; Collider body; float yaw;
			internal bool Shown { get { return model != null && model.Shown != null && box == null; } } Renderer[] hidden;
			internal void Of(PickupItem_Networked p, int i)
			{
				thing = p; which = i; box = GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray(); body = GetComponentsInChildren<Collider>(true).FirstOrDefault(c => !c.isTrigger) ?? GetComponentInChildren<Collider>(true); yaw = transform.eulerAngles.y;
				var go = new GameObject("CI_Keepsake"); go.transform.SetParent(transform, false); Vector3 k = transform.lossyScale; go.transform.localScale = new Vector3(Size / Mathf.Max(.01f, k.x), Size / Mathf.Max(.01f, k.y), Size / Mathf.Max(.01f, k.z)); model = go.AddComponent<TrophyModel>(); model.Trophy = TrophySpecs.Keep[i].Name; model.Layer = box.Length > 0 ? box[0].gameObject.layer : gameObject.layer; LateUpdate();
			}
			const float Size = .62f;
			void OnEnable() { Count++; } void OnDisable() { Count--; }
			void LateUpdate()
			{
				if (thing == null || model == null) return; if (PzWorld.Of(thing) != which) { Destroy(this); return; } if (box != null && model.Shown != null) { foreach (Renderer r in box) if (r != null) r.enabled = false; hidden = box; box = null; }
				Bounds b = body != null && body.enabled ? body.bounds : new Bounds(transform.position, Vector3.zero); model.transform.position = new Vector3(b.center.x, b.min.y, b.center.z); model.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
			}
			void OnDestroy() { if (hidden != null) foreach (Renderer r in hidden) if (r != null) r.enabled = true; if (model != null) Destroy(model.gameObject); }
		}

		static void See(int i)
		{
			Item_Base item = ItemManager.GetItemByName(TrophySpecs.Keep[i].Name); if (item == null) return; PickupItem_Networked p = lying[i];
			if (p != null && p.gameObject.activeInHierarchy) { Vector3 at = p.transform.position; if (at.y > -1.5f && Under(at + Vector3.up * .3f, 3f) != null) return; fell[i]++; moving = true; try { PickupObjectManager.RemovePickupItemNetwork(p); } finally { moving = false; } Log("Keepsake " + (i + 1) + " fell off the raft"); }
			lying[i] = null; if (fell[i] >= 3) { Network_Player me = RAPI.GetLocalPlayer(); if (me == null) return; fell[i] = 0; Taken(i); me.Inventory.AddItem(item.UniqueName, 1); return; }
			Vector3 to; if (!Place(i, out to)) return; var before = new HashSet<PickupItem_Networked>(AllLying()); Helper.DropItem(new ItemInstance(item, 1, item.MaxUses), to, Vector3.zero, true); Dropped++;
			foreach (PickupItem_Networked q in AllLying()) if (!before.Contains(q) && Of(q) == i) lying[i] = q; if (lying[i] == null) { fell[i]++; /* (never one after the other for ever: the third time it goes into the bag) */ Log("Keepsake " + (i + 1) + ": can't be found where it was dropped"); }
		}
		static int Of(PickupItem_Networked p) { PickupItem x = p != null ? p.PickupItem : null; return x != null && x.itemInstance != null && x.itemInstance.baseItem != null ? Which(x.itemInstance.UniqueName) : -1; }

		/// <summary>The part of the raft under a place, or null.</summary>
		static Block Under(Vector3 at, float deep) { foreach (RaycastHit h in Physics.RaycastAll(at, Vector3.down, deep, ~0, QueryTriggerInteraction.Ignore)) { Block b = h.collider.GetComponentInParent<Block>(); if (b != null) return b; } return null; }
		/// <summary>In front of the computer, or beside or behind it, wherever there is floor; else on top of it; without one, where the player stands.</summary>
		static bool Place(int i, out Vector3 to)
		{
			OldComputer c = OldComputer.All.FirstOrDefault(x => x != null && x.Placed && x.Index == block) ?? OldComputer.All.FirstOrDefault(x => x != null && x.Placed); to = Vector3.zero; float side = i == 0 ? -.22f : .22f;
			if (c != null)
			{
				Transform t = c.transform; Vector3 top = t.position + Vector3.up * .35f; foreach (Vector3 d in new[] { t.forward, t.right, -t.right, -t.forward }) { Vector3 across = Vector3.Cross(Vector3.up, d), at = top + d * .75f + across * side; Block b = Under(at, 2.2f); if (b != null && !Physics.CheckSphere(at, .12f, ~0, QueryTriggerInteraction.Ignore)) { to = at; return true; } } to = top + Vector3.up * .25f + t.right * side * .5f; return true;
			}
			Network_Player me = RAPI.GetLocalPlayer(); if (me == null) return false; to = me.transform.position + Vector3.up * .8f + me.transform.right * side; return Under(to, 3f) != null;
		}

		/// <summary>On every computer: a keepsake was dropped here, or one arrived from the host or out of the saved game.</summary>
		[HarmonyPatch]
		static class KeepsakeLiesPatch
		{
			static IEnumerable<System.Reflection.MethodBase> TargetMethods() { yield return AccessTools.Method(typeof(PickupObjectManager), "DropItem"); yield return AccessTools.Method(typeof(PickupObjectManager), "SpawnDropItem"); }
			static void Postfix(ItemInstance __0) { try { if (__0 != null && __0.baseItem != null && Which(__0.UniqueName) >= 0) looks = Looks; } catch { } }
		}

		/// <summary>Host: a dropped thing is picked up, by whomever.</summary>
		[HarmonyPatch(typeof(PickupObjectManager), nameof(PickupObjectManager.RemovePickupItem), typeof(PickupItem_Networked))]
		static class KeepsakeTakenPatch
		{
			static void Prefix(PickupItem_Networked __0, out int __state) { __state = -1; try { if (open && !moving && Raft_Network.IsHost) __state = Of(__0); } catch { } }
			static void Postfix(bool __result, int __state) { if (__state < 0 || !__result) return; try { if (State[__state] == '0') Taken(__state); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] A keepsake: " + e.Message); } }
		}

		#endregion

		#region Skies: the weather and the rockets

		static string order; static int Day(string s) { string[] f = (s ?? "").Split('|'); int d; return f.Length == 3 && int.TryParse(f[2], NumberStyles.Integer, Inv, out d) ? d : -1; }
		/// <summary>A player's order; null: on its way.</summary>
		static string Order(PcOs os, string what)
		{
			if (what.StartsWith("w ", StringComparison.Ordinal)) { if (Day(OldComputers.Kept(Sky)) == DayLevels.Today) return "The sky has had its order for today. It opens again tomorrow."; if (StormDays.IsStorm) return "Not on a storm day. The sky isn't listening."; }
			OldComputers.Keep(Sky, what + "," + (OldComputer.Current != null ? OldComputer.Current.Index : 0u).ToString(Inv)); return null;
		}
		static float lastRocket;
		/// <summary>The host: puts it in.</summary>
		static string Ordered(string had, string came)
		{
			PzBook b = PzBook.Read(OldComputers.Kept(PcLocks.Key)); if (b == null || b.ChestAt <= 0f || came.Length > 40) return null; string[] f = had.Split('|'); int n; if (!int.TryParse(f[0], NumberStyles.Integer, Inv, out n)) n = 0; int day = Day(had), today = DayLevels.Today; string what = came.Split(',')[0];
			if (what.StartsWith("w ", StringComparison.Ordinal)) { if (day == today || StormDays.IsStorm || !Weather_(what.Substring(2))) return null; day = today; }
			else if (what.StartsWith("f ", StringComparison.Ordinal)) { if (Time.unscaledTime - lastRocket < .5f && Time.unscaledTime >= lastRocket) return null; lastRocket = Time.unscaledTime; } else return null;
			return (n + 1).ToString(Inv) + "|" + came.Replace('|', ' ') + "|" + day.ToString(Inv);
		}
		static bool Weather_(string name)
		{
			WeatherManager wm = UnityEngine.Object.FindObjectOfType<WeatherManager>(); if (wm == null) return false; UniqueWeatherType t = name == "clear" ? UniqueWeatherType.Default : name == "rain" ? UniqueWeatherType.Rain : name == "fog" ? UniqueWeatherType.Fog : UniqueWeatherType.BigWaves;
			try { if (wm.GetCurrentWeatherType() != t) { wm.SetWeather(t, false); if (!Traverse.Create(wm).Field("changingWeather").GetValue<bool>() && wm.GetCurrentWeatherType() != t) { Weather w = StormSeas.FindWeather(t); if (w != null) wm.SetWeather(w, false); } } wm.WeatherTimer = 600f; Log("Weather ordered: " + t); return true; } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Weather ordered: " + e.Message); return false; }
		}

		/// <summary>On every computer: a new order is seen. What was ordered before this player came isn't played again.</summary>
		static void Look()
		{
			string s = OldComputers.Kept(Sky); if (order == null || inWorld < 6f) { order = s; return; } if (ReferenceEquals(s, order) || s == order) return; order = s; string[] f = s.Split('|'); if (f.Length < 3) return; string[] a = f[1].Split(','); uint at; if (a.Length < 2 || !uint.TryParse(a[1], NumberStyles.None, Inv, out at)) at = 0;
			if (a[0].StartsWith("w ", StringComparison.Ordinal)) { PetWorld.TellAll(a[0] == "w clear" ? "Somebody has ordered a clear sky." : a[0] == "w rain" ? "Somebody has ordered soft rain." : a[0] == "w fog" ? "Somebody has ordered fog." : "Somebody has ordered big waves."); return; }
			OldComputer c = OldComputer.All.FirstOrDefault(x => x != null && x.Index == at) ?? OldComputer.All.FirstOrDefault(x => x != null && x.Placed); Vector3 from; if (c != null) from = c.transform.position; else { Network_Player me = RAPI.GetLocalPlayer(); if (me == null) return; from = me.transform.position; } Launch(from, a[0].Substring(2));
		}

		sealed class Rocket { public Vector3 From, To; public float Wait, T; public string Shape; public int Colour; public bool Up; }
		static readonly List<Rocket> rockets = new List<Rocket>(); static ParticleSystem sparks, stars, streaks; static Material bright; static Light flash; static float flashFor; static int turn;
		/// <summary>Bursts so far on this computer (tests).</summary>
		internal static int Bursts;
		/// <summary>What the last frame with a rocket in it cost (tests).</summary>
		internal static float FlyMs; static readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
		static readonly Color[] colours = { new Color(1f, .82f, .30f), new Color(1f, .36f, .42f), new Color(.40f, .90f, 1f), new Color(.62f, 1f, .50f), new Color(.96f, .52f, 1f) };

		internal static void Launch(Vector3 from, string shape)
		{
			if (rockets.Count > 12) return; Transform cam = Camera.main != null ? Camera.main.transform : null; Vector3 look = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward; if (look == Vector3.zero) look = Vector3.forward; Vector3 across = Vector3.Cross(Vector3.up, look);
			string[] all = shape == "all" ? new[] { "chrys", "ring", "chrys", "ring", "olga" } : new[] { shape }; for (int i = 0; i < all.Length; i++) { float w = all.Length > 1 ? (i - 2) * 9f * (i == 4 ? 0f : 1f) : 0f; if (all[i] == "olga" && olga == null) Dots(); rockets.Add(new Rocket { From = from + Vector3.up * .8f, To = from + Vector3.up * (all[i] == "olga" ? 30f : 25f + i % 2 * 4f) + look * 24f + across * w, Wait = i * .65f, Shape = all[i], Colour = turn++ }); }
		}
		static void Fly()
		{
			float dt = Time.deltaTime; if (flash != null && flash.enabled) { flashFor -= dt; flash.intensity = Mathf.Max(0f, flashFor) * 5f; if (flashFor <= 0f) flash.enabled = false; }
			for (int i = rockets.Count - 1; i >= 0; i--)
			{
				Rocket r = rockets[i]; if (r.Wait > 0f) { r.Wait -= dt; continue; } if (!r.Up) { r.Up = true; Sound(r.From, "up"); } float was = r.T; r.T += dt / 1.35f; if (r.T < 1f) { for (int k = 0; k < 3; k++) MonsterFx.Emit(Sparks, At(r, Mathf.Lerp(was, r.T, k / 3f)), UnityEngine.Random.insideUnitSphere * .5f + Vector3.down * 1.5f, new Color(1f, .8f, .45f, .9f), .32f, .55f); continue; }
				if (r.T < 90f) { Burst(r); r.T = 100f; } else if (r.T > 100.6f) rockets.RemoveAt(i); // (stays a moment, for the flash)
			}
		}
		static Vector3 At(Rocket r, float t) { float u = 1f - (1f - t) * (1f - t); return Vector3.Lerp(r.From, r.To, u) + Vector3.right * Mathf.Sin(t * 14f) * .25f; }
		static ParticleSystem Sparks { get { if (sparks == null) sparks = Make("Sparks", .10f, 1.5f, 1200); return sparks; } } static ParticleSystem Stars { get { if (stars == null) stars = Make("Stars", .035f, Drag, 5000); return stars; } } static ParticleSystem Streaks { get { if (streaks == null) { streaks = Make("Streaks", .16f, Drag, 3000); Trail(streaks); } return streaks; } }
		const float Drag = 1.7f;
		static ParticleSystem Make(string name, float gravity, float drag, int most)
		{
			var go = new GameObject("CI_Sky" + name); UnityEngine.Object.DontDestroyOnLoad(go); ParticleSystem ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = false; main.loop = false; main.maxParticles = most; main.gravityModifier = gravity; var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
			var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .55f), new GradientAlphaKey(.45f, .8f), new GradientAlphaKey(0f, 1f) }); col.color = g; var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 1000f; lim.dampen = 0f; lim.drag = drag; lim.multiplyDragByParticleSize = false; lim.multiplyDragByParticleVelocity = false;
			ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Bright; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = .2f; return ps;
		}
		/// <summary>The soft round dot, shining: twice as strong as in the caves, and added to the sky where Raft has the shader for it.</summary>
		static Material Bright { get { if (bright == null) { bright = new Material(AtmosphereZone.ParticleMaterial()) { name = "CI_SkyDot" }; Shader add = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Mobile/Particles/Additive"); if (add != null) bright.shader = add; if (bright.HasProperty("_TintColor")) bright.SetColor("_TintColor", Color.white); } return bright; } }
		/// <summary>Each star draws a line that burns out behind it.</summary>
		static void Trail(ParticleSystem ps)
		{
			var tr = ps.trails; tr.enabled = true; tr.mode = ParticleSystemTrailMode.PerParticle; tr.ratio = 1f; tr.lifetime = .16f; tr.minVertexDistance = .3f; tr.worldSpace = true; tr.dieWithParticles = false; tr.sizeAffectsWidth = true; tr.sizeAffectsLifetime = false; tr.inheritParticleColor = true; tr.widthOverTrail = new ParticleSystem.MinMaxCurve(.42f, AnimationCurve.Linear(0f, 1f, 1f, .1f));
			var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(.8f, 0f), new GradientAlphaKey(0f, 1f) }); tr.colorOverTrail = g; ps.GetComponent<ParticleSystemRenderer>().trailMaterial = Bright;
		}
		static List<KeyValuePair<Vector2, Color>> olga;
		/// <summary>She as dots of light, 40 wide and 42 high; dark colours made light enough to burn in the sky.</summary>
		static void Dots()
		{
			olga = new List<KeyValuePair<Vector2, Color>>(); const int w = 42, h = 43; var g = new PcScreen(w, h); g.Fill(0, 0, w, h, 0x010203); uint bare = g.Px[0]; PzArt.Olga(g, 1, 1, 1, 0);
			for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
			{
				uint q = g.Px[y * w + x]; if (q == bare) continue; Color k = new Color((q & 255) / 255f, (q >> 8 & 255) / 255f, (q >> 16 & 255) / 255f); float most = k.maxColorComponent; if (most < .25f) continue;
				float to = Mathf.Lerp(.5f, 1f, (most - .3f) / .4f); if (k.b > k.r * 1.8f) { to = .95f; k = Color.Lerp(k, new Color(.1f, .2f, .5f), .5f); most = k.maxColorComponent; } k *= to / most; k.a = 1f; olga.Add(new KeyValuePair<Vector2, Color>(new Vector2(x - 20.5f, 21f - y) / 20f, k));
			}
		}
		static void Burst(Rocket r)
		{
			Bursts++; ParticleSystem p = Stars; Transform cam = Camera.main != null ? Camera.main.transform : null; Vector3 at = r.To, f = cam != null ? (at - cam.position).normalized : Vector3.forward, right = Vector3.Cross(Vector3.up, f).normalized, up = Vector3.Cross(f, right); Color c = colours[r.Colour % colours.Length];
			if (r.Shape == "olga")
			{
				if (olga == null) Dots();
				foreach (KeyValuePair<Vector2, Color> s in olga) MonsterFx.Emit(p, at, (right * s.Key.x + up * s.Key.y) * 10f * Drag, s.Value, .78f, 4.2f);
			}
			else if (r.Shape == "ring") { Color d = colours[(r.Colour + 2) % colours.Length]; Quaternion one = Quaternion.AngleAxis(24f, right), two = Quaternion.AngleAxis(66f, f) * Quaternion.AngleAxis(62f, right); for (int i = 0; i < 72; i++) { float a = i * Mathf.PI / 36f; Vector3 v = right * Mathf.Cos(a) + up * Mathf.Sin(a); MonsterFx.Emit(p, at, one * v * 8.5f * Drag, c, 1.05f, 3f); MonsterFx.Emit(p, at, one * v * 8.5f * Drag, Color.Lerp(c, Color.white, .8f), .42f, 2.6f); MonsterFx.Emit(p, at, two * v * 11.5f * Drag, d, .95f, 3f); } for (int i = 0; i < 40; i++) MonsterFx.Emit(Streaks, at, UnityEngine.Random.onUnitSphere * 3.2f * Drag, Color.white, .6f, 2f); }
			else for (int i = 0; i < 230; i++) { float y = 1f - 2f * (i + .5f) / 230f, q = Mathf.Sqrt(1f - y * y), a = i * 2.39996f; Vector3 v = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); v *= (i % 3 == 0 ? 5.5f : 9.5f) * Drag * UnityEngine.Random.Range(.94f, 1.06f); Color q0 = i % 3 == 0 ? Color.white : Color.Lerp(c, colours[0], i % 2 * .5f); float life = UnityEngine.Random.Range(2.8f, 4.2f); MonsterFx.Emit(Streaks, at, v, q0, .95f, life); if (i % 3 != 0) MonsterFx.Emit(p, at, v, Color.Lerp(q0, Color.white, .75f), .4f, 1.3f); }
			if (flash == null) { var go = new GameObject("CI_SkyFlash"); UnityEngine.Object.DontDestroyOnLoad(go); flash = go.AddComponent<Light>(); flash.type = LightType.Point; flash.range = 80f; flash.shadows = LightShadows.None; } flash.transform.position = at; flash.color = r.Shape == "olga" ? new Color(.85f, .5f, 1f) : c; flashFor = .5f; flash.intensity = 2.5f; flash.enabled = true; Sound(at, r.Shape == "olga" ? "big" : "burst");
		}

		static readonly Dictionary<string, FMOD.Sound> sounds = new Dictionary<string, FMOD.Sound>();
		/// <summary>A whistle and two bangs, made once and played into Raft's own sound (as OreForces.Sound).</summary>
		static void Sound(Vector3 at, string kind)
		{
			try
			{
				Camera cam = Camera.main; float far = cam != null ? (cam.transform.position - at).magnitude : 0f, loud = Mathf.Clamp01((180f - far) / 170f); if (loud <= .01f) return; FMOD.Sound s;
				if (!sounds.TryGetValue(kind, out s)) { byte[] wav = Ready(kind); var info = new FMOD.CREATESOUNDEXINFO { cbsize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)), length = (uint)wav.Length }; if (RuntimeManager.CoreSystem.createSound(wav, FMOD.MODE.OPENMEMORY | FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, ref info, out s) != FMOD.RESULT.OK) s = default(FMOD.Sound); sounds[kind] = s; }
				FMOD.ChannelGroup into = ScareScream.MainGroup(); FMOD.Channel c; if (!s.hasHandle() || !into.hasHandle() || RuntimeManager.CoreSystem.playSound(s, into, true, out c) != FMOD.RESULT.OK) return; c.setVolume((kind == "up" ? .16f : .42f) * loud * ScareScream.Volume); c.setPaused(false);
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [computer] sound " + kind + ": " + e.Message); }
		}
		/// <summary>The three sounds are worked out beside the game as soon as the chest is open: a picture of the game shouldn't wait for them.</summary>
		static readonly Dictionary<string, byte[]> waves = new Dictionary<string, byte[]>();
		static byte[] Ready(string kind) { lock (waves) { byte[] w; if (!waves.TryGetValue(kind, out w)) waves[kind] = w = Wave(kind); return w; } }
		static void Warm() { System.Threading.ThreadPool.QueueUserWorkItem(o => { try { foreach (string k in new[] { "up", "burst", "big" }) Ready(k); } catch { } }); }
		static byte[] Wave(string kind)
		{
			const int Rate = 22050; float len = kind == "up" ? 1.3f : kind == "big" ? 2.4f : 1.7f; var d = new float[(int)(Rate * len)]; var r = new System.Random(5); float low = 0f, deep = 0f, phase = 0f;
			for (int i = 0; i < d.Length; i++) { float t = i / (float)Rate, n = (float)r.NextDouble() * 2f - 1f; if (kind == "up") { phase += 2f * Mathf.PI * (700f + 1500f * t / len) / Rate; low += (n - low) * .35f; d[i] = (Mathf.Sin(phase) * .35f + low * .35f) * Mathf.Clamp01(t * 20f) * Mathf.Clamp01((len - t) * 3f); continue; } low += (n - low) * .14f; deep += (n - deep) * .025f; float crackle = t > .35f && r.NextDouble() < .004 ? n : 0f; d[i] = Mathf.Clamp((low * 1.4f * Mathf.Exp(-t * 7f) + deep * 4.5f * Mathf.Exp(-t * (kind == "big" ? 2f : 3f)) + crackle * .5f * Mathf.Exp(-t * 1.6f)) * Mathf.Clamp01(t * 400f), -1f, 1f); }
			var o = new System.IO.MemoryStream(); using (var w = new System.IO.BinaryWriter(o)) { Action<string> word = x => w.Write(System.Text.Encoding.ASCII.GetBytes(x)); word("RIFF"); w.Write(36 + d.Length * 2); word("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); word("data"); w.Write(d.Length * 2); foreach (float v in d) w.Write((short)(v * 32000f)); w.Flush(); return o.ToArray(); }
		}

		#endregion

		#region Tests

		/// <summary>Tests, host: the book put as it should be, the keepsakes as if nothing had been given.</summary>
		internal static void Put(string book, string keeps, string sky)
		{
			Func<string, string, string> a = PcData.Join[PcLocks.Key], b = PcData.Join[Sky]; writing = true; try { PcData.Join[PcLocks.Key] = PcData.Join[Sky] = (had, came) => came; OldComputers.Keep(PcLocks.Key, book); OldComputers.Keep(Keeps, keeps); OldComputers.Keep(Sky, sky); } finally { writing = false; PcData.Join[PcLocks.Key] = a; PcData.Join[Sky] = b; }
			moving = true; try { foreach (PickupItem_Networked p in lying) if (p != null && p.gameObject.activeInHierarchy) PickupObjectManager.RemovePickupItemNetwork(p); } finally { moving = false; } lying[0] = lying[1] = null; fell[0] = fell[1] = 0; Dropped = 0; seen = null;
		}
		internal static PickupItem_Networked Lying(int i) { return lying[i]; } internal static string KeepState { get { return OldComputers.Kept(Keeps); } }

		#endregion
	}
}
