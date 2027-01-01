@echo off
setlocal
cd /d "%~dp0"
set "PYTHONPATH="
set "PYTHONHOME="
set "PYTHONNOUSERSITE=1"
".tools\voice\Scripts\pythonw.exe" "mentor\preferences.py"
