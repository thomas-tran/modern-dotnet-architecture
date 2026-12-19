param(
    [Parameter(Mandatory)][string]$Binary,
    [Parameter(Mandatory)][string]$Database
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')
$databasePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Database)
if (Test-Path -LiteralPath $databasePath) { throw 'Choose a new disposable database path.' }

function New-RequestMessage($Method, $Route, $Actor, $Body, $RetryKey) {
    $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($Method),
        "$($server.Address)/requests$Route")
    if ($Actor) { $request.Headers.Add('X-Lab-Actor', $Actor) }
    if ($RetryKey) { $request.Headers.Add('Idempotency-Key', $RetryKey) }
    if ($null -ne $Body) {
        $request.Content = [Net.Http.StringContent]::new(($Body | ConvertTo-Json -Compress),
            [Text.Encoding]::UTF8, 'application/json')
    }
    return $request
}

function Invoke-Request($Method, $Route, $Actor, $Body, [int]$Status, $RetryKey) {
    $request = New-RequestMessage $Method $Route $Actor $Body $RetryKey
    try {
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        try {
            $text = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            if ([int]$response.StatusCode -ne $Status) {
                throw "$Method $Route as $Actor returned $([int]$response.StatusCode), expected $Status. $text"
            }
            return $text | ConvertFrom-Json
        }
        finally { $response.Dispose() }
    }
    finally { $request.Dispose() }
}

function Assert-Case([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

$server = $null
$client = New-LabHttpClient
try {
    $server = Start-LabHost -Binary $Binary -HostArguments @('--database', $databasePath)
    $ticket = @{ id = 'R42'; ticket = 'Development database for 7 days.' }
    $intake = Invoke-Request POST / maya $ticket 201
    Assert-Case ($intake.state -eq 'awaiting-terms' -and $intake.revision -eq 0) 'Initial intake state'
    $null = Invoke-Request POST / maya $ticket 200
    $null = Invoke-Request POST / maya @{ id = 'R42'; ticket = 'A different request.' } 409
    $null = Invoke-Request GET /R42 '' $null 401
    $null = Invoke-Request GET /R42 other-reviewer $null 404
    $null = Invoke-Request GET /R42 assistant $null 403
    $null = Invoke-Request PUT /R42/terms priya @{ expectedRevision = 0; days = 7 } 404
    $null = Invoke-Request PUT /R42/terms maya @{ expectedRevision = 0; days = 8 } 400

    $seven = Invoke-Request PUT /R42/terms maya @{ expectedRevision = 0; days = 7 } 200
    Assert-Case ($seven.revision -eq 1 -and $seven.days -eq 7) 'Revision 1'
    $null = Invoke-Request GET /R42 priya $null 200
    $three = Invoke-Request PUT /R42/terms maya @{ expectedRevision = 1; days = 3 } 200
    Assert-Case ($three.revision -eq 2 -and $three.days -eq 3) 'Revision 2'
    $unchanged = Invoke-Request PUT /R42/terms maya @{ expectedRevision = 2; days = 3 } 200
    Assert-Case ($unchanged.revision -eq 2) 'Identical terms should retain the revision'
    $null = Invoke-Request POST /R42/approval priya @{ expectedRevision = 1 } 409
    $review = @{ expectedRevision = 2 }
    $null = Invoke-Request POST /R42/approval assistant $review 403
    $null = Invoke-Request POST /R42/approval maya $review 403
    $null = Invoke-Request POST /R42/approval other-reviewer $review 404

    $null = Invoke-Request POST / priya @{ id = 'R-self'; ticket = 'Database.' } 201
    $null = Invoke-Request PUT /R-self/terms priya @{ expectedRevision = 0; days = 3 } 200
    $refusal = Invoke-Request POST /R-self/approval priya @{ expectedRevision = 1 } 403
    Assert-Case ($refusal.reason -eq 'self-approval') 'Reviewer approved their own intake'

    # Each competing approval carries its own Idempotency-Key, so only the attempt that commits leaves a receipt.
    $keys = @('approve-r42', 'approve-r42-competing')
    $first = New-RequestMessage POST /R42/approval priya $review $keys[0]
    $second = New-RequestMessage POST /R42/approval priya $review $keys[1]
    try {
        $firstCall = $client.SendAsync($first)
        $secondCall = $client.SendAsync($second)
        $firstReply = $firstCall.GetAwaiter().GetResult()
        $secondReply = $secondCall.GetAwaiter().GetResult()
        try {
            $codes = @([int]$firstReply.StatusCode, [int]$secondReply.StatusCode) | Sort-Object
            Assert-Case (($codes -join ',') -eq '200,409') 'Exactly one competing approval must commit'
            $committedKey = if ([int]$firstReply.StatusCode -eq 200) { $keys[0] } else { $keys[1] }
        }
        finally { $firstReply.Dispose(); $secondReply.Dispose() }
    }
    finally { $first.Dispose(); $second.Dispose() }

    $approved = Invoke-Request GET /R42 maya $null 200
    Assert-Case ($approved.state -eq 'approved' -and $approved.decisionId -and $approved.operationId) 'Saved approval'

    # Priya's reply is lost and her browser repeats the approval. The same key and revision recover the original
    # decision. The same key with other terms is refused, and a new key is a second attempt on an approved case.
    $replay = Invoke-Request POST /R42/approval priya $review 200 -RetryKey $committedKey
    Assert-Case ($replay.decisionId -eq $approved.decisionId) 'The replay returned a different decision'
    $reused = Invoke-Request POST /R42/approval priya @{ expectedRevision = 1 } 409 -RetryKey $committedKey
    Assert-Case ($reused.reason -eq 'retry-key-reused') 'A key reused with other terms must be refused'
    $again = Invoke-Request POST /R42/approval priya $review 409 -RetryKey 'approve-r42-again'
    Assert-Case ($again.reason -eq 'request-changed') 'A new key must not approve the case again'
    Write-Output 'R42 replay with the same Idempotency-Key recovered the original decision. The key with revision 1 and a new key were refused.'

    $null = Invoke-Request POST /R42/cancellation priya $review 404
    $null = Invoke-Request POST /R42/cancellation maya @{ expectedRevision = 1 } 409
    $cancelled = Invoke-Request POST /R42/cancellation maya $review 200
    Assert-Case ($cancelled.state -eq 'cancelled') 'Cancellation'
    $null = Invoke-Request POST /R42/cancellation maya $review 200

    Stop-LabHost -HostRun $server
    $server = $null
    $server = Start-LabHost -Binary $Binary -HostArguments @('--database', $databasePath)
    $persisted = Invoke-Request GET /R42 maya $null 200
    $sameIdentity = $persisted.decisionId -eq $approved.decisionId -and
        $persisted.operationId -eq $approved.operationId
    Assert-Case ($persisted.state -eq 'cancelled' -and $persisted.revision -eq 2 -and
        $persisted.days -eq 3 -and $sameIdentity) 'Restart lost cancellation or its original decision and operation'
    Write-Output 'R42 retained revision 2, its original decision and its operation after restart.'
    Write-Output "SQLite evidence retained at $databasePath"
}
finally {
    if ($null -ne $server) { Stop-LabHost -HostRun $server }
    $client.Dispose()
}
