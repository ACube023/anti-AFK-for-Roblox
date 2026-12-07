@echo off
echo [1/2] Building standalone single-file AntiAFK.exe (.NET 6.0 WPF)...
dotnet publish AntiAFK.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
if errorlevel 1 (
    echo [ERROR] Build failed. Please check .NET SDK installation.
    pause
    exit /b 1
)

echo [2/2] Creating dist\AntiAFK_CSharp_EXE.zip...
powershell -NoProfile -Command "Compress-Archive -Path 'dist\AntiAFK.exe' -DestinationPath 'dist\AntiAFK_CSharp_EXE.zip' -Force"

echo.
echo [DONE] Output files:
echo   - dist\AntiAFK.exe
echo   - dist\AntiAFK_CSharp_EXE.zip
pause
