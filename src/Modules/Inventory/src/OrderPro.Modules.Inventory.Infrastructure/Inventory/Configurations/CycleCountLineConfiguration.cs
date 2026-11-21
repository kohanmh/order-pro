using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory.Configurations;

internal sealed class CycleCountLineConfiguration : IEntityTypeConfiguration<CycleCountLine>
{
    public void Configure(EntityTypeBuilder<CycleCountLine> builder)
    {
        builder.ToTable("CycleCountLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountedQuantity).HasPrecision(12, 2);
        builder.Property(x => x.SystemQuantity).HasPrecision(12, 2);
        builder.Property(x => x.VarianceQuantity).HasPrecision(12, 2);
        builder.Property(x => x.Reason).HasMaxLength(500);

        builder.HasOne(x => x.Lot)
            .WithMany()
            .HasForeignKey(x => x.LotId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
