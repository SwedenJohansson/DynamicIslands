using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace DynamicIslands.Editor
{
	/// <summary>A document of the old computer: a text or a painted picture, with its name, where it lies and who saved it last. Never changed once it is on the disk: a changed one is put in its place (PcData.Put).</summary>
	public sealed class PcFile
	{
		public const int Desktop = 0, Documents = 1, Bin = 2;
		public int Id; public bool Picture; public string Name = "", By = ""; /// <summary>From: where it lay before it went to the bin.</summary>
		public int Place, From; /// <summary>Goes up with every save.</summary>
		public int Stamp = 1; public string Text = ""; public byte[] Dots;
		string line;
		public PcFile Copy() { return new PcFile { Id = Id, Picture = Picture, Name = Name, By = By, Place = Place, From = From, Stamp = Stamp, Text = Text, Dots = Dots }; }
		static string N(int i) { return i.ToString(CultureInfo.InvariantCulture); }

		/// <summary>As one line of letters (made once).</summary>
		public string Line
		{
			get
			{
				if (line != null) return line; byte[] raw; if (!Picture) raw = Encoding.UTF8.GetBytes(Text); else { raw = new byte[PcData.PictureW * PcData.PictureH / 2]; for (int i = 0; i < raw.Length; i++) raw[i] = (byte)(Dots[2 * i] << 4 | Dots[2 * i + 1]); }
				return line = string.Join(".", new[] { Picture ? "p" : "t", N(Place), N(From), N(Stamp), PcData.To64(Name), PcData.To64(By), Convert.ToBase64String(PcData.Pack(raw)) });
			}
		}

		/// <summary>Null when the line isn't one.</summary>
		public static PcFile Read(int id, string s)
		{
			string[] f = (s ?? "").Split('.'); int place, from, stamp; if (f.Length != 7 || f[0] != "t" && f[0] != "p" || !Int(f[1], 2, out place) || !Int(f[2], 1, out from) || !Int(f[3], 99999999, out stamp)) return null;
			if (f[6].Length > PcData.PictureMost || f[4].Length > 400 || f[5].Length > 400) return null; var r = new PcFile { Id = id, Picture = f[0] == "p", Place = place, From = from, Stamp = stamp, Name = PcData.FileName(PcData.From64(f[4])), By = PcData.Name(PcData.From64(f[5])) }; if (r.Name.Length == 0) return null;
			byte[] raw = PcData.Unpack(Convert.FromBase64String(f[6]), r.Picture ? PcData.PictureW * PcData.PictureH / 2 : PcData.TextMost * 4); if (raw == null) return null; if (!r.Picture) { r.Text = PcData.Clean(Encoding.UTF8.GetString(raw)); return r; }
			if (raw.Length != PcData.PictureW * PcData.PictureH / 2) return null; r.Dots = new byte[PcData.PictureW * PcData.PictureH]; for (int i = 0; i < raw.Length; i++) { r.Dots[2 * i] = (byte)(raw[i] >> 4); r.Dots[2 * i + 1] = (byte)(raw[i] & 15); } return r;
		}
		internal static bool Int(string s, int most, out int n) { return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n <= most; }
	}

	/// <summary>How the player of a computer likes it: its control panel.</summary>
	public sealed class PcSet
	{
		public const int Themes = 6, Papers = 7, Savers = 4; public static readonly int[] Delays = { 30, 60, 180, 600, 0 };
		public int Theme, Paper, Saver, Delay = 1, Volume = 6; public bool Mute; /// <summary>The number of the painted picture on the desktop; 0: Paper is.</summary>
		public int Own;
		public PcSet Copy() { return (PcSet)MemberwiseClone(); }
		public string Line { get { return string.Join(".", new[] { Theme, Paper, Saver, Delay, Volume, Mute ? 1 : 0, Own }.Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray()); } }
		public static PcSet Read(string s) { if (string.IsNullOrEmpty(s)) return new PcSet(); string[] f = s.Split('.'); int[] most = { Themes - 1, Papers - 1, Savers - 1, 4, 10, 1, PcData.IdMost }; if (f.Length != most.Length) return null; var n = new int[f.Length]; for (int i = 0; i < f.Length; i++) if (!PcFile.Int(f[i], most[i], out n[i])) return null; return new PcSet { Theme = n[0], Paper = n[1], Saver = n[2], Delay = n[3], Volume = n[4], Mute = n[5] == 1, Own = n[6] }; }
	}

	/// <summary>The lists of best results: one book for all the computers of a world.</summary>
	public sealed class PcBook
	{
		public const int BestOf = 5; public sealed class Best { public string Name; public int Value; }
		public sealed class Board { public string Id, Title, Unit; public bool Least; }
		/// <summary>Least time, or most points.</summary>
		public static readonly Board[] Boards = {
			new Board { Id = "m0", Title = "Mines, small", Unit = "s", Least = true }, new Board { Id = "m1", Title = "Mines, medium", Unit = "s", Least = true }, new Board { Id = "m2", Title = "Mines, large", Unit = "s", Least = true }, new Board { Id = "c0", Title = "Patience", Unit = "s", Least = true },
			new Board { Id = "k0", Title = "Snake, slow", Unit = "" }, new Board { Id = "k1", Title = "Snake, normal", Unit = "" }, new Board { Id = "k2", Title = "Snake, fast", Unit = "" },
			new Board { Id = "g0", Title = "Cargo", Unit = "" }, new Board { Id = "b0", Title = "Barnacles", Unit = "" }, new Board { Id = "h0", Title = "Steep Hill", Unit = "" } };
		public static Board BoardOf(string id) { foreach (Board b in Boards) if (b.Id == id) return b; return null; }
		readonly Dictionary<string, List<Best>> best = new Dictionary<string, List<Best>>(); public int Version;
		public IList<Best> In(string board) { List<Best> l; return best.TryGetValue(board, out l) ? l : new List<Best>(); }

		/// <summary>One place a name, the five best. True: it is on the list and better than that name's last.</summary>
		public bool Score(string board, string name, int value)
		{
			Board b = BoardOf(board); if (b == null || value < 0 || value > 999999 || !b.Least && value == 0) return false; name = PcData.Name(name);
			List<Best> l; if (!best.TryGetValue(board, out l)) best[board] = l = new List<Best>();
			Best had = l.FirstOrDefault(x => x.Name == name); if (had != null) { if (b.Least ? had.Value <= value : had.Value >= value) return false; l.Remove(had); }
			int at = l.FindIndex(x => b.Least ? x.Value > value : x.Value < value); if (at < 0) at = l.Count; var n = new Best { Name = name, Value = value }; l.Insert(at, n); if (l.Count > BestOf) l.RemoveRange(BestOf, l.Count - BestOf); Version++; return l.Contains(n);
		}
		public IEnumerable<string> Parts() { return Boards.Where(b => In(b.Id).Count > 0).Select(b => b.Id).ToList(); }
		public string Text(string board) { return string.Join(",", In(board).Select(b => PcData.To64(b.Name) + "." + b.Value.ToString(CultureInfo.InvariantCulture)).ToArray()); }
		public bool Take(string board, string text)
		{
			if (BoardOf(board) == null || text == null || text.Length > 2000) return false; var read = new List<Best>();
			try { foreach (string x in text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { int d = x.LastIndexOf('.'), v; if (d < 0 || !PcFile.Int(x.Substring(d + 1), 999999, out v)) return false; read.Add(new Best { Name = PcData.Name(PcData.From64(x.Substring(0, d))), Value = v }); } } catch (FormatException) { return false; } catch (ArgumentException) { return false; }
			best[board] = new List<Best>(); foreach (Best b in read) Score(board, b.Name, b.Value); Version++; return true;
		}
	}

	/// <summary>
	/// What one old computer keeps (OldComputer): its documents, its settings, and where the icons lie on its desktop. Each is a "part" with a short name and
	/// one line of letters that a world's file and a message can carry (Text, Take): the same check for what comes from a file, a player or the host.
	/// </summary>
	public sealed class PcData
	{
		public const int PictureW = 384, PictureH = 256, TextMost = 8000, NameMost = 20, FileNameMost = 28, FilesMost = 40, IdMost = 9999;
		/// <summary>The longest line of a picture (letters): a very busy one doesn't fit. A drawing takes 1,000 to 6,000. DiskMost: all documents of a computer together.</summary>
		public const int PictureMost = 32000, DiskMost = 64000;
		/// <summary>What one program keeps for the whole world (IPcHost.Keep), and how many such things there are.</summary>
		public const int KeptMost = 6000, KeysMost = 24; public static bool Key(string s) { return !string.IsNullOrEmpty(s) && s.Length <= 12 && s.All(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9'); }

		/// <summary>How the host puts what comes for a key (IPcHost.Keep) together with what it had: (had, came) => what is kept from now on, null: nothing changes. Without one, what came last is kept.</summary>
		public static readonly Dictionary<string, Func<string, string, string>> Join = new Dictionary<string, Func<string, string, string>> { { PcMail.Key, PcMail.Joined }, { PcSeaGame.Key, PcSeaGame.Joined }, { PcTaleGame.Key, (had, came) => { string t = PcTaleGame.Read(came).Text(); return t == came ? t : null; } } };

		public readonly SortedDictionary<int, PcFile> Files = new SortedDictionary<int, PcFile>(); public PcSet Set = new PcSet();
		/// <summary>Where an icon was put on the desktop: by its key (PcThing.Key).</summary>
		public readonly Dictionary<string, int[]> Spots = new Dictionary<string, int[]>();
		public PcBook Book = new PcBook(); /// <summary>Goes up with every change.</summary>
		public int Version;

		public bool Empty { get { return Files.Count == 0 && Spots.Count == 0 && Set.Line == new PcSet().Line; } }
		public PcFile File(int id) { PcFile f; return Files.TryGetValue(id, out f) ? f : null; }
		public IEnumerable<PcFile> In(int place) { return Files.Values.Where(f => f.Place == place); }
		public PcFile Named(int place, string name) { return Files.Values.FirstOrDefault(f => f.Place == place && string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)); }
		public int Used { get { int n = 0; foreach (PcFile f in Files.Values) n += f.Line.Length; return n; } }
		public int NextId { get { for (int i = 1; i <= IdMost; i++) if (!Files.ContainsKey(i)) return i; return 0; } }
		/// <summary>Null: this document has room on the disk (in the place of the one with its number); else why it hasn't.</summary>
		public string NoRoom(PcFile f)
		{
			PcFile had = File(f.Id); if (had == null && Files.Count >= FilesMost) return "The disk holds " + FilesMost + " documents, and it has them all. Empty the recycle bin, or throw something overboard."; if (f.Line.Length > PictureMost) return "There is too much in this picture for the disk. Try it with fewer little dots.";
			return Used - (had != null ? had.Line.Length : 0) + f.Line.Length > DiskMost ? "The disk is full. Empty the recycle bin, or throw a picture overboard." : null;
		}
		public void Put(PcFile f) { Files[f.Id] = f; Version++; }
		/// <summary>A name like this one that is free there: "Shark.txt", "Shark (2).txt".</summary>
		public string Free(int place, string name, int but = 0)
		{
			PcFile f = Named(place, name); if (f == null || f.Id == but) return name; string end = name.LastIndexOf('.') > 0 ? name.Substring(name.LastIndexOf('.')) : "", stem = name.Substring(0, name.Length - end.Length);
			for (int i = 2; ; i++) { string add = " (" + i + ")", s = stem.Length + add.Length + end.Length > FileNameMost ? stem.Substring(0, FileNameMost - add.Length - end.Length).TrimEnd() : stem; f = Named(place, s + add + end); if (f == null || f.Id == but) return s + add + end; }
		}

		/// <summary>One short line without control letters or tags.</summary>
		public static string Name(string s) { var b = new StringBuilder(); foreach (char c in s ?? "") { if (char.IsControl(c) || c == '<' || c == '>') continue; b.Append(c); if (b.Length >= NameMost) break; } string r = b.ToString().Trim(); return r.Length == 0 ? "Sailor" : r; }
		/// <summary>What may be a document's name ("": nothing is left of it).</summary>
		public static string FileName(string s) { var b = new StringBuilder(); foreach (char c in (s ?? "").Trim()) { if (char.IsControl(c) || "\\/:*?\"<>|".IndexOf(c) >= 0) continue; b.Append(c); if (b.Length >= FileNameMost) break; } return b.ToString().Trim(); }
		/// <summary>A text as the notepad keeps it.</summary>
		public static string Clean(string s, int most = TextMost) { var b = new StringBuilder(); foreach (char c in (s ?? "").Replace("\r\n", "\n").Replace('\r', '\n')) { if (c == '\t') { b.Append("  "); continue; } if (char.IsControl(c) && c != '\n' || c == '\uFEFF' || c == '\u200B') continue; b.Append(c); if (b.Length >= most) break; } if (b.Length > 0 && char.IsHighSurrogate(b[b.Length - 1])) b.Length--; return b.ToString(); }

		#region The parts as lines

		/// <summary>Every part there is something in: "c" the settings, "i" the icons, "f12" a document.</summary>
		public IEnumerable<string> Parts() { var l = new List<string>(); if (Set.Line != new PcSet().Line) l.Add("c"); if (Spots.Count > 0) l.Add("i"); foreach (int i in Files.Keys) l.Add("f" + i.ToString(CultureInfo.InvariantCulture)); return l; }

		/// <summary>A part as letters, digits and + / = , . only ("": empty).</summary>
		public string Text(string part)
		{
			if (part == "c") return Set.Line; if (part == "i") return string.Join(",", Spots.Select(s => s.Key + "." + s.Value[0].ToString(CultureInfo.InvariantCulture) + "." + s.Value[1].ToString(CultureInfo.InvariantCulture)).ToArray());
			int id = IdOf(part); PcFile f = id > 0 ? File(id) : null; return f != null ? f.Line : "";
		}
		public static int IdOf(string part) { int i; return part != null && part.Length > 1 && part[0] == 'f' && part[1] != '0' && PcFile.Int(part.Substring(1), IdMost, out i) ? i : -1; }

		/// <summary>Puts a part in. False, and nothing changes, when the line isn't one (a broken file, a tampered message) or there is no room for it.</summary>
		public bool Take(string part, string text)
		{
			try
			{
				text = (text ?? "").Trim(); if (text.Length > PictureMost + 1000) return false;
				if (part == "c") { PcSet s = PcSet.Read(text); if (s == null) return false; Set = s; Version++; return true; }
				if (part == "i")
				{
					var read = new Dictionary<string, int[]>(); if (text.Length > 3000) return false;
					foreach (string x in text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { string[] p = x.Split('.'); int a, b; if (p.Length != 3 || !Key(p[0]) || !PcFile.Int(p[1], 639, out a) || !PcFile.Int(p[2], 479, out b)) return false; read[p[0]] = new[] { a, b }; if (read.Count > 80) return false; }
					Spots.Clear(); foreach (var s in read) Spots[s.Key] = s.Value; Version++; return true;
				}
				int id = IdOf(part); if (id < 0) return false; if (text.Length == 0) { Files.Remove(id); Version++; return true; }
				PcFile f = PcFile.Read(id, text); if (f == null || NoRoom(f) != null) return false; Put(f); return true;
			}
			catch (FormatException) { } catch (InvalidDataException) { } catch (ArgumentException) { }
			return false;
		}

		internal static string To64(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? "")); }
		internal static string From64(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
		internal static byte[] Pack(byte[] b) { using (var m = new MemoryStream()) { using (var d = new DeflateStream(m, CompressionMode.Compress, true)) d.Write(b, 0, b.Length); return m.ToArray(); } }
		/// <summary>Null when there is more in it than there may be.</summary>
		internal static byte[] Unpack(byte[] b, int most) { using (var d = new DeflateStream(new MemoryStream(b), CompressionMode.Decompress)) { var r = new byte[most + 1]; int n = 0, k; while (n < r.Length && (k = d.Read(r, n, r.Length - n)) > 0) n += k; if (n > most) return null; Array.Resize(ref r, n); return r; } }

		#endregion
	}
}
