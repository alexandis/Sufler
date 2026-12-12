<#
.SYNOPSIS
CI check of the portable build: it runs from an arbitrary folder and exits on request.

.DESCRIPTION
Runs on a disposable GitHub Actions machine. It changes the current user's Sufler autostart entry.
#>
param([Parameter(Mandatory = $true)][string]$Exe)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$Exe = (Resolve-Path $Exe).Path
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$appLog = Join-Path $env:LOCALAPPDATA 'Sufler\sufler.log'
# A folder name with a space, outside any install location. RUNNER_TEMP is a long path;
# GetTempPath() may return an 8.3 short one, which would not match the autostart entry.
$tempRoot = $env:RUNNER_TEMP
if (-not $tempRoot)
{
    $tempRoot = [System.IO.Path]::GetTempPath()
}
$folder = Join-Path $tempRoot 'Portable test'
$target = Join-Path $folder 'Sufler.exe'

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

function Get-SuflerCount
{
    return @(Get-Process -Name 'Sufler' -ErrorAction SilentlyContinue).Count
}

# Only the lines written by this run.
function Get-NewLog
{
    if (-not (Test-Path $appLog))
    {
        return ''
    }
    return (@(Get-Content $appLog) | Select-Object -Skip $script:logLinesBefore) -join "`n"
}

$script:logLinesBefore = 0
if (Test-Path $appLog)
{
    $script:logLinesBefore = @(Get-Content $appLog).Count
}

try
{
    Assert ((Get-SuflerCount) -eq 0) 'no Sufler running before the test'
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    Copy-Item $Exe $target -Force
    Assert (@(Get-ChildItem $folder).Count -eq 1) 'the portable build is a single file'

    Start-Process -FilePath $target | Out-Null
    Assert (Wait-Until { (Get-SuflerCount) -gt 0 -and (Get-NewLog) -match 'Sufler [\d.]+ starting' } 60) 'portable Sufler starts'
    Start-Sleep -Seconds 5
    Assert ((Get-SuflerCount) -eq 1) 'portable Sufler keeps running'
    Assert ((Get-NewLog) -notmatch 'Unhandled') 'no unhandled exceptions in the log'
    $runValue = Get-ItemProperty -Path $runKey -Name 'Sufler' -ErrorAction SilentlyContinue
    Assert ($null -ne $runValue -and $runValue.Sufler -like "*$target*") 'autostart entry follows the portable location'

    $exitEvent = [System.Threading.EventWaitHandle]::OpenExisting('Local\Sufler.Exit')
    [void]$exitEvent.Set()
    $exitEvent.Dispose()
    Assert (Wait-Until { (Get-SuflerCount) -eq 0 } 15) 'portable Sufler exits on request'
    Assert ((Get-NewLog) -match 'Exit requested by another process') 'exit was requested, not forced'
    Write-Host 'All portable checks passed.'
}
finally
{
    Get-Process -Name 'Sufler' -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-ItemProperty -Path $runKey -Name 'Sufler' -ErrorAction SilentlyContinue
}
