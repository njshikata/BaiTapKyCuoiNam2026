@echo off
chcp 65001 >nul
title MAY QUET THE (C# WinForms)
rem =====================================================================
rem  CAY QUET THE = may quet (C#) + DAU DOC THE nam trong cay (:8088).
rem  May quet chi goi API server (ky HMAC), KHONG luu du lieu.
rem  Can chay truoc: chay_server.bat. Dau doc chua bat thi tu bat (cua so thu nho).
rem  Sau do mo the trong thu muc the: the_1_<UID>.bat / the_2_<UID>.bat / the_3_<UID>.bat (hoac tao_the.bat) -> "Cam vao cay".
rem =====================================================================
netstat -ano | findstr /R /C:":8088 .*LISTENING" >nul
if errorlevel 1 (
  echo Bat dau doc the cua cay quet...
  start "DAU DOC CAY QUET" /min cmd /c ""%~dp0the\he_thong\dau_doc.bat""
)
cd /d "%~dp0..\MayQuetThe"
where dotnet >nul 2>nul || (echo [LOI] Chua cai .NET SDK 8 - tai tai https://dotnet.microsoft.com & pause & exit /b 1)
dotnet run --project MayQuetThe\MayQuetThe.csproj -c Release
if errorlevel 1 pause
