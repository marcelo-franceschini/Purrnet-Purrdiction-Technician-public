"""Inspect ordinary release players: no test/diagnostic code and the expected gameplay contract."""
from __future__ import annotations

import json
from pathlib import Path

from . import common
from .common import VerificationError
from .dotnet_metadata import Assembly

FORBIDDEN_TYPES = (
    "InputTimingProbe", "InputPipelineTrace", "InputPipelineDiagnosticHooks", "InputPipelineDiagnostics",
    "InputPipelineJournal", "PredictionManagerInputDiagnostics", "HardwareTimingFixture", "CapsuleSmokeAgent",
    "CombatSmokeScenario", "ModifierSmokeScenario", "AuthorityAttackScenario", "AuthorityIngressAudit",
    "AuthorityAcceptanceAudit", "CombatLoadScenario", "SmokeMonotonicClock", "CombatDebugView", "CombatTraceHub",
    "CombatTracePacket", "CombatTraceRecord", "CombatPhaseProbe",
)
GAMEPLAY_TYPES = ("CapsuleGame.CapsuleMotor", "CapsuleGame.Combat.CombatWorld", "CapsuleGame.Combat.ModifierEffects")
COMBAT_BOUNDS = {"MaxActors": 64, "MaxBolts": 256, "MaxAreas": 128}
CLOCK_CALLBACKS = ("RecoverSkippedInputClock", "RememberInputClockFrame", "ResetInputClock")
CLOCK_TELEMETRY = ("inputClockSkippedTicksTotal", "inputClockRecoveredTicksTotal")
MAX_PLAYERS = 30


def _constant(type_info, name):
    return next((f.constant for f in type_info.fields if f.name == name), None)


def _inspect_gameplay(kind: str, assembly: Assembly, release: str) -> None:
    types = assembly.types()
    top_level = {t.full_name: t for t in types if t.declaring is None}
    # Strictly stronger than the original check: nested types and external type references count too.
    names = {t.name for t in types} | assembly.type_ref_names()
    for forbidden in FORBIDDEN_TYPES:
        if forbidden in {t.name for t in types}:
            raise VerificationError(f"{kind} contains forbidden test/diagnostic type {forbidden}")
        if forbidden in names:
            raise VerificationError(f"Forbidden ordinary gameplay reference {forbidden}")
    for required in GAMEPLAY_TYPES:
        if required not in top_level:
            raise VerificationError(f"Missing gameplay type {required}")
    if (kind == "client") != ("CapsuleGame.DummyDamageNumbers" in top_level):
        raise VerificationError("Damage-number presentation must exist only in client")
    contract = top_level.get("CapsuleGame.ControllerContract")
    if contract is None or _constant(contract, "MaxPlayers") != MAX_PLAYERS or _constant(contract, "Release") != release:
        raise VerificationError("Wrong compiled release/player contract")
    combat = top_level.get("CapsuleGame.Combat.CombatContract")
    if combat is None or any(_constant(combat, key) != value for key, value in COMBAT_BOUNDS.items()):
        raise VerificationError("Wrong compiled combat capacity")


def _inspect_sdk(assembly: Assembly) -> None:
    types = assembly.types()
    if any(t.name in ("InputPipelineDiagnosticHooks", "InputPipelineDiagnostics") for t in types):
        raise VerificationError("Native SDK observer present in ordinary build")
    world = next((t for t in types if t.full_name == "PurrNet.Prediction.PredictionManager"), None)
    if world is None:
        raise VerificationError("Missing PurrNet.Prediction.PredictionManager")
    for name in CLOCK_CALLBACKS:
        method = next((m for m in world.methods if m.name == name), None)
        if method is None or not method.is_private or any("Rpc" in a for a in method.attribute_types):
            raise VerificationError("Clock recovery must remain a private local callback")
    for name in CLOCK_TELEMETRY:
        prop = next((p for p in world.properties if p.name == name), None)
        if prop is None or prop.setter is None or not prop.setter.is_private:
            raise VerificationError("Clock telemetry setter must remain private")


def inspect(project: Path | None = None, release: str = "", target: str = "") -> list[dict]:
    root = common.project_root(project)
    resolved = common.resolve_target(target)
    release = release or common.project_release(root)
    digest = common.source_digest(root)
    release_root = common.build_root(root, release, "release", resolved)
    rows: list[dict] = []
    for kind in ("client", "server"):
        directory = release_root / kind
        manifest = common.assert_artifact(root, directory, kind, False, digest, resolved)
        if manifest["smokeHooks"] or manifest["diagnosticHooks"] or manifest["status"] != "completed":
            raise VerificationError("Ordinary completed artifact required")
        managed = directory / "CapsuleLab_Data" / "Managed"
        if (managed / "Unity.Pipeline.dll").exists():
            raise VerificationError("Runtime Pipeline endpoint in ordinary artifact")
        runtime_dll = managed / "CapsuleGame.Runtime.dll"
        _inspect_gameplay(kind, Assembly(runtime_dll), release)
        _inspect_sdk(Assembly(managed / "PurrNet.Prediction.dll"))
        rows.append({
            "target": resolved, "kind": kind, "passed": True, "sourceDigest": manifest["sourceDigest"],
            "configuration": manifest["configuration"], "assemblySha256": common.file_sha256(runtime_dll),
            "forbiddenTypesAbsent": list(FORBIDDEN_TYPES), "runtimePipelineAbsent": True, "compiledPlayers": MAX_PLAYERS,
            "compiledActors": 64, "compiledBolts": 256, "compiledAreas": 128, "clientOnlyDamageNumbers": True,
        })
    if len({r["sourceDigest"] for r in rows}) != 1:
        raise VerificationError("Ordinary endpoint source identity mismatch")
    out = root / "TestResults" / "Release" / resolved
    out.mkdir(parents=True, exist_ok=True)
    (out / "assembly-inspection.json").write_text(json.dumps(rows, indent=2), encoding="utf-8")
    lines = [f"PASS ordinary {r['target']} {r['kind']}: gameplay/capacity present, test hooks and runtime Pipeline absent; "
             f"assemblySHA256={r['assemblySha256']}" for r in rows]
    (out / "assembly-inspection.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")
    return rows


def register(subparsers) -> None:
    parser = subparsers.add_parser("release-assemblies", help="Inspect ordinary release assemblies")
    parser.add_argument("--project-path", default=None)
    parser.add_argument("--release", default="")
    parser.add_argument("--target", default="", choices=["", "Windows", "Linux"])
    parser.set_defaults(func=run)


def run(args) -> int:
    for row in inspect(args.project_path, args.release, args.target):
        print(f"PASS ordinary {row['target']} {row['kind']}: gameplay/capacity present, test hooks and runtime Pipeline absent; "
              f"assemblySHA256={row['assemblySha256']}")
    return 0
