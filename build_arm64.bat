@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo Error: csc.exe not found at %CSC%
    exit /b 1
)
set ICON_ARG=
if exist "%~dp0assets\app.ico" set ICON_ARG=/win32icon:"%~dp0assets\app.ico"
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu %ICON_ARG% /out:"%~dp0CursorFlow-arm64.exe" "%~dp0src\Native.cs" "%~dp0src\Settings.cs" "%~dp0src\CursorRenderer.cs" "%~dp0src\OverlayEngine.cs" "%~dp0src\ModernControls.cs" "%~dp0src\ColorPickerPopup.cs" "%~dp0src\SettingsForm.cs" "%~dp0src\Program.cs" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll
if errorlevel 1 (
    echo Build failed!
    exit /b 1
)
echo Build succeeded: %~dp0CursorFlow-arm64.exe
