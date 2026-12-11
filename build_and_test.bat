@echo off
REM FindIt: build and run all tests. Logs go to m3_logs\
cd /d "%~dp0"
if not exist m3_logs mkdir m3_logs
if exist m3_logs\done.txt del /q m3_logs\done.txt
echo Building ...
dotnet build FindIt.slnx -nologo > m3_logs\build.txt 2>&1
echo Testing (takes a few minutes) ...
dotnet test FindIt.slnx -nologo --no-build --logger "console;verbosity=normal" > m3_logs\test.txt 2>&1
echo finished > m3_logs\done.txt
echo.
echo All done. You can close this window.
