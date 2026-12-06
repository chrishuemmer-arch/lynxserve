@echo off
title LynxServe
cd /d "%~dp0"
echo LynxServe wird gestartet...
echo.
echo Lokal:  http://localhost:5710
echo WLAN:   http://^<Server-IP^>:5710
echo.
echo Der Port steht in den Einstellungen (Admin -^> Einstellungen -^> Server).
echo.
dotnet run
pause
