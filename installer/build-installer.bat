@echo off
rem Builds Tarichon-Setup-<version>.exe and Tarichon-Portable.zip into installer\Output.
rem /nopause: do not wait for a key or open the folder (for automated runs).
setlocal EnableExtensions DisableDelayedExpansion
title Tarichon - build installer

set "PF86=%ProgramFiles(x86)%"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
set "PATH=%PATH%;%PF86%\Microsoft Visual Studio\Installer"
set "ISCC="
set "VCTOOLS="
set "INTERACTIVE=1"
if /i "%~1"=="/nopause" set "INTERACTIVE="

echo Checking prerequisites...

set "SDK="
for /f "tokens=1 delims=." %%I in ('dotnet --list-sdks 2^>nul') do if "%%I"=="10" set "SDK=1"
if not defined SDK (
    echo [ERROR] .NET 10 SDK not found. Install it with:
    echo         winget install Microsoft.DotNet.SDK.10
    goto fail
)

for %%I in ("%PF86%\Inno Setup 6\ISCC.exe" "%ProgramFiles%\Inno Setup 6\ISCC.exe" "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe") do if not defined ISCC if exist "%%~I" set "ISCC=%%~I"
if not defined ISCC (
    echo [ERROR] Inno Setup 6 not found. Install it with:
    echo         winget install JRSoftware.InnoSetup
    goto fail
)

for /f "delims=" %%I in ('vswhere -latest -prerelease -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath 2^>nul') do set "VCTOOLS=%%I"
if not defined VCTOOLS (
    echo [ERROR] Visual C++ build tools not found ^(needed for the settings launcher^).
    echo         Add "Desktop development with C++" in the Visual Studio Installer.
    goto fail
)

echo Building. This takes a few minutes...
echo.
"%PS%" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-installer.ps1" -Iscc "%ISCC%" -All
if errorlevel 1 goto fail

echo.
echo [OK] Done. Files are in "%~dp0Output"
if defined INTERACTIVE (
    start "" explorer.exe "%~dp0Output"
    pause
)
exit /b 0

:fail
echo.
echo [FAILED] The installer was not built. Files already in Output may be from an older build.
if defined INTERACTIVE pause
exit /b 1
