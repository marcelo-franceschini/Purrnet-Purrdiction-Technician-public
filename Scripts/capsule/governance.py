"""Merge policy and branch protection for the repository (port of apply-branch-protection.sh).

Declarative and idempotent. First the repository merge defaults are set (squash merge only,
branches deleted on merge), then branch protection is applied to the branch: strict required
status checks (optional), enforced for admins, zero approving reviews, linear history, no force
pushes and no deletions. Requires the GitHub CLI (`gh auth login`) with repository admin rights.

Private repositories on GitHub Free may answer HTTP 403 to the branch protection API; GitHub Pro,
Team or Enterprise, or a public repository, enables it.

Stdlib only, Python 3.10+.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
from pathlib import Path
from typing import Any
from urllib.parse import urlsplit

PROJECT_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_BRANCH = "main"
REQUIRED_CHECKS_ENV = "REQUIRED_CHECKS"

_NAME_PART = re.compile(r"[A-Za-z0-9_.-]+")
_SCP_REMOTE = re.compile(r"(?:[^@/]+@)?[^:/]+:(?P<path>[^/].*)")
_MERGE_DEFAULTS = [
    "-F", "allow_squash_merge=true",
    "-F", "allow_merge_commit=false",
    "-F", "allow_rebase_merge=false",
    "-F", "delete_branch_on_merge=true",
    "-F", "squash_merge_commit_title=PR_TITLE",
    "-F", "squash_merge_commit_message=PR_BODY",
]


class GovernanceError(RuntimeError):
    """A governance step failed. exit_code is the status the shell script returned for it."""

    def __init__(self, message: str, exit_code: int = 1) -> None:
        super().__init__(message)
        self.exit_code = exit_code


def repo_from_remote_url(url: str) -> str | None:
    """Return OWNER/REPO for an https, ssh:// or scp-style (git@host:owner/repo.git) remote URL."""
    url = url.strip()
    if "://" in url:
        try:
            path = urlsplit(url).path
        except ValueError:
            return None
    else:
        match = _SCP_REMOTE.fullmatch(url)
        if match is None:
            return None
        path = match.group("path")
    parts = path.strip("/").split("/")
    if len(parts) != 2:
        return None
    owner, name = parts
    if name.endswith(".git"):
        name = name[: -len(".git")]
    if _NAME_PART.fullmatch(owner) is None or _NAME_PART.fullmatch(name) is None:
        return None
    return f"{owner}/{name}"


def infer_repo(root: Path = PROJECT_ROOT) -> str:
    """OWNER/REPO of the `origin` remote of the checkout that contains these tools."""
    try:
        result = subprocess.run(
            ["git", "-C", str(root), "remote", "get-url", "origin"],
            stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, encoding="utf-8", errors="replace", check=False,
        )
    except OSError:
        result = None
    repo = repo_from_remote_url(result.stdout) if result is not None and result.returncode == 0 else None
    if repo is None:
        raise GovernanceError(
            "ERROR: cannot infer OWNER/REPO from git remote 'origin'; pass the repository as the first argument.")
    return repo


def _exit_status(returncode: int) -> int:
    """Shell-style exit status: a child killed by signal N reports 128 + N."""
    return 128 - returncode if returncode < 0 else returncode


def _split_checks(text: str) -> list[str]:
    return [name.strip() for name in text.split(",") if name.strip()]


def _resolve_contexts(required_checks: list[str] | None) -> list[str] | None:
    """None: no required status checks. A list, even an empty one: strict checks with exactly those contexts."""
    if required_checks is None:
        raw = os.environ.get(REQUIRED_CHECKS_ENV, "")
        return _split_checks(raw) if raw else None
    return [name.strip() for name in required_checks if name.strip()]


def _protection_payload(contexts: list[str] | None) -> dict[str, Any]:
    status_checks = None if contexts is None else {"strict": True, "contexts": contexts}
    return {
        "required_status_checks": status_checks,
        "enforce_admins": True,
        "required_pull_request_reviews": {
            "dismiss_stale_reviews": False,
            "require_code_owner_reviews": False,
            "required_approving_review_count": 0,
        },
        "restrictions": None,
        "required_linear_history": True,
        "allow_force_pushes": False,
        "allow_deletions": False,
    }


def apply_branch_protection(repo: str, branch: str = "main", required_checks: list[str] | None = None) -> None:
    """Set merge defaults on `repo` and protect `branch` through the gh CLI.

    `required_checks` names the status check contexts that must pass. When it is None the
    REQUIRED_CHECKS environment variable (comma-separated) is used; unset or empty means no
    required checks. A list, even an empty one, enables strict checks with exactly those contexts.

    Progress and the shell script's ERROR/WARN lines go to the console as before. Failures raise
    GovernanceError, whose exit_code matches the shell script's exit status.
    """
    if not repo:
        raise GovernanceError("repository is required (OWNER/REPO)", 1)
    branch = branch or DEFAULT_BRANCH
    contexts = _resolve_contexts(required_checks)

    if not _gh_authenticated():
        print("ERROR: gh is not authenticated. Run: gh auth login", file=sys.stderr)
        raise GovernanceError("gh is not authenticated", 1)

    print(f"Configuring repository merge defaults on {repo} (squash merge + auto-delete branch on merge)...",
          flush=True)
    patch = subprocess.run(
        ["gh", "api", "-X", "PATCH", f"repos/{repo}", *_MERGE_DEFAULTS],
        stdout=subprocess.DEVNULL, check=False,
    )
    if patch.returncode != 0:
        # gh has already reported the reason on stderr; the shell script stopped here with gh's status.
        raise GovernanceError(f"merge defaults not set on {repo} (gh exit {patch.returncode})",
                              _exit_status(patch.returncode))

    print(f"Applying branch protection on {repo} ({branch})...", flush=True)
    # The shell fed the payload through a here-string, which appends a trailing newline.
    body = json.dumps(_protection_payload(contexts)) + "\n"
    put = subprocess.run(
        ["gh", "api", "-X", "PUT", f"repos/{repo}/branches/{branch}/protection",
         "-H", "Accept: application/vnd.github+json", "--input", "-"],
        input=body.encode("utf-8"), check=False,
    )
    if put.returncode != 0:
        print("WARN: Failed to apply branch protection (check admin permissions or GitHub plan HTTP 403 on private repos).",
              file=sys.stderr)
        raise GovernanceError(f"branch protection not applied on {repo}:{branch}", 2)

    print(f"Branch protection applied successfully on {repo}:{branch}.", flush=True)


def _gh_authenticated() -> bool:
    """`gh auth status` succeeds. A missing gh executable counts as not authenticated, as in the shell."""
    try:
        result = subprocess.run(["gh", "auth", "status"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                check=False)
    except OSError:
        return False
    return result.returncode == 0


def run(args: argparse.Namespace) -> int:
    try:
        repo = args.repo or infer_repo()
    except GovernanceError as exc:
        print(exc, file=sys.stderr)
        return exc.exit_code
    # An empty --required-checks counts as unset, just as an empty REQUIRED_CHECKS does.
    checks = _split_checks(args.required_checks) if args.required_checks else None
    try:
        apply_branch_protection(repo, args.branch or DEFAULT_BRANCH, checks)
    except GovernanceError as exc:
        return exc.exit_code
    return 0


def register(subparsers: Any) -> None:
    parser = subparsers.add_parser(
        "protect-branch",
        help="apply merge defaults and branch protection to a GitHub repository (gh, admin rights)",
        description=(
            "Declarative, idempotent merge policy and branch protection via the GitHub CLI. "
            "Requires `gh auth login` with repository admin rights."
        ),
    )
    parser.add_argument("repo", nargs="?", default=None, metavar="OWNER/REPO",
                        help="repository (default: inferred from git remote origin)")
    parser.add_argument("--branch", default=DEFAULT_BRANCH,
                        help=f"branch to protect (default: {DEFAULT_BRANCH})")
    parser.add_argument("--required-checks", default=None, metavar="NAMES",
                        help="comma-separated status check names that must pass (default: REQUIRED_CHECKS "
                             "environment variable, else none); use only names confirmed on a green run")
    parser.set_defaults(func=run)
