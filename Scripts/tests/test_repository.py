"""Repository integrity controls (PS Test-Repository.ps1 -SkipGitIndex), run through capsule.repo_checks.check."""
from __future__ import annotations

import uuid
from pathlib import Path

from capsule import common, repo_checks

from ._fixtures import RUNTIME_ASMDEF, FixtureCase, make_repository


class RepositoryControls(FixtureCase):
    def assertRejected(self, repository: Path) -> None:
        with self.assertRaises(common.VerificationError):
            repo_checks.check(repository, skip_git_index=True)

    def test_valid_repository_metadata(self):
        repo_checks.check(make_repository(self.fixture("repository")), skip_git_index=True)

    # Runtime asmdef metadata without a guid line (PS 'invalid metadata 12').
    def test_invalid_metadata_12(self):
        repository = make_repository(self.fixture("repository"))
        (repository / (RUNTIME_ASMDEF + ".meta")).write_text("fileFormatVersion: 2", encoding="utf-8")
        self.assertRejected(repository)

    # Runtime asmdef metadata whose guid is not 32 lowercase hex digits (PS 'invalid metadata 13').
    def test_invalid_metadata_13(self):
        repository = make_repository(self.fixture("repository"))
        (repository / (RUNTIME_ASMDEF + ".meta")).write_text("guid: invalid\n", encoding="utf-8")
        self.assertRejected(repository)

    # Runtime asmdef metadata with its valid content repeated, so it holds two guid lines (PS 'invalid metadata 14').
    def test_invalid_metadata_14(self):
        repository = make_repository(self.fixture("repository"))
        meta = repository / (RUNTIME_ASMDEF + ".meta")
        meta.write_text(meta.read_text(encoding="utf-8") * 2, encoding="utf-8")
        self.assertRejected(repository)

    # Metadata whose asset does not exist (PS 'orphan metadata').
    def test_orphan_metadata(self):
        repository = make_repository(self.fixture("repository"))
        (repository / "Assets" / "orphan.cs.meta").write_text(f"guid: {uuid.uuid4().hex}", encoding="utf-8")
        self.assertRejected(repository)
