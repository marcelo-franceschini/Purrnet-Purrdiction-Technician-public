# Discovery utility. Reads legacy/source files and writes only inventory reports.
param(
    [string]$ProjectPath = (Join-Path $PSScriptRoot '..\..'),
    [string]$LegacyPath = 'Game/GameFolder',
    [string]$OutputPath = '.verification/knowledge-inventory'
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$legacyRoot = (Resolve-Path -LiteralPath (Join-Path $root $LegacyPath)).Path.TrimEnd('\', '/')
$outputRoot = [IO.Path]::GetFullPath((Join-Path $root $OutputPath)).TrimEnd('\', '/')
$rootPrefix = $root + [IO.Path]::DirectorySeparatorChar
$legacyPrefix = $legacyRoot + [IO.Path]::DirectorySeparatorChar
if (-not $legacyRoot.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The legacy folder must be inside the project.'
}
if (-not $outputRoot.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase) -or
    $outputRoot -eq $legacyRoot -or
    $outputRoot.StartsWith($legacyPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Output must be inside the project and outside the legacy folder.'
}
$outputRelative = $outputRoot.Substring($rootPrefix.Length).Replace('\', '/')
if ($outputRelative -notlike '.verification/*' -and $outputRelative -notlike 'Documentation/Investigation/*') {
    throw 'Use .verification or Documentation/Investigation for inventory output.'
}

$textExtensions = @('.cs', '.md', '.ps1', '.json', '.txt', '.meta', '.asset', '.unity',
    '.prefab', '.asmdef', '.asmref', '.shader', '.hlsl', '.uxml', '.uss', '.xml', '.svg', '.yml', '.yaml')
function Get-Identity([string]$Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $hasher = [Security.Cryptography.SHA256]::Create()
    try {
        $rawHash = [BitConverter]::ToString($hasher.ComputeHash($bytes)).Replace('-', '').ToLowerInvariant()
        $normalizedHash = ''
        if ([IO.Path]::GetExtension($Path).ToLowerInvariant() -in $textExtensions) {
            # Equivalence for discovery only: strip a UTF-8 BOM and normalize CRLF to LF.
            $utf8 = [Text.UTF8Encoding]::new($false, $true)
            try {
                $content = $utf8.GetString($bytes).TrimStart([char]0xfeff).Replace("`r`n", "`n")
                $normalizedHash = [BitConverter]::ToString($hasher.ComputeHash($utf8.GetBytes($content))).Replace('-', '').ToLowerInvariant()
            } catch [Text.DecoderFallbackException] {
                $normalizedHash = ''
            }
        }
        $lfsOid = ''
        if ($bytes.Length -lt 1024) {
            $pointer = [Text.Encoding]::UTF8.GetString($bytes)
            if ($pointer -match '^version https://git-lfs.github.com/spec/v1\r?\noid sha256:([0-9a-f]{64})\r?\nsize [0-9]+\r?\n?$') {
                $lfsOid = $Matches[1]
            }
        }
        [pscustomobject]@{ Bytes = $bytes.Length; SHA256 = $rawHash; TextSHA256 = $normalizedHash; LfsOid = $lfsOid }
    } finally {
        $hasher.Dispose()
    }
}

function Add-HashPath($Index, [string]$Key, [string]$Path) {
    if (-not $Key) { return }
    if (-not $Index.ContainsKey($Key)) { $Index[$Key] = [Collections.Generic.List[string]]::new() }
    $Index[$Key].Add($Path)
}

$exact = @{}
$normalized = @{}
$lfs = @{}
$tracked = @(& git -C $root -c core.quotepath=false ls-files)
if ($LASTEXITCODE -ne 0) { throw 'Cannot read tracked paths.' }
$sourceCommit = (& git -C $root rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot identify the source commit.' }
$missingTracked = [Collections.Generic.List[string]]::new()
$currentCount = 0
foreach ($path in $tracked) {
    if ($path -like 'Documentation/Investigation/*') { continue }
    $full = Join-Path $root $path
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { $missingTracked.Add($path); continue }
    $identity = Get-Identity $full
    Add-HashPath $exact $identity.SHA256 $path
    Add-HashPath $normalized $identity.TextSHA256 $path
    Add-HashPath $lfs $identity.LfsOid $path
    $currentCount++
}

$prunedNames = @('Library', 'Temp', 'Obj', 'Logs', 'UserSettings', 'Build', 'Builds',
    'TestResults', '.plastic', '.vs', '.git')
$pruned = [Collections.Generic.List[object]]::new()
$rows = [Collections.Generic.List[object]]::new()
$pending = [Collections.Generic.Stack[string]]::new()
$pending.Push($legacyRoot)
while ($pending.Count) {
    $directory = $pending.Pop()
    foreach ($entry in Get-ChildItem -LiteralPath $directory -Force) {
        $relative = $entry.FullName.Substring($legacyPrefix.Length).Replace('\', '/')
        if (($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            $pruned.Add([pscustomobject]@{ Path = $relative; Reason = 'reparse-point-not-followed' })
            continue
        }
        if ($entry.PSIsContainer) {
            if ($directory -eq $legacyRoot -and $entry.Name -in $prunedNames) {
                $pruned.Add([pscustomobject]@{ Path = $relative; Reason = 'generated-or-local-subtree-deferred' })
            } else {
                $pending.Push($entry.FullName)
            }
            continue
        }
        $kind = 'OtherSource'
        if ($relative -like 'Assets/*') { $kind = 'Asset' }
        elseif ($relative -like 'Packages/*') { $kind = 'Dependency' }
        elseif ($relative -like 'ProjectSettings/*') { $kind = 'ProjectSetting' }
        elseif ($relative -like 'AgentTools/*') { $kind = 'HistoricalTool' }
        elseif ($relative -like 'Scripts/*') { $kind = 'Script' }
        elseif ($relative -like 'Documentation/Evidence/*') { $kind = 'HistoricalEvidence' }
        elseif ($entry.Extension -eq '.md' -or $relative -like 'Documentation/*') { $kind = 'Document' }
        if ($entry.Extension -in @('.csproj', '.sln', '.slnx') -or $entry.Name -in @('.vsconfig', 'ignore.conf')) {
            $kind = 'LocalConfiguration'
        }
        $identity = Get-Identity $entry.FullName
        $status = 'NoAutomaticMatch'
        $matches = ''
        if ($exact.ContainsKey($identity.SHA256)) {
            $status = 'ByteIdentical'
            $matches = $exact[$identity.SHA256] -join '|'
        } elseif ($identity.TextSHA256 -and $normalized.ContainsKey($identity.TextSHA256)) {
            $status = 'TextEquivalent'
            $matches = $normalized[$identity.TextSHA256] -join '|'
        } elseif ($lfs.ContainsKey($identity.SHA256)) {
            $status = 'LfsDeclaredIdentity'
            $matches = $lfs[$identity.SHA256] -join '|'
        }
        $rows.Add([pscustomobject]@{
            Path = $relative; Kind = $kind; Bytes = $identity.Bytes
            SHA256 = $identity.SHA256; TextSHA256 = $identity.TextSHA256
            Match = $status; CurrentPaths = $matches
        })
    }
}

function Write-InventoryText([string]$Name, [string]$Content) {
    # Keep report bytes stable across Windows PowerShell and Git checkouts.
    $text = $Content.Replace("`r`n", "`n").TrimEnd("`r", "`n") + "`n"
    [IO.File]::WriteAllText((Join-Path $outputRoot $Name), $text, [Text.UTF8Encoding]::new($false))
}

[IO.Directory]::CreateDirectory($outputRoot) | Out-Null
Write-InventoryText 'legacy-files.csv' (($rows | Sort-Object Path | ConvertTo-Csv -NoTypeInformation) -join "`n")
Write-InventoryText 'deferred-subtrees.csv' (($pruned | Sort-Object Path | ConvertTo-Csv -NoTypeInformation) -join "`n")
$documentMap = foreach ($row in $rows | Where-Object Kind -eq 'Document' | Sort-Object Path) {
    $target = $row.Path
    if ($target -match '^User-Manual(V[\d.]+)\.md$') {
        $version = $Matches[1]
        $target = if ($version -eq 'V0.2.0.7') { 'Documentation/UserManual.md' } else { "Documentation/History/Releases/$version/UserManual.md" }
    } elseif ($target -match '^changelog(V[\d.]+)\.md$') {
        $target = "Documentation/History/Releases/$($Matches[1])/changelog.md"
    } elseif ($target -match '^planned_changes_for(V[\d.]+)\.md$') {
        $target = "Documentation/History/Releases/$($Matches[1])/plan.md"
    } elseif ($target -match '^diagnosis(V[\d.]+)\.md$') {
        $target = "Documentation/History/Releases/$($Matches[1])/diagnosis.md"
    } elseif ($target -eq 'README.md') {
        $target = 'Documentation/History/ProjectOverviewV0.2.0.7.md'
    } elseif ($target -eq 'RESUME-AFTER-RESTART.md') {
        $target = 'Documentation/History/HandoffV0.2.0.7.md'
    }
    [pscustomobject]@{
        LegacyPath = $row.Path; CurrentPath = $target
        DestinationExists = Test-Path -LiteralPath (Join-Path $root $target) -PathType Leaf
        AutomaticMatch = $row.Match
    }
}
Write-InventoryText 'document-map.csv' (($documentMap | ConvertTo-Csv -NoTypeInformation) -join "`n")
$summary = [ordered]@{
    schema = 1
    sourceCommit = $sourceCommit
    currentScope = 'Existing working-tree contents of tracked paths, excluding Documentation/Investigation; not a clean-commit attestation.'
    legacyPath = $legacyRoot.Substring($rootPrefix.Length).Replace('\', '/')
    currentFilesCompared = $currentCount
    missingTrackedPaths = @($missingTracked.ToArray())
    legacyFiles = $rows.Count
    legacyBytes = ($rows | Measure-Object Bytes -Sum).Sum
    deferredSubtrees = $pruned.Count
    byKind = @($rows | Group-Object Kind | Sort-Object Name | ForEach-Object { [ordered]@{ kind = $_.Name; count = $_.Count } })
    byMatch = @($rows | Group-Object Match | Sort-Object Name | ForEach-Object { [ordered]@{ match = $_.Name; count = $_.Count } })
    limits = @(
        'NoAutomaticMatch does not mean lost: relocated or edited content requires review.',
        'ByteIdentical matches content, not purpose or current validity.',
        'TextEquivalent only normalizes UTF-8 BOM and CRLF; it is not byte identity.',
        'LfsDeclaredIdentity checks a pointer declaration; it does not read the stored LFS object.',
        'Deferred subtrees are not counted recursively; selected receipts may be examined separately.',
        'No historical helper was executed; no archive contents or runtime behavior were verified.'
    )
}
Write-InventoryText 'inventory-summary.json' ($summary | ConvertTo-Json -Depth 6)
$summary | ConvertTo-Json -Depth 6
