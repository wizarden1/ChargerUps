@echo off
rem Builds the PowerShell module into bin\module\ChargerUps: the manifest, its dlls and data\ beside them
setlocal
cd /d "%~dp0.."
dotnet publish src\ChargerUps.PowerShell\ChargerUps.PowerShell.csproj -c Release -o bin\module\ChargerUps
if errorlevel 1 exit /b 1
echo.
echo Ready: Import-Module "%CD%\bin\module\ChargerUps"
