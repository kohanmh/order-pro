using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.SalesAi.Configurations;

internal sealed class SalesPolicyConfiguration : IEntityTypeConfiguration<SalesPolicy>
{
    public void Configure(EntityTypeBuilder<SalesPolicy> builder)
    {
        builder.ToTable("Policies");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Code).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Description).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.RuleJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.MaxDiscountPercent).HasPrecision(5, 2);
        builder.Property(item => item.MinCartAmount).HasPrecision(15, 2);
        builder.Property(item => item.ReplenishCycleFactor).HasPrecision(4, 2);
        builder.Property(item => item.RfmLabelsIncludeJson).HasMaxLength(2000).IsRequired();
        builder.Property(item => item.RfmLabelsExcludeJson).HasMaxLength(2000).IsRequired();
        builder.HasIndex(item => item.Code).IsUnique();
    }
}
