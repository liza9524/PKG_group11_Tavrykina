using System;
using System.Diagnostics;
namespace RasterLab4
{

    public static class Benchmark
    {

        public static int[] RandomLines(int n, int size, int len, Random r)
        {
            int[] a = new int[n * 4];
            for (int i = 0; i < n; i++)
            {
                int x = r.Next(size), y = r.Next(size), j = i * 4;
                a[j] = x; a[j + 1] = y;
                if (len > 0)
                {
                    double an = r.NextDouble() * Math.PI * 2;
                    a[j + 2] = x + (int)Math.Round(len * Math.Cos(an));
                    a[j + 3] = y + (int)Math.Round(len * Math.Sin(an));
                }
                else { a[j + 2] = r.Next(size); a[j + 3] = r.Next(size); }
            }
            return a;
        }

        public static double TimeLines(LineAlg f, int[] a, int n, VirtualGrid g)
        {
            g.Clear();
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) { int j = i * 4; f(a[j], a[j + 1], a[j + 2], a[j + 3], g, null); }
            sw.Stop();
            return sw.Elapsed.TotalMilliseconds;
        }

        public static double TimeCircles(int n, int size, int maxR, Random r, VirtualGrid g)
        {
            int[] c = new int[n * 3];
            for (int i = 0; i < n; i++) { c[i * 3] = r.Next(size); c[i * 3 + 1] = r.Next(size); c[i * 3 + 2] = 1 + r.Next(maxR); }
            g.Clear();
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) RasterEngine.BresenhamCircle(c[i * 3], c[i * 3 + 1], c[i * 3 + 2], g, null);
            sw.Stop();
            return sw.Elapsed.TotalMilliseconds;
        }
    }
}
