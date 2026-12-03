import hashlib
import io
import os
import string
import tarfile
import tempfile
import unittest
from pathlib import Path

from capsule import lint
from capsule.common import VerificationError


def make_archive(path: Path, member: str, payload: bytes) -> bytes:
    with tarfile.open(path, "w:gz") as bundle:
        info = tarfile.TarInfo(member)
        info.size = len(payload)
        bundle.addfile(info, io.BytesIO(payload))
    return path.read_bytes()


class PinnedToolTests(unittest.TestCase):
    def test_every_tool_pins_a_sha256_and_its_version(self):
        self.assertEqual(set(lint.TOOLS), {"actionlint", "shellcheck", "gitleaks", "pyright"})
        for tool in lint.TOOLS.values():
            with self.subTest(tool=tool.name):
                self.assertEqual(len(tool.sha256), 64)
                self.assertTrue(set(tool.sha256) <= set(string.hexdigits.lower()))
                self.assertIn(tool.version, tool.url)
                self.assertTrue(tool.url.startswith("https://github.com/"))

    def test_binary_name_is_the_last_path_component(self):
        self.assertEqual(lint.TOOLS["shellcheck"].binary_name, "shellcheck")
        self.assertEqual(lint.TOOLS["gitleaks"].binary_name, "gitleaks")


class InstallTests(unittest.TestCase):
    payload = b"#!/bin/sh\necho ok\n"

    def fake_tool(self, digest: str) -> lint.Tool:
        return lint.Tool("fake", "1.0", "https://example.invalid/fake.tar.gz", digest, "fake-1.0/fake")

    def test_verified_archive_is_extracted_once_and_reused(self):
        with tempfile.TemporaryDirectory() as scratch:
            archive = make_archive(Path(scratch) / "src.tar.gz", "fake-1.0/fake", self.payload)
            tool = self.fake_tool(hashlib.sha256(archive).hexdigest())
            calls = []

            def download(url: str, destination: Path) -> None:
                calls.append(url)
                destination.write_bytes(archive)

            cache = Path(scratch) / "cache"
            first = lint.install(tool, cache, download)
            second = lint.install(tool, cache, download)
            self.assertEqual(first, second)
            self.assertEqual(len(calls), 1, "the second call must reuse the cached binary")
            self.assertEqual(first.read_bytes(), self.payload)
            self.assertTrue(os.access(first, os.X_OK))

    def test_checksum_mismatch_is_refused_and_nothing_is_cached(self):
        with tempfile.TemporaryDirectory() as scratch:
            archive = make_archive(Path(scratch) / "src.tar.gz", "fake-1.0/fake", self.payload)
            actual = hashlib.sha256(archive).hexdigest()
            expected = "0" * 64
            cache = Path(scratch) / "cache"

            def download(url: str, destination: Path) -> None:
                destination.write_bytes(archive)

            with self.assertRaises(VerificationError) as raised:
                lint.install(self.fake_tool(expected), cache, download)
            message = str(raised.exception)
            self.assertIn(f"expected {expected}", message)
            self.assertIn(f"got {actual}", message)
            self.assertFalse((cache / "fake-1.0" / "fake").exists())

    def test_archive_without_the_pinned_member_is_reported(self):
        with tempfile.TemporaryDirectory() as scratch:
            archive = make_archive(Path(scratch) / "src.tar.gz", "other/readme.txt", b"no binary here")
            tool = self.fake_tool(hashlib.sha256(archive).hexdigest())

            def download(url: str, destination: Path) -> None:
                destination.write_bytes(archive)

            with self.assertRaises(VerificationError) as raised:
                lint.install(tool, Path(scratch) / "cache", download)
            self.assertIn("fake-1.0/fake", str(raised.exception))


class NpmPackageTests(unittest.TestCase):
    def fake_package(self, digest: str) -> lint.Tool:
        return lint.Tool("fakepkg", "2.0", "https://example.invalid/fake.tgz", digest, "package/index.js")

    def test_entry_script_is_extracted_once_and_reused(self):
        with tempfile.TemporaryDirectory() as scratch:
            archive = make_archive(Path(scratch) / "src.tgz", "package/index.js", b"console.log('ok')\n")
            calls = []

            def download(url: str, destination: Path) -> None:
                calls.append(url)
                destination.write_bytes(archive)

            tool = self.fake_package(hashlib.sha256(archive).hexdigest())
            cache = Path(scratch) / "cache"
            entry = lint.install_package(tool, cache, download)
            again = lint.install_package(tool, cache, download)
            self.assertEqual(entry, cache / "fakepkg-2.0" / "package" / "index.js")
            self.assertEqual(entry, again)
            self.assertEqual(len(calls), 1)
            self.assertEqual(entry.read_text(encoding="utf-8"), "console.log('ok')\n")

    def test_partial_install_is_reported_and_left_for_the_user_to_remove(self):
        with tempfile.TemporaryDirectory() as scratch:
            cache = Path(scratch) / "cache"
            partial = cache / "fakepkg-2.0" / "package"
            partial.mkdir(parents=True)
            tool = self.fake_package("0" * 64)
            with self.assertRaises(VerificationError) as raised:
                lint.install_package(tool, cache, lambda url, destination: None)
            self.assertIn("partial fakepkg install", str(raised.exception))
            self.assertTrue(partial.is_dir(), "the partial folder must not be deleted by the tool")


if __name__ == "__main__":
    unittest.main()
