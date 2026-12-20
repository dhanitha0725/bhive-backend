begin;

create table bhive.users (
    id uuid primary key,
    is_active boolean not null default true
);

create table bhive.external_identities (
    issuer text not null check (octet_length(issuer) between 1 and 1024),
    subject text not null check (octet_length(subject) between 1 and 1024),
    user_id uuid not null references bhive.users (id),
    primary key (issuer, subject)
);

create table bhive.tenant_memberships (
    tenant_id uuid not null references bhive.tenants (id),
    user_id uuid not null references bhive.users (id),
    is_active boolean not null default true,
    primary key (tenant_id, user_id)
);

create unique index tenant_memberships_one_active_owner
    on bhive.tenant_memberships (tenant_id) where is_active;

-- Bootstrap tenant scope without granting the application access to the identity tables.
create function bhive.is_active_tenant_owner(identity_issuer text, identity_subject text, requested_tenant uuid)
returns boolean
language sql
stable
security definer
set search_path = pg_catalog, pg_temp
as $$
    select exists (
        select 1
        from bhive.external_identities as identity
        join bhive.users as actor on actor.id = identity.user_id
        join bhive.tenant_memberships as membership on membership.user_id = actor.id
        where identity.issuer = identity_issuer
          and identity.subject = identity_subject
          and membership.tenant_id = requested_tenant
          and actor.is_active
          and membership.is_active
    );
$$;

revoke all on function bhive.is_active_tenant_owner(text, text, uuid) from public;
grant execute on function bhive.is_active_tenant_owner(text, text, uuid) to bhive_app;

commit;
