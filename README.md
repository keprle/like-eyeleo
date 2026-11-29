# 望远

望远是一款 Windows 用眼休息提醒工具，支持短休、长休和系统托盘控制。

## 下载

在仓库的 Releases 页面下载最新版本的 `望远-v*.exe`，双击即可运行。要保存源码，可以在仓库首页选择 **Code → Download ZIP**。

## 本地构建

项目使用 Windows 自带的 64 位 .NET Framework 编译器。在仓库根目录打开 PowerShell，运行以下命令：

```powershell
pwsh -NoProfile -File .\windows-app\build.ps1
```

构建产物位于 `dist/望远.exe`。双击 `ui-preview/index.html` 可以在浏览器里查看界面原型。
