using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ClippingLab;



public static class SceneIO
{
    static readonly Regex Comment = new(@"\*[^*]*\*", RegexOptions.Compiled);

    static double Num(string s) => double.Parse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);

    static string[] Tokens(string text)
    {
        text = Regex.Replace(text, @"^\s*#.*$", " ", RegexOptions.Multiline);

        text = Comment.Replace(text, " ");
        return text.Split(new[] { ' ', '\t', '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries);
    }

    public static bool LooksLikePolygonFile(string text) =>
        text.Contains("RING", StringComparison.OrdinalIgnoreCase) || text.Contains("WINDOW", StringComparison.OrdinalIgnoreCase);

    public static (List<Seg> segs, ClipRect win) ReadSegments(string path)
    {
        var t = Tokens(File.ReadAllText(path));
        int p = 0;
        int n = (int)Num(t[p++]);
        var segs = new List<Seg>(n);
        for (int i = 0; i < n; i++)
        {
            double x1 = Num(t[p++]), y1 = Num(t[p++]), x2 = Num(t[p++]), y2 = Num(t[p++]);
            segs.Add(new Seg(x1, y1, x2, y2));
        }
        var win = new ClipRect(Num(t[p]), Num(t[p + 1]), Num(t[p + 2]), Num(t[p + 3]));
        return (segs, win);
    }

    public static void WriteSegments(string path, IEnumerable<Seg> segs, ClipRect w)
    {
        var list = segs.ToList();
        var sb = new StringBuilder();
        var ic = CultureInfo.InvariantCulture;
        sb.AppendLine(list.Count.ToString(ic) + " *число отрезков*");
        foreach (var s in list)
            sb.AppendLine(string.Create(ic, $"{s.A.X} {s.A.Y} {s.B.X} {s.B.Y}"));
        sb.AppendLine(string.Create(ic, $"{w.XMin} {w.YMin} {w.XMax} {w.YMax} *окно*"));
        File.WriteAllText(path, sb.ToString());
    }

    public static (List<List<Vec2>> rings, ClipRect? win) ReadPolygons(string path)
    {
        var t = Tokens(File.ReadAllText(path));
        var rings = new List<List<Vec2>>();
        ClipRect? win = null;
        int p = 0;
        while (p < t.Length)
        {
            string key = t[p++].ToUpperInvariant();
            if (key == "WINDOW")
            {
                win = new ClipRect(Num(t[p]), Num(t[p + 1]), Num(t[p + 2]), Num(t[p + 3])); p += 4;
            }
            else if (key == "RING")
            {
                int k = (int)Num(t[p++]);
                var r = new List<Vec2>(k);
                for (int i = 0; i < k; i++) { r.Add(new Vec2(Num(t[p]), Num(t[p + 1]))); p += 2; }
                rings.Add(r);
            }
        }
        return (rings, win);
    }

    public static void WritePolygons(string path, IEnumerable<List<Vec2>> rings, ClipRect w)
    {
        var sb = new StringBuilder();
        var ic = CultureInfo.InvariantCulture;
        sb.AppendLine(string.Create(ic, $"WINDOW {w.XMin} {w.YMin} {w.XMax} {w.YMax}"));
        foreach (var r in rings)
        {
            sb.AppendLine($"RING {r.Count}");
            foreach (var p in r) sb.AppendLine(string.Create(ic, $"{p.X} {p.Y}"));
        }
        File.WriteAllText(path, sb.ToString());
    }
}
