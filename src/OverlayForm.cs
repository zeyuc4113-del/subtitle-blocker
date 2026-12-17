using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

internal sealed class OverlayForm : Form
{
    private readonly Settings settings;
    private readonly Blurrer blurrer = new Blurrer();
    private readonly Timer timer = new Timer();
    private Bitmap frame;
    private Graphics frameGraphics;

    private bool locked;
    private bool hidden;
    private long tickCount;
    private string lastTickError = "";

    private bool dragActive;
    private int dragMode; // 0 none, 1 left, 2 right, 4 top, 8 bottom, 16 move
    private Point dragStartScreen;
    private Rectangle dragStartBounds;

    public event EventHandler UserBoundsChanged;

    public OverlayForm(Settings s)
    {
        settings = s;
        locked = s.Locked;
        hidden = s.Hidden;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        MinimizeBox = false;
        MaximizeBox = false;
        ControlBox = false;
        Text = "字幕遮挡";
        BackColor = Color.Black;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
        Bounds = new Rectangle(s.X, s.Y, s.W, s.H);

        timer.Interval = 33;
        timer.Tick += delegate { OnTick(); };
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_LAYERED;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Keep the overlay itself out of screen captures, so we always capture the real content behind it.
        Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
        Native.SetLayeredWindowAttributes(Handle, 0, 255, Native.LWA_ALPHA);
        ApplyClickThrough();
        timer.Start();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        timer.Stop();
        base.OnHandleDestroyed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            timer.Dispose();
            if (frameGraphics != null) { frameGraphics.Dispose(); frameGraphics = null; }
            if (frame != null) { frame.Dispose(); frame = null; }
        }
        base.Dispose(disposing);
    }

    private void ApplyClickThrough()
    {
        if (!IsHandleCreated) return;
        int style = Native.GetWindowLong(Handle, Native.GWL_EXSTYLE);
        if (locked) style |= Native.WS_EX_TRANSPARENT;
        else style &= ~Native.WS_EX_TRANSPARENT;
        Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, style);
        Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0020 | 0x0010);
    }

    public long TickCount
    {
        get { return tickCount; }
    }

    public string LastTickError
    {
        get { return lastTickError; }
    }

    public bool IsLocked
    {
        get { return locked; }
    }

    public void SetLocked(bool value)
    {
        locked = value;
        settings.Locked = value;
        ApplyClickThrough();
        Invalidate();
    }

    public void SetHidden(bool value)
    {
        hidden = value;
        settings.Hidden = value;
        if (hidden)
        {
            if (IsHandleCreated) Visible = false;
        }
        else
        {
            if (!IsHandleCreated) Show();
            else Visible = true;
        }
    }

    public void ApplyBoundsFromSettings()
    {
        Bounds = new Rectangle(settings.X, settings.Y, settings.W, settings.H);
        Invalidate();
    }

    public void Nudge()
    {
        if (IsHandleCreated && Visible) Invalidate();
    }

    private void OnTick()
    {
        if (hidden || !IsHandleCreated || !Visible) return;
        int w = ClientSize.Width, h = ClientSize.Height;
        if (w <= 1 || h <= 1) return;
        if (frame == null || frame.Width != w || frame.Height != h)
        {
            if (frameGraphics != null) { frameGraphics.Dispose(); frameGraphics = null; }
            if (frame != null) { frame.Dispose(); frame = null; }
            try
            {
                frame = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                frameGraphics = Graphics.FromImage(frame);
            }
            catch { return; }
        }
        try
        {
            frameGraphics.CopyFromScreen(Left, Top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
            blurrer.Apply(frame, settings.Blur);
            lastTickError = "";
        }
        catch (Exception ex)
        {
            lastTickError = ex.ToString();
            return;
        }
        tickCount++;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (frame != null && frame.Width == ClientSize.Width && frame.Height == ClientSize.Height)
        {
            g.DrawImageUnscaled(frame, 0, 0);
        }
        else
        {
            g.Clear(Color.FromArgb(24, 24, 24));
        }
        Color tint = settings.TintColor;
        int alpha = Settings.Clamp(settings.TintOpacity, 0, 100) * 255 / 100;
        using (SolidBrush br = new SolidBrush(Color.FromArgb(alpha, tint)))
        {
            g.FillRectangle(br, ClientRectangle);
        }
        // No border or hint is drawn on the overlay itself: the whole box keeps the same blur+tint look
        // whether it is locked or unlocked. The editing hint lives in the control panel.
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (locked || e.Button != MouseButtons.Left) { base.OnMouseDown(e); return; }
        dragStartScreen = Cursor.Position;
        dragStartBounds = Bounds;
        dragMode = HitTestMode(e.Location);
        dragActive = true;
        Capture = true;
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (locked) { base.OnMouseMove(e); return; }
        if (dragActive)
        {
            Point cur = Cursor.Position;
            int dx = cur.X - dragStartScreen.X;
            int dy = cur.Y - dragStartScreen.Y;
            Rectangle r = dragStartBounds;
            int minW = 100, minH = 50;
            Rectangle vs = SystemInformation.VirtualScreen;
            if (dragMode == 16)
            {
                r.X += dx;
                r.Y += dy;
                if (r.X < vs.Left) r.X = vs.Left;
                if (r.Y < vs.Top) r.Y = vs.Top;
                if (r.Right > vs.Right) r.X = vs.Right - r.Width;
                if (r.Bottom > vs.Bottom) r.Y = vs.Bottom - r.Height;
            }
            else
            {
                if ((dragMode & 1) != 0)
                {
                    int right = r.Right;
                    r.X += dx;
                    r.Width = right - r.X;
                    if (r.Width < minW) { r.Width = minW; r.X = right - minW; }
                }
                if ((dragMode & 2) != 0)
                {
                    r.Width += dx;
                    if (r.Width < minW) r.Width = minW;
                }
                if ((dragMode & 4) != 0)
                {
                    int bottom = r.Bottom;
                    r.Y += dy;
                    r.Height = bottom - r.Y;
                    if (r.Height < minH) { r.Height = minH; r.Y = bottom - minH; }
                }
                if ((dragMode & 8) != 0)
                {
                    r.Height += dy;
                    if (r.Height < minH) r.Height = minH;
                }
                if (r.X < vs.Left) { r.Width -= (vs.Left - r.X); r.X = vs.Left; }
                if (r.Y < vs.Top) { r.Height -= (vs.Top - r.Y); r.Y = vs.Top; }
                if (r.Right > vs.Right) r.Width = vs.Right - r.X;
                if (r.Bottom > vs.Bottom) r.Height = vs.Bottom - r.Y;
                if (r.Width < minW) r.Width = minW;
                if (r.Height < minH) r.Height = minH;
            }
            Bounds = r;
            return;
        }
        Cursor = CursorForMode(HitTestMode(e.Location));
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (dragActive)
        {
            dragActive = false;
            Capture = false;
            settings.X = Left;
            settings.Y = Top;
            settings.W = Width;
            settings.H = Height;
            if (UserBoundsChanged != null) UserBoundsChanged(this, EventArgs.Empty);
        }
        base.OnMouseUp(e);
    }

    private int HitTestMode(Point p)
    {
        int m = 8;
        bool l = p.X < m, r = p.X > ClientSize.Width - m, t = p.Y < m, b = p.Y > ClientSize.Height - m;
        int mode = 0;
        if (l) mode |= 1;
        if (r) mode |= 2;
        if (t) mode |= 4;
        if (b) mode |= 8;
        if (mode == 0) mode = 16;
        return mode;
    }

    private static Cursor CursorForMode(int mode)
    {
        if (mode == 16) return Cursors.SizeAll;
        switch (mode)
        {
            case 3: return Cursors.SizeWE;
            case 12: return Cursors.SizeNS;
            case 5: case 10: return Cursors.SizeNWSE;
            case 6: case 9: return Cursors.SizeNESW;
            case 1: case 2: return Cursors.SizeWE;
            case 4: case 8: return Cursors.SizeNS;
        }
        return Cursors.Default;
    }
}
