@echo off
setlocal
cd /d "%~dp0"
if exist LoLReady.exe goto launch
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" set "FX=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FX%\csc.exe" (
  echo Windows .NET Framework C# compiler not found.
  echo .NET Framework 4.8 is required.
  pause
  exit /b 1
)
echo Building LoL Ready...
"%FX%\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /win32icon:LoLReady.ico /out:LoLReady.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:"%FX%\System.Web.Extensions.dll" Engine.cs Program.cs Controls.cs WindowsSupport.cs SelfTests.cs
if errorlevel 1 (
  if exist LoLReady.exe del LoLReady.exe
  echo Build failed. Please share this window.
  pause
  exit /b 1
)
echo Running local self-tests...
start "" /wait "%~dp0LoLReady.exe" --self-test
if not errorlevel 1 goto launch
echo Tests failed:
type test-result.txt
del LoLReady.exe
pause
exit /b 1
:launch
start "" "%~dp0LoLReady.exe"
exit /b 0
