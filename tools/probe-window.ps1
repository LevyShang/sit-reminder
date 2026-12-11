# 启动 exe → 打开设置窗口 → 读取窗口尺寸/DPI 并只截取该窗口（不截整屏）
param(
    [string]$ExePath = 'D:\久坐提醒软件\dist\久坐提醒.exe',
    [string]$ShotPath = 'D:\久坐提醒软件\tools\ui-settings.png',
    [switch]$KeepRunning
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class WinProbe {
    delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

    public static string[][] FindAll(string titlePart) {
        var list = new List<string[]>();
        EnumWindows((h, l) => {
            if (!IsWindowVisible(h)) return true;
            var sb = new StringBuilder(512);
            GetWindowText(h, sb, sb.Capacity);
            var t = sb.ToString();
            if (t.IndexOf(titlePart, StringComparison.OrdinalIgnoreCase) < 0) return true;
            uint pid; GetWindowThreadProcessId(h, out pid);
            RECT wr; GetWindowRect(h, out wr);
            RECT cr; GetClientRect(h, out cr);
            list.Add(new[] {
                "hwnd=" + h.ToInt64(), "pid=" + pid, "title=" + t,
                "window=" + (wr.Right - wr.Left) + "x" + (wr.Bottom - wr.Top),
                "client=" + (cr.Right - cr.Left) + "x" + (cr.Bottom - cr.Top),
                "at=" + wr.Left + "," + wr.Top,
                "dpi=" + GetDpiForWindow(h)
            });
            return true;
        }, IntPtr.Zero);
        return list.ToArray();
    }

    public static string[][] All(uint wantPid) {
        var list = new List<string[]>();
        EnumWindows((h, l) => {
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid != wantPid) return true;
            var sb = new StringBuilder(512);
            GetWindowText(h, sb, sb.Capacity);
            RECT wr; GetWindowRect(h, out wr);
            list.Add(new[] { "hwnd=" + h.ToInt64(), "visible=" + IsWindowVisible(h), "title=[" + sb + "]",
                "window=" + (wr.Right - wr.Left) + "x" + (wr.Bottom - wr.Top) });
            return true;
        }, IntPtr.Zero);
        return list.ToArray();
    }

    public static string Screen() {
        return "screen=" + GetSystemMetrics(0) + "x" + GetSystemMetrics(1) + " systemDpi=" + GetDpiForSystem();
    }

    public static void MakePerMonitorAware() {
        SetThreadDpiAwarenessContext(new IntPtr(-3)); // PER_MONITOR_AWARE_V2
    }

    // 由 PowerShell 侧创建位图，这里只提供尺寸和绘制到 HDC
    public static int[] SizeOf(IntPtr hWnd) {
        RECT wr; GetWindowRect(hWnd, out wr);
        return new[] { wr.Right - wr.Left, wr.Bottom - wr.Top };
    }

    public static void RenderTo(IntPtr hWnd, IntPtr hdc) {
        PrintWindow(hWnd, hdc, 2);
    }
}
'@

function Stop-App {
    Get-Process -Name '久坐提醒', 'SitReminder' -ErrorAction SilentlyContinue | ForEach-Object { try { $_.Kill() } catch { } }
    Start-Sleep -Milliseconds 800
    foreach ($img in @('久坐提醒.exe', 'SitReminder.exe')) {
        foreach ($line in (tasklist /FI "IMAGENAME eq $img" /FO CSV /NH 2>$null)) {
            if ($line -match '^"[^"]+","(\d+)"') { taskkill /F /PID ([int]$Matches[1]) 2>$null | Out-Null }
        }
    }
    Start-Sleep -Milliseconds 500
}

function Save-WindowShot([long]$hwndValue, [string]$path) {
    $h = [IntPtr]$hwndValue
    $size = [WinProbe]::SizeOf($h)
    if ($size[0] -le 0 -or $size[1] -le 0) { Write-Output 'SHOT_FAILED'; return }
    $bmp = New-Object System.Drawing.Bitmap($size[0], $size[1])
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [WinProbe]::RenderTo($h, $hdc)
    $g.ReleaseHdc($hdc)
    $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Output ("SHOT=$path " + $size[0] + 'x' + $size[1])
}

Stop-App
[WinProbe]::MakePerMonitorAware()

$dst = Join-Path $env:TEMP ('sitreminder-probe-' + (Get-Date -Format 'HHmmss'))
New-Item -ItemType Directory -Force -Path $dst | Out-Null
$target = Join-Path $dst '久坐提醒.exe'
Copy-Item $ExePath $target -Force

Start-Process -FilePath $target -WorkingDirectory $dst
Start-Sleep -Seconds 5
Start-Process -FilePath $target -ArgumentList 'juzuo://open' | Out-Null
Start-Sleep -Seconds 5

Write-Output ([WinProbe]::Screen())
$hits = [WinProbe]::FindAll('久坐提醒')
if ($hits.Count -eq 0) {
    Write-Output 'NO_WINDOW'
    $proc = Get-Process -Name '久坐提醒' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($proc) {
        Write-Output ('APP_PID=' + $proc.Id)
        foreach ($w in [WinProbe]::All($proc.Id)) { Write-Output ('  ' + ($w -join ' | ')) }
    } else { Write-Output 'APP_NOT_RUNNING' }
} else {
    foreach ($h in $hits) { Write-Output ($h -join ' | ') }
    $hwnd = [long]($hits[0][0].Substring(5))
    Save-WindowShot $hwnd $ShotPath
}

Write-Output '--- log tail ---'
$log = Join-Path $env:LOCALAPPDATA ('SitReminder\logs\SitReminder-' + (Get-Date -Format 'yyyy-MM-dd') + '.log')
if (Test-Path $log) { Get-Content $log -Tail 10 }

if (-not $KeepRunning) {
    Stop-App
    Remove-Item $dst -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Output 'DONE'
