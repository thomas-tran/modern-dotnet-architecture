#requires -Version 7.0
[CmdletBinding(DefaultParameterSetName = 'Process')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Process')][string]$Binary,
    [Parameter(Mandatory, ParameterSetName = 'Process')][string]$DataPath,
    [Parameter(Mandatory, ParameterSetName = 'Running')][uri]$Address
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')

$server = $null
if ($PSCmdlet.ParameterSetName -eq 'Process') {
    $dbPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath)
    if (Test-Path -LiteralPath $dbPath) { throw 'Choose a fresh demo data directory.' }
}
if ($PSCmdlet.ParameterSetName -eq 'Running' -and
    ($Address.Scheme -ne 'http' -or $Address.Host -ne '127.0.0.1' -or $Address.PathAndQuery -ne '/')) {
    throw 'Use a fresh demo host on HTTP loopback.'
}

function Request($Actor, $Method, $Path, $Body, [int]$Code = 200, $Key = '') {
    $message = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($Method), $base + $Path)
    try {
        if ($Actor) { $message.Headers.Add('X-Demo-Actor', $Actor) }
        if ($Key) { $message.Headers.Add('Idempotency-Key', $Key) }
        if ($null -ne $Body) {
            $message.Content = [Net.Http.StringContent]::new(
                ($Body | ConvertTo-Json -Compress -Depth 10), [Text.Encoding]::UTF8, 'application/json')
        }
        $reply = $client.SendAsync($message).GetAwaiter().GetResult()
        try {
            $content = $reply.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            if ([int]$reply.StatusCode -ne $Code) {
                throw "$Actor $Method $Path returned $([int]$reply.StatusCode), expected $Code. $content"
            }
            if ($content -and $reply.Content.Headers.ContentType.MediaType -eq 'application/json') {
                return ($content | ConvertFrom-Json)
            }
            return $content
        }
        finally { $reply.Dispose() }
    }
    finally { $message.Dispose() }
}

function Require([bool]$Check, [string]$Failure) {
    if (-not $Check) { throw $Failure }
}

function Wait-Plan($Actor, $Id, [scriptblock]$Until) {
    $limit = [Diagnostics.Stopwatch]::StartNew()
    do {
        $current = Request $Actor GET "/api/plans/$Id" $null
        if (& $Until $current) { return $current }
        Start-Sleep -Milliseconds 140
    } while ($limit.Elapsed.TotalSeconds -lt 15)
    throw "Timed out waiting for $Id. Last observation was $($current | ConvertTo-Json -Compress -Depth 8)"
}

function Wait-Ledger($Id, [scriptblock]$Until) {
    $limit = [Diagnostics.Stopwatch]::StartNew()
    do {
        $current = Request oliver GET "/api/operator/plans/$Id/ledger" $null
        if (& $Until $current) { return $current }
        Start-Sleep -Milliseconds 140
    } while ($limit.Elapsed.TotalSeconds -lt 15)
    throw "Timed out waiting for the $Id ledger. Last observation was $($current | ConvertTo-Json -Compress -Depth 8)"
}

function Set-Controls($Relay, $Timeline, $Provider, $LostReply, $PauseAfterLoss = $false) {
    $null = Request oliver PUT /api/operator/controls @{
        pauseRelay = $Relay; pauseTimeline = $Timeline; pauseProvider = $Provider; loseNextReply = $LostReply
        pauseAfterLostReply = $PauseAfterLoss
    }
}

$client = New-LabHttpClient
try {
    if ($PSCmdlet.ParameterSetName -eq 'Process') {
        # Point the intake analysis at a local model runner that is not there, so the rules fallback is exercised.
        $server = Start-LabHost -Binary $Binary -HostArguments @('--Demo:Data', $dbPath,
            '--Demo:OllamaModel', 'offline-fixture', '--Demo:OllamaUrl', 'http://127.0.0.1:1')
        $base = $server.Address
    }
    else { $base = $Address.GetLeftPart([UriPartial]::Authority) }

    Require ((Request '' GET /index.html $null).Contains('Inventory onboarding')) 'Onboarding lab entry point is missing.'
    Require ((Request '' GET /app.js $null).Contains('function render')) 'Browser script is missing.'
    $null = Request '' GET /api/plans $null 401
    Set-Controls $true $true $false $true
    $maya = Request maya POST /api/plans @{ id = 'P12'; ticket = 'Inventory database for seven days and team onboarding.' } 201
    Require ($maya.candidate.days -eq 7 -and $maya.state -eq 'draft') 'The extracted candidate failed.'
    if ($PSCmdlet.ParameterSetName -eq 'Process') {
        Require ($maya.candidate.source -eq 'rules fallback') 'The local model outage was not exercised.'
    }
    $first = Request maya PUT /api/plans/P12/terms @{ expectedRevision = 0; days = 7; reuseDatabase = $false }
    Require ($first.revision -eq 1) 'The first review revision was not retained.'
    $null = Request priya GET /api/plans/P12 $null
    $null = Request other-reviewer GET /api/plans/P12 $null 404
    $null = Request maya PUT /api/plans/P12/terms @{ expectedRevision = 1; days = 3; reuseDatabase = $false }
    $null = Request priya POST /api/plans/P12/approval @{ expectedRevision = 1 } 409 'maya-stale'
    $null = Request assistant POST /api/plans/P12/approval @{ expectedRevision = 2 } 403 'agent-denied'
    $approval = Request priya POST /api/plans/P12/approval @{ expectedRevision = 2 } 200 'maya-approve'
    $repeat = Request priya POST /api/plans/P12/approval @{ expectedRevision = 2 } 200 'maya-approve'
    Require ($approval.decisionId -eq $repeat.decisionId) 'An approval retry returned a different decision.'
    $null = Request priya POST /api/plans/P12/approval @{ expectedRevision = 1 } 409 'maya-approve'
    $null = Request priya POST /api/plans/P12/approval @{ expectedRevision = 2 } 409 'maya-second-key'
    $paused = Request oliver GET /api/operator/plans/P12/ledger $null
    Require (@($paused.provider).Count -eq 0) 'Provider work escaped the paused relay.'
    Require (@($paused.caseLedger.outbox | Where-Object kind -EQ 'PlanApproved').Count -eq 1) 'Approval event was not retained once.'
    Write-Output 'Maya: seven days changed to three. Stale and agent approvals refused. Receipt replay recovered one decision.'

    Set-Controls $false $true $false $true
    $partial = Wait-Plan maya P12 {
        param($plan)
        $plan.progress -eq 'waiting-training' -and @($plan.tasks | Where-Object state -EQ 'ready').Count -eq 3 -and
            @($plan.notifications).Count -eq 1
    }
    Require (@($partial.timeline).Count -eq 0) 'Timeline pause also changed the notification boundary.'
    $ledger = Request oliver GET /api/operator/plans/P12/ledger $null
    $dbEffect = @($ledger.provider | Where-Object kind -EQ 'database')
    Require ($dbEffect.Count -eq 1 -and $dbEffect[0].attributable) 'Provider recovery created the wrong database count.'
    $activity = Request maya GET /api/plans/P12 $null
    Require (@($activity.activity | Where-Object kind -EQ 'ProviderReplyLost').Count -ge 1) 'Lost reply was not recorded.'
    Set-Controls $false $false $false $false
    $null = Request oliver POST /api/plans/P12/training $null
    $full = Wait-Plan maya P12 { param($plan) $plan.progress -eq 'complete' -and @($plan.timeline).Count -gt 0 }
    Require (@($full.tasks).Count -eq 5) 'The plan does not cover all five tasks.'
    Require ($full.state -eq 'ready') 'Requests did not accept readiness.'
    $accepted = Request oliver GET /api/operator/plans/P12/ledger $null
    Require (@($accepted.caseLedger.outcomes | Where-Object accepted).Count -eq 5) 'Requests did not accept each task outcome.'

    $null = Request assistant POST /api/assistant/status @{ planId = 'P12' } 404
    $null = Request maya POST /api/plans/P12/grant @{ enabled = $true }
    $agent = Request assistant POST /api/assistant/status @{ planId = 'P12' }
    Require ($agent.progress -eq 'complete' -and $null -eq $agent.PSObject.Properties['ticket']) 'The assistant did not get a limited progress view.'
    $watch = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Get, "$base/api/plans/P12/progress")
    $watch.Headers.Add('X-Demo-Actor', 'assistant')
    $streamReply = $null
    $reader = $null
    $deadline = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(6))
    try {
        $streamReply = $client.SendAsync($watch, [Net.Http.HttpCompletionOption]::ResponseHeadersRead,
            $deadline.Token).GetAwaiter().GetResult()
        Require ($streamReply.IsSuccessStatusCode -and $streamReply.Content.Headers.ContentType.MediaType -eq 'text/event-stream') 'Sinew progress stream did not open.'
        $reader = [IO.StreamReader]::new($streamReply.Content.ReadAsStream())
        $line = $reader.ReadLineAsync($deadline.Token).AsTask().GetAwaiter().GetResult()
        Require ($line.StartsWith('data: ') -and $line.Contains('"complete"') -and -not $line.Contains('"ticket"')) 'Stream did not expose only permitted progress.'
        Require (($reader.ReadLineAsync($deadline.Token).AsTask().GetAwaiter().GetResult()) -eq '') 'Invalid progress event framing.'
        $null = Request maya POST /api/plans/P12/grant @{ enabled = $false }
        $afterRevoke = $reader.ReadLineAsync($deadline.Token).AsTask().GetAwaiter().GetResult()
        Require ($null -eq $afterRevoke) 'An existing stream remained open after revocation.'
    }
    finally {
        if ($null -ne $reader) { $reader.Dispose() }
        if ($null -ne $streamReply) { $streamReply.Dispose() }
        $watch.Dispose()
        $deadline.Dispose()
    }
    $null = Request assistant POST /api/assistant/status @{ planId = 'P12' } 404
    $null = Request maya POST /api/plans/P12/cancellation @{ expectedRevision = 2 }
    $cancelled = Wait-Plan maya P12 { param($plan) $plan.progress -eq 'cancelled-settled' }
    $preserved = @($cancelled.tasks | Where-Object kind -EQ 'repository')[0]
    Require ($preserved.state -eq 'preserved' -and $preserved.reference -eq 'inventory-contributor-maya') 'Existing repository access was removed.'
    $releasedLedger = Request oliver GET /api/operator/plans/P12/ledger $null
    $after = @($releasedLedger.provider | Where-Object kind -EQ 'database')
    Require ($after.Count -eq 1 -and $after[0].reference -eq $dbEffect[0].reference -and $after[0].released -and
        $after[0].releaseKey -eq ('release-' + $dbEffect[0].operation)) 'Release did not target the original database.'
    $confirmed = Wait-Ledger P12 { param($ledger) @($ledger.caseLedger.outcomes | Where-Object released).Count -eq 3 }
    Require (@($confirmed.caseLedger.outbox | Where-Object kind -EQ 'ReleaseResource').Count -eq 3) 'Requests did not release each created resource once.'
    Write-Output 'Maya: lost provider reply recovered one resource. Timeline caught up, assistant revocation held, and cancellation preserved existing access.'

    $daniel = Request daniel POST /api/plans @{ id = 'P84'; ticket = 'Inventory database until sprint end and team onboarding.' } 201
    Require ($null -eq $daniel.candidate.days) 'Ambiguous duration did not require clarification.'
    $null = Request daniel PUT /api/plans/P84/terms @{ expectedRevision = 0; days = 3; reuseDatabase = $false }
    $null = Request priya POST /api/plans/P84/approval @{ expectedRevision = 1 } 200 'daniel-approve'
    $beforeProof = Wait-Plan daniel P84 {
        param($plan)
        @($plan.tasks | Where-Object state -EQ 'waiting-training').Count -eq 3 -and
            @($plan.tasks | Where-Object state -EQ 'ready').Count -eq 2
    }
    Require (-not $beforeProof.trainingCurrent) 'Training assignment was treated as completion.'
    $challenge = Request daniel POST /api/plans/P84/evidence/challenge $null 201
    $holder = Request daniel POST /api/plans/P84/evidence/present @{ nonce = $challenge.nonce }
    $proof = @{ nonce = $challenge.nonce; presentation = $holder.presentation }
    $null = Request maya POST /api/plans/P84/evidence/verify $proof 409
    $verified = Request daniel POST /api/plans/P84/evidence/verify $proof
    Require ($verified.verified -and ('trainingPassed' -in $verified.disclosed) -and ('score' -notin $verified.disclosed)) 'Required selective disclosure was not accepted.'
    $null = Request daniel POST /api/plans/P84/evidence/verify $proof 409
    $done = Wait-Plan daniel P84 { param($plan) $plan.progress -eq 'complete' }
    Require ($done.trainingCurrent) 'Accepted evidence did not unlock the contractor tasks.'
    Write-Output 'Daniel: ambiguous intake required clarification. SD-JWT unlocked the intended tasks, withheld the score, and rejected replay.'

    Set-Controls $false $false $false $true $true
    $null = Request maya POST /api/plans @{ id = 'P13'; ticket = 'Database for three days.' } 201
    $null = Request maya PUT /api/plans/P13/terms @{ expectedRevision = 0; days = 3; reuseDatabase = $false }
    $null = Request priya POST /api/plans/P13/approval @{ expectedRevision = 1 } 200 'maya-late'
    $inFlight = Wait-Plan maya P13 { param($plan) $plan.progress -eq 'reconciling' }
    Require ($inFlight.state -eq 'approved') 'No unresolved allocation to cancel.'
    $null = Request maya POST /api/plans/P13/cancellation @{ expectedRevision = 1 }
    Set-Controls $false $false $false $false
    $settled = Wait-Plan maya P13 { param($plan) $plan.progress -eq 'cancelled-settled' }
    Require (@($settled.tasks | Where-Object { $_.kind -eq 'database' -and $_.state -eq 'released' }).Count -eq 1) 'Cancellation failed to release the late allocation.'
    $lateLedger = Wait-Ledger P13 {
        param($ledger) @($ledger.caseLedger.outcomes | Where-Object { $_.task -eq 'database' -and $_.released }).Count -eq 1
    }
    $late = @($lateLedger.caseLedger.outcomes | Where-Object task -EQ 'database')
    $lateEffect = @($lateLedger.provider | Where-Object kind -EQ 'database')
    Require ($late.Count -eq 1 -and $late[0].reason -eq 'cancelled' -and $late[0].released -and
        $lateEffect.Count -eq 1 -and $lateEffect[0].releaseKey -eq $late[0].releaseKey) 'The late success was not released once under its release key.'
    Write-Output 'Maya: a cancellation during an uncertain provider result released only that allocation.'

    if ($null -ne $server) {
        Stop-LabHost -HostRun $server
        $server = $null
        $server = Start-LabHost -Binary $Binary -HostArguments @('--Demo:Data', $dbPath)
        $base = $server.Address
        $persisted = Request maya GET /api/plans/P12 $null
        $persistedDaniel = Request daniel GET /api/plans/P84 $null
        Require ($persisted.progress -eq 'cancelled-settled' -and $persisted.decision -eq $approval.decisionId -and
            $persistedDaniel.progress -eq 'complete') 'Restart lost the accepted outcomes.'
        Write-Output "Onboarding state, provider outcomes and training receipt survived restart. Data retained at $dbPath"
    }
    $null = Request maya POST /api/operator/plans/P84/expire-database $null 403
    $null = Request oliver POST /api/operator/plans/P84/expire-database $null
    $expired = Wait-Plan daniel P84 {
        param($plan)
        @($plan.tasks | Where-Object { $_.kind -eq 'database' -and $_.state -eq 'released' }).Count -eq 1
    }
    Require ($expired.state -eq 'ready' -and $expired.progress -eq 'needs-attention') 'Expiry changed the case state or left the plan complete.'
    Require (@($expired.activity | Where-Object kind -EQ 'DatabaseExpired').Count -eq 1) 'Expiry was not recorded.'
    $null = Wait-Ledger P84 {
        param($ledger) @($ledger.caseLedger.outcomes | Where-Object { $_.task -eq 'database' -and $_.released }).Count -eq 1
    }
    Write-Output 'Daniel: database expiry released the exact allocation and retained the approval history.'
}
finally {
    if ($null -ne $server) { Stop-LabHost -HostRun $server }
    $client.Dispose()
}
