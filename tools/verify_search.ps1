param(
    [string]$ArchivesDir = "",
    [string]$Target = ""
)

$ErrorActionPreference = "Stop"
$env:Path = "$env:USERPROFILE\.cargo\bin;" + $env:Path

$manifest = Join-Path $PSScriptRoot "..\rust_src\Cargo.toml"
$cliArgs = @()
if (-not [string]::IsNullOrWhiteSpace($ArchivesDir)) {
    $cliArgs += "--archives"
    $cliArgs += $ArchivesDir
}
if (-not [string]::IsNullOrWhiteSpace($Target)) {
    $cliArgs += "--target"
    $cliArgs += $Target
}

if ($cliArgs.Count -eq 0) {
    Write-Host "Usage: .\tools\verify_search.ps1 [-ArchivesDir <path>] [-Target <exe_or_lnk>]"
    exit 2
}

& cargo run --manifest-path $manifest -p clearcore-core --example verify_search -- @cliArgs
exit $LASTEXITCODE
