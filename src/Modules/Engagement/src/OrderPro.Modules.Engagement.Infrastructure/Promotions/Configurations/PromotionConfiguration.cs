using OrderPro.Modules.Engagement.Domain.Promotions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Promotions.Configurations;

internal sealed class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("Promotions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ValueKind).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Value).HasPrecision(18, 2);
        builder.Property(x => x.MinimumAmount).HasPrecision(18, 2);
        builder.Property(x => x.Budget).HasPrecision(18, 2);
        builder.Property(x => x.ReservedBudget).HasPrecision(18, 2);
        builder.Property(x => x.CommittedBudget).HasPrecision(18, 2);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
