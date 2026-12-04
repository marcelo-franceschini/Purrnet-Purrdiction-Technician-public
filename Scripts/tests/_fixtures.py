"""Programmatic fixtures for the verifier-control tests (stdlib only, Python 3.10+).

Every control builds its evidence inside a temporary directory that its own test owns (FixtureCase), so nothing here
reads or writes the checkout. The values are the ones the PowerShell controls in
Scripts/Tests/Test-VerificationTools.ps1 used; each constant names the PS variable it replaces.
"""
from __future__ import annotations

import csv
import hashlib
import json
import tempfile
import unittest
import uuid
from collections.abc import Callable, Sequence
from pathlib import Path
from typing import Any

from capsule import common

DIGEST = "a" * 64  # PS $digest: source digest shared by the timing and artifact fixtures
CONFIGURATION = "b" * 64  # PS $configuration
FREQUENCY = 10_000_000  # PS $frequency: monotonic clock ticks per second
REVISION = "a" * 40  # PS $revision: pinned PurrNet revision
EDITOR_VERSION = "6000.6.8f1"
PROVENANCE_SCOPE = "all-assets+scripts+project-settings+embedded-sdk-v4"
# PS [datetime]::MinValue ("no staleness bound"). datetime.min has no POSIX timestamp, so 0.0 keeps that meaning.
NOT_BEFORE = 0.0

REQUEST_COLUMNS = ("actor", "life", "sequence", "tick", "ability", "modifier", "emittedCounter")
INGRESS_COLUMNS = ("actor", "life", "sequence", "trigger", "ability", "modifier", "requestTick", "simulationTick",
                   "counter")
ACCEPTANCE_COLUMNS = ("actor", "life", "sequence", "activation", "ability", "modifier", "requestTick", "serverTick",
                      "acceptedCounter")
PIPELINE_HEADER = ("event,stage,decision,command,owner,actor,life,sequence,originalTick,outerTick,simulationTick,"
                   "firstTick,tickCount,counter,ability,modifier,trigger,validAim,aimX,aimY,aimZ")
RUNTIME_ASMDEF = "Assets/Game/Runtime/CapsuleGame.Runtime.asmdef"
EDITOR_ASMDEF = "Assets/Game/Editor/CapsuleGame.Editor.asmdef"
REPOSITORY_FILES = (
    "Assets/Game/Scenes/ControllerLab.unity", "Packages/manifest.json", "Packages/packages-lock.json",
    "ProjectSettings/ProjectVersion.txt",
    "Packages/dev.purrnet.purrdiction/Runtime/Core/PredictionManager.InputClock.cs",
    RUNTIME_ASMDEF, EDITOR_ASMDEF, "Documentation/README.md", "Documentation/GettingStarted.md", ".gitignore",
    ".gitattributes",
)


# --------------------------------------------------------------------------- test base class

class FixtureCase(unittest.TestCase):
    """Gives each control its own temporary directory, removed when the control finishes."""

    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory(prefix="verifier-control-")
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)

    def fixture(self, name: str) -> Path:
        path = self.root / name
        path.mkdir(parents=True, exist_ok=True)
        return path


# --------------------------------------------------------------------------- file helpers

def write_file(path: Path, text: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


def write_json(path: Path, value: Any) -> None:
    write_file(path, json.dumps(value, indent=2))


def read_json(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"))


def edit_json(path: Path, edit: Callable[[Any], None]) -> None:
    """Read a fixture, change it in place and write it back (PS ConvertFrom-Json, then Write-FixtureJson)."""
    value = read_json(path)
    edit(value)
    write_json(path, value)


def write_csv(path: Path, columns: Sequence[str], rows: Sequence[dict[str, Any]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=list(columns))
        writer.writeheader()
        writer.writerows(rows)


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open(encoding="utf-8", newline="") as handle:
        return list(csv.DictReader(handle))


def edit_csv(path: Path, columns: Sequence[str], edit: Callable[[list[dict[str, str]]], list[dict[str, str]]]) -> None:
    """Import-Csv, change the rows, Export-Csv: the read-modify-write the PS controls performed."""
    write_csv(path, columns, edit(read_csv(path)))


# --------------------------------------------------------------------------- evidence builders

def write_request_journal(directory: Path) -> None:
    """The one emitted request that the timing, load and pipeline controls start from."""
    write_csv(directory / "client1.requests.csv", REQUEST_COLUMNS, [{
        "actor": 3, "life": 1, "sequence": 1, "tick": 100, "ability": "Bolt", "modifier": "None",
        "emittedCounter": 100000,
    }])


def write_timing_evidence(directory: Path) -> Path:
    """A completed, fault-free input-timing probe (PS $template). Timing and load controls mutate copies of it."""
    write_json(directory / "result.json", {"completed": True, "sourceDigest": DIGEST, "configuration": CONFIGURATION})
    write_json(directory / "client1.input-probe.json", {
        "faults": 0, "frequency": FREQUENCY, "trialCount": 1,
        "trials": [{"id": 1, "stallMs": 0, "before": 100000, "after": 100000, "emitted": 100001,
                    "actor": 3, "life": 1, "sequence": 1, "originalTick": 100}],
    })
    write_request_journal(directory)
    write_csv(directory / "server.ingress.csv", INGRESS_COLUMNS, [{
        "actor": 3, "life": 1, "sequence": 1, "trigger": "Press", "ability": "Bolt", "modifier": "None",
        "requestTick": 100, "simulationTick": 101, "counter": 100050,
    }])
    write_csv(directory / "server.acceptances.csv", ACCEPTANCE_COLUMNS, [{
        "actor": 3, "life": 1, "sequence": 1, "activation": 1, "ability": "Bolt", "modifier": "None",
        "requestTick": 100, "serverTick": 101, "acceptedCounter": 100101,
    }])
    for role in ("client1", "server"):
        write_json(directory / f"{role}-final.json", {
            "role": role, "configuration": CONFIGURATION, "clockFrequency": FREQUENCY,
            "clockCounter": 200000, "clockRecoveredTicks": 0, "clockSkippedTicks": 0,
            "load": {"attempted": 1, "recorded": 1, "requestOverflow": False},
            "ingress": {"commandsUnique": 1, "commandOverflow": 0, "conflictingCommands": 0, "rejectionsByReason": [0]},
            "acceptanceAudit": {"records": 1, "dropped": 0, "frequency": FREQUENCY},
        })
    return directory


def make_repository(root: Path) -> Path:
    """A minimal Unity checkout: the files the repository check requires, with GUID metadata for every asset."""
    for relative in REPOSITORY_FILES:
        write_file(root / relative, "")
    write_file(root / "ProjectSettings/ProjectVersion.txt", f"m_EditorVersion: {EDITOR_VERSION}")
    write_json(root / "Packages/manifest.json",
               {"dependencies": {"dev.purrnet.purrnet": f"https://example.invalid/package#{REVISION}"}})
    write_json(root / "Packages/packages-lock.json", {"dependencies": {
        "dev.purrnet.purrnet": {"hash": REVISION}, "dev.purrnet.purrdiction": {"source": "embedded"},
    }})
    # repo_checks parses the asmdef files as JSON, so they hold valid JSON rather than the PS empty files.
    write_json(root / RUNTIME_ASMDEF, {"name": "CapsuleGame.Runtime", "references": []})
    write_json(root / EDITOR_ASMDEF, {"name": "CapsuleGame.Editor", "references": []})
    (root / "Scripts").mkdir(parents=True, exist_ok=True)
    # Snapshot the entries first: the .meta files written below are not part of the asset set.
    for entry in sorted((root / "Assets").rglob("*")):
        write_file(entry.parent / (entry.name + ".meta"), f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n")
    return root


def qualification_documents(repository: Path) -> tuple[dict[str, Any], dict[str, Any], dict[str, Any]]:
    """A completed, untraced, lossless Qualification run for the repository's current source.

    Returns (result, metrics, action-reliability) before any control mutates them (PS $r, $m and $a).
    """
    result = {
        "passed": True, "status": "PASS", "qualification": True, "profile": "Qualification",
        "sourceDigest": common.source_digest(repository), "configuration": CONFIGURATION, "clients": 2, "seconds": 120,
        "latency": 0, "jitter": 0, "loss": 0, "mode": "burst", "recovery": False, "inputTrace": False,
        "clientFrameRate": 15, "sampleSeconds": 2,
    }
    metrics = {
        "serverTickRateMean": 60, "minimumFreePhysicalMiB": 1024, "machineCpuPercentMean": 40,
        "steadySamples": 54, "sampledSteadySeconds": 106, "serverForward": {"count": 7200, "p99": 2},
        "serverManagedGrowthMiB": 1, "serverNativeGrowthMiB": 1, "serverPrivateGrowthMiB": 1,
        "serverPayloadSentBytesPerSecond": 10000, "serverPayloadReceivedBytesPerSecond": 10000,
        "clients": [
            {"role": "client1", "attempted": 10, "accepted": 10, "finalPoseError": 0},
            {"role": "client2", "attempted": 10, "accepted": 10, "finalPoseError": 0},
        ],
    }
    reliability = {
        "passed": True, "qualification": True, "status": "PASS", "attemptedUnique": 20, "acceptedUnique": 20,
        "unacceptedUnique": 0, "localEmissionToServerAcceptanceMs": {"p95": 50},
    }
    return result, metrics, reliability


def write_qualification_run(directory: Path, result: dict[str, Any], metrics: dict[str, Any],
                            reliability: dict[str, Any]) -> Path:
    write_json(directory / "result.json", result)
    write_json(directory / "metrics.json", metrics)
    write_json(directory / "action-reliability.json", reliability)
    return directory


def artifact_digest_of(content: bytes) -> str:
    """Independent SHA-256 for fixture files (the controls must not verify their fixtures with the code under test)."""
    return hashlib.sha256(content).hexdigest()
