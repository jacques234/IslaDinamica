param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\IslaDinamica\IslaDinamica.csproj"
$publishDir = Join-Path $root "publish\$Runtime"
$iss = Join-Path $root "installer\IslaDinamica.iss"
$distDir = Join-Path $root "dist"

Write-Host "==> Publishing self-contained $Runtime ($Configuration)"
if (Test-Path $publishDir) {
    Remove-Item $publishDir -Recurse -Force
}

dotnet publish $project `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=false `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed"
}

$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "${env:LocalAppData}\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $iscc) {
    throw "ISCC.exe not found. Install Inno Setup 6 (winget install JRSoftware.InnoSetup)."
}

New-Item -ItemType Directory -Force -Path $distDir | Out-Null

Write-Host "==> Compiling installer with $iscc"
& $iscc $iss
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup compile failed"
}

$setup = Get-ChildItem $distDir -Filter "IslaDinamica-Setup-*.exe" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Write-Host "==> Done: $($setup.FullName)"
