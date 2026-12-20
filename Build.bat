@echo off
setlocal
cd /d "%~dp0"
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" set "FX=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FX%\csc.exe" (
  echo Windows .NET Framework 4.8 C# compiler not found.
  exit /b 1
)
echo Building LoL Ready...
"%FX%\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /win32icon:LoLReady.ico /out:LoLReady.new.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:"%FX%\System.Web.Extensions.dll" Engine.cs Program.cs Controls.cs WindowsSupport.cs SelfTests.cs Localization.cs GitUpdater.cs DesktopIntegration.cs PortraitSource.cs ChampionList.cs TrayToast.cs
if errorlevel 1 goto failed
echo Running self-tests...
start "" /wait "%~dp0LoLReady.new.exe" --self-test
if errorlevel 1 goto failed
move /y LoLReady.new.exe LoLReady.exe >nul
if errorlevel 1 goto failed
type test-result.txt
exit /b 0
:failed
if exist test-result.txt type test-result.txt
if exist LoLReady.new.exe del LoLReady.new.exe
echo Build or tests failed. Close the running app before rebuilding.
exit /b 1
