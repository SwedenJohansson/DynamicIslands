using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DynamicIslands.Editor
{
	/// <summary>Numbers by chance that are the same for everybody with the same seed (.NET's own Random isn't promised to be).</summary>
	public sealed class PzDice
	{
		uint s;
		public PzDice(uint seed) { unchecked { s = seed * 2654435761u ^ 0x9E3779B9u; } if (s == 0) s = 1; for (int i = 0; i < 5; i++) Raw(); }
		public static uint Mix(uint a, int b, int c) { unchecked { uint h = a ^ 0x811C9DC5u; h = (h ^ (uint)b * 73856093u) * 16777619u; h ^= h >> 15; h = (h ^ (uint)c * 19349663u) * 16777619u; return h ^ h >> 13; } }
		uint Raw() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
		public int Next(int n) { return (int)(Raw() % (uint)n); }
		public int Next(int from, int to) { return from + Next(to - from); }
		public bool Half { get { return (Raw() >> 7 & 1) == 0; } }
		public void Shuffle<T>(IList<T> l) { for (int i = l.Count - 1; i > 0; i--) { int k = Next(i + 1); T t = l[i]; l[i] = l[k]; l[k] = t; } }
		public T Of<T>(IList<T> l) { return l[Next(l.Count)]; }
	}

	/// <summary>Words the players write, and how they are carried: letters that mean something in a saved line are escaped.</summary>
	public static class PzText
	{
		public static string Esc(string s) { var b = new StringBuilder(); foreach (char c in s ?? "") if (c < 128 && char.IsLetterOrDigit(c)) b.Append(c); else b.Append('%').Append(((int)c).ToString("X4")); return b.ToString(); }
		public static string Un(string s)
		{
			var b = new StringBuilder(); s = s ?? ""; for (int i = 0; i < s.Length; i++) { int n; if (s[i] == '%' && i + 4 < s.Length && int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n)) { b.Append((char)n); i += 4; } else b.Append(s[i]); }
			return b.ToString();
		}
		static readonly string[] ones = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" }, tens = { "-", "-", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };
		static List<string> Words(string s) { var l = new List<string>(); var b = new StringBuilder(); bool digit = false; foreach (char c in (s ?? "").ToLowerInvariant() + " ") { if (c == '\'') continue; bool good = char.IsLetterOrDigit(c), d = char.IsDigit(c); if (b.Length > 0 && (!good || d != digit)) { l.Add(b.ToString()); b.Length = 0; } if (good) { digit = d; b.Append(c); } } return l; }
		/// <summary>Every number in it, written in digits or in words ("three hundred and fifteen").</summary>
		public static List<int> Numbers(string s)
		{
			var r = new List<int>(); int now = -1; Action end = () => { if (now >= 0) r.Add(now); now = -1; };
			foreach (string w in Words(s))
			{
				int n; if (int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out n)) { end(); r.Add(n); continue; }
				int o = Array.IndexOf(ones, w), t = Array.IndexOf(tens, w);
				if (o >= 0) { if (now > 0 && (now % 100 == 0 || o < 10 && now % 10 == 0 && now % 100 >= 20)) now += o; else { end(); now = o; } }
				else if (t >= 0) { if (now > 0 && now % 100 == 0) now += t * 10; else { end(); now = t * 10; } }
				else if (w == "hundred") now = Math.Max(1, now) * 100; else if (w != "and" || now < 0) end();
			}
			end(); return r;
		}
		/// <summary>Only what counts: no capitals, no spaces, no "the", no plural.</summary>
		public static string Bare(string s)
		{
			List<string> w = Words(s); while (w.Count > 1 && Array.IndexOf(new[] { "the", "a", "an", "it", "is", "its", "my", "your", "our" }, w[0]) >= 0) w.RemoveAt(0); return string.Concat(w.Select(One).ToArray());
		}
		static string One(string w) { int n = Array.IndexOf(ones, w); if (n >= 0) return n.ToString(CultureInfo.InvariantCulture); if (w.Length > 4 && w.EndsWith("ies", StringComparison.Ordinal)) return w.Substring(0, w.Length - 3) + "y"; return w.Length > 3 && w[w.Length - 1] == 's' && w[w.Length - 2] != 's' ? w.Substring(0, w.Length - 1) : w; }
		public static bool Same(string said, params string[] right) { string a = Bare(said); return a.Length > 0 && right.Any(r => Bare(r) == a); }
	}

	/// <summary>What the hand does (tests): in the level's own dots.</summary>
	public interface IPzHand
	{
		void Click(int x, int y, int button = 0);
		void Drag(int x0, int y0, int x1, int y1);
		void Write(string s);
		void Key(PcKey k);
	}

	/// <summary>
	/// One lock. What is on it changes only by moves (short words), the same in every game: the host plays each move and tells the result, a player's own
	/// game plays it at once and is put right. Its picture is 512 x 308 dots.
	/// </summary>
	public abstract class PzLevel
	{
		public const int W = 512, H = 308;
		public int No; public string Title = "", Text = "", After = ""; public string[] Hints = new string[3];
		/// <summary>The world's own number, and which form of the riddle it is now (some change after a wrong answer).</summary>
		public uint Seed; public int Variant, Tries; public bool Solved;
		/// <summary>Where the player's moves go, and the desktop round it (null: nobody looks).</summary>
		public Action<string> Send; public PcOs Os; public PcWindow Win;
		protected PzDice Dice(int more = 0) { return new PzDice(PzDice.Mix(Seed, No * 64 + more, Variant)); }

		/// <summary>From the beginning, in its present form.</summary>
		protected abstract void Start();
		protected abstract string Body();
		protected abstract bool Take(string body);
		/// <summary>A move. False: nothing happened.</summary>
		protected abstract bool Do(string move);
		public abstract void Draw(PcScreen g);
		public virtual void Down(int x, int y, int button, bool twice) { }
		public virtual void Move(int x, int y) { }
		public virtual void Up(int x, int y, int button) { }
		public virtual void Press(PcKey k) { }
		public virtual void Type(char c) { } public virtual void Wheel(int by) { }
		public virtual bool Tick(float dt) { return false; }
		public virtual void Gone() { }
		/// <summary>Under the picture, when there is nothing else to say.</summary>
		public virtual string Foot { get { return ""; } }

		/// <summary>The moves that open it, worked out from what is on it now; asked for one by one, each after the one before was played.</summary>
		public abstract IEnumerable<string> Answer();
		/// <summary>The hand's work for one move.</summary>
		public abstract void Hand(IPzHand h, string move);
		/// <summary>Moves with which it must stay shut.</summary>
		public virtual IEnumerable<string> Wrong() { yield break; }

		public void Begin(uint seed) { Seed = seed; Variant = 0; Tries = 0; Solved = false; Start(); }
		/// <summary>True: something happened. "!" is the reset button: exactly as it was at its start, whatever has become of it.</summary>
		public bool Play(string move) { if (Solved || string.IsNullOrEmpty(move)) return false; if (move == "!") { Begin(Seed); return true; } try { return Do(move); } catch (FormatException) { return false; } catch (OverflowException) { return false; } catch (ArgumentException) { return false; } catch (IndexOutOfRangeException) { return false; } }
		public string Save() { return N(Variant) + ";" + (Solved ? "1" : "0") + ";" + N(Tries) + ";" + Body(); }
		/// <summary>False: it can't be read, and the level begins again.</summary>
		public bool Load(string s)
		{
			string[] f = (s ?? "").Split(new[] { ';' }, 4); int v, t; if (f.Length < 4 || !int.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out v) || !int.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out t)) { Begin(Seed); return false; }
			bool good; try { Variant = v; Tries = t; Solved = false; Start(); good = Take(f[3]); } catch (Exception) { good = false; }
			if (!good) { Begin(Seed); return false; } Solved = f[1] == "1"; return true;
		}
		protected void Act(string move) { if (Send != null && !Solved) Send(move); }
		/// <summary>A wrong answer; change: the riddle takes another form, so that trying them all leads nowhere.</summary>
		protected bool Miss(bool change = false) { Tries++; if (change) { Variant++; Start(); } return true; }
		protected static string N(int i) { return i.ToString(CultureInfo.InvariantCulture); }
		protected static int I(string s) { return int.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); }
		protected void Sound(PcSound s) { if (Os != null) Os.Host.Sound(s); }
		protected static bool In(int x, int y, int bx, int by, int bw, int bh) { return x >= bx && y >= by && x < bx + bw && y < by + bh; }
	}

	/// <summary>
	/// How far the world has come: which locks are open, what is on the next one, hints, who opened what. One line of letters for the world's file and the other players.
	/// Only the host's copy is ever played on (Hear).
	/// </summary>
	public sealed class PzBook
	{
		public const int Locks = 20;
		public uint Seed; public int Done, Seconds, Shown, Hints; public string State = "", Last = "", By = "";
		/// <summary>The chest was opened: how old the world was then (hours), and at which computer (its block); 0: not yet.</summary>
		public float ChestAt; public uint ChestBy;
		public readonly Dictionary<string, int> Keys = new Dictionary<string, int>();
		/// <summary>The last move heard of each player: what they did themselves meanwhile is played again on top.</summary>
		public readonly Dictionary<string, int> Heard = new Dictionary<string, int>();
		public bool All { get { return Done >= Locks; } }
		/// <summary>Seconds on one lock before the first, second and third hint.</summary>
		public static readonly int[] HintAfter = { 90, 240, 480 };
		public int HintIn { get { return Shown >= 3 ? -1 : Math.Max(0, HintAfter[Shown] - Seconds); } }

		static readonly CultureInfo Inv = CultureInfo.InvariantCulture; const int Players = 16;
		public string Text()
		{
			return string.Join("|", new[] { "1", Seed.ToString(Inv), Done.ToString(Inv), Seconds.ToString(Inv), Shown.ToString(Inv), Hints.ToString(Inv), ChestAt.ToString("0.###", Inv), ChestBy.ToString(Inv), PzText.Esc(By), Pairs(Keys), Pairs(Heard), State, Last });
		}
		static string Pairs(Dictionary<string, int> d) { return string.Join(",", d.Select(k => PzText.Esc(k.Key) + ":" + k.Value.ToString(Inv)).ToArray()); }
		static void Pairs(string s, Dictionary<string, int> d) { d.Clear(); foreach (string p in s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { int c = p.IndexOf(':'), n; if (c > 0 && int.TryParse(p.Substring(c + 1), NumberStyles.None, Inv, out n) && d.Count < Players) d[PzText.Un(p.Substring(0, c))] = n; } }
		/// <summary>Null when it isn't one.</summary>
		public static PzBook Read(string s)
		{
			string[] f = (s ?? "").Split('|'); var b = new PzBook(); if (f.Length < 13 || f[0] != "1" || !uint.TryParse(f[1], NumberStyles.None, Inv, out b.Seed) || !int.TryParse(f[2], NumberStyles.None, Inv, out b.Done) || !int.TryParse(f[3], NumberStyles.None, Inv, out b.Seconds) || !int.TryParse(f[4], NumberStyles.None, Inv, out b.Shown) || !int.TryParse(f[5], NumberStyles.None, Inv, out b.Hints) || !float.TryParse(f[6], NumberStyles.Float, Inv, out b.ChestAt) || !uint.TryParse(f[7], NumberStyles.None, Inv, out b.ChestBy)) return null;
			if (b.Done > Locks) return null; b.Shown = Math.Min(3, b.Shown); b.By = PzText.Un(f[8]); Pairs(f[9], b.Keys); Pairs(f[10], b.Heard); b.State = f[11]; b.Last = f[12]; return b;
		}

		/// <summary>
		/// Host: one word of a player: "who|number|what|level|more". What: 0 somebody opened it; m a move; h a hint is asked for; s seconds looked at;
		/// c opens the chest (hours, block). had: the book as it was ("" in a new world). Returns the new one, or null when nothing is to be told.
		/// </summary>
		public static string Join(string had, string came, uint seed)
		{
			PzBook b = string.IsNullOrEmpty(had) ? null : Read(had); if (b == null) b = new PzBook { Seed = seed == 0 ? 1 : seed };
			return b.Hear(came) ? b.Text() : null;
		}
		public bool Hear(string came)
		{
			string[] f = (came ?? "").Split(new[] { '|' }, 5); int no, level, n; if (f.Length < 5 || f[0].Length == 0 || f[0].Length > 100 || f[4].Length > 900 || !int.TryParse(f[1], NumberStyles.None, Inv, out no) || !int.TryParse(f[3], NumberStyles.None, Inv, out level)) return false; string who = PzText.Un(f[0]);
			if (Heard.Count >= Players && !Heard.ContainsKey(who)) Heard.Clear(); Heard[who] = no;
			switch (f[2])
			{
				case "0": return true;
				case "s": if (level != Done + 1 || !int.TryParse(f[4], NumberStyles.None, Inv, out n) || n < 1 || n > 60) return false; Seconds = Math.Min(86400, Seconds + n); return true;
				case "h": if (level != Done + 1 || HintIn != 0) return true; Shown++; Hints++; return true;
				case "c": { string[] a = f[4].Split(','); float at; uint block; if (!All || ChestAt > 0f || a.Length < 2 || !float.TryParse(a[0], NumberStyles.Float, Inv, out at) || !uint.TryParse(a[1], NumberStyles.None, Inv, out block)) return true; ChestAt = Math.Max(.001f, at); ChestBy = block; By = who; return true; }
				case "m":
					if (level != Done + 1 || All) return true; PzLevel l = Now(); if (!l.Play(f[4])) return true; By = who; State = l.Save();
					if (l.Solved) { Last = State; State = ""; Done++; Seconds = 0; Shown = 0; int had; Keys.TryGetValue(who, out had); if (had > 0 || Keys.Count < Players) Keys[who] = had + 1; } return true;
			}
			return false;
		}
		/// <summary>The next lock as it stands (a state that can't be read: from its beginning).</summary>
		public PzLevel Now() { PzLevel l = PzLevels.Make(Math.Min(Locks, Done + 1)); l.Begin(Seed); if (State.Length > 0) l.Load(State); return l; }
		/// <summary>One that is open: as it was left when it is the last one, else anew.</summary>
		public PzLevel Before(int no) { PzLevel l = PzLevels.Make(no); l.Begin(Seed); if (no == Done && Last.Length > 0) l.Load(Last); return l; }
	}
}
