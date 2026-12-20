@echo off
setlocal
cd /d "%~dp0"
where git >nul 2>&1
if errorlevel 1 (
  echo Git is required to update this checkout.
  pause
  exit /b 1
)
git pull --ff-only
if errorlevel 1 (
  echo Update stopped. Resolve Git errors before trying again.
  pause
  exit /b 1
)
call Start.bat
