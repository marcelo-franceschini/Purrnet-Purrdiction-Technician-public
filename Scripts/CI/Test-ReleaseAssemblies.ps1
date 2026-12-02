param(
    [string]$ProjectPath = (Join-Path (Join-Path $PSScriptRoot '..') '..'),
    [string]$Release = '',
    [ValidateSet('', 'Windows', 'Linux')][string]$Target = ''
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Verification.Common.ps1')

$projectRoot = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\', '/')
$resolvedTarget = Resolve-TargetPlatform $Target
if (-not $Release) { $Release = Get-ProjectReleaseVersion $projectRoot }
$expectedDigest = Get-VerificationSourceDigest $projectRoot

$packageCache = Join-Path $projectRoot 'Library/PackageCache'
$cecil = @(Get-ChildItem -LiteralPath $packageCache -Directory -Filter 'com.unity.nuget.mono-cecil@*' -ErrorAction SilentlyContinue |
    ForEach-Object { Join-Path $_.FullName 'Mono.Cecil.dll' } |
    Where-Object { Test-Path -LiteralPath $_ -PathType Leaf })
if ($cecil.Count -lt 1) { throw 'One installed Cecil package required in Library/PackageCache.' }
[void][Reflection.Assembly]::LoadFrom($cecil[0])

$rows = [Collections.Generic.List[object]]::new()
$forbidden = @(
    'InputTimingProbe',
    'InputPipelineTrace',
    'InputPipelineDiagnosticHooks',
    'InputPipelineDiagnostics',
    'InputPipelineJournal',
    'PredictionManagerInputDiagnostics',
    'HardwareTimingFixture',
    'CapsuleSmokeAgent',
    'CombatSmokeScenario',
    'ModifierSmokeScenario',
    'AuthorityAttackScenario',
    'AuthorityIngressAudit',
    'AuthorityAcceptanceAudit',
    'CombatLoadScenario',
    'SmokeMonotonicClock',
    'CombatDebugView',
    'CombatTraceHub',
    'CombatTracePacket',
    'CombatTraceRecord',
    'CombatPhaseProbe'
)

$releaseRoot = Get-VerificationBuildRoot $projectRoot $Release 'release' $resolvedTarget
foreach ($kind in @('client', 'server')) {
    $directory = Join-Path $releaseRoot $kind
    $manifest = Assert-VerificationArtifact $projectRoot $directory $kind $false $expectedDigest $resolvedTarget
    if ($manifest.smokeHooks -or $manifest.diagnosticHooks -or $manifest.status -ne 'completed') {
        throw 'Ordinary completed artifact required'
    }
    $managed = Join-Path $directory 'CapsuleLab_Data/Managed'
    if (Test-Path -LiteralPath (Join-Path $managed 'Unity.Pipeline.dll')) {
        throw 'Runtime Pipeline endpoint in ordinary artifact'
    }
    $file = Join-Path $managed 'CapsuleGame.Runtime.dll'
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($file)
    try {
        $types = @($assembly.MainModule.Types)
        $names = @($types | ForEach-Object FullName)
        foreach ($name in $forbidden) {
            if (@($types | Where-Object { $_.Name -eq $name -or $_.FullName -like "*.$name+*" -or $_.FullName -like "*.$name/*" }).Count) {
                throw "$kind contains forbidden test/diagnostic type $name"
            }
        }
        foreach ($name in @('CapsuleGame.CapsuleMotor', 'CapsuleGame.Combat.CombatWorld', 'CapsuleGame.Combat.ModifierEffects')) {
            if ($name -notin $names) { throw "Missing gameplay type $name" }
        }
        if (($kind -eq 'client') -ne ('CapsuleGame.DummyDamageNumbers' -in $names)) {
            throw 'Damage-number presentation must exist only in client'
        }
        $contract = @($types | Where-Object FullName -eq 'CapsuleGame.ControllerContract')[0]
        if (($contract.Fields | Where-Object Name -eq 'MaxPlayers').Constant -ne 30 -or
            ($contract.Fields | Where-Object Name -eq 'Release').Constant -ne $Release) {
            throw 'Wrong compiled release/player contract'
        }
        $combat = @($types | Where-Object FullName -eq 'CapsuleGame.Combat.CombatContract')[0]
        foreach ($bound in @(@('MaxActors', 64), @('MaxBolts', 256), @('MaxAreas', 128))) {
            if (($combat.Fields | Where-Object Name -eq $bound[0]).Constant -ne $bound[1]) {
                throw 'Wrong compiled combat capacity'
            }
        }
        foreach ($type in $types) {
            foreach ($method in $type.Methods) {
                if (-not $method.HasBody) { continue }
                foreach ($instruction in $method.Body.Instructions) {
                    if ($null -eq $instruction.Operand) { continue }
                    if ($instruction.Operand -is [Mono.Cecil.MethodReference]) {
                        foreach ($name in $forbidden) {
                            if ($instruction.Operand.DeclaringType.Name -eq $name) {
                                throw "Forbidden ordinary gameplay reference $name"
                            }
                        }
                    }
                }
            }
        }
        $sdkFile = Join-Path $managed 'PurrNet.Prediction.dll'
        $sdk = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($sdkFile)
        try {
            if (@($sdk.MainModule.Types | Where-Object { $_.Name -in @('InputPipelineDiagnosticHooks', 'InputPipelineDiagnostics') }).Count) {
                throw 'Native SDK observer present in ordinary build'
            }
            $world = @($sdk.MainModule.Types | Where-Object FullName -eq 'PurrNet.Prediction.PredictionManager')[0]
            foreach ($name in @('RecoverSkippedInputClock', 'RememberInputClockFrame', 'ResetInputClock')) {
                $method = @($world.Methods | Where-Object Name -eq $name)[0]
                if (-not $method -or -not $method.IsPrivate -or
                    @($method.CustomAttributes | Where-Object { $_.AttributeType.Name -match 'Rpc' }).Count) {
                    throw 'Clock recovery must remain a private local callback'
                }
            }
            foreach ($name in @('inputClockSkippedTicksTotal', 'inputClockRecoveredTicksTotal')) {
                if (-not @($world.Properties | Where-Object { $_.Name -eq $name -and $_.SetMethod.IsPrivate }).Count) {
                    throw 'Clock telemetry setter must remain private'
                }
            }
        } finally {
            $sdk.Dispose()
        }
        $rows.Add([pscustomobject]@{
            target = $resolvedTarget
            kind = $kind
            passed = $true
            sourceDigest = $manifest.sourceDigest
            configuration = $manifest.configuration
            assemblySha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
            forbiddenTypesAbsent = $forbidden
            runtimePipelineAbsent = $true
            compiledPlayers = 30
            compiledActors = 64
            compiledBolts = 256
            compiledAreas = 128
            clientOnlyDamageNumbers = $true
        })
    } finally {
        $assembly.Dispose()
    }
}

if (@($rows.sourceDigest | Select-Object -Unique).Count -ne 1) {
    throw 'Ordinary endpoint source identity mismatch'
}

$outRoot = Join-Path $projectRoot "TestResults/Release/$resolvedTarget"
New-Item -ItemType Directory -Path $outRoot -Force | Out-Null
$rows | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $outRoot 'assembly-inspection.json') -Encoding UTF8
$rows | ForEach-Object {
    "PASS ordinary $($_.target) $($_.kind): gameplay/capacity present, test hooks and runtime Pipeline absent; assemblySHA256=$($_.assemblySha256)"
} | Set-Content -LiteralPath (Join-Path $outRoot 'assembly-inspection.txt') -Encoding UTF8
Get-Content -LiteralPath (Join-Path $outRoot 'assembly-inspection.txt')
