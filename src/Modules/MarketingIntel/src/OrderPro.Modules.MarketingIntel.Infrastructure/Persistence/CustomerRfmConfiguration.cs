using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class CustomerRfmConfiguration : IEntityTypeConfiguration<CustomerRfm>
{
    public void Configure(EntityTypeBuilder<CustomerRfm> builder)
    {
        builder.ToTable("CustomerRfms");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Monetary).HasPrecision(18, 4);
        builder.Property(item => item.SegmentLabel).HasMaxLength(32).IsRequired();
        builder.HasIndex(item => item.CustomerId).IsUnique();
    }
}
