param(
    [string]$Version = "",
    [string]$Runtime = "win-x64",
    [string]$Configuration = "Release",
    [string]$OutputDir = "Releases"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectDir = Join-Path $repoRoot "src\PersonalFinance"
$csproj = Join-Path $projectDir "PersonalFinance.csproj"

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$projXml = Get-Content $csproj -Raw
    $Version = ($projXml.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1)
    if ([string]::IsNullOrWhiteSpace($Version)) {
        $Version = "2.0.0"
    }
}

$vpkCmd = Get-Command vpk -ErrorAction SilentlyContinue
if (-not $vpkCmd) {
    Write-Error "Velopack CLI (vpk) not found. Install it with: dotnet tool install -g vpk --version 1.2.161"
    exit 1
}

$platform = switch ($Runtime.ToLowerInvariant()) {
    "win-x64" { "x64" }
    "win-x86" { "x86" }
    "win-arm64" { "ARM64" }
    default { throw "Unsupported runtime '$Runtime'. Expected win-x64, win-x86, or win-arm64." }
}

$publishDir = Join-Path $repoRoot "publish\$Runtime"
$releaseDir = if ([System.IO.Path]::IsPathRooted($OutputDir)) { $OutputDir } else { Join-Path $repoRoot $OutputDir }
$iconPath = Join-Path $projectDir "Assets\AppIcon.ico"

if (Test-Path $publishDir) {
    Remove-Item -Recurse -Force $publishDir
}

Write-Host "Publishing Atom Finance v$Version ($Runtime / $Configuration)..."
dotnet publish $csproj `
    -c $Configuration `
    -r $Runtime `
    -p:Platform=$Platform `
    --self-contained true `
    -p:Version=$Version `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Packing Velopack release into '$releaseDir'..."
vpk pack `
    -u PersonalFinance `
    -v $Version `
    -p $publishDir `
    -e PersonalFinance.exe `
    --packTitle "Atom Finance" `
    --packAuthors "KarmaPolice1997" `
    -i $iconPath `
    -r $Runtime `
    -o $releaseDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`nGenerated Velopack release artifacts:"
Get-ChildItem -Path $releaseDir | Select-Object Name, Length, LastWriteTime
