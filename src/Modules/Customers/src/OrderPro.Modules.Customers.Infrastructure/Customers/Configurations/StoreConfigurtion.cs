using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Fax).HasMaxLength(50);
        builder.Property(x => x.Address).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.PostalCode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Latitude).HasColumnType("decimal(18,10)");
        builder.Property(x => x.Longitude).HasColumnType("decimal(18,10)");
        builder.Property(x => x.TagCode).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NfcTagGuid).HasMaxLength(64).IsRequired();
        builder.Property(x => x.VisitQrCode).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Description).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.DiscountPercent).HasColumnType("decimal(5,2)").IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}