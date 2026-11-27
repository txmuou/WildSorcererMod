param(
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repoRoot "WildSorcererMod.csproj"
$manifestPath = Join-Path $repoRoot "WildSorcererMod.json"
$propsPath = Join-Path $repoRoot "Directory.Build.props"

if (-not $SkipBuild) {
    Write-Host "Building WildSorcererMod..."
    & dotnet build $csproj
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE"
    }
}

$manifest = Get-Content -Path $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$version = if ($manifest.version) { $manifest.version } else { "v0.1.0" }

$sts2Path = "E:\SteamLibrary\steamapps\common\Slay the Spire 2"
if (Test-Path $propsPath) {
    [xml]$propsXml = Get-Content -Path $propsPath -Raw -Encoding UTF8
    $node = $propsXml.Project.PropertyGroup.Sts2Path | Select-Object -First 1
    if ($node) {
        $sts2Path = $node.ToString().Trim()
    }
}

$modsDir = Join-Path $sts2Path "mods\WildSorcererMod"
if (-not (Test-Path $modsDir)) {
    throw "Built mod directory not found: $modsDir"
}

$distDir = Join-Path $repoRoot "dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

$zipName = "WildSorcererMod-$version.zip"
$zipPath = Join-Path $distDir $zipName
$stageRoot = Join-Path $env:TEMP ("WildSorcererMod_Stage_" + [guid]::NewGuid().ToString("N"))
$stageModDir = Join-Path $stageRoot "WildSorcererMod"
New-Item -ItemType Directory -Force -Path $stageModDir | Out-Null

try {
    $filesToCopy = @(
        "WildSorcererMod.dll",
        "WildSorcererMod.pck",
        "WildSorcererMod.json",
        "奶龙捧腹大笑.wav"
    )

    foreach ($file in $filesToCopy) {
        $src = Join-Path $modsDir $file
        if (-not (Test-Path $src)) {
            throw "Required mod output file missing: $src"
        }
        Copy-Item -Path $src -Destination (Join-Path $stageModDir $file) -Force
    }

    if (Test-Path $zipPath) {
        Remove-Item -Path $zipPath -Force
    }

    Compress-Archive -Path $stageModDir -DestinationPath $zipPath -CompressionLevel Optimal -Force
    $sizeMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
    Write-Host "Release archive created: $zipPath ($sizeMb MB)"
}
finally {
    if (Test-Path $stageRoot) {
        Remove-Item -Path $stageRoot -Recurse -Force
    }
}
