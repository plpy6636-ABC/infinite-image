using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

// 把一张 PNG/JPG 转成多尺寸 .ico（16/24/32/48/64/128/256）
// 用法: IconBuilder.exe 输入图.png 输出.ico
public static class IconBuilder
{
    public static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("用法: IconBuilder.exe <输入图> <输出.ico>");
            return 2;
        }

        int[] sizes = new int[] { 16, 24, 32, 48, 64, 128, 256 };

        using (Image src = Image.FromFile(args[0]))
        {
            int n = sizes.Length;
            List<byte[]> blobs = new List<byte[]>();
            List<int> dims = new List<int>();

            foreach (int s in sizes)
            {
                using (Bitmap bmp = Resize(src, s))
                {
                    // 全部用 32bpp DIB：最大兼容性（.NET 自带的 Icon 类不支持 PNG 压缩的 ico 条目）
                    byte[] payload = EncodeDib(bmp);
                    blobs.Add(payload);
                    dims.Add(s);
                }
            }

            using (FileStream fs = new FileStream(args[1], FileMode.Create, FileAccess.Write))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                // ICONDIR
                w.Write((ushort)0);      // reserved
                w.Write((ushort)1);      // type = icon
                w.Write((ushort)n);      // count

                int offset = 6 + 16 * n;
                for (int i = 0; i < n; i++)
                {
                    int s = dims[i];
                    w.Write((byte)(s >= 256 ? 0 : s));  // width (0 = 256)
                    w.Write((byte)(s >= 256 ? 0 : s));  // height
                    w.Write((byte)0);                   // color count
                    w.Write((byte)0);                   // reserved
                    w.Write((ushort)1);                 // planes
                    w.Write((ushort)32);                // bit count
                    w.Write((uint)blobs[i].Length);     // bytes in resource
                    w.Write((uint)offset);              // offset
                    offset += blobs[i].Length;
                }

                foreach (byte[] b in blobs) w.Write(b);
            }
        }

        Console.WriteLine("OK " + args[1]);
        return 0;
    }

    static Bitmap Resize(Image src, int size)
    {
        Bitmap dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(dst))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.Clear(Color.Transparent);

            // 等比缩放并居中（源图不是正方形时留透明边）
            double scale = Math.Min((double)size / src.Width, (double)size / src.Height);
            int w = Math.Max(1, (int)Math.Round(src.Width * scale));
            int h = Math.Max(1, (int)Math.Round(src.Height * scale));
            int x = (size - w) / 2;
            int y = (size - h) / 2;
            g.DrawImage(src, new Rectangle(x, y, w, h));
        }
        return dst;
    }

    static byte[] EncodePng(Bitmap bmp)
    {
        using (MemoryStream ms = new MemoryStream())
        {
            bmp.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }
    }

    // 32bpp DIB：BITMAPINFOHEADER + 自下而上的 BGRA + AND 掩码
    static byte[] EncodeDib(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        int maskRowBytes = ((w + 31) / 32) * 4;
        int maskSize = maskRowBytes * h;

        using (MemoryStream ms = new MemoryStream())
        using (BinaryWriter bw = new BinaryWriter(ms))
        {
            // BITMAPINFOHEADER
            bw.Write((uint)40);
            bw.Write((int)w);
            bw.Write((int)(h * 2));   // 高度是两倍（含掩码）
            bw.Write((ushort)1);
            bw.Write((ushort)32);
            bw.Write((uint)0);        // BI_RGB
            bw.Write((uint)(w * h * 4));
            bw.Write((int)0);
            bw.Write((int)0);
            bw.Write((uint)0);
            bw.Write((uint)0);

            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                byte[] row = new byte[stride];
                for (int y = h - 1; y >= 0; y--)
                {
                    IntPtr p = IntPtr.Add(data.Scan0, y * stride);
                    System.Runtime.InteropServices.Marshal.Copy(p, row, 0, stride);
                    bw.Write(row, 0, w * 4);   // BGRA
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }

            // AND 掩码全 0 = 不透明（透明信息由 alpha 通道决定）
            bw.Write(new byte[maskSize]);
            bw.Flush();
            return ms.ToArray();
        }
    }
}
