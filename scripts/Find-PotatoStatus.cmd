@echo off
rem ---------------------------------------------------------------------------
rem Find the newest BSI Potato status file and analyse it.
rem
rem That file is the only in-game evidence this project has: it says whether the
rem post-process pass actually rendered a frame on the identified game surface
rem (processedFrames), with Smoothness alongside it. Nothing here changes the
rem player or the game; it only reads a small JSON file the app already writes.
rem
rem Keep the analyser script in this same folder, then run this after playing for
rem about 30 seconds with Smoothness above 0.
rem ---------------------------------------------------------------------------
setlocal enabledelayedexpansion

set "FILEDIR=%LOCALAPPDATA%\BSICustomizer\Shaders"
echo Looking in: %FILEDIR%
echo.

if not exist "%FILEDIR%" (
    echo NO FOLDER: %FILEDIR%
    echo.
    echo That means the Shaders page never ran in this profile yet. Open the
    echo player once, open the Shaders tab, then run this again.
    goto :end
)

set "NEWEST="
for /f "delims=" %%F in ('dir /b /o-d "%FILEDIR%\*.json.token" 2^>nul') do (
    if not defined NEWEST set "NEWEST=%%F"
)

if not defined NEWEST (
    echo NO TOKEN FILE: nothing matching *.json.token in that folder.
    echo.
    echo The file appears about a second after the Shaders page is first shown.
    echo Open the Shaders tab in the player, wait a moment, and run this again.
    goto :end
)

echo Newest status file: %NEWEST%
echo.
echo ------- what it says -------
type "%FILEDIR%\%NEWEST%"
echo.
echo ----------------------------
echo.

where py >nul 2>nul
if errorlevel 1 (
    where python >nul 2>nul
    if errorlevel 1 (
        echo Python is not installed, so the summary cannot be printed.
        echo Install Python 3 from python.org ^(no extra packages needed^),
        echo then run this file again. The JSON above is already the evidence.
        goto :end
    )
    set "PY=python"
) else (
    set "PY=py"
)

if not exist "%~dp0Analyze-PotatoStatus.py" (
    echo Analyze-PotatoStatus.py is not next to this file. Download it from
    echo the repository ^(scripts/Analyze-PotatoStatus.py^) and put it here.
    goto :end
)

%PY% "%~dp0Analyze-PotatoStatus.py" --token "%FILEDIR%\%NEWEST%"

:end
echo.
pause
endlocal
