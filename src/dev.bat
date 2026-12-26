@echo off
setlocal
set "SRC_DIR=%~dp0"
set "SRC_NO_SLASH=%SRC_DIR:~0,-1%"
set "DEV_DIR=%SRC_NO_SLASH%\..\dev"
set "ARTIFACT_EXE=%SRC_NO_SLASH%\..\Artifact\cfx-server.exe"

if not exist "%DEV_DIR%\resources" mkdir "%DEV_DIR%\resources"

echo [dev] Building solution (Debug) into "%DEV_DIR%"...
dotnet build "%SRC_DIR%FiveMEnhanced.sln" -c Debug -p:OutRootName=dev
if errorlevel 1 (
    echo [dev] Build failed.
    exit /b 1
)

echo [dev] Syncing static resource files and non-C# resources...
robocopy "%SRC_DIR%resources" "%DEV_DIR%\resources" /S /NFL /NDL /NJH /NJS /NC /NS /XD bin obj .obj .vs /XF *.cs *.csproj *.csproj.user >nul
if errorlevel 8 (
    echo [dev] Resource sync failed with robocopy exit code %ERRORLEVEL%.
    exit /b 1
)

echo [dev] Syncing server config, launcher, and encrypted CFX key...
powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%SRC_DIR%scripts\sync-server.ps1" -SrcDir "%SRC_NO_SLASH%" -TargetDir "%DEV_DIR%" -DevMode
if errorlevel 1 (
    echo [dev] Failed to sync server configuration.
    exit /b 1
)

if /i "%~1"=="--no-run" (
    echo [dev] Build complete (--no-run specified^).
    exit /b 0
)

powershell -NoProfile -NonInteractive -Command "$exe = [System.IO.Path]::GetFullPath('%ARTIFACT_EXE%'); $running = Get-Process -Name 'cfx-server' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }; if ($running) { exit 10 }"
if errorlevel 10 (
    echo [dev] cfx-server.exe is already running; _dev_reloader will hot-reload your changes without restarting.
    exit /b 0
)

echo [dev] Starting cfx-server.exe...
call "%DEV_DIR%\start.bat"
