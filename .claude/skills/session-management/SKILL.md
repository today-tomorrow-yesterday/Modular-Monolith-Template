---
name: session-management
description: Use at the start or end of a work session — loads prior context from handoff file, and captures completed work and learnings when wrapping up
---

# Session Management

## Concept

Claude's context resets between sessions. The handoff system prevents losing progress — a structured `.claude/handoff.md` file captures what was done, what's pending, and what was learned. Load it at session start; update it at session end.

---

## Session Start Protocol

When beginning work, run this sequence before touching any code:

**Step 1 — Load handoff file:**
```
Read: .claude/handoff.md
```
If it doesn't exist, skip to Step 3.

**Step 2 — Scan memory:**
Read `C:\Users\trerh\.claude-udig\projects\X--SES-223-MM-template\memory\MEMORY.md` for project-specific rules and feedback.

**Step 3 — Confirm context to the user:**
```
Picking up from: [last task completed]
Pending: [pending items from handoff]
Ready to: [what we'll work on now]
```

---

## Session End Protocol (Wrap-Up)

When the user signals the end of a session ("that's all", "wrap up", "done for now", "pick this up later"), run this sequence:

**Step 1 — Summarize completed work** (with file paths)

**Step 2 — Check for uncommitted changes:**
```bash
git status
```

**Step 3 — Write the handoff file**

**Step 4 — Capture learnings** to auto-memory if anything non-obvious was discovered

**Step 5 — Confirm wrap-up to user**

---

## Handoff File Format

**File:** `.claude/handoff.md` (always overwrite — only current state matters)

```markdown
# Session Handoff

## Completed
- [x] Added `CreateProduct` command handler — `src/Modules/SampleSales/Application/Products/CreateProduct/`
- [x] Added FluentValidation validator for the same command
- [x] Added integration test — `src/Modules/SampleSales/test/Application.Tests/Products/CreateProductCommandHandlerTests.cs`
- [x] Verified: build passes, tests pass

## Pending
- [ ] Add `UpdateProduct` command — same pattern as CreateProduct; UpdateProductCommand → UpdateProductCommandHandler → validator → endpoint
- [ ] Wire `ProductUpdated` integration event in `SampleSales.Presentation`
- [ ] Add integration test for the update flow

## Learned
- EF global query filter for soft delete requires `.HasQueryFilter(o => o.DeletedAt == null)` in the entity configuration — easy to forget on new aggregates
- `VersionedJsonConverter<T>` must be applied in `IEntityTypeConfiguration`, not on the entity property directly

## Context
- Branch: feature/product-management
- Last commit: "Add CreateProduct command handler and tests"
- Uncommitted: none
- Build: passing
- Tests: passing (42/42)
```

---

## Trigger Phrases

**Explicit end-of-session signals:**
- "wrap up", "that's all for now", "I'm done", "save progress", "let's stop here"
- "end of session", "handoff", "pick this up tomorrow", "we'll continue later"

**Implicit signals:**
- User says "good enough for now" after completing a feature
- User thanks you and goes quiet after a milestone
- User asks "where did we leave off?" at the start of a new message

---

## What to Capture in "Learned"

Only non-obvious discoveries worth remembering across sessions:

**Yes:**
- EF configuration gotchas specific to this schema
- Integration event ordering constraints
- Unexpected behavior in a library or framework
- Why a particular design decision was made (decision rationale)
- Workarounds for specific bugs

**No:**
- Standard patterns already in the skills or CLAUDE.md
- What files were edited (git log covers this)
- Temporary debugging steps

---

## Rules

1. **Always load handoff before writing code** — don't repeat completed work or contradict prior decisions
2. **Write handoff at every natural stopping point** — not just at the literal end; if switching context, write a mid-session handoff first
3. **Handoff overwrites previous** — never append; only current state matters
4. **Pending items must be actionable** — include what, where, and how (not just "fix the bug")
5. **File paths in completed items** — vague entries ("worked on orders module") are useless after context reset
6. **Commit status always included** — so next session knows whether to commit or continue

---

## Checklist (End of Session)

- [ ] Completed items listed with specific file paths
- [ ] Pending items described with enough context to resume without re-reading this conversation
- [ ] "Learned" captures any non-obvious discoveries
- [ ] Branch name and commit status recorded
- [ ] Build and test status recorded
- [ ] Handoff file written to `.claude/handoff.md`
- [ ] Any new learnings saved to auto-memory if they apply to future projects
