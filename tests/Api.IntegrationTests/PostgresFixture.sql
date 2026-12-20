begin;

do $$
begin
    if current_database() <> 'auth_integration' then
        raise exception 'This fixture requires the auth_integration database';
    end if;
end
$$;

insert into bhive.tenants (id, name) values
    ('11111111-1111-1111-1111-111111111111', 'Test company A'),
    ('22222222-2222-2222-2222-222222222222', 'Test company B');

insert into bhive.users (id) values
    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1'),
    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2'),
    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3');

insert into bhive.external_identities (issuer, subject, user_id) values
    ('https://issuer.test', 'owner-a', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1'),
    ('https://issuer.test', 'owner-b', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2'),
    ('https://issuer.test', 'disabled-owner', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3');

insert into bhive.tenant_memberships (tenant_id, user_id, is_active) values
    ('11111111-1111-1111-1111-111111111111', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', true),
    ('22222222-2222-2222-2222-222222222222', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2', true),
    ('11111111-1111-1111-1111-111111111111', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3', false);

commit;
