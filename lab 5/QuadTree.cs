namespace ClippingLab;


public sealed class SegmentStore
{
    public readonly double[] X1, Y1, X2, Y2;
    public int Count => X1.Length;
    public SegmentStore(int n) { X1 = new double[n]; Y1 = new double[n]; X2 = new double[n]; Y2 = new double[n]; }
    public Seg Get(int i) => new(X1[i], Y1[i], X2[i], Y2[i]);
}

public sealed class QueryStats
{
    public int Nodes, Items, RejectAabb, AcceptWhole, Clipped, Output;
    public void Reset() { Nodes = Items = RejectAabb = AcceptWhole = Clipped = Output = 0; }
}


public sealed class QueryCtx
{
    public ClipRect W;
    public SegClipFn Fn = null!;
    public Ops Ops = new();
    public List<Seg> Out = new();
    public QueryStats St = new();
    public bool UseAabb = true;
}

public static class Brute
{

 public static void ProcessItem(SegmentStore s, int i, QueryCtx c)
    {
        double ax = s.X1[i], ay = s.Y1[i], bx = s.X2[i], by = s.Y2[i];
        var w = c.W;
        c.St.Items++;
        if (c.UseAabb)
        {
            double minX = ax < bx ? ax : bx, maxX = ax < bx ? bx : ax;
            double minY = ay < by ? ay : by, maxY = ay < by ? by : ay;
            int mask = (maxX < w.XMin - G.Eps ? 1 : 0) | (minX > w.XMax + G.Eps ? 2 : 0)
                     | (maxY < w.YMin - G.Eps ? 4 : 0) | (minY > w.YMax + G.Eps ? 8 : 0);
            if (mask != 0) { c.St.RejectAabb++; return; }
            if (minX >= w.XMin && maxX <= w.XMax && minY >= w.YMin && maxY <= w.YMax)
            {
                c.Out.Add(new Seg(ax, ay, bx, by)); c.St.AcceptWhole++; return;
            }
        }
        c.St.Clipped++;
        if (c.Fn(new Seg(ax, ay, bx, by), w, c.Ops, out var r)) c.Out.Add(r);
    }

    public static void Query(SegmentStore s, QueryCtx c)
    {
        for (int i = 0; i < s.Count; i++) ProcessItem(s, i, c);
        c.St.Output = c.Out.Count;
    }
}



public sealed class QuadTree
{
    sealed class Node
    {
        public double X0, Y0, X1, Y1;
        public List<int>? Items;
        public Node?[]? Ch;
    }

    readonly SegmentStore _s;
    readonly Node _root;
    public int MaxDepth { get; }
    public int NodeCount { get; private set; } = 1;
    public int ActualDepth { get; private set; }

    public QuadTree(SegmentStore store, int maxDepth)
    {
        _s = store; MaxDepth = maxDepth;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        for (int i = 0; i < store.Count; i++)
        {
            minX = Math.Min(minX, Math.Min(store.X1[i], store.X2[i])); maxX = Math.Max(maxX, Math.Max(store.X1[i], store.X2[i]));
            minY = Math.Min(minY, Math.Min(store.Y1[i], store.Y2[i])); maxY = Math.Max(maxY, Math.Max(store.Y1[i], store.Y2[i]));
        }
        if (store.Count == 0) { minX = minY = 0; maxX = maxY = 1; }
        double side = Math.Max(maxX - minX, maxY - minY) + 1e-6;
        _root = new Node { X0 = minX, Y0 = minY, X1 = minX + side, Y1 = minY + side };
        for (int i = 0; i < store.Count; i++) Insert(i);
    }

    void Insert(int i)
    {
        double ax = _s.X1[i], ay = _s.Y1[i], bx = _s.X2[i], by = _s.Y2[i];
        double minX = Math.Min(ax, bx), maxX = Math.Max(ax, bx), minY = Math.Min(ay, by), maxY = Math.Max(ay, by);
        var n = _root; int d = 0;
        while (d < MaxDepth)
        {
            double mx = (n.X0 + n.X1) * 0.5, my = (n.Y0 + n.Y1) * 0.5;
            int cx = maxX <= mx ? 0 : (minX >= mx ? 1 : -1);
            int cy = maxY <= my ? 0 : (minY >= my ? 1 : -1);
            if (cx < 0 || cy < 0) break;
            n.Ch ??= new Node?[4];
            int ci = cy * 2 + cx;
            var ch = n.Ch[ci];
            if (ch == null)
            {
                ch = new Node
                {
                    X0 = cx == 0 ? n.X0 : mx, X1 = cx == 0 ? mx : n.X1,
                    Y0 = cy == 0 ? n.Y0 : my, Y1 = cy == 0 ? my : n.Y1
                };
                n.Ch[ci] = ch; NodeCount++;
            }
            n = ch; d++;
        }
        if (d > ActualDepth) ActualDepth = d;
        (n.Items ??= new List<int>()).Add(i);
    }

    public void Query(QueryCtx c)
    {
        Visit(_root, c, false);
        c.St.Output = c.Out.Count;
    }

    void Visit(Node n, QueryCtx c, bool contained)
    {
        var w = c.W;
        c.St.Nodes++;
        if (!contained)
        {
            if (n.X1 < w.XMin - G.Eps || n.X0 > w.XMax + G.Eps || n.Y1 < w.YMin - G.Eps || n.Y0 > w.YMax + G.Eps) return;
            contained = n.X0 >= w.XMin && n.X1 <= w.XMax && n.Y0 >= w.YMin && n.Y1 <= w.YMax;
        }
        if (n.Items != null)
        {
            if (contained)
            {
                foreach (int i in n.Items) { c.Out.Add(_s.Get(i)); }
                c.St.AcceptWhole += n.Items.Count; c.St.Items += n.Items.Count;
            }
            else foreach (int i in n.Items) Brute.ProcessItem(_s, i, c);
        }
        if (n.Ch != null)
            foreach (var ch in n.Ch) if (ch != null) Visit(ch, c, contained);
    }
}

public static class DataGen
{
  
    public static SegmentStore Random(int n, int seed, double extent = 1000, double meanLen = 6, bool clustered = false)
    {
        var rnd = new Random(seed);
        var s = new SegmentStore(n);
        var centers = new (double x, double y, double sd)[24];
        for (int i = 0; i < centers.Length; i++)
            centers[i] = (rnd.NextDouble() * extent, rnd.NextDouble() * extent, extent * (0.01 + 0.05 * rnd.NextDouble()));
        for (int i = 0; i < n; i++)
        {
            double x, y;
            if (clustered)
            {
                var c = centers[rnd.Next(centers.Length)];
                x = c.x + Gauss(rnd) * c.sd; y = c.y + Gauss(rnd) * c.sd;
            }
            else { x = rnd.NextDouble() * extent; y = rnd.NextDouble() * extent; }
            double ang = rnd.NextDouble() * Math.PI * 2;
            double len = Math.Min(-meanLen * Math.Log(1 - rnd.NextDouble()), meanLen * 12);
            s.X1[i] = x; s.Y1[i] = y;
            s.X2[i] = x + Math.Cos(ang) * len; s.Y2[i] = y + Math.Sin(ang) * len;
        }
        return s;
    }

    static double Gauss(Random r)
    {
        double u1 = 1 - r.NextDouble(), u2 = r.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }
}
