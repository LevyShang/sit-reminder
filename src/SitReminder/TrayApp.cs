using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace SitReminder;

/// <summary>
/// 程序的全部运行逻辑：托盘图标、计时、提醒状态机、菜单与设置窗口的联动。
/// 整个程序没有主窗口，Application.Run 跑的就是这个上下文。
/// </summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly ToastService _toast;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly SingleInstanceBridge.CommandWindow _window;
    private readonly Icon _iconNormal;
    private readonly Icon _iconAlert;
    private readonly Font _boldFont;

    private DateTime _nextRemindAt = DateTime.MaxValue;
    private DateTime _pausedUntil = DateTime.MinValue;
    private bool _reminderActive;
    private bool _trayAlerting;
    private bool _quietActive;
    private int _snoozesUsed;
    private int _repeatsSent;
    private DateTime _lastToastAt = DateTime.MinValue;
    private DateTime _lastVisibilityCheck = DateTime.MinValue;
    private DateTime _lastBlink = DateTime.MinValue;
    private bool _blinkOn;
    private SettingsForm? _settingsForm;
    private StrongReminderForm? _strongForm;
    private bool _exiting;

    public TrayApp(AppSettings settings)
    {
        _settings = settings;
        _toast = new ToastService();
        _iconNormal = TrayIconFactory.CreateNormal();
        _iconAlert = TrayIconFactory.CreateAlert();
        _boldFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);

        _window = new SingleInstanceBridge.CommandWindow();
        _window.CommandReceived += (_, command) => HandleCommand(command);

        _menu = new ContextMenuStrip { ShowImageMargin = false };
        _menu.Opening += (_, _) => RebuildMenu();

        _tray = new NotifyIcon
        {
            Icon = _iconNormal,
            Text = "久坐提醒",
            Visible = true,
            ContextMenuStrip = _menu,
        };
        _tray.DoubleClick += (_, _) => OpenSettings();
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && (_reminderActive || _trayAlerting))
            {
                _tray.ShowBalloonTip(0);
            }
        };

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        ScheduleNext(DateTime.Now);
        Log.Info($"程序启动，间隔 {_settings.IntervalMinutes} 分钟，下次提醒 {_nextRemindAt:HH:mm:ss}");
    }

    /// <summary>处理第二个实例转发过来的命令，或本次启动自带的协议参数。</summary>
    public void HandleCommand(string command)
    {
        // Windows 会把 juzuo://complete 规范化成 juzuo://complete/，还可能带大小写差异，
        // 所以只按结尾的动作名判断，避免误判成“打开设置”。
        var normalized = command.Trim().TrimEnd('/').ToLowerInvariant();
        Log.Info("收到命令：" + command);

        if (normalized.EndsWith("complete", StringComparison.Ordinal))
        {
            Complete();
        }
        else if (normalized.EndsWith("snooze", StringComparison.Ordinal))
        {
            Snooze();
        }
        else if (normalized.EndsWith("pause", StringComparison.Ordinal))
        {
            Pause(TimeSpan.FromMinutes(30));
        }
        else if (normalized.EndsWith("reset", StringComparison.Ordinal))
        {
            ResetCountdown();
        }
        else
        {
            // juzuo://open 或未知动作：打开设置窗口，让用户看到当前状态。
            OpenSettings();
        }
    }

    private void OnTick()
    {
        if (_exiting)
        {
            return;
        }

        var now = DateTime.Now;

        // 午休等固定暂停时段：不发提醒，进入时把还挂着的提醒收起来。
        if (QuietWindow.IsActive(_settings, now))
        {
            if (!_quietActive)
            {
                _quietActive = true;
                var hadReminder = _reminderActive || _trayAlerting;
                _reminderActive = false;
                _trayAlerting = false;
                _snoozesUsed = 0;
                _repeatsSent = 0;
                _toast.ClearReminders();
                CloseStrongWindow();
                ScheduleNext(now);
                Log.Info($"进入暂停时段 {QuietWindow.Describe(_settings)}，暂时不发提醒"
                    + (hadReminder ? "，已收起当前提醒" : string.Empty)
                    + $"；{_nextRemindAt:HH:mm} 恢复");
            }

            UpdateTrayText();
            return;
        }

        if (_quietActive)
        {
            _quietActive = false;
            ScheduleNext(now);
            Log.Info($"暂停时段结束，重新计时，下次提醒 {_nextRemindAt:HH:mm}");
        }

        if (_pausedUntil != DateTime.MinValue)
        {
            if (now < _pausedUntil)
            {
                UpdateTrayText();
                return;
            }

            _pausedUntil = DateTime.MinValue;
            ScheduleNext(now);
            Log.Info("暂停结束，恢复提醒");
        }

        if (_reminderActive)
        {
            CheckUnhandledReminder(now);
        }
        else if (now >= _nextRemindAt)
        {
            FireReminder(auto: true);
        }

        UpdateTray();
    }

    /// <summary>通知被关掉时按设定间隔重新提醒，次数用完后只让托盘图标闪烁。</summary>
    private void CheckUnhandledReminder(DateTime now)
    {
        var interval = TimeSpan.FromMinutes(_settings.RepeatMinutes);
        if (now - _lastToastAt < interval || now - _lastVisibilityCheck < TimeSpan.FromSeconds(20))
        {
            return;
        }

        _lastVisibilityCheck = now;
        if (_toast.ReminderStillVisible())
        {
            return;
        }

        if (_repeatsSent < _settings.MaxRepeats)
        {
            _repeatsSent++;
            Log.Info($"通知已被关闭，第 {_repeatsSent} 次补发");
            ShowToast($"第 {_repeatsSent + 1} 次提醒：该站起来活动一下了");
        }
        else
        {
            _reminderActive = false;
            _trayAlerting = true;
            Log.Info("补发次数已用完，转为托盘图标闪烁");
        }
    }

    private void FireReminder(bool auto)
    {
        _reminderActive = true;
        _trayAlerting = true;
        _repeatsSent = 0;
        _lastVisibilityCheck = DateTime.MinValue;

        var minutes = auto ? _settings.IntervalMinutes : 0;
        var text = auto
            ? $"已经坐了 {minutes} 分钟，起来走两步、拉伸一下肩颈吧。"
            : "这是你手动要求的提醒，起来活动一下吧。";

        if (!ShowToast(text) && _settings.StrongWindow)
        {
            ShowStrongWindow();
        }

        Log.Info(auto ? "到达提醒时间，已发送通知" : "手动触发提醒");
        UpdateTray();
    }

    private bool ShowToast(string subText)
    {
        if (!_toast.IsNotificationAllowed)
        {
            Log.Warn("系统通知被关闭（专注助手或组策略），无法弹出通知");
            _trayAlerting = true;
            return false;
        }

        var allowSnooze = _snoozesUsed < _settings.MaxSnoozePerRound;
        if (!_settings.EnableSound)
        {
            // 声音开关在 XML 里控制，这里用静音变体发送。
            _toast.ShowStandUpReminder(_settings.SnoozeMinutes, allowSnooze, subText, out var error, silent: true);
            if (error.Length > 0)
            {
                Log.Error("发送通知失败：" + error);
                return false;
            }
        }
        else if (!_toast.ShowStandUpReminder(_settings.SnoozeMinutes, allowSnooze, subText, out var error2))
        {
            Log.Error("发送通知失败：" + error2);
            _trayAlerting = true;
            return false;
        }

        _lastToastAt = DateTime.Now;
        _lastVisibilityCheck = DateTime.Now;
        return true;
    }

    /// <summary>用户点了“我已站立完成”。</summary>
    public void Complete()
    {
        _reminderActive = false;
        _trayAlerting = false;
        _snoozesUsed = 0;
        _repeatsSent = 0;
        _toast.ClearReminders();
        CloseStrongWindow();
        ScheduleNext(DateTime.Now);
        Log.Info($"已完成站立，下次提醒 {_nextRemindAt:HH:mm:ss}");
        UpdateTray();
    }

    /// <summary>从现在重新开始计时：休息久了回来、或想重新对齐节奏时用。</summary>
    public void ResetCountdown()
    {
        var wasPaused = _pausedUntil != DateTime.MinValue;
        _pausedUntil = DateTime.MinValue;
        _reminderActive = false;
        _trayAlerting = false;
        _snoozesUsed = 0;
        _repeatsSent = 0;
        _toast.ClearReminders();
        CloseStrongWindow();
        ScheduleNext(DateTime.Now);
        Log.Info(wasPaused
            ? $"已重置计时（同时取消暂停），下次提醒 {_nextRemindAt:HH:mm:ss}"
            : $"已重置计时，下次提醒 {_nextRemindAt:HH:mm:ss}");
        UpdateTray();
    }

    /// <summary>用户点了“稍后”。</summary>

    public void Snooze()
    {
        if (_snoozesUsed >= _settings.MaxSnoozePerRound)
        {
            Log.Info("本轮“稍后”次数已用完");
            return;
        }

        _snoozesUsed++;
        _reminderActive = false;
        _trayAlerting = false;
        _repeatsSent = 0;
        _toast.ClearReminders();
        CloseStrongWindow();
        _nextRemindAt = QuietWindow.AdjustReminder(_settings, DateTime.Now.AddMinutes(_settings.SnoozeMinutes));
        Log.Info($"已稍后 {_settings.SnoozeMinutes} 分钟，下次提醒 {_nextRemindAt:HH:mm:ss}");
        UpdateTray();
    }

    private void ScheduleNext(DateTime from)
    {
        _nextRemindAt = QuietWindow.AdjustReminder(_settings, from.AddMinutes(_settings.IntervalMinutes));
    }

    private void Pause(TimeSpan duration)
    {
        _pausedUntil = DateTime.Now.Add(duration);
        _reminderActive = false;
        _trayAlerting = false;
        _toast.ClearReminders();
        CloseStrongWindow();
        Log.Info($"已暂停到 {_pausedUntil:HH:mm:ss}");
        UpdateTray();
    }

    private void PauseUntilTomorrow()
    {
        var tomorrow = DateTime.Today.AddDays(1).AddHours(8);
        _pausedUntil = tomorrow;
        _reminderActive = false;
        _trayAlerting = false;
        _toast.ClearReminders();
        CloseStrongWindow();
        Log.Info($"已暂停到明天 {tomorrow:HH:mm}");
        UpdateTray();
    }

    private void ResumeNow()
    {
        if (_pausedUntil == DateTime.MinValue)
        {
            return;
        }

        _pausedUntil = DateTime.MinValue;
        ScheduleNext(DateTime.Now);
        Log.Info("已手动恢复提醒");
        UpdateTray();
    }

    private void UpdateTray()
    {
        var attention = _reminderActive || _trayAlerting;

        if (attention)
        {
            var now = DateTime.Now;
            if ((now - _lastBlink).TotalMilliseconds >= 600)
            {
                _lastBlink = now;
                _blinkOn = !_blinkOn;
                _tray.Icon = _blinkOn ? _iconAlert : _iconNormal;
            }
        }
        else if (_tray.Icon != _iconNormal)
        {
            _tray.Icon = _iconNormal;
        }

        UpdateTrayText();
    }

    private void UpdateTrayText()
    {
        var text = _pausedUntil != DateTime.MinValue
            ? $"久坐提醒 · 已暂停，{_pausedUntil:HH:mm} 恢复"
            : _reminderActive || _trayAlerting
                ? "久坐提醒 · 该站起来活动了"
                : QuietWindow.IsActive(_settings, DateTime.Now)
                    ? $"久坐提醒 · 休息时段，{_nextRemindAt:HH:mm} 恢复"
                    : $"久坐提醒 · 下次 {_nextRemindAt:HH:mm}";

        if (text.Length > 62)
        {
            text = text[..62];
        }

        if (_tray.Text != text)
        {
            _tray.Text = text;
        }
    }

    private void RebuildMenu()
    {
        _menu.Items.Clear();

        var status = new ToolStripMenuItem(StatusText()) { Enabled = false };
        _menu.Items.Add(status);

        var reset = new ToolStripMenuItem($"重置计时（从现在起 {_settings.IntervalMinutes} 分钟）");
        reset.Click += (_, _) => ResetCountdown();
        _menu.Items.Add(reset);

        _menu.Items.Add(new ToolStripSeparator());

        var attention = _reminderActive || _trayAlerting;

        var complete = new ToolStripMenuItem("我已站立完成") { Enabled = attention };
        if (attention)
        {
            complete.Font = _boldFont;
        }

        complete.Click += (_, _) => Complete();
        _menu.Items.Add(complete);

        var snoozesLeft = Math.Max(0, _settings.MaxSnoozePerRound - _snoozesUsed);
        var snooze = new ToolStripMenuItem($"稍后 {_settings.SnoozeMinutes} 分钟（本轮还剩 {snoozesLeft} 次）")
        {
            Enabled = attention && snoozesLeft > 0,
        };
        snooze.Click += (_, _) => Snooze();
        _menu.Items.Add(snooze);

        _menu.Items.Add(new ToolStripSeparator());

        var remindNow = new ToolStripMenuItem("立即提醒一次");
        remindNow.Click += (_, _) => FireReminder(auto: false);
        _menu.Items.Add(remindNow);

        if (_pausedUntil != DateTime.MinValue)
        {
            var resume = new ToolStripMenuItem($"恢复提醒（{_pausedUntil:HH:mm} 自动恢复）");
            resume.Click += (_, _) => ResumeNow();
            _menu.Items.Add(resume);
        }
        else
        {
            var pause = new ToolStripMenuItem("暂停提醒");
            pause.DropDownItems.Add(CreateItem("暂停 30 分钟", () => Pause(TimeSpan.FromMinutes(30))));
            pause.DropDownItems.Add(CreateItem("暂停 1 小时", () => Pause(TimeSpan.FromHours(1))));
            pause.DropDownItems.Add(CreateItem("暂停 2 小时", () => Pause(TimeSpan.FromHours(2))));
            pause.DropDownItems.Add(CreateItem("今天不再提醒", PauseUntilTomorrow));
            _menu.Items.Add(pause);
        }

        _menu.Items.Add(new ToolStripSeparator());

        var settings = new ToolStripMenuItem("设置...");
        settings.Click += (_, _) => OpenSettings();
        _menu.Items.Add(settings);

        var autoStart = new ToolStripMenuItem("开机自动启动") { Checked = StartupManager.IsAutoStartEnabled };
        autoStart.Click += (_, _) =>
        {
            var next = !StartupManager.IsAutoStartEnabled;
            StartupManager.SetAutoStart(next);
            _settings.AutoStart = next;
            _settings.Save();
        };
        _menu.Items.Add(autoStart);

        var logs = new ToolStripMenuItem("打开日志文件夹");
        logs.Click += (_, _) => OpenLogFolder();
        _menu.Items.Add(logs);

        _menu.Items.Add(new ToolStripSeparator());

        var exit = new ToolStripMenuItem("退出");
        exit.Click += (_, _) => ExitApp();
        _menu.Items.Add(exit);
    }

    private static ToolStripMenuItem CreateItem(string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private string StatusText()
    {
        if (_pausedUntil != DateTime.MinValue)
        {
            var left = _pausedUntil - DateTime.Now;
            return left.TotalMinutes > 0
                ? $"已暂停，{_pausedUntil:HH:mm} 恢复（还有 {Math.Ceiling(left.TotalMinutes)} 分钟）"
                : $"已暂停，{_pausedUntil:HH:mm} 恢复";
        }

        if (_reminderActive || _trayAlerting)
        {
            return _repeatsSent > 0
                ? $"等待确认：该站起来了（已补发 {_repeatsSent} 次）"
                : "等待确认：该站起来了";
        }

        if (QuietWindow.IsActive(_settings, DateTime.Now))
        {
            return $"休息时段 {QuietWindow.Describe(_settings)}，{_nextRemindAt:HH:mm} 恢复提醒";
        }

        var remaining = _nextRemindAt - DateTime.Now;
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        return $"下次提醒 {_nextRemindAt:HH:mm}（还有 {Math.Max(1, Math.Round(remaining.TotalMinutes))} 分钟）";
    }

    private void OpenSettings()
    {
        if (_settingsForm is { IsDisposed: false } form)
        {
            form.Show();
            form.Activate();
            return;
        }

        _settingsForm = new SettingsForm(_settings, this);
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.Show();
    }

    /// <summary>设置窗口保存后调用。</summary>
    public void ApplySettings(AppSettings updated, bool intervalChanged)
    {
        var oldInterval = _settings.IntervalMinutes;

        _settings.IntervalMinutes = updated.IntervalMinutes;
        _settings.SnoozeMinutes = updated.SnoozeMinutes;
        _settings.MaxSnoozePerRound = updated.MaxSnoozePerRound;
        _settings.RepeatMinutes = updated.RepeatMinutes;
        _settings.MaxRepeats = updated.MaxRepeats;
        _settings.EnableSound = updated.EnableSound;
        _settings.StrongWindow = updated.StrongWindow;
        _settings.AutoStart = updated.AutoStart;
        _settings.QuietEnabled = updated.QuietEnabled;
        _settings.QuietStart = updated.QuietStart;
        _settings.QuietEnd = updated.QuietEnd;
        _settings.Save();

        if (updated.AutoStart != StartupManager.IsAutoStartEnabled)
        {
            StartupManager.SetAutoStart(updated.AutoStart);
        }

        if (intervalChanged && !_reminderActive && _pausedUntil == DateTime.MinValue)
        {
            ScheduleNext(DateTime.Now);
            Log.Info($"间隔改为 {oldInterval} → {_settings.IntervalMinutes} 分钟，重新计时");
        }

        if (!_reminderActive && _pausedUntil == DateTime.MinValue)
        {
            // 改了午休时段后立刻按新规则重排，避免还停在旧时间点上。
            ScheduleNext(DateTime.Now);
        }

        UpdateTray();
    }

    public void TestNotification()
    {        var allowSnooze = _snoozesUsed < _settings.MaxSnoozePerRound;
        if (_toast.ShowStandUpReminder(_settings.SnoozeMinutes, allowSnooze,
                "这是一条测试通知，说明一切正常。", out var error))
        {
            _lastToastAt = DateTime.Now;
            _lastVisibilityCheck = DateTime.Now;
        }
        else
        {
            Log.Error("测试通知失败：" + error);
            MessageBox.Show("通知发送失败：\n" + error +
                            "\n\n请检查：Windows 设置 → 系统 → 通知 → 找到“久坐提醒”并允许。",
                "久坐提醒", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowStrongWindow()
    {
        if (_strongForm is { IsDisposed: false } existing)
        {
            existing.Activate();
            return;
        }

        _strongForm = new StrongReminderForm(this, _settings.SnoozeMinutes,
            allowSnooze: _snoozesUsed < _settings.MaxSnoozePerRound);
        _strongForm.FormClosed += (_, _) => _strongForm = null;
        _strongForm.Show();
    }

    private void CloseStrongWindow()
    {
        if (_strongForm is { IsDisposed: false } form)
        {
            form.Close();
        }

        _strongForm = null;
    }

    private void OpenLogFolder()
    {
        try
        {
            Directory.CreateDirectory(Log.LogDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = Log.LogDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Error("打开日志文件夹失败", ex);
        }
    }

    /// <summary>首次运行时打个招呼，用户才知道程序已经在后台跑起来了。</summary>
    public void ShowWelcome()
    {
        _toast.ShowSimple(
            "久坐提醒已在后台运行",
            $"下次提醒 {_nextRemindAt:HH:mm}。右键托盘图标可以修改设置、暂停或退出。",
            out _);
    }

    public void ExitApp()
    {
        _exiting = true;
        _timer.Stop();
        _toast.ClearReminders();
        ExitThread();
    }

    protected override void ExitThreadCore()
    {
        _exiting = true;
        _timer?.Stop();
        _timer?.Dispose();

        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }

        _window?.Destroy();
        _menu?.Dispose();
        _iconNormal?.Dispose();
        _iconAlert?.Dispose();
        _boldFont?.Dispose();

        Log.Info("程序退出");
        base.ExitThreadCore();
    }
}
