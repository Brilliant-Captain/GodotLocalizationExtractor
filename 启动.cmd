@echo off
cd /d "%~dp0"
if exist "release\v0.4.0\GodotLocalizationExtractor.exe" (
  start "" "release\v0.4.0\GodotLocalizationExtractor.exe"
) else (
  echo Please run tools\build.ps1 first.
  pause
)
