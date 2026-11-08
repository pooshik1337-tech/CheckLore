@echo off
chcp 65001 >nul
set "APP=S:\CheckLore\CheckLore.App\bin\Debug\net9.0\CheckLore.App.exe"
if exist "%APP%" (
  start "" "%APP%"
) else (
  echo Сборка не найдена. Выполняю сборку...
  dotnet run --project "S:\CheckLore\CheckLore.App\CheckLore.App.csproj"
)
