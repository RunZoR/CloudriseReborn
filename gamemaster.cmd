@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0gamemaster.ps1" %*
if errorlevel 1 pause
