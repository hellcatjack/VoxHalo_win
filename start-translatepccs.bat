@echo off
setlocal

set "ROOT=%~dp0"
set "DOTNET=%ROOT%.dotnet\dotnet.exe"
set "PORTABLE_EXE=%ROOT%dist\TranslatePccs-win-x64-portable\TranslatePccs.App.exe"
set "APP_EXE=%ROOT%src\TranslatePccs.App\bin\Debug\net8.0-windows\TranslatePccs.App.exe"
set "SOLUTION=%ROOT%TranslatePccs.sln"

if exist "%PORTABLE_EXE%" (
    start "TranslatePCCS" "%PORTABLE_EXE%"
    exit /b 0
)

if not exist "%DOTNET%" (
    echo Local .NET executable was not found:
    echo   %DOTNET%
    echo.
    echo Install or restore the project-local .NET SDK first.
    pause
    exit /b 1
)

if not exist "%APP_EXE%" (
    echo Application build output was not found. Building now...
    "%DOTNET%" build "%SOLUTION%"
    if errorlevel 1 (
        echo.
        echo Build failed.
        pause
        exit /b 1
    )
)

start "TranslatePCCS" "%APP_EXE%"
exit /b 0
