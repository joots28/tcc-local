@echo off
setlocal

where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET SDK 8 nao encontrado.
  pause
  exit /b 1
)

cd /d "%~dp0backend\\ChurchManager.Api"
set "CHURCHMANAGER_DB_PATH=data/churchmanager.db"
set "FRONTEND_ORIGIN=https://localhost"
set "ASPNETCORE_URLS=http://0.0.0.0:5080"

echo ChurchManager - Servidor de rede local
echo A API ficara disponivel na porta 5080.
echo O celular precisa estar conectado a mesma rede Wi-Fi.
echo Nao compartilhe esta API em redes publicas.
echo.
dotnet restore
if errorlevel 1 pause & exit /b 1
dotnet run --no-launch-profile
pause
