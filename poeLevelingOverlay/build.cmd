@echo off
rem Builds PoeLevelingOverlay.exe with the C# compiler that ships with Windows (.NET Framework 4).
rem Nothing needs to be installed. guide.txt is embedded into the exe.
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

"%CSC%" /nologo /target:winexe /optimize+ /warnaserror- ^
  /out:"%~dp0PoeLevelingOverlay.exe" ^
  /resource:"%~dp0guide.txt",guide.txt ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  "%~dp0src\*.cs"
if errorlevel 1 exit /b 1
echo Built %~dp0PoeLevelingOverlay.exe
