@echo off
rem Builds "Quadrillion Carrots Patcher.exe" from qc-price-app.cs using the
rem C# compiler that ships with every Windows 10/11 machine - no installs.
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo ERROR: no .NET Framework C# compiler found on this machine.
    pause
    exit /b 1
)
set "ICON=/win32icon:"carrot.ico""
set "RES=/resource:"carrot.ico",carrot.ico"
if not exist "carrot.ico" (
    set "ICON="
    set "RES="
    echo WARNING: carrot.ico not found - building without the carrot icon.
)
"%CSC%" /nologo /target:winexe %ICON% %RES% /out:"Quadrillion Carrots Patcher.exe" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll qc-price-app.cs
if errorlevel 1 (
    echo.
    echo Build FAILED - see the messages above.
) else (
    echo.
    echo Build OK - double-click "Quadrillion Carrots Patcher.exe"
)
pause
