@echo off
powershell.exe -NoProfile -File "%~dp0Install-QuickNetwork.ps1" -Launch
if errorlevel 1 pause
