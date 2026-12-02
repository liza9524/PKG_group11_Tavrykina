using System;
namespace RasterLab4
{
    public class VirtualGrid : IRasterTarget
    {
        public readonly int Width, Height, OriginX, OriginY;
        readonly double[] data;
        public VirtualGrid(int w, int h, int ox, int oy)
        { Width = w; Height = h; OriginX = ox; OriginY = oy; data = new double[w * h]; }

        public void Clear() { Array.Clear(data, 0, data.Length); }

        public void SetPixel(int x, int y, double intensity)
        {
            x += OriginX; y += OriginY;
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
            int k = y * Width + x;
            if (intensity > data[k]) data[k] = intensity;
        }


        public double Get(int x, int y)
        {
            x += OriginX; y += OriginY;
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return 0;
            return data[y * Width + x];
        }

        public int CountLit() { int n = 0; foreach (double v in data) if (v > 0) n++; return n; }
    }
}
