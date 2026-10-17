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
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.RuleJson).HasMaxLength(4000).IsRequired();
    }
}
