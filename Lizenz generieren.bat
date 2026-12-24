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
set /p EXPIRES="Ablaufdatum (TT.MM.JJJJ) oder LEER fuer unbefristet: "

if "%EXPIRES%"=="" (
    dotnet run --no-build -- --generate-license --hardware-id %HWID% --perpetual
) else (
    dotnet run --no-build -- --generate-license --hardware-id %HWID% --expires %EXPIRES%
)
echo.
pause
