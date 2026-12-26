@echo off
chcp 65001 >nul
title APP QUAN LY PHONG TRO - mo tren dien thoai (cung Wi-Fi)
rem Build ban web RELEASE (nhe, khong mo Chrome debug) roi phat tren mang LAN, cong 5000.
rem Can chay truoc: chay_server.bat (server :8080).
rem Dien thoai mo: http://<IP may tinh>:5000   (IP in ra ben duoi)
cd /d "%~dp0..\fonend\Fonend_Boarding_House_Management_Flutter"
where flutter >nul 2>nul || (echo [LOI] Chua cai Flutter SDK hoac chua them vao PATH & pause & exit /b 1)
where python >nul 2>nul || (echo [LOI] Chua cai Python - can de phat trang web & pause & exit /b 1)

call flutter config --enable-web >nul
call flutter build web --release
if errorlevel 1 (echo [LOI] Build web that bai & pause & exit /b 1)

echo.
echo ===== Mo tren dien thoai (cung Wi-Fi) bang mot trong cac dia chi: =====
for /f "tokens=2 delims=:" %%a in ('ipconfig ^| findstr /c:"IPv4"') do for /f "tokens=1" %%b in ("%%a") do echo    http://%%b:5000
echo (Lan dau Windows hoi tuong lua thi bam "Allow" cho Python va Java)
echo.
python -m http.server 5000 --bind 0.0.0.0 --directory build\web
pause
