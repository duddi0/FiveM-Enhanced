param(
    [Parameter(Mandatory = $true)]
    [string]$SrcDir,

    [Parameter(Mandatory = $true)]
    [string]$TargetDir,

    [switch]$DevMode
)

$ErrorActionPreference = 'Stop'

$srcRoot = [System.IO.Path]::GetFullPath($SrcDir)
$targetRoot = [System.IO.Path]::GetFullPath($TargetDir)
$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $srcRoot '..'))
$secretsDir = Join-Path $repoRoot '.secrets'
$encFile = Join-Path $secretsDir 'cfx_license.enc'
$plainImportFile = Join-Path $secretsDir 'cfx_license.txt'
$srcCfg = Join-Path $srcRoot 'server\server.cfg'
$srcStart = Join-Path $srcRoot 'server\start.bat'
$targetCfg = Join-Path $targetRoot 'server.cfg'
$targetStart = Join-Path $targetRoot 'start.bat'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

if (-not (Test-Path $targetRoot)) {
    New-Item -ItemType Directory -Force -Path $targetRoot | Out-Null
}
if (-not (Test-Path $secretsDir)) {
    New-Item -ItemType Directory -Force -Path $secretsDir | Out-Null
}

function Save-EncryptedKey {
    param([string]$PlainKey)
    $clean = $PlainKey.Trim().Trim('"').Trim("'")
    if ([string]::IsNullOrWhiteSpace($clean) -or $clean -eq 'CHANGEME') {
        return $false
    }
    $sec = ConvertTo-SecureString $clean -AsPlainText -Force
    $enc = ConvertFrom-SecureString $sec
    Set-Content -Path $encFile -Value $enc -NoNewline -Encoding ASCII
    return $true
}

# 1. Auto-import one-time plaintext file if user placed .secrets\cfx_license.txt
if (Test-Path $plainImportFile) {
    $raw = (Get-Content -Path $plainImportFile -Raw -Encoding UTF8)
    if ($raw) {
        $firstLine = ($raw -split "\r?\n" | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -First 1)
        if ($firstLine -and (Save-EncryptedKey -PlainKey $firstLine)) {
            Remove-Item -Path $plainImportFile -Force
            Write-Host "[secrets] Encrypted .secrets\cfx_license.txt into .secrets\cfx_license.enc and removed plaintext file."
        }
    }
}

# 2. Migrate an existing non-CHANGEME key from target server.cfg if .enc doesn't exist yet
if ((-not (Test-Path $encFile)) -and (Test-Path $targetCfg)) {
    $existingContent = Get-Content -Path $targetCfg -Raw -Encoding UTF8
    if ($existingContent -match '(?m)^\s*sv_licenseKey\s+"([^"\r\n]+)"') {
        if (Save-EncryptedKey -PlainKey $Matches[1]) {
            Write-Host "[secrets] Migrated existing CFX license key into encrypted .secrets\cfx_license.enc."
        }
    }
}

# 3. Copy start.bat
if (Test-Path $srcStart) {
    Copy-Item -Path $srcStart -Destination $targetStart -Force
}

# 4. Sync server.cfg and inject decrypted key into target server.cfg only
if (Test-Path $srcCfg) {
    $cfgText = Get-Content -Path $srcCfg -Raw -Encoding UTF8
    $injected = $false

    if (Test-Path $encFile) {
        $encText = (Get-Content -Path $encFile -Raw -Encoding ASCII).Trim()
        if (-not [string]::IsNullOrWhiteSpace($encText)) {
            $sec = ConvertTo-SecureString $encText
            $bstr = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
            try {
                $key = [System.Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr).Trim()
                if (-not [string]::IsNullOrWhiteSpace($key)) {
                    $replacementLine = 'sv_licenseKey "' + $key + '"'
                    $cfgText = [regex]::Replace(
                        $cfgText,
                        '(?m)^\s*sv_licenseKey\s+.*$',
                        { param($m) $replacementLine }
                    )
                    $injected = $true
                }
            }
            finally {
                [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
            }
        }
    }

    if ($DevMode) {
        if ($cfgText -match '(?m)^\s*#?\s*sv_devMode\b.*$') {
            $cfgText = [regex]::Replace($cfgText, '(?m)^\s*#?\s*sv_devMode\b.*$', 'sv_devMode true')
        }
        elseif ($cfgText -match '(?m)^\s*sv_licenseKey\b.*$') {
            $cfgText = [regex]::Replace(
                $cfgText,
                '(?m)^(\s*sv_licenseKey\b.*)$',
                { param($m) $m.Groups[1].Value.TrimEnd("`r") + "`r`nsv_devMode true" }
            )
        }
        else {
            $cfgText = $cfgText.TrimEnd() + "`r`nsv_devMode true`r`n"
        }

        if ($cfgText -notmatch '(?m)^\s*ensure\s+_dev_reloader\b') {
            $reloaderBlock = "add_ace resource._dev_reloader command.refresh allow`r`nadd_ace resource._dev_reloader command.restart allow`r`nadd_ace resource._dev_reloader command.ensure allow`r`nensure _dev_reloader"
            if ($cfgText -match '(?m)^\s*ensure\s+chat\b.*$') {
                $cfgText = [regex]::Replace(
                    $cfgText,
                    '(?m)^(\s*ensure\s+chat\b.*)$',
                    { param($m) $m.Groups[1].Value.TrimEnd("`r") + "`r`n" + $reloaderBlock }
                )
            }
            else {
                $cfgText = $cfgText.TrimEnd() + "`r`n" + $reloaderBlock + "`r`n"
            }
        }
    }

    [System.IO.File]::WriteAllText($targetCfg, $cfgText, $utf8NoBom)

    if ($injected) {
        Write-Host "[secrets] Injected encrypted CFX license key into $targetCfg."
    }
    else {
        Write-Host "[secrets] Warning: .secrets\cfx_license.enc not found. Run src\set-cfx-key.bat to store your key."
    }
}

# 5. In DevMode, sync _dev_reloader and update reload.stamp last so the running server reloads cleanly
if ($DevMode) {
    $reloaderSrc = Join-Path $srcRoot 'scripts\dev-reloader'
    $reloaderDst = Join-Path $targetRoot 'resources\_dev_reloader'
    if (Test-Path $reloaderSrc) {
        if (-not (Test-Path $reloaderDst)) {
            New-Item -ItemType Directory -Force -Path $reloaderDst | Out-Null
        }
        Copy-Item -Path (Join-Path $reloaderSrc 'fxmanifest.lua') -Destination (Join-Path $reloaderDst 'fxmanifest.lua') -Force
        Copy-Item -Path (Join-Path $reloaderSrc 'sv_reloader.lua') -Destination (Join-Path $reloaderDst 'sv_reloader.lua') -Force

        $srcResources = Join-Path $srcRoot 'resources'
        $resourceNames = @()
        if (Test-Path $srcResources) {
            $resourceNames = Get-ChildItem -Path $srcResources -Filter 'fxmanifest.lua' -Recurse -File |
                ForEach-Object { Split-Path $_.DirectoryName -Leaf } |
                Select-Object -Unique
        }

        $stampValue = "$([DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds())|$($resourceNames -join ',')"
        [System.IO.File]::WriteAllText((Join-Path $reloaderDst 'reload.stamp'), $stampValue, $utf8NoBom)
        Write-Host "[dev_reloader] Updated reload signal for resources: $($resourceNames -join ', ')"
    }
}
