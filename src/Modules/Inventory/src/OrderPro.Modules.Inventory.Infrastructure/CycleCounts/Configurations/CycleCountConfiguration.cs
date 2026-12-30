using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Inventory.Infrastructure.CycleCounts.Configurations;

internal sealed class CycleCountConfiguration : IEntityTypeConfiguration<CycleCount>
{
    public void Configure(EntityTypeBuilder<CycleCount> builder)
    {
        builder.ToTable("CycleCounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines)
            .WithOne(x => x.CycleCount)
            .HasForeignKey(x => x.CycleCountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
