---
name: security-scan
description: Use when performing a security audit — runs six layers of checks covering packages, secrets, OWASP patterns, auth configuration, CORS, and data exposure
---

# Security Scan

## Concept

A structured six-layer security review for this template. Run through each layer in order, report findings with file paths and severity, and provide fixes. This is a process skill — it produces a report, not code.

---

## Layer 1: Package Vulnerabilities

Run the NuGet vulnerability check and review the output.

```bash
dotnet list package --vulnerable --include-transitive
```

**Severity mapping (CVSS):**
| Score | Severity | Action |
|-------|----------|--------|
| 9.0–10.0 | Critical | Block deployment — patch immediately |
| 7.0–8.9 | High | Fix before next release |
| 4.0–6.9 | Medium | Schedule fix |
| 0.1–3.9 | Low | Track and fix when convenient |

**What to check:**
- Direct dependencies in all `*.csproj` files
- Transitive dependencies (use `--include-transitive`)
- Outdated packages that have known CVEs in newer versions

---

## Layer 2: Secrets Detection

Scan source files for hardcoded credentials. These patterns are high-confidence hits.

**Patterns to grep:**
```bash
# Connection strings with passwords
grep -rn "Password=" --include="*.cs" --include="*.json" --include="*.yml" src/

# AWS keys
grep -rn "AKIA" --include="*.cs" --include="*.json" src/

# Private keys
grep -rn "BEGIN PRIVATE KEY\|BEGIN RSA PRIVATE KEY" --include="*.cs" src/

# Bearer tokens inline
grep -rn "Bearer [A-Za-z0-9\-._~+/]" --include="*.cs" src/

# Hardcoded secrets in config
grep -rn '"Secret"\s*:\s*"[^$]' --include="*.json" src/
```

**Exclusions:** `appsettings.Development.json` placeholders, test fixtures, `REPLACE_WITH_*` values.

**Where this template stores secrets:**
- Secrets Manager via `AuthenticationOptions` (Authority, Audience — not secret, but verify no tokens)
- `IAwsSecretProvider` reads from AWS Secrets Manager at runtime
- `[SensitiveData]` attribute encrypts sensitive columns at rest — verify it's applied to PII fields

---

## Layer 3: OWASP Code Patterns

Use `detect_antipatterns` from the Roslyn MCP server, then look for these specific patterns.

**SQL injection** — look for string concatenation in SQL queries:
```bash
grep -rn "\"SELECT\|\"INSERT\|\"UPDATE\|\"DELETE" --include="*.cs" src/
```
All SQL should use Dapper with parameterized `@ParameterName` placeholders or EF Core LINQ.

**Insecure deserialization:**
```bash
grep -rn "BinaryFormatter\|JavaScriptSerializer\|NetDataContractSerializer" --include="*.cs" src/
```
The template uses `System.Text.Json` — flag any use of the above.

**Weak cryptography:**
```bash
grep -rn "MD5\|SHA1\b\|DES\b\|RC2\b" --include="*.cs" src/
```
`[SensitiveData]` uses AES-256-GCM — flag any manual cryptography outside this convention.

**Unvalidated input reaching domain logic:**
- Verify every command has a corresponding FluentValidation validator
- Verify validators run before handlers (pipeline behavior registration)

---

## Layer 4: Auth Configuration

**Endpoint protection:**
- Every route group should call `.RequireAuthorization("permission:name")`
- Every endpoint that skips auth should have an explicit `.AllowAnonymous()` and a comment explaining why
- Verify `AuthenticationOptions.RequireHttpsMetadata = true` in production config

**JWT validation:**
- `ValidateIssuer = true` (default, should not be overridden)
- `Audience` configured and non-empty
- Either `Authority` or `TenantId` set — startup validation will catch missing config, but verify

**Permission service:**
- `DefaultPermissionService` returns empty permissions — it must be replaced before adding protected endpoints
- Verify a module-specific `IPermissionService` is registered in each module that has protected routes

**Common mistake to check:**
```bash
# Look for endpoints that forgot authorization
grep -rn "\.MapGet\|\.MapPost\|\.MapPut\|\.MapDelete" --include="*.cs" src/Modules/
```
Each should chain to `.RequireAuthorization()` or `.AllowAnonymous()`.

---

## Layer 5: CORS Configuration

```bash
grep -rn "AddCors\|UseCors\|AllowAny\|WithOrigins" --include="*.cs" src/
```

**Flag immediately:**
- `AllowAnyOrigin()` combined with `AllowCredentials()` — this is a browser security violation
- Wildcard `*` origins in production config
- CORS disabled entirely (no `.UseCors()` call)

**Acceptable patterns:**
- `WithOrigins("https://your-app.com")` — explicit allowlist
- Dev-only wildcard behind `if (env.IsDevelopment())`

---

## Layer 6: Data Exposure

**PII in logs:**
```bash
grep -rn "LogInformation\|LogWarning\|LogError" --include="*.cs" src/Modules/ | grep -i "email\|password\|ssn\|credit"
```
Structured log properties should never include raw PII. Use `[SensitiveData]` for DB storage; redact from logs.

**Response DTOs exposing internal data:**
- Verify endpoints return response DTOs, not domain entities directly
- Domain entities must never be serialized directly — they expose internal state and EF navigation properties

**Secrets in exception messages:**
- `ExceptionHandlingPipelineBehavior` and `GlobalExceptionHandler` must sanitize messages in production
- Connection strings, auth tokens, and AWS credentials must not appear in error responses

**EF query exposure:**
- Audit EF queries that load full entities for read-only use — project to DTOs to avoid over-fetching
- Verify soft-deleted records are filtered (`deleted_at IS NULL` or global query filter)

---

## Reporting Format

For each finding, report:

```
[SEVERITY] Layer {N}: {Finding Title}
File: src/path/to/file.cs:line
Issue: What is wrong and why it matters
Fix: Specific remediation with code example
```

**Severity levels:**
- **Critical** — exploitable now, blocks deployment
- **High** — likely exploitable, fix before next release
- **Medium** — potential vulnerability, schedule fix
- **Low** / **Info** — best practice gap, track

---

## Quick Checklist

- [ ] `dotnet list package --vulnerable --include-transitive` — no Critical/High
- [ ] No hardcoded secrets in `*.cs`, `*.json`, `*.yml` source files
- [ ] No SQL string concatenation — parameterized queries only
- [ ] No `BinaryFormatter`, `MD5`, `SHA1` usage
- [ ] All route groups have `.RequireAuthorization()`
- [ ] All `.AllowAnonymous()` endpoints have a comment
- [ ] `RequireHttpsMetadata = true` in production
- [ ] `DefaultPermissionService` replaced with real implementation
- [ ] No `AllowAnyOrigin()` with `AllowCredentials()` in production
- [ ] Response DTOs used — no raw entity serialization
- [ ] PII not logged in structured log properties
- [ ] Soft-delete global query filter verified active
