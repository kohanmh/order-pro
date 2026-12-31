using OrderPro.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Configurations;

internal sealed class AssistedOrderConfiguration : IEntityTypeConfiguration<AssistedOrder>
{
    public void Configure(EntityTypeBuilder<AssistedOrder> builder)
    {
        builder.ToTable("AssistedOrders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ClientOperationId).HasMaxLength(IdempotencyKey.MaxLength).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.HasIndex(x => x.ClientOperationId).IsUnique();
        builder.HasOne(x => x.Visit)
            .WithMany()
            .HasForeignKey(x => x.VisitId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
