// A tiny pixel art toolkit. Every part is shaded with hard-edged bands and given its own
// one pixel dark rim, so layered parts separate the way they do in hand-drawn sprites.
using System.IO.Compression;

public delegate bool Shape(double x, double y);
public delegate uint Shader(int x, int y, Func<int, int, bool> m);

public readonly record struct Ramp(uint Deep, uint Shadow, uint Base, uint Light, uint Hi)
{
    public static Ramp Of(string d, string s, string b, string l, string h) =>
        new(Col.H(d), Col.H(s), Col.H(b), Col.H(l), Col.H(h));
}

public static class Col
{
    public static uint H(string hex) => 0xFF000000u | Convert.ToUInt32(hex.TrimStart('#'), 16);

    public static uint Mix(uint a, uint b, double t)
    {
        uint Ch(int shift) => (uint)Math.Round(((a >> shift) & 255) * (1 - t) + ((b >> shift) & 255) * t);
        return 0xFF000000u | (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
    }
}

public static class Mat
{
    public static readonly uint Line = Col.H("17121a");
    public static readonly Ramp Steel = Ramp.Of("262328", "39363c", "59565d", "85828a", "d8dbcc");
    public static readonly Ramp Taupe = Ramp.Of("463b3b", "5f5351", "857771", "a39389", "d8dbcc");
    public static readonly Ramp Tan = Ramp.Of("4f3f33", "86704c", "b0935a", "cdb274", "e9e6d0");
    public static readonly Ramp Chrome = Ramp.Of("2b2b36", "4c4e5c", "787c89", "abb1b6", "eef1ec");
    public static readonly Ramp Blue = Ramp.Of("1f2432", "333e54", "4f617c", "7b8fa8", "c9d8e2");
    public static readonly Ramp Rust = Ramp.Of("3d1a14", "6e2a1a", "a5421e", "d5662a", "ffa84c");
    public static readonly Ramp Brass = Ramp.Of("3d2814", "6b461c", "a8742a", "d8a83e", "ffe68c");
    public static readonly Ramp Olive = Ramp.Of("202418", "363e25", "566134", "7c8847", "c2ca84");
    public static readonly Ramp Yellow = Ramp.Of("55340f", "94601a", "d4961e", "f3c331", "fff0a0");
    public static readonly Ramp Crimson = Ramp.Of("360e18", "651a24", "9e2a30", "d0483a", "ff9d74");
    public static readonly Ramp Teal = Ramp.Of("0e2c30", "195253", "2b8479", "52bb9e", "c8ffe2");
    public static readonly Ramp Cobalt = Ramp.Of("131a3e", "1f316e", "2e54aa", "4c82d8", "bfe4ff");
    public static readonly Ramp Obsidian = Ramp.Of("140f1d", "231b34", "3a2d52", "5d4678", "a98ccf");
    public static readonly Ramp Lava = Ramp.Of("7a1c08", "bf400e", "f27614", "ffb42c", "fff3aa");
    public static readonly Ramp Ivory = Ramp.Of("5e5266", "8f8496", "c3bbbf", "e8e3da", "ffffff");
    public static readonly Ramp Rubber = Ramp.Of("171317", "262025", "3b3338", "574c4f", "83746f");
    public static readonly Ramp Glass = Ramp.Of("1d3a4c", "346a84", "6db0c4", "b6e6ec", "ffffff");
    public static readonly Ramp Wood = Ramp.Of("2c1a12", "4b2d1b", "764826", "a36b38", "d6a263");
    public static readonly Ramp Skin = Ramp.Of("6b382c", "a2604a", "d5946a", "efbd8c", "ffe2c0");
    public static readonly Ramp Fur = Ramp.Of("241820", "422e38", "66464f", "896668", "b9968f");
    public static readonly Ramp Pink = Ramp.Of("7a2f48", "a8475a", "d86b7b", "f39aa0", "ffd2d0");
    public static readonly Ramp Smoke = Ramp.Of("4d4853", "6b6671", "908b94", "b4b0b6", "dedbdd");
    public static readonly Ramp Jet = Ramp.Of("173d78", "2660b4", "3b92e4", "7fd6ff", "ffffff");
}

public static class Sh
{
    public static Shape Rect(double x, double y, double w, double h) => (px, py) => px >= x && px < x + w && py >= y && py < y + h;

    public static Shape Round(double x, double y, double w, double h, double r) => (px, py) =>
    {
        if (px < x || px >= x + w || py < y || py >= y + h) return false;
        double dx = Math.Max(0, Math.Max(x + r - px, px - (x + w - r)));
        double dy = Math.Max(0, Math.Max(y + r - py, py - (y + h - r)));
        return dx * dx + dy * dy <= r * r + 0.3;
    };

    public static Shape Ell(double cx, double cy, double rx, double ry) => (px, py) =>
    {
        double a = (px - cx) / rx, b = (py - cy) / ry;
        return a * a + b * b <= 1.02;
    };

    public static Shape Poly(params double[] p) => (px, py) =>
    {
        bool inside = false;
        int n = p.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            double xi = p[2 * i], yi = p[2 * i + 1], xj = p[2 * j], yj = p[2 * j + 1];
            if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) inside = !inside;
        }
        return inside;
    };

    /// <summary>A thick line through the given points.</summary>
    public static Shape Path(double r, params double[] p) => (px, py) =>
    {
        for (int i = 0; i + 3 < p.Length; i += 2)
        {
            double ax = p[i], ay = p[i + 1], bx = p[i + 2], by = p[i + 3];
            double dx = bx - ax, dy = by - ay, len = dx * dx + dy * dy;
            double t = len == 0 ? 0 : Math.Clamp(((px - ax) * dx + (py - ay) * dy) / len, 0, 1);
            double ex = px - ax - t * dx, ey = py - ay - t * dy;
            if (ex * ex + ey * ey <= r * r) return true;
        }
        return false;
    };

    public static Shape Or(params Shape[] s) => (x, y) => s.Any(f => f(x, y));
    public static Shape And(Shape a, Shape b) => (x, y) => a(x, y) && b(x, y);
    public static Shape Sub(Shape a, Shape b) => (x, y) => a(x, y) && !b(x, y);
}

public static class Shade
{
    public static Shader Flat(uint c) => (x, y, m) => c;

    public static Shader Bevel(Ramp r) => (x, y, m) =>
        !m(x, y - 1) ? r.Light :
        !m(x, y + 1) ? r.Deep :
        !m(x - 1, y) ? r.Light :
        !m(x + 1, y) || !m(x, y + 2) ? r.Shadow : r.Base;

    static uint Band(Ramp r, double t) =>
        t < 0.12 ? r.Base : t < 0.22 ? r.Light : t < 0.32 ? r.Hi : t < 0.45 ? r.Light :
        t < 0.66 ? r.Base : t < 0.86 ? r.Shadow : r.Deep;

    /// <summary>A round tube lying on its side.</summary>
    public static Shader Tube(Ramp r, double y0, double y1) => (x, y, m) => Band(r, (y + 0.5 - y0) / (y1 - y0));

    /// <summary>A round tube standing up.</summary>
    public static Shader Post(Ramp r, double x0, double x1) => (x, y, m) => Band(r, (x + 0.5 - x0) / (x1 - x0));

    public static Shader Ball(Ramp r, double cx, double cy, double rx, double ry = 0) => (x, y, m) =>
    {
        double sy = ry == 0 ? rx : ry;
        double dx = (x + 0.5 - (cx - rx * 0.32)) / rx, dy = (y + 0.5 - (cy - sy * 0.42)) / sy;
        double d = Math.Sqrt(dx * dx + dy * dy);
        return d < 0.2 ? r.Hi : d < 0.55 ? r.Light : d < 1.0 ? r.Base : d < 1.32 ? r.Shadow : r.Deep;
    };
}

public class Img
{
    public readonly int W, H;
    public readonly uint[] P;
    public Img(int w, int h) { W = w; H = h; P = new uint[w * h]; }

    public uint Get(int x, int y) => x >= 0 && y >= 0 && x < W && y < H ? P[y * W + x] : 0;
    public void Set(int x, int y, uint c) { if (x >= 0 && y >= 0 && x < W && y < H) P[y * W + x] = c; }
    public void Dot(double x, double y, uint c) => Set((int)x, (int)y, c);

    public void Part(Shape shape, Shader shader, bool outline = true, uint line = 0)
    {
        if (line == 0) line = Mat.Line;
        var mask = new bool[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                mask[y * W + x] = shape(x + 0.5, y + 0.5);
        bool M(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && mask[y * W + x];
        if (outline)
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (!M(x, y) && (M(x - 1, y) || M(x + 1, y) || M(x, y - 1) || M(x, y + 1)))
                        Set(x, y, line);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (M(x, y)) Set(x, y, shader(x, y, M));
    }

    /// <summary>Paints over existing pixels inside a shape without adding a rim.</summary>
    public void Paint(Shape shape, uint c, double alpha = 1, bool onlyOpaque = true)
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (shape(x + 0.5, y + 0.5))
                {
                    uint under = Get(x, y);
                    if (under == 0 && onlyOpaque) continue;
                    Set(x, y, alpha >= 1 || under == 0 ? c : Col.Mix(under, c, alpha));
                }
    }

    public void Stamp(int x, int y, string[] rows, Dictionary<char, uint> pal)
    {
        for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < rows[j].Length; i++)
                if (pal.TryGetValue(rows[j][i], out var c)) Set(x + i, y + j, c);
    }

    public Img Trim(int pad = 1)
    {
        int x0 = W, y0 = H, x1 = -1, y1 = -1;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (P[y * W + x] != 0) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
        var o = new Img(x1 - x0 + 1 + pad * 2, y1 - y0 + 1 + pad * 2);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                o.Set(x - x0 + pad, y - y0 + pad, Get(x, y));
        return o;
    }

    public void Save(string path, int scale = 1)
    {
        int w = W * scale, h = H * scale;
        var raw = new byte[h * (w * 4 + 1)];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                uint c = P[y / scale * W + x / scale];
                int i = y * (w * 4 + 1) + 1 + x * 4;
                raw[i] = (byte)(c >> 16); raw[i + 1] = (byte)(c >> 8); raw[i + 2] = (byte)c; raw[i + 3] = (byte)(c >> 24);
            }
        var z = new MemoryStream();
        using (var d = new ZLibStream(z, CompressionLevel.SmallestSize, true)) d.Write(raw);
        using var f = File.Create(path);
        f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var head = new byte[13];
        BigEndian(head, 0, (uint)w); BigEndian(head, 4, (uint)h); head[8] = 8; head[9] = 6;
        Chunk(f, "IHDR", head);
        Chunk(f, "IDAT", z.ToArray());
        Chunk(f, "IEND", Array.Empty<byte>());
    }

    static void BigEndian(byte[] b, int at, uint v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }

    static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4]; BigEndian(len, 0, (uint)data.Length); s.Write(len);
        var body = new byte[data.Length + 4];
        for (int i = 0; i < 4; i++) body[i] = (byte)type[i];
        data.CopyTo(body, 4);
        s.Write(body);
        uint crc = 0xFFFFFFFF;
        foreach (var b in body) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1; }
        var tail = new byte[4]; BigEndian(tail, 0, crc ^ 0xFFFFFFFF); s.Write(tail);
    }
}
