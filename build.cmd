@echo off
rem Builds the release executable. Needs only the .NET SDK command line (no IDE).
dotnet build "%~dp0src\Wbh.App" -c Release -nologo -v minimal || exit /b 1
echo.
echo Built: %~dp0src\Wbh.App\bin\Release\net48\wbh.exe
