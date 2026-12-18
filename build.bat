@echo off
rem Builds Enhanced VR Presence into dist\ (C#, the compiler that ships with Windows' .NET Framework 4, as the poser family).
rem Then `dist\EnhancedVRPresence.exe --selftest build\selftest` checks the file rules without the game.
rem kit\*.cs are COPIES of hand-poser-vr\kit (the family's look, its JSON reader and, since 2026-12-09, the controller buttons); the one copy
rem lives there and is not edited here.
setlocal
set HERE=%~dp0
if not exist "%HERE%dist" mkdir "%HERE%dist"
if not exist "%HERE%build" mkdir "%HERE%build"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /main:Program /win32icon:"%HERE%app\evp.ico" /resource:"%HERE%app\fonts\ChakraPetch-Medium.ttf",ChakraPetch-Medium.ttf /resource:"%HERE%app\fonts\ChakraPetch-Bold.ttf",ChakraPetch-Bold.ttf ^
   /out:"%HERE%dist\EnhancedVRPresence.exe" "%HERE%app\*.cs" "%HERE%kit\*.cs"
if errorlevel 1 (echo APP BUILD FAILED & exit /b 1)
copy /y "%HERE%app\evp.ico" "%HERE%dist\evp.ico" >nul
copy /y "%HERE%app\fonts\ChakraPetch-OFL.txt" "%HERE%dist\ChakraPetch-OFL.txt" >nul
echo BUILD OK: %HERE%dist
