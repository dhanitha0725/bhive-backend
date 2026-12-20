# PostgreSQL development setup

Use PostgreSQL 17 for local development. Infrastructure owns one Npgsql data source, which manages the pool. Dapper uses short-lived connections from that pool and binds SQL parameters. The API's Development environment exposes `GET /health/database`. A healthy response confirms that the configured runtime login can execute SQL.

1. Create a new `bhive_dev` database in pgAdmin. Use your local database owner for migrations. Open the query tool on that database and apply [migration 001](../bhive.infrastructure/Persistence/Migrations/001_tenants_and_discount_rules.sql) once. To test from scratch, use a fresh database. The migration runs in one transaction.
2. In pgAdmin, create a separate login role named `bhive_app` with a password. On `bhive_dev`, run the grants below as the database owner, then apply [migration 002](../bhive.infrastructure/Persistence/Migrations/002_discount_rule_write_grants.sql) and [migration 003](../bhive.infrastructure/Persistence/Migrations/003_identity_and_memberships.sql) in order. On an existing database, apply the migrations you have yet to run. See the [authentication setup](authentication.md#connect-a-development-provider) for owner provisioning.
3. Set the development connection string in .NET User Secrets or set the `ConnectionStrings__BhiVE` environment variable. Use the port configured in pgAdmin. Start the API and open `/health/database` on its Development HTTPS address.

```sql
grant connect on database bhive_dev to bhive_app;
grant usage on schema bhive to bhive_app;
grant select on bhive.discount_rules to bhive_app;
```

```powershell
dotnet user-secrets set --project bhive.api 'ConnectionStrings:BhiVE' 'Host=localhost;Port=5432;Database=bhive_dev;Username=bhive_app;Password=<local password>'
dotnet run --project bhive.api --launch-profile https
```

## Configure a company discount

During development, run the following as the database owner. The amounts are example data. Update either value and run the upsert again to change the company's rule. A company with no rule row receives no discount.

```sql
insert into bhive.tenants (id, name)
values ('11111111-1111-1111-1111-111111111111', 'Demo company')
on conflict (id) do nothing;

insert into bhive.discount_rules (tenant_id, threshold_lkr, percentage)
values ('11111111-1111-1111-1111-111111111111', 25000, 8)
on conflict (tenant_id) do update
set threshold_lkr = excluded.threshold_lkr,
    percentage = excluded.percentage;
```

The Application reader contract supplies the configured rule to future quotation and direct invoicing use cases. Infrastructure uses a transaction-local tenant setting and an explicit tenant predicate. PostgreSQL applies row-level security for the runtime login. The future owner settings API will derive tenancy from verified membership before writing changes.
