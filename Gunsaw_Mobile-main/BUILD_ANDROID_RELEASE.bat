@echo off
setlocal
cd /d "%~dp0"
set "UNITY=C:\Program Files\Unity\Hub\Editor\2021.1.23f1\Editor\Unity.exe"
if not exist "%UNITY%" (
  echo [HG Gunsaw] Unity 2021.1.23f1 not found:
  echo %UNITY%
  pause
  exit /b 2
)
if not exist "BuildLogs" mkdir "BuildLogs"
echo [HG Gunsaw] Building Android ARM64 + ARMv7 APKs...
"%UNITY%" -batchmode -buildTarget Android -projectPath "%CD%" -executeMethod HGSoft.GunsawMobile.Editor.GunsawMobileBuild.BuildAndroidAllArchBatch -logFile "%CD%\BuildLogs\android-release.log"
set ERR=%ERRORLEVEL%
if not "%ERR%"=="0" (
  echo.
  echo [HG Gunsaw] BUILD FAILED. See BuildLogs\android-release.log
  type "BuildLogs\android-release.log" | findstr /I /C:"error" /C:"exception" /C:"failed"
  pause
  exit /b %ERR%
)
echo.
echo [HG Gunsaw] BUILD COMPLETE:
echo Builds\Android\GunsawMobile-ARM64-v3.1.4.apk
echo Builds\Android\GunsawMobile-ARMv7-v3.1.4.apk
explorer "%CD%\Builds\Android"
pause
