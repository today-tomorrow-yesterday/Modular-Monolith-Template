---
name: migration-workflow
description: Use when generating, applying, or troubleshooting EF Core migrations - covers the ENCRYPTION_KEY requirement, multi-module migration commands, and safe migration practices
---

# Migration Workflow

## Concept

Each module has its own `DbContext` and its own EF Core migration history, isolated in `src/Modules/{Module}/Infrastructure/Persistence/Migrations/`. This means you generate and apply migrations per-module, not solution-wide. The `ENCRYPTION_KEY` environment variable is always required because the DbContext references `[SensitiveData]` value converters — without it, `dotnet ef` cannot build the model at all. Review generated migrations before applying: EF will scaffold drop/type-change operations that could cause data loss.

## Sample Module Reference

> These files show migration commands and existing migrations per sample module. Replace `SampleOrders`/`SampleSales` context names with your module's DbContext name.

| What | Location |
|------|----------|
| Migration commands for SampleOrders | `src/Modules/SampleOrders/Infrastructure/Persistence/README.md` |
| Existing SampleOrders migrations | `src/Modules/SampleOrders/Infrastructure/Persistence/Migrations/` |
| SampleOrders DbContext name | `OrdersDbContext` |
| SampleSales DbContext name | `SampleDbContext` |
| Schemas constant | `src/Modules/SampleOrders/Infrastructure/Persistence/Schemas.cs` |

---

## Prerequisites

**ENCRYPTION_KEY environment variable is REQUIRED.** The project uses AES-256-GCM encryption for `[SensitiveData]` fields. Without this key, the DbContext cannot build the model and migrations will fail.

```bash
# Set before running any EF command
export ENCRYPTION_KEY="MTIzNDU2Nzg5MDEyMzQ1Njc4OTAxMjM0NTY3ODkwMTI="
```

The value is a base64-encoded 32-byte key. The same test key is in `launchSettings.json` for development.

---

## Generate Migration

```bash
ENCRYPTION_KEY="MTIzNDU2Nzg5MDEyMzQ1Njc4OTAxMjM0NTY3ODkwMTI=" \
dotnet ef migrations add {MigrationName} \
  --project src/Modules/{Module}/Infrastructure \
  --startup-project src/Api/Host \
  --context {Module}DbContext \
  --output-dir Persistence/Migrations
```

**Sample module context names:**

| Module | DbContext |
|--------|-----------|
| SampleOrders | `OrdersDbContext` |
| SampleSales | `SampleDbContext` |
| Your new module | `{Module}DbContext` |

---

## Apply Migration

```bash
ENCRYPTION_KEY="..." dotnet ef database update \
  --project src/Modules/{Module}/Infrastructure \
  --startup-project src/Api/Host \
  --context {Module}DbContext
```

---

## Remove Last Migration

```bash
ENCRYPTION_KEY="..." dotnet ef migrations remove \
  --project src/Modules/{Module}/Infrastructure \
  --startup-project src/Api/Host \
  --context {Module}DbContext
```

---

## Migration Naming Conventions

| Change | Name Pattern | Example |
|--------|-------------|---------|
| New table/entity | `Add{Entity}` | `AddProduct` |
| New column | `Add{Column}To{Table}` | `AddStatusToOrders` |
| Drop table | `Drop{Entity}` | `DropProductCache` |
| Column rename | `Rename{Old}To{New}` | `RenameStatusToOrderStatus` |
| Type change | `Replace{Old}With{New}` | `ReplaceStringStatusWithEnum` |
| Combined changes | Descriptive summary | `AddOrderLineAndShippingAddress` |

---

## Data Loss Warnings

EF will flag `An operation was scaffolded that may result in the loss of data` when:
- Dropping columns
- Changing column types (e.g., `int` → `uuid`)
- Dropping tables

**Always review the migration `.cs` file** after generation. Check that:
- Drop operations are intentional
- Column type changes are expected
- Default values make sense for new NOT NULL columns

---

## Multi-Module Changes

When a refactoring spans multiple modules (e.g., changing an integration event schema), generate migrations for all affected modules:

```bash
# 1. Generate for the producer module
ENCRYPTION_KEY="..." dotnet ef migrations add {Name} \
  --project src/Modules/{ModuleA}/Infrastructure \
  --startup-project src/Api/Host \
  --context {ModuleA}DbContext --output-dir Persistence/Migrations

# 2. Generate for the consumer module
ENCRYPTION_KEY="..." dotnet ef migrations add {Name} \
  --project src/Modules/{ModuleB}/Infrastructure \
  --startup-project src/Api/Host \
  --context {ModuleB}DbContext --output-dir Persistence/Migrations
```

---

## Troubleshooting

**"Unable to resolve service for type 'EncryptionService'"**
→ `ENCRYPTION_KEY` environment variable not set.

**"The model has changed since the last migration"**
→ You have code changes not captured in a migration. Run `migrations add`.

**Migration generates unexpected changes**
→ Someone may have modified model code without generating a migration. Check `git diff` on the DbContext and entity configurations.

---

## Checklist

- [ ] `ENCRYPTION_KEY` env var set before running EF commands
- [ ] Migration name is descriptive PascalCase
- [ ] Reviewed generated `.cs` file for data loss operations
- [ ] Default values make sense for new NOT NULL columns
- [ ] Build succeeds after migration generation
- [ ] If multi-module change, migrations generated for ALL affected modules
