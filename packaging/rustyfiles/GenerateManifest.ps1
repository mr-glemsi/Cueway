#Requires -Version 5.1
<#
.SYNOPSIS
    Generates a RustyFiles addons.json entry for Cueway from a real built ZIP package.
.DESCRIPTION
    Computes the real SHA-256 hash and exact byte size of the built cueway-<version>-x64.zip,
    populates addon.template.json without ever synthesizing placeholder hashes or sizes,
    and optionally produces a minimal standalone manifest or patch against a local rustyfiles repo.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$ZipPath,

    [string]$OutputPath,

    [string]$UrlOverride,

    [string]$RustyFilesRepoPath,

    [string]$PatchOutputPath,

    [switch]$WrapAsManifest
)

$ErrorActionPreference = 'Stop'

$cleanVersion = $Version.Trim().TrimStart('v', 'V')
if ($cleanVersion -notmatch '^\d+\.\d+\.\d+([-.][0-9A-Za-z_]+)*$') {
    throw "Invalid plain version string: '$Version'"
}

if (-not (Test-Path -LiteralPath $ZipPath -PathType Leaf)) {
    throw "Built ZIP package not found: $ZipPath"
}

$zipFile = Get-Item -LiteralPath $ZipPath
if ($zipFile.Length -le 0) {
    throw "ZIP package is empty: $ZipPath"
}

$sha256 = (Get-FileHash -LiteralPath $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$sizeBytes = [int64]$zipFile.Length

$downloadUrl = if ([string]::IsNullOrWhiteSpace($UrlOverride)) {
    "https://github.com/mr-glemsi/Cueway/releases/download/v$cleanVersion/cueway-$cleanVersion-x64.zip"
} else {
    $UrlOverride
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$templatePath = Join-Path $scriptDir 'addon.template.json'
if (-not (Test-Path -LiteralPath $templatePath)) {
    throw "Template not found: $templatePath"
}

$raw = [System.IO.File]::ReadAllText($templatePath, [System.Text.UTF8Encoding]::new($false))
$escapedUrl = $downloadUrl.Replace('\', '\\').Replace('"', '\"')
$jsonEntry = $raw.Replace('{{VERSION}}', $cleanVersion)
$jsonEntry = $jsonEntry.Replace('{{URL_X64}}', $escapedUrl)
$jsonEntry = $jsonEntry.Replace('{{SHA256_X64}}', $sha256)
$jsonEntry = $jsonEntry.Replace('"size": 0', "`"size`": $sizeBytes")
$jsonEntry = $jsonEntry.Trim()

# Validate generated JSON parses cleanly
$null = $jsonEntry | ConvertFrom-Json

if ($WrapAsManifest) {
    $indented = (($jsonEntry -split "`r?`n") | ForEach-Object { "    $_" }) -join "`n"
    $jsonOut = "{`n  `"addons`": [`n$indented`n  ]`n}"
} else {
    $jsonOut = $jsonEntry
}

if (-not [string]::IsNullOrWhiteSpace($OutputPath)) {
    $outParent = Split-Path -Parent $OutputPath
    if (-not [string]::IsNullOrWhiteSpace($outParent)) {
        New-Item -ItemType Directory -Force -Path $outParent | Out-Null
    }
    [System.IO.File]::WriteAllText($OutputPath, $jsonOut + "`n", [System.Text.UTF8Encoding]::new($false))
    Write-Host "Generated manifest entry: $OutputPath"
}

if (-not [string]::IsNullOrWhiteSpace($RustyFilesRepoPath)) {
    $rfAddonsPath = Join-Path $RustyFilesRepoPath 'addons.json'
    if (-not (Test-Path -LiteralPath $rfAddonsPath)) {
        throw "addons.json not found in $RustyFilesRepoPath"
    }

    $originalText = [System.IO.File]::ReadAllText($rfAddonsPath, [System.Text.UTF8Encoding]::new($false))
    if ($originalText -match '"id"\s*:\s*"cueway"') {
        throw "addons.json already contains an entry with id 'cueway'."
    }

    # Format the entry indented with 4 spaces so it matches rustyfiles' addons.json style cleanly,
    # touching ONLY the appended entry and leaving all existing add-on entries byte-identical.
    $indentedLines = ($jsonOut -split "`r?`n") | ForEach-Object { "    $_" }
    $entryBlock = ($indentedLines -join "`n")

    $lastBracket = $originalText.LastIndexOf(']')
    if ($lastBracket -lt 0) {
        throw "Unexpected addons.json format: closing ']' not found."
    }

    $beforeBracket = $originalText.Substring(0, $lastBracket).TrimEnd()
    $afterBracket = $originalText.Substring($lastBracket)
    $updatedText = $beforeBracket + ",`n" + $entryBlock + "`n  " + $afterBracket.TrimStart()

    if (-not [string]::IsNullOrWhiteSpace($PatchOutputPath)) {
        $tmpDir = Join-Path ([System.IO.Path]::GetTempPath()) ("cueway-rf-patch-" + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null
        try {
            $oldTmp = Join-Path $tmpDir 'addons.orig.json'
            $newTmp = Join-Path $tmpDir 'addons.new.json'
            [System.IO.File]::WriteAllText($oldTmp, $originalText, [System.Text.UTF8Encoding]::new($false))
            [System.IO.File]::WriteAllText($newTmp, $updatedText, [System.Text.UTF8Encoding]::new($false))

            $prevEap = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try {
                $diffLines = & git -c core.autocrlf=false diff --no-index --unified=3 -- $oldTmp $newTmp 2>$null
            } finally {
                $ErrorActionPreference = $prevEap
            }
            $patchText = ($diffLines -join "`n")
            $patchText = [regex]::Replace($patchText, '(?m)^diff --git .*$', 'diff --git a/addons.json b/addons.json')
            $patchText = [regex]::Replace($patchText, '(?m)^--- .*$', '--- a/addons.json')
            $patchText = [regex]::Replace($patchText, '(?m)^\+\+\+ .*$', '+++ b/addons.json')

            $patchParent = Split-Path -Parent $PatchOutputPath
            if (-not [string]::IsNullOrWhiteSpace($patchParent)) {
                New-Item -ItemType Directory -Force -Path $patchParent | Out-Null
            }
            [System.IO.File]::WriteAllText($PatchOutputPath, $patchText + "`n", [System.Text.UTF8Encoding]::new($false))
            Write-Host "Generated addons.json patch: $PatchOutputPath"
        } finally {
            Remove-Item -LiteralPath $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Output "VERSION=$cleanVersion"
Write-Output "SHA256=$sha256"
Write-Output "SIZE=$sizeBytes"
Write-Output "URL=$downloadUrl"
