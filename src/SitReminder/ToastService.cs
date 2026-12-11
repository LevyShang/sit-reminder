using System.Text;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace SitReminder;

/// <summary>负责发送 Win11 原生的站立提醒 Toast，并提供通知中心的查询/清理。</summary>
internal sealed class ToastService
{
    /// <summary>Toast 归属的应用 ID，必须与开始菜单快捷方式里的 AppUserModelID 一致。</summary>
    public const string AppId = "SitReminder.Desktop.1";

    private const string Tag = "standup";
    private const string Group = "sitreminder";

    private readonly ToastNotifier _notifier;

    public ToastService()
    {
        _notifier = ToastNotificationManager.CreateToastNotifier(AppId);
    }

    /// <summary>系统当前是否允许本应用发通知（被专注助手/组策略关闭时为 false）。</summary>
    public NotificationSetting Setting => _notifier.Setting;

    public bool IsNotificationAllowed => _notifier.Setting == NotificationSetting.Enabled;

    /// <summary>发送一条“该站起来了”的常驻提醒，返回是否成功。</summary>
    public bool ShowStandUpReminder(int snoozeMinutes, bool allowSnooze, string subText, out string error, bool silent = false)
    {
        error = string.Empty;
        try
        {
            var xml = new XmlDocument();
            xml.LoadXml(BuildReminderXml(snoozeMinutes, allowSnooze, subText, silent));
            var toast = new ToastNotification(xml)
            {
                Tag = Tag,
                Group = Group,
            };
            _notifier.Show(toast);
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    /// <summary>发送一条没有按钮的普通提示（首次运行等场景）。</summary>
    public bool ShowSimple(string title, string body, out string error)
    {
        error = string.Empty;
        try
        {
            var xml = new XmlDocument();
            xml.LoadXml(
                "<toast activationType=\"protocol\" launch=\"juzuo://open\">" +
                "<visual><binding template=\"ToastGeneric\">" +
                "<text>" + Escape(title) + "</text>" +
                "<text>" + Escape(body) + "</text>" +
                "</binding></visual>" +
                "<audio silent=\"true\" />" +
                "</toast>");

            _notifier.Show(new ToastNotification(xml) { Tag = "info", Group = Group });
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    /// <summary>通知中心里是否还存在我们尚未处理的那条提醒（用户点了 X 就会消失）。</summary>
    public bool ReminderStillVisible()
    {
        try
        {
            var history = ToastNotificationManager.History.GetHistory(AppId);
            foreach (var toast in history)
            {
                if (toast.Tag == Tag)
                {
                    return true;
                }
            }
        }
        catch
        {
            // 查询失败时按“仍可见”处理，避免重复轰炸。
            return true;
        }

        return false;
    }

    public void ClearReminders()
    {
        try
        {
            ToastNotificationManager.History.Remove(Tag, Group, AppId);
        }
        catch
        {
            // 通知中心可能已无该条，忽略。
        }
    }

    private static string BuildReminderXml(int snoozeMinutes, bool allowSnooze, string subText, bool silent)
    {
        var xml = new StringBuilder();
        xml.Append("<toast scenario=\"reminder\" activationType=\"protocol\" launch=\"juzuo://open\">");
        xml.Append("<visual><binding template=\"ToastGeneric\">");
        xml.Append("<text>该站起来活动一下了</text>");
        xml.Append("<text>").Append(Escape(subText)).Append("</text>");
        xml.Append("</binding></visual>");
        xml.Append("<actions>");
        xml.Append("<action content=\"我已站立完成\" activationType=\"protocol\" arguments=\"juzuo://complete\" />");
        if (allowSnooze)
        {
            xml.Append("<action content=\"稍后 ").Append(snoozeMinutes)
               .Append(" 分钟\" activationType=\"protocol\" arguments=\"juzuo://snooze\" />");
        }

        xml.Append("</actions>");
        if (!silent)
        {
            xml.Append("<audio src=\"ms-winsoundevent:Notification.Reminder\" loop=\"true\" />");
        }
        else
        {
            xml.Append("<audio silent=\"true\" />");
        }

        xml.Append("</toast>");
        return xml.ToString();
    }

    private static string Escape(string text) => text
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;");
}
