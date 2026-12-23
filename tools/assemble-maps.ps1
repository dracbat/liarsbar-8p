<#
.SYNOPSIS
  Assembles the maps folder the mod reads (LiarsBar8P.Maps: maps.json and its files) from map builds.

.DESCRIPTION
  tools\build-maps.ps1 runs this after a build; it can also be run on its own. It reads one or more build
  folders and writes one finished folder that package.ps1 ships and the mod's registry reads
  (src\LiarsBar8P\Maps\MapDefinition.cs, maps.json format 1):

    maps.json      format 1; pack (version, Unity, HDRP); game (the fingerprint the registry compares:
                   qualityAssets, qualityProbes, litKeywords, unlitKeywords, litSets, graphics); shared
                   (lb8p_shared); maps (one entry per map, with files, hash, origin and every other field)
    lb8p_*         the shared bundle and each map's bundles, byte for byte as the build made them
    thumbs/<id>.jpg     each map's picture, when there is one (-Thumbs, or the build folder's thumbs\).
                   Pictures are never kept in the repo: release.ps1 refuses to publish any .jpg outside
                   docs\images, and a picture made from an in-game shot shows the game
    CREDITS.txt    maps\CREDITS.md, when there is one; licenses\*.txt from maps\licenses\
    release.txt    every file with its SHA-256 and size, for the mod version (as package.ps1 writes it)

  A build folder is either MapBuild's output (fragments\<id>.json, fragments\_shared.json and
  build-report.txt, which must say RESULT: OK; the maps taken are the ones that build made), or the
  first spike's (spike.json; its human fields come from the maps\defs file whose root it names).
  Every file is checked against its SHA-256 and size, and every map's hash (FNV-1a over its version
  and its files' SHA-256, MapBuild.Fnv) is recomputed. The fingerprint comes from the base bar's data in
  maps\unity-tools\BaseBars\ (measured in the game), never from the build.

  Every map's two bundles are checked against budgets.zipMB in its maps\defs file (the size they take in the
  release zip); over it nothing is assembled (with -Dev it is only said). The last lines give each map's size
  and the sum of all.

  Developer maps (IDs starting with _) never go into the release folder: with -Dev they are allowed,
  and the default output moves to dist\maps-dev\LiarsBar8P.Maps, for test copies only.

.PARAMETER From        Build folders (MapBuild's -out, or the spike's variant folder).
.PARAMETER Maps        Map IDs to take, comma-separated. Default: every map the given builds made.
.PARAMETER Out         The folder to write. Default dist\LiarsBar8P.Maps (package.ps1's default), or
                       dist\maps-dev\LiarsBar8P.Maps with -Dev. Replaced as a whole.
.PARAMETER SharedFrom  The build folder whose lb8p_shared to use. Default: when the builds' copies differ, the first that
                       holds every shader variant of ours (LB8P/*) the maps' materials use. The one named is checked too.
.PARAMETER Thumbs      A folder of pictures (<thumb> names) to look in before the build folder's own thumbs\.
.PARAMETER Version     The mod version for pack.version and release.txt. Default: the csproj's.
.PARAMETER Hdrp        The HDRP version the maps were built with (pack.hdrp). Default 14.0.11.
.PARAMETER Dev         Allow developer maps (test copies only).

.EXAMPLE
  .\tools\assemble-maps.ps1 -From D:\lb8p-maps-unity\Build\maps
.EXAMPLE
  .\tools\assemble-maps.ps1 -Dev -From D:\lb8p-maps-unity\Build\maps,D:\lb8p-maps-unity\Build\spike\b -SharedFrom D:\lb8p-maps-unity\Build\spike\b
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string[]]$From,
    [string]$Maps = '',
    [string]$Out = '',
    [string]$SharedFrom = '',
    [string]$Thumbs = '',
    [string]$Version = '',
    [string]$Hdrp = '14.0.11',
    [switch]$Dev
)
$ErrorActionPreference = 'Stop'
$Repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
. (Join-Path $PSScriptRoot 'maps-release.ps1')

$problems = New-Object System.Collections.Generic.List[string]
function Fail([string]$s) { $problems.Add($s) }
function Stop-IfProblems {
    if ($problems.Count) {
        Write-Host 'The maps folder was not assembled:' -ForegroundColor Red
        $problems | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
        exit 1
    }
}

if (-not ('LB8P.MapsFnv' -as [type])) {
    Add-Type -TypeDefinition @'
namespace LB8P {
    public static class MapsFnv {
        // MapBuild.Fnv and MapIndex.HashOf: FNV-1a 32 over UTF-8 of the version then every file's SHA-256.
        public static string Of(string text) {
            uint h = 2166136261;
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(text)) { h ^= b; h *= 16777619; }
            return h.ToString("x8");
        }
    }
}
'@
}

# ------------------------------------------------------------------ a small JSON writer
# Windows PowerShell's ConvertTo-Json cuts deep objects and can wrap arrays; this one writes exactly
# what it is given, in order, numbers in the invariant culture.
function Write-JsonValue($v, [int]$indent) {
    $pad = '  ' * $indent
    $inner = '  ' * ($indent + 1)
    if ($null -eq $v) { return 'null' }
    if ($v -is [bool]) { return $(if ($v) { 'true' } else { 'false' }) }
    if ($v -is [string]) { return Write-JsonString $v }
    if ($v -is [double] -or $v -is [single]) { return ([double]$v).ToString('R', [Globalization.CultureInfo]::InvariantCulture) }
    if ($v -is [decimal] -or $v -is [int] -or $v -is [long] -or $v -is [int16] -or $v -is [byte] -or $v -is [uint32] -or $v -is [uint64]) {
        return ([IFormattable]$v).ToString($null, [Globalization.CultureInfo]::InvariantCulture)
    }
    if ($v -is [Collections.IDictionary]) {
        if ($v.Count -eq 0) { return '{}' }
        $parts = foreach ($k in $v.Keys) { "$inner$(Write-JsonString ([string]$k)): $(Write-JsonValue $v[$k] ($indent + 1))" }
        return "{`n" + ($parts -join ",`n") + "`n$pad}"
    }
    if ($v -is [Management.Automation.PSCustomObject]) {
        $props = @($v.PSObject.Properties)
        if ($props.Count -eq 0) { return '{}' }
        $parts = foreach ($p in $props) { "$inner$(Write-JsonString $p.Name): $(Write-JsonValue $p.Value ($indent + 1))" }
        return "{`n" + ($parts -join ",`n") + "`n$pad}"
    }
    if ($v -is [Collections.IEnumerable]) {
        $items = @($v)
        if ($items.Count -eq 0) { return '[]' }
        $simple = -not ($items | Where-Object { $_ -is [Collections.IDictionary] -or $_ -is [Management.Automation.PSCustomObject] -or ($_ -is [Collections.IEnumerable] -and $_ -isnot [string]) })
        if ($simple) { return '[' + (($items | ForEach-Object { Write-JsonValue $_ 0 }) -join ', ') + ']' }
        $parts = foreach ($i in $items) { "$inner$(Write-JsonValue $i ($indent + 1))" }
        return "[`n" + ($parts -join ",`n") + "`n$pad]"
    }
    throw "the JSON writer has no rule for a $($v.GetType().FullName)"
}

function Write-JsonString([string]$s) {
    $b = New-Object System.Text.StringBuilder
    [void]$b.Append('"')
    foreach ($ch in $s.ToCharArray()) {
        switch ($ch) {
            '"' { [void]$b.Append('\"') }
            '\' { [void]$b.Append('\\') }
            "`n" { [void]$b.Append('\n') }
            "`r" { [void]$b.Append('\r') }
            "`t" { [void]$b.Append('\t') }
            default {
                if ([int]$ch -lt 0x20) { [void]$b.Append(('\u{0:x4}' -f [int]$ch)) } else { [void]$b.Append($ch) }
            }
        }
    }
    [void]$b.Append('"')
    return $b.ToString()
}

function Read-Json([string]$path) { [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8) | ConvertFrom-Json }

# A property of a parsed JSON object, or $null. The comma keeps an array an array: returned bare, an
# empty one would come back as $null and a one-item one as its item.
function Get-Prop($o, [string]$name) {
    if ($null -eq $o) { return $null }
    $p = $o.PSObject.Properties[$name]
    if ($p) { return , $p.Value } else { return $null }
}

# ------------------------------------------------------------------ the inputs
if (-not $Version) {
    $csproj = [IO.File]::ReadAllText((Join-Path $Repo 'src\LiarsBar8P\LiarsBar8P.csproj'))
    $m = [regex]::Match($csproj, '<Version>([^<]+)</Version>')
    if (-not $m.Success) { throw 'no <Version> in src\LiarsBar8P\LiarsBar8P.csproj' }
    $Version = $m.Groups[1].Value
}
if ($Version -notmatch '^\d+\.\d+\.\d+\z') { throw "the mod version must have three parts, not '$Version'" }
$releaseOut = Join-Path $Repo "dist\$MapsFolderName"
if (-not $Out) { $Out = if ($Dev) { Join-Path $Repo "dist\maps-dev\$MapsFolderName" } else { $releaseOut } }
$Out = [IO.Path]::GetFullPath($Out)
if ($Dev -and $Out -eq [IO.Path]::GetFullPath($releaseOut)) {
    throw "developer maps never go into $releaseOut (package.ps1 ships that folder); leave -Out out or name another folder"
}
$want = @($Maps -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })

# The base bars' measured data (BaseBars\*.json), by the scene name a map names as its base.
$bases = @{}
foreach ($f in @(Get-ChildItem -LiteralPath (Join-Path $Repo 'maps\unity-tools\BaseBars') -Filter '*.json' -File)) {
    $b = Read-Json $f.FullName
    if ($b.base) { $bases[[string]$b.base] = $b }
}
# The definitions, for the spike's human fields (by the root they name).
$defsByRoot = @{}
$budgets = @{}   # map ID -> budgets.zipMB
foreach ($f in @(Get-ChildItem -LiteralPath (Join-Path $Repo 'maps\defs') -Filter '*.json' -File)) {
    if ($f.Name -eq '_schema.json') { continue }
    $d = Read-Json $f.FullName
    if ($d.root) { $defsByRoot[[string]$d.root] = $d }
    if ($d.id) { $z = Get-Prop (Get-Prop $d 'budgets') 'zipMB'; $budgets[[string]$d.id] = if ($null -ne $z) { [double]$z } else { 20.0 } }   # 20: MapDef's own default
}
# What a bundle takes in the release zip: as the build measured it, else (older builds) its whole size, which LZMA leaves about the same.
function Get-ZipBytes($entry) { if ($entry.Contains('zipBytes')) { return [long]$entry.zipBytes } else { return [long]$entry.bytes } }
function Format-MiB([double]$bytes) { return ($bytes / 1MB).ToString('0.00', [Globalization.CultureInfo]::InvariantCulture) + ' MB' }

# One file a map or the pack names: there, with the size and SHA-256 its entry says.
function Test-BuildFile($entry, [string]$dir, [string]$owner) {
    $name = [string](Get-Prop $entry 'file')
    if ($name -cnotmatch '^[A-Za-z0-9_][A-Za-z0-9._-]*\z') { Fail "${owner}: '$name' is not a plain file name"; return $null }
    $path = Join-Path $dir $name
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { Fail "${owner}: $name is missing from $dir"; return $null }
    $len = (Get-Item -LiteralPath $path).Length
    if ($len -ne [long](Get-Prop $entry 'bytes')) { Fail "${owner}: $name is $len bytes, the build says $(Get-Prop $entry 'bytes')"; return $null }
    $sha = Get-MapsSha256 $path
    if ($sha -ne ([string](Get-Prop $entry 'sha256')).ToLowerInvariant()) { Fail "${owner}: $name does not match the SHA-256 the build recorded"; return $null }
    $o = [ordered]@{ file = $name; bytes = [long]$len; sha256 = $sha }
    $zb = Get-Prop $entry 'zipBytes'
    if ($null -ne $zb) { $o.zipBytes = [long]$zb }
    return [pscustomobject]@{ Entry = $o; Path = $path }
}

# A shader variant as text: the shader and its keywords in order (a material of maps.json, or a line of _shared.json).
function Get-VariantKey($m) {
    $all = Get-Prop $m 'keywords'
    $kws = [string[]]@($all | Where-Object { $_ })
    [Array]::Sort($kws, [StringComparer]::Ordinal)
    return "$(Get-Prop $m 'shader') [$($kws -join ',')]"
}

$found = New-Object System.Collections.Generic.List[object]    # Id, Def (ordered), Files (Test-BuildFile results), Dir, Unity
$shareds = New-Object System.Collections.Generic.List[object]  # Dir, File (Test-BuildFile result), Holds (variant keys, or $null)
foreach ($dir in $From) {
    if (-not (Test-Path -LiteralPath $dir -PathType Container)) { Fail "no build folder at $dir"; continue }
    $dir = (Get-Item -LiteralPath $dir).FullName.TrimEnd('\')
    $frag = Join-Path $dir 'fragments'
    $spike = Join-Path $dir 'spike.json'
    if (Test-Path -LiteralPath $frag -PathType Container) {
        # MapBuild's output. Its report says which maps this build made and whether it passed.
        $report = Join-Path $dir 'build-report.txt'
        if (-not (Test-Path -LiteralPath $report)) { Fail "$dir has no build-report.txt"; continue }
        $lines = @(Get-Content -LiteralPath $report)
        $head = [regex]::Match($lines[0], 'Unity (\S+), maps: (.*)$')
        if (-not $head.Success) { Fail "${dir}: build-report.txt's first line names no Unity version and maps"; continue }
        if (-not ($lines -contains 'RESULT: OK')) { Fail "${dir}: the build did not pass (build-report.txt has no 'RESULT: OK')"; continue }
        if (-not ($lines -contains 'packing: LZMA')) {
            Write-Warning "${dir}: not packed with LZMA (built with -Lz4, or by older tools). Fine for a trial; a release needs a build without it, or the zip gets too big."
        }
        $unity = $head.Groups[1].Value
        $built = @($head.Groups[2].Value -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        $sf = Join-Path $frag '_shared.json'
        if (Test-Path -LiteralPath $sf) {
            $s = Test-BuildFile (Get-Prop (Read-Json $sf) 'shared') $dir "the shared bundle of $dir"
            # The variants of our own shaders it holds; builds of older tools do not say ($null).
            $vs = Get-Prop (Read-Json $sf) 'variants'
            $holds = if ($null -eq $vs) { $null } else { , @($vs | ForEach-Object { Get-VariantKey $_ }) }
            if ($s) { $shareds.Add([pscustomobject]@{ Dir = $dir; File = $s; Holds = $holds }) }
        } else { Fail "${dir}: no fragments\_shared.json" }
        foreach ($id in $built) {
            $fp = Join-Path $frag "$id.json"
            if (-not (Test-Path -LiteralPath $fp)) { Fail "${dir}: the build made '$id' but wrote no fragments\$id.json"; continue }
            $f = Read-Json $fp
            if ([string]$f.id -cne $id) { Fail "${dir}: fragments\$id.json is for '$($f.id)'"; continue }
            $found.Add([pscustomobject]@{ Id = $id; Def = $f; Dir = $dir; Unity = $unity; Kind = 'MapBuild' })
        }
    } elseif (Test-Path -LiteralPath $spike -PathType Leaf) {
        # The first spike's output: one map, its bundles and the shared one; its definition's human
        # fields come from maps\defs (the one whose root the spike names).
        $s = Read-Json $spike
        $def = $defsByRoot[[string]$s.root]
        if (-not $def) { Fail "${dir}: no maps\defs file names the root '$($s.root)'"; continue }
        $byName = @{}
        foreach ($x in @($s.files)) { $byName[[string]$x.name] = $x }
        $sharedName = 'lb8p_shared'
        if ($byName.ContainsKey($sharedName)) {
            $e = [pscustomobject]@{ file = $sharedName; bytes = $byName[$sharedName].bytes; sha256 = $byName[$sharedName].sha256 }
            $r = Test-BuildFile $e $dir "the shared bundle of $dir"
            if ($r) { $shareds.Add([pscustomobject]@{ Dir = $dir; File = $r; Holds = $null }) }
        }
        # Assets first, then the scene: MapBuild's order.
        $bundles = @(@($s.bundles) | Where-Object { $_ -ne $sharedName } | Sort-Object { if ($_ -like '*_assets') { 0 } else { 1 } })
        $files = foreach ($n in $bundles) {
            if (-not $byName.ContainsKey($n)) { Fail "${dir}: spike.json lists the bundle $n but not its file"; continue }
            [pscustomobject]@{ file = $n; bytes = $byName[$n].bytes; sha256 = $byName[$n].sha256 }
        }
        $o = [ordered]@{}
        foreach ($p in $def.PSObject.Properties) { if ($p.Name -notin @('budgets', 'dev')) { $o[$p.Name] = $p.Value } }
        $o.scene = [string]$s.scenePath
        $o.root = [string]$s.root
        $o.files = @($files)
        $o.origin = [ordered]@{
            pos = @([math]::Round([double]$s.origin.x, 4), [math]::Round([double]$s.origin.y, 4), [math]::Round([double]$s.origin.z, 4))
            yaw = [math]::Round([double]$s.origin.yaw, 3); posTol = 0.01; yawTol = 0.5
        }
        $o.materials = @(@($s.materials) | ForEach-Object {
            [ordered]@{ name = $_.name; bundle = $_.bundle; shader = $_.shader; keywords = @($_.keywords); queue = [int]$_.renderQueue }
        })
        $o.stats = [ordered]@{ lightmaps = $s.lightmaps; lightProbes = $s.lightProbes; reflectionProbes = $s.reflectionProbes; staticBatchMeshes = $s.staticBatchMeshes }
        $found.Add([pscustomobject]@{ Id = [string]$def.id; Def = [pscustomobject]$o; Dir = $dir; Unity = [string]$s.unity; Kind = 'spike' })
    } else {
        Fail "$dir is not a map build (no fragments\ and no spike.json)"
    }
}
Stop-IfProblems

# ------------------------------------------------------------------ which maps
$take = New-Object System.Collections.Generic.List[object]
$seen = @{}
foreach ($m in $found) {
    if ($want.Count -and $want -notcontains $m.Id) { continue }
    if ($seen.ContainsKey($m.Id)) { Fail "'$($m.Id)' is in two builds ($($seen[$m.Id]) and $($m.Dir)); name one with -From"; continue }
    $seen[$m.Id] = $m.Dir
    if ($m.Id -cnotmatch '^[a-z0-9_]{1,32}\z' -or $m.Id -eq 'stock' -or $m.Id -eq 'random') { Fail "'$($m.Id)' is not a map ID"; continue }
    if ($m.Id.StartsWith('_') -and -not $Dev) { Fail "'$($m.Id)' is a developer map: it never goes into the release folder (use -Dev for a test copy's folder)"; continue }
    $take.Add($m)
}
foreach ($w in $want) { if (-not $seen.ContainsKey($w)) { Fail "'$w' is not in any of the given builds" } }
if ($take.Count -eq 0 -and $problems.Count -eq 0) { Fail 'no maps to assemble' }
Stop-IfProblems

# One Unity for the whole folder, and the one the game runs.
$unities = @($take | ForEach-Object { $_.Unity } | Sort-Object -Unique)
if ($unities.Count -ne 1) { Fail "the builds were made with different Unity versions: $($unities -join ', ')" }
elseif ($unities[0] -ne $MapsUnity) { Fail "the maps were built with Unity $($unities[0]), not $MapsUnity (the game's)" }

# One shared bundle. The maps' own bundles depend on it by name, so every map must be loadable with it: it has to
# hold every variant of our own shaders that a map's material asks for, or the game draws that material magenta.
# Maps built in different projects can bring different copies (a shader only one of them has).
$needs = [ordered]@{}   # variant -> the maps that use it
foreach ($m in $take) {
    $mats = Get-Prop $m.Def 'materials'
    foreach ($x in $mats) {
        if ([string](Get-Prop $x 'shader') -clike 'LB8P/*') { $k = Get-VariantKey $x; if (-not $needs.Contains($k)) { $needs[$k] = @() }; if ($needs[$k] -notcontains $m.Id) { $needs[$k] += $m.Id } }
    }
}
function Get-Lacking($s) { return , @($needs.Keys | Where-Object { $s.Holds -cnotcontains $_ }) }
function Get-LackingText($s) { return ((Get-Lacking $s) | ForEach-Object { "$_ for $($needs[$_] -join ', ')" }) -join '; ' }
$shared = $null
$distinct = @($shareds | Group-Object { $_.File.Entry.sha256 })
if ($SharedFrom) {
    $sfDir = (Get-Item -LiteralPath $SharedFrom).FullName.TrimEnd('\')
    $shared = $shareds | Where-Object { $_.Dir -eq $sfDir } | Select-Object -First 1
    if (-not $shared) { Fail "-SharedFrom $SharedFrom is not one of the -From builds with a shared bundle" }
    elseif ($null -ne $shared.Holds -and (Get-Lacking $shared).Count) { Fail "the shared bundle of $SharedFrom lacks $(Get-LackingText $shared)" }
} elseif ($shareds.Count -eq 0) { Fail 'none of the builds has a shared bundle (lb8p_shared)' }
else {
    $shared = $shareds | Where-Object { $null -ne $_.Holds -and (Get-Lacking $_).Count -eq 0 } | Select-Object -First 1
    if (-not $shared -and $distinct.Count -eq 1 -and $null -eq $shareds[0].Holds) { $shared = $shareds[0] }
    if (-not $shared) {
        $why = ($shareds | ForEach-Object { "$($_.Dir): $(if ($null -eq $_.Holds) { 'built by older tools, does not say what it holds' } else { "lacks $(Get-LackingText $_)" })" }) -join '; '
        Fail "no shared bundle here is known to hold every shader variant the maps use. $why. Build lb8p_shared once in a project that has all our shaders and the maps' materials that use them, or, for older builds, name one with -SharedFrom"
    } elseif ($distinct.Count -gt 1) { Write-Host "  note: the builds' shared bundles differ; taking the one from $($shared.Dir), which holds all $($needs.Count) variants the maps use" -ForegroundColor Yellow }
}
if ($shared -and $null -eq $shared.Holds -and $needs.Count) { Write-Warning "the shared bundle of $($shared.Dir) was built by older tools and does not say which shader variants it holds; not checked: $($needs.Keys -join '; ')" }

# The fingerprint, from the base bar's measured data (one base for the whole folder: the registry
# compares one game block against the running game).
$baseNames = @($take | ForEach-Object { [string]$_.Def.base } | Sort-Object -Unique)
$baseBar = $null
if ($baseNames.Count -ne 1) { Fail "the maps are over different base bars ($($baseNames -join ', ')); one folder has one fingerprint" }
elseif (-not $bases.ContainsKey($baseNames[0])) { Fail "no maps\unity-tools\BaseBars data for the base bar '$($baseNames[0])'" }
else { $baseBar = $bases[$baseNames[0]] }
Stop-IfProblems

$litSets = @($baseBar.keywordSets.'HDRP/Lit').Count
$game = [ordered]@{
    qualityAssets = @($baseBar.quality.assets)
    qualityProbes = @($baseBar.probes.modeByQuality)
    litKeywords   = [int]$baseBar.shaders.litKeywordCount
    unlitKeywords = [int]$baseBar.shaders.unlitKeywordCount
    litSets       = [int]$litSets
    graphics      = @('Direct3D11')
}
if ($game.qualityAssets.Count -eq 0) { Fail 'the base bar data names no quality assets' }
if ($game.qualityProbes.Count -ne $game.qualityAssets.Count) { Fail 'the base bar data has a probe system for each quality level only partly' }
if ($game.litKeywords -le 0 -or $game.unlitKeywords -le 0 -or $game.litSets -le 0) { Fail 'the base bar data lacks the shader keyword counts' }

# ------------------------------------------------------------------ every map's entry
$entries = New-Object System.Collections.Generic.List[object]
$copy = New-Object System.Collections.Generic.List[object]   # Path, Rel
$copy.Add([pscustomobject]@{ Path = $shared.File.Path; Rel = $shared.File.Entry.file })
$names = @{ ([string]$shared.File.Entry.file) = 'the shared bundle' }
foreach ($m in $take) {
    $d = $m.Def
    $owner = "map '$($m.Id)'"
    $files = @(); $zip = 0
    foreach ($f in @($d.files)) {
        $r = Test-BuildFile $f $m.Dir $owner
        if (-not $r) { continue }
        if ($names.ContainsKey($r.Entry.file)) { Fail "${owner}: $($r.Entry.file) is also $($names[$r.Entry.file])'s"; continue }
        $names[$r.Entry.file] = $owner
        $files += $r
        $zip += Get-ZipBytes $r.Entry
    }
    $budget = $budgets[$m.Id]
    if ($budget -and $zip -gt $budget * 1MB) {
        $over = "${owner}: its bundles take $(Format-MiB $zip) in the zip, over its budget of $budget MB (budgets.zipMB in maps\defs\$($m.Id).json)"
        if ($Dev) { Write-Warning $over } else { Fail $over }
    }
    if ($files.Count -eq 0) { Fail "${owner} has no files"; continue }
    if ($files.Count -ne @($d.files).Count) { continue }   # a file was refused above; its hash would only say so again
    $ver = [int]$d.version
    if ($ver -lt 1) { Fail "${owner} has no version"; continue }
    $hash = [LB8P.MapsFnv]::Of("$ver" + (($files | ForEach-Object { $_.Entry.sha256 }) -join ''))
    if ($m.Kind -eq 'MapBuild' -and ([string]$d.hash).ToLowerInvariant() -ne $hash) {
        Fail "${owner}: the build's hash $($d.hash) is not the one its version and files give ($hash)"; continue
    }

    # The entry in the order design section 1.3 shows; any other field the build wrote is kept after them.
    $root = [string]$d.root
    $suffix = if ($root.StartsWith('MAP_')) { $root.Substring(4) } else { $m.Id }
    # Blocks a definition may leave out get the framework's defaults, written out so the folder says
    # what the loader will do (the spike's definition has no lighting, tiers or audio).
    $defaults = @{
        needs    = @()
        lighting = [ordered]@{ probes = "LP_$suffix"; barApv = 'keep'; keepKeyLight = $true; volumePriority = 100 }
        tiers    = [ordered]@{ medium = 'Tier_MediumUp'; high = 'Tier_HighOnly'; lowForceLod = 1 }
        audio    = [ordered]@{ mixerFrom = [string]$baseBar.audio.mixerFrom; oneShots = @() }
        fx       = @()
    }
    $e = [ordered]@{}
    $e.id = $m.Id
    $e.version = $ver
    $e.hash = $hash
    foreach ($k in @('name', 'description', 'thumb', 'base', 'needs', 'files', 'scene', 'root', 'origin', 'table', 'clear',
                     'cameras', 'lighting', 'tiers', 'audio', 'fx', 'materials', 'stats', 'credits')) {
        if ($k -eq 'files') { $e.files = @($files | ForEach-Object { $_.Entry }); continue }
        $v = Get-Prop $d $k
        if ($null -ne $v) { $e[$k] = $v } elseif ($defaults.ContainsKey($k)) { $e[$k] = $defaults[$k] }
    }
    foreach ($p in $d.PSObject.Properties) { if (-not $e.Contains($p.Name) -and $p.Name -notin @('budgets', 'dev')) { $e[$p.Name] = $p.Value } }

    foreach ($k in @('name', 'scene', 'root', 'origin', 'base')) { if ($null -eq $e[$k] -or "$($e[$k])" -eq '') { Fail "${owner} has no $k" } }
    if ("$($e.name)" -match '[<>]') { Fail "${owner}: its name has '<' or '>'" }
    foreach ($f in $files) { $copy.Add([pscustomobject]@{ Path = $f.Path; Rel = $f.Entry.file }) }

    # The picture: -Thumbs first, then the build folder's own thumbs\.
    $thumb = [string](Get-Prop $d 'thumb')
    if ($thumb) {
        if ($thumb -cnotmatch '^[A-Za-z0-9_][A-Za-z0-9._-]*\.jpg\z') { Fail "${owner}: thumbnail '$thumb' is not a plain .jpg name" }
        else {
            $tp = @($(if ($Thumbs) { Join-Path $Thumbs $thumb }), (Join-Path $m.Dir "thumbs\$thumb")) | Where-Object { $_ } | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
            if ($tp) {
                $copy.Add([pscustomobject]@{ Path = $tp; Rel = "thumbs/$thumb" })
                $tl = (Get-Item -LiteralPath $tp).Length
                if ($tl -gt 150KB) { Write-Host "  note: ${owner}'s thumbnail is $([math]::Round($tl / 1KB)) KB; the mod shows a plain card over 150 KB" -ForegroundColor Yellow }
            } else { Write-Host "  note: ${owner} has no $thumb yet (looked in $(if ($Thumbs) { "$Thumbs and " })the build's thumbs\); the picker shows a plain card" -ForegroundColor Yellow }
        }
    }
    $entries.Add($e)
}
Stop-IfProblems

$index = [ordered]@{
    format = 1
    pack   = [ordered]@{ version = $Version; unity = $unities[0]; hdrp = $Hdrp }
    game   = $game
    shared = [ordered]@{ file = $shared.File.Entry.file; bytes = $shared.File.Entry.bytes; sha256 = $shared.File.Entry.sha256 }
    maps   = $entries.ToArray()
}

# ------------------------------------------------------------------ write it
# Into a fresh folder beside the target, then swapped in, so a failure leaves the old folder whole.
# Only a folder this script wrote (it holds maps.json) or an empty one is ever replaced.
if (Test-Path -LiteralPath $Out) {
    $has = @(Get-ChildItem -LiteralPath $Out -Force)
    if ($has.Count -and -not (Test-Path -LiteralPath (Join-Path $Out 'maps.json'))) {
        throw "$Out holds files but no maps.json: not a maps folder this script wrote, so it is left alone"
    }
}
$work = "$Out.assembling"
if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $work | Out-Null
foreach ($c in $copy) {
    $to = Join-Path $work ($c.Rel -replace '/', '\')
    New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
    Copy-Item -LiteralPath $c.Path -Destination $to -Force
}
$credits = Join-Path $Repo 'maps\CREDITS.md'
if (Test-Path -LiteralPath $credits -PathType Leaf) { Copy-Item -LiteralPath $credits -Destination (Join-Path $work 'CREDITS.txt') -Force }
else { Write-Host '  note: no maps\CREDITS.md yet, so no CREDITS.txt in the folder' -ForegroundColor Yellow }
$lic = Join-Path $Repo 'maps\licenses'
if (Test-Path -LiteralPath $lic -PathType Container) {
    $txt = @(Get-ChildItem -LiteralPath $lic -File -Filter '*.txt')
    if ($txt.Count) {
        New-Item -ItemType Directory -Force -Path (Join-Path $work 'licenses') | Out-Null
        foreach ($t in $txt) { Copy-Item -LiteralPath $t.FullName -Destination (Join-Path $work "licenses\$($t.Name)") -Force }
    }
}
[IO.File]::WriteAllText((Join-Path $work 'maps.json'), (Write-JsonValue $index 0) + "`n", (New-Object Text.UTF8Encoding $false))
Write-MapsRelease $work $Version

# Read back: every copied file matches its source.
foreach ($c in $copy) {
    $to = Join-Path $work ($c.Rel -replace '/', '\')
    if ((Get-MapsSha256 $to) -ne (Get-MapsSha256 $c.Path)) { throw "$($c.Rel) did not copy whole" }
}
if (Test-Path -LiteralPath $Out) { Remove-Item -LiteralPath $Out -Recurse -Force }
Move-Item -LiteralPath $work -Destination $Out

# What package.ps1 will say about it (it refuses developer maps, so only for a release folder).
if (-not $Dev) {
    $plan = Get-MapsPlan $Out
    $plan.Notes | ForEach-Object { Write-Host "  package: $_" -ForegroundColor Yellow }
    if ($plan.Problems.Count) {
        Write-Host 'package.ps1 would refuse this folder:' -ForegroundColor Red
        $plan.Problems | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
        exit 1
    }
}

Write-Host "Assembled $($entries.Count) map(s) into $Out (v$Version, Unity $($unities[0]))" -ForegroundColor Green
Write-Host ("  {0,-24} {1,9:N0} bytes   from {2}" -f 'lb8p_shared', $shared.File.Entry.bytes, $shared.Dir)
$allZip = 0; $allBudget = 0
foreach ($e in $entries) {
    $bytes = 0; $zip = 0
    foreach ($f in $e.files) { $bytes += $f.bytes; $zip += Get-ZipBytes $f }
    $allZip += $zip; $allBudget += [double]$budgets[$e.id]
    Write-Host ("  {0,-24} {1,9:N0} bytes   hash {2}, {3} in the zip{4}" -f $e.id, $bytes, $e.hash, (Format-MiB $zip), $(if ($budgets[$e.id]) { " of its $($budgets[$e.id]) MB" } else { '' }))
}
Write-Host ("  {0,-24} {1} in the zip for all {2} maps (their budgets: {3} MB)" -f 'sum', (Format-MiB $allZip), $entries.Count, $allBudget)
Write-Host "  game: $($game.qualityAssets.Count) quality levels, Lit keywords $($game.litKeywords), Unlit keywords $($game.unlitKeywords), Lit sets $($game.litSets)"
exit 0
