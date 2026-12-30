using StickMenWar.Core;

namespace StickMenWar;

sealed class SettingsForm : Form
{
    readonly ComboBox _mode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    readonly ComboBox _army = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    readonly ComboBox _sport = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    readonly ComboBox _holiday = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    readonly RadioButton _low = new() { Text = "Low", AutoSize = true };
    readonly RadioButton _med = new() { Text = "Medium", AutoSize = true, Checked = true };
    readonly RadioButton _high = new() { Text = "High", AutoSize = true };
    readonly CheckBox _blueTommy = new() { Text = "Tommy gun", AutoSize = true };
    readonly CheckBox _blueBomb = new() { Text = "Bomb launcher", AutoSize = true };
    readonly CheckBox _blueRocket = new() { Text = "Rocket", AutoSize = true };
    readonly CheckBox _blueMg = new() { Text = "Machine gun", AutoSize = true };
    readonly CheckBox _blueFlame = new() { Text = "Flamethrower", AutoSize = true };
    readonly CheckBox _pinkTommy = new() { Text = "Tommy gun", AutoSize = true };
    readonly CheckBox _pinkBomb = new() { Text = "Bomb launcher", AutoSize = true };
    readonly CheckBox _pinkRocket = new() { Text = "Rocket", AutoSize = true };
    readonly CheckBox _pinkMg = new() { Text = "Machine gun", AutoSize = true };
    readonly CheckBox _pinkFlame = new() { Text = "Flamethrower", AutoSize = true };
    readonly CheckBox _sound = new() { Text = "Play sound effects", AutoSize = true };
    readonly CheckBox _reset = new() { Text = "Reset the background after each round", AutoSize = true };
    readonly CheckBox _clean = new() { Text = "Clean carnage off the battlefield", AutoSize = true };
    readonly CheckBox _mouse = new() { Text = "Stickmen react to the mouse", AutoSize = true };
    readonly CheckBox _events = new() { Text = "Random events (supply drop, boss, icons)", AutoSize = true };
    readonly CheckBox _windows = new() { Text = "Stand on open windows and the taskbar", AutoSize = true };
    readonly CheckBox _icons = new() { Text = "Hide behind desktop icons", AutoSize = true };
    readonly GroupBox _weapons = new() { Text = "Classic R weapons  (pistols are always in the mix)" };

    public SettingsForm()
    {
        Text = "StickMen War";
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.Font;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 700);
        Padding = new Padding(0);

        AddModes();
        BuildLayout();
        LoadSettings(SettingsStore.Load());
        _mode.SelectedIndexChanged += (_, _) => SyncEnabled();
        SyncEnabled();
    }

    void AddModes()
    {
        Add(_mode, BattleMode.ClassicR, "Classic R — blood, guns, bombs");
        Add(_mode, BattleMode.ClassicG, "Classic G — water balloons and frisbees");
        Add(_mode, BattleMode.Pie, "Pie fight");
        Add(_mode, BattleMode.Snowball, "Snowball");
        Add(_mode, BattleMode.Confetti, "Confetti");
        Add(_mode, BattleMode.Bubble, "Bubbles");
        Add(_mode, BattleMode.Sports, "Sports");
        Add(_mode, BattleMode.Construction, "Construction");
        Add(_mode, BattleMode.Garden, "Garden");
        Add(_mode, BattleMode.Zombie, "Zombie infection");
        Add(_mode, BattleMode.Holiday, "Holiday");

        Add(_army, ArmyPreset.Duel, "Duel (1v1)");
        Add(_army, ArmyPreset.Patrol, "Patrol (8)");
        Add(_army, ArmyPreset.Skirmish, "Skirmish (16)");
        Add(_army, ArmyPreset.Battle, "Battle (32)");
        Add(_army, ArmyPreset.War, "War (64)");
        Add(_army, ArmyPreset.WorldWar, "World War (128)");

        Add(_sport, SportKind.Soccer, "Soccer (icon ball, goals)");
        Add(_sport, SportKind.Dodgeball, "Dodgeball (icon ball, knockouts)");

        Add(_holiday, HolidayTheme.Auto, "Auto (from the month)");
        Add(_holiday, HolidayTheme.Winter, "Winter");
        Add(_holiday, HolidayTheme.Halloween, "Halloween");
        Add(_holiday, HolidayTheme.Fireworks, "Fireworks");
    }

    static void Add<T>(ComboBox box, T value, string label) where T : struct
    {
        box.Items.Add(new Choice<T>(value, label));
    }

    void BuildLayout()
    {
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16) };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 52,
            Padding = new Padding(12, 8, 12, 8)
        };
        var ok = new Button { Text = "OK", Width = 88, Height = 30 };
        var cancel = new Button { Text = "Cancel", Width = 88, Height = 30, DialogResult = DialogResult.Cancel };
        var apply = new Button { Text = "Apply", Width = 88, Height = 30 };
        var test = new Button { Text = "Test battle", Width = 110, Height = 30 };
        ok.Click += (_, _) => { SaveFromUi(); DialogResult = DialogResult.OK; Close(); };
        apply.Click += (_, _) => SaveFromUi();
        test.Click += (_, _) =>
        {
            SaveFromUi();
            using var preview = new ScreensaverForm(windowed: true);
            preview.ShowDialog(this);
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(apply);
        buttons.Controls.Add(test);
        AcceptButton = ok;
        CancelButton = cancel;

        int y = 8;
        scroll.Controls.Add(LabelAt("Mode", 16, y + 4));
        Place(scroll, _mode, 150, y);
        y += 36;
        scroll.Controls.Add(LabelAt("Army", 16, y + 4));
        Place(scroll, _army, 150, y);
        y += 36;
        scroll.Controls.Add(LabelAt("Aggression", 16, y + 4));
        _low.Location = new Point(150, y + 4);
        _med.Location = new Point(220, y + 4);
        _high.Location = new Point(320, y + 4);
        scroll.Controls.Add(_low);
        scroll.Controls.Add(_med);
        scroll.Controls.Add(_high);
        y += 36;

        _weapons.Location = new Point(16, y);
        _weapons.Size = new Size(520, 148);
        LabelCol(_weapons, "Blue", _blueTommy, _blueBomb, _blueRocket, _blueMg, _blueFlame, 16);
        LabelCol(_weapons, "Pink", _pinkTommy, _pinkBomb, _pinkRocket, _pinkMg, _pinkFlame, 250);
        scroll.Controls.Add(_weapons);
        y += 160;

        scroll.Controls.Add(LabelAt("Sport", 16, y + 4));
        Place(scroll, _sport, 150, y);
        y += 36;
        scroll.Controls.Add(LabelAt("Holiday", 16, y + 4));
        Place(scroll, _holiday, 150, y);
        y += 40;

        foreach (var box in new[] { _sound, _reset, _clean, _mouse, _events, _windows, _icons })
        {
            box.Location = new Point(16, y);
            scroll.Controls.Add(box);
            y += 26;
        }

        var note = new Label
        {
            Text = "Nothing here changes your real wallpaper, icons, or windows. Damage stays on a copy of the desktop.",
            Location = new Point(16, y + 6),
            Size = new Size(510, 36)
        };
        scroll.Controls.Add(note);

        var tip = new ToolTip();
        tip.SetToolTip(_reset, "Restore the original screenshot when the next round starts.");
        tip.SetToolTip(_clean, "Drop blood, goo, and bodies between rounds. Craters, bricks, and flowers stay unless you also reset the background.");
        tip.SetToolTip(_icons, "Icons are read from the desktop list. Men draw behind them until a blast destroys that spot.");

        Controls.Add(scroll);
        Controls.Add(buttons);
    }

    static void Place(Control parent, Control control, int x, int y)
    {
        control.Location = new Point(x, y);
        parent.Controls.Add(control);
    }

    static Label LabelAt(string text, int x, int y) => new() { Text = text, AutoSize = true, Location = new Point(x, y) };

    static void LabelCol(Control parent, string title, CheckBox a, CheckBox b, CheckBox c, CheckBox d, CheckBox e, int x)
    {
        var label = new Label { Text = title, AutoSize = true, Font = new Font(parent.Font, FontStyle.Bold), Location = new Point(x, 24) };
        parent.Controls.Add(label);
        int y = 46;
        foreach (var box in new[] { a, b, c, d, e })
        {
            box.Location = new Point(x, y);
            parent.Controls.Add(box);
            y += 20;
        }
    }

    void LoadSettings(BattleSettings s)
    {
        Select(_mode, s.Mode);
        Select(_army, s.Army);
        Select(_sport, s.Sport);
        Select(_holiday, s.Holiday);
        _low.Checked = s.Aggression == Aggression.Low;
        _med.Checked = s.Aggression == Aggression.Medium;
        _high.Checked = s.Aggression == Aggression.High;
        _blueTommy.Checked = s.BlueTommyGun;
        _blueBomb.Checked = s.BlueBomb;
        _blueRocket.Checked = s.BlueRocket;
        _blueMg.Checked = s.BlueMachineGun;
        _blueFlame.Checked = s.BlueFlame;
        _pinkTommy.Checked = s.PinkTommyGun;
        _pinkBomb.Checked = s.PinkBomb;
        _pinkRocket.Checked = s.PinkRocket;
        _pinkMg.Checked = s.PinkMachineGun;
        _pinkFlame.Checked = s.PinkFlame;
        _sound.Checked = s.Sound;
        _reset.Checked = s.ResetBackgroundEachRound;
        _clean.Checked = s.CleanCarnage;
        _mouse.Checked = s.MouseReactions;
        _events.Checked = s.RandomEvents;
        _windows.Checked = s.WindowsAsCover;
        _icons.Checked = s.IconsAsCover;
    }

    void SaveFromUi()
    {
        var s = new BattleSettings
        {
            Mode = Selected(_mode, BattleMode.ClassicR),
            Army = Selected(_army, ArmyPreset.Skirmish),
            Sport = Selected(_sport, SportKind.Soccer),
            Holiday = Selected(_holiday, HolidayTheme.Auto),
            Aggression = _high.Checked ? Aggression.High : _low.Checked ? Aggression.Low : Aggression.Medium,
            BlueTommyGun = _blueTommy.Checked,
            BlueBomb = _blueBomb.Checked,
            BlueRocket = _blueRocket.Checked,
            BlueMachineGun = _blueMg.Checked,
            BlueFlame = _blueFlame.Checked,
            PinkTommyGun = _pinkTommy.Checked,
            PinkBomb = _pinkBomb.Checked,
            PinkRocket = _pinkRocket.Checked,
            PinkMachineGun = _pinkMg.Checked,
            PinkFlame = _pinkFlame.Checked,
            Sound = _sound.Checked,
            ResetBackgroundEachRound = _reset.Checked,
            CleanCarnage = _clean.Checked,
            MouseReactions = _mouse.Checked,
            RandomEvents = _events.Checked,
            WindowsAsCover = _windows.Checked,
            IconsAsCover = _icons.Checked
        };
        SettingsStore.Save(s);
    }

    void SyncEnabled()
    {
        var mode = Selected(_mode, BattleMode.ClassicR);
        _weapons.Enabled = mode == BattleMode.ClassicR;
        _sport.Enabled = mode == BattleMode.Sports;
        _holiday.Enabled = mode == BattleMode.Holiday;
    }

    static void Select<T>(ComboBox box, T value) where T : struct
    {
        for (int i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is Choice<T> choice && choice.Value.Equals(value))
            {
                box.SelectedIndex = i;
                return;
            }
        }
        if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    static T Selected<T>(ComboBox box, T fallback) where T : struct
    {
        return box.SelectedItem is Choice<T> choice ? choice.Value : fallback;
    }

    readonly record struct Choice<T>(T Value, string Label) where T : struct
    {
        public override string ToString() => Label;
    }
}
