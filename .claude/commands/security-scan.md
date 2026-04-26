---
description: Run a six-layer security audit — packages, secrets, OWASP patterns, auth config, CORS, data exposure
allowed-tools: Bash, Read, Grep, Glob
---

Load the `security-scan` skill and run all six layers now.

Execute each layer in order and report findings with severity:

**Layer 1 — Package vulnerabilities:**
!`dotnet list package --vulnerable --include-transitive 2>&1`

**Layer 2 — Secrets detection:**
Grep source files for: `Password=`, `AKIA`, `BEGIN PRIVATE KEY`, inline Bearer tokens, hardcoded connection strings.

**Layer 3 — OWASP patterns:**
Check for SQL string concatenation, BinaryFormatter, MD5/SHA1, missing FluentValidation validators.

**Layer 4 — Auth configuration:**
Verify all route groups have `.RequireAuthorization()`. Verify `DefaultPermissionService` has been replaced. Verify `RequireHttpsMetadata = true`.

**Layer 5 — CORS:**
Check for `AllowAnyOrigin()` with `AllowCredentials()`.

**Layer 6 — Data exposure:**
Check for entity serialization in endpoints (should be DTOs). Check for PII in log templates.

Report all findings with: severity, file path, issue description, and specific fix.
