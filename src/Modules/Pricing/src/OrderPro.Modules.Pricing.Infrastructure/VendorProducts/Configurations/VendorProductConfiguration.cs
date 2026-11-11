using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorProducts.Configurations;

internal sealed class VendorProductConfiguration : IEntityTypeConfiguration<VendorProduct>
{
    public void Configure(EntityTypeBuilder<VendorProduct> builder)
    {
        builder.ToTable("VendorProducts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.VendorSku).HasMaxLength(100);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.VendorBranchId, x.ProductId }).IsUnique();
        builder.HasIndex(x => new { x.ProductId, x.IsActive });

        builder.Navigation(x => x.Prices).HasField("_prices");

        builder.HasOne(x => x.VendorBranch)
            .WithMany(x => x.VendorProducts)
            .HasForeignKey(x => x.VendorBranchId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Prices)
            .WithOne(x => x.VendorProduct)
            .HasForeignKey(x => x.VendorProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
