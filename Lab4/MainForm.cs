using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
namespace RasterLab4
{
    public class MainForm : Form
    {
        readonly VirtualGrid grid = new VirtualGrid(61, 41, 30, 20);   // x: -30..30, y: -20..20
        GridPainter painter;
        ComboBox cbAlg, cbArc;
        NumericUpDown nx1, ny1, nx2, ny2, nr, nb;
        TrackBar tbZoom;
        Label lblInfo, lblDesc, lblProg;
        ListView lv, lvBench;
        Chart chCount, chLen;
        Button btnBench;
        int clicks;

        static readonly string[] Desc = {
            "Пошаговый: k = Δy/Δx, b = y₁ − k·x₁; для каждого целого x считается y = kx + b и округляется. При |k| > 1 оси меняются.",
            "ЦДА: L = max(|Δx|,|Δy|); к вещественным x, y на каждом шаге добавляются Δx/L и Δy/L, закрашивается округлённая точка.",
            "Брезенхем: целочисленная ошибка err = Δx − Δy; шаг по x и/или y определяется знаком 2·err. Знаки sx, sy делают алгоритм обобщённым (8 октантов).",
            "Ву: дробная часть координаты ведомой оси даёт интенсивность двух соседних пикселей: 1 − f и f (прозрачность).",
            "Окружность: метод средней точки, d₀ = 1 − R; d<0: d += 2x+3, иначе d += 2(x−y)+5, y--. Один октант отражается в восемь.",
            "Питвей: целочисленный алгоритм средней точки для эллипса в двух областях; переменная решения умножена на 4. «Фрагмент» задаёт дугу." };

        public MainForm()
        {
            Text = "Лабораторная работа 4: базовые растровые алгоритмы";
            ClientSize = new Size(1150, 760);

            TabControl tabs = new TabControl { Dock = DockStyle.Fill };
            TabPage tpGrid = new TabPage("Сетка"), tpBench = new TabPage("Бенчмарк");
            tabs.TabPages.Add(tpGrid); tabs.TabPages.Add(tpBench);
            Controls.Add(tabs);                         // Fill добавляется первым

            // ---- левая панель параметров ----
            FlowLayoutPanel left = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 250, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(8), AutoScroll = true };
            Controls.Add(left);
            cbAlg = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            cbAlg.Items.AddRange(new object[] { "Пошаговый", "ЦДА", "Брезенхем (линия)", "Ву (сглаживание)", "Брезенхем (окружность)", "Питвей (эллипс/дуга)" });
            cbAlg.SelectedIndex = 1;
            nx1 = Num(-20); ny1 = Num(-8); nx2 = Num(24); ny2 = Num(13); nr = Num(12); nb = Num(8);
            cbArc = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            cbArc.Items.AddRange(new object[] { "Полный эллипс", "Дуга: I четверть", "Дуга: II четверть", "Дуга: III четверть", "Дуга: IV четверть" });
            cbArc.SelectedIndex = 0;
            tbZoom = new TrackBar { Minimum = 6, Maximum = 28, Value = 14, Width = 220, TickFrequency = 4 };
            Button go = new Button { Text = "Построить", Width = 220, Height = 30 };
            Add(left, "Алгоритм", cbAlg); Add(left, "Точка 1 / центр: x₁", nx1); Add(left, "y₁", ny1);
            Add(left, "Точка 2: x₂ (только линии)", nx2); Add(left, "y₂", ny2);
            Add(left, "R (окружность) / полуось a (эллипс)", nr); Add(left, "Полуось b (эллипс)", nb);
            Add(left, "Фрагмент эллипса", cbArc); Add(left, "Масштаб (px на ячейку)", tbZoom); left.Controls.Add(go);
            left.Controls.Add(new Label { Width = 220, Height = 90, Text = "Клик по сетке: 1-й клик — точка 1 (центр), 2-й — точка 2 (для окружности — радиус)." });

            // ---- вкладка «Сетка» ----
            painter = new GridPainter(grid) { Dock = DockStyle.Fill };
            tpGrid.Controls.Add(painter);
            lblInfo = new Label { Dock = DockStyle.Bottom, Height = 36, Text = "Целое (x, y) — центр ячейки; ячейка = [x−½, x+½] × [y−½, y+½]. Ось y направлена вверх." };
            lblDesc = new Label { Dock = DockStyle.Bottom, Height = 36 };
            lv = new ListView { Dock = DockStyle.Bottom, Height = 200, View = View.Details, FullRowSelect = true, GridLines = true };
            lv.Columns.Add("№", 50); lv.Columns.Add("Сопроводительные вычисления", 800);
            tpGrid.Controls.Add(lv); tpGrid.Controls.Add(lblDesc); tpGrid.Controls.Add(lblInfo);

            // ---- вкладка «Бенчмарк» ----
            TableLayoutPanel charts = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            chCount = MakeChart("Время от числа отрезков", "число отрезков");
            chLen = MakeChart("Время от длины отрезка (20 000 шт.)", "длина, пикс.");
            charts.Controls.Add(chCount, 0, 0); charts.Controls.Add(chLen, 1, 0);
            tpBench.Controls.Add(charts);
            Panel top = new Panel { Dock = DockStyle.Top, Height = 40 };
            btnBench = new Button { Text = "Запустить бенчмарк", Width = 180, Height = 28, Left = 8, Top = 6 };
            lblProg = new Label { Left = 200, Top = 12, Width = 700, Text = "100 000 случайных отрезков (все октанты) и 50 000 окружностей, растр 1024×1024, Stopwatch." };
            top.Controls.Add(btnBench); top.Controls.Add(lblProg);
            lvBench = new ListView { Dock = DockStyle.Bottom, Height = 150, View = View.Details, GridLines = true, FullRowSelect = true };
            lvBench.Columns.Add("Алгоритм", 260); lvBench.Columns.Add("100 000 отрезков, мс", 160); lvBench.Columns.Add("Относительно Брезенхема", 180);
            tpBench.Controls.Add(lvBench); tpBench.Controls.Add(top);

            // ---- события ----
            go.Click += delegate { RunOnce(); };
            cbAlg.SelectedIndexChanged += delegate { UpdateEnabled(); RunOnce(); };
            tbZoom.ValueChanged += delegate { painter.Zoom = tbZoom.Value; };
            painter.CellHover += (x, y) => lblInfo.Text = string.Format("Ячейка ({0}; {1}): интенсивность {2:F2}.  Целое (x, y) — центр ячейки, y вверх.", x, y, grid.Get(x, y));
            painter.CellClick += OnCellClick;
            btnBench.Click += delegate { RunBench(); };
            UpdateEnabled(); RunOnce();
        }

        static NumericUpDown Num(int v) { return new NumericUpDown { Minimum = -5000, Maximum = 5000, Value = v, Width = 220 }; }
        static void Add(FlowLayoutPanel p, string cap, Control c) { p.Controls.Add(new Label { Text = cap, Width = 220, Height = 18 }); p.Controls.Add(c); }

        bool IsLine { get { return cbAlg.SelectedIndex <= 3; } }
        void UpdateEnabled()
        {
            nx2.Enabled = ny2.Enabled = IsLine;
            nr.Enabled = !IsLine; nb.Enabled = cbArc.Enabled = cbAlg.SelectedIndex == 5;
        }

        void OnCellClick(int x, int y)
        {
            if (clicks % 2 == 0) { nx1.Value = x; ny1.Value = y; if (IsLine) { nx2.Value = x; ny2.Value = y; } }
            else if (IsLine) { nx2.Value = x; ny2.Value = y; }
            else nr.Value = Math.Max(1, (int)Math.Round(Math.Sqrt((x - (int)nx1.Value) * (x - (int)nx1.Value) + (y - (int)ny1.Value) * (y - (int)ny1.Value))));
            clicks++; RunOnce();
        }

        void RunOnce()
        {
            int x1 = (int)nx1.Value, y1 = (int)ny1.Value, x2 = (int)nx2.Value, y2 = (int)ny2.Value, r = Math.Max(1, (int)nr.Value), b = Math.Max(1, (int)nb.Value);
            int[] masks = { 15, 1, 2, 4, 8 };
            List<string> rows = new List<string>();
            Action<string> log = s => { if (rows.Count < 600) rows.Add(s); };
            grid.Clear();
            switch (cbAlg.SelectedIndex)
            {
                case 0: RasterEngine.StepLine(x1, y1, x2, y2, grid, log); break;
                case 1: RasterEngine.DDALine(x1, y1, x2, y2, grid, log); break;
                case 2: RasterEngine.BresenhamLine(x1, y1, x2, y2, grid, log); break;
                case 3: RasterEngine.WuLine(x1, y1, x2, y2, grid, log); break;
                case 4: RasterEngine.BresenhamCircle(x1, y1, r, grid, log); break;
                default: RasterEngine.PittewayEllipse(x1, y1, r, b, masks[cbArc.SelectedIndex], grid, log); break;
            }
            lv.BeginUpdate(); lv.Items.Clear();
            for (int i = 0; i < rows.Count; i++) lv.Items.Add(new ListViewItem(new[] { (i + 1).ToString(), rows[i] }));
            lv.EndUpdate();
            lblDesc.Text = Desc[cbAlg.SelectedIndex] + "  Закрашено ячеек: " + grid.CountLit() + ".";
            painter.Invalidate();
        }

        static Chart MakeChart(string title, string xTitle)
        {
            Chart c = new Chart { Dock = DockStyle.Fill };
            ChartArea a = new ChartArea("a");
            a.AxisX.Title = xTitle; a.AxisY.Title = "время, мс";
            c.ChartAreas.Add(a); c.Legends.Add(new Legend()); c.Titles.Add(title);
            return c;
        }

        void RunBench()
        {
            btnBench.Enabled = false;
            VirtualGrid g = new VirtualGrid(1024, 1024, 0, 0);
            Random rnd = new Random(12345);
            string[] names = { "Пошаговый", "ЦДА", "Брезенхем", "Ву" };
            LineAlg[] algs = { RasterEngine.StepLine, RasterEngine.DDALine, RasterEngine.BresenhamLine, RasterEngine.WuLine };
            chCount.Series.Clear(); chLen.Series.Clear();

            int[] warm = Benchmark.RandomLines(2000, 1024, 0, rnd);           // прогрев JIT
            foreach (LineAlg f in algs) Benchmark.TimeLines(f, warm, 2000, g);

            int[] counts = { 10000, 25000, 50000, 100000 };
            int[] big = Benchmark.RandomLines(100000, 1024, 0, rnd);
            double[] at100k = new double[4];
            for (int k = 0; k < 4; k++)
            {
                Series s = NewSeries(names[k]); chCount.Series.Add(s);
                foreach (int n in counts)
                {
                    lblProg.Text = string.Format("{0}: {1} отрезков…", names[k], n); Application.DoEvents();
                    double ms = Benchmark.TimeLines(algs[k], big, n, g);
                    s.Points.AddXY(n, ms); if (n == 100000) at100k[k] = ms;
                }
            }
            int[] lens = { 50, 100, 200, 400, 800 };
            Series[] sl = new Series[4];
            for (int k = 0; k < 4; k++) { sl[k] = NewSeries(names[k]); chLen.Series.Add(sl[k]); }
            foreach (int L in lens)
            {
                int[] a = Benchmark.RandomLines(20000, 1024, L, rnd);
                for (int k = 0; k < 4; k++)
                {
                    lblProg.Text = string.Format("длина {0}: {1}…", L, names[k]); Application.DoEvents();
                    sl[k].Points.AddXY(L, Benchmark.TimeLines(algs[k], a, 20000, g));
                }
            }
            lblProg.Text = "Окружности…"; Application.DoEvents();
            double tc = Benchmark.TimeCircles(50000, 1024, 300, rnd, g);

            lvBench.Items.Clear();
            for (int k = 0; k < 4; k++)
                lvBench.Items.Add(new ListViewItem(new[] { names[k], at100k[k].ToString("F0"), (at100k[k] / at100k[2]).ToString("F2") + "×" }));
            lvBench.Items.Add(new ListViewItem(new[] { "Окружность Брезенхема, 50 000 шт. (R 1–300)", tc.ToString("F0"), "—" }));
            lblProg.Text = "Готово. ЦДА / Брезенхем = " + (at100k[1] / at100k[2]).ToString("F2") + "×";
            btnBench.Enabled = true;
        }

        static Series NewSeries(string name)
        {
            return new Series(name) { ChartType = SeriesChartType.Line, BorderWidth = 2, MarkerStyle = MarkerStyle.Circle, MarkerSize = 6 };
        }
    }
}
