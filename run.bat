@echo off
setlocal
title Online Images Hub
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo .NET 8 SDK was not found on this computer.
    echo Install ".NET SDK 8.0" from https://dotnet.microsoft.com/download/dotnet/8.0
    echo Then double-click run.bat again.
    pause
    exit /b 1
)

echo Starting Online Images Hub...
echo Open http://localhost:5080 in your browser.
echo First run creates a local SQLite database automatically - no SQL Server needed.
echo Press Ctrl+C in this window to stop the app.
echo.
set ASPNETCORE_ENVIRONMENT=Development
dotnet run --project e-project\e-project.csproj --urls http://localhost:5080
pause
