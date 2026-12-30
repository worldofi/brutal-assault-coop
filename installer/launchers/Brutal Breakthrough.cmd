@echo off
setlocal
cd /d "%~dp0BrutalCoop\bin" || goto missing
if exist "openmohaa.exe" goto ready
:missing
echo BrutalCoop\bin\openmohaa.exe was not found. Run the installer again. 1>&2
pause
exit /b 2
:ready
"%CD%\openmohaa.exe" +set com_target_game 2 +set fs_basepath "%~dp0." +set fs_homepath "%~dp0BrutalCoop\profile" +set cg_adsHrrtm 1 +set g_keepcorpses 1 +set g_maxcorpses 64 +set cg_ragdollMax 96 +set ui_console 1 +bind INS toggleconsole %*
