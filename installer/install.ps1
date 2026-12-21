<#
  Liar's Bar - 8 Player Mod installer.

  Finds the game through Steam's own registry keys and library config, then copies the
  loader and plugin in.

  No file that belongs to the GAME is modified or deleted. (Steam's "Verify integrity of
  game files" checks only those, so it does not remove this mod - uninstall.bat does.) It
  does remove a previous copy of THIS mod
  first, which is a deletion and used to be described here as "nothing is deleted": this
  script removes its own plugin and config from BepInEx before reinstalling, and it
  overwrites the bundled BepInEx loader and dotnet runtime if they are already present.
  Other mods' plugins are left alone.
#>

$ErrorActionPreference = 'Stop'
$AppId = '3097560'
$Here  = Split-Path -Parent $MyInvocation.MyCommand.Path

function Say  ($m, $c = 'Gray')  { Write-Host $m -ForegroundColor $c }
function Good ($m) { Write-Host "  [OK]   $m" -ForegroundColor Green }
function Bad  ($m) { Write-Host "  [FAIL] $m" -ForegroundColor Red }
function Warn ($m) { Write-Host "  [!]    $m" -ForegroundColor Yellow }

Say ""
Say "==========================================" Cyan
Say "  Liar's Bar - 8 Player Mod  :  Installer" Cyan
Say "==========================================" Cyan
Say ""

# ---------------------------------------------------------------- find Steam
# Every file and folder path in this script is given to PowerShell with -LiteralPath. A
# plain path is read as a wildcard pattern, in which [ and ] mean "any one of these
# characters" - so a Steam library in a folder like "D:\Games [SSD]" matched nothing. The
# game was never found there, pasting its folder in by hand was turned down as having no
# game in it, and the clean-up and the final checks would have missed it the same way.
function Get-SteamRoot {
    foreach ($k in @('HKCU:\Software\Valve\Steam',
                     'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam',
                     'HKLM:\SOFTWARE\Valve\Steam')) {
        try {
            $p = Get-ItemProperty $k -ErrorAction Stop
            foreach ($v in @($p.SteamPath, $p.InstallPath)) {
                if ($v -and (Test-Path -LiteralPath $v)) { return $v }
            }
        } catch { }
    }
    # Braces are required around a variable name containing brackets. Without them PowerShell
    # expands $env:ProgramFiles and leaves "(x86)" as literal text, giving
    # "C:\Program Files(x86)\Steam" - no space, so the one guess that would have found a
    # standard Steam install could never match anything.
    foreach ($g in @("${env:ProgramFiles(x86)}\Steam", "$env:ProgramFiles\Steam", "C:\Steam")) {
        if ($g -and (Test-Path -LiteralPath $g)) { return $g }
    }
    return $null
}

# --------------------------------------------------------------- find game
function Get-GameDir {
    param($SteamRoot)

    $libs = New-Object System.Collections.Generic.List[string]
    if ($SteamRoot) { $libs.Add($SteamRoot) }

    # Guard the Join-Path, not just the Test-Path. With no Steam in the registry $SteamRoot is
    # null, and Join-Path throws on a null Path - so instead of the "type the folder in
    # yourself" prompt further down, the installer died with a raw PowerShell error and the
    # person had no way forward.
    $vdf = if ($SteamRoot) { Join-Path $SteamRoot 'steamapps\libraryfolders.vdf' } else { $null }
    if ($vdf -and (Test-Path -LiteralPath $vdf)) {
        foreach ($m in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
            $libs.Add(($m.Groups[1].Value -replace '\\\\', '\'))
        }
    }

    # a library that actually declares the app wins
    foreach ($lib in $libs) {
        # A library Steam still lists on a drive that is no longer there would stop the search
        if (-not (Test-Path -LiteralPath $lib -PathType Container)) { continue }
        $man = Join-Path $lib "steamapps\appmanifest_$AppId.acf"
        if (Test-Path -LiteralPath $man) {
            $c = Get-Content -LiteralPath $man -Raw
            if ($c -match '"installdir"\s+"([^"]+)"') {
                $d = Join-Path $lib "steamapps\common\$($Matches[1])"
                if (Test-Path -LiteralPath (Join-Path $d "Liar's Bar.exe")) { return $d }
            }
        }
    }
    # fall back to the conventional folder name
    foreach ($lib in $libs) {
        # A library Steam still lists on a drive that is no longer there would stop the search
        if (-not (Test-Path -LiteralPath $lib -PathType Container)) { continue }
        $d = Join-Path $lib "steamapps\common\Liar's Bar"
        if (Test-Path -LiteralPath (Join-Path $d "Liar's Bar.exe")) { return $d }
    }
    return $null
}

Say "Looking for Liar's Bar..."
$steam = Get-SteamRoot
if ($steam) { Good "Steam: $steam" } else { Warn "Steam not found in the registry" }

$game = Get-GameDir -SteamRoot $steam

# last resort: let the user point at it
if (-not $game) {
    Bad "Could not find Liar's Bar automatically."
    Say ""
    Say "  In Steam: right click Liar's Bar -> Manage -> Browse local files," Gray
    Say "  then copy the folder path from the address bar and paste it below." Gray
    Say ""
    $typed = Read-Host "  Paste the Liar's Bar folder path (or press Enter to cancel)"
    if ([string]::IsNullOrWhiteSpace($typed)) { Say ""; Bad "Cancelled."; exit 1 }
    $typed = $typed.Trim('"').Trim()
    if (-not (Test-Path -LiteralPath (Join-Path $typed "Liar's Bar.exe"))) {
        Bad "No `"Liar's Bar.exe`" in that folder. Nothing was changed."
        exit 1
    }
    $game = $typed
}
Good "Game: $game"

# ------------------------------------------------------------ safety checks
if (Get-Process -Name "Liar's Bar" -ErrorAction SilentlyContinue) {
    Say ""
    Bad "Liar's Bar is running. Close the game and run this again."
    exit 1
}

# Easy Anti-Cheat in the game: the mod would only switch itself off at every start, and an
# anti-cheat may take any change to a game for cheating. So nothing is installed. These are the
# signs the mod itself looks for (EacTripwire.cs). Epic's own pieces are not: its library, which
# every copy of the game has today, and its bootstrapper, which games ship without Easy Anti-Cheat.
$eac = @()
if (Test-Path -LiteralPath (Join-Path $game 'EasyAntiCheat') -PathType Container) { $eac += 'EasyAntiCheat' }
foreach ($f in @('start_protected_game.exe', 'EasyAntiCheat_EOS_Setup.exe')) {
    if (Test-Path -LiteralPath (Join-Path $game $f) -PathType Leaf) { $eac += $f }
}
foreach ($f in @(Get-ChildItem -LiteralPath $game -Filter 'EasyAntiCheat*' -File -ErrorAction SilentlyContinue)) {
    if ($eac -notcontains $f.Name) { $eac += $f.Name }
}
if ($eac.Count -gt 0) {
    Say ""
    Bad "Easy Anti-Cheat is now part of Liar's Bar ($($eac -join ', '))."
    Say "  This mod does not install into a game with Easy Anti-Cheat, so nothing is flagged." Gray
    Say "  Nothing was changed. Watch the mod's page for news." Gray
    exit 1
}

# Vortex, Nexus Mods' mod manager, manages this game: it put the mod and BepInEx here itself,
# and lists every file it put in a vortex.deployment*.json beside them. Changed behind its back,
# the files and its lists would disagree, so the mod is installed, updated and removed in Vortex.
# Vortex removes those lists once it has nothing deployed here (Purge). Uninstalled without a
# Purge, it leaves them behind, so the message names them for a player done with Vortex to delete.
$vortexManifests = @()
foreach ($sub in @('', 'BepInEx', 'BepInEx\plugins', 'BepInEx\patchers')) {
    $dir = if ($sub) { Join-Path $game $sub } else { $game }
    if (Test-Path -LiteralPath $dir -PathType Container) {
        $vortexManifests += @(Get-ChildItem -LiteralPath $dir -Filter 'vortex.deployment*.json' -File -Force -ErrorAction SilentlyContinue)
    }
}
if ($vortexManifests.Count -gt 0) {
    Say ""
    Bad "Vortex manages the mods in this copy of Liar's Bar."
    Say "  Install and update Fully Loaded with Vortex instead: Mod Manager Download on its" Gray
    Say "  Nexus Mods page. To install by hand again, remove it in Vortex and Purge first." Gray
    Say "  No longer using Vortex for this game? Delete these files, then run this again:" Gray
    foreach ($m in $vortexManifests) { Say "    $($m.FullName)" Gray }
    Say "  Nothing was changed." Gray
    exit 1
}

$payload = @('BepInEx', 'dotnet', 'winhttp.dll', 'doorstop_config.ini',
             '.doorstop_version', 'changelog.txt')
$missing = $payload | Where-Object { -not (Test-Path -LiteralPath (Join-Path $Here $_)) }
if ($missing -contains 'BepInEx' -or $missing -contains 'winhttp.dll') {
    Say ""
    Bad "This installer is missing its files (BepInEx / winhttp.dll)."
    Say "  Extract the whole zip first, then run install.bat from inside it." Gray
    exit 1
}

# ------------------------------------------------------------------ install
Say ""
Say "Installing..."
# A stale plugin or leftover config has broken sessions before: an old setting
# survived an update and silently disabled a fix. Every install starts from a clean
# slate for this mod's own files. BepInEx's generated interop folder is left alone
# on purpose - it is expensive to rebuild and is not ours.
$cfgPath = Join-Path $game 'BepInEx\config\liarsbar.eightplayers.cfg'
$targets = @((Join-Path $game 'BepInEx\plugins\LiarsBar8P.dll'), $cfgPath)
# Earlier versions used a differently prefixed settings file. Match on the suffix so any
# of them is cleared, and a stale option cannot survive an update.
$cfgDir = Join-Path $game 'BepInEx\config'
if (Test-Path -LiteralPath $cfgDir) {
    foreach ($oldCfg in Get-ChildItem -LiteralPath $cfgDir -Filter '*liarsbar.eightplayers.cfg' -File -ErrorAction SilentlyContinue) {
        $targets += $oldCfg.FullName
    }
}
# Any other copy of the plugin - renamed, switched off, kept as a backup - goes too. This
# used to match '*LiarsBar*', which also took every other Liar's Bar mod in the folder
# (LiarsBarEnhance.dll, say) without a word. The plugin has only ever been LiarsBar8P.dll,
# so only names with that in them are this mod's.
$plugDir = Join-Path $game 'BepInEx\plugins'
if (Test-Path -LiteralPath $plugDir) {
    foreach ($stray in Get-ChildItem -LiteralPath $plugDir -Filter '*LiarsBar8P*' -File -ErrorAction SilentlyContinue) {
        $targets += $stray.FullName
    }
}
# The custom maps are a folder of the mod's own, and they go as a whole, and first: if one is held
# open the install stops here, before the old plugin and settings are deleted, so the copy is
# left as it was (at worst some old map files are gone, and those maps show the game's bar).
# Copied over the old one,
# a bundle a newer version no longer has would stay behind. The updater's half-done folders
# (.new waiting for the next start, .old not yet deleted, .partial cut off) go with it.
# Never when this package was unpacked into the game folder itself: the folder to remove would then
# be the one to copy.
$mapsName = 'LiarsBar8P.Maps'
$samePlace = $false
try { $samePlace = (Get-Item -LiteralPath $Here).FullName.TrimEnd('\') -ieq (Get-Item -LiteralPath $game).FullName.TrimEnd('\') } catch { }
foreach ($n in @($mapsName, "$mapsName.new", "$mapsName.old", "$mapsName.partial")) {
    $d = Join-Path $plugDir $n
    if ($samePlace -and $n -eq $mapsName) { continue }
    if (Test-Path -LiteralPath $d) {
        try { Remove-Item -LiteralPath $d -Recurse -Force; Good "removed old $n" }
        catch {
            Say ""
            Bad "Could not remove the old maps folder $n : $($_.Exception.Message)"
            Say "  The old plugin and settings were left as they were. Close anything that has it open and run this again." Gray
            exit 1
        }
    }
}

foreach ($old in ($targets | Select-Object -Unique)) {
    if (Test-Path -LiteralPath $old) {
        try { [IO.File]::Delete($old); Good "removed old $(Split-Path $old -Leaf)" } catch { }
    }
}

try {
    foreach ($item in $payload) {
        $src = Join-Path $Here $item
        if (-not (Test-Path -LiteralPath $src)) { continue }
        Copy-Item -LiteralPath $src -Destination $game -Recurse -Force
    }
    Good "Files copied"
} catch {
    Say ""
    Bad "Copy failed: $($_.Exception.Message)"
    Say "  Try right clicking install.bat and choosing 'Run as administrator'." Gray
    exit 1
}

Good "fresh config written"

# ------------------------------------------------------------------- verify
Say ""
Say "Verifying..."
$checks = @{
    'winhttp.dll (loader)'   = Join-Path $game 'winhttp.dll'
    'BepInEx core'           = Join-Path $game 'BepInEx\core\BepInEx.Core.dll'
    '8 Player plugin'        = Join-Path $game 'BepInEx\plugins\LiarsBar8P.dll'
}
$fail = $false
foreach ($k in $checks.Keys | Sort-Object) {
    if (Test-Path -LiteralPath $checks[$k]) { Good $k } else { Bad $k; $fail = $true }
}

# The custom maps, when this package has them: every file release.txt lists, with its size and
# SHA-256. A copy cut short or changed on the way would otherwise show only in the game, as a
# map that will not load.
function Test-MapsFolder([string]$Dir) {
    $list = Join-Path $Dir 'release.txt'
    if (-not (Test-Path -LiteralPath $list -PathType Leaf)) { return 'release.txt is missing' }
    $n = 0
    foreach ($line in [IO.File]::ReadAllLines($list)) {
        $w = $line.Split(' ')
        if ($w[0] -ne 'file' -or $w.Count -ne 4) { continue }
        if ($w[3] -cnotmatch '^[A-Za-z0-9_][A-Za-z0-9._-]*(/[A-Za-z0-9_][A-Za-z0-9._-]*)*\z') { return "release.txt names a bad path: $($w[3])" }
        $f = Join-Path $Dir ($w[3] -replace '/', '\')
        if (-not (Test-Path -LiteralPath $f -PathType Leaf)) { return "$($w[3]) is missing" }
        if ((Get-Item -LiteralPath $f).Length -ne [long]$w[2]) { return "$($w[3]) is the wrong size" }
        if ((Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ne $w[1]) { return "$($w[3]) is damaged" }
        $n++
    }
    if ($n -eq 0) { return 'release.txt lists no files' }
    return $null
}
if (Test-Path -LiteralPath (Join-Path $Here "BepInEx\plugins\$mapsName")) {
    $why = Test-MapsFolder (Join-Path $plugDir $mapsName)
    if ($why) { Bad "custom maps ($why)"; $fail = $true } else { Good 'custom maps' }
}

Say ""
if ($fail) {
    Say "Install INCOMPLETE - see the failures above." Red
    exit 1
}

$mp = 8
if (Test-Path -LiteralPath $cfgPath) {
    $m = [regex]::Match((Get-Content -LiteralPath $cfgPath -Raw), 'MaxPlayers\s*=\s*(\d+)')
    if ($m.Success) { $mp = $m.Groups[1].Value }
}

Say "==========================================" Green
Say "  Installed successfully - max $mp players" Green
Say "==========================================" Green
Say ""
Say "NEXT:" Cyan
Say "  1. Launch Liar's Bar."
Say "  2. The FIRST launch is slow (a few minutes) while it sets up."
Say "     This happens once. Let it reach the main menu."
Say ""
Say "IMPORTANT:" Yellow
Say "  Everyone you play with needs this same installer," Yellow
Say "  and everyone must use the same Max Players (in the game: SETTINGS, FULLY LOADED tab)." Yellow
Say ""
Say "  Settings: in the game, SETTINGS, then the FULLY LOADED tab" Gray
Say "  (file: BepInEx\config\liarsbar.eightplayers.cfg)" Gray
Say "  To remove: run uninstall.bat" Gray
