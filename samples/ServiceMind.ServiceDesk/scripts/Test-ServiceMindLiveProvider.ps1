#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][uri]$Origin,
    [Parameter(Mandatory)][ValidateSet('vpn','payroll')][string]$Service,
    [Parameter(Mandatory)][ValidateSet('paging','remediation')][string]$Mode,
    [Parameter(Mandatory)][string]$ServiceMindRecordId,
    [string]$PagerDutyIncidentId,
    [string]$PagerDutyAlertId,
    [string]$PagerDutyServiceId,
    [ValidateSet('us','eu')][string]$PagerDutyRegion='us',
    [uri]$RemediationOrigin,
    [guid]$TenantId,
    [string]$ExpectedTargetId,
    [string]$ExpectedRecipe,
    [Parameter(Mandatory)][string]$EvidencePath
)
$ErrorActionPreference='Stop'
function Origin-IsValid([uri]$Value){$Value -and $Value.IsAbsoluteUri -and $Value.Scheme -eq 'https' -and !$Value.UserInfo -and $Value.AbsolutePath -eq '/' -and !$Value.Query -and !$Value.Fragment}
function Id-IsValid([string]$Value){$Value -match '^[a-zA-Z0-9-]{1,64}$'}
if(!(Origin-IsValid $Origin) -or !(Id-IsValid $ServiceMindRecordId) -or (Test-Path -LiteralPath $EvidencePath)){throw 'Supply the authorised HTTPS pilot, a valid record identifier and a new evidence path.'}
$report=[ordered]@{reference='provider-proof-'+[guid]::NewGuid().ToString('N');origin=$Origin.AbsoluteUri;service=$Service;mode=$Mode;startedAt=[DateTimeOffset]::UtcNow.ToString('o');checks=@()}
$handler=[Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect=$false
$http=[Net.Http.HttpClient]::new($handler)
$http.Timeout=[TimeSpan]::FromSeconds(10)
$http.MaxResponseContentBufferSize=1048576
function Read-Record([uri]$Url,[string]$Authorization){
    if(!$Authorization){throw 'A scoped read credential is required.'}
    $request=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Get,$Url)
    $request.Headers.TryAddWithoutValidation('Authorization',$Authorization)>$null
    $request.Headers.TryAddWithoutValidation('Accept','application/vnd.pagerduty+json;version=2, application/json')>$null
    try{
        $response=$http.SendAsync($request).GetAwaiter().GetResult()
        try{
            if(!$response.IsSuccessStatusCode){throw "Read failed with HTTP $([int]$response.StatusCode)."}
            $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()|ConvertFrom-Json
        }finally{$response.Dispose()}
    }finally{$request.Dispose()}
}
function Observe([string]$Id,[bool]$Pass){$report.checks+=@{id=$Id;state=if($Pass){'passed'}else{'failed'}}}
try{
    if([string]::IsNullOrWhiteSpace($env:SERVICEMIND_QUALIFICATION_TOKEN)){throw 'Provide the production qualification reader token.'}
    $scope=Read-Record ([uri]::new($Origin,"api/automation/qualification?service=$Service")) ('Bearer '+$env:SERVICEMIND_QUALIFICATION_TOKEN)
    if($scope.profile -ne 'production' -or $scope.service -ne $Service){throw 'Expected the deployed production profile and selected service.'}
    Observe 'production-profile' $true
    if($Mode -eq 'paging'){
        if(!(Id-IsValid $PagerDutyIncidentId) -or !(Id-IsValid $PagerDutyAlertId) -or !(Id-IsValid $PagerDutyServiceId) -or
            [string]::IsNullOrWhiteSpace($env:SERVICEMIND_PAGING_TOKEN) -or [string]::IsNullOrWhiteSpace($env:SERVICEMIND_PAGERDUTY_READ_TOKEN)){throw 'Provide the dedicated PagerDuty incident, alert, service and read credentials.'}
        $local=Read-Record ([uri]::new($Origin,"api/paging/deliveries/$ServiceMindRecordId")) ('Bearer '+$env:SERVICEMIND_PAGING_TOKEN)
        $deliveries=@($local.deliveries)
        $keys=@($deliveries.dedupKey|Sort-Object -Unique)
        $queue=if($Service -eq 'vpn'){'network-on-call'}else{'payroll-on-call'}
        $actions=@($deliveries.action|Sort-Object -Unique)
        $complete=$deliveries.Count -eq 3 -and $keys.Count -eq 1 -and @($deliveries|Where-Object {$_.state -ne 'accepted' -or $_.queue -ne $queue -or !$_.acceptedAt -or $_.incidentId -ne $ServiceMindRecordId}).Count -eq 0 -and
            @('trigger','acknowledge','resolve'|Where-Object {$_ -notin $actions}).Count -eq 0
        Observe 'local-paging-lifecycle' $complete
        $pdHost=if($PagerDutyRegion -eq 'eu'){'api.eu.pagerduty.com'}else{'api.pagerduty.com'}
        $personnelRead='Token token='+$env:SERVICEMIND_PAGERDUTY_READ_TOKEN
        $actual=Read-Record ([uri]"https://$pdHost/incidents/$PagerDutyIncidentId/alerts/$PagerDutyAlertId") $personnelRead
        $alert=$actual.alert
        Observe 'pagerduty-alert-correlation' ($complete -and $alert.id -eq $PagerDutyAlertId -and $alert.incident.id -eq $PagerDutyIncidentId -and $alert.service.id -eq $PagerDutyServiceId -and $alert.alert_key -ceq $keys[0] -and $alert.status -eq 'resolved' -and $alert.suppressed -eq $false)
        $report.record=@{incident=$ServiceMindRecordId;dedupKey=if($keys.Count -eq 1){$keys[0]}else{$null};pagerDutyIncident=$PagerDutyIncidentId;pagerDutyAlert=$PagerDutyAlertId;pagerDutyService=$PagerDutyServiceId}
        $report.reviewRequirement='Obtain the approved recipient confirmation and inspect the PagerDuty notification and acknowledgement timeline before independently accepting the paging gate.'
    }else{
        if(!(Origin-IsValid $RemediationOrigin) -or $TenantId -eq [guid]::Empty -or !(Id-IsValid $ExpectedTargetId) -or !(Id-IsValid $ExpectedRecipe) -or
            [string]::IsNullOrWhiteSpace($env:SERVICEMIND_REMEDIATION_TOKEN) -or [string]::IsNullOrWhiteSpace($env:SERVICEMIND_PROVIDER_READ_TOKEN)){throw 'Provide the exact disposable target, recipe, authorized provider origin, tenant and scoped read credentials.'}
        $run=Read-Record ([uri]::new($Origin,"api/integrations/remediations/$ServiceMindRecordId")) ('Bearer '+$env:SERVICEMIND_REMEDIATION_TOKEN)
        $item=$run.item
        $matched=$item.id -eq $ServiceMindRecordId -and $item.service -eq $Service -and $item.targetId -eq $ExpectedTargetId -and $item.recipe -eq $ExpectedRecipe -and
            $item.state -eq 'completed' -and $item.attempts -eq 1 -and $run.dispatchSealed -and $item.verifiedAt -and $item.providerReference -and
            $item.reviewerId -and $item.reviewerId -ne $item.requesterId -and (Id-IsValid $item.operation) -and (Id-IsValid $item.incidentId)
        Observe 'local-remediation-recovery' $matched
        if(!$matched){throw 'The local remediation record lacks the expected independently approved, verified identity.'}
        $incident=Read-Record ([uri]::new($Origin,"api/desk/incidents/$($item.incidentId)")) ('Bearer '+$env:SERVICEMIND_REMEDIATION_TOKEN)
        Observe 'verified-incident' ($incident.incident.state -eq 'verified')
        $external=Read-Record ([uri]::new($RemediationOrigin,"v1/tenants/$TenantId/remediations/$($item.operation)")) ('Bearer '+$env:SERVICEMIND_PROVIDER_READ_TOKEN)
        Observe 'provider-operation-correlation' ($external.tenant -eq $TenantId.ToString() -and $external.operation -ceq $item.operation -and $external.service -eq $Service -and
            $external.targetId -ceq $ExpectedTargetId -and $external.recipe -ceq $ExpectedRecipe -and $external.state -eq 'succeeded' -and $external.healthy -eq $true -and $external.reference -ceq $item.providerReference)
        $report.record=@{run=$item.id;incident=$item.incidentId;operation=$item.operation;target=$ExpectedTargetId;recipe=$ExpectedRecipe}
        $report.reviewRequirement='Inspect the provider audit and managed disposable target health, including exactly one effect for the operation key, before independently accepting the remediation gate.'
    }
}catch{
    $report.checks+=@{id='read-verification-blocker';state='blocked';detail=$_.Exception.Message}
}finally{$http.Dispose()}
$report.finishedAt=[DateTimeOffset]::UtcNow.ToString('o')
$report|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $EvidencePath -Encoding utf8
Get-Content -LiteralPath $EvidencePath
if(@($report.checks|Where-Object state -ne 'passed').Count){exit 1}
