// Спиральные часы — геометрия, базовый стиль, циферблат.
// Все размеры в условных единицах: радиус циферблата = 100, центр = (0,0), 0° вверху, по часовой.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SpiralClock
{
    public static class G
    {
        // ГЛАВНЫЙ ПРИНЦИП: кончик часовой стрелки лежит на спирали.
        // 0 часов — внешний край (79), 24 часа — у центра (31). Два витка по 12 часов.
        public const double R0 = 79, Step = 2.0, Half = 6 * Step; // Half — полширины витка
        public const double Half12 = 12.0;

        public static double Rad(double h) { return R0 - Step * h; }

        public static Point P(double r, double deg)
        {
            double a = deg * Math.PI / 180;
            return new Point(r * Math.Sin(a), -r * Math.Cos(a));
        }
        public static Point Spot(double h) { return P(Rad(h), h * 30); }

        public static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        public static SolidColorBrush B(string s) { var b = new SolidColorBrush(C(s)); b.Freeze(); return b; }
        public static Pen Pn(string s, double w) { return Pn(B(s), w); }
        public static Pen Pn(Brush b, double w)
        {
            var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            p.Freeze(); return p;
        }
        static GradientStopCollection Stops(object[] a)
        {
            var c = new GradientStopCollection();
            for (int i = 0; i < a.Length; i += 2) c.Add(new GradientStop(C((string)a[i]), Convert.ToDouble(a[i + 1], CultureInfo.InvariantCulture)));
            return c;
        }
        // Радиальный градиент в абсолютных единицах
        public static Brush Rg(double cx, double cy, double r, params object[] stops)
        {
            var b = new RadialGradientBrush(Stops(stops)) { MappingMode = BrushMappingMode.Absolute, Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = r, RadiusY = r };
            b.Freeze(); return b;
        }
        public static Brush Lg(double x1, double y1, double x2, double y2, params object[] stops)
        {
            var b = new LinearGradientBrush(Stops(stops)) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(x1, y1), EndPoint = new Point(x2, y2) };
            b.Freeze(); return b;
        }

        public static Geometry Poly(bool closed, params double[] xy)
        {
            var pts = new List<Point>();
            for (int i = 0; i < xy.Length; i += 2) pts.Add(new Point(xy[i], xy[i + 1]));
            return Poly(pts, closed);
        }
        public static Geometry Poly(IList<Point> pts, bool closed)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(pts[0], closed, closed);
                var rest = new List<Point>(pts); rest.RemoveAt(0);
                c.PolyLineTo(rest, true, true);
            }
            g.Freeze(); return g;
        }
        public static Geometry Path(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
        public static Geometry Circle(double x, double y, double r) { var g = new EllipseGeometry(new Point(x, y), r, r); g.Freeze(); return g; }
        public static Geometry Ring(double r1, double r2)
        {
            var g = new CombinedGeometry(GeometryCombineMode.Exclude, Circle(0, 0, r2), Circle(0, 0, r1)); g.Freeze(); return g;
        }
        public static Geometry Union(params Geometry[] a)
        {
            var g = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var x in a) g.Children.Add(x);
            g.Freeze(); return g;
        }
        public static Geometry Move(Geometry g, double x, double y, double deg, double s)
        {
            var c = g.Clone(); var m = Matrix.Identity;
            m.Append(g.Transform.Value); m.Scale(s, s); m.Rotate(deg); m.Translate(x, y);
            c.Transform = new MatrixTransform(m); c.Freeze(); return c;
        }

        // Линия вдоль спирали со сдвигом от её оси
        public static Geometry Spiral(double h0, double h1, double off)
        {
            var pts = new List<Point>();
            int n = Math.Max(2, (int)((h1 - h0) / 0.1));
            for (int i = 0; i <= n; i++) { double h = h0 + (h1 - h0) * i / n; pts.Add(P(Rad(h) + off, h * 30)); }
            return Poly(pts, false);
        }
        // Лента вдоль спирали между двумя сдвигами
        public static Geometry Ribbon(double h0, double h1, Func<double, double> a, Func<double, double> b)
        {
            var pts = new List<Point>();
            int n = Math.Max(2, (int)((h1 - h0) / 0.1));
            for (int i = 0; i <= n; i++) { double h = h0 + (h1 - h0) * i / n; pts.Add(P(Rad(h) + a(h), h * 30)); }
            for (int i = n; i >= 0; i--) { double h = h0 + (h1 - h0) * i / n; pts.Add(P(Rad(h) + b(h), h * 30)); }
            return Poly(pts, true);
        }
        public static Geometry Band(double h0, double h1) { return Ribbon(h0, h1, delegate { return -Half12; }, delegate { return Half12; }); }
        public static Geometry Arc(double r, double d0, double d1)
        {
            var pts = new List<Point>(); int n = Math.Max(2, (int)(Math.Abs(d1 - d0) / 2));
            for (int i = 0; i <= n; i++) pts.Add(P(r, d0 + (d1 - d0) * i / n));
            return Poly(pts, false);
        }
        public static void Disc(DrawingContext dc, Brush f, Pen p, double r) { dc.DrawEllipse(f, p, new Point(0, 0), r, r); }
        public static void Dot(DrawingContext dc, Brush f, Pen p, Point c, double r) { dc.DrawEllipse(f, p, c, r, r); }

        public static Geometry Text(string s, FontFamily f, FontWeight w, double size)
        {
            var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(f, FontStyles.Normal, w, FontStretches.Normal), size * 10, Brushes.Black);
            var g = ft.BuildGeometry(new Point(0, 0)); // крупно, затем уменьшаем: контуры точнее
            var b = g.Bounds;
            if (b.IsEmpty) return g;
            var m = Matrix.Identity; m.Translate(-(b.X + b.Width / 2), -(b.Y + b.Height / 2)); m.Scale(0.1, 0.1);
            var o = g.Clone(); o.Transform = new MatrixTransform(m); o.Freeze(); return o;
        }
    }

    public abstract class Theme
    {
        public string Era = "", Name = "", En = "", EnEra = "";
        public FontFamily Font = new FontFamily("Segoe UI");
        public FontWeight Weight = FontWeights.Normal;
        public double FOut = 13, FIn = 9.5;
        public Brush Ink = Brushes.Black;
        public Pen Halo;                 // обводка фоном, чтобы цифра читалась поверх стрелки
        public double LensR = 8.8;
        public Brush LensFill;           // если задано — цифра внутри линзы перекрашивается
        public Brush LensInk = Brushes.White;
        public Pen LensPen = G.Pn("#000000", 1);
        public Brush HourFill = Brushes.Black, MinFill = Brushes.Black, SecFill = Brushes.Red;
        public Pen HourPen, MinPen;
        public double ShadowOpacity = 0.28;
        public Brush CapFill = G.B("#CC101010"), CapInk = Brushes.White;
        public bool Animated;            // есть своё движение (шестерни и т.п.)

        public virtual string Num(int h) { return h.ToString(); }
        public abstract void Face(DrawingContext dc);
        public virtual void Trail(DrawingContext dc, double h) { }
        public virtual void Live(DrawingContext dc, DateTime t, double sec) { }
        public abstract Geometry Hour(double len);  // len — до края линзы
        public virtual Geometry Minute() { return G.Poly(true, -1.2, 10, -0.8, -91, 0.8, -91, 1.2, 10); }
        public virtual Geometry Second() { return G.Poly(true, -0.4, 16, -0.25, -94, 0.25, -94, 0.4, 16); }
        public virtual void Lens(DrawingContext dc, double deg) { dc.DrawEllipse(null, LensPen, new Point(0, 0), LensR, LensR); }
        public virtual void Hub(DrawingContext dc) { G.Disc(dc, MinFill, null, 3); }
        public virtual void UnderDigits(DrawingContext dc) { }

        Geometry[] cache; bool cacheArabic;
        public Geometry[] Digits(bool arabic)
        {
            if (cache != null && cacheArabic == arabic) return cache;
            var a = new Geometry[25];
            for (int h = 0; h <= 24; h++)
            {
                double size = 1.14 * (FOut + (FIn - FOut) * h / 24.0);
                var g = G.Text(arabic ? h.ToString() : Num(h), Font, Weight, size);
                // цифра не шире доступной дуги: соседи на спирали не соприкасаются
                double maxW = Math.Min(17, 2 * G.Rad(h) * Math.Sin(Math.PI / 12) * 0.86);
                double s = Math.Min(1, maxW / Math.Max(0.1, g.Bounds.Width));
                var p = G.Spot(h);
                a[h] = G.Move(g, p.X, p.Y, 0, s);
            }
            cache = a; cacheArabic = arabic; return a;
        }

        // Наименьший просвет между соседними цифрами (меньше 0 — наложение)
        public double MinGap(bool arabic, out string pair)
        {
            var d = Digits(arabic); double best = 1e9; pair = "";
            for (int i = 0; i < 25; i++) for (int j = i + 1; j < 25; j++)
                {
                    Rect a = d[i].Bounds, b = d[j].Bounds;
                    double dx = Math.Max(a.Left, b.Left) - Math.Min(a.Right, b.Right);
                    double dy = Math.Max(a.Top, b.Top) - Math.Min(a.Bottom, b.Bottom);
                    double gap = (dx > 0 && dy > 0) ? Math.Sqrt(dx * dx + dy * dy) : Math.Max(dx, dy);
                    if (gap < best) { best = gap; pair = i + "/" + j; }
                }
            return best;
        }

        public static void Ticks(DrawingContext dc, double r1, double r2, double r2big, Pen p, Pen big)
        {
            for (int i = 0; i < 60; i++)
                dc.DrawLine(i % 5 == 0 ? big : p, G.P(r1, i * 6), G.P(i % 5 == 0 ? r2big : r2, i * 6));
        }
        public static void Shadow(DrawingContext dc, double r)
        {
            dc.DrawEllipse(G.Rg(0, 2.5, r + 7, "#90000000", 0, "#90000000", (r - 3) / (r + 7), "#00000000", 1), null, new Point(0, 2.5), r + 7, r + 7);
        }
    }

    public class ClockFace : FrameworkElement
    {
        public const double Extent = 116; // половина стороны окна в условных единицах
        Theme theme; bool arabic; ImageSource faceImg, digitImg; double cachedPx;
        public bool ShowSeconds = true;
        public DateTime Now = DateTime.Now;
        public double Clock;                 // секунды работы — для анимаций
        public double Spring = 1;            // 0..1 — «распрямление» стрелки после полуночи
        public string Caption; public double CaptionAlpha;

        public Theme Theme { get { return theme; } set { theme = value; faceImg = null; InvalidateVisual(); } }
        public bool Arabic { get { return arabic; } set { arabic = value; faceImg = null; InvalidateVisual(); } }

        ImageSource Bake(double px, Action<DrawingContext> draw)
        {
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.PushTransform(new MatrixTransform(px / (2 * Extent), 0, 0, px / (2 * Extent), px / 2, px / 2));
                draw(dc); dc.Pop();
            }
            var b = new RenderTargetBitmap((int)px, (int)px, 96, 96, PixelFormats.Pbgra32);
            b.Render(v); b.Freeze(); return b;
        }

        void Prepare(double px)
        {
            if (faceImg != null && Math.Abs(px - cachedPx) < 1) return;
            cachedPx = px;
            faceImg = Bake(px, theme.Face);
            var d = theme.Digits(arabic);
            digitImg = Bake(px, dc =>
            {
                theme.UnderDigits(dc);
                foreach (var g in d) { if (theme.Halo != null) dc.DrawGeometry(null, theme.Halo, g); }
                foreach (var g in d) dc.DrawGeometry(theme.Ink, null, g);
            });
        }

        void Hand(DrawingContext dc, Geometry g, double deg, Brush f, Pen p, double sh)
        {
            if (theme.ShadowOpacity > 0)
            {
                dc.PushOpacity(theme.ShadowOpacity);
                dc.PushTransform(new TranslateTransform(sh * 0.6, sh)); dc.PushTransform(new RotateTransform(deg));
                dc.DrawGeometry(Brushes.Black, G.Pn(Brushes.Black, 0.6), g);
                dc.Pop(); dc.Pop(); dc.Pop();
            }
            dc.PushTransform(new RotateTransform(deg)); dc.DrawGeometry(f, p, g); dc.Pop();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (theme == null || ActualWidth < 10) return;
            var src = PresentationSource.FromVisual(this);
            double dpi = src != null ? src.CompositionTarget.TransformToDevice.M11 : 1;
            Draw(dc, ActualWidth, Math.Round(ActualWidth * dpi));
        }

        public void Draw(DrawingContext dc, double w, double px)
        {
            Prepare(px);
            var full = new Rect(-Extent, -Extent, 2 * Extent, 2 * Extent);
            double k = w / (2 * Extent);
            dc.PushTransform(new MatrixTransform(k, 0, 0, k, w / 2, w / 2));

            double h = Now.TimeOfDay.TotalHours, sec = Now.TimeOfDay.TotalSeconds % 60;
            double r = G.Rad(h);
            if (Spring < 1)
            {   // полночь: стрелка выстреливает от 24 обратно к 0 с пружиной
                double e = 1 - Math.Pow(2, -9 * Spring) * Math.Cos(Spring * 13);
                r = G.Rad(24) + (r - G.Rad(24)) * e;
            }
            double ha = h * 30, ma = (Now.TimeOfDay.TotalMinutes % 60) * 6;

            dc.DrawImage(faceImg, full);
            theme.Trail(dc, h);
            theme.Live(dc, Now, Clock);
            Hand(dc, theme.Minute(), ma, theme.MinFill, theme.MinPen, 1.2);
            Hand(dc, theme.Hour(r - theme.LensR), ha, theme.HourFill, theme.HourPen, 1.8);
            dc.DrawImage(digitImg, full);

            var tip = G.P(r, ha);
            if (theme.LensFill != null)
            {
                dc.DrawEllipse(theme.LensFill, null, tip, theme.LensR, theme.LensR);
                dc.PushClip(new EllipseGeometry(tip, theme.LensR, theme.LensR));
                foreach (var g in theme.Digits(arabic))
                    if (Math.Abs(g.Bounds.X + g.Bounds.Width / 2 - tip.X) < 20 && Math.Abs(g.Bounds.Y + g.Bounds.Height / 2 - tip.Y) < 20)
                        dc.DrawGeometry(theme.LensInk, null, g);
                dc.Pop();
            }
            dc.PushTransform(new TranslateTransform(tip.X, tip.Y)); theme.Lens(dc, ha); dc.Pop();
            if (ShowSeconds) Hand(dc, theme.Second(), sec * 6, theme.SecFill, null, 1.5);
            theme.Hub(dc);

            if (CaptionAlpha > 0 && Caption != null)
            {
                dc.PushOpacity(CaptionAlpha);
                var t = G.Text(Caption, new FontFamily("Segoe UI"), FontWeights.SemiBold, 7.5);
                double bw = Math.Min(200, t.Bounds.Width + 14), s = (bw - 14) / t.Bounds.Width;
                dc.DrawRoundedRectangle(theme.CapFill, null, new Rect(-bw / 2, 42, bw, 15), 7.5, 7.5);
                dc.DrawGeometry(theme.CapInk, null, G.Move(t, 0, 49.5, 0, s));
                dc.Pop();
            }
            dc.Pop();
        }

        public static BitmapSource Shot(Theme t, DateTime now, int px, bool arabic, bool seconds)
        {
            var f = new ClockFace { ShowSeconds = seconds }; f.arabic = arabic; f.theme = t; f.Now = now; f.Clock = 5;
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) f.Draw(dc, px, px);
            var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(v); return b;
        }
    }
}
