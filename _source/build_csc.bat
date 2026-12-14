@echo off
rem Ручной аналог build.ps1 (для случая, когда powershell недоступен)
set NET=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set SRC=%~dp0

"%NET%\csc.exe" /nologo /target:winexe /debug- /optimize+ /platform:anycpu ^
 /out:%SRC%..\ClearCore.exe ^
 /win32icon:%SRC%app.ico ^
 /resource:%SRC%app.ico,app.ico ^
 /resource:%SRC%app_logo.png,app_logo.png ^
 /resource:%SRC%telegram.png,telegram.png ^
 /resource:%SRC%github.png,github.png ^
 /r:%NET%\System.dll /r:%NET%\System.Core.dll /r:%NET%\System.Xaml.dll ^
 /r:%NET%\System.Drawing.dll /r:%NET%\System.Windows.Forms.dll ^
 /r:%NET%\System.Web.Extensions.dll /r:%NET%\System.IO.Compression.dll ^
 /r:%NET%\System.IO.Compression.FileSystem.dll ^
 /r:%NET%\WPF\WindowsBase.dll /r:%NET%\WPF\PresentationCore.dll ^
 /r:%NET%\WPF\PresentationFramework.dll ^
 "%SRC%AddProgramWindow.cs" "%SRC%ConstellationCanvas.cs" "%SRC%Localization.cs" ^
 "%SRC%MainWindow.cs" "%SRC%ModernDialog.cs" "%SRC%ClearCoreEngine.cs" "%SRC%ScannerWindow.cs"

if errorlevel 1 (echo BUILD FAILED) else (echo BUILD OK)
