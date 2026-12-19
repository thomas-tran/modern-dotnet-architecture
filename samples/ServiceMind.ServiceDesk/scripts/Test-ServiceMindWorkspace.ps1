#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Binary, [Parameter(Mandatory)][string]$DataPath, [string]$Chrome)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')
$data = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath)
if (Test-Path -LiteralPath $data) { throw 'Choose a fresh workspace data directory.' }
$previousUrl = $env:SERVICEMIND_BROWSER_URL
$previousChrome = $env:SERVICEMIND_CHROME
$server = Start-LabHost -Binary $Binary -HostArguments @('--Demo:Data', $data)
try {
    $env:SERVICEMIND_BROWSER_URL = $server.Address
    if ($Chrome) { $env:SERVICEMIND_CHROME = (Resolve-Path -LiteralPath $Chrome).Path }
    Push-Location (Join-Path $PSScriptRoot '../frontend')
    try {
        npm test
        if ($LASTEXITCODE) { throw 'React workspace verification failed.' }
    }
    finally { Pop-Location }
}
finally {
    Stop-LabHost $server
    $env:SERVICEMIND_BROWSER_URL = $previousUrl
    $env:SERVICEMIND_CHROME = $previousChrome
}
