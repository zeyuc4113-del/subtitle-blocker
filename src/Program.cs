using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            Run(args);
        }
        catch (Exception ex)
        {
            try
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.txt"), ex.ToString());
            }
            catch { }
        }
    }

    private static void Run(string[] args)
    {
        bool selfTest = false;
        bool blurTest = false;
        foreach (string a in args)
        {
            if (a == "--selftest") selfTest = true;
            else if (a == "--blurtest") blurTest = true;
        }
        if (blurTest)
        {
            RunBlurTest();
            return;
        }
        bool createdNew;
        using (Mutex mtx = new Mutex(true, "SubtitleBlocker_SingleInstance_v1", out createdNew))
        {
            if (!createdNew && !selfTest)
            {
                MessageBox.Show("字幕遮挡已经在运行了，看看右下角托盘图标。", "字幕遮挡", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string path = ResolveSettingsPath();
            Settings s = Settings.Load(path);
            s.EnsureBounds();
            Application.Run(new ControlPanel(path, s, selfTest));
        }
    }

    private static string ResolveSettingsPath()
    {
        string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "subtitle-blocker.ini");
        try
        {
            if (!File.Exists(p)) File.WriteAllText(p, "");
            File.AppendAllText(p, "");
            return p;
        }
        catch
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SubtitleBlocker");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "subtitle-blocker.ini");
        }
    }

    // Generates blurtest_before.png / blurtest_after.png to verify the blur look.
    private static void RunBlurTest()
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        int w = 1200, h = 220;
        using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppRgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(28, 30, 34));
                using (SolidBrush bar = new SolidBrush(Color.FromArgb(60, 120, 200)))
                {
                    g.FillRectangle(bar, 0, 0, w, 40);
                }
                using (SolidBrush b = new SolidBrush(Color.FromArgb(235, 235, 235)))
                using (Font f = new Font("Microsoft YaHei UI", 30f))
                {
                    g.DrawString("中文字幕测试：下面这句字幕应该看不清 12345", f, b, new PointF(24, 70));
                }
            }
            bmp.Save(Path.Combine(dir, "blurtest_before.png"), ImageFormat.Png);
            using (Bitmap blurred = new Bitmap(w, h, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(blurred)) g.DrawImageUnscaled(bmp, 0, 0);
                Blurrer bl = new Blurrer();
                bl.Apply(blurred, 28);
                using (Graphics g = Graphics.FromImage(blurred))
                using (SolidBrush tint = new SolidBrush(Color.FromArgb(40 * 255 / 100, 0, 0, 0)))
                {
                    g.FillRectangle(tint, 0, 0, w, h);
                }
                blurred.Save(Path.Combine(dir, "blurtest_after.png"), ImageFormat.Png);
            }
        }
    }
}
