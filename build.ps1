# 构建脚本：把源码打成单文件 exe，输出到 dist\久坐提醒.exe
# 用法：右键“使用 PowerShell 运行”，或者在终端执行  .\build.ps1
param(
    [string]$Configuration = 'Release',
    [string]$RuntimeIdentifier = 'win-x64'
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if ([string]::IsNullOrEmpty($root)) { $root = Split-Path -Parent $MyInvocation.MyCommand.Path }
$project = Join-Path $root 'src\SitReminder\SitReminder.csproj'
$dist = Join-Path $root 'dist'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '找不到 dotnet 命令，请先安装 .NET SDK 8。'
}

# 这些环境变量是为了在受限环境（无法写用户目录 / 无法起 msbuild 服务）里也能编译
$env:DOTNET_CLI_HOME = Join-Path $root '.dotnet-home'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
$env:DOTNET_NOLOGO = '1'

Write-Host '==> 清理输出目录' -ForegroundColor Cyan
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }

Write-Host '==> 重新生成图标' -ForegroundColor Cyan
$iconScript = Join-Path $root 'tools\make-icon.ps1'
if (Test-Path $iconScript) {
    try { & $iconScript } catch { Write-Host '图标生成失败，沿用已有 app.ico' -ForegroundColor Yellow }
}

Write-Host '==> 编译 + 打包成单文件 exe' -ForegroundColor Cyan
$args = @(
    'publish', $project,
    '-c', $Configuration,
    '-r', $RuntimeIdentifier,
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=none',
    '-o', $dist,
    '--nologo',
    '-nodeReuse:false',
    '-p:UseSharedCompilation=false'
)
& dotnet @args
if ($LASTEXITCODE -ne 0) { throw "打包失败，退出码 $LASTEXITCODE" }

$exe = Get-ChildItem $dist -Filter *.exe | Select-Object -First 1
if (-not $exe) { throw '没有找到生成的 exe。' }

# 某些受限构建环境（沙箱、低权限令牌）会给产物打上 Low 完整性标签，
# 那样双击运行时程序会被限制写 AppData，表现出来就是“双击没反应”，这里确保是 Medium。
try { & icacls $exe.FullName /setintegritylevel Medium | Out-Null } catch { }

Write-Host ''
Write-Host ("完成：" + $exe.FullName) -ForegroundColor Green
Write-Host ("大小：" + [math]::Round($exe.Length / 1MB, 1) + " MB") -ForegroundColor Green
Write-Host '把这个 exe 复制到任何目录双击即可运行，不需要安装 .NET。' -ForegroundColor Gray
