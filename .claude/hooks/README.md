# Hooks

This folder contains two types of automation hooks — Claude Code hooks that run automatically during AI-assisted development, and a Git pre-commit hook that protects the repo for all developers.

---

## How the Two Types Differ

| Type | When It Runs | Who Triggers It | Installation |
|------|-------------|-----------------|--------------|
| **Claude Code hook** | On every Edit, Write, or Bash tool call Claude makes | Claude Code (the AI) | Automatic — configured in `.claude/settings.json` |
| **Git hook** | On every `git commit` | Any developer | Manual — copy to `.git/hooks/` once per working copy |

---

## Claude Code Hooks

These are wired in `.claude/settings.json` and run automatically. No setup needed.

### `pre-bash-guard.sh`

**Trigger:** Before every `Bash` tool call Claude makes (PreToolUse).

**What it does:** Intercepts potentially destructive shell commands before they execute and blocks them with exit code 2. If blocked, Claude sees the error and must get explicit user confirmation before proceeding.

**Blocked operations:**
- `git push --force` / `git push -f` — force pushes rewrite shared history
- `git reset --hard` — discards uncommitted work irreversibly
- `git checkout -- <file>` — discards unstaged changes
- `git clean -f` — permanently deletes untracked files
- `rm -rf` outside of safe directories (`node_modules`, `bin`, `obj`, `TestResults`, `.vs`, `/tmp`)

**Why it matters:** Claude can occasionally make mistakes under ambiguous instructions. This hook provides a hard safety layer that catches the worst outcomes — lost work, rewritten branch history — before they happen.

---

### `post-edit-format.sh`

**Trigger:** After every `Edit` or `Write` tool call Claude makes to a `.cs` file (PostToolUse).

**What it does:** Locates the nearest `.csproj` or `.sln` file by walking up the directory tree, then runs `dotnet format --include <file> --no-restore` to format only the file that was just modified.

**Benefits:**
- Claude's generated code is always formatted to project standards, even when it forgets
- Eliminates the need to run `dotnet format` before committing
- Uses `--include` scoping so only the touched file is formatted — fast, not the whole solution

**Requirements:** `dotnet format` must be available (it ships with the .NET SDK). Python 3 must be installed (used for JSON parsing from Claude Code's hook payload).

---

## Git Pre-Commit Hook

### `pre-commit-antipattern.sh`

**Trigger:** Every `git commit` — runs for any developer on the team, not just Claude.

**What it does:** Scans staged `.cs` file diffs for five anti-patterns and blocks the commit if any are found. Only checks lines added in the diff (`+` lines), so it never flags existing code you didn't touch.

**Anti-patterns it catches:**

| Pattern | Why It's Blocked |
|---------|-----------------|
| `DateTime.Now` / `DateTime.UtcNow` | Not injectable or testable — use `TimeProvider` |
| `new HttpClient()` | Socket exhaustion — use `IHttpClientFactory` |
| `async void` | Exceptions are silently swallowed — use `async Task` |
| `.Result` / `.Wait()` / `.GetResult()` | Sync-over-async risks deadlock in ASP.NET Core |
| `Guid.NewGuid()` | Random GUID hurts DB index performance — use `Guid.CreateVersion7()` |

**Installation (one time per working copy):**

```bash
cp .claude/hooks/pre-commit-antipattern.sh .git/hooks/pre-commit
chmod +x .git/hooks/pre-commit
```

`.git/hooks/` is never committed to the repo, so each developer must run this once after cloning. Consider adding it to your team onboarding checklist.

**Override when justified:**

```bash
git commit --no-verify
```

Use sparingly — the hook exists for a reason.

---

## Adding More Hooks

To add a new Claude Code hook:
1. Create the script in this folder
2. Register it in `.claude/settings.json` under `PreToolUse` or `PostToolUse` with the appropriate tool matcher

To add a new git hook:
1. Create the script in this folder
2. Document the install command here
3. The hook does not self-install — developers must copy it manually
