@echo off
rem Builds only the app, no tests, into bin\ at the repository root: ChargerUps.exe and data\ beside it
setlocal
cd /d "%~dp0.."
call tools\version.cmd app
dotnet publish src\ChargerUps.Gui\ChargerUps.Gui.csproj -p:PublishProfile=App -p:Version=%VERSION% -o bin
if errorlevel 1 exit /b 1
echo.
echo Ready: %CD%\bin\ChargerUps.exe %VERSION%
