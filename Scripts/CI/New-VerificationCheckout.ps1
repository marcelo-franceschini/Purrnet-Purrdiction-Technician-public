param(
    [Parameter(Mandatory = $true)][string]$SourcePath,
    [Parameter(Mandatory = $true)][string]$DestinationPath,
    [Parameter(Mandatory = $true)][string]$Revision
)

$ErrorActionPreference = 'Stop'
$isWindowsHost = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
$source = (Resolve-Path -LiteralPath $SourcePath).Path
$destination = [IO.Path]::GetFullPath($DestinationPath)
if (($isWindowsHost -and $destination.Length -gt 97) -or (Test-Path -LiteralPath $destination)) {
    throw 'Verification requires a new checkout path (at most 97 characters on Windows); existing attempts are preserved.'
}
if ($Revision -notmatch '^[a-f0-9]{40}$') { throw 'An exact Git revision is required.' }
$sourceRevision = (& git -C $source rev-parse HEAD | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $sourceRevision -ne $Revision) { throw 'Source checkout does not match the requested revision.' }
$changes = @(& git -C $source status --porcelain)
if ($LASTEXITCODE -ne 0 -or $changes.Count) { throw 'Source checkout must be clean before preparing verification.' }
[void][IO.Directory]::CreateDirectory((Split-Path $destination))
$priorLfs = $env:GIT_LFS_SKIP_SMUDGE
try {
    $env:GIT_LFS_SKIP_SMUDGE = '1'
    & git clone --shared --no-checkout --quiet $source $destination
    if ($LASTEXITCODE -ne 0) { throw 'Cannot create the independent verification checkout.' }
    if ($isWindowsHost) {
        & git -C $destination config core.longpaths true
        if ($LASTEXITCODE -ne 0) { throw 'Cannot configure verification checkout paths.' }
    }
    & git -C $destination checkout --detach --quiet $Revision
    if ($LASTEXITCODE -ne 0) { throw 'Cannot check out the exact verification revision.' }
} finally {
    $env:GIT_LFS_SKIP_SMUDGE = $priorLfs
}
[pscustomobject]@{ projectPath = $destination; sourceCommit = $Revision; libraryInherited = $false; buildsInherited = $false }
