"""Pinned tools: actionlint (with shellcheck) for the workflows, gitleaks for the committed history, and ruff.

The binaries are GitHub release assets. Each sha256 is pinned below, copied from the digest GitHub publishes for that
asset, and a download that does not match is refused before anything is run. Verified binaries are cached under the
user's cache directory. Only Linux x86_64 is pinned: that is the platform of the CI lint job. ruff comes from PyPI into
a virtual environment whose every package is pinned with a hash (Scripts/CI/requirements-dev.txt).
"""
from __future__ import annotations

import hashlib
import os
import platform
import shutil
import subprocess
import sys
import tarfile
import tempfile
import urllib.request
from collections.abc import Callable
from dataclasses import dataclass
from pathlib import Path

from .common import VerificationError, project_root

Download = Callable[[str, Path], None]


@dataclass(frozen=True)
class Tool:
    name: str
    version: str
    url: str
    sha256: str
    member: str  # the file to run inside the archive: the executable, or the entry script of an npm package

    @property
    def binary_name(self) -> str:
        return Path(self.member).name


TOOLS: dict[str, Tool] = {
    "actionlint": Tool(
        "actionlint",
        "1.7.12",
        "https://github.com/rhysd/actionlint/releases/download/v1.7.12/actionlint_1.7.12_linux_amd64.tar.gz",
        "8aca8db96f1b94770f1b0d72b6dddcb1ebb8123cb3712530b08cc387b349a3d8",
        "actionlint",
    ),
    "shellcheck": Tool(
        "shellcheck",
        "0.11.0",
        "https://github.com/koalaman/shellcheck/releases/download/v0.11.0/shellcheck-v0.11.0.linux.x86_64.tar.gz",
        "b7af85e41cc99489dcc21d66c6d5f3685138f06d34651e6d34b42ec6d54fe6f6",
        "shellcheck-v0.11.0/shellcheck",
    ),
    "gitleaks": Tool(
        "gitleaks",
        "8.30.1",
        "https://github.com/gitleaks/gitleaks/releases/download/v8.30.1/gitleaks_8.30.1_linux_x64.tar.gz",
        "551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb",
        "gitleaks",
    ),
    "pyright": Tool(
        "pyright",
        "1.1.414",
        "https://github.com/microsoft/pyright/releases/download/1.1.414/pyright.tgz",
        "bf5f473f6167c0d14175492c3263d783b4489a6956e1c06c18e15228e3a3fa42",
        "package/index.js",
    ),
}


def cache_root() -> Path:
    return Path(os.environ.get("XDG_CACHE_HOME") or Path.home() / ".cache") / "capsule-tools"


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for block in iter(lambda: handle.read(1 << 20), b""):
            digest.update(block)
    return digest.hexdigest()


def download_to(url: str, destination: Path) -> None:
    with urllib.request.urlopen(url, timeout=120) as response, destination.open("wb") as handle:
        shutil.copyfileobj(response, handle)


def install(tool: Tool, cache: Path, download: Download = download_to) -> Path:
    """Return the cached executable for `tool`, downloading and verifying the archive first when it is missing."""
    folder = cache / f"{tool.name}-{tool.version}"
    binary = folder / tool.binary_name
    if binary.is_file() and os.access(binary, os.X_OK):
        return binary
    folder.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=folder) as scratch:
        work = Path(scratch)
        archive = work / "archive.tar.gz"
        download(tool.url, archive)
        actual = sha256_file(archive)
        if actual != tool.sha256:
            raise VerificationError(
                f"{tool.name} {tool.version} failed its checksum: expected {tool.sha256}, got {actual}. Nothing was run."
            )
        with tarfile.open(archive, "r:gz") as bundle:
            try:
                member = bundle.getmember(tool.member)
            except KeyError as exc:
                raise VerificationError(f"The {tool.name} archive has no {tool.member}.") from exc
            source = bundle.extractfile(member)
            if source is None:
                raise VerificationError(f"{tool.member} in the {tool.name} archive is not a regular file.")
            staged = work / tool.binary_name
            with staged.open("wb") as handle:
                shutil.copyfileobj(source, handle)
        staged.chmod(0o755)
        os.replace(staged, binary)
    return binary


def ensure(name: str) -> Path:
    if platform.system() != "Linux" or platform.machine() not in ("x86_64", "AMD64"):
        raise VerificationError(f"{name} is pinned for Linux x86_64 only.")
    return install(TOOLS[name], cache_root())


REQUIREMENTS = Path(__file__).resolve().parents[1] / "CI" / "requirements-dev.txt"


def venv_executable(env: Path, name: str) -> Path:
    if os.name == "nt":
        return env / "Scripts" / f"{name}.exe"
    return env / "bin" / name


def python_env() -> Path:
    """Virtual environment with the hash-pinned dev tools, built once per requirements file."""
    digest = sha256_file(REQUIREMENTS)
    env = cache_root() / f"python-dev-{digest[:16]}"
    marker = env / "installed.sha256"
    if marker.is_file() and marker.read_text(encoding="utf-8").strip() == digest:
        return env
    subprocess.run([sys.executable, "-m", "venv", str(env)], check=True)
    subprocess.run(
        [str(venv_executable(env, "python")), "-m", "pip", "install", "--quiet", "--require-hashes", "-r", str(REQUIREMENTS)],
        check=True,
    )
    marker.write_text(digest + "\n", encoding="utf-8")
    return env


def ruff(project: str | Path | None = None) -> int:
    root = project_root(project)
    env = python_env()
    result = subprocess.run([str(venv_executable(env, "ruff")), "check", "--no-cache", "."], cwd=root, check=False)
    if result.returncode == 0:
        print("PASS ruff check with ruff.toml (version pinned in Scripts/CI/requirements-dev.txt).")
    return result.returncode


def run_ruff(args) -> int:
    return ruff(args.project_path)


def install_package(tool: Tool, cache: Path, download: Download = download_to) -> Path:
    """Return the entry script of a pinned npm tarball. The archive is verified before anything is extracted."""
    top = Path(tool.member).parts[0]
    folder = cache / f"{tool.name}-{tool.version}"
    entry = folder / tool.member
    if entry.is_file():
        return entry
    if (folder / top).exists():
        raise VerificationError(f"A partial {tool.name} install is in {folder / top}; delete that folder and retry.")
    folder.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=folder) as scratch:
        work = Path(scratch)
        archive = work / "archive.tgz"
        download(tool.url, archive)
        actual = sha256_file(archive)
        if actual != tool.sha256:
            raise VerificationError(
                f"{tool.name} {tool.version} failed its checksum: expected {tool.sha256}, got {actual}. Nothing was run."
            )
        extracted = work / "extracted"
        extracted.mkdir()
        with tarfile.open(archive, "r:gz") as bundle:
            bundle.extractall(extracted, filter="data")
        os.replace(extracted / top, folder / top)
    return entry


def pyright(project: str | Path | None = None) -> int:
    root = project_root(project)
    entry = install_package(TOOLS["pyright"], cache_root())
    node = shutil.which("node")
    if node is None:
        raise VerificationError("pyright runs on Node.js, which is not on PATH.")
    result = subprocess.run([node, str(entry), "-p", str(root / "pyrightconfig.json")], cwd=root, check=False)
    if result.returncode == 0:
        print(f"PASS pyright {TOOLS['pyright'].version} with pyrightconfig.json: no type errors.")
    return result.returncode


def run_pyright(args) -> int:
    return pyright(args.project_path)


# Ratchet: the percentage of statements in the tooling that the unit tests execute today. The number may only go up.
# Modules that need Unity, child processes or hardware (verification, launch, peers, golden, ...) stay at 0 offline.
COVERAGE_FLOOR = 25
COVERED_SOURCES = "Scripts/capsule,Scripts/CI"


def python_coverage(project: str | Path | None = None) -> int:
    root = project_root(project)
    env = python_env()
    data = cache_root() / "coverage" / "coverage.data"
    data.parent.mkdir(parents=True, exist_ok=True)
    quiet = {**os.environ, "PYTHONDONTWRITEBYTECODE": "1"}
    run = subprocess.run(
        [str(venv_executable(env, "coverage")), "run", f"--data-file={data}", f"--source={COVERED_SOURCES}",
         "-m", "unittest", "discover", "-s", "Scripts/tests", "-t", "Scripts"],
        cwd=root, env=quiet, check=False,
    )
    if run.returncode != 0:
        return run.returncode
    report = subprocess.run(
        [str(venv_executable(env, "coverage")), "report", f"--data-file={data}", f"--fail-under={COVERAGE_FLOOR}"],
        cwd=root, check=False,
    )
    if report.returncode == 0:
        print(f"PASS python coverage of {COVERED_SOURCES} is at least {COVERAGE_FLOOR}% (ratchet).")
    return report.returncode


def run_python_coverage(args) -> int:
    return python_coverage(args.project_path)


def actionlint(project: str | Path | None = None) -> int:
    root = project_root(project)
    binary = ensure("actionlint")
    shellcheck = ensure("shellcheck")
    workflows = sorted((root / ".github" / "workflows").glob("*.y*ml"))
    result = subprocess.run([str(binary), "-no-color", "-shellcheck", str(shellcheck)], cwd=root, check=False)
    if result.returncode == 0:
        print(f"PASS actionlint {TOOLS['actionlint'].version} on {len(workflows)} workflow file(s).")
    return result.returncode


def secrets(project: str | Path | None = None) -> int:
    root = project_root(project)
    binary = ensure("gitleaks")
    result = subprocess.run(
        [str(binary), "detect", "--source", str(root), "--redact", "--no-banner", "--exit-code", "1"],
        cwd=root,
        check=False,
    )
    if result.returncode == 0:
        print(f"PASS gitleaks {TOOLS['gitleaks'].version}: no committed secrets in the git history.")
    return result.returncode


def run_actionlint(args) -> int:
    return actionlint(args.project_path)


def run_secrets(args) -> int:
    return secrets(args.project_path)


def register(subparsers) -> None:
    parser = subparsers.add_parser("actionlint", help="Lint GitHub workflows with pinned actionlint and shellcheck")
    parser.add_argument("--project-path", default=None)
    parser.set_defaults(func=run_actionlint)
    parser = subparsers.add_parser("secrets", help="Scan the git history for committed secrets with pinned gitleaks")
    parser.add_argument("--project-path", default=None)
    parser.set_defaults(func=run_secrets)
    parser = subparsers.add_parser("ruff", help="Lint the repository's Python files with pinned ruff and ruff.toml")
    parser.add_argument("--project-path", default=None)
    parser.set_defaults(func=run_ruff)
    parser = subparsers.add_parser("pyright", help="Type-check the Python tools with pinned pyright and pyrightconfig.json")
    parser.add_argument("--project-path", default=None)
    parser.set_defaults(func=run_pyright)
    parser = subparsers.add_parser("python-coverage", help="Run the tooling's unit tests under coverage and enforce the ratchet")
    parser.add_argument("--project-path", default=None)
    parser.set_defaults(func=run_python_coverage)
