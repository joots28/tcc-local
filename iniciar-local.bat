@echo off
setlocal

where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET SDK 8 nao encontrado. Instale em https://dotnet.microsoft.com/download/dotnet/8.0
  pause
  exit /b 1
)

where node >nul 2>nul
if errorlevel 1 (
  echo Node.js nao encontrado. Instale a versao 20 ou superior.
  pause
  exit /b 1
)

echo Iniciando ChurchManager local...
start "ChurchManager API" cmd /k "cd /d "%~dp0backend\ChurchManager.Api" && dotnet restore && dotnet run --urls http://localhost:5080"
start "ChurchManager Frontend" cmd /k "cd /d "%~dp0frontend" && npm install && npm run dev"

echo API:      http://localhost:5080
echo Frontend: http://localhost:5173
echo Banco:    backend\ChurchManager.Api\data\churchmanager.db
echo.
echo Mantenha as duas janelas abertas enquanto usar o sistema.
