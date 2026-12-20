# BhiVE backend architecture

BhiVE starts with one marketing agency and is intended to serve more agencies from the same product. Its initial capabilities are quotations, invoicing, reporting, and an AI question-answering dashboard. PostgreSQL uses EF Core for business writes and Dapper for standalone reads. Versioned SQL owns schema changes.

## One deployable API with feature modules

Use the existing .NET 10 projects and organize code by feature inside each layer. Start with Tenant Management and the first business slice. Add Quotations, Invoicing, Reporting, and AI Analytics as their workflows become concrete. A tenant is an agency in this model. A customer of an agency is a business record owned by that tenant. Only the owner signs in. The agency’s customers have no login.

| Project | Responsibility |
| --- | --- |
| `bhive.domain` | Business state, invariants, and pure calculations, grouped by module. |
| `bhive.application` | Commands, queries, handlers, validators, and the ports those use cases need. For example, `Quotations/CreateQuotation` holds the command, handler, and validator. |
| `bhive.infrastructure` | PostgreSQL, Npgsql, EF Core writes, Dapper queries, SQL migrations, document storage, and external provider adapters. |
| `bhive.api` | HTTP contracts, verified identity, middleware, and composition in `Program.cs`. |
| `bhive.sharedKernel` | Optional home for small, stable concepts once multiple modules actually share them. |

Keep `Application → Domain` and `Infrastructure → Application`. Keep API references to Application for use cases and to Infrastructure for startup wiring. Use explicit module contracts where modules collaborate. For example, Reporting can consume a declared invoice summary contract or a reporting projection. Give modules their own data ownership and extract projects when a boundary needs compiler enforcement. This combines Clean Architecture's dependency direction with vertical slices inside the existing layer projects. The pragmatic exception is the API project's reference to Infrastructure for composition. MediatR and FluentValidation stay in Application. Separate commands and queries by contract and start with one database.

RMS uses `WebAPI/Program.cs` to register Application and Infrastructure. Its `Application/Abstractions/Interfaces/IBlobService.cs` takes `IFormFile`, which illustrates how an HTTP dependency can leak through a port despite inward project references. For BhiVE document storage, bind the upload in the API and pass only the content and metadata the application operation needs. RMS examples in this note were checked at commit `fd2aa24282946cbf29c64f920f0bfcc2c0bb9783`.

## Application conventions

Group Application use cases by feature and operation. For example, Pricing/GetDiscountRule contains GetDiscountRuleQuery.cs and GetDiscountRuleHandler.cs. Pricing/UpdateDiscountRule contains UpdateDiscountRuleCommand.cs, UpdateDiscountRuleHandler.cs and UpdateDiscountRuleValidator.cs. Keep DTOs under DTOs/<Subject>Dtos with the Dto suffix, such as DTOs/UserDtos/ExternalIdentityDto.cs. Put application ports in Interfaces. Keep HTTP bearer validation and scope policies in the API. Handlers check active membership through ITenantMembershipReader before tenant data access. Infrastructure implements the ports.

### Expected failures and unexpected faults

Application handlers return `Result<T>` for expected outcomes. Use `Success` with a DTO for reads or MediatR `Unit.Value` for a command without a response body. Check membership first so a denied caller cannot learn whether a rule exists or receive business validation feedback.

The API maps `Forbidden` to 403, `NotFound` to 404 and `Validation` to 400 with field errors in `ResultMapping`. Controllers choose the success response (200 or 204 for pricing). ASP.NET Core owns binding and authentication failures. Keep domain guards for invalid use. Let unexpected faults propagate to `UseExceptionHandler`, which returns generic 500 Problem Details. Avoid catch-all blocks in handlers and adapters.

## Establish tenant scope before business work

See [Authentication and tenant access](authentication.md) for the sign-in options, request flow, project layout, and first implementation steps.

1. The API authenticates the actor. For external identity, identify users by the verified issuer and subject. A route such as `/tenants/{tenantId}/quotations` identifies the requested tenant. A membership lookup verifies the actor belongs to that active tenant through an active owner account.
2. Pass the verified ExternalIdentityDto and requested tenant ID to the handler. Keep the membership lookup separate from tenant business-data access so it can establish scope before the business context is created. Reject business operations with missing scope. Derive tenant ownership on writes from the verified context.
3. All owner accounts have the same access within their company. Check the company’s enabled capabilities and ownership of each resource. Scope storage, caches and jobs by tenant.

In HTTP, authenticate before tenant resolution and use authorization before dispatch. The Application handler enforces membership even for callers outside HTTP. A MediatR behavior can cover common checks for operations that opt in, with resource checks in the handler. Test missing credentials, wrong tenant and disabled entitlement separately. [ASP.NET Core bearer authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0)

## Use PostgreSQL with explicit tenant isolation

See [PostgreSQL development setup](postgresql.md) for the first migration, runtime grants, connection configuration and company discount examples.

### EF Core write path

The scoped `ApplicationDbContext`, EF mappings and write adapters live in Infrastructure. Application owns use cases and their persistence contracts. Domain owns calculations and state transitions. `AddInfrastructure` supplies the same Npgsql data source to EF Core and Dapper. [DbContext lifetime](https://learn.microsoft.com/en-us/ef/core/miscellaneous/configuring-dbcontext) · [Npgsql EF Core provider](https://www.npgsql.org/efcore/)

Keep each entity mapping in its own `IEntityTypeConfiguration<T>` class under `Persistence/Configurations`. The context discovers those configurations from the Infrastructure assembly. [EF Core model configuration](https://learn.microsoft.com/en-us/ef/core/modeling)

The scoped context tracks changes as the unit of work. The current write adapter owns the explicit tenant transaction that spans its first SQL command through commit. Introduce an Application transaction contract when a use case needs to coordinate multiple persistence adapters under one boundary. [EF Core context lifetime](https://learn.microsoft.com/en-us/ef/core/miscellaneous/configuring-dbcontext) · [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions)

Migration 002 gives the runtime role permission to insert and update discount rules. The write adapter sets tenant scope inside its transaction, then takes a per-tenant transaction lock to serialize competing saves, including first inserts. After commit, Dapper can read the result. Exposing a write endpoint depends on verified owner membership. [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions)

- Start with a shared PostgreSQL database and shared tables, assuming the initial customers accept that isolation model. Use Npgsql for connection pooling and transactions, and Dapper for parameterized SQL and result mapping. Keep connection secrets in .NET User Secrets locally and in the deployment secret store when hosted. Keep versioned SQL migrations in Infrastructure and apply them from a deployment step using a separate database role. [Npgsql basic usage](https://www.npgsql.org/doc/basic-usage.html) · [Dapper](https://github.com/DapperLib/Dapper)
- Every tenant-owned row has a required `tenant_id`. Include it in tenant-local unique constraints and foreign keys. For example, invoice numbers are unique within a tenant, and a quotation can reference only a customer owned by that tenant. Scope each tenant-owned read, write, and join in SQL and bind scope from the verified request context. Dapper executes the SQL supplied by the adapter.
- Add PostgreSQL row-level security to tenant-owned business tables as a second control. Run the API under a role that neither owns those tables nor has `BYPASSRLS`. Use read and write policies that deny access when tenant context is absent. Set verified tenant context for the database transaction and use the same connection and transaction for its queries. Test pooled connection reuse and isolation using the real API role. Revisit database-per-tenant if customer contracts require stronger isolation. [PostgreSQL row security](https://www.postgresql.org/docs/current/ddl-rowsecurity.html)
- Let the use case define what must commit together. Use one EF context and database transaction for a command. If a command needs Dapper before commit, pass it that connection and transaction. Commit on success and roll back on failure. For a required post-commit effect such as sending an issued quotation, save an outbox entry in the same transaction and deliver it through an idempotent worker. RMS's `CreateReservationCommandHandler.Handle` shows why the distinction matters. It uses several saves in one transaction and schedules expiration before the final commit.

## Customize within explicit extension points

| Tenant request | Proposed implementation |
| --- | --- |
| Enable invoicing or AI reporting | Persist and enforce a capability entitlement on the server. |
| Set invoice branding, payment terms, or extra fields | Use validated, module-owned settings with defaults. Use JSONB for validated custom fields when useful. Keep numbers, money, dates, and relationships in typed relational columns. |
| Change how a discount is calculated | Add a DI-registered strategy behind a focused contract. Select it by an allowlisted policy key from tenant settings. Reject unknown keys when settings are saved. Keep shared rules in the domain, including the maximum allowed discount. Persist the applied inputs or policy version and the result when issuing documents so later configuration changes preserve historical totals. |
| Add an accounting integration or approval workflow | Add a compiled adapter or module extension when a real tenant requirement demonstrates the need. Revisit dynamic plugins or a rule engine when a concrete requirement exceeds those extension points. |

Validate and audit settings changes. Test two tenants with different settings in the same running application, including a settings change for one tenant. [Tenant customization guidance](https://learn.microsoft.com/en-us/azure/architecture/guide/multitenant/considerations/customization)

## Build reporting before AI question answering

Create typed, tenant-scoped reporting queries that return only the fields the caller can access. Expose an allowlist of those queries as read-only AI tools. Each call uses the verified server-side actor and tenant scope and rechecks permission and entitlement. Tool inputs can choose report parameters such as a time range. Database credentials, arbitrary SQL, and tenant selection stay outside model control. Apply tenant and permission boundaries to retrieval and cached answers. Add usage limits and log operation metadata while keeping credentials and sensitive report content out of logs. [Multitenant agentic system guidance](https://learn.microsoft.com/en-us/azure/architecture/guide/multitenant/considerations/agentic-systems)

## Portfolio v1 plan

[Owner workflows, rules and ER diagram](business-workflows.md) define the business scope and proposed acceptance tests. Target small businesses first. Give the owner a single place to prepare documents and track money received and still owed. Use the same workflows for a second business with independent settings.

1. **Model pricing in C# and xUnit.** Calculate LKR line totals, configurable discounts and additional fees. Test thresholds, rounding and preserved quotation prices. Explain where invariants belong.
2. **Connect identity and PostgreSQL.** Resolve the existing package audit warnings and Infrastructure spelling. Apply versioned SQL, provision two companies with separate owner accounts, and verify authentication, membership, Dapper transactions and row isolation against real PostgreSQL.
3. **Build a quotation slice.** Save customers and quotations, configure a company discount, record an advance, and download a quotation PDF. Trace controller, MediatR, validation, domain rules and async SQL with cancellation.
4. **Deliver invoicing.** Record external acceptance and create one draft invoice atomically. Add direct invoices, extra fees, issue dates, due dates, PDF downloads and partial receipts. Test concurrent conversion and replayed payments.
5. **Reconcile the dashboard.** Verify open balances, overdue amounts and monthly receipts against the worked example. Inspect the SQL query plan with representative data.
6. **Prepare the portfolio demo.** Supply repeatable setup and seed commands, CI, OpenAPI examples, architecture diagrams, unit and HTTP integration tests. Demonstrate two company settings and a denied cross-company request. Explain one design trade-off at each boundary.

The owner of this project leads system design and reviews architectural trade-offs. Codex generates code and tests and explains the .NET implementation. Confirm the choices listed in the workflow note before building the relevant features. Provider and frontend choices remain open. AI analysis follows verified reports in a later phase.

## Quick wiki refresher

Read **Dependency Direction and Composition Root**, **Component Boundaries and Cohesion**, and **Use-Case Handlers and CQRS** to understand where code belongs. Follow with **Identity and Authorization Boundaries** and **Persistence and Transaction Boundaries** before implementing the first tenant-aware use case. Read **SOLID Principles** when designing the first customization contract and **Testing Architecture Boundaries** when verifying it.
