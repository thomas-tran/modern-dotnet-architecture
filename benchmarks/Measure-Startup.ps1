#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Jit,
    [Parameter(Mandatory)][string]$Aot,
    [ValidateRange(1, 10000)][int]$Pairs = 12,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path $PSScriptRoot -Parent) 'scripts/LabHttp.ps1')
$builds = [ordered]@{ jit = (Resolve-Path -LiteralPath $Jit).Path; aot = (Resolve-Path -LiteralPath $Aot).Path }
if ($builds.jit -eq $builds.aot) { throw 'Supply distinct published executables.' }
$json = @{ actor = 'manager'; ticket = 'Development database for 7 days' } | ConvertTo-Json -Compress
$samples = [Collections.Generic.List[object]]::new()
$expected = $null
$client = New-LabHttpClient
try {
    for ($pair = 1; $pair -le $Pairs; $pair++) {
        $order = if ($pair % 2) { @('jit', 'aot') } else { @('aot', 'jit') }
        foreach ($build in $order) {
            $run = $null
            $clock = [Diagnostics.Stopwatch]::StartNew()
            try {
                $run = Start-LabHost -Binary $builds[$build]
                $reply = Invoke-LabDecision $client $run.Address $json
                if ($reply.Code -ne 200 -or $reply.Body.status -cne 'eligible') {
                    throw "Unexpected useful response: $($reply | ConvertTo-Json -Depth 8)"
                }
                $clock.Stop()
                $body = $reply.Body | ConvertTo-Json -Compress -Depth 8
                if ($null -eq $expected) { $expected = $body }
                elseif ($body -cne $expected) { throw "Response differs for $build in pair $pair." }
                $samples.Add([ordered]@{
                    pair = $pair; build = $build; elapsedMs = [math]::Round($clock.Elapsed.TotalMilliseconds, 3)
                })
            }
            finally { if ($null -ne $run) { Stop-LabHost $run } }
        }
    }
}
finally { $client.Dispose() }
$executables = [ordered]@{}
foreach ($build in $builds.Keys) {
    $executables[$build] = [ordered]@{
        file = [IO.Path]::GetFileName($builds[$build])
        sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $builds[$build]).Hash.ToLowerInvariant()
    }
}
$record = [ordered]@{
    boundary = 'before process creation to first decoded eligible HTTP response'
    system = [Runtime.InteropServices.RuntimeInformation]::OSDescription
    architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
    processor = $env:PROCESSOR_IDENTIFIER
    powershell = $PSVersionTable.PSVersion.ToString()
    harness = 'benchmarks/Measure-Startup.ps1'
    executables = $executables
    response = ($expected | ConvertFrom-Json)
    samples = $samples.ToArray()
}
$destination = [IO.Path]::GetFullPath($Output)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
[IO.File]::WriteAllText($destination, ($record | ConvertTo-Json -Depth 12) + [Environment]::NewLine)
foreach ($build in $builds.Keys) {
    $values = @($samples | Where-Object build -EQ $build | ForEach-Object elapsedMs | Sort-Object)
    $middle = [int][math]::Floor($values.Count / 2)
    $median = if ($values.Count % 2) { $values[$middle] } else { ($values[$middle - 1] + $values[$middle]) / 2 }
    Write-Host ("{0}: {1} starts, median {2:F2} ms, range {3:F2}–{4:F2} ms" -f
        $build, $values.Count, $median, $values[0], $values[-1])
}
