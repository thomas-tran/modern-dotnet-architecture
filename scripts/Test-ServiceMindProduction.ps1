#requires -Version 7.0
[CmdletBinding()]
param([string]$Binary = 'src/ServiceMind.Demo/bin/Debug/net10.0/ServiceMind.Demo.exe', [switch]$VerifyLocalRecovery)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')
$repo = Split-Path $PSScriptRoot -Parent
Push-Location $repo
$runId = [Guid]::NewGuid().ToString('N')
$projectName = "servicemind-proof-$($runId.Substring(0,8))"
$compose = @('compose','-f','infra/local/compose.integration.yaml','-p',$projectName)
$proof = Join-Path $repo "artifacts/production-proof/$runId"
$issuer = 'https://identity.integration.example'
$audience = 'servicemind-integration-api'
$tenant = [Guid]::NewGuid().ToString()
$reviewerId = [Guid]::NewGuid().ToString()
$assistantId = [Guid]::NewGuid().ToString()
$assistantClientId = [Guid]::NewGuid().ToString()
$userClientId = [Guid]::NewGuid().ToString()
$employeeId = [Guid]::NewGuid().ToString()
$contractorId = [Guid]::NewGuid().ToString()

function B64([byte[]]$Bytes) {
    [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+','-').Replace('/','_')
}

function New-AccessToken($Id,$Role,[switch]$Workload,$TokenTenant = $tenant,$Client = $userClientId) {
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    $header = @{ alg = 'RS256'; typ = 'JWT'; kid = $authCertificate.Thumbprint } | ConvertTo-Json -Compress
    $claims = @{ iss=$issuer; aud=$audience; tid=$TokenTenant; oid=$Id; sub=$Id; nbf=$now-5; exp=$now+1800; roles=@($Role) }
    if (-not $Workload) { $claims.scp='ServiceMind.Access'; $claims.azp=$Client }
    $payload = $claims | ConvertTo-Json -Compress
    $encoded = "$(B64 ([Text.Encoding]::UTF8.GetBytes($header))).$(B64 ([Text.Encoding]::UTF8.GetBytes($payload)))"
    $signature = $authKey.SignData([Text.Encoding]::ASCII.GetBytes($encoded),
        [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    "$encoded.$(B64 $signature)"
}

function Check([bool]$Condition,[string]$Message) { if (-not $Condition) { throw $Message } }

function Call($Token, $Method, $Route, $Body, [int]$Code=200, [string]$Key='', [string]$DemoActor='') {
    $headers = @{}
    if ($Token) { $headers.Authorization = "Bearer $Token" }
    if ($Key) { $headers['Idempotency-Key'] = $Key }
    if ($DemoActor) { $headers['X-Demo-Actor'] = $DemoActor }
    $arguments = @{ Uri="$($web.Address)/api$Route"; Headers=$headers; Method=$Method; NoProxy=$true;
        TimeoutSec=12; SkipHttpErrorCheck=$true }
    if ($null -ne $Body) {
        $arguments.Body = $Body | ConvertTo-Json -Depth 6 -Compress
        $arguments.ContentType = 'application/json'
    }
    $reply = Invoke-WebRequest @arguments
    if ([int]$reply.StatusCode -ne $Code) {
        throw "$Method $Route returned $([int]$reply.StatusCode), expected $Code. $($reply.Content)"
    }
    if ($reply.Content) { $reply.Content | ConvertFrom-Json }
}

function Wait-ForPlan($Token,$Id,[scriptblock]$Until,[int]$TimeoutSeconds=25) {
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    do {
        $state = Call $Token GET "/plans/$Id" $null
        if (& $Until $state) { return $state }
        Start-Sleep -Milliseconds 180
    } while ($elapsed.Elapsed.TotalSeconds -lt $TimeoutSeconds)
    throw "Timed out waiting for $Id. $($state | ConvertTo-Json -Compress -Depth 8)"
}

function Invoke-ProofSql([string]$Statement) {
    $result = $Statement | docker @compose exec -T postgres psql -XAt -v ON_ERROR_STOP=1 -U servicemind_test -d servicemind
    if ($LASTEXITCODE) { throw 'Could not query the isolated PostgreSQL fixture.' }
    $result
}

function New-EvidencePresentation($Subject, $Nonce, [string]$Variant='current') {
    $presentation = & dotnet run --file tests/Issue-IntegrationEvidence.cs -- $evidencePrivate $Subject $Nonce $Variant |
        Select-Object -Last 1
    if ($LASTEXITCODE -ne 0 -or -not $presentation) { throw 'Test issuer did not produce a holder presentation.' }
    $presentation
}

$authKey = [Security.Cryptography.RSA]::Create(2048)
$evidenceKey = [Security.Cryptography.ECDsa]::Create([Security.Cryptography.ECCurve+NamedCurves]::nistP256)
$authCertificate = $null
$evidenceCertificate = $null
$web = $null
$worker = $null
$providerProcess = $null
$evidencePrivate = $null
$originalPostgresPort = $env:SERVICEMIND_TEST_POSTGRES_PORT
try {
    if ($VerifyLocalRecovery) {
        $reservation = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
        try {
            $reservation.Start()
            $env:SERVICEMIND_TEST_POSTGRES_PORT = $reservation.LocalEndpoint.Port
        }
        finally { $reservation.Stop() }
    }
    New-Item -ItemType Directory -Path $proof | Out-Null
    $binaryPath = (Resolve-Path $Binary).Path
    $authRequest = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=ServiceMind Integration', $authKey,
        [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $evidenceRequest = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=Training Integration', $evidenceKey,
        [Security.Cryptography.HashAlgorithmName]::SHA256)
    $date = [DateTimeOffset]::UtcNow
    $authCertificate = $authRequest.CreateSelfSigned($date.AddMinutes(-2),$date.AddHours(1))
    $evidenceCertificate = $evidenceRequest.CreateSelfSigned($date.AddMinutes(-2),$date.AddHours(1))
    $authPublic = Join-Path $proof 'access.cer'
    $evidencePublic = Join-Path $proof 'training.cer'
    $evidencePrivate = Join-Path $proof 'training-test.pem'
    [IO.File]::WriteAllBytes($authPublic,$authCertificate.RawData)
    [IO.File]::WriteAllBytes($evidencePublic,$evidenceCertificate.RawData)
    [IO.File]::WriteAllText($evidencePrivate,$evidenceKey.ExportPkcs8PrivateKeyPem())

    docker @compose up --detach --wait --wait-timeout 60
    if ($LASTEXITCODE) {
        docker @compose logs --no-color --tail 100 | Set-Content (Join-Path $proof 'first-start.log')
        Write-Output 'Retrying the isolated test dependencies after a startup failure.'
        docker @compose up --detach --wait --wait-timeout 60
    }
    if ($LASTEXITCODE) { throw 'The integration services did not start.' }
    $pgPort = (docker @compose port postgres 5432).Split(':')[-1]
    $rabbitPort = (docker @compose port rabbitmq 5672).Split(':')[-1]
    $common = @('--ServiceMind:Profile','integration','--ConnectionStrings:ServiceMind',
        "Host=127.0.0.1;Port=$pgPort;Database=servicemind;Username=servicemind_test;Password=servicemind_integration_only;SSL Mode=Disable",
        '--ConnectionStrings:RabbitMq',"amqp://servicemind_test:servicemind_integration_only@127.0.0.1:$rabbitPort",
        '--Identity:TenantId',$tenant,'--Identity:Audience',$audience,'--Identity:ReviewerObjectId',$reviewerId,
        '--Identity:AssistantObjectId',$assistantId,'--Identity:AssistantClientId',$assistantClientId,'--Identity:UserClientIds',$userClientId,'--Identity:Issuer',$issuer,'--Identity:IntegrationCertificate',$authPublic,
        '--Evidence:Issuer','https://training.integration.example','--Evidence:Audience','https://servicemind.integration.example/evidence',
        '--Evidence:CertificatePath',$evidencePublic)

    & $binaryPath @common --ServiceMind:Role migrate
    if ($LASTEXITCODE) { throw 'ServiceMind migration failed.' }
    $node = [Diagnostics.ProcessStartInfo]::new()
    $node.FileName = (Get-Command node).Source
    $node.ArgumentList.Add('--experimental-sqlite')
    $node.ArgumentList.Add((Join-Path $repo 'tests/production-provisioner-fixture.mjs'))
    $node.ArgumentList.Add((Join-Path $proof 'provider.db'))
    $node.UseShellExecute = $false
    $node.CreateNoWindow = $true
    $node.RedirectStandardOutput = $true
    $providerProcess = [Diagnostics.Process]::Start($node)
    $addressTask = $providerProcess.StandardOutput.ReadLineAsync()
    if (-not $addressTask.Wait(5000)) { throw 'Provisioner fixture did not announce its address.' }
    $provider = $addressTask.Result
    Check ($provider -match '^http://127\.0\.0\.1:\d+$') 'Invalid provisioner fixture address.'

    $web = Start-LabHost -Binary $binaryPath -HostArguments ($common + @('--ServiceMind:Role','web'))
    $employee = New-AccessToken $employeeId 'ServiceMind.Employee'
    $contractor = New-AccessToken $contractorId 'ServiceMind.Contractor'
    $reviewer = New-AccessToken $reviewerId 'ServiceMind.Reviewer'
    $otherReviewer = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Reviewer'
    $operator = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Operator'
    $trainer = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.TrainingVerifier' -Workload
    $assistant = New-AccessToken $assistantId 'ServiceMind.Assistant' -Workload
    $foreign = New-AccessToken $employeeId 'ServiceMind.Employee' -TokenTenant ([Guid]::NewGuid().ToString())

    $null = Call '' GET /plans $null 401 '' 'maya'
    $null = Call $foreign GET /plans $null 401
    $null = Call $operator PUT /operator/controls @{ pauseRelay=$true } 404
    $null = Call $employee POST /plans @{ id='staff'; ticket='Onboard to Inventory with a database for seven days.' } 201
    $null = Call $employee PUT /plans/staff/terms @{ expectedRevision=0; days=7; reuseDatabase=$false }
    $null = Call $reviewer GET /plans/staff $null
    $null = Call $otherReviewer GET /plans/staff $null 404
    $null = Call $employee PUT /plans/staff/terms @{ expectedRevision=1; days=3; reuseDatabase=$false }
    $null = Call $reviewer POST /plans/staff/approval @{ expectedRevision=1 } 409 'stale'
    $null = Call $assistant POST /plans/staff/approval @{ expectedRevision=2 } 403 'agent'
    $reviewerViaAssistant = New-AccessToken $reviewerId 'ServiceMind.Reviewer' -Client $assistantClientId
    $null = Call $reviewerViaAssistant POST /plans/staff/approval @{ expectedRevision=2 } 403 'agent-for-reviewer'
    $reviewerViaOtherClient = New-AccessToken $reviewerId 'ServiceMind.Reviewer' -Client ([Guid]::NewGuid().ToString())
    $null = Call $reviewerViaOtherClient GET /plans/staff $null 401

    docker @compose stop rabbitmq
    if ($LASTEXITCODE) { throw 'RabbitMQ fault could not be set.' }
    $decision = Call $reviewer POST /plans/staff/approval @{ expectedRevision=2 } 200 'approve'
    $same = Call $reviewer POST /plans/staff/approval @{ expectedRevision=2 } 200 'approve'
    Check ($same.decisionId -eq $decision.decisionId) 'A repeated approval returned a different decision.'
    $retained = Call $operator GET /operator/plans/staff/ledger $null
    Check (@($retained.caseLedger.outbox | Where-Object { $_.kind -eq 'PlanApproved' -and -not $_.relayed }).Count -eq 1) 'Approval was not retained during the broker outage.'
    $null = Invoke-RestMethod "$provider/fixture/fault" -Method Post -NoProxy -TimeoutSec 5
    docker @compose up --detach --wait --wait-timeout 60 rabbitmq
    if ($LASTEXITCODE) { throw 'RabbitMQ did not recover.' }
    $rabbitPort = (docker @compose port rabbitmq 5672).Split(':')[-1]
    $workerArguments = $common + @('--ServiceMind:Role','worker',
        '--Provisioner:BaseUrl',$provider,'--ConnectionStrings:RabbitMq',
        "amqp://servicemind_test:servicemind_integration_only@127.0.0.1:$rabbitPort",
        '--Moodle:BaseUrl',"$provider/moodle",'--Moodle:Token','integration-moodle-token',
        '--Moodle:CourseId','10','--Moodle:StudentRoleId','5',
        "--Moodle:Accounts:$employeeId",'101',"--Moodle:Accounts:$contractorId",'202')
    $worker = Start-LabHost -Binary $binaryPath -HostArguments $workerArguments
    $assigned = Wait-ForPlan $employee staff {
        param($p)
        @($p.tasks | Where-Object state -eq 'ready').Count -eq 3 -and
            @($p.notifications | Where-Object kind -eq 'PlanApproved').Count -eq 1 -and
            @($p.activity | Where-Object kind -eq 'ProviderUncertain').Count -eq 1
    }
    # Requests stages one approval message for the approvals fan-out; the notifications consumer has handled it.
    $resend = @'
UPDATE servicemind_messages.outbox AS m
SET status=0, sent_at=NULL, claim_owner=NULL, claim_fence=NULL, claim_until=NULL
WHERE m.message_type='requests.request-approved' AND m.ordering_key='staff' AND m.status=1
AND EXISTS (SELECT 1 FROM servicemind_messages.inbox AS i
    WHERE i.tenant=m.tenant AND i.message_id=m.message_id AND i.consumer='notifications')
RETURNING m.message_id;
'@
    $redispatch = @(Invoke-ProofSql $resend |
        Where-Object { $_ -match '^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$' })
    Check ($redispatch.Count -eq 1) 'Expected an already-consumed approval notification to redispatch.'
    $messageId = $redispatch[0]
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    do {
        $sent = Invoke-ProofSql "SELECT status FROM servicemind_messages.outbox WHERE message_id='$messageId';"
        if ($sent -eq '1') { break }
        Start-Sleep -Milliseconds 180
    } while ($deadline.Elapsed.TotalSeconds -lt 25)
    Check ($sent -eq '1') 'The broker did not confirm the repeat publish.'
    $staffCourse = @((Invoke-RestMethod "$provider/fixture/enrolments" -NoProxy) | Where-Object account -eq 101)
    Check ($staffCourse.Count -eq 1 -and $staffCourse[0].completed -eq 0) 'Staff enrolment was not confirmed.'
    Check (-not $assigned.trainingCurrent -and
        @($assigned.tasks | Where-Object { $_.kind -in 'repository','workspace' -and $_.state -eq 'waiting-training' }).Count -eq 2) 'Staff got gated access before Moodle completion.'
    $null = Call $employee POST /plans/staff/training $null 403
    $null = Invoke-RestMethod "$provider/fixture/course-completion" -Method Post -NoProxy -TimeoutSec 5 -ContentType 'application/json' -Body '{"course":10,"account":101}'
    $fulfilledStaff = Wait-ForPlan $employee staff { param($p) $p.progress -eq 'complete' }
    Check (@($fulfilledStaff.notifications | Where-Object kind -eq 'PlanApproved').Count -eq 1) 'Redispatch produced duplicate approval notifications.'
    Check ($fulfilledStaff.trainingCurrent -and @($fulfilledStaff.tasks | Where-Object state -eq 'ready').Count -eq 5) 'Moodle completion did not unlock all five staff tasks.'
    # Requests accepts readiness only from Fulfilment's resource outcomes, consumed through its own inbox.
    Check ($fulfilledStaff.state -eq 'ready') 'Requests did not accept the staff case as ready.'
    $acceptedOutcomes = Invoke-ProofSql "SELECT count(*) FROM requests.resource_outcomes WHERE request_id='staff' AND accepted;"
    $outcomeInbox = Invoke-ProofSql "SELECT count(*) FROM servicemind_messages.inbox WHERE consumer='requests' AND message_id LIKE 'provisioned-%';"
    Check ($acceptedOutcomes -eq '5' -and [int]$outcomeInbox -ge 5) 'Requests did not record a provisioned outcome for each staff task.'
    $null = Call $employee POST /plans/staff/grant @{ enabled=$true }
    $assistantForEmployee = New-AccessToken $employeeId 'ServiceMind.Employee' -Client $assistantClientId
    $assistantForContractor = New-AccessToken $contractorId 'ServiceMind.Contractor' -Client $assistantClientId
    $agent = Call $assistantForEmployee GET /plans/staff $null
    Check ($agent.progress -eq 'complete' -and $null -eq $agent.PSObject.Properties['ticket']) 'Agent response exposed fields outside the grant.'
    $null = Call $assistant GET /plans/staff $null 404
    $null = Call $assistantForContractor GET /plans/staff $null 404
    $null = Call $employee POST /plans/staff/grant @{ enabled=$false }
    $null = Call $assistantForEmployee GET /plans/staff $null 404

    $before = @((Invoke-RestMethod "$provider/fixture/effects" -NoProxy) | Where-Object { $_.plan -eq 'staff' -and $_.task -eq 'database' })
    Check ($before.Count -eq 1) 'Provider recovery did not converge on one allocation.'
    $null = Call $employee POST /plans/staff/cancellation @{ expectedRevision=2 }
    $null = Wait-ForPlan $employee staff { param($p) $p.progress -eq 'cancelled-settled' }
    $after = @((Invoke-RestMethod "$provider/fixture/effects" -NoProxy) | Where-Object plan -EQ 'staff')
    Check (@($after | Where-Object { $_.task -eq 'database' -and $_.reference -eq $before[0].reference -and $_.released -eq 1 }).Count -eq 1) 'Wrong database release.'
    Check (@($after | Where-Object { $_.task -eq 'repository' -and $_.released -eq 0 -and $_.attributable -eq 0 }).Count -eq 1) 'Pre-existing access was not preserved.'
    $preservedCourse = @((Invoke-RestMethod "$provider/fixture/enrolments" -NoProxy) | Where-Object account -eq 101)
    Check ($preservedCourse.Count -eq 1 -and $preservedCourse[0].completed -eq 1) 'Cancellation removed course history.'
    Write-Output 'Staff: all five tasks completed after Moodle completion. Broker outage, independent and duplicate delivery, retained approval, provider reconciliation and cancellation passed.'

    # A cancellation that arrives while the database result is uncertain: the late success must be released once.
    $null = Invoke-RestMethod "$provider/fixture/fault" -Method Post -NoProxy -TimeoutSec 5
    $null = Invoke-RestMethod "$provider/fixture/hold-after-loss" -Method Post -NoProxy -TimeoutSec 5
    $null = Call $employee POST /plans @{ id='late'; ticket='Inventory database for three days.' } 201
    $null = Call $employee PUT /plans/late/terms @{ expectedRevision=0; days=3; reuseDatabase=$false }
    $null = Call $reviewer POST /plans/late/approval @{ expectedRevision=1 } 200 'approve-late'
    $null = Wait-ForPlan $employee late {
        param($p) @($p.tasks | Where-Object { $_.kind -eq 'database' -and $_.state -eq 'uncertain' }).Count -eq 1
    }
    $null = Call $employee POST /plans/late/cancellation @{ expectedRevision=1 }
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    do {
        $cancelledJob = Invoke-ProofSql "SELECT count(*) FROM fulfilment.jobs WHERE request_id='late' AND cancelled_at IS NOT NULL;"
        if ($cancelledJob -eq '1') { break }
        Start-Sleep -Milliseconds 180
    } while ($deadline.Elapsed.TotalSeconds -lt 25)
    Check ($cancelledJob -eq '1') 'Fulfilment did not record the cancellation before the late result.'
    $null = Invoke-RestMethod "$provider/fixture/release-lookups" -Method Post -NoProxy -TimeoutSec 5
    $null = Wait-ForPlan $employee late { param($p) $p.progress -eq 'cancelled-settled' } -TimeoutSeconds 40
    $lateEffect = @((Invoke-RestMethod "$provider/fixture/effects" -NoProxy) | Where-Object { $_.plan -eq 'late' -and $_.task -eq 'database' })
    Check ($lateEffect.Count -eq 1 -and $lateEffect[0].released -eq 1 -and
        $lateEffect[0].release_key -eq ('release-' + $lateEffect[0].operation)) 'The late database was not released under its release key.'
    # Fulfilment settles the task itself; Requests learns of the late success when the outcome is delivered.
    $deadline.Restart()
    do {
        $lateOutcome = Invoke-ProofSql "SELECT reason || '|' || release_key FROM requests.resource_outcomes WHERE request_id='late' AND task='database';"
        if ($lateOutcome) { break }
        Start-Sleep -Milliseconds 180
    } while ($deadline.Elapsed.TotalSeconds -lt 25)
    $lateReleases = Invoke-ProofSql "SELECT count(*) FROM servicemind_messages.outbox WHERE message_type='requests.release-resource' AND ordering_key='late';"
    Check ($lateOutcome -eq ('cancelled|release-' + $lateEffect[0].operation) -and $lateReleases -eq '1') "Requests did not release the late success exactly once: outcome $lateOutcome, release messages $lateReleases."
    Write-Output 'Late result: Requests received the provisioned outcome after cancellation and the database was released once.'

    $null = Call $contractor POST /plans @{ id='contractor'; ticket='Inventory database for three days.' } 201
    $null = Call $contractor PUT /plans/contractor/terms @{ expectedRevision=0; days=3; reuseDatabase=$false }
    $null = Call $reviewer POST /plans/contractor/approval @{ expectedRevision=1 } 200 'approve-contractor'
    $awaiting = Wait-ForPlan $contractor contractor {
        param($p)
        @($p.tasks | Where-Object state -eq 'waiting-training').Count -eq 3 -and
            @($p.tasks | Where-Object { $_.kind -eq 'training' -and $_.state -eq 'ready' }).Count -eq 1
    }
    Check (-not $awaiting.trainingCurrent) 'Contractor enrolment was treated as completion.'
    $null = Call $trainer POST /plans/contractor/training $null 409
    $challenge = Call $contractor POST /plans/contractor/evidence/challenge $null 201
    $null = Call $contractor POST /plans/contractor/evidence/present @{ nonce=$challenge.nonce } 404
    $expiredToken = New-EvidencePresentation $contractorId $challenge.nonce expired
    $null = Call $contractor POST /plans/contractor/evidence/verify @{ nonce=$challenge.nonce; presentation=$expiredToken } 422
    $otherSubject = New-EvidencePresentation $employeeId $challenge.nonce
    $null = Call $contractor POST /plans/contractor/evidence/verify @{ nonce=$challenge.nonce; presentation=$otherSubject } 422
    $unverified = Call $contractor GET /plans/contractor $null
    Check (-not $unverified.trainingCurrent) 'Invalid presentations unlocked access.'
    $proofBody = @{ nonce=$challenge.nonce; presentation=(New-EvidencePresentation $contractorId $challenge.nonce) }
    $verified = Call $contractor POST /plans/contractor/evidence/verify $proofBody
    Check ($verified.verified -and 'trainingPassed' -in $verified.disclosed -and 'score' -notin $verified.disclosed) 'The minimum disclosure did not verify.'
    $null = Call $contractor POST /plans/contractor/evidence/verify $proofBody 409
    $fulfilledContractor = Wait-ForPlan $contractor contractor { param($p) $p.progress -eq 'complete' }
    Check ($fulfilledContractor.trainingCurrent -and @($fulfilledContractor.tasks | Where-Object state -eq 'ready').Count -eq 5) 'Contractor tasks did not finish.'
    $contractorCourse = @((Invoke-RestMethod "$provider/fixture/enrolments" -NoProxy) | Where-Object account -eq 202)
    Check ($contractorCourse.Count -eq 1 -and $contractorCourse[0].completed -eq 0) 'Contractor had independent Moodle completion.'

    Stop-LabHost $web
    $web = $null
    Stop-LabHost $worker
    $worker = $null
    $web = Start-LabHost -Binary $binaryPath -HostArguments ($common + @('--ServiceMind:Role','web'))
    $restored = Call $contractor GET /plans/contractor $null
    Check ($restored.progress -eq 'complete' -and $restored.trainingCurrent) 'Verified contractor state did not survive web restart.'
    $allocated = @((Invoke-RestMethod "$provider/fixture/effects" -NoProxy) |
        Where-Object { $_.plan -eq 'contractor' -and $_.task -eq 'database' })
    Check ($allocated.Count -eq 1 -and $allocated[0].released -eq 0) 'Expected one active contractor database.'
    $expire = @'
UPDATE fulfilment.tasks SET expires_at=now()
WHERE request_id='contractor' AND kind='database' AND state='ready' AND expires_at IS NOT NULL
RETURNING operation_id;
'@
    $due = Invoke-ProofSql $expire
    Check ($allocated[0].operation -in $due) 'Could not make the original contractor allocation due in test storage.'
    # A hard stop leaves Sinew's 30-second relay lease until it expires.
    $worker = Start-LabHost -Binary $binaryPath -HostArguments $workerArguments
    $null = Wait-ForPlan $contractor contractor {
        param($p)
        $p.state -eq 'ready' -and $p.progress -eq 'needs-attention' -and
            @($p.activity | Where-Object kind -eq 'DatabaseExpired').Count -eq 1 -and
            @($p.tasks | Where-Object { $_.kind -eq 'database' -and $_.state -eq 'released' }).Count -eq 1 -and
            @($p.tasks | Where-Object state -eq 'ready').Count -eq 4
    } -TimeoutSeconds 55
    # Requests records the confirmed release once the restarted relay delivers ResourceReleasedV1.
    $deadline.Restart()
    do {
        $recordedRelease = Invoke-ProofSql "SELECT release_key FROM requests.resource_releases WHERE request_id='contractor' AND operation_id='$($allocated[0].operation)';"
        if ($recordedRelease) { break }
        Start-Sleep -Milliseconds 250
    } while ($deadline.Elapsed.TotalSeconds -lt 55)
    Check ($recordedRelease -eq ('release-' + $allocated[0].operation)) 'Requests did not record the confirmed contractor release.'
    $expired = @((Invoke-RestMethod "$provider/fixture/effects" -NoProxy) | Where-Object plan -eq 'contractor')
    Check (@($expired | Where-Object released -eq 1).Count -eq 1 -and
        @($expired | Where-Object { $_.reference -eq $allocated[0].reference -and $_.released -eq 1 }).Count -eq 1) 'Expiry did not release only the recorded contractor resource.'
    $null = Call $contractor POST /plans/contractor/cancellation @{ expectedRevision=1 }
    $null = Wait-ForPlan $contractor contractor { param($p) $p.progress -eq 'cancelled-settled' }
    Write-Output 'Contractor: wrong-account, expired and replayed evidence rejected. All five tasks completed with minimum disclosure. Restart, exact database expiry and cancellation passed.'

    if ($VerifyLocalRecovery) {
        docker @compose stop postgres
        if ($LASTEXITCODE) { throw 'The isolated PostgreSQL container did not stop.' }
        $timer = [Diagnostics.Stopwatch]::StartNew()
        $unavailable = Invoke-WebRequest -Uri "$($web.Address)/health/ready" -SkipHttpErrorCheck -NoProxy -TimeoutSec 12
        Check ($unavailable.StatusCode -eq 503) 'Readiness stayed healthy while PostgreSQL was stopped.'
        docker @compose up --detach --wait --wait-timeout 60 postgres
        if ($LASTEXITCODE) { throw 'The isolated PostgreSQL container did not restart.' }
        Check ((docker @compose port postgres 5432).Split(':')[-1] -eq $pgPort) 'PostgreSQL came back on a different test port.'
        do {
            $recovered = Invoke-WebRequest -Uri "$($web.Address)/health/ready" -SkipHttpErrorCheck -NoProxy -TimeoutSec 12
            if ($recovered.StatusCode -eq 200) { break }
            Start-Sleep -Milliseconds 300
        } while ($timer.Elapsed.TotalSeconds -lt 25)
        Check ($recovered.StatusCode -eq 200) 'The web host did not reconnect after PostgreSQL restarted.'
        $reconnectSeconds = [Math]::Round($timer.Elapsed.TotalSeconds, 2)
        $null = Call $employee GET /plans/staff $null

        $timer.Restart()
        docker @compose exec -T postgres pg_dump -U servicemind_test -Fc -f /tmp/servicemind-recovery.dump servicemind
        if ($LASTEXITCODE) { throw 'Could not capture the isolated recovery dump.' }
        docker @compose exec -T postgres createdb -U servicemind_test servicemind_recovered
        if ($LASTEXITCODE) { throw 'Could not create the isolated verification database.' }
        docker @compose exec -T postgres pg_restore -U servicemind_test -d servicemind_recovered --exit-on-error /tmp/servicemind-recovery.dump
        if ($LASTEXITCODE) { throw 'The isolated restore failed.' }
        $restoreArguments = @($common | ForEach-Object { $_ -replace 'Database=servicemind;', 'Database=servicemind_recovered;' })
        $sourceWeb = $web
        $web = $null
        try {
            # Verification only: the restored web host has no worker, so it publishes and provisions nothing.
            $web = Start-LabHost -Binary $binaryPath -HostArguments ($restoreArguments + @('--ServiceMind:Role','web'))
            $restoredStaff = Call $employee GET /plans/staff $null
            Check ($restoredStaff.progress -eq 'cancelled-settled' -and $restoredStaff.decision -eq $decision.decisionId) 'Restore lost the staff decision or its settled cancellation.'
            $restoredContractor = Call $contractor GET /plans/contractor $null
            Check ($restoredContractor.progress -eq 'cancelled-settled' -and $restoredContractor.trainingCurrent) 'Restore lost the contractor evidence or cancellation.'
            $null = Call $otherReviewer GET /plans/staff $null 404
            $null = Call $foreign GET /plans/staff $null 401
        }
        finally {
            if ($web) { Stop-LabHost $web }
            $web = $sourceWeb
        }
        $restoreSeconds = [Math]::Round($timer.Elapsed.TotalSeconds, 2)
        @{ databaseRestartSeconds = $reconnectSeconds; dumpAndRestoreVerificationSeconds = $restoreSeconds } |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path $proof 'local-recovery.json')
        Write-Output "Local recovery: database restart readiness in $reconnectSeconds seconds, isolated logical restore verified in $restoreSeconds seconds."
    }
}
finally {
    if ($null -ne $worker) { Stop-LabHost $worker }
    if ($null -ne $web) { Stop-LabHost $web }
    if ($null -ne $providerProcess) {
        if (-not $providerProcess.HasExited) { $providerProcess.Kill($true); $providerProcess.WaitForExit() }
        $providerProcess.Dispose()
    }
    if ($evidencePrivate -and (Test-Path -LiteralPath $evidencePrivate)) {
        Remove-Item -LiteralPath $evidencePrivate
    }
    docker @compose down --volumes
    $env:SERVICEMIND_TEST_POSTGRES_PORT = $originalPostgresPort
    if ($null -ne $authCertificate) { $authCertificate.Dispose() }
    if ($null -ne $evidenceCertificate) { $evidenceCertificate.Dispose() }
    $authKey.Dispose()
    $evidenceKey.Dispose()
    Pop-Location
}
