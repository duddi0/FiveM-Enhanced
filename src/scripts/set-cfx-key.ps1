param(
    [Parameter(Mandatory = $true)]
    [string]$SecretsDir
)

$ErrorActionPreference = 'Stop'

$resolvedDir = [System.IO.Path]::GetFullPath($SecretsDir)
if (-not (Test-Path $resolvedDir)) {
    New-Item -ItemType Directory -Force -Path $resolvedDir | Out-Null
}

$encPath = Join-Path $resolvedDir 'cfx_license.enc'
$sec = Read-Host 'Enter your CFX License Key' -AsSecureString
$bstr = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
try {
    $plain = [System.Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr).Trim().Trim('"').Trim("'")
    if ([string]::IsNullOrWhiteSpace($plain)) {
        Write-Error 'CFX key cannot be empty.'
        exit 1
    }

    $encSec = ConvertTo-SecureString $plain -AsPlainText -Force
    $enc = ConvertFrom-SecureString $encSec
    Set-Content -Path $encPath -Value $enc -NoNewline -Encoding ASCII
    Write-Host "Encrypted CFX license key saved to $encPath (DPAPI CurrentUser)."
}
finally {
    [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
}
