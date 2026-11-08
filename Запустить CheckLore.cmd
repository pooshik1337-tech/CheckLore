@echo off
cd /d "S:\CheckLore"

:loop
"S:\CheckLore\CheckLore.App\bin\Debug\net9.0\CheckLore.App.exe"
echo.
echo [CheckLore] Restarting... (close this window to stop)
timeout /t 1 >nul
goto loop
