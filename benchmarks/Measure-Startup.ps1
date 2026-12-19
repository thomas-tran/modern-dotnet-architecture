#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Jit,
    [Parameter(Mandatory)][string]$Aot,
    [ValidateRange(1, 10000)][int]$Pairs = 12,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
. (Join-Path $repo 'scripts/LabHttp.ps1')
$builds = [ordered]@{ jit = (Resolve-Path -LiteralPath $Jit).Path; aot = (Resolve-Path -LiteralPath $Aot).Path }
if ($builds.jit -eq $builds.aot) { throw 'Supply distinct published executables.' }

function Invoke-RepositoryCommand([string]$Command, [string[]]$Arguments) {
    # Runs in the repository root, so global.json selects the SDK. Returns null when the tool is missing or fails.
    Push-Location $repo
    try {
        $text = & $Command @Arguments 2>$null
        if ($LASTEXITCODE -ne 0) { return $null }
        return , [string[]]@($text | Where-Object { $_ })
    }
    catch [Management.Automation.CommandNotFoundException] { return $null }
    finally { Pop-Location }
}

function Get-PublishedVersion([string]$Executable) {
    # A self-contained JIT publication lists its runtime pack and packages in a .deps.json file beside the executable.
    # A Native AOT publication has none, so both values stay null for it.
    $versions = [ordered]@{ runtime = $null; sinew = $null }
    $deps = [IO.Path]::ChangeExtension($Executable, '.deps.json')
    if (Test-Path -LiteralPath $deps) {
        foreach ($library in (Get-Content -Raw -LiteralPath $deps | ConvertFrom-Json -AsHashtable).libraries.Keys) {
            if ($library -match '^runtimepack\.Microsoft\.NETCore\.App\.Runtime\.[^/]+/(.+)$') { $versions.runtime = $Matches[1] }
            elseif ($library -match '^Sinew/(.+)$') { $versions.sinew = $Matches[1] }
        }
    }
    return $versions
}

# Everything that describes the run is read before timing starts, so a failed sample cannot lose it.
$executables = [ordered]@{}
foreach ($build in $builds.Keys) {
    $published = Get-PublishedVersion $builds[$build]
    $executables[$build] = [ordered]@{
        file = [IO.Path]::GetFileName($builds[$build])
        sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $builds[$build]).Hash.ToLowerInvariant()
        runtime = $published.runtime
        sinew = $published.sinew
    }
}
$inputs = @('benchmarks/Measure-Startup.ps1', 'scripts/LabHttp.ps1', 'src/ServiceMind.Eligibility',
    'Directory.Build.props', 'Directory.Packages.props', 'global.json')
$revision = Invoke-RepositoryCommand git @('rev-parse', 'HEAD')
$changes = Invoke-RepositoryCommand git (@('status', '--porcelain', '--') + $inputs)
$sdk = Invoke-RepositoryCommand dotnet @('--version')

$json = @{ actor = 'manager'; ticket = 'Development database for 7 days' } | ConvertTo-Json -Compress
$samples = [Collections.Generic.List[object]]::new()
$expected = $null
$failure = $null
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
            catch {
                $clock.Stop()
                $failure = [ordered]@{
                    pair = $pair; build = $build; elapsedMs = [math]::Round($clock.Elapsed.TotalMilliseconds, 3)
                    message = $_.Exception.Message
                }
                throw
            }
            finally { if ($null -ne $run) { Stop-LabHost $run } }
        }
    }
}
finally {
    $client.Dispose()
    # The record is written whether or not every pair succeeded, so the observations before a failure survive.
    $complete = $null -eq $failure -and $samples.Count -eq 2 * $Pairs
    $record = [ordered]@{
        boundary = 'before process creation to first decoded eligible HTTP response'
        complete = $complete
        failure = $failure
        system = [Runtime.InteropServices.RuntimeInformation]::OSDescription
        architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
        processor = $env:PROCESSOR_IDENTIFIER
        powershell = $PSVersionTable.PSVersion.ToString()
        sdk = if ($sdk) { $sdk[0] } else { $null }
        source = [ordered]@{
            revision = if ($revision) { $revision[0] } else { $null }
            # Null when git is unavailable; empty when every input matches the revision.
            uncommittedInputs = if ($null -ne $changes) { , [string[]]@($changes | ForEach-Object { $_.Trim() }) } else { $null }
        }
        harness = 'benchmarks/Measure-Startup.ps1'
        executables = $executables
        response = if ($null -ne $expected) { $expected | ConvertFrom-Json } else { $null }
        samples = $samples.ToArray()
    }
    $destination = [IO.Path]::GetFullPath($Output)
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
    [IO.File]::WriteAllText($destination, ($record | ConvertTo-Json -Depth 12) + [Environment]::NewLine)
    if (-not $complete) {
        Write-Warning "Incomplete run: $($samples.Count) of $(2 * $Pairs) starts recorded in $destination."
    }
}
foreach ($build in $builds.Keys) {
    $values = @($samples | Where-Object build -EQ $build | ForEach-Object elapsedMs | Sort-Object)
    $middle = [int][math]::Floor($values.Count / 2)
    $median = if ($values.Count % 2) { $values[$middle] } else { ($values[$middle - 1] + $values[$middle]) / 2 }
    Write-Host ("{0}: {1} starts, median {2:F2} ms, range {3:F2}–{4:F2} ms" -f
        $build, $values.Count, $median, $values[0], $values[-1])
}
