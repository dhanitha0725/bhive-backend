using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace bhive.infrastructure.Persistence.Configurations;

internal sealed class DiscountRuleConfiguration : IEntityTypeConfiguration<DiscountRuleEntry>
{
    public void Configure(EntityTypeBuilder<DiscountRuleEntry> builder)
    {
        builder.ToTable("discount_rules", "bhive");
        builder.HasKey(entry => entry.TenantId);
        builder.Property(entry => entry.TenantId).HasColumnName("tenant_id").ValueGeneratedNever();
        builder.Property(entry => entry.Threshold).HasColumnName("threshold_lkr").HasPrecision(18, 2);
        builder.Property(entry => entry.Percentage).HasColumnName("percentage").HasPrecision(7, 4);
    }
}
