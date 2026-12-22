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
param([string]$GameDirectory)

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
$game = $null
if ($GameDirectory) {
    # The online installer has already selected a folder. Validate it here too;
    # never fall back to another Steam install when an explicit folder is wrong.
    $game = $GameDirectory.Trim('"').Trim()
    if (-not (Test-Path -LiteralPath (Join-Path $game "Liar's Bar.exe") -PathType Leaf)) {
        Bad "The selected folder does not contain Liar's Bar.exe. Nothing was changed."
        exit 1
    }
} else {
    $steam = Get-SteamRoot
    if ($steam) { Good "Steam: $steam" } else { Warn "Steam not found in the registry" }
    $game = Get-GameDir -SteamRoot $steam
}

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
$sourcePlugin = Get-Item -LiteralPath (Join-Path $Here 'BepInEx\plugins\LiarsBar8P.dll') -Force -ErrorAction SilentlyContinue
if (-not $sourcePlugin -or $sourcePlugin.PSIsContainer -or $sourcePlugin.Length -le 0) {
    Say ""
    Bad "This package is missing LiarsBar8P.dll, or the plugin file is empty."
    Say "  Extract the whole zip again. The previous plugin, settings and maps were left untouched." Gray
    exit 1
}

# ------------------------------------------------------------------ install
Say ""
Say "Installing..."
# Resolve the two roots once. An archive unpacked straight into the game is already in
# place: deleting its plugin/config or copying a loader onto itself destroys that install.
$gameRoot = (Get-Item -LiteralPath $game -Force).FullName.TrimEnd('\')
$sourceRoot = (Get-Item -LiteralPath $Here -Force).FullName.TrimEnd('\')
$samePlace = $sourceRoot -ieq $gameRoot
$gamePrefix = $gameRoot + '\'
function Assert-InGame([string]$Path) {
    $full = [IO.Path]::GetFullPath($Path)
    if (-not $full.StartsWith($gamePrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Not inside the selected game folder: $Path"
    }
}
function Assert-NoLinkedParents([string]$Path) {
    $at = [IO.Path]::GetFullPath($Path)
    Assert-InGame $at
    while ($at.Length -ge $gameRoot.Length) {
        $item = Get-Item -LiteralPath $at -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Linked path left untouched: $at"
        }
        if ($at -ieq $gameRoot) { break }
        $at = Split-Path -Parent $at
    }
}
function Get-TreeWithoutLinks([string]$Root) {
    $pending = New-Object System.Collections.Generic.Stack[string]
    $pending.Push($Root)
    while ($pending.Count) {
        foreach ($item in Get-ChildItem -LiteralPath $pending.Pop() -Force) {
            $item
            if ($item.PSIsContainer -and -not ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                $pending.Push($item.FullName)
            }
        }
    }
}
$mapsName = 'LiarsBar8P.Maps'
$plugDir = Join-Path $game 'BepInEx\plugins'
$cfgDir = Join-Path $game 'BepInEx\config'
$cfgPath = Join-Path $cfgDir 'liarsbar.eightplayers.cfg'
$canonicalPlugin = Join-Path $plugDir 'LiarsBar8P.dll'
$backupRoot = Join-Path $game 'LiarsBar8P-settings-backups'
try {
    # Reject linked destination paths before changing anything. Copy-Item can otherwise
    # write through a link into another installation. Unrelated linked mod folders are
    # not traversed by the plugin cleanup below and remain as their owner arranged them.
    foreach ($p in @($plugDir, $cfgDir, $backupRoot, $canonicalPlugin, $cfgPath)) { Assert-NoLinkedParents $p }
    if (-not $samePlace) {
        foreach ($name in $payload) {
            $src = Get-Item -LiteralPath (Join-Path $Here $name) -Force -ErrorAction SilentlyContinue
            if (-not $src) { continue }
            $items = @($src)
            if ($src.PSIsContainer) {
                if ($src.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked package folder: $($src.FullName)" }
                $items += @(Get-TreeWithoutLinks $src.FullName)
            }
            foreach ($item in $items) {
                if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked package file: $($item.FullName)" }
                $rel = $item.FullName.Substring($sourceRoot.Length + 1)
                Assert-NoLinkedParents (Join-Path $gameRoot $rel)
            }
        }
    }
    # These folders are removed recursively. Check their entire owned trees, including
    # stale entries not present in the package, without ever following a directory link.
    foreach ($name in @($mapsName, "$mapsName.new", "$mapsName.old", "$mapsName.partial")) {
        $path = Join-Path $plugDir $name
        Assert-NoLinkedParents $path
        if (Test-Path -LiteralPath $path -PathType Container) {
            foreach ($item in Get-TreeWithoutLinks $path) {
                if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked map entry left untouched: $($item.FullName)" }
            }
        }
    }
} catch {
    Bad "Install stopped before changing files: $($_.Exception.Message)"
    Say "  Use ordinary folders for the packaged loader and this mod, then run this again." Gray
    exit 1
}
# A stale plugin or leftover config has broken sessions before: an old setting
# survived an update and silently disabled a fix. Every install starts from a clean
# slate for this mod's own files, with the old settings backed up first. BepInEx's
# generated interop folder is left alone - it is expensive to rebuild and is not ours.
$targets = @()
if (-not $samePlace) { $targets += $canonicalPlugin }
$oldConfigs = @()
# Earlier versions used a differently prefixed settings file. Match on the suffix so any
# of them is cleared, and a stale option cannot survive an update.
if (Test-Path -LiteralPath $cfgDir) {
    foreach ($oldCfg in Get-ChildItem -LiteralPath $cfgDir -Filter '*liarsbar.eightplayers.cfg' -File -ErrorAction SilentlyContinue) {
        if ($samePlace -and $oldCfg.FullName -ieq $cfgPath) { continue }
        $oldConfigs += $oldCfg.FullName
    }
}
# Recognised copies of this plugin go too, including nested versioned copies and DLLs
# renamed .old/.bak/.disabled. A broad substring match would also take personal notes
# or another mod's files. Links are left alone, and linked directories are not entered.
$pluginCopyPattern = '^LiarsBar8P(?:[-_.](?:v?\d+(?:[._-]\d+)*|copy(?:[-_.]?\d+)?|old|backup|bak))?\.dll(?:\.(?:old|bak|backup|disabled))?$'
if (Test-Path -LiteralPath $plugDir) {
    foreach ($stray in Get-TreeWithoutLinks $plugDir) {
        if ($stray.PSIsContainer -or ($stray.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            $stray.Name -notmatch $pluginCopyPattern) { continue }
        if ($samePlace -and $stray.FullName -ieq $canonicalPlugin) { continue }
        $targets += $stray.FullName
    }
}
# Preserve the former settings byte for byte outside the active .cfg names. This keeps
# the established migration reset without losing the player's previous preferences.
$configBackup = $null
if ($oldConfigs.Count) {
    try {
        foreach ($old in $oldConfigs) { Assert-NoLinkedParents $old }
        $configBackup = Join-Path $backupRoot ((Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
        Assert-NoLinkedParents $configBackup
        New-Item -ItemType Directory -Path $configBackup -ErrorAction Stop | Out-Null
        foreach ($old in $oldConfigs) {
            $backup = Join-Path $configBackup ((Split-Path $old -Leaf) + '.backup')
            Copy-Item -LiteralPath $old -Destination $backup -ErrorAction Stop
            if ((Get-FileHash -LiteralPath $old -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash) {
                throw 'A settings backup did not copy whole'
            }
        }
        Good "previous settings saved in $configBackup"
        $targets += $oldConfigs
    } catch {
        Bad "Could not back up the previous settings: $($_.Exception.Message)"
        Say "  The old plugin, settings and maps were left as they were." Gray
        exit 1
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
foreach ($n in @($mapsName, "$mapsName.new", "$mapsName.old", "$mapsName.partial")) {
    $d = Join-Path $plugDir $n
    if ($samePlace -and $n -eq $mapsName) { continue }
    if (Test-Path -LiteralPath $d) {
        try { Assert-InGame $d; Remove-Item -LiteralPath $d -Recurse -Force; Good "removed old $n" }
        catch {
            Say ""
            Bad "Could not remove the old maps folder $n : $($_.Exception.Message)"
            Say "  The old plugin and settings were left as they were. Close anything that has it open and run this again." Gray
            exit 1
        }
    }
}

foreach ($old in ($targets | Select-Object -Unique)) {
    if (Get-Item -LiteralPath $old -Force -ErrorAction SilentlyContinue) {
        try { Assert-InGame $old; [IO.File]::Delete($old); Good "removed old $(Split-Path $old -Leaf)" }
        catch { Bad "Could not remove the previous plugin or settings: $($_.Exception.Message)"; exit 1 }
    }
}

try {
    if ($samePlace) {
        Good "already in the game folder - checking the extracted files"
    } else {
        foreach ($item in $payload) {
            $src = Join-Path $Here $item
            if (-not (Test-Path -LiteralPath $src)) { continue }
            Copy-Item -LiteralPath $src -Destination $game -Recurse -Force
        }
        Good "Files copied"
    }
} catch {
    Say ""
    Bad "Copy failed: $($_.Exception.Message)"
    Say "  Try right clicking install.bat and choosing 'Run as administrator'." Gray
    exit 1
}

if ($samePlace) { Good "extracted config retained" } else { Good "fresh config written" }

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
