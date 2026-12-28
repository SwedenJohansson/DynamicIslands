using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DynamicIslands.Editor;
using ICSharpCode.SharpZipLib.Zip.Compression.Streams;
using RaftModLoader;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicIslands
{
	/// <summary>
	/// The Scare picture area (ScareZone). CIScareEditor: found in the object list, placed, set up, undone, saved (as a sound
	/// zone, for older versions) and opened again; nothing full screen in the editor. CIScareWorld (host): four areas, each
	/// picture seen on walking in, for a second, once; no key or click taken; gone at once for a menu or a death. It leaves
	/// the island in the world: CISave, CIMainMenu, CILoadWorld and then CIScareAgain, which must see none of the four
	/// again but does see a fifth. CIScareTest (editor): the editor's Test shows it, and again on the next Test.
	/// </summary>
	public static partial class DevTests
	{
		const string ScareIsland = "ciscare";
		static readonly Vector3 ScareCentre = new Vector3(100f, 31f, 100f);

		/// <summary>Where the areas stand on the flat test island: the four pictures in turn, then the one kept for after a reload.</summary>
		static readonly Vector3[] ScareAt = { new Vector3(-24f, 0f, 0f), new Vector3(-8f, 0f, 0f), new Vector3(8f, 0f, 0f), new Vector3(24f, 0f, 0f), new Vector3(0f, 0f, 24f) };

		/// <summary>The object names as they stand in an island file (what an older version of the mod reads).</summary>
		static List<string> ScareNamesInFile(string path)
		{
			using (FileStream file = File.OpenRead(path))
			{
				file.Seek(8, SeekOrigin.Begin);
				using (var inflate = new InflaterInputStream(file))
				using (var m = new MemoryStream())
				{
					var buffer = new byte[65536];
					int n;
					while ((n = inflate.Read(buffer, 0, buffer.Length)) > 0) m.Write(buffer, 0, n);
					return Regex.Matches(Encoding.GetEncoding(28591).GetString(m.ToArray()), "Zone_[A-Za-z]+").Cast<Match>().Select(x => x.Value).ToList();
				}
			}
		}

		[ConsoleCommand(name: "CIScareEditor", docs: "Dev, editor: the Scare picture area is in the object list, is placed, takes each picture and a size, undo, save (a sound zone for older versions) and open again; no picture fills the editor's screen")]
		public static void ScareEditorCommand(string[] args) { StartTest(ScareEditorRoutine()); }

		static IEnumerator ScareEditorRoutine()
		{
			yield return WaitForEditor(false);
			bool ok = true;
			EditorUI.SetTab(TAB.ObjectPlace);
			Check(ref ok, PlaceableCatalog.Get(ContentCatalog.ScareZoneName) != null && ContentCatalog.Hint(ContentCatalog.ScareZoneName) != null, "scare: in the object list as '" + PlaceableCatalog.DisplayName(ContentCatalog.ScareZoneName) + "'");
			foreach (KeyValuePair<string, string> k in ScareZone.Pictures)
			{
				Texture2D t = ScareZone.TextureOf(k.Key);
				Check(ref ok, t != null && t.width * 9 == t.height * 16, "scare: the picture '" + k.Value + "' ships with the mod, 16:9 (" + (t != null ? t.width + "x" + t.height : "none") + ")");
			}
			Transform placed = GameObject.Find("PlacedObjects").transform;
			foreach (Transform child in placed) UnityEngine.Object.Destroy(child.gameObject);
			yield return null;
			Vector3 c0 = terraineditor.terrain.transform.position + new Vector3(500f, DynamicIslands.EditorWaterLevel + 1f, 500f);
			EditorGameObject zone = PlaceForTest(ContentCatalog.ScareZoneName, c0, placed), sound = PlaceForTest(ContentCatalog.SoundZoneName, c0 + new Vector3(40f, 0f, 0f), placed);
			if (zone == null || sound == null) { Fail("scare editor: could not place it"); yield break; }
			PropsCommand.Change(zone, ObjectProps.Defaults(ContentCatalog.ScareZoneName));
			Check(ref ok, ScareZone.PictureOf(zone.Props) == "mask" && ScareZone.RadiusOf(zone.Props) == ScareZone.DefaultRadius, "scare: placed, it is a mask, 4 m");
			TransformGizmoSelect(zone.transform);
			yield return null; yield return null;
			foreach (KeyValuePair<string, string> k in ScareZone.Pictures)
			{
				Button b = Resources.FindObjectsOfTypeAll<Button>().FirstOrDefault(x => x.gameObject.activeInHierarchy && x.transform.parent != null && x.transform.parent.name == "Pictures" && UIKit.LabelOf(x) != null && UIKit.LabelOf(x).text == k.Value);
				bool found = b != null; // (the click builds the panel anew: this button is gone after it)
				if (found) b.onClick.Invoke();
				yield return new WaitForSecondsRealtime(0.3f);
				RawImage small = Resources.FindObjectsOfTypeAll<RawImage>().FirstOrDefault(x => x.gameObject.activeInHierarchy && x.name == "ScarePicture");
				Check(ref ok, found && ScareZone.PictureOf(zone.Props) == k.Key && small != null && small.texture == ScareZone.TextureOf(k.Key), "scare: the button '" + k.Value + "' sets it and shows it small (" + (!found ? "no button" : ScareZone.PictureOf(zone.Props)) + ", " + (small == null ? "no picture" : small.texture == null ? "empty" : small.texture.name) + ")");
			}
			CommandUndoRedo.UndoRedoManager.Undo();
			yield return null; yield return null;
			Check(ref ok, ScareZone.PictureOf(zone.Props) == "demon", "scare: undo goes back one picture");
			foreach (string label in new[] { "Scream only", "Picture and scream", "Scream only" })
			{
				Button b = Resources.FindObjectsOfTypeAll<Button>().FirstOrDefault(x => x.gameObject.activeInHierarchy && x.transform.parent != null && x.transform.parent.name == "What" && UIKit.LabelOf(x) != null && UIKit.LabelOf(x).text == label);
				bool found = b != null;
				if (found) b.onClick.Invoke();
				yield return new WaitForSecondsRealtime(0.3f);
				Check(ref ok, found && ScareZone.ScreamOnlyOf(zone.Props) == (label == "Scream only") && ScareZone.PictureOf(zone.Props) == "demon", "scare: the button '" + label + "' sets that, the picture stays chosen");
			}
			PropsCommand.Change(zone, ObjectProps.With(zone.Props, ObjectProps.ZoneRadius, "7"));
			yield return null; yield return null;
			Transform sphere = zone.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == ContentCatalog.MarkerOnly && t.GetComponent<TextMesh>() == null);
			Check(ref ok, sphere != null && Mathf.Abs(sphere.localScale.x - 14f) < 0.01f, "scare: the sphere shows its size");
			Camera cam = Camera.main;
			cam.transform.position = c0 + new Vector3(0f, 4f, -16f);
			cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
			yield return new WaitForSecondsRealtime(0.3f);
			Screenshot(new[] { "scare_editor" });
			yield return new WaitForSecondsRealtime(0.5f);
			cam.transform.position = c0;
			yield return new WaitForSecondsRealtime(1f);
			Check(ref ok, !ScareScreen.Showing && UnityEngine.Object.FindObjectOfType<ScareZone>() == null, "scare: inside it in the editor nothing fills the screen");
			DynamicIslands.EditorGizmoHandler.ClearTargets(false);

			bool saved = DynamicIslands.SaveIsland(ScareIsland + "-ed");
			string path = IslandSpawner.PathFor(ScareIsland + "-ed");
			List<string> names = saved ? ScareNamesInFile(path) : new List<string>();
			Check(ref ok, names.Count(n => n == ContentCatalog.SoundZoneName) == 2 && !names.Contains(ContentCatalog.ScareZoneName), "scare: in the file it is a sound zone, which older versions know (" + string.Join(", ", names.ToArray()) + ")");
			foreach (Transform child in placed) UnityEngine.Object.Destroy(child.gameObject);
			yield return null;
			DynamicIslands.LoadIsland(ScareIsland + "-ed");
			yield return new WaitForSecondsRealtime(1f);
			List<EditorGameObject> back = placed.GetComponentsInChildren<EditorGameObject>().ToList();
			EditorGameObject z2 = back.FirstOrDefault(e => e.GameObjectName == ContentCatalog.ScareZoneName);
			Check(ref ok, z2 != null && ScareZone.PictureOf(z2.Props) == "demon" && ScareZone.RadiusOf(z2.Props) == 7f && ScareZone.ScreamOnlyOf(z2.Props), "scare: opened again it is the demon, 7 m, its scream only");
			Check(ref ok, back.Count(e => e.GameObjectName == ContentCatalog.SoundZoneName) == 1, "scare: the real sound zone is still one");
			try { File.Delete(path); } catch { }
			if (ok) Log("PASS: scare picture in the editor"); else Fail("scare picture in the editor");
		}

		static IslandFile ScareFile(bool onlyOne)
		{
			IslandFile f = SmallFile(ScareIsland, false);
			for (int i = 0; i < ScareAt.Length; i++)
				if (!onlyOne || i == 0)
					f.Objects.Add(new IslandObject { Name = ContentCatalog.ScareZoneName, Position = ScareCentre + (onlyOne ? Vector3.zero : ScareAt[i]), Props = P(ScareZone.PictureProp, ScareZone.Pictures[i % ScareZone.Pictures.Length].Key, ObjectProps.ZoneRadius, "3") });
			return f;
		}

		/// <summary>The player put at a place, then a picture waited for; the result: the picture, or null after wait seconds without one.</summary>
		static string scareCame;
		static IEnumerator ScareWalk(Vector3 to, float wait)
		{
			scareCame = null;
			Network_Player player = RAPI.GetLocalPlayer();
			PlayerMove.To(player, to);
			for (float end = Time.realtimeSinceStartup + wait; Time.realtimeSinceStartup < end;)
			{
				if (ScareScreen.Showing) { scareCame = ScareScreen.LastPicture; yield break; }
				yield return null;
			}
		}

		/// <summary>The loudest channel at a metered point of the sound engine right now, 0..1.</summary>
		static float ScarePeak(FMOD.DSP at)
		{
			FMOD.DSP_METERING_INFO m;
			if (at.getMeteringInfo(IntPtr.Zero, out m) != FMOD.RESULT.OK || m.peaklevel == null) return 0f;
			float top = 0f;
			for (int i = 0; i < m.numchannels && i < m.peaklevel.Length; i++) top = Mathf.Max(top, m.peaklevel[i]);
			return top;
		}

		static IEnumerator ScareGone(float max = 4f)
		{
			for (float end = Time.realtimeSinceStartup + max; ScareScreen.Showing && Time.realtimeSinceStartup < end;) yield return null;
		}

		/// <summary>The island with the five areas, brought beside the raft by the host; the result: scareEntry.</summary>
		static IslandWorldState.Entry scareEntry;
		static IEnumerator ScareBring(Vector3 raft)
		{
			QuestRewards.ForgetIsland(ScareIsland);
			ScareFile(false).Save(IslandSpawner.PathFor(ScareIsland));
			IslandCache.Forget();
			Vector3 pos = raft + Vector3.forward * 260f; pos.y = 0f;
			int before = IslandWorldState.Islands.Count;
			yield return DynamicIslands.instance.SpawnIslandFile(ScareIsland, pos, true);
			scareEntry = IslandWorldState.Islands.Skip(before).FirstOrDefault();
		}

		[ConsoleCommand(name: "CIScareWorld", docs: "Dev, in a world (host): an island with five Scare picture areas - each of the four pictures comes on walking in, for a second over 80 % of the screen with its own scream of two seconds, once, takes no input, follows Raft's volume, and goes at once for a menu or a death. The island stays for CIScareAgain (after CISave, CIMainMenu, CILoadWorld)")]
		public static void ScareWorldCommand(string[] args) { StartTest(ScareWorldRoutine()); }

		static IEnumerator ScareWorldRoutine()
		{
			Vector3? raftPos = CustomIslandSpawner.RaftPosition;
			if (!raftPos.HasValue || !Raft_Network.IsHost || DynamicIslands.InEditor()) { Fail("scare world: in a world, as the host"); yield break; }
			yield return EnsureAlive();
			bool ok = true;
			yield return ScareBring(raftPos.Value);
			IslandWorldState.Entry e = scareEntry;
			if (e == null || e.Root == null) { Fail("scare world: the island did not spawn"); yield break; }
			ScareZone[] zones = e.Root.GetComponentsInChildren<ScareZone>(true);
			Check(ref ok, zones.Length == 5 && zones.All(z => z.Radius == 3f) && zones.All(z => z.GetComponentsInChildren<Renderer>(true).Length == 0), "scare: five areas on the island, nothing to see of them");
			if (zones.Length != 5) { Fail("scare picture in a world"); yield break; }
			Network_Player player = RAPI.GetLocalPlayer();
			Vector3 off = zones[4].transform.position + new Vector3(0f, 0f, -14f); // (between them: in none)

			yield return ScareWalk(off, 2f);
			Check(ref ok, scareCame == null, "scare: outside the areas nothing comes");
			// The player's own switch off: nothing comes, and the area is not counted as seen (the loop below starts with the same one)
			bool wanted = ScareZone.Enabled;
			ScareZone.Enabled = false;
			yield return ScareWalk(zones[0].transform.position, 2.5f);
			Check(ref ok, scareCame == null && !ScareScreen.Showing && !ScareScream.Playing, "scare: switched off by the player, no picture and no scream");
			Check(ref ok, !QuestRewards.HasSeen(zones[0].Key), "scare: switched off, the area is not counted as seen");
			yield return ScareWalk(off, 0.6f);
			ScareZone.Enabled = true;
			if (!wanted) Log("scare: this PC had the scare pictures switched off; they are on for the test and stay on");
			for (int i = 0; i < 4; i++)
			{
				MonoBehaviour[] control = { player.GetComponentInChildren<PersonController>(true), player.GetComponentInChildren<MouseLook>(true) };
				bool[] on = control.Select(c => c != null && c.enabled).ToArray();
				CursorLockMode mouse = Cursor.lockState;
				MenuType menu = CanvasHelper.ActiveMenu;
				yield return ScareWalk(zones[i].transform.position, 5f);
				Check(ref ok, scareCame == ScareZone.Pictures[i].Key, "scare: walking in shows the " + ScareZone.Pictures[i].Value + " (" + (scareCame ?? "nothing") + ")");
				string scream = ScareZone.Pictures[i].Key;
				Check(ref ok, ScareScream.Playing && ScareScream.LastScream == scream && Mathf.Abs(ScareScream.LengthOf(scream) - 2f) < 0.05f, "scare: its own scream comes with it (" + (ScareScream.Playing ? ScareScream.LastScream : "none") + ", " + ScareScream.LengthOf(scream).ToString("F2") + " s)");
				Check(ref ok, Mathf.Abs(ScareScreen.Covers - 0.8f) < 0.01f, "scare: it covers " + (ScareScreen.Covers * 100f).ToString("F0") + " % of the screen");
				yield return new WaitForSecondsRealtime(0.2f);
				bool free = control.Select(c => c != null && c.enabled).SequenceEqual(on) && Cursor.lockState == mouse && CanvasHelper.ActiveMenu == menu;
				GameObject screen = GameObject.Find("CustomIslands_Scare");
				free &= screen != null && screen.GetComponent<GraphicRaycaster>() == null && screen.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget);
				Check(ref ok, free, "scare: while it shows the player moves and looks, no click is taken");
				Screenshot(new[] { "scare_" + ScareZone.Pictures[i].Key });
				yield return ScareGone();
				Check(ref ok, !ScareScreen.Showing && ScareScreen.LastSeconds > 0.85f && ScareScreen.LastSeconds < 2f, "scare: gone after " + ScareScreen.LastSeconds.ToString("F2") + " s (a screenshot was taken in it)");
				yield return ScareWalk(zones[i].transform.position, 1.5f);
				Check(ref ok, scareCame == null && !ScareScream.Playing, "scare: staying inside, not again, and the scream is over");
				yield return ScareWalk(off, 0.6f);
				yield return ScareWalk(zones[i].transform.position, 2f);
				Check(ref ok, scareCame == null, "scare: out and in again, not again");
				yield return ScareWalk(off, 0.6f);
			}

			// The times, with nothing else going on, and what comes out of the loudspeakers: a scream, but nothing at all while Raft is muted
			bool muted;
			FMOD.ChannelGroup everything;
			FMODUnity.RuntimeManager.GetBus("bus:/").getMute(out muted);
			FMODUnity.RuntimeManager.CoreSystem.getMasterChannelGroup(out everything);
			FMOD.DSP own = default(FMOD.DSP), all = default(FMOD.DSP);
			everything.getDSP(FMOD.CHANNELCONTROL_DSP_INDEX.HEAD, out all);
			all.setMeteringEnabled(false, true);
			ScareScreen.Show("mask");
			float began = Time.realtimeSinceStartup, loudest = 0f, output = 0f;
			ScareScream.Channel.getDSP(FMOD.CHANNELCONTROL_DSP_INDEX.HEAD, out own);
			own.setMeteringEnabled(false, true);
			bool after = false;
			while (ScareScream.Playing && Time.realtimeSinceStartup - began < 5f)
			{
				loudest = Mathf.Max(loudest, ScarePeak(own));
				output = Mathf.Max(output, ScarePeak(all));
				after |= !ScareScreen.Showing;
				yield return null;
			}
			float lasted = Time.realtimeSinceStartup - began;
			Check(ref ok, ScareScreen.LastSeconds > 0.9f && ScareScreen.LastSeconds < 1.25f, "scare: on the screen for " + ScareScreen.LastSeconds.ToString("F2") + " s");
			Check(ref ok, after && lasted > 1.8f && lasted < 2.3f, "scare: the scream lasts " + lasted.ToString("F2") + " s, on after the picture");
			Check(ref ok, ScareScream.Volume <= 0f || loudest > 0.02f, "scare: the scream has sound in it (peak " + loudest.ToString("F3") + " at volume " + ScareScream.Volume.ToString("F2") + ")");
			Check(ref ok, muted ? output < 0.0001f : output > 0f, "scare: " + (muted ? "Raft is muted and nothing comes out" : "it comes out of Raft") + " (peak " + output.ToString("F4") + ")");

			// Raft's own Master slider: at nothing the scream is silent too, and its share is not counted twice
			FMOD.Studio.VCA master = FMODUnity.RuntimeManager.GetVCA("vca:/master");
			float masterWas, full, half;
			master.getVolume(out masterWas);
			try
			{
				master.setVolume(1f);
				for (int i = 0; i < 5; i++) yield return null;
				ScareScream.MainGroup().getVolume(out full);
				master.setVolume(0.5f);
				for (int i = 0; i < 5; i++) yield return null;
				ScareScream.MainGroup().getVolume(out half);
				Log("scare: Raft's main bus at Master 100 % / 50 %: " + full.ToString("F2") + " / " + half.ToString("F2") + ", the scream's own volume at 50 %: " + ScareScream.Volume.ToString("F2"));
				master.setVolume(0f);
				for (int i = 0; i < 5; i++) yield return null;
				ScareScream.Play("demon");
				float volume;
				ScareScream.Channel.getVolume(out volume);
				Check(ref ok, ScareScream.Volume == 0f && volume == 0f, "scare: with Raft's Master slider at nothing the scream is silent");
				ScareScream.Stop();
				Check(ref ok, !ScareScream.Playing, "scare: the scream can be stopped");
			}
			finally { master.setVolume(masterWas); }

			// Raft's Esc menu takes it off, and an area waits while it is open
			PauseMenu pause = UnityEngine.Object.FindObjectOfType<PauseMenu>();
			CanvasHelper ch = ComponentManager<CanvasHelper>.Value;
			if (pause == null || ch == null) Check(ref ok, false, "scare: Raft's pause menu found");
			else
			{
				MenuType was = CanvasHelper.ActiveMenu;
				ScareScreen.Show("ghost");
				yield return new WaitForSecondsRealtime(0.15f);
				CallPrivate(pause, "Pause");
				yield return null; yield return null; yield return null;
				Check(ref ok, ModKeys.PauseOpen() && !ScareScreen.Showing && ScareScreen.LastSeconds < 0.8f, "scare: the Esc menu takes it off at once (" + ScareScreen.LastSeconds.ToString("F2") + " s)");
				ch.CloseMenu(MenuType.PauseMenu);
				yield return new WaitForSecondsRealtime(0.6f);
				CanvasHelper.ActiveMenu = was;
			}

			// Dying takes it off
			ScareScreen.Show("demon");
			yield return new WaitForSecondsRealtime(0.15f);
			player.Stats.stat_health.Value = 0f;
			yield return null; yield return null; yield return null;
			Check(ref ok, !ScareScreen.Showing && ScareScreen.LastSeconds < 0.8f, "scare: a death takes it off at once (" + ScareScreen.LastSeconds.ToString("F2") + " s)");
			yield return new WaitForSecondsRealtime(1f);
			yield return EnsureAlive();
			yield return ScareWalk(off, 0.6f);
			if (ok) Log("PASS: scare picture in a world (the island stays: CISave, CIMainMenu, CILoadWorld, CIScareAgain)"); else Fail("scare picture in a world");
		}

		[ConsoleCommand(name: "CIScareAgain", docs: "Dev, in a world (host) loaded again after CIScareWorld: the four areas seen before show nothing, the fifth does; then the island is taken away")]
		public static void ScareAgainCommand(string[] args) { StartTest(ScareAgainRoutine()); }

		static IEnumerator ScareAgainRoutine()
		{
			bool ok = true;
			IslandWorldState.Entry e = IslandWorldState.Islands.LastOrDefault(x => x.HostName == ScareIsland);
			if (e == null) { Fail("scare again: run CIScareWorld, CISave, CIMainMenu and CILoadWorld first"); yield break; }
			yield return EnsureAlive();
			Vector3 near = e.Position + Vector3.up * 14f;
			if (e.Root == null) PlayerMove.To(RAPI.GetLocalPlayer(), near);
			for (float end = Time.realtimeSinceStartup + 40f; e.Root == null && Time.realtimeSinceStartup < end;) yield return null;
			if (e.Root == null) { Fail("scare again: the island did not load"); yield break; }
			yield return new WaitForSecondsRealtime(1f);
			ScareZone[] zones = e.Root.GetComponentsInChildren<ScareZone>(true);
			Check(ref ok, zones.Length == 5, "scare again: the five areas are back");
			for (int i = 0; i < Mathf.Min(4, zones.Length); i++)
			{
				yield return ScareWalk(zones[i].transform.position, 2f);
				Check(ref ok, scareCame == null, "scare again: the " + ScareZone.Pictures[i].Value + " seen before the reload does not come again");
			}
			if (zones.Length == 5)
			{
				yield return ScareWalk(zones[4].transform.position, 5f);
				Check(ref ok, scareCame == "mask", "scare again: the area not walked into before the reload does show (" + (scareCame ?? "nothing") + ")");
				yield return ScareGone();
			}
			PlayerMove.To(RAPI.GetLocalPlayer(), CustomIslandSpawner.RaftPosition.Value + Vector3.up * 3f);
			IslandWorldState.RemoveIds(new[] { e.Id }, true);
			QuestRewards.ForgetIsland(ScareIsland);
			try { File.Delete(IslandSpawner.PathFor(ScareIsland)); } catch { }
			if (ok) Log("PASS: scare picture after a reload"); else Fail("scare picture after a reload");
		}

		[ConsoleCommand(name: "CIScareMp", docs: "Dev, two players in a 'CI ...' world: bring (host: the island with the five areas) | set on|off (either: this game's own Scare pictures switch) | in <1-5> (either: walks into that area) | by <1-5> [seconds] (either: stands two metres outside it and looks for that long) | end (host: the island away). in and by write SCAREMP <host or client> ...: the picture and the scream of this game alone")]
		public static void ScareMpCommand(string[] args) { StartTest(ScareMpRoutine(args ?? new string[0])); }

		static IEnumerator ScareMpRoutine(string[] a)
		{
			string what = a.Length > 0 ? a[0] : "", role = Raft_Network.IsHost ? "host" : "client";
			if (!SmInTestWorld()) { Fail("scare mp: in a test world 'CI ...'"); yield break; }
			if (what == "bring" && Raft_Network.IsHost)
			{
				Vector3? raft = CustomIslandSpawner.RaftPosition;
				if (raft.HasValue) yield return ScareBring(raft.Value);
				if (scareEntry == null || scareEntry.Root == null) Fail("scare mp: the island did not spawn"); else Log("PASS: scare mp bring");
				yield break;
			}
			if (what == "set" && a.Length > 1 && (a[1] == "on" || a[1] == "off"))
			{
				ScareZone.Enabled = a[1] == "on";
				ScareZone.ForgetSetting(); // (as after a new start: from this game's own file)
				Log("SCAREMP " + role + " set " + a[1] + ": the scare pictures are " + (ScareZone.Enabled ? "on" : "off") + " here");
				yield break;
			}
			IslandWorldState.Entry e = IslandWorldState.Islands.LastOrDefault(x => x.HostName == ScareIsland);
			if (e == null) { Fail("scare mp: no '" + ScareIsland + "' here (" + role + ")"); yield break; }
			if (what == "end" && Raft_Network.IsHost)
			{
				PlayerMove.To(RAPI.GetLocalPlayer(), CustomIslandSpawner.RaftPosition.Value + Vector3.up * 3f);
				IslandWorldState.RemoveIds(new[] { e.Id }, true);
				QuestRewards.ForgetIsland(ScareIsland);
				try { File.Delete(IslandSpawner.PathFor(ScareIsland)); } catch { }
				Log("PASS: scare mp end");
				yield break;
			}
			int n;
			if ((what != "in" && what != "by") || a.Length < 2 || !int.TryParse(a[1], out n) || n < 1 || n > ScareAt.Length) { Fail("scare mp: bring | set on|off | in <1-5> | by <1-5> [seconds] | end"); yield break; }
			yield return EnsureAlive();
			// (far from the island, on player 2's side it is not there yet: go close first, over an open place)
			if (e.Root == null) PlayerMove.To(RAPI.GetLocalPlayer(), e.Position + Vector3.up * 14f);
			for (float end = Time.realtimeSinceStartup + 40f; e.Root == null && Time.realtimeSinceStartup < end;) yield return null;
			if (e.Root == null) { Fail("scare mp: the island did not load (" + role + ")"); yield break; }
			ScareZone[] zones = e.Root.GetComponentsInChildren<ScareZone>(true);
			if (zones.Length != ScareAt.Length) { Fail("scare mp: " + zones.Length + " areas on the island (" + role + ")"); yield break; }
			float seconds;
			if (what != "by" || a.Length < 3 || !float.TryParse(a[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds)) seconds = what == "by" ? 10f : 4f;
			Vector3 at = zones[n - 1].transform.position;
			var pictures = new List<string>();
			var screams = new List<string>();
			PlayerMove.To(RAPI.GetLocalPlayer(), what == "in" ? at : at + new Vector3(0f, 0f, -5f));
			if (what == "by") Log("SCAREMP " + role + " stands by area " + n);
			float longest = 0f;
			bool wasShowing = false, wasPlaying = false;
			for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
			{
				bool showing = ScareScreen.Showing, playing = ScareScream.Playing;
				if (showing && !wasShowing) pictures.Add(ScareScreen.LastPicture);
				if (playing && !wasPlaying) screams.Add(ScareScream.LastScream);
				if (!showing && wasShowing) longest = Mathf.Max(longest, ScareScreen.LastSeconds);
				wasShowing = showing; wasPlaying = playing;
				yield return null;
			}
			Network_Player me = RAPI.GetLocalPlayer();
			Log("SCAREMP " + role + " " + what + " " + n + ": picture " + (pictures.Count == 0 ? "none" : string.Join("+", pictures.ToArray())) + ", scream " + (screams.Count == 0 ? "none" : string.Join("+", screams.ToArray())) + ", " + longest.ToString("F2") + " s, " + Vector3.Distance(me.transform.position, at).ToString("F1") + " m from the middle, " + UnityEngine.Object.FindObjectsOfType<Network_Player>().Length + " players");
		}

		[ConsoleCommand(name: "CIScareSetting", docs: "Dev, main menu or anywhere: the player's own Scare pictures switch - on without a line in world_rules.txt, kept there when it is switched off, the other lines stay, its button in the Defaults window, and Mod's own puts it back on")]
		public static void ScareSettingCommand(string[] args) { StartTest(ScareSettingRoutine()); }

		static IEnumerator ScareSettingRoutine()
		{
			bool ok = true;
			string pool = Path.Combine(DynamicIslands.assetpath, CustomIslandSpawner.PoolFileName), rules = Path.Combine(DynamicIslands.assetpath, WorldRules.DefaultFileName);
			CustomIslandSpawner.LoadPool(false); // (makes the file if it isn't there)
			CameraSettings.Save();
			string poolBefore = File.Exists(pool) ? File.ReadAllText(pool) : null, rulesBefore = File.Exists(rules) ? File.ReadAllText(rules) : null;
			bool map = Minimap.Enabled, open = DefaultsWindow.IsOpen;
			KeyCode j = ModKeys.Journal, s = ModKeys.Stats;
			try
			{
				File.WriteAllLines(rules, new[] { "# a note", "journalkey=J", "minimap=on" });
				ScareZone.ForgetSetting();
				Check(ref ok, ScareZone.Enabled, "scare setting: on in a file without a line for it (a new install)");
				ScareZone.Enabled = false;
				ScareZone.ForgetSetting();
				Check(ref ok, !ScareZone.Enabled && WorldRules.ReadDefault(ScareZone.SettingName) == "off", "scare setting: switched off, and off again when the file is read anew");
				Check(ref ok, WorldRules.ReadDefault("journalkey") == "J" && WorldRules.ReadDefault("minimap") == "on", "scare setting: the file's other lines stay");
				DefaultsWindow.Open();
				yield return null; yield return null;
				Button b = Resources.FindObjectsOfTypeAll<Button>().FirstOrDefault(x => x.gameObject.scene.IsValid() && x.gameObject.activeInHierarchy && UIKit.LabelOf(x) != null && UIKit.LabelOf(x).text.StartsWith("Scare pictures:"));
				Check(ref ok, b != null && UIKit.LabelOf(b).text.EndsWith("off"), "scare setting: its button in the Defaults window says off (" + (b == null ? "no button" : UIKit.LabelOf(b).text) + ")");
				if (b != null)
				{
					Text t = UIKit.LabelOf(b);
					Check(ref ok, t.preferredWidth <= t.rectTransform.rect.width + 0.5f, "scare setting: the button's text fits (" + t.preferredWidth.ToString("F0") + " in " + t.rectTransform.rect.width.ToString("F0") + ")");
					Screenshot(new[] { "scare_setting" });
					yield return new WaitForSecondsRealtime(0.5f);
					b.onClick.Invoke();
					Check(ref ok, ScareZone.Enabled && t.text.EndsWith("ON"), "scare setting: a click switches it on (" + t.text + ")");
					b.onClick.Invoke();
					Check(ref ok, !ScareZone.Enabled && t.text.EndsWith("off"), "scare setting: another click switches it off (" + t.text + ")");
				}
				DefaultsWindow.ModsOwn();
				Check(ref ok, !ScareZone.Enabled, "scare setting: Mod's own clicked once only asks");
				DefaultsWindow.ModsOwn();
				ScareZone.ForgetSetting();
				Check(ref ok, ScareZone.Enabled, "scare setting: Mod's own clicked twice puts it back on");
			}
			finally
			{
				if (!open) DefaultsWindow.Close();
				if (poolBefore != null) File.WriteAllText(pool, poolBefore);
				if (rulesBefore != null) File.WriteAllText(rules, rulesBefore); else if (File.Exists(rules)) File.WriteAllText(rules, "");
				CustomIslandSpawner.LoadPool(true);
				CameraSettings.Reload();
				QuestTracker.ForgetPlace();
				ModKeys.SetFromControls(true, j);
				ModKeys.SetFromControls(false, s);
				if (Minimap.Enabled != map) Minimap.Enabled = map;
				ScareZone.ForgetSetting();
			}
			if (ok) Log("PASS: scare pictures setting"); else Fail("scare pictures setting");
		}

		[ConsoleCommand(name: "CIScareWatch", docs: "Dev, in a world: from now on every scare picture that comes is logged and pictured (shot_scare_<island>_<picture>.png, and the same place after it: ..._after.png) - before a CIPlay that walks through one. CIScareWatch off: no more")]
		public static void ScareWatchCommand(string[] args)
		{
			ScareZone.Shown -= ScareSeen;
			bool on = args == null || args.Length == 0 || args[0] != "off";
			if (on) ScareZone.Shown += ScareSeen;
			Log("Scare pictures are " + (on ? "watched" : "not watched any more") + (ScareZone.Enabled ? "" : " (but this PC has them switched off: none will come)"));
		}

		static void ScareSeen(ScareZone zone) { DynamicIslands.instance.StartCoroutine(ScareSeenRoutine(zone)); }

		static IEnumerator ScareSeenRoutine(ScareZone zone)
		{
			string island = "", place = "";
			try { island = zone.Key.Split('|')[0]; place = zone.name + " " + zone.transform.localPosition.ToString("F1"); } catch { }
			string shot = "scare_" + new string(island.Where(char.IsLetterOrDigit).ToArray()) + "_" + zone.Picture;
			float began = Time.realtimeSinceStartup;
			Log("scare watch: '" + zone.Picture + "' on '" + island + "' at " + place + ", scream " + (ScareScream.Playing ? ScareScream.LastScream : "none") + ", covers " + (ScareScreen.Covers * 100f).ToString("F0") + " %");
			yield return new WaitForSecondsRealtime(0.3f);
			Screenshot(new[] { shot });
			while (ScareScreen.Showing) yield return null;
			float picture = ScareScreen.LastSeconds;
			yield return new WaitForSecondsRealtime(0.2f);
			Screenshot(new[] { shot + "_after" });
			while (ScareScream.Playing && Time.realtimeSinceStartup - began < 5f) yield return null;
			Log("scare watch: the picture was there for " + picture.ToString("F2") + " s, the scream for " + (Time.realtimeSinceStartup - began).ToString("F2") + " s");
		}

		[ConsoleCommand(name: "CIScareTest", docs: "Dev, editor: the editor's Test with a Scare picture area where the player starts shows it, and shows it again the next time")]
		public static void ScareTestCommand(string[] args) { StartTest(ScareTestRoutine()); }

		static IEnumerator ScareTestRoutine()
		{
			yield return WaitForEditor(false);
			bool ok = true;
			string path = IslandSpawner.PathFor(ScareIsland);
			IslandFile f = ScareFile(true);
			f.Props[TestStart.Key] = ZiplineEnds.Text(ScareCentre);
			f.Save(path);
			IslandCache.Forget();
			DynamicIslands.LoadIsland(ScareIsland);
			yield return new WaitForSecondsRealtime(2f);
			int shown = 0;
			Action<ScareZone> count = z => shown++;
			ScareZone.Shown += count;
			for (int round = 1; round <= 2; round++)
			{
				shown = 0;
				Check(ref ok, DynamicIslands.InEditor() && !ScareScreen.Showing, "scare test " + round + ": in the editor, nothing on the screen");
				IslandTest.Start();
				for (float t = 0; t < 240f && !IslandTest.Testing; t += 0.5f) yield return new WaitForSecondsRealtime(0.5f);
				for (float t = 0; t < 12f && shown == 0; t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
				yield return new WaitForSecondsRealtime(3f);
				Check(ref ok, IslandTest.Testing && shown == 1, "scare test " + round + ": Test in a world shows it once (" + shown + ", " + IslandTest.LastStep + ")");
				IslandTest.Back();
				for (float t = 0; t < 240f && !(DynamicIslands.InEditor() && !IslandTest.Busy); t += 0.5f) yield return new WaitForSecondsRealtime(0.5f);
				yield return new WaitForSecondsRealtime(1f);
			}
			ScareZone.Shown -= count;
			try { File.Delete(path); } catch { }
			if (ok) Log("PASS: scare picture in the editor's Test"); else Fail("scare picture in the editor's Test");
		}
	}
}
