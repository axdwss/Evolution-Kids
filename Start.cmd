@echo off
setlocal
cd /d "%~dp0Thrive" || exit /b 1
set "THRIVE_CLASSROOM=1"
set "THRIVE_LESSON_HOME=%~dp0"
set "THRIVE_MACRO_TRIAL="
set "THRIVE_TRAILER="
set "PYTHONDONTWRITEBYTECODE=1"
set "PYTHONNOUSERSITE=1"
set "PYTHONPATH="
set "PYTHONHOME="
if /i "%~1"=="film" set "THRIVE_TRAILER=1"
if exist "Thrive.exe" (
  start "" "Thrive.exe" --language zh_CN
) else (
  godot --path . --language zh_CN
)
