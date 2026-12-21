@echo off
rem Builds SuperHotKey.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
rem   build.bat        builds SuperHotKey.exe
rem   build.bat test   builds and runs the tests
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
set OPTS=/nologo /codepage:65001 /warn:4 /r:System.Windows.Forms.dll /r:System.Drawing.dll /resource:keys.ini,SuperHotKey.keys.ini

if /i "%~1"=="test" goto test

"%CSC%" %OPTS% /target:winexe /optimize+ /out:SuperHotKey.exe src\*.cs
if errorlevel 1 (
    echo.
    echo Build failed. If SuperHotKey is running, exit it from the tray icon and try again.
    exit /b 1
)
echo Built SuperHotKey.exe
exit /b 0

:test
"%CSC%" %OPTS% /target:exe /out:tests\SuperHotKeyTests.exe /main:SuperHotKey.Tests.TestRunner src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
tests\SuperHotKeyTests.exe
exit /b %errorlevel%
