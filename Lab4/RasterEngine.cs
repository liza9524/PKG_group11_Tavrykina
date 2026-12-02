using System;
namespace RasterLab4
{

    public interface IRasterTarget { void SetPixel(int x, int y, double intensity); }

    public delegate void LineAlg(int x1, int y1, int x2, int y2, IRasterTarget t, Action<string> log);


    public static class RasterEngine
    {
        static int Rnd(double v) { return (int)Math.Floor(v + 0.5); }

        public static void StepLine(int x1, int y1, int x2, int y2, IRasterTarget t, Action<string> log = null)
        {
            int dx = x2 - x1, dy = y2 - y1;
            if (dx == 0 && dy == 0) { t.SetPixel(x1, y1, 1); if (log != null) log("точка"); return; }
            if (Math.Abs(dx) >= Math.Abs(dy))
            {
                double k = (double)dy / dx, b = y1 - k * x1; int s = dx > 0 ? 1 : -1;
                for (int x = x1; ; x += s)
                {
                    double y = k * x + b; int yi = Rnd(y);
                    t.SetPixel(x, yi, 1);
                    if (log != null) log(string.Format("y = {0:F3}·{1} + {2:F3} = {3:F3}  →  ({1}; {4})", k, x, b, y, yi));
                    if (x == x2) break;
                }
            }
            else
            {
                double k = (double)dx / dy, b = x1 - k * y1; int s = dy > 0 ? 1 : -1;
                for (int y = y1; ; y += s)
                {
                    double x = k * y + b; int xi = Rnd(x);
                    t.SetPixel(xi, y, 1);
                    if (log != null) log(string.Format("x = {0:F3}·{1} + {2:F3} = {3:F3}  →  ({4}; {1})", k, y, b, x, xi));
                    if (y == y2) break;
                }
            }
        }
        
        public static void DDALine(int x1, int y1, int x2, int y2, IRasterTarget t, Action<string> log = null)
        {
            int dx = x2 - x1, dy = y2 - y1, L = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (L == 0) { t.SetPixel(x1, y1, 1); if (log != null) log("точка"); return; }
            double sx = (double)dx / L, sy = (double)dy / L, x = x1, y = y1;
            for (int i = 0; i <= L; i++)
            {
                int xi = Rnd(x), yi = Rnd(y);
                t.SetPixel(xi, yi, 1);
                if (log != null) log(string.Format("x = {0:F3}, y = {1:F3}  →  ({2}; {3});  шаг ({4:F3}; {5:F3}), L = {6}", x, y, xi, yi, sx, sy, L));
                x += sx; y += sy;
            }
        }

        public static void BresenhamLine(int x1, int y1, int x2, int y2, IRasterTarget t, Action<string> log = null)
        {
            int dx = Math.Abs(x2 - x1), dy = -Math.Abs(y2 - y1);
            int sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
            int err = dx + dy, x = x1, y = y1;
            for (; ; )
            {
                t.SetPixel(x, y, 1);
                if (log != null) log(string.Format("({0}; {1}),  err = {2}", x, y, err));
                if (x == x2 && y == y2) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x += sx; }
                if (e2 <= dx) { err += dx; y += sy; }
            }
        }


        public static void WuLine(int x1, int y1, int x2, int y2, IRasterTarget t, Action<string> log = null)
        {
            bool steep = Math.Abs(y2 - y1) > Math.Abs(x2 - x1);
            if (steep) { int a = x1; x1 = y1; y1 = a; a = x2; x2 = y2; y2 = a; }
            if (x1 > x2) { int a = x1; x1 = x2; x2 = a; a = y1; y1 = y2; y2 = a; }
            int dx = x2 - x1;
            double g = dx == 0 ? 0 : (double)(y2 - y1) / dx;
            for (int x = x1; x <= x2; x++)
            {
                double y = y1 + g * (x - x1);
                int f = (int)Math.Floor(y); double fr = y - f;
                if (steep) { t.SetPixel(f, x, 1 - fr); if (fr > 1e-9) t.SetPixel(f + 1, x, fr); }
                else { t.SetPixel(x, f, 1 - fr); if (fr > 1e-9) t.SetPixel(x, f + 1, fr); }
                if (log != null) log(string.Format("{0}{1}: y = {2:F3}, дробная часть = {3:F3}  →  I(нижний) = {4:F3}, I(верхний) = {3:F3}",
                    steep ? "y=" : "x=", x, y, fr, 1 - fr));
            }
        }


        public static void BresenhamCircle(int cx, int cy, int r, IRasterTarget t, Action<string> log = null)
        {
            int x = 0, y = r, d = 1 - r;
            while (x <= y)
            {
                if (log != null) log(string.Format("x = {0}, y = {1}, d = {2}", x, y, d));
                t.SetPixel(cx + x, cy + y, 1); t.SetPixel(cx - x, cy + y, 1);
                t.SetPixel(cx + x, cy - y, 1); t.SetPixel(cx - x, cy - y, 1);
                t.SetPixel(cx + y, cy + x, 1); t.SetPixel(cx - y, cy + x, 1);
                t.SetPixel(cx + y, cy - x, 1); t.SetPixel(cx - y, cy - x, 1);
                if (d < 0) d += 2 * x + 3; else { d += 2 * (x - y) + 5; y--; }
                x++;
            }
        }


        public static void PittewayEllipse(int cx, int cy, int a, int b, int mask, IRasterTarget t, Action<string> log = null)
        {
            long a2 = (long)a * a, b2 = (long)b * b;
            int x = 0, y = b;
            long d = 4 * b2 - 4 * a2 * b + a2;
            while (2 * b2 * x < 2 * a2 * y)
            {
                if (log != null) log(string.Format("область 1: x = {0}, y = {1}, 4d = {2}", x, y, d));
                Plot4(cx, cy, x, y, mask, t);
                if (d < 0) d += 4 * b2 * (2 * x + 3);
                else { d += 4 * b2 * (2 * x + 3) - 8 * a2 * (y - 1); y--; }
                x++;
            }
            d = b2 * (2 * x + 1) * (2 * x + 1) + 4 * a2 * (y - 1) * (y - 1) - 4 * a2 * b2;
            while (y >= 0)
            {
                if (log != null) log(string.Format("область 2: x = {0}, y = {1}, 4d = {2}", x, y, d));
                Plot4(cx, cy, x, y, mask, t);
                if (d > 0) d += 4 * a2 * (3 - 2 * y);
                else { d += 4 * (b2 * (2 * x + 2) + a2 * (3 - 2 * y)); x++; }
                y--;
            }
        }
        static void Plot4(int cx, int cy, int x, int y, int m, IRasterTarget t)
        {
            if ((m & 1) != 0) t.SetPixel(cx + x, cy + y, 1);
            if ((m & 2) != 0) t.SetPixel(cx - x, cy + y, 1);
            if ((m & 4) != 0) t.SetPixel(cx - x, cy - y, 1);
            if ((m & 8) != 0) t.SetPixel(cx + x, cy - y, 1);
        }
    }
}
