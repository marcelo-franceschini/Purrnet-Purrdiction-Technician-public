# Shared evidence checks. No function in this file starts Unity or player processes.
$script:VerificationToolsRoot = $PSScriptRoot

function Assert-VerificationRunner([string]$ProjectPath) {
    $expected = [IO.Path]::GetFullPath((Join-Path $ProjectPath 'Scripts/CI'))
    $actual = [IO.Path]::GetFullPath($script:VerificationToolsRoot)
    if (-not $actual.Equals($expected, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Qualification must run the verification tools from the same candidate checkout as the players.'
    }
}

function Write-VerificationControl([string]$Path, [string]$Text) {
    $target = [IO.Path]::GetFullPath($Path)
    $temporary = Join-Path (Split-Path $target) ('.control-' + [guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [IO.File]::WriteAllText($temporary, $Text, [Text.UTF8Encoding]::new($false))
        for ($attempt = 0; $attempt -lt 40; $attempt++) {
            try {
                # Windows PowerShell 5.1 binds plain $null as an empty string
                # here; File.Replace requires a genuine null backup path.
                if ([IO.File]::Exists($target)) { [IO.File]::Replace($temporary, $target, [NullString]::Value) }
                else { [IO.File]::Move($temporary, $target) }
                return
            } catch [IO.IOException] {
                # The consumer briefly opens without delete sharing. Keep its
                # previous complete command while waiting; never truncate it.
                if ($attempt -eq 39) { throw }
                Start-Sleep -Milliseconds 25
            }
        }
    } finally {
        if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
    }
}

function Assert-VerificationFields($Value, [string[]]$Fields, [string]$Context) {
    if ($null -eq $Value) { throw "Missing $Context." }
    foreach ($field in $Fields) {
        if ($field -notin @($Value.PSObject.Properties.Name) -or $null -eq $Value.$field) {
            throw "Missing field ${Context}.${field}."
        }
    }
}

function Read-VerificationJson([string]$Path, [string[]]$Fields = @()) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing evidence: $Path" }
    $value = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
    Assert-VerificationFields $value $Fields $Path
    return $value
}

function Read-VerificationCsv([string]$Path, [string[]]$Fields) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing journal: $Path" }
    $header = Get-Content -LiteralPath $Path -TotalCount 1 -Encoding UTF8
    if (-not $header) { throw "Missing CSV header: $Path" }
    $columns = @($header.Split(',') | ForEach-Object { $_.Trim().Trim('"') })
    if (@($columns | Select-Object -Unique).Count -ne $columns.Count) { throw "Duplicate CSV columns: $Path" }
    foreach ($field in $Fields) {
        if ($field -notin $columns) { throw "Missing CSV column ${field}: $Path" }
    }
    foreach ($row in @(Import-Csv -LiteralPath $Path -Encoding UTF8)) {
        Assert-VerificationFields $row $Fields $Path
        foreach ($field in $Fields) {
            if ([string]::IsNullOrWhiteSpace([string]$row.$field)) { throw "Empty CSV field ${field}: $Path" }
        }
        $row
    }
}

function Get-VerificationUInt64($Value, [string]$Context) {
    [uint64]$parsed = 0
    if ([string]$Value -notmatch '^[0-9]+$' -or -not [uint64]::TryParse([string]$Value, [ref]$parsed)) {
        throw "Invalid unsigned integer ${Context}: $Value"
    }
    return $parsed
}

function Get-VerificationNumber($Value, [string]$Context) {
    [double]$parsed = 0
    $text = if ($Value -is [IFormattable]) {
        $Value.ToString($null, [Globalization.CultureInfo]::InvariantCulture)
    } else { [string]$Value }
    if (-not [double]::TryParse($text, [Globalization.NumberStyles]::Float,
        [Globalization.CultureInfo]::InvariantCulture, [ref]$parsed) -or
        [double]::IsNaN($parsed) -or [double]::IsInfinity($parsed)) {
        throw "Invalid finite number ${Context}: $Value"
    }
    return $parsed
}

function Get-VerificationCommandKey($Value) {
    Assert-VerificationFields $Value @('actor', 'life', 'sequence') 'command identity'
    $actor = Get-VerificationUInt64 $Value.actor 'actor'
    $life = Get-VerificationUInt64 $Value.life 'life'
    $sequence = Get-VerificationUInt64 $Value.sequence 'sequence'
    if ($actor -gt [uint32]::MaxValue -or $life -gt [uint32]::MaxValue -or $sequence -gt [uint32]::MaxValue) {
        throw 'Command identity exceeds its uint wire representation.'
    }
    return "$actor|$life|$sequence"
}

function Get-VerificationPercentile($Values, [double]$Fraction) {
    $sorted = @($Values | Sort-Object)
    if (-not $sorted.Count) { return $null }
    return $sorted[[math]::Max(0, [math]::Ceiling($sorted.Count * $Fraction) - 1)]
}

function Get-VerificationSourceDigest([string]$ProjectPath) {
    $root = (Resolve-Path -LiteralPath $ProjectPath).Path
    $paths = [Collections.Generic.List[string]]::new()
    foreach ($folder in @('Assets', 'Scripts', 'ProjectSettings', 'Packages/dev.purrnet.purrdiction')) {
        foreach ($file in [IO.Directory]::GetFiles((Join-Path $root $folder), '*', [IO.SearchOption]::AllDirectories)) {
            $paths.Add($file.Substring($root.Length + 1).Replace('\', '/'))
        }
    }
    $paths.Add('Packages/manifest.json'); $paths.Add('Packages/packages-lock.json')
    $paths.Sort([StringComparer]::Ordinal)
    $stream = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new($stream, [Text.Encoding]::UTF8, $true)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $writer.Write('all-assets+scripts+project-settings+embedded-sdk-v4')
        foreach ($path in $paths) {
            $bytes = [IO.File]::ReadAllBytes((Join-Path $root $path))
            $writer.Write($path); $writer.Write([int]$bytes.Length); $writer.Write($bytes)
        }
        $writer.Flush()
        return [BitConverter]::ToString($sha.ComputeHash($stream.ToArray())).Replace('-', '').ToLowerInvariant()
    } finally { $sha.Dispose(); $writer.Dispose(); $stream.Dispose() }
}

function Stop-VerificationPeer($Process, [string]$QuitFile, [int]$TimeoutMilliseconds = 8000) {
    try {
        if (-not $Process.HasExited) {
            [IO.File]::WriteAllText($QuitFile, '')
            if (-not $Process.WaitForExit($TimeoutMilliseconds)) {
                Stop-Process -Id $Process.Id -Force -ErrorAction Stop
                [void]$Process.WaitForExit(2000)
                return "Peer $($Process.Id) required forced termination."
            }
        }
        if ($Process.ExitCode -ne 0) { return "Peer $($Process.Id) exited with code $($Process.ExitCode)." }
    } catch { return "Peer cleanup failed: $($_.Exception.Message)" }
}

function Get-VerificationRuntimeError([string]$ReportRoot) {
    $files = @(Get-ChildItem -LiteralPath $ReportRoot -Filter '*.error.txt' -File)
    if ($files.Count) { return ('Runtime error evidence: ' + ($files.Name -join ', ')) }
}

function Assert-VerificationArtifact([string]$ProjectPath, [string]$Directory, [string]$Kind,
    [bool]$Smoke, [string]$ExpectedDigest = '') {
    $manifest = Read-VerificationJson (Join-Path $Directory 'build-manifest.json') @(
        'status', 'kind', 'release', 'configuration', 'sourceDigest', 'smokeHooks', 'diagnosticHooks',
        'schemaVersion', 'runId', 'sourceCommit', 'files', 'unity', 'provenanceScope'
    )
    if ($manifest.schemaVersion -ne 2 -or $manifest.status -ne 'completed' -or $manifest.kind -ne $Kind -or
        $manifest.smokeHooks -isnot [bool] -or $manifest.smokeHooks -ne $Smoke -or
        $manifest.diagnosticHooks -isnot [bool] -or $manifest.diagnosticHooks -ne $Smoke -or
        $manifest.sourceDigest -notmatch '^[0-9a-f]{64}$' -or $manifest.configuration -notmatch '^[0-9a-f]{64}$' -or
        $manifest.runId -notmatch '^[0-9a-f]{32}$' -or $manifest.sourceCommit -notmatch '^[0-9a-f]{40}$' -or
        $manifest.provenanceScope -ne 'all-assets+scripts+project-settings+embedded-sdk-v4') {
        throw "Invalid/incomplete artifact manifest: $Directory"
    }
    if (-not $ExpectedDigest) { $ExpectedDigest = Get-VerificationSourceDigest $ProjectPath }
    if ($manifest.sourceDigest -ne $ExpectedDigest) { throw "Artifact does not match current source: $Directory" }
    $versionLine = Select-String -LiteralPath (Join-Path $ProjectPath 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (.+)$'
    if (-not $versionLine -or $manifest.unity -ne $versionLine.Matches[0].Groups[1].Value.Trim()) {
        throw "Artifact Editor version mismatch: $Directory"
    }
    $root = [IO.Path]::GetFullPath($Directory).TrimEnd('\', '/')
    $seen = @{}
    foreach ($record in @($manifest.files)) {
        Assert-VerificationFields $record @('path', 'bytes', 'sha256') 'artifact file'
        if ($record.path -notmatch '^[^\\:]+$' -or $record.path.StartsWith('/') -or
            $record.path -match '(^|/)\.\.?(/|$)' -or $record.sha256 -notmatch '^[0-9a-f]{64}$') {
            throw 'Unsafe or malformed artifact file record.'
        }
        $path = [IO.Path]::GetFullPath((Join-Path $root $record.path))
        if (-not $path.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
            $seen.ContainsKey($record.path) -or -not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "Missing/duplicate/outside artifact file: $($record.path)"
        }
        $seen[$record.path] = $true
        if ((Get-Item -LiteralPath $path).Length -ne (Get-VerificationUInt64 $record.bytes 'artifact bytes') -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $record.sha256) {
            throw "Artifact file identity mismatch: $($record.path)"
        }
    }
    foreach ($required in @('CapsuleLab.exe', 'CapsuleLab_Data/Managed/CapsuleGame.Runtime.dll', 'CapsuleLab_Data/Managed/PurrNet.Prediction.dll')) {
        if (-not $seen.ContainsKey($required)) { throw "Artifact inventory missing $required" }
    }
    $actual = @(Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object {
        $_.FullName -ne (Join-Path $root 'build-manifest.json')
    })
    if ($actual.Count -ne $seen.Count) { throw "Unmanifested artifact files: $Directory" }
    return $manifest
}

function Assert-VerificationPeers([string]$ProjectPath, [string]$BuildRoot) {
    Assert-VerificationRunner $ProjectPath
    $digest = Get-VerificationSourceDigest $ProjectPath
    $client = Assert-VerificationArtifact $ProjectPath (Join-Path $BuildRoot 'client') 'client' $true $digest
    $server = Assert-VerificationArtifact $ProjectPath (Join-Path $BuildRoot 'server') 'server' $true $digest
    if ($client.configuration -ne $server.configuration -or $client.release -ne $server.release -or $client.runId -ne $server.runId) {
        throw 'Endpoints must belong to the same completed build run and configuration.'
    }
}

function Assert-VerificationJUnit([string]$Path, [datetime]$NotBefore) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf) -or (Get-Item -LiteralPath $Path).LastWriteTimeUtc -lt $NotBefore) {
        throw "Missing/stale regression report: $Path"
    }
    [xml]$report = Get-Content -LiteralPath $Path -Raw -Encoding UTF8
    if ($report.DocumentElement.PSBase.Name -ne 'testsuite' -or -not $report.DocumentElement.HasAttribute('tests') -or
        -not $report.DocumentElement.HasAttribute('failures')) { throw "Invalid JUnit schema: $Path" }
    $tests = Get-VerificationUInt64 $report.DocumentElement.GetAttribute('tests') 'JUnit tests'
    $failures = Get-VerificationUInt64 $report.DocumentElement.GetAttribute('failures') 'JUnit failures'
    $cases = @($report.SelectNodes('/testsuite/testcase'))
    if ($tests -lt 1 -or $tests -ne $cases.Count -or $failures -ne 0 -or
        $report.SelectNodes('//failure|//error|//skipped').Count -ne 0) { throw "Failed/incomplete JUnit cases: $Path" }
    foreach ($attribute in @('errors', 'skipped', 'disabled')) {
        if ($report.DocumentElement.HasAttribute($attribute) -and
            (Get-VerificationUInt64 $report.DocumentElement.GetAttribute($attribute) "JUnit $attribute") -ne 0) {
            throw "JUnit $attribute is not zero: $Path"
        }
    }
    if (@($cases | Where-Object { -not $_.GetAttribute('name') }).Count) { throw "Unnamed JUnit cases: $Path" }
    return [pscustomobject]@{ suite = $report.DocumentElement.GetAttribute('name'); tests = $tests; passed = $true; report = $Path }
}
