@echo off
setlocal
cd /d "%~dp0"
set "TEMP=%~dp0.build_env\temp"
set "TMP=%~dp0.build_env\temp"
set "DOTNET_CLI_HOME=%~dp0.build_env\dotnet_home"
set "APPDATA=%~dp0.build_env\appdata"
set "LOCALAPPDATA=%~dp0.build_env\localappdata"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
if "%~1"=="" (
    start "" "%~dp0MemoCounter.exe"
) else (
    "%~dp0MemoCounter.exe" %*
)
