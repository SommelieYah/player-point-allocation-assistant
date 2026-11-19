@echo off
rem Builds the release zip: a ready-to-run ProgressionPlanner.exe (no .NET install needed),
rem the player template, user guide and start notes. Output goes to the project's dist folder.
setlocal
set "PROJ=%~dp0."

where dotnet >nul 2>&1
if errorlevel 1 (
  echo The .NET 8 SDK isn't installed or isn't on PATH.
  echo Download it from https://dotnet.microsoft.com/download/dotnet/8.0 then try again.
  pause
  exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%PROJ%\Tools\publish-release.ps1"
if errorlevel 1 (
  echo.
  echo Building the release failed - see the messages above.
  pause
  exit /b 1
)

echo.
echo Done. Opening the dist folder...
start "" "%PROJ%\dist"
endlocal
