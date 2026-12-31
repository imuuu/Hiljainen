using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Compile with the .NET Framework compiler and run from the project root.
class IconBuilder
{
    static Point[] Shape(params int[] p)
    {
        Point[] points = new Point[p.Length / 2];
        for (int i = 0; i < points.Length; i++)
            points[i] = new Point(p[2*i], p[2*i+1]);
        return points;
    }

    static byte[] Draw(int size)
    {
        using (var bitmap = new Bitmap(size, size))
        using (var g = Graphics.FromImage(bitmap))
        using (var stream = new MemoryStream())
        using (var baseFill = new LinearGradientBrush(new Point(0,0), new Point(50,64),
                   Color.FromArgb(37,54,71), Color.FromArgb(10,17,28)))
        using (var teal = new LinearGradientBrush(new Point(12,10), new Point(33,54),
                   Color.FromArgb(129,255,213), Color.FromArgb(21,209,196)))
        using (var side = new SolidBrush(Color.FromArgb(11,158,157)))
        using (var cross = new Pen(Color.White, size <= 24 ? 6 : 5))
        {
            teal.WrapMode = WrapMode.TileFlipXY;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size/64f, size/64f);
            g.FillPolygon(teal, Shape(0,8, 8,0, 63,0, 63,55, 55,63, 0,63));
            g.FillPolygon(baseFill, Shape(2,9, 9,2, 61,2, 61,54, 54,61, 2,61));
            g.FillPolygon(teal, Shape(9,24, 18,24, 31,12, 34,12, 34,52, 31,52, 18,40, 9,40));
            if (size >= 32) g.FillPolygon(side, Shape(18,24, 22,20, 22,44, 18,40));
            g.DrawLine(cross, 41,25, 55,39);
            g.DrawLine(cross, 41,39, 55,25);
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }

    static void Main()
    {
        int[] sizes = {16,20,24,32,40,48,64,96,128,256};
        byte[][] data = Array.ConvertAll(sizes, Draw);
        File.WriteAllBytes("assets/Hiljainen.png", data[data.Length-1]);
        using (var writer = new BinaryWriter(File.Create("assets/Hiljainen.ico")))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                writer.Write((byte)sizes[i]);
                writer.Write((byte)sizes[i]);
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(data[i].Length);
                writer.Write(offset);
                offset += data[i].Length;
            }
            foreach (var frame in data) writer.Write(frame);
        }
    }
}
