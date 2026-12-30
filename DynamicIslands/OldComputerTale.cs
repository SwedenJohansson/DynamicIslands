using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// "The Last Spoon": a small story one plays by typing what to do. The soup is ready, and the only spoon on board is gone. How far it has come is one line of text
	/// (IPcHost.Keep "tale"): the whole raft plays the same story, whoever sits at a computer goes on with it. No call into Unity.
	/// </summary>
	public sealed class PcTaleGame
	{
		public const string Key = "tale"; static readonly string[] rooms = { "deck", "hut", "bow", "stern", "mast", "buoy" };
		static readonly string[] things = { "sock", "string", "nail", "hook", "oar", "anchovy", "jar", "lid", "mirror", "spoon", "feather" };
		public string Room = "deck"; public int Moves; readonly Dictionary<string, string> where = new Dictionary<string, string>(); readonly HashSet<string> done = new HashSet<string>(); int hints;
		public PcTaleGame() { where["sock"] = "hut"; where["string"] = "-"; where["nail"] = "mast"; where["hook"] = "-"; where["oar"] = "-"; where["anchovy"] = "-"; where["jar"] = "hut"; where["lid"] = "-"; where["mirror"] = "-"; where["spoon"] = "-"; where["feather"] = "mast"; }
		public bool Over { get { return done.Contains("end") || done.Contains("best"); } }
		static readonly Dictionary<string, int> worth = new Dictionary<string, int> { { "chest", 5 }, { "hooked", 10 }, { "barrel", 10 }, { "please", 15 }, { "crab", 10 }, { "boat", 10 }, { "polish", 15 }, { "swap", 15 }, { "woke", 5 }, { "best", 5 } };
		public int Points { get { return worth.Where(w => done.Contains(w.Key)).Sum(w => w.Value); } }
		bool Has(string t) { return where[t] == "me"; } bool Here(string t) { return where[t] == Room; } bool Did(string f) { return done.Contains(f); }

		public string Text() { return Room + "|" + Moves.ToString(CultureInfo.InvariantCulture) + "|" + string.Join(",", things.Select(t => where[t]).ToArray()) + "|" + string.Join(",", done.OrderBy(d => d, StringComparer.Ordinal).ToArray()); }
		public static PcTaleGame Read(string s)
		{
			var g = new PcTaleGame(); string[] f = (s ?? "").Split('|'); int m; if (f.Length != 4 || !rooms.Contains(f[0]) || !PcFile.Int(f[1], 99999, out m)) return g; string[] w = f[2].Split(','); if (w.Length != things.Length || w.Any(x => x != "me" && x != "-" && !rooms.Contains(x))) return g; g.Room = f[0]; g.Moves = m; for (int i = 0; i < things.Length; i++) g.where[things[i]] = w[i]; foreach (string d in f[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Take(20)) if (d.Length < 9) g.done.Add(d); return g;
		}

		static readonly Dictionary<string, string> named = new Dictionary<string, string> { { "sock", "a sock that has seen things" }, { "string", "a piece of string" }, { "nail", "a bent nail" }, { "hook", "a nail on a string" }, { "oar", "an oar" }, { "anchovy", "a tin with one anchovy" }, { "jar", "an empty jam jar with a tin lid" }, { "lid", "a dull tin lid" }, { "mirror", "a tin lid that shines like the sun" }, { "spoon", "THE SPOON" }, { "feather", "a gull's feather" } };
		public const string Title = "THE LAST SPOON";
		public static readonly string[] Opening = { Title, "A story of soup and loss", "", "The soup has simmered since Tuesday. Now, at last, it is ready. You reach for the spoon. There is only one spoon on this raft, it hangs on its hook by the pot, it has always hung there.", "", "The hook is empty.", "" };

		public string Look()
		{
			string s; switch (Room)
			{
				case "deck": s = "THE DECK. Planks, sun, and a pot of soup on the stove. " + (Has("spoon") ? "It smells better than ever." : "It smells wonderful, which makes it worse.") + " The spoon hook is empty" + (Did("swap") ? "" : ", but there are small wet footprints round it, with three toes") + ". The hut is to the west, the bow north, the stern south. A mast goes up."; break;
				case "hut": s = "THE HUT. A hammock, and in the hammock Uncle Rolf, " + (Did("woke") ? "wide awake and holding two bowls." : "snoring in D minor.") + " On the wall hangs a board with a saying. " + (Did("chest") ? "The sea chest stands open." : "By the door stands a sea chest.") + " The deck is to the east."; break;
				case "bow": s = "THE BOW. The waves come from here. " + (Did("please") ? "The thirteenth barrel lies on deck, open and rather proud." : Did("barrel") ? "The thirteenth barrel lies on deck. It has no handle, no lid you can grip, only a small brass plate." : "Twelve barrels are tied up in a row. The thirteenth floats just out of reach and seems to enjoy it.") + " The deck is to the south."; break;
				case "stern": s = "THE STERN. A rudder that nobody has turned for weeks, and a small rowing boat. " + (Did("crab") ? "The rope of the boat is free." : "On the rope that holds the boat sits a very large crab with folded claws.") + " The deck is to the north."; break;
				case "mast": s = "UP THE MAST. You can see everything from here, and most of it is water. Far out to the east rocks an old bell buoy. " + (Did("swap") ? "Something glitters on it." : "On it stands a gull, and next to the gull something long and silver flashes in the sun.") + " The only way is down."; break;
				default: s = "THE BELL BUOY. It sways and goes dong now and then. " + (Did("swap") ? "The gull looks at itself in the lid and has no time for you." : "A big gull stands here with one foot on YOUR SPOON. Round its nest lie bottle caps, a brass button and half a pair of glasses.") + " Your boat bumps against the side."; break;
			}
			List<string> l = things.Where(Here).Select(t => named[t]).ToList(); if (l.Count > 0) s += " You see " + And(l) + " here."; return s;
		}
		static string And(List<string> l) { return l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1]; }

		static readonly Dictionary<string, string> same = new Dictionary<string, string> { { "tin", "anchovy" }, { "fish", "anchovy" }, { "anchovies", "anchovy" }, { "line", "hook" }, { "fishhook", "hook" }, { "rope", "rope" }, { "uncle", "rolf" }, { "man", "rolf" }, { "bird", "gull" }, { "seagull", "gull" }, { "pot", "soup" }, { "stove", "soup" }, { "board", "saying" }, { "sign", "saying" }, { "wall", "saying" }, { "trunk", "chest" }, { "box", "chest" }, { "barrels", "barrel" }, { "thirteenth", "barrel" }, { "plate", "plate" }, { "brass", "plate" }, { "footprints", "prints" }, { "footprint", "prints" }, { "dinghy", "boat" }, { "ship", "boat" }, { "rowboat", "boat" }, { "paddle", "oar" }, { "jam", "jar" }, { "glass", "jar" }, { "socks", "sock" }, { "quill", "feather" }, { "caps", "nest" }, { "button", "nest" }, { "glasses", "nest" }, { "bell", "buoy" }, { "bed", "hammock" }, { "thread", "string" }, { "shiny", "mirror" } };
		static readonly HashSet<string> empty = new HashSet<string> { "the", "a", "an", "at", "to", "with", "on", "in", "into", "from", "of", "my", "your", "and", "up", "that", "some", "please", "for", "off", "out", "it", "again", "around", "about", "over" };
		string Thing(string w) { string s; if (same.TryGetValue(w, out s)) w = s; if (w == "lid" && where["lid"] == "-" && where["mirror"] != "-") return "mirror"; if (w == "lid" && where["lid"] == "-") return "jar"; if (w == "nail" && where["nail"] == "-") return "hook"; if (w == "string" && Did("hooked")) return "hook"; return w; }

		/// <summary>What happens when this is typed.</summary>
		public string Do(string typed)
		{
			string raw = (typed ?? "").Trim().ToLowerInvariant().TrimEnd('.', '!', '?'); if (raw.Length == 0) return "The soup is getting cold."; bool polite = raw.Split(' ').Contains("please"); List<string> w = raw.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(); bool upward = w.Contains("up");
			if (w[0] == "pick" && w.Count > 1 && w[1] == "up") w[0] = "take"; if (w[0] == "wake" || w[0] == "wake" && upward) w[0] = "wake"; if (w[0] == "go" || w[0] == "walk" || w[0] == "run" || w[0] == "climb" || w[0] == "enter" || w[0] == "swim") { string to = w.Skip(1).FirstOrDefault(x => x != "to" && x != "the" && x != "back" && x != "in" && x != "into" && x != "on") ?? (w[0] == "climb" ? "up" : w.Contains("back") || w.Contains("in") ? "" : ""); if (w[0] == "swim") return "You put one toe in. Something puts a tooth in the water next to it. You take the toe back."; return Go(to); }
			string verb = w[0]; List<string> n = w.Skip(1).Where(x => !empty.Contains(x)).Select(Thing).ToList(); string a = n.Count > 0 ? n[0] : "", b = n.Count > 1 ? n[1] : ""; Moves = Math.Min(99999, Moves + 1);
			if (Over && verb != "look" && verb != "help") return "The bowls are empty and the sun goes down. The story is told. (Story > From the beginning tells it anew.)";
			switch (verb)
			{
				case "n": case "north": case "s": case "south": case "e": case "east": case "w": case "west": case "u": case "up": case "d": case "down": Moves--; return Go(verb);
				case "l": case "look": if (a.Length == 0) return Look(); return Examine(a);
				case "x": case "examine": case "inspect": case "check": case "read": case "search": case "study": return a.Length == 0 ? Look() : Examine(a);
				case "i": case "inv": case "inventory": case "pockets": { Moves--; List<string> l = things.Where(Has).Select(t => named[t]).ToList(); return l.Count == 0 ? "Your pockets hold some sand and a fine sense of loss." : "You have " + And(l) + "."; }
				case "help": case "?": Moves--; return "Type what you want to do, in a few words: LOOK, GO NORTH (or just N), TAKE SOCK, READ SAYING, OPEN CHEST, USE NAIL ON STRING, GIVE SOCK TO ROLF, SAY HELLO, INVENTORY (or I). HINT, if the soup gets cold.";
				case "hint": case "hints": Moves--; return Hint();
				case "score": case "points": Moves--; return Points + " of 100 points in " + Moves + " moves.";
				case "take": case "get": case "grab": case "steal": case "pull": case "fetch": case "catch": case "untie": case "loosen": case "launch": case "row": case "board": return Take(verb, a, b);
				case "drop": case "leave": case "throw": case "put": if (a.Length > 0 && b.Length > 0 && things.Contains(a)) return Use(a, b); if (!things.Contains(a) || !Has(a)) return "You don't have that."; where[a] = Room; return a == "sock" ? "You put the sock down. It stands by itself." : "You put it down.";
				case "open": case "unlock": case "force": case "break": case "hit": case "kick": return Open(a, polite, verb);
				case "say": case "shout": case "whisper": case "ask": case "tell": case "sing": case "knock": case "talk": case "speak": case "greet": case "please": return Say(raw, polite || verb == "please", a);
				case "use": case "tie": case "combine": case "fish": case "attach": case "join": case "polish": case "rub": case "clean": case "shine": case "hook": case "tickle": case "feed": case "give": case "offer": case "show": case "swap": case "trade": case "unscrew": case "bend": case "hold": case "attack":
					if (verb == "unscrew" || verb == "use" && a == "jar" && b.Length == 0) return Unscrew(); if (verb == "fish" && a.Length == 0) a = "hook"; if (verb == "tickle") return a == "crab" ? "The crab is not in the mood." : a == "gull" ? "The gull is not in the mood either." : a == "rolf" ? Has("feather") ? "Rolf laughs in his sleep: \"Not the herring, Mathilda!\" He sleeps on." : "With what? Something light and white would be the thing." : "Nobody laughs.";
					if (verb == "polish" || verb == "rub" || verb == "clean" || verb == "shine") return Polish(a, b); if (verb == "feed" && b.Length == 0) return Use("anchovy", a); if (a.Length == 0) return "With what?"; if (b.Length == 0) return Alone(verb, a); if (things.Contains(b) && !things.Contains(a)) { string t = a; a = b; b = t; } return Use(a, b);
				case "wake": case "shake": return a == "rolf" || a.Length == 0 && Room == "hut" ? Wake() : "It is as awake as it will ever be.";
				case "eat": case "drink": case "taste": case "slurp": return Eat(a);
				case "jump": return "You jump. The raft jumps too, a little later."; case "sleep": return Room == "hut" ? "There is one hammock, and it is full of Rolf." : "Not on an empty stomach."; case "wait": case "z": return "Time passes. The soup notices."; case "dance": return "You dance. A dolphin looks away."; case "smell": case "sniff": return Has("sock") && a == "sock" ? "For a moment you see your whole life. It was mostly soup." : "Salt, tar and soup."; case "thanks": case "thank": return "How nice of you."; case "quit": case "exit": return "The cross up there does that. The story stays where it is."; case "hello": case "hi": return Say(raw, polite, a);
			}
			return new[] { "You try to " + PcFont.Fit(verb, 90) + ", but nobody on this raft knows how that goes. (HELP says what you can do.)", "That word went overboard long ago. (HELP lists some that are left.)", "The soup and you look at each other. That didn't work. (Try HELP.)" }[Moves % 3];
		}

		string Go(string to)
		{
			Moves = Math.Min(99999, Moves + 1); switch (to) { case "n": to = "north"; break; case "s": to = "south"; break; case "e": to = "east"; break; case "w": to = "west"; break; case "u": to = "up"; break; case "d": to = "down"; break; case "outside": case "out": to = Room == "hut" ? "deck" : to; break; } string next = null;
			if (to == "boat" || to == "buoy" || Room == "buoy" && (to == "raft" || to == "deck" || to == "west" || to == "home" || to == "back" || to == "")) { if (Room == "buoy") { Room = "stern"; return "You row home over the long blue swell.\n\n" + Look(); } return Row(); }
			switch (Room) { case "deck": next = to == "north" || to == "bow" ? "bow" : to == "south" || to == "stern" ? "stern" : to == "west" || to == "hut" ? "hut" : to == "up" || to == "mast" ? "mast" : null; break; case "hut": next = to == "east" || to == "deck" || to == "" ? "deck" : null; break; case "bow": next = to == "south" || to == "deck" || to == "" ? "deck" : null; break; case "stern": next = to == "north" || to == "deck" || to == "" ? "deck" : null; if (to == "east") return Row(); break; case "mast": next = to == "down" || to == "deck" || to == "" ? "deck" : null; break; }
			if (next == null) { if (rooms.Contains(to) && to != Room) return "First back to the deck, from there it is a step."; return to.Length == 0 ? "Where to?" : "That way there is only sea, and the sea has a fin in it."; } Room = next; return Look();
		}
		string Row()
		{
			if (Room == "buoy") return "You are there already."; if (Room != "stern") return "The boat lies at the stern."; if (!Did("crab")) return "The crab lifts one claw, slowly, and looks at your ankle. The boat stays where it is."; if (!Has("oar")) return "The boat is free, but there is nothing to row it with. You tried your hands once. It took a week.";
			done.Add("boat"); Room = "buoy"; return "You row east. The raft gets small, the dong gets loud.\n\n" + Look();
		}
		bool Seen(string t) { return Has(t) || Here(t); }
		string Examine(string a)
		{
			if (things.Contains(a) && Seen(a)) switch (a) { case "sock": return "Rolf's left sock. Rough as sandpaper; it would take the rust off an anchor."; case "string": return "Strong enough for a barrel, if there were something at the end of it that grips."; case "nail": return "Bent like a hook. Somebody hit it twice and gave up."; case "hook": return "A bent nail on a string. It would catch something that bobs."; case "oar": return "One oar. You will go in circles, but in the right direction."; case "anchovy": return "One anchovy, in oil. Somewhere a crab's heart beats faster."; case "jar": return "It held cloudberry jam in better days. The tin lid can be unscrewed."; case "lid": return "Dull and grey. Under the grey something wants to shine."; case "mirror": return "You could signal the moon with it."; case "spoon": return "Your spoon! A little beak-marked, but yours."; default: return "Light, white, and it tickles."; }
			switch (Room + ":" + a)
			{
				case "deck:soup": return Has("spoon") ? "Ready to EAT. " + (Did("woke") ? "Rolf holds out the bowls." : "There is a lot of it, for one.") : "Tuesday's soup. Thick, golden, and out of reach for somebody without a spoon."; case "deck:prints": case "deck:hook": return "Three toes, webbed. They lead to the edge of the raft and stop there, as if somebody had taken off."; case "deck:mast": return "It goes up. So could you.";
				case "hut:rolf": return Did("woke") ? "He smiles at the thought of soup." : "He won't wake up for less than soup, he always says."; case "hut:hammock": return Did("woke") ? "Empty at last." : "Mostly Rolf."; case "hut:saying": return "In poker-work: \"NOTHING ON THIS RAFT OPENS TO A FORCEFUL HAND. TRY THE LITTLE WORD.\""; case "hut:chest": return Did("chest") ? "It is empty but for the smell of tar." : "It isn't locked. Rolf never locks anything, he only forgets where it is.";
				case "bow:barrel": return Did("please") ? "Open and empty." : Did("barrel") ? "Smooth all round. A small brass PLATE says something." : "Number thirteen. It bobs two arm's lengths away. Something with a hook would get it."; case "bow:plate": return Did("barrel") ? "\"I open for nobody who doesn't ask nicely.\"" : "You see a glint of brass on the thirteenth barrel, too far away to read.";
				case "stern:crab": return Did("crab") ? "It sits under the rudder with its anchovy and wishes you well." : "It is the size of a hat and twice as stubborn. Its stomach rumbles."; case "stern:boat": return "Room for one, and a spoon."; case "stern:rope": return Did("crab") ? "Free." : "Under the crab."; case "stern:rudder": return "It points to wherever you are going anyway.";
				case "mast:buoy": case "mast:gull": return Did("swap") ? "The gull admires itself." : "The gull is polishing something long and silver on its chest. That is a SPOON."; case "buoy:gull": return Did("swap") ? "It has eyes only for itself." : "It looks at the spoon, then at you, then at the spoon. It loves what shines. If something shone MORE..."; case "buoy:nest": return "Everything in it glitters. This gull has taste."; case "buoy:spoon": return "There it is, under a big yellow foot."; case "buoy:buoy": return "Dong.";
			}
			return things.Contains(a) || a == "rolf" || a == "gull" || a == "crab" || a == "barrel" || a == "chest" || a == "soup" ? "You don't see that here." : "Nothing special about it, or nothing at all.";
		}
		string Take(string verb, string a, string b)
		{
			if (verb == "row" || verb == "launch" || verb == "board" || a == "boat") { if (Room != "stern" && Room != "buoy") return "The boat lies at the stern."; return Room == "buoy" ? Go("raft") : Row(); }
			if (a == "rope" || verb == "untie") return Room != "stern" ? "There is nothing to untie here." : Did("crab") ? "It is free already. GO EAST, or just ROW." : "Your fingers come near the rope. The crab comes near your fingers. You stop."; if (a.Length == 0) return "Take what?"; if (a == "all" || a == "everything") { List<string> all = things.Where(t => Here(t)).ToList(); if (all.Count == 0) return "There is nothing here to put in a pocket."; foreach (string t in all) where[t] = "me"; return "You take " + And(all.Select(t => named[t]).ToList()) + "."; }
			if (a == "spoon" && Room == "buoy" && !Did("swap")) return "You reach for the spoon. The gull reaches for you. The gull is quicker."; if (a == "feather" && Room == "buoy") return "The gull needs those."; if (a == "barrel" && Room == "bow" && !Did("barrel")) return Has("hook") ? Use("hook", "barrel") : "You stretch out your arm. The barrel bobs out of reach and stops there. It is doing this on purpose.";
			if (things.Contains(a)) { if (Has(a)) return "You have it already."; if (!Here(a)) return a == "spoon" ? "If only." : "You don't see that here."; where[a] = "me"; return a == "nail" ? "You wiggle it, it squeaks, it is yours. It is bent like a hook." : a == "sock" ? "You take the sock. It takes you too, in a way." : "Taken: " + named[a] + "."; }
			switch (Room + ":" + a) { case "deck:soup": return "The pot is hot, and you want to eat the soup, not wear it."; case "hut:rolf": return "He is heavier than he looks, and he looks heavy."; case "stern:crab": return "You take the crab. The crab takes your finger. You both let go."; case "buoy:gull": return "It would be the start of a long and noisy friendship."; case "hut:chest": return "Too heavy. What is in it may be lighter."; case "buoy:nest": return "You aren't a thief. That is the gull's job."; } return "You can't take that.";
		}
		string Open(string a, bool polite, string verb)
		{
			if (a == "chest" && Room == "hut") { if (Did("chest")) return "It is open."; done.Add("chest"); where["string"] = "hut"; return "The chest creaks open. In it lies, all alone, a piece of STRING. Rolf mumbles: \"Knew I had one.\""; }
			if (a == "barrel" && Room == "bow") { if (!Did("barrel")) return "It is out there. You are in here."; if (Did("please")) return "It is open."; if (polite) return Please(); return verb == "open" ? "You find nothing to hold on to. From inside the barrel comes a small offended cough." : "Bonk. The barrel is unimpressed. A small brass plate glints reproachfully."; } if (a == "jar" || a == "lid") return Unscrew(); if (a == "anchovy") return "Better leave it shut until you know who it is for."; return a.Length == 0 ? "Open what?" : "That doesn't open.";
		}
		string Please() { done.Add("please"); where["oar"] = "bow"; where["anchovy"] = "bow"; return "\"Well, since you ask,\" says the barrel, and its lid pops up. Inside lie an OAR and a TIN with an anchovy. Nobody else is in there. You decide not to think about it."; }
		string Say(string raw, bool polite, string a)
		{
			if (Room == "bow" && Did("barrel") && !Did("please")) return polite ? Please() : raw.StartsWith("knock", StringComparison.Ordinal) ? "You knock. \"Occupied!\" says the barrel. Its brass plate gleams." : "The barrel listens. It is waiting for something nicer."; if (raw.StartsWith("knock", StringComparison.Ordinal)) return "Knock, knock. Nobody asks who is there."; if (raw.StartsWith("sing", StringComparison.Ordinal)) return Room == "hut" && !Did("woke") ? "You sing along with Rolf's snoring. It makes a fine duet." : "You sing. Far away, something sings back, a little flat.";
			if (Room == "hut") return Did("woke") ? "\"Soup,\" says Rolf. It says everything." : "\"Mmf,\" says Rolf. \"Wake me when there's soup.\""; if (Room == "stern" && !Did("crab")) return "The crab clicks once. That means: food first."; if (Room == "buoy") return "\"Mine!\" says the gull. It is the only word it knows."; return polite ? "Very polite. Somebody ought to hear it who cares for such things." : "Your words drift off to leeward.";
		}
		string Unscrew() { if (where["jar"] == "-" || where["lid"] != "-" || where["mirror"] != "-") return "The lid is off already."; if (!Seen("jar")) return "You don't have a jar."; where["lid"] = "me"; return "The tin LID comes off with a plop. It is dull and grey, but there is metal under there. The jar keeps the smell of jam."; }
		string Polish(string a, string b) { if (a == "sock") { a = b; b = "sock"; } if (a == "jar") return "The jar gets clean. What about its tin lid?"; if (a == "mirror") return "If it shone any more you would need a permit."; if (a != "lid") return "It gets no better."; if (!Has("lid")) return "You don't have it."; if (!Has("sock")) return "With your sleeve it gets warm, not bright. It wants something really rough."; return Use("sock", "lid"); }
		string Alone(string verb, string a)
		{
			if (!things.Contains(a) || !Has(a)) return things.Contains(a) ? "You don't have that." : a == "barrel" ? Open("barrel", false, "use") : a == "boat" ? Row() : "That doesn't work by itself.";
			switch (a) { case "hook": return Room == "bow" ? Use("hook", "barrel") : "You swing it round your head. It looks good. There is nothing to catch here."; case "oar": return Room == "stern" || Room == "buoy" ? Take("row", "boat", "") : "You row the air. The air doesn't mind."; case "anchovy": return Room == "stern" ? Use("anchovy", "crab") : "Who here likes anchovies? Not you."; case "mirror": return Room == "buoy" ? Use("mirror", "gull") : "A spot of light dances over the sea. Far out on the buoy, a gull turns its head."; case "spoon": return Room == "deck" ? Eat("soup") : "Not without soup."; case "feather": return "It tickles."; case "sock": return "No. Not on your foot."; }
			return verb == "tie" || verb == "bend" ? "To what?" : "On what?";
		}
		string Use(string a, string b)
		{
			if (!things.Contains(a) || !Has(a)) return things.Contains(a) ? "You don't have that." : "That doesn't help."; string p = a + "+" + b, q = b + "+" + a; Func<string, bool> both = s => p == s || q == s;
			if (both("nail+string")) { if (!Has("nail") || !Has("string")) return "You need to hold both."; where["nail"] = where["string"] = "-"; where["hook"] = "me"; done.Add("hooked"); return "Three knots and a word you don't say in front of Rolf: now you have a NAIL ON A STRING. Fishermen would weep. It will do."; }
			if (both("sock+lid") || both("sock+mirror")) { if (where["lid"] == "-") return "It shines already."; if (!Has("sock") || !Has("lid")) return "You need to hold both."; where["lid"] = "-"; where["mirror"] = "me"; done.Add("polish"); return "You rub. The sock growls, the lid squeals, the grey comes off, and suddenly there is a second sun on the raft. The LID SHINES."; }
			if (both("hook+barrel") || both("string+barrel") || both("nail+barrel")) { if (Room != "bow") return "The barrel is at the bow."; if (Did("barrel")) return "It is on board already."; if (a != "hook") return a == "string" ? "The string slides off. It lacks something that grips." : "The nail is as long as a finger. The barrel is two arms away."; done.Add("barrel"); return "You throw. You miss. You throw. You hook a gull's lunch. You throw - and the thirteenth BARREL comes on board with a grumble. It has a small brass PLATE."; }
			if (b == "crab") { if (Room != "stern") return "The crab is at the stern."; if (Did("crab")) return "It has all it needs."; if (a != "anchovy") return a == "sock" ? "The crab sniffs at the sock and turns two shades paler. It doesn't move, though. Perhaps it can't." : "The crab isn't interested. Its stomach rumbles."; where["anchovy"] = "-"; done.Add("crab"); return "You open the tin. The crab unfolds, takes the anchovy with both claws, bows, and walks sideways under the rudder. The ROPE is free."; }
			if (b == "gull") { if (Room != "buoy") return "The gull is out on the buoy."; if (Did("swap")) return "It doesn't even look up."; if (a == "lid") return "The gull looks at the dull lid, then at you, with pity. Its spoon shines more."; if (a == "anchovy") return "\"Mine!\" It swallows it whole in its mind, but its foot stays on the spoon."; if (a != "mirror") return "The gull yawns. That doesn't shine."; where["mirror"] = "-"; where["spoon"] = "me"; done.Add("swap"); return "You hold up the lid. The gull sees the most beautiful gull in the world. It takes one step towards it, and another, and its foot comes off the spoon.\n\nYou have THE SPOON."; }
			if (b == "spoon" && Room == "buoy") return Use(a, "gull"); if (b == "rolf") { if (Room != "hut") return "Rolf is in the hut."; return a == "feather" ? Do("tickle rolf") : a == "sock" ? "You give the sock back to Rolf. He puts it under his head. After a moment his nose hands it back to you." : a == "spoon" ? Wake() : "\"Mmf,\" says Rolf, and gives it back."; } if (b == "boat" && a == "oar") return Row(); if (b == "soup") return a == "spoon" ? Eat("soup") : a == "oar" ? "An oar is not a spoon. You did think about it, though." : a == "jar" ? "It is boiling hot, the jar is thin, and you are fond of your fingers. Soup is eaten with a spoon." : "That goes nowhere near the soup."; if (b == "hook" && a == "spoon") return "Hanging it back on its hook feels right. But first: soup."; if (b == "jar" && a == "lid") return "You could screw it back on, but it was meant for more."; return "That doesn't go together.";
		}
		string Wake() { if (Room != "hut") return "Rolf is in the hut."; if (Did("woke")) return "He is awake. It shows, slightly."; if (!Has("spoon")) return "\"Is there soup?\" mumbles Rolf. There isn't, not without a spoon. He snores on."; done.Add("woke"); return "You hold the spoon under his nose. One eye opens. \"Soup,\" says Uncle Rolf, and he stands on the floor with two bowls in his hands. Nobody saw him move."; }
		string Eat(string a)
		{
			if (a == "anchovy" && Has("anchovy")) return "You don't like anchovies. Nobody does, except..."; if (a == "sock") return "Things aren't that bad yet."; if (a != "soup" && a.Length > 0) return "That isn't soup."; if (Room != "deck") return "The soup is on the deck."; if (!Has("spoon")) return "You bend over the pot. It is boiling. You need the spoon.";
			if (!Did("woke")) { done.Add("end"); return "You eat the soup. All of it, alone, with your own spoon, and it is as good as it smelled.\n\nIn the hut the snoring stops. \"Is there soup?\" asks a sleepy voice.\n\nThere was.\n\nTHE END (" + Points + " of 100 points, " + Moves + " moves. It could have ended better, for two.)"; }
			done.Add("best"); return "One spoon for you, one spoon for Rolf, one spoon for you. Nobody says a word until the pot is empty.\n\n\"Mathilda never made it like that,\" says Rolf. Then he takes the spoon, licks it, and hangs it on its hook.\n\nFar out on the buoy somebody is looking at a very handsome gull.\n\nTHE END (" + Points + " of 100 points, " + Moves + " moves.)";
		}
		string Hint()
		{
			hints++; if (Over) return "There is nothing left to do but the dishes."; if (Did("swap")) return !Did("woke") ? "You have the spoon! It is a lot of soup for one, though." : "Soup. Deck. Eat."; if (where["spoon"] == "-" && Room == "buoy" && Has("mirror")) return "Show the gull something that shines more than a spoon."; if (!Did("chest")) return "Look round the hut. Rolf never locks anything."; if (!Did("hooked")) return where["nail"] == "mast" ? "The mast is worth the climb." : "Something bent and something long would make something useful."; if (!Did("barrel")) return "The thirteenth barrel would like to be caught, at the bow.";
			if (!Did("please")) return "READ the PLATE on the barrel. The board in the hut knows it too."; if (!Did("crab")) return "Somebody at the stern is hungry."; if (!Did("polish")) return where["lid"] == "-" ? "The jam jar in the hut has a lid." : "The lid is dull. What on this raft is as rough as sandpaper?"; return Has("oar") ? "You have an oar, a free boat and a shining lid. East!" : "You will need the oar from the barrel.";
		}
	}

	/// <summary>The window of the story: what was told, and a line to type on.</summary>
	public sealed class PcTale : PcWindow
	{
		const int Rows = 22; PcTaleGame game; string seen; readonly List<string> told = new List<string>(); int top; readonly PcField line = new PcField("") { Most = 60 }; readonly List<string> typed = new List<string>(); int back;
		public PcTale() { Icon = "tale"; Title = "The Last Spoon"; W = 420; H = Rows * 12 + 46; Menus.Add(new PcMenu("Story", () => new List<PcItem> { new PcItem("What can I do?", () => Go("help")), new PcItem("A hint", () => Go("hint")), new PcItem { Line = true }, new PcItem("From the beginning...", () => Os.Say(this, "The Last Spoon", "ask", "Tell the story from the beginning, for everybody on the raft?", new PcItem("Yes", Anew), new PcItem("No", null))), new PcItem("Close", () => Os.Close(this)) })); }
		public PcTaleGame Game { get { if (game == null) Begin(); return game; } }
		void Tell(string s, bool mine = false) { foreach (string part in s.Split('\n')) foreach (string l in part.Length == 0 ? new List<string> { "" } : PcFont.Lines(part, W - 44)) told.Add((mine ? "\u0001" : "") + l); while (told.Count > 400) told.RemoveAt(0); top = Math.Max(0, told.Count - Rows); if (Os != null) Os.Dirty(); }
		void Begin() { seen = Os.Host.Kept(PcTaleGame.Key) ?? ""; game = PcTaleGame.Read(seen); told.Clear(); if (seen.Length == 0) foreach (string s in PcTaleGame.Opening) Tell(s); else { Tell(PcTaleGame.Title); Tell("The story so far: " + game.Points + " of 100 points, " + game.Moves + " moves. " + game.Do("i")); Tell(""); } Tell(game.Look()); Tell(""); if (seen.Length == 0) { Tell("(Type what you want to do and press Enter. HELP tells you more.)"); Tell(""); } }
		void Anew() { var g = new PcTaleGame(); seen = g.Text(); Os.Host.Keep(PcTaleGame.Key, seen); game = g; told.Clear(); foreach (string s in PcTaleGame.Opening) Tell(s); Tell(g.Look()); Tell(""); }
		public void Go(string what)
		{
			PcTaleGame g = Game; what = (what ?? "").Trim(); if (what.Length > 0) { typed.Remove(what); typed.Add(what); if (typed.Count > 30) typed.RemoveAt(0); } back = 0; int had = g.Points; Tell("> " + what, true); string s = g.Do(what); Tell(s); if (g.Points > had && !g.Over) { Tell("[" + g.Points + " points]"); Os.Host.Sound(PcSound.Eat); } if (g.Over && had != g.Points) Os.Host.Sound(PcSound.Win); Tell(""); string t = g.Text(); if (t != seen) { seen = t; mine.Add(t); if (mine.Count > 20) mine.RemoveAt(0); Os.Host.Keep(PcTaleGame.Key, t); }
		}
		readonly List<string> mine = new List<string>();
		public override void Reread() { if (game == null) return; string s = Os.Host.Kept(PcTaleGame.Key) ?? ""; if (s == seen || mine.Contains(s)) return; mine.Clear(); seen = s; game = PcTaleGame.Read(s); Tell("(Somebody else on the raft goes on with the story.)"); Tell(game.Look()); Tell(""); }
		public override void Type(char c) { line.Type(c); }
		public override void Press(PcKey k) { if (k == PcKey.Enter) { string s = line.Text; line.Text = ""; line.At = 0; line.All = false; Go(s); } else if (k == PcKey.PageUp) Turn(-Rows + 2); else if (k == PcKey.PageDown) Turn(Rows - 2); else if (k == PcKey.Up || k == PcKey.Down) { if (typed.Count == 0) return; back = Math.Max(0, Math.Min(typed.Count, back + (k == PcKey.Up ? 1 : -1))); line.Text = back == 0 ? "" : typed[typed.Count - back]; line.At = line.Text.Length; line.All = false; } else line.Press(k, Os); }
		void Turn(int by) { top = Math.Max(0, Math.Min(Math.Max(0, told.Count - Rows), top + by)); }
		public override void Wheel(int by) { Turn(-3 * by); }
		public override void Down(int x, int y, int b, bool twice) { if (y >= H - 30) line.Down(x - 26); else if (x >= W - 24) Turn(y < H / 2 ? -5 : 5); }
		public override string Hand(int x, int y) { return y >= H - 30 && y < H - 8 && x > 20 ? "text" : null; }
		public override bool Tick(float dt) { return Front && line.Tick(dt); }
		public override void Draw(PcScreen g)
		{
			PcTaleGame q = Game; int ph = Rows * 12 + 8; g.Fill(4, 4, W - 8, ph, 0x14181C); g.Sunken(4, 4, W - 8, ph); for (int i = 0; i < Rows && top + i < told.Count; i++) { string s = told[top + i]; bool mine = s.Length > 0 && s[0] == '\u0001'; if (mine) s = s.Substring(1); g.Text(12, 9 + i * 12, s, mine ? 0xF8D038 : s.StartsWith("[", StringComparison.Ordinal) ? 0x58D07C : 0xE4E0D0); } PcLists.Bar(g, W - 20, 4, ph, top, told.Count, Rows);
			g.Text(10, H - 21, ">", 0, true); line.Draw(g, 22, H - 27, W - 120, Front); g.Right(W - 8, H - 21, q.Points + " points", PcLook.Shade);
		}
	}
}
