#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][uri]$Origin,
    [Parameter(Mandatory)][ValidateSet('vpn','payroll')][string]$Service,
    [ValidateSet('integration','production')][string]$ExpectedProfile='production',
    [switch]$RequireObserved,
    [switch]$RequireNoOutstanding
)
$ErrorActionPreference='Stop'
if($Origin.UserInfo -or $Origin.Query -or $Origin.Fragment -or $Origin.AbsolutePath -ne '/' -or
    ($ExpectedProfile -eq 'integration' -and ($Origin.Scheme -ne 'http' -or $Origin.Host -ne '127.0.0.1')) -or
    ($ExpectedProfile -eq 'production' -and $Origin.Scheme -ne 'https')){
    throw 'Use the explicitly authorised HTTPS ServiceMind pilot origin or the isolated HTTP loopback integration fixture.'
}
$token=$env:SERVICEMIND_QUALIFICATION_TOKEN
if([string]::IsNullOrWhiteSpace($token)){throw 'Supply a scoped automation manager or reviewer token through SERVICEMIND_QUALIFICATION_TOKEN.'}
try{
    $argsForRequest=@{Uri=[Uri]::new($Origin,"api/automation/qualification?service=$Service");Method='GET';Headers=@{Authorization="Bearer $token"};TimeoutSec=10;MaximumRedirection=0}
    if($ExpectedProfile -eq 'integration'){$argsForRequest.NoProxy=$true}
    $result=Invoke-RestMethod @argsForRequest
    if($result.profile -ne $ExpectedProfile -or $result.service -ne $Service){throw 'Qualification provenance or service did not match the authorised pilot.'}
    $result|ConvertTo-Json -Depth 8
    if($RequireObserved -and @($result.checks|Where-Object {$_.required -ne $false -and (!$_.configured -or $_.evidenceCount -lt 1)}).Count){throw 'One or more required integration checks lack configured, recorded evidence.'}
    if($RequireNoOutstanding -and @($result.checks|Where-Object {$_.outstanding -gt 0}).Count){throw 'Outstanding integration evidence requires investigation.'}
}finally{$token=$null}
