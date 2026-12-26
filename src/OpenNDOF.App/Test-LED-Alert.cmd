@echo off
setlocal
if not exist "%~dp0OpenNDOF.App.exe" (
    echo Extract the entire ZIP and run this file beside OpenNDOF.App.exe.
    pause
    exit /b 2
)
start "" /wait "%~dp0OpenNDOF.App.exe" --led-alert
if errorlevel 1 (
    echo Open Bridge, connect the device and enable local alert signals in Configuration.
    pause
    exit /b 1
)
echo Signal sent. Check the ring and the LED diagnostics status in Bridge.
pause
