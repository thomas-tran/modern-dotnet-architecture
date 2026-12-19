#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Binary, [Parameter(Mandatory)][string]$DataPath)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')
$data = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath)
if (Test-Path -LiteralPath $data) { throw 'Choose a fresh demo data directory.' }

function Invoke-EquipmentRequest($Actor, $Method, $Path, $Body = $null, [int]$Code = 200, $Key = '') {
    $headers = @{}
    if ($Actor) { $headers['X-Demo-Actor'] = $Actor }
    if ($Key) { $headers['Idempotency-Key'] = $Key }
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

function Assert-Equipment([bool]$Condition, [string]$Failure) {
    if (-not $Condition) { throw $Failure }
}

$root = '/api/equipment/requests'
$path = "$root/headset-1"
$original = @{ id = 'headset-1'; model = 'wired-usb' }
$revision = @{ expectedRevision = 2 }
$approved = @{ expectedRevision = 2; outcome = 'approved' }
$dispatch = @{ expectedRevision = 2; reference = 'Dispatch 42' }
$server = $null
try {
    $server = Start-LabHost -Binary $Binary -HostArguments @('--Demo:Data', $data)
    Assert-Equipment ((Invoke-EquipmentRequest '' GET /desk.html).Contains('/equipment.html')) 'Service desk lab has no equipment link.'
    Assert-Equipment ((Invoke-EquipmentRequest '' GET /equipment.html).Contains('/equipment.js')) 'Equipment page is missing.'
    $catalogue = Invoke-EquipmentRequest maya GET /api/equipment/catalogue
    Assert-Equipment ($catalogue.version -eq 1 -and $catalogue.models.Count -eq 2) 'Unexpected headset catalogue.'
    $null = Invoke-EquipmentRequest '' GET $root $null 401
    $null = Invoke-EquipmentRequest maya POST $root @{ id = 'invalid'; model = 'unknown' } 400
    $first = Invoke-EquipmentRequest maya POST $root $original 201
    Assert-Equipment ($first.state -eq 'pending-review' -and $first.revision -eq 1 -and !$first.dispatch) 'New terms are incorrect.'
    $null = Invoke-EquipmentRequest daniel POST $root $original 404
    Assert-Equipment ((Invoke-EquipmentRequest daniel GET $root).Count -eq 0) 'A different employee can list the request.'
    $null = Invoke-EquipmentRequest other-reviewer GET $path $null 404
    $null = Invoke-EquipmentRequest assistant GET $path $null 403
    $null = Invoke-EquipmentRequest oliver POST "$path/dispatch" @{ expectedRevision = 1; reference = 'Too early' } 409
    $old = Invoke-EquipmentRequest priya GET $path
    $updated = Invoke-EquipmentRequest maya PUT "$path/terms" @{ expectedRevision = 1; model = 'wireless' }
    Assert-Equipment ($updated.revision -eq 2 -and $updated.model -eq 'wireless') 'Model change did not create revision 2.'
    $null = Invoke-EquipmentRequest maya POST $root $original
    $null = Invoke-EquipmentRequest maya POST $root @{ id = 'headset-1'; model = 'wireless' } 409
    $null = Invoke-EquipmentRequest priya POST "$path/decision" @{ expectedRevision = $old.revision; outcome = 'approved' } 409 'approve-old'
    $null = Invoke-EquipmentRequest maya POST "$path/decision" $approved 403 'self'
    $null = Invoke-EquipmentRequest assistant POST "$path/decision" $approved 403 'agent'
    $null = Invoke-EquipmentRequest other-reviewer POST "$path/decision" $approved 404 'different-tenant'
    $null = Invoke-EquipmentRequest priya POST "$path/decision" $approved 400

    $decision = Invoke-EquipmentRequest priya POST "$path/decision" $approved 200 'approval-2'
    $queued = Invoke-EquipmentRequest oliver GET $path
    Assert-Equipment ($queued.state -eq 'pending-dispatch' -and $queued.dispatch.id -and
        !$queued.dispatch.dispatchedAt -and $queued.decision.id -eq $decision.id) 'Approval did not retain one pending task.'
    $null = Invoke-EquipmentRequest priya POST "$path/decision" @{ expectedRevision = 2; outcome = 'declined' } 409 'approval-2'
    $null = Invoke-EquipmentRequest maya PUT "$path/terms" @{ expectedRevision = 2; model = 'wired-usb' } 409
    $null = Invoke-EquipmentRequest maya POST "$path/receipt" $revision 409
    $null = Invoke-EquipmentRequest priya POST "$path/dispatch" $dispatch 403

    Stop-LabHost $server
    $server = $null
    $server = Start-LabHost -Binary $Binary -HostArguments @('--Demo:Data', $data)
    $replay = Invoke-EquipmentRequest priya POST "$path/decision" $approved 200 'approval-2'
    $stillQueued = Invoke-EquipmentRequest oliver GET $path
    Assert-Equipment ($replay.id -eq $decision.id -and $replay.decidedAt -eq $decision.decidedAt -and
        $stillQueued.dispatch.id -eq $queued.dispatch.id) 'Restart or retry changed the decision or dispatch task.'
    $sent = Invoke-EquipmentRequest oliver POST "$path/dispatch" $dispatch
    $sentAgain = Invoke-EquipmentRequest oliver POST "$path/dispatch" $dispatch
    Assert-Equipment ($sent.state -eq 'dispatched' -and !$sent.dispatch.receivedAt -and
        $sent.dispatch.dispatchedAt -eq $sentAgain.dispatch.dispatchedAt) 'Dispatch was duplicated or treated as receipt.'
    $null = Invoke-EquipmentRequest oliver POST "$path/dispatch" @{ expectedRevision = 2; reference = 'Changed' } 409
    $null = Invoke-EquipmentRequest daniel POST "$path/receipt" $revision 404
    $received = Invoke-EquipmentRequest maya POST "$path/receipt" $revision
    $receivedAgain = Invoke-EquipmentRequest maya POST "$path/receipt" $revision
    Assert-Equipment ($received.state -eq 'received' -and $received.dispatch.receivedAt -and
        $received.dispatch.receivedAt -eq $receivedAgain.dispatch.receivedAt) 'Receipt was missing or changed under retry.'

    $declinedPath = "$root/headset-2"
    $null = Invoke-EquipmentRequest maya POST $root @{ id = 'headset-2'; model = 'wired-usb' } 201
    $null = Invoke-EquipmentRequest priya POST "$declinedPath/decision" @{ expectedRevision = 1; outcome = 'declined' } 200 'decline-1'
    $declined = Invoke-EquipmentRequest oliver GET $declinedPath
    Assert-Equipment ($declined.state -eq 'declined' -and !$declined.dispatch) 'A declined request created work.'
    $null = Invoke-EquipmentRequest oliver POST "$declinedPath/dispatch" @{ expectedRevision = 1; reference = 'Declined' } 409

    Write-Output 'Equipment passed stale approval, caller isolation, decision replay after restart, dispatch, receipt and decline.'
}
finally {
    if ($server) { Stop-LabHost $server }
}
