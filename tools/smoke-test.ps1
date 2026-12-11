# 冒烟测试：用发布出来的单文件 exe 跑一轮完整提醒流程，并打印日志
# 用法：pwsh -File tools\smoke-test.ps1
# 说明：脚本会临时把配置改成 1 分钟间隔，跑完自动还原（没有原配置就删掉）
# 注意：沙箱里 Get-Process 看不到外部会话的进程，统一用 tasklist / taskkill 判断
$ErrorActionPreference = 'Stop'
$cfgDir = Join-Path $env:LOCALAPPDATA 'SitReminder'
$cfgPath = Join-Path $cfgDir 'config.json'
$backupPath = Join-Path $cfgDir 'config.smoke-backup.json'
$logPath = Join-Path $cfgDir ('logs\SitReminder-' + (Get-Date -Format 'yyyy-MM-dd') + '.log')

function Get-AppPids {
    $out = @()
    foreach ($img in @('久坐提醒.exe', 'SitReminder.exe')) {
        $lines = tasklist /FI "IMAGENAME eq $img" /FO CSV /NH 2>$null
        foreach ($line in $lines) {
            if ($line -match '^"([^"]+)","(\d+)"') { $out += [int]$Matches[2] }
        }
    }
    return $out
}

function Stop-App {
    foreach ($appPid in Get-AppPids) { taskkill /F /PID $appPid 2>$null | Out-Null }
    Start-Sleep -Seconds 2
}

$hadConfig = Test-Path $cfgPath
try {
    # 1) 先清掉可能还在跑的实例
    Stop-App

    # 2) 备份并写入测试配置（1 分钟间隔）
    New-Item -ItemType Directory -Force -Path $cfgDir | Out-Null
    if ($hadConfig) { Copy-Item $cfgPath $backupPath -Force }
    @'
{
  "IntervalMinutes": 1,
  "SnoozeMinutes": 1,
  "MaxSnoozePerRound": 3,
  "RepeatMinutes": 1,
  "MaxRepeats": 1,
  "EnableSound": true,
  "StrongWindow": false,
  "AutoStart": true,
  "Initialized": true
}
'@ | Set-Content -Path $cfgPath -Encoding UTF8

    $startLine = 0
    if (Test-Path $logPath) { $startLine = (Get-Content $logPath).Count }

    # 3) 复制到临时目录并启动（工作区内的 exe 在沙箱里无法直接运行）
    $dst = Join-Path $env:TEMP ('sitreminder-smoke-' + (Get-Date -Format 'HHmmss'))
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    $target = Join-Path $dst '久坐提醒.exe'
    Copy-Item 'D:\久坐提醒软件\dist\久坐提醒.exe' $target -Force
    Write-Output "EXE=$target"

    Start-Process -FilePath $target -WorkingDirectory $dst
    Start-Sleep -Seconds 8
    Write-Output ("PIDS=" + ((Get-AppPids) -join ','))

    # 4) 等 70 秒，让 1 分钟的提醒触发
    Start-Sleep -Seconds 70
    Write-Output ("PIDS_AFTER_78S=" + ((Get-AppPids) -join ','))

    # 5) 查一下通知中心里有没有这条提醒
    try {
        $history = [Windows.UI.Notifications.ToastNotificationManager]::History.GetHistory('SitReminder.Desktop.1')
        Write-Output ("HISTORY_COUNT=" + $history.Count)
        foreach ($t in $history) { Write-Output ("  TAG=" + $t.Tag + " GROUP=" + $t.Group) }
    } catch {
        Write-Output ("HISTORY_QUERY_FAILED: " + $_.Exception.Message)
    }

    # 6) 用协议激活模拟点击「我已站立完成」（和用户点通知按钮走同一条链路）
    Start-Process 'juzuo://complete/'
    Start-Sleep -Seconds 8

    Write-Output '--- LOG ---'
    if (Test-Path $logPath) { Get-Content $logPath | Select-Object -Skip $startLine }
} finally {
    # 7) 还原配置并收尾
    if ($hadConfig) {
        Copy-Item $backupPath $cfgPath -Force
        Remove-Item $backupPath -Force -ErrorAction SilentlyContinue
    } else {
        Remove-Item $cfgPath -Force -ErrorAction SilentlyContinue
    }

    Stop-App
    Write-Output ("REMAINING=" + ((Get-AppPids) -join ','))
    if ($dst) { Remove-Item $dst -Recurse -Force -ErrorAction SilentlyContinue }
}
