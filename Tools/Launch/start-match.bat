@echo off
rem Starts a server and two clients on this computer. Usage: start-match.bat [port]
setlocal
set PORT=%1
if "%PORT%"=="" set PORT=7770
start "HeadBall Server" cmd /c "%~dp0start-server.bat" %PORT%
timeout /t 3 /nobreak >nul
call "%~dp0start-client.bat" 127.0.0.1 %PORT%
call "%~dp0start-client.bat" 127.0.0.1 %PORT%
