<#
  Builds the BepInEx pack that Vortex installs for Liar's Bar: the loader on its own, with no
  plugin and no config in it. Run it as package.ps1 -BepInExPack.

  Vortex (Nexus Mods' mod manager) knows Liar's Bar through a community extension, which fetches
  this pack from its own page on Nexus Mods and installs it as the game's BepInEx. Fully Loaded's
  own download then installs through Vortex as only its plugin. The pack is the same loader that
  download carries - BepInEx 6.0.0-be.697 for IL2CPP games, Windows x64, from
  tools\bepinex-staging - so players who install by hand and players who use Vortex run the same
  BepInEx.

  -OutDir puts the pack somewhere other than dist\nexus.
#>
param([string]$OutDir)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
if (-not $OutDir) { $OutDir = Join-Path $Root 'dist\nexus' }
$Name    = 'BepInEx-6-IL2CPP-be697-for-LiarsBar'
$Staging = Join-Path $OutDir $Name
$Zip     = Join-Path $OutDir "$Name.zip"

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
if (Test-Path -LiteralPath $Staging) { Remove-Item -LiteralPath $Staging -Recurse -Force }
New-Item -ItemType Directory -Force -Path $Staging | Out-Null
# As in package.ps1: a run that stops at any check below leaves no pack at all.
if (Test-Path -LiteralPath $Zip) { Remove-Item -LiteralPath $Zip -Force }

# 1. the loader, as downloaded
Copy-Item "$Root\tools\bepinex-staging\*" $Staging -Recurse -Force

# ...without Microsoft.DiaSymReader.Native, for the reason package.ps1 gives: its licence's
# conditions for passing it on can't be met by a text file, and BepInEx runs without it.
$Excluded = @('dotnet/Microsoft.DiaSymReader.Native.amd64.dll')
foreach ($x in $Excluded) {
    $path = Join-Path $Staging ($x -replace '/', '\')
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
}

# No plugin and no config: the pack is the loader for every Liar's Bar mod, and BepInEx writes
# its own BepInEx.cfg the first time the game starts. The staging folder holds neither today;
# this keeps it that way if something is ever left there.
foreach ($sub in @('BepInEx\plugins', 'BepInEx\config')) {
    $dir = Join-Path $Staging $sub
    if (Test-Path -LiteralPath $dir) { Get-ChildItem -LiteralPath $dir -Force | Remove-Item -Recurse -Force }
}
foreach ($sub in @('BepInEx\plugins', 'BepInEx\patchers')) {
    New-Item -ItemType Directory -Force -Path (Join-Path $Staging $sub) | Out-Null
}

# 2. licences. Everything in the pack is somebody else's work, and the LGPL and Apache parts
# need their notices and full licence texts to travel with it (package.ps1 explains). The
# notices file lists the mod's own files as well; the readme below says this pack has none.
Copy-Item "$Root\THIRD-PARTY-NOTICES.txt" $Staging -Force
New-Item -ItemType Directory -Force -Path "$Staging\licenses" | Out-Null
Copy-Item "$Root\licenses\*.txt" "$Staging\licenses" -Force

@"
BepInEx 6 (IL2CPP) for Liar's Bar
=================================
The mod loader for Liar's Bar, for Vortex. Liar's Bar is an IL2CPP game, so its
mods need BepInEx 6 for IL2CPP: this is the official BepInEx 6.0.0-be.697 build
for IL2CPP games on Windows x64, with UnityDoorstop 4.3.0 and its .NET runtime,
unmodified, with one Microsoft file left out (THIRD-PARTY-NOTICES.txt says why).
It holds no mod of its own.

WITH VORTEX
  Nothing to do: Vortex's Liar's Bar extension downloads and installs this pack
  by itself, as the entry "BepInEx 6 (IL2CPP)" on the Mods page.

BY HAND
  Copy everything here into the Liar's Bar folder, so that winhttp.dll and
  BepInEx\ sit next to Liar's Bar.exe. Mods that bundle this loader, such as
  Liar's Bar: Fully Loaded, already install it.

LINUX AND STEAM DECK
  Liar's Bar runs through Proton there, which only starts BepInEx with this
  launch option (Steam: right click Liar's Bar -> Properties -> General ->
  Launch Options):
      WINEDLLOVERRIDES="winhttp=n,b" %command%

THE FIRST LAUNCH IS SLOW
  A few minutes, once, while BepInEx prepares the game. Let it reach the menu.

LICENCES
  THIRD-PARTY-NOTICES.txt lists every component and its licence; the texts are
  in licenses\. Its first paragraph, about the mod's own files, does not apply
  to this pack, which has none.
"@ | Set-Content "$Staging\README.txt" -Encoding utf8

# 3. the same check package.ps1 makes for an account name, machine name or git email
# stamped into any file - read from this machine as the pack is built, never written down.
$StagedItems = @(Get-ChildItem $Staging -Recurse -Force)
$identifiers = @($env:USERNAME, $env:COMPUTERNAME)
foreach ($scope in @(@(), @('--global'))) {
    $email = $null
    try { $email = (& git -C $Root config @scope user.email); if ($LASTEXITCODE -ne 0) { $email = $null } } catch { $email = $null }
    if ($email) { $identifiers += "$email".Trim() }
}
$global:LASTEXITCODE = 0   # an unset address is not a failure of the build
$identifiers = @($identifiers | Where-Object { $_ -and $_.Length -ge 3 } | Select-Object -Unique)
$leak = @()
foreach ($f in ($StagedItems | Where-Object { -not $_.PSIsContainer })) {
    $bytes = [IO.File]::ReadAllBytes($f.FullName)
    $found = $false
    foreach ($enc in @([Text.Encoding]::ASCII, [Text.Encoding]::Unicode)) {
        $text = $enc.GetString($bytes)
        foreach ($id in $identifiers) {
            if ($text -like "*$([Management.Automation.WildcardPattern]::Escape($id))*") { $found = $true; break }
        }
        if ($found) { break }
    }
    if ($found) { $leak += $f.FullName.Substring($Staging.Length + 1) }
}
if ($leak) {
    Write-Host "Refusing to package - these carry a build-machine identifier (account, machine name or email):" -ForegroundColor Red
    $leak | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    throw "build-machine identifier found in the pack"
}
Write-Host "No build-account identifiers in the pack" -ForegroundColor Green

# 4. the zip, written entry by entry with forward slashes (package.ps1 explains why), under a
# temporary name until every check has passed.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$Partial = "$Zip.partial"
if (Test-Path -LiteralPath $Partial) { Remove-Item -LiteralPath $Partial -Force }
try {
    $stream  = [IO.File]::Open($Partial, [IO.FileMode]::CreateNew)
    $archive = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($item in $StagedItems) {
            $name = $item.FullName.Substring($Staging.Length + 1).Replace('\', '/')
            if ($item.PSIsContainer) {
                # an empty folder needs an entry of its own; BepInEx expects plugins/ and patchers/
                if (-not (Get-ChildItem $item.FullName -Force | Select-Object -First 1)) {
                    [void]$archive.CreateEntry("$name/")
                }
                continue
            }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, $item.FullName, $name, [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally {
        $archive.Dispose()
        $stream.Dispose()
    }

    $check = [IO.Compression.ZipFile]::OpenRead($Partial)
    try {
        $files = @($StagedItems | Where-Object { -not $_.PSIsContainer }).Count
        $inZip = @($check.Entries | Where-Object { -not $_.FullName.EndsWith('/') }).Count
        if ($inZip -ne $files) { throw "zip holds $inZip files, staging has $files" }
        foreach ($x in $Excluded) {
            if ($check.Entries | Where-Object { $_.FullName -eq $x }) { throw "zip contains $x, which must stay out" }
        }
        $backslashed = @($check.Entries | Where-Object { $_.FullName.Contains('\') })
        if ($backslashed.Count) { throw "zip entry with a backslash path: $($backslashed[0].FullName)" }
        $mod = @($check.Entries | Where-Object {
            ($_.FullName -like 'BepInEx/plugins/?*') -or ($_.FullName -like 'BepInEx/config/?*') })
        if ($mod.Count) { throw "the pack must hold no plugin and no config: $($mod[0].FullName)" }
        foreach ($want in @('winhttp.dll', 'doorstop_config.ini', '.doorstop_version',
                            'BepInEx/core/BepInEx.Unity.IL2CPP.dll', 'BepInEx/core/BepInEx.Core.dll',
                            'BepInEx/plugins/', 'BepInEx/patchers/', 'dotnet/coreclr.dll',
                            'README.txt', 'THIRD-PARTY-NOTICES.txt', 'licenses/LGPL-2.1.txt',
                            'licenses/LGPL-3.0.txt', 'licenses/GPL-3.0.txt', 'licenses/Apache-2.0.txt',
                            'licenses/MIT-components.txt', 'licenses/dotnet-runtime.txt')) {
            if (-not ($check.Entries | Where-Object { $_.FullName -eq $want })) { throw "zip is missing $want" }
        }
        Write-Host "Zip paths use forward slashes ($($check.Entries.Count) entries)" -ForegroundColor Green
    } finally { $check.Dispose() }

    Move-Item -LiteralPath $Partial -Destination $Zip -Force
} catch {
    Remove-Item -LiteralPath $Partial -Force -ErrorAction SilentlyContinue
    throw
}
Write-Host "Packaged -> $Zip" -ForegroundColor Green
Get-Item -LiteralPath $Zip | Select-Object Name, @{n='MB';e={[math]::Round($_.Length/1MB,1)}}
