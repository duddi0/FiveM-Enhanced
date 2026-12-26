@echo off
setlocal
set "SRC_DIR=%~dp0"
set "BUILD_DIR=%~dp0..\build"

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

echo [build] Syncing server config and launcher...
copy /y "%SRC_DIR%server\server.cfg" "%BUILD_DIR%\server.cfg" >nul
copy /y "%SRC_DIR%server\start.bat" "%BUILD_DIR%\start.bat" >nul

echo [build] Syncing static resource files and non-C# resources...
robocopy "%SRC_DIR%resources" "%BUILD_DIR%\resources" /S /NFL /NDL /NJH /NJS /NC /NS /XD bin obj .obj .vs /XF *.cs *.csproj *.csproj.user >nul
if errorlevel 8 (
    echo [build] Resource sync failed with robocopy exit code %ERRORLEVEL%.
    exit /b 1
)

echo [build] Release build ready in "%BUILD_DIR%".
