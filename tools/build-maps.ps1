<#
.SYNOPSIS
  Builds custom maps with the Unity editor in batchmode (never opens the editor window).

.DESCRIPTION
  Runs the com.lb8p.maptools entry points (maps/unity-tools) in the map project:
    validate -> bake -> bundles -> hashes -> definition fragments -> batching and shader-variant checks.
  Output goes to <Project>\Build\maps unless -Out says otherwise. See maps\README.md.
  After a build that passes, tools\assemble-maps.ps1 turns that output into the maps folder the mod reads:
  dist\LiarsBar8P.Maps (what package.ps1 ships), or dist\maps-dev\LiarsBar8P.Maps when a developer map
  (an id starting with _) was built.

  The map project is local only (it holds third-party assets); its Packages\manifest.json must reference this
  repo's maps\unity-tools with a "file:" line.

.PARAMETER Maps       Map ids, comma-separated, or "all" (every maps\defs\<id>.json not starting with "_").
.PARAMETER Project    The Unity map project. Default: $env:LB8P_MAPS_PROJECT.
.PARAMETER Unity      Unity.exe 2022.3.27f1. Default: $env:LB8P_UNITY, else the Unity Hub's default install.
.PARAMETER Out        Output folder (relative to the project or absolute). Default Build\maps.
.PARAMETER Template   First (re)write the template scene (Assets\LB8P\Template\MapTemplate.unity).
.PARAMETER Recipe     First run the recipe for these ids (only _example ships a recipe in the package).
.PARAMETER ValidateOnly  Validate the saved scenes; no bake, no bundles.
.PARAMETER SelfTest   Run the validator self-test (the example must pass; seeded faults must fail).
.PARAMETER NoBake     Build with the lightmaps already in the scene.
.PARAMETER NoVerify   Skip the uncompressed static-batching check build.
.PARAMETER Lz4        Pack the bundles with LZ4 for a quick trial (bigger in the zip: never ship it).
.PARAMETER Dist       Where to assemble the maps folder (default: assemble-maps.ps1's, see above).
.PARAMETER NoAssemble Build only; leave the maps folder as it is.

.EXAMPLE
  .\tools\build-maps.ps1 -Project D:\lb8p-maps-unity -Maps _example -Recipe _example
#>
[CmdletBinding()]
param(
    [string]$Maps = "all",
    [string]$Project = $env:LB8P_MAPS_PROJECT,
    [string]$Unity = $env:LB8P_UNITY,
    [string]$Out = "Build/maps",
    [switch]$Template,
    [string[]]$Recipe = @(),
    [switch]$ValidateOnly,
    [switch]$SelfTest,
    [switch]$NoBake,
    [switch]$NoVerify,
    [switch]$Lz4,
    [string]$Dist = '',
    [switch]$NoAssemble
)
$ErrorActionPreference = "Stop"

if (-not $Unity) { $Unity = Join-Path $env:ProgramFiles "Unity\Hub\Editor\2022.3.27f1\Editor\Unity.exe" }
if (-not (Test-Path -LiteralPath $Unity)) { throw "Unity.exe not found: '$Unity'. Pass -Unity or set LB8P_UNITY." }
if (-not $Project -or -not (Test-Path -LiteralPath (Join-Path $Project "ProjectSettings"))) {
    throw "Map project not found: '$Project'. Pass -Project or set LB8P_MAPS_PROJECT."
}
$Project = (Resolve-Path -LiteralPath $Project).Path
$version = Get-Content -LiteralPath (Join-Path $Project "ProjectSettings\ProjectVersion.txt") | Select-Object -First 1
if ($version -notmatch "2022\.3\.27f1") { throw "The map project must use Unity 2022.3.27f1 (the game's version); it has '$version'." }

$tools = (Resolve-Path (Join-Path $PSScriptRoot "..\maps\unity-tools")).Path
$manifest = Get-Content -LiteralPath (Join-Path $Project "Packages\manifest.json") -Raw
$want = "file:" + ($tools -replace "\\", "/")
if ($manifest -notmatch [regex]::Escape('"com.lb8p.maptools"')) {
    throw "The project's Packages\manifest.json has no com.lb8p.maptools. Add: `"com.lb8p.maptools`": `"$want`""
}
if ($manifest -notmatch [regex]::Escape($want)) {
    Write-Warning "com.lb8p.maptools in the project does not point at this checkout ($want)."
}

$logs = Join-Path $Project "Logs"
New-Item -ItemType Directory -Force -Path $logs | Out-Null

function Invoke-Unity([string]$step, [string[]]$extra, [switch]$NoGraphics) {
    $log = Join-Path $logs "build-maps-$step.log"
    $uargs = @("-batchmode", "-quit", "-projectPath", $Project, "-logFile", $log)
    if ($NoGraphics) { $uargs += "-nographics" }
    $uargs += $extra
    Write-Host "== $step" -ForegroundColor Cyan
    $p = Start-Process -FilePath $Unity -ArgumentList ($uargs | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -NoNewWindow -Wait -PassThru
    if (Test-Path -LiteralPath $log) {
        Get-Content -LiteralPath $log |
            Where-Object { $_ -match '^\[(template|newmap|recipe|validate|selftest|mapbuild|shared)\]|error CS\d+' } |
            ForEach-Object { Write-Host "   $_" }
    }
    if ($p.ExitCode -ne 0) { Write-Host "== $step FAILED (exit $($p.ExitCode)); log: $log" -ForegroundColor Red; exit $p.ExitCode }
    Write-Host "== $step OK" -ForegroundColor Green
}

if ($Template) { Invoke-Unity "template" @("-executeMethod", "LB8P.MapTemplate.Create") -NoGraphics }
foreach ($id in $Recipe) {
    if ($id -ne "_example") { throw "Only the _example recipe is in the package; map recipes live in the project (Assets/Maps/<Id>/Editor)." }
    Invoke-Unity "recipe-$id" @("-executeMethod", "LB8P.ExampleRecipe.Build") -NoGraphics
}
if ($SelfTest) { Invoke-Unity "selftest" @("-executeMethod", "LB8P.MapValidate.SelfTest") -NoGraphics }
if ($ValidateOnly) { Invoke-Unity "validate" @("-executeMethod", "LB8P.MapValidate.Batch", "-maps", $Maps) -NoGraphics; exit 0 }
if (-not $SelfTest -or $PSBoundParameters.ContainsKey("Maps")) {
    $extra = @("-executeMethod", "LB8P.MapBuild.Build", "-maps", $Maps, "-out", $Out)
    if ($NoBake) { $extra += "-nobake" }
    if ($NoVerify) { $extra += "-noverify" }
    if ($Lz4) { $extra += "-lz4" }
    # The bake and the bundle build need the GPU: no -nographics here.
    Invoke-Unity "build" $extra
    $outDir = if ([IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $Project $Out }
    $report = Join-Path $outDir "build-report.txt"
    if (Test-Path -LiteralPath $report) { Write-Host ""; Get-Content -LiteralPath $report | ForEach-Object { Write-Host "   $_" } }

    if (-not $NoAssemble) {
        # The maps this build made (its report's first line) become the folder the mod reads.
        Write-Host "== assemble" -ForegroundColor Cyan
        $asm = @{ From = @($outDir) }
        if ($Dist) { $asm.Out = $Dist }
        if (@($Maps -split ',' | Where-Object { $_.Trim().StartsWith('_') }).Count) { $asm.Dev = $true }
        & (Join-Path $PSScriptRoot 'assemble-maps.ps1') @asm
        if ($LASTEXITCODE -ne 0) { Write-Host "== assemble FAILED" -ForegroundColor Red; exit $LASTEXITCODE }
        Write-Host "== assemble OK" -ForegroundColor Green
    }
}
exit 0
