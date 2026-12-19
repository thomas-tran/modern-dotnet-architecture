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
        # Optional: "language" picks the fenced block kind (default csharp); "dedent" removes each excerpt's common
        # indentation, for code printed from inside a method or a raw SQL string.
        $language = if ($entry.PSObject.Properties['language']) { $entry.language } else { 'csharp' }
        $dedent = $entry.PSObject.Properties['dedent'] -and $entry.dedent
        $blocks = [regex]::Matches($chapter, ('(?ms)^§§§' + $language + '\r?\n(.*?)^§§§\s*$').Replace('§',[char]96))
        $source = [IO.File]::ReadAllText((Join-Path $repo $entry.source)).Replace("`r`n", "`n").TrimEnd()
        if ($entry.PSObject.Properties['ranges']) {
            $lines = $source.Split("`n")
            for ($index = 0; $index -lt $entry.ranges.Count; $index++) {
                $first, $last = $entry.ranges[$index]
                if ($first -lt 1 -or $last -lt $first -or $last -gt $lines.Count) {
                    throw "Invalid excerpt range in $($entry.source)"
                }
                $excerpt = @($lines[($first - 1)..($last - 1)])
                if ($dedent) {
                    $indent = ($excerpt | Where-Object { $_.Trim() } |
                        ForEach-Object { $_.Length - $_.TrimStart().Length } | Measure-Object -Minimum).Minimum
                    $excerpt = @($excerpt | ForEach-Object { if ($_.Trim()) { $_.Substring($indent) } else { '' } })
                }
                $expected = $excerpt -join "`n"
                $actual = $blocks[$entry.block + $index].Groups[1].Value.TrimEnd()
                if ($actual -cne $expected) { throw "Printed excerpt drift in $($entry.chapter), excerpt $($index + 1)" }
            }
        }
        elseif ($blocks[$entry.block].Groups[1].Value.TrimEnd() -cne $source) {
            throw "Printed source drift in $($entry.chapter)"
        }
    }
    Write-Host "Printed listings and excerpts match all $($manifest.Count) mapped lesson sources."
    dotnet run --no-build -c Release --project src/ServiceMind.Lessons -- verify
    if ($LASTEXITCODE -ne 0) { throw '.NET mechanism verification failed.' }

    # Standalone C# exercises need an isolated directory, outside the lessons project.
    $exercise = Join-Path $repo ('artifacts/reader-verification/' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $exercise | Out-Null
    Copy-Item -LiteralPath NuGet.Config -Destination $exercise
    # Each entry is a chapter number and the index of its standalone C# block.
    $standalone = @(
        @('01', 0), @('01', 1), @('03', 0), @('06', 0), @('07', 0), @('10', 0), @('16', 0), @('19', 0), @('21', 0), @('22', 0),
        @('23', 1), @('27', 0), @('30', 0), @('34', 0), @('35', 0), @('36', 0), @('37', 0), @('38', 0))
    foreach ($listing in $standalone) {
        $number, $index = $listing
        $chapter = Get-ChildItem book/chapters -Filter "$number-*.md"
        $text = [IO.File]::ReadAllText($chapter.FullName)
        $blocks = [regex]::Matches($text, '(?ms)^§§§csharp\r?\n(.*?)^§§§\s*$'.Replace('§',[char]96))
        $file = Join-Path $exercise "Chapter$number-$index.cs"
        [IO.File]::WriteAllText($file, $blocks[$index].Groups[1].Value)
        dotnet run --file $file
        if ($LASTEXITCODE -ne 0) { throw "Standalone C# chapter $number block $index failed." }
    }
    $intake = Get-ChildItem book/chapters -Filter '17-*.md'
    $jsonBlocks = [regex]::Matches([IO.File]::ReadAllText($intake.FullName),
        '(?ms)^§§§json\r?\n(.*?)^§§§\s*$'.Replace('§',[char]96))
    if ($jsonBlocks.Count -ne 1) { throw 'Review the Chapter 17 authored fixture handoff.' }
    $candidate = Join-Path $exercise 'candidate.json'
    [IO.File]::WriteAllText($candidate, $jsonBlocks[0].Groups[1].Value)
    $validation = dotnet run --no-build -c Release --project src/ServiceMind.Lessons -- candidate $candidate
    if ($LASTEXITCODE -ne 0 -or $validation[-1] -cne 'Saved sprint-end candidate: clarify') {
        throw 'Chapter 17 saved-candidate handoff failed.'
    }
    Write-Host 'The authored Chapter 17 fixture reaches its validator and requests clarification.'
    if ($Binary.Count -gt 0) { & (Join-Path $PSScriptRoot 'Test-Eligibility.ps1') -Binary $Binary }
    Write-Host 'Companion verification passed.'
}
finally { Pop-Location }
