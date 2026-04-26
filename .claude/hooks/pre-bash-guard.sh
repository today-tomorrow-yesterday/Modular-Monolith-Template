#!/bin/bash
# Claude Code PreToolUse hook — blocks destructive Bash operations.
# Reads the command from CLAUDE_TOOL_INPUT (set by Claude Code).
set -uo pipefail

COMMAND="${CLAUDE_TOOL_INPUT:-}"
[[ -z "$COMMAND" ]] && exit 0

# Block force pushes
if echo "$COMMAND" | grep -qE 'git push.*(--force|-f\b)'; then
    echo "BLOCKED: Force push is not allowed without explicit user confirmation." >&2
    exit 2
fi

# Block hard resets
if echo "$COMMAND" | grep -qE 'git reset --hard'; then
    echo "BLOCKED: git reset --hard discards uncommitted changes. Get explicit user confirmation first." >&2
    exit 2
fi

# Block git checkout -- (discard unstaged changes)
if echo "$COMMAND" | grep -qE 'git checkout --\s'; then
    echo "BLOCKED: git checkout -- discards changes. Get explicit user confirmation first." >&2
    exit 2
fi

# Block git clean -f (delete untracked files)
if echo "$COMMAND" | grep -qE 'git clean -f'; then
    echo "BLOCKED: git clean -f deletes untracked files. Get explicit user confirmation first." >&2
    exit 2
fi

# Block rm -rf outside safe directories
if echo "$COMMAND" | grep -qE 'rm -rf'; then
    if echo "$COMMAND" | grep -qE 'rm -rf.*(node_modules|[/\\]bin[/\\]?|[/\\]obj[/\\]?|TestResults|\.vs|/tmp)'; then
        exit 0
    fi
    echo "BLOCKED: Recursive deletion outside safe directories (node_modules, bin, obj, TestResults). Confirm with user first." >&2
    exit 2
fi

exit 0
