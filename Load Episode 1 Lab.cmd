@echo off
setlocal
cd /d "%~dp0"
echo Use the first window to host or load a checkpoint. Join from the second.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Start-Lab.ps1" -Play -Count 2 -Menu
if errorlevel 1 pause
endlocal
