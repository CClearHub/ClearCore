$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$net = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$srcDir = $PSScriptRoot
$parentDir = Split-Path $srcDir -Parent
$outExe = (Join-Path $parentDir "ClearCore.exe")

Get-Process ClearCore, Savero -ErrorAction SilentlyContinue | Stop-Process -Force
# Ensure legacy Backuper.exe / Savero.exe are removed
foreach ($legacyName in @("Backuper.exe", "Savero.exe")) {
    $legacyExe = Join-Path $parentDir $legacyName
    if (Test-Path $legacyExe) { Remove-Item $legacyExe -Force }
}

$refs = @(
    "/r:$net\System.dll",
    "/r:$net\System.Core.dll",
    "/r:$net\System.Xaml.dll",
    "/r:$net\System.Drawing.dll",
    "/r:$net\System.Windows.Forms.dll",
    "/r:$net\System.Web.Extensions.dll",
    "/r:$net\System.IO.Compression.dll",
    "/r:$net\System.IO.Compression.FileSystem.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\PresentationFramework.dll"
)

$resFlags = @()

$iconPath = Join-Path $srcDir "app.ico"
$iconFlag = @()
if (Test-Path $iconPath) {
    $iconFlag += "/win32icon:$iconPath"
    $resFlags += "/resource:$iconPath,app.ico"
    # Remove stale root app.ico if it exists (the icon is embedded inside the exe)
    $rootIco = Join-Path $parentDir "app.ico"
    if (Test-Path $rootIco) { Remove-Item $rootIco -Force }
}

$logoPath = Join-Path $srcDir "app_logo.png"
if (Test-Path $logoPath) {
    $resFlags += "/resource:$logoPath,app_logo.png"
}
$tgPath = Join-Path $srcDir "telegram.png"
if (Test-Path $tgPath) {
    $resFlags += "/resource:$tgPath,telegram.png"
}
$ghPath = Join-Path $srcDir "github.png"
if (Test-Path $ghPath) {
    $resFlags += "/resource:$ghPath,github.png"
}

$srcs = (Get-ChildItem -Path $srcDir -Filter "*.cs" | Where-Object { $_.Name -notmatch "IconGen|CornerMeasure|Test" } | ForEach-Object { $_.FullName })

& $csc /target:winexe /debug- /optimize+ /platform:anycpu /out:$outExe $iconFlag $resFlags $refs $srcs
if ($LASTEXITCODE -eq 0) {
    Write-Host "ClearCore.exe built successfully (Standalone pure native engine)!" -ForegroundColor Green
} else {
    Write-Host "Build failed with exit code $LASTEXITCODE" -ForegroundColor Red
}
