@echo off
setlocal
set "SRC_DIR=%~dp0"
set "SRC_NO_SLASH=%SRC_DIR:~0,-1%"
set "SECRETS_DIR=%SRC_NO_SLASH%\..\.secrets"

powershell -NoProfile -ExecutionPolicy Bypass -File "%SRC_DIR%scripts\set-cfx-key.ps1" -SecretsDir "%SECRETS_DIR%"
pause
