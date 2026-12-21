# Build the plugin and copy it into the game's BepInEx plugins folder.
#   -Nexus: the Nexus Mods build instead (-p:NexusBuild=true: no updater, and its note that it doesn't
#   update itself), built into bin\nexus and obj\nexus so the GitHub build's own output is left alone.
param([switch]$Launch, [switch]$Nexus)

$ErrorActionPreference = 'Stop'
$Game = "C:\Program Files (x86)\Steam\steamapps\common\Liar's Bar"
$Src  = "$PSScriptRoot\src\LiarsBar8P"
$Dest = "$Game\BepInEx\plugins"

if (Get-Process -Name "Liar's Bar" -ErrorAction SilentlyContinue) {
    Write-Host "Game is running - close it first." -ForegroundColor Yellow
    exit 1
}

Push-Location $Src
if ($Nexus) {
    dotnet build -c Release -p:NexusBuild=true -p:OutDir=bin/nexus/ -p:IntermediateOutputPath=obj/nexus/ | Select-Object -Last 4
    $dll = "$Src\bin\nexus\LiarsBar8P.dll"
} else {
    dotnet build -c Release | Select-Object -Last 4
    $dll = "$Src\bin\Release\net6.0\LiarsBar8P.dll"
}
$built = $LASTEXITCODE
Pop-Location

# Copying after a failed build installs the PREVIOUS plugin and says "Deployed". That is how
# a version bump got tested against the build before it: the compile failed on the version
# check, the old dll was copied over, and eight copies of the game ran the wrong code while
# the console said everything was fine.
if ($built -ne 0) {
    Write-Host "Build failed - nothing deployed, the game still has the previous plugin." -ForegroundColor Red
    exit 1
}

New-Item -ItemType Directory -Force -Path $Dest | Out-Null
Copy-Item $dll $Dest -Force
Write-Host "Deployed LiarsBar8P.dll$(if ($Nexus) { ' (the Nexus Mods build)' }) -> $Dest" -ForegroundColor Green

if ($Launch) {
    Remove-Item "$Game\BepInEx\LogOutput.log" -ErrorAction SilentlyContinue
    Start-Process "steam://rungameid/3097560"
    Write-Host "Launched." -ForegroundColor Green
}
