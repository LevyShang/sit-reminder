using SitReminder.Interop;

namespace SitReminder;

/// <summary>
/// 负责两类快捷方式：
/// 1) 开始菜单里的那个是 Windows 通知平台的“身份凭证”（带 AppUserModelID），必须存在；
/// 2) 启动文件夹里的那个负责开机自启（用户级，不需要管理员权限）。
/// </summary>
internal static class StartupManager
{
    public const string DisplayName = "久坐提醒";

    private static string StartMenuDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Windows\Start Menu\Programs");

    private static string StartupDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Windows\Start Menu\Programs\Startup");

    public static string StartMenuShortcut => Path.Combine(StartMenuDirectory, DisplayName + ".lnk");

    public static string AutoStartShortcut => Path.Combine(StartupDirectory, DisplayName + ".lnk");

    public static string ExecutablePath => Environment.ProcessPath
        ?? Path.Combine(AppContext.BaseDirectory, "SitReminder.exe");

    public static bool IsAutoStartEnabled => File.Exists(AutoStartShortcut);

    /// <summary>自启快捷方式存在且指向当前 exe（用户移动过程序后要重建）。</summary>
    public static bool IsAutoStartUpToDate => IsShortcutUpToDate(AutoStartShortcut, ExecutablePath);

    /// <summary>确保通知身份所需的开始菜单快捷方式与注册表项存在且指向当前 exe。</summary>
    public static void EnsureNotificationIdentity()
    {
        var exe = ExecutablePath;
        try
        {
            Directory.CreateDirectory(StartMenuDirectory);
            if (!IsShortcutUpToDate(StartMenuShortcut, exe))
            {
                ShellLinkWriter.Create(
                    StartMenuShortcut,
                    exe,
                    arguments: string.Empty,
                    description: DisplayName,
                    appUserModelId: ToastService.AppId,
                    iconPath: exe);
                Log.Info("已创建开始菜单快捷方式：" + StartMenuShortcut);
            }

            AppRegistration.Register(ToastService.AppId, DisplayName, exe);
        }
        catch (Exception ex)
        {
            Log.Error("注册通知身份失败", ex);
        }
    }

    public static void SetAutoStart(bool enabled)
    {
        var exe = ExecutablePath;
        try
        {
            if (enabled)
            {
                Directory.CreateDirectory(StartupDirectory);
                if (!IsShortcutUpToDate(AutoStartShortcut, exe))
                {
                    ShellLinkWriter.Create(
                        AutoStartShortcut,
                        exe,
                        arguments: string.Empty,
                        description: DisplayName,
                        appUserModelId: ToastService.AppId,
                        iconPath: exe);
                    Log.Info("已开启开机自启");
                }
            }
            else if (File.Exists(AutoStartShortcut))
            {
                File.Delete(AutoStartShortcut);
                Log.Info("已关闭开机自启");
            }
        }
        catch (Exception ex)
        {
            Log.Error("设置开机自启失败", ex);
        }
    }

    /// <summary>快捷方式不存在、或目标不在当前 exe 上时需要重建（用户可能移动过程序）。</summary>
    private static bool IsShortcutUpToDate(string shortcutPath, string exePath)
    {
        if (!File.Exists(shortcutPath))
        {
            return false;
        }

        try
        {
            var target = ReadShortcutTarget(shortcutPath);
            return string.Equals(target, exePath, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static string? ReadShortcutTarget(string shortcutPath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null)
        {
            return null;
        }

        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        string target = shortcut.TargetPath;
        return target;
    }
}
