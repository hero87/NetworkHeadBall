@echo off
rem Builds the server and the client into Builds\HeadBall. Close the project in the Unity editor first.
setlocal
if "%UNITY%"=="" set UNITY=C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe
set ROOT=%~dp0..\..
if not exist "%ROOT%\Logs" mkdir "%ROOT%\Logs"
"%UNITY%" -batchmode -nographics -quit -projectPath "%ROOT%" -executeMethod HeadBall.Editor.BuildScript.BuildAll -logFile "%ROOT%\Logs\build.log"
if errorlevel 1 (echo Build FAILED, see Logs\build.log & exit /b 1)
echo Build finished: Builds\HeadBall
