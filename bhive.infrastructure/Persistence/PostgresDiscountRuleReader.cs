using bhive.application.Interfaces;
using bhive.domain.Pricing;
using Dapper;
using Npgsql;

namespace bhive.infrastructure.Persistence;

internal sealed class PostgresDiscountRuleReader(NpgsqlDataSource dataSource) : IDiscountRuleReader
{
    public async Task<DiscountRule?> GetAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            "select set_config('bhive.tenant_id', cast(@TenantId as text), true)",
            new { TenantId = tenantId }, transaction, cancellationToken: cancellationToken));

        var row = await connection.QuerySingleOrDefaultAsync<DiscountRuleRow>(new CommandDefinition(
            """
            select threshold_lkr as Threshold, percentage
            from bhive.discount_rules
            where tenant_id = @TenantId
            """,
            new { TenantId = tenantId }, transaction, cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return row is null ? null : new DiscountRule(row.Threshold, row.Percentage);
    }

    private sealed record DiscountRuleRow(decimal Threshold, decimal Percentage);
}
