using System.Globalization;

namespace SitReminder;

/// <summary>每天的固定暂停时段（默认午休 11:30–13:00）：这段时间里不发提醒、不响铃。</summary>
internal static class QuietWindow
{
    public const string Format = @"hh\:mm";

    public static bool TryParseTime(string? text, out TimeSpan time)
    {
        return TimeSpan.TryParseExact((text ?? string.Empty).Trim(), Format, CultureInfo.InvariantCulture, out time);
    }

    public static string ToText(TimeSpan time)
    {
        return $"{(int)time.TotalHours:00}:{time.Minutes:00}";
    }

    /// <summary>启用了且两端时间合法、不相同。</summary>
    public static bool IsEnabled(AppSettings settings)
    {
        if (!settings.QuietEnabled)
        {
            return false;
        }

        return TryParseTime(settings.QuietStart, out var start)
            && TryParseTime(settings.QuietEnd, out var end)
            && start != end;
    }

    public static bool IsActive(AppSettings settings, DateTime now)
    {
        if (!IsEnabled(settings))
        {
            return false;
        }

        TryParseTime(settings.QuietStart, out var start);
        TryParseTime(settings.QuietEnd, out var end);
        var timeOfDay = now.TimeOfDay;

        // 开始时间大于结束时间表示跨过午夜，例如 23:00–01:00。
        return start < end
            ? timeOfDay >= start && timeOfDay < end
            : timeOfDay >= start || timeOfDay < end;
    }

    /// <summary>now 之后（不含 now）最近的一次暂停结束时刻。</summary>
    public static DateTime NextEndAfter(AppSettings settings, DateTime now)
    {
        TryParseTime(settings.QuietEnd, out var end);
        var candidate = now.Date.Add(end);
        return candidate <= now ? candidate.AddDays(1) : candidate;
    }

    /// <summary>候选提醒时刻若落在暂停时段内，顺延到暂停结束后的下一个间隔。</summary>
    public static DateTime AdjustReminder(AppSettings settings, DateTime candidate)
    {
        if (!IsEnabled(settings))
        {
            return candidate;
        }

        for (var i = 0; i < 4 && IsActive(settings, candidate); i++)
        {
            candidate = NextEndAfter(settings, candidate).AddMinutes(settings.IntervalMinutes);
        }

        return candidate;
    }

    public static string Describe(AppSettings settings)
    {
        return $"{settings.QuietStart}–{settings.QuietEnd}";
    }
}
