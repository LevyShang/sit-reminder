# 久坐提醒

一个常驻 Windows 托盘的久坐提醒小工具：每 40 分钟用系统原生通知叫你站起来活动一下，必须手动点「我已站立完成」才会重新计时。

单文件 exe，绿色免安装，不需要预装 .NET。

**[下载最新版](https://github.com/LevyShang/sit-reminder/releases/latest)** · [反馈问题](https://github.com/LevyShang/sit-reminder/issues)

![设置窗口](docs/preview-settings.png)

## 功能

- **到点提醒**：Windows 11 原生通知，带有「我已站立完成」「稍后 10 分钟」两个按钮，循环响铃直到处理。
- **不处理会升级**：默认每 5 分钟重发一次、最多 3 次；仍不处理就留在通知中心，托盘图标变橙色并闪烁。
- **休息时段**：默认每天 `11:30–13:00` 静默（午休），支持跨午夜时段。
- **兜底小窗**：可选再弹一个置顶小窗，防止通知被专注助手挡住。
- **托盘控制**：重置计时、立即提醒、暂停 30 分钟 / 1 小时 / 2 小时 / 今天、退出。
- **开机自启**：写启动文件夹快捷方式，不需要管理员权限。
- **配置与日志**：`%LOCALAPPDATA%\SitReminder\`，日志按天分文件、自动保留 30 天。

## 快速开始

1. 从 [Releases](https://github.com/LevyShang/sit-reminder/releases/latest) 下载 `SitReminder.exe`（想改名叫 `久坐提醒.exe` 也可以，不影响使用），放到任意目录双击；或者自己 `.\build.ps1` 构建。
2. 第一次运行会：
   - 弹一条「久坐提醒已在后台运行」的通知；
   - 自动开启开机自启；
   - 在开始菜单和启动文件夹各创建一个快捷方式（通知身份需要，删了会重建）。
3. 之后它待在托盘区，右下角有个绿色小人图标。双击托盘图标打开设置。

> 想放到别处：把 exe 复制到任意目录（例如 `C:\Program Files\久坐提醒\`）再运行即可，启动时会自动把快捷方式修正到 exe 当前所在位置。

## 提醒是什么样子

- 到时间弹出 Windows 通知，**一直响提示音**（提醒型通知），带两个按钮：
  - **我已站立完成** —— 关闭通知，从此刻重新计时；
  - **稍后 10 分钟** —— 10 分钟后再提醒（每轮最多点 3 次，防止无限拖延）。
- 你不理它：每 5 分钟重发一次，最多 3 次；还是不理，通知就留在通知中心，托盘图标变橙色开始闪。
- 点通知本体（不是按钮）会打开设置窗口。

## 托盘菜单

| 菜单项 | 说明 |
| --- | --- |
| 还剩多久 / 已完成 | 显示下一次提醒时间或者当前提醒状态 |
| 重置计时（从现在起 N 分钟） | 休息时间较长回来后点一下，40 分钟从头开始算（也会清掉当前那条提醒；暂停中点会同时取消暂停） |
| 我已站立完成 | 手动结束当前这一轮 |
| 稍后 10 分钟（本轮还剩 N 次） | 推迟本轮 |
| 立即提醒一次 | 马上弹一条，用来试效果 |
| 暂停提醒 | 30 分钟 / 1 小时 / 2 小时 / 今天不再提醒 |
| 设置… | 打开设置窗口 |
| 开机自动启动 | 勾选即生效，取消即关闭 |
| 打开日志文件夹 | 出问题时看这里 |
| 退出 | 完全退出（退出后不会再提醒） |

## 设置项

- **提醒间隔**：默认 40 分钟（1–480）。
- **稍后时长**：默认 10 分钟（1–120）。
- **每轮最多稍后次数**：默认 3 次（0–10）。
- **重新提醒间隔 / 最多重新提醒次数**：默认 5 分钟 / 3 次。
- **休息时段**：默认开启，每天 `11:30–13:00` 暂停提醒（午休）。这段时间不发通知、不响铃；如果提醒正好落在时段里，会被收起；时段结束后重新开始计时。结束时间早于开始时间表示跨过午夜（例如 `23:00–01:00`）。
- **播放提示音**：关掉就是静音通知。
- **置顶小窗**：除通知外再弹一个置顶小窗（适合通知被专注助手挡住的场景）。
- **开机自动启动**：写/删启动文件夹快捷方式，不需要管理员权限。
- **发送测试通知**：立刻发一条，验证通知是否正常。

设置保存在 `%LOCALAPPDATA%\SitReminder\config.json`，日志在 `%LOCALAPPDATA%\SitReminder\logs\`。

## 卸载

1. 托盘图标右键 →「退出」。
2. 删除 exe。
3. 顺手清掉这几处（不删也不影响系统）：
   - `%APPDATA%\Microsoft\Windows\Start Menu\Programs\久坐提醒.lnk`
   - `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\久坐提醒.lnk`
   - `%LOCALAPPDATA%\SitReminder\`（配置和日志）
   - 注册表 `HKCU\Software\Classes\AppUserModelId\SitReminder.Desktop.1` 和 `HKCU\Software\Classes\juzuo`

## 常见问题

**双击 exe 没反应、也没有托盘图标？**
- 现在启动失败会直接弹错误框（旧版本是静默退出）。如果连框都没有，看 Windows 事件查看器 →「Windows 日志 → 应用程序」里有没有「久坐提醒.exe」的「应用程序错误」。
- 已知原因之一是 exe 被打了「低完整性」标签（多见于从受限环境/沙箱里拷出来的文件）：双击后进程无权限写 `%LOCALAPPDATA%`，启动即崩。用管理员 PowerShell 执行 `icacls "exe路径" /setintegritylevel Medium` 即可修复，或者把 exe 复制到桌面再运行一次（复制会带上新的完整性标签）。
- 也可能是被杀毒软件拦了：在安全软件里给这个 exe 加白。

**收不到通知？**
- 检查 Windows 设置 → 系统 → 通知：通知总开关要开，「久坐提醒」要在列表里且允许通知。
- 专注助手（勿扰模式）会挡住通知，可以打开设置里的「置顶小窗」当兜底。
- 托盘右键 →「打开日志文件夹」，日志里有每次发送结果；如果写了「通知发送失败」，把那段日志发我。

**通知不响？**
- 设置里「播放提示音」要勾上；
- 系统声音方案里「通知」音效不能设成「无」。

**点了「稍后」但没再提醒？**
- 每轮最多稍后 3 次，用完就只能点完成；可以在设置里调大。

**托盘图标不见了？**
- Windows 11 会把不常用的托盘图标收进「^」里，拖出来固定即可。

**换电脑 / 移动 exe 后通知失效？**
- 双击运行一次就好：程序启动时会检查并修复开始菜单快捷方式里的通知身份（AppUserModelID）。

**设置窗口第一次打开时，底部按钮显示不全？**
- 已在 1.0.0 修复（首次打开时按屏幕 DPI 缩放会让按钮位置算错，拖到另一块屏才恢复）。旧版本的话，把窗口拖到另一块屏再拖回来即可临时规避。

## 从源码构建

需要 .NET SDK 8（`dotnet --list-sdks` 里要有 8.0.x），仓库里 `global.json` 已锁定 SDK 版本。

```powershell
.\build.ps1
```

产物是 `dist\久坐提醒.exe`（自包含单文件，约 70–80 MB，压缩过，双击即用，目标机器不需要装 .NET）。

只想快速编译调试：

```powershell
dotnet build .\src\SitReminder\SitReminder.csproj -c Release
```

## 项目结构

```
build.ps1                     一键打包脚本
global.json                   锁定 .NET SDK 版本
NuGet.config                  包源配置
src/SitReminder/
  Program.cs                  入口：单实例、命令分发、启动流程
  TrayApp.cs                  托盘图标、计时状态机、菜单
  SettingsForm.cs             设置窗口
  StrongReminderForm.cs       置顶小窗
  ToastService.cs             WinRT 通知（Windows.UI.Notifications）
  AppRegistration.cs          AppUserModelID + juzuo:// 协议注册
  StartupManager.cs           开始菜单/启动文件夹快捷方式
  SingleInstanceBridge.cs     单实例互斥 + WM_COPYDATA 转发命令
  TrayIconFactory.cs          运行时绘制托盘图标
  AppSettings.cs              配置读写
  Log.cs                      按天日志
  Interop/ShellLinkWriter.cs  写快捷方式的 COM 互操作
tools/
  make-icon.ps1               生成多尺寸 app.ico
  smoke-test.ps1              发布后冒烟测试（1 分钟间隔跑一轮，结束自动还原配置）
  probe-window.ps1            开发期探针：启动 exe、打开设置窗口并截图
  UiHarness/                  回归测试：用真实 DPI 环境加载设置窗口，检查按钮是否被裁
docs/
  preview-settings.png        设置窗口截图
```

## 实现要点

- **通知身份**：非打包桌面程序要发 toast，必须有带 `System.AppUserModel.ID` 的开始菜单快捷方式 + `HKCU\Software\Classes\AppUserModelId\<id>` 注册，进程再调用 `SetCurrentProcessExplicitAppUserModelID`。三者缺一通知就不出现，程序每次启动都会自检修复。
- **按钮回调**：通知按钮用 `activationType="protocol"` 指向自定义协议 `juzuo://complete` / `juzuo://snooze`，Windows 拉起 exe 时带上 URI，第二个实例通过 `WM_COPYDATA` 把命令转发给正在运行的实例后退出，所以托盘只有一个图标、计时也只有一份。
- **提醒强度**：通知用 `scenario="reminder"`，会常驻通知中心、循环响铃，直到点按钮或者手动划掉。
- **计时规则**：从「完成」的时刻开始算下一个 40 分钟；稍后、暂停都会改写下一次提醒时间；改间隔后立即按新间隔重新排期。
- **高分屏适配**：PerMonitorV2，窗口按当前屏幕 DPI 手动缩放；底部按钮栏用 `TableLayoutPanel` 自动布局，避免缩放过程中手算坐标出错。

## 许可证

[MIT](LICENSE)
