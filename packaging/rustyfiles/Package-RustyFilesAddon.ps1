#Requires -Version 5.1
<#
.SYNOPSIS
    Builds and packages the Cueway RustyFiles Add-on Edition (Windows x64 Native AOT + rf-glass HyperGlass).
.DESCRIPTION
    1. Builds native/cueway-rf-glass (pinned rf-glass C-ABI DLL) with --locked.
    2. Publishes Cueway.csproj with -p:CuewayDistribution=RustyFiles (win-x64 Native AOT).
    3. Stages only required runtime files at the ZIP root (cueway.exe, cueway_rf_glass.dll, LICENSE, THIRD-PARTY-NOTICES.txt).
    4. Rejects forbidden build artifacts (*.pdb, *.dbg, Guide/, nested root directory).
    5. Produces cueway-<version>-x64.zip, .sha256, and cueway-addon.generated.json.
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$OutputDir,
    [switch]$SkipGlassBuild,
    [switch]$SkipPublish,
    [int]$CargoJobs = 4
)

$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $scriptDir '..\..')).Path
$csprojPath = Join-Path $repoRoot 'Cueway.csproj'
$glassManifest = Join-Path $repoRoot 'native\cueway-rf-glass\Cargo.toml'
$glassDll = Join-Path $repoRoot 'native\cueway-rf-glass\target\release\cueway_rf_glass.dll'

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$csproj = Get-Content -LiteralPath $csprojPath -Raw
    $Version = ($csproj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
}
$cleanVersion = $Version.Trim().TrimStart('v', 'V')
if ($cleanVersion -notmatch '^\d+\.\d+\.\d+([-.][0-9A-Za-z_]+)*$') {
    throw "Invalid version: '$Version'"
}

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $repoRoot 'SetupOutput\RustyFiles'
}
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

# 1. Build official pinned rf-glass C-ABI wrapper DLL
if (-not $SkipGlassBuild) {
    Write-Host "Building native/cueway-rf-glass (release, locked)..."
    & cargo build --manifest-path $glassManifest --release --locked -j $CargoJobs
    if ($LASTEXITCODE -ne 0) {
        throw "cargo build for cueway-rf-glass failed ($LASTEXITCODE)"
    }
}
if (-not (Test-Path -LiteralPath $glassDll)) {
    throw "Expected native HyperGlass DLL not found: $glassDll"
}

# 2. Publish Native AOT RustyFiles Edition into isolated directory
$publishOut = Join-Path $repoRoot 'obj\RustyFilesPublish'
if (-not $SkipPublish) {
    if (Test-Path -LiteralPath $publishOut) {
        Remove-Item -LiteralPath $publishOut -Recurse -Force
    }
    Write-Host "Publishing Cueway RustyFiles Edition (Native AOT x64)..."
    & dotnet publish $csprojPath -c Release -r win-x64 -p:CuewayDistribution=RustyFiles -o $publishOut --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish (RustyFiles) failed ($LASTEXITCODE)"
    }
}

$exeSrc = Join-Path $publishOut 'cueway.exe'
if (-not (Test-Path -LiteralPath $exeSrc)) {
    throw "Expected published cueway.exe not found at $exeSrc"
}

# Verify PE header ("MZ")
$hdr = [System.IO.File]::ReadAllBytes($exeSrc)[0..1]
if ($hdr[0] -ne 0x4D -or $hdr[1] -ne 0x5A) {
    throw "Published cueway.exe failed PE header check."
}

# 3. Stage clean flat package directory (strict allowlist)
$stagingDir = Join-Path $repoRoot 'obj\RustyFilesStaging'
if (Test-Path -LiteralPath $stagingDir) {
    Remove-Item -LiteralPath $stagingDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null

Copy-Item -LiteralPath $exeSrc -Destination (Join-Path $stagingDir 'cueway.exe')
Copy-Item -LiteralPath $glassDll -Destination (Join-Path $stagingDir 'cueway_rf_glass.dll')
Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination (Join-Path $stagingDir 'LICENSE')
Copy-Item -LiteralPath (Join-Path $scriptDir 'THIRD-PARTY-NOTICES.txt') -Destination (Join-Path $stagingDir 'THIRD-PARTY-NOTICES.txt')

# 4. Validate staging contents (no PDBs, no debug files, no Guide, no subdirectories)
$stagedFiles = Get-ChildItem -LiteralPath $stagingDir -Recurse
foreach ($item in $stagedFiles) {
    if ($item.PSIsContainer) {
        throw "Unexpected subdirectory in RustyFiles package staging: $($item.FullName)"
    }
    if ($item.Extension -in '.pdb', '.dbg', '.log', '.xml', '.pfx', '.snk', '.key') {
        throw "Forbidden file detected in staging: $($item.Name)"
    }
}

$expectedRootFiles = @('cueway.exe', 'cueway_rf_glass.dll', 'LICENSE', 'THIRD-PARTY-NOTICES.txt')
foreach ($req in $expectedRootFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $stagingDir $req) -PathType Leaf)) {
        throw "Missing required package file: $req"
    }
}

# 5. Build flat ZIP (no enclosing top-level folder)
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$zipName = "cueway-$cleanVersion-x64.zip"
$zipPath = Join-Path $OutputDir $zipName
if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}

$zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem -LiteralPath $stagingDir -File | Sort-Object Name | ForEach-Object {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip,
            $_.FullName,
            $_.Name,
            [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally {
    $zip.Dispose()
}

# 6. Verify archive layout
$verifyZip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    $entries = @($verifyZip.Entries | ForEach-Object { $_.FullName })
    if ($entries -notcontains 'cueway.exe') {
        throw "Archive verification failed: cueway.exe is not at ZIP root."
    }
    if ($entries | Where-Object { $_ -match '/' -or $_ -match '\\' }) {
        throw "Archive verification failed: unexpected nested path inside ZIP."
    }
    Write-Host "Verified ZIP entries: $($entries -join ', ')"
} finally {
    $verifyZip.Dispose()
}

# 7. Write SHA-256 checksum file and generated manifest snippet
$sha256 = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$sizeBytes = (Get-Item -LiteralPath $zipPath).Length
$shaFile = "$zipPath.sha256"
[System.IO.File]::WriteAllText($shaFile, "$sha256  $zipName`n", [System.Text.ASCIIEncoding]::new())

$manifestOut = Join-Path $OutputDir 'cueway-addon.generated.json'
& (Join-Path $scriptDir 'GenerateManifest.ps1') -Version $cleanVersion -ZipPath $zipPath -OutputPath $manifestOut | Out-Null

# Clean up staging
Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "RustyFiles package ready:"
Write-Host "  ZIP:    $zipPath ($sizeBytes bytes)"
Write-Host "  SHA256: $sha256"
Write-Host "  JSON:   $manifestOut"
