@echo off
rem For the publish scripts: sets VERSION for app or module. Without git, its history or its tags the build is "local"
set VERSION=
dotnet tool restore >nul
for /f "delims=" %%v in ('powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0version.ps1" %1') do set VERSION=%%v
if not defined VERSION set VERSION=0.0.0-local
echo Version: %VERSION%
