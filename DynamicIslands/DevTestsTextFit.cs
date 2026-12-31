using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DynamicIslands.Editor;
using UnityEngine;
using RaftModLoader;
using UnityEngine.UI;

namespace DynamicIslands
{
	/// <summary>1-1: texts in the editor's windows that lie over each other (the user: a step's hint of three lines over the row above it).</summary>
	public partial class DevTests
	{
		[ConsoleCommand(name: "CITextFit", docs: "Dev, editor: opens the editor's windows one after the other (the quest editor with an empty step of every kind) and looks for texts that lie over each other and hints that leave their field; a picture of each (shot_fit_<name>.png). CITextFit [name ...]")]
		public static void TextFitCommand(string[] args) { StartTest(TextFitRoutine(args ?? new string[0])); }

		static IEnumerator TextFitRoutine(string[] only)
		{
			yield return WaitForEditor(false);
			bool ok = true; int windows = 0, texts = 0, hints = 0;
			Func<string, string, int, string> says = (type, target, count) => new IslandQuest.Step { Type = type, Target = target, Count = count }.Describe();
			string words = says("catch", "", 1) + "; " + says("kill", "Anglerfish", 1) + "; " + says("kill", "Giant octopus", 2) + "; " + says("kill", "Straw man", 3) + "; " + says("kill", "Storm jelly", 2) + "; " + says("kill", "Lion", 2) + "; " + says("catch", "Llama", 1);
			Check(ref ok, words == "Catch an animal; Defeat an anglerfish; Defeat 2 giant octopuses; Defeat 3 straw men; Defeat 2 storm jellies; Defeat 2 lions; Catch a llama", "the steps' words: " + words);
			var q = new IslandQuest { Title = "", Intro = "", Done = "" };
			foreach (string type in IslandQuest.Types) q.Steps.Add(new IslandQuest.Step { Type = type, Target = "" });
			QuestEditorWindow.Apply(q);
			Action<int> quest = tab => { QuestEditorWindow.Open(); QuestEditorWindow.ShowTab(tab); };
			var all = new List<KeyValuePair<string, KeyValuePair<Action, Action>>>();
			Action<string, Action, Action> add = (n, o, c) => all.Add(new KeyValuePair<string, KeyValuePair<Action, Action>>(n, new KeyValuePair<Action, Action>(o, c)));
			add("quest", () => quest(0), QuestEditorWindow.Close);
			add("quest1", () => quest(1), QuestEditorWindow.Close);
			add("quest2", () => quest(2), QuestEditorWindow.Close);
			add("behaviours", BehaviourWindow.OpenIsland, BehaviourWindow.Close);
			add("storyitems", StoryItemsWindow.Open, StoryItemsWindow.Close);
			add("islandrules", WorldPlanWindow.OpenIsland, WorldPlanWindow.Close);
			for (int t = 0; t < 4; t++) { int tab = t; add("plan" + t, () => { WorldPlanWindow.Open(WriteCIPlan(CIAdventure)); WorldPlanWindow.ShowTab(tab); }, () => { WorldPlanWindow.Close(); RemoveCIPlan(CIAdventure); }); }
			add("islandfiles", IslandFilesWindow.Open, IslandFilesWindow.Close);
			add("pieces", () => PiecesWindow.Open(false), PiecesWindow.Close);
			add("defaults", DefaultsWindow.Open, DefaultsWindow.Close);
			for (int t = 0; t < 3; t++) { int tab = t; add("generator" + t, () => { GeneratorWindow.Open(); GeneratorWindow.ShowTab(tab); }, GeneratorWindow.Close); }
			foreach (var w in all)
			{
				if (only.Length > 0 && !only.Contains(w.Key)) continue;
				w.Value.Key();
				yield return new WaitForSecondsRealtime(1f);
				Canvas.ForceUpdateCanvases();
				int seen, fields; List<string> bad = TextsOverEachOther(EditorUI.Canvas.transform, out seen, out fields);
				windows++; texts += seen; hints += fields;
				Check(ref ok, bad.Count == 0, w.Key + ": " + seen + " texts, " + fields + " hints" + (bad.Count > 0 ? ", " + bad.Count + " over others: " + string.Join("; ", bad.Take(8).ToArray()) : ""));
				Screenshot(new[] { "fit_" + w.Key });
				yield return new WaitForSecondsRealtime(0.6f);
				w.Value.Value();
				yield return new WaitForSecondsRealtime(0.3f);
			}
			QuestEditorWindow.Apply(new IslandQuest());
			string sum = windows + " windows, " + texts + " texts, " + hints + " hints";
			if (ok && windows > 0) Log("PASS: text fit: " + sum); else Fail("text fit: " + sum);
		}

		/// <summary>The part of the screen a text's lines really take: more than its own box when it wraps and may overflow.</summary>
		static Rect TextInk(Text t)
		{
			Rect box = t.rectTransform.rect; var hint = t as HintText;
			bool one = t.horizontalOverflow == HorizontalWrapMode.Overflow;
			float high = hint != null && one ? hint.DrawnSize : t.verticalOverflow == VerticalWrapMode.Truncate ? Mathf.Min(box.height, t.preferredHeight) : t.preferredHeight;
			float wide = hint != null && one ? Mathf.Min(box.width, t.preferredWidth) : one ? t.preferredWidth : Mathf.Min(box.width, t.preferredWidth);
			int row = (int)t.alignment / 3, col = (int)t.alignment % 3;
			float top = row == 0 ? box.yMax : row == 1 ? box.center.y + high / 2f : box.yMin + high, left = col == 0 ? box.xMin : col == 1 ? box.center.x - wide / 2f : box.xMax - wide;
			Vector3 a = t.transform.TransformPoint(new Vector3(left, top - high)), b = t.transform.TransformPoint(new Vector3(left + wide, top));
			return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
		}

		static List<string> TextsOverEachOther(Transform root, out int texts, out int hints)
		{
			var bad = new List<string>(); hints = 0;
			var shown = new List<KeyValuePair<Text, Rect>>();
			foreach (Text t in root.GetComponentsInChildren<Text>(false))
			{
				if (string.IsNullOrEmpty(t.text) || !t.enabled || t.color.a < 0.05f || t.canvasRenderer.cull || t.canvasRenderer.GetInheritedAlpha() < 0.05f) continue;
				var hint = t as HintText; if (hint != null) hints++;
				shown.Add(new KeyValuePair<Text, Rect>(t, TextInk(t)));
			}
			texts = shown.Count;
			float unit = root.lossyScale.y;
			for (int i = 0; i < shown.Count; i++)
			{
				// (texts of one window only: a window lies over the panels behind it)
				Transform mine = TopUnder(shown[i].Key.transform, root);
				for (int k = i + 1; k < shown.Count; k++)
				{
					if (TopUnder(shown[k].Key.transform, root) != mine) continue;
					Rect a = shown[i].Value, b = shown[k].Value;
					float x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
					if (x > 4f * unit && y > 5f * unit) bad.Add("'" + NgbShort(shown[i].Key.text) + "' and '" + NgbShort(shown[k].Key.text) + "' (" + (y / unit).ToString("F0") + " px)");
				}
			}
			return bad;
		}

		static Transform TopUnder(Transform t, Transform root) { while (t.parent != null && t.parent != root) t = t.parent; return t; }
	}
}
