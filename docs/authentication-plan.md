# Phase 3 implementation plan

**Accepted:** an external OpenID Connect provider signs in owners, the client obtains an OAuth access token for the API, and ASP.NET Core validates the JWT bearer token. Tenant membership stays in PostgreSQL. **Open:** which provider to use and which interactive client obtains the first token.

## Provider and tools

- Use provider-neutral JWT validation through `Microsoft.AspNetCore.Authentication.JwtBearer` in the API. Select an OIDC provider that can issue JWT access tokens for a distinct API audience and a delegated user scope. [ASP.NET Core JWT bearer](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0)
- Configure the provider with an API audience, a delegated API scope such as `access_as_user`, an interactive client registration with an exact redirect URI and permission to request that scope, and two owner test accounts. Use Authorization Code with PKCE for the interactive client. The API uses the provider's HTTPS discovery metadata and signing keys to validate tokens.
- Use the running PostgreSQL instance and existing migrations. Use an OAuth-capable test client for the first real sign-in. Use `Microsoft.AspNetCore.Mvc.Testing` 10.0.x and existing xUnit conventions for HTTP integration tests.

## Changes by layer

| Layer | Planned change |
| --- | --- |
| API | Add authentication registration and configuration. Validate signature, issuer, audience and lifetime, then require the delegated user scope. Extract the verified issuer and subject into an application-owned actor. Run authentication before authorization. Add a protected `GET /me` and tenant-scoped discount endpoints. Use an API access token for the API audience. |
| Application | Define external identity and membership lookup contracts. The pricing query and command handlers check active membership through that contract before passing the verified company ID to the discount reader or writer. Keep HTTP claims and EF types at their respective boundaries. |
| Infrastructure | Add a parameterized Dapper lookup for the verified external identity and active membership. The lookup bootstraps scope before access to RLS-protected business tables. Give the runtime role only the lookup permissions it needs. Reuse the existing PostgreSQL reader, EF writer, and transaction-local tenant setting for discounts. |
| PostgreSQL | Migration `003_identity_and_memberships.sql` creates users, external identities and owner memberships. It enforces unique `(issuer, subject)`, foreign keys and one active owner per tenant for v1. The runtime role calls a function that returns a membership decision. Provision owners explicitly with the administration account. |
| Domain | Keep the existing discount rule as-is. Business validation continues to run here. |

```mermaid
flowchart LR
    Client["Owner client"] -->|"Authorization code + PKCE"| IdP["OIDC provider"]
    IdP -->|"API access token"| Client
    Client -->|"Bearer token + requested company"| API["API validates token and scope"]
    API --> App["Application handler checks active membership"]
    App -->|"Verified company ID"| Data["Dapper read or EF Core write"]
    Data --> DB[("PostgreSQL tenant transaction")]
```

## Delivery order and exit checks

1. **Validate a real token.** Connect the provider and client registrations. Verify `GET /me` accepts the delegated API token and rejects missing, expired, wrong-issuer or wrong-audience credentials with `401`. Verify a valid token without the required delegated scope gets `403`.
2. **Establish local membership.** Apply migration 003 to a fresh test database. Provision two different owners against the existing company model. Verify an authenticated identity without active membership receives `403` on company routes.
3. **Prove tenant isolation with discounts.** Let each owner read and update their own rule. Confirm through Dapper that a committed EF update affects only the verified company. Deny the same read and write for the other company with `403`. Repeat the check after disabling a membership. Run the PostgreSQL checks under the runtime role and retain the pool reuse and row-level security checks.
4. **Record evidence.** Update the Obsidian handoff and progress tracker after the provider sign-in, HTTP tests and PostgreSQL tests pass. Add later business tables with their own workflows.
