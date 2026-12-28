@echo off
setlocal
cd /d "%~dp0"
set "DATA=%APPDATA%\StutterSherlock"
set "LOG=%DATA%\build.log"
set "DOTNET=%ProgramW6432%\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=%ProgramFiles%\dotnet\dotnet.exe"
"%DOTNET%" --list-sdks 2>nul | findstr /r /c:"^8\." /c:"^9\." /c:"^10\." >nul
if not errorlevel 1 goto build
echo .NET SDK indiriliyor ve kuruluyor...
winget install --id Microsoft.DotNet.SDK.8 -e --silent --accept-source-agreements --accept-package-agreements > "%LOG%" 2>&1
if errorlevel 1 exit /b 1
set "DOTNET=%ProgramW6432%\dotnet\dotnet.exe"
:build
echo Paketler indiriliyor ve program hazirlaniyor (birkac dakika)...
"%DOTNET%" publish StutterSherlock.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "%DATA%\publish" >> "%LOG%" 2>&1
if errorlevel 1 exit /b 1
copy /y "%DATA%\publish\StutterSherlock.exe" "%DATA%\Stutter Sherlock.exe" >> "%LOG%" 2>&1
if errorlevel 1 exit /b 1
rmdir /s /q "%DATA%\publish"
exit /b 0
