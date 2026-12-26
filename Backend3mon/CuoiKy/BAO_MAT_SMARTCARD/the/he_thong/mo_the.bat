@echo off
rem =====================================================================
rem  Mo 1 THE CUNG (dung chung cho the_1_<UID>.bat, the_2_<UID>.bat ... va cac file do tao_the.bat sinh ra).
rem  Cach dung: mo_the.bat TEN_THE   (chip cua the: the\chip\TEN_THE.the)
rem  The chi co 2 nut: CAM VAO CAY / RUT THE RA. The KHONG noi chuyen voi server.
rem =====================================================================
if "%~1"=="" (echo Thieu ten the & pause & exit /b 1)
call "%~dp0moi_truong.bat" || (pause & exit /b 1)
start "THE %~1" "%JAVA_HOME%\bin\javaw.exe" -Dfile.encoding=UTF-8 "-Dbridge.card.dir=%KHO_THE%" -cp "%CP%" main.TheCung "%KHO_THE%\%~1.the"
