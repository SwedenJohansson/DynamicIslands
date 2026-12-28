using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using HMLLibrary;
using RaftModLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The "Scare picture" area (user, 2026-12-24): invisible in a world; a player who walks in sees a horror picture over
	/// most of the screen for a second, with a scream of two seconds. Each machine watches its own player, so only that player sees and hears it - once per player and
	/// area, also after the world is loaded again (QuestRewards keeps it per world and player on their own computer). In the
	/// editor's Test it is ready again on every start.
	/// It can also be the scream alone (ScreamOnlyProp: the ghost rafts' has no picture).
	/// In the .island file it is a sound zone without a sound (NameInFile): a version of the mod that doesn't know it loads
	/// that and does nothing, where an unknown object would tell its players that something is missing.
	/// </summary>
	public class ScareZone : MonoBehaviour
	{
		/// <summary>Which picture (Pictures); every scare picture area has it, that is how the file tells it from a sound zone.</summary>
		public const string PictureProp = "scare.picture";
		/// <summary>"1": the picture's scream is heard, the picture itself isn't shown.</summary>
		public const string ScreamOnlyProp = "scare.screamonly";
		public const float DefaultRadius = 4f;

		/// <summary>The pictures: id (also the files scare\id.jpg and scare\id.wav) and the name builders see. Append only: islands hold the id.</summary>
		public static readonly KeyValuePair<string, string>[] Pictures =
		{
			new KeyValuePair<string, string>("mask", "Mask"),
			new KeyValuePair<string, string>("spirit", "Dark spirit"),
			new KeyValuePair<string, string>("demon", "Demon"),
			new KeyValuePair<string, string>("ghost", "Ghost"),
		};

		public string Picture = "mask";
		public bool ScreamOnly;
		public float Radius = DefaultRadius;
		/// <summary>Its place on its island in whole metres: the same area when the island's objects are numbered anew.</summary>
		string place = "";
		bool seen;
		float nextCheck, shownAt = -100f;

		/// <summary>Raised when this machine's player is shown the picture of an area (tests listen).</summary>
		public static event Action<ScareZone> Shown;

		#region The player's own switch

		/// <summary>This player wants scare pictures: Defaults... > Keys (this PC) > Scare pictures, on by default, kept in this PC's
		/// world_rules.txt. Off: no picture, no scream, and the area is not counted as seen, so it still comes when they switch it
		/// on later. Nothing of it is sent: the other players' are their own.</summary>
		public static bool Enabled
		{
			get { if (enabled == null) enabled = (WorldRules.ReadDefault(SettingName) ?? "on").Trim().ToLowerInvariant() != "off"; return enabled.Value; }
			set { enabled = value; WorldRules.SaveDefault(SettingName, value ? "on" : "off"); if (!value) { ScareScreen.Hide(); ScareScream.Stop(); } }
		}
		public const string SettingName = "scarepictures";
		static bool? enabled;
		/// <summary>Read from the file again (tests).</summary>
		internal static void ForgetSetting() { enabled = null; }

		#endregion

		#region Settings and the island file

		/// <summary>The picture's id; one this version doesn't have (a newer one, a typing mistake in a recipe) is the first.</summary>
		public static string PictureOf(IDictionary<string, string> p)
		{
			string id = ObjectProps.Get(p, PictureProp).Trim();
			foreach (KeyValuePair<string, string> k in Pictures) if (k.Key.Equals(id, StringComparison.OrdinalIgnoreCase)) return k.Key;
			return Pictures[0].Key;
		}

		public static string LabelOf(string id) { return Pictures.Where(k => k.Key == id).Select(k => k.Value).FirstOrDefault() ?? id; }

		public static bool ScreamOnlyOf(IDictionary<string, string> p) { return ObjectProps.GetBool(p, ScreamOnlyProp, false); }

		public static float RadiusOf(IDictionary<string, string> p) { return Mathf.Clamp(ObjectProps.GetFloat(p, ObjectProps.ZoneRadius, DefaultRadius), ObjectProps.MinZoneRadius, ObjectProps.MaxZoneRadius); }

		/// <summary>The object's name as written in the file (and counted in StableIds' check of the names).</summary>
		internal static string NameInFile(string name) { return name == ContentCatalog.ScareZoneName ? ContentCatalog.SoundZoneName : name; }

		/// <summary>Before saving: every scare picture area says so in its settings, or it would come back as a sound zone.</summary>
		internal static void BeforeSave(IslandFile f)
		{
			foreach (IslandObject o in f.Objects)
				if (o.Name == ContentCatalog.ScareZoneName && ObjectProps.Get(o.Props, PictureProp).Length == 0) o.Props = ObjectProps.With(o.Props, PictureProp, Pictures[0].Key);
		}

		/// <summary>After reading: the sound zones that are scare picture areas get their name back.</summary>
		internal static void AfterRead(IslandFile f)
		{
			foreach (IslandObject o in f.Objects)
				if (o.Name == ContentCatalog.SoundZoneName && ObjectProps.Get(o.Props, PictureProp).Length > 0) o.Name = ContentCatalog.ScareZoneName;
		}

		static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

		/// <summary>A picture, read from the mod once (null when it can't be: nothing is shown then).</summary>
		public static Texture2D TextureOf(string id)
		{
			Texture2D t;
			if (textures.TryGetValue(id, out t) && t != null) return t;
			t = null;
			try
			{
				byte[] data = RaftIslands.ModFile("scare/" + id + ".jpg");
				if (data != null)
				{
					t = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "CI_Scare_" + id, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
					if (!t.LoadImage(data)) { Destroy(t); t = null; }
				}
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Scare picture '" + id + "': " + e.Message); t = null; }
			if (t == null) Debug.LogWarning("[CUSTOM ISLANDS] Scare picture '" + id + "' could not be read from the mod: the area shows nothing");
			textures[id] = t;
			return t;
		}

		#endregion

		/// <summary>On a spawned island: position is its place in the island file.</summary>
		public void Configure(Vector3 position, IDictionary<string, string> p)
		{
			string asked = ObjectProps.Get(p, PictureProp).Trim();
			Picture = PictureOf(p);
			if (!asked.Equals(Picture, StringComparison.OrdinalIgnoreCase)) Debug.LogWarning("[CUSTOM ISLANDS] Scare picture '" + asked + "' is not one of this version's: " + Picture + " is shown");
			Radius = RadiusOf(p);
			ScreamOnly = ScreamOnlyOf(p);
			place = string.Join(",", new[] { position.x, position.y, position.z }.Select(v => Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture)).ToArray());
			if (!ScreamOnly) TextureOf(Picture); // (read now: read as the player walks in, it held the game up just before the fright)
			ScareScream.Load(Picture);
		}

		/// <summary>The name its "seen" is kept under: the island (IslandRename and the island's other copies: StoryBook.PageIsland), the place and the picture.</summary>
		public string Key { get { return StoryBook.PageIsland(ContentState.EntryOf(transform)) + QuestRewards.ScareMark + place + "," + Picture; } }

		void Update()
		{
			if (seen || Time.time < nextCheck || !Enabled) return;
			nextCheck = Time.time + 0.1f; // (a player runs through a small one in under half a second)
			Network_Player player = null;
			try { player = RAPI.GetLocalPlayer(); } catch { }
			if (player == null || (player.transform.position - transform.position).sqrMagnitude > Radius * Radius) return;
			bool test = IslandTest.Testing;
			if (!test && QuestRewards.HasSeen(Key)) { seen = true; return; }
			// (dead, in a menu, reading, or another one on screen: it waits, and comes while the player is still inside)
			if (ScareScreen.Showing || !ScareScreen.Clear(player)) return;
			if (ScreamOnly) { if (ScareScream.Playing) return; ScareScream.Play(Picture); }
			else if (!ScareScreen.Show(Picture)) return;
			seen = true;
			shownAt = Time.realtimeSinceStartup;
			if (!test) QuestRewards.MarkSeen(Key);
			Debug.Log("[CUSTOM ISLANDS] " + (ScreamOnly ? "Scream '" + Picture + "' played" : "Scare picture '" + Picture + "' shown") + " to this player" + (test ? " (test)" : ""));
			if (Shown != null) try { Shown(this); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Scare picture listener: " + e.Message); }
		}

		/// <summary>The world was left, or Test ended, right after the fright: the scream does not go on into the menu.</summary>
		void OnDestroy() { if (Time.realtimeSinceStartup - shownAt < 3f) ScareScream.Stop(); }
	}

	/// <summary>
	/// The scream that comes with a picture, two seconds, so it goes on for a second after the picture: a sound of our own
	/// (scare\id.wav, made by content/scare/make_screams.py), only on this machine. It is played into Raft's main bus, as
	/// loud as Raft's Master and SFX sliders say: whatever silences Raft silences it.
	/// </summary>
	public static class ScareScream
	{
		/// <summary>So loud that a scream is like a bear's roar 2 m away. Measured 12-25 through Raft's own mixer, sliders at full:
		/// screams peak -10 dB, loudest moment -11 to -13 LUFS; bear roar -2 dB, -13; shark bite 0 dB, -10; exploding door 0 dB, -7.</summary>
		const float Loudness = 0.5f;
		static readonly Dictionary<string, FMOD.Sound> sounds = new Dictionary<string, FMOD.Sound>();
		static FMOD.Channel channel;
		static bool started, held;

		/// <summary>The last scream started (tests).</summary>
		public static string LastScream { get; private set; }
		public static FMOD.Channel Channel { get { return channel; } }
		public static bool Playing { get { bool on; return started && channel.isPlaying(out on) == FMOD.RESULT.OK && on; } }

		/// <summary>0..1: Raft's Master slider times its SFX slider.</summary>
		public static float Volume { get { return Slider("vca:/master") * Slider("vca:/sfx"); } }

		static float Slider(string name)
		{
			try { float v; return FMODUnity.RuntimeManager.GetVCA(name).getVolume(out v) == FMOD.RESULT.OK ? Mathf.Clamp01(v) : 1f; }
			catch (Exception) { return 1f; }
		}

		/// <summary>Reads a scream from the mod, once; false when it can't be (the picture comes without one).</summary>
		internal static bool Load(string id)
		{
			FMOD.Sound s;
			if (sounds.TryGetValue(id, out s)) return s.hasHandle();
			s = default(FMOD.Sound);
			string wrong = "not in the mod";
			try
			{
				byte[] data = RaftIslands.ModFile("scare/" + id + ".wav");
				if (data != null)
				{
					var info = new FMOD.CREATESOUNDEXINFO { cbsize = Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)), length = (uint)data.Length };
					FMOD.RESULT r = FMODUnity.RuntimeManager.CoreSystem.createSound(data, FMOD.MODE.OPENMEMORY | FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, ref info, out s);
					wrong = r.ToString();
					if (r != FMOD.RESULT.OK) s = default(FMOD.Sound);
				}
				MainGroup();
			}
			catch (Exception e) { wrong = e.Message; }
			if (!s.hasHandle()) Debug.LogWarning("[CUSTOM ISLANDS] The scream of scare picture '" + id + "' could not be read (" + wrong + "): it comes without one");
			sounds[id] = s;
			return s.hasHandle();
		}

		/// <summary>Seconds a scream lasts, 0 when there is none (tests).</summary>
		public static float LengthOf(string id)
		{
			uint ms;
			return Load(id) && sounds[id].getLength(out ms, FMOD.TIMEUNIT.MS) == FMOD.RESULT.OK ? ms / 1000f : 0f;
		}

		/// <summary>Raft's main bus, where our own sound goes in; without a handle when Raft has none to give.</summary>
		public static FMOD.ChannelGroup MainGroup()
		{
			FMOD.ChannelGroup g = default(FMOD.ChannelGroup);
			FMOD.Studio.Bus bus = FMODUnity.RuntimeManager.GetBus("bus:/");
			if (!held) { bus.lockChannelGroup(); FMODUnity.RuntimeManager.StudioSystem.flushCommands(); held = true; }
			if (bus.getChannelGroup(out g) != FMOD.RESULT.OK) g = default(FMOD.ChannelGroup);
			return g;
		}

		public static void Play(string id)
		{
			Stop();
			if (!Load(id)) return;
			try
			{
				FMOD.ChannelGroup into = MainGroup();
				if (!into.hasHandle()) { Debug.LogWarning("[CUSTOM ISLANDS] Scare picture: no way into Raft's sound, no scream"); return; }
				FMOD.RESULT r = FMODUnity.RuntimeManager.CoreSystem.playSound(sounds[id], into, true, out channel);
				if (r != FMOD.RESULT.OK) { Debug.LogWarning("[CUSTOM ISLANDS] Scare picture: the scream did not start (" + r + ")"); return; }
				channel.setVolume(Loudness * Volume);
				channel.setPaused(false);
				started = true;
				LastScream = id;
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Scare picture: the scream did not start (" + e.Message + ")"); }
		}

		public static void Stop()
		{
			if (Playing) channel.stop();
			started = false;
		}
	}

	/// <summary>
	/// The picture on the screen: over 80 % of the game and its bars, under every window, for a second. It takes no clicks or keys,
	/// and goes at once when the player dies, opens a menu or leaves the world. One quick rise and one fall, no flashing.
	/// </summary>
	public class ScareScreen : MonoBehaviour
	{
		public const float Seconds = 1f;
		/// <summary>How much of the screen the picture covers (user, 2026-12-24).</summary>
		public const float Share = 0.8f;
		/// <summary>Its edge fades out over this part of the screen's height.</summary>
		const float SoftEdge = 0.05f;
		const float RiseSeconds = 0.06f, FallSeconds = 0.25f, LongestSeconds = 3f;
		/// <summary>Over the minimap (480), under the journal (490), notes (500) and the rest of the mod's windows.</summary>
		const int SortingOrder = 485;

		static ScareScreen instance;
		CanvasGroup group;
		RectMask2D frame;
		RawImage picture;
		float shownFor, startedAt;

		public static bool Showing { get { return instance != null && instance.gameObject.activeSelf; } }
		/// <summary>The last picture and how long it was on screen, real seconds (tests).</summary>
		public static string LastPicture { get; private set; }
		public static float LastSeconds { get; private set; }
		/// <summary>The part of the screen the picture's frame covers, measured to the middle of its soft edge (tests).</summary>
		public static float Covers
		{
			get
			{
				if (instance == null) return 0f;
				Vector2 all = ((RectTransform)instance.transform).rect.size, own = instance.frame.rectTransform.rect.size - instance.frame.softness;
				return own.x * own.y / (all.x * all.y);
			}
		}

		/// <summary>Nothing is in the way of a picture: in a world, alive, no menu, page or cutscene open.</summary>
		public static bool Clear(Network_Player player)
		{
			try
			{
				if (!LoadSceneManager.IsGameSceneLoaded || player == null) return false;
				if ((player.PlayerScript != null && player.PlayerScript.IsDead) || (player.Stats != null && (player.Stats.IsDead || (player.Stats.stat_health != null && player.Stats.stat_health.Value <= 0f)))) return false;
				return !ModKeys.PauseOpen() && !ModKeys.RaftMenuOpen() && !ModKeys.ModOverlayOpen() && ModCursor.Holders == 0;
			}
			catch (Exception) { return false; }
		}

		/// <summary>Shows a picture, with its scream; false when it can't be read (or one is on screen already).</summary>
		public static bool Show(string id)
		{
			if (Showing) return false;
			Texture2D t = ScareZone.TextureOf(id);
			if (t == null) return true; // (nothing to show, now or later: the area is done)
			if (instance == null) Create();
			instance.picture.texture = t;
			instance.shownFor = 0f;
			instance.startedAt = Time.realtimeSinceStartup;
			LastPicture = id;
			LastSeconds = 0f;
			instance.gameObject.SetActive(true);
			instance.Draw();
			ScareScream.Play(id);
			return true;
		}

		/// <summary>Takes it off the screen now.</summary>
		public static void Hide()
		{
			if (!Showing) return;
			LastSeconds = Time.realtimeSinceStartup - instance.startedAt;
			instance.gameObject.SetActive(false);
		}

		static void Create()
		{
			Canvas canvas = UIKit.CreateCanvas("CustomIslands_Scare", SortingOrder);
			// (it never takes a click: no raycaster, and nothing in it is a target)
			GraphicRaycaster caster = canvas.GetComponent<GraphicRaycaster>();
			if (caster != null) { caster.enabled = false; Destroy(caster); }
			canvas.gameObject.SetActive(false);
			instance = canvas.gameObject.AddComponent<ScareScreen>();
			instance.group = canvas.gameObject.AddComponent<CanvasGroup>();
			instance.group.interactable = instance.group.blocksRaycasts = false;
			RectTransform f = UIKit.Rect("Frame", canvas.transform);
			f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 0.5f);
			f.anchoredPosition = Vector2.zero;
			instance.frame = f.gameObject.AddComponent<RectMask2D>();
			Image black = UIKit.Rect("Black", f).gameObject.AddComponent<Image>();
			black.color = Color.black;
			black.raycastTarget = false;
			UIKit.Stretch(black.rectTransform);
			RectTransform r = UIKit.Rect("Picture", f);
			r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
			r.anchoredPosition = Vector2.zero;
			instance.picture = r.gameObject.AddComponent<RawImage>();
			instance.picture.raycastTarget = false;
		}

		void Update()
		{
			Network_Player player = null;
			try { player = RAPI.GetLocalPlayer(); } catch { }
			// (a hitch counts as a tenth of a second at most, or the picture was gone before it was seen; never over 3 s)
			shownFor += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
			if (shownFor >= Seconds || Time.realtimeSinceStartup - startedAt > LongestSeconds || !Clear(player)) { Hide(); return; }
			Draw();
		}

		/// <summary>The frame has the screen's own shape. The picture is fitted to its height, and the picture's edges are black:
		/// a wide screen has black at the sides, a narrow one cuts only that black off. It comes a little nearer while it is there.</summary>
		void Draw()
		{
			group.alpha = Mathf.Clamp01(shownFor <= 0f ? 0.5f : shownFor / RiseSeconds) * Mathf.Clamp01((Seconds - shownFor) / FallSeconds);
			Vector2 screen = ((RectTransform)transform).rect.size, size = screen * Mathf.Sqrt(Share);
			int soft = Mathf.RoundToInt(screen.y * SoftEdge);
			frame.softness = new Vector2Int(soft, soft);
			frame.rectTransform.sizeDelta = size + new Vector2(soft, soft); // (the edge fades inwards: half of it counts)
			float nearer = 1f + 0.14f * (1f - Mathf.Pow(1f - shownFor / Seconds, 3f));
			Texture t = picture.texture;
			picture.rectTransform.sizeDelta = new Vector2(size.y * t.width / t.height, size.y) * nearer;
		}
	}
}
