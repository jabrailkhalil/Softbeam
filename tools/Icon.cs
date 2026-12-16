using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;

// Draw at every target size to keep the tray glyph crisp.
static class IconMaker
{
    static byte[] Draw(int edge)
    {
        using (var bitmap = new Bitmap(edge, edge, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bitmap))
        using (var png = new MemoryStream())
        using (var tile = new GraphicsPath())
        {
            g.ScaleTransform(edge / 64f, edge / 64f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int k = 31;
            tile.AddArc(1,1,k,k,180,90);
            tile.AddArc(63-k,1,k,k,270,90);
            tile.AddArc(63-k,63-k,k,k,0,90);
            tile.AddArc(1,63-k,k,k,90,90);
            tile.CloseFigure();
            using (var brush = new LinearGradientBrush(new Point(17,-8), new Point(47,72),
                Color.FromArgb(255,235,154), Color.FromArgb(255,146,69)))
                g.FillPath(brush, tile);
            var night = Color.FromArgb(33,28,30);
            using (var ink = new SolidBrush(night))
            using (var p = new Pen(ink, 4.7f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.FillPie(ink, 19,25,26,26,180,180);
                for (int n = -2; n <= 2; ++n)
                {
                    double a = n * Math.PI / 4.8;
                    float x = (float)Math.Sin(a), y = -(float)Math.Cos(a);
                    g.DrawLine(p, 32+19*x,38+19*y,32+24*x,38+24*y);
                }
                g.DrawLine(p, 16,45,48,45);
            }
            bitmap.Save(png, ImageFormat.Png);
            return png.ToArray();
        }
    }

    static void Main(string[] args)
    {
        int[] sizes = { 16,20,24,32,40,48,64,96,128,256 };
        var images = new List<byte[]>();
        int offset = 6 + 16 * sizes.Length;
        using (var writer = new BinaryWriter(File.Create(args[0])))
        {
            writer.Write((short)0); writer.Write((short)1);
            writer.Write((short)sizes.Length);
            foreach (int size in sizes)
            {
                var png = Draw(size);
                images.Add(png);
                writer.Write((byte)size); writer.Write((byte)size);
                writer.Write((short)0); writer.Write((short)1); writer.Write((short)32);
                writer.Write(png.Length); writer.Write(offset);
                offset += png.Length;
            }
            foreach (var png in images) writer.Write(png);
        }
    }
}
