using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Lab6
{
    public struct Vec3
    {
        public double X, Y, Z;
        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator *(Vec3 a, double k) { return new Vec3(a.X * k, a.Y * k, a.Z * k); }
        public double Dot(Vec3 b) { return X * b.X + Y * b.Y + Z * b.Z; }
        public Vec3 Cross(Vec3 b) { return new Vec3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
        public double Length() { return Math.Sqrt(Dot(this)); }
        public Vec3 Normalized() { double l = Length(); return l < 1e-12 ? this : new Vec3(X / l, Y / l, Z / l); }
    }

    public struct Vec4
    {
        public double X, Y, Z, W;
        public Vec4(double x, double y, double z, double w) { X = x; Y = y; Z = z; W = w; }
        public static Vec4 Lerp(Vec4 a, Vec4 b, double t)
        {
            return new Vec4(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t);
        }
    }

    public sealed class Mat4
    {
        public readonly double[,] M = new double[4, 4];

        public static Mat4 Identity() { var r = new Mat4(); for (int i = 0; i < 4; i++) r.M[i, i] = 1; return r; }

        public static Mat4 operator *(Mat4 a, Mat4 b)
        {
            var r = new Mat4();
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                {
                    double s = 0;
                    for (int k = 0; k < 4; k++) s += a.M[i, k] * b.M[k, j];
                    r.M[i, j] = s;
                }
            return r;
        }

        public Vec4 Mul(Vec4 v)
        {
            return new Vec4(
                M[0, 0] * v.X + M[0, 1] * v.Y + M[0, 2] * v.Z + M[0, 3] * v.W,
                M[1, 0] * v.X + M[1, 1] * v.Y + M[1, 2] * v.Z + M[1, 3] * v.W,
                M[2, 0] * v.X + M[2, 1] * v.Y + M[2, 2] * v.Z + M[2, 3] * v.W,
                M[3, 0] * v.X + M[3, 1] * v.Y + M[3, 2] * v.Z + M[3, 3] * v.W);
        }

        public Vec3 TransformPoint(Vec3 p)
        {
            Vec4 r = Mul(new Vec4(p.X, p.Y, p.Z, 1));
            return new Vec3(r.X, r.Y, r.Z); 
        }

        public double Det3()
        {
            return M[0, 0] * (M[1, 1] * M[2, 2] - M[1, 2] * M[2, 1])
                 - M[0, 1] * (M[1, 0] * M[2, 2] - M[1, 2] * M[2, 0])
                 + M[0, 2] * (M[1, 0] * M[2, 1] - M[1, 1] * M[2, 0]);
        }

        public static Mat4 Translation(double dx, double dy, double dz)
        {
            var r = Identity(); r.M[0, 3] = dx; r.M[1, 3] = dy; r.M[2, 3] = dz; return r;
        }

        public static Mat4 Scaling(double sx, double sy, double sz)
        {
            var r = Identity(); r.M[0, 0] = sx; r.M[1, 1] = sy; r.M[2, 2] = sz; return r;
        }

        public static Mat4 RotX(double deg)
        {
            double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            var r = Identity(); r.M[1, 1] = c; r.M[1, 2] = -s; r.M[2, 1] = s; r.M[2, 2] = c; return r;
        }

        public static Mat4 RotY(double deg)
        {
            double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            var r = Identity(); r.M[0, 0] = c; r.M[0, 2] = s; r.M[2, 0] = -s; r.M[2, 2] = c; return r;
        }

        public static Mat4 RotZ(double deg)
        {
            double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            var r = Identity(); r.M[0, 0] = c; r.M[0, 1] = -s; r.M[1, 0] = s; r.M[1, 1] = c; return r;
        }

        public static Mat4 Rodrigues(Vec3 u, double deg)
        {
            double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a), t = 1 - c;
            var r = Identity();
            r.M[0, 0] = c + u.X * u.X * t; r.M[0, 1] = u.X * u.Y * t - u.Z * s; r.M[0, 2] = u.X * u.Z * t + u.Y * s;
            r.M[1, 0] = u.Y * u.X * t + u.Z * s; r.M[1, 1] = c + u.Y * u.Y * t; r.M[1, 2] = u.Y * u.Z * t - u.X * s;
            r.M[2, 0] = u.Z * u.X * t - u.Y * s; r.M[2, 1] = u.Z * u.Y * t + u.X * s; r.M[2, 2] = c + u.Z * u.Z * t;
            return r;
        }

        public static Mat4 RotAxis(Vec3 p1, Vec3 p2, double deg)
        {
            Vec3 u = (p2 - p1).Normalized();
            return Translation(p1.X, p1.Y, p1.Z) * Rodrigues(u, deg) * Translation(-p1.X, -p1.Y, -p1.Z);
        }

        public static Mat4 LookAt(Vec3 eye, Vec3 target, Vec3 up)
        {
            Vec3 f = (target - eye).Normalized();     
            Vec3 r = f.Cross(up).Normalized();        
            Vec3 u = r.Cross(f);                      
            var m = Identity();
            m.M[0, 0] = r.X; m.M[0, 1] = r.Y; m.M[0, 2] = r.Z; m.M[0, 3] = -r.Dot(eye);
            m.M[1, 0] = u.X; m.M[1, 1] = u.Y; m.M[1, 2] = u.Z; m.M[1, 3] = -u.Dot(eye);
            m.M[2, 0] = -f.X; m.M[2, 1] = -f.Y; m.M[2, 2] = -f.Z; m.M[2, 3] = f.Dot(eye);
            return m;
        }

        public static Mat4 Perspective(double fovDeg, double aspect, double near, double far)
        {
            double f = 1.0 / Math.Tan(fovDeg * Math.PI / 360.0);
            var r = new Mat4();
            r.M[0, 0] = f / aspect; r.M[1, 1] = f;
            r.M[2, 2] = (far + near) / (near - far);
            r.M[2, 3] = 2 * far * near / (near - far);
            r.M[3, 2] = -1;
            return r;
        }
    }

    public sealed class Part
    {
        public int Seed, N, M, S;
        public double Rout, Rin, Rhole, Dx, Dy, H, TwistDeg, Taper;
        public List<Vec4> Vertices = new List<Vec4>(); 
        public List<int[]> Triangles = new List<int[]>();
        public List<int[]> Edges = new List<int[]>();     
        public List<int[]> Wire = new List<int[]>();     
        public int K { get { return 2 * N + M; } }      

        static double DistOriginSeg(Vec3 a, Vec3 b)
        {
            Vec3 d = b - a;
            double t = -(a.X * d.X + a.Y * d.Y) / (d.X * d.X + d.Y * d.Y);
            t = Math.Max(0, Math.Min(1, t));
            double px = a.X + d.X * t, py = a.Y + d.Y * t;
            return Math.Sqrt(px * px + py * py);
        }

        public static Part Generate(int seed, int slices)
        {
            var p = new Part { Seed = seed, S = Math.Max(1, slices) };
            var rnd = new Random(seed);


            p.N = rnd.Next(5, 9);
            p.M = rnd.Next(3, 7);
            p.Rout = 100;
            p.Rin = rnd.Next(55, 76);
            p.H = rnd.Next(40, 81);
            p.TwistDeg = 15 + rnd.NextDouble() * 30;
            p.Taper = 0.75 + rnd.NextDouble() * 0.20;
            double fracR = rnd.NextDouble(), fracShift = rnd.NextDouble();
            double shiftAng = rnd.NextDouble() * 2 * Math.PI;
            double holePhase = rnd.NextDouble() * 2 * Math.PI / p.M;


            int n2 = 2 * p.N;
            var basePts = new Vec3[n2];
            for (int i = 0; i < n2; i++)
            {
                double ang = 2 * Math.PI * i / n2, r = (i % 2 == 0) ? p.Rout : p.Rin;
                basePts[i] = new Vec3(r * Math.Cos(ang), r * Math.Sin(ang), 0);
            }
            double minD = double.MaxValue;
            for (int i = 0; i < n2; i++) minD = Math.Min(minD, DistOriginSeg(basePts[i], basePts[(i + 1) % n2]));

            p.Rhole = p.Rin * (0.25 + 0.33 * fracR);                
            p.Rhole = Math.Min(p.Rhole, minD - 6);
            double maxShift = Math.Max(0, minD - p.Rhole - 3);     
            double shift = fracShift * maxShift;
            p.Dx = shift * Math.Cos(shiftAng);
            p.Dy = shift * Math.Sin(shiftAng);


            int K = p.K;
            for (int r = 0; r <= p.S; r++)
            {
                double t = (double)r / p.S;
                double sc = 1 + (p.Taper - 1) * t;
                double a = p.TwistDeg * t * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
                double z = p.H * t;
                for (int i = 0; i < n2; i++) p.AddRing(basePts[i].X * sc, basePts[i].Y * sc, ca, sa, z);
                for (int j = 0; j < p.M; j++)
                {
                    double phi = holePhase + 2 * Math.PI * j / p.M;
                    double x = (p.Rhole * Math.Cos(phi) + p.Dx) * sc, y = (p.Rhole * Math.Sin(phi) + p.Dy) * sc;
                    p.AddRing(x, y, ca, sa, z);
                }
            }


            for (int r = 0; r < p.S; r++)
            {
                int a0 = r * K, b0 = (r + 1) * K;
                for (int i = 0; i < n2; i++) 
                {
                    int i2 = (i + 1) % n2;
                    p.Triangles.Add(new[] { a0 + i, a0 + i2, b0 + i2 });
                    p.Triangles.Add(new[] { a0 + i, b0 + i2, b0 + i });
                }
                for (int j = 0; j < p.M; j++) 
                {
                    int f = a0 + n2 + j, f2 = a0 + n2 + (j + 1) % p.M;
                    int b = b0 + n2 + j, b2 = b0 + n2 + (j + 1) % p.M;
                    p.Triangles.Add(new[] { f, b2, f2 });
                    p.Triangles.Add(new[] { f, b, b2 });
                }
            }


            var pts = new Vec3[K];
            for (int i = 0; i < K; i++) pts[i] = new Vec3(p.Vertices[i].X, p.Vertices[i].Y, 0);
            var outer = new List<int>(); var hole = new List<int>();
            for (int i = 0; i < n2; i++) outer.Add(i);
            for (int j = 0; j < p.M; j++) hole.Add(n2 + j);
            List<int[]> capTriangles = Triangulate.WithHole(pts, outer, hole);


            if (capTriangles.Count != K)
                throw new InvalidOperationException("Не удалось корректно триангулировать торцы детали (Seed=" + seed + ").");
            foreach (int[] t in capTriangles)
            {
                p.Triangles.Add(new[] { t[0], t[2], t[1] });                                 
                p.Triangles.Add(new[] { p.S * K + t[0], p.S * K + t[1], p.S * K + t[2] });     
            }


            var seen = new HashSet<long>();
            foreach (int[] t in p.Triangles)
                for (int e = 0; e < 3; e++)
                {
                    int a = t[e], b = t[(e + 1) % 3];
                    int lo = Math.Min(a, b), hi = Math.Max(a, b);
                    if (seen.Add(((long)lo << 32) | (uint)hi)) p.Edges.Add(new[] { lo, hi });
                }

            for (int r = 0; r <= p.S; r++)
            {
                int kind = r == 0 ? 0 : (r == p.S ? 1 : 2);
                for (int i = 0; i < n2; i++) p.Wire.Add(new[] { r * K + i, r * K + (i + 1) % n2, kind });
                for (int j = 0; j < p.M; j++) p.Wire.Add(new[] { r * K + n2 + j, r * K + n2 + (j + 1) % p.M, kind });
                if (r < p.S) for (int i = 0; i < K; i++) p.Wire.Add(new[] { r * K + i, (r + 1) * K + i, 2 });
            }
            return p;
        }

        void AddRing(double x, double y, double ca, double sa, double z)
        {
            Vertices.Add(new Vec4(x * ca - y * sa, x * sa + y * ca, z, 1));
        }
    }


    public static class Triangulate
    {
        static double Cross2(Vec3 a, Vec3 b, Vec3 c) { return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); }

        static bool SegInter(Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4)
        {
            double d1 = Cross2(p3, p4, p1), d2 = Cross2(p3, p4, p2), d3 = Cross2(p1, p2, p3), d4 = Cross2(p1, p2, p4);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        static bool PointInPoly(Vec3 p, List<int> poly, Vec3[] pts)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vec3 a = pts[poly[i]], b = pts[poly[j]];
                if (((a.Y > p.Y) != (b.Y > p.Y)) && (p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)) inside = !inside;
            }
            return inside;
        }

        static bool BridgeOk(Vec3 A, Vec3 B, Vec3[] pts, List<int> outer, List<int> hole)
        {
            for (int i = 0; i < outer.Count; i++)
                if (SegInter(A, B, pts[outer[i]], pts[outer[(i + 1) % outer.Count]])) return false;
            for (int i = 0; i < hole.Count; i++)
                if (SegInter(A, B, pts[hole[i]], pts[hole[(i + 1) % hole.Count]])) return false;
            Vec3 mid = (A + B) * 0.5;
            return PointInPoly(mid, outer, pts) && !PointInPoly(mid, hole, pts);
        }

        public static List<int[]> WithHole(Vec3[] pts, List<int> outer, List<int> hole)
        {
            int bo = -1, bh = -1; double best = double.MaxValue;
            foreach (int o in outer)
                foreach (int h in hole)
                {
                    double d = (pts[o] - pts[h]).Length();
                    if (d >= best || !BridgeOk(pts[o], pts[h], pts, outer, hole)) continue;
                    best = d; bo = o; bh = h;
                }
            if (bo < 0) return new List<int[]>();

            var hc = new List<int>(hole); hc.Reverse();     
            int hs = hc.IndexOf(bh), oi = outer.IndexOf(bo);
            var merged = new List<int>();
            for (int i = 0; i <= oi; i++) merged.Add(outer[i]);
            for (int k = 0; k < hc.Count; k++) merged.Add(hc[(hs + k) % hc.Count]);
            merged.Add(bh); merged.Add(bo);
            for (int i = oi + 1; i < outer.Count; i++) merged.Add(outer[i]);
            return EarClip(merged, pts);
        }

        static bool Same(Vec3 a, Vec3 b) { return Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9; }

        static bool InTri(Vec3 p, Vec3 a, Vec3 b, Vec3 c, bool inclusive)
        {
            double e = inclusive ? -1e-9 : 1e-9;
            double d1 = Cross2(a, b, p), d2 = Cross2(b, c, p), d3 = Cross2(c, a, p);
            return inclusive ? (d1 >= e && d2 >= e && d3 >= e) : (d1 > e && d2 > e && d3 > e);
        }

        static List<int[]> EarClip(List<int> poly, Vec3[] pts)
        {
            var res = new List<int[]>();
            var v = new List<int>(poly);
            while (v.Count > 3)
            {
                bool found = false;
                for (int pass = 0; pass < 2 && !found; pass++)
                    for (int i = 0; i < v.Count; i++)
                    {
                        int ia = v[(i + v.Count - 1) % v.Count], ib = v[i], ic = v[(i + 1) % v.Count];
                        Vec3 A = pts[ia], B = pts[ib], C = pts[ic];
                        if (Cross2(A, B, C) <= 1e-9) continue; 
                        bool ok = true;
                        for (int k = 0; k < v.Count && ok; k++)
                        {
                            int id = v[k];
                            if (id == ia || id == ib || id == ic) continue;
                            Vec3 P = pts[id];
                            if (Same(P, A) || Same(P, B) || Same(P, C)) continue;
                            if (InTri(P, A, B, C, pass == 0)) ok = false;
                        }
                        if (!ok) continue;
                        res.Add(new[] { ia, ib, ic });
                        v.RemoveAt(i);
                        found = true;
                        break;
                    }
                if (!found) break;
            }
            if (v.Count == 3) res.Add(new[] { v[0], v[1], v[2] });
            return res;
        }
    }



    public class Viewport : Control
    {
        public Action<Graphics, Size> DrawFn;
        public Viewport()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (DrawFn != null) DrawFn(e.Graphics, ClientSize);
        }
    }



    public sealed class MainForm : Form
    {
        const double NearW = 5.0;
        static readonly Color Bg = Color.FromArgb(24, 26, 32);
        static readonly Font SmallFont = new Font("Segoe UI", 8f);
        static readonly Font BoldFont = new Font("Segoe UI", 9f, FontStyle.Bold);

        Part part;
        Mat4 model = Mat4.Identity();
        Vec3[] world = new Vec3[0];
        Mat4 opPrev, opLast;


        double yaw = 0.6, pitch = 0.4, dist = 450, fovDeg = 50;
        Vec3 target = new Vec3(0, 0, 30);
        Point lastMouse;

        Viewport vPersp, vFront, vTop, vSide;
        TextBox tbSeed, tbInfo;
        Label lbMatrix;
        NumericUpDown nSlices, nTx, nTy, nTz, nSx, nSy, nSz, nAng;
        NumericUpDown nP1x, nP1y, nP1z, nP2x, nP2y, nP2z, nTheta, nLx, nLy, nLz;
        CheckBox cbAnim, cbAxis;
        ComboBox cbMode;
        System.Windows.Forms.Timer timer;



        int bw, bh; int[] cbuf; float[] zbuf; Bitmap bmp;

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new MainForm());
        }



        static double V(NumericUpDown n) { return (double)n.Value; }

        static NumericUpDown Num(double v, double min, double max, int dec, double inc, int w)
        {
            return new NumericUpDown
            {
                DecimalPlaces = dec,
                Minimum = (decimal)min,
                Maximum = (decimal)max,
                Value = (decimal)v,
                Increment = (decimal)inc,
                Width = w,
                Margin = new Padding(1, 3, 3, 3)
            };
        }
        static Label L(string t) { return new Label { Text = t, AutoSize = true, Margin = new Padding(3, 7, 1, 0) }; }
        static Button Btn(string t, EventHandler h, int w = 0)
        {
            var b = new Button { Text = t, AutoSize = true, Margin = new Padding(3) };
            if (w > 0) { b.AutoSize = false; b.Width = w; b.Height = 26; }
            b.Click += h; return b;
        }
        static FlowLayoutPanel Row(params Control[] c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            f.Controls.AddRange(c); return f;
        }
        static GroupBox Group(string title, params Control[] rows)
        {
            var gb = new GroupBox { Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Width = 320, Margin = new Padding(4) };
            var fp = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Location = new Point(6, 18) };
            fp.Controls.AddRange(rows); gb.Controls.Add(fp); return gb;
        }

        public MainForm()
        {
            Text = "ЛР №6 — Процедурная невыпуклая 3D-деталь (Seed)";
            Width = 1450; Height = 880;


            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = Color.Black };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            for (int i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));
            vPersp = new Viewport { Dock = DockStyle.Fill, Margin = new Padding(1), BackColor = Bg };
            vFront = new Viewport { Dock = DockStyle.Fill, Margin = new Padding(1), BackColor = Bg };
            vTop = new Viewport { Dock = DockStyle.Fill, Margin = new Padding(1), BackColor = Bg };
            vSide = new Viewport { Dock = DockStyle.Fill, Margin = new Padding(1), BackColor = Bg };
            grid.Controls.Add(vPersp, 0, 0); grid.SetRowSpan(vPersp, 3);
            grid.Controls.Add(vFront, 1, 0); grid.Controls.Add(vTop, 1, 1); grid.Controls.Add(vSide, 1, 2);
            vPersp.DrawFn = DrawPersp;
            vFront.DrawFn = (g, s) => DrawOrtho(g, s, 0, 1, "Спереди (Oxy)");
            vTop.DrawFn = (g, s) => DrawOrtho(g, s, 0, 2, "Сверху (Oxz)");
            vSide.DrawFn = (g, s) => DrawOrtho(g, s, 1, 2, "Сбоку (Oyz)");

            vPersp.MouseEnter += (s, e) => vPersp.Focus();
            vPersp.MouseDown += (s, e) => { lastMouse = e.Location; vPersp.Focus(); };
            vPersp.MouseMove += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                yaw -= (e.X - lastMouse.X) * 0.01;
                pitch += (e.Y - lastMouse.Y) * 0.01;
                pitch = Math.Max(-1.5, Math.Min(1.5, pitch));
                lastMouse = e.Location; vPersp.Invalidate();
            };
            vPersp.MouseWheel += (s, e) =>
            {
                if ((ModifierKeys & Keys.Control) != 0) fovDeg = Math.Max(15, Math.Min(100, fovDeg - e.Delta / 120.0 * 3));
                else dist = Math.Max(120, Math.Min(1500, dist * Math.Pow(0.9, e.Delta / 120.0)));
                vPersp.Invalidate();
            };

           

            var left = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 350, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };

            tbSeed = new TextBox { Text = "12345", Width = 80, Margin = new Padding(3, 4, 3, 3) };
            nSlices = Num(1, 1, 64, 0, 1, 50);
            left.Controls.Add(Group("1. Генерация",
                Row(L("Seed:"), tbSeed, Btn("Сгенерировать", (s, e) => Generate()), Btn("Случайный", (s, e) => { tbSeed.Text = new Random().Next(1, 1000000).ToString(); Generate(); })),
                Row(L("Слоёв закрутки S (1 = как в задании):"), nSlices)));

            nTx = Num(10, -500, 500, 1, 5, 55); nTy = Num(0, -500, 500, 1, 5, 55); nTz = Num(0, -500, 500, 1, 5, 55);
            nSx = Num(-1, -10, 10, 2, 0.1, 55); nSy = Num(1, -10, 10, 2, 0.1, 55); nSz = Num(1, -10, 10, 2, 0.1, 55);
            nAng = Num(15, -360, 360, 1, 5, 60);
            left.Controls.Add(Group("2. Базовые преобразования (домножаются слева)",
                Row(L("Δx"), nTx, L("Δy"), nTy, L("Δz"), nTz),
                Row(Btn("Перенос", (s, e) => Apply(Mat4.Translation(V(nTx), V(nTy), V(nTz))))),
                Row(L("Sx"), nSx, L("Sy"), nSy, L("Sz"), nSz),
                Row(Btn("Масштаб (можно < 0)", (s, e) => Apply(Mat4.Scaling(V(nSx), V(nSy), V(nSz))))),
                Row(L("Угол°"), nAng, Btn("Ox", (s, e) => Apply(Mat4.RotX(V(nAng))), 40), Btn("Oy", (s, e) => Apply(Mat4.RotY(V(nAng))), 40), Btn("Oz", (s, e) => Apply(Mat4.RotZ(V(nAng))), 40))));

            nP1x = Num(120, -500, 500, 1, 10, 55); nP1y = Num(0, -500, 500, 1, 10, 55); nP1z = Num(0, -500, 500, 1, 10, 55);
            nP2x = Num(120, -500, 500, 1, 10, 55); nP2y = Num(100, -500, 500, 1, 10, 55); nP2z = Num(60, -500, 500, 1, 10, 55);
            nTheta = Num(10, -360, 360, 1, 5, 60);
            cbAnim = new CheckBox { Text = "Анимация вращения", AutoSize = true };
            cbAxis = new CheckBox { Text = "Показывать ось", AutoSize = true, Checked = true };
            cbAxis.CheckedChanged += (s, e) => InvalidateAll();
            foreach (var n in new[] { nP1x, nP1y, nP1z, nP2x, nP2y, nP2z }) n.ValueChanged += (s, e) => InvalidateAll();
            left.Controls.Add(Group("3. Вращение вокруг оси P1P2",
                Row(L("P1"), nP1x, nP1y, nP1z),
                Row(L("P2"), nP2x, nP2y, nP2z),
                Row(L("θ°"), nTheta, Btn("Повернуть", (s, e) => RotateAboutAxis(true))),
                Row(cbAnim, cbAxis)));

            left.Controls.Add(Row(Btn("Сброс преобразований", (s, e) => { model = Mat4.Identity(); opPrev = opLast = null; Rebuild(); }, 200)));

            cbMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 290 };
            cbMode.Items.AddRange(new object[] { "Каркас (все рёбра, без отсечения)", "Каркас + Back-Face Culling", "Сплошное: Z-буфер + Ламберт (Flat)" });
            cbMode.SelectedIndex = 2;
            cbMode.SelectedIndexChanged += (s, e) => vPersp.Invalidate();
            nLx = Num(300, -2000, 2000, 0, 20, 60); nLy = Num(400, -2000, 2000, 0, 20, 60); nLz = Num(500, -2000, 2000, 0, 20, 60);
            foreach (var n in new[] { nLx, nLy, nLz }) n.ValueChanged += (s, e) => vPersp.Invalidate();
            left.Controls.Add(Group("4. Режим и свет (точечный источник)",
                Row(cbMode), Row(L("X"), nLx, L("Y"), nLy, L("Z"), nLz)));

            lbMatrix = new Label { AutoSize = true, Font = new Font("Consolas", 9.5f), Margin = new Padding(4) };
            left.Controls.Add(Group("Матрица моделирования 4×4", lbMatrix));

            tbInfo = new TextBox { Multiline = true, ReadOnly = true, Font = new Font("Consolas", 9f), Width = 320, Height = 300, ScrollBars = ScrollBars.Vertical };
            left.Controls.Add(Group("Информация о сетке и контрольные маркеры", tbInfo));

            Controls.Add(grid);  
            Controls.Add(left);

            timer = new System.Windows.Forms.Timer { Interval = 20 };
            timer.Tick += (s, e) => { if (cbAnim.Checked) RotateAboutAxis(false); };
            timer.Start();

            Generate();
        }

      

        void Generate()
        {
            int seed;
            if (!int.TryParse(tbSeed.Text.Trim(), out seed)) { MessageBox.Show("Seed должен быть целым числом."); return; }
            try
            {
                Part generated = Part.Generate(seed, (int)nSlices.Value);
                part = generated;
                target = new Vec3(0, 0, part.H / 2);
                model = Mat4.Identity(); opPrev = opLast = null;
                Rebuild();
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Ошибка генерации", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void Apply(Mat4 t, bool record = true)
        {
            if (record) { opPrev = opLast; opLast = t; }
            model = t * model;
            Rebuild();
        }

        void RotateAboutAxis(bool record)
        {
            var p1 = new Vec3(V(nP1x), V(nP1y), V(nP1z)); var p2 = new Vec3(V(nP2x), V(nP2y), V(nP2z));
            if ((p2 - p1).Length() < 1e-9) { cbAnim.Checked = false; MessageBox.Show("P1 и P2 совпадают — ось не задана."); return; }
            Apply(Mat4.RotAxis(p1, p2, V(nTheta)), record);
        }

        void InvalidateAll() { vPersp.Invalidate(); vFront.Invalidate(); vTop.Invalidate(); vSide.Invalidate(); }

        void Rebuild()
        {
            if (part == null) return;
            world = new Vec3[part.Vertices.Count];
            for (int i = 0; i < world.Length; i++)
            {
                Vec4 v = part.Vertices[i];
                world[i] = model.TransformPoint(new Vec3(v.X, v.Y, v.Z));
            }
            UpdateInfo(); UpdateMatrixText(); InvalidateAll();
        }

        void UpdateMatrixText()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < 4; j++) sb.Append(model.M[i, j].ToString("F3", CultureInfo.InvariantCulture).PadLeft(10));
                sb.AppendLine();
            }
            lbMatrix.Text = sb.ToString().TrimEnd();
        }

        void UpdateInfo()
        {
            int Vn = part.Vertices.Count, En = part.Edges.Count, Fn = part.Triangles.Count;
            double cx = 0, cy = 0, cz = 0;
            foreach (Vec3 w in world) { cx += w.X; cy += w.Y; cz += w.Z; }
            cx /= Vn; cy /= Vn; cz /= Vn;
            double area = 0;
            foreach (int[] t in part.Triangles)
                area += 0.5 * (world[t[1]] - world[t[0]]).Cross(world[t[2]] - world[t[0]]).Length();

            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("Seed = " + part.Seed);
            sb.AppendLine("N = " + part.N + ", M = " + part.M + ", S = " + part.S);
            sb.AppendLine("Rout=" + part.Rout.ToString("F0", ci) + " Rin=" + part.Rin.ToString("F0", ci) + " rhole=" + part.Rhole.ToString("F1", ci));
            sb.AppendLine("Δx=" + part.Dx.ToString("F1", ci) + " Δy=" + part.Dy.ToString("F1", ci) + " H=" + part.H.ToString("F0", ci));
            sb.AppendLine("αtwist=" + part.TwistDeg.ToString("F1", ci) + "° ktaper=" + part.Taper.ToString("F3", ci));
            sb.AppendLine("------------------------------");
            sb.AppendLine("V = " + Vn + "   E = " + En + "   F = " + Fn);
            int chi = Vn - En + Fn;
            sb.AppendLine("V - E + F = " + chi + (chi == 0 ? "  -> OK (g = 1)" : "  -> ОШИБКА топологии!"));
            sb.AppendLine("------------------------------");
            sb.AppendLine("Центр масс (среднее вершин):");
            sb.AppendLine("  (" + cx.ToString("F3", ci) + "; " + cy.ToString("F3", ci) + "; " + cz.ToString("F3", ci) + ")");
            sb.AppendLine("Площадь поверхности: " + area.ToString("F2", ci));
            sb.AppendLine("det(M3x3) = " + model.Det3().ToString("F3", ci) + (model.Det3() < 0 ? "  (зеркало)" : ""));
            if (opPrev != null && opLast != null)
            {
                Mat4 ab = opLast * opPrev, ba = opPrev * opLast;
                double d = 0;
                for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) d += (ab.M[i, j] - ba.M[i, j]) * (ab.M[i, j] - ba.M[i, j]);
                d = Math.Sqrt(d);
                sb.AppendLine("------------------------------");
                sb.AppendLine("Последние 2 операции A,B:");
                sb.AppendLine("‖AB − BA‖ = " + d.ToString("F3", ci) + (d > 1e-9 ? "  (не коммутируют)" : "  (коммутируют)"));
            }
            tbInfo.Text = sb.ToString();
        }


        void Line3D(Graphics g, Pen pen, Vec3 a, Vec3 b, Mat4 pv, int W, int H)
        {
            Vec4 ca = pv.Mul(new Vec4(a.X, a.Y, a.Z, 1)), cb = pv.Mul(new Vec4(b.X, b.Y, b.Z, 1));
            if (ca.W < NearW && cb.W < NearW) return;
            if (ca.W < NearW)
            {
                double den = cb.W - ca.W;
                if (Math.Abs(den) < 1e-12) return;
                ca = Vec4.Lerp(ca, cb, (NearW - ca.W) / den);
            }
            else if (cb.W < NearW)
            {
                double den = ca.W - cb.W;
                if (Math.Abs(den) < 1e-12) return;
                cb = Vec4.Lerp(cb, ca, (NearW - cb.W) / den);
            }

            float x1 = (float)((ca.X / ca.W * 0.5 + 0.5) * W), y1 = (float)((1 - (ca.Y / ca.W * 0.5 + 0.5)) * H);
            float x2 = (float)((cb.X / cb.W * 0.5 + 0.5) * W), y2 = (float)((1 - (cb.Y / cb.W * 0.5 + 0.5)) * H);
            g.DrawLine(pen, x1, y1, x2, y2);
        }

        void Raster(double x0, double y0, double z0, double x1, double y1, double z1, double x2, double y2, double z2, int col)
        {
            double area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0);
            if (Math.Abs(area) < 1e-9) return;
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2))));
            int maxX = Math.Min(bw - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2))));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2))));
            int maxY = Math.Min(bh - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2))));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    double px = x + 0.5, py = y + 0.5;
                    double w0 = ((x1 - px) * (y2 - py) - (y1 - py) * (x2 - px)) / area;
                    double w1 = ((x2 - px) * (y0 - py) - (y2 - py) * (x0 - px)) / area;
                    double w2 = 1 - w0 - w1;
                    if (w0 < -1e-9 || w1 < -1e-9 || w2 < -1e-9) continue;
                    double z = w0 * z0 + w1 * z1 + w2 * z2;       
                    if (z < -1 || z > 1) continue;
                    int idx = y * bw + x;
                    if (z < zbuf[idx]) { zbuf[idx] = (float)z; cbuf[idx] = col; }
                }
        }

        struct Point3D
        {
            public double X, Y, Z;
            public Point3D(double x, double y, double z) { X = x; Y = y; Z = z; }
        }


        static List<Vec4> ClipNearPlane(List<Vec4> input, double near)
        {
            var output = new List<Vec4>();
            if (input == null || input.Count == 0) return output;
            Vec4 prev = input[input.Count - 1];
            bool prevIn = prev.W >= near;
            foreach (Vec4 cur in input)
            {
                bool curIn = cur.W >= near;
                if (curIn != prevIn)
                {
                    double den = cur.W - prev.W;
                    if (Math.Abs(den) > 1e-12)
                    {
                        double t = (near - prev.W) / den;
                        output.Add(Vec4.Lerp(prev, cur, t));
                    }
                }
                if (curIn) output.Add(cur);
                prev = cur;
                prevIn = curIn;
            }
            return output;
        }

        void DrawPersp(Graphics g, Size sz)
        {
            int W = sz.Width, H = sz.Height;
            g.Clear(Bg);
            if (part == null || W < 10 || H < 10) return;
            var sw = Stopwatch.StartNew();
            int mode = cbMode.SelectedIndex;

            Vec3 eye = target + new Vec3(Math.Cos(pitch) * Math.Sin(yaw), Math.Sin(pitch), Math.Cos(pitch) * Math.Cos(yaw)) * dist;
            Mat4 pv = Mat4.Perspective(fovDeg, (double)W / H, NearW, 5000) * Mat4.LookAt(eye, target, new Vec3(0, 1, 0));

            bool solid = mode == 2;
            if (solid)
            {
                if (bmp == null || bw != W || bh != H)
                {
                    if (bmp != null) bmp.Dispose();
                    bw = W; bh = H; bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
                    cbuf = new int[W * H]; zbuf = new float[W * H];
                }
                int bgc = Bg.ToArgb();
                for (int i = 0; i < cbuf.Length; i++) { cbuf[i] = bgc; zbuf[i] = float.PositiveInfinity; }
            }

            double sign = model.Det3() < 0 ? -1 : 1;
            var light = new Vec3(V(nLx), V(nLy), V(nLz));
            var visEdges = new HashSet<long>();
            var visList = new List<int[]>();
            int visible = 0;

            foreach (int[] t in part.Triangles)
            {
                int a = t[0], b = t[1], c = t[2];
                Vec3 A = world[a], B = world[b], C = world[c];
                Vec3 N = (B - A).Cross(C - A) * sign;
                Vec3 cen = (A + B + C) * (1.0 / 3.0);
                if (mode >= 1 && N.Dot(eye - cen) <= 0) continue;
                visible++;

                if (!solid)
                {
                    for (int e = 0; e < 3; e++)
                    {
                        int p0 = t[e], q0 = t[(e + 1) % 3];
                        int lo = Math.Min(p0, q0), hi = Math.Max(p0, q0);
                        if (visEdges.Add(((long)lo << 32) | (uint)hi)) visList.Add(new[] { lo, hi });
                    }
                    continue;
                }


                var poly = new List<Vec4>
                {
                    pv.Mul(new Vec4(A.X, A.Y, A.Z, 1)),
                    pv.Mul(new Vec4(B.X, B.Y, B.Z, 1)),
                    pv.Mul(new Vec4(C.X, C.Y, C.Z, 1))
                };
                poly = ClipNearPlane(poly, NearW);
                if (poly.Count < 3) continue;

                Vec3 L = (light - cen).Normalized();
                double lam = Math.Max(0, N.Normalized().Dot(L));
                double br = 0.12 + 0.88 * lam;
                int col = Color.FromArgb((int)(120 * br), (int)(175 * br), (int)(235 * br)).ToArgb();

                
                Point3D[] screen = new Point3D[poly.Count];
                for (int i = 0; i < poly.Count; i++)
                {
                    Vec4 q = poly[i];
                    screen[i] = new Point3D(
                        (q.X / q.W * 0.5 + 0.5) * W,
                        (1 - (q.Y / q.W * 0.5 + 0.5)) * H,
                        q.Z / q.W);
                }
                for (int i = 1; i < screen.Length - 1; i++)
                    Raster(screen[0].X, screen[0].Y, screen[0].Z,
                           screen[i].X, screen[i].Y, screen[i].Z,
                           screen[i + 1].X, screen[i + 1].Y, screen[i + 1].Z, col);
            }

            if (solid)
            {
                var data = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try { Marshal.Copy(cbuf, 0, data.Scan0, W * H); }
                finally { bmp.UnlockBits(data); }
                g.DrawImageUnscaled(bmp, 0, 0);
            }
            else
            {
                using (var pen = new Pen(Color.FromArgb(150, 200, 255), 1f))
                {
                    List<int[]> list = mode == 0 ? part.Edges : visList;
                    foreach (int[] e in list)
                        Line3D(g, pen, world[e[0]], world[e[1]], pv, W, H);
                }
            }


            using (var px = new Pen(Color.IndianRed, 2f)) using (var py = new Pen(Color.LimeGreen, 2f)) using (var pz = new Pen(Color.DodgerBlue, 2f))
            {
                var o = new Vec3(0, 0, 0);
                Line3D(g, px, o, new Vec3(130, 0, 0), pv, W, H);
                Line3D(g, py, o, new Vec3(0, 130, 0), pv, W, H);
                Line3D(g, pz, o, new Vec3(0, 0, 130), pv, W, H);
            }

            if (cbAxis.Checked)
            {
                var p1 = new Vec3(V(nP1x), V(nP1y), V(nP1z)); var p2 = new Vec3(V(nP2x), V(nP2y), V(nP2z));
                if ((p2 - p1).Length() > 1e-9)
                {
                    Vec3 u = (p2 - p1).Normalized();
                    using (var pen = new Pen(Color.Magenta, 2f) { DashStyle = DashStyle.Dash })
                        Line3D(g, pen, p1 - u * 250, p2 + u * 250, pv, W, H);
                    foreach (var pt in new[] { p1, p2 })
                    {
                        Vec4 c = pv.Mul(new Vec4(pt.X, pt.Y, pt.Z, 1));
                        if (c.W > NearW) g.FillEllipse(Brushes.Magenta, (float)((c.X / c.W * 0.5 + 0.5) * W - 3), (float)((1 - (c.Y / c.W * 0.5 + 0.5)) * H - 3), 6, 6);
                    }
                }
            }

            sw.Stop();
            g.DrawString("Перспектива | граней отрисовано: " + visible + " / " + part.Triangles.Count + " | " + sw.ElapsedMilliseconds + " мс | FOV " + fovDeg.ToString("F0") + "°",
                BoldFont, Brushes.White, 6, 4);
            g.DrawString("ЛКМ — облёт, колесо — приближение, Ctrl+колесо — FOV", SmallFont, Brushes.Gray, 6, H - 18);
        }


        static double Comp(Vec3 v, int i) { return i == 0 ? v.X : (i == 1 ? v.Y : v.Z); }

        static double NiceStep(double raw)
        {
            double p = Math.Pow(10, Math.Floor(Math.Log10(raw))), f = raw / p;
            return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10) * p;
        }

        void DrawOrtho(Graphics g, Size sz, int ia, int ib, string title)
        {
            g.Clear(Bg);
            if (part == null || world.Length == 0 || sz.Width < 40 || sz.Height < 40) return;
            int W = sz.Width, H = sz.Height;
            string[] nm = { "X", "Y", "Z" };
            Color[] axc = { Color.IndianRed, Color.LimeGreen, Color.DodgerBlue };

            double minA = 0, maxA = 0, minB = 0, maxB = 0; 
            foreach (Vec3 w in world)
            {
                double a = Comp(w, ia), b = Comp(w, ib);
                minA = Math.Min(minA, a); maxA = Math.Max(maxA, a); minB = Math.Min(minB, b); maxB = Math.Max(maxB, b);
            }
            double spanA = Math.Max(maxA - minA, 1) * 1.15 + 10, spanB = Math.Max(maxB - minB, 1) * 1.15 + 10;
            double sc = Math.Min((W - 30) / spanA, (H - 30) / spanB);
            double cA = (minA + maxA) / 2, cB = (minB + maxB) / 2;
            Func<double, double, PointF> S = (a, b) => new PointF((float)(W / 2 + (a - cA) * sc), (float)(H / 2 - (b - cB) * sc));

            double loA = cA - W / 2.0 / sc, hiA = cA + W / 2.0 / sc, loB = cB - H / 2.0 / sc, hiB = cB + H / 2.0 / sc;
            double step = NiceStep(45 / sc);

            using (var grid = new Pen(Color.FromArgb(48, 54, 66), 1f))
            {
                for (long k = (long)Math.Floor(loA / step); k <= (long)Math.Ceiling(hiA / step); k++)
                    g.DrawLine(grid, S(k * step, loB), S(k * step, hiB));
                for (long k = (long)Math.Floor(loB / step); k <= (long)Math.Ceiling(hiB / step); k++)
                    g.DrawLine(grid, S(loA, k * step), S(hiA, k * step));
            }

            using (var pa = new Pen(axc[ia], 1.5f)) using (var pb = new Pen(axc[ib], 1.5f))
            {
                g.DrawLine(pa, S(loA, 0), S(hiA, 0));
                g.DrawLine(pb, S(0, loB), S(0, hiB));
            }
            for (long k = (long)Math.Floor(loA / step); k <= (long)Math.Ceiling(hiA / step); k++)
                if (k != 0) g.DrawString((k * step).ToString("0.##"), SmallFont, Brushes.Gray, S(k * step, 0).X + 1, S(k * step, 0).Y + 1);
            for (long k = (long)Math.Floor(loB / step); k <= (long)Math.Ceiling(hiB / step); k++)
                if (k != 0) g.DrawString((k * step).ToString("0.##"), SmallFont, Brushes.Gray, S(0, k * step).X + 2, S(0, k * step).Y - 6);
            g.DrawString(nm[ia], BoldFont, new SolidBrush(axc[ia]), W - 20, S(0, 0).Y - 20);
            g.DrawString(nm[ib], BoldFont, new SolidBrush(axc[ib]), S(0, 0).X + 6, 18);


            using (var p0 = new Pen(Color.DeepSkyBlue, 1.6f)) using (var p1 = new Pen(Color.Orange, 1.6f)) using (var p2 = new Pen(Color.FromArgb(120, 130, 150), 1f))
                foreach (int[] e in part.Wire)
                {
                    Pen pen = e[2] == 0 ? p0 : (e[2] == 1 ? p1 : p2);
                    g.DrawLine(pen, S(Comp(world[e[0]], ia), Comp(world[e[0]], ib)), S(Comp(world[e[1]], ia), Comp(world[e[1]], ib)));
                }


            if (cbAxis.Checked)
            {
                var q1 = new Vec3(V(nP1x), V(nP1y), V(nP1z)); var q2 = new Vec3(V(nP2x), V(nP2y), V(nP2z));
                using (var pen = new Pen(Color.Magenta, 1.5f) { DashStyle = DashStyle.Dash })
                    g.DrawLine(pen, S(Comp(q1, ia), Comp(q1, ib)), S(Comp(q2, ia), Comp(q2, ib)));
            }
            g.DrawString(title + "   шаг сетки: " + step.ToString("0.##"), BoldFont, Brushes.White, 6, 3);
        }
    }
}
