@echo off
chcp 65001 >nul
title APP QUAN LY PHONG TRO (Flutter Web)
rem Chay app Flutter tren trinh duyet: http://localhost:5000
rem Can chay truoc: chay_server.bat (server :8080) + chay_may_quet.bat (cay quet + dau doc the).
rem App web tu goi server tai http://localhost:8080 (CORS da mo cho web).
cd /d "%~dp0..\fonend\Fonend_Boarding_House_Management_Flutter"
where flutter >nul 2>nul || (echo [LOI] Chua cai Flutter SDK hoac chua them vao PATH & pause & exit /b 1)
call flutter config --enable-web >nul
call flutter pub get
if errorlevel 1 (echo [LOI] flutter pub get that bai & pause & exit /b 1)

rem Co Chrome thi dung Chrome, khong thi dung Edge
set DEVICE=edge
call flutter devices 2>nul | findstr /i "chrome" >nul && set DEVICE=chrome
echo Chay tren %DEVICE% - http://localhost:5000  (doi cong: sua --web-port)
call flutter run -d %DEVICE% --web-port 5000
if errorlevel 1 pause
