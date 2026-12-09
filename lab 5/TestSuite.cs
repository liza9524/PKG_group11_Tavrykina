using System.Globalization;

namespace ClippingLab;

public sealed record SegCase(string Marker, string Name, Seg S, ClipRect W, Seg? Expected);
public sealed record PolyCase(string Marker, string Name, List<List<Vec2>> Subject, ClipRect W, double ExpectedArea, int ExpectedPieces);


public static class TestSuite
{
    public static readonly ClipRect Win10 = new(0, 0, 10, 10);

    static List<Vec2> R(params double[] xy)
    {
        var l = new List<Vec2>();
        for (int i = 0; i < xy.Length; i += 2) l.Add(new Vec2(xy[i], xy[i + 1]));
        return l;
    }

    public static List<SegCase> SegCases()
    {
        var W = Win10;
        return new List<SegCase>
        {
            new("[ГРАНИЦА]", "Отрезок лежит на левой границе окна", new Seg(0, 2, 0, 8), W, new Seg(0, 2, 0, 8)),
            new("[ГРАНИЦА]", "Вдоль верхней границы, выходит за окно", new Seg(-5, 10, 15, 10), W, new Seg(0, 10, 10, 10)),
            new("[ГРАНИЦА]", "Коллинеарен границе, но вне стороны окна", new Seg(0, 12, 0, 20), W, null),
            new("[ГРАНИЦА]", "На границе, начинается внутри стороны", new Seg(0, 5, 0, 25), W, new Seg(0, 5, 0, 10)),
            new("[ТОЧКА В ВЕРШИНЕ]", "Нулевая длина в вершине (0;0)", new Seg(0, 0, 0, 0), W, new Seg(0, 0, 0, 0)),
            new("[ТОЧКА В ВЕРШИНЕ]", "Нулевая длина в вершине (10;0)", new Seg(10, 0, 10, 0), W, new Seg(10, 0, 10, 0)),
            new("[ТОЧКА В ВЕРШИНЕ]", "Нулевая длина в вершине (10;10)", new Seg(10, 10, 10, 10), W, new Seg(10, 10, 10, 10)),
            new("[ТОЧКА В ВЕРШИНЕ]", "Нулевая длина в вершине (0;10)", new Seg(0, 10, 0, 10), W, new Seg(0, 10, 0, 10)),
            new("[ТОЧКА В ВЕРШИНЕ]", "Нулевая длина на ε/2 вне вершины", new Seg(-5e-8, 0, -5e-8, 0), W, new Seg(-5e-8, 0, -5e-8, 0)),
            new("[ТОЧКА В ВЕРШИНЕ]", "Нулевая длина на 1e-3 вне вершины", new Seg(-1e-3, 0, -1e-3, 0), W, null),
            new("[ЧЕРЕЗ ВЕРШИНЫ]", "Диагональ через две вершины окна", new Seg(-5, -5, 15, 15), W, new Seg(0, 0, 10, 10)),
            new("[ЧЕРЕЗ ВЕРШИНЫ]", "Касание вершины (0;0) снаружи", new Seg(-5, 5, 5, -5), W, new Seg(0, 0, 0, 0)),
            new("Обычный", "Целиком внутри", new Seg(2, 2, 8, 7), W, new Seg(2, 2, 8, 7)),
            new("Обычный", "Целиком снаружи (слева)", new Seg(-5, 1, -1, 9), W, null),
            new("Обычный", "Пересекает окно насквозь", new Seg(-2, 3, 12, 6), W, new Seg(0, 3 + 6.0 / 14, 10, 3 + 36.0 / 14)),
            new("Обычный", "Вертикальный насквозь", new Seg(5, -3, 5, 14), W, new Seg(5, 0, 5, 10)),
            new("Обычный", "Параллельно границе снаружи", new Seg(-3, 12, 14, 12), W, null),
            new("Обычный", "Срезает угол окна", new Seg(-3, 4, 4, -3), W, new Seg(0, 1, 1, 0)),
            new("Обычный", "Проходит мимо угла снаружи", new Seg(-3, 2, 2, -3), W, null),
        };
    }

    public static List<PolyCase> PolyCases()
    {
        var W = Win10;
        return new List<PolyCase>
        {
            new("Обычный", "Квадрат, пересекающий окно углом",
                new() { R(5, 5, 15, 5, 15, 15, 5, 15) }, W, 25, 1),
            new("[РЁБРА ЧЕРЕЗ ВЕРШИНЫ]", "Ромб: рёбра проходят через все 4 вершины окна",
                new() { R(-5, 5, 5, -5, 15, 5, 5, 15) }, W, 100, 1),
            new("[ГРАНИЦА]", "Многоугольник совпадает с окном",
                new() { R(0, 0, 10, 0, 10, 10, 0, 10) }, W, 100, 1),
            new("Вогнутый", "U-образный: распад на 2 части",
                new() { R(-2, -2, 12, -2, 12, 12, 8, 12, 8, 3, 2, 3, 2, 12, -2, 12) }, new ClipRect(0, 5, 10, 15), 28, 2),
            new("Вогнутый", "U-образный, окно захватывает основание",
                new() { R(-2, -2, 12, -2, 12, 12, 8, 12, 8, 3, 2, 3, 2, 12, -2, 12) }, W, 58, 1),
            new("Дыра", "Квадрат с дырой, окно внутри внешнего контура",
                new() { R(-5, -5, 15, -5, 15, 15, -5, 15), R(2, 2, 8, 2, 8, 8, 2, 8) }, W, 64, 1),
            new("Самопересечение", "«Бабочка» (even-odd), вершины на границе окна",
                new() { R(0, 0, 10, 10, 10, 0, 0, 10) }, W, 50, 2),
            new("Самопересечение", "«Бабочка», окно шире фигуры",
                new() { R(0, 0, 10, 10, 10, 0, 0, 10) }, new ClipRect(-1, -1, 11, 11), 50, 2),
            new("Без пересечений", "Многоугольник целиком внутри окна",
                new() { R(2, 2, 6, 2, 4, 7) }, W, 10, 1),
            new("Без пересечений", "Окно целиком внутри многоугольника",
                new() { R(-20, -20, 30, -20, 30, 30, -20, 30) }, W, 100, 1),
            new("Без пересечений", "Многоугольник вне окна",
                new() { R(20, 20, 30, 20, 25, 30) }, W, 0, 0),
        };
    }

    static bool SameSeg(Seg a, Seg b, double tol = 1e-5) =>
        (a.A.NearlyEquals(b.A, tol) && a.B.NearlyEquals(b.B, tol)) ||
        (a.A.NearlyEquals(b.B, tol) && a.B.NearlyEquals(b.A, tol));

    public static List<string[]> RunSegments(out int passed, out int total)
    {
        var rows = new List<string[]>();
        passed = 0; total = 0;
        var algos = new[] { Algo.CohenSutherland, Algo.LiangBarsky, Algo.CyrusBeck, Algo.Midpoint };
        foreach (var c in SegCases())
        {
            var row = new List<string> { c.Marker, c.Name };
            bool allOk = true;
            foreach (var a in algos)
            {
                var ops = new Ops();
                bool vis = SegClip.Get(a)(c.S, c.W, ops, out var r);
                bool ok = c.Expected == null ? !vis : vis && SameSeg(r, c.Expected.Value);
                allOk &= ok;
                row.Add((ok ? "✓ " : "✗ ") + (vis ? r.ToString() : "∅"));
            }
            row.Add(allOk ? "OK" : "ОШИБКА");
            total++; if (allOk) passed++;
            rows.Add(row.ToArray());
        }
        return rows;
    }

    public static List<string[]> RunPolygons(out int passed, out int total)
    {
        var rows = new List<string[]>();
        passed = 0; total = 0;
        var ic = CultureInfo.InvariantCulture;
        foreach (var c in PolyCases())
        {
            var res = PolygonClipper.Clip(c.Subject, c.W.ToPolygon(), out var st);
            double area = PolygonClipper.TotalArea(res);
            int pieces = res.Count(r => PolygonClipper.SignedArea(r) > 0);
            bool ok = Math.Abs(area - c.ExpectedArea) < 1e-3 && pieces == c.ExpectedPieces;
            total++; if (ok) passed++;
            rows.Add(new[]
            {
                c.Marker, c.Name,
                c.ExpectedArea.ToString("0.###", ic) + " / " + c.ExpectedPieces,
                area.ToString("0.#####", ic) + " / " + pieces,
                st.Intersections.ToString(ic),
                ok ? "OK" : "ОШИБКА"
            });
        }
        return rows;
    }
}
