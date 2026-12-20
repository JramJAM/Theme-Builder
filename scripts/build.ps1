[CmdletBinding()]
param([string]$Destination)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Destination) { $Destination = Join-Path $root 'dist\windows\JAM Theme Builder' }
if (Test-Path -LiteralPath $Destination) {
    throw 'Choose a new destination to protect existing collections. Use -Destination with a fresh folder.'
}
$project = Join-Path $root 'src\JAMThemeBuilder.csproj'
dotnet publish $project -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o $Destination
if ($LASTEXITCODE) { throw 'Publish failed.' }
$app = Get-Item -LiteralPath (Join-Path $Destination 'app')
$starter = Join-Path $app.FullName 'modern-color-schemes.json'
$original = Join-Path $root 'assets\modern-color-schemes.json'
if ((Get-FileHash -LiteralPath $starter).Hash -ne (Get-FileHash -LiteralPath $original).Hash) {
    throw 'Published starter collection does not match the original.'
}
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $app.FullName
$docs = New-Item -ItemType Directory -Path (Join-Path $app.FullName 'docs\screenshots')
foreach ($name in 'collection.png','picker.png','roles.png') {
    Copy-Item -LiteralPath (Join-Path $root "docs\screenshots\$name") -Destination $docs.FullName
}
Write-Output "Built $Destination"
