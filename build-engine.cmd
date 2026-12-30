@echo off
rem Builds the engine (64-bit Windows) and puts it into installer\bin.
rem Needs Visual Studio 2022 Build Tools with C++ and CMake, and winflexbison 2.5 or newer:
rem set WINFLEXBISON to the folder that holds win_flex.exe and win_bison.exe, or have it on PATH.
setlocal
cd /d "%~dp0" || exit /b 2
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" echo Visual Studio 2022 Build Tools were not found.& exit /b 2
for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VS=%%i"
if not defined VS echo The C++ build tools were not found.& exit /b 2
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 2
set "PATH=%VS%\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin;%VS%\Common7\IDE\CommonExtensions\Microsoft\CMake\Ninja;%PATH%"
if defined WINFLEXBISON set "PATH=%WINFLEXBISON%;%PATH%"
where win_bison >nul 2>nul || (echo win_bison.exe was not found. Set WINFLEXBISON.& exit /b 2)
for /f "delims=" %%i in ('where win_bison') do set "BISON=%%i"
for /f "delims=" %%i in ('where win_flex') do set "FLEX=%%i"
cmake -S engine -B build\engine -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_INTERPROCEDURAL_OPTIMIZATION=OFF -DBUILD_GAME_QVMS=OFF -DBUILD_TESTING=OFF -DUSE_HTTP=OFF "-DCMAKE_INSTALL_PREFIX=%CD%\build\installed" "-DBISON_EXECUTABLE=%BISON%" "-DFLEX_EXECUTABLE=%FLEX%" || exit /b 3
cmake --build build\engine --clean-first --parallel || exit /b 4
cmake --install build\engine || exit /b 5
if not exist installer\bin mkdir installer\bin
for %%f in (openmohaa.exe omohaaded.exe game.dll cgame.dll renderer_opengl1.dll) do copy /y "build\installed\bin\%%f" installer\bin\ >nul || exit /b 6
copy /y engine\code\thirdparty\libs\win64\SDL2.dll installer\bin\ >nul || exit /b 6
copy /y installer\runtime\OpenAL64.dll installer\bin\ >nul || exit /b 6
echo Done: installer\bin
