@echo off
setlocal

set "ROOT=%~dp0"
set "DOTNET=%ROOT%.dotnet\dotnet.exe"
set "PROJECT=%ROOT%src\TranslatePccs.App\TranslatePccs.App.csproj"

if not exist "%DOTNET%" (
    echo Local .NET executable was not found:
    echo   %DOTNET%
    echo.
    echo Install or restore the project-local .NET SDK first.
    pause
    exit /b 1
)

"%DOTNET%" publish "%PROJECT%" /p:PublishProfile=PortableWinX64
if errorlevel 1 (
    echo.
    echo Portable publish failed.
    pause
    exit /b 1
)

echo.
echo Portable app generated:
echo   %ROOT%dist\TranslatePccs-win-x64-portable\TranslatePccs.App.exe
exit /b 0
