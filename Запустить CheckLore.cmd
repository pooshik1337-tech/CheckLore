@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

set "EXE=%~dp0CheckLore.App\bin\Debug\net9.0\CheckLore.App.exe"

if not exist "%EXE%" (
  echo [CheckLore] Не найден файл приложения:
  echo   %EXE%
  echo.
  echo Сначала соберите проект: dotnet build CheckLore.sln
  pause
  exit /b 1
)

start "" "%EXE%"
exit /b 0
