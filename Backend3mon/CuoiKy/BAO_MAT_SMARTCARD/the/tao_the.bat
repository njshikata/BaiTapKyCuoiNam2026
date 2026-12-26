@echo off
rem =====================================================================
rem  MAN TAO THE: nhap ten -> sinh 1 the cung moi (chip: the\chip\TEN.the, khoa RSA rieng)
rem  + file the\TEN_UID.bat de chay dung the do. The moi la the TRANG: cam vao cay de chu tro cap.
rem =====================================================================
call "%~dp0he_thong\moi_truong.bat" || (pause & exit /b 1)
start "TAO THE" "%JAVA_HOME%\bin\javaw.exe" -Dfile.encoding=UTF-8 "-Dbridge.card.dir=%KHO_THE%" "-Dbridge.bat.dir=%THU_MUC_THE%" -cp "%CP%" main.TaoTheGui
