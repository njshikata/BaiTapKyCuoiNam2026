@echo off
chcp 65001 >nul
title DAU DOC THE CUA CAY QUET (:8088)
rem =====================================================================
rem  DAU DOC THE CUA CAY QUET (Card Bridge :8088) - JDK 8. chay_may_quet.bat tu bat file nay.
rem  Khe cam the nam trong cay quet; moi giao tiep voi server deu di qua day.
rem  Luc bat khe TRONG. Mo the (the\the_1_<UID>.bat ...) roi bam "Cam vao cay".
rem  Chip cua tung the luu trong file rieng the\chip\TEN.the (tat mo van con).
rem =====================================================================
for /f "tokens=5" %%p in ('netstat -ano ^| findstr /R /C:":8088 .*LISTENING"') do (
  echo Cong 8088 dang duoc dung boi PID %%p ^(dau doc cu chua tat^).
  choice /M "Tat tien trinh cu de chay lai"
  if not errorlevel 2 taskkill /F /T /PID %%p >nul
)
call "%~dp0moi_truong.bat" || (pause & exit /b 1)

echo.
echo ===== DAU DOC CUA CAY QUET: http://localhost:8088  (chip the: %KHO_THE%) =====
echo  Dong cua so nay de tat dau doc.
echo.
"%JAVA_HOME%\bin\java.exe" -Dfile.encoding=UTF-8 "-Dbridge.card.dir=%KHO_THE%" -cp "%CP%" main.CardBridgeServer
echo.
echo Dau doc da dung.
pause
