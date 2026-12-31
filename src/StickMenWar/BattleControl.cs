using System.Diagnostics;
using StickMenWar.Core;

namespace StickMenWar;

sealed class BattleControl : Control
{
    public bool ExitOnInput { get; set; }
    public bool Preview { get; set; }
    public bool WindowedTest { get; set; }
    public event EventHandler? ExitRequested;

    readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    readonly Stopwatch _clock = new();
    BattleWorld? _world;
    DesktopScene? _scene;
    Bitmap? _terrain;
    bool _booted;
    bool _paused;
    bool _cursorHidden;
    Point _anchor;
    bool _haveAnchor;
    DateTime _startedUtc;
    DateTime _lastMoveUtc;
    Point _lastMouse;

    public BattleControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Black;
        TabStop = true;
        _timer.Tick += (_, _) => Frame();
    }

    public void TogglePause() => _paused = !_paused;

    public void UseScene(DesktopScene scene)
    {
        if (ReferenceEquals(_scene, scene)) return;
        _scene?.Dispose();
        _scene = scene;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _timer.Start();
        _startedUtc = DateTime.UtcNow;
    }

    void Frame()
    {
        if (!IsHandleCreated || IsDisposed) return;
        try
        {
            if (!_booted)
            {
                if (ClientSize.Width < 40 || ClientSize.Height < 40) return;
                Boot();
            }
            if (_world == null || _terrain == null || _paused)
            {
                Invalidate();
                return;
            }

            float dt = (float)_clock.Elapsed.TotalSeconds;
            _clock.Restart();
            if (dt <= 0f || dt > 0.05f) dt = 1f / 60f;

            var mouse = PointToClient(Cursor.Position);
            float sx = Math.Max(0.01f, ClientSize.Width / _world.Width);
            float sy = Math.Max(0.01f, ClientSize.Height / _world.Height);
            bool moving = (DateTime.UtcNow - _lastMoveUtc).TotalSeconds < 0.18;
            _world.Update(dt, new CursorSample
            {
                X = mouse.X / sx,
                Y = mouse.Y / sy,
                Moving = moving && _world.Settings.MouseReactions
            });

            if (_world.ConsumeTerrainRestore() && _scene != null)
            {
                using var restore = Graphics.FromImage(_terrain);
                restore.DrawImage(_scene.Background, 0, 0, _terrain.Width, _terrain.Height);
            }
            if (_world.PendingTerrain.Count > 0)
            {
                using var tg = Graphics.FromImage(_terrain);
                tg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                foreach (var stamp in _world.PendingTerrain)
                    BattlePainter.ApplyStamp(tg, stamp);
                _world.PendingTerrain.Clear();
            }

            if (_world.Settings.Sound && !Preview)
            {
                foreach (var sound in _world.Sounds)
                    SoftAudio.Play(sound);
            }
            Invalidate();
        }
        catch (Exception ex)
        {
            _timer.Stop();
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StickMenWar");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "last-error.txt"), ex.ToString());
            }
            catch { /* ignore */ }
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    void Boot()
    {
        var settings = SettingsStore.Load();
        SoftAudio.Enabled = settings.Sound && !Preview;
        _scene ??= DesktopScene.Build(ClientSize);
        _terrain = new Bitmap(_scene.Background);
        _world = new BattleWorld(settings) { SmallPreview = Preview };
        _world.Configure(_scene.Background.Width, _scene.Background.Height);
        _world.SetPlatforms(_scene.Platforms);
        _world.SetIcons(_scene.Icons);
        _world.Start();
        _booted = true;
        _clock.Restart();
        _startedUtc = DateTime.UtcNow;
        if (ExitOnInput)
        {
            Cursor.Hide();
            _cursorHidden = true;
        }
        Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_world == null || _terrain == null || _scene == null)
        {
            e.Graphics.Clear(Color.Black);
            return;
        }
        var g = e.Graphics;
        float sx = ClientSize.Width / Math.Max(1f, _world.Width);
        float sy = ClientSize.Height / Math.Max(1f, _world.Height);
        var state = g.Save();
        g.ScaleTransform(sx, sy);
        BattlePainter.Draw(g, _world, _terrain, _scene.IconImages, _scene.BallImage);
        g.Restore(state);
        if (_paused && WindowedTest)
        {
            using var font = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Color.White);
            g.DrawString("Paused", font, brush, 16, 16);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int dx = e.X - _lastMouse.X;
        int dy = e.Y - _lastMouse.Y;
        if (dx * dx + dy * dy > 4)
        {
            _lastMoveUtc = DateTime.UtcNow;
            _lastMouse = e.Location;
        }
        if (ExitOnInput && _booted && (DateTime.UtcNow - _startedUtc).TotalSeconds > 0.75)
        {
            if (!_haveAnchor)
            {
                _anchor = e.Location;
                _haveAnchor = true;
            }
            else
            {
                int mx = e.X - _anchor.X;
                int my = e.Y - _anchor.Y;
                if (mx * mx + my * my > 144)
                    ExitRequested?.Invoke(this, EventArgs.Empty);
            }
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (ExitOnInput && _booted && (DateTime.UtcNow - _startedUtc).TotalSeconds > 0.4)
            ExitRequested?.Invoke(this, EventArgs.Empty);
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (ExitOnInput)
            ExitRequested?.Invoke(this, EventArgs.Empty);
        else if (e.KeyCode == Keys.Space)
            TogglePause();
        base.OnKeyDown(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _terrain?.Dispose();
            _scene?.Dispose();
            if (_cursorHidden) Cursor.Show();
        }
        base.Dispose(disposing);
    }
}
