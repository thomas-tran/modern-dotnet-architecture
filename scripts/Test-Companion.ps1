#requires -Version 7.0
[CmdletBinding()]
param([string[]]$Binary = @())
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = Split-Path $PSScriptRoot -Parent
Push-Location $repo
try {
    dotnet build src/ServiceMind.Lessons -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Lesson build failed.' }
    $manifest = Get-Content -Raw book/lesson-sources.json | ConvertFrom-Json
    foreach ($entry in $manifest) {
        $chapter = [IO.File]::ReadAllText((Join-Path $repo $entry.chapter)).Replace("`r`n", "`n")
        $blocks = [regex]::Matches($chapter, '(?ms)^§§§csharp\r?\n(.*?)^§§§\s*$'.Replace('§',[char]96))
        $source = [IO.File]::ReadAllText((Join-Path $repo $entry.source)).Replace("`r`n", "`n").TrimEnd()
        if ($entry.PSObject.Properties['ranges']) {
            $lines = $source.Split("`n")
            for ($index = 0; $index -lt $entry.ranges.Count; $index++) {
                $first, $last = $entry.ranges[$index]
                if ($first -lt 1 -or $last -lt $first -or $last -gt $lines.Count) {
                    throw "Invalid excerpt range in $($entry.source)"
                }
                $expected = $lines[($first - 1)..($last - 1)] -join "`n"
                $actual = $blocks[$entry.block + $index].Groups[1].Value.TrimEnd()
                if ($actual -cne $expected) { throw "Printed excerpt drift in $($entry.chapter), excerpt $($index + 1)" }
            }
        }
        elseif ($blocks[$entry.block].Groups[1].Value.TrimEnd() -cne $source) {
            throw "Printed source drift in $($entry.chapter)"
        }
    }
    Write-Host "Printed C# listings and excerpts match all $($manifest.Count) mapped lesson sources."
    dotnet run --no-build -c Release --project src/ServiceMind.Lessons -- verify
    if ($LASTEXITCODE -ne 0) { throw '.NET mechanism verification failed.' }

    # Standalone C# exercises need an isolated directory, outside the lessons project.
    $exercise = Join-Path $repo ('artifacts/reader-verification/' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $exercise | Out-Null
    Copy-Item -LiteralPath NuGet.Config -Destination $exercise
    foreach ($number in '01','02','04','07','08','11','18','23','26','29','32','36','37','38','39','40') {
        $chapter = Get-ChildItem book/chapters -Filter "$number-*.md"
        $text = [IO.File]::ReadAllText($chapter.FullName)
        $blocks = [regex]::Matches($text, '(?ms)^§§§csharp\r?\n(.*?)^§§§\s*$'.Replace('§',[char]96))
        $file = Join-Path $exercise "Chapter$number.cs"
        [IO.File]::WriteAllText($file, $blocks[0].Groups[1].Value)
        dotnet run --file $file
        if ($LASTEXITCODE -ne 0) { throw "Standalone C# chapter $number failed." }
    }
    $intake = Get-ChildItem book/chapters -Filter '19-*.md'
    $jsonBlocks = [regex]::Matches([IO.File]::ReadAllText($intake.FullName),
        '(?ms)^§§§json\r?\n(.*?)^§§§\s*$'.Replace('§',[char]96))
    if ($jsonBlocks.Count -ne 1) { throw 'Review the Chapter 19 authored fixture handoff.' }
    $candidate = Join-Path $exercise 'candidate.json'
    [IO.File]::WriteAllText($candidate, $jsonBlocks[0].Groups[1].Value)
    $validation = dotnet run --no-build -c Release --project src/ServiceMind.Lessons -- candidate $candidate
    if ($LASTEXITCODE -ne 0 -or $validation[-1] -cne 'Saved sprint-end candidate: clarify') {
        throw 'Chapter 19 to 20 saved-candidate handoff failed.'
    }
    Write-Host 'The authored Chapter 19 fixture reaches Chapter 20 and requests clarification.'
    if ($Binary.Count -gt 0) { & (Join-Path $PSScriptRoot 'Test-Eligibility.ps1') -Binary $Binary }
    Write-Host 'Companion verification passed.'
}
finally { Pop-Location }
