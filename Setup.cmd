@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
title Dotster - Windows setup
echo Dotster - local setup - Windows BETA
echo No network, no administrator privileges, no external installations.
echo.
if "%LOCALAPPDATA%"=="" goto profile_missing
if not exist "%~dp0src\Core.cs" goto source_missing
if not exist "%~dp0src\Gui.cs" goto source_missing
if not exist "%~dp0src\Cli.cs" goto source_missing
if not exist "%~dp0src\Dotster.ico" goto source_missing
if not exist "%~dp0src\VolyantSignature.png" goto source_missing
if not exist "%~dp0Text for ChatGPT.txt" goto source_missing

set "FRAME=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FRAME%\csc.exe" set "FRAME=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
set "CSC=%FRAME%\csc.exe"
if not exist "%CSC%" goto compiler_missing

set "APPDIR=%LOCALAPPDATA%\Programs\Dotster"
set "BUILD=%TEMP%\Dotster-build-%RANDOM%-%RANDOM%-%RANDOM%"
if exist "%BUILD%" goto build_missing
mkdir "%BUILD%" || goto build_missing

echo [1/4] Building the desktop application locally...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /utf8output /out:"%BUILD%\Dotster.exe" /win32icon:"%~dp0src\Dotster.ico" /resource:"%~dp0src\VolyantSignature.png",Dotster.VolyantSignature /resource:"%~dp0Text for ChatGPT.txt",Dotster.AgentInstructions /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "%~dp0src\Core.cs" "%~dp0src\Gui.cs" > "%BUILD%\gui-build.log" 2>&1
if errorlevel 1 goto build_failed
echo [2/4] Building the local command-line interface...
"%CSC%" /nologo /target:exe /platform:anycpu /optimize+ /codepage:65001 /utf8output /out:"%BUILD%\DotsterCLI.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll "%~dp0src\Core.cs" "%~dp0src\Cli.cs" > "%BUILD%\cli-build.log" 2>&1
if errorlevel 1 goto build_failed

echo [3/4] Testing the actual compiled command-line interface...
"%BUILD%\DotsterCLI.exe" --cli self-test > "%BUILD%\self-test.log" 2>&1
if errorlevel 1 goto test_failed
type "%BUILD%\self-test.log"

echo [4/4] Installing only into your personal application folder...
if not exist "%APPDIR%" mkdir "%APPDIR%" || goto install_failed
tasklist /FI "IMAGENAME eq Dotster.exe" /NH 2>nul | find /i "Dotster.exe" >nul
if not errorlevel 1 goto running
tasklist /FI "IMAGENAME eq DotsterCLI.exe" /NH 2>nul | find /i "DotsterCLI.exe" >nul
if not errorlevel 1 goto running
set "HAD_CLI=0"
set "HAD_GUI=0"
if exist "%APPDIR%\DotsterCLI.exe" (
    copy /y "%APPDIR%\DotsterCLI.exe" "%BUILD%\previous-DotsterCLI.exe" >nul || goto install_failed
    set "HAD_CLI=1"
)
if exist "%APPDIR%\Dotster.exe" (
    copy /y "%APPDIR%\Dotster.exe" "%BUILD%\previous-Dotster.exe" >nul || goto install_failed
    set "HAD_GUI=1"
)
copy /y "%BUILD%\DotsterCLI.exe" "%APPDIR%\DotsterCLI.exe" >nul || goto restore_install
copy /y "%BUILD%\Dotster.exe" "%APPDIR%\Dotster.exe" >nul || goto restore_install
fc /b "%BUILD%\DotsterCLI.exe" "%APPDIR%\DotsterCLI.exe" >nul || goto restore_install
fc /b "%BUILD%\Dotster.exe" "%APPDIR%\Dotster.exe" >nul || goto restore_install
"%APPDIR%\DotsterCLI.exe" --cli bootstrap
if errorlevel 1 goto restore_install
echo.
echo Installation complete:
echo %APPDIR%
echo Your existing data was not reset.
echo.
start "" "%APPDIR%\Dotster.exe"
echo You can open the installed Dotster.exe again using Open Dotster.cmd.
echo Build logs and old executable backups: %BUILD%
pause
exit /b 0

:profile_missing
echo ERROR: LOCALAPPDATA is missing. Run under a normal Windows user account.
goto failure
:source_missing
echo ERROR: Source files are missing. Fully extract the ZIP first.
goto failure
:compiler_missing
echo ERROR: Windows .NET Framework 4.x C# compiler csc.exe was not found.
echo This package requires the built-in .NET Framework on Windows 10/11.
echo Check with your system administrator if the component is disabled or absent.
echo Nothing was downloaded, no security settings were modified.
goto failure
:build_missing
echo ERROR: Could not create a temporary build folder.
goto failure
:build_failed
echo ERROR: C# compilation did not succeed. No new application installed.
if exist "%BUILD%\gui-build.log" type "%BUILD%\gui-build.log"
if exist "%BUILD%\cli-build.log" type "%BUILD%\cli-build.log"
echo Logs: %BUILD%
goto failure
:test_failed
echo ERROR: The actual compiled CLI failed its self-test. No new application installed.
type "%BUILD%\self-test.log"
echo Logs: %BUILD%
goto failure
:running
echo The application is still open. Close it yourself and run Setup.cmd again.
echo The existing local state was not touched.
goto failure
:restore_install
echo Installation failed; restoring previous executable pair.
if "%HAD_CLI%"=="1" (
    copy /y "%BUILD%\previous-DotsterCLI.exe" "%APPDIR%\DotsterCLI.exe" >nul || goto rollback_failed
) else (
    if exist "%APPDIR%\DotsterCLI.exe" del /q "%APPDIR%\DotsterCLI.exe"
)
if "%HAD_GUI%"=="1" (
    copy /y "%BUILD%\previous-Dotster.exe" "%APPDIR%\Dotster.exe" >nul || goto rollback_failed
) else (
    if exist "%APPDIR%\Dotster.exe" del /q "%APPDIR%\Dotster.exe"
)
echo Previous executable pair restored. Task data was not reset.
goto install_failed
:rollback_failed
echo ERROR: Restore failed. Original backups are in %BUILD%. Close Dotster and restore those files.
goto failure
:install_failed
echo ERROR: Could not install or open the local data folder.
echo Close Dotster, check the permissions and try once again.
echo Logs: %BUILD%
goto failure
:failure
pause
exit /b 1
