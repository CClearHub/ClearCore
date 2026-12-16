$ErrorActionPreference = "Stop"
$env:Path = "$env:USERPROFILE\.cargo\bin;" + $env:Path

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$targetExe = Join-Path $root "ClearCore.exe"

Get-Process ClearCore -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -eq $targetExe } |
    ForEach-Object {
        Write-Host "Stopping running repo ClearCore.exe (PID=$($_.Id))..."
        Stop-Process -Id $_.Id -Force
    }

Push-Location (Join-Path $root "rust_src")
try {
    cargo build --release
    if ($LASTEXITCODE -ne 0) {
        Write-Error "BUILD FAILED (exit code $LASTEXITCODE)"
        exit $LASTEXITCODE
    }
}
finally {
    Pop-Location
}

$builtExe = Join-Path $root "rust_src\target\release\ClearCore.exe"
Copy-Item -Path $builtExe -Destination $targetExe -Force

$fi = Get-Item $targetExe
Write-Host ("BUILD OK: {0} ({1:N0} bytes / {2:N2} MB)" -f $fi.FullName, $fi.Length, ($fi.Length / 1MB))
