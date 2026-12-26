$ErrorActionPreference = 'Stop'
$value = Read-Host 'MariaDB connection string' -AsSecureString
if (!$value.Length) { throw 'Empty connection string' }
$value | ConvertFrom-SecureString | Set-Content (Join-Path $PSScriptRoot '..\..\..\..\..\.secrets\rp_db.enc')


