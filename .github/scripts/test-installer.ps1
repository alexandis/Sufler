<#
.SYNOPSIS
CI check of the installer: install, start, upgrade over a running instance, uninstall.

.DESCRIPTION
Runs on a disposable GitHub Actions machine. Do not run it on your own PC: it installs and removes
Sufler for the current user and deletes its autostart entry.
#>
param([Parameter(Mandatory = $true)][string]$Setup)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$Setup = (Resolve-Path $Setup).Path
$appId = '{5F6CA1F6-9A14-4AD6-9433-0B8501BE87BF}'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\Sufler'
$exe = Join-Path $installDir 'Sufler.exe'
$dataDir = Join-Path $env:LOCALAPPDATA 'Sufler'
$appLog = Join-Path $dataDir 'sufler.log'
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\${appId}_is1"
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Sufler.lnk'
$logDir = Join-Path (Split-Path -Parent $Setup) 'logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

function Assert
{
    param([bool]$Condition, [string]$Message)
    if (-not $Condition)
    {
        throw "FAILED: $Message"
    }
    Write-Host "ok: $Message"
}

function Wait-Until
{
    param([scriptblock]$Condition, [int]$TimeoutSeconds)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline)
    {
        if (& $Condition)
        {
            return $true
        }
        Start-Sleep -Milliseconds 250
    }
    return [bool](& $Condition)
}

# @() keeps .Count valid under strict mode for zero or one process.
function Get-SuflerCount
{
    return @(Get-Process -Name 'Sufler' -ErrorAction SilentlyContinue).Count
}

function Get-RunValue
{
    return (Get-ItemProperty -Path $runKey -Name 'Sufler' -ErrorAction SilentlyContinue)
}

function Invoke-Silently
{
    param([string]$File, [string]$LogName)
    $log = Join-Path $logDir $LogName
    $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"")
    $process = Start-Process -FilePath $File -ArgumentList $arguments -Wait -PassThru
    return $process.ExitCode
}

function Start-Sufler
{
    Start-Process -FilePath $exe | Out-Null
    Assert (Wait-Until { (Get-SuflerCount) -gt 0 -and (Test-Path $appLog) } 30) 'Sufler starts'
    Start-Sleep -Seconds 5
    Assert ((Get-SuflerCount) -eq 1) 'Sufler keeps running'
}

try
{
    # Fresh install.
    Assert ((Invoke-Silently $Setup 'install.log') -eq 0) 'install exit code is 0'
    Assert (Test-Path $exe) "Sufler.exe installed into $installDir"
    Assert (Test-Path $uninstallKey) 'uninstall entry registered for the current user'
    Assert (Test-Path $shortcut) 'Start menu shortcut created'
    Assert ((Get-SuflerCount) -eq 0) 'silent install does not start Sufler'

    # The CI machine has .NET installed, so prove independence from it by the build itself:
    # a self-contained app carries its own runtime and never looks for a system-wide one.
    $runtimeConfig = Get-Content (Join-Path $installDir 'Sufler.runtimeconfig.json') -Raw | ConvertFrom-Json
    Assert ($null -ne $runtimeConfig.runtimeOptions.PSObject.Properties['includedFrameworks']) 'runtimeconfig declares bundled frameworks'
    Assert ((Test-Path (Join-Path $installDir 'hostfxr.dll')) -and (Test-Path (Join-Path $installDir 'coreclr.dll'))) '.NET runtime files installed with the app'

    Start-Sufler
    $log = Get-Content $appLog -Raw
    Assert ($log -match 'Sufler [\d.]+ starting') 'Sufler writes its start line to the log'
    Assert ($log -notmatch 'Unhandled') 'no unhandled exceptions in the log'
    $runValue = Get-RunValue
    Assert ($null -ne $runValue -and $runValue.Sufler -like "*$exe*") 'autostart entry points to the installed exe'

    # Upgrade while Sufler is running: Setup must ask it to exit instead of killing it.
    Assert ((Invoke-Silently $Setup 'upgrade.log') -eq 0) 'upgrade over a running instance exit code is 0'
    Assert (Wait-Until { (Get-SuflerCount) -eq 0 } 10) 'running Sufler was closed by Setup'
    Assert ((Get-Content $appLog -Raw) -match 'Exit requested by another process') 'Sufler exited on request'
    Assert ((Get-Content (Join-Path $logDir 'upgrade.log') -Raw) -notmatch 'terminating it') 'Setup did not need taskkill'

    # Uninstall while Sufler is running.
    Start-Sufler
    $uninstaller = Join-Path $installDir 'unins000.exe'
    Assert (Test-Path $uninstaller) 'uninstaller present'
    Assert ((Invoke-Silently $uninstaller 'uninstall.log') -eq 0) 'uninstall exit code is 0'
    Assert (Wait-Until { -not (Test-Path $installDir) } 30) 'install folder removed'
    Assert ((Get-SuflerCount) -eq 0) 'Sufler is not running after uninstall'
    Assert (-not (Test-Path $uninstallKey)) 'uninstall entry removed'
    Assert (-not (Test-Path $shortcut)) 'Start menu shortcut removed'
    Assert ($null -eq (Get-RunValue)) 'autostart entry removed'
    Assert (Test-Path $dataDir) 'silent uninstall keeps the downloaded data and settings'
    Write-Host 'All installer checks passed.'
}
finally
{
    if (Test-Path $appLog)
    {
        Copy-Item $appLog (Join-Path $logDir 'sufler.log')
    }
}
