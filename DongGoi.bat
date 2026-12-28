@echo off
chcp 65001 >nul
cd /d "%~dp0"
rem Gom ban da build thanh file zip de chia se. Chay Build.bat truoc.
set BAN=1.0.0
set RA=PhatHanh\DogCat
set ZIP=PhatHanh\DogCat-%BAN%-win64.zip
for %%f in (DogCat.exe DogCatCanh.exe DogCat.exe.config assets\app.ico LICENSE DOC_TRUOC.txt HUONG_DAN.md) do if not exist "%%f" (echo THIEU %%f & exit /b 1)
if exist "%RA%" rmdir /s /q "%RA%"
if exist "%ZIP%" del "%ZIP%"
mkdir "%RA%\assets" || exit /b 1
copy /y DogCat.exe "%RA%" >nul && copy /y DogCatCanh.exe "%RA%" >nul && copy /y DogCat.exe.config "%RA%" >nul && copy /y assets\app.ico "%RA%\assets" >nul && copy /y LICENSE "%RA%\LICENSE.txt" >nul && copy /y DOC_TRUOC.txt "%RA%" >nul && copy /y HUONG_DAN.md "%RA%" >nul || (echo CHEP HONG & exit /b 1)
"%WINDIR%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "$ErrorActionPreference='Stop'; Compress-Archive -Path '%RA%' -DestinationPath '%ZIP%'; (Get-FileHash '%ZIP%' -Algorithm SHA256).Hash"
if errorlevel 1 (echo NEN HONG & exit /b 1)
rmdir /s /q "%RA%"
echo Da tao %ZIP%
