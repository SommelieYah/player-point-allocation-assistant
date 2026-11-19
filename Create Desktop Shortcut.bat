@echo off
rem Run once: puts an "eFootball Planner" shortcut on your desktop that opens Run Planner.bat.
setlocal
set "TARGET=%~dp0Run Planner.bat"
set "ICON=%~dp0Assets\app.ico"
set "WORKDIR=%~dp0"

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$desk = [Environment]::GetFolderPath('Desktop');" ^
  "$lnk = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $desk 'eFootball Planner.lnk'));" ^
  "$lnk.TargetPath = $env:TARGET; $lnk.WorkingDirectory = $env:WORKDIR; $lnk.IconLocation = $env:ICON;" ^
  "$lnk.WindowStyle = 7; $lnk.Description = 'eFootball Progression Planner'; $lnk.Save();" ^
  "Write-Host ('Created ' + (Join-Path $desk 'eFootball Planner.lnk'))"
if errorlevel 1 (
  echo Couldn't create the shortcut.
  pause
  exit /b 1
)
pause
endlocal
