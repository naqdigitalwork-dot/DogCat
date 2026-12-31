@echo off
chcp 65001 >nul
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set CSC=%FW%\csc.exe
rem Dang chay thi bao thoat truoc, neu khong Windows khoa file exe.
if exist MousePals.exe "%WINDIR%\System32\tasklist.exe" /fi "imagename eq MousePals.exe" | "%WINDIR%\System32\find.exe" /i "MousePals.exe" >nul && (start "" MousePals.exe --thoat & "%WINDIR%\System32\ping.exe" -n 4 127.0.0.1 >nul)
"%CSC%" /nologo /utf8output /codepage:65001 /optimize+ /target:winexe /platform:x64 /out:MousePalsCanh.exe src\Canh.cs
if errorlevel 1 (echo BUILD HONG & exit /b 1)
"%CSC%" /nologo /utf8output /codepage:65001 /optimize+ /unsafe /target:winexe /platform:x64 /win32manifest:src\app.manifest /win32icon:assets\app.ico /out:MousePals.exe /resource:src\ui.xaml,ui.xaml /resource:src\tray.xaml,tray.xaml /resource:TiengThu\gau1.wav,gau1.wav /resource:TiengThu\gau2.wav,gau2.wav /resource:TiengThu\gau3.wav,gau3.wav /resource:TiengThu\gau4.wav,gau4.wav /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:System.Xaml.dll /r:System.Web.Extensions.dll src\Program.cs src\MainWindow.cs src\TrayMenu.cs src\CatView.cs src\Overlay.cs src\Layered.cs src\Input.cs src\Sound.cs src\SystemCursor.cs src\Settings.cs src\Update.cs src\Actor.cs src\Fx.cs src\CatRenderer.cs src\Surface.cs src\Rig.cs src\Native.cs
if errorlevel 1 (echo BUILD HONG & exit /b 1)
echo Da build MousePals.exe va MousePalsCanh.exe
