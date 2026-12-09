@echo off
setlocal DisableDelayedExpansion

set "french="
if "%LC_ALL:~0,2%"=="fr" set "french=1"
if "%LC_MESSAGES:~0,2%"=="fr" set "french=1"
if "%LANG:~0,2%"=="fr" set "french=1"
if "%LANGUAGE:~0,2%"=="fr" set "french=1"

if "%~1"=="-h" goto help
if "%~1"=="--help" goto help
if "%~1"=="" goto badArguments
if not "%~2"=="" goto badArguments

for %%I in ("%~dp0..") do set "source=%%~fsI"
for %%I in ("%~1\.") do set "destination=%%~fsI"
for %%I in ("%destination%\..") do set "parent=%%~fsI"
if /i "%destination%"=="%parent%" goto root
if "%destination:~0,2%"=="\\" (
    for /f "tokens=1,2,* delims=\" %%A in ("%destination%") do if "%%C"=="" goto root
)

rem Check both directions because /MIR removes extra files from the destination.
set "candidate=%destination%"
set "other=%source%"
call :checkOverlap
if errorlevel 2 goto linkedFolder
if errorlevel 1 goto overlap
set "candidate=%source%"
set "other=%destination%"
call :checkOverlap
if errorlevel 2 goto linkedFolder
if errorlevel 1 goto overlap

rem /XJ excludes source links. /MIR can still purge through existing destination links.
if exist "%destination%\" (
    dir /s /a:l "%destination%\*" 2>nul | findstr /i /c:"<JUNCTION>" /c:"<SYMLINKD>" /c:"<SYMLINK>" >nul
    if not errorlevel 1 goto linkedDestination
)
robocopy "%source%" "%destination%" /MIR /XD .git bin __pycache__ /XF *.pyc /XJ /R:2 /W:2
set "result=%ERRORLEVEL%"
if %result% GEQ 8 (
    if defined french (
        echo Echec de la copie. Code robocopy %result%. 1>&2
    ) else (
        echo Mirror failed. Robocopy exit code %result%. 1>&2
    )
    exit /b %result%
)
if defined french (
    echo Copie miroir achevee. Code robocopy %result%.
) else (
    echo Mirror complete. Robocopy exit code %result%.
)
exit /b 0

:checkOverlap
if /i "%candidate%"=="%other%" exit /b 1
rem Junctions and symlinks can hide an overlapping directory or a root.
for %%I in ("%candidate%") do set "attributes=%%~aI"
if "%attributes:~8,1%"=="l" (
    fsutil reparsepoint query "%candidate%" 2>nul | findstr /i /r /c:"0xa000000[3c]$" >nul
    if not errorlevel 1 exit /b 2
)
for %%I in ("%candidate%\..") do set "parent=%%~fsI"
if /i "%candidate%"=="%parent%" exit /b 0
set "candidate=%parent%"
goto checkOverlap

:root
if defined french (
    echo Choisissez un sous-dossier du lecteur ou du partage. 1>&2
) else (
    echo Choose a folder below the drive or share root. 1>&2
)
exit /b 2

:overlap
if defined french (
    echo Choisissez un dossier distinct du projet et de son arborescence. 1>&2
) else (
    echo Choose a destination outside the repository and its parent folders. 1>&2
)
exit /b 2

:linkedFolder
if defined french (
    echo Indiquez le chemin direct, sans jonction ni lien symbolique. 1>&2
) else (
    echo Use the direct folder path without junctions or symbolic links. 1>&2
)
exit /b 2

:linkedDestination
if defined french (
    echo Choisissez une destination sans jonctions ni liens symboliques. 1>&2
) else (
    echo Choose a destination that contains no junctions or symbolic links. 1>&2
)
exit /b 2

:badArguments
call :help 1>&2
exit /b 2

:help
if defined french (
    echo Utilisation : publish-to-share.cmd ^<dossier-de-destination^>
) else (
    echo Usage: publish-to-share.cmd ^<destination-folder^>
)
exit /b 0
