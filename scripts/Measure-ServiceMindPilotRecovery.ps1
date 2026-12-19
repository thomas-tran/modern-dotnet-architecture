#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][uri]$Origin,
    [Parameter(Mandatory)][string]$MarkerIncidentId,
    [ValidateSet('application-replica','managed-database')][string]$Scenario,
    [ValidateRange(30,300)][int]$Seconds=120,
    [Parameter(Mandatory)][string]$EvidencePath
)
$ErrorActionPreference='Stop'
if(!$Origin.IsAbsoluteUri -or $Origin.Scheme -ne 'https' -or $Origin.UserInfo -or $Origin.AbsolutePath -ne '/' -or $Origin.Query -or $Origin.Fragment -or
    $MarkerIncidentId -notmatch '^[a-zA-Z0-9-]{1,64}$' -or !$Scenario -or (Test-Path -LiteralPath $EvidencePath)){
    throw 'Use the authorised HTTPS pilot, a synthetic marker ID, an explicit recovery scenario and a new evidence file.'
}
if([string]::IsNullOrWhiteSpace($env:SERVICEMIND_PILOT_TOKEN)){throw 'Supply a scoped pilot token through SERVICEMIND_PILOT_TOKEN.'}
$handler=[Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect=$false
$http=[Net.Http.HttpClient]::new($handler)
$http.Timeout=[TimeSpan]::FromSeconds(5)
$http.DefaultRequestHeaders.Authorization=[Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$env:SERVICEMIND_PILOT_TOKEN)
$samples=[Collections.Generic.List[object]]::new()
$report=[ordered]@{reference='recovery-'+[guid]::NewGuid().ToString('N');origin=$Origin.AbsoluteUri;scenario=$Scenario;marker=$MarkerIncidentId;startedAt=[DateTimeOffset]::UtcNow.ToString('o');seconds=$Seconds}
function Probe{
    $timer=[Diagnostics.Stopwatch]::StartNew()
    $healthStatus=0;$markerStatus=0;$valid=$false
    $at=[DateTimeOffset]::UtcNow
    try{
        $health=$http.GetAsync([uri]::new($Origin,'health/ready')).GetAwaiter().GetResult()
        try{$healthStatus=[int]$health.StatusCode}finally{$health.Dispose()}
        $marker=$http.GetAsync([uri]::new($Origin,"api/desk/incidents/$MarkerIncidentId")).GetAwaiter().GetResult()
        try{
            $markerStatus=[int]$marker.StatusCode
            if($marker.IsSuccessStatusCode){
                $value=$marker.Content.ReadAsStringAsync().GetAwaiter().GetResult()|ConvertFrom-Json
                $valid=$value.incident.id -eq $MarkerIncidentId -and $value.incident.state -eq 'verified'
            }
        }finally{$marker.Dispose()}
    }catch{}
    [pscustomobject]@{at=$at.ToString('o');healthStatus=$healthStatus;markerStatus=$markerStatus;valid=$valid;elapsedMs=[math]::Round($timer.Elapsed.TotalMilliseconds)}
}
try{
    $baseline=Probe
    if($baseline.healthStatus -ne 200 -or !$baseline.valid){throw 'Establish a healthy pilot and an accessible verified synthetic marker before introducing a fault.'}
    $samples.Add($baseline)
    Write-Information "Ready for the authorised $Scenario exercise. Probing the marker and readiness until the configured duration elapses." -InformationAction Continue
    $clock=[Diagnostics.Stopwatch]::StartNew()
    while($clock.Elapsed.TotalSeconds -lt $Seconds){
        $samples.Add((Probe))
        Start-Sleep -Milliseconds 1000
    }
    $failures=@($samples|Where-Object {$_.healthStatus -ne 200 -or !$_.valid})
    $report.outageObserved=$failures.Count -gt 0
    $lastThree=@($samples|Select-Object -Last 3)
    $report.stableAtEnd=$lastThree.Count -eq 3 -and @($lastThree|Where-Object {$_.healthStatus -ne 200 -or !$_.valid}).Count -eq 0
    $report.observedRecoverySeconds=$null
    if($report.outageObserved -and $report.stableAtEnd){
        $afterLastFailure=@($samples|Where-Object {([DateTimeOffset]$_.at) -gt ([DateTimeOffset]$failures[-1].at)}|Select-Object -First 1)
        $report.observedRecoverySeconds=[math]::Round((([DateTimeOffset]$afterLastFailure[0].at)-([DateTimeOffset]$failures[0].at)).TotalSeconds,2)
    }
    $report.reviewRequirement='Correlate the probe interval with the actual Azure fault operation and retained committed-marker evidence. An uninterrupted probe sequence requires separate proof that the fault occurred.'
}catch{
    $report.state='blocked';$report.detail=$_.Exception.Message
}finally{$http.Dispose()}
$report.finishedAt=[DateTimeOffset]::UtcNow.ToString('o')
$report.samples=$samples.ToArray()
$report|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $EvidencePath -Encoding utf8
Get-Content -LiteralPath $EvidencePath
if($report.state -eq 'blocked' -or !$report.stableAtEnd){exit 1}
