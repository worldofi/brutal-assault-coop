// Puts the mod's packs together from the files the player already has.
// Reads installer/data/*.txt (see installer/README.md for the format). C# 5: Windows PowerShell compiles it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
            } else if (l.StartsWith("W ") || l.StartsWith("I ")) {
                string path = l.Substring(l.LastIndexOf(' ') + 1);
                if (!lastByPath.ContainsKey(path)) r.Add("GAME " + path);
            }
        }
        return r.ToArray();
    }

    /// <summary>Builds one pack. Every file copied or changed is checked against its known checksum.</summary>
    public static int Build(string dataFile, string root)
    {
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
                case 'I': {
                    var p = a.Split(new[] { ' ' }, 4);
                    var b = Tint(Read(lastByPath[p[3]]), p[3], F(p[0]), F(p[1]), F(p[2]));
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

    static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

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

    // a texture in another colour, twice the size
    static byte[] Tint(byte[] d, string path, float r, float g, float b)
    {
        using (Bitmap s = path.EndsWith(".tga") ? LoadTga(d) : new Bitmap(new MemoryStream(d)))
        using (var t = new Bitmap(s.Width * 2, s.Height * 2, PixelFormat.Format24bppRgb))
        using (var gr = Graphics.FromImage(t))
        using (var at = new ImageAttributes()) {
            at.SetColorMatrix(new ColorMatrix(new[] {
                new[] { r, 0, 0, 0, 0 }, new[] { 0, g, 0, 0, 0 }, new[] { 0, 0, b, 0, 0 }, new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }));
            at.SetWrapMode(WrapMode.TileFlipXY);
            gr.InterpolationMode = InterpolationMode.HighQualityBicubic;
            gr.PixelOffsetMode = PixelOffsetMode.HighQuality;
            gr.DrawImage(s, new Rectangle(0, 0, t.Width, t.Height), 0, 0, s.Width, s.Height, GraphicsUnit.Pixel, at);
            ImageCodecInfo jpg = null;
            foreach (var c in ImageCodecInfo.GetImageEncoders()) if (c.MimeType == "image/jpeg") jpg = c;
            var q = new EncoderParameters(1);
            q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
            var m = new MemoryStream();
            t.Save(m, jpg, q);
            return m.ToArray();
        }
    }

    static Bitmap LoadTga(byte[] d)
    {
        int type = d[2], w = BitConverter.ToUInt16(d, 12), h = BitConverter.ToUInt16(d, 14), n = d[16] / 8, o = 18 + d[0];
        if ((type != 2 && type != 10) || n < 3) throw new InvalidDataException("unsupported tga");
        var px = new byte[w * h * 3];
        int i = 0;
        while (i < w * h) {
            int run = 1; bool rle = false;
            if (type == 10) { int c = d[o++]; run = (c & 127) + 1; rle = (c & 128) != 0; } else run = w * h;
            for (int k = 0; k < run && i < w * h; k++, i++) {
                px[i * 3] = d[o]; px[i * 3 + 1] = d[o + 1]; px[i * 3 + 2] = d[o + 2];
                if (!rle) o += n;
            }
            if (rle) o += n;
        }
        bool top = (d[17] & 32) != 0;
        var b = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        var l = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
        for (int y = 0; y < h; y++)
            System.Runtime.InteropServices.Marshal.Copy(px, (top ? y : h - 1 - y) * w * 3, new IntPtr(l.Scan0.ToInt64() + (long)y * l.Stride), w * 3);
        b.UnlockBits(l);
        return b;
    }
}
