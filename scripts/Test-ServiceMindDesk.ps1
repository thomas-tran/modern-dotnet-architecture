#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Binary, [Parameter(Mandatory)][string]$DataPath)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')
$data = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath)
if (Test-Path -LiteralPath $data) { throw 'Choose a fresh demo data directory.' }

function Invoke-DeskRequest($Actor, $Method, $Path, $Body = $null, [int]$Code = 200) {
    $headers = @{}
    if ($Actor) { $headers['X-Demo-Actor'] = $Actor }
    $request = @{
        Uri = $server.Address + $Path; Method = $Method; Headers = $headers
        SkipHttpErrorCheck = $true; NoProxy = $true; TimeoutSec = 10
    }
    if ($null -ne $Body) {
        $request.ContentType = 'application/json'
        $request.Body = ConvertTo-Json -InputObject $Body -Compress
    }
    $response = Invoke-WebRequest @request
    if ([int]$response.StatusCode -ne $Code) {
        throw "$Actor $Method $Path returned $($response.StatusCode), expected $Code. $($response.Content)"
    }
    if ($response.Headers['Content-Type'] -match 'application/json') {
        return ,(ConvertFrom-Json -InputObject $response.Content -NoEnumerate)
    }
    return $response.Content
}

function Assert-Desk([bool]$Condition, [string]$Failure) {
    if (-not $Condition) { throw $Failure }
}

function Invoke-IncidentAction($Actor, $Id, [int]$Revision, $Action, $Note = $null, $Queue = $null, [int]$Code = 200) {
    Invoke-DeskRequest $Actor POST "/api/desk/incidents/$Id/actions" @{
        expectedRevision = $Revision; action = $Action; note = $Note; queue = $Queue
    } $Code
}

$incidents = '/api/desk/incidents'
$onCall = '/api/desk/on-call'
$updates = '/api/desk/payroll/updates'
$lookups = '/api/desk/payroll/lookups'
$arguments = @('--Demo:Data', $data, '--Demo:OllamaModel', 'offline-fixture', '--Demo:OllamaUrl', 'http://127.0.0.1:1')
$server = $null
try {
    $server = Start-LabHost -Binary $Binary -HostArguments $arguments
    Assert-Desk ((Invoke-DeskRequest '' GET /desk.html).Contains('/desk.js')) 'The desk browser entry point is missing.'
    $candidate = Invoke-DeskRequest maya POST /api/plans @{ id = 'offline-check'; ticket = 'Database for three days.' } 201
    Assert-Desk ($candidate.candidate.source -eq 'rules fallback') 'The local model outage was not exercised.'
    $null = Invoke-DeskRequest '' GET $incidents $null 401
    $null = Invoke-DeskRequest assistant GET $onCall $null 403
    $null = Invoke-DeskRequest maya GET $onCall $null 403

    $critical = @{ id = 'vpn-major'; service = 'vpn'; impact = 'organisation'; symptoms = 'No office can connect.' }
    $first = Invoke-DeskRequest maya POST $incidents $critical 201
    $repeat = Invoke-DeskRequest maya POST $incidents $critical
    $initialAlerts = Invoke-DeskRequest oliver GET $onCall
    Assert-Desk ($first.priority -eq 'p1' -and $repeat.openedAt -eq $first.openedAt -and
        $first.responseDue - $first.openedAt -eq 900 -and $initialAlerts.Count -eq 1 -and
        $initialAlerts[0].incidentId -eq 'vpn-major' -and $initialAlerts[0].queue -eq 'network-on-call') 'Critical intake did not retain exactly one alert.'
    $vpn = Invoke-DeskRequest maya POST $incidents @{
        id = 'vpn-maya'; service = 'vpn'; impact = 'individual'; symptoms = 'VPN fails after sign-in.'
    } 201
    $null = Invoke-DeskRequest daniel GET "$incidents/vpn-maya" $null 404
    $null = Invoke-DeskRequest other-reviewer GET "$incidents/vpn-maya" $null 404
    $null = Invoke-IncidentAction maya 'vpn-maya' 1 'escalate' 'Not allowed' -Code 403
    $null = Invoke-IncidentAction oliver 'vpn-maya' 1 'verify' -Code 403
    $triaged = Invoke-IncidentAction oliver 'vpn-maya' 1 'triage' 'PRIVATE-TICKET-NOTE'
    $null = Invoke-IncidentAction oliver 'vpn-maya' 1 'handoff' 'Stale action' 'network-support' 409
    $null = Invoke-IncidentAction oliver 'vpn-maya' 2 'handoff' 'Wrong queue' 'payroll-support' 409
    $handedOff = Invoke-IncidentAction oliver 'vpn-maya' 2 'handoff' 'Investigate client rollout.' 'network-support'
    Assert-Desk ($handedOff.queue -eq 'network-support' -and $handedOff.openedAt -eq $vpn.openedAt -and
        $handedOff.responseDue -eq $vpn.responseDue -and $triaged.respondedAt -and
        $handedOff.respondedAt -eq $triaged.respondedAt) 'Handoff changed the original clock or first acknowledgement.'
    $escalated = Invoke-IncidentAction oliver 'vpn-maya' 3 'escalate' 'Confirmed widespread reports.'
    $null = Invoke-IncidentAction oliver 'vpn-maya' 4 'escalate' 'Duplicate' -Code 409
    $pending = Invoke-DeskRequest oliver GET $onCall
    Assert-Desk ($escalated.priority -eq 'p1' -and $escalated.responseDue -eq $vpn.responseDue -and
        @($pending | Where-Object incidentId -eq 'vpn-maya').Count -eq 1) 'Escalation changed the deadline or did not create one alert.'
    $staffRead = Invoke-DeskRequest oliver GET "$incidents/vpn-maya"
    $ownerRead = Invoke-DeskRequest maya GET "$incidents/vpn-maya"
    Assert-Desk ($staffRead.activity.detail -contains 'PRIVATE-TICKET-NOTE' -and
        !$ownerRead.PSObject.Properties['activity'] -and ($ownerRead | ConvertTo-Json -Depth 6) -notmatch 'PRIVATE-TICKET-NOTE') 'Private activity crossed the operator boundary.'

    $draft = @{ id = 'payroll-outage'; status = 'outage'; message = 'Payroll submission is unavailable.' }
    $null = Invoke-DeskRequest maya POST $updates $draft 403
    $null = Invoke-DeskRequest maya GET $updates $null 403
    $null = Invoke-DeskRequest oliver POST $updates $draft 201
    $unknown = Invoke-DeskRequest maya POST $lookups @{ id = 'before-publication' } 201
    Assert-Desk ($unknown.status -eq 'unconfirmed' -and $null -eq $unknown.version -and $unknown.message -ne $draft.message) 'The unpublished update reached a requester.'
    $payroll = Invoke-DeskRequest maya POST $incidents @{
        id = 'payroll-maya'; service = 'payroll'; impact = 'individual'; symptoms = 'Cannot submit timesheet.'
    } 201
    $payrollHandoff = Invoke-IncidentAction oliver 'payroll-maya' 1 'handoff' 'Check payroll submission.' 'payroll-support'
    Assert-Desk ($payrollHandoff.queue -eq 'payroll-support' -and $payrollHandoff.responseDue -eq $payroll.responseDue) 'Payroll report was not handed off with the original deadline.'
    $null = Invoke-DeskRequest maya POST "$updates/payroll-outage/publication" @{ expectedVersion = 0 } 403
    $null = Invoke-DeskRequest oliver POST "$updates/payroll-outage/publication" @{ expectedVersion = 0 }
    $notice = Invoke-DeskRequest maya POST $lookups @{ id = 'after-publication' } 201
    $original = Invoke-DeskRequest maya POST $lookups @{ id = 'before-publication' }
    $otherTenant = Invoke-DeskRequest other-reviewer POST $lookups @{ id = 'after-publication' } 201
    Assert-Desk ($notice.status -eq 'outage' -and $notice.version -eq 1 -and $notice.message -eq $draft.message -and
        $original.status -eq 'unconfirmed' -and $otherTenant.status -eq 'unconfirmed') 'Publication, lookup replay or tenant isolation failed.'

    $null = Invoke-DeskRequest oliver POST $updates @{ id = 'payroll-restored'; status = 'restored'; message = 'Payroll submissions are available again.' } 201
    $null = Invoke-DeskRequest oliver POST "$updates/payroll-restored/publication" @{ expectedVersion = 0 } 409
    $whileDraft = Invoke-DeskRequest maya POST $lookups @{ id = 'restoration-draft' } 201
    Assert-Desk ($whileDraft.version -eq 1 -and $whileDraft.status -eq 'outage') 'An unpublished restoration replaced a published outage.'
    $null = Invoke-DeskRequest oliver POST "$updates/payroll-restored/publication" @{ expectedVersion = 1 }

    Stop-LabHost $server
    $server = $null
    $server = Start-LabHost -Binary $Binary -HostArguments $arguments
    $afterRestart = Invoke-DeskRequest oliver GET "$incidents/vpn-maya"
    $retainedAlerts = Invoke-DeskRequest oliver GET $onCall
    Assert-Desk ($afterRestart.incident.responseDue -eq $vpn.responseDue -and
        $afterRestart.incident.queue -eq 'network-support' -and $retainedAlerts.Count -eq 2) 'Restart lost the handoff, clock or alerts.'
    $null = Invoke-IncidentAction oliver 'vpn-maya' 4 'acknowledge-alert'
    $remaining = Invoke-DeskRequest oliver GET $onCall
    Assert-Desk ($remaining.Count -eq 1 -and $remaining[0].incidentId -eq 'vpn-major') 'Acknowledgement removed the wrong alert.'
    $resolution = Invoke-IncidentAction oliver 'vpn-maya' 5 'propose-fix' 'Reconnect with the approved VPN client.'
    Assert-Desk ($resolution.state -eq 'awaiting-confirmation' -and !$resolution.verifiedAt) 'A proposed fix was counted as verified.'
    $verified = Invoke-IncidentAction maya 'vpn-maya' 6 'verify'
    Assert-Desk ($verified.state -eq 'verified' -and $verified.verifiedAt) 'Requester confirmation was not recorded.'
    $restored = Invoke-DeskRequest maya POST $lookups @{ id = 'after-restart' } 201
    $stillOpen = Invoke-DeskRequest maya GET "$incidents/payroll-maya"
    Assert-Desk ($restored.status -eq 'restored' -and $restored.version -eq 2 -and
        $stillOpen.incident.state -eq 'open' -and !$stillOpen.incident.verifiedAt) 'Payroll lookup data was lost or counted as an incident repair.'
    Write-Output 'Service desk passed critical intake with the model offline, unique escalation, handoff, privacy, published payroll status and requester verification.'
}
finally {
    if ($server) { Stop-LabHost $server }
}
