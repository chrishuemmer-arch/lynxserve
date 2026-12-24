@echo off
title LynxServe Lizenz-Generator
cd /d "%~dp0"

echo ============================================
echo   LynxServe Lizenz-Generator
echo ============================================
echo.
echo Der Kunde sendet dir seine Hardware-ID.
echo Diese .bat generiert dafuer einen Lizenzschluessel.
echo.

if "%~1"=="" (
    set /p HWID="Hardware-ID eingeben: "
) else (
    set HWID=%~1
)

if "%HWID%"=="" (
    echo.
    echo Keine Hardware-ID angegeben.
    pause
    exit /b 1
)

echo.
echo Generiere Lizenz fuer Hardware-ID: %HWID%
echo.
dotnet run --no-build -- --generate-license --hardware-id %HWID%
echo.
pause
