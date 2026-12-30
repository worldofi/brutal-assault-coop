// Puts the mod's packs together from the files the player already has.
// Reads installer/data/*.txt (see installer/README.md for the format). C# 5: Windows PowerShell compiles it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

public static class BrutalBuilder
{
    static readonly Encoding Latin1 = Encoding.GetEncoding("iso-8859-1");

    class Entry { public string Archive, Path; public ushort Method; public uint Crc, Size, Packed, Offset; }

    static readonly List<Entry> entries = new List<Entry>();
    static readonly Dictionary<string, List<Entry>> byContent = new Dictionary<string, List<Entry>>();
    static readonly Dictionary<string, Entry> lastByPath = new Dictionary<string, Entry>();
    static readonly Dictionary<Entry, byte[]> cache = new Dictionary<Entry, byte[]>();
    static readonly uint[] crcTable = MakeCrcTable();
    public static readonly List<string> Log = new List<string>();

    static uint[] MakeCrcTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++) { uint c = i; for (int j = 0; j < 8; j++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; }
        return t;
    }

    static uint Crc(byte[] d)
    {
        uint c = 0xFFFFFFFFu;
        foreach (byte b in d) c = crcTable[(c ^ b) & 255] ^ (c >> 8);
        return ~c;
    }

    static string Clean(string p)
    {
        p = p.ToLowerInvariant().Replace('\\', '/');
        while (p.Contains("//")) p = p.Replace("//", "/");
        return p;
    }

    /// <summary>Lists every file in the game's pk3 archives. Returns how many there are.</summary>
    public static int Scan(string gameDir)
    {
        entries.Clear(); byContent.Clear(); lastByPath.Clear(); cache.Clear();
        foreach (string dir in new[] { "main", "mainta", "maintt" }) {
            string full = Path.Combine(gameDir, dir);
            if (!Directory.Exists(full)) continue;
            var files = new List<string>(Directory.GetFiles(full, "*.pk3"));
            files.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string f in files) {
                try { ReadDirectory(f); }
                catch (Exception e) { Log.Add("Skipped " + f + ": " + e.Message); }
            }
        }
        return entries.Count;
    }

    static void ReadDirectory(string file)
    {
        using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
            int tail = (int)Math.Min(s.Length, 66000);
            var b = new byte[tail];
            s.Seek(-tail, SeekOrigin.End); ReadFully(s, b);
            int e = tail - 22;
            while (e >= 0 && BitConverter.ToUInt32(b, e) != 0x06054b50) e--;
            if (e < 0) throw new InvalidDataException("not a zip archive");
            int count = BitConverter.ToUInt16(b, e + 10);
            uint size = BitConverter.ToUInt32(b, e + 12), at = BitConverter.ToUInt32(b, e + 16);
            var d = new byte[size];
            s.Seek(at, SeekOrigin.Begin); ReadFully(s, d);
            int o = 0;
            for (int i = 0; i < count; i++) {
                int nl = BitConverter.ToUInt16(d, o + 28), xl = BitConverter.ToUInt16(d, o + 30), cl = BitConverter.ToUInt16(d, o + 32);
                string name = Latin1.GetString(d, o + 46, nl);
                if (!name.EndsWith("/") && !name.EndsWith("\\")) {
                    var n = new Entry {
                        Archive = file, Path = Clean(name), Method = BitConverter.ToUInt16(d, o + 10), Crc = BitConverter.ToUInt32(d, o + 16),
                        Packed = BitConverter.ToUInt32(d, o + 20), Size = BitConverter.ToUInt32(d, o + 24), Offset = BitConverter.ToUInt32(d, o + 42)
                    };
                    entries.Add(n);
                    string key = Key(n.Size, n.Crc);
                    List<Entry> l;
                    if (!byContent.TryGetValue(key, out l)) byContent[key] = l = new List<Entry>();
                    l.Add(n);
                    lastByPath[n.Path] = n;
                }
                o += 46 + nl + xl + cl;
            }
        }
    }

    static string Key(uint size, uint crc) { return size + ":" + crc.ToString("x"); }

    static void ReadFully(Stream s, byte[] b)
    {
        int o = 0, n;
        while (o < b.Length && (n = s.Read(b, o, b.Length - o)) > 0) o += n;
        if (o < b.Length) throw new EndOfStreamException("unexpected end of file");
    }

    static byte[] Read(Entry e)
    {
        byte[] d;
        if (cache.TryGetValue(e, out d)) return d;
        using (var s = new FileStream(e.Archive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
            var h = new byte[30];
            s.Seek(e.Offset, SeekOrigin.Begin); ReadFully(s, h);
            s.Seek(BitConverter.ToUInt16(h, 26) + BitConverter.ToUInt16(h, 28), SeekOrigin.Current);
            d = new byte[e.Size];
            if (e.Method == 0) ReadFully(s, d);
            else using (var z = new DeflateStream(s, CompressionMode.Decompress)) ReadFully(z, d);
        }
        if (d.Length < 4000000) cache[e] = d;
        return d;
    }

    static byte[] Unescape(string t)
    {
        var r = new MemoryStream(t.Length);
        for (int i = 0; i < t.Length; i++) {
            char c = t[i];
            if (c != '\\') { r.WriteByte((byte)c); continue; }
            c = t[++i];
            if (c == 'n') r.WriteByte(10);
            else if (c == 'r') r.WriteByte(13);
            else if (c == 't') r.WriteByte(9);
            else if (c == 'x') { r.WriteByte(Convert.ToByte(t.Substring(i + 1, 2), 16)); i += 2; }
            else r.WriteByte((byte)c);
        }
        return r.ToArray();
    }

    /// <summary>Which files a pack needs and the player doesn't have: "LABEL path".</summary>
    public static string[] Missing(string dataFile)
    {
        var r = new List<string>();
        foreach (string l in File.ReadAllLines(dataFile, Latin1)) {
            if (l.StartsWith("S ")) {
                var p = l.Split(new[] { ' ' }, 5);
                if (!byContent.ContainsKey(p[1] + ":" + p[2])) r.Add(p[3] + " " + p[4]);
            } else if (l.StartsWith("W ")) {
                string path = l.Substring(l.LastIndexOf(' ') + 1);
                if (!lastByPath.ContainsKey(path)) r.Add("GAME " + path);
            }
        }
        return r.ToArray();
    }

    static bool Matters(string path)
    {
        foreach (string x in new[] { ".scr", ".tik", ".st", ".skc", ".skd", ".shader", ".urc" }) if (path.EndsWith(x)) return true;
        return path.EndsWith(".txt") && path.StartsWith("models/player/");
    }

    /// <summary>
    /// Archives that are neither the game's nor a mod this one needs: "folder/name|files that may get in the way|all files|an example".
    /// A file gets in the way when it changes how the game works (not just a picture or a sound), takes the place
    /// of one from the game or a needed mod, and this mod has no version of its own that goes first.
    /// </summary>
    public static string[] Extras(string gameDir, string dataDir)
    {
        var needed = new HashSet<string>(); var ours = new Dictionary<string, HashSet<string>>();
        foreach (string f in Directory.GetFiles(dataDir, "*.txt")) {
            HashSet<string> to = null;
            foreach (string l in File.ReadAllLines(f, Latin1)) {
                if (l.StartsWith("P ")) {
                    string dir = l.Substring(2).Split('/')[1] + (l.Contains("profile-coop") ? "+" : "");
                    if (!ours.TryGetValue(dir, out to)) ours[dir] = to = new HashSet<string>();
                } else if (l.StartsWith("F ")) to.Add(l.Split(new[] { ' ' }, 4)[3]);
                else if (l.StartsWith("S ")) { var p = l.Split(new[] { ' ' }, 5); needed.Add(p[1] + ":" + p[2]); }
            }
        }
        var archives = new Dictionary<string, List<Entry>>();
        foreach (var e in entries) { List<Entry> l; if (!archives.TryGetValue(e.Archive, out l)) archives[e.Archive] = l = new List<Entry>(); l.Add(e); }
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string a in archives.Keys) {
            string n = Path.GetFileName(a).ToLowerInvariant();
            if (System.Text.RegularExpressions.Regex.IsMatch(n, @"^pak\d\w*\.pk3$") || n.Contains("hrrtm_pak") || n.Contains("co-op_hzm_mod")) known.Add(a);
            else if (n.Contains("ironsight")) foreach (var e in archives[a]) if (needed.Contains(Key(e.Size, e.Crc))) { known.Add(a); break; }
        }
        var standard = new HashSet<string>();
        foreach (string a in known) foreach (var e in archives[a]) standard.Add(e.Path);
        var r = new List<string>();
        foreach (var a in archives) {
            if (known.Contains(a.Key)) continue;
            string dir = Path.GetFileName(Path.GetDirectoryName(a.Key)).ToLowerInvariant(), example = ""; int bad = 0;
            HashSet<string> one, two;
            ours.TryGetValue(dir, out one); ours.TryGetValue(dir + "+", out two);
            foreach (var e in a.Value) {
                if (!Matters(e.Path) || !(standard.Contains(e.Path) || e.Path.EndsWith(".shader"))) continue;
                if ((one == null || one.Contains(e.Path)) && (two == null || two.Contains(e.Path))) continue;
                if (bad++ == 0) example = e.Path;
            }
            r.Add(dir + "/" + Path.GetFileName(a.Key) + "|" + bad + "|" + a.Value.Count + "|" + example);
        }
        r.Sort(StringComparer.OrdinalIgnoreCase);
        return r.ToArray();
    }

    /// <summary>Builds one pack. Every file copied or changed is checked against its known checksum.</summary>
    public static int Build(string dataFile, string root)
    {
        patchDir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(dataFile))), "patches");
        var src = new List<Entry>();
        string outFile = null, path = null, size = null, crc = null;
        MemoryStream cur = null;
        ZipArchive zip = null;
        FileStream fs = null;
        int count = 0;
        Action finish = () => {
            if (path == null) return;
            byte[] d = cur.ToArray();
            if (size != "-" && (d.Length != int.Parse(size) || Crc(d).ToString("x") != crc)) throw new InvalidDataException(path + " came out wrong");
            var e = zip.CreateEntry(path, CompressionLevel.Optimal);
            using (var s = e.Open()) s.Write(d, 0, d.Length);
            path = null; count++;
        };
        try {
            foreach (string l in File.ReadAllLines(dataFile, Latin1)) {
                if (l.Length == 0 || l[0] == '#') continue;
                string a = l.Substring(2);
                switch (l[0]) {
                case 'P':
                    outFile = Path.Combine(root, a.Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(outFile));
                    fs = new FileStream(outFile + ".new", FileMode.Create);
                    zip = new ZipArchive(fs, ZipArchiveMode.Create);
                    break;
                case 'S': {
                    var p = a.Split(new[] { ' ' }, 4);
                    src.Add(byContent[p[0] + ":" + p[1]][0]);
                    break; }
                case 'F': {
                    finish();
                    var p = a.Split(new[] { ' ' }, 3);
                    size = p[0]; crc = p[1]; path = p[2]; cur = new MemoryStream();
                    break; }
                case 'C': {
                    var p = a.Split(' ');
                    cur.Write(Read(src[int.Parse(p[0])]), int.Parse(p[1]), int.Parse(p[2]));
                    break; }
                case 'T': { var b = Unescape(a); cur.Write(b, 0, b.Length); break; }
                case 'D': {
                    var p = a.Split(' ');
                    byte[] z = Read(src[int.Parse(p[0])]), b = Convert.FromBase64String(p[2]);
                    int o = int.Parse(p[1]);
                    for (int i = 0; i < b.Length; i++) b[i] = (byte)(b[i] + z[(o + i) % z.Length]);
                    cur.Write(b, 0, b.Length);
                    break; }
                case 'W': {
                    var p = a.Split(new[] { ' ' }, 2);
                    var b = CutSound(Read(lastByPath[p[1]]), double.Parse(p[0], CultureInfo.InvariantCulture));
                    cur.Write(b, 0, b.Length);
                    break; }
                case 'R': {
                    // recipe width height source dds patches red,green,blue,gain
                    var p = a.Split(new[] { ' ' }, 8);
                    var b = Texture(p, src[int.Parse(p[3])], p[4] == "-" ? null : src[int.Parse(p[4])], path);
                    cur.Write(b, 0, b.Length);
                    break; }
                default: throw new InvalidDataException("unknown line: " + l);
                }
            }
            finish();
        } finally {
            if (zip != null) zip.Dispose();
            if (fs != null) fs.Dispose();
        }
        if (File.Exists(outFile)) File.Delete(outFile);
        File.Move(outFile + ".new", outFile);
        return count;
    }

    static readonly Dictionary<string, byte[]> made = new Dictionary<string, byte[]>();
    static string patchDir;

    // the same texture is in several packs: it's made once
    static byte[] Texture(string[] p, Entry s, Entry dds, string path)
    {
        string key = p[0] + p[1] + "x" + p[2] + Key(s.Size, s.Crc) + (dds == null ? "" : Key(dds.Size, dds.Crc)) + p[5] + p[6] + p[7] + path;
        byte[] d;
        if (made.TryGetValue(key, out d)) return d;
        double[] tint = null;
        if (p[6] != "-") tint = Array.ConvertAll(p[6].Split(','), x => double.Parse(x, CultureInfo.InvariantCulture));
        byte[] patches = p[5] == "-" ? null : File.ReadAllBytes(Path.Combine(patchDir, p[5] + ".png"));
        d = BrutalTextures.Make(p[0], int.Parse(p[1]), int.Parse(p[2]), Read(s), s.Path, dds == null ? null : Read(dds), dds == null ? null : dds.Path, p[7], tint, patches, path.EndsWith(".tga"));
        made[key] = d;
        return d;
    }

    // the first seconds of a 16-bit wav, faded out: a magazine change without the bolt
    static byte[] CutSound(byte[] d, double seconds)
    {
        int o = 12, rate = 0, block = 2;
        while (o + 8 <= d.Length) {
            string id = Latin1.GetString(d, o, 4);
            int len = BitConverter.ToInt32(d, o + 4);
            if (id == "fmt ") {
                if (BitConverter.ToUInt16(d, o + 8) != 1 || BitConverter.ToUInt16(d, o + 22) != 16) throw new InvalidDataException("not a 16-bit PCM sound");
                rate = BitConverter.ToInt32(d, o + 12); block = BitConverter.ToUInt16(d, o + 20);
            }
            if (id == "data") {
                int frames = Math.Min((int)(seconds * rate), Math.Min(len, d.Length - o - 8) / block), fade = (int)(0.06 * rate), ch = block / 2;
                var r = new MemoryStream();
                var w = new BinaryWriter(r);
                w.Write(Latin1.GetBytes("RIFF")); w.Write(36 + frames * block); w.Write(Latin1.GetBytes("WAVEfmt ")); w.Write(16);
                w.Write((short)1); w.Write((short)ch); w.Write(rate); w.Write(rate * block); w.Write((short)block); w.Write((short)16);
                w.Write(Latin1.GetBytes("data")); w.Write(frames * block);
                for (int i = 0; i < frames; i++)
                    for (int c = 0; c < ch; c++) {
                        double v = BitConverter.ToInt16(d, o + 8 + i * block + c * 2);
                        if (i > frames - fade) v *= (frames - i) / (double)fade;
                        w.Write((short)v);
                    }
                return r.ToArray();
            }
            o += 8 + len + (len & 1);
        }
        throw new InvalidDataException("no sound data");
    }
}
