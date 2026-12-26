@echo off
chcp 65001 >nul
title TEST BAO MAT THE THONG MINH
rem =====================================================================
rem  Chay toan bo test the thong minh:
rem   1. Applet + bridge (chip gia lap jCardSim)            ~10 giay
rem   2. TOAN BO test backend (the + phong, hoa don, ...)    ~1 phut
rem   3. TOAN HE THONG: app -> backend -> bridge -> chip     ~1.5 phut
rem     (can bat truoc: PostgreSQL, run_backend.bat, bridge)
rem =====================================================================
set "ROOT=%~dp0.."
set "JDK21=C:\Program Files\Java\jdk-21.0.11"
set "JDK8=C:\Program Files\Eclipse Adoptium\jdk-8.0.512.9-hotspot"
set "JAVACARD=%ROOT%\..\..\JavaCard\JavaCard_Intelj\javacard-gradle-template-master"
set "RESULT="

echo.
echo ===== [1/3] APPLET + BRIDGE (gradlew :applet:test) =====
pushd "%JAVACARD%"
set "JAVA_HOME=%JDK8%"
call "%JAVACARD%\gradlew.bat" :applet:test --offline -q
if errorlevel 1 (set "RESULT=%RESULT% [1]LOI") else (set "RESULT=%RESULT% [1]OK")
popd

echo.
echo ===== [2/3] TOAN BO TEST BACKEND (mvnw test) =====
pushd "%ROOT%\BackEnd"
set "JAVA_HOME=%JDK21%"
set "PATH=%JDK21%\bin;%PATH%"
call "%ROOT%\BackEnd\mvnw.cmd" -q -o test
if errorlevel 1 (set "RESULT=%RESULT% [2]LOI") else (set "RESULT=%RESULT% [2]OK")

echo.
echo ===== [3/3] TOAN HE THONG (backend :8080 + bridge :8088) =====
netstat -ano | findstr /R /C:":8080 .*LISTENING" >nul
if errorlevel 1 (
  echo [BO QUA] Server chua chay - mo chay_server.bat truoc.
  set "RESULT=%RESULT% [3]BO-QUA"
  goto end3
)
netstat -ano | findstr /R /C:":8088 .*LISTENING" >nul
if errorlevel 1 (
  echo [BO QUA] Dau doc the chua chay - mo chay_may_quet.bat truoc.
  set "RESULT=%RESULT% [3]BO-QUA"
  goto end3
)
call "%ROOT%\BackEnd\mvnw.cmd" -o test -Dtest=CardSystemE2ETest -De2e=true | findstr /C:"PASS" /C:"FAIL" /C:"===" /C:"BUILD"
if errorlevel 1 (set "RESULT=%RESULT% [3]?") else (set "RESULT=%RESULT% [3]XONG")
:end3
popd

echo.
echo =====================================================================
echo  KET QUA:%RESULT%
echo  (Chi tiet test 3: dong "TONG: ... PASS, ... FAIL" o tren)
echo =====================================================================
pause
