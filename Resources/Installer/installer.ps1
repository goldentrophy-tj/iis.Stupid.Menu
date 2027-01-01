# ii's Stupid Menu^2 installer
# Usage: irm https://tianjo.cc/goldentrophy/iis.Stupid.Menu/raw/branch/master/Resources/Installer/installer.ps1 | iex
# Downloads iiMenu.Updater, checks that it is the exact file named here, and opens it.

function Install-iisStupidMenu {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    # Same values as UpdateMenu in Modules/Categories/Settings.cs and installer.bat
    $updaterUrl  = 'https://tianjo.cc/goldentrophy/iiMenu.Updater/releases/download/1.0.0/iiMenu.Updater.exe'
    $updaterHash = '3d11ac2d75d6bb783c26a49a445078ce96e6a559f4ec89e40d80e4f05c205a29'

    Write-Host "ii's Stupid Menu^2 Installer" -ForegroundColor Yellow

    $folder = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
    New-Item -ItemType Directory -Path $folder | Out-Null
    try {
        $updater = Join-Path $folder 'iiMenu.Updater.exe'
        Write-Host 'Downloading the installer...'
        Invoke-WebRequest -Uri $updaterUrl -OutFile $updater -UseBasicParsing

        if (-not (Test-Path -LiteralPath $updater)) { throw 'Your antivirus removed the installer.' }
        if ((Get-FileHash -LiteralPath $updater -Algorithm SHA256).Hash -ne $updaterHash) {
            throw 'The download is not the official installer, so it was not opened.'
        }

        Write-Host 'Continue in the window that opened.'
        $process = [Diagnostics.Process]::Start($updater)
        $process.WaitForExit()
        if ($process.ExitCode -eq 0) { Write-Host 'Congratulations, you now have the menu!' -ForegroundColor Green }
        else { Write-Host 'The menu was not installed from this window.' -ForegroundColor Red }
    }
    finally {
        Remove-Item -LiteralPath $folder -Recurse -Force -ErrorAction SilentlyContinue
    }
}

try { Install-iisStupidMenu }
catch {
    Write-Host "Install failed: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host 'You can also download the menu from https://tianjo.cc/goldentrophy/iis.Stupid.Menu/releases/latest'
}
