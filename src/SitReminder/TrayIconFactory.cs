using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace SitReminder;

/// <summary>运行时绘制托盘图标，避免额外资源文件；同时提供“需要处理”时的高亮版本。</summary>
internal static class TrayIconFactory
{
    private const int Size = 32;

    public static Icon CreateNormal() => FromBitmap(Render(alert: false));

    public static Icon CreateAlert() => FromBitmap(Render(alert: true));

    private static Bitmap Render(bool alert)
    {
        var bmp = new Bitmap(Size, Size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        var rect = new Rectangle(1, 1, Size - 2, Size - 2);
        using (var path = RoundedRect(rect, 8))
        using (var brush = new LinearGradientBrush(rect,
                   alert ? Color.FromArgb(251, 146, 60) : Color.FromArgb(52, 211, 153),
                   alert ? Color.FromArgb(220, 38, 38) : Color.FromArgb(5, 150, 105),
                   LinearGradientMode.ForwardDiagonal))
        {
            g.FillPath(brush, path);
        }

        if (alert)
        {
            using var font = new Font("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("!", font, Brushes.White, new RectangleF(0, 0, Size, Size + 1), format);
        }
        else
        {
            DrawStandingPerson(g);
        }

        return bmp;
    }

    /// <summary>白色小人：头 + 躯干 + 双臂 + 双腿，示意“站起来”。</summary>
    private static void DrawStandingPerson(Graphics g)
    {
        using var pen = new Pen(Color.White, 2.6f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };

        g.FillEllipse(Brushes.White, 13.6f, 6.2f, 4.8f, 4.8f);   // 头
        g.DrawLine(pen, 16f, 11.6f, 16f, 21f);                    // 躯干
        g.DrawLine(pen, 16f, 14.2f, 10.6f, 18.4f);                // 左臂
        g.DrawLine(pen, 16f, 14.2f, 21.4f, 18.4f);                // 右臂
        g.DrawLine(pen, 16f, 21f, 12.2f, 26.6f);                  // 左腿
        g.DrawLine(pen, 16f, 21f, 19.8f, 26.6f);                  // 右腿
    }

    private static GraphicsPath RoundedRect(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>把位图包成单帧 PNG 的 ICO，交给 Icon 解析（不产生未释放的 HICON）。</summary>
    private static Icon FromBitmap(Bitmap bitmap)
    {
        using var png = new MemoryStream();
        bitmap.Save(png, ImageFormat.Png);
        var data = png.ToArray();

        using var ico = new MemoryStream();
        using var writer = new BinaryWriter(ico);
        writer.Write((short)0);          // reserved
        writer.Write((short)1);          // type: icon
        writer.Write((short)1);          // count
        writer.Write((byte)bitmap.Width);
        writer.Write((byte)bitmap.Height);
        writer.Write((byte)0);           // palette
        writer.Write((byte)0);           // reserved
        writer.Write((short)1);          // planes
        writer.Write((short)32);         // bpp
        writer.Write(data.Length);
        writer.Write(6 + 16);            // offset
        writer.Write(data);
        writer.Flush();

        ico.Position = 0;
        using var copy = new MemoryStream(ico.ToArray());
        bitmap.Dispose();
        return new Icon(copy, Size, Size);
    }
}
