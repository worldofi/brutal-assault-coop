// Makes the sharper, period-coloured textures out of the original ones, on the player's own computer.
// Recipes: "face" (Allied Assault characters), "cloth" (the expansions' uniforms and faces), "gun", "plain", "medic".
// C# 5: Windows PowerShell compiles it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

public static class BrutalTextures
{
    public class Picture
    {
        public int W, H;
        public float[][] P; // red, green, blue, alpha; top row first
        public Picture(int w, int h) { W = w; H = h; P = new[] { new float[w * h], new float[w * h], new float[w * h], new float[w * h] }; }
    }

    class Cloth
    {
        public Regex Path; public double R, G, B, Gain;
        public Cloth(string p, double r, double g, double b, double k) { Path = new Regex(p); R = r; G = g; B = b; Gain = k; }
    }

    // the cloth's real colour, and how much lighter or darker the original is made
    static readonly Cloth[] cloths = {
        new Cloth("sc_al_us_(inf|med|tank|pilot|gen)_(tunic|pants)", 112, 101, 72, .80),  // olive drab
        new Cloth("usa_paratrooper", 122, 108, 74, .80),                                  // M42 khaki
        new Cloth("sc_al_brit_(inf|cmd)_(tunic|pants)", 104, 90, 62, .92),                // battledress serge
        new Cloth("sc_al_brit_cmd_tunic", 150, 130, 92, 1.12),                            // khaki drill
        new Cloth("uk_air_pt_pants", 104, 90, 62, 1.05),
        new Cloth("it_ax_ital_vol_(tunic|pant)", 86, 90, 74, 1.15),                       // grigioverde
        new Cloth("uk_air_pt_coat", 128, 112, 76, 1.25),                                  // Denison smock
        new Cloth("soviet_infantry_pants|soviet_corporal_pants", 98, 88, 60, 1.35),
        new Cloth("soviet_(infantry|corporal)_tunic", 112, 97, 62, .95),
        new Cloth("soviet_officer_tunic", 108, 94, 62, .90),
        new Cloth("sc_ax_ital_inf_(tunic|pant)", 92, 96, 76, 1.0),
        new Cloth("brit-beret", 98, 34, 38, .62),
        new Cloth("colonel_hat|pants_colonel|tunic_colonel", 84, 90, 82, 1.0),            // field grey
    };

    static readonly float[] noiseCloth = Noise(777), noiseGun = Noise(12345);

    static float[] Noise(long s)
    {
        var a = new float[512 * 512];
        for (int i = 0; i < a.Length; i++) { s = s * 48271 % 2147483647; a[i] = (float)(s / 1073741823.5 - 1); }
        return a;
    }

    static double Ns(float[] g, double a, double b)
    {
        double fa = Math.Floor(a), fb = Math.Floor(b), u = a - fa, v = b - fb;
        int p = (int)fa, q = (int)fb;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        int r0 = (q & 511) << 9, r1 = ((q + 1) & 511) << 9, c0 = p & 511, c1 = (p + 1) & 511;
        return (g[r0 | c0] * (1 - u) + g[r0 | c1] * u) * (1 - v) + (g[r1 | c0] * (1 - u) + g[r1 | c1] * u) * v;
    }

    static double Lum(double r, double g, double b) { return .3 * r + .59 * g + .11 * b; }
    static double Clamp(double v) { return v < 0 ? 0 : v > 255 ? 255 : v; }
    static double Smooth(double a, double b, double v) { v = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return v * v * (3 - 2 * v); }
    static int In(int v, int n) { return v < 0 ? 0 : v >= n ? n - 1 : v; }

    // ---- enlarging and blurring

    static double Kernel(double t)
    {
        t = Math.Abs(t);
        return t < 1 ? (7 * t * t * t - 12 * t * t + 16.0 / 3) / 6 : t < 2 ? (-7.0 / 3 * t * t * t + 12 * t * t - 20 * t + 32.0 / 3) / 6 : 0;
    }

    static float[] Enlarge(float[] a, int w, int h, int W, int H)
    {
        var xi = new int[W * 4]; var xw = new float[W * 4]; var yi = new int[H * 4]; var yw = new float[H * 4];
        Steps(w, W, xi, xw); Steps(h, H, yi, yw);
        var t = new float[W * h]; var r = new float[W * H];
        Parallel.For(0, h, y => {
            for (int i = 0; i < W; i++) { float v = 0; for (int k = i * 4; k < i * 4 + 4; k++) v += a[y * w + xi[k]] * xw[k]; t[y * W + i] = v; }
        });
        Parallel.For(0, H, y => {
            for (int k = y * 4; k < y * 4 + 4; k++) { int o = yi[k] * W; float g = yw[k]; for (int i = 0; i < W; i++) r[y * W + i] += t[o + i] * g; }
        });
        return r;
    }

    static void Steps(int n, int N, int[] ix, float[] wt)
    {
        for (int i = 0; i < N; i++) {
            double p = (i + .5) * n / N - .5; int b = (int)Math.Floor(p);
            for (int d = -1; d <= 2; d++) { ix[i * 4 + d + 1] = In(b + d, n); wt[i * 4 + d + 1] = (float)Kernel(p - b - d); }
        }
    }

    static float[] Box(float[] a, int r, int W, int H)
    {
        var t = new float[W * H]; var q = new float[W * H]; double n = 2 * r + 1;
        Parallel.For(0, H, y => {
            double s = 0; int o = y * W;
            for (int i = -r; i <= r; i++) s += a[o + In(i, W)];
            for (int i = 0; i < W; i++) { t[o + i] = (float)(s / n); s += a[o + Math.Min(W - 1, i + r + 1)] - a[o + Math.Max(0, i - r)]; }
        });
        Parallel.For(0, W, i => {
            double s = 0;
            for (int y = -r; y <= r; y++) s += t[In(y, H) * W + i];
            for (int y = 0; y < H; y++) { q[y * W + i] = (float)(s / n); s += t[Math.Min(H - 1, y + r + 1) * W + i] - t[Math.Max(0, y - r) * W + i]; }
        });
        return q;
    }

    static float[] Blur(float[] a, int r, int W, int H) { return Box(Box(a, r, W, H), r, W, H); }

    static float[] Gauss(float[] a, double s, int W, int H)
    {
        if (s > 8) { int b = (int)Math.Round((Math.Sqrt(4 * s * s + 1) - 1) / 2); return Box(Box(Box(a, b, W, H), b, W, H), b, W, H); }
        int R = (int)Math.Ceiling(s * 2.5); var g = new float[2 * R + 1]; double q = 0;
        for (int i = -R; i <= R; i++) { double v = Math.Exp(-i * i / (2 * s * s)); g[i + R] = (float)v; q += v; }
        for (int i = 0; i < g.Length; i++) g[i] = (float)(g[i] / q);
        var t = new float[W * H]; var r = new float[W * H];
        Parallel.For(0, H, y => { for (int i = 0; i < W; i++) { float v = 0; for (int j = -R; j <= R; j++) v += a[y * W + In(i + j, W)] * g[j + R]; t[y * W + i] = v; } });
        Parallel.For(0, H, y => { for (int j = -R; j <= R; j++) { int o = In(y + j, H) * W; float k = g[j + R]; for (int i = 0; i < W; i++) r[y * W + i] += t[o + i] * k; } });
        return r;
    }

    // takes the jpeg blocks and grain off before enlarging: small differences between neighbours are smoothed away
    static void Denoise(Picture s, double strength)
    {
        double gamma = Math.Log(.25) / Math.Log(1 - strength / 255 - .00001);
        var y = new float[s.W * s.H]; var cb = new float[y.Length]; var cr = new float[y.Length];
        for (int i = 0; i < y.Length; i++) {
            double r = s.P[0][i], g = s.P[1][i], b = s.P[2][i], l = .299 * r + .587 * g + .114 * b;
            y[i] = (float)l; cb[i] = (float)((b - l) * .564); cr[i] = (float)((r - l) * .713);
        }
        foreach (var p in new[] { y, cb, cr }) {
            var line = new double[s.W];
            for (int j = 0; j < s.H; j++) {
                double left = p[j * s.W];
                for (int i = 0; i < s.W; i++) {
                    left = Pull(left, p[j * s.W + i], gamma);
                    line[i] = j == 0 ? left : Pull(line[i], left, gamma);
                    p[j * s.W + i] = (float)line[i];
                }
            }
        }
        for (int i = 0; i < y.Length; i++) {
            double r = y[i] + cr[i] / .713, b = y[i] + cb[i] / .564;
            s.P[0][i] = (float)Clamp(r); s.P[2][i] = (float)Clamp(b); s.P[1][i] = (float)Clamp((y[i] - .299 * r - .114 * b) / .587);
        }
    }

    static double Pull(double before, double now, double gamma) { double d = before - now; return now + Math.Pow(1 - Math.Min(255, Math.Abs(d)) / 255, gamma) * d; }

    // ---- the recipes

    /// <summary>Makes one texture. path decides the cloth; tint is null or red, green, blue, gain; patches is a picture laid over it or null.</summary>
    public static byte[] Make(string recipe, int W, int H, byte[] source, string sourcePath, byte[] second, string secondPath, string path, double[] tint, byte[] patches, bool tga)
    {
        var s = Load(source, sourcePath);
        var d = second == null ? null : secondPath.EndsWith(".dds") ? LoadDds(second) : Load(second, secondPath);
        Picture r = recipe == "plain" ? Plain(s, W, H, tint) : recipe == "medic" ? Medic(s, d, W, H, secondPath.EndsWith(".jpg")) : recipe == "gun" ? Gun(s, W, H, Regex.IsMatch(path, "piat|tripod"), tga) : recipe == "face" ? Face(s, d, W, H) : ClothTexture(s, d, W, H, path, tint, sourcePath.EndsWith(".jpg"), tga);
        if (patches != null) r = LayOver(r, patches);
        return tga ? SaveTga(r) : SaveJpg(r);
    }

    static float[][] Colours(Picture s, Picture d, int W, int H, Func<float[], float[]> low)
    {
        // the finer .dds gives the detail, the picture the game used till now its colours
        var c = new float[3][];
        for (int k = 0; k < 3; k++) {
            if (d == null || d.W <= s.W) { c[k] = Enlarge(s.P[k], s.W, s.H, W, H); continue; }
            var a = Enlarge(d.P[k], d.W, d.H, W, H);
            var x = low(a); var y = low(Enlarge(s.P[k], s.W, s.H, W, H));
            for (int i = 0; i < a.Length; i++) a[i] += y[i] - x[i];
            c[k] = a;
        }
        return c;
    }

    static double Core(double v, double t) { double a = Math.Abs(v); return a < t ? 0 : Math.Sign(v) * (a - t); }

    static Picture Face(Picture s, Picture d, int W, int H)
    {
        double z = W / 2048.0;
        var c = Colours(s, d, W, H, a => Gauss(a, 20 * z, W, H));
        for (int k = 0; k < 3; k++) c[k] = Gauss(c[k], Math.Max(.6, 1.2 * z), W, H);
        var y = new float[W * H];
        for (int i = 0; i < y.Length; i++) y[i] = (float)(.299 * c[0][i] + .587 * c[1][i] + .114 * c[2][i]);
        var b = Gauss(y, 5 * z, W, H); var f = Gauss(y, Math.Max(.8, 2.2 * z), W, H);
        var r = new Picture(W, H);
        for (int i = 0; i < y.Length; i++) {
            double e = Math.Max(-22, Math.Min(22, .55 * Core(y[i] - b[i], 1.2) + .9 * Core(y[i] - f[i], .6)));
            for (int k = 0; k < 3; k++) r.P[k][i] = (float)Clamp(c[k][i] + e);
        }
        r.P[3] = Enlarge(s.P[3], s.W, s.H, W, H);
        return r;
    }

    static Picture ClothTexture(Picture s, Picture d, int W, int H, string path, double[] tint, bool jpg, bool alpha)
    {
        if (jpg) Denoise(s, 1.5);
        var c = Colours(s, d, W, H, a => Blur(a, 14, W, H));
        bool face = Regex.IsMatch(path, "/faces/|hand"), metal = Regex.IsMatch(path, "helm|glasses|holster");
        bool denison = path.Contains("uk_air_pt_coat"), soviet = Regex.IsMatch(path, "soviet_(infantry|corporal)_pants"), corporal = path.Contains("corporal"), camo = path.Contains("ital_para");
        Cloth t = tint != null ? new Cloth("", tint[0], tint[1], tint[2], tint[3]) : Array.Find(cloths, q => q.Path.IsMatch(path));
        double mr = 0, mb = 0, tr = 0, tb = 0;
        if (t != null) {
            var rr = new List<double>(); var bb = new List<double>();
            for (int i = 0; i < s.P[0].Length; i += 3) {
                double r0 = s.P[0][i], b0 = s.P[2][i], y0 = Lum(r0, s.P[1][i], b0);
                if (y0 > 24 && y0 < 215) { rr.Add(r0 / y0); bb.Add(b0 / y0); }
            }
            rr.Sort(); bb.Sort();
            if (rr.Count == 0) t = null;
            else { mr = rr[rr.Count >> 1]; mb = bb[bb.Count >> 1]; double y1 = Lum(t.R, t.G, t.B); tr = t.R / y1; tb = t.B / y1; }
        }
        var y = new float[W * H];
        for (int i = 0; i < y.Length; i++) y[i] = (float)Lum(c[0][i], c[1][i], c[2][i]);
        var b1 = Blur(y, 2, W, H); var b2 = Blur(y, 6, W, H);
        var b3 = denison ? Blur(y, (int)Math.Round(W / 24.0), W, H) : soviet ? Blur(y, 9, W, H) : null;
        var b4 = soviet ? Blur(y, 40, W, H) : null;
        var o = new Picture(W, H); var n = noiseCloth;
        Parallel.For(0, H, j => {
            for (int i = 0; i < W; i++) {
                int p = j * W + i;
                double y0 = Math.Max(1, y[p]), r = c[0][p], g = c[1][p], b = c[2][p];
                if (t != null) {
                    double ry = r / y0, by = b / y0, dr = ry - mr, db = by - mb, w = Math.Exp(-(dr * dr + db * db) / (2 * .26 * .26));
                    ry += w * (tr - mr); by += w * (tb - mb);
                    if (soviet) { ry = tr; by = tb; }
                    double gy = (1 - .3 * ry - .11 * by) / .59;
                    double k = soviet ? (.25 * y0 + .3 * b3[p] + .45 * b4[p]) * (corporal ? 2.7 : 1.9) : y0 * (1 + w * (t.Gain - 1));
                    r = ry * k; g = gy * k; b = by * k;
                }
                if (denison) {
                    double u = i / (double)W, v = j / (double)H;
                    if ((u > .22 && u < .6 && v < .6) || (u >= .6 && v < .5) || (u > .39 && v >= .6)) {
                        double q = y0 / Math.Max(8, b3[p]), wk = 1 - Math.Max(0, Math.Min(1, (q - 1.35) / .35));
                        double a = Ns(n, i / (W * .085) + 3, j / (H * .055)) + .38 * Ns(n, i / 7.0, j / 46.0) + .12 * Ns(n, i / 2.5, j / 9.0);
                        double e = Ns(n, i / (W * .075) + 60, j / (H * .06) + 20) + .38 * Ns(n, i / 8.0 + 9, j / 40.0) + .12 * Ns(n, i / 2.5 + 5, j / 9.0);
                        double z0 = 0, z1 = 0, z2 = 0, z3 = -1;
                        if (e > .33) { z0 = .98; z1 = .74; z2 = .55; z3 = Math.Min(1, (e - .33) * 7); }
                        else if (a > .2) { z0 = .80; z1 = .92; z2 = .55; z3 = Math.Min(1, (a - .2) * 7); }
                        if (z3 >= 0) {
                            double k = z3 * wk * .85, l = e > .33 ? .62 : .74;
                            r = r * (1 - k) + k * y0 * 1.25 * l * z0 * 1.12; g = g * (1 - k) + k * y0 * 1.25 * l * z1 * 1.08; b = b * (1 - k) + k * y0 * 1.25 * l * z2;
                        }
                    }
                }
                if (camo && g > r * 1.02 && b > r * .8) {
                    double l = Lum(r, g, b), k = Math.Min(1, (g / r - 1.02) * 7);
                    r = r * (1 - k) + k * l * .97; g = g * (1 - k) + k * l * 1.08; b = b * (1 - k) + k * l * .74;
                }
                double sh = .75 * (y[p] - b1[p]) + .4 * (y[p] - b2[p]), ab = Math.Abs(sh);
                sh = ab < 1.2 ? 0 : Math.Sign(sh) * Math.Min(20, ab - 1.2);
                double dm;
                if (face) dm = .018 * Ns(n, i / 1.7, j / 1.7) + .014 * Ns(n, i / 4.5 + 31, j / 4.5);
                else if (metal) dm = .035 * Ns(n, i / 1.6, j / 1.6) + .04 * Ns(n, i / 9.0 + 50, j / 9.0) + .05 * Math.Max(0, Ns(n, i / 60.0 + j / 25.0, j / 1.6) - .8) * 5;
                else {
                    double th = Ns(n, i / 1.25, j / 7.0) * .5 + Ns(n, i / 7.0 + 99, j / 1.25) * .5, tw = Math.Sin((i + j) * 1.45) * (.6 + .4 * Ns(n, i / 40.0, j / 40.0));
                    dm = .075 * th + .022 * tw + .035 * Ns(n, i / 22.0 + 7, j / 22.0);
                }
                double m = 1 + dm * Math.Min(1, y0 / 40);
                o.P[0][p] = (float)Clamp(r * m + sh); o.P[1][p] = (float)Clamp(g * m + sh); o.P[2][p] = (float)Clamp(b * m + sh);
            }
        });
        if (alpha) o.P[3] = Enlarge(s.P[3], s.W, s.H, W, H);
        return o;
    }

    static Picture Gun(Picture s, int W, int H, bool plain, bool alpha)
    {
        int w = s.W, h = s.H, N = w * h;
        var wood = new float[N]; var lum = new float[N];
        for (int i = 0; i < N; i++) {
            double r = s.P[0][i], g = s.P[1][i], b = s.P[2][i], mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), sat = mx > 0 ? (mx - mn) / mx : 0;
            double hue = mx == mn ? 0 : mx == r ? 60 * (g - b) / (mx - mn) : 999;
            lum[i] = (float)Lum(r, g, b);
            wood[i] = (float)((hue >= -14 && hue < 50 ? Smooth(.16, .36, sat) : 0) * Smooth(5, 14, mx));
        }
        var wd = Blur(wood, 5, w, h); var gx = new float[N]; var gy = new float[N];
        for (int y = 1; y < h - 1; y++) for (int i = 1; i < w - 1; i++) { gx[y * w + i] = Math.Abs(lum[y * w + i + 1] - lum[y * w + i - 1]); gy[y * w + i] = Math.Abs(lum[(y + 1) * w + i] - lum[(y - 1) * w + i]); }
        var bx = Blur(gx, 14, w, h); var by = Blur(gy, 14, w, h); var hor = new float[N];
        for (int i = 0; i < N; i++) hor[i] = (float)Smooth(.75, 1.35, (by[i] + .3) / (bx[i] + .3));
        var ms = new List<float>();
        for (int i = 0; i < N; i += 7) if (wd[i] < .2 && lum[i] > 12) ms.Add(lum[i]);
        ms.Sort();
        double med = ms.Count > 0 ? ms[ms.Count >> 1] : 50, gain = plain ? 1 : Math.Max(.8, Math.Min(1.55, 52 / med)), ds = plain ? .75 : .22;
        var c = new[] { Enlarge(s.P[0], w, h, W, H), Enlarge(s.P[1], w, h, W, H), Enlarge(s.P[2], w, h, W, H) };
        var WD = Enlarge(wd, w, h, W, H); var HO = Enlarge(hor, w, h, W, H); var Y = new float[W * H];
        for (int i = 0; i < Y.Length; i++) Y[i] = (float)Lum(c[0][i], c[1][i], c[2][i]);
        var b1 = Blur(Y, 3, W, H); var b2 = Blur(Y, 9, W, H); var o = new Picture(W, H); var n = noiseGun;
        Parallel.For(0, H, y => {
            for (int i = 0; i < W; i++) {
                int p = y * W + i; double q = Math.Max(0, Math.Min(1, WD[p])), y0 = Math.Max(1, Y[p]);
                double sh = .6 * (Y[p] - b1[p]) + .35 * (Y[p] - b2[p]), ab = Math.Abs(sh);
                sh = ab < 2.5 ? 0 : Math.Sign(sh) * Math.Min(20, ab - 2.5);
                double dm = .040 * Ns(n, i / 1.6, y / 1.6) + .032 * Ns(n, i / 5.5 + 90, y / 5.5) + .045 * Ns(n, i / 38.0, y / 38.0 + 17);
                double s1 = Ns(n, i / 70.0 + y / 31.0, y / 1.7 - i / 9.0), s2 = Ns(n, i / 2.1 + y / 14.0, y / 85.0);
                dm += (s1 > .78 ? .16 * (s1 - .78) / .22 : 0) + (s2 > .83 ? .13 * (s2 - .83) / .17 : 0);
                double wh = .075 * Ns(n, i / 85.0, y / 2.6) + .055 * Ns(n, i / 24.0 + 40, y / 1.5) + .06 * Ns(n, i / 150.0, y / 11.0);
                double wv = .075 * Ns(n, y / 85.0, i / 2.6) + .055 * Ns(n, y / 24.0 + 40, i / 1.5) + .06 * Ns(n, y / 150.0, i / 11.0);
                double dw = wh * HO[p] + wv * (1 - HO[p]), m = (1 + dm * Smooth(6, 26, y0)) * gain, k = 1 + dw * 1.25;
                for (int z = 0; z < 3; z++) {
                    double v = c[z][p];
                    o.P[z][p] = (float)Clamp((y0 + (v - y0) * ds) * (z == 2 ? 1.015 : 1) * m * (1 - q) + (y0 + (v - y0) * .96) * k * q + sh);
                }
            }
        });
        if (alpha) o.P[3] = Enlarge(s.P[3], w, h, W, H);
        return o;
    }

    // only enlarged; tint here is saturation and the gains of red, green and blue
    static Picture Plain(Picture s, int W, int H, double[] tint)
    {
        var r = new Picture(W, H);
        for (int k = 0; k < 3; k++) r.P[k] = s.W == W && s.H == H ? s.P[k] : Enlarge(s.P[k], s.W, s.H, W, H);
        if (tint != null)
            for (int i = 0; i < W * H; i++) {
                double y = .299 * r.P[0][i] + .587 * r.P[1][i] + .114 * r.P[2][i];
                for (int k = 0; k < 3; k++) r.P[k][i] = (float)Clamp((y + (r.P[k][i] - y) * tint[0]) * tint[k + 1]);
            }
        return r;
    }

    // the medic: his armbands on HRRTM's jacket (places on a 2048 x 2048 sheet)
    static Picture Medic(Picture jacket, Picture medic, int W, int H, bool jpg)
    {
        var r = Plain(jacket, W, H, null);
        var m = ClothTexture(medic, null, W, H, "usmaintt/sc_al_us_med_tunic", null, jpg, false);
        foreach (var q in new[] { new[] { 650, 1140, 230, 840 }, new[] { 1230, 1120, 770, 230 } })
            for (int y = q[1]; y < q[1] + q[3]; y++) for (int i = q[0]; i < q[0] + q[2]; i++) for (int k = 0; k < 3; k++) r.P[k][y * W + i] = m.P[k][y * W + i];
        return r;
    }

    static Picture LayOver(Picture a, byte[] png)
    {
        var p = LoadBitmap(png); var r = new Picture(p.W, p.H); var rnd = new Random(1);
        for (int k = 0; k < 3; k++) r.P[k] = a.W == p.W && a.H == p.H ? a.P[k] : Enlarge(a.P[k], a.W, a.H, p.W, p.H);
        for (int i = 0; i < p.W * p.H; i++) {
            double al = p.P[3][i] / 255 * .93;
            if (al <= 0) continue;
            for (int k = 0; k < 3; k++) r.P[k][i] = (float)Clamp(r.P[k][i] * (1 - al) + Clamp(p.P[k][i] + rnd.NextDouble() * 9 - 4.5) * al);
        }
        return r;
    }

    // ---- reading and writing pictures

    static Picture Load(byte[] d, string path) { return path.EndsWith(".tga") ? LoadTga(d) : LoadBitmap(d); }

    static Picture LoadBitmap(byte[] d)
    {
        using (var m = new MemoryStream(d)) using (var b = new Bitmap(m)) {
            var r = new Picture(b.Width, b.Height); var px = new byte[b.Width * b.Height * 4];
            using (var c = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb)) {
                using (var g = Graphics.FromImage(c)) { g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy; g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }
                var l = c.LockBits(new Rectangle(0, 0, c.Width, c.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(l.Scan0, px, 0, px.Length); c.UnlockBits(l);
            }
            for (int i = 0; i < r.W * r.H; i++) { r.P[2][i] = px[i * 4]; r.P[1][i] = px[i * 4 + 1]; r.P[0][i] = px[i * 4 + 2]; r.P[3][i] = px[i * 4 + 3]; }
            return r;
        }
    }

    static Picture LoadTga(byte[] d)
    {
        int type = d[2], w = BitConverter.ToUInt16(d, 12), h = BitConverter.ToUInt16(d, 14), n = d[16] / 8, o = 18 + d[0], i = 0;
        if ((type != 2 && type != 10) || n < 3) throw new InvalidDataException("unsupported tga");
        bool top = (d[17] & 32) != 0; var r = new Picture(w, h);
        while (i < w * h) {
            int run = w * h; bool rle = false;
            if (type == 10) { int c = d[o++]; run = (c & 127) + 1; rle = (c & 128) != 0; }
            for (int k = 0; k < run && i < w * h; k++, i++) {
                int y = i / w, p = (top ? y : h - 1 - y) * w + i % w;
                r.P[2][p] = d[o]; r.P[1][p] = d[o + 1]; r.P[0][p] = d[o + 2]; r.P[3][p] = n > 3 ? d[o + 3] : 255;
                if (!rle) o += n;
            }
            if (rle) o += n;
        }
        return r;
    }

    static Picture LoadDds(byte[] d)
    {
        int h = BitConverter.ToInt32(d, 12), w = BitConverter.ToInt32(d, 16), o = 128;
        string cc = System.Text.Encoding.ASCII.GetString(d, 84, 4);
        if (cc != "DXT1" && cc != "DXT3" && cc != "DXT5") throw new InvalidDataException("unsupported dds " + cc);
        var r = new Picture(w, h); var c = new double[4, 3];
        for (int by = 0; by < h; by += 4) for (int bx = 0; bx < w; bx += 4) {
            if (cc != "DXT1") o += 8; // (the alpha comes from the other picture)
            int a = BitConverter.ToUInt16(d, o), b = BitConverter.ToUInt16(d, o + 2); uint bits = BitConverter.ToUInt32(d, o + 4); o += 8;
            Rgb(a, c, 0); Rgb(b, c, 1);
            for (int k = 0; k < 3; k++)
                if (a > b || cc != "DXT1") { c[2, k] = (2 * c[0, k] + c[1, k]) / 3; c[3, k] = (c[0, k] + 2 * c[1, k]) / 3; }
                else { c[2, k] = (c[0, k] + c[1, k]) / 2; c[3, k] = 0; }
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++, bits >>= 2) {
                if (by + y >= h || bx + x >= w) continue;
                int p = (by + y) * w + bx + x;
                for (int k = 0; k < 3; k++) r.P[k][p] = (float)c[bits & 3, k];
                r.P[3][p] = 255;
            }
        }
        return r;
    }

    static void Rgb(int v, double[,] c, int n) { c[n, 0] = (v >> 11 & 31) * 255 / 31.0; c[n, 1] = (v >> 5 & 63) * 255 / 63.0; c[n, 2] = (v & 31) * 255 / 31.0; }

    static byte B(float v) { return (byte)Math.Round(Clamp(v)); }

    static byte[] SaveTga(Picture r)
    {
        var g = new byte[18 + r.W * r.H * 4];
        g[2] = 2; g[12] = (byte)r.W; g[13] = (byte)(r.W >> 8); g[14] = (byte)r.H; g[15] = (byte)(r.H >> 8); g[16] = 32; g[17] = 8;
        for (int y = 0; y < r.H; y++) for (int i = 0; i < r.W; i++) {
            int a = y * r.W + i, b = 18 + ((r.H - 1 - y) * r.W + i) * 4;
            g[b] = B(r.P[2][a]); g[b + 1] = B(r.P[1][a]); g[b + 2] = B(r.P[0][a]); g[b + 3] = B(r.P[3][a]);
        }
        return g;
    }

    static byte[] SaveJpg(Picture r)
    {
        int stride = (r.W * 3 + 3) & ~3; var px = new byte[stride * r.H];
        for (int y = 0; y < r.H; y++) for (int i = 0; i < r.W; i++) { int a = y * r.W + i, b = y * stride + i * 3; px[b] = B(r.P[2][a]); px[b + 1] = B(r.P[1][a]); px[b + 2] = B(r.P[0][a]); }
        using (var t = new Bitmap(r.W, r.H, PixelFormat.Format24bppRgb)) {
            var l = t.LockBits(new Rectangle(0, 0, r.W, r.H), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            Marshal.Copy(px, 0, l.Scan0, px.Length); t.UnlockBits(l);
            ImageCodecInfo jpg = null;
            foreach (var c in ImageCodecInfo.GetImageEncoders()) if (c.MimeType == "image/jpeg") jpg = c;
            var q = new EncoderParameters(1); q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
            var m = new MemoryStream(); t.Save(m, jpg, q);
            return m.ToArray();
        }
    }
}
