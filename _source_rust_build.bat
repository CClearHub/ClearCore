@echo off
setlocal
set "PATH=%USERPROFILE%\.cargo\bin;%PATH%"
set "ROOT=%~dp0"

cargo build --release --manifest-path "%ROOT%rust_src\Cargo.toml"
if errorlevel 1 (
    echo BUILD FAILED
    exit /b 1
)

copy /Y "%ROOT%rust_src\target\release\ClearCore.exe" "%ROOT%ClearCore.exe" >nul
if errorlevel 1 (
    echo COPY FAILED
    exit /b 1
)

echo BUILD OK
exit /b 0
