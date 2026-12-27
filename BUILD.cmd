@echo off
setlocal
cd /d "%~dp0"
set "DOTNET=dotnet"
if exist "%ProgramFiles%\dotnet\dotnet.exe" set "DOTNET=%ProgramFiles%\dotnet\dotnet.exe"

"%DOTNET%" --list-sdks 2>nul | findstr /r /c:"^8\." /c:"^9\." /c:"^10\." >nul
if not errorlevel 1 goto build

echo .NET SDK bulunamadi, kuruluyor...
winget install --id Microsoft.DotNet.SDK.8 -e --accept-source-agreements --accept-package-agreements
if errorlevel 1 goto fail
set "DOTNET=%ProgramFiles%\dotnet\dotnet.exe"

:build
echo Stutter Sherlock derleniyor...
"%DOTNET%" publish StutterSherlock.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
if errorlevel 1 goto fail

copy /y "publish\StutterSherlock.exe" "Stutter Sherlock.exe" >nul
if errorlevel 1 goto fail
echo Hazir: "%~dp0Stutter Sherlock.exe"
start "" "%~dp0Stutter Sherlock.exe"
pause
exit /b 0

:fail
echo HATA: Yukaridaki ciktiyi kopyalayip gonder.
pause
exit /b 1
