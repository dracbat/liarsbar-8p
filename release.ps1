<#
  One command to ship a release.

      .\release.ps1

  Builds the plugin, repackages the zip, commits anything outstanding, pushes,
  makes sure the repo is public (release assets follow repo visibility), then
  creates or updates the GitHub release with both assets attached.

  Safe to re-run: an existing release for the tag has its assets replaced.

  The custom maps ship inside the zip (BepInEx/plugins/LiarsBar8P.Maps/). -MapsDir names the maps
  build folder package.ps1 packs them from (default dist\LiarsBar8P.Maps). The zip is refused if its
  maps folder does not match release.txt and maps.json, if it is over 200 MiB, or if it has no maps
  at all, unless -NoMaps says that is meant.

      .\release.ps1 -DryRun

  builds and packages and makes every check on the zip, then stops: nothing is committed, pushed,
  made public or published, and GitHub is never asked anything.

  First time only, sign in once:
      gh auth login
#>
param(
    [string]$Tag,
    [string]$Notes,
    [switch]$KeepPrivate,
    [switch]$SkipBuild,
    [string]$MapsDir,
    [switch]$NoMaps,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Step ($m) { Write-Host "`n==> $m" -ForegroundColor Cyan }
function Good ($m) { Write-Host "  [OK]   $m" -ForegroundColor Green }
function Bad  ($m) { Write-Host "  [FAIL] $m" -ForegroundColor Red }
function Warn ($m) { Write-Host "  [!]    $m" -ForegroundColor Yellow }
function Info ($m) { Write-Host "         $m" -ForegroundColor Gray }

$Repo = 'dracbat/liarsbar-8p'
$Zip  = "$PSScriptRoot\dist\LiarsBar-8P.zip"
$Bat  = "$PSScriptRoot\installer\Install-LiarsBar8P.bat"
$Sh   = "$PSScriptRoot\installer\Install-LiarsBar8P.sh"

# Shown on every release page under that version's changelog entry. The changelog says
# what changed; this says how to install it, and it is the same for every version.
$InstallFooter = @'
## Install

**Windows:** download **Install-LiarsBar8P.bat** below and run it. It finds the game through
Steam automatically, downloads the mod and installs it. It removes any previous copy first,
so it is also the way to update. Updating from 1.0.0? Download it again from here rather
than re-running your old copy, which also deletes other mods with "LiarsBar" in their name.

**Linux and Steam Deck:** download **Install-LiarsBar8P.sh** below, open a terminal, and run
it from where it downloaded to - usually:

    bash ~/Downloads/Install-LiarsBar8P.sh

Then, in Steam, right-click Liar's Bar > **Properties > General > Launch Options** and paste:

    WINEDLLOVERRIDES="winhttp=n,b" %command%

Without that, Proton never starts the mod and the game runs as normal. On a Steam Deck, run
the installer in Desktop Mode (the launch option can be set in either mode), and set the
game's graphics to High or lower: on Ultra the Deck runs out of graphics memory loading the
table.

Prefer to do it by hand? Download the zip, extract it, and run install.bat (Windows) or
`bash install.sh` (Linux).

All eight maps are included. If you updated with an older in-game updater and only
the plugin was installed, accept the maps offer at startup and restart the game.
Running the installer again also restores the maps.

The first game launch after installing is slow (a few minutes) while the loader sets
itself up. That happens once.

**Everyone playing together must install this, and must be on the same version.** The
version you are running is shown in game, on the main menu. Linux support is tested on
a Steam Deck. Windows and Linux players run the very same mod, so they should be able to
share a lobby - but that part has not yet been confirmed.
'@

# Native tools write to stderr routinely. Under $ErrorActionPreference = 'Stop',
# PowerShell 5.1 turns that into a terminating error, so every gh call goes through
# this helper: output is captured as plain text and success is judged by exit code.
function Invoke-Gh {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$GhArgs)
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = & $script:GhExe @GhArgs 2>&1 | ForEach-Object { $_.ToString() }
        [pscustomobject]@{ Code = $LASTEXITCODE; Out = ($lines -join "`n") }
    }
    finally { $ErrorActionPreference = $old }
}

# git warns on stderr for harmless things (line endings, for one). Same hazard as
# above, so mutating git calls run through here and are judged by exit code.
function Invoke-Git {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$GitArgs)
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = & git @GitArgs 2>&1 | ForEach-Object { $_.ToString() }
        [pscustomobject]@{ Code = $LASTEXITCODE; Out = ($lines -join "`n") }
    }
    finally { $ErrorActionPreference = $old }
}

# ------------------------------------------------------------------ preflight
. "$PSScriptRoot\tools\maps-release.ps1"
if ($DryRun) { Warn "DRY RUN: builds, packages and checks only - nothing is committed, pushed or published" }
if (-not $DryRun) {
Step "Checking tools"

$GhExe = $null
$cmd = Get-Command gh -ErrorAction SilentlyContinue
if ($cmd) { $GhExe = $cmd.Source }
else {
    foreach ($guess in @("$env:ProgramFiles\GitHub CLI\gh.exe",
                         "${env:ProgramFiles(x86)}\GitHub CLI\gh.exe",
                         "$env:LOCALAPPDATA\Microsoft\WinGet\Links\gh.exe")) {
        if (Test-Path $guess) { $GhExe = $guess; break }
    }
}
if (-not $GhExe) {
    Bad "GitHub CLI (gh) not found."
    Info "Install it:  winget install --id GitHub.cli -e"
    Info "Then open a NEW terminal and run this again."
    exit 1
}
Good "gh: $GhExe"

$auth = Invoke-Gh auth status
if ($auth.Code -ne 0) {
    Bad "Not signed in to GitHub."
    Info ""
    Info "Run this once (a browser will open):"
    Info "    `"$GhExe`" auth login"
    Info ""
    Info "Choose:  GitHub.com  ->  HTTPS  ->  Login with a web browser"
    Info "Then run this script again."
    exit 1
}
Good "signed in"
$who = Invoke-Gh api user --jq .login
if ($who.Code -eq 0) { Info "account: $($who.Out)" }
}

# ------------------------------------------------------------- never publish
Step "Checking nothing sensitive would be published"
# Tracked files AND untracked ones that .gitignore does not cover - because a few lines below
# this, `git add -A` commits the untracked ones too and the repo is made public in the same
# run. Inspecting only `git ls-files` would let a fresh Cpp2IL dump or a stray
# log slip past this gate. --exclude-standard keeps .gitignore honoured, so backup/ and recon/
# still do not appear; the anchors work because these are clean paths, not porcelain status
# lines with a two-character prefix.
$candidates = git ls-files --cached --others --exclude-standard
# Screenshots are blocked because a stray one dropped in for a bug report shows whatever was
# on screen - a Steam name, a window title, a path. The documentation images are the deliberate
# exception: they live in one known folder, and every one of them is a loopback capture where
# the players are named Player1..Player8 and no persona appears.
$candidates = $candidates | Where-Object { $_ -notmatch '^docs/images/' }
$bad = $candidates | Select-String -Pattern 'GameAssembly|global-metadata|\.exe$|members\.txt|ints\.txt|keywords\.txt|isil|cpp2il|\.log$|\.png$|\.jpg$|\.jpeg$|^backup/|^recon/'
if ($bad) {
    Bad "These must never be published:"
    $bad | ForEach-Object { Info $_ }
    Info "Delete them, or add them to .gitignore, then run this again."
    exit 1
}
Good "no game binaries, dumps or logs would be committed"

# --------------------------------------------------------------------- version
if (-not $Tag) {
    $csproj = Get-Content "$PSScriptRoot\src\LiarsBar8P\LiarsBar8P.csproj" -Raw
    $m = [regex]::Match($csproj, '<Version>([^<]+)</Version>')
    $Tag = if ($m.Success) { "v$($m.Groups[1].Value)" } else { 'v0.1.0' }
}
Info "release tag: $Tag"

# A changelog section still headed "Unreleased" means nobody has decided which version it
# goes out as. Publishing anyway puts the files out without the notes that explain them -
# for a tag that already exists, only its assets are replaced - so stop until it is decided.
$clText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'CHANGELOG.md'), [Text.Encoding]::UTF8)
if ($clText -match '(?m)^## Unreleased' -and $DryRun) {
    Warn "CHANGELOG.md still has an '## Unreleased' section (a real release stops here)"
} elseif ($clText -match '(?m)^## Unreleased') {
    Bad "CHANGELOG.md still has an '## Unreleased' section."
    Info "Give it the version it ships as (and set that version in the csproj and Plugin.cs),"
    Info "or fold it into the release it belongs to, then run this again."
    exit 1
}

# The README's line for the release's SHA-256 checksums is a placeholder that release prep
# fills in. Published as it is, the repo's front page and the README in every zip would
# promise checksums the release never gives, so stop until it is filled in or taken out.
$rmText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'README.md'), [Text.Encoding]::UTF8)
if ($rmText -match '\(filled in when the release is made\)' -and $DryRun) {
    Warn "README.md still has the placeholder for the release's SHA-256 checksums (a real release stops here)"
} elseif ($rmText -match '\(filled in when the release is made\)') {
    Bad "README.md still has the placeholder for the release's SHA-256 checksums."
    Info "Fill them in, or take the line out, then run this again. The zip carries README.md,"
    Info "so the zip's own checksum can't be in it: give that one in the release notes."
    exit 1
}

# ----------------------------------------------------------------------- build
if (-not $SkipBuild) {
    Step "Building plugin"
    if (Get-Process -Name "Liar's Bar" -ErrorAction SilentlyContinue) {
        Bad "Liar's Bar is running - close it so the plugin can be rebuilt."
        exit 1
    }
    Push-Location "$PSScriptRoot\src\LiarsBar8P"
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    dotnet build -c Release --nologo -v quiet | Out-Null
    $rc = $LASTEXITCODE
    $ErrorActionPreference = $old
    Pop-Location
    if ($rc -ne 0) { Bad "build failed"; exit 1 }
    Good "plugin built"

    Step "Packaging zip"
    $pkg = @{}
    if ($MapsDir) { $pkg.MapsDir = $MapsDir }
    if ($NoMaps) { $pkg.NoMaps = $true }
    & "$PSScriptRoot\package.ps1" @pkg | Out-Null
    Good "packaged"
}

foreach ($a in @($Zip, $Bat, $Sh)) {
    if (-not (Test-Path $a)) { Bad "missing asset: $a"; exit 1 }
}

# The Linux installer is uploaded as it is on disk, so it gets the same check package.ps1
# gives the scripts inside the zip: a carriage return or a byte order mark stops it running.
$shBytes = [IO.File]::ReadAllBytes($Sh)
if (($shBytes.Length -ge 3 -and $shBytes[0] -eq 0xEF -and $shBytes[1] -eq 0xBB -and $shBytes[2] -eq 0xBF) -or
    [Array]::IndexOf($shBytes, [byte]13) -ge 0) {
    Bad "Install-LiarsBar8P.sh has Windows line endings or a byte order mark - it would not run on Linux"
    exit 1
}

# Both online installers are uploaded straight from installer\, outside package.ps1's
# staging, so its check for the build account's name is made on them here.
foreach ($a in @($Sh, $Bat)) {
    if ($env:USERNAME -and ([IO.File]::ReadAllText($a) -like "*$env:USERNAME*")) {
        Bad "$([IO.Path]::GetFileName($a)) contains the build account's name - it must not be published"
        exit 1
    }
}

# The zip is the thing people actually download, so the version check has to be made against
# the plugin INSIDE it, not against the staging folder or the freshly built DLL - those can
# all disagree. With -SkipBuild nothing rebuilds, so a stale dist\ would otherwise be
# published under a new tag: the release page would say v0.29.0 while the installed mod drew
# v0.28.0 in the corner, and the installer tells every downloader to check exactly that
# number. A correct install would look broken to everyone who followed the instructions.
Step "Checking the zip's plugin matches $Tag"
$want = $Tag.TrimStart('v')
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("lb8p-verify-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    $zf = [IO.Compression.ZipFile]::OpenRead($Zip)
    try {
        # Exactly the entry the updaters in 1.1.3 and later look for: forward slashes, no top
        # folder. A zip that only looks right installs nothing for everyone updating in game.
        $entry = $zf.Entries | Where-Object { $_.FullName -ceq 'BepInEx/plugins/LiarsBar8P.dll' } | Select-Object -First 1
        if (-not $entry) { Bad "the zip has no entry named exactly BepInEx/plugins/LiarsBar8P.dll, which the in-game updater needs"; exit 1 }
        $out = Join-Path $tmp 'LiarsBar8P.dll'
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $out, $true)
    } finally { $zf.Dispose() }

    $fv = (Get-Item $out).VersionInfo.FileVersion    # "0.29.0.0" - four parts, the tag has three
    if ([version]$fv -ne [version]"$want.0") {
        Bad "the zip ships plugin $fv but the tag is $Tag (want $want)."
        Info "Run without -SkipBuild, or rebuild and re-run package.ps1."
        exit 1
    }
    # The in-game updater checks the assembly's own name and version, not the file version,
    # and only takes a plugin and a zip of a sensible size.
    $an = [Reflection.AssemblyName]::GetAssemblyName($out)
    $av = "$($an.Version.Major).$($an.Version.Minor).$($an.Version.Build)"
    if ($an.Name -cne 'LiarsBar8P' -or $av -ne $want) {
        Bad "the zip's plugin is assembly $($an.Name) $av, but the in-game updater needs LiarsBar8P $want"; exit 1
    }
    $dllLen = (Get-Item $out).Length
    if ($dllLen -lt 20000 -or $dllLen -gt 50000000) { Bad "the plugin is $dllLen bytes; the in-game updater only takes 20,000 to 50,000,000"; exit 1 }
    if ((Get-Item $Zip).Length -gt 200MB) { Bad "the zip is over 200 MB; the in-game updater refuses that"; exit 1 }
    Good "zip ships plugin $fv (assembly $av), matching $Tag and the in-game updater's checks"
} finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

# The maps folder in the zip: every file exactly as release.txt says, release.txt for this version,
# every bundle maps.json names present with its hash, and what each map adds to the zip. The updater
# and the installers check the same things on players' machines, so a zip that fails here would fail
# there - with everyone's download already spent on it.
Step "Checking the zip's custom maps"
$mapsCheck = Test-MapsZip $Zip $want
if (-not $mapsCheck.Present) {
    if ($NoMaps) { Warn "the zip has no custom maps (-NoMaps)" }
    else {
        Bad "the zip has no custom maps (BepInEx/plugins/$MapsFolderName/)."
        Info "Build them (tools\build-maps.ps1) into dist\$MapsFolderName or pass -MapsDir, or say -NoMaps."
        exit 1
    }
} elseif ($mapsCheck.Problems.Count) {
    Bad "the zip's custom maps do not match their manifests:"
    $mapsCheck.Problems | ForEach-Object { Info $_ }
    exit 1
} else {
    $mapsCheck.Report | ForEach-Object { Info $_ }
    Good "every map file matches release.txt and maps.json"
}
$zipLen = (Get-Item $Zip).Length
if ($zipLen -gt $MapsZipCap) {
    Bad "the zip is $([math]::Round($zipLen/1MB,1)) MiB; the in-game updater of v3.3.x refuses anything over 200 MiB"
    exit 1
}
Good "the zip is $([math]::Round($zipLen/1MB,1)) MiB of the 200 MiB the in-game updater takes"

Good "assets ready"
Info "$([IO.Path]::GetFileName($Zip))  $([math]::Round((Get-Item $Zip).Length/1MB,1)) MB"
Info "$([IO.Path]::GetFileName($Bat))  $([math]::Round((Get-Item $Bat).Length/1KB,1)) KB"
Info "$([IO.Path]::GetFileName($Sh))  $([math]::Round((Get-Item $Sh).Length/1KB,1)) KB"

if ($DryRun) {
    Write-Host "`nDRY RUN passed: $Zip is ready. Nothing was committed, pushed or published." -ForegroundColor Green
    exit 0
}

# ------------------------------------------------------------- commit + push
Step "Committing and pushing"
$dirty = git status --porcelain
if ($dirty) {
    Info "uncommitted changes:"
    $dirty | ForEach-Object { Info "  $_" }
    $r = Invoke-Git add -A
    if ($r.Code -ne 0) { Bad "git add failed"; Info $r.Out; exit 1 }
    $r = Invoke-Git commit -q -m "Release $Tag"
    if ($r.Code -ne 0) { Bad "git commit failed"; Info $r.Out; exit 1 }
    Good "committed as 'Release $Tag'"
} else {
    Info "working tree already clean"
}

# What is checked out goes to GitHub's main, whatever the local branch is called: run from a
# worktree on another branch, `push origin main` pushed the local main, which had none of it,
# and said "pushed" all the same. A push that is not a fast-forward is refused.
$ahead = (git log origin/main..HEAD --oneline | Measure-Object).Count
if ($ahead -gt 0) {
    $r = Invoke-Git push origin HEAD:main
    if ($r.Code -ne 0) { Bad "push failed"; Info $r.Out; exit 1 }
    if ($r.Out) { $r.Out -split "`n" | ForEach-Object { Info $_ } }
    Good "pushed $ahead commit(s)"
} else {
    Info "nothing to push"
}

# --------------------------------------------------------------- visibility
if (-not $KeepPrivate) {
    Step "Making sure the repo is public"
    Info "release assets are only downloadable if the repo is public"
    $vis = Invoke-Gh repo view $Repo --json visibility --jq .visibility
    if ($vis.Code -eq 0 -and $vis.Out.Trim() -eq 'public') {
        Good "already public"
    } else {
        $r = Invoke-Gh repo edit $Repo --visibility public --accept-visibility-change-consequences
        if ($r.Code -ne 0) { Bad "could not change visibility"; Info $r.Out; exit 1 }
        Good "repo is now public"
    }
} else {
    Warn "leaving visibility alone (-KeepPrivate)"
    Warn "the online installer cannot download while the repo is private"
}

# ------------------------------------------------------------------ release
Step "Publishing release $Tag"

# Prefer the changelog entry for this tag: notes written twice drift apart.
if (-not $Notes) {
    $clPath = Join-Path $PSScriptRoot 'CHANGELOG.md'
    if (Test-Path $clPath) {
        # Windows PowerShell reads a BOM-less file as the system codepage, which turns every
        # em dash in the changelog into mojibake on the release page. Read it as UTF-8.
        $cl = [IO.File]::ReadAllText($clPath, [Text.Encoding]::UTF8)
        $pattern = '(?ms)^## ' + [regex]::Escape($Tag) + '\b.*?(?=^## |\z)'
        $m = [regex]::Match($cl, $pattern)
        if ($m.Success) {
            # The changelog says what changed; the footer says how to install it.
            $Notes = $m.Value.Trim() + "`n`n" + $InstallFooter
            Info "release notes taken from CHANGELOG.md"
        } else {
            Warn "no CHANGELOG.md section for $Tag - using the generic notes"
        }
    }
}

if (-not $Notes) {
    $Notes = "Liar's Bar: Fully Loaded, the overhaul that began as the 8 Player Mod.`n`n" + $InstallFooter
}

$exists = (Invoke-Gh release view $Tag --repo $Repo).Code -eq 0
if ($exists) {
    Info "release $Tag exists - replacing its assets"
    $r = Invoke-Gh release upload $Tag $Zip $Bat $Sh --repo $Repo --clobber
    if ($r.Code -ne 0) { Bad "asset upload failed"; Info $r.Out; exit 1 }
    Good "assets updated"
} else {
    $notesFile = Join-Path $env:TEMP "lb8p-notes-$([guid]::NewGuid().ToString('N').Substring(0,6)).md"
    # ...and write it back without a BOM, which would otherwise open the release body.
    [IO.File]::WriteAllText($notesFile, $Notes, (New-Object Text.UTF8Encoding $false))
    # The tag goes on the commit just pushed and built, never on whatever the default branch was.
    $head = (git rev-parse HEAD).Trim()
    $r = Invoke-Gh release create $Tag $Zip $Bat $Sh --repo $Repo --title "Liar's Bar: Fully Loaded $Tag" --notes-file $notesFile --target $head
    if ($r.Code -ne 0) { Bad "release creation failed"; Info $r.Out; exit 1 }
    Good "release created"
}

# ------------------------------------------------------------------- verify
# a release created as a draft is invisible to releases/latest, which is what the
# installer fetches - publish it before claiming success
$vw = Invoke-Gh release view $Tag --repo $Repo --json isDraft --jq .isDraft
if ($vw.Code -eq 0 -and $vw.Out.Trim() -eq "true") {
    Warn "release $Tag is a DRAFT - publishing it"
    $pub = Invoke-Gh release edit $Tag --repo $Repo --draft=false
    if ($pub.Code -ne 0) { Bad "could not publish the draft"; Info $pub.Out; exit 1 }
    Good "draft published"
    Start-Sleep -Seconds 4
}

Step "Verifying it is actually downloadable by other people"
try {
    $api = Invoke-RestMethod "https://api.github.com/repos/$Repo/releases/latest" -Headers @{ 'User-Agent' = 'release-script' }
    if ($api.tag_name -ne $Tag) {
        Bad "releases/latest is $($api.tag_name), not $Tag - the installer would fetch the wrong build"
        exit 1
    }
    Good "anonymous API sees release $($api.tag_name)"
    foreach ($a in $api.assets) { Info "$($a.name)  $([math]::Round($a.size/1MB,2)) MB" }
    if (-not ($api.assets | Where-Object { $_.name -like '*.zip' })) {
        Warn "no .zip asset visible - the online installer needs one"
    }
} catch {
    Warn "could not confirm anonymously: $($_.Exception.Message)"
    Warn "if the repo is still private, the installer will not work for anyone else"
}

Write-Host "`nDone." -ForegroundColor Green
Write-Host "  Release : https://github.com/$Repo/releases/tag/$Tag" -ForegroundColor Green
Write-Host "  Share   : the Install-LiarsBar8P.bat link on that page (Install-LiarsBar8P.sh for Linux)" -ForegroundColor Green
