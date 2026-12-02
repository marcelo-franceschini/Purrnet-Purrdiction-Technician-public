# Shared evidence and cross-platform process helpers.
$script:VerificationToolsRoot = $PSScriptRoot

function Test-IsWindowsHost {
    return [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
}

function Test-IsLinuxHost {
    return (-not (Test-IsWindowsHost)) -and ($IsLinux -or [IO.File]::Exists('/proc/meminfo'))
}

function Resolve-TargetPlatform([string]$Target = '') {
    if ($Target) {
        if ($Target -in @('Windows', 'Linux')) { return $Target }
        throw "Unsupported target platform: $Target"
    }
    if (Test-IsLinuxHost) { return 'Linux' }
    if (Test-IsWindowsHost) { return 'Windows' }
    throw "Unsupported host platform $([Environment]::OSVersion.Platform); specify -Target Windows or -Target Linux."
}

function Get-ProjectReleaseVersion([string]$ProjectPath) {
    $contractPath = Join-Path $ProjectPath 'Assets/Game/Runtime/ControllerContract.cs'
    if (-not (Test-Path -LiteralPath $contractPath -PathType Leaf)) {
        throw "Missing ControllerContract.cs at $contractPath"
    }
    $match = Select-String -LiteralPath $contractPath -Pattern 'public const string Release = "([^"]+)"'
    if (-not $match) { throw 'Cannot parse ControllerContract.Release.' }
    return $match.Matches[0].Groups[1].Value.Trim()
}

function Get-VerificationBuildRoot([string]$ProjectPath, [string]$Release, [string]$Variant, [string]$Target = '') {
    $resolvedTarget = Resolve-TargetPlatform $Target
    if (-not $Release) { $Release = Get-ProjectReleaseVersion $ProjectPath }
    if ($resolvedTarget -eq 'Linux') {
        return Join-Path $ProjectPath "Build/Linux/V$Release/$Variant"
    }
    return Join-Path $ProjectPath "Build/V$Release/$Variant"
}

function Get-VerificationExecutableName([string]$Target = '') {
    $resolvedTarget = Resolve-TargetPlatform $Target
    if ($resolvedTarget -eq 'Linux') { return 'CapsuleLab.x86_64' }
    return 'CapsuleLab.exe'
}

function Format-PeerArgument([string]$Value) {
    if ($Value.Contains('"')) { throw 'Invalid argument quote' }
    if (Test-IsWindowsHost) { return '"' + $Value + '"' }
    return $Value
}

function Start-VerificationPeer([string]$FilePath, [string[]]$ArgumentList, [string]$WorkingDirectory, [switch]$Headless) {
    if (Test-IsWindowsHost) {
        return Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -WorkingDirectory $WorkingDirectory -WindowStyle Hidden -PassThru
    }
    $psi = [Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = $FilePath
    $psi.WorkingDirectory = $WorkingDirectory
    $psi.UseShellExecute = $false
    foreach ($arg in $ArgumentList) {
        [void]$psi.ArgumentList.Add($arg)
    }
    if ($Headless) {
        [void]$psi.Environment.Remove('DISPLAY')
        [void]$psi.Environment.Remove('WAYLAND_DISPLAY')
    }
    $process = [Diagnostics.Process]::Start($psi)
    if (-not $process) { throw "Failed to start peer process: $FilePath" }
    return $process
}

function Get-VerificationFreeUdpPort {
    $reservation = [Net.Sockets.UdpClient]::new([Net.IPEndPoint]::new([Net.IPAddress]::Loopback, 0))
    try { return ([Net.IPEndPoint]$reservation.Client.LocalEndPoint).Port }
    finally { $reservation.Dispose() }
}

if (Test-IsWindowsHost -and -not ('LoadMachineMemory' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class LoadMachineMemory {
    [StructLayout(LayoutKind.Sequential)] public class Status {
        public uint length = 64, load;
        public ulong totalPhys, availablePhys, totalPage, availablePage, totalVirtual, availableVirtual, extended;
    }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(Status status);
    public static Status Read() {
        var status = new Status();
        if (!GlobalMemoryStatusEx(status)) throw new InvalidOperationException("GlobalMemoryStatusEx failed");
        return status;
    }
    [StructLayout(LayoutKind.Sequential)] struct CpuTime {
        public uint low, high;
        public ulong Ticks { get { return ((ulong)high << 32) | low; } }
    }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemTimes(out CpuTime idle, out CpuTime kernel, out CpuTime user);
    static ulong priorIdle, priorKernel, priorUser;
    static bool hasCpuSample;
    public static double MachineCpuPercent() {
        CpuTime idle, kernel, user;
        if (!GetSystemTimes(out idle, out kernel, out user)) throw new InvalidOperationException("GetSystemTimes failed");
        double load = 0;
        if (hasCpuSample) {
            ulong total = (kernel.Ticks - priorKernel) + (user.Ticks - priorUser);
            ulong unused = idle.Ticks - priorIdle;
            if (total > 0) load = 100.0 * (total - unused) / total;
        }
        priorIdle = idle.Ticks; priorKernel = kernel.Ticks; priorUser = user.Ticks; hasCpuSample = true;
        return load;
    }
}
'@
}

$script:PriorLinuxCpuTotal = [uint64]0
$script:PriorLinuxCpuIdle = [uint64]0
$script:HasLinuxCpuSample = $false

function Get-VerificationMachineMemory {
    if (Test-IsWindowsHost) {
        $status = [LoadMachineMemory]::Read()
        return [pscustomobject]@{ totalPhys = [uint64]$status.totalPhys; availablePhys = [uint64]$status.availablePhys }
    }
    $memTotal = [uint64]0
    $memAvailable = [uint64]0
    foreach ($line in [IO.File]::ReadLines('/proc/meminfo')) {
        if ($line -match '^MemTotal:\s+(\d+)\s+kB') { $memTotal = [uint64]$Matches[1] * 1024 }
        elseif ($line -match '^MemAvailable:\s+(\d+)\s+kB') { $memAvailable = [uint64]$Matches[1] * 1024 }
        if ($memTotal -gt 0 -and $memAvailable -gt 0) { break }
    }
    if ($memTotal -eq 0 -or $memAvailable -eq 0) { throw 'Cannot read MemTotal/MemAvailable from /proc/meminfo.' }
    return [pscustomobject]@{ totalPhys = $memTotal; availablePhys = $memAvailable }
}

function Get-VerificationMachineCpuPercent {
    if (Test-IsWindowsHost) {
        return [LoadMachineMemory]::MachineCpuPercent()
    }
    $firstLine = [IO.File]::ReadLines('/proc/stat') | Select-Object -First 1
    if (-not $firstLine -or $firstLine -notmatch '^cpu\s+(.+)$') { throw 'Cannot read cpu line from /proc/stat.' }
    $parts = @($Matches[1].Trim() -split '\s+' | ForEach-Object { [uint64]$_ })
    if ($parts.Count -lt 5) { throw 'Unexpected /proc/stat cpu field count.' }
    $total = [uint64]0
    foreach ($value in $parts) { $total += $value }
    $idle = $parts[3] + $parts[4]
    $load = 0.0
    if ($script:HasLinuxCpuSample) {
        $dt = $total - $script:PriorLinuxCpuTotal
        $di = $idle - $script:PriorLinuxCpuIdle
        if ($dt -gt 0) { $load = 100.0 * ($dt - $di) / $dt }
    }
    $script:PriorLinuxCpuTotal = $total
    $script:PriorLinuxCpuIdle = $idle
    $script:HasLinuxCpuSample = $true
    return $load
}

function Assert-VerificationRunner([string]$ProjectPath) {
    $expected = [IO.Path]::GetFullPath((Join-Path $ProjectPath 'Scripts/CI')).TrimEnd('\', '/')
    $actual = [IO.Path]::GetFullPath($script:VerificationToolsRoot).TrimEnd('\', '/')
    $comparison = if (Test-IsWindowsHost) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    if (-not $actual.Equals($expected, $comparison)) {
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
                if ([IO.File]::Exists($target)) { [IO.File]::Replace($temporary, $target, [NullString]::Value) }
                else { [IO.File]::Move($temporary, $target) }
                return
            } catch [IO.IOException] {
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
    return $sorted[[math]::Max(0, [math]::Ceiling($Fraction * $sorted.Count) - 1)]
}

function Test-VerificationSourceFile([string]$RelativePath) {
    if ($RelativePath -match '/__pycache__/' -or
        $RelativePath.EndsWith('.pyc', [StringComparison]::OrdinalIgnoreCase) -or
        $RelativePath.EndsWith('.pyo', [StringComparison]::OrdinalIgnoreCase)) {
        return $false
    }
    $name = [IO.Path]::GetFileName($RelativePath)
    return (-not $name.Equals('.DS_Store', [StringComparison]::Ordinal)) -and
           (-not $name.Equals('Thumbs.db', [StringComparison]::OrdinalIgnoreCase))
}

function Get-VerificationSourceDigest([string]$ProjectPath) {
    $root = [IO.Path]::GetFullPath($ProjectPath).TrimEnd('\', '/')
    $prefixLen = $root.Length + 1
    $paths = [Collections.Generic.List[string]]::new()
    foreach ($folder in @('Assets', 'Scripts', 'ProjectSettings', 'Packages/dev.purrnet.purrdiction')) {
        $folderPath = Join-Path $root $folder
        if (-not (Test-Path -LiteralPath $folderPath)) { continue }
        foreach ($file in [IO.Directory]::GetFiles($folderPath, '*', [IO.SearchOption]::AllDirectories)) {
            $rel = $file.Substring($prefixLen).Replace('\', '/')
            if (Test-VerificationSourceFile $rel) { $paths.Add($rel) }
        }
    }
    $paths.Add('Packages/manifest.json')
    $paths.Add('Packages/packages-lock.json')
    $paths.Sort([StringComparer]::Ordinal)
    $stream = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new($stream, [Text.Encoding]::UTF8, $true)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $writer.Write('all-assets+scripts+project-settings+embedded-sdk-v4')
        foreach ($path in $paths) {
            $bytes = [IO.File]::ReadAllBytes((Join-Path $root $path))
            $writer.Write($path)
            $writer.Write([int]$bytes.Length)
            $writer.Write($bytes)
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

function Assert-VerificationArtifact(
    [string]$ProjectPath,
    [string]$Directory,
    [string]$Kind,
    [bool]$Smoke,
    [string]$ExpectedDigest = '',
    [string]$Target = ''
) {
    $resolvedTarget = Resolve-TargetPlatform $Target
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
    if (($manifest.PSObject.Properties.Name -contains 'target') -and $manifest.target -and
        ($manifest.target -ne $resolvedTarget.ToLowerInvariant())) {
        throw "Artifact target mismatch ($($manifest.target) vs $resolvedTarget): $Directory"
    }
    if (-not $ExpectedDigest) { $ExpectedDigest = Get-VerificationSourceDigest $ProjectPath }
    if ($manifest.sourceDigest -ne $ExpectedDigest) { throw "Artifact does not match current source: $Directory" }
    $versionLine = Select-String -LiteralPath (Join-Path $ProjectPath 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (.+)$'
    if (-not $versionLine -or $manifest.unity -ne $versionLine.Matches[0].Groups[1].Value.Trim()) {
        throw "Artifact Editor version mismatch: $Directory"
    }
    $root = [IO.Path]::GetFullPath($Directory).TrimEnd('\', '/')
    $comparison = if (Test-IsWindowsHost) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    $seen = @{}
    foreach ($record in @($manifest.files)) {
        Assert-VerificationFields $record @('path', 'bytes', 'sha256') 'artifact file'
        if ($record.path -notmatch '^[^\\:]+$' -or $record.path.StartsWith('/') -or
            $record.path -match '(^|/)\.\.?(/|$)' -or $record.sha256 -notmatch '^[0-9a-f]{64}$') {
            throw 'Unsafe or malformed artifact file record.'
        }
        $path = [IO.Path]::GetFullPath((Join-Path $root $record.path))
        if (-not $path.StartsWith($root + [IO.Path]::DirectorySeparatorChar, $comparison) -or
            $seen.ContainsKey($record.path) -or -not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "Missing/duplicate/outside artifact file: $($record.path)"
        }
        $seen[$record.path] = $true
        if ((Get-Item -LiteralPath $path).Length -ne (Get-VerificationUInt64 $record.bytes 'artifact bytes') -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $record.sha256) {
            throw "Artifact file identity mismatch: $($record.path)"
        }
    }
    $executable = Get-VerificationExecutableName $resolvedTarget
    foreach ($required in @($executable, 'CapsuleLab_Data/Managed/CapsuleGame.Runtime.dll', 'CapsuleLab_Data/Managed/PurrNet.Prediction.dll')) {
        if (-not $seen.ContainsKey($required)) { throw "Artifact inventory missing $required" }
    }
    $manifestPath = Join-Path $root 'build-manifest.json'
    $actual = @(Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object { $_.FullName -ne $manifestPath })
    if ($actual.Count -ne $seen.Count) { throw "Unmanifested artifact files: $Directory" }
    return $manifest
}

function Assert-VerificationPeers([string]$ProjectPath, [string]$BuildRoot, [string]$Target = '') {
    $resolvedTarget = Resolve-TargetPlatform $Target
    Assert-VerificationRunner $ProjectPath
    $digest = Get-VerificationSourceDigest $ProjectPath
    $client = Assert-VerificationArtifact $ProjectPath (Join-Path $BuildRoot 'client') 'client' $true $digest $resolvedTarget
    $server = Assert-VerificationArtifact $ProjectPath (Join-Path $BuildRoot 'server') 'server' $true $digest $resolvedTarget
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
    if ($tests -lt 1 -or $failures -ne 0 -or $cases.Count -ne $tests -or
        $report.SelectNodes('/testsuite/testcase/*[self::failure or self::error or self::skipped]').Count -gt 0) {
        throw "JUnit suite failed or incomplete: $Path"
    }
    foreach ($attribute in @('errors', 'skipped', 'disabled')) {
        if ($report.DocumentElement.HasAttribute($attribute) -and
            (Get-VerificationUInt64 $report.DocumentElement.GetAttribute($attribute) "JUnit $attribute") -ne 0) {
            throw "JUnit $attribute is not zero: $Path"
        }
    }
    if (@($cases | Where-Object { -not $_.GetAttribute('name') }).Count) { throw "Unnamed JUnit cases: $Path" }
    return [pscustomobject]@{ suite = $report.DocumentElement.GetAttribute('name'); tests = $tests; passed = $true; report = $Path }
}
