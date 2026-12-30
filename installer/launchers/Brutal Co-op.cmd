@echo off
setlocal
title Brutal Assault Co-op
cd /d "%~dp0BrutalCoop\bin" || goto missing
if exist "openmohaa.exe" goto ready
:missing
echo BrutalCoop\bin\openmohaa.exe was not found. Run the installer again. 1>&2
pause
exit /b 2
:ready
set "COMMON=+set fs_basepath "%~dp0." +set fs_homepath "%~dp0BrutalCoop\profile-coop" +set cg_adsHrrtm 1 +set g_keepcorpses 1 +set g_maxcorpses 64 +set cg_ragdollMax 96 +set ui_console 1 +bind INS toggleconsole +set sv_gamespy 0"
set "SERVER=+exec coop_mod/server.cfg +set sv_hostname "Brutal Co-op" +set g_brutalCoop 1 +set g_inactivespectate 0 +set g_gametype 2 +set maxentities 2048 +set sv_maxclients 4"
echo.
echo   Medal of Honor - co-op
echo.
echo   1  Host a game
echo   2  Join a friend
echo   3  Main menu only
echo.
choice /c 123 /n /m "Choose: "
if errorlevel 3 goto menu
if errorlevel 2 goto join
set "MISSION=m1l1"
echo.
echo   Allied Assault   m1l1 Arzew, m2l1 Norway, m3l1a Omaha, m4l1 resistance, m5l1a sniper town, m6l1a Siegfried line
echo   Breakthrough     e1l1 Kasserine, e1l3 Bizerte, e2l1 Sicily, e3l1 Monte Cassino, e3l3 Anzio, e3l4 Monte Battaglia
echo   Spearhead        t1l1 Normandy, t2l1 Ardennes, t3l1 Berlin
echo.
set /p "MISSION=Mission (Enter = m1l1): "
set "GAME=2"
if /i "%MISSION:~0,1%"=="t" if /i not "%MISSION%"=="training" set "GAME=1"
"%CD%\openmohaa.exe" +set com_target_game %GAME% %COMMON% %SERVER% +map %MISSION% %*
exit /b
:join
echo.
choice /c 12 /n /m "The game being played: 1 = Allied Assault or Breakthrough, 2 = Spearhead: "
set "GAME=2"
if errorlevel 2 set "GAME=1"
:address
set "ADDRESS="
set /p "ADDRESS=The host's IP address: "
if not defined ADDRESS goto address
"%CD%\openmohaa.exe" +set com_target_game %GAME% %COMMON% +connect %ADDRESS% %*
exit /b
:menu
"%CD%\openmohaa.exe" +set com_target_game 2 %COMMON% %SERVER% %*
