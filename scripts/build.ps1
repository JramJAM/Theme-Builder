[CmdletBinding()]
param(
    [string]$Destination,
    [switch]$WithoutThemes
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Destination) { $Destination = Join-Path $root 'dist\windows\Themes Builder' }
if (Test-Path -LiteralPath $Destination) {
    throw 'Choose a fresh -Destination to protect the existing library. For upgrades, also specify -WithoutThemes.'
}
if (-not $WithoutThemes) {
    $seeds = Get-ChildItem -LiteralPath (Join-Path $root 'assets\themes') -Filter '*.json' -File
    if ($seeds.Count -ne 22) { throw 'Expected 22 starter themes in assets/themes.' }
}
$project = Join-Path $root 'src\ThemesBuilder.csproj'
dotnet publish $project -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o $Destination
if ($LASTEXITCODE) { throw 'Publish failed.' }
$app = New-Item -ItemType Directory -Path (Join-Path $Destination 'app')
if (-not $WithoutThemes) {
    $themes = New-Item -ItemType Directory -Path (Join-Path $app.FullName 'themes')
    Copy-Item -LiteralPath $seeds.FullName -Destination $themes.FullName
}
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $app.FullName
$docs = New-Item -ItemType Directory -Path (Join-Path $app.FullName 'docs\screenshots')
foreach ($name in 'collection.png','picker.png','roles.png') {
    Copy-Item -LiteralPath (Join-Path $root "docs\screenshots\$name") -Destination $docs.FullName
}
Write-Output "Built $Destination"
