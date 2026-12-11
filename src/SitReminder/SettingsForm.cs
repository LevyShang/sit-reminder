using System.Drawing;
using System.Windows.Forms;

namespace SitReminder;

/// <summary>设置窗口：所有可调参数都在这里，保存后立即生效。</summary>
internal sealed class SettingsForm : Form
{
    private static readonly Color Accent = Color.FromArgb(22, 163, 74);
    private static readonly Color Hint = Color.FromArgb(107, 114, 128);

    private readonly AppSettings _original;
    private readonly TrayApp _app;

    private NumericUpDown _interval = null!;
    private NumericUpDown _snooze = null!;
    private NumericUpDown _maxSnooze = null!;
    private NumericUpDown _repeat = null!;
    private NumericUpDown _maxRepeats = null!;
    private CheckBox _sound = null!;
    private CheckBox _strong = null!;
    private CheckBox _autoStart = null!;
    private CheckBox _quiet = null!;
    private DateTimePicker _quietStart = null!;
    private DateTimePicker _quietEnd = null!;
    private FlowLayoutPanel _content = null!;
    private Panel _footer = null!;
    private RowStyle _footerRow = null!;
    private bool _fitting;

    public SettingsForm(AppSettings settings, TrayApp app)
    {
        _original = settings;
        _app = app;
        BuildUi();
    }

    private void BuildUi()
    {
        Text = "久坐提醒 · 设置";
        Font = new Font("Microsoft YaHei UI", 9f);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(470, 566);
        BackColor = Color.White;
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
            }
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(0),
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        _footerRow = new RowStyle(SizeType.Absolute, 56f);
        root.RowStyles.Add(_footerRow);
        Controls.Add(root);

        var content = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(14, 10, 14, 4),
            BackColor = Color.White,
        };
        content.SizeChanged += (_, _) => ResizeContent(content);
        root.Controls.Add(content, 0, 0);

        // 1. 提醒节奏
        var rhythmTable = CreateTable();
        _interval = AddNumberRow(rhythmTable, "提醒间隔", settings: _original.IntervalMinutes, min: 1, max: 480, unit: "分钟");
        _snooze = AddNumberRow(rhythmTable, "“稍后”推迟", settings: _original.SnoozeMinutes, min: 1, max: 120, unit: "分钟");
        _maxSnooze = AddNumberRow(rhythmTable, "每轮最多“稍后”", settings: _original.MaxSnoozePerRound, min: 0, max: 10, unit: "次");
        content.Controls.Add(CreateGroup("提醒节奏", rhythmTable));

        // 2. 没理会时
        var ignoreTable = CreateTable();
        _repeat = AddNumberRow(ignoreTable, "重新提醒间隔", settings: _original.RepeatMinutes, min: 1, max: 60, unit: "分钟");
        _maxRepeats = AddNumberRow(ignoreTable, "最多重新提醒", settings: _original.MaxRepeats, min: 0, max: 10, unit: "次");
        AddHintRow(ignoreTable, "关掉通知后会按上面的间隔再次提醒；次数用完后只让托盘图标闪烁，直到你点击“我已站立完成”。");
        content.Controls.Add(CreateGroup("没理会提醒时", ignoreTable));

        // 3. 提醒方式
        var styleTable = CreateTable();
        _sound = AddCheckRow(styleTable, "播放提示音（循环响铃，直到处理）", _original.EnableSound);
        _strong = AddCheckRow(styleTable, "同时弹出置顶小窗（强提醒，需要手动关闭）", _original.StrongWindow);
        content.Controls.Add(CreateGroup("提醒方式", styleTable));

        // 4. 休息时段
        var quietTable = CreateTable();
        _quiet = AddCheckRow(quietTable, "每天中午暂停提醒（默认 11:30–13:00）", _original.QuietEnabled);
        _quietStart = CreateTimePicker(_original.QuietStart);
        _quietEnd = CreateTimePicker(_original.QuietEnd);
        AddTimeRangeRow(quietTable, "暂停时间", _quietStart, _quietEnd);
        AddHintRow(quietTable, "这段时间不发提醒、不响铃；如果提醒正好在时段里弹出，会被收起。结束时间早于开始时间表示跨过午夜。");
        content.Controls.Add(CreateGroup("休息时段", quietTable));

        _quietStart.Enabled = _quiet.Checked;
        _quietEnd.Enabled = _quiet.Checked;
        _quiet.CheckedChanged += (_, _) =>
        {
            _quietStart.Enabled = _quiet.Checked;
            _quietEnd.Enabled = _quiet.Checked;
        };

        // 5. 启动
        var startupTable = CreateTable();
        _autoStart = AddCheckRow(startupTable, "开机自动启动（登录 Windows 后在后台运行）", StartupManager.IsAutoStartEnabled);
        content.Controls.Add(CreateGroup("启动", startupTable));
        ResizeContent(content);
        _content = content;

        // 底部按钮：交给 TableLayoutPanel 自动布局。不要再用 footer.Resize 手算坐标——
        // DPI 缩放时 Resize 会在按钮还没缩放完时就触发，手算的坐标随后又被 Scale 放大一次，
        // 结果按钮跑到 footer 外面（首次打开时只剩顶上一小条，或者干脆看不见）。
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(249, 250, 251),
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(16, 0, 16, 0),
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.Controls.Add(footer, 0, 1);
        _footer = footer;

        var test = new Button
        {
            Text = "发送测试通知",
            Width = 118,
            Height = 32,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(55, 65, 81),
        };
        test.FlatAppearance.BorderColor = Color.FromArgb(209, 213, 219);
        test.Click += (_, _) => _app.TestNotification();
        footer.Controls.Add(test, 0, 0);

        var cancel = new Button
        {
            Text = "取消",
            Width = 78,
            Height = 32,
            Margin = new Padding(0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(55, 65, 81),
        };
        cancel.FlatAppearance.BorderColor = Color.FromArgb(209, 213, 219);
        cancel.Click += (_, _) => Close();

        var save = new Button
        {
            Text = "保存",
            Width = 78,
            Height = 32,
            Margin = new Padding(8, 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Accent,
            ForeColor = Color.White,
        };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) => SaveAndClose();

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0),
        };
        actions.Controls.Add(cancel);
        actions.Controls.Add(save);
        footer.Controls.Add(actions, 2, 0);

        AcceptButton = save;
        CancelButton = cancel;

        FitHeight();
    }

    // 让窗口高度贴合内容，避免出现滚动条或底部被裁掉
    private void FitHeight()
    {
        if (_fitting || _content is null || _footer is null)
        {
            return;
        }

        _fitting = true;
        try
        {
            for (var i = 0; i < 3; i++)
            {
                // 内容区自身的外边距也算进去，否则窗口会比内容矮 6px（200% 下 12px），
                // 最下面那行提示文字会被裁掉一半。
                var needed = _content.Margin.Top + _content.Margin.Bottom
                    + _content.Padding.Top + _content.Padding.Bottom;
                foreach (Control control in _content.Controls)
                {
                    needed += control.Height + control.Margin.Top + control.Margin.Bottom;
                }

                var cap = SystemInformation.WorkingArea.Height - 80;
                var wanted = Math.Min(needed + (int)Math.Round(_footerRow.Height), cap);
                if (wanted < 320)
                {
                    wanted = 320;
                }

                if (ClientSize.Height == wanted)
                {
                    break;
                }

                ClientSize = new Size(ClientSize.Width, wanted);
            }
        }
        finally
        {
            _fitting = false;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        // OnLoad 里量高度时，Scale 还没完全把子控件尺寸算完，量出来会偏小，
        // 表现就是最下面一行提示文字被裁掉。等窗口真正显示、布局稳定后再补一次。
        BeginInvoke(new Action(() =>
        {
            FitHeight();
            Log.Info($"设置窗口已显示：ClientSize={ClientSize.Width}x{ClientSize.Height} DeviceDpi={DeviceDpi}");
        }));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ApplyDpiScale();
        FitHeight();
        Log.Info($"设置窗口 Load：ClientSize={ClientSize.Width}x{ClientSize.Height} DeviceDpi={DeviceDpi}");
    }

    // PerMonitorV2 下窗口尺寸是物理像素，这里按 DPI 手动放大，避免在高分屏上显得过小
    private void ApplyDpiScale()
    {
        var scale = DeviceDpi / 96f;
        if (scale < 1.01f)
        {
            return;
        }

        Scale(new SizeF(scale, scale));
        // 绝对行的行高不会被 Scale 缩放，得手动跟上，否则底部按钮会被裁掉。
        _footerRow.Height = 56f * scale;
        ClientSize = new Size((int)Math.Round(470 * scale), (int)Math.Round(566 * scale));
        Log.Info($"设置窗口按 {scale:0.##} 倍缩放，ClientSize={ClientSize.Width}x{ClientSize.Height}");
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        FitHeight();
    }

    private static void ResizeContent(FlowLayoutPanel content)
    {
        var width = Math.Max(320, content.ClientSize.Width - 30);
        foreach (Control control in content.Controls)
        {
            control.Width = width;
        }
    }

    private void SaveAndClose()
    {
        var updated = _original.Clone();
        updated.IntervalMinutes = (int)_interval.Value;
        updated.SnoozeMinutes = (int)_snooze.Value;
        updated.MaxSnoozePerRound = (int)_maxSnooze.Value;
        updated.RepeatMinutes = (int)_repeat.Value;
        updated.MaxRepeats = (int)_maxRepeats.Value;
        updated.EnableSound = _sound.Checked;
        updated.StrongWindow = _strong.Checked;
        updated.AutoStart = _autoStart.Checked;
        updated.QuietEnabled = _quiet.Checked;
        updated.QuietStart = QuietWindow.ToText(_quietStart.Value.TimeOfDay);
        updated.QuietEnd = QuietWindow.ToText(_quietEnd.Value.TimeOfDay);

        var intervalChanged = updated.IntervalMinutes != _original.IntervalMinutes;
        _app.ApplySettings(updated, intervalChanged);
        Close();
    }

    private static DateTimePicker CreateTimePicker(string text)
    {
        var time = QuietWindow.TryParseTime(text, out var parsed) ? parsed : new TimeSpan(11, 30, 0);
        return new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Width = 74,
            Value = DateTime.Today.Add(time),
            Margin = new Padding(0, 6, 10, 6),
        };
    }

    private static void AddTimeRangeRow(TableLayoutPanel table, string text, DateTimePicker from, DateTimePicker to)
    {
        var row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var line = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 2, 0, 4),
            Anchor = AnchorStyles.Left,
        };

        line.Controls.Add(new Label
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 9, 10, 0),
        });
        line.Controls.Add(from);
        line.Controls.Add(new Label
        {
            Text = "到",
            AutoSize = true,
            Margin = new Padding(0, 9, 10, 0),
        });
        line.Controls.Add(to);

        table.Controls.Add(line, 0, row);
        table.SetColumnSpan(line, 3);
    }

    private static GroupBox CreateGroup(string title, TableLayoutPanel table)

    {
        var group = new GroupBox
        {
            Text = title,
            AutoSize = false,
            Dock = DockStyle.None,
            Width = 410,
            Padding = new Padding(10, 6, 10, 10),
            Margin = new Padding(0, 0, 0, 10),
            ForeColor = Color.FromArgb(31, 41, 55),
        };
        group.Controls.Add(table);
        table.Location = new Point(10, 24);
        LayoutTable(group, table);
        group.SizeChanged += (_, _) => LayoutTable(group, table);
        return group;
    }

    // 表格宽度跟随分组，高度用首选高度撑开，分组高度再按表格回调，避免 AutoSize 把百分比列压成窄条
    private static void LayoutTable(GroupBox group, TableLayoutPanel table)
    {
        var width = Math.Max(240, group.ClientSize.Width - 22);
        if (table.Width != width)
        {
            table.Width = width;
        }

        var needed = table.GetPreferredSize(new Size(width, 0)).Height;
        if (table.Height != needed)
        {
            table.Height = needed;
        }

        var wanted = table.Top + table.Height + group.Padding.Bottom;
        if (group.ClientSize.Height != wanted)
        {
            group.ClientSize = new Size(group.ClientSize.Width, wanted);
        }
    }

    private static TableLayoutPanel CreateTable()
    {
        var table = new TableLayoutPanel
        {
            ColumnCount = 3,
            AutoSize = false,
            Padding = new Padding(4, 4, 4, 0),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46f));
        return table;
    }

    private static NumericUpDown AddNumberRow(TableLayoutPanel table, string text, int settings, int min, int max, string unit)
    {
        var row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 8, 6),
        };

        var number = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(settings, min, max),
            Width = 64,
            TextAlign = HorizontalAlignment.Right,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 4, 4, 4),
        };

        var unitLabel = new Label
        {
            Text = unit,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = Hint,
            Margin = new Padding(0, 6, 0, 6),
        };

        table.Controls.Add(label, 0, row);
        table.Controls.Add(number, 1, row);
        table.Controls.Add(unitLabel, 2, row);
        return number;
    }

    private static CheckBox AddCheckRow(TableLayoutPanel table, string text, bool value)
    {
        var row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var check = new CheckBox
        {
            Text = text,
            Checked = value,
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 6),
        };

        table.Controls.Add(check, 0, row);
        table.SetColumnSpan(check, 3);
        return check;
    }

    private static void AddHintRow(TableLayoutPanel table, string text)
    {
        var row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var label = new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(360, 0),
            ForeColor = Hint,
            Font = new Font("Microsoft YaHei UI", 8f),
            Margin = new Padding(0, 2, 0, 6),
        };

        table.Controls.Add(label, 0, row);
        table.SetColumnSpan(label, 3);
    }
}

