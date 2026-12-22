<#
  The custom maps' part of packaging and releasing, dot-sourced by package.ps1 and release.ps1.

  The maps ship inside the main zip, in BepInEx/plugins/LiarsBar8P.Maps/ (decided 21 Dec 2026).
  Everything that installs the mod replaces that folder as a whole, and the mod itself checks it
  at every start, so what goes into it has to be exactly what the build made and nothing else:

    - Get-MapsPlan reads a maps build folder (the pipeline's output: maps.json and the bundles it
      names, plus thumbnails, CREDITS.txt and licences) and says which files ship, or why it
      refuses. A bundle whose bytes or SHA-256 differ from maps.json, a bundle maps.json does not
      name, a developer map (an ID starting with '_') or a map built with another Unity is refused.
    - Write-MapsRelease writes release.txt into the staged folder: one line per file with its
      SHA-256 and size, and the mod version it belongs to. The mod, the updater and every
      installer check the folder against it, so a half copied or out of date folder is found.
    - Test-MapsZip reads a finished zip back and checks the folder inside it the same way, and
      measures what each map adds to the zip (25 MB a map at most).
    - Get-MapsZipSize says how near the finished zip is to the size the in-game updater refuses,
      and which files are the biggest when it gets close.

  release.txt is plain text, not JSON, on purpose: install.sh has to read it with nothing but
  bash and sha256sum, on a Steam Deck that may have no jq or Python.
#>

$script:MapsFolderName  = 'LiarsBar8P.Maps'
$script:MapsZipPrefix   = 'BepInEx/plugins/LiarsBar8P.Maps/'
$script:MapsReleaseName = 'release.txt'
$script:MapsUnity       = '2022.3.27f1'        # the maps are built with this Unity only (decided 21 Dec 2026)
$script:MapsBudgetBytes = 25MB                 # per map, compressed, in the zip, its sound included (the definitions' zipMB)
$script:MapsZipCap      = 200MB                # every in-game updater out there (v3.3.x on) refuses a bigger zip
$script:MapsZipNear     = 190MB                # from here on packaging says so, and what is biggest: seven full maps do not fit

# A path in the folder: forward slashes, no spaces (release.txt is split on them), no '..'.
$script:MapsPathPattern = '^[A-Za-z0-9_][A-Za-z0-9._-]*(/[A-Za-z0-9_][A-Za-z0-9._-]*)*\z'

function Get-MapsSha256([string]$Path) {
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-MapsStreamSha256([IO.Stream]$Stream) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { -join ($sha.ComputeHash($Stream) | ForEach-Object { $_.ToString('x2') }) }
    finally { $sha.Dispose() }
}

<#
  What ships from a maps build folder. Returns an object with:
    Files    - relative paths (forward slashes) to copy, maps.json first
    Maps     - one entry per map: Id and the relative paths of its own files (bundles and thumbnail)
    Shared   - the shared bundle's file name
    Problems - why it must not ship (empty when it may)
    Notes    - what was left out, and anything worth a look that does not stop it
#>
function Get-MapsPlan([string]$Dir) {
    $plan = [pscustomobject]@{ Files = @(); Maps = @(); Shared = $null; Problems = @(); Notes = @() }
    if (-not (Test-Path -LiteralPath $Dir -PathType Container)) {
        $plan.Problems += "no maps build folder at $Dir"
        return $plan
    }
    $root = (Get-Item -LiteralPath $Dir).FullName.TrimEnd('\')
    $index = Join-Path $root 'maps.json'
    if (-not (Test-Path -LiteralPath $index -PathType Leaf)) {
        $plan.Problems += "no maps.json in $root"
        return $plan
    }
    try { $json = [IO.File]::ReadAllText($index, [Text.Encoding]::UTF8) | ConvertFrom-Json }
    catch { $plan.Problems += "maps.json does not parse: $($_.Exception.Message)"; return $plan }

    if ($json.format -ne 1) { $plan.Problems += "maps.json format is '$($json.format)', not 1" }
    if (-not $json.pack -or $json.pack.unity -ne $script:MapsUnity) {
        $plan.Problems += "maps.json says the maps were built with Unity '$($json.pack.unity)', not $($script:MapsUnity)"
    }

    $ship = New-Object System.Collections.Generic.List[string]
    $ship.Add('maps.json')
    $named = @{}   # every file maps.json names, so a stray bundle can be told apart

    # One file maps.json names: it must be there with exactly the size and hash it says.
    $checkFile = {
        param($entry, [string]$owner)
        $name = [string]$entry.file
        if ($name -cnotmatch '^[A-Za-z0-9_][A-Za-z0-9._-]*\z') {
            $plan.Problems += "${owner}: file name '$name' is not a plain file name"; return $null
        }
        if ($named.ContainsKey($name)) { $plan.Problems += "${owner}: $name is named twice in maps.json"; return $null }
        $named[$name] = $true
        $path = Join-Path $root $name
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { $plan.Problems += "${owner}: $name is missing"; return $null }
        $len = (Get-Item -LiteralPath $path).Length
        if ($len -ne [long]$entry.bytes) { $plan.Problems += "${owner}: $name is $len bytes, maps.json says $($entry.bytes)"; return $null }
        $sha = Get-MapsSha256 $path
        if ($sha -ne ([string]$entry.sha256).ToLowerInvariant()) { $plan.Problems += "${owner}: $name does not match its SHA-256 in maps.json"; return $null }
        $ship.Add($name)
        return $name
    }

    if (-not $json.shared -or -not $json.shared.file) { $plan.Problems += "maps.json has no shared bundle" }
    else { $plan.Shared = & $checkFile $json.shared 'shared' }

    $ids = @{}
    $maps = @($json.maps)
    if ($maps.Count -eq 0) { $plan.Problems += "maps.json lists no maps" }
    foreach ($m in $maps) {
        $id = [string]$m.id
        # Developer maps (_spike, _example) are for test copies only, and stock and random are picks, not maps.
        if ($id -cnotmatch '^[a-z0-9_]{1,32}\z' -or $id -eq 'stock' -or $id -eq 'random' -or $id.StartsWith('_')) {
            $plan.Problems += "map '$id' has an ID that cannot ship (a-z, 0-9 and _, 1 to 32, not stock or random, not a developer map starting with _)"
            continue
        }
        if ($ids.ContainsKey($id)) { $plan.Problems += "map '$id' is listed twice"; continue }
        $ids[$id] = $true
        $own = @()
        $files = @($m.files)
        if ($files.Count -eq 0) { $plan.Problems += "map '$id' lists no files" }
        foreach ($f in $files) { $n = & $checkFile $f "map '$id'"; if ($n) { $own += $n } }
        if ($m.thumb) {
            $thumb = "thumbs/$($m.thumb)"
            if ($thumb -cnotmatch $script:MapsPathPattern -or $thumb -notmatch '\.jpg\z') {
                $plan.Problems += "map '$id': thumbnail '$($m.thumb)' is not a plain .jpg name"
            } elseif (Test-Path -LiteralPath (Join-Path $root $thumb) -PathType Leaf) {
                $ship.Add($thumb); $own += $thumb
                $tl = (Get-Item -LiteralPath (Join-Path $root $thumb)).Length
                if ($tl -gt 150KB) { $plan.Notes += "map '$id': thumbnail is $([math]::Round($tl/1KB)) KB (budget 150 KB)" }
            } else {
                $plan.Notes += "map '$id': no $thumb - the picker shows a plain card"
            }
        }
        $plan.Maps += [pscustomobject]@{ Id = $id; Files = $own }
    }

    # The credits and licence texts go with the maps whenever they exist.
    if (Test-Path -LiteralPath (Join-Path $root 'CREDITS.txt') -PathType Leaf) { $ship.Add('CREDITS.txt') }
    else { $plan.Notes += "no CREDITS.txt in the maps build folder" }
    $lic = Join-Path $root 'licenses'
    if (Test-Path -LiteralPath $lic -PathType Container) {
        foreach ($t in @(Get-ChildItem -LiteralPath $lic -File -Filter '*.txt')) { $ship.Add("licenses/$($t.Name)") }
    }

    # Everything else in the folder: Unity's own .manifest files, the folder-named index bundle it
    # writes, the build's fragments and reports. Left out. But a bundle of ours that maps.json does not
    # name is a leftover from an earlier build, and shipping a folder that holds one would mean the
    # build folder is not what maps.json describes, so that stops it.
    $left = 0
    foreach ($f in @(Get-ChildItem -LiteralPath $root -Recurse -File -Force)) {
        $rel = $f.FullName.Substring($root.Length + 1).Replace('\', '/')
        if ($ship.Contains($rel)) { continue }
        if ($rel -notmatch '/' -and $rel -like 'lb8p_*' -and $rel -notlike '*.manifest' -and -not $named.ContainsKey($rel)) {
            $plan.Problems += "$rel is a bundle maps.json does not name (a leftover from an earlier build?)"
            continue
        }
        $left++
    }
    if ($left) { $plan.Notes += "$left build file(s) left out (Unity manifests, fragments, reports)" }
    foreach ($rel in $ship) {
        if ($rel -cnotmatch $script:MapsPathPattern) { $plan.Problems += "'$rel' is not a path the maps folder may hold" }
    }
    $plan.Files = @($ship)
    return $plan
}

<# Write release.txt into a staged maps folder: every file in it, with its SHA-256 and size, for $Version. #>
function Write-MapsRelease([string]$Folder, [string]$Version) {
    if ($Version -notmatch '^\d+\.\d+\.\d+\z') { throw "release.txt needs a three-part version, not '$Version'" }
    $root = (Get-Item -LiteralPath $Folder).FullName.TrimEnd('\')
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add("# Liar's Bar: Fully Loaded - the custom maps of v$Version. Written by package.ps1; the mod and its")
    $lines.Add("# installers check this folder against it. Each file line: SHA-256, size in bytes, path.")
    $lines.Add('format 1')
    $lines.Add("mod $Version")
    foreach ($f in @(Get-ChildItem -LiteralPath $root -Recurse -File -Force | Sort-Object FullName)) {
        $rel = $f.FullName.Substring($root.Length + 1).Replace('\', '/')
        if ($rel -eq $script:MapsReleaseName) { continue }
        if ($rel -cnotmatch $script:MapsPathPattern) { throw "'$rel' is not a path the maps folder may hold" }
        $lines.Add("file $(Get-MapsSha256 $f.FullName) $($f.Length) $rel")
    }
    # LF and no byte order mark: install.sh reads it with bash's read.
    [IO.File]::WriteAllText((Join-Path $root $script:MapsReleaseName), (($lines -join "`n") + "`n"),
                            (New-Object Text.UTF8Encoding $false))
}

<#
  How big a finished zip is, against the size the in-game updater refuses. Returns an object with:
    Level - 'ok', 'near' (from $MapsZipNear on) or 'over' (more than $MapsZipCap: it must not ship)
    Text  - one line saying so
    Lines - for 'near' and 'over': the biggest files in the zip, the ones to look at first
#>
function Get-MapsZipSize([string]$Zip) {
    $len = (Get-Item -LiteralPath $Zip).Length
    $mib = { param($b) ([double]$b / 1MB).ToString('N1', [Globalization.CultureInfo]::InvariantCulture) }
    $r = [pscustomobject]@{ Bytes = $len; Level = 'ok'; Text = "the zip is $(& $mib $len) MiB of the $($script:MapsZipCap / 1MB) MiB the in-game updater takes"; Lines = @() }
    if ($len -le $script:MapsZipNear) { return $r }
    if ($len -gt $script:MapsZipCap) {
        $r.Level = 'over'
        $r.Text = "the zip is $(& $mib $len) MiB: every in-game updater refuses more than $($script:MapsZipCap / 1MB) MiB, so $(& $mib ($len - $script:MapsZipCap)) MiB have to go"
    } else {
        $r.Level = 'near'
        $r.Text = "the zip is $(& $mib $len) MiB, only $(& $mib ($script:MapsZipCap - $len)) MiB under the $($script:MapsZipCap / 1MB) MiB the in-game updater refuses"
    }
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($Zip)
    try {
        $r.Lines = @($z.Entries | Sort-Object CompressedLength -Descending | Select-Object -First 8 |
            ForEach-Object { '{0,7} MiB  {1}' -f (& $mib $_.CompressedLength), $_.FullName })
    } finally { $z.Dispose() }
    return $r
}

<#
  Check the maps folder inside a finished zip. Returns an object with:
    Present  - whether the zip has a maps folder at all
    Problems - why it must not ship
    Report   - lines saying what each map adds to the zip
#>
function Test-MapsZip([string]$Zip, [string]$Version) {
    $r = [pscustomobject]@{ Present = $false; Problems = @(); Report = @() }
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($Zip)
    try {
        $entries = @{}
        foreach ($e in $z.Entries) {
            if ($e.FullName.StartsWith($script:MapsZipPrefix, [StringComparison]::Ordinal) -and -not $e.FullName.EndsWith('/')) {
                $entries[$e.FullName.Substring($script:MapsZipPrefix.Length)] = $e
            }
        }
        if ($entries.Count -eq 0) { return $r }
        $r.Present = $true

        $relEntry = $entries[$script:MapsReleaseName]
        if (-not $relEntry) { $r.Problems += "the zip's maps folder has no $($script:MapsReleaseName)"; return $r }
        $sr = New-Object IO.StreamReader($relEntry.Open())
        try { $text = $sr.ReadToEnd() } finally { $sr.Dispose() }

        $listed = @{}
        $mod = $null
        foreach ($line in ($text -split "`n")) {
            if ($line -eq '' -or $line.StartsWith('#')) { continue }
            $w = $line.Split(' ')
            if ($w[0] -eq 'format' -and $w.Count -eq 2) { if ($w[1] -ne '1') { $r.Problems += "release.txt format $($w[1])" } }
            elseif ($w[0] -eq 'mod' -and $w.Count -eq 2) { $mod = $w[1] }
            elseif ($w[0] -eq 'file' -and $w.Count -eq 4) { $listed[$w[3]] = @{ Sha = $w[1]; Bytes = [long]$w[2] } }
            else { $r.Problems += "release.txt has a line it cannot read: $line" }
        }
        if ($mod -ne $Version) { $r.Problems += "release.txt is for v$mod, the zip's plugin is v$Version" }

        foreach ($name in $entries.Keys) {
            if ($name -eq $script:MapsReleaseName) { continue }
            $want = $listed[$name]
            if (-not $want) { $r.Problems += "$name is in the zip's maps folder but not in release.txt"; continue }
            $e = $entries[$name]
            if ($e.Length -ne $want.Bytes) { $r.Problems += "$name is $($e.Length) bytes, release.txt says $($want.Bytes)"; continue }
            $s = $e.Open()
            try { $sha = Get-MapsStreamSha256 $s } finally { $s.Dispose() }
            if ($sha -ne $want.Sha) { $r.Problems += "$name does not match its SHA-256 in release.txt" }
        }
        foreach ($name in $listed.Keys) {
            if (-not $entries.ContainsKey($name)) { $r.Problems += "release.txt lists $name, which is not in the zip" }
        }

        # maps.json against the files: every bundle it names is in the zip with the hash it says.
        $idx = $entries['maps.json']
        if (-not $idx) { $r.Problems += "the zip's maps folder has no maps.json"; return $r }
        $sr = New-Object IO.StreamReader($idx.Open(), [Text.Encoding]::UTF8)
        try { $json = $sr.ReadToEnd() | ConvertFrom-Json } finally { $sr.Dispose() }
        $sizeOf = { param($n) if ($entries.ContainsKey($n)) { $entries[$n].CompressedLength } else { 0 } }
        $check = {
            param($f, $owner)
            $w = $listed[[string]$f.file]
            if (-not $w) { $r.Problems += "${owner}: maps.json names $($f.file), which is not in the zip" }
            elseif ($w.Sha -ne ([string]$f.sha256).ToLowerInvariant() -or $w.Bytes -ne [long]$f.bytes) {
                $r.Problems += "${owner}: $($f.file) in the zip does not match maps.json"
            }
        }
        & $check $json.shared 'shared'
        $shared = & $sizeOf ([string]$json.shared.file)
        $r.Report += ('{0,-24} {1,7:N1} MB in the zip' -f 'shared bundle', ($shared / 1MB))
        foreach ($m in @($json.maps)) {
            $sum = 0
            foreach ($f in @($m.files)) { & $check $f "map '$($m.id)'"; $sum += & $sizeOf ([string]$f.file) }
            if ($m.thumb) { $sum += & $sizeOf "thumbs/$($m.thumb)" }
            $flag = if ($sum -gt $script:MapsBudgetBytes) { "   OVER the $([math]::Round($script:MapsBudgetBytes/1MB)) MB budget" } else { '' }
            $r.Report += ('{0,-24} {1,7:N1} MB in the zip{2}' -f "map $($m.id)", ($sum / 1MB), $flag)
        }
        $all = 0; foreach ($e in $entries.Values) { $all += $e.CompressedLength }
        $r.Report += ('{0,-24} {1,7:N1} MB in the zip ({2} files)' -f 'the whole maps folder', ($all / 1MB), $entries.Count)
    } finally { $z.Dispose() }
    return $r
}
