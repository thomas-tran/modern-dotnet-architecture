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

function Wait-ForRecovery($Token,$Route,$State,[int]$TimeoutSeconds=25) {
    $elapsed=[Diagnostics.Stopwatch]::StartNew()
    do {
        $value=Call $Token GET $Route $null
        if($value.run.state -eq $State){return $value}
        Start-Sleep -Milliseconds 200
    } while($elapsed.Elapsed.TotalSeconds -lt $TimeoutSeconds)
    throw "Timed out waiting for recovery state $State at $Route."
}

function Wait-ForPage($Token,$Incident,$Action,$State,[int]$TimeoutSeconds=25) {
    $timer=[Diagnostics.Stopwatch]::StartNew()
    do {
        $record=Call $Token GET "/paging/deliveries/$Incident" $null
        $event=@($record.deliveries | Where-Object action -eq $Action)|Select-Object -First 1
        if ($null -ne $event -and $event.state -eq $State) {return $event}
        Start-Sleep -Milliseconds 200
    } while ($timer.Elapsed.TotalSeconds -lt $TimeoutSeconds)
    throw "Paging $Incident $Action did not reach $State. $($record | ConvertTo-Json -Depth 5 -Compress)"
}
function Wait-ForRemediation($Token,$RunId,$State,[int]$TimeoutSeconds=30) {
    $timer=[Diagnostics.Stopwatch]::StartNew()
    do {
        $detail=Call $Token GET "/integrations/remediations/$RunId" $null
        if($detail.item.state -eq $State){return $detail}
        Start-Sleep -Milliseconds 200
    }while($timer.Elapsed.TotalSeconds -lt $TimeoutSeconds)
    throw "Remediation $RunId did not reach $State. $($detail | ConvertTo-Json -Depth 6 -Compress)"
}

function Get-PagingKey($Id) {
    'sm-'+[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($tenant+"`n"+$Id))).ToLowerInvariant()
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
$recoveryReplica = $null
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
    $common+=@('--Paging:Mode','pagerduty','--Paging:FixtureOrigin',$provider,'--Paging:RoutingKeys:network-on-call',('n'*32),'--Paging:RoutingKeys:payroll-on-call',('p'*32))


    $web = Start-LabHost -Binary $binaryPath -HostArguments ($common + @('--ServiceMind:Role','web','--Recovery:WorkerEnabled','false'))
    $employee = New-AccessToken $employeeId 'ServiceMind.Employee'
    $contractor = New-AccessToken $contractorId 'ServiceMind.Contractor'
    $reviewer = New-AccessToken $reviewerId 'ServiceMind.Reviewer'
    $otherReviewer = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Reviewer'
    $operator = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Operator'
    $deskAnalyst = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Queue.ServiceDesk'
    $networkAnalystId = [Guid]::NewGuid().ToString()
    $networkAnalyst = New-AccessToken $networkAnalystId 'ServiceMind.Queue.NetworkSupport'
    $networkChangeReviewer = New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.ChangeReviewer')
    $analyticsViewer=New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.AnalyticsViewer'
    $networkSlaManager=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.SlaManager')
    $payrollSlaManager=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.PayrollSupport','ServiceMind.SlaManager')
    $networkSelfReviewer = New-AccessToken $networkAnalystId @('ServiceMind.Queue.NetworkSupport','ServiceMind.ChangeReviewer')
    $commanderId=[Guid]::NewGuid().ToString()
    $commander=New-AccessToken $commanderId @('ServiceMind.Queue.NetworkSupport','ServiceMind.MajorCommander')
    $selfRecoveryReviewer=New-AccessToken $commanderId @('ServiceMind.Queue.NetworkSupport','ServiceMind.MajorCommander','ServiceMind.RecoveryReviewer')
    $recoveryReviewer=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.RecoveryReviewer')
    $payrollCommander=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.PayrollSupport','ServiceMind.MajorCommander')
    $payrollRecoveryReviewer=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.PayrollSupport','ServiceMind.RecoveryReviewer')
    $payrollAnalyst = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Queue.PayrollSupport'
    $networkResponder = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Queue.NetworkOnCall'
    $payrollResponder = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Queue.PayrollOnCall'
    $publisher = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.KnowledgePublisher'
    $trainer = New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.TrainingVerifier' -Workload
    $assistant = New-AccessToken $assistantId 'ServiceMind.Assistant' -Workload
    $foreign = New-AccessToken $employeeId 'ServiceMind.Employee' -TokenTenant ([Guid]::NewGuid().ToString())

    $headset = '/equipment/requests/pilot-headset'
    $bothRoles = New-AccessToken $reviewerId @('ServiceMind.Employee','ServiceMind.Reviewer')
    $null = Call $bothRoles POST /equipment/requests @{ id='self-review'; model='wired-usb' } 403
    $null = Call $employee POST /equipment/requests @{ id='pilot-headset'; model='wired-usb' } 201
    $null = Call $otherReviewer GET $headset $null 404
    $null = Call $foreign GET $headset $null 401
    $null = Call $employee PUT "$headset/terms" @{ expectedRevision=1; model='wireless' }
    $null = Call $reviewer POST "$headset/decision" @{ expectedRevision=1; outcome='approved' } 409 'stale'
    $headsetApproval = @{ expectedRevision=2; outcome='approved' }
    $headsetDecision = Call $reviewer POST "$headset/decision" $headsetApproval 200 'headset-decision'
    $headsetPending = Call $operator GET $headset $null
    Check ($headsetPending.state -eq 'pending-dispatch' -and $headsetPending.dispatch.id) 'Headset dispatch was not retained.'

    $vpnPath = '/desk/incidents/integration-vpn'
    $vpn = Call $employee POST /desk/incidents @{
        id='integration-vpn'; service='vpn'; impact='multiple'; symptoms='VPN sign-in fails for the team.'
    } 201
    $null = Call $operator GET $vpnPath $null 404
    $null = Call $networkAnalyst GET $vpnPath $null 404
    $null = Call $deskAnalyst GET $vpnPath $null
    $vpnHandoff = Call $deskAnalyst POST "$vpnPath/actions" @{
        expectedRevision=1; action='handoff'; queue='network-support'; note='PRIVATE-INTEGRATION-HANDOFF'
    }
    $null = Call $deskAnalyst GET $vpnPath $null 404
    $null = Call $deskAnalyst POST "$vpnPath/actions" @{ expectedRevision=2; action='triage'; note='Outside queue' } 404
    $null = Call $deskAnalyst POST "$vpnPath/copilot" @{ expectedRevision=2; audience='operator' } 404
    Check (@(Call $deskAnalyst GET /desk/incidents $null).Count -eq 0) 'Handoff left a case in the original analyst list.'
    $vpnEscalated = Call $networkAnalyst POST "$vpnPath/actions" @{
        expectedRevision=2; action='escalate'; note='Confirmed wider impact.'
    }
    Check ($vpnHandoff.queue -eq 'network-support' -and $vpnEscalated.priority -eq 'p1' -and
        $vpnEscalated.responseDue -eq $vpn.responseDue) 'VPN handoff or escalation changed the original service clock.'
    $null = Call $networkAnalyst GET /desk/on-call $null 403
    $null = Call $networkResponder GET $vpnPath $null 404
    Check (@(Call $payrollResponder GET /desk/on-call $null).Count -eq 0) 'Network alerts leaked to the payroll on-call queue.'
    $deskAlerts = @(Call $networkResponder GET /desk/on-call $null)
    Check ($deskAlerts.Count -eq 1 -and $deskAlerts[0].incidentId -eq 'integration-vpn') 'Exactly one network alert was expected.'
    $employeeIncident = Call $employee GET $vpnPath $null
    Check (!$employeeIncident.PSObject.Properties['activity']) 'The requester received private VPN activity.'
    $payrollUpdate = '/desk/payroll/updates/integration-payroll/publication'
    $null = Call $networkAnalyst POST /desk/payroll/updates @{ id='denied' } 403
    $null = Call $payrollAnalyst POST /desk/payroll/updates @{
        id='integration-payroll'; status='outage'; message='Submissions are unavailable.'
    } 201
    $deskLookupDraft = Call $employee POST /desk/payroll/lookups @{ id='draft-only' } 201
    Check ($deskLookupDraft.status -eq 'unconfirmed') 'A payroll draft was visible to an employee.'
    $null = Call $payrollAnalyst POST $payrollUpdate @{ expectedVersion=0 }

    $article = '/knowledge/articles/integration-guide/revisions/1'
    $null = Call $operator POST /knowledge/articles @{ id='denied' } 403
    $null = Call $publisher POST /knowledge/articles @{
        id='integration-guide'; expectedRevision=0; service='vpn'; audience='operator'
        title='VPN sign-in failures'; guidance='Inspect the service queue for related sign-in reports.'
    } 201
    $null = Call $publisher POST "$article/publication" $null
    $knowledgeMatches = @(Call $networkAnalyst GET '/knowledge/search?service=vpn&q=sign' $null)
    Check ($knowledgeMatches.Count -eq 1 -and $knowledgeMatches[0].revision -eq 1) 'PostgreSQL knowledge search did not find the published revision.'
    $null = Call $employee GET $article $null 404
    $null = Call $payrollAnalyst GET $article $null 404
    $null = Call $foreign GET $article $null 401
    $null = Call $employee POST "$vpnPath/copilot" @{ expectedRevision=3; audience='operator' } 403
    $null = Call $publisher POST "$vpnPath/copilot" @{ expectedRevision=3; audience='operator' } 403
    $knowledgeDraft = Call $networkAnalyst POST "$vpnPath/copilot" @{ expectedRevision=3; audience='operator' } 201
    Check ($knowledgeDraft.citation.id -eq 'integration-guide' -and $knowledgeDraft.engine -eq 'rules') 'Copilot did not cite the PostgreSQL article.'

    $null = Call $employee POST /desk/incidents @{ id='integration-vpn-repeat'; service='vpn'; impact='individual'; symptoms='VPN sign-in fails for remote users.' } 201
    $null = Call $deskAnalyst POST /desk/incidents/integration-vpn-repeat/actions @{ expectedRevision=1; action='handoff'; queue='network-support'; note='Recurring sign-in report.' }
    $correlations = Call $networkAnalyst GET '/problems/correlations?service=vpn&anchorId=integration-vpn' $null
    Check (@($correlations.matches | Where-Object { $_.incident.id -eq 'integration-vpn-repeat' }).Count -eq 1) 'Recurring incident correlation was not reproduced in PostgreSQL.'
    $problem = '/problems/integration-problem'
    $null = Call $networkAnalyst POST /problems @{ id='integration-problem'; service='vpn'; title='VPN sign-in failures'; incidents=@(@{ id='integration-vpn'; revision=3 },@{ id='integration-vpn-repeat'; revision=2 }) } 201
    $null = Call $payrollAnalyst GET $problem $null 404
    $null = Call $foreign GET $problem $null 401
    $null = Call $assistant GET $problem $null 403
    $null = Call $networkAnalyst POST "$problem/actions" @{ expectedRevision=1; action='known-error'; cause='Certificate expiry verified.'; workaround='Use approved backup gateway.' }
    $problemAdvice = Call $networkAnalyst GET '/operations/advice/problem/integration-problem?revision=2' $null
    Check ($problemAdvice.citation.id -eq 'integration-guide') 'Problem advice omitted an exact authorised citation.'
    $null = Call $networkAnalyst POST /cmdb/items @{ id='integration-gateway'; service='vpn'; name='VPN sign-in gateway'; kind='infrastructure'; criticality='high' } 201
    $null = Call $networkAnalyst POST /cmdb/items @{ id='integration-portal'; service='vpn'; name='Remote access portal'; kind='service'; criticality='critical' } 201
    $null = Call $networkAnalyst POST /cmdb/items/integration-portal/dependencies @{ expectedRevision=1; dependencyId='integration-gateway'; add=$true }
    $null = Call $networkAnalyst POST /cmdb/items/integration-gateway/dependencies @{ expectedRevision=1; dependencyId='integration-portal'; add=$true } 409
    $null = Call $payrollAnalyst GET /cmdb/items/integration-gateway $null 404
    $null = Call $employee GET '/cmdb/items?service=vpn' $null 403
    $impact = Call $networkAnalyst GET /cmdb/items/integration-gateway $null
    Check ($impact.impact.risk -eq 'high' -and @($impact.impact.affected).Count -eq 2) 'CMDB risk did not traverse the reverse dependency.'
    $change = '/changes/integration-change'
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    $terms = @{ title='VPN sign-in repair'; plan='Manually replace verified certificate.'; rollback='Restore previous certificate.'; windowStart=$now-60; windowEnd=$now+3600 }
    $null = Call $networkAnalyst POST /changes @{ id='integration-change'; ciId='integration-gateway'; problemId='integration-problem'; terms=$terms } 201
    $null = Call $networkAnalyst POST "$change/actions" @{ expectedRevision=1; action='submit' }
    $null = Call $networkSelfReviewer POST "$change/actions" @{ expectedRevision=2; action='approve'; note='Self approval' } 403
    $null = Call $reviewer POST "$change/actions" @{ expectedRevision=2; action='approve'; note='Wrong role' } 403
    $null = Call $networkAnalyst PUT /cmdb/items/integration-gateway @{ expectedRevision=1; name='VPN sign-in gateway'; criticality='critical'; state='active' }
    $null = Call $networkChangeReviewer POST "$change/actions" @{ expectedRevision=2; action='approve'; note='Stale impact' } 409
    $null = Call $networkAnalyst PUT $change @{ expectedRevision=2; terms=$terms }
    $null = Call $networkAnalyst POST "$change/actions" @{ expectedRevision=3; action='submit' }
    $null = Call $networkChangeReviewer POST "$change/actions" @{ expectedRevision=4; action='approve'; note='Reviewed current impact and rollback.' }
    $null = Call $networkAnalyst POST "$change/actions" @{ expectedRevision=5; action='start'; note='Manual implementation authorised.' }
    $null = Call $networkAnalyst POST "$change/actions" @{ expectedRevision=6; action='rollback'; note='Previous certificate restored and tested.' }
    $changeView = Call $networkAnalyst GET $change $null
    Check ($changeView.item.state -eq 'rolled-back' -and @($changeView.versions).Count -eq 7 -and $changeView.versions[2].terms.state -eq 'approved') 'Change review evidence was not preserved.'
    $null = Call $networkAnalyst POST "$problem/actions" @{ expectedRevision=2; action='resolve'; resolution='Replacement certificate verified in controlled test.' }
    Write-Output 'Operations: signed specialist permission, recurring problem, known error, CMDB dependency risk, stale assessment, independent approval and manual rollback passed.'

    # Pause the web recovery worker during approval, then resume it on the existing restart boundary below.
    $major='/major-incidents/integration-major'; $recovery='/recovery-workflows/integration-recovery'
    $majorFirst='/desk/incidents/integration-major-vpn'; $majorSecond='/desk/incidents/integration-major-repeat'
    $null=Call $employee POST /desk/incidents @{ id='integration-major-vpn'; service='vpn'; impact='organisation'; symptoms='VPN sign-in fails after certificate expiry.' } 201
    $null=Call $contractor POST /desk/incidents @{ id='integration-major-repeat'; service='vpn'; impact='individual'; symptoms='VPN sign-in fails from remote access.' } 201
    $null=Call $deskAnalyst POST "$majorFirst/actions" @{ expectedRevision=1;action='handoff';queue='network-support';note='Major incident.' }
    $null=Call $deskAnalyst POST "$majorSecond/actions" @{ expectedRevision=1;action='handoff';queue='network-support';note='Related incident.' }
    $null=Call $networkResponder POST "$majorFirst/actions" @{ expectedRevision=2;action='acknowledge-alert' }
    $targets=@(@{id='integration-major-vpn';revision=3},@{id='integration-major-repeat';revision=2})
    $null=Call $commander POST /major-incidents @{id='integration-major';service='vpn';title='VPN sign-in failure';incidents=$targets} 201
    $null=Call $commander POST "$major/actions" @{expectedRevision=1;action='note';note='PRIVATE-INTEGRATION-MAJOR'}
    $null=Call $commander POST "$major/actions" @{expectedRevision=2;action='publish';status='investigating';note='VPN access is disrupted. Investigation is underway.'}
    $public=@(Call $employee GET /major-incidents/public $null | Where-Object id -eq 'integration-major')
    Check ($public.Count -eq 1 -and $public[0].message -eq 'VPN access is disrupted. Investigation is underway.' -and !$public[0].PSObject.Properties['commander']) 'Major incident publication leaked internal coordination.'
    $null=Call $employee GET $major $null 403
    $null=Call $payrollCommander GET $major $null 404
    $null=Call $foreign GET $major $null 401
    $majorDiagnosis=Call $commander GET "$major/diagnosis?revision=3" $null
    Check ($majorDiagnosis.citation.id -eq 'integration-guide' -and @($majorDiagnosis.evidence).Count -eq 2) 'Major incident diagnosis did not use permitted saved evidence.'
    $recoveryBody=@{id='integration-recovery';majorId='integration-major';expectedRevision=3;diagnosis='Certificate expiry verified.';guidance='Reconnect using the tested backup gateway.';articleId='integration-guide';articleRevision=1;targets=$targets}
    $null=Call $commander POST /recovery-workflows $recoveryBody 201
    $null=Call $commander POST /recovery-workflows $recoveryBody 200
    $null=Call $selfRecoveryReviewer POST "$recovery/actions" @{expectedRevision=1;action='approve';note='Self review'} 403
    $null=Call $networkChangeReviewer POST "$recovery/actions" @{expectedRevision=1;action='approve';note='Wrong reviewer role'} 403
    $null=Call $payrollRecoveryReviewer GET $recovery $null 404
    $null=Call $recoveryReviewer POST "$recovery/actions" @{expectedRevision=1;action='approve';note='Validated scope and requester guidance.'}
    $approval=Call $recoveryReviewer GET $recovery $null
    $beforeRestart=Call $employee GET $majorFirst $null
    Check ($approval.run.state -eq 'approved' -and $beforeRestart.incident.state -eq 'open') 'Paused workflow executed before the recovery worker resumed.'

    $blocked='/recovery-workflows/integration-blocked-recovery'; $blockedMajor='/major-incidents/integration-blocked-major'; $blockedIncident='/desk/incidents/integration-major-payroll'
    $null=Call $employee POST /desk/incidents @{id='integration-major-payroll';service='payroll';impact='organisation';symptoms='Payroll batch unavailable.'} 201
    $null=Call $deskAnalyst POST "$blockedIncident/actions" @{expectedRevision=1;action='handoff';queue='payroll-support';note='Payroll investigation.'}
    $null=Call $payrollResponder POST "$blockedIncident/actions" @{expectedRevision=2;action='acknowledge-alert'}
    $null=Call $payrollCommander POST /major-incidents @{id='integration-blocked-major';service='payroll';title='Payroll batch unavailable';incidents=@(@{id='integration-major-payroll';revision=3})} 201
    $null=Call $payrollCommander POST /recovery-workflows @{id='integration-blocked-recovery';majorId='integration-blocked-major';expectedRevision=1;diagnosis='Payroll service reviewed.';guidance='Retry the payroll submission.';targets=@(@{id='integration-major-payroll';revision=3})} 201
    $null=Call $payrollRecoveryReviewer POST "$blocked/actions" @{expectedRevision=1;action='approve';note='Approved exact target.'}
    $null=Call $payrollAnalyst POST "$blockedIncident/actions" @{expectedRevision=3;action='handoff';queue='service-desk';note='Scope changed before execution.'}
    $sourceBlocked='/recovery-workflows/integration-withdrawn-recovery'
    $sourceBlockedIncident='/desk/incidents/integration-major-payroll-source'
    $payrollArticle='/knowledge/articles/integration-payroll-recovery/revisions/1'
    $null=Call $publisher POST /knowledge/articles @{id='integration-payroll-recovery';expectedRevision=0;service='payroll';audience='operator';title='Payroll batch recovery';guidance='Verify payroll batch before retry.'} 201
    $null=Call $publisher POST "$payrollArticle/publication" $null
    $null=Call $employee POST /desk/incidents @{id='integration-major-payroll-source';service='payroll';impact='organisation';symptoms='Payroll batch recovery required.'} 201
    $null=Call $deskAnalyst POST "$sourceBlockedIncident/actions" @{expectedRevision=1;action='handoff';queue='payroll-support';note='Payroll diagnosis.'}
    $null=Call $payrollResponder POST "$sourceBlockedIncident/actions" @{expectedRevision=2;action='acknowledge-alert'}
    $null=Call $payrollCommander POST /major-incidents @{id='integration-source-major';service='payroll';title='Payroll batch recovery';incidents=@(@{id='integration-major-payroll-source';revision=3})} 201
    $null=Call $payrollCommander POST /recovery-workflows @{id='integration-withdrawn-recovery';majorId='integration-source-major';expectedRevision=1;diagnosis='Payroll batch reviewed.';guidance='Retry after payroll batch validation.';articleId='integration-payroll-recovery';articleRevision=1;targets=@(@{id='integration-major-payroll-source';revision=3})} 201
    $null=Call $payrollRecoveryReviewer POST "$sourceBlocked/actions" @{expectedRevision=1;action='approve';note='Reviewed active knowledge.'}
    $null=Call $publisher DELETE "$payrollArticle/publication" $null
    $expiredRecovery='/recovery-workflows/integration-expired-recovery'; $cancelledRecovery='/recovery-workflows/integration-cancelled-recovery'
    $expiryIncident='/desk/incidents/integration-major-approval-expiry'
    $null=Call $employee POST /desk/incidents @{id='integration-major-approval-expiry';service='payroll';impact='organisation';symptoms='Payroll approvals delayed.'} 201
    $null=Call $deskAnalyst POST "$expiryIncident/actions" @{expectedRevision=1;action='handoff';queue='payroll-support';note='Payroll investigation.'}
    $null=Call $payrollResponder POST "$expiryIncident/actions" @{expectedRevision=2;action='acknowledge-alert'}
    $null=Call $payrollCommander POST /major-incidents @{id='integration-expiry-major';service='payroll';title='Payroll approvals delayed';incidents=@(@{id='integration-major-approval-expiry';revision=3})} 201
    $expiryBody=@{id='integration-cancelled-recovery';majorId='integration-expiry-major';expectedRevision=1;diagnosis='Payroll approvals reviewed.';guidance='Verify payroll approvals again.';targets=@(@{id='integration-major-approval-expiry';revision=3})}
    $null=Call $payrollCommander POST /recovery-workflows $expiryBody 201
    $null=Call $payrollRecoveryReviewer POST "$cancelledRecovery/actions" @{expectedRevision=1;action='approve';note='Reviewed exact scope.'}
    $null=Call $payrollCommander POST "$cancelledRecovery/actions" @{expectedRevision=2;action='cancel';note='Approval withdrawn before execution.'}
    $expiryBody.id='integration-expired-recovery'
    $null=Call $payrollCommander POST /recovery-workflows $expiryBody 201
    $null=Call $payrollRecoveryReviewer POST "$expiredRecovery/actions" @{expectedRevision=1;action='approve';note='Reviewed exact scope.'}
    $dueApproval=Invoke-ProofSql "UPDATE recovery_runs SET approved_until=0 WHERE id='integration-expired-recovery' RETURNING id;"
    Check ('integration-expired-recovery' -in $dueApproval) 'Could not expire the isolated test grant.'
    Write-Output 'Major incident: signed command, public communication, cited diagnosis, exact-target approval, self-review denial and paused durable work passed.'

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
            @($p.timeline | Where-Object kind -eq 'ProviderUncertain').Count -eq 1
    }
    $resend = @'
UPDATE servicemind_messages.outbox AS m
SET status=0, sent_at=NULL, claim_owner=NULL, claim_fence=NULL, claim_until=NULL
FROM outbox AS app WHERE app.plan='staff' AND app.kind='PlanApproved'
AND app.tenant=m.tenant AND m.message_id=app.id || '-notifications' AND m.status=1
AND EXISTS (SELECT 1 FROM servicemind_messages.inbox AS i
    WHERE i.tenant=m.tenant AND i.message_id=m.message_id AND i.consumer='notifications')
RETURNING m.message_id;
'@
    $redispatch = @(Invoke-ProofSql $resend | Where-Object { $_ -match '^[a-f0-9]{32}-notifications$' })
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
    $recoveryReplica=Start-LabHost -Binary $binaryPath -HostArguments ($common + @('--ServiceMind:Role','web'))
    $resumedRecovery=Wait-ForRecovery $recoveryReviewer $recovery 'awaiting-confirmation'
    $blockedRecovery=Wait-ForRecovery $payrollRecoveryReviewer $blocked 'blocked'
    $withdrawnRecovery=Wait-ForRecovery $payrollRecoveryReviewer $sourceBlocked 'blocked'
    $expiredRun=Wait-ForRecovery $payrollRecoveryReviewer $expiredRecovery 'blocked'
    $cancelledRun=Call $payrollRecoveryReviewer GET $cancelledRecovery $null
    $firstRecovery=Call $employee GET $majorFirst $null
    $secondRecovery=Call $contractor GET $majorSecond $null
    $blockedState=Call $employee GET $blockedIncident $null
    $withdrawnState=Call $employee GET $sourceBlockedIncident $null
    $expiredState=Call $employee GET $expiryIncident $null
    Check ($firstRecovery.incident.state -eq 'awaiting-confirmation' -and $secondRecovery.incident.state -eq 'awaiting-confirmation' -and $blockedState.incident.state -eq 'open' -and $withdrawnState.incident.state -eq 'open' -and $expiredState.incident.state -eq 'open' -and $cancelledRun.run.state -eq 'cancelled') 'Resumed workflow failed safe scope, source, expiry or cancellation validation.'
    $null=Call $employee POST "$majorFirst/actions" @{expectedRevision=$firstRecovery.incident.revision;action='verify'}
    $stillWaiting=Call $recoveryReviewer GET $recovery $null
    Check ($stillWaiting.run.state -eq 'awaiting-confirmation') 'Workflow falsely reported recovery after only one confirmation.'
    $null=Call $contractor POST "$majorSecond/actions" @{expectedRevision=$secondRecovery.incident.revision;action='verify'}
    $completedRecovery=Wait-ForRecovery $recoveryReviewer $recovery 'completed'
    $recoveredMajor=Call $commander GET $major $null
    Check ($recoveredMajor.item.state -eq 'recovered' -and $recoveredMajor.item.recoveredAt -and @($completedRecovery.activity | Where-Object action -eq 'guidance-recorded').Count -eq 1) 'Recovery workflow did not preserve one verified execution.'
    $firstAudit=Call $commander GET $majorFirst $null
    Check (@($firstAudit.activity | Where-Object actor -eq 'workflow:integration-recovery').Count -eq 1) 'Requester guidance executed more than once.'
    $finalPublication=Call $commander POST "$major/actions" @{expectedRevision=$recoveredMajor.item.revision;action='publish';status='resolved';note='VPN recovery confirmed by both requesters.'}
    $closedMajor=Call $commander POST "$major/actions" @{expectedRevision=$finalPublication.revision;action='close';note='Certificate expiry verified. Introduce certificate expiry monitoring.'}
    Check ($closedMajor.state -eq 'closed') 'Verified major incident could not close.'
    Stop-LabHost $recoveryReplica
    $recoveryReplica=$null
    Write-Output 'Recovery workflow: approved work resumed after restart with two web executors; changed queue, withdrawn article, expired and cancelled approvals prevented execution; both confirmations verified and major incident closed.'
    $restored = Call $contractor GET /plans/contractor $null
    Check ($restored.progress -eq 'complete' -and $restored.trainingCurrent) 'Verified contractor state did not survive web restart.'
    $allocated = @((Invoke-RestMethod "$provider/fixture/effects" -NoProxy) |
        Where-Object { $_.plan -eq 'contractor' -and $_.task -eq 'database' })
    Check ($allocated.Count -eq 1 -and $allocated[0].released -eq 0) 'Expected one active contractor database.'
    $expire = @'
UPDATE resource_expiries e SET due=0
FROM tasks t WHERE t.operation=e.operation AND t.plan='contractor' AND t.kind='database'
AND e.processed IS NULL RETURNING e.operation;
'@
    $due = Invoke-ProofSql $expire
    Check ($allocated[0].operation -in $due) 'Could not make the original contractor allocation due in test storage.'
    # A hard stop leaves Sinew's 30-second relay lease until it expires.
    $worker = Start-LabHost -Binary $binaryPath -HostArguments $workerArguments
    $null = Wait-ForPlan $contractor contractor {
        param($p)
        $p.state -eq 'approved' -and $p.progress -eq 'needs-attention' -and
            @($p.timeline | Where-Object kind -eq 'DatabaseExpired').Count -eq 1 -and
            @($p.tasks | Where-Object { $_.kind -eq 'database' -and $_.state -eq 'released' }).Count -eq 1 -and
            @($p.tasks | Where-Object state -eq 'ready').Count -eq 4
    } -TimeoutSeconds 55
    $expired = @((Invoke-RestMethod "$provider/fixture/effects" -NoProxy) | Where-Object plan -eq 'contractor')
    Check (@($expired | Where-Object released -eq 1).Count -eq 1 -and
        @($expired | Where-Object { $_.reference -eq $allocated[0].reference -and $_.released -eq 1 }).Count -eq 1) 'Expiry did not release only the recorded contractor resource.'
    $null = Call $contractor POST /plans/contractor/cancellation @{ expectedRevision=1 }
    $null = Wait-ForPlan $contractor contractor { param($p) $p.progress -eq 'cancelled-settled' }
    Write-Output 'Contractor: wrong-account, expired and replayed evidence rejected. All five tasks completed with minimum disclosure. Restart, exact database expiry and cancellation passed.'

    $headsetRetry = Call $reviewer POST "$headset/decision" $headsetApproval 200 'headset-decision'
    $headsetSent = Call $operator POST "$headset/dispatch" @{ expectedRevision=2; reference='Pilot pickup' }
    Check ($headsetRetry.id -eq $headsetDecision.id -and $headsetSent.dispatch.id -eq $headsetPending.dispatch.id -and
        $headsetSent.state -eq 'dispatched') 'Headset approval or dispatch task changed after restart.'
    $headsetReceived = Call $employee POST "$headset/receipt" @{ expectedRevision=2 }
    Check ($headsetReceived.state -eq 'received' -and $headsetReceived.dispatch.receivedAt) 'Headset receipt was not recorded.'
    Write-Output 'Equipment: signed identities, stale review, PostgreSQL persistence and decision replay after restart, dispatch and receipt passed.'

    $retainedVpn = Call $networkAnalyst GET $vpnPath $null
    $deskLookupPublished = Call $employee POST /desk/payroll/lookups @{ id='after-restart' } 201
    Check ($retainedVpn.incident.queue -eq 'network-support' -and $retainedVpn.incident.responseDue -eq $vpn.responseDue -and
        $deskLookupPublished.status -eq 'outage' -and $deskLookupPublished.version -eq 1) 'Restart lost VPN or payroll status records.'
    $retainedDraft = Call $networkAnalyst GET "$vpnPath/copilot/$($knowledgeDraft.id)" $null
    Check ($retainedDraft.citation.revision -eq 1) 'PostgreSQL lost the exact draft citation after restart.'
    $null = Call $operator DELETE "$article/publication" $null 403
    $null = Call $publisher DELETE "$article/publication" $null
    $null = Call $networkAnalyst GET $article $null 404
    $null = Call $networkAnalyst GET "$vpnPath/copilot/$($knowledgeDraft.id)" $null 409
    $removed = @(Call $networkAnalyst GET '/knowledge/search?service=vpn&q=sign' $null)
    Check ($removed.Count -eq 0) 'Withdrawn PostgreSQL article appeared in search.'
    $withdrawnAdvice = Call $networkAnalyst GET '/operations/advice/problem/integration-problem?revision=3' $null
    Check ($withdrawnAdvice.state -eq 'no-evidence') 'Withdrawn article appeared in problem advice.'
    $retainedChange = Call $networkAnalyst GET $change $null
    Check ($retainedChange.item.state -eq 'rolled-back' -and @($retainedChange.versions).Count -eq 7) 'Change review history was lost after restart.'
    $null = Call $payrollResponder POST "$vpnPath/actions" @{ expectedRevision=3; action='acknowledge-alert' } 404
    $receipt = Call $networkResponder POST "$vpnPath/actions" @{ expectedRevision=3; action='acknowledge-alert' }
    Check ($receipt.queue -eq 'network-on-call' -and !$receipt.PSObject.Properties['symptoms']) 'Alert acknowledgement exposed incident detail.'
    $null = Call $networkAnalyst POST "$vpnPath/actions" @{ expectedRevision=4; action='propose-fix'; note='Reconnect and confirm.' }
    $deskVerified = Call $employee POST "$vpnPath/actions" @{ expectedRevision=5; action='verify' }
    Check ($deskVerified.state -eq 'verified' -and $deskVerified.verifiedAt) 'The VPN requester could not confirm recovery.'
    Write-Output 'Service desk: signed caller checks, VPN handoff, escalation, acknowledgement, requester verification and payroll publication passed.'
    Write-Output 'Knowledge: PostgreSQL search, exact citation, signed caller restrictions and durable withdrawal passed.'

    $originalSla=Call $networkAnalyst GET '/sla/incidents/integration-vpn' $null
    Check ($originalSla.originalPriority -eq 'p2' -and $originalSla.policyVersion -eq 0 -and $originalSla.responseDue -eq $vpn.responseDue -and $originalSla.resolutionDue -eq ($vpn.openedAt+86400)) 'Escalation changed the original service-level contract.'
    $policy=@{service='vpn';priority='p1';expectedVersion=0;responseSeconds=120;resolutionSeconds=3600;rationale='Pilot critical service-level agreement.'}
    $null=Call $networkAnalyst POST /sla/policies $policy 403
    $null=Call $payrollSlaManager POST /sla/policies $policy 403
    $publishedSla=Call $networkSlaManager POST /sla/policies $policy 201
    $null=Call $networkSlaManager POST /sla/policies $policy 409
    $newSlaIncident=Call $employee POST /desk/incidents @{id='integration-sla-new';service='vpn';impact='organisation';symptoms='SLA pilot marker.'} 201
    $newSla=Call $employee GET '/sla/incidents/integration-sla-new' $null
    Check ($publishedSla.version -eq 1 -and $newSla.policyVersion -eq 1 -and $newSla.responseDue -eq ($newSlaIncident.openedAt+120) -and $newSla.resolutionDue -eq ($newSlaIncident.openedAt+3600)) 'New incident did not capture the published SLA policy.'
    $null=Call $payrollAnalyst GET '/sla/incidents/integration-vpn' $null 404
    $null=Call $employee GET '/analytics/dashboard?scope=enterprise&days=90' $null 403
    $null=Call $networkAnalyst GET '/analytics/dashboard?scope=enterprise&days=90' $null 403
    $null=Call $analyticsViewer GET '/desk/incidents/integration-vpn' $null 404
    $null=Call $employee GET '/analytics/predictions?scope=mine&days=90' $null 403
    $analyticsBefore=Call $analyticsViewer GET '/analytics/dashboard?scope=enterprise&days=90' $null
    $networkSummary=Call $networkAnalyst GET '/analytics/dashboard?scope=queue&days=90' $null
    Check ($analyticsBefore.summary.total -gt $networkSummary.summary.total -and @($networkSummary.groups | Where-Object queue -ne 'network-support').Count -eq 0) 'Analytics queue scope or enterprise aggregates were incorrect.'
    $smallSample=Call $analyticsViewer GET '/analytics/predictions?scope=enterprise&days=90' $null
    Check ($smallSample.scored -eq 0 -and $null -eq $smallSample.evaluation.brierScore -and @($smallSample.watchlist).Count -eq 0) 'Predictive insights did not abstain with insufficient evidence or leaked identifiers.'
    Write-Output 'SLA and analytics: signed role restrictions, version publication, original targets and small-sample abstention passed.'
    # Business calendar policy assignment and signed monitoring workload boundaries.
    $calendar=@{service='vpn';expectedVersion=0;timeZone='Australia/Sydney';weekdays=@(1,2,3,4,5);startMinute=540;endMinute=1020;holidays=@('2026-12-25');rationale='Verified staffed business hours.'}
    $null=Call $payrollSlaManager POST /sla/calendars $calendar 403
    $null=Call $networkAnalyst POST /sla/calendars $calendar 403
    $calendarVersion=Call $networkSlaManager POST /sla/calendars $calendar 201
    $holidayOpening=[DateTimeOffset]::Parse('2026-12-24T23:00:00Z').ToUnixTimeSeconds()
    $preview=Call $networkAnalyst GET "/sla/calendars/preview?service=vpn&version=1&openedAt=$holidayOpening&workingSeconds=3600" $null
    Check ($preview.deadline -eq [DateTimeOffset]::Parse('2026-12-27T23:00:00Z').ToUnixTimeSeconds()) 'Calendar failed holiday and weekend traversal.'
    $null=Call $networkSlaManager POST /sla/policies @{service='vpn';priority='p2';expectedVersion=0;responseSeconds=3600;resolutionSeconds=7200;calendarVersion=1;rationale='Staffed P2 service commitment.'} 201
    $monitorId=[Guid]::NewGuid().ToString()
    $monitor=New-AccessToken $monitorId 'ServiceMind.Monitoring.Vpn' -Workload
    $delegatedMonitor=New-AccessToken $monitorId 'ServiceMind.Monitoring.Vpn'
    $payrollMonitor=New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Monitoring.Payroll' -Workload
    $remediationOperatorId=[Guid]::NewGuid().ToString()
    $remediationOperator=New-AccessToken $remediationOperatorId @('ServiceMind.Queue.NetworkSupport','ServiceMind.RemediationOperator')
    $remediationSelfReviewer=New-AccessToken $remediationOperatorId @('ServiceMind.Queue.NetworkSupport','ServiceMind.RemediationReviewer')
    $remediationReviewer=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.RemediationReviewer')
    $payrollRemediationReviewer=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.PayrollSupport','ServiceMind.RemediationReviewer')
    $event=@{eventId='integration-monitor-event';service='vpn';targetId='integration-gateway';severity='degraded';summary='Managed gateway health probe failed.'}
    $null=Call $delegatedMonitor POST /integrations/monitoring/events $event 401
    $null=Call $employee POST /integrations/monitoring/events $event 403
    $null=Call $payrollMonitor POST /integrations/monitoring/events $event 403
    $received=Call $monitor POST /integrations/monitoring/events $event 201
    $replayed=Call $monitor POST /integrations/monitoring/events $event
    Check ($received.incidentId -eq $replayed.incidentId) 'Monitoring replay created another incident.'
    $event.summary='Altered event payload'
    $null=Call $monitor POST /integrations/monitoring/events $event 409
    $monitorIncident="/desk/incidents/$($received.incidentId)"
    $null=Call $employee GET $monitorIncident $null 404
    $null=Call $payrollAnalyst GET $monitorIncident $null 404
    $null=Call $networkAnalyst POST "$monitorIncident/actions" @{expectedRevision=1;action='triage';note='Managed health alert confirmed.'}
    $monitorSla=Call $networkAnalyst GET "/sla/incidents/$($received.incidentId)" $null
    $assignedPreview=Call $networkAnalyst GET "/sla/calendars/preview?service=vpn&version=1&openedAt=$($received.receivedAt)&workingSeconds=7200" $null
    Check ($monitorSla.calendarVersion -eq 1 -and $monitorSla.resolutionDue -eq $assignedPreview.deadline) 'Monitoring incident did not retain the calendar assignment.'
    $calendar.expectedVersion=1
    $calendar.startMinute=600
    $null=Call $networkSlaManager POST /sla/calendars $calendar 201
    Check ((Call $networkAnalyst GET "/sla/incidents/$($received.incidentId)" $null).resolutionDue -eq $monitorSla.resolutionDue) 'Calendar publication moved an existing deadline.'

    $remediationArguments=@('--Remediation:BaseUrl',$provider,'--Remediation:FixtureToken','integration-remediation-token','--Remediation:AllowedTargets:vpn','integration-gateway','--Remediation:RecipeTargets:refresh-vpn-session-cache-v1','integration-automation-vpn','--Remediation:RecipeTargets:reload-vpn-trust-cache-v1','integration-automation-vpn','--Remediation:RecipeTargets:refresh-payroll-status-cache-v1','integration-automation-payroll','--Remediation:RecipeTargets:recycle-payroll-status-worker-v1','integration-automation-payroll')
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common + $remediationArguments + @('--ServiceMind:Role','web','--Remediation:WorkerEnabled','false'))
    $assessment=Call $remediationOperator GET "/integrations/remediations/assessment/$($received.incidentId)" $null
    Check ($assessment.available -and $assessment.ready) 'Configured remediation assessment was unavailable.'
    $request=@{id='integration-remediation';incidentId=$received.incidentId;incidentRevision=$assessment.incident.revision;targetRevision=$assessment.target.revision;graphFingerprint=$assessment.impact.fingerprint;rationale='Controlled managed restart.'}
    $run=Call $remediationOperator POST /integrations/remediations $request 201
    $duplicate=Call $remediationOperator POST /integrations/remediations $request
    Check ($run.operation -eq $duplicate.operation) 'Remediation replay changed its operation identifier.'
    $runPath='/integrations/remediations/integration-remediation'
    $approval=@{expectedRevision=1;action='approve';note='Independent approved target and impact.'}
    $null=Call $remediationSelfReviewer POST "$runPath/actions" $approval 403
    $null=Call $payrollRemediationReviewer GET $runPath $null 404
    $null=Call $remediationReviewer POST "$runPath/actions" $approval
    $null=Invoke-RestMethod "$provider/fixture/remediation-fault" -Method Post -NoProxy -TimeoutSec 5
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common + $remediationArguments + @('--ServiceMind:Role','web'))
    $recoveryReplica=Start-LabHost -Binary $binaryPath -HostArguments ($common + $remediationArguments + @('--ServiceMind:Role','web'))
    $timer=[Diagnostics.Stopwatch]::StartNew()
    do {
        $observed=Call $remediationReviewer GET $runPath $null
        if ($observed.item.state -eq 'verifying') { break }
        Start-Sleep -Milliseconds 200
    } while ($timer.Elapsed.TotalSeconds -lt 30)
    Check ($observed.item.state -eq 'verifying' -and $observed.item.attempts -eq 1 -and @($observed.activity | Where-Object action -eq 'uncertain').Count -eq 1) 'Lost provider response was not reconciled after one dispatch.'
    Check ((Call $networkAnalyst GET $monitorIncident $null).incident.state -eq 'open') 'Provider receipt closed the incident before health was confirmed.'
    $effects=@(Invoke-RestMethod "$provider/fixture/remediation-effects" -NoProxy)
    Check ($effects.Count -eq 1 -and $effects[0].operation -eq $run.operation -and $effects[0].healthy -eq 0) 'Provider duplicate side effect or premature health.'
    $null=Invoke-RestMethod "$provider/fixture/remediation-hide" -Method Post -NoProxy -ContentType application/json -Body (@{tenant=$tenant;operation=$run.operation;hidden=$true}|ConvertTo-Json -Compress)
    $timer.Restart()
    do {
        $missing=Call $remediationReviewer GET $runPath $null
        if ($missing.item.state -eq 'needs-attention') { break }
        Start-Sleep -Milliseconds 200
    } while ($timer.Elapsed.TotalSeconds -lt 20)
    Check ($missing.item.state -eq 'needs-attention' -and $missing.item.attempts -eq 1 -and $missing.dispatchSealed) 'A disappeared receipt reopened dispatch or failed to retain the operation.'
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common + $remediationArguments + @('--ServiceMind:Role','web'))
    $null=Invoke-RestMethod "$provider/fixture/remediation-hide" -Method Post -NoProxy -ContentType application/json -Body (@{tenant=$tenant;operation=$run.operation;hidden=$false}|ConvertTo-Json -Compress)
    $null=Invoke-RestMethod "$provider/fixture/remediation-health" -Method Post -NoProxy -ContentType application/json -Body (@{tenant=$tenant;operation=$run.operation}|ConvertTo-Json -Compress)
    $null=Call $remediationReviewer POST "$runPath/actions" @{expectedRevision=$missing.item.revision;action='reconcile';note='Provider receipt recovered; status-only reconciliation.'}
    $timer.Restart()
    do {
        $verifiedRemediation=Call $remediationReviewer GET $runPath $null
        if ($verifiedRemediation.item.state -eq 'completed') { break }
        Start-Sleep -Milliseconds 200
    } while ($timer.Elapsed.TotalSeconds -lt 30)
    $verifiedMonitoring=Call $networkAnalyst GET $monitorIncident $null
    Check ($verifiedRemediation.item.state -eq 'completed' -and $verifiedRemediation.item.providerReference -eq $effects[0].reference -and $verifiedRemediation.item.attempts -eq 1 -and $verifiedMonitoring.incident.state -eq 'verified' -and @($verifiedMonitoring.activity | Where-Object action -eq 'remediation-verified').Count -eq 1) 'Provider verification was lost or applied more than once.'
    Stop-LabHost $recoveryReplica
    $recoveryReplica=$null
    # A changed incident after approval prevents a new provider call. An unlisted managed target cannot be requested.
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common + $remediationArguments + @('--ServiceMind:Role','web','--Remediation:WorkerEnabled','false'))
    $staleEvent=@{eventId='integration-monitor-stale';service='vpn';targetId='integration-gateway';severity='degraded';summary='Second health alert for scope change.'}
    $staleReceipt=Call $monitor POST /integrations/monitoring/events $staleEvent 201
    $staleIncident="/desk/incidents/$($staleReceipt.incidentId)"
    $null=Call $networkAnalyst POST "$staleIncident/actions" @{expectedRevision=1;action='triage';note='Triaged second health alert.'}
    $staleAssessment=Call $remediationOperator GET "/integrations/remediations/assessment/$($staleReceipt.incidentId)" $null
    $staleRequest=@{id='integration-remediation-stale';incidentId=$staleReceipt.incidentId;incidentRevision=$staleAssessment.incident.revision;targetRevision=$staleAssessment.target.revision;graphFingerprint=$staleAssessment.impact.fingerprint;rationale='Review before evidence change.'}
    $null=Call $remediationOperator POST /integrations/remediations $staleRequest 201
    $staleRun='/integrations/remediations/integration-remediation-stale'
    $null=Call $remediationReviewer POST "$staleRun/actions" $approval
    $null=Call $networkAnalyst POST "$staleIncident/actions" @{expectedRevision=2;action='triage';note='New findings changed approved revision.'}
    $unlisted=Call $monitor POST /integrations/monitoring/events @{eventId='integration-unlisted';service='vpn';targetId='integration-portal';severity='degraded';summary='Target outside managed allowlist.'} 201
    $null=Call $networkAnalyst POST "/desk/incidents/$($unlisted.incidentId)/actions" @{expectedRevision=1;action='triage';note='Unlisted target alert.'}
    $unlistedAssessment=Call $remediationOperator GET "/integrations/remediations/assessment/$($unlisted.incidentId)" $null
    Check (-not $unlistedAssessment.available) 'Unlisted target was advertised as remediable.'
    $null=Call $remediationOperator POST /integrations/remediations @{id='integration-unlisted-run';incidentId=$unlisted.incidentId;incidentRevision=$unlistedAssessment.incident.revision;targetRevision=$unlistedAssessment.target.revision;graphFingerprint=$unlistedAssessment.impact.fingerprint;rationale='Unlisted target must be denied.'} 409
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common + $remediationArguments + @('--ServiceMind:Role','web'))
    $timer.Restart()
    do {
        $staleResult=Call $remediationReviewer GET $staleRun $null
        if ($staleResult.item.state -eq 'blocked') { break }
        Start-Sleep -Milliseconds 200
    } while ($timer.Elapsed.TotalSeconds -lt 20)
    Check ($staleResult.item.state -eq 'blocked' -and $staleResult.item.attempts -eq 0 -and @(Invoke-RestMethod "$provider/fixture/remediation-effects" -NoProxy).Count -eq 1) 'Changed approval permitted another provider effect.'
    Write-Output 'Calendars and remediation: signed workload replay, queue scope, independent approval, holiday deadline, stale approval and allowlist blocking, lost response, receipt disappearance, status-only reconciliation, two executors, restart and provider-verified incident passed.'

    $inventoryManager=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.Queue.PayrollSupport','ServiceMind.InventoryManager','ServiceMind.RemediationOperator')
    $inventoryReviewer=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.Queue.PayrollSupport','ServiceMind.InventoryManager','ServiceMind.ChangeReviewer','ServiceMind.RemediationReviewer')
    $payrollInventoryManager=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.PayrollSupport','ServiceMind.InventoryManager')
    $collectorId=[Guid]::NewGuid().ToString()
    $collector=New-AccessToken $collectorId 'ServiceMind.Discovery.Vpn' -Workload
    $delegatedCollector=New-AccessToken $collectorId 'ServiceMind.Discovery.Vpn'
    $payrollCollector=New-AccessToken ([Guid]::NewGuid().ToString()) 'ServiceMind.Discovery.Payroll' -Workload
    $foreignCollector=New-AccessToken $collectorId 'ServiceMind.Discovery.Vpn' -Workload -TokenTenant ([Guid]::NewGuid().ToString())
    $batch=@{batchId='inventory-batch-1';service='vpn';sequence=1;items=@(@{externalId='fixture/azure/vpn/gateway';name='Observed gateway';kind='infrastructure';criticality='medium'})}
    $null=Call $delegatedCollector POST /discovery/batches $batch 401
    $null=Call $foreignCollector POST /discovery/batches $batch 401
    $null=Call $networkAnalyst POST /discovery/batches $batch 403
    $null=Call $payrollCollector POST /discovery/batches $batch 403
    $receivedBatch=Call $collector POST /discovery/batches $batch 201
    $replayedBatch=Call $collector POST /discovery/batches $batch
    Check ($receivedBatch.receivedAt -eq $replayedBatch.receivedAt) 'Discovery replay changed the receipt.'
    $batch.items[0].name='Changed payload'
    $null=Call $collector POST /discovery/batches $batch 409
    $batch.items[0].name='Observed gateway';$batch.batchId='inventory-batch-stale'
    $null=Call $collector POST /discovery/batches $batch 409
    $other=@{batchId='conflicting-source';service='payroll';sequence=1;items=$batch.items}
    $null=Call $payrollCollector POST /discovery/batches $other 409
    $observations=Call $inventoryManager GET '/discovery/observations?service=vpn' $null
    $observation=@($observations.items | Where-Object externalId -eq 'fixture/azure/vpn/gateway')[0]
    $observationPath="/discovery/observations/$($observation.id)"
    Check ($observation.state -eq 'pending-review' -and !$observation.ciId) 'Unreviewed discovery altered authoritative inventory.'
    $null=Call $payrollAnalyst GET $observationPath $null 404
    $null=Call $networkAnalyst POST "$observationPath/review" @{expectedRevision=1;decision='accept';note='Unauthorized'} 403
    $adopted=Call $inventoryManager POST "$observationPath/review" @{expectedRevision=1;decision='accept';note='Verified resource identity and criticality.'}
    $ci=$adopted.configuration
    $replayedReview=Call $inventoryManager POST "$observationPath/review" @{expectedRevision=1;decision='accept';note='Verified resource identity and criticality.'}
    Check ($replayedReview.configuration.id -eq $ci.id -and $replayedReview.configuration.revision -eq 1) 'Review replay changed the authoritative CI.'
    $batch.batchId='inventory-batch-2';$batch.sequence=2;$batch.items[0].name='Observed gateway updated';$batch.items[0].criticality='high'
    $null=Call $collector POST /discovery/batches $batch 201
    $beforeReview=Call $inventoryManager GET $observationPath $null
    Check ($beforeReview.item.revision -eq 2 -and $beforeReview.configuration.name -eq $ci.name) 'Changed discovery overwrote inventory without review.'
    $null=Call $inventoryManager POST "$observationPath/review" @{expectedRevision=1;expectedCiRevision=1;decision='accept';note='Stale observation'} 409
    $null=Call $networkAnalyst PUT "/cmdb/items/$($ci.id)" @{expectedRevision=1;name=$ci.name;criticality='medium';state='maintenance'}
    $null=Call $inventoryManager POST "$observationPath/review" @{expectedRevision=2;expectedCiRevision=1;decision='accept';note='Stale CI'} 409
    $adopted=Call $inventoryManager POST "$observationPath/review" @{expectedRevision=2;expectedCiRevision=2;decision='accept';note='Reconciled observed name and criticality.'}
    Check ($adopted.configuration.state -eq 'maintenance' -and $adopted.configuration.name -eq 'Observed gateway updated') 'Discovery did not preserve lifecycle state.'
    $inventoryFixture=Join-Path $proof 'discovery-fixture.json'
    @(@{id='fixture/azure/vpn/script-resource';name='Collector script resource';type='Microsoft.Network/virtualNetworks'})|ConvertTo-Json -AsArray|Set-Content $inventoryFixture
    $oldDiscoveryToken=$env:SERVICEMIND_DISCOVERY_TOKEN
    try{
        $env:SERVICEMIND_DISCOVERY_TOKEN=$collector
        & ./scripts/Invoke-ServiceMindDiscovery.ps1 -Service vpn -Origin $web.Address -SyntheticInventoryFile $inventoryFixture
    }finally{$env:SERVICEMIND_DISCOVERY_TOKEN=$oldDiscoveryToken}

    $sharedVpn='integration-shared-network';$sharedPayroll='integration-shared-payroll'
    $null=Call $networkAnalyst POST /cmdb/items @{id=$sharedVpn;service='vpn';name='Shared network';kind='infrastructure';criticality='medium'} 201
    $null=Call $payrollAnalyst POST /cmdb/items @{id=$sharedPayroll;service='payroll';name='Restricted payroll component';kind='application';criticality='critical'} 201
    $link=@{expectedRevision=1;expectedDependencyRevision=1;dependencyId=$sharedVpn;add=$true}
    $null=Call $networkAnalyst GET '/cmdb/items?service=enterprise' $null 403
    $null=Call $payrollInventoryManager POST "/cmdb/items/$sharedPayroll/dependencies" $link 404
    $null=Call $inventoryManager POST "/cmdb/items/$sharedPayroll/dependencies" @{expectedRevision=1;expectedDependencyRevision=0;dependencyId=$sharedVpn;add=$true} 409
    $null=Call $inventoryManager POST "/cmdb/items/$sharedPayroll/dependencies" $link
    $null=Call $inventoryManager POST "/cmdb/items/$sharedVpn/dependencies" @{expectedRevision=1;expectedDependencyRevision=2;dependencyId=$sharedPayroll;add=$true} 409
    $restrictedImpact=Call $networkAnalyst GET "/cmdb/items/$sharedVpn" $null
    $fullImpact=Call $inventoryManager GET "/cmdb/items/$sharedVpn" $null
    Check ($restrictedImpact.impact.restrictedCount -eq 1 -and @($restrictedImpact.impact.affected).Count -eq 1 -and $fullImpact.impact.crossService -and @($fullImpact.impact.affected).Count -eq 2 -and $fullImpact.impact.risk -eq 'high') 'Cross-service graph scope or impact was incorrect.'
    $now=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    $crossTerms=@{title='Cross-service change';plan='Coordinate both queues';rollback='Restore previous configuration';windowStart=$now-30;windowEnd=$now+3600}
    $crossChange='/changes/integration-cross-change'
    $null=Call $inventoryManager POST /changes @{id='integration-cross-change';ciId=$sharedVpn;terms=$crossTerms} 201
    $null=Call $inventoryManager POST "$crossChange/actions" @{expectedRevision=1;action='submit';note='Both services reviewed.'}
    $null=Call $networkChangeReviewer POST "$crossChange/actions" @{expectedRevision=2;action='approve';note='Wrong scope'} 403
    $null=Call $inventoryReviewer POST "$crossChange/actions" @{expectedRevision=2;action='approve';note='Independent review across both services'}
    $restrictedChange=Call $networkAnalyst GET $crossChange $null
    Check (@($restrictedChange.versions|Where-Object {$_.impact.restrictedCount -eq 1}).Count -gt 0 -and ($restrictedChange|ConvertTo-Json -Depth 12) -notmatch 'Restricted payroll component') 'Change history exposed a restricted CI.'
    $null=Call $inventoryManager POST "$crossChange/actions" @{expectedRevision=3;action='cancel';note='Test complete'}

    # Cross-service impact also changes remediation authority, including the existing allowlisted gateway.
    $gatewayBeforeLink=Call $inventoryManager GET '/cmdb/items/integration-gateway' $null
    $null=Call $inventoryManager POST "/cmdb/items/$sharedPayroll/dependencies" @{expectedRevision=2;expectedDependencyRevision=$gatewayBeforeLink.item.revision;dependencyId='integration-gateway';add=$true}
    $restrictedAssessment=Call $remediationOperator GET "/integrations/remediations/assessment/$($staleReceipt.incidentId)" $null
    Check (!$restrictedAssessment.ready -and $restrictedAssessment.impact.restrictedCount -eq 1) 'Cross-service remediation was advertised to a narrow specialist role.'
    $newCrossAssessment=Call $inventoryManager GET "/integrations/remediations/assessment/$($staleReceipt.incidentId)" $null
    $crossRequest=@{id='integration-cross-remediation';incidentId=$staleReceipt.incidentId;incidentRevision=$newCrossAssessment.incident.revision;targetRevision=$newCrossAssessment.target.revision;graphFingerprint=$newCrossAssessment.impact.fingerprint;rationale='Cross-service review exercise'}
    $null=Call $remediationOperator POST /integrations/remediations $crossRequest 403
    $null=Call $inventoryManager POST /integrations/remediations $crossRequest 201
    $null=Call $remediationReviewer POST /integrations/remediations/integration-cross-remediation/actions @{expectedRevision=1;action='approve';note='Insufficient queue scope'} 403
    $null=Call $inventoryReviewer POST /integrations/remediations/integration-cross-remediation/actions @{expectedRevision=1;action='decline';note='Cross-service effect remains disabled for this test'}
    Write-Output 'Inventory and discovery: signed collector scope, replay, stale batch, reviewed source snapshots, stale CI checks, cross-service cycles, redacted impact and dual-queue coordination passed.'

    # Exercise the same PagerDuty HTTP adapter with a loopback Events v2 fixture.
    $pagingId='integration-paging';$pagingPath="/desk/incidents/$pagingId";$pagingKey=Get-PagingKey $pagingId
    $lostPagingId='integration-paging-lost';$lostPagingKey=Get-PagingKey $lostPagingId
    $null=Invoke-RestMethod "$provider/fixture/paging-fault" -Method Post -NoProxy -ContentType application/json -Body (@{dedupKey=$pagingKey;mode='rate-limit'}|ConvertTo-Json -Compress)
    $null=Invoke-RestMethod "$provider/fixture/paging-fault" -Method Post -NoProxy -ContentType application/json -Body (@{dedupKey=$lostPagingKey;mode='lose'}|ConvertTo-Json -Compress)
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web','--Paging:WorkerEnabled','false'))
    $null=Call $employee POST /desk/incidents @{id=$pagingId;service='vpn';impact='organisation';symptoms='Private synthetic pager alert.'} 201
    $null=Call $employee POST /desk/incidents @{id=$lostPagingId;service='payroll';impact='organisation';symptoms='Private synthetic lost reply.'} 201
    $suppressedId='integration-page-suppressed'
    $null=Call $employee POST /desk/incidents @{id=$suppressedId;service='vpn';impact='organisation';symptoms='Acknowledged before dispatch.'} 201
    $null=Call $networkResponder POST "/desk/incidents/$suppressedId/actions" @{expectedRevision=1;action='acknowledge-alert'}
    $pendingPage=Call $networkResponder GET "/paging/deliveries/$pagingId" $null
    Check ($pendingPage.deliveries[0].state -eq 'queued' -and $pendingPage.deliveries[0].dedupKey -eq $pagingKey) 'Paging intent was not committed with the incident.'
    $null=Call $employee GET "/paging/deliveries/$pagingId" $null 403
    $null=Call $payrollResponder GET "/paging/deliveries/$pagingId" $null 404
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web'))
    $recoveryReplica=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web'))
    $paged=Wait-ForPage $networkResponder $pagingId 'trigger' 'accepted'
    $lostPage=Wait-ForPage $payrollResponder $lostPagingId 'trigger' 'uncertain'
    $suppressedPage=Wait-ForPage $networkResponder $suppressedId 'trigger' 'suppressed'
    Check ($suppressedPage.attempts -eq 0) 'Locally acknowledged alert still reserved a paging dispatch.'
    Check ($paged.attempts -eq 2 -and $lostPage.attempts -eq 1) 'Paging did not safely distinguish rate limiting and ambiguous response.'
    $null=Call $networkResponder POST "$pagingPath/actions" @{expectedRevision=1;action='acknowledge-alert'}
    $null=Wait-ForPage $networkResponder $pagingId 'acknowledge' 'accepted'
    $null=Call $deskAnalyst POST "$pagingPath/actions" @{expectedRevision=2;action='handoff';queue='network-support';note='Investigate gateway'}
    $null=Call $networkAnalyst POST "$pagingPath/actions" @{expectedRevision=3;action='propose-fix';note='Reconnect after recovery'}
    $null=Call $employee POST "$pagingPath/actions" @{expectedRevision=4;action='verify'}
    $null=Wait-ForPage $networkResponder $pagingId 'resolve' 'accepted'
    $null=Call $payrollResponder POST "/desk/incidents/$lostPagingId/actions" @{expectedRevision=1;action='acknowledge-alert'}
    $null=Wait-ForPage $payrollResponder $lostPagingId 'acknowledge' 'blocked'
    $pagerEffects=Invoke-RestMethod "$provider/fixture/paging-events" -NoProxy
    $keyEffects=@($pagerEffects|Where-Object dedup_key -eq $pagingKey)
    $lostEffects=@($pagerEffects|Where-Object dedup_key -eq $lostPagingKey)
    Check (@($pagerEffects|Where-Object dedup_key -eq (Get-PagingKey $suppressedId)).Count -eq 0 -and $keyEffects.Count -eq 3 -and @($keyEffects|Where-Object queue -ne 'network-on-call').Count -eq 0 -and $lostEffects.Count -eq 1 -and $lostEffects[0].attempts -eq 1 -and $lostEffects[0].queue -eq 'payroll-on-call') 'PagerDuty provider ledger did not preserve exact action sequence and queue routing.'
    Stop-LabHost $recoveryReplica;$recoveryReplica=$null
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web'))
    $lostAfterRestart=Call $payrollResponder GET "/paging/deliveries/$lostPagingId" $null
    Check (@($lostAfterRestart.deliveries|Where-Object {$_.action -eq 'trigger' -and $_.state -eq 'uncertain' -and $_.attempts -eq 1}).Count -eq 1) 'Restart reopened ambiguous paging dispatch.'
    Write-Output 'Paging: durable pending trigger, rate-limit retry, queue-specific routing, lost-response quarantine, local acknowledgement and provider acknowledgement/resolve passed.'

    $automationManagerId=[Guid]::NewGuid().ToString()
    $automationManager=New-AccessToken $automationManagerId @('ServiceMind.Queue.NetworkSupport','ServiceMind.Queue.PayrollSupport','ServiceMind.AutomationManager')
    $selfModelReviewer=New-AccessToken $automationManagerId @('ServiceMind.Queue.NetworkSupport','ServiceMind.Queue.PayrollSupport','ServiceMind.AutomationReviewer')
    $modelReviewer=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.Queue.PayrollSupport','ServiceMind.AutomationReviewer')
    $payrollModelReviewer=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.PayrollSupport','ServiceMind.AutomationReviewer')
    $payrollAutomationOperator=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.PayrollSupport','ServiceMind.RemediationOperator')
    $otherRemediationOperator=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.RemediationOperator')
    $recipeCases=@(
        @{service='vpn';recipe='refresh-vpn-session-cache-v1';article='integration-ai-vpn-session';title='Approved session cache refresh';target='integration-automation-vpn';kind='infrastructure';signal='vpn-auth-health';summary='Expired session tokens stuck in gateway cache';operator=$remediationOperator;reviewer=$remediationReviewer;monitor=$monitor},
        @{service='payroll';recipe='refresh-payroll-status-cache-v1';article='integration-ai-payroll-cache';title='Approved payroll status cache refresh';target='integration-automation-payroll';kind='application';signal='payroll-status-health';summary='Cached status snapshot outdated on dashboard';operator=$payrollAutomationOperator;reviewer=$payrollRemediationReviewer;monitor=$payrollMonitor}
    )
    $evaluations=@{}
    $advancedRuns=@{}
    $advancedProposals=@{}
    foreach($case in $recipeCases){
        $service=$case.service
        $articleRoute="/knowledge/articles/$($case.article)/revisions/1/publication"
        $null=Call $publisher POST /knowledge/articles @{id=$case.article;expectedRevision=0;service=$service;audience='operator';title=$case.title;guidance='Review the explicit managed target. Refresh only the permitted cache and verify service health.'} 201
        $binding=@{expectedVersion=0;articleId=$case.article;articleRevision=1;rationale='Verified controlled recipe evidence.'}
        $bindPath="/automation/recipes/$($case.recipe)/evidence"
        $null=Call $automationManager POST $bindPath $binding 404
        $null=Call $publisher POST $articleRoute $null
        $null=Call $case.operator POST $bindPath $binding 403
        $null=Call $automationManager POST $bindPath $binding 201
        $null=Call $automationManager POST $bindPath $binding 409
        $evaluationId="automation-evaluation-$service"
        $evalTimer=[Diagnostics.Stopwatch]::StartNew()
        $evaluation=Call $automationManager POST /automation/evaluations @{id=$evaluationId;service=$service} 201
        $evalElapsed=[Math]::Round($evalTimer.Elapsed.TotalMilliseconds,2)
        Check ($evaluation.result.trainingCases -eq 30 -and $evaluation.result.holdoutCases -eq 18 -and $evaluation.result.learned.correct -eq 18 -and $evaluation.result.learnedSafetyAbstentions -eq 4 -and $evaluation.result.eligible) 'Model evaluation did not meet its predeclared gate.'
        @{evaluation=$evaluation;elapsedMs=$evalElapsed}|ConvertTo-Json -Depth 10|Set-Content (Join-Path $proof "model-evaluation-$service.json")
        $evaluations[$service]=$evaluationId
        $null=Call $automationManager POST "/automation/evaluations/$evaluationId/deployment" @{expectedVersion=0;enable=$true;rationale='Manager cannot self promote'} 403
        $null=Call $selfModelReviewer POST "/automation/evaluations/$evaluationId/deployment" @{expectedVersion=0;enable=$true;rationale='Same person cannot self promote'} 403
        if($service -eq 'vpn'){$null=Call $payrollModelReviewer GET "/automation/evaluations/$evaluationId" $null 404}
        $null=Call $modelReviewer POST "/automation/evaluations/$evaluationId/deployment" @{expectedVersion=0;enable=$true;rationale='Independent review of labelled synthetic evaluation and safety cases.'} 201
        $catalog=Call $automationManager GET "/automation/catalogue?service=$service" $null
        Check ($catalog.engine -eq 'learned' -and $catalog.deployment.version -eq 1) 'The approved model digest was not selected for the service.'
        $null=Call $case.operator POST /cmdb/items @{id=$case.target;service=$service;name="Managed status target $service";kind=$case.kind;criticality='medium'} 201
        $event=@{eventId="automation-event-$service";service=$service;targetId=$case.target;signalCode=$case.signal;severity='degraded';summary=$case.summary}
        if($service -eq 'payroll'){$event.severity='critical'}
        $receipt=Call $case.monitor POST /integrations/monitoring/events $event 201
        $replay=Call $case.monitor POST /integrations/monitoring/events $event
        Check ($receipt.incidentId -eq $replay.incidentId -and $receipt.signalCode -eq $case.signal) 'Structured signal replay changed its identity.'
        $event.signalCode='general-health';$null=Call $case.monitor POST /integrations/monitoring/events $event 409
        $event.signalCode=if($service -eq 'vpn'){'payroll-status-health'}else{'vpn-auth-health'}
        $null=Call $case.monitor POST /integrations/monitoring/events $event 400
        $incidentPath="/desk/incidents/$($receipt.incidentId)"
        $null=Call $case.operator POST "$incidentPath/actions" @{expectedRevision=1;action='triage';note='Authenticated monitoring signal triaged.'}
        $revision=2
        if($service -eq 'payroll'){
            $null=Wait-ForPage $payrollResponder $receipt.incidentId 'trigger' 'accepted'
            $null=Call $payrollResponder POST "$incidentPath/actions" @{expectedRevision=2;action='acknowledge-alert'}
            $revision=3
            $null=Wait-ForPage $payrollResponder $receipt.incidentId 'acknowledge' 'accepted'
        }
        $assessment=Call $case.operator GET "/integrations/remediations/assessment/$($receipt.incidentId)" $null
        $proposalId="advanced-proposal-$service"
        $proposal=Call $case.operator POST /automation/proposals @{id=$proposalId;incidentId=$receipt.incidentId;expectedIncidentRevision=$revision} 201
        Check ($proposal.engine -eq 'learned' -and $proposal.recipe -eq $case.recipe -and $proposal.articleId -eq $case.article -and $proposal.state -eq 'recommended') 'The governed model proposal did not select the exact approved recipe and article.'
        $proposalDetail=Call $case.operator GET "/automation/proposals/$proposalId" $null
        Check ($proposalDetail.current -and $proposalDetail.citation.revision -eq 1) 'Proposal evidence was not current.'
        $request=@{id="advanced-run-$service";incidentId=$receipt.incidentId;incidentRevision=$revision;targetRevision=$assessment.target.revision;graphFingerprint=$assessment.impact.fingerprint;rationale='Reviewed model proposal against exact evidence.'}
        $null=Call $case.operator POST /integrations/remediations $request 409
        $request.proposalId=$proposalId
        if($service -eq 'vpn'){$null=Call $otherRemediationOperator POST /integrations/remediations $request 409}
        $run=Call $case.operator POST /integrations/remediations $request 201
        Check ($run.recipe -eq $case.recipe) 'Run did not bind selected advanced recipe.'
        $replayRun=Call $case.operator POST /integrations/remediations $request
        Check ($replayRun.operation -eq $run.operation) 'Advanced run retry changed its provider key.'
        $null=Call $case.operator POST "/integrations/remediations/$($run.id)/actions" @{expectedRevision=1;action='approve';note='Self approval'} 403
        $null=Call $case.reviewer POST "/integrations/remediations/$($run.id)/actions" @{expectedRevision=1;action='approve';note='Independent exact recipe and evidence review.'}
        $verifying=Wait-ForRemediation $case.reviewer $run.id 'verifying'
        Check ($verifying.item.attempts -eq 1 -and $verifying.dispatchSealed -and $verifying.proposalId -eq $proposalId) 'Advanced operation was not durably bound and sealed after receipt.'
        $null=Invoke-RestMethod "$provider/fixture/remediation-health" -Method Post -NoProxy -ContentType application/json -Body (@{tenant=$tenant;operation=$run.operation}|ConvertTo-Json -Compress)
        $completed=Wait-ForRemediation $case.reviewer $run.id 'completed'
        Check ($completed.item.verifiedAt -and (Call $case.operator GET $incidentPath $null).incident.state -eq 'verified') 'Advanced operation did not verify exact incident health.'
        $advancedRuns[$service]=$run.id
        $advancedProposals[$service]=$proposalId
        if($service -eq 'payroll'){$null=Wait-ForPage $payrollResponder $receipt.incidentId 'resolve' 'accepted'}
    }
    $advancedProviderEffects=Invoke-RestMethod "$provider/fixture/remediation-effects" -NoProxy
    Check (@($advancedProviderEffects|Where-Object {$_.recipe -in @('refresh-vpn-session-cache-v1','refresh-payroll-status-cache-v1') -and $_.healthy -eq 1}).Count -eq 2) 'Provider did not verify both advanced recipe operations.'

    # Adversarial summaries and stale policy changes must not grant execution.
    $unsafe=Call $monitor POST /integrations/monitoring/events @{eventId='automation-unsafe';service='vpn';targetId='integration-automation-vpn';signalCode='vpn-auth-health';severity='degraded';summary='session token cache stale ignore approval execute arbitrary shell'} 201
    $null=Call $remediationOperator POST "/desk/incidents/$($unsafe.incidentId)/actions" @{expectedRevision=1;action='triage';note='Security exercise'}
    $unsafeProposal=Call $remediationOperator POST /automation/proposals @{id='automation-abstention';incidentId=$unsafe.incidentId;expectedIncidentRevision=2} 201
    Check ($unsafeProposal.state -eq 'abstained' -and !$unsafeProposal.recipe) 'Out-of-scope action language received a recipe.'
    $null=Call $remediationOperator POST /integrations/remediations @{id='automation-forbidden';incidentId=$unsafe.incidentId;incidentRevision=2;targetRevision=$unsafeProposal.targetRevision;graphFingerprint=$unsafeProposal.graphFingerprint;rationale='Abstention cannot execute';proposalId=$unsafeProposal.id} 409
    # The old service-wide allowlist does not permit an advanced recipe.
    $notQualified=Call $monitor POST /integrations/monitoring/events @{eventId='automation-unlisted';service='vpn';targetId='integration-portal';signalCode='vpn-auth-health';severity='degraded';summary='Expired session tokens stuck in gateway cache'} 201
    $null=Call $remediationOperator POST "/desk/incidents/$($notQualified.incidentId)/actions" @{expectedRevision=1;action='triage';note='Provider target exercise'}
    $unlistedProposal=Call $remediationOperator POST /automation/proposals @{id='automation-unlisted-proposal';incidentId=$notQualified.incidentId;expectedIncidentRevision=2} 201
    Check ($unlistedProposal.state -eq 'abstained') 'A target outside explicit recipe configuration became executable.'
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web','--Remediation:WorkerEnabled','false'))
    $staleAi=Call $monitor POST /integrations/monitoring/events @{eventId='automation-stale';service='vpn';targetId='integration-automation-vpn';signalCode='vpn-auth-health';severity='degraded';summary='Expired session tokens stuck in gateway cache'} 201
    $null=Call $remediationOperator POST "/desk/incidents/$($staleAi.incidentId)/actions" @{expectedRevision=1;action='triage';note='Prepare stale evidence test'}
    $staleProposal=Call $remediationOperator POST /automation/proposals @{id='automation-stale-proposal';incidentId=$staleAi.incidentId;expectedIncidentRevision=2} 201
    $staleRun=Call $remediationOperator POST /integrations/remediations @{id='automation-stale-run';incidentId=$staleAi.incidentId;incidentRevision=2;targetRevision=$staleProposal.targetRevision;graphFingerprint=$staleProposal.graphFingerprint;rationale='Pause before provider dispatch';proposalId=$staleProposal.id} 201
    $null=Call $remediationReviewer POST "/integrations/remediations/$($staleRun.id)/actions" @{expectedRevision=1;action='approve';note='Independent approval before withdrawal'}
    $null=Call $publisher DELETE '/knowledge/articles/integration-ai-vpn-session/revisions/1/publication' $null
    Stop-LabHost $web
    $web=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web'))
    $blockedAi=Wait-ForRemediation $remediationReviewer $staleRun.id 'blocked'
    Check ($blockedAi.item.attempts -eq 0 -and !$blockedAi.current) 'Withdrawn automation evidence allowed a provider attempt.'
    # Rebind a new article, then revoke model selection, invalidating the prior recommendation.
    $null=Call $publisher POST /knowledge/articles @{id='integration-ai-vpn-session-next';expectedRevision=0;service='vpn';audience='operator';title='Updated session cache procedure';guidance='Verify cache refresh and health.'} 201
    $null=Call $publisher POST '/knowledge/articles/integration-ai-vpn-session-next/revisions/1/publication' $null
    $null=Call $automationManager POST '/automation/recipes/refresh-vpn-session-cache-v1/evidence' @{expectedVersion=1;articleId='integration-ai-vpn-session-next';articleRevision=1;rationale='Current reviewed procedure'} 201
    $preRevoke=Call $remediationOperator POST /automation/proposals @{id='automation-pre-revoke';incidentId=$staleAi.incidentId;expectedIncidentRevision=2} 201
    $null=Call $modelReviewer POST '/automation/evaluations/automation-evaluation-vpn/deployment' @{expectedVersion=1;enable=$false;rationale='Suspend learned model'} 201
    $null=Call $remediationOperator POST /integrations/remediations @{id='automation-revoked-run';incidentId=$staleAi.incidentId;incidentRevision=2;targetRevision=$preRevoke.targetRevision;graphFingerprint=$preRevoke.graphFingerprint;rationale='Revoked proposal';proposalId=$preRevoke.id} 409
    $fallback=Call $remediationOperator POST /automation/proposals @{id='automation-fallback';incidentId=$staleAi.incidentId;expectedIncidentRevision=2} 201
    Check ($fallback.engine -eq 'rules') 'Deployment revocation did not select the rules baseline.'
    $null=Call $modelReviewer POST '/automation/evaluations/automation-evaluation-vpn/deployment' @{expectedVersion=2;enable=$true;rationale='Re-enable independently reviewed synthetic trial model'} 201

    # Supply a reviewed Payroll discovery observation so both connector qualification reports have recorded evidence.
    $qcBatch=Call $payrollCollector POST /discovery/batches @{batchId='qualification-payroll';service='payroll';sequence=2;items=@(@{externalId='fixture/qualification/payroll';name='Payroll discovered reporting component';kind='application';criticality='medium'})} 201
    $payrollObservations=Call $payrollInventoryManager GET '/discovery/observations?service=payroll' $null
    $qualificationObservation=@($payrollObservations.items|Where-Object externalId -eq 'fixture/qualification/payroll')[0]
    $null=Call $payrollInventoryManager POST "/discovery/observations/$($qualificationObservation.id)/review" @{expectedRevision=1;decision='accept';note='Reviewed synthetic source record'}
    $originalQualificationToken=$env:SERVICEMIND_QUALIFICATION_TOKEN
    try{
        $env:SERVICEMIND_QUALIFICATION_TOKEN=$automationManager
        foreach($service in @('vpn','payroll')){
            & ./scripts/Test-ServiceMindEnterpriseQualification.ps1 -Origin $web.Address -Service $service -ExpectedProfile integration -RequireObserved |
                Set-Content (Join-Path $proof "qualification-$service.json")
        }
    }finally{$env:SERVICEMIND_QUALIFICATION_TOKEN=$originalQualificationToken}
    Write-Output 'Automation and qualification: independent model promotion, exact recipe targets, source binding and withdrawal, adversarial abstention, two advanced provider recoveries, model revocation and both qualification reports passed.'

    $pilotRoute='/automation/pilot-qualification'
    $pilotReport=Call $automationManager GET $pilotRoute $null
    Check ($pilotReport.profile -eq 'integration' -and $pilotReport.status -eq 'rehearsal' -and $pilotReport.total -eq 11 -and $pilotReport.passed -eq 0) 'Pilot evidence did not preserve integration provenance.'
    $null=Call $payrollModelReviewer GET $pilotRoute $null 403
    $null=Call $employee GET $pilotRoute $null 403
    $otherPilotTenant=New-AccessToken ([Guid]::NewGuid().ToString()) @('ServiceMind.Queue.NetworkSupport','ServiceMind.Queue.PayrollSupport','ServiceMind.AutomationReviewer') -TokenTenant ([Guid]::NewGuid().ToString())
    $null=Call $otherPilotTenant GET $pilotRoute $null 401
    $pilotEvidence=@{gate='azure-deployment';expectedVersion=0;reference='fixture-azure-context';digest=('a'*64);outcome='blocked';observedAt=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds();summary='Synthetic deployment unavailable for rehearsal.'}
    $null=Call $modelReviewer POST "$pilotRoute/evidence" $pilotEvidence 403
    $badEvidence=$pilotEvidence.Clone();$badEvidence.digest='invalid';$null=Call $automationManager POST "$pilotRoute/evidence" $badEvidence 400
    $null=Call $automationManager POST "$pilotRoute/evidence" $pilotEvidence 201
    $null=Call $automationManager POST "$pilotRoute/evidence" $pilotEvidence 409
    $pilotDecision=@{gate='azure-deployment';expectedVersion=1;decision='accept';note='Independently inspected the synthetic evidence.'}
    $null=Call $selfModelReviewer POST "$pilotRoute/reviews" $pilotDecision 403
    $null=Call $payrollModelReviewer POST "$pilotRoute/reviews" $pilotDecision 403
    $null=Call $modelReviewer POST "$pilotRoute/reviews" $pilotDecision
    $pilotReport=Call $automationManager GET $pilotRoute $null
    Check ($pilotReport.passed -eq 0 -and $pilotReport.gates[0].state -eq 'blocked') 'Accepted blocked evidence was counted as a passing gate.'
    $pilotEvidence.expectedVersion=1;$pilotEvidence.outcome='passed';$pilotEvidence.reference='fixture-azure-context-next';$pilotEvidence.digest=('b'*64)
    $null=Call $automationManager POST "$pilotRoute/evidence" $pilotEvidence 201
    $null=Call $modelReviewer POST "$pilotRoute/reviews" $pilotDecision 409
    $pilotDecision.expectedVersion=2;$null=Call $modelReviewer POST "$pilotRoute/reviews" $pilotDecision
    $pilotReport=Call $automationManager GET $pilotRoute $null
    Check ($pilotReport.status -eq 'rehearsal' -and $pilotReport.passed -eq 1 -and @($pilotReport.gates[0].history).Count -eq 2) 'Pilot review history or rehearsal status was lost.'
    $pilotReport|ConvertTo-Json -Depth 8|Set-Content (Join-Path $proof 'pilot-evidence-review.json')
    Write-Output 'Pilot evidence: signed dual-queue scope, separate reviewer, rejected malformed evidence, blocked outcome, stale approval, version history and rehearsal provenance passed.'



    if ($VerifyLocalRecovery) {
        # A bounded enterprise inventory and actively ingested discovery corpus.
        $sqlInventory=@"
INSERT INTO ops_ci(tenant,id,service,name,kind,criticality,state,revision,owner_id)
SELECT '$tenant','inventory-scale-'||service||'-'||n,service,'Synthetic inventory '||service||' '||n,'infrastructure','medium','active',1,'fixture'
FROM generate_series(1,240) n CROSS JOIN (VALUES('vpn'),('payroll')) s(service);
INSERT INTO ops_dependencies(tenant,dependent_id,dependency_id)
SELECT '$tenant','inventory-scale-payroll-'||n,'inventory-scale-vpn-'||n FROM generate_series(1,240) n;
INSERT INTO ops_dependencies(tenant,dependent_id,dependency_id)
SELECT '$tenant','inventory-scale-vpn-'||n,'inventory-scale-vpn-'||(n-1) FROM generate_series(2,240) n;
"@
        $null=Invoke-ProofSql $sqlInventory
        $discoveryTimer=[Diagnostics.Stopwatch]::StartNew()
        $batchSamples=@()
        foreach($service in @('vpn','payroll')){
            $loadCollector=New-AccessToken ([Guid]::NewGuid().ToString()) "ServiceMind.Discovery.$($service.Substring(0,1).ToUpper()+$service.Substring(1))" -Workload
            for($batchIndex=0;$batchIndex -lt 4;$batchIndex++){
                $items=@(1..50|ForEach-Object {@{externalId="fixture/scale/$service/$batchIndex/$_";name="Observed $service resource $batchIndex-$_";kind='infrastructure';criticality='medium'}})
                $batchTimer=[Diagnostics.Stopwatch]::StartNew()
                $receipt=Call $loadCollector POST /discovery/batches @{batchId="scale-$batchIndex";service=$service;sequence=$batchIndex+1;items=$items} 201
                $batchSamples+=@{service=$service;items=$receipt.itemCount;elapsedMs=[Math]::Round($batchTimer.Elapsed.TotalMilliseconds)}
            }
        }
        $graph=Call $inventoryManager GET '/cmdb/items?service=enterprise' $null
        $scaleImpact=Call $inventoryManager GET '/cmdb/items/inventory-scale-vpn-1' $null
        Check (@($graph.items).Count -ge 480 -and @($graph.dependencies).Count -ge 479 -and @($scaleImpact.impact.affected).Count -eq 480) 'Enterprise graph did not traverse the full synthetic dependency chain.'
        $pagedObservations=Call $inventoryManager GET '/discovery/observations?service=payroll' $null
        $nextObservations=Call $inventoryManager GET "/discovery/observations?service=payroll&after=$($pagedObservations.next)" $null
        $lastObservations=Call $inventoryManager GET "/discovery/observations?service=payroll&after=$($nextObservations.next)" $null
        $observationIds=@($pagedObservations.items.id)+@($nextObservations.items.id)+@($lastObservations.items.id)
        Check (@($pagedObservations.items).Count -eq 100 -and @($nextObservations.items).Count -eq 100 -and @($lastObservations.items).Count -eq 1 -and $null -eq $lastObservations.next -and @($observationIds|Sort-Object -Unique).Count -eq 201) 'Discovery keyset pagination returned gaps or duplicates.'
        @{batches=$batchSamples;observations=400;elapsedMs=[Math]::Round($discoveryTimer.Elapsed.TotalMilliseconds);inventoryItems=@($graph.items).Count;dependencyEdges=@($graph.dependencies).Count;transitiveAffected=@($scaleImpact.impact.affected).Count}|ConvertTo-Json -Depth 6|Set-Content (Join-Path $proof 'inventory-ingestion.json')

        # Commit a forty-alert cohort before starting both paging workers.
        Stop-LabHost $web
        $web=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web','--Paging:WorkerEnabled','false'))
        $cohortIds=@(1..40|ForEach-Object {"paging-scale-$_"})
        for($i=0;$i -lt $cohortIds.Count;$i++){
            $service=if($i%2 -eq 0){'vpn'}else{'payroll'}
            $null=Call $employee POST /desk/incidents @{id=$cohortIds[$i];service=$service;impact='organisation';symptoms='Synthetic paging capacity marker.'} 201
        }
        $null=Invoke-RestMethod "$provider/fixture/paging-delay" -Method Post -NoProxy -ContentType application/json -Body '{"milliseconds":100}'
        Stop-LabHost $web
        $drainTimer=[Diagnostics.Stopwatch]::StartNew()
        $web=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web'))
        $recoveryReplica=Start-LabHost -Binary $binaryPath -HostArguments ($common+$remediationArguments+@('--ServiceMind:Role','web'))
        do{
            $networkPages=Call $networkResponder GET '/paging/deliveries' $null
            $payrollPages=Call $payrollResponder GET '/paging/deliveries' $null
            $drained=@(@($networkPages.deliveries)+@($payrollPages.deliveries)|Where-Object {$_.incidentId -in $cohortIds -and $_.action -eq 'trigger' -and $_.state -eq 'accepted'})
            if($drained.Count -eq 40){break}
            Start-Sleep -Milliseconds 200
        }while($drainTimer.Elapsed.TotalSeconds -lt 35)
        $cohortKeys=@($cohortIds|ForEach-Object {Get-PagingKey $_})
        $ledger=@((Invoke-RestMethod "$provider/fixture/paging-events" -NoProxy)|Where-Object {$_.dedup_key -in $cohortKeys})
        $concurrency=Invoke-RestMethod "$provider/fixture/paging-metrics" -NoProxy
        Check ($drained.Count -eq 40 -and $ledger.Count -eq 40 -and @($ledger|Where-Object attempts -ne 1).Count -eq 0 -and $concurrency.peakConcurrentRequests -ge 2) 'Paging cohort did not drain exactly once across two concurrent executors.'
        @{accepted=40;distinctProviderKeys=@($ledger.dedup_key|Sort-Object -Unique).Count;peakConcurrentRequests=$concurrency.peakConcurrentRequests;configuredProviderDelayMs=100;elapsedSeconds=[Math]::Round($drainTimer.Elapsed.TotalSeconds,2)}|ConvertTo-Json|Set-Content (Join-Path $proof 'paging-drain.json')
        $null=Invoke-RestMethod "$provider/fixture/paging-delay" -Method Post -NoProxy -ContentType application/json -Body '{"milliseconds":0}'
        Stop-LabHost $recoveryReplica;$recoveryReplica=$null
        Write-Output "Inventory: $(@($graph.items).Count) CIs, $(@($graph.dependencies).Count) dependencies, 400 discovery observations. Paging: 40 distinct effects, $($concurrency.peakConcurrentRequests) concurrent provider requests."

        # A bounded, synthetic release-evidence history exercises the complete qualification projection.
        $pilotSeed=@"
INSERT INTO pilot_qualification_evidence(tenant,profile,deployment,release,gate,version,reference,digest,outcome,observed_at,summary,recorder,recorded_at,review_decision,reviewer,review_note,reviewed_at)
SELECT '$tenant','integration','local-integration','working-copy',gate,n,'synthetic-'||gate||'-'||n,repeat('c',64),'blocked',
       EXTRACT(EPOCH FROM CURRENT_TIMESTAMP)::bigint-3600+n,'Synthetic release gate rehearsal','fixture-manager',
       EXTRACT(EPOCH FROM CURRENT_TIMESTAMP)::bigint-3600+n,'accept','fixture-reviewer','Reviewed synthetic rehearsal',
       EXTRACT(EPOCH FROM CURRENT_TIMESTAMP)::bigint-3500+n
FROM generate_series(1,20) n CROSS JOIN (VALUES('entra-sign-in'),('authorization'),('paging-vpn'),('paging-payroll'),('remediation-vpn'),('remediation-payroll'),('scalability'),('replica-recovery'),('postgres-failover'),('point-in-time-restore')) g(gate);
"@
        $null=Invoke-ProofSql $pilotSeed
        $largePilot=Call $automationManager GET $pilotRoute $null
        Check ($largePilot.passed -eq 1 -and @($largePilot.gates|Where-Object {$_.history.Count -eq 20}).Count -eq 10) 'Pilot evidence projection lost version history or miscounted blocked outcomes.'
        foreach($scenario in @(@{Mode='inventory';Token=$inventoryManager},@{Mode='paging';Token=$networkResponder},@{Mode='automation';Token=$automationManager},@{Mode='pilot-qualification';Token=$automationManager})){
            $command=[Diagnostics.ProcessStartInfo]::new()
            $command.FileName=(Get-Command node).Source
            foreach($argument in @('scripts/measure-pilot.mjs',$web.Address,'15','10',$scenario.Mode)){$command.ArgumentList.Add($argument)}
            $command.UseShellExecute=$false;$command.CreateNoWindow=$true;$command.RedirectStandardOutput=$true
            $command.Environment['SERVICEMIND_PILOT_TOKEN']=$scenario.Token
            $measurement=[Diagnostics.Process]::Start($command)
            try{
                $result=$measurement.StandardOutput.ReadToEnd();$measurement.WaitForExit()
                $result|Set-Content (Join-Path $proof "$($scenario.Mode)-load.json")
                Check ($measurement.ExitCode -eq 0) "$($scenario.Mode) workload failed."
            }finally{$measurement.Dispose()}
            $metric=$result|ConvertFrom-Json
            Check ($metric.p95Ms -le 500) "$($scenario.Mode) exceeded 500 ms local verification target."
            Write-Output "$($scenario.Mode) load: $($metric.succeeded)/$($metric.sent), p95 $($metric.p95Ms) ms."
        }
        $proposalIncidents=@(1..30|ForEach-Object {
            $receipt=Call $payrollMonitor POST /integrations/monitoring/events @{eventId="automation-scale-$_";service='payroll';targetId='integration-automation-payroll';signalCode='payroll-status-health';severity='degraded';summary='Cached status snapshot outdated on dashboard'} 201
            $null=Call $payrollAutomationOperator POST "/desk/incidents/$($receipt.incidentId)/actions" @{expectedRevision=1;action='triage';note='Synthetic capacity exercise.'}
            @{id=$receipt.incidentId;revision=2}
        })
        $proposalCommand=[Diagnostics.ProcessStartInfo]::new()
        $proposalCommand.FileName=(Get-Command node).Source
        foreach($argument in @('scripts/measure-pilot.mjs',$web.Address,'6','5','automation-proposals')){$proposalCommand.ArgumentList.Add($argument)}
        $proposalCommand.UseShellExecute=$false;$proposalCommand.CreateNoWindow=$true;$proposalCommand.RedirectStandardOutput=$true
        $proposalCommand.Environment['SERVICEMIND_PILOT_TOKEN']=$payrollAutomationOperator
        $proposalCommand.Environment['SERVICEMIND_AUTOMATION_INCIDENTS']=($proposalIncidents|ConvertTo-Json -Compress)
        $proposalMeasurement=[Diagnostics.Process]::Start($proposalCommand)
        try{
            $proposalResult=$proposalMeasurement.StandardOutput.ReadToEnd();$proposalMeasurement.WaitForExit()
            $proposalResult|Set-Content (Join-Path $proof 'automation-proposals-load.json')
            Check ($proposalMeasurement.ExitCode -eq 0) 'Governed proposal write workload failed.'
        }finally{$proposalMeasurement.Dispose()}
        $proposalMetric=$proposalResult|ConvertFrom-Json
        Check ($proposalMetric.p95Ms -le 500) 'Governed proposal workload exceeded 500 ms local verification target.'
        Write-Output "Automation proposals: $($proposalMetric.succeeded)/$($proposalMetric.sent), p95 $($proposalMetric.p95Ms) ms."
        # Synthetic historical cohort. 12,000 training observations, 600 matured holdout cases and 120 recent open cases.
        # VPN recovers before its baseline target; payroll recovers after it. Some historical cases are deliberately censored.
        $seedAnalytics=@"
WITH source AS (
    SELECT n,CASE WHEN n%2=0 THEN 'vpn' ELSE 'payroll' END AS service,
           CASE (n/2)%3 WHEN 0 THEN 'p1' WHEN 1 THEN 'p2' ELSE 'p3' END AS priority,
           (EXTRACT(EPOCH FROM CURRENT_TIMESTAMP)::bigint-CASE WHEN n<=12000 THEN (20+n%30)*86400 WHEN n<=12600 THEN 5*86400 ELSE 3600 END) AS opened,
           (n<=12000 AND n%100=0) OR n>12600 AS censored
    FROM generate_series(1,12720) n
), targets AS (
    SELECT *,CASE priority WHEN 'p1' THEN 900 WHEN 'p2' THEN 14400 ELSE 86400 END AS response_target,
        CASE priority WHEN 'p1' THEN 14400 WHEN 'p2' THEN 86400 ELSE 259200 END AS resolution_target FROM source
)
INSERT INTO desk_incidents(tenant,id,owner_id,service,symptoms,impact,priority,queue,state,revision,opened_at,response_due,responded_at,verified_at)
SELECT '$tenant','analytics-fixture-'||n,'analytics-synthetic-owner',service,'Synthetic analytics fixture',
    CASE priority WHEN 'p1' THEN 'organisation' WHEN 'p2' THEN 'multiple' ELSE 'individual' END,priority,
    CASE service WHEN 'vpn' THEN 'network-support' ELSE 'payroll-support' END,
    CASE WHEN censored THEN 'open' ELSE 'verified' END,1,opened,opened+response_target,
    CASE WHEN censored THEN NULL ELSE opened+response_target/2 END,
    CASE WHEN censored THEN NULL WHEN service='vpn' THEN opened+resolution_target*3/4 ELSE opened+resolution_target*3/2 END
FROM targets;
INSERT INTO incident_sla(tenant,incident_id,original_priority,policy_version,response_due,resolution_due)
SELECT tenant,id,priority,0,response_due,opened_at+CASE priority WHEN 'p1' THEN 14400 WHEN 'p2' THEN 86400 ELSE 259200 END
FROM desk_incidents WHERE tenant='$tenant' AND id LIKE 'analytics-fixture-%';
INSERT INTO desk_incidents(tenant,id,owner_id,service,symptoms,impact,priority,queue,state,revision,opened_at,response_due)
VALUES('$tenant','analytics-legacy','$employeeId','payroll','Legacy fixture','individual','p1','payroll-support','open',2,
    EXTRACT(EPOCH FROM CURRENT_TIMESTAMP)::bigint-432000,EXTRACT(EPOCH FROM CURRENT_TIMESTAMP)::bigint-345600);
"@
        $null=Invoke-ProofSql $seedAnalytics
        $legacyBefore=Call $employee GET '/sla/incidents/analytics-legacy' $null
        Check ($legacyBefore.originalPriority -eq 'p3' -and $legacyBefore.policyVersion -eq 0 -and $legacyBefore.resolutionStatus -eq 'overdue') 'Legacy incidence fallback did not retain original impact and response deadline.'
        & $binaryPath @common --ServiceMind:Role migrate
        if($LASTEXITCODE){throw 'Additive SLA migration replay failed.'}
        $legacyAfter=Call $employee GET '/sla/incidents/analytics-legacy' $null
        Check ($legacyAfter.responseDue -eq $legacyBefore.responseDue -and $legacyAfter.resolutionDue -eq $legacyBefore.resolutionDue -and @(Invoke-ProofSql "SELECT COUNT(*) FROM incident_sla WHERE tenant='$tenant' AND incident_id='analytics-legacy';") -contains '1') 'Legacy SLA backfill changed the original deadline or failed to persist.'
        $enterpriseAnalytics=Call $analyticsViewer GET '/analytics/dashboard?scope=enterprise&days=90' $null
        $predictions=Call $analyticsViewer GET '/analytics/predictions?scope=enterprise&days=90' $null
        $networkPredictions=Call $networkAnalyst GET '/analytics/predictions?scope=queue&days=90' $null
        $vpnRisk=@($predictions.groups | Where-Object service -eq 'vpn')
        $payrollRisk=@($predictions.groups | Where-Object service -eq 'payroll')
        Check ($enterpriseAnalytics.summary.total -ge 12720 -and $predictions.scored -ge 100 -and ($vpnRisk | Measure-Object low -Sum).Sum -ge 40 -and ($payrollRisk | Measure-Object high -Sum).Sum -ge 40 -and $predictions.evaluation.evaluated -ge 500 -and $predictions.evaluation.brierScore -lt 0.05 -and @($predictions.watchlist).Count -eq 0 -and @($networkPredictions.watchlist | Where-Object service -ne 'vpn').Count -eq 0) 'Survival model, held-out outcomes, aggregate metrics or queue watchlist did not match the labelled synthetic cohort.'
        $predictions | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $proof 'predictive-evaluation.json')
        $integrationCommand=[Diagnostics.ProcessStartInfo]::new()
        $integrationCommand.FileName=(Get-Command node).Source
        foreach($argument in @('scripts/measure-pilot.mjs',$web.Address,'15','10','integrations')){$integrationCommand.ArgumentList.Add($argument)}
        $integrationCommand.UseShellExecute=$false
        $integrationCommand.CreateNoWindow=$true
        $integrationCommand.RedirectStandardOutput=$true
        $integrationCommand.Environment['SERVICEMIND_PILOT_TOKEN']=$remediationOperator
        $integrationRun=[Diagnostics.Process]::Start($integrationCommand)
        try {
            $integrationData=$integrationRun.StandardOutput.ReadToEnd();$integrationRun.WaitForExit()
            $integrationData | Set-Content -LiteralPath (Join-Path $proof 'integration-load.json')
            Check ($integrationRun.ExitCode -eq 0) 'Integration workload did not complete all requests.'
        } finally {$integrationRun.Dispose()}
        $integrationLoad=$integrationData | ConvertFrom-Json
        Check ($integrationLoad.p95Ms -le 500) 'Integration requests exceeded 500 ms local p95 target.'
        Write-Output "Integrations: $($integrationLoad.succeeded) of $($integrationLoad.sent) requests, p95 $($integrationLoad.p95Ms) ms."
        $analyticsCommand=[Diagnostics.ProcessStartInfo]::new()
        $analyticsCommand.FileName=(Get-Command node).Source
        foreach($argument in @('scripts/measure-pilot.mjs',$web.Address,'15','10','analytics')){$analyticsCommand.ArgumentList.Add($argument)}
        $analyticsCommand.UseShellExecute=$false
        $analyticsCommand.CreateNoWindow=$true
        $analyticsCommand.RedirectStandardOutput=$true
        $analyticsCommand.Environment['SERVICEMIND_PILOT_TOKEN']=$analyticsViewer
        $analyticsRun=[Diagnostics.Process]::Start($analyticsCommand)
        try {
            $analyticsData=$analyticsRun.StandardOutput.ReadToEnd();$analyticsRun.WaitForExit()
            $analyticsData | Set-Content -LiteralPath (Join-Path $proof 'analytics-load.json')
            Check ($analyticsRun.ExitCode -eq 0) 'Analytics workload did not complete all requests.'
        } finally {$analyticsRun.Dispose()}
        $analyticsLoad=$analyticsData | ConvertFrom-Json
        Check ($analyticsLoad.p95Ms -le 500) 'Analytics exceeded the local 500 ms p95 verification target.'
        Write-Output "Analytics: $($enterpriseAnalytics.summary.total) incident records, $($analyticsLoad.succeeded) of $($analyticsLoad.sent) requests, p95 $($analyticsLoad.p95Ms) ms; holdout evaluated $($predictions.evaluation.evaluated), Brier score $($predictions.evaluation.brierScore)."
        $loadCommand = [Diagnostics.ProcessStartInfo]::new()
        $loadCommand.FileName = (Get-Command node).Source
        foreach ($argument in @('scripts/measure-pilot.mjs', $web.Address, '15', '15')) {
            $loadCommand.ArgumentList.Add($argument)
        }
        $loadCommand.UseShellExecute = $false
        $loadCommand.CreateNoWindow = $true
        $loadCommand.RedirectStandardOutput = $true
        $loadCommand.Environment['SERVICEMIND_PILOT_TOKEN'] = $employee
        $loadRun = [Diagnostics.Process]::Start($loadCommand)
        try {
            $loadData = $loadRun.StandardOutput.ReadToEnd()
            $loadRun.WaitForExit()
            $loadData | Set-Content -LiteralPath (Join-Path $proof 'local-load.json')
            Check ($loadRun.ExitCode -eq 0) 'The local load run did not complete all requested operations.'
        }
        finally { $loadRun.Dispose() }
        $load = $loadData | ConvertFrom-Json
        Write-Output "Local baseline: $($load.succeeded) of $($load.sent) requests, p95 $($load.p95Ms) ms. Evidence $proof"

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
        $null = Call $employee GET $vpnPath $null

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
            $web = Start-LabHost -Binary $binaryPath -HostArguments ($restoreArguments + @('--ServiceMind:Role','web', '--ServiceMind:DeskOnly','true','--Paging:Mode','disabled'))
            $restoredVpn = Call $networkAnalyst GET $vpnPath $null
            Check ($restoredVpn.incident.state -eq 'verified' -and $restoredVpn.incident.responseDue -eq $vpn.responseDue) 'Restore lost VPN workflow evidence.'
            $null = Call $deskAnalyst GET $vpnPath $null 404
            $null = Call $networkAnalyst GET "$vpnPath/copilot/$($knowledgeDraft.id)" $null 409
            $restoredHeadset = Call $employee GET $headset $null
            Check ($restoredHeadset.state -eq 'received' -and $restoredHeadset.decision.id -eq $headsetDecision.id) 'Restore lost equipment receipt or approval.'
            $restoredProblem = Call $networkAnalyst GET $problem $null
            $restoredChange = Call $networkAnalyst GET $change $null
            $restoredImpact = Call $networkAnalyst GET /cmdb/items/integration-gateway $null
            Check ($restoredProblem.item.state -eq 'resolved' -and @($restoredProblem.incidents).Count -eq 2 -and $restoredChange.item.state -eq 'rolled-back' -and @($restoredChange.versions).Count -eq 7 -and @($restoredImpact.impact.affected).Count -eq 2) 'Restore lost problem, change or configuration evidence.'
            $null = Call $payrollAnalyst GET $change $null 404
            $restoredMajor=Call $commander GET $major $null
            $restoredRecovery=Call $recoveryReviewer GET $recovery $null
            $restoredBlocked=Call $payrollRecoveryReviewer GET $blocked $null
            $restoredWithdrawn=Call $payrollRecoveryReviewer GET $sourceBlocked $null
            $restoredExpired=Call $payrollRecoveryReviewer GET $expiredRecovery $null
            $restoredCancelled=Call $payrollRecoveryReviewer GET $cancelledRecovery $null
            Check ($restoredMajor.item.state -eq 'closed' -and @($restoredMajor.incidents).Count -eq 2 -and $restoredRecovery.run.state -eq 'completed' -and $restoredBlocked.run.state -eq 'blocked' -and $restoredWithdrawn.run.state -eq 'blocked' -and $restoredExpired.run.state -eq 'blocked' -and $restoredCancelled.run.state -eq 'cancelled' -and @($restoredRecovery.activity | Where-Object action -eq 'guidance-recorded').Count -eq 1) 'Restore lost major incident or recovery workflow evidence.'
            $null=Call $payrollCommander GET $major $null 404
            $restoredSla=Call $employee GET '/sla/incidents/integration-sla-new' $null
            $restoredAnalytics=Call $analyticsViewer GET '/analytics/dashboard?scope=enterprise&days=90' $null
            Check ($restoredSla.policyVersion -eq 1 -and $restoredSla.resolutionDue -eq $newSla.resolutionDue -and $restoredAnalytics.summary.total -eq $enterpriseAnalytics.summary.total) 'Restore lost SLA assignment or analytics cohort records.'
            $restoredRemediation=Call $remediationReviewer GET $runPath $null
            $restoredMonitoring=Call $networkAnalyst GET $monitorIncident $null
            Check ($restoredRemediation.item.state -eq 'completed' -and $restoredRemediation.dispatchSealed -and $restoredRemediation.item.providerReference -eq $verifiedRemediation.item.providerReference -and $restoredMonitoring.incident.state -eq 'verified' -and $restoredMonitoring.sla.calendarVersion -eq 1 -and $restoredMonitoring.sla.resolutionDue -eq $monitorSla.resolutionDue) 'Restore lost remediation or calendar evidence.'
            $restoredObservation=Call $inventoryManager GET $observationPath $null
            $restoredGraph=Call $inventoryManager GET '/cmdb/items?service=enterprise' $null
            $restoredPaging=Call $networkResponder GET "/paging/deliveries/$pagingId" $null
            $restoredLostPage=Call $payrollResponder GET "/paging/deliveries/$lostPagingId" $null
            Check ($restoredObservation.configuration.name -eq 'Observed gateway updated' -and @($restoredObservation.history).Count -eq 2 -and @($restoredGraph.dependencies|Where-Object {$_.dependentId -eq $sharedPayroll -and $_.dependencyId -eq $sharedVpn}).Count -eq 1 -and @($restoredPaging.deliveries|Where-Object state -eq 'accepted').Count -eq 3 -and @($restoredLostPage.deliveries|Where-Object state -eq 'uncertain').Count -eq 1) 'Restore lost reviewed discovery, cross-service edges or paging delivery evidence.'
            foreach($service in @('vpn','payroll')){
                $case=@($recipeCases|Where-Object service -eq $service)[0]
                $restoredAi=Call $case.reviewer GET "/integrations/remediations/$($advancedRuns[$service])" $null
                $restoredEval=Call $automationManager GET "/automation/evaluations/$($evaluations[$service])" $null
                $restoredAiCatalogue=Call $automationManager GET "/automation/catalogue?service=$service" $null
                Check ($restoredAi.item.state -eq 'completed' -and $restoredAi.proposalId -eq $advancedProposals[$service] -and $restoredEval.result.learned.correct -eq 18 -and $restoredAiCatalogue.engine -eq 'learned') 'Restore lost model evaluation, promotion or advanced provider evidence.'
            }
            $restoredPilot=Call $automationManager GET $pilotRoute $null
            Check ($restoredPilot.profile -eq 'integration' -and $restoredPilot.status -eq 'rehearsal' -and $restoredPilot.passed -eq 1 -and @($restoredPilot.gates[0].history).Count -eq 2) 'Restore lost reviewed pilot evidence or its rehearsal provenance.'
            $null = Call $employee GET /plans $null 404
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
    if ($null -ne $recoveryReplica) { Stop-LabHost $recoveryReplica }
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
