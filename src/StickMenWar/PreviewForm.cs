namespace StickMenWar;

sealed class PreviewForm : Form
{
    readonly IntPtr _parent;
    readonly System.Windows.Forms.Timer _fit = new() { Interval = 200 };

    public PreviewForm(IntPtr parent)
    {
        _parent = parent;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        Controls.Add(new BattleControl
        {
            Dock = DockStyle.Fill,
            Preview = true,
            ExitOnInput = false
        });
        _fit.Tick += (_, _) => Fit();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            if (_parent != IntPtr.Zero)
            {
                cp.Style |= NativeMethods.WsChild;
                cp.Parent = _parent;
            }
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_parent != IntPtr.Zero)
            NativeMethods.SetParent(Handle, _parent);
        Fit();
        _fit.Start();
    }

    void Fit()
    {
        if (_parent == IntPtr.Zero || !IsHandleCreated) return;
        if (!NativeMethods.GetClientRect(_parent, out var rect)) return;
        int w = Math.Max(1, rect.Width);
        int h = Math.Max(1, rect.Height);
        if (Bounds.Width != w || Bounds.Height != h || Bounds.X != 0 || Bounds.Y != 0)
            Bounds = new Rectangle(0, 0, w, h);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _fit.Dispose();
        base.Dispose(disposing);
    }
}
