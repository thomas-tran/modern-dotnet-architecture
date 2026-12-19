#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][uri]$SourceOrigin,
    [Parameter(Mandatory)][uri]$RestoreOrigin,
    [Parameter(Mandatory)][string]$BeforeMarkerId,
    [Parameter(Mandatory)][string]$AfterMarkerId,
    [Parameter(Mandatory)][datetimeoffset]$RestorePoint,
    [Parameter(Mandatory)][string]$EvidencePath
)
$ErrorActionPreference='Stop'
function Valid-Origin([uri]$Origin){$Origin.IsAbsoluteUri -and $Origin.Scheme -eq 'https' -and !$Origin.UserInfo -and $Origin.AbsolutePath -eq '/' -and !$Origin.Query -and !$Origin.Fragment}
if(!(Valid-Origin $SourceOrigin) -or !(Valid-Origin $RestoreOrigin) -or $SourceOrigin -eq $RestoreOrigin -or $BeforeMarkerId -eq $AfterMarkerId -or
    $BeforeMarkerId -notmatch '^[a-zA-Z0-9-]{1,64}$' -or $AfterMarkerId -notmatch '^[a-zA-Z0-9-]{1,64}$' -or (Test-Path -LiteralPath $EvidencePath)){
    throw 'Provide distinct authorised HTTPS pilot and verification-only origins, two synthetic marker IDs and a new evidence file.'
}
if(@($env:SERVICEMIND_PILOT_TOKEN,$env:SERVICEMIND_RESTORE_TOKEN,$env:SERVICEMIND_RESTORE_QUALIFICATION_TOKEN|Where-Object {[string]::IsNullOrWhiteSpace($_)}).Count){throw 'Supply scoped pilot, restore and restore qualification reader tokens through the environment.'}
$report=[ordered]@{reference='restore-proof-'+[guid]::NewGuid().ToString('N');startedAt=[DateTimeOffset]::UtcNow.ToString('o');source=$SourceOrigin.AbsoluteUri;restore=$RestoreOrigin.AbsoluteUri;restorePoint=$RestorePoint.ToUniversalTime().ToString('o');beforeMarker=$BeforeMarkerId;afterMarker=$AfterMarkerId;checks=@()}
function Read-View([uri]$Origin,[string]$Path,[string]$Token){
    Invoke-WebRequest -Uri ([uri]::new($Origin,$Path)) -Headers @{Authorization="Bearer $Token"} -MaximumRedirection 0 -SkipHttpErrorCheck -TimeoutSec 10
}
function Check([string]$Name,[bool]$Passed){$report.checks+=@{id=$Name;state=if($Passed){'passed'}else{'failed'}}}
try{
    $sourceSession=Read-View $SourceOrigin 'session' $env:SERVICEMIND_PILOT_TOKEN
    $restoreSession=Read-View $RestoreOrigin 'session' $env:SERVICEMIND_RESTORE_TOKEN
    $sourceIdentity=$sourceSession.Content|ConvertFrom-Json
    $restoreIdentity=$restoreSession.Content|ConvertFrom-Json
    if($sourceSession.StatusCode -ne 200 -or $restoreSession.StatusCode -ne 200 -or
        $sourceIdentity.profile -ne 'production' -or $restoreIdentity.profile -ne 'production' -or
        !$sourceIdentity.authenticated -or !$restoreIdentity.authenticated -or $sourceIdentity.id -ne $restoreIdentity.id){
        throw 'Use the same assigned human identity in the source and restored pilot.'
    }
    Check 'same-reader' $true
    $sourceBefore=Read-View $SourceOrigin "api/desk/incidents/$BeforeMarkerId" $env:SERVICEMIND_PILOT_TOKEN
    $sourceAfter=Read-View $SourceOrigin "api/desk/incidents/$AfterMarkerId" $env:SERVICEMIND_PILOT_TOKEN
    if($sourceBefore.StatusCode -ne 200 -or $sourceAfter.StatusCode -ne 200){throw 'Source markers must both be visible to the trusted scoped reader.'}
    $before=($sourceBefore.Content|ConvertFrom-Json).incident
    $after=($sourceAfter.Content|ConvertFrom-Json).incident
    $point=$RestorePoint.ToUnixTimeSeconds()
    Check 'source-marker-order-and-scope' ($before.id -eq $BeforeMarkerId -and $after.id -eq $AfterMarkerId -and $before.openedAt -lt $point -and $after.openedAt -gt $point -and $before.owner -eq $after.owner -and $before.service -eq $after.service -and $before.queue -eq $after.queue)
    $restoredBefore=Read-View $RestoreOrigin "api/desk/incidents/$BeforeMarkerId" $env:SERVICEMIND_RESTORE_TOKEN
    $restoredAfter=Read-View $RestoreOrigin "api/desk/incidents/$AfterMarkerId" $env:SERVICEMIND_RESTORE_TOKEN
    $retained=if($restoredBefore.StatusCode -eq 200){($restoredBefore.Content|ConvertFrom-Json).incident}else{$null}
    Check 'pre-point-marker-preserved' ($retained.id -eq $BeforeMarkerId -and $retained.openedAt -eq $before.openedAt -and $retained.owner -eq $before.owner)
    Check 'post-point-marker-absent' ($restoredAfter.StatusCode -eq 404)
    foreach($service in @('vpn','payroll')){
        $view=Read-View $RestoreOrigin "api/automation/qualification?service=$service" $env:SERVICEMIND_RESTORE_QUALIFICATION_TOKEN
        $q=if($view.StatusCode -eq 200){$view.Content|ConvertFrom-Json}else{$null}
        $disabled=@($q.checks|Where-Object {$_.module -in @('paging','remediation','advanced-automation') -and !$_.configured})
        Check "restore-connectors-disabled-$service" ($q.profile -eq 'production' -and $q.service -eq $service -and $disabled.Count -eq 3)
    }
    $report.reviewRequirement='Correlate marker timestamps with the actual Azure restore operation, verify the source and restored role assignments and independent approval records, and record elapsed restore time and achieved RPO.'
}catch{$report.checks+=@{id='restore-check-blocker';state='blocked';detail=$_.Exception.Message}}
$report.finishedAt=[DateTimeOffset]::UtcNow.ToString('o')
$report|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $EvidencePath -Encoding utf8
Get-Content -LiteralPath $EvidencePath
if(@($report.checks|Where-Object state -ne 'passed').Count){exit 1}
