@echo off
setlocal
set "SRC_DIR=%~dp0"
set "SRC_NO_SLASH=%SRC_DIR:~0,-1%"

if /i NOT "%~1"=="dev" goto :release_build
call "%SRC_DIR%dev.bat" --no-run
exit /b %ERRORLEVEL%

:release_build
set "BUILD_DIR=%SRC_NO_SLASH%\..\build"
set "NUI_DIR=%SRC_NO_SLASH%\nui"

if exist "%BUILD_DIR%\resources" (
    echo [build] Cleaning previous build resources...
    rmdir /s /q "%BUILD_DIR%\resources"
)
if not exist "%BUILD_DIR%\resources" mkdir "%BUILD_DIR%\resources"

echo [build] Building solution (Release) into "%BUILD_DIR%"...
dotnet build "%SRC_DIR%FiveMEnhanced.sln" -c Release -p:OutRootName=build
if errorlevel 1 (
    echo [build] Build failed.
    exit /b 1
)

echo [build] Syncing static resource files and non-C# resources...
robocopy "%SRC_DIR%resources" "%BUILD_DIR%\resources" /S /NFL /NDL /NJH /NJS /NC /NS /XD bin obj .obj .vs /XF *.cs *.csproj *.csproj.user >nul
if errorlevel 8 (
    echo [build] Resource sync failed with robocopy exit code %ERRORLEVEL%.
    exit /b 1
)

if exist "%NUI_DIR%\package.json" (
    echo [build] Building NUI ^(Vite + React + Tailwind^)...
    pushd "%NUI_DIR%"
    if not exist "node_modules" call npm install
    if errorlevel 1 (
        popd
        echo [build] npm install failed.
        exit /b 1
    )
    call npm run build
    if errorlevel 1 (
        popd
        echo [build] NUI build failed.
        exit /b 1
    )
    popd
    if not exist "%BUILD_DIR%\resources\core\nui" mkdir "%BUILD_DIR%\resources\core\nui"
    robocopy "%NUI_DIR%\dist" "%BUILD_DIR%\resources\core\nui" /MIR /NFL /NDL /NJH /NJS /NC /NS >nul
    if errorlevel 8 (
        echo [build] NUI sync failed with robocopy exit code %ERRORLEVEL%.
        exit /b 1
    )
)

echo [build] Syncing server config, launcher, and encrypted CFX key...
powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%SRC_DIR%scripts\sync-server.ps1" -SrcDir "%SRC_NO_SLASH%" -TargetDir "%BUILD_DIR%"
if errorlevel 1 (
    echo [build] Failed to sync server configuration.
    exit /b 1
)

echo [build] Release build ready in "%BUILD_DIR%".
