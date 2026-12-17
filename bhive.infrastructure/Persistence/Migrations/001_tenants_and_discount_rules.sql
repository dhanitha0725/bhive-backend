begin;

create schema bhive;

create table bhive.tenants (
    id uuid primary key,
    name text not null check (length(btrim(name)) > 0)
);

create table bhive.discount_rules (
    tenant_id uuid primary key references bhive.tenants (id),
    threshold_lkr numeric(18, 2) not null check (threshold_lkr >= 0),
    percentage numeric(7, 4) not null check (percentage between 0 and 100)
);

alter table bhive.discount_rules enable row level security;

create policy discount_rule_tenant on bhive.discount_rules
    using (tenant_id = nullif(current_setting('bhive.tenant_id', true), '')::uuid)
    with check (tenant_id = nullif(current_setting('bhive.tenant_id', true), '')::uuid);

commit;
