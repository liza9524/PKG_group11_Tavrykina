using System.Drawing.Drawing2D;

namespace ClippingLab;


public sealed class ChartPanel : Panel
{
    public string Title = "", XLabel = "", YLabel = "";
    public bool LogY, LogX;
    public List<Series> Data = new();

    public ChartPanel() { DoubleBuffered = true; BackColor = Color.White; ResizeRedraw = true; }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var rc = new Rectangle(70, 40, Width - 110, Height - 120);
        if (rc.Width < 50 || rc.Height < 50 || Data.Count == 0) return;

        using var tf = new Font("Segoe UI", 11, FontStyle.Bold);
        using var sf = new Font("Segoe UI", 9);
        g.DrawString(Title, tf, Brushes.Black, 10, 8);

        var all = Data.SelectMany(s => s.Pts).ToList();
        double x0 = all.Min(p => p.X), x1 = all.Max(p => p.X);
        double y0 = LogY ? Math.Max(all.Where(p => p.Y > 0).Min(p => p.Y) * 0.7, 1e-3) : 0;
        double y1 = all.Max(p => p.Y) * (LogY ? 1.5 : 1.08);
        if (x1 <= x0) x1 = x0 + 1;

        double FX(double v) => LogX ? Math.Log10(Math.Max(v, 1e-9)) : v;
        double FY(double v) => LogY ? Math.Log10(Math.Max(v, 1e-9)) : v;
        double ax0 = FX(x0), ax1 = FX(x1), ay0 = FY(y0), ay1 = FY(y1);
        float PX(double v) => rc.Left + (float)((FX(v) - ax0) / (ax1 - ax0) * rc.Width);
        float PY(double v) => rc.Bottom - (float)((FY(v) - ay0) / (ay1 - ay0) * rc.Height);

        using var grid = new Pen(Color.FromArgb(225, 225, 225));
        for (int i = 0; i <= 5; i++)
        {
            double vy = LogY ? Math.Pow(10, ay0 + (ay1 - ay0) * i / 5) : y0 + (y1 - y0) * i / 5;
            float py = PY(vy);
            g.DrawLine(grid, rc.Left, py, rc.Right, py);
            g.DrawString(vy >= 100 ? vy.ToString("0") : vy.ToString("0.##"), sf, Brushes.DimGray, 6, py - 8);
            double vx = LogX ? Math.Pow(10, ax0 + (ax1 - ax0) * i / 5) : x0 + (x1 - x0) * i / 5;
            float px = PX(vx);
            g.DrawLine(grid, px, rc.Top, px, rc.Bottom);
            g.DrawString(vx >= 1000 ? (vx / 1000).ToString("0.#") + "k" : vx.ToString("0.#"), sf, Brushes.DimGray, px - 14, rc.Bottom + 4);
        }
        g.DrawRectangle(Pens.Black, rc);
        g.DrawString(XLabel, sf, Brushes.Black, rc.Left + rc.Width / 2 - 60, rc.Bottom + 24);
        g.TranslateTransform(14, rc.Top + rc.Height / 2 + 50); g.RotateTransform(-90);
        g.DrawString(YLabel, sf, Brushes.Black, 0, 0);
        g.ResetTransform();

        int ly = Height - 38, lx = 70;
        foreach (var s in Data)
        {
            var col = Color.FromArgb(s.Argb);
            using var pen = new Pen(col, 2.5f);
            using var br = new SolidBrush(col);
            var pts = s.Pts.Select(p => new PointF(PX(p.X), PY(p.Y))).ToArray();
            if (pts.Length > 1) g.DrawLines(pen, pts);
            foreach (var p in pts) g.FillEllipse(br, p.X - 3, p.Y - 3, 6, 6);
            g.FillRectangle(br, lx, ly + 4, 14, 4);
            g.DrawString(s.Name, sf, Brushes.Black, lx + 18, ly - 2);
            lx += 30 + (int)g.MeasureString(s.Name, sf).Width;
        }
    }
}

public sealed class BenchmarkForm : Form
{
    public BenchmarkForm(BenchData d, string savedTo)
    {
        Text = "Аналитический отчёт: время отсечения (500 000 отрезков)";
        Size = new Size(1000, 720);
        StartPosition = FormStartPosition.CenterParent;
        var tabs = new TabControl { Dock = DockStyle.Fill };

        var t1 = new TabPage("Время ↔ глубина дерева");
        t1.Controls.Add(new ChartPanel { Dock = DockStyle.Fill, Data = d.Depth, LogY = true,
            Title = "Время одного запроса от глубины квадродерева (N = 500 000)", XLabel = "глубина дерева", YLabel = "мкс / запрос (лог.)" });
        var t2 = new TabPage("Время ↔ плотность");
        t2.Controls.Add(new ChartPanel { Dock = DockStyle.Fill, Data = d.Density, LogY = true, LogX = true,
            Title = "Время одного запроса от числа отрезков в области 1000×1000", XLabel = "N отрезков (лог.)", YLabel = "мкс / запрос (лог.)" });
        var t3 = new TabPage("Отчёт (таблицы)");
        t3.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
            Font = new Font("Consolas", 10), Text = d.Report.Replace("\n", "\r\n"), WordWrap = false });
        tabs.TabPages.AddRange(new[] { t1, t2, t3 });
        Controls.Add(tabs);

        var bar = new Panel { Dock = DockStyle.Bottom, Height = 34 };
        var btn = new Button { Text = "Сохранить графики в PNG", Dock = DockStyle.Left, Width = 200 };
        btn.Click += (_, _) =>
        {
            int i = 0;
            foreach (var tp in new[] { t1, t2 })
            {
                var cp = (ChartPanel)tp.Controls[0];
                using var bmp = new Bitmap(1000, 560);
                cp.Size = bmp.Size;
                cp.DrawToBitmap(bmp, new Rectangle(Point.Empty, bmp.Size));
                bmp.Save(Path.Combine(savedTo, i++ == 0 ? "chart_depth.png" : "chart_density.png"));
                cp.Dock = DockStyle.Fill;
            }
            MessageBox.Show("Сохранено в: " + savedTo);
        };
        bar.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Text = "  CSV сохранены в: " + savedTo });
        bar.Controls.Add(btn);
        Controls.Add(bar);
    }
}
