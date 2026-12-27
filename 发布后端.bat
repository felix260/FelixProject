@echo off
setlocal
cd /d "%~dp0"
echo Publishing Felix API for Alibaba Cloud Linux x86_64...
echo.
dotnet publish ".\backend\Felix.Api.csproj" -c Release -r linux-x64 --self-contained true -o ".\publish\api"
if errorlevel 1 goto failed

echo.
echo Publish succeeded. Output folder: %~dp0publish\api
start "" explorer "%~dp0publish\api"
goto done

:failed
echo.
echo Publish failed. Review the error above.

:done
echo.
pause
endlocal
