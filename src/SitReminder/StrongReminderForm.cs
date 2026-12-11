using System.Drawing;
using System.Windows.Forms;

namespace SitReminder;

/// <summary>可选的强提醒小窗：置顶、无边框，必须点按钮才会消失。</summary>
internal sealed class StrongReminderForm : Form
{
    private static readonly Color Accent = Color.FromArgb(22, 163, 74);

    private readonly TrayApp _app;

    public StrongReminderForm(TrayApp app, int snoozeMinutes, bool allowSnooze)
    {
        _app = app;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.White;
        Size = new Size(430, 206);
        Font = new Font("Microsoft YaHei UI", 9f);

        var screen = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + 96);

        var bar = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = Accent };

        var title = new Label
        {
            Text = "该站起来了",
            Font = new Font("Microsoft YaHei UI", 17f, FontStyle.Bold),
            ForeColor = Color.FromArgb(17, 24, 39),
            AutoSize = true,
            Location = new Point(28, 26),
        };

        var body = new Label
        {
            Text = "已经坐了很久，站起来活动 1 分钟，\n喝口水、看看远处，对眼睛和腰都好。",
            ForeColor = Color.FromArgb(75, 85, 99),
            AutoSize = true,
            Location = new Point(30, 72),
        };

        var complete = new Button
        {
            Text = "我已站立完成",
            Width = 132,
            Height = 36,
            FlatStyle = FlatStyle.Flat,
            BackColor = Accent,
            ForeColor = Color.White,
        };
        complete.FlatAppearance.BorderSize = 0;
        complete.Click += (_, _) =>
        {
            Close();
            _app.Complete();
        };

        complete.Left = 30;
        complete.Top = 148;

        Controls.Add(bar);
        Controls.Add(title);
        Controls.Add(body);
        Controls.Add(complete);

        if (allowSnooze)
        {
            var snooze = new Button
            {
                Text = $"稍后 {snoozeMinutes} 分钟",
                Width = 116,
                Height = 36,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(243, 244, 246),
                ForeColor = Color.FromArgb(55, 65, 81),
            };
            snooze.FlatAppearance.BorderColor = Color.FromArgb(209, 213, 219);
            snooze.Click += (_, _) =>
            {
                Close();
                _app.Snooze();
            };
            snooze.Left = 30 + complete.Width + 10;
            snooze.Top = complete.Top;
            Controls.Add(snooze);
        }

        // 无边框窗口，允许拖动到别处。
        Point dragOffset = Point.Empty;
        bool dragging = false;
        MouseDown += (_, e) =>
        {
            dragging = true;
            dragOffset = e.Location;
        };
        MouseUp += (_, _) => dragging = false;
        MouseMove += (_, e) =>
        {
            if (dragging)
            {
                Left += e.X - dragOffset.X;
                Top += e.Y - dragOffset.Y;
            }
        };
    }
}
