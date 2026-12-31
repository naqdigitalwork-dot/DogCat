@echo off
chcp 65001 >nul
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /utf8output /codepage:65001 /optimize+ /unsafe /platform:x64 /win32manifest:src\app.manifest /out:ThuNghiem.exe /resource:TiengThu\gau1.wav,gau1.wav /resource:TiengThu\gau2.wav,gau2.wav /resource:TiengThu\gau3.wav,gau3.wav /resource:TiengThu\gau4.wav,gau4.wav /r:System.Web.Extensions.dll tools\ThuNghiem.cs src\Overlay.cs src\Layered.cs src\Input.cs src\Sound.cs src\SystemCursor.cs src\Settings.cs src\Update.cs src\Actor.cs src\Fx.cs src\CatRenderer.cs src\Surface.cs src\Rig.cs src\Native.cs
if errorlevel 1 (echo BUILD HONG & exit /b 1)
if "%1"=="build" exit /b 0
for %%t in (hanhvi ve tieng dochoi capnhat contro manhinh quay) do (ThuNghiem.exe %%t & echo.)
ThuNghiem.exe quay cho
