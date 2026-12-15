# Authentication and tenant access

Build authentication and tenant membership together for the first HTTP milestone in the [portfolio plan](architecture.md#portfolio-v1-plan). The identity provider establishes who signed in. BhiVE decides which agency they can access and what they may do there. Provision one owner account per company for v1. Customers are business records only. An external standards-based identity provider is the proposed default. The specific provider and frontend session model are open.

## Sign-in and API credentials

Use OpenID Connect (OIDC) for sign-in. It builds on OAuth 2.0, which supplies access tokens for protected resources. Use Authorization Code with PKCE. Let the provider handle credentials, MFA, recovery, and token issuance. Use a stable identity such as the verified issuer and subject, mapped to a BhiVE user ID. Avoid using email as the membership key. [OAuth 2.0 security BCP](https://www.rfc-editor.org/rfc/rfc9700.html) · [ASP.NET Core OIDC](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0)

| Frontend | Proposed trust boundary |
| --- | --- |
| First-party browser dashboard, with a server on the dashboard origin | Prefer server-side OIDC with a secure HttpOnly session cookie and antiforgery protection for writes. If BhiVE serves the browser session and endpoints from the same host, that host can be the backend for frontend. If the browser backend and resource API are separate hosts, the browser backend keeps tokens server-side and calls the API with an access token. |
| Mobile client or independently deployed frontend that calls BhiVE directly | The client uses the provider's sign-in flow and sends an API access token as a bearer credential. For a provider issuing JWT access tokens, the ASP.NET Core API validates signature, issuer, intended API audience, and expiry and enforces required scopes where applicable. Use the ID token only for the client's sign-in session. |

Select the needed scheme for the first frontend. Put provider configuration and ASP.NET authentication in the API. Validate configuration at startup and use secrets storage for any confidential client credentials. If a server-side cookie session is deployed to multiple instances, share the Data Protection key ring and any server-side session storage the design uses. [ASP.NET Core OIDC](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0) · [ASP.NET Core bearer authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0)

```mermaid
flowchart LR
    Browser["First-party browser"] <-->|"Session cookie"| Web["BhiVE web host"]
    Web <-->|"OIDC code flow with PKCE"| IdP["Identity provider"]
    Web -->|"Verified session"| Access["BhiVE tenant authorization"]
    Client["Direct API client"] <-->|"OIDC code flow with PKCE"| IdP
    Client -->|"API access token"| Api["BhiVE bearer authentication"]
    Api -->|"Verified token"| Access
    Access -->|"Membership lookup"| DB[("PostgreSQL")]
```

The diagram shows both client options. The web host and the API can be the same deployable application.

## Request flow and membership data

```mermaid
sequenceDiagram
    participant C as Client
    participant A as ASP.NET Core API
    participant T as Tenant access
    participant H as Application handler
    participant D as Dapper adapter
    participant P as PostgreSQL
    C->>A: GET /tenants/{tenantId}/quotations with credential
    A->>A: Validate credential and map verified identity
    A->>T: Check verified actor and requested tenant
    T->>P: Look up active owner membership
    P-->>T: Membership result
    T-->>A: Verified company scope, or deny
    A->>H: Dispatch with verified scope
    H->>H: Check company access and entitlement
    H->>D: Request tenant-scoped quotation data
    D->>P: Begin transaction and set local tenant scope
    D->>P: Run parameterized SQL under row-level security
    P-->>D: Tenant rows
    D-->>H: Query result
    H-->>C: Authorized response via API
```

Store BhiVE users, external identities keyed by `(issuer, subject)`, tenants, and memberships keyed by `(tenant_id, user_id)`. Provision each company and its owner together. Give the owner access to enabled company features. Omit role tables and a company switcher in v1. A provider login alone grants zero agency access. Keep agency membership and entitlements in BhiVE so changes take effect independently of provider tokens.

The route tenant is a selector. Resolve it by looking up the verified actor and selected tenant together. Use a narrowly scoped membership adapter to make that lookup before opening a business-data session. Put resource checks in use cases when jobs or other callers share them. Return `401` for missing or invalid credentials, `403` for an authenticated caller denied by membership or policy, and `404` for a resource absent from the caller's authorized tenant scope. Verify that responses reveal no resource belonging to another tenant.

## Projects and proposed files

Keep the existing runtime projects. Identity is a capability across the API, Application, and Infrastructure boundaries. A separate identity server or runtime project is unnecessary with an external provider. Add a separate integration-test project if the suite needs its own host and database fixtures.

| Project | First files or changes |
| --- | --- |
| `bhive.api` | `Program.cs` for authentication, tenant resolution, and authorization order. `Authentication/AuthenticationRegistration.cs` for the chosen scheme and claim mapping. `Tenancy/TenantResolutionMiddleware.cs` for tenant routes. `Controllers/MeController.cs` for the first authenticated check, with a tenant-scoped endpoint following it. |
| `bhive.application` | `Tenancy/ActorIdentity.cs`, `TenantScope.cs`, and `ITenantMembershipReader.cs`. Add company access checks to the first tenant-aware use case. Keep ASP.NET and JWT types at the API boundary. |
| `bhive.infrastructure` | Rename the existing `DependencyInjection.cs` registration to `AddInfrastructure` and register the data source and adapters. Add `Tenancy/DapperTenantMembershipReader.cs`, `Persistence/TenantDbSession.cs`, and `Persistence/Migrations/001_tenants_and_memberships.sql`. Add the first module's queries alongside its adapter. |
| `bhive.domain` | No initial sign-in files. Add business entities and invariants when implementing the first workflow. |

```mermaid
flowchart TD
    API["API: auth schemes, tenant resolution, startup"] --> APP["Application: actor, tenant scope, use cases"]
    API -->|"DI registration"| INF["Infrastructure: Npgsql, Dapper, SQL migrations"]
    INF -->|"Implements application ports"| APP
    APP --> DOM["Domain: business rules"]
    INF --> DB[("PostgreSQL: memberships and tenant business data")]
```

## Database execution and verification

Register a reusable Npgsql data source per connection configuration. Open a short-lived connection for each database unit of work. For tenant business data protected by row-level security, set tenant context locally within the transaction and pass that same connection and transaction to each Dapper command. Parameterize values. Keep tenant predicates explicit in reads and writes, and include tenant identity in joins between tenant-owned tables. Index for the real query shapes and measure with representative data. Use versioned SQL for schema, indexes, constraints, and policies, applied using migration credentials apart from the API role. [Npgsql basic usage](https://www.npgsql.org/doc/basic-usage.html) · [Dapper](https://github.com/DapperLib/Dapper) · [PostgreSQL row security](https://www.postgresql.org/docs/current/ddl-rowsecurity.html) · [Transaction-local settings](https://www.postgresql.org/docs/current/functions-admin.html)

1. Choose the first frontend's session model and identity provider. Bring up authenticated `GET /me` to establish identity mapping and the unauthenticated response.
2. Add SQL migrations and provision two test agencies and memberships. Verify that a user with access to one agency receives a denial for the other, even when the request carries valid credentials.
3. Implement the first tenant-scoped use case and verify it against PostgreSQL with the runtime role. Cover alternating requests from different owners, missing scope, pooled connection reuse, cross-tenant reads and writes, and rollback. Check disabled company features separately from failed membership checks.
