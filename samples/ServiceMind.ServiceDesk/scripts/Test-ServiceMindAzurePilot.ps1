#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][guid]$SubscriptionId,
    [Parameter(Mandatory)][guid]$TenantId,
    [Parameter(Mandatory)][string]$ResourceGroup,
    [string]$WebName='servicemind-pilot',
    [string]$PostgresServer,
    [switch]$PreflightOnly,
    [string]$EvidencePath
)

$ErrorActionPreference='Stop'
$reference='azure-pilot-'+[guid]::NewGuid().ToString('N')
$started=[DateTimeOffset]::UtcNow
$checks=[Collections.Generic.List[object]]::new()
$scope=@('--subscription',$SubscriptionId.ToString(),'--only-show-errors','-o','json')
$baseId="/subscriptions/$SubscriptionId/resourceGroups/$ResourceGroup"
function Read-Azure([string[]]$Arguments){
    # Explicitly scope every operation. Discard CLI diagnostics and never request secret values or access tokens.
    $reply= & az @Arguments @scope 2>$null
    if($LASTEXITCODE -ne 0){throw "Azure read failed ($($Arguments[0]) $($Arguments[1])). Check dedicated subscription access."}
    $reply|ConvertFrom-Json
}
function Observe([string]$Id,[bool]$Passed,[string]$Detail){
    $checks.Add([ordered]@{id=$Id;state=if($Passed){'passed'}else{'failed'};detail=$Detail})
}
function Read-Resource([string]$Id,[string]$Version,[string]$Projection){
    Read-Azure @('resource','show','--ids',$Id,'--api-version',$Version,'--query',$Projection)
}

$origin=$null
try {
    if($ResourceGroup -notmatch '^[A-Za-z0-9_.()\-]{1,90}$' -or $ResourceGroup.EndsWith('.')){throw 'Supply a valid dedicated resource group name.'}
    $account=Read-Azure @('account','show','--query','{id:id,tenant:tenantId,state:state}')
    if($account.id -ne $SubscriptionId.ToString() -or $account.tenant -ne $TenantId.ToString() -or $account.state -ne 'Enabled'){
        throw 'The subscription and tenant do not match the expected dedicated enabled Azure account.'
    }
    $group=Read-Azure @('group','show','--name',$ResourceGroup,'--query','{id:id,location:location,state:properties.provisioningState}')
    if($group.id -ne $baseId -or $group.state -ne 'Succeeded'){throw 'The dedicated group does not match the expected subscription or is not ready.'}
    Observe 'azure-context' $true "Authenticated ARM read of the expected dedicated resource group in $($group.location)."
    if(!$PreflightOnly){
        if($WebName -notmatch '^[a-z][a-z0-9-]{1,30}[a-z0-9]$' -or $PostgresServer -notmatch '^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$'){
            throw 'Supply the exact Container App and PostgreSQL server names.'
        }
        $web=Read-Resource "$baseId/providers/Microsoft.App/containerApps/$WebName" '2024-03-01' "{state:properties.provisioningState,workload:properties.workloadProfileName,environment:properties.managedEnvironmentId,public:properties.configuration.ingress.external,insecure:properties.configuration.ingress.allowInsecure,fqdn:properties.configuration.ingress.fqdn,identities:keys(identity.userAssignedIdentities),image:properties.template.containers[?name=='web'].image|[0],minimum:properties.template.scale.minReplicas,maximum:properties.template.scale.maxReplicas,probes:properties.template.containers[?name=='web'].probes|[0],secrets:properties.configuration.secrets[].{name:name,keyVaultUrl:keyVaultUrl,identity:identity},profile:properties.template.containers[?name=='web'].env[]|[?name=='ServiceMind__Profile'].value|[0],tenant:properties.template.containers[?name=='web'].env[]|[?name=='Identity__TenantId'].value|[0],client:properties.template.containers[?name=='web'].env[]|[?name=='Identity__BrowserClientId'].value|[0],deployment:properties.template.containers[?name=='web'].env[]|[?name=='Pilot__DeploymentId'].value|[0],digest:properties.template.containers[?name=='web'].env[]|[?name=='Pilot__ReleaseDigest'].value|[0],permitModel:properties.template.containers[?name=='web'].env[]|[?name=='Automation__PermitLearnedModel'].value|[0]}"
        $digestOk=$web.image -match '@sha256:[a-f0-9]{64}$' -and $web.digest -eq ($web.image -split '@')[-1]
        Observe 'immutable-image' ($digestOk -and ![string]::IsNullOrWhiteSpace($web.deployment)) 'Verify image digest and deployment identity match the qualification record scope.'
        Observe 'web-ingress' ($web.state -eq 'Succeeded' -and $web.public -eq $true -and $web.insecure -eq $false -and $web.profile -eq 'production') 'Verify HTTPS-only public ingress and production application profile.'
        Observe 'web-scaling' ($web.minimum -ge 1 -and $web.maximum -ge 2 -and @($web.probes | Where-Object {$_.type -eq 'Readiness' -and $_.httpGet.path -eq '/health/ready'}).Count -eq 1) 'Verify bounded replica scaling and database-aware readiness probe.'
        $migration=Read-Resource "$baseId/providers/Microsoft.App/jobs/$WebName-migrate" '2024-03-01' '{state:properties.provisioningState,identities:keys(identity.userAssignedIdentities),image:properties.template.containers[0].image,secrets:properties.configuration.secrets[].{name:name,keyVaultUrl:keyVaultUrl,identity:identity}}'
        $webDb=@($web.secrets|Where-Object name -eq 'database')
        $browserSecret=@($web.secrets|Where-Object name -eq 'entra-secret')
        $migrationDb=@($migration.secrets|Where-Object name -eq 'database')
        $different=(@($web.identities).Count -eq 1 -and @($migration.identities).Count -eq 1 -and $web.identities[0] -ne $migration.identities[0])
        $separate=$webDb.Count -eq 1 -and $migrationDb.Count -eq 1 -and $browserSecret.Count -eq 1 -and
            $webDb[0].keyVaultUrl -like 'https://*/secrets/*' -and $migrationDb[0].keyVaultUrl -like 'https://*/secrets/*' -and
            $browserSecret[0].keyVaultUrl -like 'https://*/secrets/*' -and $webDb[0].keyVaultUrl -ne $migrationDb[0].keyVaultUrl -and
            $webDb[0].identity -eq $web.identities[0] -and $browserSecret[0].identity -eq $web.identities[0] -and $migrationDb[0].identity -eq $migration.identities[0]
        Observe 'identity-and-secret-references' ($different -and $separate -and $migration.state -eq 'Succeeded' -and $migration.image -eq $web.image) 'Verify distinct application and migration identities and separate Key Vault references. Verify actual RBAC at the provider and database.'
        $database=Read-Resource "$baseId/providers/Microsoft.DBforPostgreSQL/flexibleServers/$PostgresServer" '2024-08-01' '{state:properties.state,access:properties.network.publicNetworkAccess,subnet:properties.network.delegatedSubnetResourceId,dns:properties.network.privateDnsZoneArmResourceId,ha:properties.highAvailability.mode,retention:properties.backup.backupRetentionDays}'
        Observe 'private-postgresql' ($database.state -eq 'Ready' -and $database.access -eq 'Disabled' -and $database.subnet -and $database.dns -and $database.retention -ge 7) 'Verify private PostgreSQL networking and backup retention.'
        Observe 'standby-configured' ($database.ha -in @('ZoneRedundant','SameZone')) 'Managed standby failover requires configured PostgreSQL high availability.'
        if(!$web.environment.StartsWith("$baseId/providers/Microsoft.App/managedEnvironments/",[StringComparison]::OrdinalIgnoreCase)){throw 'The Container Apps environment is outside the dedicated resource group.'}
        $environment=Read-Resource $web.environment '2024-03-01' '{redundant:properties.zoneRedundant,subnet:properties.vnetConfiguration.infrastructureSubnetId}'
        Observe 'zonal-container-environment' ($environment.redundant -eq $true -and $environment.subnet) 'Verify zonal Container Apps environment and dedicated network integration.'
        $origin=[uri]("https://"+$web.fqdn+"/")
        $clientId=[guid]::Empty
        if($origin.Host -notlike '*.azurecontainerapps.io' -or $web.tenant -ne $TenantId.ToString() -or ![guid]::TryParse($web.client,[ref]$clientId)){throw 'Azure origin, tenant or Entra app registration could not be established.'}
        $app=Read-Azure @('ad','app','show','--id',$web.client,'--query','{audience:signInAudience,redirects:web.redirectUris,roles:appRoles[].value,requestedAccessTokenVersion:api.requestedAccessTokenVersion}')
        $principal=Read-Azure @('ad','sp','show','--id',$web.client,'--query','{assignmentRequired:appRoleAssignmentRequired,owner:appOwnerOrganizationId}')
        Observe 'entra-registration' ($app.audience -eq 'AzureADMyOrg' -and $app.requestedAccessTokenVersion -eq 2 -and ($origin.AbsoluteUri+'signin-oidc') -in $app.redirects -and $principal.assignmentRequired -eq $true -and $principal.owner -eq $TenantId.ToString() -and 'ServiceMind.AutomationReviewer' -in $app.roles) 'Verify single-tenant registration, v2 access tokens, exact callback URI and assigned application access.'
        $handler=[Net.Http.HttpClientHandler]::new()
        $handler.AllowAutoRedirect=$false
        $http=[Net.Http.HttpClient]::new($handler)
        $http.Timeout=[TimeSpan]::FromSeconds(10)
        try {
            $health=$http.GetAsync([uri]::new($origin,'health/ready')).GetAwaiter().GetResult()
            $session=$http.GetAsync([uri]::new($origin,'session')).GetAwaiter().GetResult()
            $sessionBody=$session.Content.ReadAsStringAsync().GetAwaiter().GetResult()|ConvertFrom-Json
            $restricted=$http.GetAsync([uri]::new($origin,'api/automation/pilot-qualification')).GetAwaiter().GetResult()
            Observe 'public-readiness' ([int]$health.StatusCode -eq 200) 'Read the readiness endpoint over HTTPS.'
            Observe 'anonymous-denial' ($sessionBody.profile -eq 'production' -and !$sessionBody.authenticated -and $sessionBody.browser -and [int]$restricted.StatusCode -eq 401) 'Anonymous session is unauthenticated and protected qualification API denies access.'
            $signin=$http.GetAsync([uri]::new($origin,'signin')).GetAwaiter().GetResult()
            $redirect=$signin.Headers.Location
            $expectedPath="/$TenantId/oauth2/v2.0/authorize"
            Observe 'entra-challenge' ([int]$signin.StatusCode -eq 302 -and $redirect.Scheme -eq 'https' -and $redirect.Host -eq 'login.microsoftonline.com' -and $redirect.AbsolutePath -eq $expectedPath -and $redirect.Query -match 'code_challenge_method=S256') 'Verify tenant-specific authorization redirect and PKCE. Complete browser sign-in separately with assigned test users.'
        }finally{$http.Dispose()}
    }
} catch {
    $checks.Add([ordered]@{id='preflight-blocker';state='blocked';detail=$_.Exception.Message})
}
$report=[ordered]@{reference=$reference;startedAt=$started.ToString('o');finishedAt=[DateTimeOffset]::UtcNow.ToString('o');subscriptionId=$SubscriptionId.ToString();tenantId=$TenantId.ToString();resourceGroup=$ResourceGroup;origin=if($origin){$origin.AbsoluteUri}else{$null};scope=if($PreflightOnly){'authenticated-context'}else{'live-configuration-and-anonymous-endpoints'};checks=$checks.ToArray()}
$json=$report|ConvertTo-Json -Depth 8
if($EvidencePath){
    if(Test-Path -LiteralPath $EvidencePath){throw 'Choose a new evidence output file.'}
    $json|Set-Content -LiteralPath $EvidencePath -Encoding utf8
}
$json
if(@($checks|Where-Object state -ne 'passed').Count){exit 1}
