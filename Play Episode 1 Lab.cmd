@echo off
setlocal
cd /d "%~dp0"
echo WINTERMUTE experimental two-window test - fresh campaign only
echo This is an early prototype. Each window uses an isolated character folder.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Start-Lab.ps1" -Play -Count 2
if errorlevel 1 pause
endlocal
