param(
    [switch]$SkipPublish,
    [switch]$AllowPlaceholder,
    [switch]$SignTest,
    [string]$OutputDir
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $scriptDir "..\..")).Path
$csprojPath = Join-Path $repoRoot "Cueway.csproj"
$identityPath = Join-Path $scriptDir "msix-identity.json"
$manifestTemplatePath = Join-Path $scriptDir "AppxManifest.template.xml"
$msixAssetsDir = Join-Path $scriptDir "Assets"

if (-not (Test-Path $csprojPath)) { throw "Missing Cueway.csproj at $csprojPath" }
if (-not (Test-Path $identityPath)) { throw "Missing msix-identity.json at $identityPath" }
if (-not (Test-Path $manifestTemplatePath)) { throw "Missing AppxManifest.template.xml at $manifestTemplatePath" }

[xml]$csproj = Get-Content $csprojPath -Raw
$rawVer = ($csproj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
if ([string]::IsNullOrWhiteSpace($rawVer)) { throw "Could not read <Version> from Cueway.csproj" }
$verParts = $rawVer.Trim().Split('.')
while ($verParts.Length -lt 4) { $verParts += "0" }
$msixVersion = "$($verParts[0]).$($verParts[1]).$($verParts[2]).$($verParts[3])"

$identity = Get-Content $identityPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ([string]::IsNullOrWhiteSpace($identity.identityName) -or
    [string]::IsNullOrWhiteSpace($identity.publisher) -or
    [string]::IsNullOrWhiteSpace($identity.publisherDisplayName)) {
    throw "msix-identity.json is incomplete."
}

$isPlaceholder = ($identity.identityName -like "*PLACEHOLDER*") -or
                 ($identity.publisher -like "*PLACEHOLDER*") -or
                 ($identity.publisherDisplayName -like "*PLACEHOLDER*")
if ($isPlaceholder -and -not $AllowPlaceholder) {
    throw "msix-identity.json still contains PLACEHOLDER values. Fill Partner Center Product Identity values first (or pass -AllowPlaceholder for local schema test)."
}

$effIdentityName = if ($identity.identityName -like "*PLACEHOLDER*") { "Cueway.Placeholder" } else { $identity.identityName }
$effPublisher = if ($identity.publisher -like "*PLACEHOLDER*") { "CN=CuewayPlaceholder" } else { $identity.publisher }
$effPublisherDisplay = if ($identity.publisherDisplayName -like "*PLACEHOLDER*") { "Cueway" } else { $identity.publisherDisplayName }
$effAppDisplay = if ([string]::IsNullOrWhiteSpace($identity.appDisplayName)) { "Cueway" } else { $identity.appDisplayName }

if (-not $SkipPublish) {
    Write-Host "Publishing Cueway Release Native AOT..."
    & dotnet publish $csprojPath -c Release -r win-x64 --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
}

$publishDir = Join-Path $repoRoot "bin\Release\net10.0-windows10.0.22621.0\win-x64\publish"
$exePath = Join-Path $publishDir "Cueway.exe"
if (-not (Test-Path $exePath)) { throw "Published Cueway.exe not found at $exePath" }

$makeappx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "makeappx.exe" -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "\\x64\\makeappx\.exe$" } |
    Sort-Object FullName |
    Select-Object -Last 1 -ExpandProperty FullName
if (-not $makeappx) { throw "Windows SDK x64 makeappx.exe not found." }

$makepri = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "makepri.exe" -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "\\x64\\makepri\.exe$" } |
    Sort-Object FullName |
    Select-Object -Last 1 -ExpandProperty FullName
if (-not $makepri) { throw "Windows SDK x64 makepri.exe not found." }

if (-not (Test-Path (Join-Path $msixAssetsDir "StoreLogo.png"))) {
    & (Join-Path $scriptDir "Generate-StoreAssets.ps1")
}

$stagingDir = Join-Path $repoRoot "obj\MsixStaging"
if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null

Copy-Item $exePath (Join-Path $stagingDir "Cueway.exe")
$schedSrc = Join-Path $repoRoot "Register-TaskScheduler.ps1"
if (Test-Path $schedSrc) {
    Copy-Item $schedSrc (Join-Path $stagingDir "Register-TaskScheduler.ps1")
}

$stagingAssets = Join-Path $stagingDir "Assets"
New-Item -ItemType Directory -Force -Path $stagingAssets | Out-Null
Copy-Item (Join-Path $msixAssetsDir "*.png") $stagingAssets

Get-ChildItem $stagingDir -Recurse -Include "*.pdb","*.dbg" | Remove-Item -Force -ErrorAction SilentlyContinue

$escape = { param([string]$s) [System.Security.SecurityElement]::Escape($s) }
$manifestXml = (Get-Content $manifestTemplatePath -Raw -Encoding UTF8)
$manifestXml = $manifestXml.Replace("{{IDENTITY_NAME}}", (& $escape $effIdentityName))
$manifestXml = $manifestXml.Replace("{{PUBLISHER}}", (& $escape $effPublisher))
$manifestXml = $manifestXml.Replace("{{PUBLISHER_DISPLAY_NAME}}", (& $escape $effPublisherDisplay))
$manifestXml = $manifestXml.Replace("{{APP_DISPLAY_NAME}}", (& $escape $effAppDisplay))
$manifestXml = $manifestXml.Replace("{{VERSION}}", $msixVersion)
[System.IO.File]::WriteAllText((Join-Path $stagingDir "AppxManifest.xml"), $manifestXml, [System.Text.UTF8Encoding]::new($false))

$priConfig = Join-Path $repoRoot "obj\MsixPriConfig.xml"
if (Test-Path $priConfig) { Remove-Item $priConfig -Force }
& $makepri createconfig /cf $priConfig /dq en-US /pv 10.0.0 /o
if ($LASTEXITCODE -ne 0) { throw "makepri createconfig failed ($LASTEXITCODE)" }
$priXml = Get-Content $priConfig -Raw -Encoding UTF8
$priXml = [regex]::Replace($priXml, '(?s)<packaging>.*?</packaging>', '')
[System.IO.File]::WriteAllText($priConfig, $priXml, [System.Text.UTF8Encoding]::new($false))
& $makepri new /pr $stagingDir /cf $priConfig /mn (Join-Path $stagingDir "AppxManifest.xml") /of (Join-Path $stagingDir "resources.pri") /o
if ($LASTEXITCODE -ne 0) { throw "makepri new failed ($LASTEXITCODE)" }
Remove-Item $priConfig -Force -ErrorAction SilentlyContinue

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $repoRoot "SetupOutput"
}
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$msixOut = Join-Path $OutputDir "Cueway-x64-$rawVer.msix"
if (Test-Path $msixOut) { Remove-Item $msixOut -Force }

Write-Host "Packing MSIX with $makeappx..."
& $makeappx pack /o /d $stagingDir /p $msixOut
if ($LASTEXITCODE -ne 0) { throw "makeappx pack failed ($LASTEXITCODE)" }

if ($SignTest) {
    $signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "\\x64\\signtool\.exe$" } |
        Sort-Object FullName |
        Select-Object -Last 1 -ExpandProperty FullName
    if (-not $signtool) { throw "signtool.exe not found." }

    $cert = Get-ChildItem Cert:\CurrentUser\My |
        Where-Object { $_.Subject -eq $effPublisher -and $_.EnhancedKeyUsageList.ObjectId -contains "1.3.6.1.5.5.7.3.3" } |
        Select-Object -First 1
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Type Custom -Subject $effPublisher -KeyUsage DigitalSignature -FriendlyName "Cueway MSIX Test" -CertStoreLocation "Cert:\CurrentUser\My" -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
        Write-Host "Created test cert thumbprint: $($cert.Thumbprint) (to sideload locally, trust in Cert:\CurrentUser\TrustedPeople)."
    }
    & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $msixOut
    if ($LASTEXITCODE -ne 0) { throw "signtool sign failed ($LASTEXITCODE)" }
}

Remove-Item $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "MSIX ready: $msixOut"
