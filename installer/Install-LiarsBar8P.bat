@echo off
setlocal
title Liar's Bar - 8 Player Mod (online installer)

rem ---------------------------------------------------------------------------
rem  One-file installer. Removes any previous install of this mod, then downloads
rem  and installs the latest release from GitHub.
rem
rem  This is a batch script with a PowerShell script embedded at the end of the
rem  file. cmd exits before reaching it, so you can open this in Notepad and read
rem  exactly what it will do before you run it.
rem ---------------------------------------------------------------------------

rem The game lives under Program Files, so writing to it needs administrator rights.
rem
rem This file's own path reaches PowerShell through the environment, not pasted into its
rem commands. Pasted in, it sat inside a quoted string, and an apostrophe in it - a folder
rem like C:\Users\O'Brien - ended the string early, and the window closed on a PowerShell
rem error before anything had happened.
set "LB8P_SELF=%~f0"

rem fltmc answers only to an administrator. This used to ask "net session", which also
rem fails when Windows' Server service is switched off, administrator or not - so every
rem elevated copy saw itself as not elevated and started another, with no prompt to stop
rem it, for ever. The relaunched copy is now marked, and asks only once.
fltmc >nul 2>&1
if %errorLevel% neq 0 (
    if /i "%~1"=="/elevated" (
        echo Could not get administrator rights, so nothing was installed.
        echo Right click this file and choose "Run as administrator".
        echo.
        pause
        exit /b 1
    )
    echo Requesting administrator permission...
    powershell -NoProfile -Command "Start-Process -FilePath $env:LB8P_SELF -ArgumentList '/elevated' -Verb RunAs"
    exit /b
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "$c=[IO.File]::ReadAllText($env:LB8P_SELF); Invoke-Expression $c.Substring($c.LastIndexOf('#PS_BEGIN')+9)"

echo.
pause
exit /b

#PS_BEGIN
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$ProgressPreference = 'SilentlyContinue'

$Repo  = 'dracbat/liarsbar-8p'
$AppId = '3097560'

function Say  ($m, $c = 'Gray') { Write-Host $m -ForegroundColor $c }
function Good ($m) { Write-Host "  [OK]   $m" -ForegroundColor Green }
function Bad  ($m) { Write-Host "  [FAIL] $m" -ForegroundColor Red }
function Warn ($m) { Write-Host "  [!]    $m" -ForegroundColor Yellow }

Say ""
Say "=================================================" Cyan
Say "  Liar's Bar - 8 Player Mod  :  Online Installer" Cyan
Say "=================================================" Cyan
Say ""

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
    foreach ($g in @("${env:ProgramFiles(x86)}\Steam", "$env:ProgramFiles\Steam")) {
        if ($g -and (Test-Path -LiteralPath $g)) { return $g }
    }
    return $null
}

function Get-GameDir ($SteamRoot) {
    $libs = New-Object System.Collections.Generic.List[string]
    if ($SteamRoot) { $libs.Add($SteamRoot) }
    # Join-Path throws on a null Path, and $SteamRoot is null when Steam is not in the
    # registry - so this crashed with a raw error instead of reaching the prompt that asks
    # the person to type the folder in themselves.
    $vdf = if ($SteamRoot) { Join-Path $SteamRoot 'steamapps\libraryfolders.vdf' } else { $null }
    if ($vdf -and (Test-Path -LiteralPath $vdf)) {
        foreach ($m in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
            $libs.Add(($m.Groups[1].Value -replace '\\\\', '\'))
        }
    }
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
    foreach ($lib in $libs) {
        # A library Steam still lists on a drive that is no longer there would stop the search
        if (-not (Test-Path -LiteralPath $lib -PathType Container)) { continue }
        $d = Join-Path $lib "steamapps\common\Liar's Bar"
        if (Test-Path -LiteralPath (Join-Path $d "Liar's Bar.exe")) { return $d }
    }
    return $null
}

Say "Looking for Liar's Bar..."
$game = Get-GameDir (Get-SteamRoot)
if (-not $game) {
    Bad "Could not find Liar's Bar automatically."
    Say ""
    Say "  In Steam: right click Liar's Bar -> Manage -> Browse local files," Gray
    Say "  then copy the folder path from the address bar and paste it below." Gray
    Say ""
    $typed = Read-Host "  Paste the Liar's Bar folder path (Enter to cancel)"
    if ([string]::IsNullOrWhiteSpace($typed)) { Bad "Cancelled."; exit 1 }
    $game = $typed.Trim('"').Trim()
    if (-not (Test-Path -LiteralPath (Join-Path $game "Liar's Bar.exe"))) {
        Bad "That folder does not contain the game executable. Nothing was changed."
        exit 1
    }
}
Good "Game: $game"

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

# A stale plugin or leftover config has broken sessions before: an old setting
# survived an update and silently disabled a fix. Every install now starts from a
# clean slate for this mod's own files. BepInEx's generated interop folder is left
# alone on purpose - it is expensive to rebuild and is not ours.
#
# Defined here but NOT called until the replacement has been downloaded, extracted and
# checked. It used to run before the download: a player updating with their connection
# down had their plugin deleted, then "Could not reach GitHub", and was left with BepInEx
# and no mod - a game that launches and looks completely normal while being, in effect, a
# vanilla client. They would then join a friend's eight player lobby and desync, having
# done nothing wrong. Never take the working copy away before the new one is in hand.
function Remove-Previous {
Say ""
Say "Removing any previous install of this mod..."
$gone = 0
$targets = @(
    (Join-Path $game 'BepInEx\plugins\LiarsBar8P.dll'),
    (Join-Path $game 'BepInEx\config\liarsbar.eightplayers.cfg')
)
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
# The custom maps are a folder of the mod's own, and they go as a whole: copied over the old one,
# a bundle a newer version no longer has would stay behind. The updater's half-done folders
# (.new waiting for the next start, .old not yet deleted, .partial cut off) go with it.
# They go FIRST: a folder held open stops the install here, while the old plugin and settings
# are still in place, so the player keeps a working copy instead of BepInEx with no mod.
foreach ($n in @('LiarsBar8P.Maps', 'LiarsBar8P.Maps.new', 'LiarsBar8P.Maps.old', 'LiarsBar8P.Maps.partial')) {
    $d = Join-Path $plugDir $n
    if (Test-Path -LiteralPath $d) {
        # A failure stops the install, in the catch around the caller.
        try { Remove-Item -LiteralPath $d -Recurse -Force }
        catch { throw "could not remove the old maps folder $n ($($_.Exception.Message)). The old plugin and settings were left as they were. Close anything that has it open and run this again." }
        Good "removed $n"; $gone++
    }
}
foreach ($old in ($targets | Select-Object -Unique)) {
    if (Test-Path -LiteralPath $old) {
        try { [IO.File]::Delete($old); Good "removed $(Split-Path $old -Leaf)"; $gone++ }
        catch { Warn "could not remove $(Split-Path $old -Leaf): $($_.Exception.Message)" }
    }
}
if ($gone -eq 0) { Say "         nothing previous found - clean machine" Gray }
}

Say ""
Say "Checking for the latest release..."
try {
    $rel = Invoke-RestMethod "https://api.github.com/repos/$Repo/releases/latest" -Headers @{ 'User-Agent' = 'LiarsBar8P-Installer' }
} catch {
    $code = $null
    try { $code = $_.Exception.Response.StatusCode.value__ } catch { }
    if ($code -eq 404) {
        Bad "No published release found for $Repo."
        Say "  Either no release has been published yet, or the repository" Gray
        Say "  is private. Ask whoever sent you this installer to publish one." Gray
    } else {
        Bad "Could not reach GitHub: $($_.Exception.Message)"
        Say "  Check your internet connection and try again." Gray
    }
    exit 1
}

$asset = $rel.assets | Where-Object { $_.name -like '*.zip' } | Select-Object -First 1
if (-not $asset) { Bad "That release has no .zip attached to it."; exit 1 }

# Where the download may come from is decided here, not by the response.
#
# This script asks GitHub's API for the newest release and then downloads whatever URL
# comes back, as administrator, and installs it. That is fine right up until the answer is
# not this project's. This used to check only that the link was on one of GitHub's hosts -
# which every release file of every repository on GitHub is. So the link now has to be
# exactly the form GitHub gives this repository's release files - https://github.com/<this
# repo>/releases/download/<tag>/<file> - and anything else, another host or another
# repository on GitHub, stops the install before anything is fetched. GitHub then redirects
# the download to its file servers, and Windows will not follow a redirect from https to
# plain http. Should the repository ever be renamed, this fails closed, and the installer
# has to be downloaded again.
#
# The link is checked as the text that came back, not as a [uri]: that would quietly fold
# a "/../" in it away before the check ever saw it. -cmatch, because a case-insensitive
# [A-Za-z] also matches letters that are not A to Z, and \z rather than $, because in .NET
# a $ also matches in front of a line break at the very end.
$seg = '^[A-Za-z0-9._+-]+\z'
# The tag is printed to the terminal, so it may only be what a version tag looks like.
$tag = [string]$rel.tag_name
if ($tag -cnotmatch $seg) { $tag = $null }
$url   = [string]$asset.browser_download_url
$want  = "https://github.com/$Repo/releases/download/"
$parts = @()
if ($url.StartsWith($want, [StringComparison]::Ordinal)) { $parts = $url.Substring($want.Length).Split('/') }
$urlOk = $tag -and $parts.Count -eq 2 -and
         $parts[0] -cmatch $seg -and $parts[0] -ne '.' -and $parts[0] -ne '..' -and
         $parts[0] -ceq $tag -and
         $parts[1] -cmatch '^[A-Za-z0-9._+-]+\.zip\z'
if (-not $urlOk) {
    $shown = $url -replace '[^\x20-\x7E]', ''
    if ($shown.Length -gt 200) { $shown = $shown.Substring(0, 200) }
    Bad "The download link is not one of this project's own releases on GitHub:"
    Say "      $shown" Gray
    Bad "Nothing has been downloaded or installed. Please report this."
    exit 1
}
Good "Version $tag  ($([math]::Round($asset.size/1MB,1)) MB)"

$tmp = Join-Path $env:TEMP "LiarsBar8P_$([guid]::NewGuid().ToString('N').Substring(0,8))"
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
$zip = Join-Path $tmp 'mod.zip'

try {
    Say ""
    Say "Downloading..."
    Invoke-WebRequest $url -OutFile $zip -UseBasicParsing
    Good "Downloaded $([math]::Round((Get-Item -LiteralPath $zip).Length / 1MB, 1)) MB"

    Say ""
    Say "Extracting..."
    $extract = Join-Path $tmp 'x'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $extract)
    Good "Extracted"

    $srcRoot = $extract
    if (-not (Test-Path -LiteralPath (Join-Path $srcRoot 'BepInEx'))) {
        $inner = Get-ChildItem -LiteralPath $extract -Directory | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'BepInEx') } | Select-Object -First 1
        if ($inner) { $srcRoot = $inner.FullName }
    }
    if (-not (Test-Path -LiteralPath (Join-Path $srcRoot 'BepInEx'))) {
        Bad "The downloaded package does not look right (no BepInEx folder)."
        exit 1
    }

    # Only now, with a verified payload extracted and ready to copy, is it safe to take the
    # previous install away. Inside the same try, so a failure lands in the catch below.
    Remove-Previous
    $hadMaps = Test-Path -LiteralPath (Join-Path $srcRoot 'BepInEx\plugins\LiarsBar8P.Maps')

    Say ""
    Say "Installing fresh..."
    foreach ($item in @('BepInEx','dotnet','winhttp.dll','doorstop_config.ini','.doorstop_version','changelog.txt')) {
        $src = Join-Path $srcRoot $item
        if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination $game -Recurse -Force }
    }
    Good "Files copied"
}
catch {
    Say ""
    Bad "Install failed: $($_.Exception.Message)"
    exit 1
}
finally {
    try { [IO.Directory]::Delete($tmp, $true) } catch { }
}

Say ""
Say "Verifying..."
$checks = @{
    'winhttp.dll (loader)' = Join-Path $game 'winhttp.dll'
    'BepInEx core'         = Join-Path $game 'BepInEx\core\BepInEx.Core.dll'
    '8 Player plugin'      = Join-Path $game 'BepInEx\plugins\LiarsBar8P.dll'
    'fresh config'         = Join-Path $game 'BepInEx\config\liarsbar.eightplayers.cfg'
}
$fail = $false
foreach ($k in ($checks.Keys | Sort-Object)) {
    if (Test-Path -LiteralPath $checks[$k]) { Good $k } else { Bad $k; $fail = $true }
}
# The custom maps, when the release has them: every file its release.txt lists, with its size and
# SHA-256. A copy cut short or changed on the way would otherwise show only in the game.
if ($hadMaps) {
    $mapsDir = Join-Path $game 'BepInEx\plugins\LiarsBar8P.Maps'
    $list = Join-Path $mapsDir 'release.txt'
    $why = $null; $n = 0
    if (-not (Test-Path -LiteralPath $list -PathType Leaf)) { $why = 'release.txt is missing' }
    else {
        foreach ($line in [IO.File]::ReadAllLines($list)) {
            $w = $line.Split(' ')
            if ($w[0] -ne 'file' -or $w.Count -ne 4) { continue }
            if ($w[3] -cnotmatch '^[A-Za-z0-9_][A-Za-z0-9._-]*(/[A-Za-z0-9_][A-Za-z0-9._-]*)*\z') { $why = "release.txt names a bad path"; break }
            $f = Join-Path $mapsDir ($w[3] -replace '/', '\')
            if (-not (Test-Path -LiteralPath $f -PathType Leaf)) { $why = "$($w[3]) is missing"; break }
            if ((Get-Item -LiteralPath $f).Length -ne [long]$w[2]) { $why = "$($w[3]) is the wrong size"; break }
            if ((Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ne $w[1]) { $why = "$($w[3]) is damaged"; break }
            $n++
        }
        if (-not $why -and $n -eq 0) { $why = 'release.txt lists no files' }
    }
    if ($why) { Bad "custom maps ($why)"; $fail = $true } else { Good 'custom maps' }
}

Say ""
if ($fail) { Say "Install INCOMPLETE - see the failures above." Red; exit 1 }

Say "=================================================" Green
Say "  Installed $tag - clean install" Green
Say "=================================================" Green
Say ""
Say "NEXT:" Cyan
Say "  1. Launch Liar's Bar."
Say "  2. Check the bottom left of the main menu - beside the game's own version"
Say "     it must read $tag."
Say "     Everyone playing together must show the same version."
Say ""
Say "  The first launch after installing can take a few minutes." Gray
Say ""
Say "TO UPDATE LATER: run this same file again." Cyan
Say "  It always fetches whatever the newest release is, so keep it somewhere handy" Gray
Say "  rather than downloading it again each time." Gray
