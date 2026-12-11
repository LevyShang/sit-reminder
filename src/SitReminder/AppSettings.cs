using System.Text.Json;
using System.Text.Json.Serialization;

namespace SitReminder;

/// <summary>用户可配置项，保存在 %LOCALAPPDATA%\SitReminder\config.json。</summary>
internal sealed class AppSettings
{
    /// <summary>两次提醒之间的间隔（分钟）。</summary>
    public int IntervalMinutes { get; set; } = 40;

    /// <summary>点“稍后”后推迟的分钟数。</summary>
    public int SnoozeMinutes { get; set; } = 10;

    /// <summary>每一轮提醒里最多允许点几次“稍后”。</summary>
    public int MaxSnoozePerRound { get; set; } = 3;

    /// <summary>通知被关掉后，隔多久重新提醒（分钟）。</summary>
    public int RepeatMinutes { get; set; } = 5;

    /// <summary>通知被关掉后最多重新提醒几次，超过后只让托盘图标闪烁。</summary>
    public int MaxRepeats { get; set; } = 3;

    /// <summary>提醒时是否播放系统提示音（reminder 循环音）。</summary>
    public bool EnableSound { get; set; } = true;

    /// <summary>是否在通知之外再弹一个置顶小窗（强提醒）。</summary>
    public bool StrongWindow { get; set; } = false;

    /// <summary>是否随 Windows 登录自动启动。</summary>
    public bool AutoStart { get; set; } = true;

    /// <summary>是否启用每天的固定暂停时段（默认午休）。</summary>
    public bool QuietEnabled { get; set; } = true;

    /// <summary>暂停时段开始时间，格式 HH:mm。</summary>
    public string QuietStart { get; set; } = "11:30";

    /// <summary>暂停时段结束时间，格式 HH:mm；小于开始时间表示跨过午夜。</summary>
    public string QuietEnd { get; set; } = "13:00";

    /// <summary>是否已经完成首次运行的初始化（快捷方式、协议等）。</summary>
    public bool Initialized { get; set; } = false;

    [JsonIgnore]
    public static string Directory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SitReminder");

    [JsonIgnore]
    public static string FilePath => Path.Combine(Directory, "config.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded is not null)
                {
                    loaded.Normalize();
                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn("读取配置失败，使用默认值：" + ex.Message);
        }

        return new AppSettings();
    }

    public void Save()
    {
        Normalize();
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch (Exception ex)
        {
            Log.Error("保存配置失败", ex);
        }
    }

    private void Normalize()
    {
        IntervalMinutes = Math.Clamp(IntervalMinutes, 1, 480);
        SnoozeMinutes = Math.Clamp(SnoozeMinutes, 1, 120);
        MaxSnoozePerRound = Math.Clamp(MaxSnoozePerRound, 0, 10);
        RepeatMinutes = Math.Clamp(RepeatMinutes, 1, 60);
        MaxRepeats = Math.Clamp(MaxRepeats, 0, 10);

        QuietStart = NormalizeTime(QuietStart, "11:30");
        QuietEnd = NormalizeTime(QuietEnd, "13:00");
    }

    private static string NormalizeTime(string? text, string fallback)
    {
        if (!QuietWindow.TryParseTime(text, out var time) || time < TimeSpan.Zero || time >= TimeSpan.FromDays(1))
        {
            return fallback;
        }

        return QuietWindow.ToText(time);
    }

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
