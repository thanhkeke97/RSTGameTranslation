@echo off
setlocal
SET APP_NAME=RSTGameTranslation
SET APP_VERSION=6.3
SET FNAME=%APP_NAME%_v%APP_VERSION%.zip

node update-version.js %APP_VERSION%
if errorlevel 1 exit /b 1

if exist %APP_NAME%_v*.zip del /Q %APP_NAME%_v*.zip >nul
if errorlevel 1 exit /b 1
if exist tempbuild rmdir /S /Q tempbuild
if errorlevel 1 exit /b 1
if exist app\win-x64\publish rmdir /S /Q app\win-x64\publish
if errorlevel 1 exit /b 1

dotnet clean RST.sln --configuration Release
if errorlevel 1 exit /b 1
rem PublishSingleFile=true was removed. With single-file mode, managed
rem NuGet wrappers like Microsoft.ML.OnnxRuntime.dll get bundled into rst.exe
rem (190 MB) and some native loader paths become unreliable, causing crashes
rem on first launch with `tts_service=Supertonic`. Self-contained multi-file
rem publish (the default) keeps every DLL next to rst.exe, matching the layout
rem that we already know works (`app\rst.exe` from a regular `dotnet build`).
dotnet publish .\RST.csproj -c Release -r win-x64 --self-contained true
if errorlevel 1 exit /b 1

mkdir tempbuild
if errorlevel 1 exit /b 1
robocopy app\win-x64\publish tempbuild /E /NFL /NDL >nul
rem Robocopy exit codes 0-7 are successful; 8 and above are failures.
if errorlevel 8 exit /b 1
copy /Y README.md tempbuild\README.md >nul
if errorlevel 1 exit /b 1

rem Never inherit audio models or FunASR files from publish output.
if exist tempbuild\AudioModel rmdir /S /Q tempbuild\AudioModel
if errorlevel 1 exit /b 1
if exist tempbuild\FunASR rmdir /S /Q tempbuild\FunASR
if errorlevel 1 exit /b 1
mkdir tempbuild\AudioModel
if errorlevel 1 exit /b 1
mkdir tempbuild\Supertonic
if errorlevel 1 exit /b 1
mkdir tempbuild\Languages
if errorlevel 1 exit /b 1
copy /Y app\OneOcr\* tempbuild\ >nul
if errorlevel 1 exit /b 1
rem oneocr.dll runs on the NuGet-published Microsoft.ML.OnnxRuntime 1.20.1
rem that the Supertonic TTS backend also needs, so app\OneOcr no longer ships its
rem own onnxruntime.dll (an older one used to overwrite it here, and the managed
rem wrapper / native runtime mismatch crashed the app silently on startup).
rem The copies below keep the published runtime in place regardless.
copy /Y app\win-x64\publish\onnxruntime.dll tempbuild\onnxruntime.dll >nul
if errorlevel 1 exit /b 1
copy /Y app\win-x64\publish\onnxruntime_providers_shared.dll tempbuild\onnxruntime_providers_shared.dll >nul
if errorlevel 1 exit /b 1
if exist tempbuild\onnxruntime.lib del /Q tempbuild\onnxruntime.lib >nul
if errorlevel 1 exit /b 1
if exist tempbuild\onnxruntime_providers_shared.lib del /Q tempbuild\onnxruntime_providers_shared.lib >nul
if errorlevel 1 exit /b 1
copy /Y app\AudioModel\ggml-tiny.bin tempbuild\AudioModel\ggml-tiny.bin >nul
if errorlevel 1 exit /b 1
copy /Y app\Languages\* tempbuild\Languages\ >nul
if errorlevel 1 exit /b 1

rem Validate the staging tree before archiving, including nested model dirs.
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $root=Join-Path (Get-Location) 'tempbuild'; $tiny=[System.IO.Path]::GetFullPath(Join-Path $root 'AudioModel\ggml-tiny.bin'); if (-not (Test-Path -LiteralPath $tiny -PathType Leaf)) { exit 1 }; $bad=@(Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object { ($_.Name -like 'ggml-*.bin' -and $_.FullName -ne $tiny) -or ($_.FullName -like '*\AudioModel\*' -and $_.FullName -ne $tiny) }); $fun=@(Get-ChildItem -LiteralPath $root -Recurse -Directory -Filter 'FunASR'); if ($bad.Count -ne 0 -or $fun.Count -ne 0) { exit 1 }"
if errorlevel 1 exit /b 1

7-zip\7z.exe a -r -tzip %FNAME% tempbuild >nul
if errorlevel 1 goto fail
rem Rename the root folder to match the workflow package layout.
7-zip\7z.exe rn %FNAME% tempbuild\ %APP_NAME%\ >nul
if errorlevel 1 goto fail

echo Created %FNAME%
pause
exit /b 0

:fail
if exist %FNAME% del /Q %FNAME% >nul
echo.
echo Release packaging failed; incomplete ZIP was removed. Do not publish it.
pause
exit /b 1
