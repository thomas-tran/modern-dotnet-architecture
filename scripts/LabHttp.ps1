# Shared loopback process handling for verification and startup measurements.
Set-StrictMode -Version Latest

function Start-LabHost {
    param([Parameter(Mandatory)][string]$Binary, [int]$TimeoutSeconds = 15,
        [string[]]$HostArguments = @())
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = (Resolve-Path -LiteralPath $Binary).Path
    $info.ArgumentList.Add('--urls')
    $info.ArgumentList.Add('http://127.0.0.1:0')
    foreach ($argument in $HostArguments) { $info.ArgumentList.Add($argument) }
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $info
    $lines = [Collections.Generic.List[string]]::new()
    $started = $false
    try {
        if (-not $process.Start()) { throw 'Host process did not start.' }
        $started = $true
        $stderr = $process.StandardError.ReadToEndAsync()
        $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
        while ([DateTime]::UtcNow -lt $deadline) {
            $read = $process.StandardOutput.ReadLineAsync()
            while (-not $read.IsCompleted -and [DateTime]::UtcNow -lt $deadline) {
                Start-Sleep -Milliseconds 10
            }
            if (-not $read.IsCompleted) { break }
            $line = $read.GetAwaiter().GetResult()
            if ($null -eq $line) { break }
            $lines.Add($line)
            if ($line -match 'Now listening on:\s+(http://127\.0\.0\.1:\d+)') {
                return [pscustomobject]@{ Process = $process; Address = $Matches[1] }
            }
        }
        if ($stderr.IsCompletedSuccessfully -and $stderr.Result) { $lines.Add($stderr.Result) }
        throw "Host did not announce loopback readiness. $($lines -join [Environment]::NewLine)"
    }
    catch {
        # A process that never started has no state to query; keep the original start error.
        if ($started -and -not $process.HasExited) { $process.Kill($true); $process.WaitForExit() }
        $process.Dispose()
        throw
    }
}

function Stop-LabHost {
    param([Parameter(Mandatory)]$HostRun)
    if (-not $HostRun.Process.HasExited) { $HostRun.Process.Kill($true) }
    $HostRun.Process.WaitForExit()
    $HostRun.Process.Dispose()
}

function New-LabHttpClient {
    $handler = [Net.Http.HttpClientHandler]::new()
    $handler.UseProxy = $false
    $client = [Net.Http.HttpClient]::new($handler)
    $client.Timeout = [TimeSpan]::FromSeconds(5)
    return $client
}

function Invoke-LabDecision {
    param([Parameter(Mandatory)][Net.Http.HttpClient]$Client,
        [Parameter(Mandatory)][string]$Address, [Parameter(Mandatory)][string]$Json)
    $content = [Net.Http.StringContent]::new($Json, [Text.Encoding]::UTF8, 'application/json')
    $reply = $null
    try {
        $reply = $Client.PostAsync("$Address/lab/eligibility", $content).GetAwaiter().GetResult()
        $text = $reply.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        return [pscustomobject]@{ Code = [int]$reply.StatusCode; Body = ($text | ConvertFrom-Json) }
    }
    finally {
        if ($null -ne $reply) { $reply.Dispose() }
        $content.Dispose()
    }
}
