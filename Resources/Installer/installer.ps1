# ii's Stupid Menu^2 installer
# Usage: irm https://tianjo.cc/goldentrophy/iis.Stupid.Menu/raw/branch/master/Resources/Installer/installer.ps1 | iex

function Install-iisStupidMenu {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

    $releaseApi = 'https://tianjo.cc/api/v1/repos/goldentrophy/iis.Stupid.Menu/releases/latest'
    $configUrl  = 'https://tianjo.cc/goldentrophy/iis.Stupid.Menu/raw/branch/master/Resources/Git/BepInEx.cfg'
    $bepinexUrl = 'https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.4/BepInEx_win_x64_5.4.23.4.zip'
    $pluginName = 'iis_Stupid_Menu.dll'

    Write-Host "ii's Stupid Menu^2 Installer" -ForegroundColor Yellow
    Write-Host ''

    # Find Gorilla Tag
    $candidates = @(
        'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag',
        'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag'
    )
    foreach ($drive in [char[]](67..90)) {
        $candidates += "${drive}:\SteamLibrary\steamapps\common\Gorilla Tag"
        $candidates += "${drive}:\Steam\steamapps\common\Gorilla Tag"
    }
    $gamePath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

    if (-not $gamePath) {
        Write-Host 'Gorilla Tag directory not found.' -ForegroundColor Red
        $gamePath = (Read-Host 'Enter where Gorilla Tag is on your PC').Trim('"', ' ')
        if (-not (Test-Path -LiteralPath $gamePath)) {
            Write-Host 'Error: that folder does not exist!' -ForegroundColor Red
            return
        }
    }
    Write-Host "Found Gorilla Tag: $gamePath"

    $zip = Join-Path $env:TEMP 'BPNX54234.zip'
    try {
        Write-Host '[1/4] Downloading BepInEx...'
        Invoke-WebRequest -Uri $bepinexUrl -OutFile $zip -UseBasicParsing
        Write-Host '[2/4] Extracting BepInEx...'
        Expand-Archive -Path $zip -DestinationPath $gamePath -Force
    }
    finally {
        Remove-Item -LiteralPath $zip -ErrorAction SilentlyContinue
    }

    $configDir  = Join-Path $gamePath 'BepInEx\config'
    $pluginsDir = Join-Path $gamePath 'BepInEx\plugins'
    New-Item -ItemType Directory -Force -Path $configDir, $pluginsDir | Out-Null

    Write-Host '[3/4] Downloading latest config...'
    Invoke-WebRequest -Uri $configUrl -OutFile (Join-Path $configDir 'BepInEx.cfg') -UseBasicParsing

    Write-Host "[4/4] Downloading ii's Stupid Menu^2..."
    $release = Invoke-RestMethod -Uri $releaseApi
    $asset = $release.assets | Where-Object { $_.name -eq $pluginName } | Select-Object -First 1
    if (-not $asset) {
        Write-Host 'Failed to find the latest release of the menu, please report to Discord' -ForegroundColor Red
        return
    }
    Invoke-WebRequest -Uri $asset.browser_download_url -OutFile (Join-Path $pluginsDir "ii's Stupid Menu.dll") -UseBasicParsing

    Write-Host ''
    Write-Host 'Congratulations, you now have the menu!' -ForegroundColor Green
}

try { Install-iisStupidMenu }
catch { Write-Host "Install failed: $($_.Exception.Message)" -ForegroundColor Red }
