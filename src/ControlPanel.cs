using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

internal sealed class ControlPanel : Form
{
    private readonly Settings settings;
    private readonly string settingsPath;
    private readonly OverlayForm overlay;
    private readonly float uiScale;

    private TrackBar tbBlur;
    private TrackBar tbOpacity;
    private Label lblBlurVal;
    private Label lblOpacityVal;
    private Panel swatch;
    private CheckBox chkLock;
    private CheckBox chkShow;
    private Label lblHint;
    private NotifyIcon tray;
    private ContextMenuStrip trayMenu;
    private ToolStripMenuItem miPanel;
    private ToolStripMenuItem miLock;
    private ToolStripMenuItem miOverlay;
    private ToolStripMenuItem miExit;
    private Icon trayIcon;
    private Bitmap trayBitmap;
    private Timer saveTimer;
    private Timer selfTestTimer;
    private bool allowExit;
    private bool balloonShown;
    private bool syncing;
    private readonly bool selfTest;

    public ControlPanel(string settingsPath, Settings s, bool selfTest)
    {
        this.settingsPath = settingsPath;
        this.settings = s;
        this.selfTest = selfTest;

        float dpi = 96f;
        try
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX;
        }
        catch { }
        if (dpi < 72f || dpi > 480f) dpi = 96f;
        uiScale = dpi / 96f;

        Font = new Font("Microsoft YaHei UI", 9.5f);
        AutoScaleMode = AutoScaleMode.None;
        Text = "字幕遮挡 - 控制面板";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ClientSize = new Size(S(420), S(376));
        BackColor = Color.FromArgb(248, 249, 251);

        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        int px = wa.Right - Width - S(40);
        int py = wa.Top + S(40);
        if (px < wa.Left) px = wa.Left;
        if (py < wa.Top) py = wa.Top;
        Location = new Point(px, py);

        overlay = new OverlayForm(settings);
        overlay.UserBoundsChanged += delegate { SaveSettings(); };

        saveTimer = new Timer();
        saveTimer.Interval = 600;
        saveTimer.Tick += delegate { saveTimer.Stop(); SaveSettings(); };

        BuildUI();

        BuildTray();

        if (!settings.Hidden) overlay.Show();
    }

    private int S(int v)
    {
        return (int)Math.Round(v * uiScale);
    }

    private Label MakeLabel(string text, int x, int y, int w, int h, ContentAlignment align)
    {
        Label l = new Label();
        l.Text = text;
        l.Location = new Point(S(x), S(y));
        l.Size = new Size(S(w), S(h));
        l.TextAlign = align;
        l.AutoSize = false;
        l.BackColor = Color.Transparent;
        return l;
    }

    private void BuildUI()
    {
        Controls.Add(MakeLabel("模糊程度", 16, 14, 80, 26, ContentAlignment.MiddleLeft));

        tbBlur = new TrackBar();
        tbBlur.AutoSize = false;
        tbBlur.Minimum = 0;
        tbBlur.Maximum = 80;
        tbBlur.TickFrequency = 10;
        tbBlur.SmallChange = 1;
        tbBlur.LargeChange = 5;
        tbBlur.Location = new Point(S(96), S(8));
        tbBlur.Size = new Size(S(214), S(34));
        tbBlur.Value = Settings.Clamp(settings.Blur, 0, 80);
        tbBlur.ValueChanged += delegate
        {
            if (!syncing)
            {
                settings.Blur = tbBlur.Value;
                overlay.Nudge();
                SaveSettingsSoon();
            }
            lblBlurVal.Text = tbBlur.Value + " px";
        };
        Controls.Add(tbBlur);

        lblBlurVal = MakeLabel(tbBlur.Value + " px", 310, 14, 94, 26, ContentAlignment.MiddleRight);
        Controls.Add(lblBlurVal);

        Controls.Add(MakeLabel("不透明度", 16, 54, 80, 26, ContentAlignment.MiddleLeft));

        tbOpacity = new TrackBar();
        tbOpacity.AutoSize = false;
        tbOpacity.Minimum = 0;
        tbOpacity.Maximum = 100;
        tbOpacity.TickFrequency = 10;
        tbOpacity.SmallChange = 1;
        tbOpacity.LargeChange = 5;
        tbOpacity.Location = new Point(S(96), S(48));
        tbOpacity.Size = new Size(S(214), S(34));
        tbOpacity.Value = Settings.Clamp(settings.TintOpacity, 0, 100);
        tbOpacity.ValueChanged += delegate
        {
            if (!syncing)
            {
                settings.TintOpacity = tbOpacity.Value;
                overlay.Nudge();
                SaveSettingsSoon();
            }
            lblOpacityVal.Text = tbOpacity.Value + " %";
        };
        Controls.Add(tbOpacity);

        lblOpacityVal = MakeLabel(tbOpacity.Value + " %", 310, 54, 94, 26, ContentAlignment.MiddleRight);
        Controls.Add(lblOpacityVal);

        Controls.Add(MakeLabel("遮挡颜色", 16, 98, 80, 26, ContentAlignment.MiddleLeft));

        swatch = new Panel();
        swatch.Location = new Point(S(98), S(95));
        swatch.Size = new Size(S(44), S(28));
        swatch.BorderStyle = BorderStyle.FixedSingle;
        swatch.BackColor = settings.TintColor;
        Controls.Add(swatch);

        Button btnColor = new Button();
        btnColor.Text = "选择颜色…";
        btnColor.Location = new Point(S(150), S(93));
        btnColor.Size = new Size(S(116), S(32));
        btnColor.Click += delegate
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.FullOpen = true;
                dlg.Color = settings.TintColor;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    settings.TintColor = dlg.Color;
                    UpdateColorUI();
                    SaveSettings();
                }
            }
        };
        Controls.Add(btnColor);

        int[] presetColors = new int[] { 0x000000, 0x303030, 0x808080, 0xFFFFFF, 0x0C2340 };
        string[] presetNames = new string[] { "黑色", "深灰", "灰色", "白色", "深蓝" };
        for (int i = 0; i < presetColors.Length; i++)
        {
            int rgb = presetColors[i];
            Button sb = new Button();
            sb.FlatStyle = FlatStyle.Flat;
            sb.FlatAppearance.BorderColor = Color.FromArgb(140, 140, 140);
            sb.FlatAppearance.BorderSize = 1;
            sb.UseVisualStyleBackColor = false;
            sb.BackColor = Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
            sb.TabStop = false;
            sb.Location = new Point(S(280 + i * 25), S(95));
            sb.Size = new Size(S(23), S(28));
            new ToolTip().SetToolTip(sb, presetNames[i]);
            sb.Click += delegate
            {
                settings.ColorRgb = rgb;
                UpdateColorUI();
                SaveSettings();
            };
            Controls.Add(sb);
        }

        chkLock = new CheckBox();
        chkLock.Appearance = Appearance.Button;
        chkLock.TextAlign = ContentAlignment.MiddleCenter;
        chkLock.Location = new Point(S(16), S(140));
        chkLock.Size = new Size(S(186), S(34));
        chkLock.Checked = settings.Locked;
        chkLock.Text = settings.Locked ? "锁定遮挡：开（鼠标穿透）" : "锁定遮挡：关";
        chkLock.CheckedChanged += delegate
        {
            overlay.SetLocked(chkLock.Checked);
            UpdateLockText();
            UpdateTrayMenu();
            SaveSettings();
        };
        Controls.Add(chkLock);

        chkShow = new CheckBox();
        chkShow.Appearance = Appearance.Button;
        chkShow.TextAlign = ContentAlignment.MiddleCenter;
        chkShow.Location = new Point(S(218), S(140));
        chkShow.Size = new Size(S(186), S(34));
        chkShow.Checked = !settings.Hidden;
        chkShow.Text = settings.Hidden ? "显示遮挡：关" : "显示遮挡：开";
        chkShow.CheckedChanged += delegate
        {
            overlay.SetHidden(!chkShow.Checked);
            UpdateShowText();
            UpdateTrayMenu();
            SaveSettings();
        };
        Controls.Add(chkShow);

        Button btnResetPos = new Button();
        btnResetPos.Text = "重置位置与大小";
        btnResetPos.Location = new Point(S(16), S(186));
        btnResetPos.Size = new Size(S(186), S(32));
        btnResetPos.Click += delegate
        {
            settings.ResetBoundsToDefault();
            overlay.ApplyBoundsFromSettings();
            SaveSettings();
        };
        Controls.Add(btnResetPos);

        Button btnResetStyle = new Button();
        btnResetStyle.Text = "恢复默认样式";
        btnResetStyle.Location = new Point(S(218), S(186));
        btnResetStyle.Size = new Size(S(186), S(32));
        btnResetStyle.Click += delegate
        {
            settings.Blur = 28;
            settings.TintOpacity = 40;
            settings.ColorRgb = 0x000000;
            SyncControlsToSettings();
            overlay.Nudge();
            SaveSettings();
        };
        Controls.Add(btnResetStyle);

        lblHint = new Label();
        lblHint.Text = "• 解锁时：在遮挡框内按住拖动 = 移动，拖四条边或角 = 缩放。\r\n• 锁定后遮挡框会鼠标穿透，可以直接操作视频。\r\n• 快捷键：Ctrl+N 锁定/解锁，Ctrl+M 隐藏/显示遮挡。\r\n• 点窗口右上角 × 会缩到托盘，右键托盘图标可退出。";
        lblHint.AutoSize = true;
        lblHint.MaximumSize = new Size(S(392), 0);
        lblHint.Location = new Point(S(16), S(232));
        lblHint.ForeColor = Color.FromArgb(90, 95, 105);
        lblHint.Font = new Font("Microsoft YaHei UI", 8.5f);
        Controls.Add(lblHint);

        Button btnHide = new Button();
        btnHide.Text = "隐藏到托盘";
        btnHide.Location = new Point(S(16), S(332));
        btnHide.Size = new Size(S(130), S(32));
        btnHide.Click += delegate { HideToTray(); };
        Controls.Add(btnHide);

        Button btnExit = new Button();
        btnExit.Text = "退出";
        btnExit.Location = new Point(S(314), S(332));
        btnExit.Size = new Size(S(90), S(32));
        btnExit.Click += delegate { allowExit = true; Close(); };
        Controls.Add(btnExit);
    }

    private void BuildTray()
    {
        trayMenu = new ContextMenuStrip();

        miPanel = new ToolStripMenuItem("显示控制面板");
        miPanel.Click += delegate { ShowPanel(); };

        miLock = new ToolStripMenuItem("锁定遮挡（鼠标穿透）");
        miLock.Click += delegate { chkLock.Checked = !chkLock.Checked; };

        miOverlay = new ToolStripMenuItem("显示遮挡");
        miOverlay.Click += delegate { chkShow.Checked = !chkShow.Checked; };

        miExit = new ToolStripMenuItem("退出");
        miExit.Click += delegate { allowExit = true; Close(); };

        trayMenu.Items.Add(miPanel);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(miLock);
        trayMenu.Items.Add(miOverlay);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(miExit);

        trayBitmap = new Bitmap(32, 32);
        using (Graphics g = Graphics.FromImage(trayBitmap))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(36, 96, 170)))
            {
                g.FillEllipse(bg, 0, 0, 31, 31);
            }
            using (SolidBrush w = new SolidBrush(Color.White))
            {
                g.FillRectangle(w, 8, 10, 16, 3);
                g.FillRectangle(w, 6, 15, 20, 3);
                g.FillRectangle(w, 9, 20, 14, 3);
            }
        }
        trayIcon = Icon.FromHandle(trayBitmap.GetHicon());

        tray = new NotifyIcon();
        tray.Icon = trayIcon;
        tray.Text = "字幕遮挡";
        tray.ContextMenuStrip = trayMenu;
        tray.Visible = true;
        tray.DoubleClick += delegate { ShowPanel(); };

        UpdateTrayMenu();
    }

    private void UpdateTrayMenu()
    {
        if (miLock != null) miLock.Checked = settings.Locked;
        if (miOverlay != null) miOverlay.Checked = !settings.Hidden;
    }

    private void UpdateLockText()
    {
        chkLock.Text = chkLock.Checked ? "锁定遮挡：开（鼠标穿透）" : "锁定遮挡：关";
    }

    private void UpdateShowText()
    {
        chkShow.Text = chkShow.Checked ? "显示遮挡：开" : "显示遮挡：关";
    }

    private void UpdateColorUI()
    {
        swatch.BackColor = settings.TintColor;
        overlay.Nudge();
    }

    private void SyncControlsToSettings()
    {
        syncing = true;
        tbBlur.Value = Settings.Clamp(settings.Blur, 0, 80);
        tbOpacity.Value = Settings.Clamp(settings.TintOpacity, 0, 100);
        syncing = false;
        lblBlurVal.Text = tbBlur.Value + " px";
        lblOpacityVal.Text = tbOpacity.Value + " %";
        UpdateColorUI();
    }

    private void SaveSettings()
    {
        if (saveTimer != null) saveTimer.Stop();
        settings.Save(settingsPath);
    }

    private void SaveSettingsSoon()
    {
        if (saveTimer == null) return;
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void HideToTray()
    {
        Hide();
        if (!balloonShown && tray != null)
        {
            balloonShown = true;
            try
            {
                tray.ShowBalloonTip(2500, "字幕遮挡", "仍在后台运行。双击托盘图标可重新打开面板，右键可退出。", ToolTipIcon.Info);
            }
            catch { }
        }
    }

    private void ShowPanel()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.RegisterHotKey(Handle, 1, Native.MOD_CONTROL | Native.MOD_NOREPEAT, (uint)Keys.N);
        Native.RegisterHotKey(Handle, 4, Native.MOD_CONTROL | Native.MOD_NOREPEAT, (uint)Keys.M);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Native.UnregisterHotKey(Handle, 1);
        Native.UnregisterHotKey(Handle, 4);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == 1)
            {
                chkLock.Checked = !chkLock.Checked;
                return;
            }
            if (id == 4)
            {
                chkShow.Checked = !chkShow.Checked;
                return;
            }
        }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (selfTest)
        {
            selfTestTimer = new Timer();
            selfTestTimer.Interval = 3500;
            selfTestTimer.Tick += delegate
            {
                selfTestTimer.Stop();
                RunSelfTest();
            };
            selfTestTimer.Start();
        }
    }

    private void RunSelfTest()
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        try
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            using (Bitmap full = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppRgb))
            using (Graphics g = Graphics.FromImage(full))
            {
                g.CopyFromScreen(vs.Left, vs.Top, 0, 0, vs.Size);
                full.Save(Path.Combine(dir, "selftest_ui.png"), ImageFormat.Png);
            }
        }
        catch { }
        try
        {
            uint aff = 0;
            if (overlay.IsHandleCreated) Native.GetWindowDisplayAffinity(overlay.Handle, out aff);
            string log = "uiScale=" + uiScale.ToString() + "\r\n"
                + "client=" + ClientSize.ToString() + " form=" + Bounds.ToString() + "\r\n"
                + "overlay=" + overlay.Bounds.ToString() + " visible=" + overlay.Visible + " handle=" + overlay.Handle + " wda=" + aff + "\r\n"
                + "blur=" + settings.Blur + " opacity=" + settings.TintOpacity + " color=" + settings.ColorRgb + " locked=" + settings.Locked + " hidden=" + settings.Hidden + "\r\n"
                + "ticks=" + overlay.TickCount + " tickError=" + overlay.LastTickError + "\r\n"
                + "hotkeyN=" + Native.RegisterHotKey(Handle, 3, Native.MOD_CONTROL | Native.MOD_NOREPEAT, (uint)Keys.N) + "\r\n";
            File.WriteAllText(Path.Combine(dir, "selftest_log.txt"), log);
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Path.Combine(dir, "selftest_log.txt"), "err " + ex.ToString()); } catch { }
        }
        allowExit = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        SaveSettings();
        if (!selfTest)
        {
            try { if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; } } catch { }
            try { if (trayMenu != null) { trayMenu.Dispose(); trayMenu = null; } } catch { }
            try { if (trayIcon != null) { trayIcon.Dispose(); trayIcon = null; } } catch { }
            try { if (trayBitmap != null) { trayBitmap.Dispose(); trayBitmap = null; } } catch { }
            try { if (overlay != null) { overlay.Dispose(); } } catch { }
        }
        base.OnFormClosing(e);
    }
}
