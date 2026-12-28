@echo off
setlocal
cd /d "%~dp0"
set "out=%~f1"
if not defined out exit /b 2
if not exist "%out%" mkdir "%out%"
if /i "%VSCMD_ARG_TGT_ARCH%"=="x64" goto compile
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
if not defined vs exit /b 3
call "%vs%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
:compile
cd /d "%~dp0"
rc /nologo /fo "%out%\guide.res" guide.rc || exit /b 1
cl /nologo /utf-8 /EHsc /std:c++17 /O1 /Gy /Gw /GL /MT /Fo"%out%\guide.obj" guide.cpp "%out%\guide.res" user32.lib gdi32.lib shell32.lib dwmapi.lib ole32.lib uuid.lib mfplay.lib d2d1.lib dwrite.lib /Fe:"%out%\CuewayGuide.exe" /link /LTCG /OPT:REF /OPT:ICF /subsystem:windows
exit /b %errorlevel%
