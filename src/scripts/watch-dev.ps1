param(
    [Parameter(Mandatory = $true)]
    [string]$SrcDir
)

$ErrorActionPreference = 'Stop'
$srcRoot = [System.IO.Path]::GetFullPath($SrcDir)
$watchDirs = @(
    (Join-Path $srcRoot 'resources'),
    (Join-Path $srcRoot 'libs'),
    (Join-Path $srcRoot 'server'),
    (Join-Path $srcRoot 'nui')
) | Where-Object { Test-Path $_ }

function Get-Snapshot {
    $map = @{}
    foreach ($dir in $watchDirs) {
        Get-ChildItem -Path $dir -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch '\\(bin|obj|\.obj|\.vs|node_modules|dist)\\' } |
            ForEach-Object { $map[$_.FullName] = $_.LastWriteTimeUtc.Ticks }
    }
    return $map
}

function SnapshotsDiffer {
    param($A, $B)
    if ($A.Count -ne $B.Count) { return $true }
    foreach ($k in $A.Keys) {
        if (-not $B.ContainsKey($k) -or $B[$k] -ne $A[$k]) { return $true }
    }
    return $false
}

Write-Host "[watch] Watching src\resources, src\libs, src\server, src\nui for changes (Ctrl+C to stop)..."
$lastSnapshot = Get-Snapshot

while ($true) {
    Start-Sleep -Milliseconds 500
    $currentSnapshot = Get-Snapshot
    if (SnapshotsDiffer -A $lastSnapshot -B $currentSnapshot) {
        # Debounce rapid multi-file saves before building
        Start-Sleep -Milliseconds 400
        $lastSnapshot = Get-Snapshot

        Write-Host ""
        Write-Host "[watch] Change detected -> running dev build..."
        & (Join-Path $srcRoot 'build.bat') dev
        if ($LASTEXITCODE -eq 0) {
            Write-Host "[watch] Ready (hot-reloaded if server is running)."
        }
        else {
            Write-Host "[watch] Build failed; waiting for next edit..."
        }
    }
}
