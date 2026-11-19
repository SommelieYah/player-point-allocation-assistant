@echo off
rem Double-click to build (if needed) and open the eFootball Progression Planner.
setlocal
set "PROJ=%~dp0."
set "EXE=%PROJ%\bin\Release\net8.0\eFootballProgressionPlanner.exe"

where dotnet >nul 2>&1
if errorlevel 1 (
  echo The .NET 8 SDK isn't installed or isn't on PATH.
  echo Download it from https://dotnet.microsoft.com/download/dotnet/8.0 then try again.
  pause
  exit /b 1
)

echo Building the planner (only takes a moment when nothing has changed)...
dotnet build "%PROJ%\eFootballProgressionPlanner.csproj" -c Release -nologo -v quiet
if errorlevel 1 (
  echo.
  echo The build failed - see the messages above.
  echo If the planner is already open, close it and try again.
  pause
  exit /b 1
)

start "" "%EXE%"
endlocal
