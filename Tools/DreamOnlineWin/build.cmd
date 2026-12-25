@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "FLAGS=/nologo /codepage:65001 /optimize+ /warn:4 /warnaserror+ /define:TRACE"
set "CORE=Assets\Script\Online\Shared\*.cs"
set "VIEW=/reference:System.Drawing.dll,System.Windows.Forms.dll Tools\DreamOnlineWin\*.cs"
set "TEST=Tools\DreamOnlineWin\Tests"
if /i "%~1"=="test" goto checks
"%CSC%" %FLAGS% /target:winexe /out:DreamOnline.exe %CORE% %VIEW% || goto failed
echo Ready: DreamOnline.exe
popd
exit /b 0
:checks
"%CSC%" %FLAGS% /target:exe /out:%TEST%\NetChecks.exe %CORE% %TEST%\NetChecks.cs || goto failed
%TEST%\NetChecks.exe || goto failed
"%CSC%" %FLAGS% /target:exe /main:DreamOnlineWin.Tests.ScreenChecks /out:%TEST%\ScreenChecks.exe %CORE% %VIEW% %TEST%\ScreenChecks.cs || goto failed
%TEST%\ScreenChecks.exe %2 || goto failed
popd
exit /b 0
:failed
popd
exit /b 1
