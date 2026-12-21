// The sprites that ship in the mod: the boiler tank at real size (one art pixel = 2x2 game pixels).
using static Sh;
using static Parts;

public static class ModArt
{
    public const int Frames = 4;

    /// <summary>Body: 3 tiles wide, 3 tall. The bottom two tiles are the body; the top row is headroom for the stack.</summary>
    public static Img Body(int f)
    {
        var g = new Img(24, 24);
        g.Exhaust(3, 1, 10, Mat.Steel, 4);
        g.Part(Round(10, 3, 10, 9, 2), Shade.Bevel(Mat.Wood));
        g.Part(Rect(11, 5, 4, 3), (x, y, m) => x == 11 && y == 5 ? Mat.Glass.Hi : y == 5 ? Mat.Glass.Light : Mat.Glass.Base);
        g.Part(Rect(17, 1, 2, 3), Shade.Post(Mat.Steel, 17, 19));
        g.Part(Rect(16, 1, 4, 1), Shade.Flat(Mat.Brass.Light));
        g.Part(Round(1, 9, 23, 8, 4), Shade.Tube(Mat.Brass, 9, 17));
        foreach (var x in new[] { 6, 16 }) g.Part(Rect(x, 9, 2, 8), Shade.Tube(Mat.Steel, 9, 17));
        g.Gauge(11.5, 13, 2.3);
        g.Treads(0, 17, 24, 7, Mat.Brass, 3, f, 4, Mat.Chrome);
        return g;
    }

    static Img Sheet(Func<int, Img> frame)
    {
        var first = frame(0);
        var sheet = new Img(first.W, first.H * Frames);
        for (int f = 0; f < Frames; f++)
        {
            var img = frame(f);
            for (int y = 0; y < img.H; y++)
                for (int x = 0; x < img.W; x++) sheet.Set(x, f * img.H + y, img.Get(x, y));
        }
        return sheet;
    }

    static readonly Ramp Ice = Ramp.Of("17435a", "2a7f9c", "55c2da", "a2eaf3", "f0ffff");
    static readonly Ramp IceEdge = Ramp.Of("112f45", "1f566f", "3a8fa8", "6ec0d2", "b8eef5");

    /// <summary>Mining head: a collar against the body and a spinning bit. Canvas height is the tunnel height.</summary>
    public static Img Head(string kind, int f)
    {
        switch (kind)
        {
            case "Wide":
            {
                var g = new Img(20, 40);
                foreach (var cy in new[] { 7.0, 20.0, 33.0 }) g.Cone(4, cy, 5.8, 15, Mat.Chrome, Mat.Blue, 5, 0.7, 0.5, null, f * 1.25);
                g.Collar(0, 1, 4, 38, Mat.Brass);
                return g;
            }
            case "Precision":
            {
                var g = new Img(20, 16);
                g.Cone(3, 8, 6.5, 16, Ice, IceEdge, 5, 0.7, 0.5, null, f * 1.25);
                g.Collar(0, 2, 3, 12, Mat.Steel);
                return g;
            }
            case "Advanced":
            {
                var g = new Img(20, 24);
                g.Cone(4, 12, 10, 15, Mat.Obsidian, Mat.Obsidian, 5, 0.7, 0.5, Mat.Lava, f * 1.25);
                g.Collar(0, 1, 4, 22, Mat.Obsidian);
                g.Part(Rect(1, 11, 2, 2), (x, y, m) => y == 11 ? Mat.Lava.Hi : Mat.Lava.Base);
                return g;
            }
            default:
            {
                var g = new Img(20, 24);
                g.Cone(4, 12, 10, 15, Mat.Tan, Mat.Taupe, 5, 0.7, 0.5, null, f * 1.25);
                g.Collar(0, 1, 4, 22, Mat.Brass);
                return g;
            }
        }
    }

    /// <summary>A small solid cone for icons, where the spiral routine would only make noise.</summary>
    static void IconCone(Img g, double x0, double cy, double r, double len, Ramp body, Ramp edge, Ramp? glow = null)
    {
        g.Part(Poly(x0, cy - r, x0 + len, cy, x0, cy + r), (x, y, m) =>
        {
            double v = (y + 0.5 - cy) / r;
            if (((x + (int)Math.Floor(y - cy)) % 4 + 4) % 4 == 0 && x > x0 + 1) return glow is Ramp gl ? gl.Light : edge.Shadow;
            return !m(x, y - 1) ? body.Hi : v < -0.3 ? body.Light : v < 0.35 ? body.Base : edge.Base;
        });
    }

    public static Img HeadIcon(string kind)
    {
        var g = new Img(14, 14);
        switch (kind)
        {
            case "Wide":
                foreach (var cy in new[] { 3.0, 7.0, 11.0 }) IconCone(g, 3, cy, 2.2, 10, Mat.Chrome, Mat.Blue);
                g.Collar(0, 0, 3, 14, Mat.Brass);
                break;
            case "Precision":
                IconCone(g, 3, 7, 3.4, 10, Ice, IceEdge);
                g.Collar(0, 3, 3, 8, Mat.Steel);
                break;
            case "Advanced":
                IconCone(g, 3, 7, 5.2, 10, Mat.Obsidian, Mat.Obsidian, Mat.Lava);
                g.Collar(0, 1, 3, 12, Mat.Obsidian);
                break;
            default:
                IconCone(g, 3, 7, 5.2, 10, Mat.Tan, Mat.Taupe);
                g.Collar(0, 1, 3, 12, Mat.Brass);
                break;
        }
        return g;
    }

    /// <summary>The item icon: the whole tank, tiny.</summary>
    public static Img DrillIcon()
    {
        var g = new Img(16, 16);
        g.Part(Rect(2, 2, 3, 6), Shade.Post(Mat.Steel, 2, 5));
        g.Part(Rect(1, 1, 5, 1), Shade.Flat(Mat.Steel.Hi));
        g.Part(Round(6, 3, 5, 5, 1), Shade.Bevel(Mat.Wood));
        g.Part(Rect(7, 4, 2, 2), Shade.Flat(Mat.Glass.Light), false);
        g.Part(Round(0, 6, 12, 6, 2), Shade.Tube(Mat.Brass, 6, 12));
        g.Part(Rect(4, 6, 1, 6), Shade.Flat(Mat.Steel.Light), false);
        g.Part(Round(0, 11, 13, 4, 2), Shade.Flat(Mat.Rubber.Base));
        foreach (var x in new[] { 3, 6, 9 }) g.Dot(x, 12.5, Mat.Chrome.Hi);
        g.Part(Rect(12, 3, 2, 10), Shade.Tube(Mat.Brass, 3, 13));
        IconCone(g, 14, 8, 4.5, 2, Mat.Tan, Mat.Taupe);
        return g;
    }
    // ------------------------------------------------------------------------------ smoke overlay
    public const int SmokeFrames = 16, CellW = 46, CellH = 42, MouthX = 28, MouthY = 38;

    /// <summary>One frame of coal smoke from the stack and steam from the whistle. The stack mouth is at (MouthX, MouthY).</summary>
    public static Img SmokeCell(int f)
    {
        var c = new Img(CellW, CellH);
        var tones = Ramp.Of("2f2a32", "524c55", "7f7983", "aba6ad", "d9d6d8");
        var steamTones = Ramp.Of("8fa0ad", "b3c1cb", "d4dde3", "eef3f6", "ffffff");
        Smoke.Draw(c, new Plume(MouthX, MouthY - 2, 24, -12, 2.4, 7.2, 10, 1.6, 11, tones, 0.25), f, SmokeFrames);
        Smoke.Draw(c, new Plume(MouthX + 13, MouthY - 2, 12, -5, 0.8, 3.0, 6, 0.8, 29, steamTones, 0.32, 0.2), f, SmokeFrames);
        return c;
    }

    public static Img SmokeSheet()
    {
        var first = SmokeCell(0);
        var sheet = new Img(first.W, first.H * SmokeFrames);
        for (int f = 0; f < SmokeFrames; f++)
        {
            var img = SmokeCell(f);
            for (int y = 0; y < img.H; y++)
                for (int x = 0; x < img.W; x++) sheet.Set(x, f * img.H + y, img.Get(x, y));
        }
        return sheet;
    }

    // ------------------------------------------------------------------------------ scenes
    static Img RockScene(int w, int h, int tunnelTop, int tunnelBottom, int seed)
    {
        var s = new Img(w, h);
        var rng = new Random(seed);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int n = rng.Next(10);
                uint col = y >= tunnelTop && y < tunnelBottom ? Col.H("2b2028")
                    : n < 2 ? Col.H("6d4a35") : n < 3 ? Col.H("9a6d4a") : Col.H("855c41");
                s.Set(x, y, col);
            }
        return s;
    }

    static void Blit(Img dst, Img src, int ox, int oy)
    {
        for (int y = 0; y < src.H; y++)
            for (int x = 0; x < src.W; x++)
            {
                uint c = src.Get(x, y);
                double a = (c >> 24) / 255.0;
                if (a <= 0) continue;
                dst.Set(x + ox, y + oy, a >= 1 ? c : Col.Mix(dst.Get(x + ox, y + oy), c | 0xFF000000u, a));
            }
    }

    /// <summary>The tank in its tunnel with the smoke over the rock, as the game draws it.</summary>
    public static Img Scene(int w, int h, int bodyX, int floorY, string head, int f, int seed)
    {
        var s = RockScene(w, h, floorY - 24, floorY, seed);
        foreach (var (ox, oy) in new[] { (5, 4), (w - 9, 6), (w - 6, h - 8), (9, h - 6), (w - 12, floorY + 3) })
            if (oy >= 0 && oy + 2 <= h && ox + 2 <= w) { s.Set(ox, oy, Col.H("ffd24a")); s.Set(ox + 1, oy, Col.H("ffd24a")); s.Set(ox, oy + 1, Col.H("ffd24a")); s.Set(ox + 1, oy + 1, Col.H("ffd24a")); s.Set(ox, oy, Col.H("fff3b0")); }
        var hd = Head(head, f);
        int headY = floorY - hd.H / 2 - 12 + 0;
        Blit(s, Body(f), bodyX, floorY - 24);
        Blit(s, hd, bodyX + 20, floorY - 12 - hd.H / 2);
        Blit(s, SmokeCell(f * 4 % SmokeFrames), bodyX + 4 - MouthX + 1, floorY - 24 + 1 - MouthY);
        return s;
    }

    public static Img ModIcon() => Scene(40, 40, 1, 32, "Standard", 1, 7);

    /// <summary>Writes every sprite the mod uses. root is the repository folder.</summary>
    public static void Export(string root)
    {
        var mod = System.IO.Path.Combine(root, "AutomatedDrill");
        void Save(Img i, string rel)
        {
            var path = System.IO.Path.Combine(mod, rel);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            i.Save(path, 2);
            Console.WriteLine("  " + rel);
        }
        Save(Sheet(Body), @"Assets\DrillBody.png");
        Save(SmokeSheet(), @"Assets\Smoke.png");
        foreach (var kind in new[] { "Standard", "Wide", "Precision", "Advanced" })
        {
            Save(Sheet(f => Head(kind, f)), $@"Content\Items\Heads\{kind}Head_Bit.png");
            Save(HeadIcon(kind), $@"Content\Items\Heads\{kind}Head.png");
        }
        Save(DrillIcon(), @"Content\Items\DrillItem.png");
        Save(ModIcon(), "icon.png");
    }
}
