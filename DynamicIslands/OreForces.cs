using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>What the ore things do to the world around the raft: the globe knows the weather to come, the mast catches lightning, the horn calls friends from
	/// the sea, the bell calls the animals. The host does it (OreWorld has what each has left); every player sees it. Sharks: OreSharks. Floating things: OreMagnet.</summary>
	public static class OreForces
	{
		internal static void Reset() { plan = null; NextSky = null; told = null; inStorm = false; strikes = 0; OreSharks.Reset(); OreMagnet.Reset(); }

		static float next;
		internal static void Tick()
		{
			OreMagnet.Tick(); if (Time.time < next || !Raft_Network.IsHost) return; next = Time.time + 1f; Sky(); Storm(); OreSharks.Tick();
		}
		internal static bool Pulls(OreBlock b) { return OreMagnet.Working == b.Index && b.Index != 0; }

		#region The weather to come

		/// <summary>The globe's joints, and what each says.</summary>
		public static readonly string[] Skies = { "sun", "rain", "storm", "fog", "snow" };
		static readonly string[] words = { "calm weather", "rain", "rough seas", "fog", "snow" };
		internal static string SkyWord(string sky) { int i = Array.IndexOf(Skies, sky); return i < 0 ? "not known yet" : words[i]; }
		/// <summary>One of Skies, or null while nobody knows. A player has it from the host.</summary>
		internal static string NextSky; static string told;
		static Weather plan; static WeatherPoolType planFor; static bool planning; static WeatherManager manager;
		internal static WeatherManager Manager { get { if (manager == null) manager = UnityEngine.Object.FindObjectOfType<WeatherManager>(); return manager; } }

		/// <summary>Host: with a globe that works, the next weather is drawn ahead; Raft then gets this one when it asks (WeatherAheadPatch).</summary>
		static void Sky()
		{
			bool any = OreWorld.Things.Any(t => t.Item == "DI_WeatherGlobe" && t.Works && t.Body != null); WeatherManager w = any ? Manager : null; if (w == null) { if (!any) { plan = null; NextSky = null; } if (told != null && NextSky == null) { told = null; OreWorld.Send("sky", "", 0, 0); } return; }
			WeatherPoolType pool = Traverse.Create(w).Field("currentPoolType").GetValue<WeatherPoolType>();
			if (plan == null || planFor != pool) { planning = true; try { plan = Traverse.Create(w).Method("GetRandomWeather", new[] { typeof(WeatherPoolType), typeof(bool) }, new object[] { pool, true }).GetValue<Weather>(); planFor = pool; } finally { planning = false; } }
			NextSky = SkyOf(plan); if (NextSky != told) { told = NextSky; OreWorld.Send("sky", NextSky ?? "", 0, 0); }
		}
		internal static string SkyOf(Weather w)
		{
			if (w == null) return null; UniqueWeatherType t; try { t = Traverse.Create(w).Field("uniqueWeatherType").GetValue<UniqueWeatherType>(); } catch { return null; }
			switch (t) { case UniqueWeatherType.Rain: return "rain"; case UniqueWeatherType.BigWaves: return "storm"; case UniqueWeatherType.Fog: return "fog"; case UniqueWeatherType.Snow: case UniqueWeatherType.SnowRough: return "snow"; default: return "sun"; }
		}
		/// <summary>Raft (or a storm option) has asked for the next weather: it gets the one the globe showed.</summary>
		internal static void Drawn(WeatherPoolType type, ref Weather result) { if (planning || plan == null || type != planFor) return; result = plan; plan = null; }

		#endregion

		#region Lightning

		static bool inStorm; static int strikes; static float strikeAt; static readonly System.Random rng = new System.Random();
		/// <summary>Host: in a storm a mast with a flat battery is struck within a minute or so, and again for the second one.</summary>
		static void Storm()
		{
			bool storm = LightningStrikes.IsStorm; if (storm && !inStorm) { strikes = 0; strikeAt = Time.time + 25f + (float)rng.NextDouble() * 50f; } if (!storm && inStorm) OreFinds.StormOver(); inStorm = storm;
			if (!storm || strikes >= 2 || Time.time < strikeAt) return; OreWorld.Thing t = OreWorld.Things.FirstOrDefault(x => x.Item == "DI_LightningMast" && x.Works && x.Flat > 0 && x.Body != null); if (t == null) return;
			strikes++; strikeAt = Time.time + 60f + (float)rng.NextDouble() * 90f; Strike(t);
		}
		internal static void Strike(OreWorld.Thing t)
		{
			Raft raft = ComponentManager<Raft>.Value; if (raft == null || t.Body == null) return; Vector3 top = t.Body.transform.TransformPoint(new Vector3(0f, 3.15f, 0f));
			LightningStrikes.Send(new LightningStrikes.Strike { Rod = true, Point = raft.transform.InverseTransformPoint(top), Shape = rng.Next(1, int.MaxValue) }); t.Flat--; t.Full++; OreWorld.Use(t, 1f); OreWorld.TellThing(t); RareOres.Log("Lightning struck mast #" + t.Index + ": a battery is charged");
		}

		#endregion

		#region Horn and bell

		static readonly string[] friends = { WorldOptions.Narwhals, WorldOptions.Orcas, WorldOptions.Otters, WorldOptions.Sunfish };
		/// <summary>Host: friends from the sea come by. Null, or why none come now.</summary>
		internal static string Call()
		{
			if (SeaMonsters.Current != null) return "Nothing answers: something big is out there."; if (SeaVisitors.Of(SeaVisitors.KindOf(WorldOptions.Serpent)) != null) return "Nothing answers while the serpent is here.";
			int kind = SeaVisitors.KindOf(friends[UnityEngine.Random.Range(0, friends.Length)]); if (kind < 0) return "Nothing answers."; string said = SeaVisitors.Bring(kind, true);
			if (said.StartsWith("None", StringComparison.Ordinal)) return "The sound doesn't carry so near land. Try it out at sea."; return said.StartsWith("no ", StringComparison.Ordinal) ? "Nothing answers." : null;
		}
		/// <summary>Host: the raft's animals on this floor come to whoever rang.</summary>
		internal static int Bell(Vector3 local) { int n = 0; foreach (PetBody p in PetBody.All) if (p != null && p.OnRaft && !p.Dead && p.Brain.Come(local)) n++; return n; }

		#endregion
	}

	[HarmonyPatch(typeof(WeatherManager), "GetRandomWeather")]
	static class WeatherAheadPatch { [HarmonyPriority(Priority.Last)] static void Postfix(WeatherPoolType __0, ref Weather __result) { try { OreForces.Drawn(__0, ref __result); } catch (Exception e) { RareOres.Warn("weather: " + e.Message); } } }

	/// <summary>Things to see and hear that the host tells every player: "horn:x,y,z", "bell:x,y,z" (raft space), "flare:place;push", "harpoon:who;place;push".</summary>
	public static class OreFx
	{
		/// <summary>Tests: how often each was played here.</summary>
		public static readonly Dictionary<string, int> Played = new Dictionary<string, int>();
		static string mineLast; static float mineAt = -10f;

		/// <summary>From the host: skipped when this machine has just played it for its own player.</summary>
		internal static void Play(string what, bool fromHost = false)
		{
			if (string.IsNullOrEmpty(what)) return; if (fromHost && what == mineLast && Time.time - mineAt < 5f) return; mineLast = what; mineAt = Time.time; int cut = what.IndexOf(':'); if (cut < 0) return; string kind = what.Substring(0, cut), data = what.Substring(cut + 1); int n; Played.TryGetValue(kind, out n); Played[kind] = n + 1;
			switch (kind)
			{
				case "horn": case "bell": Transform pivot = PetBody.Pivot; Sound(pivot != null ? pivot.TransformPoint(OreWorld.Vec(data)) : OreWorld.Vec(data), kind); break;
				case "flare": string[] f = data.Split(';'); if (f.Length > 1) OreFlare.Throw(OreWorld.Vec(f[0]), OreWorld.Vec(f[1])); break;
				case "harpoon": f = data.Split(';'); ulong who; if (f.Length > 2 && ulong.TryParse(f[0], out who)) OreHarpoon.Show(who, OreWorld.Vec(f[1]), OreWorld.Vec(f[2])); break;
			}
		}

		static readonly Dictionary<string, FMOD.Sound> sounds = new Dictionary<string, FMOD.Sound>();
		/// <summary>Raft has no such sounds: they are made of tones once and played into Raft's own sound (as ScareScream), fainter with the distance.</summary>
		internal static void Sound(Vector3 at, string kind)
		{
			try
			{
				Camera cam = Camera.main; float far = cam != null ? (cam.transform.position - at).magnitude : 0f, reach = kind == "horn" ? 170f : 45f, near = kind == "horn" ? 8f : 3f, loud = Mathf.Clamp01((reach - far) / (reach - near)); loud *= loud; if (loud <= 0.01f) return;
				FMOD.Sound s; if (!sounds.TryGetValue(kind, out s)) { byte[] wav = Wave(kind); var info = new FMOD.CREATESOUNDEXINFO { cbsize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)), length = (uint)wav.Length }; if (FMODUnity.RuntimeManager.CoreSystem.createSound(wav, FMOD.MODE.OPENMEMORY | FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, ref info, out s) != FMOD.RESULT.OK) s = default(FMOD.Sound); sounds[kind] = s; } if (!s.hasHandle()) return;
				FMOD.ChannelGroup into = ScareScream.MainGroup(); FMOD.Channel c; if (!into.hasHandle() || FMODUnity.RuntimeManager.CoreSystem.playSound(s, into, true, out c) != FMOD.RESULT.OK) return;
				c.setVolume(0.45f * loud * ScareScream.Volume); if (cam != null && far > 1f) c.setPan(Mathf.Clamp(Vector3.Dot(cam.transform.right, (at - cam.transform.position) / far), -1f, 1f) * 0.7f); c.setPaused(false);
			}
			catch (Exception e) { RareOres.Warn("sound " + kind + ": " + e.Message); }
		}
		/// <summary>Partials (times the first), how loud, and how fast each dies away.</summary>
		static byte[] Wave(string kind)
		{
			const int Rate = 22050; float len = kind == "horn" ? 2.6f : kind == "bell" ? 1.8f : kind == "anvil" ? 0.9f : 0.18f; var d = new float[(int)(Rate * len)]; var r = new System.Random(7); float breath = 0f;
			float[][] tones = kind == "horn" ? new[] { new[] { 174f, 0.5f, 0f }, new[] { 348f, 0.28f, 0f }, new[] { 522f, 0.16f, 0f }, new[] { 696f, 0.08f, 0f } } : kind == "bell" ? new[] { new[] { 1046f, 0.45f, 2.2f }, new[] { 2093f, 0.25f, 3.4f }, new[] { 2520f, 0.18f, 4.5f }, new[] { 4180f, 0.08f, 8f } }
				: kind == "anvil" ? new[] { new[] { 1720f, 0.4f, 6f }, new[] { 2875f, 0.3f, 8f }, new[] { 4610f, 0.2f, 12f } } : new[] { new[] { 190f, 0.6f, 24f }, new[] { 420f, 0.3f, 34f } };
			for (int i = 0; i < d.Length; i++)
			{
				float t = i / (float)Rate, v = 0f; if (kind == "horn") { float bend = 1f + 0.012f * Mathf.Sin(t * 30f) * Mathf.Clamp01(t - 0.6f) - 0.10f * Mathf.Exp(-t * 7f); foreach (float[] k in tones) v += k[1] * Mathf.Sin(2f * Mathf.PI * k[0] * bend * t); breath = breath * 0.85f + ((float)r.NextDouble() - 0.5f) * 0.12f; v = (v + breath) * Mathf.Clamp01(t * 6f) * Mathf.Clamp01((len - t) * 2.5f); }
				else foreach (float[] k in tones) v += k[1] * Mathf.Sin(2f * Mathf.PI * k[0] * t) * Mathf.Exp(-t * k[2]); d[i] = Mathf.Clamp(v * 0.8f, -1f, 1f);
			}
			var o = new System.IO.MemoryStream(); using (var w = new System.IO.BinaryWriter(o)) { Action<string> word = x => w.Write(System.Text.Encoding.ASCII.GetBytes(x)); word("RIFF"); w.Write(36 + d.Length * 2); word("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); word("data"); w.Write(d.Length * 2); foreach (float v in d) w.Write((short)(v * 32000f)); w.Flush(); return o.ToArray(); }
		}
	}

	/// <summary>A moon flare in the water: sinks to the ground and lights it up for three minutes. The same on every machine; not saved.</summary>
	public sealed class OreFlare : MonoBehaviour
	{
		public const float Lasts = 180f, Sinks = 1.6f; static readonly List<OreFlare> all = new List<OreFlare>(); public static IList<OreFlare> All { get { return all.AsReadOnly(); } }
		Vector3 push; float born; bool lies; Light lamp; Renderer look; MaterialPropertyBlock block; public Light Lamp { get { return lamp; } } public bool Lies { get { return lies; } }

		internal static OreFlare Throw(Vector3 from, Vector3 push)
		{
			var go = new GameObject("CI_MoonFlare"); go.transform.position = from; OreFlare f = go.AddComponent<OreFlare>(); f.push = push; f.born = Time.time; all.Add(f); while (all.Count > 12) { Destroy(all[0].gameObject); all.RemoveAt(0); } return f;
		}
		void OnDestroy() { all.Remove(this); }
		internal static void OnWorldShift(Vector3 shift) { foreach (OreFlare f in all) if (f != null) f.transform.position -= shift; }
		internal static void Tick() { for (int i = all.Count - 1; i >= 0; i--) { OreFlare f = all[i]; if (f == null) { all.RemoveAt(i); continue; } if (!LoadSceneManager.IsGameSceneLoaded || Time.time - f.born > Lasts) { all.RemoveAt(i); Destroy(f.gameObject); } } }

		void Update()
		{
			if (look == null) { MonsterLooks.Look l = MonsterLooks.Want("OreFlare", true); if (l.Ready && l.Mesh != null) { look = OreBlock.Hang(transform, l, null, 0, false); block = new MaterialPropertyBlock(); block.SetColor("_EmissionColor", Color.white * 1.8f); look.SetPropertyBlock(block); } }
			if (lamp == null) { var g = new GameObject("Light"); g.transform.SetParent(transform, false); g.transform.localPosition = Vector3.up * 0.5f; lamp = g.AddComponent<Light>(); lamp.type = LightType.Point; lamp.color = new Color(0.7f, 0.88f, 1f); lamp.range = 22f; lamp.shadows = LightShadows.None; lamp.bounceIntensity = 0f; }
			float left = Lasts - (Time.time - born); lamp.intensity = 2.2f * Mathf.Clamp01(left / 12f) * (0.94f + 0.06f * Mathf.Sin(Time.time * 7f)); if (lies) return;
			float dt = Mathf.Min(Time.deltaTime, 0.05f); bool wet = transform.position.y < 0f; if (wet) push = Vector3.MoveTowards(push, Vector3.down * Sinks, dt * 14f); else push += Physics.gravity * dt; Vector3 step = push * dt; RaycastHit hit;
			if (Physics.Raycast(transform.position, step.normalized, out hit, step.magnitude + 0.12f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Network_Player>() == null) { transform.position = hit.point + hit.normal * 0.08f; if (hit.normal.y > 0.35f || !wet) { if (wet) lies = true; else push = Vector3.Reflect(push, hit.normal) * 0.3f; } else push = Vector3.ProjectOnPlane(push, hit.normal); return; }
			transform.position += step; transform.Rotate(40f * dt, 65f * dt, 0f, Space.Self); if (transform.position.y < -400f) lies = true;
		}
	}

	/// <summary>A moon buoy on the water: rides the waves, shines at night, is picked up or gets a new moonstone.</summary>
	public sealed class OreBuoy : MonoBehaviour, IRaycastable
	{
		OreWorld.Buoy buoy; Light lamp; Renderer look; MaterialPropertyBlock block; float wait; public Light Lamp { get { return lamp; } } public bool Shown { get { return look != null; } }
		internal static OreBuoy Make(OreWorld.Buoy b)
		{
			var go = new GameObject("CI_MoonBuoy"); go.transform.position = b.At; OreBuoy o = go.AddComponent<OreBuoy>(); o.buoy = b; SphereCollider c = go.AddComponent<SphereCollider>(); c.radius = 0.45f; c.center = Vector3.up * 0.35f; c.isTrigger = false;
			try { GameObject h = CustomNote.InteractHolder(go); h.GetComponent<RaycastInteractable>().AddRaycastables(new IRaycastable[] { o }); } catch (Exception e) { RareOres.Warn("buoy: " + e.Message); } return o;
		}
		internal void Moved(Vector3 to) { transform.position = to; }
		void Update()
		{
			if (buoy == null) return; Camera cam = Camera.main; if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 700f * 700f) { if (lamp != null) lamp.enabled = false; return; }
			if (look == null) { MonsterLooks.Look l = MonsterLooks.Want("OreMoonBuoy", true); if (l.Ready && l.Mesh != null) { look = OreBlock.Hang(transform, l, null, 0, false); block = new MaterialPropertyBlock(); } }
			float t = Time.time + buoy.Id * 1.7f, y = OreHand.SeaAt(transform.position); transform.position = new Vector3(buoy.At.x, y, buoy.At.z); transform.rotation = Quaternion.Euler(6f * Mathf.Sin(t * 0.9f), 0f, 5f * Mathf.Sin(t * 1.1f + 1f)); bool lit = buoy.Left > 0f && NightDanger.IsNight; float g = buoy.Left <= 0f ? 0f : lit ? 1.6f : 0.3f;
			if (look != null) { block.SetColor("_EmissionColor", new Color(g, g, g)); look.SetPropertyBlock(block); } if (lit && lamp == null) { var o = new GameObject("Light"); o.transform.SetParent(transform, false); o.transform.localPosition = Vector3.up * 1.1f; lamp = o.AddComponent<Light>(); lamp.type = LightType.Point; lamp.color = new Color(0.72f, 0.86f, 1f); lamp.range = 14f; lamp.intensity = 1.8f; lamp.shadows = LightShadows.None; lamp.bounceIntensity = 0f; } if (lamp != null) lamp.enabled = lit;
		}
		void IRaycastable.OnIsRayed()
		{
			DisplayTextManager hints = CustomNote.Hints; Network_Player me = RAPI.GetLocalPlayer(); if (hints == null || me == null || buoy == null) return; bool feed = buoy.Left < 10f && me.Inventory.GetItemCount("DI_Moonstone") > 0; string says = "Moon buoy: " + (buoy.Left > 0f ? Mathf.CeilToInt(buoy.Left) + " nights left" : "needs a moonstone") + (feed ? "\nPut in a moonstone" : "\nPick up");
			hints.ShowText(says, CustomNote.InteractKey, 0, 0, true); if (!CustomNote.InteractPressed() || Time.time < wait) return; wait = Time.time + 0.6f; OreWorld.Ask(feed ? "buoyfeed" : "buoyup", (uint)buoy.Id);
		}
		void IRaycastable.OnRayEnter() { }
		void IRaycastable.OnRayExit() { DisplayTextManager hints = CustomNote.Hints; if (hints != null) hints.HideDisplayTexts(); }
	}
}
