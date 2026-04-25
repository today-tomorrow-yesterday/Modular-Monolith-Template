# New Module Playbook

> **Purpose:** Systematic process for designing and implementing any new module in the modular monolith. Follow this every time a new module is needed. The design session happens with AI assistance but is human-driven. The implementation session is AI-driven with minimal human input.

---

## Overview

```
Step 1: Design Session (Human + AI, this session)
  └─ Output: {ModuleName}-phase1-spec.md

Step 2: Implementation Session (Fresh AI session, no hand-holding)
  └─ Output: Working module with tests passing

Step 3: Gap Review (Human, same or new session)
  └─ Output: Skill file improvements
```

---

## Step 1: Design Session

Run this as a conversation with AI before any code is written. Your goal is to answer all seven questions below and turn them into a spec document.

### Seven Questions to Answer

**1. What does this module OWN?**
Define the authoritative data this module manages. These are the aggregates it controls — no other module writes to them.

**2. What does this module NOT own?**
Explicitly name the things it needs but does not control. If it needs customer data, say so. If it needs order data, say so. This prevents scope creep.

**3. Where does cross-module data come from?**
Modules do not call each other directly. All cross-module data arrives via integration events and is stored in a local cache. Name what events you consume and what you cache.

**4. What are the aggregates and their shapes?**
For each aggregate: fields, child entities, relationships between children, any append-only collections.

**5. Is there a status lifecycle?**
If the aggregate moves through states: define every state, every allowed transition, which states are terminal, and the business rules that guard each transition.

**6. What operations does the API expose?**
For each endpoint: HTTP method + route, required/optional inputs, success response, error cases (what triggers a 404, 409, 400).

**7. What events does this module emit?**
For each event: when it fires, what payload it carries, which other module cares and why.

---

## Step 2: Write the Spec Document

Once you've answered the seven questions, produce a spec document. Place it at:

```
docs/AI template tuning/{ModuleName}-phase1-spec.md
```

### Spec Structure

Every spec must cover these sections in order:

| Section | What to Include |
|---------|----------------|
| **Domain Context** | What this module owns. What it does NOT own. How it gets cross-module data (events + cache only, no direct calls). |
| **Aggregates and Entities** | One subsection per entity. Fields table. Relationship notes. Append-only / lock rules. |
| **Status Lifecycle** | State diagram (ASCII). Transition rules as numbered business rules. |
| **Endpoints** | One subsection per endpoint. HTTP verb + route. Request fields (required/optional). Success response. Errors with HTTP codes. |
| **Integration Events Emitted** | Name, trigger condition, payload fields, why the consumer cares. |
| **Integration Events Received** | Source module, what to cache, cache behavior (upsert, append-only, etc.). |
| **Out of Scope** | Bulleted list of features explicitly excluded. This is as important as what's included. |

### Spec Writing Rules

- **Business terms only.** No base classes (`Entity`, `AggregateRoot`), no pattern names (CQRS, Repository), no implementation details.
- **No code.** The spec describes WHAT the system does, not HOW it does it. The skills handle the how.
- **Be explicit about error cases.** Every endpoint needs its 4xx responses defined. Vague specs produce wrong implementations.
- **Name every field.** Don't say "address fields" — list each field and whether it's required or optional.
- **Write transition rules as numbered statements.** "A shipment cannot be cancelled once it has reached InTransit" is a rule. Prose that buries the same information will be missed by AI.

---

## Step 3: Implementation Session

Once the spec is reviewed and approved, start a **fresh session** in the Modular-Template working directory.

**Working directory:** `X:\SES\223-MM-template\Modular-Template`

**Kickoff prompt — copy and fill in `{ModuleName}`:**

```
I need you to implement a new module called {ModuleName} from scratch.

The full requirements are in:
docs/AI template tuning/{ModuleName}-phase1-spec.md

Read that document first. Then read CLAUDE.md for conventions and available skills.

Implement everything the spec describes: domain model, endpoints, integration events,
cache projection, and tests. Use the skills listed in CLAUDE.md to guide how you
implement each piece. Do not ask me clarifying questions about the domain — the spec
is your source of truth. When you're done, run the verification skill.
```

**What the AI should do without prompting:**
- Invoke `new-module` to scaffold the module structure
- Invoke `domain-modeling` for each aggregate
- Invoke `ef-core-patterns` for entity configuration
- Invoke `migration-workflow` to generate the migration
- Invoke `endpoint` for each API operation
- Invoke `integration-event` for each emitted event
- Invoke `cross-module-cache` for the consumed event cache
- Invoke `testing-integration` and `domain-modeling` tests
- Invoke `verification` at the end

**What you should NOT do:**
- Tell it which skills to use
- Tell it what order to implement things
- Answer domain questions (send it back to the spec)

If the AI asks a domain question that the spec should answer, the spec has a gap — note it.

---

## Step 4: Gap Review (Optional)

After the implementation session, review the output against the spec:

| Gap Type | Description | Fix |
|----------|-------------|-----|
| **Missing guidance** | AI skipped something the spec required | Improve the relevant skill file |
| **Ambiguous guidance** | AI interpreted a skill differently than intended | Clarify the skill template |
| **Wrong guidance** | Skill produced incorrect code | Fix the skill |
| **Hallucination** | AI invented something not in the spec or skills | Tighten the skill to be more prescriptive |
| **Skill not invoked** | AI solved a problem without using the right skill | Add a trigger hint to the skill |

Document findings and update the relevant skill files.

---

## Reference

| Document | Purpose |
|----------|---------|
| `SampleShipments-phase1-spec.md` | Reference example of a completed spec |
| `skills-audit-plan.md` | Full four-phase audit process this playbook is part of |
| `CLAUDE.md` | Conventions, skills reference, architecture overview |
