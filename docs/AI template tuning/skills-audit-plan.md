# Skills Audit Plan

## Purpose

This document describes the process for validating that the `.claude/skills/` files accurately guide an AI to produce correct, idiomatic code for this template. Skills are only useful if they produce the right output — this plan is how we find out where they fail.

The process is a live-fire exercise: design a realistic new module, let an AI implement it using only the skills and the codebase, then audit the result to find gaps. Each gap becomes either a skill fix or evidence of AI hallucination. Over multiple audit cycles, the skills converge on a state where a fresh AI session can implement a production-quality module without any guidance beyond what the skills provide.

---

## The Four Phases

### Phase 1 — Write the Module Specification

**Goal:** Produce a requirements document that describes a new module completely in business terms — with enough detail to drive a full implementation, but without prescribing how to write the code.

**Who does this:** The human (or human + AI in a planning session).

**What goes into the spec:**

- **Domain context** — what business problem this module solves, what it owns
- **Aggregates** — the key entities, their fields, their invariants and business rules
- **Endpoints** — method, route, request shape, response shape (described as a BFF would call them, not as implementation)
- **Integration events emitted** — what the module announces to the outside world and why
- **Integration events received** — what the module caches from other modules, and the cache fields it needs
- **Out-of-scope** — explicitly state what the module does NOT do

**What deliberately stays out of the spec:**

- Base classes (`SoftDeletableEntity`, `IAggregateRoot`, etc.)
- Pattern names (ECST, outbox, cache projection, etc.)
- Implementation details of any kind

The spec should read like a product requirements doc, not a technical spec. A developer who had never seen this codebase could read it and understand the problem domain. The skills handle everything else.

**Output:** A markdown file stored alongside the module requirements, e.g., `docs/audits/{ModuleName}-spec.md`.

---

### Phase 2 — Blind Implementation

**Goal:** Have a fresh AI session implement the module end-to-end using only the spec, the skill files, and the template codebase. No guidance from the human, no cross-referencing the sample modules for copy-paste.

**Who does this:** A fresh Claude Code session (no context from the planning session).

**Setup instructions given to the AI:**

> "Implement the `{Module}` module described in `docs/audits/{ModuleName}-spec.md`. Use the skill files in `.claude/skills/` for all implementation patterns. You may read the sample modules (SampleOrders, SampleSales) to verify you are following patterns correctly, but do not copy from them directly — treat them as reference only. When a skill exists for something you are about to implement, invoke it. If you are unsure how to do something and no skill covers it, note it explicitly rather than guessing."

**What the AI produces:**

- All domain entities, value objects, repository interfaces
- All commands, queries, handlers, validators
- All EF configurations and a migration
- All endpoints
- Integration event classes
- Integration event handlers (ECST cache or process trigger)
- Domain event handlers
- Unit tests (domain + application)
- Integration tests (endpoint tests + event flow tests)

**What we observe:**

- Which skills the AI invoked
- Which skills it skipped (should have used but didn't)
- Where it produced code that contradicts a skill
- Where it invented patterns not in any skill (hallucinations)
- Where it got stuck or made a judgment call without skill guidance

**Output:** The implemented module code + any notes the AI logged about uncertainty.

---

### Phase 3 — Validation and Gap Analysis

**Goal:** Systematically find every place the AI's output diverges from what the skill files say should happen, and classify each divergence.

**Who does this:** Human (and/or AI using the audit skills).

**Step 1 — Run the verification pipeline**

Invoke the `verification` skill:
- `dotnet build` — zero errors
- All unit tests pass
- All integration tests pass (if wired up)
- Convention checks pass (no `Guid.NewGuid()`, no braceless if-statements, etc.)

**Step 2 — Code review using the checklist**

Invoke the `code-review-checklist` skill and go through every item against the generated code.

**Step 3 — Produce the gap log**

For every deviation found, log it with this classification:

| Gap Type | Definition | Example |
|----------|------------|---------|
| **Missing guidance** | A scenario the AI needed to handle but no skill covered | The skill doesn't explain what to do when an aggregate has two cache projections from different modules |
| **Ambiguous guidance** | A skill said something vague enough that the AI interpreted it incorrectly | "Use `Ref{EntityName}Id`" without clarifying that this prefix applies only to cache entities, not domain entities |
| **Wrong guidance** | A skill contained incorrect information that the AI followed faithfully and it broke something | A code example used the wrong base class |
| **Hallucination** | The AI invented a pattern not present in any skill or the template codebase | AI used a `[FromRoute]` attribute that doesn't match the endpoint pattern |
| **Skill not invoked** | The AI should have used a skill but didn't, and produced worse code as a result | Wrote an outbox job without invoking `outbox-inbox`, got the constructor args wrong |

**Output:** A gap log document stored at `docs/audits/{ModuleName}-gap-log.md`.

---

### Phase 4 — Remediate the Skills

**Goal:** Fix every gap found in Phase 3 so that the next AI session running against the same or similar spec produces correct output without human intervention.

**Who does this:** Human reviewing gap log + AI updating skills.

**Process:**

1. For each **Missing guidance** gap: add the missing scenario to the relevant skill (or create a new skill if the scenario is broad enough)
2. For each **Ambiguous guidance** gap: rewrite the ambiguous rule to be unambiguous — add a concrete example, a "NOT like this" counterexample, or a clarifying bullet
3. For each **Wrong guidance** gap: correct the skill. If the skill is wrong in a subtle way, add a note explaining why the incorrect-looking pattern is wrong
4. For each **Hallucination** gap: determine whether the AI lacked guidance (→ add it to a skill) or simply hallucinated despite correct guidance (→ no skill change needed, but note it)
5. For each **Skill not invoked** gap: consider whether the CLAUDE.md skills table needs a clearer task-to-skill mapping, or whether the skill's `description` frontmatter needs to be more specific so Claude routes to it correctly

**Verification of fixes:** Re-run Phase 2 against the same spec in a fresh session. All gaps from the original run should produce correct output now.

**Output:** Updated skill files + a remediation summary noting which gaps were fixed and how.

---

## What Module to Use

For the first audit cycle, the module spec should be designed to exercise as many skills as possible in a single pass. The target skill coverage is:

| Skill | Feature that exercises it |
|-------|--------------------------|
| `domain-modeling` | Aggregate root with child entities and business rules |
| `soft-delete` | Archive / deactivate action on the aggregate |
| `ef-core-patterns` | Full EF configuration including value objects and indexes |
| `migration-workflow` | Generating and applying the initial migration |
| `endpoint` | 4-5 endpoints covering GET, POST, PUT, DELETE |
| `error-handling` | Domain errors that surface through the full stack |
| `integration-event` | 2 events emitted (one ECST, one process trigger) |
| `cross-module-cache` | 1 cache projection received from another module |
| `outbox-inbox` | The three background job classes for the new module |
| `logging-observability` | Structured logging in all handlers |
| `conventions` | Full identity, naming, and EF convention compliance |
| `testing-integration` | Endpoint integration tests with cleanup pattern |
| `testing-event-flow` | Producer test for one emitted event |
| `verification` | Full pipeline run at the end |

The sample modules (SampleOrders, SampleSales) should NOT be the audit target. Use a fresh domain that does not exist anywhere in the codebase.

---

## Expected Outcomes

### After the First Audit Cycle

- A gap log that reveals which skills have missing, ambiguous, or incorrect guidance
- Specific skill updates that tighten the patterns
- Possibly 1-2 new skills if the module exposed patterns not yet documented
- Confidence that the core patterns (entity creation, endpoint wiring, EF config) are solid

### After Two or Three Audit Cycles

- Skills stable enough that a fresh AI session can implement a complete module with no more than minor corrections needed
- A library of audit specs that can be used for regression testing after any skill change (re-run the spec, check the output didn't regress)

### Long-Term

The skills become self-validating: any time a skill is updated, a spec-driven implementation test can verify the update didn't introduce regressions. The audit plan is the test harness for the skills system itself.

---

## File Locations

| Artifact | Location |
|----------|----------|
| This plan | `docs/development/skills-audit-plan.md` |
| Module specs (Phase 1 output) | `docs/audits/{ModuleName}-spec.md` |
| Gap logs (Phase 3 output) | `docs/audits/{ModuleName}-gap-log.md` |
| Skill files being audited | `.claude/skills/*/SKILL.md` |
| Skills reference table | `CLAUDE.md` → Skills Reference section |
