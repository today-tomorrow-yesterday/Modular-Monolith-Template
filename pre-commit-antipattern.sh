#!/bin/bash
# Git pre-commit hook — blocks common .NET anti-patterns before they enter the repo.
#
# Install:
#   cp .claude/hooks/pre-commit-antipattern.sh .git/hooks/pre-commit
#   chmod +x .git/hooks/pre-commit
#
# Override when justified: git commit --no-verify

set -uo pipefail

ERRORS=0

# Only check staged .cs files
STAGED=$(git diff --cached --name-only --diff-filter=ACM 2>/dev/null | grep '\.cs$' || true)
[[ -z "$STAGED" ]] && exit 0

for FILE in $STAGED; do
    [[ ! -f "$FILE" ]] && continue

    # DateTime.Now / DateTime.UtcNow — use TimeProvider
    if git diff --cached "$FILE" | grep '^+' | grep -v '^+++' | grep -qE 'DateTime\.(Now|UtcNow)'; then
        echo "ERROR [$FILE] DateTime.Now/UtcNow — inject TimeProvider instead" >&2
        ERRORS=$((ERRORS + 1))
    fi

    # new HttpClient() — use IHttpClientFactory
    if git diff --cached "$FILE" | grep '^+' | grep -v '^+++' | grep -qE 'new HttpClient\(\)'; then
        echo "ERROR [$FILE] new HttpClient() — register a typed client via IHttpClientFactory" >&2
        ERRORS=$((ERRORS + 1))
    fi

    # async void — use async Task
    if git diff --cached "$FILE" | grep '^+' | grep -v '^+++' | grep -qE 'async void '; then
        echo "ERROR [$FILE] async void — use async Task instead (exceptions are swallowed)" >&2
        ERRORS=$((ERRORS + 1))
    fi

    # Sync-over-async
    if git diff --cached "$FILE" | grep '^+' | grep -v '^+++' | grep -qE '\.(Result|Wait\(\)|GetAwaiter\(\)\.GetResult\(\))'; then
        echo "ERROR [$FILE] Sync-over-async (.Result / .Wait / .GetResult) — await instead" >&2
        ERRORS=$((ERRORS + 1))
    fi

    # Guid.NewGuid() — use Guid.CreateVersion7()
    if git diff --cached "$FILE" | grep '^+' | grep -v '^+++' | grep -qE 'Guid\.NewGuid\(\)'; then
        echo "ERROR [$FILE] Guid.NewGuid() — use Guid.CreateVersion7() (time-ordered, better DB perf)" >&2
        ERRORS=$((ERRORS + 1))
    fi
done

if [[ $ERRORS -gt 0 ]]; then
    echo "" >&2
    echo "Pre-commit blocked: $ERRORS anti-pattern(s) detected." >&2
    echo "Fix the issues above, or use 'git commit --no-verify' to override." >&2
    exit 1
fi

exit 0
