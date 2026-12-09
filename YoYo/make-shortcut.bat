@echo off
cd /d "%~dp0"
if not exist "publish\YoYo.exe" (
  echo publish\YoYo.exe not found. Run build.bat first.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -Command "$exe=(Resolve-Path 'publish\YoYo.exe').Path; $s=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop')+'\YoYo.lnk'); $s.TargetPath=$exe; $s.WorkingDirectory=(Split-Path $exe); $s.IconLocation=$exe+',0'; $s.Description='YoYo'; $s.Save()"
if errorlevel 1 (
  echo Failed to create the shortcut.
  pause
  exit /b 1
)
echo Shortcut "YoYo" created on the Desktop.
pause
