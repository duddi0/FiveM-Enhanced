@echo off
setlocal
set "SRC_DIR=%~dp0"
set "DEV_DIR=%~dp0..\dev"

if not exist "%DEV_DIR%\resources" mkdir "%DEV_DIR%\resources"

echo [dev] Building solution (Debug) into "%DEV_DIR%"...
dotnet build "%SRC_DIR%FiveMEnhanced.sln" -c Debug -p:OutRootName=dev
if errorlevel 1 (
    echo [dev] Build failed.
    exit /b 1
)

echo [dev] Syncing server config and launcher...
copy /y "%SRC_DIR%server\server.cfg" "%DEV_DIR%\server.cfg" >nul
copy /y "%SRC_DIR%server\start.bat" "%DEV_DIR%\start.bat" >nul

echo [dev] Syncing static resource files and non-C# resources...
robocopy "%SRC_DIR%resources" "%DEV_DIR%\resources" /S /NFL /NDL /NJH /NJS /NC /NS /XD bin obj .obj .vs /XF *.cs *.csproj *.csproj.user >nul
if errorlevel 8 (
    echo [dev] Resource sync failed with robocopy exit code %ERRORLEVEL%.
    exit /b 1
)

if /i "%~1"=="--no-run" (
    echo [dev] Build complete (--no-run specified^).
    exit /b 0
)

echo [dev] Starting cfx-server.exe...
call "%DEV_DIR%\start.bat"
