using bhive.application.DTOs.UserDtos;
using bhive.application.Interfaces;
using Dapper;
using Npgsql;

namespace bhive.infrastructure.Persistence;

internal sealed class PostgresTenantMembershipReader(NpgsqlDataSource dataSource) : ITenantMembershipReader
{
    public async Task<bool> IsActiveOwnerAsync(
        ExternalIdentityDto identity, Guid tenantId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "select bhive.is_active_tenant_owner(@Issuer, @Subject, @TenantId)",
            new { identity.Issuer, identity.Subject, TenantId = tenantId },
            cancellationToken: cancellationToken));
    }
}
