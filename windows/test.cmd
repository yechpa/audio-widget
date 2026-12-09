@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0" || exit /b 1

if not exist "bin\" mkdir "bin"
if not exist "bin\" (
    popd
    exit /b 1
)

set "sources="
dir /b /s /a-d "src\*.cs" >nul 2>&1
if not errorlevel 1 set "sources=/recurse:src\*.cs"

"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /langversion:5 /codepage:65001 /utf8output /target:exe /main:Tests /out:bin\Tests.exe %sources% tests\Tests.cs
if not errorlevel 1 "bin\Tests.exe" "%~1"
set "result=%errorlevel%"
popd
exit /b %result%
