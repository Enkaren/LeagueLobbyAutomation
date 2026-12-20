@echo off
setlocal
cd /d "%~dp0.."
tasklist /FI "IMAGENAME eq LoLReady.exe" /NH | find /I "LoLReady.exe" >nul
if not errorlevel 1 (
  echo LoL Ready is still running. Use Exit application in its system tray menu, then retry.
  exit /b 2
)
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" set "FX=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FX%\csc.exe" (
  echo Windows .NET Framework 4.8 C# compiler not found.
  exit /b 1
)
if exist test-result.txt del /q test-result.txt
echo Building LoL Ready...
"%FX%\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /win32icon:assets\LoLReady.ico /resource:assets\LoLReady.ico,LoLReady.Brand.ico /out:LoLReady.new.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:"%FX%\System.Web.Extensions.dll" src\Core\Engine.cs src\Program.cs src\UI\Controls.cs src\Infrastructure\WindowsSupport.cs tests\SelfTests.cs src\UI\Localization.cs src\Infrastructure\GitUpdater.cs src\Infrastructure\DesktopIntegration.cs src\Infrastructure\PortraitSource.cs src\UI\ChampionList.cs src\UI\TrayToast.cs
if errorlevel 1 goto compilefailed
echo Running self-tests...
start "" /wait "%~dp0..\LoLReady.new.exe" --self-test
if errorlevel 1 goto testfailed
if not exist test-result.txt goto testfailed
findstr /B /C:"PASS" test-result.txt >nul
if errorlevel 1 goto testfailed
type test-result.txt
echo.
echo Installing verified executable...
powershell.exe -NoLogo -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; $src=Join-Path (Get-Location) 'LoLReady.new.exe'; $dst=Join-Path (Get-Location) 'LoLReady.exe'; $bak=Join-Path (Get-Location) 'LoLReady.previous.exe'; for($i=0;$i -lt 8;$i++){try{if([IO.File]::Exists($dst)){[IO.File]::Replace($src,$dst,$bak)}else{[IO.File]::Move($src,$dst)}; exit 0}catch{if($i -eq 7){[Console]::Error.WriteLine($_.Exception.Message);exit 3};Start-Sleep -Milliseconds 750}}"
if errorlevel 1 goto replacefailed
echo Installed successfully.
exit /b 0
:compilefailed
echo Compilation failed. Existing executable was not replaced.
exit /b 1
:testfailed
if exist test-result.txt type test-result.txt
echo.
echo Self-tests failed. Existing executable was not replaced.
exit /b 1
:replacefailed
echo Tests passed, but Windows could not replace LoLReady.exe.
echo Confirm that LoL Ready is fully closed, including the system tray, then retry Start.bat.
echo The tested new executable and previous executable have been retained.
exit /b 3
