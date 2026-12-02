#!/usr/bin/env bash
# Declarative, idempotent branch protection and repository merge-policy setup for `main`.
# Requires GitHub CLI (`gh auth login`) with repository admin privileges.
# Note: Private repositories on GitHub Free may return HTTP 403 for branch protection;
# GitHub Pro / Team / Enterprise or public visibility enables branch protection APIs.
set -euo pipefail

REPO="${1:-marcelo-franceschini/Purrnet-Purrdiction-Technician-public}"
BRANCH="${2:-main}"
# Pass comma-separated required check contexts ONLY after confirming exact names on a green run.
# Example: REQUIRED_CHECKS="PR Title (Conventional Commits),Format and Lint,Static Analysis and Verifier Tests"
REQUIRED_CHECKS="${REQUIRED_CHECKS:-}"

if ! gh auth status >/dev/null 2>&1; then
  echo "ERROR: gh is not authenticated. Run: gh auth login" >&2
  exit 1
fi

echo "Configuring repository merge defaults on $REPO (squash merge + auto-delete branch on merge)..."
gh api -X PATCH "repos/$REPO" \
  -F allow_squash_merge=true \
  -F allow_merge_commit=false \
  -F allow_rebase_merge=false \
  -F delete_branch_on_merge=true \
  -F squash_merge_commit_title=PR_TITLE \
  -F squash_merge_commit_message=PR_BODY >/dev/null

echo "Applying branch protection on $REPO ($BRANCH)..."
if [ -n "$REQUIRED_CHECKS" ]; then
  CHECKS_JSON="$(python3 -B -c "import json,sys; print(json.dumps([c.strip() for c in sys.argv[1].split(',') if c.strip()]))" "$REQUIRED_CHECKS")"
  STATUS_CHECKS_BLOCK="\"required_status_checks\": {\"strict\": true, \"contexts\": $CHECKS_JSON},"
else
  STATUS_CHECKS_BLOCK="\"required_status_checks\": null,"
fi

PAYLOAD="$(cat <<EOF
{
  $STATUS_CHECKS_BLOCK
  "enforce_admins": true,
  "required_pull_request_reviews": {
    "dismiss_stale_reviews": false,
    "require_code_owner_reviews": false,
    "required_approving_review_count": 0
  },
  "restrictions": null,
  "required_linear_history": true,
  "allow_force_pushes": false,
  "allow_deletions": false
}
EOF
)"

if ! gh api -X PUT "repos/$REPO/branches/$BRANCH/protection" \
  -H "Accept: application/vnd.github+json" \
  --input - <<< "$PAYLOAD"; then
  echo "WARN: Failed to apply branch protection (check admin permissions or GitHub plan HTTP 403 on private repos)." >&2
  exit 2
fi

echo "Branch protection applied successfully on $REPO:$BRANCH."
