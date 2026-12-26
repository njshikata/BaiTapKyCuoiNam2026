@echo off
chcp 65001 >nul
title QLPT - FRONTEND Android (Flutter)
cd /d "%~dp0fonend\Fonend_Boarding_House_Management_Flutter"

rem ===== Cau hinh =====
set "LDPLAYER=D:\LDPlayer\LDPlayer9"
set "ADB=%LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe"
if not exist "%ADB%" set "ADB=adb"

where flutter >nul 2>nul
if errorlevel 1 (
  echo [LOI] Khong tim thay lenh flutter trong PATH.
  pause & exit /b 1
)

netstat -ano | findstr /R /C:":8080 .*LISTENING" >nul
if errorlevel 1 echo [CANH BAO] Backend chua chay o cong 8080 - hay mo run_backend.bat truoc.

:menu
echo.
echo ============== CHAY APP QLPT (ANDROID) ==============
echo  1. LDPlayer - PROFILE    - FPS/RAM giong ban that, dung de DEMO/BAO CAO
echo  2. LDPlayer - DEBUG      - de sua code (hot reload), FPS bi SAI, khong dung de do
echo  3. DO TREN APP THAT (du lieu that tu server): build+cai APK profile, moi luot TAT HAN app - bat lai - do
echo  4. Dien thoai that qua USB - PROFILE
echo  5. flutter clean + pub get (khi bi loi build)
echo  6. BUILD 2 BAN APK: apk\app_chua_toi_uu.apk + apk\app_toi_uu.apk (de cai len 2 may so sanh)
echo  7. Kiem tra chinh sach luu anh (90 ngay / doi chu 30 ngay / phien ban) - test chuc nang
echo  8. DevTools tren dien thoai that (USB) - xem bieu do Memory / Performance
echo  9. DO NHANH (khong build lai APK) - 1-3 lan lap, ket qua luu theo ngay gio (bench_out\LICH_SU.md)
echo  0. Thoat
echo =====================================================
set "opt="
set /p opt=Chon:

if "%opt%"=="1" goto ld_profile
if "%opt%"=="2" goto ld_debug
if "%opt%"=="3" goto realbench_build
if "%opt%"=="4" goto phone
if "%opt%"=="5" goto clean
if "%opt%"=="9" goto realbench
if "%opt%"=="6" goto two_apk
if "%opt%"=="7" goto policy
if "%opt%"=="8" goto devtools
if "%opt%"=="0" exit /b 0
goto menu

rem ---------- Mo LDPlayer (neu chua mo) + ket noi adb + chuyen cong 8080 ----------
:ensure_ld
"%ADB%" connect 127.0.0.1:5555 >nul 2>nul
call :find_device
if defined DEV goto ld_ready
if not exist "%LDPLAYER%\ldconsole.exe" (
  echo [LOI] Khong thay LDPlayer o %LDPLAYER% - sua bien LDPLAYER dau file.
  exit /b 1
)
echo Dang mo LDPlayer...
"%LDPLAYER%\ldconsole.exe" launch --index 0
echo Doi LDPlayer khoi dong (toi da ~2 phut)...
for /l %%i in (1,1,40) do (
  ping -n 4 127.0.0.1 >nul
  "%ADB%" connect 127.0.0.1:5555 >nul 2>nul
  call :find_device
  if defined DEV goto ld_ready
)
echo [LOI] Khong ket noi duoc LDPlayer. Trong LDPlayer: Cai dat ^> Khac ^> Go loi ADB ^> "Mo ket noi cuc bo".
exit /b 1
:ld_ready
rem App tu do server luc mo (IP build -> 127.0.0.1 qua adb reverse -> 10.0.2.2 -> IP lan truoc), nen:
rem  - nhung IP LAN hien tai cua may tinh vao APK
rem  - VA bat "adb reverse" lam duong du phong (doi Wi-Fi / doi IP van chay, khong can build lai)
set "HOSTIP="
for /f %%i in ('powershell -NoProfile -Command "(Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -ne $null -and $_.NetAdapter.Status -eq 'Up' } | Select-Object -First 1).IPv4Address.IPAddress"') do set "HOSTIP=%%i"
"%ADB%" -s %DEV% reverse tcp:8080 tcp:8080 >nul 2>nul
if not defined HOSTIP set "HOSTIP=127.0.0.1"
echo Thiet bi: %DEV%  ^|  Backend: http://%HOSTIP%:8080 (du phong: 127.0.0.1 qua adb reverse)
exit /b 0

:find_device
set "DEV="
for /f "tokens=1,2" %%a in ('"%ADB%" devices') do (
  if "%%b"=="device" if not defined DEV set "DEV=%%a"
)
exit /b 0

:ld_profile
call :ensure_ld || goto done
call flutter pub get
call flutter run --profile -d %DEV% --dart-define=API_HOST=%HOSTIP%
goto done

:ld_debug
call :ensure_ld || goto done
call flutter pub get
call flutter run -d %DEV% --dart-define=API_HOST=%HOSTIP%
goto done

:phone
"%ADB%" devices
call :find_device
if not defined DEV (
  echo [LOI] Khong thay dien thoai. Bat "Go loi USB" ^(USB debugging^) va cam cap.
  goto done
)
"%ADB%" -s %DEV% reverse tcp:8080 tcp:8080
call flutter pub get
call flutter run --profile -d %DEV% --dart-define=API_HOST=127.0.0.1
goto done

:two_apk
rem Hai ban APK giong het code, chi khac MAC DINH cong tac toi uu (PerfFlags.buildMode):
rem   PERF_MODE=chua_toi_uu -> moi ky thuat TAT ;  PERF_MODE=toi_uu -> moi ky thuat BAT
call :ensure_ld
if not defined HOSTIP set "HOSTIP=127.0.0.1"
set /p HOSTIP="IP backend nhung vao APK [%HOSTIP%] (dien thoai that qua USB: 127.0.0.1): "
if not exist "%~dp0apk" mkdir "%~dp0apk"
call flutter build apk --profile --dart-define=API_HOST=%HOSTIP% --dart-define=PERF_MODE=chua_toi_uu || goto done
copy /y build\app\outputs\flutter-apk\app-profile.apk "%~dp0apk\app_chua_toi_uu.apk" >nul
call flutter build apk --profile --dart-define=API_HOST=%HOSTIP% --dart-define=PERF_MODE=toi_uu || goto done
copy /y build\app\outputs\flutter-apk\app-profile.apk "%~dp0apk\app_toi_uu.apk" >nul
echo Xong: %~dp0apk\app_chua_toi_uu.apk va %~dp0apk\app_toi_uu.apk
echo Cai: adb -s ^<may^> install -r apk\app_toi_uu.apk   (2 ban cung ten goi -> moi may/gia lap cai 1 ban)
goto done

:policy
call :ensure_ld || goto done
call flutter test integration_test/media_policy_test.dart -d %DEV% --dart-define=API_HOST=%HOSTIP%
echo Luu y: lenh test da thay app tren may bang ban test - chon 3 de cai lai app truoc khi do.
goto done

:realbench_build
call :ensure_ld || goto done
echo Build APK profile (CHUA va DA toi uu nam chung 1 APK, tool tu bat/tat cong tac cho tung luot)...
call flutter pub get
call flutter build apk --profile --dart-define=API_HOST=%HOSTIP% || goto done
"%ADB%" -s %DEV% install -r build\app\outputs\flutter-apk\app-profile.apk || goto done
"%ADB%" -s %DEV% reverse tcp:8080 tcp:8080 >nul 2>nul
echo Neu app chua dang nhap: mo app tren may, dang nhap tai khoan CHU TRO 1 lan, roi bam phim bat ky.
pause
:realbench
call :ensure_ld || goto done
set "ONLY="
set /p ONLY="Loai du lieu (dashboard,service,users,cards - Enter = ca 4): "
if not defined ONLY set "ONLY=dashboard,service,users,cards"
set "REPS=1"
set /p REPS="So lan lap 1-3 (Enter = 1, nhanh nhat): "
echo Dang do NHANH (~6-8 phut voi 1 lan lap). Khong cham vao may...
powershell -NoProfile -ExecutionPolicy Bypass -File tools\real_bench.ps1 -Quick -Device %DEV% -Screens %ONLY% -Reps %REPS%
start "" "%~dp0fonend\Fonend_Boarding_House_Management_Flutter\tools\bench_out\LICH_SU.md"
goto done

:devtools
"%ADB%" devices
call :find_device
if not defined DEV (
  echo [LOI] Khong thay thiet bi.
  goto done
)
"%ADB%" -s %DEV% reverse tcp:8080 tcp:8080
echo Khi app chay xong, bam phim  v  trong cua so nay de mo Flutter DevTools tren trinh duyet.
echo Xem huong dan chup bieu do: fonend\Fonend_Boarding_House_Management_Flutter\HUONG_DAN_DEVTOOLS.md
call flutter run --profile -d %DEV% --dart-define=API_HOST=127.0.0.1
goto done

:clean
call flutter clean
call flutter pub get
goto menu

:done
echo.
pause
goto menu
