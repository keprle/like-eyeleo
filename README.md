# 望远

望远是一款 Windows 用眼休息提醒工具，支持短休、长休和系统托盘控制。

## 下载

在仓库的 Releases 页面下载最新版本的 `望远-v*.exe`，双击即可运行。要保存源码，可以在仓库首页选择 **Code → Download ZIP**。

## 免打扰

在主面板点击「免打扰」，或单击任务栏右下角通知区域里的望远角色图标，再点击「免打扰」。图标也可能在右下角的 `^` 菜单里。

可以选择暂停 15 分钟、30 分钟、1 小时，输入 24 小时制的恢复时间，或选择「直到我恢复」。暂停期间可点「立即恢复」，从暂停前的用屏进度继续计时。

## 本地构建

项目使用 Windows 自带的 64 位 .NET Framework 编译器。在仓库根目录打开 PowerShell，运行以下命令：

```powershell
pwsh -NoProfile -File .\windows-app\build.ps1
```

构建产物位于 `dist/望远.exe`。双击 `ui-preview/index.html` 可以在浏览器里查看界面原型。
