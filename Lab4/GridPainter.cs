using System;
using System.Drawing;
using System.Windows.Forms;
namespace RasterLab4
{

    public class GridPainter : Panel
    {
        public VirtualGrid Grid;
        int zoom = 14;
        public event Action<int, int> CellHover, CellClick;

        public GridPainter(VirtualGrid g)
        {
            Grid = g; DoubleBuffered = true; AutoScroll = true; BackColor = Color.White;
            ResizeRedraw = true; UpdateSize();
        }
        public int Zoom { get { return zoom; } set { zoom = value; UpdateSize(); Invalidate(); } }
        void UpdateSize() { AutoScrollMinSize = new Size(Grid.Width * zoom + 1, Grid.Height * zoom + 1); }

        bool ToCell(MouseEventArgs e, out int x, out int y)
        {
            int px = e.X - AutoScrollPosition.X, py = e.Y - AutoScrollPosition.Y;
            int cx = px / zoom, cy = py / zoom;
            x = cx - Grid.OriginX; y = Grid.Height - 1 - cy - Grid.OriginY;
            return px >= 0 && py >= 0 && cx < Grid.Width && cy < Grid.Height;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        { int x, y; if (ToCell(e, out x, out y) && CellHover != null) CellHover(x, y); base.OnMouseMove(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        { int x, y; if (ToCell(e, out x, out y) && CellClick != null) CellClick(x, y); base.OnMouseClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
            int W = Grid.Width, H = Grid.Height, z = zoom;
            using (Pen grid = new Pen(Color.FromArgb(225, 230, 226)))
            using (Pen axis = new Pen(Color.FromArgb(200, 209, 48, 122), 2))
            using (Font f = new Font("Consolas", Math.Min(9f, z - 1)))
            using (Brush ink = new SolidBrush(Color.FromArgb(93, 107, 121)))
            using (Brush mag = new SolidBrush(Color.FromArgb(209, 48, 122)))
            {
                if (z >= 7)
                {
                    for (int i = 0; i <= W; i++) g.DrawLine(grid, i * z, 0, i * z, H * z);
                    for (int j = 0; j <= H; j++) g.DrawLine(grid, 0, j * z, W * z, j * z);
                }
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        double v = Grid.Get(x - Grid.OriginX, y - Grid.OriginY);
                        if (v <= 0) continue;
                        using (Brush b = new SolidBrush(Color.FromArgb((int)(v * 255), 45, 75, 255)))
                            g.FillRectangle(b, x * z + 1, (H - 1 - y) * z + 1, z - 1, z - 1);
                    }

                int ay = (H - 1 - Grid.OriginY) * z + z / 2, ax = Grid.OriginX * z + z / 2;
                g.DrawLine(axis, 0, ay, W * z, ay); g.DrawLine(axis, ax, 0, ax, H * z);
                int st = z >= 22 ? 1 : z >= 11 ? 2 : 5;
                StringFormat cen = new StringFormat { Alignment = StringAlignment.Center };
                StringFormat right = new StringFormat { Alignment = StringAlignment.Far };
                for (int x = -Grid.OriginX; x < W - Grid.OriginX; x++)
                    if (x != 0 && x % st == 0) g.DrawString(x.ToString(), f, ink, (x + Grid.OriginX) * z + z / 2, ay + 2, cen);
                for (int y = -Grid.OriginY; y < H - Grid.OriginY; y++)
                    if (y != 0 && y % st == 0) g.DrawString(y.ToString(), f, ink, ax - 2, (H - 1 - (y + Grid.OriginY)) * z + z / 2 - f.Height / 2, right);
                g.DrawString("x", Font, mag, W * z - 14, ay - 18);
                g.DrawString("y", Font, mag, ax + 4, 2);
                g.DrawString("0", f, mag, ax + 2, ay + 2);
            }
        }
    }
}
