@echo off
rem =====================================================================
rem  Dung chung (khong chay truc tiep): JDK 8, du an JavaCard, kho chip the (the\chip\), classpath.
rem =====================================================================
set "JAVACARD=%~dp0..\..\..\..\..\JavaCard\JavaCard_Intelj\javacard-gradle-template-master"
set "JAVA_HOME=C:\Program Files\Eclipse Adoptium\jdk-8.0.512.9-hotspot"
for %%d in ("%~dp0..\chip") do set "KHO_THE=%%~fd"
for %%d in ("%~dp0..") do set "THU_MUC_THE=%%~fd"
if not exist "%JAVA_HOME%\bin\java.exe" (
  echo [LOI] Khong tim thay JDK 8 tai %JAVA_HOME%
  echo Sua dong "set JAVA_HOME=..." trong file the\he_thong\moi_truong.bat cho dung duong dan JDK 8.
  exit /b 1
)
if not exist "%JAVACARD%\gradlew.bat" (
  echo [LOI] Khong tim thay du an JavaCard tai %JAVACARD%
  exit /b 1
)
rem Bien dich + ghi classpath (nhanh neu khong doi code)
pushd "%JAVACARD%"
call "%JAVACARD%\gradlew.bat" :applet:xuatClasspath --offline -q
if errorlevel 1 call "%JAVACARD%\gradlew.bat" :applet:xuatClasspath -q
popd
if not exist "%JAVACARD%\applet\build\classpath.txt" (
  echo [LOI] Khong bien dich duoc du an JavaCard
  exit /b 1
)
set /p CP=<"%JAVACARD%\applet\build\classpath.txt"
exit /b 0
