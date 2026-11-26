@echo off
rem Pilot Reflex Challenge - Windows surumunu yeniden derler.
rem Cikti: Windows-Surumu\PilotReflexChallenge.exe (tek dosya, .NET kurulumu gerektirmez)

cd /d "%~dp0"

dotnet publish "PilotReflexChallenge\PilotReflexChallenge.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "Windows-Surumu"
if errorlevel 1 (
    echo.
    echo DERLEME BASARISIZ. Yukaridaki hatalari kontrol edin.
    pause
    exit /b 1
)

del /q "Windows-Surumu\*.pdb" 2>nul

echo.
echo Tamamlandi: Windows-Surumu\PilotReflexChallenge.exe
pause
