<#
.SYNOPSIS
Builds the Sufler installer: a self-contained publish of the app, packed with Inno Setup.

.DESCRIPTION
Needs only the .NET 10 SDK. Inno Setup is downloaded on the first run (a pinned version checked
against its SHA-256 hash) into installer\.tools. The result is installer\out\Sufler-Setup-<version>.exe.

.PARAMETER Version
Version shown by the installer, e.g. 1.2.0 or 1.2.0-ci.7. Defaults to <Version> in Sufler.csproj.
#>
param([string]$Version)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Unofficial NuGet repackaging of Inno Setup by Vaclav Slavik (github.com/vslavik/nuget-tools-innosetup).
$innoVersion = '7.1.1'
$innoSha256 = '116CC1548C861F2F9BB9AEF9B3017ED834E49804B6435853A8B6BA2E8F76BA67'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'Sufler.csproj'
$outDir = Join-Path $PSScriptRoot 'out'
$publishDir = Join-Path $outDir 'publish'
$innoDir = Join-Path $PSScriptRoot ".tools\innosetup-$innoVersion"
$iscc = Join-Path $innoDir 'tools\ISCC.exe'

function Invoke-Checked
{
    param([string]$File, [string[]]$Arguments)
    & $File @Arguments
    if ($LASTEXITCODE -ne 0)
    {
        throw "$File failed with exit code $LASTEXITCODE"
    }
}

if (-not $Version)
{
    $Version = (& dotnet msbuild $project -getProperty:Version | Out-String).Trim()
}
# Assembly and file versions must be numeric, so a pre-release suffix like "-ci.7" goes only to the installer.
$numericVersion = ($Version -split '[-+]')[0]
Write-Host "Building Sufler $Version"

if (Test-Path $publishDir)
{
    Remove-Item $publishDir -Recurse -Force
}
Invoke-Checked 'dotnet' @(
    'publish', $project,
    '-c', 'Release',
    '-r', 'win-x64',
    '--self-contained', 'true',
    "-p:Version=$numericVersion",
    "-p:InformationalVersion=$Version",
    '-o', $publishDir
)

if (-not (Test-Path $iscc))
{
    $package = Join-Path ([System.IO.Path]::GetTempPath()) "tools.innosetup.$innoVersion.nupkg"
    $url = "https://api.nuget.org/v3-flatcontainer/tools.innosetup/$innoVersion/tools.innosetup.$innoVersion.nupkg"
    Write-Host "Downloading Inno Setup $innoVersion"
    Invoke-WebRequest -Uri $url -OutFile $package -UseBasicParsing
    $hash = (Get-FileHash $package -Algorithm SHA256).Hash
    if ($hash -ne $innoSha256)
    {
        Remove-Item $package -Force
        throw "Inno Setup package hash mismatch: expected $innoSha256, got $hash"
    }
    if (Test-Path $innoDir)
    {
        Remove-Item $innoDir -Recurse -Force
    }
    # Expand-Archive in Windows PowerShell 5.1 accepts only .zip files, so use the .NET API.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($package, $innoDir)
    Remove-Item $package -Force
}

Invoke-Checked $iscc @(
    '/Q',
    "/DPublishDir=$publishDir",
    "/DAppVersion=$Version",
    "/O$outDir",
    (Join-Path $PSScriptRoot 'Sufler.iss')
)

$setup = Join-Path $outDir "Sufler-Setup-$Version.exe"
if (-not (Test-Path $setup))
{
    throw "Installer not found: $setup"
}
Write-Host "Installer: $setup"
