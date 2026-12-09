using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace ClippingLab;

public enum Mode { Segments, Polygons, BigData }
enum HKind { None, SegEnd, RingV, ClipV, WinCorner, WinEdge, WinBody, ClipBody }

public sealed class MainForm : Form
{
    sealed class DbPanel : Panel
    {
        public DbPanel()
        {
            DoubleBuffered = true; ResizeRedraw = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            TabStop = true;
        }
    }
    Mode mode = Mode.Segments;
    readonly List<Seg> segs = new();
    ClipRect win = new(2, 2, 10, 8);
    ClipRect winSmall = new(2, 2, 10, 8), winBig = new(400, 400, 520, 480);
    readonly List<List<Vec2>> rings = new();
    List<Vec2> clipPoly = new();
    double scale = 40, ox = 60, oy = 500;

    readonly List<Seg> vis = new();
    List<List<Vec2>> resRings = new();
    string statsText = "";

    SegmentStore? store; QuadTree? tree; double buildMs;
    readonly QueryCtx bigCtx = new();
    double lastQueryMs; int[]? baseBuf, frameBuf; Bitmap? frameBmp;
    (double s, double ox, double oy, int w, int h) baseKey; bool baseDirty = true;
    readonly Stopwatch fpsWatch = Stopwatch.StartNew(), animWatch = Stopwatch.StartNew();
    int frames; double fps; long lastStatsTick;

    HKind dragKind = HKind.None; int dragA, dragB; Point lastMouse; Vec2 dragStartWorld; ClipRect dragStartWin; List<Vec2> dragStartPoly = new();
    bool panning;

    readonly DbPanel canvas = new();
    readonly FlowLayoutPanel side = new();
    ComboBox cbMode = null!, cbClipper = null!, cbAlgo = null!, cbPreset = null!;
    CheckBox chkSnap = null!, chkTree = null!, chkAabb = null!, chkAuto = null!, chkClustered = null!;
    NumericUpDown nudN = null!, nudDepth = null!;
    Panel pnlBig = null!;
    TextBox txtStats = null!;
    Label lblClipper = null!, lblPreset = null!;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1 };
    List<Algo> algoList = new();
    bool updating;

    bool Convex => cbClipper.SelectedIndex == 1 && mode != Mode.BigData;

    static readonly string[] AlgoNames =
    {
        "Сазерленд–Коэн (явное задание прямой)", "Лианг–Барски (параметрический)", "Средней точки", "Сайрус–Бек (выпуклый многоугольник)"
    };

    public MainForm()
    {
        Text = "Лабораторная работа 5 — Алгоритмы отсечения отрезков и многоугольников";
        ClientSize = new Size(1340, 820);
        MinimumSize = new Size(900, 600);
        Font = new Font("Segoe UI", 9);

        canvas.Dock = DockStyle.Fill; canvas.BackColor = Color.White;
        side.Dock = DockStyle.Right; side.Width = 350; side.FlowDirection = FlowDirection.TopDown;
        side.WrapContents = false; side.AutoScroll = true; side.Padding = new Padding(8);
        Controls.Add(canvas);
        Controls.Add(side);
        BuildSidePanel();

        canvas.Paint += OnCanvasPaint;
        canvas.MouseDown += OnMouseDown;
        canvas.MouseMove += OnMouseMove;
        canvas.MouseUp += (_, _) => { dragKind = HKind.None; panning = false; };
        canvas.MouseWheel += OnWheel;
        canvas.MouseEnter += (_, _) => canvas.Focus();
        canvas.Resize += (_, _) => { baseDirty = true; };
        timer.Tick += (_, _) => AnimateWindow();

        clipPoly = DefaultConvex(win);
        LoadDemoSegments();
        FitView();
        FillAlgoAndPresets();
        Recompute();
    }

    Label Lbl(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(0, 8, 0, 2) };
    ComboBox Combo(params string[] items)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 322 };
        c.Items.AddRange(items); if (items.Length > 0) c.SelectedIndex = 0; return c;
    }
    Button Btn(string t, EventHandler h) { var b = new Button { Text = t, Width = 322, Height = 28 }; b.Click += h; return b; }
    CheckBox Chk(string t, bool v, EventHandler? h = null)
    {
        var c = new CheckBox { Text = t, Checked = v, AutoSize = true, Margin = new Padding(0, 3, 0, 3) };
        if (h != null) c.CheckedChanged += h; return c;
    }

    void BuildSidePanel()
    {
        side.Controls.Add(Lbl("Режим"));
        cbMode = Combo("Отрезки (часть 1)", "Многоугольники (часть 2)", "Большие данные (500 000 отрезков)");
        cbMode.SelectedIndexChanged += (_, _) => SwitchMode((Mode)cbMode.SelectedIndex);
        side.Controls.Add(cbMode);

        lblClipper = Lbl("Отсекатель");
        side.Controls.Add(lblClipper);
        cbClipper = Combo("Прямоугольное окно", "Выпуклый многоугольник");
        cbClipper.SelectedIndexChanged += (_, _) => { if (updating) return; FillAlgoAndPresets(); if (cbClipper.SelectedIndex == 1) clipPoly = DefaultConvex(win); Recompute(); };
        side.Controls.Add(cbClipper);

        side.Controls.Add(Lbl("Алгоритм"));
        cbAlgo = Combo();
        cbAlgo.SelectedIndexChanged += (_, _) => { if (!updating) { baseDirty = true; Recompute(); } };
        side.Controls.Add(cbAlgo);

        lblPreset = Lbl("Примеры и вырожденные случаи");
        side.Controls.Add(lblPreset);
        cbPreset = Combo();
        cbPreset.SelectedIndexChanged += (_, _) => { if (!updating) ApplyPreset(); };
        side.Controls.Add(cbPreset);

        chkSnap = Chk("Привязка к сетке 0.5 при перетаскивании", false);
        side.Controls.Add(chkSnap);

        side.Controls.Add(Btn("Открыть файл…", (_, _) => OpenFile()));
        side.Controls.Add(Btn("Сохранить сцену…", (_, _) => SaveFile()));
        side.Controls.Add(Btn("Очистить", (_, _) => { segs.Clear(); rings.Clear(); Recompute(); }));
        side.Controls.Add(Btn("Показать всё (масштаб)", (_, _) => { FitView(); canvas.Invalidate(); }));
        side.Controls.Add(Btn("Таблица тест-кейсов…", (_, _) => { using var f = new TestsForm(); f.ShowDialog(this); }));

        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Width = 330, Margin = new Padding(0, 6, 0, 0) };
        flow.Controls.Add(Lbl("Число отрезков N"));
        nudN = new NumericUpDown { Minimum = 1000, Maximum = 3_000_000, Value = 500_000, Increment = 50_000, Width = 322, ThousandsSeparator = true };
        flow.Controls.Add(nudN);
        flow.Controls.Add(Lbl("Макс. глубина квадродерева"));
        nudDepth = new NumericUpDown { Minimum = 1, Maximum = 20, Value = 10, Width = 322 };
        flow.Controls.Add(nudDepth);
        chkClustered = Chk("Кластеры (неравномерная плотность)", false); flow.Controls.Add(chkClustered);
        chkTree = Chk("Использовать квадродерево", true, (_, _) => canvas.Invalidate()); flow.Controls.Add(chkTree);
        chkAabb = Chk("AABB-фильтр на битовых масках", true, (_, _) => canvas.Invalidate()); flow.Controls.Add(chkAabb);
        chkAuto = Chk("Окно движется само (анимация)", false, (_, _) => { timer.Enabled = chkAuto.Checked; animWatch.Restart(); }); flow.Controls.Add(chkAuto);
        flow.Controls.Add(Btn("Сгенерировать данные и построить дерево", (_, _) => GenerateBig()));
        flow.Controls.Add(Btn("Сравнить с полным перебором", (_, _) => CompareBig()));
        flow.Controls.Add(Btn("Бенчмарк и отчёт с графиками…", (_, _) => RunBenchmark()));
        pnlBig = new Panel { AutoSize = true, Width = 330, Visible = false };
        pnlBig.Controls.Add(flow);
        side.Controls.Add(pnlBig);

        side.Controls.Add(Lbl("Статистика"));
        txtStats = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 322, Height = 330,
            Font = new Font("Consolas", 8.5f), WordWrap = false, BackColor = Color.White
        };
        side.Controls.Add(txtStats);
    }

    void FillAlgoAndPresets()
    {
        updating = true;
        algoList.Clear();
        cbAlgo.Items.Clear();
        if (mode == Mode.Polygons) cbAlgo.Items.Add("Уайлер–Атертон (вогнутые, дыры, самопересечения)");
        else if (Convex) algoList.Add(Algo.CyrusBeck);
        else if (mode == Mode.BigData) { algoList.AddRange(new[] { Algo.CohenSutherland, Algo.LiangBarsky, Algo.Midpoint }); }
        else algoList.AddRange(new[] { Algo.CohenSutherland, Algo.LiangBarsky, Algo.Midpoint, Algo.CyrusBeck });
        foreach (var a in algoList) cbAlgo.Items.Add(AlgoNames[(int)a]);
        if (cbAlgo.Items.Count > 0) cbAlgo.SelectedIndex = 0;
        cbAlgo.Enabled = cbAlgo.Items.Count > 1;

        cbPreset.Items.Clear();
        cbPreset.Items.Add("— выбрать пример —");
        if (mode == Mode.Segments)
        {
            cbPreset.Items.Add("Общий пример (разные положения)");
            cbPreset.Items.Add("Все вырожденные случаи (таблица тестов)");
        }
        else if (mode == Mode.Polygons)
            foreach (var c in TestSuite.PolyCases()) cbPreset.Items.Add($"{c.Marker} {c.Name}");
        cbPreset.SelectedIndex = 0;
        cbPreset.Visible = lblPreset.Visible = mode != Mode.BigData;
        updating = false;
    }


    void SwitchMode(Mode m)
    {
        if (mode == Mode.BigData) winBig = win; else winSmall = win;
        mode = m;
        updating = true;
        cbClipper.Visible = lblClipper.Visible = m != Mode.BigData;
        if (m == Mode.BigData) cbClipper.SelectedIndex = 0;
        updating = false;
        pnlBig.Visible = m == Mode.BigData;
        timer.Enabled = m == Mode.BigData && chkAuto.Checked;
        FillAlgoAndPresets();
        if (m == Mode.BigData)
        {
            win = winBig;
            if (store == null) GenerateBig();
            FitBig();
        }
        else
        {
            win = winSmall;
            if (m == Mode.Polygons && rings.Count == 0) LoadPolyPreset(0);
            FitView();
        }
        Recompute();
    }

    void FitBig()
    {
        scale = Math.Min(canvas.Width, canvas.Height) / 1060.0; ox = (canvas.Width - 1000 * scale) / 2; oy = canvas.Height - (canvas.Height - 1000 * scale) / 2;
        baseDirty = true;
    }

    static List<Vec2> DefaultConvex(ClipRect w)
    {
        double cx = (w.XMin + w.XMax) / 2, cy = (w.YMin + w.YMax) / 2, rx = w.Width / 2, ry = w.Height / 2;
        var l = new List<Vec2>();
        for (int i = 0; i < 6; i++)
        {
            double a = Math.PI / 3 * i + Math.PI / 6;
            l.Add(new Vec2(cx + rx * 1.1 * Math.Cos(a), cy + ry * 1.1 * Math.Sin(a)));
        }
        return l;
    }

    void LoadDemoSegments()
    {
        segs.Clear();
        segs.AddRange(new[]
        {
            new Seg(-2, 3, 12, 6), new Seg(3, 4, 7, 6), new Seg(-3, 9, 5, 12), new Seg(5, -2, 8, 11),
            new Seg(-1, 9, 4, 1), new Seg(9, 1, 14, 5), new Seg(0, 0, 0, 0)
        });
        win = new ClipRect(2, 2, 10, 8); winSmall = win;
    }

    void ApplyPreset()
    {
        int i = cbPreset.SelectedIndex;
        if (i <= 0) return;
        if (mode == Mode.Segments)
        {
            segs.Clear();
            if (i == 1) LoadDemoSegments();
            else { segs.AddRange(TestSuite.SegCases().Select(c => c.S)); win = TestSuite.Win10; }
            winSmall = win;
        }
        else if (mode == Mode.Polygons) LoadPolyPreset(i - 1);
        if (Convex) clipPoly = DefaultConvex(win);
        FitView(); Recompute();
    }

    void LoadPolyPreset(int caseIndex)
    {
        var cases = TestSuite.PolyCases();
        var c = cases[Math.Clamp(caseIndex, 0, cases.Count - 1)];
        rings.Clear();
        foreach (var r in c.Subject) rings.Add(new List<Vec2>(r));
        win = c.W; winSmall = win;
    }

    void OpenFile()
    {
        using var d = new OpenFileDialog { Filter = "Текстовые файлы|*.txt|Все файлы|*.*" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            string text = File.ReadAllText(d.FileName);
            bool poly = SceneIO.LooksLikePolygonFile(text);
            List<List<Vec2>> fRings = new(); List<Seg> fSegs = new(); ClipRect? fWin = null;
            if (poly) { var (r, w) = SceneIO.ReadPolygons(d.FileName); fRings = r; fWin = w; }
            else { var (sg, w) = SceneIO.ReadSegments(d.FileName); fSegs = sg; fWin = w; }
            cbMode.SelectedIndex = poly ? 1 : 0;           
            if (poly) { rings.Clear(); rings.AddRange(fRings); } else { segs.Clear(); segs.AddRange(fSegs); }
            if (fWin != null) win = fWin.Value;
            winSmall = win;
            if (Convex) clipPoly = DefaultConvex(win);
            FitView(); Recompute();
        }
        catch (Exception ex) { MessageBox.Show(this, "Не удалось прочитать файл:\n" + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    void SaveFile()
    {
        using var d = new SaveFileDialog { Filter = "Текстовые файлы|*.txt", FileName = mode == Mode.Polygons ? "polygons.txt" : "segments.txt" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (mode == Mode.Polygons) SceneIO.WritePolygons(d.FileName, rings, win);
        else SceneIO.WriteSegments(d.FileName, segs, win);
    }


    void Recompute()
    {
        switch (mode)
        {
            case Mode.Segments: RecomputeSegments(); break;
            case Mode.Polygons: RecomputePolygons(); break;
            default: break;
        }
        UpdateStats();
        canvas.Invalidate();
    }

    ConvexClipper CurrentConvex() => new(Convex ? clipPoly : win.ToPolygon().ToList());

    void RecomputeSegments()
    {
        vis.Clear();
        var sb = new StringBuilder();
        Algo selected = algoList.Count > 0 ? algoList[Math.Max(0, cbAlgo.SelectedIndex)] : Algo.CohenSutherland;
        var cc = Convex && ConvexClipper.IsConvex(clipPoly) ? CurrentConvex() : new ConvexClipper(win.ToPolygon());
        var set = Convex ? new[] { Algo.CyrusBeck } : new[] { Algo.CohenSutherland, Algo.LiangBarsky, Algo.Midpoint, Algo.CyrusBeck };

        sb.AppendLine("Алгоритм        ×      ÷      ±     /2  вид.");
        foreach (var a in set)
        {
            var ops = new Ops(); int cnt = 0;
            var fn = SegClip.Get(a);
            foreach (var s in segs)
            {
                Seg r;
                bool ok = a == Algo.CyrusBeck ? SegClip.CyrusBeck(s, cc, ops, out r) : fn(s, win, ops, out r);
                if (ok) { cnt++; if (a == selected) vis.Add(r); }
            }
            string nm = a switch { Algo.CohenSutherland => "Сазерл.–Коэн", Algo.LiangBarsky => "Лианг–Барски", Algo.Midpoint => "Ср. точка", _ => "Сайрус–Бек" };
            sb.AppendLine($"{(a == selected ? "►" : " ")}{nm,-13}{ops.Mul,5}{ops.Div,7}{ops.Add,7}{ops.Half,7}{cnt,5}");
        }
        sb.AppendLine();
        sb.AppendLine($"Отрезков: {segs.Count}, видимых: {vis.Count}");
        sb.AppendLine($"ε = {G.Eps:0e+0} (все сравнения с допуском)");
        sb.AppendLine($"Окно: [{win.XMin:0.###}; {win.YMin:0.###}]–[{win.XMax:0.###}; {win.YMax:0.###}]");
        if (Convex && !ConvexClipper.IsConvex(clipPoly)) sb.AppendLine("⚠ Многоугольник-отсекатель невыпуклый — использовано окно.");
        sb.AppendLine();
        sb.AppendLine("Структурный (С–К) vs параметрический (Л–Б):");
        sb.AppendLine("сравните столбцы × и ÷ выше (подробно —");
        sb.AppendLine("в бенчмарке на 200 000 отрезках).");
        statsText = sb.ToString();
    }

    IList<Vec2> ClipPolygonVertices() => Convex && ConvexClipper.IsConvex(clipPoly) ? clipPoly : win.ToPolygon();

    void RecomputePolygons()
    {
        var sw = Stopwatch.StartNew();
        resRings = PolygonClipper.Clip(rings, ClipPolygonVertices(), out var st);
        sw.Stop();
        var sb = new StringBuilder();
        sb.AppendLine("Алгоритм Уайлера–Атертона");
        sb.AppendLine($"Контуров субъекта: {rings.Count(r => r.Count >= 3)}");
        sb.AppendLine($"Пересечений с отсекателем: {st.Intersections}");
        sb.AppendLine($"Контуров в результате: {resRings.Count}");
        sb.AppendLine($"  внешних (против ч.с.): {resRings.Count(r => PolygonClipper.SignedArea(r) > 0)}");
        sb.AppendLine($"  дыр (по ч.с.): {resRings.Count(r => PolygonClipper.SignedArea(r) < 0)}");
        sb.AppendLine($"Площадь результата: {PolygonClipper.TotalArea(resRings):0.######}");
        sb.AppendLine($"Время: {sw.Elapsed.TotalMilliseconds:0.000} мс");
        sb.AppendLine();
        sb.AppendLine("Правило заливки — even-odd.");
        sb.AppendLine("Самопересечения раскладываются на простые");
        sb.AppendLine("контуры, вырожденные касания устраняются");
        sb.AppendLine("микросдвигом субъекта (~2e-6) с возвратом.");
        if (Convex && !ConvexClipper.IsConvex(clipPoly)) sb.AppendLine("⚠ Отсекатель невыпуклый — использовано окно.");
        statsText = sb.ToString();
    }

    void UpdateStats()
    {
        if (mode == Mode.BigData) return;
        txtStats.Text = statsText.Replace("\n", "\r\n").Replace("\r\r\n", "\r\n");
    }


    void GenerateBig()
    {
        Cursor = Cursors.WaitCursor;
        try
        {
            int n = (int)nudN.Value;
            var sw = Stopwatch.StartNew();
            store = DataGen.Random(n, 12345, 1000, 6, chkClustered.Checked);
            double gen = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            tree = new QuadTree(store, (int)nudDepth.Value);
            buildMs = sw.Elapsed.TotalMilliseconds;
            baseDirty = true;
            txtStats.Text = $"Сгенерировано {n:N0} отрезков за {gen:0} мс\r\nДерево: глубина ≤{tree.MaxDepth} (факт. {tree.ActualDepth}), узлов {tree.NodeCount:N0}, построение {buildMs:0} мс";
        }
        finally { Cursor = Cursors.Default; }
        canvas.Invalidate();
    }

    void CompareBig()
    {
        if (store == null || tree == null) return;
        Cursor = Cursors.WaitCursor;
        var a = algoList[Math.Max(0, cbAlgo.SelectedIndex)];
        string r = Benchmark.QuickCompare(store, tree, win, SegClip.Get(a));
        Cursor = Cursors.Default;
        txtStats.Text = r.Replace("\n", "\r\n").Replace("\r\r\n", "\r\n");
    }

    void RunBenchmark()
    {
        bool wasAuto = chkAuto.Checked; timer.Enabled = false;
        var dlg = new Form
        {
            Text = "Бенчмарк…", Size = new Size(460, 130), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, ControlBox = false
        };
        var lbl = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Text = "Запуск…" };
        dlg.Controls.Add(lbl);
        BenchData? data = null; Exception? err = null;
        dlg.Shown += async (_, _) =>
        {
            try { data = await Task.Run(() => Benchmark.Run(m => dlg.BeginInvoke(new Action(() => lbl.Text = m)))); }
            catch (Exception ex) { err = ex; }
            dlg.Close();
        };
        dlg.ShowDialog(this);
        timer.Enabled = wasAuto && mode == Mode.BigData;
        if (err != null) { MessageBox.Show(this, err.Message, "Ошибка бенчмарка"); return; }
        if (data == null) return;
        string dir = Environment.CurrentDirectory;
        try
        {
            File.WriteAllText(Path.Combine(dir, "benchmark_depth.csv"), data.CsvDepth);
            File.WriteAllText(Path.Combine(dir, "benchmark_density.csv"), data.CsvDensity);
            File.WriteAllText(Path.Combine(dir, "benchmark_report.txt"), data.Report);
        }
        catch { /* каталог может быть недоступен для записи */ }
        using var f = new BenchmarkForm(data, dir);
        f.ShowDialog(this);
    }

    void AnimateWindow()
    {
        if (mode != Mode.BigData) return;
        double t = animWatch.Elapsed.TotalSeconds;
        double w = win.Width, h = win.Height;
        double cx = 500 + (500 - w / 2 - 20) * Math.Sin(t * 0.7);
        double cy = 500 + (500 - h / 2 - 20) * Math.Sin(t * 1.1 + 1);
        win = new ClipRect(cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2);
        canvas.Invalidate();
    }

    PointF W2S(double x, double y) => new((float)(ox + x * scale), (float)(oy - y * scale));
    PointF W2S(Vec2 p) => W2S(p.X, p.Y);
    Vec2 S2W(Point p) => new((p.X - ox) / scale, (oy - p.Y) / scale);

    Vec2 Snap(Vec2 p) => chkSnap.Checked ? new Vec2(Math.Round(p.X * 2) / 2, Math.Round(p.Y * 2) / 2) : p;

    void FitView()
    {
        if (mode == Mode.BigData) { FitBig(); return; }
        double x0 = win.XMin, y0 = win.YMin, x1 = win.XMax, y1 = win.YMax;
        void Ext(Vec2 p) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); }
        if (mode == Mode.Segments) foreach (var s in segs) { Ext(s.A); Ext(s.B); }
        else foreach (var r in rings) foreach (var p in r) Ext(p);
        x0 = Math.Min(x0, 0); y0 = Math.Min(y0, 0);
        double padX = Math.Max((x1 - x0) * 0.12, 1), padY = Math.Max((y1 - y0) * 0.12, 1);
        x0 -= padX; x1 += padX; y0 -= padY; y1 += padY;
        int w = Math.Max(canvas.Width, 200), h = Math.Max(canvas.Height, 200);
        scale = Math.Min(w / (x1 - x0), h / (y1 - y0));
        ox = (w - (x1 - x0) * scale) / 2 - x0 * scale;
        oy = h - (h - (y1 - y0) * scale) / 2 + y0 * scale;
        baseDirty = true;
    }


    (HKind k, int a, int b) Hit(Point m)
    {
        const double R2 = 10 * 10;
        double D2(PointF p) => (p.X - m.X) * (p.X - m.X) + (p.Y - m.Y) * (p.Y - m.Y);
        if (mode == Mode.Segments)
            for (int i = 0; i < segs.Count; i++)
            {
                if (D2(W2S(segs[i].A)) <= R2) return (HKind.SegEnd, i, 0);
                if (D2(W2S(segs[i].B)) <= R2) return (HKind.SegEnd, i, 1);
            }
        if (mode == Mode.Polygons)
            for (int r = 0; r < rings.Count; r++)
                for (int v = 0; v < rings[r].Count; v++)
                    if (D2(W2S(rings[r][v])) <= R2) return (HKind.RingV, r, v);
        if (Convex)
        {
            for (int i = 0; i < clipPoly.Count; i++) if (D2(W2S(clipPoly[i])) <= R2) return (HKind.ClipV, i, 0);
            var cc = new List<Vec2>(clipPoly); if (PolygonClipper.SignedArea(cc) < 0) cc.Reverse();
            if (ConvexClipper.Contains(cc, S2W(m))) return (HKind.ClipBody, 0, 0);
            return (HKind.None, 0, 0);
        }
        var c = win.ToPolygon();
        for (int i = 0; i < 4; i++) if (D2(W2S(c[i])) <= R2) return (HKind.WinCorner, i, 0);
        var wp = S2W(m); double tol = 7 / scale;
        bool inX = wp.X >= win.XMin - tol && wp.X <= win.XMax + tol, inY = wp.Y >= win.YMin - tol && wp.Y <= win.YMax + tol;
        if (inY && Math.Abs(wp.X - win.XMin) <= tol) return (HKind.WinEdge, 0, 0);
        if (inY && Math.Abs(wp.X - win.XMax) <= tol) return (HKind.WinEdge, 1, 0);
        if (inX && Math.Abs(wp.Y - win.YMin) <= tol) return (HKind.WinEdge, 2, 0);
        if (inX && Math.Abs(wp.Y - win.YMax) <= tol) return (HKind.WinEdge, 3, 0);
        if (wp.X > win.XMin && wp.X < win.XMax && wp.Y > win.YMin && wp.Y < win.YMax) return (HKind.WinBody, 0, 0);
        return (HKind.None, 0, 0);
    }

    void OnMouseDown(object? s, MouseEventArgs e)
    {
        canvas.Focus();
        lastMouse = e.Location;
        var (k, a, b) = Hit(e.Location);
        if (e.Button == MouseButtons.Right)
        {
            if (k == HKind.SegEnd) { segs.RemoveAt(a); Recompute(); }
            else if (k == HKind.RingV) { rings[a].RemoveAt(b); if (rings[a].Count == 0) rings.RemoveAt(a); Recompute(); }
            else panning = true;
            return;
        }
        if (e.Button != MouseButtons.Left) return;

        if (ModifierKeys.HasFlag(Keys.Shift) && k == HKind.None || (ModifierKeys.HasFlag(Keys.Shift) && (k == HKind.WinBody || k == HKind.ClipBody)))
        {
            var p = Snap(S2W(e.Location));
            if (mode == Mode.Segments) { segs.Add(new Seg(p, p)); dragKind = HKind.SegEnd; dragA = segs.Count - 1; dragB = 1; }
            else if (mode == Mode.Polygons)
            {
                if (rings.Count == 0) rings.Add(new List<Vec2>());
                rings[^1].Add(p); dragKind = HKind.RingV; dragA = rings.Count - 1; dragB = rings[^1].Count - 1;
            }
            Recompute(); return;
        }
        if (k == HKind.None) { panning = true; return; }
        dragKind = k; dragA = a; dragB = b;
        dragStartWorld = S2W(e.Location); dragStartWin = win; dragStartPoly = new List<Vec2>(clipPoly);
    }

    void OnMouseMove(object? s, MouseEventArgs e)
    {
        if (panning)
        {
            ox += e.X - lastMouse.X; oy += e.Y - lastMouse.Y; lastMouse = e.Location; baseDirty = true;
            canvas.Invalidate(); return;
        }
        if (dragKind == HKind.None)
        {
            var (k, ha, _) = Hit(e.Location);
            canvas.Cursor = k switch
            {
                HKind.SegEnd or HKind.RingV or HKind.ClipV or HKind.WinCorner => Cursors.Cross,
                HKind.WinEdge => (ha == 0 || ha == 1) ? Cursors.SizeWE : Cursors.SizeNS,
                HKind.WinBody or HKind.ClipBody => Cursors.SizeAll,
                _ => Cursors.Default
            };
            return;
        }
        var p = Snap(S2W(e.Location));
        switch (dragKind)
        {
            case HKind.SegEnd:
                var sg = segs[dragA]; segs[dragA] = dragB == 0 ? new Seg(p, sg.B) : new Seg(sg.A, p); break;
            case HKind.RingV: rings[dragA][dragB] = p; break;
            case HKind.ClipV: clipPoly[dragA] = p; break;
            case HKind.WinCorner:
                var oc = dragStartWin.ToPolygon()[(dragA + 2) % 4];
                win = new ClipRect(oc.X, oc.Y, p.X, p.Y); break;
            case HKind.WinEdge:
                var w0 = dragStartWin;
                win = dragA switch
                {
                    0 => new ClipRect(p.X, w0.YMin, w0.XMax, w0.YMax),
                    1 => new ClipRect(w0.XMin, w0.YMin, p.X, w0.YMax),
                    2 => new ClipRect(w0.XMin, p.Y, w0.XMax, w0.YMax),
                    _ => new ClipRect(w0.XMin, w0.YMin, w0.XMax, p.Y)
                };
                break;
            case HKind.WinBody:
            {
                var d = S2W(e.Location) - dragStartWorld;
                double dx = d.X, dy = d.Y;
                if (chkSnap.Checked) { dx = Math.Round((dragStartWin.XMin + dx) * 2) / 2 - dragStartWin.XMin; dy = Math.Round((dragStartWin.YMin + dy) * 2) / 2 - dragStartWin.YMin; }
                win = new ClipRect(dragStartWin.XMin + dx, dragStartWin.YMin + dy, dragStartWin.XMax + dx, dragStartWin.YMax + dy);
                break;
            }
            case HKind.ClipBody:
            {
                var d = S2W(e.Location) - dragStartWorld;
                for (int i = 0; i < clipPoly.Count; i++) clipPoly[i] = dragStartPoly[i] + d;
                break;
            }
        }
        if (mode == Mode.BigData) { canvas.Invalidate(); return; }
        Recompute();
    }

    void OnWheel(object? s, MouseEventArgs e)
    {
        double f = e.Delta > 0 ? 1.15 : 1 / 1.15;
        var before = S2W(e.Location);
        scale = Math.Clamp(scale * f, 1e-3, 1e7);
        ox = e.X - before.X * scale; oy = e.Y + before.Y * scale;
        baseDirty = true;
        canvas.Invalidate();
    }


    static double NiceStep(double raw)
    {
        double p = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        foreach (double m in new[] { 1.0, 2.0, 5.0, 10.0 }) if (m * p >= raw) return m * p;
        return 10 * p;
    }

    void DrawGrid(Graphics g, int w, int h)
    {
        double step = NiceStep(48 / scale);
        double xa = (0 - ox) / scale, xb = (w - ox) / scale, yb = (oy - 0) / scale, ya = (oy - h) / scale;
        using var thin = new Pen(Color.FromArgb(232, 232, 232));
        using var axis = new Pen(Color.Black, 1.6f);
        using var f = new Font("Segoe UI", 8);
        var tb = Brushes.DimGray;
        double xs = Math.Floor(xa / step) * step;
        for (double x = xs; x <= xb + step; x += step)
        {
            float px = W2S(x, 0).X;
            g.DrawLine(Math.Abs(x) < step * 1e-6 ? axis : thin, px, 0, px, h);
            if (Math.Abs(x) > step * 1e-6)
                g.DrawString(x.ToString("0.###", CultureInfo.InvariantCulture), f, tb, px + 2, Math.Clamp(W2S(0, 0).Y + 2, 0, h - 14));
        }
        double ys = Math.Floor(ya / step) * step;
        for (double y = ys; y <= yb + step; y += step)
        {
            float py = W2S(0, y).Y;
            g.DrawLine(Math.Abs(y) < step * 1e-6 ? axis : thin, 0, py, w, py);
            if (Math.Abs(y) > step * 1e-6)
                g.DrawString(y.ToString("0.###", CultureInfo.InvariantCulture), f, tb, Math.Clamp(W2S(0, 0).X + 3, 0, w - 40), py - 14);
        }
        var o = W2S(0, 0);
        g.DrawString("0", f, tb, o.X + 3, o.Y + 2);
        g.DrawString("X", new Font("Segoe UI", 10, FontStyle.Bold), Brushes.Black, w - 18, Math.Clamp(o.Y - 20, 0, h - 20));
        g.DrawString("Y", new Font("Segoe UI", 10, FontStyle.Bold), Brushes.Black, Math.Clamp(o.X + 6, 0, w - 18), 2);
    }

    static GraphicsPath RingsPath(IEnumerable<PointF[]> rs)
    {
        var path = new GraphicsPath(FillMode.Alternate);
        foreach (var r in rs) if (r.Length >= 3) path.AddPolygon(r);
        return path;
    }

    void OnCanvasPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        if (mode == Mode.BigData) { PaintBig(g); return; }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int w = canvas.Width, h = canvas.Height;
        DrawGrid(g, w, h);


        PointF[] clipPts = (Convex ? clipPoly.ToArray() : win.ToPolygon()).Select(p => W2S(p)).ToArray();
        using (var fill = new SolidBrush(Color.FromArgb(38, 255, 140, 0)))
        using (var pen = new Pen(Color.FromArgb(255, 140, 0), 2.5f))
        {
            g.FillPolygon(fill, clipPts); g.DrawPolygon(pen, clipPts);
        }

        using var pOrig = new Pen(Color.SteelBlue, 1.6f);               
        using var pRes = new Pen(Color.FromArgb(0, 170, 0), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };   
        using var hb = new SolidBrush(Color.FromArgb(40, 70, 130));

        if (mode == Mode.Segments)
        {
            foreach (var s in segs) g.DrawLine(pOrig, W2S(s.A), W2S(s.B));
            foreach (var s in vis)
            {
                var a = W2S(s.A); var b = W2S(s.B);
                if (Math.Abs(a.X - b.X) < 0.5f && Math.Abs(a.Y - b.Y) < 0.5f) g.FillEllipse(Brushes.Green, a.X - 4, a.Y - 4, 8, 8);
                else g.DrawLine(pRes, a, b);
            }
            foreach (var s in segs) foreach (var p in new[] { s.A, s.B }) { var q = W2S(p); g.FillEllipse(hb, q.X - 3.5f, q.Y - 3.5f, 7, 7); }
        }
        else
        {
            var rp = rings.Where(ring => ring.Count >= 3).Select(ring => ring.Select(pt => W2S(pt)).ToArray()).ToList();
            using (var path = RingsPath(rp))
            using (var fb = new SolidBrush(Color.FromArgb(55, 70, 130, 180)))
            {
                g.FillPath(fb, path); g.DrawPath(pOrig, path);
            }
            foreach (var part in rings.Where(ring => ring.Count == 2))                
                g.DrawLine(pOrig, W2S(part[0]), W2S(part[1]));
            var resP = resRings.Select(ring => ring.Select(pt => W2S(pt)).ToArray()).ToList();
            using (var path = RingsPath(resP))
            using (var fb = new SolidBrush(Color.FromArgb(120, 0, 190, 0)))
            using (var op = new Pen(Color.FromArgb(0, 120, 0), 3f))
            {
                g.FillPath(fb, path); g.DrawPath(op, path);
            }
            foreach (var r in rings) foreach (var p in r) { var q = W2S(p); g.FillEllipse(hb, q.X - 3.5f, q.Y - 3.5f, 7, 7); }
        }


        foreach (var q in clipPts) g.FillRectangle(Brushes.DarkOrange, q.X - 4, q.Y - 4, 8, 8);


        using var lf = new Font("Segoe UI", 8.5f);
        g.DrawString("■ окно/отсекатель   ", lf, Brushes.DarkOrange, 8, 6);
        g.DrawString("■ исходные", lf, Brushes.SteelBlue, 130, 6);
        g.DrawString("■ видимые части", lf, Brushes.Green, 205, 6);
        g.DrawString("ЛКМ — тянуть вершины/окно/рёбра • Shift+ЛКМ — добавить • ПКМ по точке — удалить • ПКМ/фон — сдвиг • колесо — масштаб",
            lf, Brushes.Gray, 8, canvas.Height - 18);
    }


    void EnsureBase(int w, int h)
    {
        if (!baseDirty && baseKey == (scale, ox, oy, w, h) && baseBuf != null) return;
        baseKey = (scale, ox, oy, w, h); baseDirty = false;
        using var bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bm)) { g.Clear(Color.White); g.SmoothingMode = SmoothingMode.None; DrawGrid(g, w, h); }
        baseBuf = new int[w * h]; frameBuf = new int[w * h];
        var bd = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        Marshal.Copy(bd.Scan0, baseBuf, 0, w * h); bm.UnlockBits(bd);
        if (store != null)
        {
            int col = unchecked((int)0xFFA8B8D0);
            for (int i = 0; i < store.Count; i++)
                Raster.Line(baseBuf, w, h, ox + store.X1[i] * scale, oy - store.Y1[i] * scale, ox + store.X2[i] * scale, oy - store.Y2[i] * scale, col);
        }
        frameBmp?.Dispose(); frameBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
    }

    void PaintBig(Graphics g)
    {
        int w = canvas.Width, h = canvas.Height;
        if (w < 4 || h < 4) return;
        if (store == null || tree == null) { g.DrawString("Нажмите «Сгенерировать данные…»", Font, Brushes.Gray, 20, 20); return; }
        EnsureBase(w, h);

        var algo = algoList[Math.Max(0, cbAlgo.SelectedIndex)];
        var c = bigCtx;
        c.W = win; c.Fn = SegClip.Get(algo); c.UseAabb = chkAabb.Checked;
        c.Out.Clear(); c.St.Reset(); c.Ops.Reset();
        long t0 = Stopwatch.GetTimestamp();
        if (chkTree.Checked) tree.Query(c); else Brute.Query(store, c);
        lastQueryMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

        Array.Copy(baseBuf!, frameBuf!, baseBuf!.Length);
        int red = unchecked((int)0xFFD01818);
        foreach (var s in c.Out)
            Raster.Line(frameBuf!, w, h, ox + s.A.X * scale, oy - s.A.Y * scale, ox + s.B.X * scale, oy - s.B.Y * scale, red);
        var bd = frameBmp!.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        Marshal.Copy(frameBuf!, 0, bd.Scan0, w * h); frameBmp.UnlockBits(bd);
        g.DrawImageUnscaled(frameBmp, 0, 0);

        var pts = win.ToPolygon().Select(p => W2S(p)).ToArray();
        using (var pen = new Pen(Color.FromArgb(255, 140, 0), 2.5f)) g.DrawPolygon(pen, pts);

        frames++;
        if (fpsWatch.ElapsedMilliseconds >= 500) { fps = frames * 1000.0 / fpsWatch.ElapsedMilliseconds; frames = 0; fpsWatch.Restart(); }
        using var f = new Font("Consolas", 10, FontStyle.Bold);
        using (var bg = new SolidBrush(Color.FromArgb(200, 255, 255, 255))) g.FillRectangle(bg, 6, 4, 330, 22);
        g.DrawString($"FPS {fps,5:0.0}   запрос {lastQueryMs,6:0.000} мс   видимых {c.Out.Count:N0}", f, Brushes.Black, 8, 6);

        long now = Environment.TickCount64;
        if (now - lastStatsTick > 250)
        {
            lastStatsTick = now;
            var st = c.St;
            var sb = new StringBuilder();
            sb.AppendLine($"N = {store.Count:N0}  алгоритм: {algo}");
            sb.AppendLine(chkTree.Checked ? $"Квадродерево: глуб. ≤{tree.MaxDepth} (факт. {tree.ActualDepth})" : "Полный перебор O(N)");
            sb.AppendLine(chkTree.Checked ? $"  узлов {tree.NodeCount:N0}, построено за {buildMs:0} мс" : "");
            sb.AppendLine($"FPS: {fps:0.0}");
            sb.AppendLine($"Время запроса: {lastQueryMs:0.000} мс");
            sb.AppendLine();
            sb.AppendLine($"Посещено узлов:        {st.Nodes:N0}");
            sb.AppendLine($"Проверено отрезков:    {st.Items:N0}");
            sb.AppendLine($"  отбраковано AABB:    {st.RejectAabb:N0}");
            sb.AppendLine($"  принято целиком:     {st.AcceptWhole:N0}");
            sb.AppendLine($"  отсечено алгоритмом: {st.Clipped:N0}");
            sb.AppendLine($"Видимых отрезков:      {c.Out.Count:N0}");
            sb.AppendLine($"Операции (за кадр): {c.Ops}");
            txtStats.Text = sb.ToString().Replace("\n", "\r\n").Replace("\r\r\n", "\r\n");
        }
    }
}


static class Raster
{
    public static void Line(int[] buf, int w, int h, double x0, double y0, double x1, double y1, int color)
    {
        double dx = x1 - x0, dy = y1 - y0, t0 = 0, t1 = 1;
        if (!Clip(-dx, x0, ref t0, ref t1) || !Clip(dx, w - 1 - x0, ref t0, ref t1) ||
            !Clip(-dy, y0, ref t0, ref t1) || !Clip(dy, h - 1 - y0, ref t0, ref t1)) return;
        double ax = x0 + t0 * dx, ay = y0 + t0 * dy, bx = x0 + t1 * dx, by = y0 + t1 * dy;
        int n = (int)Math.Max(Math.Abs(bx - ax), Math.Abs(by - ay));
        if (n == 0) { buf[(int)(ay + 0.5) * w + (int)(ax + 0.5)] = color; return; }
        double sx = (bx - ax) / n, sy = (by - ay) / n;
        for (int i = 0; i <= n; i++)
        {
            int px = (int)(ax + 0.5), py = (int)(ay + 0.5);
            if ((uint)px < (uint)w && (uint)py < (uint)h) buf[py * w + px] = color;
            ax += sx; ay += sy;
        }
    }

    static bool Clip(double p, double q, ref double t0, ref double t1)
    {
        if (Math.Abs(p) < 1e-12) return q >= 0;
        double r = q / p;
        if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
        else { if (r < t0) return false; if (r < t1) t1 = r; }
        return true;
    }
}
