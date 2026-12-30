using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>What lies on the desktop and in the folders of every old computer, and what opens it.</summary>
	public static class PcShelves
	{
		/// <summary>A program by its key; null: there is none.</summary>
		public static PcWindow Program(PcOs os, string what)
		{
			switch (what)
			{
				case "paint": return new PcPaint(); case "notepad": return new PcNotepad(); case "mines": return new PcMines(); case "snake": return new PcSnake(); case "cards": return new PcCards(); case "raft": return new PcRaft(); case "scores": return new PcScores(); case "about": return new PcAbout(); case "panel": return new PcPanel();
				case "post": return new PcPost(); case "near": return new PcNextDoor(); case "twin": return new PcTwins(); case "sea": return new PcSea(); case "cargo": return new PcCargo(); case "reef": return new PcReef(); case "hill": return new PcHill(); case "radio": return new PcRadio(); case "tale": return new PcTale(); case "locks": return new PcLocks(); case "skies": return PcSkies.There(os) ? new PcSkies() : null;
				case "games": return new PcFolder(os, "Games", "games", -1, o => new List<PcThing> { P(o, "cargo", "Cargo", "cargo"), P(o, "reef", "Barnacles", "reef"), P(o, "hill", "Steep Hill", "hill"), P(o, "sea", "Sea battle", "sea"), P(o, "twin", "Twin snakes", "twin"), P(o, "tale", "The Last Spoon", "tale"), P(o, "locks", "Olga's Locks", "locks"), P(o, "mines", "Mines", "mines"), P(o, "snake", "Snake", "snake"), P(o, "cards", "Patience", "cards"), T(o, "How to play.txt") });
				case "calc": return new PcCalculator(); case "eyes": return new PcEyes(); case "leaks": return new PcLeaks(); case "bottle": return new PcBottle(); case "bin": return new PcBin(os); case "docs": return new PcFolder(os, "My Documents", "docs", PcFile.Documents);
				case "tools": return new PcFolder(os, "Tools", "folder", -1, o => new List<PcThing> { P(o, "panel", "Control panel", "panel"), P(o, "calc", "Calculator", "calc"), P(o, "leaks", "Leak finder", "leaks"), P(o, "eyes", "Fish eyes", "eyes"), P(o, "scores", "Best results", "scores"), T(o, "Manual.txt"), P(o, "oldtools", "Old tools", "folder") });
				case "oldtools": return new PcFolder(os, "Old tools", "folder", -1, o => new List<PcThing> { T(o, "Hammer.txt"), T(o, "Diary.txt"), T(o, "Soup.txt") });
				case "downloads": return new PcFolder(os, "Downloads", "folder", -1, o => new List<PcThing> { new PcThing { Key = "gull", Label = "gull.exe", Icon = "gull", Open = o.CallGull }, P(o, "bottle", "bottle.exe", "bottle"), new PcThing { Key = "free", Label = "free_island.exe", Icon = "box", Open = () => Free(o, 0) }, T(o, "11 jokes.txt"), T(o, "Shark letter.txt"), Pic(o, "Holiday.pic"), P(o, "new1", "New folder", "folder") });
				case "new1": return new PcFolder(os, "New folder", "folder", -1, o => new List<PcThing> { P(o, "new2", "New folder (2)", "folder") });
				case "new2": return new PcFolder(os, "New folder (2)", "folder", -1, o => new List<PcThing> { T(o, "Nothing here.txt"), P(o, "new3", "New folder (3)", "folder") });
				case "new3": return new PcFolder(os, "New folder (3)", "folder", -1, o => new List<PcThing> { P(o, "new4", "Really, go back", "folder") });
				case "new4": return new PcFolder(os, "Really, go back", "folder", -1, o => new List<PcThing> { T(o, "All right.txt"), Pic(o, "Map.pic") });
			}
			return null;
		}
		static PcThing P(PcOs os, string key, string label, string icon, int x = -1, int y = 0, int drop = -1) { return new PcThing { Key = key, Label = label, Icon = icon, HomeX = x, HomeY = y, Drop = drop, Open = () => os.Open(key) }; }
		static PcThing T(PcOs os, string name, int x = -1, int y = 0) { return new PcThing { Key = Key(name), Label = name, Icon = "text", HomeX = x, HomeY = y, Open = () => Read(os, name, new PcNotepad(), new PcFile { Text = PcTexts.Of(name) }) }; }
		static PcThing Pic(PcOs os, string name) { return new PcThing { Key = Key(name), Label = name, Icon = "picture", Open = () => Read(os, name, new PcPaint(), new PcFile { Picture = true, Dots = PcTexts.Painted(name) }) }; }
		static string Key(string name) { return new string(name.ToLowerInvariant().Where(c => c >= 'a' && c <= 'z').Take(12).ToArray()); }
		static void Read(PcOs os, string name, PcDocument d, PcFile f) { PcDocument had = os.Windows.OfType<PcDocument>().FirstOrDefault(w => w.Id == 0 && !w.Unsaved && w.FileName == name); if (had != null) { os.Show2(had); return; } os.Open(d); d.LoadFixed(name, f); }

		/// <summary>The desktop: its own icons, loosely put, and the documents that lie on it.</summary>
		public static List<PcThing> Desktop(PcOs os)
		{
			var l = new List<PcThing> {
				P(os, "raft", "My Raft", "raft", 14, 10), P(os, "docs", "My Documents", "docs", 20, 84, PcFile.Documents), P(os, "tools", "Tools", "folder", 8, 160), P(os, "downloads", "Downloads", "folder", 98, 30), T(os, "Mission.txt", 106, 112), T(os, "Credits.txt", 192, 14),
				P(os, "paint", "Paint", "paint", 16, 236), P(os, "notepad", "Notepad", "notes", 100, 192), P(os, "mines", "Mines", "mines", 14, 310), P(os, "snake", "Snake", "snake", 104, 274), P(os, "cards", "Patience", "cards", 24, 384), P(os, "bin", "Recycle Bin", "bin", 552, 384, PcFile.Bin),
				P(os, "locks", "Olga's Locks", "locks", 276, 40), P(os, "post", "Post", "post", 190, 92), P(os, "games", "Games", "games", 186, 176), P(os, "near", "Next door", "near", 110, 354), P(os, "radio", "Deck radio", "radio", 196, 262) };
			if (PcSkies.There(os)) l.Add(P(os, "skies", "Skies", "sun", 280, 124));
			l.AddRange(FilesIn(os, PcFile.Desktop)); return l;
		}
		public static IEnumerable<PcThing> FilesIn(PcOs os, int place) { return os.Data.In(place).OrderBy(f => place == PcFile.Desktop ? "" : f.Name, StringComparer.OrdinalIgnoreCase).Select(f => new PcThing { Key = "f" + f.Id.ToString(CultureInfo.InvariantCulture), Label = f.Name, Icon = f.Picture ? "picture" : "text", File = f, Open = () => { PcFile now = os.Data.File(f.Id); if (now != null) os.Open(now); } }); }

		/// <summary>The number of the day in the world, as letters; null: not known.</summary>
		public static string Day(PcOs os) { string[] d = os.Host.Facts().FirstOrDefault(f => f[0] == "sun"); return d != null ? d[2] : null; }

		static void Free(PcOs os, int step)
		{
			string[] say = { "Congratulations! You are visitor number 1 and have won an ISLAND. Take it home now?", "Your island is on its way. It weighs 40,000 tons. Do you have somebody at home who can sign for it?", "The postman has seen your raft and has a question: is there a bigger one?", "The island was sent back to where it came from. It is happy there. You may keep the wrapping." };
			if (step == say.Length - 1) { os.Say(null, "free_island.exe", "map", say[step], new PcItem("Oh well", null)); return; } string[] yes = { "Yes!", "My shark", "No" }; os.Say(null, "free_island.exe", "map", say[step], new PcItem(yes[step], () => Free(os, step + 1)), new PcItem("No thanks", null));
		}
	}

	/// <summary>The texts and pictures somebody left on it.</summary>
	public static class PcTexts
	{
		static readonly Dictionary<string, string> all = new Dictionary<string, string> {
			["Mission.txt"] = "MISSION\n=======\n\n1. Stay on the raft.\n2. If you are not on the raft: get back on the raft.\n3. Do not feed the shark.\n4. Do not feed the shark the raft.\n5. Fish. Cook. Eat. Drink. Sleep. Hammer. Not all at once.\n6. When the barrel is just out of reach, it will stay just out of reach. This is physics.\n7. Find out who keeps putting ONE plank in every chest.\n8. There is always time for a hand of Patience.\n\nDone so far: number 8.\n",
			["Credits.txt"] = "CREDITS\n=======\n\nCaptain ............ whoever holds the paddle\nCook ............... whoever is hungry first\nCarpenter .......... whoever fell through the floor\nLookout ............ asleep\nStunts ............. whoever said \"I can make that jump\"\nCatering ........... potatoes, beets, and what bit on the hook\nMusic .............. the wind, a loose rope, and one gull\nShark .............. himself\n\nNo planks were harmed. (Not true. Hundreds of planks were harmed.)\n\nThis computer was fished up, dried in the sun for nine days, and hit once on the left side. It works best if you don't thank it.\n",
			["How to play.txt"] = "GAMES, AND HOW NOT TO LOSE THEM\n\nCARGO: crates come down into the hold. A full row goes overboard. Arrows move and turn them, Space lets go. A barrel is a single one: it fills a hole. The ship sinks deeper the higher you pile.\n\nBARNACLES: scrape the hull with the cannon ball. Mouse or arrows move the raft, a click fires. Where on the raft the ball lands decides where it goes. W makes the raft wide, 3 makes three balls, S slows them, +1 is a life. Anchors never break.\n\nSTEEP HILL: round the trees, between the flags, over the jumps. Arrows or the mouse. After a while you won't be alone. It likes fish.\n\nSEA BATTLE: lay out your fleet and shoot at the other one. It is kept with the world, so one can shoot today and the other tomorrow, from any computer. Alone: Admiral Crab, in the Game menu.\n\nTWIN SNAKES: against the eel, or against somebody at another computer (Game, or Next door). Three rounds win.\n\nTHE LAST SPOON: a story. Type what you want to do. The whole raft tells the same one.\n\nOLGA'S LOCKS: ask Olga.\n\nThe best results of everybody on board are in Tools.",
			["Manual.txt"] = "HOW TO USE THIS COMPUTER\n\n- Two clicks open a thing. One click chooses it. No clicks is called a holiday.\n- The right button has a menu for everything, also for the empty desktop: new text, new picture.\n- Things can be carried: to another place, to My Documents, to the bin.\n- F2 gives a document a new name. Del puts it in the bin. It can be fished up from there again.\n- What you write and paint lies on the disk, and whoever sits down here next can read it. So write something nice.\n- A picture can hang on the desktop. See Paint, the menu File.\n- Post: write to somebody on board. A letter blinks down by the clock when one has come, and on the screen of the computer too.\n- With a second computer on board: Next door shows who sits there. You can play each other, and send documents over (right button).\n- A pixel frame shows the pictures of Paint, on any table. The trading posts have them.\n- Esc: you step away. A text that isn't saved is put in My Documents, so step away as fast as you need to.\n- Colours, sounds and sleep: the control panel, in Tools.\n\nIf it doesn't start: turn it off and on again.\nIf it still doesn't start: turn yourself off and on again (sleep).\nIf it swims away: you have built the raft wrong.\n",
			["Hammer.txt"] = "Lent the hammer to the neighbour raft. They said \"back on Tuesday\".\n\nTuesday: no hammer.\nTuesday: no hammer.\nTuesday: a postcard. Of the hammer.\n",
			["Soup.txt"] = "SOUP THAT FIXES EVERYTHING\n\nTake: one big pot, one small fire, and patience (the feeling, not the game).\n\n1. Water. Fresh! Read the word on the cup. Read it again.\n2. A potato.\n3. The potato's brother.\n4. Whatever fish looked at you in an unfriendly way.\n5. Stir with something that isn't the paddle.\n6. Too thin: another potato. Too thick: another spoon.\n7. Tell everyone it is ready BEFORE it burns. This is the step I always miss.\n\nServes two, or one who had a bad day.\n",
			["Diary.txt"] = "Private! If you read this you owe me a coconut.\n\nDay 1. Got the post route. \"All of the sea\", they said, \"it's mostly water.\"\nDay 4. A gull has moved in. It stares at the sandwiches. I stare back.\nDay 5. It won.\nDay 9. Named the gull Stig. Stig doesn't answer to Stig. Stig answers to sandwich.\nDay 16. Delivered a letter to a man on a raft. It was from himself. He was very happy with the news.\nDay 23. Bought a computer from a trader, for the addresses. All addresses are \"the sea\".\nDay 24. Stig has learned to move the icons. I moved them back. He waited until I was done.\nDay 31. Best on Mines: 4 minutes. Stig: 3.\nDay 40. Wrote a letter to the shark, see Downloads. Very polite.\nDay 41. He answered. He ate the mailbox.\nDay 58. Changing boats tomorrow. The computer stays, it is too heavy and it knows too much. Stig hasn't decided.\n\nIf you find this: be kind to it. And if a gull looks at your sandwich, give it the sandwich. It is quicker.\n\n- the postwoman\n",
			["11 jokes.txt"] = "100 JOKES FOR LONG VOYAGES (free part: 11)\n\n1. What did the sea say to the raft? Nothing. It just waved.\n2. Why can't a shark use a computer? It bites the mouse.\n3. How do you count barrels? One, two, just missed it.\n4. My raft has two storeys. In both of them I fall into the water.\n5. What is brown and sticky? A stick. We have four hundred. Nobody knows why.\n6. Why did the chicken cross the raft? It was the shortest way to the other side. All the ways are.\n7. The optimist: \"The cup is half full!\" The pessimist: \"It's salt water.\"\n8. What do you call a palm tree without coconuts? Yesterday's lunch.\n9. The captain says we have to pull together. The rope says: please don't.\n10. Knock, knock. - Who's there? - The shark. - Which one? - The only one there ever is.\n11. How many sailors does it take to hang up a lamp? None, it's not dark until everyone has said \"did you bring the lamp?\"\n\nTo read the other 89, send three metal ingots and a stamp to: The Sea.\n",
			["Shark letter.txt"] = "To: The Shark\nUnder the raft, on the left\n\nDear Sir,\n\nI write to you about the north-west corner. It was there on Monday.\n\nI understand that everyone has to eat. But may I point out that you are a FISH, that you live in a sea full of FISH, and that my corner was a PLANK?\n\nI suggest the following: you take the fish. I take the planks. We meet on Sundays.\n\nYours truly,\nThe Post\n\nP.S. If you have already begun on the north-east corner when this letter comes, please see it as a warning in general.\n",
			["Nothing here.txt"] = "There is nothing here.\n\nAlso not in the folder beside this one.\n",
			["All right.txt"] = "All right. You found it.\n\nI was going to hide a treasure here, but a treasure takes a lot of room, and I had 8 MB. (3 of them seaweed.)\n\nSo here is what I know instead, for free:\n\n- The best part of the sea is the one where you both laugh.\n- When somebody falls in, count to three before you laugh. Then laugh.\n- Write each other something in the notepad and put it on the desktop. It is still there tomorrow. That is more than one can say about most planks.\n\nThe map is real, by the way. I have stood on the cross myself.\n\n- the postwoman (and Stig)\n" };
		public static string Of(string name) { string s; return all.TryGetValue(name, out s) ? s : ""; }

		static readonly Dictionary<string, byte[]> painted = new Dictionary<string, byte[]>();
		public static byte[] Painted(string name)
		{
			byte[] d; if (painted.TryGetValue(name, out d)) return d; const int W = PcData.PictureW, H = PcData.PictureH; var g = new PcScreen(W, H); int[] c = PcLook.Sixteen; if (name == "Map.pic") Map(g, c); else Holiday(g, c);
			d = new byte[W * H]; for (int i = 0; i < d.Length; i++) for (int k = 0; k < 16; k++) if (g.Px[i] == PcScreen.Dot(c[k])) { d[i] = (byte)k; break; } return painted[name] = d;
		}
		static void Holiday(PcScreen g, int[] c)
		{
			g.Fill(0, 0, 384, 150, c[11]); g.Oval(300, 18, 46, 46, c[7]); for (int i = 0; i < 8; i++) { double a = i * .785; g.Line(323 + (int)(Math.Cos(a) * 28), 41 + (int)(Math.Sin(a) * 28), 323 + (int)(Math.Cos(a) * 38), 41 + (int)(Math.Sin(a) * 38), c[7], 3); } foreach (int x in new[] { 40, 170 }) { g.Oval(x, 24, 40, 20, c[0]); g.Oval(x + 18, 16, 40, 26, c[0]); g.Oval(x + 40, 26, 34, 16, c[0]); }
			g.Fill(0, 150, 384, 106, c[13]); for (int i = 0; i < 26; i++) { int x = i * 97 % 370, y = 158 + i * 31 % 94; g.Line(x, y, x + 6, y - 3, c[11], 2); g.Line(x + 6, y - 3, x + 12, y, c[11], 2); } g.Oval(-50, 128, 170, 60, c[7]); g.Line(48, 132, 58, 64, c[4], 7); for (int i = 0; i < 6; i++) { double a = -3.4 + i * .72; g.Line(58, 64, 58 + (int)(Math.Cos(a) * 36), 60 + (int)(Math.Sin(a) * 22), c[8], 6); } g.Oval(52, 64, 9, 9, c[4]); g.Oval(61, 67, 9, 9, c[4]);
			g.Poly(c[4], c[1], 150, 182, 290, 182, 280, 200, 160, 200); for (int i = 0; i < 6; i++) g.Line(166 + i * 20, 183, 166 + i * 20, 199, c[1]); g.Line(222, 182, 222, 84, c[1], 5); g.Poly(c[0], c[1], 226, 88, 226, 164, 282, 164); g.Poly(c[5], -1, 226, 122, 226, 140, 263, 140, 250, 122);
			foreach (int x in new[] { 172, 196 }) { bool a = x == 172; g.Line(x, 182, x, 162, a ? c[13] : c[14], 9); g.Oval(x - 7, 144, 15, 15, c[6], c[1]); g.Fill(x - 3, 150, 2, 2, c[1]); g.Fill(x + 3, 150, 2, 2, c[1]); g.Line(x - 2, 155, x + 3, 155, c[1]); g.Line(x + (a ? -4 : 4), 166, x + (a ? -15 : 15), 152, c[6], 3); } g.Fill(163, 141, 18, 4, c[5]); g.Fill(167, 135, 10, 7, c[5]);
			g.Poly(c[2], c[1], 306, 214, 326, 184, 334, 214); g.Poly(c[5], c[1], 319, 188, 331, 188, 326, 166); g.Oval(323, 162, 6, 6, c[7]); g.Line(296, 215, 346, 215, c[0], 3); g.Text(228, 236, "me, you know who, and the shark", c[0]);
		}
		static void Map(PcScreen g, int[] c)
		{
			g.Fill(0, 0, 384, 256, c[7]); for (int i = 0; i < 40; i++) g.Fill(i * 53 % 380, i * 37 % 250, 9, 1, c[6]); g.Frame(6, 6, 372, 244, c[4]); g.Frame(9, 9, 366, 238, c[4]); g.Text(24, 22, "THE SEA", c[4], true, 2); g.Text(24, 44, "(all of it)", c[4]);
			g.Oval(250, 26, 100, 60, c[9], c[1]); g.Text(276, 52, "island", c[1]); g.Oval(40, 170, 84, 50, c[9], c[1]); g.Text(54, 188, "same island", c[1]); g.Text(50, 224, "(seen from behind)", c[4]); g.Poly(c[2], c[1], 280, 190, 298, 160, 306, 190); g.Text(262, 196, "he is here", c[4]); g.Text(262, 208, "and here, and here", c[4]);
			int[] p = { 270, 80, 240, 96, 214, 118, 176, 112, 150, 126, 160, 146, 186, 152 }; for (int i = 0; i + 3 < p.Length; i += 2) for (int k = 0; k < 4; k++) { float a = k / 4f, b = (k + .5f) / 4f; g.Line((int)(p[i] + (p[i + 2] - p[i]) * a), (int)(p[i + 1] + (p[i + 3] - p[i + 1]) * a), (int)(p[i] + (p[i + 2] - p[i]) * b), (int)(p[i + 1] + (p[i + 3] - p[i + 1]) * b), c[1], 3); }
			g.Line(192, 142, 212, 164, c[5], 6); g.Line(212, 142, 192, 164, c[5], 6); g.Text(160, 176, "X: the chair you sit on.", c[4], true); g.Text(160, 190, "Best place there is.", c[4]);
		}
	}
}
