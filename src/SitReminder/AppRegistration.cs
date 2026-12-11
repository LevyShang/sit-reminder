using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SitReminder;

/// <summary>
/// 让未打包的 Win32 程序被 Windows 通知平台识别：
/// 1) HKCU\Software\Classes\AppUserModelId\&lt;AUMID&gt; 里登记显示名与图标；
/// 2) 注册 juzuo:// 协议，使 Toast 按钮在任何时候都能唤回本程序。
/// </summary>
internal static class AppRegistration
{
    public const string ProtocolScheme = "juzuo";

    public static void Register(string appId, string displayName, string exePath)
    {
        using (var appKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\AppUserModelId\{appId}"))
        {
            appKey.SetValue("DisplayName", displayName, RegistryValueKind.String);
            appKey.SetValue("IconUri", exePath, RegistryValueKind.String);
            appKey.SetValue("ShowInSettings", 1, RegistryValueKind.DWord);
        }

        using (var protoKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProtocolScheme}"))
        {
            protoKey.SetValue(string.Empty, "URL:SitReminder", RegistryValueKind.String);
            protoKey.SetValue("URL Protocol", string.Empty, RegistryValueKind.String);
            using var commandKey = protoKey.CreateSubKey(@"shell\open\command");
            commandKey.SetValue(string.Empty, $"\"{exePath}\" \"%1\"", RegistryValueKind.String);
        }
    }

    /// <summary>返回系统是否已经为该 AUMID 建立通知设置（首次发送前可能不存在）。</summary>
    public static bool IsRegistered(string appId) =>
        Registry.CurrentUser.OpenSubKey($@"Software\Classes\AppUserModelId\{appId}") is not null;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string appId);

    /// <summary>把当前进程标记成指定的应用，任务栏与通知才会把它和快捷方式算作同一个应用。</summary>
    public static bool SetProcessAppId(string appId)
    {
        try
        {
            SetCurrentProcessExplicitAppUserModelID(appId);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("设置进程 AppUserModelID 失败", ex);
            return false;
        }
    }
}
