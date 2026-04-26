---
name: authentication
description: Use when configuring authentication/authorization, protecting endpoints, implementing permission checks, or adding a custom permission service for a module
---

# Authentication & Authorization

## Concept

The template uses JWT Bearer authentication with a permission-based authorization system. Auth is configured in `Common/Infrastructure` and applies to all modules. Each endpoint is protected by declaring a required permission string. The `DefaultPermissionService` is a stub — replace it per module with actual role/permission lookup.

## Sample Module Reference

| Layer | File |
|-------|------|
| Auth options | `src/Common/Infrastructure/Authentication/AuthenticationOptions.cs` |
| JWT configuration | `src/Common/Infrastructure/Authentication/JwtBearerConfigureOptions.cs` |
| Auth startup | `src/Common/Infrastructure/Authentication/Startup.cs` |
| Permission service interface | `src/Common/Application/Authorization/IPermissionService.cs` |
| Default stub | `src/Common/Infrastructure/Authorization/DefaultPermissionService.cs` |
| Permission handler | `src/Common/Infrastructure/Authorization/PermissionAuthorizationHandler.cs` |
| Policy provider | `src/Common/Infrastructure/Authorization/PermissionAuthorizationPolicyProvider.cs` |
| Claims transformation | `src/Common/Infrastructure/Authorization/CustomClaimsTransformation.cs` |

---

## Configuration (appsettings.json)

```json
{
  "Authentication": {
    "Authority": "https://login.microsoftonline.com/{tenant-id}/v2.0",
    "Audience": "your-api-audience",
    "RequireHttpsMetadata": true,
    "ValidateIssuer": true
  }
}
```

**Azure AD shorthand** — set `TenantId` instead of `Authority`:
```json
{
  "Authentication": {
    "TenantId": "your-tenant-id",
    "Audience": "api://your-app-id"
  }
}
```

**Auth0 / Okta** — set `Authority` directly:
```json
{
  "Authentication": {
    "Authority": "https://your-domain.auth0.com/",
    "Audience": "https://your-api/"
  }
}
```

---

## Protecting Endpoints

Use `.RequireAuthorization("permission:name")` on endpoints or groups. The `PermissionAuthorizationPolicyProvider` creates on-demand policies for any permission string.

```csharp
// Single endpoint
app.MapGet("/{orderId:guid}", GetOrderByIdAsync)
    .WithName("GetOrderById")
    .MapToApiVersion(new ApiVersion(1, 0))
    .RequireAuthorization("orders:read");

// Entire route group
var group = app.MapGroup("/api/v{version:apiVersion}/orders")
    .RequireAuthorization("orders:read");

// Mix — group defaults, individual override
group.MapPost("/", CreateOrderAsync)
    .RequireAuthorization("orders:write");

// Allow anonymous
group.MapGet("/health", HealthAsync)
    .AllowAnonymous();
```

---

## Permission String Convention

```
{module}:{action}

orders:read
orders:write
orders:delete
products:read
products:manage
```

---

## Implementing a Module Permission Service

Replace the `DefaultPermissionService` stub with a real implementation that loads user permissions from your module's database (e.g., roles, claims, user-role mapping).

**File:** `src/Modules/{Module}/Infrastructure/Authorization/{Module}PermissionService.cs`

```csharp
internal sealed class {Module}PermissionService(
    I{Module}UserRepository userRepository) : IPermissionService
{
    public async Task<Result<PermissionsResponse>> GetUserPermissionsAsync(string identityId)
    {
        var user = await userRepository.GetByIdentityIdAsync(identityId);
        if (user is null)
        {
            return Result.Failure<PermissionsResponse>(UserErrors.NotFound(identityId));
        }

        var permissions = user.Roles
            .SelectMany(r => r.Permissions)
            .Select(p => p.Name)
            .ToHashSet();

        return new PermissionsResponse(user.Id, permissions);
    }
}
```

**Register in module startup** (replaces the common default):
```csharp
// In module's Infrastructure Startup
services.AddScoped<IPermissionService, {Module}PermissionService>();
```

---

## Reading Claims in Handlers

Use `IHttpContextAccessor` to read the authenticated user's claims.

```csharp
internal sealed class GetCurrentUserQueryHandler(
    IHttpContextAccessor httpContextAccessor,
    IUserRepository userRepository) : IQueryHandler<GetCurrentUserQuery, UserResponse>
{
    public async Task<Result<UserResponse>> Handle(GetCurrentUserQuery query, CancellationToken ct)
    {
        var identityId = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (identityId is null)
        {
            return Result.Failure<UserResponse>(UserErrors.Unauthenticated);
        }

        var user = await userRepository.GetByIdentityIdAsync(identityId, ct);
        if (user is null)
        {
            return Result.Failure<UserResponse>(UserErrors.NotFound(identityId));
        }

        return new UserResponse(user.Id, user.Email, user.Name);
    }
}
```

---

## Custom Claims Transformation

Add claims to the principal after token validation (e.g., internal user ID, tenant, permissions).

`CustomClaimsTransformation` (`src/Common/Infrastructure/Authorization/CustomClaimsTransformation.cs`) runs on every authenticated request. Extend it to add module-specific claims.

```csharp
internal sealed class CustomClaimsTransformation(IPermissionService permissionService)
    : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        var identityId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (identityId is null)
        {
            return principal;
        }

        var result = await permissionService.GetUserPermissionsAsync(identityId);
        if (result.IsFailure)
        {
            return principal;
        }

        var identity = new ClaimsIdentity();
        foreach (var permission in result.Value.Permissions)
        {
            identity.AddClaim(new Claim("permissions", permission));
        }

        principal.AddIdentity(identity);
        return principal;
    }
}
```

---

## Rules

1. **All endpoints protected by default** — use `RequireAuthorization()` on the route group; opt-out with `.AllowAnonymous()` where needed
2. **Permission strings** — `{module}:{action}` format, lowercase, colon-separated
3. **DefaultPermissionService is a stub** — replace it per module when you add user management
4. **Never hardcode role strings** — define permission constants in the module's domain
5. **Claims in handlers via `IHttpContextAccessor`** — don't pass user ID through commands
6. **`AuthenticationOptions` requires either `Authority` or `TenantId`** — startup validation will fail if both are missing

---

## Checklist

- [ ] `Authentication` section in appsettings configured with `Authority` or `TenantId`
- [ ] `Audience` matches the API's registered audience in the identity provider
- [ ] Route groups declare `.RequireAuthorization("permission:name")`
- [ ] Unauthenticated endpoints explicitly call `.AllowAnonymous()`
- [ ] Module has a custom `IPermissionService` implementation (not using the stub)
- [ ] Permission strings follow `{module}:{action}` convention
- [ ] Custom permission service registered in module startup (replaces the default)
