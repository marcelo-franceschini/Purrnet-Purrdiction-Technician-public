"""Artifact inventory controls: common.assert_artifact (build-manifest identity and player-file inventory)."""
from __future__ import annotations

from pathlib import Path

from capsule import common

from ._fixtures import (
    CONFIGURATION,
    DIGEST,
    EDITOR_VERSION,
    PROVENANCE_SCOPE,
    FixtureCase,
    artifact_digest_of,
    edit_json,
    make_repository,
    write_file,
    write_json,
)

# PS Get-VerificationExecutableName output, written as literals so the fixture does not verify itself.
EXECUTABLES = {"Windows": "CapsuleLab.exe", "Linux": "CapsuleLab.x86_64"}
GAME_DLL = "CapsuleLab_Data/Managed/CapsuleGame.Runtime.dll"
PREDICTION_DLL = "CapsuleLab_Data/Managed/PurrNet.Prediction.dll"


def write_artifact(directory: Path, target: str) -> Path:
    """A completed client build of three files, each recorded in its build manifest (PS artifact-$targetName)."""
    inventory = []
    for relative in (EXECUTABLES[target], GAME_DLL, PREDICTION_DLL):
        write_file(directory / relative, "fixture")
        inventory.append({"path": relative, "bytes": 7, "sha256": artifact_digest_of(b"fixture")})
    write_json(directory / "build-manifest.json", {
        "schemaVersion": 2, "status": "completed", "target": target.lower(), "kind": "client", "release": "0.2.7",
        "configuration": CONFIGURATION, "sourceCommit": "e" * 40, "sourceDigest": DIGEST, "smokeHooks": True,
        "diagnosticHooks": True, "runId": "c" * 32, "unity": EDITOR_VERSION,
        "provenanceScope": PROVENANCE_SCOPE, "files": inventory,
    })
    return directory


class ArtifactControls(FixtureCase):
    def build(self, target: str) -> tuple[Path, Path]:
        repository = make_repository(self.fixture(f"repository-{target.lower()}"))
        artifact = write_artifact(self.fixture(f"artifact-{target.lower()}"), target)
        return repository, artifact

    def assertRejected(self, repository: Path, artifact: Path, target: str, expected_digest: str = DIGEST) -> None:
        with self.assertRaises(common.VerificationError):
            common.assert_artifact(repository, artifact, "client", True, expected_digest, target)

    def test_valid_windows_artifact_inventory(self):
        repository, artifact = self.build("Windows")
        common.assert_artifact(repository, artifact, "client", True, DIGEST, "Windows")

    def test_valid_linux_artifact_inventory(self):
        repository, artifact = self.build("Linux")
        common.assert_artifact(repository, artifact, "client", True, DIGEST, "Linux")

    def test_failed_windows_build_cannot_reuse_manifest(self):
        repository, artifact = self.build("Windows")

        def failed(manifest):
            manifest["status"] = "failed"

        edit_json(artifact / "build-manifest.json", failed)
        self.assertRejected(repository, artifact, "Windows")

    def test_failed_linux_build_cannot_reuse_manifest(self):
        repository, artifact = self.build("Linux")

        def failed(manifest):
            manifest["status"] = "failed"

        edit_json(artifact / "build-manifest.json", failed)
        self.assertRejected(repository, artifact, "Linux")

    def test_windows_artifact_source_mismatch(self):
        repository, artifact = self.build("Windows")
        self.assertRejected(repository, artifact, "Windows", expected_digest="d" * 64)

    def test_linux_artifact_source_mismatch(self):
        repository, artifact = self.build("Linux")
        self.assertRejected(repository, artifact, "Linux", expected_digest="d" * 64)

    def test_changed_windows_player_assembly(self):
        repository, artifact = self.build("Windows")
        write_file(artifact / GAME_DLL, "tampered")
        self.assertRejected(repository, artifact, "Windows")

    def test_changed_linux_player_assembly(self):
        repository, artifact = self.build("Linux")
        write_file(artifact / GAME_DLL, "tampered")
        self.assertRejected(repository, artifact, "Linux")

    def test_unmanifested_windows_player_file(self):
        repository, artifact = self.build("Windows")
        write_file(artifact / "unexpected.dll", "extra")
        self.assertRejected(repository, artifact, "Windows")

    def test_unmanifested_linux_player_file(self):
        repository, artifact = self.build("Linux")
        write_file(artifact / "unexpected.dll", "extra")
        self.assertRejected(repository, artifact, "Linux")
