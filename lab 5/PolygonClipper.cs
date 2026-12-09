namespace ClippingLab;

public sealed class PolyClipStats
{
    public int Intersections;
    public int Pieces;
}


public static class PolygonClipper
{
    const double ShiftX = 2.3e-6, ShiftY = 1.7e-6, SnapTol = 6e-6;


    public static double SignedArea(IList<Vec2> r)
    {
        double a = 0; int n = r.Count;
        for (int i = 0; i < n; i++) a += Vec2.Cross(r[i], r[(i + 1) % n]);
        return a * 0.5;
    }

    public static bool PointInRing(IList<Vec2> r, Vec2 p)
    {
        bool inside = false; int n = r.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vec2 a = r[i], b = r[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    public static bool PointInEvenOdd(IEnumerable<List<Vec2>> rings, Vec2 p)
    {
        bool inside = false;
        foreach (var r in rings) if (PointInRing(r, p)) inside = !inside;
        return inside;
    }

    static bool Intersect(Vec2 a, Vec2 b, Vec2 c, Vec2 d, out double t, out double u)
    {
        Vec2 r = b - a, s = d - c;
        double den = Vec2.Cross(r, s);
        t = u = 0;
        if (Math.Abs(den) <= 1e-14 * r.Length * s.Length || den == 0) return false;  
        Vec2 ca = c - a;
        t = Vec2.Cross(ca, s) / den;
        u = Vec2.Cross(ca, r) / den;
        return true;
    }

    static List<Vec2> Dedup(IEnumerable<Vec2> pts)
    {
        var res = new List<Vec2>();
        foreach (var p in pts) if (res.Count == 0 || !res[^1].NearlyEquals(p)) res.Add(p);
        while (res.Count > 1 && res[0].NearlyEquals(res[^1])) res.RemoveAt(res.Count - 1);
        return res;
    }

   

    public static List<List<Vec2>> Normalize(IEnumerable<List<Vec2>> input)
    {
        var loops = new List<List<Vec2>>();
        foreach (var ring in input)
        {
            var r = Dedup(ring);
            if (r.Count < 3) continue;
            foreach (var l in SplitSelfIntersections(r))
                if (Math.Abs(SignedArea(l)) > 1e-12) loops.Add(l);
        }
        for (int i = 0; i < loops.Count; i++)
        {
            Vec2 probe = InteriorProbe(loops[i]);
            int depth = 0;
            for (int j = 0; j < loops.Count; j++)
                if (j != i && PointInRing(loops[j], probe)) depth++;
            bool ccw = SignedArea(loops[i]) > 0;
            if ((depth % 2 == 0) != ccw) loops[i].Reverse();
        }
        return loops;
    }

    static Vec2 InteriorProbe(List<Vec2> ring)
    {
        int n = ring.Count, bi = 0; double bl = -1;
        for (int i = 0; i < n; i++)
        {
            double len = (ring[(i + 1) % n] - ring[i]).Length;
            if (len > bl) { bl = len; bi = i; }
        }
        Vec2 a = ring[bi], b = ring[(bi + 1) % n], m = (a + b) * 0.5, e = b - a;
        Vec2 nrm = new Vec2(-e.Y, e.X) * (1.0 / bl);
        double d = bl * 1e-4;
        Vec2 p1 = m + nrm * d;
        return PointInRing(ring, p1) ? p1 : m - nrm * d;
    }

    static (long, long) Key(Vec2 p) => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6));

   
    static List<List<Vec2>> SplitSelfIntersections(List<Vec2> ring)
    {
        int n = ring.Count;
        var ins = new List<(double t, Vec2 p)>[n];
        for (int i = 0; i < n; i++) ins[i] = new();
        const double te = 1e-9;
        bool any = false;

        for (int i = 0; i < n; i++)
        {
            Vec2 a = ring[i], b = ring[(i + 1) % n];
            for (int j = i + 1; j < n; j++)
            {
                if (j == i + 1 || (i == 0 && j == n - 1)) continue;
                Vec2 c = ring[j], d = ring[(j + 1) % n];
                if (!Intersect(a, b, c, d, out double t, out double u)) continue;
                if (t < -te || t > 1 + te || u < -te || u > 1 + te) continue;
                Vec2 p = t <= te ? a : t >= 1 - te ? b : u <= te ? c : u >= 1 - te ? d : a + (b - a) * t;
                if (t > te && t < 1 - te) { ins[i].Add((t, p)); any = true; }
                if (u > te && u < 1 - te) { ins[j].Add((u, p)); any = true; }
            }
        }
        if (!any) return new List<List<Vec2>> { ring };

        var seq = new List<Vec2>();
        for (int i = 0; i < n; i++)
        {
            seq.Add(ring[i]);
            ins[i].Sort((x, y) => x.t.CompareTo(y.t));
            foreach (var (_, p) in ins[i]) seq.Add(p);
        }

        var loops = new List<List<Vec2>>();
        var stack = new List<Vec2>();
        var pos = new Dictionary<(long, long), int>();
        foreach (var p in seq)
        {
            var key = Key(p);
            if (pos.TryGetValue(key, out int idx))
            {
                var loop = stack.GetRange(idx, stack.Count - idx);
                for (int k = idx + 1; k < stack.Count; k++) pos.Remove(Key(stack[k]));
                stack.RemoveRange(idx + 1, stack.Count - idx - 1);
                if (loop.Count >= 3) loops.Add(loop);
            }
            else { pos[key] = stack.Count; stack.Add(p); }
        }
        if (stack.Count >= 3) loops.Add(stack);
        return loops;
    }


    sealed class Node
    {
        public Vec2 P;
        public bool Inter, Entering, Visited;
        public double T;
        public Node Next = null!, Neighbor = null!;
    }

    static void Link(List<Node> l)
    {
        for (int k = 0; k < l.Count; k++) l[k].Next = l[(k + 1) % l.Count];
    }


    public static List<List<Vec2>> Clip(IEnumerable<List<Vec2>> subject, IList<Vec2> clipPolygon, out PolyClipStats stats)
    {
        stats = new PolyClipStats();
        var clip = new List<Vec2>(clipPolygon);
        if (SignedArea(clip) < 0) clip.Reverse();
        int m = clip.Count;
        var result = new List<List<Vec2>>();
        var shift = new Vec2(ShiftX, ShiftY);

        var loops = Normalize(subject).Select(l => l.Select(p => p + shift).ToList()).ToList();
        if (loops.Count == 0 || m < 3) return result;

        var clipEdgeInter = new List<Node>[m];
        for (int j = 0; j < m; j++) clipEdgeInter[j] = new();
        var ringInter = new bool[loops.Count];
        var allSubjInter = new List<Node>();


        for (int ri = 0; ri < loops.Count; ri++)
        {
            var ring = loops[ri]; int n = ring.Count;
            var nodes = new List<Node>();
            for (int i = 0; i < n; i++)
            {
                Vec2 a = ring[i], b = ring[(i + 1) % n];
                nodes.Add(new Node { P = a });
                var inters = new List<Node>();
                for (int j = 0; j < m; j++)
                {
                    Vec2 c = clip[j], d = clip[(j + 1) % m];
                    if (!Intersect(a, b, c, d, out double t, out double u)) continue;
                    if (t <= 0 || t >= 1 || u <= 0 || u >= 1) continue;
                    Vec2 p = a + (b - a) * t;
                    var ns = new Node { P = p, Inter = true, T = t, Entering = Vec2.Cross(d - c, b - a) > 0 };
                    var nc = new Node { P = p, Inter = true, T = u, Neighbor = ns };
                    ns.Neighbor = nc;
                    inters.Add(ns); clipEdgeInter[j].Add(nc); allSubjInter.Add(ns);
                    ringInter[ri] = true;
                }
                inters.Sort((x, y) => x.T.CompareTo(y.T));
                nodes.AddRange(inters);
            }
            Link(nodes);
        }


        var clipNodes = new List<Node>();
        for (int j = 0; j < m; j++)
        {
            clipNodes.Add(new Node { P = clip[j] });
            clipEdgeInter[j].Sort((x, y) => x.T.CompareTo(y.T));
            clipNodes.AddRange(clipEdgeInter[j]);
        }
        Link(clipNodes);


        int limit = (allSubjInter.Count * 2 + clipNodes.Count + 8) * 4;
        foreach (var start in allSubjInter)
        {
            if (!start.Entering || start.Visited) continue;
            var poly = new List<Vec2>();
            Node cur = start; int guard = 0; bool ok = true;
            do
            {
                cur.Visited = true; cur.Neighbor.Visited = true; poly.Add(cur.P);
                cur = cur.Next;                                          
                while (!cur.Inter) { poly.Add(cur.P); cur = cur.Next; if (++guard > limit) { ok = false; break; } }
                if (!ok) break;
                cur.Visited = true; cur.Neighbor.Visited = true; poly.Add(cur.P);  
                cur = cur.Neighbor.Next;                                 
                while (!cur.Inter) { poly.Add(cur.P); cur = cur.Next; if (++guard > limit) { ok = false; break; } }
                if (!ok) break;
                cur = cur.Neighbor;                                      
                if (++guard > limit) { ok = false; break; }
            } while (cur != start);
            if (ok && poly.Count >= 3) result.Add(poly);
        }


        for (int ri = 0; ri < loops.Count; ri++)
            if (!ringInter[ri] && ConvexClipper.Contains(clip, loops[ri][0]))
                result.Add(new List<Vec2>(loops[ri]));
        if (allSubjInter.Count == 0 && PointInEvenOdd(loops, clip[0]))
            result.Add(new List<Vec2>(clip));                            


        var final = new List<List<Vec2>>();
        foreach (var poly in result)
        {
            var back = poly.Select(p => Snap(p - shift, clip)).ToList();
            back = Dedup(back);
            if (back.Count >= 3 && Math.Abs(SignedArea(back)) > 1e-10) final.Add(back);
        }
        stats.Intersections = allSubjInter.Count;
        stats.Pieces = final.Count;
        return final;
    }

    static Vec2 Snap(Vec2 p, List<Vec2> clip)
    {
        int m = clip.Count;
        for (int i = 0; i < m; i++)
        {
            Vec2 a = clip[i], b = clip[(i + 1) % m], e = b - a;
            double len = e.Length;
            if (len <= 0) continue;
            Vec2 nrm = new Vec2(-e.Y / len, e.X / len);
            double dist = Vec2.Dot(nrm, p - a);
            double proj = Vec2.Dot(e, p - a) / len;
            if (Math.Abs(dist) <= SnapTol && proj >= -SnapTol && proj <= len + SnapTol)
                p = p - nrm * dist;
        }
        return p;
    }


    public static double TotalArea(IEnumerable<List<Vec2>> rings) => rings.Sum(r => SignedArea(r));
}
