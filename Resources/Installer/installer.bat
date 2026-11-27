REM To use, hit Ctrl + S, then select "Save as type", and click "All files (*.*)". Make sure its name is "installer.bat".
REM If on Discord, hit the download button and run it.

@echo off
setlocal enabledelayedexpansion
chcp ANSI >nul

cls
title ii's Stupid Menu^^2 Installer // [#---------] Getting directory
color 0e

set "RELEASE_API=https://tianjo.cc/api/v1/repos/goldentrophy/iis.Stupid.Menu/releases/latest"
set "CONFIG_URL=https://tianjo.cc/goldentrophy/iis.Stupid.Menu/raw/branch/master/Resources/Git/BepInEx.cfg"
set "BEPINEX_URL=https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip"
set "PLUGIN_NAME=iis_Stupid_Menu.dll"

:: Thanks to tdcvoid for telling me the new path for Oculus
set "gamePath="
for %%P in (
    "C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag"
    "C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag"
) do if not defined gamePath if exist "%%~P" set "gamePath=%%~P"

if not defined gamePath (
    for %%D in (C D E F G H I J K L M N O P Q R S T U V W X Y Z) do (
        if not defined gamePath if exist "%%D:\SteamLibrary\steamapps\common\Gorilla Tag" set "gamePath=%%D:\SteamLibrary\steamapps\common\Gorilla Tag"
        if not defined gamePath if exist "%%D:\Steam\steamapps\common\Gorilla Tag" set "gamePath=%%D:\Steam\steamapps\common\Gorilla Tag"
    )
)

if not defined gamePath (
    color 0c
    echo Gorilla Tag directory not found.
    set /p "gamePath=Enter where Gorilla Tag is on your PC: "
    set "gamePath=!gamePath:"=!"
    if not exist "!gamePath!" (
        echo Error: that folder does not exist!
        pause
        exit /b 1
    )
)

set "zipPath=%TEMP%\BPNX54234.zip"

color 0e
cls
title ii's Stupid Menu^^2 Installer // [###-------] Downloading BepInEx
curl -fL "%BEPINEX_URL%" -o "%zipPath%"
if errorlevel 1 (
    color 0c
    echo Failed to download BepInEx, please report to Discord
    pause
    exit /b 1
)

cls
title ii's Stupid Menu^^2 Installer // [####------] Extracting BepInEx
powershell -NoProfile -Command "Expand-Archive -Path '%zipPath%' -DestinationPath '%gamePath%' -Force"
del "%zipPath%"

if not exist "%gamePath%\BepInEx\config" mkdir "%gamePath%\BepInEx\config"
if not exist "%gamePath%\BepInEx\plugins" mkdir "%gamePath%\BepInEx\plugins"

cls
title ii's Stupid Menu^^2 Installer // [#####-----] Downloading latest config
curl -fL "%CONFIG_URL%" -o "%gamePath%\BepInEx\config\BepInEx.cfg"

cls
title ii's Stupid Menu^^2 Installer // [#######---] Fetching latest release
set "pluginUrl="
for /f "usebackq delims=" %%i in (`powershell -NoProfile -Command "(Invoke-RestMethod -Uri '%RELEASE_API%').assets | Where-Object { $_.name -eq '%PLUGIN_NAME%' } | Select-Object -First 1 -ExpandProperty browser_download_url"`) do set "pluginUrl=%%i"

if not defined pluginUrl (
    color 0c
    echo Failed to get the latest release of the menu, please report to Discord
    pause
    exit /b 1
)

cls
title ii's Stupid Menu^^2 Installer // [########--] Downloading menu
curl -fL "%pluginUrl%" -o "%gamePath%\BepInEx\plugins\ii's Stupid Menu.dll"
if errorlevel 1 (
    color 0c
    echo Failed to download the latest release of the menu, please report to Discord
    pause
    exit /b 1
)

cls
title ii's Stupid Menu^^2 Installer // [##########] Finished
echo Congratulations, you now have the menu!

pause
