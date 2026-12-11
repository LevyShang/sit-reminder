using System.Text;

namespace SitReminder;

/// <summary>极简文件日志：按天切分，保留 30 天，避免长期常驻把磁盘写满。</summary>
internal static class Log
{
    private static readonly object Sync = new();
    private static string? _directory;

    public static string LogDirectory => _directory ??= ResolveDirectory();

    // 正常情况下写到 %LOCALAPPDATA%\SitReminder\logs；
    // 如果当前进程没有权限（例如 exe 被放到受限目录、以低完整性运行），退回临时目录，保证还有日志可查。
    private static string ResolveDirectory()
    {
        var preferred = Path.Combine(AppSettings.Directory, "logs");
        try
        {
            System.IO.Directory.CreateDirectory(preferred);
            return preferred;
        }
        catch
        {
            var fallback = Path.Combine(Path.GetTempPath(), "SitReminder", "logs");
            try
            {
                System.IO.Directory.CreateDirectory(fallback);
            }
            catch
            {
                // 都写不了就只能放弃记录。
            }

            return fallback;
        }
    }

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message) => Write("WARN", message, null);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            lock (Sync)
            {
                System.IO.Directory.CreateDirectory(LogDirectory);
                var path = Path.Combine(LogDirectory, $"SitReminder-{DateTime.Now:yyyy-MM-dd}.log");
                var line = new StringBuilder()
                    .Append(DateTime.Now.ToString("HH:mm:ss.fff"))
                    .Append(' ')
                    .Append(level)
                    .Append(' ')
                    .Append(message);
                if (ex is not null)
                {
                    line.AppendLine().Append(ex);
                }

                File.AppendAllText(path, line.AppendLine().ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // 日志失败不能影响主功能。
        }
    }

    public static void CleanupOldLogs(int keepDays = 30)
    {
        try
        {
            if (!System.IO.Directory.Exists(LogDirectory))
            {
                return;
            }

            var cutoff = DateTime.Now.AddDays(-keepDays);
            foreach (var file in System.IO.Directory.EnumerateFiles(LogDirectory, "SitReminder-*.log"))
            {
                if (File.GetLastWriteTime(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
        }
        catch
        {
            // 忽略清理失败。
        }
    }
}
