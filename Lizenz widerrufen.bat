@echo off
title LynxServe Lizenz widerrufen
cd /d "%~dp0"

echo ============================================
echo   LynxServe Lizenz widerrufen
echo ============================================
echo.
echo Der Lizenzschluessel wird auf die Sperrliste
echo gesetzt. Wirkt erst nach naechstem Update.
echo.

if "%~1"=="" (
    set /p KEY="Lizenzschluessel eingeben (LXS-...): "
) else (
    set KEY=%~1
)

if "%KEY%"=="" (
    echo.
    echo Kein Lizenzschluessel angegeben.
    pause
    exit /b 1
)

echo.
dotnet run --no-build -- --revoke-license --key %KEY%
echo.
pause
