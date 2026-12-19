#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Binary,[Parameter(Mandatory)][string]$DataPath)

$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')
$data=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath)
if(Test-Path -LiteralPath $data){throw 'Choose a new data directory for the synthetic analytics fixture.'}
$hostRun=Start-LabHost -Binary $Binary -HostArguments @('--ServiceMind:Profile','demo','--Demo:Data',$data)
Stop-LabHost $hostRun
node --experimental-sqlite (Join-Path $PSScriptRoot 'seed-analytics-fixture.mjs') (Join-Path $data 'application.db')
if($LASTEXITCODE){throw 'Synthetic analytics fixture creation failed.'}
Write-Output "Analytics fixture created in $data. Run the demo using that data directory."
