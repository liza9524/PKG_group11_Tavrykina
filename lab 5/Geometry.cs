using System.Globalization;

namespace ClippingLab;


public static class G
{
    public const double Eps = 1e-7;
}

public readonly struct Vec2
{
    public readonly double X, Y;
    public Vec2(double x, double y) { X = x; Y = y; }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double k) => new(a.X * k, a.Y * k);
    public static double Cross(Vec2 a, Vec2 b) => a.X * b.Y - a.Y * b.X;
    public static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
    public double Length => Math.Sqrt(X * X + Y * Y);
    public bool NearlyEquals(Vec2 o, double tol = G.Eps) => Math.Abs(X - o.X) <= tol && Math.Abs(Y - o.Y) <= tol;
    static double Clean(double v) => Math.Round(v, 6) + 0.0;   
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"({Clean(X):0.######}; {Clean(Y):0.######})");
}

public readonly struct Seg
{
    public readonly Vec2 A, B;
    public Seg(Vec2 a, Vec2 b) { A = a; B = b; }
    public Seg(double x1, double y1, double x2, double y2) { A = new Vec2(x1, y1); B = new Vec2(x2, y2); }
    public override string ToString() => $"{A}–{B}";
}

public readonly struct ClipRect
{
    public readonly double XMin, YMin, XMax, YMax;
    public ClipRect(double x1, double y1, double x2, double y2)
    {
        XMin = Math.Min(x1, x2); XMax = Math.Max(x1, x2);
        YMin = Math.Min(y1, y2); YMax = Math.Max(y1, y2);
    }
    public double Width => XMax - XMin;
    public double Height => YMax - YMin;
    public bool SameAs(ClipRect o) => XMin == o.XMin && YMin == o.YMin && XMax == o.XMax && YMax == o.YMax;


    public Vec2[] ToPolygon() => new[]
    {
        new Vec2(XMin, YMin), new Vec2(XMax, YMin), new Vec2(XMax, YMax), new Vec2(XMin, YMax)
    };
}


public sealed class Ops
{
    public long Mul, Div, Add, Half;
    public void Reset() { Mul = Div = Add = Half = 0; }
    public long MulDiv => Mul + Div;
    public override string ToString() => $"×{Mul} ÷{Div} ±{Add} /2:{Half}";
}
