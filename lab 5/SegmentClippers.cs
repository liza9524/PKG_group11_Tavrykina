namespace ClippingLab;

public delegate bool SegClipFn(Seg s, ClipRect w, Ops ops, out Seg result);

public enum Algo { CohenSutherland, LiangBarsky, Midpoint, CyrusBeck }


public sealed class ConvexClipper
{
    public readonly Vec2[] V;  
    public readonly Vec2[] N; 

    public ConvexClipper(IList<Vec2> poly)
    {
        var v = new List<Vec2>(poly);
        if (PolygonClipper.SignedArea(v) < 0) v.Reverse();
        V = v.ToArray();
        N = new Vec2[V.Length];
        for (int i = 0; i < V.Length; i++)
        {
            var e = V[(i + 1) % V.Length] - V[i];
            double len = e.Length;
            N[i] = len > 0 ? new Vec2(-e.Y / len, e.X / len) : new Vec2(0, 0);
        }
    }

    public static bool IsConvex(IList<Vec2> p)
    {
        int n = p.Count;
        if (n < 3) return false;
        bool pos = false, neg = false;
        for (int i = 0; i < n; i++)
        {
            var e1 = p[(i + 1) % n] - p[i];
            var e2 = p[(i + 2) % n] - p[(i + 1) % n];
            double c = Vec2.Cross(e1, e2);
            if (c > 1e-12) pos = true; else if (c < -1e-12) neg = true;
        }
        return !(pos && neg);
    }

    public static bool Contains(IList<Vec2> ccw, Vec2 p)
    {
        for (int i = 0; i < ccw.Count; i++)
        {
            var a = ccw[i]; var b = ccw[(i + 1) % ccw.Count];
            if (Vec2.Cross(b - a, p - a) < 0) return false;
        }
        return true;
    }
}

public static class SegClip
{
    const int L = 1, R = 2, B = 4, T = 8;


    public static int Code(double x, double y, in ClipRect w)
    {
        int c = 0;
        if (x < w.XMin - G.Eps) c |= L; else if (x > w.XMax + G.Eps) c |= R;
        if (y < w.YMin - G.Eps) c |= B; else if (y > w.YMax + G.Eps) c |= T;
        return c;
    }

    public static SegClipFn Get(Algo a) => a switch
    {
        Algo.CohenSutherland => CohenSutherland,
        Algo.LiangBarsky => LiangBarsky,
        Algo.Midpoint => Midpoint,
        _ => CyrusBeckRect
    };


    public static bool CohenSutherland(Seg s, ClipRect w, Ops ops, out Seg r)
    {
        double x1 = s.A.X, y1 = s.A.Y, x2 = s.B.X, y2 = s.B.Y;
        bool vertical = Math.Abs(x2 - x1) <= G.Eps;
        bool horizontal = Math.Abs(y2 - y1) <= G.Eps;
        if (vertical) x2 = x1;    
        if (horizontal) y2 = y1;

        double k = 0, b = 0;
        if (!vertical)
        {
            k = (y2 - y1) / (x2 - x1);  
            b = y1 - k * x1;
            ops.Div++; ops.Mul++; ops.Add += 3;
        }

        int c1 = Code(x1, y1, w), c2 = Code(x2, y2, w);
        for (int it = 0; it < 16; it++)
        {
            if ((c1 | c2) == 0) { r = new Seg(x1, y1, x2, y2); return true; }  
            if ((c1 & c2) != 0) break;                                          

            bool first = c1 != 0;
            int c = first ? c1 : c2;
            double x, y;
            if ((c & L) != 0) { x = w.XMin; y = k * x + b; ops.Mul++; ops.Add++; }
            else if ((c & R) != 0) { x = w.XMax; y = k * x + b; ops.Mul++; ops.Add++; }
            else if ((c & B) != 0)
            {
                y = w.YMin;
                if (vertical) x = x1; else { x = (y - b) / k; ops.Div++; ops.Add++; }
            }
            else
            {
                y = w.YMax;
                if (vertical) x = x1; else { x = (y - b) / k; ops.Div++; ops.Add++; }
            }

            if (first) { x1 = x; y1 = y; c1 = Code(x1, y1, w); }
            else { x2 = x; y2 = y; c2 = Code(x2, y2, w); }
        }
        r = default;
        return false;
    }


    public static bool LiangBarsky(Seg s, ClipRect w, Ops ops, out Seg r)
    {
        double x1 = s.A.X, y1 = s.A.Y;
        double dx = s.B.X - x1, dy = s.B.Y - y1;
        ops.Add += 2;
        double t0 = 0, t1 = 1;

        Span<double> p = stackalloc double[4] { -dx, dx, -dy, dy };
        Span<double> q = stackalloc double[4] { x1 - w.XMin, w.XMax - x1, y1 - w.YMin, w.YMax - y1 };
        ops.Add += 4;

        for (int i = 0; i < 4; i++)
        {
            if (Math.Abs(p[i]) <= G.Eps)             
            {
                if (q[i] < -G.Eps) { r = default; return false; }   
                continue;                                         
            }
            double t = q[i] / p[i]; ops.Div++;
            if (p[i] < 0)
            {
                if (t > t1 + G.Eps) { r = default; return false; }
                if (t > t0) t0 = t;
            }
            else
            {
                if (t < t0 - G.Eps) { r = default; return false; }
                if (t < t1) t1 = t;
            }
        }
        if (t0 > t1) t1 = t0;  

        Vec2 a = s.A, b = s.B;
        if (t0 > 0) { a = new Vec2(x1 + t0 * dx, y1 + t0 * dy); ops.Mul += 2; ops.Add += 2; }
        if (t1 < 1) { b = new Vec2(x1 + t1 * dx, y1 + t1 * dy); ops.Mul += 2; ops.Add += 2; }
        r = new Seg(a, b);
        return true;
    }


    sealed class MidCtx
    {
        public ClipRect W; public Ops Ops = null!; public double Len;
        public bool Found; public double TMin = double.MaxValue, TMax = -1;
        public Vec2 PMin, PMax;

        public void Rec(double ax, double ay, double bx, double by, int ca, int cb, double ta, double tb)
        {
            if ((ca & cb) != 0) return;                                  
            if ((ca | cb) == 0 || (tb - ta) * Len <= G.Eps)              
            {
                Found = true;
                if (ta < TMin) { TMin = ta; PMin = new Vec2(ax, ay); }
                if (tb > TMax) { TMax = tb; PMax = new Vec2(bx, by); }
                return;
            }
            double mx = (ax + bx) * 0.5, my = (ay + by) * 0.5, tm = (ta + tb) * 0.5;
            Ops.Add += 3; Ops.Half += 3;
            int cm = Code(mx, my, W);
            Rec(ax, ay, mx, my, ca, cm, ta, tm);
            Rec(mx, my, bx, by, cm, cb, tm, tb);
        }
    }

    public static bool Midpoint(Seg s, ClipRect w, Ops ops, out Seg r)
    {
        double len = (s.B - s.A).Length;
        int ca = Code(s.A.X, s.A.Y, w), cb = Code(s.B.X, s.B.Y, w);
        if (len <= G.Eps)                                  
        {
            if (ca == 0) { r = new Seg(s.A, s.A); return true; }
            r = default; return false;
        }
        var ctx = new MidCtx { W = w, Ops = ops, Len = len };
        ctx.Rec(s.A.X, s.A.Y, s.B.X, s.B.Y, ca, cb, 0, 1);
        if (!ctx.Found) { r = default; return false; }
        r = new Seg(ctx.PMin, ctx.PMax);
        return true;
    }


    public static bool CyrusBeck(Seg s, ConvexClipper c, Ops ops, out Seg r)
    {
        double dx = s.B.X - s.A.X, dy = s.B.Y - s.A.Y; ops.Add += 2;
        double tE = 0, tL = 1;
        for (int i = 0; i < c.V.Length; i++)
        {
            Vec2 n = c.N[i], P = c.V[i];
            double denom = n.X * dx + n.Y * dy;
            double num = n.X * (P.X - s.A.X) + n.Y * (P.Y - s.A.Y);
            ops.Mul += 4; ops.Add += 5;

            if (Math.Abs(denom) <= G.Eps)                  
            {
                if (num > G.Eps) { r = default; return false; }   
                continue;
            }
            double t = num / denom; ops.Div++;
            if (denom > 0) { if (t > tE) tE = t; }       
            else { if (t < tL) tL = t; }                   
            if (tE > tL + G.Eps) { r = default; return false; }
        }
        if (tE > tL) tL = tE;
        Vec2 a = s.A, b = s.B;
        if (tE > 0) { a = new Vec2(s.A.X + tE * dx, s.A.Y + tE * dy); ops.Mul += 2; ops.Add += 2; }
        if (tL < 1) { b = new Vec2(s.A.X + tL * dx, s.A.Y + tL * dy); ops.Mul += 2; ops.Add += 2; }
        r = new Seg(a, b);
        return true;
    }

    static ConvexClipper? _cbCache;
    static ClipRect _cbRect;
    static bool CyrusBeckRect(Seg s, ClipRect w, Ops ops, out Seg r)
    {
        if (_cbCache == null || !_cbRect.SameAs(w)) { _cbCache = new ConvexClipper(w.ToPolygon()); _cbRect = w; }
        return CyrusBeck(s, _cbCache, ops, out r);
    }
}
