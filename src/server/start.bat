@echo off
setlocal
cd /d "%~dp0"
"%~dp0..\Artifact\cfx-server.exe" +exec server.cfg
if errorlevel 1 pause
