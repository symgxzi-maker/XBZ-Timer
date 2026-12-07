@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
  echo.
  echo  .NET SDK not found. Install it first:  winget install Microsoft.DotNet.SDK.10
  echo  ^(or download from https://dotnet.microsoft.com/download^)
  echo.
  pause
  exit /b 1
)

echo Building XBZ-Timer.exe ...
dotnet publish XBZ-Timer.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false ^
  -o dist
if errorlevel 1 (
  echo.
  echo  Build failed - see messages above.
  pause
  exit /b 1
)

echo.
echo Done:  %~dp0dist\XBZ-Timer.exe
pause
