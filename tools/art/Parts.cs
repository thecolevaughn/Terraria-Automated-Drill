// Machine parts the sprites are built from. Everything faces right, drill first.
using static Sh;

public static class Parts
{
    static double Mod(double a, double b) => (a % b + b) % b;

    /// <summary>A spiral drill cone with a stepped thread silhouette.</summary>
    public static void Cone(this Img g, double x0, double cy, double r, double len, Ramp body, Ramp edge,
        double pitch = 6, double slant = 0.5, double tip = 0.6, Ramp? glow = null, double phase = 0)
    {
        double Rad(double px, double py)
        {
            double u = Math.Clamp((px - x0) / len, 0, 1);
            double rr = r * (1 - u) + tip * u;
            if (Mod(px + slant * (py - cy) + phase, pitch) >= pitch - 2 && u < 0.82) rr += 0.8;
            return rr;
        }
        Shape s = (px, py) => px >= x0 && px < x0 + len && Math.Abs(py - cy) <= Rad(px, py);
        g.Part(s, (x, y, m) =>
        {
            double px = x + 0.5, py = y + 0.5;
            double v = (py - cy) / Math.Max(1, Rad(px, py));
            double p = Mod(px + slant * (py - cy) + 1.6 * v * v + phase, pitch);
            if (p < 1)
            {
                if (glow is Ramp gl) return v < -0.45 ? gl.Hi : v < 0.3 ? gl.Light : v < 0.7 ? gl.Base : gl.Shadow;
                return v < -0.5 ? edge.Base : v < 0.5 ? edge.Shadow : edge.Deep;
            }
            if (p < 2) return v < -0.2 ? body.Hi : v < 0.4 ? body.Light : v < 0.75 ? edge.Base : edge.Shadow;
            if (!m(x, y - 1) && v < 0) return body.Hi;
            return v < -0.68 ? edge.Light : v < 0.3 ? body.Base : v < 0.7 ? edge.Base : edge.Shadow;
        });
    }

    /// <summary>The banded ring a drill bit sits in.</summary>
    public static void Collar(this Img g, int x, int y, int w, int h, Ramp r)
    {
        g.Part(Round(x, y, w, h, 1.4), (px, py, m) =>
        {
            int ry = py - y;
            if (ry == 2 || ry == 4) return r.Hi;
            if (ry >= h - 3) return r.Shadow;
            if (px == x) return r.Light;
            return px >= x + w - 2 ? r.Shadow : r.Base;
        });
    }

    public static void Gauge(this Img g, double cx, double cy, double r = 3)
    {
        g.Part(Ell(cx, cy, r, r), Shade.Ball(Mat.Brass, cx, cy, r));
        g.Part(Ell(cx, cy, r - 1.2, r - 1.2), Shade.Flat(Col.H("f1ead2")), false);
        g.Dot(cx, cy, Col.H("2a2030"));
        g.Dot(cx + 0.8, cy - 0.8, Col.H("c8362c"));
    }

    /// <summary>Caterpillar track with road wheels.</summary>
    public static void Treads(this Img g, int x, int y, int w, int h, Ramp hub, int wheels = 0, int phase = 0, int period = 3, Ramp? wheel = null)
    {
        double rad = h / 2.0, cy = y + rad, left = x + rad, right = x + w - rad;
        var r = Mat.Rubber;
        g.Part(Round(x, y, w, h, rad), (px, py, m) =>
        {
            double cx = px + 0.5, yy = py + 0.5;
            double dist, s;
            if (cx < left) { double a = Math.Atan2(yy - cy, cx - left); if (a < 0) a += 2 * Math.PI; dist = Math.Sqrt((cx - left) * (cx - left) + (yy - cy) * (yy - cy)); s = a * rad; }
            else if (cx > right) { double a = Math.Atan2(yy - cy, cx - right); dist = Math.Sqrt((cx - right) * (cx - right) + (yy - cy) * (yy - cy)); s = a * rad; }
            else { dist = Math.Abs(yy - cy); s = cx; }
            s += yy < cy ? -phase : phase;
            if (dist < rad - 1.9) return r.Deep;
            if (Mod(Math.Floor(s), period) == 0) return r.Deep;
            return yy < cy - rad + 1 ? r.Hi : yy < cy ? r.Light : r.Base;
        });
        double wr = Math.Max(2, rad - 1.8);
        int n = wheels > 0 ? wheels : Math.Max(2, (int)Math.Round((right - left) / (wr * 2 + 2)) + 1);
        for (int i = 0; i < n; i++)
        {
            double cx = left + (right - left) * i / (n - 1.0);
            g.Part(Ell(cx, cy, wr, wr), Shade.Ball(wheel ?? Mat.Steel, cx, cy, wr));
            if (wheel is null)
            {
                g.Part(Ell(cx, cy, wr * 0.55, wr * 0.55), Shade.Ball(hub, cx, cy, wr * 0.55), false);
                g.Dot(cx, cy, Mat.Line);
            }
            else g.Dot(cx, cy, hub.Light);
        }
    }

    public static void Exhaust(this Img g, int x, int top, int bottom, Ramp r, int w = 4)
    {
        g.Part(Rect(x, top + 2, w, bottom - top - 2), Shade.Post(r, x, x + w));
        g.Part(Rect(x - 1, top, w + 2, 3), Shade.Post(r, x - 1, x + w + 1));
    }
}
