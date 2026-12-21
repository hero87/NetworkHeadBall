@echo off
rem Starts the dedicated server in this window. Usage: start-server.bat [port]
setlocal
set PORT=%1
if "%PORT%"=="" set PORT=7770
title HeadBall Server %PORT%
"%~dp0..\..\Builds\HeadBall\Server\HeadBallServer.exe" -batchmode -nographics -port %PORT% -matchlog -logFile -
