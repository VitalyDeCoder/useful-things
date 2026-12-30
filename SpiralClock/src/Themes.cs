// Десять эпох. Каждая меняет материал, цифры, стрелки и «линзу», но не принцип спирали.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace SpiralClock
{
    public static class Themes
    {
        public static readonly Theme[] All = {
            new Rome(), new Astrolabe(), new Sumi(), new Steampunk(), new Bauhaus(),
            new Deco(), new Synthwave(), new Minimal(), new Hologram(), new Galaxy()
        };
        public static string Roman(int n)
        {
            if (n == 0) return "N"; // nulla — так средневековые писцы обозначали ноль
            string s = ""; int[] v = { 10, 9, 5, 4, 1 }; string[] r = { "X", "IX", "V", "IV", "I" };
            for (int i = 0; i < v.Length; i++) while (n >= v[i]) { s += r[i]; n -= v[i]; }
            return s;
        }
        public static double Gauss(Random r) { return Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()); }
    }

    // ───────────── Рим, I век: мрамор, меандр, лавровый венок
    class Rome : Theme
    {
        public Rome()
        {
            Era = "I век"; EnEra = "1st century"; Name = "Рим"; En = "Rome"; Font = new FontFamily("Palatino Linotype, Georgia"); Weight = FontWeights.Bold;
            FOut = 13; FIn = 9; Ink = G.B("#4A2A1C"); Halo = G.Pn("#B8FFFAF0", 1.4);
            HourFill = G.Lg(-3, 0, 3, 0, "#6E4A1E", 0, "#D9A85A", 0.45, "#8A5C26", 1); HourPen = G.Pn("#4A2E10", 0.4);
            MinFill = HourFill; MinPen = HourPen; SecFill = G.B("#9E2B1F"); LensR = 9.2;
        }
        public override string Num(int h) { return Themes.Roman(h); }
        public override void Face(DrawingContext dc)
        {
            Shadow(dc, 109);
            G.Disc(dc, G.Lg(-80, -80, 80, 80, "#F4E9D6", 0, "#CDB593", 1), G.Pn("#8C6F4C", 0.8), 109);
            G.Disc(dc, G.B("#A5482F"), null, 107); G.Disc(dc, G.B("#F0E2CA"), null, 98);
            const int n = 40; double u = 360.0 / n; var pen = G.Pn("#F6E7CC", 1.25);
            G.Disc(dc, null, G.Pn("#F6E7CC", 0.7), 106); G.Disc(dc, null, G.Pn("#F6E7CC", 0.7), 99.2);
            double[] m = { 0, 0, 0, 1, .8, 1, .8, .32, .38, .32, .38, .64 };
            for (int i = 0; i < n; i++)
            {
                var pts = new List<Point>();
                for (int k = 0; k < m.Length; k += 2) pts.Add(G.P(100.6 + m[k + 1] * 4.2, (i + m[k]) * u));
                dc.DrawGeometry(null, pen, G.Poly(pts, false));
                dc.DrawGeometry(null, pen, G.Arc(100.6, i * u, (i + 1) * u));
            }
            G.Disc(dc, G.Rg(-25, -35, 150, "#FFFDF8", 0, "#F1E8DA", 0.6, "#D9C9B0", 1), G.Pn("#7A5A3A", 0.7), 97);
            dc.PushClip(G.Circle(0, 0, 97));
            var r = new Random(7);
            for (int i = 0; i < 26; i++)
            {   // прожилки мрамора
                double x = r.Next(-110, 60), y = r.Next(-110, 90); var pts = new List<Point>();
                double dir = 0.5 + r.NextDouble() * 0.5;
                for (int k = 0; k < 40; k++) { pts.Add(new Point(x, y)); x += 3.4; y += dir * 3 + (r.NextDouble() - 0.5) * 5; }
                dc.DrawGeometry(null, G.Pn(i % 4 == 0 ? "#30806A58" : "#188A7868", 0.4 + r.NextDouble() * 1.3), G.Poly(pts, false));
            }
            dc.Pop();
            dc.DrawGeometry(null, G.Pn("#A0FFFFFF", 1), G.Move(G.Spiral(0, 24, -12), 0.5, 0.6, 0, 1));
            dc.DrawGeometry(null, G.Pn("#B08C6844", 0.8), G.Spiral(0, 24, -12));
            dc.DrawGeometry(null, G.Pn("#B08C6844", 0.8), G.Spiral(0, 12, 12));
            Ticks(dc, 95.5, 93, 92, G.Pn("#8C6844", 0.5), G.Pn("#A5482F", 1.3));
        }
        public override void Trail(DrawingContext dc, double h) { dc.DrawGeometry(G.B("#2EB5482A"), null, G.Band(0, h)); }
        public override Geometry Hour(double l)
        {   // гладиус
            return G.Union(G.Poly(true, -2.6, -8, -2.2, -l + 9, 0, -l, 2.2, -l + 9, 2.6, -8), G.Poly(true, -5.5, -8, 5.5, -8, 5.5, -5.6, -5.5, -5.6), G.Poly(true, -1.2, -6, 1.2, -6, 1.2, 8, -1.2, 8), G.Circle(0, 9, 2.4));
        }
        public override Geometry Minute()
        {   // копьё
            return G.Union(G.Poly(true, -0.7, 16, -0.6, -80, 0.6, -80, 0.7, 16), G.Poly(true, 0, -92, 2.2, -82, 0, -78, -2.2, -82));
        }
        static readonly Geometry leaf = G.Path("M0,0 Q1.7,-1.9 0,-4.4 Q-1.7,-1.9 0,0 Z");
        public override void Lens(DrawingContext dc, double deg)
        {
            G.Disc(dc, null, G.Pn("#6B7A2C", 0.7), LensR);
            for (int i = 0; i < 22; i++)
            {
                double a = 14 + i * 15.8; if (a > 352) break; bool left = a > 180; var p = G.P(LensR, a);
                dc.DrawGeometry(G.B(i % 2 == 0 ? "#7F9238" : "#5F7328"), G.Pn("#3F4D18", 0.2), G.Move(leaf, p.X, p.Y, (left ? a + 90 : a - 90) + (left ? -1 : 1) * (i % 2 == 0 ? 32 : -28), 0.95));
            }
        }
        public override void Hub(DrawingContext dc) { G.Disc(dc, G.Rg(-1, -1, 6, "#F0CB84", 0, "#7A5220", 1), G.Pn("#4A2E10", 0.4), 4.2); G.Disc(dc, G.B("#4A2E10"), null, 1); }
    }

    // ───────────── Прага, 1410: астролябия, небо меняется вдоль спирали
    class Astrolabe : Theme
    {
        static readonly Brush gold = G.Lg(-60, -90, 60, 90, "#FFF0B8", 0, "#D9A93F", 0.45, "#8E621A", 0.75, "#F2D27A", 1);
        public Astrolabe()
        {
            Era = "1410"; Name = "Прага"; En = "Prague"; Font = new FontFamily("Old English Text MT, Palatino Linotype"); FOut = 15; FIn = 11.5;
            Ink = G.B("#FFE9A8"); Halo = G.Pn("#B00A1230", 1.5); HourFill = gold; HourPen = G.Pn("#4A3208", 0.4);
            MinFill = G.Lg(-2, 0, 2, 0, "#FFFFFF", 0, "#9AA6B8", 1); MinPen = G.Pn("#2A3040", 0.35); SecFill = G.B("#E8604A"); LensR = 9;
        }
        static Color Sky(double h)
        {
            double[] t = { 0, 4.5, 6.2, 8, 12, 16, 18.6, 20.3, 24 };
            string[] c = { "#0A1138", "#182058", "#C8683E", "#3E86C4", "#5AA6DC", "#3E80BE", "#C2583C", "#22205A", "#0A1138" };
            for (int i = 1; i < t.Length; i++) if (h <= t[i])
                { float f = (float)((h - t[i - 1]) / (t[i] - t[i - 1])); return Color.Add(Color.Multiply(G.C(c[i - 1]), 1 - f), Color.Multiply(G.C(c[i]), f)); }
            return G.C(c[8]);
        }
        public override void Face(DrawingContext dc)
        {
            Shadow(dc, 110);
            G.Disc(dc, gold, G.Pn("#5A3E10", 0.6), 110); G.Disc(dc, G.B("#101A44"), G.Pn("#5A3E10", 0.5), 108);
            for (int i = 0; i < 12; i++)
            {   // знаки зодиака
                var p = G.P(102.3, i * 30 + 15);
                dc.DrawGeometry(gold, null, G.Move(G.Text(((char)(0x2648 + i)).ToString() + "\uFE0E", new FontFamily("Segoe UI Symbol"), FontWeights.Normal, 9), p.X, p.Y, i * 30 + 15, 1));
                dc.DrawLine(G.Pn(gold, 0.6), G.P(97, i * 30), G.P(108, i * 30));
                for (int k = 1; k < 6; k++) if (k < 2 || k > 4) G.Dot(dc, gold, null, G.P(102.3, i * 30 + k * 5), 0.5);
            }
            G.Disc(dc, gold, G.Pn("#5A3E10", 0.4), 97.5); G.Disc(dc, G.B("#0A1138"), null, 95.8);
            for (double h = 0; h < 24; h += 0.1)
            { var b = new SolidColorBrush(Sky(h)); dc.DrawGeometry(b, new Pen(b, 0.3), G.Ribbon(h, Math.Min(24, h + 0.13), delegate { return -12; }, delegate { return 12; })); }
            var r = new Random(3);
            for (int i = 0; i < 260; i++)
            {
                double h = r.NextDouble() < 0.6 ? r.NextDouble() * 5.2 : 20 + r.NextDouble() * 4;
                G.Dot(dc, G.B(r.Next(3) == 0 ? "#FFFFFFFF" : "#90FFE9B0"), null, G.P(G.Rad(h) + (r.NextDouble() - 0.5) * 23, h * 30), 0.15 + r.NextDouble() * 0.45);
            }
            dc.DrawGeometry(null, G.Pn(gold, 1.1), G.Spiral(0, 24, -12)); dc.DrawGeometry(null, G.Pn(gold, 0.8), G.Spiral(0, 12, 12));
            dc.DrawLine(G.Pn(gold, 0.8), G.P(67, 0), G.P(95, 0));
            Ticks(dc, 95, 92.8, 91.5, G.Pn("#D9A93F", 0.4), G.Pn("#FFE9A8", 0.9));
            G.Disc(dc, G.B("#0A1138"), null, 18.6);
            for (int i = 0; i < 16; i++) dc.DrawGeometry(gold, null, G.Move(G.Poly(true, -1.6, -7, 0, -17.5, 1.6, -7), 0, 0, i * 22.5, i % 2 == 0 ? 1 : 0.72));
        }
        public override void Trail(DrawingContext dc, double h) { dc.DrawGeometry(null, G.Pn("#FFFFE9A8", 1.8), G.Spiral(0, h, -12)); }
        public override Geometry Hour(double l)
        {
            return G.Union(G.Poly(true, -1.4, 10, -1.1, -l, 1.1, -l, 1.4, 10), G.Poly(true, 0, -l + 1, 3.2, -l + 7, 0, -l + 13, -3.2, -l + 7), G.Circle(0, 12, 3));
        }
        public override Geometry Minute()
        {   // месяц на конце
            return G.Union(G.Poly(true, -0.7, 14, -0.55, -83, 0.55, -83, 0.7, 14), G.Path("M-3.4,-91 A4.2,4.2 0 1 0 3.4,-91 A3.6,3.6 0 0 1 -3.4,-91 Z"));
        }
        public override void Lens(DrawingContext dc, double deg)
        {   // солнце обрамляет текущий час
            for (int i = 0; i < 24; i++) dc.DrawGeometry(gold, G.Pn("#5A3E10", 0.15), G.Move(G.Poly(true, -1, -LensR, 0, -LensR - (i % 2 == 0 ? 4 : 2.4), 1, -LensR), 0, 0, i * 15, 1));
            G.Disc(dc, null, G.Pn("#5A3E10", 1.9), LensR); G.Disc(dc, null, G.Pn("#FFE08A", 1.3), LensR);
        }
        public override void Hub(DrawingContext dc) { G.Disc(dc, gold, G.Pn("#5A3E10", 0.4), 5); G.Disc(dc, G.B("#101A44"), null, 2); }
    }

    // ───────────── Киото, 1650: тушь на рисовой бумаге
    class Sumi : Theme
    {
        public Sumi()
        {
            Era = "1650"; Name = "Киото"; En = "Kyoto"; Font = new FontFamily("SimSun, MS Gothic, Yu Gothic"); Weight = FontWeights.Bold;
            FOut = 13.5; FIn = 10; Ink = G.B("#1B1815"); Halo = G.Pn("#C0F6F0E2", 1.6);
            HourFill = G.B("#F0181512"); MinFill = G.B("#C8302B26"); SecFill = G.B("#B8281C"); ShadowOpacity = 0; LensR = 9.6;
        }
        public override string Num(int h)
        {
            const string d = "〇一二三四五六七八九"; if (h < 10) return d[h].ToString(); if (h == 10) return "十";
            if (h < 20) return "十" + d[h - 10]; return h == 20 ? "二十" : "廿" + d[h - 20];
        }
        static double Wob(double h) { return Math.Sin(h * 3.1) * 0.35 + Math.Sin(h * 7.7) * 0.22; }
        public override void Face(DrawingContext dc)
        {
            Shadow(dc, 106); var r = new Random(12); var pts = new List<Point>();
            for (int i = 0; i < 240; i++) pts.Add(G.P(106.5 + r.NextDouble() * 1.4 + Math.Sin(i * 0.4), i * 1.5));
            var sheet = G.Poly(pts, true);
            dc.DrawGeometry(G.Rg(-20, -30, 145, "#FCF8EE", 0, "#F1E8D4", 0.65, "#DCCBA8", 1), G.Pn("#B8A580", 0.4), sheet);
            dc.PushClip(sheet);
            for (int i = 0; i < 420; i++)
            {   // волокна бумаги
                double x = r.Next(-108, 108), y = r.Next(-108, 108), a = r.NextDouble() * 6.3, l = 2 + r.NextDouble() * 6;
                dc.DrawLine(G.Pn(i % 3 == 0 ? "#30A08050" : "#50FFFFFF", 0.25), new Point(x, y), new Point(x + l * Math.Cos(a), y + l * Math.Sin(a)));
            }
            dc.Pop();
            // одна спираль — один мазок: густой вход, сухой выход
            for (int k = 0; k < 9; k++)
            {
                double off = (k - 4) * 0.36, end = 24 - r.NextDouble() * 2.6 * Math.Abs(k - 4) / 2; int kk = k;
                dc.DrawGeometry(G.B("#C01C1815"), null, G.Ribbon(-0.35, end, h => -12 + off * W(h) + Wob(h + kk) * 0.5, h => -12 + (off + 0.34) * W(h) + Wob(h + kk) * 0.5));
            }
            for (int i = 0; i < 26; i++) G.Dot(dc, G.B("#B01C1815"), null, G.P(66 + Themes.Gauss(r) * 5, -14 + Themes.Gauss(r) * 5), 0.15 + r.NextDouble() * 0.6);
            for (int i = 0; i < 60; i++) G.Dot(dc, G.B(i % 5 == 0 ? "#D01C1815" : "#701C1815"), null, G.P(96, i * 6), i % 5 == 0 ? 1.15 : 0.45);
            // печать мастера
            dc.PushTransform(new TranslateTransform(0, 9.5)); dc.PushTransform(new RotateTransform(-4));
            dc.DrawRoundedRectangle(G.B("#C8301F"), null, new Rect(-4.2, -4.2, 8.4, 8.4), 1, 1);
            dc.DrawGeometry(G.B("#FBF3E4"), null, G.Text("時", Font, Weight, 6.4)); dc.Pop(); dc.Pop();
        }
        static double W(double h) { return 1.25 - 0.8 * Math.Max(0, h) / 24 + (h < 0.6 ? 0.5 * (0.6 - h) : 0); }
        public override void Trail(DrawingContext dc, double h)
        {
            dc.DrawGeometry(G.B("#14302820"), null, G.Ribbon(0, h, x => -9 + Wob(x), x => 9.5 + Wob(x * 1.7)));
            dc.DrawGeometry(G.B("#12302820"), null, G.Ribbon(0, h, x => -6 + Wob(x * 2) * 2, x => 7.5 + Wob(x * 1.3) * 2));
        }
        public override Geometry Hour(double l)
        {
            return G.Poly(true, -1.6, 9, -2.7, 4, -2.3, -l * 0.3, -1.7, -l * 0.62, -1.9, -l * 0.8, -0.9, -l + 1.6, 0.4, -l - 0.4, 1.1, -l + 3, 1.7, -l * 0.7, 1.9, -l * 0.35, 2.7, 2, 1.4, 10);
        }
        public override Geometry Minute() { return G.Poly(true, -0.8, 14, -1.4, 6, -0.8, -40, -0.95, -66, -0.25, -92, 0.3, -93, 0.75, -60, 1.0, -20, 1.3, 7); }
        public override Geometry Second() { return G.Circle(0, -96, 1.9); }
        public override void Lens(DrawingContext dc, double deg)
        {   // энсо — незамкнутый круг
            for (int k = 0; k < 5; k++)
            {
                var a = new List<Point>(); var b = new List<Point>(); double end = 336 - k * 9;
                for (int i = 0; i <= 60; i++)
                {
                    double f = i / 60.0, w = 1.0 - 0.65 * f, c = LensR + Math.Sin(f * 5) * 0.4 + (k - 2) * 0.42 * w;
                    a.Add(G.P(c - 0.2 * w, 200 + f * end)); b.Insert(0, G.P(c + 0.22 * w, 200 + f * end));
                }
                a.AddRange(b); dc.DrawGeometry(G.B("#D8B8281C"), null, G.Poly(a, true));
            }
        }
        public override void Hub(DrawingContext dc) { G.Disc(dc, G.B("#181512"), null, 3.2); }
    }

    // ───────────── Лондон, 1888: латунь и живые шестерни
    class Steampunk : Theme
    {
        class Gear { public double X, Y, R; public int T; public Geometry S; public Brush F; public ImageSource Img; public int From; public double Dir; }
        readonly List<Gear> gears = new List<Gear>();
        static readonly Brush brass = G.Lg(-70, -80, 70, 80, "#FFE9A6", 0, "#B98A36", 0.35, "#6B4715", 0.6, "#E3B75C", 0.85, "#80571C", 1);
        public Steampunk()
        {
            Era = "1888"; Name = "Лондон"; En = "London"; Animated = true; Font = new FontFamily("Bodoni MT, Georgia"); Weight = FontWeights.Bold;
            FOut = 11.5; FIn = 9; Ink = G.B("#1A120A"); LensR = 9;
            HourFill = G.Lg(-3, 0, 3, 0, "#6FA0E8", 0, "#1C3F8C", 0.5, "#0C1E4E", 1); HourPen = G.Pn("#081230", 0.4);
            MinFill = HourFill; MinPen = HourPen; SecFill = G.B("#D8402A"); ShadowOpacity = 0.45;
            Add(-20, 18, 26, -1, 0); Add(0, 0, 20, 0, -30); Add(0, 0, 30, 1, -80); Add(0, 0, 22, 0, 200); Add(0, 0, 24, 0, 80); Add(0, 0, 18, 1, 40); Add(0, 0, 18, 5, 75); Add(0, 0, 24, 3, -70);
        }
        void Add(double x, double y, int t, int from, double dir)
        {
            double r = t; // модуль 2: радиус = числу зубьев
            if (from >= 0) { var g = gears[from]; x = g.X + (g.R + r) * Math.Cos(dir * Math.PI / 180); y = g.Y + (g.R + r) * Math.Sin(dir * Math.PI / 180); }
            string[] a = { "#C99A45", "#A9B0B8", "#B06A3C", "#D8B060" }, b = { "#6E4A18", "#4E555E", "#5E3014", "#7A5620" }; int k = gears.Count % 4;
            gears.Add(new Gear { X = x, Y = y, R = r, T = t, From = from, Dir = dir, S = Shape(r, t), F = G.Rg(-r * .3, -r * .3, r * 1.5, a[k], 0, b[k], 1) });
        }
        static Geometry Shape(double r, int t)
        {
            var g = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (var c = g.Open())
            {
                var pts = new List<Point>(); double q = 2 * Math.PI / t;
                for (int i = 0; i < t; i++) foreach (var d in new[] { new[] { -.27, -1.7 }, new[] { -.13, 1.5 }, new[] { .13, 1.5 }, new[] { .27, -1.7 } })
                        pts.Add(new Point((r + d[1]) * Math.Cos((i + d[0]) * q), (r + d[1]) * Math.Sin((i + d[0]) * q)));
                c.BeginFigure(pts[0], true, true); c.PolyLineTo(pts, true, true);
                for (int s = 0; s < 5; s++)
                {   // окна между спицами
                    var w = new List<Point>(); double a0 = s * 72 + 9, a1 = (s + 1) * 72 - 9;
                    for (int i = 0; i <= 10; i++) w.Add(G.P(r * 0.76, a0 + (a1 - a0) * i / 10)); for (int i = 10; i >= 0; i--) w.Add(G.P(r * 0.34, a0 + 7 + (a1 - a0 - 14) * i / 10));
                    c.BeginFigure(w[0], true, true); c.PolyLineTo(w, true, true);
                }
            }
            g.Freeze(); return g;
        }
        // шестерня рисуется один раз, дальше только поворачивается картинка
        static ImageSource Bake(Gear g)
        {
            double r = g.R + 3, k = 6; var v = new DrawingVisual();
            using (var c = v.RenderOpen()) { c.PushTransform(new MatrixTransform(k, 0, 0, k, r * k, r * k)); c.DrawGeometry(g.F, G.Pn("#C0140C05", 0.5), g.S); c.Pop(); }
            var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(2 * r * k), (int)(2 * r * k), 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
        public override void Face(DrawingContext dc)
        {
            foreach (var g in gears) if (g.Img == null) g.Img = Bake(g);
            Shadow(dc, 110); Dial(dc);
        }
        static readonly Geometry rim = G.Ring(92.5, 110);
        void Dial(DrawingContext dc)
        {
            G.Disc(dc, G.Rg(0, 0, 93, "#3A2A1A", 0, "#1C130B", 0.8, "#0C0805", 1), null, 93); Rim(dc);
        }
        void Rim(DrawingContext dc)
        {
            dc.PushClip(rim);
            G.Disc(dc, brass, G.Pn("#3A240A", 0.6), 110); G.Disc(dc, null, G.Pn("#70FFF3C8", 0.8), 108.4);
            G.Disc(dc, null, G.Pn("#603A240A", 0.9), 100.5);
            for (int i = 0; i < 12; i++)
            {   // винты
                var p = G.P(104.6, i * 30 + 15); G.Dot(dc, G.Rg(p.X - .8, p.Y - .8, 4, "#FFF0C0", 0, "#6E4A18", 1), G.Pn("#3A240A", 0.35), p, 2.4);
                double a = i * 47; Vector v = G.P(1.8, a) - new Point(0, 0); dc.DrawLine(G.Pn("#3A240A", 0.55), p - v, p + v);
            }
            G.Disc(dc, G.B("#F2E6C8"), G.Pn("#3A240A", 0.6), 99); Ticks(dc, 98.4, 94.6, 93.5, G.Pn("#3A240A", 0.45), G.Pn("#3A240A", 1.2));
            dc.Pop(); G.Disc(dc, null, G.Pn("#3A240A", 0.9), 92.5);
        }
        public override void Live(DrawingContext dc, DateTime t, double sec)
        {
            var ang = new double[gears.Count];
            for (int i = 0; i < gears.Count; i++)
            {
                var g = gears[i];
                if (g.From < 0) ang[i] = (t.TimeOfDay.TotalSeconds % 60) * 0.10471975512;
                else
                {   // зацепление: зуб входит точно во впадину соседа
                    var o = gears[g.From]; double th = g.Dir * Math.PI / 180, ph = (th - ang[g.From]) * o.T / (2 * Math.PI);
                    ang[i] = th + Math.PI - (0.5 - ph) * 2 * Math.PI / g.T;
                }
                dc.PushTransform(new TranslateTransform(g.X, g.Y)); dc.PushTransform(new RotateTransform(ang[i] * 180 / Math.PI));
                dc.DrawImage(g.Img, new Rect(-g.R - 3, -g.R - 3, 2 * g.R + 6, 2 * g.R + 6)); dc.Pop();
                G.Disc(dc, G.B("#C0140C05"), null, 2.6); G.Disc(dc, G.B("#D83A4A"), null, 1.5); dc.Pop();
            }
            G.Disc(dc, G.B("#50100804"), null, 92);
            double h = t.TimeOfDay.TotalHours;
            dc.DrawGeometry(null, G.Pn("#5A3A12", 2.4), G.Spiral(0, 24, 0)); dc.DrawGeometry(null, G.Pn("#C99A45", 1.4), G.Spiral(0, 24, 0));
            dc.DrawGeometry(null, G.Pn("#FFE05A2A", 1.7), G.Spiral(0, h, 0)); // нагретая трубка — прожитая часть дня
        }
        public override void UnderDigits(DrawingContext dc)
        {
            Rim(dc); // ободок закрывает выступающие шестерни
            for (int h = 0; h <= 24; h++)
            {   // эмалевые медальоны
                var p = G.Spot(h); double r = 8.2 - h * 0.045;
                G.Dot(dc, G.B("#70000000"), null, new Point(p.X + .6, p.Y + 1), r + 0.3); G.Dot(dc, brass, G.Pn("#3A240A", 0.35), p, r);
                G.Dot(dc, G.Rg(p.X - 2, p.Y - 3, r * 1.5, "#FFFDF4", 0, "#EFE2C2", 1), G.Pn("#5A3A12", 0.25), p, r - 0.9);
            }
        }
        public override Geometry Hour(double l)
        {   // стрелка Бреге
            return G.Union(G.Poly(true, -1.7, 12, -1.2, -l, 1.2, -l, 1.7, 12), G.Circle(0, 12, 3), G.Poly(true, 0, -l, 2.8, -l + 6, 0, -l + 10, -2.8, -l + 6));
        }
        public override Geometry Minute() { return G.Union(G.Poly(true, -1.1, 14, -0.6, -93, 0.6, -93, 1.1, 14), G.Circle(0, 14, 2.6)); }
        public override void Lens(DrawingContext dc, double deg)
        {   // лупа часовщика
            G.Disc(dc, G.Lg(-7, -8, 5, 8, "#60FFFFFF", 0, "#00FFFFFF", 0.45, "#208FC8FF", 1), null, LensR);
            G.Disc(dc, null, G.Pn("#3A240A", 2.7), LensR); G.Disc(dc, null, G.Pn("#FFD676", 1.7), LensR); G.Disc(dc, null, G.Pn("#90FFFFFF", 0.4), LensR + 0.3);
        }
        public override void Hub(DrawingContext dc) { G.Disc(dc, brass, G.Pn("#3A240A", 0.5), 5); G.Disc(dc, G.B("#1C3F8C"), G.Pn("#081230", 0.4), 2); }
    }

    // ───────────── Дессау, 1926: круг, квадрат, треугольник
    class Bauhaus : Theme
    {
        public Bauhaus()
        {
            Era = "1926"; Name = "Баухаус"; En = "Bauhaus"; Font = new FontFamily("Century Gothic, Bahnschrift"); Weight = FontWeights.Bold;
            FOut = 13; FIn = 9; Ink = G.B("#161616"); Halo = null; LensR = 9; LensFill = G.B("#D92B1E"); LensInk = G.B("#FFF8E8");
            HourFill = G.B("#161616"); MinFill = G.B("#1F4E9E"); SecFill = G.B("#D92B1E"); ShadowOpacity = 0;
        }
        public override void Face(DrawingContext dc)
        {
            Shadow(dc, 107); G.Disc(dc, G.B("#161616"), null, 107); G.Disc(dc, G.B("#F3E9D2"), null, 103.5);
            dc.DrawGeometry(G.B("#E6D9BC"), null, G.Band(12, 24));
            dc.DrawGeometry(null, G.Pn("#161616", 0.7), G.Spiral(0, 24, -12)); dc.DrawGeometry(null, G.Pn("#161616", 0.7), G.Spiral(0, 12, 12));
            for (int i = 0; i < 60; i++)
                if (i % 5 != 0) dc.DrawLine(new Pen(G.B("#161616"), 0.7), G.P(97, i * 6), G.P(101, i * 6));
                else if (i % 15 != 0) dc.DrawGeometry(G.B("#161616"), null, G.Move(G.Poly(true, -1.3, -101.5, 1.3, -101.5, 1.3, -95, -1.3, -95), 0, 0, i * 6, 1));
            dc.DrawGeometry(G.B("#D92B1E"), null, G.Poly(true, -4, -102, 4, -102, 0, -94));
            dc.DrawRectangle(G.B("#1F4E9E"), null, new Rect(94.6, -3.4, 6.8, 6.8)); G.Dot(dc, G.B("#F0B41C"), null, new Point(0, 98), 3.7); G.Dot(dc, G.B("#161616"), null, new Point(-98, 0), 3.7);
        }
        public override void Trail(DrawingContext dc, double h) { dc.DrawGeometry(G.B("#F0B41C"), null, G.Band(0, h)); dc.DrawGeometry(null, G.Pn("#161616", 0.7), G.Spiral(0, 24, -12)); }
        public override Geometry Hour(double l) { return G.Poly(true, -2.1, 10, -2.1, -l - 1, 2.1, -l - 1, 2.1, 10); }
        public override Geometry Minute() { return G.Poly(true, -1.1, 16, -1.1, -92, 1.1, -92, 1.1, 16); }
        public override Geometry Second() { return G.Union(G.Poly(true, -0.35, 14, -0.35, -90, 0.35, -90, 0.35, 14), G.Circle(0, 16, 3)); }
        public override void Lens(DrawingContext dc, double deg) { }
        public override void Hub(DrawingContext dc) { G.Disc(dc, G.B("#161616"), null, 5); G.Disc(dc, G.B("#F0B41C"), null, 2); }
    }

    // ───────────── Нью-Йорк, 1929: чёрный лак и золотые лучи
    class Deco : Theme
    {
        static readonly Brush gold = G.Lg(-80, -100, 80, 100, "#FFF2C4", 0, "#D4AC55", 0.3, "#8F6A26", 0.55, "#F0D28A", 0.8, "#A67C32", 1);
        public Deco()
        {
            Era = "1929"; Name = "Нью-Йорк, ар-деко"; En = "New York, Art Deco"; Font = new FontFamily("Broadway, Century Gothic"); FOut = 11.5; FIn = 8.6;
            Ink = G.B("#F6DFA0"); Halo = G.Pn("#E00C0C10", 1.8); HourFill = gold; HourPen = G.Pn("#2A1E08", 0.35); MinFill = gold; MinPen = HourPen;
            SecFill = G.B("#2FA58C"); LensR = 9.2; ShadowOpacity = 0.6;
        }
        public override void Face(DrawingContext dc)
        {
            Shadow(dc, 110); double[] r = { 110, 107.6, 106.6, 104.2, 103.2, 100.8 };
            for (int i = 0; i < r.Length; i++) G.Disc(dc, i % 2 == 0 ? gold : G.B("#0C0C10"), null, r[i]);
            G.Disc(dc, G.B("#0F1014"), null, 99.8);
            for (int i = 0; i < 48; i++)
            {
                double a = i * 7.5; var w = new List<Point> { G.P(18, a - 0.5), G.P(96, a - 1.8), G.P(96, a + 1.8), G.P(18, a + 0.5) };
                dc.DrawGeometry(G.Rg(0, 0, 97, "#00D4AC55", 0, "#10D4AC55", 0.3, i % 2 == 0 ? "#50D4AC55" : "#282FA58C", 1), null, G.Poly(w, true));
            }
            // веер-чешуя вдоль спирального борта
            for (double h = 0; h < 24; h += 0.5) for (int k = 1; k <= 2; k++) { var p = G.P(G.Rad(h) - 12, h * 30); G.Dot(dc, null, G.Pn("#50D4AC55", 0.25), p, k * 0.9); }
            dc.DrawGeometry(null, G.Pn(gold, 1.1), G.Spiral(0, 24, -12)); dc.DrawGeometry(null, G.Pn("#90D4AC55", 0.35), G.Spiral(0, 24, -10)); dc.DrawGeometry(null, G.Pn(gold, 0.8), G.Spiral(0, 12, 12));
            for (int i = 0; i < 60; i++) if (i % 5 == 0) dc.DrawGeometry(gold, null, G.Move(G.Poly(true, 0, -99.4, 1.6, -96, 0, -91.6, -1.6, -96), 0, 0, i * 6, 1)); else dc.DrawLine(G.Pn("#C0D4AC55", 0.45), G.P(98.5, i * 6), G.P(95.5, i * 6));
            G.Disc(dc, G.B("#0C0C10"), G.Pn(gold, 0.8), 17.5);
            for (int i = 0; i < 24; i++) dc.DrawLine(G.Pn(gold, 0.45), G.P(6, i * 15), G.P(i % 2 == 0 ? 16.5 : 12.5, i * 15));
        }
        public override void Trail(DrawingContext dc, double h) { dc.DrawGeometry(G.B("#5C1E7A68"), null, G.Band(0, h)); }
        public override Geometry Hour(double l)
        {   // силуэт небоскрёба: ярусы сжимаются вместе со стрелкой
            return G.Poly(true, -3.2, 9, -3.2, -l * .45, -2.2, -l * .45, -2.2, -l * .72, -1.3, -l * .72, -1.3, -l * .9, 0, -l, 1.3, -l * .9, 1.3, -l * .72, 2.2, -l * .72, 2.2, -l * .45, 3.2, -l * .45, 3.2, 9);
        }
        public override Geometry Minute() { return G.Poly(true, -1.7, 12, -1.7, -40, -1, -40, -1, -72, -0.5, -72, 0, -94, 0.5, -72, 1, -72, 1, -40, 1.7, -40, 1.7, 12); }
        public override void Lens(DrawingContext dc, double deg)
        {
            var o = new List<Point>(); var q = new List<Point>(); for (int i = 0; i < 8; i++) { o.Add(G.P(LensR * 1.09, i * 45 + 22.5)); q.Add(G.P(LensR * 1.25, i * 45 + 22.5)); }
            dc.DrawGeometry(null, G.Pn("#0C0C10", 2.6), G.Poly(o, true)); dc.DrawGeometry(null, G.Pn(gold, 0.5), G.Poly(q, true)); dc.DrawGeometry(null, G.Pn("#FFE9A8", 1.2), G.Poly(o, true));
        }
        public override void Hub(DrawingContext dc) { G.Disc(dc, gold, G.Pn("#2A1E08", 0.4), 4.6); G.Disc(dc, G.B("#1E7A68"), null, 2.2); }
    }

    // ───────────── Майами, 1984: неон
    class Synthwave : Theme
    {
        public Synthwave()
        {
            Era = "1984"; Name = "Майами, синтвейв"; En = "Miami, Synthwave"; Font = new FontFamily("Bahnschrift, Segoe UI"); Weight = FontWeights.SemiBold; FOut = 13; FIn = 9.5;
            Ink = G.Lg(0, -90, 0, 90, "#9FF6FF", 0, "#FFFFFF", 0.5, "#FFB0EC", 1); Halo = G.Pn("#C0140428", 2.2);
            HourFill = G.B("#FFF0FA"); HourPen = G.Pn("#FF2FA8", 1.1); MinFill = G.B("#E8FEFF"); MinPen = G.Pn("#18D8F0", 0.9); SecFill = G.B("#FFE14A"); ShadowOpacity = 0;
        }
        public static void Neon(DrawingContext dc, Geometry g, string rgb, double w)
        {
            foreach (var k in new[] { new[] { 7.0, 0x18 }, new[] { 4.2, 0x30 }, new[] { 2.3, 0x60 } }) dc.DrawGeometry(null, G.Pn("#" + ((int)k[1]).ToString("X2") + rgb, w * k[0]), g);
            dc.DrawGeometry(null, G.Pn("#" + rgb, w), g); dc.DrawGeometry(null, G.Pn("#C0FFFFFF", w * 0.4), g);
        }
        public override void Face(DrawingContext dc)
        {
            Shadow(dc, 107); G.Disc(dc, G.B("#0B0218"), null, 107);
            dc.PushClip(G.Circle(0, 0, 104)); dc.DrawRectangle(G.Lg(0, -104, 0, 30, "#0D0428", 0, "#3A0B5C", 0.6, "#A81E78", 1), null, new Rect(-104, -104, 208, 134));
            var r = new Random(5); for (int i = 0; i < 120; i++) G.Dot(dc, G.B("#A0FFFFFF"), null, new Point(r.Next(-104, 104), -104 + r.NextDouble() * r.NextDouble() * 130), 0.15 + r.NextDouble() * 0.4);
            dc.PushClip(G.Circle(0, 0, 58)); var sun = G.Lg(0, -58, 0, 30, "#FFE45C", 0, "#FF7A4A", 0.5, "#FF2A8C", 1);
            double y = -58; double[] cut = { 34, 1.2, 9, 2, 8, 3, 7, 4, 6, 5, 4, 6 }; for (int i = 0; i < cut.Length; i += 2) { dc.DrawRectangle(sun, null, new Rect(-58, y, 116, cut[i])); y += cut[i] + cut[i + 1]; } dc.Pop();
            dc.DrawRectangle(G.Lg(0, 30, 0, 104, "#2A0648", 0, "#0B0218", 1), null, new Rect(-104, 30, 208, 80)); var gp = G.Pn("#B0E02CC8", 0.5);
            for (int i = -14; i <= 14; i++) dc.DrawLine(gp, new Point(i * 9, 30), new Point(i * 38, 104)); for (int i = 0; i < 9; i++) { double yy = 30 + 74 * Math.Pow(i / 9.0, 1.8); dc.DrawLine(gp, new Point(-104, yy), new Point(104, yy)); }
            dc.Pop(); G.Disc(dc, G.B("#98100322"), null, 104);
            Neon(dc, G.Circle(0, 0, 104.5), "18D8F0", 1);
            dc.DrawGeometry(null, G.Pn("#707A3CFF", 0.9), G.Spiral(0, 24, -12)); Ticks(dc, 101, 98.5, 95, G.Pn("#C018D8F0", 0.5), G.Pn("#FF5AC0", 1.3));
        }
        public override void Trail(DrawingContext dc, double h) { Neon(dc, G.Spiral(0, h, -12), "FF2FA8", 1); }
        public override Geometry Hour(double l) { return G.Poly(true, -1, 9, -1, -l, 1, -l, 1, 9); }
        public override Geometry Minute() { return G.Poly(true, -0.5, 12, -0.5, -93, 0.5, -93, 0.5, 12); }
        public override void Lens(DrawingContext dc, double deg) { Neon(dc, G.Circle(0, 0, LensR), "FF2FA8", 1.1); }
        public override void Hub(DrawingContext dc) { Neon(dc, G.Circle(0, 0, 4), "18D8F0", 1); G.Disc(dc, G.B("#0B0218"), null, 3); }
    }

    // ───────────── Копенгаген, наши дни: только главное
    class Minimal : Theme
    {
        public Minimal()
        {
            Era = "2026"; Name = "Копенгаген"; En = "Copenhagen"; Font = new FontFamily("Segoe UI Variable Display, Segoe UI"); Weight = FontWeights.Normal; FOut = 12.5; FIn = 8.6;
            Ink = G.B("#6A6E74"); Halo = G.Pn("#FAFAF8", 1.6); LensR = 9; LensFill = G.B("#FF5A1F"); HourFill = G.B("#22262B"); MinFill = G.B("#22262B"); SecFill = G.B("#FF5A1F"); ShadowOpacity = 0.12;
        }
        public override void Face(DrawingContext dc)
        {
            Shadow(dc, 106); G.Disc(dc, G.Lg(0, -106, 0, 106, "#FFFFFF", 0, "#D8D9DA", 1), null, 106); G.Disc(dc, G.Rg(0, -20, 130, "#FFFFFF", 0, "#F4F4F1", 1), null, 104);
            dc.DrawGeometry(null, G.Pn("#E2E2DE", 0.6), G.Spiral(0, 24, -12)); Ticks(dc, 99, 97.5, 95.5, G.Pn("#C4C6C8", 0.45), G.Pn("#22262B", 0.8));
        }
        public override void Trail(DrawingContext dc, double h) { dc.DrawGeometry(null, G.Pn("#FF5A1F", 0.9), G.Spiral(0, h, -12)); }
        public override Geometry Hour(double l) { return G.Poly(true, -1.3, 0, -1.3, -l - 1, 1.3, -l - 1, 1.3, 0); }
        public override Geometry Minute() { return G.Poly(true, -0.65, 0, -0.65, -92, 0.65, -92, 0.65, 0); }
        public override Geometry Second() { return G.Poly(true, -0.25, 14, -0.25, -96, 0.25, -96, 0.25, 14); }
        public override void Lens(DrawingContext dc, double deg) { }
        public override void Hub(DrawingContext dc) { G.Disc(dc, G.B("#22262B"), null, 3.4); G.Disc(dc, G.B("#FF5A1F"), null, 1.4); }
    }

    // ───────────── Орбита, 2199: голограмма
    class Hologram : Theme
    {
        public Hologram()
        {
            Era = "2199"; Name = "Орбита, голограмма"; En = "Orbit, Hologram"; Animated = true; Font = new FontFamily("Cascadia Mono, Consolas"); Weight = FontWeights.SemiBold; FOut = 11.5; FIn = 8.6;
            Ink = G.B("#C8FBFF"); Halo = G.Pn("#A0021420", 2); HourFill = G.B("#90A8F8FF"); HourPen = G.Pn("#E8FFFF", 0.5); MinFill = G.B("#7048D8FF"); MinPen = G.Pn("#80F0FF", 0.45); SecFill = G.B("#FFB03A"); ShadowOpacity = 0;
        }
        public override void Face(DrawingContext dc)
        {
            G.Disc(dc, G.Rg(0, 0, 113, "#C8062436", 0, "#C0041A2A", 0.82, "#B0083A50", 0.93, "#00083A50", 1), null, 113);
            var hex = G.Pn("#1C5AE0FF", 0.3); dc.PushClip(G.Circle(0, 0, 92));
            for (int q = -12; q <= 12; q++) for (int s = -14; s <= 14; s++)
                { double x = q * 10.4, y = s * 12 + (q % 2 != 0 ? 6 : 0); if (x * x + y * y > 10000) continue; var p = new List<Point>(); for (int i = 0; i < 6; i++) p.Add(new Point(x + 6.6 * Math.Cos(i * Math.PI / 3), y + 6.6 * Math.Sin(i * Math.PI / 3))); dc.DrawGeometry(null, hex, G.Poly(p, true)); }
            dc.Pop(); for (int y = -100; y < 100; y += 2) { double w = Math.Sqrt(10000 - y * y); dc.DrawLine(G.Pn("#0CA8F8FF", 0.6), new Point(-w, y), new Point(w, y)); }
            dc.DrawGeometry(null, G.Pn("#285AE0FF", 14), G.Spiral(0, 24, 0)); dc.DrawGeometry(null, G.Pn("#805AE0FF", 0.45), G.Spiral(0, 24, -12)); dc.DrawGeometry(null, G.Pn("#805AE0FF", 0.45), G.Spiral(0, 12, 12));
            for (int h = 0; h <= 24; h++) dc.DrawLine(G.Pn("#C05AE0FF", 0.6), G.P(G.Rad(h) - 13.2, h * 30), G.P(G.Rad(h) - 10.8, h * 30));
            Ticks(dc, 97, 95, 93, G.Pn("#905AE0FF", 0.4), G.Pn("#C8FBFF", 1)); G.Disc(dc, null, G.Pn("#5AE0FF", 0.5), 98.5);
        }
        public override void Trail(DrawingContext dc, double h) { dc.DrawGeometry(G.B("#3848D8FF"), null, G.Ribbon(0, h, delegate { return -7; }, delegate { return 7; })); }
        public override void Live(DrawingContext dc, DateTime t, double s)
        {
            double[][] a = { new[] { 102, 9, 70, 2.2 }, new[] { 102, 9, 24, 2.2 }, new[] { 106, -6, 110, 0.7 }, new[] { 106, -6, 40, 0.7 }, new[] { 16, -20, 80, 0.9 }, new[] { 16, -20, 60, 0.9 }, new[] { 12.5, 30, 130, 0.5 } };
            for (int i = 0; i < a.Length; i++) { double b = s * a[i][1] + i * 180; var g = G.Arc(a[i][0], b, b + a[i][2]); dc.DrawGeometry(null, G.Pn("#305AE0FF", a[i][3] * 2.6), g); dc.DrawGeometry(null, G.Pn("#C05AE0FF", a[i][3]), g); }
            var sweep = new List<Point> { new Point(0, 0) }; double w = s * 40; for (int i = 0; i <= 10; i++) sweep.Add(G.P(92, w + i * 2.5)); dc.DrawGeometry(G.B("#105AE0FF"), null, G.Poly(sweep, true));
        }
        public override Geometry Hour(double l) { return G.Poly(true, 0, -18, 2.4, -22, 1, -l + 1, 0, -l, -1, -l + 1, -2.4, -22); }
        public override Geometry Minute() { return G.Poly(true, 0, -18, 1.2, -24, 0.7, -90, 0, -93, -0.7, -90, -1.2, -24); }
        public override Geometry Second() { return G.Poly(true, 0, -92, 1.8, -97, -1.8, -97); }
        public override void Lens(DrawingContext dc, double deg)
        {
            for (int i = 0; i < 4; i++) { var g = G.Arc(LensR, i * 90 + 18, i * 90 + 72); dc.DrawGeometry(null, G.Pn("#40FFB03A", 3.4), g); dc.DrawGeometry(null, G.Pn("#FFC25A", 1.2), g); dc.DrawLine(G.Pn("#FFC25A", 0.6), G.P(LensR + .5, i * 90), G.P(LensR + 2.8, i * 90)); }
        }
        public override void Hub(DrawingContext dc) { G.Disc(dc, G.Rg(0, 0, 8, "#FFFFFFFF", 0, "#9048D8FF", 0.35, "#0048D8FF", 1), null, 8); }
    }

    // ───────────── Вселенная: галактика, рукав которой и есть циферблат
    class Galaxy : Theme
    {
        public Galaxy()
        {
            Era = "∞"; Name = "Галактика"; En = "Galaxy"; Font = new FontFamily("Century Gothic, Segoe UI"); Weight = FontWeights.Bold; FOut = 11; FIn = 8.4; Ink = G.B("#FFFFFF"); Halo = G.Pn("#B0060412", 2);
            HourFill = G.Lg(0, 8, 0, -70, "#FFF4D8", 0, "#90FFD8A0", 1); MinFill = G.Lg(0, 8, 0, -92, "#FFFFFF", 0, "#6090C0FF", 1); SecFill = G.B("#8FE8FF"); ShadowOpacity = 0;
        }
        public override void Face(DrawingContext dc)
        {
            G.Disc(dc, G.Rg(0, 0, 112, "#FF150A2C", 0, "#F80A0620", 0.6, "#F0050414", 0.88, "#00050414", 1), null, 112); var r = new Random(42);
            for (int i = 0; i < 380; i++)
            {   // туманности рукава
                double h = r.NextDouble() * 25 - 0.5, f = h / 24; var p = G.P(G.Rad(h) + Themes.Gauss(r) * 3, h * 30); double s = 5 + r.NextDouble() * 7;
                string c = f > 0.75 ? "FFC890" : r.Next(4) == 0 ? "FF5AA8" : f > 0.4 ? "A878FF" : "4A88FF"; dc.DrawEllipse(G.Rg(p.X, p.Y, s, "#22" + c, 0, "#00" + c, 1), null, p, s, s);
            }
            for (int i = 0; i < 3800; i++)
            {
                double h = r.NextDouble() * 25.5 - 0.7; bool field = i % 7 == 0; var p = field ? G.P(104 * Math.Sqrt(r.NextDouble()), r.NextDouble() * 360) : G.P(G.Rad(h) + Themes.Gauss(r) * 3.9, h * 30);
                double s = 0.12 + Math.Pow(r.NextDouble(), 7) * 0.95; string[] c = { "#FFFFFF", "#BFD8FF", "#FFE2B8", "#FFC0DC" }; G.Dot(dc, G.B(c[r.Next(4)]), null, p, s);
                if (s > 0.7) dc.DrawEllipse(G.Rg(p.X, p.Y, s * 4, "#70BFD8FF", 0, "#00BFD8FF", 1), null, p, s * 4, s * 4);
            }
            G.Disc(dc, G.Rg(0, 0, 30, "#FFFFF6E0", 0, "#D0FFDCA0", 0.2, "#50FF9A60", 0.5, "#00FF7A60", 1), null, 30);
            for (int i = 0; i < 60; i++) G.Dot(dc, G.B(i % 5 == 0 ? "#FFFFFF" : "#90BFD8FF"), null, G.P(97, i * 6), i % 5 == 0 ? 1.1 : 0.4);
        }
        public override void Trail(DrawingContext dc, double h) { dc.DrawGeometry(null, G.Pn("#1870B0FF", 15), G.Spiral(0, h, 0)); dc.DrawGeometry(null, G.Pn("#90BFE4FF", 0.7), G.Spiral(0, h, -12)); }
        public override Geometry Hour(double l) { return G.Poly(true, -1.9, 0, 0, 7, 1.9, 0, 0.7, -l, -0.7, -l); }
        public override Geometry Minute() { return G.Poly(true, -1.1, 0, 0, 9, 1.1, 0, 0.25, -94, -0.25, -94); }
        public override Geometry Second() { return G.Circle(0, -97, 1.7); }
        public override void Lens(DrawingContext dc, double deg)
        {   // планетарное кольцо со спутником
            G.Disc(dc, null, G.Pn("#30FFD8A0", 4), LensR); G.Disc(dc, null, G.Pn("#FFE2B0", 1), LensR);
            dc.PushTransform(new RotateTransform(-24)); dc.DrawEllipse(null, G.Pn("#A0BFE4FF", 0.5), new Point(0, 0), LensR * 1.42, LensR * 0.98); dc.Pop();
            G.Dot(dc, G.B("#FFFFFF"), G.Pn("#50BFE4FF", 1.6), G.P(LensR, 48), 1.2);
        }
        public override void Hub(DrawingContext dc) { G.Disc(dc, G.Rg(0, 0, 7, "#FFFFFFFF", 0, "#C0FFF0D0", 0.4, "#00FFD8A0", 1), null, 7); }
    }
}
