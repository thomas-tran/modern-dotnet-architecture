#requires -Version 7.0
[CmdletBinding(DefaultParameterSetName='Azure')]
param(
    [Parameter(Mandatory)][ValidateSet('vpn','payroll')][string]$Service,
    [Parameter(Mandatory)][uri]$Origin,
    [Parameter(Mandatory,ParameterSetName='Azure')][Guid]$SubscriptionId,
    [Parameter(Mandatory,ParameterSetName='Azure')][ValidatePattern('^[a-zA-Z0-9._()-]{1,90}$')][string]$ResourceGroup,
    [Parameter(Mandatory,ParameterSetName='Azure')][ValidatePattern('^api://[a-fA-F0-9-]{36}/\.default$')][string]$ApiScope,
    [Parameter(Mandatory,ParameterSetName='Fixture')][string]$SyntheticInventoryFile,
    [ValidateSet('low','medium','high','critical')][string]$ProposedCriticality='medium'
)
$ErrorActionPreference='Stop'
$fixture=$PSCmdlet.ParameterSetName -eq 'Fixture'
if($Origin.UserInfo -or $Origin.Query -or $Origin.Fragment -or $Origin.AbsolutePath -ne '/' -or
    ($fixture -and ($Origin.Scheme -ne 'http' -or $Origin.Host -ne '127.0.0.1')) -or
    (!$fixture -and $Origin.Scheme -ne 'https')){
    throw 'Use the authorised ServiceMind HTTPS origin, or an isolated loopback fixture origin.'
}
if($fixture){
    $resources=@(Get-Content -LiteralPath $SyntheticInventoryFile -Raw|ConvertFrom-Json)
    $token=$env:SERVICEMIND_DISCOVERY_TOKEN
}else{
    $account=az account show --subscription $SubscriptionId --query '{type:user.type}' --output json --only-show-errors
    if($LASTEXITCODE -or ($account|ConvertFrom-Json).type -ne 'servicePrincipal'){
        throw 'Sign in as the dedicated managed identity or application principal before running discovery.'
    }
    $result=az resource list --subscription $SubscriptionId --resource-group $ResourceGroup --query '[].{id:id,name:name,type:type}' --output json --only-show-errors
    if($LASTEXITCODE){throw 'Azure inventory lookup failed.'}
    $resources=@($result|ConvertFrom-Json)
    $token=az account get-access-token --subscription $SubscriptionId --scope $ApiScope --query accessToken --output tsv --only-show-errors
    if($LASTEXITCODE){throw 'Could not obtain the ServiceMind workload access token.'}
}
if([string]::IsNullOrWhiteSpace($token)){throw 'A workload access token is required.'}
if($resources.Count -gt 1000){throw 'Limit an individual collection to 1,000 resources in a dedicated managed scope.'}
if(!$resources.Count){Write-Output 'No observed resources. Existing inventory is retained.';return}
$items=@($resources|Sort-Object id|ForEach-Object {
    if($_.id -notmatch '^[a-zA-Z0-9/_.:-]{1,512}$' -or [string]::IsNullOrWhiteSpace($_.name) -or $_.name.Length -gt 120){throw 'An inventory resource has unsupported identity or name fields.'}
    $kind=if($_.type -match '^Microsoft\.(Web|App|ContainerService)/'){'application'}else{'infrastructure'}
    @{externalId=$_.id.ToLowerInvariant();name=$_.name;kind=$kind;criticality=$ProposedCriticality}
})
$scan=[Guid]::NewGuid().ToString('N')
$sequence=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()*1000
$accepted=0
try{
    for($start=0;$start -lt $items.Count;$start+=25){
        $length=[Math]::Min(25,$items.Count-$start)
        $batch=@{batchId="$scan-$start";service=$Service;sequence=$sequence+$start;items=@($items[$start..($start+$length-1)])}|ConvertTo-Json -Depth 5 -Compress
        $arguments=@{Uri=[uri]::new($Origin,'api/discovery/batches');Method='POST';Headers=@{Authorization="Bearer $token"};ContentType='application/json';Body=$batch;TimeoutSec=12;MaximumRedirection=0;SkipHttpErrorCheck=$true}
        if($fixture){$arguments.NoProxy=$true}
        for($attempt=1;$attempt -le 3;$attempt++){
            try{$reply=Invoke-WebRequest @arguments -ErrorAction Stop;break}
            catch{if($attempt -eq 3){throw 'Discovery batch transport failed after bounded retries.'};Start-Sleep -Milliseconds 300}
        }
        if([int]$reply.StatusCode -notin 200,201){throw "Discovery batch rejected with HTTP $([int]$reply.StatusCode). Review source sequence, access and inventory bounds."}
        $accepted+=($reply.Content|ConvertFrom-Json).itemCount
    }
    Write-Output "Discovery complete. $accepted observations accepted in service $Service."
}finally{$token=$null}
