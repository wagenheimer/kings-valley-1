@echo off
setlocal
cd /d "%~dp0"
set "EXE=src\KingsValley1.Desktop\bin\Debug\net10.0\KingsValley1.Desktop.exe"
if exist "%EXE%" (
    start "" "%EXE%" %*
) else (
    dotnet run --project "src\KingsValley1.Desktop\KingsValley1.Desktop.csproj" -- %*
)
