namespace StickMenWar;

sealed class ScreensaverForm : Form
{
    public ScreensaverForm(bool windowed, DesktopScene? scene = null)
    {
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Black;
        KeyPreview = true;
        var view = new BattleControl
        {
            Dock = DockStyle.Fill,
            ExitOnInput = !windowed,
            WindowedTest = windowed
        };
        if (scene != null) view.UseScene(scene);
        view.ExitRequested += (_, _) => Close();

        if (windowed)
        {
            Text = "StickMen War — test  (Esc closes, Space pauses)";
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1100, 640);
            MinimumSize = new Size(720, 420);
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
        }
        else
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Bounds = Screen.PrimaryScreen?.Bounds ?? Screen.AllScreens[0].Bounds;
            KeyDown += (_, _) => Close();
        }

        Controls.Add(view);
    }
}
