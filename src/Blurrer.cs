using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Fast box blur (3 passes ~ Gaussian) for 32bppRgb bitmaps.
internal sealed class Blurrer
{
    private int w, h;
    private byte[] raw;
    private int[] r, g, b, tmp;

    public unsafe void Apply(Bitmap bmp, int radius)
    {
        if (bmp == null || radius <= 0) return;
        if (radius > 80) radius = 80;
        int bw = bmp.Width, bh = bmp.Height;
        if (bw <= 1 || bh <= 1) return;
        if (raw == null || w != bw || h != bh)
        {
            w = bw; h = bh;
            raw = new byte[w * h * 4];
            r = new int[w * h];
            g = new int[w * h];
            b = new int[w * h];
            tmp = new int[w * h];
        }
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
        try
        {
            int len = w * h * 4;
            Marshal.Copy(data.Scan0, raw, 0, len);
            int n = w * h;
            for (int i = 0; i < n; i++)
            {
                int o = i * 4;
                b[i] = raw[o];
                g[i] = raw[o + 1];
                r[i] = raw[o + 2];
            }
            fixed (int* pr = r)
            fixed (int* pg = g)
            fixed (int* pb = b)
            fixed (int* pt = tmp)
            {
                BlurChannel(pr, pt, w, h, radius);
                BlurChannel(pg, pt, w, h, radius);
                BlurChannel(pb, pt, w, h, radius);
            }
            for (int i = 0; i < n; i++)
            {
                int o = i * 4;
                raw[o] = (byte)b[i];
                raw[o + 1] = (byte)g[i];
                raw[o + 2] = (byte)r[i];
                raw[o + 3] = 255;
            }
            Marshal.Copy(raw, 0, data.Scan0, len);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    private static unsafe void BlurChannel(int* ch, int* tmp, int w, int h, int rad)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            BoxH(ch, tmp, w, h, rad);
            BoxV(tmp, ch, w, h, rad);
        }
    }

    private static unsafe void BoxH(int* src, int* dst, int w, int h, int rad)
    {
        int win = rad * 2 + 1;
        int mult = 65536 / win;
        for (int y = 0; y < h; y++)
        {
            int* srow = src + y * w;
            int* drow = dst + y * w;
            int sum = 0;
            for (int k = -rad; k <= rad; k++)
            {
                int idx = k < 0 ? 0 : (k >= w ? w - 1 : k);
                sum += srow[idx];
            }
            for (int x = 0; x < w; x++)
            {
                drow[x] = (sum * mult) >> 16;
                int add = x + rad + 1; if (add >= w) add = w - 1;
                int rem = x - rad; if (rem < 0) rem = 0;
                sum += srow[add] - srow[rem];
            }
        }
    }

    private static unsafe void BoxV(int* src, int* dst, int w, int h, int rad)
    {
        int win = rad * 2 + 1;
        int mult = 65536 / win;
        for (int x = 0; x < w; x++)
        {
            int sum = 0;
            for (int k = -rad; k <= rad; k++)
            {
                int idx = k < 0 ? 0 : (k >= h ? h - 1 : k);
                sum += src[idx * w + x];
            }
            for (int y = 0; y < h; y++)
            {
                dst[y * w + x] = (sum * mult) >> 16;
                int add = y + rad + 1; if (add >= h) add = h - 1;
                int rem = y - rad; if (rem < 0) rem = 0;
                sum += src[add * w + x] - src[rem * w + x];
            }
        }
    }
}
