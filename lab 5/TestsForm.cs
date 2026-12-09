namespace ClippingLab;

public sealed class TestsForm : Form
{
    public TestsForm()
    {
        Text = "Таблица тест-кейсов (вырожденные случаи, ε = 1e-7)";
        Size = new Size(1280, 720);
        StartPosition = FormStartPosition.CenterParent;
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var t1 = new TabPage("Отрезки: 4 алгоритма");
        var t2 = new TabPage("Многоугольники: Уайлер–Атертон");
        tabs.TabPages.Add(t1); tabs.TabPages.Add(t2);
        Controls.Add(tabs);

        var segRows = TestSuite.RunSegments(out int p1, out int n1);
        t1.Controls.Add(MakeGrid(new[] { "Маркер", "Тест (окно 0;0–10;10)", "Сазерленд–Коэн", "Лианг–Барски", "Сайрус–Бек", "Средняя точка", "Итог" }, segRows));
        var polyRows = TestSuite.RunPolygons(out int p2, out int n2);
        t2.Controls.Add(MakeGrid(new[] { "Маркер", "Тест", "Ожидаемо: площадь / частей", "Получено: площадь / частей", "Пересечений", "Итог" }, polyRows));

        var status = new Label { Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft,
            Text = $"  Отрезки: {p1}/{n1} пройдено   •   Многоугольники: {p2}/{n2} пройдено" };
        Controls.Add(status);
    }

    static DataGridView MakeGrid(string[] cols, List<string[]> rows)
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells, BackgroundColor = Color.White
        };
        foreach (var c in cols) g.Columns.Add(c, c);
        foreach (var r in rows)
        {
            int i = g.Rows.Add(r);
            string last = r[^1];
            g.Rows[i].DefaultCellStyle.BackColor = last == "OK" ? Color.FromArgb(230, 255, 230) : Color.FromArgb(255, 225, 225);
            if (r[0].StartsWith("[")) g.Rows[i].Cells[0].Style.Font = new Font(g.Font, FontStyle.Bold);
        }
        return g;
    }
}
