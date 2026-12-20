# Authentication and tenant access

Build authentication and tenant membership together for the first HTTP milestone in the [portfolio plan](architecture.md#portfolio-v1-plan). The identity provider establishes who signed in. BhiVE decides which agency they can access and what they may do there. Provision one owner account per company for v1. Customers are business records only. External OIDC sign-in and JWT bearer validation in the API are accepted. The provider and first client remain open. See the [Phase 3 implementation plan](authentication-plan.md).

## Sign-in and API credentials

Use OpenID Connect (OIDC) for sign-in. It builds on OAuth 2.0, which supplies access tokens for protected resources. Use Authorization Code with PKCE. Let the provider handle credentials, MFA, recovery, and token issuance. Use a stable identity such as the verified issuer and subject, mapped to a BhiVE user ID. Avoid using email as the membership key. [OAuth 2.0 security BCP](https://www.rfc-editor.org/rfc/rfc9700.html) · [ASP.NET Core OIDC](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0)

The interactive client requests a delegated access token for the API audience. The API validates the token's signature, issuer, audience and expiry, then requires the configured delegated scope. The provider and first client can be chosen independently of the API implementation. [ASP.NET Core bearer authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0)

```mermaid
flowchart LR
    Client["Owner client"] <-->|"Authorization Code with PKCE"| IdP["OIDC provider"]
    Client -->|"Bearer access token"| Api["API validates token and scope"]
    Api -->|"/me"| Identity["Verified issuer and subject"]
    Api -->|"Tenant route"| Access["Application handler checks membership"]
    Access -->|"Allowed"| Data["Dapper read or EF Core write"]
```

## Request flow and membership data

```mermaid
sequenceDiagram
    participant C as Client
    participant A as ASP.NET Core API
    participant T as Membership adapter
    participant H as Application handler
    participant D as Dapper adapter
    participant P as PostgreSQL
    C->>A: GET /tenants/{tenantId}/discount-rule with credential
    A->>A: Validate credential and map verified identity
    A->>H: Send GetDiscountRuleQuery with verified actor and requested tenant
    H->>T: Check active ownership
    T->>P: Look up active owner membership
    P-->>T: Membership result
    T-->>H: Active owner or deny
    alt Denied
    H-->>A: Result.Forbidden
    A-->>C: 403
    else Active owner
    H->>D: Request tenant-scoped discount rule
    D->>P: Begin transaction and set local tenant scope
    D->>P: Run parameterized SQL under row-level security
    P-->>D: Tenant rows
    D-->>H: Query result
    H-->>A: Result.Success or Result.NotFound
    A-->>C: 200 or 404
    end
```

Store BhiVE users, external identities keyed by `(issuer, subject)`, tenants, and memberships keyed by `(tenant_id, user_id)`. Provision each company and its owner together. Give the owner access to enabled company features. Omit role tables and a company switcher in v1. A provider login alone grants zero agency access. Keep agency membership and entitlements in BhiVE so changes take effect independently of provider tokens.

The route tenant is a selector. Resolve it by looking up the verified actor and selected tenant together. Use a narrowly scoped membership adapter to make that lookup before opening a business-data session. Put resource checks in use cases when jobs or other callers share them. Return `401` for missing or invalid credentials, `403` for an authenticated caller denied by membership or policy, and `404` for a resource absent from the caller's authorized tenant scope. Verify that responses reveal no resource belonging to another tenant.

## Projects and files

Keep the existing runtime projects. Identity is a capability across the API, Application, and Infrastructure boundaries. A separate identity server or runtime project is unnecessary with an external provider. Add a separate integration-test project if the suite needs its own host and database fixtures.

| Project | First files or changes |
| --- | --- |
| `bhive.api` | `AuthenticationRegistration.cs` configures bearer validation and the delegated scope policy. `IdentityController.cs` serves `GET /me`. `DiscountRulesController.cs` dispatches the query or command with the verified actor and route tenant. |
| `bhive.application` | `DTOs/UserDtos/ExternalIdentityDto.cs` and `Interfaces/ITenantMembershipReader.cs` define the verified identity and membership contract using plain C# types. Both pricing handlers require active membership. |
| `bhive.infrastructure` | `PostgresTenantMembershipReader.cs` uses the shared data source and the boolean membership function from migration 003. The runtime role receives function execution access. |
| `bhive.domain` | No initial sign-in files. Add business entities and invariants when implementing the first workflow. |

```mermaid
flowchart TD
    API["API: auth schemes, scope policy, startup"] --> APP["Application: actor, tenant scope, use cases"]
    API -->|"DI registration"| INF["Infrastructure: Npgsql, Dapper, SQL migrations"]
    INF -->|"Implements application ports"| APP
    APP --> DOM["Domain: business rules"]
    INF --> DB[("PostgreSQL: memberships and tenant business data")]
```

## Database execution and verification

Register a reusable Npgsql data source per connection configuration. Open a short-lived connection for each database unit of work. For tenant business data protected by row-level security, set tenant context locally within the transaction and pass that same connection and transaction to each Dapper command. Parameterize values. Keep tenant predicates explicit in reads and writes, and include tenant identity in joins between tenant-owned tables. Index for the real query shapes and measure with representative data. Use versioned SQL for schema, indexes, constraints, and policies, applied using migration credentials apart from the API role. [Npgsql basic usage](https://www.npgsql.org/doc/basic-usage.html) · [Dapper](https://github.com/DapperLib/Dapper) · [PostgreSQL row security](https://www.postgresql.org/docs/current/ddl-rowsecurity.html) · [Transaction-local settings](https://www.postgresql.org/docs/current/functions-admin.html)

## Connect a development provider

1. Configure a provider and interactive client as described in the [Phase 3 plan](authentication-plan.md). Use a distinct API audience and delegated user scope. Obtain the API access token with OAuth Authorization Code and PKCE.
2. Store the provider's HTTPS discovery authority and API audience using User Secrets or equivalent configuration. Set `Authentication:RequiredScope` if the provider scope differs from `access_as_user`. Set `Authentication:ScopeClaim` if the provider uses a claim other than `scope`. The policy checks a space-delimited scope claim.
3. Start the API and send `Authorization: Bearer <access token>` to `GET /me`. The response shows the verified issuer and subject for provisioning. Apply [migration 003](../bhive.infrastructure/Persistence/Migrations/003_identity_and_memberships.sql) after migration 002. Provision each owner in PostgreSQL as the database owner.
4. Send the token to `GET` or `PUT /tenants/{tenantId}/discount-rule`. A PUT body is `{"threshold":42000,"percentage":8}`. The tenant ID comes from the route and is checked against active membership before the application uses it for a database transaction.

```powershell
dotnet user-secrets set --project bhive.api 'Authentication:Authority' 'https://your-provider.example'
dotnet user-secrets set --project bhive.api 'Authentication:Audience' 'your-api-audience'
dotnet run --project bhive.api --launch-profile https
```

Use the issuer and subject returned by `GET /me`, an existing tenant ID, and a newly created user ID. Run the following as the database owner after substituting those values.

```sql
begin;
insert into bhive.users (id) values ('<new user UUID>');
insert into bhive.external_identities (issuer, subject, user_id)
values ('<verified issuer>', '<verified subject>', '<new user UUID>');
insert into bhive.tenant_memberships (tenant_id, user_id)
values ('<existing tenant UUID>', '<new user UUID>');
commit;
```

The HTTP integration tests exercise JWT validation and membership with test keys. To use real persistence in those tests, provision a local test database named `auth_integration`, apply the migrations and runtime grants from the [development setup](postgresql.md), and apply [the test fixture](../tests/Api.IntegrationTests/PostgresFixture.sql) as the database owner. Set `BHIVE_AUTH_TEST_POSTGRES=1` and point `ConnectionStrings__BhiVE` to that test database as `bhive_app` before running `dotnet test tests/Api.IntegrationTests`. Provider registration and a real sign-in remain environment setup steps.
