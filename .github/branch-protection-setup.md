# Branch Protection Setup

Configure these rules on the `main` branch in GitHub Settings → Branches → Branch protection rules.

## Required Settings

### Rule: `main`

| Setting | Value |
|---------|-------|
| **Require a pull request before merging** | Enabled |
| Required approving reviews | 1 |
| Dismiss stale pull request approvals when new commits are pushed | Enabled |
| **Require status checks to pass before merging** | Enabled |
| Require branches to be up to date before merging | Enabled |
| Required status check: `build-test` | **Must be selected** |
| **Require conversation resolution before merging** | Enabled |
| **Do not allow bypassing the above settings** | Recommended |

### What This Enforces

1. **No direct pushes to main** — all changes go through PRs
2. **Tests must pass** — the `build-test` job (build + 231 unit/architecture tests) must succeed
3. **Code review required** — at least 1 approving review
4. **Fresh reviews** — stale approvals are dismissed when new commits are pushed
5. **Branch must be up to date** — PR branch must be rebased on latest main

### GitHub CLI Setup (Alternative)

If you have `gh` installed:

```bash
gh api repos/{owner}/{repo}/branches/main/protection -X PUT \
  --input - <<'EOF'
{
  "required_status_checks": {
    "strict": true,
    "contexts": ["build-test"]
  },
  "enforce_admins": false,
  "required_pull_request_reviews": {
    "required_approving_review_count": 1,
    "dismiss_stale_reviews": true
  },
  "restrictions": null
}
EOF
```

### Secrets Required

Add these in Settings → Secrets and variables → Actions:

| Secret | Purpose |
|--------|---------|
| `ENCRYPTION_KEY` | AES-256 key for `[SensitiveData]` attribute (base64) |
| `AWS_ACCESS_KEY_ID` | ECR push (Docker image builds) |
| `AWS_SECRET_ACCESS_KEY` | ECR push |
| `AWS_REGION` | AWS region for ECR |
