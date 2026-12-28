@echo off
setlocal DisableDelayedExpansion
if not "%~1"=="" set "UNITY_EDITOR_PATH=%~f1"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -File "%~dp0Tools\UnityPlaytest.ps1" -Reveal
set "result=%errorlevel%"
if not "%result%"=="0" pause
exit /b %result%
