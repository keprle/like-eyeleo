param([string]$ExecutableName = '望远.exe')

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$artDir = Join-Path (Split-Path $root) '9nine动画bd图'
$outputDir = Join-Path (Split-Path $root) 'dist'
New-Item -ItemType Directory -Force -Path $outputDir | Out-Null

$references = @(
    (Join-Path $wpf 'PresentationCore.dll')
    (Join-Path $wpf 'PresentationFramework.dll')
    (Join-Path $wpf 'WindowsBase.dll')
    (Join-Path $framework 'System.Xaml.dll')
    (Join-Path $framework 'System.Windows.Forms.dll')
    (Join-Path $framework 'System.Drawing.dll')
)
$art = [ordered]@{
    Sora = '新海天（终.png'
    Miyako = '喵都（终.png'
    Shia = '希亚（终.png'
    Senpai = '学姐（终.png'
    Sunset = '2833c2cb17106be01b729f5ad0dd8afc0bfe3854.png'
    Courtyard = 'bf3c23be7d54f185ccd0a0e7f17a2dc0138987192.jpg'
    Group = '1.png'
}
$artArgs = foreach ($item in $art.GetEnumerator()) {
    '/resource:{0},{1},public' -f (Join-Path $artDir $item.Value), $item.Key
}
$sources = Get-ChildItem -LiteralPath $root -Filter '*.cs' | ForEach-Object FullName
$exe = Join-Path $outputDir $ExecutableName
$arguments = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
    "/win32manifest:$root\app.manifest", "/out:$exe")
$arguments += $references | ForEach-Object { "/reference:$_" }
$arguments += $artArgs
$arguments += $sources
$iconFile = Join-Path ([IO.Path]::GetTempPath()) ("wangyuan-" + [guid]::NewGuid().ToString('N') + ".ico")
$trayIconFile = [IO.Path]::ChangeExtension($iconFile, '.tray.ico')
$iconSource = Join-Path $artDir '四角色透明PNG\upper-left.png'
try {
    & (Join-Path $root 'New-AppIcon.ps1') -Source $iconSource -Destination $iconFile -Portrait
    & (Join-Path $root 'New-AppIcon.ps1') -Source $iconSource -Destination $trayIconFile
    $arguments += "/win32icon:$iconFile", "/resource:$iconFile,AppIcon,public", "/resource:$trayIconFile,TrayIcon,public"
    & (Join-Path $framework 'csc.exe') @arguments
    if ($LASTEXITCODE -ne 0) { throw "编译失败（$LASTEXITCODE）" }
} finally {
    if (Test-Path -LiteralPath $iconFile) { Remove-Item -LiteralPath $iconFile }
    if (Test-Path -LiteralPath $trayIconFile) { Remove-Item -LiteralPath $trayIconFile }
}
Write-Output $exe
