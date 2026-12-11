using System.Windows.Forms;

namespace SitReminder;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var command = args.Length > 0 ? args[0] : string.Empty;

        // 单实例：第二条启动只负责把命令（例如 juzuo://complete）转交给常驻实例。
        using var mutex = new Mutex(initiallyOwned: true, SingleInstanceBridge.MutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            SingleInstanceBridge.TrySendToRunningInstance(command);
            return;
        }

        try
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        }
        catch
        {
            // 某些远程会话不支持 PerMonitorV2，退回默认即可。
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Error("界面线程异常", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("未处理异常", e.ExceptionObject as Exception);

        try
        {
            Run(command);
        }
        catch (Exception ex)
        {
            Log.Error("启动失败", ex);
            ReportFatal(ex);
        }
        finally
        {
            try
            {
                mutex.ReleaseMutex();
            }
            catch
            {
                // 未持有互斥量时忽略。
            }
        }
    }

    // 托盘程序没有控制台，出问题时必须让用户看见，否则就是「双击没反应」。
    private static void ReportFatal(Exception ex)
    {
        try
        {
            var logHint = Log.LogDirectory;
            MessageBox.Show(
                "久坐提醒启动失败，错误信息：\n\n" + ex.Message +
                "\n\n日志目录：\n" + logHint +
                "\n\n常见原因：exe 所在目录不允许写入，或程序被安全软件拦住。\n" +
                "可以把 exe 移到其它目录（例如桌面）再试一次。",
                "久坐提醒",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch
        {
            // 连弹窗都失败就没办法了。
        }
    }

    private static void Run(string command)
    {
        Log.CleanupOldLogs(30);

        var settings = AppSettings.Load();
        var firstRun = !settings.Initialized;

        StartupManager.EnsureNotificationIdentity();
        AppRegistration.SetProcessAppId(ToastService.AppId);

        if (firstRun)
        {
            StartupManager.SetAutoStart(settings.AutoStart);
            settings.Initialized = true;
            settings.Save();
            Log.Info("首次运行：已完成快捷方式与协议注册");
        }
        else if (settings.AutoStart && !StartupManager.IsAutoStartUpToDate)
        {
            // 自启快捷方式缺失、或仍指向旧位置的 exe（比如用户把程序移动过），这里重建一次。
            StartupManager.SetAutoStart(true);
        }

        var app = new TrayApp(settings);

        if (!string.IsNullOrWhiteSpace(command))
        {
            app.HandleCommand(command);
        }
        else if (firstRun)
        {
            app.ShowWelcome();
        }

        Application.Run(app);
    }
}
