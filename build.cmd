@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Windows .NET Framework C# compiler not found.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:OtomasyonJavaTest.exe src\JavaTest.cs
if errorlevel 1 (
  echo Build failed.
  pause
  exit /b 1
)
echo Build complete: OtomasyonJavaTest.exe
pause
