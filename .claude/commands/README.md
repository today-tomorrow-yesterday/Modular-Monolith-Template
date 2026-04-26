# Commands

Slash commands are workflow shortcuts for Claude Code. Type `/command-name` in the chat prompt and Claude executes the full workflow described in the corresponding `.md` file — no need to type out multi-step instructions each time.

Commands live here as `.md` files. Each file defines what the command does, when to use it, and how Claude should behave when it runs.

---

## How to Use

Type the command name in the Claude Code prompt with a leading slash:

```
/verify
/build-fix
/new-module Orders
/migration AddOrderLineQuantityIndex
```

Some commands accept arguments (passed via `$ARGUMENTS` in the file). Others are self-contained and take no input.

---

## Available Commands

### `/verify`

**File:** `verify.md`

Runs the full quality gate before committing or opening a PR. Executes in sequence:

1. `dotnet build` — fails fast on compiler errors
2. `dotnet test` — runs the full test suite
3. Convention scan — checks for `Guid.NewGuid()`, missing curly braces, missing `.WithName()` on endpoints, `OwnsOne`/`ToJson` on JSONB columns, and other project-specific anti-patterns via the `verification` and `conventions` skills
4. Reports a pass/fail summary with any issues found

**When to use:** Before every commit or PR. Also useful after a large refactor to catch regressions.

---

### `/build-fix`

**File:** `build-fix.md`

Autonomously resolves build errors in a bounded loop (max 5 iterations). Useful when you've made a structural change (renamed a type, added an interface method, changed a constructor signature) that broke multiple files.

**Loop behavior:**
- Reads `dotnet build` output each iteration
- Categorizes errors by type (missing reference, type mismatch, API change, nullability, ambiguous call)
- Applies targeted fixes and rebuilds
- Exits immediately if no progress is made between iterations (not stuck in a loop)
- Exits immediately if new failures appear that weren't in the original set (regression detection)

**When to use:** After renaming/moving types, updating interface contracts, or resolving dependency conflicts that cause a cascade of compiler errors.

---

### `/health-check`

**File:** `health-check.md`

Produces a graded 8-dimension codebase report card. Each dimension gets a score (Green / Yellow / Red) with specific findings.

**Dimensions assessed:**
1. Build health — compiler errors and warnings via Roslyn MCP `get_diagnostics`
2. Code quality — anti-patterns via `detect_antipatterns`, dead code via `find_dead_code`
3. Architecture integrity — module boundary violations via `detect_circular_dependencies` and `get_project_graph`
4. Test coverage — handler and entity coverage via `get_test_coverage_map`
5. Package health — outdated or vulnerable packages via `dotnet list package`
6. Convention compliance — project-specific patterns (Guid v7, curly braces, endpoint naming)
7. Security posture — quick scan of auth config, hardcoded secrets, CORS settings
8. Documentation — XML doc coverage on public APIs

**When to use:** Sprint reviews, before a major release, or when onboarding to assess the state of the codebase.

---

### `/security-scan`

**File:** `security-scan.md`

Six-layer security audit tailored to this template's stack.

**Layers:**
1. Vulnerable packages — `dotnet list package --vulnerable`
2. Hardcoded secrets — scans for connection strings, API keys, and tokens in source files
3. OWASP Top 10 — SQL injection, XSS, CSRF, insecure deserialization checks
4. Authentication and authorization — verifies JWT config, endpoint protection, permission policies
5. CORS and security headers — checks for wildcard origins and missing HSTS/CSP
6. Sensitive data — verifies `[SensitiveData]` attribute usage and logging hygiene

**When to use:** Before deploying to production, after adding a new external dependency, or as part of a security review cycle.

---

### `/new-module [ModuleName]`

**File:** `new-module.md`

Scaffolds a complete new module following the exact structure of `SampleOrders` and `SampleSales`. Pass the module name as the argument (PascalCase, singular).

**What it creates:**
- `Domain/` — entity stubs, repository interfaces, domain events
- `Application/` — command and query handler stubs with validators
- `Infrastructure/` — DbContext, EF entity configuration, repository implementations, module registration
- `Presentation/` — endpoint stubs, integration event handler stubs
- `IntegrationEvents/` — event contract stubs
- `test/Domain.Tests/` and `test/Application.Tests/` — test project stubs with example tests
- Registers the module in the host project(s)

**Example:**
```
/new-module Billing
```

**When to use:** Starting any new business domain. Never create module structure by hand — conventions must be exact.

---

### `/migration [MigrationName]`

**File:** `migration.md`

Safe four-step migration workflow that prevents common EF Core migration mistakes.

**Steps:**
1. `dotnet ef migrations add <Name>` — generates the migration
2. Reviews the generated SQL — checks for destructive operations (DROP COLUMN, DROP TABLE), missing indexes, and `deleted_at` filter on soft-delete tables
3. Prompts for explicit confirmation before applying
4. `dotnet ef database update` — applies the migration

**Why not just run the commands directly?** Migration mistakes are hard to reverse in production. The review step catches missing indexes and dangerous schema changes before they're applied.

**Example:**
```
/migration AddOrderLineQuantityIndex
```

**When to use:** Every time you need to add or modify database schema.

---

### `/wrap-up`

**File:** `wrap-up.md`

End-of-session workflow that writes a handoff document so the next session picks up exactly where this one left off.

**What it does:**
1. Summarizes work completed this session (from git diff and recent commits)
2. Lists any in-progress items or blocked decisions
3. Notes any important context that isn't obvious from the code
4. Writes `.claude/handoff.md` — a structured document read by `/session-start`

**When to use:** At the end of every working session, especially before handing off to another developer or before a long break.

---

### `/session-start`

**File:** `session-start.md`

Start-of-session workflow that restores context from the previous session.

**What it does:**
1. Reads `.claude/handoff.md` if it exists
2. Reads memory files from the auto-memory system
3. Shows recent commits and current branch state
4. Summarizes where the team left off and what's next

**When to use:** At the start of any session, especially after a break or context switch.

---

## Adding New Commands

Create a new `.md` file in this folder. Claude Code discovers commands automatically from the `.claude/commands/` directory. The file name (without `.md`) becomes the slash command.

Recommended file structure:

```markdown
## What
One-sentence description of what this command does.

## When to Use
Describe the scenarios that call for this command.

## How
Step-by-step instructions for Claude to follow.
```
