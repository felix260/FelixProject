@echo off
setlocal
cd /d "%~dp0"

where npm >nul 2>nul
if errorlevel 1 goto npm_missing

if not exist ".\frontend\admin\node_modules\vite\bin\vite.js" (
    echo Installing admin frontend dependencies...
    call npm ci --prefix ".\frontend\admin"
    if errorlevel 1 goto failed
)

echo Building Felix admin frontend...
echo.
call npm --prefix ".\frontend\admin" run build
if errorlevel 1 goto failed

echo.
echo Frontend publish succeeded. Output folder: %~dp0frontend\admin\dist
start "" explorer "%~dp0frontend\admin\dist"
goto done

:npm_missing
echo npm was not found. Install Node.js 22 LTS, restart the terminal, and try again.
goto done

:failed
echo.
echo Frontend publish failed. Review the error above.

:done
echo.
pause
endlocal
