@echo off
set "EXE=%~dp0QuanTriQLPT\bin\Release\net8.0-windows\QuanTriQLPT.exe"
if exist "%EXE%" goto chay
echo Chua build. Dang build...
dotnet build -c Release "%~dp0QuanTriQLPT\QuanTriQLPT.csproj"
if errorlevel 1 (
  pause
  exit /b 1
)
:chay
cd /d "%~dp0QuanTriQLPT\bin\Release\net8.0-windows"
start "" QuanTriQLPT.exe
