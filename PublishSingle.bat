@echo off
rem Build Uni2Tag as ONE self-contained exe (no .NET install needed on the target machine).
rem
rem   PublishSingle.bat          -> 64-bit  (publish-single-x64\Uni2Tag.exe)
rem   PublishSingle.bat x86      -> 32-bit  (publish-single-x86\Uni2Tag.exe)  use this for 32-bit Windows 7
rem   PublishSingle.bat x64 nopause   (skip the final "press any key")
rem
rem Needs the .NET SDK on THIS machine (not on the machine that runs the exe).
setlocal
set "ARCH=%~1"
if "%ARCH%"=="" set "ARCH=x64"
if /i not "%ARCH%"=="x64" if /i not "%ARCH%"=="x86" (
    echo Usage: %~nx0 [x64^|x86] [nopause]
    exit /b 1
)

set "OUT=%~dp0publish-single-%ARCH%"
echo.
echo === Publishing Uni2Tag  win-%ARCH%  single file ===
echo Output: %OUT%
echo.

if exist "%OUT%" rmdir /s /q "%OUT%"

dotnet publish "%~dp0Uni2Tag.csproj" -c Release -r win-%ARCH% --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeAllContentForSelfExtract=true ^
    -p:EnableCompressionInSingleFile=true ^
    -o "%OUT%"
if errorlevel 1 (
    echo.
    echo *** PUBLISH FAILED ***
    if /i not "%~2"=="nopause" pause
    exit /b 1
)

rem The pdb is only for debugging; the exe already contains everything else.
if exist "%OUT%\*.pdb" del /q "%OUT%\*.pdb"

echo.
echo === Done ===
dir "%OUT%\Uni2Tag.exe" | find "Uni2Tag.exe"
echo.
echo Copy ONLY Uni2Tag.exe to the target machine.
echo First launch unpacks to a temp folder, so it starts a little slower.
echo Windows 7 needs SP1 plus the updates listed in README.md.
echo.
if /i not "%~2"=="nopause" pause
endlocal
