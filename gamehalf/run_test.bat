@echo off
rem run_test.bat -- builds the shared game half's number checks and the pretend game (no game, no app needed), runs the checks.
rem Then:  python ..\tools\half_test.py <work folder> [--app]   runs the half against the pretend game.
setlocal
set HERE=%~dp0
set OUT=%HERE%..\build\gamehalf
if not exist "%OUT%" mkdir "%OUT%"
if exist "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul 2>&1
if exist "D:\VSBuildTools\VC\Auxiliary\Build\vcvars64.bat" call "D:\VSBuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul 2>&1
where cl >nul 2>&1
if errorlevel 1 goto gnu
cl /nologo /EHsc /W3 /std:c++17 /Fo"%OUT%\\" /Fe"%OUT%\evp_half_test.exe" "%HERE%evp_half_test.cpp"
if errorlevel 1 exit /b 1
cl /nologo /EHsc /W3 /std:c++17 /Fo"%OUT%\\" /Fe"%OUT%\pretend_game.exe" "%HERE%pretend_game.cpp"
if errorlevel 1 exit /b 1
cl /nologo /EHsc /W3 /std:c++17 /Fo"%OUT%\\" /Fe"%OUT%\evp_half_shot_test.exe" "%HERE%evp_half_shot_test.cpp"
if errorlevel 1 exit /b 1
cl /nologo /EHsc /W3 /std:c++17 /Fo"%OUT%\\" /Fe"%OUT%\evp_half_body_test.exe" "%HERE%evp_half_body_test.cpp"
if errorlevel 1 exit /b 1
cl /nologo /EHsc /W3 /std:c++17 /Fo"%OUT%\\" /Fe"%OUT%\evp_half_spheres_test.exe" "%HERE%evp_half_spheres_test.cpp"
if errorlevel 1 exit /b 1
rem compile-only: the half where Windows' macros near, far and small are there (a plugin)
cl /nologo /EHsc /W3 /std:c++17 /Zs "%HERE%evp_half_macro_test.cpp"
if errorlevel 1 exit /b 1
goto run
:gnu
g++ -std=c++17 -O1 -Wall -static -o "%OUT%\evp_half_test.exe" "%HERE%evp_half_test.cpp"
if errorlevel 1 exit /b 1
g++ -std=c++17 -O1 -Wall -static -o "%OUT%\pretend_game.exe" "%HERE%pretend_game.cpp"
if errorlevel 1 exit /b 1
g++ -std=c++17 -O1 -Wall -static -o "%OUT%\evp_half_shot_test.exe" "%HERE%evp_half_shot_test.cpp"
if errorlevel 1 exit /b 1
g++ -std=c++17 -O1 -Wall -static -o "%OUT%\evp_half_body_test.exe" "%HERE%evp_half_body_test.cpp"
if errorlevel 1 exit /b 1
g++ -std=c++17 -O1 -Wall -static -o "%OUT%\evp_half_spheres_test.exe" "%HERE%evp_half_spheres_test.cpp"
if errorlevel 1 exit /b 1
rem compile-only: the half where Windows' macros near, far and small are there (a plugin)
g++ -std=c++17 -fsyntax-only -Wall "%HERE%evp_half_macro_test.cpp"
if errorlevel 1 exit /b 1
:run
"%OUT%\evp_half_test.exe"
if errorlevel 1 exit /b 1
"%OUT%\evp_half_shot_test.exe"
if errorlevel 1 exit /b 1
"%OUT%\evp_half_body_test.exe"
if errorlevel 1 exit /b 1
"%OUT%\evp_half_spheres_test.exe"
