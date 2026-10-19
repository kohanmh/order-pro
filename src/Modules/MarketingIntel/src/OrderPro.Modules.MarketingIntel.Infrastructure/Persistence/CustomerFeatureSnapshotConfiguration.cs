using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class CustomerFeatureSnapshotConfiguration : IEntityTypeConfiguration<CustomerFeatureSnapshot>
{
    public void Configure(EntityTypeBuilder<CustomerFeatureSnapshot> builder)
    {
        builder.ToTable("FeatureSnapshots");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Version).HasMaxLength(32).IsRequired();
        builder.Property(item => item.ValuesJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.HasIndex(item => item.UserId);
    }
}
