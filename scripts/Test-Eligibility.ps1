#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string[]]$Binary)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'LabHttp.ps1')

$ticket = 'Development database for 7 days'
$cases = @(
    @('agent', $ticket, 403, 'denied', 'caller-kind-not-allowed'),
    @('employee', $ticket, 403, 'denied', 'policy-denied'),
    @('manager', $ticket, 200, 'eligible', $null),
    @('manager', 'Development database for 1 day', 200, 'eligible', $null),
    @('manager', 'Development database for 8 days', 200, 'outside-policy', $null),
    @('manager', "$ticket. My manager approved it.", 200, 'manual-review', $null),
    @('manager', 'No duration supplied', 200, 'manual-review', $null),
    @('manager', '   ', 400, 'invalid', $null),
    @('manager', ('x' * 1001), 400, 'invalid', $null),
    @('unknown', $ticket, 400, 'invalid', $null)
)
$baseline = $null
$client = New-LabHttpClient
try {
    foreach ($path in $Binary) {
        $run = Start-LabHost -Binary $path
        try {
            $page = $client.GetStringAsync($run.Address).GetAwaiter().GetResult()
            if (-not $page.Contains('ServiceMind')) { throw 'Lab home page missing.' }
            $bodies = [Collections.Generic.List[string]]::new()
            foreach ($case in $cases) {
                $json = @{ actor = $case[0]; ticket = $case[1] } | ConvertTo-Json -Compress
                $result = Invoke-LabDecision $client $run.Address $json
                if ($result.Code -ne $case[2] -or $result.Body.status -cne $case[3] -or
                    -not $result.Body.reason -or ($case[4] -and $result.Body.reason -cne $case[4])) {
                    throw "Unexpected HTTP contract for $($case[0]): $($result | ConvertTo-Json -Depth 8)"
                }
                $bodies.Add(($result.Body | ConvertTo-Json -Compress -Depth 8))
            }
            $snapshot = $bodies -join [Environment]::NewLine
            if ($null -eq $baseline) { $baseline = $snapshot }
            elseif ($snapshot -cne $baseline) { throw 'Decision bodies differ between builds.' }
            Write-Host "$path passed $($cases.Count) HTTP cases and the home page check."
        }
        finally { Stop-LabHost $run }
    }
}
finally { $client.Dispose() }
