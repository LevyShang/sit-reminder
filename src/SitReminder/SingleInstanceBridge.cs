using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SitReminder;

/// <summary>
/// 单实例 + 命令行转发。
/// 程序是托盘程序、没有主窗口，所以用一个隐藏窗口接收第二个进程通过 WM_COPYDATA 传来的命令
/// （例如用户点了通知里的“我已站立完成”，系统就会以 juzuo://complete 再拉起一次本 exe）。
/// </summary>
internal static class SingleInstanceBridge
{
    public const string MutexName = @"Local\SitReminder.SingleInstance.v1";

    internal const string HiddenWindowTitle = "SitReminder.HiddenWindow.v1";

    private const int WM_COPYDATA = 0x004A;

    [StructLayout(LayoutKind.Sequential)]
    private struct COPYDATASTRUCT
    {
        public IntPtr dwData;
        public int cbData;
        public IntPtr lpData;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref COPYDATASTRUCT lParam);

    /// <summary>把命令行参数交给已经在运行的实例；找不到主实例时返回 false。</summary>
    public static bool TrySendToRunningInstance(string command)
    {
        var hwnd = FindWindow(null, HiddenWindowTitle);
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        var bytes = Encoding.Unicode.GetBytes(command);
        var size = bytes.Length + 2;
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.Copy(bytes, 0, buffer, bytes.Length);
            Marshal.WriteInt16(buffer, bytes.Length, 0);
            var data = new COPYDATASTRUCT { dwData = 1, cbData = size, lpData = buffer };
            SendMessage(hwnd, WM_COPYDATA, IntPtr.Zero, ref data);
            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>隐藏窗口：只用来接收转发命令，不显示、不进任务栏。</summary>
    internal sealed class CommandWindow : NativeWindow
    {
        public CommandWindow()
        {
            CreateHandle(new CreateParams
            {
                Caption = HiddenWindowTitle,
                X = 0,
                Y = 0,
                Width = 0,
                Height = 0,
                Style = 0,
                ExStyle = 0,
            });
        }

        public event EventHandler<string>? CommandReceived;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_COPYDATA)
            {
                try
                {
                    var data = Marshal.PtrToStructure<COPYDATASTRUCT>(m.LParam);
                    if (data.lpData != IntPtr.Zero && data.cbData > 0)
                    {
                        var text = Marshal.PtrToStringUni(data.lpData, data.cbData / 2)?.TrimEnd('\0') ?? string.Empty;
                        if (text.Length > 0)
                        {
                            CommandReceived?.Invoke(this, text);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("解析转发命令失败", ex);
                }

                m.Result = (IntPtr)1;
                return;
            }

            base.WndProc(ref m);
        }

        public void Destroy() => DestroyHandle();
    }
}
