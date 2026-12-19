#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Binary, [Parameter(Mandatory)][string]$DataPath, [switch]$VerifyRankerFixture)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')
$data = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataPath)
if (Test-Path -LiteralPath $data) { throw 'Choose a fresh demo data directory.' }

function Invoke-KnowledgeRequest($Actor, $Method, $Path, $Body = $null, [int]$Code = 200) {
    $headers = @{}
    if ($Actor) { $headers['X-Demo-Actor'] = $Actor }
    $request = @{
        Uri = $server.Address + $Path; Method = $Method; Headers = $headers
        SkipHttpErrorCheck = $true; NoProxy = $true; TimeoutSec = 12
    }
    if ($null -ne $Body) {
        $request.ContentType = 'application/json'
        $request.Body = ConvertTo-Json -InputObject $Body -Compress
    }
    $reply = Invoke-WebRequest @request
    if ([int]$reply.StatusCode -ne $Code) {
        throw "$Actor $Method $Path returned $($reply.StatusCode), expected $Code. $($reply.Content)"
    }
    if ($reply.Headers['Cache-Control'] -notmatch 'no-store') { throw 'Missing no-store on a knowledge response.' }
    if ($reply.Headers['Content-Type'] -match 'application/json') {
        return ,(ConvertFrom-Json -InputObject $reply.Content -NoEnumerate)
    }
    return $reply.Content
}

function Assert-Knowledge([bool]$Condition, [string]$Failure) {
    if (-not $Condition) { throw $Failure }
}

function New-KnowledgeRevision($Id, $Service, $Audience, $Title, $Guidance, [int]$ExpectedRevision = 0) {
    Invoke-KnowledgeRequest oliver POST /api/knowledge/articles @{
        id = $Id; service = $Service; audience = $Audience; title = $Title
        guidance = $Guidance; expectedRevision = $ExpectedRevision
    } 201
}

function Publish-KnowledgeRevision($Id, [int]$Revision = 1) {
    Invoke-KnowledgeRequest oliver POST "/api/knowledge/articles/$Id/revisions/$Revision/publication"
}

$server = $null
$root = '/api/knowledge'
$vpn = '/api/desk/incidents/knowledge-vpn'
$payroll = '/api/desk/incidents/knowledge-payroll'
$staffDraft = @{ expectedRevision = 1; audience = 'operator' }
$publicDraft = @{ expectedRevision = 1; audience = 'requester' }
$arguments = @('--Demo:Data', $data)
$fixture = $null
try {
    if ($VerifyRankerFixture) {
        $fixtureInfo = [Diagnostics.ProcessStartInfo]::new()
        $fixtureInfo.FileName = (Get-Command node).Source
        $fixtureInfo.ArgumentList.Add((Join-Path $PSScriptRoot '../tests/knowledge-ranker-fixture.mjs'))
        $fixtureInfo.UseShellExecute = $false
        $fixtureInfo.CreateNoWindow = $true
        $fixtureInfo.RedirectStandardOutput = $true
        $fixture = [Diagnostics.Process]::Start($fixtureInfo)
        $address = $fixture.StandardOutput.ReadLineAsync()
        if (!$address.Wait(5000) -or $address.Result -notmatch '^http://127\.0\.0\.1:\d+$') {
            throw 'Ranker fixture did not report a loopback URL.'
        }
        $arguments += @('--Knowledge:OllamaModel', 'synthetic-ranker', '--Knowledge:OllamaUrl', $address.Result)
    }
    $server = Start-LabHost -Binary $Binary -HostArguments $arguments
    Assert-Knowledge ((Invoke-KnowledgeRequest '' GET /knowledge.html).Contains('/knowledge.js')) 'Missing knowledge browser page.'
    $null = Invoke-KnowledgeRequest '' GET "$root/search?q=vpn" $null 401
    $null = Invoke-KnowledgeRequest assistant GET "$root/search?q=vpn" $null 403
    $null = Invoke-KnowledgeRequest maya GET "$root/articles" $null 403
    $null = Invoke-KnowledgeRequest maya POST "$root/articles" @{ id = 'invalid' } 403
    $null = New-KnowledgeRevision kb-vpn vpn requester 'VPN certificate renewal' 'Check the certificate expiry in the company VPN app.'
    $null = New-KnowledgeRevision kb-vpn-staff vpn operator 'VPN certificate renewal profile mismatch' 'STAFF-ONLY-REVIEW: Inspect the rollout record for the profile mismatch.'
    $null = New-KnowledgeRevision kb-payroll payroll requester 'Payroll submission deadline' 'Check the approved payroll submission timetable.'
    $null = New-KnowledgeRevision kb-payroll-steps payroll requester 'Payroll submission steps' 'Review the guide before submitting.'
    $before = Invoke-KnowledgeRequest maya GET "$root/search?service=vpn&q=certificate"
    Assert-Knowledge ($before.Count -eq 0) 'A draft appeared in search.'
    $null = Invoke-KnowledgeRequest maya GET "$root/articles/kb-vpn/revisions/1" $null 404
    $null = Invoke-KnowledgeRequest maya POST "$root/articles/kb-vpn/revisions/1/publication" $null 403
    $null = Publish-KnowledgeRevision kb-vpn
    $null = Publish-KnowledgeRevision kb-vpn-staff
    $null = Publish-KnowledgeRevision kb-payroll
    $null = Publish-KnowledgeRevision kb-payroll-steps

    $public = Invoke-KnowledgeRequest maya GET "$root/search?service=vpn&q=certificate"
    $staff = Invoke-KnowledgeRequest oliver GET "$root/search?service=vpn&q=certificate"
    $tenant = Invoke-KnowledgeRequest other-reviewer GET "$root/search?service=vpn&q=certificate"
    Assert-Knowledge ($public.Count -eq 1 -and $public[0].id -eq 'kb-vpn' -and $staff.Count -eq 2 -and
        $tenant.Count -eq 0 -and $public[0].revision -eq 1) 'Search leaked a tenant, a role or a service.'
    $null = Invoke-KnowledgeRequest maya GET "$root/articles/kb-vpn-staff/revisions/1" $null 404
    $null = Invoke-KnowledgeRequest other-reviewer GET $public[0].url $null 404
    $citation = Invoke-KnowledgeRequest maya GET $public[0].url
    Assert-Knowledge ($citation.guidance -eq $public[0].guidance -and $citation.revision -eq 1) 'The citation did not resolve to the exact evidence.'
    $null = Invoke-KnowledgeRequest maya POST /api/desk/incidents @{
        id = 'knowledge-vpn'; service = 'vpn'; impact = 'individual'; symptoms = 'Certificate renewal reports a profile mismatch.'
    } 201
    $null = Invoke-KnowledgeRequest maya POST /api/desk/incidents @{
        id = 'knowledge-payroll'; service = 'payroll'; impact = 'individual'; symptoms = 'I missed the submission deadline.'
    } 201
    $null = Invoke-KnowledgeRequest oliver POST "$vpn/actions" @{
        expectedRevision = 1; action = 'triage'; note = 'PRIVATE-INCIDENT-NOTE'
    }
    $staffDraft.expectedRevision = 2
    $publicDraft.expectedRevision = 2
    $null = Invoke-KnowledgeRequest maya POST "$vpn/copilot" $staffDraft 403
    $null = Invoke-KnowledgeRequest assistant POST "$vpn/copilot" $staffDraft 403
    $internal = Invoke-KnowledgeRequest oliver POST "$vpn/copilot" $staffDraft 201
    $external = Invoke-KnowledgeRequest oliver POST "$vpn/copilot" $publicDraft 201
    $payrollDraft = Invoke-KnowledgeRequest oliver POST "$payroll/copilot" @{ expectedRevision = 1; audience = 'requester' } 201
    $expectedVpnEngine = if ($VerifyRankerFixture) { 'local-model' } else { 'rules' }
    $expectedPayrollEngine = if ($VerifyRankerFixture) { 'rules-fallback' } else { 'rules' }
    Assert-Knowledge ($internal.citation.id -eq 'kb-vpn-staff' -and $external.citation.id -eq 'kb-vpn' -and
        $payrollDraft.citation.id -eq 'kb-payroll' -and $internal.engine -eq $expectedVpnEngine -and
        $payrollDraft.engine -eq $expectedPayrollEngine -and
        $external.state -eq 'review-required' -and ($external | ConvertTo-Json -Depth 5) -notmatch 'PRIVATE-INCIDENT-NOTE|STAFF-ONLY-REVIEW') 'Audience or citation selection failed.'
    $null = Invoke-KnowledgeRequest maya GET "$vpn/copilot/$($external.id)" $null 403
    $incident = Invoke-KnowledgeRequest maya GET $vpn
    Assert-Knowledge ($incident.incident.revision -eq 2 -and !$incident.incident.publicResolution) 'A copilot draft changed the incident.'

    # The same bounded reranker serves major incident diagnosis without granting execution authority.
    $null=Invoke-KnowledgeRequest maya POST /api/desk/incidents @{id='ranker-major-vpn';service='vpn';impact='organisation';symptoms='Certificate renewal reports a profile mismatch.'} 201
    $null=Invoke-KnowledgeRequest 'desk-analyst' POST /api/desk/incidents/ranker-major-vpn/actions @{expectedRevision=1;action='handoff';queue='network-support';note='PRIVATE-INCIDENT-NOTE'}
    $null=Invoke-KnowledgeRequest 'network-commander' POST /api/major-incidents @{id='ranker-major-vpn';service='vpn';title='VPN certificate renewal';incidents=@(@{id='ranker-major-vpn';revision=2})} 201
    $null=Invoke-KnowledgeRequest maya POST /api/desk/incidents @{id='ranker-major-payroll';service='payroll';impact='organisation';symptoms='Payroll submission deadline missed.'} 201
    $null=Invoke-KnowledgeRequest 'desk-analyst' POST /api/desk/incidents/ranker-major-payroll/actions @{expectedRevision=1;action='handoff';queue='payroll-support';note='Payroll support investigation.'}
    $null=Invoke-KnowledgeRequest 'payroll-commander' POST /api/major-incidents @{id='ranker-major-payroll';service='payroll';title='Payroll submission deadline';incidents=@(@{id='ranker-major-payroll';revision=2})} 201
    $majorVpn=Invoke-KnowledgeRequest 'network-commander' GET '/api/major-incidents/ranker-major-vpn/diagnosis?revision=1'
    $majorPayroll=Invoke-KnowledgeRequest 'payroll-commander' GET '/api/major-incidents/ranker-major-payroll/diagnosis?revision=1'
    Assert-Knowledge ($majorVpn.engine -eq $expectedVpnEngine -and $majorVpn.citation.id -eq 'kb-vpn-staff' -and $majorPayroll.engine -eq $expectedPayrollEngine -and $majorPayroll.citation.id -eq 'kb-payroll') 'Major incident ranker or fallback failed.'
    $null=Invoke-KnowledgeRequest 'payroll-commander' GET '/api/major-incidents/ranker-major-vpn/diagnosis?revision=1' $null 404
    $majorUnchanged=Invoke-KnowledgeRequest 'network-commander' GET /api/major-incidents/ranker-major-vpn
    Assert-Knowledge ($majorUnchanged.item.revision -eq 1 -and $majorUnchanged.workflows.Count -eq 0) 'Diagnostic advice issued an unauthorised workflow.'

    $null = New-KnowledgeRevision kb-vpn vpn operator 'VPN certificate renewal' 'RESTRICTED-REPLACEMENT: Refer to the rollout record.' 1
    $duringDraft = Invoke-KnowledgeRequest maya GET $citation.url
    Assert-Knowledge ($duringDraft.revision -eq 1) 'An unpublished revision superseded a live citation.'
    $null = Publish-KnowledgeRevision kb-vpn 2
    $null = Invoke-KnowledgeRequest maya GET $citation.url $null 404
    $null = Invoke-KnowledgeRequest maya GET "$root/articles/kb-vpn/revisions/2" $null 404
    $null = Invoke-KnowledgeRequest oliver GET "$vpn/copilot/$($external.id)" $null 409
    $none = Invoke-KnowledgeRequest oliver POST "$vpn/copilot" $publicDraft
    Assert-Knowledge ($none.state -eq 'no-evidence') 'The public draft used an operator article.'
    $null = Invoke-KnowledgeRequest oliver DELETE "$root/articles/kb-vpn-staff/revisions/1/publication"
    $null = Invoke-KnowledgeRequest oliver DELETE "$root/articles/kb-vpn/revisions/2/publication"
    $after = Invoke-KnowledgeRequest oliver GET "$root/search?service=vpn&q=certificate"
    Assert-Knowledge ($after.Count -eq 0) 'Withdrawn evidence still appeared in search.'
    $majorWithdrawn=Invoke-KnowledgeRequest 'network-commander' GET '/api/major-incidents/ranker-major-vpn/diagnosis?revision=1'
    Assert-Knowledge ($majorWithdrawn.state -eq 'no-evidence' -and !$majorWithdrawn.citation) 'Major incident diagnosis retained withdrawn evidence.'
    $null = Invoke-KnowledgeRequest oliver GET $internal.citation.url $null 404
    $null = Invoke-KnowledgeRequest oliver GET "$vpn/copilot/$($internal.id)" $null 409

    Stop-LabHost $server
    $server = $null
    $server = Start-LabHost -Binary $Binary -HostArguments $arguments
    $null = Invoke-KnowledgeRequest oliver GET "$vpn/copilot/$($internal.id)" $null 409
    $retained = Invoke-KnowledgeRequest oliver GET "$payroll/copilot/$($payrollDraft.id)"
    Assert-Knowledge ($retained.citation.revision -eq 1 -and $retained.citation.id -eq 'kb-payroll') 'Restart lost an active citation.'
    $null = Invoke-KnowledgeRequest oliver POST "$payroll/actions" @{
        expectedRevision = 1; action = 'handoff'; queue = 'payroll-support'; note = 'Assign to payroll.'
    }
    $null = Invoke-KnowledgeRequest oliver GET "$payroll/copilot/$($payrollDraft.id)" $null 409
    $unknown = Invoke-KnowledgeRequest oliver POST "$payroll/copilot" @{ expectedRevision = 1; audience = 'operator' } 409
    Assert-Knowledge (!$unknown.PSObject.Properties['citation']) 'A stale incident response retained a citation.'

    Write-Output 'Knowledge passed tenant and role isolation, exact revision lookup, supersession, withdrawal, abstention, persistence and stale-draft rejection.'
    if ($VerifyRankerFixture) { Write-Output 'Ranker fixture passed valid VPN selection and rules fallback for out-of-range payroll selection in both analyst and major incident diagnosis.' }
}
finally {
    if ($server) { Stop-LabHost $server }
    if ($fixture) {
        if (!$fixture.HasExited) { $fixture.Kill($true); $fixture.WaitForExit() }
        $fixture.Dispose()
    }
}
