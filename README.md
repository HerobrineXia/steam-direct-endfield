# 终末地 Steam 启动器

从 Steam 游戏库直接启动《明日方舟：终末地》，无需再到官方启动器里点一次“开始游戏”。

需要在 Windows 上安装游戏和鹰角官方启动器。游戏更新仍需通过官方启动器完成。

## 添加到 Steam

1. 在 Steam 中选择“添加游戏” → “添加非 Steam 游戏”，浏览并选择 `EndfieldSteamSuspended.exe`。如果下载的是源码，请先按下方说明编译。
2. 在游戏库中右键打开它的“属性”，将“起始位置”设为包含 `Endfield.exe` 的游戏目录，“启动选项”留空。
3. 在 Steam 中点击“开始”。如果没有自动找到官方启动器，按提示选择官方的 `Launcher.exe`。

启动时 Windows 可能会请求管理员权限。游戏退出约 12 秒后，本工具会自动关闭，方便 Steam 和时长统计插件跟踪游戏运行时间。

更多启动参数和工作原理见[挂起版说明](README-suspended.md)。

## 从源码编译

在项目目录打开 PowerShell，运行：

```powershell
.\build-suspended.ps1
```

脚本使用 Windows 自带的 .NET Framework C# 编译器，在项目目录生成 `EndfieldSteamSuspended.exe`。这个文件可以单独使用。

另有普通版 `EndfieldSteam.exe`，可运行 `.\build.ps1` 编译。普通版会在需要时打开官方启动器窗口，并自动启动游戏。

两个版本都支持将 `--check` 作为第一个参数，只检查路径和结构体大小，不启动游戏。退出码为 0 表示检查通过。
