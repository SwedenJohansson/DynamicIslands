// sculpt.sh hulls : works out the room each raft animal takes in each pose (PetHulls.Make) and writes DynamicIslands/PetHullTable.cs.
using System; using System.IO; using System.IO.Compression; using System.Linq; using System.Text; using System.Threading.Tasks; using DynamicIslands.Editor;
static class Hulls {
  static readonly (string, float)[] Kinds = { ("Dog", 1f), ("Cat", .7f), ("Rabbit", .7f), ("Duck", .45f), ("Parrot", .4f), ("Raccoon", .7f), ("Penguin", .4f), ("Otter", .7f), ("Tortoise", .16f), ("Piglet", .6f) };
  static readonly PetMood[] Poses = { PetMood.Stand, PetMood.Sit, PetMood.Eat, PetMood.Sleep };
  public static int Write(string mod) {
    var jobs = Kinds.SelectMany(k => Poses.Select(p => (k.Item1, k.Item2, p))).ToArray(); var made = new string[jobs.Length];
    Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { using var f = File.OpenRead(Path.Combine(mod, jobs[i].Item1 + ".mon")); using var z = new DeflateStream(f, CompressionMode.Decompress); made[i] = PetHulls.Make(jobs[i].Item1, MonsterShape.Read(z), jobs[i].Item3, jobs[i].Item2); });
    var b = new StringBuilder("using System.Collections.Generic;\n\nnamespace DynamicIslands.Editor\n{\n\t/// <summary>Written by tools/monsters \"sculpt.sh hulls\", not by hand.</summary>\n\tpublic static partial class PetHulls\n\t{\n\t\tpublic static readonly Dictionary<string, string> Table = new Dictionary<string, string>\n\t\t{\n");
    for (int i = 0; i < jobs.Length; i++) { b.Append("\t\t\t{ \"" + jobs[i].Item1 + " " + jobs[i].Item3 + "\", \"" + made[i] + "\" },\n"); int n = (made[i].Length - 5) / 4 * 3 / 4; Console.WriteLine(jobs[i].Item1 + " " + jobs[i].Item3 + ": " + n + " squares"); }
    b.Append("\t\t};\n\t}\n}\n"); File.WriteAllText(Path.Combine(mod, "../PetHullTable.cs"), b.ToString().Replace("\n", "\r\n"), new UTF8Encoding(false)); return 0; }
}
