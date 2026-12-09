<#
.SYNOPSIS
Builds the HomeDeck client for a Windows tablet, such as a Surface, as one zip to copy across.

.DESCRIPTION
Everything the app needs is inside the zip, so the tablet needs no .NET or other install.
Unzip it on the tablet and run HomeDeck.Client.exe.

.PARAMETER Architecture
x64 for tablets with an Intel or AMD processor, arm64 for ones with a Snapdragon (ARM) processor.
On the tablet, Settings > System > About > System type says which one it is.

.EXAMPLE
./scripts/publish-tablet.ps1 -Architecture arm64
#>
param(
    [ValidateSet('x64', 'arm64')]
    [string]$Architecture = 'x64'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$folder = Join-Path $root "artifacts/HomeDeck-tablet-$Architecture"
$zip = "$folder.zip"

if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
if (Test-Path $zip) { Remove-Item -Force $zip }

# RuntimeIdentifierOverride, not -r: -r would also be applied to the Android target and fail.
dotnet publish (Join-Path $root 'src/HomeDeck.Client/HomeDeck.Client.csproj') `
    -f net10.0-windows10.0.19041.0 -c Release `
    -p:RuntimeIdentifierOverride=win-$Architecture `
    -p:SelfContained=true `
    -p:WindowsAppSDKSelfContained=true `
    -o $folder
if ($LASTEXITCODE -ne 0) { throw "Publish failed." }

Compress-Archive -Path (Join-Path $folder '*') -DestinationPath $zip
Write-Host "Copy this to the tablet, unzip it and run HomeDeck.Client.exe:`n  $zip"
