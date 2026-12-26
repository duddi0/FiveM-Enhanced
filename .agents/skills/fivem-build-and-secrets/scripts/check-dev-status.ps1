param(
    [int]$LogTailLines = 35
)

$ErrorActionPreference = 'Stop'

# Resolve repo root relative to .agents/skills/fivem-build-and-secrets/scripts/
$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..\..'))
$artifactExe = Join-Path $repoRoot 'Artifact\cfx-server.exe'
$encSecret = Join-Path $repoRoot '.secrets\cfx_license.enc'
$devDir = Join-Path $repoRoot 'dev'
$devResources = Join-Path $devDir 'resources'
$devLogs = Join-Path $devDir 'logs'

Write-Host "=== FiveM Enhanced Dev Status ==="
Write-Host ("Artifact present : {0}" -f (Test-Path $artifactExe))
Write-Host ("CFX key encrypted: {0}" -f (Test-Path $encSecret))

$running = Get-Process -Name 'cfx-server' -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -eq $artifactExe }
Write-Host ("Server running   : {0}" -f ([bool]$running))

if (Test-Path $devResources) {
    $resNames = Get-ChildItem -Path $devResources -Directory | Select-Object -ExpandProperty Name
    Write-Host ("Dev resources    : {0}" -f ($resNames -join ', '))
}
else {
    Write-Host "Dev resources    : (dev/resources not built yet)"
}

if (Test-Path $devLogs) {
    $latestLog = Get-ChildItem -Path $devLogs -Filter 'cfx-server-*.log' -File |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1

    if ($latestLog) {
        Write-Host ""
        Write-Host ("=== Latest Log ({0}, last {1} lines) ===" -f $latestLog.Name, $LogTailLines)
        Get-Content -Path $latestLog.FullName -Tail $LogTailLines
    }
    else {
        Write-Host "Latest log       : (no cfx-server-*.log files found)"
    }
}
else {
    Write-Host "Latest log       : (dev/logs directory not found)"
}
