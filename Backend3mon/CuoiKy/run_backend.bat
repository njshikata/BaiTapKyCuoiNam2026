@echo off
chcp 65001 >nul
title QLPT - BACKEND (Spring Boot :8080)
cd /d "%~dp0BackEnd"

rem ===== Bat buoc JDK 21 (may dang mac dinh Java 8 -> loi cu phap gia) =====
set "JAVA_HOME=C:\Program Files\Java\jdk-21.0.11"
if not exist "%JAVA_HOME%\bin\java.exe" (
  echo [LOI] Khong tim thay JDK 21 tai %JAVA_HOME%
  echo Sua dong "set JAVA_HOME=..." trong file nay cho dung duong dan JDK 21.
  pause & exit /b 1
)
set "PATH=%JAVA_HOME%\bin;%PATH%"

rem ===== Kiem tra PostgreSQL =====
netstat -ano | findstr /R /C:":5432 .*LISTENING" >nul
if errorlevel 1 (
  echo [CANH BAO] PostgreSQL chua chay o cong 5432. Hay bat service PostgreSQL truoc.
  pause
)

rem ===== Cong 8080 dang bi chiem (backend cu chua tat) =====
for /f "tokens=5" %%p in ('netstat -ano ^| findstr /R /C:":8080 .*LISTENING"') do (
  echo Cong 8080 dang duoc dung boi PID %%p.
  choice /M "Tat tien trinh cu de chay lai"
  if not errorlevel 2 taskkill /F /T /PID %%p >nul
)

echo.
echo ===== Dang chay backend: http://localhost:8080  (Ctrl+C de dung) =====
echo.
call "%~dp0BackEnd\mvnw.cmd" spring-boot:run
echo.
echo Backend da dung (ma thoat %errorlevel%).
pause
