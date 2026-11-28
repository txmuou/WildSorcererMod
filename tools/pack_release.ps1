param(
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repoRoot "WildSorcererMod.csproj"
$manifestPath = Join-Path $repoRoot "WildSorcererMod.json"
$assetsPath = Join-Path $repoRoot ".godot\mono\temp\obj\project.assets.json"
$releaseBinDir = Join-Path $repoRoot ".godot\mono\temp\bin\Release"

if (-not $SkipBuild) {
    if (-not (Test-Path $assetsPath)) {
        Write-Host "Restoring packages from local NuGet cache..."
        & dotnet restore $csproj --source "$env:USERPROFILE\.nuget\packages" --ignore-failed-sources
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet restore failed with exit code $LASTEXITCODE"
        }
    }

    Write-Host "Building WildSorcererMod (Release, F9 debug disabled, keeping local mods/ untouched)..."
    & dotnet build $csproj -c Release --no-restore -p:SkipCopyToMods=true
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE"
    }
}

$manifest = Get-Content -Path $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$version = if ($manifest.version) { $manifest.version } else { "v0.1.0" }

$distDir = Join-Path $repoRoot "dist"
$workshopDir = Join-Path $distDir "workshop_content"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
if (Test-Path $workshopDir) {
    Remove-Item -Path $workshopDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $workshopDir | Out-Null

$sourceMap = @{
    "WildSorcererMod.dll"  = (Join-Path $releaseBinDir "WildSorcererMod.dll")
    "WildSorcererMod.pck"  = (Join-Path $releaseBinDir "WildSorcererMod.pck")
    "WildSorcererMod.json" = $manifestPath
    "奶龙捧腹大笑.wav"      = (Join-Path $repoRoot "奶龙捧腹大笑.wav")
}

foreach ($entry in $sourceMap.GetEnumerator()) {
    if (-not (Test-Path $entry.Value)) {
        throw "Required Release file missing: $($entry.Value)"
    }
    Copy-Item -Path $entry.Value -Destination (Join-Path $workshopDir $entry.Key) -Force
}

$zipName = "WildSorcererMod-$version.zip"
$zipPath = Join-Path $distDir $zipName
$stageRoot = Join-Path $env:TEMP ("WildSorcererMod_Stage_" + [guid]::NewGuid().ToString("N"))
$stageModDir = Join-Path $stageRoot "WildSorcererMod"
New-Item -ItemType Directory -Force -Path $stageModDir | Out-Null

try {
    Copy-Item -Path (Join-Path $workshopDir "*") -Destination $stageModDir -Force

    if (Test-Path $zipPath) {
        Remove-Item -Path $zipPath -Force
    }

    Compress-Archive -Path $stageModDir -DestinationPath $zipPath -CompressionLevel Optimal -Force
    $sizeMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
    Write-Host "Workshop Release files ready: $workshopDir"
    Write-Host "Release archive created: $zipPath ($sizeMb MB)"
}
finally {
    if (Test-Path $stageRoot) {
        Remove-Item -Path $stageRoot -Recurse -Force
    }
}
