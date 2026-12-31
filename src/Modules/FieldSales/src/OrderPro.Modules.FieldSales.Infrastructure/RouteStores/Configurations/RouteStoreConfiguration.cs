using OrderPro.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Configurations;

internal sealed class RouteStoreConfiguration : IEntityTypeConfiguration<RouteStore>
{
    public void Configure(EntityTypeBuilder<RouteStore> builder)
    {
        builder.ToTable("RouteStores");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StoreIsActive).HasDefaultValue(true);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.NfcTagUid).HasMaxLength(64).IsRequired();
        builder.Property(x => x.QrCode).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => new { x.RouteId, x.StoreId }).IsUnique();
        builder.HasIndex(x => new { x.RouteId, x.Sequence });
    }
}
