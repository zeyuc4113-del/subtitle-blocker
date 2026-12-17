using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

internal sealed class Settings
{
    public int X, Y, W, H;
    public int Blur = 28;
    public int ColorRgb = 0x000000;
    public int TintOpacity = 40;
    public bool Locked = false;
    public bool Hidden = false;

    public Color TintColor
    {
        get
        {
            return Color.FromArgb((ColorRgb >> 16) & 0xFF, (ColorRgb >> 8) & 0xFF, ColorRgb & 0xFF);
        }
        set
        {
            ColorRgb = ((value.R & 0xFF) << 16) | ((value.G & 0xFF) << 8) | (value.B & 0xFF);
        }
    }

    public static Settings Load(string path)
    {
        Settings s = new Settings();
        try
        {
            if (!File.Exists(path)) return s;
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                int iv;
                bool bv;
                switch (k)
                {
                    case "X": if (int.TryParse(v, out iv)) s.X = iv; break;
                    case "Y": if (int.TryParse(v, out iv)) s.Y = iv; break;
                    case "W": if (int.TryParse(v, out iv)) s.W = iv; break;
                    case "H": if (int.TryParse(v, out iv)) s.H = iv; break;
                    case "Blur": if (int.TryParse(v, out iv)) s.Blur = Clamp(iv, 0, 80); break;
                    case "ColorRgb": if (int.TryParse(v, out iv)) s.ColorRgb = iv & 0xFFFFFF; break;
                    case "TintOpacity": if (int.TryParse(v, out iv)) s.TintOpacity = Clamp(iv, 0, 100); break;
                    case "Locked": if (bool.TryParse(v, out bv)) s.Locked = bv; break;
                    case "Hidden": if (bool.TryParse(v, out bv)) s.Hidden = bv; break;
                }
            }
        }
        catch { }
        return s;
    }

    public void Save(string path)
    {
        try
        {
            string[] lines = new string[] {
                "X=" + X, "Y=" + Y, "W=" + W, "H=" + H,
                "Blur=" + Blur, "ColorRgb=" + ColorRgb, "TintOpacity=" + TintOpacity,
                "Locked=" + (Locked ? "true" : "false"), "Hidden=" + (Hidden ? "true" : "false")
            };
            File.WriteAllLines(path, lines, Encoding.UTF8);
        }
        catch { }
    }

    public void EnsureBounds()
    {
        Rectangle vs = SystemInformation.VirtualScreen;
        Rectangle pri = Screen.PrimaryScreen.Bounds;
        if (W <= 0 || H <= 0 || W > vs.Width || H > vs.Height || W < 80 || H < 40)
        {
            W = Math.Max(120, pri.Width * 72 / 100);
            H = Math.Max(60, pri.Height * 16 / 100);
            X = pri.Left + (pri.Width - W) / 2;
            Y = pri.Bottom - H - pri.Height * 4 / 100;
        }
        Clamp();
        Blur = Clamp(Blur, 0, 80);
        TintOpacity = Clamp(TintOpacity, 0, 100);
    }

    public void ResetBoundsToDefault()
    {
        W = 0;
        H = 0;
        EnsureBounds();
    }

    public void Clamp()
    {
        Rectangle vs = SystemInformation.VirtualScreen;
        if (W > vs.Width) W = vs.Width;
        if (H > vs.Height) H = vs.Height;
        if (W < 80) W = Math.Min(80, vs.Width);
        if (H < 40) H = Math.Min(40, vs.Height);
        if (X < vs.Left) X = vs.Left;
        if (Y < vs.Top) Y = vs.Top;
        if (X + W > vs.Right) X = vs.Right - W;
        if (Y + H > vs.Bottom) Y = vs.Bottom - H;
    }

    public static int Clamp(int v, int lo, int hi)
    {
        return v < lo ? lo : (v > hi ? hi : v);
    }
}
