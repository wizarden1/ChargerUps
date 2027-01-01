@echo off
rem Builds the PowerShell module into bin\module\ChargerUps: the manifest, its dlls and data\ beside them
setlocal
cd /d "%~dp0.."
call tools\version.cmd module
dotnet publish src\ChargerUps.PowerShell\ChargerUps.PowerShell.csproj -c Release -p:Version=%VERSION% -o bin\module\ChargerUps
if errorlevel 1 exit /b 1
powershell -NoProfile -ExecutionPolicy Bypass -File tools\stamp-module.ps1 bin\module\ChargerUps\ChargerUps.psd1 %VERSION%
if errorlevel 1 exit /b 1
echo.
echo Ready: Import-Module "%CD%\bin\module\ChargerUps" %VERSION%
