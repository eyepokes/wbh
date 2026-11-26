@echo off
rem Runs the unit tests for the time zone, status, catalog and view model logic.
dotnet test "%~dp0tests\Wbh.Tests" -nologo || exit /b 1
