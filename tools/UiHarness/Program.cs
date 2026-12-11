using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace UiHarness;

// 只用于调试：以 PerMonitorV2 真机 DPI 环境加载 SitReminder.SettingsForm，
// 依次截图「首次打开 / 拖到另一块屏 / 再次打开」，并输出控件尺寸，供修复前后对比。
internal static class Program
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly StringBuilder Report = new();

    [STAThread]
    private static void Main(string[] args)
    {
        var outDir = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "out");
        Directory.CreateDirectory(outDir);

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        var asm = typeof(Program).Assembly.GetReferencedAssemblies()
            .Where(a => a.Name == "久坐提醒")
            .Select(Assembly.Load)
            .FirstOrDefault()
            ?? Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "久坐提醒.dll"));

        var settingsType = asm.GetType("SitReminder.AppSettings", throwOnError: true)!;
        var formType = asm.GetType("SitReminder.SettingsForm", throwOnError: true)!;
        var trayType = asm.GetType("SitReminder.TrayApp", throwOnError: true)!;
        var ctor = formType.GetConstructor(Flags, null, new[] { settingsType, trayType }, null)!;
        var load = settingsType.GetMethod("Load", BindingFlags.Static | BindingFlags.Public)!;
        var settings = load.Invoke(null, null)!;

        Report.AppendLine($"screen0={Screen.PrimaryScreen!.Bounds} work0={Screen.PrimaryScreen.WorkingArea}");
        foreach (var s in Screen.AllScreens)
        {
            Report.AppendLine($"screen {s.DeviceName} primary={s.Primary} bounds={s.Bounds} work={s.WorkingArea}");
        }

        var form = (Form)ctor.Invoke(new[] { settings, null });
        // 固定落在主屏（200%），复现用户“第一次打开”的场景
        form.StartPosition = FormStartPosition.Manual;
        var primaryWork = Screen.PrimaryScreen!.WorkingArea;
        form.Location = new Point(primaryWork.X + 120, primaryWork.Y + 80);
        form.Show();
        Pump(700);
        Describe("first-open-primary", form, Path.Combine(outDir, "before-open-1.png"));

        var current = Screen.FromControl(form);
        var other = Screen.AllScreens.FirstOrDefault(s => s.DeviceName != current.DeviceName);        if (other is not null)
        {
            form.Location = new Point(other.WorkingArea.X + 60, other.WorkingArea.Y + 60);
            Pump(900);
            Describe("after-move", form, Path.Combine(outDir, "before-open-2.png"));
        }

        form.Close();
        Pump(250);

        var form2 = (Form)ctor.Invoke(new[] { settings, null });
        form2.StartPosition = FormStartPosition.Manual;
        form2.Location = new Point(primaryWork.X + 120, primaryWork.Y + 80);
        form2.Show();
        Pump(700);
        Describe("second-open", form2, Path.Combine(outDir, "before-open-3.png"));
        form2.Close();
        Pump(150);

        File.WriteAllText(Path.Combine(outDir, "harness.txt"), Report.ToString());
    }

    private static void Pump(int ms)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms)
        {
            Application.DoEvents();
            Thread.Sleep(20);
        }
    }

    private static void Describe(string label, Form form, string shotPath)
    {
        var footer = (Control?)form.GetType().GetField("_footer", Flags)?.GetValue(form);
        Report.AppendLine($"== {label} ==");
        Report.AppendLine($"form={form.Bounds} client={form.ClientSize} dpi={form.DeviceDpi} screen={Screen.FromControl(form).DeviceName}");

        var content = (Control?)form.GetType().GetField("_content", Flags)?.GetValue(form);
        if (content is not null)
        {
            var needed = content.Padding.Top + content.Padding.Bottom;
            foreach (Control c in content.Controls)
            {
                needed += c.Height + c.Margin.Top + c.Margin.Bottom;
            }
            var overlap = footer is null ? 0 : content.Bounds.Bottom - footer.Bounds.Top;
            Report.AppendLine($"content bounds={content.Bounds} client={content.ClientSize} needed={needed} overflow={needed - content.ClientSize.Height} overlap-footer={overlap}");
        }

        if (footer is not null)
        {
            Report.AppendLine($"footer bounds={footer.Bounds} client={footer.ClientSize}");
            foreach (Control c in footer.Controls)
            {
                if (c is Button b)
                {
                    var clippedX = Math.Max(0, b.Bounds.Right - footer.ClientSize.Width);
                    var clippedY = Math.Max(0, b.Bounds.Bottom - footer.ClientSize.Height);
                    Report.AppendLine($"  button '{b.Text}' bounds={b.Bounds} clippedX={clippedX} clippedY={clippedY}");
                }
            }
        }

        var visible = Rectangle.Intersect(form.Bounds, Screen.FromControl(form).WorkingArea);
        if (visible.Width <= 0 || visible.Height <= 0)
        {
            Report.AppendLine("  (offscreen)");
            return;
        }

        using var bmp = new Bitmap(visible.Width, visible.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(visible.X, visible.Y, 0, 0, visible.Size);
        }

        bmp.Save(shotPath, ImageFormat.Png);
        Report.AppendLine($"  shot={shotPath}");
    }
}
