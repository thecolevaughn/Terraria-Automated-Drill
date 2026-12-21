// Smoke and steam as one density field, not a string of bubbles. Puffs overlap and merge,
// edges are torn by noise, age lightens and thins the cloud, and light comes from the upper left.
public record Plume(double X, double Y, double Rise, double Drift, double R0, double R1, int K,
    double Wobble, int Seed, Ramp Tones, double Threshold = 0.3, double Warm = 0);

public static class Smoke
{
    static double Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFF) / 65535.0;
        }
    }

    static double VNoise(double x, double y, int s)
    {
        int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
        double fx = x - xi, fy = y - yi;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        double a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
        return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy;
    }

    static double Fbm(double x, double y, int s) => 0.62 * VNoise(x, y, s) + 0.38 * VNoise(x * 2.07 + 5.2, y * 2.07 + 1.3, s + 7);

    static uint Over(uint dst, uint src)
    {
        double sa = (src >> 24) / 255.0, da = (dst >> 24) / 255.0;
        double oa = sa + da * (1 - sa);
        if (oa <= 0) return 0;
        uint Ch(int sh) => (uint)Math.Round((((src >> sh) & 255) * sa + ((dst >> sh) & 255) * da * (1 - sa)) / oa);
        return ((uint)Math.Round(oa * 255) << 24) | (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
    }

    public static void Draw(Img layer, Plume p, int frame, int frames)
    {
        int W = layer.W, H = layer.H;
        var D = new double[W * H];
        var A = new double[W * H];
        double theta = Math.Atan2(-p.Rise, p.Drift), cs = Math.Cos(theta), sn = Math.Sin(theta);

        for (int k = 0; k < p.K; k++)
        {
            double a = ((double)frame / frames + (double)k / p.K) % 1.0;
            double cx = p.X + p.Drift * a + p.Wobble * Math.Sin(a * 5.2 + p.Seed);
            double cy = p.Y - 1 - p.Rise * Math.Pow(a, 0.85);
            double r = (p.R0 + (p.R1 - p.R0) * Math.Pow(a, 0.7)) * (0.86 + 0.3 * Hash(k, 3, p.Seed));
            double warp = r * (1.0 + 0.9 * a);
            double s = Math.Pow(1 - a, 0.85) * 1.15;
            int x0 = Math.Max(0, (int)(cx - r * 2 - 3)), x1 = Math.Min(W - 1, (int)(cx + r * 2 + 3));
            int y0 = Math.Max(0, (int)(cy - r * 2 - 3)), y1 = Math.Min(H - 1, (int)(cy + r * 2 + 3));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
                    double nx = Fbm(dx * 0.3 + k * 17.3, dy * 0.3 + k * 5.1, p.Seed);
                    double ny = Fbm(dx * 0.3 + k * 3.7 + 40, dy * 0.3 + k * 11.9 + 40, p.Seed + 3);
                    dx += (nx - 0.5) * warp * 1.25; dy += (ny - 0.5) * warp * 1.25;
                    double u = dx * cs + dy * sn, v = -dx * sn + dy * cs;
                    double q2 = (u / (r * 1.3)) * (u / (r * 1.3)) + (v / (r * 0.95)) * (v / (r * 0.95));
                    if (q2 >= 1) continue;
                    double w = Math.Pow(1 - q2, 1.2) * s;
                    D[y * W + x] += w;
                    A[y * W + x] += w * a;
                }
        }

        double Dens(int x, int y) => x < 0 || y < 0 || x >= W || y >= H ? 0 : D[y * W + x];
        var t = p.Tones;
        uint[] ramp = { t.Deep, t.Shadow, t.Base, t.Light, t.Hi };
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double d = D[y * W + x];
                if (d < p.Threshold) continue;
                double age = A[y * W + x] / d;
                double lit = (Dens(x + 1, y + 1) - Dens(x - 1, y - 1)) * 3.4;
                double l = 0.55 + p.Warm + 3.0 * Math.Pow(age, 0.9) + Math.Clamp(lit, -1.3, 1.3) - (d > 1.3 ? 0.7 : 0);
                uint rgb = ramp[Math.Clamp((int)Math.Round(l), 0, 4)] & 0x00FFFFFFu;
                double alpha = 1 - 0.45 * Math.Clamp((age - 0.5) / 0.5, 0, 1);
                if (d < p.Threshold + 0.14) alpha *= 0.6;
                uint src = ((uint)Math.Round(alpha * 255) << 24) | rgb;
                layer.P[y * W + x] = Over(layer.P[y * W + x], src);
            }
        var lonely = new List<int>();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if ((layer.P[y * W + x] >> 24) == 0) continue;
                bool Has(int xx, int yy) => xx >= 0 && yy >= 0 && xx < W && yy < H && (layer.P[yy * W + xx] >> 24) != 0;
                if (!Has(x - 1, y) && !Has(x + 1, y) && !Has(x, y - 1) && !Has(x, y + 1)) lonely.Add(y * W + x);
            }
        foreach (var i in lonely) layer.P[i] = 0;
    }
}
