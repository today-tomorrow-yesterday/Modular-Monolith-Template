---
description: Run the EF Core migration workflow — add, review, and apply a migration safely
argument-hint: <MigrationName>
allowed-tools: Bash, Read
---

Load the `migration-workflow` skill and run the migration workflow now.

Migration name: **$ARGUMENTS**

If no migration name was provided, ask for it before proceeding.

Steps:
1. Check current migration state
2. Create the migration: `dotnet ef migrations add $ARGUMENTS --project <Infrastructure> --startup-project <Api>`
3. Generate and display the SQL: `dotnet ef migrations script --idempotent`
4. Flag any data loss warnings or destructive operations
5. Wait for confirmation before applying
6. Apply: `dotnet ef database update`
7. Verify: run `dotnet build` and `dotnet test`

Current migration state:
!`dotnet ef migrations list 2>&1 | tail -10`
