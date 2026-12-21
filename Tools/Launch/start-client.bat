@echo off
rem Starts one client. Without arguments the menu opens; with them it joins right away.
rem Usage: start-client.bat [address] [port]
setlocal
set EXE=%~dp0..\..\Builds\HeadBall\Client\HeadBall.exe
if "%~1"=="" (
  start "" "%EXE%"
) else if "%~2"=="" (
  start "" "%EXE%" -connect %1
) else (
  start "" "%EXE%" -connect %1 -port %2
)
