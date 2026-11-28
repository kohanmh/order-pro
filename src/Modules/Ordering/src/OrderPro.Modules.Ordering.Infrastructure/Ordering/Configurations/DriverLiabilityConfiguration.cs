using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class DriverLiabilityConfiguration : IEntityTypeConfiguration<DriverLiability>
{
    public void Configure(EntityTypeBuilder<DriverLiability> builder)
    {
        builder.ToTable("DriverLiabilities");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Note).HasMaxLength(300).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
