using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace ClippingLab;

public sealed class Series
{
    public string Name = "";
    public int Argb;
    public List<(double X, double Y)> Pts = new();
}

public sealed class BenchData
{
    public List<Series> Depth = new();
    public List<Series> Density = new();
    public string Report = "";
    public string CsvDepth = "", CsvDensity = "";
}

public static class Benchmark
{
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    public static List<ClipRect> RandomWindows(int count, double extent, double side, int seed)
    {
        var r = new Random(seed);
        var l = new List<ClipRect>(count);
        for (int i = 0; i < count; i++)
        {
            double x = r.NextDouble() * (extent - side), y = r.NextDouble() * (extent - side);
            l.Add(new ClipRect(x, y, x + side, y + side));
        }
        return l;
    }


    public static double MeasureTree(QuadTree t, IReadOnlyList<ClipRect> ws, SegClipFn fn, bool aabb = true)
    {
        var c = new QueryCtx { Fn = fn, UseAabb = aabb };
        foreach (var w in ws.Take(3)) { c.W = w; c.Out.Clear(); t.Query(c); }    
        long t0 = Stopwatch.GetTimestamp();
        foreach (var w in ws) { c.W = w; c.Out.Clear(); c.St.Reset(); t.Query(c); }
        return (Stopwatch.GetTimestamp() - t0) * 1e6 / Stopwatch.Frequency / ws.Count;
    }

    public static double MeasureBrute(SegmentStore s, IReadOnlyList<ClipRect> ws, SegClipFn fn, bool aabb)
    {
        var c = new QueryCtx { Fn = fn, UseAabb = aabb };
        c.W = ws[0]; Brute.Query(s, c);                                           

        long t0 = Stopwatch.GetTimestamp();
        foreach (var w in ws) { c.W = w; c.Out.Clear(); c.St.Reset(); Brute.Query(s, c); }
        return (Stopwatch.GetTimestamp() - t0) * 1e6 / Stopwatch.Frequency / ws.Count;
    }
    public static string QuickCompare(SegmentStore s, QuadTree tree, ClipRect w, SegClipFn fn)
    {
        var rnd = new Random(7);
        var ws = new List<ClipRect>();
        for (int i = 0; i < 40; i++)
        {
            double ox = rnd.NextDouble() * 1000, oy = rnd.NextDouble() * 1000;
            ws.Add(new ClipRect(ox, oy, ox + w.Width, oy + w.Height));
        }
        double tt = MeasureTree(tree, ws, fn);
        double ba = MeasureBrute(s, ws.Take(15).ToList(), fn, true);
        double bn = MeasureBrute(s, ws.Take(15).ToList(), fn, false);
        return $"Среднее время на запрос (окно {w.Width:0.#}×{w.Height:0.#}, N={s.Count:N0}):\r\n" +
               $"  квадродерево      : {tt / 1000:0.000} мс\r\n" +
               $"  перебор + AABB    : {ba / 1000:0.000} мс  (×{ba / tt:0.#} медленнее)\r\n" +
               $"  перебор без AABB  : {bn / 1000:0.000} мс  (×{bn / tt:0.#} медленнее)";
    }

    public static BenchData Run(Action<string> log)
    {
        var d = new BenchData();
        var sb = new StringBuilder();
        var fn = SegClip.Get(Algo.LiangBarsky);
        const double extent = 1000, side = 100;    
        var csvD = new StringBuilder("depth;nodes;build_ms;tree_us;brute_aabb_us;brute_plain_us\n");
        var csvN = new StringBuilder("N;tree_us;brute_aabb_us;brute_plain_us;tree_build_ms\n");


        log("Генерация 500 000 отрезков…");
        var store = DataGen.Random(500_000, 42, extent, 6, false);
        var ws = RandomWindows(300, extent, side, 1);
        log("Эталон: полный перебор…");
        double bruteAabb = MeasureBrute(store, ws.Take(20).ToList(), fn, true);
        double brutePlain = MeasureBrute(store, ws.Take(20).ToList(), fn, false);

        var sTree = new Series { Name = "Квадродерево", Argb = unchecked((int)0xFF1E6FD9) };
        var sBA = new Series { Name = "Перебор + AABB", Argb = unchecked((int)0xFFE07B00) };
        var sBP = new Series { Name = "Перебор без AABB", Argb = unchecked((int)0xFFC02020) };
        sb.AppendLine("ЗАВИСИМОСТЬ ВРЕМЕНИ ОТСЕЧЕНИЯ ОТ ГЛУБИНЫ ДЕРЕВА");
        sb.AppendLine($"N = 500 000 отрезков, окно {side}×{side} в области {extent}×{extent}, 300 случайных положений окна");
        sb.AppendLine("глубина | узлов  | построение, мс | запрос, мкс");
        for (int depth = 1; depth <= 16; depth++)
        {
            log($"Глубина {depth}/16…");
            long t0 = Stopwatch.GetTimestamp();
            var tree = new QuadTree(store, depth);
            double build = (Stopwatch.GetTimestamp() - t0) * 1e3 / Stopwatch.Frequency;
            double us = MeasureTree(tree, ws, fn);
            sTree.Pts.Add((depth, us)); sBA.Pts.Add((depth, bruteAabb)); sBP.Pts.Add((depth, brutePlain));
            sb.AppendLine($"{depth,7} | {tree.NodeCount,6} | {build,14:0.0} | {us,10:0.0}");
            csvD.AppendLine(string.Join(";", depth, tree.NodeCount, build.ToString("0.0", IC), us.ToString("0.0", IC),
                bruteAabb.ToString("0.0", IC), brutePlain.ToString("0.0", IC)));
        }
        d.Depth.AddRange(new[] { sTree, sBA, sBP });
        sb.AppendLine($"Полный перебор: с AABB {bruteAabb / 1000:0.00} мс, без AABB {brutePlain / 1000:0.00} мс на запрос.");
        sb.AppendLine();


        var dTree = new Series { Name = "Квадродерево (глубина 10)", Argb = sTree.Argb };
        var dBA = new Series { Name = "Перебор + AABB", Argb = sBA.Argb };
        var dBP = new Series { Name = "Перебор без AABB", Argb = sBP.Argb };
        sb.AppendLine("ЗАВИСИМОСТЬ ВРЕМЕНИ ОТСЕЧЕНИЯ ОТ ПЛОТНОСТИ ДАННЫХ");
        sb.AppendLine("N отрезков | плотность, шт/ед² | дерево, мкс | перебор+AABB, мкс | перебор, мкс | выигрыш");
        foreach (int n in new[] { 25_000, 50_000, 100_000, 250_000, 500_000, 1_000_000 })
        {
            log($"Плотность: N = {n:N0}…");
            var st = DataGen.Random(n, 100 + n, extent, 6, false);
            long t0 = Stopwatch.GetTimestamp();
            var tree = new QuadTree(st, 10);
            double build = (Stopwatch.GetTimestamp() - t0) * 1e3 / Stopwatch.Frequency;
            double a = MeasureTree(tree, ws, fn);
            double b = MeasureBrute(st, ws.Take(15).ToList(), fn, true);
            double c = MeasureBrute(st, ws.Take(15).ToList(), fn, false);
            dTree.Pts.Add((n, a)); dBA.Pts.Add((n, b)); dBP.Pts.Add((n, c));
            sb.AppendLine($"{n,10:N0} | {n / (extent * extent),17:0.000} | {a,11:0.0} | {b,17:0.0} | {c,13:0.0} | ×{c / a:0}");
            csvN.AppendLine(string.Join(";", n, a.ToString("0.0", IC), b.ToString("0.0", IC), c.ToString("0.0", IC), build.ToString("0.0", IC)));
        }
        d.Density.AddRange(new[] { dTree, dBA, dBP });
        sb.AppendLine();


        log("Подсчёт арифметических операций…");
        var cmp = DataGen.Random(200_000, 5, extent, 120, false);  
        var w0 = new ClipRect(300, 300, 700, 600);
        sb.AppendLine("ЧИСЛО АРИФМЕТИЧЕСКИХ ОПЕРАЦИЙ (200 000 отрезков, окно 400×300, без AABB-фильтра)");
        sb.AppendLine("алгоритм          |  умножений |   делений | сложений | видимых | (× + ÷) на отрезок");
        foreach (var a in new[] { Algo.CohenSutherland, Algo.LiangBarsky, Algo.CyrusBeck, Algo.Midpoint })
        {
            var ops = new Ops(); int vis = 0;
            var f = SegClip.Get(a);
            for (int i = 0; i < cmp.Count; i++) if (f(cmp.Get(i), w0, ops, out _)) vis++;
            sb.AppendLine($"{a,-17} | {ops.Mul,10:N0} | {ops.Div,9:N0} | {ops.Add,8:N0} | {vis,7:N0} | {(double)ops.MulDiv / cmp.Count,8:0.00}");
        }
        sb.AppendLine("Midpoint: «деления» на 2 учтены отдельно (поле /2), умножений и настоящих делений нет.");

        d.Report = sb.ToString();
        d.CsvDepth = csvD.ToString(); d.CsvDensity = csvN.ToString();
        return d;
    }
}
