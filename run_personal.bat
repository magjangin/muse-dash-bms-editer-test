@echo off
chcp 65001 >nul
set "EXE=%~dp0publish\personal\muse dash 1 bms editer 1.exe"
if not exist "%EXE%" (
    echo [1번 개인용] exe가 없습니다. 먼저 빌드를 진행합니다...
    call "%~dp0build_personal.bat"
    if errorlevel 1 exit /b 1
)
if not exist "%EXE%" exit /b 1
start "" "%EXE%" %*
