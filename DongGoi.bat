@echo off
chcp 65001 >nul
cd /d "%~dp0"
rem Gom ban da build thanh bo cai mot file. Chay Build.bat truoc.
rem Tao hai file giong nhau: MousePals-Setup.exe de chia se, DogCat-Setup.exe cho nut Cap nhat cua ban cu ten DogCat. Phat hanh phai dang ca hai.
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
for %%f in (MousePals.exe MousePalsCanh.exe MousePals.exe.config assets\app.ico LICENSE HUONG_DAN.md) do if not exist "%%f" (echo THIEU %%f & exit /b 1)
if not exist PhatHanh mkdir PhatHanh
call :gom PhatHanh\MousePals-Setup.exe MOI || exit /b 1
call :gom PhatHanh\DogCat-Setup.exe CAU || exit /b 1
exit /b 0

:gom
if exist "%~1" del "%~1"
"%FW%\csc.exe" /nologo /utf8output /codepage:65001 /optimize+ /target:winexe /platform:x64 /define:%2 /win32manifest:src\app.manifest /win32icon:assets\app.ico "/out:%~1" /resource:MousePals.exe,MousePals.exe /resource:MousePalsCanh.exe,MousePalsCanh.exe /resource:MousePals.exe.config,MousePals.exe.config /resource:assets\app.ico,assets/app.ico /resource:HUONG_DAN.md,HUONG_DAN.md /resource:LICENSE,LICENSE.txt /resource:setup\caidat.xaml,caidat.xaml /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:System.Xaml.dll setup\CaiDat.cs
if errorlevel 1 (echo DONG GOI HONG & exit /b 1)
echo Da tao %~1
exit /b 0
