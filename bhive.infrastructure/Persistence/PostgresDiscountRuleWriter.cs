using System.Data;
using bhive.application.Interfaces;
using bhive.domain.Pricing;
using Microsoft.EntityFrameworkCore;

namespace bhive.infrastructure.Persistence;

internal sealed class PostgresDiscountRuleWriter(ApplicationDbContext context) : IDiscountRuleWriter
{
    public async Task SaveAsync(Guid tenantId, DiscountRule rule, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (rule.Threshold > 9_999_999_999_999_999.99m || decimal.Round(rule.Threshold, 2) != rule.Threshold ||
            decimal.Round(rule.Percentage, 4) != rule.Percentage)
        {
            throw new ArgumentOutOfRangeException(nameof(rule), "The rule exceeds the stored threshold or percentage precision.");
        }

        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"select set_config('bhive.tenant_id', cast({tenantId} as text), true)", cancellationToken);

        // Serialize competing saves, including when there is no rule row to lock yet.
        var lockKey = $"discount-rule:{tenantId:D}";
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"select pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", cancellationToken);

        var entry = await context.DiscountRules.SingleOrDefaultAsync(
            entry => entry.TenantId == tenantId, cancellationToken);
        if (entry is null)
        {
            entry = new DiscountRuleEntry { TenantId = tenantId };
            context.DiscountRules.Add(entry);
        }

        entry.Threshold = rule.Threshold;
        entry.Percentage = rule.Percentage;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            context.Entry(entry).State = EntityState.Detached;
        }
    }
}
