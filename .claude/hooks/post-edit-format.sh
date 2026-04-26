#!/bin/bash
# Claude Code PostToolUse hook — auto-formats .cs files after Edit/Write tool calls.
# File path is extracted from the JSON payload passed via stdin.
set -uo pipefail

# Read PostToolUse JSON payload from stdin
INPUT=$(cat 2>/dev/null || echo "{}")

# Extract file_path using python3
FILE=$(echo "$INPUT" | python3 -c "
import sys, json
try:
    d = json.load(sys.stdin)
    print(d.get('tool_input', {}).get('file_path', ''))
except Exception:
    pass
" 2>/dev/null || echo "")

# Only process .cs files that exist
[[ -z "$FILE" ]] && exit 0
[[ "$FILE" != *.cs ]] && exit 0
[[ ! -f "$FILE" ]] && exit 0

# Walk up to find the nearest .csproj or .sln
DIR=$(dirname "$FILE")
PROJECT=""
while [[ -n "$DIR" ]]; do
    FOUND=$(find "$DIR" -maxdepth 1 \( -name "*.csproj" -o -name "*.sln" \) 2>/dev/null | head -1)
    if [[ -n "$FOUND" ]]; then
        PROJECT="$FOUND"
        break
    fi
    PARENT=$(dirname "$DIR")
    [[ "$PARENT" == "$DIR" ]] && break
    DIR="$PARENT"
done

[[ -z "$PROJECT" ]] && exit 0

dotnet format "$PROJECT" --include "$FILE" --no-restore 2>/dev/null || true
exit 0
