@echo off
setlocal
set "SRC_DIR=%~dp0"
set "SRC_NO_SLASH=%SRC_DIR:~0,-1%"

powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%SRC_DIR%scripts\watch-dev.ps1" -SrcDir "%SRC_NO_SLASH%"
