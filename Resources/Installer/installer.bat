REM To use, hit Ctrl + S, then select "Save as type", and click "All files (*.*)". Make sure its name is "installer.bat".
REM If on Discord, hit the download button and run it.

@echo off
setlocal disabledelayedexpansion

cls
title ii's Stupid Menu^^2 Installer
color 0e

:: Same values as UpdateMenu in Modules/Categories/Settings.cs and installer.ps1
set "UPDATER_URL=https://tianjo.cc/goldentrophy/iiMenu.Updater/releases/download/1.0.0/iiMenu.Updater.exe"
set "UPDATER_HASH=3d11ac2d75d6bb783c26a49a445078ce96e6a559f4ec89e40d80e4f05c205a29"

set "FOLDER=%TEMP%\iiMenu.Updater-%RANDOM%%RANDOM%"
set "UPDATER=%FOLDER%\iiMenu.Updater.exe"
set "DOWNLOADED="
set "OFFICIAL="

echo Downloading the installer...
mkdir "%FOLDER%" && curl -fL "%UPDATER_URL%" -o "%UPDATER%" && set "DOWNLOADED=1"
if defined DOWNLOADED certutil -hashfile "%UPDATER%" SHA256 | findstr /i /x "%UPDATER_HASH%" >nul && set "OFFICIAL=1"

if defined OFFICIAL (
    echo Continue in the window that opened.
    start "" /wait "%UPDATER%" && echo Congratulations, you now have the menu! || echo The menu was not installed from this window.
) else (
    color 0c
    if defined DOWNLOADED echo The download is not the official installer, so it was not opened.
    echo Install failed. You can also download the menu from https://tianjo.cc/goldentrophy/iis.Stupid.Menu/releases/latest
)

rmdir /s /q "%FOLDER%" 2>nul
pause
