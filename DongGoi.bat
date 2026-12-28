@echo off
chcp 65001 >nul
cd /d "%~dp0"
rem Gom ban da build thanh mot file cai dat de chia se. Chay Build.bat truoc.
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set RA=PhatHanh\DogCat-Setup.exe
for %%f in (DogCat.exe DogCatCanh.exe DogCat.exe.config assets\app.ico LICENSE HUONG_DAN.md) do if not exist "%%f" (echo THIEU %%f & exit /b 1)
if not exist PhatHanh mkdir PhatHanh
if exist "%RA%" del "%RA%"
"%FW%\csc.exe" /nologo /utf8output /codepage:65001 /optimize+ /target:winexe /platform:x64 /win32manifest:src\app.manifest /win32icon:assets\app.ico "/out:%RA%" /resource:DogCat.exe,DogCat.exe /resource:DogCatCanh.exe,DogCatCanh.exe /resource:DogCat.exe.config,DogCat.exe.config /resource:assets\app.ico,assets/app.ico /resource:HUONG_DAN.md,HUONG_DAN.md /resource:LICENSE,LICENSE.txt /resource:setup\caidat.xaml,caidat.xaml /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:System.Xaml.dll setup\CaiDat.cs
if errorlevel 1 (echo DONG GOI HONG & exit /b 1)
"%WINDIR%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "(Get-FileHash '%RA%' -Algorithm SHA256).Hash"
echo Da tao %RA%
