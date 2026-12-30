using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The points and triangles of one of Raft's own meshes, from Raft's own files on this computer: most of Raft's meshes can't be read while the game runs
	/// (Mesh.isReadable is false), and what the graphics card gives back of a mesh that doesn't bend is all zeros from 16 KB on (UpFetch, CIMeshRead).
	/// Reads the "serialized files" of Unity 2021 (sharedassets0.assets and the like: header, list of objects, Mesh) and the raw data beside them (.resS).
	/// Only looks, never writes; anything that isn't as expected throws, and the caller does without. Uses nothing of Unity: may run beside the game.
	/// </summary>
	public static class RaftMeshFile
	{
		public sealed class Part { public int First, Count, Base; public bool Triangles; }
		public sealed class Raw { public string Name, File; public int Points; public bool Wide; public byte[] Vertices, Index; public List<Part> Parts = new List<Part>(); /// <summary>Per channel (Unity's VertexAttribute): stream, offset, format, dimension.</summary>
			public byte[][] Channels; }

		/// <summary>The mesh of this name with so many points, or null; folder: Raft_Data.</summary>
		public static Raw Find(string folder, string name, int points)
		{
			// (where Raft's items are first, then the rest)
			IEnumerable<string> files = new[] { "sharedassets0.assets", "resources.assets" }.Select(f => Path.Combine(folder, f)).Where(File.Exists); foreach (string f in files) { Raw r = In(f, name, points); if (r != null) return r; }
			foreach (string f in Directory.GetFiles(folder, "sharedassets*.assets").Where(f => Path.GetFileName(f) != "sharedassets0.assets")) { Raw r = In(f, name, points); if (r != null) return r; }
			return null;
		}

		static Raw In(string file, string name, int points)
		{
			using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
			{
				byte[] h = Bytes(f, 0, 48); uint version = Big(h, 8); if (version != 22) throw new InvalidDataException(Path.GetFileName(file) + " is of version " + version); if (h[16] != 0) throw new InvalidDataException("the other way round");
				long data = BigLong(h, 32); byte[] m = Bytes(f, 48, (int)Big(h, 20)); int i = 0; while (m[i] != 0) i++; i += 1 + 4; bool trees = m[i++] != 0; int n = BitConverter.ToInt32(m, i); i += 4; if (trees) throw new InvalidDataException("with type trees"); var kinds = new int[n];
				for (int k = 0; k < n; k++) { kinds[k] = BitConverter.ToInt32(m, i); i += 7 + (kinds[k] == 114 ? 16 : 0) + 16; }
				int count = BitConverter.ToInt32(m, i); i += 4; byte[] want = Encoding.UTF8.GetBytes(name);
				for (int k = 0; k < count; k++)
				{
					i = (i + 3) & ~3; long at = data + BitConverter.ToInt64(m, i + 8); int size = BitConverter.ToInt32(m, i + 16), kind = kinds[BitConverter.ToInt32(m, i + 20)]; i += 24; if (kind != 43 || size < want.Length + 4) continue;
					byte[] head = Bytes(f, at, want.Length + 4); if (BitConverter.ToInt32(head, 0) != want.Length || !Same(head, 4, want)) continue; Raw r = Mesh(Bytes(f, at, size), file); if (r.Points == points) return r;
				}
			}
			return null;
		}

		static Raw Mesh(byte[] b, string file)
		{
			var r = new Raw { File = Path.GetFileName(file) }; int i = 0; Func<int> next = () => { i += 4; return BitConverter.ToInt32(b, i - 4); }; Func<int, byte[]> take = n => { if (n < 0 || i + n > b.Length) throw new InvalidDataException("not a mesh as expected"); var x = new byte[n]; Buffer.BlockCopy(b, i, x, 0, n); i = (i + n + 3) & ~3; return x; }; Action<int> skip = size => { long n = next(); if (n < 0 || i + n * size > b.Length) throw new InvalidDataException("not a mesh as expected"); i += (int)n * size; };
			r.Name = Encoding.UTF8.GetString(take(next())); int subs = next(); if (subs < 0 || subs > 64) throw new InvalidDataException(subs + " parts"); var first = new int[subs]; for (int k = 0; k < subs; k++) { first[k] = next(); int c = next(), topology = next(), on = next(); i += 8 + 24; r.Parts.Add(new Part { Count = c, Base = on, Triangles = topology == 0 }); }
			skip(40); skip(12); int channels = next(); for (int k = 0; k < channels; k++) { take(next()); i += 12; } skip(4); // blend shapes
			skip(64); skip(4); next(); skip(24); skip(4); // bones
			if (b[i] != 0) throw new InvalidDataException("compressed"); i += 4; r.Wide = next() != 0; r.Index = take(next()); r.Points = next(); int n0 = next(); if (n0 < 0 || n0 > 32) throw new InvalidDataException(n0 + " channels"); r.Channels = new byte[n0][]; for (int k = 0; k < n0; k++) { r.Channels[k] = new[] { b[i], b[i + 1], b[i + 2], (byte)(b[i + 3] & 15) }; i += 4; }
			r.Vertices = take(next()); for (int k = 0; k < r.Parts.Count; k++) r.Parts[k].First = first[k] / (r.Wide ? 4 : 2);
			// the packed ones (empty here): points, uvs, normals, tangents (each: count, range, start, data, bits), weights and signs (count, data, bits), colours, bones, triangles
			foreach (bool real in new[] { true, true, true, true, false, false, false, true, false, false }) { next(); if (real) i += 8; take(next()); i += 4; }
			next(); i += 24; next(); take(next()); take(next()); i += 8; long from = BitConverter.ToInt64(b, i); i += 8; int size2 = next(); string beside = Encoding.UTF8.GetString(take(next()));
			if (r.Vertices.Length == 0 && size2 > 0) using (var f = new FileStream(Path.Combine(Path.GetDirectoryName(file), Path.GetFileName(beside)), FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) r.Vertices = Bytes(f, from, size2);
			return r;
		}

		static bool Same(byte[] a, int at, byte[] b) { for (int i = 0; i < b.Length; i++) if (a[at + i] != b[i]) return false; return true; }
		static byte[] Bytes(FileStream f, long at, int n) { if (n < 0 || at < 0 || at + n > f.Length) throw new InvalidDataException("past the end"); var b = new byte[n]; f.Position = at; for (int got = 0; got < n;) { int k = f.Read(b, got, n - got); if (k <= 0) throw new EndOfStreamException(); got += k; } return b; }
		static uint Big(byte[] b, int i) { return (uint)(b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]); }
		static long BigLong(byte[] b, int i) { return (long)Big(b, i) << 32 | Big(b, i + 4); }
	}
}
