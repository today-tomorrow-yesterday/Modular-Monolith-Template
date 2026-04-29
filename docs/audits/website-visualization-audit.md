# Website Visualization Audit
## README → Architecture Showcase Gap Analysis

**Date:** 2026-04-27
**Scope:** Cross-reference 33 README/doc files + 27 skill files + 5 ADRs against the architecture journey at `docs/Showcase/architecture.html`
**Goal:** Identify where the website currently lets text/code do what a diagram could do, and where richly-documented patterns are missing entirely.

---

## Executive Summary

The website is structured beautifully: vertical scroll = layers, horizontal scroll = patterns within each layer. About **60% of slides have a strong visual** (animated SVG, pipeline diagram, comparison layout, response mockup). The remaining **40% are code-heavy** with right-side info cards — readable, but the user is right that someone could just read the README for that.

**Five concepts** are documented in depth in the READMEs but **completely absent** from the website's Architecture journey:

1. **Resilience pipeline (Polly)** — full state diagram in README, zero on site
2. **Module isolation as a dependency graph** — described in prose, not visualized
3. **Dual-topology deployment** (monolith ↔ per-module Fargate) — README has it, site doesn't
4. **Feature flag two-tier system** (infrastructure + module) — README, no site coverage
5. **Audit trail two-phase save** — implementation plan documents it, site shows interceptor name only

**Eight existing slides** are strong candidates for visualization upgrades — they currently rely on code comparisons where a diagram would communicate the *why* more powerfully.

---

## What's Already Working (Don't Touch)

These are the website's strongest visualizations. They genuinely beat reading the README. Use them as the visual quality bar for everything else.

| Slide | Why It Works |
|---|---|
| **Domain Events → Outbox flow** (Domain ch., slide 4) | Animated SVG with two synchronous particles + a delayed third particle makes atomicity AND asynchrony visceral in 5 seconds |
| **5-Interceptor Pipeline** (Infra ch., slide 2) | Vertical spine with bracketed TX zone + cascading particles + phase badges — the order, the boundary, and the timing all read at a glance |
| **Child Entity Hierarchy** (Domain ch., slide 2) | SVG with solid/dashed lines and color-coded boxes shows the three-level aggregate structure spatially |
| **2PC vs Outbox** (Infra ch., slide 4) | Minimalist contrast: distributed vs single-DB topology with red/green tint. Trade-off lands instantly |
| **Retry Timeline with DLQ** (Infra ch., slide 4) | Horizontal gradient line with positioned dots + amber DLQ marker shows escalation visually |
| **API Envelope Response Shapes** (Pres ch., slide 2) | Three Postman-style mockups with actual JSON + status codes makes the pattern concrete |

**Common thread:** these visuals show *behavior over time* (animation), *spatial relationships* (hierarchy/topology), or *contrast* (good vs bad, before vs after). Code-heavy slides currently fail this bar — they show the artifact but not the dynamic.

---

## TIER 1 — Net-New Concepts to Add

These are documented richly in the READMEs but completely missing from the website. Each has a high payoff because the concept is non-obvious and a diagram replaces dense prose.

### 1.1 — Resilience Pipeline + Circuit Breaker State Machine

**Where it lives in docs:** `src/Common/Infrastructure/Resilience/README.md` (extensive: pipeline order, state diagrams, configuration, integration with outbox)
**Skill reference:** `.claude/skills/resilience/SKILL.md`
**Site coverage:** None. There's no resilience slide.

**Proposed visualization (suggest as new Infrastructure slide #9 or #10):**

```
Section A — Pipeline stack (left side):

  ┌─────────────────────────────────┐
  │  Total Timeout (30s)            │  ← outermost: hard ceiling
  │  ┌───────────────────────────┐  │
  │  │  Retry (3x, exp + jitter) │  │  ← recovers transient
  │  │  ┌─────────────────────┐  │  │
  │  │  │  Circuit Breaker    │  │  │  ← prevents cascade
  │  │  │  ┌───────────────┐  │  │  │
  │  │  │  │ Per-attempt   │  │  │  │  ← innermost: 10s
  │  │  │  │ timeout (10s) │  │  │  │
  │  │  │  └───────────────┘  │  │  │
  │  │  └─────────────────────┘  │  │
  │  └───────────────────────────┘  │
  └─────────────────────────────────┘
        ↓
  IEventBus / HttpClient / etc.

Section B — Circuit breaker state machine (right side):

  CLOSED ──[20% failures in 10s]──→ OPEN ──[30s elapsed]──→ HALF-OPEN
    ↑                                                          │
    │                                          [success: ✓]    │
    └──────────────────────────────────────────────────────────┘
                                                  [failure: ✗] ─→ OPEN

  Each state has a small icon + behavior label:
   - CLOSED: "all calls flow"
   - OPEN: "fail fast, no calls"
   - HALF-OPEN: "single test call"
```

**Why it lands:** Devs typically just see "Polly is configured." They don't intuit the layered order or what each layer protects against. A nested-box diagram makes the pipeline order obvious; a state machine makes the breaker's purpose obvious. Pair with a small "what each layer catches" callout (timeout = slow op, retry = transient, breaker = cascade).

**Visual primitive to reuse:** the existing `.ipipe-viz` style for the pipeline, plus a new `.state-machine` SVG with three boxes + animated arrows on hover.

---

### 1.2 — Module Dependency Graph (Compile-Time Boundary)

**Where it lives in docs:** `.claude/skills/module-architecture/SKILL.md`, `.claude/skills/conventions/SKILL.md`, every module-level `Presentation/README.md`
**Site coverage:** Slides 7–8 of Infrastructure are TEXT-ONLY about module isolation. No diagram.

**Proposed visualization (replace or enhance Infra slide 7):**

```
Three module boxes (one per sample module). Each is a small stack of
five layer rectangles labeled Domain/App/Infra/Pres/IntegrationEvents.

  ┌─ SampleOrders ──┐    ┌─ SampleSales ───┐    ┌─ SampleShipments ─┐
  │  Domain         │    │  Domain         │    │  Domain           │
  │  Application    │    │  Application    │    │  Application      │
  │  Infrastructure │    │  Infrastructure │    │  Infrastructure   │
  │  Presentation   │    │  Presentation   │    │  Presentation     │
  │  IntegrationEv  │    │  IntegrationEv  │    │  IntegrationEv    │
  └─────────────────┘    └─────────────────┘    └─────────────────┘

  Allowed arrows (green, glowing): from any module's Presentation
  layer to ANOTHER module's IntegrationEvents box only. Show 2-3 such
  arrows.

  Forbidden arrows (red, struck-through, "ARCH TEST FAILS HERE" badge):
  from Domain/App/Infra of one module to anything in another module.

  Footer caption: "Enforced by 30+ NetArchTest rules. CI fails if any
  red arrow appears. Auto-discovers new modules by namespace."
```

**Why it lands:** "Modules can't reference each other" is a rule that's only impressive once you see WHERE it's enforced and the consequences. A topology with green-vs-red arrows + a callout that the architecture tests verify it makes the invariant tangible.

**Bonus:** add a small "drag-to-test" interaction — hovering a forbidden arrow plays a glitch animation with the test name that would catch it. Makes "tests as architectural conscience" experiential.

---

### 1.3 — Dual-Topology Deployment (Monolith ↔ Per-Module Fargate)

**Where it lives in docs:** Root `README.md`, `docs/architecture/module-deployment.md`, `terraform/README.md`
**Site coverage:** Mentioned in card features ("combined monolith or independent Fargate services, same code"). No slide visualizes it.

**Proposed visualization (suggest as final Infrastructure slide or new chapter slide):**

```
Two topology panels side-by-side.

LEFT — "All-in-One"        RIGHT — "Decomposed"
═══════════════════         ═══════════════════
                            
  ┌─ Single Fargate Task ┐      ┌─Fargate┐ ┌─Fargate┐ ┌─Fargate┐
  │ ┌────┐┌────┐┌────┐   │      │ Orders │ │ Sales  │ │  Ship  │
  │ │Ord ││Sal ││Shp │   │      │        │ │        │ │        │
  │ └────┘└────┘└────┘   │      └────────┘ └────────┘ └────────┘
  │   shared DbContext    │           ↓ EventBridge ↓
  │   shared connection   │      ┌─────────────────────────────┐
  └───────────────────────┘      │ Aurora · 3 schemas, 1 cluster│
         ↓                       └─────────────────────────────┘
  ┌─────────────────────┐
  │ Aurora · 3 schemas  │      Pros: independent scaling, isolation,
  └─────────────────────┘      future microservice extraction
                               Cons: 3x infra, deploy choreography
  Pros: 1 task, 1 deploy
  Cons: scale together

           BOTH USE THE SAME BUSINESS CODE
   ┌───────────────────────────────────────────────────┐
   │  Modules.SampleOrders.Application (unchanged)     │
   │  Modules.SampleSales.Application (unchanged)      │
   │  Modules.SampleShipments.Application (unchanged)  │
   └───────────────────────────────────────────────────┘
              Only Program.cs differs per host
```

**Why it lands:** This is the template's strongest selling point — "you don't have to choose now." The visual makes the spectrum-not-binary nature obvious. The shared "business code" footer drives home that extraction is just adding a new `Program.cs`.

---

### 1.4 — Feature Flag Two-Tier System

**Where it lives in docs:** `src/Common/Infrastructure/FeatureManagement/README.md`
**Skill reference:** referenced in `package-recommendations.md`
**Site coverage:** Mentioned in passing in the API Versioning slide. No dedicated treatment.

**Proposed visualization (slot into Cross-cutting/Application chapter):**

```
Two horizontal tracks, one above the other.

  ▶ INFRASTRUCTURE FLAGS (system-wide)
  ┌───────────┬───────────┬───────────┬───────────┐
  │  Outbox   │   Inbox   │  Bg Jobs  │   Emails  │
  │   ✓ ON    │   ✓ ON    │   ✗ OFF   │   ✓ ON    │
  └───────────┴───────────┴───────────┴───────────┘
       ↓ (When OFF: handlers no-op, jobs sleep)

  ▶ MODULE FLAGS (per-module, per-feature)
  ┌──────────────────────┬──────────────────────┐
  │  SampleSales         │  SampleOrders        │
  │  ┌─────────────────┐ │  ┌─────────────────┐ │
  │  │ CatalogV2       │ │  │ FastShipping    │ │
  │  │   ✓ ON in dev   │ │  │   ✗ OFF prod    │ │
  │  │   ✗ OFF in prod │ │  │   ✓ ON in dev   │ │
  │  └─────────────────┘ │  └─────────────────┘ │
  └──────────────────────┴──────────────────────┘
       ↓ (Endpoint: .RequireFeature → 404 when OFF)
       ↓ (Handler: IsEnabledAsync(...) → branch)

  Code chip showing both gate styles.
```

**Why it lands:** The two-tier model (system flags vs feature flags) is unusual and powerful. A horizontal track-with-toggle visualization makes the scope distinction immediate. The "→ 404 when OFF" annotation explains what users actually experience.

---

### 1.5 — Audit Trail Two-Phase Save

**Where it lives in docs:** `docs/architecture/AUDIT-TRAIL-IMPLEMENTATION.md` (full implementation plan)
**Skill reference:** mentioned in `.claude/skills/ef-core-patterns/SKILL.md`
**Site coverage:** The interceptor pipeline shows "Audit Trail · 2-PHASE" badge but doesn't explain the phases.

**Proposed visualization (extend Infra slide 2, or new dedicated slide):**

```
Two-phase save flow (timeline):

  PHASE 1 (SavingChangesAsync)              PHASE 2 (SavedChangesAsync)
  ──────────────────────────                ──────────────────────────
                                            
  [1] Walk ChangeTracker                    [4] DB returns generated PKs
  [2] For each IAuditable:                  [5] Resolve stashed entries
      • Capture old/new values              [6] Write audit_logs rows
      • Encrypt [SensitiveData] fields          (now with real PKs)
      • Stash AuditEntry in
        ConditionalWeakTable<DbContext>     [7] Save again (audit only)

  ┌──── PHASE 1 ────┐ ┌── PG ──┐ ┌──── PHASE 2 ────┐
  │ stash entries   │→│ INSERT │→│ resolve PKs     │
  │ encrypt secrets │ │ entity │ │ write audit row │
  └─────────────────┘ └────────┘ └─────────────────┘
                        ↑ generates real PKs
  
  Caption: "Why two phases? Audit rows reference the entity's PK.
   For DB-generated PKs (identity/sequence) we don't know the value
   until INSERT returns. ConditionalWeakTable bridges the two saves
   without leaking memory across requests."
```

**Why it lands:** "Two-phase" is currently just a badge. Devs reading the site would assume it's exotic. The actual mechanism (stash → save → resolve PKs → save audit) is straightforward but only obvious once visualized as a timeline.

---

## TIER 2 — Enhance Existing Code-Heavy Slides

These slides exist on the site but lean too hard on code. Each could be elevated with a targeted diagram.

### 2.1 — Result Pattern Execution Cost

**Current state:** Domain ch., slide 5. Side-by-side `compare` layout with throw-vs-Result code.
**README claim not currently visualized:** "exceptions cost 100–1000× more than returning a value"

**Visualization upgrade:**

```
Two parallel timelines, time on x-axis (CPU cycles).

  Bad path (throws):
  ─[validate]─[throw]──[capture stack frames]──[unwind]──[catch]──[wrap]→
                       ←─────── 100–1000× ────────→
  
  Good path (Result):
  ─[validate]─[Result.Failure]→
        ←──── 1× ────→
  
  Annotation: "The Result allocates one record. The exception captures
  the entire call stack from the throw site, which can be hundreds
  of frames in a real ASP.NET request pipeline."
```

This makes the cost claim viscerally obvious instead of being a bullet in an info-card.

---

### 2.2 — Cross-Module Cache Write-Guard (AsyncLocal Scope)

**Current state:** Infra ch., slide 5. Code shows `cacheWriteScope.AllowWrites()`. Info card mentions "AsyncLocal write guard."
**README depth:** `.claude/skills/cross-module-cache/SKILL.md` describes the invariant in detail.

**Visualization upgrade:**

```
A request lifeline (horizontal) with two attempt branches.

  Request enters → IntegrationEventHandler runs:
                   │
                   ▼
                ┌──────────────────────────────┐
                │  using var _ = cacheWriteScope│  ← AsyncLocal flips: ALLOWED
                │      .AllowWrites();          │
                │                               │
                │  await writer.UpsertAsync()   │  ← interceptor: ✓ permitted
                │                               │
                │  // disposes here             │  ← AsyncLocal flips back: BLOCKED
                └──────────────────────────────┘

  Outside this scope (e.g., a query handler accidentally writing):
                   ▼
                ┌──────────────────────────────┐
                │  cacheRepo.Add(rogue)         │
                │  await unit.SaveChangesAsync()│  ← interceptor throws:
                │  // ❌ InvalidOperationException│   "Cache write outside
                │                                │    AllowWrites() scope"
                └──────────────────────────────┘

  Caption: "The guard is request-scoped via AsyncLocal — concurrent
   requests don't leak permission to each other. Only the integration
   event handler is allowed to mutate cache projections."
```

---

### 2.3 — JSONB Versioning with ExtensionData

**Where it lives:** `src/Common/Infrastructure/Persistence/Versioning/README.md`
**Current site coverage:** Mentioned in EF info-card; not visualized.

**Visualization upgrade (new slide or replace one info-card):**

```
Three timeline frames showing schema evolution.

  T0 — Schema v1 in production:
       { "schemaVersion": 1, "name": "Acme", "size": "M" }

  T1 — Code deployed with v2 upgrader:
       Read row → IDetailsUpgrader<v1, v2> upgrades in-memory →
       App sees: { schemaVersion: 2, name: "Acme", size: "M",
                   sizeCategory: "Medium" }

  T2 — Old row, new field added:
       Disk: { v1, name, size, customField: "X" }
                                  ↑ unknown to app
       After read: ExtensionData captures customField,
                   Round-trip to disk preserves it. Zero data loss.

  Visual: three boxes with the JSON, arrows showing the upgrade,
  highlighted ExtensionData captures.
```

This communicates *why* versioned JSONB is non-trivial — schema migration without DDL.

---

### 2.4 — MediatR Pipeline Behaviors (Enhance Existing)

**Current state:** App ch., slide 4. Already has a horizontal pipeline diagram.
**Enhancement:** Add concrete examples of what each behavior catches.

```
Current row:  [Exception] → [Logging] → [Validation] → [Handler]

Enhanced row with "what each catches" speech bubbles:
  
  Exception           Logging              Validation           Handler
  ┌─────────┐        ┌─────────┐         ┌──────────┐         ┌──────┐
  │  catch  │        │  log w/ │         │ run all  │         │ pure │
  │ unhand  │  ───→  │activity │  ───→   │ Validators│  ───→  │domain│
  │ → 500   │        │ tag     │         │ → 400 if │         │ work │
  └─────────┘        └─────────┘         │   any    │         └──────┘
       ↑                  ↑              └──────────┘             ↑
       │                  │                    ↑                  │
   "DB conn died"   "show in trace"     "Carrier was null"    "happy path"
```

The speech-bubble examples make each behavior concrete instead of abstract.

---

### 2.5 — Encryption Key Rotation Timeline

**Where it lives:** `src/Common/Infrastructure/Security/README.md` (key rotation strategy)
**Current site coverage:** Code shows `[SensitiveData]` and disk format `"1:7vGq2hX9..."`. Doesn't visualize rotation.

**Visualization upgrade (replace or augment Infra ch., slide 3):**

```
A horizontal "key generations" timeline.

  Day 0:  [Key 1: ACTIVE]                disk: "1:abc..."
  
  Day 90: [Key 1: ACTIVE]                disk: "1:abc..." (existing)
          [Key 2: STAGED]                disk: "2:xyz..." (new writes)
  
  Day 91: [Key 1: PASSIVE]               (decrypt only)
          [Key 2: ACTIVE]                disk: "2:..." (new + re-writes)
  
  Day 365:[Key 1: REMOVED]               (all rows naturally rotated)
          [Key 2: ACTIVE]
  
  Caption: "Each ciphertext carries its key id. Adding a key is
   a config change, not a migration. Rows rotate naturally as they're
   updated. Old rows decrypt with the old key until they're touched."
```

This explains why "no migration required" — devs can see the staged transition.

---

### 2.6 — Soft-Delete Behavior Across ORMs

**Current state:** Domain ch., slide 6. Code-heavy split showing EF vs Dapper.
**Enhancement:** Add a query-execution diagram.

```
Two columns showing what actually runs:

  EF Core query:                 Dapper query:
  ─────────────                  ──────────────
  
  context.Shipments              connection.QueryAsync<Shipment>(
    .Where(s => s.Carrier=="X")    "SELECT * FROM shipments
    .ToList()                       WHERE carrier = @carrier")
                                  
  ↓ EF appends global filter:    ↓ Dapper sends raw SQL:
  
  SELECT * FROM shipments        SELECT * FROM shipments
   WHERE carrier = 'X'            WHERE carrier = 'X'
     AND deleted_at IS NULL       -- soft-deleted rows: VISIBLE ⚠
   
  ✓ Soft-delete respected        ✗ TRAP: must add manually
  
  Caption: "Global query filters are an EF Core feature. Dapper
   sends raw SQL. Forgetting AND deleted_at IS NULL on a Dapper
   query exposes deleted data. The skill calls this out as the
   #1 trap."
```

The actual SQL on each side makes the trap visible instead of asserting it.

---

### 2.7 — Repository / UnitOfWork Inversion

**Current state:** App ch., slide 2. Code-heavy interface stack.
**Enhancement:** Add a dependency-direction diagram.

```
Layered boxes showing dependency arrows pointing INWARD:

  ┌─────────────────────────────────────────────┐
  │ Infrastructure                              │
  │  ┌──────────────────────────────────────┐   │
  │  │ ShipmentRepository (EF Core impl)    │ ──┼──→ implements
  │  └──────────────────────────────────────┘   │
  └─────────────────────────────────────────────┘
                        ↑
                        │ implements
                        │
  ┌─────────────────────────────────────────────┐
  │ Domain                                      │
  │  ┌──────────────────────────────────────┐   │
  │  │ IShipmentRepository (interface)      │ ←─┼── used by
  │  │ IUnitOfWork<TModule> (interface)     │   │
  │  └──────────────────────────────────────┘   │
  └─────────────────────────────────────────────┘
                        ↑
                        │ used by
                        │
  ┌─────────────────────────────────────────────┐
  │ Application                                 │
  │  CreateShipmentCommandHandler ──depends─→   │
  └─────────────────────────────────────────────┘

  Caption: "Application code never references EF Core. The
   interface lives in Domain. Infrastructure provides the impl.
   Dependency Inversion: arrows always point IN, toward Domain."
```

This is *the* core DDD pattern and currently it's just code. A box diagram with inward arrows is the canonical illustration.

---

### 2.8 — Integration Event Translation (Domain → Integration)

**Current state:** App ch., slide 5. Code-heavy showing the handler.
**Enhancement:** Add a transformation diagram.

```
Two event-shape boxes side-by-side, with a translator between.

  DOMAIN EVENT                                INTEGRATION EVENT
  (in-process, in-module)                     (cross-module, durable)
  ──────────────────                          ──────────────────────
  
  ShipmentDispatched                          ShipmentDispatchedIntegrationEvent
  DomainEvent {                               {
    // type-rich, in-memory                    Guid Id            // event id
    Shipment shipment;                         DateTime OccurredOnUtc
    ShipmentStatus oldStatus;          ───→    Guid ShipmentId    // entity id
    DateTime occurredAt;                       Guid OrderId
                                               string Carrier
                                              [EventDetailType("mt.shipments...")]
  }                                           }
                                              
  ↓ Handler in App layer translates:
  
  Domain event captures the rich type;
  Integration event extracts only the IDs and primitives needed
  by another module to act. This is the "Anti-Corruption Layer"
  for events.

  Caption: "Domain events stay in the module. Integration events
   leave it. The handler is the translator — it picks what other
   modules are allowed to know."
```

---

## TIER 3 — Nice-to-Have Visualizations

Lower priority but still meaningful additions.

### 3.1 — Verification 5-Phase Gate (Workflow Section)

**Where it lives:** `.claude/skills/verification/SKILL.md`
**Visualization:** Five vertical bars / a staircase showing each phase, with a gate icon between each phase. "Code can't proceed unless previous phase is green."

```
Phase 1: Build    ──gate──→ Phase 2: Unit Tests ──gate──→
Phase 3: Integration ──gate──→ Phase 4: Conventions ──gate──→
Phase 5: Domain Event Audit ──→ ✅ Ready for PR
```

### 3.2 — Health Check Report Card (Eight Dimensions)

**Where it lives:** `.claude/skills/health-check/SKILL.md`
**Visualization:** A circular radar chart with 8 axes (Build, Quality, Architecture, Coverage, Dead Code, API Surface, Security, Documentation), each scoring A-F. Shows the "current state at a glance."

### 3.3 — CI/CD Module Extraction Path

**Where it lives:** `docs/architecture/module-extraction.md` (full timeline)
**Visualization:** A horizontal Gantt-style timeline showing the 5-week extraction path: Preparation (1w) → Testing (1-2w) → Shadow (1w) → Cutover (1d) → Cleanup (1w).

### 3.4 — Architecture Tests Auto-Discovery

**Visualization:** A "rule scoreboard" showing the 30+ architecture rules and which ones apply to a hypothetical new module. Add a 4th module and visualize how every rule applies automatically (no test code changes).

### 3.5 — Sample Module File Tree (Always-on Scaffolding)

**Where it lives:** `.claude/skills/new-module/SKILL.md` and `module-architecture/SKILL.md`
**Visualization:** Annotated file tree showing the 5 projects + 3 test projects + the host. Hover any folder shows what goes there. The takeaway: "every module looks like this. There's no decision fatigue."

---

## Net-New Concepts Worth Their Own Chapter

A few topics are big enough to warrant a new vertical-scroll chapter rather than retrofitting into existing ones.

### NEW CHAPTER PROPOSAL: "Operational Posture"

Currently the site has Domain → Application → Infrastructure → Presentation → Testing. Missing: an "ops" chapter covering:

- **Slide 1:** Resilience pipeline (Tier 1.1)
- **Slide 2:** Health checks (the 6 K8s endpoints)
- **Slide 3:** Logging & correlation (Serilog structured + correlation IDs through the stack)
- **Slide 4:** Feature flags two-tier (Tier 1.4)
- **Slide 5:** Verification 5-phase gate (Tier 3.1)

**Why this chapter:** The existing journey ends at "tests pass." Real production reality includes resilience, health, observability, feature management. This chapter would close the loop on "ready to ship" → "running in production." It's also the most under-documented area in the READMEs — and adding visuals here would also incentivize the team to write the missing READMEs.

### NEW CHAPTER PROPOSAL: "Cloud Deployment"

Currently the topology is alluded to but never shown. New chapter:

- **Slide 1:** Dual-topology overview (Tier 1.3)
- **Slide 2:** Terraform module composition (`domain-module` = ALB + ECS + Route53 + R53)
- **Slide 3:** GitHub OIDC + secret-less CI (no static keys)
- **Slide 4:** Migration runner (Terraform `null_resource` + `dotnet ef`)
- **Slide 5:** Module extraction path (Tier 3.3)

**Why this chapter:** The Terraform setup is genuinely sophisticated and currently invisible to a reader of the site. Showcasing it tells the "production-grade" story.

---

## Structural / UX Recommendations

Beyond individual diagrams, four UX patterns would lift the site:

1. **"You Are Here" indicator** — a fixed-position mini-map showing current chapter (vertical) and slide (horizontal) with progress dots. Right now you can lose your place in 7-9 horizontal slides.

2. **Interactive pillar cards** — the intro grid for each chapter has 5-8 pillar cards. Clicking one should jump to that slide directly. They're already styled like buttons; make them act like buttons.

3. **"Read the README" deep-links** — each slide that has a corresponding README should link to it (`docs/architecture/...md` or `src/Common/.../README.md`). The site is the lossy summary; the README is the canonical source. Linking them respects readers who want depth.

4. **Code-block → diagram toggle** — for slides that NEED both code and a diagram, a tab switcher beats showing both crammed together. "View · Code · Diagram" toggle preserves screen real estate.

---

## Coverage Matrix

A quick map of every documented pattern to its current treatment on the site:

| Pattern | README Depth | Skill | Site Status | Tier |
|---|---|---|---|---|
| Outbox / Inbox | High | ✓ | RICH-VISUAL ✓ | — |
| Domain events transactional | High | ✓ | RICH-VISUAL ✓ | — |
| 5-Interceptor pipeline | High | ✓ | RICH-VISUAL ✓ | — |
| Child entity hierarchy | Medium | ✓ | RICH-VISUAL ✓ | — |
| Retry timeline | Medium | ✓ | RICH-VISUAL ✓ | — |
| API envelope shapes | Medium | ✓ | RICH-VISUAL ✓ | — |
| Aggregate roots / sealed factories | High | ✓ | CODE-HEAVY | 2 |
| Result pattern | High | ✓ | CODE-HEAVY | 2.1 |
| Soft delete trap (EF vs Dapper) | High | ✓ | CODE-HEAVY | 2.6 |
| Value object three flavors | Medium | ✓ | STRUCTURED | — |
| Repository / UnitOfWork | High | ✓ | CODE-HEAVY | 2.7 |
| MediatR pipeline | Medium | ✓ | RICH-VISUAL (enhance) | 2.4 |
| Validators (FluentValidation) | Medium | ✓ | CODE-HEAVY | — |
| Integration event translation | High | ✓ | CODE-HEAVY | 2.8 |
| EF Core 7 conventions | High | ✓ | CODE-HEAVY | — |
| `[SensitiveData]` encryption | High | — | CODE-HEAVY | 2.5 |
| JSONB versioning | High | — | INFO-CARD | 2.3 |
| Cross-module cache write guard | High | ✓ | CODE-HEAVY | 2.2 |
| Caching (cache-aside) | Medium | ✓ | CODE-HEAVY | — |
| Module isolation | High | ✓ | TEXT-ONLY | 1.2 |
| Minimal API endpoints | High | ✓ | CODE-HEAVY | — |
| API versioning | Medium | ✓ | CODE-HEAVY | — |
| Domain unit tests | Medium | ✓ | CODE-HEAVY | — |
| Handler tests (NSubstitute) | Medium | ✓ | CODE-HEAVY | — |
| Validator tests | Medium | ✓ | CODE-HEAVY | — |
| Architecture tests | High | — | CODE-HEAVY | 3.4 |
| Integration tests + Respawn | High | ✓ | CODE-HEAVY | — |
| Event producer tests | High | ✓ | CODE-HEAVY | — |
| **Resilience pipeline** | **High** | **✓** | **MISSING** | **1.1** |
| **Module dependency graph** | High | ✓ | TEXT-ONLY | 1.2 |
| **Dual-topology deployment** | **High** | — | **MISSING** | **1.3** |
| **Feature flags two-tier** | **High** | — | **MISSING** | **1.4** |
| **Audit trail two-phase save** | **High** | partial | **partial** | **1.5** |
| **Health checks** | Medium | ✓ | **MISSING** | 3.1 |
| **Logging / correlation IDs** | Low | ✓ | **MISSING** | NEW CH |
| **Terraform module composition** | High | — | **MISSING** | NEW CH |
| **GitHub OIDC CI/CD** | High | — | **MISSING** | NEW CH |
| **Module extraction path** | High | — | **MISSING** | 3.3 |

---

## Priority Roadmap

If implementing this in waves:

### Wave 1 (highest ROI — net-new concepts)
1. **Tier 1.1** — Resilience pipeline + circuit breaker state machine
2. **Tier 1.2** — Module dependency graph (replace Infra slides 7–8)
3. **Tier 1.3** — Dual-topology deployment

### Wave 2 (enhance existing for higher engagement)
4. **Tier 2.7** — Repository inversion diagram
5. **Tier 2.6** — Soft-delete SQL comparison
6. **Tier 2.1** — Result pattern execution cost
7. **Tier 2.8** — Integration event translation diagram

### Wave 3 (deeper non-obvious mechanisms)
8. **Tier 1.5** — Audit trail two-phase save
9. **Tier 2.2** — Cache write-guard AsyncLocal scope
10. **Tier 2.3** — JSONB versioning ExtensionData
11. **Tier 2.5** — Encryption key rotation timeline
12. **Tier 2.4** — MediatR pipeline enhanced

### Wave 4 (new chapters)
13. **NEW CHAPTER** — Operational Posture (resilience, health, logging, flags, verification)
14. **NEW CHAPTER** — Cloud Deployment (Terraform, OIDC, migration runner, extraction)

### Wave 5 (UX polish)
15. "You Are Here" mini-map
16. Interactive pillar cards
17. README deep-links
18. Code/Diagram toggle

---

## Final Assessment

**Strongest parts of the site today:**
The Domain Events outbox flow, the 5-Interceptor pipeline, and the API envelope mockups are world-class. They're the visual quality bar.

**Weakest parts:**
Module isolation as text-only is the single most jarring weakness — a modular monolith template's most distinctive claim is told without a diagram. The complete absence of resilience visualization is the second.

**Highest-leverage single addition:**
The Module Dependency Graph (Tier 1.2). It teaches the architecture's central rule, slots into the existing Infrastructure chapter as a replacement (no new chapter needed), and the visual is straightforward (3 boxes + green/red arrows).

**Highest-leverage chapter addition:**
"Operational Posture" — closes the journey at "running in production" instead of "tests pass." Forces resilience, health, logging, flags, and verification into a single coherent narrative.

**Pattern across all recommendations:**
The site is strong when it shows *time* (animated outbox, retry timeline) or *space* (interceptor stack, child hierarchy). It's weak when it shows artifacts (code blocks). The visualizations proposed above all introduce time or space — flow diagrams, state machines, dependency graphs, timelines.

---

## Files Audited

**Source code READMEs (33):**
Root, Common/{Domain,Application,Infrastructure,Presentation}/README.md, Persistence (+ Versioning), Auditing, Security, Identity, Outbox, Inbox, EventBus, Resilience, Messaging, FeatureManagement, Modules/SampleOrders/{IntegrationEvents,Presentation,Infrastructure/Persistence}/README.md, Modules/SampleSales/{IntegrationEvents,Presentation,Infrastructure/Persistence}/README.md, terraform/README.md, docs/architecture/{module-deployment,module-extraction,AUDIT-TRAIL-IMPLEMENTATION}.md, docs/development/{local-development,docker-compose}.md.

**AI-context layer (32 files):**
5 ADRs in `.claude/knowledge/`, 27 SKILL.md files in `.claude/skills/`.

**Website pages (1 deep-audited):**
`docs/Showcase/architecture.html` — ~5,200 lines, 6 chapters, 35 slides analyzed slide-by-slide.
