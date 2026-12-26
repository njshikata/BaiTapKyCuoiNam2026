@echo off
chcp 65001 >nul
title QLPT - SERVER (Spring Boot :8080)
rem =====================================================================
rem  CHAY SERVER BACKEND (Spring Boot, cong 8080) - JDK 21
rem  Can: PostgreSQL dang chay (cong 5432)
rem  Thu tu khi demo: 1. chay_server.bat   2. chay_may_quet.bat (+ the/the_N_<UID>.bat)   3. chay_web.bat / chay_test.bat
rem =====================================================================
set "BACKEND=%~dp0..\BackEnd"
set "JAVA_HOME=C:\Program Files\Java\jdk-21.0.11"
if not exist "%JAVA_HOME%\bin\java.exe" (
  echo [LOI] Khong tim thay JDK 21 tai %JAVA_HOME%
  echo Sua dong "set JAVA_HOME=..." trong file nay cho dung duong dan JDK 21.
  pause & exit /b 1
)
set "PATH=%JAVA_HOME%\bin;%PATH%"

netstat -ano | findstr /R /C:":5432 .*LISTENING" >nul
if errorlevel 1 (
  echo [CANH BAO] PostgreSQL chua chay o cong 5432. Hay bat service PostgreSQL truoc.
  pause
)

for /f "tokens=5" %%p in ('netstat -ano ^| findstr /R /C:":8080 .*LISTENING"') do (
  echo Cong 8080 dang duoc dung boi PID %%p ^(server cu chua tat^).
  choice /M "Tat tien trinh cu de chay lai"
  if not errorlevel 2 taskkill /F /T /PID %%p >nul
)

echo.
echo ===== SERVER: http://localhost:8080   (Ctrl+C de dung) =====
echo  Cho dong "Started QlptApplication" la server da san sang.
echo.
cd /d "%BACKEND%"
call "%BACKEND%\mvnw.cmd" -o spring-boot:run
if errorlevel 1 (
  echo.
  echo Chay offline that bai, thu lai co tai thu vien...
  call "%BACKEND%\mvnw.cmd" spring-boot:run
)
echo.
echo Server da dung.
pause
